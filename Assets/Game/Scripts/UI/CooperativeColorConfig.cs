using UnityEngine;
using UnityEngine.Serialization;

namespace Frontier.UI
{
    /// <summary>
    /// 連携に関する表示色の設定です(デザイナーがInspector上で調整するためのアセット)。
    /// 連携のテーマカラーは青で統一し、連携に関わる表示(スキルゲージの上乗せ分の点滅、予約者のふちの色、連携演出の渦)はすべてこの色を用います。
    /// Resources.Load で読み込み、Instance から参照します(初回参照時に一度だけ読み込みます)。
    /// </summary>
    [CreateAssetMenu( fileName = "CooperativeColorConfig", menuName = "Frontier/UI/CooperativeColorConfig" )]
    public class CooperativeColorConfig : ScriptableObject
    {
        // Resources配下からの読み込みパス
        public const string RESOURCE_PATH = "Config/CooperativeColorConfig";

        [Tooltip( "連携のテーマカラー。スキルゲージの上乗せ分の点滅(通常の消費分は緑)、連携予約したキャラクターのふちの色、連携演出の渦の色、連携予約したキャラクターから対象への放物線の色に用います" )]
        [FormerlySerializedAs( "_surchargeGaugeBlinkColor" )]
        [SerializeField] private Color _themeColor = new Color( 0.1f, 0.22f, 0.62f, 1.0f );

        public Color ThemeColor => _themeColor;

        private static CooperativeColorConfig _instance = null;
        private static bool _isLoaded                   = false;

        /// <summary>
        /// 設定アセットを返します。見つからない場合はエラーを出力し、nullを返します
        /// </summary>
        public static CooperativeColorConfig Instance
        {
            get
            {
                if( !_isLoaded )
                {
                    _isLoaded = true;
                    _instance = Resources.Load<CooperativeColorConfig>( RESOURCE_PATH );
                    if( null == _instance )
                    {
                        Debug.LogError( $"[CooperativeColorConfig] 連携の表示色の設定が見つかりません: Resources/{RESOURCE_PATH}" );
                    }
                }
                return _instance;
            }
        }

        /// <summary>
        /// 指定のマテリアルを複製し、指定の色プロパティにテーマカラーを設定したものを返します。
        /// 元のマテリアル(アセット)は他の用途と共有されていることがあるため、書き換えずに複製へ適用します。
        /// 設定アセットが見つからない場合は、元のマテリアルをそのまま返します。
        /// </summary>
        /// <param name="source">複製元のマテリアル</param>
        /// <param name="colorPropertyName">テーマカラーを設定するシェーダーの色プロパティ名</param>
        public static Material CreateThemedMaterial( Material source, string colorPropertyName )
        {
            if( null == source || null == Instance ) { return source; }

            Debug.Assert( source.HasProperty( colorPropertyName ), $"[CooperativeColorConfig] マテリアル{source.name}に色プロパティ{colorPropertyName}がありません。" );

            var themed = new Material( source ) { name = source.name + "(Cooperative)" };
            themed.SetColor( colorPropertyName, Instance.ThemeColor );
            return themed;
        }
    }
}
