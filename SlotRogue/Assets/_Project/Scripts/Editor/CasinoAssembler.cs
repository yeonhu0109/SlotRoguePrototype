using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// Casino.unity에 각 모듈을 설치한다 (각 모듈의 &lt;모듈&gt;Installer.Install()을 순서대로 호출 후 씬 저장).
    /// 설치는 한 번 — 이후에는 씬 파일이 원본이고 에디터에서 직접 고친다. 다시 실행해도 Installer가 중복 배치하지 않는다.
    /// 배치모드: -executeMethod SlotRogue.EditorTools.CasinoAssembler.InstallAll
    /// </summary>
    public static class CasinoAssembler
    {
        static readonly string[] Installers = { "TableInstaller", "SlotInstaller", "HandInstaller", "HudInstaller", "ShopInstaller" };

        [MenuItem("SlotRogue/Setup/Install Modules Into Casino")]
        public static void InstallAll()
        {
            var scene = EditorSceneManager.OpenScene(ProjectSetup.CasinoScenePath, OpenSceneMode.Single);
            var types = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => a.GetTypes())
                .Where(t => t.Namespace == "SlotRogue.EditorTools" && !t.IsNested).GroupBy(t => t.Name).ToDictionary(g => g.Key, g => g.First());
            foreach (var name in Installers)
            {
                if (!types.TryGetValue(name, out var type)) { Debug.LogWarning($"[CasinoAssembler] {name} 없음 — 건너뜀"); continue; }
                type.GetMethod("Install", Type.EmptyTypes).Invoke(null, null);
                Debug.Log($"[CasinoAssembler] {name}.Install 완료");
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
