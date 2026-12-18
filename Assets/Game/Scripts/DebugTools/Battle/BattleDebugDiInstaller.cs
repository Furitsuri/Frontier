using Frontier.Battle;
using UnityEngine;
using Zenject;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// BattleDebugSceneのDIコンテナのバインドを設定します。
    /// このコンテナは、加算ロードするBattleSceneのコンテナの親になります。
    /// 戦闘本体のバインドはBattleScene側(DIInstaller)が持つため、ここには戦闘デバッグ専用のものだけを置きます
    /// </summary>
    public class BattleDebugDiInstaller : MonoInstaller
    {
        // MEMO : デバッグ用のデータ領域を用意するまでの間、既存のステージのデータファイルから戦闘を組み立てる
        [Header( "戦闘デバッグで読み込むステージ名(FilePathRegistryのステージ名)" )]
        [SerializeField] private string _stageName = "test_stage";

        public override void InstallBindings()
        {
            // BattleScene側のGameRoutineControllerが、親コンテナであるこのコンテナから解決して戦闘の組み立てに使う
            Container.Bind<IBattleSetupSource>().FromInstance( new StageFileBattleSetupSource( _stageName ) ).AsSingle();
        }
    }
}

#endif // UNITY_EDITOR
