using Frontier.Combat;
using Frontier.Entities;
using Frontier.Registries;
using Frontier.Stage;
using Frontier.StateMachine;
using Frontier.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Zenject;
using Frontier.Loaders;

namespace Frontier.Battle
{
    public class BattleRoutineController : SubRoutineController
    {
        /*
        [Header( "スキルコントローラオブジェクト" )]
        [SerializeField] private GameObject _skillCtrlObject;
        */

        [Inject] private HierarchyBuilderBase _hierarchyBld         = null;
        [Inject] private PrefabRegistry _prefabReg                  = null;
        [Inject] private CharacterPortraitRegistry _portraitReg     = null;
        [Inject] private Frontier.Entities.Ai.AttackTelegraphPlanner _telegraphPlanner   = null;
        [Inject] private Frontier.Entities.Ai.AttackTelegraphRegistry _telegraphRegistry = null;
        [Inject] private GroundworkRegistry _groundworkReg = null;
        [Inject] private StatusEffectRegistry _statusEffectReg = null;
        [Inject] private MoraleHandler _moraleHdlr = null;
        [Inject] private UserDomain _userDomain = null;

        // NPCの予兆を伴うスキルの予約の判断(AttackTelegraphPlanner)に、1フレームあたりに使う処理時間の予算(ミリ秒)
        private const double TELEGRAPH_PLAN_BUDGET_MS   = 4.0;
        // 現在のフェーズが終了し、次のフェーズへ切り替える前に、NPCの予約の判断を進めている途中であるか
        private bool _isPlanningTelegraphs              = false;

        // 戦闘の組み立て元(地形・キャラクターをどこから読み込むか)
        private IBattleSetupSource _setupSource         = null;

        public void SetSetupSource( IBattleSetupSource setupSource ) { _setupSource = setupSource; }
        private BattlePhaseType _currentPhase           = BattlePhaseType.Deployment;
        // 戦闘中に拾い、「保存する」を選んだアニマの累計値。戦闘開始前から所持していたUserDomain.Animaとは別に、
        // 戦闘中のみ0からカウントし(戦闘開始時にInit()でリセットされる)、ステージクリア時にUserDomain.Animaへ加算する。
        private int _battleAnima                        = 0;
        // 戦闘の結果をUserDomainへ反映済みか(二重に反映しないようにするため)
        private bool _isResultApplied                   = false;
        // クリアまでにかかったターン数。プレイヤーフェーズが1巡するごとに加算する
        // (Deployment→Playerへの最初の移行時点で1になる)。
        private int _turnCount                          = 0;
        private BattleFileLoader _btlFileLoader         = null;
        private BattleCameraController _btlCameraCtrl   = null;
        private BattleCharacterCoordinator _btlCharaCdr = null;
        private BattleRoutinePresenter _presenter       = null;
        private StageController _stgCtrl                = null;
        private Dictionary<BattlePhaseType, PhaseHandlerBase> _phaseHandlers;
        // ステージクリア判定後、「STAGE CLEAR」演出の開始からリザルト画面表示までを一貫して担う専用ステート。
        // 通常のフェーズ循環(_phaseHandlers)には含めず、ここから直接駆動する。
        private StageClearState _stageClearState        = null;
#if UNITY_EDITOR
        private Frontier.DebugTools.Battle.BattleDebugMenuItems _debugMenuItems           = null;   // 戦闘中に使用するデバッグメニューの項目
        private Frontier.DebugTools.Battle.DebugCharacterLabelPresenter _debugLabelPrsnt  = null;   // キャラクター頭上のデバッグ用ラベル
#endif // UNITY_EDITOR

        public BattleCharacterCoordinator BtlCharaCdr => _btlCharaCdr;
        public BattleCameraController GetBtlCameraCtrl => _btlCameraCtrl;
        public StageController StageCtrl => _stgCtrl;
        public BattleFileLoader GetBtlFileLoader => _btlFileLoader;
        public BattleRoutinePresenter BtlPresenter => _presenter;
        public int BattleAnima => _battleAnima;
        public int TurnCount => _turnCount;
        public BattlePhaseType CurrentPhase => _currentPhase;

