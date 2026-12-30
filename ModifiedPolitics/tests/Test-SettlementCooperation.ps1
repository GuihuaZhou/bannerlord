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
$satModel=$assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementInterestModel',$true)
$evaluate=$satModel.GetMethod('EvaluateSaturation',$static)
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
$limit=$satModel.GetMethod('InvestmentLimit',$static)
foreach($case in @(@(100,29.999,1,11.9996),@(100,30,1,20),@(100,150,1,20),@(100,150,1.4,21),@(500,100,1,75),
    @(1000,5,1,20),@(1000,15,1,60),@(1000,25,1,100),@(1000,37.499,1,149.996),@(1000,37.5,1,150))){
    Assert-Near ($limit.Invoke($null,[object[]]@([double]$case[0],[double]$case[1],[double]$case[2]))) $case[3]
}
foreach($bad in @(@(-1,30,1),@(100,-1,1),@(100,30,-1),@([double]::NaN,30,1),@(100,[double]::PositiveInfinity,1))){
    Reject {$limit.Invoke($null,[object[]]@([double]$bad[0],[double]$bad[1],[double]$bad[2]))}
}
$viability=$assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementCooperationModel+Standings',$true)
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
$pay=$assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementVoteCostModel',$true).GetMethod('PayableTier',$static)
foreach($case in @(@(1,14,1,14),@(1,13.999,0,0),@(4,105,4,105),@(4,104,3,70),@(3,80,3,70))){
    $result=$pay.Invoke($null,[object[]]@([int]$case[0],[double]$case[1],[Func[int,int]]{param($w) @(0,14,42,70,105)[$w]},$null))
    Equal $result.Item1 $case[2];Equal $result.Item2 $case[3]
}
$badQuote=[Func[int,int]]{param($w) @(0,16,0,101,0)[$w]}
$result=$pay.Invoke($null,[object[]]@(4,[double]100,$badQuote,$null))
Equal $result.Item1 1; Equal $result.Item2 16; Equal $result.Item3 $true
$quoteNever=[Func[int,int]]{throw 'Zero tier queried price'}
Equal ($pay.Invoke($null,[object[]]@(0,[double]0,$quoteNever,$null))).Item1 0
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

# Formal councils use the same ClanVote and solver as the independent fixtures above.
$policy = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.CouncilNegotiationModel', $true)
$budget = $policy.GetMethod('Budget',$static)
$utility = $policy.GetMethod('Bonus',$static)
$offer = $policy.GetMethod('Bid',$static)
Equal ($budget.Invoke($null,[object[]]@([double]300,160000))) 40000
Equal ($budget.Invoke($null,[object[]]@([double]300,500000))) 60000
Equal ($budget.Invoke($null,[object[]]@([double]0,500000))) 0
Assert-Near ($utility.Invoke($null,[object[]]@(20000,100000,$false))) 2.5
Assert-Near ($utility.Invoke($null,[object[]]@(20000,100000,$true))) 2.25
Equal ($utility.Invoke($null,[object[]]@([int]::MaxValue,0,$false)) -lt 5) $true
# Even the signature must exclude private utility, a clan handle or an acceptance oracle.
foreach($parameter in $offer.GetParameters()){
    Equal ($parameter.ParameterType -in @([int],[bool])) $true
}
foreach($draw in 0,90,300,2078,9900){
    $amount = $offer.Invoke($null,[object[]]@(2000,40000,3,3900,0,$true,3,$draw))
    Equal ($amount -ge 0 -and $amount -le 2000) $true
}
$due = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Services.CouncilSettlementService',$true).GetMethod('Due',$static)
foreach($row in @(@(0,0,0),@(7,0,3333),@(7,1000,2333),@(7,3333,0),@(14,3333,3334),@(21,6667,3334),@(50,10001,0))){
    Equal ($due.Invoke($null,[object[]]@(10001,$row[1],$row[0],$true))) $row[2]
}
Equal ($due.Invoke($null,[object[]]@(10001,3000,0,$false))) 7001
'PASS public bidding inputs, dual budget, bounded money utility, cumulative arrears and exact final payment'

