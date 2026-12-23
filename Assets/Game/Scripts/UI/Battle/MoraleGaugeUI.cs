using Frontier.Entities;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Frontier.UI
{
    /// <summary>
    /// 戦闘画面上部に常時表示する、味方(PLAYER)と敵(ENEMY)の士気ゲージです。
    /// 味方のゲージは中央から左へ、敵のゲージは中央から右へ、それぞれ独立して伸びます
    /// (一方が高いともう一方が低くなる関係ではなく、両方が高い・低い状態もあり得ます)。
    /// 中央には動かない枠を置き、左半分に味方、右半分に敵の士気レベルをローマ数字の画像で表示します。
    /// 枠の周囲には、陣営ごとの士気レベルに応じた激しさのエフェクトを常に表示します(レベル0でも弱く表示します)。
    /// 第三勢力(OTHER)の表示はありません。
    /// 士気の値自体は持たず、指示された割合・レベルの表示のみを担います。見た目と伸びる方向はプレハブ側で設定します。
    /// </summary>
    public class MoraleGaugeUI : UiMonoBehaviour
    {
        /// <summary>
        /// 1つの陣営の士気を表示する部品です
        /// </summary>
        [Serializable]
        private class SideView
        {
            [Tooltip( "士気ゲージ。Fill Amountは戦闘開始時に士気の初期値で上書きされます" )]
            public Image Fill;
            [Tooltip( "士気レベルが上がる位置を示す目盛り。先頭からレベル2、3の順に設定します(レベル1と最大のレベルはゲージの両端のため不要です)。" +
                      "Fillの子とし、位置は戦闘開始時に士気レベルの閾値に合わせられます" )]
            public RectTransform[] LevelTicks;
            [Tooltip( "士気レベルのローマ数字。画像は士気レベルに応じて差し替えられます" )]
            public Image LevelNumeral;
            [Tooltip( "枠の周囲のエフェクト。色はこのImageのColorで、激しさは士気レベルごとのマテリアルで設定します" )]
            public Image LevelEffect;
        }

        /// <summary>
        /// 1つの士気レベルの見た目です(両陣営共通)
        /// </summary>
        [Serializable]
        private class LevelAppearance
        {
            [Tooltip( "ローマ数字の画像。未設定の場合は何も表示しません(レベル0用)" )]
            public Sprite Numeral;
            [Tooltip( "枠の周囲のエフェクトのマテリアル" )]
            public Material Effect;
        }

        [SerializeField] private SideView _player;
        [SerializeField] private SideView _enemy;
        [Tooltip( "士気レベルごとの見た目。先頭からレベル0、1、2、3、4の順に設定します" )]
        [SerializeField] private LevelAppearance[] _levels;

        /// <summary>
        /// UiMonoBehaviour.Setup()の既定実装はgameObjectを非表示にするため、
        /// 常時表示とするこのUIではSetup完了時点で表示状態へ戻します。
        /// </summary>
        public override void Setup()
        {
            base.Setup();

            gameObject.SetActive( true );
        }

        /// <summary>
        /// 指定した陣営の士気ゲージの割合を設定します
        /// </summary>
        /// <param name="tag">陣営(PLAYERまたはENEMY)</param>
        /// <param name="ratio">最大値に対する割合(0で空、1で最大)</param>
        public void SetRatio( CHARACTER_TAG tag, float ratio )
        {
            GetSide( tag ).Fill.fillAmount = ratio;
        }

        /// <summary>
        /// 指定した士気レベルの目盛りの位置を、両陣営とも設定します
        /// </summary>
        /// <param name="level">士気レベル(2～MORALE_LEVEL_MAX - 1)</param>
        /// <param name="ratio">ゲージの最大値に対する割合(0で中央側の端、1で外側の端)</param>
        public void SetLevelTickRatio( int level, float ratio )
        {
            SetTickRatio( _player.LevelTicks[level - 2], ratio );
            SetTickRatio( _enemy.LevelTicks[level - 2], ratio );
        }

        /// <summary>
        /// 指定した陣営の士気レベルの表示(ローマ数字とエフェクト)を設定します
        /// </summary>
        /// <param name="tag">陣営(PLAYERまたはENEMY)</param>
        /// <param name="level">士気レベル(0～MORALE_LEVEL_MAX)</param>
        public void SetLevel( CHARACTER_TAG tag, int level )
        {
            var side        = GetSide( tag );
            var appearance  = _levels[level];

            side.LevelNumeral.sprite    = appearance.Numeral;
            side.LevelNumeral.enabled   = appearance.Numeral != null;
            side.LevelEffect.material   = appearance.Effect;
        }

        /// <summary>
        /// ステージクリア時など、この表示を明示的に隠したい場面で呼び出します。
        /// </summary>
        public void Hide()
        {
            gameObject.SetActive( false );
        }

        private static void SetTickRatio( RectTransform tick, float ratio )
        {
            // ゲージは右端が最小(敵側は親ごと左右反転)のため、右端からの割合とする
            tick.anchorMin = new Vector2( 1f - ratio, tick.anchorMin.y );
            tick.anchorMax = new Vector2( 1f - ratio, tick.anchorMax.y );
        }

        private SideView GetSide( CHARACTER_TAG tag )
        {
            switch( tag )
            {
                case CHARACTER_TAG.PLAYER:  return _player;
                case CHARACTER_TAG.ENEMY:   return _enemy;
                default:                    throw new ArgumentOutOfRangeException( nameof( tag ), tag, "士気の表示が無い陣営です" );
            }
        }
    }
}
