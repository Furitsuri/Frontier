
using Frontier.Combat;
using Frontier.Entities;
using Frontier.Sequences;
using Frontier.Stage;
using Frontier.UI;
using System.Collections.Generic;
using System.Linq;
using Zenject;
using static Constants;

namespace Frontier.Battle
{
    /// <summary>
    /// スキルを予約済みのキャラクターを選択した際に表示する、予約に対する操作(即時実行等)を選び、
    /// そのまま実行までを行うステートです。
    /// PlAttackStateやPlSkillActionToTargetStateと同様、フェーズをまたいでも同一ステート内に留まることで、
    /// SequenceFacadeによる実行が終わるまでCanAcceptDefaultが入力を拒否し、入力ガイドの表示も自動的に消えます。
    /// </summary>
    public class PlSelectReservedActionState : PlPhaseStateBase, ICommandCursorProvider
    {
        private enum TransitTag
        {
            CONFIRM_CANCEL_RESERVATION = 0,
            CONFIRM_COUNTER_CANCEL_RESERVATION = 1,
        }

        private enum Phase
        {
            SELECT_OPTION = 0,
            EXECUTING,
            END,
        }

        [Inject] private SequenceFacade _sequenceFcd                   = null;
        [Inject] private MoraleCooperativeLimiter _cooperativeLimiter  = null;

        private bool _isWaitingForConfirmResult;
        private int _counterMoraleChange;       // 反撃で倒れる場合の、士気の変動値
        private TransitTag _confirmTag;         // 表示中の確認の種類
        private CommandList _commandList = new CommandList();
        private CommandList.CommandIndexedValue _cmdIdxVal;
        private Phase _phase;
        private Character _target;

        public override void Init( object context )
        {
            base.Init( context );

            _phase  = Phase.SELECT_OPTION;
            _target = null;
            _isWaitingForConfirmResult = false;
            _counterMoraleChange       = 0;

            _cmdIdxVal = new CommandList.CommandIndexedValue( 0, 0 );

            var options = GetOptions();
            var commandIndices = new List<int>();
            foreach( var option in options )
            {
                commandIndices.Add( ( int ) option );
            }
            _commandList.Init( ref commandIndices, CommandList.CommandDirection.VERTICAL, false, _cmdIdxVal );

            _presenter.InitReservedActionOptionView( this, options );

            if( _reservationQueue.TryPeekByAttackerKey( _plOwner.GetCharacterKey(), out var data ) )
            {
                // 実行を決める前に、攻撃対象の敵が使用する防御スキルと予測ダメージを確認出来るようにする
                DefeatMoraleTally defeats;
                ( _counterMoraleChange, defeats ) = _defencePlanner.RefreshForReservation( data, _plOwner );
                _presenter.MoraleView.ShowPredictedChange( _plOwner.GetStatusRef.characterTag, new[] { data.UseSkillID }, defeats );

                var target = data.FocusedTargetCharaKey.IsValid() ? _btlRtnCtrl.BtlCharaCdr.GetCharacter( data.FocusedTargetCharaKey ) : null;
                if( target != null )
                {
                    ShowParameterWindow( ParameterWindowType.Right, target );
                    _presenter.SetActiveActionDirectionAndResultExpect( true, ParameterWindowType.Left );
                    _presenter.SetPredictedDamageOnCharacter( target, -target.BattleParams.TmpParam.TotalExpectedHpChange );
                }
            }
        }

        public override bool Update()
        {
            if( base.Update() ) { return true; }

            switch( _phase )
            {
                case Phase.SELECT_OPTION:
                    break;
                case Phase.EXECUTING:
                    // スキルアクションが完了するまでは行動終了状態にしない(完了前にグレー化してしまうのを防ぐ)
                    if( !_sequenceFcd.IsEmptySequence() ) { break; }

                    // スキルのシーケンスが終了したため、攻撃対象側(右)のパラメータウィンドウを閉じる
                    CloseParameterWindow( ParameterWindowType.Right );

                    _plOwner.FinalizeCommand( COMMAND_TAG.SKILL );

                    _phase = Phase.END;
                    break;
                case Phase.END:
                    Back();
                    return true;
            }

            return false;
        }

        protected override void OnActivated()
        {
            base.OnActivated();

            if( !_isWaitingForConfirmResult ) { return; }

            _isWaitingForConfirmResult = false;
            var confirmState = GetChildren<PlConfirmCancelReservationState>( ( int ) _confirmTag );
            if( confirmState != null && confirmState.Confirmed ) { ExecuteReservedAction(); }
        }

