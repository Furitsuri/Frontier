using Frontier.Combat;
using Frontier.Entities;
using Frontier.Sequences;
using Frontier.Stage;
using Frontier.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zenject;
using static Constants;

namespace Frontier.Battle
{
    public class PlAttackState : PlPhaseStateBase
    {
        protected enum PlAttackPhase
        {
            PL_ATTACK_SELECT_GRID = 0,
            PL_ATTACK_EXECUTE,
            PL_ATTACK_END,
        }

        private enum TransitTag
        {
            CHARACTER_STATUS = 0,
            CONFIRM_KILL_RESERVED_TARGET = 1,
            CONFIRM_CANCEL_RESERVATION = 2,
        }

        [Inject] private SequenceFacade _sequenceFcd = null;
        [Inject] private MoraleCooperativeLimiter _cooperativeLimiter = null;

        protected PlAttackPhase _phase = PlAttackPhase.PL_ATTACK_SELECT_GRID;
        protected int _curentGridIndex = -1;
        protected string[] _playerSkillNames = null;
        protected Character _targetCharacter = null;
        protected Func<InputContext, bool>[] AccespuSubs;
        protected bool _isWaitingForKillConfirmResult;
        protected bool _isWaitingForCancelReservationConfirmResult;

        protected void PlPhaseStateInit()
        {
            base.Init( null );
        }

        /// <summary>
        /// 初期化します
        /// </summary>
        public override void Init( object context )
        {
            base.Init( context);

            _playerSkillNames   = _plOwner.GetStatusRef.GetEquipSkillNames();
            _phase              = PlAttackPhase.PL_ATTACK_SELECT_GRID;
            _curentGridIndex    = _stageCtrl.GetCurrentGridIndex();
            _targetCharacter    = null;
            _isWaitingForKillConfirmResult = false;
            _isWaitingForCancelReservationConfirmResult = false;
            AccespuSubs         = new Func<InputContext, bool>[]
            {
                ( context ) => base.AcceptSub1( context ),
                ( context ) => base.AcceptSub2( context ),
                ( context ) => base.AcceptSub3( context ),
                ( context ) => base.AcceptSub4( context )
            };

            // アタッカーキャラクターの設定
            _stageCtrl.BindGridCursor( GridCursorState.ATTACK, _plOwner );
            // 使用可能スキルの更新
            _plOwner.RefreshUseableSkillFlags( Combat.SituationType.OWN_PHASE, UseableSkillScope.COMBAT_MODIFIER );

            // 対象選択中はカメラを少しだけ近づける(対象の有無によらず、この場面に入った時点でON)
            _btlRtnCtrl.GetBtlCameraCtrl.SetTargetSelectZoomActive( true );

            // 現在選択中のキャラクター情報を取得して攻撃範囲を表示
            int dprtTileIndex = _plOwner.BattleParams.TmpParam.CurrentTileIndex;
            _plOwner.BattleLogic.ActionRangeCtrl.SetupAttackableRangeData( dprtTileIndex );
            // 攻撃対象キャラクターの情報を更新
            RefreshTargetCharacter( true );
        }

        public override bool Update()
        {
            // 対象選択中のみ、対象の有無に応じて右側(攻撃対象)のパラメータウィンドウの表示を切り替える
            // (実行確定後も毎フレーム切り替えると、シーケンス終了後に閉じたウィンドウが再表示されてしまうため)
            if( PlAttackPhase.PL_ATTACK_SELECT_GRID == _phase )
            {
                bool isActiveRightParameterView = ( null != _targetCharacter );
                _presenter.CharaParamView( ParameterWindowType.Right ).SetActive( isActiveRightParameterView );
            }

            if( base.Update() )
            {
                return true;
            }

            // 攻撃可能状態でなければ何もしない
            if( _stageCtrl.GetGridCursorState() != GridCursorState.ATTACK )
            {
                return false;
            }

            switch( _phase )
            {
                case PlAttackPhase.PL_ATTACK_SELECT_GRID:
                    break;
                case PlAttackPhase.PL_ATTACK_EXECUTE:

                    _phase = PlAttackPhase.PL_ATTACK_END;

                    break;
                case PlAttackPhase.PL_ATTACK_END:
                    // 攻撃シーケンスが終了したため、攻撃対象のパラメータウィンドウを閉じる
                    // (攻撃したプレイヤー側(左)は、続くコマンド選択でも表示するため閉じない)
                    CloseParameterWindow( ParameterWindowType.Right );
                    // 攻撃コマンドを実行完了として確定する（以前の状態には戻せなくなる）
                    _plOwner.FinalizeCommand( COMMAND_TAG.ATTACK );
                    // コマンド選択に戻る
                    Back();

                    return true;
            }

            return false;
        }

