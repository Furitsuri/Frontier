using System;
using Frontier.StateMachine;
using Zenject;

namespace Frontier.Battle
{
    /// <summary>
    /// ステージクリア判定後、アニマ獲得エフェクトの再生完了・「STAGE CLEAR」演出の開始から、
    /// 演出の終了・CONFIRM入力を経てリザルト画面を表示し、獲得したアニマを味方へ配分するまでの一連の流れを担う専用ステートです。
    /// 通常のフェーズ(Deployment/Player/Enemy/Other)の循環には含めず、BattleRoutineControllerが
    /// ステージクリア判定時にのみ、Treeへ登録せず単体で駆動します。
    /// </summary>
    public class StageClearState : PhaseStateBase
    {
        private enum Phase
        {
            NONE,                // Begin()未呼び出し(通常の戦闘フェーズ中)
            WAIT_ANIMA_REWARD,   // アニマ獲得エフェクト(撃破報酬の球)の再生完了待ち
            WAIT_ANIMA_POPUP,    // アニマ加算ポップアップ("+10"等)の表示終了待ち
            WAIT_ANIM,           // 「STAGE CLEAR」演出の終了待ち
            WAIT_CONFIRM,        // CONFIRM入力待ち(リザルト画面表示への遷移)
            WAIT_RESULT_CONFIRM, // リザルト画面表示中、画面を閉じるCONFIRM入力待ち
            DONE,                // リザルト画面を閉じ終え、シーン遷移可能な状態
        }

        [Inject] private TimeScaleController _timeScaleCtrl = null;

        private BattleRoutinePresenter _presenter = null;
        private Phase _phase;
        // Begin()時点ではまだ最後の撃破報酬(アニマ獲得エフェクト)が到達しておらず加算前の値である
        // 可能性があるため、値そのものではなく取得用のFuncを保持し、実際に表示する直前(AcceptConfirm時)に読み出す。
        private Func<int> _getBattleAnima;
        private Action<int> _distributeAnima;   // 獲得したアニマを味方へ配分する関数
        private int _turnCount;

        /// <summary>
        /// Begin()が呼ばれ、ステージクリア演出のシーケンスが進行中かどうかを取得します。
        /// BattleRoutineControllerはこの値を見て、通常の戦闘フェーズ更新を行うかどうかを判断します。
        /// </summary>
        public bool IsActive => _phase != Phase.NONE;

        /// <summary>
        /// リザルト画面を閉じ終え、シーン遷移してよい状態かどうかを取得します。
        /// BattleRoutineControllerはこの値を見て、LateUpdate()の戻り値(シーン遷移の可否)を決定します。
        /// </summary>
        public bool IsFinished => _phase == Phase.DONE;

        public override void AssignPresenter( PhasePresenterBase presenter )
        {
            _presenter = presenter as BattleRoutinePresenter;
        }

        /// <summary>
        /// このステートを開始します。撃破位置から放出中のアニマ獲得エフェクトが残っている場合は、
        /// その再生が終わるまで「STAGE CLEAR」演出の開始(戦闘中HUDの非表示を含む)を待ちます。
        /// </summary>
        /// <param name="getBattleAnima">リザルト画面表示直前に呼び出す、現在の戦闘中アニマ取得用の関数</param>
        /// <param name="distributeAnima">リザルト画面の表示時に呼び出す、獲得したアニマの総量を味方へ配分する関数</param>
        /// <param name="turnCount">リザルト画面に表示する、クリアまでにかかったターン数</param>
        public void Begin( Func<int> getBattleAnima, Action<int> distributeAnima, int turnCount )
        {
            _getBattleAnima     = getBattleAnima;
            _distributeAnima    = distributeAnima;
            _turnCount          = turnCount;
            _phase              = Phase.WAIT_ANIMA_REWARD;

            // クリア演出中はステージ上のキャラクターを静止させ、頭上のHPゲージも非表示にする
            _presenter.SetHpGaugesActive( false );
            _timeScaleCtrl.SetTimeScale( 0f );

            OnEnter( null );
        }

        /// <summary>
        /// 毎フレーム呼び出してください。アニマ獲得エフェクトの再生完了(数値への反映)と、
        /// それに伴う加算ポップアップの表示終了を待ってから「STAGE CLEAR」演出を開始し、
        /// その終了を監視して終了次第CONFIRM入力の受付へ移行します。
        /// </summary>
        public override bool Update()
        {
            switch( _phase )
            {
                case Phase.WAIT_ANIMA_REWARD:
                    if( !_presenter.IsAnyAnimaRewardEffectPlaying() )
                    {
                        _phase = Phase.WAIT_ANIMA_POPUP;
                    }
                    break;

                case Phase.WAIT_ANIMA_POPUP:
                    if( !_presenter.IsShowingBattleAnimaAddedValue() )
                    {
                        _presenter.StageClearView.StartStageClearAnim();
                        _phase = Phase.WAIT_ANIM;
                    }
                    break;

                case Phase.WAIT_ANIM:
                    if( !_presenter.StageClearView.IsPlayingStageClearAnim() )
                    {
                        _phase = Phase.WAIT_CONFIRM;
                    }
                    break;
            }

            return false;
        }

        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            _inputFcd.RegisterInputCodes(
                ( GuideIcon.CONFIRM, "CONFIRM", CanAcceptConfirm, new AcceptContextInput( AcceptConfirm ), 0.0f, hashCode )
            );
        }

        protected override bool CanAcceptConfirm()
        {
            return _phase == Phase.WAIT_CONFIRM || _phase == Phase.WAIT_RESULT_CONFIRM;
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !AcceptConfirmCore( context ) ) { return false; }

            switch( _phase )
            {
                case Phase.WAIT_CONFIRM:
                    int anima = _getBattleAnima();
                    _distributeAnima( anima );
                    _presenter.StageClearView.ShowStageResult( anima, _turnCount );
                    _phase = Phase.WAIT_RESULT_CONFIRM;
                    break;

                case Phase.WAIT_RESULT_CONFIRM:
                    _presenter.StageClearView.HideStageResult();
                    _phase = Phase.DONE;
                    UnregisterInputCodes( GetInputCodeHash() );
                    break;
            }

            return true;
        }
    }
}
