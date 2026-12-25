using Frontier.Battle;
using Frontier.Entities;
using Frontier.Registries;
using Frontier.Sound;
using Frontier.Stage;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zenject;
using static Constants;

namespace Frontier.Combat
{
    /// <summary>
    /// 迷惑剣の実行処理です。
    /// 使用者以外の自陣営の全員から一斉にHPを吸い取り、その合計を攻撃力に変換して、対象を攻撃します
    /// (吸い取る量と変換後の攻撃力はLifeDrainForecaster、ダメージの算出はBattleCharacterCoordinator.ForecastAttackを参照)。
    /// 吸い取る相手ごとにエフェクト(PrefabRegistry.LifeDrainEffectPrefab)を再生し、
    /// エフェクト内の EffectEventID.APPLY_EFFECT のタイミングでHPを減らします。
    /// 攻撃は、使用者に生気が集まるエフェクト(PrefabRegistry.LifeDrainAbsorbEffectPrefab)内の、同じイベントのタイミングで始めます
    /// (エフェクトの余韻の終了は待ちません)。カメラは、同じエフェクト内の EffectEventID.TRANSIT_CAMERA のタイミングで寄り始めます。吸い取る相手が居ない場合は、演出を省いて攻撃します。
    /// 使用後の士気の変動は、他のスキルと同様にスキルデータ(MoraleChange)に従って行われます(SequenceFacade参照)。
    /// </summary>
    public class NuisanceSwordSA : NormalAttackSkillSA
    {
        [Inject] private PrefabRegistry _prefabReg    = null;
        [Inject] private SoundEffectPlayer _sePlayer  = null;

        private List<LifeDrainForecaster.Drain> _drains;
        private bool _isGathered;   // 吸い取った生気が使用者に集まったか

        [Inject]
        public NuisanceSwordSA( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
            _skillID = ActiveSkillID.NUISANCE_SWORD;
        }

        /// <summary>
        /// 吸い取る相手の全員が収まる位置まで引き、攻撃が命中するまでに使用者と対象へ寄ります
        /// </summary>
        protected override void PrepareCameraProcess()
        {
            if( IsCooperative || _target == null ) { return; }

            var combatants   = new List<Vector3> { _owner.GetPosition(), _target.GetPosition() };
            var participants = _btlCharaCdr.ForecastLifeDrains( _owner, _skillID ).Select( drain => drain.Victim.GetPosition() ).Concat( combatants ).ToList();

            _cameraProcess = _btlCamCtrl.CreateFramingSkillCameraProcess( participants, combatants );
        }

        protected override void StartAction()
        {
            // ダメージは、HPを吸い取る前の状態から算出する(吸い取った後では、吸い取れる量が変わってしまうため)
            base.StartAction();

            _drains     = _btlCharaCdr.ForecastLifeDrains( _owner, _skillID );
            _isGathered = false;
        }

        protected override void BeginPreAttack()
        {
            if( _drains.Count <= 0 ) { return; }

            foreach( var drain in _drains )
            {
                var effect = PlayTimelineEffect( _prefabReg.LifeDrainEffectPrefab, drain.Victim.transform, Vector3.zero, () => ApplyDrain( drain ) );
                if( effect == null ) { continue; }

                foreach( var homing in effect.GetComponentsInChildren<ParticleHoming>( true ) ) { homing.SetDestination( _owner.transform ); }
            }

            var absorbEffect = PlayTimelineEffect( _prefabReg.LifeDrainAbsorbEffectPrefab, _owner.transform, Vector3.zero, () => _isGathered = true );
            if( absorbEffect != null )
            {
                absorbEffect.OnEffectEvent += id =>
                {
                    if( id == EffectEventID.TRANSIT_CAMERA ) { _cameraProcess?.TransitNextPhase(); }
                };
            }
            _sePlayer.Play( _prefabReg.LifeDrainSe );
        }

        protected override bool UpdatePreAttack()
        {
            if( 0 < _drains.Count && !_isGathered ) { return false; }

            // 吸い取る演出を省いた場合等、まだ寄り始めていない場合はここで寄る(既に寄り始めている場合は何も起きない)
            _cameraProcess?.TransitNextPhase();
            return true;
        }

        /// <summary>
        /// HPを吸い取り、減った量を表示します
        /// </summary>
        private void ApplyDrain( LifeDrainForecaster.Drain drain )
        {
            // 吸い取る音はエフェクトの開始時に1度だけ鳴らしているため、命中の音は鳴らさない
            drain.Victim.BattleLogic.ReceiveAttackHit( _owner, -drain.Amount, DAMAGE_DISPLAY_TIME, null );
        }
    }
}
