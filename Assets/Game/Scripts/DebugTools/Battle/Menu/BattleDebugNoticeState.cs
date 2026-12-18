using Frontier.StateMachine;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 注意書きのダイアログに渡す情報です
    /// </summary>
    public sealed class BattleDebugNoticeContext
    {
        public string Message { get; }

        public BattleDebugNoticeContext( string message )
        {
            Message = message;
        }
    }

    /// <summary>
    /// 注意書きのダイアログを表示するステートです。CONFIRM・CANCELのいずれかで閉じ、メニューへ戻ります
    /// </summary>
    public class BattleDebugNoticeState : PhaseStateBase
    {
        private BattleDebugMenuPresenter _presenter = null;

        public override void AssignPresenter( PhasePresenterBase presenter )
        {
            _presenter = presenter as BattleDebugMenuPresenter;
            NullCheck.AssertNotNull( _presenter, nameof( _presenter ) );
        }

        public override void Init( object context )
        {
            base.Init( context );

            BattleDebugNoticeContext noticeContext = null;
            ReceiveContext( ref noticeContext, context );
            NullCheck.AssertNotNull( noticeContext, nameof( noticeContext ) );

            _presenter.ShowNotice( noticeContext.Message );
        }

        public override object ExitState()
        {
            _presenter.HideNotice();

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

#endif // UNITY_EDITOR
