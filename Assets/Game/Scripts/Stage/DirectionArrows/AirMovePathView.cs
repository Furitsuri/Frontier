using System.Collections.Generic;
using UnityEngine;

namespace Frontier.Stage
{
    /// <summary>
    /// 空中を移動するスキル(ジャンプ斬り等)の移動経路を、出発地点から着地点までを結ぶ山なりの軌道に沿って並べた点で表示します。
    /// 各点は軌道の始点側から順にアニメーションの開始をずらして再生されるため、点が始点から着地点へ向けて流れる軌跡として見えます。
    /// 見た目(点の画像・大きさ・色・アニメーション)は点のプレハブ(AirMovePathDot.prefab)とそのAnimationClipで、
    /// 点の間隔・軌道の高さ・アニメーションのずらし方はこのコンポーネント(AirMovePath.prefab)の値で設定し、
    /// このクラスは指定された出発地点・着地点・飛び越える障害物から、点を並べる位置を求めることのみを担います。
    /// 生成はPrefabRegistry.AirMovePathPrefabを基に、HierarchyBuilderBase経由で行ってください。
    /// </summary>
    public class AirMovePathView : MonoBehaviour
    {
        [Header( "点" )]
        [Tooltip( "軌道に沿って並べる点のプレハブ。Animatorを持つ場合、float型パラメータ\"CycleOffset\"にアニメーションの開始のずれ(0～1)を設定します" )]
        [SerializeField] private GameObject _dotPrefab                      = null;
        [Tooltip( "点を並べる間隔(軌道に沿った距離。タイル1枚の幅を1とした値)" )]
        [SerializeField, Min( 0.05f )] private float _dotSpacing            = 0.3f;

        [Header( "軌道" )]
        [Tooltip( "出発地点・着地点の、キャラクターの立ち位置からの高さ" )]
        [SerializeField, Min( 0f )] private float _endpointHeight           = 0.3f;
        [Tooltip( "山なりの軌道の最低の高さ(出発地点と着地点を結ぶ直線からの高さ)" )]
        [SerializeField, Min( 0f )] private float _minArcHeight             = 0.8f;
        [Tooltip( "飛び越えるタイル(及びそこに立つキャラクター)の上端から、軌道までに空ける高さ" )]
        [SerializeField, Min( 0f )] private float _clearance                = 0.3f;

        [Header( "軌跡のアニメーション" )]
        [Tooltip( "始点側の点から着地点側の点までで、アニメーションの開始をずらす量(アニメーション1周に対する割合)。0で全ての点が同時に再生されます" )]
        [SerializeField, Range( 0f, 1f )] private float _waveSpan           = 0.5f;

        private const int ARC_SAMPLE_NUM = 64;  // 軌道の長さを求める際の分割数
        private static readonly int CycleOffsetHash = Animator.StringToHash( "CycleOffset" );

        private readonly List<GameObject> _dots = new List<GameObject>();
        private readonly List<Vector3> _arcSamples = new List<Vector3>( ARC_SAMPLE_NUM + 1 );
        private bool _isShowing = false;
        private Vector3 _shownStart;
        private Vector3 _shownEnd;

