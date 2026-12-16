using System.Collections;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 상점 모듈: 전투 승리 → 일어나 1인칭으로 상점 구역을 걷고 → 칩으로 구매 → 테이블 복귀 표식에서 E → 앉은 뒤 다음 전투.
    ///
    /// 흐름: Seated → (Shop 페이즈 + 연출 끝) Rising → Walking → (E @ 테이블) Sitting → RequestLeaveShop.
    /// AutoPilot처럼 걷지 않고 바로 RequestLeaveShop이 오면 BattleStarted에서 좌석으로 돌아간다.
    /// 상점 중에는 손패·슬롯 UI 레이어를 CanvasGroup으로 숨긴다.
    /// </summary>
    public sealed class ShopView : GameModule
    {
        const float Reach = 2.5f;
        static readonly Vector3 StandEye = new Vector3(0f, FirstPersonController.EyeHeight, -4.4f);
        const float StandYaw = 180f, StandPitch = 8f;

        enum Mode { Seated, Rising, Walking, Sitting }

        Mode mode = Mode.Seated;
        ShopRoom room;
        FirstPersonController fp;
        Coroutine flow;

        // UI
        CanvasGroup uiGroup;
        Text banner;
        RectTransform tooltip;
        Text tipTitle, tipDesc, tipPrice, tipAction;
        CanvasGroup handGroup, slotGroup;
        int aimed = int.MinValue;

        protected override void Build()
        {
            room = new ShopRoom(Rig.World);
            var player = new GameObject("ShopPlayer");
            player.transform.SetParent(Rig.World, false);
            fp = player.AddComponent<FirstPersonController>();
            fp.Pivot = Rig.CameraPivot;
            BuildUi();
            handGroup = LayerGroup(Rig.HandLayer);
            slotGroup = LayerGroup(Rig.SlotUiLayer);
        }

        static CanvasGroup LayerGroup(RectTransform layer)
        {
            var g = layer.GetComponent<CanvasGroup>();
            return g != null ? g : layer.gameObject.AddComponent<CanvasGroup>();
        }

        void BuildUi()
        {
            var rootRt = UIFactory.Rect(Rig.HudLayer, "ShopUI");
            UIFactory.Stretch(rootRt);
            uiGroup = rootRt.gameObject.AddComponent<CanvasGroup>();
            uiGroup.alpha = 0f;
            uiGroup.blocksRaycasts = false;

            var cross = UIFactory.PixelImage(rootRt, "Crosshair", ShopArt.Crosshair);
            UIFactory.Place(cross.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, cross.rectTransform.sizeDelta);

            // 상단 배너
            var bannerBg = UIFactory.Image(rootRt, "Banner", Color.white, HudArt.Panel(Theme.Panel, Theme.PanelBorder));
            bannerBg.raycastTarget = false;
            UIFactory.Place(bannerBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(880f, 78f));
            banner = UIFactory.Text(bannerBg.transform, "Text", "", 33, Theme.Gold);
            UIFactory.Stretch(banner.rectTransform);

            // 툴팁 (조준점 아래)
            var tipBg = UIFactory.Image(rootRt, "Tooltip", Color.white, HudArt.Panel(Theme.Panel, Theme.PanelBorder));
            tipBg.raycastTarget = false;
            tooltip = tipBg.rectTransform;
            UIFactory.Place(tooltip, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(660f, 230f));
            tipTitle = TipLine("Title", 44, Theme.Gold, -18f);
            tipDesc = TipLine("Desc", 33, Theme.Text, -76f);
            tipPrice = TipLine("Price", 33, Theme.Brass, -122f);
            tipAction = TipLine("Action", 33, Theme.Neon, -168f);
            tooltip.gameObject.SetActive(false);
        }

        Text TipLine(string name, int size, Color color, float y)
        {
            var t = UIFactory.Text(tooltip, name, "", size, color);
            UIFactory.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(620f, 50f));
            return t;
        }

        // ───────────── 이벤트 ─────────────

        protected override void OnRunPhaseChanged(RunPhase phase)
        {
            if (phase == RunPhase.Shop)
            {
                room.Stock(Game.Run.Shop.Items);
                RefreshStock();
                Restart(EnterShop());
            }
            else if (mode == Mode.Rising || mode == Mode.Walking) Restart(ReturnToSeat(0.5f, false));
            else if (mode == Mode.Seated) ResetToSeat();
        }

        protected override void OnBattleStarted(Battle battle)
        {
            // 새 런·다음 층: 서 있으면 좌석으로 돌아가고, 아니면 좌석 자세로 맞춘다
            if (mode == Mode.Rising || mode == Mode.Walking) Restart(ReturnToSeat(0.5f, false));
            else if (mode == Mode.Seated) ResetToSeat();
        }

        protected override void OnStateChanged()
        {
            if (Game.Run.Phase != RunPhase.Shop) return;
            RefreshStock();
        }

        void Start() => Game.ItemBought += OnItemBought;
        void OnDestroy() { if (Game != null) Game.ItemBought -= OnItemBought; }

        void OnItemBought(int index)
        {
            var d = room.Displays.Find(x => x.Index == index);
            if (d != null) StartCoroutine(room.Vanish(d, true));
            int price = Game.Run.Shop.Items[index].Price;
            StartCoroutine(FloatText($"-{price} 칩", Theme.Gold));
            aimed = int.MinValue; // 툴팁 갱신
        }

        void RefreshStock()
        {
            var items = Game.Run.Shop.Items;
            foreach (var d in room.Displays)
                if (items[d.Index].Sold && !d.Gone) StartCoroutine(room.Vanish(d, false));
            banner.text = $"상점 — 칩 {Game.Run.Player.Chips}   ·   승리 보상 +{Game.Run.LastWinChips}";
            aimed = int.MinValue;
        }

        // ───────────── 흐름 ─────────────

        void Restart(IEnumerator routine)
        {
            StopFlow();
            flow = StartCoroutine(routine);
        }

        void StopFlow()
        {
            if (flow != null) StopCoroutine(flow);
            flow = null;
        }

        IEnumerator EnterShop()
        {
            while (Game.InputLocked) yield return null; // 승리 연출이 끝날 때까지
            if (Game.Run.Phase != RunPhase.Shop) yield break;
            mode = Mode.Rising;
            SetBattleUi(false);
            var targetRot = Quaternion.Euler(StandPitch, StandYaw, 0f);
            yield return Tween(StandEye, targetRot, 0.9f);
            fp.Begin(StandEye, StandYaw, StandPitch);
            mode = Mode.Walking;
            SetShopUi(true);
            flow = null;
        }

        /// <summary>좌석으로 돌아간다. leave=true면 앉은 다음 다음 전투를 요청한다 (순서: 앉기 → 요청).</summary>
        IEnumerator ReturnToSeat(float duration, bool leave)
        {
            mode = Mode.Sitting;
            fp.End();
            SetShopUi(false);
            yield return Tween(SceneRig.SeatPosition, SeatRotation, duration);
            ResetPose();
            if (leave)
                while (Game.Run.Phase == RunPhase.Shop && !Game.RequestLeaveShop()) yield return null;
            flow = null;
        }

        static Quaternion SeatRotation => Quaternion.LookRotation(SceneRig.SeatLookAt - SceneRig.SeatPosition);

        /// <summary>전투용 상태로 완전히 되돌린다: 좌석 자세, 카메라 로컬 0, 컨트롤러·커서 해제, 상점 UI 끄고 전투 UI 켬.</summary>
        void ResetToSeat()
        {
            StopFlow();
            ResetPose();
        }

        void ResetPose()
        {
            fp.End();
            Rig.CameraPivot.position = SceneRig.SeatPosition;
            Rig.CameraPivot.rotation = SeatRotation;
            Rig.Camera.transform.localPosition = Vector3.zero;
            Rig.Camera.transform.localRotation = Quaternion.identity;
            SetShopUi(false);
            SetBattleUi(true);
            mode = Mode.Seated;
        }

        IEnumerator Tween(Vector3 pos, Quaternion rot, float duration)
        {
            var p0 = Rig.CameraPivot.position;
            var r0 = Rig.CameraPivot.rotation;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                // 일어설 때 살짝 위로 솟는 호
                Rig.CameraPivot.position = Vector3.Lerp(p0, pos, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.15f;
                Rig.CameraPivot.rotation = Quaternion.Slerp(r0, rot, k);
                yield return null;
            }
            Rig.CameraPivot.position = pos;
            Rig.CameraPivot.rotation = rot;
        }

        void SetShopUi(bool on)
        {
            uiGroup.alpha = on ? 1f : 0f;
            if (!on) { tooltip.gameObject.SetActive(false); aimed = int.MinValue; }
        }

        void SetBattleUi(bool on)
        {
            foreach (var g in new[] { handGroup, slotGroup })
            {
                g.alpha = on ? 1f : 0f;
                g.blocksRaycasts = on;
                g.interactable = on;
            }
        }

        // ───────────── 매 프레임 ─────────────

        void Update()
        {
            room.Tick(Rig.CameraPivot.position, Time.time);
            if (mode != Mode.Walking || Game.Run.Phase != RunPhase.Shop) return;

            int target = Aim();
            UpdateTooltip(target);
            if (target != int.MinValue && Input.GetKeyDown(KeyCode.E))
            {
                if (target == ShopTarget.SeatIndex) Restart(ReturnToSeat(0.8f, true));
                else Game.RequestBuy(target);
            }
        }

        /// <summary>화면 중앙 광선으로 Reach 안의 대상. 없으면 int.MinValue.</summary>
        int Aim()
        {
            var ray = Rig.Camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var hits = Physics.RaycastAll(ray, Reach, ~0, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            int result = int.MinValue;
            float wall = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(fp.transform)) continue;
                var st = h.collider.GetComponent<ShopTarget>();
                if (st == null) { if (!h.collider.isTrigger) wall = Mathf.Min(wall, h.distance); continue; }
                if (h.distance < best) { best = h.distance; result = st.Index; }
            }
            return best <= wall ? result : int.MinValue;
        }

        void UpdateTooltip(int target)
        {
            if (target == aimed) return;
            // 이전 대상 밝기 복구
            foreach (var d in room.Displays) if (!d.Gone) room.SetDim(d, false);
            aimed = target;
            if (target == int.MinValue) { tooltip.gameObject.SetActive(false); return; }
            tooltip.gameObject.SetActive(true);

            if (target == ShopTarget.SeatIndex)
            {
                tipTitle.text = "테이블로 돌아가기";
                tipDesc.text = "딜러가 기다리고 있다";
                tipPrice.text = "";
                tipAction.text = $"E: 다음 전투 ({Game.Run.Floor + 2}층)";
                tipAction.color = Theme.Neon;
                return;
            }

            var item = Game.Run.Shop.Items[target];
            bool can = Game.Run.CanBuy(target);
            tipTitle.text = item.Title;
            tipDesc.text = item.Description;
            tipPrice.text = $"가격 {item.Price} 칩";
            bool poor = Game.Run.Player.Chips < item.Price;
            tipAction.text = can ? "E: 구매" : poor ? "칩 부족" : "구매 불가";
            tipAction.color = can ? Theme.Neon : Theme.Blood;
            var disp = room.Displays.Find(x => x.Index == target);
            if (disp != null && !can) room.SetDim(disp, true);
        }

        IEnumerator FloatText(string text, Color color)
        {
            var t = UIFactory.Text(Rig.FxLayer, "ShopFloat", text, 55, color);
            UIFactory.Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(400f, 80f));
            var outline = t.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(4f, -4f);
            for (float k = 0f; k < 1f; k += Time.deltaTime / 1f)
            {
                t.rectTransform.anchoredPosition = new Vector2(0f, 40f + k * 120f);
                var c = color; c.a = 1f - k * k;
                t.color = c;
                yield return null;
            }
            Destroy(t.gameObject);
        }
    }
}
