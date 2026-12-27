// Save boundary for a single campaign. Old type definitions remain available to the engine.
using System;
using System.Collections.Generic;
using System.IO;
using ModifiedPolitics.PoliticalBloc.Domain;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.PoliticalBloc.Persistence
{
    internal sealed class BlocLedger
    {
        private const string Prefix = "ModifiedPolitics.PoliticalBloc.";
        private const int Version = 2;
        internal List<PoliticalBlocRecord> Blocs = new List<PoliticalBlocRecord>();
        internal List<PoliticalBlocMembershipRecord> Members = new List<PoliticalBlocMembershipRecord>();
        internal List<PoliticalBlocCooldownRecord> Cooldowns = new List<PoliticalBlocCooldownRecord>();
        internal List<RoyalTransitionRecord> Pending = new List<RoyalTransitionRecord>();
        internal int Sequence = 1;
        internal int LastWeek = -1;

        /// <summary>Only a complete absence of v2 keys denotes first initialization. Never import v1 rosters.</summary>
        internal void Sync(IDataStore store)
        {
            int version = Version;
            bool found = store.SyncData(Prefix + "Version.v2", ref version);
            if (store.IsLoading && found && version != Version)
                throw new InvalidDataException("Unsupported political bloc version " + version);
            var keys = new[]
            {
                store.SyncData(Prefix + "Blocs.v2", ref Blocs),
                store.SyncData(Prefix + "Memberships.v2", ref Members),
                store.SyncData(Prefix + "Cooldowns.v2", ref Cooldowns),
                store.SyncData(Prefix + "Transitions.v2", ref Pending),
                store.SyncData(Prefix + "NextBlocSequence.v2", ref Sequence),
                store.SyncData(Prefix + "LastProcessedWeek.v2", ref LastWeek)
            };
            if (!store.IsLoading) return;
            if (Array.Exists(keys, key => key != found))
                throw new InvalidDataException("Incomplete political bloc data");
            if (!found)
            {
                Blocs = new List<PoliticalBlocRecord>();
                Members = new List<PoliticalBlocMembershipRecord>();
                Cooldowns = new List<PoliticalBlocCooldownRecord>();
                Pending = new List<RoyalTransitionRecord>();
                Sequence = 1;
                LastWeek = -1;
            }
            if (Blocs == null || Members == null || Cooldowns == null || Pending == null || Sequence < 1 || LastWeek < -1)
                throw new InvalidDataException("Invalid political bloc data");
        }

        /// <summary>Claim each campaign week once, including across reloads. Do not replay missing weeks.</summary>
        internal bool TryBegin(int week)
        {
            if (week < 0 || week <= LastWeek) return false;
            LastWeek = week;
            return true;
        }
    }
}
