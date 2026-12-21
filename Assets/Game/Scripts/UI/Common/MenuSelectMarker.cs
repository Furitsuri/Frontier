using TMPro;
using UnityEngine;

namespace Frontier.UI
{
    /// <summary>
    /// 選択中のメニュー項目を示す、項目の背後の帯と左側のマーク(指差し)のView。MenuSelectMarker.prefabが持ちます。
    /// 画像・揺れ方(AnimationClip)・項目との間隔は全てプレハブ側で設定し、このクラスは指定された項目に合わせた配置のみを行います。
    /// 帯の色はMenuSelectBandが背景に合わせて決めます。
    /// 各メニューからは、生成と切り替えを担うMenuSelectMarkerHandle経由で使用してください。
    /// </summary>
    [DefaultExecutionOrder( 100 )]  // 各メニューが表示内容を更新した後に配置する
    public class MenuSelectMarker : MonoBehaviour
    {
        [Header( "項目の背後に敷く帯" )]
        [SerializeField] private MenuSelectBand _band;
        [Header( "項目の左側に表示するマーク(揺れは子のAnimatorが行うため、位置はこの親で指定する)" )]
        [SerializeField] private RectTransform _icon;

        [Header( "YES/NO等の確認画面における、選択肢の文字色" )]
        [SerializeField] private Color _selectedOptionColor   = Color.white;
        [SerializeField] private Color _unselectedOptionColor = Color.gray;

        public Color SelectedOptionColor   => _selectedOptionColor;
        public Color UnselectedOptionColor => _unselectedOptionColor;

        [Header( "項目の文字サイズに対する比率" )]
        [SerializeField, Tooltip( "マークの大きさ" )] private float _sizeRatio     = 1.1f;
        [SerializeField, Tooltip( "マークと文字列の間隔" )] private float _gapRatio  = 0.25f;
        [SerializeField, Tooltip( "マークの左側に確保する余白(左右に揺れる幅を含む)" )] private float _marginRatio = 0.35f;
        [SerializeField, Tooltip( "帯の高さ" )] private float _bandHeightRatio      = 1.3f;

        [Header( "メニューが操作対象でない間の、帯の不透明度に掛ける比率" )]
        [SerializeField, Range( 0f, 1f )] private float _inactiveBandAlpha          = 0.25f;

        private TextMeshProUGUI _target         = null;
        private MenuSelectBandRange _bandRange  = MenuSelectBandRange.ROW;
        private bool _isOperable                = true;

        /// <summary>
        /// 指定の文字サイズの項目に対し、文字列の左側に確保すべき幅を取得します
        /// </summary>
        public float GetRequiredWidth( float fontSize ) => fontSize * ( _sizeRatio + _gapRatio + _marginRatio );

        /// <summary>
        /// 指定の項目を選択中として表示します。
        /// 帯が項目の文字列(及び同じ行の値等)より奥に描画されるよう、項目と同じ親の、項目の直前に置きます
        /// </summary>
        public void PointTo( TextMeshProUGUI target, MenuSelectBandRange bandRange )
        {
            bool isChanged = ( _target != target || !gameObject.activeSelf );

            _target     = target;
            _bandRange  = bandRange;

            var parent = target.transform.parent;
            if( transform.parent != parent ) { transform.SetParent( parent, false ); }

            int targetIndex = target.transform.GetSiblingIndex();
            int ownIndex    = transform.GetSiblingIndex();
            if( ownIndex != targetIndex - 1 ) { transform.SetSiblingIndex( ( ownIndex < targetIndex ) ? targetIndex - 1 : targetIndex ); }

            if( !gameObject.activeSelf ) { gameObject.SetActive( true ); }

            // 生成直後の項目はレイアウトが未反映のことがあるため、対象が変わった際は反映させてから配置する
            if( isChanged )
            {
                Canvas.ForceUpdateCanvases();
                _band.RequestColorUpdate();
            }
            Refresh();
        }

        /// <summary>
        /// メニューが操作対象であるかを設定します。操作対象でない間は、マークを隠して帯を薄くします
        /// </summary>
        public void SetOperable( bool isOperable )
        {
            _isOperable = isOperable;
            Refresh();
        }

