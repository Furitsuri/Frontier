using Frontier.Battle;
using Frontier.Entities;
using Frontier.Field;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zenject;
using static Frontier.Loaders.BattleFileLoader;

namespace Frontier
{
    public class GameRoutineController : FocusRoutineBase
    {
        [Header( "スキルコントローラオブジェクト" )]
        [SerializeField] private GameObject _skillCtrlObject;

        [Header( "フィールドを経由せずに直接起動した際(開発用の起動)に読み込むステージ名(FilePathRegistryのステージ名。空の場合は先頭のステージ)" )]
        [SerializeField] private string _directLaunchStageName = string.Empty;

        [Inject] private HierarchyBuilderBase _hierarchyBld         = null;
        [Inject] private Frontier.Registries.FilePathRegistry _filePathReg = null;
        // 起動元のシーン(親のDIコンテナ)から実行するルーチンが指定されている場合に、通常の戦闘の代わりにそれを実行する。
        // 戦闘デバッグ(BattleDebugScene)がBattleSceneを読み込む際に指定する。通常の起動では未指定(null)
        [Inject( Optional = true )] private ILaunchRoutineFactory _launchRoutineFactory = null;

        private StartMode _startMode = StartMode.NEW_GAME;
        private SubRoutineController _current;

        private const string FieldSceneName = "FieldScene";

        public void StartBattle( IBattleSetupSource setupSource )
        {
            var battle = _hierarchyBld.InstantiateWithDiContainer<BattleRoutineController>( true );
            battle.SetSetupSource( setupSource );
            SwitchTo( battle );
        }

        private void SwitchTo( SubRoutineController routine )
        {
            _current?.Exit();
            _current = routine;
            _current.Setup();
            _current.Run();
        }

        public override void Init()
        {
            base.Init();

            if( _startMode == StartMode.NEW_GAME )
            {
                StartNewGame();
            }

            if( _launchRoutineFactory != null )
            {
                SwitchTo( _launchRoutineFactory.Create( _hierarchyBld ) );
            }
            else if ( FieldTransitionContext.IsFromField )
            {
                StartBattle( CreateStageFileSetupSource( FieldTransitionContext.StageIndex ) );
            }
            else
            {
                StartBattle( CreateStageFileSetupSource( ResolveDirectLaunchStageIndex() ) );
            }
        }

        /// <summary>
        /// ステージのインデックスから、そのステージのデータファイルを組み立て元とする戦闘の組み立て元を作成します
        /// </summary>
        /// <param name="stageIndex">FilePathRegistry.StageNamesのインデックス</param>
        private IBattleSetupSource CreateStageFileSetupSource( int stageIndex )
        {
            return new StageFileBattleSetupSource( _filePathReg.StageNames[stageIndex] );
        }

        /// <summary>
        /// フィールドを経由せずに直接起動した際に読み込むステージのインデックスを求めます。
        /// ステージ名が未指定、または見つからない場合は先頭のステージとします
        /// </summary>
        private int ResolveDirectLaunchStageIndex()
        {
            if( string.IsNullOrEmpty( _directLaunchStageName ) ) { return 0; }

            int index = System.Array.IndexOf( _filePathReg.StageNames, _directLaunchStageName );
            if( index < 0 )
            {
                Debug.LogWarning( $"[GameRoutineController] 直接起動時のステージ名「{_directLaunchStageName}」がFilePathRegistryに見つかりません。先頭のステージを読み込みます。" );
                return 0;
            }

            return index;
        }

        public override void UpdateRoutine()
        {
            _current.Update();
        }

        public override void UpdatePresentation()
        {
            _current?.UpdatePresentation();
        }

        public override void LateUpdateRoutine()
        {
            if( _current.LateUpdate() )
            {
                if( _current is BattleRoutineController )
                {
                    if( FieldTransitionContext.IsFromField )
                    {
                        SceneManager.LoadScene( FieldSceneName );
                    }
                    else
                    {
                        // Fieldを経由せずBattleSceneが直接起動された場合(開発者によるデバッグ起動)は、
                        // 遷移先が存在しないためPlayを終了する
#if UNITY_EDITOR
                        UnityEditor.EditorApplication.isPlaying = false;
#endif
                    }
                }
            }
        }
        public override void FixedUpdateRoutine()
        {
            _current.FixedUpdate();
        }
        public override int GetPriority() { return ( int ) FocusRoutinePriority.MAIN_FLOW; }

        public override void Run()
        {
            base.Run();
        }

        public override void Restart()
        {
            base.Restart();

            _current.Restart();
        }

        public override void Pause()
        {
            _current.Pause();

            base.Pause();
        }

        public override void Exit()
        {
            _current.Exit();

            base.Exit();
        }

        private void StartNewGame()
        {
        }
    }
}