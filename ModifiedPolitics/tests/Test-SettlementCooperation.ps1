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
Assert-Near ($share.Invoke($power, [object[]]@($clans[0], $null))) (50 * 4000 / 12500 + 30 * 2000 / 7000 + 10 * 6 / 24)
Assert-Near ($relative.Invoke($power, [object[]]@($clans[0], $clans[1]))) ((50 * 4000 / 13500 + 30 * 2000 / 7000 + 10 * 6 / 24) / 15)
Assert-Near ($relative.Invoke($power, [object[]]@($clans[1], $clans[1]))) ((50 * 6000 / 13500 + 30 * 3000 / 7000 + 10 * 8 / 24) / 15)
$emptyEconomy = [Activator]::CreateInstance($dictionaryType)
$emptyEconomy.Add($clans[0], $rowCtor.Invoke([object[]]@([double]0, [double]0, [int]1, [int]0)))
$emptyEconomy.Add($clans[1], $rowCtor.Invoke([object[]]@([double]0, [double]0, [int]3, [int]1)))
$power = $powerType.GetConstructors($instance)[0].Invoke([object[]]@($emptyEconomy, [double]1000))
Assert-Near ($relative.Invoke($power, [object[]]@($clans[0], $null))) 0.5
Assert-Near ($relative.Invoke($power, [object[]]@($clans[1], $null))) 1.5
Assert-Near ($relative.Invoke($power, [object[]]@($clans[0], $clans[1]))) (2.5 / 30)
$projectedAdults=$powerType.GetMethod('ProjectedAdultsPerFief',$instance)
$kingdomAdults=$powerType.GetMethod('KingdomProjectedAdultsPerFief',$instance)
$relativeCapacity=$powerType.GetMethod('RelativeCapacity',$static)
$satType=$assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementFiefSaturation',$true)
$satModel=$assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementFiefSaturationModel',$true)
$evaluate=$satModel.GetMethod('Evaluate',$static)
Assert-Near ($projectedAdults.Invoke($power,[object[]]@($clans[0]))) 1
Assert-Near ($kingdomAdults.Invoke($power,@())) 2
Assert-Near (Read-Property $power CurrentFiefsPerAdult) 0.25
Assert-Near ($relativeCapacity.Invoke($null,[object[]]@([double]1,[double]2))) 0.5
$small=$evaluate.Invoke($null,[object[]]@($power,$clans[0]))
$large=$evaluate.Invoke($null,[object[]]@($power,$clans[1]))
Assert-Near (Read-Property $small Count) -6
Assert-Near (Read-Property $small Value) -8
Assert-Near (Read-Property $large Count) -3
Assert-Near (Read-Property $large Value) (-8.0/3)
$zero=$powerType.GetConstructors($instance)[0].Invoke([object[]]@($emptyEconomy, [double]0))
Assert-Near (Read-Property ($evaluate.Invoke($null,[object[]]@($zero,$clans[1]))) Value) 0
$wealth = [Activator]::CreateInstance($dictionaryType)
$fromInputs = $rowType.GetMethod('FromInputs', $static)
foreach ($i in 0,1) {
    $wealth.Add($clans[$i], $fromInputs.Invoke($null, [object[]]@([double]0,[double]0,0,0,[int](100 * ($i+1) * ($i+1)),[double]0)))
}
$funds = $powerType.GetConstructors($instance)[0].Invoke([object[]]@($wealth,[double]1000))
Assert-Near ($share.Invoke($funds, [object[]]@($clans[0], $null))) (10/3)
Assert-Near ($relative.Invoke($funds, [object[]]@($clans[1], $null))) (4/3)
Assert-Near ($share.Invoke($funds, [object[]]@($clans[0], $clans[0]))) (50 + 10/3)
'PASS political power and projected count/value saturation'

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
$model = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementCooperationModel',$true)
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
$viability=$assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementVoteViabilityModel',$true)
function Check-Projection($round,$totals,$votes,$rank,$gap,$limit,$allowed){
    $table=$viability.GetConstructors($instance)[0].Invoke([object[]]@([int]$round,[int[]]$totals))
    $result=$viability.GetMethod('Project',$instance).Invoke($table,[object[]]@([int]$votes))
    Equal (Read-Property $result Rank) $rank
    Equal (Read-Property $result Gap) $gap
    Equal (Read-Property $result Limit) $limit
    Equal (Read-Property $result Allowed) $allowed
}
Check-Projection 3 @(2,2,2,0) 1 2 1 2 $true
Check-Projection 1 @(8,8,7,6,5) 4 5 4 -1 $false
Check-Projection 3 @(20,19,18,17) 16 5 4 -1 $false
Check-Projection 1 @(10,11,9,8) 8 4 3 3 $true
Check-Projection 2 @(10,11,9,8) 8 4 3 2 $false
Check-Projection 2 @(6,7,7,0) 4 3 3 3 $true
Check-Projection 3 @(6,7,7,0) 4 3 3 2 $false
Check-Projection 3 @(8,0) 5 2 3 3 $true
Check-Projection 3 @(9,0) 5 2 4 3 $false
Check-Projection 3 @(8,4) 8 1 0 0 $true
Check-Projection 3 @(0) 0 1 0 0 $false
'PASS dense ranks, projected gaps, round limits, and no automatic immunity at four votes'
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
$script:stock=1000.0;$script:protectedClan=$null
$script:preferred=$null
$script:bonus=0.0
$script:neutral=[Activator]::CreateInstance($satType)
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
    $saturation=[System.Management.Automation.LanguagePrimitives]::ConvertTo({
        param($candidate)
        if([object]::ReferenceEquals($candidate,$script:preferred)){
            $satType.GetConstructors($instance)[0].Invoke([object[]]@([double]$script:bonus,[double]0))
        }else{$script:neutral}
    },$voterCtor.GetParameters()[8].ParameterType)
    $protected=[object]::ReferenceEquals($clan,$script:protectedClan) -or $clan.StringId.StartsWith('LClaim')
    $voterCtor.Invoke([object[]]@([double]$script:stock,0,0,0,0,0,$threatDelegate,$quote,$saturation,$protected))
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
Equal (Read-Property $one Rounds).Count 3
Equal (Read-Property $one Decisions).Count 6
Equal ($script:bounds -join ',') '2,2,2'
function Ballot($result,$clan){
    (Read-Property $result Votes) | Where-Object {[object]::ReferenceEquals((Read-Property $_ Voter),$clan)}
}
function Canonical($result){
    @((Read-Property $result Votes) | ForEach-Object {
        (Read-Property $_ Voter).StringId + '/' + (Read-Property $_ Target).StringId + '/' + (Read-Property $_ VoteWeight)
    }) -join ','
}
$two=Simulate @($x,$y) @($b,$a) $seeds
Equal (Canonical $one) (Canonical $two)
Equal (Read-Property $seeds[2] VoteWeight) 0
foreach($round in (Read-Property $one Rounds)){
    Equal (Read-Property $round Order).Count 2
    Equal @((Read-Property $round Order)|ForEach-Object {$_.StringId}|Sort-Object -Unique).Count 2
}
# Four affordable votes raise B from one to five against eight, enough to earn X's support.
$step=(Read-Property $one Decisions)[0]
Equal (Read-Property (Read-Property $step Projection) Votes) 5
Assert-Near (Read-Property $step Benefit) 94
Equal (Read-Property (Ballot $one $x) Target) $b
# Failure of the projection gate is absolute even with high political benefit.
$blocked=Simulate @($x) @($a,$b) (Votes @((Vote $a $a 4 150),(Vote $king $a 4 150),(Vote $z $a 2 60),(Vote $b $b 1 20),(Vote $x $null 0 0)))
Equal (Read-Property (Ballot $blocked $x) VoteWeight) 0
Equal (Read-Property (Read-Property $blocked Decisions)[0] Rejected) 1
# A stable first round cannot terminate the election before the stricter second round.
$turn=Simulate @($a) @($a,$b) (Votes @((Vote $a $a 1 20),(Vote $b $b 4 150)))
$steps=Read-Property $turn Decisions
Equal (Read-Property $steps[0] Reason) 'RetainClaim'
Equal (Read-Property $steps[1] Reason) 'WithdrawClaim/NoViableSupport'
Equal (Read-Property $steps[2] Self) $null
Equal (Read-Property $turn RemainingCandidates) $b
Equal (Read-Property (Ballot $turn $a) Influence) 0
Assert-Near (Read-Property $steps[1] MaxThreat) 0
# Initial personal votes are preserved when outside support closes the gap.
$contest=Simulate @($a) @($a,$b) (Votes @((Vote $a $a 1 20),(Vote $x $a 4 150),(Vote $b $b 4 150),(Vote $king $b 4 150)))
Equal (Read-Property (Ballot $contest $a) Target) $a
Equal (Read-Property (Ballot $contest $a) VoteWeight) 1
Equal (Read-Property (Read-Property (Read-Property $contest Decisions)[2] Self) Votes) 5
# A withdrawn clan can immediately switch to a rival but cannot re-enter later.
$switch=Simulate @($b) @($a,$b,$y) (Votes @((Vote $a $a 4 150),(Vote $b $b 1 20),(Vote $y $y 3 100)))
Equal (Read-Property (Ballot $switch $b) Target) $y
Equal ((Read-Property $switch RemainingCandidates) -contains $b) $false
Equal (Read-Property (Read-Property $switch Decisions)[0] Reason) 'WithdrawClaim/CooperationSupport'
Equal (Read-Property (Read-Property $switch Decisions)[2] Self) $null
# Revoked support is removed before the next turn. The departed threat cannot fuel a vote.
$exitRun=Simulate @($a,$x) @($a,$b) (Votes @((Vote $a $a 1 20),(Vote $x $a 1 20),(Vote $b $b 4 150),(Vote $king $b 4 150)))
Equal (Read-Property (Read-Property $exitRun Decisions)[0] Revoked) $x
Equal (Read-Property (Read-Property (Read-Property $exitRun Decisions)[1] OldVote) VoteWeight) 0
Equal (Read-Property (Ballot $exitRun $x) Influence) 0
Equal ((Read-Property (Read-Property $exitRun Rounds)[0] After) -join ',') '0,8'
# B has 2 against 4 and 3. On round three the gap limit shrinks and X must pick again.
$script:stock=100
$late=Simulate @($b,$x) @($a,$b,$y) (Votes @((Vote $a $a 4 150),(Vote $b $b 1 20),(Vote $x $b 1 20),(Vote $y $y 3 100)))
$rounds=Read-Property $late Rounds
Equal ((Read-Property $rounds[0] After) -join ',') '4,2,3'
Equal ((Read-Property $rounds[1] After) -join ',') '4,2,3'
Equal ((Read-Property $rounds[2] After) -join ',') '4,0,5'
Equal (Read-Property (Read-Property $late Decisions)[4] Revoked) $x
Equal (Read-Property (Ballot $late $x) Target) $y
Equal (Read-Property (Ballot $late $b) Target) $y
# Use the actual resolution validator so a stale target or double-counted investment fails the test.
$resolution=$assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementResolutionModel',$true)
$active=$late.GetType().GetProperty('RemainingCandidates',$instance).GetValue($late)
$ballots=$late.GetType().GetProperty('Votes',$instance).GetValue($late)
$ledger=$resolution.GetMethod('ValidateVotes',$static).Invoke($null,[object[]]@([TaleWorlds.CampaignSystem.Clan[]]@($a,$b,$x,$y),$active,$active,$ballots))
Equal $ledger.Item1.Count 2
Equal $ledger.Item1[$a] 150
Equal $ledger.Item1[$y] 140
Equal $ledger.Item2.Count 4
$script:stock=1000
# Both zero and paid landless claims are protected even if far behind.
$script:protectedClan=$b
foreach($weight in 0,1){
    $landless=Simulate @($b) @($a,$b) (Votes @((Vote $a $a 4 150),(Vote $king $a 4 150),(Vote $b $b $weight ($weight*20))))
    Equal ((Read-Property $landless RemainingCandidates) -contains $b) $true
    Equal (Read-Property (Ballot $landless $b) VoteWeight) $weight
    Equal (Read-Property (Read-Property $landless Decisions)[2] Reason) 'LandlessClaim'
}
$script:protectedClan=$null
$empty=Simulate @($x) @() (Votes @((Vote $x $null 0 0)))
Equal (Read-Property $empty Reason) 'NoClaimants'
$fixed=Simulate @() @($a) (Votes @((Vote $a $null 0 0),(Vote $king $a 4 150)))
Equal (Read-Property $fixed Reason) 'NoAdjustableVoters'
Reject {Simulate @($x) @($a) (Votes @((Vote $x $a 4 150),(Vote $x $a 4 150)))}
Reject {Simulate @($x,$x) @($a) (Votes @((Vote $x $null 0 0)))}
Reject {Simulate @($x) @($a) (Votes @((Vote $x $b 4 150)))}

