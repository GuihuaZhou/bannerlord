// Explicit incomplete assessments prevent placeholder scores from authorizing writes.
using System;
using System.Collections.Generic;

namespace ModifiedPolitics.PoliticalBloc.Domain
{
    /// <summary>Optional unweighted inputs captured at score time. Never persisted or consumed by AI.</summary>
    internal sealed class PairEvidence
    {
        internal string Member;
        internal double Weight;
        internal (double Score, double Strength, int Conflicts, int Matches, int Neutral) Diplomacy;
        internal (double Enemies, double Friends, double Conflict, int Unknown) Social;
        internal readonly List<(string Id, int Left, int Right, string Category)> Ties =
            new List<(string, int, int, string)>();
        internal readonly Dictionary<string, double> Points = new Dictionary<string, double>();
    }

    internal sealed class BlocDecisionResult
    {
        internal IReadOnlyList<PairEvidence> Evidence { get; set; }
        internal Assessment State { get; }
        internal bool IsEligible => State == Assessment.Willing || State == Assessment.Declined;
        internal bool IsWilling => State == Assessment.Willing;
        internal double? Score { get; }
        internal string Reason { get; }
        internal Intention? Intent { get; }
        internal IReadOnlyDictionary<string, double> Factors { get; }

        /// <summary>Only evaluated choices have a comparable finite strength. The caller never infers consent.</summary>
        internal BlocDecisionResult(Assessment state, string reason, double? score = null,
            Intention? intent = null, IReadOnlyDictionary<string,double> factors = null)
        {
            State = state;
            if (IsEligible != score.HasValue || score.HasValue && (double.IsNaN(score.Value) || double.IsInfinity(score.Value)))
                throw new ArgumentException("Invalid assessment score");
            Reason = reason;
            Score = score;
            Intent = intent;
            Factors = factors;
        }
        internal static BlocDecisionResult Pending(string reason = "Pending") =>
            new BlocDecisionResult(Assessment.NotEvaluated, reason);
        internal static BlocDecisionResult Block(string reason) =>
            new BlocDecisionResult(Assessment.Ineligible, reason);
    }
}
