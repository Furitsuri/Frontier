using Frontier.StateMachine;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの最初のメニューを構成するステートの基底クラスです
    /// </summary>
    public class BattleDebugMenuStateBase : PhaseStateBase
    {
        protected BattleDebugMenuPresenter _presenter = null;

        public override void AssignPresenter( PhasePresenterBase presenter )
        {
            _presenter = presenter as BattleDebugMenuPresenter;
            NullCheck.AssertNotNull( _presenter, nameof( _presenter ) );
        }

        /// <summary>
        /// ダイアログ等へ操作が移る間、背後に残るメニュー・一覧が操作対象に見えないよう、選択中の行の表示を控えめにします
        /// </summary>
        public override object PauseState()
        {
            _presenter.DeactivateMenuSelectMarker();

            return base.PauseState();
        }

        /// <summary>
        /// メニューを終えます(ハンドラがフェーズの終了として扱い、ルーチンが終えた理由に応じた処理を行う)
        /// </summary>
        protected void FinishMenu( BattleDebugMenuResult result )
        {
            ( ( BattleDebugMenuHandler ) Handler ).SetResult( result );

            _isEndedPhase = true;
            Back();
        }
    }
}

#endif // UNITY_EDITOR
