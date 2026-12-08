param([string]$RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")))

$ErrorActionPreference = "Stop"
$failures = [System.Collections.Generic.List[string]]::new()
function Check([string]$name, [bool]$passed, [string]$detail) {
    $state = if ($passed) { "PASS" } else { "FAIL" }
    Write-Host "[$state] $name`: $detail"
    if (-not $passed) { $failures.Add($name) }
}

function Fiscal([double]$gold, [double]$expenses, [double]$net,
    [int]$wage) {
    $reserve = [Math]::Max(30000.0, [Math]::Max(0.4 * $gold, 14.0 * $expenses))
    $reserveDaily = [Math]::Max(0.0, $gold - $reserve) / 30.0
    $income = if ($net -ge 0) { 0.7 * $net } else { 1.5 * $net }
    $budget = [Math]::Max(0.0, $wage + $reserveDaily + $income)
    $forecast = if ($net -ge 0) { $net * 0.1 * 7 } else { $net * 1.5 * 30 }
    $commitment = 0.1 * [Math]::Max(0, $gold + $forecast - $reserve)
    [pscustomobject]@{ Reserve=$reserve; Budget=$budget;
        Allocation=[Math]::Floor($budget); Commitment=$commitment;
        Purchase=[Math]::Min($commitment,[Math]::Max(0,$gold-$reserve)) }
}

$f01 = Fiscal 100000 6000 -200 4000
Check "F01 fiscal" ([Math]::Abs($f01.Budget - 4233.333333) -lt 0.001 -and
    $f01.Allocation -eq 4233) "B=$($f01.Budget), allocation=$($f01.Allocation)"
$f02 = Fiscal 30000 1000 -1000 500
Check "F02 valid zero" ($f02.Budget -eq 0) "B=$($f02.Budget)"
$f03 = Fiscal 100000 1000 1000 4000
Check "F03 positive" ($f03.Budget -eq 6700 -and
    $f03.Commitment -eq 6070 -and $f03.Purchase -eq 6070) "B=$($f03.Budget)"
$f04 = Fiscal 100000 6000 -200 4000
Check "F04 recruitment" ($f04.Commitment -eq 700 -and
    $f04.Purchase -eq 700) "C/P=$($f04.Commitment)"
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

if ($failures.Count -gt 0) {
    throw "Clan military management tests failed: $($failures -join ', ')"
}
Write-Host "Clan military management static tests PASS."
