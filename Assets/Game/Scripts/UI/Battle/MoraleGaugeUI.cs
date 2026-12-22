using Frontier.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace Frontier.UI
{
    /// <summary>
    /// 戦闘画面上部に常時表示する、味方(PLAYER)と敵(ENEMY)の士気ゲージです。
    /// 中央の紋章は動かず、味方のゲージは中央から左へ、敵のゲージは中央から右へ、それぞれ独立して伸びます
    /// (一方が高いともう一方が低くなる関係ではなく、両方が高い・低い状態もあり得ます)。
    /// 第三勢力(OTHER)のゲージはありません。
    /// 士気の値自体は持たず、指示された割合の表示のみを担います。見た目と伸びる方向はプレハブ側で設定します。
    /// </summary>
    public class MoraleGaugeUI : UiMonoBehaviour
    {
        [Tooltip( "味方の士気ゲージ。士気の処理が未実装の間は、プレハブに設定したFill Amountがそのまま表示されます" )]
        [SerializeField] private Image _playerFill;
        [Tooltip( "敵の士気ゲージ。士気の処理が未実装の間は、プレハブに設定したFill Amountがそのまま表示されます" )]
        [SerializeField] private Image _enemyFill;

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
        /// <param name="tag">陣営(PLAYERまたはENEMY。それ以外はゲージが無いため何もしません)</param>
        /// <param name="ratio">最大値に対する割合(0で空、1で最大)</param>
        public void SetRatio( CHARACTER_TAG tag, float ratio )
        {
            switch( tag )
            {
                case CHARACTER_TAG.PLAYER:
                    _playerFill.fillAmount = ratio;
                    break;
                case CHARACTER_TAG.ENEMY:
                    _enemyFill.fillAmount = ratio;
                    break;
            }
        }

        /// <summary>
        /// ステージクリア時など、この表示を明示的に隠したい場面で呼び出します。
        /// </summary>
        public void Hide()
        {
            gameObject.SetActive( false );
        }
    }
}
