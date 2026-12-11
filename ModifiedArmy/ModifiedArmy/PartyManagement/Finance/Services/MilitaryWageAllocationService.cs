// AI military wage-limit owner. It is the only new-system writer for field
// and garrison limits and owns campaign-scoped creation reservation tokens.
using ModifiedArmy.PartyManagement.Finance.Contracts;
using ModifiedArmy.PartyManagement.Finance.Diagnostics;
using ModifiedArmy.PartyManagement.Finance.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace ModifiedArmy.PartyManagement.Finance.Services
{
    public sealed class MilitaryWageReservation
    {
        internal Clan Clan { get; set; }
        internal MobileParty Party { get; set; }
        internal bool Converted { get; set; }
        public string AttemptId { get; internal set; }
        public int Amount { get; internal set; }
    }

    public static class MilitaryWageAllocationService
    {
        private static readonly Dictionary<string, MilitaryWageReservation>
            Reservations = new Dictionary<string, MilitaryWageReservation>();

        public static void ResetRuntimeState() => Reservations.Clear();
        public static int GetReserved(Clan clan) => Reservations.Values
            .Where(item => item.Clan == clan && !item.Converted)
            .Sum(item => item.Amount);

        public static bool TryReserveCreation(Clan clan, string attemptId,
            out MilitaryWageReservation reservation, out int available)
        {
            reservation = null;
            available = ClanFinancialEvaluationService.GetUnallocatedWageBudget(clan);
            if (clan == null || string.IsNullOrEmpty(attemptId))
            {
                ClanMilitaryFinanceDiagnostics.LogCreationRejected(clan,
                    null, attemptId,
                    ClanMilitaryManagementModel.NewPartyInitialWageLimit,
                    available, "InvalidReservationRequest");
                return false;
            }
            if (Reservations.TryGetValue(attemptId, out reservation))
                return reservation.Clan == clan && !reservation.Converted &&
                    ClanFinancialEvaluationService.CanCreateManagedParty(clan, reservation.Amount);
            if (!ClanFinancialEvaluationService.CanCreateManagedParty(clan)) return false;
            if (available < ClanMilitaryManagementModel.NewPartyInitialWageLimit)
            {
                ClanMilitaryFinanceDiagnostics.LogCreationRejected(clan,
                    null, attemptId,
                    ClanMilitaryManagementModel.NewPartyInitialWageLimit,
                    available, "InsufficientUnallocatedWageBudget");
                return false;
            }
            reservation = new MilitaryWageReservation
            {
                Clan = clan, AttemptId = attemptId,
                Amount = ClanMilitaryManagementModel.NewPartyInitialWageLimit
            };
            Reservations.Add(attemptId, reservation);
            ClanMilitaryFinanceDiagnostics.LogCreationReserved(clan,
                attemptId, reservation.Amount, available);
            return true;
        }

        public static bool ConvertCreation(MilitaryWageReservation reservation,
            MobileParty party)
        {
            if (reservation == null || party == null || reservation.Converted ||
                party.ActualClan != reservation.Clan)
            {
                ClanMilitaryFinanceDiagnostics.LogCreationRejected(
                    reservation?.Clan ?? party?.ActualClan, party,
                    reservation?.AttemptId, reservation?.Amount ?? 0, 0,
                    "ReservationConversionRejected");
                return false;
            }
            party.SetWagePaymentLimit(reservation.Amount);
            reservation.Party = party;
            reservation.Converted = true;
            ClanMilitaryFinanceDiagnostics.LogCreationConverted(
                reservation.Clan, party, reservation.AttemptId,
                reservation.Amount);
            return true;
        }

        public static void ReleaseCreation(MilitaryWageReservation reservation,
            bool includeConverted = false)
        {
            if (reservation == null || reservation.Converted && !includeConverted) return;
            bool wasConverted = reservation.Converted;
            if (!Reservations.Remove(reservation.AttemptId)) return;
            ClanMilitaryFinanceDiagnostics.LogCreationReleased(
                reservation.Clan, reservation.Party, reservation.AttemptId,
                reservation.Amount, wasConverted);
        }

        public static void Apply(ClanMilitaryManagementPlan plan)
        {
            if (plan?.Allocations == null) return;
            foreach (WageLimitAllocation allocation in plan.Allocations)
            {
                PartyWageInput input = allocation.Input;
                int approved = Math.Max(0, allocation.ApprovedLimit);
                if (input?.IsGarrison == true)
                {
                    if (input.Settlement?.OwnerClan == plan.Clan)
                        input.Settlement.SetGarrisonWagePaymentLimit(approved);
                }
                else if (input?.Party?.IsActive == true &&
                    input.Party.ActualClan == plan.Clan)
                    input.Party.SetWagePaymentLimit(approved);
            }
        }
    }
}