        /// <summary>
        /// 戦闘中に獲得したアニマを加算し、表示を更新します
        /// </summary>
        public void AddBattleAnima( int amount )
        {
            _battleAnima += amount;
            _presenter.SetBattleAnimaDisplay( _battleAnima );
            _presenter.ShowBattleAnimaAddedValue( amount );
        }

        public IEnumerator Battle()
        {
            yield return null;
        }

        // =========================================================
        // SubRoutineControllerの実装
        // =========================================================
        #region SubRoutineController Implementation

        public override void Setup()
        {
            LazyInject.GetOrCreate( ref _stgCtrl,       () => _hierarchyBld.InstantiateWithDiContainer<StageController>( true ) );
            LazyInject.GetOrCreate( ref _presenter,     () => _hierarchyBld.InstantiateWithDiContainer<BattleRoutinePresenter>( true ) );
            LazyInject.GetOrCreate( ref _btlFileLoader, () => _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<BattleFileLoader>( _prefabReg.BattleFileLoaderPrefab, true, false, typeof( BattleFileLoader ).Name ) );
            LazyInject.GetOrCreate( ref _btlCameraCtrl, () => _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<BattleCameraController>( _prefabReg.BattleCameraPrefab, true, true, typeof( BattleCameraController ).Name ) );
            LazyInject.GetOrCreate( ref _btlCharaCdr,   () => _hierarchyBld.InstantiateWithDiContainer<BattleCharacterCoordinator>( false ) );
            LazyInject.GetOrCreate( ref _stageClearState, () => _hierarchyBld.InstantiateWithDiContainer<StageClearState>( false ) );
#if UNITY_EDITOR
            LazyInject.GetOrCreate( ref _debugMenuItems,  () => _hierarchyBld.InstantiateWithDiContainer<Frontier.DebugTools.Battle.BattleDebugMenuItems>( false ) );
            LazyInject.GetOrCreate( ref _debugLabelPrsnt, () => _hierarchyBld.InstantiateWithDiContainer<Frontier.DebugTools.Battle.DebugCharacterLabelPresenter>( false ) );
            _debugLabelPrsnt.Init();
#endif // UNITY_EDITOR

            ActiveSkillsData.BuildSkillNotifierFactory( _hierarchyBld );

            _phaseHandlers = new Dictionary<BattlePhaseType, PhaseHandlerBase>
            {
                { BattlePhaseType.Deployment,   CreateDeploymentPhaseHandler() },
                { BattlePhaseType.Player,       _hierarchyBld.InstantiateWithDiContainer<PlayerPhaseHandler>(false) },
                { BattlePhaseType.Enemy,        _hierarchyBld.InstantiateWithDiContainer<EnemyPhaseHandler>(false) },
                { BattlePhaseType.Other,        _hierarchyBld.InstantiateWithDiContainer<OtherPhaseHandler>(false) }
            };

            _stageClearState.AssignPresenter( _presenter );

            _stgCtrl.Setup();
            _presenter.Setup();
            _btlCameraCtrl.Setup( true, _presenter );
            _moraleHdlr.OnChanged += OnMoraleChanged;
        }

