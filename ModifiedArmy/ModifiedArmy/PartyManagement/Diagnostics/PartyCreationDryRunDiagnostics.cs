// Shadow dry-run diagnostics. Captures authoritative campaign resources before
// and after preview without changing creation, roster, Hearth, budget, or journal ownership.
using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.Models.Fief;
using ModifiedArmy.Recruitment.Finance;
using ModifiedArmy.Tool;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedArmy.PartyManagement.Diagnostics
{
    internal static class PartyCreationDryRunDiagnostics
    {
        internal sealed class ResourceSnapshot
        {
            public string Fingerprint { get; set; }
            public float PurchaseBudget { get; set; }
            public float CommitmentBudget { get; set; }
            public int ClanGold { get; set; }
            public int LeaderGold { get; set; }
            public string GovernorSettlementId { get; set; }

            public bool SameAs(ResourceSnapshot other) => other != null &&
                Fingerprint == other.Fingerprint &&
                PurchaseBudget.Equals(other.PurchaseBudget) &&
                CommitmentBudget.Equals(other.CommitmentBudget) &&
                ClanGold == other.ClanGold && LeaderGold == other.LeaderGold &&
                GovernorSettlementId == other.GovernorSettlementId;
        }

        internal static ResourceSnapshot Capture(
            Hero leader,
            Settlement settlement)
        {
            Clan clan = leader?.Clan;
            ClanRecruitmentBudgetSnapshot budget =
                ClanRecruitmentBudgetManager.GetSnapshot(clan);
            var builder = new StringBuilder();
            AppendRoster(builder, "garrison",
                settlement?.Town?.GarrisonParty?.MemberRoster);
            FiefPartyData fief = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>()?
                .GetFiefData(settlement);
            foreach (VillageFiefData village in fief?.OrderedVillages() ??
                Enumerable.Empty<VillageFiefData>())
            {
                Settlement source = village.VillageSettlement;
                builder.Append("|v=").Append(source?.StringId ?? "none")
                    .Append(",hearth=").Append(source?.Village?.Hearth ?? 0f)
                    .Append(",mobilized=").Append(village.MobilizedHearth)
                    .Append(",recovery=").Append(village.RecoveryRequired)
                    .Append(",batches=");
                foreach (FiefServiceBatch batch in (village.ServiceBatches ??
                    new List<FiefServiceBatch>()).OrderBy(item =>
                        item?.BatchId, StringComparer.Ordinal))
                    builder.Append(batch?.BatchId ?? "null").Append(';');
                AppendRoster(builder, "ready", village.GetReadyRoster());
            }
            return new ResourceSnapshot
            {
                Fingerprint = builder.ToString(),
                PurchaseBudget = budget.RemainingPurchaseBudget,
                CommitmentBudget = budget.RemainingCommitmentBudget,
                ClanGold = clan?.Gold ?? 0,
                LeaderGold = leader?.Gold ?? 0,
                GovernorSettlementId = leader?.GovernorOf?.StringId
            };
        }

        internal static string GetPlanFingerprint(
            InitialMobilizationPreview preview)
        {
            if (preview == null) return "null";
            var builder = new StringBuilder();
            builder.Append("approved=").Append(preview.Approved)
                .Append("|reason=").Append(preview.RejectReason ?? "none")
                .Append("|limit=").Append(preview.AssumedPartyLimit)
                .Append("|target=").Append(preview.TargetCount)
                .Append("|minimumMembers=").Append(preview.MinimumPartyMembers)
                .Append("|initialMembers=").Append(preview.InitialMemberCount)
                .Append("|requiredNew=").Append(preview.RequiredNewTroops)
                .Append("|payment=").Append(preview.PaymentLimit)
                .Append("|fief=");
            foreach (PlannedVillageWithdrawal item in
                (preview.FiefByVillage ?? Array.Empty<PlannedVillageWithdrawal>())
                .OrderBy(item => item.Village?.StringId, StringComparer.Ordinal)
                .ThenBy(item => item.Troop?.StringId, StringComparer.Ordinal))
                builder.Append(item.Village?.StringId ?? "none").Append('/')
                    .Append(item.Troop?.StringId ?? "none").Append('=')
                    .Append(item.Count).Append(';');
            builder.Append("|garrison=");
            IEnumerable<KeyValuePair<CharacterObject, TroopExchangeAmount>>
                garrison = preview.GarrisonManifest?.Troops ??
                    Enumerable.Empty<KeyValuePair<CharacterObject,
                        TroopExchangeAmount>>();
            foreach (var item in garrison.OrderBy(item =>
                        item.Key?.StringId, StringComparer.Ordinal))
                builder.Append(item.Key?.StringId ?? "none").Append('=')
                    .Append(item.Value?.Count ?? 0).Append('/')
                    .Append(item.Value?.WoundedCount ?? 0).Append(';');
            return builder.ToString();
        }

        internal static void Log(
            Hero leader,
            Settlement settlement,
            string attemptId,

            bool noMutation,
            ResourceSnapshot before,
            ResourceSnapshot after,
            string failure = null)
        {
            if (!PartyCreationDiagnostics.ShouldLog(leader) ||
                (noMutation && string.IsNullOrEmpty(failure))) return;
            var text = new TaleWorlds.Localization.TextObject(failure == null
                ? "{=MA_CreatePreviewMutation}[Party creation] {LEADER} of {CLAN} at {SITE}: preview changed the resource snapshot. {CHANGES} Attempt: {ATTEMPT}."
                : "{=MA_CreatePreviewException}[Party creation] {LEADER} of {CLAN} at {SITE}: preflight or preview raised an exception. {FAILURE} {CHANGES} Attempt: {ATTEMPT}.");
            var unknown = new TaleWorlds.Localization.TextObject("{=MA_CreateUnknown}unknown");
            text.SetTextVariable("LEADER", leader?.Name ?? unknown);
            text.SetTextVariable("CLAN", leader?.Clan?.Name ?? unknown);
            text.SetTextVariable("SITE", settlement?.Name ?? unknown);
            text.SetTextVariable("ATTEMPT", attemptId);
            text.SetTextVariable("FAILURE", failure ?? string.Empty);
            var changes = new TaleWorlds.Localization.TextObject(before != null && after != null
                ? "{=MA_CreatePreviewSnapshot}Clan gold: from {CLAN_BEFORE} to {CLAN_AFTER}. Leader gold: from {LEADER_BEFORE} to {LEADER_AFTER}. Purchase budget: from {PURCHASE_BEFORE} to {PURCHASE_AFTER}. Commitment budget: from {COMMIT_BEFORE} to {COMMIT_AFTER}."
                : "{=MA_CreatePreviewSnapshotMissing}Resource comparison unavailable.");
            if (before != null && after != null)
            {
                changes.SetTextVariable("CLAN_BEFORE", before.ClanGold);
                changes.SetTextVariable("CLAN_AFTER", after.ClanGold);
                changes.SetTextVariable("LEADER_BEFORE", before.LeaderGold);
                changes.SetTextVariable("LEADER_AFTER", after.LeaderGold);
                changes.SetTextVariable("PURCHASE_BEFORE", before.PurchaseBudget.ToString());
                changes.SetTextVariable("PURCHASE_AFTER", after.PurchaseBudget.ToString());
                changes.SetTextVariable("COMMIT_BEFORE", before.CommitmentBudget.ToString());
                changes.SetTextVariable("COMMIT_AFTER", after.CommitmentBudget.ToString());
            }
            text.SetTextVariable("CHANGES", changes);
            ModLogger.Error(text.ToString().Replace('=', '：').Replace(';', '，')
                .Replace("->", " to ").Replace('\r', ' ').Replace('\n', ' '));
        }

        private static void AppendRoster(
            StringBuilder builder,
            string name,
            TroopRoster roster)
        {
            builder.Append('|').Append(name).Append('=');
            if (roster == null) return;
            foreach (TroopRosterElement item in roster.GetTroopRoster()
                .Where(item => item.Character != null)
                .OrderBy(item => item.Character.StringId,
                    StringComparer.Ordinal))
                builder.Append(item.Character.StringId).Append(':')
                    .Append(item.Number).Append('/')
                    .Append(item.WoundedNumber).Append(';');
        }
    }
}
