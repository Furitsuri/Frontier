using Frontier.Battle;
using Frontier.Stage;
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
    /// ・戦闘が終わったら(勝利・敗北の演出の後)、またはファイルを読み込んだら、BattleSceneを読み込み直して最初のメニューへ戻ります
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
            _battle.Setup();

            var ui = _hierarchyBld.InstantiateWithDiContainer( _uiPrefab, Vector3.zero, Quaternion.identity, false );
            _menuPresenter = _hierarchyBld.InstantiateWithDiContainer<BattleDebugMenuPresenter>( false );
            _menuPresenter.Init( ui );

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
            EnterMenu();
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
                        // 勝利・敗北の演出を終えたら、BattleSceneを読み込み直して最初のメニューへ戻る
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
                case Mode.MENU:     _menuHandler.Restart(); break;
                case Mode.BATTLE:   _battle.Restart(); break;
            }
        }

        public override void Pause()
        {
            switch( _mode )
            {
                case Mode.MENU:     _menuHandler.Pause(); break;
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
        /// メニューの間はグリッドカーソルを表示せず、ステージ全体が見えるようカメラをステージの中央へ向けます
        /// </summary>
        private void EnterMenu()
        {
            _mode = Mode.MENU;

            // グリッドカーソルを無効にし、カーソルへのカメラの追従を止めてからステージの中央を注視させる
            // (StageControllerは戦闘本体のSetup()で生成・バインドされるため、注入ではなく戦闘本体から取得する)
            var stgCtrl = _battle.StageCtrl;
            stgCtrl.SetActiveGridCursor( false );
            _battle.GetBtlCameraCtrl.SetLookAtBasedOnSelectCursor( GetMenuLookAtPos( stgCtrl ) );

            _menuHandler.Enter();
        }

        /// <summary>
        /// メニューの間にカメラで注視する、ステージ中央のタイル上面の位置を取得します。
        /// GetCentralPos()の高さは0でタイルに埋まるため、そのまま注視すると、
        /// 手前のタイルが注視点を遮っていると判定されて透けてしまう(TileOcclusionFader)
        /// </summary>
        private Vector3 GetMenuLookAtPos( StageController stgCtrl )
        {
            Vector3 pos             = stgCtrl.GetCentralPos();
            var ( rowNum, colNum )  = stgCtrl.GetGridNumsXZ();

            // 行数・列数が偶数の場合、中央は複数のタイルの境目になるため、接するタイルのうち最も高い上面に合わせる
            for( int y = ( rowNum - 1 ) / 2; y <= rowNum / 2; ++y )
            {
                for( int x = ( colNum - 1 ) / 2; x <= colNum / 2; ++x )
                {
                    pos.y = Mathf.Max( pos.y, stgCtrl.GetTileStaticData( x + y * colNum ).Height );
                }
            }

            return pos;
        }

        /// <summary>
        /// メニューを終えた理由に応じて、戦闘を開始する、または戦闘を組み立て直します
        /// </summary>
        private void OnMenuFinished()
        {
            switch( _menuHandler.Result )
            {
                case BattleDebugMenuResult.START_BATTLE:
                    StartBattle();
                    break;

                case BattleDebugMenuResult.REBUILD:
                    // 読み込んだデータ(親のシーンが保持する)から組み立て直すため、BattleSceneを読み込み直す
                    ReloadBattleScene();
                    break;
            }
        }

        /// <summary>
        /// BattleSceneを読み込み直し、最初のメニューから始め直します
        /// </summary>
        private void ReloadBattleScene()
        {
            _mode = Mode.RELOADING;
            ReleaseSceneInput();
            _launcher.ReloadBattleScene();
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
