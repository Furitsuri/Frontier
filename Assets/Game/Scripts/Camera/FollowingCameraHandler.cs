using UnityEngine;
using static Constants;

namespace Frontier
{
    /// <summary>
    /// 演出中以外の通常のカメラ(FOLLOWINGモード)の挙動を管理するハンドラです。
    /// 選択カーソル等の注視点の追従、左右・上下のカメラ回転、ズームイン・アウト、攻撃対象選択中の寄りを担います。
    /// カメラを動かすのは、BattleCameraController が他の演出(IBattleCameraSequence)を動かしていない間のみです。
    /// </summary>
    public class FollowingCameraHandler
    {
        private enum CameraDirection { LEFT, RIGHT }

        /// <summary>
        /// 通常のカメラの設定値です(BattleCameraControllerのInspectorで編集します)
        /// </summary>
        [System.Serializable]
        public class Settings
        {
            [Tooltip( "左右の回転で、1回の入力につき回転する角度" )]
            public float SlideStepAngle = 30f;
            [Tooltip( "左右の回転1回にかける秒数" )]
            public float SlideDuration = 0.3f;
            [Tooltip( "左右の回転の入力として扱う、横方向の入力量の下限" )]
            public float InputThreshold = 0f;

            [Space( 5 )]
            [Tooltip( "上下方向の入力量に対する回転量の係数" )]
            public float InputCoefficientOnCameraSlide = 3f;
            [Tooltip( "上下の角度の下限" )]
            public float AngleYZMin = 30f;
            [Tooltip( "上下の角度の上限" )]
            public float AngleYZMax = 80f;

            [Space( 5 )]
            [Tooltip( "ズームの、入力1回(マウスホイール1目盛り)あたりの距離倍率の変化量。初期距離を1とした倍率で指定します" )]
            public float ZoomStep = 0.1f;
            [Tooltip( "ズームインの限界(初期距離を1とした距離倍率の下限)" )]
            public float ZoomScaleMin = 0.6f;
            [Tooltip( "ズームアウトの限界(初期距離を1とした距離倍率の上限)" )]
            public float ZoomScaleMax = 1.5f;
            [Tooltip( "ズームの入力後、目標の距離へ追いつくまでのおおよその秒数" )]
            public float ZoomSmoothTime = 0.12f;

            [Space( 5 )]
            [Tooltip( "注視点の移動に追いつくまでの秒数" )]
            public float FollowDuration = 1f;
            [Tooltip( "追従・左右回転に用いる、1フレームあたりの経過時間の上限(秒)。処理の重いフレームの直後に、カメラが一気に進んで飛んだように見えるのを防ぎます。連携攻撃用のカメラにも用います" )]
            public float MaxDeltaTime = 1f / 30f;
        }

        private readonly BattleCameraSharedState _ctx;
        private readonly Settings _settings;

        private bool  _cameraSliding          = false;
        private bool  _slideInputConsumed     = false; // 現在の押下で左右回転を既に行ったか。入力を一度離して押し直すまで次の左右回転を受け付けない
        private bool  _targetSelectZoomActive = false; // 攻撃対象選択中のズームが有効か
        private float _slideElapsedTime       = 0f;
        private float _followElapsedTime      = 0f;
        private float _angleXZ                = 0f;
        private float _angleYZ                = 0f;
        private float _startAngleXZ           = 0f;
        private float _goalAngleXZ            = 0f;
        private float _zoomScale              = 1f; // 現在の距離倍率(初期距離を1とする)
        private float _goalZoomScale          = 1f; // ズーム入力による目標の距離倍率
        private float _zoomVelocity           = 0f; // ズームの平滑化(SmoothDamp)用

        /// <summary>1フレームあたりの経過時間の上限(秒)</summary>
        public float MaxDeltaTime => _settings.MaxDeltaTime;

        public float InitialAngleXZ { get; private set; } = 0f;
        public float AngleXZ => _angleXZ;

        /// <summary>通常のカメラ距離(戦闘開始時の距離。ズーム操作の影響を受けません)</summary>
        public float Distance { get; private set; } = 0f;
        /// <summary>ズーム操作による距離倍率(初期距離を1とする)</summary>
        public float ZoomScale => _zoomScale;
        /// <summary>ズーム操作を反映した通常のカメラ距離</summary>
        public float ZoomedDistance => Distance * _zoomScale;
        /// <summary>攻撃対象選択中のカメラ距離。ズーム操作による距離から少しだけ寄る。プレイヤー以外のスキル使用時のカメラ演出(ApproachCameraProcess)もこの距離まで寄る</summary>
        public float TargetSelectDistance => ZoomedDistance * BATTLE_CAMERA_TARGET_SELECT_ZOOM_SCALE;
        /// <summary>現在用いるべきカメラ距離。攻撃対象選択中は通常の距離より少しだけ近づける</summary>
        public float CurrentDistance => _targetSelectZoomActive ? TargetSelectDistance : ZoomedDistance;

