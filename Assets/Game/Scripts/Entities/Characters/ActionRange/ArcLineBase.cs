using UnityEngine;

namespace Frontier.Entities
{
    /// <summary>
    /// キャラクターから対象のタイルへ向けて伸びる、山なりの線1本分の基底クラスです。
    /// 両端の位置の決め方と、山なりの曲線(3次ベジェ曲線)の形の計算、表示・非表示の切り替えを担います。
    /// 線の形状(両端の高さ・山なりの高さ・頂点の位置・始点の立ち上がり・手前で止める距離・滑らかさ)はこのコンポーネントのInspector上の値で、
    /// 見た目(色・太さ・マテリアル)はプレハブのLineRenderer側で設定します。
    /// 派生クラス:
    /// ・AttackForecastLine … 攻撃予告線。軌跡のアニメーションと、見切れた攻撃側キャラクターを示すアイコンの位置計算を持ちます
    /// ・SkillReservationLine … 連携予告線。縁取り・矢じりの重ね描きと、頭の上から線を出す機能を持ちます
    /// </summary>
    [RequireComponent( typeof( LineRenderer ) )]
    public abstract class ArcLineBase : MonoBehaviour
    {
        [Header( "線の両端の高さ" )]
        [SerializeField] private float _startHeight = 1.0f;             // 攻撃側キャラクターの足元から、線の始点までの高さ
        [SerializeField] private float _targetHeight = 0.5f;            // 対象タイルの表面から、線が向かう先までの高さ

        [Header( "線の形状" )]
        [SerializeField] private float _arcHeight = 0.6f;               // 山なりの高さ(距離に依らない分)
        [SerializeField] private float _arcHeightPerDistance = 0.15f;   // 山なりの高さ(両端の水平距離1あたりの加算分)
        [Tooltip( "山なりの頂点を、両端の間のどこへ寄せるか(0.5=中間、1に近いほど対象側)。1に近いほど、線は対象へ真上から落ちる形になります" )]
        [SerializeField, Range( 0f, 1f )] private float _peakPositionRate = 0.5f;
        [Tooltip( "始点から、どれだけ真上へ立ち上がるように線を出すか(0=山なりの頂点へ向けて斜めに出る、1=真上へ立ち上がる)" )]
        [SerializeField, Range( 0f, 1f )] private float _startRiseRate = 0f;
        [SerializeField] private float _endGap = 0.6f;                  // 対象タイルの中心から、どれだけ手前で線を止めるか(水平距離)
        [SerializeField, Range( 0f, 1f )] private float _maxGapRate = 0.5f;    // 両端が近い場合に、手前で止める距離が全体に占める割合の上限
        [SerializeField, Min( 2 )] private int _segmentCount = 24;      // 線を構成する点の数(多いほど滑らかになる)

        private LineRenderer _lineRenderer = null;
        private Vector3 _start;                         // 曲線の始点
        private Vector3 _control1;                      // 曲線の始点側の制御点
        private Vector3 _control2;                      // 曲線の終点側の制御点
        private Vector3 _target;                        // 曲線の終点(対象タイル側。線はこの手前で止める)

        protected Vector3[] _points = new Vector3[0];   // 線全体を構成する各点のワールド座標(始点=攻撃側、終点=対象タイルの手前)
        protected float _endRate;                       // 線を止める位置の、曲線上の媒介変数

        /// <summary>
        /// 線本体を描画するLineRendererです
        /// </summary>
        protected LineRenderer LineRenderer
        {
            get
            {
                // 非アクティブ状態で生成された場合Awakeが呼ばれないため、使用時に遅延して取得する
                if( null == _lineRenderer ) { _lineRenderer = GetComponent<LineRenderer>(); }
                return _lineRenderer;
            }
        }

        /// <summary>
        /// 線を非表示にします
        /// </summary>
        public void Hide()
        {
            gameObject.SetActive( false );
        }

        /// <summary>
        /// 攻撃側キャラクターの足元の座標から、線の始点を求めます
        /// </summary>
        protected Vector3 GetStartFromFoot( Vector3 attackerFootPos )
        {
            return attackerFootPos + Vector3.up * _startHeight;
        }

