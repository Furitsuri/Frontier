using UnityEngine;

namespace Frontier.Entities
{
    /// <summary>
    /// 攻撃して来る可能性のあるキャラクターから、対象のタイルへ向けて伸びる攻撃予告線1本分です。
    /// 線は対象のタイルまで到達させず、その手前で止めます。
    /// 見た目(色・太さ・マテリアル)はプレハブ(AttackForecastLine.prefab)のLineRenderer側で、
    /// 線の形状(山なりの高さ・手前で止める距離・滑らかさ)はこのコンポーネントのInspector上の値で設定し、
    /// このクラスは指定された2点に合わせた線の配置と、表示・非表示の切り替えのみを担います。
    /// 線は、全体を常に表示する(静止)ほか、始点から終点へ向けて線が伸びていき、終点に達したら始点から描き直すことを繰り返す(軌跡のアニメーション)ことも出来ます。
    /// アニメーションの速さはこのコンポーネントのInspector上の値で設定します。
    /// 静止表示の場合に限り、線本体と同じ形の重ね描き(縁取り等)と、終点の矢じりを任意で付けられます(連携予約の線で使用)。
    /// 生成はPrefabRegistry.AttackForecastLinePrefabを基に、HierarchyBuilderBase経由で行ってください。
    /// </summary>
    [RequireComponent( typeof( LineRenderer ) )]
    public class AttackForecastLine : MonoBehaviour
    {
        [Header( "線の両端の高さ" )]
        [SerializeField] private float _startHeight = 1.0f;             // 攻撃側キャラクターの足元から、線の始点までの高さ
        [SerializeField] private float _targetHeight = 0.5f;            // 対象タイルの表面から、線が向かう先までの高さ
        [Tooltip( "頭の位置から線を出す場合(ShowFromHead)の、頭の骨から線の始点までの高さ" )]
        [SerializeField] private float _startHeightAboveHead = 0.5f;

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

        [Header( "軌跡のアニメーション" )]
        [SerializeField, Min( 0.01f )] private float _drawDuration = 0.5f;  // 始点から終点まで線が伸びきるまでの時間(秒)
        [SerializeField, Min( 0f )] private float _holdDuration = 0f;       // 伸びきった後、始点から描き直すまでの時間(秒)

        [Header( "重ね描き・矢じり(任意。アニメーションを行わない場合のみ描画します)" )]
        [Tooltip( "線本体と同じ形を重ねて描くLineRenderer(縁取り等)。前後関係は各LineRendererのOrder in Layerで指定します" )]
        [SerializeField] private LineRenderer[] _overlayRenderers = new LineRenderer[0];
        [Tooltip( "線の終点に付ける矢じりを描くLineRenderer。2点の線の太さを先細りにして三角形を描きます。縁取り等で重ねる場合は全て指定します。未指定なら矢じりは付けません" )]
        [SerializeField] private LineRenderer[] _headRenderers = new LineRenderer[0];
        [Tooltip( "矢じりの長さ。線本体は矢じりの根元で止めます" )]
        [SerializeField, Min( 0f )] private float _headLength = 0.3f;

        private LineRenderer _lineRenderer = null;
        private Vector3[] _headPoints = new Vector3[2]; // 矢じりの根元と先端のワールド座標
        private Vector3[] _points = new Vector3[0];     // 線全体を構成する各点のワールド座標(始点=攻撃側、終点=対象タイルの手前)
        private Vector3[] _drawPoints = new Vector3[0]; // アニメーション中に、線の伸びている部分のみを描画するための各点のワールド座標
        private Vector3 _start;                         // 曲線(3次ベジェ曲線)の始点
        private Vector3 _control1;                      // 曲線の始点側の制御点
        private Vector3 _control2;                      // 曲線の終点側の制御点
        private Vector3 _target;                        // 曲線の終点(対象タイル側。線はこの手前で止める)
        private float _endRate;                         // 線を止める位置の、曲線上の媒介変数
        private bool _isAnimated = false;               // 軌跡のアニメーションを行うか
        private float _elapsed = 0f;                    // アニメーションの経過時間(秒)

        /// <summary>
        /// 攻撃側キャラクターの足元から対象タイルの表面へ向かう線を表示します
        /// </summary>
        /// <param name="attackerFootPos">攻撃側キャラクターの足元の座標</param>
        /// <param name="targetTileSurfacePos">対象タイルの表面座標</param>
        /// <param name="isAnimated">軌跡のアニメーションを行うか(falseの場合は線全体を常に表示します)</param>
        public void Show( Vector3 attackerFootPos, Vector3 targetTileSurfacePos, bool isAnimated )
        {
            ShowBetween( attackerFootPos + Vector3.up * _startHeight, targetTileSurfacePos, isAnimated );
        }

