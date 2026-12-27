// Offline scenario study. Only simulation inputs are synthetic; the module owns roster transitions.
using System;
using System.Runtime.CompilerServices;
using ModifiedPolitics.ClanCooperation.Models;
using TaleWorlds.CampaignSystem;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Xml.Linq;
using ModifiedPolitics.PoliticalBloc.Config;
using ModifiedPolitics.PoliticalBloc.Coordinators;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Persistence;
using ModifiedPolitics.PoliticalBloc.Services;
using C = ModifiedPolitics.PoliticalBloc.Domain.ClanObservation;

internal sealed class PhaseThreeReplay
{
    static readonly string output = Directory.CreateTempSubdirectory("BlocReplay-").FullName;
    static readonly BlocConfiguration Rules = BlocConfiguration.Current;
    static readonly string[] Cultures = "empire vlandia aserai khuzait sturgia battania nord".Split(' ');
    static BlocConfiguration Variant(string name, string key, double number)
    {
        var doc = XElement.Load(BlocConfiguration.FilePath());
        doc.Element(name).Element("Inputs").SetAttributeValue(key, number);
        string path = Path.Combine(output, name + ".xml");
        doc.Save(path);
        return BlocConfiguration.Load(path);
    }
    static readonly BlocConfiguration oldThreat = Variant("BlocAdmissionWillingness", "Threat", .5);
    static readonly BlocConfiguration noBonus = Variant("BlocJoinWillingness", "RoyalBonus", 0);
    static string[][] rows;
    static XElement[] heroes;
    static int Trait(XElement h, string t) => (int?)h.Descendants("Trait").FirstOrDefault(x => (string)x.Attribute("id") == t)?.Attribute("value") ?? 0;
    RealmObservation realm = new() { Kingdom = "K", Ruler = "0", Enemy = -50 };
    BlocLedger ledger = new();
    PoliticalBlocService store;
    C[] clans;
    readonly Dictionary<C, Clan> keys = new();
    int seed, election, week;
    string mode, culture;
    int[,] ties;
    double[] inf;
    double[,] exp;
    int n;
    int firstBranch, secondBranch;
    HashSet<string> exited = new();
    int lastForced = -1;
    string forcedId;
    static int Id(C a) => int.Parse(a.Id);
    int Rel(string x, string y) => ties[int.Parse(x), int.Parse(y)];
    public PhaseThreeReplay(int e, int s, string c, string m)
    {
        culture = c;
        mode = m;
        seed = s;
        election = e;
        var rng = new Random(8000 + e * 100 + s);
        var subset = rows.Where(x => x[0] == e.ToString()).OrderByDescending(x => x[1]).ToArray();
        if (e >= 4)
        {
            int big = e == 4 ? 4 : e == 5 ? 6 : 8;
            subset = Enumerable.Range(0, 18).Select(i => new[] { "0", i == 0 ? "1" : "0", i < big ? "950" : i % 2 == 0 ? "120" : "0", i < big ? "3" : i % 2 == 0 ? "1" : "0", i < big ? "950" : "120", i < big ? "1" : "0", "0", i < big ? "8" : "4" }).ToArray();
        }
        n = subset.Length;
        ties = new int[n, n];
        exp = new double[n, 5];
        inf = new double[n];
        for (int i = 0; i < n; i++)
        {
            var row = subset[i];
            var h = heroes[rng.Next(heroes.Length)];
            var a = new C
            {
                Id = i.ToString(),
                Tier = 3,
                Gold = rng.Next(10000, 200001),
                Culture = i == 8 || i == 9 ? Cultures[(Array.IndexOf(Cultures, c) + i - 7) % 7] : c,
                Economy = double.Parse(row[2]),
                Holdings = int.Parse(row[3]),
                Influence = double.Parse(row[4]),
                Calculating = int.Parse(row[5]),
                Adults = int.Parse(row[7]),
                Valor = Trait(h, "Valor"),
                Mercy = Trait(h, "Mercy"),
                Authoritarian = Trait(h, "Authoritarian"),
                Oligarchic = Trait(h, "Oligarchic"),
                Egalitarian = Trait(h, "Egalitarian"),
                Age = (int)h.Attribute("age"),
                Leadership = rng.Next(60, 241),
                Charm = rng.Next(60, 241),
                Steward = rng.Next(60, 241),
                Tactics = rng.Next(60, 241)
            };
            keys.Add(a, (Clan)RuntimeHelpers.GetUninitializedObject(typeof(Clan)));
            realm.Clans.Add(a.Id, a);
            inf[i] = a.Influence;
            for (int j = 0; j < i; j++)
            {
                var p = rng.Next(10);
                ties[i, j] = ties[j, i] = p == 0 ? rng.Next(-90, -50) : p < 3 ? rng.Next(-39, 0) : rng.Next(0, 51);
            }
            if (a.Holdings > 0)
            {
                int j = rng.Next(5);
                exp[i, j] = rng.Next(1, 11) / 10d;
                exp[i, (j + 1) % 5] = (1 - exp[i, j]) * .4;
            }
        }
        firstBranch = s % 2 == 0 ? 1 : -1;
        secondBranch = n - 1;
        clans = realm.Clans.Values.ToArray();
        realm.Relation = (a, b) => Rel(a, b);
        realm.LineageDistance = (a, b) => (int.Parse(a) == firstBranch && int.Parse(b) == secondBranch || int.Parse(b) == firstBranch && int.Parse(a) == secondBranch) ? 1 : null;
        store = new PoliticalBlocService(ledger, mode == "oldThreat" ? oldThreat : mode == "noRoyalBonus" ? noBonus : Rules);
        store.Settle("K", "0", default);
        store.Drain();
    }
    void Inputs()
    {
        bool changing = mode != "fixed";
        int epoch = changing ? week / 10 : 0;
        var rng = new Random(42100 + seed * 100 + epoch);
        if (changing && week > 0 && week % 5 == 0)
        {
            var r = new Random(903000 + seed * 100 + week);
            for (int i = 1; i < n; i++) for (int j = 0; j < i; j++) ties[i, j] = ties[j, i] = Math.Clamp(ties[i, j] + r.Next(-15, 16), -100, 100);
        }
        foreach (var a in clans)
        {
            a.Influence = inf[Id(a)] + (mode == "growth" ? week * 8 : 0);
            if (changing && week > 0 && week % 12 == 0) a.Age++;
        }
        // The uninitialized game objects only provide dictionary keys. Use the real current-power calculation.
        var power = new ClanPoliticalPowerSnapshot(clans.ToDictionary(a => keys[a],
          a => ClanPoliticalPower.FromInputs(a.Economy, a.Influence, a.Adults, a.Holdings, a.Gold, 0)), 0);
        double total = keys.Values.Sum(k => power.Share(k));
        foreach (var a in clans) a.Power = 100 * power.Share(keys[a]) / total;
        PoliticalInputs.Prepare(realm);
        if (Math.Abs(clans.Sum(a => a.Power) - 100) > 1e-7) throw new Exception("invalid share");
        for (int j = 0; j < 5; j++)
        {
            double us = 100 + .3 * rng.Next(0, 181), them = rng.Next(40, 201) + .3 * rng.Next(0, 181), valueRatio = rng.Next(25, 251) / 100d;
            int treaty = rng.Next(8);
            int tribute = rng.Next(-2, 3) * 1000;
            var facts = new DiplomaticContext
            {
                DomesticStrength = us,
                ForeignStrength = them,
                DomesticValue = 1,
                ForeignValue = valueRatio,
                Trading = treaty == 1,
                Allied = treaty == 0,
                Tribute = tribute
            };
            foreach (var a in clans) a.Attitudes[j.ToString()] = ClanDiplomaticAttitudeModel.Evaluate(a, facts, exp[Id(a), j], store.Rules);
        }
    }
    static int tests;
    public void Run(StreamWriter file)
    {
        var policies = BlocPolicies.Campaign();
        for (week = 0; week < 60; week++)
        {
            if (!ledger.TryBegin(week)) throw new Exception("week");
            store.Expire();
            Inputs();
            if (mode == "break" && week == 20)
            {
                var b = store.All.FirstOrDefault(x => x.LeaderClanId != "0") ?? store.Find("0");
                forcedId = store.Members(b).FirstOrDefault(id => id != b.LeaderClanId);
                if (forcedId != null)
                {
                    int i = int.Parse(forcedId), j = int.Parse(b.LeaderClanId);
                    ties[i, j] = ties[j, i] = -51;
                    lastForced = week;
                }
            }
            int founders = 0, seek = 0, offers = 0, invites = 0, pass = 0, eval = 0, vo = 0, eligible = 0, rejected = 0;
            eligible = clans.Count(a => store.Free(a.Id) && PoliticalBlocEligibilityModel.Founder(a, store.Rules, store.HasRoom("K")));
            void Trace(string stage, string id, string tgt, BlocDecisionResult r)
            {
                if (stage == "Intent")
                {
                    if (r.Intent == Intention.FoundBloc) founders++;
                    if (r.Intent == Intention.SeekMembership) seek++;
                }
                if (stage == "Invite")
                {
                    invites++;
                    if (r.IsWilling) offers++;
                }
                if (stage == "Join" && store.Find(tgt) == null)
                {
                    eval++;
                    if (r.IsWilling) pass++;
                }
                if (stage == "Confirm" && !r.IsWilling) rejected++;
                if (stage == "Confirm" && r.IsWilling && tgt == "0") vo++;
            }
            int shuffle = 0;
            new BlocWeeklyEngine(realm, store, policies, ids => new Random(seed * 100000 + week * 10 + ++shuffle).Shuffle(ids), Trace).Run(default);
            var changes = store.Drain();
            int exits = changes.Count(x => x.Kind == Change.Withdrew);
            int returns = changes.Count(x => (x.Kind == Change.Joined || x.Kind == Change.Founded) && (exited.Contains(x.Clan) || x.Kind == Change.Founded && exited.Contains(x.Leader)));
            foreach (var row in changes.Where(x => x.Kind == Change.Withdrew)) exited.Add(row.Clan);
            if (lastForced >= 0 && week >= 20 && week <= 23 && (!store.Cooling(forcedId) || store.Find(forcedId) != null)) throw new Exception("cooldown");
            if (lastForced >= 0 && week == 24 && store.Cooling(forcedId)) throw new Exception("not expired");
            var royal = store.Find("0");
            var group = store.Members(royal);
            int independent = clans.Count(a => store.Find(a.Id) == null);
            if (store.All.Length > 4 || royal.LeaderClanId != "0" || store.All.Any(x => x != royal && store.Members(x).Length < 2)
              || ledger.Members.Select(x => x.ClanId).Distinct().Count() != ledger.Members.Count || ledger.Members.Any(x => store.Cooling(x.ClanId)) ||
              independent + ledger.Members.Count != n || shuffle != 2 || offers != eval) throw new Exception("invariant");
            tests++;
            var fields = new object[]{mode,election,culture,seed,week+1,eligible,founders,seek,invites,offers,pass,vo,rejected,
       changes.Count(x=>x.Kind==Change.Founded),changes.Count(x=>x.Kind==Change.Dissolved),exits,returns,store.All.Length-1,
       group.Length,group.Sum(id=>realm.Clans[id].Power).ToString("F4"),independent,lastForced==week?1:0,
       string.Join("|",store.All.Select(b=>string.Join("-",store.Members(b))))};
            file.WriteLine(string.Join(",", fields));
        }
    }
    /// <summary>Run optional historical and pressure scenarios with an explicitly supplied native character file.</summary>
    internal static void Verify(string fixture, string heroFile)
    {
        rows = File.ReadAllLines(fixture).Skip(1).Select(x => x.Split(',')).ToArray();
        heroes = XElement.Load(heroFile).Elements("NPCCharacter").Where(x => (int?)x.Attribute("age") >= 18).ToArray();
        Console.WriteLine("Trace directory " + output);
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        using var file = new StreamWriter(Path.Combine(output, "trace.csv"));
        file.WriteLine("scenario,election,culture,seed,week,eligible,founders,seek,examined,invited,response,royalAdmits,declined,formed,dissolved,exits,returns,ordinary,royalSize,royalPower,independent,forced,roster");
        foreach (var mode in new[] { "fixed", "drift", "growth", "break", "oldThreat", "noRoyalBonus" })
        foreach (int e in Enumerable.Range(1, 6))
        {
            if (e > 3 && mode != "drift" && mode != "noRoyalBonus" && mode != "oldThreat") continue;
            foreach (var culture in Cultures)
                for (int s = 1; s <= 12; s++)
                    new PhaseThreeReplay(e, s, culture, mode).Run(file);
        }
        if (tests != 136080) throw new Exception("missing scenarios");
        Console.WriteLine("PASS " + tests + " realm-weeks; adult character profiles " + heroes.Length);
    }
}
