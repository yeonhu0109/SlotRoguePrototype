using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 배치모드 검증 도구.
    ///   BuildWindows  : -buildOutput &lt;exe 경로&gt;  (빌드 전에 ProjectSetup.SetupAll로 외부 에셋 분할·카탈로그 갱신)
    ///   CaptureScenes : -shotDir &lt;폴더&gt; [-scene &lt;씬 경로&gt;]  — Play 없이 씬을 전경/좌석/상점 시점으로 렌더해 PNG 저장
    ///                   (오브젝트가 실제로 씬에 저장돼 있는지 확인용)
    /// </summary>
    public static class BuildTools
    {
        public static void BuildWindows()
        {
            string output = Arg("-buildOutput") ?? "Builds/Windows/SlotRogue.exe";
            ProjectSetup.SetupAll();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Debug.Log($"Build Finished, Result: {report.summary.result}.");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        [MenuItem("SlotRogue/Capture Scene Views")]
        public static void CaptureScenes()
        {
            string dir = Arg("-shotDir") ?? "Temp/SceneShots";
            string scenePath = Arg("-scene") ?? ProjectSetup.CasinoScenePath;
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            Shot(dir, "overview", new Vector3(9f, 10f, -12f), new Vector3(0f, 0f, -2f));
            Shot(dir, "seat", new Vector3(0f, 2.3f, -3.6f), new Vector3(0f, 0.75f, 0.6f));
            Shot(dir, "shop", new Vector3(0f, 1.6f, -4.4f), new Vector3(0f, 1.2f, -8f));
            Shot(dir, "side", new Vector3(-10f, 4f, -2f), new Vector3(0f, 0.5f, -2f));
            Debug.Log($"[CaptureScenes] {dir}");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Shot(string dir, string name, Vector3 pos, Vector3 lookAt)
        {
            var go = new GameObject("CaptureCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt);
            cam.fieldOfView = 55f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.018f, 0.022f);
            var rt = new RenderTexture(960, 540, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(go);
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
