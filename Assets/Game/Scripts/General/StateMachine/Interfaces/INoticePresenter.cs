namespace Frontier.StateMachine
{
    /// <summary>
    /// 通知のダイアログ(NoticeState)の表示を担うPresenterのインターフェースです
    /// </summary>
    public interface INoticePresenter
    {
        /// <summary>
        /// 通知のダイアログを表示します(選択肢は持たず、確認の入力で閉じる)
        /// </summary>
        void ShowNotice( string message );

        /// <summary>
        /// 通知のダイアログを閉じます
        /// </summary>
        void HideNotice();
    }
}
