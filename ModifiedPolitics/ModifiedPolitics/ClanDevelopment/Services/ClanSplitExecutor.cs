// Clan development. One synchronous native write sequence; the weekly behavior alone owns history and tendency.
using System;
using System.Linq;
using ModifiedPolitics.ClanDevelopment.Diagnostics;
using ModifiedPolitics.ClanDevelopment.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Core;

namespace ModifiedPolitics.ClanDevelopment.Services
{
    internal static class ClanSplitExecutor
    {
        /// <summary>Stop at the first failed postcondition. Native callbacks can already have published writes.</summary>
        internal static bool Execute(ClanSplitPlan p, Behaviors.ClanDevelopmentBehavior behavior, SplitTrace trace, SplitTrace.PartyObservation observations)
        {
            var parent = p.Parent;
            Clan child = null;
            string stage = "Preflight";

            int before = p.Payer.Gold, personal = p.Founder.Gold;
            try
            {
                // Validate the plan before CreateClan can publish any state. Re-read funds at transfer time.
                ClanSplitSelectionModel.Payment(p.Gold, before);
                var tiers = Campaign.Current.Models.ClanTierModel;
                int tier = tiers.CompanionToLordClanStartingTier;
                int required = tiers.GetRequiredRenownForTier(tier);
                var banner = Banner.CreateOneColoredBannerWithOneIcon(parent.Banner.GetPrimaryColor(),
                    parent.Banner.GetFirstIconColor(), p.Icon);
                if (banner.GetIconMeshId() != p.Icon || (long)personal + p.Gold > int.MaxValue)
                    throw new InvalidOperationException("InvalidResources");
                trace.Start(p);
                if (parent.Leader != p.Payer || !ClanPopulationService.IsEligible(parent) ||
                    p.Moving.Any(h => h.Clan != parent || !h.IsAlive || ClanSplitPlanner.Conflict(h) != null) ||
                    p.Gift != null && (p.Gift.OwnerClan != parent || p.Gift.IsUnderSiege ||
                        parent.Kingdom != p.Kingdom || ClanSplitPlanner.Pending(p.Kingdom, p.Gift)))
                    throw new InvalidOperationException("PreconditionsChanged");
                stage = "CreateClan";
                child = Clan.CreateClan(p.Seed);
                if (child.StringId != p.Id) throw new InvalidOperationException("UnexpectedClanId");
                child.ChangeClanName(p.Name, p.Name);
                child.Culture = parent.Culture;
                child.Banner = banner;
                child.Color = parent.Color;
                child.Color2 = parent.Color2;
                child.UpdateBannerColor(banner.GetPrimaryColor(), banner.GetFirstIconColor());
                child.IsNoble = true;
                child.SetInitialHomeSettlement(p.Home);
                if (child.HomeSettlement == null) throw new InvalidOperationException("MissingHome");
                stage = "Transfer";
                ClanMemberTransferService.Move(p, child, trace, observations);
                ValidateMembers(p, child);
                trace.Actor = "-";
                trace.Moved(p, child);
                stage = "ClanCreated";
                child.AddRenown(required - child.Renown, false);
                if (child.Tier != tier || child.Influence != 0) throw new InvalidOperationException("InvalidStartingStatus");
                child.CalculateMidSettlement();
                CampaignEventDispatcher.Instance.OnClanCreated(child, false);
                trace.Created = true;
                if (p.Gift != null)
                {
                    stage = "Join";
                    ChangeKingdomAction.ApplyByJoinToKingdom(child, p.Kingdom);
                    stage = "Gift";
                    if (parent.Kingdom != p.Kingdom || child.Kingdom != p.Kingdom || p.Kingdom.IsEliminated ||
                        p.Gift.OwnerClan != parent || parent.Fiefs.Count < 2 || p.Gift.IsUnderSiege ||
                        ClanSplitPlanner.Pending(p.Kingdom, p.Gift)) throw new InvalidOperationException("FiefChanged");
                    ChangeOwnerOfSettlementAction.ApplyByGift(p.Gift, p.Founder);
                }
                ValidateAssets(p, child);
                stage = "Gold";
                before = p.Payer.Gold;
                personal = p.Founder.Gold;
                int amount = ClanSplitSelectionModel.Payment(p.Gold, before);
                if ((long)personal + amount > int.MaxValue) throw new OverflowException();
                if (amount > 0) GiveGoldAction.ApplyBetweenCharacters(p.Payer, p.Founder, amount);
                if (before - p.Payer.Gold != amount || p.Founder.Gold - personal != amount)
                    throw new InvalidOperationException("GoldTransferFailed");
                trace.Before = before;
                trace.Personal = personal;
                trace.Assets(p, child, amount);
                stage = "Relations";
                int age = Campaign.Current.Models.AgeModel.HeroComesOfAge;
                foreach (var a in p.Staying.Where(h => h.Age >= age))
                    foreach (var b in p.Moving.Where(h => h.Age >= age))
                    {
                        trace.Processing(a, b);
                        a.SetPersonalRelation(b, 100);
                        if (a.GetBaseHeroRelation(b) != 100) throw new InvalidOperationException("PersonalRelationFailed");
                        trace.Pairs++;
                    }
                trace.Actor = "-";
                stage = "Home";
                foreach (var clan in new[] { parent, child })
                {
                    clan.ConsiderAndUpdateHomeSettlement();
                    foreach (var h in clan.Heroes.ToArray()) h.UpdateHomeSettlement();
                    clan.CalculateMidSettlement();
                }
                ValidateAssets(p, child);
                if (before - p.Payer.Gold != amount || p.Founder.Gold - personal != amount)
                    throw new InvalidOperationException("BalanceChanged");
                stage = "Lineage";
                if (!behavior.Lineages.TryRegisterLineage(child.StringId, parent.StringId, p.Root.StringId,
                    p.Founder.StringId, CampaignTime.Now, out var reason)) throw new InvalidOperationException(reason);
                stage = "RelationCheck";
                int relation = Patches.ClanRelationPrecision.Observe(parent, child, behavior);
                trace.Relation = relation;
                if (relation != 100)
                    throw new InvalidOperationException("RelationInitializationIncomplete");

                return true;
            }
            catch (Exception ex)
            {
                trace.Before = before;
                trace.Personal = personal;
                trace.Failed(p, child, stage, ex, behavior);
                return false;
            }
        }