        /// <summary>
        /// 出発地点から着地点までの山なりの軌道を、点で表示します。
        /// 表示中と同じ出発地点・着地点が指定された場合は、軌跡のアニメーションを途切れさせないよう、表示を維持します
        /// </summary>
        /// <param name="start">出発地点(キャラクターの立ち位置)</param>
        /// <param name="end">着地点(キャラクターの立ち位置)</param>
        /// <param name="obstacleTops">飛び越える障害物(途中のタイル及びそこに立つキャラクター)の上端の位置。軌道はこれらの上を通ります</param>
        public void Show( Vector3 start, Vector3 end, IReadOnlyList<Vector3> obstacleTops )
        {
            if( _isShowing && start == _shownStart && end == _shownEnd ) { return; }

            Hide();
            if( _dotPrefab == null ) { return; }

            Vector3 p0 = start + Vector3.up * _endpointHeight;
            Vector3 p1 = end + Vector3.up * _endpointHeight;
            float arcHeight = CalculateArcHeight( p0, p1, obstacleTops );

            // 軌道を細かく区切った点列から軌道の長さを求め、軌道に沿って等間隔に点を並べる
            _arcSamples.Clear();
            float totalLength = 0f;
            for( int i = 0; i <= ARC_SAMPLE_NUM; ++i )
            {
                _arcSamples.Add( EvaluateArc( p0, p1, arcHeight, ( float ) i / ARC_SAMPLE_NUM ) );
                if( 0 < i ) { totalLength += Vector3.Distance( _arcSamples[i - 1], _arcSamples[i] ); }
            }

            int dotNum      = Mathf.Max( 2, Mathf.FloorToInt( totalLength / _dotSpacing ) );
            float spacing   = totalLength / dotNum;

            // 全ての点を同じフレームで有効にすることで、アニメーションの基準となる時刻を揃える
            for( int i = 0; i < dotNum; ++i )
            {
                var dot = GetOrCreateDot( i );
                dot.transform.position = PositionAtLength( spacing * ( i + 0.5f ) );
                dot.SetActive( true );

                // 着地点側の点ほどアニメーションの開始を遅らせ、点が始点から着地点へ流れて見えるようにする
                var animator = dot.GetComponent<Animator>();
                if( animator != null )
                {
                    float delay = ( dotNum <= 1 ) ? 0f : _waveSpan * i / ( dotNum - 1 );
                    animator.SetFloat( CycleOffsetHash, Mathf.Repeat( -delay, 1f ) );
                }
            }

            _isShowing  = true;
            _shownStart = start;
            _shownEnd   = end;
        }

        /// <summary>
        /// 表示を消去します。点のオブジェクトは再利用するため、破棄せず非表示にします
        /// </summary>
        public void Hide()
        {
            foreach( var dot in _dots )
            {
                if( dot != null ) { dot.SetActive( false ); }
            }

            _isShowing = false;
        }

        /// <summary>
        /// 軌道の山なりの高さを求めます。
        /// 軌道は、出発地点と着地点を結ぶ直線に、山なりの高さ(arcHeight * 4t(1-t))を加えたものとします(tは水平方向の進み具合)。
        /// 飛び越える各障害物の上端より、指定の高さ以上の上を通るように決めます
        /// </summary>
        private float CalculateArcHeight( Vector3 p0, Vector3 p1, IReadOnlyList<Vector3> obstacleTops )
        {
            float arcHeight = _minArcHeight;
            if( obstacleTops == null ) { return arcHeight; }

            Vector3 horizontal  = Vector3.ProjectOnPlane( p1 - p0, Vector3.up );
            float length        = horizontal.magnitude;
            if( length <= Mathf.Epsilon ) { return arcHeight; }

            Vector3 dir = horizontal / length;
            foreach( var top in obstacleTops )
            {
                float t = Vector3.Dot( Vector3.ProjectOnPlane( top - p0, Vector3.up ), dir ) / length;
                if( t <= 0f || 1f <= t ) { continue; }

                float lineY = Mathf.Lerp( p0.y, p1.y, t );
                arcHeight   = Mathf.Max( arcHeight, ( top.y + _clearance - lineY ) / ( 4f * t * ( 1f - t ) ) );
            }

            return arcHeight;
        }

        private static Vector3 EvaluateArc( Vector3 p0, Vector3 p1, float arcHeight, float t )
        {
            return Vector3.Lerp( p0, p1, t ) + Vector3.up * ( arcHeight * 4f * t * ( 1f - t ) );
        }

        /// <summary>
        /// 軌道の始点から、軌道に沿って指定の長さだけ進んだ位置を返します
        /// </summary>
        private Vector3 PositionAtLength( float targetLength )
        {
            float accumulated = 0f;
            for( int i = 1; i < _arcSamples.Count; ++i )
            {
                float segment = Vector3.Distance( _arcSamples[i - 1], _arcSamples[i] );
                if( targetLength <= accumulated + segment )
                {
                    float rate = ( segment <= Mathf.Epsilon ) ? 0f : ( targetLength - accumulated ) / segment;
                    return Vector3.Lerp( _arcSamples[i - 1], _arcSamples[i], rate );
                }
                accumulated += segment;
            }

            return _arcSamples[_arcSamples.Count - 1];
        }

        private GameObject GetOrCreateDot( int index )
        {
            while( _dots.Count <= index )
            {
                var dot = Instantiate( _dotPrefab, transform );
                dot.SetActive( false );
                _dots.Add( dot );
            }

            return _dots[index];
        }
    }
}
