// Settlement interests use the election snapshot. Only the caller commits votes or changes resources.
using System;
using System.Collections.Generic;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal readonly struct SettlementFiefSaturation
    {
        internal SettlementFiefSaturation(double count, double value)
        {
            Count = count;
            Value = value;
        }

        internal double Count { get; }
        internal double Value { get; }
        internal double Adjustment => Count + Value;
    }

    internal readonly struct SettlementSupport
    {
        internal readonly double Political, Benefit, Limit, Cost, Utility;
        internal readonly int Weight, Price;
        internal readonly SupportFailure Failure;

        internal SettlementSupport(double political, double benefit, double bonus, double limit,
            double influence, int weight, int price, SupportFailure failure)
        {
            Political = political;
            Benefit = benefit;
            Limit = limit;
            Weight = weight;
            Price = price;
            Failure = failure;
            Cost = weight > 0 ? SettlementInterestModel.InfluenceCost(price, influence) : 0;
            Utility = benefit + bonus - Cost;
        }
    }

    internal static class SettlementInterestModel
    {
        /// <summary>Zero declines the claim. A positive score values self-support and royal acquisition alike.</summary>
        internal static double CalculateClaimWillingness(Clan clan, SettlementClaimantDecision decision,
            ClanPoliticalPowerSnapshot power)
        {
            using var preparation = CouncilActionDiagnostics.Measure(CouncilWork.Preparation);
            float value = CalculateSettlementValueForClan(decision.Settlement, clan, (float)power.TargetEconomy);
            return Score(value, power.GetInputs(clan), power.CurrentFiefsPerAdult,
                clan.Leader.GetTraitLevel(DefaultTraits.Calculating), clan == decision.Kingdom.RulingClan);
        }

        /// <summary>Applies culture and proximity to the cached economic value. Holdings totals belong to the power snapshot.</summary>
        private static float CalculateSettlementValueForClan(Settlement settlement, Clan clan, float economicValue)
        {
            var campaign = Campaign.Current;
            var seen = new HashSet<Settlement>();
            int reachable = 0;
            float nearest = float.PositiveInfinity;
            float second = float.PositiveInfinity;
            foreach (var owned in clan.Settlements)
            {
                if (owned == null || owned == settlement || owned.OwnerClan != clan || !owned.IsFortification || !seen.Add(owned))
                    continue;

                float distance = campaign.Models.MapDistanceModel.GetDistance(owned, settlement, false, false, MobileParty.NavigationType.All);
                if (float.IsNaN(distance) || float.IsInfinity(distance) || distance < 0f || distance >= Campaign.MapDiagonal)
                    continue;

                reachable++;
                if (distance < nearest)
                {
                    second = nearest;
                    nearest = distance;
                }
                else if (distance < second)
                    second = distance;
            }

            float speed = campaign.EstimatedAverageLordPartySpeed;
            float? days = null;
            if (reachable > 0 && speed > 0f && !float.IsInfinity(speed))
            {
                double distance = reachable == 1 ? nearest : ((double)nearest + second) / 2;
                double travel = distance / ((double)speed * CampaignTime.HoursInDay);
                if (travel <= float.MaxValue)
                    days = (float)travel;
            }

            float proximity = days.HasValue ? 1f + 0.3f * Math.Max(0f, 1f - days.Value) : 1f;
            float culture = settlement.Culture != null && settlement.Culture == clan.Culture ? 1.2f : 1f;
            return SettlementClaimValueModel.NonNegativeFinite(economicValue * culture * proximity);
        }

        /// <summary>Scores one snapshot without reading or mutating live campaign state.</summary>
        private static double Score(double value, ClanPoliticalPower clan,
            double kingdomFiefsPerAdult, int calculating, bool ruler)
        {
            if (!Valid(value) || !Valid(kingdomFiefsPerAdult) || !Valid(clan.Economy) ||
                !Valid(clan.Influence) || clan.Holdings < 0 || clan.Adults < 0)
                throw new ArgumentException("Invalid settlement willingness inputs.");

            if (value == 0) return 0;
            double scale = ruler ? 1.0 : 0.75;
            if (clan.Holdings == 0) return value * scale;

            int adults = Math.Max(2, clan.Adults);
            double wealth = clan.Economy / adults;
            double density = 2d * clan.Holdings / adults;
            double relative = density / Math.Max(1, 2 * kingdomFiefsPerAdult);

            // Preserve the early-game curves. Rich estates and excessive land counts
            // must still deter new claims after the original curves have flattened.
            double byValue = Math.Max(25 + 300 * wealth / (wealth + 600),
                Math.Min(wealth, Math.Max(0, 2 * wealth - 300)));
            double byCount = Math.Max(25 + 300 * density / (density + 6), 125 * relative * relative);
            double threshold = Math.Max(byValue, byCount)
                * (1 + 0.2 * (clan.Influence / (clan.Influence + 500)))
                * (1 + 0.1 * Math.Max(-2, Math.Min(2, calculating)));
            if (value <= threshold) return 0;

            double ratio = threshold / value;
            return value * (1 - ratio * ratio) * scale;
        }

        private static bool Valid(double value) => value >= 0 && !double.IsInfinity(value);

        /// <summary>Projects the same grant for clan and kingdom. A valueless kingdom gives no value signal.
        /// With no adults the clan cannot use additional value, even when the native age roster is incomplete.</summary>
        internal static SettlementFiefSaturation EvaluateSaturation(ClanPoliticalPowerSnapshot power, Clan candidate)
        {
            var row = power.GetInputs(candidate);
            double ratio = ClanPoliticalPowerSnapshot.RelativeCapacity(
                power.ProjectedAdultsPerFief(candidate), power.KingdomProjectedAdultsPerFief());
            double average = power.ProjectedEconomyPerAdult;
            return CalculateSaturation(ratio, average, row.Adults, row.Economy + power.TargetEconomy);
        }

        /// <summary>Use the same count and value signals for current holdings and projected awards.</summary>
        internal static SettlementFiefSaturation CalculateSaturation(double ratio, double average, int adults, double economy)
        {
            double value = average <= 0 ? 0 : adults <= 0 ? -1 : Clamp(1 - economy / adults / average);
            return new SettlementFiefSaturation(12 * Clamp(ratio - 1), 8 * value);
        }

        private static double Clamp(double value) => Math.Max(-1, Math.Min(1, value));

        /// <summary>Keep the original units for saved willingness, royal valuation and the money ceiling.</summary>
        internal static double ClaimCap(double willingness) => ModifiedPolitics.ClanCooperation.Models.ClanGiftModel.ClaimCap(willingness);

        /// <summary>Compare self and cooperation using the committed price, without spending influence.</summary>
        internal static double InfluenceCost(int price, double stock) =>
            price <= 0 ? 0 : stock > 0 ? 20d * price / stock : double.PositiveInfinity;

        /// <summary>Public support changes the value of retaining a claim, never the price of its existing ballot.</summary>
        internal static (double Score, double Limit, double Standing) EvaluateSelf(double willingness, double influence,
            int votes = 0, int? highest = null)
        {
            if (willingness <= 0) return default;
            // Preserve the existing scoring scale independently of future changes to the cash budget.
            double basis = Math.Min(50, willingness / 50d);
            double standing = highest.HasValue ? 4d * (votes + 1) / (highest.Value + 1) : 0;
            double limit = Math.Min(SettlementVoteCostModel.MaxInvestment,
                Math.Max(20, influence * Math.Min(0.5, willingness / 1000)));
            return (basis + standing, limit, standing);
        }

        /// <summary>Applies the minimum nominal budget at benefit 30, still subject to actual affordability.</summary>
        internal static double InvestmentLimit(double influence, double score, double personality)
        {
            if (!Valid(influence) || !Valid(score) || !Valid(personality))
                throw new ArgumentException("InvalidCooperationBudget");
            double raw = influence * Math.Min(0.15, score / 250) * personality;
            return Math.Min(SettlementVoteCostModel.MaxInvestment, score >= 30 ? Math.Max(20, raw) : raw);
        }

        /// <summary>All live candidates set the reference threat. A pledge retains its signed vote and cost.
        /// Money affects the recipient's ceiling before pricing and is counted once in the resulting utility.</summary>
        internal static SettlementSupport EvaluateSupport(CooperationVoter voter, double maximum, double threat,
            SettlementFiefSaturation saturation, double bonus, Func<int, int> quote, ClanVote pledge = null)
        {
            double political = maximum - threat;
            double benefit = political + saturation.Adjustment;
            double stock = voter.Influence;
            // A payment must offset any disadvantage first. Only spending is floored, never the signed utility.
            double limit = InvestmentLimit(stock, Math.Max(0, benefit + bonus), voter.Personality);
            if (pledge != null)
                return new SettlementSupport(political, benefit, bonus, limit, stock, pledge.VoteWeight,
                    pledge.Influence, SupportFailure.None);

            int desired = SettlementVoteCostModel.TierForLimit(limit);
            var paid = SettlementVoteCostModel.PayableTier(stock > 0 ? desired : 0, stock, quote);
            return new SettlementSupport(political, benefit, bonus, limit, stock, paid.Weight, paid.LastPrice, paid.Failure);
        }

        /// <summary>Evaluates willingness and commits to the highest permitted payable tier once.</summary>
        internal static SettlementClaimEvaluation EvaluateClaim(SettlementClaimantDecision decision, Clan clan,
            ClanPoliticalPowerSnapshot power)
        {
            double willingness = CalculateClaimWillingness(clan, decision, power);
            return EvaluateClaim(clan, power.GetInputs(clan), willingness,
                weight => SettlementVoteCostModel.QuoteForCommitment(decision, clan, weight));
        }

        /// <summary>Affordable tiers constrain actual votes. Landless applicants can stand without a paid ballot.</summary>
        internal static SettlementClaimEvaluation EvaluateClaim(Clan clan, ClanPoliticalPower inputs, double willingness,
            Func<int, int> quote)
        {
            var self = EvaluateSelf(willingness, inputs.Influence);
            if (self.Score <= 0)
                return new SettlementClaimEvaluation(clan, 0, 0, 0, SettlementClaimReason.Unwilling);

            double influence = inputs.Influence;
            bool landless = inputs.Holdings == 0;
            int desired = SettlementVoteCostModel.TierForLimit(self.Limit);
            var attempts = new List<SettlementClaimQuoteAttempt>(desired);
            var paid = SettlementVoteCostModel.PayableTier(desired, influence, quote, attempts);
            return new SettlementClaimEvaluation(clan, willingness, paid.Weight, paid.Cost,
                landless ? SettlementClaimReason.Landless : paid.Weight > 0 ? SettlementClaimReason.Applied :
                    SettlementClaimReason.NoPayablePositiveTier, attempts);
        }
    }
}
