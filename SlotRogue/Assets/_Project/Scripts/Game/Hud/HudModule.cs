using System.Collections;
using System.Collections.Generic;
using System.Text;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.Game
{
    /// <summary>
    /// 적/플레이어 HUD, 딜러 머리 위 의도 아이콘, 로그 (Prefabs/Hud/Hud.prefab, Stage.HudLayer).
    /// 피드백 연출은 <see cref="HudFx"/>(Fx.prefab, FxLayer), 승리/패배 화면은 <see cref="HudOverlay"/>(Overlay.prefab, OverlayLayer)에 맡긴다.
    /// 둘은 HudInstaller가 인스펙터로 연결하며, 없으면 해당 연출만 생략된다.
    /// 화면 흔들림(Stage.ShakeRoot)은 Table 모듈 담당이라 여기서는 하지 않는다 (피격 숫자·비네트만).
    ///
    /// 값 갱신 규칙: HP·방어·판돈·칩·잭팟 게이지는 이벤트 값으로 Sequencer 안에서 갱신(연출과 동기),
    /// StateChanged마다 Sequencer 끝에 Refresh를 넣어 최종 상태와 어긋남이 남지 않게 한다.
    /// </summary>
    public sealed class HudModule : GameModule
    {
        [Header("다른 레이어 (HudInstaller가 연결)")]
        [SerializeField] HudFx fx;
        [SerializeField] HudOverlay overlay;

        [Header("적 HUD")]
        [SerializeField] HudLabel enemyName;
        [SerializeField] HudLabel floorText;
        [SerializeField] Image[] floorPips = new Image[0];
        [SerializeField] HudBar enemyBar;
        [SerializeField] HudBadge enemyBlock;
        [SerializeField] HudBadge enemyStake;

        [Header("의도 (Stage.DealerIntent를 따라감)")]
        [SerializeField] RectTransform intentRoot;
        [SerializeField] CanvasGroup intentGroup;
        [SerializeField] HudPop intentPop;
        [SerializeField] HudIntentPart[] intentParts = new HudIntentPart[0];
        [SerializeField] HudLabel intentDesc;

        [Header("플레이어 HUD")]
        [SerializeField] HudBar playerBar;
        [SerializeField] HudBadge playerBlock;
        [Tooltip("AP 구슬 (기본 5개. 더 필요하면 마지막 구슬을 복제)")]
        [SerializeField] List<Image> orbs = new List<Image>();
        [SerializeField] HudLabel chipsText;
        [SerializeField] HudPop chipsPop;
        [SerializeField] HudLabel tokenText;
        [SerializeField] HudPop tokenPop;
        [SerializeField] Image[] gaugeCells = new Image[0];
        [SerializeField] HudPill[] statusPills = new HudPill[0];
        [SerializeField] HudLabel logText;

        [Header("아이콘")]
        [SerializeField] Sprite swordIcon;
        [SerializeField] Sprite shieldIcon;
        [SerializeField] Sprite stakeIcon;
        [SerializeField] Sprite flameIcon;
        [SerializeField] Sprite plateSword;
        [SerializeField] Sprite plateShield;
        [SerializeField] Sprite plateStake;
        [SerializeField] Sprite plateFlame;

        // 의도
        string intentSig;
        bool intentHidden, intentFiring;

        // 플레이어
        string statusSig;
        int shownAp = -1, shownPlayerBlock, shownEnemyBlock, logicalGauge, shownGauge;

        static readonly Color BlockBlue = new Color(0.55f, 0.75f, 1f);
        static readonly Color GaugeOff = new Color(0.16f, 0.13f, 0.1f, 0.95f);

        RectTransform Root => (RectTransform)transform;

        // ───────────── 이벤트 ─────────────

        protected override void OnAttached()
        {
            if (overlay != null) overlay.Bind(Game);
            intentGroup.alpha = 0f;
        }

        protected override void OnBattleStarted(Battle battle)
        {
            if (overlay != null) overlay.Hide();
            intentHidden = false;
            intentFiring = false;
            intentSig = null;
            logicalGauge = battle.JackpotGauge;
            shownGauge = -1;
            shownAp = -1;
            statusSig = null;
            Refresh(true);
            // 첫 턴은 TurnStarted가 오지 않으므로 딜러 등장 뒤 배너를 띄운다
            int floor = Game.Run.Floor;
            Sequencer.Enqueue(() => Banner($"{floor + 1}층 · 1턴", Theme.Gold));
        }

        protected override void OnStateChanged() => Sequencer.Enqueue(() => Refresh(false));

        protected override void OnRunPhaseChanged(RunPhase phase)
        {
            if (phase == RunPhase.Battle || overlay == null) return; // 전투 복귀 시 오버레이는 BattleStarted에서 숨긴다
            Sequencer.Enqueue(overlay.Show(phase));
        }

        protected override void OnBattleEvent(BattleEvent e)
        {
            var b = Battle;
            switch (e.Type)
            {
                case BattleEventType.TurnStarted:
                {
                    int turn = e.Value;
                    Sequencer.Enqueue(() => Banner($"{turn}턴", Theme.Gold));
                    break;
                }
                case BattleEventType.CardPlayed:
                    SetAp(b.Ap); // 클릭 즉시 피드백
                    break;
                case BattleEventType.EnemyDamaged:
                    Sequencer.Enqueue(EnemyHit(e.Amount, e.Absorbed, e.Value, b.Enemy.MaxHp));
                    break;
                case BattleEventType.EnemyBlockChanged:
                {
                    int v = e.Value;
                    Sequencer.Enqueue(() => { shownEnemyBlock = v; enemyBlock.Set(v); });
                    break;
                }
                case BattleEventType.EnemyStrengthGained:
                {
                    int v = e.Value, amount = e.Amount;
                    Sequencer.Enqueue(() =>
                    {
                        enemyStake.Set(v, $"+{v}");
                        FloatText($"판돈 +{amount}", Theme.Gold, FxPos(enemyStake.Root) + new Vector2(30f, -40f), 34, 50f, 0.9f);
                    });
                    break;
                }
                case BattleEventType.EnemyActing:
                    Sequencer.Enqueue(() => StartCoroutine(FireIntent()));
                    break;
                case BattleEventType.AttackNegated:
                    Sequencer.Enqueue(BigText("무력화!", Theme.Neon, 96, new Vector2(0f, 120f), 0.3f));
                    break;
                case BattleEventType.PlayerDamaged:
                    Sequencer.Enqueue(PlayerHit(e.Amount, e.Absorbed, e.Value, b.Player.MaxHp, e.IsSelf));
                    break;
                case BattleEventType.PlayerBlockChanged:
                {
                    int v = e.Value;
                    Sequencer.Enqueue(() =>
                    {
                        if (v > shownPlayerBlock)
                            FloatText($"방어 +{v - shownPlayerBlock}", BlockBlue, FxPos(playerBlock.Root) + new Vector2(0f, 40f), 30, 50f, 0.8f);
                        shownPlayerBlock = v;
                        playerBlock.Set(v);
                    });
                    break;
                }
                case BattleEventType.ChipsChanged:
                {
                    int v = e.Value, amount = e.Amount;
                    Sequencer.Enqueue(() =>
                    {
                        SetChips(v);
                        chipsPop.Pop(0.35f);
                        FloatText(amount > 0 ? $"+{amount}" : amount.ToString(), amount > 0 ? Theme.Gold : new Color(0.85f, 0.6f, 0.4f),
                            FxPos(chipsText.Rect) + new Vector2(10f, 30f), 32, 46f, 0.7f);
                    });
                    break;
                }
                case BattleEventType.JackpotGaugeChanged:
                {
                    bool wrapped = e.Value < logicalGauge;
                    logicalGauge = e.Value;
                    Sequencer.Enqueue(GaugeTo(e.Value, wrapped));
                    break;
                }
                case BattleEventType.Jackpot:
                    Sequencer.Enqueue(JackpotFlash(e.Amount));
                    break;
                case BattleEventType.GambleFailed:
                    Sequencer.Enqueue(BigText("불발!", new Color(1f, 0.35f, 0.3f), 90, new Vector2(0f, 60f), 0.25f));
                    break;
                case BattleEventType.BattleWon:
                    Sequencer.Enqueue(() => intentHidden = true);
                    break;
                case BattleEventType.BattleLost:
                    Sequencer.Enqueue(() =>
                    {
                        intentHidden = true;
                        Flash(new Color(0.7f, 0.02f, 0.04f), 0.9f, 1.2f);
                    });
                    break;
            }
        }

        // ───────────── 연출 ─────────────

        IEnumerator EnemyHit(int amount, int absorbed, int hp, int maxHp)
        {
            enemyBar.Set(hp, maxHp);
            var at = fx != null ? Stage.ToLayer(Stage.DealerHit, Vector2.zero, fx.Rect) : Vector2.zero;
            if (absorbed > 0)
            {
                shownEnemyBlock = Mathf.Max(0, shownEnemyBlock - absorbed);
                enemyBlock.Set(shownEnemyBlock, null, false);
                FloatText($"막음 {absorbed}", BlockBlue, at + new Vector2(-170f, -30f), 34, 50f, 0.8f);
            }
            if (amount > 0)
            {
                var c = amount >= 15 ? new Color(1f, 0.3f, 0.25f) : Color.white;
                FloatText($"-{amount}", c, at + new Vector2(170f + Random.Range(-20f, 20f), -30f), amount >= 15 ? 84 : 66, 60f, 0.85f, true);
            }
            yield return new WaitForSeconds(0.18f);
        }

        IEnumerator PlayerHit(int amount, int absorbed, int hp, int maxHp, bool isSelf)
        {
            playerBar.Set(hp, maxHp);
            var at = FxPos(playerBar.Root) + new Vector2(30f, 50f);
            if (amount > 0)
            {
                if (isSelf)
                {
                    FloatText($"자해 -{amount}", new Color(0.75f, 0.05f, 0.15f), at, 40, 70f, 0.85f, true);
                    Flash(new Color(0.55f, 0f, 0.1f), 0.35f, 0.35f);
                }
                else
                {
                    FloatText($"-{amount}", new Color(1f, 0.22f, 0.2f), at, 60, 80f, 0.9f, true);
                    Flash(new Color(0.85f, 0.02f, 0.05f), 0.65f, 0.5f);
                }
            }
            if (absorbed > 0)
                FloatText($"막음 {absorbed}", BlockBlue, FxPos(playerBlock.Root) + new Vector2(0f, 46f), 32, 50f, 0.8f);
            yield return new WaitForSeconds(amount > 0 && !isSelf ? 0.24f : 0.12f);
        }

        IEnumerator FireIntent()
        {
            intentFiring = true;
            var start = intentRoot.localScale;
            yield return Tween.Run(0.3f, k =>
            {
                intentRoot.localScale = start * (1f + 0.5f * k);
                intentGroup.alpha = 1f - k;
            }, Ease.OutQuad);
            intentRoot.localScale = Vector3.one;
            intentSig = null; // 다음 Refresh에서 새 의도로 다시 그리며 팝
        }

        IEnumerator GaugeTo(int value, bool wrapped)
        {
            if (shownGauge < 0) shownGauge = 0;
            int target = wrapped ? Battle.JackpotMax : value;
            for (int i = shownGauge; i < target; i++)
            {
                SetCell(i, true);
                PopCell(i, 0.45f);
                yield return new WaitForSeconds(0.07f);
            }
            shownGauge = target;
            if (!wrapped) yield break;
            // 가득 참: 전부 금빛으로 번쩍 → 남은 값으로
            for (int f = 0; f < 3; f++)
            {
                foreach (var c in gaugeCells) c.color = Color.white;
                yield return new WaitForSeconds(0.05f);
                foreach (var c in gaugeCells) c.color = Theme.Gold;
                yield return new WaitForSeconds(0.05f);
            }
            for (int i = 0; i < gaugeCells.Length; i++) SetCell(i, i < value);
            shownGauge = value;
        }

        IEnumerator JackpotFlash(int upgraded)
        {
            Flash(Theme.Gold, 0.8f, 0.7f);
            for (int i = 0; i < gaugeCells.Length; i++) PopCell(i, 0.6f);
            if (fx != null) StartCoroutine(fx.BigText("잭팟!", Theme.Gold, 140, new Vector2(0f, 120f), 0f, 1.1f));
            if (upgraded > 0)
                FloatText($"손패 {upgraded}장 강화", new Color(1f, 0.92f, 0.6f), new Vector2(0f, 10f), 40, 30f, 1.1f);
            yield return new WaitForSeconds(0.55f);
        }

        IEnumerator BigText(string text, Color color, int size, Vector2 pos, float wait)
        {
            if (fx != null) return fx.BigText(text, color, size, pos, wait);
            return Wait(wait);
        }

        static IEnumerator Wait(float seconds)
        {
            if (seconds > 0f) yield return new WaitForSeconds(seconds);
        }

        void FloatText(string text, Color color, Vector2 pos, int size, float rise, float life, bool punch = false)
        {
            if (fx != null) fx.FloatText(text, color, pos, size, rise, life, punch);
        }

        void Banner(string text, Color color)
        {
            if (fx != null) fx.Banner(text, color);
        }

        void Flash(Color color, float peak, float duration)
        {
            if (fx != null) fx.Flash(color, peak, duration);
        }

        // ───────────── 상태 갱신 ─────────────

        void Refresh(bool instant)
        {
            var b = Battle;
            if (b == null) return;
            var e = b.Enemy;
            int floor = Game.Run.Floor;

            enemyName.Text = e.Name;
            floorText.Text = $"{floor + 1}층 / {EnemyRoster.Count}";
            for (int i = 0; i < floorPips.Length; i++)
                floorPips[i].color = i < floor ? new Color(0.75f, 0.6f, 0.3f) : i == floor ? Theme.Blood : new Color(0.25f, 0.23f, 0.23f);
            enemyBar.Set(e.Hp, e.MaxHp, instant);
            shownEnemyBlock = e.Block;
            enemyBlock.Set(e.Block, null, !instant);
            enemyStake.Set(e.Strength, $"+{e.Strength}", !instant);

            var p = b.Player;
            playerBar.Set(p.Hp, p.MaxHp, instant);
            shownPlayerBlock = b.Block;
            playerBlock.Set(b.Block, null, !instant);
            SetAp(b.Ap);
            SetChips(p.Chips);
            string tokens = p.RerollTokens.ToString();
            if (tokenText.Text != tokens)
            {
                if (!instant) tokenPop.Pop(0.35f);
                tokenText.Text = tokens;
            }
            if (shownGauge != b.JackpotGauge)
            {
                shownGauge = b.JackpotGauge;
                for (int i = 0; i < gaugeCells.Length; i++) SetCell(i, i < shownGauge);
            }
            RefreshStatus(b);
            RefreshIntent(b);
            RefreshLog(b);
        }

        void SetAp(int ap)
        {
            if (ap == shownAp || orbs.Count == 0) return;
            int count = Mathf.Max(Battle.BaseAp, ap);
            while (orbs.Count < count)
            {
                // 구슬이 모자라면 마지막 구슬을 복제해 오른쪽에 잇는다 (60단위 간격)
                var last = orbs[orbs.Count - 1];
                var orb = Instantiate(last, last.transform.parent, false);
                orb.name = "Orb" + orbs.Count;
                orb.rectTransform.anchoredPosition = last.rectTransform.anchoredPosition + new Vector2(60f, 0f);
                orbs.Add(orb);
            }
            for (int i = 0; i < orbs.Count; i++)
            {
                bool visible = i < count;
                bool lit = i < ap;
                orbs[i].gameObject.SetActive(visible);
                bool wasLit = shownAp >= 0 && i < shownAp;
                orbs[i].color = lit ? (i >= Battle.BaseAp ? new Color(0.55f, 1f, 0.75f) : new Color(1f, 0.78f, 0.3f)) : new Color(0.22f, 0.2f, 0.2f, 0.8f);
                if (shownAp >= 0 && lit != wasLit && orbs[i].TryGetComponent<HudPop>(out var pop)) pop.Pop(0.3f);
            }
            shownAp = ap;
        }

        void SetChips(int chips) => chipsText.Text = $"{chips}<size=16><color=#a09890> 칩</color></size>";

        void SetCell(int i, bool on)
        {
            if (i < 0 || i >= gaugeCells.Length) return;
            gaugeCells[i].color = on ? Theme.Gold : GaugeOff;
        }

        void PopCell(int i, float strength)
        {
            if (i >= 0 && i < gaugeCells.Length && gaugeCells[i].TryGetComponent<HudPop>(out var pop)) pop.Pop(strength);
        }

        void RefreshStatus(Battle b)
        {
            var items = new List<(string, Color)>();
            if (b.PendingMultiplier > 1f) items.Add(($"다음 공격 ×{b.PendingMultiplier:0.##}", new Color(0.45f, 0.95f, 0.6f)));
            if (b.Thorns > 0) items.Add(($"반격 {b.Thorns}", new Color(0.65f, 0.78f, 1f)));
            if (b.EnemyWeaken > 0f) items.Add(($"적 약화 {b.EnemyWeaken * 100f:0}%", new Color(0.45f, 0.9f, 0.95f)));
            if (b.NegateNextAttack) items.Add(("다음 공격 무력화", Theme.Neon));
            var sb = new StringBuilder();
            foreach (var (t, _) in items) sb.Append(t).Append('|');
            string sig = sb.ToString();
            if (sig == statusSig) return;
            statusSig = sig;

            float x = 0f, y = 0f;
            for (int i = 0; i < statusPills.Length; i++)
            {
                var pill = statusPills[i];
                bool on = i < items.Count;
                pill.gameObject.SetActive(on);
                if (!on) continue;
                var (text, color) = items[i];
                pill.Background.color = color;
                pill.Label.Text = text;
                pill.Label.Color = color;
                float w = Mathf.Ceil((pill.Label.PreferredWidth + 24f) / Stage.PixelScale) * Stage.PixelScale;
                if (x > 0f && x + w > 360f) { x = 0f; y -= 24f; }
                pill.Rect.anchoredPosition = new Vector2(x, y);
                pill.Rect.sizeDelta = new Vector2(w, 24f);
                pill.Pop.Pop(0.25f);
                x += w + 6f;
            }
        }

        void RefreshIntent(Battle b)
        {
            var e = b.Enemy;
            var intent = e.CurrentIntent;
            int preview = b.PreviewEnemyDamage();
            string sig = $"{intent.Damage}|{intent.Block}|{intent.Strength}|{intent.Burn}|{preview}|{b.NegateNextAttack}|{b.EnemyWeaken}|{e.Strength}";
            if (sig == intentSig) return;
            bool hadOld = intentSig != null && !intentFiring;
            intentSig = sig;
            intentFiring = false;
            intentRoot.localScale = Vector3.one;

            var parts = new List<(Sprite plate, Sprite icon, bool ban, string num, Color numColor)>();
            if (intent.Damage > 0)
            {
                var numColor = b.NegateNextAttack ? Theme.Neon : b.EnemyWeaken > 0f ? new Color(0.6f, 0.95f, 1f) : new Color(1f, 0.35f, 0.3f);
                parts.Add((plateSword, swordIcon, b.NegateNextAttack, preview.ToString(), numColor));
            }
            if (intent.Block > 0) parts.Add((plateShield, shieldIcon, false, intent.Block.ToString(), BlockBlue));
            if (intent.Strength > 0) parts.Add((plateStake, stakeIcon, false, $"+{intent.Strength}", Theme.Gold));
            if (intent.Burn > 0) parts.Add((plateFlame, flameIcon, false, $"{intent.Burn}장", new Color(1f, 0.65f, 0.3f)));

            const float partW = 120f;
            float total = parts.Count * partW;
            for (int i = 0; i < intentParts.Length; i++)
            {
                var part = intentParts[i];
                bool on = i < parts.Count;
                part.gameObject.SetActive(on);
                if (!on) continue;
                var (plate, icon, ban, num, numColor) = parts[i];
                float x = Mathf.Round((-total * 0.5f + i * partW + 42f) / Stage.PixelScale) * Stage.PixelScale;
                part.Rect.anchoredPosition = new Vector2(x, 66f);
                part.Show(plate, icon, ban, num, numColor);
            }
            intentDesc.Text = intent.Describe(e.Strength);

            if (hadOld || intentGroup.alpha < 0.5f) intentPop.Pop(0.3f);
        }

        void RefreshLog(Battle b)
        {
            var sb = new StringBuilder();
            int start = Mathf.Max(0, b.Log.Count - 8);
            for (int i = start; i < b.Log.Count; i++)
            {
                string line = b.Log[i];
                string color = line.StartsWith("──") ? "#b89a5a" : line.StartsWith("[") ? "#c05050" : line.StartsWith("▶") ? "#d8d0c4" : "#a09890";
                sb.Append("<color=").Append(color).Append('>').Append(line).Append("</color>\n");
            }
            logText.Text = sb.ToString();
        }

        // ───────────── 매 프레임 ─────────────

        void LateUpdate()
        {
            if (Game == null) return;

            // 의도 아이콘: 딜러 머리 위(Stage.DealerIntent)를 따라가되 상단 HUD 패널 아래로 제한.
            // 프로토타입의 TableView.DealerPresence 대신 Battle 상태(전투 중·미종료)만 본다 (모듈 간 직접 참조 없음).
            var b = Battle;
            bool show = b != null && !b.IsOver && !intentHidden && Game.Run != null && Game.Run.Phase == RunPhase.Battle;
            if (!intentFiring)
                intentGroup.alpha = Mathf.MoveTowards(intentGroup.alpha, show ? 1f : 0f, Time.deltaTime * 5f);
            var pos = Stage.ToLayer(Stage.DealerIntent, Vector2.zero, Root);
            float top = Root.rect.height * 0.5f - 156f - 108f; // 적 HUD(y≥930) 아래
            pos.y = Mathf.Min(pos.y, top);
            intentRoot.anchoredPosition = SnapToPixel(pos);
        }

        static Vector2 SnapToPixel(Vector2 v) =>
            new Vector2(Mathf.Round(v.x / Stage.PixelScale), Mathf.Round(v.y / Stage.PixelScale)) * Stage.PixelScale;

        /// <summary>HUD 위젯 위치 → Fx 레이어 로컬 좌표.</summary>
        Vector2 FxPos(RectTransform rt) => fx != null ? fx.LocalOf(rt) : Vector2.zero;
    }
}
