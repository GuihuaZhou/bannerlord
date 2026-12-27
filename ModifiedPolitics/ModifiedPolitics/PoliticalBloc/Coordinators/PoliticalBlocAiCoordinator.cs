// Capture native values for one realm only. Never write to diplomacy, elections or clan resources.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.ClanDevelopment.Behaviors;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Services;
using ModifiedPolitics.SettlementAllocation.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ModifiedPolitics.PoliticalBloc.Coordinators
{
    internal static class PoliticalBlocAiCoordinator
    {
        /// <summary>Normalize active dimensions for percentages without changing projected election semantics.</summary>
        internal static RealmObservation Capture(Kingdom kingdom, PoliticalBlocService store)
        {
            var clans = kingdom.Clans.Where(c => PoliticalBlocEligibilityModel.Valid(c, kingdom))
                .OrderBy(c => c.StringId, StringComparer.Ordinal).ToDictionary(c => c.StringId);
            var power = ClanPoliticalPowerSnapshot.CaptureCurrent(clans.Values,
                new SettlementClaimValueModel().CalculateSettlementEconomicValue);
            double total = clans.Values.Sum(c => power.Share(c));
            var realm = new RealmObservation
            {
                Kingdom = kingdom.StringId,
                Ruler = kingdom.RulingClan?.StringId,
                Enemy = store.Rules.EnemyOverride ?? Campaign.Current.Models.DiplomacyModel.MinNeutralRelationLimit,
                StillMember = id => clans.TryGetValue(id, out var clan) &&
                    PoliticalBlocEligibilityModel.Valid(clan, kingdom) && clan.Leader?.IsAlive == true
            };
            var lineage = ClanDevelopmentBehavior.Current?.Lineages;
            if (lineage != null) realm.SameLineage = lineage.IsSameLineage;
            var relations = new Dictionary<(string, string), int>();
            realm.Relation = (a, b) =>
            {
                if (!realm.Available(a) || !realm.Available(b)) return null;
                if (!relations.TryGetValue((a, b), out int value))
                    relations.Add((a, b), value = FactionManager.GetRelationBetweenClans(clans[a], clans[b]));
                return value;
            };
            foreach (var c in clans.Values)
            {
                var row = power.GetInputs(c);
                var hero = c.Leader;
                var clan = new ClanObservation
                {
                    Id = c.StringId, Culture = c.Culture?.StringId, Player = c == Clan.PlayerClan,
                    Tier = c.Tier, Adults = row.Adults, Gold = row.Wealth, Influence = row.Influence,
                    Economy = row.Economy, Holdings = row.Holdings, Power = total > 0 ? 100 * power.Share(c) / total : 0,
                    Available = hero?.IsAlive == true && hero.CharacterObject != null
                };
                if (clan.Available)
                {
                    clan.Authoritarian = hero.GetTraitLevel(DefaultTraits.Authoritarian);
                    clan.Oligarchic = hero.GetTraitLevel(DefaultTraits.Oligarchic);
                    clan.Egalitarian = hero.GetTraitLevel(DefaultTraits.Egalitarian);
                    clan.Honor = hero.GetTraitLevel(DefaultTraits.Honor);
                    clan.Valor = hero.GetTraitLevel(DefaultTraits.Valor);
                    clan.Generosity = hero.GetTraitLevel(DefaultTraits.Generosity);
                    clan.Mercy = hero.GetTraitLevel(DefaultTraits.Mercy);
                    clan.Calculating = hero.GetTraitLevel(DefaultTraits.Calculating);
                    clan.Age = hero.Age;
                    clan.Charm = hero.GetSkillValue(DefaultSkills.Charm);
                    clan.Tactics = hero.GetSkillValue(DefaultSkills.Tactics);
                    clan.Steward = hero.GetSkillValue(DefaultSkills.Steward);
                    clan.Leadership = hero.GetSkillValue(DefaultSkills.Leadership);
                }
                realm.Clans.Add(clan.Id, clan);
            }
            return realm;
        }

        /// <summary>Randomness affects traversal only. Tests supply explicit permutations.</summary>
        internal static void Shuffle(string[] order)
        {
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = MBRandom.RandomInt(i + 1);
                string first = order[i];
                order[i] = order[j];
                order[j] = first;
            }
        }
    }
}
