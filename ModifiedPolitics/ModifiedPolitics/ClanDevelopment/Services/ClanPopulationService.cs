// Reads native membership and fief authority; unreliable snapshots never become zero-population updates.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanDevelopment.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
namespace ModifiedPolitics.ClanDevelopment.Services
{
    internal static class ClanPopulationService
    {
        /// <summary>Independent noble clans qualify; temporary mercenary service does not change clan type.</summary>
        internal static bool IsEligible(Clan clan) => Campaign.Current != null && clan != null && !string.IsNullOrWhiteSpace(clan.StringId) &&
            clan != Clan.PlayerClan && clan.IsNoble && !clan.IsEliminated && !clan.IsBanditFaction &&
            !clan.IsRebelClan && !clan.IsMinorFaction && !clan.IsClanTypeMercenary;

        /// <summary>Counts real living lords at the active age threshold and verifies native fief ownership.</summary>
        internal static bool TryBuild(Clan clan, out ClanPopulationSnapshot snapshot, out string reason)
        {
            snapshot = null; reason = "NotApplicable";
            try
            {
                if (!IsEligible(clan)) return false;
                var campaign = Campaign.Current;
                var models = campaign?.Models;
                var ageModel = models?.AgeModel;
                if (ageModel == null) { reason = "MissingAgeModel"; return false; }
                int threshold = ageModel.HeroComesOfAge;
                var lords = clan.AliveLords;
                var fiefs = clan.Fiefs;
                if (threshold <= 0 || lords == null || fiefs == null) { reason = "IncompletePopulationInput"; return false; }
                var heroes = new HashSet<Hero>(); var ids = new HashSet<string>(StringComparer.Ordinal);
                int adults = 0, minors = 0;
                foreach (var hero in lords.ToArray())
                {
                    if (hero == null) { reason = "MissingHero"; return false; }
                    if (!heroes.Add(hero)) continue;
                    var character = hero.CharacterObject;
                    if (character == null) { reason = "MissingCharacterObject"; return false; }
                    if (!hero.IsAlive || character.IsTemplate || !hero.IsLord || hero.CompanionOf != null) continue;
                    if (hero.Clan != clan) { reason = "InconsistentHeroClan"; return false; }
                    if (string.IsNullOrWhiteSpace(hero.StringId) || !ids.Add(hero.StringId)) { reason = "DuplicateHeroId"; return false; }
                    float age = hero.Age;
                    if (float.IsNaN(age) || float.IsInfinity(age) || age < 0) { reason = "InvalidHeroAge"; return false; }
                    if (age >= threshold) adults++; else minors++;
                }
                var settlements = new HashSet<Settlement>();
                var settlementIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var town in fiefs.ToArray())
                {
                    var settlement = town?.Settlement;
                    if (settlement == null || settlement.OwnerClan != clan || !(settlement.IsTown || settlement.IsCastle))
                    { reason = "InconsistentFiefOwner"; return false; }
                    if (!settlements.Add(settlement)) continue;
                    if (string.IsNullOrWhiteSpace(settlement.StringId) || !settlementIds.Add(settlement.StringId))
                    { reason = "DuplicateFiefId"; return false; }
                }
                snapshot = new ClanPopulationSnapshot(clan.StringId, adults, minors, settlements.Count);
                reason = null; return true;
            }
            catch (Exception exception) when (exception is NullReferenceException || exception is InvalidOperationException || exception is ArgumentException)
            { reason = "SnapshotReadFailed: " + exception; return false; }
        }
    }
}
