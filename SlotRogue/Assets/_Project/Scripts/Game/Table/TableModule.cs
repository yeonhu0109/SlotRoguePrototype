using System.Collections;
using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 테이블 모듈 (Prefabs/Table/DealerTable.prefab 루트, Order 0): 딜러·칩·소품·머리 위 조명의 전투 연출.
    /// 방(CasinoRoom)과 딜러(Dealer)는 별도 프리팹이고 TableInstaller가 TableSpot 아래에 놓고 참조를 연결한다.
    ///
    /// 칩 (모두 프리팹에 미리 놓인 풀, 개수만큼 켠다):
    ///   플레이어 칩 더미 = 플레이어 칩 수, 판돈 = 적 힘(공격력), 딜러 칩 더미 = 판돈으로 밀어 보낼 재고.
    /// 화면 흔들림: 내가 피해를 입으면 Stage.ShakeRoot(3D 화면)를 픽셀 격자 단위로 흔든다.
    /// </summary>
    public sealed class TableModule : GameModule
    {
        [Header("참조")]
        [Tooltip("딜러 빌보드 (Dealer 프리팹 인스턴스, TableInstaller가 연결)")]
        [SerializeField] TableDealer dealer;
        [Tooltip("머리 위 스포트라이트 (층별 색)")]
        [SerializeField] Light overheadSpot;
        [Tooltip("충격 시 들썩이는 소품·칩 루트")]
        [SerializeField] Transform props;
        [Tooltip("딜러가 서는 자리 (설치 도구가 딜러를 여기에 놓는다)")]
        [SerializeField] Transform dealerPoint;

        [Header("칩 풀 (순서대로 켜진다)")]
        [SerializeField] Transform[] playerChips = new Transform[0];
        [SerializeField] Transform[] potChips = new Transform[0];
        [SerializeField] Transform[] dealerChips = new Transform[0];

        [Header("층별 스포트 색 (0 술집, 1 카운터, 2+ 심연)")]
        [SerializeField] Color[] spotColors =
        {
            new Color(1f, 0.82f, 0.6f), new Color(0.85f, 0.9f, 1f), new Color(0.9f, 0.45f, 0.4f),
        };
        [Tooltip("층별 스포트 밝기 배율 (프리팹에 놓인 밝기 기준)")]
        [SerializeField] float[] spotIntensityScale = { 1f, 1f, 0.75f };

        /// <summary>흔들림 진폭 환산 (프로토타입의 미터 단위 → 캔버스 단위).</summary>
        const float ShakeUnitsPerMeter = 400f;

        Vector3 propsBase;
        float spotBase;
        Vector3[] dealerChipHome;
        int potCount, dealerCount;
        float jolt;
        float shakeTime, shakeDuration, shakeAmp;

        public TableDealer Dealer => dealer;
        public Transform DealerPoint => dealerPoint;

        /// <summary>0이면 딜러가 없음(등장 전/쓰러짐). HUD 의도 아이콘 표시용.</summary>
        public float DealerPresence => dealer != null && dealer.gameObject.activeInHierarchy ? dealer.Presence : 0f;

        void Awake()
        {
            if (props != null) propsBase = props.localPosition;
            if (overheadSpot != null) spotBase = overheadSpot.intensity;
            dealerChipHome = new Vector3[dealerChips.Length];
            for (int i = 0; i < dealerChips.Length; i++) dealerChipHome[i] = dealerChips[i].localPosition;
        }

        // ───────────── 이벤트 ─────────────

        protected override void OnAttached()
        {
            if (dealer == null) return;
            Stage.Follow(Stage.DealerIntent, dealer.IntentPoint);
            Stage.Follow(Stage.DealerHit, dealer.HitPoint);
        }

        protected override void OnBattleStarted(Battle battle)
        {
            int floor = Game.Run.Floor;
            if (overheadSpot != null)
            {
                int i = Mathf.Clamp(floor, 0, spotColors.Length - 1);
                if (spotColors.Length > 0) overheadSpot.color = spotColors[i];
                if (spotIntensityScale.Length > 0) overheadSpot.intensity = spotBase * spotIntensityScale[Mathf.Clamp(floor, 0, spotIntensityScale.Length - 1)];
            }
            ResetDealerChips();
            SyncPot(battle.Enemy.Strength);
            SyncPlayerChips(battle.Player.Chips);
            jolt = 0f;
            StopShake();

            if (dealer == null) return;
            dealer.Setup(Stage.WorldCamera, Catalog, floor);
            Sequencer.Enqueue(dealer.Enter());
        }

        protected override void OnBattleEvent(BattleEvent e)
        {
            switch (e.Type)
            {
                case BattleEventType.ChipsChanged:
                {
                    int chips = e.Value;
                    Sequencer.Enqueue(() => SyncPlayerChips(chips));
                    return;
                }
                case BattleEventType.PlayerDamaged:
                {
                    if (e.Amount <= 0) return;
                    bool self = e.IsSelf;
                    int amount = e.Amount;
                    Sequencer.Enqueue(() =>
                    {
                        if (self) ShakeScreen(0.15f, 0.02f);
                        else ShakeScreen(0.3f, 0.035f + Mathf.Min(amount, 20) * 0.003f);
                    });
                    return;
                }
            }

            var d = dealer;
            if (d == null) return;
            switch (e.Type)
            {
                case BattleEventType.EnemyActing:
                {
                    var intent = Battle.Enemy.CurrentIntent; // Advance 전이라 지금 행동하는 의도
                    if (e.Amount > 0) Sequencer.Enqueue(d.Attack(() => jolt = 1f));
                    else Sequencer.Enqueue(d.Gesture(intent.Block > 0));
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
                SyncPlayerChips(b.Player.Chips);
                if (potCount != Mathf.Clamp(b.Enemy.Strength, 0, potChips.Length)) SyncPot(b.Enemy.Strength);
            });
        }

        // ───────────── 칩 더미 ─────────────

        void ResetDealerChips()
        {
            for (int i = 0; i < dealerChips.Length; i++)
            {
                dealerChips[i].localPosition = dealerChipHome[i];
                dealerChips[i].gameObject.SetActive(true);
            }
            dealerCount = dealerChips.Length;
        }

        void SyncPlayerChips(int chips)
        {
            int n = Mathf.Clamp(chips, 0, playerChips.Length);
            for (int i = 0; i < playerChips.Length; i++) playerChips[i].gameObject.SetActive(i < n);
        }

        void SyncPot(int strength)
        {
            potCount = Mathf.Clamp(strength, 0, potChips.Length);
            for (int i = 0; i < potChips.Length; i++) potChips[i].gameObject.SetActive(i < potCount);
        }

        /// <summary>판돈 올리기: 딜러가 몸을 숙이고, 딜러 칩 더미 위쪽 칩이 판돈 원으로 미끄러져 간다.</summary>
        IEnumerator PushChips(TableDealer d, int amount)
        {
            int count = Mathf.Clamp(Mathf.Min(amount, potChips.Length - potCount), 0, potChips.Length);
            var moving = new List<Transform>();
            var from = new List<Vector3>();
            var to = new List<Vector3>();
            for (int i = 0; i < count && dealerCount > 0; i++)
            {
                var chip = dealerChips[--dealerCount];
                moving.Add(chip);
                from.Add(chip.position);
                to.Add(potChips[potCount + i].position);
            }

            d.LeanIn();
            yield return new WaitForSeconds(0.12f);
            // 위로 살짝 뜨며 한 장씩 시차를 두고 미끄러져 간다
            yield return Tween.Run(0.38f, k =>
            {
                for (int i = 0; i < moving.Count; i++)
                {
                    float ki = Mathf.Clamp01(k * 1.25f - i * 0.25f / Mathf.Max(1, moving.Count));
                    var p = Vector3.Lerp(from[i], to[i], Ease.InOutQuad(ki));
                    p.y += Mathf.Sin(ki * Mathf.PI) * 0.1f;
                    moving[i].position = p;
                }
            }, Ease.Linear);
            // 옮겨 간 칩은 판돈 풀의 칩으로 바꿔 켠다 (딜러 칩은 숨기고 제자리로)
            foreach (var chip in moving) chip.gameObject.SetActive(false);
            for (int i = 0; i < count; i++) potChips[potCount + i].gameObject.SetActive(true);
            potCount += count;
            jolt = 0.3f;
            d.Relax();
        }

        // ───────────── 화면 흔들림 ─────────────

        /// <summary>3D 화면(Stage.ShakeRoot)을 흔든다. amplitude는 프로토타입 기준(미터 환산값).</summary>
        public void ShakeScreen(float duration, float amplitude)
        {
            shakeAmp = Mathf.Max(shakeTime > 0f ? shakeAmp : 0f, amplitude * ShakeUnitsPerMeter);
            shakeDuration = duration;
            shakeTime = duration;
        }

        void StopShake()
        {
            shakeTime = 0f;
            shakeAmp = 0f;
            if (Game != null && Stage.ShakeRoot != null) Stage.ShakeRoot.anchoredPosition = Vector2.zero;
        }

        // ───────────── 매 프레임 ─────────────

        void Update()
        {
            if (props == null) return;
            jolt = Mathf.MoveTowards(jolt, 0f, Time.deltaTime * 4f);
            // 충격 시 테이블 위 소품·칩이 들썩
            props.localPosition = propsBase + Vector3.up * (Mathf.Abs(Mathf.Sin(Time.time * 55f)) * 0.02f * jolt);
        }

        void LateUpdate()
        {
            if (shakeTime <= 0f || Game == null) return;
            shakeTime -= Time.deltaTime;
            float k = Mathf.Clamp01(shakeTime / Mathf.Max(0.01f, shakeDuration));
            float a = shakeAmp * k * k;
            float t = Time.time * 60f;
            var offset = new Vector2((Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f * a, (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f * a);
            // 픽셀 격자 단위로 (아트 1픽셀 = 캔버스 PixelScale 단위)
            Stage.ShakeRoot.anchoredPosition = new Vector2(Mathf.Round(offset.x / Stage.PixelScale), Mathf.Round(offset.y / Stage.PixelScale)) * Stage.PixelScale;
            if (shakeTime <= 0f) StopShake();
        }
    }
}
