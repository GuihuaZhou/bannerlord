// Round-by-round faction meeting session. The model owns temporary ballots; only completion may commit effects.
// The campaign coordinator owns this object. No native state writes occur at intermediate round boundaries.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class CouncilRoundSession : IDisposable
    {
        private readonly IEnumerator<CouncilPrompt> _iterator;
        private readonly Action _complete;
        private readonly Action _release;
        private bool _advancing, _disposed, _started;
        internal Func<bool> IsValid { private get; set; } = () => true;
        internal Exception Failure { get; private set; }
        internal bool IsClosed => _disposed;
        internal bool CanInteract => !_disposed && !_advancing && AtBoundary && IsValid();
        internal bool Completed { get; private set; }
        internal bool AtBoundary { get; private set; }
        internal CouncilPrompt Pending { get; private set; }
        internal CouncilPrompt Snapshot { get; private set; }
        internal int Round => Snapshot?.Round ?? 0;

        internal CouncilRoundSession(IEnumerable<CouncilPrompt> source, Action complete, Action release)
        {
            _iterator = source.GetEnumerator();
            _complete = complete;
            _release = release;
        }

        /// <summary>Run opening declarations and pause before the first AI round.</summary>
        internal void Start()
        {
            if (_started || _disposed) return;
            _started = true;
            Advance();
        }

        /// <summary>Advance exactly one round. A pending personal choice must be answered first.</summary>
        internal bool NextRound()
        {
            if (_disposed || _advancing || !AtBoundary || Pending != null) return false;
            Advance();
            return true;
        }

        /// <summary>Accept only an index from the currently displayed closed option list.</summary>
        internal bool Answer(int index)
        {
            if (_disposed || _advancing || Pending == null || index < 0 || index >= Pending.Options.Length) return false;
            Pending.Index = index;
            Advance();
            return true;
        }

        private void Advance()
        {
            if (_disposed || _advancing) return;
            if (!IsValid()) { Dispose(); return; }
            _advancing = true;
            AtBoundary = false;
            Pending = null;
            try
            {
                if (_iterator.MoveNext())
                {
                    var prompt = _iterator.Current;
                    Snapshot = prompt;
                    if (prompt.Question == CouncilQuestion.RoundBoundary) AtBoundary = true;
                    else Pending = prompt;
                    return;
                }
                // Prevent native completion callbacks from advancing or settling this session twice.
                _disposed = true;
                try { _complete(); Completed = true; }
                finally { try { _iterator.Dispose(); } finally { _release(); } }
            }
            catch (Exception ex)
            {
                Failure = ex;
                if (!_disposed) Dispose();
                throw;
            }
            finally { _advancing = false; }
        }

        /// <summary>Release an invalidated session without publishing an unfinished meeting.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _iterator.Dispose(); } finally { _release(); }
        }
    }
}
