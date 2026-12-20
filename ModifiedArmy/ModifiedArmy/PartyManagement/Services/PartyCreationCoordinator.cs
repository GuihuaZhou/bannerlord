// AI lord-party creation coordinator. The preview proves only site eligibility;
// the spawned party and normal live recruitment paths own all final decisions.
using Helpers;
using ModifiedArmy.ForceManagement.Behaviors;
using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.ForceManagement.Missions;
using ModifiedArmy.ForceManagement.Services;
using ModifiedArmy.Models.Fief;
using ModifiedArmy.PartyManagement.Bindings;
using ModifiedArmy.PartyManagement.Diagnostics;
using ModifiedArmy.PartyManagement.Models;
using ModifiedArmy.PartyManagement.Finance.Models;
using ModifiedArmy.PartyManagement.Finance.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedArmy.PartyManagement.Services
{
    /// <summary>Selects by read-only approval, then synchronously mobilizes once.</summary>
    public sealed class PartyCreationCoordinator
    {
        private readonly PartyCreationSettlementModel _sites = new PartyCreationSettlementModel();

        /// <summary>Recheck the live cap even for calls outside the native loop.</summary>
        internal static bool HasVacancy(Clan clan) => clan != null &&
            clan.WarPartyComponents.Count < Campaign.Current.Models.ClanTierModel.GetPartyLimitForTier(clan, clan.Tier);

        /// <summary>Reserve once before site discovery and retain any live partial recruitment.</summary>
        public MobileParty TryCreateManagedLordParty(Hero leader, bool isNewGame)
        {
            if (!ManagedPartyPolicy.IsModManagedAiLeader(leader) || !HasVacancy(leader.Clan) ||
                !leader.IsActive || leader.PartyBelongedTo != null || leader.PartyBelongedToAsPrisoner != null ||
                leader.Age <= Campaign.Current.Models.AgeModel.HeroComesOfAge ||
                leader.CharacterObject?.Occupation != Occupation.Lord) return null;
            string attemptId = Guid.NewGuid().ToString("N");
            PartySettlementBindingBehavior bindings = Campaign.Current?.GetCampaignBehavior<PartySettlementBindingBehavior>();
            AiForcePlanningBehavior planning = Campaign.Current?.GetCampaignBehavior<AiForcePlanningBehavior>();
            if (!MilitaryWageAllocationService.TryReserveCreation(
                    leader.Clan, attemptId,
                    out MilitaryWageReservation wageReservation,
                    out int availableWageAllocation))
            {
                PartyCreationDiagnostics.Failed(leader, attemptId,
                    "InsufficientClanWageAllocation:" +
                    availableWageAllocation);
                return null;
            }
            // Wage token ownership spans site discovery, previews, binding
            // cleanup and native callbacks; none may strand this reservation.
            var ownedBindingTokens = new List<PendingPartyCreation>();
            try
            {
                var evaluations = new List<PartyCreationSiteResult>();
                try
                {
                    _sites.FindEligibleBase(leader, leader.Clan, evaluations);
                }
                catch (Exception exception)
                {
                    MilitaryWageAllocationService.ReleaseCreation(wageReservation);
                    PartyCreationDryRunDiagnostics.Log(leader, null, attemptId,
                        false, null, null, "FindEligibleBase: " + exception.Message);
                    throw;
                }
                if (bindings == null || planning == null ||
                    Campaign.Current?.GetCampaignBehavior<FiefPartyManager>() == null)
                {
                    MilitaryWageAllocationService.ReleaseCreation(wageReservation);
                    PartyCreationDiagnostics.ServiceUnavailable(leader, attemptId);
                    return null;
                }

                var rejectionReasons = PartyCreationDiagnostics.TraceEnabled(leader?.Clan)
                    ? new List<string>() : null;

                PendingPartyCreation selectedToken = null;
                PartyCreationSiteResult selectedSite = null;
                InitialMobilizationPreview selectedPreview = null;
                foreach (PartyCreationSiteResult candidate in evaluations
                    .Where(item => item?.Settlement != null && item.BindingEligible)
                    .OrderByDescending(item => item.EstimatedCombinedRegulars)
                    .ThenBy(item => item.Distance)
                    .ThenBy(item => item.Settlement.StringId, StringComparer.Ordinal))
                {
                    if (!bindings.TryReserveForCreation(leader, leader.Clan,
                            candidate.Settlement, out PendingPartyCreation token))
                    {
                        rejectionReasons?.Add("ReservationRejected");
                        continue;
                    }
                    ownedBindingTokens.Add(token);
                    InitialMobilizationPreview preview = RunSingleDryRun(
                        leader, candidate.Settlement, token, attemptId,
                        wageReservation.Amount);
                    if (preview?.Approved != true)
                    {
                        rejectionReasons?.Add(preview?.RejectReason ?? "PreviewUnavailable");
                        if (rejectionReasons != null && preview != null)
                            PartyCreationDiagnostics.PreviewRejected(leader, preview, candidate);
                        bindings.CancelCreationReservation(token);
                        continue;
                    }
                    if (selectedPreview == null || IsBetter(preview, candidate,
                            selectedPreview, selectedSite))
                    {
                        if (selectedToken != null) bindings.CancelCreationReservation(selectedToken);
                        selectedToken = token;
                        selectedSite = candidate;
                        selectedPreview = preview;
                    }
                    else bindings.CancelCreationReservation(token);
                }
                if (selectedPreview == null)
                {
                    if (rejectionReasons != null)
                        PartyCreationDiagnostics.NoApprovedBase(leader, attemptId,
                            evaluations, rejectionReasons);
                    MilitaryWageAllocationService.ReleaseCreation(wageReservation);
                    return null;
                }

                MobileParty party = null;
                bool bindingCommitted = false;
                bool liveRecruitmentStarted = false;
                string failureReason = null;
                string stage = "RemoveGovernor";
                try
                {
                    if (leader.GovernorOf != null) ChangeGovernorAction.RemoveGovernorOf(leader);
                    stage = "SpawnLordParty";
                    using (PartyCreationScope.Begin(leader))
                        party = MobilePartyHelper.SpawnLordParty(leader, selectedSite.Settlement);
                    if (party == null)
                    {
                        failureReason = "SpawnReturnedNull";
                        return Fail(bindings, planning, leader, party, selectedToken,
                            attemptId, failureReason, ref stage);
                    }

                    stage = "CommitBinding";
                    if (!bindings.TryCommitCreation(selectedToken, party))
                    {
                        failureReason = "BindingCommitRejected";
                        return Fail(bindings, planning, leader, party, selectedToken,
                            attemptId, failureReason, ref stage);
                    }
                    bindingCommitted = true;

                    stage = "CommitWageAllocation";
                    if (!MilitaryWageAllocationService.ConvertCreation(
                            wageReservation, party))
                    {
                        failureReason = "WageAllocationCommitRejected";
                        return Fail(bindings, planning, leader, party,
                            selectedToken, attemptId, failureReason, ref stage);
                    }

                    stage = "EnterSettlement";
                    using (PartyCreationInitializationScope.Begin(party))
                        EnterSettlementAction.ApplyForParty(party, selectedSite.Settlement);
                    liveRecruitmentStarted = true;
                    stage = "InitialRecruitment";
                    InitialMobilizationCommitResult result =
                        new InitialPartyMobilizationCommitter().Commit(party, selectedPreview);
                    PartyCreationDiagnostics.Commit(leader, party, selectedPreview, result);
                    // A live shortfall is ordinary replenishment work. Once the
                    // party is validly spawned and bound, keep it regardless of
                    // how much the current sources can provide.
                    return party;
                }
                catch (Exception exception)
                {
                    string reason = "CreationTransactionException:" + exception.GetType().Name;
                    bool retain = liveRecruitmentStarted;
                    PartyCreationDiagnostics.Exception(leader, party, attemptId, stage, exception, retain, failureReason);
                    failureReason = failureReason ?? reason;
                    if (retain) return party;
                    if (party?.IsActive == true)
                    {
                        try
                        {
                            stage = "CancelTask";
                            planning.CancelTask(party, reason);
                            stage = "ReleaseBindings";
                            if (bindingCommitted) bindings.ReleasePartyBindings(party, reason);
                            stage = "DestroyParty";
                            DestroyPartyAction.Apply(null, party);
                        }
                        catch (Exception cleanupException)
                        {
                            PartyCreationDiagnostics.Exception(leader, party, attemptId,
                                stage, cleanupException, false, failureReason);
                            throw;
                        }
                    }
                    return null;
                }
                finally
                {
                    if (!bindingCommitted)
                    {
                        try { bindings.CancelCreationReservation(selectedToken); }
                        catch (Exception cleanupException)
                        {
                            PartyCreationDiagnostics.Exception(leader, party, attemptId,
                                "CancelReservation", cleanupException, false,
                                failureReason ?? "CreationBindingNotCommitted");
                            throw;
                        }
                    }
                    MilitaryWageAllocationService.ReleaseCreation(
                        wageReservation,
                        true);
                }
            }
            finally
            {
                Exception cleanupFailure = null;
                try
                {
                    foreach (PendingPartyCreation token in ownedBindingTokens)
                    {
                        try { bindings.CancelCreationReservation(token); }
                        catch (Exception exception)
                        {
                            cleanupFailure = cleanupFailure ?? exception;
                            PartyCreationDiagnostics.Exception(leader, null, attemptId,
                                "ReleaseOwnedBindingReservation", exception, false);
                        }
                    }
                }
                finally { MilitaryWageAllocationService.ReleaseCreation(wageReservation, true); }
                if (cleanupFailure != null) throw cleanupFailure;
            }
        }

        /// <summary>
        /// Runs one production preview and proves only that the preview did not
        /// mutate authoritative resources. Determinism belongs to dedicated
        /// tests and is deliberately not inferred from a single invocation.
        /// </summary>
        private static InitialMobilizationPreview RunSingleDryRun(Hero leader,
            Settlement settlement, PendingPartyCreation token, string attemptId,
            int approvedPaymentLimit)
        {
            PartyCreationDryRunDiagnostics.ResourceSnapshot before = null;
            PartyCreationDryRunDiagnostics.ResourceSnapshot after = null;
            InitialMobilizationPreview first = null;
            bool noMutation = false;
            string failure = null;
            string stage = "CaptureBefore";
            try
            {
                before = PartyCreationDryRunDiagnostics.Capture(leader, settlement);
                var planner = new InitialPartyMobilizationPlanner();
                stage = "DryRun";
                first = planner.DryRun(leader, leader.Clan, settlement, token,
                    attemptId, approvedPaymentLimit);
                stage = "CaptureAfter";
                after = PartyCreationDryRunDiagnostics.Capture(leader, settlement);
                noMutation = before.SameAs(after);
            }
            catch (Exception exception)
            {
                failure = stage + ":" + exception.ToString().Replace('\r', ' ').Replace('\n', ' ');
                try
                {
                    after = PartyCreationDryRunDiagnostics.Capture(leader, settlement);
                    noMutation = before?.SameAs(after) == true;
                }
                catch (Exception snapshotException)
                {
                    PartyCreationDryRunDiagnostics.Log(leader, settlement, attemptId,
                        false, before, null, failure + " | CaptureAfter: " + snapshotException.Message);
                    throw;
                }
            }
            PartyCreationDryRunDiagnostics.Log(leader, settlement, attemptId,
                noMutation, before, after, failure);
            return noMutation && string.IsNullOrEmpty(failure) ? first : null;
        }

        /// <summary>Compare only qualified sites, keeping distance and ordinal ID deterministic.</summary>
        private static bool IsBetter(InitialMobilizationPreview candidate,
            PartyCreationSiteResult candidateSite, InitialMobilizationPreview current,
            PartyCreationSiteResult currentSite) =>
            PreferSite(candidate.ApprovedTotal, candidateSite.Distance, candidateSite.Settlement.StringId,
                current.ApprovedTotal, currentSite.Distance, currentSite.Settlement.StringId);

        /// <summary>Prefer more approved regulars, then nearer bases, then the smaller ID.</summary>
        internal static bool PreferSite(int count, float distance, string id,
            int previousCount, float previousDistance, string previousId) =>
            count > previousCount || count == previousCount &&
            (distance < previousDistance || distance.Equals(previousDistance) &&
             string.CompareOrdinal(id, previousId) < 0);

        private static MobileParty Fail(PartySettlementBindingBehavior bindings,
            AiForcePlanningBehavior planning, Hero leader, MobileParty party,
            PendingPartyCreation token, string attemptId, string reason, ref string stage)
        {
            PartyCreationDiagnostics.Failed(leader, attemptId, reason);
            if (party?.IsActive == true)
            {
                stage = "CancelTask";
                planning.CancelTask(party, reason);
                stage = "DestroyParty";
                DestroyPartyAction.Apply(null, party);
            }
            else
            {
                stage = "CancelReservation";
                bindings.CancelCreationReservation(token);
            }
            return null;
        }
    }
}
