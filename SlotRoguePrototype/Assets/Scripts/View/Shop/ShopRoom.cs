using System.Collections;
using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>조준 대상 표식. Index ≥ 0 = 진열 인덱스, <see cref="SeatIndex"/> = 테이블 복귀.</summary>
    public sealed class ShopTarget : MonoBehaviour
    {
        public const int SeatIndex = -1;
        public int Index;
    }

    /// <summary>
    /// 상점 구역 3D (테이블 뒤, z -4.5..-9, x -5..5).
    /// 고정 구조(바닥·벽·간판·받침대·카운터·조명)는 한 번 만들고, 진열품은 방문마다 <see cref="Stock"/>로 다시 놓는다.
    /// 유물 3개는 뒷벽 앞 받침대, 심볼 상품(추가·강화·제거)은 왼쪽 카운터에 놓인다.
    /// </summary>
    public sealed class ShopRoom
    {
        public const float ZNear = -4.5f, ZFar = -9f, XHalf = 5f, WallHeight = 3.4f;

        /// <summary>진열품 하나 (조준 대상 + 떠 있는 아이콘).</summary>
        public sealed class Display
        {
            public int Index;
            public Transform Root;
            public Transform Icon;
            public SpriteRenderer Sprite;
            public SpriteRenderer Badge;
            public Light Light;
            public float LightIntensity;
            public float Phase;
            public bool Gone;
        }

        static readonly Vector3[] RelicSlots = { new Vector3(-2.2f, 0f, -8f), new Vector3(0f, 0f, -8.2f), new Vector3(2.2f, 0f, -8f) };
        static readonly Vector3[] CounterSlots =
        {
            new Vector3(-4.1f, 0f, -5.6f), new Vector3(-4.1f, 0f, -6.4f), new Vector3(-4.1f, 0f, -7.2f), new Vector3(-4.1f, 0f, -8f),
        };

        readonly Transform root;
        readonly Transform stockRoot;
        readonly List<Light> relicLights = new List<Light>();
        public readonly List<Display> Displays = new List<Display>();

        /// <summary>복귀 표식 위치 (의자 뒤 바닥).</summary>
        public static readonly Vector3 SeatMarkerPos = new Vector3(0f, 0f, -4.1f);

        public ShopRoom(Transform world)
        {
            root = new GameObject("ShopArea").transform;
            root.SetParent(world, false);
            stockRoot = new GameObject("Stock").transform;
            stockRoot.SetParent(root, false);
            BuildStructure();
        }

        // ───────────── 고정 구조 ─────────────

        void BuildStructure()
        {
            float zMid = (ZNear + ZFar) * 0.5f, depth = ZNear - ZFar;
            var carpet = Materials.PixelLit(ShopArt.Carpet, Color.white, new Vector2(XHalf * 2f, depth));
            var wall = Materials.PixelLit(ShopArt.WallPanel, Color.white, new Vector2(XHalf * 2f / 1.2f, WallHeight / 1.2f));
            var sideWall = Materials.PixelLit(ShopArt.WallPanel, Color.white, new Vector2(depth / 1.2f, WallHeight / 1.2f));
            var stone = Materials.PixelLit(ShopArt.Stone, Color.white);

            // 바닥·벽 (콜라이더 포함). 바닥은 얇은 박스라 위면 y=0.
            Box("Floor", new Vector3(0f, -0.05f, zMid), new Vector3(XHalf * 2f, 0.1f, depth), carpet);
            Box("BackWall", new Vector3(0f, WallHeight * 0.5f, ZFar - 0.1f), new Vector3(XHalf * 2f, WallHeight, 0.2f), wall);
            Box("WallL", new Vector3(-XHalf - 0.1f, WallHeight * 0.5f, zMid), new Vector3(0.2f, WallHeight, depth), sideWall);
            Box("WallR", new Vector3(XHalf + 0.1f, WallHeight * 0.5f, zMid), new Vector3(0.2f, WallHeight, depth), sideWall);

            // 방 전체를 받치는 보이지 않는 안전 바닥·경계 (테이블 쪽 방 구조가 아직 없어도 걸을 수 있게)
            Invisible("SafetyFloor", new Vector3(0f, -0.6f, -2f), new Vector3(12f, 1f, 14f));
            Invisible("BoundL", new Vector3(-6.3f, 1.5f, -2f), new Vector3(0.6f, 3f, 14f));
            Invisible("BoundR", new Vector3(6.3f, 1.5f, -2f), new Vector3(0.6f, 3f, 14f));
            Invisible("BoundFront", new Vector3(0f, 1.5f, 5.3f), new Vector3(12f, 3f, 0.6f));
            Invisible("TableBlock", new Vector3(0f, 0.6f, 0.6f), new Vector3(3.6f, 1.2f, 3.6f));

            // 받침대 (유물)
            foreach (var p in RelicSlots)
            {
                Box("Pedestal", p + new Vector3(0f, 0.5f, 0f), new Vector3(0.6f, 1f, 0.6f), stone);
                Box("PedestalTop", p + new Vector3(0f, 1.03f, 0f), new Vector3(0.7f, 0.06f, 0.7f), Materials.Lit(Theme.Brass, 0.6f, 0.4f));
                var spot = AddLight("RelicSpot", p + new Vector3(0f, 2.9f, 0.3f), LightType.Spot, new Color(1f, 0.78f, 0.45f), 4f, 3.5f);
                spot.transform.LookAt(p + new Vector3(0f, 1f, 0f));
                spot.spotAngle = 40f;
                relicLights.Add(spot);
            }

            // 카운터 (심볼 상품)
            Box("Counter", new Vector3(-4.2f, 0.45f, -6.8f), new Vector3(0.9f, 0.9f, 3.2f), stone);
            Box("CounterTop", new Vector3(-4.2f, 0.92f, -6.8f), new Vector3(1f, 0.05f, 3.3f), Materials.Lit(Theme.Wood, 0f, 0.5f));

            // 간판
            var sign = Quad("Sign", new Vector3(0f, 2.65f, ZFar + 0.02f), new Vector2(2f, 0.65f), ShopArt.Sign);
            sign.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // 정면이 +z(플레이어 쪽)
            AddLight("SignGlow", new Vector3(0f, 2.6f, ZFar + 0.6f), LightType.Point, new Color(0.45f, 0.95f, 0.9f), 1.6f, 3f);

            // 천장 등 (따뜻한 램프 두 개)
            AddLight("LampA", new Vector3(-2.5f, 3f, -6.5f), LightType.Point, new Color(1f, 0.7f, 0.4f), 1.2f, 5f);
            AddLight("LampB", new Vector3(2.5f, 3f, -6.5f), LightType.Point, new Color(1f, 0.7f, 0.4f), 1f, 5f);
            Box("LampShadeA", new Vector3(-2.5f, 3.15f, -6.5f), new Vector3(0.4f, 0.12f, 0.4f), Materials.Unlit(new Color(1f, 0.8f, 0.5f)), false);
            Box("LampShadeB", new Vector3(2.5f, 3.15f, -6.5f), new Vector3(0.4f, 0.12f, 0.4f), Materials.Unlit(new Color(1f, 0.8f, 0.5f)), false);

            // 테이블 복귀 표식 (바닥 고리 + 조준용 트리거)
            var marker = Quad("SeatMarker", SeatMarkerPos + new Vector3(0f, 0.02f, 0f), new Vector2(0.7f, 0.7f), ShopArt.SeatMarker);
            marker.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var seat = new GameObject("SeatTarget");
            seat.transform.SetParent(root, false);
            seat.transform.localPosition = SeatMarkerPos + new Vector3(0f, 0.7f, 0.5f);
            var trig = seat.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.size = new Vector3(1.6f, 1.4f, 0.8f);
            seat.AddComponent<ShopTarget>().Index = ShopTarget.SeatIndex;
        }

        // ───────────── 진열 ─────────────

        /// <summary>방문마다 진열을 새로 놓는다.</summary>
        public void Stock(IReadOnlyList<ShopItem> items)
        {
            foreach (var d in Displays) if (d.Root != null) Object.Destroy(d.Root.gameObject);
            Displays.Clear();
            int relic = 0, counter = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                Display d;
                if (item.Kind == ShopItemKind.Relic)
                {
                    if (relic >= RelicSlots.Length) continue;
                    d = MakeDisplay(i, RelicSlots[relic] + new Vector3(0f, 1.45f, 0f), ShopArt.RelicIcon(item.Relic), 0.45f, null);
                    d.Light = relicLights[relic];
                    d.Light.intensity = 3.5f;
                    relic++;
                }
                else
                {
                    if (counter >= CounterSlots.Length) continue;
                    d = MakeDisplay(i, CounterSlots[counter] + new Vector3(0f, 1.25f, 0f), ProceduralArt.SymbolIcon(item.Symbol), 0.38f, item);
                    d.Light = AddLight("ItemGlow", CounterSlots[counter] + new Vector3(0.6f, 1.5f, 0f), LightType.Point,
                        ShopArt.KindColor(item.Kind), 0.8f, 1.4f, d.Root);
                    counter++;
                }
                d.LightIntensity = d.Light.intensity;
                d.Light.enabled = true;
                Displays.Add(d);
            }
            // 빈 받침대 조명은 끈다
            for (int r = relic; r < relicLights.Count; r++) relicLights[r].enabled = false;
        }

        Display MakeDisplay(int index, Vector3 pos, Sprite icon, float size, ShopItem symbolItem)
        {
            var go = new GameObject("Item" + index);
            go.transform.SetParent(stockRoot, false);
            go.transform.localPosition = pos;
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.6f, 0.8f, 0.6f);
            go.AddComponent<ShopTarget>().Index = index;

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(go.transform, false);
            var sr = iconGo.AddComponent<SpriteRenderer>();
            sr.sprite = icon;
            float units = icon.rect.width / icon.pixelsPerUnit;
            iconGo.transform.localScale = Vector3.one * (size / units);

            var d = new Display { Index = index, Root = go.transform, Icon = iconGo.transform, Sprite = sr, Phase = index * 0.9f };
            if (symbolItem != null)
            {
                // 종류 표식 (아이콘 오른쪽 아래)
                var badgeGo = new GameObject("Badge");
                badgeGo.transform.SetParent(iconGo.transform, false);
                var b = badgeGo.AddComponent<SpriteRenderer>();
                b.sprite = ShopArt.KindBadge(symbolItem.Kind);
                b.sortingOrder = 1;
                badgeGo.transform.localPosition = new Vector3(units * 0.42f, -units * 0.42f, -0.01f);
                badgeGo.transform.localScale = Vector3.one * 0.7f;
                d.Badge = b;
            }
            return d;
        }

        /// <summary>떠다니는 회전 + 카메라 쪽 바라보기. 상태별 색(품절·구매 불가 조준 시 어둡게).</summary>
        public void Tick(Vector3 camPos, float time)
        {
            foreach (var d in Displays)
            {
                if (d.Gone || d.Root == null) continue;
                var look = camPos - d.Root.position;
                look.y = 0f;
                float yaw = look.sqrMagnitude > 0.001f ? Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg + 180f : 0f;
                d.Icon.localRotation = Quaternion.Euler(0f, yaw + Mathf.Sin(time * 1.3f + d.Phase) * 20f, 0f);
                d.Icon.localPosition = new Vector3(0f, Mathf.Sin(time * 2f + d.Phase) * 0.04f, 0f);
            }
        }

        public void SetDim(Display d, bool dim)
        {
            var c = dim ? new Color(0.4f, 0.38f, 0.4f) : Color.white;
            d.Sprite.color = c;
            if (d.Badge != null) d.Badge.color = c;
            if (d.Light != null) d.Light.intensity = dim ? d.LightIntensity * 0.35f : d.LightIntensity;
        }

        /// <summary>구매·품절: 즉시 숨김 (pop=true면 부풀었다 사라지는 연출).</summary>
        public IEnumerator Vanish(Display d, bool pop)
        {
            if (d.Gone) yield break;
            d.Gone = true;
            d.Root.GetComponent<Collider>().enabled = false;
            if (d.Light != null) d.Light.intensity = d.LightIntensity * 0.2f;
            if (pop)
            {
                var start = d.Icon.localScale;
                for (float t = 0f; t < 0.35f; t += Time.deltaTime)
                {
                    float k = t / 0.35f;
                    float s = k < 0.35f ? Mathf.Lerp(1f, 1.5f, k / 0.35f) : Mathf.Lerp(1.5f, 0f, (k - 0.35f) / 0.65f);
                    d.Icon.localScale = start * s;
                    d.Icon.localPosition += Vector3.up * Time.deltaTime * 0.6f;
                    yield return null;
                }
            }
            d.Icon.gameObject.SetActive(false);
        }

        // ───────────── 헬퍼 ─────────────

        GameObject Box(string name, Vector3 pos, Vector3 size, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        void Invisible(string name, Vector3 pos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            go.AddComponent<BoxCollider>().size = size;
        }

        GameObject Quad(string name, Vector3 pos, Vector2 size, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            var units = sprite.rect.size / sprite.pixelsPerUnit;
            go.transform.localScale = new Vector3(size.x / units.x, size.y / units.y, 1f);
            return go;
        }

        Light AddLight(string name, Vector3 pos, LightType type, Color color, float intensity, float range, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : root, false);
            if (parent != null) go.transform.position = pos; else go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
