using Frontier.Combat;
using Frontier.Entities;
using Frontier.Sequences;
using Frontier.Stage;
using Frontier.UI;
using System.Collections.Generic;
using System.Linq;
using Zenject;
using static Constants;
using static InputCode;

namespace Frontier.Battle
{
    public class PlSkillActionToTargetState : PlSkillUseStateBase
    {
        private enum TransitTag
        {
            CHARACTER_STATUS = 0,
            USE_SKILL_OPTION  = 1,
            CONFIRM_KILL_RESERVED_TARGET = 2,
            CONFIRM_BLOCK_UNDO_MOVE = 3,
            CONFIRM_CANCEL_RESERVATION = 4,
            CONFIRM_COUNTER_CANCEL_RESERVATION = 5,
        }

        /// <summary>
        /// 対象選択の確定後に行うスキルの使用方法です
        /// </summary>
        private enum SkillUseAction
        {
            EXECUTION = 0,  // 即時実行
            QUEUE,          // 予約
            COOPERATIVE,    // 連携攻撃
        }

        protected enum PlSkillActionPhase : int
        {
            PL_SKILL_ACTION_SELECT_GRID = 0,
            PL_SKILL_ACTION_EXECUTE,
            PL_SKILL_ACTION_END,
        }

        private bool _isWaitingForOptionResult;
        private bool _isWaitingForKillConfirmResult;
        private bool _isWaitingForBlockUndoConfirmResult;
        private bool _isWaitingForCancelReservationConfirmResult;
        private SkillUseAction _pendingSkillUseAction;      // 移動前の位置へ戻せなくなる旨・連携予約が取り消される旨の確認中に保留している使用方法
        private TransitTag _cancelReservationConfirmTag;    // 表示中の、連携予約が取り消される旨の確認の種類
        private bool _isSkillQueued;
        private bool _isCooperativeSkill;
        private PlSkillActionPhase _phase;

        [Inject] private ProvisionalMoveOriginDisplay _provisionalOriginDisplay = null;
        [Inject] private AttackForecastLineDisplay _attackForecastDisplay = null;

        private SequenceFacade _sequenceFcd                     = null;
        private SkillTargetSelector _targetSelector             = null;
        private CooperativeBlinkController _blinkController     = null;
        private CooperativeCandidateFinder _candidateFinder     = null;
        private MoraleCooperativeLimiter _cooperativeLimiter    = null;

        [Inject] public PlSkillActionToTargetState( BattleRoutineController btlRtnCtrl, SequenceFacade sequenceFcd, SkillActionReservationQueue reservationQueue, MoraleCooperativeLimiter cooperativeLimiter )
        {
            _btlRtnCtrl       = btlRtnCtrl;
            _sequenceFcd      = sequenceFcd;
            _reservationQueue = reservationQueue;
            _cooperativeLimiter = cooperativeLimiter;

            _targetSelector   = new SkillTargetSelector();
            _blinkController  = new CooperativeBlinkController( reservationQueue, btlRtnCtrl, cooperativeLimiter );
            _candidateFinder  = new CooperativeCandidateFinder( reservationQueue, btlRtnCtrl );
        }

        /// <summary>
        /// 初期化します
        /// MEMO : 攻撃範囲は、使用するスキルに合わせてここで設定し直します。
        ///        前StateのPlSelectSkillStateが保持している範囲データは「カーソル位置のスキル」のプレビュー用であり、
        ///        カーソルが自己バフ等の範囲を持たないスキルや、使用しない別の攻撃スキルを指したまま決定された場合には、
        ///        使用するスキルの範囲と一致しない(空の場合もある)ため、流用しないこと
        /// </summary>
        public override void Init( object context )
        {
            base.Init( context );

            _isWaitingForOptionResult      = false;
            _isWaitingForKillConfirmResult = false;
            _isWaitingForBlockUndoConfirmResult = false;
            _isWaitingForCancelReservationConfirmResult = false;
            _isSkillQueued            = false;
            _isCooperativeSkill       = false;

            // 使用するスキルの攻撃範囲を設定する(前Stateのプレビュー用の範囲データは流用しない)
            _plOwner.BattleLogic.ActionRangeCtrl.SetupAttackableRangeData( _plOwner.BattleParams.TmpParam.CurrentTileIndex, _useSkillID );

            _targetSelector.Init( ActiveSkillsData.data[( int ) _useSkillID], BuildTargetingContext() );

            _phase = PlSkillActionPhase.PL_SKILL_ACTION_SELECT_GRID;
            _blinkController.Refresh( _targetSelector.AttackTargetCharaKeys, _useSkillID );

            // 移動を伴うスキルの対象選択中は、どこが他の暫定移動中のキャラクターの移動前のタイルなのかが分かるよう、
            // 操作中のキャラクター以外の全員分を表示する
            if( _targetSelector.IsMovingSkill )
            {
                _provisionalOriginDisplay.ShowAllExcept( _plOwner );
            }
        }

