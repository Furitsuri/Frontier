using Frontier.Battle;
using Frontier.Combat;
using Frontier.Entities;
using Frontier.StateMachine;
using System.Collections.Generic;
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
        [Inject] private MoraleHandler _moraleHdlr                      = null;
        [Inject] private MoraleCooperativeLimiter _cooperativeLimiter   = null;

        public void Setup()
        {
            _moraleHdlr.OnChanged += Refresh;
            PlaceLevelTicks();
        }

        /// <summary>
        /// 士気の変動量を、変動した陣営のゲージに分かりやすく表示します(数値と、変動分が伸び縮みするゲージ)。
        /// 士気を変動させた後に呼び出してください
        /// </summary>
        /// <param name="tag">変動した陣営</param>
        /// <param name="amount">実際に変動した量(正の値で上昇、負の値で下降)</param>
        public void PlayChange( CHARACTER_TAG tag, int amount )
        {
            float ratio = _moraleHdlr.GetMoraleRatio( tag );
            _uiSystem.BattleUi.MoraleGauge.PlayChange( tag, ratio - ( float ) amount / MORALE_MAX, ratio, ToChangeText( amount ), 0 < amount );
        }

        /// <summary>
        /// 士気の変動の表示中であるかを取得します
        /// </summary>
        public bool IsPlayingChange => _uiSystem.BattleUi.MoraleGauge.IsPlayingChange;

        /// <summary>
        /// スキルを使用した場合の士気の変動量を、使用前の予測として士気ゲージに点滅表示します。
        /// 変動しない場合(変動の無いスキル、既に上限・下限に達している場合等)は、表示中の予測を解除します
        /// </summary>
        /// <param name="tag">スキルの使用者の陣営</param>
        /// <param name="skillIDs">使用するスキル(連携の場合は参加者全員分)</param>
        public void ShowPredictedChange( CHARACTER_TAG tag, IEnumerable<ActiveSkillID> skillIDs )
        {
            ClearPredictedChange();

            int amount = _moraleHdlr.PredictChange( tag, ActiveSkillsData.GetTotalMoraleChange( skillIDs ) );
            if( 0 == amount ) { return; }

            float ratio = _moraleHdlr.GetMoraleRatio( tag );
            _uiSystem.BattleUi.MoraleGauge.ShowPrediction( tag, ratio, ratio + ( float ) amount / MORALE_MAX, ToChangeText( amount ), 0 < amount );
        }

        /// <summary>
        /// ShowPredictedChangeによる予測の表示を解除します
        /// </summary>
        public void ClearPredictedChange()
        {
            _uiSystem.BattleUi.MoraleGauge.ClearPrediction();
        }

        private static string ToChangeText( int amount ) => amount.ToString( "+0;-0" );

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
        /// 両陣営の士気ゲージ・士気レベルと、その効果の表示を、現在の士気に合わせて更新します
        /// </summary>
        private void Refresh()
        {
            RefreshSide( CHARACTER_TAG.PLAYER );
            RefreshSide( CHARACTER_TAG.ENEMY );

            // 連携を行うのは味方のみのため、敵には表示しない
            _uiSystem.BattleUi.MoraleGauge.SetCooperativeLimit( CHARACTER_TAG.PLAYER, _cooperativeLimiter.GetMaxParticipants() );
        }

        private void RefreshSide( CHARACTER_TAG tag )
        {
            var moraleGauge = _uiSystem.BattleUi.MoraleGauge;
            moraleGauge.SetRatio( tag, _moraleHdlr.GetMoraleRatio( tag ) );
            moraleGauge.SetLevel( tag, _moraleHdlr.GetMoraleLevel( tag ) );

            RefreshMagnification( tag, MoraleEffectRowType.ATK, PassiveEffectType.ATK_MAGNIFICATION );
            RefreshMagnification( tag, MoraleEffectRowType.DEF, PassiveEffectType.DEF_MAGNIFICATION );

            float recovery = MoraleEffectsData.GetValue( PassiveEffectType.SKILL_GAUGE_RECOVERY, _moraleHdlr.GetMoraleLevel( tag ) );
            moraleGauge.SetEffect( tag, MoraleEffectRowType.SKILL_GAUGE_RECOVERY, ToChangeText( ( int ) recovery ), recovery );
        }

        /// <summary>
        /// 士気レベルによる能力の倍率の表示を更新します(例: 1.5倍であれば「x1.5」)
        /// </summary>
        private void RefreshMagnification( CHARACTER_TAG tag, MoraleEffectRowType rowType, PassiveEffectType effectType )
        {
            float change = MoraleEffectsData.GetValue( effectType, _moraleHdlr.GetMoraleLevel( tag ) );
            _uiSystem.BattleUi.MoraleGauge.SetEffect( tag, rowType, $"x{1f + change:0.##}", change );
        }
    }
}
