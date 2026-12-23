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
    $rows.Add($clans[$i], $rowCtor.Invoke([object[]]@([double]$economy[$i], [double]$influence[$i], $adults[$i], [int]($i+1))))
}
$power = $powerType.GetConstructors($instance)[0].Invoke([object[]]@($rows, [double]1000))
$share = $powerType.GetMethod('Share', $instance)
$relative = $powerType.GetMethod('Relative', $instance)
Assert-Near ($share.Invoke($power, [object[]]@($clans[0], $null))) 30.271429
Assert-Near ($relative.Invoke($power, [object[]]@($clans[0], $clans[1]))) 1.730952
Assert-Near ($relative.Invoke($power, [object[]]@($clans[1], $clans[1]))) 2.571429
$emptyEconomy = [Activator]::CreateInstance($dictionaryType)
$emptyEconomy.Add($clans[0], $rowCtor.Invoke([object[]]@([double]0, [double]0, [int]1, [int]0)))
$emptyEconomy.Add($clans[1], $rowCtor.Invoke([object[]]@([double]0, [double]0, [int]3, [int]1)))
$power = $powerType.GetConstructors($instance)[0].Invoke([object[]]@($emptyEconomy, [double]1000))
Assert-Near ($relative.Invoke($power, [object[]]@($clans[0], $null))) 0.5
Assert-Near ($relative.Invoke($power, [object[]]@($clans[1], $null))) 1.5
Assert-Near ($relative.Invoke($power, [object[]]@($clans[0], $clans[1]))) (2.5 / 35)
$projectedAdults=$powerType.GetMethod('ProjectedAdultsPerFief',$instance)
$kingdomAdults=$powerType.GetMethod('KingdomProjectedAdultsPerFief',$instance)
$relativeCapacity=$powerType.GetMethod('RelativeCapacity',$static)
$capacityAdjustment=$powerType.GetMethod('CooperationCapacityAdjustment',$static)
Assert-Near ($projectedAdults.Invoke($power,[object[]]@($clans[0]))) 1
Assert-Near ($kingdomAdults.Invoke($power,@())) 2
Assert-Near (Read-Property $power CurrentFiefsPerAdult) 0.25
Assert-Near ($relativeCapacity.Invoke($null,[object[]]@([double]1,[double]2))) 0.5
Assert-Near ($capacityAdjustment.Invoke($null,[object[]]@([double]0.5))) -10
Assert-Near ($capacityAdjustment.Invoke($null,[object[]]@([double]2))) 20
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

