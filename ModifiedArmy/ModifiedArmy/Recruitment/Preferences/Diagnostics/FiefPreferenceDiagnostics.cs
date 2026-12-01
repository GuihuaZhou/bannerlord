// Recruitment preference diagnostics report player-kingdom fief weight decisions.
// The campaign behavior owns mutations; this helper only formats bounded user actions.
using ModifiedArmy.Models.Fief;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.Tool;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ModifiedArmy.Recruitment.Preferences.Diagnostics
{
    internal static class FiefPreferenceDiagnostics
    {
        internal static void Preview(Settlement settlement, FiefPartyTemplate template,
            FiefWeightMode mode, IReadOnlyDictionary<string, int> before,
            IReadOnlyDictionary<string, int> after)
        {
            if (!RecruitmentLogFilter.ShouldLog(settlement?.OwnerClan)) return;
            var message = GameTexts.FindText("str_modifiedarmy_fief_weight_preview");
            Populate(message, settlement, template, mode, before, after);
            ModLogger.Debug(message.ToString());
        }

        internal static void Applied(Settlement settlement, FiefPartyTemplate template,
            FiefWeightMode mode, IReadOnlyDictionary<string, int> before,
            IReadOnlyDictionary<string, int> after)
        {
            if (!RecruitmentLogFilter.ShouldLog(settlement?.OwnerClan)) return;
            var message = GameTexts.FindText("str_modifiedarmy_fief_weight_applied");
            Populate(message, settlement, template, mode, before, after);
            ModLogger.Notice(message.ToString());
        }

        internal static void Rejected(Settlement settlement, FiefPartyTemplate template,
            FiefWeightMode mode, string reason)
        {
            if (!RecruitmentLogFilter.ShouldLog(settlement?.OwnerClan)) return;
            var message = GameTexts.FindText("str_modifiedarmy_fief_weight_rejected");
            message.SetTextVariable("SETTLEMENT_NAME", settlement.Name);
            message.SetTextVariable("SETTLEMENT_ID", settlement.StringId);
            message.SetTextVariable("TEMPLATE_ID", template?.TemplateId ?? "none");
            message.SetTextVariable("MODE", mode.ToString());
            message.SetTextVariable("REASON", reason);
            ModLogger.Warn(message.ToString());
        }

        internal static void Failed(Settlement settlement, FiefPartyTemplate template,
            FiefWeightMode mode, Exception exception)
        {
            if (!RecruitmentLogFilter.ShouldLog(settlement?.OwnerClan)) return;
            var message = GameTexts.FindText("str_modifiedarmy_fief_weight_rejected");
            message.SetTextVariable("SETTLEMENT_NAME", settlement.Name);
            message.SetTextVariable("SETTLEMENT_ID", settlement.StringId);
            message.SetTextVariable("TEMPLATE_ID", template?.TemplateId ?? "none");
            message.SetTextVariable("MODE", mode.ToString());
            message.SetTextVariable("REASON", "CommitException:" + exception.GetType().Name);
            ModLogger.Error(message.ToString());
        }

        private static void Populate(TaleWorlds.Localization.TextObject message,
            Settlement settlement, FiefPartyTemplate template, FiefWeightMode mode,
            IReadOnlyDictionary<string, int> before,
            IReadOnlyDictionary<string, int> after)
        {
            message.SetTextVariable("SETTLEMENT_NAME", settlement.Name);
            message.SetTextVariable("SETTLEMENT_ID", settlement.StringId);
            message.SetTextVariable("TEMPLATE_ID", template.TemplateId);
            message.SetTextVariable("MODE", mode.ToString());
            message.SetTextVariable("BEFORE", Format(template, before));
            message.SetTextVariable("AFTER", Format(template, after));
        }

        private static string Format(FiefPartyTemplate template,
            IReadOnlyDictionary<string, int> weights) => string.Join(", ",
            template.TroopEntries.Select(entry => string.Format("{0} ({1})={2}",
                entry.Troop.Name, entry.Troop.StringId,
                weights != null && weights.TryGetValue(entry.Troop.StringId, out int value)
                    ? value.ToString() : "missing")));
    }
}