        public override object ExitState()
        {
            _defencePlanner.Clear();
            CleanupTargetSelectionState( _plOwner, _targetCharacter );

            return base.ExitState();
        }

        /// <summary>
        /// 入力コードを登録します
        /// </summary>
        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            // 入力ガイドを登録
            _inputFcd.RegisterInputCodes(
               (GuideIcon.ALL_CURSOR,   "TARGET SELECT", CanAcceptDirection, new AcceptContextInput( AcceptDirection ), MENU_DIRECTION_INPUT_INTERVAL, hashCode),
               (GuideIcon.CONFIRM,      "CONFIRM", CanAcceptConfirm, new AcceptContextInput( AcceptConfirm ), 0.0f, hashCode),
               (GuideIcon.CANCEL,       "BACK", CanAcceptCancel, new AcceptContextInput( AcceptCancel ), 0.0f, hashCode),
               (GuideIcon.INFO,         "INFO", CanAcceptInfo, new AcceptContextInput( AcceptInfo ), 0.0f, hashCode),
               (GuideIcon.SUB1,         _playerSkillNames[0], CanAcceptSub1, new AcceptContextInput( AcceptSub1 ), 0.0f, hashCode),
               (GuideIcon.SUB2,         _playerSkillNames[1], CanAcceptSub2, new AcceptContextInput( AcceptSub2 ), 0.0f, hashCode),
               (GuideIcon.SUB3,         _playerSkillNames[2], CanAcceptSub3, new AcceptContextInput( AcceptSub3 ), 0.0f, hashCode),
               (GuideIcon.SUB4,         _playerSkillNames[3], CanAcceptSub4, new AcceptContextInput( AcceptSub4 ), 0.0f, hashCode)
            );
        }

        protected void RefreshTargetCharacter( bool isFirstRefresh, Character designatedTarget = null )
        {
            var actionRangeCtrl = _plOwner.BattleLogic.ActionRangeCtrl;
            const bool isMoving = false;    // すべての通常攻撃は移動を伴わない
            actionRangeCtrl.RefreshTargetableRange( TargetingMode.NORMAL_ATTACK, isFirstRefresh, isMoving, -1, -1 );
            Debug.Assert( 0 < actionRangeCtrl.ActionableTileData.RefAttackTargetTileIndicies.Count, "攻撃対象が存在しない状態で攻撃対象の更新処理が呼び出されました。" );

            var targetingContext = BuildTargetingContext();
            List<CharacterKey> attackTargetCharaKeys = null;
            NormalAttackTargetingRange.RefreshFocusTarget( targetingContext, isMoving, ref attackTargetCharaKeys, ref _targetCharacter );

            TargetingPreviewHelper.RefreshPredictionGauges( targetingContext, attackTargetCharaKeys, _targetCharacter );
        }

        private TargetingRangeContext BuildTargetingContext()
        {
            return new TargetingRangeContext { BtlRtnCtrl = _btlRtnCtrl, Presenter = _presenter, Owner = _plOwner, StageCtrl = _stageCtrl, DefencePlanner = _defencePlanner };
        }

        /// <summary>
        /// 操作対象のプレイヤーを設定します
        /// </summary>
        protected override void AdaptSelectPlayer()
        {
            // グリッドカーソルで選択中のプレイヤーを取得
            var selectCharacter = _btlRtnCtrl.BtlCharaCdr.GetSelectCharacter();
            _plOwner            = _btlRtnCtrl.BtlCharaCdr.GetPlayer( selectCharacter.GetCharacterKey() );
            NullCheck.AssertNotNull( _plOwner, nameof( _plOwner ) );
        }

        protected override void OnActivated()
        {
            base.OnActivated();

            // パラメータビューにキャラクターを割り当て
            var layerMaskIndex = BattleRoutinePresenter.GetLayerMaskIndexFromWinType( ParameterWindowType.Left );
            _presenter.CharaParamView( ParameterWindowType.Left ).AssignCharacter( _plOwner, layerMaskIndex );

            if( _isWaitingForKillConfirmResult )
            {
                _isWaitingForKillConfirmResult = false;
                var confirmState = GetChildren<PlConfirmKillReservedTargetState>( ( int ) TransitTag.CONFIRM_KILL_RESERVED_TARGET );
                if( confirmState != null && confirmState.Confirmed )
                {
                    ExecuteAttack();
                }
            }
            else if( _isWaitingForCancelReservationConfirmResult )
            {
                _isWaitingForCancelReservationConfirmResult = false;
                var confirmState = GetChildren<PlConfirmCancelReservationState>( ( int ) TransitTag.CONFIRM_CANCEL_RESERVATION );
                if( confirmState != null && confirmState.Confirmed )
                {
                    ExecuteAttack();
                }
            }
        }

