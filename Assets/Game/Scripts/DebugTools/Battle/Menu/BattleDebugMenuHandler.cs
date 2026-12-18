using Frontier.StateMachine;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの最初のメニューのステートを駆動します。
    /// 「戦闘開始」が決定されると、フェーズの終了(LateUpdateがtrue)を返します
    /// </summary>
    public class BattleDebugMenuHandler : PhaseHandlerBase
    {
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

        protected override void CreateTree()
        {
            // 遷移木の作成
            // MEMO : 各ノード追加順番の遷移インデックスがリンクされる
            //
            // RootState
            //   └─ NoticeState    (注意書きのダイアログ)
            RootNode = _hierarchyBld.InstantiateWithDiContainer<BattleDebugMenuRootState>( false );
            RootNode.AddChild( _hierarchyBld.InstantiateWithDiContainer<BattleDebugNoticeState>( false ) );

            CurrentNode = RootNode;
        }
    }
}

#endif // UNITY_EDITOR
