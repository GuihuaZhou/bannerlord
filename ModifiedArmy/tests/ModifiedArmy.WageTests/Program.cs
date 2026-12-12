using System;
using System.Linq;
using ModifiedArmy.PartyManagement.Finance.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

internal static class Program
{
    private static void Equal(float expected, float actual)
    {
        if (Math.Abs(expected - actual) > .001f)
            throw new Exception($"Expected {expected}, actual {actual}");
    }

    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--contracts")
        {
            NativeContractTests.Run();
            return 0;
        }
        foreach (bool descriptions in new[] { false, true })
        {
            var native = new ExplainedNumber(1000f, descriptions);
            native.AddFactor(-.2f, new TextObject("Native reduction"));
            Equal(960, WageResultComposition.Multiply(native, 1.2f, null).ResultNumber);
            var exempt = WageResultComposition.Exempt(native, 400, new TextObject("Exemption"));
            Equal(400, exempt.ResultNumber);
            Equal(480, WageResultComposition.Multiply(exempt, 1.2f, null).ResultNumber);
            if (descriptions) Equal(400, exempt.GetLines().Sum(line => line.Item2));
            foreach (float factor in new[] { -1f, -1.2f })
            {
                var zero = new ExplainedNumber(1000f, descriptions);
                zero.AddFactor(factor, new TextObject("Native reduction"));
                zero.LimitMin(0);
                var zeroResult = WageResultComposition.Multiply(zero, 1.2f, null);
                Equal(0, zeroResult.ResultNumber);
                if (descriptions) Equal(0, zeroResult.GetLines().Sum(line => line.Item2));
            }
            foreach (var example in new[] { (-.6f, 960f), (-.15f, 2040f), (-.7f, 720f) })
            {
                var castle = new ExplainedNumber(2400, descriptions);
                castle.AddFactor(example.Item1);
                Equal(example.Item2, WageResultComposition.Multiply(castle, 1, null).ResultNumber);
            }
        }
        Equal(9, WageResultComposition.ToPayableWage(9.9f));
        var restPolicy = new ModifiedArmy.ForceManagement.Models.WarRestPolicyModel();
        if (restPolicy.Evaluate(null).IsApproved || restPolicy.Evaluate(
            new ModifiedArmy.ForceManagement.Contracts.WarRestContext {
                FiefBatches = null, DestinationOptions = null, Finance = null
            }).IsApproved)
            throw new Exception("Incomplete war-rest inputs must not authorize a return");
        var restContext = new ModifiedArmy.ForceManagement.Services.WarRestPlanningService()
            .BuildContext(null, null, false);
        if (restContext == null || restContext.IsOwnerValid || restContext.Finance == null)
            throw new Exception("Missing party must produce a non-authorizing planning context");
        Console.WriteLine("PASS: missing campaign/party and incomplete war-rest inputs reject approval");
        Console.WriteLine("PASS: native wage composition, explanations, zero/negative factors and payable truncation");
        return 0;
    }
}
