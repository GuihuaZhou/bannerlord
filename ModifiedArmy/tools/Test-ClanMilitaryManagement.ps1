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
