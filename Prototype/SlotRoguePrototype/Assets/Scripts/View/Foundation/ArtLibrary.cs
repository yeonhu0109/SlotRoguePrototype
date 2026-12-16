using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// 외부 픽셀 에셋(Assets/Art, 저장소에는 없음) 참조 모음. 에디터 메뉴 SlotRogue/Build Art Library 또는
    /// 배치 빌드가 Assets/Resources/ArtLibrary.asset으로 만든다. 에셋이 없으면 <see cref="Instance"/>가 null이고
    /// <see cref="PixelArt"/>는 대체 그래픽을 돌려준다.
    /// </summary>
    public sealed class ArtLibrary : ScriptableObject
    {
        public Texture2D Weapons;      // SURVIVAL HORROR WEAPONS PACK 16X16/Iconset_basic.png (112×64, 16px 격자)
        public Texture2D Chips;        // Poker FREE Files/Chips.png (40×72)
        public Texture2D Dealer;       // Poker FREE Files/Dealer.png (120×192, 딜러 4프레임)
        public Texture2D CardsHearts;  // Poker FREE Files/Cards_Hearts.png (256×192, 조커 포함)

        static ArtLibrary instance;
        static bool loaded;

        public static ArtLibrary Instance
        {
            get
            {
                if (!loaded)
                {
                    instance = Resources.Load<ArtLibrary>("ArtLibrary");
                    loaded = true;
                }
                return instance;
            }
        }
    }

    public enum ChipColor { Navy, Yellow, Red, Blue }

    /// <summary>
    /// 픽셀 스프라이트 공급처. 외부 에셋이 있으면 잘라 쓰고, 없으면 null(또는 대체 그래픽)을 돌려준다.
    /// 잘라낼 영역은 모두 "왼쪽 위 기준" 텍셀 좌표로 적고 내부에서 Unity 좌표(왼쪽 아래 기준)로 바꾼다.
    /// </summary>
    public static class PixelArt
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static bool HasExternalArt => ArtLibrary.Instance != null;

        // ───────────── 무기 (16×16 격자) ─────────────

        /// <summary>무기 시트의 (col, row) 칸. row 0 = 맨 윗줄. 0,0 = 권총, 5,3 = 컴뱃 나이프.</summary>
        public static Sprite Weapon(int col, int row)
        {
            var lib = ArtLibrary.Instance;
            return lib == null || lib.Weapons == null ? null
                : Crop(lib.Weapons, col * 16, row * 16, 16, 16, $"weapon_{col}_{row}");
        }

        // ───────────── 칩 ─────────────

        /// <summary>height장 쌓인 칩 더미(1~4). 폭 8, 높이 9/11/13/15.</summary>
        public static Sprite ChipStack(ChipColor color, int height)
        {
            var lib = ArtLibrary.Instance;
            if (lib == null || lib.Chips == null) return null;
            height = Mathf.Clamp(height, 1, 4);
            int rowTop = 8 + 16 * (int)color;          // 각 줄 위쪽 y (줄 높이 15, 바닥 = rowTop + 14)
            int h = 7 + 2 * height;
            return Crop(lib.Chips, 8 * height, rowTop + 15 - h, 8, h, $"chips_{color}_{height}");
        }

        /// <summary>칩 한 개 (6×7).</summary>
        public static Sprite SingleChip(ChipColor color)
        {
            var lib = ArtLibrary.Instance;
            return lib == null || lib.Chips == null ? null
                : Crop(lib.Chips, 0, 16 * (int)color + 16, 6, 7, $"chip_{color}");
        }

        // ───────────── 딜러 ─────────────

        public const int DealerFrameCount = 4;
        public const int DealerWidth = 30, DealerHeight = 39;

        /// <summary>딜러 말하기 프레임 0~3 (30×39). 0 = 입 다문 기본.</summary>
        public static Sprite DealerFrame(int frame)
        {
            var lib = ArtLibrary.Instance;
            if (lib == null || lib.Dealer == null) return null;
            frame = Mathf.Clamp(frame, 0, DealerFrameCount - 1);
            return Crop(lib.Dealer, 82, 9 + 40 * frame, DealerWidth, DealerHeight, $"dealer_{frame}");
        }

        // ───────────── 카드 ─────────────

        /// <summary>트럼프 조커 카드 한 장 (34×50).</summary>
        public static Sprite JokerCard
        {
            get
            {
                var lib = ArtLibrary.Instance;
                return lib == null || lib.CardsHearts == null ? null : Crop(lib.CardsHearts, 199, 71, 34, 50, "joker_card");
            }
        }

        // ───────────── 심볼 ─────────────

        /// <summary>외부 에셋으로 그린 심볼 아이콘. 해당 에셋이 없으면 null.</summary>
        public static Sprite ExternalSymbol(SymbolType s)
        {
            switch (s)
            {
                case SymbolType.Revolver: return Weapon(0, 0);
                case SymbolType.BloodKnife: return Weapon(5, 3);
                case SymbolType.SteelChip: return ChipStack(ChipColor.Blue, 4);
                case SymbolType.GoldenChip: return ChipStack(ChipColor.Yellow, 4);
                case SymbolType.Joker: return JokerCard;
                default: return null;
            }
        }

        // ───────────── 내부 ─────────────

        static Sprite Crop(Texture2D tex, int x, int yTop, int w, int h, string key)
        {
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            var rect = new Rect(x, tex.height - yTop - h, w, h);
            s = PixelCanvas.PixelSprite(tex, rect);
            s.name = key;
            cache[key] = s;
            return s;
        }
    }
}
