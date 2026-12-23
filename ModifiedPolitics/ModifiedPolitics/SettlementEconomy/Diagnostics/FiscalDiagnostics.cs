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
            return TextObject.IsNullOrEmpty(name) ? new TextObject("{=MP_FiscalUnknown}unknown settlement").ToString() : name.ToString();
        }

        private static TextObject Reason(string code, string detail, string raw = null)
        {
            string template;
            switch (code)
            {
                case "MissingTariffPresentationContext": template = "{=MP_FiscalMissingTariffPresentationContext}Missing Tariff Presentation Context"; break;
                case "InvalidTariffForecast": template = "{=MP_FiscalInvalidTariffForecast}Invalid Tariff Forecast reported {VALUE}"; break;
                case "MissingTariffTitleFormat": template = "{=MP_FiscalMissingTariffTitleFormat}Missing Tariff Title Format"; break;
                case "TariffPresentationFailed": template = "{=MP_FiscalTariffPresentationFailed}Tariff Presentation Failed reported {VALUE}"; break;
                case "NegativeNativeVillageIncome": template = "{=MP_FiscalNegativeNativeVillageIncome}Negative Native Village Income reported {VALUE}"; break;
                case "InvalidCulturalBonus": template = "{=MP_FiscalInvalidCulturalBonus}Invalid Cultural Bonus reported {VALUE}"; break;
                case "MissingAssetDispatcher": template = "{=MP_FiscalMissingAssetDispatcher}Missing Asset Dispatcher"; break;
                case "InvalidTariffContext": template = "{=MP_FiscalInvalidTariffContext}Invalid Tariff Context"; break;
                case "InvalidNativeTariff": template = "{=MP_FiscalInvalidNativeTariff}Invalid Native Tariff reported {VALUE}"; break;
                case "InvalidRevenueSmoothing": template = "{=MP_FiscalInvalidRevenueSmoothing}Invalid Revenue Smoothing reported {VALUE}"; break;
                case "InvalidRawWithdrawal": template = "{=MP_FiscalInvalidRawWithdrawal}Invalid Raw Withdrawal reported {VALUE}"; break;
                case "TaxPoolOverflow": template = "{=MP_FiscalTaxPoolOverflow}Tax Pool Overflow reported {VALUE} with withdrawal {RAW}"; break;
                case "InvalidVillageContext": template = "{=MP_FiscalInvalidVillageContext}Invalid Village Context"; break;
                default: return new TextObject("{=MP_FiscalOther}Unknown reason {CODE}").SetTextVariable("CODE", code);
            }
            var text = new TextObject(template).SetTextVariable("VALUE", detail);
            if (raw != null) text.SetTextVariable("RAW", raw);
            return text;
        }

        /// <summary>Reports a skipped tariff row once per named town/reason; native rows and all fiscal state are retained.</summary>
        internal void PresentationFailure(Settlement settlement, string reason, string detail)
        {
            Clan owner = settlement?.OwnerClan;
            if (!CanLog(owner) || !_reported.Add("Presentation:" + settlement.StringId + ":" + reason)) return;
            ModLogger.FileWarn(new TextObject("{=MP_FiscalUIOmitted}[Fiscal UI] Tariffs at {PLACE} owned by {CLAN} were hidden because {WHY}. Native rows were retained.")
                .SetTextVariable("PLACE", DisplayName(settlement)).SetTextVariable("CLAN", owner.Name)
                .SetTextVariable("WHY", Reason(reason, detail)).ToString());
        }

        /// <summary>Rejects invalid native inputs once per named asset and reason, without guessing replacement values.</summary>
        internal void InvalidInput(Clan clan, Settlement settlement, string reason, string detail, string raw = null)
        {
            if (!CanLog(clan) || !_reported.Add(reason + ":" + settlement?.StringId)) return;
            ModLogger.FileWarn(new TextObject("{=MP_FiscalInput}[Fiscal] {CLAN} at {PLACE} excluded invalid input because {WHY}.")
                .SetTextVariable("PLACE", DisplayName(settlement)).SetTextVariable("CLAN", clan.Name)
                .SetTextVariable("WHY", Reason(reason, detail, raw)).ToString());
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
            ModLogger.FileError(new TextObject("{=MP_FiscalEvent}[Fiscal] {CLAN} withdrew {ASSET} at {PLACE} with net income {NET}. The notification failed and the withdrawal will not be retried. Error was {ERROR}.")
                .SetTextVariable("PLACE", DisplayName(settlement)).SetTextVariable("CLAN", clan.Name)
                .SetTextVariable("ASSET", new TextObject(asset == "Village" ? "{=MP_FiscalVillage}village taxes" : "{=MP_FiscalTariff}tariffs"))
                .SetTextVariable("NET", net).SetTextVariable("ERROR", exception.GetType().Name + " " + exception.Message).ToString());
        }

        /// <summary>Reports one named binding mismatch per model lifetime without repairing or charging foreign records.</summary>
        internal void VillageMismatch(Clan clan, Village village, Settlement expected)
        {
            if (!CanLog(clan)) return;
            string key = "Binding:" + village?.Settlement?.StringId + ":" + expected?.StringId;
            if (!_reported.Add(key)) return;
            ModLogger.FileWarn(new TextObject("{=MP_FiscalBinding}[Fiscal] {CLAN} has a binding or ownership mismatch between {VILLAGE} and {PLACE}. Native income retained without relief.")
                .SetTextVariable("CLAN", clan.Name).SetTextVariable("VILLAGE", DisplayName(village?.Settlement))
                .SetTextVariable("PLACE", DisplayName(expected)).ToString());
        }

        /// <summary>Preserves native withdrawal semantics for an anomalous negative pool, reporting it once per named asset.</summary>
        internal void NegativePool(Clan clan, Settlement settlement, int pool, int raw)
        {
            if (pool >= 0 || !CanLog(clan) ||
                !_reported.Add("NegativePool:" + settlement?.StringId)) return;
            ModLogger.FileWarn(new TextObject("{=MP_FiscalNegative}[Fiscal] {CLAN} at {PLACE} has a tax pool of {POOL} and calculated withdrawal of {RAW}. Native pool changes are preserved and net income cannot be negative.")
                .SetTextVariable("CLAN", clan.Name).SetTextVariable("PLACE", DisplayName(settlement))
                .SetTextVariable("POOL", pool).SetTextVariable("RAW", raw).ToString());
        }

        /// <summary>Reports model registration conflicts once; both relief ends must use the paired models.</summary>
        internal void ModelConflict()
        {
            if (!_reported.Add("ModelConflict")) return;
            var missing = new TextObject("{=MP_FiscalMissing}unavailable").ToString();
            ModLogger.FileWarn(new TextObject("{=MP_FiscalConflict}[Fiscal] Feudal tax relief is unavailable. Active tax model is {TAX} and finance model is {FINANCE}.")
                .SetTextVariable("TAX", Campaign.Current?.Models?.SettlementTaxModel?.GetType().FullName ?? missing)
                .SetTextVariable("FINANCE", Campaign.Current?.Models?.ClanFinanceModel?.GetType().FullName ?? missing).ToString());
        }
    }
}
