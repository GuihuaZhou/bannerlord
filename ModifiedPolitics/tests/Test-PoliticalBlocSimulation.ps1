# Build outside of the checkout. No existing CSV, game files or save data are written.
$ErrorActionPreference = 'Stop'
$work = Join-Path ([IO.Path]::GetTempPath()) ('PoliticalBloc-' + [guid]::NewGuid().ToString('N'))
$project = Join-Path $PSScriptRoot 'PoliticalBloc/ModifiedPolitics.BlocTests.csproj'
$fixture = Join-Path $PSScriptRoot 'fixtures/PoliticalBloc_Phase2_V2_FoundingReplay.csv'
$framework = 'net' + ((dotnet --version).Split('.')[0]) + '.0'
dotnet build $project --nologo -v:q --artifacts-path $work "-p:TestFramework=$framework" -p:RestoreIgnoreFailedSources=true
if ($LASTEXITCODE) { throw 'Failed to build the offline bloc harness' }
$runner = Join-Path $work 'bin/ModifiedPolitics.BlocTests/debug/ModifiedPolitics.BlocTests.dll'
dotnet $runner $fixture
if ($LASTEXITCODE) { throw 'Political bloc acceptance failed' }
