using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SlotRogue.Game
{
    /// <summary>마우스를 올리면 살짝 커진다.</summary>
    public sealed class HudHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] float scale = 1.05f;
        Selectable selectable;
        bool over;

        void Awake() => selectable = GetComponent<Selectable>();
        void OnDisable() { over = false; transform.localScale = Vector3.one; }

        public void OnPointerEnter(PointerEventData eventData) => over = true;
        public void OnPointerExit(PointerEventData eventData) => over = false;

        void Update()
        {
            float target = over && (selectable == null || selectable.interactable) ? scale : 1f;
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * target, Time.unscaledDeltaTime * 14f);
        }
    }
}
