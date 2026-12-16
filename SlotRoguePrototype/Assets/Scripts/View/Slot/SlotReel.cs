using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 릴 하나: RectMask2D 창(20×60 아트 픽셀) 안에서 심볼 띠가 아래로 흐른다. 칸 간격 <see cref="Pitch"/>px.
    ///
    /// 띠는 무한한 가상 칸 k의 연속이다. 칸 k의 아래 y = 40 - k·Pitch - pos (+1 여백).
    /// 정지 상태(pos = n·Pitch)에서 행 r에 보이는 칸은 k = r - n.
    /// 스핀은 시작 시점에 정지 위치까지 미리 계산한다(감아올림 → 가속 → 등속 → OutBack 감속).
    /// 정지 위치의 칸 3개는 시작할 때 목표 심볼로 예약해 둔다 → 멈춘 결과 = 스냅샷.
    /// 화면에는 pos를 정수 아트 픽셀로 반올림해 그린다 (6단위 계단 → 픽셀이 흐려지지 않는다).
    /// MonoBehaviour가 아니라 SlotMachineView.Update에서 Tick한다.
    /// </summary>
    sealed class SlotReel
    {
        public const int Pitch = 20;
        public const int Rows = 3;
        const int Slots = 4;                 // 동시에 보일 수 있는 칸 수
        const int Icon = ProceduralArt.PixelIconSize;

        const float NominalSpeed = 760f;     // 아트 픽셀/초 (≈ 38칸/초)
        const float WindUp = 0.07f, WindPx = 3f, Accel = 0.1f, Decel = 0.27f;
        const float OutBackSlope = 4.70158f; // Ease.OutBack'(0)

        readonly Image band;
        readonly Image[] icons = new Image[Slots];
        readonly int[] iconSlot = new int[Slots];
        readonly Image[] glows = new Image[Rows];
        readonly Image[] frames = new Image[Rows];
        readonly int x, y;
        readonly Dictionary<int, SymbolType> strip = new Dictionary<int, SymbolType>();
        readonly System.Random random;

        IReadOnlyList<SymbolType> pool;
        float pos;
        bool spinning;
        float time, duration, startPos, finalPos, speed;
        float blur, flash, dimNow = 1f;

        /// <summary>목표 밝기 (스핀 전 0.42, 결과 표시 1). 부드럽게 따라간다.</summary>
        public float Dim = 1f;
        /// <summary>행별 밝기 배수 (정산 시 비당첨 칸을 어둡게).</summary>
        public readonly float[] RowDim = { 1f, 1f, 1f };
        /// <summary>행별 심볼 튀어오름 (당첨 펄스, 0.16 ≈ 3px).</summary>
        public readonly float[] RowPop = new float[Rows];

        public bool IsSpinning => spinning;

        /// <param name="back">띠 배경·칸 글로우</param>
        /// <param name="mid">마스크 + 심볼</param>
        /// <param name="front">칸 테두리 (당첨 라인보다 위)</param>
        /// <param name="x">창 왼쪽 아래 (아트 픽셀)</param>
        public SlotReel(Transform back, Transform mid, Transform front, string name, int x, int y, int seed)
        {
            this.x = x;
            this.y = y;
            random = new System.Random(seed);
            band = SlotArt.Block(back, name + "_Band", x, y, Pitch, Pitch * Rows, SlotArt.ReelBand);
            for (int row = 0; row < Rows; row++)
            {
                glows[row] = SlotArt.Block(back, $"{name}_Glow_{row}", x, RowBottom(row), Pitch, Pitch, Color.clear);
                glows[row].enabled = false;
            }

            var viewport = UIFactory.Rect(mid, name + "_Viewport");
            viewport.anchorMin = viewport.anchorMax = viewport.pivot = Vector2.zero;
            SlotArt.SetRect(viewport, x, y, Pitch, Pitch * Rows);
            viewport.gameObject.AddComponent<RectMask2D>();
            for (int i = 0; i < Slots; i++)
            {
                icons[i] = SlotArt.Px(viewport, $"Icon_{i}", ProceduralArt.SymbolIcon(SymbolType.Revolver), 1, 0);
                iconSlot[i] = int.MinValue;
            }

            for (int row = 0; row < Rows; row++)
            {
                frames[row] = SlotArt.Px(front, $"{name}_Frame_{row}", SlotArt.CellFrame, x, RowBottom(row));
                frames[row].type = Image.Type.Sliced;
                frames[row].enabled = false;
            }
        }

        /// <summary>행 칸의 아래 y (부모 기준 아트 픽셀). 행 0 = 위.</summary>
        int RowBottom(int row) => y + (Rows - 1 - row) * Pitch;

        // ───────────── 제어 ─────────────

        /// <summary>즉시 해당 심볼(위→아래)을 보이게 한다. 나머지 칸은 풀에서 무작위.</summary>
        public void SetImmediate(IReadOnlyList<SymbolType> fillerPool, SymbolType top, SymbolType middle, SymbolType bottom)
        {
            pool = fillerPool;
            spinning = false;
            pos = Mathf.Round(pos / Pitch) * Pitch;
            strip.Clear();
            for (int i = 0; i < Slots; i++) iconSlot[i] = int.MinValue;
            int n = Mathf.RoundToInt(pos / Pitch);
            strip[0 - n] = top;
            strip[1 - n] = middle;
            strip[2 - n] = bottom;
            blur = 0f;
            Apply();
        }

        /// <summary>stopTime 초 뒤 column(위→아래)이 보이도록 멈추는 스핀을 시작한다.</summary>
        public void StartSpin(IReadOnlyList<SymbolType> fillerPool, SymbolType top, SymbolType middle, SymbolType bottom, float stopTime)
        {
            pool = fillerPool;
            duration = Mathf.Max(stopTime, WindUp + Accel + Decel + 0.05f);
            startPos = pos;
            float s = MotionScale(duration);
            finalPos = Mathf.Round((startPos + NominalSpeed * s) / Pitch) * Pitch;
            speed = (finalPos - startPos) / s;

            // 지금 보이는 칸만 남기고 띠를 비운 뒤 정지 위치 칸을 예약
            int n0 = Mathf.FloorToInt(startPos / Pitch);
            var keep = new Dictionary<int, SymbolType>();
            for (int k = -n0 - 2; k <= -n0 + 3; k++)
                if (strip.TryGetValue(k, out var sym)) keep[k] = sym;
            strip.Clear();
            foreach (var kv in keep) strip[kv.Key] = kv.Value;
            int n = Mathf.RoundToInt(finalPos / Pitch);
            strip[0 - n] = top;
            strip[1 - n] = middle;
            strip[2 - n] = bottom;

            time = 0f;
            spinning = true;
        }

        /// <summary>등속 기준 속도 1일 때 이동량 — Displacement의 끝값.</summary>
        static float MotionScale(float total)
        {
            float t = total - WindUp;
            return t - Accel * 0.5f - Decel + Decel / OutBackSlope;
        }

        /// <summary>시작부터의 아래 방향 이동량(아트 픽셀). 음수 = 위로 감아올림.</summary>
        float Displacement(float t)
        {
            if (t < WindUp) return -WindPx * Mathf.Sin(Mathf.PI * t / WindUp);
            float u = t - WindUp, total = duration - WindUp;
            if (u < Accel) return speed * u * u / (2f * Accel);
            float cruiseEnd = total - Decel;
            float d0 = speed * Accel * 0.5f;
            if (u < cruiseEnd) return d0 + speed * (u - Accel);
            float d1 = d0 + speed * (cruiseEnd - Accel);
            float k = Mathf.Clamp01((u - cruiseEnd) / Decel);
            return d1 + speed * Decel / OutBackSlope * Ease.OutBack(k);
        }

        /// <summary>칸 테두리 + 글로우. scale &gt; 1이면 테두리가 정수 픽셀만큼 바깥으로 커진다.</summary>
        public void SetHighlight(int row, Color color, float level, float scale = 1f)
        {
            bool on = level > 0.01f;
            frames[row].enabled = glows[row].enabled = on;
            if (!on) return;
            level = Mathf.Clamp01(level);
            frames[row].color = new Color(color.r, color.g, color.b, level);
            glows[row].color = new Color(color.r, color.g, color.b, level * 0.32f);
            int grow = Mathf.Max(0, Mathf.RoundToInt((scale - 1f) * 10f));
            SlotArt.SetRect(frames[row].rectTransform, x - grow, RowBottom(row) - grow, Pitch + grow * 2, Pitch + grow * 2);
        }

        /// <summary>매 프레임 호출. 이번 프레임에 정지했으면 true.</summary>
        public bool Tick(float dt)
        {
            bool stopped = false;
            float prev = pos;
            if (spinning)
            {
                time += dt;
                if (time >= duration)
                {
                    pos = finalPos;
                    spinning = false;
                    stopped = true;
                    flash = 1f;
                    Prune();
                }
                else pos = startPos + Displacement(time);
            }
            float velocity = dt > 0f ? Mathf.Abs(pos - prev) / dt : 0f;
            blur = spinning ? Mathf.Clamp01((velocity - 130f) / 420f) : 0f;
            flash = Mathf.MoveTowards(flash, 0f, dt * 4f);
            dimNow = Mathf.MoveTowards(dimNow, Dim, dt * 3f);
            Apply();
            return stopped;
        }

        void Apply()
        {
            float light = Mathf.Min(1f, dimNow * (1f + 0.3f * flash));
            band.color = new Color(SlotArt.ReelBand.r * light, SlotArt.ReelBand.g * light, SlotArt.ReelBand.b * light, 1f);

            int p = Mathf.RoundToInt(pos);
            int baseN = Mathf.FloorToInt(p / (float)Pitch);
            int restN = spinning ? int.MinValue : Mathf.RoundToInt(pos / Pitch);
            for (int k = -baseN - 1; k <= -baseN + 2; k++)
            {
                int i = ((k % Slots) + Slots) % Slots;
                var icon = icons[i];
                if (iconSlot[i] != k)
                {
                    iconSlot[i] = k;
                    icon.sprite = ProceduralArt.SymbolIcon(SymbolAt(k));
                }
                int row = restN != int.MinValue ? k + restN : -1;
                bool visibleRow = row >= 0 && row < Rows;
                float rowDim = visibleRow ? RowDim[row] : 1f;
                int lift = visibleRow ? Mathf.RoundToInt(RowPop[row] * 20f) : 0;
                float shade = light * rowDim;
                icon.color = new Color(shade, shade, shade, Mathf.Lerp(1f, 0.45f, blur));
                int iy = (Rows - 1) * Pitch - k * Pitch - p + (Pitch - Icon) / 2 + lift;
                icon.rectTransform.anchoredPosition = new Vector2((Pitch - Icon) / 2 * SceneRig.PixelScale, iy * SceneRig.PixelScale);
            }
        }

        SymbolType SymbolAt(int k)
        {
            if (!strip.TryGetValue(k, out var s))
            {
                s = RandomFiller();
                strip[k] = s;
            }
            return s;
        }

        /// <summary>정지 후 화면 근처가 아닌 칸 기록은 버린다.</summary>
        void Prune()
        {
            int n = Mathf.RoundToInt(finalPos / Pitch);
            var remove = new List<int>();
            foreach (var k in strip.Keys) if (k < -n - 2 || k > -n + 3) remove.Add(k);
            foreach (var k in remove) strip.Remove(k);
        }

        SymbolType RandomFiller()
        {
            if (pool != null && pool.Count > 0) return pool[random.Next(pool.Count)];
            return (SymbolType)random.Next(System.Enum.GetValues(typeof(SymbolType)).Length);
        }
    }
}