        /// <summary>
        /// 対象が他キャラクターの攻撃予約対象であり、かつこの攻撃で倒してしまうかを判定します。
        /// </summary>
        protected bool IsLethalToReservedTarget( Character target )
        {
            if( target == null || target.GetStatusRef.characterTag != CHARACTER_TAG.ENEMY ) { return false; }
            if( !_reservationQueue.HasReservationTargeting( target.GetCharacterKey() ) ) { return false; }

            return target.GetStatusRef.CurHP + target.BattleParams.TmpParam.TotalExpectedHpChange <= 0;
        }

        /// <summary>
        /// 攻撃を実際に実行します（致死確認が不要な場合、または確認でYESが選ばれた場合に呼ばれます）
        /// </summary>
        private void ExecuteAttack()
        {
            // 攻撃の実行が確定した時点で移動前へは戻せなくなるため、演出の完了(FinalizeCommand)を待たずに行動履歴をクリアする
            // (暫定移動の表示が攻撃演出中も残り続けないようにするため)
            _plOwner.ClearCommandHistory();

            _plOwner.BattleLogic.ConsumeSkillGauge();  // キャラクターのスキルゲージを消費
            _plOwner.BattleLogic.ActionRangeCtrl.ActionableRangeRdr.ClearTileMeshesByType( TileMapType.ATTACKABLE | TileMapType.TARGETABLE | TileMapType.QUEUED );

            FinalizeTargetSelection( ParameterWindowType.Left, false );                   // カメラズームの解除は攻撃シーケンス側で行う
            UnregisterInputCodes( Hash.GetStableHash( GetType().Name ) );                 // 現在の入力コードを登録解除

            RegisterSelfBuffIfNeeded();
            _defencePlanner.Commit();

            _sequenceFcd.RegistAttack( _plOwner, _targetCharacter );          // 攻撃シーケンスの開始

            _phase = PlAttackPhase.PL_ATTACK_EXECUTE;
        }

        /// <summary>
        /// 方向入力の受付可否を判定します
        /// </summary>
        /// <returns>方向入力の受付可否</returns>
        protected override bool CanAcceptDirection()
        {
            if( !CanAcceptDefault() ) { return false; }
            // 攻撃対象選択フェーズでない場合は不可
            if( PlAttackPhase.PL_ATTACK_SELECT_GRID != _phase ) { return false; }
            // 攻撃可能な標的数が1より大きくなければ不可
            if( _plOwner.BattleLogic.ActionRangeCtrl.ActionableTileData.RefAttackTargetTileIndicies.Count <= 1 ) { return false; }

            return true;
        }

        /// <summary>
        /// 決定入力の受付可否を判定します
        /// </summary>
        /// <returns>決定入力の受付可否</returns>
        protected override bool CanAcceptConfirm()
        {
            if( !CanAcceptDefault() ) { return false; }
            // 攻撃対象選択フェーズでない場合は不可
            if( PlAttackPhase.PL_ATTACK_SELECT_GRID != _phase ) { return false; }

            return true;
        }

        /// <summary>
        /// キャンセル入力の受付可否を判定します
        /// </summary>
        /// <returns>キャンセル入力の受付可否</returns>
        protected override bool CanAcceptCancel()
        {
            // Confirmと同一
            return CanAcceptConfirm();
        }

        /// <summary>
        /// PL_ATTACK_SELECT_GRID時のみ、相手のステータス情報を表示可能とします
        /// </summary>
        /// <returns></returns>
        protected override bool CanAcceptInfo()
        {
            if( !CanAcceptDefault() ) { return false; }
            if( PlAttackPhase.PL_ATTACK_SELECT_GRID != _phase ) { return false; }   // 攻撃対象選択フェーズでない場合は終了
            return true;
        }

        protected override bool CanAcceptSub1() => CanAcceptSub( 0 );
        protected override bool CanAcceptSub2() => CanAcceptSub( 1 );
        protected override bool CanAcceptSub3() => CanAcceptSub( 2 );
        protected override bool CanAcceptSub4() => CanAcceptSub( 3 );

