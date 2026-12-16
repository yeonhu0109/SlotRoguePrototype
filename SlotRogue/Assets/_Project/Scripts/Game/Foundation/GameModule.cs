using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 화면 모듈 베이스 (테이블·슬롯·손패·HUD·상점). 씬에 프리팹으로 놓으면 GameManager가 Start에서
    /// <see cref="Order"/> 순으로 연결한다. 참조는 인스펙터 직렬화 필드로 받고, 코드로 오브젝트를 만들지 않는다
    /// (연출용 임시 오브젝트·풀 제외).
    /// </summary>
    public abstract class GameModule : MonoBehaviour
    {
        [Tooltip("같은 이벤트에 대한 연출 순서 (작을수록 먼저). 기본: Table 0, Slot 10, Hand 20, Hud 30, Shop 40")]
        [SerializeField] int order;

        public int Order => order;

        protected GameManager Game { get; private set; }
        protected Stage Stage => Game.Stage;
        protected Sequencer Sequencer => Game.Sequencer;
        protected VisualCatalog Catalog => Game.Catalog;
        protected GameInput Input => Game.Input;
        protected Battle Battle => Game.Battle;

        internal void Attach(GameManager game)
        {
            Game = game;
            OnAttached();
            game.BattleStarted += OnBattleStarted;
            game.BattleEventRaised += OnBattleEvent;
            game.RunPhaseChanged += OnRunPhaseChanged;
            game.StateChanged += OnStateChanged;
            game.ItemBought += OnItemBought;
        }

        protected virtual void OnDestroy()
        {
            if (Game == null) return;
            Game.BattleStarted -= OnBattleStarted;
            Game.BattleEventRaised -= OnBattleEvent;
            Game.RunPhaseChanged -= OnRunPhaseChanged;
            Game.StateChanged -= OnStateChanged;
            Game.ItemBought -= OnItemBought;
        }

        /// <summary>GameManager에 연결된 직후 한 번 (첫 런 시작 전).</summary>
        protected virtual void OnAttached() { }
        protected virtual void OnBattleStarted(Battle battle) { }
        protected virtual void OnBattleEvent(BattleEvent e) { }
        protected virtual void OnRunPhaseChanged(RunPhase phase) { }
        protected virtual void OnStateChanged() { }
        protected virtual void OnItemBought(int index) { }
    }
}
