// Clan personnel optimization policy. This file owns no campaign state: it
// selects deterministic, bounded actions from manifests already proven legal
// by domain services. Roster and task mutation remain execution concerns.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace ModifiedArmy.ForceManagement.Models
{
    internal enum PersonnelOptimizationActionKind
    {
        AllocateIdle,
        ReturnFief,
        TransferOrdinaryToGarrison,
        DismissOrdinary,
        DisbandField
    }

    internal sealed class PersonnelOptimizationCandidate
    {
        public string Id { get; set; }
        public string ResourceKey { get; set; }
        public PersonnelOptimizationActionKind Kind { get; set; }
        public int MaximumCount { get; set; }
        public int SavingActualPerUnit { get; set; }
        public int SavingForecastPerUnit { get; set; }
        public double QualityLossPerUnit { get; set; }
        public bool IsLegal { get; set; }
    }

    internal sealed class PersonnelOptimizationInput
    {
        public int ActualWage { get; set; }
        public int ForecastWage { get; set; }
        public int ActualTarget { get; set; }
        public int ForecastTarget { get; set; }
        public IReadOnlyList<PersonnelOptimizationCandidate> Candidates { get; set; }
            = Array.Empty<PersonnelOptimizationCandidate>();
        public int SearchLimit { get; set; } = 256;
    }

    internal sealed class PersonnelOptimizationSelection
    {
        public PersonnelOptimizationCandidate Candidate { get; set; }
        public int Count { get; set; }
        public int ActualSaving { get; set; }
        public int ForecastSaving { get; set; }
        public double QualityLoss { get; set; }
    }

    internal sealed class PersonnelOptimizationResult
    {
        public int RequiredActualSaving { get; set; }
        public int RequiredForecastSaving { get; set; }
        public int ProjectedActualWage { get; set; }
        public int ProjectedForecastWage { get; set; }
        public int UnresolvedActualDeficit { get; set; }
        public int UnresolvedForecastDeficit { get; set; }
        public int EvaluatedCandidates { get; set; }
        public long ElapsedMilliseconds { get; set; }
        public string ReasonCode { get; set; }
        public IReadOnlyList<PersonnelOptimizationSelection> Selections { get; set; }
            = Array.Empty<PersonnelOptimizationSelection>();
    }

    internal static class MilitaryPersonnelOptimizationModel
    {
        /// <summary>
        /// Selects a bounded legal partial solution. Return and positive wage
        /// transfers are exhausted before irreversible dismissal/disband
        /// candidates. A resource key can be consumed by only one manifest.
        /// </summary>
        internal static PersonnelOptimizationResult Solve(
            PersonnelOptimizationInput input)
        {
            input = input ?? new PersonnelOptimizationInput();
            var watch = Stopwatch.StartNew();
            int requiredActual = Math.Max(0,
                input.ActualWage - Math.Max(0, input.ActualTarget));
            int requiredForecast = Math.Max(0,
                input.ForecastWage - Math.Max(0, input.ForecastTarget));
            var result = new PersonnelOptimizationResult
            {
                RequiredActualSaving = requiredActual,
                RequiredForecastSaving = requiredForecast,
                ProjectedActualWage = Math.Max(0, input.ActualWage),
                ProjectedForecastWage = Math.Max(0, input.ForecastWage)
            };
            if (requiredActual == 0 && requiredForecast == 0)
            {
                result.ReasonCode = "NoPressure";
                return result;
            }

            var selected = new List<PersonnelOptimizationSelection>();
            var usedResources = new HashSet<string>(StringComparer.Ordinal);
            int remainingActual = requiredActual;
            int remainingForecast = requiredForecast;
            int limit = Math.Max(1, input.SearchLimit);
            foreach (int layer in new[] { 0, 1, 2 })
            {
                if (remainingActual <= 0 && remainingForecast <= 0) break;
                LayerSearchResult layerResult = SearchLayer(
                    input.Candidates, layer, remainingActual,
                    remainingForecast, usedResources, limit);
                result.EvaluatedCandidates = Math.Min(int.MaxValue,
                    result.EvaluatedCandidates + layerResult.EvaluatedStates);
                foreach (PersonnelOptimizationSelection choice in
                    layerResult.Selections)
                {
                    selected.Add(choice);
                    if (!string.IsNullOrEmpty(choice.Candidate.ResourceKey))
                        usedResources.Add(choice.Candidate.ResourceKey);
                    remainingActual = Math.Max(0,
                        remainingActual - choice.ActualSaving);
                    remainingForecast = Math.Max(0,
                        remainingForecast - choice.ForecastSaving);
                }
            }
            result.Selections = selected;
            result.UnresolvedActualDeficit = remainingActual;
            result.UnresolvedForecastDeficit = remainingForecast;
            result.ProjectedActualWage = Math.Max(0,
                input.ActualWage - selected.Sum(item => item.ActualSaving));
            result.ProjectedForecastWage = Math.Max(0,
                input.ForecastWage - selected.Sum(item => item.ForecastSaving));
            result.ReasonCode = remainingActual == 0 && remainingForecast == 0
                ? "SafeTargetsSatisfied"
                : selected.Count > 0 ? "BestLegalPartialPlan" : "NoLegalAction";
            watch.Stop();
            result.ElapsedMilliseconds = watch.ElapsedMilliseconds;
            return result;
        }

        private static int Layer(PersonnelOptimizationActionKind kind) =>
            kind == PersonnelOptimizationActionKind.AllocateIdle ||
            kind == PersonnelOptimizationActionKind.ReturnFief ? 0 :
            kind == PersonnelOptimizationActionKind.TransferOrdinaryToGarrison
                ? 1 : 2;

        private static int UsefulCount(PersonnelOptimizationCandidate candidate,
            int actualDeficit, int forecastDeficit)
        {
            int count = 0;
            if (actualDeficit > 0 && candidate.SavingActualPerUnit > 0)
                count = Math.Max(count, CeilingDivide(actualDeficit,
                    candidate.SavingActualPerUnit));
            if (forecastDeficit > 0 && candidate.SavingForecastPerUnit > 0)
                count = Math.Max(count, CeilingDivide(forecastDeficit,
                    candidate.SavingForecastPerUnit));
            return Math.Min(candidate.MaximumCount, count);
        }

        /// <summary>
        /// Searches one priority layer without mutating campaign state. The
        /// candidate list is first grouped by authoritative resource key, then
        /// explored with a strict state bound. This prevents two manifests
        /// from consuming the same troop batch while still finding combinations
        /// that a one-step greedy ratio would miss.
        /// </summary>
        private static LayerSearchResult SearchLayer(
            IReadOnlyList<PersonnelOptimizationCandidate> source,
            int layer,
            int requiredActual,
            int requiredForecast,
            ISet<string> usedResources,
            int searchLimit)
        {
            var candidates = (source ?? Array.Empty<PersonnelOptimizationCandidate>())
                .Where(item => item != null && item.IsLegal &&
                    Layer(item.Kind) == layer && item.MaximumCount > 0 &&
                    (string.IsNullOrEmpty(item.ResourceKey) ||
                        !usedResources.Contains(item.ResourceKey)) &&
                    (item.SavingActualPerUnit > 0 ||
                        item.SavingForecastPerUnit > 0))
                .GroupBy(item => string.IsNullOrEmpty(item.ResourceKey)
                    ? "candidate:" + (item.Id ?? string.Empty)
                    : item.ResourceKey, StringComparer.Ordinal)
                .SelectMany(group => group.OrderBy(item => item.Id,
                    StringComparer.Ordinal))
                .OrderBy(item => item.ResourceKey, StringComparer.Ordinal)
                .ThenBy(item => item.Id, StringComparer.Ordinal)
                .ToList();
            if (candidates.Count == 0) return new LayerSearchResult();

            var best = new SearchPlan
            {
                RemainingActual = requiredActual,
                RemainingForecast = requiredForecast,
                Signature = string.Empty
            };
            int evaluated = 0;
            Search(0, requiredActual, requiredForecast,
                new HashSet<string>(StringComparer.Ordinal),
                new List<PersonnelOptimizationSelection>(), 0d, 0L);
            return new LayerSearchResult
            {
                Selections = best.Selections,
                EvaluatedStates = evaluated
            };

            void Search(int index, int remainingActual, int remainingForecast,
                HashSet<string> selectedResources,
                List<PersonnelOptimizationSelection> selections,
                double loss, long overshoot)
            {
                if (evaluated >= searchLimit) return;
                evaluated++;
                var current = new SearchPlan
                {
                    RemainingActual = remainingActual,
                    RemainingForecast = remainingForecast,
                    QualityLoss = loss,
                    Overshoot = overshoot,
                    Selections = selections.ToArray(),
                    Signature = string.Join("|", selections.Select(item =>
                        (item.Candidate.Id ?? string.Empty) + ":" + item.Count))
                };
                if (IsBetter(current, best)) best = current;
                if ((remainingActual <= 0 && remainingForecast <= 0) ||
                    index >= candidates.Count) return;

                PersonnelOptimizationCandidate candidate = candidates[index];
                string resource = candidate.ResourceKey;
                if (string.IsNullOrEmpty(resource) ||
                    !selectedResources.Contains(resource))
                {
                    foreach (int count in CandidateCounts(candidate,
                        remainingActual, remainingForecast))
                    {
                        int actual = BoundedMultiply(
                            candidate.SavingActualPerUnit, count);
                        int forecast = BoundedMultiply(
                            candidate.SavingForecastPerUnit, count);
                        if (actual <= 0 && forecast <= 0) continue;
                        var selection = new PersonnelOptimizationSelection
                        {
                            Candidate = candidate,
                            Count = count,
                            ActualSaving = actual,
                            ForecastSaving = forecast,
                            QualityLoss = Math.Max(0d,
                                candidate.QualityLossPerUnit) * count
                        };
                        selections.Add(selection);
                        if (!string.IsNullOrEmpty(resource))
                            selectedResources.Add(resource);
                        long extra = Math.Max(0, actual - remainingActual) +
                            Math.Max(0, forecast - remainingForecast);
                        Search(index + 1,
                            Math.Max(0, remainingActual - actual),
                            Math.Max(0, remainingForecast - forecast),
                            selectedResources, selections,
                            loss + selection.QualityLoss,
                            Math.Min(long.MaxValue, overshoot + extra));
                        if (!string.IsNullOrEmpty(resource))
                            selectedResources.Remove(resource);
                        selections.RemoveAt(selections.Count - 1);
                        if (evaluated >= searchLimit) break;
                    }
                }
                if (evaluated < searchLimit)
                    Search(index + 1, remainingActual, remainingForecast,
                        selectedResources, selections, loss, overshoot);
            }
        }

        private static IEnumerable<int> CandidateCounts(
            PersonnelOptimizationCandidate candidate,
            int requiredActual,
            int requiredForecast)
        {
            int maximum = Math.Max(0, candidate.MaximumCount);
            if (maximum <= 0) yield break;
            var counts = new SortedSet<int>();
            if (maximum <= 16)
                for (int count = 1; count <= maximum; count++) counts.Add(count);
            else
            {
                counts.Add(1);
                counts.Add(maximum);
                int useful = UsefulCount(candidate, requiredActual,
                    requiredForecast);
                for (int delta = -2; delta <= 2; delta++)
                    if (useful + delta > 0 && useful + delta <= maximum)
                        counts.Add(useful + delta);
            }
            foreach (int count in counts) yield return count;
        }

        private static bool IsBetter(SearchPlan candidate, SearchPlan current)
        {
            int candidateWorst = Math.Max(candidate.RemainingActual,
                candidate.RemainingForecast);
            int currentWorst = Math.Max(current.RemainingActual,
                current.RemainingForecast);
            if (candidateWorst != currentWorst)
                return candidateWorst < currentWorst;
            long candidateGap = (long)candidate.RemainingActual +
                candidate.RemainingForecast;
            long currentGap = (long)current.RemainingActual +
                current.RemainingForecast;
            if (candidateGap != currentGap) return candidateGap < currentGap;
            if (candidate.QualityLoss != current.QualityLoss)
                return candidate.QualityLoss < current.QualityLoss;
            if (candidate.Overshoot != current.Overshoot)
                return candidate.Overshoot < current.Overshoot;
            if (candidate.Selections.Count != current.Selections.Count)
                return candidate.Selections.Count < current.Selections.Count;
            return string.CompareOrdinal(candidate.Signature,
                current.Signature) < 0;
        }

        private sealed class LayerSearchResult
        {
            public IReadOnlyList<PersonnelOptimizationSelection> Selections
                { get; set; } = Array.Empty<PersonnelOptimizationSelection>();
            public int EvaluatedStates { get; set; }
        }

        private sealed class SearchPlan
        {
            public int RemainingActual { get; set; }
            public int RemainingForecast { get; set; }
            public double QualityLoss { get; set; }
            public long Overshoot { get; set; }
            public IReadOnlyList<PersonnelOptimizationSelection> Selections
                { get; set; } = Array.Empty<PersonnelOptimizationSelection>();
            public string Signature { get; set; }
        }

        private static double NormalizedBenefit(int actualSaving,
            int forecastSaving, int actualDeficit, int forecastDeficit)
        {
            double value = 0d;
            if (actualDeficit > 0)
                value += Math.Min(actualDeficit, Math.Max(0, actualSaving)) /
                    (double)actualDeficit;
            if (forecastDeficit > 0)
                value += Math.Min(forecastDeficit, Math.Max(0, forecastSaving)) /
                    (double)forecastDeficit;
            return value;
        }

        private static int CeilingDivide(int value, int divisor) =>
            (int)Math.Min(int.MaxValue,
                ((long)value + divisor - 1L) / divisor);
        private static int BoundedMultiply(int value, int count) =>
            (int)Math.Min(int.MaxValue,
                Math.Max(0L, (long)Math.Max(0, value) * Math.Max(0, count)));
    }
}
