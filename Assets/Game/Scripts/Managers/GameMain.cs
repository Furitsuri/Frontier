using Frontier.Battle;
using Frontier.DebugTools.DebugMenu;
using Frontier.Sequences;
using Frontier.Tutorial;
using Frontier.UI;
using System.Collections;
using UnityEngine;
using Zenject;

namespace Frontier
{
    public class GameMain : FocusRoutineController
    {
        [Header( "UIカメラのオブジェクト" )]
        [SerializeField] private GameObject _UICameraObject;

        [Header( "各種マネージャのプロバイダオブジェクト" )]
        [SerializeField] private GameObject _managerProvider;

        [Header( "ステージ開始時に表示する時間(秒)" )]
        [SerializeField] private float stageStartDelay = 2f;

        [Inject] private DiContainer _diContainer           = null;
        [Inject] private SequenceFacade _sequenceFcd        = null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [Inject] private UserDomain _userDomain             = null;
#endif // UNITY_EDITOR || DEVELOPMENT_BUILD

        private GameObject _stageImage;
        private BattleFastForwardController _fastForwardCtrl = null;
#if UNITY_EDITOR
        [Inject] private Frontier.DebugTools.DebugSettings _debugSettings = null;
        private DebugMenuFacade _debugMenuFcd;
        private DebugEditorMonoDriver _debugEditorMonoDrv;
#endif // UNITY_EDITOR

        static public GameMain instance = null;

        protected override int GetRequiredRoutineCount() => (int)FocusRoutinePriority.NUM;

        protected override void Awake()
        {
            instance = this;

            if( transform.parent != null )
            {
                transform.SetParent( null );
            }

            Debug.Assert( _hierarchyBld != null, "Error : インスタンスの生成管理を行うオブジェクトが設定されていません。" );
            Debug.Assert( _inputFcd != null, "Error : 入力窓口のオブジェクトが設定されていません。" );

            if( ManagerProvider.Instance == null )
            {
                _hierarchyBld.CreateComponentAndOrganize<ManagerProvider>( _managerProvider, true );
            }

#if UNITY_EDITOR
            LazyInject.GetOrCreate( ref _debugMenuFcd, () => _hierarchyBld.InstantiateWithDiContainer<DebugMenuFacade>( false ) );
            LazyInject.GetOrCreate( ref _debugEditorMonoDrv, () => _diContainer.Resolve<DebugEditorMonoDriver>() );
#endif // UNITY_EDITOR

            base.Awake();   // InputFacade / TutorialFacade の共通セットアップ

            _sequenceFcd.Setup( GetFocusRoutine( FocusRoutinePriority.SEQUENCE ) );
        }

        void OnDestroy()
        {
            // 早送り中にシーンを離れた場合でも、次のシーンへ倍速の状態を持ち越さない
            _fastForwardCtrl?.Dispose();

            if( instance == this ) instance = null;
        }

        // Start is called before the first frame update
        void Start()
        {
            StartCoroutine( Bootstrap() );

            StartCoroutine( InitGame() );
        }

        void Update()
        {
            // 戦闘ルーチンがシーケンス等で中断中であっても判定が必要なため、ルーチンの更新とは独立して毎フレーム判定する
            _fastForwardCtrl.Update();

            base.UpdateRoutine();
        }

        void LateUpdate()
        {
            base.LateUpdateRoutine();
        }

        void FixedUpdate()
        {
            base.FixedUpdateRoutine();
        }

        /// <summary>
        /// ゲームを初期化します
        /// </summary>
        private IEnumerator InitGame()
        {
            enabled = false;    // 読込処理完了までUpdate()などを無効にする

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // セーブデータをロードして遷移してきた場合は、デバッグ用の初期値で上書きしない
            if ( !GameSession.Instance.IsResumedFromSave )
            {
                Frontier.DebugTools.DebugUserDataLoader.TryApply( _userDomain );
            }
#endif // UNITY_EDITOR || DEVELOPMENT_BUILD

            AnimDatas.Init();   // アニメーションデータの初期化

#if UNITY_EDITOR
            // デバッグモードの初期化
            _debugMenuFcd.Init();
            _debugEditorMonoDrv.Init();
            // デバッグモードへ移行するための入力コードを登録
            ResgiterInputCodes();
#endif // UNITY_EDITOR

            _stageImage = GameObject.Find( "StageLevelImage" );
            if( _stageImage != null )
            {
                Invoke( "StageLevelImage", stageStartDelay );
            }

            yield return StartCoroutine( InitCommonRoutine() );   // InputFacade / TutorialFacade の初期化、ルーチン起動、ローディング画面解除

            // BattleRoutineControllerがDIコンテナへバインドされるのはルーチンの初期化時のため、それ以降に生成する
            LazyInject.GetOrCreate( ref _fastForwardCtrl, () => _hierarchyBld.InstantiateWithDiContainer<BattleFastForwardController>( false ) );
            _fastForwardCtrl.Init();

            enabled = true; // 読込完了したため、Update()などを有効に
        }

        /// <summary>
        /// ステージレベルの画像表示を取りやめます
        /// Invoke関数で参照されます
        /// </summary>
        private void StageLevelImage()
        {
            _stageImage.SetActive( false );
        }

        private IEnumerator Bootstrap()
        {
            yield return null;
        }

#if UNITY_EDITOR
        /// <summary>
        /// デバッグメニューを開くための入力コードを登録します。
        /// ※この入力コードはUnity Editor上ではデバッグ状態以外の全ての状態で有効です。
        /// </summary>
        private void ResgiterInputCodes()
        {
            int hashCode = Hash.GetStableHash( Constants.DEBUG_TRANSION_INPUT_HASH_STRING );

            // 入力ガイドへの表示は、デバッグメニューのGENERALカテゴリで切り替える
            InputCode debugMenuCode = (GuideIcon.DEBUG_MENU, "DEBUG", CanAcceptDebugTransition, new AcceptContextInput( AcceptDebugTransition ), 0.0f, hashCode);
            debugMenuCode.GuideVisibleCb = () => _debugSettings.ShowDebugKeyGuide;

            _inputFcd.RegisterInputCodes( debugMenuCode );
        }

        /// <summary>
        /// デバッグメニューを開くための入力を受け付けるかどうかを判定します。
        /// </summary>
        /// <returns>デバッグメニューへの遷移の可否</returns>
        private bool CanAcceptDebugTransition()
        {
            return true;
        }

        /// <summary>
        /// デバッグメニューへの遷移入力を受け付けた際の処理を行います。
        /// </summary>
        /// <param name="isDebugTranstion">デバッグメニューへの遷移入力</param>
        /// <returns>入力実行の有無</returns>
        private bool AcceptDebugTransition( InputContext context )
        {
            if( !context.GetButton( GameButton.Debug ) ) { return false; }

            _debugMenuFcd.OpenDebugMenu();

            return true;
        }

#endif // UNITY_EDITOR
    }
}