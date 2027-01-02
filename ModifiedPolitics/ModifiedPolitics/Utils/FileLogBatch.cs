// Bounded, invocation-local diagnostic text buffering. The logger owns the file; this object owns only strings/counters.
// Preserve every accepted record, timestamp and severity. No campaign objects or asynchronous game access are retained.
using System;
using System.Diagnostics;
using System.Text;

namespace ModifiedPolitics.Tool
{
    internal sealed class FileLogBatch
    {
        private readonly Action<string> _write;
        private readonly int _chunkCharacters;
        private readonly StringBuilder _pending = new StringBuilder();
        internal long Records { get; private set; }
        internal long Flushes { get; private set; }
        internal long WriteTicks { get; private set; }
        internal long LocalizationTicks, LocalizationCalls;
        internal int PeakCharacters { get; private set; }

        internal FileLogBatch(Action<string> write, int chunkCharacters = 65536)
        {
            _write = write ?? throw new ArgumentNullException(nameof(write));
            if (chunkCharacters < 1) throw new ArgumentOutOfRangeException(nameof(chunkCharacters));
            _chunkCharacters = chunkCharacters;
        }

        /// <summary>Keep all records in order; large individual records are never truncated. Warn/Error flush immediately.</summary>
        internal void Append(string timestampedLine, bool urgent)
        {
            _pending.AppendLine(timestampedLine); Records++;
            PeakCharacters = Math.Max(PeakCharacters, _pending.Length);
            if (urgent || _pending.Length >= _chunkCharacters) Flush();
        }

        /// <summary>Flush only formatted text. Timing includes the sink, not game calculations or localization.</summary>
        internal void Flush()
        {
            if (_pending.Length == 0) return;
            long start = Stopwatch.GetTimestamp();
            try { _write(_pending.ToString()); Flushes++; _pending.Clear(); }
            finally { WriteTicks += Stopwatch.GetTimestamp() - start; }
        }
    }
}
