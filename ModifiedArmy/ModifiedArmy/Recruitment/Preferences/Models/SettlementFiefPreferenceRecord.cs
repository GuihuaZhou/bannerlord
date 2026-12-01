// Feudal recruitment weight persistence belongs to the existing settlement preference behavior.
// Only troop IDs and effective integer weights are saved; runtime template instances are rebuilt.
using System.Collections.Generic;
using TaleWorlds.SaveSystem;

namespace ModifiedArmy.Recruitment.Preferences.Models
{
    public sealed class SettlementFiefPreferenceRecord
    {
        [SaveableProperty(1)] public string SettlementId { get; set; }
        [SaveableProperty(2)] public string OwnerClanId { get; set; }
        [SaveableProperty(3)] public string TemplateId { get; set; }
        [SaveableProperty(4)] public Dictionary<string, int> ActiveWeights { get; set; } =
            new Dictionary<string, int>();
    }
}
