using Frontier.Battle;
using Frontier.Entities;
using Frontier.Registries;
using Frontier.Sound;
using Frontier.Stage;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Frontier.Combat
{
    /// <summary>
    /// 火球の実行処理です。
    /// 魔法の発動時に、使用者から範囲の中心のタイル(にいるキャラクター)へ火球(PrefabRegistry.FireBallPrefab)を撃ち出し、
    /// 着弾した時点で範囲を覆う爆発エフェクト(PrefabRegistry.FireBallExplosionEffectPrefab)を再生します。
    /// 爆発エフェクト内に設定された EffectEventID.APPLY_EFFECT のタイミングで、範囲内の対象全員にダメージを与えます
    /// (タイミングはエフェクトのTimeline上のEffectEventMarkerで調整)。
    /// 火球のプレハブが未設定の場合は撃ち出しを省き、即座に爆発させます。
    /// </summary>
    public class FireBallSA : MagicSABase
    {
        [Inject] private HierarchyBuilderBase _hierarchyBld = null;
        [Inject] private PrefabRegistry _prefabReg          = null;
        [Inject] private SoundEffectPlayer _sePlayer        = null;

        private readonly int _centerTileIndex;  // 着弾するタイル(対象選択で決定された範囲の中心)
        private FireBall _fireBall  = null;     // 撃ち出した火球(終了時に破棄する)
        private bool _isExploded    = false;    // 着弾して爆発したか

        public override int HitNumPerTarget => 1;

        [Inject]
        public FireBallSA( Character owner, List<CharacterKey> targetCharaKeys, int centerTileIndex, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
            Debug.Assert( 0 <= centerTileIndex, "火球の着弾するタイルが指定されていません。" );

            _skillID         = ActiveSkillID.FIRE_BALL;
            _centerTileIndex = centerTileIndex;
        }

        protected override void BeginCasting()
        {
            _isExploded = false;

            CharacterFacing.FaceTile( _owner, _centerTileIndex, _stageCtrl );
            SetupDamage( _btlCharaCdr, _targetCharacters );
        }

        protected override void OnCast()
        {
            _sePlayer.Play( _prefabReg?.FireBallLaunchSe );

            var prefab = _prefabReg?.FireBallPrefab;
            if( prefab == null )
            {
                Explode();
                return;
            }

            var fireBallObj = _hierarchyBld.CreateGameObject( prefab, true, prefab.name );
            _fireBall = fireBallObj.GetComponent<FireBall>();
            if( _fireBall == null )
            {
                Debug.LogWarning( $"{prefab.name} に FireBall が付いていないため、撃ち出さずに爆発させます。" );
                Object.Destroy( fireBallObj );
                Explode();
                return;
            }

            var firingPoint = _owner.transform.position;
            firingPoint.y += _owner.CameraParam.UICameraLookAtCorrectY;
            _fireBall.SetFiringPoint( firingPoint );
            _fireBall.SetTargetCoordinate( GetImpactCoordinate() );
            _fireBall.SetFlightTimeFromGridLength( _stageCtrl.CalcurateGridLength( _owner.BattleParams.TmpParam.CurrentTileIndex, _centerTileIndex ) );
            _fireBall.StartUpdateCoroutine( Explode );
        }

        protected override bool IsCastEffectFinished()
        {
            return _isExploded && IsAllTimelineEffectsFinished();
        }

        protected override void EndAction()
        {
            base.EndAction();

            if( _fireBall != null ) { _fireBall.Dispose(); }
            _fireBall = null;
        }

        /// <summary>
        /// 着弾地点を求めます。中心のタイルにキャラクターがいればそのキャラクターへ、いなければタイル上の同じ高さへ撃ち込みます
        /// </summary>
        private Vector3 GetImpactCoordinate()
        {
            var target = _targetCharacters.Find( c => c.BattleParams.TmpParam.CurrentTileIndex == _centerTileIndex );
            if( target != null )
            {
                var coordinate = target.transform.position;
                coordinate.y += target.CameraParam.UICameraLookAtCorrectY;
                return coordinate;
            }

            var tilePos = _stageCtrl.GetTileStaticData( _centerTileIndex ).CharaStandPos;
            tilePos.y += _owner.CameraParam.UICameraLookAtCorrectY;
            return tilePos;
        }

        /// <summary>
        /// 着弾地点で爆発エフェクトを再生し、エフェクト内のイベントのタイミングで範囲内の対象全員にダメージを与えます
        /// </summary>
        private void Explode()
        {
            _isExploded = true;
            _sePlayer.Play( _prefabReg?.FireBallExplosionSe );

            var position = _stageCtrl.GetTileStaticData( _centerTileIndex ).CharaStandPos;
            PlayTimelineEffect( _prefabReg?.FireBallExplosionEffectPrefab, null, position, () =>
            {
                foreach( var target in _targetCharacters ) { ApplyDamageToTarget( target ); }
            } );
        }
    }
}
