using Frontier.Battle;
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
        public override void InstallBindings()
        {
            // 起動時は、前回読み込んだ戦闘デバッグ用のデータ(無ければ既定のデータ)から戦闘を組み立てる
            var setupSource = new BattleDebugSetupSource();
            var data        = BattleDebugDataStorage.LoadOnLaunch( out string fileName );
            setupSource.SetData( data, fileName );

            Container.Bind<BattleDebugSetupSource>().FromInstance( setupSource ).AsSingle();
            // BattleScene側のGameRoutineControllerが、親コンテナであるこのコンテナから解決して戦闘の組み立てに使う
            Container.Bind<IBattleSetupSource>().FromInstance( setupSource ).AsSingle();
        }
    }
}

#endif // UNITY_EDITOR
