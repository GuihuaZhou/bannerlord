using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;

internal static class NativeContractTests
{
    internal static void Run()
    {
        System.Runtime.Loader.AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            string path = System.IO.Path.Combine(@"D:\Steam\steamapps\workshop\content\261550\2859188632\bin\Win64_Shipping_Client", name.Name + ".dll");
            return System.IO.File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
        };
        var native = AccessTools.Method(typeof(HeroSpawnCampaignBehavior), "ConsiderSpawningLordParties");
        var generator = new DynamicMethod("SpawnContract", typeof(void), new[] { typeof(HeroSpawnCampaignBehavior), typeof(Clan), typeof(bool) }).GetILGenerator();
        var original = PatchProcessor.GetOriginalInstructions(native, generator);
        var patch = typeof(ModifiedArmy.Models.NewPartyWageModel).Assembly.GetType("ModifiedArmy.Recruitment.Patches.ClanPartySpawnLimitTracePatch");
        var transformed = ((IEnumerable<CodeInstruction>)AccessTools.Method(patch, "Observe").Invoke(null, new object[] { original, generator })).ToList();
        var gates = transformed.Count(op => op.Calls(AccessTools.Method(patch, "CanSpawn")));
        if (gates != 1) throw new Exception("Native loop gate did not match actual installed DLL");
        var commanderMethod = AccessTools.Method(typeof(HeroSpawnCampaignBehavior), "GetBestAvailableCommander");
        int commander = transformed.FindIndex(op => op.Calls(commanderMethod));
        int header = commander - (commanderMethod.IsStatic ? 1 : 2);
        if (header < 3 || transformed[header - 1].opcode != OpCodes.Brfalse ||
            transformed[header - 3].labels.Count == 0 ||
            (!commanderMethod.IsStatic && transformed[header].opcode != OpCodes.Ldarg_0))
            throw new Exception("Gate must execute before receiver AND clan loads; loop labels must target the gate");
        Console.WriteLine("PASS: native spawn gate precedes receiver and argument loads, including the loop back-edge");
        Console.WriteLine("CreateArmy: " + AccessTools.Method(typeof(Kingdom), "CreateArmy"));
        Console.WriteLine("ArmyDispersed: " + typeof(CampaignEvents).GetProperty("ArmyDispersed").PropertyType);
        var start = AccessTools.Method(typeof(TaleWorlds.CampaignSystem.Actions.DisbandPartyAction), "StartDisband",
            new[] { typeof(TaleWorlds.CampaignSystem.Party.MobileParty) });
        if (start == null || !start.IsStatic || start.ReturnType != typeof(void)) throw new Exception("Native StartDisband contract changed");
        var startIL = PatchProcessor.GetOriginalInstructions(start);
        Console.WriteLine("PASS: installed native " + start + "; body=" + string.Join(" | ", startIL.Select(x => x.ToString())));
        var wage = AccessTools.PropertyGetter(typeof(TaleWorlds.CampaignSystem.Party.MobileParty), "TotalWage");
        if (wage.ReturnType != typeof(int)) throw new Exception("Native wage is no longer integer");
        Console.WriteLine("PASS: native TotalWage IL=" + string.Join(" | ", PatchProcessor.GetOriginalInstructions(wage).Select(x => x.ToString())));
        var dispersion = PatchProcessor.GetOriginalInstructions(AccessTools.Method(typeof(Army), "DisperseInternal"));
        Console.WriteLine("Native army dispersion calls: " + string.Join(", ", dispersion
            .Where(op => op.operand is MethodInfo).Select(op => ((MethodInfo)op.operand).Name)));
        foreach (var method in typeof(Army).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Where(m => m.Name.Contains("Dispers") || m.Name.Contains("Disband")))
            Console.WriteLine("Army method: " + method);
    }
}
