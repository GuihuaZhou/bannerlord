# V4 implementation checkpoint — incomplete

Date: 2026-12-10. Repository: `D:\workspace\bannerlord`, branch `main`.
Starting HEAD: `4c155a37aa27ae1245a59f42ce33f9a42d36fdc4`.
Observed later HEAD: `44cabdb8242483adeeccb289ab4c4341a9166fb2` (an independently created ModifiedTroops commit; this task did not commit).

This checkpoint is **not completion of the V4 plan**. B/C have not been implemented. Existing layer/search optimization and per-party financial execution remain active. The unchanged 17 behavior tests validate that existing implementation, not V4 greedy optimization.

| Stage | Status | Actual scope and outstanding work |
|---|---|---|
| A | Partial | Fixed final wage composition using native explanation flattening; forecast uses TotalWage truncation; added explicit roster/exemption helpers and detached recruitment rosters with clone isolation and whole-batch marginal admission. Native Party/Perk/building integration, full planned-party approximation comparison, and game evidence remain unverified. |
| B | Blocked/not implemented | No replacement of the old search solver, no clan-wide candidate coordinator, no persisted hysteresis. Pending explicit acceptance of the identified missing runtime evidence before advancing the dependent phase under root AGENTS section 5. |
| C | Blocked/not implemented | No new financial manifests/routes, garrison dismissal workflow, exact return task persistence, or V4 secondary-party disband decision. Existing V3 execution paths remain. |
| D | Partial | Entry and per-iteration gates, live allocation read (including newly converted parties), outer wage/binding-token cleanup, and wage rejection classification implemented. Installed DLL transpiler shape verified; actual multi-spawn 7500→4500→1500 and callback/exception execution require game/harness evidence. |
| E | Partial | Final CreateArmy duplicate guard precedes ruler allowance. Created/dispersed events correlate Army object identity with campaign-instance diagnostic sequence, target, type, names, time and native reason. No scoring/disband/cooldown changes. Exact before/after influence correlation and real repeated-creation investigation remain. |
| F | Partial | Capture identity/steps/state signatures/native Army reference persistence; per-source recruitment outcomes/quota reasons/observed partial roster commits; ordinary invalid binding classification/filtering/deduplication; successful transfer wording. Real capture save roundtrip, callbacks and source conservation still require game evidence. |
| G | Partial | Added matching Chinese strings; placeholder checker passes. Full V4 financial-plan and execution logging depends on B/C and is absent. |

## Actual production changes

- `PartyManagement/Finance/Models`: `WageResultComposition`, `NewPartyWageModel`, `FiefWageForecastModel`, `AiRecruitmentFinancialModel`.
- `Recruitment/Models`: `DefaultAIRecruitmentModel`, `RecruitmentSimulationState`, `RecruitmentEvaluationResult`.
- `Recruitment/Patches/HeroSpawnSettlementPatch.cs`; `PartyManagement/Finance/Services/ClanFinancialEvaluationService.cs`; `PartyManagement/Services/PartyCreationCoordinator.cs`; creation diagnostics.
- `Army/Patches/MarshalArmyPatches.cs`; `Army/Behaviors/MarshalArmyAiBehavior.cs`.
- `Garrison/Behaviors/GarrisonCaptureSupplyBehavior.cs`; `ForceManagement/Missions/PartyVisitExecutionService.cs`.
- `Recruitment/Services`: garrison execution/result and prisoner source result; `Recruitment/Behaviors/GarrisonRecruitFromPrisonersBehavior.cs`.
- Binding behavior/diagnostics and the recovery coordinator's explicit reservation-clear boundary.
- Exchange reason mapping and localization resources.
- Added `tests/ModifiedArmy.WageTests` linking the production composition helper and inspecting the installed native DLL with the actual transpiler.

## Resource and persistence boundaries

Recruitment preconditions remain model approval, live quota/capacity and authoritative source approval. Source owner commits before destination/finance observations. The execution service records real roster additions after false/exception outcomes and retains them; no reverse compensation or domain freeze was introduced. Fief source ownership and existing save IDs/keys remain unchanged.

Capture state uses additive keys `modifiedarmy_capture_ids_v1`, `modifiedarmy_capture_steps_v1`, `modifiedarmy_capture_attempt_states_v1`, `modifiedarmy_capture_owner_ids_v1`, and per-settlement `modifiedarmy_capture_army_v1_<id>`. These retain the actual native Army reference without registering a new save type/container. This is compiled, **not save-roundtrip verified**. Legacy captures without proven original Army/owner identity are not authorized to contribute through a replacement Army.

Creation reservations release only tokens owned by this attempt. Converted party limits are counted from live owners before the next native loop iteration. Ordinary queries perform no allocation writes or optimization.

## Observed validation

| Check | Observed result |
|---|---|
| ModifiedArmy Release build | PASS, zero errors; existing obsolete API/environment warnings plus unavailable NuGet audit endpoint |
| ModifiedPolitics Release integration build | PASS, zero errors |
| Existing production behavior executable | PASS, 17 tests; these are unchanged V3 optimization tests |
| `Test-ClanMilitaryManagement.ps1` | PASS |
| Native wage composition executable | PASS: 960/400/480, castle/town/governor illustrative factors, explanation sum, zero/negative factors, truncation |
| Installed DLL transpiler inspection | PASS: one gate immediately before native commander argument load; CreateArmy/ArmyDispersed signatures checked |
| `Test-LocalizationPlaceholders.ps1` | PASS |
| `git diff --check` | PASS |
| `Test-ArchitectureReleaseGate.ps1 -ProtectionBase 4c155a37aa27ae1245a59f42ce33f9a42d36fdc4` | PASS; no protected-file changes in this task |
| Default `Invoke-ReleaseValidation.ps1 -RequireGo` | FAIL, exit 1: default protection baseline `72ef039` reports historical ARCHITECTURE.md changes already present before this task; script/protected files were not modified to hide this |
| `Test-RuntimeAcceptanceEvidence.ps1 -RequireGo` | BLOCKED/NO-GO; all T01–T24 lack game evidence; observed direct invocation exit 1 |

The wage examples exercise the real installed `ExplainedNumber` and production final-value helper, not actual live settlements/governors. No claim of actual Party wage equivalence, save compatibility acceptance, resource conservation acceptance or Army rebuild-loop resolution is made.

No deployment, commit or push was performed. Do not treat this checkpoint as a complete V4 release.

## Startup crash correction

The 22:33 crash exposed an insufficient original IL-shape test: the installed
`GetBestAvailableCommander` is an instance method. The original gate was inserted
after `ldarg.0`, leaving `this` on the stack when branching to `ret`.

The gate now precedes the complete receiver/argument load sequence and receives
the native loop back-edge labels. Signature/receiver/loop-label checks run before
any injection; unmatched bodies retain native IL and the existing entry gate.

`tools/Test-NativeSpawnPatch.ps1` compiles an isolated CLR 4 probe and asks the
actual installed Harmony to generate the production patch class without starting
a campaign or executing the spawn method. Observed controls:

- Old installed DLL: FAIL with the same Harmony/InvalidProgramException.
- Corrected Debug DLL: PASS on CLR `4.0.30319.42000` with the game's Workshop Harmony.

This supersedes the earlier IL-shape-only PASS as evidence of patch generation.
Game startup and campaign/save acceptance remain unverified. No deployment was
performed as part of this correction.
