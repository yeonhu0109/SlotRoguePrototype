using System;
using SlotRogue.Core;
using SlotRogue.Game;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using static SlotRogue.EditorTools.HudUiBuilder;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 손패 프리팹 생성 (에디터 전용, 한 번 실행 → 프리팹이 원본). 다시 실행하면 같은 경로에 덮어쓴다(GUID 유지, 손으로 고친 내용은 사라짐).
    ///   Prefabs/Hand/HandCard.prefab — 카드 한 장 (루트 HandCard, Visual 아래 픽셀 PNG + TMP)
    ///   Prefabs/Hand/Hand.prefab     — 손패 모듈 (Stage.HandLayer에 꽉 차게): 카드 자리, 입력 영역 8개, 조커 안내, 턴 종료 버튼, 효과 템플릿
    /// 레이아웃 값은 프로토타입 HandView/HandCard와 같다.
    /// </summary>
    public static class HandPrefabBuilder
    {
        public const string Folder = "Assets/_Project/Prefabs/Hand";
        public const string CardPath = Folder + "/HandCard.prefab";
        public const string HandPath = Folder + "/Hand.prefab";

        const int Px = Stage.PixelScale;
        static readonly Color DescColor = new Color(0.86f, 0.83f, 0.78f);
        static readonly Color JokerLight = new Color(0.88f, 0.72f, 1f);

        [MenuItem("SlotRogue/Build Prefabs/Hand")]
        public static void BuildAll()
        {
            BuildCard();
            BuildHand();
            AssetDatabase.SaveAssets();
        }

        /// <summary>텍셀 좌표(카드 왼쪽 아래 원점) → 카드 중심 기준 캔버스 단위.</summary>
        static Vector2 Tex(float x, float y) => new Vector2((x - HandCard.CardW * 0.5f) * Px, (y - HandCard.CardH * 0.5f) * Px);

        static string Art(string name) => HandArtBaker.PathOf(name);

        /// <summary>프리팹 미리보기용 카드 (실행 중에는 실제 카드로 바뀜).</summary>
        static CardDef Preview => CardDatabase.Get(SymbolType.Revolver, false);

        // ───────────── 카드 ─────────────

        static void BuildCard()
        {
            var root = Node(null, "HandCard");
            root.sizeDelta = new Vector2(HandCard.Width, HandCard.Height);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var card = root.gameObject.AddComponent<HandCard>();

            var visual = Stretch(Node(root, "Visual"));
            var size = new Vector2(HandCard.Width, HandCard.Height);
            var shape = HandArtBaker.Load(Art("CardShape"));

            var glow = Img(visual, "Glow", HandArtBaker.Load(Art("SoftGlow")), Color.clear);
            glow.rectTransform.sizeDelta = size + new Vector2(96f, 96f);

            var shadow = Img(visual, "Shadow", shape, new Color(0f, 0f, 0f, 0.5f));
            shadow.rectTransform.sizeDelta = size;
            shadow.rectTransform.anchoredPosition = new Vector2(Px, -Px * 2);

            var face = Img(visual, "Face", HandArtBaker.Load(HandArtBaker.FacePath(SymbolType.Revolver, false)), Color.white);
            face.rectTransform.sizeDelta = size;

            // 심볼 아이콘: 18×18 텍셀을 1배(108단위)로 그림 창 가운데에 (실제 그림은 VisualCatalog에서)
            var w = HandArtBaker.ArtWindow;
            var icon = Img(visual, "Icon", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Icons/Symbols/Revolver.png"), Color.white);
            icon.rectTransform.sizeDelta = new Vector2(18 * Px, 18 * Px);
            icon.rectTransform.anchoredPosition = Tex(w.x + w.width * 0.5f, w.y + w.height * 0.5f);

            var n = HandArtBaker.NameBand;
            var nameText = CardText(visual, "Name", Preview.Name, 22, Theme.Text, Tex(HandCard.CardW * 0.5f, n.y + n.height * 0.5f), new Vector2(n.width * Px, n.height * Px));
            ForBoth(nameText, t => { t.enableAutoSizing = true; t.fontSizeMin = 16; t.fontSizeMax = 22; t.textWrappingMode = TextWrappingModes.NoWrap; });

            var d = HandArtBaker.DescBand;
            var descText = CardText(visual, "Desc", Preview.Description, 16, DescColor, Tex(HandCard.CardW * 0.5f, d.y + d.height * 0.5f), new Vector2(d.width * Px - 6f, d.height * Px));
            ForBoth(descText, t => { t.enableAutoSizing = true; t.fontSizeMin = 11; t.fontSizeMax = 16; t.overflowMode = TextOverflowModes.Truncate; });

            var typeText = CardText(visual, "Type", "공격", 16, Theme.TextDim, Tex(19.5f, w.yMax - 2f), new Vector2(54f, 18f));
            ForBoth(typeText, t => t.textWrappingMode = TextWrappingModes.NoWrap);
            var keyText = CardText(visual, "Key", "1", 16, new Color(1f, 1f, 1f, 0.35f), Tex(HandCard.CardW - 4f, 4f), new Vector2(24f, 18f));

            // 비용 배지: 왼쪽 위 모서리 (그림 창 모서리를 덮는다)
            var ring = Img(visual, "BadgeRing", HandArtBaker.Load(Art("BadgeRing")), Theme.Brass);
            ring.rectTransform.sizeDelta = new Vector2(11 * Px, 11 * Px);
            ring.rectTransform.anchoredPosition = Tex(5.5f, HandCard.CardH - 5.5f);
            var fill = Img(ring.transform, "BadgeFill", HandArtBaker.Load(Art("BadgeFill")), new Color(0.17f, 0.15f, 0.16f));
            fill.rectTransform.sizeDelta = new Vector2(9 * Px, 9 * Px);
            fill.transform.SetAsFirstSibling();
            var cost = Label(ring.transform, "Cost", "1", 22, Color.white, shadowDistance: 2f);
            Center(cost.Rect, 0f, 2f, 66f, 66f);

            // 강화 카드 반짝임: 오른쪽 위 모서리에서 가끔 깜빡이는 픽셀 별
            var sparkle = Img(visual, "Sparkle", HandArtBaker.Load(Art("Star")), new Color(1f, 0.95f, 0.7f));
            sparkle.rectTransform.sizeDelta = new Vector2(7 * Px, 7 * Px);
            sparkle.rectTransform.anchoredPosition = Tex(HandCard.CardW - 2.5f, HandCard.CardH - 2.5f);
            sparkle.gameObject.SetActive(false);

            var dim = Img(visual, "Dim", shape, Color.clear);
            dim.rectTransform.sizeDelta = size;
            var flash = Img(visual, "Flash", shape, Color.clear);
            flash.rectTransform.sizeDelta = size;

            Set(card, "group", group);
            Set(card, "glow", glow);
            Set(card, "face", face);
            Set(card, "icon", icon);
            Set(card, "nameText", nameText);
            Set(card, "descText", descText);
            Set(card, "typeText", typeText);
            Set(card, "keyText", keyText);
            Set(card, "badgeRing", ring);
            Set(card, "badgeFill", fill);
            Set(card, "costText", cost);
            Set(card, "sparkle", sparkle);
            Set(card, "dim", dim);
            Set(card, "flash", flash);

            var so = new SerializedObject(card);
            var faces = so.FindProperty("faces");
            var symbols = (SymbolType[])Enum.GetValues(typeof(SymbolType));
            faces.arraySize = symbols.Length;
            for (int i = 0; i < symbols.Length; i++)
            {
                var e = faces.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Symbol").enumValueIndex = Array.IndexOf(Enum.GetValues(typeof(SymbolType)), symbols[i]);
                e.FindPropertyRelative("Normal").objectReferenceValue = HandArtBaker.Load(HandArtBaker.FacePath(symbols[i], false));
                e.FindPropertyRelative("Upgraded").objectReferenceValue = HandArtBaker.Load(HandArtBaker.FacePath(symbols[i], true));
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            SavePrefab(root.gameObject, CardPath);
        }

        /// <summary>카드 글자: 픽셀 그림자 2단위 (프로토타입 HandCard.Txt).</summary>
        static HudLabel CardText(Transform parent, string name, string text, float size, Color color, Vector2 pos, Vector2 box)
        {
            var label = Label(parent, name, text, size, color, shadowDistance: 2f);
            Center(label.Rect, pos.x, pos.y, box.x, box.y);
            return label;
        }

        // ───────────── 손패 ─────────────

        static void BuildHand()
        {
            var root = Stretch(Node(null, "Hand"));
            var module = root.gameObject.AddComponent<HandModule>();
            SetInt(module, "order", 20);
            Set(module, "cardPrefab", AssetDatabase.LoadAssetAtPath<HandCard>(CardPath));

            // 화면 하단 중앙 기준점 (크기 0): 입력 영역 → 카드 순 (카드가 위에 그려짐)
            var hitRoot = Place(Node(root, "Hits"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var hits = new HandHit[Battle.HandLimit];
            for (int i = 0; i < hits.Length; i++)
            {
                var rt = Place(Node(hitRoot, "Hit" + i), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(185f, 300f));
                var img = rt.gameObject.AddComponent<Image>();
                img.color = new Color(0f, 0f, 0f, 0f);
                hits[i] = rt.gameObject.AddComponent<HandHit>();
                rt.gameObject.SetActive(false);
            }
            var cardRoot = Place(Node(root, "Cards"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // 조커 대상 선택 안내
            var hint = Img(root, "CopyHint", HandArtBaker.Load(Art("PanelHint")), Color.white);
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(30f, 474f), new Vector2(672f, 60f));
            var hintText = Label(hint.transform, "Text", "복제할 카드를 고르세요 (클릭 · 1~8)   <color=#a99bb8>Esc · 우클릭: 취소</color>", 22, JokerLight);
            Stretch(hintText.Rect);
            var hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            hintGroup.blocksRaycasts = false;
            hintGroup.alpha = 0f;

            // 턴 종료 버튼: 우하단 x 1626~1890, y 42~138 (슬롯 조작부 y150 아래)
            var endRoot = Place(Node(root, "EndTurn"), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-162f, 90f), new Vector2(264f, 96f));
            var endGlow = Img(endRoot, "Glow", HandArtBaker.Load(Art("SoftGlow")), new Color(1f, 0.42f, 0.18f, 0f));
            endGlow.rectTransform.sizeDelta = new Vector2(384f, 240f);
            var endTurn = PixelButton(endRoot, "Button", HandArtBaker.Load(Art("PanelEndTurn")), "턴 종료", 33, out var endLabel);
            Stretch((RectTransform)endTurn.transform);
            endLabel.Rect.offsetMin = new Vector2(0f, 2f);
            var key = Label(endTurn.transform, "Key", "E", 16, new Color(1f, 0.85f, 0.6f, 0.6f), TextAlignmentOptions.BottomRight);
            Stretch(key.Rect);
            key.Rect.offsetMin = new Vector2(18f, 18f);
            key.Rect.offsetMax = new Vector2(-21f, -18f);
            UnityEventTools.AddPersistentListener(endTurn.onClick, module.OnEndTurnClicked);

            // 효과 템플릿 (실행 중에는 Stage.FxLayer에 복제된다)
            var fxRoot = Place(Node(root, "Fx"), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var fx = fxRoot.gameObject.AddComponent<HandFx>();
            var glowT = Img(fxRoot, "Glow", HandArtBaker.Load(Art("SoftGlow")), Color.white);
            var starT = Img(fxRoot, "Star", HandArtBaker.Load(Art("Star")), Color.white);
            var sweepT = Img(fxRoot, "Sweep", HandArtBaker.Load(Art("Stripe")), Color.white);
            var textT = Node(fxRoot, "Text");
            var textGroup = textT.gameObject.AddComponent<CanvasGroup>();
            textGroup.blocksRaycasts = false;
            textGroup.interactable = false;
            var textIcon = Icon(textT, "Icon", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Icons/Symbols/GoldenChip.png"), Color.white);
            var textLabel = Label(textT, "Label", "칩 +1", 33, Theme.Gold, wrap: false);
            Center(textLabel.Rect, 0f, 0f, 240f, 46f);
            foreach (var t in new Component[] { glowT, starT, sweepT, textT }) t.gameObject.SetActive(false);
            Set(fx, "glowTemplate", glowT);
            Set(fx, "starTemplate", starT);
            Set(fx, "sweepTemplate", sweepT);
            Set(fx, "textTemplate", textGroup);
            Set(fx, "textIcon", textIcon);

            Set(module, "cardRoot", cardRoot);
            SetArray(module, "hits", hits);
            Set(module, "fx", fx);
            Set(module, "hintGroup", hintGroup);
            Set(module, "endRoot", endRoot);
            Set(module, "endTurn", endTurn);
            Set(module, "endGlow", endGlow);
            Set(module, "endLabel", endLabel);

            SavePrefab(root.gameObject, HandPath);
        }
    }
}