        /// <summary>
        /// 各種パラメータを初期化させます
        /// </summary>
        public override void Init()
        {
            _presenter.Init();
            _btlCameraCtrl.Init();
            _btlCharaCdr.Init();
            _stgCtrl.Init( _btlCameraCtrl, _setupSource );          // キャラクターと同じ組み立て元からステージのマップを読み込む

            _battleAnima = 0;                           // 戦闘開始時に戦闘中アニマをリセット
            _isResultApplied = false;
            _presenter.SetBattleAnimaDisplay( _battleAnima );
            _turnCount = 0;                             // 戦闘開始時にターン数をリセット
            _isPlanningTelegraphs = false;
            _telegraphRegistry.Clear();                 // 前の戦闘の予約(予兆)が残らないようにする
            _groundworkReg.Clear();                     // 前の戦闘の布石が残らないようにする
            _statusEffectReg.Clear();                   // 前の戦闘の状態異常が残らないようにする
            _moraleHdlr.Reset();                        // 戦闘開始時に両陣営の士気を初期値に戻す

            // FileReaderManagerからjsonファイルを読込み、各味方、敵に設定する ※デバッグシーンは除外
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if( !Methods.IsDebugScene() )
#endif
            {
                _setupSource.LoadCharacters( _btlFileLoader );
            }

            // 戦闘に登場する敵・第三勢力の顔アイコン用の画像(攻撃予告線の顔アイコン等に使用)を、戦闘の準備としてまとめて撮影しておく。
            // MEMO : このInitは戦闘シーンの初期化(FocusRoutineController.InitCommonRoutine)の中で呼ばれ、
            //        ローディング画面はその完了後に解除されるため、撮影は画面が表示される前に全て終わる
            _portraitReg.CaptureAll( _btlCharaCdr.GetCharacterEnumerable( CHARACTER_TAG.ENEMY, CHARACTER_TAG.OTHER ) );

            // スキル実行中に初回の読み込みでフレームが飛ばないよう、アニメーションの再生時間テーブルをローディング中に読み込んでおく
            AnimStateLengthTable.Preload();

            _stgCtrl.TileDataHdlr().UpdateTileDynamicDatas();           // タイル情報を更新
            _currentPhase = BattlePhaseType.Deployment;                 // 初期フェイズを設定(配置フェーズ)
            _presenter.SetActiveBattleUI( false );                      // 配置フェーズ移行前に戦闘用UIの表示をOFF
            _btlFileLoader.LoadCameraParams( _btlCameraCtrl );          // ファイル読込マネージャにカメラパラメータをロードさせる

#if UNITY_EDITOR
            _debugMenuItems.Register( _btlCharaCdr );                   // 戦闘中に使用するデバッグメニューの項目を登録
#endif // UNITY_EDITOR
        }

        public override void Update()
        {
            if( !CanUpdatePhase() ) { return; }

            // フェーズを終えて予約の判断を進めている間は、終了したフェーズのステートを更新しない
            if( !_isPlanningTelegraphs )
            {
                _phaseHandlers[_currentPhase].Update();
            }

            // 各キャラクターの戦闘ロジックを更新する(行動終了判定、歩行)。
            // ステートが目的地等を決めた後、かつタイル情報の更新より前に行うことで、処理の順序を保証する
            _btlCharaCdr.UpdateCharacterLogics();

            _stgCtrl.TileDataHdlr().UpdateTileDynamicDatas();   // タイル情報を更新

#if UNITY_EDITOR
            _debugLabelPrsnt.Update( _btlCharaCdr );            // キャラクター頭上のデバッグ用ラベルを更新
#endif // UNITY_EDITOR
        }

        public override void UpdatePresentation()
        {
            if( !CanUpdatePhase() ) { return; }

            _phaseHandlers[_currentPhase].UpdatePresentation();
        }

        /// <summary>
        /// 指定の陣営の士気を増減させ、実際に変化した量を士気ゲージに表示します(表示の終了は待ちません)。
        /// 既に上限・下限に達している場合は、変化しないため表示も行いません
        /// </summary>
        /// <param name="tag">対象の陣営</param>
        /// <param name="amount">変化量(正の値で上昇、負の値で下降)</param>
        public void ChangeMorale( CHARACTER_TAG tag, int amount )
        {
            int changed = _moraleHdlr.AddMorale( tag, amount );
            if( changed != 0 ) { _presenter.MoraleView.PlayChange( tag, changed ); }
        }

        /// <summary>
        /// 士気の変化時に、士気レベルの効果を陣営の全キャラクターに反映し、表示中のパラメータも更新します
        /// </summary>
        private void OnMoraleChanged()
        {
            _btlCharaCdr.ApplyMoraleEffects();
            _presenter.RefreshParameterWindows();
        }

        /// <summary>
        /// 現在のフェーズの更新(ロジック・表示とも)を行える状態かどうかを判定します
        /// </summary>
        private bool CanUpdatePhase()
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if( !Methods.IsDebugScene() )
#endif
            {
                if( GameMain.instance.IsInvoking() )
                {
                    return false;
                }
            }

