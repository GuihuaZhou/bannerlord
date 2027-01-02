// Invocation-local whole-package scoring. The journal owns agreements; this cursor updates only temporary totals.
// LIFO snapshots preserve original addition order and restore shared-cost maxima without touching saved/native resources.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class NegotiationPackageAccumulator : INegotiationCombinationValue
    {
        private sealed class Row
        {
            internal int Amount;
            internal double Discounted, PreviousDiscounted;
            internal long PreviousTotal, PreviousMinimum;
            internal (string, string, string)[] Keys;
            internal int[] Costs, PreviousMaxima;
        }
        private readonly Row[] _rows;
        private readonly int _wealth, _incoming;
        private readonly bool[] _selected;
        private readonly Dictionary<(string, string, string), int> _maxima = new Dictionary<(string, string, string), int>();
        private long _total, _minimum;
        private double _discounted, _bestValue = double.NegativeInfinity;
        internal int Count { get; private set; }
        internal NegotiationPackageAssessment? PriorAssessment { get; private set; }
        internal NegotiationPackageAssessment? BestAssessment { get; private set; }
        internal NegotiationPackageAssessment LastAssessment { get; private set; }

        /// <summary>Parse each saved clause once. A support action shared by multiple agreements is charged at its maximum quote.</summary>
        internal NegotiationPackageAccumulator(XElement[] rows, int wealth, XElement incoming = null)
        {
            _wealth = wealth; _incoming = Array.IndexOf(rows, incoming); _selected = new bool[rows.Length];
            _rows = rows.Select(e =>
            {
                var support = e.Elements("support").ToArray();
                int amount = (int)e.Attribute("amount");
                return new Row
                {
                    Amount = amount, Discounted = amount * ((bool)e.Attribute("periodic") ? 0.9 : 1d),
                    Keys = support.Select(s => ((string)s.Attribute("meeting"), (string)s.Attribute("voter"), (string)s.Attribute("candidate"))).ToArray(),
                    Costs = support.Select(s => (int)s.Attribute("minimum")).ToArray(), PreviousMaxima = new int[support.Length]
                };
            }).ToArray();
        }

        /// <summary>Include one row in DFS input order, preserving floating-point summation order.</summary>
        public void Add(int index)
        {
            var row = _rows[index];
            row.PreviousTotal = _total; row.PreviousDiscounted = _discounted; row.PreviousMinimum = _minimum;
            _total = checked(_total + row.Amount); _discounted += row.Discounted;
            for (int i = 0; i < row.Keys.Length; i++)
            {
                var key = row.Keys[i]; _maxima.TryGetValue(key, out int old);
                row.PreviousMaxima[i] = old;
                int next = Math.Max(old, row.Costs[i]);
                _minimum = checked(_minimum + next - old); _maxima[key] = next;
            }
            Count++; _selected[index] = true;
        }

        /// <summary>Restore only local calculation snapshots in reverse clause order, including duplicate shared keys.</summary>
        public void Remove(int index)
        {
            var row = _rows[index];
            for (int i = row.Keys.Length - 1; i >= 0; i--) _maxima[row.Keys[i]] = row.PreviousMaxima[i];
            _total = row.PreviousTotal; _discounted = row.PreviousDiscounted; _minimum = row.PreviousMinimum;
            Count--; _selected[index] = false;
        }

        /// <summary>Score the whole combination in constant time using the unchanged policy, capturing actual diagnostic factors.</summary>
        public double Evaluate()
        {
            double value = NegotiationPackageModel.EvaluateTotals(Count, _total, _discounted, _minimum, _wealth, out var assessment);
            LastAssessment = assessment;
            if (_incoming >= 0 && Count == _rows.Length - 1 && !_selected[_incoming]) PriorAssessment = assessment;
            if (value > _bestValue) { _bestValue = value; BestAssessment = assessment; }
            return value;
        }
    }
}
