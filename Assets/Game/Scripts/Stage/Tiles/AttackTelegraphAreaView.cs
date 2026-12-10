using System.Collections.Generic;
using UnityEngine;
using static Constants;

namespace Frontier.Stage
{
    /// <summary>
    /// NPCが次のフェーズで使用を予約した攻撃の範囲(予兆)を、1件の予約ごとに「薄い塗り + 濃い外周の縁取り」で表示します。
    /// 予約ごとに1つのインスタンスを用いるため、複数の予兆が重なっても各範囲の形(どの敵がどこを狙っているか)が外周で判別できます。
    /// 見た目(塗り・縁取りの色や描画順はマテリアル、縁取りの太さやタイル表面からの高さはこのコンポーネントの値)はすべて
    /// プレハブ(AttackTelegraphArea.prefab)側で設定し、このクラスは指定されたタイル群の形状からメッシュを組み立てることのみを担います。
    /// 生成はPrefabRegistry.AttackTelegraphAreaPrefabを基に、HierarchyBuilderBase経由で行ってください。
    ///
    /// 塗りは、指定の始点から指定の方向へ向けて範囲を塗り進め、塗り終えたら始点から塗り直すことを繰り返す(軌跡のアニメーション)ことも出来ます(PlaySweep)。
    /// 移動を伴う攻撃の予兆で、移動の軌跡を示すために用います。縁取りは常に範囲全体を表示します。
    /// </summary>
    public class AttackTelegraphAreaView : MonoBehaviour
    {
        [Header( "描画先" )]
        [SerializeField] private MeshFilter _fillMeshFilter     = null;    // 範囲内の塗り(色・描画順はこのMeshFilterと同じオブジェクトのMeshRendererのマテリアルで設定)
        [SerializeField] private MeshFilter _outlineMeshFilter  = null;    // 範囲の外周の縁取り(色・描画順はこのMeshFilterと同じオブジェクトのMeshRendererのマテリアルで設定)

        [Header( "形状" )]
        [Tooltip( "縁取りの太さ(タイル1枚の幅を1とした値)。縁取りは範囲の内側に向かって描画されます" )]
        [SerializeField, Range( 0.01f, 0.5f )] private float _outlineWidth          = 0.08f;
        [Tooltip( "タイル表面から塗りまでの高さ。他の範囲表示(危険範囲等)より上に表示する場合は、それらより大きくしてください" )]
        [SerializeField] private float _fillHeightOffset                            = 0.04f;
        [Tooltip( "タイル表面から縁取りまでの高さ。塗りより大きくしてください" )]
        [SerializeField] private float _outlineHeightOffset                         = 0.045f;

        [Header( "塗りの軌跡のアニメーション(PlaySweepを呼び出した場合のみ)" )]
        [Tooltip( "始点から範囲の端まで塗り進めるのにかける時間(秒)" )]
        [SerializeField, Min( 0.01f )] private float _sweepDuration                 = 0.9f;
        [Tooltip( "塗り終えた後、始点から塗り直すまでの時間(秒)" )]
        [SerializeField, Min( 0f )] private float _sweepHoldDuration                = 0.4f;

        private StageData _stageData = null;   // 表示中のステージ(Showで受け取る。塗りの軌跡の始点・方向をタイルから求めるために保持する)
        private Mesh _fillMesh      = null;
        private Mesh _outlineMesh   = null;

        // 塗りを構成するタイル1枚分の四角形(ワールド座標。軌跡のアニメーションで、塗り進めた位置に合わせて切り詰めて組み立て直すために保持する)
        private readonly List<(float x0, float x1, float z0, float z1, float y)> _fillQuads = new List<(float, float, float, float, float)>();
        private readonly List<Vector3> _fillVertices    = new List<Vector3>();
        private readonly List<int> _fillTriangles       = new List<int>();
        private bool _isSweeping        = false;    // 塗りの軌跡のアニメーションを行うか
        private Vector3 _sweepOrigin;               // 塗り始める位置
        private bool _isSweepAlongX;                // 塗り進める方向がX軸に沿うか(falseの場合はZ軸)
        private float _sweepSign;                   // 塗り進める方向の、軸上の向き(+1 / -1)
        private float _sweepLength;                 // 塗り始める位置から、範囲の最も遠い端までの距離
        private float _sweepElapsed     = 0f;       // アニメーションの経過時間(秒)

