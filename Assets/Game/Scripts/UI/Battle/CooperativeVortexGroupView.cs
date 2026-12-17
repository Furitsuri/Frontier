using Frontier.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace Frontier.UI
{
    /// <summary>
    /// 連携演出用の渦巻きエフェクト(CooperativeVortexUI)を、キャラクター単位で生成・管理します。
    /// 子に配置したテンプレートを複製して、キャラクターごとの渦巻きエフェクトを自身の子として生成します。
    /// BattleUIのEffectLayer(パラメータ・コマンド等のHUDより手前)に配置してください。
    /// </summary>
    public class CooperativeVortexGroupView : MonoBehaviour
    {
        [Header( "テンプレート" )]
        [Tooltip( "キャラクターごとの渦巻きエフェクトの複製元。自身の子として配置し、非表示の状態で保持します" )]
        [SerializeField] private CooperativeVortexUI _template;

        // 渦のマテリアル(Frontier/CircularBarrier)の、塗りの色のプロパティ名
        private const string VORTEX_COLOR_PROPERTY = "_Color";

        private PerCharacterUiPool<CooperativeVortexUI> _pool;

        /// <summary>
        /// 初期化します
        /// </summary>
        /// <param name="placer">戦闘UI上での位置・大きさを求めるクラス</param>
        public void Setup( CharacterFollowUiPlacer placer )
        {
            _template.Setup();
            _template.Init( placer );

            // 渦の色は連携のテーマカラーに揃える(複製はテンプレートのマテリアルを引き継ぐため、複製前に適用する)
            var image = _template.GetComponent<Image>();
            if( null != image )
            {
                image.material = CooperativeColorConfig.CreateThemedMaterial( image.material, VORTEX_COLOR_PROPERTY );
            }

            _pool = new PerCharacterUiPool<CooperativeVortexUI>( _template, transform, ui => ui.Init( placer ) );
        }

        /// <summary>
        /// 連携演出用の渦巻きエフェクトを、指定キャラクターの画面上の位置に表示します。
        /// duration 秒かけて縮小しながら回転し、経過後に自動的に非表示になります。
        /// </summary>
        /// <param name="initialScale">縮小開始時の拡大率(等倍=1)</param>
        public void Show( Character chara, float duration, float initialScale = 1f )
        {
            var ui = _pool.GetOrCreate( chara );
            ui.CharacterTransform = chara.transform;
            ui.Play( duration, initialScale );
        }

        /// <summary>
        /// 生成したすべての渦巻きエフェクトを破棄します。
        /// </summary>
        public void Cleanup()
        {
            _pool.Clear();
        }
    }
}