        /// <summary>
        /// 表示中に項目の位置・文字列・表示の有無が変わる場合(言語の切替等)があるため、毎フレーム配置し直します
        /// </summary>
        private void LateUpdate()
        {
            Refresh();
        }

        private void Refresh()
        {
            // 項目の子ではないため、項目が破棄・非表示にされた場合は合わせて隠す
            bool isVisible = ( _target != null && _target.gameObject.activeInHierarchy );
            SetActive( _band.gameObject, isVisible && _bandRange != MenuSelectBandRange.NONE );
            SetActive( _icon.gameObject, isVisible && _isOperable );
            if( !isVisible ) { return; }

            _band.SetOpacity( _isOperable ? 1f : _inactiveBandAlpha );

            Place();
        }

        private static void SetActive( GameObject obj, bool isActive )
        {
            if( obj.activeSelf != isActive ) { obj.SetActive( isActive ); }
        }

        /// <summary>
        /// 表示されている文字列の範囲を基準に、帯とマークを配置します
        /// </summary>
        private void Place()
        {
            // 自身の原点を親の原点に合わせ、以降は親のローカル座標でそのまま配置する
            transform.localPosition = Vector3.zero;

            float fontSize    = _target.fontSize;
            float textWidth   = _target.preferredWidth;
            float textLeft    = GetTextLeft( textWidth );
            float textCenterY = GetTextCenterY( fontSize );

            // マーク
            float iconSize          = fontSize * _sizeRatio;
            float iconRight         = textLeft - fontSize * _gapRatio;
            _icon.sizeDelta         = Vector2.one * iconSize;
            _icon.anchoredPosition  = new Vector2( iconRight - iconSize * 0.5f, textCenterY );

            // 帯
            if( _bandRange == MenuSelectBandRange.NONE ) { return; }

            float margin    = fontSize * _marginRatio;
            float bandLeft  = iconRight - iconSize - margin;
            float bandRight = textLeft + textWidth + margin;
            // 親がRectTransformを持たない場合(画面を束ねるだけのオブジェクト等)は幅が無いため、項目の範囲に留める
            if( _bandRange == MenuSelectBandRange.ROW && transform.parent is RectTransform parentRect )
            {
                // マークが親の左端からはみ出す場合は、右側も同じだけ広げて左右の釣り合いを取る
                float overflow  = Mathf.Max( 0f, parentRect.rect.xMin - bandLeft );
                bandLeft        = parentRect.rect.xMin - overflow;
                bandRight       = parentRect.rect.xMax + overflow;
            }

            _band.Place( new Vector2( ( bandLeft + bandRight ) * 0.5f, textCenterY ), new Vector2( bandRight - bandLeft, fontSize * _bandHeightRatio ) );
        }

        /// <summary>
        /// 項目の文字揃えに応じた、表示されている文字列の左端の位置(親のローカル座標)を取得します
        /// </summary>
        private float GetTextLeft( float textWidth )
        {
            var rect    = _target.rectTransform.rect;
            float baseX = _target.rectTransform.localPosition.x;

            switch( _target.horizontalAlignment )
            {
                case HorizontalAlignmentOptions.Center:
                case HorizontalAlignmentOptions.Geometry:
                    return baseX + rect.center.x - textWidth * 0.5f;

                case HorizontalAlignmentOptions.Right:
                    return baseX + rect.xMax - textWidth;

                default:
                    return baseX + rect.xMin;
            }
        }

        /// <summary>
        /// 項目の文字揃えに応じた、表示されている文字列の中央の高さ(親のローカル座標)を取得します
        /// </summary>
        private float GetTextCenterY( float fontSize )
        {
            var rect         = _target.rectTransform.rect;
            float baseY      = _target.rectTransform.localPosition.y;
            float lineHeight = fontSize * _target.font.faceInfo.lineHeight / _target.font.faceInfo.pointSize;

            switch( _target.verticalAlignment )
            {
                case VerticalAlignmentOptions.Top:      return baseY + rect.yMax - lineHeight * 0.5f;
                case VerticalAlignmentOptions.Bottom:   return baseY + rect.yMin + lineHeight * 0.5f;
                default:                                return baseY + rect.center.y;
            }
        }
    }
}
