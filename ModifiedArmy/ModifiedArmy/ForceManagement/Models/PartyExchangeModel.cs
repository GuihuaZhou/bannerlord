// Domain diagnostics observe existing state owners; resource mutations and save contracts remain unchanged.
using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.ForceManagement.Services;
using ModifiedArmy.Garrison.Models;
using ModifiedArmy.Models.Fief;
using ModifiedArmy.PartyManagement.Bindings;
using ModifiedArmy.PartyManagement.Finance.Models;
using ModifiedArmy.Recruitment;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.Recruitment.Models;
using ModifiedArmy.Tool;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedArmy.ForceManagement.Models
{
    /// <summary>
    /// Builds side-effect-free, one-way troop exchange plans. Live campaign
    /// state is captured in fingerprints and must be revalidated by the executor.
    /// </summary>
    public sealed class PartyExchangeModel : IPartyExchangeModel
    {
        /// <summary>Builds one precise transfer manifest or an explicit rejection.</summary>
        public PartyExchangePlan BuildPlan(PartyExchangeContext context)
        {
            if (context == null || string.IsNullOrWhiteSpace(context.OperationId) ||
                context.RequestedCount <= 0)
            {
                return Reject(context, "InvalidRequest");
            }
            if (context.SourceSnapshot == null ||
                context.DestinationSnapshot == null)
                return Reject(context, "MissingRosterSnapshots");
            if (context.Operation == PartyExchangeOperation.BidirectionalSwap)
            {
                return Reject(context, "BidirectionalSwapDisabled");
            }

            switch (context.Operation)
            {
                case PartyExchangeOperation.FieldToGarrison:
                    return BuildRosterPlan(context, true);
                case PartyExchangeOperation.GarrisonToField:
                    return BuildRosterPlan(context, false);
                case PartyExchangeOperation.FiefMobilization:
                    return BuildFiefMobilizationPlan(context);
                case PartyExchangeOperation.FiefReturn:
                    return BuildFiefReturnPlan(context);
                default:
                    return Reject(context, "UnsupportedOperation");
            }
        }

        /// <summary>Plans an ordinary one-way transfer while protecting fief identities.</summary>
        private static PartyExchangePlan BuildRosterPlan(
            PartyExchangeContext context,
            bool fieldToGarrison)
        {
            MobileParty source = context.Source?.Party;
            MobileParty destination = context.Destination?.Party;
            Settlement settlement = context.TargetSettlement;
            MobileParty garrison = settlement?.Town?.GarrisonParty;
            MobileParty field = fieldToGarrison ? source : destination;
            bool kindsMatch = fieldToGarrison
                ? context.Source?.Kind == PartyTroopSourceKind.Mobile &&
                    context.Destination?.Kind == PartyTroopSourceKind.Garrison &&
                    destination == garrison
                : context.Source?.Kind == PartyTroopSourceKind.Garrison &&
                    context.Destination?.Kind == PartyTroopSourceKind.Mobile &&
                    source == garrison;
            if (!kindsMatch || field?.CurrentSettlement != settlement ||
                !IsAuthorizedRosterPair(
                    source, destination, settlement, context.Purpose))
            {
                LogRosterRejection(context, source, destination, field,
                    garrison, kindsMatch);
                return Reject(context, "InvalidOrUnsafeTransfer");
            }

            int allowed = context.RequestedCount;
            if (fieldToGarrison && context.Purpose == PartyExchangePurpose.FinancialOptimization)
            {
                var batch = FiscalExchangeApproval.Transfer(source, settlement, allowed);
                if (batch == null) return Reject(context, "NoUsefulFinancialTransfer");
                var financialPlan = CreatePlan(context, PartyExchangeExecutorKind.MobileRosterTransfer);
                financialPlan.SourceToDestination.Troops[batch.Troop] = new TroopExchangeAmount { Count = batch.Count, WoundedCount = 0 };
                return Finish(context, financialPlan);
            }
            int safeFieldSurplus = 0;
            int garrisonFreeSlots = 0;
            int safeGarrisonTransferOut = 0;
            if (fieldToGarrison)
            {
                bool financial = context.Purpose ==
                    PartyExchangePurpose.FinancialOptimization;
                safeFieldSurplus = financial
                    ? GetUnprotectedRegularCount(source)
                    : context.Purpose ==
                        PartyExchangePurpose.NewlyCapturedSettlement
                    ? GarrisonTransferPolicyModel
                        .GetAllowedCaptureContributionCount(
                            source, context.RequestedCount)
                    : ForceManagementFacade.Current.GetSafeFieldSurplus(source);
                garrisonFreeSlots = financial
                    ? GarrisonRecruitmentCapacity.GetHardFreeSlots(settlement)
                    : GarrisonRecruitmentCapacity.GetTransferFreeSlots(destination);
                allowed = Math.Min(allowed, safeFieldSurplus);
                allowed = Math.Min(allowed, garrisonFreeSlots);
            }
            else
            {
                GarrisonDefenseSnapshot defense = ForceManagementFacade.Current
                    .GarrisonDefense.Evaluate(settlement);
                safeGarrisonTransferOut = ForceManagementFacade.Current
                    .GarrisonDefense.GetSafeTransferOutCount(
                        defense,
                        source.MemberRoster);
                allowed = Math.Min(allowed, safeGarrisonTransferOut);
            }
            if (allowed <= 0)
            {
                if (ModLogger.DetailedDiagnosticsEnabled && ModLogger.IsEnabled(LogLevel.Debug) && RecruitmentLogFilter.ShouldLog(field))
                {
                    string diagnosticId = fieldToGarrison
                        ? safeFieldSurplus <= 0
                            ? "str_modifiedarmy_exchange_no_field_surplus"
                            : "str_modifiedarmy_exchange_no_garrison_capacity"
                        : "str_modifiedarmy_exchange_no_garrison_surplus";
                    TextObject message = GameTexts.FindText(diagnosticId);
                    message.SetTextVariable(
                        "PARTY_NAME",
                        PartyLogFormatter.GetDisplayName(field));
                    message.SetTextVariable(
                        "SETTLEMENT_NAME",
                        settlement?.Name ?? GetUnknownText());
                    message.SetTextVariable("REQUESTED", context.RequestedCount);
                    message.SetTextVariable(
                        "PARTY_COUNT",
                        field?.MemberRoster?.TotalRegulars ?? 0);
                    message.SetTextVariable(
                        "GARRISON_COUNT",
                        garrison?.MemberRoster?.TotalRegulars ?? 0);
                    ModLogger.Debug(message.ToString());
                }
                return Reject(context, "NoApprovedCapacity");
            }

            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            Dictionary<CharacterObject, int> protectedCounts = manager?
                .GetServingTroopCounts(source) ?? new Dictionary<CharacterObject, int>();
            List<RecruitmentCandidate> candidates = source.MemberRoster
                .GetTroopRoster()
                .Where(item => item.Character != null && !item.Character.IsHero)
                .Select(item => new RecruitmentCandidate(
                    item.Character,
                    Math.Max(0, item.Number - GetCount(protectedCounts, item.Character)),
                    RecruitmentSource.Transfer))
                .Where(item => item.AvailableCount > 0)
                .ToList();
            PartyExchangePlan result = CreatePlan(
                context,
                PartyExchangeExecutorKind.MobileRosterTransfer);
            if (fieldToGarrison)
            {
                RecruitmentPlan admission = RecruitmentModelManager.Model
                    .BuildPlan(destination, candidates);
                FillApprovedManifest(
                    result.SourceToDestination,
                    source.MemberRoster,
                    admission,
                    allowed,
                    protectedCounts);
            }
            else
            {
                FillSoftGarrisonWithdrawalManifest(
                    result.SourceToDestination,
                    source,
                    destination,
                    candidates,
                    allowed,
                    protectedCounts);
            }
            if (fieldToGarrison && context.Purpose ==
                    PartyExchangePurpose.FinancialOptimization &&
                GetProjectedWage(destination,
                    result.SourceToDestination) >
                    ClanMilitaryManagementModel.GarrisonHardWageLimit)
                return Reject(context, "GarrisonHardWageExceeded");
            return Finish(context, result);
        }

        private static int GetProjectedWage(MobileParty destination,
            TroopExchangeManifest incoming)
        {
            if (destination?.MemberRoster == null) return int.MaxValue;
            TroopRoster roster = TroopRoster.CreateDummyTroopRoster();
            roster.Add(destination.MemberRoster);
            foreach (var pair in incoming.Troops)
                roster.AddToCounts(pair.Key, pair.Value.Count, false,
                    pair.Value.WoundedCount, 0, true, -1);
            return FiefWageForecastModel.GetWage(destination, roster,
                FiefWageForecastModel.GetExemptions(destination, 0));
        }

        private static int GetUnprotectedRegularCount(MobileParty party)
        {
            if (party?.MemberRoster == null) return 0;
            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            Dictionary<CharacterObject, int> protectedCounts = manager?
                .GetServingTroopCounts(party) ??
                new Dictionary<CharacterObject, int>();
            return party.MemberRoster.GetTroopRoster()
                .Where(item => item.Character?.IsHero != true)
                .Sum(item => Math.Max(0, item.Number -
                    (protectedCounts.TryGetValue(item.Character,
                        out int protectedCount) ? protectedCount : 0)));
        }

        /// <summary>
        /// Reads and decomposes the existing composite rejection condition. This
        /// diagnostic must not prepare the context again, reconcile fief batches,
        /// evaluate mutable recruitment plans, or modify either roster.
        /// </summary>
        private static void LogRosterRejection(
            PartyExchangeContext context,
            MobileParty source,
            MobileParty destination,
            MobileParty field,
            MobileParty garrison,
            bool kindsMatch)
        {
            if (!ModLogger.DetailedDiagnosticsEnabled || !ModLogger.IsEnabled(LogLevel.Debug)) return;
            if (!RecruitmentLogFilter.ShouldLog(field))
                return;
            Settlement settlement = context.TargetSettlement;
            bool sourceResolved = PartyTransferOwnershipPolicy
                .TryGetEffectiveTransferClan(source, settlement, out Clan sourceClan);
            bool destinationResolved = PartyTransferOwnershipPolicy
                .TryGetEffectiveTransferClan(destination, settlement, out Clan destinationClan);
            string failed = !kindsMatch ? "SourceKindMismatch" :
                field?.CurrentSettlement != settlement ? "FieldNotAtSettlement" :
                !sourceResolved ? "SourceOwnershipUnresolved" :
                !destinationResolved ? "DestinationOwnershipUnresolved" :
                sourceClan != destinationClan ? "PartyClanMismatch" :
                sourceClan != settlement?.OwnerClan ? "OwnerMismatch" :
                "CaptureExceptionOrSafetyPredicate";
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_exchange_build_rejected_diagnostic");
            message.SetTextVariable("OPERATION_ID", context.OperationId);
            message.SetTextVariable("REQUESTED", context.RequestedCount);
            message.SetTextVariable("REASON", GetDiagnosticReasonText(failed));
            message.SetTextVariable(
                "SOURCE_CLAN",
                sourceClan?.Name ?? GetUnknownText());
            message.SetTextVariable(
                "DESTINATION_CLAN",
                destinationClan?.Name ?? GetUnknownText());
            message.SetTextVariable(
                "OWNER_CLAN",
                settlement?.OwnerClan?.Name ?? GetUnknownText());
            ModLogger.Debug(message.ToString());
        }

        /// <summary>
        /// Converts internal authorization predicates into localized explanations.
        /// The diagnostic remains read-only and never retries the failed plan.
        /// </summary>
        private static TextObject GetDiagnosticReasonText(string reason)
        {
            string id = reason switch
            {
                "SourceKindMismatch" =>
                    "str_modifiedarmy_exchange_diag_source_kind",
                "FieldNotAtSettlement" =>
                    "str_modifiedarmy_exchange_diag_not_arrived",
                "SourceOwnershipUnresolved" =>
                    "str_modifiedarmy_exchange_diag_source_owner",
                "DestinationOwnershipUnresolved" =>
                    "str_modifiedarmy_exchange_diag_destination_owner",
                "PartyClanMismatch" =>
                    "str_modifiedarmy_exchange_diag_clan_mismatch",
                "OwnerMismatch" =>
                    "str_modifiedarmy_exchange_diag_settlement_owner",
                _ => "str_modifiedarmy_exchange_diag_safety"
            };
            return GameTexts.FindText(id);
        }

        private static TextObject GetUnknownText() =>
            GameTexts.FindText("str_modifiedarmy_common_unknown");

        /// <summary>
        /// Selects garrison troops one at a time. Source abundance and receiver
        /// usefulness are soft marginal preferences only: they influence which
        /// legal soldier moves next but never introduce a role or tier quota.
        /// Re-evaluating after every soldier prevents one initial ordering from
        /// draining a branch before the model observes the changed rosters.
        /// </summary>
        private static void FillSoftGarrisonWithdrawalManifest(
            TroopExchangeManifest manifest,
            MobileParty source,
            MobileParty destination,
            IEnumerable<RecruitmentCandidate> candidates,
            int limit,
            IReadOnlyDictionary<CharacterObject, int> protectedCounts)
        {
            RecruitmentSimulationState destinationState =
                RecruitmentSimulationState.Create(destination);
            PartyForceTargetResult target = ForceManagementFacade.Current
                .GetPartyTarget(destination);
            RecruitmentSubject subject = RecruitmentSubject.FromLiveParty(
                destination,
                target.TargetCount);
            FillSoftGarrisonWithdrawalManifestCore(
                manifest, source, destination?.MemberRoster, subject,
                destinationState, candidates, limit, protectedCounts);
        }

        /// <summary>
        /// Selects a deterministic, safe garrison manifest for a party that has
        /// not yet been created. Authorization is supplied by the outer creation
        /// reservation and is revalidated during commit.
        /// </summary>
        internal TroopExchangeManifest BuildGarrisonWithdrawalPreview(
            RecruitmentSubject subject,
            Settlement settlement,
            RecruitmentSimulationState sharedState,
            int maximum)
        {
            var manifest = new TroopExchangeManifest();
            MobileParty source = settlement?.Town?.GarrisonParty;
            if (subject == null || sharedState == null || source == null ||
                settlement.OwnerClan != subject.Clan || settlement.IsUnderSiege ||
                maximum <= 0)
                return manifest;
            GarrisonDefenseSnapshot defense = ForceManagementFacade.Current
                .GarrisonDefense.Evaluate(settlement);
            int allowed = Math.Min(maximum, ForceManagementFacade.Current
                .GarrisonDefense.GetSafeTransferOutCount(
                    defense,
                    source.MemberRoster));
            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            Dictionary<CharacterObject, int> protectedCounts = manager?
                .GetServingTroopCounts(source) ??
                new Dictionary<CharacterObject, int>();
            List<RecruitmentCandidate> candidates = source.MemberRoster
                .GetTroopRoster()
                .Where(item => item.Character != null && !item.Character.IsHero)
                .Select(item => new RecruitmentCandidate(
                    item.Character,
                    Math.Max(0, item.Number - GetCount(
                        protectedCounts, item.Character)),
                    RecruitmentSource.Transfer))
                .Where(item => item.AvailableCount > 0)
                .ToList();
            FillSoftGarrisonWithdrawalManifestCore(
                manifest, source, null, subject, sharedState, candidates,
                allowed, protectedCounts);
            return manifest;
        }

        private static void FillSoftGarrisonWithdrawalManifestCore(
            TroopExchangeManifest manifest,
            MobileParty source,
            TroopRoster destinationRoster,
            RecruitmentSubject subject,
            RecruitmentSimulationState destinationState,
            IEnumerable<RecruitmentCandidate> candidates,
            int limit,
            IReadOnlyDictionary<CharacterObject, int> protectedCounts)
        {
            Dictionary<CharacterObject, int> available = candidates
                .Where(candidate => candidate?.Troop != null &&
                    candidate.AvailableCount > 0)
                .GroupBy(candidate => candidate.Troop)
                .ToDictionary(
                    group => group.Key,
                    group => group.Sum(candidate => candidate.AvailableCount));
            Dictionary<TransferRole, int> sourceRoles = CountRoles(
                source.MemberRoster,
                protectedCounts);
            Dictionary<TransferRole, int> destinationRoles = CountRoles(
                destinationRoster,
                null);
            int sourceTotal = available.Values.Sum();
            int remaining = Math.Max(0, limit);

            while (remaining > 0 && available.Count > 0)
            {
                List<WithdrawalCandidate> approved = new List<WithdrawalCandidate>();
                foreach (var pair in available)
                {
                    if (pair.Value <= 0)
                    {
                        continue;
                    }

                    RecruitmentEvaluationResult evaluation =
                        RecruitmentModelManager.Model is
                            DefaultAiTroopRecruitmentModel model
                        ? model.EvaluateRecruitmentCore(subject, pair.Key, 1,
                            RecruitmentSource.Transfer, destinationState)
                        : null;
                    if (evaluation == null || evaluation.RecruitableCount <= 0)
                    {
                        continue;
                    }

                    approved.Add(new WithdrawalCandidate
                    {
                        Troop = pair.Key,
                        Evaluation = evaluation,
                        Score = GetWithdrawalScore(
                            pair.Key,
                            pair.Value,
                            sourceTotal,
                            sourceRoles,
                            destinationRoles)
                    });
                }

                WithdrawalCandidate selected = approved
                    .OrderByDescending(candidate => candidate.Score)
                    .ThenBy(candidate => candidate.Troop.StringId)
                    .FirstOrDefault();
                if (selected == null)
                {
                    break;
                }

                int newManifestCount = GetManifestCount(
                    manifest,
                    selected.Troop) + 1;
                AddAmount(
                    manifest,
                    selected.Troop,
                    source.MemberRoster,
                    newManifestCount);
                available[selected.Troop]--;
                if (available[selected.Troop] <= 0)
                {
                    available.Remove(selected.Troop);
                }

                TransferRole role = GetTransferRole(selected.Troop);
                sourceRoles[role] = Math.Max(0, sourceRoles[role] - 1);
                destinationRoles[role] = destinationRoles[role] + 1;
                sourceTotal = Math.Max(0, sourceTotal - 1);
                destinationState.Commit(
                    selected.Troop,
                    1,
                    selected.Evaluation.UnitDailyWage,
                    selected.Evaluation.UnitRecruitmentCost,
                    RecruitmentSource.Transfer);
                remaining--;
            }
        }

        /// <summary>
        /// Rewards troops that are common at the source and useful to a role
        /// scarce at the receiver. Last-of-type and last-of-role penalties are
        /// deliberately finite, so a valid transfer is never blocked solely
        /// because the source roster is homogeneous.
        /// </summary>
        private static double GetWithdrawalScore(
            CharacterObject troop,
            int troopAvailable,
            int sourceTotal,
            IReadOnlyDictionary<TransferRole, int> sourceRoles,
            IReadOnlyDictionary<TransferRole, int> destinationRoles)
        {
            TransferRole role = GetTransferRole(troop);
            int sourceRoleCount = GetRoleCount(sourceRoles, role);
            int destinationRoleCount = GetRoleCount(destinationRoles, role);
            double denominator = Math.Max(1, sourceTotal);
            double sourceTypeAbundance = troopAvailable / denominator;
            double sourceRoleAbundance = sourceRoleCount / denominator;
            double receiverNeed = 1d / (destinationRoleCount + 1d);
            double lastTypePenalty = troopAvailable <= 1 ? 2d : 0d;
            double lastRolePenalty = sourceRoleCount <= 1 ? 3d : 0d;

            return sourceTypeAbundance * 2d +
                sourceRoleAbundance * 2d +
                receiverNeed +
                Math.Max(0, troop?.Tier ?? 0) * 0.05d -
                lastTypePenalty -
                lastRolePenalty;
        }

        /// <summary>
        /// Counts only transferable regulars. Protected fief-service soldiers
        /// are excluded before rarity is evaluated, so identity protection and
        /// diversity preference use the same source population.
        /// </summary>
        private static Dictionary<TransferRole, int> CountRoles(
            TroopRoster roster,
            IReadOnlyDictionary<CharacterObject, int> protectedCounts)
        {
            Dictionary<TransferRole, int> result = Enum
                .GetValues(typeof(TransferRole))
                .Cast<TransferRole>()
                .ToDictionary(role => role, role => 0);
            if (roster == null)
            {
                return result;
            }

            foreach (TroopRosterElement element in roster.GetTroopRoster())
            {
                if (element.Character == null || element.Character.IsHero)
                {
                    continue;
                }

                int count = Math.Max(
                    0,
                    element.Number - GetCount(
                        protectedCounts,
                        element.Character));
                TransferRole role = GetTransferRole(element.Character);
                result[role] += count;
            }

            return result;
        }

        /// <summary>
        /// Uses broad battlefield traits only to compare marginal rarity. This
        /// classification does not define a desired composition percentage.
        /// </summary>
        private static TransferRole GetTransferRole(CharacterObject troop)
        {
            if (troop?.IsMounted == true && troop.IsRanged)
            {
                return TransferRole.HorseArcher;
            }
            if (troop?.IsMounted == true)
            {
                return TransferRole.Cavalry;
            }
            return troop?.IsRanged == true
                ? TransferRole.Ranged
                : TransferRole.Infantry;
        }

        /// <summary>Reads one role count from a complete or partial map.</summary>
        private static int GetRoleCount(
            IReadOnlyDictionary<TransferRole, int> counts,
            TransferRole role)
        {
            return counts != null && counts.TryGetValue(role, out int count)
                ? Math.Max(0, count)
                : 0;
        }

        /// <summary>Reads an already approved count from the manifest.</summary>
        private static int GetManifestCount(
            TroopExchangeManifest manifest,
            CharacterObject troop)
        {
            return manifest?.Troops != null && troop != null &&
                manifest.Troops.TryGetValue(troop, out TroopExchangeAmount amount)
                    ? Math.Max(0, amount?.Count ?? 0)
                    : 0;
        }

        /// <summary>
        /// Broad traits used only for relative source rarity during one plan.
        /// They are never persisted or interpreted as composition targets.
        /// </summary>
        private enum TransferRole
        {
            Infantry,
            Ranged,
            Cavalry,
            HorseArcher
        }

        /// <summary>One currently legal marginal withdrawal choice.</summary>
        private sealed class WithdrawalCandidate
        {
            public CharacterObject Troop { get; set; }

            public RecruitmentEvaluationResult Evaluation { get; set; }

            public double Score { get; set; }
        }

        /// <summary>Plans a fief mobilization without mutating Hearth or rosters.</summary>
        private static PartyExchangePlan BuildFiefMobilizationPlan(
            PartyExchangeContext context)
        {
            Settlement interaction = context.Source?.Settlement;
            MobileParty destination = context.Destination?.Party;
            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            if (manager == null || !manager.TryResolveOperationScope(
                interaction, destination, true, out FiefOperationScope scope))
            {
                return Reject(context, "InvalidFiefMobilization");
            }
            TroopRoster roster = manager.GetFiefTroopRoster(interaction);
            IReadOnlyDictionary<CharacterObject, int> approvals = manager
                .PreviewFiefRecruitmentApprovals(
                    interaction,
                    destination,
                    context.RequestedCount,
                    out IReadOnlyList<RecruitmentCandidate> candidates,
                    out RecruitmentPlan admission,
                    out int approvedBeforeMinimumBatch,
                    out int minimumBatch,
                    out FiefRecruitmentCandidateDiagnostics candidateDiagnostics);
            PartyExchangePlan result = CreatePlan(
                context,
                PartyExchangeExecutorKind.FiefMobilization);
            result.FiefSourceFingerprint = manager
                .GetFiefSourceFingerprint(interaction, destination);
            foreach (var approval in approvals)
                AddAmount(
                    result.SourceToDestination,
                    approval.Key,
                    roster,
                    approval.Value);
            if (result.SourceToDestination.TotalCount <= 0)
                LogInitialFiefApprovalFailure(context, roster, candidates,
                    admission, approvedBeforeMinimumBatch, minimumBatch,
                    result.FiefSourceFingerprint, candidateDiagnostics);
            return Finish(context, result);
        }

        private static void LogInitialFiefApprovalFailure(
            PartyExchangeContext context,
            TroopRoster roster,
            IReadOnlyList<RecruitmentCandidate> candidates,
            RecruitmentPlan admission,
            int approvedBeforeMinimumBatch,
            int minimumBatch,
            string sourceFingerprint,
            FiefRecruitmentCandidateDiagnostics candidateDiagnostics)
        {
            if (!ModLogger.DetailedDiagnosticsEnabled || !ModLogger.IsEnabled(LogLevel.Debug)) return;
            MobileParty party = context?.Destination?.Party;
            if (string.IsNullOrEmpty(context?.AttemptId) &&
                !RecruitmentLogFilter.ShouldLog(party)) return;
            int raw = roster?.TotalRegulars ?? 0;
            int wounded = roster?.GetTroopRoster()
                .Where(x => x.Character != null && !x.Character.IsHero)
                .Sum(x => Math.Max(0, x.WoundedNumber)) ?? 0;
            int healthy = Math.Max(0, raw - wounded);
            int offered = candidates?.Sum(x =>
                Math.Max(0, x?.AvailableCount ?? 0)) ?? 0;
            int approvedAfter = admission?.Evaluations?.Sum(x =>
                Math.Max(0, x.RecruitableCount)) ?? approvedBeforeMinimumBatch;
            string stage = offered <= 0 ? "CandidateConstruction" :
                approvedBeforeMinimumBatch <= 0 ? "RecruitmentAdmission" :
                approvedBeforeMinimumBatch < minimumBatch
                    ? "MinimumFiefRecruitBatch" : "ManifestConstruction";
            string admissionLimits = string.Join(",",
                admission?.Evaluations?
                    .Where(x => x.RecruitableCount <= 0)
                    .GroupBy(x => x.PrimaryLimit)
                    .Select(group => group.Key + ":" + group.Count()) ??
                Array.Empty<string>());
            string reason = offered <= 0 ? "NoWeightedCandidates" :
                approvedBeforeMinimumBatch <= 0
                    ? !string.IsNullOrEmpty(admissionLimits)
                        ? admissionLimits : "AdmissionReturnedZero"
                    : approvedBeforeMinimumBatch < minimumBatch
                        ? "BelowMinimumFiefRecruitBatch"
                        : "NoApprovedTroops";
            string evaluations = admission == null ? "Unavailable" :
                string.Join(", ", admission.Evaluations.Select(x =>
                    string.Format("{0} ({1}): requested={2}, approved={3}, " +
                        "partySize={4}, wage={5}, cost={6}, maintenance={7}, " +
                        "primary={8}", x.Troop?.Name, x.Troop?.StringId,
                        x.RequestedCount, x.RecruitableCount,
                        x.AllowedByPartySize, x.AllowedByWageLimit,
                        x.AllowedByRecruitmentCost,
                        x.AllowedByMaintenance, x.PrimaryLimit)));
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_initial_recruit_approval_diagnostic");
            message.SetTextVariable("ATTEMPT_ID", context.AttemptId ?? "none");
            message.SetTextVariable("TASK_ID", context.TaskId ?? "none");
            message.SetTextVariable("OPERATION_ID",
                context.OperationId ?? "none");
            message.SetTextVariable("PARTY_NAME",
                PartyLogFormatter.GetDisplayName(party));
            message.SetTextVariable("PARTY_ID", party?.StringId ?? "none");
            message.SetTextVariable("SETTLEMENT_NAME",
                context.TargetSettlement?.Name ?? GetUnknownText());
            message.SetTextVariable("SETTLEMENT_ID",
                context.TargetSettlement?.StringId ?? "none");
            FiefSourceAccessDecision binding = Campaign.Current?
                .GetCampaignBehavior<PartySettlementBindingBehavior>()?
                .EvaluateFiefSourceAccess(context.TargetSettlement, party);
            message.SetTextVariable("BOUND_PARTY_ID",
                binding?.BoundPartyId ?? "none");
            message.SetTextVariable("RESERVATION_OWNER",
                binding?.ReservationOwner ?? "none");
            message.SetTextVariable("BINDING_REASON",
                binding?.ReasonCode ?? "SourceBindingUnavailable");
            message.SetTextVariable("REQUESTED", context.RequestedCount);
            message.SetTextVariable("RAW", raw);
            message.SetTextVariable("HEALTHY", healthy);
            message.SetTextVariable("WOUNDED", wounded);
            message.SetTextVariable("TEMPLATE_ROOTS",
                candidateDiagnostics?.TemplateRoots ?? "none");
            message.SetTextVariable("TEMPLATE_ELIGIBLE",
                candidateDiagnostics?.TemplateEligible ?? 0);
            message.SetTextVariable("MATCHED",
                candidateDiagnostics?.RootMatched ?? offered);
            message.SetTextVariable("UNMATCHED",
                candidateDiagnostics?.Unmatched ?? "none");
            message.SetTextVariable("OFFERED", offered);
            message.SetTextVariable("EVALUATIONS", evaluations);
            message.SetTextVariable("APPROVED_BEFORE",
                approvedBeforeMinimumBatch);
            message.SetTextVariable("MINIMUM_BATCH", minimumBatch);
            message.SetTextVariable("APPROVED_AFTER",
                approvedBeforeMinimumBatch > 0 &&
                approvedBeforeMinimumBatch < minimumBatch
                    ? 0 : approvedAfter);
            message.SetTextVariable("STAGE", stage);
            message.SetTextVariable("REASON", reason);
            message.SetTextVariable("SOURCE_FINGERPRINT",
                sourceFingerprint ?? "Unavailable");
            message.SetTextVariable("DESTINATION_FINGERPRINT",
                context.DestinationSnapshot?.Fingerprint ?? "Unavailable");
            ModLogger.Debug(message + string.Format(
                " path=InitialFief bindingAllowed={0} bindingReasonCode={1}" +
                " disabledByTemplate={2} noPositiveWeightRoots={3}" +
                " noUpgradePathToWeightedRoot={4} filteredTroopTypes=\"{5}\"" +
                " omittedTypes={6} weightedOffered={7}",
                binding?.Allowed == true,
                binding?.ReasonCode ?? "SourceBindingUnavailable",
                candidateDiagnostics?.DisabledByTemplate ?? 0,
                candidateDiagnostics?.NoPositiveWeightRoots ?? 0,
                candidateDiagnostics?.NoUpgradePathToWeightedRoot ?? 0,
                candidateDiagnostics?.FilteredTroopTypes ?? "none",
                candidateDiagnostics?.OmittedFilteredTypes ?? 0,
                candidateDiagnostics?.WeightedAllocatedCount ?? offered));
        }

        /// <summary>Plans a return from one authoritative fief service batch.</summary>
        private static PartyExchangePlan BuildFiefReturnPlan(
            PartyExchangeContext context)
        {
            MobileParty source = context.Source?.Party;
            Settlement interaction = context.Destination?.Settlement;
            string batchId = context.Source?.BatchId;
            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            if (source == null || interaction == null || manager == null ||
                string.IsNullOrEmpty(batchId))
            {
                return Reject(context, "InvalidFiefReturn");
            }
            bool forced = context.Purpose == PartyExchangePurpose.PartyDisbandment;
            bool financial = context.Purpose ==
                PartyExchangePurpose.FinancialOptimization;
            if (financial)
            {
                if (!FiscalExchangeApproval.SafeDestination(source, context.TargetSettlement)) return Reject(context, "UnsafeFinancialReturn");
                var decision = ForceManagementFacade.Current.WarRest.Evaluate(ForceManagementFacade.Current.WarRestPlanning.BuildContext(
                    source, ForceManagementFacade.Current.GetPartyTarget(source), false));
                var exact = decision.CandidateFiefBatches.FirstOrDefault(x => x.BatchId == batchId);
                if (exact == null || exact.ApprovedCount > context.RequestedCount) return Reject(context, "FinancialReturnNoLongerApproved");
                var financialPlan = CreatePlan(context, PartyExchangeExecutorKind.FiefReturn);
                financialPlan.FiefBatches = new[] { exact };
                foreach (var row in exact.Troops.Troops) financialPlan.SourceToDestination.Troops[row.Key] = row.Value;
                return Finish(context, financialPlan);
            }
            FiefOperationScope scope = null;
            if (!forced && !financial && !manager.TryResolveOperationScope(
                interaction, source, true, out scope))
                return Reject(context, "InvalidFiefReturnScope");
            ServingDetachmentRef selected = manager.GetServingDetachments(source)
                .FirstOrDefault(item => (forced || financial ||
                        item.SourceFief == scope.SourceFief) &&
                    (forced || financial || scope.VillageFilter == null ||
                        item.SourceVillage == scope.VillageFilter) &&
                    item.Detachment?.BatchId == batchId);
            if (selected.Detachment == null)
            {
                return Reject(context, "NoEligibleBatch");
            }
            FiefBatchTransferApproval approval = new FiefBatchTransferApproval
            {
                SourceFief = selected.SourceFief,
                SourceVillage = selected.SourceVillage,
                BatchId = batchId
            };
            int remaining = context.RequestedCount;
            foreach (var pair in selected.Detachment.Troops
                .OrderBy(item => item.Key?.StringId, StringComparer.Ordinal))
            {
                int count = Math.Min(remaining, Math.Max(0, pair.Value));
                if (pair.Key == null || count <= 0) continue;
                AddAmount(approval.Troops, pair.Key, source.MemberRoster, count);
                remaining -= count;
                if (remaining <= 0) break;
            }
            approval.ApprovedCount = approval.Troops.TotalCount;
            PartyExchangePlan result = CreatePlan(
                context,
                PartyExchangeExecutorKind.FiefReturn);
            result.FiefBatches = new[] { approval };
            foreach (var pair in approval.Troops.Troops)
                result.SourceToDestination.Troops[pair.Key] = pair.Value;
            return Finish(context, result);
        }

        /// <summary>Creates the common immutable-by-convention plan envelope.</summary>
        private static PartyExchangePlan CreatePlan(
            PartyExchangeContext context,
            PartyExchangeExecutorKind executor) => new PartyExchangePlan
        {
            Initiator = context.Initiator,
            TaskId = context.TaskId,
            AttemptId = context.AttemptId,
            OperationId = context.OperationId,
            Operation = context.Operation,
            Purpose = context.Purpose,
            Executor = executor,
            RequestedCount = Math.Max(0, context.RequestedCount),
            Source = context.Source,
            Destination = context.Destination,
            TargetSettlement = context.TargetSettlement,
            ExpectedSource = context.SourceSnapshot,
            ExpectedDestination = context.DestinationSnapshot
        };

        /// <summary>Finalizes count expectations and rejects empty manifests.</summary>
        private static PartyExchangePlan Finish(
            PartyExchangeContext context,
            PartyExchangePlan plan)
        {
            int count = plan.SourceToDestination.TotalCount;
            if (count <= 0) return Reject(context, "NoApprovedTroops");
            plan.ShouldExecute = true;
            plan.ReasonCode = "Approved";
            plan.ExpectedSourceFinalCount = Math.Max(
                0,
                (context.SourceSnapshot?.RegularCount ?? 0) - count);
            plan.ExpectedDestinationFinalCount = Math.Max(
                0,
                (context.DestinationSnapshot?.RegularCount ?? 0) + count);
            return plan;
        }

        /// <summary>Copies model approvals into an exact healthy/wounded manifest.</summary>
        private static void FillApprovedManifest(
            TroopExchangeManifest manifest,
            TroopRoster source,
            RecruitmentPlan admission,
            int limit,
            IReadOnlyDictionary<CharacterObject, int> protectedCounts)
        {
            int remaining = Math.Max(0, limit);
            foreach (RecruitmentEvaluationResult evaluation in
                admission?.Evaluations ?? Array.Empty<RecruitmentEvaluationResult>())
            {
                CharacterObject troop = evaluation.Troop;
                int available = troop == null ? 0 : Math.Max(
                    0,
                    source.GetTroopCount(troop) - GetCount(protectedCounts, troop));
                int count = Math.Min(remaining,
                    Math.Min(evaluation.RecruitableCount, available));
                if (count <= 0) continue;
                AddAmount(manifest, troop, source, count);
                remaining -= count;
                if (remaining <= 0) break;
            }
        }

        /// <summary>Adds one troop type while preferring healthy soldiers.</summary>
        private static void AddAmount(
            TroopExchangeManifest manifest,
            CharacterObject troop,
            TroopRoster roster,
            int count)
        {
            // A plan is only valid for troops present in the exact source
            // snapshot. Keep this final boundary defensive because previews
            // and rosters may originate from different game systems.
            if (manifest == null || troop == null || roster == null || count <= 0)
            {
                ModLogger.Error(GameTexts.FindText(
                    "str_modifiedarmy_force_manifest_invalid").ToString());
                return;
            }
            TroopRosterElement element = roster.GetTroopRoster()
                .FirstOrDefault(item => item.Character == troop);
            if (element.Character == null || element.Number <= 0)
            {
                TextObject message = GameTexts.FindText(
                    "str_modifiedarmy_force_manifest_missing_troop");
                message.SetTextVariable(
                    "TROOP_ID", troop.StringId ?? "<unknown>");
                ModLogger.Error(message.ToString());
                return;
            }
            count = Math.Min(count, element.Number);
            int healthy = Math.Max(0, element.Number - element.WoundedNumber);
            manifest.Troops[troop] = new TroopExchangeAmount
            {
                Count = count,
                WoundedCount = Math.Max(0, count - healthy)
            };
        }

        /// <summary>Reads a protected count without leaking dictionary assumptions.</summary>
        private static int GetCount(
            IReadOnlyDictionary<CharacterObject, int> counts,
            CharacterObject troop) => counts != null && troop != null &&
            counts.TryGetValue(troop, out int value) ? Math.Max(0, value) : 0;

        /// <summary>Checks the shared ownership and safety boundary of roster moves.</summary>
        private static bool IsAuthorizedRosterPair(
            MobileParty source,
            MobileParty destination,
            Settlement settlement,
            PartyExchangePurpose purpose)
        {
            return PartyTransferOwnershipPolicy.IsAuthorizedRosterPair(
                source,
                destination,
                settlement,
                purpose);
        }

        /// <summary>Creates a rejection while retaining request identity for diagnostics.</summary>
        private static PartyExchangePlan Reject(
            PartyExchangeContext context,
            string reason)
        {
            PartyExchangePlan plan = PartyExchangePlan.Rejected(reason);
            plan.Initiator = context?.Initiator;
            plan.OperationId = context?.OperationId;
            plan.Operation = context?.Operation ?? PartyExchangeOperation.None;
            plan.Purpose = context?.Purpose ?? PartyExchangePurpose.NaturalVisit;
            plan.RequestedCount = Math.Max(0, context?.RequestedCount ?? 0);
            plan.Source = context?.Source;
            plan.Destination = context?.Destination;
            plan.TargetSettlement = context?.TargetSettlement;
            plan.ExpectedSource = context?.SourceSnapshot;
            plan.ExpectedDestination = context?.DestinationSnapshot;
            return plan;
        }
    }
}