            // ステージクリア時、ゲーム―オーバー時のUIアニメーションが再生されている場合は更新しない
            return !( _stageClearState.IsActive || _presenter.IsActiveGameOverAnimation() );
        }

        public override bool LateUpdate()
        {
#if UNITY_EDITOR
            // 途中でやめる場合は、フェーズの切り替えや勝敗の判定を行わずに戦闘を終える
            if( _isAbortRequested ) { return true; }
#endif // UNITY_EDITOR

            // 死亡していたキャラクターの実体(GameObject)を破棄する。
            // 攻撃・スキルシーケンス実行中はSequenceHandlerにフォーカスが移りGameRoutineController自体が
            // Pauseされるため、このLateUpdate()はシーケンスが完全に終了した後でなければ呼ばれない。
            // そのため、ここに到達した時点でシーケンス側のキャラクター参照の使用は必ず完了しており安全に破棄できる。
            _btlCharaCdr.DisposePendingDeadCharacters();

            // 保留していた撃破報酬(アニマ)を、演出付きで放出する。上記と同じ理由でシーケンス完全終了後にのみ
            // 呼ばれるため、演出開始タイミングが攻撃・スキルシーケンスの最中と重なることはない。
            // 実際のアニマ加算は演出がUIへ到達した時点(コールバック)で行われる。
            _btlCharaCdr.DispensePendingAnimaRewards( ( position, amount ) =>
            {
                _presenter.PlayAnimaRewardEffect( position, () => AddBattleAnima( amount ) );
            } );

            // 保留していた、撃破による士気の変動を反映し、士気ゲージに表示する(表示の終了は待たない)
            _btlCharaCdr.DispensePendingDefeatMorale( ChangeMorale );

            // ステージクリア判定後、「STAGE CLEAR」演出の開始・終了・CONFIRM入力待ちを経てリザルト画面の
            // 表示・クローズまでは、専用ステートの更新のみを行う。シーン遷移(return true)は、
            // リザルト画面を実際に閉じ終えた(IsFinished)タイミングまで行わない。
            if( _stageClearState.IsActive )
            {
                _stageClearState.Update();
                if( !_stageClearState.IsFinished ) { return false; }

                ApplyResultToUserDomain();
                return true;
            }

            if( _presenter.IsActiveGameOverAnimation() )    { return false; }  // ゲーム―オーバー時のUIアニメーションが再生中の場合は終了

            // 勝利、全滅チェックを行う
            if( _btlCharaCdr.CheckVictoryOrDefeat( () =>
                {
                    // 現在のフェーズが登録している入力コード(CONFIRM等)を解除してから
                    // StageClearStateの入力コードを登録しないと、アイコンの重複登録エラーが発生する
                    _phaseHandlers[_currentPhase].Pause();

                    _stageClearState.Begin( () => _battleAnima, _btlCharaCdr.DistributeAnimaToAllies, _turnCount );
                },
                _presenter.StartGameOverAnim ) )
            {
                // ステージクリアの場合はStageClearStateが起動している(IsActive)ため、上のif文が次フレーム以降を
                // 引き継ぎ、リザルト画面を閉じ終えるまでシーン遷移を待つ。ゲームオーバーの場合はStageClearStateを
                // 経由しないため、従来通りこの場でシーン遷移する。
                return !_stageClearState.IsActive;
            }

            var handler = _phaseHandlers[_currentPhase];
            if( _isPlanningTelegraphs || handler.LateUpdate() )
            {
                // 敵のフェーズ(及び配置フェーズ)の終了時は、次のフェーズへ切り替える前に、敵が次の敵のフェーズで使用する予兆を伴うスキルを予約し、
                // その予兆を表示しておく(プレイヤーフェーズの開始時点で予兆が表示されているようにするため)。
                // 予約の判断は、1フレームに集中しないよう処理時間の予算内で少しずつ進め、終えるまでフェーズの切り替えを待つ。
                // また、予約したキャラクターは合図のモーションを取るため、ユーザーが気付けるよう、最も長い合図1回分が終わるまで切り替えを待つ
                if( !_isPlanningTelegraphs && ShouldPlanTelegraphsOnPhaseEnd( _currentPhase ) )
                {
                    _telegraphPlanner.Begin( _btlCharaCdr.GetCharacterEnumerable( CHARACTER_TAG.ENEMY ) );
                    _isPlanningTelegraphs = true;
                }
                if( _isPlanningTelegraphs )
                {
                    if( !_telegraphPlanner.Step( TELEGRAPH_PLAN_BUDGET_MS ) ) { return false; }
                    if( _telegraphPlanner.IsPlayingSignal ) { return false; }
                    _isPlanningTelegraphs = false;

                    // 合図のモーションを終えた直後から、移動攻撃の軌跡の表示と、予約したキャラクターのモデルのふちを染める表示を開始する
                    _telegraphRegistry.StartMoveAttackMarkers();

                    // 予兆が初めて表示された際に、予兆攻撃の説明を表示する(表示済みの場合はTutorialFacade側で無視される)。
                    // 予約の判断・合図の間はフェーズのステートのLateUpdate(チュートリアルの表示を試行する箇所)を止めているため、
                    // 実際の表示は合図を終えて次のフェーズへ切り替わった後になる
                    if( _telegraphPlanner.HasAnyReservation ) { Frontier.Tutorial.TutorialFacade.Notify( Frontier.Tutorial.TriggerType.FirstAttackTelegraph ); }
                }

                // フェーズの終了に合わせてグリッドカーソルを非表示にする
                // (次のフェーズのアニメーション中は表示せず、次のフェーズの各ステートが必要に応じて表示し直す。
                //  描画のみを消すことで、カメラの注視点は次のフェーズの開始時に合わせたカーソル位置へ追従させる)
                _stgCtrl.SetVisibleGridCursor( false );

                // フェーズ終了時の全てのキャラクターへの処理を実行
                _btlCharaCdr.AdjustAllCharactersEndOfPhase();

                // 次のハンドラーに切り替える
                handler.Exit();
                _currentPhase = GetNextPhase( _currentPhase );
                if( _currentPhase == BattlePhaseType.Player ) { _turnCount++; }  // プレイヤーフェーズが1巡するごとにターン数を加算
                // 予兆の移動の軌跡は、ユーザーが対策を考える間(敵のフェーズより前)のみ示し、敵のフェーズでは範囲を塗っただけの状態に戻す
                if( _currentPhase == BattlePhaseType.Enemy ) { _telegraphRegistry.StopMoveSweeps(); }
                _phaseHandlers[_currentPhase].Enter();
            }

            return false;
        }

