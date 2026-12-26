using Frontier.Battle;
using Frontier.Entities;
using System.Collections.Generic;

namespace Frontier.Combat
{
    /// <summary>
    /// NPCが攻撃を受ける際に、防御スキルを使用するかを判断するための状況です(DefenceSkillRule参照)。
    /// 既に使用ONにした防御スキルの効果は、予測に含まれます
    /// </summary>
    public readonly struct DefenceSkillContext
    {
        private readonly BattleCharacterCoordinator _btlCharaCdr;

        private readonly IReadOnlyList<Character> _attackers;

        public readonly Character Defender;

        /// <summary>
        /// 攻撃者です。連携攻撃の場合は、最初に攻撃するキャラクターを指します
        /// </summary>
        public Character Attacker => _attackers[0];

        /// <param name="attackers">防御側を攻撃するキャラクター(連携攻撃の場合は複数)。使用するスキルは使用ONにしておくこと</param>
        public DefenceSkillContext( IReadOnlyList<Character> attackers, Character defender, BattleCharacterCoordinator btlCharaCdr )
        {
            _attackers      = attackers;
            Defender        = defender;
            _btlCharaCdr    = btlCharaCdr;
        }

        /// <summary>
        /// この攻撃で受けるダメージの総量を予測します(連携攻撃の場合は、全員分の合計)
        /// </summary>
        /// <param name="defenceSkillID">追加で使用するものとして予測に含める防御スキル。NONEの場合は現在の状態のまま予測します</param>
        public int ForecastDamage( ActiveSkillID defenceSkillID = ActiveSkillID.NONE )
        {
            int damage = 0;
            foreach( var attacker in _attackers )
            {
                damage += _btlCharaCdr.ForecastAttack( attacker, Defender, ActiveSkillID.NONE, defenceSkillID ).TotalDamage;
            }

            return damage;
        }

        /// <summary>
        /// 攻撃を受けた後に反撃した場合に、攻撃者へ与えるダメージの総量を予測します
        /// </summary>
        public int ForecastCounterDamage()
        {
            return _btlCharaCdr.ForecastAttack( Defender, Attacker ).TotalDamage;
        }

        /// <summary>
        /// 指定のダメージを受けた場合に倒れるかを取得します
        /// </summary>
        public bool IsLethal( int damage ) => Defender.GetStatusRef.CurHP <= damage;
    }
}
