# War weariness implementation and validation

Date: 2026-12-21. Branch: main. Base and final HEAD: b7f952d0b7903e9bd600e25dfb10b2a775286813. Changes are uncommitted. No deployment, commit, push or changes to other modules.

## Implemented behavior

- WarDispositionManager owns the campaign-instance Dictionary<Kingdom, CampaignTime> and SyncData key `_modifiedPoliticsKingdomWarStateStartTimes`. Existing keys, class IDs, field IDs, clan data layout and tracking-start semantics remain intact. The existing save definer additionally registers this dictionary container; Kingdom and CampaignTime are native saved types.
- SyncData restores data only. Session launch initializes kingdom dates before clan initialization, keeps valid saved dates, removes peaceful/eliminated/stale kingdoms, and reconstructs missing or invalid dates from the longest valid formal war. Unknown native dates use the existing tracking fallback, bounded by campaign age. No usable fallback means the current campaign date.
- WarDeclared and MakePeace reconcile both formal kingdom participants after native stance updates. A surviving formal war preserves the original date; the last peace removes it; a new war after full peace records Now. Destruction removes the destroyed kingdom and reconciles surviving kingdoms. Callbacks never write Value or PeaceStartTime and never execute daily return.
- Daily calculation reads kingdom dates and computes enemy count once per kingdom in an ephemeral local snapshot dictionary. It never repairs saved dates. Missing dates use zero duration and a once-per-kingdom warning. Legacy wartime clans outside formal kingdoms retain base fatigue only.
- Formula and defaults match the plan: base 0.004, time bonus 5, time half-saturation 200 days, enemy bonus 2, enemy half-saturation 3. Double intermediates, fractional days and a rate ceiling of one prevent overshoot. Missing new XML attributes inherit defaults; explicit invalid values fail configuration loading.
- Full peace preserves disposition and uses the existing personality-baseline recovery, including the one-point snap. Event gains, diplomacy proposals, eligibility and personality baseline calculation are unchanged.
- The existing UI displays continuous kingdom war duration and calculates its daily trend with the same formula. Layout is unchanged.
- Lifecycle and daily diagnostics have English source templates and Chinese resources, player-current-kingdom filtering, display names, and matching placeholders. Daily trends are file-only Debug; the old daily global Info aggregate is removed.

## Native call-order evidence

- `code/DeclareWarAction.cs`: ApplyInternal calls FactionManager.DeclareWar at line 15, before OnWarDeclared at line 60.
- `code/MakePeaceAction.cs`: ApplyInternal calls FactionManager.SetNeutral at line 16, before OnMakePeace at line 44.
- `code/FactionManager.cs`: SetStance changes StanceType and refreshes both FactionsAtWarWith caches at lines 123-132. SetNeutral likewise refreshes both caches at lines 145-159.
- `code/DestroyKingdomAction.cs`: DeactivateKingdom occurs at line 12; RemoveFactionsFromCampaignWars at line 28; OnKingdomDestroyed at line 29. Kingdom.DeactivateKingdom sets IsEliminated. FactionManager removes the affected stances and refreshes enemy caches before the event. Counting also excludes eliminated enemies explicitly.
- Direct calls in Kingdom.Deserialize and Clan.Deserialize establish initial XML relationships without diplomatic events; session initialization covers them. The inspected decompiled source has no additional runtime formal-kingdom mutation route requiring another subscription or Harmony patch. This inspection is limited to the decompiled files available in `code`.
- Main registers exactly one WarDispositionManager behavior. No new Harmony patch or static campaign-object cache was added.

## Observed validation

