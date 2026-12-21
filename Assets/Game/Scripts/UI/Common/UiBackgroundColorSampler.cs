using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Frontier.UI
{
    /// <summary>
    /// UIの背後に見えている色を調べる共通処理です。
    /// 画面の画素を読み取るとGPUの処理待ちが発生し、調べたいUI自身の色も混ざってしまうため、
    /// 奥に描画されているUIの色を、描画順に重ね合わせて計算します。
    /// 毎フレームではなく、表示内容が変わった際にのみ呼び出してください。
    /// </summary>
    public static class UiBackgroundColorSampler
    {
        private const int TEXTURE_SAMPLE_SIZE = 16;     // 画像の平均色を求める際に縮小する大きさ

        private static readonly Dictionary<int, Color> _spriteColors = new Dictionary<int, Color>();    // 画像毎の平均色(キーはSpriteのInstanceID)

        /// <summary>
        /// 指定のUIの中心の位置で、そのUIより奥に見えている色を取得します
        /// </summary>
        /// <param name="target">対象のUI(自身の色は含まない)</param>
        /// <param name="sceneColor">UIの奥にある3D空間の色として扱う色</param>
        public static Color Sample( Graphic target, Color sceneColor )
        {
            var targetRect      = target.rectTransform;
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint( GetCamera( target.canvas ), targetRect.TransformPoint( targetRect.rect.center ) );

            // 色の重ね合わせは、実際の描画と同じくリニア空間で行う
            Color result = sceneColor.linear;
            foreach( var graphic in GetGraphicsInDrawOrder().TakeWhile( graphic => graphic != target ) )
            {
                if( !IsBackground( graphic, screenPoint ) ) { continue; }

                Color color = graphic.color.linear * GetTextureColor( graphic );
                color.a    *= graphic.canvasRenderer.GetAlpha();
                result      = Color.Lerp( result, color, color.a );
            }

            result.a = 1f;
            return result.gamma;
        }

        /// <summary>
        /// 画面に描画される全てのUIを、奥から手前の順に取得します
        /// </summary>
        private static IEnumerable<Graphic> GetGraphicsInDrawOrder()
        {
            // 同じCanvas内ではヒエラルキーの順に描画される。OrderByは同順の要素の並びを保つ
            return Object.FindObjectsOfType<Canvas>()
                .Where( canvas => canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace )
                .SelectMany( canvas => canvas.GetComponentsInChildren<Graphic>() )
                .Where( graphic => graphic.canvas != null )
                .Select( graphic => ( graphic, canvas: GetSortingCanvas( graphic.canvas ) ) )
                .OrderBy( pair => pair.canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay )
                .ThenBy( pair => SortingLayer.GetLayerValueFromID( pair.canvas.sortingLayerID ) )
                .ThenBy( pair => pair.canvas.sortingOrder )
                .Select( pair => pair.graphic );
        }

        /// <summary>
        /// 描画順を決めているCanvas(入れ子の場合、独自の描画順を持つ最も近い親)を取得します
        /// </summary>
        private static Canvas GetSortingCanvas( Canvas canvas )
        {
            while( !canvas.isRootCanvas && !canvas.overrideSorting )
            {
                canvas = canvas.transform.parent.GetComponentInParent<Canvas>();
            }

            return canvas;
        }

        private static Camera GetCamera( Canvas canvas )
        {
            var root = canvas.rootCanvas;
            return ( root.renderMode == RenderMode.ScreenSpaceOverlay ) ? null : root.worldCamera;
        }

        /// <summary>
        /// 指定の位置に、面として見えているUIか否かを取得します
        /// </summary>
        private static bool IsBackground( Graphic graphic, Vector2 screenPoint )
        {
            if( !( graphic is Image || graphic is RawImage ) ) { return false; }     // 文字は背景として扱わない
            if( !graphic.isActiveAndEnabled || !graphic.canvas.isActiveAndEnabled || graphic.canvasRenderer.cull ) { return false; }
            if( graphic.TryGetComponent<Mask>( out var mask ) && mask.enabled && !mask.showMaskGraphic ) { return false; }

            return RectTransformUtility.RectangleContainsScreenPoint( graphic.rectTransform, screenPoint, GetCamera( graphic.canvas ) );
        }

        /// <summary>
        /// UIに設定されている画像の平均色(リニア空間)を取得します
        /// </summary>
        private static Color GetTextureColor( Graphic graphic )
        {
            if( graphic is RawImage rawImage )
            {
                // 実行時に内容が変わる画像(RenderTexture)があるため、結果は保持しない
                return ( rawImage.texture == null ) ? Color.white : CalcAverageColor( rawImage.texture, rawImage.uvRect );
            }

            var sprite = ( ( Image ) graphic ).overrideSprite;
            if( sprite == null ) { return Color.white; }

            if( !_spriteColors.TryGetValue( sprite.GetInstanceID(), out var color ) )
            {
                var rect = sprite.textureRect;
                var size = new Vector2( sprite.texture.width, sprite.texture.height );
                color    = CalcAverageColor( sprite.texture, new Rect( rect.position / size, rect.size / size ) );
                _spriteColors.Add( sprite.GetInstanceID(), color );
            }

            return color;
        }

        /// <summary>
        /// 画像の指定範囲の平均色(リニア空間)を計算します。
        /// 角丸や縁取りの影響を受けないよう、範囲の中央の半分のみを対象とします
        /// </summary>
        private static Color CalcAverageColor( Texture texture, Rect uvRect )
        {
            var renderTexture   = RenderTexture.GetTemporary( TEXTURE_SAMPLE_SIZE, TEXTURE_SAMPLE_SIZE, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB );
            var readable        = new Texture2D( TEXTURE_SAMPLE_SIZE, TEXTURE_SAMPLE_SIZE, TextureFormat.RGBA32, false );
            var previous        = RenderTexture.active;

            // 読み取り不可の設定の画像も扱えるよう、GPUで縮小してから読み取る
            Graphics.Blit( texture, renderTexture, uvRect.size * 0.5f, uvRect.position + uvRect.size * 0.25f );
            RenderTexture.active = renderTexture;
            readable.ReadPixels( new Rect( 0, 0, TEXTURE_SAMPLE_SIZE, TEXTURE_SAMPLE_SIZE ), 0, 0 );
            RenderTexture.active = previous;

            // 透明な部分の色が混ざらないよう、不透明度で重み付けする
            Color sum = Color.clear;
            var pixels = readable.GetPixels();
            foreach( var pixel in pixels )
            {
                Color linear = pixel.linear;
                sum += new Color( linear.r * linear.a, linear.g * linear.a, linear.b * linear.a, linear.a );
            }

            RenderTexture.ReleaseTemporary( renderTexture );
            Object.Destroy( readable );

            if( sum.a <= 0f ) { return Color.clear; }
            return new Color( sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a / pixels.Length );
        }
    }
}
