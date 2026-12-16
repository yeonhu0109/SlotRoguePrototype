using System;
using System.IO;
using System.Linq;
using SlotRogue.Game;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stage = SlotRogue.Game.Stage;
using UnityEngine.SceneManagement;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 상점 모듈 설치 (통합 담당이 Casino 씬에서 호출).
    ///   Install()       — 현재 활성 씬: ShopArea 프리팹을 World/ShopSpot 아래, ShopUi 프리팹을 Stage.OverlayLayer 아래 배치하고
    ///                     ShopModule.ui를 연결한다. 이미 있으면 다시 놓지 않는다. 씬 저장은 하지 않는다.
    ///   BuildDevScene() — Casino.unity → Scenes/Dev/Shop.unity 복사 → Install() → 저장.
    ///   BuildDevPlayer()— 개발 씬만 넣은 Windows 빌드 (-buildOutput &lt;exe&gt;).
    /// </summary>
    public static class ShopInstaller
    {
        public const string DevScenePath = ProjectSetup.Root + "/Scenes/Dev/Shop.unity";

        [MenuItem("SlotRogue/Shop/Install Into Open Scene")]
        public static void Install()
        {
            var scene = SceneManager.GetActiveScene();
            var stage = FindInScene<Stage>(scene);
            if (stage == null) throw new InvalidOperationException("[Shop] 씬에 Stage 없음");
            var spot = FindByName(scene, "ShopSpot");
            if (spot == null) throw new InvalidOperationException("[Shop] 씬에 ShopSpot 없음");

            var module = FindInScene<ShopModule>(scene);
            if (module == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShopPrefabBuilder.AreaPrefabPath);
                if (prefab == null) throw new InvalidOperationException($"[Shop] 프리팹 없음: {ShopPrefabBuilder.AreaPrefabPath} (SlotRogue/Shop/Build Prefabs)");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, spot);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                module = go.GetComponent<ShopModule>();
            }

            var ui = FindInScene<ShopUi>(scene);
            if (ui == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShopPrefabBuilder.UiPrefabPath);
                if (prefab == null) throw new InvalidOperationException($"[Shop] 프리팹 없음: {ShopPrefabBuilder.UiPrefabPath}");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage.OverlayLayer);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;
                ui = go.GetComponent<ShopUi>();
            }

            ProjectSetup.Set(module, "ui", ui);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[Shop] Install 완료");
        }

        [MenuItem("SlotRogue/Shop/Build Dev Scene")]
        public static void BuildDevScene()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ShopPrefabBuilder.AreaPrefabPath) == null) ShopPrefabBuilder.BuildAll();
            Directory.CreateDirectory(Path.GetDirectoryName(DevScenePath));
            if (File.Exists(DevScenePath)) AssetDatabase.DeleteAsset(DevScenePath);
            if (!AssetDatabase.CopyAsset(ProjectSetup.CasinoScenePath, DevScenePath))
                throw new InvalidOperationException("[Shop] Casino 씬 복사 실패");
            var scene = EditorSceneManager.OpenScene(DevScenePath, OpenSceneMode.Single);
            Install();

            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Shop] 개발 씬 저장: {DevScenePath}");
        }

        /// <summary>배치모드: -buildOutput &lt;exe 경로&gt;. 개발 씬만 넣어 빌드한다 (빌드 설정 목록은 바꾸지 않음).</summary>
        public static void BuildDevPlayer()
        {
            string output = Arg("-buildOutput") ?? "Builds/ShopDev/SlotRogueShop.exe";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { DevScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Debug.Log($"[Shop] Build Finished, Result: {report.summary.result}.");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        static T FindInScene<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).FirstOrDefault();

        static Transform FindByName(Scene scene, string name) =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == name);

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
