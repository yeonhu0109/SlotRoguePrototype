using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    public enum HandBadge { Neutral, Ready, Blocked }

    /// <summary>
    /// 손패 카드 한 장의 화면 위젯. 입력은 받지 않는다(HandHit 담당).
    /// 위치는 HandView가 매 프레임 Target*을 정하면 Tick에서 부드럽게 따라가고,
    /// Scripted 동안에는 연출 코루틴이 SetPose로 직접 움직인다.
    /// </summary>
    public sealed class HandCard : MonoBehaviour
    {
        public const float Width = 170f;
        public const float Height = 240f;

        static readonly Color FrameColor = new Color(0.42f, 0.31f, 0.16f);
        static readonly Color BodyBase = new Color(0.035f, 0.03f, 0.04f);
        static readonly Color DescColor = new Color(0.86f, 0.83f, 0.78f);
        static readonly Color BadgeReady = new Color(0.07f, 0.42f, 0.38f);
        static readonly Color BadgeBlocked = new Color(0.55f, 0.06f, 0.08f);
        static readonly Color BadgeNeutral = new Color(0.17f, 0.15f, 0.16f);

        /// <summary>논리 카드 정의. 항상 Battle.Hand의 같은 위치와 일치한다.</summary>
        public CardDef Def;
        /// <summary>화면에 그려진 정의. 잭팟 연출 전까지는 Def와 다를 수 있다.</summary>
        public CardDef ShownDef { get; private set; }

        public bool InLayout;
        public bool Scripted;
        public bool Dead { get; private set; }

        public Vector2 TargetPos;
        public float TargetRot;
        public float TargetScale = 1f;

        public Vector2 Pos { get; private set; }
        public float Rot { get; private set; }
        public float Scale { get; private set; } = 1f;

        public RectTransform Rect { get; private set; }
        public float Alpha { get => group.alpha; set => group.alpha = value; }

        public float DimTarget;
        public Color GlowColor = Color.white;
        public float GlowTarget;
        public HandBadge Badge = HandBadge.Neutral;

        CanvasGroup group;
        Image glow, shadow, frame, body, topTint, artWindow, artGlow, icon, shine, innerLine, divider;
        Image badgeRing, badgeFill, dim, flash;
        Text nameText, descText, typeText, costText, keyText;
        float scaleVel, dimCur, glowCur, shakeTime, shakePower, shineClock, badgeFlash;
        Color flashColor;
        float flashAlpha;
        int shownKey = -1;

        public static HandCard Create(Transform parent, CardDef def)
        {
            var rt = UIFactory.Rect(parent, "Card");
            rt.sizeDelta = new Vector2(Width, Height);
            var card = rt.gameObject.AddComponent<HandCard>();
            card.Rect = rt;
            card.BuildVisuals();
            card.Def = def;
            card.ShowDef(def);
            return card;
        }

        void BuildVisuals()
        {
            group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            glow = Img(Rect, "Glow", Color.clear, ProceduralArt.SoftGlow, new Vector2(Width * 1.75f, Height * 1.5f));
            shadow = Img(Rect, "Shadow", new Color(0f, 0f, 0f, 0.55f), ProceduralArt.RoundedRect, new Vector2(Width + 6f, Height + 6f));
            shadow.rectTransform.anchoredPosition = new Vector2(5f, -9f);

            frame = Img(Rect, "Frame", FrameColor, ProceduralArt.RoundedRect, new Vector2(Width, Height));
            body = Img(Rect, "Body", BodyBase, ProceduralArt.RoundedRect, new Vector2(Width - 8f, Height - 8f));
            body.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            topTint = Img(body.rectTransform, "TopTint", Color.clear, HandArt.FadeDown, new Vector2(Width, 120f), false);
            topTint.rectTransform.anchoredPosition = new Vector2(0f, Height * 0.5f - 60f);
            var bottomShade = Img(body.rectTransform, "BottomShade", new Color(0f, 0f, 0f, 0.55f), HandArt.FadeUp, new Vector2(Width, 110f), false);
            bottomShade.rectTransform.anchoredPosition = new Vector2(0f, -Height * 0.5f + 55f);

            artWindow = Img(body.rectTransform, "ArtWindow", new Color(0.015f, 0.012f, 0.018f, 0.92f), ProceduralArt.RoundedRect, new Vector2(144f, 100f));
            artWindow.rectTransform.anchoredPosition = new Vector2(0f, 39f);
            artWindow.pixelsPerUnitMultiplier = 2f;
            artGlow = Img(artWindow.rectTransform, "ArtGlow", Color.clear, ProceduralArt.SoftGlow, new Vector2(170f, 150f), false);
            icon = Img(artWindow.rectTransform, "Icon", Color.white, null, new Vector2(88f, 88f), false);
            var artLine = Img(artWindow.rectTransform, "ArtLine", new Color(0f, 0f, 0f, 0.6f), HandArt.OutlineRect, new Vector2(144f, 100f));
            artLine.pixelsPerUnitMultiplier = 2f;

            shine = Img(body.rectTransform, "Shine", new Color(1f, 0.93f, 0.7f, 0.32f), HandArt.Stripe, new Vector2(54f, 420f), false);
            shine.rectTransform.localEulerAngles = new Vector3(0f, 0f, -24f);

            innerLine = Img(Rect, "InnerLine", Color.clear, HandArt.OutlineRect, new Vector2(Width - 16f, Height - 16f));
            innerLine.pixelsPerUnitMultiplier = 1.4f;

            nameText = Txt("Name", 21, Theme.Text, new Vector2(0f, -27f), new Vector2(152f, 30f), FontStyle.Bold);
            nameText.resizeTextForBestFit = true;
            nameText.resizeTextMinSize = 14;
            nameText.resizeTextMaxSize = 21;

            divider = Img(Rect, "Divider", Color.clear, HandArt.Stripe, new Vector2(130f, 2f), false);
            divider.rectTransform.anchoredPosition = new Vector2(0f, -45f);

            descText = Txt("Desc", 16, DescColor, new Vector2(0f, -77f), new Vector2(146f, 56f), FontStyle.Normal);
            descText.alignment = TextAnchor.UpperCenter;
            descText.lineSpacing = 0.95f;
            descText.verticalOverflow = VerticalWrapMode.Truncate;
            descText.resizeTextForBestFit = true;
            descText.resizeTextMinSize = 11;
            descText.resizeTextMaxSize = 16;

            typeText = Txt("Type", 15, Theme.TextDim, new Vector2(48f, 104f), new Vector2(60f, 20f), FontStyle.Bold);
            keyText = Txt("Key", 13, new Color(1f, 1f, 1f, 0.35f), new Vector2(68f, -108f), new Vector2(24f, 18f), FontStyle.Bold);

            badgeRing = Img(Rect, "BadgeRing", FrameColor, HandArt.Ring, new Vector2(52f, 52f), false);
            badgeRing.rectTransform.anchoredPosition = new Vector2(-Width * 0.5f + 22f, Height * 0.5f - 22f);
            badgeFill = Img(badgeRing.rectTransform, "BadgeFill", BadgeNeutral, ProceduralArt.Circle, new Vector2(42f, 42f), false);
            costText = UIFactory.Text(badgeRing.rectTransform, "Cost", "1", 28, Color.white);
            costText.fontStyle = FontStyle.Bold;
            costText.rectTransform.sizeDelta = new Vector2(52f, 52f);
            AddShadow(costText.gameObject);

            dim = Img(Rect, "Dim", Color.clear, ProceduralArt.RoundedRect, new Vector2(Width, Height));
            flash = Img(Rect, "Flash", Color.clear, ProceduralArt.RoundedRect, new Vector2(Width, Height));
        }

        /// <summary>그려진 내용을 def로 바꾼다 (생성 시, 잭팟 강화 순간).</summary>
        public void ShowDef(CardDef def)
        {
            ShownDef = def;
            var sym = Theme.SymbolColor(def.Symbol);
            bool up = def.Upgraded;

            icon.sprite = ProceduralArt.SymbolIcon(def.Symbol);
            frame.color = up ? Theme.Gold : FrameColor;
            body.color = Color.Lerp(sym, BodyBase, up ? 0.8f : 0.86f);
            topTint.color = new Color(sym.r, sym.g, sym.b, up ? 0.34f : 0.22f);
            artGlow.color = new Color(sym.r, sym.g, sym.b, up ? 0.8f : 0.55f);
            innerLine.color = up ? new Color(1f, 0.85f, 0.45f, 0.9f) : new Color(0.75f, 0.58f, 0.3f, 0.4f);
            divider.color = new Color(sym.r, sym.g, sym.b, 0.75f);
            badgeRing.color = up ? Theme.Gold : new Color(0.72f, 0.55f, 0.28f);
            shine.gameObject.SetActive(up);
            shineClock = Random.Range(0f, 1.5f);

            nameText.text = def.Name;
            nameText.color = up ? Theme.Gold : Theme.Text;
            descText.text = def.Description;
            costText.text = def.Cost.ToString();

            if (def.Damage > 0) { typeText.text = "공격"; typeText.color = new Color(1f, 0.45f, 0.42f); }
            else if (def.Block > 0) { typeText.text = "방어"; typeText.color = Theme.Steel; }
            else { typeText.text = "기술"; typeText.color = Color.Lerp(sym, Color.white, 0.25f); }
        }

        public void SetKey(int index)
        {
            if (index == shownKey) return;
            shownKey = index;
            keyText.text = index >= 0 && index < 9 ? (index + 1).ToString() : "";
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
        public void SetFlash(Color color, float alpha)
        {
            flashColor = color;
            flashAlpha = alpha;
            flash.color = new Color(color.r, color.g, color.b, alpha);
        }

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
            costText.color = Badge == HandBadge.Neutral ? Theme.TextDim : Badge == HandBadge.Blocked ? new Color(1f, 0.72f, 0.7f) : Color.white;

            if (shine.gameObject.activeSelf)
            {
                shineClock += dt;
                const float period = 2.8f, sweep = 0.75f;
                float t = Mathf.Repeat(shineClock, period) / sweep;
                shine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-150f, 150f, t), 0f);
                shine.enabled = t <= 1f;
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

        // ───────────── 생성 헬퍼 ─────────────

        static Image Img(Transform parent, string name, Color color, Sprite sprite, Vector2 size, bool sliced = true)
        {
            var img = UIFactory.Image(parent, name, color, sprite, sliced);
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = size;
            if (sprite == HandArt.OutlineRect) img.type = Image.Type.Sliced;
            return img;
        }

        Text Txt(string name, int size, Color color, Vector2 pos, Vector2 box, FontStyle style)
        {
            var t = UIFactory.Text(Rect, name, "", size, color);
            t.fontStyle = style;
            t.rectTransform.anchoredPosition = pos;
            t.rectTransform.sizeDelta = box;
            AddShadow(t.gameObject);
            return t;
        }

        static void AddShadow(GameObject go)
        {
            var s = go.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.85f);
            s.effectDistance = new Vector2(1.5f, -1.5f);
        }
    }
}
