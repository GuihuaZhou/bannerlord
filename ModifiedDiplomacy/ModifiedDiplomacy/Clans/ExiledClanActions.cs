// Executes native peace and membership actions. Native state is authoritative after callbacks.
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace ModifiedDiplomacy.Clans
{
    internal static class ExiledClanActions
    {
        /// <summary>Repairs ordinary wars once per pair and day without interrupting active battles.</summary>
        internal static void MakePeace(Clan clan, HashSet<(Clan, Kingdom)> attempted)
        {
            foreach (Kingdom kingdom in Kingdom.All.Where(k => !k.IsEliminated).ToArray())
            {
                if (!ExiledClanPolicy.IsExiledClan(clan))
                    return;
                if (kingdom.IsEliminated || !clan.IsAtWarWith(kingdom) || !attempted.Add((clan, kingdom)))
                    continue;
                if (ExiledClanPolicy.HasActiveEvent(clan) ||
                    Campaign.Current.Models.DiplomacyModel.IsAtConstantWar(clan, kingdom))
                {
                    ExiledClanDiagnostics.Debug("PeaceBlocked", clan, kingdom,
                        ExiledClanPolicy.HasActiveEvent(clan) ? "reason=ActiveEvent" : "reason=PermanentWar");
                    continue;
                }

                try
                {
                    ExiledClanDiagnostics.Debug("PeaceBegin", clan, kingdom, "before=War");
                    MakePeaceAction.Apply(clan, kingdom);
                    if (clan.IsAtWarWith(kingdom))
                        ExiledClanDiagnostics.Warn("PeaceFailed", clan, kingdom, "reason=StillAtWar");
                    else
                        ExiledClanDiagnostics.Info("PeaceSucceeded", clan, kingdom, "before=War after=Neutral");
                }
                catch (Exception exception)
                {
                    ExiledClanDiagnostics.Error("PeaceFailed", clan, kingdom,
                        $"afterWar={clan.IsAtWarWith(kingdom)} exception={exception}");
                }
            }
        }

        /// <summary>Ranks every eligible destination and attempts one native join.</summary>
        internal static void Join(Clan clan, HashSet<Clan> noTarget)
        {
            int worldCount = Campaign.Current.Settlements.Count(s =>
                (s.IsTown || s.IsCastle) && s.Culture == clan.Culture);
            var candidates = new List<(Kingdom Kingdom, double Score)>();
            foreach (Kingdom kingdom in Kingdom.All.ToArray())
            {
                string reason = ExiledClanTargetModel.Rejection(clan, kingdom);
                if (reason != null)
                {
                    ExiledClanDiagnostics.Debug("TargetRejected", clan, kingdom, $"reason={reason}");
                    continue;
                }

                var score = ExiledClanTargetModel.Score(clan, kingdom, worldCount);
                if (double.IsNaN(score.Total) || double.IsInfinity(score.Total))
                    continue;
                candidates.Add((kingdom, score.Total));
                ExiledClanDiagnostics.Debug("TargetScore", clan, kingdom, $"score={score.Total} {score.Breakdown}");
            }

            foreach (var candidate in candidates.OrderByDescending(c => c.Score)
                .ThenBy(c => c.Kingdom.StringId, StringComparer.Ordinal))
            {
                if (!ExiledClanPolicy.CanAttemptRealignment(clan))
                    return;
                Kingdom target = candidate.Kingdom;
                if (ExiledClanTargetModel.Rejection(clan, target) != null)
                    continue;

                noTarget.Remove(clan);
                string attempt = $"attemptId={Guid.NewGuid():N} score={candidate.Score}";
                ExiledClanDiagnostics.Info("JoinBegin", clan, target, attempt);
                try
                {
                    ChangeKingdomAction.ApplyByJoinToKingdom(clan, target, default(CampaignTime), true);
                    if (!clan.IsEliminated && clan.Kingdom == target && target.Clans.Contains(clan))
                        ExiledClanDiagnostics.Info("Joined", clan, target, attempt);
                    else if (ExiledClanPolicy.IsExiledClan(clan) && !target.Clans.Contains(clan))
                        ExiledClanDiagnostics.Warn("JoinFailed", clan, target, attempt);
                    else
                        ExiledClanDiagnostics.Error("JoinInconsistent", clan, target, attempt);
                }
                catch (Exception exception)
                {
                    ExiledClanDiagnostics.Error("JoinFailed", clan, target,
                        $"{attempt} actualKingdom={clan.Kingdom?.Name} member={target.Clans.Contains(clan)} eliminated={clan.IsEliminated} exception={exception}");
                }
                return;
            }

            if (noTarget.Add(clan))
                ExiledClanDiagnostics.Warn("NoTarget", clan);
        }
    }
}