        // タイル上で見た上下左右の隣接方向(x, y)。順番は北(+Z)・東(+X)・南(-Z)・西(-X)
        private static readonly Vector2Int[] SideOffsets = { new Vector2Int( 0, 1 ), new Vector2Int( 1, 0 ), new Vector2Int( 0, -1 ), new Vector2Int( -1, 0 ) };
        private const int NORTH = 0, EAST = 1, SOUTH = 2, WEST = 3;

        /// <summary>
        /// 指定したタイル群を予兆の範囲として表示します
        /// </summary>
        /// <param name="stageData">表示するステージ</param>
        /// <param name="tileIndices">予兆の範囲に含まれるタイルのインデックス</param>
        public void Show( StageData stageData, IReadOnlyCollection<int> tileIndices )
        {
            _stageData = stageData;

            // メッシュはワールド座標で組み立てるため、配置先の親に関わらず原点に置く
            transform.SetPositionAndRotation( Vector3.zero, Quaternion.identity );

            var region = new HashSet<int>( tileIndices );

            _fillQuads.Clear();
            _isSweeping = false;

            var outlineVertices     = new List<Vector3>();
            var outlineTriangles    = new List<int>();

            int colNum = stageData.TileColNum;
            int rowNum = stageData.TileRowNum;
            float half = 0.5f * TILE_SIZE;
            float w    = Mathf.Min( _outlineWidth, half ) * TILE_SIZE;

            foreach( int index in region )
            {
                if( index < 0 || stageData.GetTileTotalNum() <= index ) { continue; }

                int x = index % colNum;
                int y = index / colNum;
                Vector3 center = stageData.GetTile( index ).StaticData().CursorStandPos;
                float x0 = center.x - half, x1 = center.x + half;
                float z0 = center.z - half, z1 = center.z + half;

                _fillQuads.Add( (x0, x1, z0, z1, center.y + _fillHeightOffset) );

                // 隣接タイルが範囲外の辺を外周として縁取る
                bool[] isEdge = new bool[SideOffsets.Length];
                for( int side = 0; side < SideOffsets.Length; ++side )
                {
                    isEdge[side] = !Contains( region, x + SideOffsets[side].x, y + SideOffsets[side].y, colNum, rowNum );
                }

                float h = center.y + _outlineHeightOffset;
                if( isEdge[NORTH] ) { AddQuad( outlineVertices, outlineTriangles, x0, x1, z1 - w, z1, h ); }
                if( isEdge[SOUTH] ) { AddQuad( outlineVertices, outlineTriangles, x0, x1, z0, z0 + w, h ); }
                // 東西の辺は、南北の辺と角で重ならないよう(半透明の場合に角だけ濃くならないよう)端を詰める
                float zFrom = isEdge[SOUTH] ? z0 + w : z0;
                float zTo   = isEdge[NORTH] ? z1 - w : z1;
                if( isEdge[EAST] ) { AddQuad( outlineVertices, outlineTriangles, x1 - w, x1, zFrom, zTo, h ); }
                if( isEdge[WEST] ) { AddQuad( outlineVertices, outlineTriangles, x0, x0 + w, zFrom, zTo, h ); }

                // 範囲が内側に折れ曲がる角(隣接する2辺は範囲内だが、斜めのタイルが範囲外)は、縁取りが欠けないよう角を埋める
                if( !isEdge[NORTH] && !isEdge[EAST] && !Contains( region, x + 1, y + 1, colNum, rowNum ) ) { AddQuad( outlineVertices, outlineTriangles, x1 - w, x1, z1 - w, z1, h ); }
                if( !isEdge[SOUTH] && !isEdge[EAST] && !Contains( region, x + 1, y - 1, colNum, rowNum ) ) { AddQuad( outlineVertices, outlineTriangles, x1 - w, x1, z0, z0 + w, h ); }
                if( !isEdge[SOUTH] && !isEdge[WEST] && !Contains( region, x - 1, y - 1, colNum, rowNum ) ) { AddQuad( outlineVertices, outlineTriangles, x0, x0 + w, z0, z0 + w, h ); }
                if( !isEdge[NORTH] && !isEdge[WEST] && !Contains( region, x - 1, y + 1, colNum, rowNum ) ) { AddQuad( outlineVertices, outlineTriangles, x0, x0 + w, z1 - w, z1, h ); }
            }

            BuildFill( float.PositiveInfinity );
            ApplyMesh( ref _outlineMesh, _outlineMeshFilter, outlineVertices, outlineTriangles );

            gameObject.SetActive( true );
        }

