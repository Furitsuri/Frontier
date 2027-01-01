using Frontier.Stage;
using Frontier.UI;
using Frontier.Combat;
using Frontier.Battle;
using Frontier.DebugTools.DebugMenu;
using Frontier.Entities;
using Zenject;
using Frontier.Registries;
using Frontier.Tutorial;
using Frontier.Sequences;
using Frontier.Option;
using Frontier.Shop;

namespace Frontier
{
    public class DiInstaller : MonoInstaller, IInstaller
    {
        /// <summary>
        /// DIコンテナのバインド対象を設定します
        /// </summary>
        public override void InstallBindings()
        {
            Container.Bind<ILocalizationService>().To<LocalizationService>().AsSingle();
            Container.Bind<ISaveHandler<TutorialSaveData>>().To<TutorialSaveHandler>().AsSingle();
            Container.Bind<ISaveHandler<OptionSaveData>>().To<OptionSaveHandler>().AsSingle();
            Container.Bind<Frontier.Sound.SoundEffectPlayer>().FromInstance( Frontier.Sound.SoundEffectPlayer.Instance ).AsCached();
            Container.BindInterfacesAndSelfTo<Frontier.Sound.InputSoundEffect>().AsSingle().NonLazy();   // 入力の種類に応じた操作音
            Container.Bind<ISlotSaveHandler<UserSaveData>>().To<UserSaveHandler>().AsSingle();
            Container.Bind<IStageDataProvider>().To<StageDataProvider>().AsSingle();
            Container.Bind<InputFacade>().FromInstance( InputFacade.Instance ).AsCached();
            Container.Bind<TimeScaleController>().AsSingle();
            Container.Bind<SequenceFacade>().AsSingle();
            Container.Bind<SkillActionReservationQueue>().AsSingle();
            Container.Bind<GroupMoveRegistrationList>().AsSingle();
            Container.Bind<HoveredCharacterRangeDisplay>().AsSingle();
            Container.Bind<ProvisionalMoveOriginDisplay>().AsSingle();
            Container.Bind<AttackForecastLineDisplay>().AsSingle();
            Container.Bind<OperatingCharacterArrowDisplay>().AsSingle();
            Container.Bind<Frontier.Entities.Ai.TroopActionCoordinator>().AsSingle();
            Container.Bind<Frontier.Entities.Ai.AttackTelegraphRegistry>().AsSingle();
            Container.Bind<Frontier.Entities.Ai.AttackTelegraphPlanner>().AsSingle();
            Container.Bind<Frontier.Battle.GroundworkRegistry>().AsSingle();
            Container.Bind<Frontier.Battle.StatusEffectRegistry>().AsSingle();
            Container.Bind<Frontier.Battle.AnimaDropRegistry>().AsSingle();
            Container.Bind<Frontier.Battle.MoraleHandler>().AsSingle();
            Container.Bind<Frontier.Battle.MoraleCooperativeLimiter>().AsSingle();
            Container.Bind<Frontier.Battle.EnemyDefenceSkillPlanner>().AsSingle();
            Container.Bind<Frontier.Battle.GroundworkDisplay>().AsSingle();
            Container.Bind<Frontier.Battle.TrapTrigger>().AsTransient();
            Container.Bind<CharacterPortraitRegistry>().AsSingle();
            Container.Bind<AttackForecastIconPresenter>().AsSingle();
            Container.Bind<TutorialFacade>().AsSingle();
            Container.Bind<CharacterFactory>().AsSingle();
            Container.Bind<UserDomain>().FromInstance( GameSession.Instance.UserDomain ).AsSingle();

            Container.Bind<IInstaller>().To<DiInstaller>().FromInstance(this);

            Container.Bind<IUiSystem>().To<UISystem>().FromComponentInHierarchy().AsCached();
            // 戦闘エンティティ層(Character/BattleLogicBase/BattleAnimationEventReceiver)には、IUiSystem全体ではなく
            // 自身に紐づくUI演出だけを呼べる限定インターフェースを注入する
            Container.Bind<ICharacterUiFeedback>().FromMethod( ctx => ctx.Container.Resolve<IUiSystem>().BattleUi ).AsCached();
            Container.Bind<TalkWindowPresenter>().AsSingle();
            Container.Bind<TalkWindowConfirmPresenter>().AsSingle();
            Container.Bind<GeneralHeaderPresenter>().AsSingle();
            Container.Bind<ScreenBlurOverlayPresenter>().AsSingle();
            Container.Bind<ShopHandler>().AsSingle();
            Container.Bind<CombatSkillEventController>().FromComponentInHierarchy().AsCached();
            Container.Bind<FilePathRegistry>().FromComponentInHierarchy().AsCached();
            Container.Bind<HierarchyBuilderBase>().To<HierarchyBuilder>().FromComponentInHierarchy().AsCached();
            Container.Bind<OptionHandler>().FromComponentInHierarchy().AsCached();
            // PrefabRegistry は全シーン共通の ScriptableObject アセット(Resources/PrefabRegistry)を共有する
            Container.Bind<PrefabRegistry>().FromInstance( UnityEngine.Resources.Load<PrefabRegistry>( "PrefabRegistry" ) ).AsCached();
#if UNITY_EDITOR
            Container.Bind<DebugEditorMonoDriver>().FromComponentInHierarchy().AsCached();
            Container.Bind<DebugMenuHandler>().FromComponentInHierarchy().AsCached();
            Container.Bind<DebugMenuUI>().FromComponentInHierarchy().AsCached();
            Container.Bind<DebugMenuItemRegistry>().AsSingle();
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