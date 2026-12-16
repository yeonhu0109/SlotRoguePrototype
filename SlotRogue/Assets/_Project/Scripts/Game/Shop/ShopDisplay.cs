using System.Collections;
using TMPro;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 상품 자리 하나 (ShopArea 프리팹의 Slots/SlotN). 떠 있는 아이콘 빌보드 + 종류 표식 + 가격표 + 조준용 트리거 + 조명(선택).
    /// 방문마다 <see cref="Show"/>로 진열 인덱스·그림·가격을 받고, 팔리면 <see cref="Vanish"/>로 사라진다.
    /// 프리팹에 놓인 아이콘·가격표는 편집용 미리보기 — 실행하면 ShopArea가 비운 뒤 진열한다.
    /// </summary>
    public sealed class ShopDisplay : MonoBehaviour
    {
        [Tooltip("조준 트리거 (화면 중앙 광선이 맞으면 이 상품)")]
        [SerializeField] Collider aimCollider;
        [Tooltip("빌보드 회전·흔들림 기준 (아이콘·표식의 부모)")]
        [SerializeField] Transform iconPivot;
        [SerializeField] SpriteRenderer icon;
        [Tooltip("종류 표식 (심볼 상품만, 유물 자리는 비워 둠)")]
        [SerializeField] SpriteRenderer badge;
        [SerializeField] TextMeshPro priceTag;
        [Tooltip("상품 조명 (선택). 진열 중에만 켠다")]
        [SerializeField] Light glow;
        [Tooltip("아이콘 월드 크기 (긴 변, m)")]
        [SerializeField] float iconSize = 0.45f;

        float glowIntensity = -1f;
        Vector3 pivotScale = Vector3.one;
        float phase;

        /// <summary>현재 보여 주는 진열 인덱스 (-1 = 비어 있음).</summary>
        public int ItemIndex { get; private set; } = -1;
        /// <summary>팔렸거나 비어 있음 (조준 불가).</summary>
        public bool Gone { get; private set; } = true;
        public Collider AimCollider => aimCollider;

        void Awake()
        {
            if (glow != null) glowIntensity = glow.intensity;
            if (iconPivot != null) pivotScale = iconPivot.localScale;
        }

        /// <summary>진열. sprite가 null이면 아이콘 없이 가격표만. glowTint가 있으면 조명 색을 바꾼다 (심볼 상품 종류 색).</summary>
        public void Show(int itemIndex, Sprite sprite, Sprite kindBadge, int price, Color? glowTint = null)
        {
            ItemIndex = itemIndex;
            Gone = false;
            phase = itemIndex * 0.9f;
            if (iconPivot != null)
            {
                iconPivot.gameObject.SetActive(true);
                iconPivot.localScale = pivotScale;
                iconPivot.localPosition = Vector3.zero;
            }
            if (icon != null)
            {
                icon.sprite = sprite;
                icon.enabled = sprite != null;
                if (sprite != null)
                {
                    float units = Mathf.Max(sprite.rect.width, sprite.rect.height) / sprite.pixelsPerUnit;
                    icon.transform.localScale = Vector3.one * (iconSize / units);
                }
            }
            if (badge != null)
            {
                badge.sprite = kindBadge;
                badge.enabled = kindBadge != null;
            }
            if (priceTag != null)
            {
                priceTag.gameObject.SetActive(true);
                priceTag.text = $"{price} 칩";
            }
            if (aimCollider != null) aimCollider.enabled = true;
            if (glow != null)
            {
                glow.enabled = true;
                glow.intensity = glowIntensity;
                if (glowTint.HasValue) glow.color = glowTint.Value;
            }
            SetDim(false);
        }

        /// <summary>빈 자리 (진열할 상품이 없음).</summary>
        public void Clear()
        {
            ItemIndex = -1;
            Gone = true;
            if (iconPivot != null) iconPivot.gameObject.SetActive(false);
            if (priceTag != null) priceTag.gameObject.SetActive(false);
            if (aimCollider != null) aimCollider.enabled = false;
            if (glow != null) glow.enabled = false;
        }

        /// <summary>구매 불가 상품을 조준했을 때 어둡게.</summary>
        public void SetDim(bool dim)
        {
            var c = dim ? new Color(0.4f, 0.38f, 0.4f) : Color.white;
            if (icon != null) icon.color = c;
            if (badge != null) badge.color = c;
            if (glow != null && !Gone) glow.intensity = dim ? glowIntensity * 0.35f : glowIntensity;
        }

        /// <summary>떠다니는 흔들림 + 카메라 쪽 바라보기.</summary>
        public void Tick(Vector3 cameraPos, float time)
        {
            if (Gone || iconPivot == null) return;
            var look = cameraPos - iconPivot.position;
            look.y = 0f;
            float yaw = look.sqrMagnitude > 0.001f ? Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg + 180f : 0f;
            iconPivot.rotation = Quaternion.Euler(0f, yaw + Mathf.Sin(time * 1.3f + phase) * 20f, 0f);
            iconPivot.localPosition = new Vector3(0f, Mathf.Sin(time * 2f + phase) * 0.04f, 0f);
        }

        /// <summary>구매·품절: 조준 불가로 바꾸고 숨긴다. pop=true면 부풀었다 떠오르며 사라진다.</summary>
        public IEnumerator Vanish(bool pop)
        {
            if (Gone) yield break;
            Gone = true;
            if (aimCollider != null) aimCollider.enabled = false;
            if (glow != null) glow.intensity = glowIntensity * 0.2f;
            if (priceTag != null) priceTag.gameObject.SetActive(false);
            if (pop && iconPivot != null)
            {
                const float duration = 0.35f;
                var start = iconPivot.localScale;
                for (float t = 0f; t < duration; t += Time.deltaTime)
                {
                    float k = t / duration;
                    float s = k < 0.35f ? Mathf.Lerp(1f, 1.5f, k / 0.35f) : Mathf.Lerp(1.5f, 0f, (k - 0.35f) / 0.65f);
                    iconPivot.localScale = start * s;
                    iconPivot.localPosition += Vector3.up * (Time.deltaTime * 0.6f);
                    yield return null;
                }
            }
            if (iconPivot != null) iconPivot.gameObject.SetActive(false);
        }
    }
}