# The old single-pass prior-weight fixtures are superseded by real multi-round strategy comparisons.
$model = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementCooperationVoteModel',$true)
$run = $model.GetMethods($static).Where({$_.Name -eq 'Run' -and $_.GetParameters().Count -eq 5})[0]
function Equal($actual,$expected){ if($actual -ne $expected){throw "Expected $expected, got $actual"} }
function Reject([scriptblock]$action){$failed=$false;try{& $action | Out-Null}catch{$failed=$true};Equal $failed $true}
$newRelation=$cooperation.GetMethod('SettlementCooperationRelationFactor',$static)
foreach($case in @(@(-100,1.5),@(-80,1.421875),@(-60,1.25),@(-20,1),@(0,1),@(20,1),@(60,0.75),@(80,0.578125),@(100,0.5))){
    Assert-Near ($newRelation.Invoke($null,[object[]]@([int]$case[0]))) $case[1]
}
$limit=$model.GetMethod('InvestmentLimit',$static)
foreach($case in @(@(100,29.999,1,11.9996),@(100,30,1,20),@(100,150,1,20),@(100,150,1.4,21),@(500,100,1,75),
    @(1000,5,1,20),@(1000,15,1,60),@(1000,25,1,100),@(1000,37.499,1,149.996),@(1000,37.5,1,150))){
    Assert-Near ($limit.Invoke($null,[object[]]@([double]$case[0],[double]$case[1],[double]$case[2]))) $case[3]
}
foreach($bad in @(@(-1,30,1),@(100,-1,1),@(100,30,-1),@([double]::NaN,30,1),@(100,[double]::PositiveInfinity,1))){
    Reject {$limit.Invoke($null,[object[]]@([double]$bad[0],[double]$bad[1],[double]$bad[2]))}
}
$competitive=$model.GetMethod('Competitiveness',$static)
Assert-Near ($competitive.Invoke($null,[object[]]@(0,1,0,$false))) 1
Assert-Near ($competitive.Invoke($null,[object[]]@(2,2,8,$false))) 0.25
Assert-Near ($competitive.Invoke($null,[object[]]@(2,2,8,$true))) 0.5
$pay=$model.GetMethod('PayableTier',$static)
foreach($case in @(@(1,14,1,14),@(1,13.999,0,0),@(4,105,4,105),@(4,104,3,70),@(3,80,3,70))){
    $result=$pay.Invoke($null,[object[]]@([int]$case[0],[double]$case[1],[Func[int,int]]{param($w) @(0,14,42,70,105)[$w]}))
    Equal $result.Item1 $case[2];Equal $result.Item2 $case[3]
}
$badQuote=[Func[int,int]]{param($w) @(0,16,0,101,0)[$w]}
$result=$pay.Invoke($null,[object[]]@(4,[double]100,$badQuote))
Equal $result.Item1 1; Equal $result.Item2 16; Equal $result.Item3 $true
$quoteNever=[Func[int,int]]{throw 'Zero tier queried price'}
Equal ($pay.Invoke($null,[object[]]@(0,[double]0,$quoteNever))).Item1 0
$nogoras=@(@(3339.7534,7.3836,1.1),@(7725.3765,4.0814,0.9),@(5264.0566,6.2812,0.9))
foreach($case in $nogoras){Assert-Near ($limit.Invoke($null,[object[]]@([double]$case[0],[double]$case[1],[double]$case[2]))) ($case[0]*$case[1]/250*$case[2])}
'PASS isolated cooperation relation factor, preserved royal factor, nominal/floor/quote boundaries and historical budget regression'

