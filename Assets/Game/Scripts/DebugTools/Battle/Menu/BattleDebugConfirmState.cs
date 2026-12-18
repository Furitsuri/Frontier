using System;
using System.Collections.Generic;
using static Constants;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 確認のダイアログに渡す情報です
    /// </summary>
    public sealed class BattleDebugConfirmContext
    {
        public string Message { get; }

        /// <summary>
        /// YESが選ばれた際に呼ばれます(ダイアログを閉じて遷移元へ戻る前に呼ばれる)
        /// </summary>
        public Action OnYes { get; }

        public BattleDebugConfirmContext( string message, Action onYes )
        {
            Message = message;
            OnYes   = onYes;
        }
    }

    /// <summary>
    /// YES/NOを選ぶ確認のダイアログを表示するステートです(既定はNO)。
    /// 戻る際に遷移元へ結果を渡す手段が無いため(Back()時の ExitState() の戻り値は破棄される)、YESの場合は受け取ったOnYesを呼びます
    /// </summary>
    public class BattleDebugConfirmState : BattleDebugMenuStateBase
    {
        private enum ConfirmTag
        {
            YES = 0,
            NO,

            NUM,
        }

        private readonly CommandList _commandList = new CommandList();
        private BattleDebugConfirmContext _confirmContext = null;

        public override void Init( object context )
        {
            base.Init( context );

            _confirmContext = null;
            ReceiveContext( ref _confirmContext, context );
            NullCheck.AssertNotNull( _confirmContext, nameof( _confirmContext ) );

            // 誤って決定しないよう、NOを選択した状態で開く
            var commandIndices = new List<int>( ( int ) ConfirmTag.NUM );
            for( int i = 0; i < ( int ) ConfirmTag.NUM; ++i ) { commandIndices.Add( i ); }
            _commandList.Init( ref commandIndices, CommandList.CommandDirection.HORIZONTAL, true, new CommandList.CommandIndexedValue( ( int ) ConfirmTag.NO, ( int ) ConfirmTag.NO ) );

            _presenter.ShowConfirm( _confirmContext.Message );
            _presenter.SetConfirmSelection( _commandList.GetCurrentValue() );
        }

        public override object ExitState()
        {
            _presenter.HideDialog();

            return base.ExitState();
        }

        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            _inputFcd.RegisterInputCodes(
               (GuideIcon.HORIZONTAL_CURSOR, "SELECT",  CanAcceptDefault, new AcceptContextInput( AcceptDirection ), MENU_DIRECTION_INPUT_INTERVAL, hashCode),
               (GuideIcon.CONFIRM,           "CONFIRM", CanAcceptDefault, new AcceptContextInput( AcceptConfirm ), 0.0f, hashCode),
               (GuideIcon.CANCEL,            "BACK",    CanAcceptDefault, new AcceptContextInput( AcceptCancel ), 0.0f, hashCode)
            );
        }

        protected override bool AcceptDirection( InputContext context )
        {
            if( !_commandList.OperateListCursor( context.Cursor ) ) { return false; }

            _presenter.SetConfirmSelection( _commandList.GetCurrentValue() );

            return true;
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !base.AcceptConfirm( context ) ) { return false; }

            if( _commandList.GetCurrentValue() == ( int ) ConfirmTag.YES )
            {
                _confirmContext.OnYes?.Invoke();
            }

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
