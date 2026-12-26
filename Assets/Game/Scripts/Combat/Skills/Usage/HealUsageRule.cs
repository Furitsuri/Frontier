namespace Frontier.Combat
{
    /// <summary>
    /// 回復を、NPCが使用する条件です。
    /// 対象とする勢力に、HPが減っているキャラクターが1体でもいる場合に使用します
    /// </summary>
    public sealed class HealUsageRule : SkillUsageRule
    {
        public override bool CanUseInOwnPhase( in OwnPhaseSkillContext context )
        {
            foreach( var chara in context.GetTargetFactionCharacters() )
            {
                var status = chara.GetStatusRef;
                if( status.CurHP < status.MaxHP ) { return true; }
            }

            return false;
        }
    }
}
