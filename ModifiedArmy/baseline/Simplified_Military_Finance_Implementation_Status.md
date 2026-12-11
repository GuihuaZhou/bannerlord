# Simplified clan military finance — implementation and acceptance status

Date: 2026-12-11 (Asia/Shanghai). Branch: `main`.
Starting HEAD: `c4c45aab9d06f89fc490959056b915ca8d077404`.
Observed final HEAD: `e989586e8ac4c30666bf9de36e8f80412ae01d7d`.

**CODE IMPLEMENTED / RUNTIME ACCEPTANCE PENDING (NO-GO).**
This task did not commit, push or deploy. During implementation, independent commits
`66babe3` (ModifiedPolitics) and `e989586` (ModifiedTroops) advanced HEAD. Neither
changed ModifiedArmy. Their earlier working-tree changes were not overwritten.
The implementation follows the Simplified plan, replacing the unimplemented V4
B/C design while retaining existing A/D/E/F work. The V4 status document and
historical ARCHITECTURE.md were not rewritten.

## Implementation phases and active ownership

| Phase | Code status | Actual implementation |
|---|---|---|
| I | Implemented; campaign/save verification pending | 6000/3000 hard caps; fixed 3000 creation reservation/conversion; 500 normal growth; strict garrison/leader/other priority; proportional repairs and growth; 110% idle retention and demand-driven reclamation; global/local hysteresis; persistent native-day authorization; intraday refresh without daily redistribution |
| II | Implemented; real transaction acceptance pending | Daily clan coordinator, exact single-party/two-party roster previews, explicit current/day-seven exemptions, ordinary cuts preserving 75 non-Hero regulars, existing fief-return/garrison-transfer tasks, bounded cut/disband comparison and native-only disband lifecycle |
| III | Implemented; runtime regression pending | Removed old search solver, deficit apportionment and per-party dismissal entry; preserved legacy task/save identities, ordinary recruitment/peace behavior and existing disband hooks; added localized daily outcome/native-start/error diagnostics and updated production policy tests |

The sole new daily authorization is `ClanFinancialEvaluationPatch.Prefix` on
native `MakeClanFinancialEvaluation`. `DailyTickClan` still performs its original
gold calculation and settlement afterwards. The existing force-planning daily
event handles ordinary AI task planning; it no longer initiates fiscal dismissal.
A `Daily` reason passed to another service API does not authorize optimization.

`ClanMilitaryManagementBehavior` owns the three additive primitive save keys:

- `modifiedarmy_military_last_optimization_day_v1`
- `modifiedarmy_military_global_pressure_v1`
- `modifiedarmy_military_local_pressure_v1`

Existing schema/growth/EMA keys, SaveableTypeDefiner IDs, enum values and 9/12/13
field task formats are unchanged. Local keys include clan ownership and a
`field:`/`garrison:` identity; garrisons use settlement identity. Load initialization
establishes the campaign facade before attaching these dictionaries, so a lazy
facade reset cannot disconnect persisted day/pressure state. Stale primitive
entries are pruned against live owners. No optimization runs from load callbacks.

MilitaryWageAllocationService remains the only field/garrison wage-limit writer.
Ordinary roster removals are owned by FinancialOptimizationExecutionService;
serving identities remain owned by FiefPartyManager. Existing PartyExchangeService,
PartyForceTaskCoordinator and operation journal own transfers, task versions and
observed transaction progress. No parallel roster, money, manpower, route or
mission ledger was added. ClanFiscalModel and FiscalSmoothingModel formulas are
unchanged. A daily run freezes B; committed changes only recapture military wages.

## Preconditions, mutation order and failure boundaries

1. Daily work requires a managed clan, valid fiscal snapshot and recovery Ready.
   The day marker is written before the first daily allocation/task/roster change.
   A separate active-daily-run flag prevents an intraday refresh from inheriting
   authorization merely because today's marker already exists.
2. Allocation reads current limits, native wages, explicit W7, capacity and pending
   creation reservations. It plans without writes, then the existing writer
   rechecks current ownership. Initialized legal limits survive load; existing
   over-cap garrisons are clamped to 3000 rather than reinitialized to 110%.
3. Ordinary cuts require current ownership, military safety, real serving counts,
   exact wage equivalence and the 75 regular floor. A detached roster supplies
   the selected troop/count; the live roster is revalidated before a single write.
   Source count, W0 and W7 are observed afterwards. Exceptions do not reverse a
   completed removal or retry it. No-progress execution stops that candidate.