        public override bool Update()
        {
            // 対象選択中のみ、対象の有無に応じて右側(攻撃対象)のパラメータウィンドウを更新する
            // (実行確定後も毎フレーム更新すると、シーケンス終了後に閉じたウィンドウが再表示されてしまうため)
            if( PlSkillActionPhase.PL_SKILL_ACTION_SELECT_GRID == _phase )
            {
                // MEMO : 対象がスキルの使用者自身である場合(回復等)も、対象が誰であるかを示すため右側のウィンドウに表示する。
                //        同じキャラクターを左右のウィンドウに同時に表示出来るよう、CharacterCameraが描画の間だけレイヤーを切り替えている
                bool isActiveRightParameterView = ( _targetSelector.TargetCharacter != null );
                _presenter.CharaParamView( ParameterWindowType.Right ).SetActive( isActiveRightParameterView );
                if( isActiveRightParameterView )
                {
                    var layerMaskIndex = BattleRoutinePresenter.GetLayerMaskIndexFromWinType( ParameterWindowType.Right );
                    _presenter.CharaParamView( ParameterWindowType.Right ).AssignCharacter( _targetSelector.TargetCharacter, layerMaskIndex );
                }
            }

            if( base.Update() ) { return true; }

            switch( _phase )
            {
                case PlSkillActionPhase.PL_SKILL_ACTION_SELECT_GRID:
                    break;
                case PlSkillActionPhase.PL_SKILL_ACTION_EXECUTE:
                    _phase = PlSkillActionPhase.PL_SKILL_ACTION_END;
                    break;
                case PlSkillActionPhase.PL_SKILL_ACTION_END:
                    // スキルのシーケンスが終了したため、攻撃対象のパラメータウィンドウを閉じる
                    // (スキルを使用したプレイヤー側(左)は、続くコマンド選択でも表示するため閉じない)
                    CloseParameterWindow( ParameterWindowType.Right );
                    // 連携攻撃の場合、行動終了の確定は CooperativeSkillSequence.End() で参加キャラクター全員分まとめて行う
                    if( !_isCooperativeSkill ) { _plOwner.FinalizeCommand( COMMAND_TAG.SKILL ); }
                    Back();
                    return true;
                default:
                    break;
            }

            return false;
        }

        public override object ExitState()
        {
            _blinkController.StopAll();
            _defencePlanner.Clear();
            _presenter.SetCooperativeSurchargePreview( null );
            CleanupTargetSelectionState( _plOwner, _targetSelector.TargetCharacter );
            _provisionalOriginDisplay.Clear();
            _attackForecastDisplay.Clear();
            _presenter.TileHeightView.SetTargetTile( -1 );

            if( _isSkillQueued )
            {
                _plOwner.BattleLogic.ActionRangeCtrl.DrawTargetableRangeAsQueued( _plOwner.GetActiveGhostTileIndex() );
            }
            else if( !IsOwnerDefeated )
            {
                _plOwner.SetGhostActive( false );
                _plOwner.BattleLogic.ActionRangeCtrl.ClearMoveDirectionArrows();    // 着地先と併せて示していた移動経路の矢印も消去する
            }

            return base.ExitState();
        }

        /// <summary>
        /// このステートを中断して子ステート(ステータス表示、確認ダイアログ)へ遷移する際、
        /// 攻撃予告線を一時的に非表示にします(戻ってきた際にOnActivatedで表示し直します)。
        /// 使用方法の選択(即時実行・予約等)へ遷移する場合は、選んだ着地先が攻撃される可能性を見ながら使用方法を決められるよう、表示したままとします。
        /// </summary>
        public override object PauseState()
        {
            if( !_isWaitingForOptionResult )
            {
                _attackForecastDisplay.Clear();
            }

            return base.PauseState();
        }

        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            _inputFcd.RegisterInputCodes(
                GridCursorInputCode.Create( "SELECT\nTILE", CanAcceptDirection, AcceptDirection, hashCode ),
                (GuideIcon.CONFIRM,     "CONFIRM", CanAcceptConfirm, new AcceptContextInput( AcceptConfirm ), 0.0f, hashCode),
                (GuideIcon.CANCEL,      "BACK", CanAcceptCancel, new AcceptContextInput( AcceptCancel ), 0.0f, hashCode),
                (GuideIcon.INFO,        "STATUS", CanAcceptInfo, new AcceptContextInput( AcceptInfo ), 0.0f, hashCode),
                (new GuideIcon[] { GuideIcon.SUB1, GuideIcon.SUB2 }, "CHANGE\nCHARACTER", new EnableCallback[] { CanAcceptSub1, CanAcceptSub2 }, new IAcceptInputBase[] { new AcceptContextInput( AcceptSub1 ), new AcceptContextInput( AcceptSub2 ) }, 0.0f, hashCode),
                (new GuideIcon[] { GuideIcon.SUB3, GuideIcon.SUB4 }, "ADJUST\nPOWER",    new EnableCallback[] { CanAcceptSub3, CanAcceptSub4 }, new IAcceptInputBase[] { new AcceptContextInput( AcceptSub3 ), new AcceptContextInput( AcceptSub4 ) }, 0.0f, hashCode)
            );
        }

