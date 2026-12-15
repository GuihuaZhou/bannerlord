# Exercise the production family graph without constructing native Campaign objects.
. "$PSScriptRoot/Test-ClanDevelopment.ps1"
$model = T 'Models.ClanSplitSelectionModel'
$relative = T 'Models.Relative'
foreach ($case in @(@(9,12,1,3,$false),@(9,12,2,2,$false),@(9,12,2,3,$true),@(9,12,4,5,$true),@(9,12,5,5,$false),@(10,14,5,7,$true),@(10,16,4,9,$false),@(8,12,3,4,$false))) {
    Assert ($model.GetMethod('Balanced',$static).Invoke($null,$case[0..3]) -eq $case[4]) 'Population limits'
}
foreach ($case in @(@(-100,0),@(0,0),@(1,0),@(900,200),@(675000,150000),@(675005,150000),@([int]::MaxValue,150000))) {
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
    TestFamily $true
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
# Test native culture pools with an empty Clan.All in this PowerShell process only.
$textType=[TaleWorlds.Localization.TextObject]
$originName=$textType::new('{=testOrigin}Pravend')
$gameRoot=if ($env:BANNERLORD_GAME_DIR) { $env:BANNERLORD_GAME_DIR } else { 'D:/Steam/steamapps/common/Mount & Blade II Bannerlord' }
[xml]$cultures=Get-Content (Join-Path $gameRoot 'Modules/SandBoxCore/ModuleData/spcultures.xml') -Raw

$generateName=(T Services.ClanSplitPlanner).GetMethod('GenerateUniqueName',$static)
function InvokeNameCheck($sequence,$used,[bool]$west,[int]$expected=1,[bool]$exhausted=$false,[bool]$castle=$false) {
    $counter=@{calls=0}
    $next=[Func[TaleWorlds.Localization.TextObject]]{
        $counter.calls++
        return $sequence[[Math]::Min($counter.calls-1,$sequence.Length-1)]
    }.GetNewClosure()
    $arguments=@($next,$originName,$west,$castle,[TaleWorlds.Localization.TextObject[]]$used,$null)
    $chosen=$generateName.Invoke($null,$arguments)
    Assert ($counter.calls -eq $expected) "Expected $expected calls, got $($counter.calls)"
    if ($exhausted) {
        Assert ($null -eq $chosen -and $arguments[5] -eq 'ClanNameExhausted') 'Exhaustion must stop planning'
    } else {
        Assert ($null -ne $chosen -and $null -eq $arguments[5]) 'Valid name rejected'
    }
    return $chosen
}
$campaignType=[TaleWorlds.CampaignSystem.Campaign]
$currentField=$campaignType.GetField('<Current>k__BackingField',$static)
Assert ($null -eq $currentField.GetValue($null)) 'Requires isolated test process'
function NewFixture([type]$type) { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($type) }
$campaign=NewFixture $campaignType
$manager=NewFixture ([TaleWorlds.CampaignSystem.CampaignObjectManager])
$manager.GetType().GetField('_clans',$instance).SetValue($manager,[TaleWorlds.Library.MBList[TaleWorlds.CampaignSystem.Clan]]::new())
$campaignType.GetField('<CampaignObjectManager>k__BackingField',$instance).SetValue($campaign,$manager)
$originSite=NewFixture ([TaleWorlds.CampaignSystem.Settlements.Settlement])
$originSite.GetType().GetProperty('Party').SetValue($originSite,(NewFixture ([TaleWorlds.CampaignSystem.Party.PartyBase])))
$originSite.GetType().GetField('_name',$instance).SetValue($originSite,$originName)
try {
    $currentField.SetValue($null,$campaign)
    $generator=[TaleWorlds.CampaignSystem.NameGenerator]::new()
    foreach ($pool in $cultures.SelectNodes('//clan_names')) {
        $culture=NewFixture ([TaleWorlds.CampaignSystem.CultureObject])
        $culture.GetType().GetProperty('StringId').SetValue($culture,$pool.ParentNode.id)
        $list=[TaleWorlds.Library.MBList[TaleWorlds.Localization.TextObject]]::new()
        foreach ($row in $pool.SelectNodes('name')) { $list.Add($textType::new($row.name)) }
        $culture.GetType().GetField('_clanNameList',$instance).SetValue($culture,$list)
        $candidate=$generator.GenerateClanName($culture,$originSite)
        $isWest=$culture.StringId -eq 'vlandia'
        $originalDisplay=$candidate.ToString()
        $result=InvokeNameCheck @($candidate) @() $isWest -castle $true
        Assert ($result.ToString() -eq $originalDisplay) 'Unchanged culture name expected'
        Assert ([object]::ReferenceEquals($candidate,$result)) 'Native TextObject lost'
        Assert ($result.ToString() -notmatch '[{}]' -and $result.ToString().Trim().Length -gt 0) 'Incomplete culture name'
        if ($isWest) {
            Assert ($result.ToString() -eq 'dey Pravend') 'Missing origin'
            $western=$result
            $savedOrigin=$originName
            foreach ($case in @(
                @('塔利维尔堡',$true,'塔利维尔'),
                @('萨哥特',$true,'萨哥特'),
                @('某某堡',$false,'某某堡'),
                @('堡中堡堡',$true,'堡中堡')
            )) {
                $originName=$textType::new($case[0])
                $originSite.GetType().GetField('_name',$instance).SetValue($originSite,$originName)
                $native=$generator.GenerateClanName($culture,$originSite)
                $named=InvokeNameCheck @($native) @() $true -castle $case[1]
                Assert ($named.ToString() -ceq ('dey '+$case[2])) "Native display: $named"
                Assert ($named.Attributes['ORIGIN_SETTLEMENT'].ToString() -ceq $case[2]) 'Incorrect origin binding'
                $cn=$textType::new('戴·{ORIGIN_SETTLEMENT}').SetTextVariable('ORIGIN_SETTLEMENT',$originName)
                $localized=InvokeNameCheck @($cn) @() $true -castle $case[1]
                Assert ($localized.ToString() -ceq ('戴·'+$case[2])) "Chinese display: $localized"
                Assert ($originSite.Name.ToString() -ceq $case[0] -and [object]::ReferenceEquals($originSite.Name,$originName)) 'Settlement changed'
                "PASS $($case[0]) castle=$($case[1]) -> $localized"
            }
            $originName=$textType::new('塔利维尔堡')
            $taken=$textType::new('戴·塔利维尔')
            $duplicate=$textType::new('戴·{ORIGIN_SETTLEMENT}').SetTextVariable('ORIGIN_SETTLEMENT',$originName)
            $alternate=$textType::new('另一支·{ORIGIN_SETTLEMENT}')
            $retry=InvokeNameCheck @($duplicate,$alternate) @($taken) $true 2 $false $true
            Assert ($retry.ToString() -ceq '另一支·塔利维尔') 'Duplicate check must follow rebinding'
            $null=InvokeNameCheck @($duplicate) @($taken) $true 20 $true $true
            $null=InvokeNameCheck @($textType::new('戴·{ORIGIN_SETTLEMENT}{UNKNOWN}')) @() $true 20 $true $true
            $originName=$savedOrigin
            $originSite.GetType().GetField('_name',$instance).SetValue($originSite,$originName)
        }
        "PASS native clan name: $($culture.StringId) $result"
    }
} finally { $currentField.SetValue($null,$null) }
$missing=$textType::new($western.Value)
$other=$textType::new($western.Value).SetTextVariable('ORIGIN_SETTLEMENT',$textType::new('{=otherSite}Sargot'))
$null=InvokeNameCheck @($missing) @($other) $true
$null=InvokeNameCheck @($western) @($western) $true 20 $true
$null=InvokeNameCheck @($textType::new("戴·")) @() $true 20 $true
$existing=$textType::new('{=taken}Existing')
$fresh=$textType::new('{=fresh}New')
$null=InvokeNameCheck @($null,$textType::new(' '),$textType::new('Prefix {UNKNOWN}'),$textType::new('{=taken}Other'),$textType::new('{=different}Existing'),$fresh) @($existing) $false 6
$null=InvokeNameCheck ((@($existing)*19)+@($fresh)) @($existing) $false 20
'PASS missing bindings, distinct origins, token/display duplicates, last attempt and exhaustion'

# A has 4 adults of 8, B has 2 of 5, and the seven remaining adults have no descendants.
$nodes=[Array]::CreateInstance($relative,20)
foreach ($i in 0..19) {
    $nodes[$i]=[Activator]::CreateInstance($relative,$true)
    SetFact $i Id ('r{0:D2}' -f $i)
    SetFact $i Member $true
    SetFact $i Adult ($i -notin 4,5,6,7,10,11,12)
    SetFact $i Founder $true
}
foreach ($i in 1..7) { (ReadFact $nodes[$i] Parents).Add($nodes[0]) }
foreach ($i in 9..12) { (ReadFact $nodes[$i] Parents).Add($nodes[8]) }
$firstBlock=(T Services.ClanSplitPlanner).GetMethod('FirstBlock',$static)
function AssertRanking([int]$root,[int]$blocked=-1) {
    $params=@($nodes,$null,$null)
    $winner=$model.GetMethod('Evaluate',$static).Invoke($null,$params)
    Assert ((ReadFact $winner Root) -eq $nodes[$root]) "Wrong structural winner, expected $root"
    $conflict=$firstBlock.Invoke($null,@($winner))
    if ($blocked -lt 0) { Assert ($null -eq $conflict) 'Unexpected wait' }
    else {
        Assert ($conflict -eq $nodes[$blocked]) 'Planner selected a fallback or wrong blocker'
        Assert ((ReadFact $conflict Block) -eq (ReadFact $nodes[$blocked] Block)) 'Wrong reason'
        Assert ((Next 100 13 2) -eq 100) 'Blocked tendency'
    }
}
AssertRanking 0
foreach ($reason in 'MemberPrisoner','MemberBattle','ConflictingTravel') {
    SetFact 0 Block $reason
    AssertRanking 0 0
}
SetFact 2 Block 'MemberBattle'
AssertRanking 0 0
SetFact 8 Block 'MemberPrisoner'
AssertRanking 0 0
SetFact 0 Block $null
AssertRanking 0 2
SetFact 2 Block $null
AssertRanking 0
SetFact 8 Block $null
foreach ($i in 1..3) { SetFact $i Adult $false }
AssertRanking 8
foreach ($i in 1..3) { SetFact $i Adult $true }
SetFact 0 Protected $true
AssertRanking 8
SetFact 0 Protected $false
(ReadFact $nodes[4] Parents).Add($nodes[19])
AssertRanking 8
[void](ReadFact $nodes[4] Parents).Remove($nodes[19])
foreach ($i in 0..3) { SetFact $i Founder $false }
AssertRanking 8
foreach ($i in 0..3) { SetFact $i Founder $true }
# Equal adult counts, then equal sizes, then reversed ordinal root IDs.
SetFact 10 Adult $true
SetFact 11 Adult $true
SetFact 8 Id 'a'
AssertRanking 0
foreach ($i in 5..7) { (ReadFact $nodes[$i] Parents).Clear() }
AssertRanking 8
SetFact 8 Id 'z'
AssertRanking 0
'PASS 13/20 structural ranking, stable blockers, no fallback, release, population change, closure and tie breaks'

$payment=$model.GetMethod('Payment',$static)
foreach ($invalid in -1,150001) {
    Reject { $payment.Invoke($null,@($invalid,300000)) }
}
foreach ($case in @(@(150000,200000,150000),@(120000,350,350),@(120000,0,0),@(120000,-1,0),@(0,500,0))) {
    Assert ($payment.Invoke($null,$case[0..1]) -eq $case[2]) 'Live payment bounds'
}
$weekly=Get-Content "$module/ClanDevelopment/Behaviors/ClanDevelopmentBehavior.cs" -Raw
Assert ($weekly -match '(?s)ClanSplitPlanner\.Build.*?if \(plan == null\)\s*\{\s*trace\.Wait[^;]+;\s*continue;\s*\}\s*_waiting.Remove\(id\);\s*if \(ClanSplitExecutor.Execute.*?\{\s*_splitTendencies.Remove\(id\);\s*_splitTendencies.Remove\(plan.Id\);') 'Weekly wait/reset control flow'
$plannerSource=Get-Content "$module/ClanDevelopment/Services/ClanSplitPlanner.cs" -Raw
Assert (([regex]::Matches($plannerSource,'ClanSplitSelectionModel\.Evaluate\(')).Count -eq 1 -and
    $plannerSource -match '(?s)FirstBlock\(family\).*?reason = blocked.Block;\s*return null;.*?ChooseLand') 'No alternative after veto'
'PASS payment validation, reduced balance, weekly wait and success-only reset source checks'
# The existing household counter must also deduplicate structurally eligible groups.
$eligibleGroup=[Array]::CreateInstance($relative,3)
[Array]::Copy($nodes,$eligibleGroup,3)
foreach ($rootIndex in 0,1) {
    [void]$traceCandidate.Invoke($trace,@($null,$nodes[$rootIndex],$eligibleGroup,'Eligible',$nodes[0]))
}
Assert ($counts['Eligible'] -eq 1) 'Repeated eligible member set'
$executorSource=Get-Content "$module/ClanDevelopment/Services/ClanSplitExecutor.cs" -Raw
Assert ($executorSource -match '(?s)Payment\(p.Gold, before\).*?Clan\.CreateClan.*?before = p.Payer.Gold;.*?Payment\(p.Gold, before\).*?if \(amount > 0\) GiveGoldAction.ApplyBetweenCharacters.*?before - p.Payer.Gold != amount \|\| p.Founder.Gold - personal != amount') 'Payment order and balance checks'
foreach ($entry in [regex]::Matches($diagnostics,'\{=(MP_ClanDevelopment_[^}]+)\}([^"\r\n]+)')) {
    $row=$xml.base.strings.string | Where-Object id -eq $entry.Groups[1].Value
    $expectedTokens=[regex]::Matches($entry.Groups[2].Value,'\{[A-Z_]+\}').Value | Sort-Object
    $actualTokens=[regex]::Matches($row.text,'\{[A-Z_]+\}').Value | Sort-Object
    Assert (($expectedTokens -join ',') -eq ($actualTokens -join ',')) "Placeholder counts: $($row.id)"
}
'PASS eligible household deduplication, payment source order and localization counts'
