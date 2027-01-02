// A transient diagnostic scope for one negotiation evaluation. Native campaign objects and the journal
// own all business state; this scope only correlates captured calculations and respects live MCM preferences.
using System;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Diagnostics
{
    internal sealed class NegotiationLogContext : IDisposable
    {
        private readonly Clan _from, _to;
        private readonly bool _playerSubmission;
        private readonly string _header;
        internal string Id { get; } = Guid.NewGuid().ToString("N").Substring(0, 10);

        /// <summary>Create an evaluation identity without consuming campaign RNG or saving any state.</summary>
        internal NegotiationLogContext(Clan from, Clan to, string sites, string phase, int round, int amount, bool playerSubmission, bool periodic = false)
        {
            _from = from; _to = to; _playerSubmission = playerSubmission;
            _header = CouncilDiagnostics.T("{=MP_NegotiationContext}Evaluation {V0}: {V1}, {V2}, {V3}, round {V4}; {V5} offered {V6} denars to {V7}.",
                Id, from?.Kingdom?.Name, sites, phase, Math.Max(0, round), from?.Name, amount, to?.Name);
            Summary(CouncilDiagnostics.T("{=MP_NegotiationBegin}Assessment started. Opening round zero contains no automatic bargaining."));
            // Publish the identity before calculation so a hard native failure still identifies the active offer.
            ModLogger.FlushFileBatch();
            Detail(CouncilDiagnostics.T(periodic ? "{=MP_NegotiationPeriodic}Payment is promised in instalments. Support quotes use the immediate-payment opportunity price; the whole-package comparison applies the instalment discount once." : "{=MP_NegotiationOnce}The reward is one whole payment after all support conditions are met; no gold is transferred on submission."));
        }

        internal bool DetailsEnabled => CouncilDiagnostics.NegotiationDetailsEnabled && CouncilDiagnostics.NegotiationAllowed(_from, _to);
        private string Line(string text) => CouncilDiagnostics.T("{=MP_NegotiationLine}[Fief negotiation] {V0} {V1}", _header, text);

        /// <summary>Keep each player submission visible at Info; AI per-offer summaries remain Debug.</summary>
        internal void Summary(string text, bool rejected = false)
        {
            try
            {
                if (!CouncilDiagnostics.NegotiationAllowed(_from, _to)) return;
                if (_playerSubmission) ModLogger.FileInfo(Line(text));
                else if (CouncilDiagnostics.NegotiationDetailsEnabled) ModLogger.FileDebug(Line(text));
            }
            catch { /* Diagnostics cannot affect acceptance or resource writes. */ }
        }

        /// <summary>Write values already captured by the calculation; never call an evaluator from the sink.</summary>
        internal void Detail(string text)
        {
            try { if (DetailsEnabled) ModLogger.FileDebug(Line(text)); }
            catch { }
        }

        /// <summary>Publish all completed-offer evidence, including ordinary refusals and exceptions, before evaluating another offer.</summary>
        public void Dispose() => ModLogger.FlushFileBatch();
    }
}
