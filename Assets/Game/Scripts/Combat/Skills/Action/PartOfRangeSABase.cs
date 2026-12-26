using Frontier.Battle;
using Frontier.Entities;
using Frontier.Stage;
using System.Collections.Generic;

namespace Frontier.Combat
{
    /// <summary>
    /// 範囲の一部(TargetingMode.PART_OF_RANGE)を対象とし、対象全員に効果を及ぼすスキルの基底クラスです(処理の流れはStationarySABaseを参照)。
    /// MEMO : TargetingMode.PART_OF_RANGEのスキルは、必ずこのクラスの派生クラスで実行します(ActiveSkillsData.CreateSkillAction参照)
    /// </summary>
    public abstract class PartOfRangeSABase : StationarySABase
    {
        protected PartOfRangeSABase( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
        }
    }
}
