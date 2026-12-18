#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグで、BattleSceneに通常の戦闘の代わりに BattleDebugRoutineController を実行させます。
    /// BattleDebugSceneのDIコンテナ(BattleSceneのコンテナの親)にバインドされ、BattleScene側のGameRoutineControllerから使われます
    /// </summary>
    public class BattleDebugRoutineFactory : ILaunchRoutineFactory
    {
        private readonly BattleDebugUI _uiPrefab;

        public BattleDebugRoutineFactory( BattleDebugUI uiPrefab )
        {
            _uiPrefab = uiPrefab;
        }

        public SubRoutineController Create( HierarchyBuilderBase hierarchyBld )
        {
            // BattleSceneのDIコンテナで生成する(戦闘中の各処理(StageController等)はBattleScene側にバインドされているため)
            var routine = hierarchyBld.InstantiateWithDiContainer<BattleDebugRoutineController>( false );
            routine.SetUiPrefab( _uiPrefab );

            return routine;
        }
    }
}

#endif // UNITY_EDITOR