        public FollowingCameraHandler( BattleCameraSharedState sharedState, Settings settings )
        {
            _ctx      = sharedState;
            _settings = settings;
        }

        /// <summary>
        /// 現在のカメラの姿勢を基準に、注視点・距離・角度を初期化します
        /// </summary>
        public void Init()
        {
            _ctx.PrevCameraPosition = _ctx.MainCamera.transform.position;
            _ctx.LookAtPosition     = _ctx.MainCamera.transform.position + _ctx.MainCamera.transform.forward;
            _ctx.FollowingPosition  = _ctx.MainCamera.transform.position;

            var offset     = _ctx.FollowingPosition - _ctx.MainCamera.transform.forward;
            Distance       = offset.magnitude;
            InitialAngleXZ = _angleXZ = Vector3.Angle( Vector3.back, new Vector3( offset.x, 0, offset.z ) );
            _angleYZ       = Vector3.Angle( Vector3.back, new Vector3( 0, offset.y, offset.z ) );
            _zoomScale     = _goalZoomScale = 1f;
            _zoomVelocity  = 0f;
        }

        public void Update()
        {
            // 処理の重いフレーム(フェーズ開始時のAIの索敵等)があっても、その直後にカメラが一気に進まないよう、経過時間に上限を設ける
            // (上限を超えた分の時間は、カメラの動きが遅れる。TransformHandler.LimitMoveDeltaTimeと同様の考え方)
            float deltaTime = Mathf.Min( DeltaTimeProvider.DeltaTime, _settings.MaxDeltaTime );

            UpdateZoom( deltaTime );

            if( _cameraSliding )
            {
                _slideElapsedTime += deltaTime;
                bool isSlideEnd    = ( _settings.SlideDuration <= _slideElapsedTime );
                // 終了時は誤差を残さないよう目標角度そのものに合わせる
                _angleXZ = isSlideEnd
                    ? ( _goalAngleXZ + 360f ) % 360f
                    : Mathf.Lerp( _startAngleXZ, _goalAngleXZ, _slideElapsedTime / _settings.SlideDuration );

                RefreshFollowingPosition();
                _ctx.PrevCameraPosition = _ctx.MainCamera.transform.position = _ctx.FollowingPosition;
                _ctx.MainCamera.transform.rotation = Quaternion.Euler( _angleYZ, _angleXZ, 0f );

                _cameraSliding = !isSlideEnd;
            }
            else
            {
                // MEMO : position を決定してから LookAt を設定しないと画面にかくつきが発生する
                _followElapsedTime = Mathf.Clamp( _followElapsedTime + deltaTime, 0f, _settings.FollowDuration );
                _ctx.MainCamera.transform.position = Vector3.Lerp( _ctx.PrevCameraPosition, _ctx.FollowingPosition, _followElapsedTime / _settings.FollowDuration );
                _ctx.MainCamera.transform.rotation = Quaternion.Euler( _angleYZ, _angleXZ, 0f );
            }
        }

        /// <summary>
        /// 注視点を変更し、現在のカメラ位置から追従させます。左右回転中は受け付けません
        /// </summary>
        public void SetLookAt( in Vector3 lookAt )
        {
            if( _cameraSliding ) { return; }

            _ctx.LookAtPosition = lookAt;
            RestartFollow();
        }

        /// <summary>
        /// 攻撃対象選択中のズームの有効・無効を設定します。カメラへ反映させるには RestartFollow を呼び出してください
        /// </summary>
        /// <returns>設定が変わったか</returns>
        public bool SetTargetSelectZoomActive( bool isActive )
        {
            if( _targetSelectZoomActive == isActive ) { return false; }

            _targetSelectZoomActive = isActive;
            return true;
        }

        /// <summary>
        /// 現在のカメラ位置を起点に、現在の注視点への追従を始めます。
        /// 他の演出から通常のカメラへ戻す際も、これを呼び出すことで、カメラの位置が飛ばずに繋がります
        /// </summary>
        public void RestartFollow()
        {
            _ctx.PrevCameraPosition = _ctx.MainCamera.transform.position;
            RefreshFollowingPosition();
            _followElapsedTime      = 0f;
        }

