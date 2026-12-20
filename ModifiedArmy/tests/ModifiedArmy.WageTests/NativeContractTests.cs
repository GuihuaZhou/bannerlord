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
    static void CreationCases()
    {
        static void Check(bool passed, string name)
        {
            if (!passed) throw new Exception(name);
        }
        var format = AccessTools.Method(typeof(ModifiedArmy.Models.Fief.FiefPartyData).Assembly.GetType(
            "ModifiedArmy.Tool.ModLogger", true), "FormatCreationMessage");
        const string sample = "[部队创建] 卡费德实到封地兵25人，职业兵21人，共46人。还差4人。";
        Check((string)format.Invoke(null, new object[]{sample}) == sample, "preserve category and punctuation");
        Check((string)format.Invoke(null, new object[]{"[建队] 甲（乙）＋丙+(丁)\n戊。"})
            == "[建队] 甲 乙 丙 丁 戊。", "remove parentheses and plus signs");
        var batch = AccessTools.Method(typeof(ModifiedArmy.Models.Fief.FiefPartyData), "MeetsCreationBatch");
        var finish = AccessTools.Method(typeof(ModifiedArmy.PartyManagement.Services.InitialPartyMobilizationPlanner), "Finish");
        foreach (var (site, stock, pro, expected) in new[] {
            ("leader",0,49,false), ("exact",0,50,true), ("batch",24,30,false),
            ("split",25,25,true), ("mixed",40,10,true), ("feudal",50,0,true), ("large",100,50,true),
            ("A",30,0,false), ("B",0,30,false), ("limited",25,24,false),
            ("卡费德",6,1,false), ("加汶",8,6,false), ("明瑟",22,9,false),
            ("里谢尔达",23,9,false), ("温坎提俄斯",16,23,false) })
        {
            int fief = (bool)batch.Invoke(null,new object[]{stock,25}) ? stock : 0;
            var p = new ModifiedArmy.ForceManagement.Contracts.InitialMobilizationPreview {
                InitialMemberCount = 1, ApprovedFiefCount = fief, ApprovedGarrisonCount = pro };
            Check(!p.Approved, "unfinished " + site);
            finish.Invoke(null,new object[]{p});
            Check(p.Approved == expected && p.ApprovedTotal == fief + pro &&
                (expected || p.RejectReason == "InsufficientInitialRegulars"), site);
        }
        var rejected = new ModifiedArmy.ForceManagement.Contracts.InitialMobilizationPreview {
            RejectReason = "NoCreationBinding", ApprovedGarrisonCount = 100 };
        finish.Invoke(null, new object[]{rejected});
        Check(!rejected.Approved && rejected.RejectReason == "NoCreationBinding", "precedence");
        var prefer = AccessTools.Method(typeof(ModifiedArmy.PartyManagement.Services.PartyCreationCoordinator), "PreferSite");
        bool Better(int count, float distance, string id) =>
            (bool)prefer.Invoke(null,new object[]{count,distance,id,50,10f,"B"});
        Check(Better(51,100,"C") && Better(50,9,"C") && Better(50,10,"A") &&
            !Better(50,10,"C") && !Better(49,1,"A"), "approval / distance / ID");
        var live = new ModifiedArmy.ForceManagement.Contracts.InitialMobilizationCommitResult {
            CommittedFiefCount=25, CommittedGarrisonCount=21, CommittedMercenaryCount=10 };
        Check(live.Regulars == 46 && live.Shortfall == 4, "live shortfall");
        var budget = AccessTools.Method(typeof(ModifiedArmy.Models.Fief.FiefPartyData).Assembly.GetType("ModifiedArmy.PartyManagement.Finance.Services.ClanFinancialEvaluationService", true), "HasCreationBudget");
        foreach (int free in new[]{2999,3000})
            Check((bool)budget.Invoke(null,new object[]{free,0}) == (free==3000), "finance");
        var tokens = (System.Collections.IDictionary)AccessTools.Field(typeof(
            ModifiedArmy.PartyManagement.Finance.Services.MilitaryWageAllocationService), "Reservations").GetValue(null);
        foreach (bool converted in new[]{false,true})
        {
            var token = new ModifiedArmy.PartyManagement.Finance.Services.MilitaryWageReservation();
            AccessTools.Property(token.GetType(),"AttemptId").SetValue(token,"probe");
            AccessTools.Property(token.GetType(),"Converted").SetValue(token,converted);
            tokens.Add("probe",token);
            ModifiedArmy.PartyManagement.Finance.Services.MilitaryWageAllocationService.ReleaseCreation(token);
            Check(tokens.Contains("probe") == converted, "release owner");
            ModifiedArmy.PartyManagement.Finance.Services.MilitaryWageAllocationService.ReleaseCreation(token,true);
            Check(!tokens.Contains("probe"), "final cleanup");
        }
        var village = typeof(ModifiedArmy.Models.Fief.VillageFiefData);
        var data = (ModifiedArmy.Models.Fief.VillageFiefData)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(village);
        var effective = AccessTools.Method(village,"EffectiveHearth");
        Check((int)effective.Invoke(null,new object[]{800.75f,200}) == 1000, "mobilized");
        var doctrine = new ModifiedArmy.common.CulturalMilitaryDoctrine();
        foreach (var (f,p) in new[]{(1,4),(7,2),(3,4),(6,4),(3,1),(5,3),(5,2)})
        {
            AccessTools.Property(doctrine.GetType(),"FiefWeight").SetValue(doctrine,f);
            AccessTools.Property(doctrine.GetType(),"ProfessionalWeight").SetValue(doctrine,p);
            foreach (int hearth in new[]{1000,0,999})
            {
                AccessTools.Property(village,"MobilizedHearth").SetValue(data,hearth);
                Check(data.GetFeudalBudgetHearth(doctrine)==hearth, "full budget");
            }
        }
        var entries = new[]{1,1,1,0}.Select(w=>new ModifiedArmy.Recruitment.Pools.Models.TroopProductionEntry(null,w)).ToList();
        var quotas = (System.Collections.IDictionary)AccessTools.Method(village,"AllocateQuotas").Invoke(null,new object[]{entries,1000});
        Check(entries.Select(x=>(int)quotas[x]).SequenceEqual(new[]{334,333,333,0}), "remainder");
        Console.WriteLine("PASS: creation boundaries, five historical cases, live gap, wages, seven doctrine mixes and quotas");
    }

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
        int branch = transformed.FindIndex(x => x.Calls(AccessTools.Method(patch, "Managed")));
        int spawn = transformed.FindIndex(x => x.Calls(AccessTools.Method(typeof(HeroSpawnCampaignBehavior), "SpawnLordParty")));
        int score = transformed.FindIndex(x => x.Calls(AccessTools.Method(typeof(HeroSpawnCampaignBehavior), "CalculateScoreToCreateParty")));
        int items = transformed.FindIndex(x => x.Calls(AccessTools.Method(typeof(HeroSpawnCampaignBehavior), "GiveInitialItemsToParty")));
        if (branch <= commander || branch >= score || transformed[branch+1].opcode != OpCodes.Brtrue ||
            !transformed[spawn-3].labels.Contains((Label)transformed[branch+1].operand) ||
            !transformed[items-2].labels.Contains((Label)transformed[spawn+3].operand) ||
            !transformed.Last().labels.Contains((Label)transformed[spawn+6].operand) ||
            transformed[spawn+7].opcode != OpCodes.Br || !transformed[items+1].labels.Contains((Label)transformed[spawn+7].operand))
            throw new Exception("Managed score bypass, null exit or native items path mismatch");
        var selector = PatchProcessor.GetOriginalInstructions(commanderMethod);
        if (!selector.Any(x => x.Calls(AccessTools.Method(typeof(HeroSpawnCampaignBehavior),"GetHeroPartyCommandScore"))) ||
            !selector.Any(x => (x.operand as MethodInfo)?.Name == "CanLeadParty"))
            throw new Exception("Native candidate eligibility or command scoring changed");
        var gateBody = PatchProcessor.GetOriginalInstructions(AccessTools.Method(patch,"CanSpawn"));
        var calls = gateBody.Where(x=>x.operand is MethodInfo).Select(x=>((MethodInfo)x.operand).Name).ToList();
        if (calls.IndexOf("HasVacancy") < 0 || calls.IndexOf("CanCreateManagedParty") <= calls.IndexOf("HasVacancy"))
            throw new Exception("Cap must precede finance");
        // Emit the exact transformed comparison branches with controlled clan/score inputs.
        var probe = new DynamicMethod("ScorePath",typeof(bool),new[]{typeof(bool),typeof(float)});
        var il = probe.GetILGenerator();
        var pass = il.DefineLabel();
        var fail = il.DefineLabel();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(transformed[branch+1].opcode,pass);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(transformed[spawn-5].opcode,(float)transformed[spawn-5].operand);
        il.Emit(transformed[spawn-4].opcode,fail);
        il.MarkLabel(pass);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Ret);
        il.MarkLabel(fail);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ret);
        var passes = probe.CreateDelegate<Func<bool,float,bool>>();
        foreach (float value in new[]{99f,100f,101f})
            if (!passes(true,value) || passes(false,value) != (value > 100))
                throw new Exception("Managed/native score boundary");
        CreationCases();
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
