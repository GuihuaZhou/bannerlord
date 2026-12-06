// Schedules exile work outside native callbacks. All queues belong to this campaign.
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedDiplomacy.Clans
{
    public sealed class ExiledClanRealignmentBehavior : CampaignBehaviorBase
    {
        private readonly HashSet<Clan> _peace = new HashSet<Clan>();
        private readonly HashSet<Clan> _join = new HashSet<Clan>();
        private readonly HashSet<Clan> _known = new HashSet<Clan>();
        private readonly HashSet<Clan> _noTarget = new HashSet<Clan>();
        private readonly HashSet<Clan> _joinedToday = new HashSet<Clan>();
        private readonly HashSet<(Clan, Kingdom)> _peaceToday = new HashSet<(Clan, Kingdom)>();
        private int _day = -1;

        /// <summary>Queues work after native event dispatch, independent of listener order.</summary>
        public override void RegisterEvents()
        {
            CampaignEvents.DailyTickClanEvent.AddNonSerializedListener(this, Daily);
            CampaignEvents.TickEvent.AddNonSerializedListener(this, Tick);
            CampaignEvents.OnGameLoadFinishedEvent.AddNonSerializedListener(this, Load);
            CampaignEvents.OnClanChangedKingdomEvent.AddNonSerializedListener(this, KingdomChanged);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OwnerChanged);
            CampaignEvents.WarDeclared.AddNonSerializedListener(this, WarDeclared);
        }

        public override void SyncData(IDataStore dataStore) { }

        private void Load()
        {
            _peace.Clear();
            _join.Clear();
            _known.Clear();
            _noTarget.Clear();
            _joinedToday.Clear();
            _peaceToday.Clear();
            _day = -1;
            foreach (Clan clan in Clan.All.Where(ExiledClanPolicy.IsExiledClan))
            {
                _known.Add(clan);
                _peace.Add(clan);
            }
            ExiledClanDiagnostics.Info("LoadSummary", null, details: $"queued={_peace.Count}");
        }

        private void Track(Clan clan, string trigger)
        {
            if (clan == null)
                return;
            if (ExiledClanPolicy.IsExiledClan(clan))
            {
                if (_known.Add(clan))
                    ExiledClanDiagnostics.Info("Entered", clan, details: $"trigger={trigger}");
                _peace.Add(clan);
            }
            else
            {
                _peace.Remove(clan);
                _join.Remove(clan);
                _noTarget.Remove(clan);
                if (_known.Remove(clan))
                    ExiledClanDiagnostics.Info("Exited", clan, clan.Kingdom, $"trigger={trigger}");
            }
        }

        private void Daily(Clan clan)
        {
            Track(clan, "Daily");
            if (ExiledClanPolicy.IsExiledClan(clan))
                _join.Add(clan);
        }

        private void KingdomChanged(Clan clan, Kingdom previous, Kingdom next,
            ChangeKingdomAction.ChangeKingdomActionDetail detail, bool notification) =>
            Track(clan, detail.ToString());

        private void OwnerChanged(Settlement settlement, bool openToClaim, Hero owner, Hero previous,
            Hero capturer, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            Track(owner?.Clan, detail.ToString());
            Track(previous?.Clan, detail.ToString());
        }

        private void WarDeclared(IFaction first, IFaction second, DeclareWarAction.DeclareWarDetail detail)
        {
            if (first is Clan attacking && second is Kingdom)
                Track(attacking, "WarDeclared");
            if (second is Clan defending && first is Kingdom)
                Track(defending, "WarDeclared");
        }

        private void Tick(float elapsed)
        {
            if (_peace.Count == 0 && _join.Count == 0)
                return;

            int day = (int)CampaignTime.Now.ToDays;
            if (day != _day)
            {
                _day = day;
                _joinedToday.Clear();
                _peaceToday.Clear();
            }

            Clan[] peace = _peace.ToArray();
            Clan[] join = _join.ToArray();
            _peace.Clear();
            _join.Clear();
            foreach (Clan clan in peace)
                ExiledClanActions.MakePeace(clan, _peaceToday);
            foreach (Clan clan in join)
            {
                if (ExiledClanPolicy.CanAttemptRealignment(clan) && _joinedToday.Add(clan))
                    ExiledClanActions.Join(clan, _noTarget);
            }
        }
    }
}
