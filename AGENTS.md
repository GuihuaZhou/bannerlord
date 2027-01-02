# Bannerlord repository — Codex permanent instructions

> Scope: the entire `bannerlord` repository. Codex should load this file when a session starts with this repository as the working project. Keep it short: detailed module rules live in module-specific files.

## 1. Repository and authority

- Repository: `GuihuaZhou/bannerlord`. Main modules: `ModifiedArmy`, `ModifiedPolitics`, `ModifiedDiplomacy`, `ModifiedFamily`, `ModifiedTroops`.
- **Current source code, current Git state, and explicit user requirements are the implementation authority.** Old design documents and previous reports are reference material, not proof of what is currently implemented. Never infer completion from a commit title or a Worker report alone.
- Read the `AGENTS.md` applicable to a target directory before changing its code. For `ModifiedArmy`, also read `ModifiedArmy/CODE_ORGANIZATION_RULES.md` before planning or editing any runtime code.
- Never assume another module's requirements from `ModifiedArmy` conventions. Trace any cross-module call and inspect both modules' actual dependency declarations.

## 2. Mandatory session preflight

Before any repository edit or code audit:

1. Identify repository root, current branch and HEAD SHA, and check `git status --short`. Do not overwrite unrelated or uncommitted changes.
2. Identify the requested module and relevant directories; read applicable `AGENTS.md` files and the detailed module rules they reference.
3. Inspect the actual call chain, original/native game API behavior, resource-write sites, persistence, Harmony entry points and relevant tests **for the affected feature**. Do not read every source file indiscriminately.
4. Summarize the scope, untouched boundaries, risks and verification plan. For small safe edits, keep this concise; for large changes, work in independently verifiable phases.
5. If the user requests analysis only, do not modify source or push commits.

## 3. Non-negotiable code organization

- Organize by **business domain first**, then by responsibility (`Models`, `Behaviors`, `Services`, `Patches`, `Contracts`, `Presentation`, etc.). Follow actual existing directories; do not move code purely for naming aesthetics.
- `Model`/policy computes decisions, preferably without game-state writes. `Behavior` owns Campaign events and established save entry points. `Service` performs business execution or mutations. `Coordinator` orchestrates a workflow. `Harmony Patch` is a minimal adapter. `Presentation` is read-only unless explicitly a user action.
- **One authoritative source of truth per state/resource.** Do not create duplicate troop, fief, manpower, gold, food, or mission ledgers when extracting a service.
- Do not claim architecture separation merely because code was split into `partial` files or a forwarding Service was added. Trace active methods and actual write ownership.
- Do not add process-global mutable Campaign/Party/Clan/Settlement references. Runtime caches must be Campaign-scoped, reset at a proven lifecycle boundary, and restored in a defined order where needed.
- Preserve original game AI ownership; do not continuously overwrite native movement/avoidance/army decisions with custom route commands unless explicitly required and verified.
- Avoid circular dependencies between modules in both `SubModule.xml` and compile-time DLL references. Verify dependency direction across *all* affected modules before changing a declaration.

## 4. Safety and compatibility invariants

- Preserve existing `SaveableTypeDefiner` IDs, registered class IDs, field/property IDs, `SyncData` keys, record formats and serialized type identities unless an explicit, tested migration is approved.
- Preserve troop counts (including wounded), source ownership, fief service batches, Hearth, goods, money, recruitment budgets and cooldowns across operations, failures and reloads. No silent duplication/loss.
- Do not introduce rollback, compensation, or domain-freeze behavior by default. If a concrete failure scenario appears to require any of them, explain the trigger, affected state, data-loss risk, and alternatives to the user, then proceed only after the user confirms the intended handling.
- Harmony target, Prefix/Postfix return semantics and subscription uniqueness are compatibility contracts. Verify native execution is neither accidentally skipped nor doubled.
- Do not silently change military doctrine, AI planning scores, recruitment odds, economic formulae, XML data, localization keys, logging levels or user-facing gameplay during an architecture-only change.
- Never casually change `Main.cs` startup/new-game rewards, historical SaveId 8/9 compatibility or retired reinforcement loading behavior. Inspect these boundaries before touching them.

