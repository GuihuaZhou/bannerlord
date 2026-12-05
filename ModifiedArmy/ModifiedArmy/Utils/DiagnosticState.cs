// Ephemeral diagnostic state only. Campaign lifetime owns each cache through a
// weak key; nothing is serialized and no business resource is read or mutated.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TaleWorlds.CampaignSystem;

namespace ModifiedArmy.Tool
{
    internal static class DiagnosticState
    {
        private static readonly ConditionalWeakTable<Campaign, Dictionary<string, string>> States =
            new ConditionalWeakTable<Campaign, Dictionary<string, string>>();

        /// <summary>Clears transient state at the established session-launch boundary.</summary>
        internal static void Reset()
        {
            if (Campaign.Current != null) States.Remove(Campaign.Current);
        }

        /// <summary>Reports stable diagnostic transitions; never use for creation attempts or transactions.</summary>
        internal static bool Changed(string key, string value, bool reportInitial = true)
        {
            Campaign campaign = Campaign.Current;
            if (campaign == null) return false;
            Dictionary<string, string> states = States.GetOrCreateValue(campaign);
            bool existed = states.TryGetValue(key, out string previous);
            states[key] = value;
            return existed ? previous != value : reportInitial;
        }
    }
}
