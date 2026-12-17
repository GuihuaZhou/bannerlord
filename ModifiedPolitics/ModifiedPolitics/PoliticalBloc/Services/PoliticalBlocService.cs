// Sole writer over the behavior's save records. Rebuilt indexes never replace save records.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.PoliticalBloc.Services
{
    internal sealed class ReviewPreview
    {
        public string Id, Reason;
        public bool CanReview, ShouldExit, Loss;
        public int Previous, Next, LastWeek;
        public double Age;
    }

    internal sealed class PoliticalBlocService
    {
        private readonly List<PoliticalBlocRecord> _blocs;
        private readonly List<PoliticalBlocMembershipRecord> _members;
        private readonly List<PoliticalBlocCooldownRecord> _cooldowns;
        private int _week;
        internal string Rejection { get; private set; }
        private readonly HashSet<string> _reserved = new HashSet<string>();
        private readonly HashSet<string> _blocked = new HashSet<string>();

        /// <summary>Rebuild occupancy even for isolated records. Never resolve duplicate claims by list order.</summary>
        internal PoliticalBlocService(List<PoliticalBlocRecord> blocs, List<PoliticalBlocMembershipRecord> members,
            List<PoliticalBlocCooldownRecord> cooldowns)
        {
            _blocs = blocs;
            _members = members;
            _cooldowns = cooldowns;
            var records = blocs.Where(b => b != null).ToArray();
            var rows = members.Where(m => m != null).ToArray();
            var byId = records.ToLookup(b => b.BlocId);
            var byClan = rows.ToLookup(m => m.ClanId);
            var leaders = records.ToLookup(b => b.LeaderClanId);
            foreach (var b in records)
            {
                _reserved.Add(b.LeaderClanId);
                if (Missing(b.BlocId) || Missing(b.KingdomId) || Missing(b.LeaderClanId) ||
                    byId[b.BlocId].Count() != 1 || leaders[b.LeaderClanId].Count() != 1 ||
                    byClan[b.LeaderClanId].Count(m => m.BlocId == b.BlocId) != 1)
                    _blocked.Add(b.BlocId);
            }
            foreach (var m in rows)
            {
                _reserved.Add(m.ClanId);
                if (Missing(m.ClanId) || !byId.Contains(m.BlocId) || byClan[m.ClanId].Count() != 1 ||
                    leaders[m.ClanId].Any(b => b.BlocId != m.BlocId))
                    _blocked.Add(m.BlocId);
            }
            if (records.Length != blocs.Count || rows.Length != members.Count) _blocked.Add(null);
        }

        private static bool Missing(string id) => string.IsNullOrWhiteSpace(id);
        internal int Conflicts => _blocked.Count;

        /// <summary>Returns only structurally intact organizations.</summary>
        internal IEnumerable<PoliticalBlocRecord> Active => _blocs.Where(b => b != null && !_blocked.Contains(b.BlocId));

        /// <summary>Keep unresolved native identities intact until they can be resolved.</summary>
        internal void Isolate(PoliticalBlocRecord b) => _blocked.Add(b.BlocId);

        /// <summary>List the leader first for the distinct relation and trait gates.</summary>
        internal string[] Members(PoliticalBlocRecord b) => _members.Where(m => m != null && m.BlocId == b.BlocId)
            .Select(m => m.ClanId).OrderByDescending(id => id == b.LeaderClanId).ThenBy(id => id, StringComparer.Ordinal).ToArray();

        /// <summary>Includes unresolved claims in the uniqueness check.</summary>
        internal bool Independent(string id) => !Missing(id) && !_reserved.Contains(id);

        /// <summary>Expire only resolved time limits after the weekly guard has been consumed.</summary>
        internal void BeginWeek(int week)
        {
            _week = week;
            _cooldowns.RemoveAll(c => c != null && !Missing(c.ClanId) && c.UntilWeek <= week);
        }

        /// <summary>Honor the longest active limit even if a duplicate cooldown was loaded.</summary>
        internal int Remaining(string id) => _cooldowns.Where(c => c?.ClanId == id && c.UntilWeek > _week)
            .Select(c => c.UntilWeek - _week).DefaultIfEmpty().Max();

        /// <summary>Return the saved joining time without exposing a mutable membership.</summary>
        internal CampaignTime Joined(PoliticalBlocRecord b, string id) =>
            _members.Single(m => m?.BlocId == b.BlocId && m.ClanId == id).JoinedAt;

        /// <summary>Read only. A gap in observed weeks breaks the streak without rewriting unavailable weeks.</summary>
        public ReviewPreview PreviewReview(PoliticalBlocRecord b, string id, double ageWeeks, bool loss)
        {
            var p = new ReviewPreview { Id = id, Age = ageWeeks, Loss = loss, Reason = "InvalidMembership" };
            if (!Active.Contains(b) || double.IsNaN(ageWeeks) || double.IsInfinity(ageWeeks) || ageWeeks < 0) return p;
            var row = _members.SingleOrDefault(m => m?.BlocId == b.BlocId && m.ClanId == id);
            if (row == null) return p;
            p.Previous = row.UnprofitableWeeks;
            p.LastWeek = row.LastReviewedWeek;
            if (row.LastReviewedWeek >= _week && (row.LastReviewedWeek != 0 || row.UnprofitableWeeks > 0))
            {
                p.Reason = "AlreadyReviewed";
                return p;
            }
            p.CanReview = true;
            int prior = p.LastWeek == _week - 1 ? Math.Max(0, p.Previous) : 0;
            p.Next = loss ? Math.Min(prior, PoliticalBlocRules.UnprofitableWeeksBeforeExit - 1) + 1 : 0;
            p.ShouldExit = BlocRetentionModel.ShouldExit(ageWeeks, p.Next);
            p.Reason = loss ? "RetentionLoss" : "RetentionStable";
            return p;
        }

        /// <summary>Recheck the preview before writing. Only the initiating clan receives the cooldown.</summary>
        internal bool Review(PoliticalBlocRecord b, string id, double ageWeeks, bool loss, out int streak)
        {
            var p = PreviewReview(b, id, ageWeeks, loss);
            streak = p.Next;
            Rejection = null;
            if (!p.CanReview) return Reject(p.Reason);
            if (!p.ShouldExit)
            {
                var row = _members.Single(m => m?.BlocId == b.BlocId && m.ClanId == id);
                row.LastReviewedWeek = _week;
                row.UnprofitableWeeks = streak;
                return false;
            }
            var cooldown = new PoliticalBlocCooldownRecord { ClanId = id, UntilWeek = checked(_week + PoliticalBlocRules.RejoinCooldownWeeks) };
            if (!TryRemoveMember(b, id)) return false;
            _cooldowns.Add(cooldown);
            return true;
        }

        private bool Reject(string reason)
        {
            Rejection = reason;
            return false;
        }

        /// <summary>Isolated records still occupy slots.</summary>
        internal bool HasRoom(string kingdom) => _blocs.Count(b => b != null && b.KingdomId == kingdom) < PoliticalBlocRules.MaxBlocCount;

        /// <summary>Recheck live eligibility and both decisions before allocating the ID or publishing either row.</summary>
        internal bool TryCreateBloc(string kingdom, string leader, string applicant, CampaignTime now,
            ref int sequence, Func<string,bool> eligible, Func<string,bool> founder, Func<string[],bool> approve)
        {
            Rejection = null;
            if (Missing(kingdom) || leader == applicant) return Reject("InvalidFoundingPair");
            if (!Independent(leader) || !Independent(applicant)) return Reject("AlreadyMember");
            if (Remaining(leader) > 0 || Remaining(applicant) > 0) return Reject("RejoinCooldown");
            if (!HasRoom(kingdom)) return Reject("BlocLimitReached");
            if (!eligible(leader) || !eligible(applicant) || !founder(leader)) return Reject("ApplicantNotEligible");
            if (!approve(new[] { leader })) return Reject("RecheckRejected");

            int next = Math.Max(1, sequence);
            string id;
            do
            {
                id = "bloc:" + kingdom + ":" + next.ToString(CultureInfo.InvariantCulture);
                next = checked(next + 1);
            } while (_blocked.Contains(id) || _blocs.Any(b => b?.BlocId == id));

            var bloc = new PoliticalBlocRecord { BlocId = id, KingdomId = kingdom, LeaderClanId = leader, CreatedAt = now };
            var pair = new[] { Row(id, leader, now), Row(id, applicant, now) };
            // No native calls, logging or event dispatch between these writes.
            _blocs.Add(bloc);
            _members.AddRange(pair);
            sequence = next;
            _reserved.Add(leader);
            _reserved.Add(applicant);
            return true;
        }

        private static PoliticalBlocMembershipRecord Row(string id, string clan, CampaignTime time) =>
            new PoliticalBlocMembershipRecord { BlocId = id, ClanId = clan, JoinedAt = time };

        /// <summary>Re-read the current roster and reject stale or cross-kingdom requests.</summary>
        internal bool TryJoinBloc(PoliticalBlocRecord b, string kingdom, string applicant, CampaignTime now,
            Func<string,bool> eligible, Func<string[],bool> approve)
        {
            Rejection = null;
            if (!Active.Contains(b)) return Reject("BlocInactive");
            if (b.KingdomId != kingdom) return Reject("DifferentKingdom");
            if (!Independent(applicant)) return Reject("AlreadyMember");
            if (Remaining(applicant) > 0) return Reject("RejoinCooldown");
            var roster = Members(b);
            if (!eligible(applicant) || roster.Length < 2 || !roster.All(eligible)) return Reject("ApplicantNotEligible");
            if (!approve(roster)) return Reject("RecheckRejected");
            _members.Add(Row(b.BlocId, applicant, now));
            _reserved.Add(applicant);
            return true;
        }

        /// <summary>Objective cleanup and voluntary exit. A missing leader or last partner releases the whole organization.</summary>
        internal bool TryRemoveMember(PoliticalBlocRecord b, string id)
        {
            if (!Active.Contains(b)) return false;
            var roster = Members(b);
            if (!roster.Contains(id)) return false;
            if (id == b.LeaderClanId || roster.Length <= 2) return TryDissolveBloc(b);
            _members.RemoveAll(m => m?.BlocId == b.BlocId && m.ClanId == id);
            _reserved.Remove(id);
            return true;
        }

        /// <summary>Release only verified unique claims. Repeated requests do nothing.</summary>
        internal bool TryDissolveBloc(PoliticalBlocRecord b)
        {
            if (!Active.Contains(b)) return false;
            foreach (var id in Members(b)) _reserved.Remove(id);
            _members.RemoveAll(m => m?.BlocId == b.BlocId);
            _blocs.Remove(b);
            return true;
        }
    }
}