$slate = [TaleWorlds.CampaignSystem.Clan[]]@($a,$x,$z)
$initial = Votes @((Vote $a $a 4 150),(Vote $b $a 3 100),(Vote $x $x 3 100),
    (Vote $y $x 2 60),(Vote $z $z 4 150),(Vote $king $a 4 150))
$final = Votes @((Vote $a $a 4 150),(Vote $b $a 3 100),(Vote $x $x 3 100),
    (Vote $y $x 2 60),(Vote $z $z 4 150),(Vote $king $z 4 150))
$stable = $policy.GetMethod('Stable',$static)
$leaders = $policy.GetMethod('Leaders',$static)
Equal ($stable.Invoke($null,[object[]]@($slate,$slate,$initial,$final))) $false
Equal ($stable.Invoke($null,[object[]]@($slate,$slate,$final,$final))) $true
$swap = Votes @((Vote $a $z 4 150),(Vote $b $a 3 100),(Vote $x $x 3 100),
    (Vote $y $x 2 60),(Vote $z $z 4 150),(Vote $king $a 4 150))
Equal ($stable.Invoke($null,[object[]]@($slate,$slate,$swap,$final))) $false
Equal ($leaders.Invoke($null,[object[]]@($slate,$initial)))[0] $a
Equal ($leaders.Invoke($null,[object[]]@($slate,$final)))[0] $z
$tied = Votes @((Vote $a $a 4 150),(Vote $b $a 4 150),(Vote $x $x 3 100),
    (Vote $y $x 2 60),(Vote $z $z 4 150),(Vote $king $z 4 150))
$top = $leaders.Invoke($null,[object[]]@($slate,$tied))
Equal $top.Count 2
Equal ($top -contains $x) $false
$meetingType = Get-DomainType FiefCouncil
$meeting = [Activator]::CreateInstance($meetingType,$true)
$meetingType.GetField('Votes',$instance).SetValue($meeting,$final)
$meetingType.GetField('Nominee',$instance).SetValue($meeting,$z)
$carry = $meetingType.GetMethod('KingdomVotes',$instance)
$carried = @($carry.Invoke($meeting,@()) | ForEach-Object {Read-Property $_ VoteWeight})
Equal ($carried -join ',') '0,0,0,0,4,4'
$meetingType.GetField('Withdrawn',$instance).SetValue($meeting,$true)
$carried = @($carry.Invoke($meeting,@()) | ForEach-Object {Read-Property $_ VoteWeight})
Equal ($carried -join ',') '0,0,0,0,0,0'
'PASS 11/5/4 to 7/5/8, tie exclusions, stability by voter, 20 internal votes to 8 kingdom votes to withdrawal'

$nominees = [Collections.Generic.HashSet[TaleWorlds.CampaignSystem.Clan]]::new()
[void]$nominees.Add($a)
$runKingdom = $model.GetMethod('RunKingdom',$static)
$script:preferred = $b
$script:bonus = 20.0
$script:protectedClan = $null
$seedVotes = Votes @((Vote $a $a 1 20),(Vote $x $a 1 20),(Vote $b $b 4 150),(Vote $king $b 4 150),(Vote $y $a 1 20))
$withdrawn = $runKingdom.Invoke($null,[object[]]@(
    [TaleWorlds.CampaignSystem.Clan[]]@($a,$y),[TaleWorlds.CampaignSystem.Clan[]]@($a,$b),$seedVotes,$provider,$next,$nominees,$null))
