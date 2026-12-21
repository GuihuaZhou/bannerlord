// War-disposition configuration owns validated XML parameters; existing event values remain unchanged.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using ModifiedPolitics.Models.WarDisposition.Events;
using TaleWorlds.ObjectSystem;

namespace ModifiedPolitics.WarDisposition.Config
{
    public sealed class WarDispositionConfig : MBObjectBase
    {
        private readonly Dictionary<WarDispositionEventType, float> _eventBaseValues =
            new Dictionary<WarDispositionEventType, float>();

        public float DecisionNativeHalfSaturation { get; private set; } = 200f;
        public float DecisionParticipationThreshold { get; private set; } = 50f;
        public float DecisionSupportScale { get; private set; } = 2f;
        public float DecisionNativeWeight { get; private set; } = 30f;

        public float WarWearinessRate { get; private set; }
        public float WarWearinessTimeMaxBonus { get; private set; }
        public float WarWearinessTimeHalfSaturationDays { get; private set; }
        public float WarWearinessEnemyMaxBonus { get; private set; }
        public float WarWearinessEnemyHalfSaturationCount { get; private set; }

        public override void Deserialize(MBObjectManager objectManager, XmlNode node)
        {
            base.Deserialize(objectManager, node);
            _eventBaseValues.Clear();

            foreach (XmlNode eventNode in Required(node, "Events").SelectNodes("Event"))
            {
                string typeName = RequiredAttribute(eventNode, "type");
                if (!Enum.TryParse(typeName, false, out WarDispositionEventType eventType))
                    throw Error(eventNode, "unknown event type '" + typeName + "'");
                if (_eventBaseValues.ContainsKey(eventType))
                    throw Error(eventNode, "duplicate event type '" + typeName + "'");

                _eventBaseValues.Add(eventType, Number(eventNode, "baseValue"));
            }

            RequireConfiguredEvents();
            ReadWeariness(Required(node, "DailyReturn/WarWeariness"));
            XmlNode decision = node.SelectSingleNode("DecisionSupport");
            DecisionNativeHalfSaturation = decision == null ? 200f
                : Optional(decision, "nativeHalfSaturation", 200f, true);
            DecisionNativeWeight = decision == null ? 30f
                : Optional(decision, "nativeWeight", 30f, false);
            DecisionParticipationThreshold = decision == null ? 50f : Optional(decision, "participationThreshold", 50f, true);
            DecisionSupportScale = decision == null ? 2f : Optional(decision, "supportScale", 2f, true);
            if (DecisionNativeWeight > 100f)
                throw Error(decision, "nativeWeight must not exceed 100");
            WarDispositionConfigManager.Instance.Register(this);
        }

        /// <summary>Validates all fatigue inputs before the configuration is published.</summary>
        internal void ReadWeariness(XmlNode weariness)
        {
            WarWearinessRate = NonNegative(weariness, "rate");
            if (WarWearinessRate > 1f) throw Error(weariness, "rate must not exceed one");
            WarWearinessTimeMaxBonus = Optional(weariness, "timeMaxBonus", 5f, false);
            WarWearinessTimeHalfSaturationDays = Optional(weariness, "timeHalfSaturationDays", 200f, true);
            WarWearinessEnemyMaxBonus = Optional(weariness, "enemyMaxBonus", 2f, false);
            WarWearinessEnemyHalfSaturationCount = Optional(weariness, "enemyHalfSaturationCount", 3f, true);
            double maximum = (1d + WarWearinessTimeMaxBonus) * (1d + WarWearinessEnemyMaxBonus);
            if (double.IsInfinity(maximum) || maximum > float.MaxValue)
                throw Error(weariness, "maximum multiplier exceeds the finite float range");
        }
        public float GetEventBaseValue(WarDispositionEventType eventType)
        {
            if (!_eventBaseValues.TryGetValue(eventType, out float value))
                throw new InvalidOperationException(
                    "War disposition configuration has no base value for event '" +
                    eventType + "'.");
            return value;
        }

        private void RequireConfiguredEvents()
        {
            WarDispositionEventType[] required =
            {
                WarDispositionEventType.PartyVictory,
                WarDispositionEventType.PartyDefeat,
                WarDispositionEventType.PartyDestroyed,
                WarDispositionEventType.ClanMemberCaptured,
                WarDispositionEventType.EnemyCaptured,
                WarDispositionEventType.VillageRaided,
                WarDispositionEventType.CastleLost,
                WarDispositionEventType.TownLost,
                WarDispositionEventType.CastleCaptured,
                WarDispositionEventType.TownCaptured,
                WarDispositionEventType.CastleGranted,
                WarDispositionEventType.TownGranted
            };

            foreach (WarDispositionEventType eventType in required)
                if (!_eventBaseValues.ContainsKey(eventType))
                    throw new InvalidOperationException(
                        "WarDispositionConfig is missing required event '" +
                        eventType + "'.");
        }

        private static XmlNode Required(XmlNode node, string path)
        {
            return node.SelectSingleNode(path)
                   ?? throw Error(node, "missing node '" + path + "'");
        }

        private static string RequiredAttribute(XmlNode node, string attribute)
        {
            string value = node.Attributes?[attribute]?.Value;
            if (string.IsNullOrWhiteSpace(value))
                throw Error(node, "missing attribute '" + attribute + "'");
            return value;
        }

        private static float Number(XmlNode node, string attribute)
        {
            string raw = RequiredAttribute(node, attribute);
            if (!float.TryParse(raw, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out float value)
                || float.IsNaN(value) || float.IsInfinity(value))
                throw Error(node, attribute + " must be a finite number");
            return value;
        }

        private static float NonNegative(XmlNode node, string attribute)
        {
            float value = Number(node, attribute);
            if (value < 0f)
                throw Error(node, attribute + " cannot be negative");
            return value;
        }

        /// <summary>Old XML files inherit the agreed defaults only when an attribute is absent.</summary>
        private static float Optional(XmlNode node, string attribute, float fallback, bool positive)
        {
            if (node.Attributes?[attribute] == null) return fallback;
            float value = NonNegative(node, attribute);
            if (positive && value <= 0f) throw Error(node, attribute + " must be positive");
            return value;
        }

        private static InvalidOperationException Error(XmlNode node, string reason)
        {
            return new InvalidOperationException(
                "WarDispositionConfig/" + node.Name + ": " + reason);
        }
    }

    public sealed class WarDispositionConfigManager
    {
        public static readonly WarDispositionConfigManager Instance =
            new WarDispositionConfigManager();

        public WarDispositionConfig Active { get; private set; }

        private WarDispositionConfigManager() { }

        public void Register(WarDispositionConfig config)
        {
            Active = config ?? throw new ArgumentNullException(nameof(config));
        }

        public void Clear() { Active = null; }

        public WarDispositionConfig RequireActive()
        {
            return Active ?? throw new InvalidOperationException(
                "War disposition configuration is not loaded.");
        }
    }
}
