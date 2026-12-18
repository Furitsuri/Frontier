using Frontier.Battle;
using Frontier.Combat;
using Frontier.Entities;
using System.Collections.Generic;
using UnityEngine;

namespace Frontier.Sequences
{
    public class CooperativeSkillEntry
    {
        public ActiveSkillID SkillID;
        public SkillActionBase SkillAction;
        public Character Attacker;
        public Character Target;
        public List<CharacterKey> AttackTargetCharaKeys;

        /// <summary>
        /// 指定のエントリたちの使用中にカメラへ収めるべき位置を集めます(SkillActionBase.CollectFramingPositions参照)
        /// </summary>
        public static List<Vector3> CollectFramingPositions( IEnumerable<CooperativeSkillEntry> entries )
        {
            var positions = new List<Vector3>();
            foreach( var entry in entries ) { entry.SkillAction.CollectFramingPositions( positions ); }
            return positions;
        }

        /// <summary>
        /// 指定のエントリたちの連携に参加するキャラクター(各エントリの使用者と攻撃対象)を、重複なく集めます。
        /// 攻撃対象は死亡するとキーで取得出来なくなるため、ダメージを与える前に呼び出してください
        /// </summary>
        public static void CollectParticipants( IEnumerable<CooperativeSkillEntry> entries, BattleCharacterCoordinator btlCharaCdr, List<Character> participants )
        {
            participants.Clear();
            foreach( var entry in entries )
            {
                CombatSequenceCleanup.CollectParticipants( entry.Attacker, entry.AttackTargetCharaKeys, btlCharaCdr, participants );
                CombatSequenceCleanup.AddUnique( participants, entry.Target );
            }
        }
    }

    public class CooperativeSkillSequenceParam
    {
        public List<CooperativeSkillEntry> Entries;
    }
}
