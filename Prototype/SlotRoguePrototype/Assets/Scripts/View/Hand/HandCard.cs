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
        /// <summary>픽셀 카드 28×44 텍셀 × 6.</summary>
        public const float Width = HandArt.CardW * SceneRig.PixelScale;
        public const float Height = HandArt.CardH * SceneRig.PixelScale;

        const int Px = SceneRig.PixelScale;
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
        Image glow, shadow, face, icon, sparkle;
        Image badgeRing, badgeFill, dim, flash;
        Text nameText, descText, typeText, costText, keyText;
        float scaleVel, dimCur, glowCur, shakeTime, shakePower, sparkleClock, badgeFlash;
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

        /// <summary>텍셀 좌표(카드 왼쪽 아래 원점) → 카드 중심 기준 캔버스 단위.</summary>
        static Vector2 Tex(float x, float y) => new Vector2((x - HandArt.CardW * 0.5f) * Px, (y - HandArt.CardH * 0.5f) * Px);

        void BuildVisuals()
        {
            group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            glow = Img(Rect, "Glow", Color.clear, ProceduralArt.SoftGlow, new Vector2(Width + 96f, Height + 96f));
            shadow = Img(Rect, "Shadow", new Color(0f, 0f, 0f, 0.5f), HandArt.CardShape, new Vector2(Width, Height));
            shadow.rectTransform.anchoredPosition = new Vector2(Px, -Px * 2);

            face = Img(Rect, "Face", Color.white, null, new Vector2(Width, Height));

            // 심볼 아이콘: 18×18 텍셀을 1배(108단위)로 그림 창 가운데에
            var w = HandArt.ArtWindow;
            icon = Img(Rect, "Icon", Color.white, null, new Vector2(ProceduralArt.PixelIconSize * Px, ProceduralArt.PixelIconSize * Px));
            icon.rectTransform.anchoredPosition = Tex(w.x + w.width * 0.5f, w.y + w.height * 0.5f);

            var n = HandArt.NameBand;
            nameText = Txt("Name", 22, Theme.Text, Tex(HandArt.CardW * 0.5f, n.y + n.height * 0.5f), new Vector2(n.width * Px, n.height * Px));
            nameText.resizeTextForBestFit = true;
            nameText.resizeTextMinSize = 16;
            nameText.resizeTextMaxSize = 22;

            var d = HandArt.DescBand;
            descText = Txt("Desc", 16, DescColor, Tex(HandArt.CardW * 0.5f, d.y + d.height * 0.5f), new Vector2(d.width * Px - 6f, d.height * Px));
            descText.alignment = TextAnchor.MiddleCenter;
            descText.lineSpacing = 1f;
            descText.verticalOverflow = VerticalWrapMode.Truncate;
            descText.resizeTextForBestFit = true;
            descText.resizeTextMinSize = 11;
            descText.resizeTextMaxSize = 16;

            typeText = Txt("Type", 16, Theme.TextDim, Tex(19.5f, w.yMax - 2f), new Vector2(54f, 18f));
            keyText = Txt("Key", 16, new Color(1f, 1f, 1f, 0.35f), Tex(HandArt.CardW - 4f, 4f), new Vector2(24f, 18f));

            // 비용 배지: 왼쪽 위 모서리 (그림 창 모서리를 덮는다)
            badgeRing = Img(Rect, "BadgeRing", Theme.Brass, HandArt.BadgeRing, new Vector2(11 * Px, 11 * Px));
            badgeRing.rectTransform.anchoredPosition = Tex(5.5f, HandArt.CardH - 5.5f);
            badgeFill = Img(badgeRing.rectTransform, "BadgeFill", BadgeNeutral, HandArt.BadgeFill, new Vector2(9 * Px, 9 * Px));
            badgeFill.transform.SetAsFirstSibling();
            costText = UIFactory.Text(badgeRing.rectTransform, "Cost", "1", 22, Color.white);
            costText.rectTransform.sizeDelta = new Vector2(66f, 66f);
            costText.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            AddShadow(costText);

            // 강화 카드 반짝임: 오른쪽 위 모서리에서 가끔 깜빡이는 픽셀 별
            sparkle = Img(Rect, "Sparkle", new Color(1f, 0.95f, 0.7f), HandArt.Star, new Vector2(7 * Px, 7 * Px));
            sparkle.rectTransform.anchoredPosition = Tex(HandArt.CardW - 2.5f, HandArt.CardH - 2.5f);

            dim = Img(Rect, "Dim", Color.clear, HandArt.CardShape, new Vector2(Width, Height));
            flash = Img(Rect, "Flash", Color.clear, HandArt.CardShape, new Vector2(Width, Height));
        }

        /// <summary>그려진 내용을 def로 바꾼다 (생성 시, 잭팟 강화 순간).</summary>
        public void ShowDef(CardDef def)
        {
            ShownDef = def;
            var sym = Theme.SymbolColor(def.Symbol);
            bool up = def.Upgraded;

            face.sprite = HandArt.CardFace(sym, up);
            // 아이콘은 원본 텍셀 × 6 (외부 에셋은 정사각형이 아닐 수 있다). 그림 창(20텍셀)보다 크면 비율 유지로 줄인다.
            icon.sprite = ProceduralArt.SymbolIcon(def.Symbol);
            var native = icon.sprite.rect.size;
            float fit = Mathf.Min(1f, (HandArt.ArtWindow.width - 2) / Mathf.Max(native.x, native.y));
            icon.rectTransform.sizeDelta = native * (Px * fit);
            badgeRing.color = up ? Theme.Gold : Theme.Brass;
            sparkle.gameObject.SetActive(up);
            sparkleClock = Random.Range(0f, 1.5f);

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

        // ───────────── 생성 헬퍼 ─────────────

        static Image Img(Transform parent, string name, Color color, Sprite sprite, Vector2 size)
        {
            var img = UIFactory.Image(parent, name, color, sprite, false);
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = size;
            return img;
        }

        Text Txt(string name, int size, Color color, Vector2 pos, Vector2 box)
        {
            var t = UIFactory.Text(Rect, name, "", size, color);
            t.rectTransform.anchoredPosition = pos;
            t.rectTransform.sizeDelta = box;
            AddShadow(t);
            return t;
        }

        /// <summary>픽셀 폰트 1픽셀(2단위) 그림자.</summary>
        static void AddShadow(Text t)
        {
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.9f);
            s.effectDistance = new Vector2(2f, -2f);
        }
    }
}