        /// <summary>
        /// 攻撃側キャラクターの頭の上から対象タイルの表面へ向かう線を表示します
        /// </summary>
        /// <param name="attackerHeadPos">攻撃側キャラクターの頭の骨の座標</param>
        /// <param name="targetTileSurfacePos">対象タイルの表面座標</param>
        /// <param name="isAnimated">軌跡のアニメーションを行うか(falseの場合は線全体を常に表示します)</param>
        public void ShowFromHead( Vector3 attackerHeadPos, Vector3 targetTileSurfacePos, bool isAnimated )
        {
            ShowBetween( attackerHeadPos + Vector3.up * _startHeightAboveHead, targetTileSurfacePos, isAnimated );
        }

        /// <summary>
        /// 指定の始点から対象タイルの表面へ向かう線を表示します
        /// </summary>
        private void ShowBetween( Vector3 start, Vector3 targetTileSurfacePos, bool isAnimated )
        {
            // 非アクティブ状態で生成された場合Awakeが呼ばれないため、使用時に遅延して取得する
            if( null == _lineRenderer ) { _lineRenderer = GetComponent<LineRenderer>(); }

            Vector3 target  = targetTileSurfacePos + Vector3.up * _targetHeight;

            // 表示中の線と同じ線を表示し直す場合(カーソル移動の度に呼び出される場合など)は、アニメーションを途中から続ける
            bool isSameLine = gameObject.activeSelf && _isAnimated == isAnimated && _start == start && _target == target;
            if( !isSameLine ) { _elapsed = 0f; }

            _start      = start;
            _target     = target;
            _isAnimated = isAnimated;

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
            float gap   = Mathf.Min( _endGap, horizontalDistance * _maxGapRate );
            _endRate    = ( 0f < horizontalDistance ) ? GetRateAtHorizontalProgress( 1f - gap / horizontalDistance ) : 1f;

            int pointCount = Mathf.Max( 2, _segmentCount );
            if( _points.Length != pointCount ) { _points = new Vector3[pointCount]; }

            // 矢じりを付ける場合は、線本体を矢じりの根元で止め、根元から終点までを矢じりとする。
            // 根元の媒介変数は、終点での曲線の速さ(媒介変数あたりの移動距離)から近似して求める
            bool hasHead = !isAnimated && 0 < _headRenderers.Length && 0f < _headLength;
            float bodyEndRate = _endRate;
            if( hasHead )
            {
                float speed = EvaluateCurveDerivative( _endRate ).magnitude;
                bodyEndRate = ( 0f < speed ) ? Mathf.Max( 0f, _endRate - _headLength / speed ) : _endRate;
            }
            SampleCurve( bodyEndRate, _points );
            _headPoints[0] = _points[_points.Length - 1];
            _headPoints[1] = EvaluateCurve( _endRate );

            ApplyDrawnPoints();
            ApplyDecorations( hasHead );
            gameObject.SetActive( true );
        }

        private void Update()
        {
            if( !_isAnimated ) { return; }

            // 戦闘の早送り(timeScaleの変更)の影響を受けずに読める速さとするため、unscaledDeltaTimeを用いる
            _elapsed = ( _elapsed + Time.unscaledDeltaTime ) % ( _drawDuration + _holdDuration );
            ApplyDrawnPoints();
        }

        /// <summary>
        /// 線のうち、描画する部分をLineRendererへ反映します。
        /// アニメーションを行わない場合は線全体を、行う場合は経過時間に応じて始点から伸びた部分のみを描画します
        /// </summary>
        private void ApplyDrawnPoints()
        {
            if( !_isAnimated )
            {
                _lineRenderer.positionCount = _points.Length;
                _lineRenderer.SetPositions( _points );
                return;
            }

            if( _drawPoints.Length != _points.Length ) { _drawPoints = new Vector3[_points.Length]; }

            float progress = Mathf.Clamp01( _elapsed / _drawDuration );
            SampleCurve( _endRate * progress, _drawPoints );
            _lineRenderer.positionCount = _drawPoints.Length;
            _lineRenderer.SetPositions( _drawPoints );
        }

