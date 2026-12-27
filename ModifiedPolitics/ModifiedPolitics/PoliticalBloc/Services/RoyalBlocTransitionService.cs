// Election-aware transition planner. Only PoliticalBlocService mutates the persistent roster.
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.PoliticalBloc.Services
{
    internal sealed class RoyalBlocTransitionService
    {
        private readonly PoliticalBlocService _store;
        internal RoyalBlocTransitionService(PoliticalBlocService store) => _store = store;

        /// <summary>Abdication can appoint a temporary ruler before the selection decision is added.</summary>
        internal void Changed(Kingdom k, Clan previous)
        {
            if (k == null || k.IsEliminated || previous == k.RulingClan) return;
            _store.BeginTransition(k.StringId, previous?.StringId);
        }

        /// <summary>Resolve against the final native owner, never an election sponsor or a nominee.</summary>
        internal void Resolve(Kingdom k, bool electionEnded = false)
        {
            if (k == null || k.IsEliminated) return;
            var ruler = k.RulingClan;
            if (!PoliticalBlocEligibilityModel.Valid(ruler, k) || ruler.Leader?.IsAlive != true) return;
            if (!electionEnded && k.UnresolvedDecisions.OfType<KingSelectionKingdomDecision>().Any()) return;
            _store.Settle(k.StringId, ruler.StringId, CampaignTime.Now);
        }
    }
}
