// Election diagnostics observe native hero relations without owning or changing them.
// Snapshots live only for one invocation; no campaign references or save data are cached.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Localization;

namespace ModifiedPolitics.ClanRelations.Diagnostics
{
    internal sealed class ElectionRelationDiagnostics
    {
        private readonly Kingdom _kingdom;
        private readonly TextObject _decision;
        private readonly List<Pair> _pairs = new List<Pair>();

        private sealed class Pair
        {
            internal Clan First, Second;
            internal Hero FirstLeader, SecondLeader;
            internal int Before;
        }

        private ElectionRelationDiagnostics(KingdomDecision decision)
        {
            _kingdom = decision.Kingdom;
            _decision = decision.GetSupportTitle();
        }

        /// <summary>
        /// Snapshots in-kingdom leader pairs before any native decision effects, including
        /// expulsion. Errors in diagnostics never prevent the election from executing.
        /// </summary>
        internal static ElectionRelationDiagnostics Begin(KingdomDecision decision)
        {
            if (decision?.Kingdom == null || Clan.PlayerClan?.Kingdom != decision.Kingdom)
                return null;
            try
            {
                var state = new ElectionRelationDiagnostics(decision);
                var clans = decision.Kingdom.Clans.Where(c => c.Leader != null).ToList();
                for (int i = 0; i < clans.Count; i++)
                    for (int j = i + 1; j < clans.Count; j++)
                        state._pairs.Add(new Pair
                        {
                            First = clans[i], Second = clans[j],
                            FirstLeader = clans[i].Leader, SecondLeader = clans[j].Leader,
                            Before = CharacterRelationManager.GetHeroRelation(clans[i].Leader, clans[j].Leader)
                        });
                ModLogger.FileDebug(state.Context("{=MP_RelationBegin}[Clan Relations] {KINGDOM}: settling decision {DECISION}; observing {PAIRS} clan pairs.")
                    .SetTextVariable("PAIRS", state._pairs.Count).ToString());
                return state;
            }
            catch (Exception exception)
            {
                LogDiagnosticFailure(decision.Kingdom, exception);
                return null;
            }
        }

        /// <summary>
        /// Reports net changes across the complete native workflow, not individual vote
        /// applications. At most six named pairs appear in one summary per decision.
        /// Native failures are reported as partial results and are never swallowed.
        /// </summary>
        internal void Finish(Exception failure)
        {
            if (Clan.PlayerClan?.Kingdom != _kingdom)
                return;
            try
            {
                int changed = 0;
                var details = new List<string>();
                foreach (Pair pair in _pairs)
                {
                    int after = CharacterRelationManager.GetHeroRelation(pair.FirstLeader, pair.SecondLeader);
                    if (after == pair.Before)
                        continue;
                    changed++;
                    if (details.Count < 6)
                        details.Add(new TextObject("{=MP_RelationPair}{FIRST} ({FIRST_HERO}) / {SECOND} ({SECOND_HERO}): relation changed from {BEFORE} to {AFTER}")
                            .SetTextVariable("FIRST", pair.First.Name).SetTextVariable("FIRST_HERO", pair.FirstLeader.Name)
                            .SetTextVariable("SECOND", pair.Second.Name).SetTextVariable("SECOND_HERO", pair.SecondLeader.Name)
                            .SetTextVariable("BEFORE", pair.Before).SetTextVariable("AFTER", after).ToString());
                }
                string template = failure == null
                    ? "{=MP_RelationFinished}[Clan Relations] {KINGDOM}: decision {DECISION} settled; {CHANGED} clan pairs changed; {OMITTED} omitted. Net changes: {DETAILS}"
                    : "{=MP_RelationInterrupted}[Clan Relations] {KINGDOM}: decision {DECISION} interrupted; reason=NATIVE_SETTLEMENT_EXCEPTION; exception={ERROR}; partial result: {CHANGED} clan pairs changed; {OMITTED} omitted. Net changes: {DETAILS}";
                string message = Context(template).SetTextVariable("CHANGED", changed)
                    .SetTextVariable("OMITTED", changed - details.Count)
                    .SetTextVariable("DETAILS", details.Count == 0 ? new TextObject("{=MP_RelationNoChanges}None").ToString() : string.Join(new TextObject("{=MP_RelationSeparator}. ").ToString(), details))
                    .SetTextVariable("ERROR", failure?.GetType().Name ?? string.Empty).ToString();
                if (failure == null) ModLogger.FileInfo(message);
                else ModLogger.Error(message);
            }
            catch (Exception exception)
            {
                LogDiagnosticFailure(_kingdom, exception);
            }
        }

        private TextObject Context(string template) => new TextObject(template)
            .SetTextVariable("KINGDOM", _kingdom.Name).SetTextVariable("DECISION", _decision);

        /// <summary>Isolates logger failures as well as observation failures from gameplay.</summary>
        private static void LogDiagnosticFailure(Kingdom kingdom, Exception exception)
        {
            if (kingdom == null || Clan.PlayerClan?.Kingdom != kingdom)
                return;
            try
            {
                ModLogger.FileError(new TextObject("{=MP_RelationDiagnosticFailed}[Clan Relations] {KINGDOM}: election relation diagnostics failed; reason=DIAGNOSTIC_EXCEPTION; exception={ERROR}. Native execution is unchanged.")
                    .SetTextVariable("KINGDOM", kingdom.Name).SetTextVariable("ERROR", exception.GetType().Name).ToString());
            }
            catch { /* Diagnostics must not replace a native exception or abort an election. */ }
        }
    }
}
