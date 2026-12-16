using System;
using System.Collections;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// OverlayLayer의 승리/패배 화면. HudView가 Sequencer 안에서 Show를 돌린다(연출이 끝난 뒤 표시).
    /// 상점 단계는 3D 방에서 진행하므로 오버레이가 없다. 단축키: Enter = 새 런.
    /// </summary>
    public sealed class HudOverlay
    {
        readonly GameController game;
        readonly RectTransform layer;
        readonly MonoBehaviour host;
        RectTransform root;
        CanvasGroup group;
        RunPhase shownPhase = RunPhase.Battle;

        public HudOverlay(GameController game, RectTransform layer, MonoBehaviour host)
        {
            this.game = game;
            this.layer = layer;
            this.host = host;
        }

        public bool Visible => root != null;

        public IEnumerator Show(RunPhase phase)
        {
            DestroyNow();
            if (phase == RunPhase.Battle || phase == RunPhase.Shop) yield break;
            shownPhase = phase;

            root = UIFactory.Rect(layer, "Overlay_" + phase);
            UIFactory.Stretch(root);
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;

            var dim = UIFactory.Image(root, "Dim", new Color(0.01f, 0.005f, 0.01f, 0.96f));
            UIFactory.Stretch(dim.rectTransform);
            var tint = phase == RunPhase.Defeat ? new Color(0.16f, 0f, 0.01f, 0.7f)
                : phase == RunPhase.Victory ? new Color(0.12f, 0.08f, 0.02f, 0.55f) : new Color(0.05f, 0.03f, 0.01f, 0.6f);
            var vig = UIFactory.Image(root, "Vignette", tint, HudArt.Vignette, false);
            vig.raycastTarget = false;
            UIFactory.Stretch(vig.rectTransform);

            var content = UIFactory.Rect(root, "Content");
            UIFactory.Stretch(content);
            BuildEnd(content, phase == RunPhase.Victory);

            yield return Tween.Run(0.3f, k =>
            {
                group.alpha = k;
                content.localScale = Vector3.one * Mathf.LerpUnclamped(0.94f, 1f, Ease.OutBack(k));
            }, Ease.OutQuad);
        }

        public void Hide()
        {
            if (root == null) return;
            var r = root;
            var g = group;
            root = null;
            group = null;
            shownPhase = RunPhase.Battle;
            g.interactable = false;
            g.blocksRaycasts = false;
            host.StartCoroutine(FadeOut(r, g));
        }

        void DestroyNow()
        {
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
            root = null;
            group = null;
        }

        static IEnumerator FadeOut(RectTransform r, CanvasGroup g)
        {
            float a0 = g.alpha;
            yield return Tween.Run(0.25f, k => { if (g != null) g.alpha = a0 * (1f - k); });
            if (r != null) UnityEngine.Object.Destroy(r.gameObject);
        }

        /// <summary>단축키 처리 (HudView.Update에서 호출).</summary>
        public void HandleKeys()
        {
            if (root == null || game.InputLocked) return;
            var run = game.Run;
            if ((shownPhase == RunPhase.Victory || shownPhase == RunPhase.Defeat) &&
                     (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                game.RequestNewRun();
        }

        // ───────────── 승리/패배 ─────────────

        void BuildEnd(RectTransform content, bool victory)
        {
            var run = game.Run;
            var b = game.Battle;
            var color = victory ? Theme.Gold : Theme.Blood;

            var glow = HudUI.Icon(content, "Glow", ProceduralArt.SoftGlow, new Color(color.r, color.g, color.b, 0.25f));
            HudUI.Center(glow.rectTransform, 0f, 150f, 960f, 384f);
            var title = HudUI.Label(content, "Title", victory ? "런 클리어!" : "패배...", 110, color);
            HudUI.PixelShadow(title).effectDistance = new Vector2(10f, -10f);
            HudUI.Center(title.rectTransform, 0f, 150f, 1400f, 160f);

            string sub = victory
                ? "심연의 딜러까지 모두 쓰러뜨렸다. 테이블은 당신의 것."
                : $"{(b != null ? b.Enemy.Name : "딜러")}의 테이블에서 모든 것을 잃었다.";
            var subText = HudUI.Label(content, "Sub", sub, 33, Theme.Text);
            HudUI.Center(subText.rectTransform, 0f, 40f, 1400f, 44f);

            int floor = run.Floor + 1;
            string stats = $"도달 층 {floor} / {EnemyRoster.Count}" +
                           (b != null ? $"   ·   {b.Turn}턴   ·   HP {b.Player.Hp}/{b.Player.MaxHp}   ·   칩 {b.Player.Chips}" : "") +
                           $"   ·   심볼 풀 {run.Player.Pool.Count}개";
            var statsText = HudUI.Label(content, "Stats", stats, 22, Theme.TextDim);
            HudUI.Center(statsText.rectTransform, 0f, -20f, 1400f, 36f);

            // 층 진행 표시
            for (int i = 0; i < EnemyRoster.Count; i++)
            {
                bool reached = i < floor;
                bool cleared = victory || i < floor - 1;
                var pip = HudUI.Icon(content, "Pip", HudArt.Diamond, cleared ? Theme.Gold : reached ? Theme.Blood : new Color(0.3f, 0.28f, 0.28f));
                HudUI.Center(pip.rectTransform, (i - 1) * 54f, -84f, 30f, 42f);
            }

            var again = UIFactory.Button(content, "NewRun", "새 런 시작  <size=16><color=#a09890>[Enter]</color></size>", () => game.RequestNewRun(), 33);
            HudUI.PixelButton(again, new Color(0.16f, 0.12f, 0.1f), color);
            HudUI.Center((RectTransform)again.transform, 0f, -192f, 384f, 90f);
            again.gameObject.AddComponent<HudHover>();
        }
    }
}
