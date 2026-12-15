using Frontier.Registries;
using Frontier.Tutorial;
using Frontier.UI;
using Zenject;

namespace Frontier.Shop
{
    /// <summary>
    /// ShopScene 用の DI バインド設定。
    /// RecruitDiInstallerと同じ共通基盤(入力・チュートリアル・UI)に、ショップ用のバインドを加えたもの。
    /// Battle専用の SequenceFacade / SkillActionReservationQueue / CombatSkillEventController は含まない。
    /// </summary>
    public class ShopDiInstaller : MonoInstaller, IInstaller
    {
        /// <summary>
        /// DIコンテナのバインド対象を設定します
        /// </summary>
        public override void InstallBindings()
        {
            Container.Bind<ILocalizationService>().To<LocalizationService>().AsSingle();
            Container.Bind<ISaveHandler<TutorialSaveData>>().To<TutorialSaveHandler>().AsSingle();
            Container.Bind<InputFacade>().FromInstance( InputFacade.Instance ).AsCached();
            Container.Bind<Frontier.Sound.SoundEffectPlayer>().FromInstance( Frontier.Sound.SoundEffectPlayer.Instance ).AsCached();
            Container.BindInterfacesAndSelfTo<Frontier.Sound.InputSoundEffect>().AsSingle().NonLazy();   // 入力の種類に応じた操作音
            Container.Bind<TimeScaleController>().AsSingle();
            Container.Bind<TutorialFacade>().AsSingle();
            Container.Bind<CharacterFactory>().AsSingle();
            Container.Bind<UserDomain>().FromInstance( GameSession.Instance.UserDomain ).AsSingle();

            Container.Bind<IInstaller>().To<ShopDiInstaller>().FromInstance( this );

            Container.Bind<IUiSystem>().To<UISystem>().FromComponentInHierarchy().AsCached();
            // 戦闘エンティティ層(Character等)がShopSceneでもDI解決できるよう、DiInstaller.csと同じBindを用意する
            // (ShopScene用UISystemのBattleUiはnullを返すが、ShopSceneでは戦闘UI演出メソッドを呼ばないため問題ない)
            Container.Bind<ICharacterUiFeedback>().FromMethod( ctx => ctx.Container.Resolve<IUiSystem>().BattleUi ).AsCached();
            Container.Bind<TalkWindowPresenter>().AsSingle();
            Container.Bind<TalkWindowConfirmPresenter>().AsSingle();
            Container.Bind<GeneralHeaderPresenter>().AsSingle();
            Container.Bind<ScreenBlurOverlayPresenter>().AsSingle();
            Container.Bind<FilePathRegistry>().FromComponentInHierarchy().AsCached();
            Container.Bind<HierarchyBuilderBase>().To<HierarchyBuilder>().FromComponentInHierarchy().AsCached();
            // PrefabRegistry は全シーン共通の ScriptableObject アセット(Resources/PrefabRegistry)を共有する
            Container.Bind<PrefabRegistry>().FromInstance( UnityEngine.Resources.Load<PrefabRegistry>( "PrefabRegistry" ) ).AsCached();

            Container.Bind<ShopHandler>().AsSingle();
#if UNITY_EDITOR
            // シーン上に配置されたDebugMenuHandlerへの注入に必要となるため、DiInstaller.csと同じBindを用意する
            Container.Bind<Frontier.DebugTools.DebugMenu.DebugMenuItemRegistry>().AsSingle();
            Container.Bind<Frontier.DebugTools.DebugSettings>().FromInstance( Frontier.DebugTools.DebugSettings.Shared ).AsSingle();  // シーンをまたいで設定を保持するため共有インスタンスを使う
#endif // UNITY_EDITOR
        }

        /// <summary>
        /// 外部クラスからDIコンテナに対象をバインド設定します
        /// </summary>
        /// <typeparam name="T">バインド対象の型</typeparam>
        /// <param name="instance">バインド対象</param>
        public void InstallBindings<T>( T instance )
        {
            Container.Bind<T>().FromInstance( instance ).AsCached();
        }

        public void Rebind<T>( T instance )
        {
            Container.Rebind<T>().FromInstance( instance ).AsCached();
        }
    }
}
