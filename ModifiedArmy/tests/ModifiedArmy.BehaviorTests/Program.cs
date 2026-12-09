using ModifiedArmy.ForceManagement.Models;
using ModifiedArmy.PartyManagement.Finance.Models;
using System;
using System.Collections.Generic;
using System.Linq;

internal static class Program
{
    private static int failures;

    private static int Main()
    {
        Run("O01_no_pressure", NoPressure);
        Run("O02_two_horizons", TwoHorizons);
        Run("O03_forecast_only", ForecastOnly);
        Run("O04_return_before_dismiss", ReturnBeforeDismiss);
        Run("O08_keep_all_when_lossless_action_solves", PreferLossless);
        Run("O14_best_legal_partial", PartialPlan);
        Run("R02_source_upper_bound", SourceUpperBound);
        Run("R08_resource_identity_not_reused", ResourceNotReused);
        Run("A02_fiscal_alpha_one_seventh", FiscalSmoothing);
        Run("O06_quality_loss_ranking", QualityLossRanking);
        Run("O07_disband_compared_not_forced", DisbandCompared);
        Run("O05_bounded_combination_search", CombinationSearch);
        Run("O10_illegal_candidate_rejected", IllegalCandidateRejected);
        Run("O11_deterministic_tie_break", DeterministicTieBreak);
        Run("O12_minimum_overshoot", MinimumOvershoot);
        Run("O13_resource_alternative_selected_once", ResourceAlternative);
        Run("O15_zero_benefit_ignored", ZeroBenefitIgnored);
        Console.WriteLine(failures == 0 ? "PASS: 17 production behavior tests" :
            "FAIL: " + failures + " production behavior tests");
        return failures == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try { test(); Console.WriteLine("PASS " + name); }
        catch (Exception exception)
        { failures++; Console.WriteLine("FAIL " + name + ": " + exception.Message); }
    }

    private static PersonnelOptimizationResult Solve(int w0, int w7,
        int t0, int t7, params PersonnelOptimizationCandidate[] candidates) =>
        MilitaryPersonnelOptimizationModel.Solve(new PersonnelOptimizationInput
        { ActualWage = w0, ForecastWage = w7, ActualTarget = t0,
          ForecastTarget = t7, Candidates = candidates });

    private static PersonnelOptimizationCandidate C(string id,
        PersonnelOptimizationActionKind kind, int max, int s0, int s7,
        double loss = 0, string resource = null) => new PersonnelOptimizationCandidate
        { Id = id, ResourceKey = resource ?? id, Kind = kind,
          MaximumCount = max, SavingActualPerUnit = s0,
          SavingForecastPerUnit = s7, QualityLossPerUnit = loss,
          IsLegal = true };

