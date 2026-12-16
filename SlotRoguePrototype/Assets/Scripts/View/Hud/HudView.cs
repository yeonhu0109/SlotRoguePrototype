using System.Collections;
using System.Collections.Generic;
using System.Text;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 적/플레이어 HUD, 딜러 머리 위 의도 아이콘, 로그, 피드백 연출(FxLayer), 보상/승리/패배 화면(OverlayLayer).
    ///
    /// 값 갱신 규칙: HP·방어·판돈·칩·잭팟 게이지는 이벤트 값으로 Sequencer 안에서 갱신(연출과 동기),
    /// StateChanged마다 Sequencer 끝에 Refresh를 넣어 최종 상태와 어긋남이 남지 않게 한다.
    /// </summary>
    public sealed class HudView : GameModule
    {
        TableView table;

        // 적 HUD
        Text enemyName, floorText;
        readonly List<Image> floorPips = new List<Image>();
        HudBar enemyBar;
        HudBadge enemyBlock, enemyStake;

        // 의도
        RectTransform intentRoot;
        CanvasGroup intentGroup;
        HudPop intentPop;
        string intentSig;
        bool intentHidden, intentFiring;

        // 플레이어 HUD
        HudBar playerBar;
        HudBadge playerBlock;
        RectTransform orbRow, statusRow, chipsRoot;
        readonly List<Image> orbs = new List<Image>();
        Text chipsText, tokenText;
        HudPop chipsPop, tokenPop;
        readonly List<Image> gaugeCells = new List<Image>();
        readonly List<HudPop> gaugePops = new List<HudPop>();
        string statusSig;
        int shownAp = -1, shownPlayerBlock, shownEnemyBlock, logicalGauge, shownGauge;

        Text logText;
        HudOverlay overlay;

        // 화면 흔들림
        float shakeTime, shakeDuration, shakeAmp; // shakeAmp: 캔버스 단위

        static readonly Color BlockBlue = new Color(0.55f, 0.75f, 1f);
        static readonly Color GaugeOff = new Color(0.16f, 0.13f, 0.1f, 0.95f);

        // ───────────── 생성 ─────────────

        protected override void Build()
        {
            table = Game.GetComponentInChildren<TableView>();
            overlay = new HudOverlay(Game, Rig.OverlayLayer, this);
            BuildEnemyHud();
            BuildIntent();
            BuildPlayerHud();
            BuildLog();
        }

        void BuildEnemyHud()
        {
            var panel = HudUI.Panel(Rig.HudLayer, "EnemyHud", new Color(0.03f, 0.025f, 0.03f, 0.78f), new Color(0.55f, 0.42f, 0.22f, 0.55f));
            var rt = UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(900f, 112f));

            enemyName = HudUI.Label(rt, "Name", "", 34, Theme.Text);
            enemyName.fontStyle = FontStyle.Bold;
            UIFactory.Place(enemyName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(560f, 46f));

            // 층 진행: 마름모 3개 + "1층 / 3"
            for (int i = 0; i < EnemyRoster.Count; i++)
            {
                var pip = HudUI.Icon(rt, "FloorPip", HudArt.Diamond, Color.gray);
                HudUI.TopLeft(pip.rectTransform, 22f + i * 22f, -16f, 16f, 24f);
                floorPips.Add(pip);
            }
            floorText = HudUI.Label(rt, "Floor", "", 20, Theme.TextDim, TextAnchor.MiddleLeft);
            HudUI.TopLeft(floorText.rectTransform, 92f, -12f, 120f, 30f);

            enemyBar = new HudBar(rt, "EnemyHp", new Vector2(620f, 32f), new Color(0.72f, 0.08f, 0.1f), 22);
            UIFactory.Place(enemyBar.Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(620f, 32f));

            enemyBlock = new HudBadge(rt, "EnemyBlock", HudArt.Shield, 54f, 24, Color.white, true);
            UIFactory.Place(enemyBlock.Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-352f, -78f), enemyBlock.Root.sizeDelta);
            enemyStake = new HudBadge(rt, "EnemyStake", HudArt.StakeUp, 46f, 26, Theme.Gold, false);
            UIFactory.Place(enemyStake.Root, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(322f, -78f), enemyStake.Root.sizeDelta);
            var stakeLabel = HudUI.Label(rt, "StakeLabel", "판돈", 15, Theme.TextDim, TextAnchor.MiddleLeft, false);
            UIFactory.Place(stakeLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(322f, -38f), new Vector2(80f, 20f));
        }

        void BuildIntent()
        {
            intentRoot = UIFactory.Rect(Rig.HudLayer, "Intent");
            UIFactory.Place(intentRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(300f, 100f));
            intentGroup = intentRoot.gameObject.AddComponent<CanvasGroup>();
            intentGroup.blocksRaycasts = false;
            intentGroup.alpha = 0f;
            intentPop = intentRoot.gameObject.AddComponent<HudPop>();
        }

        void BuildPlayerHud()
        {
            var panel = HudUI.Panel(Rig.HudLayer, "PlayerHud", new Color(0.03f, 0.025f, 0.03f, 0.8f), new Color(0.55f, 0.42f, 0.22f, 0.55f));
            var rt = UIFactory.Place(panel.rectTransform, Vector2.zero, Vector2.zero, new Vector2(30f, 14f), new Vector2(370f, 276f));

            // HP
            var heart = HudUI.Icon(rt, "Heart", HudArt.Heart, Color.white);
            HudUI.TopLeft(heart.rectTransform, 10f, -12f, 38f, 38f);
            playerBar = new HudBar(rt, "PlayerHp", new Vector2(226f, 32f), new Color(0.78f, 0.12f, 0.14f), 20);
            HudUI.TopLeft(playerBar.Root, 52f, -15f, 226f, 32f);
            playerBlock = new HudBadge(rt, "PlayerBlock", HudArt.Shield, 58f, 24, Color.white, true);
            UIFactory.Place(playerBlock.Root, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(318f, -31f), playerBlock.Root.sizeDelta);

            // AP
            var apLabel = HudUI.Label(rt, "ApLabel", "AP", 24, Theme.Gold, TextAnchor.MiddleLeft);
            apLabel.fontStyle = FontStyle.Bold;
            HudUI.TopLeft(apLabel.rectTransform, 14f, -62f, 50f, 44f);
            orbRow = UIFactory.Rect(rt, "Orbs");
            HudUI.TopLeft(orbRow, 62f, -62f, 300f, 44f);

            // 칩 / 리롤 토큰
            chipsRoot = UIFactory.Rect(rt, "Chips");
            HudUI.TopLeft(chipsRoot, 10f, -114f, 350f, 40f);
            var chipIcon = HudUI.Icon(chipsRoot, "ChipIcon", ProceduralArt.SymbolIcon(SymbolType.GoldenChip), Color.white);
            HudUI.TopLeft(chipIcon.rectTransform, 2f, 0f, 38f, 38f);
            chipsText = HudUI.Label(chipsRoot, "ChipsText", "", 26, Theme.Gold, TextAnchor.MiddleLeft);
            HudUI.TopLeft(chipsText.rectTransform, 46f, 0f, 120f, 38f);
            chipsPop = chipsText.gameObject.AddComponent<HudPop>();
            var tokenIcon = HudUI.Icon(chipsRoot, "TokenIcon", HudArt.Token, Color.white);
            HudUI.TopLeft(tokenIcon.rectTransform, 180f, 0f, 36f, 36f);
            tokenText = HudUI.Label(chipsRoot, "TokenText", "", 26, new Color(0.6f, 0.95f, 0.92f), TextAnchor.MiddleLeft);
            HudUI.TopLeft(tokenText.rectTransform, 222f, 0f, 130f, 38f);
            tokenPop = tokenText.gameObject.AddComponent<HudPop>();

            // 잭팟 게이지 4칸
            var jpLabel = HudUI.Label(rt, "JackpotLabel", "잭팟", 20, Theme.Gold, TextAnchor.MiddleLeft);
            HudUI.TopLeft(jpLabel.rectTransform, 14f, -162f, 60f, 28f);
            for (int i = 0; i < Battle.JackpotMax; i++)
            {
                var cell = HudUI.Panel(rt, "Gauge" + i, GaugeOff, new Color(0.75f, 0.58f, 0.25f, 0.6f));
                cell.pixelsPerUnitMultiplier = 4f;
                HudUI.TopLeft(cell.rectTransform, 74f + i * 70f, -164f, 62f, 24f);
                gaugeCells.Add(cell);
                gaugePops.Add(cell.gameObject.AddComponent<HudPop>());
            }

            // 상태효과 칩 (최대 2줄)
            statusRow = UIFactory.Rect(rt, "Status");
            HudUI.TopLeft(statusRow, 10f, -202f, 350f, 66f);
        }

        void BuildLog()
        {
            logText = HudUI.Label(Rig.HudLayer, "Log", "", 17, new Color(0.75f, 0.72f, 0.68f, 0.55f), TextAnchor.UpperLeft, false);
            UIFactory.Place(logText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -186f), new Vector2(350f, 220f));
            logText.verticalOverflow = VerticalWrapMode.Truncate;
        }

        // ───────────── 이벤트 ─────────────

        protected override void OnBattleStarted(Battle battle)
        {
            overlay.Hide();
            intentHidden = false;
            intentFiring = false;
            intentSig = null;
            logicalGauge = battle.JackpotGauge;
            shownGauge = -1;
            shownAp = -1;
            statusSig = null;
            shakeTime = 0f;
            Rig.ShakeRoot.anchoredPosition = Vector2.zero;
            Refresh(true);
            // 첫 턴은 TurnStarted가 오지 않으므로 딜러 등장 뒤 배너를 띄운다
            int floor = Game.Run.Floor;
            Sequencer.Enqueue(() => Banner($"{floor + 1}층 · 1턴", Theme.Gold));
        }

        protected override void OnStateChanged() => Sequencer.Enqueue(() => Refresh(false));

        protected override void OnRunPhaseChanged(RunPhase phase)
        {
            if (phase == RunPhase.Battle) return; // 전투 복귀 시 오버레이는 BattleStarted에서 숨긴다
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
                        FloatText($"판돈 +{amount}", Theme.Gold, LayerPos(enemyStake.Root) + new Vector2(30f, -40f), 34, 50f, 0.9f);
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
                            FloatText($"방어 +{v - shownPlayerBlock}", BlockBlue, LayerPos(playerBlock.Root) + new Vector2(0f, 40f), 30, 50f, 0.8f);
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
                            LayerPos(chipsText.rectTransform) + new Vector2(10f, 30f), 32, 46f, 0.7f);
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
            var at = Rig.ToLayer(Rig.DealerHit, Vector2.zero, Rig.FxLayer);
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
            var at = LayerPos(playerBar.Root) + new Vector2(30f, 50f);
            if (amount > 0)
            {
                if (isSelf)
                {
                    FloatText($"자해 -{amount}", new Color(0.75f, 0.05f, 0.15f), at, 40, 70f, 0.85f, true);
                    Shake(0.15f, 0.02f);
                    Flash(new Color(0.55f, 0f, 0.1f), 0.35f, 0.35f);
                }
                else
                {
                    FloatText($"-{amount}", new Color(1f, 0.22f, 0.2f), at, 60, 80f, 0.9f, true);
                    Shake(0.3f, 0.035f + Mathf.Min(amount, 20) * 0.003f);
                    Flash(new Color(0.85f, 0.02f, 0.05f), 0.65f, 0.5f);
                }
            }
            if (absorbed > 0)
                FloatText($"막음 {absorbed}", BlockBlue, LayerPos(playerBlock.Root) + new Vector2(0f, 46f), 32, 50f, 0.8f);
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
                gaugePops[i].Pop(0.45f);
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
            for (int i = 0; i < gaugeCells.Count; i++) SetCell(i, i < value);
            shownGauge = value;
        }

        IEnumerator JackpotFlash(int upgraded)
        {
            Flash(Theme.Gold, 0.8f, 0.7f);
            foreach (var p in gaugePops) p.Pop(0.6f);
            StartCoroutine(BigText("잭팟!", Theme.Gold, 140, new Vector2(0f, 120f), 0f, 1.1f));
            if (upgraded > 0)
                FloatText($"손패 {upgraded}장 강화", new Color(1f, 0.92f, 0.6f), new Vector2(0f, 10f), 40, 30f, 1.1f);
            yield return new WaitForSeconds(0.55f);
        }

        /// <summary>화면 중앙 큰 글자 (팝 → 유지 → 떠오르며 사라짐). wait초 만큼 Sequencer를 붙잡는다.</summary>
        IEnumerator BigText(string text, Color color, int size, Vector2 pos, float wait, float life = 0.8f)
        {
            StartCoroutine(FloatRoutine(text, color, pos, size, 40f, life, true, 0.6f));
            if (wait > 0f) yield return new WaitForSeconds(wait);
        }

        void FloatText(string text, Color color, Vector2 pos, int size, float rise, float life, bool punch = false) =>
            StartCoroutine(FloatRoutine(text, color, pos, size, rise, life, punch, 0.35f));

        IEnumerator FloatRoutine(string text, Color color, Vector2 pos, int size, float rise, float life, bool punch, float popAmount)
        {
            var t = HudUI.Label(Rig.FxLayer, "Float", text, size, color);
            t.fontStyle = FontStyle.Bold;
            var shadow = t.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(3f, -4f);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var rt = t.rectTransform;
            UIFactory.Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(600f, size * 1.4f));
            float elapsed = 0f;
            while (elapsed < life)
            {
                float k = elapsed / life;
                float s = punch ? 1f + popAmount * Mathf.Max(0f, 1f - k * 6f) : Mathf.Lerp(0.7f, 1f, Mathf.Min(1f, k * 8f));
                rt.localScale = Vector3.one * s;
                rt.anchoredPosition = pos + new Vector2(0f, rise * Ease.OutCubic(k));
                t.color = new Color(color.r, color.g, color.b, color.a * (k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f));
                elapsed += Time.deltaTime;
                yield return null;
            }
            Destroy(t.gameObject);
        }

        void Banner(string text, Color color) => StartCoroutine(BannerRoutine(text, color));

        IEnumerator BannerRoutine(string text, Color color)
        {
            var band = UIFactory.Image(Rig.FxLayer, "Banner", new Color(0f, 0f, 0f, 0f), HudArt.Band, false);
            band.raycastTarget = false;
            var rt = band.rectTransform;
            UIFactory.Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(980f, 96f));
            var label = HudUI.Label(rt, "Text", text, 48, color);
            label.fontStyle = FontStyle.Bold;
            UIFactory.Stretch(label.rectTransform);
            const float life = 1.0f;
            float elapsed = 0f;
            while (elapsed < life)
            {
                float k = elapsed / life;
                float a = k < 0.15f ? k / 0.15f : k > 0.7f ? 1f - (k - 0.7f) / 0.3f : 1f;
                band.color = new Color(0f, 0f, 0f, 0.65f * a);
                label.color = new Color(color.r, color.g, color.b, a);
                rt.anchoredPosition = new Vector2(Mathf.Lerp(-40f, 40f, k), 150f);
                elapsed += Time.deltaTime;
                yield return null;
            }
            Destroy(band.gameObject);
        }

        /// <summary>가장자리 비네트 플래시 (FxLayer, 끝나면 삭제).</summary>
        void Flash(Color color, float peak, float duration) => StartCoroutine(FlashRoutine(color, peak, duration));

        IEnumerator FlashRoutine(Color color, float peak, float duration)
        {
            var img = UIFactory.Image(Rig.FxLayer, "Vignette", new Color(color.r, color.g, color.b, 0f), HudArt.Vignette, false);
            img.raycastTarget = false;
            UIFactory.Stretch(img.rectTransform);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float k = elapsed / duration;
                float a = k < 0.12f ? k / 0.12f : 1f - (k - 0.12f) / 0.88f;
                img.color = new Color(color.r, color.g, color.b, peak * a);
                elapsed += Time.deltaTime;
                yield return null;
            }
            Destroy(img.gameObject);
        }

        /// <summary>amplitude는 예전 3D 카메라 기준(미터)이라 캔버스 단위로 환산한다.</summary>
        const float ShakeUnitsPerMeter = 400f;

        void Shake(float duration, float amplitude)
        {
            shakeAmp = Mathf.Max(shakeTime > 0f ? shakeAmp : 0f, amplitude * ShakeUnitsPerMeter);
            shakeDuration = duration;
            shakeTime = duration;
        }

        // ───────────── 상태 갱신 ─────────────

        void Refresh(bool instant)
        {
            var b = Battle;
            if (b == null) return;
            var e = b.Enemy;
            int floor = Game.Run.Floor;

            enemyName.text = e.Name;
            floorText.text = $"{floor + 1}층 / {EnemyRoster.Count}";
            for (int i = 0; i < floorPips.Count; i++)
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
            if (tokenText.text != p.RerollTokens.ToString())
            {
                if (!instant) tokenPop.Pop(0.35f);
                tokenText.text = p.RerollTokens.ToString();
            }
            if (shownGauge != b.JackpotGauge)
            {
                shownGauge = b.JackpotGauge;
                for (int i = 0; i < gaugeCells.Count; i++) SetCell(i, i < shownGauge);
            }
            RefreshStatus(b);
            RefreshIntent(b);
            RefreshLog(b);
        }

        void SetAp(int ap)
        {
            if (ap == shownAp) return;
            int count = Mathf.Max(Battle.BaseAp, ap);
            while (orbs.Count < count)
            {
                var orb = HudUI.Icon(orbRow, "Orb", HudArt.Orb, Color.white);
                orb.gameObject.AddComponent<HudPop>();
                HudUI.TopLeft(orb.rectTransform, orbs.Count * 48f, -2f, 40f, 40f);
                orbs.Add(orb);
            }
            for (int i = 0; i < orbs.Count; i++)
            {
                bool visible = i < count;
                bool lit = i < ap;
                orbs[i].gameObject.SetActive(visible);
                bool wasLit = shownAp >= 0 && i < shownAp;
                orbs[i].color = lit ? (i >= Battle.BaseAp ? new Color(0.55f, 1f, 0.75f) : new Color(1f, 0.78f, 0.3f)) : new Color(0.22f, 0.2f, 0.2f, 0.8f);
                if (shownAp >= 0 && lit != wasLit) orbs[i].GetComponent<HudPop>().Pop(0.3f);
            }
            shownAp = ap;
        }

        void SetChips(int chips) => chipsText.text = $"{chips} <size=16><color=#a09890>칩</color></size>";

        void SetCell(int i, bool on)
        {
            if (i < 0 || i >= gaugeCells.Count) return;
            gaugeCells[i].color = on ? Theme.Gold : GaugeOff;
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

            for (int i = statusRow.childCount - 1; i >= 0; i--) Destroy(statusRow.GetChild(i).gameObject);
            float x = 0f, y = 0f;
            foreach (var (text, color) in items)
            {
                var pill = HudUI.Panel(statusRow, "Status", new Color(color.r * 0.18f, color.g * 0.18f, color.b * 0.18f, 0.95f), new Color(color.r, color.g, color.b, 0.7f));
                pill.pixelsPerUnitMultiplier = 3f;
                var label = HudUI.Label(pill.rectTransform, "Text", text, 18, color, TextAnchor.MiddleCenter, false);
                UIFactory.Stretch(label.rectTransform);
                float w = label.preferredWidth + 22f;
                if (x > 0f && x + w > 350f) { x = 0f; y -= 33f; }
                HudUI.TopLeft(pill.rectTransform, x, y, w, 28f);
                pill.gameObject.AddComponent<HudPop>().Pop(0.25f);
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

            for (int i = intentRoot.childCount - 1; i >= 0; i--) Destroy(intentRoot.GetChild(i).gameObject);

            var parts = new List<(Sprite, Color, string, Color)>();
            if (intent.Damage > 0)
            {
                var numColor = b.NegateNextAttack ? Theme.Neon : b.EnemyWeaken > 0f ? new Color(0.6f, 0.95f, 1f) : new Color(1f, 0.35f, 0.3f);
                parts.Add((HudArt.Sword, new Color(0.85f, 0.12f, 0.12f), preview.ToString(), numColor));
            }
            if (intent.Block > 0) parts.Add((HudArt.Shield, new Color(0.35f, 0.55f, 0.9f), intent.Block.ToString(), BlockBlue));
            if (intent.Strength > 0) parts.Add((HudArt.StakeUp, new Color(0.85f, 0.62f, 0.2f), $"+{intent.Strength}", Theme.Gold));
            if (intent.Burn > 0) parts.Add((HudArt.Flame, new Color(0.95f, 0.42f, 0.1f), $"{intent.Burn}장", new Color(1f, 0.65f, 0.3f)));

            const float partW = 112f;
            float total = parts.Count * partW;
            for (int i = 0; i < parts.Count; i++)
            {
                var (sprite, ring, num, numColor) = parts[i];
                float x = -total * 0.5f + i * partW + 36f;
                var plateRing = HudUI.Icon(intentRoot, "Ring", ProceduralArt.Circle, new Color(ring.r, ring.g, ring.b, 0.95f));
                UIFactory.Place(plateRing.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(x, 64f), new Vector2(68f, 68f));
                var plate = HudUI.Icon(intentRoot, "Plate", ProceduralArt.Circle, new Color(0.05f, 0.04f, 0.05f, 0.95f));
                UIFactory.Place(plate.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(x, 64f), new Vector2(60f, 60f));
                var icon = HudUI.Icon(intentRoot, "Icon", sprite, Color.white);
                UIFactory.Place(icon.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(x, 64f), new Vector2(44f, 44f));
                if (sprite == HudArt.Sword && b.NegateNextAttack)
                {
                    var ban = HudUI.Icon(intentRoot, "Ban", HudArt.Ban, Color.white);
                    UIFactory.Place(ban.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(x, 64f), new Vector2(58f, 58f));
                }
                var label = HudUI.Label(intentRoot, "Num", num, 34, numColor, TextAnchor.MiddleLeft);
                label.fontStyle = FontStyle.Bold;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                UIFactory.Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 0.5f), new Vector2(x + 38f, 64f), new Vector2(70f, 44f));
            }
            var desc = HudUI.Label(intentRoot, "Desc", intent.Describe(e.Strength), 17, new Color(0.9f, 0.82f, 0.65f), TextAnchor.MiddleCenter);
            desc.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIFactory.Place(desc.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 16f), new Vector2(400f, 24f));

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
            logText.text = sb.ToString();
        }

        // ───────────── 매 프레임 ─────────────

        void Update()
        {
            float dt = Time.deltaTime;
            enemyBar?.Tick(dt);
            playerBar?.Tick(dt);
            overlay?.HandleKeys();
        }

        void LateUpdate()
        {
            // 의도 아이콘: 딜러 머리 위를 따라가되 상단 HUD 패널 아래로 제한
            if (intentRoot != null)
            {
                var b = Battle;
                bool show = b != null && !b.IsOver && !intentHidden && Game.Run.Phase == RunPhase.Battle
                            && (table == null || table.DealerPresence > 0.6f);
                if (!intentFiring)
                    intentGroup.alpha = Mathf.MoveTowards(intentGroup.alpha, show ? 1f : 0f, Time.deltaTime * 5f);
                var pos = Rig.ToLayer(Rig.DealerIntent, Vector2.zero, Rig.HudLayer);
                float top = Rig.HudLayer.rect.height * 0.5f - 140f - 100f;
                pos.y = Mathf.Min(pos.y, top);
                intentRoot.anchoredPosition = pos;
            }

            // 화면 흔들림: 월드 레이어(ShakeRoot)만 픽셀 격자 단위로 움직인다
            if (shakeTime > 0f)
            {
                shakeTime -= Time.deltaTime;
                float k = Mathf.Clamp01(shakeTime / Mathf.Max(0.01f, shakeDuration));
                float a = shakeAmp * k * k;
                float t = Time.time * 60f;
                var offset = new Vector2((Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f * a, (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f * a);
                Rig.ShakeRoot.anchoredPosition = SnapToPixel(offset);
                if (shakeTime <= 0f) { Rig.ShakeRoot.anchoredPosition = Vector2.zero; shakeAmp = 0f; }
            }
        }

        static Vector2 SnapToPixel(Vector2 v) =>
            new Vector2(Mathf.Round(v.x / SceneRig.PixelScale), Mathf.Round(v.y / SceneRig.PixelScale)) * SceneRig.PixelScale;

        /// <summary>HudLayer 위젯 위치 → FxLayer 로컬 좌표 (두 레이어 모두 전체 화면 stretch).</summary>
        Vector2 LayerPos(RectTransform rt)
        {
            var world = rt.TransformPoint(rt.rect.center);
            return Rig.FxLayer.InverseTransformPoint(world);
        }
    }
}
