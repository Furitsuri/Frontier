using Frontier.Combat;
using UnityEngine;

namespace Frontier.Entities
{
    /// <summary>
    /// 相手へ駆け寄らず、その場で近接攻撃モーションを再生するシーケンスです。
    /// ステージ上でそのまま攻撃を完結させる InPlaceAttackSequence で使用します。
    /// </summary>
    public class InPlaceClosedAttackAnimationSequence : ICombatAnimationSequence
    {
        private Character _character;
        private BattleAnimationEventReceiver _animReceiver;
        private bool _isAttacking;

        public void Init( Character character )
        {
            _character      = character;
            _animReceiver   = character.BtlAnimReceiver;
            _isAttacking    = false;
        }

        /// <summary>
        /// その場での近接攻撃シーケンスを開始します
        /// </summary>
        public void StartSequence()
        {
            _isAttacking = true;

            _character.AnimCtrl.SetAnimator( _animReceiver.BeginAttack( _character.BattleParams.SkillModifiedParam.AddAtkNum, true ) );
        }

        /// <summary>
        /// その場での近接攻撃の流れを更新します
        /// </summary>
        /// <param name="departure">未使用(移動を伴わないため)</param>
        /// <param name="destination">未使用(移動を伴わないため)</param>
        /// <returns>終了判定</returns>
        public bool UpdateSequence( in Vector3 departure, in Vector3 destination )
        {
            if( !_isAttacking ) return false;

            if( _animReceiver.IsEndAttackAnimation() )
            {
                _character.AnimCtrl.SetAnimator( AnimDatas.AnimeConditionsTag.WAIT );
                _isAttacking = false;

                return true;
            }

            return false;
        }
    }
}