        protected override void OnActivated()
        {
            base.OnActivated();

            var layerMaskIndex = BattleRoutinePresenter.GetLayerMaskIndexFromWinType( ParameterWindowType.Left );
            _presenter.CharaParamView( ParameterWindowType.Left ).AssignCharacter( _plOwner, layerMaskIndex );

            if( _isWaitingForOptionResult )
            {
                _isWaitingForOptionResult = false;
                var optionState = GetChildren<PlSkillUseOptionState>( ( int ) TransitTag.USE_SKILL_OPTION );

                // 連携系の選択肢(連携・連携予約)が選ばれなかった場合(単独実行・キャンセル)は、
                // 合計ダメージの表示を自身の攻撃のみのものへ戻し、上乗せ分のゲージの表示も止める
                // (連携系の場合は、確認ダイアログを挟む間も表示を残し、実際の実行・予約の時点で戻す)
                if( !IsCooperativeOption( optionState?.SelectedOption ?? USE_SKILL_OPTION_TAG.NONE ) )
                {
                    RevertCooperativeTotalDamagePreview();
                    _presenter.SetCooperativeSurchargePreview( null );
                }

                switch( optionState?.SelectedOption )
                {
                    case USE_SKILL_OPTION_TAG.EXECUTION:
                        RequestSkillUse( SkillUseAction.EXECUTION );
                        break;

                    case USE_SKILL_OPTION_TAG.QUEUE:
                        RequestSkillUse( SkillUseAction.QUEUE );
                        break;

                    case USE_SKILL_OPTION_TAG.COOPERATIVE:
                        RequestSkillUse( SkillUseAction.COOPERATIVE );
                        break;

                    // PlSkillUseOptionStateの選択をキャンセルされた場合
                    default:
                        _plOwner.BattleLogic.ActionRangeCtrl.ReDrawAttackableRange();
                        _blinkController.Refresh( _targetSelector.AttackTargetCharaKeys, _useSkillID );
                        break;
                }
            }
            else if( _isWaitingForBlockUndoConfirmResult )
            {
                _isWaitingForBlockUndoConfirmResult = false;
                var confirmState = GetChildren<PlConfirmBlockUndoMoveState>( ( int ) TransitTag.CONFIRM_BLOCK_UNDO_MOVE );
                if( confirmState != null && confirmState.Confirmed )
                {
                    PerformSkillUseWithCancelConfirm( _pendingSkillUseAction );
                }
                else
                {
                    ReturnToTargetSelection();
                }
            }
            else if( _isWaitingForCancelReservationConfirmResult )
            {
                _isWaitingForCancelReservationConfirmResult = false;
                var confirmState = GetChildren<PlConfirmCancelReservationState>( ( int ) _cancelReservationConfirmTag );
                if( confirmState != null && confirmState.Confirmed )
                {
                    PerformSkillUse( _pendingSkillUseAction );
                }
                else
                {
                    ReturnToTargetSelection();
                }
            }
            else if( _isWaitingForKillConfirmResult )
            {
                _isWaitingForKillConfirmResult = false;
                var confirmState = GetChildren<PlConfirmKillReservedTargetState>( ( int ) TransitTag.CONFIRM_KILL_RESERVED_TARGET );
                if( confirmState != null && confirmState.Confirmed )
                {
                    ExecuteSkill();
                }
            }

            // 新規開始・中断からの再開いずれの場合も、移動を伴うスキルの着地先に対する攻撃予告線を表示する
            // (上記でスキルの使用が確定した場合は消去される)
            RefreshLandingTileDisplay();
        }

        protected override bool CanAcceptDefault()
        {
            if( _phase != PlSkillActionPhase.PL_SKILL_ACTION_SELECT_GRID ) { return false; }
            return base.CanAcceptDefault();
        }

        protected override bool CanAcceptDirection() => CanAcceptDefault();

        protected override bool CanAcceptConfirm()
        {
            if( _phase != PlSkillActionPhase.PL_SKILL_ACTION_SELECT_GRID ) { return false; }
            // 移動を伴うスキルは、攻撃対象が存在しなくても着地先が定まっていれば実行可能とする
            return _targetSelector.HasTarget || 0 <= GetMovingSkillLandingTileIndex();
        }

        protected override bool CanAcceptCancel() => _phase == PlSkillActionPhase.PL_SKILL_ACTION_SELECT_GRID;

        protected override bool CanAcceptInfo()
        {
            if( !CanAcceptDefault() ) { return false; }

            var selectCharacter = _btlRtnCtrl.BtlCharaCdr.GetSelectCharacter();
            if( selectCharacter == null || selectCharacter == _plOwner ) { return false; }

            return true;
        }

        // 切り替え先となる候補の数で判定する(通常攻撃と同じ選び方では、攻撃対象の一覧はフォーカス中の1体のみとなるため)
        protected override bool CanAcceptSub1() { return _phase == PlSkillActionPhase.PL_SKILL_ACTION_SELECT_GRID && 1 < _plOwner.BattleLogic.ActionRangeCtrl.ActionableTileData.RefAttackTargetTileIndicies.Count; }
        protected override bool CanAcceptSub2() { return CanAcceptSub1(); }

        protected override bool CanAcceptSub3() => _phase == PlSkillActionPhase.PL_SKILL_ACTION_SELECT_GRID && _targetSelector.IsAdjustableRange && 1 < _targetSelector.CurrentRange;
        protected override bool CanAcceptSub4() => _phase == PlSkillActionPhase.PL_SKILL_ACTION_SELECT_GRID && _targetSelector.IsAdjustableRange && _targetSelector.CurrentRange < _targetSelector.MaxRange;

