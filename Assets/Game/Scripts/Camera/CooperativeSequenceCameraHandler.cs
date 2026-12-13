using System.Collections.Generic;
using UnityEngine;

namespace Frontier
{
    /// <summary>
    /// 連携攻撃(渦巻きエフェクトの演出から、通常のカメラへ戻るまで)のカメラ挙動を管理するハンドラです。
    /// BattleCameraController から IBattleCameraSequence として参照されます。
    /// カメラの向きは開始時点のまま変えず、注視点の平行移動と、注視点からの距離(引き・寄り)のみで動かします。
    /// 遷移先は連携の途中で何度でも変わり得ますが、現在の位置と速度を引き継いで追いかけるため、
    /// 遷移の途中で変わった場合も、カメラの位置・注視点が飛ぶことはありません。
    /// 動かし方は、指定の位置を画面内に収める(Frame。既に収まっている場合は動かさない)か、
    /// 指定のキャラクターを追い続ける(Follow)かを、呼び出し側が選びます。
    /// </summary>
    public class CooperativeSequenceCameraHandler : IBattleCameraSequence
    {
        // 収める位置は足元の座標で渡されるため、頭上までの高さを加えて収める
        private const float ACTOR_HEIGHT = 1.5f;
        // 遷移先との差がこの値を下回れば、遷移を終えたとみなす(残りの差は、通常のカメラの追従が滑らかに埋める)
        private const float SETTLED_TOLERANCE = 0.1f;

        // 収めるべき位置の中心が、注視点からカメラの距離に対してこの割合を超えて奥にある場合は、画面内であっても小さく写るため、収まっているとみなさない
        private const float FAR_DEPTH_RATE = 0.4f;

        private readonly BattleCameraSharedState _ctx;
        private readonly float _smoothTime;
        private readonly float _frameRate;
        private readonly float _maxDeltaTime;

        private Quaternion _rotation;
        private float      _minDistance;
        private float      _maxDistance;

        private Vector3 _lookAt;
        private Vector3 _lookAtVelocity;
        private Vector3 _goalLookAt;
        private float   _distance;
        private float   _distanceVelocity;
        private float   _goalDistance;

        // 追従中のキャラクターの座標。追従していない場合は空
        private readonly List<Transform> _followTargets   = new List<Transform>();
        private readonly List<Vector3>   _followPositions = new List<Vector3>();
        private float _followDistance;
        private float _followSmoothTime;

        /// <summary>遷移先へ到達したか</summary>
        public bool IsSettled =>
            ( _goalLookAt - _lookAt ).magnitude + Mathf.Abs( _goalDistance - _distance ) <= SETTLED_TOLERANCE;

        /// <param name="smoothTime">遷移先へ到達するまでのおおよその秒数</param>
        /// <param name="frameRate">画面の中央から端までのうち、キャラクターを収める範囲の割合(0～1)</param>
        /// <param name="maxDeltaTime">1フレームあたりの経過時間の上限(秒)。処理の重いフレームの直後に、カメラが一気に進むのを防ぐ</param>
        public CooperativeSequenceCameraHandler( BattleCameraSharedState sharedState, float smoothTime, float frameRate, float maxDeltaTime )
        {
            _ctx          = sharedState;
            _smoothTime   = smoothTime;
            _frameRate    = frameRate;
            _maxDeltaTime = maxDeltaTime;
        }

        /// <summary>
        /// 現在のカメラの位置・向きを起点として制御を開始します。この時点ではカメラは動きません。
        /// </summary>
        /// <param name="minDistance">注視点からの距離の下限</param>
        /// <param name="maxDistance">全員を一度に収めるために引いてよい距離の上限</param>
        public void Begin( float minDistance, float maxDistance )
        {
            var cameraTransform = _ctx.MainCamera.transform;

            _rotation    = cameraTransform.rotation;
            _minDistance = minDistance;
            _maxDistance = maxDistance;

            // 開始時点のカメラは注視点への追従の途中の場合があるため、注視点は実際の位置・向きから逆算する
            _distance         = Mathf.Max( Vector3.Dot( _ctx.LookAtPosition - cameraTransform.position, cameraTransform.forward ), minDistance );
            _lookAt           = cameraTransform.position + cameraTransform.forward * _distance;
            _goalLookAt       = _lookAt;
            _goalDistance     = _distance;
            _lookAtVelocity   = Vector3.zero;
            _distanceVelocity = 0f;
            _followTargets.Clear();
        }

        /// <summary>
        /// 指定のキャラクターたちを追い続けます。複数の場合は、全員が収まるよう必要な分だけ引きます
        /// </summary>
        /// <param name="distance">注視点からの距離</param>
        /// <param name="smoothTime">追従の遅れのおおよその秒数</param>
        public void Follow( IEnumerable<Transform> targets, float distance, float smoothTime )
        {
            _followTargets.Clear();
            _followTargets.AddRange( targets );
            _followDistance   = distance;
            _followSmoothTime = smoothTime;
        }

        /// <summary>
        /// 全ての位置が収まるようにします。引いてよい距離の上限を超える場合は、優先する位置のみを収めます
        /// </summary>
        public void FrameAll( IReadOnlyList<Vector3> positions, IReadOnlyList<Vector3> priorityPositions )
        {
            if( positions.Count <= 0 ) { return; }

            Vector3 center = CalcFrameCenter( positions );
            if( CalcRequiredDistance( positions, center ) <= _maxDistance ) { Frame( positions ); }
            else { Frame( priorityPositions ); }
        }

