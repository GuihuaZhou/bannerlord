// Per-interaction diagnostics. The campaign/session retains all business state; this scope stores names, text and counters only.
// Thread-local nesting is restored on disposal, including failures. No game objects, caches or timers survive the UI callback.
using System;
using System.Diagnostics;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Diagnostics
{
    internal enum CouncilWork { Advance, Preparation, Quote, Search, Refresh }

    internal sealed class CouncilActionDiagnostics : IDisposable
    {
        [ThreadStatic] private static CouncilActionDiagnostics _current;
        private readonly CouncilActionDiagnostics _previous;
        private readonly ModLogger.FileBatchScope _batch;
        private readonly long _start;
        private bool _disposed;
        private readonly bool _enabled;
        internal readonly long[] Ticks = new long[5], Counts = new long[5];
        internal string Id, Kingdom, Site, Phase, Operation;
        internal int Round;

        /// <summary>Open one synchronous button/submission boundary. Existing severity/detail/kingdom controls govern timing output.</summary>
        internal static CouncilActionDiagnostics Begin(SettlementClaimantDecision decision, bool kingdom, int round, bool submission = false)
            => new CouncilActionDiagnostics(decision, kingdom, round, submission);

        private CouncilActionDiagnostics(SettlementClaimantDecision decision, bool kingdom, int round, bool submission)
        {
            _start = Stopwatch.GetTimestamp();
            _previous = _current;
            _batch = ModLogger.BeginFileBatch();
            try
            {
                _enabled = decision != null && CouncilDiagnostics.NegotiationDetailsEnabled &&
                    CouncilDiagnostics.NegotiationAllowed(decision.ProposerClan, null, decision.Kingdom.StringId);
                _current = _enabled ? this : null;
                if (!_enabled) return;
                Id = Guid.NewGuid().ToString("N").Substring(0, 10);
                Kingdom = decision.Kingdom.Name.ToString(); Site = decision.Settlement.Name.ToString(); Round = round;
                Phase = CouncilDiagnostics.T(kingdom ? "{=MP_ElectionVoting}Council vote" : "{=MP_MeetingTitle}Faction meeting");
                Operation = CouncilDiagnostics.T(submission ? "{=MP_ActionOffer}player offer" : "{=MP_ActionNext}next step");
            }
            catch { _enabled = false; _current = null; }
        }

        /// <summary>Measure actual nested business stages without changing their invocation count or reading inputs.</summary>
        internal static IDisposable Measure(CouncilWork work) => _current == null ? Empty.Instance : new Measurement(_current, work);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                _batch.Flush();
                if (_enabled)
                {
                    long elapsed = Stopwatch.GetTimestamp() - _start;
                    _current = _previous;
                    _batch.Dispose();
                    CouncilDiagnostics.ActionPerformance(this, elapsed, _batch.Buffer);
                }
            }
            catch { /* Diagnostics cannot interrupt the action or replace its exception. */ }
            finally { _current = _previous; _batch.Dispose(); }
        }

        private sealed class Measurement : IDisposable
        {
            private readonly CouncilActionDiagnostics _owner;
            private readonly int _work;
            private readonly long _start = Stopwatch.GetTimestamp();
            private bool _disposed;
            internal Measurement(CouncilActionDiagnostics owner, CouncilWork work) { _owner = owner; _work = (int)work; }
            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _owner.Ticks[_work] += Stopwatch.GetTimestamp() - _start; _owner.Counts[_work]++;
            }
        }
        private sealed class Empty : IDisposable
        {
            internal static readonly Empty Instance = new Empty();
            public void Dispose() { }
        }
    }
}
