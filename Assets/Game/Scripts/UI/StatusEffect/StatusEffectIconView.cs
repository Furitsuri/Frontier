using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Frontier.UI
{
    /// <summary>
    /// キャラクターに付与されている状態異常のアイコンを表示します。
    /// 複数の状態異常が付与されている場合は、一定時間おきに表示するアイコンを切り替えます。
    /// 自身のImageを全ての状態異常に共通の下地(赤い丸枠+黒地)とし、子のImage(_iconImage)に状態異常ごとのアイコンを重ねます。
    /// 位置・大きさ・下地の画像はオブジェクト側で設定し、表示するアイコンの一覧・切り替えの間隔はPresenterから指示されます。
    /// このクラスは、指示されたアイコンの表示と、その切り替えのみを担います。
    /// </summary>
    [RequireComponent( typeof( Image ) )]
    public class StatusEffectIconView : MonoBehaviour
    {
        [Tooltip( "状態異常ごとのアイコンを表示するImage。下地(自身のImage)の子として配置します" )]
        [SerializeField] private Image _iconImage = null;

        private readonly List<Sprite> _icons = new List<Sprite>();
        private Image _badgeImage       = null;
        private float _switchInterval   = 1f;
        private float _elapsed          = 0f;
        private int _index              = 0;
        private bool _isSuppressed      = false;

        /// <summary>
        /// 表示するアイコンの一覧を設定します。空の場合は何も表示しません。
        /// 表示中のアイコンが新しい一覧にも含まれる場合は、そのアイコンの表示を続けます
        /// </summary>
        /// <param name="icons">表示するアイコン(この順に切り替えます)</param>
        /// <param name="switchInterval">アイコンを切り替える間隔(秒)</param>
        public void SetIcons( IReadOnlyList<Sprite> icons, float switchInterval )
        {
            Sprite current = ( _index < _icons.Count ) ? _icons[_index] : null;

            _icons.Clear();
            _icons.AddRange( icons );
            _switchInterval = Mathf.Max( 0.1f, switchInterval );

            int index = ( current != null ) ? _icons.IndexOf( current ) : -1;
            if( index < 0 )
            {
                _index   = 0;
                _elapsed = 0f;
            }
            else
            {
                _index = index;
            }

            Apply();
        }

        /// <summary>
        /// アイコンの表示を一時的に抑止するかを設定します(同じ位置に、より優先度の高い表示を行う場合に使用します)
        /// </summary>
        public void SetSuppressed( bool isSuppressed )
        {
            if( _isSuppressed == isSuppressed ) { return; }

            _isSuppressed = isSuppressed;
            Apply();
        }

        private void Update()
        {
            if( _icons.Count <= 1 ) { return; }

            // 戦闘の早送り(timeScaleの変更)の影響を受けずに読める間隔とするため、unscaledDeltaTimeを用いる
            _elapsed += Time.unscaledDeltaTime;
            if( _elapsed < _switchInterval ) { return; }

            _elapsed -= _switchInterval;
            _index    = ( _index + 1 ) % _icons.Count;
            Apply();
        }

        private void Apply()
        {
            if( _badgeImage == null ) { _badgeImage = GetComponent<Image>(); }

            bool isVisible = !_isSuppressed && 0 < _icons.Count;
            _badgeImage.enabled = isVisible;
            if( _iconImage != null )
            {
                _iconImage.enabled = isVisible;
                if( isVisible ) { _iconImage.sprite = _icons[_index]; }
            }
        }
    }
}
