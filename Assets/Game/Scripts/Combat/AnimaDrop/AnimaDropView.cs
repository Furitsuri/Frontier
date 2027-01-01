using TMPro;
using UnityEngine;

namespace Frontier.Battle
{
    /// <summary>
    /// 倒した敵のタイルに落ちるアニマの表示物です。魂の炎と、その上部に獲得量の数字を表示します。
    /// 見た目(形状・色・大きさ・数字の書体と位置)と上下の動きは、プレハブ側(子オブジェクトとAnimator)で設定してください。
    /// </summary>
    public class AnimaDropView : MonoBehaviour
    {
        [Tooltip( "獲得量の数字" )]
        [SerializeField] private TextMeshPro _amountText;

        /// <summary>
        /// 指定の位置に、獲得量を添えて表示します
        /// </summary>
        /// <param name="standPosition">タイル上の、キャラクターの立ち位置(TileStaticData.CharaStandPos)</param>
        /// <param name="amount">獲得量</param>
        public void Show( in Vector3 standPosition, int amount )
        {
            transform.position  = standPosition;
            _amountText.text    = amount.ToString();
            gameObject.SetActive( true );
        }

        /// <summary>
        /// 非表示にします
        /// </summary>
        public void Hide()
        {
            gameObject.SetActive( false );
        }
    }
}
