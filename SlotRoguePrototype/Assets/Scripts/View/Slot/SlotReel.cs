using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// 릴 하나: x축으로 도는 원통에 심볼 면 12개. 보이는 3행 = 각도 +30°(행 0, 위) / 0°(행 1) / -30°(행 2).
    ///
    /// 스핀은 시작 시점에 정지 각도까지 미리 계산한다(가속 → 등속 → OutBack 감속, 시작 전 살짝 감아올림).
    /// 정지했을 때 보이는 칸에 올 면은 화면 밖(뒤쪽)에 있을 때 목표 심볼로 바꿔 둔다 → 멈춘 결과 = 스냅샷.
    /// MonoBehaviour가 아니라 SlotMachineView.Update에서 Tick한다.
    /// </summary>
    sealed class SlotReel
    {
        public const int FaceCount = 12;
        public const float Pitch = 360f / FaceCount;
        public const float Radius = 0.52f;
        public const float FaceSize = 0.25f;
        public const float BandHalfWidth = 0.19f;
        public static readonly float[] RowAngles = { Pitch, 0f, -Pitch };

        const float VisibleAngle = 62f;   // 이보다 바깥 면은 끈다 (프레임 뒤)
        const float FadeStart = 47f;
        const float NominalSpeed = 1150f; // 도/초
        const float WindUp = 0.07f, WindAngle = 5f, Accel = 0.1f, Decel = 0.27f;
        const float OutBackSlope = 4.70158f; // Ease.OutBack'(0)

        readonly Transform spinner;
        readonly Renderer band;
        readonly Renderer[] faces = new Renderer[FaceCount];
        readonly SymbolType[] faceSymbols = new SymbolType[FaceCount];
        readonly bool[] refilled = new bool[FaceCount];
        readonly Renderer[] frames = new Renderer[3];
        readonly Renderer[] glows = new Renderer[3];
        readonly SymbolType[] target = new SymbolType[3];
        readonly System.Random random;

        IReadOnlyList<SymbolType> pool;
        float angle;
        bool spinning;
        float time, duration, startAngle, finalAngle, speed;
        float blur, flash, dimNow = 1f;

        /// <summary>목표 밝기 (스핀 전 0.45, 결과 표시 1). 부드럽게 따라간다.</summary>
        public float Dim = 1f;
        /// <summary>행별 밝기 배수 (정산 시 비당첨 칸을 어둡게).</summary>
        public readonly float[] RowDim = { 1f, 1f, 1f };
        /// <summary>행별 심볼 확대량 (당첨 펄스).</summary>
        public readonly float[] RowPop = new float[3];

        public bool IsSpinning => spinning;
        public Transform Root { get; }

        public SlotReel(Transform parent, string name, Vector3 axisLocalPos, int seed)
        {
            random = new System.Random(seed);
            Root = new GameObject(name).transform;
            Root.SetParent(parent, false);
            Root.localPosition = axisLocalPos;

            var bandGo = new GameObject("Band", typeof(MeshFilter), typeof(MeshRenderer));
            bandGo.transform.SetParent(Root, false);
            bandGo.GetComponent<MeshFilter>().sharedMesh = SharedBandMesh;
            band = bandGo.GetComponent<MeshRenderer>();
            band.sharedMaterial = SlotArt.Band;
            band.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            spinner = new GameObject("Spinner").transform;
            spinner.SetParent(Root, false);
            float r = Radius + 0.004f;
            for (int i = 0; i < FaceCount; i++)
            {
                float a = i * Pitch;
                var pos = new Vector3(0f, Mathf.Sin(a * Mathf.Deg2Rad) * r, -Mathf.Cos(a * Mathf.Deg2Rad) * r);
                faces[i] = SlotArt.Quad(spinner, $"Face_{i}", pos, new Vector2(FaceSize, FaceSize), SlotArt.Symbol(SymbolType.Revolver), new Vector3(a, 0f, 0f));
            }

            float fr = Radius + 0.03f;
            for (int row = 0; row < 3; row++)
            {
                float a = RowAngles[row];
                var pos = new Vector3(0f, Mathf.Sin(a * Mathf.Deg2Rad) * fr, -Mathf.Cos(a * Mathf.Deg2Rad) * fr);
                glows[row] = SlotArt.Quad(Root, $"CellGlow_{row}", pos, new Vector2(0.46f, 0.4f), SlotArt.CellGlow, new Vector3(a, 0f, 0f));
                frames[row] = SlotArt.Quad(Root, $"CellFrame_{row}", pos, new Vector2(0.34f, 0.3f), SlotArt.CellFrame, new Vector3(a, 0f, 0f));
                glows[row].enabled = frames[row].enabled = false;
            }
        }

        static Mesh bandMesh;
        static Mesh SharedBandMesh => bandMesh != null
            ? bandMesh
            : bandMesh = SlotArt.BandMesh(BandHalfWidth, Radius, VisibleAngle + 4f, 28, new Color(0.9f, 0.85f, 0.76f));

        // ───────────── 제어 ─────────────

        /// <summary>즉시 해당 심볼(위→아래)을 보이게 한다. 나머지 면은 풀에서 무작위.</summary>
        public void SetImmediate(IReadOnlyList<SymbolType> fillerPool, SymbolType top, SymbolType middle, SymbolType bottom)
        {
            pool = fillerPool;
            spinning = false;
            angle = Mathf.Repeat(Mathf.Round(angle / Pitch) * Pitch, 360f);
            for (int i = 0; i < FaceCount; i++) Assign(i, RandomFiller());
            Assign(FaceAt(RowAngles[0], angle), top);
            Assign(FaceAt(RowAngles[1], angle), middle);
            Assign(FaceAt(RowAngles[2], angle), bottom);
            blur = 0f;
            Apply();
        }

        /// <summary>stopTime 초 뒤 column(위→아래)이 보이도록 멈추는 스핀을 시작한다.</summary>
        public void StartSpin(IReadOnlyList<SymbolType> fillerPool, SymbolType top, SymbolType middle, SymbolType bottom, float stopTime)
        {
            pool = fillerPool;
            target[0] = top;
            target[1] = middle;
            target[2] = bottom;
            for (int i = 0; i < FaceCount; i++) refilled[i] = false;

            duration = Mathf.Max(stopTime, WindUp + Accel + Decel + 0.05f);
            startAngle = angle;
            float s = MotionScale(duration);
            finalAngle = Mathf.Round((startAngle - NominalSpeed * s) / Pitch) * Pitch;
            speed = (startAngle - finalAngle) / s;
            time = 0f;
            spinning = true;
        }

        /// <summary>등속 기준 속도 1일 때 이동량(도) — Displacement의 끝값.</summary>
        static float MotionScale(float total)
        {
            float t = total - WindUp;
            return t - Accel * 0.5f - Decel + Decel / OutBackSlope;
        }

        /// <summary>시작부터의 아래 방향 이동량(도). 음수 = 위로 감아올림.</summary>
        float Displacement(float t)
        {
            if (t < WindUp) return -WindAngle * Mathf.Sin(Mathf.PI * t / WindUp);
            float u = t - WindUp, total = duration - WindUp;
            if (u < Accel) return speed * u * u / (2f * Accel);
            float cruiseEnd = total - Decel;
            float d0 = speed * Accel * 0.5f;
            if (u < cruiseEnd) return d0 + speed * (u - Accel);
            float d1 = d0 + speed * (cruiseEnd - Accel);
            float k = Mathf.Clamp01((u - cruiseEnd) / Decel);
            return d1 + speed * Decel / OutBackSlope * Ease.OutBack(k);
        }

        public void SetHighlight(int row, Color color, float level, float scale = 1f)
        {
            bool on = level > 0.01f;
            frames[row].enabled = glows[row].enabled = on;
            if (!on) return;
            SlotArt.Tint(frames[row], new Color(color.r, color.g, color.b, Mathf.Clamp01(level)));
            SlotArt.Tint(glows[row], new Color(color.r, color.g, color.b, Mathf.Clamp01(level) * 0.32f));
            frames[row].transform.localScale = new Vector3(0.34f * scale, 0.3f * scale, 1f);
        }

        /// <summary>매 프레임 호출. 이번 프레임에 정지했으면 true.</summary>
        public bool Tick(float dt)
        {
            bool stopped = false;
            float prev = angle;
            if (spinning)
            {
                time += dt;
                if (time >= duration)
                {
                    angle = finalAngle;
                    spinning = false;
                    stopped = true;
                    flash = 1f;
                }
                else angle = startAngle - Displacement(time);
            }
            float velocity = dt > 0f ? Mathf.Abs(angle - prev) / dt : 0f;
            blur = spinning ? Mathf.Clamp01((velocity - 200f) / 650f) : 0f;
            if (stopped) angle = Mathf.Repeat(angle, 360f);
            flash = Mathf.MoveTowards(flash, 0f, dt * 4f);
            dimNow = Mathf.MoveTowards(dimNow, Dim, dt * 3f);
            Apply();
            return stopped;
        }

        void Apply()
        {
            spinner.localRotation = Quaternion.Euler(angle, 0f, 0f);
            float light = dimNow * (1f + 0.3f * flash);
            SlotArt.Tint(band, new Color(light, light, light, 1f));

            for (int i = 0; i < FaceCount; i++)
            {
                float a = Mathf.DeltaAngle(0f, i * Pitch + angle);
                float abs = Mathf.Abs(a);
                var face = faces[i];
                if (abs > VisibleAngle)
                {
                    face.enabled = false;
                    if (spinning)
                    {
                        int row = FinalRow(i);
                        if (row >= 0) Assign(i, target[row]);
                        else if (!refilled[i]) { Assign(i, RandomFiller()); refilled[i] = true; }
                    }
                    continue;
                }
                refilled[i] = false;
                face.enabled = true;

                int visibleRow = spinning ? -1 : RowOf(a);
                float rowDim = visibleRow >= 0 ? RowDim[visibleRow] : 1f;
                float pop = visibleRow >= 0 ? RowPop[visibleRow] : 0f;
                float fade = 1f - Mathf.Clamp01((abs - FadeStart) / (VisibleAngle - FadeStart));
                float shade = SlotArt.Shade(a) * light * rowDim;
                float alpha = fade * Mathf.Lerp(1f, 0.42f, blur);
                SlotArt.Tint(face, new Color(shade, shade, shade, alpha));
                face.transform.localScale = new Vector3(FaceSize * (1f + pop), FaceSize * (1f + pop + 0.9f * blur), 1f);
            }
        }

        static int RowOf(float wrappedAngle)
        {
            for (int r = 0; r < 3; r++)
                if (Mathf.Abs(wrappedAngle - RowAngles[r]) < 1f) return r;
            return -1;
        }

        int FinalRow(int face) => RowOf(Mathf.DeltaAngle(0f, face * Pitch + finalAngle));

        static int FaceAt(float rowAngle, float spinAngle)
        {
            int i = Mathf.RoundToInt((rowAngle - spinAngle) / Pitch) % FaceCount;
            return i < 0 ? i + FaceCount : i;
        }

        void Assign(int face, SymbolType s)
        {
            if (faceSymbols[face] == s && faces[face].sharedMaterial == SlotArt.Symbol(s) && faces[face].GetComponent<MeshFilter>().sharedMesh == SlotArt.SymbolMesh(s)) return;
            faceSymbols[face] = s;
            faces[face].sharedMaterial = SlotArt.Symbol(s);
            faces[face].GetComponent<MeshFilter>().sharedMesh = SlotArt.SymbolMesh(s);
        }

        SymbolType RandomFiller()
        {
            if (pool != null && pool.Count > 0) return pool[random.Next(pool.Count)];
            return (SymbolType)random.Next(System.Enum.GetValues(typeof(SymbolType)).Length);
        }
    }
}
