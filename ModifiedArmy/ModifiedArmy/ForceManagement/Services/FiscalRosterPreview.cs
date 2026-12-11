// Fiscal roster previews. Live party context and FiefPartyManager remain authoritative;
// only detached rosters and explicit exemption maps are changed during calculation.
using ModifiedArmy.Models.Fief;
using ModifiedArmy.Models;
using ModifiedArmy.PartyManagement.Finance.Models;
using ModifiedArmy.ForceManagement.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
namespace ModifiedArmy.ForceManagement.Services
{
    internal sealed class FiscalWages
    {
        internal int Actual, Forecast;
    }
    internal sealed class FiscalPersonnelBatch
    {
        internal MobileParty Party;
        internal CharacterObject Troop;
        internal int Count, Saving0, Saving7;
        internal long QualityLoss;
        internal string BatchId;
        internal long Benefit(int d0, int d7) => FinancialPersonnelPolicy.EffectiveSaving(d0, d7, Saving0, Saving7);
    }
    internal static class FiscalRosterPreview
    {
        /// <summary>Previews a named serving batch without changing its clock or authoritative ownership.</summary>
        internal static FiscalPersonnelBatch Fief(MobileParty party, string batchId, CharacterObject troop,
            int maximum, int need0, int need7)
        {
            if (!TryRead(party, out var before)) return null;
            var item = Campaign.Current.GetCampaignBehavior<FiefPartyManager>().GetServingDetachments(party)
                .FirstOrDefault(x => x.Detachment?.BatchId == batchId);
            var batch = item.Detachment;
            if (batch == null || item.SourceFief?.OwnerClan != party.ActualClan ||
                !batch.Troops.TryGetValue(troop, out int available)) return null;
            var row = party.MemberRoster.GetTroopRoster().FirstOrDefault(x => x.Character == troop);
            // Batch records do not prove wounded identity. Skip ambiguous wounded mixtures.
            if (row.WoundedNumber > 0) return null;
            maximum = Math.Min(maximum, Math.Min(available, Math.Min(row.Number,
                FinancialPersonnelPolicy.Removable(FieldTroopQualityModel.EvaluateRoster(party.MemberRoster).RegularCount, false))));
            Func<int, Tuple<int,int>> preview = count => {
                var roster = Copy(party); roster.AddToCounts(troop, -count, false, 0, 0, true, -1);
                var e0 = FiefWageForecastModel.GetExemptions(party, 0);
                var e7 = FiefWageForecastModel.GetExemptions(party, 7);
                if (batch.FreeWageDays - batch.ServiceDays > 0 && e0.ContainsKey(troop)) e0[troop] = Math.Max(0, e0[troop]-count);
                if (batch.FreeWageDays - batch.ServiceDays > 7 && e7.ContainsKey(troop)) e7[troop] = Math.Max(0, e7[troop]-count);
                return Tuple.Create(before.Actual-FiefWageForecastModel.GetWage(party,roster,e0),
                    before.Forecast-FiefWageForecastModel.GetWage(party,roster,e7));
            };
            int selected = FinancialPersonnelPolicy.SelectCount(maximum,need0,need7,preview);
            if (selected <= 0) return null;
            var saving = preview(selected);
            return new FiscalPersonnelBatch { Party=party,Troop=troop,Count=selected,BatchId=batchId,
                Saving0=saving.Item1,Saving7=saving.Item2,QualityLoss=(long)selected*FieldTroopQualityModel.GetTierScore(troop) };
        }
        /// <summary>Refuses approximate model fallbacks and mismatches with native TotalWage.</summary>
        internal static bool TryRead(MobileParty party, out FiscalWages wages)
        {
            wages = null;
            if (party?.MemberRoster == null || !(Campaign.Current?.Models?.PartyWageModel is NewPartyWageModel) ||
                Campaign.Current.GetCampaignBehavior<FiefPartyManager>() == null) return false;
            var model = (NewPartyWageModel)Campaign.Current.Models.PartyWageModel;
            float raw = model.GetTotalWageWithExplicitExemptions(party, party.MemberRoster,
                FiefWageForecastModel.GetExemptions(party, 0)).ResultNumber;
            if (float.IsNaN(raw) || float.IsInfinity(raw) || raw < 0) return false;
            int actual = NewPartyWageModel.ToPayableWage(raw);
            if (actual != party.TotalWage) return false;
            wages = new FiscalWages { Actual = actual, Forecast = FiefWageForecastModel.GetWage(party,
                party.MemberRoster, FiefWageForecastModel.GetExemptions(party, 7)) };
            return true;
        }
        internal static TroopRoster Copy(MobileParty party)
        {
            var copy = TroopRoster.CreateDummyTroopRoster();
            copy.Add(party.MemberRoster);
            return copy;
        }
        /// <summary>Ordinary removals conservatively use only healthy members beyond all serving identities.</summary>
        internal static int OrdinaryAvailable(MobileParty party, TroopRosterElement row)
        {
            var manager = Campaign.Current?.GetCampaignBehavior<FiefPartyManager>();
            if (manager == null || row.Character == null || row.Character.IsHero) return 0;
            var serving = manager.GetServingTroopCounts(party);
            int protectedCount = serving.TryGetValue(row.Character, out int value) ? Math.Max(0, value) : 0;
            // Without per-identity wounded provenance, never touch the protected or wounded segment.
            return Math.Max(0, row.Number - row.WoundedNumber - protectedCount);
        }
        internal static IEnumerable<TroopRosterElement> OrderedOrdinary(MobileParty party) => party.MemberRoster.GetTroopRoster()
            .Where(x => x.Character != null && !x.Character.IsHero && OrdinaryAvailable(party, x) > 0)
            .OrderBy(x => (decimal)FieldTroopQualityModel.GetTierScore(x.Character) /
                Math.Max(1, Campaign.Current.Models.PartyWageModel.GetCharacterWage(x.Character)))
            .ThenBy(x => x.Character.StringId, StringComparer.Ordinal);