Equal (Read-Property (Ballot $withdrawn $a) VoteWeight) 0
Equal (Read-Property (Ballot $withdrawn $x) VoteWeight) 0
Equal (Read-Property (Ballot $withdrawn $y) Target) $b
Equal ((Read-Property $withdrawn RemainingCandidates) -contains $a) $false
'PASS withdrawal releases independent supporters only'

# Compare all viable options before restricting the target, including ties in both directions.
$binding = [Collections.Generic.Dictionary[TaleWorlds.CampaignSystem.Clan,TaleWorlds.CampaignSystem.Clan]]::new()
$seedBloc = Votes @((Vote $b $b 4 150),(Vote $z $z 4 150),(Vote $x $null 0 0))
$beforeNeutral=$script:neutral
$script:neutral=$satType.GetConstructors($instance)[0].Invoke([object[]]@([double]12,[double]0))
foreach($case in @(@($b,$b,$b),@($b,$z,$null),@($b,$null,$null),@($z,$null,$null))) {
    $binding[$x]=$case[0]
    $script:preferred=$case[1]
    $r=$runKingdom.Invoke($null,[object[]]@([TaleWorlds.CampaignSystem.Clan[]]@($x),
        [TaleWorlds.CampaignSystem.Clan[]]@($b,$z),$seedBloc,$provider,$next,$null,$binding))
    Equal (Read-Property (Ballot $r $x) Target) $case[2]
}
$script:neutral=$beforeNeutral
$binding[$x]=$a
$script:preferred=$b
$r=$runKingdom.Invoke($null,[object[]]@([TaleWorlds.CampaignSystem.Clan[]]@($a,$x),
    [TaleWorlds.CampaignSystem.Clan[]]@($a,$b),$seedVotes,$provider,$next,$nominees,$binding))
Equal (Read-Property (Ballot $r $x) VoteWeight) 0
'PASS strict bloc preference, outside restriction and nominee withdrawal'