        /// <summary>
        /// 指定の始点から対象タイルの表面へ向かう曲線の形を求め、線を構成する各点の配列を用意します(各点の座標は求めません)
        /// </summary>
        /// <param name="start">線の始点</param>
        /// <param name="targetTileSurfacePos">対象タイルの表面座標</param>
        /// <returns>両端の位置が、直前に求めた曲線から変わったか</returns>
        protected bool PlaceCurve( Vector3 start, Vector3 targetTileSurfacePos )
        {
            Vector3 target  = targetTileSurfacePos + Vector3.up * _targetHeight;
            bool isChanged  = _start != start || _target != target;

            _start  = start;
            _target = target;

            float horizontalDistance = Vector2.Distance( new Vector2( start.x, start.z ), new Vector2( target.x, target.z ) );

            // 対象まで結ぶ山なりの曲線(3次ベジェ曲線)を求め、その途中までを線として配置することで、対象の手前で止める。
            // 基準となる山の頂(水平方向には両端の間の指定の割合の位置、高さは両端の中間から山なりの高さ分だけ上)へ向かう2次ベジェ曲線を、
            // 同じ形の3次ベジェ曲線へ置き換えたうえで、始点側の制御点を指定の割合だけ始点の真上へ寄せ、始点から立ち上がる形にする
            Vector3 peak = Vector3.Lerp( start, target, _peakPositionRate );
            peak.y       = ( start.y + target.y ) * 0.5f + _arcHeight + _arcHeightPerDistance * horizontalDistance;
            _control1    = start + ( peak - start ) * ( 2f / 3f );
            _control2    = target + ( peak - target ) * ( 2f / 3f );
            _control1.x  = Mathf.Lerp( _control1.x, start.x, _startRiseRate );
            _control1.z  = Mathf.Lerp( _control1.z, start.z, _startRiseRate );
            float gap    = Mathf.Min( _endGap, horizontalDistance * _maxGapRate );
            _endRate     = ( 0f < horizontalDistance ) ? GetRateAtHorizontalProgress( 1f - gap / horizontalDistance ) : 1f;

            int pointCount = Mathf.Max( 2, _segmentCount );
            if( _points.Length != pointCount ) { _points = new Vector3[pointCount]; }

            return isChanged;
        }

        /// <summary>
        /// 曲線の始点から、指定の媒介変数の位置までを等分した各点を求めます
        /// </summary>
        protected void SampleCurve( float endT, Vector3[] points )
        {
            for( int i = 0; i < points.Length; ++i )
            {
                points[i] = EvaluateCurve( endT * i / ( points.Length - 1 ) );
            }
        }

        /// <summary>
        /// 曲線上の、指定の媒介変数の位置を求めます
        /// </summary>
        protected Vector3 EvaluateCurve( float t )
        {
            float invT = 1f - t;
            return invT * invT * invT * _start + 3f * invT * invT * t * _control1 + 3f * invT * t * t * _control2 + t * t * t * _target;
        }

        /// <summary>
        /// 曲線上の、指定の媒介変数の位置での接線(媒介変数による微分)を求めます
        /// </summary>
        protected Vector3 EvaluateCurveDerivative( float t )
        {
            float invT = 1f - t;
            return 3f * invT * invT * ( _control1 - _start ) + 6f * invT * t * ( _control2 - _control1 ) + 3f * t * t * ( _target - _control2 );
        }

        /// <summary>
        /// 曲線上で、水平方向の進み具合(始点=0、終点=1)が指定の値となる媒介変数を求めます。
        /// 制御点はいずれも両端の間の水平位置にあるため、進み具合は媒介変数に対して単調に増えることから、二分探索で求めます
        /// </summary>
        private float GetRateAtHorizontalProgress( float progress )
        {
            Vector3 direction = _target - _start;
            direction.y = 0f;
            float lengthSq = direction.sqrMagnitude;
            if( lengthSq <= 0f ) { return 1f; }

            float low  = 0f;
            float high = 1f;
            for( int step = 0; step < 20; ++step )
            {
                float middle = ( low + high ) * 0.5f;
                float current = Vector3.Dot( EvaluateCurve( middle ) - _start, direction ) / lengthSq;
                if( current < progress ) { low = middle; }
                else { high = middle; }
            }

            return ( low + high ) * 0.5f;
        }
    }
}
