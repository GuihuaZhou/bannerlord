// Player diplomacy commands. The campaign ledger owns membership, native GiveGoldAction owns both balances.
using System;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Coordinators;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace ModifiedPolitics.PoliticalBloc.Services
{
    internal enum InviteResult { Joined, Declined, Changed, PaymentError }

    internal sealed class PlayerBlocService
    {
        private readonly PoliticalBlocService _store;
        internal PlayerBlocService(PoliticalBlocService store) => _store = store;

        /// <summary>Use the configured founding gates without imposing the AI's decision to seek a partner.</summary>
        internal string CreationBlock()
        {
            var player = Clan.PlayerClan;
            var k = player?.Kingdom;
            if (!PoliticalBlocEligibilityModel.Valid(player, k) || player.Leader != Hero.MainHero ||
                _store.Pending(k.StringId) || k.RulingClan == player) return "Unavailable";
            if (_store.Find(player.StringId) != null) return "Member";
            if (_store.Cooling(player.StringId)) return "Cooldown";
            if (!_store.HasRoom(k.StringId)) return "Full";
            if (player.Tier < _store.Rules.Tier || !(player.Influence > _store.Rules.Influence)) return "Standing";
            return null;
        }

        /// <summary>Recheck after any time spent viewing the screen.</summary>
        internal bool Create() => CreationBlock() == null && _store.TryCreatePlayerBloc(
            Clan.PlayerClan.Kingdom.StringId, Clan.PlayerClan.StringId, CampaignTime.Now);

        private bool Valid(Clan target, Kingdom k) => PoliticalBlocEligibilityModel.Valid(Clan.PlayerClan, k)
            && PoliticalBlocEligibilityModel.Valid(target, k) && target != Clan.PlayerClan
            && target.Leader?.IsAlive == true && !_store.Pending(k.StringId) && _store.Free(target.StringId);

        /// <summary>Capture native inputs once per dialog or submission. Dragging never runs a weekly turn.</summary>
        internal PlayerInvitation Preview(Clan target)
        {
            var offer = new PlayerInvitation();
            var player = Clan.PlayerClan;
            var k = player?.Kingdom;
            if (!PoliticalBlocEligibilityModel.Valid(target, k) || _store.Pending(k.StringId)) return offer;
            var realm = PoliticalBlocAiCoordinator.Capture(k, _store, null);
            if (!realm.Available(target.StringId)) return offer;
            var applicant = realm.Clans[target.StringId];
            var policies = BlocPolicies.Campaign();
            double fraction = BlocExpansionModel.IndependentFraction(applicant.Power,
                realm.Clans.Values.Where(c => _store.Find(c.Id) == null).Sum(c => c.Power));
            offer.Intent = policies.Intent.Evaluate(applicant, _store.Rules, _store.HasRoom(k.StringId), fraction).Intent;
            offer.WantsLand = applicant.FiefDemand > .5;
            offer.Wealth = applicant.Gold;
            var bloc = _store.Find(player.StringId);
            if (bloc?.LeaderClanId != player.StringId || player.Leader != Hero.MainHero)
            {
                offer.Block = "Leader";
                return offer;
            }
            if (_store.Cooling(target.StringId)) { offer.Block = "Cooldown"; return offer; }
            if (!Valid(target, k) || bloc.KingdomId != k.StringId) return offer;
            var members = _store.Members(bloc);
            if (!members.All(realm.Available)) return offer;
            offer.BlocId = bloc.BlocId;
            var context = new BlocContext(realm, applicant, new BlocTarget(player.StringId, members, false),
                _store.Rules, fraction);
            // The player supplies the chair's consent. The invited clan has the same vetoes as an AI applicant.
            var result = policies.Assess(context, applicant: true).Result;
            offer.Decision = result;
            offer.Block = result.IsEligible ? null : result.Reason;
            return offer;
        }

        /// <summary>Validate the exact offer, attach once, then pay once. Native trade callbacks run after
        /// both balances change. Never replay payment or membership when a listener throws.</summary>
        internal InviteResult Submit(Clan target, Hero recipient, string blocId, int gift)
        {
            var payer = Hero.MainHero;
            var k = Clan.PlayerClan?.Kingdom;
            if (gift < 0 || !Valid(target, k) || target.Leader != recipient || recipient == payer ||
                gift > payer.Gold || recipient.Gold > int.MaxValue - gift) return InviteResult.Changed;
            var offer = Preview(target);
            if (offer.Block != null || offer.BlocId != blocId) return InviteResult.Changed;
            if (offer.Margin(gift) < 0) return InviteResult.Declined;
            string leader = Clan.PlayerClan.StringId;
            var bloc = _store.Find(leader);
            if (bloc == null || !_store.TryAdmit(k.StringId, leader, target.StringId, bloc, CampaignTime.Now,
                () => Valid(target, k) && target.Leader == recipient && payer.Gold >= gift)) return InviteResult.Changed;
            if (gift > 0)
            {
                try { GiveGoldAction.ApplyBetweenCharacters(payer, recipient, gift, true); }
                catch (Exception ex)
                {
                    PoliticalBlocDiagnostics.Error(k, ex);
                    return InviteResult.PaymentError;
                }
            }
            return InviteResult.Joined;
        }
    }
}
