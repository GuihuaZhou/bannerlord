// Culture decay policy is XML-owned immutable scalar data; native Clan.Influence remains the only resource owner.
using System;
using System.Globalization;
using System.Xml;
using TaleWorlds.CampaignSystem;
using TaleWorlds.ObjectSystem;

namespace ModifiedPolitics.ClanInfluence.Config
{
    public sealed class ClanInfluenceCultureConfig : MBObjectBase
    {
        /// <summary>Resolves the native culture reference before staging scalar policy data; any invalid row fails the whole load.</summary>
        public override void Deserialize(MBObjectManager objectManager, XmlNode node)
        {
            base.Deserialize(objectManager, node);
            var culture = objectManager.ReadObjectReferenceFromXml<CultureObject>("culture", node);
            if (culture == null) throw new InvalidOperationException("MissingInfluenceCultureReference");
            ClanInfluenceConfigManager.Instance.Stage(InfluenceDecayPolicy.Parse(node, culture.StringId));
        }
    }

    internal sealed class InfluenceDecayPolicy
    {
        internal InfluenceDecayPolicy(string culture, double rulerThreshold, double clanThreshold, double coefficient)
        {
            if (string.IsNullOrWhiteSpace(culture)) throw new ArgumentException("MissingInfluenceCulture");
            Validate(rulerThreshold); Validate(clanThreshold); Validate(coefficient);
            CultureId = culture; RulerDecayThreshold = rulerThreshold; ClanDecayThreshold = clanThreshold; DecayCoefficient = coefficient;
        }
        internal string CultureId { get; }
        internal double RulerDecayThreshold { get; }
        internal double ClanDecayThreshold { get; }
        internal double DecayCoefficient { get; }

        /// <summary>Uses the resolved culture reference and invariant positive float-representable parameters, without hidden defaults.</summary>
        internal static InfluenceDecayPolicy Parse(XmlNode node, string resolvedCulture)
        {
            if (node == null || string.IsNullOrWhiteSpace(node.Attributes?["id"]?.Value) ||
                node.Attributes?["culture"]?.Value != "Culture." + resolvedCulture)
                throw new ArgumentException("InvalidInfluenceCultureEntry");
            double Read(string name)
            {
                if (!double.TryParse(node.Attributes?[name]?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                    throw new ArgumentException("InvalidInfluenceParameter: " + name);
                Validate(value);
                return value;
            }
            return new InfluenceDecayPolicy(resolvedCulture, Read("rulerDecayThreshold"), Read("clanDecayThreshold"), Read("decayCoefficient"));
        }

        /// <summary>Rejects invalid XML values before publication, including positive doubles that would underflow or overflow native float.</summary>
        internal static void Validate(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0 || value > float.MaxValue || (float)value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value), "InfluenceParameterMustBePositiveFiniteFloat");
        }
    }
}
