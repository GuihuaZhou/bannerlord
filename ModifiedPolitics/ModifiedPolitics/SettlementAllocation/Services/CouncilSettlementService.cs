// Internal fief voting writes no influence. This service publishes final ballots and settles pair relations.
// Campaign negotiation service alone executes rewards; legacy council debts are no longer created or retried.
// Native hero balances are authoritative. Campaign callbacks may throw after a native transfer has succeeded.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.SettlementAllocation.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace ModifiedPolitics.SettlementAllocation.Services
{
    internal static class CouncilSettlementService
    {
        /// <summary>Formal entry only, never preview. Preflight both endpoints before recording any effects.</summary>
        internal static void Confirm(CouncilArchive archive, SettlementElectionResult result, Action publish = null)
        {
            var d = result.Decision;
            if (result.Councils.Length == 0 || publish == null && archive.Contains(d)) return;
            var pairs = new List<SettlementRelationChange>();
            foreach (var m in result.Councils)
            {
                bool adjudicated = m.StepRounds && m.Chair == Clan.PlayerClan && m.Nominee != null && !m.Withdrawn;
                int highest = m.Applicants.Select(c => m.Votes.Where(v => v.Target == c).Sum(v => v.VoteWeight)).DefaultIfEmpty().Max();
                bool overridden = m.Votes.Where(v => v.Target == m.Nominee).Sum(v => v.VoteWeight) < highest;
                for (int i = 0; i < m.Votes.Length; i++)
                    for (int j = i + 1; j < m.Votes.Length; j++)
                    {
                        var a = m.Votes[i];
                        var b = m.Votes[j];
                        int raw = SettlementRelationModel.OrdinaryPairDelta(a, b);
                        var other = a.Voter == m.Chair ? b : b.Voter == m.Chair ? a : null;
                        int ruling = adjudicated && other != null
                            ? SettlementRelationModel.RoyalDelta(other, m.Nominee, d.Settlement.IsTown, overridden, m.Applicants)
                            : 0;
                        if (raw == 0 && ruling == 0) continue;
                        var change = new SettlementRelationChange(a.Voter.Leader, b.Voter.Leader, raw, ruling, 0,
                            SettlementRelationModel.ClampDelta((long)raw + ruling));
                        SettlementRelationshipReader.Read(change.First, change.Second, change.FirstClan, change.SecondClan, d);
                        pairs.Add(change);
                    }
            }
            if (publish == null) archive.Record(result);
            else publish();
            var negotiations = Campaign.Current.GetCampaignBehavior<Behaviors.SettlementAllocationBehavior>()?.Negotiations;
            foreach (var meeting in result.Councils) negotiations?.CompleteFaction(d, meeting.Chair, meeting.Votes);
            var relations = new List<(SettlementRelationChange Pair, int Before, int After)>();
            foreach (var change in pairs)
            {
                try
                {
                    int before = SettlementRelationshipReader.Read(change.First, change.Second, change.FirstClan, change.SecondClan, d);
                    int target = SettlementRelationModel.ClampTarget(before, change.Delta);
                    if (before != target) ChangeRelationAction.SetRelationBetweenHeroes(change.First, change.Second, target, false);
                    relations.Add((change, before, CharacterRelationManager.GetHeroRelation(change.First, change.Second)));
                }
                catch (Exception ex) { CouncilDiagnostics.RelationFailed(d, change, ex); }
            }
            CouncilDiagnostics.Meetings(result);
            CouncilDiagnostics.Relations(d, relations);
        }

        /// <summary>Three weekly instalments. Cumulative amounts avoid rounding losses and preserve actual arrears.</summary>
        internal static int Due(int total, int paid, int elapsed, bool periodic)
        {
            int steps = periodic ? Math.Min(3, Math.Max(0, elapsed / 7)) : 3;
            return Math.Max(0, (int)((long)total * steps / 3) - paid);
        }

    }
}
