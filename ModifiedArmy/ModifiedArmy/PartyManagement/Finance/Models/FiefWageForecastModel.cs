// Seven-day fief wage forecast. The FiefPartyManager ledger is authoritative;
// forecasting reads batches and calls the same wage model without advancing time.
using ModifiedArmy.Models;
using ModifiedArmy.Models.Fief;
using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem.Roster;

namespace ModifiedArmy.PartyManagement.Finance.Models
{
    public static class FiefWageForecastModel
    {
        /// <summary>Evaluates a detached roster and explicit exemptions using the live party's native context.</summary>
        public static int GetWage(MobileParty party, TroopRoster roster,
            IReadOnlyDictionary<CharacterObject, int> exemptions)
        {
            if (party == null || roster == null) return 0;
            var active = Campaign.Current.Models.PartyWageModel;
            float value = active is NewPartyWageModel model
                ? model.GetTotalWageWithExplicitExemptions(party, roster, exemptions).ResultNumber
                : active.GetTotalWage(party, roster).ResultNumber;
            return NewPartyWageModel.ToPayableWage(value);
        }

        /// <summary>Captures only batches still exempt after the requested horizon; never advances service.</summary>
        public static Dictionary<CharacterObject, int> GetExemptions(MobileParty party, int days)
        {
            var result = new Dictionary<CharacterObject, int>();
            var manager = Campaign.Current?.GetCampaignBehavior<FiefPartyManager>();
            if (manager == null || party == null) return result;
            foreach (ServingDetachmentRef item in manager.GetServingDetachments(party))
            {
                var batch = item.Detachment;
                if (batch == null || batch.FreeWageDays - batch.ServiceDays <= days) continue;
                foreach (var troop in batch.Troops)
                    if (troop.Key != null && troop.Value > 0)
                        result[troop.Key] = result.TryGetValue(troop.Key, out int old)
                            ? old + troop.Value : troop.Value;
            }
            return result;
        }
        public static int GetForecastWage7(MobileParty party,
            out string reason)
        {
            reason = "ActualWageFallback";
            if (party == null) return 0;
            if (!(Campaign.Current?.Models?.PartyWageModel is NewPartyWageModel model))
                return Math.Max(0, party.TotalWage);
            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            if (manager == null) return Math.Max(0, party.TotalWage);

            reason = "ExplicitSevenDayFiefExemptions";
            return GetWage(party, party.MemberRoster, GetExemptions(party, 7));
        }
    }
}