# Drive the production meeting iterator. Two equally strong applicants compete for a player chair.
# Neither bidder can read the recipient's private utility or buy a specified number of votes.
$councilModel = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.FiefCouncilModel',$true)
$script:preferred = $null
$script:stock = 1000.0
$pair = [TaleWorlds.CampaignSystem.Clan[]]@($b,$z)
$willing = [Collections.Generic.Dictionary[TaleWorlds.CampaignSystem.Clan,double]]::new()
$willing.Add($b,300.0)
$willing.Add($z,300.0)
$wealth = [Func[TaleWorlds.CampaignSystem.Clan,int]]{param($voter) 160000}
$social = [Func[TaleWorlds.CampaignSystem.Clan,TaleWorlds.CampaignSystem.Clan,int]]{param($from,$to) 0}
$kin = [Func[TaleWorlds.CampaignSystem.Clan,TaleWorlds.CampaignSystem.Clan,bool]]{param($from,$to) $false}
$draw = [Func[int,int]]{param($bound) 0}
function Get-CouncilField($record,$name) {
    return ,$record.GetType().GetField($name,$instance).GetValue($record)
}
function Invoke-CouncilReplay([string]$mode, [bool]$traceEnabled = $false) {
    $m = [Activator]::CreateInstance($meetingType,$true)
    if ($traceEnabled) {
        $traceType = Get-DomainType CouncilTrace
        $trace = [Activator]::CreateInstance($traceType,$true)
        $traceType.GetField('Calculations',$instance).SetValue($trace,$true)
        $meetingType.GetField('Trace',$instance).SetValue($m,$trace)
    }
    $meetingType.GetField('Chair',$instance).SetValue($m,$x)
    $meetingType.GetField('Applicants',$instance).SetValue($m,$pair)
    $seed = Votes @((Vote $b $b 4 150),(Vote $z $z 4 150),(Vote $x $null 0 0))
    $meetingType.GetField('Votes',$instance).SetValue($m,$seed)
    $modelInstance = $councilModel.GetConstructors($instance)[0].Invoke([object[]]@(
        $m,$x,$true,$willing,$provider,$draw,$wealth,$social,$kin))
    $sequence = $councilModel.GetMethod('Convene',$instance).Invoke($modelInstance,@())
    $iterator = [Collections.IEnumerable].GetMethod('GetEnumerator').Invoke($sequence,@())
    $answers = 0
    $iterType = [Collections.IEnumerator]
    while ($iterType.GetMethod('MoveNext').Invoke($iterator,@())) {
        $question = $iterType.GetProperty('Current').GetValue($iterator)
        $options = Get-CouncilField $question Options
        $round = Get-CouncilField $question Round
        $index = 0
        switch ((Get-CouncilField $question Question).ToString()) {
            Ballot { throw 'Non-applicant received an opening ballot' }
            Accept {
                $answers++
                if($round -eq 1) { Equal $options.Length 9 }
                if ($mode -eq 'Switch' -or ($mode -eq 'Commit' -and $round -eq 1)) {
                    $wanted = if($round % 2) { $b } else { $z }
                    for($i=1;$i -lt $options.Length;$i++) {
                        $vote=$options[$i].Item2
                        if((Read-Property $vote Target) -eq $wanted -and (Read-Property $vote VoteWeight) -eq 4) { $index=$i }
                    }
                    Equal ($index -gt 0) $true
                }
            }
            Tie { Equal $mode 'Reject'; Equal $options.Length 2; $index = 1 }
            default { throw 'Unexpected prompt' }
        }
        $question.GetType().GetField('Index',$instance).SetValue($question,[int]$index)
    }
    [void][IDisposable].GetMethod('Dispose').Invoke($iterator,@())
    Equal ($answers -ge 2) $true
    return $m
}
$acceptedMeeting = Invoke-CouncilReplay Commit
Equal (Get-CouncilField $acceptedMeeting Nominee) $b
Equal (Get-CouncilField $acceptedMeeting Rounds) 2
Equal (Get-CouncilField $acceptedMeeting Agreements).Length 1
Equal (Get-CouncilField (Get-CouncilField $acceptedMeeting Agreements)[0] From) $b
Equal ((@($carry.Invoke($acceptedMeeting,@())) | ForEach-Object {Read-Property $_ VoteWeight}) -join ',') '4,0,4'
$rejectedMeeting = Invoke-CouncilReplay Reject
Equal (Get-CouncilField $rejectedMeeting Tied) $true
Equal (Get-CouncilField $rejectedMeeting Nominee) $z
Equal (Get-CouncilField $rejectedMeeting Agreements).Length 0
$changedMeeting = Invoke-CouncilReplay Switch
Equal (Get-CouncilField $changedMeeting Rounds) 4
Equal (Get-CouncilField $changedMeeting Stable) $false
Equal (Get-CouncilField $changedMeeting Nominee) $z
Equal (Get-CouncilField $changedMeeting Agreements).Length 1
Equal (Get-CouncilField (Get-CouncilField $changedMeeting Agreements)[0] From) $z
'PASS actual council iterator, simultaneous bids, rejection, chair tie, two-round stability and four-round replacement'

# With the detailed log enabled the same inputs must not change votes, draw order or obligations.
Equal (Get-CouncilField $changedMeeting Trace) $null
$traced = Invoke-CouncilReplay Switch $true
$rounds = Get-CouncilField (Get-CouncilField $traced Trace) Rounds
Equal $rounds.Count 4
foreach($round in $rounds) {
    $entries = Get-CouncilField $round Details
    Equal $entries.Count (Get-CouncilField $round Bids)
    Equal (Get-CouncilField $round Accepted) 1
    Equal (Get-CouncilField $round Changed).Length 1
    foreach($bid in $entries.Keys) {
        Equal ((Get-CouncilField $bid Amount) -gt 0) $true
        Equal ((Get-CouncilField $entries[$bid] Available) -ge 0) $true
    }
}
Equal (Get-CouncilField $traced Nominee) (Get-CouncilField $changedMeeting Nominee)
Equal (Get-CouncilField (Get-CouncilField $traced Agreements)[0] Amount) (Get-CouncilField (Get-CouncilField $changedMeeting Agreements)[0] Amount)
'PASS optional diagnostics record real bids and vote changes without changing decisions'

