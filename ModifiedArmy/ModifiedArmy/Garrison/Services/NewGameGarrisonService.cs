// Initial endowment belongs to the native garrison rosters. No recruitment
// transaction, population debit, save key or daily replenishment is involved.
using System.Linq;
using ModifiedArmy.Garrison.Models;
using ModifiedArmy.Recruitment.Preferences.Models;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using ModifiedArmy.Garrison.Supply;
using ModifiedArmy.Garrison.Supply.Services;

namespace ModifiedArmy.Garrison.Services
{
    internal static class NewGameGarrisonService
    {
        /// <summary>
        /// Keep native headcount. Round cumulative template shares so counts sum
        /// exactly to the target. Never retry the original after a roster write.
        /// </summary>
        internal static void Initialize(Town town)
        {
            if (town.GarrisonParty.MemberRoster.TotalManCount == 0)
                Fill(town);
            Provision(town);
        }

        /// <summary>Keep an empty roster when the barracks unlock no troops.</summary>
        private static void Fill(Town town)
        {
            var party = town.GarrisonParty;
            var snapshot = ProfessionalRecruitmentEligibilityModel.Evaluate(town.Settlement);
            var entries = snapshot?.EligibleEntries.Where(x => x.Weight > 0).ToList();
            if (entries == null || entries.Count == 0)
            {
                if (RecruitmentLogFilter.ShouldLog(town.Settlement.OwnerClan))
                    ModLogger.FileWarn($"[Garrison] {town.Name} ({town.Settlement.OwnerClan.Name}) empty roster reason=NoEligibleProfessionals barracks={snapshot?.BarracksLevel}");
                return;
            }

            int target = MathF.Round(70f * (1f + town.Prosperity / 1300f));
            long total = entries.Sum(x => (long)x.Weight);
            long cumulative = 0;
            int assigned = 0;
            foreach (var entry in entries)
            {
                cumulative += entry.Weight;
                int next = (int)((target * cumulative + total / 2) / total);
                if (next > assigned)
                    party.AddElementToMemberRoster(entry.Troop, next - assigned, false);
                assigned = next;
            }
        }

        /// <summary>Top up food, then provision one standard escort without
        /// transferring cargo or charging a payer during world creation.</summary>
        private static void Provision(Town town)
        {
            var party = town.GarrisonParty;
            var items = party.ItemRoster;
            int grain = GarrisonLogisticsModel.Calculate(town).FoodDeficit;
            if (grain > 0) items.AddToCounts(DefaultItems.Grain, grain);

            int target = SupplyCargoService.PackAnimalTarget(
                SupplyPartyBehavior.EscortSize, SupplyPartyBehavior.PackAnimalsPerEscort);
            int missing = target - items.NumberOfPackAnimals;
            if (missing <= 0) return;
            var animal = new SupplyCargoService().FindCheapestPackAnimal();
            if (animal != null) items.AddToCounts(animal, missing);
            else if (RecruitmentLogFilter.ShouldLog(town.Settlement.OwnerClan))
                ModLogger.FileWarn($"[Garrison] {town.Name} ({town.Settlement.OwnerClan.Name}) reserve missing reason=NoPackAnimal shortage={missing}");
        }
    }
}
