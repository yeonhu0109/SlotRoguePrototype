using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 손패 + HUD 개발 씬과 검증 도구.
    ///   BuildDevScene  : Scenes/Casino.unity → Scenes/Dev/HandHud.unity 복사 → 열기 → 두 모듈 Install → 저장
    ///   RebuildAll     : 아트 PNG 굽기 → 프리팹 생성 → BuildDevScene (처음 한 번, 또는 아트·레이아웃 코드를 고친 뒤)
    ///   BuildDevPlayer : 개발 씬만 넣은 Windows 빌드 (-buildOutput &lt;exe 경로&gt;)
    /// </summary>
    public static class HandHudInstaller
    {
        public const string DevScenePath = "Assets/_Project/Scenes/Dev/HandHud.unity";

        [MenuItem("SlotRogue/Dev Scenes/Hand + Hud")]
        public static void BuildDevScene()
        {
            HudUiBuilder.EnsureFolder(Path.GetDirectoryName(DevScenePath));
            if (File.Exists(DevScenePath)) AssetDatabase.DeleteAsset(DevScenePath);
            if (!AssetDatabase.CopyAsset(ProjectSetup.CasinoScenePath, DevScenePath))
                throw new InvalidOperationException($"씬 복사 실패: {ProjectSetup.CasinoScenePath} → {DevScenePath}");
            var scene = EditorSceneManager.OpenScene(DevScenePath, OpenSceneMode.Single);
            HandInstaller.Install();
            HudInstaller.Install();
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[HandHudInstaller] {DevScenePath} 저장");
        }

        [MenuItem("SlotRogue/Dev Scenes/Hand + Hud (Rebake Art + Prefabs)")]
        public static void RebuildAll()
        {
            HandArtBaker.BakeAll();
            HudArtBaker.BakeAll();
            HandPrefabBuilder.BuildAll();
            HudPrefabBuilder.BuildAll();
            BuildDevScene();
        }

        public static void BuildDevPlayer()
        {
            string output = Arg("-buildOutput") ?? "Builds/HandHud/SlotRogue.exe";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { DevScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Debug.Log($"[HandHudInstaller] Build Finished, Result: {report.summary.result}.");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>
        /// Play 없이 개발 씬의 UI 캔버스를 PNG로 렌더 (-shotDir &lt;폴더&gt;). Screen Space Overlay 캔버스는 카메라 렌더에 안 잡히므로
        /// 열린 씬(저장 안 함)에서 잠깐 Screen Space Camera로 바꿔 찍는다.
        ///   ui_scene.png   : 씬에 저장된 그대로 (HUD·턴 종료 버튼 등)
        ///   ui_cards.png   : HandCard 프리팹 6장을 손패 자리에 놓은 미리보기
        ///   ui_overlay.png : 승리 화면 패널을 켠 모습
        /// </summary>
        public static void CaptureUi()
        {
            string dir = Arg("-shotDir") ?? "Temp/HandHudShots";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene(DevScenePath, OpenSceneMode.Single);
            var stage = HudUiBuilder.FindStage();

            ShotUi(stage, Path.Combine(dir, "ui_scene.png"));

            var hand = UnityEngine.Object.FindAnyObjectByType<SlotRogue.Game.HandModule>(FindObjectsInactive.Include);
            var cardRoot = hand.transform.Find("Cards");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HandPrefabBuilder.CardPath);
            var symbols = (SlotRogue.Core.SymbolType[])Enum.GetValues(typeof(SlotRogue.Core.SymbolType));
            for (int i = 0; i < 6; i++)
            {
                var card = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cardRoot);
                var rt = (RectTransform)card.transform;
                rt.anchoredPosition = new Vector2(30f + (i - 2.5f) * 185f, 30f + 132f);
                var face = card.transform.Find("Visual/Face").GetComponent<UnityEngine.UI.Image>();
                face.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(HandArtBaker.FacePath(symbols[i], i % 2 == 1));
                var icon = card.transform.Find("Visual/Icon").GetComponent<UnityEngine.UI.Image>();
                icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Project/Art/Icons/Symbols/{symbols[i]}.png");
            }
            ShotUi(stage, Path.Combine(dir, "ui_cards.png"));

            var overlay = UnityEngine.Object.FindAnyObjectByType<SlotRogue.Game.HudOverlay>(FindObjectsInactive.Include);
            overlay.transform.Find("Panel").gameObject.SetActive(true);
            ShotUi(stage, Path.Combine(dir, "ui_overlay.png"));

            Debug.Log($"[HandHudInstaller] UI 캡처 → {dir}");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void ShotUi(SlotRogue.Game.Stage stage, string path)
        {
            const int w = 1920, h = 1080;
            stage.WorldCamera.Render(); // WorldView RenderTexture 갱신

            var camGo = new GameObject("UiCaptureCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = 1 << LayerMask.NameToLayer("UI");
            cam.orthographic = true;
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;

            var canvas = stage.Canvas;
            var mode = canvas.renderMode;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10f;
            foreach (var t in canvas.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.ForceMeshUpdate(true);
            Canvas.ForceUpdateCanvases();
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());

            canvas.renderMode = mode;
            canvas.worldCamera = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(camGo);
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
