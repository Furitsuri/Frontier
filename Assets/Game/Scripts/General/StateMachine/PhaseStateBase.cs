using Frontier.Tutorial;
using UnityEngine;
using Zenject;

namespace Frontier.StateMachine
{
    /// <summary>
    /// 戻り先の管理をStateBase(TreeNode.Parent)ではなく、StackStateBase(Handler側の実行時スタックに
    /// よるPush/Pop)に委ねる。同一Stateインスタンスを複数の親からAddChildしても、戻り先が上書きされて
    /// 破綻することがない。詳細はStackStateBaseのコメントを参照。
    /// </summary>
    public class PhaseStateBase : StackStateBase
    {
        [Inject] protected IUiSystem _uiSystem = null;
        [Inject] protected HierarchyBuilderBase _hierarchyBld = null;
        [Inject] protected TutorialFacade _tutorialFcd = null;

        protected bool _isEndedPhase = false;
        protected PhaseHandlerBase Handler { get; private set; }
        public bool IsEndedPhase { get { return _isEndedPhase; } }

        /// <summary>
        /// 現在このステートが操作対象であるか(実行中かつ、入力を受け付ける状態か)を取得します
        /// </summary>
        public bool IsAcceptingInput => IsActivated && CanAcceptDefault();

        /// <summary>
        /// 戻る際に、直前のステートではなく、フェーズの最初の操作ステート(フェーズアニメーションの次のステート)まで戻るか。
        /// 操作対象のキャラクターが倒れた場合等、途中のステートを再開できない場合にtrueを返してください
        /// </summary>
        public virtual bool IsBackToTop => false;

        public void AssignHandler( PhaseHandlerBase handler )
        {
            Handler = handler;
        }

        public override void Init( object context )
        {
            base.Init( context );

            // ステートはフェーズをまたいで使い回されるため、前回のフェーズ終了通知を持ち越さないようリセットする
            _isEndedPhase = false;
        }

        /// <summary>
        /// 入力コードのハッシュ値を取得します
        /// </summary>
        /// <returns>入力コードのハッシュ値</returns>
        protected int GetInputCodeHash()
        {
            return Hash.GetStableHash( GetType().Name );
        }

        virtual public void AssignPresenter( PhasePresenterBase presenter ) { }

        /// <summary>
        /// 入力コードを登録します
        /// </summary>
        virtual public void RegisterInputCodes() { }

        /// <summary>
        /// 指定するハッシュ値の入力コードを登録解除します
        /// </summary>
        /// <param name="hashCode">ハッシュ値</param>
        virtual public void UnregisterInputCodes( int hashCode )
        {
            _inputFcd.UnregisterInputCodes( hashCode );
        }

        /// <summary>
        /// 入力を受付るかを取得します
        /// 多くのケースでこちらの関数を用いて判定します
        /// </summary>
        /// <returns>入力受付の可否</returns>
        virtual protected bool CanAcceptDefault()
        {
            // 現在のステートから脱出する場合は入力を受け付けない
            return !IsBack();
        }

        /*
         *  以下、入力受付可否関数と入力受付関数
         */
        virtual protected bool CanAcceptDirection() { return false; }
        virtual protected bool CanAcceptConfirm() { return false; }
        virtual protected bool CanAcceptCancel() { return false; }
        virtual protected bool CanAcceptOptional() { return false; }
        virtual protected bool CanAcceptTool() { return false; }
        virtual protected bool CanAcceptInfo() { return false; }
        virtual protected bool CanAcceptSub1() { return false; }
        virtual protected bool CanAcceptSub2() { return false; }
        virtual protected bool CanAcceptSub3() { return false; }
        virtual protected bool CanAcceptSub4() { return false; }

        virtual protected bool AcceptDirection( InputContext context )  { return false; }
        virtual protected bool AcceptConfirm( InputContext context )    { return AcceptConfirmCore( context ); }
        virtual protected bool AcceptCancel( InputContext context )     { return AcceptCancelCore( context ); }
        virtual protected bool AcceptTool( InputContext context )       { return AcceptToolCore( context ); }
        virtual protected bool AcceptInfo( InputContext context )       { return AcceptInfoCore( context ); }
        virtual protected bool AcceptOpt1( InputContext context )       { return AcceptOpt1Core( context ); }
        virtual protected bool AcceptOpt2( InputContext context )       { return AcceptOpt2Core( context ); }
        virtual protected bool AcceptSub1( InputContext context )       { return AcceptSub1Core( context ); }
        virtual protected bool AcceptSub2( InputContext context )       { return AcceptSub2Core( context ); }
        virtual protected bool AcceptSub3( InputContext context )       { return AcceptSub3Core( context ); }
        virtual protected bool AcceptSub4( InputContext context )       { return AcceptSub4Core( context ); }
        virtual protected bool AcceptCamera( Vector2 vec ) { return false; }

        protected bool AcceptConfirmCore( InputContext context ) { return context.GetButton( GameButton.Confirm ); }
        protected bool AcceptCancelCore( InputContext context ) { return context.GetButton( GameButton.Cancel ); }
        protected bool AcceptToolCore( InputContext context ) { return context.GetButton( GameButton.Tool ); }
        protected bool AcceptInfoCore( InputContext context ) { return context.GetButton( GameButton.Info ); }
        protected bool AcceptOpt1Core( InputContext context ) { return context.GetButton( GameButton.Opt1 ); }
        protected bool AcceptOpt2Core( InputContext context ) { return context.GetButton( GameButton.Opt2 ); }
        protected bool AcceptSub1Core( InputContext context ) { return context.GetButton( GameButton.Sub1 ); }
        protected bool AcceptSub2Core( InputContext context ) { return context.GetButton( GameButton.Sub2 ); }
        protected bool AcceptSub3Core( InputContext context ) { return context.GetButton( GameButton.Sub3 ); }
        protected bool AcceptSub4Core( InputContext context ) { return context.GetButton( GameButton.Sub4 ); }

        public override void LateUpdate()
        {
            base.LateUpdate();

            // 表示すべきチュートリアルがある場合はチュートリアル遷移に移行
            _tutorialFcd.TryShowTutorial();
        }

        /// <summary>
        /// 現在のステートを実行します
        /// </summary>
        public override void OnEnter( object context )
        {
            base.OnEnter( context );
            RegisterInputCodes();
        }

        /// <summary>
        /// 現在のステートを再開します
        /// </summary>
        public override void RestartState()
        {
            base.RestartState();
            RegisterInputCodes();
        }

        /// <summary>
        /// 現在のステートを中断します
        /// </summary>
        public override object PauseState()
        {
            UnregisterInputCodes( Hash.GetStableHash( GetType().Name ) );

            return base.PauseState();
        }

        /// <summary>
        /// 現在のステートから退避します
        /// </summary>
        public override object ExitState()
        {
            UnregisterInputCodes( Hash.GetStableHash( GetType().Name ) );

            return base.ExitState();
        }
    }
}