using Frontier.Battle;
using Frontier.Entities;
using Frontier.StateMachine;
using Zenject;

namespace Frontier.UI
{
    /// <summary>
    /// 画面上部の士気ゲージに、各陣営の士気を表示するPresenterです。
    /// シーケンス中(戦闘ルーチンの一時停止中)の士気の変化も反映できるよう、毎フレームの更新ではなく変化の通知(MoraleHandler.OnChanged)を契機に更新します。
    /// </summary>
    public class MoralePresenter : PhasePresenterBase
    {
        [Inject] private MoraleHandler _moraleHdlr = null;

        public void Setup()
        {
            _moraleHdlr.OnChanged += Refresh;
        }

        /// <summary>
        /// 両陣営の士気ゲージを、現在の士気に合わせて更新します
        /// </summary>
        private void Refresh()
        {
            var moraleGauge = _uiSystem.BattleUi.MoraleGauge;
            moraleGauge.SetRatio( CHARACTER_TAG.PLAYER, _moraleHdlr.GetMoraleRatio( CHARACTER_TAG.PLAYER ) );
            moraleGauge.SetRatio( CHARACTER_TAG.ENEMY,  _moraleHdlr.GetMoraleRatio( CHARACTER_TAG.ENEMY ) );
        }
    }
}
