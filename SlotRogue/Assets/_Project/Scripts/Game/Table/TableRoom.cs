using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 지하 카지노 방 (Prefabs/Table/CasinoRoom.prefab 루트). 동작은 없고 걸어 다닐 수 있는 범위만 알려 준다.
    /// 바닥·벽·천장·기둥에 BoxCollider가 있다 (상점 1인칭 이동용). z &lt; -4.5 쪽(ShopSpot 주변)은 상점 자리라 비어 있다.
    /// 좌표는 방 루트 기준 (TableSpot = 테이블 면 중앙, y 0 = 테이블 면).
    /// </summary>
    public sealed class TableRoom : MonoBehaviour
    {
        [Tooltip("벽 안쪽 면 기준 최소 (x, 바닥 높이, z)")]
        [SerializeField] Vector3 innerMin = new Vector3(-6f, -0.92f, -9f);
        [Tooltip("벽 안쪽 면 기준 최대 (x, 천장 높이, z)")]
        [SerializeField] Vector3 innerMax = new Vector3(6f, 4.2f, 5f);

        /// <summary>바닥 윗면 높이 (월드).</summary>
        public float FloorY => transform.TransformPoint(innerMin).y;
        /// <summary>걸어 다닐 수 있는 방 안쪽 경계 (월드, 회전 없음 가정).</summary>
        public Bounds InnerBounds
        {
            get
            {
                var b = new Bounds(transform.TransformPoint(innerMin), Vector3.zero);
                b.Encapsulate(transform.TransformPoint(innerMax));
                return b;
            }
        }

        void OnDrawGizmosSelected()
        {
            var b = InnerBounds;
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.6f);
            Gizmos.DrawWireCube(b.center, b.size);
        }
    }
}