    private static void NoPressure() => Equal("NoPressure",
        Solve(10000, 10000, 10000, 10000).ReasonCode);
    private static void TwoHorizons()
    {
        var result = Solve(10001, 11000, 9000, 9000,
            C("return", PersonnelOptimizationActionKind.ReturnFief, 100, 20, 20));
        Equal(0, result.UnresolvedActualDeficit);
        Equal(0, result.UnresolvedForecastDeficit);
    }
    private static void ForecastOnly()
    {
        var result = Solve(8000, 10000, 9000, 9000,
            C("future", PersonnelOptimizationActionKind.ReturnFief, 10, 0, 100));
        Equal(0, result.Selections.Single().ActualSaving);
        Equal(1000, result.Selections.Single().ForecastSaving);
    }
    private static void ReturnBeforeDismiss()
    {
        var result = Solve(10000, 10000, 9000, 9000,
            C("return", PersonnelOptimizationActionKind.ReturnFief, 10, 100, 100),
            C("dismiss", PersonnelOptimizationActionKind.DismissOrdinary, 10, 100, 100, 100));
        Equal(PersonnelOptimizationActionKind.ReturnFief,
            result.Selections.Single().Candidate.Kind);
    }
    private static void PreferLossless()
    {
        var result = Solve(10000, 10000, 9000, 9000,
            C("transfer", PersonnelOptimizationActionKind.TransferOrdinaryToGarrison,
                10, 100, 100),
            C("disband", PersonnelOptimizationActionKind.DisbandField,
                1, 2000, 2000, 10000));
        Equal(PersonnelOptimizationActionKind.TransferOrdinaryToGarrison,
            result.Selections.Single().Candidate.Kind);
    }
    private static void PartialPlan()
    {
        var result = Solve(12000, 12000, 9000, 9000,
            C("protected-limit", PersonnelOptimizationActionKind.DismissOrdinary,
                10, 100, 100, 10));
        Equal("BestLegalPartialPlan", result.ReasonCode);
        Equal(2000, result.UnresolvedActualDeficit);
    }
    private static void SourceUpperBound()
    {
        var result = Solve(10000, 10000, 9000, 9000,
            C("eight-real", PersonnelOptimizationActionKind.TransferOrdinaryToGarrison,
                8, 100, 100));
        Equal(8, result.Selections.Single().Count);
        Equal(200, result.UnresolvedActualDeficit);
    }
    private static void ResourceNotReused()
    {
        var result = Solve(11000, 11000, 9000, 9000,
            C("a", PersonnelOptimizationActionKind.ReturnFief, 10, 100, 100, 0, "batch"),
            C("b", PersonnelOptimizationActionKind.ReturnFief, 10, 100, 100, 0, "batch"));
        Equal(1, result.Selections.Count);
        Equal(1000, result.UnresolvedActualDeficit);
    }
    private static void FiscalSmoothing()
    {
        float actual = FiscalSmoothingModel.Next(700f, 0f);
        if (Math.Abs(actual - 600f) > 0.001f)
            throw new InvalidOperationException("expected=600, actual=" + actual);
    }
    private static void QualityLossRanking()
    {
        var result = Solve(10000, 10000, 9000, 9000,
            C("t6", PersonnelOptimizationActionKind.DismissOrdinary,
                10, 100, 100, 100),
            C("t3", PersonnelOptimizationActionKind.DismissOrdinary,
                10, 100, 100, 40));
        Equal("t3", result.Selections.Single().Candidate.Id);
    }
    private static void DisbandCompared()
    {
        var result = Solve(10000, 10000, 9000, 9000,
            C("partial", PersonnelOptimizationActionKind.DismissOrdinary,
                10, 100, 100, 10),
            C("disband", PersonnelOptimizationActionKind.DisbandField,
                1, 1000, 1000, 500));
        Equal("partial", result.Selections.Single().Candidate.Id);
    }
    private static void CombinationSearch()
    {
        var result = Solve(11200, 11200, 10000, 10000,
            C("large-loss", PersonnelOptimizationActionKind.DismissOrdinary,
                1, 1000, 1000, 100),
            C("small-a", PersonnelOptimizationActionKind.DismissOrdinary,
                1, 600, 600, 20),
            C("small-b", PersonnelOptimizationActionKind.DismissOrdinary,
                1, 600, 600, 20));
        Equal(0, result.UnresolvedActualDeficit);
        Equal(2, result.Selections.Count);
        Equal(40d, result.Selections.Sum(item => item.QualityLoss));
    }
    private static void IllegalCandidateRejected()
    {
        PersonnelOptimizationCandidate illegal = C("illegal",
            PersonnelOptimizationActionKind.ReturnFief, 1, 1000, 1000);
        illegal.IsLegal = false;
        var result = Solve(11000, 11000, 10000, 10000, illegal,
            C("legal", PersonnelOptimizationActionKind.DismissOrdinary,
                1, 1000, 1000, 10));
        Equal("legal", result.Selections.Single().Candidate.Id);
    }
    private static void DeterministicTieBreak()
    {
        var result = Solve(11000, 11000, 10000, 10000,
            C("z", PersonnelOptimizationActionKind.DismissOrdinary,
                1, 1000, 1000, 10),
            C("a", PersonnelOptimizationActionKind.DismissOrdinary,
                1, 1000, 1000, 10));
        Equal("a", result.Selections.Single().Candidate.Id);
    }
    private static void MinimumOvershoot()
    {
        var result = Solve(11000, 11000, 10000, 10000,
            C("overshoot", PersonnelOptimizationActionKind.DismissOrdinary,
                1, 1500, 1500, 10),
            C("exact", PersonnelOptimizationActionKind.DismissOrdinary,
                1, 1000, 1000, 10));
        Equal("exact", result.Selections.Single().Candidate.Id);
    }
    private static void ResourceAlternative()
    {
        var result = Solve(11000, 11000, 10000, 10000,
            C("expensive", PersonnelOptimizationActionKind.DismissOrdinary,
                1, 1000, 1000, 50, "same"),
            C("cheap", PersonnelOptimizationActionKind.DismissOrdinary,
                1, 1000, 1000, 5, "same"));
        Equal("cheap", result.Selections.Single().Candidate.Id);
    }
    private static void ZeroBenefitIgnored()
    {
        var result = Solve(11000, 11000, 10000, 10000,
            C("zero", PersonnelOptimizationActionKind.DismissOrdinary,
                100, 0, 0, 0));
        Equal(0, result.Selections.Count);
        Equal("NoLegalAction", result.ReasonCode);
    }
    private static void Equal<T>(T expected, T actual)
    {
        if (!Equals(expected, actual))
            throw new InvalidOperationException("expected=" + expected + ", actual=" + actual);
    }
}