# Round trip both the private commitment and kingdom ballot. The latter is locked, not counted twice.
$roster = [TaleWorlds.CampaignSystem.Clan[]]@($b,$z,$x)
$resultType = Get-DomainType SettlementElectionResult
$members = [Array]::CreateInstance($meetingType,1)
$members[0] = $acceptedMeeting
$slate = [TaleWorlds.CampaignSystem.Clan[]]@($b)
$bound = Votes @($carry.Invoke($acceptedMeeting,@()))
$election = $resultType.GetConstructors($instance)[0].Invoke([object[]]@($null,$roster,$roster,$slate,
    $bound,$false,[Array]::CreateInstance((Get-DomainType SettlementClaimEvaluation),0),$null,
    [Array]::CreateInstance((Get-DomainType SettlementCooperation),0),$z))
$election = $resultType.GetMethod('WithCouncils',$instance).Invoke($election,[object[]]@(,$members))
$archive = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Persistence.CouncilArchive',$true)
$snapshot = $archive.GetMethod('Snapshot',$static).Invoke($null,[object[]]@($election,'realm','settlement'))
$restored = $archive.GetMethod('Restore',$static).Invoke($null,[object[]]@($snapshot.ToString(),$null,$roster,$roster,$null,$true,$x,$z))
Equal (Read-Property $restored TotalVotes) 8
$inherited = Read-Property $restored PreparedPlayerVote
Equal (Read-Property $inherited Target) $b
Equal (Read-Property $inherited VoteWeight) 4
Equal (Read-Property $inherited Influence) 150
Equal (Get-CouncilField (Read-Property $restored Councils)[0] Agreements).Length 1
$confirmed = $resultType.GetMethod('WithPlayerVote',$instance).Invoke($restored,[object[]]@($inherited))
Equal (Read-Property $confirmed TotalVotes) 8
Equal (Read-Property $confirmed Votes).Count 3
'PASS saved deal and fixed player ballot survive reload and confirmation without duplicate votes'

# A recipient may cross a nominal threshold only after learning the offer. An existing
# pledge keeps its actual price and vote count even if the live field has changed.
$supportMethod=$satModel.GetMethod('EvaluateSupport',$static)
$selfMethod=$satModel.GetMethod('EvaluateSelf',$static)
$opening=$selfMethod.Invoke($null,[object[]]@([double]300,[double]400,0,$null))
$leading=$selfMethod.Invoke($null,[object[]]@([double]300,[double]400,3,3))
Assert-Near $opening.Item1 6
Assert-Near $leading.Item1 10
Assert-Near $opening.Item2 120
Assert-Near $leading.Item2 $opening.Item2
function Test-SupportOption([double]$stockValue,[double]$gain,[double]$money,[int]$price,$pledge=$null) {
    $script:stock=$stockValue
    $inputRow=$provider.Invoke($x)
    $priceFn=[Func[int,int]]{param($weight) if($weight -eq 1){$price}else{@(0,20,60,100,150)[$weight]}}
    $supportMethod.Invoke($null,[object[]]@($inputRow,$gain,[double]0,$script:neutral,$money,$priceFn,$pledge))
}
foreach($case in @(@(0,40,3,20,'NoInfluence'),@(1000,4,0,20,'LowInterest'),
                    @(12,30,4,14,'Unaffordable'),@(500,25,2,-1,'InvalidQuote'))) {
    $option=Test-SupportOption $case[0] $case[1] $case[2] $case[3]
    Equal (Get-CouncilField $option Failure).ToString() $case[4]
    Equal (Get-CouncilField $option Weight) 0
}
$firstTier=Test-SupportOption 1000 4 1 20
Equal (Get-CouncilField $firstTier Weight) 1
Assert-Near (Get-CouncilField $firstTier Utility) 4.6
Equal (Get-CouncilField (Test-SupportOption 1000 14 0 20) Weight) 1
Equal (Get-CouncilField (Test-SupportOption 1000 14 1 20) Weight) 2
$discounted=Test-SupportOption 14 30 0 14
Equal (Get-CouncilField $discounted Weight) 1
$held=Test-SupportOption 1000 14 1 20 (Vote $x $b 1 14)
Equal (Get-CouncilField $held Weight) 1
Assert-Near (Get-CouncilField $held Utility) 14.72
$script:stock=1000.0
'PASS same underlying claim, live standing, gold before vote selection, signed pledge, and four distinct refusals'

