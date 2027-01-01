using Frontier.Tutorial;
using Frontier.UI;
using Zenject;

namespace Frontier.Battle
{
    /// <summary>
    /// 移動先のタイルに落ちているアニマを拾うステートです。移動ステート(PlMoveState)から、コマンド選択を開く前に遷移します。
    /// アニマをキャラクターの頭上へ移動させた後、吸収するか保存するかを選択させ、その結果を反映してからコマンド選択を開きます。
    /// 選択した時点で移動は確定し、移動前の位置へは戻せなくなります(拾ってから移動を取り消せてしまうのを防ぐため)。
    /// 選択せずにキャンセルした場合は、アニマをタイルへ戻し、移動ステートへ戻ります。
    /// </summary>
    public class PlPickUpAnimaState : PlPhaseStateBase
    {
        private enum Phase
        {
            LIFT = 0,       // アニマが頭上へ移動している
            CHOOSE,         // 使い道を選択している
            ABSORB,         // アニマがキャラクターに吸収されている
            OPEN_COMMAND,   // コマンド選択を開く
            LEAVE,          // 移動ステートへ戻る
        }

        private enum TransitTag
        {
            CONFIRM_ANIMA_USE = 0,
            SELECT_COMMAND,
        }

        [Inject] private AnimaDropRegistry _animaDropReg = null;

        private Phase _phase    = Phase.LIFT;
        private int _tileIndex  = -1;

        public override void Init( object context )
        {
            base.Init( context );

            _tileIndex = _plOwner.BattleParams.TmpParam.CurrentTileIndex;

            // 既に拾い終えている(コマンド選択から戻ってきた)場合は、そのまま移動ステートへ戻る
            if( !_animaDropReg.Drops.ContainsKey( _tileIndex ) )
            {
                _phase = Phase.LEAVE;
                return;
            }

            _phase = Phase.LIFT;
            _presenter.AnimaDropView.LiftAbove( _tileIndex, _plOwner );
        }

        public override bool Update()
        {
            if( base.Update() ) { return true; }

            switch( _phase )
            {
                case Phase.LIFT:
                    if( _presenter.AnimaDropView.IsMoving( _tileIndex ) ) { break; }

                    _phase = Phase.CHOOSE;
                    SetSendTransitionContext( _animaDropReg.Drops[_tileIndex] );
                    TransitState( ( int ) TransitTag.CONFIRM_ANIMA_USE );
                    break;

                case Phase.ABSORB:
                    if( _presenter.AnimaDropView.IsMoving( _tileIndex ) ) { break; }

                    _plOwner.GainExp( _animaDropReg.Take( _tileIndex ) );
                    _presenter.RefreshParameterWindows();
                    _phase = Phase.OPEN_COMMAND;
                    break;

                case Phase.OPEN_COMMAND:
                    TransitStateWithExit( ( int ) TransitTag.SELECT_COMMAND );
                    // コマンドを開くことをチュートリアルへ通知
                    TutorialFacade.Notify( TriggerType.OpenBattleCommand );
                    break;

                case Phase.LEAVE:
                    Back();
                    return true;
            }

            return ( 0 <= TransitIndex );
        }

        /// <summary>
        /// 操作対象の味方を設定します
        /// </summary>
        protected override void AdaptSelectAlly()
        {
            // グリッドカーソルで選択中の味方を取得
            var selectCharacter = _btlRtnCtrl.BtlCharaCdr.GetSelectCharacter();
            _plOwner            = _btlRtnCtrl.BtlCharaCdr.GetAlly( selectCharacter.GetCharacterKey() );
            NullCheck.AssertNotNull( _plOwner, nameof( _plOwner ) );
        }

        protected override void OnActivated()
        {
            base.OnActivated();

            // パラメータビューにキャラクターを割り当て
            var layerMaskIndex = BattleRoutinePresenter.GetLayerMaskIndexFromWinType( ParameterWindowType.Left );
            _presenter.CharaParamView( ParameterWindowType.Left ).AssignCharacter( _plOwner, layerMaskIndex );

            // 使い道の選択から戻ってきた場合は、その結果を反映する
            if( Phase.CHOOSE == _phase )
            {
                ApplyChoice( GetChildren<PlConfirmAnimaUseState>( ( int ) TransitTag.CONFIRM_ANIMA_USE ).Result );
            }
        }

        private void ApplyChoice( PlConfirmAnimaUseState.Choice choice )
        {
            switch( choice )
            {
                case PlConfirmAnimaUseState.Choice.ABSORB:
                    _plOwner.ClearCommandHistory();     // 移動を確定させる
                    _presenter.AnimaDropView.AbsorbInto( _tileIndex, _plOwner );
                    _phase = Phase.ABSORB;
                    break;

                case PlConfirmAnimaUseState.Choice.STORE:
                    _plOwner.ClearCommandHistory();     // 移動を確定させる
                    // 取り除くと表示物も破棄されるため、演出の開始位置は先に取得する
                    var startPosition   = _presenter.AnimaDropView.GetBodyPosition( _tileIndex );
                    int amount          = _animaDropReg.Take( _tileIndex );
                    _presenter.PlayAnimaRewardEffect( startPosition, () => _btlRtnCtrl.AddBattleAnima( amount ) );
                    _phase = Phase.OPEN_COMMAND;
                    break;

                default:
                    _presenter.AnimaDropView.PutBack( _tileIndex );
                    _phase = Phase.LEAVE;
                    break;
            }
        }
    }
}
