using System.Collections;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 상점 모듈 (ShopArea 프리팹 루트): 전투 승리 → 일어나 1인칭으로 상점 구역을 걷고 → 조준 + 좌클릭으로 구매 → E로 좌석 복귀 → 다음 전투.
    ///
    /// 흐름: Seated → (Shop 페이즈 + 승리 연출 끝) Rising → Walking → (E) Sitting → RequestLeaveShop.
    /// 상점 중에는 전투 UI 레이어(Hud/SlotUi/Hand)를 숨긴다.
    ///
    /// 전투 복귀 보장: 오토파일럿처럼 걷지 않고 바로 RequestLeaveShop/RequestNewRun이 와도
    /// BattleStarted·RunPhaseChanged에서 <see cref="ApplySeated"/>로 카메라(리그 위치·회전, 카메라 로컬 0),
    /// 전투 UI 레이어 알파, 상점 UI, 커서 잠금, 1인칭 충돌체를 전부 전투 상태로 되돌린다.
    /// </summary>
    public sealed class ShopModule : GameModule
    {
        enum Mode { Seated, Rising, Walking, Sitting }

        [SerializeField] ShopArea area;
        [SerializeField] FirstPersonController player;
        [Tooltip("씬의 ShopUi (Stage.OverlayLayer 아래). ShopInstaller가 연결한다")]
        [SerializeField] ShopUi ui;

        [Header("연출")]
        [Tooltip("조준 거리 (m)")]
        [SerializeField] float reach = 2.5f;
        [SerializeField] float riseDuration = 0.9f;
        [SerializeField] float sitDuration = 0.8f;
        [Tooltip("걷지 않고 바로 다음 전투가 시작됐을 때 좌석으로 돌아가는 시간")]
        [SerializeField] float quickSitDuration = 0.5f;
        [Tooltip("일어설 때·앉을 때 위로 솟는 호 높이 (m)")]
        [SerializeField] float arcHeight = 0.15f;

        const string WalkHint = "WASD 이동 · 마우스 시점 · 좌클릭 구매 · E 테이블로 돌아가기 · Esc 커서 해제";
        const string UnlockedHint = "좌클릭: 시점 잠금 · E 테이블로 돌아가기";
        const int NoTarget = int.MinValue, SeatTarget = -1;

        Mode mode = Mode.Seated;
        Coroutine flow;
        int aimed = NoTarget;
        bool hintLocked;

        // ───────────── 연결 ─────────────

        protected override void OnAttached()
        {
            if (area != null) area.ClearAll();
            ApplySeated();
        }

        protected override void OnRunPhaseChanged(RunPhase phase)
        {
            if (phase == RunPhase.Shop)
            {
                if (area != null) area.Stock(Game.Run.Shop.Items, Catalog);
                RefreshStock();
                Restart(EnterShop());
            }
            else ReturnForBattle();
        }

        protected override void OnBattleStarted(Battle battle) => ReturnForBattle();

        protected override void OnStateChanged()
        {
            if (Game.Run.Phase == RunPhase.Shop) RefreshStock();
        }

        protected override void OnItemBought(int index)
        {
            var d = area != null ? area.DisplayFor(index) : null;
            if (d != null) StartCoroutine(d.Vanish(true));
            int price = Game.Run.Shop.Items[index].Price;
            if (ui != null) StartCoroutine(ui.FloatText($"-{price} 칩", Theme.Gold, Stage.FxLayer));
            aimed = NoTarget; // 툴팁 갱신
        }

        void RefreshStock()
        {
            var run = Game.Run;
            if (area != null)
                foreach (var d in area.Displays)
                    if (run.Shop.Items[d.ItemIndex].Sold && !d.Gone) StartCoroutine(d.Vanish(false));
            if (ui != null) ui.SetBanner($"상점 — 칩 {run.Player.Chips}   ·   승리 보상 +{run.LastWinChips}");
            aimed = NoTarget;
        }

        /// <summary>
        /// 다음 전투(또는 새 런)가 시작됨: 서 있으면 좌석으로 돌아가고, 앉아 있으면 전투 상태를 다시 확정한다.
        /// 좌석 복귀 중(Sitting)이면 그 흐름이 끝에서 <see cref="ApplySeated"/>를 부른다.
        /// </summary>
        void ReturnForBattle()
        {
            switch (mode)
            {
                case Mode.Rising:
                case Mode.Walking:
                    Restart(ReturnToSeat(quickSitDuration, false));
                    break;
                case Mode.Seated:
                    StopFlow(); // 승리 연출을 기다리던 EnterShop 취소
                    ApplySeated();
                    break;
            }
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
            if (Game.Run.Phase != RunPhase.Shop || area == null || area.StandPoint == null) { flow = null; yield break; }

            mode = Mode.Rising;
            SetBattleUi(false);
            var stand = area.StandPoint;
            var euler = stand.rotation.eulerAngles;
            yield return MoveRig(stand.position, Quaternion.Euler(euler.x, euler.y, 0f), riseDuration);

            if (player != null) player.Begin(Stage.CameraRig.transform, Input, area, stand.position, euler.y, NormalizePitch(euler.x));
            mode = Mode.Walking;
            if (ui != null)
            {
                ui.SetVisible(true);
                ui.SetHint(WalkHint);
            }
            hintLocked = true;
            aimed = NoTarget;
            flow = null;
        }

        /// <summary>좌석으로 돌아간다. leave=true면 앉은 다음 다음 전투를 요청한다 (순서: 앉기 → 요청).</summary>
        IEnumerator ReturnToSeat(float duration, bool leave)
        {
            mode = Mode.Sitting;
            if (player != null) player.End();
            if (ui != null) ui.SetVisible(false);
            if (area != null) area.UndimAll();
            var seat = Stage.CameraRig.SeatPose;
            yield return MoveRig(seat.position, seat.rotation, duration);
            ApplySeated();
            flow = null; // 아래 RequestLeaveShop → BattleStarted가 이 흐름을 멈추지 않게
            if (leave)
                while (Game.Run.Phase == RunPhase.Shop && !Game.RequestLeaveShop()) yield return null;
        }

        /// <summary>전투 상태로 완전히 되돌린다: 좌석 자세 + 카메라 로컬 0, 1인칭·커서 해제, 상점 UI 숨김, 전투 UI 레이어 보이기.</summary>
        void ApplySeated()
        {
            if (player != null) player.End();
            else FirstPersonController.SetCursorLocked(false);
            if (Stage.CameraRig != null) Stage.CameraRig.SnapToSeat();
            if (ui != null) ui.SetVisible(false);
            if (area != null) area.UndimAll();
            SetBattleUi(true);
            aimed = NoTarget;
            mode = Mode.Seated;
        }

        void SetBattleUi(bool on)
        {
            foreach (var layer in new[] { Stage.HudLayer, Stage.SlotUiLayer, Stage.HandLayer })
                if (layer != null) Stage.SetLayerVisible(layer, on);
        }

        /// <summary>카메라 리그를 목표 자세로 (SmoothStep + 위로 솟는 호).</summary>
        IEnumerator MoveRig(Vector3 position, Quaternion rotation, float duration)
        {
            var rig = Stage.CameraRig.transform;
            var cam = Stage.WorldCamera.transform;
            var p0 = rig.position;
            var r0 = rig.rotation;
            cam.localPosition = Vector3.zero;
            cam.localRotation = Quaternion.identity;
            yield return Tween.Run(duration, k =>
            {
                rig.SetPositionAndRotation(Vector3.Lerp(p0, position, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arcHeight),
                    Quaternion.Slerp(r0, rotation, k));
            }, t => Mathf.SmoothStep(0f, 1f, t));
        }

        static float NormalizePitch(float x) => x > 180f ? x - 360f : x;

        // ───────────── 매 프레임 ─────────────

        void Update()
        {
            if (Game == null || Game.Run == null) return;
            if (area != null && Stage.CameraRig != null) area.Tick(Stage.CameraRig.transform.position, Time.time);
            if (mode != Mode.Walking || Game.Run.Phase != RunPhase.Shop) return;

            bool click = Input.Pressed("Shop/Lock");
            if (Input.Pressed("Shop/Unlock")) FirstPersonController.SetCursorLocked(false);
            else if (click && !FirstPersonController.CursorLocked)
            {
                FirstPersonController.SetCursorLocked(true);
                click = false; // 잠금용 클릭은 구매로 치지 않는다
            }
            bool locked = FirstPersonController.CursorLocked;
            if (ui != null && locked != hintLocked)
            {
                hintLocked = locked;
                ui.SetHint(locked ? WalkHint : UnlockedHint);
            }

            if (Input.Pressed("Shop/Interact"))
            {
                Restart(ReturnToSeat(sitDuration, true));
                return;
            }

            int target = Aim();
            UpdateTooltip(target);
            if (click && target >= 0) Game.RequestBuy(target);
        }

        /// <summary>화면 중앙 광선으로 reach 안의 대상 (진열 인덱스, 좌석 = -1). 벽 등에 가리면 없음.</summary>
        int Aim()
        {
            if (area == null) return NoTarget;
            var hits = Physics.RaycastAll(Stage.CenterRay, reach, ~0, QueryTriggerInteraction.Collide);
            float best = float.MaxValue, wall = float.MaxValue;
            int result = NoTarget;
            foreach (var h in hits)
            {
                if (player != null && h.collider.transform.IsChildOf(player.transform)) continue;
                int index = NoTarget;
                if (h.collider == area.SeatTarget) index = SeatTarget;
                else
                {
                    var d = area.DisplayOf(h.collider);
                    if (d != null && !d.Gone) index = d.ItemIndex;
                }
                if (index == NoTarget)
                {
                    if (!h.collider.isTrigger) wall = Mathf.Min(wall, h.distance);
                    continue;
                }
                if (h.distance < best) { best = h.distance; result = index; }
            }
            return best <= wall ? result : NoTarget;
        }

        void UpdateTooltip(int target)
        {
            if (target == aimed || ui == null) return;
            area.UndimAll();
            aimed = target;
            if (target == NoTarget) { ui.HideTooltip(); return; }

            var run = Game.Run;
            if (target == SeatTarget)
            {
                ui.ShowTooltip("테이블로 돌아가기", "딜러가 기다리고 있다", "", $"E: 다음 전투 ({run.Floor + 2}층)", Theme.Neon);
                return;
            }

            var item = run.Shop.Items[target];
            bool can = run.CanBuy(target);
            bool poor = run.Player.Chips < item.Price;
            ui.ShowTooltip(item.Title, item.Description, $"가격 {item.Price} 칩",
                can ? "좌클릭: 구매" : poor ? "칩 부족" : "구매 불가", can ? Theme.Neon : Theme.Blood);
            if (!can) area.DisplayFor(target)?.SetDim(true);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            FirstPersonController.SetCursorLocked(false);
        }
    }
}
