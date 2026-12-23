using Frontier.Battle;
using Frontier.Entities;
using Frontier.StateMachine;
using Zenject;
using static Constants;

namespace Frontier.UI
{
    /// <summary>
    /// 画面上部の士気ゲージに、各陣営の士気と士気レベルを表示するPresenterです。
    /// シーケンス中(戦闘ルーチンの一時停止中)の士気の変化も反映できるよう、毎フレームの更新ではなく変化の通知(MoraleHandler.OnChanged)を契機に更新します。
    /// </summary>
    public class MoralePresenter : PhasePresenterBase
    {
        [Inject] private MoraleHandler _moraleHdlr = null;

        public void Setup()
        {
            _moraleHdlr.OnChanged += Refresh;
            PlaceLevelTicks();
        }

        /// <summary>
        /// ゲージの目盛りを、士気レベルが上がる士気の値の位置に合わせます。
        /// レベル1(士気が1以上)と最大のレベルになる位置はゲージの両端のため、目盛りはありません
        /// </summary>
        private void PlaceLevelTicks()
        {
            for( int level = 2; level < MORALE_LEVEL_MAX; ++level )
            {
                float ratio = ( float ) MoraleHandler.GetMinMoraleOfLevel( level ) / MORALE_MAX;
                _uiSystem.BattleUi.MoraleGauge.SetLevelTickRatio( level, ratio );
            }
        }

        /// <summary>
        /// 両陣営の士気ゲージと士気レベルの表示を、現在の士気に合わせて更新します
        /// </summary>
        private void Refresh()
        {
            RefreshSide( CHARACTER_TAG.PLAYER );
            RefreshSide( CHARACTER_TAG.ENEMY );
        }

        private void RefreshSide( CHARACTER_TAG tag )
        {
            var moraleGauge = _uiSystem.BattleUi.MoraleGauge;
            moraleGauge.SetRatio( tag, _moraleHdlr.GetMoraleRatio( tag ) );
            moraleGauge.SetLevel( tag, _moraleHdlr.GetMoraleLevel( tag ) );
        }
    }
}
