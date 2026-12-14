// Clan split migration. Native parties retain their clan, roster and succession lifecycle.
using System;
using System.Linq;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace ModifiedPolitics.ClanDevelopment.Services
{
    internal static class ClanMemberTransferService
    {
        private static bool Commands(Hero h) => h.PartyBelongedTo != null &&
            (h.PartyBelongedTo.LeaderHero == h || h.PartyBelongedTo.IsLordParty && h.PartyBelongedTo.Owner == h);

        /// <summary>Re-evaluate command roles after callbacks so idle relatives leave before the next succession search.</summary>
        internal static void Move(ClanSplitPlan plan, Clan child, Diagnostics.SplitTrace trace, Diagnostics.SplitTrace.PartyObservation observations)
        {
            var pending = plan.Moving.ToList();
            while (pending.Count != 0)
            {
                var hero = pending.OrderBy(Commands).ThenByDescending(h => h == plan.Founder)
                    .ThenBy(h => h.StringId, StringComparer.Ordinal).First();
                trace.Processing(hero);
                if (hero.Clan != plan.Parent || !hero.IsAlive || ClanSplitPlanner.Conflict(hero) != null)
                    throw new InvalidOperationException("MemberChanged");
                if (hero.GovernorOf != null) ChangeGovernorAction.RemoveGovernorOf(hero);
                var party = hero.PartyBelongedTo;
                if (party != null)
                {
                    var owner = party.ActualClan;
                    if (party.LeaderHero == hero && party.IsLordParty) trace.Watch(observations, hero, party);
                    if (plan.Parent.Kingdom != plan.Kingdom)
                    {
                        if (party.Army?.LeaderParty == party) DisbandArmyAction.ApplyByUnknownReason(party.Army);
                        else if (party.Army != null) party.Army = null;
                        FactionHelper.FinishAllRelatedHostileActionsOfNobleToFaction(hero, child);
                    }
                    bool commander = party.LeaderHero == hero && party.IsLordParty;
                    if (commander && pending.Any(h => h != hero && !Commands(h)))
                        throw new InvalidOperationException("CommandChangedDuringTransfer");
                    party.MemberRoster.RemoveTroop(hero.CharacterObject, 1, default, 0);
                    MakeHeroFugitiveAction.Apply(hero, false);
                    if (commander)
                    {
                        DisbandPartyAction.StartDisband(party);
                        trace.Calls++;
                        observations.Report(party, "Returned");
                    }
                    if (party.LeaderHero == hero || hero.PartyBelongedTo != null || party.ActualClan != owner)
                        throw new InvalidOperationException("PartyDetachFailed");
                }
                if (hero == plan.Founder) child.SetLeader(hero);
                else hero.Clan = child;
                if (hero.Clan != child || party?.ActualClan == child || hero.GovernorOf != null)
                    throw new InvalidOperationException("MemberTransferFailed");
                pending.Remove(hero);
            }
        }
    }
}
