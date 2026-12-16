using System;
using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 게임 진입점 (Casino 씬에 하나). Run(Core)을 소유하고, 씬의 모듈(<see cref="GameModule"/>)들에 이벤트를 중계하며,
    /// 입력 요청을 받아 Core에 전달한다.
    ///
    /// 모듈 규칙:
    /// - 상태 변경은 반드시 Request* 메서드로만 한다 (연출 중에는 InputLocked로 거부됨).
    /// - 연출은 BattleEventRaised를 받아 Sequencer에 넣는다. Sequencer가 도는 동안 입력이 잠긴다.
    /// - StateChanged는 Core 상태가 바뀐 직후(연출 전)에 온다. 연출과 맞추려면 갱신도 Sequencer에 넣는다.
    /// - 모듈은 씬에 프리팹으로 놓기만 하면 Start에서 <see cref="GameModule.Order"/> 순으로 연결된다 (= 같은 이벤트의 연출 순서).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [SerializeField] Stage stage;
        [SerializeField] VisualCatalog catalog;
        [SerializeField] Sequencer sequencer;
        [SerializeField] GameInput input;

        public Stage Stage => stage;
        public VisualCatalog Catalog => catalog;
        public Sequencer Sequencer => sequencer;
        public GameInput Input => input;

        public Run Run { get; private set; }
        public Battle Battle => Run?.Battle;
        public bool InputLocked => sequencer.IsBusy;

        /// <summary>새 전투 시작 (런 시작, 층 이동 포함). 모듈은 여기서 화면을 초기화한다.</summary>
        public event Action<Battle> BattleStarted;
        /// <summary>Core 전투 이벤트 중계 (연출 트리거).</summary>
        public event Action<BattleEvent> BattleEventRaised;
        /// <summary>런 페이즈 변경 (Battle → Shop/Victory/Defeat, Shop → Battle).</summary>
        public event Action<RunPhase> RunPhaseChanged;
        /// <summary>요청 하나가 처리된 직후. 상태 기반 UI 갱신용.</summary>
        public event Action StateChanged;
        /// <summary>상점 구매 성공 (진열 인덱스). 구매 연출용.</summary>
        public event Action<int> ItemBought;

        readonly List<GameModule> modules = new List<GameModule>();
        Battle boundBattle;
        RunPhase lastPhase;

        public IReadOnlyList<GameModule> Modules => modules;

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            AutoPilot.InstallIfRequested(this);
        }

        void Start()
        {
            var found = FindObjectsByType<GameModule>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            modules.AddRange(found);
            modules.Sort((a, b) => a.Order.CompareTo(b.Order));
            foreach (var m in modules) m.Attach(this);
            StartNewRun();
        }

        /// <summary>타입으로 모듈 찾기 (모듈끼리 직접 참조가 필요할 때만).</summary>
        public T Module<T>() where T : GameModule
        {
            foreach (var m in modules) if (m is T t) return t;
            return null;
        }

        // ───────────── 요청 API ─────────────

        public bool RequestSpin() => DoBattle(() => Battle.Spin());
        public bool RequestReroll() => DoBattle(() => Battle.Reroll());
        public bool RequestCollect() => DoBattle(() => Battle.Collect());
        public bool RequestPlayCard(int handIndex, int copyTargetIndex = -1) => DoBattle(() => Battle.PlayCard(handIndex, copyTargetIndex));
        public bool RequestEndTurn() => DoBattle(() => Battle.EndTurn());

        /// <summary>상점 진열 상품 구매. 성공 시 <see cref="ItemBought"/>(진열 인덱스).</summary>
        public bool RequestBuy(int index)
        {
            if (InputLocked || Run.Phase != RunPhase.Shop || !Run.Buy(index)) return false;
            ItemBought?.Invoke(index);
            AfterAction();
            return true;
        }

        /// <summary>상점을 떠나 다음 층 전투로.</summary>
        public bool RequestLeaveShop()
        {
            if (InputLocked || Run.Phase != RunPhase.Shop) return false;
            Run.LeaveShop();
            AfterAction();
            return true;
        }

        public bool RequestNewRun()
        {
            if (InputLocked) return false;
            StartNewRun();
            return true;
        }

        bool DoBattle(Func<bool> action)
        {
            if (InputLocked || Run.Phase != RunPhase.Battle) return false;
            bool ok = action();
            if (ok) AfterAction();
            return ok;
        }

        void StartNewRun()
        {
            sequencer.Clear();
            Run = new Run(new SystemRandom());
            lastPhase = Run.Phase;
            BindBattle();
            RunPhaseChanged?.Invoke(lastPhase);
            StateChanged?.Invoke();
        }

        void AfterAction()
        {
            Run.Refresh();
            if (Run.Battle != boundBattle) BindBattle();
            if (Run.Phase != lastPhase)
            {
                lastPhase = Run.Phase;
                RunPhaseChanged?.Invoke(lastPhase);
            }
            StateChanged?.Invoke();
        }

        void BindBattle()
        {
            if (boundBattle != null) boundBattle.EventRaised -= Relay;
            boundBattle = Run.Battle;
            boundBattle.EventRaised += Relay;
            BattleStarted?.Invoke(boundBattle);
        }

        void Relay(BattleEvent e) => BattleEventRaised?.Invoke(e);

        void OnDestroy()
        {
            if (boundBattle != null) boundBattle.EventRaised -= Relay;
            if (Instance == this) Instance = null;
        }
    }
}
