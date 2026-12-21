using Frontier.Battle;
using UnityEngine;
using Zenject;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグ(BattleDebugScene)でBattleSceneが実行するルーチンです。
    /// 通常の戦闘(BattleRoutineController)を包み、戦闘の前に最初のメニューを挟みます。
    /// 
    /// ・メニューの間は、デバッグ用のデータから組み立てたステージとキャラクターを表示したまま、フェーズを開始せずに待ちます
    /// ・「戦闘開始」でフェーズを開始し、以降は通常の戦闘と同じです
    ///   (編集で変更を加えていた場合は、データから組み立て直すため、BattleSceneを読み込み直してから開始します)
    /// ・戦闘が終わったら(勝利・敗北の演出の後、または戦闘中のメニューから途中でやめた場合)、またはファイルを読み込んだら、BattleSceneを読み込み直して最初のメニューへ戻ります
    ///   (読み込み直すことで、戦闘で変わった状態(倒れたキャラクター、布石・予兆等)を残さず、デバッグ用のデータの状態から始め直す)
    /// </summary>
    public class BattleDebugRoutineController : SubRoutineController
    {
        private enum Mode
        {
            MENU,       // 最初のメニュー
            BATTLE,     // 戦闘中
            RELOADING,  // 戦闘を終え、BattleSceneの読み込み直しを待っている
        }

        [Inject] private HierarchyBuilderBase _hierarchyBld    = null;
        [Inject] private BattleDebugSetupSource _setupSource   = null;
        [Inject] private BattleDebugSceneLauncher _launcher    = null;
        [Inject] private InputFacade _inputFcd                 = null;

        private BattleDebugUI _uiPrefab                 = null;
        private BattleRoutineController _battle         = null;
        private BattleDebugMenuHandler _menuHandler     = null;
        private BattleDebugMenuPresenter _menuPresenter = null;
        private BattleDebugEditSession _editSession     = null;
        private Mode _mode                              = Mode.MENU;

        /// <summary>
        /// メニュー等の表示物のプレハブを設定します(BattleSceneへ生成するため、生成前に設定してください)
        /// </summary>
        public void SetUiPrefab( BattleDebugUI uiPrefab )
        {
            _uiPrefab = uiPrefab;
        }

        public override void Setup()
        {
            // 戦闘本体。通常の戦闘と同様に、戦闘中の各処理が注入で参照できるようバインドする
            _battle = _hierarchyBld.InstantiateWithDiContainer<BattleRoutineController>( true );
            _battle.SetSetupSource( _setupSource );
            _battle.EnableAbort();
            _battle.Setup();

            var ui = _hierarchyBld.InstantiateWithDiContainer( _uiPrefab, Vector3.zero, Quaternion.identity, false );
            _menuPresenter = _hierarchyBld.InstantiateWithDiContainer<BattleDebugMenuPresenter>( false );
            _menuPresenter.Init( ui );

            // メニューの各編集のステートが注入で参照するため、バインドする
            _editSession = _hierarchyBld.InstantiateWithDiContainer<BattleDebugEditSession>( true );

            _menuHandler = _hierarchyBld.InstantiateWithDiContainer<BattleDebugMenuHandler>( false );
            _menuHandler.AssignPresenter( _menuPresenter );
        }

        public override void Init()
        {
            // ステージとキャラクターの配置までを済ませ、フェーズは開始しない
            _battle.Init();
        }

        public override void Run()
        {
            Init();

            // 編集した内容を反映するために読み込み直した場合は、メニューを挟まずに戦闘を開始する
            if( _launcher.StartsBattleOnLoaded )    { StartBattle(); }
            else                                    { EnterMenu(); }
        }

        public override void Update()
        {
            switch( _mode )
            {
                case Mode.MENU:     _menuHandler.Update(); break;
                case Mode.BATTLE:   _battle.Update(); break;
            }
        }

        public override void UpdatePresentation()
        {
            if( _mode == Mode.BATTLE ) { _battle.UpdatePresentation(); }
        }

        public override bool LateUpdate()
        {
            switch( _mode )
            {
                case Mode.MENU:
                    if( _menuHandler.LateUpdate() ) { OnMenuFinished(); }
                    break;

                case Mode.BATTLE:
                    if( _battle.LateUpdate() )
                    {
                        // 勝利・敗北の演出を終えたら、または戦闘中のメニューから途中でやめたら、BattleSceneを読み込み直して最初のメニューへ戻る
                        ReloadBattleScene();
                    }
                    break;
            }

            // 戦闘の終了をGameRoutineControllerへは伝えない(シーンの遷移・Playの終了は行わない)
            return false;
        }

        public override void FixedUpdate()
        {
            if( _mode == Mode.BATTLE ) { _battle.FixedUpdate(); }
        }

        public override void Restart()
        {
            switch( _mode )
            {
                case Mode.MENU:
                    _menuPresenter.SetVisible( true );
                    _menuHandler.Restart();
                    break;

                case Mode.BATTLE:   _battle.Restart(); break;
            }
        }

        public override void Pause()
        {
            switch( _mode )
            {
                case Mode.MENU:
                    _menuHandler.Pause();
                    // UIは常に最前面に描画されるため、割り込んだルーチンの表示(F12のデバッグメニュー等)に重ならないよう隠す
                    _menuPresenter.SetVisible( false );
                    break;

                case Mode.BATTLE:   _battle.Pause(); break;
            }
        }

        public override void Exit()
        {
            switch( _mode )
            {
                case Mode.MENU:     _menuHandler.Exit(); break;
                case Mode.BATTLE:   _battle.Exit(); break;
            }
        }

        /// <summary>
        /// 最初のメニューを開きます。
        /// メニューの間は戦闘のグリッドカーソルを無効にし、カーソルへのカメラの追従も止めます
        /// </summary>
        private void EnterMenu()
        {
            _mode = Mode.MENU;

            // (StageControllerは戦闘本体のSetup()で生成・バインドされるため、注入ではなく戦闘本体から取得する)
            _battle.StageCtrl.SetActiveGridCursor( false );
            _menuHandler.Enter();
        }

        /// <summary>
        /// メニューを終えた理由に応じて、戦闘を開始する、または戦闘を組み立て直します
        /// </summary>
        private void OnMenuFinished()
        {
            switch( _menuHandler.Result )
            {
                case BattleDebugMenuResult.START_BATTLE:
                    // 編集した内容は戦闘側には反映されていないため、読み込み直してから開始する
                    if( _editSession.HasChanges )   { ReloadBattleScene( startsBattle: true ); }
                    else                            { StartBattle(); }
                    break;

                case BattleDebugMenuResult.REBUILD:
                    // 読み込んだデータ(親のシーンが保持する)から組み立て直すため、BattleSceneを読み込み直す
                    ReloadBattleScene();
                    break;
            }
        }

        /// <summary>
        /// BattleSceneを読み込み直します
        /// </summary>
        /// <param name="startsBattle">読み込み直した後、最初のメニューを挟まずに戦闘を開始するか</param>
        private void ReloadBattleScene( bool startsBattle = false )
        {
            _mode = Mode.RELOADING;
            ReleaseSceneInput();
            _launcher.ReloadBattleScene( startsBattle );
        }

        /// <summary>
        /// 入力処理(シーンを跨いで永続化する InputFacade)から、破棄するBattleSceneの入力ガイドの表示と入力コードを切り離します。
        /// 通常のシーン遷移(単独のロード)では破棄と次のシーンの初期化が同じフレームで行われるが、BattleSceneの読み込み直し
        /// (破棄・加算ロードとも非同期)では間に数フレームあり、その間も入力処理が破棄済みのシーンの表示・入力コードを更新してしまうため。
        /// 読み込み直したBattleSceneの初期化(FocusRoutineController.Awake)で、新しいシーンのものが改めて設定されます
        /// </summary>
        private void ReleaseSceneInput()
        {
            _inputFcd.Setup( null );
            _inputFcd.Init();
        }

        /// <summary>
        /// メニューを終え、戦闘のフェーズを開始します
        /// </summary>
        private void StartBattle()
        {
            _mode = Mode.BATTLE;
            _battle.StartPhases();
        }
    }
}

#endif // UNITY_EDITOR