| Check | Result | Evidence / limits |
| --- | --- | --- |
| Debug build, --no-restore | PASS | Zero errors; 11 existing environment/obsolete-API warnings |
| Release build, --no-restore | PASS | Zero errors; 17 existing environment/obsolete-API warnings, including referenced ModifiedArmy compilation |
| Test-WarWeariness.ps1 | PASS | Executes production DLL methods through reflection |
| Formula matrix and actual daily deltas | PASS | All 28 multiplier table cells, W -100/0/80/100, D 400 N 2 |
| Smoothness / bounds | PASS | Fractional days, time and enemy monotonicity, decreasing time marginal gains, zero rate, rate saturation and extreme legal inputs |
| Configuration | PASS | Shipped XML, absent new attributes, invalid numbers, invalid rate, invalid saturation constants and overflowing multiplier limit |
| Native-date normalization | PASS | Valid 400-day date, future/pre-campaign/zero/NaN/Infinity dates, zero fallback and bounded tracking fallback |
| Diplomacy timeline policy | PASS | Production manager date mutation policy; both participants, duplicate callbacks, overlapping wars, partial/full peace, last-enemy removal, same-day restart |
| Peace numerical regression | PASS | W -65, baseline 0, first peace day returns +0.325 using the production legacy formula |
| Synthetic simulation | PASS | 363 scenarios of 1000 days, described below; these are not real campaign replays |
| Chinese localization XML / placeholder parity | PASS | Parsed XML, unique diagnostic translations and matching placeholders |
| Test-PoliticalBloc.ps1 | PASS | Existing regression: 122 golden rows, 4 replay pairs x 50 weeks, 65 worlds x 50 weeks and lifecycle checks |
| git diff --check | PASS | No whitespace errors |
| Native event delivery / real save round trip | BLOCKED | No running campaign was used; the headless harness cannot validate game serialization or actual event delivery |
| Real old-save migration / clan kingdom switch / save compatibility | BLOCKED | Requires actual game/save evidence; no save-compatibility acceptance is claimed |

The date-policy harness uses native CampaignTime values with an explicitly initialized synthetic ticks-per-day conversion and uninitialized Kingdom identity objects. It tests the actual manager mutation policy, not the native faction engine. Date comparisons allow 0.002 days for the native float-based Days factory. Serializer and native event delivery remain separate blocked checks.

## Synthetic simulation evidence

`WarWearinessSimulation.csv` contains exact results. Fixed-enemy cases cover initial values -100/-40/0/40/100, 1-4 enemies, event gains -2/0/1/2/4/6, and old/new/new-with-400-day-migration modes. Three additional scenarios use the plan's overlapping diplomacy timeline and a 50-day peace interval. Each step applies daily return, clamp, synthetic event gain, clamp. Peace uses the production recovery formula and original snap rule. Math.Clamp is explicitly invoked with double bounds to preserve fractional values.

For initial W 100, two enemies, and synthetic daily gain +2:

| Mechanism | First day below +50 | Day-1000 value |
| --- | ---: | ---: |
| Old base fatigue | Never | 100 |
| New fatigue, start at day 0 | 126 | -35.192834 |
| New fatigue, migrate from day 400 | 20 | -37.842726 |

The rate at fixed D 400 / N 2 is 0.026; actual daily changes for W 100/80/0/-100 are -5.2/-4.68/-2.6/0. At this frozen rate, a +2 daily gain has equilibrium -23.076923 and +4 has equilibrium 53.846154. Strong gains can still sustain willingness to fight; the implementation does not force peace.

Illustrative localized diagnostic format, not a captured game log:

`[战争倾向] 王国名称，氏族名称：连续参战 400 天；敌对王国 2 个；基础速率 0.004；时间系数 4.333333；敌国系数 1.5；综合倍率 6.5；实际回归速率 0.026；变化前 80；实际变化 -4.68；变化后 75.32。`

## Game acceptance still required

1. Load an old save with an ongoing 400-day war; confirm one migration diagnostic and no immediate Value reset.
2. Declare a second formal war; make peace with only one opponent; verify the continuous date is retained and enemy count changes.
3. End every war at W -65; verify no callback changes W, then verify the next daily tick follows the old peace formula.
4. Save/reload during war and peace; verify dates, values, original keys and peace tracking remain correct.
5. Eliminate one of several enemies, then the last enemy; verify preservation then clearing of the date.
6. Change a clan's kingdom and compare player/AI clans; verify the next trend reads the new kingdom and executes once per day.
7. Start a second campaign in the same game process; verify no date state leaks between campaign instances.

## Changed files

Runtime: WarDisposition/Config/WarDispositionConfig.cs; Models/Calculation/WarDispositionDailyReturnCalculator.cs; Models/Persistence/WarDispositionManager.cs, WarDispositionSaveDefiner.cs and WarWearinessDiagnostics.cs; UI/WarDispositionUI.cs.
Resources: ModuleData/war_disposition.xml and ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml.
Validation: tests/Test-WarWeariness.ps1, tests/WarWearinessSimulation.csv and this report.
