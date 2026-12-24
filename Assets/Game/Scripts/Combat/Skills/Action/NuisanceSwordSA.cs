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
    /// エフェクト内の EffectEventID.APPLY_EFFECT のタイミングでHPを減らします。吸い取る相手が居ない場合は、演出を省いて攻撃します。
    /// 使用後の士気の変動は、他のスキルと同様にスキルデータ(MoraleChange)に従って行われます(SequenceFacade参照)。
    /// </summary>
    public class NuisanceSwordSA : NormalAttackSkillSA
    {
        [Inject] private PrefabRegistry _prefabReg    = null;
        [Inject] private SoundEffectPlayer _sePlayer  = null;

        private List<LifeDrainForecaster.Drain> _drains;
        private float _attackWaitTime;  // 吸い取り終えてからの経過時間(秒)

        [Inject]
        public NuisanceSwordSA( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
            _skillID = ActiveSkillID.NUISANCE_SWORD;
        }

        /// <summary>
        /// 吸い取る相手の全員が収まる位置まで引き、攻撃の直前に使用者と対象へ寄ります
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

            _drains         = _btlCharaCdr.ForecastLifeDrains( _owner, _skillID );
            _attackWaitTime = 0f;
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

            PlayTimelineEffect( _prefabReg.LifeDrainAbsorbEffectPrefab, _owner.transform, Vector3.zero, null );
            _sePlayer.Play( _prefabReg.LifeDrainSe );
        }

        protected override bool UpdatePreAttack()
        {
            if( _drains.Count <= 0 )
            {
                _cameraProcess?.TransitNextPhase();
                return true;
            }
            if( !IsAllTimelineEffectsFinished() ) { return false; }

            // 引いていたカメラが寄るのを待ってから攻撃する
            if( _attackWaitTime <= 0f ) { _cameraProcess?.TransitNextPhase(); }
            _attackWaitTime += DeltaTimeProvider.DeltaTime;

            return LIFE_DRAIN_ATTACK_WAIT_TIME <= _attackWaitTime;
        }

        /// <summary>
        /// HPを吸い取り、減った量を表示します
        /// </summary>
        private void ApplyDrain( LifeDrainForecaster.Drain drain )
        {
            // 吸い取る音はエフェクトの開始時に1度だけ鳴らしているため、命中の音は鳴らさない
            drain.Victim.BattleLogic.ReceiveAttackHit( -drain.Amount, DAMAGE_DISPLAY_TIME, null );
        }
    }
}