4. Fief return previews name a real batch and troop. Execution passes the existing
   precise `requestedTroops` argument to the authoritative return owner rather
   than allowing count-only reselection. Ordinary transfers approve one specific
   troop type, bypass purchase/soft recruitment selection only for fiscal purpose,
   enforce existing destination slots and real L/3000, and recheck two-party net
   W0/W7. A matching task already at its destination uses the same arrival executor.
5. Arrival refreshes current pressure, remaining RequestedCount minus Progress,
   source ownership/binding/batch, protection, 75 and actual destination capacity.
   Recovered pressure/no useful saving cancels remaining work. Old records without
   a reliable positive remaining request cannot replay historical progress.
6. Fiscal transfer exceptions observe both roster deltas. The existing
   RecoveryRequired result/task status and journal retain observed progress;
   no compensation or domain freeze is introduced. This is not proof that a
   source-only write has been repaired: such a mismatch remains an explicit
   recovery condition requiring real-game evidence.
7. Formal disband requires actual clan W0>B, daily authorization, positive current
   cost, safe native lord party and no active fiscal disband. Existing marker is
   set before StartDisband callbacks. Native waiting-to-disband **and** IsDisbanding
   count as active. A refused/unstarted marker is removed; started native work is
   retained. No destination/movement override, roster clear, advance wage credit
   or L=0 write is performed. One selected start ends daily global escalation,
   even if native completion is synchronous. Existing finalization/resource hooks
   remain intact.

## Conservative defaults and limitations

- No all-save reset of legal initialized wage limits or EMA.
- Initialization gives exactly ceil(1.1*W0), capped by hard limit; it does not also
  grant development growth in that initialization pass. Legal empty startup can
  subsequently receive up to 500 through a daily allocation.
- Ordinary cuts conservatively use healthy ordinary availability beyond all
  serving identities. Fief previews skip mixed wounded rows when batch identity
  cannot prove the wounded provenance. Wounded regulars still count toward 75.
- Global garrison cuts require that live managed field parties no longer exist.
  Protected, waiting-disband and zero-benefit fields do not unlock that tier.
  Independent local garrison pressure remains eligible under its own L target.
- Only actual W0>B allows a new fiscal disband, even when forecast/local/hysteresis
  pressure remains active. The last effective field force is preferred for
  retention; this is not an absolute leader-party exemption.
- Cut/disband comparison uses one live ordinary batch per candidate party, never
  a global virtual roster search. Current same-faction fortification owned by a
  different clan can provide a known source-clan estimate using native current
  target retention. Same-clan acceptance or unknown future destinations remain
  `DisbandSavingEstimateUnknown`: no pure authoritative recruitment/service
  settlement preview exists, so verified cuts take precedence and an unknown
  disband is a final fallback. Estimates never release current wages/limits.
- A route in transit is not counted as completed saving. It protects its own
  source from duplicate fiscal consumption and does not block other safe parties.
- Existing native/Mod disband settlement internals were retained, including their
  established failure handling; no new rollback/compensation algorithm was added.
- No changes to doctrine, production, culture, equipment, army scoring, normal
  recruitment/peace demobilization, player behavior or cross-module declarations.
- Actual game/save/resource conservation acceptance remains unproven. Scalar
  policy tests are not presented as MobileParty/Perk/callback execution tests.

## Observed commands and evidence

Evidence files are in `baseline/SimplifiedValidation/` relative to ModifiedArmy.

| Command/check | Observed result | Evidence |
|---|---|---|
| `dotnet build ModifiedArmy/ModifiedArmy/ModifiedArmy.csproj -c Debug --no-restore` | PASS, exit 0 | DebugBuild.txt |
| `dotnet run --project ModifiedArmy/tests/ModifiedArmy.BehaviorTests/ModifiedArmy.BehaviorTests.csproj -c Debug --no-restore` | PASS, exit 0; 54 assertions against linked production policies/contracts | Behavior.txt |
| `dotnet run --project ModifiedArmy/tests/ModifiedArmy.WageTests/ModifiedArmy.WageTests.csproj -c Release --no-restore` | PASS, exit 0; Release production project built as dependency | Wages.txt |
| Same WageTests with `--no-build ... -- --contracts` | PASS, exit 0; actual installed native IL/contracts | NativeContracts.txt |
| `Test-NativeSpawnPatch.ps1` | PASS, exit 0; actual Workshop Harmony patch generation on CLR 4 | NativeHarmony.txt |
| `Test-ClanMilitaryManagement.ps1` | PASS, exit 0; unique wage writer, upgrade gate, configuration, diagnostics, executable policies | Management.txt |
| `Test-LocalizationPlaceholders.ps1` | PASS, exit 0 | Localization.txt |
| `Test-ArchitectureReleaseGate.ps1 -ProtectionBase c4c45aab9d06f89fc490959056b915ca8d077404` | PASS, exit 0; Army and Politics Release integration builds and dependency/save protections | ArchitectureGate.txt |
| Default `Invoke-ReleaseValidation.ps1 -RequireGo` | FAIL; historical default ProtectionBase 72ef039 detects existing ARCHITECTURE.md changes; not concealed by changing the script/protected file | DefaultReleaseGate.txt |
| `Test-RuntimeAcceptanceEvidence.ps1 -RequireGo` | BLOCKED / NO-GO, exit 2; all T01–T24 lack actual evidence | RuntimeGate.txt |
| `git diff --check` | PASS after whitespace cleanup | Final review |

