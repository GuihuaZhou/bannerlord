// Joiner, evaluator and organization decisions have separate responsibilities. No implicit score thresholds.
using System;
using ModifiedPolitics.PoliticalBloc.Domain;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    internal interface IBlocAdmissionDecisionModel
    {
        /// <summary>Choose how members decide. The first implementation delegates to the current leader.</summary>
        BlocDecisionResult Evaluate(BlocContext context);
    }

    internal sealed class BlocJoinWillingnessModel
    {
        private readonly Func<BlocContext, BlocDecisionResult> _score;
        internal BlocJoinWillingnessModel(Func<BlocContext, BlocDecisionResult> score) => _score = score;
        /// <summary>Compare invited founders and existing groups with the same preference model.</summary>
        internal BlocDecisionResult Evaluate(BlocContext context) => _score(context);
    }

    internal sealed class BlocAdmissionWillingnessModel
    {
        private readonly Func<BlocContext, string, BlocDecisionResult> _score;
        internal BlocAdmissionWillingnessModel(Func<BlocContext,string,BlocDecisionResult> score) => _score = score;
        /// <summary>Evaluate a single decision maker for both invitations and live admission.</summary>
        internal BlocDecisionResult Evaluate(BlocContext context, string voter) => _score(context, voter);
    }

    internal sealed class LeaderAdmissionDecisionModel : IBlocAdmissionDecisionModel
    {
        private readonly BlocAdmissionWillingnessModel _willingness;
        internal LeaderAdmissionDecisionModel(BlocAdmissionWillingnessModel model) => _willingness = model;
        /// <summary>Only the current leader makes the initial admission decision.</summary>
        public BlocDecisionResult Evaluate(BlocContext context) => _willingness.Evaluate(context, context.Target.Leader);
    }

    internal sealed class BlocPolicies
    {
        internal readonly ClanPoliticalWillingnessModel Intent;
        internal readonly ClanBlocRelationModel Relations;
        internal readonly BlocJoinWillingnessModel Join;
        internal readonly IBlocAdmissionDecisionModel Admission;

        /// <summary>Same gates for invitations and entry. Replacing the voting rule does not modify the weekly engine.</summary>
        internal BlocPolicies(Func<IntentContext, BlocDecisionResult> intent, Func<BlocContext, double?> aggregate,
            Func<BlocContext, BlocDecisionResult> join, IBlocAdmissionDecisionModel decision)
        {
            Intent = new ClanPoliticalWillingnessModel(intent);
            Relations = new ClanBlocRelationModel(aggregate);
            Join = new BlocJoinWillingnessModel(join);
            Admission = decision;
        }

        /// <summary>Never substitute zero scores, random draws or the old payoff model for unfinished formulas.</summary>
        internal static BlocPolicies Campaign() => new BlocPolicies(
            context => BlocDecisionResult.Pending(),
            BlocMemberWeightModel.AggregateRelation,
            context => BlocDecisionResult.Pending(),
            new LeaderAdmissionDecisionModel(new BlocAdmissionWillingnessModel(
                (context, voter) => BlocDecisionResult.Pending())));
    }
}
