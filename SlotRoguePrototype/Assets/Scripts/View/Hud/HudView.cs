using System;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// [스텁] 적/플레이어 상태, 로그, 보상/종료 화면. 테이블/HUD 담당 에이전트가 교체한다.
    /// </summary>
    public sealed class HudView : GameModule
    {
        Text enemyText, playerText, logText;
        RectTransform overlay;

        protected override void Build()
        {
            enemyText = UIFactory.Text(Rig.HudLayer, "Enemy", "", 30, Theme.Text, TextAnchor.UpperCenter);
            UIFactory.Place(enemyText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(1000f, 120f));

            playerText = UIFactory.Text(Rig.HudLayer, "Player", "", 26, Theme.Text, TextAnchor.LowerLeft);
            UIFactory.Place(playerText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 270f), new Vector2(900f, 90f));

            logText = UIFactory.Text(Rig.HudLayer, "Log", "", 20, Theme.TextDim, TextAnchor.UpperLeft);
            UIFactory.Place(logText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -30f), new Vector2(420f, 600f));
        }

        protected override void OnBattleStarted(Battle battle) => Refresh();
        protected override void OnStateChanged() => Refresh();

        protected override void OnRunPhaseChanged(RunPhase phase)
        {
            // 연출이 끝난 뒤에 화면 전환
            Sequencer.Enqueue(() => ShowOverlay(phase));
        }

        void Refresh()
        {
            var b = Battle;
            if (b == null) return;
            var e = b.Enemy;
            enemyText.text = $"<b>[{Game.Run.Floor + 1}/{EnemyRoster.Count}] {e.Name}</b>   HP {e.Hp}/{e.MaxHp}   방어 {e.Block}   판돈 +{e.Strength}\n" +
                             $"<color=#ffd060>의도: {e.CurrentIntent.Describe(e.Strength)}</color>  (예상 피해 {b.PreviewEnemyDamage()})";
            var p = b.Player;
            playerText.text = $"HP <b>{p.Hp}/{p.MaxHp}</b>   방어 {b.Block}   AP <b>{b.Ap}</b>/{Battle.BaseAp}   칩 {p.Chips}   토큰 {p.RerollTokens}   잭팟 {b.JackpotGauge}/{Battle.JackpotMax}" +
                              (b.PendingMultiplier > 1f ? $"   배율 x{b.PendingMultiplier:0.##}" : "");
            logText.text = string.Join("\n", b.Log);
        }

        void ShowOverlay(RunPhase phase)
        {
            if (overlay != null) Destroy(overlay.gameObject);
            overlay = null;
            if (phase == RunPhase.Battle) return;

            var bg = UIFactory.Image(Rig.OverlayLayer, "Overlay", new Color(0f, 0f, 0f, 0.82f));
            UIFactory.Stretch(bg.rectTransform);
            overlay = bg.rectTransform;

            string title = phase == RunPhase.Reward ? $"{Battle.Enemy.Name} 격파! 보상을 고르세요"
                : phase == RunPhase.Victory ? "런 클리어!" : "패배...";
            var t = UIFactory.Text(overlay, "Title", title, 48, Theme.Gold);
            UIFactory.Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 260f), new Vector2(1400f, 80f));

            if (phase == RunPhase.Reward)
            {
                var choices = Game.Run.RewardChoices;
                for (int i = 0; i < choices.Count; i++)
                {
                    var s = choices[i];
                    var b = UIFactory.Button(overlay, s.ToString(), $"{CardDatabase.SymbolName(s)} ×{Run.CopiesPerReward} 추가", () => Game.RequestTakeSymbol(s), 26);
                    UIFactory.Place((RectTransform)b.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 420f, 60f), new Vector2(380f, 120f));
                }
                int col = 0;
                foreach (SymbolType s in Enum.GetValues(typeof(SymbolType)))
                {
                    int n = Game.Run.Player.CountOf(s);
                    if (n == 0) continue;
                    var b = UIFactory.Button(overlay, "Remove" + s, $"{CardDatabase.SymbolName(s)} ×{n} 제거", () => Game.RequestRemoveSymbol(s), 20);
                    b.interactable = Game.Run.CanRemove(s);
                    UIFactory.Place((RectTransform)b.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((col - 3) * 230f + 115f, -120f), new Vector2(220f, 70f));
                    col++;
                }
                var skip = UIFactory.Button(overlay, "Skip", "건너뛰기", () => Game.RequestSkipReward());
                UIFactory.Place((RectTransform)skip.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -260f), new Vector2(260f, 80f));
            }
            else
            {
                var again = UIFactory.Button(overlay, "NewRun", "새 런 시작", () => Game.RequestNewRun());
                UIFactory.Place((RectTransform)again.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(320f, 90f));
            }
        }
    }
}