# Reuse real shuffle seam and verify exclusive bounds.
$shuffle=$model.GetMethod('Shuffle',$static);$script:bounds.Clear()
$order=[TaleWorlds.CampaignSystem.Clan[]]@($x,$y,$z)
[void]$shuffle.Invoke($null,[object[]]@($order,$next))
Equal ($script:bounds -join ',') '3,2'
'PASS three rounds, support projection, fixed votes, withdrawal, revocation, and protected landless claims'
# Threshold compares two viable strategies with the same tier and identical political benefit.
$script:stock=100
$script:preferred=$y
foreach($boundary in @(@(0.999,$b),@(1.0,$y))){
    $script:bonus=$boundary[0]
    $actual=Simulate @($x) @($a,$b,$y) (Votes @((Vote $a $a 1 20),(Vote $b $b 1 20),(Vote $y $y 1 20),(Vote $x $b 1 20)))
    Equal (Read-Property (Ballot $actual $x) Target) $boundary[1]
}
$script:preferred=$null
'PASS actual-turn 0.999/1 switching threshold and saturation tie break'
# Larger pure fixture: two fixed voters, eight zero-vote applicants and 120 ordinary non-applicants.
$largeCandidates=[TaleWorlds.CampaignSystem.Clan[]]@($a,$b)+@(foreach($i in 0..7){$clan=New-Clan;$clan.StringId="LClaim$i";$clan})
$largeOrdinary=[TaleWorlds.CampaignSystem.Clan[]]@($largeCandidates[2..9])+@(foreach($i in 0..119){$clan=New-Clan;$clan.StringId="LVoter$i";$clan})
$largeSeed=Votes @((Vote $a $a 4 150),(Vote $b $b 1 20);foreach($clan in $largeOrdinary){Vote $clan $null 0 0})
$script:inputs=0;$script:quotes=0;$script:threats=0;$script:stock=1000
$large=Simulate $largeOrdinary $largeCandidates $largeSeed
Equal (Read-Property $large Votes).Count 130
Equal $script:inputs 128;Equal $script:quotes 512;Equal $script:threats 1280
Equal (Read-Property $large Reason) 'ThreeRounds'
Equal (Read-Property $large Rounds).Count 3
Equal (Read-Property $large Decisions).Count 384
Equal (Read-Property $large RemainingCandidates).Count 10
'PASS 130-clan / 10-candidate production solver fixture: quotes and threats captured once, one final ballot per voter'