Build warnings include unset Bannerlord environment variables, existing obsolete
APIs, MSIL/AMD64 reference architecture warnings and unavailable NuGet audit data.
They were not suppressed by changing project settings.

The installed StartDisband IL checks IsDisbanding and the native waiting queue,
then dispatches OnPartyDisbandStarted; zero-member parties can be destroyed
synchronously. TotalWage returns int by converting the wage model ResultNumber
with `conv.i4`. These contracts are observed in NativeContracts.txt. This does not
execute native disband or validate a running campaign.

## S01–S35 acceptance inventory

PASS below is limited to the stated executable policy/harness evidence. BLOCKED
means the complete requested scenario needs a running campaign/save or real
transaction fixture. It does not mean that code was omitted.

| ID | Result | Scope and missing evidence |
|---|---|---|
| S01 | PASS | Production initialization 4950/2750 and zero initial wage policy |
| S02 | BLOCKED | Legal 2500 retention and 4000-to-3000 cap pass policy; schema2 actual save/EMA/same-day reload not run |
| S03 | BLOCKED | Existing fixed-token conversion retained; real 3000 ownership transfer/idempotent failure not executed |
| S04 | PASS | 801/800 threshold, 500 growth and grown-ledger suppression policy; game scheduling separate |
| S05 | PASS | Equal garrison 250/250 allocation ahead of leader/other field policy |
| S06 | PASS | 800 repair not capped by normal 500 development policy |
| S07 | PASS | 110% of max(W0,W7), only required idle reclamation policy |
| S08 | PASS | Allocation-only overcommit does not create actual global pressure |
| S09 | PASS | 100% entry and dual 90% exit/hysteresis boundary sequence |
| S10 | BLOCKED | Valid zero/invalid no-allocation policies pass; live invalid fiscal preservation/execution not run |
| S11 | BLOCKED | Strict paid 80% and pressure thresholds pass policy; real exemption/upgrade/recruitment integration not run |
| S12 | BLOCKED | Persisted-day decision policy passes; callback/reload/one-run scheduling requires real save |
| S13 | BLOCKED | Ready gates and restoration order inspected; real recovery timing not executed |
| S14 | BLOCKED | Actual CLR4 spawn Harmony generation PASS; live sequential 7500-to-4500-to-1500 token case not executed |
| S15 | BLOCKED | 75 ordinary/wounded/feudal identity integration requires actual native roster/ledger fixture |
| S16 | PASS | Production removable count caps an 80-regular field party at five removals |
| S17 | BLOCKED | Explicit day7 exemptions and same-base-wage ordinary preference implemented; real mixed batches not run |
| S18 | BLOCKED | Scalar 960/480 selects 50 and 2880/480 selects17; real settlement/governor/Perk rounding equivalence not run |
| S19 | BLOCKED | Live post-commit recapture/no-progress stop implemented; callback scenario not executed |
| S20 | BLOCKED | Production loss/benefit comparison favors25 vs75 in scalar example; full coordinator/live party execution not run |
| S21 | PASS | Production disband gate rejects W0=B and W0<B even if pressure remains active; actual native execution separate |
| S22 | BLOCKED | Installed StartDisband and waiting queue contract observed; native asynchronous/synchronous gameplay not run |
| S23 | BLOCKED | Unknown-net fallback/known different-clan estimate implemented; actual recipient/net wage change not run |
| S24 | BLOCKED | Last-force preference/native fallback implemented; last party's real resource settlement not run |
| S25 | BLOCKED | No-field global garrison tier and ordering implemented; named campaign case not run |
| S26 | BLOCKED | Remaining live protected/zero-benefit fields keep global garrison tier closed; actual campaign scenario not run |
| S27 | BLOCKED | 3000 local cap/2700 target implemented; live garrison cut execution not run |
| S28 | BLOCKED | Ordinary identity/count/75/destination caps implemented; original14/26 and58/190 live cases not run |
| S29 | BLOCKED | Two-party net W0/W7 and L/3000 bound implemented; real peacetime castle transfer not run |
| S30 | BLOCKED | Arrival recovery/ownership/capacity/pressure revalidation implemented; real route invalidation not run |
| S31 | BLOCKED | 9/12/13 formats unchanged, RequestedCount assigned and Progress bounded; actual save roundtrip/journal replay not run |
| S32 | BLOCKED | Partial roster callback observations/native waiting marker handling implemented; actual injected callback failures not run |
| S33 | BLOCKED | Scope/native adapters inspected; player/unmanaged clan gameplay regression not run |
| S34 | BLOCKED | Existing recruitment/capture/army/binding code retained; full V4 regression game evidence absent |
| S35 | BLOCKED | Placeholder/static log checks pass; long-run in-kingdom daily log/noise evidence absent |

