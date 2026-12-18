using System;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// ファイル名の入力に渡す情報です
    /// </summary>
    public sealed class BattleDebugFileNameContext
    {
        /// <summary>
        /// 入力が確定した際に、入力された文字列を受け取ります(入力欄を閉じて遷移元へ戻る前に呼ばれる)
        /// </summary>
        public Action<string> OnEnter { get; }

        public BattleDebugFileNameContext( Action<string> onEnter )
        {
            OnEnter = onEnter;
        }
    }

    /// <summary>
    /// 新規作成するファイルの名前の入力を受け付けるステートです。
    /// 文字の入力・確定(Enterキー)・中断(Escキー等)は入力欄(TMP_InputField)が受け付けるため、このステートの入力コードはガイドの表示のみです
    /// </summary>
    public class BattleDebugFileNameState : BattleDebugMenuStateBase
    {
        public override void Init( object context )
        {
            base.Init( context );

            BattleDebugFileNameContext nameContext = null;
            ReceiveContext( ref nameContext, context );
            NullCheck.AssertNotNull( nameContext, nameof( nameContext ) );

            _presenter.OpenFileNameInput( nameContext.OnEnter, Back );
        }

        public override object ExitState()
        {
            _presenter.CloseFileNameInput();

            return base.ExitState();
        }

        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            // 入力欄が処理するため、入力を受け取っても何もしない(ガイドの表示のみ)
            _inputFcd.RegisterInputCodes(
               (GuideIcon.CONFIRM, "ENTER NAME", CanAcceptDefault, new AcceptContextInput( AcceptNothing ), 0.0f, hashCode),
               (GuideIcon.CANCEL,  "BACK",       CanAcceptDefault, new AcceptContextInput( AcceptNothing ), 0.0f, hashCode)
            );
        }

        private bool AcceptNothing( InputContext context )
        {
            return false;
        }
    }
}

#endif // UNITY_EDITOR
