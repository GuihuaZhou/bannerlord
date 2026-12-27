// Daily settlement enrollment diagnostics. Observe the existing plan and
// confirmed admissions only. Nothing is cached across ticks or saved.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.Tool;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ModifiedArmy.Models.Fief
{
    internal sealed class FiefEnrollmentDiagnostics
    {
        private readonly List<FiefTroopAdmissionResult> _commits = new();
        /// <summary>Collect confirmed admissions only for the configured file scope.</summary>
        internal static FiefEnrollmentDiagnostics Begin(Settlement home)
        {
            try
            {
                if (!ModLogger.IsFileEnabled(LogLevel.Debug) ||
                    !RecruitmentLogFilter.ShouldLogSettlementEnrollment(home.OwnerClan))
                    return null;
                return new FiefEnrollmentDiagnostics();
            }
            catch (Exception)
            {
                // Settings may be unavailable during campaign transitions.
                return null;
            }
        }

        /// <summary>Record actual village credits, never proposed or rejected counts.</summary>
        internal void Record(FiefTroopAdmissionResult result)
        {
            if (result.AddedCount > 0) _commits.Add(result);
        }

        /// <summary>Emit at most one localized line per settlement and source per day.</summary>
        internal void Write(Settlement home, bool prisoners)
        {
            try
            {
                if (_commits.Count == 0) return;
                int moved = _commits.Sum(item => item.AddedCount);
                var message = GameTexts.FindText(prisoners
                    ? "str_modifiedarmy_fief_prison_enrollment"
                    : "str_modifiedarmy_fief_garrison_transfer");
                message.SetTextVariable("OWNER", PartyLogFormatter.GetClanDisplayName(home.OwnerClan));
                message.SetTextVariable("SITE", home.Name);
                message.SetTextVariable("MOVED", moved);
                var details = new List<string>();
                foreach (var item in _commits)
                {
                    var detail = GameTexts.FindText("str_modifiedarmy_fief_enrollment_detail");
                    detail.SetTextVariable("TROOP", item.Troop.Name);
                    detail.SetTextVariable("COUNT", item.AddedCount);
                    detail.SetTextVariable("VILLAGE", item.Village.Name);
                    details.Add(detail.ToString());
                }
                message.SetTextVariable("DETAILS", string.Concat(details));
                ModLogger.FileDebug(message.ToString());
            }
            catch (Exception)
            {
                // A formatting failure must not prevent the next roster from being processed.
            }
        }
    }
}