        /// <summary>
        /// 塗りを、出発タイルに立つキャラクターの位置から着地タイルへ向けて塗り進め、範囲の端まで塗り終えたら始点から塗り直すことを繰り返します。
        /// 移動を伴う攻撃の範囲で、移動の軌跡を示すために用います(敵の予兆・味方の対象選択及び予約の表示で共通)。
        /// 方向はグリッドの縦軸・横軸のうち近い方に揃えます。Showの後に呼び出してください(Showを呼び出すと解除されます)
        /// </summary>
        /// <param name="departureTileIndex">移動を始めるタイル</param>
        /// <param name="landingTileIndex">着地先のタイル</param>
        public void PlaySweep( int departureTileIndex, int landingTileIndex )
        {
            Vector3 origin      = _stageData.GetTile( departureTileIndex ).StaticData().CharaStandPos;
            Vector3 direction   = _stageData.GetTile( landingTileIndex ).StaticData().CharaStandPos - origin;

            _sweepOrigin    = origin;
            _isSweepAlongX  = Mathf.Abs( direction.z ) < Mathf.Abs( direction.x );
            _sweepSign      = ( ( _isSweepAlongX ? direction.x : direction.z ) < 0f ) ? -1f : 1f;

            _sweepLength = 0f;
            foreach( var quad in _fillQuads )
            {
                _sweepLength = Mathf.Max( _sweepLength, ToSweepDistance( _isSweepAlongX ? quad.x0 : quad.z0 ), ToSweepDistance( _isSweepAlongX ? quad.x1 : quad.z1 ) );
            }

            _sweepElapsed   = 0f;
            _isSweeping     = true;
            BuildFill( 0f );
        }

        /// <summary>
        /// 塗りの軌跡のアニメーションを止め、範囲全体を塗った状態に戻します(PlaySweepを呼び出していない場合は何もしません)
        /// </summary>
        public void StopSweep()
        {
            if( !_isSweeping ) { return; }

            _isSweeping = false;
            BuildFill( float.PositiveInfinity );
        }

        private void Update()
        {
            if( !_isSweeping ) { return; }

            // 戦闘の早送り(timeScaleの変更)の影響を受けずに読める速さとするため、unscaledDeltaTimeを用いる
            _sweepElapsed = ( _sweepElapsed + Time.unscaledDeltaTime ) % ( _sweepDuration + _sweepHoldDuration );
            BuildFill( _sweepLength * Mathf.Clamp01( _sweepElapsed / _sweepDuration ) );
        }

