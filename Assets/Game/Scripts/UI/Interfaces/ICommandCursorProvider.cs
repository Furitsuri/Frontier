public interface ICommandCursorProvider
{
    int GetCurrentIndex();

    /// <summary>
    /// メニューが現在の操作対象であるかを取得します。
    /// メニューを表示したまま通知のダイアログ等へ操作が移っている間はfalseになります(ステートの場合はPhaseStateBaseが実装を持ちます)
    /// </summary>
    bool IsAcceptingInput { get; }
}
