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
    }

    public class CooperativeSkillSequenceParam
    {
        public List<CooperativeSkillEntry> Entries;
    }
}
