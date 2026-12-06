# Run with PowerShell 7 after a ModifiedPolitics Debug build.
$ErrorActionPreference = 'Stop'
$module = Join-Path $PSScriptRoot '../ModifiedPolitics'
$bin = (Resolve-Path "$module/bin/Debug/netstandard2.0").Path
foreach ($dll in 'TaleWorlds.Library','TaleWorlds.ObjectSystem','TaleWorlds.CampaignSystem') {
    [void][Reflection.Assembly]::LoadFrom("$bin/$dll.dll")
}
$assembly = [Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$members = [Reflection.BindingFlags]'Instance,NonPublic'
$model = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementRelationModel',$true)
function Assert-Equal($actual,$expected) {
    if ($actual -ne $expected) { throw "Expected $expected, got $actual." }
}
function Read-Property($item,$name) {
    $item.GetType().GetProperty($name,$members).GetValue($item)
}
foreach ($weight in 0..3) {
    Assert-Equal ($model.GetMethod('VoteDelta',$flags).Invoke($null,[object[]]@($weight,$true))) @(0,2,6,10)[$weight]
    Assert-Equal ($model.GetMethod('VoteDelta',$flags).Invoke($null,[object[]]@($weight,$false))) @(0,-3,-9,-15)[$weight]
}
foreach ($case in @(@(98,10,100),@(-96,-15,-100),@(100,10,100),@(-100,-15,-100),@(0,6,6))) {
    Assert-Equal ($model.GetMethod('ClampTarget',$flags).Invoke($null,[object[]]@($case[0],$case[1]))) $case[2]
}
'PASS fixed vote tiers and native relationship bounds'

$clanType = [TaleWorlds.CampaignSystem.Clan]
$heroType = [TaleWorlds.CampaignSystem.Hero]
$leaders = [Collections.Generic.Dictionary[TaleWorlds.CampaignSystem.Clan,TaleWorlds.CampaignSystem.Hero]]::new()
$clans = foreach ($name in 'A','B','C','D','E','F','G','H') {
    $clan = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($clanType)
    $hero = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($heroType)
    $hero.StringId = $name
    $leaders.Add($clan,$hero)
    $clan
}
$a,$b,$c,$d,$e,$f,$g,$h = $clans
$resolver = [Func[TaleWorlds.CampaignSystem.Clan,TaleWorlds.CampaignSystem.Hero]]{param($clan) $leaders[$clan]}
$voteType = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Domain.ClanVote',$true)
$constructor = $voteType.GetConstructors($members)[0]
$voteRows = @(@($b,$b,80,3),@($c,$c,48,2),@($d,$d,16,1),@($e,$b,80,3),@($f,$c,48,2),@($g,$d,16,1),@($h,$null,0,0))
$votes = [Array]::CreateInstance($voteType,$voteRows.Count)
for ($index=0; $index -lt $votes.Length; $index++) {
    $item = $voteRows[$index]
    $votes[$index] = $constructor.Invoke([object[]]@($item[0],$item[1],$item[2],$item[3],$null))
}
$calculate = $model.GetMethods($flags).Where({$_.Name -eq 'Calculate' -and $_.GetParameters().Count -eq 7})[0]
$claimants = [TaleWorlds.CampaignSystem.Clan[]]@($b,$c,$d)
function Get-Pairs($recipient,$town,$overriding) {
    $map = @{}
    foreach ($row in $calculate.Invoke($null,[object[]]@($claimants,$votes,$a,$recipient,$town,$overriding,$resolver))) {
        $key = (Read-Property $row First).StringId + (Read-Property $row Second).StringId
        if ($map.ContainsKey($key)) { throw "Duplicate pair $key." }
        $map.Add($key,$row)
    }
    $map
}
$plan = Get-Pairs $c $true $true
Assert-Equal (Read-Property $plan.AC Grant) 10
Assert-Equal (Read-Property $plan.AF Royal) 6
Assert-Equal (Read-Property $plan.AB Royal) -5
Assert-Equal (Read-Property $plan.BC Ordinary) -24
Assert-Equal (Read-Property $plan.BC Delta) -15
Assert-Equal (Read-Property $plan.BE Delta) 10
Assert-Equal ($plan.Keys -match 'H').Count 0
$plan = Get-Pairs $b $true $false
Assert-Equal (Read-Property $plan.AB Grant) 10
Assert-Equal (Read-Property $plan.AE Royal) 10
Assert-Equal ($plan.ContainsKey('AC')) $false
$plan = Get-Pairs $c $false $true
Assert-Equal (Read-Property $plan.AC Grant) 5
Assert-Equal (Read-Property $plan.AF Royal) 3
Assert-Equal (Read-Property $plan.AB Royal) -5
'PASS shared pair aggregation, override, council choice, town/castle and abstention'

[xml]$xml = Get-Content -Raw -Encoding utf8 "$module/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml"
$source = Get-Content -Raw "$module/SettlementAllocation/Diagnostics/SettlementAllocationDiagnostics.cs"
foreach ($key in 'MP_ResolutionRelation','MP_ResolutionRelationApplied') {
    $nodes = @($xml.SelectNodes("//*[@id='$key']"))
    Assert-Equal $nodes.Count 1
    $template = [regex]::Match($source, ('\{=' + $key + '\}([^"]*)')).Groups[1].Value
    $fields = '\{[A-Z_]+\}'
    Assert-Equal (([regex]::Matches($template,$fields).Value | Sort-Object) -join ',') (([regex]::Matches($nodes[0].text,$fields).Value | Sort-Object) -join ',')
}
'PASS relationship localization placeholders'
