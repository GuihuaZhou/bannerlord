// One independent-clan contact. Local preview changes no balances; only Submit reaches the campaign service.
using System;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Behaviors;
using ModifiedPolitics.PoliticalBloc.Config;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedPolitics.PoliticalBloc.UI
{
    public sealed class BlocInvitationVM : ViewModel
    {
        private readonly Clan _target;
        private readonly Hero _recipient;
        private readonly PoliticalBlocBehavior _behavior;
        private readonly Action<bool> _close;
        private readonly PlayerInvitation _offer;
        private int _gift;
        private bool _submitting;
        private InviteResult? _result;
        private static string T(string source) => new TextObject(source).ToString();

        internal BlocInvitationVM(PoliticalBlocBehavior behavior, Clan target, Action<bool> close)
        {
            _target = target;
            _recipient = target.Leader;
            _behavior = behavior;
            _close = close;
            _offer = behavior.Preview(target);
            Balance = Math.Max(0, Hero.MainHero.Gold);
        }

        /// <summary>Explain eligibility without exposing raw veto codes.</summary>
        internal static TextObject Reason(string code) => code switch
        {
            null => new TextObject("{=MP_BlocCreateHelp}Create a faction led by your clan."),
            "Cooldown" => new TextObject("{=MP_BlocCooling}This clan must wait after leaving its last faction."),
            "Member" => new TextObject("{=MP_BlocAlready}Your clan already belongs to a faction."),
            "Full" => new TextObject("{=MP_BlocFull}This kingdom has reached its faction limit."),
            "Standing" => new TextObject("{=MP_BlocStanding}Requires clan tier {T} or higher and more than {I} influence.")
                .SetTextVariable("T", BlocConfiguration.Current.Tier)
                .SetTextVariable("I", BlocConfiguration.Current.Influence.ToString("0.##")),
            "Leader" => new TextObject("{=MP_BlocNeedLeader}Only a faction leader can invite a clan."),
            "HostileLeader" => new TextObject("{=MP_BlocHostileHead}The clan is hostile to your leading clan."),
            "HostileBloc" => new TextObject("{=MP_BlocHostileGroup}The clan is hostile to your faction."),
            _ => new TextObject("{=MP_BlocNotReady}This action is currently unavailable.")
        };

        [DataSourceProperty] public string Title => new TextObject("{=MP_BlocTalkTo}Talk to {CLAN}")
            .SetTextVariable("CLAN", _target.Name).ToString();
        [DataSourceProperty] public bool Offering { get; private set; }
        [DataSourceProperty] public bool CanAct => !_submitting && !_result.HasValue && _offer.Block == null;
        [DataSourceProperty] public bool Finished => _result.HasValue;
        [DataSourceProperty] public bool ShowTopics => !Finished && !Offering;
        [DataSourceProperty] public string Topics => T("{=MP_BlocTopics}Negotiation topics");
        [DataSourceProperty] public string Heading => Finished ? T("{=MP_BlocOutcome}Invitation result")
            : Offering ? T("{=MP_BlocWillingness}Willingness to join") : T("{=MP_BlocStance}Political outlook");
        [DataSourceProperty] public string ActionText => Offering ? T("{=MP_BlocSubmit}Send invitation") : T("{=MP_BlocInvite}Invite to join");
        [DataSourceProperty] public string BackText => Finished ? T("{=MP_BlocDone}Done") : T("{=MP_BlocBack}Back");
        [DataSourceProperty] public int Balance { get; }
        [DataSourceProperty] public int SliderMax => Math.Max(1, Balance);
        [DataSourceProperty] public bool HasGold => Balance > 0;
        [DataSourceProperty] public string GiftLabel => T("{=MP_BlocGiftLabel}Gift in denars");

        [DataSourceProperty] public bool HasGift => Gift > 0;
        [DataSourceProperty] public string GiftEffect => Gift == 0 ? string.Empty :
            T("{=MP_BlocGiftEffect}Your gift increases the clan's willingness to join.");
        [DataSourceProperty] public string Money => new TextObject("{=MP_BlocMoney}Available funds: {N}")
            .SetTextVariable("N", Balance).ToString();
        [DataSourceProperty] public string Terms => T("{=MP_BlocTerms}Payment is made only if the clan joins.");
        [DataSourceProperty] public int Gift
        {
            get => _gift;
            set
            {
                if (!Offering || _submitting) return;
                int amount = Math.Max(0, Math.Min(value, Balance));
                if (_gift == amount) return;
                _gift = amount;
                OnPropertyChangedWithValue(amount, nameof(Gift));
                OnPropertyChanged(nameof(Feedback));
                OnPropertyChanged(nameof(HasGift));
                OnPropertyChanged(nameof(GiftEffect));
            }
        }

        [DataSourceProperty] public string Feedback
        {
            get
            {
                if (Finished) return _result switch
                {
                    InviteResult.Joined => new TextObject("{=MP_BlocAccepted}{CLAN} joined your faction. Gift paid: {N} denars.")
                        .SetTextVariable("CLAN", _target.Name).SetTextVariable("N", Gift).ToString(),
                    InviteResult.Declined => T("{=MP_BlocRejected}The clan declined. No payment was made."),
                    InviteResult.PaymentError => T("{=MP_BlocPaymentError}The clan joined, but payment raised an error. Check both balances."),
                    _ => T("{=MP_BlocChanged}The offer is no longer valid. Reopen negotiations.")
                };
                if (_offer.Block != null) return Reason(_offer.Block).ToString();
                if (!Offering) return string.Empty;
                double margin = _offer.Margin(Gift);
                return T(margin >= 10 ? "{=MP_BlocKeen}Eager to join" :
                    margin >= 0 ? "{=MP_BlocReady}Willing to join" :
                    margin >= -10 ? "{=MP_BlocUnsure}Hesitant" :
                    margin >= -25 ? "{=MP_BlocReluctant}Reluctant" : "{=MP_BlocFirm}Strongly opposed");
            }
        }

        [DataSourceProperty] public string Details
        {
            get
            {
                if (Finished) return string.Empty;
                if (Offering) return string.Join(Environment.NewLine, _offer.Decision.Factors
                    .Where(p => p.Key != "Threshold" && Math.Abs(p.Value) > .001)
                    .OrderByDescending(p => Math.Abs(p.Value)).Take(4)
                    .Select(p => new TextObject(p.Value > 0 ? "{=MP_BlocFor}+ {FACTOR}" : "{=MP_BlocAgainst}− {FACTOR}")
                        .SetTextVariable("FACTOR", Factor(p.Key)).ToString()));
                var intent = _offer.Intent switch
                {
                    Intention.FoundBloc => "{=MP_BlocAmbitious}• Wants to lead a new faction.",
                    Intention.SeekMembership => "{=MP_BlocSeeking}• Seeks a faction to join.",
                    Intention.Independent => "{=MP_BlocAutonomy}• Prefers to remain independent.",
                    _ => "{=MP_BlocUnknown}No clear political position."
                };
                return _offer.WantsLand ? string.Join(Environment.NewLine, T(intent),
                    T("{=MP_BlocLand}• Wants more land.")) : T(intent);
            }
        }

        private static string Factor(string key) => T(key switch
        {
            "Leadership" => "{=MP_PBV2_Leadership}leadership",
            "Protection" => "{=MP_PBV2_Protection}protection",
            "Resistance" => "{=MP_PBV2_Resistance}relationship resistance",
            "RoyalBonus" => "{=MP_PBV2_RoyalBonus}royal advantage",
            "Kinship" => "{=MP_PBV2_Kinship}clan lineage",
            "Ideology" => "{=MP_PBV2_Ideology}ideology",
            "Culture" => "{=MP_PBV2_Culture}culture",
            "Diplomacy" => "{=MP_PBV2_Diplomacy}diplomacy",
            "Enemies" => "{=MP_PBV2_Enemies}enemies",
            "Friends" => "{=MP_PBV2_Friends}common friends",
            _ => "{=MP_PBV2_Rivalries}conflicting loyalties"
        });

        /// <summary>Adjust the draft only, guarding against arithmetic overflow.</summary>
        public void ExecuteIncrease() => Gift += Math.Min(100, Balance - Gift);
        /// <summary>Allow a gift-free invitation.</summary>
        public void ExecuteDecrease() => Gift -= 100;

        /// <summary>The first click changes pages, the second requests exactly one campaign decision.</summary>
        public void ExecuteAction()
        {
            if (!CanAct) return;
            if (!Offering) Offering = true;
            else
            {
                _submitting = true;
                _result = _behavior.Invite(_target, _recipient, _offer.BlocId, Gift);
                Offering = false;
                _submitting = false;
            }
            RefreshStage();
        }

        /// <summary>Discard a draft or close the completed invitation and refresh its owning roster.</summary>
        public void ExecuteBack()
        {
            if (_submitting) return;
            if (!Offering) { _close(Finished && _result != InviteResult.Declined); return; }
            Gift = 0;
            Offering = false;
            RefreshStage();
        }

        private void RefreshStage()
        {
            foreach (string name in new[] { nameof(Offering), nameof(Details), nameof(Heading), nameof(Feedback),
                nameof(ActionText), nameof(BackText), nameof(ShowTopics), nameof(CanAct) })
                OnPropertyChanged(name);
        }
    }
}
