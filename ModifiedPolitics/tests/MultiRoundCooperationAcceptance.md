# Multi-round fief cooperation implementation evidence

Date: 2026-12-12. Branch: `main`.
Starting and final HEAD: `519afb8825dc94c5bb9e0321b8879cbb8674ae8b`.
Implementation is uncommitted. The initial working tree contained only untracked plan documents, which were preserved.

## Active implementation

- `SettlementAllocationModel` freezes applications, all ordinary AI participants, and fixed ruler/player intents at the existing formal preparation entry. AI claimants may change their final political position without losing candidate eligibility.
- `SettlementCooperationVoteModel` owns only calculation-local intentions. It caches native quotes/threats once per voter, excludes the incumbent ballot when comparing competition, immediately replaces each chosen ballot, shuffles ordinary AI once per round, and stops on no changes, a repeated individual-ballot state, or three rounds. Initial self-vote budgets remain authoritative. Self benefit is 0.5 times ClanValue; cooperation has the benefit-30 minimum nominal budget and utility-switch threshold 1.
- `SettlementElectionPreparationModel` uses the coordinator's existing cache. Claim-stage operations have no preparation entry; UI acceptance and an unattended formal deadline are the two admitted paths. Failed-attempt/reentrancy protections remain in the coordinator. UI redraw/selection/confirmation does not invoke the solver.
- `SettlementElectionResult` holds a pending applicant-player seed separately. Its display tally includes that seed once; explicit ordinary confirmation merges one ballot and rejects a changed fixed intent. Interactive player rulers include their ordinary seed in the frozen ballots but still require an explicit ruling. Unattended players receive no automatic paid vote.
- `SettlementRelationModel` computes ordinary relationships from unordered pairs of final positive voters, using the sum of both nominal tier bases. Royal and grant rules remain separate and are accumulated before the existing per-decision/native bounds.
- `SettlementRulerRelationCostModel` compares all legal recipients against the existing council representative. It shares ordinary/royal/grant rules with the actual relation plan and reads each relevant actual hero relationship once through `SettlementRelationshipReader`. Conversion is 5; frozen strength weights are clamped to 0.5–2. Signed opportunity cost affects only political Net.
- `SettlementResolutionService` retains the execution order and sole influence/relation write ownership. Its original leader/effective-pair/bounds checks were extracted into the shared read-only helper. Execution still rereads live relations and applies the frozen delta; no compensation or replay was added.
- New round and relation-cost entity diagnostics are player-kingdom-only and emitted only at preparation/planning boundaries. Existing file-log scope is retained. Chinese resources and placeholder parity were checked.

## Observed checks

| Check | Result |
| --- | --- |
| Debug build, `--no-restore` | PASS: zero errors; 15 existing architecture/environment/obsolete API warnings |
| `Test-SettlementClaimApplication.ps1` | PASS: original thresholds, four-tier affordability and historical application fixtures |
| `Test-SettlementCooperation.ps1` | PASS: power and old royal relation factor, new cooperation relation factor, budgets/quotes, pure production multi-round execution, fixed ballots, candidate switching, withdrawal, identity-state signature, cache-read counts, and actual-turn 0.999/1 switching boundary |
| `Test-SettlementRelations.ps1` | PASS: final-camp ordinary pairs, original royal/grant rules, aggregation, bounds and historical ballot order independence |
| `Test-SettlementRuling.ps1` | PASS: unchanged resistance/pricing/permissions/payment boundaries and quote comparisons |
| `Test-SettlementVoteTiers.ps1` | PASS: fixed player actual-price intent, one-time merge, production preparation gate counters, native adapter, payment ledger, bindings and full domain localization parity |
| `Test-KingdomDecisionPrefabBindings.ps1` | PASS for production composition helpers against repository and installed native prefabs; native subtree and four-button bindings preserved |
| `Test-SettlementRulerRelations.ps1` | PASS: ruler forecast/full-plan parity across town/castle and ±100 bounds; signed costs and unchanged payment quotes |
| `git diff --check` | PASS |

The preparation-gate counter fixture observes zero early/claim/forced-ruler/failed calls, one accepted UI calculation, cached reopen without another calculation, and one unattended deadline after explicit invalidation. This is an injected production seam, not live Campaign/UI event evidence.

The synthetic 13-clan fixture produces relationship opportunity cost **148.4505** and royal Net **-22.3796659**. These are computed test values, not observed game logs or a claim about a specific game's eventual recipient.

A larger production-solver fixture with 130 clans and 10 candidates passes: 128 adjustable AI inputs, 512 cached tier quotes and 1280 cached threats, independent of subsequent rounds; one final ballot per voter and the three-round cap are preserved.

## Preserved boundaries and remaining evidence

No source changes to other modules, `RulerPoliticalInterestModel`, `SettlementOverrideCostModel`, save fields/type IDs, module dependencies, startup rewards, or Harmony entry points. Actual influence payments retain IndependentSmoothStepV1, skill/policy discounts, 1200/25% limits, ordinary winner/loser rules, existing low-stock relief, and the sole combined Costs plan. The two-by-two button XML is unchanged.

**BLOCKED:** initialized Gauntlet input and full LoadFragment fallback integration; live early-entry/notification/cancellation sequences; native campaign callback failures; save/load round trips and long-running campaign balance. No initialized game/test save was used. Automated fixtures are not full runtime or save-compatibility acceptance. Cycle-signature identity is covered; an end-to-end repeated-cycle campaign fixture and large-map performance benchmark remain unmeasured.

Balance choices requiring play observation: 0.5 self-benefit, minimum cooperation budget at benefit 30, competition-based convergence, additive final-camp relationships, and signed relation opportunity cost (5, weights 0.5–2). No extra marginal expansion penalty or actual influence fee multiplier was introduced.

No deployment, commit, push or PR was performed.

## Voting UI crash correction (2026-12-12)

Observed crash dump: `C:\ProgramData\Mount and Blade II Bannerlord\crashes\2026-12-12_05.49.57\dump.dmp`.
CLR 4.8.9363 thread `0x3390` throws `System.ArgumentException`: an Int32 cannot be converted to String.
The stack is `WidgetExtensions.SetWidgetAttribute` -> `GauntletView.RefreshBinding` -> supporter-list population -> `SettlementElectionVM.Bind/Open`.
Dump stack roots identify TextWidget `0x1C7F3BA3310`, GauntletView `0x1C7F3BA3E00`, its `SettlementElectionSupporterVM`, and binding dictionary key `VoteWeight`; the numeric value is 1.

The numeric `VoteWeight` remains the ballot/tooltip value. A separate invariant string `VoteWeightText` now supplies TextWidget.Text. Prefab preflight checks the binding's existence and string type. Regression coverage rejects the old integer binding and checks all 0–4 display values against the installed native TextWidget.Text property type.

Earlier XML/key-presence checks did not validate this type contract and were insufficient to establish UI runtime safety. This correction changes no cooperation, pricing, relationship, save or write logic. Actual reopening in the game still requires runtime confirmation; no deployment is implied.
Observed after correction: Debug build PASS (0 errors, 15 existing warnings); Test-KingdomDecisionPrefabBindings.ps1 PASS including the new crash regression; Test-SettlementVoteTiers.ps1 PASS; git diff --check PASS. Installed DLL hash remains different from the corrected build: the fix has not been deployed.
