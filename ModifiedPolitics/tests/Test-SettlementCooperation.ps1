# Run with PowerShell 7 after building ModifiedPolitics Debug.
$ErrorActionPreference = 'Stop'
$module = Join-Path $PSScriptRoot '../ModifiedPolitics'
$bin = (Resolve-Path "$module/bin/Debug/netstandard2.0").Path
foreach ($name in 'TaleWorlds.Library', 'TaleWorlds.ObjectSystem', 'TaleWorlds.CampaignSystem') {
    [void][Reflection.Assembly]::LoadFrom("$bin/$name.dll")
}
$assembly = [Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$native = [TaleWorlds.CampaignSystem.Clan]
$static = [Reflection.BindingFlags]'Static, NonPublic'
$instance = [Reflection.BindingFlags]'Instance, NonPublic'

function Get-DomainType($name) {
    $assembly.GetType("ModifiedPolitics.SettlementAllocation.Domain.$name", $true)
}
function Get-ModelType($name) {
    $assembly.GetType("ModifiedPolitics.ClanCooperation.Models.$name", $true)
}
function New-Clan {
    [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($native)
}
function Assert-Near($actual, $expected) {
    if ([double]::IsNaN($actual) -or [Math]::Abs($actual - $expected) -gt 0.000001) {
        throw "Expected $expected, received $actual."
    }
}
function Read-Property($object, $name) {
    $object.GetType().GetProperty($name, $instance).GetValue($object)
}

$powerType = Get-ModelType ClanPoliticalPowerSnapshot
$rowType = Get-ModelType ClanPoliticalPower
$rowCtor = $rowType.GetConstructors($instance)[0]
$dictionaryType = [Collections.Generic.Dictionary`2].MakeGenericType($native, $rowType)
$rows = [Activator]::CreateInstance($dictionaryType)
$clans = @(0..5 | ForEach-Object { New-Clan })
$economy = @(4000, 5000, 2000, 1000, 500, 0)
$influence = @(2000, 3000, 1000, 500, 300, 200)
$adults = @(6, 8, 4, 3, 2, 1)
for ($i = 0; $i -lt $clans.Count; $i++) {
    $rows.Add($clans[$i], $rowCtor.Invoke([object[]]@([double]$economy[$i], [double]$influence[$i], $adults[$i])))
}
$power = $powerType.GetConstructors($instance)[0].Invoke([object[]]@($rows, [double]1000))
$share = $powerType.GetMethod('Share', $instance)
$relative = $powerType.GetMethod('Relative', $instance)
Assert-Near ($share.Invoke($power, [object[]]@($clans[0], $null))) 30.271429
Assert-Near ($relative.Invoke($power, [object[]]@($clans[0], $clans[1]))) 1.730952
Assert-Near ($relative.Invoke($power, [object[]]@($clans[1], $clans[1]))) 2.571429
$emptyEconomy = [Activator]::CreateInstance($dictionaryType)
$emptyEconomy.Add($clans[0], $rowCtor.Invoke([object[]]@([double]0, [double]0, [int]1)))
$emptyEconomy.Add($clans[1], $rowCtor.Invoke([object[]]@([double]0, [double]0, [int]3)))
$power = $powerType.GetConstructors($instance)[0].Invoke([object[]]@($emptyEconomy, [double]1000))
Assert-Near ($relative.Invoke($power, [object[]]@($clans[0], $null))) 0.5
Assert-Near ($relative.Invoke($power, [object[]]@($clans[1], $null))) 1.5
Assert-Near ($relative.Invoke($power, [object[]]@($clans[0], $clans[1]))) (2.5 / 35)
'PASS political power and same-scenario projection'

$cooperation = Get-ModelType ClanCooperationModel
$threat = $cooperation.GetMethod('BaseThreat', $static)
Assert-Near ($threat.Invoke($null, [object[]]@([double]3, [double]2))) 6
Assert-Near ($threat.Invoke($null, [object[]]@([double]0, [double]10))) 194
$relation = $cooperation.GetMethod('RelationFactor', $static)
foreach ($case in @(@(-100,1.4),@(-80,1.3375),@(-21,1.0001859375),@(-20,1),@(20,1),@(21,0.99990703125),@(80,0.83125),@(100,0.8))) {
    Assert-Near ($relation.Invoke($null, [object[]]@([int]$case[0]))) $case[1]
}
$ideology = $cooperation.GetMethod('IdeologyFactor', $static)
Assert-Near ($ideology.Invoke($null, [object[]]@($true,1,1,1))) 0.864
Assert-Near ($ideology.Invoke($null, [object[]]@($false,1,1,1))) 1.2
'PASS threat, relationship smoothing, and combined ideology'

$model = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementCooperationVoteModel', $true)
$run = $model.GetMethods($static).Where({ $_.Name -eq 'Run' -and $_.GetParameters().Count -eq 4 })[0]
$investment = $model.GetMethod('InvestmentLimit', $static)
foreach ($case in @(@(100,150,1,15),@(100,150,1.4,21),@(100,150,0.6,9),@(500,100,1,75),@(1000,19.999,1,19.999),@(1000,60,1,60))) {
    Assert-Near ($investment.Invoke($null, [object[]]@([double]$case[0],[double]$case[1],[double]$case[2]))) $case[3]
}
$payable = $model.GetMethod('PayableTier', $static)
$discount = [Func[int,int]]{ param($weight) @(0,16,48,50)[$weight] }
$checked = $payable.Invoke($null, [object[]]@(2,[double]60,$discount))
if ($checked.Item1 -ne 2 -or $checked.Item2 -ne 48) { throw 'Discount changed the nominal ceiling.' }
$irregular = [Func[int,int]]{ param($weight) @(0,16,0,101)[$weight] }
$checked = $payable.Invoke($null, [object[]]@(3,[double]100,$irregular))
if ($checked.Item1 -ne 1 -or $checked.Item2 -ne 16 -or !$checked.Item3) { throw 'Invalid quote was not recorded during downgrade.' }
'PASS investment limits and native quote contract'

$voterCtor = (Get-DomainType CooperationVoter).GetConstructors($instance)[0]
$threatCtor = (Get-DomainType CooperationThreat).GetConstructors($instance)[0]
$voteType = Get-DomainType ClanVote
$voteCtor = $voteType.GetConstructors($instance)[0]
$listType = [Collections.Generic.List`1].MakeGenericType($voteType)
$b, $target, $x, $y, $z = $clans[0..4]
$threatProvider = [System.Management.Automation.LanguagePrimitives]::ConvertTo({
    param($candidate)
    $relativePower = if ([object]::ReferenceEquals($candidate, $b)) { 5.0 } else { 1.0 }
    $threatCtor.Invoke([object[]]@([double]1, [double]$relativePower, 0, [double]1))
}, $voterCtor.GetParameters()[6].ParameterType)
$quote = [Func[int,int]]{ param($weight) @(0,20,60,100)[$weight] }
$voterProvider = [System.Management.Automation.LanguagePrimitives]::ConvertTo({
    param($voter)
    $available = if ($script:secondVoterAbstains -and [object]::ReferenceEquals($voter, $y)) { 0.0 } else { 1000.0 }
    $voterCtor.Invoke([object[]]@([double]$available, 0, 0, 0, 0, 0, $threatProvider, $quote))
}, $run.GetParameters()[3].ParameterType)

function Assert-Sequence($expectedWeights, $expectedPrior, $expectedTotal) {
    $votes = [Activator]::CreateInstance($listType)
    $votes.Add($voteCtor.Invoke([object[]]@($b, $b, 100, 3, $null)))
    $votes.Add($voteCtor.Invoke([object[]]@($target, $target, 0, 0, $null)))
    $results = $run.Invoke($null, [object[]]@([TaleWorlds.CampaignSystem.Clan[]]@($x,$y,$z),
        [TaleWorlds.CampaignSystem.Clan[]]@($b,$target), $votes, $voterProvider))
    $weights = @($results | ForEach-Object { Read-Property (Read-Property $_ Vote) VoteWeight })
    $prior = @($results | ForEach-Object { Read-Property $_ PriorWeight })
    $counts = @($results | ForEach-Object { Read-Property $_ PriorCount })
    $total = ($votes | ForEach-Object { Read-Property $_ VoteWeight } | Measure-Object -Sum).Sum
    if (($weights -join ',') -ne $expectedWeights -or ($prior -join ',') -ne $expectedPrior -or
        ($counts -join ',') -ne $expectedPrior -or $total -ne $expectedTotal -or $votes.Count -ne 5) {
        throw "Unexpected sequence. Weights=$weights prior=$prior counts=$counts total=$total."
    }
    "PASS single pass, weights=$weights prior=$prior total=$total"
}
$script:secondVoterAbstains = $false
Assert-Sequence '1,1,2' '0,1,2' 7
$script:secondVoterAbstains = $true
Assert-Sequence '1,0,1' '0,1,1' 5

$shuffle = $model.GetMethod('Shuffle', $static)
$script:bounds = [Collections.Generic.List[int]]::new()
$next = [Func[int,int]]{ param($bound) $script:bounds.Add($bound); return 0 }
$fixed = [TaleWorlds.CampaignSystem.Clan[]]@($x,$y,$z)
[void]$shuffle.Invoke($null, [object[]]@($fixed,$next))
if (($script:bounds -join ',') -ne '3,2' -or $fixed[0] -ne $y -or $fixed[1] -ne $z -or $fixed[2] -ne $x) {
    throw 'Unexpected Fisher-Yates bounds or order.'
}
foreach ($candidates in @([TaleWorlds.CampaignSystem.Clan[]]@(), [TaleWorlds.CampaignSystem.Clan[]]@($b))) {
    $votes = [Activator]::CreateInstance($listType)
    $result = $run.Invoke($null, [object[]]@([TaleWorlds.CampaignSystem.Clan[]]@($x),$candidates,$votes,$voterProvider))
    $reason = if ($candidates.Count -eq 0) { 'NoClaimants' } else { 'NoPositivePoliticalBenefit' }
    if ($votes.Count -ne 1 -or (Read-Property $votes[0] VoteWeight) -ne 0 -or (Read-Property $result[0] Reason) -ne $reason) {
        throw "Unexpected abstention for $($candidates.Count) candidates."
    }
}
'PASS fixed shuffle and empty/single-candidate abstention'
[xml]$localizations = Get-Content -Raw -Encoding utf8 "$module/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml"
$source = Get-Content -Raw "$module/SettlementAllocation/Diagnostics/SettlementAllocationDiagnostics.cs"
foreach ($id in 'MP_ElectionCooperation','MP_CooperationEvaluation','MP_ClanPoliticalPower','MP_PoliticalPowerSummary',
    'MP_PowerVeryWeak','MP_PowerWeak','MP_PowerAverage','MP_PowerStrong','MP_PowerVeryStrong') {
    $nodes = @($localizations.SelectNodes("//*[@id='$id']"))
    $english = [regex]::Match($source, ('\{=' + $id + '\}([^"]*)'))
    if ($nodes.Count -ne 1 -or !$english.Success) { throw "Invalid localization ID $id." }
    $englishFields = [regex]::Matches($english.Groups[1].Value, '\{[A-Z_]+\}').Value | Sort-Object
    $chineseFields = [regex]::Matches($nodes[0].text, '\{[A-Z_]+\}').Value | Sort-Object
    if (($englishFields -join ',') -ne ($chineseFields -join ',')) { throw "Placeholder mismatch for $id." }
}
'PASS localization uniqueness and placeholder parity'
