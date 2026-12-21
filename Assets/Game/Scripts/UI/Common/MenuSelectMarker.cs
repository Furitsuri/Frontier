using TMPro;
using UnityEngine;

namespace Frontier.UI
{
    /// <summary>
    /// 選択中のメニュー項目の左側に表示するマーク(指差し)のView。MenuSelectMarker.prefabが持ちます。
    /// 画像・揺れ方(AnimationClip)・項目との間隔は全てプレハブ側で設定し、このクラスは指定された項目の文字列の左隣への配置のみを行います。
    /// 各メニューからは、生成と切り替えを担うMenuSelectMarkerHandle経由で使用してください。
    /// </summary>
    public class MenuSelectMarker : MonoBehaviour
    {
        [Header( "項目の文字サイズに対する比率" )]
        [SerializeField, Tooltip( "マークの大きさ" )] private float _sizeRatio     = 1.1f;
        [SerializeField, Tooltip( "マークと文字列の間隔" )] private float _gapRatio  = 0.25f;
        [SerializeField, Tooltip( "マークの左側に確保する余白(左右に揺れる幅を含む)" )] private float _marginRatio = 0.35f;

        private TextMeshProUGUI _target = null;
        private RectTransform _rectTransform = null;

        /// <summary>
        /// 指定の文字サイズの項目に対し、文字列の左側に確保すべき幅を取得します
        /// </summary>
        public float GetRequiredWidth( float fontSize ) => fontSize * ( _sizeRatio + _gapRatio + _marginRatio );

        /// <summary>
        /// 指定の項目の左隣に表示します。項目の子とすることで、項目の移動・表示・非表示に追従します
        /// </summary>
        public void PointTo( TextMeshProUGUI target )
        {
            if( _target != target || transform.parent != target.transform )
            {
                _target = target;
                transform.SetParent( target.transform, false );
            }

            Place();
            if( !gameObject.activeSelf ) { gameObject.SetActive( true ); }
        }

        /// <summary>
        /// 表示中に項目の文字列が変わる場合(言語の切替等)があるため、毎フレーム配置し直します
        /// </summary>
        private void LateUpdate()
        {
            if( _target != null ) { Place(); }
        }

        /// <summary>
        /// 項目の文字揃えに応じて、表示されている文字列の左端に合わせて配置します。
        /// 項目の大きさはレイアウトによって後から決まる場合があるため、座標を直接求めず、アンカーで基準の辺を指定します
        /// </summary>
        private void Place()
        {
            if( _rectTransform == null ) { _rectTransform = ( RectTransform ) transform; }

            float fontSize   = _target.fontSize;
            float textWidth  = _target.preferredWidth;
            float lineHeight = fontSize * _target.font.faceInfo.lineHeight / _target.font.faceInfo.pointSize;

            float anchorX = 0f, textLeft = 0f;
            switch( _target.horizontalAlignment )
            {
                case HorizontalAlignmentOptions.Center:
                case HorizontalAlignmentOptions.Geometry:
                    anchorX  = 0.5f;
                    textLeft = -textWidth * 0.5f;
                    break;

                case HorizontalAlignmentOptions.Right:
                    anchorX  = 1f;
                    textLeft = -textWidth;
                    break;
            }

            float anchorY = 0.5f, textCenterY = 0f;
            switch( _target.verticalAlignment )
            {
                case VerticalAlignmentOptions.Top:
                    anchorY     = 1f;
                    textCenterY = -lineHeight * 0.5f;
                    break;

                case VerticalAlignmentOptions.Bottom:
                    anchorY     = 0f;
                    textCenterY = lineHeight * 0.5f;
                    break;
            }

            var anchor = new Vector2( anchorX, anchorY );
            _rectTransform.anchorMin        = anchor;
            _rectTransform.anchorMax        = anchor;
            _rectTransform.pivot            = new Vector2( 1f, 0.5f );
            _rectTransform.sizeDelta        = Vector2.one * ( fontSize * _sizeRatio );
            _rectTransform.anchoredPosition = new Vector2( textLeft - fontSize * _gapRatio, textCenterY );
        }
    }
}
