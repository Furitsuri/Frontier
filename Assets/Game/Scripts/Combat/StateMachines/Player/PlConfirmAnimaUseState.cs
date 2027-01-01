using Frontier.StateMachine;
using Zenject;

namespace Frontier.Battle
{
    /// <summary>
    /// 拾ったアニマを、吸収する(キャラクターの経験値にする)か、保存する(部隊の獲得アニマに加える)かを選択させるステートです。
    /// 獲得量(int)を遷移コンテキストとして受け取り、選択結果は Result で呼び出し元(PlPickUpAnimaState)に伝えます。
    /// </summary>
    public sealed class PlConfirmAnimaUseState : ConfirmPhaseStateBase
    {
        public enum Choice
        {
            NONE = 0,   // 選ばずにキャンセルした
            ABSORB,
            STORE,
        }

        [Inject] private ILocalizationService _localization = null;

        public Choice Result { get; private set; } = Choice.NONE;

        public override void Init( object context )
        {
            base.Init( context );

            Result = Choice.NONE;
            _commandList.SetCurrentValue( ( int ) ConfirmTag.YES );     // はい・いいえの確認ではないため、先頭の項目を選択した状態で始める

            int amount = 0;
            ReceiveContext( ref amount, context );

            var presenter = ( BattleRoutinePresenter ) _confirmPresenter;
            presenter.SetConfirmOptions( _localization.Get( LocKey.UI_ANIMA_PICK_UP_ABSORB ), _localization.Get( LocKey.UI_ANIMA_PICK_UP_STORE ) );
            presenter.SetConfirmMessage( string.Format( _localization.Get( LocKey.UI_ANIMA_PICK_UP_MESSAGE ), amount ) );
        }

        public override object ExitState()
        {
            ( ( BattleRoutinePresenter ) _confirmPresenter ).ResetConfirmOptions();

            return base.ExitState();
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !base.AcceptConfirm( context ) ) { return false; }

            Result = ( _commandList.GetCurrentValue() == ( int ) ConfirmTag.YES ) ? Choice.ABSORB : Choice.STORE;
            Back();

            return true;
        }
    }
}
