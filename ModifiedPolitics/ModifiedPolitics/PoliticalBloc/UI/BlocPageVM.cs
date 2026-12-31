// Kingdom roster and contact dialog. Only explicit actions request changes from PoliticalBlocBehavior.
using System;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.PoliticalBloc.Behaviors;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.SettlementAllocation.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.Core.ViewModelCollection.Information;

namespace ModifiedPolitics.PoliticalBloc.UI
{
    public sealed class BlocPageVM : ViewModel
    {
        [DataSourceProperty] public MBBindingList<BlocRowVM> Rows { get; } = new MBBindingList<BlocRowVM>();
        [DataSourceProperty] public BlocRowVM Selected { get; private set; }
        [DataSourceProperty] public bool HasSelection => Selected != null;
        [DataSourceProperty] public bool Unavailable => !HasSelection;
        [DataSourceProperty] public string Status => new TextObject("{=MP_BlocWaiting}Faction information is currently unavailable.").ToString();

        private readonly PoliticalBlocBehavior _behavior;
        [DataSourceProperty] public string CreateText => new TextObject("{=MP_BlocCreate}Create faction").ToString();
        [DataSourceProperty] public bool CanCreate => _behavior != null && _behavior.CreationBlock() == null;
        [DataSourceProperty] public HintViewModel CreateHint => new HintViewModel(
            BlocInvitationVM.Reason(_behavior == null ? "Unavailable" : _behavior.CreationBlock()));
        [DataSourceProperty] public BlocInvitationVM Dialog { get; private set; }
        [DataSourceProperty] public bool Talking => Dialog != null;

        private readonly KingdomDecisionsVM _host;
        [DataSourceProperty] public bool ShowingDecisions { get; private set; }
        [DataSourceProperty] public bool CanShowDecisions => Selected?.HasChair == true;
        [DataSourceProperty] public bool ShowingMembers => !ShowingDecisions;
        [DataSourceProperty] public string MembersText => new TextObject("{=MP_BlocMemberClans}Member clans").ToString();
        [DataSourceProperty] public string DecisionsText => Agenda?.HasIssue == true
            ? new TextObject("{=MP_BlocCount}Faction decisions ({N})").SetTextVariable("N", Agenda.Issues.Count).ToString()
            : new TextObject("{=MP_BlocAgenda}Faction decisions").ToString();

        // Without the native tab frame, dim the inactive label to reinforce the brush's subtle color change.
        [DataSourceProperty] public float MembersAlpha => ShowingMembers ? 1f : 0.62f;
        [DataSourceProperty] public float DecisionsAlpha => ShowingDecisions ? 1f : 0.62f;
        [DataSourceProperty] public BlocAgendaVM Agenda { get; private set; }

        /// <summary>Return to the roster without changing the selected faction.</summary>
        public void ExecuteMembers() => SwitchTab(false);

        /// <summary>Read the current queue without preparing or committing a ballot.</summary>
        public void ExecuteDecisions() => SwitchTab(true);

        private void SwitchTab(bool decisions)
        {
            if (Talking || Selected == null) return;
            ShowingDecisions = decisions && Selected.HasChair;
            RefreshAgenda();
            OnPropertyChanged(nameof(CanShowDecisions));
            OnPropertyChanged(nameof(ShowingMembers));
            OnPropertyChanged(nameof(ShowingDecisions));
            OnPropertyChanged(nameof(MembersAlpha));
            OnPropertyChanged(nameof(DecisionsAlpha));
        }

        /// <summary>Update the count after the election closes without switching the visible section.</summary>
        internal void RefreshAgenda()
        {
            if (Selected == null || Talking) return;
            Agenda = new BlocAgendaVM(Selected, _host);
            OnPropertyChangedWithValue(Agenda, nameof(Agenda));
            OnPropertyChanged(nameof(DecisionsText));
        }

        /// <summary>Preserve the open tab when the kingdom overlay refreshes after voting.</summary>
        internal BlocPageVM(string previous, KingdomDecisionsVM host, bool decisions)
        {
            _host = host;
            ShowingDecisions = decisions;
            _behavior = Campaign.Current?.GetCampaignBehavior<PoliticalBlocBehavior>();
            Load(previous);
        }

        /// <summary>Rebuild after commands without advancing the weekly AI or changing save data.</summary>
        private void Load(string previous)
        {
            var player = Clan.PlayerClan;
            var kingdom = player?.Kingdom;
            var behavior = _behavior;
            if (behavior?.CanDisplayRosters(kingdom) != true) return;
            try
            {
                var clans = kingdom.Clans.Where(c => PoliticalBlocEligibilityModel.Valid(c, kingdom)).ToArray();
                var snapshot = ClanPoliticalPowerSnapshot.CaptureCurrent(clans,
                    new SettlementClaimValueModel().CalculateSettlementEconomicValue);
                var power = clans.ToDictionary(c => c, c => snapshot.Share(c));
                var groups = behavior.MeetingRosters(kingdom, clans).Where(g => g.Length > 0)
                    .OrderByDescending(g => g[0] == kingdom.RulingClan)
                    .ThenByDescending(g => g.Sum(c => power[c])).ToList();
                // Exclude the player only from independent contacts, never from the power snapshot or a real bloc.
                var independent = clans.Except(groups.SelectMany(g => g)).Where(c => c != player).ToArray();
                var preferred = groups.FirstOrDefault(g => g.Contains(player));
                groups.Add(independent);
                foreach (var group in groups)
                {
                    var chair = group == independent ? null : group[0];
                    Rows.Add(new BlocRowVM(kingdom, chair, group, power, Select,
                        target => OpenContact(target, snapshot.Relative(target) * 100)));
                }
                Select(Rows.FirstOrDefault(r => r.Key == previous) ??
                       Rows.FirstOrDefault(r => r.Key == preferred?.First().StringId) ?? Rows.Last());
            }
            catch (Exception ex)
            {
                Rows.Clear();
                Selected = null;
                PoliticalBlocDiagnostics.Error(kingdom, ex);
            }
        }

        /// <summary>Found directly without asking for a partner or a second confirmation.</summary>
        public void ExecuteCreate()
        {
            if (Talking || !CanCreate) return;
            if (_behavior.CreatePlayerBloc()) RefreshRoster();
        }

        private void RefreshRoster()
        {
            Rows.Clear();
            Selected = null;
            Load(Clan.PlayerClan?.StringId);
            OnPropertyChanged(nameof(Selected));
            OnPropertyChanged(nameof(CanCreate));
            OnPropertyChanged(nameof(CreateHint));
            OnPropertyChanged(nameof(HasSelection));
            OnPropertyChanged(nameof(Unavailable));
        }

        /// <summary>Both independent and affiliated clans share the same negotiation panel. Its offer expires with the screen.</summary>
        private void OpenContact(Clan target, double relativePower)
        {
            if (Talking || target == Clan.PlayerClan) return;
            Dialog = new BlocInvitationVM(_behavior, target, Selected, relativePower, changed =>
            {
                Dialog = null;
                OnPropertyChanged(nameof(Talking));
                OnPropertyChanged(nameof(Dialog));
                if (changed) RefreshRoster();
            });
            OnPropertyChanged(nameof(Dialog));
            OnPropertyChanged(nameof(Talking));
        }

        /// <summary>Keep the selected list highlight and the detail binding on the same row.</summary>
        private void Select(BlocRowVM row)
        {
            if (Selected == row) return;
            Selected?.SetHighlight(false);
            Selected = row;
            row.SetHighlight(true);
            SwitchTab(ShowingDecisions);
            OnPropertyChangedWithValue(row, nameof(Selected));
        }
    }
}