        /// <summary>
        /// 指定の位置が全て収まるようにします。既に収まっていて、奥に離れすぎてもいない場合は遷移先を変えません
        /// </summary>
        public void Frame( IReadOnlyList<Vector3> positions )
        {
            _followTargets.Clear();
            if( positions.Count <= 0 ) { return; }

            Vector3 center   = CalcFrameCenter( positions );
            bool    isTooFar = _goalDistance * FAR_DEPTH_RATE < Vector3.Dot( center - _goalLookAt, _rotation * Vector3.forward );
            if( !isTooFar && CalcRequiredDistance( positions, _goalLookAt ) <= _goalDistance ) { return; }

            // 引き・寄りを繰り返さないよう、現在の距離で収まる場合は平行移動のみとする
            _goalLookAt   = center;
            _goalDistance = Mathf.Max( _minDistance, _goalDistance, CalcRequiredDistance( positions, _goalLookAt ) );
        }

        /// <summary>
        /// 指定の位置が中央に来るよう平行移動させます。続けて呼び出す場合も同じ距離を渡すことで、引き・寄りを伴わずに移動します
        /// </summary>
        public void PanTo( in Vector3 lookAt, float distance )
        {
            _followTargets.Clear();
            _goalLookAt   = lookAt;
            _goalDistance = distance;
        }

        /// <summary>
        /// 通常のカメラ(FOLLOWINGモード)の注視点・距離へ戻し始めます
        /// </summary>
        /// <param name="lookAtTarget">戻った後に注視するキャラクターの座標。nullの場合は現在の注視点のままとします</param>
        public void BeginReturn( Transform lookAtTarget, float followingDistance )
        {
            _followTargets.Clear();
            if( lookAtTarget != null ) { _goalLookAt = lookAtTarget.position; }
            _goalDistance = followingDistance;
        }

        /// <summary>
        /// 制御を終え、通常のカメラが注視する座標を引き渡します。
        /// FollowingPosition の再計算は呼び出し元（BattleCameraController）が行います。
        /// </summary>
        public void Conclude()
        {
            _ctx.LookAtPosition = _goalLookAt;
        }

        public void Update()
        {
            float deltaTime = Mathf.Min( DeltaTimeProvider.DeltaTime, _maxDeltaTime );
            if( deltaTime <= 0f ) { return; }

            UpdateFollowGoal();

            float smoothTime = ( 0 < _followTargets.Count ) ? _followSmoothTime : _smoothTime;
            _lookAt   = Vector3.SmoothDamp( _lookAt, _goalLookAt, ref _lookAtVelocity, smoothTime, Mathf.Infinity, deltaTime );
            _distance = Mathf.SmoothDamp( _distance, _goalDistance, ref _distanceVelocity, smoothTime, Mathf.Infinity, deltaTime );

            _ctx.LookAtPosition = _lookAt;
            _ctx.MainCamera.transform.SetPositionAndRotation( _lookAt + _rotation * Vector3.back * _distance, _rotation );
        }

        /// <summary>
        /// 追従中のキャラクターの現在の位置に合わせて、遷移先を更新します
        /// </summary>
        private void UpdateFollowGoal()
        {
            _followPositions.Clear();
            foreach( var target in _followTargets )
            {
                if( target != null ) { _followPositions.Add( target.position ); }
            }
            if( _followPositions.Count <= 0 ) { return; }

            _goalLookAt   = CalcFrameCenter( _followPositions );
            _goalDistance = Mathf.Max( _followDistance, CalcRequiredDistance( _followPositions, _goalLookAt ) );
        }

        /// <summary>
        /// 指定の位置が画面上で均等に収まる注視点を返します(カメラの向きを基準とした、全ての位置を囲む範囲の中心)
        /// </summary>
        private Vector3 CalcFrameCenter( IReadOnlyList<Vector3> positions )
        {
            Quaternion toCamera = Quaternion.Inverse( _rotation );

            var bounds = new Bounds( toCamera * positions[0], Vector3.zero );
            foreach( var position in positions )
            {
                bounds.Encapsulate( toCamera * position );
                bounds.Encapsulate( toCamera * ( position + Vector3.up * ACTOR_HEIGHT ) );
            }

            return _rotation * bounds.center;
        }

        /// <summary>
        /// 指定の注視点で、全ての位置を画面内に収めるために必要な、注視点からの距離を返します
        /// </summary>
        private float CalcRequiredDistance( IReadOnlyList<Vector3> positions, in Vector3 lookAt )
        {
            float tanVertical   = Mathf.Tan( _ctx.MainCamera.fieldOfView * 0.5f * Mathf.Deg2Rad ) * _frameRate;
            float tanHorizontal = tanVertical * _ctx.MainCamera.aspect;

            float required = 0f;
            foreach( var position in positions )
            {
                required = Mathf.Max( required, CalcRequiredDistance( position, lookAt, tanHorizontal, tanVertical ) );
                required = Mathf.Max( required, CalcRequiredDistance( position + Vector3.up * ACTOR_HEIGHT, lookAt, tanHorizontal, tanVertical ) );
            }
            return required;
        }

        private float CalcRequiredDistance( in Vector3 position, in Vector3 lookAt, float tanHorizontal, float tanVertical )
        {
            Vector3 local = Quaternion.Inverse( _rotation ) * ( position - lookAt );
            return Mathf.Max( Mathf.Abs( local.x ) / tanHorizontal, Mathf.Abs( local.y ) / tanVertical ) - local.z;
        }
    }
}