        public override void FixedUpdate() { }

        /// <summary>
        /// SubRoutineControllerの実装です
        /// クラス内の処理を駆動します
        /// </summary>
        public override void Run()
        {
            Init();
            StartPhases();
        }

        /// <summary>
        /// 最初のフェーズを開始します。
        /// 通常はRun()から初期化に続けて呼ばれます。戦闘デバッグのように、初期化(ステージ・キャラクターの配置)を済ませた状態で
        /// 開始を待つ場合は、Init()の後、開始するタイミングで呼び出してください
        /// </summary>
        public void StartPhases()
        {
            _phaseHandlers[_currentPhase].Enter();
        }

        /// <summary>
        /// SubRoutineControllerの実装です
        /// 中断させていた処理を再始動します
        /// </summary>
        public override void Restart()
        {
            _phaseHandlers[_currentPhase].Restart();
        }

        /// <summary>
        /// SubRoutineControllerの実装です
        /// 処理を中断します
        /// </summary>
        public override void Pause()
        {
            _phaseHandlers[_currentPhase].Pause();
        }

        /// <summary>
        /// SubRoutineControllerの実装です
        /// 処理を停止します
        /// </summary>
        public override void Exit()
        {
            _phaseHandlers[_currentPhase].Exit();
            _presenter.Exit();

#if UNITY_EDITOR
            _debugMenuItems.Unregister();
            _debugLabelPrsnt.HideAll();
#endif // UNITY_EDITOR
        }

        #endregion // SubRoutineController Implementation

