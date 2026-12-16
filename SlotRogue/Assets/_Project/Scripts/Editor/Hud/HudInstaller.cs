using SlotRogue.Game;
using UnityEditor;
using UnityEngine;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// HUD 모듈 설치: 현재 열린 씬의 Stage 레이어에 프리팹 세 개를 배치하고 HudModule에 연결한다. 씬 저장은 하지 않는다.
    ///   Hud.prefab → HudLayer, Fx.prefab → FxLayer, Overlay.prefab → OverlayLayer
    /// 이미 있는 것은 다시 놓지 않는다 (두 번 불려도 중복 없음). 연결(fx/overlay)은 매번 다시 맞춘다.
    /// </summary>
    public static class HudInstaller
    {
        [MenuItem("SlotRogue/Install/Hud")]
        public static void Install()
        {
            var stage = HudUiBuilder.FindStage();

            var hud = Object.FindAnyObjectByType<HudModule>(FindObjectsInactive.Include);
            if (hud == null) hud = HudUiBuilder.PlacePrefab(HudPrefabBuilder.HudPath, stage.HudLayer).GetComponent<HudModule>();

            var fx = Object.FindAnyObjectByType<HudFx>(FindObjectsInactive.Include);
            if (fx == null) fx = HudUiBuilder.PlacePrefab(HudPrefabBuilder.FxPath, stage.FxLayer).GetComponent<HudFx>();

            var overlay = Object.FindAnyObjectByType<HudOverlay>(FindObjectsInactive.Include);
            if (overlay == null) overlay = HudUiBuilder.PlacePrefab(HudPrefabBuilder.OverlayPath, stage.OverlayLayer).GetComponent<HudOverlay>();

            HudUiBuilder.Set(hud, "fx", fx);
            HudUiBuilder.Set(hud, "overlay", overlay);
            PrefabUtility.RecordPrefabInstancePropertyModifications(hud);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
            Debug.Log($"[HudInstaller] {hud.name}·{fx.name}·{overlay.name} 설치·연결");
        }

        /// <summary>손패·HUD 공용 개발 씬 (Scenes/Dev/HandHud.unity).</summary>
        public static void BuildDevScene() => HandHudInstaller.BuildDevScene();
    }
}
