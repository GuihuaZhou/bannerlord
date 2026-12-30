// Transient offer measured against the existing applicant score. No changes to AI or persisted weights.
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.ClanCooperation.Models;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    internal sealed class PlayerInvitation
    {
        internal Intention? Intent;
        internal bool WantsLand;
        internal int Wealth;
        internal string Block = "Unavailable";
        internal BlocDecisionResult Decision;
        internal string BlocId;

        /// <summary>Use the council's immediate cash utility with the recipient clan's current wealth.</summary>
        internal double Bonus(int gift) => ClanGiftModel.Bonus(gift, Wealth, periodic: false);

        /// <summary>Hard vetoes and unmeasured factors never become purchasable.</summary>
        internal double Margin(int gift) => Block == null && gift >= 0 && Decision?.IsEligible == true
            ? Decision.Score.Value - Decision.Factors["Threshold"] + Bonus(gift)
            : double.NegativeInfinity;
    }
}
