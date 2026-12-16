using System.Collections;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.Game
{
    /// <summary>
    /// OverlayLayer의 승리/패배 화면 (Prefabs/Hud/Overlay.prefab). HudModule이 Sequencer 안에서 Show를 돌린다(연출이 끝난 뒤 표시).
    /// 상점 단계는 3D 방에서 진행하므로 오버레이가 없다. 새 런: 버튼 클릭 또는 Ui/Confirm(Enter).
    /// 평소에는 Panel이 꺼져 있다 (Scene 창에서 보려면 Panel을 켜면 된다).
    /// </summary>
    public sealed class HudOverlay : MonoBehaviour
    {
        [SerializeField] CanvasGroup panel;
        [SerializeField] Image vignette;
        [SerializeField] RectTransform content;
        [SerializeField] Image glow;
        [SerializeField] HudLabel title;
        [SerializeField] HudLabel sub;
        [SerializeField] HudLabel stats;
        [Tooltip("층 진행 마름모 (EnemyRoster.Count개)")]
        [SerializeField] Image[] pips = new Image[0];
        [SerializeField] Button newRun;
        [Tooltip("새 런 버튼 배경: 승리 / 패배")]
        [SerializeField] Sprite buttonVictory;
        [SerializeField] Sprite buttonDefeat;

        GameManager game;
        RunPhase shownPhase = RunPhase.Battle;
        Coroutine fade;

        public bool Visible => panel.gameObject.activeSelf && shownPhase != RunPhase.Battle;

        public void Bind(GameManager manager)
        {
            game = manager;
            panel.gameObject.SetActive(false);
        }

        public IEnumerator Show(RunPhase phase)
        {
            if (phase == RunPhase.Battle || phase == RunPhase.Shop) yield break;
            StopFade();
            shownPhase = phase;
            bool victory = phase == RunPhase.Victory;

            vignette.color = victory ? new Color(0.12f, 0.08f, 0.02f, 0.55f) : new Color(0.16f, 0f, 0.01f, 0.7f);
            Fill(victory);

            panel.gameObject.SetActive(true);
            panel.alpha = 0f;
            panel.interactable = true;
            panel.blocksRaycasts = true;
            yield return Tween.Run(0.3f, k =>
            {
                panel.alpha = k;
                content.localScale = Vector3.one * Mathf.LerpUnclamped(0.94f, 1f, Ease.OutBack(k));
            }, Ease.OutQuad);
        }

        public void Hide()
        {
            shownPhase = RunPhase.Battle;
            if (!panel.gameObject.activeSelf) return;
            StopFade();
            panel.interactable = false;
            panel.blocksRaycasts = false;
            fade = StartCoroutine(FadeOut());
        }

        void StopFade()
        {
            if (fade != null) StopCoroutine(fade);
            fade = null;
        }

        IEnumerator FadeOut()
        {
            float a0 = panel.alpha;
            yield return Tween.Run(0.25f, k => panel.alpha = a0 * (1f - k));
            panel.gameObject.SetActive(false);
            fade = null;
        }

        void Update()
        {
            if (game == null || !Visible || game.InputLocked) return;
            if ((shownPhase == RunPhase.Victory || shownPhase == RunPhase.Defeat) && game.Input.Pressed("Ui/Confirm"))
                game.RequestNewRun();
        }

        /// <summary>새 런 버튼 (프리팹의 Button.onClick에 연결됨).</summary>
        public void OnNewRunClicked()
        {
            if (game != null && Visible) game.RequestNewRun();
        }

        // ───────────── 승리/패배 ─────────────

        void Fill(bool victory)
        {
            var run = game.Run;
            var b = game.Battle;
            var color = victory ? Theme.Gold : Theme.Blood;

            glow.color = new Color(color.r, color.g, color.b, 0.25f);
            title.Text = victory ? "런 클리어!" : "패배...";
            title.Color = color;

            sub.Text = victory
                ? "심연의 딜러까지 모두 쓰러뜨렸다. 테이블은 당신의 것."
                : $"{(b != null ? b.Enemy.Name : "딜러")}의 테이블에서 모든 것을 잃었다.";

            int floor = run.Floor + 1;
            stats.Text = $"도달 층 {floor} / {EnemyRoster.Count}" +
                         (b != null ? $"   ·   {b.Turn}턴   ·   HP {b.Player.Hp}/{b.Player.MaxHp}   ·   칩 {b.Player.Chips}" : "") +
                         $"   ·   심볼 풀 {run.Player.Pool.Count}개";

            for (int i = 0; i < pips.Length; i++)
            {
                bool reached = i < floor;
                bool cleared = victory || i < floor - 1;
                pips[i].color = cleared ? Theme.Gold : reached ? Theme.Blood : new Color(0.3f, 0.28f, 0.28f);
            }

            var bg = newRun.GetComponent<Image>();
            if (bg != null) bg.sprite = victory ? buttonVictory : buttonDefeat;
        }
    }
}