# Initial ballots remain private. Unpaid support begins only in negotiation.
function Test-OpeningBallot([bool]$interactive,[bool]$landless) {
    $m=[Activator]::CreateInstance($meetingType,$true)
    $meetingType.GetField('Chair',$instance).SetValue($m,$b)
    $meetingType.GetField('Applicants',$instance).SetValue($m,[TaleWorlds.CampaignSystem.Clan[]]@($b))
    $mVotes=Votes @((Vote $b $b 0 0),(Vote $x $b 3 100))
    $meetingType.GetField('Votes',$instance).SetValue($m,$mVotes)
    $empty=[Func[TaleWorlds.CampaignSystem.Clan,int]]{param($voter) 0}
    $script:preferred=$b
    $script:bonus=20.0
    if($landless){$script:protectedClan=$b}
    $script:quotes=0
    $script:threats=0
    $modelInstance=$councilModel.GetConstructors($instance)[0].Invoke([object[]]@(
        $m,$b,$interactive,$willing,$provider,$draw,$empty,$social,$kin))
    $prompts=@($councilModel.GetMethod('Convene',$instance).Invoke($modelInstance,@()))
    if($interactive) {
        Equal $prompts.Count 3
        foreach ($q in $prompts[1..2]) {
            Equal (Get-CouncilField $q Question).ToString() 'Accept'
            Equal (Get-CouncilField $q Options).Length 2
            Equal (Read-Property (Get-CouncilField $q Options)[1] Target) $null
        }
        Equal (Get-CouncilField $prompts[0] Question).ToString() 'Ballot'
        Equal (Get-CouncilField $prompts[0] PublicVotes).Length 0
        $choices=Get-CouncilField $prompts[0] Options
        Equal $choices.Count 5
        Equal (Read-Property $choices[0] Target) $null
        foreach($i in 1..4) {
            Equal (Read-Property $choices[$i] Target) $b
            Equal (Read-Property $choices[$i] VoteWeight) $i
        }
    } else {
        Equal $prompts.Count 0
    }
    Equal $script:threats 1
    $finalVotes=Get-CouncilField $m Votes
    Equal (Read-Property $finalVotes[0] VoteWeight) 0
    Equal (Read-Property $finalVotes[1] Target) $b
    Equal (Read-Property $finalVotes[1] VoteWeight) 2
    Equal (Get-CouncilField $m Agreements).Length 0
    Equal (Get-CouncilField $m Nominee) $b
    $script:protectedClan=$null
    $script:preferred=$null
}
Test-OpeningBallot $true $false
Test-OpeningBallot $false $true
'PASS private opening, explicit player withdrawal option, unpaid AI support and no automatic player spending'

