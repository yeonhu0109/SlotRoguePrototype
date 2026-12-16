using System.Collections.Generic;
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
    /// HUD 프리팹 생성 (에디터 전용, 한 번 실행 → 프리팹이 원본). 다시 실행하면 같은 경로에 덮어쓴다(GUID 유지).
    ///   Prefabs/Hud/Hud.prefab     — Stage.HudLayer: 적 HUD(상단 중앙), 의도 아이콘, 플레이어 HUD(좌하단), 로그(우상단)
    ///   Prefabs/Hud/Fx.prefab      — Stage.FxLayer: 떠오르는 글자·배너·비네트 템플릿
    ///   Prefabs/Hud/Overlay.prefab — Stage.OverlayLayer: 승리/패배 화면 (Panel은 평소 꺼져 있음)
    /// 레이아웃 값은 프로토타입 HudView/HudOverlay와 같다 (캔버스 1920×1080, 6단위 격자).
    /// </summary>
    public static class HudPrefabBuilder
    {
        public const string Folder = "Assets/_Project/Prefabs/Hud";
        public const string HudPath = Folder + "/Hud.prefab";
        public const string FxPath = Folder + "/Fx.prefab";
        public const string OverlayPath = Folder + "/Overlay.prefab";

        const float IconUnits = 10 * Stage.PixelScale;
        static readonly Color GaugeOff = new Color(0.16f, 0.13f, 0.1f, 0.95f);

        static Sprite S(string name) => HudArtBaker.Load(name);

        [MenuItem("SlotRogue/Build Prefabs/Hud")]
        public static void BuildAll()
        {
            BuildHud();
            BuildFx();
            BuildOverlay();
            AssetDatabase.SaveAssets();
        }

        // ───────────── HUD ─────────────

        static void BuildHud()
        {
            var root = Stretch(Node(null, "Hud"));
            var hud = root.gameObject.AddComponent<HudModule>();
            SetInt(hud, "order", 30);
            BuildEnemyHud(root, hud);
            BuildIntent(root, hud);
            BuildPlayerHud(root, hud);
            BuildLog(root, hud);

            Set(hud, "swordIcon", S("Sword"));
            Set(hud, "shieldIcon", S("Shield"));
            Set(hud, "stakeIcon", S("StakeUp"));
            Set(hud, "flameIcon", S("Flame"));
            Set(hud, "plateSword", S("PlateSword"));
            Set(hud, "plateShield", S("PlateShield"));
            Set(hud, "plateStake", S("PlateStake"));
            Set(hud, "plateFlame", S("PlateFlame"));
            SavePrefab(root.gameObject, HudPath);
        }

        // 적 HUD  x 510~1410, y 930~1068 (상단 중앙)
        static void BuildEnemyHud(RectTransform root, HudModule hud)
        {
            var panel = Img(root, "EnemyHud", S("PanelHud"), Color.white);
            var rt = Place(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(900f, 138f));

            var name = Label(rt, "Name", "딜러", 33, Theme.Text);
            Place(name.Rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(540f, 48f));

            // 층 진행: 마름모 3개 + "1층 / 3"
            var pips = new Image[EnemyRoster.Count];
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i] = Icon(rt, "FloorPip" + i, S("Diamond"), i == 0 ? Theme.Blood : new Color(0.25f, 0.23f, 0.23f));
                TopLeft(pips[i].rectTransform, 30f + i * 36f, -24f, 30f, 42f);
            }
            var floor = Label(rt, "Floor", $"1층 / {EnemyRoster.Count}", 22, Theme.TextDim, TextAlignmentOptions.Left);
            TopLeft(floor.Rect, 144f, -24f, 132f, 42f);

            var bar = Bar(rt, "EnemyHp", 600f, new Color(0.78f, 0.1f, 0.12f));
            Place(bar.Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(600f, HudBar.Height));

            var block = Badge(rt, "EnemyBlock", S("Shield"), Color.white, true, "0");
            Place(block.Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-354f, -96f), block.Root.sizeDelta);
            var stake = Badge(rt, "EnemyStake", S("StakeUp"), Theme.Gold, false, "+0");
            Place(stake.Root, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(312f, -96f), stake.Root.sizeDelta);
            var stakeLabel = Label(rt, "StakeLabel", "판돈", 16, Theme.TextDim, TextAlignmentOptions.Left, false);
            Place(stakeLabel.Rect, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(390f, -42f), new Vector2(72f, 24f));

            Set(hud, "enemyName", name);
            Set(hud, "floorText", floor);
            SetArray(hud, "floorPips", pips);
            Set(hud, "enemyBar", bar);
            Set(hud, "enemyBlock", block);
            Set(hud, "enemyStake", stake);
        }

        static void BuildIntent(RectTransform root, HudModule hud)
        {
            var intent = Place(Node(root, "Intent"), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(300f, 108f));
            var group = intent.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var pop = intent.gameObject.AddComponent<HudPop>();

            var plates = new[] { "PlateSword", "PlateShield", "PlateStake", "PlateFlame" };
            var icons = new[] { "Sword", "Shield", "StakeUp", "Flame" };
            var parts = new HudIntentPart[plates.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                var part = Place(Node(intent, "Part" + i), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-18f + i * 120f, 66f), new Vector2(84f, 84f));
                var plate = Img(part, "Plate", S(plates[i]), Color.white);
                Stretch(plate.rectTransform);
                var icon = Icon(part, "Icon", S(icons[i]), Color.white);
                Center(icon.rectTransform, 0f, 0f, IconUnits, IconUnits);
                var ban = Icon(part, "Ban", S("Ban"), Color.white);
                Center(ban.rectTransform, 0f, 0f, IconUnits, IconUnits);
                ban.gameObject.SetActive(false);
                var num = Label(part, "Num", "6", 33, new Color(1f, 0.35f, 0.3f), TextAlignmentOptions.Left, wrap: false);
                Place(num.Rect, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(48f, 0f), new Vector2(72f, 44f));
                parts[i] = part.gameObject.AddComponent<HudIntentPart>();
                Set(parts[i], "plate", plate);
                Set(parts[i], "icon", icon);
                Set(parts[i], "ban", ban);
                Set(parts[i], "number", num);
                if (i > 0) part.gameObject.SetActive(false);
            }
            var desc = Label(intent, "Desc", "공격 6", 16, new Color(0.9f, 0.82f, 0.65f), wrap: false);
            Place(desc.Rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(400f, 24f));

            Set(hud, "intentRoot", intent);
            Set(hud, "intentGroup", group);
            Set(hud, "intentPop", pop);
            SetArray(hud, "intentParts", parts);
            Set(hud, "intentDesc", desc);
        }

        // 플레이어 HUD  x 24~408, y 6~294 (좌하단)
        static void BuildPlayerHud(RectTransform root, HudModule hud)
        {
            var panel = Img(root, "PlayerHud", S("PanelHud"), Color.white);
            var rt = Place(panel.rectTransform, Vector2.zero, Vector2.zero, new Vector2(24f, 6f), new Vector2(384f, 288f));

            // HP 줄 (y -12 ~ -72)
            var heart = Icon(rt, "Heart", S("Heart"), Color.white);
            TopLeft(heart.rectTransform, 12f, -12f, IconUnits, IconUnits);
            var bar = Bar(rt, "PlayerHp", 222f, new Color(0.8f, 0.14f, 0.16f));
            TopLeft(bar.Root, 78f, -18f, 222f, HudBar.Height);
            var block = Badge(rt, "PlayerBlock", S("Shield"), Color.white, true, "0");
            Place(block.Root, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(342f, -42f), block.Root.sizeDelta);

            // AP 줄 (y -78 ~ -132)
            var apLabel = Label(rt, "ApLabel", "AP", 22, Theme.Gold, TextAlignmentOptions.Left);
            TopLeft(apLabel.Rect, 18f, -78f, 54f, 54f);
            var orbRow = TopLeft(Node(rt, "Orbs"), 78f, -78f, 300f, 54f);
            var orbs = new List<Image>();
            for (int i = 0; i < 5; i++)
            {
                var orb = Icon(orbRow, "Orb" + i, S("Orb"), i < Battle.BaseAp ? new Color(1f, 0.78f, 0.3f) : new Color(0.22f, 0.2f, 0.2f, 0.8f));
                orb.gameObject.AddComponent<HudPop>();
                TopLeft(orb.rectTransform, i * 60f, 0f, 54f, 54f);
                if (i >= Battle.BaseAp) orb.gameObject.SetActive(false);
                orbs.Add(orb);
            }

            // 칩 / 리롤 토큰 줄 (y -138 ~ -198)
            var chips = TopLeft(Node(rt, "Chips"), 12f, -138f, 360f, IconUnits);
            var chipIcon = Icon(chips, "ChipIcon", S("Chip"), Color.white);
            TopLeft(chipIcon.rectTransform, 0f, 0f, IconUnits, IconUnits);
            var chipsText = Label(chips, "ChipsText", "0<size=16><color=#a09890> 칩</color></size>", 22, Theme.Gold, TextAlignmentOptions.Left);
            TopLeft(chipsText.Rect, 66f, 0f, 120f, IconUnits);
            var chipsPop = chipsText.gameObject.AddComponent<HudPop>();
            var tokenIcon = Icon(chips, "TokenIcon", S("Token"), Color.white);
            TopLeft(tokenIcon.rectTransform, 192f, 0f, IconUnits, IconUnits);
            var tokenText = Label(chips, "TokenText", "0", 22, new Color(0.6f, 0.95f, 0.92f), TextAlignmentOptions.Left);
            TopLeft(tokenText.Rect, 258f, 0f, 96f, IconUnits);
            var tokenPop = tokenText.gameObject.AddComponent<HudPop>();

            // 잭팟 게이지 4칸 (y -204 ~ -234)
            var jpLabel = Label(rt, "JackpotLabel", "잭팟", 16, Theme.Gold, TextAlignmentOptions.Left);
            TopLeft(jpLabel.Rect, 18f, -204f, 66f, 30f);
            var cells = new Image[Battle.JackpotMax];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = Img(rt, "Gauge" + i, S("PillGauge"), GaugeOff);
                TopLeft(cells[i].rectTransform, 84f + i * 72f, -204f, 66f, 30f);
                cells[i].gameObject.AddComponent<HudPop>();
            }

            // 상태효과 칩 (최대 2줄, y -240 ~ -282)
            var statusRow = TopLeft(Node(rt, "Status"), 12f, -240f, 360f, 48f);
            var pills = new HudPill[4];
            for (int i = 0; i < pills.Length; i++)
            {
                var bg = Img(statusRow, "Pill" + i, S("PillStatus"), Theme.Neon);
                TopLeft(bg.rectTransform, i * 90f, 0f, 84f, 24f);
                var label = Label(bg.transform, "Text", "상태", 16, Theme.Neon, TextAlignmentOptions.Center, false, wrap: false);
                Stretch(label.Rect);
                var pop = bg.gameObject.AddComponent<HudPop>();
                pills[i] = bg.gameObject.AddComponent<HudPill>();
                Set(pills[i], "background", bg);
                Set(pills[i], "label", label);
                Set(pills[i], "pop", pop);
                bg.gameObject.SetActive(false);
            }

            Set(hud, "playerBar", bar);
            Set(hud, "playerBlock", block);
            SetArray(hud, "orbs", orbs.ToArray());
            Set(hud, "chipsText", chipsText);
            Set(hud, "chipsPop", chipsPop);
            Set(hud, "tokenText", tokenText);
            Set(hud, "tokenPop", tokenPop);
            SetArray(hud, "gaugeCells", cells);
            SetArray(hud, "statusPills", pills);
        }

        // 로그  x 1446~1896, y 786~1056 (우상단)
        static void BuildLog(RectTransform root, HudModule hud)
        {
            var panel = Img(root, "LogPanel", S("PanelLog"), Color.white);
            Place(panel.rectTransform, Vector2.one, Vector2.one, new Vector2(-24f, -24f), new Vector2(450f, 270f));
            var log = Label(panel.transform, "Log", "", 16, new Color(0.75f, 0.72f, 0.68f, 0.85f), TextAlignmentOptions.BottomLeft, false);
            Stretch(log.Rect);
            log.Rect.offsetMin = new Vector2(18f, 12f);
            log.Rect.offsetMax = new Vector2(-12f, -12f);
            ForBoth(log, t => t.lineSpacing = 10f);
            // 오래된 줄이 위로 넘치면 패널 안에서 잘린다 (새 줄이 항상 아래에 보이도록)
            panel.gameObject.AddComponent<RectMask2D>().padding = new Vector4(0f, 12f, 0f, 12f);
            Set(hud, "logText", log);
        }

        /// <summary>HP 바: 패널 배경 + 잔상 + 채움(Tiled 칸) + 글자.</summary>
        static HudBar Bar(Transform parent, string name, float width, Color fillColor)
        {
            var bg = Img(parent, name, S("PanelBar"), Color.white);
            bg.rectTransform.sizeDelta = new Vector2(width, HudBar.Height);
            var pop = bg.gameObject.AddComponent<HudPop>();
            var ghost = Segment(bg.rectTransform, "Ghost", new Color(1f, 0.95f, 0.9f, 0.9f), width);
            var fill = Segment(bg.rectTransform, "Fill", fillColor, width);
            var label = Label(bg.transform, "Label", "50 / 50", 22, Theme.Text);
            Stretch(label.Rect);
            label.Rect.offsetMin = new Vector2(0f, 2f);
            var bar = bg.gameObject.AddComponent<HudBar>();
            Set(bar, "fill", fill);
            Set(bar, "ghost", ghost);
            Set(bar, "label", label);
            Set(bar, "pop", pop);
            return bar;
        }

        static Image Segment(RectTransform parent, string name, Color color, float width)
        {
            var img = Img(parent, name, S("BarSegment"), color);
            img.type = Image.Type.Tiled;
            var rt = img.rectTransform;
            const float inset = 12f;
            float w = Mathf.Round((width - inset * 2f) / Stage.PixelScale) * Stage.PixelScale;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(inset + w, -inset);
            return img;
        }

        /// <summary>아이콘 + 숫자 배지. textOnIcon이면 숫자가 아이콘 위에, 아니면 오른쪽에.</summary>
        static HudBadge Badge(Transform parent, string name, Sprite sprite, Color textColor, bool textOnIcon, string preview)
        {
            var root = Node(parent, name);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            group.alpha = 0.28f;
            var pop = root.gameObject.AddComponent<HudPop>();
            var icon = Icon(root, "Icon", sprite, Color.white);
            var text = Label(root, "Value", preview, 22, textColor, textOnIcon ? TextAlignmentOptions.Center : TextAlignmentOptions.Left);
            if (textOnIcon)
            {
                root.sizeDelta = new Vector2(IconUnits, IconUnits);
                Stretch(icon.rectTransform);
                Stretch(text.Rect);
                text.Rect.offsetMax = new Vector2(0f, 4f);
            }
            else
            {
                root.sizeDelta = new Vector2(IconUnits + 90f, IconUnits);
                Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(IconUnits, IconUnits));
                Place(text.Rect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(IconUnits + 6f, 0f), new Vector2(90f, IconUnits));
            }
            var badge = root.gameObject.AddComponent<HudBadge>();
            Set(badge, "text", text);
            Set(badge, "pop", pop);
            Set(badge, "group", group);
            return badge;
        }

        // ───────────── Fx ─────────────

        static void BuildFx()
        {
            var root = Stretch(Node(null, "HudFx"));
            var fx = root.gameObject.AddComponent<HudFx>();

            var floatT = Label(root, "FloatText", "-6", 66, Color.white, wrap: false);
            Center(floatT.Rect, 0f, 0f, 600f, 92f);
            floatT.gameObject.SetActive(false);

            var band = Img(root, "Banner", S("PanelBanner"), Color.white);
            Center(band.rectTransform, 0f, 150f, 540f, 96f);
            var group = band.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var bannerText = Label(band.transform, "Text", "1층 · 1턴", 44, Theme.Gold);
            Stretch(bannerText.Rect);
            band.gameObject.SetActive(false);

            var vignette = Img(root, "Vignette", S("Vignette"), Color.clear);
            Stretch(vignette.rectTransform);
            vignette.gameObject.SetActive(false);

            Set(fx, "floatTemplate", floatT);
            Set(fx, "bannerTemplate", group);
            Set(fx, "vignetteTemplate", vignette);
            SavePrefab(root.gameObject, FxPath);
        }

        // ───────────── 승리/패배 오버레이 ─────────────

        static void BuildOverlay()
        {
            var root = Stretch(Node(null, "HudOverlay"));
            var overlay = root.gameObject.AddComponent<HudOverlay>();

            var panel = Stretch(Node(root, "Panel"));
            var group = panel.gameObject.AddComponent<CanvasGroup>();

            var dim = Img(panel, "Dim", null, new Color(0.01f, 0.005f, 0.01f, 0.96f), true);
            Stretch(dim.rectTransform);
            var vig = Img(panel, "Vignette", S("Vignette"), new Color(0.12f, 0.08f, 0.02f, 0.55f));
            Stretch(vig.rectTransform);

            var content = Stretch(Node(panel, "Content"));
            var color = Theme.Gold;
            var glow = Icon(content, "Glow", S("SoftGlow"), new Color(color.r, color.g, color.b, 0.25f));
            glow.preserveAspect = false;
            Center(glow.rectTransform, 0f, 150f, 960f, 384f);
            var title = Label(content, "Title", "런 클리어!", 110, color, shadowDistance: 10f);
            Center(title.Rect, 0f, 150f, 1400f, 160f);
            var sub = Label(content, "Sub", "심연의 딜러까지 모두 쓰러뜨렸다. 테이블은 당신의 것.", 33, Theme.Text);
            Center(sub.Rect, 0f, 40f, 1400f, 44f);
            var stats = Label(content, "Stats", $"도달 층 {EnemyRoster.Count} / {EnemyRoster.Count}", 22, Theme.TextDim);
            Center(stats.Rect, 0f, -20f, 1400f, 36f);

            var pips = new Image[EnemyRoster.Count];
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i] = Icon(content, "Pip" + i, S("Diamond"), Theme.Gold);
                Center(pips[i].rectTransform, (i - 1) * 54f, -84f, 30f, 42f);
            }

            var again = PixelButton(content, "NewRun", S("ButtonVictory"), "새 런 시작  <size=16><color=#a09890>[Enter]</color></size>", 33, out _);
            Center((RectTransform)again.transform, 0f, -192f, 384f, 90f);
            again.gameObject.AddComponent<HudHover>();
            UnityEventTools.AddPersistentListener(again.onClick, overlay.OnNewRunClicked);

            Set(overlay, "panel", group);
            Set(overlay, "vignette", vig);
            Set(overlay, "content", content);
            Set(overlay, "glow", glow);
            Set(overlay, "title", title);
            Set(overlay, "sub", sub);
            Set(overlay, "stats", stats);
            SetArray(overlay, "pips", pips);
            Set(overlay, "newRun", again);
            Set(overlay, "buttonVictory", S("ButtonVictory"));
            Set(overlay, "buttonDefeat", S("ButtonDefeat"));
            panel.gameObject.SetActive(false);
            SavePrefab(root.gameObject, OverlayPath);
        }
    }
}
