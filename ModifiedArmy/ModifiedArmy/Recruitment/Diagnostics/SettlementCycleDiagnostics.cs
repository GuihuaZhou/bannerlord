// Settlement reporting observes committed production/recruitment only. The
// campaign owns transient totals; native rosters and FiefPartyData remain the
// authorities. No counters are serialized or used by recruitment decisions.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using ModifiedArmy.Models.Fief;
using ModifiedArmy.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace ModifiedArmy.Recruitment.Diagnostics
{
    internal static class SettlementCycleDiagnostics
    {
        private sealed class Cycle
        {
            internal string Owner;
            internal int Day, PlannedProfessional, PlannedFief, ProducedFief;
            internal float Training;
            internal int FoodStartDay, FoodBefore, FoodIncome, FoodConsumed;
            internal bool HasFood;
        }

        private static readonly ConditionalWeakTable<Campaign, Dictionary<string, Cycle>> Cycles =
            new ConditionalWeakTable<Campaign, Dictionary<string, Cycle>>();

        /// <summary>Discards observations before a new or loaded campaign session starts.</summary>
        internal static void Reset()
        {
            if (Campaign.Current != null) Cycles.Remove(Campaign.Current);
        }

        private static Cycle Get(Settlement site)
        {
            if (Campaign.Current == null || site == null) return null;
            var entries = Cycles.GetOrCreateValue(Campaign.Current);
            if (!entries.TryGetValue(site.StringId, out Cycle cycle) ||
                cycle.Owner != site.OwnerClan?.StringId)
            {
                cycle = new Cycle { Owner = site.OwnerClan?.StringId };
                entries[site.StringId] = cycle;
            }
            return cycle;
        }

        /// <summary>Records actual feudal production, independently of candidate offers.</summary>
        internal static void Production(Settlement site, float training, int plannedProfessional,
            int plannedFief, int actualFief)
        {
            if (!RecruitmentLogFilter.ShouldLog(site?.OwnerClan)) return;
            Cycle c = Get(site);
            if (c == null) return;
            c.Day = (int)CampaignTime.Now.ToDays;
            c.Training = training;
            c.PlannedProfessional = plannedProfessional;
            c.PlannedFief = plannedFief;
            c.ProducedFief = actualFief;
        }

        /// <summary>Records only soldiers actually added, never model approval counts.</summary>
        internal static void Recruitment(Settlement site, int professional, int prisoners)
        {
            if (!RecruitmentLogFilter.ShouldLog(site?.OwnerClan)) return;
            Cycle c = Get(site);
            if (c == null) return;
            bool producedToday = c.Day == (int)CampaignTime.Now.ToDays;
            if (!ModLogger.IsEnabled(LogLevel.Debug) ||
                (professional + prisoners == 0 && (!producedToday || c.ProducedFief == 0))) return;
            var message = new TextObject("{=MA_LogProductionDaily}[Recruitment] {SITE}: training={TRAINING}, professional planned={PLANNED}, recruited={ACTUAL}; feudal planned={FIEF_PLANNED}, produced={FIEF_ACTUAL}; prisoners recruited={PRISONERS}, garrison={GARRISON}.");
            message.SetTextVariable("SITE", site.Name);
            message.SetTextVariable("TRAINING", producedToday ? c.Training.ToString("0.##") : "0");
            message.SetTextVariable("PLANNED", producedToday ? c.PlannedProfessional : 0);
            message.SetTextVariable("ACTUAL", professional);
            message.SetTextVariable("FIEF_PLANNED", producedToday ? c.PlannedFief : 0);
            message.SetTextVariable("FIEF_ACTUAL", producedToday ? c.ProducedFief : 0);
            message.SetTextVariable("PRISONERS", prisoners);
            message.SetTextVariable("GARRISON", site.Town?.GarrisonParty?.MemberRoster.TotalManCount ?? 0);
            ModLogger.Debug(message.ToString());
            c.ProducedFief = 0;
        }

        /// <summary>Records an observed granary delta; consumption and income are separate.</summary>
        internal static void Food(Settlement site, int before, int after, bool income)
        {
            if (!RecruitmentLogFilter.ShouldLog(site?.OwnerClan)) return;
            Cycle c = Get(site);
            if (c == null) return;
            if (!c.HasFood)
            {
                c.HasFood = true;
                c.FoodStartDay = (int)CampaignTime.Now.ToDays;
                c.FoodBefore = before;
            }
            if (income) c.FoodIncome += Math.Max(0, after - before);
            else c.FoodConsumed += Math.Max(0, before - after);
        }

        /// <summary>Flushes observed partial periods from the existing fief weekly tick.</summary>
        internal static void Weekly(Settlement site, FiefPartyData data)
        {
            if (!RecruitmentLogFilter.ShouldLog(site?.OwnerClan) || data?.IsRuntimeReady != true) return;
            Cycle c = Get(site);
            if (c == null) return;
            int today = (int)CampaignTime.Now.ToDays;
            var supply = new TextObject("{=MA_LogFeudalWeekly}[Feudal supply] {SITE}: quota={QUOTA}, occupied={OCCUPIED}, registered={TOTAL}, serving={SERVING}, ready={READY}.");
            supply.SetTextVariable("SITE", site.Name);
            supply.SetTextVariable("QUOTA", data.GetTotalFeudalBudgetHearth());
            supply.SetTextVariable("OCCUPIED", data.GetTotalOccupiedSupplyHearth());
            supply.SetTextVariable("TOTAL", data.GetTotalTroopCount());
            supply.SetTextVariable("SERVING", data.GetRecruitedFiefTroopCount());
            supply.SetTextVariable("READY", data.GetReadyFiefTroopCount());
            ModLogger.Info(supply.ToString());
            if (c.HasFood)
            {
                var food = new TextObject("{=MA_LogFoodWeekly}[Garrison logistics] {SITE}: observed interval {START} to {END}, local income={INCOME}, consumed={CONSUMED}, stock={BEFORE} to {AFTER}. Other movements are excluded from income and consumption.");
                food.SetTextVariable("SITE", site.Name);
                food.SetTextVariable("START", c.FoodStartDay);
                food.SetTextVariable("END", today);
                food.SetTextVariable("INCOME", c.FoodIncome);
                food.SetTextVariable("CONSUMED", c.FoodConsumed);
                food.SetTextVariable("BEFORE", c.FoodBefore);
                food.SetTextVariable("AFTER", site.Town?.GarrisonParty?.ItemRoster.TotalFood ?? 0);
                ModLogger.Info(food.ToString());
            }
            c.HasFood = false;
            c.FoodIncome = c.FoodConsumed = 0;
        }
    }
}