foreach($i in 0..5){$clans[$i].StringId="C$i"}
$a,$b,$x,$y,$z,$king=$clans
$voteType=Get-DomainType ClanVote
$voteCtor=$voteType.GetConstructors($instance)[0]
function Vote($voter,$target,$weight,$cost){$voteCtor.Invoke([object[]]@($voter,$target,$cost,$weight,$null))}
function Votes($items){$array=[Array]::CreateInstance($voteType,$items.Count);for($i=0;$i -lt $items.Count;$i++){$array[$i]=$items[$i]};return ,$array}
$voterCtor=(Get-DomainType CooperationVoter).GetConstructors($instance)[0]
$threatCtor=(Get-DomainType CooperationThreat).GetConstructors($instance)[0]
$script:inputs=0;$script:quotes=0;$script:threats=0
$script:stock=1000.0;$script:claimWillingness=0.0
$provider=[System.Management.Automation.LanguagePrimitives]::ConvertTo({
    param($clan)
    $script:inputs++
    $threatDelegate=[System.Management.Automation.LanguagePrimitives]::ConvertTo({
        param($candidate)
        $script:threats++
        $candidatePower=if([object]::ReferenceEquals($candidate,$a)){5.0}else{0.0}
        $threatCtor.Invoke([object[]]@([double]0,[double]$candidatePower,0,[double]1))
    },$voterCtor.GetParameters()[6].ParameterType)
    $quote=[Func[int,int]]{param($w) $script:quotes++;@(0,20,60,100,150)[$w]}
    $capacity=[System.Management.Automation.LanguagePrimitives]::ConvertTo({param($candidate) 0.0},$voterCtor.GetParameters()[8].ParameterType)
    $voterCtor.Invoke([object[]]@([double]$script:stock,0,0,0,0,0,$threatDelegate,$quote,$capacity,[double]$script:claimWillingness))
},$run.GetParameters()[3].ParameterType)
$script:bounds=[Collections.Generic.List[int]]::new()
$next=[Func[int,int]]{param($n) $script:bounds.Add($n);return $n-1}
function Simulate($ordinary,$candidates,$seed){$run.Invoke($null,[object[]]@([TaleWorlds.CampaignSystem.Clan[]]$ordinary,[TaleWorlds.CampaignSystem.Clan[]]$candidates,$seed,$provider,$next))}
$seeds=Votes @((Vote $a $a 4 150),(Vote $b $b 1 20),(Vote $x $null 0 0),(Vote $y $null 0 0),(Vote $king $a 4 150))
$one=Simulate @($x,$y) @($a,$b) $seeds
Equal (Read-Property $one Votes).Count 5
Equal $script:inputs 2;Equal $script:quotes 8;Equal $script:threats 4
foreach($fixed in $a,$b,$king){
    $original=$seeds | Where-Object { [object]::ReferenceEquals((Read-Property $_ Voter),$fixed) }
    $final=(Read-Property $one Votes) | Where-Object { [object]::ReferenceEquals((Read-Property $_ Voter),$fixed) }
    Equal (Read-Property $final VoteWeight) (Read-Property $original VoteWeight)
}
if((Read-Property $one Rounds).Count -gt 3){throw 'Exceeded three rounds'}
# Same order and input yields identical final individual ballots; input arrays remain unchanged.
$two=Simulate @($x,$y) @($b,$a) $seeds
$state=$model.GetMethod('State',$static)
function Canonical($run){$argsList=[object[]]::new(1);$argsList[0]=$run.GetType().GetProperty("Votes",$instance).GetValue($run);$state.Invoke($null,$argsList)}
Equal (Canonical $one) (Canonical $two)
Equal (Read-Property $seeds[2] VoteWeight) 0
foreach($round in (Read-Property $one Rounds)){
    Equal (Read-Property $round Order).Count 2
    Equal @((Read-Property $round Order)|ForEach-Object {$_.StringId}|Sort-Object -Unique).Count 2
}
# An applicant can abandon its own claim, yet remains in the immutable candidate set.
$script:claimWillingness=0
$turn=Simulate @($a) @($a,$b) (Votes @((Vote $a $a 4 150),(Vote $b $b 4 150)))
$final=(Read-Property $turn Votes)|Where-Object{[object]::ReferenceEquals((Read-Property $_ Voter),$a)}
Equal (Read-Property $final Target) $b
# Single candidate with high self benefit keeps its original self budget despite abundant influence.
$script:claimWillingness=200
# Two votes against four: linear self utility is 98.8, ahead of switching to the leader.
$contest=Simulate @($a) @($a,$b) (Votes @((Vote $a $a 2 60),(Vote $b $b 4 150)))
$own=(Read-Property $contest Votes) | Where-Object { [object]::ReferenceEquals((Read-Property $_ Voter),$a) }
Equal ([object]::ReferenceEquals((Read-Property $own Target),$a)) $true
Assert-Near ([Math]::Round((Read-Property $own CooperationScore),3)) 98.8
$self=Simulate @($a) @($a) (Votes @((Vote $a $a 1 20)))
Equal (Read-Property (Read-Property $self Votes)[0] VoteWeight) 1
Equal (Read-Property $self Reason) 'NoChanges'
# With zero self benefit even a prior positive ballot must withdraw without hysteresis protection.
$script:claimWillingness=0
$withdraw=Simulate @($a) @($a) (Votes @((Vote $a $a 4 150)))
Equal (Read-Property (Read-Property $withdraw Votes)[0] VoteWeight) 0
Equal (Read-Property (Read-Property $withdraw Votes)[0] Target) $null
$empty=Simulate @($x) @() (Votes @((Vote $x $null 0 0)))
Equal (Read-Property $empty Reason) 'NoClaimants'
$fixed=Simulate @() @($a) (Votes @((Vote $a $null 0 0),(Vote $king $a 4 150)))
Equal (Read-Property $fixed Reason) 'NoAdjustableVoters'
Reject {Simulate @($x) @($a) (Votes @((Vote $x $a 4 150),(Vote $x $a 4 150)))}
Reject {Simulate @($x,$x) @($a) (Votes @((Vote $x $null 0 0)))}
Reject {Simulate @($x) @($a) (Votes @((Vote $x $b 4 150)))}
# Identity is part of cycle detection, not just aggregate counts.
$s1=Votes @((Vote $x $a 1 20),(Vote $y $b 1 20))
$s2=Votes @((Vote $x $b 1 20),(Vote $y $a 1 20))
Equal (($state.Invoke($null,[object[]]@(,$s1))) -eq ($state.Invoke($null,[object[]]@(,$s2)))) $false
# Reuse real shuffle seam and verify exclusive bounds.
$shuffle=$model.GetMethod('Shuffle',$static);$script:bounds.Clear()
$order=[TaleWorlds.CampaignSystem.Clan[]]@($x,$y,$z)
[void]$shuffle.Invoke($null,[object[]]@($order,$next))
Equal ($script:bounds -join ',') '3,2'
'PASS production multi-round seam, frozen caches, fixed votes, applicant switching, withdrawal, one ballot, deterministic order and state identity'
# Turn-level hysteresis boundary: cooperation utility 0.999 keeps abstention, exactly 1 admits a real vote.
$thresholdThreat=[System.Management.Automation.LanguagePrimitives]::ConvertTo({
    param($candidate)
    if([object]::ReferenceEquals($candidate,$a)){$threatCtor.Invoke([object[]]@([double]0,[double]5,0,[double](30.0/94)))}
    else{$threatCtor.Invoke([object[]]@([double]0,[double]0,0,[double]1))}
},$voterCtor.GetParameters()[6].ParameterType)
$thresholdProvider=[System.Management.Automation.LanguagePrimitives]::ConvertTo({
    param($voter)
    $capacity=[System.Management.Automation.LanguagePrimitives]::ConvertTo({param($candidate) 0.0},$voterCtor.GetParameters()[8].ParameterType)
    $voterCtor.Invoke([object[]]@([double]$script:thresholdStock,0,0,0,0,0,$thresholdThreat,
        [Func[int,int]]{param($w)@(0,14,42,70,105)[$w]},$capacity,[double]0))
},$run.GetParameters()[3].ParameterType)
foreach($boundary in @(@((280.0/(1.875-0.999)),0),@(320.0,1))){
    $script:thresholdStock=$boundary[0]
    $seed=Votes @((Vote $a $a 4 150),(Vote $b $null 0 0),(Vote $x $null 0 0))
    $actual=$run.Invoke($null,[object[]]@([TaleWorlds.CampaignSystem.Clan[]]@($x),[TaleWorlds.CampaignSystem.Clan[]]@($a,$b),$seed,$thresholdProvider,$next))
    $final=(Read-Property $actual Votes)|Where-Object{[object]::ReferenceEquals((Read-Property $_ Voter),$x)}
    Equal (Read-Property $final VoteWeight) $boundary[1]
}
'PASS actual-turn 0.999/1 switching threshold and discounted minimum-budget voting'
# Larger pure fixture: two fixed voters, eight zero-vote applicants and 120 ordinary non-applicants.
$largeCandidates=[TaleWorlds.CampaignSystem.Clan[]]@($a,$b)+@(foreach($i in 0..7){$clan=New-Clan;$clan.StringId="LClaim$i";$clan})
$largeOrdinary=[TaleWorlds.CampaignSystem.Clan[]]@($largeCandidates[2..9])+@(foreach($i in 0..119){$clan=New-Clan;$clan.StringId="LVoter$i";$clan})
$largeSeed=Votes @((Vote $a $a 4 150),(Vote $b $b 1 20);foreach($clan in $largeOrdinary){Vote $clan $null 0 0})
$script:inputs=0;$script:quotes=0;$script:threats=0;$script:stock=1000;$script:claimWillingness=0
$large=Simulate $largeOrdinary $largeCandidates $largeSeed
Equal (Read-Property $large Votes).Count 130
Equal $script:inputs 128;Equal $script:quotes 512;Equal $script:threats 1280
Equal (Read-Property $large Reason) 'NoChanges'
if((Read-Property $large Rounds).Count -gt 3){throw 'Large fixture exceeded round cap'}
'PASS 130-clan / 10-candidate production solver fixture: quotes and threats captured once, one final ballot per voter'
