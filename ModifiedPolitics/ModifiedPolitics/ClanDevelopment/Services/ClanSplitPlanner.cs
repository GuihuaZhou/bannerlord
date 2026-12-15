// Weekly clan development. Snapshot native ownership and genealogy without reserving resources or changing roles.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanDevelopment.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace ModifiedPolitics.ClanDevelopment.Services
{
    internal sealed class ClanSplitPlan
    {
        internal Clan Parent;
        internal Kingdom Kingdom;
        internal Hero Founder, Root, Payer;
        internal Hero[] Moving, Staying;
        internal Settlement Gift, Home;
        internal TextObject Name;
        internal string Id, Seed;
        internal int Icon, Gold, Adults, Remaining;
    }

    internal static class ClanSplitPlanner
    {
        private static bool Fighting(MobileParty party) => party != null &&
            (party.MapEvent != null || party.SiegeEvent != null || party.BesiegerCamp != null ||
             party.CurrentSettlement?.IsUnderSiege == true);

        /// <summary>Travel can carry a delayed appointment. Never cancel it by clearing native fields.</summary>
        internal static string Conflict(Hero hero)
        {
            if (hero.IsPrisoner || hero.PartyBelongedToAsPrisoner != null) return "MemberPrisoner";
            if (hero.IsTraveling) return "ConflictingTravel";
            var party = hero.PartyBelongedTo;
            return Fighting(party) || party?.Army?.Parties.Any(Fighting) == true ||
                hero.CurrentSettlement?.IsUnderSiege == true ? "MemberBattle" : null;
        }

        /// <summary>Recheck the chosen holding, including preliminary votes, without substituting another fief.</summary>
        internal static bool Pending(Kingdom kingdom, Settlement site) => site.Town.IsOwnerUnassigned ||
            kingdom.UnresolvedDecisions.Any(x => x is SettlementClaimantDecision d && d.Settlement == site ||
                x is SettlementClaimantPreliminaryDecision p && p.Settlement == site);

        /// <summary>Build the complete family from native parent links, including deceased intermediates.</summary>
        private static Dictionary<Hero, Relative> ReadTree(Clan clan, Hero[] members, int age)
        {
            var scores = clan.GetHeirApparents();
            var heir = scores.Where(x => members.Contains(x.Key)).OrderByDescending(x => x.Value)
                .ThenBy(x => x.Key.StringId, StringComparer.Ordinal).Select(x => x.Key).FirstOrDefault();
            var graph = new Dictionary<Hero, Relative>();
            var queue = new Queue<Hero>(members);
            while (queue.Count > 0)
            {
                var h = queue.Dequeue();
                if (graph.ContainsKey(h)) continue;
                graph.Add(h, new Relative { Id = h.StringId, Dead = h.IsDead });
                if (h.Father != null) queue.Enqueue(h.Father);
                if (h.Mother != null) queue.Enqueue(h.Mother);
            }
            foreach (var entry in graph)
            {
                var h = entry.Key;
                var r = entry.Value;
                if (h.Father != null) r.Parents.Add(graph[h.Father]);
                if (h.Mother != null) r.Parents.Add(graph[h.Mother]);
                r.MarriedOutside = h.Spouse != null && !graph.TryGetValue(h.Spouse, out r.Spouse);
                foreach (var ex in h.ExSpouses)
                    if (ex != null && graph.TryGetValue(ex, out var former)) r.Former.Add(former);
                if (!members.Contains(h)) continue;
                r.Member = true;
                r.Age = h.Age;
                r.Adult = h.Age >= age;
                r.Protected = h == clan.Leader || h == heir;
                r.Active = h.IsActive;
                r.Founder = !h.IsNotSpawned && !h.IsDisabled && h.DeathMark == KillCharacterAction.KillCharacterActionDetail.None;
                r.Block = Conflict(h);
                scores.TryGetValue(h, out r.Score);
            }
            return graph;
        }

        // Vlandian clans share one localization key. Its bound settlement distinguishes stable names.
        private static string NameKey(TextObject name)
        {
            var key = name.GetID();
            if (name.Attributes != null && name.Attributes.TryGetValue("ORIGIN_SETTLEMENT", out var value)
                && value is TextObject origin)
            {
                var id = origin.GetID();
                return key + ":" + (string.IsNullOrEmpty(id) ? origin.Value : id);
            }
            return key;
        }

        /// <summary>Strip one Chinese castle suffix only from the clan origin. Preserve localization IDs for unchanged names.</summary>
        private static TextObject NormalizeOrigin(TextObject homeName, bool isCastle)
        {
            var display = homeName?.ToString();
            return isCastle && display != null && display.EndsWith("\u5821", StringComparison.Ordinal)
                ? new TextObject(display.Substring(0, display.Length - 1))
                : homeName;
        }

        /// <summary>Missing variables can render as empty strings. Check bindings before accepting the rendered name.</summary>
        private static bool Complete(TextObject candidate, TextObject normalizedOrigin, bool vlandian, out string display)
        {
            display = null;
            if (candidate == null || string.IsNullOrWhiteSpace(candidate.Value)) return false;
            var raw = candidate.Value;
            if (raw.StartsWith("{=", StringComparison.Ordinal) || raw.StartsWith("{!", StringComparison.Ordinal))
                raw = raw.Substring(raw.IndexOf('}') + 1);
            if (vlandian || raw.Contains("{ORIGIN_SETTLEMENT}"))
            {
                var origin = normalizedOrigin?.ToString()?.Trim();
                if (string.IsNullOrWhiteSpace(origin) || candidate.Attributes == null ||
                    !candidate.Attributes.TryGetValue("ORIGIN_SETTLEMENT", out var bound) ||
                    !string.Equals(bound?.ToString()?.Trim(), origin, StringComparison.Ordinal)) return false;
                raw = raw.Replace("{ORIGIN_SETTLEMENT}", "");
                display = candidate.ToString()?.Trim();
                if (display == null || !display.Contains(origin)) return false;
            }
            if (raw.Contains("{") || raw.Contains("}")) return false;
            display = display ?? candidate.ToString()?.Trim();
            return !string.IsNullOrWhiteSpace(display) && !display.Contains("{") && !display.Contains("}");
        }

        /// <summary>Bound native retries before registration and retain the original localized object with its variables.</summary>
        internal static TextObject GenerateUniqueName(Func<TextObject> generate, TextObject homeName,
            bool vlandian, bool isCastle, TextObject[] existing, out string reason)
        {
            var normalizedOrigin = NormalizeOrigin(homeName, isCastle);
            var tokens = existing.Select(NameKey).ToArray();
            var names = existing.Select(n => n.ToString()?.Trim()).ToArray();
            for (int attempt = 0; attempt < 20; attempt++)
            {
                var candidate = generate();
                // The native generator returns a copy. Only bind its variable, never edit the settlement or rendered clan name.
                if (candidate?.Value?.Contains("{ORIGIN_SETTLEMENT}") == true && normalizedOrigin != null)
                    candidate.SetTextVariable("ORIGIN_SETTLEMENT", normalizedOrigin);
                if (!Complete(candidate, normalizedOrigin, vlandian, out var display) ||
                    !ClanSplitSelectionModel.Available(NameKey(candidate), display, tokens, names)) continue;
                reason = null;
                return candidate;
            }
            reason = "ClanNameExhausted";
            return null;
        }

        /// <summary>Members are sorted by ordinal ID. A conflict vetoes this week without revisiting lower ranks.</summary>
        internal static Relative FirstBlock(Family winner) => winner.Members.FirstOrDefault(x => x.Block != null);

        /// <summary>Resolve all scarce resources before CreateClan can publish an object.</summary>
        internal static ClanSplitPlan Build(Clan clan, HashSet<string> reserved, Diagnostics.SplitTrace trace, out string reason)
        {
            if (!ClanPopulationService.TryBuild(clan, out var pop, out reason)) return null;
            reason = "InvalidParent";
            var members = clan.AliveLords.Where(h => h.IsAlive && h.IsLord && h.CompanionOf == null &&
                !h.CharacterObject.IsTemplate).Distinct().ToArray();
            if (pop.AdultCount <= 8 || !members.Contains(clan.Leader) || clan.Leader.IsDisabled ||
                clan.Leader.IsNotSpawned || clan.Leader.DeathMark != KillCharacterAction.KillCharacterActionDetail.None || clan.Culture == null || clan.Banner == null ||
                Campaign.Current.Models.DiplomacyModel.MaxRelationLimit < 100) return null;
            var tree = ReadTree(clan, members, Campaign.Current.Models.AgeModel.HeroComesOfAge);
            var lookup = tree.ToDictionary(x => x.Value, x => x.Key);
            trace.Heir(tree.FirstOrDefault(x => x.Value.Protected && x.Key != clan.Leader).Key);
            var family = ClanSplitSelectionModel.Evaluate(tree.Values.ToArray(),
                (root, group, status, actor) => trace.Candidate(lookup, root, group, status, actor), out reason);
            if (family == null) return null;
            var blocked = FirstBlock(family);
            trace.Winner(family, lookup, blocked);
            if (blocked != null)
            {
                reason = blocked.Block;
                return null;
            }
            var moving = family.Members.Select(x => lookup[x]).ToArray();
            var kingdom = clan.Kingdom;
            var sites = clan.Fiefs.Select(t => t.Settlement).Distinct().ToArray();
            bool affiliated = kingdom != null && !kingdom.IsEliminated;
            var selected = ClanSplitSelectionModel.ChooseLand(affiliated, sites.Select(site => new Holding {
                Id = site.StringId, Castle = site.IsCastle, Prosperity = site.Town.Prosperity,
                Besieged = site.IsUnderSiege, Pending = affiliated && Pending(kingdom, site)
            }).ToArray(), out reason);
            var gift = sites.FirstOrDefault(site => site.StringId == selected);
            trace.Land(gift, sites.Length, affiliated);
            if (reason != null) return null;
            var home = gift ?? clan.HomeSettlement ?? clan.InitialHomeSettlement;
            if (home == null) { reason = "MissingHome"; return null; }
            var used = Clan.All.Where(c => !c.IsEliminated && c.Culture == clan.Culture).ToArray();
            var name = GenerateUniqueName(() => NameGenerator.Current.GenerateClanName(clan.Culture, home),
                home.Name, string.Equals(clan.Culture.StringId, "vlandia", StringComparison.OrdinalIgnoreCase), home.IsCastle,
                used.Select(c => c.Name).Where(n => n != null).ToArray(), out reason);
            if (name == null) return null;
            int icon = ClanSplitSelectionModel.FreeIcon(clan.Culture.PossibleClanBannerIconsIDs.ToArray(),
                used.SelectMany(c => new[] { c.Banner, c.ClanOriginalBanner }).Where(b => b != null)
                    .Select(b => b.GetIconMeshId()).ToArray());
            if (icon < 0) { reason = "BannerIconExhausted"; return null; }
            string id;
            int serial = 0;
            string seed;
            do
            {
                seed = "mp_branch_" + clan.StringId + "_" + (++serial);
                id = Campaign.Current.CampaignObjectManager.FindNextUniqueStringId<Clan>(seed);
            }
            while (reserved.Contains(id) || Clan.All.Any(c => c.StringId == id));
            return new ClanSplitPlan { Parent = clan, Kingdom = gift == null ? null : kingdom, Payer = clan.Leader,
                Founder = lookup[family.Leader], Root = lookup[family.Root], Moving = moving, Staying = members.Except(moving).ToArray(),
                Gift = gift, Home = home, Name = name, Icon = icon, Seed = seed, Id = id, Adults = family.Adults,
                Remaining = pop.AdultCount - family.Adults,
                Gold = ClanSplitSelectionModel.Grant(clan.Leader.Gold, family.Adults, pop.AdultCount) };
        }
    }
}
