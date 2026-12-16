using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 상점 구역 (ShopArea 프리팹 루트, 씬의 World/ShopSpot 아래, 월드 z &lt; -4.5).
    /// 유물 3개는 뒷벽 앞 받침대(<see cref="relicSlots"/>), 심볼 상품(추가·강화·제거)은 왼쪽 카운터(<see cref="counterSlots"/>)에 놓인다.
    /// 상점 바닥(융단, 윗면 y 0)과 보이지 않는 SafetyFloor(방 전체를 y≈0으로 받침)는 이 프리팹에 있고,
    /// 방 벽·천장(x -6~6, z -9~5)은 Table 모듈 담당. 걷는 범위는 벽 안쪽으로 <see cref="ClampWalk"/>가 한 번 더 제한한다.
    /// </summary>
    public sealed class ShopArea : MonoBehaviour
    {
        [Header("상품 자리 (Slots/Slot0~6)")]
        [SerializeField] ShopDisplay[] relicSlots = new ShopDisplay[0];
        [SerializeField] ShopDisplay[] counterSlots = new ShopDisplay[0];

        [Header("지점")]
        [Tooltip("일어섰을 때 눈 위치·시선 (1인칭 시작 자세)")]
        [SerializeField] Transform standPoint;
        [Tooltip("테이블 복귀 표식 조준 트리거")]
        [SerializeField] Collider seatTarget;

        [Header("걷는 범위 (이 오브젝트 기준 로컬, 발 위치)")]
        [SerializeField] Vector3 walkMin = new Vector3(-5.7f, -3f, -2.2f);  // 월드 x -5.7, z -8.7
        [SerializeField] Vector3 walkMax = new Vector3(5.7f, 4f, 11.2f);   // 월드 x 5.7, z 4.7

        [Header("종류 표식 (추가 / 강화 / 제거)")]
        [SerializeField] Sprite addBadge;
        [SerializeField] Sprite upgradeBadge;
        [SerializeField] Sprite removeBadge;

        readonly List<ShopDisplay> active = new List<ShopDisplay>();

        public Transform StandPoint => standPoint;
        public Collider SeatTarget => seatTarget;
        public IReadOnlyList<ShopDisplay> Displays => active;

        /// <summary>모든 자리를 비운다 (편집용 미리보기 제거).</summary>
        public void ClearAll()
        {
            active.Clear();
            foreach (var d in relicSlots) if (d != null) d.Clear();
            foreach (var d in counterSlots) if (d != null) d.Clear();
        }

        /// <summary>방문마다 진열을 새로 놓는다. 유물은 받침대, 나머지는 카운터 순서대로.</summary>
        public void Stock(IReadOnlyList<ShopItem> items, VisualCatalog catalog)
        {
            ClearAll();
            int relic = 0, counter = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                ShopDisplay d;
                Sprite sprite;
                if (item.Kind == ShopItemKind.Relic)
                {
                    if (relic >= relicSlots.Length) continue;
                    d = relicSlots[relic++];
                    sprite = catalog != null ? catalog.RelicIcon(item.Relic) : null;
                }
                else
                {
                    if (counter >= counterSlots.Length) continue;
                    d = counterSlots[counter++];
                    sprite = catalog != null ? catalog.SymbolIcon(item.Symbol) : null;
                }
                if (d == null) continue;
                d.Show(i, sprite, Badge(item.Kind), item.Price, item.Kind == ShopItemKind.Relic ? (Color?)null : KindColor(item.Kind));
                active.Add(d);
            }
        }

        public ShopDisplay DisplayFor(int itemIndex)
        {
            foreach (var d in active) if (d.ItemIndex == itemIndex) return d;
            return null;
        }

        /// <summary>콜라이더가 어떤 진열품의 조준 트리거인가.</summary>
        public ShopDisplay DisplayOf(Collider c)
        {
            foreach (var d in active) if (d.AimCollider == c) return d;
            return null;
        }

        public void Tick(Vector3 cameraPos, float time)
        {
            foreach (var d in active) d.Tick(cameraPos, time);
        }

        public void UndimAll()
        {
            foreach (var d in active) if (!d.Gone) d.SetDim(false);
        }

        /// <summary>발 위치를 걷는 범위 안으로. 범위 밖(아래)으로 떨어졌으면 false.</summary>
        public Vector3 ClampWalk(Vector3 feet, out bool fellOut)
        {
            var local = transform.InverseTransformPoint(feet);
            fellOut = local.y < walkMin.y;
            local.x = Mathf.Clamp(local.x, walkMin.x, walkMax.x);
            local.z = Mathf.Clamp(local.z, walkMin.z, walkMax.z);
            local.y = Mathf.Min(local.y, walkMax.y);
            return transform.TransformPoint(local);
        }

        Sprite Badge(ShopItemKind kind)
        {
            switch (kind)
            {
                case ShopItemKind.AddSymbol: return addBadge;
                case ShopItemKind.UpgradeSymbol: return upgradeBadge;
                case ShopItemKind.RemoveSymbol: return removeBadge;
                default: return null;
            }
        }

        /// <summary>종류 색 (표식·카운터 조명).</summary>
        public static Color KindColor(ShopItemKind kind)
        {
            switch (kind)
            {
                case ShopItemKind.AddSymbol: return new Color(0.2f, 0.62f, 0.3f);
                case ShopItemKind.UpgradeSymbol: return new Color(0.85f, 0.62f, 0.15f);
                case ShopItemKind.RemoveSymbol: return new Color(0.72f, 0.14f, 0.14f);
                default: return Theme.Neon;
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.35f, 0.95f, 0.9f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            var min = new Vector3(walkMin.x, 0f, walkMin.z);
            var max = new Vector3(walkMax.x, 2f, walkMax.z);
            Gizmos.DrawWireCube((min + max) * 0.5f, max - min);
        }
    }
}
