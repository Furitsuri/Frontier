using Frontier.Entities;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Frontier
{
    /// <summary>
    /// 連携攻撃(渦巻きエフェクトの演出から、通常のカメラへ戻るまで)のカメラ挙動を管理するハンドラです。
    /// BattleCameraController から IBattleCameraSequence として参照されます。
    /// カメラの向きは開始時点のまま変えず、注視点の平行移動と、注視点からの距離(引き・寄り)のみで動かします。
    /// 遷移先は連携の途中で何度でも変わり得ますが、現在の位置と速度を引き継いで追いかけるため、
    /// 遷移の途中で変わった場合も、カメラの位置・注視点が飛ぶことはありません。
    /// 呼び出し側は連携の進行(開始・渦巻きエフェクトの表示・攻撃の開始・終了)のみを伝え、
    /// 平行移動(PanTo)・画面内への収め(Frame)・追従(Follow)のどれを用い、どこまで寄るかは、設定値に応じてこのクラスが決めます。
    /// </summary>
    public class CooperativeSequenceCameraHandler : IBattleCameraSequence
    {
        /// <summary>
        /// 連携攻撃用のカメラの設定値です(BattleCameraControllerのInspectorで編集します)
        /// </summary>
        [System.Serializable]
        public class Settings
        {
            [Tooltip( "遷移先へ到達するまでのおおよその秒数。大きいほどゆっくり動きます" )]
            public float SmoothTime = 0.2f;
            [Tooltip( "画面の中央から端までのうち、キャラクターを収める範囲の割合。小さいほど余白が広くなります" )]
            [Range( 0.3f, 1f )] public float FrameRate = 0.75f;
            [Tooltip( "連携の全員を一度に収めるために引いてよい距離の上限(通常のカメラ距離に対する倍率)。超える場合は、攻撃の組ごとに平行移動します" )]
            public float MaxZoomOutRate = 1.6f;

            [Space( 5 )]
            [Tooltip( "true: 渦巻きエフェクトの表示に合わせて、通常のカメラ距離のまま(ズームなしで)各キャラクターへ順に平行移動する / false: 画面内に収まっている限りカメラは動かさない" )]
            public bool EnableVortexCharacterFocus = true;

            [Space( 5 )]
            [Tooltip( "true: 攻撃中の使用者を追従し続ける / false: 画面内に収まっている限りカメラは動かさない" )]
            public bool EnableAttackerFollow = true;
            [Tooltip( "使用者を追従する際のカメラの距離(通常のカメラ距離に対する倍率)。小さいほど寄ります" )]
            public float FollowDistanceRate = 0.65f;
            [Tooltip( "使用者を追従する際の遅れのおおよその秒数。小さいほどぴったり追います" )]
            public float FollowSmoothTime = 0.2f;
        }

        // 収める位置は足元の座標で渡されるため、頭上までの高さを加えて収める
        private const float ACTOR_HEIGHT = 1.5f;
        // 遷移先との差がこの値を下回れば、遷移を終えたとみなす(残りの差は、通常のカメラの追従が滑らかに埋める)
        private const float SETTLED_TOLERANCE = 0.1f;

        // 収めるべき位置の中心が、注視点からカメラの距離に対してこの割合を超えて奥にある場合は、画面内であっても小さく写るため、収まっているとみなさない
        private const float FAR_DEPTH_RATE = 0.4f;

        private readonly BattleCameraSharedState _ctx;
        private readonly FollowingCameraHandler  _followingHandler;    // 通常のカメラ。寄り・引きの基準となる距離等の参照に用いる
        private readonly Settings _settings;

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

        /// <summary>遷移先へ到達したか</summary>
        public bool IsSettled =>
            ( _goalLookAt - _lookAt ).magnitude + Mathf.Abs( _goalDistance - _distance ) <= SETTLED_TOLERANCE;

        public CooperativeSequenceCameraHandler( BattleCameraSharedState sharedState, FollowingCameraHandler followingHandler, Settings settings )
        {
            _ctx              = sharedState;
            _followingHandler = followingHandler;
            _settings         = settings;
        }

        /// <summary>
        /// 現在のカメラの位置・向きを起点として制御を開始し、連携に関わる全ての位置が収まるよう遷移させます。
        /// 離れすぎていて収まらない場合は、最初に注目する位置のみを収めます。
        /// 渦巻きエフェクトの表示に合わせて各キャラクターへ順に向ける設定の場合は、続く FocusVortexCharacter に任せ、ここでは遷移させません。
        /// </summary>
        public void Begin( IReadOnlyList<Vector3> positions, IReadOnlyList<Vector3> firstFocusPositions )
        {
            var cameraTransform = _ctx.MainCamera.transform;

            _rotation    = cameraTransform.rotation;
            _minDistance = _followingHandler.TargetSelectDistance;
            _maxDistance = _followingHandler.Distance * _settings.MaxZoomOutRate;

            // 開始時点のカメラは注視点への追従の途中の場合があるため、注視点は実際の位置・向きから逆算する
            _distance         = Mathf.Max( Vector3.Dot( _ctx.LookAtPosition - cameraTransform.position, cameraTransform.forward ), _minDistance );
            _lookAt           = cameraTransform.position + cameraTransform.forward * _distance;
            _goalLookAt       = _lookAt;
            _goalDistance     = _distance;
            _lookAtVelocity   = Vector3.zero;
            _distanceVelocity = 0f;
            _followTargets.Clear();

            if( !_settings.EnableVortexCharacterFocus ) { FrameAll( positions, firstFocusPositions ); }
        }

        /// <summary>
        /// 渦巻きエフェクトを表示するキャラクターへカメラを向けます。
        /// 寄りは攻撃中の演出(FocusAttackers)に限定してメリハリを付けるため、ここでは通常のカメラ距離のまま平行移動のみを行います。
        /// 各キャラクターへ順に向けない設定の場合は、画面内に収まっていない場合のみ動かします。
        /// </summary>
        public void FocusVortexCharacter( Character chara )
        {
            if( _settings.EnableVortexCharacterFocus ) { PanTo( chara.transform.position, _followingHandler.Distance ); }
            else { Frame( new[] { chara.transform.position } ); }
        }

        /// <summary>
        /// これから攻撃する組の使用者たちを追従し始めます。
        /// 追従しない設定の場合は、連携に関わる全ての位置が収まるようにします(既に収まっている場合は動かしません)。
        /// 離れすぎていて収まらない場合は、次に注目する位置のみを収めます。
        /// </summary>
        public void FocusAttackers( IEnumerable<Character> attackers, IReadOnlyList<Vector3> positions, IReadOnlyList<Vector3> nextFocusPositions )
        {
            if( _settings.EnableAttackerFollow ) { Follow( attackers.Select( attacker => attacker.transform ) ); }
            else { FrameAll( positions, nextFocusPositions ); }
        }

        /// <summary>
        /// 通常のカメラの注視点・距離へ戻し始めます
        /// </summary>
        /// <param name="lastAttacker">戻った後に注視するキャラクター。nullの場合は現在の注視点のままとします</param>
        public void BeginReturn( Character lastAttacker )
        {
            _followTargets.Clear();
            if( lastAttacker != null ) { _goalLookAt = lastAttacker.transform.position; }
            _goalDistance = _followingHandler.CurrentDistance;
        }

        /// <summary>
        /// 制御を終え、通常のカメラが注視する座標を引き渡します。
        /// 通常のカメラの追従の開始は呼び出し元（BattleCameraController）が行います。
        /// </summary>
        public void Conclude()
        {
            _ctx.LookAtPosition = _goalLookAt;
        }

        public void Update()
        {
            float deltaTime = Mathf.Min( DeltaTimeProvider.DeltaTime, _followingHandler.MaxDeltaTime );
            if( deltaTime <= 0f ) { return; }

            UpdateFollowGoal();

            float smoothTime = ( 0 < _followTargets.Count ) ? _settings.FollowSmoothTime : _settings.SmoothTime;
            _lookAt   = Vector3.SmoothDamp( _lookAt, _goalLookAt, ref _lookAtVelocity, smoothTime, Mathf.Infinity, deltaTime );
            _distance = Mathf.SmoothDamp( _distance, _goalDistance, ref _distanceVelocity, smoothTime, Mathf.Infinity, deltaTime );

            _ctx.LookAtPosition = _lookAt;
            _ctx.MainCamera.transform.SetPositionAndRotation( _lookAt + _rotation * Vector3.back * _distance, _rotation );
        }

        /// <summary>
        /// 指定のキャラクターたちを追い続けます。複数の場合は、全員が収まるよう必要な分だけ引きます
        /// </summary>
        private void Follow( IEnumerable<Transform> targets )
        {
            _followTargets.Clear();
            _followTargets.AddRange( targets );
        }

        /// <summary>
        /// 全ての位置が収まるようにします。引いてよい距離の上限を超える場合は、優先する位置のみを収めます
        /// </summary>
        private void FrameAll( IReadOnlyList<Vector3> positions, IReadOnlyList<Vector3> priorityPositions )
        {
            if( positions.Count <= 0 ) { return; }

            Vector3 center = CalcFrameCenter( positions );
            if( CalcRequiredDistance( positions, center ) <= _maxDistance ) { Frame( positions ); }
            else { Frame( priorityPositions ); }
        }

        /// <summary>
        /// 指定の位置が全て収まるようにします。既に収まっていて、奥に離れすぎてもいない場合は遷移先を変えません
        /// </summary>
        private void Frame( IReadOnlyList<Vector3> positions )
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
        private void PanTo( in Vector3 lookAt, float distance )
        {
            _followTargets.Clear();
            _goalLookAt   = lookAt;
            _goalDistance = distance;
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
            _goalDistance = Mathf.Max( _followingHandler.Distance * _settings.FollowDistanceRate, CalcRequiredDistance( _followPositions, _goalLookAt ) );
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
            float tanVertical   = Mathf.Tan( _ctx.MainCamera.fieldOfView * 0.5f * Mathf.Deg2Rad ) * _settings.FrameRate;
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
