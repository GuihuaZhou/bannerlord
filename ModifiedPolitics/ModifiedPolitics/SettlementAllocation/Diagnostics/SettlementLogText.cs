// Settlement diagnostics translate recorded outcomes only. Do not expose native identifiers, paths or raw exception data.
using System;
using System.Linq;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementAllocation.Diagnostics
{
    internal static class SettlementLogText
    {
        internal static string Join(System.Collections.Generic.IEnumerable<string> values) =>
            string.Join(new TextObject("{=MP_FiefLogSeparator}, ").ToString(), values);

        /// <summary>Translate the stored decision code at the log boundary, without changing the solver or its callers.</summary>
        internal static string Reason(string code)
        {
            const string withdrawal = "WithdrawClaim/";
            if (code != null && code.StartsWith(withdrawal, StringComparison.Ordinal))
                code = code.Substring(withdrawal.Length);
            const string rejected = "NoSelectableRuling: ";
            if (code != null && code.StartsWith(rejected, StringComparison.Ordinal))
            {
                var options = code.Substring(rejected.Length).Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries);
                return new TextObject("{=MP_FiefLogNoRuling}All options rejected: {OPTIONS}")
                    .SetTextVariable("OPTIONS", Join(options.Select(RejectedOption))).ToString();
            }
            return new TextObject(Description(code) ?? "{=MP_FiefLogUnknown}Reason unavailable").ToString();
        }

        // This failure contains display names and stable restriction codes, not a serialized election.
        private static string RejectedOption(string option)
        {
            int split = option.LastIndexOf('=');
            if (split <= 0) return Reason(null);
            return new TextObject("{=MP_FiefLogRejected}{CLAN}: {WHY}")
                .SetTextVariable("CLAN", option.Substring(0, split))
                .SetTextVariable("WHY", Reason(option.Substring(split + 1))).ToString();
        }

        /// <summary>Use known failure reasons and the first available source line instead of a raw stack trace.</summary>
        internal static string Failure(Exception exception)
        {
            var root = exception.GetBaseException();
            string message = root.Message;
            int split = message.IndexOf(':');
            string description = Description(split < 0 ? message : message.Substring(0, split));
            string detail = new TextObject(description ?? (root switch
            {
                NullReferenceException _ => "{=MP_FiefLogMissing}Required data is missing",
                System.Collections.Generic.KeyNotFoundException _ => "{=MP_FiefLogMissing}Required data is missing",
                ArgumentException _ => "{=MP_FiefLogArgument}Invalid input",
                ArithmeticException _ => "{=MP_FiefLogArithmetic}Invalid numerical result",
                InvalidOperationException _ => "{=MP_FiefLogState}Unexpected state",
                MissingMemberException _ => "{=MP_FiefLogBinding}UI binding or resource unavailable",
                System.IO.InvalidDataException _ => "{=MP_FiefLogBinding}UI binding or resource unavailable",
                _ => "{=MP_FiefLogError}Unexpected error in the current operation"
            })).ToString();
            int line = new System.Diagnostics.StackTrace(root, true).GetFrames()?
                .FirstOrDefault(frame => frame.GetFileLineNumber() > 0)?.GetFileLineNumber() ?? 0;
            return line == 0 ? detail : new TextObject("{=MP_FiefLogLine}{WHY}, source line {LINE}")
                .SetTextVariable("WHY", detail).SetTextVariable("LINE", line).ToString();
        }

        private static string Description(string code) => code switch
        {
            "InvalidStanceOption" => "{=MP_StanceInvalidOption}A stance option has a missing candidate, an invalid score or invalid thresholds",
            "DuplicateStanceTarget" => "{=MP_StanceDuplicateTarget}The same candidate appears twice in a stance",
            "InvalidStanceReplacement" => "{=MP_StanceInvalidReplacement}The refreshed stance is missing or its allocation or identity changed",
            "KingdomEliminated" => "{=MP_FiefLogKingdomEliminated}The kingdom no longer exists",
            "ProposerLeftKingdom" => "{=MP_FiefLogProposerLeftKingdom}The proposer has left the kingdom",
            "DecisionDisallowed" => "{=MP_FiefLogDecisionDisallowed}The decision is no longer allowed",
            "SettlementChangedKingdom" => "{=MP_FiefLogSettlementChangedKingdom}The settlement has changed kingdoms",
            "NoPlayerInquiry" => "{=MP_FiefLogNoPlayerInquiry}No player response was required",
            "Declined" => "{=MP_FiefLogDeclined}The player declined to claim",
            "Dismissed" => "{=MP_FiefLogDismissed}The player dismissed the claim notice",
            "EligibilityLost" => "{=MP_FiefLogEligibilityLost}The player lost eligibility",
            "EligibilityChanged" => "{=MP_FiefLogEligibilityChanged}Voter or candidate eligibility changed",
            "FixedIntentChanged" => "{=MP_FiefLogFixedIntentChanged}The locked player ballot changed",
            "InvalidDecisionOrRuler" => "{=MP_FiefLogInvalidDecisionOrRuler}The decision or ruler is no longer valid",
            "PreflightChanged" => "{=MP_FiefLogPreflightChanged}Conditions changed before settlement",
            "RulerChanged" => "{=MP_FiefLogRulerChanged}The ruler changed",
            "NoAdjustableVoters" => "{=MP_FiefLogNoAdjustableVoters}No ballots can be changed",
            "NoClaimants" => "{=MP_FiefLogNoClaimants}Nobody applied",
            "SoleCandidate" => "{=MP_FiefSoleCandidate}Only one candidate remains. Voting has ended and the ballots stand",
            "ThreeRounds" => "{=MP_FiefLogThreeRounds}All rounds completed",
            "LandlessClaim" => "{=MP_FiefLogLandlessClaim}Landless claim protected",
            "InvalidCouncilRoster" => "{=MP_CouncilRosterError}A meeting has no members or contains a duplicate clan",
            "InvalidCouncilPayment" => "{=MP_CouncilPaymentError}The payer lacks funds or the recipient did not support the payer",
            "InvalidCouncilOffer" => "{=MP_CouncilOfferError}The offer has an invalid amount or invalid parties",
            "MissingCouncilInput" => "{=MP_CouncilInputError}The meeting is missing a player choice",
            "DuplicateCouncil" => "{=MP_CouncilDuplicate}This meeting was already confirmed",
            "BlocWithdrawal" => "{=MP_CouncilExit}Nominee withdrew; bloc abstains",
            "RetainClaim" => "{=MP_FiefLogRetainClaim}Within the allowed gap",
            "BelowSwitchThreshold" => "{=MP_FiefLogBelowSwitchThreshold}The gain is below one",
            "BlocOutside" => "{=MP_BlocOutside}An outside candidate is at least as good as the bloc nominee or the nominee is ineligible. Bloc rules require abstention",
            "BlocSupport" => "{=MP_BlocSupport}The bloc nominee is the unique best viable choice",
            "CooperationSupport" => "{=MP_FiefLogCooperationSupport}The best eligible offer was accepted",
            "KeepIncumbent" => "{=MP_FiefLogKeepIncumbent}The original choice remains best",
            "InvalidQuote" => "{=MP_FiefLogInvalidQuote}No valid price",
            "NoViableSupport" => "{=MP_FiefLogNoViableSupport}No viable positive offer",
            "CouncilChoice" => "{=MP_FiefLogCouncilChoice}A leading candidate was selected",
            "NoApplicantsCapacityFallback" => "{=MP_FiefLogNoApplicantsCapacityFallback}No clans applied",
            "NoEffectiveVotes" => "{=MP_FiefLogNoEffectiveVotes}There were no positive votes",
            "Override" => "{=MP_FiefLogOverride}The council recommendation was overruled",
            "FullPrice" => "{=MP_FiefLogFullPrice}Full price applies",
            "None" => "{=MP_FiefLogNone}Eligible for selection",
            "AiAbsoluteLimit" => "{=MP_FiefLogAiAbsoluteLimit}The cost exceeds the absolute spending limit",
            "AiRelativeLimit" => "{=MP_FiefLogAiRelativeLimit}The cost exceeds the relative spending limit",
            "KingOverrideDisallowed" => "{=MP_FiefLogKingOverrideDisallowed}The ruler cannot overrule the council",
            "InsufficientInfluence" => "{=MP_FiefLogInsufficientInfluence}Insufficient influence",
            "IncompletePlayerChoice" => "{=MP_FiefLogIncompletePlayerChoice}The player choice is incomplete",
            "NoLegalRecipient" => "{=MP_FiefLogNoLegalRecipient}No eligible recipient remains",
            "NotSelected" => "{=MP_FiefLogNotSelected}Not selected",
            "RulingQuoteChanged" => "{=MP_FiefLogRulingQuoteChanged}The ruling quote changed",
            "OnShowDecisionRejected" => "{=MP_FiefLogOnShowDecisionRejected}The game rejected the decision",
            "NoAffordableCouncilRuling" => "{=MP_FiefLogNoAffordableCouncilRuling}No council choice is affordable",
            "LowInfluenceOrdinaryRelief" => "{=MP_FiefLogLowInfluenceOrdinaryRelief}The ordinary fee was reduced",
            "NoOrdinaryVote" => "{=MP_FiefLogNoOrdinaryVote}No ordinary vote cast",
            "SingleEligibleVoter" => "{=MP_FiefLogSingleEligibleVoter}Sole voter exempt",
            "WinnerFull" => "{=MP_FiefLogWinnerFull}Winner pays the full fee",
            "LoserHalf" => "{=MP_FiefLogLoserHalf}Losing side pays half",
            "LoserGoodNaturedExempt" => "{=MP_FiefLogLoserGoodNaturedExempt}Good nature exempts the losing side",
            "NoCharge" => "{=MP_FiefLogNoCharge}No charge due",
            "Applied" => "{=MP_FiefLogApplied}Applied as planned",
            "BalanceDeltaMismatch" => "{=MP_FiefLogBalanceDeltaMismatch}Unexpected balance change",
            "ObservedUnavailable" => "{=MP_FiefLogObservedUnavailable}Could not read the new relation",
            "ObservedMismatch" => "{=MP_FiefLogObservedMismatch}The resulting relation differs from the target",
            "AtUpperBound" => "{=MP_FiefLogAtUpperBound}Already at maximum relation",
            "AtLowerBound" => "{=MP_FiefLogAtLowerBound}Already at minimum relation",
            "ClippedAtUpperBound" => "{=MP_FiefLogClippedAtUpperBound}Increase capped",
            "ClippedAtLowerBound" => "{=MP_FiefLogClippedAtLowerBound}Decrease capped",
            "Preparation" => "{=MP_FiefLogPreparation}preparing the ruling",
            "OnShowDecision" => "{=MP_FiefLogOnShowDecision}opening the decision",
            "RelationPreflight" => "{=MP_FiefLogRelationPreflight}checking relations",
            "PaymentPreflight" => "{=MP_FiefLogPaymentPreflight}checking costs",
            "Transfer" => "{=MP_FiefLogTransfer}transferring the fief",
            "Influence" => "{=MP_FiefLogInfluence}charging influence",
            "Relations" => "{=MP_FiefLogRelations}applying relations",
            "RemoveDecision" => "{=MP_FiefLogRemoveDecision}removing the decision",
            "KingdomConclusion" => "{=MP_FiefLogKingdomConclusion}notifying the kingdom",
            "CampaignConclusion" => "{=MP_FiefLogCampaignConclusion}notifying the campaign",
            "InvalidSettlementElectionVote" => "{=MP_FiefLogInvalidSettlementElectionVote}Invalid final ballot",
            "InvalidSettlementVoteQuote" => "{=MP_FiefLogInvalidSettlementVoteQuote}Invalid ballot quote",
            "InvalidFourthTierQuote" => "{=MP_FiefLogInvalidFourthTierQuote}Invalid four vote price",
            "InvalidRoyalFactorQuote" => "{=MP_FiefLogInvalidRoyalFactorQuote}Invalid royal price factor",
            "InvalidCooperationInputs" => "{=MP_FiefLogInvalidCooperationInputs}Invalid political inputs",
            "InvalidCooperationSeed" => "{=MP_FiefLogInvalidCooperationSeed}Invalid opening ballot",
            "MissingCooperationSeed" => "{=MP_FiefLogMissingCooperationSeed}Opening ballot missing",
            "DuplicateCooperationIdentity" => "{=MP_FiefLogDuplicateCooperationIdentity}Duplicate clan",
            "InvalidCooperationIdentity" => "{=MP_FiefLogInvalidCooperationIdentity}Inconsistent clan roster",
            "InvalidCooperationShuffleIndex" => "{=MP_FiefLogInvalidCooperationShuffleIndex}Invalid turn order",
            "InvalidCooperationBudget" => "{=MP_FiefLogInvalidCooperationBudget}Invalid cooperation budget",
            "NegativeCooperationTally" => "{=MP_FiefLogNegativeCooperationTally}Negative tally",
            "WithdrawnCooperationTarget" => "{=MP_FiefLogWithdrawnCooperationTarget}Withdrawn candidate still has votes",
            "ApplicantCannotSupportRival" => "{=MP_FiefLogApplicantCannotSupportRival}Applicant also voted for a rival",
            "InvalidRelationBaseline" => "{=MP_FiefLogInvalidRelationBaseline}Invalid initial relation",
            "InvalidRelationPair" => "{=MP_FiefLogInvalidRelationPair}Invalid relation pair",
            "RelationIdentityChanged" => "{=MP_FiefLogRelationIdentityChanged}Relation parties changed",
            "PayerChangedDuringSettlement" => "{=MP_FiefLogPayerChangedDuringSettlement}Payer changed during settlement",
            "InvalidOrdinaryPaymentPlan" => "{=MP_FiefLogInvalidOrdinaryPaymentPlan}Invalid ordinary payment plan",
            "InvalidFallbackPayment" => "{=MP_FiefLogInvalidFallbackPayment}Invalid reduced payment",
            "MissingPreparedElection" => "{=MP_FiefLogMissingPreparedElection}Missing election record",
            "InvalidResistanceInputs" => "{=MP_FiefLogInvalidResistanceInputs}Invalid resistance inputs",
            "InvestmentExceedsEligibleVoters" => "{=MP_FiefLogInvestmentExceedsEligibleVoters}Investment exceeds the possible maximum",
            "Invalid native relationship baseline." => "{=MP_FiefLogRelationOutOfRange}The original relationship is outside the valid range",
            "Invalid clan leader for fief relationship settlement" => "{=MP_FiefLogMissingLeader}The clan has no valid leader",
            "Ambiguous hero identity in fief relationship settlement." => "{=MP_FiefLogAmbiguousHero}Cannot identify the parties to the relationship",
            "Invalid settlement willingness inputs." => "{=MP_FiefLogInvalidWillingness}Invalid application inputs",
            "A settlement claim input or result is not finite." => "{=MP_FiefLogInvalidValue}The fief value is not finite",
            "Unexpected native royal override quote." => "{=MP_FiefLogRoyalPrice}The royal quote is outside the supported range",
            "Invalid royal capacity input." => "{=MP_FiefLogInvalidCapacity}Invalid royal staffing inputs",
            "Election text binding requires System.String" => "{=MP_FiefLogTextBinding}The decision panel expected a text value",
            "Election popup structure or completion binding mismatch." => "{=MP_FiefLogPopup}Unexpected decision popup layout or confirmation command",
            "Unexpected native election branch layout." => "{=MP_FiefLogViewLayout}Unexpected decision layout",
            "Missing election VM mixin registration contract." => "{=MP_FiefLogViewRegistration}Missing election view registration",
            "InvalidPlayerVoteSubmission" => "{=MP_FiefLogVoteConflict}Player ballot conflicts with the prepared election",
            _ => null
        };
    }
}
