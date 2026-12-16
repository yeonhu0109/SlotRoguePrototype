using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SlotRogue.Game
{
    /// <summary>
    /// 슬롯 UI 프리팹(Prefabs/Slot/SlotPanel, Stage.SlotUiLayer 아래, 화면 전체 크기) 루트.
    ///   Controls      — 화면 우측(x 1560~1900, y 320~760) 스핀/리롤/정산 버튼 패널.
    ///                   지금 가능한 주 행동 버튼은 금색 테두리 + 맥동 글로우로 강조한다.
    ///   RewardPreview — 그 바로 아래 "정산하면 받는 카드" 미리보기 (<see cref="SlotRewardPreview"/>).
    /// 버튼 클릭은 이벤트로 알리고, 실제 요청은 <see cref="SlotModule"/>이 GameManager에 한다.
    /// </summary>
    public sealed class SlotPanel : MonoBehaviour
    {
        public const int SpinIndex = 0, RerollIndex = 1, CollectIndex = 2;

        [Serializable]
        public sealed class Entry
        {
            public Button Button;
            public Image Glow;
            public Outline Outline;
            public TMP_Text Label;
            public TMP_Text Sub;
        }

        static readonly Color GlowColor = new Color(1f, 0.78f, 0.3f);
        static readonly Color LabelPrimary = new Color(1f, 0.93f, 0.75f);
        static readonly Color LabelDisabled = new Color(0.5f, 0.47f, 0.45f);
        static readonly Color SubDisabled = new Color(0.38f, 0.36f, 0.35f);

        [SerializeField] RectTransform controls;
        [SerializeField] TMP_Text status;
        [Tooltip("0 스핀, 1 리롤, 2 정산")]
        [SerializeField] Entry[] entries = new Entry[3];
        [SerializeField] SlotRewardPreview rewardPreview;

        public event Action SpinClicked;
        public event Action RerollClicked;
        public event Action CollectClicked;

        public SlotRewardPreview RewardPreview => rewardPreview;

        void Awake()
        {
            Wire(SpinIndex, () => SpinClicked?.Invoke());
            Wire(RerollIndex, () => RerollClicked?.Invoke());
            Wire(CollectIndex, () => CollectClicked?.Invoke());
        }

        void Wire(int index, Action action)
        {
            var b = entries[index].Button;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() =>
            {
                EventSystem.current?.SetSelectedGameObject(null); // Space가 선택된 버튼을 다시 누르지 않도록
                action();
            });
        }

        /// <summary>버튼 활성·강조(primary = 강조할 버튼 인덱스, -1 없음)·문구 갱신. visible=false면 패널을 숨긴다.</summary>
        public void Refresh(bool visible, bool canSpin, bool canReroll, bool canCollect, int primary,
            string rerollSub, string statusText, float time)
        {
            if (controls.gameObject.activeSelf != visible) controls.gameObject.SetActive(visible);
            if (!visible) return;

            Set(SpinIndex, canSpin, primary == SpinIndex, time);
            Set(RerollIndex, canReroll, primary == RerollIndex, time);
            Set(CollectIndex, canCollect, primary == CollectIndex, time);
            if (entries[RerollIndex].Sub.text != rerollSub) entries[RerollIndex].Sub.text = rerollSub;
            if (status.text != statusText) status.text = statusText;
        }

        void Set(int index, bool enabled, bool primary, float time)
        {
            var e = entries[index];
            if (e.Button.interactable != enabled) e.Button.interactable = enabled;
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * 5f);
            e.Glow.color = SlotTint.WithAlpha(GlowColor, primary ? 0.28f + 0.3f * pulse : 0f);
            e.Outline.effectColor = primary ? Color.Lerp(Theme.Brass, Theme.Gold, pulse) : Theme.PanelBorder;
            e.Outline.effectDistance = primary ? new Vector2(3f, -3f) : new Vector2(2f, -2f);
            float s = primary ? 1f + 0.025f * pulse : 1f;
            e.Button.transform.localScale = new Vector3(s, s, 1f);
            e.Label.color = enabled ? (primary ? LabelPrimary : Theme.Text) : LabelDisabled;
            e.Sub.color = enabled ? Theme.TextDim : SubDisabled;
        }
    }
}
