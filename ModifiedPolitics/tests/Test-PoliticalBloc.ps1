# Run the real Debug assembly. The isolated runner supplies controlled inputs for production scoring and scripted ordering tests.
$ErrorActionPreference = 'Stop'
$module = Join-Path $PSScriptRoot '../ModifiedPolitics'
$bin = (Resolve-Path "$module/bin/Debug/netstandard2.0").Path
$source = Join-Path $module 'ModuleData/political_bloc.xml'
$target = Join-Path $bin 'ModuleData/political_bloc.xml'
if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $target).Hash) {
    throw "Stale build output for $target"
}
foreach ($root in @($module, $bin)) {
    if (Test-Path -Path "$root/ModuleData/PoliticalBloc/*.xml") { throw "Obsolete bloc XML in $root" }
}
. "$PSScriptRoot/Test-PoliticalBlocDiagnostics.ps1"
. "$PSScriptRoot/Test-PoliticalBlocSimulation.ps1"
