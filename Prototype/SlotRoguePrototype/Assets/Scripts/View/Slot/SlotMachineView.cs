using System.Collections;
using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 3D 픽셀 슬롯 머신(Rig.SlotAnchor) + 스핀/리롤/정산 컨트롤.
    /// - Spun/Rerolled: 3릴 동시 가속 → 왼쪽부터 정지(OutBack 바운스). 결과는 이벤트 시점 그리드 스냅샷.
    ///   릴이 멈추면 바로 당첨 칸 테두리 + 라인 + 행 램프로 표시하고, 받을 카드를 <see cref="SlotRewardPreview"/>에 띄운다.
    /// - Collected: 같은 하이라이트를 팝 연출로 확정, 꽝이면 "꽝". 하이라이트는 다음 턴까지 유지.
    /// - JackpotGaugeChanged / Jackpot: 표지판 게이지 램프, 체이스 전구 + 금색 번쩍임.
    /// - 단축키: Space(스핀 전 = 스핀, 후 = 정산), R(리롤). 레버 클릭(Rig.ScreenRay) = 스핀.
    ///   입력은 전투 중(RunPhase.Battle)에만 받는다. 전투 사이(1인칭 이동)에는 반응하지 않는다.
    /// 카드 배출구: Rig.SlotCardExit을 배출구 Transform에 Follow로 붙여 둔다 (손패가 매번 읽는다).
    /// </summary>
    public sealed class SlotMachineView : GameModule
    {
        const float PreSpinDim = 0.42f;
        static readonly float[] SpinStops = { 0.62f, 0.84f, 1.06f };
        static readonly float[] RerollStops = { 0.56f, 0.76f, 0.96f };
        static readonly Color LampIdle = new Color(1f, 0.7f, 0.35f);
        static readonly Color MissRed = new Color(0.85f, 0.12f, 0.12f);
        static readonly Color LeverBallColor = new Color(0.7f, 0.04f, 0.05f);
        static readonly Color LeverBallHover = new Color(1f, 0.35f, 0.3f);

        SlotCabinet cabinet;
        SlotControlPanel controls;
        SlotRewardPreview rewardPreview;
        readonly List<GameObject> fxObjects = new List<GameObject>();

        // 지속 상태 (연출이 끝난 뒤 유지되는 모습)
        readonly float[] rowLampLevel = new float[SlotMachine.Rows];
        readonly Color[] rowLampColor = new Color[SlotMachine.Rows];
        readonly float[] lineLevel = new float[SlotMachine.Rows];
        readonly Color[] lineColor = new Color[SlotMachine.Rows];
        readonly bool[,] cellLit = new bool[SlotMachine.Rows, SlotMachine.Reels];
        readonly Color[,] cellColor = new Color[SlotMachine.Rows, SlotMachine.Reels];
        int gaugeShown;
        bool overrideLamps;      // 잭팟 연출 중에는 램프를 연출이 직접 제어
        bool fxBusy;             // 정산/꽝 연출 중에는 하이라이트를 연출이 직접 제어
        bool reelsBusy;
        float chasePhase, chaseSpeed = 6f;
        float dispenserGlow;
        float leverAngle, leverVelocity;
        bool leverHover;
        int rerollTokensShown = -1;
        string rerollSub = "";

        protected override void Build()
        {
            cabinet = new SlotCabinet(Rig.SlotAnchor, Rig.Camera.transform.position);
            Rig.Follow(Rig.SlotCardExit, cabinet.CardExit);
            controls = new SlotControlPanel(Rig.SlotUiLayer,
                () => Game.RequestSpin(),
                () => Game.RequestReroll(),
                () => Game.RequestCollect());
            rewardPreview = new SlotRewardPreview(Rig.SlotUiLayer);
        }

        // ───────────── 이벤트 ─────────────

        protected override void OnBattleStarted(Battle battle)
        {
            StopAllCoroutines();
            ClearFx();
            ClearHighlights();
            rewardPreview.Hide();
            overrideLamps = false;
            fxBusy = false;
            reelsBusy = false;
            var pool = battle.Player.Pool;
            var rng = new System.Random();
            foreach (var reel in cabinet.Reels)
            {
                reel.SetImmediate(pool, Pick(pool, rng), Pick(pool, rng), Pick(pool, rng));
                reel.Dim = PreSpinDim;
            }
            gaugeShown = battle.JackpotGauge;
            ApplyGauge(gaugeShown, 1f);
            cabinet.WindowFlash.enabled = false;
        }

        protected override void OnBattleEvent(BattleEvent e)
        {
            switch (e.Type)
            {
                case BattleEventType.Spun:
                case BattleEventType.Rerolled:
                    Sequencer.Enqueue(SpinRoutine(Snapshot(), e.Type == BattleEventType.Rerolled, Battle.PreviewCollect()));
                    break;
                case BattleEventType.Collected:
                {
                    var results = new LineResult[Battle.LastResults.Count];
                    for (int i = 0; i < results.Length; i++) results[i] = Battle.LastResults[i];
                    Sequencer.Enqueue(CollectRoutine(Snapshot(), results));
                    break;
                }
                case BattleEventType.TurnStarted:
                    Sequencer.Enqueue(() =>
                    {
                        rewardPreview.Hide();
                        ClearHighlights();
                        foreach (var reel in cabinet.Reels) reel.Dim = PreSpinDim;
                    });
                    break;
                case BattleEventType.JackpotGaugeChanged:
                    Sequencer.Enqueue(GaugeRoutine(e.Value));
                    break;
                case BattleEventType.Jackpot:
                    Sequencer.Enqueue(JackpotRoutine(Battle.JackpotGauge));
                    break;
            }
        }

        SymbolType[,] Snapshot()
        {
            var grid = new SymbolType[SlotMachine.Rows, SlotMachine.Reels];
            for (int row = 0; row < SlotMachine.Rows; row++)
            for (int reel = 0; reel < SlotMachine.Reels; reel++)
                grid[row, reel] = Battle.Slot.Get(row, reel);
            return grid;
        }

        static SymbolType Pick(IReadOnlyList<SymbolType> pool, System.Random rng) =>
            pool.Count > 0 ? pool[rng.Next(pool.Count)] : SymbolType.Revolver;

        // ───────────── 연출 ─────────────

        IEnumerator SpinRoutine(SymbolType[,] grid, bool reroll, CollectPreview preview)
        {
            ClearHighlights();
            rewardPreview.Hide();
            if (!reroll) PullLever();
            var pool = Battle != null ? (IReadOnlyList<SymbolType>)Battle.Player.Pool : null;
            var stops = reroll ? RerollStops : SpinStops;
            reelsBusy = true;
            for (int reel = 0; reel < SlotMachine.Reels; reel++)
            {
                var r = cabinet.Reels[reel];
                r.Dim = 1f;
                r.StartSpin(pool, grid[0, reel], grid[1, reel], grid[2, reel], stops[reel]);
            }
            float guard = 0f;
            while (AnyReelSpinning() && guard < 2.5f)
            {
                guard += Time.deltaTime;
                yield return null;
            }
            reelsBusy = false;

            // 멈추자마자 당첨 칸을 표시하고 받을 카드를 미리 보여준다 (확정 팝 연출은 정산 때)
            var results = new LineResult[preview.Lines.Count];
            for (int i = 0; i < results.Length; i++) results[i] = preview.Lines[i];
            var matched = MarkResults(grid, results, out _);
            var colors = new Color[results.Length];
            for (int i = 0; i < results.Length; i++) colors[i] = LineColor(results[i]);
            rewardPreview.Show(preview, colors);
            if (results.Length == 0) yield break;

            fxBusy = true;
            yield return Tween.Run(0.3f, t =>
            {
                float pop = Mathf.Sin(t * Mathf.PI);
                for (int reel = 0; reel < SlotMachine.Reels; reel++)
                for (int row = 0; row < SlotMachine.Rows; row++)
                {
                    var r = cabinet.Reels[reel];
                    r.RowDim[row] = matched[row, reel] ? 1f : Mathf.Lerp(1f, 0.55f, t);
                    if (!matched[row, reel]) continue;
                    r.RowPop[row] = 0.08f * pop;
                    r.SetHighlight(row, cellColor[row, reel], Mathf.Clamp01(t / 0.3f), 1.2f - 0.2f * Ease.OutBack(t));
                }
                ApplyLines(Ease.OutCubic(Mathf.Clamp01(t / 0.6f)), 1f);
            }, Ease.Linear);
            foreach (var r in cabinet.Reels)
                for (int row = 0; row < SlotMachine.Rows; row++) r.RowPop[row] = 0f;
            fxBusy = false;
        }

        static Color LineColor(LineResult r) =>
            r.Count >= 3 ? Theme.Gold : Color.Lerp(Theme.SymbolColor(r.Symbol), Color.white, 0.3f);

        /// <summary>당첨 결과를 지속 하이라이트 상태(칸·라인·행 램프)에 기록하고 칸별 당첨 여부를 돌려준다.</summary>
        bool[,] MarkResults(SymbolType[,] grid, LineResult[] results, out bool anyThree)
        {
            anyThree = false;
            var matched = new bool[SlotMachine.Rows, SlotMachine.Reels];
            foreach (var r in results)
            {
                bool three = r.Count >= 3;
                anyThree |= three;
                Color c = LineColor(r);
                for (int reel = 0; reel < SlotMachine.Reels; reel++)
                {
                    if (grid[r.LineIndex, reel] != r.Symbol) continue;
                    matched[r.LineIndex, reel] = true;
                    cellLit[r.LineIndex, reel] = true;
                    cellColor[r.LineIndex, reel] = c;
                }
                rowLampLevel[r.LineIndex] = 1f;
                rowLampColor[r.LineIndex] = c;
                lineLevel[r.LineIndex] = three ? 1f : 0.75f;
                lineColor[r.LineIndex] = c;
            }
            ApplyRowLamps(1f);
            return matched;
        }

        /// <summary>당첨 라인 막대를 grow(0~1) 길이, boost 배 밝기로 그린다.</summary>
        void ApplyLines(float grow, float boost)
        {
            for (int row = 0; row < SlotMachine.Rows; row++)
            {
                if (lineLevel[row] <= 0f) continue;
                var line = cabinet.WinLines[row];
                line.enabled = true;
                line.transform.localScale = new Vector3(grow * 1.26f, 0.05f, 1f);
                SlotArt.Tint(line, WithAlpha(lineColor[row], lineLevel[row] * boost));
            }
        }

        bool AnyReelSpinning()
        {
            foreach (var r in cabinet.Reels) if (r.IsSpinning) return true;
            return false;
        }

        IEnumerator CollectRoutine(SymbolType[,] grid, LineResult[] results)
        {
            rewardPreview.Hide(); // 카드는 이제 배출구에서 손패로 날아간다
            if (results.Length == 0)
            {
                yield return MissRoutine();
                yield break;
            }

            var matched = MarkResults(grid, results, out bool anyThree);

            // 비당첨 칸은 어둡게
            for (int reel = 0; reel < SlotMachine.Reels; reel++)
            for (int row = 0; row < SlotMachine.Rows; row++)
                cabinet.Reels[reel].RowDim[row] = matched[row, reel] ? 1f : 0.45f;
            fxBusy = true;

            const float duration = 0.5f;
            if (anyThree) cabinet.WindowFlash.enabled = true;
            yield return Tween.Run(duration, t =>
            {
                float pop = t < 0.45f ? Mathf.Sin(t / 0.45f * Mathf.PI) : 0f;
                float frameScale = 1.35f - 0.35f * Ease.OutBack(Mathf.Clamp01(t / 0.35f));
                for (int reel = 0; reel < SlotMachine.Reels; reel++)
                for (int row = 0; row < SlotMachine.Rows; row++)
                {
                    var r = cabinet.Reels[reel];
                    if (!matched[row, reel]) continue;
                    r.RowPop[row] = 0.16f * pop;
                    r.SetHighlight(row, cellColor[row, reel], Mathf.Clamp01(t / 0.15f), frameScale);
                }
                ApplyLines(Ease.OutCubic(Mathf.Clamp01(t / 0.25f)), 1f + 0.6f * pop);
                if (anyThree)
                    SlotArt.Tint(cabinet.WindowFlash, WithAlpha(Theme.Gold, Quantize(0.45f * (1f - t))));
                cabinet.WindowLight.intensity = 0.5f + 1.6f * pop;
            }, Ease.Linear);

            cabinet.WindowFlash.enabled = false;
            foreach (var r in cabinet.Reels)
                for (int row = 0; row < SlotMachine.Rows; row++) r.RowPop[row] = 0f;
            fxBusy = false;
            dispenserGlow = 1f; // 곧 손패가 배출구에서 카드를 받아간다
        }

        IEnumerator MissRoutine()
        {
            foreach (var r in cabinet.Reels) r.Dim = 0.5f;
            var text = FxText("꽝", 108, MissRed, SlotCabinet.WindowCenterLocal);
            var rt = text.rectTransform;
            var basePos = rt.anchoredPosition;
            fxBusy = true;
            yield return Tween.Run(0.5f, t =>
            {
                float s = t < 0.12f ? 2f : 1f; // 정수 배율만: 2배로 찍었다가 1배로
                rt.localScale = new Vector3(s, s, 1f);
                rt.anchoredPosition = basePos + new Vector2(Mathf.Round(Mathf.Sin(t * 70f) * (1f - t) * 2f) * SceneRig.PixelScale, 0f);
                text.color = WithAlpha(MissRed, t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f);
                float blink = Mathf.Sin(t * Mathf.PI * 3f) > 0f ? 0.8f : 0f;
                for (int row = 0; row < SlotMachine.Rows; row++)
                for (int side = 0; side < 2; side++)
                    cabinet.RowLamps[row, side].Set(blink, MissRed);
            }, Ease.Linear);
            RemoveFx(text.gameObject);
            fxBusy = false;
            ApplyRowLamps(1f);
        }

        IEnumerator GaugeRoutine(int value)
        {
            int target = value >= gaugeShown ? value : Battle.JackpotMax; // 줄었다면 = 잭팟으로 넘침 → 가득 채운 뒤 Jackpot 연출이 정리
            int from = gaugeShown;
            for (int i = from; i < target && i < cabinet.GaugeLamps.Length; i++)
            {
                gaugeShown = i + 1;
                yield return Tween.Run(0.09f, t => cabinet.GaugeLamps[gaugeShown - 1].Set(t, Theme.Gold), Ease.OutQuad);
            }
            gaugeShown = target;
            ApplyGauge(gaugeShown, 1f);
            if (target == value) yield break;
            gaugeShown = value; // Jackpot 연출 끝에 반영
        }

        IEnumerator JackpotRoutine(int gaugeAfter)
        {
            overrideLamps = true;
            cabinet.WindowFlash.enabled = true;
            var text = FxText("JACKPOT!", 96, Theme.Gold, SlotCabinet.SignCenterLocal);
            var rt = text.rectTransform;
            yield return Tween.Run(0.8f, t =>
            {
                bool odd = Mathf.FloorToInt(t * 16f) % 2 == 0;
                var lamps = cabinet.ChaseLamps;
                for (int i = 0; i < lamps.Length; i++)
                    lamps[i].Set((i % 2 == 0) == odd ? 1f : 0.15f, Theme.Gold);
                for (int i = 0; i < cabinet.GaugeLamps.Length; i++)
                    cabinet.GaugeLamps[i].Set(odd ? 1f : 0.3f, Theme.Gold);
                for (int row = 0; row < SlotMachine.Rows; row++)
                for (int side = 0; side < 2; side++)
                    cabinet.RowLamps[row, side].Set(((row + side) % 2 == 0) == odd ? 1f : 0.2f, Theme.Gold);
                float flash = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f)) * (1f - t * 0.6f);
                SlotArt.Tint(cabinet.WindowFlash, WithAlpha(Theme.Gold, Quantize(0.5f * flash)));
                SlotArt.Tint(cabinet.SignFace, new Color(1f + flash, 1f + flash * 0.8f, 1f + flash * 0.3f, 1f));
                cabinet.SignLight.intensity = 0.9f + 2.5f * flash;
                cabinet.WindowLight.color = Color.Lerp(new Color(1f, 0.78f, 0.5f), Theme.Gold, flash);
                cabinet.WindowLight.intensity = 0.5f + 2f * flash;
                float s = t < 0.15f ? 2f : 1f; // 정수 배율만
                rt.localScale = new Vector3(s, s, 1f);
                text.color = WithAlpha(Color.Lerp(Color.white, Theme.Gold, Mathf.Clamp01(t * 3f)), t < 0.75f ? 1f : 1f - (t - 0.75f) / 0.25f);
            }, Ease.Linear);
            RemoveFx(text.gameObject);
            cabinet.WindowFlash.enabled = false;
            SlotArt.Tint(cabinet.SignFace, Color.white);
            cabinet.SignLight.intensity = 0.9f;
            cabinet.WindowLight.color = new Color(1f, 0.78f, 0.5f);
            cabinet.WindowLight.intensity = 0.5f;
            overrideLamps = false;
            gaugeShown = gaugeAfter;
            ApplyGauge(gaugeShown, 1f);
            ApplyRowLamps(1f);
        }

        // ───────────── 상태 반영 ─────────────

        void ClearHighlights()
        {
            for (int row = 0; row < SlotMachine.Rows; row++)
            {
                rowLampLevel[row] = 0f;
                lineLevel[row] = 0f;
                cabinet.WinLines[row].enabled = false;
                for (int reel = 0; reel < SlotMachine.Reels; reel++)
                {
                    cellLit[row, reel] = false;
                    cabinet.Reels[reel].SetHighlight(row, Color.white, 0f);
                    cabinet.Reels[reel].RowDim[row] = 1f;
                    cabinet.Reels[reel].RowPop[row] = 0f;
                }
            }
            ApplyRowLamps(1f);
        }

        void ApplyRowLamps(float pulse)
        {
            for (int row = 0; row < SlotMachine.Rows; row++)
            for (int side = 0; side < 2; side++)
            {
                float level = rowLampLevel[row];
                cabinet.RowLamps[row, side].Set(level > 0f ? level * pulse : 0f, level > 0f ? rowLampColor[row] : LampIdle);
            }
        }

        void ApplyGauge(int value, float level)
        {
            for (int i = 0; i < cabinet.GaugeLamps.Length; i++)
                cabinet.GaugeLamps[i].Set(i < value ? level : 0f, Theme.Gold);
        }

        // ───────────── 글자 연출 (FxLayer, 잠깐 쓰고 지움) ─────────────

        /// <summary>slotLocal = SlotAnchor 로컬 좌표 (화면 위치는 Rig.WorldToLayer).</summary>
        Text FxText(string content, int size, Color color, Vector3 slotLocal)
        {
            var text = UIFactory.Text(Rig.FxLayer, "SlotFx_" + content, content, size, color);
            text.fontStyle = FontStyle.Bold;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(6f, -6f);
            var rt = text.rectTransform;
            rt.sizeDelta = new Vector2(804f, 162f);
            rt.anchoredPosition = Rig.WorldToLayer(Rig.SlotAnchor.TransformPoint(slotLocal), Rig.FxLayer);
            fxObjects.Add(text.gameObject);
            return text;
        }

        void RemoveFx(GameObject go)
        {
            fxObjects.Remove(go);
            if (go != null) Destroy(go);
        }

        void ClearFx()
        {
            foreach (var go in fxObjects) if (go != null) Destroy(go);
            fxObjects.Clear();
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>번쩍임 알파를 8단계로 끊는다 (픽셀 화면에서 부드러운 페이드 대신 계단).</summary>
        static float Quantize(float a) => Mathf.Round(Mathf.Clamp01(a) * 8f) / 8f;

        // ───────────── 레버 ─────────────

        void PullLever() => leverVelocity = -900f;

        void UpdateLever(float dt)
        {
            // 당김: 빠르게 앞으로 젖혀졌다가 스프링처럼 복귀
            leverAngle += leverVelocity * dt;
            if (leverAngle < -55f) { leverAngle = -55f; leverVelocity = 0f; }
            leverVelocity += (-leverAngle * 90f - leverVelocity * 11f) * dt;
            if (Mathf.Abs(leverAngle) < 0.05f && Mathf.Abs(leverVelocity) < 0.5f) { leverAngle = 0f; leverVelocity = 0f; }
            cabinet.LeverPivot.localRotation = Quaternion.Euler(leverAngle, 0f, 0f);
        }

        bool LeverUnderMouse()
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;
            var ray = Rig.ScreenRay(Input.mousePosition); // RenderTexture 카메라라 ScreenPointToRay는 안 맞는다
            return Physics.Raycast(ray, out var hit, 30f) && hit.collider == cabinet.LeverCollider;
        }

        // ───────────── 매 프레임 ─────────────

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var reel in cabinet.Reels) reel.Tick(dt);
            UpdateLever(dt);

            var b = Battle;
            bool inBattle = b != null && Game.Run.Phase == RunPhase.Battle;
            bool free = inBattle && !Game.InputLocked && b.Phase == BattlePhase.Spin;
            bool canSpin = free && !b.HasSpun;
            bool canReroll = free && b.CanReroll;
            bool canCollect = free && b.HasSpun;

            // 입력: 단축키 + 레버
            if (free)
            {
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    if (!b.HasSpun) Game.RequestSpin();
                    else Game.RequestCollect();
                }
                else if (Input.GetKeyDown(KeyCode.R) && b.CanReroll) Game.RequestReroll();
            }
            leverHover = canSpin && LeverUnderMouse();
            if (leverHover && Input.GetMouseButtonDown(0)) Game.RequestSpin();
            SlotArt.Tint(cabinet.LeverBall, leverHover ? LeverBallHover : LeverBallColor);

            // 장식: 체이스 전구, 배출구 글로우, 하이라이트 맥동
            chaseSpeed = Mathf.MoveTowards(chaseSpeed, reelsBusy ? 22f : (canSpin ? 9f : 4f), dt * 40f);
            chasePhase += dt * chaseSpeed;
            if (!overrideLamps) UpdateChase(canSpin);

            dispenserGlow = Mathf.MoveTowards(dispenserGlow, 0f, dt * 1.1f);
            float dg = Mathf.Max(0.12f, dispenserGlow);
            SlotArt.Tint(cabinet.DispenserGlow, new Color(1f, 0.75f, 0.4f, Quantize(dg)));
            cabinet.DispenserHalo.enabled = dg > 0.15f;
            SlotArt.Tint(cabinet.DispenserHalo, new Color(1f, 0.7f, 0.3f, Quantize(dg * 0.8f)));

            if (!overrideLamps && !fxBusy) UpdatePersistentHighlights(Time.time);

            // 컨트롤 패널
            int tokens = b != null ? b.Player.RerollTokens : 0;
            if (tokens != rerollTokensShown)
            {
                rerollTokensShown = tokens;
                rerollSub = tokens > 0 ? $"토큰 1  ·  R   (보유 {tokens})" : $"칩 {Battle.RerollChipCost}  ·  R";
            }
            int primary = canSpin ? SlotControlPanel.SpinIndex : canCollect ? SlotControlPanel.CollectIndex : -1;
            controls.Refresh(inBattle, canSpin, canReroll, canCollect, primary, rerollSub, StatusText(b, inBattle), Time.time);
            rewardPreview.Tick(inBattle, Time.time);
        }

        void UpdateChase(bool attract)
        {
            var lamps = cabinet.ChaseLamps;
            int n = lamps.Length;
            for (int i = 0; i < n; i++)
            {
                // 3칸 간격으로 흘러가는 불빛. 스핀 대기 중에는 더 밝게.
                float phase = Mathf.Repeat(chasePhase - i, 3f);
                float level = phase < 1f ? 1f - phase * 0.6f : (attract ? 0.22f : 0.12f);
                lamps[i].Set(level, LampIdle);
            }
        }

        void UpdatePersistentHighlights(float time)
        {
            float pulse = 0.78f + 0.22f * Mathf.Sin(time * 4f);
            for (int row = 0; row < SlotMachine.Rows; row++)
            {
                for (int reel = 0; reel < SlotMachine.Reels; reel++)
                    if (cellLit[row, reel]) cabinet.Reels[reel].SetHighlight(row, cellColor[row, reel], pulse);
                if (lineLevel[row] > 0f) SlotArt.Tint(cabinet.WinLines[row], WithAlpha(lineColor[row], lineLevel[row] * pulse));
            }
            ApplyRowLamps(0.75f + 0.25f * pulse);
        }

        string StatusText(Battle b, bool inBattle)
        {
            if (!inBattle) return "";
            if (reelsBusy) return "회전 중…";
            switch (b.Phase)
            {
                case BattlePhase.Spin: return b.HasSpun ? "정산하거나 리롤하세요" : "스핀해서 카드를 뽑으세요";
                case BattlePhase.Action: return "카드를 사용하세요";
                default: return "";
            }
        }
    }
}
