using System;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.Game
{
    public enum HandBadge { Neutral, Ready, Blocked }

    /// <summary>
    /// 손패 카드 한 장 (Prefabs/Hand/HandCard.prefab). 입력은 받지 않는다(HandHit 담당).
    /// 위치는 HandModule이 매 프레임 Target*을 정하면 Tick에서 부드럽게 따라가고,
    /// Scripted 동안에는 연출 코루틴이 SetPose로 직접 움직인다.
    /// 그림: Visual 아래 픽셀 PNG (Art/Hand). 앞면은 심볼별·강화별 PNG를 faces 표에서 고른다.
    /// </summary>
    public sealed class HandCard : MonoBehaviour
    {
        /// <summary>픽셀 카드 28×44 텍셀 × 6.</summary>
        public const int CardW = 28, CardH = 44;
        public const float Width = CardW * Stage.PixelScale;
        public const float Height = CardH * Stage.PixelScale;
        /// <summary>그림 창 (테두리 포함, 텍셀): x 3~24, y 20~41.</summary>
        public const int ArtWindowSize = 22;

        const int Px = Stage.PixelScale;
        static readonly Color BadgeReady = new Color(0.07f, 0.42f, 0.38f);
        static readonly Color BadgeBlocked = new Color(0.55f, 0.06f, 0.08f);
        static readonly Color BadgeNeutral = new Color(0.17f, 0.15f, 0.16f);

        [Serializable]
        public struct FaceEntry
        {
            public SymbolType Symbol;
            public Sprite Normal;
            public Sprite Upgraded;
        }

        [SerializeField] CanvasGroup group;
        [SerializeField] FaceEntry[] faces = Array.Empty<FaceEntry>();

        [Header("Visual")]
        [SerializeField] Image glow;
        [SerializeField] Image face;
        [SerializeField] Image icon;
        [SerializeField] HudLabel nameText;
        [SerializeField] HudLabel descText;
        [SerializeField] HudLabel typeText;
        [SerializeField] HudLabel keyText;
        [SerializeField] Image badgeRing;
        [SerializeField] Image badgeFill;
        [SerializeField] HudLabel costText;
        [SerializeField] Image sparkle;
        [SerializeField] Image dim;
        [SerializeField] Image flash;

        /// <summary>논리 카드 정의. 항상 Battle.Hand의 같은 위치와 일치한다.</summary>
        [NonSerialized] public CardDef Def;
        /// <summary>화면에 그려진 정의. 잭팟 연출 전까지는 Def와 다를 수 있다.</summary>
        public CardDef ShownDef { get; private set; }

        [NonSerialized] public bool InLayout;
        [NonSerialized] public bool Scripted;
        public bool Dead { get; private set; }

        [NonSerialized] public Vector2 TargetPos;
        [NonSerialized] public float TargetRot;
        [NonSerialized] public float TargetScale = 1f;

        public Vector2 Pos { get; private set; }
        public float Rot { get; private set; }
        public float Scale { get; private set; } = 1f;

        public RectTransform Rect => (RectTransform)transform;
        public float Alpha { get => group.alpha; set => group.alpha = value; }

        [NonSerialized] public float DimTarget;
        [NonSerialized] public Color GlowColor = Color.white;
        [NonSerialized] public float GlowTarget;
        [NonSerialized] public HandBadge Badge = HandBadge.Neutral;

        VisualCatalog catalog;
        float scaleVel, dimCur, glowCur, shakeTime, shakePower, sparkleClock, badgeFlash;
        int shownKey = -1;

        /// <summary>프리팹 인스턴스를 만들어 def를 그린다.</summary>
        public static HandCard Spawn(HandCard prefab, Transform parent, CardDef def, VisualCatalog catalog)
        {
            var card = Instantiate(prefab, parent, false);
            card.name = "Card";
            card.catalog = catalog;
            card.Def = def;
            card.ShowDef(def);
            card.SetFlash(Color.clear, 0f);
            card.glow.color = Color.clear;
            card.dim.color = Color.clear;
            return card;
        }

        /// <summary>그려진 내용을 def로 바꾼다 (생성 시, 잭팟 강화 순간).</summary>
        public void ShowDef(CardDef def)
        {
            ShownDef = def;
            var sym = SymbolColor(def.Symbol);
            bool up = def.Upgraded;

            face.sprite = FaceFor(def.Symbol, up);
            // 아이콘은 원본 텍셀 × 6 (외부 에셋은 정사각형이 아닐 수 있다). 그림 창(20텍셀)보다 크면 비율 유지로 줄인다.
            var iconSprite = catalog != null ? catalog.SymbolIcon(def.Symbol) : null;
            icon.sprite = iconSprite;
            icon.enabled = iconSprite != null;
            if (iconSprite != null)
            {
                var native = iconSprite.rect.size;
                float fit = Mathf.Min(1f, (ArtWindowSize - 2) / Mathf.Max(native.x, native.y));
                icon.rectTransform.sizeDelta = native * (Px * fit);
            }
            badgeRing.color = up ? Theme.Gold : Theme.Brass;
            sparkle.gameObject.SetActive(up);
            sparkleClock = UnityEngine.Random.Range(0f, 1.5f);

            nameText.Text = def.Name;
            nameText.Color = up ? Theme.Gold : Theme.Text;
            descText.Text = def.Description;
            costText.Text = def.Cost.ToString();

            if (def.Damage > 0) { typeText.Text = "공격"; typeText.Color = new Color(1f, 0.45f, 0.42f); }
            else if (def.Block > 0) { typeText.Text = "방어"; typeText.Color = Theme.Steel; }
            else { typeText.Text = "기술"; typeText.Color = Color.Lerp(sym, Color.white, 0.25f); }
        }

        Color SymbolColor(SymbolType s) => catalog != null ? catalog.SymbolColor(s) : Theme.SymbolColor(s);

        Sprite FaceFor(SymbolType s, bool upgraded)
        {
            foreach (var f in faces)
                if (f.Symbol == s) return upgraded ? f.Upgraded : f.Normal;
            return face.sprite;
        }

        public void SetKey(int index)
        {
            if (index == shownKey) return;
            shownKey = index;
            keyText.Text = index >= 0 && index < 9 ? (index + 1).ToString() : "";
        }

        // ───────────── 포즈 ─────────────

        public void SetPose(Vector2 pos, float rot, float scale)
        {
            Pos = pos;
            Rot = rot;
            Scale = scale;
            scaleVel = 0f;
            ApplyPose();
        }

        public void SnapToTarget() => SetPose(TargetPos, TargetRot, TargetScale);

        public void Punch(float velocity) => scaleVel += velocity;

        public void Shake(float power = 9f)
        {
            shakeTime = 0.32f;
            shakePower = power;
        }

        public void FlashBadge() => badgeFlash = 1f;

        /// <summary>카드 전체 위에 덮는 색 (섬광/불길). alpha 0이면 꺼짐.</summary>
        public void SetFlash(Color color, float alpha) => flash.color = new Color(color.r, color.g, color.b, alpha);

        /// <summary>글로우를 즉시 지정 (연출용; 다음 Tick부터 다시 목표값으로 수렴).</summary>
        public void ForceGlow(Color color, float alpha)
        {
            GlowColor = color;
            glowCur = alpha;
            glow.color = new Color(color.r, color.g, color.b, alpha);
        }

        public void Tick(float dt)
        {
            if (!Scripted)
            {
                float k = 1f - Mathf.Exp(-15f * dt);
                Pos = Vector2.Lerp(Pos, TargetPos, k);
                Rot = Mathf.LerpAngle(Rot, TargetRot, k);
                scaleVel += (TargetScale - Scale) * 330f * dt;
                scaleVel *= Mathf.Exp(-26f * dt);
                Scale += scaleVel * dt;
            }
            if (shakeTime > 0f) shakeTime = Mathf.Max(0f, shakeTime - dt);
            ApplyPose();

            dimCur = Mathf.MoveTowards(dimCur, DimTarget, dt * 3f);
            dim.color = new Color(0f, 0f, 0f, dimCur);

            glowCur = Mathf.Lerp(glowCur, GlowTarget, 1f - Mathf.Exp(-10f * dt));
            glow.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, glowCur);

            Color fill = Badge == HandBadge.Ready ? BadgeReady : Badge == HandBadge.Blocked ? BadgeBlocked : BadgeNeutral;
            if (badgeFlash > 0f)
            {
                badgeFlash = Mathf.Max(0f, badgeFlash - dt * 2.5f);
                fill = Color.Lerp(fill, new Color(1f, 0.25f, 0.2f), badgeFlash);
            }
            badgeFill.color = fill;
            costText.Color = Badge == HandBadge.Neutral ? Theme.TextDim : Badge == HandBadge.Blocked ? new Color(1f, 0.72f, 0.7f) : Color.white;

            if (sparkle.gameObject.activeSelf)
            {
                // 1.6초마다 0.3초 동안 2단계로 깜빡 (부드러운 광택 대신 픽셀 반짝임)
                sparkleClock += dt;
                float t = Mathf.Repeat(sparkleClock, 1.6f);
                sparkle.enabled = t < 0.3f;
                sparkle.rectTransform.localScale = Vector3.one * (t < 0.1f || t > 0.2f ? 0.5f : 1f);
            }
        }

        void ApplyPose()
        {
            var offset = Vector2.zero;
            if (shakeTime > 0f)
                offset.x = Mathf.Sin(shakeTime * 70f) * shakePower * (shakeTime / 0.32f);
            Rect.anchoredPosition = Pos + offset;
            Rect.localEulerAngles = new Vector3(0f, 0f, Rot);
            Rect.localScale = new Vector3(Scale, Scale, 1f);
        }

        public void Kill()
        {
            if (Dead) return;
            Dead = true;
            Destroy(gameObject);
        }
    }
}
