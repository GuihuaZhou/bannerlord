# Clan development phase 1 — implementation and acceptance

Date: 2026-12-13 (Asia/Shanghai). Branch: `main`. Source HEAD: `c623680c32abc97db41aed2a72366850fc3a38e9`.
The plan's older baseline was `400fb6968f1cdedbcc41b08b61c18766e0aee11b`; implementation uses current source, preserving existing influence and voting changes.
Only root `AGENTS.md` applies; no module-local AGENTS files exist under ModifiedPolitics or ModifiedFamily.
Pre-existing untracked design documents remain untouched. No commit, push, deployment, or game-save modification was performed.

## Implemented behavior

- Fertility model, scope, native Prefix and pregnancy diagnostics moved to ModifiedFamily/Pregnancy at user request. See ModifiedFamily/tests/PregnancyAcceptance.md; no explicit installer, no cross-module dependency. Political population/tendency/lineage state stays here.
- Population snapshot: native `AliveLords`, real living lords, no companions/templates, correct current clan, object deduplication and duplicate-ID detection. Captured/disabled/unspawned living real lords remain included. Active AgeModel defines adulthood; minors do not enter tendency calculation.
- Fiefs: verified native town/castle settlement ownership, object/ID deduplication. Villages do not count. Unreliable membership/age/fief input preserves the old tendency for that week.
- Only `CampaignEvents.WeeklyTickEvent` settles. Week = floor(`CampaignStartTime.ElapsedDaysUntilNow / CampaignTime.DaysInWeek`), consuming the current week before per-clan mutation. Same/backward week is ignored, jumped weeks settle once without backfill. Global prerequisite failure does not advance the marker; per-clan failure skips that clan until the next week.
- A<=8: -10/week. A>8: max(2, 2*(A-8)+6-2*F)/week. Clamp 0–100; sparse zero state. At 100 there is no split, reset, pending task or cooldown. Only confirmed eliminated clans have dynamic tendency removed; lineage history remains.
- Diagnostics use the existing logger/localization. Only zero→positive, below-limit→100 and positive→zero transitions log. Per-entity errors are player-kingdom-filtered and deduplicated; successful reads clear their diagnostic key. System compatibility/load validation warnings are lifecycle-deduplicated. Logging never retries a mutation.

## State ownership and persistence

The Behavior alone owns `_splitTendencies`, `_clanLineages`, `_lastProcessedWeek`.
Mutation order: acquire global week and clan snapshot → mark consumed week → validate each clan → calculate once → commit sparse entry → best-effort diagnostics. No native resources are written and no rollback/compensation is introduced.

Keys, all new:

1. `ModifiedPolitics.ClanDevelopment.SplitTendencies.v1` (`Dictionary<string,int>`)
2. `ModifiedPolitics.ClanDevelopment.Lineages.v1` (`Dictionary<string,ClanLineageData>`)
3. `ModifiedPolitics.ClanDevelopment.LastProcessedWeek.v1` (`int`, default -1)

New `ClanDevelopmentSaveDefiner` base ID **2026121202**, local class ID **1**, no matching base ID found elsewhere in repository runtime sources.
Record fields remain 1=ParentClanId, 2=BranchRootHeroId, 3=FoundingLeaderHeroId, 4=FoundedTime (`CampaignTime`).
Registers only `Dictionary<string,ClanLineageData>`; required ModifiedArmy's existing `FiefSaveDefiner` already registers `Dictionary<string,int>`. No dependency declaration changes.
SyncData restores nonnull dictionaries and ordinal comparison without world reads. Session validation clamps loaded out-of-range tendency values, summarizes repairs, and preserves corrupt lineage history while failing only affected queries.

Normal new/old saves start with empty lineage history. No automatic inference from existing bloodlines or clan creation events.
`Current.Lineages` exposes detached record/collection queries for parent, root, generation, direct/all branches, nearest common ancestor, same lineage and strict descent. Known IDs include current native clans plus historical keys and valid parent IDs. Unknown IDs never become roots by default. Traversals are iterative and cycle-safe.
Internal registration has **no Campaign execution caller**. It validates IDs/time, parent chains, history collision, conflicting replay and synthetic known-ID resolver; identical replay is idempotent. A future actual split coordinator must prove the new native clan identity, branch selection and successful resource transfer before invoking it. The present resolver cannot by itself prove that a native clan was newly created.

## Verification evidence

