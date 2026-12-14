# Exercise the production family graph without constructing native Campaign objects.
. "$PSScriptRoot/Test-ClanDevelopment.ps1"
$model = T 'Models.ClanSplitSelectionModel'
$relative = T 'Models.Relative'
foreach ($case in @(@(9,12,4,5,$true),@(9,12,5,5,$false),@(10,14,5,7,$true),@(10,16,4,9,$false),@(8,12,3,4,$false))) {
    Assert ($model.GetMethod('Balanced',$static).Invoke($null,$case[0..3]) -eq $case[4]) 'Population limits'
}
foreach ($case in @(@(0,0),@(1,0),@(900,200),@([int]::MaxValue,150000))) {
    Assert ($model.GetMethod('Grant',$static).Invoke($null,@($case[0],4,9)) -eq $case[1]) 'Grant'
}
$nodes=[Array]::CreateInstance($relative,12)
function SetFact($i,$key,$value) { $relative.GetField($key,$instance).SetValue($nodes[$i],$value) }
function ReadFact($obj,$key) { return ,$obj.GetType().GetField($key,$instance).GetValue($obj) }
function TestFamily($expected) {
    $parameters=[object[]]@($null,$null)
    $parameters[0]=$nodes
    $choice=$model.GetMethod('Select',$static).Invoke($null,$parameters)
    Assert (($null -ne $choice) -eq $expected) "Selection $($parameters[1])"
    if ($expected) {
        Assert ((ReadFact $choice Members).Length -eq 3) 'Household size'
        Assert ((ReadFact $choice Leader) -eq $nodes[1]) 'Blood founder'
    }
}
foreach ($i in 0..11) {
    $nodes[$i]=[Activator]::CreateInstance($relative,$true)
    SetFact $i Id "h$i"
    SetFact $i Member ($i -ne 0)
    SetFact $i Adult ($i -ne 3)
    SetFact $i Founder ($i -ne 0)
}
SetFact 0 Dead $true
foreach ($i in 1,3) { (ReadFact $nodes[$i] Parents).Add($nodes[0]) }
(ReadFact $nodes[0] Former).Add($nodes[2])
(ReadFact $nodes[2] Former).Add($nodes[0])
(ReadFact $nodes[0] Parents).Add($nodes[0])
TestFamily $true
SetFact 2 Protected $true
TestFamily $false
SetFact 2 Protected $false
SetFact 2 Spouse $nodes[4]
TestFamily $false
SetFact 2 Spouse $null
foreach ($block in 'MemberPrisoner','MemberBattle','ConflictingTravel') {
    SetFact 3 Block $block
    TestFamily $false
}
SetFact 3 Block $null
SetFact 1 Founder $false
SetFact 2 Founder $false
TestFamily $false
'PASS production household closure, deceased root, cycle, remarriage, protection, conflicts, founder, balance and grants'
$precision=(T Patches.ClanRelationPrecision).GetMethod('Correctable',$static)
foreach ($case in @(@('A','B',99,$true),@('B','A',99,$true),@('A','D',99,$false),@('B','C',99,$false),@('A','B',98,$false))) {
    $values=@($service,$case[0],$case[1],$case[2],[int[]]@(100,100))
    Assert ($precision.Invoke($null,$values) -eq $case[3]) 'Precision scope'
    $values[4]=[int[]]@(100,99)
    Assert (!$precision.Invoke($null,$values)) 'Relation decline'
    $values[4]=[int[]]@()
    Assert (!$precision.Invoke($null,$values)) 'No contributors'
}
'PASS direct lineage precision in both directions, declines, empty, unrelated and indirect pairs'
$holding=T Models.Holding
$sites=[Array]::CreateInstance($holding,3)
foreach ($i in 0..2) {
    $sites[$i]=[Activator]::CreateInstance($holding,$true)
    $holding.GetField('Id',$instance).SetValue($sites[$i],"s$i")
    $holding.GetField('Castle',$instance).SetValue($sites[$i],($i -gt 0))
    $holding.GetField('Prosperity',$instance).SetValue($sites[$i],[single](3-$i))
}
$land=$model.GetMethod('ChooseLand',$static)
foreach ($size in 0,1) {
    $inputSites=[Array]::CreateInstance($holding,$size)
    Assert ($null -eq $land.Invoke($null,@($true,$inputSites,$null))) 'Too few fiefs'
}
Assert ($null -eq $land.Invoke($null,@($false,$sites,$null))) 'Independent nobles'
$parameters=@($true,$sites,$null)
Assert ($land.Invoke($null,$parameters) -eq 's2') 'Castle priority'
$holding.GetField('Besieged',$instance).SetValue($sites[2],$true)
Assert ($land.Invoke($null,$parameters) -eq 's2' -and $parameters[2] -eq 'FiefUnderSiege') 'Siege must veto'
$free=$model.GetMethod('FreeIcon',$static)
Assert ($free.Invoke($null,@([int[]]@(2,1),[int[]]@(1,2))) -eq -1) 'Exhaustion'
Assert ($free.Invoke($null,@([int[]]@(4,3,1),[int[]]@(1))) -eq 3) 'Stable icon'
$available=$model.GetMethod('Available',$static)
Assert (!$available.Invoke($null,@('a','new',[string[]]@('a'),[string[]]@('old')))) 'Duplicate token'
Assert (!$available.Invoke($null,@('b','old',[string[]]@('a'),[string[]]@('old')))) 'Duplicate display'
'PASS landless, castle priority, siege veto, icon exhaustion and name identity'
# Supply an isolated diagnostic scope. No Campaign, logger output or native Hero is needed.
# The game loads this required module first. ProjectReference deliberately disables CopyLocal.
$armyPath = Resolve-Path "$PSScriptRoot/../../ModifiedArmy/ModifiedArmy/bin/Debug/netstandard2.0/ModifiedArmy.dll"
[void][Reflection.Assembly]::LoadFrom($armyPath.Path)
$traceType=T Diagnostics.SplitTrace
$trace=$traceType.GetConstructors($instance)[0].Invoke(@($null,10,11))
$traceType.GetField('header',$instance).SetValue($trace,'fixture')
$traceCandidate=$traceType.GetMethod('Candidate',$instance)
foreach ($i in 1,1,2) {
    $group=[Array]::CreateInstance($relative,1)
    $group[0]=$nodes[$i]
    $status=if ($i -eq 1) {'MemberBattle'} else {'MemberPrisoner'}
    [void]$traceCandidate.Invoke($trace,@($null,$nodes[0],$group,$status,$null))
}
$counts=ReadFact $trace counts
Assert ($counts.Count -eq 2 -and $counts['MemberBattle'] -eq 1 -and $counts['MemberPrisoner'] -eq 1) 'Household rejection aggregation'
'PASS separate split rejection causes and household deduplication'
