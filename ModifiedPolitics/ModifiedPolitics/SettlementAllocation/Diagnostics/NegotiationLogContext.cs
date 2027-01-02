// A transient diagnostic scope for one negotiation evaluation. Native campaign objects and the journal
// own all business state; this scope merges captured calculations into one correlated record without recomputation.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Diagnostics
{
    internal sealed class NegotiationLogContext : IDisposable
    {
        private readonly bool _playerSubmission;
        private readonly string _header;
        private readonly Func<bool> _allowed, _detailsEnabled;
        private readonly Action<LogLevel, string> _write;
        private readonly Action _flush;
        private readonly List<string> _details = new List<string>();
        private readonly List<string> _issues = new List<string>();
        private readonly long _started = Stopwatch.GetTimestamp();
        private readonly DateTime _began = DateTime.Now;
        private string _outcome;
        private bool _disposed;
        private LogLevel _level = LogLevel.Debug;
        internal string Id { get; } = Guid.NewGuid().ToString("N").Substring(0, 10);
        internal string LastIssue { get; private set; }

        /// <summary>Create an evaluation identity without consuming campaign RNG or saving any state.</summary>
        internal NegotiationLogContext(Clan from, Clan to, string sites, string phase, int round, int amount, bool playerSubmission, bool periodic = false)
            : this(id => CouncilDiagnostics.T("{=MP_NegotiationContext}Evaluation {V0}: {V1}, {V2}, {V3}, round {V4}; {V5} offered {V6} denars to {V7}.",
                id, from?.Kingdom?.Name, sites, phase, Math.Max(0, round), from?.Name, amount, to?.Name), playerSubmission,
                () => CouncilDiagnostics.NegotiationAllowed(from, to),
                () => CouncilDiagnostics.NegotiationDetailsEnabled && CouncilDiagnostics.NegotiationAllowed(from, to),
                WriteFile, ModLogger.FlushFileBatch)
        {
            Detail(CouncilDiagnostics.T(periodic ? "{=MP_NegotiationPeriodic}Payment is promised in instalments. Support quotes use the immediate-payment opportunity price; the whole-package comparison applies the instalment discount once." : "{=MP_NegotiationOnce}The reward is one whole payment after all support conditions are met; no gold is transferred on submission."));
        }

        /// <summary>Create from immutable named context and sinks, independently of campaign objects or file I/O.</summary>
        internal NegotiationLogContext(Func<string, string> context, bool playerSubmission, Func<bool> allowed,
            Func<bool> detailsEnabled, Action<LogLevel, string> write, Action flush)
        {
            _header = context(Id); _playerSubmission = playerSubmission; _allowed = allowed;
            _detailsEnabled = detailsEnabled; _write = write; _flush = flush;
        }

        internal bool DetailsEnabled => _detailsEnabled();
        private string Line(string text) => CouncilDiagnostics.T("{=MP_NegotiationLine}[Fief negotiation] {V0} {V1}", _header, text);

        /// <summary>Keep explicit player command context visible at Info; AI context is already in the merged header.</summary>
        internal void Summary(string text, bool rejected = false)
        {
            try
            {
                if (_disposed || !_allowed()) return;
                if (_playerSubmission) _write(LogLevel.Info, Line(text));
                else Detail(text);
            }
            catch { /* Diagnostics cannot affect acceptance or resource writes. */ }
        }

        /// <summary>Write values already captured by the calculation; never call an evaluator from the sink.</summary>
        internal void Detail(string text)
        {
            try { if (!_disposed && DetailsEnabled && !string.IsNullOrEmpty(text)) _details.Add(text); }
            catch { }
        }

        /// <summary>Capture one final answer. Player results retain their concise Info record; calculations are emitted only on disposal.</summary>
        internal void Complete(string text, bool rejected = false)
        {
            if (_disposed) return;
            _outcome = text;
            if (_playerSubmission) Summary(text, rejected);
        }

        /// <summary>Preserve implementation-warning severity when consolidating a failed submission into the evaluation.</summary>
        internal void Issue(string reason)
        {
            LastIssue = reason;
            if (CouncilDiagnostics.OfferLevel(reason) == LogLevel.Warn) _level = LogLevel.Warn;
            string text = CouncilDiagnostics.OfferReason(reason);
            if (_level == LogLevel.Warn || DetailsEnabled) _issues.Add(text);
        }

        /// <summary>Finish an early refusal with its exact domain explanation, without a second standalone rejection line.</summary>
        internal void Reject(string reason, string explanation = null)
        {
            LastIssue = reason;
            if (CouncilDiagnostics.OfferLevel(reason) == LogLevel.Warn) _level = LogLevel.Warn;
            Complete(explanation ?? CouncilDiagnostics.T("{=MP_NegotiationRefused}Offer refused: {V0}.", CouncilDiagnostics.OfferReason(reason)), true);
        }

        /// <summary>Publish every captured detail once with one header. Managed failures still emit an incomplete marker;
        /// an abrupt process termination before disposal may lose the in-flight evaluation, never an already published one.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                if (!_allowed() || (_level != LogLevel.Warn && !DetailsEnabled)) return;
                var elapsed = CouncilDiagnostics.T("{=MP_NegotiationElapsed}Assessment began at {V0} and took {V1} ms.",
                    _began.ToString("HH:mm:ss.fff"), ((Stopwatch.GetTimestamp() - _started) * 1000d / Stopwatch.Frequency).ToString("0.###"));
                string outcome = _outcome ?? CouncilDiagnostics.T("{=MP_NegotiationIncomplete}No final answer was captured; the evaluation ended before completion. Check the enclosing error or cancellation.");
                var parts = new List<string>(_details);
                foreach (string issue in _issues)
                    if (outcome.IndexOf(issue, StringComparison.Ordinal) < 0 && !parts.Contains(issue)) parts.Add(issue);
                parts.Add(outcome); parts.Add(elapsed);
                _write(_level, Line(string.Join(" ", parts)));
            }
            catch { /* Diagnostic consolidation must not replace the business result or exception. */ }
            finally { try { _flush(); } catch { } }
        }

        private static void WriteFile(LogLevel level, string text)
        {
            if (level == LogLevel.Warn) ModLogger.FileWarn(text);
            else if (level == LogLevel.Info) ModLogger.FileInfo(text);
            else ModLogger.FileDebug(text);
        }
    }
}
