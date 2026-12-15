using Frontier.Battle;
using Frontier.Combat;
using Frontier.Entities;
using Frontier.Registries;
using Frontier.Sound;
using UnityEngine;
using Zenject;
using static Constants;

namespace Frontier.Sequences
{
    public class SelfBuffSequence : ISequence
    {
        [Inject] private PrefabRegistry _prefabReg      = null;
        [Inject] private SoundEffectPlayer _sePlayer    = null;

        private enum State
        {
            DISP_BUFF_NAME = 0,
            EXE_BUFF,
        }

        private float _elapsedTime = 0f;
        private ActiveSkillID _skillID;
        private State _state;
        private Character _owner;

        public SelfBuffSequence( Character owner, ActiveSkillID skillID )
        {
            _owner          = owner;
            _skillID        = skillID;
        }

        public void Start()
        {
            _state = State.DISP_BUFF_NAME;
            ResetElapsedTime();
        }

        public void End()
        {
        }

        public bool Update()
        {
            _elapsedTime += Time.deltaTime;

            switch( _state )
            {
                case State.DISP_BUFF_NAME:
                    if( SELF_BUFF_DISP_NAME_TIME <= _elapsedTime )
                    {
                        ResetElapsedTime();

                        _owner.BattleLogic.AddBuffEffect();
                        _sePlayer.Play( GetBuffSe() );

                        _state = State.EXE_BUFF;
                    }
                    break;
                case State.EXE_BUFF:
                    if( SELF_BUFF_EXE_TIME <= _elapsedTime )
                    {
                        return true;
                    }
                    break;
            }

            return false;
        }

        /// <summary>
        /// 発動したスキルに対応する、バフの演出を表示した際の効果音を返します(対応が無い場合はnull)
        /// </summary>
        private SoundEffectData GetBuffSe()
        {
            switch( _skillID )
            {
                case ActiveSkillID.BUILD_UP:    return _prefabReg?.BuildUpSe;
                case ActiveSkillID.GUARD:       return _prefabReg?.GuardSe;
                default:                        return null;
            }
        }

        private void ResetElapsedTime()
        {
            _elapsedTime = 0f;
        }
    }
}