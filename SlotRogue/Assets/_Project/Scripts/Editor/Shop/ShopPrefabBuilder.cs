using System.IO;
using SlotRogue.Core;
using SlotRogue.Game;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 상점 프리팹·머티리얼 생성기 (에디터 전용, 한 번 실행 → 이후 프리팹이 원본, 인스펙터에서 고친다).
    /// 다시 실행하면 같은 경로에 덮어쓴다(GUID 유지 → 씬 참조 유지, 단 프리팹을 손으로 고친 내용은 사라짐).
    ///   Prefabs/Shop/ShopArea.prefab — ShopModule + ShopArea 루트, Visual(융단 바닥·받침대·카운터·간판·램프·복귀 표식), SafetyFloor,
    ///                                  Lights, Slots/Slot0~6(상품 자리), SeatTarget, StandPoint, Player(1인칭)
    ///   Prefabs/Shop/ShopUi.prefab   — 조준점·배너·툴팁·안내·떠오르는 글씨 원본
    ///   Art/Shop/Materials/*.mat     — URP Lit/Unlit 그레이박스 머티리얼
    /// 좌표는 ShopSpot(월드 0,0,-6.5) 기준 로컬. 상점 바닥(걷는 면) y = 0. 방 벽·천장은 Table 모듈(CasinoRoom) 담당.
    /// </summary>
    public static class ShopPrefabBuilder
    {
        public const string PrefabFolder = ProjectSetup.Root + "/Prefabs/Shop";
        public const string AreaPrefabPath = PrefabFolder + "/ShopArea.prefab";
        public const string UiPrefabPath = PrefabFolder + "/ShopUi.prefab";
        const string MaterialFolder = ShopArtBaker.ArtFolder + "/Materials";

        // 프로토타입 ShopRoom 배치 (월드 → ShopSpot 로컬: z + 6.5)
        static readonly Vector3[] RelicBases = { new Vector3(-2.2f, 0f, -1.5f), new Vector3(0f, 0f, -1.7f), new Vector3(2.2f, 0f, -1.5f) };
        static readonly Vector3[] CounterBases =
        {
            new Vector3(-4.1f, 0f, 0.9f), new Vector3(-4.1f, 0f, 0.1f), new Vector3(-4.1f, 0f, -0.7f), new Vector3(-4.1f, 0f, -1.5f),
        };
        static readonly Vector3 CounterCenter = new Vector3(-4.2f, 0f, -0.3f);
        static readonly Vector3 SeatMarkerPos = new Vector3(0f, 0f, 2.4f);   // 월드 (0, 0, -4.1): 의자 뒤 바닥
        static readonly Vector3 StandEye = new Vector3(0f, 1.6f, 2.1f);      // 월드 (0, 1.6, -4.4)
        const float StandYaw = 180f, StandPitch = 8f;
        const float SignZ = -2.48f;                                          // 월드 z -8.98 (뒷벽 -9 바로 앞)
        // 상점 바닥: 월드 x -5~5, z -9~-4.5, 두께 0.1 (윗면 y 0)
        static readonly Vector3 FloorSize = new Vector3(10f, 0.1f, 4.5f);
        const float FloorCenterZ = -0.25f;                                   // 월드 z -6.75
        // 안전 바닥 (보이지 않음): 월드 중심 (0, -0.6, -2), 12×1×14 → 윗면 y -0.1
        static readonly Vector3 SafetyCenter = new Vector3(0f, -0.6f, 4.5f);
        static readonly Vector3 SafetySize = new Vector3(12f, 1f, 14f);

        [MenuItem("SlotRogue/Shop/Build Prefabs")]
        public static void BuildAll()
        {
            ShopArtBaker.BakeAll();
            Directory.CreateDirectory(PrefabFolder);
            Directory.CreateDirectory(MaterialFolder);
            BuildArea();
            BuildUi();
            AssetDatabase.SaveAssets();
            Debug.Log("[Shop] 프리팹 생성 완료");
        }

        // ───────────── 머티리얼 ─────────────

        static Material Mat(string name, string shader, Color color, Texture texture = null, float metallic = 0f, float smoothness = 0.2f)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = Shader.Find(shader);
            m.SetColor("_BaseColor", color);
            if (texture != null) m.SetTexture("_BaseMap", texture);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ───────────── ShopArea ─────────────

        static void BuildArea()
        {
            var stone = Mat("Shop_Stone", "Universal Render Pipeline/Lit", Color.white,
                AssetDatabase.LoadAssetAtPath<Texture2D>(ShopArtBaker.StonePath), 0f, 0.1f);
            var brass = Mat("Shop_Brass", "Universal Render Pipeline/Lit", Theme.Brass, null, 0.6f, 0.4f);
            var wood = Mat("Shop_Wood", "Universal Render Pipeline/Lit", Theme.Wood, null, 0f, 0.5f);
            var carpet = Mat("Shop_Carpet", "Universal Render Pipeline/Lit", Color.white,
                AssetDatabase.LoadAssetAtPath<Texture2D>(ShopArtBaker.CarpetPath), 0f, 0.1f);
            carpet.SetTextureScale("_BaseMap", new Vector2(FloorSize.x, FloorSize.z)); // 텍스처 1장 = 1m
            var lampShade = Mat("Shop_LampShade", "Universal Render Pipeline/Unlit", new Color(1f, 0.8f, 0.5f));
            var spriteMat = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");

            var root = new GameObject("ShopArea");
            var module = root.AddComponent<ShopModule>();
            var area = root.AddComponent<ShopArea>();

            // ── Visual: 그레이박스 (나중에 아트로 통째 교체) ──
            var visual = Child(root.transform, "Visual", Vector3.zero);
            // 상점 바닥 (융단, 윗면 y = 0 = 테이블 면 높이). 방 바닥(Table, y -0.92) 위에 놓인 단.
            var floor = Box(visual, "Floor", new Vector3(0f, -FloorSize.y * 0.5f, FloorCenterZ), FloorSize, carpet, true);
            floor.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < RelicBases.Length; i++)
            {
                var p = RelicBases[i];
                var ped = Child(visual, $"Pedestal{i}", p);
                Box(ped, "Column", new Vector3(0f, 0.5f, 0f), new Vector3(0.6f, 1f, 0.6f), stone, true);
                Box(ped, "Top", new Vector3(0f, 1.03f, 0f), new Vector3(0.7f, 0.06f, 0.7f), brass, true);
            }
            var counter = Child(visual, "Counter", CounterCenter);
            Box(counter, "Body", new Vector3(0f, 0.45f, 0f), new Vector3(0.9f, 0.9f, 3.2f), stone, true);
            Box(counter, "Top", new Vector3(0f, 0.92f, 0f), new Vector3(1f, 0.05f, 3.3f), wood, true);

            MakeSprite(visual, "Sign", new Vector3(0f, 2.65f, SignZ), Quaternion.Euler(0f, 180f, 0f),
                Load(ShopArtBaker.SignPath), new Vector2(2f, 0.65f), spriteMat);
            Box(visual, "LampShadeA", new Vector3(-2.5f, 3.15f, 0f), new Vector3(0.4f, 0.12f, 0.4f), lampShade, false);
            Box(visual, "LampShadeB", new Vector3(2.5f, 3.15f, 0f), new Vector3(0.4f, 0.12f, 0.4f), lampShade, false);
            MakeSprite(visual, "SeatMarker", SeatMarkerPos + new Vector3(0f, 0.02f, 0f), Quaternion.Euler(90f, 0f, 0f),
                Load(ShopArtBaker.SeatMarkerPath), new Vector2(0.7f, 0.7f), spriteMat);

            // ── 고정 조명 ──
            var lights = Child(root.transform, "Lights", Vector3.zero);
            MakeLight(lights, "SignGlow", new Vector3(0f, 2.6f, -1.9f), LightType.Point, new Color(0.45f, 0.95f, 0.9f), 1.6f, 3f);
            MakeLight(lights, "LampA", new Vector3(-2.5f, 3f, 0f), LightType.Point, new Color(1f, 0.7f, 0.4f), 1.2f, 5f);
            MakeLight(lights, "LampB", new Vector3(2.5f, 3f, 0f), LightType.Point, new Color(1f, 0.7f, 0.4f), 1f, 5f);

            // ── 상품 자리 ──
            var slots = Child(root.transform, "Slots", Vector3.zero);
            var badgeAdd = Load(ShopArtBaker.BadgePath(ShopItemKind.AddSymbol));
            var badgeUp = Load(ShopArtBaker.BadgePath(ShopItemKind.UpgradeSymbol));
            var badgeRemove = Load(ShopArtBaker.BadgePath(ShopItemKind.RemoveSymbol));

            var relicPreview = new[] { RelicType.LuckyCoin, RelicType.AmmoBelt, RelicType.SteelVest };
            var relicSlots = new ShopDisplay[RelicBases.Length];
            for (int i = 0; i < RelicBases.Length; i++)
            {
                var p = RelicBases[i];
                var preview = relicPreview[i];
                relicSlots[i] = Display(slots, $"Slot{i}", p + new Vector3(0f, 1.45f, 0f), 0.45f,
                    Load(ShopArtBaker.RelicPath(preview)), null, RelicDatabase.Get(preview).Price,
                    new Vector3(0f, -0.7f, 0.31f), Quaternion.Euler(0f, 180f, 0f), spriteMat);
                // 받침대 스포트라이트 (상품 위에서 받침대를 비춤)
                var spot = MakeLight(relicSlots[i].transform, "Spot", new Vector3(0f, 1.45f, 0.3f), LightType.Spot, new Color(1f, 0.78f, 0.45f), 3.5f, 3.5f);
                spot.spotAngle = 40f;
                spot.transform.LookAt(relicSlots[i].transform.position + new Vector3(0f, -0.45f, 0f));
                SetField(relicSlots[i], "glow", spot);
            }

            var counterPreview = new[]
            {
                (SymbolType.Revolver, badgeAdd, ShopItem.AddPrice, ShopItemKind.AddSymbol),
                (SymbolType.Joker, badgeAdd, ShopItem.AddPrice, ShopItemKind.AddSymbol),
                (SymbolType.GoldenChip, badgeUp, ShopItem.UpgradePrice, ShopItemKind.UpgradeSymbol),
                (SymbolType.BloodKnife, badgeRemove, ShopItem.RemovePrice, ShopItemKind.RemoveSymbol),
            };
            var counterSlots = new ShopDisplay[CounterBases.Length];
            for (int i = 0; i < CounterBases.Length; i++)
            {
                var (symbol, badge, price, kind) = counterPreview[i];
                counterSlots[i] = Display(slots, $"Slot{RelicBases.Length + i}", CounterBases[i] + new Vector3(0f, 1.25f, 0f), 0.38f,
                    Load(SymbolIconBaker.PathFor(symbol)), badge, price,
                    new Vector3(0.42f, -0.65f, 0f), Quaternion.Euler(0f, -90f, 0f), spriteMat);
                var glow = MakeLight(counterSlots[i].transform, "Glow", new Vector3(0.6f, 0.25f, 0f), LightType.Point, ShopArea.KindColor(kind), 0.8f, 1.4f);
                SetField(counterSlots[i], "glow", glow);
            }

            // ── 보이지 않는 안전 바닥: 방 전체를 y≈0 높이로 받쳐 상점 단 밖(테이블 쪽)으로 걸어도 떨어지지 않게 ──
            var safety = Child(root.transform, "SafetyFloor", SafetyCenter);
            safety.gameObject.AddComponent<BoxCollider>().size = SafetySize;

            // ── 지점 ──
            var seatTarget = Child(root.transform, "SeatTarget", SeatMarkerPos + new Vector3(0f, 0.7f, 0.5f));
            var seatCol = seatTarget.gameObject.AddComponent<BoxCollider>();
            seatCol.isTrigger = true;
            seatCol.size = new Vector3(1.6f, 1.4f, 0.8f);

            var stand = Child(root.transform, "StandPoint", StandEye);
            stand.localRotation = Quaternion.Euler(StandPitch, StandYaw, 0f);

            // ── 1인칭 플레이어 (발 위치) ──
            var playerGo = new GameObject("Player");
            playerGo.transform.SetParent(root.transform, false);
            playerGo.transform.localPosition = StandEye - new Vector3(0f, 1.6f, 0f);
            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.stepOffset = 0.25f;
            cc.enabled = false;
            var fp = playerGo.AddComponent<FirstPersonController>();
            SetField(fp, "body", cc);

            // ── 참조 연결 ──
            SetArray(area, "relicSlots", relicSlots);
            SetArray(area, "counterSlots", counterSlots);
            SetField(area, "standPoint", stand);
            SetField(area, "seatTarget", seatCol);
            SetField(area, "addBadge", badgeAdd);
            SetField(area, "upgradeBadge", badgeUp);
            SetField(area, "removeBadge", badgeRemove);

            SetField(module, "area", area);
            SetField(module, "player", fp);
            var so = new SerializedObject(module);
            so.FindProperty("order").intValue = 40;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, AreaPrefabPath);
            Object.DestroyImmediate(root);
        }

        static ShopDisplay Display(Transform parent, string name, Vector3 pos, float iconSize, Sprite previewIcon, Sprite previewBadge,
            int previewPrice, Vector3 tagPos, Quaternion tagRot, Material spriteMat)
        {
            var slot = Child(parent, name, pos);
            var col = slot.gameObject.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.6f, 0.8f, 0.6f);
            var display = slot.gameObject.AddComponent<ShopDisplay>();

            var pivot = Child(slot, "IconPivot", Vector3.zero);
            pivot.localRotation = Quaternion.Euler(0f, 180f, 0f); // 편집 화면: 플레이어 쪽(+z)을 봄
            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(pivot, false);
            var icon = iconGo.AddComponent<SpriteRenderer>();
            icon.sharedMaterial = spriteMat;
            icon.sprite = previewIcon;
            if (previewIcon != null)
            {
                float units = Mathf.Max(previewIcon.rect.width, previewIcon.rect.height) / previewIcon.pixelsPerUnit;
                iconGo.transform.localScale = Vector3.one * (iconSize / units);
            }

            var badgeGo = new GameObject("Badge");
            badgeGo.transform.SetParent(pivot, false);
            badgeGo.transform.localPosition = new Vector3(iconSize * 0.42f, -iconSize * 0.42f, -0.01f);
            var badge = badgeGo.AddComponent<SpriteRenderer>();
            badge.sharedMaterial = spriteMat;
            badge.sortingOrder = 1;
            badge.sprite = previewBadge;
            badge.enabled = previewBadge != null;
            // 표식 월드 크기 ≈ 0.13m (9px)
            badgeGo.transform.localScale = Vector3.one * (0.13f / (9f / (100f / 6f)));

            var tagGo = new GameObject("PriceTag", typeof(RectTransform));
            tagGo.transform.SetParent(slot, false);
            tagGo.transform.localPosition = tagPos;
            tagGo.transform.localRotation = tagRot;
            var tag = tagGo.AddComponent<TextMeshPro>();
            tag.font = TMP_Settings.defaultFontAsset;
            tag.text = $"{previewPrice} 칩";
            tag.fontSize = 1.3f;
            tag.color = Theme.Gold;
            tag.alignment = TextAlignmentOptions.Center;
            tag.textWrappingMode = TextWrappingModes.NoWrap;
            tag.rectTransform.sizeDelta = new Vector2(0.7f, 0.2f);

            SetField(display, "aimCollider", col);
            SetField(display, "iconPivot", pivot);
            SetField(display, "icon", icon);
            SetField(display, "badge", badge);
            SetField(display, "priceTag", tag);
            SetFloat(display, "iconSize", iconSize);
            return display;
        }

        // ───────────── ShopUi ─────────────

        static void BuildUi()
        {
            var panel = Load(ShopArtBaker.PanelPath);
            var font = TMP_Settings.defaultFontAsset;
            int uiLayer = LayerMask.NameToLayer("UI");

            var root = UiRect(null, "ShopUi", uiLayer);
            Stretch(root);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 1f; // 편집 화면에서 보이게. 실행하면 ShopModule이 숨긴다
            group.interactable = false;
            group.blocksRaycasts = false;
            var ui = root.gameObject.AddComponent<ShopUi>();

            // 조준점 (5px × 6)
            var cross = UiImage(root, "Crosshair", Load(ShopArtBaker.CrosshairPath), uiLayer);
            Place(cross.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));

            // 상단 배너
            var banner = UiImage(root, "Banner", panel, uiLayer);
            banner.type = Image.Type.Sliced;
            Place(banner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(880f, 78f));
            var bannerText = Text(banner.rectTransform, "Text", "상점 — 칩 20   ·   승리 보상 +8", 33, Theme.Gold, font, uiLayer);
            Stretch(bannerText.rectTransform);

            // 툴팁 (조준점 아래)
            var tip = UiImage(root, "Tooltip", panel, uiLayer);
            tip.type = Image.Type.Sliced;
            Place(tip.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(660f, 230f));
            var title = TipLine(tip.rectTransform, "Title", "행운의 동전", 44, Theme.Gold, -18f, font, uiLayer);
            var desc = TipLine(tip.rectTransform, "Desc", "3매치 라인마다 칩 +2", 33, Theme.Text, -76f, font, uiLayer);
            var price = TipLine(tip.rectTransform, "Price", "가격 10 칩", 33, Theme.Brass, -122f, font, uiLayer);
            var action = TipLine(tip.rectTransform, "Action", "좌클릭: 구매", 33, Theme.Neon, -168f, font, uiLayer);

            // 조작 안내 (아래)
            var hint = Text(root, "Hint", "WASD 이동 · 마우스 시점 · 좌클릭 구매 · E 테이블로 돌아가기 · Esc 커서 해제", 22, Theme.TextDim, font, uiLayer);
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(1700f, 40f));

            // 떠오르는 글씨 원본 (그림자 + 글자, 비활성)
            var floatRoot = UiRect(root, "FloatTemplate", uiLayer);
            Place(floatRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(600f, 80f));
            var shadow = Text(floatRoot, "Shadow", "-10 칩", 55, Color.black, font, uiLayer);
            Stretch(shadow.rectTransform);
            shadow.rectTransform.anchoredPosition = new Vector2(4f, -4f);
            var floatText = Text(floatRoot, "Text", "-10 칩", 55, Theme.Gold, font, uiLayer);
            Stretch(floatText.rectTransform);
            floatRoot.gameObject.SetActive(false);

            SetField(ui, "group", group);
            SetField(ui, "crosshair", cross.rectTransform);
            SetField(ui, "bannerText", bannerText);
            SetField(ui, "tooltip", tip.rectTransform);
            SetField(ui, "tipTitle", title);
            SetField(ui, "tipDesc", desc);
            SetField(ui, "tipPrice", price);
            SetField(ui, "tipAction", action);
            SetField(ui, "hint", hint);
            SetField(ui, "floatTemplate", floatRoot);

            PrefabUtility.SaveAsPrefabAsset(root.gameObject, UiPrefabPath);
            Object.DestroyImmediate(root.gameObject);
        }

        static TextMeshProUGUI TipLine(RectTransform parent, string name, string text, float size, Color color, float y, TMP_FontAsset font, int layer)
        {
            var t = Text(parent, name, text, size, color, font, layer);
            Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(620f, 50f));
            return t;
        }

        // ───────────── 헬퍼 ─────────────

        static Sprite Load(string path)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s == null) Debug.LogWarning($"[Shop] 스프라이트 없음: {path}");
            return s;
        }

        static Transform Child(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static GameObject MakeSprite(Transform parent, string name, Vector3 localPos, Quaternion rot, Sprite sprite, Vector2 size, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = mat;
            sr.sprite = sprite;
            sr.shadowCastingMode = ShadowCastingMode.Off;
            if (sprite != null)
            {
                var units = sprite.rect.size / sprite.pixelsPerUnit;
                go.transform.localScale = new Vector3(size.x / units.x, size.y / units.y, 1f);
            }
            return go;
        }

        static Light MakeLight(Transform parent, string name, Vector3 localPos, LightType type, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        static RectTransform UiRect(Transform parent, string name, int layer)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = layer };
            if (parent != null) go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static Image UiImage(Transform parent, string name, Sprite sprite, int layer)
        {
            var rt = UiRect(parent, name, layer);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color, TMP_FontAsset font, int layer)
        {
            var rt = UiRect(parent, name, layer);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void SetField(Object target, string field, Object value) => ProjectSetup.Set(target, field, value);

        static void SetField(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
