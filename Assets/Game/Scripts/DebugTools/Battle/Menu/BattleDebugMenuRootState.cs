using Frontier.StateMachine;
using System.Collections.Generic;
using Zenject;
using static Constants;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの最初のメニューで、項目の選択を受け付けるステートです
    /// </summary>
    public class BattleDebugMenuRootState : PhaseStateBase
    {
        private enum TransitTag
        {
            NOTICE = 0,
        }

        [Inject] private BattleDebugSetupSource _setupSource = null;

        private BattleDebugMenuPresenter _presenter = null;
        private BattleDebugMenuItem _selectedItem   = BattleDebugMenuItem.START_BATTLE;
        private readonly bool[] _disabledItems      = new bool[( int ) BattleDebugMenuItem.NUM];

        private const string CannotStartBattleMessage = "At least one ally and one enemy\nare required to start the battle.";
        private const string NotImplementedMessage    = "This item is not implemented yet.";

        public override void AssignPresenter( PhasePresenterBase presenter )
        {
            _presenter = presenter as BattleDebugMenuPresenter;
            NullCheck.AssertNotNull( _presenter, nameof( _presenter ) );
        }

        public override void Init( object context )
        {
            base.Init( context );

            _presenter.SetFileName( _setupSource.FileName );
            _presenter.SetActiveMenu( true );
            RefreshItems();
        }

        public override void RestartState()
        {
            base.RestartState();

            RefreshItems();
        }

        public override object ExitState()
        {
            _presenter.SetActiveMenu( false );

            return base.ExitState();
        }

        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            _inputFcd.RegisterInputCodes(
               (GuideIcon.VERTICAL_CURSOR, "SELECT",  CanAcceptDefault, new AcceptContextInput( AcceptDirection ), MENU_DIRECTION_INPUT_INTERVAL, hashCode),
               (GuideIcon.CONFIRM,         "CONFIRM", CanAcceptDefault, new AcceptContextInput( AcceptConfirm ), 0.0f, hashCode)
            );
        }

        protected override bool AcceptDirection( InputContext context )
        {
            int count = ( int ) BattleDebugMenuItem.NUM;

            switch( context.Cursor )
            {
                case Direction.FORWARD:
                    _selectedItem = ( BattleDebugMenuItem ) ( ( ( int ) _selectedItem - 1 + count ) % count );
                    break;
                case Direction.BACK:
                    _selectedItem = ( BattleDebugMenuItem ) ( ( ( int ) _selectedItem + 1 ) % count );
                    break;
                default:
                    return false;
            }

            RefreshItems();

            return true;
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !base.AcceptConfirm( context ) ) { return false; }

            switch( _selectedItem )
            {
                case BattleDebugMenuItem.START_BATTLE:
                    if( !CanStartBattle() )
                    {
                        OpenNotice( CannotStartBattleMessage );
                        break;
                    }

                    // メニューを終え、戦闘を開始する(ハンドラがフェーズの終了として扱う)
                    _isEndedPhase = true;
                    Back();
                    break;

                default:
                    // 味方編集・敵編集・ステージ編集・ファイル読込・ファイル保存は後の段階で実装する
                    OpenNotice( NotImplementedMessage );
                    break;
            }

            return true;
        }

        /// <summary>
        /// 戦闘を開始できるか(味方・敵がそれぞれ1体以上配置されているか)を取得します
        /// </summary>
        private bool CanStartBattle()
        {
            return 0 < _setupSource.PlayerCount && 0 < _setupSource.EnemyCount;
        }

        private void OpenNotice( string message )
        {
            SetSendTransitionContext( new BattleDebugNoticeContext( message ) );
            TransitState( ( int ) TransitTag.NOTICE );
        }

        private void RefreshItems()
        {
            _disabledItems[( int ) BattleDebugMenuItem.START_BATTLE] = !CanStartBattle();

            _presenter.RefreshItems( _selectedItem, _disabledItems );
        }
    }
}

#endif // UNITY_EDITOR
