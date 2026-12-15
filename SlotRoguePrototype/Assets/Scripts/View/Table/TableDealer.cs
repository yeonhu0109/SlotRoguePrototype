using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// 딜러(적) 한 명. 프리미티브 조합 + 매 프레임 포즈 합성(숨쉬기 idle + 연출 파라미터).
    /// 연출 코루틴은 파라미터(Lean/Nod/손 오프셋 등)만 트윈하고, 실제 포즈는 LateUpdate에서 계산한다.
    /// 로컬 좌표: DealerAnchor 기준, 딜러는 -z(플레이어 쪽)를 바라본다. 테이블 윗면 y=0.
    /// </summary>
    public sealed class TableDealer : MonoBehaviour
    {
        public enum Kind { Drunk, Counter, Abyss }

        public Kind Type { get; private set; }
        /// <summary>의도 아이콘 위치 (머리 위).</summary>
        public Transform IntentAnchor { get; private set; }
        /// <summary>피해 숫자 위치 (얼굴 앞).</summary>
        public Transform HitAnchor { get; private set; }

        // ── 연출 파라미터 ──
        public float Lean, Nod, Sink, Approach, Presence;
        public float Flash, ShieldFlash, BlockLevel, Burn, EyeBoost;
        public Vector3 HandLOffset, HandROffset;

        Transform rig, body, head, shoulderL, shoulderR, handL, handR, upperL, foreL, upperR, foreR;
        Vector3 handLRest, handRRest;
        float armThickness;
        Light keyLight, burnLight;
        Color keyColor;
        float keyIntensity;
        readonly List<Material> eyeMats = new List<Material>();
        Color eyeColor;
        readonly List<Material> glowMats = new List<Material>();
        readonly List<Color> glowColors = new List<Color>();
        Material barrierMat;
        Transform flame;
        Coroutine motion;
        float seed;

        static readonly Vector3 HandRest = new Vector3(1.72f, 0.06f, -0.62f);

        // ───────────── 생성 ─────────────

        public static TableDealer Create(Transform anchor, int floor)
        {
            var go = new GameObject("Dealer");
            go.transform.SetParent(anchor, false);
            var d = go.AddComponent<TableDealer>();
            d.Type = floor <= 0 ? Kind.Drunk : floor == 1 ? Kind.Counter : Kind.Abyss;
            d.BuildCommon();
            switch (d.Type)
            {
                case Kind.Drunk: d.BuildDrunk(); break;
                case Kind.Counter: d.BuildCounter(); break;
                default: d.BuildAbyss(); break;
            }
            d.HitAnchor = Pivot(d.head, "HitAnchor", new Vector3(0f, 0.12f, -0.4f));
            d.Approach = 1.8f;
            d.Presence = 0f;
            d.LateUpdate();
            return d;
        }

        void BuildCommon()
        {
            seed = UnityEngine.Random.value * 10f;
            rig = new GameObject("Rig").transform;
            rig.SetParent(transform, false);
            body = Pivot(rig, "Body", new Vector3(0f, 0f, 0.12f));
            handL = Pivot(rig, "HandL", Vector3.zero);
            handR = Pivot(rig, "HandR", Vector3.zero);
            handLRest = new Vector3(-HandRest.x, HandRest.y, HandRest.z);
            handRRest = HandRest;

            // 키 라이트: 딜러 앞 위에서 비춤 (그림자 없음)
            var keyGo = new GameObject("KeyLight");
            keyGo.transform.SetParent(rig, false);
            keyGo.transform.localPosition = new Vector3(0f, 2.7f, -1.7f);
            keyGo.transform.LookAt(rig.TransformPoint(new Vector3(0f, 1.0f, 0.1f)));
            keyLight = keyGo.AddComponent<Light>();
            keyLight.type = LightType.Spot;
            keyLight.spotAngle = 58f;
            keyLight.range = 6f;
            keyLight.shadows = LightShadows.None;

            // 손 불꽃 (소각) + 점광원
            flame = TableArt.Glow(handL, "Flame", new Vector3(0f, 0.28f, 0f), new Vector2(0.5f, 0.5f),
                TableArt.Unlit(Color.white, HudArt.Flame.texture)).transform;
            flame.gameObject.AddComponent<TableBillboard>();
            flame.localScale = Vector3.zero;
            var burnGo = new GameObject("BurnLight");
            burnGo.transform.SetParent(handL, false);
            burnGo.transform.localPosition = new Vector3(0f, 0.35f, -0.1f);
            burnLight = burnGo.AddComponent<Light>();
            burnLight.type = LightType.Point;
            burnLight.color = new Color(1f, 0.5f, 0.15f);
            burnLight.range = 2.2f;
            burnLight.enabled = false;

            // 방어막 (칩 벽 오라)
            barrierMat = TableArt.UnlitInstance(new Color(1f, 1f, 1f, 0f));
            var shell = TableArt.ShellArc(1.0f, 1.9f, 200f, 340f, 28, new Color(0.15f, 0.42f, 1f, 0.85f), new Color(0.15f, 0.35f, 1f, 0f));
            TableArt.Glow(rig, "Barrier", new Vector3(0f, -0.02f, 0.12f), Vector2.one, barrierMat, shell);
            var ring = TableArt.FlatArc(0.97f, 1.03f, 200f, 340f, 28);
            TableArt.Glow(rig, "BarrierRing", new Vector3(0f, 0.004f, 0.12f), Vector2.one, barrierMat, ring);

            IntentAnchor = Pivot(rig, "IntentAnchor", Vector3.zero);
        }

        void SetKey(Color c, float intensity)
        {
            keyColor = c;
            keyIntensity = intensity;
            keyLight.color = c;
        }

        /// <summary>실루엣 분리를 위한 등 뒤 은은한 빛 (반투명 글로우 쿼드).</summary>
        void BackGlow(Vector3 pos, float size, Color c)
        {
            var mat = TableArt.UnlitInstance(c, TableArt.GlowTexture);
            var g = TableArt.Glow(rig, "BackGlow", pos, new Vector2(size, size), mat);
            g.AddComponent<TableBillboard>();
            glowMats.Add(mat);
            glowColors.Add(c);
        }

        GameObject Eye(Transform parent, Vector3 pos, Vector3 scale, Vector3 euler = default)
        {
            var mat = TableArt.UnlitInstance(eyeColor);
            eyeMats.Add(mat);
            return TableArt.Prim(PrimitiveType.Sphere, parent, "Eye", pos, scale, mat, euler, false);
        }

        void EyeGlow(Transform parent, Vector3 pos, float size, Color c)
        {
            var mat = TableArt.UnlitInstance(c, TableArt.GlowTexture);
            var g = TableArt.Glow(parent, "EyeGlow", pos, new Vector2(size, size), mat);
            g.AddComponent<TableBillboard>();
            glowMats.Add(mat);
            glowColors.Add(c);
        }

        void Arms(Material sleeve, float thickness, Vector3 shoulder)
        {
            armThickness = thickness;
            shoulderL = Pivot(body, "ShoulderL", new Vector3(-shoulder.x, shoulder.y, shoulder.z));
            shoulderR = Pivot(body, "ShoulderR", shoulder);
            upperL = P(PrimitiveType.Cylinder, rig, "UpperArmL", Vector3.zero, Vector3.one, sleeve).transform;
            foreL = P(PrimitiveType.Cylinder, rig, "ForeArmL", Vector3.zero, Vector3.one, sleeve).transform;
            upperR = P(PrimitiveType.Cylinder, rig, "UpperArmR", Vector3.zero, Vector3.one, sleeve).transform;
            foreR = P(PrimitiveType.Cylinder, rig, "ForeArmR", Vector3.zero, Vector3.one, sleeve).transform;
            // 어깨 관절 구
            P(PrimitiveType.Sphere, shoulderL, "Joint", Vector3.zero, Vector3.one * thickness * 1.5f, sleeve);
            P(PrimitiveType.Sphere, shoulderR, "Joint", Vector3.zero, Vector3.one * thickness * 1.5f, sleeve);
        }

        // ── 1층: 취한 도박꾼 — 축 처진 배불뚝이, 납작모자, 담배, 술병 ──
        void BuildDrunk()
        {
            eyeColor = new Color(1f, 0.72f, 0.3f);
            SetKey(new Color(1f, 0.74f, 0.45f), 1.7f);
            var shirt = TableArt.Lit(new Color(0.34f, 0.29f, 0.2f), 0f, 0.15f);
            var vest = TableArt.Lit(new Color(0.16f, 0.09f, 0.06f), 0f, 0.25f);
            var skin = TableArt.Lit(new Color(0.6f, 0.44f, 0.35f), 0f, 0.35f);
            var tweed = TableArt.Lit(new Color(0.2f, 0.17f, 0.13f), 0f, 0.1f);

            P(PrimitiveType.Sphere, body, "Belly", new Vector3(0f, 0.46f, 0f), new Vector3(1.18f, 1.02f, 0.82f), shirt);
            P(PrimitiveType.Cube, body, "VestL", new Vector3(-0.34f, 0.5f, -0.3f), new Vector3(0.3f, 0.78f, 0.14f), vest, new Vector3(0f, 22f, 4f));
            P(PrimitiveType.Cube, body, "VestR", new Vector3(0.34f, 0.5f, -0.3f), new Vector3(0.3f, 0.78f, 0.14f), vest, new Vector3(0f, -22f, -4f));
            P(PrimitiveType.Cube, body, "Tie", new Vector3(0.05f, 0.55f, -0.41f), new Vector3(0.09f, 0.42f, 0.03f), TableArt.Lit(new Color(0.55f, 0.06f, 0.07f), 0f, 0.4f), new Vector3(10f, 0f, 14f));
            P(PrimitiveType.Cylinder, body, "Neck", new Vector3(0f, 0.97f, 0f), new Vector3(0.24f, 0.08f, 0.24f), skin);
            Arms(shirt, 0.16f, new Vector3(0.5f, 0.84f, 0.02f));

            head = Pivot(body, "Head", new Vector3(0f, 1.03f, 0f));
            P(PrimitiveType.Sphere, head, "Skull", new Vector3(0f, 0.2f, -0.02f), new Vector3(0.44f, 0.42f, 0.4f), skin);
            P(PrimitiveType.Sphere, head, "Jowl", new Vector3(0f, 0.08f, -0.06f), new Vector3(0.38f, 0.2f, 0.34f), skin);
            P(PrimitiveType.Sphere, head, "Nose", new Vector3(0f, 0.18f, -0.22f), Vector3.one * 0.1f, TableArt.Lit(new Color(0.72f, 0.3f, 0.27f), 0f, 0.5f));
            P(PrimitiveType.Cylinder, head, "Cap", new Vector3(0f, 0.37f, 0.01f), new Vector3(0.47f, 0.05f, 0.47f), tweed);
            P(PrimitiveType.Sphere, head, "CapTop", new Vector3(0f, 0.4f, 0f), new Vector3(0.46f, 0.12f, 0.46f), tweed);
            P(PrimitiveType.Cube, head, "Brim", new Vector3(0f, 0.35f, -0.22f), new Vector3(0.36f, 0.025f, 0.17f), tweed, new Vector3(14f, 0f, 0f));
            Eye(head, new Vector3(-0.09f, 0.24f, -0.185f), new Vector3(0.06f, 0.028f, 0.03f), new Vector3(0f, 0f, -8f));
            Eye(head, new Vector3(0.09f, 0.24f, -0.185f), new Vector3(0.06f, 0.028f, 0.03f), new Vector3(0f, 0f, 8f));
            EyeGlow(head, new Vector3(0f, 0.24f, -0.24f), 0.45f, new Color(1f, 0.6f, 0.2f, 0.18f));

            // 담배 + 불씨
            P(PrimitiveType.Cylinder, head, "Cigarette", new Vector3(0.09f, 0.08f, -0.25f), new Vector3(0.022f, 0.07f, 0.022f),
                TableArt.Lit(new Color(0.85f, 0.82f, 0.75f)), new Vector3(75f, 0f, -30f), false);
            var ember = P(PrimitiveType.Sphere, head, "Ember", new Vector3(0.125f, 0.065f, -0.31f), Vector3.one * 0.03f, TableArt.Unlit(new Color(1f, 0.45f, 0.1f)), default, false);
            EyeGlow(ember.transform.parent, ember.transform.localPosition, 0.16f, new Color(1f, 0.45f, 0.1f, 0.6f));

            foreach (var h in new[] { handL, handR })
            {
                P(PrimitiveType.Sphere, h, "Palm", new Vector3(0f, 0.02f, 0f), new Vector3(0.22f, 0.1f, 0.26f), skin);
                P(PrimitiveType.Sphere, h, "Thumb", new Vector3(h == handL ? 0.1f : -0.1f, 0.02f, -0.06f), new Vector3(0.07f, 0.06f, 0.1f), skin);
            }

            // 술병 + 잔 (딜러와 함께 사라짐)
            var glass = TableArt.Lit(new Color(0.06f, 0.22f, 0.1f), 0.1f, 0.92f);
            P(PrimitiveType.Cylinder, rig, "Bottle", new Vector3(-2.1f, 0.2f, -0.72f), new Vector3(0.15f, 0.2f, 0.15f), glass);
            P(PrimitiveType.Sphere, rig, "BottleShoulder", new Vector3(-2.1f, 0.4f, -0.72f), new Vector3(0.15f, 0.08f, 0.15f), glass);
            P(PrimitiveType.Cylinder, rig, "BottleNeck", new Vector3(-2.1f, 0.5f, -0.72f), new Vector3(0.055f, 0.08f, 0.055f), glass);
            P(PrimitiveType.Cube, rig, "Label", new Vector3(-2.1f, 0.2f, -0.8f), new Vector3(0.1f, 0.12f, 0.005f), TableArt.Lit(new Color(0.75f, 0.68f, 0.5f)));
            var amber = TableArt.Lit(new Color(0.55f, 0.28f, 0.06f), 0f, 0.9f);
            P(PrimitiveType.Cylinder, rig, "Tumbler", new Vector3(-1.55f, 0.05f, -1.05f), new Vector3(0.11f, 0.05f, 0.11f), amber);

            BackGlow(new Vector3(0f, 1.0f, 0.9f), 3.4f, new Color(0.85f, 0.5f, 0.2f, 0.17f));
            IntentAnchor.SetParent(head, false);
            IntentAnchor.localPosition = new Vector3(0f, 0.62f, 0f);
        }

        // ── 2층: 카드 카운터 — 마른 장신, 정장, 초록 차양, 빛나는 안경, 카드 부채 ──
        void BuildCounter()
        {
            eyeColor = new Color(0.55f, 1f, 0.95f);
            SetKey(new Color(0.62f, 0.88f, 1f), 1.6f);
            var suit = TableArt.Lit(new Color(0.07f, 0.075f, 0.09f), 0f, 0.45f);
            var dark = TableArt.Lit(new Color(0.03f, 0.03f, 0.035f), 0f, 0.5f);
            var skin = TableArt.Lit(new Color(0.62f, 0.57f, 0.53f), 0f, 0.4f);

            P(PrimitiveType.Capsule, body, "Torso", new Vector3(0f, 0.5f, 0f), new Vector3(0.8f, 0.6f, 0.5f), suit);
            P(PrimitiveType.Cube, body, "Pads", new Vector3(0f, 0.9f, 0.02f), new Vector3(1.0f, 0.13f, 0.44f), suit);
            P(PrimitiveType.Cube, body, "Shirt", new Vector3(0f, 0.66f, -0.24f), new Vector3(0.2f, 0.46f, 0.02f), TableArt.Lit(new Color(0.82f, 0.82f, 0.8f), 0f, 0.3f));
            P(PrimitiveType.Cube, body, "Tie", new Vector3(0f, 0.64f, -0.255f), new Vector3(0.06f, 0.42f, 0.02f), TableArt.Lit(new Color(0.05f, 0.3f, 0.3f), 0f, 0.5f));
            P(PrimitiveType.Cube, body, "LapelL", new Vector3(-0.12f, 0.68f, -0.25f), new Vector3(0.1f, 0.5f, 0.02f), dark, new Vector3(0f, 0f, -16f));
            P(PrimitiveType.Cube, body, "LapelR", new Vector3(0.12f, 0.68f, -0.25f), new Vector3(0.1f, 0.5f, 0.02f), dark, new Vector3(0f, 0f, 16f));
            P(PrimitiveType.Cylinder, body, "Neck", new Vector3(0f, 1.0f, 0f), new Vector3(0.16f, 0.1f, 0.16f), skin);
            Arms(suit, 0.1f, new Vector3(0.46f, 0.88f, 0f));

            head = Pivot(body, "Head", new Vector3(0f, 1.06f, 0f));
            P(PrimitiveType.Sphere, head, "Skull", new Vector3(0f, 0.22f, 0f), new Vector3(0.33f, 0.44f, 0.36f), skin);
            P(PrimitiveType.Sphere, head, "Hair", new Vector3(0f, 0.34f, 0.04f), new Vector3(0.35f, 0.24f, 0.37f), TableArt.Lit(new Color(0.02f, 0.02f, 0.025f), 0f, 0.85f));
            P(PrimitiveType.Cylinder, head, "VisorBand", new Vector3(0f, 0.35f, 0f), new Vector3(0.37f, 0.022f, 0.39f), TableArt.Lit(new Color(0.04f, 0.18f, 0.09f), 0f, 0.4f));
            TableArt.Prim(PrimitiveType.Cube, head, "VisorBrim", new Vector3(0f, 0.345f, -0.25f), new Vector3(0.34f, 0.012f, 0.2f),
                TableArt.Unlit(new Color(0.15f, 0.85f, 0.45f, 0.5f)), new Vector3(16f, 0f, 0f), false);
            Eye(head, new Vector3(-0.075f, 0.22f, -0.175f), new Vector3(0.085f, 0.06f, 0.015f));
            Eye(head, new Vector3(0.075f, 0.22f, -0.175f), new Vector3(0.085f, 0.06f, 0.015f));
            P(PrimitiveType.Cube, head, "Bridge", new Vector3(0f, 0.225f, -0.18f), new Vector3(0.07f, 0.01f, 0.01f), dark);
            EyeGlow(head, new Vector3(-0.075f, 0.22f, -0.22f), 0.22f, new Color(0.5f, 1f, 0.95f, 0.45f));
            EyeGlow(head, new Vector3(0.075f, 0.22f, -0.22f), 0.22f, new Color(0.5f, 1f, 0.95f, 0.45f));

            foreach (var h in new[] { handL, handR })
            {
                P(PrimitiveType.Sphere, h, "Palm", new Vector3(0f, 0.02f, 0f), new Vector3(0.15f, 0.07f, 0.22f), skin);
                for (int i = 0; i < 3; i++)
                    P(PrimitiveType.Capsule, h, "Finger", new Vector3(-0.04f + i * 0.04f, 0.01f, -0.13f), new Vector3(0.025f, 0.05f, 0.025f), skin, new Vector3(90f, 0f, 0f));
            }
            // 오른손 카드 부채 (뒷면이 플레이어 쪽)
            var back = TableArt.Lit(new Color(0.45f, 0.05f, 0.07f), 0f, 0.5f);
            for (int i = 0; i < 5; i++)
            {
                var pivot = Pivot(handR, "CardPivot", new Vector3(0f, 0.05f, 0.02f));
                pivot.localEulerAngles = new Vector3(-28f, 0f, -36f + i * 18f);
                P(PrimitiveType.Cube, pivot, "Card", new Vector3(0f, 0.1f, 0.004f * i), new Vector3(0.12f, 0.17f, 0.004f), back);
            }

            BackGlow(new Vector3(0f, 1.15f, 0.9f), 3.0f, new Color(0.15f, 0.75f, 0.75f, 0.14f));
            IntentAnchor.SetParent(head, false);
            IntentAnchor.localPosition = new Vector3(0f, 0.6f, 0f);
        }

        // ── 3층: 심연의 딜러 — 거구, 높은 깃, 도자기 가면, 붉은 눈, 실크햇, 갈고리 손톱 ──
        void BuildAbyss()
        {
            eyeColor = new Color(1f, 0.12f, 0.1f);
            SetKey(new Color(0.95f, 0.5f, 0.5f), 1.9f);
            var coat = TableArt.Lit(new Color(0.045f, 0.03f, 0.04f), 0f, 0.55f);
            var lining = TableArt.Lit(new Color(0.42f, 0.03f, 0.06f), 0f, 0.6f);
            var porcelain = TableArt.Lit(new Color(0.86f, 0.84f, 0.8f), 0f, 0.85f);
            var black = TableArt.Lit(new Color(0.025f, 0.02f, 0.025f), 0f, 0.5f);
            var metal = TableArt.Lit(new Color(0.25f, 0.22f, 0.24f), 0.85f, 0.7f);

            P(PrimitiveType.Capsule, body, "Torso", new Vector3(0f, 0.55f, 0f), new Vector3(1.25f, 0.72f, 0.72f), coat);
            P(PrimitiveType.Cube, body, "Vest", new Vector3(0f, 0.62f, -0.35f), new Vector3(0.32f, 0.62f, 0.02f), lining);
            for (int s = -1; s <= 1; s += 2)
            {
                P(PrimitiveType.Cube, body, "Collar", new Vector3(s * 0.26f, 1.16f, 0.1f), new Vector3(0.36f, 0.52f, 0.06f), coat, new Vector3(-12f, 0f, -s * 22f));
                P(PrimitiveType.Cube, body, "CollarLining", new Vector3(s * 0.24f, 1.13f, 0.065f), new Vector3(0.3f, 0.44f, 0.02f), lining, new Vector3(-12f, 0f, -s * 22f));
                P(PrimitiveType.Sphere, body, "Pad", new Vector3(s * 0.56f, 0.93f, 0f), new Vector3(0.52f, 0.3f, 0.52f), coat);
                for (int k = 0; k < 2; k++)
                    P(PrimitiveType.Cube, body, "Spike", new Vector3(s * (0.62f + k * 0.14f), 1.06f - k * 0.04f, 0.02f), new Vector3(0.07f, 0.3f - k * 0.08f, 0.07f), metal, new Vector3(0f, 45f, -s * (30f + k * 15f)));
            }
            P(PrimitiveType.Cylinder, body, "Neck", new Vector3(0f, 1.05f, 0f), new Vector3(0.2f, 0.1f, 0.2f), black);
            Arms(coat, 0.11f, new Vector3(0.62f, 0.92f, 0f));

            head = Pivot(body, "Head", new Vector3(0f, 1.1f, 0f));
            P(PrimitiveType.Sphere, head, "Hood", new Vector3(0f, 0.24f, 0.06f), new Vector3(0.42f, 0.5f, 0.36f), black);
            P(PrimitiveType.Sphere, head, "Mask", new Vector3(0f, 0.24f, -0.04f), new Vector3(0.36f, 0.48f, 0.3f), porcelain);
            Eye(head, new Vector3(-0.08f, 0.29f, -0.175f), new Vector3(0.1f, 0.03f, 0.02f), new Vector3(0f, 0f, -16f));
            Eye(head, new Vector3(0.08f, 0.29f, -0.175f), new Vector3(0.1f, 0.03f, 0.02f), new Vector3(0f, 0f, 16f));
            P(PrimitiveType.Cube, head, "Grin", new Vector3(0f, 0.11f, -0.17f), new Vector3(0.16f, 0.014f, 0.01f), black);
            P(PrimitiveType.Cube, head, "GrinL", new Vector3(-0.09f, 0.125f, -0.165f), new Vector3(0.05f, 0.012f, 0.01f), black, new Vector3(0f, 0f, -35f));
            P(PrimitiveType.Cube, head, "GrinR", new Vector3(0.09f, 0.125f, -0.165f), new Vector3(0.05f, 0.012f, 0.01f), black, new Vector3(0f, 0f, 35f));
            P(PrimitiveType.Cylinder, head, "HatBrim", new Vector3(0f, 0.45f, 0f), new Vector3(0.64f, 0.012f, 0.64f), black);
            P(PrimitiveType.Cylinder, head, "HatBand", new Vector3(0f, 0.5f, 0f), new Vector3(0.41f, 0.04f, 0.41f), TableArt.Lit(new Color(0.55f, 0.05f, 0.07f), 0f, 0.6f));
            P(PrimitiveType.Cylinder, head, "Hat", new Vector3(0f, 0.64f, 0f), new Vector3(0.39f, 0.2f, 0.39f), black);
            EyeGlow(head, new Vector3(-0.08f, 0.29f, -0.23f), 0.42f, new Color(1f, 0.1f, 0.08f, 0.75f));
            EyeGlow(head, new Vector3(0.08f, 0.29f, -0.23f), 0.42f, new Color(1f, 0.1f, 0.08f, 0.75f));

            var claw = TableArt.Lit(new Color(0.7f, 0.64f, 0.56f), 0f, 0.7f);
            foreach (var h in new[] { handL, handR })
            {
                P(PrimitiveType.Cube, h, "Palm", new Vector3(0f, 0.03f, 0f), new Vector3(0.2f, 0.05f, 0.18f), TableArt.Lit(new Color(0.12f, 0.1f, 0.12f), 0f, 0.4f));
                for (int i = 0; i < 4; i++)
                {
                    float x = -0.075f + i * 0.05f;
                    P(PrimitiveType.Capsule, h, "Claw", new Vector3(x, 0.02f, -0.19f), new Vector3(0.028f, 0.1f, 0.028f), claw, new Vector3(80f, (i - 1.5f) * 8f, 0f));
                }
            }

            BackGlow(new Vector3(0f, 1.2f, 1.0f), 4.2f, new Color(0.8f, 0.04f, 0.08f, 0.3f));
            Embers();
            IntentAnchor.SetParent(head, false);
            IntentAnchor.localPosition = new Vector3(0f, 0.86f, 0f);
        }

        void Embers()
        {
            var go = new GameObject("Embers");
            go.transform.SetParent(rig, false);
            go.transform.localPosition = new Vector3(0f, 0.2f, 0.6f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.2f, 0.1f, 0.8f), new Color(1f, 0.55f, 0.2f, 0.6f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var emission = ps.emission;
            emission.rateOverTime = 9f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.4f, 0.2f, 0.6f);
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = TableArt.Unlit(Color.white, TableArt.GlowTexture);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        // ───────────── 포즈 합성 ─────────────

        void Update()
        {
            float dt = Time.deltaTime;
            Flash = Mathf.MoveTowards(Flash, 0f, dt * 5f);
            ShieldFlash = Mathf.MoveTowards(ShieldFlash, 0f, dt * 3f);
            EyeBoost = Mathf.MoveTowards(EyeBoost, 0f, dt * 2.5f);
        }

        void LateUpdate()
        {
            if (rig == null || head == null) return;
            float t = Time.time + seed;
            float breath = Mathf.Sin(t * 2f * Mathf.PI * 0.32f);
            float leanIdle = 0f, yaw = 0f, roll = 0f, headYaw = 0f, headRoll = 0f, headPitch = 0f, rise = 0f;
            Vector3 idleL = Vector3.zero, idleR = Vector3.zero;
            float eyePulse = 1f;

            switch (Type)
            {
                case Kind.Drunk:
                    roll = Mathf.Sin(t * 0.9f) * 4f;
                    yaw = Mathf.Sin(t * 0.45f) * 5f;
                    headRoll = Mathf.Sin(t * 0.9f - 0.6f) * 7f;
                    headPitch = 6f + Mathf.Sin(t * 0.37f) * 4f;
                    leanIdle = breath * 1.6f + 3f;
                    rise = breath * 0.012f;
                    idleL = new Vector3(0f, Mathf.Max(0f, Mathf.Sin(t * 0.7f)) * 0.03f, 0f);
                    eyePulse = 0.75f + Mathf.PerlinNoise(t * 1.5f, 0f) * 0.35f;
                    break;
                case Kind.Counter:
                    headYaw = Mathf.Sin(t * 0.7f) * 9f + Mathf.Sin(t * 2.3f) * 1.5f;
                    headPitch = 4f;
                    leanIdle = breath * 0.8f + 2f;
                    rise = breath * 0.006f;
                    float tapping = Mathf.Clamp01((Mathf.Sin(t * 0.8f) - 0.2f) * 3f);
                    idleL = new Vector3(0f, Mathf.Abs(Mathf.Sin(t * 9f)) * 0.035f * tapping, 0f);
                    idleR = new Vector3(0f, 0.12f + Mathf.Sin(t * 0.5f) * 0.02f, 0.05f);
                    eyePulse = 0.85f + Mathf.Sin(t * 3f) * 0.08f;
                    break;
                case Kind.Abyss:
                    headRoll = Mathf.Sin(t * 0.35f) * 6f;
                    headYaw = Mathf.Sin(t * 0.21f) * 5f;
                    leanIdle = breath * 2.2f + 4f;
                    rise = breath * 0.025f + Mathf.Sin(t * 0.5f) * 0.01f;
                    idleL = new Vector3(0f, 0f, Mathf.Sin(t * 0.6f) * 0.03f);
                    idleR = new Vector3(0f, 0f, Mathf.Sin(t * 0.6f + 1.5f) * 0.03f);
                    eyePulse = 0.75f + 0.25f * Mathf.Sin(t * 1.6f);
                    break;
            }

            rig.localPosition = new Vector3(0f, -Sink + rise, Approach);
            body.localRotation = Quaternion.Euler(Lean + leanIdle, yaw, roll);
            head.localRotation = Quaternion.Euler(Nod + headPitch, headYaw, headRoll);
            handL.localPosition = handLRest + HandLOffset + idleL;
            handR.localPosition = handRRest + HandROffset + idleR;
            if (shoulderL != null)
            {
                PlaceArm(shoulderL.position, handL.position, -1f, upperL, foreL);
                PlaceArm(shoulderR.position, handR.position, 1f, upperR, foreR);
            }

            float presence = Mathf.Clamp01(Presence);
            keyLight.intensity = keyIntensity * presence + Flash * 3.5f;
            keyLight.color = Color.Lerp(keyColor, Color.white, Flash);
            keyLight.enabled = keyLight.intensity > 0.01f;

            float eye = presence * eyePulse + EyeBoost;
            foreach (var m in eyeMats) m.color = new Color(eyeColor.r * eye, eyeColor.g * eye, eyeColor.b * eye, 1f);
            for (int i = 0; i < glowMats.Count; i++)
            {
                var c = glowColors[i];
                glowMats[i].color = new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(presence * eyePulse + EyeBoost * 0.6f));
            }

            float pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 4f);
            barrierMat.color = new Color(1f, 1f, 1f, Mathf.Clamp01(BlockLevel * 0.42f * pulse + ShieldFlash * 0.8f));

            float b = Mathf.Clamp01(Burn);
            float flicker = 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 12f, 3f);
            flame.localScale = Vector3.one * (b * 0.55f * flicker);
            burnLight.enabled = b > 0.01f;
            burnLight.intensity = b * 2.8f * flicker;
        }

        void PlaceArm(Vector3 shoulder, Vector3 hand, float side, Transform upper, Transform fore)
        {
            hand += Vector3.up * 0.04f;
            var elbow = Vector3.Lerp(shoulder, hand, 0.5f) + new Vector3(side * 0.16f, 0.1f, 0.14f);
            TableArt.Stretch(upper, shoulder, elbow, armThickness);
            TableArt.Stretch(fore, elbow, hand, armThickness * 0.9f);
        }

        // ───────────── 연출 (Sequencer용 IEnumerator) ─────────────

        /// <summary>등장: 어둠 속에서 다가오며 빛이 켜지고 눈이 번쩍.</summary>
        public IEnumerator Enter()
        {
            Approach = 1.8f;
            Presence = 0f;
            Sink = 0.1f;
            yield return Tween.Run(0.85f, k =>
            {
                Approach = Mathf.Lerp(1.8f, 0f, k);
                Sink = Mathf.Lerp(0.1f, 0f, k);
                Presence = Mathf.Clamp01(k * 1.3f - 0.15f);
            }, Ease.OutCubic);
            EyeBoost = 1.2f;
        }

        /// <summary>공격: 몸을 젖혔다가 앞으로 숙이며 오른손으로 테이블을 내려친다. 충격 시점에 onImpact.</summary>
        public IEnumerator Attack(Action onImpact)
        {
            bool hit = false;
            Play(AttackMotion(() => { hit = true; onImpact?.Invoke(); }));
            float timeout = 0.6f;
            while (!hit && timeout > 0f) { timeout -= Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(0.04f);
        }

        IEnumerator AttackMotion(Action onImpact)
        {
            yield return To(0.17f, Ease.OutQuad, lean: -9f, nod: -12f, r: new Vector3(-0.1f, 0.55f, 0.2f), l: new Vector3(0f, 0f, 0.05f));
            yield return To(0.09f, Ease.InQuad, lean: 16f, nod: 10f, r: new Vector3(-0.35f, 0f, -0.4f));
            Flash = 0.25f;
            EyeBoost = 0.8f;
            onImpact?.Invoke();
            yield return new WaitForSeconds(0.12f);
            yield return To(0.35f, Ease.InOutQuad, lean: 0f, nod: 0f, r: Vector3.zero, l: Vector3.zero);
        }

        /// <summary>비공격 행동 제스처: 방어(손을 모아 막음) / 판돈(몸을 앞으로 기울이며 노려봄).</summary>
        public IEnumerator Gesture(bool block, bool stake)
        {
            Play(GestureMotion(block, stake));
            yield return new WaitForSeconds(0.2f);
        }

        IEnumerator GestureMotion(bool block, bool stake)
        {
            if (block)
                yield return To(0.2f, Ease.OutBack, lean: -5f, nod: -4f, l: new Vector3(0.9f, 0.35f, -0.1f), r: new Vector3(-0.9f, 0.3f, -0.15f));
            else
                yield return To(0.2f, Ease.OutQuad, lean: 10f, nod: 10f);
            EyeBoost = 0.6f;
            yield return new WaitForSeconds(0.25f);
            yield return To(0.35f, Ease.InOutQuad, lean: 0f, nod: 0f, l: Vector3.zero, r: Vector3.zero);
        }

        /// <summary>피격: 번쩍 + 뒤로 젖힘. 방어 흡수가 있으면 방어막이 번쩍. (백그라운드 진행)</summary>
        public void Flinch(int amount, int absorbed)
        {
            if (absorbed > 0) ShieldFlash = 1f;
            if (amount <= 0) { Play(To(0.12f, Ease.OutQuad, lean: -3f, nod: -3f), To(0.25f, Ease.InOutQuad, lean: 0f, nod: 0f)); return; }
            Flash = 1f;
            float k = Mathf.Clamp01(amount / 15f);
            Play(To(0.07f, Ease.OutQuad, lean: -8f - 10f * k, nod: -12f - 10f * k, l: new Vector3(0f, 0.05f, 0.1f), r: new Vector3(0f, 0.05f, 0.1f)),
                Shake(0.12f, 2.5f + 3f * k),
                To(0.3f, Ease.InOutQuad, lean: 0f, nod: 0f, l: Vector3.zero, r: Vector3.zero));
        }

        /// <summary>깜짝 놀람/움찔 (잭팟, 무력화).</summary>
        public void Startle()
        {
            EyeBoost = 0.8f;
            Play(To(0.1f, Ease.OutQuad, lean: -7f, nod: -10f, l: new Vector3(0f, 0.12f, 0.12f), r: new Vector3(0f, 0.12f, 0.12f)),
                To(0.35f, Ease.InOutQuad, lean: 0f, nod: 0f, l: Vector3.zero, r: Vector3.zero));
        }

        /// <summary>비웃음: 어깨를 들썩인다.</summary>
        public void Chuckle() => Play(LaughMotion(0.5f));

        public IEnumerator Laugh(float duration)
        {
            EyeBoost = 1.2f;
            Play(LaughMotion(duration));
            yield return new WaitForSeconds(duration);
        }

        IEnumerator LaughMotion(float duration)
        {
            EyeBoost = 0.9f;
            float t = 0f;
            float lean0 = Lean, nod0 = Nod;
            while (t < duration)
            {
                float env = Mathf.Sin(t / duration * Mathf.PI);
                Lean = Mathf.Lerp(lean0, -6f, env) + Mathf.Sin(t * 38f) * 1.6f * env;
                Nod = Mathf.Lerp(nod0, -14f, env) + Mathf.Sin(t * 38f + 1f) * 3f * env;
                t += Time.deltaTime;
                yield return null;
            }
            yield return To(0.2f, Ease.OutQuad, lean: 0f, nod: 0f);
        }

        public void SetBlockLevel(float target)
        {
            if (!isActiveAndEnabled) { BlockLevel = target; return; }
            StartCoroutine(Tween.Run(0.25f, k => BlockLevel = Mathf.Lerp(BlockLevel, target, k)));
        }

        /// <summary>방어막 펼침: 손을 펴며 방어막이 솟아오름.</summary>
        public IEnumerator RaiseBlock()
        {
            ShieldFlash = 0.6f;
            float from = BlockLevel;
            yield return Tween.Run(0.18f, k => BlockLevel = Mathf.Lerp(from, 1f, k), Ease.OutQuad);
        }

        /// <summary>손패 소각: 왼손을 들어 불꽃을 피운다.</summary>
        public IEnumerator BurnCard()
        {
            Play(BurnMotion());
            yield return new WaitForSeconds(0.16f);
        }

        IEnumerator BurnMotion()
        {
            float from = Burn;
            Vector3 l0 = HandLOffset;
            var lift = new Vector3(0.35f, 0.4f, -0.15f);
            yield return Tween.Run(0.12f, k => { Burn = Mathf.Lerp(from, 1f, k); HandLOffset = Vector3.Lerp(l0, lift, k); }, Ease.OutBack);
            yield return new WaitForSeconds(0.22f);
            yield return Tween.Run(0.25f, k => { Burn = 1f - k; HandLOffset = Vector3.Lerp(lift, Vector3.zero, k); }, Ease.InOutQuad);
        }

        /// <summary>오른손을 월드 좌표로 이동 (칩 밀기용). duration 동안 트윈.</summary>
        public IEnumerator ReachRight(Vector3 world, float duration, Func<float, float> ease = null)
        {
            Vector3 from = HandROffset;
            Vector3 to = rig.InverseTransformPoint(world) - handRRest;
            yield return Tween.Run(duration, k => HandROffset = Vector3.LerpUnclamped(from, to, k), ease ?? Ease.InOutQuad);
        }

        public void SetHandRWorld(Vector3 world) => HandROffset = rig.InverseTransformPoint(world) - handRRest;

        public void Relax() => Play(To(0.35f, Ease.InOutQuad, lean: 0f, nod: 0f, l: Vector3.zero, r: Vector3.zero));

        public void LeanTo(float lean, float nod) => Play(To(0.15f, Ease.OutQuad, lean: lean, nod: nod));

        /// <summary>쓰러짐: 앞으로 고꾸라지며 빛이 꺼지고 어둠 속으로 가라앉는다.</summary>
        public IEnumerator Collapse()
        {
            if (motion != null) StopCoroutine(motion);
            Flash = 1f;
            EyeBoost = 1.5f;
            float lean0 = Lean, nod0 = Nod, block0 = BlockLevel;
            Vector3 l0 = HandLOffset, r0 = HandROffset;
            yield return Tween.Run(0.18f, k => { Lean = Mathf.Lerp(lean0, -14f, k); Nod = Mathf.Lerp(nod0, -25f, k); BlockLevel = Mathf.Lerp(block0, 0f, k); }, Ease.OutQuad);
            yield return Tween.Run(0.6f, k =>
            {
                Lean = Mathf.Lerp(-14f, 32f, k);
                Nod = Mathf.Lerp(-25f, 35f, k);
                Sink = Mathf.Lerp(0f, 1.1f, k * k);
                Presence = 1f - k;
                HandLOffset = Vector3.Lerp(l0, new Vector3(0.3f, 0f, 0.6f), k);
                HandROffset = Vector3.Lerp(r0, new Vector3(-0.3f, 0f, 0.6f), k);
            }, Ease.InQuad);
            gameObject.SetActive(false);
        }

        // ───────────── 내부 ─────────────

        void Play(params IEnumerator[] steps)
        {
            if (motion != null) StopCoroutine(motion);
            if (!isActiveAndEnabled) return;
            motion = StartCoroutine(Chain(steps));
        }

        static IEnumerator Chain(IEnumerator[] steps)
        {
            foreach (var s in steps) yield return s;
        }

        IEnumerator To(float duration, Func<float, float> ease, float? lean = null, float? nod = null, Vector3? l = null, Vector3? r = null)
        {
            float lean0 = Lean, nod0 = Nod;
            Vector3 l0 = HandLOffset, r0 = HandROffset;
            yield return Tween.Run(duration, k =>
            {
                if (lean.HasValue) Lean = Mathf.LerpUnclamped(lean0, lean.Value, k);
                if (nod.HasValue) Nod = Mathf.LerpUnclamped(nod0, nod.Value, k);
                if (l.HasValue) HandLOffset = Vector3.LerpUnclamped(l0, l.Value, k);
                if (r.HasValue) HandROffset = Vector3.LerpUnclamped(r0, r.Value, k);
            }, ease);
        }

        IEnumerator Shake(float duration, float degrees)
        {
            float t = 0f, baseLean = Lean;
            while (t < duration)
            {
                Lean = baseLean + Mathf.Sin(t * 70f) * degrees * (1f - t / duration);
                t += Time.deltaTime;
                yield return null;
            }
            Lean = baseLean;
        }

        static Transform Pivot(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static GameObject P(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat,
            Vector3 euler = default, bool shadows = true) => TableArt.Prim(type, parent, name, pos, scale, mat, euler, shadows);
    }
}
