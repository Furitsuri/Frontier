using System.Collections.Generic;
using UnityEngine;

namespace Frontier
{
    /// <summary>
    /// 開始時点のカメラの向きを保ったまま、フェーズごとに指定した位置の全てが画面に収まるよう、引き・寄りと平行移動を行うスキル用カメラ演出です。
    /// 離れた位置に居る複数のキャラクターへ同時に演出を行うスキル等で用います。
    /// </summary>
    public class FramingCameraProcess : ISkillCameraProcess
    {
        private readonly IReadOnlyList<Vector3>[] _phases;
        private readonly float _minDistance;
        private readonly float _maxDistance;
        private readonly float _frameRate;
        private readonly float _duration;

        private BattleCameraSharedState _ctx;
        private int _phaseIndex;
        private float _elapsed;
        private Quaternion _rotation;
        private Vector3 _fromPosition;
        private Vector3 _fromLookAt;
        private Vector3 _targetPosition;
        private Vector3 _lookAtPosition;

        /// <param name="phases">フェーズごとの、画面に収める位置(足元の座標)。1つ以上のフェーズが必要です</param>
        /// <param name="minDistance">注視点からカメラまでの距離の下限</param>
        /// <param name="maxDistance">注視点からカメラまでの距離の上限(超える場合は、収まりきらなくてもこの距離とします)</param>
        /// <param name="frameRate">画面の中央から端までのうち、キャラクターを収める範囲の割合</param>
        /// <param name="duration">1つのフェーズの移動にかける秒数</param>
        public FramingCameraProcess( IReadOnlyList<Vector3>[] phases, float minDistance, float maxDistance, float frameRate, float duration )
        {
            _phases      = phases;
            _minDistance = minDistance;
            _maxDistance = maxDistance;
            _frameRate   = frameRate;
            _duration    = duration;
        }

        public void Begin( BattleCameraSharedState sharedState, Vector3 fromPosition, Quaternion fromRotation )
        {
            _ctx        = sharedState;
            _rotation   = fromRotation;
            _phaseIndex = 0;
            StartPhase( fromPosition );

            _ctx.Presenter?.SetActiveParameterWindows( false );
        }

        public void TransitNextPhase()
        {
            if( _phases.Length - 1 <= _phaseIndex ) { return; }

            ++_phaseIndex;
            StartPhase( _ctx.MainCamera.transform.position );
        }

        public void Update()
        {
            _elapsed = Mathf.Min( _elapsed + DeltaTimeProvider.DeltaTime, _duration );
            float t  = Mathf.SmoothStep( 0f, 1f, ( 0f < _duration ) ? _elapsed / _duration : 1f );

            _ctx.MainCamera.transform.SetPositionAndRotation( Vector3.Lerp( _fromPosition, _targetPosition, t ), _rotation );
            // 注視点は、終了後のFOLLOWINGモードの戻り先や、遮蔽タイルの判定に使われるため、カメラの移動に合わせて更新する
            _ctx.LookAtPosition = Vector3.Lerp( _fromLookAt, _lookAtPosition, t );
        }

        public void End()
        {
            _ctx.Presenter?.SetActiveParameterWindows( true );
        }

        private void StartPhase( Vector3 fromPosition )
        {
            _elapsed      = 0f;
            _fromPosition = fromPosition;
            _fromLookAt   = _ctx.LookAtPosition;

            var positions   = _phases[_phaseIndex];
            _lookAtPosition = CameraFraming.CalcCenter( _rotation, positions );

            float distance  = Mathf.Clamp( CameraFraming.CalcRequiredDistance( _ctx.MainCamera, _rotation, positions, _lookAtPosition, _frameRate ), _minDistance, _maxDistance );
            _targetPosition = _lookAtPosition + _rotation * Vector3.back * distance;
        }
    }
}
