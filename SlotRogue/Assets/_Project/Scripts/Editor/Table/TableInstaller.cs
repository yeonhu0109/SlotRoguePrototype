using System;
using System.IO;
using SlotRogue.Game;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Stage = SlotRogue.Game.Stage;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 테이블 모듈 설치 (통합 계약).
    ///   Install()       : 현재 활성 씬의 World/TableSpot 아래에 CasinoRoom·DealerTable·Dealer 프리팹을 놓고
    ///                     TableModule.dealer를 연결, 임시 TempFloor·KeyLight를 지우고 앰비언트를 지하 카지노 색으로. 씬 저장 안 함.
    ///                     두 번 불려도 중복 배치하지 않는다.
    ///   BuildDevScene() : Scenes/Casino.unity → Scenes/Dev/Table.unity 복사 → Install → 저장.
    ///   BuildDevWindows(): 개발 씬만 넣은 Windows 빌드 (-buildOutput &lt;exe&gt;).
    ///   RebuildAll()    : 아트·프리팹 재생성 + 개발 씬.
    /// </summary>
    public static class TableInstaller
    {
        public const string DevScenePath = "Assets/_Project/Scenes/Dev/Table.unity";

        /// <summary>지하 카지노 앰비언트 (어둡고 차가움, 프로토타입과 같은 값).</summary>
        static readonly Color Ambient = new Color(0.075f, 0.085f, 0.12f);

        [MenuItem("SlotRogue/Table/Install Into Open Scene")]
        public static void Install()
        {
            var scene = SceneManager.GetActiveScene();
            var stage = Object.FindAnyObjectByType<Stage>(FindObjectsInactive.Include);
            if (stage == null) throw new InvalidOperationException("[TableInstaller] 씬에 Stage가 없음");
            var spot = Find(scene, "TableSpot");
            if (spot == null) throw new InvalidOperationException("[TableInstaller] 씬에 TableSpot이 없음");

            var roomPrefab = Load(TablePrefabBuilder.RoomPath);
            var tablePrefab = Load(TablePrefabBuilder.TablePath);
            var dealerPrefab = Load(TablePrefabBuilder.DealerPath);

            Place(roomPrefab, spot, Vector3.zero);
            var table = Place(tablePrefab, spot, Vector3.zero).GetComponent<TableModule>();
            var dealerPos = table.DealerPoint != null ? spot.InverseTransformPoint(table.DealerPoint.position) : TablePrefabBuilder.DealerPoint;
            var dealer = Place(dealerPrefab, spot, dealerPos).GetComponent<TableDealer>();

            var so = new SerializedObject(table);
            so.FindProperty("dealer").objectReferenceValue = dealer;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 임시 바닥·조명 제거 (방 프리팹이 대신한다)
            var world = spot.parent;
            foreach (var name in new[] { "TempFloor", "KeyLight" })
            {
                var t = world != null ? world.Find(name) : null;
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Ambient;
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[TableInstaller] 설치 완료");
        }

        [MenuItem("SlotRogue/Table/Build Dev Scene")]
        public static void BuildDevScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevScenePath));
            if (File.Exists(DevScenePath)) AssetDatabase.DeleteAsset(DevScenePath);
            if (!AssetDatabase.CopyAsset(ProjectSetup.CasinoScenePath, DevScenePath))
                throw new InvalidOperationException("[TableInstaller] Casino 씬 복사 실패");
            var scene = EditorSceneManager.OpenScene(DevScenePath, OpenSceneMode.Single);
            Install();
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TableInstaller] 개발 씬 저장: {DevScenePath}");
        }

        public static void RebuildAll()
        {
            TablePrefabBuilder.BuildAll();
            BuildDevScene();
        }

        /// <summary>개발 씬만 넣은 Windows 빌드. 빌드 설정(EditorBuildSettings)은 바꾸지 않는다.</summary>
        public static void BuildDevWindows()
        {
            string output = Arg("-buildOutput") ?? "Builds/TableDev/SlotRogue.exe";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { DevScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Debug.Log($"[TableInstaller] Build Finished, Result: {report.summary.result}.");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        // ───────────── 내부 ─────────────

        static GameObject Load(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) throw new InvalidOperationException($"[TableInstaller] 프리팹 없음: {path} (TablePrefabBuilder.BuildAll)");
            return prefab;
        }

        /// <summary>parent 아래에 prefab 인스턴스가 이미 있으면 그것을, 없으면 새로 놓는다.</summary>
        static GameObject Place(GameObject prefab, Transform parent, Vector3 localPos)
        {
            foreach (Transform child in parent)
                if (PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject) == prefab) return child.gameObject;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            return go;
        }

        static Transform Find(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var t = FindDeep(root.transform, name);
                if (t != null) return t;
            }
            return null;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
