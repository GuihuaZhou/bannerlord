// Offline executable against the production module. No game session or real saves.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.PoliticalBloc.Config;
using ModifiedPolitics.PoliticalBloc.Coordinators;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Persistence;
using ModifiedPolitics.PoliticalBloc.Services;
using ModifiedPolitics.SettlementAllocation.Models;
using TaleWorlds.CampaignSystem;

internal static partial class Program
{
    static readonly BlocConfiguration Rules = BlocConfiguration.Current;
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    static void Invalid(Action action, string message)
    {
        try { action(); } catch (InvalidDataException) { return; }
        throw new InvalidOperationException(message);
    }
    static void Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--stances") { PoliticalStances(); return; }
        if (args.Length == 1 && args[0] == "--negotiations") { Negotiations(); return; }
        if (args.Length == 1 && args[0] == "--negotiation-search") { NegotiationSearchTests(); return; }
        if (args.Length == 1 && args[0] == "--negotiation-stress") { NegotiationSearchStress(); return; }
        if (args.Length == 1 && args[0] == "--negotiation-diagnostics") { NegotiationDiagnosticsTests(); return; }
        if (args.Length == 1 && args[0] == "--negotiation-log-merge") { NegotiationLogMergeTests(); return; }
        if (args.Length == 3 && args[0] == "--replay")
        {
            PhaseThreeReplay.Verify(args[1], args[2]);
            return;
        }
        Configuration();
        PlayerInvitations();
        PhaseThree();
        if (args.Length > 1) LogScenarios(args[1]);
        Lifecycle();
        Weekly(args[0]);
        Console.WriteLine("PASS real module: configuration, lifecycle, weekly decisions, simulation and replay inputs");
    }

    static void PlayerInvitations()
    {
        var ledger = new BlocLedger();
        var store = new PoliticalBlocService(ledger, Rules, () => "P");
        store.Settle("K", "R", default);
        Check(!store.TryCreatePlayerBloc("K", "N", default), "AI founded alone");
        Check(store.TryCreatePlayerBloc("K", "P", default) && !store.TryCreatePlayerBloc("K","P",default), "player foundation");
        var disk = new Memory();
        ledger.Sync(disk);
        disk.IsLoading = true;
        var restored = new BlocLedger();
        restored.Sync(disk);
        store = PoliticalBlocService.StartSession(restored, Rules, false, () => "P");
        var bloc = store.Find("P");
        Check(bloc != null && !store.TooSmall(bloc) && store.Members(bloc).Length == 1, "lost player singleton");
        Check(!store.TooSmall(store.Find("R"), royal: true) && store.TooSmall(store.Find("R")),
            "royal singleton exemption leaked to ordinary factions");
        bool Join(string id) => store.TryAdmit("K","P",id,bloc,default,()=>true);
        Check(Join("A") && !Join("A"), "duplicate member");
        store.Withdraw("A","R","HostileLeader");
        Check(store.Find("P")==bloc && !Join("A"), "player singleton or withdrawal cooldown");
        Check(Join("B"), "new member");
        store.Remove("B","K","R","Cleanup");
        Check(store.Find("P")==bloc, "cleanup removed player singleton");
        var offer = new PlayerInvitation { Block = null, Decision = new BlocDecisionResult(
            Assessment.Declined, "Declined", 33, factors: new Dictionary<string,double>{{"Threshold",35}}) };
        foreach (int wealth in new[] { 0, 100000, int.MaxValue })
        foreach (int amount in new[] { 0, 10000, int.MaxValue })
        {
            offer.Wealth = wealth;
            Check(offer.Bonus(amount) == CouncilNegotiationModel.Bonus(amount, wealth, false), "cash utility diverged");
        }
        offer.Wealth = 0;
        Check(offer.Margin(0)<0 && offer.Margin(10000)>0, "gift consent");
        Check(offer.Bonus(20000) < 2*offer.Bonus(10000), "diminishing returns");
        offer.Wealth = 100000;
        Check(offer.Margin(10000)<0 && offer.Margin(-1)<0, "wealth or negative offer");
        offer.Block = "HostileLeader";
        Check(offer.Margin(int.MaxValue)<0, "gift bypassed veto");
        Console.WriteLine("PASS player founder, ledger sync, duplicate, withdrawal, gift and veto");
    }

    sealed class Memory : IDataStore
    {
        internal readonly Dictionary<string, object> Rows = new();
        public bool IsLoading { get; set; }
        public bool IsSaving => !IsLoading;
        public bool SyncData<T>(string key, ref T value)
        {
            if (IsSaving) { Rows[key] = value; return true; }
            if (!Rows.TryGetValue(key, out var obj)) return false;
            value = (T)obj;
            return true;
        }
    }

    static void Configuration()
    {
        Check(Rules.Tier == 3 && Rules.Influence == 600 && Rules.Limit == 4 && Rules.Cooldown == 4 &&
            Rules.SoftThreshold == .6 && Rules.Culture("other", "Kinship") == CulturalLevel.Neutral &&
            Rules.Culture("nord", "WarPropensity") == CulturalLevel.Extreme, "XML baseline");
        var w = BlocConfiguration.Power;
        Check(ReferenceEquals(w, Rules.Weights) && w.Economy == 50 && w.Influence == 30 && w.Adults == 10 && w.Wealth == 10 && w.Office == 0, "power");
        var row = ClanPoliticalPower.FromInputs(800, 601, 4, 2, 73500, 0);
        Check(row.Economy == 800 && row.Influence == 601 && row.Adults == 4 && row.Holdings == 2 &&
              row.Wealth == 73500 && row.Office == 0 && row.CalculateWealthPoliticalPower() == Math.Sqrt(73500), "five inputs");
        var scratch = Directory.CreateTempSubdirectory("BlocRules-");
        try
        {
            string path = Path.Combine(scratch.FullName, BlocConfiguration.FileName);
            File.Copy(BlocConfiguration.FilePath(), path);
            StartupReset(path);
            ConfigurationErrors(path);
        }
        finally { scratch.Delete(true); }
    }

    static void StartupReset(string path)
    {
        var doc = XElement.Load(path);
        Check(doc.Element("Validation") == null, "obsolete validation settings shipped");
        var disabled = BlocConfiguration.Load(path);
        doc.Add(new XElement("Validation", new XElement("Startup", new XAttribute("DissolveAllBlocs", true))));
        doc.Save(path);
        var enabled = BlocConfiguration.Load(path);

        var data = new BlocLedger();
        data.TryBegin(7);
        var saved = new PoliticalBlocService(data, disabled);
        saved.Settle("one","R",default);
        saved.Settle("two","S",default);
        Check(saved.TryAdmit("one","R","A",saved.Find("R"),default,()=>true), "royal fixture");
        Check(saved.TryAdmit("one","B","C",null,default,()=>true), "ordinary fixture");
        Check(saved.TryAdmit("two","S","D",saved.Find("S"),default,()=>true), "cooldown fixture");
        saved.Withdraw("D","S","HostileLeader");
        saved.BeginTransition("two","S");
        var disk = new Memory();
        data.Sync(disk);
        disk.IsLoading = true;
        var loaded = new BlocLedger();
        loaded.Sync(disk);
        int sequence = loaded.Sequence;
        var kept = PoliticalBlocService.StartSession(loaded, enabled, resetOnLaunch: false);
        Check(kept.All.Length == 3 && kept.Find("A")==kept.Find("R") && kept.Original("two")==kept.Find("S")
            && kept.Drain().Length == 0, "disabled reset changed the roster");
        var fresh = PoliticalBlocService.StartSession(loaded, disabled, resetOnLaunch: true);
        var changes = fresh.Drain();
        Check(changes.Length == 3 && changes.All(x=>x.Kind==Change.Dissolved && x.Reason=="ValidationReset"),
            "reset must be distinct from voluntary withdrawal");
        Check(fresh.All.Length == 0 && loaded.Members.Count == 0 &&
            new[]{"R","S","A","B","C"}.All(fresh.Free), "reset left a membership or added a cooldown");
        Check(fresh.Cooling("D") && !loaded.TryBegin(7) && loaded.Sequence == sequence,
            "reset lost a cooldown, week or sequence");
        Check(fresh.Pending("two") && fresh.Original("two")==null, "invalid election anchor");
        fresh.Settle("one","R",default);
        Check(fresh.All.Length==1 && fresh.Members(fresh.Find("R")).Length==1, "royal reinitialization");
        fresh.Settle("two","C",default);
        Check(!fresh.Pending("two") && fresh.All.Length==2 && fresh.Find("S")==null, "post-election crown");
        Check(loaded.TryBegin(8) && fresh.TryAdmit("one","B","A",null,default,()=>true),
            "ordinary founding blocked after reset");
        Console.WriteLine("PASS validation switch, cross-realm reset, royal succession, cooldown and week preservation");
    }

    static void ConfigurationErrors(string path)
    {
        var original = File.ReadAllText(path);
        void ChangeSection(string section, Action<XElement> change, Action test)
        {
            var data = XElement.Parse(original);
            change(data.Element(section));
            data.Save(path);
            test();
        }
        ChangeSection("PoliticalBlocRules", x => x.Remove(),
            () => Invalid(() => BlocConfiguration.Load(path), "missing section"));
        ChangeSection("ClanPoliticalPower", x => x.Parent.Add(new XElement(x)),
            () => Invalid(() => BlocConfiguration.Load(path), "duplicate section"));
        ChangeSection("BlocExpansion", x => x.Parent.Add(new XElement("Unexpected")),
            () => Invalid(() => BlocConfiguration.Load(path), "unknown section"));
        ChangeSection("PoliticalBlocRules", x => x.Element("Kingdom").SetAttributeValue("MaxBlocs", 6),
            () => Check(BlocConfiguration.Load(path).Limit == 6, "rule reload"));
        ChangeSection("BlocExpansion", x => x.Element("ProjectedPower").SetAttributeValue("SoftThreshold", "NaN"),
            () => Invalid(() => BlocConfiguration.Load(path), "NaN accepted"));
        ChangeSection("ClanPoliticalPower", x =>
        {
            x.Element("Weights").SetAttributeValue("Economy", 40);
            x.Element("Weights").SetAttributeValue("Influence", 40);
        }, () => Check(BlocConfiguration.Load(path).Weights.Influence == 40, "weight reload"));
        ChangeSection("ClanPoliticalPower", x =>
        {
            x.Element("Weights").SetAttributeValue("Economy", 40);
            x.Element("Weights").SetAttributeValue("Office", 10);
        },
            () => Invalid(() => BlocConfiguration.Load(path), "unfinished office accepted"));
        ChangeSection("Curves", x => x.Element("Age").SetAttributeValue("Points", "18:1 18:2"),
            () => Invalid(() => BlocConfiguration.Load(path), "duplicate knot accepted"));
        ChangeSection("ClanDiplomaticAttitude", x => x.Element("Inputs").SetAttributeValue("NeutralMaximum", 100),
            () => Invalid(() => BlocConfiguration.Load(path), "zero diplomatic denominator accepted"));
        ChangeSection("BlocMemberWeight", x => x.Element("Inputs").SetAttributeValue("PowerExponent", "1.1"),
            () => Invalid(() => BlocConfiguration.Load(path), "invalid weight accepted"));
        ChangeSection("BlocAdmissionWillingness", x => x.Element("Inputs").SetAttributeValue("AdmitMinimum", 20),
            () => Check(BlocConfiguration.Load(path).Scores.AdmitMinimum == 20, "threshold reload"));
        ChangeSection("CulturePoliticalDisposition", x => x.Add(new XElement(x.Elements().First())),
            () => Invalid(() => BlocConfiguration.Load(path), "duplicate culture"));
        ChangeSection("ClanBlocRelation", x => x.Element("Inputs").SetAttributeValue("Fake", "Pending"),
            () => Invalid(() => BlocConfiguration.Load(path), "unknown key"));
        Invalid(() => BlocConfiguration.Load(path + ".missing"), "missing input");
        Check(PoliticalBlocDiagnostics.Allowed("K",null,true) && !PoliticalBlocDiagnostics.Allowed("K",null,false)
            && PoliticalBlocDiagnostics.Allowed("K","K",false) && !PoliticalBlocDiagnostics.Allowed("K","X",false), "scope");
    }

    static void Lifecycle()
    {
        var disk = new Memory { IsLoading = true };
        disk.Rows["ModifiedPolitics.PoliticalBloc.Blocs.v1"] = "do not import";
        var data = new BlocLedger();
        data.Sync(disk);
        Check(data.Blocs.Count == 0 && data.TryBegin(4) && !data.TryBegin(4), "first load");
        var s = new PoliticalBlocService(data, Rules);
        s.Settle("k","A",default);
        var old = s.Find("A");
        s.Settle("k","A",default);
        Check(s.All.Length == 1 && s.Members(old).Length == 1, "singleton crown");
        Check(s.TryAdmit("k","A","B",old,default,()=>true), "join crown");
        Check(s.TryAdmit("k","C","D",null,default,()=>true), "found");
        Check(!s.TryAdmit("k","C","B",s.Find("C"),default,()=>true), "duplicate");
        Check(!s.TryAdmit("foreign","A","E",old,default,()=>true) && s.Free("E"), "cross kingdom");
        Check(!s.TryAdmit("k","A","E",old,default,()=>false) && s.Free("E"), "expired consent");
        s.BeginTransition("k","A");
        s.BeginTransition("k","C");
        disk.IsLoading = false;
        data.Sync(disk);
        disk.IsLoading = true;
        data = new BlocLedger();
        data.Sync(disk);
        s = new PoliticalBlocService(data, Rules);
        Check(!s.TryAdmit("k","A","E",s.Find("A"),default,()=>true), "interregnum blocked");
        Check(s.Original("k") == old && !data.TryBegin(4), "restored interregnum");
        s.Settle("k","A",default);
        Check(s.Find("D").LeaderClanId == "C" && s.Find("A") == old, "cancelled election");
        s.BeginTransition("k","A");
        s.Settle("k","C",default);
        Check(s.Find("B") == old && s.Find("C") == s.Find("D"), "leader becomes king");
        s.BeginTransition("k","C");
        s.Settle("k","D",default);
        Check(s.Find("D").LeaderClanId == "D" && s.Find("C") == s.Find("D"), "internal successor");
        s.BeginTransition("k","D");
        s.Settle("k","B",default);
        Check(s.All.Length == 1 && s.Find("A") == null && !s.Cooling("B") && s.Members(s.Find("B")).Length == 3,
            "cross bloc successor");
        s.Withdraw("C","B","HostileBloc");
        Check(s.Cooling("C"), "cooldown starts");
        s.BeginTransition("k","B");
        s.Settle("k","C",default);
        Check(!s.Cooling("C") && s.Find("B") == s.Find("C"), "cooled king");
        s.Remove("C","k","C","Extinct");
        s.Remove("C","k","C","Extinct");
        Check(s.Pending("k") && s.Find("C") == null, "royal vacancy");
        s = new PoliticalBlocService(data, Rules);
        s.Settle("k","X",default);
        Check(s.Find("B")==s.Find("X") && s.Find("D")==s.Find("X"), "saved vacant roster");
        s.Remove("B","k","X","Mercenary");
        s.Remove("D","k","X","Left");
        Check(s.All.Length == 1 && s.Members(s.Find("X")).Length==1, "last partner of king");
        s.TryAdmit("k","L","M",null,default,()=>true);
        s.TryAdmit("k","L","N",s.Find("L"),default,()=>true);
        s.Remove("L","k","X","Extinct");
        Check(s.Free("M") && s.Free("N"), "passive dissolution");
        s.TryAdmit("k","L","M",null,default,()=>true);
        s.Withdraw("M","X","HostileLeader");
        Check(s.Free("L") && s.Cooling("M"), "only initiator cools");
        data.TryBegin(7); s.Expire();
        Check(s.Cooling("M"), "week+3");
        data.TryBegin(8); s.Expire();
        Check(s.Free("M"), "week+4");
        s.BeginTransition("k","X");
        s.Destroy("k"); s.Destroy("k");
        Check(!s.Pending("k") && !s.All.Any(), "destroy twice");
        disk.IsLoading = false;
        data.Sync(disk);
        disk.IsLoading = true;
        var empty = new BlocLedger();
        empty.Sync(disk);
        Check(empty.LastWeek == 8 && empty.Blocs.Count == 0, "empty v2");
        disk.Rows["ModifiedPolitics.PoliticalBloc.Version.v2"] = 3;
        Invalid(()=>new BlocLedger().Sync(disk), "future version");
        disk.Rows.Remove("ModifiedPolitics.PoliticalBloc.Version.v2");
        Invalid(()=>new BlocLedger().Sync(disk), "partial v2");
    }
}
