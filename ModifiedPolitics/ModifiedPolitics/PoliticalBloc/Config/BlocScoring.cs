// Immutable scoring inputs. The sole source is the same module XML used by the shared power snapshot.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace ModifiedPolitics.PoliticalBloc.Config
{
    internal sealed class ScoreCurve
    {
        private readonly double[] _x, _y;
        internal double Maximum { get; }

        /// <summary>Reject empty, non-finite and unordered points before any weekly decisions run.</summary>
        internal ScoreCurve(XElement node)
        {
            string[] points = ((string)node.Attribute("Points")).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            var error = new InvalidDataException(BlocConfiguration.FileName + ": Curves." + node.Name);
            if (points.Length < 2) throw error;
            _x = new double[points.Length];
            _y = new double[points.Length];
            bool Parse(string s, out double x) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                && !double.IsNaN(x) && !double.IsInfinity(x);
            for (int i = 0; i < points.Length; i++)
            {
                var pair = points[i].Split(':');
                if (pair.Length != 2 || !Parse(pair[0], out _x[i]) || !Parse(pair[1], out _y[i]) ||
                    (i > 0 && _x[i] <= _x[i - 1])) throw error;
            }
            Maximum = _y.Max();
        }

        /// <summary>Interpolate linearly and hold the nearest endpoint outside the table.</summary>
        internal double At(double value)
        {
            if (value <= _x[0]) return _y[0];
            for (int i = 1; i < _x.Length; i++)
                if (value <= _x[i])
                    return _y[i - 1] + (value - _x[i - 1]) * (_y[i] - _y[i - 1]) / (_x[i] - _x[i - 1]);
            return _y[_y.Length - 1];
        }
    }

    internal sealed class BlocScoring
    {
        internal readonly double Authoritarian, Oligarchic, Egalitarian, Centralization;
        internal readonly double KinshipStep;
        internal readonly double BaseAmbition, Calculating, Valor;
        internal readonly double Exposure, Expansion, Military, OtherWars, Calculation, Alliance, Trade, WarCulture, Bravery, Mercy;
        internal readonly double LeaderWeight, RoyalWeight, MemberPower, Resistance, SameCulture, ForeignCulture;
        internal readonly double Independence, SeekBase, Weakness, Satisfaction, Land, Autonomy, FoundAmbition, FoundPosition, FoundAutonomy;
        internal readonly double JoinMinimum, BlocPower, LeaderPower, LeaderAbility, FullSkill, Leadership, Charm, Tactics, Steward, JoinKinship, JoinDiplomacy, RoyalBonus;
        internal readonly double AdmitMinimum, AdmitKinship, IndependentShare, Adults, Conflict, AdmitEnemies, AdmitDiplomacy, Threat, ThresholdShift;
        internal readonly ScoreCurve Age, Position, Ideology, ExpansionFactor, Enemies, BorderStrength, Pay, Receive, Distance, Exclusivity;

        /// <summary>Bind required XML keys explicitly. No embedded fallback scores.</summary>
        internal BlocScoring(Func<string, string, XElement> inputs, Func<XElement, string, double, double, double> number,
            Func<string, ScoreCurve> curve)
        {
            var row = inputs("ClanPoliticalIdeology", "Authoritarian Oligarchic Egalitarian Centralization");
            Authoritarian = number(row, "Authoritarian", -100, 100);
            Oligarchic = number(row, "Oligarchic", -100, 100);
            Egalitarian = number(row, "Egalitarian", -100, 100);
            Centralization = number(row, "Centralization", -100, 100);

            row = inputs("ClanKinship", "KinshipStep");
            KinshipStep = number(row, "KinshipStep", -100, 100);

            row = inputs("HeroPoliticalAmbition", "BaseAmbition Calculating Valor");
            BaseAmbition = number(row, "BaseAmbition", -100, 100);
            Calculating = number(row, "Calculating", -100, 100);
            Valor = number(row, "Valor", -100, 100);

            row = inputs("ClanDiplomaticAttitude", "Exposure Expansion Military OtherWars Calculation Alliance Trade WarCulture Bravery Mercy");
            Exposure = number(row, "Exposure", -100, 100);
            Expansion = number(row, "Expansion", -100, 100);
            Military = number(row, "Military", -100, 100);
            OtherWars = number(row, "OtherWars", 0, 1);
            Calculation = number(row, "Calculation", -100, 100);
            Alliance = number(row, "Alliance", -100, 100);
            Trade = number(row, "Trade", -100, 100);
            WarCulture = number(row, "WarCulture", -100, 100);
            Bravery = number(row, "Bravery", -100, 100);
            Mercy = number(row, "Mercy", -100, 100);

            row = inputs("ClanBlocRelation", "LeaderWeight RoyalWeight MemberPower Resistance SameCulture ForeignCulture");
            LeaderWeight = number(row, "LeaderWeight", 0, 1);
            RoyalWeight = number(row, "RoyalWeight", 0, 1);
            MemberPower = number(row, "MemberPower", 0, 1);
            Resistance = number(row, "Resistance", 0, 1);
            SameCulture = number(row, "SameCulture", -100, 100);
            ForeignCulture = number(row, "ForeignCulture", -100, 100);

            row = inputs("ClanPoliticalWillingness", "Independence SeekBase Weakness Satisfaction Land Autonomy FoundAmbition FoundPosition FoundAutonomy");
            Independence = number(row, "Independence", -100, 100);
            SeekBase = number(row, "SeekBase", -100, 100);
            Weakness = number(row, "Weakness", -100, 100);
            Satisfaction = number(row, "Satisfaction", -100, 100);
            Land = number(row, "Land", -100, 100);
            Autonomy = number(row, "Autonomy", -100, 100);
            FoundAmbition = number(row, "FoundAmbition", -100, 100);
            FoundPosition = number(row, "FoundPosition", -100, 100);
            FoundAutonomy = number(row, "FoundAutonomy", -100, 100);

            row = inputs("BlocJoinWillingness", "JoinMinimum BlocPower LeaderPower LeaderAbility FullSkill Leadership Charm Tactics Steward JoinKinship JoinDiplomacy RoyalBonus");
            JoinMinimum = number(row, "JoinMinimum", -100, 100);
            BlocPower = number(row, "BlocPower", -100, 100);
            LeaderPower = number(row, "LeaderPower", -100, 100);
            LeaderAbility = number(row, "LeaderAbility", -100, 100);
            FullSkill = number(row, "FullSkill", 1, 10000);
            Leadership = number(row, "Leadership", 0, 1);
            Charm = number(row, "Charm", 0, 1);
            Tactics = number(row, "Tactics", 0, 1);
            Steward = number(row, "Steward", 0, 1);
            JoinKinship = number(row, "JoinKinship", -100, 100);
            JoinDiplomacy = number(row, "JoinDiplomacy", -100, 100);
            RoyalBonus = number(row, "RoyalBonus", -100, 100);

            row = inputs("BlocAdmissionWillingness", "AdmitMinimum AdmitKinship IndependentShare Adults Conflict AdmitEnemies AdmitDiplomacy Threat ThresholdShift");
            AdmitMinimum = number(row, "AdmitMinimum", -100, 100);
            AdmitKinship = number(row, "AdmitKinship", -100, 100);
            IndependentShare = number(row, "IndependentShare", -100, 100);
            Adults = number(row, "Adults", -100, 100);
            Conflict = number(row, "Conflict", -100, 100);
            AdmitEnemies = number(row, "AdmitEnemies", -100, 100);
            AdmitDiplomacy = number(row, "AdmitDiplomacy", -100, 100);
            Threat = number(row, "Threat", -100, 100);
            ThresholdShift = number(row, "ThresholdShift", 0, 0.01);
            Age = curve("Age");
            Position = curve("Position");
            Ideology = curve("Ideology");
            ExpansionFactor = curve("ExpansionFactor");
            Enemies = curve("Enemies");
            BorderStrength = curve("BorderStrength");
            Pay = curve("Pay");
            Receive = curve("Receive");
            Distance = curve("Distance");
            Exclusivity = curve("Exclusivity");
            if (Enemies.Maximum <= 0 || Math.Abs(Leadership + Charm + Tactics + Steward - 1) > 1e-8)
                throw new InvalidDataException(BlocConfiguration.FileName + ": Enemies or leader skill weights");
        }
    }
}