        /// <summary>
        /// 曲線の始点から、指定の媒介変数の位置までを等分した各点を求めます
        /// </summary>
        private void SampleCurve( float endT, Vector3[] points )
        {
            for( int i = 0; i < points.Length; ++i )
            {
                points[i] = EvaluateCurve( endT * i / ( points.Length - 1 ) );
            }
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

        /// <summary>
        /// 曲線上の、指定の媒介変数の位置を求めます
        /// </summary>
        private Vector3 EvaluateCurve( float t )
        {
            float invT = 1f - t;
            return invT * invT * invT * _start + 3f * invT * invT * t * _control1 + 3f * invT * t * t * _control2 + t * t * t * _target;
        }

        /// <summary>
        /// 曲線上の、指定の媒介変数の位置での接線(媒介変数による微分)を求めます
        /// </summary>
        private Vector3 EvaluateCurveDerivative( float t )
        {
            float invT = 1f - t;
            return 3f * invT * invT * ( _control1 - _start ) + 6f * invT * t * ( _control2 - _control1 ) + 3f * t * t * ( _target - _control2 );
        }

        /// <summary>
        /// 重ね描き(縁取り等)と矢じりのLineRendererへ、線の形を反映します。
        /// 軌跡のアニメーションを行う場合は描画しません
        /// </summary>
        private void ApplyDecorations( bool hasHead )
        {
            foreach( var overlay in _overlayRenderers )
            {
                if( null == overlay ) { continue; }

                overlay.enabled = !_isAnimated;
                if( _isAnimated ) { continue; }

                overlay.positionCount = _points.Length;
                overlay.SetPositions( _points );
            }

            foreach( var head in _headRenderers )
            {
                if( null == head ) { continue; }

                head.enabled = hasHead;
                if( !hasHead ) { continue; }

                head.positionCount = _headPoints.Length;
                head.SetPositions( _headPoints );
            }
        }

        /// <summary>
        /// 線の始点(攻撃側のキャラクター)が画面から見切れている場合に、線のうち画面内に収まっている部分の、始点側の端の位置を取得します。
        /// 「線を辿っていくと画面の外へ出てしまう、その直前の位置」であり、見切れている攻撃側のキャラクターを示すアイコンの表示位置に用います。
        /// </summary>
        /// <param name="camera">判定に用いるカメラ</param>
        /// <param name="screenMargin">画面端から内側へ空ける余白(ピクセル)。取得される位置は、画面端からこの距離以上内側になります</param>
        /// <param name="screenPos">取得した画面上の位置(ピクセル)</param>
        /// <returns>位置を取得出来たか(始点が画面内にある場合、線の終点が画面内に収まっていない場合、線が表示されていない場合はfalse)</returns>
        public bool TryGetScreenEdgePoint( Camera camera, float screenMargin, out Vector2 screenPos )
        {
            screenPos = Vector2.zero;

            if( !gameObject.activeSelf || _points.Length < 2 ) { return false; }

            Rect screenRect = camera.pixelRect;
            Rect insetRect  = new Rect( screenRect.x + screenMargin, screenRect.y + screenMargin, screenRect.width - screenMargin * 2f, screenRect.height - screenMargin * 2f );

            // 始点(攻撃側のキャラクター)が画面内にあれば、見切れていない
            if( IsInsideScreen( camera, _points[0], screenRect, out _ ) ) { return false; }
            // 終点(対象タイル側)が余白の内側に収まっていなければ、表示出来る位置がない
            if( !IsInsideScreen( camera, _points[_points.Length - 1], insetRect, out _ ) ) { return false; }

            // 終点側から始点側へ辿り、最初に余白の外へ出る区間を探す
            for( int i = _points.Length - 2; 0 <= i; --i )
            {
                if( IsInsideScreen( camera, _points[i], insetRect, out _ ) ) { continue; }

                // 区間内で、余白の内側に留まる限界の位置を二分探索で求める
                Vector3 inside  = _points[i + 1];
                Vector3 outside = _points[i];
                for( int step = 0; step < 8; ++step )
                {
                    Vector3 middle = ( inside + outside ) * 0.5f;
                    if( IsInsideScreen( camera, middle, insetRect, out _ ) ) { inside = middle; }
                    else { outside = middle; }
                }

                IsInsideScreen( camera, inside, insetRect, out screenPos );
                return true;
            }

            return false;
        }

        /// <summary>
        /// 指定のワールド座標が、カメラの前方にあり、かつ画面上の指定の範囲内に映っているかを取得します
        /// </summary>
        private static bool IsInsideScreen( Camera camera, in Vector3 worldPos, in Rect rect, out Vector2 screenPos )
        {
            Vector3 pos = camera.WorldToScreenPoint( worldPos );
            screenPos   = pos;

            return 0f < pos.z && rect.Contains( screenPos );
        }

        /// <summary>
        /// 線を非表示にします
        /// </summary>
        public void Hide()
        {
            gameObject.SetActive( false );
        }
    }
}
