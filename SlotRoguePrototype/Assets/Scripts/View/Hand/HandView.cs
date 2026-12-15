using System;
using System.Collections;
using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 손패(부채꼴 카드) + 조커 대상 선택 + 턴 종료 버튼.
    ///
    /// 동기화: 카드 위젯 목록(cards)은 이벤트를 받는 즉시 Core와 똑같이 고친다(생성/제거/교체)
    /// → 항상 cards[i].Def == Battle.Hand[i]. 눈에 보이는 이동·페이드만 Sequencer에 넣어 나중에 재생한다.
    /// 아직 연출 전인 새 카드는 숨긴 채(InLayout=false) 목록에만 들어 있다.
    /// StateChanged마다 Battle.Hand와 비교해 어긋나면 경고 후 재구성한다(안전망).
    ///
    /// 입력: 클릭 / 1~8(카드), E(턴 종료), Esc·우클릭(조커 대상 선택 취소).
    /// </summary>
    public sealed class HandView : GameModule
    {
        // 레이아웃 (캔버스 기준 px, 화면 하단 중앙 기준. 손패 영역 x 420~1560 → 중심 +30)
        const float HandCenterX = 30f;
        const float HandWidth = 1120f;
        const float HandLeft = 420f - 960f;   // 손패 영역 경계 (호버 카드가 HUD/슬롯 영역을 덜 침범하도록)
        const float HandRight = 1560f - 960f;
        const float MaxSpacing = 185f;
        const float Gap = 12f;
        const float BottomMargin = 30f;
        const float ArcHalfWidth = 560f;
        const float ArcDrop = 22f;
        const float ArcAngle = 6f;
        const float HoverScale = 1.28f;
        const float HoverBottom = 40f;
        const float JokerScale = 1.12f;
        const float JokerLift = 92f;

        // 연출 템포 (초)
        const float GainFlight = 0.26f;
        const float GainStagger = 0.11f;
        const float JackpotCardTime = 0.46f;

        static readonly Color JokerPurple = new Color(0.72f, 0.42f, 0.95f);
        static readonly Color JokerLight = new Color(0.88f, 0.72f, 1f);

        RectTransform cardRoot, hitRoot;
        readonly List<HandCard> cards = new List<HandCard>();     // == Battle.Hand (인덱스 일치)
        readonly List<HandCard> detached = new List<HandCard>();  // 사용/소각 연출 중인 카드 (손패에서 빠짐)
        readonly List<HandHit> hits = new List<HandHit>();
        readonly List<HandCard> visible = new List<HandCard>();
        readonly List<HandCard> order = new List<HandCard>();
        readonly List<float> slotX = new List<float>();
        HandFx fx;

        HandCard hovered;
        HandCard copySource;         // 대상 선택 중인 조커
        HandCard pendingCopyOrigin;  // 복제 대상으로 고른 카드 (복제 연출 출발점)
        GainBatch gainBatch;         // 연속된 CardGained/CardOverflowed 묶음
        PlayFx lastPlay;

        RectTransform endRoot;
        Button endTurn;
        Image endGlow;
        Text endLabel;
        CanvasGroup hintGroup;

        sealed class GainBatch
        {
            public readonly List<HandCard> Cards = new List<HandCard>();
            public readonly List<CardDef> Overflow = new List<CardDef>();
        }

        sealed class PlayFx
        {
            public HandCard Card;
            public CardDef Def;
            public bool Failed;
        }

        // ───────────── 생성 ─────────────

        protected override void Build()
        {
            var root = UIFactory.Rect(Rig.HandLayer, "Hand");
            UIFactory.Place(root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            hitRoot = UIFactory.Rect(root, "Hits");
            hitRoot.sizeDelta = Vector2.zero;
            cardRoot = UIFactory.Rect(root, "Cards");
            cardRoot.sizeDelta = Vector2.zero;
            for (int i = 0; i < Battle.HandLimit; i++)
            {
                var hit = HandHit.Create(hitRoot, i);
                hit.Clicked = OnCardClicked;
                hit.gameObject.SetActive(false);
                hits.Add(hit);
            }
            fx = new HandFx(this, Rig.FxLayer);

            BuildHint();
            BuildEndTurn();
        }

        void BuildHint()
        {
            var pill = UIFactory.Image(Rig.HandLayer, "CopyHint", new Color(0.07f, 0.03f, 0.09f, 0.94f));
            pill.raycastTarget = false;
            UIFactory.Place(pill.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(HandCenterX, 424f), new Vector2(660f, 48f));
            var outline = pill.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(JokerPurple.r, JokerPurple.g, JokerPurple.b, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);
            var text = UIFactory.Text(pill.rectTransform, "Text", "복제할 카드를 고르세요 (클릭 · 1~8)   <color=#a99bb8>Esc · 우클릭: 취소</color>", 22, JokerLight);
            UIFactory.Stretch(text.rectTransform);
            hintGroup = pill.gameObject.AddComponent<CanvasGroup>();
            hintGroup.blocksRaycasts = false;
            hintGroup.alpha = 0f;
        }

        void BuildEndTurn()
        {
            // 우하단 x 1620~1880, y 40~140
            endRoot = UIFactory.Rect(Rig.HandLayer, "EndTurn");
            UIFactory.Place(endRoot, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-170f, 90f), new Vector2(260f, 100f));

            endGlow = UIFactory.Image(endRoot, "Glow", Color.clear, ProceduralArt.SoftGlow, false);
            endGlow.raycastTarget = false;
            endGlow.rectTransform.sizeDelta = new Vector2(420f, 240f);

            endTurn = UIFactory.Button(endRoot, "Button", "턴 종료", PressEndTurn, 34);
            UIFactory.Stretch((RectTransform)endTurn.transform);
            var bg = endTurn.GetComponent<Image>();
            bg.color = new Color(0.4f, 0.07f, 0.08f);
            var outline = endTurn.GetComponent<Outline>();
            outline.effectColor = Theme.Brass;
            outline.effectDistance = new Vector2(2.5f, -2.5f);

            var line = UIFactory.Image(endTurn.transform, "InnerLine", new Color(1f, 0.82f, 0.45f, 0.55f), HandArt.OutlineRect, false);
            line.type = Image.Type.Sliced;
            line.raycastTarget = false;
            UIFactory.Stretch(line.rectTransform);
            line.rectTransform.offsetMin = new Vector2(7f, 7f);
            line.rectTransform.offsetMax = new Vector2(-7f, -7f);

            endLabel = endTurn.GetComponentInChildren<Text>();
            endLabel.fontStyle = FontStyle.Bold;
            var shadow = endLabel.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);

            var key = UIFactory.Text(endTurn.transform, "Key", "E", 17, new Color(1f, 0.85f, 0.6f, 0.55f), TextAnchor.LowerRight);
            key.fontStyle = FontStyle.Bold;
            UIFactory.Stretch(key.rectTransform);
            key.rectTransform.offsetMin = new Vector2(10f, 9f);
            key.rectTransform.offsetMax = new Vector2(-14f, -9f);
        }

        // ───────────── GameModule 콜백 ─────────────

        protected override void OnBattleStarted(Battle battle) => Rebuild();

        protected override void OnRunPhaseChanged(RunPhase phase) => CancelTargeting();

        protected override void OnStateChanged()
        {
            gainBatch = null;
            Validate();
        }

        protected override void OnBattleEvent(BattleEvent e)
        {
            if (e.Type != BattleEventType.CardGained && e.Type != BattleEventType.CardOverflowed &&
                e.Type != BattleEventType.ChipsChanged)
                gainBatch = null;

            switch (e.Type)
            {
                case BattleEventType.CardGained: OnGained(e); break;
                case BattleEventType.CardOverflowed: Batch().Overflow.Add(e.Card); break;
                case BattleEventType.CardPlayed: OnPlayed(e); break;
                case BattleEventType.CardCopied: OnCopied(e); break;
                case BattleEventType.CardBurned: OnBurned(e); break;
                case BattleEventType.Jackpot: OnJackpot(); break;
                case BattleEventType.GambleFailed:
                    if (lastPlay != null && lastPlay.Def == e.Card) lastPlay.Failed = true;
                    break;
            }
        }

        // ───────────── 동기화 (즉시) ─────────────

        GainBatch Batch()
        {
            if (gainBatch == null)
            {
                gainBatch = new GainBatch();
                Sequencer.Enqueue(PlayGainBatch(gainBatch));
            }
            return gainBatch;
        }

        void OnGained(BattleEvent e)
        {
            var c = CreatePending(e.Card);
            Insert(e.Index, c, e);
            Batch().Cards.Add(c);
        }

        void OnPlayed(BattleEvent e)
        {
            var c = TakeAt(e.Index, e);
            if (c == null) return;
            lastPlay = new PlayFx { Card = c, Def = e.Card };
            Sequencer.Enqueue(PlayCardRoutine(lastPlay));
        }

        void OnCopied(BattleEvent e)
        {
            var origin = pendingCopyOrigin;
            pendingCopyOrigin = null;
            if (origin == null || origin.Dead || origin.Def != e.Card || !cards.Contains(origin))
                origin = cards.Find(x => x.Def == e.Card);

            var c = CreatePending(e.Card);
            Insert(e.Index, c, e);
            Sequencer.Enqueue(CopyRoutine(c, origin));
        }

        void OnBurned(BattleEvent e)
        {
            var c = TakeAt(e.Index, e);
            if (c != null) Sequencer.Enqueue(BurnRoutine(c));
        }

        void OnJackpot()
        {
            // 잭팟은 손패의 기본 카드를 강화 카드로 '교체'한다 (개별 인덱스 없음) → Core와 비교해 논리 정의만 즉시 교체.
            var hand = Battle.Hand;
            for (int i = 0; i < cards.Count && i < hand.Count; i++)
                if (cards[i].Def != hand[i]) cards[i].Def = hand[i];
            Sequencer.Enqueue(JackpotRoutine());
        }

        HandCard CreatePending(CardDef def)
        {
            var c = HandCard.Create(cardRoot, def);
            c.InLayout = false;
            c.Alpha = 0f;
            c.SetPose(VentPos(), 0f, 0.3f);
            return c;
        }

        void Insert(int index, HandCard c, BattleEvent e)
        {
            if (index < 0 || index > cards.Count)
            {
                Debug.LogWarning($"[HandView] 이벤트 인덱스가 손패 범위를 벗어남: {e} (뷰 {cards.Count}장)");
                index = Mathf.Clamp(index, 0, cards.Count);
            }
            cards.Insert(index, c);
        }

        HandCard TakeAt(int index, BattleEvent e)
        {
            if (index < 0 || index >= cards.Count)
            {
                Debug.LogWarning($"[HandView] 이벤트 인덱스가 손패 범위를 벗어남: {e} (뷰 {cards.Count}장)");
                return null;
            }
            var c = cards[index];
            cards.RemoveAt(index);
            if (c == copySource) copySource = null;
            if (c == hovered) hovered = null;
            c.InLayout = false;
            c.Scripted = true;
            detached.Add(c);
            return c;
        }

        void Validate()
        {
            var b = Battle;
            if (b == null) return;
            bool ok = cards.Count == b.Hand.Count;
            for (int i = 0; ok && i < cards.Count; i++) ok = cards[i].Def == b.Hand[i];
            if (ok) return;
            Debug.LogWarning($"[HandView] 손패 동기화 불일치 (뷰 {cards.Count}장 / 코어 {b.Hand.Count}장) → 재구성");
            Rebuild();
        }

        void Rebuild()
        {
            StopAllCoroutines();
            fx.Clear();
            foreach (var c in cards) c.Kill();
            foreach (var c in detached) c.Kill();
            cards.Clear();
            detached.Clear();
            copySource = null;
            pendingCopyOrigin = null;
            hovered = null;
            gainBatch = null;
            lastPlay = null;

            var b = Battle;
            if (b == null) return;
            foreach (var def in b.Hand)
            {
                var c = HandCard.Create(cardRoot, def);
                c.InLayout = true;
                cards.Add(c);
            }
            Layout(false);
            foreach (var c in cards) c.SnapToTarget();
        }

        // ───────────── 입력 ─────────────

        bool BattleRunning => Game.Run != null && Game.Run.Phase == RunPhase.Battle && Battle != null;
        bool CanAct => BattleRunning && !Game.InputLocked && Battle.Phase == BattlePhase.Action;

        bool IsPlayable(int i)
        {
            var b = Battle;
            return b.CanPlay(i) && (!b.Hand[i].CopiesCard || b.HasCopyTarget(i));
        }

        bool AnyPlayable()
        {
            for (int i = 0; i < Battle.Hand.Count; i++)
                if (IsPlayable(i)) return true;
            return false;
        }

        void OnCardClicked(HandCard card, PointerEventData.InputButton button)
        {
            if (button == PointerEventData.InputButton.Right) { CancelTargeting(); return; }
            if (button == PointerEventData.InputButton.Left) Activate(card);
        }

        void Activate(HandCard card)
        {
            if (!BattleRunning || Game.InputLocked) return;
            int i = cards.IndexOf(card);
            if (i < 0 || !card.InLayout) return;
            if (!CanAct)
            {
                card.Shake();
                return;
            }

            if (copySource != null)
            {
                if (card == copySource) { CancelTargeting(); return; }
                if (!Battle.IsValidCopyTarget(Battle.Hand[i])) { card.Shake(); return; }
                var joker = copySource;
                copySource = null;
                pendingCopyOrigin = card;
                if (!Game.RequestPlayCard(cards.IndexOf(joker), i))
                {
                    pendingCopyOrigin = null;
                    joker.Shake();
                }
                return;
            }

            if (!IsPlayable(i))
            {
                card.Shake();
                if (Battle.Hand[i].Cost > Battle.Ap) card.FlashBadge();
                return;
            }
            if (Battle.Hand[i].CopiesCard) { copySource = card; return; }
            Game.RequestPlayCard(i);
        }

        void CancelTargeting() => copySource = null;

        void PressEndTurn()
        {
            if (!CanAct) return;
            CancelTargeting();
            Game.RequestEndTurn();
        }

        void HandleKeys()
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)) CancelTargeting();
            if (!BattleRunning || Game.InputLocked) return;
            for (int k = 0; k < Battle.HandLimit; k++)
            {
                if (!Input.GetKeyDown(KeyCode.Alpha1 + k) && !Input.GetKeyDown(KeyCode.Keypad1 + k)) continue;
                if (k < cards.Count) Activate(cards[k]);
                return;
            }
            if (Input.GetKeyDown(KeyCode.E)) PressEndTurn();
        }

        // ───────────── 매 프레임 ─────────────

        void Update()
        {
            if (Battle == null || Game.Run == null) return;
            if (copySource != null && (!CanAct || !cards.Contains(copySource) || !IsPlayable(cards.IndexOf(copySource))))
                copySource = null;

            HandleKeys();
            bool canHover = BattleRunning && !Game.InputLocked;
            Layout(canHover);
            UpdateCards(Time.deltaTime);
            UpdateEndTurn(Time.deltaTime);
            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, copySource != null ? 1f : 0f, Time.deltaTime * 8f);
        }

        void Layout(bool canHover)
        {
            visible.Clear();
            foreach (var c in cards)
                if (c.InLayout) visible.Add(c);
            int n = visible.Count;
            float spacing = n <= 1 ? MaxSpacing : Mathf.Min(MaxSpacing, HandWidth / n);
            float baseScale = Mathf.Min(1f, (spacing - Gap) / HandCard.Width);
            float baseY = BottomMargin + HandCard.Height * 0.5f * baseScale;

            hovered = null;
            if (canHover)
                for (int r = 0; r < n && r < hits.Count; r++)
                    if (hits[r].IsOver && hits[r].Card == visible[r]) hovered = visible[r];

            slotX.Clear();
            for (int r = 0; r < n; r++)
            {
                float off = (r - (n - 1) * 0.5f) * spacing;
                float t = off / ArcHalfWidth;
                slotX.Add(HandCenterX + off);
                var c = visible[r];
                c.TargetPos = new Vector2(HandCenterX + off, baseY - ArcDrop * t * t);
                c.TargetRot = -t * ArcAngle;
                c.TargetScale = baseScale;
            }

            if (hovered != null && hovered != copySource)
                Focus(visible.IndexOf(hovered), HoverScale, HoverBottom + HandCard.Height * 0.5f * HoverScale, spacing, baseScale);
            if (copySource != null && copySource.InLayout)
                Focus(visible.IndexOf(copySource), JokerScale, baseY + JokerLift + HandCard.Height * 0.5f * (JokerScale - baseScale), spacing, baseScale);

            float restHeight = BottomMargin + HandCard.Height * baseScale + 14f;
            for (int r = 0; r < hits.Count; r++)
            {
                var hit = hits[r];
                bool on = r < n;
                if (hit.gameObject.activeSelf != on) hit.gameObject.SetActive(on);
                hit.Card = on ? visible[r] : null;
                if (!on) continue;
                hit.Rect.anchoredPosition = new Vector2(slotX[r], 0f);
                hit.Rect.sizeDelta = new Vector2(spacing, visible[r] == hovered || visible[r] == copySource ? 440f : restHeight);
            }

            // 그리는 순서: 손패 순서 → 조커 → 호버 → 연출 중인 카드
            order.Clear();
            foreach (var c in cards)
                if (c != hovered && c != copySource) order.Add(c);
            if (copySource != null) order.Add(copySource);
            if (hovered != null && hovered != copySource) order.Add(hovered);
            order.AddRange(detached);
            for (int i = 0; i < order.Count; i++)
                if (order[i].Rect.GetSiblingIndex() != i) order[i].Rect.SetSiblingIndex(i);
        }

        void Focus(int rank, float scale, float centerY, float spacing, float baseScale)
        {
            if (rank < 0) return;
            var f = visible[rank];
            float overlap = (scale + baseScale) * HandCard.Width * 0.5f + Gap - spacing;
            if (overlap > 0f)
            {
                for (int j = 0; j < visible.Count; j++)
                {
                    int d = j - rank;
                    if (d == 0) continue;
                    int ad = Mathf.Abs(d);
                    float fall = ad == 1 ? 1f : ad == 2 ? 0.45f : 0.2f;
                    visible[j].TargetPos.x += Mathf.Sign(d) * overlap * 0.7f * fall;
                }
            }
            float half = HandCard.Width * 0.5f * scale;
            f.TargetPos = new Vector2(Mathf.Clamp(slotX[rank], HandLeft + half, HandRight - half), centerY);
            f.TargetRot = 0f;
            f.TargetScale = scale;
        }

        void UpdateCards(float dt)
        {
            var b = Battle;
            bool running = BattleRunning;
            bool action = running && b.Phase == BattlePhase.Action;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);

            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i];
                c.SetKey(i);
                var def = i < b.Hand.Count ? b.Hand[i] : c.Def;
                bool playable = action && i < b.Hand.Count && IsPlayable(i);
                c.Badge = !action ? HandBadge.Neutral : def.Cost <= b.Ap ? HandBadge.Ready : HandBadge.Blocked;

                if (copySource != null)
                {
                    if (c == copySource)
                    {
                        c.DimTarget = 0f;
                        c.GlowColor = JokerPurple;
                        c.GlowTarget = 0.95f;
                    }
                    else if (Battle.IsValidCopyTarget(def))
                    {
                        c.DimTarget = 0f;
                        c.GlowColor = JokerPurple;
                        c.GlowTarget = c == hovered ? 1f : 0.3f + 0.4f * pulse;
                    }
                    else
                    {
                        c.DimTarget = 0.62f;
                        c.GlowTarget = 0f;
                    }
                }
                else
                {
                    c.DimTarget = !running ? 0.35f : !action ? 0.22f : playable ? 0f : 0.52f;
                    c.GlowColor = def.Upgraded ? Theme.Gold : Theme.SymbolColor(def.Symbol);
                    c.GlowTarget = c == hovered ? (playable || !action ? 0.7f : 0.3f) : playable ? 0.22f : 0f;
                }
                c.Tick(dt);
            }
            foreach (var c in detached) c.Tick(dt);
        }

        void UpdateEndTurn(float dt)
        {
            bool can = CanAct;
            if (endTurn.interactable != can) endTurn.interactable = can;
            bool urge = can && copySource == null && !AnyPlayable();
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.5f);
            float glowA = urge ? 0.35f + 0.45f * wave : can ? 0.14f : 0f;
            var cur = endGlow.color;
            endGlow.color = new Color(1f, 0.42f, 0.18f, Mathf.MoveTowards(cur.a, glowA, dt * 3f));
            float s = urge ? 1f + 0.04f * wave : 1f;
            endRoot.localScale = Vector3.Lerp(endRoot.localScale, new Vector3(s, s, 1f), 1f - Mathf.Exp(-12f * dt));
            endLabel.color = can ? (urge ? Color.Lerp(Theme.Text, Theme.Gold, wave) : Theme.Text) : Theme.TextDim;
        }

        // ───────────── 연출 (Sequencer) ─────────────
        // 각 루틴은 첫 프레임을 양보한다: 큐가 비어 있으면 Enqueue 즉시 실행되므로,
        // 같은 요청에서 이어지는 이벤트(추가 획득, 도박 실패 등)가 모두 들어온 뒤 시작하기 위함.

        IEnumerator PlayGainBatch(GainBatch batch)
        {
            yield return null;
            int k = 0;
            foreach (var c in batch.Cards) StartCoroutine(FlyIn(c, k++ * GainStagger));
            foreach (var def in batch.Overflow) StartCoroutine(OverflowRoutine(def, k++ * GainStagger));
            if (k == 0) yield break;
            yield return new WaitForSeconds((k - 1) * GainStagger + GainFlight + 0.02f);
        }

        IEnumerator FlyIn(HandCard c, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (c.Dead) yield break;
            var start = VentPos();
            float rot0 = UnityEngine.Random.Range(-30f, 30f);
            c.InLayout = true;
            c.Scripted = true;
            c.SetPose(start, rot0, 0.3f);
            fx.Glow(ToWorld(start), Theme.Gold, 50f, 200f, 0.25f, 0.65f);

            yield return Anim(GainFlight, t =>
            {
                var target = c.TargetPos;
                var mid = Vector2.Lerp(start, target, 0.35f) + new Vector2(0f, 70f);
                float e = Ease.OutCubic(t);
                c.SetPose(Bezier(start, mid, target, e), Mathf.LerpAngle(rot0, c.TargetRot, e), Mathf.Lerp(0.3f, c.TargetScale, e));
                c.Alpha = Mathf.Clamp01(t * 6f);
            }, c);
            if (c.Dead) yield break;
            c.Alpha = 1f;
            c.Scripted = false;
            c.Punch(2.4f);
            fx.Glow(c.Rect.position, Theme.SymbolColor(c.ShownDef.Symbol), 120f, 280f, 0.25f, 0.45f);
        }

        IEnumerator OverflowRoutine(CardDef def, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            var c = HandCard.Create(cardRoot, def);
            c.Scripted = true;
            detached.Add(c);
            var start = VentPos();
            var stop = start + new Vector2(0f, -120f);
            c.Alpha = 0f;
            c.SetPose(start, 0f, 0.3f);
            yield return Anim(0.18f, t =>
            {
                float e = Ease.OutCubic(t);
                c.SetPose(Vector2.Lerp(start, stop, e), Mathf.Sin(t * 25f) * 6f, Mathf.Lerp(0.3f, 0.55f, e));
                c.Alpha = Mathf.Clamp01(t * 5f);
                c.SetFlash(Theme.Gold, 0.6f * t);
            }, c);
            if (c.Dead) yield break;
            var w = c.Rect.position;
            fx.Glow(w, Theme.Gold, 60f, 240f, 0.3f, 0.9f);
            fx.Stars(w, Theme.Gold, 6, 90f, 0.35f, 20f);
            fx.FloatText(w, "칩 +1", Theme.Gold, 30, 70f, 0.7f, ProceduralArt.SymbolIcon(SymbolType.GoldenChip));
            yield return Anim(0.08f, t => c.SetPose(stop, 0f, Mathf.Lerp(0.55f, 0.05f, t)), c);
            RemoveDetached(c);
        }

        IEnumerator PlayCardRoutine(PlayFx play)
        {
            yield return null;
            var c = play.Card;
            if (c.Dead) yield break;
            var def = play.Def;
            var sym = Theme.SymbolColor(def.Symbol);
            c.DimTarget = 0f;
            c.GlowColor = def.CopiesCard ? JokerPurple : def.Upgraded ? Theme.Gold : sym;
            c.GlowTarget = 0.9f;

            Vector2 p0 = c.Pos;
            float r0 = c.Rot, s0 = c.Scale;
            float s1 = Mathf.Max(s0, 1.1f);
            var lift = new Vector2(p0.x, Mathf.Max(p0.y + 50f, 230f));
            yield return Anim(0.1f, t =>
                c.SetPose(Vector2.Lerp(p0, lift, Ease.OutQuad(t)), Mathf.LerpAngle(r0, 0f, t), Mathf.Lerp(s0, s1, t)), c);
            if (c.Dead) yield break;

            if (def.Damage > 0)
            {
                var target = DealerPos();
                if (play.Failed)
                {
                    // 불발: 딜러에게 가다 멈추고, 떨며 잿빛으로 떨어진다
                    var stop = Vector2.Lerp(lift, target, 0.45f);
                    yield return Anim(0.15f, t =>
                        c.SetPose(Vector2.Lerp(lift, stop, Ease.OutCubic(t)), -8f * t, Mathf.Lerp(s1, 0.8f, t)), c);
                    if (c.Dead) yield break;
                    fx.Glow(c.Rect.position, new Color(0.5f, 0.5f, 0.55f), 80f, 260f, 0.3f, 0.6f);
                    yield return Anim(0.19f, t =>
                    {
                        float e = Ease.InQuad(t);
                        c.SetPose(stop + new Vector2(Mathf.Sin(t * 40f) * 12f * (1f - t), -170f * e), Mathf.Lerp(-8f, 35f, e), Mathf.Lerp(0.8f, 0.6f, t));
                        c.SetFlash(new Color(0.08f, 0.08f, 0.1f), 0.65f * t);
                        c.Alpha = 1f - e;
                    }, c);
                }
                else
                {
                    float spin = target.x < lift.x ? 18f : -18f;
                    yield return Anim(0.2f, t =>
                    {
                        float e = Ease.InQuad(t);
                        c.SetPose(Vector2.Lerp(lift, target, e) + new Vector2(0f, 50f * Mathf.Sin(t * Mathf.PI)), spin * e, Mathf.Lerp(s1, 0.4f, e));
                        c.Alpha = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
                    }, c);
                    var w = ToWorld(target);
                    fx.Glow(w, sym, 80f, 380f, 0.3f, 0.9f);
                    fx.Glow(w, Color.white, 40f, 170f, 0.18f, 0.8f);
                    fx.Stars(w, Color.Lerp(sym, Color.white, 0.4f), 7, 130f, 0.35f);
                }
            }
            else
            {
                // 방어/버프: 위로 떠오르며 빛으로 흩어진다
                var tone = def.CopiesCard ? JokerPurple : def.Block > 0 ? Theme.Steel : def.Upgraded ? Theme.Gold : sym;
                fx.Glow(c.Rect.position, tone, 120f, 440f, 0.35f, 0.55f);
                fx.Stars(c.Rect.position, Color.Lerp(tone, Color.white, 0.35f), 6, 160f, 0.4f);
                yield return Anim(0.28f, t =>
                {
                    float e = Ease.OutCubic(t);
                    c.SetPose(lift + new Vector2(0f, 110f * e), 0f, Mathf.Lerp(s1, s1 * 1.18f, e));
                    c.SetFlash(tone, 0.55f * (1f - t));
                    c.Alpha = 1f - Ease.InQuad(t);
                }, c);
            }
            RemoveDetached(c);
        }

        IEnumerator CopyRoutine(HandCard c, HandCard origin)
        {
            yield return null;
            if (c.Dead) yield break;
            bool fromOrigin = origin != null && !origin.Dead && origin.InLayout;
            Vector2 start = fromOrigin ? origin.Pos : VentPos();
            float rot0 = fromOrigin ? origin.Rot : 0f;
            float s0 = fromOrigin ? origin.Scale : 0.4f;

            c.InLayout = true;
            c.Scripted = true;
            c.Alpha = 0f;
            c.SetPose(start, rot0, s0);
            c.ForceGlow(JokerPurple, 1f);
            var w = ToWorld(start);
            fx.Glow(w, JokerPurple, 100f, 400f, 0.35f, 0.85f);
            fx.Stars(w, JokerLight, 8, 150f, 0.4f);

            yield return Anim(0.34f, t =>
            {
                float e = Ease.OutCubic(t);
                var target = c.TargetPos;
                var mid = Vector2.Lerp(start, target, 0.5f) + new Vector2(0f, 120f);
                c.SetPose(Bezier(start + new Vector2(0f, 30f), mid, target, e), Mathf.LerpAngle(rot0, c.TargetRot, e), Mathf.Lerp(s0 * 1.08f, c.TargetScale, e));
                c.Alpha = Mathf.Clamp01(t * 5f);
                c.SetFlash(JokerLight, 0.8f * (1f - t));
                if (fromOrigin && !origin.Dead) origin.SetFlash(JokerPurple, 0.6f * (1f - t));
            }, c);
            if (fromOrigin && !origin.Dead) origin.SetFlash(Color.clear, 0f);
            if (c.Dead) yield break;
            c.SetFlash(Color.clear, 0f);
            c.Alpha = 1f;
            c.Scripted = false;
            c.Punch(2f);
        }

        IEnumerator BurnRoutine(HandCard c)
        {
            yield return null;
            if (c.Dead) yield break;
            var fire = new Color(1f, 0.45f, 0.1f);
            var ember = new Color(0.35f, 0.02f, 0.02f);
            c.DimTarget = 0f;
            c.GlowColor = fire;
            c.GlowTarget = 1f;
            Vector2 p0 = c.Pos;
            float r0 = c.Rot, s0 = c.Scale;
            fx.Embers(c.Rect.position, new Vector2(150f * s0, 210f * s0), 16, 0.65f);

            yield return Anim(0.16f, t =>
            {
                c.SetPose(p0 + new Vector2(Mathf.Sin(t * 50f) * 7f, 12f * t), r0, s0 * (1f + 0.06f * t));
                c.SetFlash(fire, 0.55f * t);
            }, c);
            if (c.Dead) yield break;
            fx.Glow(c.Rect.position, fire, 160f, 400f, 0.4f, 0.8f);
            yield return Anim(0.3f, t =>
            {
                float e = Ease.InQuad(t);
                c.SetPose(p0 + new Vector2(0f, 12f + 50f * e), r0 + 25f * e, s0 * 1.06f * Mathf.Lerp(1f, 0.25f, e));
                c.SetFlash(Color.Lerp(fire, ember, t), 0.55f + 0.4f * t);
                c.Alpha = 1f - e;
            }, c);
            RemoveDetached(c);
        }

        IEnumerator JackpotRoutine()
        {
            yield return null;
            var targets = cards.FindAll(x => x.InLayout && !x.Dead);
            int n = targets.Count;
            float stagger = n > 1 ? Mathf.Min(0.05f, 0.18f / (n - 1)) : 0f;
            fx.Sweep(ToWorld(new Vector2(HandCenterX - 660f, 170f)), ToWorld(new Vector2(HandCenterX + 660f, 170f)),
                new Color(1f, 0.88f, 0.5f, 0.85f), new Vector2(130f, 560f), 0.5f);
            for (int i = 0; i < n; i++) StartCoroutine(JackpotCard(targets[i], i * stagger));
            yield return new WaitForSeconds(Mathf.Min(0.66f, Mathf.Max(0, n - 1) * stagger + JackpotCardTime));
        }

        IEnumerator JackpotCard(HandCard c, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (c.Dead) yield break;
            var flash = new Color(1f, 0.9f, 0.55f);
            c.ForceGlow(Theme.Gold, 1f);
            c.Punch(2.6f);
            yield return Anim(0.18f, t => c.SetFlash(flash, 0.85f * Ease.OutQuad(t)), c);
            if (c.Dead) yield break;
            if (c.ShownDef != c.Def)
            {
                c.ShowDef(c.Def);
                fx.Stars(c.Rect.position, Theme.Gold, 7, 130f * c.Scale, 0.4f);
            }
            yield return Anim(0.28f, t => c.SetFlash(Theme.Gold, 0.85f * (1f - t)), c);
            if (!c.Dead) c.SetFlash(Color.clear, 0f);
        }

        // ───────────── 유틸 ─────────────

        void RemoveDetached(HandCard c)
        {
            detached.Remove(c);
            c.Kill();
        }

        static IEnumerator Anim(float duration, Action<float> step, HandCard guard)
        {
            float t = 0f;
            while (t < duration)
            {
                if (guard != null && guard.Dead) yield break;
                step(t / duration);
                yield return null;
                t += Time.deltaTime;
            }
            if (guard == null || !guard.Dead) step(1f);
        }

        static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        /// <summary>슬롯 머신 배출구 (카드 출발점).</summary>
        Vector2 VentPos() => LayerToCards(Rig.WorldToLayer(Rig.SlotAnchor.TransformPoint(SlotMachineView.CardExitLocal), Rig.HandLayer));

        /// <summary>딜러 가슴께 (공격 카드 목적지).</summary>
        Vector2 DealerPos() => LayerToCards(Rig.WorldToLayer(Rig.DealerAnchor.position + new Vector3(0f, 1.2f, 0f), Rig.HandLayer));

        Vector2 LayerToCards(Vector2 p) => cardRoot.InverseTransformPoint(Rig.HandLayer.TransformPoint(p));

        Vector3 ToWorld(Vector2 cardsLocal) => cardRoot.TransformPoint(cardsLocal);
    }
}
