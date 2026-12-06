// Personnel diagnostics accumulate observed native losses; native rosters remain authoritative.
using ModifiedArmy.Tool;
using ModifiedArmy.PartyManagement.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedArmy.PartyManagement.Behaviors
{
    /// <summary>
    /// Reports actual desertion and party disbanding for military parties in
    /// the player's kingdom. Native behaviors remain responsible for removing
    /// or transferring troops; this behavior is notification-only.
    /// </summary>
    public sealed class PartyPersonnelLossLogBehavior : CampaignBehaviorBase
    {
        private sealed class DailyLoss
        {
            internal MobileParty Party;
            internal int Day;
            internal Dictionary<string, int> Reasons = new Dictionary<string, int>();
        }
        private readonly Dictionary<string, DailyLoss> _losses = new Dictionary<string, DailyLoss>();

        public override void RegisterEvents()
        {
            CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(this, OnPartyDestroyed);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, FlushLosses);
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, starter => _losses.Clear());
            CampaignEvents.OnTroopsDesertedEvent
                .AddNonSerializedListener(this, OnTroopsDeserted);
            CampaignEvents.OnPartyDisbandStartedEvent
                .AddNonSerializedListener(this, OnPartyDisbandStarted);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        /// <summary>
        /// Accumulates actual native desertion after troops have been removed.
        /// The pre-desertion headcount is reconstructed from the event roster
        /// so over-capacity can still be identified accurately.
        /// </summary>
        private void OnTroopsDeserted(
            MobileParty party,
            TroopRoster desertedTroops)
        {
            if (!ShouldNotify(party)
                || desertedTroops == null
                || desertedTroops.TotalManCount <= 0)
            {
                return;
            }

            string key = party.StringId;
            if (_losses.TryGetValue(key, out DailyLoss previous) && previous.Day < (int)CampaignTime.Now.ToDays) FlushLosses();
            if (!_losses.TryGetValue(key, out DailyLoss loss))
                _losses[key] = loss = new DailyLoss { Party = party, Day = (int)CampaignTime.Now.ToDays };
            string reason = GetDesertionReason(party, desertedTroops.TotalManCount).ToString();
            loss.Reasons[reason] = loss.Reasons.TryGetValue(reason, out int old) ? old + desertedTroops.TotalManCount : desertedTroops.TotalManCount;
        }

        /// <summary>Flushes observed losses once per day; a loaded session has no earlier history.</summary>
        private void FlushLosses()
        {
            int today = (int)CampaignTime.Now.ToDays;
            foreach (DailyLoss loss in _losses.Values.Where(item => item.Day < today).ToList())
            {
                _losses.Remove(loss.Party.StringId);
                if (!ShouldNotify(loss.Party)) continue;
                var message = new TextObject("{=MA_LogLossDaily}[Party losses] {PARTY}: recorded day={DAY}, losses by reason={DETAILS}, current strength={CURRENT}. Only observed events are included.");
                message.SetTextVariable("PARTY", PartyLogFormatter.GetDisplayName(loss.Party));
                message.SetTextVariable("DAY", loss.Day);
                message.SetTextVariable("DETAILS", string.Join(", ", loss.Reasons.Select(pair => pair.Key + "=" + pair.Value)));
                message.SetTextVariable("CURRENT", loss.Party.MemberRoster.TotalManCount);
                ModLogger.Info(message.ToString());
            }
            // The current day remains pending until its next daily boundary.
        }

        /// <summary>
        /// Reports the beginning rather than the end of disbanding, while the
        /// party still has a stable owner, display name and troop count.
        /// </summary>
        private static void OnPartyDisbandStarted(MobileParty party)
        {
            if (!ShouldNotify(party))
                PartyCreationDiagnostics.Lifecycle(party, false, null);
            if (!ShouldNotify(party))
            {
                return;
            }

            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_party_disband_started");
            message.SetTextVariable(
                "PARTY_NAME",
                PartyLogFormatter.GetDisplayName(party));
            message.SetTextVariable(
                "MEMBERS",
                party.MemberRoster.TotalManCount);
            ModLogger.Notice(message.ToString());
        }

        /// <summary>
        /// Restricts important notifications to lord parties and garrisons in
        /// the player's current kingdom. Caravans, villagers and temporary
        /// logistics parties are intentionally excluded.
        /// </summary>
        private static void OnPartyDestroyed(MobileParty party, PartyBase destroyer) =>
            PartyCreationDiagnostics.Lifecycle(party, true, destroyer);

        private static bool ShouldNotify(MobileParty party)
        {
            Kingdom playerKingdom = Clan.PlayerClan?.Kingdom;

            if (party == null
                || playerKingdom == null
                || (!party.IsLordParty && !party.IsGarrison))
            {
                return false;
            }

            Clan ownerClan = party.IsGarrison
                ? party.CurrentSettlement?.OwnerClan ?? party.ActualClan
                : party.ActualClan ?? party.LeaderHero?.Clan;
            return ownerClan?.Kingdom == playerKingdom;
        }

        /// <summary>
        /// Resolves the most actionable native desertion condition. Multiple
        /// conditions can coexist, so severe supply and finance causes take
        /// precedence over party size and morale.
        /// </summary>
        private static TextObject GetDesertionReason(
            MobileParty party,
            int desertedCount)
        {
            if (party.Party.IsStarving)
            {
                return GameTexts.FindText(
                    "str_modifiedarmy_desertion_reason_starvation");
            }

            if (party.HasUnpaidWages > 0f)
            {
                return GameTexts.FindText(
                    "str_modifiedarmy_desertion_reason_unpaid_wages");
            }

            if (party.HasLimitedWage()
                && party.TotalWage > party.PaymentLimit)
            {
                return GameTexts.FindText(
                    "str_modifiedarmy_desertion_reason_wage_limit");
            }

            int membersBeforeDesertion =
                party.Party.NumberOfAllMembers + desertedCount;

            if (membersBeforeDesertion > party.Party.PartySizeLimit)
            {
                return GameTexts.FindText(
                    "str_modifiedarmy_desertion_reason_party_size");
            }

            int moraleThreshold = Campaign.Current.Models
                .PartyDesertionModel
                .GetMoraleThresholdForTroopDesertion();

            if (party.Morale <= moraleThreshold)
            {
                return GameTexts.FindText(
                    "str_modifiedarmy_desertion_reason_morale");
            }

            return GameTexts.FindText(
                "str_modifiedarmy_desertion_reason_unknown");
        }
    }
}