        /// <summary>Compare actual native membership after callbacks against both sides of the original partition.</summary>
        private static void ValidateMembers(ClanSplitPlan p, Clan child)
        {
            if (p.Parent.Leader != p.Payer || child.Leader != p.Founder ||
                p.Moving.Any(h => !h.IsAlive || h.Clan != child) || p.Staying.Any(h => !h.IsAlive || h.Clan != p.Parent) ||
                !ClanPopulationService.TryBuild(child, out var branch, out _) || branch.AdultCount != p.Adults ||
                branch.AdultCount + branch.MinorCount != p.Moving.Length ||
                !ClanPopulationService.TryBuild(p.Parent, out var main, out _) || main.AdultCount != p.Remaining ||
                main.AdultCount + main.MinorCount != p.Staying.Length) throw new InvalidOperationException("MembershipChanged");
        }

        private static void ValidateAssets(ClanSplitPlan p, Clan child)
        {
            ValidateMembers(p, child);
            if (child.Kingdom != p.Kingdom || child.Culture != p.Parent.Culture || child.Name.ToString() != p.Name.ToString()
                || child.Banner.GetIconMeshId() != p.Icon || child.Fiefs.Count != (p.Gift == null ? 0 : 1)
                || p.Gift != null && (p.Gift.OwnerClan != child || ClanSplitPlanner.Pending(p.Kingdom, p.Gift)))
                throw new InvalidOperationException("ClanAssetsChanged");
        }
    }
}
