#if UNITY_EDITOR

namespace Frontier.DebugTools.StageEditor
{
    public enum EditorCharacterParamTag : int
    {
        PREFAB = 0,
        LEVEL,
        MAX_HP,
        ATK,
        DEF,
        MOVE_RANGE,
        JUMP_FORCE,
        MIN_ATK_RANGE,
        MAX_ATK_RANGE,
        SKILL_GAUGE_MAX,
        SKILL_GAUGE_RECOVERY,
        THINK_TYPE,
        INTERCEPT_TYPE,
        INTERCEPT_GROUP_ID,
        INIT_GRID_INDEX,
        INIT_DIR,
        SKILL_1,
        SKILL_2,
        SKILL_3,
        SKILL_4,
        PASSIVE_1,
        PASSIVE_2,

        NUM,
    }
}

#endif // UNITY_EDITOR
