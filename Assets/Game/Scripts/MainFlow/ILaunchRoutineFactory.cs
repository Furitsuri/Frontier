namespace Frontier
{
    /// <summary>
    /// BattleSceneを読み込んだ起動元のシーンが、BattleSceneで実行するルーチンを差し替えるためのものです。
    /// 起動元のシーンのDIコンテナ(BattleSceneのコンテナの親)にバインドされている場合、GameRoutineControllerは通常の戦闘の代わりに
    /// これが作成するルーチンを実行します(戦闘デバッグ(BattleDebugScene)で、戦闘の前後にメニューを挟むため等)。
    /// 通常の起動ではバインドされていません
    /// </summary>
    public interface ILaunchRoutineFactory
    {
        /// <summary>
        /// 実行するルーチンを作成します
        /// </summary>
        /// <param name="hierarchyBld">BattleSceneのHierarchyBuilder(BattleSceneのDIコンテナで生成するため)</param>
        SubRoutineController Create( HierarchyBuilderBase hierarchyBld );
    }
}
