using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Frontier.UI
{
    /// <summary>
    /// キャラクターに付与されている状態異常のアイコンを表示します。
    /// 複数のアイコンがある場合は、一定時間おきに表示するアイコンを切り替えます。
    /// 自身のImageを全ての状態異常に共通の下地(赤い丸枠+黒地)とし、子のImage(_iconImage)に状態異常ごとのアイコンを重ねます。
    /// また、状態異常とは別に、下地を含んだアイコン(撃破確定アイコン等)を切り替えの先頭に加えることが出来ます(SetLeadingIcon)。
    /// こちらは共通の下地を重ねず、下地の位置・大きさにそのまま表示します。
    /// 位置・大きさ・下地の画像はオブジェクト側で設定し、表示するアイコンの一覧・切り替えの間隔は指示されます。
    /// このクラスは、指示されたアイコンの表示と、その切り替えのみを担います。
    /// </summary>
    [RequireComponent( typeof( Image ) )]
    public class StatusEffectIconView : MonoBehaviour
    {
        [Tooltip( "状態異常ごとのアイコンを表示するImage。下地(自身のImage)の子として配置します" )]
        [SerializeField] private Image _iconImage = null;

        private readonly List<Sprite> _icons = new List<Sprite>();  // 共通の下地に重ねるアイコン
        private Sprite _leadingIcon     = null;     // 切り替えの先頭に加える、下地を含んだアイコン(無い場合はnull)
        private Image _badgeImage       = null;
        private Sprite _badgeSprite     = null;     // オブジェクト側で設定された共通の下地
        private float _switchInterval   = 1f;
        private float _elapsed          = 0f;
        private int _index              = 0;        // 表示中のアイコン(先頭のアイコンがある場合は、それを0番目とする)

        private int Count => ( _leadingIcon != null ? 1 : 0 ) + _icons.Count;

        /// <summary>
        /// 共通の下地に重ねて表示するアイコンの一覧を設定します。
        /// 表示中のアイコンが新しい一覧にも含まれる場合は、そのアイコンの表示を続けます
        /// </summary>
        /// <param name="icons">表示するアイコン(この順に切り替えます)</param>
        /// <param name="switchInterval">アイコンを切り替える間隔(秒)</param>
        public void SetIcons( IReadOnlyList<Sprite> icons, float switchInterval )
        {
            Sprite current = GetSprite( _index );

            _icons.Clear();
            _icons.AddRange( icons );
            _switchInterval = Mathf.Max( 0.1f, switchInterval );

            ShowOrRestart( current );
        }

        /// <summary>
        /// 切り替えの先頭に加える、下地を含んだアイコンを設定します。nullを渡すと取り除きます。
        /// 加えた時点で、そのアイコンから表示し直します
        /// </summary>
        public void SetLeadingIcon( Sprite icon )
        {
            if( _leadingIcon == icon ) { return; }

            Sprite current  = GetSprite( _index );
            _leadingIcon    = icon;

            if( icon != null ) { ShowOrRestart( null ); }
            else { ShowOrRestart( current ); }
        }

        private void Update()
        {
            if( Count <= 1 ) { return; }

            // 戦闘の早送り(timeScaleの変更)の影響を受けずに読める間隔とするため、unscaledDeltaTimeを用いる
            _elapsed += Time.unscaledDeltaTime;
            if( _elapsed < _switchInterval ) { return; }

            _elapsed -= _switchInterval;
            _index    = ( _index + 1 ) % Count;
            Apply();
        }

        /// <summary>
        /// 指定のアイコンが一覧に含まれていればその表示を続け、含まれていなければ先頭から表示し直します
        /// </summary>
        private void ShowOrRestart( Sprite current )
        {
            int index = -1;
            for( int i = 0; current != null && i < Count; ++i )
            {
                if( GetSprite( i ) == current ) { index = i; break; }
            }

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

        private Sprite GetSprite( int index )
        {
            if( _leadingIcon != null )
            {
                if( index == 0 ) { return _leadingIcon; }
                --index;
            }

            return ( 0 <= index && index < _icons.Count ) ? _icons[index] : null;
        }

        private void Apply()
        {
            if( _badgeImage == null )
            {
                _badgeImage  = GetComponent<Image>();
                _badgeSprite = _badgeImage.sprite;
            }

            bool isVisible  = 0 < Count;
            bool isLeading  = isVisible && _leadingIcon != null && _index == 0;

            _badgeImage.enabled = isVisible;
            _badgeImage.sprite  = isLeading ? _leadingIcon : _badgeSprite;
            if( _iconImage != null )
            {
                _iconImage.enabled = isVisible && !isLeading;
                if( _iconImage.enabled ) { _iconImage.sprite = GetSprite( _index ); }
            }
        }
    }
}
