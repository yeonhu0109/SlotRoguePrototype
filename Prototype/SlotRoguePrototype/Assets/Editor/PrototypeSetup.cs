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
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
    }

    const string LitBasePath = "Assets/Resources/Materials/LitBase.mat";

    /// <summary>
    /// 런타임 Materials.Lit()이 복제하는 Standard 머티리얼. 이 에셋이 있어야 빌드에 Standard 셰이더가 포함된다.
    /// </summary>
    [MenuItem("SlotRogue/Ensure Runtime Assets")]
    public static void EnsureRuntimeAssets()
    {
        if (File.Exists(LitBasePath)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(LitBasePath));
        var mat = new UnityEngine.Material(UnityEngine.Shader.Find("Standard")) { name = "LitBase" };
        AssetDatabase.CreateAsset(mat, LitBasePath);
        AssetDatabase.SaveAssets();
    }

    const string ArtLibraryPath = "Assets/Resources/ArtLibrary.asset";

    /// <summary>
    /// Assets/Art의 외부 에셋을 찾아 Resources/ArtLibrary.asset으로 묶는다 (런타임은 Resources로만 읽을 수 있음).
    /// 에셋이 하나도 없으면 ArtLibrary를 지워서 게임이 대체 그래픽으로 돌게 한다.
    /// 외부 에셋은 공개 저장소에 올리지 않으므로 ArtLibrary.asset도 .gitignore 대상이다.
    /// </summary>
    [MenuItem("SlotRogue/Build Art Library")]
    public static void BuildArtLibrary()
    {
        // 임포트 규칙(PixelArtImporter)이 확실히 적용되도록 다시 임포트
        var folders = Array.FindAll(new[] { "Assets/Art", "Assets/Resources/Fonts" }, AssetDatabase.IsValidFolder);
        if (folders.Length > 0)
        foreach (var guid in AssetDatabase.FindAssets("", folders))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        var lib = UnityEngine.ScriptableObject.CreateInstance<SlotRogue.View.ArtLibrary>();
        lib.Weapons = FindArt("Iconset_basic.png");
        lib.Chips = FindArt("Chips.png");
        lib.Dealer = FindArt("Dealer.png");
        lib.CardsHearts = FindArt("Cards_Hearts.png");

        bool any = lib.Weapons != null || lib.Chips != null || lib.Dealer != null || lib.CardsHearts != null;
        if (!any)
        {
            if (File.Exists(ArtLibraryPath)) AssetDatabase.DeleteAsset(ArtLibraryPath);
            UnityEngine.Debug.Log("[ArtLibrary] Assets/Art 에셋 없음 → 대체 그래픽 사용");
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(ArtLibraryPath));
        if (File.Exists(ArtLibraryPath)) AssetDatabase.DeleteAsset(ArtLibraryPath);
        AssetDatabase.CreateAsset(lib, ArtLibraryPath);
        AssetDatabase.SaveAssets();
        UnityEngine.Debug.Log($"[ArtLibrary] weapons={lib.Weapons != null} chips={lib.Chips != null} dealer={lib.Dealer != null} cards={lib.CardsHearts != null}");
    }

    static UnityEngine.Texture2D FindArt(string fileName)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Art")) return null;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileName(path) == fileName && !path.Contains("Iconset_selected"))
                return AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>(path);
        }
        return null;
    }

    public static void BuildWindows()
    {
        EnsureRuntimeAssets();
        BuildArtLibrary();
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
