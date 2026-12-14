# Tests invoke production models and lineage service; they never create native clans or mutate a user save.
$ErrorActionPreference = 'Stop'
$module = Join-Path $PSScriptRoot '../ModifiedPolitics'
$bin = (Resolve-Path "$module/bin/Debug/netstandard2.0").Path
foreach ($name in 'TaleWorlds.Library','TaleWorlds.ObjectSystem','TaleWorlds.Localization','TaleWorlds.SaveSystem','TaleWorlds.Core','TaleWorlds.CampaignSystem') {
    [void][Reflection.Assembly]::LoadFrom("$bin/$name.dll")
}
$assembly = [Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
# CampaignTime.Initialize requires a live Campaign. For these isolated metadata tests only,
# give native ToDays/Days a nonzero tick scale; no game process or save is opened.
$ticksPerDay=[TaleWorlds.CampaignSystem.CampaignTime].GetField('TimeTicksPerDay',[Reflection.BindingFlags]'Static,Public,NonPublic')
if ($ticksPerDay.GetValue($null) -eq 0) { $ticksPerDay.SetValue($null,[long]864000000) }
$static = [Reflection.BindingFlags]'Static,NonPublic'
$instance = [Reflection.BindingFlags]'Instance,NonPublic,Public'
function T($name) { $assembly.GetType("ModifiedPolitics.ClanDevelopment.$name",$true) }
function Assert($ok,$message) { if (!$ok) { throw $message } }
function Near($actual,$expected) { Assert ([Math]::Abs($actual-$expected) -lt 0.000001) "Expected $expected, got $actual" }
function Reject([scriptblock]$body) { $rejected=$false; try { & $body | Out-Null } catch { $rejected=$true }; Assert $rejected 'Invalid input accepted' }
$tendency = T Models.ClanSplitTendencyModel
function Next([int]$old,[int]$adults,[int]$fiefs) { $tendency.GetMethod('CalculateNextTendency',$static).Invoke($null,[object[]]@($old,$adults,$fiefs)) }
$cases=@(@(0,8,0,0),@(7,8,0,0),@(100,8,10,90),@(0,9,0,8),@(0,9,1,6),@(0,9,2,4),@(0,9,3,2),@(0,9,100,2),@(0,12,1,12),@(96,15,0,100),@(100,15,0,100),@(100,0,0,90))
foreach ($case in $cases) { Near (Next $case[0] $case[1] $case[2]) $case[3] }
$value=0; foreach ($week in 1..13) { $value=Next $value 9 0 }; Near $value 100
Near (Next $value 9 0) 100
Near (Next 0 ([int]::MaxValue) 0) 100; Near (Next 0 9 ([int]::MaxValue)) 2
Reject { Next 0 -1 0 }; Reject { Next 0 9 -1 }
foreach ($adults in 9..100) {
    $previous=101
    foreach ($fiefs in 0..100) { $value=Next 0 $adults $fiefs; Assert ($value -le $previous -and $value -ge 2) 'Fief monotonicity'; $previous=$value }
}
foreach ($fiefs in 0..30) {
    $previous=0
    foreach ($adults in 9..100) { $value=Next 0 $adults $fiefs; Assert ($value -ge $previous) 'Population monotonicity'; $previous=$value }
}
'PASS T01-T15: weekly fixtures, caps, decay, monotonicity and integer extremes'

$dto = T Domain.ClanLineageData
$dictionaryType = [Collections.Generic.Dictionary``2].MakeGenericType([string],$dto)
$records = [Activator]::CreateInstance($dictionaryType)
$known = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($id in 'A','B','C','D','X','Y','Z','E') { [void]$known.Add($id) }
$resolver = [Func[string,bool]] { param($id) $known.Contains($id) }
$constructor=(T Services.ClanLineageService).GetConstructors($instance)[0]
$service=$constructor.Invoke([object[]]@($records,$resolver))
function Call($name,[object[]]$parameters=@()) { $service.GetType().GetMethod($name,$instance).Invoke($service,$parameters) }
function Register($child,$parent,$root='dead-root',$leader='living-leader',$time=[TaleWorlds.CampaignSystem.CampaignTime]::Zero) {
    $args2=[object[]]@([string]$child,[string]$parent,[string]$root,[string]$leader,$time,$null)
     $ok=Call TryRegisterLineage $args2; if (!$ok) { Write-Verbose "Register $child/$parent rejected: $($args2[5])" }; return $ok
}
function OutQuery($method,$id,$expected) {
    $args2=[object[]]@($id,$null); Assert (Call $method $args2) "$method failed: $id"; Assert ($args2[1] -eq $expected) "$method returned $($args2[1]), expected $expected"
}
OutQuery TryGetRootClanId A A; OutQuery TryGetBranchGeneration A 0
Assert (Register B A) 'A->B failed'; Assert (Register C A) 'A->C failed'; Assert (Register D C) 'C->D failed'
OutQuery TryGetParentClanId D C; OutQuery TryGetRootClanId D A; OutQuery TryGetBranchGeneration D 2
Assert ((Call GetDirectBranchIds @('A')) -join ',' -eq 'B,C') 'Direct branches'
Assert ((Call GetAllDescendantClanIds @('A')) -join ',' -eq 'B,C,D') 'Descendants'
Assert (Call IsSameLineage @('B','D')) 'Same lineage'
$args2=[object[]]@('B','D',$null); Assert (Call TryGetCommonAncestorId $args2) 'Common ancestor'; Assert ($args2[2] -eq 'A') 'Common ancestor value'
Assert (Call IsDescendantClan @('D','A')) 'Descendant missing'; Assert (!(Call IsDescendantClan @('A','A'))) 'Self descendant'
[void]$known.Remove('A'); [void]$known.Remove('C')
Assert (Call IsSameLineage @('B','D')) 'Historical parent disappeared'
Assert (!(Call IsSameLineage @('X','D'))) 'Unrelated clans connected'
Assert (!(Call IsSameLineage @('unknown','unknown'))) 'Unknown is known'
Assert (!(Call IsSameLineage @('','A'))) 'Empty ID accepted'
Assert (Call IsSameLineage @('X','X')) 'Known self rejected'
Assert (Register D C) 'Idempotence failed'; Assert (!(Register D A)) 'Conflicting metadata accepted'
Assert (!(Register A D)) 'Historical root reused'; Assert (!(Register E E)) 'Self parent accepted'
Assert (!(Register E unknown)) 'Unknown parent'; Assert (!(Register E A '' 'leader')) 'Empty hero'
Assert (!(Register E A 'root' 'leader' ([TaleWorlds.CampaignSystem.CampaignTime]::Days(-1)))) 'Negative time'
Assert ($records.Count -eq 3) 'Rejected registration wrote data'
$args2=[object[]]@('D',$null); Assert (Call TryGetLineageRecord $args2) 'DTO missing'
$args2[1].ParentClanId='X'; OutQuery TryGetParentClanId D C
$children=Call GetDirectBranchIds @('A'); $children[0]='corrupted'; Assert ((Call GetDirectBranchIds @('A')) -join ',' -eq 'B,C') 'Array leaked'
# Synthetic corrupt saves remain unchanged while independent valid trees remain queryable.
$bad=[Activator]::CreateInstance($dto); $bad.ParentClanId='Y'; $bad.BranchRootHeroId='root'; $bad.FoundingLeaderHeroId='leader'; $bad.FoundedTime=[TaleWorlds.CampaignSystem.CampaignTime]::Zero; $records.Add('X',$bad)
$bad2=[Activator]::CreateInstance($dto); $bad2.ParentClanId='X'; $bad2.BranchRootHeroId='root'; $bad2.FoundingLeaderHeroId='leader'; $bad2.FoundedTime=[TaleWorlds.CampaignSystem.CampaignTime]::Zero; $records.Add('Y',$bad2)
$records.Add('Z',$null)
Assert (!(Call IsSameLineage @('X','Y'))) 'Cycle accepted'; Assert (!(Call IsSameLineage @('Z','Z'))) 'Null record accepted'
Assert (Call IsSameLineage @('B','D')) 'Unrelated corruption froze valid history'
Assert ($records.Count -eq 6) 'Corrupt history was erased'
'PASS L01-L10: roots, branching, historical parents, unknowns, cycles, immutable queries, rejected/idempotent registration'

# Exact installed API and persistence metadata checks; this does not claim a SaveSystem round trip.
$native=[TaleWorlds.CampaignSystem.GameComponents.DefaultPregnancyModel].GetMethod('GetDailyChanceOfPregnancyForHero',[type[]]@([TaleWorlds.CampaignSystem.Hero]))
Assert ($native.ReturnType -eq [single] -and !$native.IsStatic -and !$native.IsAbstract) 'Native pregnancy signature changed'
$attributes=@($dto.GetFields() | ForEach-Object { @($_.GetCustomAttributes($false) | Where-Object { $_.GetType().Name -eq 'SaveableFieldAttribute' })[0] })
Assert ($attributes.Count -eq 4) 'Save fields missing'
Get-ChildItem "$module/ClanDevelopment" -Filter '*.cs' -Recurse | ForEach-Object {
    $source=[IO.File]::ReadAllText($_.FullName)
    if ($_.Name -ne 'ClanSplitExecutor.cs') {
        Assert ($source -notmatch 'CreateClan\(|GiveGoldAction|ChangeKingdomAction|ChangeOwnerOfSettlementAction') "Split writes outside executor: $($_.Name)"
    }
    Assert ($source -notmatch 'MakePregnantAction|MBRandom|DailyTick.*AddNonSerializedListener') "Forbidden execution in $($_.Name)"
}
[xml]$xml=[IO.File]::ReadAllText((Resolve-Path "$module/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml"))
$diagnostics=(Get-ChildItem "$module/ClanDevelopment/Diagnostics/*.cs" | ForEach-Object { [IO.File]::ReadAllText($_.FullName) }) -join "`n"
foreach ($match in [regex]::Matches($diagnostics,'\{=(MP_ClanDevelopment_[^}]+)\}([^"\r\n]+)')) {
    $id=$match.Groups[1].Value; $rows=@($xml.base.strings.string | Where-Object id -eq $id)
    Assert ($rows.Count -eq 1) "Localization ID missing/duplicated: $id"
    $en=@([regex]::Matches($match.Groups[2].Value,'\{([A-Z_]+)\}') | ForEach-Object Value | Sort-Object -Unique)
    $cn=@([regex]::Matches($rows[0].text,'\{([A-Z_]+)\}') | ForEach-Object Value | Sort-Object -Unique)
    Assert (($en -join ',') -eq ($cn -join ',')) "Placeholder mismatch: $id"
}
'PASS native signature, save field presence, forbidden execution checks and localization parity'
'BLOCKED live clan eligibility, event execution and actual save reload require isolated game evidence; fertility tests now live in ModifiedFamily/tests/Test-Pregnancy.ps1; see ClanDevelopmentAcceptance.md'
