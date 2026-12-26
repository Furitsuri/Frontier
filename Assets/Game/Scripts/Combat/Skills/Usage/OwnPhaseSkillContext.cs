using Frontier.Battle;
using Frontier.Entities;
using Frontier.Stage;
using System.Collections.Generic;

namespace Frontier.Combat
{
    /// <summary>
    /// NPCが自フェーズでスキルを使用するかを判断するための状況です(SkillUsageRule参照)
    /// </summary>
    public readonly struct OwnPhaseSkillContext
    {
        private readonly BattleCharacterCoordinator _btlCharaCdr;
        private readonly StageController _stageCtrl;

        public readonly Character User;
        public readonly ActiveSkillID SkillID;

        public OwnPhaseSkillContext( Character user, ActiveSkillID skillID, BattleCharacterCoordinator btlCharaCdr, StageController stageCtrl )
        {
            User            = user;
            SkillID         = skillID;
            _btlCharaCdr    = btlCharaCdr;
            _stageCtrl      = stageCtrl;
        }

        /// <summary>
        /// スキルが対象とする勢力のキャラクターを、範囲内にいるかによらず列挙します
        /// </summary>
        public IEnumerable<Character> GetTargetFactionCharacters()
        {
            var targetFaction   = SkillRangeRules.Get( SkillID, _stageCtrl, User ).TargetFaction;
            var isTargetTag     = BattleLogicBase.GetTargetFactionPredicate( targetFaction, User.GetCharacterTag() );

            foreach( var chara in _btlCharaCdr.GetCharacterEnumerable( CHARACTER_TAG.PLAYER, CHARACTER_TAG.ENEMY, CHARACTER_TAG.OTHER ) )
            {
                if( isTargetTag( chara.GetCharacterTag() ) ) { yield return chara; }
            }
        }
    }
}
