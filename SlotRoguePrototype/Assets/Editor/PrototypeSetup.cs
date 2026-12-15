using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// 프로토타입용 에디터 유틸리티.
/// - 메뉴 SlotRogue/Create Main Scene: 카메라만 있는 메인 씬을 만들고 빌드 목록에 등록
/// - BuildWindows: 배치모드 빌드용 (-buildOutput &lt;exe 경로&gt;)
/// </summary>
public static class PrototypeSetup
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("SlotRogue/Create Main Scene")]
    public static void CreateMainScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
    }

    public static void BuildWindows()
    {
        if (!File.Exists(ScenePath)) CreateMainScene();

        string output = GetArg("-buildOutput") ?? "Builds/Windows/SlotRoguePrototype.exe";
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new Exception($"빌드 실패: {report.summary.result}");
    }

    static string GetArg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == name) return args[i + 1];
        return null;
    }
}
