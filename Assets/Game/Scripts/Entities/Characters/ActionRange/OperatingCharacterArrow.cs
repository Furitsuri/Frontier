using UnityEngine;

namespace Frontier.Entities
{
    /// <summary>
    /// 移動操作中のキャラクターの頭上に表示し、「今動かしているのはこのキャラクターである」ことを示す矢印です。
    /// 位置はキャラクターに追従させます。見た目(形状・色)と上下の動きはプレハブ側(子オブジェクトのモデルとAnimator)で設定してください。
    /// 表示・非表示の切り替えはOperatingCharacterArrowDisplayから行います。
    /// </summary>
    public class OperatingCharacterArrow : MonoBehaviour
    {
        [Tooltip( "キャラクターの足元からの高さ。頭上のHPゲージに重ならない高さにしてください" )]
        [SerializeField] private float _heightOffset = 2.2f;

        private Transform _target = null;

        /// <summary>
        /// 指定キャラクターの頭上に表示します
        /// </summary>
        public void Show( Character character )
        {
            _target = character.transform;
            SyncPosition();
            gameObject.SetActive( true );
        }

        /// <summary>
        /// 非表示にします
        /// </summary>
        public void Hide()
        {
            _target = null;
            gameObject.SetActive( false );
        }

        private void LateUpdate()
        {
            // 対象が破棄された場合は表示を止める
            if( null == _target )
            {
                Hide();
                return;
            }

            SyncPosition();
        }

        private void SyncPosition()
        {
            transform.position = _target.position + Vector3.up * _heightOffset;
        }
    }
}
