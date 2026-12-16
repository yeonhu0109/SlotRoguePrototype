using System;
using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 릴 하나 (SlotMachine 프리팹의 Reel0~2): x축으로 도는 원통(Spinner)에 심볼 면 12개(SpriteRenderer).
    /// 보이는 3행 = 각도 +30°(행 0, 위) / 0°(행 1) / -30°(행 2).
    ///
    /// 스핀은 시작 시점에 정지 각도까지 미리 계산한다(가속 → 등속 → OutBack 감속, 시작 전 살짝 감아올림).
    /// 정지했을 때 보이는 칸에 올 면은 화면 밖(뒤쪽)에 있을 때 목표 심볼로 바꿔 둔다 → 멈춘 결과 = 스냅샷.
    /// <see cref="SlotModule"/>이 매 프레임 <see cref="Tick"/>한다.
    /// </summary>
    public sealed class SlotReel : MonoBehaviour
    {
        public const int FaceCount = 12;
        public const float Pitch = 360f / FaceCount;
        public const float Radius = 0.52f;
        public const float FaceSize = 0.25f;
        public static readonly float[] RowAngles = { Pitch, 0f, -Pitch };
        public static readonly Vector2 FrameSize = new Vector2(0.34f, 0.3f);

        const float VisibleAngle = 62f;   // 이보다 바깥 면은 끈다 (프레임 뒤)
        const float FadeStart = 47f;
        const float NominalSpeed = 1150f; // 도/초
        const float WindUp = 0.07f, WindAngle = 5f, Accel = 0.1f, Decel = 0.27f;
        const float OutBackSlope = 4.70158f; // Ease.OutBack'(0)

        [SerializeField] Transform spinner;
        [SerializeField] Renderer band;
        [Tooltip("면 12개 (각도 i×30°)")]
        [SerializeField] SpriteRenderer[] faces = new SpriteRenderer[FaceCount];
        [Tooltip("행별 당첨 테두리 (0 위, 1 가운데, 2 아래)")]
        [SerializeField] Renderer[] frames = new Renderer[3];
        [Tooltip("행별 당첨 글로우")]
        [SerializeField] Renderer[] glows = new Renderer[3];
        [SerializeField] int seed = 7919;

        readonly SymbolType[] faceSymbols = new SymbolType[FaceCount];
        readonly bool[] faceAssigned = new bool[FaceCount];
        readonly float[] faceBaseScale = new float[FaceCount];
        readonly bool[] refilled = new bool[FaceCount];
        readonly SymbolType[] target = new SymbolType[3];
        System.Random random;
        Func<SymbolType, Sprite> icons;

        IReadOnlyList<SymbolType> pool;
        float angle;
        bool spinning;
        float time, duration, startAngle, finalAngle, speed;
        float blur, flash, dimNow = 1f;

        /// <summary>목표 밝기 (스핀 전 0.42, 결과 표시 1). 부드럽게 따라간다.</summary>
        [NonSerialized] public float Dim = 1f;
        /// <summary>행별 밝기 배수 (정산 시 비당첨 칸을 어둡게).</summary>
        public readonly float[] RowDim = { 1f, 1f, 1f };
        /// <summary>행별 심볼 확대량 (당첨 펄스).</summary>
        public readonly float[] RowPop = new float[3];

        public bool IsSpinning => spinning;

        /// <summary>아이콘 조회 함수 연결 (VisualCatalog.SymbolIcon).</summary>
        public void Init(Func<SymbolType, Sprite> iconLookup)
        {
            icons = iconLookup;
            random ??= new System.Random(seed);
            for (int i = 0; i < FaceCount; i++) faceAssigned[i] = false;
        }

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
            SlotTint.Set(frames[row], new Color(color.r, color.g, color.b, Mathf.Clamp01(level)));
            SlotTint.Set(glows[row], new Color(color.r, color.g, color.b, Mathf.Clamp01(level) * 0.32f));
            frames[row].transform.localScale = new Vector3(FrameSize.x * scale, FrameSize.y * scale, 1f);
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
            SlotTint.Set(band, new Color(light, light, light, 1f));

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
                float shade = Shade(a) * light * rowDim;
                float alpha = fade * Mathf.Lerp(1f, 0.42f, blur);
                face.color = new Color(shade, shade, shade, alpha);
                float s = faceBaseScale[i];
                face.transform.localScale = new Vector3(s * (1f + pop), s * (1f + pop + 0.9f * blur), 1f);
            }
        }

        /// <summary>원통 각도(도)에 따른 밝기: 정면 1, 가장자리로 갈수록 어둡게. (릴 띠 메쉬도 같은 식으로 구움)</summary>
        public static float Shade(float angleDeg)
        {
            float c = Mathf.Max(0f, Mathf.Cos(angleDeg * Mathf.Deg2Rad));
            return 0.18f + 0.82f * Mathf.Pow(c, 1.6f);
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
            if (faceAssigned[face] && faceSymbols[face] == s) return;
            faceAssigned[face] = true;
            faceSymbols[face] = s;
            var sprite = icons?.Invoke(s);
            faces[face].sprite = sprite;
            // 아이콘 크기가 제각각이라(외부 에셋 16×16, 8×15, 34×50 …) 긴 변을 FaceSize에 맞춘다
            float longest = sprite != null ? Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y) : 1f;
            faceBaseScale[face] = longest > 0f ? FaceSize / longest : FaceSize;
        }

        SymbolType RandomFiller()
        {
            random ??= new System.Random(seed);
            if (pool != null && pool.Count > 0) return pool[random.Next(pool.Count)];
            return (SymbolType)random.Next(Enum.GetValues(typeof(SymbolType)).Length);
        }
    }
}