Official T01–T24 result matrix remains unchanged and BLOCKED. No release GO is
claimed. The user's explicit plan authorization allowed code construction to
continue despite missing game/long-run/save evidence; it did not waive actual
resource safety or convert these scenarios into PASS.

## Primary changed paths

All paths below are relative to `ModifiedArmy/ModifiedArmy/` unless noted.

| Area | Paths |
|---|---|
| Daily authorization, fiscal snapshots and live gates | `PartyManagement/Finance/Services/ClanFinancialEvaluationService.cs`, `PartyManagement/Finance/Patches/ClanFinancialEvaluationPatch.cs` |
| Limit policy and persistence | `PartyManagement/Finance/Models/ClanMilitaryManagementModel.cs`, `PartyManagement/Finance/Behaviors/ClanMilitaryManagementBehavior.cs`, `PartyManagement/Finance/Contracts/ClanMilitaryManagementContracts.cs`, `PartyManagement/Finance/Services/MilitaryWageAllocationService.cs` |
| Bounded selection and exact previews | `ForceManagement/Services/ClanFinancialOptimizationCoordinator.cs`, `ForceManagement/Services/FiscalRosterPreview.cs`, `ForceManagement/Models/FinancialPersonnelPolicy.cs` |
| Immediate execution and disband lifecycle | `ForceManagement/Services/FinancialOptimizationExecutionService.cs`, `ForceManagement/Behaviors/FinancialDisbandBehavior.cs` |
| Existing task/arrival integration | `ForceManagement/Missions/PartyForceTaskCoordinator.cs`, `ForceManagement/Missions/PartyVisitExecutionService.cs`, `ForceManagement/Behaviors/AiForcePlanningBehavior.cs`, `ForceManagement/Models/AiForcePlanningModel.cs` |
| Fiscal routing and exchanges | `ForceManagement/Models/WarRestPolicyModel.cs`, `ForceManagement/Services/WarRestPlanningService.cs`, `ForceManagement/Services/PartyForceCandidateService.cs`, `ForceManagement/Services/FiscalExchangeApproval.cs`, `ForceManagement/Models/PartyExchangeModel.cs`, `ForceManagement/Services/PartyExchangeService.cs` |
| Diagnostics/resources/native spawn gate | `PartyManagement/Finance/Diagnostics/ClanMilitaryFinanceDiagnostics.cs`, `ModuleData/submodule_strings.xml`, `ModuleData/Languages/CNs/modifiedarmy-zho-CN.xml`, `Recruitment/Patches/HeroSpawnSettlementPatch.cs` |
| Removed obsolete implementation | `ForceManagement/Models/MilitaryPersonnelOptimizationModel.cs` |
| Tests (relative to ModifiedArmy) | `tests/ModifiedArmy.BehaviorTests/Program.cs`, its project file, `tests/ModifiedArmy.WageTests/NativeContractTests.cs` |

Final source review found no production/test references to the removed solver,
`AllocateClanDeficit`, `TryDismissOrdinary`, `ApproximateWage`, or
`CanSettleWithoutLoss`. No new module dependencies or save type registrations were
introduced. Final HEAD remains the independently advanced `e989586e8ac4c30666bf9de36e8f80412ae01d7d`;
this task's implementation remains uncommitted.
