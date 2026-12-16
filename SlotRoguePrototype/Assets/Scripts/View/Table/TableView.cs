using System.Collections;
using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 배경·테이블·칩·딜러 (2D 픽셀 아트, WorldLayer 안).
    /// 배경(320×180)은 WorldLayer 맨 뒤, 테이블(320×102)은 TableArea, 딜러는 DealerArea.
    /// 칩: 플레이어 칩 더미 = 플레이어 칩 수, 판돈 = 적 힘, 딜러 칩 더미 = 판돈으로 밀어 보낼 재고.
    /// 왼쪽 SlotArea(x 48~528)는 슬롯 머신 자리라 비워 둔다.
    /// </summary>
    public sealed class TableView : GameModule
    {
        const int ChipsPerStack = 4;
        const int MaxPlayerChips = 40, MaxPot = 30, DealerChipCount = 24;

        // TableArea 로컬 좌표(중앙 원점, 6의 배수). 칩 더미의 바닥 중앙 위치.
        static readonly Vector2 PlayerPos = new Vector2(0f, -150f);     // 캔버스 (960, 156)
        static readonly Vector2 PotPos = new Vector2(300f, 30f);        // 캔버스 (1260, 336) — 판돈 원
        static readonly Vector2 DealerPos = new Vector2(276f, 204f);    // 캔버스 (1236, 510) — 딜러 오른쪽 앞

        TableDealer dealer;
        RectTransform props;
        ChipPile playerPile, potPile, dealerPile;
        float jolt;
        int dealerStock;

        /// <summary>0이면 딜러가 없음(등장 전/쓰러짐). HUD 의도 아이콘 표시용.</summary>
        public float DealerPresence => dealer != null && dealer.gameObject.activeInHierarchy ? dealer.Presence : 0f;

        // ───────────── 생성 ─────────────

        protected override void Build()
        {
            var bg = UIFactory.PixelImage(Rig.WorldLayer, "Background", TableArt.Background);
            bg.rectTransform.SetAsFirstSibling();   // 슬롯·딜러·테이블 모두보다 뒤

            var table = UIFactory.PixelImage(Rig.TableArea, "Table", TableArt.Table);
            table.rectTransform.SetAsFirstSibling();

            props = UIFactory.Rect(Rig.TableArea, "Props");
            UIFactory.Stretch(props);
            // 장식용 칩 더미 (테이블 오른쪽 끝)
            Decor(new Vector2(720f, 0f), ChipColor.Blue, 4);
            Decor(new Vector2(768f, -24f), ChipColor.Navy, 3);
            Decor(new Vector2(744f, 60f), ChipColor.Red, 2);

            dealerPile = new ChipPile(props, "DealerChips", DealerPos, 6, ChipColor.Red, ChipColor.Navy);
            potPile = new ChipPile(props, "Pot", PotPos, 4, ChipColor.Red, ChipColor.Navy);
            playerPile = new ChipPile(props, "PlayerChips", PlayerPos, 5, ChipColor.Yellow, ChipColor.Blue);
        }

        void Decor(Vector2 pos, ChipColor color, int height)
        {
            var sprite = PixelArt.ChipStack(color, height);
            if (sprite == null) return;
            var img = UIFactory.PixelImage(props, "DecorChips", sprite);
            img.rectTransform.pivot = new Vector2(0.5f, 0f);
            img.rectTransform.anchoredPosition = pos;
        }

        // ───────────── 이벤트 ─────────────

        protected override void OnBattleStarted(Battle battle)
        {
            if (dealer != null) Destroy(dealer.gameObject);
            dealer = TableDealer.Create(Rig, Game.Run.Floor);
            dealerStock = DealerChipCount;
            dealerPile.Set(dealerStock);
            potPile.Set(Mathf.Clamp(battle.Enemy.Strength, 0, MaxPot));
            playerPile.Set(Mathf.Clamp(battle.Player.Chips, 0, MaxPlayerChips));
            jolt = 0f;
            Sequencer.Enqueue(dealer.Enter());
        }

        protected override void OnBattleEvent(BattleEvent e)
        {
            var d = dealer;
            if (d == null) return;
            switch (e.Type)
            {
                case BattleEventType.EnemyActing:
                {
                    var intent = Battle.Enemy.CurrentIntent; // Advance 전이라 지금 행동하는 의도
                    if (e.Amount > 0) Sequencer.Enqueue(d.Attack(() => jolt = 1f));
                    else Sequencer.Enqueue(d.Gesture(intent.Block > 0, intent.Strength > 0));
                    break;
                }
                case BattleEventType.EnemyDamaged:
                {
                    int amount = e.Amount, absorbed = e.Absorbed;
                    Sequencer.Enqueue(() => d.Flinch(amount, absorbed));
                    break;
                }
                case BattleEventType.EnemyBlockChanged:
                    if (e.Value > 0) Sequencer.Enqueue(d.RaiseBlock());
                    else Sequencer.Enqueue(() => d.SetBlockLevel(0f));
                    break;
                case BattleEventType.EnemyStrengthGained:
                    Sequencer.Enqueue(PushChips(d, e.Amount));
                    break;
                case BattleEventType.CardBurned:
                    Sequencer.Enqueue(d.BurnCard());
                    break;
                case BattleEventType.AttackNegated:
                case BattleEventType.Jackpot:
                    Sequencer.Enqueue(d.Startle);
                    break;
                case BattleEventType.GambleFailed:
                    Sequencer.Enqueue(d.Chuckle);
                    break;
                case BattleEventType.ChipsChanged:
                {
                    int chips = e.Value;
                    Sequencer.Enqueue(() => playerPile.Set(Mathf.Clamp(chips, 0, MaxPlayerChips)));
                    break;
                }
                case BattleEventType.BattleWon:
                    Sequencer.Enqueue(d.Collapse());
                    break;
                case BattleEventType.BattleLost:
                    Sequencer.Enqueue(d.Laugh(0.6f));
                    break;
            }
        }

        protected override void OnStateChanged()
        {
            // 연출이 끝난 뒤 최종 동기화 (어긋남 방지)
            Sequencer.Enqueue(() =>
            {
                var b = Battle;
                if (b == null) return;
                playerPile.Set(Mathf.Clamp(b.Player.Chips, 0, MaxPlayerChips));
                potPile.Set(Mathf.Clamp(b.Enemy.Strength, 0, MaxPot));
            });
        }

        /// <summary>판돈 올리기: 딜러가 자기 칩 더미에서 칩을 집어 판돈 원으로 밀어 보낸다.</summary>
        IEnumerator PushChips(TableDealer d, int amount)
        {
            int count = Mathf.Clamp(Mathf.Min(amount, MaxPot - potPile.Count), 0, 6);
            d.LeanIn();
            var sprite = PixelArt.SingleChip(ChipColor.Red);
            var flying = new List<RectTransform>();
            if (sprite != null)
                for (int i = 0; i < count; i++)
                {
                    var img = UIFactory.PixelImage(props, "FlyingChip", sprite);
                    img.rectTransform.pivot = new Vector2(0.5f, 0f);
                    img.rectTransform.anchoredPosition = DealerPos;
                    flying.Add(img.rectTransform);
                }
            dealerStock = Mathf.Max(0, dealerStock - amount);
            dealerPile.Set(dealerStock);

            // 위로 살짝 뜨며 한 장씩 시차를 두고 미끄러져 간다
            yield return Tween.Run(0.38f, k =>
            {
                for (int i = 0; i < flying.Count; i++)
                {
                    float ki = Ease.InOutQuad(Mathf.Clamp01(k * 1.3f - i * 0.3f / flying.Count));
                    var p = Vector2.Lerp(DealerPos, PotPos, ki);
                    p.y += Mathf.Sin(ki * Mathf.PI) * 48f;
                    flying[i].anchoredPosition = new Vector2(Snap(p.x), Snap(p.y));
                }
            }, Ease.Linear);
            foreach (var f in flying) Destroy(f.gameObject);
            potPile.Set(Mathf.Clamp(potPile.Count + amount, 0, MaxPot));
            jolt = 0.3f;
            d.Relax();
        }

        void Update()
        {
            if (props == null) return;
            jolt = Mathf.MoveTowards(jolt, 0f, Time.deltaTime * 4f);
            // 충격 시 테이블 위 칩이 들썩 (6단위)
            props.anchoredPosition = new Vector2(0f, jolt > 0.05f && (int)(Time.time * 30f) % 2 == 0 ? 6f * Mathf.Ceil(jolt * 2f) : 0f);
        }

        static float Snap(float v) => Mathf.Round(v / SceneRig.PixelScale) * SceneRig.PixelScale;

        // ───────────── 칩 더미 ─────────────

        /// <summary>칩 수만큼 ChipStack 스프라이트(최대 4장 높이)를 격자로 늘어놓는다. 뒷줄부터 그려 앞줄이 덮는다.</summary>
        sealed class ChipPile
        {
            readonly RectTransform root;
            readonly int columns;
            readonly ChipColor a, b;
            readonly List<Image> stacks = new List<Image>();
            public int Count { get; private set; } = -1;

            public ChipPile(RectTransform parent, string name, Vector2 pos, int columns, ChipColor a, ChipColor b)
            {
                root = UIFactory.Rect(parent, name);
                UIFactory.Place(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, Vector2.zero);
                this.columns = columns;
                this.a = a;
                this.b = b;
            }

            public void Set(int count)
            {
                if (count == Count) return;
                Count = count;
                foreach (var s in stacks) Object.Destroy(s.gameObject);
                stacks.Clear();
                int n = (count + ChipsPerStack - 1) / ChipsPerStack;
                // 뒷줄(위쪽)부터 생성해야 앞줄이 위에 그려진다
                for (int i = n - 1; i >= 0; i--)
                {
                    int row = i / columns, col = i % columns;
                    int inRow = Mathf.Min(columns, n - row * columns);
                    int height = i == n - 1 && count % ChipsPerStack != 0 ? count % ChipsPerStack : ChipsPerStack;
                    var sprite = PixelArt.ChipStack((i / 2) % 2 == 0 ? a : b, height);
                    if (sprite == null) continue;
                    var img = UIFactory.PixelImage(root, "Stack", sprite);
                    img.rectTransform.pivot = new Vector2(0.5f, 0f);
                    // 줄마다 반 칸 엇갈리게, 뒷줄은 위로
                    float x = (col - (inRow - 1) * 0.5f) * 54f + (row % 2) * 24f;
                    float y = row * 30f;
                    img.rectTransform.anchoredPosition = new Vector2(Snap(x), Snap(y));
                    stacks.Add(img);
                }
            }
        }
    }
}