        protected override bool AcceptDirection( InputContext context )
        {
            // 入力そのままの方向を渡す。カメラの角度による変換が必要か(ステージ上の向きとして扱うか)は、対象の選び方ごとに異なるため、
            // 各TargetingRange側で行う(通常攻撃と同じ選び方では、通常攻撃と同様に変換せずに候補を切り替える)
            if( Direction.NONE == context.Cursor ) { return false; }

            _targetSelector.AcceptDirection( context.Cursor, BuildTargetingContext() );
            _blinkController.Refresh( _targetSelector.AttackTargetCharaKeys, _useSkillID );
            RefreshLandingTileDisplay();

            return true;
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !base.AcceptConfirm( context ) ) { return false; }

            if( ActiveSkillsData.data[( int ) _useSkillID].IsCooperative )
            {
                // 連携・連携予約はスキル本来のコストに上乗せ分(CooperativeSkillRules.GetSurcharge)が必要となるため、
                // 既に連携の対象となっている敵に対しても、上乗せ分の不要な単独実行(EXECUTION)を選べるようにする
                var cooperativeAttackers = _candidateFinder.GetCooperativeAttackers( _targetSelector.AttackTargetCharaKeys );
                var options = ( cooperativeAttackers.Count > 0 )
                    ? new List<USE_SKILL_OPTION_TAG> { USE_SKILL_OPTION_TAG.COOPERATIVE, USE_SKILL_OPTION_TAG.EXECUTION, USE_SKILL_OPTION_TAG.QUEUE }
                    : new List<USE_SKILL_OPTION_TAG> { USE_SKILL_OPTION_TAG.EXECUTION,   USE_SKILL_OPTION_TAG.QUEUE };

                // 上乗せ分のゲージが足りない場合や、連携の人数が上限に達している場合、連携・連携予約は選択不可(グレー表示)とする
                var disabledOptions = new List<USE_SKILL_OPTION_TAG>();
                if( !_plOwner.CanAffordCooperativeSurcharge() || !_cooperativeLimiter.CanJoin( _targetSelector.AttackTargetCharaKeys ) )
                {
                    disabledOptions.Add( USE_SKILL_OPTION_TAG.COOPERATIVE );
                    disabledOptions.Add( USE_SKILL_OPTION_TAG.QUEUE );
                }

                // 選択した攻撃範囲以外のタイル描画を全てクリアする
                _plOwner.BattleLogic.ActionRangeCtrl.ActionableRangeRdr.ClearTileMeshesByType( TileMapType.MOVEABLE | TileMapType.ATTACKABLE );

                SetSendTransitionContext( new SkillUseOptionContext( options, cooperativeAttackers, disabledOptions, OnUseSkillOptionCursorChanged ) );
                _isWaitingForOptionResult = true;
                TransitState( ( int ) TransitTag.USE_SKILL_OPTION );
            }
            else
            {
                RequestSkillUse( SkillUseAction.EXECUTION );
            }

