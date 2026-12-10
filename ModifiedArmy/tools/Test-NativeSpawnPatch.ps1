param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [string]$GameDirectory = 'D:\Steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$HarmonyAssembly = 'D:\Steam\steamapps\workshop\content\261550\2859188632\bin\Win64_Shipping_Client\0Harmony.dll',
    [string]$ModuleAssembly
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $ModuleAssembly) {
    $ModuleAssembly = Join-Path $repositoryRoot "ModifiedArmy\ModifiedArmy\bin\$Configuration\netstandard2.0\ModifiedArmy.dll"
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source = Join-Path $repositoryRoot 'ModifiedArmy\tests\FrameworkSpawnPatchProbe\Program.cs'
foreach ($required in @($compiler, $source, $ModuleAssembly, $HarmonyAssembly)) {
    if (-not (Test-Path -LiteralPath $required)) { throw "Missing probe dependency: $required" }
}
$probeDirectory = Join-Path $env:TEMP ('ModifiedArmySpawnProbe-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $probeDirectory | Out-Null
$probe = Join-Path $probeDirectory 'SpawnPatchProbe.exe'
& $compiler /nologo /target:exe /platform:x64 "/out:$probe" $source
if ($LASTEXITCODE -ne 0) { throw "Framework probe compilation failed: $LASTEXITCODE" }
& $probe $ModuleAssembly $GameDirectory $HarmonyAssembly
if ($LASTEXITCODE -ne 0) { throw "Native spawn patch generation failed: $LASTEXITCODE" }
Write-Host 'Native spawn patch CLR 4 generation PASS; game startup/save validation remains separate.'
