// Read native treaties, active wars and neighboring holdings once per weekly realm observation.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Config;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.PoliticalBloc.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.PoliticalBloc.Coordinators
{
    internal static class BlocDiplomacyCapture
    {
        /// <summary>Neighboring holdings affect exposure only. Distant kingdoms still get an attitude.</summary>
        internal static void Capture(Kingdom home, RealmObservation realm, BlocConfiguration rules,
            Func<Settlement, float> value, BlocWeekDiagnostics diagnostics)
        {
            var realms = Kingdom.All.Where(k => !k.IsEliminated).ToArray();
            var strength = realms.ToDictionary(k => k, k => Math.Max(0d, k.CurrentTotalStrength));
            var trade = Campaign.Current.GetCampaignBehavior<ITradeAgreementsCampaignBehavior>();
            var borders = new Dictionary<(string, Kingdom), double>();
            foreach (var town in home.Fiefs)
            {
                string id = town.Settlement.OwnerClan?.StringId;
                if (id == null || !realm.Clans.ContainsKey(id)) continue;
                double amount = value(town.Settlement);
                foreach (var target in town.GetNeighborFortifications(MobileParty.NavigationType.All)
                    .Select(site => site.OwnerClan?.Kingdom).Where(k => k != null && k != home).Distinct())
                {
                    borders.TryGetValue((id, target), out double previous);
                    borders[(id, target)] = previous + amount;
                }
            }

            double Total(Kingdom k) => k.Fiefs.Sum(t => (double)value(t.Settlement));
            double domestic = Total(home);
            double Opponents(Kingdom k, Kingdom excluded) => k.FactionsAtWarWith.OfType<Kingdom>()
                .Where(f => f != excluded && strength.ContainsKey(f)).Distinct().Sum(f => strength[f]);
            foreach (var target in realms.Where(k => k != home))
            {
                var facts = new DiplomaticContext
                {
                    DomesticValue = domestic, ForeignValue = Total(target),
                    DomesticStrength = strength[home] + rules.Scores.OtherWars * Opponents(target, home),
                    ForeignStrength = strength[target] + rules.Scores.OtherWars * Opponents(home, target),
                    Allied = home.IsAllyWith(target),
                    Trading = trade != null && trade.HasTradeAgreement(home, target, out _),
                    Tribute = home.GetStanceWith(target).GetDailyTributeToPay(home)
                };
                foreach (var c in realm.Clans.Values)
                {
                    borders.TryGetValue((c.Id, target), out double atRisk);
                    double exposed = Math.Min(1, PoliticalInputs.Ratio(atRisk, c.Economy));
                    var result = ClanDiplomaticAttitudeModel.Assess(c, facts, exposed, rules);
                    c.Attitudes[target.StringId] = ClanDiplomaticAttitudeModel.Classify(result.Score, rules.Scores);
                    if (c.Available)
                        diagnostics?.RecordDiplomacy(c.Id, target.StringId, facts, exposed, result);
                }
            }
        }
    }
}
