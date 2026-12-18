using Frontier.StateMachine;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの最初のメニューのステートを駆動します。
    /// メニューを終えると(戦闘開始・ファイル読込等)、フェーズの終了(LateUpdateがtrue)を返し、終えた理由をResultに保持します
    /// </summary>
    public class BattleDebugMenuHandler : PhaseHandlerBase
    {
        /// <summary>
        /// メニューを終えた理由
        /// </summary>
        public BattleDebugMenuResult Result { get; private set; } = BattleDebugMenuResult.START_BATTLE;

        public BattleDebugMenuHandler( HierarchyBuilderBase hierarchyBld ) : base( hierarchyBld )
        {
        }

        /// <summary>
        /// 各ステートに表示の担当を割り当てます
        /// </summary>
        public void AssignPresenter( BattleDebugMenuPresenter presenter )
        {
            AssignPresenterToNodes( RootNode, presenter );
        }

        public void SetResult( BattleDebugMenuResult result )
        {
            Result = result;
        }

        protected override void CreateTree()
        {
            // 遷移木の作成
            // MEMO : 各ノード追加順番の遷移インデックスがリンクされる
            //
            // RootState
            //   ├─ NoticeState                 (注意書きのダイアログ)
            //   ├─ FileListState               (ファイル読込・ファイル保存の一覧)
            //   │    ├─ NoticeState            (結果等の通知)
            //   │    ├─ ConfirmState           (上書き・未保存の変更の破棄の確認)
            //   │    └─ FileNameState          (新規作成するファイル名の入力)
            //   ├─ StageEditState              (ステージ編集)
            //   ├─ PlayerEditState             (味方編集)
            //   └─ EnemyEditState              (敵編集)
            RootNode = _hierarchyBld.InstantiateWithDiContainer<BattleDebugMenuRootState>( false );
            RootNode.AddChild( _hierarchyBld.InstantiateWithDiContainer<BattleDebugNoticeState>( false ) );

            var fileList = _hierarchyBld.InstantiateWithDiContainer<BattleDebugFileListState>( false );
            fileList.AddChild( _hierarchyBld.InstantiateWithDiContainer<BattleDebugNoticeState>( false ) );
            fileList.AddChild( _hierarchyBld.InstantiateWithDiContainer<BattleDebugConfirmState>( false ) );
            fileList.AddChild( _hierarchyBld.InstantiateWithDiContainer<BattleDebugFileNameState>( false ) );
            RootNode.AddChild( fileList );
            RootNode.AddChild( _hierarchyBld.InstantiateWithDiContainer<BattleDebugStageEditState>( false ) );
            RootNode.AddChild( _hierarchyBld.InstantiateWithDiContainer<BattleDebugPlayerEditState>( false ) );
            RootNode.AddChild( _hierarchyBld.InstantiateWithDiContainer<BattleDebugEnemyEditState>( false ) );

            CurrentNode = RootNode;
        }
    }
}

#endif // UNITY_EDITOR