# Give both live applicants the same cooperation benefit. Each chooses to withdraw
# in exchange for the other's vote, so neither new promise may be charged or counted.
function Test-CouncilConflicts([bool]$mutual) {
    $m=[Activator]::CreateInstance($meetingType,$true)
    $traceType=Get-DomainType CouncilTrace
    $trace=[Activator]::CreateInstance($traceType,$true)
    $traceType.GetField('Calculations',$instance).SetValue($trace,$true)
    $meetingType.GetField('Trace',$instance).SetValue($m,$trace)
    $meetingType.GetField('Chair',$instance).SetValue($m,$b)
    $meetingType.GetField('Applicants',$instance).SetValue($m,$pair)
    $seed=Votes @((Vote $b $b 4 150),(Vote $z $z 4 150),(Vote $x $null 0 0))
    $meetingType.GetField('Votes',$instance).SetValue($m,$seed)
    $script:preferred=$b
    $script:bonus=20.0
    $previousNeutral=$script:neutral
    if ($mutual) { $script:neutral=$satType.GetConstructors($instance)[0].Invoke([object[]]@([double]12,[double]8)) }
    try {
        $modelInstance=$councilModel.GetConstructors($instance)[0].Invoke([object[]]@(
            $m,$null,$false,$willing,$provider,$draw,$wealth,$social,$kin))
        $prompts=@($councilModel.GetMethod('Convene',$instance).Invoke($modelInstance,@()))
        Equal $prompts.Count 0
        Equal (Read-Property (Get-CouncilField $trace Initial)[2] VoteWeight) 0
        $entries=Get-CouncilField (Get-CouncilField $trace Rounds)[0] Details
        Equal $entries.Count 4
        $conflicts=@($entries.Values | Where-Object { Get-CouncilField $_ Conflict })
        if ($mutual) {
            Equal $conflicts.Count 3
            Equal (Get-CouncilField $m Agreements).Length 0
            Equal (Get-CouncilField $m Applicants).Length 2
            Equal (Read-Property (Get-CouncilField $m Votes)[2] VoteWeight) 0
        } else {
            Equal $conflicts.Count 0
            Equal (Get-CouncilField $m Agreements).Length 2
            Equal (Get-CouncilField $m Applicants).Length 1
            Equal (Get-CouncilField $m Nominee) $b
            foreach($deal in (Get-CouncilField $m Agreements)) {Equal (Get-CouncilField $deal From) $b}
            foreach($voteRow in (Get-CouncilField $m Votes)) {Equal (Read-Property $voteRow Target) $b}
        }
    } finally {
        $script:neutral=$previousNeutral
        $script:preferred=$null
    }
}
Test-CouncilConflicts $true
Test-CouncilConflicts $false
'PASS simultaneous AI withdrawals void dependent deals, valid support survives, and initial non-applicants abstain'

# Only z has a bid budget. Both z and the abstainer should prefer unpaid support for b.
function Invoke-UnpaidMeeting($applicants,$ballots,$funds) {
    $m=[Activator]::CreateInstance($meetingType,$true)
    $meetingType.GetField('Chair',$instance).SetValue($m,$b)
    $meetingType.GetField('Applicants',$instance).SetValue($m,[TaleWorlds.CampaignSystem.Clan[]]$applicants)
    $meetingType.GetField('Votes',$instance).SetValue($m,$ballots)
    $trace=[Activator]::CreateInstance((Get-DomainType CouncilTrace),$true)
    $meetingType.GetField('Trace',$instance).SetValue($m,$trace)
    $solver=$councilModel.GetConstructors($instance)[0].Invoke([object[]]@(
        $m,$null,$false,$willing,$provider,$draw,$funds,$social,$kin))
    Equal @($councilModel.GetMethod('Convene',$instance).Invoke($solver,@())).Count 0
    Equal (Get-CouncilField $m Agreements).Length 0
    return $m
}
$script:preferred=$b
$script:bonus=20.0
$onlyZ=[Func[TaleWorlds.CampaignSystem.Clan,int]]{param($v) if ($v -eq $z) {160000} else {0}}
$freeMeeting=Invoke-UnpaidMeeting $pair $seedBloc $onlyZ
Equal (Get-CouncilField (Get-CouncilField (Get-CouncilField $freeMeeting Trace) Rounds)[0] Bids) 2
Equal (Get-CouncilField $freeMeeting Applicants).Length 1
foreach($ballot in (Get-CouncilField $freeMeeting Votes)) {Equal (Read-Property $ballot Target) $b}

