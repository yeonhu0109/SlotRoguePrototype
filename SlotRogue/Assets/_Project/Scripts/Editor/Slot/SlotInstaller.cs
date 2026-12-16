using System;
using System.IO;
using SlotRogue.Game;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Stage = SlotRogue.Game.Stage;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// Slot 모듈 설치 (통합 담당이 Casino 씬에 넣을 때 호출).
    ///   Install()       — 현재 활성 씬: SlotMachine 프리팹을 World/SlotSpot 아래, SlotPanel 프리팹을 Stage.SlotUiLayer 아래에 놓고
    ///                     SlotModule.panel을 연결한다. 이미 있으면 다시 놓지 않고 연결만 확인. 씬 저장은 하지 않는다.
    ///   BuildDevScene() — Scenes/Casino.unity → Scenes/Dev/Slot.unity 복사 → Install() → 저장.
    ///   BuildDevPlayer()— 개발 씬만 넣은 Windows 빌드 (-buildOutput &lt;exe 경로&gt;).
    ///   BuildAssets()   — 텍스처·머티리얼·프리팹을 다시 굽는다 (처음 한 번, 또는 생성기를 고쳤을 때).
    /// </summary>
    public static class SlotInstaller
    {
        public const string DevScenePath = "Assets/_Project/Scenes/Dev/Slot.unity";

        [MenuItem("SlotRogue/Slot/Install Into Open Scene")]
        public static void Install()
        {
            var scene = SceneManager.GetActiveScene();
            var stage = FindInScene<Stage>(scene);
            if (stage == null) throw new InvalidOperationException("[SlotInstaller] 씬에 Stage가 없습니다.");
            var spot = FindByName(scene, "SlotSpot");
            if (spot == null) throw new InvalidOperationException("[SlotInstaller] 씬에 SlotSpot이 없습니다.");
            if (stage.SlotUiLayer == null) throw new InvalidOperationException("[SlotInstaller] Stage.SlotUiLayer 미연결");

            var machinePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPrefabBuilder.MachinePath);
            var panelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPrefabBuilder.PanelPath);
            if (machinePrefab == null || panelPrefab == null)
                throw new InvalidOperationException("[SlotInstaller] 프리팹 없음 — SlotInstaller.BuildAssets 먼저 실행");

            // 3D 슬롯 머신 (이미 씬 어딘가에 SlotModule이 있으면 그것을 쓴다)
            var module = FindInScene<SlotModule>(scene);
            if (module == null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(machinePrefab, spot);
                go.name = machinePrefab.name;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity; // 배율(1.3)은 프리팹 값 유지
                module = go.GetComponent<SlotModule>();
                Undo.RegisterCreatedObjectUndo(go, "Install Slot");
            }

            // 슬롯 UI
            var panel = FindInScene<SlotPanel>(scene);
            if (panel == null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(panelPrefab, stage.SlotUiLayer);
                go.name = panelPrefab.name;
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;
                panel = go.GetComponent<SlotPanel>();
                Undo.RegisterCreatedObjectUndo(go, "Install Slot UI");
            }

            ProjectSetup.Set(module, "panel", panel);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[SlotInstaller] 설치 완료: {Path(module.transform)} / {Path(panel.transform)}");
        }

        [MenuItem("SlotRogue/Slot/Build Dev Scene")]
        public static void BuildDevScene()
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(DevScenePath));
            AssetDatabase.Refresh();
            if (File.Exists(DevScenePath)) AssetDatabase.DeleteAsset(DevScenePath);
            if (!AssetDatabase.CopyAsset(ProjectSetup.CasinoScenePath, DevScenePath))
                throw new InvalidOperationException($"[SlotInstaller] 씬 복사 실패: {DevScenePath}");
            var scene = EditorSceneManager.OpenScene(DevScenePath, OpenSceneMode.Single);
            Install();
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SlotInstaller] 개발 씬 저장: {DevScenePath}");
        }

        /// <summary>텍스처·메쉬·머티리얼 → 프리팹 순서로 다시 굽는다.</summary>
        [MenuItem("SlotRogue/Slot/Build Assets (art + prefabs)")]
        public static void BuildAssets()
        {
            SlotArtBaker.BakeAll();
            SlotPrefabBuilder.BuildAll();
            Debug.Log("[SlotInstaller] 에셋 생성 완료");
        }

        /// <summary>배치모드: 에셋 생성 + 개발 씬.</summary>
        public static void BuildAssetsAndDevScene()
        {
            BuildAssets();
            BuildDevScene();
        }

        /// <summary>개발 씬만 넣은 Windows 빌드. -buildOutput &lt;exe 경로&gt;</summary>
        public static void BuildDevPlayer()
        {
            string output = Arg("-buildOutput") ?? "Builds/SlotDev/SlotDev.exe";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { DevScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Debug.Log($"[SlotInstaller] Build Finished, Result: {report.summary.result}.");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        // ───────────── 유틸 ─────────────

        static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            return null;
        }

        static Transform FindByName(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t;
            return null;
        }

        static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