        /// <summary>
        /// 方向入力を受け取った際の処理を行います
        /// </summary>
        /// <param name="dir">方向入力</param>
        /// <returns>入力実行の有無</returns>
        protected override bool AcceptDirection( InputContext context )
        {
            // 対象の選び方が通常攻撃と同じスキルと、方向入力の挙動を共通にするため、同じ処理を用いる
            if( NormalAttackTargetingRange.TrySwitchTarget( BuildTargetingContext(), context.Cursor ) )
            {
                // 攻撃対象キャラクターの情報を更新
                RefreshTargetCharacter( false );

                return true;
            }

            return false;
        }

        /// <summary>
        /// 決定入力を受け取った際の処理を行います
        /// </summary>
        /// <param name="isInput">決定入力</param>
        /// <returns>入力実行の有無</returns>
        protected override bool AcceptConfirm( InputContext context )
        {
			if( !base.AcceptConfirm( context ) ) { return false; }

			// 選択したキャラクターが敵である場合は攻撃開始
			if( _targetCharacter != null && _targetCharacter.GetStatusRef.characterTag == CHARACTER_TAG.ENEMY )
            {
                if( IsLethalToReservedTarget( _targetCharacter ) )
                {
                    _isWaitingForKillConfirmResult = true;
                    TransitState( ( int ) TransitTag.CONFIRM_KILL_RESERVED_TARGET );
                    return true;
                }

                // 反撃で倒れることで士気が下がり、他のキャラクターの連携予約が取り消される場合は、確認ダイアログを挟む
                int moraleChange = _defencePlanner.ForecastMoraleChangeByCounter( _plOwner, _targetCharacter );
                var cancelled    = _cooperativeLimiter.GetAttackersCancelledBySkillUse( Array.Empty<ActiveSkillID>(), Array.Empty<CharacterKey>(), moraleChange );
                if( moraleChange < 0 && 0 < cancelled.Count )
                {
                    _isWaitingForCancelReservationConfirmResult = true;
                    SetSendTransitionContext( cancelled.Select( chara => chara.GetStatusRef.Name ).ToArray() );
                    TransitState( ( int ) TransitTag.CONFIRM_CANCEL_RESERVATION );
                    return true;
                }

                ExecuteAttack();

                return true;
            }

            return false;
        }

        protected override bool AcceptCancel( InputContext context )
        {
            if( !base.AcceptCancel( context ) ) { return false; }

            // 攻撃対象キャラクターの向きをリセット
            if( null != _targetCharacter )
            {
                _targetCharacter.ResetRotationOrder();
            }
            // 全てのスキルの使用フラグをOFFにする
            _plOwner.BattleLogic.RevertSkillsToggledOn();

            return true;
        }

        protected override bool AcceptInfo( InputContext context )
        {
            if( !base.AcceptInfo( context ) ) { return false; }

            TransitState( ( int ) TransitTag.CHARACTER_STATUS );

            return false;
        }

        protected override bool AcceptSub1( InputContext context ) => AcceptSub( 0, context );
        protected override bool AcceptSub2( InputContext context ) => AcceptSub( 1, context );
        protected override bool AcceptSub3( InputContext context ) => AcceptSub( 2, context );
        protected override bool AcceptSub4( InputContext context ) => AcceptSub( 3, context );

        private bool CanAcceptSub( int index )
        {
            if( !CanAcceptConfirm() )                   { return false; }
            if( _playerSkillNames[index].Length <= 0 )  { return false; }

            return _plOwner.BattleParams.TmpParam.IsUseableSkill[index];
        }

        private bool AcceptSub( int index, InputContext context )
        {
            if( !AccespuSubs[index]( context ) ) { return false; }

            _plOwner.BattleLogic.ToggleEquipSkill( index );
            // 使用可能スキルの更新
            _plOwner.RefreshUseableSkillFlags( SituationType.OWN_PHASE, UseableSkillScope.COMBAT_MODIFIER );

            // 攻撃側のスキルで予測ダメージと、それに応じて敵が使用する防御スキルが変わるため、更新する
            if( _targetCharacter != null )
            {
                TargetingPreviewHelper.RefreshPredictionGauges( BuildTargetingContext(), new List<CharacterKey> { _targetCharacter.GetCharacterKey() }, _targetCharacter );
            }

            return true;
        }
    }
}