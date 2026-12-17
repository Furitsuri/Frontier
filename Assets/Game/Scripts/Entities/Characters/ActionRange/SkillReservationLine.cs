using UnityEngine;

namespace Frontier.Entities
{
    /// <summary>
    /// 連携予約をしたキャラクターから、その攻撃対象へ結ぶ連携予告線1本分です。
    /// 線の形状の計算はArcLineBaseが担い、このクラスは縁取り等の重ね描きと終点の矢じり、予約者の頭の上から線を出す処理を担います。
    /// 画面が煩雑にならないよう、また攻撃予告線と区別できるよう、アニメーションは行わず常に線全体を表示します。
    /// 見た目はプレハブ(SkillReservationLine.prefab)の各LineRenderer側で設定します(色はSkillReservationPresenterが連携のテーマカラーで染めます)。
    /// 生成はPrefabRegistry.SkillReservationLinePrefabを基に、HierarchyBuilderBase経由で行ってください。
    /// </summary>
    public class SkillReservationLine : ArcLineBase
    {
        [Header( "始点" )]
        [Tooltip( "頭の位置から線を出す場合(ShowFromHead)の、頭の骨から線の始点までの高さ" )]
        [SerializeField] private float _startHeightAboveHead = 0.5f;

        [Header( "重ね描き・矢じり" )]
        [Tooltip( "線本体と同じ形を重ねて描くLineRenderer(縁取り等)。前後関係は各LineRendererのOrder in Layerで指定します" )]
        [SerializeField] private LineRenderer[] _overlayRenderers = new LineRenderer[0];
        [Tooltip( "線の終点に付ける矢じりを描くLineRenderer。2点の線の太さを先細りにして三角形を描きます。縁取り等で重ねる場合は全て指定します。未指定なら矢じりは付けません" )]
        [SerializeField] private LineRenderer[] _headRenderers = new LineRenderer[0];
        [Tooltip( "矢じりの長さ。線本体は矢じりの根元で止めます" )]
        [SerializeField, Min( 0f )] private float _headLength = 0.3f;

        private readonly Vector3[] _headPoints = new Vector3[2];   // 矢じりの根元と先端のワールド座標

        /// <summary>
        /// 予約者の足元から対象タイルの表面へ向かう線を表示します(頭の位置が分からない場合に用います)
        /// </summary>
        /// <param name="attackerFootPos">予約者の足元の座標</param>
        /// <param name="targetTileSurfacePos">対象タイルの表面座標</param>
        public void Show( Vector3 attackerFootPos, Vector3 targetTileSurfacePos )
        {
            ShowBetween( GetStartFromFoot( attackerFootPos ), targetTileSurfacePos );
        }

        /// <summary>
        /// 予約者の頭の上から対象タイルの表面へ向かう線を表示します
        /// </summary>
        /// <param name="attackerHeadPos">予約者の頭の骨の座標</param>
        /// <param name="targetTileSurfacePos">対象タイルの表面座標</param>
        public void ShowFromHead( Vector3 attackerHeadPos, Vector3 targetTileSurfacePos )
        {
            ShowBetween( attackerHeadPos + Vector3.up * _startHeightAboveHead, targetTileSurfacePos );
        }

        /// <summary>
        /// 指定の始点から対象タイルの表面へ向かう線を、縁取り・矢じりと合わせて表示します
        /// </summary>
        private void ShowBetween( Vector3 start, Vector3 targetTileSurfacePos )
        {
            PlaceCurve( start, targetTileSurfacePos );

            // 矢じりを付ける場合は、線本体を矢じりの根元で止め、根元から終点までを矢じりとする。
            // 根元の媒介変数は、終点での曲線の速さ(媒介変数あたりの移動距離)から近似して求める
            bool hasHead = 0 < _headRenderers.Length && 0f < _headLength;
            float bodyEndRate = _endRate;
            if( hasHead )
            {
                float speed = EvaluateCurveDerivative( _endRate ).magnitude;
                bodyEndRate = ( 0f < speed ) ? Mathf.Max( 0f, _endRate - _headLength / speed ) : _endRate;
            }
            SampleCurve( bodyEndRate, _points );
            _headPoints[0] = _points[_points.Length - 1];
            _headPoints[1] = EvaluateCurve( _endRate );

            ApplyPoints( LineRenderer, _points );
            foreach( var overlay in _overlayRenderers ) { ApplyPoints( overlay, _points ); }
            foreach( var head in _headRenderers )
            {
                if( null == head ) { continue; }

                head.enabled = hasHead;
                if( hasHead ) { ApplyPoints( head, _headPoints ); }
            }

            gameObject.SetActive( true );
        }

        /// <summary>
        /// 指定のLineRendererへ各点を反映します
        /// </summary>
        private static void ApplyPoints( LineRenderer lineRenderer, Vector3[] points )
        {
            if( null == lineRenderer ) { return; }

            lineRenderer.positionCount = points.Length;
            lineRenderer.SetPositions( points );
        }
    }
}