            return true;
        }

        protected override bool AcceptCancel( InputContext context )
        {
            if( !base.AcceptCancel( context ) ) { return false; }

            _targetSelector.TargetCharacter?.ResetRotationOrder();
            // 対象へ向き直った結果、斜めを向いたままにならないよう、縦軸・横軸に沿う向きへ向き直らせる
            // (斜めを向いたままでは、向きによって対象範囲が決まる直線状のスキル等を正しく使用出来ないため)
            _plOwner.OrderRotateToNearestAxis();

            return true;
        }

        protected override bool AcceptInfo( InputContext context )
        {
            if( !base.AcceptInfo( context ) ) { return false; }

            SetSendTransitionContext( _btlRtnCtrl.BtlCharaCdr.GetTargetCharacter() );
            TransitState( ( int ) TransitTag.CHARACTER_STATUS );

            return true;
        }

        protected override bool AcceptSub1( InputContext context )
        {
            if( !base.AcceptSub1( context ) ) { return false; }
            SwitchFocusedTarget( Direction.LEFT );
            return true;
        }

        protected override bool AcceptSub2( InputContext context )
        {
            if( !base.AcceptSub2( context ) ) { return false; }
            SwitchFocusedTarget( Direction.RIGHT );
            return true;
        }

        protected override bool AcceptSub3( InputContext context )
        {
            if( !base.AcceptSub3( context ) ) { return false; }

            bool adjusted = _targetSelector.TryAdjustRange( -1, BuildTargetingContext() );
            if( adjusted )
            {
                _blinkController.Refresh( _targetSelector.AttackTargetCharaKeys, _useSkillID );
                RefreshLandingTileDisplay();
            }
            return adjusted;
        }

        protected override bool AcceptSub4( InputContext context )
        {
            if( !base.AcceptSub4( context ) ) { return false; }

            bool adjusted = _targetSelector.TryAdjustRange( +1, BuildTargetingContext() );
            if( adjusted )
            {
                _blinkController.Refresh( _targetSelector.AttackTargetCharaKeys, _useSkillID );
                RefreshLandingTileDisplay();
            }
            return adjusted;
        }

        private void SwitchFocusedTarget( Direction dir )
        {
            if( _stageCtrl.OperateTargetSelect( dir ) )
            {
                _targetSelector.UpdateFocusedTarget( _btlRtnCtrl.BtlCharaCdr.GetTargetCharacter(), BuildTargetingContext() );
                TargetingPreviewHelper.RefreshPredictionGauges( BuildTargetingContext(), _targetSelector.AttackTargetCharaKeys, _targetSelector.TargetCharacter );
                _blinkController.Refresh( _targetSelector.AttackTargetCharaKeys, _useSkillID );    // 攻撃対象が変わると連携可能な味方も変わり得るため
                RefreshLandingTileDisplay();
            }
        }

        /// <summary>
        /// 移動を伴うスキルの着地先に関する表示(攻撃予告線、タイルの高さ)を更新します。
        /// 着地先が変わり得る操作(対象タイルの選択、射程の調整、対象の切り替え)の後に呼び出してください。
        /// </summary>
        private void RefreshLandingTileDisplay()
        {
            RefreshAttackForecastDisplay();

            // 着地先が定まっている間は、グリッドカーソルの対象タイルではなく着地先のタイルの高さを表示する
            int landingTileIndex = ( PlSkillActionPhase.PL_SKILL_ACTION_SELECT_GRID == _phase ) ? GetMovingSkillLandingTileIndex() : -1;
            _presenter.TileHeightView.SetTargetTile( landingTileIndex );
        }

        /// <summary>
        /// 移動を伴うスキルの着地先が定まっている場合、そのタイルを攻撃出来る敵対勢力のキャラクターからの攻撃予告線を表示します。
        /// 移動を伴わないスキルや着地先が定まっていない場合、及び対象の選択を終えた後(スキルの使用が確定した後)は消去します。
        /// 着地先が変わり得る操作(対象タイルの選択、射程の調整、対象の切り替え)の後に呼び出してください。
        /// </summary>
        private void RefreshAttackForecastDisplay()
        {
            int landingTileIndex = GetMovingSkillLandingTileIndex();
            if( PlSkillActionPhase.PL_SKILL_ACTION_SELECT_GRID == _phase && 0 <= landingTileIndex )
            {
                _attackForecastDisplay.Refresh( landingTileIndex, _plOwner.GetCharacterKey() );
            }
            else
            {
                _attackForecastDisplay.Clear();
            }
        }

        /// <summary>
        /// 指定の使用方法でスキルを使用します。
        /// 移動を伴うスキルの着地先が、暫定移動中の他キャラクターの移動前の位置である場合は、
        /// そのキャラクターが移動前の位置へ戻せなくなる旨の確認ダイアログを先に挟みます
        /// (予約の場合も着地先のタイルを予約して塞ぐため、即時実行・連携攻撃と同様に確認の対象とします)。
        /// </summary>
        private void RequestSkillUse( SkillUseAction action )
        {
            int landingTileIndex = GetMovingSkillLandingTileIndex();
            if( 0 <= landingTileIndex )
            {
                var blockedNames = CollectUndoBlockedCharacterNames( new int[] { landingTileIndex }, new Player[] { _plOwner } );
                if( 0 < blockedNames.Count )
                {
                    _pendingSkillUseAction              = action;
                    _isWaitingForBlockUndoConfirmResult = true;
                    SetSendTransitionContext( blockedNames.ToArray() );
                    TransitState( ( int ) TransitTag.CONFIRM_BLOCK_UNDO_MOVE );
                    return;
                }
            }

            PerformSkillUseWithCancelConfirm( action );
        }

        /// <summary>
        /// 確認ダイアログでNOが選ばれた場合に、対象の選択へ戻ります
        /// </summary>
        private void ReturnToTargetSelection()
        {
            // 連携攻撃の確認画面で表示していた合計ダメージ・上乗せ分のゲージを、自身の攻撃のみのものへ戻す
            RevertCooperativeTotalDamagePreview();
            _presenter.SetCooperativeSurchargePreview( null );

            // 使用方法の選択(PlSkillUseOptionState)を経由していた場合は、その際に消去したタイル描画を、選択をキャンセルされた場合と同様に戻す
            if( ActiveSkillsData.data[( int ) _useSkillID].IsCooperative )
            {
                _plOwner.BattleLogic.ActionRangeCtrl.ReDrawAttackableRange();
                _blinkController.Refresh( _targetSelector.AttackTargetCharaKeys, _useSkillID );
            }
        }

        /// <summary>
        /// スキルの使用で士気が下がり、他のキャラクターの連携予約が取り消される場合は、確認ダイアログを挟んでからスキルを使用します。
        /// 予約の場合は、その時点では士気を消費しないため確認の対象としません
        /// </summary>
        private void PerformSkillUseWithCancelConfirm( SkillUseAction action )
        {
            if( SkillUseAction.QUEUE != action )
            {
                var executing = ( SkillUseAction.COOPERATIVE == action )
                    ? _candidateFinder.GetCooperativeReservations( _targetSelector.AttackTargetCharaKeys )
                    : new List<SkillActionReservationData>();
                // 反撃で倒れることによる士気の低下も加味する(連携攻撃に対しては反撃されない)
                int counterMoraleChange = ( SkillUseAction.EXECUTION == action ) ? _defencePlanner.ForecastMoraleChangeByCounter( _plOwner, _targetSelector.TargetCharacter ) : 0;
                var cancelled = _cooperativeLimiter.GetAttackersCancelledBySkillUse(
                    executing.Select( data => data.UseSkillID ).Append( _useSkillID ),
                    executing.Select( data => data.AttackerKey ).ToList(),
                    counterMoraleChange );
                if( 0 < cancelled.Count )
                {
                    _pendingSkillUseAction                      = action;
                    _isWaitingForCancelReservationConfirmResult = true;
                    SetSendTransitionContext( cancelled.Select( chara => chara.GetStatusRef.Name ).ToArray() );
                    _cancelReservationConfirmTag = ( counterMoraleChange < 0 ) ? TransitTag.CONFIRM_COUNTER_CANCEL_RESERVATION : TransitTag.CONFIRM_CANCEL_RESERVATION;
                    TransitState( ( int ) _cancelReservationConfirmTag );
                    return;
                }
            }

            PerformSkillUse( action );
        }

        /// <summary>
        /// 指定の使用方法でスキルを使用します(確認が不要な場合、または確認でYESが選ばれた場合に呼ばれます)
        /// </summary>
        private void PerformSkillUse( SkillUseAction action )
        {
            switch( action )
            {
                case SkillUseAction.EXECUTION:
                    TryExecuteSkillWithKillConfirm();
                    break;

                case SkillUseAction.QUEUE:
                    _isSkillQueued = true;
                    EnqueueSkillAction();
                    RevertCooperativeTotalDamagePreview();  // 予約した時点で、連携の合計ダメージの表示を戻す(予約データは表示値でなく都度算出した値を保持する)
                    CleanupEnqueuedAction();
                    Back();
                    break;

                case SkillUseAction.COOPERATIVE:
                    ExecuteCooperativeSkill();
                    break;
            }
        }

        /// <summary>
        /// 移動を伴うスキルの着地先のタイルを取得します。移動を伴わないスキルや、着地先が定まっていない場合は-1を返します。
        /// </summary>
        private int GetMovingSkillLandingTileIndex()
        {
            if( !_targetSelector.IsMovingSkill ) { return -1; }

            return _plOwner.GetActiveGhostTileIndex();
        }

        /// <summary>
        /// 対象が他キャラクターの攻撃予約対象であり、かつこの攻撃で倒してしまう場合は確認ダイアログを挟みます。
        /// 該当しない場合はそのままスキルを実行します。
        /// </summary>
        private void TryExecuteSkillWithKillConfirm()
        {
            if( IsLethalToReservedTarget( _targetSelector.TargetCharacter ) )
            {
                _isWaitingForKillConfirmResult = true;
                TransitState( ( int ) TransitTag.CONFIRM_KILL_RESERVED_TARGET );
                return;
            }

            ExecuteSkill();
        }

        private bool IsLethalToReservedTarget( Character target )
        {
            if( target == null || target.GetStatusRef.characterTag != CHARACTER_TAG.ENEMY ) { return false; }
            if( !_reservationQueue.HasReservationTargeting( target.GetCharacterKey() ) ) { return false; }

            return target.GetStatusRef.CurHP + target.BattleParams.TmpParam.TotalExpectedHpChange <= 0;
        }

        private void ExecuteSkill()
        {
            // 範囲の一部を選ぶスキル(TargetingMode.PART_OF_RANGE)は、グリッドカーソルの位置が範囲の中心となる(PartOfRangeTargetingRange参照)。
            // 火球等、範囲の中心を用いるスキルのため、カーソルを動かす処理の前に取得しておく
            int centerTileIndex = ( TargetingMode.PART_OF_RANGE == _targetSelector.TargetingMode ) ? _stageCtrl.GetCurrentGridIndex() : -1;

            CommitSkillUse();

            ClearRangeDisplayOnExecution();

            FinalizeTargetSelection( ParameterWindowType.Left );

            RegisterSelfBuffIfNeeded();
            _defencePlanner.Commit();

            _sequenceFcd.RegistSkillAction( _plOwner, _targetSelector.TargetCharacter, _useSkillID, _targetSelector.AttackTargetCharaKeys, centerTileIndex );

            _phase = PlSkillActionPhase.PL_SKILL_ACTION_EXECUTE;
        }

        /// <summary>
        /// 実行が決まった時点で、範囲の表示と、移動を伴うスキルの経路の表示(矢印・点の軌跡)を消去します。
        /// 経路の表示は、移動の開始(MovingSkillActionBase.StartAction)を待たずに消去します(演出の開始までの間、表示が残らないようにするため)
        /// </summary>
        private void ClearRangeDisplayOnExecution()
        {
            var actionRangeCtrl = _plOwner.BattleLogic.ActionRangeCtrl;
            actionRangeCtrl.ActionableRangeRdr.ClearTileMeshesByType( TileMapType.ATTACKABLE | TileMapType.TARGETABLE | TileMapType.QUEUED );
            actionRangeCtrl.ClearMoveDirectionArrows();
        }

        private void EnqueueSkillAction()
        {
            // 予約した攻撃は連携として実行され得るため、敵の防御スキルを含めない値を保持する(実行時に選択し直す)
            _defencePlanner.Clear();

            _plOwner.BattleParams.TmpParam.AssignExpectedHpChange( out int attackerHpChange, out int attackerTotalHpChange );

            var focusedTargetKey = _targetSelector.TargetCharacter?.GetCharacterKey() ?? CharacterKey.Invalid;

            // 攻撃対象全員分の予測ダメージを、フォーカス中かどうかに関わらず算出して保持する
            var targetHpChangeMap      = new Dictionary<CharacterKey, int>();
            var targetTotalHpChangeMap = new Dictionary<CharacterKey, int>();
            foreach( var targetKey in _targetSelector.AttackTargetCharaKeys )
            {
                var target = _btlRtnCtrl.BtlCharaCdr.GetCharacter( targetKey );
                if( target == null ) { continue; }

                var ( single, total ) = _btlRtnCtrl.BtlCharaCdr.CalculateExpectedHpChange( _plOwner, target );
                targetHpChangeMap[targetKey]      = single;
                targetTotalHpChangeMap[targetKey] = total;
            }

            var data = new SkillActionReservationData(
                _plOwner.GetCharacterKey(),
                _plOwner.BattleParams.TmpParam.CurrentTileIndex,
                _plOwner.BattleParams.TmpParam.IsSkillsToggledON,
                _plOwner.BattleParams.TmpParam.SkillGaugeConsumption,
                _useSkillID,
                _targetSelector.TargetingMode,
                _targetSelector.CurrentRange,
                _targetSelector.MaxRange,
                _targetSelector.IsAdjustableRange,
                _targetSelector.IsMovingSkill,
                _targetSelector.AttackTargetCharaKeys,
                focusedTargetKey,
                attackerHpChange,
                attackerTotalHpChange,
                targetHpChangeMap,
                targetTotalHpChangeMap,
                _plOwner.GetActiveGhostTileIndex()
            );

            _reservationQueue.Enqueue( data );

            // 以降、上乗せ分を確保している表示は予約データから行う(BattleRoutinePresenter.GetSkillUsePlan)
            _presenter.SetCooperativeSurchargePreview( null );
        }

        /// <summary>
        /// 使用方法の選択肢が、連携系(連携・連携予約)のものかを返します。
        /// 連携系の選択肢には、連携としての上乗せ分(CooperativeSkillRules.GetSurcharge)が掛かり、
        /// 既に予約されている敵に対しては、その予約と合わせた合計ダメージで攻撃することになります
        /// (連携予約も、ターン終了時の一括実行で攻撃対象の重なる予約同士が連携として実行されるため)。
        /// </summary>
        private static bool IsCooperativeOption( USE_SKILL_OPTION_TAG option )
        {
            return USE_SKILL_OPTION_TAG.COOPERATIVE == option || USE_SKILL_OPTION_TAG.QUEUE == option;
        }

        /// <summary>
        /// 使用方法の選択(PlSkillUseOptionState)のカーソルが指す選択肢が変わった際に呼ばれます(選択の開始時も含む)。
        /// 連携・連携予約を指している間は、上乗せ分のゲージを別の色で点滅させ、既に予約している味方と合わせた合計ダメージを表示します。
        /// </summary>
        private void OnUseSkillOptionCursorChanged( USE_SKILL_OPTION_TAG option )
        {
            // 人数の上限により選べない場合は、実際には起こり得ない結果となるため表示しない
            bool isCooperative = IsCooperativeOption( option ) && _cooperativeLimiter.CanJoin( _targetSelector.AttackTargetCharaKeys );
            _presenter.SetCooperativeSurchargePreview( isCooperative ? _plOwner : null );

            if( isCooperative ) { ApplyCooperativeTotalDamagePreview(); }
            else { RevertCooperativeTotalDamagePreview(); }
        }

        /// <summary>
        /// 連携攻撃確定前に、参加する全攻撃(自分自身の現在の攻撃 + 各連携攻撃者の予約)を
        /// 対象キャラクターごとに合算し、確認画面でのパラメータ表示(TotalExpectedHpChange)と、頭上のHPゲージの予測ダメージ表示に反映します。
        /// 士気の変動量も、参加者全員分のスキル・連携・合計ダメージによる撃破の合計を、両陣営の士気ゲージに反映します。
        /// 敵が連携に対して使用する防御スキル(ガード等)もここで決め、その効果を含めた値を表示します。
        /// </summary>
        private void ApplyCooperativeTotalDamagePreview()
        {
            var reservations        = _candidateFinder.GetCooperativeReservations( _targetSelector.AttackTargetCharaKeys );
            var defeats             = _btlRtnCtrl.BtlCharaCdr.CreateDefeatMoraleTally();
            var totalDamageByTarget = _defencePlanner.RefreshForCooperative( reservations, _plOwner, _targetSelector.AttackTargetCharaKeys, defeats );
            var skillIDs            = reservations.Select( reservation => reservation.UseSkillID ).Append( _useSkillID ).ToList();

            foreach( var pair in totalDamageByTarget )
            {
                var target = _btlRtnCtrl.BtlCharaCdr.GetCharacter( pair.Key );
                if( target == null ) { continue; }

                int single = target.BattleParams.TmpParam.ExpectedHpChange;
                target.BattleParams.TmpParam.SetExpectedHpChange( single, pair.Value );
                _presenter.SetPredictedDamageOnCharacter( target, -pair.Value );
            }

            _presenter.MoraleView.ShowPredictedChange( _plOwner.GetStatusRef.characterTag, skillIDs, defeats );
        }

        /// <summary>
        /// ApplyCooperativeTotalDamagePreviewによる合計ダメージの表示を、自身の攻撃のみのものへ戻します
        /// </summary>
        private void RevertCooperativeTotalDamagePreview()
        {
            foreach( var reservation in _candidateFinder.GetCooperativeReservations( _targetSelector.AttackTargetCharaKeys ) )
            {
                foreach( var targetKey in reservation.AttackTargetCharaKeys )
                {
                    _btlRtnCtrl.BtlCharaCdr.GetCharacter( targetKey )?.BattleParams.TmpParam.SetExpectedHpChange( 0, 0 );
                }
            }

            _btlRtnCtrl.BtlCharaCdr.ApplyDamageExpect( _plOwner, _targetSelector.TargetCharacter );
            TargetingPreviewHelper.RefreshPredictionGauges( BuildTargetingContext(), _targetSelector.AttackTargetCharaKeys, _targetSelector.TargetCharacter );
        }

        private void ExecuteCooperativeSkill()
        {
            _isCooperativeSkill = true;

            // 確認ダイアログを挟んだ場合等も含め、実行する内容で敵の防御スキルを決め直す(予約を取り出す前に行う)
            _defencePlanner.RefreshForCooperative( _candidateFinder.GetCooperativeReservations( _targetSelector.AttackTargetCharaKeys ), _plOwner, _targetSelector.AttackTargetCharaKeys );

            // 連携攻撃の実行が確定した時点で移動前へは戻せなくなるため、演出の完了を待たずに行動履歴をクリアする
            // (連携攻撃者側は予約時点で既にクリア済み)
            _plOwner.ClearCommandHistory();

            var cooperativeAttackers = _candidateFinder.GetCooperativeAttackers( _targetSelector.AttackTargetCharaKeys );
            var entries = new List<CooperativeSkillEntry>( cooperativeAttackers.Count + 1 );

            foreach( var attacker in cooperativeAttackers )
            {
                if( !_reservationQueue.TryDequeueByAttackerKey( attacker.GetCharacterKey(), out var data ) ) { continue; }

                var target = ReservedSkillActionApplier.Apply( data, attacker, _stageCtrl, _btlRtnCtrl.BtlCharaCdr, isCooperative: true );

                // 行動終了の確定は、連携攻撃が完全に終わったタイミングで参加キャラクター全員分まとめて CooperativeSkillSequence.End() で行う

                entries.Add( _sequenceFcd.CreateCooperativeEntry( data.UseSkillID, attacker, target, new List<CharacterKey>( data.AttackTargetCharaKeys ) ) );
            }

            _plOwner.BattleLogic.ConsumeSkillGaugeForSkill();
            _plOwner.BattleLogic.ConsumeCooperativeSurcharge();
            _presenter.SetCooperativeSurchargePreview( null );
            ClearRangeDisplayOnExecution();
            _targetSelector.TargetCharacter?.BattleLogic.ConsumeSkillGauge();

            FinalizeTargetSelection( ParameterWindowType.Left );

            RegisterSelfBuffIfNeeded();
            _defencePlanner.Commit();

            entries.Add( _sequenceFcd.CreateCooperativeEntry( _useSkillID, _plOwner, _targetSelector.TargetCharacter, _targetSelector.AttackTargetCharaKeys ) );

            _sequenceFcd.RegistCooperativeSkillAction( entries );

            _phase = PlSkillActionPhase.PL_SKILL_ACTION_EXECUTE;
        }

        private void CleanupEnqueuedAction()
        {
            _plOwner.BattleParams.TmpParam.IsSkillQueued = true;
            // 使用ONのスキル(効果・ゲージ消費量)は予約データに保存済みのため、実データからは取り除き、実行時に予約データから適用し直す
            // (予約中に他の戦闘への参加等で実データがリセット・消費されても、予約した内容が失われないようにするため。
            //  予約中のパラメータウィンドウの表示はBattleRoutinePresenter.GetSkillUsePlanが予約データから行う)
            _plOwner.BattleLogic.RevertSkillsToggledOn();
            _plOwner.BattleLogic.ActionRangeCtrl.ActionableRangeRdr.ClearTileMeshesAllType();
            _plOwner.ClearCommandHistory();

            // 移動を伴うスキルの着地予定地を予約し、実行されるまで他キャラクターが留まれないようにする
            // (解除は実際の実行時、DashSlashSA/JumpSlashSA等のEndActionで行われる)
            _stageCtrl.TileDataHdlr().ReserveTile( _plOwner.GetActiveGhostTileIndex() );

            FinalizeTargetSelection( ParameterWindowType.Left );
        }

        private TargetingRangeContext BuildTargetingContext()
        {
            return new TargetingRangeContext
            {
                BtlRtnCtrl   = _btlRtnCtrl,
                Presenter    = _presenter,
                Owner        = _plOwner,
                StageCtrl    = _stageCtrl,
                DefenceScope = EmDefenceSkillSelectState.GetSkillAttackDefenceScope( _useSkillID ),
                DefencePlanner = _defencePlanner,
            };
        }
    }
}
