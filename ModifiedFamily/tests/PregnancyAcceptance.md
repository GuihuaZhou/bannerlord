# Fertility ownership split

Implemented 2026-12-13 on main, HEAD c623680c32abc97db41aed2a72366850fc3a38e9.
Root AGENTS.md applies; neither affected module has additional AGENTS files.
The working tree also contains a separate siege-aftermath task; its source/XML/test changes were preserved.

## Ownership

ModifiedFamily/Pregnancy now owns:

- Models/AiPregnancyChanceModel.cs: migrated unchanged formula, age/child/perk numeric guards.
- Domain/PregnancyRules.cs: coefficient 0.12, child exponent 2.5.
- Models/PregnancyEligibilityModel.cs: migrated AI-noble scope, no political module calls.
- Patches/NativePregnancyChancePatch.cs: the sole attributed Prefix, registered by existing ModifiedFamily PatchAll owner com.mod.ModifiedFamily. No explicit installer.
- Behaviors/PregnancyDiagnosticsBehavior.cs: nonpersistent lifecycle checks and diagnostic deduplication; no daily pregnancy scheduler.
- Diagnostics/PregnancyDiagnostics.cs: family-owned English TextObject templates and Chinese translations, player-kingdom filtering and file-only warnings.

The old pregnancy model/patch files and compatibility call were removed from ModifiedPolitics. Population snapshots, weekly split tendency, lineage queries and all three v1 save keys remain there. Their rules and save identities are unchanged. Fertility has no saved state to migrate and no added SaveDefiner or SyncData key. Neither module references the other.

ModifiedFamily Main adds only the diagnostic Behavior registration. Existing marriage/adoption AI, models, callbacks and persistence remain unchanged. Its logger adds a file-only Warn entry using the existing threshold/writer; it creates no new log file or campaign-feed message. Pregnancy input diagnostics retain named kingdom/clan/hero context and bounded emission.

Native behavior still owns contact checks/randomness, existing pregnancy records, delivery, child relationships/clan assignment and all birth outcomes. Supported-model and conflicting-patch checks and valid player-clan protection are preserved. Invalid supported-model input returns zero before unsafe native reads.

## Validation

| Check | Observed result |
|---|---|
| ModifiedFamily Debug build, --no-restore | PASS: 0 errors, 7 existing environment/architecture/obsolete warnings |
| ModifiedPolitics Debug build, --no-restore | PASS: 0 errors, 17 warnings in current combined working tree |
| Test-Pregnancy.ps1 P01-P06 | PASS: migrated production model fixtures, boundaries, Virile, monotonicity and extremes |
| Compiled ownership/registration boundary | PASS: old political pregnancy types absent; one exact attributed Family target and Prefix signature; TryInstall absent; no cross-module assembly references |
| Pregnancy localization | PASS: exactly one Chinese entry per new ID; placeholder parity |
| Test-ClanDevelopment.ps1 T01-T15/L01-L10 | PASS: political tendency and lineage production tests |
| git diff --check | PASS |
| Live pregnancy/player/third-party-model combinations | BLOCKED: no game execution evidence |
| Actual tendency and nonempty-lineage save round trip | BLOCKED: see political acceptance record; no real save was opened |

Tests do not install patches into a game process. Full native Campaign execution, real serialization and demographic balance are not inferred from reflection/compilation.

```powershell
dotnet build .\ModifiedFamily\ModifiedFamily\ModifiedFamily.csproj --no-restore -c Debug
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedFamily\tests\Test-Pregnancy.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedPolitics\tests\Test-ClanDevelopment.ps1
git diff --check
```

No deployment, commit or push was performed. A later authorized deployment must update both module DLLs together: an old political DLL would still contain the previous Prefix and trigger conflict protection. Enabling only ModifiedPolitics now provides split tendency/lineage observation with native fertility; enabling only ModifiedFamily provides fertility integration independently.
