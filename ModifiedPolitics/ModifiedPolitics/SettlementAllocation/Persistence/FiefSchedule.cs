// Fief lifecycle journal. The campaign behavior owns schedules; council archive owns actual obligations.
// Additive XML state preserves native decision identity, existing save keys and completed meeting ballots.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Persistence
{
    internal sealed class FiefSchedule
    {
        private XElement _root = new XElement("schedules");
        internal static double Now => CampaignTime.Now.ToDays;
        internal XElement Find(SettlementClaimantDecision d) => _root.Elements("election").SingleOrDefault(e =>
            (string)e.Attribute("realm") == d.Kingdom.StringId && (string)e.Attribute("site") == d.Settlement.StringId);
        internal bool Has(SettlementClaimantDecision d) => Find(d) != null;
        internal static double Number(XElement e, string name) => (double)e.Attribute(name);
        internal static bool Done(XElement m) => (string)m.Attribute("state") == "done";
        internal static bool Terminal(XElement m) => Done(m) || (string)m.Attribute("state") == "expired";

        /// <summary>New saves include the phase, fixed random dates and completed councils. Old elections retain legacy processing.</summary>
        internal void Sync(IDataStore store)
        {
            string data = store.IsLoading ? null : _root.ToString(SaveOptions.DisableFormatting);
            store.SyncData("_modifiedPoliticsFiefScheduleV1", ref data);
            if (store.IsLoading) _root = string.IsNullOrEmpty(data) ? new XElement("schedules") : XElement.Parse(data);
        }

        /// <summary>Establish every faction's issue at native admission, before exposing its participation notice.</summary>
        internal void Create(SettlementClaimantDecision d, IEnumerable<Clan[]> rosters, double now)
        {
            if (Has(d)) throw new InvalidOperationException("DuplicateFiefSchedule");
            _root.Add(new XElement("election", new XAttribute("realm", d.Kingdom.StringId),
                new XAttribute("site", d.Settlement.StringId), new XAttribute("phase", "response"),
                new XAttribute("created", now), new XAttribute("deadline", now + 3),
                rosters.Select(r => new XElement("meeting", new XAttribute("chair", r[0].StringId),
                    new XAttribute("state", "pending"), r.Select(c => new XElement("member", c.StringId))))));
        }

        /// <summary>Freeze one random meeting date per faction when the player answers or the response period expires.</summary>
        internal void Begin(SettlementClaimantDecision d, double now, Func<int> day)
        {
            var e = Find(d);
            if (e == null || (string)e.Attribute("phase") != "response") return;
            e.SetAttributeValue("phase", "councils");
            e.SetAttributeValue("deadline", now + 3);
            foreach (var m in e.Elements("meeting"))
                m.SetAttributeValue("due", now + day());
        }

        internal XElement ForMember(SettlementClaimantDecision d, Clan clan) => Find(d)?.Elements("meeting")
            .SingleOrDefault(m => m.Elements("member").Any(c => c.Value == clan.StringId));

        /// <summary>Completed councils reuse the existing ballot XML codec without executing scoring or payments.</summary>
        internal FiefCouncil Meeting(SettlementClaimantDecision d, string chair, Clan[] eligible, Clan[] voters,
            ClanPoliticalPowerSnapshot power)
        {
            var m = Find(d)?.Elements("meeting").SingleOrDefault(x => (string)x.Attribute("chair") == chair);
            var data = m?.Element("session");
            if (data == null) return null;
            var result = CouncilArchive.Restore(data.ToString(), d, eligible, voters, power,
                false, Clan.PlayerClan, d.Kingdom.RulingClan).Councils.SingleOrDefault();
            var roster = Campaign.Current.GetCampaignBehavior<ModifiedPolitics.PoliticalBloc.Behaviors.PoliticalBlocBehavior>()?
                .MeetingRosters(d.Kingdom, voters).FirstOrDefault(r => r[0].StringId == chair);
            if (result == null || roster == null) return null;
            result.Votes = result.Votes.Where(v => roster.Contains(v.Voter)).ToArray();
            result.Applicants = result.Applicants.Where(roster.Contains).ToArray();
            if (result.Nominee != null && !result.Applicants.Contains(result.Nominee)) result.Withdrawn = true;
            return result;
        }

        /// <summary>Persist terminal state before native trade or relation callbacks. Reopening cannot settle again.</summary>
        internal void Complete(SettlementClaimantDecision d, XElement meeting, SettlementElectionResult result)
        {
            if (Terminal(meeting)) throw new InvalidOperationException("CouncilAlreadyTerminal");
            meeting.Add(CouncilArchive.Snapshot(result, d.Kingdom.StringId, d.Settlement.StringId));
            meeting.SetAttributeValue("state", "done");
        }

        /// <summary>Apply the same deadline to every outstanding faction; the caller alone decides which may convene.</summary>
        internal static bool Due(XElement election, XElement meeting, double now) =>
            now >= Number(election, "deadline") || now >= Number(meeting, "due");

        internal static bool AllFinished(XElement election) => election.Elements("meeting").All(Terminal);

        /// <summary>Only completed or expired meetings permit the kingdom stage. Store its date exactly once.</summary>
        internal bool Ready(SettlementClaimantDecision d) => Find(d) == null ||
            (string)Find(d).Attribute("phase") == "kingdom";
        internal void End(SettlementClaimantDecision d) => Find(d)?.Remove();
    }
}
