using UnityEngine;
using UnityEngine.UI;

namespace Frontier.UI
{
    /// <summary>
    /// 選択中のメニュー項目の背後に敷く帯です。MenuSelectMarker.prefabのBandが持ちます。
    /// 自身より奥に描画されるUIの色を調べ、背景が明るければ暗い帯、暗ければ明るい帯に自動で切り替えます。
    /// 半透明の色を重ねるため、帯は常に背景の色味を残したまま、少し暗く(または明るく)なったものとして見えます。
    /// </summary>
    [RequireComponent( typeof( Image ) )]
    [DefaultExecutionOrder( 110 )]  // MenuSelectMarkerが配置を終えた後に、その位置の背景を調べる
    public class MenuSelectBand : MonoBehaviour
    {
        [Header( "背景に重ねる色(aが重ねる濃さ)" )]
        [SerializeField, Tooltip( "明るい背景の上で使う、暗い帯の色" )] private Color _darkColor    = new Color( 0f, 0f, 0f, 0.5f );
        [SerializeField, Tooltip( "暗い背景の上で使う、明るい帯の色" )] private Color _lightColor   = new Color( 1f, 1f, 1f, 0.06f );

        [Header( "背景の明るさの判定" )]
        [SerializeField, Range( 0f, 1f ), Tooltip( "背景の明るさ(0:黒～1:白)がこの値より低い場合に、明るい帯にする" )] private float _darkBackgroundThreshold = 0.16f;
        [SerializeField, Tooltip( "半透明のメニューの奥に透けて見える、3D空間の色の代わりに使う色(実際の画面の色は調べないため、平均的な色を指定する)" )] private Color _sceneColor = new Color( 0.4f, 0.4f, 0.4f, 1f );

        private Image _image            = null;
        private bool _isColorOutdated   = true;

        private Image Image => ( _image != null ) ? _image : ( _image = GetComponent<Image>() );

        /// <summary>
        /// 帯を配置します
        /// </summary>
        /// <param name="center">帯の中心(親のローカル座標)</param>
        /// <param name="size">帯の大きさ</param>
        public void Place( Vector2 center, Vector2 size )
        {
            Image.rectTransform.sizeDelta        = size;
            Image.rectTransform.anchoredPosition = center;
        }

        /// <summary>
        /// 帯の色に掛ける不透明度の比率を設定します
        /// </summary>
        public void SetOpacity( float opacity )
        {
            Image.canvasRenderer.SetAlpha( opacity );
        }

        /// <summary>
        /// 背景に合わせた色の更新を要求します。敷く項目が変わった際に呼び出してください。
        /// 同じフレーム内で後から表示される背景(暗幕等)も含めて判定できるよう、実際の更新はLateUpdateで行います
        /// </summary>
        public void RequestColorUpdate()
        {
            _isColorOutdated = true;
        }

        private void OnEnable()
        {
            RequestColorUpdate();
        }

        private void LateUpdate()
        {
            // Canvasごと非表示にされている間は背景を調べられないため、再び表示されるまで更新を持ち越す
            if( !_isColorOutdated || Image.canvas == null ) { return; }
            _isColorOutdated = false;

            float brightness = UiBackgroundColorSampler.Sample( Image, _sceneColor ).grayscale;
            Image.color = ( brightness < _darkBackgroundThreshold ) ? _lightColor : _darkColor;
        }
    }
}
