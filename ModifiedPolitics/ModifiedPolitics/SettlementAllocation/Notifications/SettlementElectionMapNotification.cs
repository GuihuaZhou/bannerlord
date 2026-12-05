// The native information manager owns formal vote notices and saves the native decision reference.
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

        private SettlementElectionMapNotification() : base(new TextObject("")) { }

        public override TextObject TitleText => new TextObject("{=MP_ElectionTitle}Fief allocation");
        public override string SoundEventPath => "event:/ui/notification/kingdom_decision";

        /// <summary>Discards obsolete notices during native load while preserving saved type identity.</summary>
        public override bool IsValid() => false;
    }
}