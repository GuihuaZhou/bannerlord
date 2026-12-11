// Financial disband lifecycle owner. This campaign-scoped marker distinguishes
// approved fiscal disbands from ordinary native disbands so specialized cargo
// and prisoner settlement never leaks into unrelated gameplay.
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.CampaignBehaviors;

namespace ModifiedArmy.ForceManagement.Behaviors
{
    public sealed class FinancialDisbandBehavior : CampaignBehaviorBase
    {
        private Dictionary<string, int> _approved = new();

        public override void RegisterEvents()
        {
            CampaignEvents.OnGameLoadFinishedEvent.AddNonSerializedListener(
                this, OnLoaded);
            CampaignEvents.OnPartyDisbandedEvent.AddNonSerializedListener(
                this, OnDisbanded);
            CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(
                this, OnDestroyed);
            CampaignEvents.OnPartyDisbandCanceledEvent.AddNonSerializedListener(this, Remove);
        }

        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData("modifiedarmy_financial_disband_v1",
                ref _approved);
            _approved ??= new Dictionary<string, int>();
        }

        public bool IsApproved(MobileParty party) => party != null &&
            _approved.ContainsKey(party.StringId);

        public bool HasActiveForClan(Clan clan)
        {
            if (clan == null) return false;
            return MobileParty.All.Any(party => party?.ActualClan == clan &&
                party.IsActive && IsNativeDisbanding(party) && IsApproved(party));
        }

        /// <summary>Native waiting-to-disband is already an active lifecycle, before IsDisbanding changes.</summary>
        internal static bool IsNativeDisbanding(MobileParty party) => party != null &&
            (party.IsDisbanding || Campaign.Current?.GetCampaignBehavior<IDisbandPartyCampaignBehavior>()?.IsPartyWaitingForDisband(party) == true);

        public void Approve(MobileParty party)
        {
            if (party == null) return;
            _approved[party.StringId] = Campaign.Current == null ? 0 :
                (int)CampaignTime.Now.ToDays;
        }

        /// <summary>Removes only an approval for which native start never occurred.</summary>
        internal void RemoveUnstarted(MobileParty party)
        {
            if (party != null && !IsNativeDisbanding(party)) Remove(party);
        }

        private void OnDisbanded(MobileParty party, Settlement settlement) =>
            Remove(party);
        private void OnDestroyed(MobileParty party, PartyBase destroyer) =>
            Remove(party);

        /// <summary>
        /// Drops stale StringId markers after load. The native disband flag and
        /// live party identity remain authoritative; an old approval must never
        /// attach to a later party that happens to reuse the same identifier.
        /// </summary>
        private void OnLoaded()
        {
            HashSet<string> live = new HashSet<string>(MobileParty.All
                .Where(party => party != null && party.IsActive &&
                    IsNativeDisbanding(party))
                .Select(party => party.StringId));
            foreach (string id in _approved.Keys
                .Where(id => !live.Contains(id)).ToList())
                _approved.Remove(id);
        }

        private void Remove(MobileParty party)
        {
            if (party != null) _approved.Remove(party.StringId);
        }
    }
}