        /// <summary>
        /// 塗りのメッシュを組み立てます。各タイルの四角形のうち、塗り始める位置から指定の距離までの部分のみを含めます
        /// (軌跡のアニメーションを行わない場合は、距離に無限大を指定して範囲全体を含めます)
        /// </summary>
        /// <param name="sweepDistance">塗り始める位置から、塗り進めた距離</param>
        private void BuildFill( float sweepDistance )
        {
            _fillVertices.Clear();
            _fillTriangles.Clear();

            foreach( var quad in _fillQuads )
            {
                float x0 = quad.x0, x1 = quad.x1, z0 = quad.z0, z1 = quad.z1;

                if( _isSweeping )
                {
                    // 塗り進めた位置より先の部分を切り詰める
                    float limit = ( _isSweepAlongX ? _sweepOrigin.x : _sweepOrigin.z ) + _sweepSign * sweepDistance;
                    if( _isSweepAlongX )
                    {
                        if( 0f < _sweepSign ) { x1 = Mathf.Min( x1, limit ); } else { x0 = Mathf.Max( x0, limit ); }
                    }
                    else
                    {
                        if( 0f < _sweepSign ) { z1 = Mathf.Min( z1, limit ); } else { z0 = Mathf.Max( z0, limit ); }
                    }
                }

                AddQuad( _fillVertices, _fillTriangles, x0, x1, z0, z1, quad.y );
            }

            ApplyMesh( ref _fillMesh, _fillMeshFilter, _fillVertices, _fillTriangles );
        }

        /// <summary>
        /// 塗り進める方向の軸上の座標を、塗り始める位置からの距離に変換します
        /// </summary>
        private float ToSweepDistance( float axisValue )
        {
            return ( axisValue - ( _isSweepAlongX ? _sweepOrigin.x : _sweepOrigin.z ) ) * _sweepSign;
        }

        /// <summary>
        /// 表示を非表示にします(破棄せず、再びShowを呼び出すことで使い回せます)
        /// </summary>
        public void Hide()
        {
            _isSweeping = false;
            gameObject.SetActive( false );
        }

        /// <summary>
        /// 表示を破棄します
        /// </summary>
        public void Remove()
        {
            Destroy( gameObject );
        }

        private void OnDestroy()
        {
            if( _fillMesh != null ) { Destroy( _fillMesh ); }
            if( _outlineMesh != null ) { Destroy( _outlineMesh ); }
        }

        private static bool Contains( HashSet<int> region, int x, int y, int colNum, int rowNum )
        {
            if( x < 0 || colNum <= x || y < 0 || rowNum <= y ) { return false; }

            return region.Contains( x + y * colNum );
        }

        private static void AddQuad( List<Vector3> vertices, List<int> triangles, float x0, float x1, float z0, float z1, float y )
        {
            if( x1 <= x0 || z1 <= z0 ) { return; }

            int start = vertices.Count;
            vertices.Add( new Vector3( x0, y, z0 ) );
            vertices.Add( new Vector3( x0, y, z1 ) );
            vertices.Add( new Vector3( x1, y, z1 ) );
            vertices.Add( new Vector3( x1, y, z0 ) );

            triangles.Add( start );     triangles.Add( start + 1 ); triangles.Add( start + 2 );
            triangles.Add( start );     triangles.Add( start + 2 ); triangles.Add( start + 3 );
        }

        private static void ApplyMesh( ref Mesh mesh, MeshFilter meshFilter, List<Vector3> vertices, List<int> triangles )
        {
            if( meshFilter == null ) { return; }

            if( mesh == null ) { mesh = new Mesh { name = meshFilter.gameObject.name }; }
            mesh.Clear();
            mesh.SetVertices( vertices );

            // 頂点カラーを白で埋め、色はマテリアル側の設定がそのまま反映されるようにする
            var colors = new Color[vertices.Count];
            for( int i = 0; i < colors.Length; ++i ) { colors[i] = Color.white; }
            mesh.SetColors( colors );

            mesh.SetTriangles( triangles, 0 );
            mesh.RecalculateBounds();

            meshFilter.sharedMesh = mesh;
        }
    }
}
