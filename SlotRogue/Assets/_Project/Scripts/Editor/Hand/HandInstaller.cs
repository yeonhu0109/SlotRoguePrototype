using SlotRogue.Game;
using UnityEditor;
using UnityEngine;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 손패 모듈 설치: 현재 열린 씬의 Stage.HandLayer 아래에 Prefabs/Hand/Hand.prefab을 배치한다.
    /// 이미 HandModule이 있으면 아무것도 하지 않는다. 씬 저장은 하지 않는다.
    /// 손패는 Stage(SlotCardExit/DealerHit/FxLayer)를 실행 중에 GameManager를 통해 찾으므로 따로 연결할 참조가 없다.
    /// </summary>
    public static class HandInstaller
    {
        [MenuItem("SlotRogue/Install/Hand")]
        public static void Install()
        {
            var stage = HudUiBuilder.FindStage();
            var existing = Object.FindAnyObjectByType<HandModule>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Debug.Log($"[HandInstaller] 이미 설치됨: {existing.name}");
                return;
            }
            var go = HudUiBuilder.PlacePrefab(HandPrefabBuilder.HandPath, stage.HandLayer);
            Debug.Log($"[HandInstaller] {go.name} → {stage.HandLayer.name}");
        }

        /// <summary>손패·HUD 공용 개발 씬 (Scenes/Dev/HandHud.unity).</summary>
        public static void BuildDevScene() => HandHudInstaller.BuildDevScene();
    }
}
