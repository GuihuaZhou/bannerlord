// XML is the only balance source. These immutable process settings contain no campaign references.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace ModifiedPolitics.PoliticalBloc.Config
{
    internal enum CulturalLevel { VeryLow, Low, BelowAverage, Neutral, AboveAverage, High, VeryHigh, Extreme }

    internal sealed class PowerWeights
    {
        internal readonly double Economy, Influence, Adults, Wealth, Office;

        /// <summary>Only active dimensions may receive a nonzero weight.</summary>
        internal PowerWeights(double economy, double influence, double adults, double wealth, double office)
        {
            Economy = economy;
            Influence = influence;
            Adults = adults;
            Wealth = wealth;
            Office = office;
            if (Office != 0)
                throw new InvalidDataException(BlocConfiguration.FileName + ": ClanPoliticalPower.Office must remain zero");
            if (Math.Abs(economy + influence + adults + wealth + office - 100) > 1e-8)
                throw new InvalidDataException(BlocConfiguration.FileName + ": ClanPoliticalPower.Weights must total 100");
        }
    }

    internal sealed class BlocConfiguration
    {
        internal const string FileName = "political_bloc.xml";
        private static readonly Lazy<XElement> Document = new Lazy<XElement>(() => ReadDocument(FilePath()));
        private static readonly Lazy<PowerWeights> SharedPower = new Lazy<PowerWeights>(() => ReadPower(Document.Value));
        private static readonly Lazy<BlocConfiguration> SharedRules =
            new Lazy<BlocConfiguration>(() => Parse(Document.Value, Power));
        internal static BlocConfiguration Current => SharedRules.Value;
        internal PowerWeights Weights { get; private set; }
        internal static PowerWeights Power => SharedPower.Value;
        internal int Limit { get; private set; }
        internal int Tier { get; private set; }
        internal double Influence { get; private set; }
        internal int Cooldown { get; private set; }
        internal bool DissolveAllBlocsOnStartup { get; private set; }
        internal int? EnemyOverride { get; private set; }
        internal BlocScoring Scores { get; private set; }
        internal double SoftThreshold { get; private set; }
        private readonly Dictionary<string, Dictionary<string, CulturalLevel>> _cultures =
            new Dictionary<string, Dictionary<string, CulturalLevel>>(StringComparer.Ordinal);
        private BlocConfiguration() { }

        /// <summary>Use the module root on Bannerlord and the copied output on standalone test hosts.</summary>
        internal static string FilePath()
        {
            var bin = Path.GetDirectoryName(typeof(BlocConfiguration).Assembly.Location);
            string root = string.Equals(Path.GetFileName(Path.GetDirectoryName(bin)), "bin",
                StringComparison.OrdinalIgnoreCase) ? Path.GetFullPath(Path.Combine(bin, "..", "..")) : bin;
            return Path.Combine(root, "ModuleData", FileName);
        }

        /// <summary>Unknown cultures inherit the explicit neutral profile from XML.</summary>
        internal CulturalLevel Culture(string id, string attribute) =>
            (_cultures.TryGetValue(id ?? "", out var row) ? row : _cultures["default"])[attribute];

        private static void Check(bool ok, string section, string field)
        {
            if (!ok) throw new InvalidDataException(FileName + ": " + section + "." + field);
        }

        private static XElement ReadDocument(string path)
        {
            XElement document;
            try { document = XElement.Load(path); }
            catch (Exception ex) { throw new InvalidDataException(FileName + ": " + ex.Message, ex); }
            Check(document.Name == "PoliticalBloc" && !document.HasAttributes, "PoliticalBloc", "root");
            Check(document.Nodes().OfType<XText>().All(t => string.IsNullOrWhiteSpace(t.Value)),
                "PoliticalBloc", "unexpected text");
            return document;
        }

        private static XElement Section(XElement document, string name, params string[] children)
        {
            Check(document.Elements(name).Count() == 1, name, "expected exactly one section");
            var root = document.Element(name);
            Check(!root.HasAttributes, name, "unexpected attributes");
            Check(root.Nodes().OfType<XText>().All(t => string.IsNullOrWhiteSpace(t.Value)), name, "unexpected text");
            foreach (var node in root.Elements())
                Check(children.Any(child => node.Name == child), name, node.Name.ToString());
            if (name != "CulturePoliticalDisposition")
                foreach (string child in children) Check(root.Elements(child).Count() == 1, name, child);
            return root;
        }

        private static XElement Fields(XElement node, string keys)
        {
            string name = node.Parent.Name.LocalName;
            string[] required = keys.Split(' ');
            foreach (string key in required)
                Check(!string.IsNullOrWhiteSpace((string)node.Attribute(key)), name, node.Name + "." + key);
            foreach (var a in node.Attributes())
                Check(required.Any(key => a.Name == key), name, a.Name.ToString());
            Check(!node.HasElements && string.IsNullOrWhiteSpace(node.Value), name, node.Name.LocalName);
            return node;
        }

        private static double Number(XElement node, string key, double min, double max)
        {
            Check(double.TryParse((string)node.Attribute(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var n)
                && n >= min && n <= max, node.Parent.Name.LocalName, key);
            return n;
        }

        private static int Integer(XElement node, string key, int min)
        {
            Check(int.TryParse((string)Fields(node, key).Attribute(key), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var n) && n >= min, node.Parent.Name.LocalName, key);
            return n;
        }

        /// <summary>Shared fief calculations read only the power section of the same document.</summary>
        private static PowerWeights ReadPower(XElement document)
        {
            var w = Fields(Section(document, "ClanPoliticalPower", "Weights").Element("Weights"),
                "Economy Influence Adults Wealth Office");
            return new PowerWeights(Number(w, "Economy", 0, 100), Number(w, "Influence", 0, 100),
                Number(w, "Adults", 0, 100), Number(w, "Wealth", 0, 100), Number(w, "Office", 0, 100));
        }

        /// <summary>Validate an isolated configuration without changing the shared campaign data.</summary>
        internal static BlocConfiguration Load(string path)
        {
            var document = ReadDocument(path);
            return Parse(document, ReadPower(document));
        }

        private static BlocConfiguration Parse(XElement document, PowerWeights weights)
        {
            var known = new HashSet<XName> { "ClanPoliticalPower" };
            XElement Read(string name, params string[] children)
            {
                known.Add(name);
                return Section(document, name, children);
            }

            var r = Read("PoliticalBlocRules", "Kingdom", "Founding", "Withdrawal", "Hostility");
            var f = Fields(r.Element("Founding"), "MinimumTier InfluenceExclusive");
            var c = new BlocConfiguration
            {
                Weights = weights,
                Limit = Integer(r.Element("Kingdom"), "MaxBlocs", 1),
                Cooldown = Integer(r.Element("Withdrawal"), "CooldownWeeks", 0),
                Tier = (int)Number(f, "MinimumTier", 0, int.MaxValue),
                Influence = Number(f, "InfluenceExclusive", 0, float.MaxValue),
                SoftThreshold = Number(Fields(Read("BlocExpansion", "ProjectedPower").Element("ProjectedPower"),
                    "SoftThreshold"), "SoftThreshold", 0, 1)
            };
            Check(c.Tier == Number(f, "MinimumTier", 0, int.MaxValue), "PoliticalBlocRules", "MinimumTier");
            // An older configuration must never opt into a destructive validation run implicitly.
            if (document.Element("Validation") != null)
            {
                var startup = Fields(Read("Validation", "Startup").Element("Startup"), "DissolveAllBlocs");
                Check(bool.TryParse((string)startup.Attribute("DissolveAllBlocs"), out bool enabled),
                    "Validation", "Startup.DissolveAllBlocs");
                c.DissolveAllBlocsOnStartup = enabled;
            }
            var h = Fields(r.Element("Hostility"), "Source");
            if ((string)h.Attribute("Source") != "NativeMinNeutralRelationLimit")
            {
                c.EnemyOverride = Integer(h, "Source", -100);
                Check(c.EnemyOverride <= 100, "PoliticalBlocRules", "Hostility.Source");
            }

            const string cultures = "CulturePoliticalDisposition";
            foreach (var node in Read(cultures, "Culture").Elements())
            {
                Fields(node, "Id Centralization WarPropensity Kinship NobleAutonomy MilitaryPrestige " +
                    "OfficeImportance LandImportance WealthImportance CulturalExclusivity HomelandAttachment");
                var id = (string)node.Attribute("Id");
                Check(!c._cultures.ContainsKey(id) && id == id.Trim(), cultures, "Id " + id);
                var row = new Dictionary<string, CulturalLevel>();
                foreach (var a in node.Attributes().Where(a => a.Name != "Id"))
                {
                    Check(Enum.TryParse(a.Value, out CulturalLevel level) && level.ToString() == a.Value &&
                        Enum.IsDefined(typeof(CulturalLevel), level) && (id != "default" || level == CulturalLevel.Neutral),
                        cultures, id + "." + a.Name);
                    row.Add(a.Name.LocalName, level);
                }
                c._cultures.Add(id, row);
            }
            foreach (string key in "default empire vlandia aserai khuzait sturgia battania nord".Split(' '))
                Check(c._cultures.ContainsKey(key), cultures, key);

            var curves = Read("Curves", "Age", "Position", "Ideology", "ExpansionFactor", "BorderStrength", "Pay", "Receive", "Distance",
                "JoinEnemies", "JoinFriends", "JoinConflict", "AdmitEnemies", "AdmitFriends", "AdmitConflict",
                "JoinDiplomacy", "AdmitDiplomacy", "JoinSame", "JoinForeign", "AdmitSame", "AdmitForeign");
            c.Scores = new BlocScoring(
                (name, keys) => Fields(Read(name, "Inputs").Element("Inputs"), keys), Number,
                name => new ScoreCurve(Fields(curves.Element(name), "Points")));
            Check(!c.EnemyOverride.HasValue || c.EnemyOverride.Value < c.Scores.FriendAbove, "ClanBlocRelation", "FriendAbove");
            Check(c.SoftThreshold > 50 * c.Scores.ThresholdShift && c.SoftThreshold < 1 - 50 * c.Scores.ThresholdShift,
                "BlocExpansion", "SoftThreshold must keep the adjusted threshold inside 0..1");
            foreach (var section in document.Elements())
                Check(known.Contains(section.Name), "PoliticalBloc", "unknown section " + section.Name);
            return c;
        }
    }
}