        /// <summary>
        /// ステージクリア時に、戦闘の結果(味方の成長・離脱)をUserDomainへ反映します。
        /// 敗北した場合はゲームの最初からやり直すため、反映しません
        /// </summary>
        private void ApplyResultToUserDomain()
        {
            if( _isResultApplied ) { return; }
            _isResultApplied = true;

            // 組み立て元のデータが味方の配置まで決めている場合(戦闘デバッグ)、味方は部隊のメンバーではないため反映しない
            if( _setupSource.PlacesAllies ) { return; }

            _btlCharaCdr.ApplyResultToTroop( _userDomain );
            // MEMO : 戦闘中に獲得したアニマは、リザルト画面で味方へ経験値として配分するため、所持アニマには加算しない(所持アニマの扱いは未定)
        }

        /// <summary>
        /// 配置フェーズのハンドラを作成します。
        /// 組み立て元のデータが味方の配置まで決めている場合は、ユーザーによる配置を行わず、すぐに終わる配置フェーズにします
        /// (配置フェーズの終了に伴う処理(戦闘用UIの表示、敵の予兆を伴うスキルの予約等)は、通常の配置フェーズと同様に行われる)
        /// </summary>
        private PhaseHandlerBase CreateDeploymentPhaseHandler()
        {
            if( _setupSource.PlacesAllies )
            {
                return _hierarchyBld.InstantiateWithDiContainer<PresetDeploymentPhaseHandler>( false );
            }

            return _hierarchyBld.InstantiateWithDiContainer<DeploymentPhaseHandler>( false );
        }

        /// <summary>
        /// 指定のフェーズの終了時に、敵の予兆を伴うスキルの予約を行うかを取得します。
        /// 敵のフェーズの終了時に加え、最初のプレイヤーフェーズにも予兆を表示するため、配置フェーズの終了時にも行います
        /// </summary>
        private static bool ShouldPlanTelegraphsOnPhaseEnd( BattlePhaseType phase )
        {
            return phase == BattlePhaseType.Enemy || phase == BattlePhaseType.Deployment;
        }

        /// <summary>
        /// 次のフェーズへの移行先を取得します
        /// </summary>
        /// <param name="current"></param>
        /// <returns></returns>
        private BattlePhaseType GetNextPhase( BattlePhaseType current )
        {
            if( current == BattlePhaseType.Deployment )
            {
                _presenter.SetActiveBattleUI( true );                       // 戦闘用UIの表示をON
                _stgCtrl.TileDataHdlr().ClearUndeployableColorOfTiles();    // 配置不可タイルの色をクリア

                return BattlePhaseType.Player;          // 配置が終わったら通常ループに移行
            }

            // 第三勢力キャラクターが存在する場合は、第三勢力キャラクターのフェイズを追加
            if( 0 < _btlCharaCdr.GetCharacterCount( CHARACTER_TAG.OTHER ) )
            {
                return current switch
                {
                    BattlePhaseType.Player => BattlePhaseType.Enemy,
                    BattlePhaseType.Enemy => BattlePhaseType.Other,
                    BattlePhaseType.Other => BattlePhaseType.Player,
                    _ => BattlePhaseType.Player
                };
            }
            else
            {
                return current switch
                {
                    BattlePhaseType.Player => BattlePhaseType.Enemy,
                    BattlePhaseType.Enemy => BattlePhaseType.Player,
                    _ => BattlePhaseType.Player
                };
            }
        }

#if UNITY_EDITOR
        private bool _isAbortRequested = false;     // 戦闘を途中でやめるよう要求されたか

        /// <summary>
        /// 戦闘を途中でやめられるか(戦闘デバッグ中のみtrue。戦闘中のメニューに、やめるための項目を表示する)
        /// </summary>
        public bool IsAbortable { get; private set; } = false;

        /// <summary>
        /// 戦闘を途中でやめられるようにします。やめた場合の遷移は、LateUpdate()がtrueを返した際に、このルーチンを実行する側で行ってください
        /// </summary>
        public void EnableAbort() { IsAbortable = true; }

        /// <summary>
        /// 戦闘を途中でやめるよう要求します。次のLateUpdate()で、リザルト等の演出を挟まずに戦闘を終えます
        /// </summary>
        public void RequestAbort()
        {
            if( IsAbortable ) { _isAbortRequested = true; }
        }
#endif // UNITY_EDITOR
    }
}