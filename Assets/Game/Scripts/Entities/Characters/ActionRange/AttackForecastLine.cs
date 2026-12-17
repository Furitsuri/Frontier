using UnityEngine;

namespace Frontier.Entities
{
    /// <summary>
    /// 攻撃して来る可能性のあるキャラクターから、対象のタイルへ向けて伸びる攻撃予告線1本分です。
    /// 線は対象のタイルまで到達させず、その手前で止めます。
    /// 線の形状の計算はArcLineBaseが担い、このクラスは軌跡のアニメーションと、見切れた攻撃側キャラクターを示すアイコンの位置計算を担います。
    /// 線は、全体を常に表示する(静止)ほか、始点から終点へ向けて線が伸びていき、終点に達したら始点から描き直すことを繰り返す(軌跡のアニメーション)ことも出来ます。
    /// アニメーションの速さはこのコンポーネントのInspector上の値で、見た目はプレハブ(AttackForecastLine.prefab)のLineRenderer側で設定します。
    /// 生成はPrefabRegistry.AttackForecastLinePrefabを基に、HierarchyBuilderBase経由で行ってください。
    /// </summary>
    public class AttackForecastLine : ArcLineBase
    {
        [Header( "軌跡のアニメーション" )]
        [SerializeField, Min( 0.01f )] private float _drawDuration = 0.5f;  // 始点から終点まで線が伸びきるまでの時間(秒)
        [SerializeField, Min( 0f )] private float _holdDuration = 0f;       // 伸びきった後、始点から描き直すまでの時間(秒)

        private Vector3[] _drawPoints = new Vector3[0]; // アニメーション中に、線の伸びている部分のみを描画するための各点のワールド座標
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
            bool isChanged = PlaceCurve( GetStartFromFoot( attackerFootPos ), targetTileSurfacePos );

            // 表示中の線と同じ線を表示し直す場合(カーソル移動の度に呼び出される場合など)は、アニメーションを途中から続ける
            bool isSameLine = gameObject.activeSelf && _isAnimated == isAnimated && !isChanged;
            if( !isSameLine ) { _elapsed = 0f; }

            _isAnimated = isAnimated;

            SampleCurve( _endRate, _points );
            ApplyDrawnPoints();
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
                LineRenderer.positionCount = _points.Length;
                LineRenderer.SetPositions( _points );
                return;
            }

            if( _drawPoints.Length != _points.Length ) { _drawPoints = new Vector3[_points.Length]; }

            float progress = Mathf.Clamp01( _elapsed / _drawDuration );
            SampleCurve( _endRate * progress, _drawPoints );
            LineRenderer.positionCount = _drawPoints.Length;
            LineRenderer.SetPositions( _drawPoints );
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
    }
}
