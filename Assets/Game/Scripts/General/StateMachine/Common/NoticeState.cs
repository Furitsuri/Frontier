namespace Frontier.StateMachine
{
    /// <summary>
    /// 通知のダイアログ(NoticeState)に渡す情報です
    /// </summary>
    public sealed class NoticeContext
    {
        public string Message { get; }

        public NoticeContext( string message )
        {
            Message = message;
        }
    }

    /// <summary>
    /// 通知のダイアログを表示するステートです。選択肢は持たず、CONFIRM・CANCELのいずれかで閉じて遷移元へ戻ります。
    /// 特定のフェーズ・Sceneに依存しない汎用Stateのため、文言は遷移元から<see cref="NoticeContext"/>経由で受け取り、
    /// 表示は割り当てられたPresenter(<see cref="INoticePresenter"/>)が担います
    /// </summary>
    public sealed class NoticeState : PhaseStateBase
    {
        private INoticePresenter _noticePresenter = null;

        public override void AssignPresenter( PhasePresenterBase presenter )
        {
            _noticePresenter = presenter as INoticePresenter;
            NullCheck.AssertNotNull( _noticePresenter, nameof( _noticePresenter ) );
        }

        public override void Init( object context )
        {
            base.Init( context );

            NoticeContext noticeContext = null;
            ReceiveContext( ref noticeContext, context );
            NullCheck.AssertNotNull( noticeContext, nameof( noticeContext ) );

            _noticePresenter.ShowNotice( noticeContext.Message );
        }

        public override object ExitState()
        {
            _noticePresenter.HideNotice();

            return base.ExitState();
        }

        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            _inputFcd.RegisterInputCodes(
               (GuideIcon.CONFIRM, "CLOSE", CanAcceptDefault, new AcceptContextInput( AcceptConfirm ), 0.0f, hashCode),
               (GuideIcon.CANCEL,  "CLOSE", CanAcceptDefault, new AcceptContextInput( AcceptCancel ), 0.0f, hashCode)
            );
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !base.AcceptConfirm( context ) ) { return false; }

            Back();

            return true;
        }

        protected override bool AcceptCancel( InputContext context )
        {
            if( !base.AcceptCancel( context ) ) { return false; }

            Back();

            return true;
        }
    }
}
