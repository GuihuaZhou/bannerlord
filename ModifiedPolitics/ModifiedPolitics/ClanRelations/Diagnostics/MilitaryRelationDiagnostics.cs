// Military relation diagnostics observe native-owned relations without changing them.
// Effective hero pairs and snapshots belong to one Harmony invocation only; nothing
// is persisted or cached across campaigns, and native exceptions remain authoritative.
using System;
using System.Collections.Generic;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedPolitics.ClanRelations.Diagnostics
{
    internal sealed class MilitaryRelationDiagnostics
    {
        private readonly Kingdom _kingdom;
        private readonly Settlement _settlement;
        private readonly string _eventText;
        private readonly List<Pair> _pairs = new List<Pair>();

        private sealed class Pair
        {
            internal Hero First, Second;
            internal int Before;
        }

        private MilitaryRelationDiagnostics(Kingdom kingdom, Settlement settlement, string eventText)
        {
            _kingdom = kingdom;
            _settlement = settlement;
            _eventText = eventText;
        }

        /// <summary>Observes only the native siege initiator/owner pair.</summary>
        internal static MilitaryRelationDiagnostics Siege(Settlement settlement, MobileParty besieger) =>
            Begin(settlement, "{=MP_MilitaryRelationSiege}Siege initiation",
                state => state.Add(settlement?.OwnerClan?.Leader, besieger?.LeaderHero));

        /// <summary>Matches native raid eligibility; village notables are never observed.</summary>
        internal static MilitaryRelationDiagnostics Raid(BattleSideEnum winner, RaidEventComponent raid) =>
            Begin(raid?.MapEvent?.MapEventSettlement, "{=MP_MilitaryRelationRaid}Village raid", state =>
            {
                var mapEvent = raid?.MapEvent;
                var attacker = mapEvent?.AttackerSide?.LeaderParty;
                var defender = mapEvent?.DefenderSide?.LeaderParty;
                if (winner == BattleSideEnum.Attacker && attacker?.LeaderHero != null
                    && defender?.IsSettlement == true && defender.Settlement.IsVillage
                    && attacker.MapFaction != mapEvent.MapEventSettlement.MapFaction)
                    state.Add(attacker.LeaderHero, defender.Settlement.OwnerClan?.Leader);
            });

        /// <summary>Snapshots before capture callbacks, preserving the pre-transfer old lord.</summary>
        internal static MilitaryRelationDiagnostics Capture(Settlement settlement, Hero oldOwner, Hero capturer,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail) =>
            Begin(settlement, "{=MP_MilitaryRelationCapture}Settlement capture", state =>
            {
                if (settlement?.IsFortification != true || detail != ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege
                    || capturer == null || settlement.OwnerClan == null || oldOwner == null || oldOwner.IsDead)
                    return;
                state.Add(oldOwner, capturer);
                var ruler = capturer.MapFaction?.Leader;
                if (ruler != capturer && settlement.OwnerClan.Leader != ruler)
                    state.Add(oldOwner, ruler);
            });

        /// <summary>Observes the old owner and contribution-list lords, never rewards or notables.</summary>
        internal static MilitaryRelationDiagnostics Aftermath(MobileParty attacker, Settlement settlement,
            SiegeAftermathAction.SiegeAftermath aftermath, Clan previousOwner, Dictionary<MobileParty, float> contributions)
        {
            string eventText = aftermath == SiegeAftermathAction.SiegeAftermath.ShowMercy
                ? "{=MP_MilitaryRelationMercy}Siege aftermath: show mercy"
                : aftermath == SiegeAftermathAction.SiegeAftermath.Pillage
                    ? "{=MP_MilitaryRelationPillage}Siege aftermath: pillage"
                    : "{=MP_MilitaryRelationDevastate}Siege aftermath: devastate";
            return Begin(settlement, eventText, state =>
            {
                if (aftermath != SiegeAftermathAction.SiegeAftermath.ShowMercy)
                    state.Add(attacker?.LeaderHero, previousOwner?.Leader);
                if (attacker?.LeaderHero == null || contributions == null
                    || aftermath == SiegeAftermathAction.SiegeAftermath.Pillage
                    || attacker.MapFaction?.Culture == settlement?.Culture)
                    return;
                foreach (var party in contributions.Keys)
                    if (party != attacker) state.Add(attacker.LeaderHero, party?.LeaderHero);
            });
        }

        /// <summary>Filters before relation reads and contains all observation failures.</summary>
        private static MilitaryRelationDiagnostics Begin(Settlement settlement, string eventText,
            Action<MilitaryRelationDiagnostics> collect)
        {
            MilitaryRelationDiagnostics state = null;
            try
            {
                var kingdom = Clan.PlayerClan?.Kingdom;
                if (kingdom == null || settlement == null) return null;
                state = new MilitaryRelationDiagnostics(kingdom, settlement, eventText);
                collect(state);
                return state._pairs.Count == 0 ? null : state;
            }
            catch (Exception exception)
            {
                state?.ReportObservationFailure(exception);
                return null;
            }
        }

        /// <summary>
        /// Uses the native diplomacy model's effective heroes and deduplicates unordered
        /// pairs. Only a pair involving the player's current kingdom may be observed.
        /// </summary>
        private void Add(Hero first, Hero second)
        {
            if (first == null || second == null || first == second
                || (first.Clan?.Kingdom != _kingdom && second.Clan?.Kingdom != _kingdom)) return;
            Campaign.Current.Models.DiplomacyModel.GetHeroesForEffectiveRelation(first, second, out first, out second);
            if (first == null || second == null || first == second) return;
            foreach (var pair in _pairs)
                if ((pair.First == first && pair.Second == second) || (pair.First == second && pair.Second == first)) return;
            _pairs.Add(new Pair { First = first, Second = second,
                Before = CharacterRelationManager.GetHeroRelation(first, second) });
        }

        /// <summary>
        /// Emits one bounded net-result summary, with up to six named pairs. Zero-change
        /// results are Debug only. Failures report partial results without swallowing,
        /// compensating, repeating or changing any native mutation or exception.
        /// </summary>
        internal void Finish(Exception failure)
        {
            try
            {
                if (Clan.PlayerClan?.Kingdom != _kingdom) return;
                int changed = 0;
                var details = new List<string>();
                foreach (var pair in _pairs)
                {
                    int after = CharacterRelationManager.GetHeroRelation(pair.First, pair.Second);
                    if (after == pair.Before) continue;
                    changed++;
                    if (details.Count >= 6) continue;
                    details.Add(new TextObject("{=MP_MilitaryRelationPair}{FIRST_CLAN} ({FIRST}) / {SECOND_CLAN} ({SECOND}): relation changed from {BEFORE} to {AFTER}")
                        .SetTextVariable("FIRST_CLAN", ClanName(pair.First)).SetTextVariable("FIRST", pair.First.Name)
                        .SetTextVariable("SECOND_CLAN", ClanName(pair.Second)).SetTextVariable("SECOND", pair.Second.Name)
                        .SetTextVariable("BEFORE", pair.Before).SetTextVariable("AFTER", after).ToString());
                }
                var text = Context(failure == null
                    ? "{=MP_MilitaryRelationSettled}[Clan Relations] {KINGDOM}: {EVENT} at {SETTLEMENT}; {CHANGED} relation pairs changed, {OMITTED} omitted. Net changes: {DETAILS}"
                    : "{=MP_MilitaryRelationInterrupted}[Clan Relations] {KINGDOM}: {EVENT} at {SETTLEMENT} interrupted; reason=NATIVE_SETTLEMENT_EXCEPTION; exception={ERROR}; partial result: {CHANGED} relation pairs changed, {OMITTED} omitted. Net changes: {DETAILS}")
                    .SetTextVariable("CHANGED", changed).SetTextVariable("OMITTED", changed - details.Count)
                    .SetTextVariable("ERROR", failure?.GetType().Name ?? string.Empty)
                    .SetTextVariable("DETAILS", details.Count == 0 ? new TextObject("{=MP_RelationNoChanges}None").ToString() : string.Join(new TextObject("{=MP_RelationSeparator}. ").ToString(), details)).ToString();
                if (failure != null) ModLogger.Error(text);
                else if (changed != 0) ModLogger.FileInfo(text);
                else ModLogger.FileDebug(text);
            }
            catch (Exception exception) { ReportObservationFailure(exception); }
        }

        private static TextObject ClanName(Hero hero) => hero.Clan?.Name ?? new TextObject("{=MP_MilitaryRelationNoClan}No clan");
        private TextObject Context(string text) => new TextObject(text).SetTextVariable("KINGDOM", _kingdom.Name)
            .SetTextVariable("EVENT", new TextObject(_eventText)).SetTextVariable("SETTLEMENT", _settlement.Name);

        /// <summary>Suppresses unidentified/out-of-scope failures and isolates logger failures.</summary>
        private void ReportObservationFailure(Exception exception)
        {
            try
            {
                if (_pairs.Count == 0 || Clan.PlayerClan?.Kingdom != _kingdom) return;
                ModLogger.FileError(Context("{=MP_MilitaryRelationDiagnosticFailed}[Clan Relations] {KINGDOM}: diagnostics for {EVENT} at {SETTLEMENT} failed; reason=DIAGNOSTIC_EXCEPTION; exception={ERROR}. Native execution is unchanged.")
                    .SetTextVariable("ERROR", exception.GetType().Name).ToString());
            }
            catch { /* Logging must never replace native failures. */ }
        }
    }
}
