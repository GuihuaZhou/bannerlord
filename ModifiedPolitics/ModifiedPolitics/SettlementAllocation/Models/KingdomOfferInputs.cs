// One synchronous kingdom bargaining batch reuses native political inputs. The journal still owns reservations;
// current ballots, candidacy and remaining budget are read on every offer. This object is never saved or campaign-global.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class KingdomOfferInputs
    {
        private readonly Func<Clan[], ClanPoliticalPowerSnapshot> _capture;
        private readonly List<(HashSet<Clan> Roster, ClanPoliticalPowerSnapshot Power)> _powers = new List<(HashSet<Clan>, ClanPoliticalPowerSnapshot)>();
        private Clan[] _candidates;
        private ClanPoliticalPowerSnapshot _inputPower;
        private Func<Clan, CooperationVoter> _inputFactory;
        private readonly Dictionary<Clan, CooperationVoter> _voters = new Dictionary<Clan, CooperationVoter>();
        private readonly Dictionary<(ClanPoliticalPowerSnapshot, Clan), double> _willingness = new Dictionary<(ClanPoliticalPowerSnapshot, Clan), double>();

        /// <summary>The caller must discard this object before yielding to player input or beginning the next native-state boundary.</summary>
        internal KingdomOfferInputs(Func<Clan[], ClanPoliticalPowerSnapshot> capture) => _capture = capture;

        /// <summary>Capture each distinct voter set once; preserve differing bid and quote rosters rather than silently merging them.</summary>
        internal ClanPoliticalPowerSnapshot Power(Clan[] voters)
        {
            foreach (var entry in _powers) if (entry.Roster.SetEquals(voters)) return entry.Power;
            var power = _capture(voters);
            _powers.Add((new HashSet<Clan>(voters), power));
            return power;
        }

        /// <summary>Land distance/culture and native power are stable inside this synchronous batch; promises and ballots are not cached.</summary>
        internal double Willingness(ClanPoliticalPowerSnapshot power, Clan clan, Func<double> calculate)
        {
            var key = (power, clan);
            if (!_willingness.TryGetValue(key, out double result)) _willingness.Add(key, result = calculate());
            return result;
        }

        /// <summary>Refresh candidate-dependent saturation on any candidacy/order change. Never cache current ballots or funds.</summary>
        internal CooperationVoter Input(Clan[] candidates, ClanPoliticalPowerSnapshot power, Clan voter,
            Func<Func<Clan, CooperationVoter>> create)
        {
            if (!ReferenceEquals(power, _inputPower) || _candidates == null || !_candidates.SequenceEqual(candidates))
            {
                _inputFactory = create(); _candidates = candidates.ToArray(); _inputPower = power; _voters.Clear();
            }
            if (!_voters.TryGetValue(voter, out var input)) _voters.Add(voter, input = _inputFactory(voter));
            return input;
        }
    }
}
