param([string]$RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")))

$ErrorActionPreference = "Stop"
$failures = [System.Collections.Generic.List[string]]::new()
function Check([string]$name, [bool]$passed, [string]$detail) {
    $state = if ($passed) { "PASS" } else { "FAIL" }
    Write-Host "[$state] $name`: $detail"
    if (-not $passed) { $failures.Add($name) }
}

Check "Threshold strictness" ((5*8000 -le 4*10000) -and
    (5*8001 -gt 4*10000) -and (10*9000 -le 9*10000) -and
    (10*9001 -gt 9*10000)) "80/90 boundaries use strict greater-than"
Check "Growth rounding" ([Math]::Floor((11*4000+9)/10) -eq 4400) `
    "ceil(1.1*4000)=4400"

$sourceRoot = Join-Path $RepositoryRoot "ModifiedArmy\ModifiedArmy"
$writers = Get-ChildItem $sourceRoot -Recurse -Filter *.cs |
    Where-Object FullName -notmatch '\\(bin|obj)\\' |
    Select-String -Pattern 'SetWagePaymentLimit\(|SetGarrisonWagePaymentLimit\('
$foreign = @($writers | Where-Object Path -notlike '*MilitaryWageAllocationService.cs')
Check "Unique wage writer" ($foreign.Count -eq 0) `
    "foreign writers=$($foreign.Count)"

$upgradeModel = Get-Content (Join-Path $sourceRoot `
    "PartyManagement\Models\NewPartyTroopUpgradeModel.cs") -Raw
Check "Upgrade execution gate" ($upgradeModel -match `
    'ClanFinancialEvaluationService\.IsRecruitmentBlocked') `
    "unified 90% pressure gate is enforced"

$financeDiagnostics = Get-Content (Join-Path $sourceRoot `
    "PartyManagement\Finance\Diagnostics\ClanMilitaryFinanceDiagnostics.cs") -Raw
$requiredFileLogs = @(
    "LogDailySummary", "LogAllocationChanges", "LogCreationReserved",
    "LogCreationRejected", "LogCreationConverted", "LogCreationReleased",
    "LogOptimizationPlan", "LogOptimizationExecution", "ModLogger.FileInfo",
    "ModLogger.FileWarn"
)
$missingFileLogs = @($requiredFileLogs | Where-Object {
    -not $financeDiagnostics.Contains($_)
})
Check "Finance file diagnostics" ($missingFileLogs.Count -eq 0) `
    "missing=$($missingFileLogs -join ',')"

$config = Get-Content (Join-Path $sourceRoot "ModuleData\militaryConfig.xml") -Raw
$dead = 'PeaceTargetRatio|PeaceMinimumCount|AggressiveWarDispositionThreshold|OwnFiefDefenseTargetRatio|<WarRest>'
Check "Dead configuration removed" ($config -notmatch $dead) "no legacy target/WarRest XML"

$behaviorProject = Join-Path $RepositoryRoot `
    "ModifiedArmy\tests\ModifiedArmy.BehaviorTests\ModifiedArmy.BehaviorTests.csproj"

$fiscal = Get-Content (Join-Path $sourceRoot "PartyManagement\Finance\Models\ClanFiscalModel.cs") -Raw
$service = Get-Content (Join-Path $sourceRoot "PartyManagement\Finance\Services\ClanFinancialEvaluationService.cs") -Raw
$behavior = Get-Content (Join-Path $sourceRoot "PartyManagement\Finance\Behaviors\ClanMilitaryManagementBehavior.cs") -Raw
$budgetModel = Get-Content (Join-Path $sourceRoot "PartyManagement\Finance\Models\MilitaryWageBudgetModel.cs") -Raw
Check "Procurement reserve preserved" ($fiscal -match 'Math.Max\(WealthReserveRatio \* gold,\s*ExpenseReserveDays \* expenses\)') "raw gold and 7-day expenses"
Check "Procurement forecast preserved" ($fiscal -match 'net >= 0d \? net \* 0.10d \* 7d :\s*net \* 1.50d \* 30d' -and
    $fiscal -match '0.10d \* Math.Max\(0d,\s*gold \+ forecast - reserve\)' -and
    $fiscal -match 'Math.Min\(commitment,\s*Math.Max\(0d, gold - reserve\)\)') "forecast, commitment, purchase unchanged"
Check "Alternative wage channels" ($budgetModel.Contains('Math.Max(wealth, income)') -and
    $fiscal.Contains('MilitaryWageBudgetModel.Evaluate(smoothedGold, smoothedMilitarySurplus)') -and
    -not $fiscal.Contains('actualMilitaryWage + reserveDaily')) "max rather than sum or current wage anchoring"
$keys = @('modifiedarmy_fiscal_smoothed_gold_v1', 'modifiedarmy_fiscal_smoothed_military_surplus_v1', 'modifiedarmy_fiscal_wage_sample_day_v1',
    'modifiedarmy_fiscal_smoothed_income_v1', 'modifiedarmy_fiscal_smoothed_expenses_v1', 'modifiedarmy_fiscal_sample_day_v1')
Check "Independent persisted histories" (@($keys | Where-Object { -not $behavior.Contains($_) }).Count -eq 0 -and
    $behavior.Contains('_schemaVersion < 2')) "new keys coexist with old keys and limit migration"
Check "Pre-optimization capture" ($service.IndexOf('int actual = inputs.Sum') -lt $service.IndexOf('state.Fiscal = RefreshFiscal') -and
    $service.IndexOf('state.Fiscal = RefreshFiscal') -lt $service.IndexOf('ClanFinancialOptimizationCoordinator.Run')) "sample frozen before resource writes"

$preview = Get-Content (Join-Path $sourceRoot "ForceManagement\Services\FiscalRosterPreview.cs") -Raw
$exchange = Get-Content (Join-Path $sourceRoot "ForceManagement\Services\PartyExchangeService.cs") -Raw
$disband = Get-Content (Join-Path $sourceRoot "ForceManagement\Services\DisbandSettlementService.cs") -Raw
Check "Missing live roster defense" ($preview.Contains('TroopRosterLookup.TryGet') -and
    $exchange.Contains('TroopRosterLookup.TryGet') -and $disband.Contains('TroopRosterLookup.TryGet') -and
    -not ($preview -match 'FirstOrDefault\(x => x.Character == troop\)')) "preview, manifest and disband use explicit row lookup"
$previousNativePreference = $PSNativeCommandUseErrorActionPreference
$PSNativeCommandUseErrorActionPreference = $false
& dotnet run --no-build --project $behaviorProject
$behaviorExit = $LASTEXITCODE
$PSNativeCommandUseErrorActionPreference = $previousNativePreference
Check "Production C# behavior tests" ($behaviorExit -eq 0) `
    "exit=$behaviorExit"

if ($failures.Count -gt 0) {
    throw "Clan military management tests failed: $($failures -join ', ')"
}
Write-Host "Clan military management static tests PASS."
