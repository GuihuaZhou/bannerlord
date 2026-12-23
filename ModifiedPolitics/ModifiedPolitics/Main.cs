using TaleWorlds.Localization;
using ModifiedPolitics.ClanInfluence.Config;
using ModifiedPolitics.ClanInfluence.Diagnostics;
using ModifiedPolitics.ClanInfluence.Behaviors;
using Bannerlord.UIExtenderEx;
using HarmonyLib;
using ModifiedPolitics.Models;
using ModifiedPolitics.Models.WarDisposition;
using ModifiedPolitics.Models.WarDisposition.Listeners.Battle;
using ModifiedPolitics.Models.WarDisposition.Listeners.Hero;
using ModifiedPolitics.Models.WarDisposition.Listeners.Territory;
using ModifiedPolitics.Governor.Behaviors;
using ModifiedPolitics.Governor.Config;
using ModifiedPolitics.HeroOffices.Behaviors;
using ModifiedPolitics.HeroOffices.Config;
using ModifiedPolitics.HeroOffices.Models;
using ModifiedPolitics.HeroOffices.Integration;
using ModifiedArmy.Army.Services;
using ModifiedPolitics.SettlementEconomy.Config;
using ModifiedPolitics.SettlementEconomy.Models;
using ModifiedPolitics.SettlementEconomy.Behaviors;
using ModifiedPolitics.Tool;
using ModifiedPolitics.SettlementAllocation.Behaviors;
using ModifiedPolitics.WarDisposition.Integration;
using ModifiedPolitics.WarDisposition.Config;
using ModifiedArmy.ForceManagement.Services;
using System;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace ModifiedPolitics
{
    public sealed class Main : MBSubModuleBase
    {
        private UIExtender _uiExtender;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            Assembly assembly = Assembly.GetExecutingAssembly();

            new Harmony("com.mod.ModifiedPolitics").PatchAll(assembly);

            _uiExtender = new UIExtender("ModifiedPolitics");
            _uiExtender.Register(assembly);
            _uiExtender.Enable();
        }

        protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
        {
            base.OnGameStart(game, gameStarterObject);

            if (game.GameType is Campaign
                && gameStarterObject is CampaignGameStarter campaignStarter)
            {
                ModifiedPolitics.ClanRelations.Patches.MilitaryRelationPatchSupport.FlushReports();
                ClanInfluenceConfigManager.Instance.Clear();
                try
                {
                    game.ObjectManager.RegisterType<ClanInfluenceCultureConfig>(
                        "ClanInfluenceCultureConfig", "ClanInfluenceCultureConfigs", 100U, true, false);
                    MBObjectManager.Instance.LoadXML("ClanInfluenceCultureConfigs", true);
                    ClanInfluenceConfigManager.Instance.Publish();
                    ClanInfluenceDiagnostics.ConfigurationLoaded();
                }
                catch (Exception exception)
                {
                    ClanInfluenceConfigManager.Instance.Clear();
                    ClanInfluenceDiagnostics.ConfigurationFailed(exception);
                }
                WarDispositionConfigManager.Instance.Clear();
                try
                {
                    game.ObjectManager.RegisterType<WarDispositionConfig>(
                        "WarDispositionConfig",
                        "WarDispositionConfigs",
                        100U,
                        true,
                        false);
                    MBObjectManager.Instance.LoadXML(
                        "WarDispositionConfigs",
                        true);
                    ModLogger.FileInfo(
                        new TextObject("{=MP_WarConfigOK}[War tendency] War disposition settings loaded.").ToString());
                }
                catch (Exception exception)
                {
                    WarDispositionConfigManager.Instance.Clear();
                    ModLogger.FileError(
                        new TextObject("{=MP_WarConfigFail}[War tendency] Failed to load war disposition settings. Startup stopped because {ERROR}.").SetTextVariable("ERROR", exception.Message).ToString());
                    throw;
                }

                SettlementEconomyConfigManager.Instance.Clear();
                try
                {
                    game.ObjectManager.RegisterType<SettlementEconomyConfig>(
                        "SettlementEconomyConfig",
                        "SettlementEconomyConfigs",
                        100U,
                        true,
                        false);
                    MBObjectManager.Instance.LoadXML(
                        "SettlementEconomyConfigs",
                        true);
                }
                catch (Exception exception)
                {
                    SettlementEconomyConfigManager.Instance.Clear();
                    ModLogger.Warn(
                        "[Settlement Economy] Configuration load failed; " +
                        "campaign population settlement is disabled. " + exception.Message);
                    throw;
                }
                // Register and load policy objects through Bannerlord's standard XML object pipeline.
                GovernorPolicyManager.Instance.Clear();
                game.ObjectManager.RegisterType<CultureGovernorPolicy>(
                    "CultureGovernorPolicy",
                    "CultureGovernorPolicies",
                    100U,
                    true,
                    false);
                MBObjectManager.Instance.LoadXML("CultureGovernorPolicies", true);

                // Isolation test 1: load only the XML-backed office configuration.
                OfficeConfigManager.Instance.Clear();
                try
                {
                    game.ObjectManager.RegisterType<OfficeCultureConfig>(
                        "HeroOfficeCultureConfig",
                        "HeroOfficeCultureConfigs",
                        100U,
                        true,
                        false);
                    MBObjectManager.Instance.LoadXML("HeroOfficeCultureConfigs", true);
                    ModLogger.FileInfo(new TextObject("{=MP_OfficeConfigOK}[Hero offices] Office settings loaded.").ToString());
                }
                catch (Exception exception)
                {
                    OfficeConfigManager.Instance.Clear();
                    ModLogger.Error(
                        new TextObject("{=MP_OfficeConfigFail}[Hero offices] Failed to load hero_offices.xml. The settings were cleared. Error was {ERROR}.").SetTextVariable("ERROR", exception.Message).ToString());
                }

                campaignStarter.AddModel(new WarPotentialModel());
                campaignStarter.AddModel(new NewBuildingConstructionModel());
                campaignStarter.AddModel(new SettlementEconomyFoodModel());
                campaignStarter.AddModel(
                    new SettlementEconomyVillageProductionModel());
                campaignStarter.AddModel(
                    new SettlementEconomyProsperityModel());
                campaignStarter.AddModel(new OfficeSettlementTaxModel());
                campaignStarter.AddModel(new SettlementEconomyClanFinanceModel());
                campaignStarter.AddModel(new OfficeSettlementLoyaltyModel());

                campaignStarter.AddBehavior(new AIBuildingAutoBoostBehavior());
                campaignStarter.AddBehavior(new SettlementPopulationBehavior());
                campaignStarter.AddBehavior(new SettlementAllocationBehavior());
                campaignStarter.AddBehavior(new FiscalModelCompatibilityBehavior());
                SettlementTaxPolicyRegistry.Clear();
                campaignStarter.AddBehavior(new SettlementTaxPolicyBehavior());
                // Fill governor vacancies by kingdom policy and allow cross-clan appointments.
                campaignStarter.AddBehavior(new KingdomGovernorAssignmentBehavior());
                campaignStarter.AddBehavior(new HeroOfficeBehavior());
                campaignStarter.AddBehavior(new ClanInfluenceDiagnosticsBehavior());
                campaignStarter.AddBehavior(new ModifiedPolitics.ClanDevelopment.Behaviors.ClanDevelopmentBehavior());
                campaignStarter.AddBehavior(new ModifiedPolitics.PoliticalBloc.Behaviors.PoliticalBlocBehavior());
                ArmyAuthorityProviderRegistry.Register(
                    new MarshalArmyAuthorityProvider());
                campaignStarter.AddBehavior(new OfficeApplicationAiBehavior());
                campaignStarter.AddBehavior(new LocalOfficeAiBehavior());
                campaignStarter.AddBehavior(new MarshalOfficeAiBehavior());
                campaignStarter.AddBehavior(new WarDispositionManager());
                WarDispositionProviderRegistry.Register(
                    new ModifiedPoliticsWarDispositionProvider());
                campaignStarter.AddBehavior(new PartyBattleEventBehavior());
                campaignStarter.AddBehavior(new HeroWarEventBehavior());
                campaignStarter.AddBehavior(new SettlementWarEventBehavior());
            }
        }
    }
}