        /// <summary>
        /// 現在のカメラ位置で追従を終えた状態にします(既に目標位置へ到達している演出から戻す際に用います)
        /// </summary>
        public void CompleteFollow()
        {
            _ctx.PrevCameraPosition = _ctx.MainCamera.transform.position;
            _followElapsedTime      = _settings.FollowDuration;
        }

        /// <summary>
        /// 追従の目標位置を、現在の注視点・角度・距離から求め直します
        /// </summary>
        public void RefreshFollowingPosition()
        {
            _ctx.FollowingPosition = CalcPosition( _ctx.LookAtPosition, CurrentDistance );
        }

        /// <summary>
        /// 現在のカメラ角度を保ったまま、注視点から指定の距離だけ離れたカメラ座標を求めます
        /// </summary>
        /// <param name="lookAt">注視点</param>
        /// <param name="distance">注視点からカメラまでの距離</param>
        /// <returns>カメラ座標</returns>
        public Vector3 CalcPosition( in Vector3 lookAt, float distance )
        {
            return Quaternion.Euler( _angleYZ, _angleXZ, 0 ) * Vector3.back * distance + lookAt;
        }

        /// <summary>
        /// カメラの操作入力を受け付け、左右・上下の回転を行います
        /// </summary>
        public bool AcceptInput( InputContext context )
        {
            if( !context.GetButton( GameButton.PointerRight ) ) { return false; }

            // 入力を一度離して押し直された場合のみ、次の左右回転を受け付けられるようにする(回転中に押し直された場合も有効)
            if( context.IsNewPress ) { _slideInputConsumed = false; }

            if( _cameraSliding )                     { return false; }  // 回転中は入力を受け付けない
            if( context.Stick.SqrMagnitude() <= 0f ) { return false; }

            // 左右は1回の押下につき1度だけ、一定角度の回転を行う。
            // 上下操作中のわずかな横ぶれで回転しないよう、横方向が主体の入力のみを対象とする
            float absX = Mathf.Abs( context.Stick.x );
            if( !_slideInputConsumed && 0f < absX && _settings.InputThreshold <= absX && Mathf.Abs( context.Stick.y ) <= absX )
            {
                _slideInputConsumed = true;
                StartSlide( context.Stick.x < 0 ? CameraDirection.LEFT : CameraDirection.RIGHT );

                return true;
            }

            _angleYZ = Mathf.Clamp( _angleYZ - context.Stick.y * _settings.InputCoefficientOnCameraSlide, _settings.AngleYZMin, _settings.AngleYZMax );
            RefreshFollowingPosition();
            _ctx.PrevCameraPosition = _ctx.FollowingPosition;

            return true;
        }

        /// <summary>
        /// ズームの操作入力を受け付け、目標の距離倍率を変更します(奥・上方向への入力で寄る)
        /// </summary>
        public bool AcceptZoomInput( InputContext context )
        {
            if( context.Scroll == 0f ) { return false; }

            _goalZoomScale = Mathf.Clamp( _goalZoomScale - context.Scroll * _settings.ZoomStep, _settings.ZoomScaleMin, _settings.ZoomScaleMax );

            return true;
        }

        /// <summary>
        /// 距離倍率を目標へ滑らかに近づけます。
        /// 注視点への追従の途中でも位置が飛ばないよう、追従の起点・目標の両方を、距離の変化分だけ視線方向へずらします
        /// </summary>
        private void UpdateZoom( float deltaTime )
        {
            if( Mathf.Approximately( _zoomScale, _goalZoomScale ) ) { return; }

            float prevDistance = CurrentDistance;
            _zoomScale = Mathf.SmoothDamp( _zoomScale, _goalZoomScale, ref _zoomVelocity, _settings.ZoomSmoothTime, Mathf.Infinity, deltaTime );
            if( Mathf.Abs( _goalZoomScale - _zoomScale ) < 0.001f )
            {
                _zoomScale    = _goalZoomScale;
                _zoomVelocity = 0f;
            }

            var shift = Quaternion.Euler( _angleYZ, _angleXZ, 0 ) * Vector3.back * ( CurrentDistance - prevDistance );
            _ctx.PrevCameraPosition += shift;
            RefreshFollowingPosition();
        }

        private void StartSlide( CameraDirection dir )
        {
            _cameraSliding    = true;
            _slideElapsedTime = 0f;
            _angleXZ          = ( _angleXZ + 360f ) % 360f;
            _startAngleXZ     = _angleXZ;
            _goalAngleXZ      = ( dir == CameraDirection.LEFT ) ? _angleXZ - _settings.SlideStepAngle : _angleXZ + _settings.SlideStepAngle;
        }
    }
}
