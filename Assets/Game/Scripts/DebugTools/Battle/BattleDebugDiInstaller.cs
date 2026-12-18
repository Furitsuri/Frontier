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
        [Header( "BattleSceneの読み込み・読み込み直しを行う起点" )]
        [SerializeField] private BattleDebugSceneLauncher _launcher;

        [Header( "戦闘デバッグのメニュー等の表示物(BattleSceneへ生成する)" )]
        [SerializeField] private BattleDebugUI _uiPrefab;

        public override void InstallBindings()
        {
            // 起動時は、前回読み込んだ戦闘デバッグ用のデータ(無ければ既定のデータ)から戦闘を組み立てる。
            // BattleSceneを読み込み直しても、このシーンが保持するデータから組み立て直す
            var setupSource = new BattleDebugSetupSource();
            var data        = BattleDebugDataStorage.LoadOnLaunch( out string fileName );
            setupSource.SetData( data, fileName );

            Container.Bind<BattleDebugSetupSource>().FromInstance( setupSource ).AsSingle();
            Container.Bind<BattleDebugSceneLauncher>().FromInstance( _launcher ).AsSingle();
            // BattleScene側のGameRoutineControllerが、親コンテナであるこのコンテナから解決し、通常の戦闘の代わりに戦闘デバッグのルーチンを実行する
            Container.Bind<ILaunchRoutineFactory>().FromInstance( new BattleDebugRoutineFactory( _uiPrefab ) ).AsSingle();
        }
    }
}

#endif // UNITY_EDITOR