| Check | Result | Evidence / limit |
|---|---|---|
| Debug build, actual installed DLL references | PASS | `dotnet build ... --no-restore -c Debug`; existing architecture/environment/obsolete-API warnings remain; no new package/framework changes |
| P01–P06 | PASS | Production reflection calls moved to ModifiedFamily/tests/Test-Pregnancy.ps1; same fixtures and parameters |
| P07 | PARTIAL | Pure method only accepts age/children/perk inputs; actual native Hero/clan combinations require game evidence |
| T01–T15 mathematical policies | PASS | Production reflection calls: threshold, land, saturation, decay, 13-week fixture, monotonicity, negative rejection, int extremes |
| L01–L10 query/registration policies | PASS | Synthetic dictionary and production service, historical missing parents, cycles/null records, independent valid trees, replay/collision, detached DTO/collections |
| Native target signature | PASS | Loaded installed `TaleWorlds.CampaignSystem.dll`, exact Hero parameter and float/instance/nonabstract method |
| Save metadata and forbidden writes | PASS | Four save fields, new base-ID search, one weekly subscription, no native resource mutation/pregnancy execution calls |
| Localization | PASS | New IDs unique in Chinese XML and English/Chinese placeholder sets match |
| Whitespace/diff scope | PASS | `git diff --check`; source modifications limited to ModifiedPolitics |
| R01–R17 live integration | BLOCKED | No isolated game execution or save round trip performed; details below |

The test process initializes only native CampaignTime's ticks-per-day conversion scale (otherwise ToDays returns NaN outside Campaign initialization). This isolated fixture does not simulate event dispatch or SaveSystem and never opens a real Campaign/save. Initial compilation exposed inaccessible `CampaignTime.NumTicks`; the final code uses public `ToDays` and exact `Equals` instead.

Diagnostic template illustration (not a captured game log): a named clan in the player's kingdom with 9 adults, 0 minors and 1 fief changes 0→6 on its first native weekly event, emitting the localized `MP_ClanDevelopment_TendencyStarted` template with those values. At 6→12 no ordinary weekly log is emitted. No actual game log is claimed.

## Live acceptance still required

Use an isolated copy of a save, with logging enabled as needed. The following are not implied by compilation or pure tests:

| IDs | Required observed evidence |
|---|---|
| R01–R02 | One Behavior/listener per Campaign; new and existing saves initialize without backfill or false lineage |
| R03–R05 | Real 8/9/10+ adult clans, captured/disabled/unspawned/dead/companion transitions, marriage transfers, fief/village/ownership changes; other kingdoms still calculate without per-entity logs |
| R06–R08 | Normal and Fast native week boundaries, duplicate same-week callback, reload and another save, 100 saturation and decay to zero |
| R09–R11 | Existing pregnancies deliver normally; valid player-clan native route remains; temporary incomplete default-model inputs return zero without new adapter exceptions |
| R12–R13 | Third-party active model/derived model/other Harmony owners, with and without ModifiedFamily; enhancement declines without changing other features |
| R14 | Save/reload nonzero tendencies and consumed week; no duplicate update or dropped state |
| R15 | Isolated synthetic nonempty lineage through real SaveSystem: metadata/fields/container/history survive. **BLOCKED: no safe synthetic Campaign save harness available**. Empty history or reflection tests cannot stand in for this |
| R16 | English/Chinese logs, file levels, no kingdom/kingdom switches, bounded failure logging |
| R17 | Multi-year sample: starting maternal ages, historical children, contact conditions, difficulty/Fast and other mods; record births/active pregnancies/adult populations/tendencies periodically. Do not claim 2–4 offspring guaranteed or long-term balance from short observations |

These blocked runtime checks prevent claiming full acceptance; no dependent deployment or further gameplay phase was performed.

## Files and reproduction

Added under `ModifiedPolitics/ModifiedPolitics/ClanDevelopment/`:
`Domain/{ClanDevelopmentRules,ClanLineageData,ClanPopulationSnapshot}.cs`,
`Models/ClanSplitTendencyModel.cs`,
`Services/{ClanPopulationService,ClanLineageService}.cs`,
`Behaviors/ClanDevelopmentBehavior.cs`,
`Persistence/ClanDevelopmentSaveDefiner.cs`, `Diagnostics/ClanDevelopmentDiagnostics.cs`.
Modified `Main.cs` (one Behavior registration line) and `ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` (five translations).
Added `tests/Test-ClanDevelopment.ps1` and this acceptance record.

```powershell
Set-Location D:\workspace\bannerlord
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedPolitics\tests\Test-ClanDevelopment.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedFamily\tests\Test-Pregnancy.ps1
git diff --check
```

Actual clan creation, Hero/fief/gold/troop transfer, landless-clan elimination changes, lineage-based political decisions and UI are deliberately outside this phase. ModifiedFamily now owns fertility integration; ModifiedArmy runtime source, dependency declarations, original save identities, existing policy formulae and deployment scripts are unchanged.