# Equal self standing, different influence reserves. A sole applicant can withdraw without any bidder.
$emptyFunds=[Func[TaleWorlds.CampaignSystem.Clan,int]]{param($v) 0}
$script:preferred=$null
$willing[$b]=100.0
$small=Votes @((Vote $b $b 1 20),(Vote $x $null 0 0))
foreach ($case in @(@(40.0,0),@(100.0,1))) {
    $script:stock=$case[0]
    $m=Invoke-UnpaidMeeting @($b) $small $emptyFunds
    Equal (Get-CouncilField $m Applicants).Length $case[1]
    Equal (Read-Property (Get-CouncilField $m Votes)[0] VoteWeight) $case[1]
}
$script:stock=1000.0
$willing[$b]=300.0
# Round 1: z keeps 7 net over 6.8, x adds a vote for b. Round 2: z now has 6.33 and switches.
$script:preferred=$b
$script:bonus=7.2
$late=Invoke-UnpaidMeeting $pair $seedBloc $emptyFunds
$lateRounds=Get-CouncilField (Get-CouncilField $late Trace) Rounds
Equal (Get-CouncilField $lateRounds[0] Withdrawals).Length 0
Equal (Get-CouncilField $lateRounds[1] Withdrawals)[0] $z
Equal (Read-Property (Get-CouncilField $late Votes)[1] Target) $b
$script:preferred=$null
$script:protectedClan=$b
$m=Invoke-UnpaidMeeting @($b) (Votes @((Vote $b $null 0 0),(Vote $x $null 0 0))) $emptyFunds
Equal (Get-CouncilField $m Nominee) $b
$script:protectedClan=$null
'PASS voluntary support beats offers, self cost can trigger abstention, zero-vote landless nominee preserved'

# A negative saturation adjustment must survive payment, pricing and revaluation of a signed vote.
$script:stock=2000.0
$privateInput=$provider.Invoke($x)
$overloaded=$satType.GetConstructors($instance)[0].Invoke([object[]]@([double]-12,[double]-6))
foreach($case in @(@(0,0,-18),@(0,4,-14),@(14,4,0))) {
    $option=$supportMethod.Invoke($null,[object[]]@($privateInput,[double]$case[0],[double]0,
        $overloaded,[double]$case[1],$quoteNever,$null))
    Assert-Near (Get-CouncilField $option Benefit) ($case[0]-18)
    Assert-Near (Get-CouncilField $option Utility) $case[2]
    Assert-Near (Get-CouncilField $option Limit) 0
    Equal (Get-CouncilField $option Weight) 0
    Equal (Get-CouncilField $option Failure).ToString() 'LowInterest'
}
$smallMargin=$supportMethod.Invoke($null,[object[]]@($privateInput,[double]17,[double]0,
    $overloaded,[double]4,[Func[int,int]]{param($weight) 20},$null))
Assert-Near (Get-CouncilField $smallMargin Benefit) -1
Assert-Near (Get-CouncilField $smallMargin Limit) 24
Equal (Get-CouncilField $smallMargin Weight) 1
Assert-Near (Get-CouncilField $smallMargin Utility) 2.8
$priorDeal=$supportMethod.Invoke($null,[object[]]@($privateInput,[double]0,[double]0,
    $overloaded,[double]4,$quoteNever,(Vote $x $b 1 20)))
Equal (Get-CouncilField $priorDeal Weight) 1
Assert-Near (Get-CouncilField $priorDeal Utility) -14.2
$script:stock=1000.0
'PASS signed land penalties, exact cancellation, partial recovery, and existing commitment costs'
