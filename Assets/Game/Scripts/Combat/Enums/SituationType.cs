namespace Frontier.Combat
{
    /// <summary>
    /// スキルを使用出来る場面です。スキルを使用するキャラクターから見たフェーズで区別します
    /// (スキルが何を行うかはActionTypeで区別します)
    /// </summary>
    public enum SituationType : int
    {
        NONE = -1,

        OWN_PHASE,      // 自軍のフェーズ(攻撃・回復・布石等)
        OTHER_PHASE,    // 自軍以外のフェーズ(攻撃を受けた際の防御・反撃等)

        NUM,
    }
}