## 5. Implementation and verification contract

- Use narrow changes. For architecture work, separate mechanical extraction from behavior/rule changes; fix unrelated defects in a separately described task.
- Before editing a resource-mutating path, record its preconditions, authoritative owner, mutation sequence and downstream events. Treat callbacks/events as potentially throwing.
- After editing, inspect `git diff`, run applicable builds/static checks and report **observed** results: `PASS`, `FAIL`, or `BLOCKED` (with reason). A compile pass is not a runtime or save-compatibility pass.
- For ModifiedArmy, prefer existing `ModifiedArmy/tools/Invoke-ReleaseValidation.ps1`, `Test-ArchitectureReleaseGate.ps1`, and `Test-RuntimeAcceptanceEvidence.ps1` when available and applicable. Inspect script parameters before running; the full T01–T24 runtime matrix still requires game/save evidence.
- Record relevant file paths, tests, risks, any unverified constraints, and the final HEAD SHA in the handoff. Do not announce complete acceptance if required critical tests remain `BLOCKED`.
- A blocked mandatory gate prevents advancing to a dependent phase unless the user explicitly accepts the *identified* risk. Do not demand repeated approval for routine edits inside an already authorized phase.
- Do not commit, push, open PRs, or destructively rewrite history without an explicit user request. Never use `git reset --hard` to clean unrelated working-tree changes.
- When a commit is explicitly requested, write the commit message in English and follow the repository's historical convention: `type(Module): imperative description` (for example, `fix(ModifiedArmy): rebalance capture garrison contributions`). Keep the type and module name consistent with the change; use `fix` for bug fixes, `feat` for new behavior, and concise imperative wording.

## 6. For ModifiedArmy work

Read `ModifiedArmy/AGENTS.md` and `ModifiedArmy/CODE_ORGANIZATION_RULES.md` before implementing or reviewing its architecture. The existing `ModifiedArmy/ARCHITECTURE.md` is historical documentation (last updated 2026-08-29); verify claims against current code, and do not silently rewrite it.

## 7. Diagnostic logging and localization

