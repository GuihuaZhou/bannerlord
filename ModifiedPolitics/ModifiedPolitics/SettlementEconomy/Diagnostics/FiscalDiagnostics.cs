// Campaign model-owned diagnostics contain only deduplication keys, never game
// references or fiscal state. File warnings obey the shared player-kingdom filter.
using System.Collections.Generic;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementEconomy.Diagnostics
{
    internal sealed class FiscalDiagnostics
    {
        private readonly HashSet<string> _reported = new HashSet<string>();
        private readonly Dictionary<string, int> _settlementDays = new Dictionary<string, int>();

        private static bool CanLog(Clan clan) => Campaign.Current != null && clan != null &&
            RecruitmentLogFilter.ShouldLog(clan);

        private static string DisplayName(Settlement settlement)
        {
            TextObject name = settlement?.Party == null ? null : settlement.Name;
            return TextObject.IsNullOrEmpty(name) ? "Unavailable settlement" : name.ToString();
        }

        /// <summary>Reports a skipped tariff row once per named town/reason; native rows and all fiscal state are retained.</summary>
        internal void PresentationFailure(Settlement settlement, string reason, string detail)
        {
            Clan owner = settlement?.OwnerClan;
            if (!CanLog(owner) || !_reported.Add("Presentation:" + settlement.StringId + ":" + reason)) return;
            ModLogger.FileWarn($"[Fiscal UI] Town {DisplayName(settlement)}; owner {owner.Name}; " +
                $"result=TariffRowOmitted; reason={reason}; {detail}; native rows retained.");
        }

        /// <summary>Rejects invalid native inputs once per named asset and reason, without guessing replacement values.</summary>
        internal void InvalidInput(Clan clan, Settlement settlement, string reason, string detail)
        {
            if (!CanLog(clan) || !_reported.Add(reason + ":" + settlement?.StringId)) return;
            ModLogger.FileWarn($"[Fiscal] Settlement {DisplayName(settlement)}; owner {clan?.Name}; " +
                $"result=InvalidInput; reason={reason}; {detail}; invalid input excluded from custom calculation.");
        }

        /// <summary>Records one successful withdrawal per asset/day at Debug; diagnostics never repeat the mutation.</summary>
        internal void Withdrawal(Clan clan, Settlement settlement, string asset, int before, int after,
            int gross, long requested, int net)
        {
            if (!CanLog(clan) || settlement == null) return;
            double days = CampaignTime.Now.ToDays;
            if (double.IsNaN(days) || double.IsInfinity(days) || days < 0d || days > int.MaxValue) return;
            int day = (int)days;
            string key = asset + ":" + settlement.StringId;
            if (_settlementDays.TryGetValue(key, out int previous) && previous == day) return;
            _settlementDays[key] = day;
            ModLogger.FileDebug($"[Fiscal] Settlement {DisplayName(settlement)}; owner {clan.Name}; asset={asset}; " +
                $"result=PoolWithdrawn; poolBefore={before}; poolAfter={after}; gross={gross}; " +
                $"requestedRelief={requested}; appliedRelief={gross - net}; net={net}.");
        }

        /// <summary>Reports a failed native callback after withdrawal without retrying, reversing or duplicating the settlement.</summary>
        internal void AssetEventFailed(Clan clan, Settlement settlement, string asset, int net, System.Exception exception)
        {
            if (!CanLog(clan) || !_reported.Add("AssetEvent:" + asset + ":" + settlement?.StringId)) return;
            ModLogger.FileError($"[Fiscal] Settlement {DisplayName(settlement)}; owner {clan.Name}; asset={asset}; " +
                $"result=AssetEventFailed; net={net}; pool withdrawal already applied; no retry; exception={exception}");
        }

        /// <summary>Records a bounded read-only town assessment; this is not evidence of a completed gold settlement.</summary>
        internal void TaxAssessment(Clan clan, Settlement settlement, float gross, long shortfall, float net)
        {
            if (!CanLog(clan) || settlement == null) return;
            double days = CampaignTime.Now.ToDays;
            if (double.IsNaN(days) || double.IsInfinity(days) || days < 0d || days > int.MaxValue) return;
            string key = "TaxAssessment:" + settlement.StringId;
            int day = (int)days;
            if (_settlementDays.TryGetValue(key, out int previous) && previous == day) return;
            _settlementDays[key] = day;
            ModLogger.FileDebug($"[Fiscal] Fortification {DisplayName(settlement)}; owner {clan.Name}; result=Assessed; " +
                $"gross={gross}; villageShortfall={shortfall}; appliedRelief={gross - net}; net={net}; readOnly=true.");
        }

        /// <summary>Reports one named binding mismatch per model lifetime without repairing or charging foreign records.</summary>
        internal void VillageMismatch(Clan clan, Village village, Settlement expected)
        {
            if (!CanLog(clan)) return;
            string key = "Binding:" + village?.Settlement?.StringId + ":" + expected?.StringId;
            if (!_reported.Add(key)) return;
            ModLogger.FileWarn($"[Fiscal] Village {DisplayName(village?.Settlement)}; owner {village?.Bound?.OwnerClan?.Name}; " +
                $"fortification {DisplayName(expected)}; fortificationOwner {expected?.OwnerClan?.Name}; " +
                "relief rejected; reason=VillageBindingOrOwnerMismatch; native income retained.");
        }

        /// <summary>Preserves native withdrawal semantics for an anomalous negative pool, reporting it once per named asset.</summary>
        internal void NegativePool(Clan clan, Settlement settlement, int pool, int raw)
        {
            if (pool >= 0 || !CanLog(clan) ||
                !_reported.Add("NegativePool:" + settlement?.StringId)) return;
            ModLogger.FileWarn($"[Fiscal] Settlement {DisplayName(settlement)}; owner {clan?.Name}; " +
                $"reason=NegativeTaxPool; pool={pool}; rawWithdrawal={raw}; native pool delta retained; net income clamped nonnegative.");
        }

        /// <summary>Reports model registration conflicts once; both relief ends must use the paired models.</summary>
        internal void ModelConflict()
        {
            if (!_reported.Add("ModelConflict")) return;
            ModLogger.FileWarn("[Fiscal] Paired fiscal models are unavailable; reason=FiscalModelRegistrationConflict; " +
                "custom feudal relief disabled as a pair. Active tax=" + Campaign.Current?.Models?.SettlementTaxModel?.GetType().FullName +
                "; active finance=" + Campaign.Current?.Models?.ClanFinanceModel?.GetType().FullName);
        }
    }
}
