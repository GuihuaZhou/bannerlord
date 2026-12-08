// Seven-day fief wage forecast. The FiefPartyManager ledger is authoritative;
// forecasting reads batches and calls the same wage model without advancing time.
using ModifiedArmy.Models;
using ModifiedArmy.Models.Fief;
using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace ModifiedArmy.PartyManagement.Finance.Models
{
    public static class FiefWageForecastModel
    {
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

            var exemptAfterSevenDays = new Dictionary<CharacterObject, int>();
            foreach (ServingDetachmentRef item in manager.GetServingDetachments(party))
            {
                FiefServiceBatch batch = item.Detachment;
                if (batch == null || batch.ServiceDays >= batch.FreeWageDays)
                    continue;
                int remaining = batch.FreeWageDays - batch.ServiceDays;
                if (remaining <= 7) continue;
                foreach (var troop in batch.Troops)
                {
                    if (troop.Key == null || troop.Value <= 0) continue;
                    exemptAfterSevenDays[troop.Key] =
                        exemptAfterSevenDays.TryGetValue(troop.Key, out int old)
                            ? old + troop.Value : troop.Value;
                }
            }
            float value = model.GetTotalWageWithExplicitExemptions(party,
                party.MemberRoster, exemptAfterSevenDays, false).ResultNumber;
            reason = "ExplicitSevenDayFiefExemptions";
            return Math.Max(0, (int)Math.Round(value,
                MidpointRounding.AwayFromZero));
        }
    }
}
