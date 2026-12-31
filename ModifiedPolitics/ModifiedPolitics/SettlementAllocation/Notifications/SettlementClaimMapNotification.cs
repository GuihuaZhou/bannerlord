// Settlement claim notice. The native information manager owns its saved lifetime.
using ModifiedPolitics.SettlementAllocation.Coordinators;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace ModifiedPolitics.SettlementAllocation.Notifications
{
    public sealed class SettlementClaimMapNotification : InformationData
    {
        [SaveableProperty(1)]
        public Settlement Settlement { get; private set; }

        internal SettlementClaimMapNotification(Settlement settlement, Kingdom kingdom)
            : base(Describe(settlement, kingdom))
        {
            Settlement = settlement;
        }

        public override TextObject TitleText => new TextObject("{=MP_ParticipationTitle}Participate in fief voting");
        public override string SoundEventPath => "event:/ui/notification/kingdom_decision";

        /// <summary>Reads the restored campaign state when the native manager validates saved notices.</summary>
        public override bool IsValid()
        {
            var coordinator = SettlementAllocationCoordinator.Current;
            return Settlement != null && (coordinator == null || coordinator.IsClaimNoticeValid(Settlement));
        }

        private static TextObject Describe(Settlement settlement, Kingdom kingdom)
        {
            var text = new TextObject("{=MP_ParticipationPrompt}{KINGDOM} will allocate {SETTLEMENT}. Will your clan compete for it?");
            text.SetTextVariable("KINGDOM", kingdom.Name);
            text.SetTextVariable("SETTLEMENT", settlement.Name);
            return text;
        }
    }
}