- Diagnostic completeness comes first: logs must reconstruct decisions and support debugging and parameter tuning. Debug traces must retain the actual inputs, each factor's contribution, alternative scores, thresholds, constraints, selected result and specific rejection reason. Optimize formatting, input reuse and batched writes before reducing detail; deduplication or aggregation must not discard distinct evaluations or unique factors within the enabled scope.
- Choose severity deliberately: `Debug` is for fault localization and parameter tuning, including detailed scoring, expected gameplay refusals and performance breakdowns; `Info` is for routine lifecycle transitions and concise explicit player-command results; `Notice` is for important player-relevant outcomes; `Warn` is for implementation anomalies, unexpected conflicts and recoverable degradation; `Error` is for exceptions or states requiring intervention. A normal refused quote or an honored commitment is not a warning. Never promote calculation detail to Info merely to make it visible.
- Carry one correlation identity from command/AI offer through per-fief calculations, acceptance/refusal and agreement reference. Detailed AI and player scoring use the same Debug sink and scope. Reuse existing MCM severity, detail and kingdom-coverage controls; do not add settings without an explicit request.
- Consolidate repeated negotiation calculation context into one completed Debug record. Merge only identical samples within the same evaluation, retaining all roles and every distinct candidate, fief, amount, threshold and reason; prefer full factor detail over its duplicate summary. Keep protocol state transitions, payments and independent performance records separate.
- Performance evidence must cover the actual interaction: total action time and named preparation, quote calculation, combination search, diagnostic formatting/writes and UI refresh stages. Report nested timings as nested, distinguish kernel benchmarks from game interaction time, and never infer a bottleneck from an isolated kernel alone. Logging must not reread or recompute business inputs just to explain them.
- Prevent log flooding. High-frequency or per-party diagnostics should normally be restricted to the player's current kingdom by the module's shared log filter. Global summaries are acceptable when emitted once per lifecycle boundary and when they do not enumerate the whole map.
- Author base log text and technical reason codes in English. Every player-visible or screen-eligible message must use the localization system and provide the required Chinese translation; do not hardcode Chinese in C# or concatenate unlocalizable player-facing sentences.
- Human-readable world context is mandatory. Never use raw internal IDs such as `lord_1_51_party_1`, `castle_village_N2_2`, or similar party, hero, clan, settlement, village, town, or castle identifiers as the primary identity in a log or player-visible message. Lead with the localized display name and enough context to identify the object unambiguously (for example settlement type and owner clan, or party leader and clan); include the internal ID only as a secondary structured diagnostic field when it is genuinely useful.
- Repeated diagnostics must be actionable and bounded: state which named object was evaluated, the decision/result and reason, while applying deduplication, throttling, state-change-only emission, or lifecycle aggregation as appropriate. Do not emit the same unidentified warning every tick or render high-frequency technical mismatch probes on the player screen.
- Keep log construction in the owning domain's diagnostics helper where practical, use stable structured fields, and preserve placeholder parity between base and translated text. File-only debug traces still follow the same language and privacy/noise rules.
- Keep text inside a log's square-bracket category label to five Chinese characters or fewer where possible. Write distinct, actionable templates for success, incomplete work, and errors instead of forcing every outcome into one generic field dump.
- For AI fief and other repeated per-entity diagnostics, emit logs only for the player's current kingdom through the shared kingdom filter; suppress them when the player has no kingdom. This applies to file-only warnings and exceptions as well as routine summaries. Keep failures of global configuration loading visible as system diagnostics.

## 8. Code comments and documentation

- New or materially refactored runtime files must start with a concise file-level comment describing the business domain, authoritative state owner, and important integration or compatibility boundaries.
- Add function-level XML documentation to public/internal business APIs and to private methods whose transaction, persistence, AI, or Harmony semantics are not obvious from the signature.
- Comments must explain intent, invariants, mutation order, failure behavior, dynamic game-model assumptions, and save compatibility where relevant. Do not merely restate the code or add noisy comments to trivial accessors.
- When changing an existing complex workflow, update nearby comments so they describe the active implementation rather than historical behavior.

## 9. Local build and deployment script

- Use the repository-level `tools/Deploy-Mods.ps1` for local Bannerlord deployment. Run it from the repository root; it targets `D:\Steam\steamapps\common\Mount & Blade II Bannerlord` by default and never deletes extra files from installed modules.
- `tools\Deploy-Mods.ps1` deploys existing Debug outputs for all modules without compiling. Add `-Build` to run `dotnet build --no-restore` before deployment; add `-Configuration Release` for Release outputs.
- Limit work with `-Modules`, for example `tools\Deploy-Mods.ps1 -Build -Modules ModifiedArmy` or `tools\Deploy-Mods.ps1 -Build -Modules ModifiedArmy,ModifiedPolitics`.
- Compiled modules deploy their own DLL/PDB/deps plus generated resource directories from `bin\<Configuration>\netstandard2.0`; CopyLocal TaleWorlds/framework DLLs are deliberately excluded. Each `SubModule.xml` is copied separately from source.
- `ModifiedTroops` is XML-only: the script skips compilation and deploys its source `SubModule.xml` and `ModuleData` directly to the runtime module ID `ModifiedTroop`.
- The script verifies every copied file with SHA-256 and stops on build, module-ID, path, or hash failures. Use `-WhatIf` to inspect destinations without copying; note that `-Build -WhatIf` still performs the requested build because `-WhatIf` only suppresses deployment writes.
- Compiling or checking source does not by itself authorize deployment. Run the deployment script only when the user explicitly requests copying/installing runtime artifacts or when deployment is an explicit step of the requested workflow.
