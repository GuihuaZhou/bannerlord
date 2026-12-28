// Immutable scoring inputs. The sole source is the same module XML used by the shared power snapshot.
using System;
using System.Globalization;
using System.IO;
using System.Xml.Linq;

namespace ModifiedPolitics.PoliticalBloc.Config
{
    internal sealed class ScoreCurve
    {
        private readonly double[] _x, _y;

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
        internal readonly double PowerExponent, LeaderMultiplier, RoyalLeaderMultiplier, Resistance, FriendAbove;
        internal readonly double NeutralMinimum, NeutralMaximum, ConsensusMultiplier;
        internal readonly double Independence, SeekBase, Weakness, Satisfaction, Land, Autonomy, FoundAmbition, FoundPosition, FoundAutonomy;
        internal readonly double JoinMinimum, BlocPower, LeaderPower, LeaderAbility, FullSkill, Leadership, Charm, Tactics, Steward, JoinKinship, RoyalBonus;
        internal readonly double AdmitMinimum, AdmitKinship, IndependentShare, Adults, Conflict, Threat, ThresholdShift;
        internal readonly ScoreCurve Age, Position, Ideology, ExpansionFactor, BorderStrength, Pay, Receive, Distance;
        internal readonly ScoreCurve JoinEnemies, JoinFriends, JoinConflict, AdmitEnemies, AdmitFriends, AdmitConflict;
        internal readonly ScoreCurve JoinDiplomacy, AdmitDiplomacy, JoinSame, JoinForeign, AdmitSame, AdmitForeign;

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

            row = inputs("ClanDiplomaticAttitude", "Exposure Expansion Military OtherWars Calculation Alliance Trade WarCulture Bravery Mercy NeutralMinimum NeutralMaximum ConsensusMultiplier");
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

            NeutralMinimum = number(row, "NeutralMinimum", -99, 0);
            NeutralMaximum = number(row, "NeutralMaximum", 0, 99);
            ConsensusMultiplier = number(row, "ConsensusMultiplier", 0, 1);
            row = inputs("BlocMemberWeight", "PowerExponent LeaderMultiplier RoyalLeaderMultiplier");
            PowerExponent = number(row, "PowerExponent", .01, 1);
            LeaderMultiplier = number(row, "LeaderMultiplier", .01, 100);
            RoyalLeaderMultiplier = number(row, "RoyalLeaderMultiplier", .01, 100);
            row = inputs("ClanBlocRelation", "Resistance FriendAbove");
            Resistance = number(row, "Resistance", 0, 1);
            FriendAbove = number(row, "FriendAbove", 0, 100);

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

            row = inputs("BlocJoinWillingness", "JoinMinimum BlocPower LeaderPower LeaderAbility FullSkill Leadership Charm Tactics Steward JoinKinship RoyalBonus");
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
            RoyalBonus = number(row, "RoyalBonus", -100, 100);

            row = inputs("BlocAdmissionWillingness", "AdmitMinimum AdmitKinship IndependentShare Adults Conflict Threat ThresholdShift");
            AdmitMinimum = number(row, "AdmitMinimum", -100, 100);
            AdmitKinship = number(row, "AdmitKinship", -100, 100);
            IndependentShare = number(row, "IndependentShare", -100, 100);
            Adults = number(row, "Adults", -100, 100);
            Conflict = number(row, "Conflict", -100, 100);
            Threat = number(row, "Threat", -100, 100);
            ThresholdShift = number(row, "ThresholdShift", 0, 0.01);
            Age = curve("Age");
            Position = curve("Position");
            Ideology = curve("Ideology");
            ExpansionFactor = curve("ExpansionFactor");
            BorderStrength = curve("BorderStrength");
            Pay = curve("Pay");
            Receive = curve("Receive");
            Distance = curve("Distance");
            JoinEnemies = curve("JoinEnemies");
            JoinFriends = curve("JoinFriends");
            JoinConflict = curve("JoinConflict");
            AdmitEnemies = curve("AdmitEnemies");
            AdmitFriends = curve("AdmitFriends");
            AdmitConflict = curve("AdmitConflict");
            JoinDiplomacy = curve("JoinDiplomacy");
            AdmitDiplomacy = curve("AdmitDiplomacy");
            JoinSame = curve("JoinSame");
            JoinForeign = curve("JoinForeign");
            AdmitSame = curve("AdmitSame");
            AdmitForeign = curve("AdmitForeign");
            if (Math.Abs(Leadership + Charm + Tactics + Steward - 1) > 1e-8)
                throw new InvalidDataException(BlocConfiguration.FileName + ": leader skill weights");
        }
    }
}