        public override object ExitState()
        {
            _presenter.ExitReservedActionOptionView();
            _defencePlanner.Clear();
            _presenter.ClearAllPredictions();
            _presenter.SetActiveActionDirectionAndResultExpect( false, ParameterWindowType.Left );

            // 実行フェーズまで進んでいた場合のみ、対象選択の後始末(カーソル復帰、カメラフォーカス等)を行う
            if( _phase != Phase.SELECT_OPTION )
            {
                CleanupTargetSelectionState( _plOwner, _target );
            }
            // 実行しなかった場合は、選択中に表示していた攻撃対象の表示と予測を戻す
            else if( _reservationQueue.TryPeekByAttackerKey( _plOwner.GetCharacterKey(), out var data ) && data.FocusedTargetCharaKey.IsValid() )
            {
                _btlRtnCtrl.BtlCharaCdr.GetCharacter( data.FocusedTargetCharaKey )?.BattleParams.TmpParam.SetExpectedHpChange( 0, 0 );
                CloseParameterWindow( ParameterWindowType.Right );
            }

            return base.ExitState();
        }

        /// <summary>
        /// 操作対象のプレイヤーを設定します
        /// </summary>
        protected override void AdaptSelectPlayer()
        {
            var selectCharacter = _btlRtnCtrl.BtlCharaCdr.GetSelectCharacter();
            _plOwner            = _btlRtnCtrl.BtlCharaCdr.GetPlayer( selectCharacter.GetCharacterKey() );
            NullCheck.AssertNotNull( _plOwner, nameof( _plOwner ) );
        }

        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            _inputFcd.RegisterInputCodes(
                (GuideIcon.VERTICAL_CURSOR, "Select",  CanAcceptDefault, new AcceptContextInput( AcceptDirection ), MENU_DIRECTION_INPUT_INTERVAL, hashCode),
                (GuideIcon.CONFIRM,         "Confirm", CanAcceptDefault, new AcceptContextInput( AcceptConfirm ),   0.0f, hashCode),
                (GuideIcon.CANCEL,          "Back",    CanAcceptDefault, new AcceptContextInput( AcceptCancel ),    0.0f, hashCode)
            );
        }

        /// <summary>
        /// 選択肢実行フェーズに入ってからは、カメラ操作とデバッグ遷移以外の入力を受け付けない
        /// </summary>
        protected override bool CanAcceptDefault()
        {
            if( _phase != Phase.SELECT_OPTION ) { return false; }
            return base.CanAcceptDefault();
        }

        public int GetCurrentIndex() => _cmdIdxVal.index;

        protected override bool AcceptDirection( InputContext context )
        {
            return _commandList.OperateListCursor( context.Cursor );
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !base.AcceptConfirm( context ) ) { return false; }

            ExecuteSelectedOption( ( RESERVED_ACTION_OPTION_TAG ) _cmdIdxVal.value );

            return true;
        }

        private void ExecuteSelectedOption( RESERVED_ACTION_OPTION_TAG option )
        {
            switch( option )
            {
                case RESERVED_ACTION_OPTION_TAG.EXECUTE:
                    ExecuteReservedActionWithCancelConfirm();
                    break;
            }
        }

        /// <summary>
        /// スキルの使用で士気が下がり、他のキャラクターの連携予約が取り消される場合は、確認ダイアログを挟んでから即時実行します
        /// </summary>
        private void ExecuteReservedActionWithCancelConfirm()
        {
            var ownerKey = _plOwner.GetCharacterKey();
            if( _reservationQueue.TryPeekByAttackerKey( ownerKey, out var data ) )
            {
                var cancelled = _cooperativeLimiter.GetAttackersCancelledBySkillUse( new[] { data.UseSkillID }, new[] { ownerKey }, _counterMoraleChange );
                if( 0 < cancelled.Count )
                {
                    _isWaitingForConfirmResult = true;
                    SetSendTransitionContext( cancelled.Select( chara => chara.GetStatusRef.Name ).ToArray() );
                    _confirmTag = ( _counterMoraleChange < 0 ) ? TransitTag.CONFIRM_COUNTER_CANCEL_RESERVATION : TransitTag.CONFIRM_CANCEL_RESERVATION;
                    TransitState( ( int ) _confirmTag );
                    return;
                }
            }

            ExecuteReservedAction();
        }

        /// <summary>
        /// 予約中のスキルアクションをその場で即時実行します
        /// </summary>
        private void ExecuteReservedAction()
        {
            if( !_reservationQueue.TryDequeueByAttackerKey( _plOwner.GetCharacterKey(), out var data ) )
            {
                _phase = Phase.END;
                return;
            }

            _presenter.ClearAllPredictions();
            _presenter.SetActiveActionDirectionAndResultExpect( false, ParameterWindowType.Left );
            _target = ReservedSkillActionApplier.Apply( data, _plOwner, _stageCtrl, _btlRtnCtrl.BtlCharaCdr, isCooperative: false );
            _defencePlanner.Commit();

            var attackTargetKeys = new List<CharacterKey>( data.AttackTargetCharaKeys );
            _sequenceFcd.RegistSkillAction( _plOwner, _target, data.UseSkillID, attackTargetKeys );

            _phase = Phase.EXECUTING;
        }

        private List<RESERVED_ACTION_OPTION_TAG> GetOptions()
        {
            return new List<RESERVED_ACTION_OPTION_TAG>
            {
                RESERVED_ACTION_OPTION_TAG.EXECUTE,
            };
        }
    }
}
