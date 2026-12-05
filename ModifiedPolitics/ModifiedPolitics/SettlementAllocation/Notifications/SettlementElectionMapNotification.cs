// The native information manager owns formal vote notices and saves the native decision reference.
using ModifiedPolitics.SettlementAllocation.Coordinators;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace ModifiedPolitics.SettlementAllocation.Notifications
{
    public sealed class SettlementElectionMapNotification : InformationData
    {
        [SaveableProperty(1)]
        public SettlementClaimantDecision Decision { get; private set; }

        internal SettlementElectionMapNotification(SettlementClaimantDecision decision) : base(Describe(decision)) =>
            Decision = decision;

        public override TextObject TitleText => new TextObject("{=MP_ElectionTitle}Fief allocation");
        public override string SoundEventPath => "event:/ui/notification/kingdom_decision";

        /// <summary>Checks the live decision without forcing a tally rebuild during save loading.</summary>
        public override bool IsValid()
        {
            var coordinator = SettlementAllocationCoordinator.Current;
            return Decision != null && (coordinator == null || coordinator.IsElectionNoticeValid(Decision));
        }

        internal TextObject DescribeCurrent() => Describe(Decision);

        private static TextObject Describe(SettlementClaimantDecision decision)
        {
            var text = new TextObject("{=MP_ElectionNotice}{KINGDOM} is allocating {SETTLEMENT}. Open the council to participate. Time remaining: {DAYS} days.");
            text.SetTextVariable("KINGDOM", decision.Kingdom.Name);
            text.SetTextVariable("SETTLEMENT", decision.Settlement.Name);
            text.SetTextVariable("DAYS", System.Math.Max(0f, decision.TriggerTime.RemainingDaysFromNow).ToString("0.#"));
            return text;
        }
    }
}
