using System.Collections;
using UnityEngine;
using static Constants;

namespace Frontier.Stage
{
    /// <summary>
    /// タイルメッシュの見せ方です。
    /// 同じ範囲(移動・攻撃範囲など)でも、それが参考情報なのか、操作の対象なのかを見分けられるよう切り替えます
    /// </summary>
    public enum TileMeshStyle
    {
        NORMAL = 0, // 通常(色の透明度のまま表示する)
        PREVIEW,    // 参考表示(カーソルを合わせているだけで、まだ操作していないキャラクターの範囲等。薄く表示する)
        ACTIVE,     // 操作中(移動先を選んでいる範囲等。ゆっくり明滅させる)
    }

    /// <summary>
    /// 移動可能、攻撃可能など、タイルに対する情報を表示します
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    public class TileMesh : MonoBehaviour
    {
        [Header( "参考表示(PREVIEW)" )]
        [Tooltip( "参考表示の際に、色の透明度へ掛ける倍率" )]
        [SerializeField] private float _previewAlphaRate = 0.45f;

        [Header( "操作中の表示(ACTIVE)" )]
        [Tooltip( "操作中の表示の際に、色の透明度へ掛ける倍率の変化(横軸は1周期を0～1とした時間)" )]
        [SerializeField] private AnimationCurve _activeAlphaRateCurve = new AnimationCurve(
            new Keyframe( 0.0f, 1.0f ), new Keyframe( 0.5f, 0.6f ), new Keyframe( 1.0f, 1.0f ) );
        [Tooltip( "操作中の表示の明滅の1周期の長さ(秒)" )]
        [SerializeField] private float _activePulsePeriod = 1.6f;

        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Coroutine _blinkCoroutine = null;
        private Color _baseColor          = Color.white;    // 指定された色(見せ方による透明度の変化を含まない)
        private TileMeshStyle _style      = TileMeshStyle.NORMAL;

        private const float BLINK_INTERVAL = 0.35f;

        /// <summary>このタイルメッシュが属するタイルマップ種別</summary>
        public TileMapType MapType { get; set; } = TileMapType.NONE;

        void Awake()
        {
            _meshFilter      = GetComponent<MeshFilter>();
            _meshRenderer    = GetComponent<MeshRenderer>();
        }

        void Update()
        {
            if( TileMeshStyle.ACTIVE != _style ) { return; }

            ApplyColor();
        }

        /// <summary>
        /// タイルメッシュを描画します
        /// </summary>
        /// <param name="position"></param>
        /// <param name="collectedPosY"></param>
        /// <param name="tileSize"></param>
        /// <param name="color"></param>
        public void DrawTileMesh( in Vector3 position, float collectedPosY, in Color color )
        {
            var mesh        = new Mesh();
            float halfSize  = 0.5f * TILE_SIZE;
            // 頂点座標配列をメッシュにセット
            mesh.SetVertices( new Vector3[] {
                new Vector3 (position.x - halfSize, position.y + collectedPosY, position.z - halfSize),
                new Vector3 (position.x - halfSize, position.y + collectedPosY, position.z + halfSize),
                new Vector3 (position.x + halfSize, position.y + collectedPosY, position.z + halfSize),
                new Vector3 (position.x + halfSize, position.y + collectedPosY, position.z - halfSize),
            } );

            // インデックス配列をメッシュにセット
            mesh.SetTriangles( new int[]
            { 0, 1, 2, 0, 2, 3}, 0
            );

            _baseColor              = color;
            _meshFilter.sharedMesh  = mesh;  // MeshFilterを通してメッシュをMeshRendererにセット
            ApplyColor();
        }

        /// <summary>
        /// メッシュの描画を消去します
        /// </summary>
        public void ClearDraw()
        {
            _meshFilter.sharedMesh = null;
        }

        /// <summary>
        /// ゲームオブジェクトを削除します
        /// </summary>
        public void Remove()
        {
            Destroy(gameObject);
            Destroy(this);
        }

        /// <summary>
        /// 指定された色を取得します(見せ方による透明度の変化は含みません)
        /// </summary>
        public Color GetColor()
        {
            return _baseColor;
        }

        /// <summary>
        /// 見せ方を設定します。描画し直した場合(DrawTileMesh)も、設定した見せ方は維持されます
        /// </summary>
        public void SetStyle( TileMeshStyle style )
        {
            _style = style;

            ApplyColor();
        }

        /// <summary>
        /// タイルメッシュの点滅を開始・停止します。
        /// 停止時はレンダラーを可視状態に戻します。
        /// </summary>
        public void SetBlink( bool isBlink )
        {
            if( isBlink )
            {
                if( _blinkCoroutine == null )
                {
                    _blinkCoroutine = StartCoroutine( BlinkCoroutine() );
                }
            }
            else
            {
                if( _blinkCoroutine != null )
                {
                    StopCoroutine( _blinkCoroutine );
                    _blinkCoroutine = null;
                }
                _meshRenderer.enabled = true;
            }
        }

        /// <summary>
        /// 指定された色に、見せ方に応じた透明度の倍率を掛けて適用します
        /// </summary>
        private void ApplyColor()
        {
            Color color = _baseColor;
            color.a    *= GetAlphaRate();

            _meshRenderer.material.color = color;
        }

        private float GetAlphaRate()
        {
            switch( _style )
            {
                case TileMeshStyle.PREVIEW:
                    return _previewAlphaRate;

                case TileMeshStyle.ACTIVE:
                    // 全てのタイルで明滅が揃うよう、各メッシュの生成時刻ではなく共通の時刻を基準とする
                    if( _activePulsePeriod <= 0f ) { return 1f; }
                    return _activeAlphaRateCurve.Evaluate( Mathf.Repeat( Time.time, _activePulsePeriod ) / _activePulsePeriod );

                default:
                    return 1f;
            }
        }

        private IEnumerator BlinkCoroutine()
        {
            while( true )
            {
                _meshRenderer.enabled = !_meshRenderer.enabled;
                yield return new WaitForSeconds( BLINK_INTERVAL );
            }
        }
    }
}
