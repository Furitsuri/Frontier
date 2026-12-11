using Frontier.Entities;
using System.Collections.Generic;
using UnityEngine;

namespace Frontier
{
    /// <summary>
    /// 連携スキルシーケンスにおけるカメラ挙動を管理するハンドラです。
    /// BattleCameraController から IBattleCameraSequence として参照されます。
    /// 連携は、同時に発動する攻撃の「組」ごとに進むため、組の使用者と攻撃対象が全員収まる位置へカメラを遷移させます。
    /// 使用者たちの中心から攻撃対象たちの中心へ向かう方向を前方とし、使用者たちの左後方・上方から、両者の中間を注視します。
    /// キャラクター間の広がりが大きい場合は、その分カメラを引きます(使用者と攻撃対象が1体ずつで近い場合は、既定の距離のままです)。
    /// </summary>
    public class CooperativeSequenceCameraHandler : IBattleCameraSequence
    {
        private readonly BattleCameraSharedState _ctx;
        private readonly float _xzDistance;
        private readonly float _height;
        private readonly float _lerpDuration;
        private readonly float _spreadZoomOutFactor;

        private float   _lerpElapsed;
        private Vector3 _targetCameraPosition;
        private Vector3 _prevLookAtPosition;
        private Vector3 _lookAtPosition;

        public CooperativeSequenceCameraHandler(
            BattleCameraSharedState sharedState,
            float xzDistance,
            float height,
            float lerpDuration,
            float spreadZoomOutFactor )
        {
            _ctx                 = sharedState;
            _xzDistance          = xzDistance;
            _height              = height;
            _lerpDuration        = lerpDuration;
            _spreadZoomOutFactor = spreadZoomOutFactor;
        }

        /// <summary>
        /// 連携スキルシーケンス開始時の初期化を行います（StartCooperativeSkillSequence に相当）。
        /// </summary>
        public void Begin( IReadOnlyList<Character> attackers, IReadOnlyList<Character> targets )
        {
            _prevLookAtPosition = _ctx.LookAtPosition;
            SetDestination( attackers, targets );

            _ctx.Presenter?.SetActiveParameterWindows( false );
        }

        /// <summary>
        /// 次に発動する組へカメラを滑らかに遷移させます（TransitToNextCooperativeAttackers に相当）。
        /// </summary>
        public void TransitToNext( IReadOnlyList<Character> attackers, IReadOnlyList<Character> targets )
        {
            _prevLookAtPosition = _lookAtPosition;
            SetDestination( attackers, targets );
        }

        /// <summary>
        /// シーケンス終了時の後処理を行います（EndCooperativeSkillSequence の一部に相当）。
        /// FollowingPosition の再計算は呼び出し元（BattleCameraController）が行います。
        /// </summary>
        public void Conclude( Character lastAttacker )
        {
            _ctx.LookAtPosition = lastAttacker != null
                ? lastAttacker.transform.position
                : _ctx.MainCamera.transform.position + _ctx.MainCamera.transform.forward;

            _ctx.Presenter?.SetActiveParameterWindows( true );
        }

        public void Update()
        {
            _lerpElapsed = Mathf.Clamp( _lerpElapsed + DeltaTimeProvider.DeltaTime, 0f, _lerpDuration );
            float t = _lerpDuration > 0f ? _lerpElapsed / _lerpDuration : 1f;

            _ctx.MainCamera.transform.position = Vector3.Lerp( _ctx.PrevCameraPosition, _targetCameraPosition, t );
            var lookAt = Vector3.Lerp( _prevLookAtPosition, _lookAtPosition, t );
            _ctx.MainCamera.transform.LookAt( lookAt );
        }

        /// <summary>
        /// 指定の使用者と攻撃対象が全員収まるカメラの遷移先を設定し、現在の位置からの遷移を開始します
        /// </summary>
        private void SetDestination( IReadOnlyList<Character> attackers, IReadOnlyList<Character> targets )
        {
            Vector3 atkCenter = CalcCenter( attackers );
            Vector3 tgtCenter = ( targets != null && 0 < targets.Count ) ? CalcCenter( targets ) : atkCenter;

            _lookAtPosition = ( atkCenter + tgtCenter ) * 0.5f;

            // 注視点から最も離れたキャラクターまでの距離(水平方向)に応じて、カメラを引く
            float maxSpread = Mathf.Max( CalcMaxHorizontalDistance( attackers, _lookAtPosition ), CalcMaxHorizontalDistance( targets, _lookAtPosition ) );
            float xzDistance = Mathf.Max( _xzDistance, maxSpread * _spreadZoomOutFactor );
            float height     = ( _xzDistance > 0f ) ? _height * ( xzDistance / _xzDistance ) : _height;   // 見下ろす角度を保つ

            _targetCameraPosition   = CalcCameraPosition( atkCenter, tgtCenter, xzDistance, height );
            _ctx.PrevCameraPosition = _ctx.MainCamera.transform.position;
            _lerpElapsed            = 0f;
        }

        /// <summary>
        /// 使用者たちの中心→攻撃対象たちの中心の XZ 前方を基準に、左後方・Y 上方のカメラ座標を返します。
        /// </summary>
        private static Vector3 CalcCameraPosition( Vector3 atkCenter, Vector3 tgtCenter, float xzDistance, float height )
        {
            Vector3 forwardXZ = tgtCenter - atkCenter;
            forwardXZ.y = 0f;
            if( forwardXZ.sqrMagnitude < 0.0001f ) { forwardXZ = Vector3.forward; }
            forwardXZ.Normalize();

            Vector3 rightXZ     = Vector3.Cross( forwardXZ, Vector3.up );
            Vector3 dirToCamera = ( -forwardXZ - rightXZ ).normalized;

            return atkCenter + dirToCamera * xzDistance + Vector3.up * height;
        }

        private static Vector3 CalcCenter( IReadOnlyList<Character> characters )
        {
            Vector3 center = Vector3.zero;
            foreach( var chara in characters ) { center += chara.transform.position; }
            return center / characters.Count;
        }

        private static float CalcMaxHorizontalDistance( IReadOnlyList<Character> characters, Vector3 origin )
        {
            float maxDist = 0f;
            if( characters == null ) { return maxDist; }

            foreach( var chara in characters )
            {
                Vector3 diff = chara.transform.position - origin;
                diff.y = 0f;
                maxDist = Mathf.Max( maxDist, diff.magnitude );
            }
            return maxDist;
        }
    }
}
