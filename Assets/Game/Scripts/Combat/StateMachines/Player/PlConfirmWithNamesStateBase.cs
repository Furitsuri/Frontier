using Frontier.StateMachine;
using Zenject;

namespace Frontier.Battle
{
    /// <summary>
    /// 影響を受けるキャラクターの名前を示した上で、行動の可否を選択させる確認ステートの基底クラスです。
    /// 対象キャラクター名の配列(string[])を遷移コンテキストとして受け取り、選択結果は Confirmed で呼び出し元に伝えます。
    /// </summary>
    public abstract class PlConfirmWithNamesStateBase : ConfirmPhaseStateBase
    {
        private const string NAME_SEPARATOR = ", ";

        [Inject] private ILocalizationService _localization = null;

        private string[] _characterNames = null;

        public bool Confirmed { get; private set; } = false;

        /// <summary>
        /// 確認の文章のテキストキー({0}にキャラクター名が入る書式文字列)
        /// </summary>
        protected abstract LocKey MessageKey { get; }

        public override void Init( object context )
        {
            base.Init( context );

            Confirmed = false;

            _characterNames = null;
            ReceiveContext( ref _characterNames, context );

            string names = ( null != _characterNames ) ? string.Join( NAME_SEPARATOR, _characterNames ) : string.Empty;
            ( _confirmPresenter as BattleRoutinePresenter )?.SetConfirmMessage( string.Format( _localization.Get( MessageKey ), names ) );
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !base.AcceptConfirm( context ) ) { return false; }

            Confirmed = ( _commandList.GetCurrentValue() == ( int ) ConfirmTag.YES );
            Back();

            return true;
        }
    }
}
