using Frontier.Combat;
using Frontier.Entities;
using Frontier.Sequences;
using Frontier.Stage;
using Frontier.StateMachine;
using Frontier.UI;
using System.Collections.Generic;
using System.Linq;
using Zenject;

namespace Frontier.Battle
{
    /// <summary>
    /// キュー積みされたスキルアクションが残存する状態でプレイヤーフェーズが終了しようとした際に
    /// 確認画面を表示し、YES 選択時にキュー内のアクションをすべて順番に実行します。
    /// 攻撃対象が重なる予約同士は、連携攻撃としてまとめて実行します。
    /// </summary>
    public class PlConfirmReservedActionsState : ConfirmPhaseStateBase
    {
        private enum ExecutionPhase { CONFIRM, EXECUTING }

        [Inject] private BattleRoutineController     _btlRtnCtrl      = null;
        [Inject] private SkillActionReservationQueue _reservationQueue = null;
        [Inject] private SequenceFacade              _sequenceFcd      = null;
        [Inject] private StageController             _stageCtrl        = null;
        [Inject] private EnemyDefenceSkillPlanner    _defencePlanner   = null;

        private ExecutionPhase  _execPhase;
        private Player          _lastExecutedAttacker;     // 単独で実行した攻撃の使用者(連携攻撃の場合は、シーケンス側で行動終了を確定するためnull)
        private CooperativeCandidateFinder _candidateFinderCache = null;
        private CooperativeCandidateFinder _candidateFinder => _candidateFinderCache ??= new CooperativeCandidateFinder( _reservationQueue, _btlRtnCtrl );

        public override void Init( object context )
        {
            base.Init( context );

            _execPhase            = ExecutionPhase.CONFIRM;
            _lastExecutedAttacker = null;

            ( _confirmPresenter as BattleRoutinePresenter )?.SetConfirmMessage(
                "There are queued actions that have not been executed.\nExecute all and transition to the enemy phase?" );
        }

        public override bool Update()
        {
            if( _execPhase == ExecutionPhase.EXECUTING )
            {
                if( !_sequenceFcd.IsEmptySequence() ) { return IsBack(); }

                // スキルのシーケンスが終了したため、攻撃対象側(右)のパラメータウィンドウを閉じる
                // (UnitPhaseStateを継承しないため、CloseParameterWindowと同じ処理を直接行う)
                ( _confirmPresenter as BattleRoutinePresenter )?.CharaParamView( ParameterWindowType.Right ).ClearCharacter();

                _lastExecutedAttacker ?.FinalizeCommand( COMMAND_TAG.SKILL );

                if( !_reservationQueue.IsEmpty )
                {
                    ExecuteNextQueuedAction();
                }
                else
                {
                    _btlRtnCtrl.BtlCharaCdr.ApplyAllArmyEndAction( CHARACTER_TAG.PLAYER );
                    Back();
                }

                return IsBack();
            }

            return base.Update();
        }

        protected override bool CanAcceptDefault()
        {
            if( _execPhase == ExecutionPhase.EXECUTING ) { return false; }
            return base.CanAcceptDefault();
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !base.AcceptConfirm( context ) ) { return false; }

            if( _commandList.GetCurrentValue() == ( int ) ConfirmTag.YES )
            {
                _confirmPresenter.SetActiveConfirmUI( false, UIType );
                _execPhase = ExecutionPhase.EXECUTING;

                _btlRtnCtrl.BtlCharaCdr.ClearAllTileMeshes();
                _btlRtnCtrl.BtlCharaCdr.ClearAllMoveDirectionArrows();
                HideQueuedAttackersGhosts();

                ExecuteNextQueuedAction();
            }
            else
            {
                Back();
            }

            return true;
        }

        /// <summary>
        /// 予約を実行するプレイヤー全員の、着地先のゴーストを非表示にします。
        /// MEMO : 全キャラクターを対象にしてはならない(敵が予兆として予約した着地先のゴーストまで消えてしまうため)
        /// </summary>
        private void HideQueuedAttackersGhosts()
        {
            foreach( var data in _reservationQueue.GetAll() )
            {
                _btlRtnCtrl.BtlCharaCdr.GetPlayer( data.AttackerKey )?.SetGhostActive( false );
            }
        }

        /// <summary>
        /// 最も古い予約を含むグループ(攻撃対象が重なる予約同士のまとまり)を取り出して実行します。
        /// グループが2件以上であれば、自ら連携(COOPERATIVE)を選んだ場合と同じく連携攻撃として、1件であれば単独のスキル攻撃として実行します。
        /// グループは実行の度に組み直します(前の攻撃で対象が倒れると、予約の攻撃対象が変わり、重なりも変わるため)
        /// </summary>
        private void ExecuteNextQueuedAction()
        {
            var group = _candidateFinder.GroupReservationsByCommonTargets()[0];

            var reservations = new List<( SkillActionReservationData data, Player attacker )>( group.Count );
            foreach( var reserved in group )
            {
                if( !_reservationQueue.TryDequeueByAttackerKey( reserved.AttackerKey, out var data ) ) { continue; }

                var attacker = _btlRtnCtrl.BtlCharaCdr.GetPlayer( data.AttackerKey );
                if( attacker != null ) { reservations.Add( ( data, attacker ) ); }
            }
            if( reservations.Count <= 0 ) { return; }

            _stageCtrl.ApplyGridCursor2CharacterTileWithFocusCamera( reservations[0].attacker );

            if( reservations.Count == 1 ) { ExecuteSingle( reservations[0].data, reservations[0].attacker ); }
            else { ExecuteCooperative( reservations ); }
        }

        /// <summary>
        /// 予約を単独のスキル攻撃として実行します
        /// </summary>
        private void ExecuteSingle( SkillActionReservationData data, Player attacker )
        {
            _lastExecutedAttacker = attacker;

            _defencePlanner.RefreshForReservation( data, attacker );

            // ゴーストは確定時に非表示にしている(ReservedSkillActionApplier.Apply内で、非表示のまま予約時の着地先を設定し直す)
            var target = ReservedSkillActionApplier.Apply( data, attacker, _stageCtrl, _btlRtnCtrl.BtlCharaCdr, isCooperative: false );
            _defencePlanner.Commit();

            var attackTargetKeys = new List<CharacterKey>( data.AttackTargetCharaKeys );
            _sequenceFcd.RegistSkillAction( attacker, target, data.UseSkillID, attackTargetKeys );
        }

        /// <summary>
        /// 複数の予約を、予約の古い順に発動する連携攻撃として実行します
        /// </summary>
        private void ExecuteCooperative( List<( SkillActionReservationData data, Player attacker )> reservations )
        {
            // 参加キャラクター全員の行動終了は、連携攻撃が完全に終わった時点で CooperativeSkillSequence.End() がまとめて確定する
            _lastExecutedAttacker = null;

            _defencePlanner.RefreshForCooperative( reservations.Select( reservation => reservation.data ).ToList() );

            var entries = new List<CooperativeSkillEntry>( reservations.Count );
            foreach( var ( data, attacker ) in reservations )
            {
                var target = ReservedSkillActionApplier.Apply( data, attacker, _stageCtrl, _btlRtnCtrl.BtlCharaCdr, isCooperative: true );
                entries.Add( _sequenceFcd.CreateCooperativeEntry( data.UseSkillID, attacker, target, new List<CharacterKey>( data.AttackTargetCharaKeys ) ) );
            }
            _defencePlanner.Commit();

            _sequenceFcd.RegistCooperativeSkillAction( entries );
        }
    }
}