        /// <summary>Previews one ordinary troop type, optionally with a single receiving garrison.</summary>
        internal static FiscalPersonnelBatch Ordinary(MobileParty party, CharacterObject troop, int maximum,
            int need0, int need7, MobileParty destination = null)
        {
            if (!TryRead(party, out var before) || troop == null) return null;
            FiscalWages destinationBefore = null;
            if (destination != null && !TryRead(destination, out destinationBefore)) return null;
            var row = party.MemberRoster.GetTroopRoster().FirstOrDefault(x => x.Character == troop);
            maximum = Math.Min(maximum, Math.Min(OrdinaryAvailable(party, row), FinancialPersonnelPolicy.Removable(
                FieldTroopQualityModel.EvaluateRoster(party.MemberRoster).RegularCount, party.IsGarrison)));
            var exemptions0 = FiefWageForecastModel.GetExemptions(party, 0);
            var exemptions7 = FiefWageForecastModel.GetExemptions(party, 7);
            Func<int, Tuple<int, int>> preview = count => {
                var copy = Copy(party); copy.AddToCounts(troop, -count, false, 0, 0, true, -1);
                int s0 = before.Actual - FiefWageForecastModel.GetWage(party, copy, exemptions0);
                int s7 = before.Forecast - FiefWageForecastModel.GetWage(party, copy, exemptions7);
                if (destination != null)
                {
                    var target = Copy(destination); target.AddToCounts(troop, count, false, 0, 0, true, -1);
                    int t0 = FiefWageForecastModel.GetWage(destination, target, FiefWageForecastModel.GetExemptions(destination, 0));
                    int t7 = FiefWageForecastModel.GetWage(destination, target, FiefWageForecastModel.GetExemptions(destination, 7));
                    int cap = Math.Min(ClanMilitaryManagementModel.GarrisonHardWageLimit,
                        destination.CurrentSettlement?.GarrisonWagePaymentLimit ?? 0);
                    if (t0 > cap || t7 > cap) return Tuple.Create(-1, -1);
                    s0 -= t0 - destinationBefore.Actual; s7 -= t7 - destinationBefore.Forecast;
                }
                return Tuple.Create(s0, s7);
            };
            // Receiving capacity can invalidate the upper bound; shrink to a feasible maximum first.
            if (destination != null)
            {
                int lo = 0, hi = maximum;
                while (lo < hi) { int mid = lo + (hi-lo+1)/2; var p = preview(mid);
                    if (p.Item1 < 0 || p.Item2 < 0) hi = mid-1; else lo = mid; }
                maximum = lo;
            }
            int selected = FinancialPersonnelPolicy.SelectCount(maximum, need0, need7, preview);
            if (selected <= 0) return null;
            var saving = preview(selected);
            return new FiscalPersonnelBatch { Party = party, Troop = troop, Count = selected,
                Saving0 = saving.Item1, Saving7 = saving.Item2,
                QualityLoss = (long)selected * FieldTroopQualityModel.GetTierScore(troop) };
        }
    }
}

