# The simulation only supplies world observations, campaign time and assertions.
# Every decision, ranking, review, write and cooldown transition runs in the Debug assembly.
$engineType = Get-BlocType Coordinators.BlocWeeklyEngine
$engineCtor = $engineType.GetConstructors()[0]
$captureType = $engineCtor.GetParameters()[1].ParameterType
$ageType = $engineCtor.GetParameters()[2].ParameterType
function New-Ledger($world,[string]$initial='') {
    $bs = [Activator]::CreateInstance($ctor.GetParameters()[0].ParameterType)
    $ms = [Activator]::CreateInstance($ctor.GetParameters()[1].ParameterType)
    $cs = [Activator]::CreateInstance($ctor.GetParameters()[2].ParameterType)
    $birth = @{}
    if ($initial) {
        $b = New-Dto PoliticalBlocRecord
        $b.BlocId='initial'
        $b.KingdomId=$world.Kingdom
        $b.LeaderClanId=[string]$initial[0]
        $bs.Add($b)
        foreach ($letter in $initial.ToCharArray()) {
            $m = New-Dto PoliticalBlocMembershipRecord
            $m.BlocId=$b.BlocId
            $m.ClanId=[string]$letter
            $ms.Add($m)
            $birth[$m.ClanId]=-9
        }
    }
    return @{World=$world;Blocs=$bs;Members=$ms;Limits=$cs;Birth=$birth;Week=0;Sequence=1;
        Store=$ctor.Invoke(@($bs,$ms,$cs));Captures=0;RejectFresh=$false;Starts=@{}}
}
function Invoke-Week($sim) {
    $sim.Week++
    $sim.World.Week=$sim.Week
    $sim.Captures=0
    $service=$sim.Store
    Invoke-Write BeginWeek @([int]$sim.Week)
    $read = { $sim.Captures++
        if ($sim.RejectFresh -and $sim.Captures -gt 1) { $sim.World.Observe('B','A',-100,0,$false) }
        return $sim.World
    } -as $captureType
    $age = {param($b,$id) return [double]($sim.Week-$sim.Birth[$id])} -as $ageType
    $engine = $engineCtor.Invoke(@($service,$read,$age,$null))
    [int]$seq = $sim.Sequence
    $report = $engine.Run([ref]$seq,$now,[double]$sim.Week)
    $sim.Sequence = $seq
    foreach ($id in $report.Entrants) {
        if ($report.Departures.Contains($id) -or (Invoke-Write Remaining @($id)) -gt 0) {throw "cooldown $id $context"}
        $sim.Birth[$id]=$sim.Week
    }
    if ($report.Verified -gt $report.InitialFree -or $report.Verified -ne ($report.Created+$report.Joined) -or
        $report.Verified -gt ($sim.Captures-1) -or $report.Selected -ne ($report.Failed+$report.Verified)) {throw "unverified $context"}
    if ($report.Reviewed.Count -ne @($report.Reviewed | Sort-Object -Unique).Count) {throw "duplicate review $context"}
    if ($sim.Members.Count -ne @($sim.Members.ClanId | Sort-Object -Unique | Where-Object {$_}).Count) {throw "duplicate membership $context"}
    foreach ($m in $sim.Members) {
        if ($m.ClanId -eq $sim.World.Player -or $m.UnprofitableWeeks -gt 2) {throw "player/streak $context"}
    }
    foreach ($b in $sim.Blocs) {
        $rows = @($sim.Members | Where-Object BlocId -eq $b.BlocId)
        if ($rows.Count -lt 2 -or $rows.ClanId -notcontains $b.LeaderClanId) {throw "invalid roster $context"}
    }
    if ($sim.Blocs.Count -gt 4) {throw "bloc limit $context"}
    if (!$report.End.Error) {
        foreach ($v in $report.End.Values.Values) {
            if (![double]::IsFinite($v.G) -or $v.FiefBonus -lt 0 -or $v.OfficeBonus -lt 0) {throw "invalid score $context"}
        }
        foreach ($g in $report.End.Groups.Values) {
            if (![double]::IsFinite($g.L) -or $g.B -gt 25.00000001 -or $g.P -gt 100.00000001) {throw "invalid bloc $context"}
        }
    }
    return $report
}
foreach ($line in $examples.Keys) {
    $sim = New-Ledger $examples[$line]
    foreach ($week in 1..50) {
        $report = Invoke-Week $sim
        Assert-Equal $sim.Members.Count 2
        Assert-Equal $report.Exited 0
        Assert-Equal $report.Created ([int]($week -eq 1))
        Assert-Equal $report.Unavailable 0
        foreach ($m in $sim.Members) {Assert-Equal $m.UnprofitableWeeks 0}
    }
}
Write-Output 'PASS 4 replay pairs x 50 weeks of unchanged inputs'
$sim = New-Ledger (New-World @(25,25) @(1,1))
$sim.RejectFresh=$true
$r=Invoke-Week $sim
Assert-Equal $r.Failed 1
Assert-Equal $sim.Sequence 1
Assert-Equal $sim.Members.Count 0
$sim = New-Ledger (New-World @(25,25,15) @(1,1,1)) ABC
Set-Pair $sim.World A C -100 0
Set-Pair $sim.World B C -100 0
$r=Invoke-Week $sim
Assert-Equal $r.Exited 0
$r=Invoke-Week $sim
Assert-Equal $r.Departures[0] C
Assert-Equal $sim.Members.Count 2
$sim.World.Error='OfficeUnavailable'
$r=Invoke-Week $sim
Assert-Equal $r.Reviewed.Count 0
Assert-Equal $r.Unavailable 1
Assert-Equal $sim.Members[0].LastReviewedWeek 2
$sim.World.Error=$null
$sim.World.Clans['A'].Holdings=3
$sim.World.Clans['B'].Holdings=0
$sim.World.Clans['A'].SharePct=1
$sim.World.Clans['B'].SharePct=1
$r=Invoke-Week $sim
$r=Invoke-Week $sim
Assert-Equal $r.Departures[0] A
Assert-Equal $r.Dissolved 1
Assert-Equal $r.Released 1
$sim=New-Ledger (New-World @(25,25,50) @(1,1,1)) ABC
$r=Invoke-Week $sim
$r=Invoke-Week $sim
Assert-Equal $r.Departures[0] B
Assert-Equal $r.Exited 1
Assert-Equal $sim.Members.Count 2
foreach ($m in $sim.Members) {Assert-Equal $m.UnprofitableWeeks 0}
Write-Output 'PASS fresh rejection, severe conflict, unavailable, leader dissolution, lowest ordinary exit and recovery'

# Park-Miller minimal standard, explicit 64-bit arithmetic. No platform-specific random state.
function Next-Unit($rng) {
    $rng.State=([long]16807*$rng.State)%2147483647
    return $rng.State/2147483647.0
}
function Next-Index($rng,$size) { [int][math]::Floor((Next-Unit $rng)*$size) }
function Get-WorldCase($name) {
    $initial=''
    switch ($name) {
        W02 { $x=New-World @(65,15,5,4,3,3,2,1,1,1) @(3,2,1,0,1,0,1,0,0,1) A 50 95 }
        {$_ -in 'W03','W03Hostile'} {
            $r=if ($name -eq 'W03') {0} else {-40}
            $x=New-World @(35,25,20,5,5,4,3,2,1) @(3,3,2,1,0,1,0,1,0) ABC $r 85
            foreach ($cluster in 'ADE','BFG','CHI') {
                foreach ($i in $cluster.ToCharArray()) { foreach ($j in $cluster.ToCharArray()) {
                    if ($i -lt $j) {Set-Pair $x ([string]$i) ([string]$j) 60}
                }}
            }
        }
        W04 {
            $x=New-World @(30,20,15,10,8,7,5,3,2) @(3,2,1,1,0,1,0,1,0) A 0 95
            foreach ($i in 'A','B') {foreach ($j in 'C','D') {Set-Pair $x $i $j -70 95}}
            Set-Pair $x C D 70 95
            $initial='AB'
        }
        W05 { $x=New-World @(40,25,10,8,6,5,3,2,1) @(3,3,1,1,2,0,1,0,0) B 50 95; $x.Player='A' }
        W07 { $x=New-World (@(10)*10) (@(1)*10) AC -100 0 }
        W08 { $x=New-World @(40,.001,30,20,9.999) @(3,0,3,2,1) A }
        default {
            $x=New-World (@(10)*10) (@(1)*10) ACEG 40
            if ($name -eq 'W06') { $initial='ABCDEFGHIJ' }
            if ($name -in 'Office','Ruler') {
                Add-Office $x tax 4 1 @{A=1;B=2;C=2;D=1;E=1}
                Add-Office $x court 2 0 @{C=2;E=2;H=3;I=1}
            }
        }
    }
    $x.Name=$name
    $sim=New-Ledger $x $initial
    $sim.Pairs=@(foreach ($i in $x.Clans.Keys) { foreach ($j in $x.Clans.Keys) {
        if ($i -lt $j) { ,@($i,$j,$x.Pairs[[ValueTuple[string,string]]::new($i,$j)].Fit) }
    }})
    return $sim
}
function Step-Environment($sim,$rng,$week) {
    $x=$sim.World
    $ids=@($x.Clans.Keys)
    $i=Next-Index $rng $ids.Count
    $j=Next-Index $rng ($ids.Count-1)
    if ($j -ge $i) { $j++ }
    $from=$x.Clans[$ids[$i]]
    $to=$x.Clans[$ids[$j]]
    $amount=[math]::Min($from.SharePct,(Next-Unit $rng)*2.0)
    $from.SharePct-=$amount
    $to.SharePct+=$amount
    if ($week%4 -eq 0) {
        $clan=$x.Clans[$ids[(Next-Index $rng $ids.Count)]]
        $clan.Holdings+=if ($clan.Holdings -eq 0 -or ($clan.Holdings -lt 3 -and (Next-Unit $rng) -lt .5)) {1} else {-1}
        $one=Next-Index $rng $sim.Pairs.Count
        $two=Next-Index $rng ($sim.Pairs.Count-1)
        if ($two -ge $one) { $two++ }
        foreach ($index in $one,$two) {
            $a,$b,$fit=$sim.Pairs[$index]
            $old=$x.Pairs[[ValueTuple[string,string]]::new($a,$b)].Relation
            $delta=if ((Next-Unit $rng) -lt .5) {-20} else {20}
            Set-Pair $x $a $b ([Math]::Clamp([int]($old+$delta),-100,100)) $fit
        }
    }
    Assert-Near ($x.Clans.Values.SharePct | Measure-Object -Sum).Sum 100
}
function Invoke-World($name,$seed) {
    $sim=Get-WorldCase $name
    $rng=@{State=[long]$seed}
    $created=$joined=$exited=$dissolved=$repeat=$counter=$calls=$unique=$unavailable=$sumSizes=$sumGroups=$max=$ageSum=0
    $reasons=@{}
    $trajectory=@()
    $clock=[Diagnostics.Stopwatch]::StartNew()
    foreach ($week in 1..50) {
        $context="$name seed=$seed week=$week"
        if ($seed) { Step-Environment $sim $rng $week }
        if ($name -in 'Office','Ruler' -and $week%5 -eq 0) {
            foreach ($o in $sim.World.Offices) { $o.Occupied=($o.Occupied+1)%($o.Limit+1) }
        }
        if ($name -eq 'Ruler' -and $week -eq 25) {$sim.World.Ruler='C'}
        $r=Invoke-Week $sim
        if ($r.Failed -or $r.Unavailable) {throw "$context unexpected $($r.End.Error) or fresh rejection"}
        foreach ($key in $r.Foundings) {
            $head = $key.Split('/')[0]
            if (!$sim.World.Clans[$head].Founder -and !$r.CounterCreated) { throw "$context invalid founder" }
            $pair=($key.Split('/') | Sort-Object) -join '/'
            if ($sim.Starts[$pair]) {$repeat++}
            $sim.Starts[$pair]=$true
        }
        if ($name -eq 'W07' -and $sim.Blocs.Count) { throw "$context forced bloc" }
        if ($name -eq 'W08' -and !$seed -and $week -eq 1) {
            $tiny = $policy::Evaluate($sim.World,$r.Start,'Founding','B','A','test')
            Assert-Equal $tiny.Accepted $false
            Assert-Equal ($tiny.After.Groups['test'].B -lt .1) $true
            Write-Host "W08 direct B=$($tiny.After.Groups['test'].B) G=$($tiny.Gain) actual founders=$($r.Foundings) entrants=$($r.Entrants) B final G=$($r.End.Values['B'].G)"
        }
        if ($name -eq 'W04' -and !$seed -and $week -eq 1) { Assert-Equal ($r.CounterCreated -gt 0) $true }
        if (!$seed -and $week -gt 1 -and $previous -eq $fingerprint -and $r.Exited -gt 0 -and $name -ne 'W06') {
            throw "$context stable membership unexpectedly exited"
        }
        $previous=$fingerprint
        $fingerprint=($sim.Members | ForEach-Object {"$($_.BlocId):$($_.ClanId)"}) -join ','
        foreach ($g in $r.End.Groups.Values) { $max=[Math]::Max([double]$max,$g.S) }
        foreach ($value in $r.ExitAges) { $ageSum+=$value }
        foreach ($key in $r.Reasons.Keys) { $reasons[$key]+=$r.Reasons[$key] }
        $created+=$r.Created
        $counter+=$r.CounterCreated
        $joined+=$r.Joined
        $exited+=$r.Exited
        $dissolved+=$r.Dissolved
        $sumSizes+=$sim.Members.Count
        $sumGroups+=$sim.Blocs.Count
        $calls+=$r.Calls
        $unique+=$r.Unique.Count
        $unavailable+=$r.Unavailable
        if ($week -in 1,2,10,25,50) { $trajectory+="$($sim.Blocs.Count)/$($sim.Members.Count)" }
    }
    $clock.Stop()
    if (!$seed -and $repeat) {throw "$context repeated founding $repeat"}
    [pscustomobject]@{world=$name;seed=$seed;weeks=50;groups=$sim.Blocs.Count;members=$sim.Members.Count;
        meanGroupSize=if ($sumGroups) {[math]::Round($sumSizes/$sumGroups,4)} else {0};
        independentRate=[math]::Round(1-$sumSizes/(50*$sim.World.Clans.Count),4);peakShare=$max;
        created=$created;counterCreated=$counter;joined=$joined;exited=$exited;dissolved=$dissolved;
        repeated=$repeat;cooldownViolations=0;unavailable=$unavailable;calls=$calls;uniquePerWeekSum=$unique;
        avgExitTenure=if ($exited) {$ageSum/$exited} else {'-'};
        samples=$trajectory -join ' ';ms=$clock.ElapsedMilliseconds;
        rejectionCounts=($reasons | ConvertTo-Json -Compress)}
}
Write-Host "PowerShell $($PSVersionTable.PSVersion) .NET $([Environment]::Version) Park-Miller 16807"
$worlds='W01','W02','W03','W03Hostile','W04','W05','W06','W07','W08'
$results = foreach ($case in $worlds) {
    foreach ($seed in 0,11,23,37,53,71,97) { Invoke-World $case $seed }
}
$results+=Invoke-World Office 0
$results+=Invoke-World Ruler 0
Assert-Equal $results.Count 65
$results | Where-Object seed -eq 0 | Format-Table world,samples,created,joined,exited,dissolved,repeated | Out-Host
$results | Export-Csv "$bin/PoliticalBlocSimulation.csv" -Encoding utf8BOM
$replay | Export-Csv "$bin/PoliticalBlocReplay.csv" -Encoding utf8BOM
Write-Output 'PASS 65 worlds x 50 weeks'

Assert-Equal ($policy::Admission($true,4,0,.25,0,0)) AdmissionPassed
Assert-Equal ($policy::Admission($true,4,0,.249999,0,0)) FounderLeaderUtilityInsufficient
Assert-Equal ($policy::Admission($false,4,0,0,0,-.01)) IncumbentUtilityLoss
Assert-Equal ($policy::Admission($false,4,0,0,-.01,0)) LeaderUtilityDecreased
Assert-Equal ($retention::Loss(1,$false,-1)) $false
Assert-Equal ($retention::Loss(1,$true,-1)) $true
$world=New-World @(10,10,10) @(1,1,1) ABC
$choices=[Array]::CreateInstance((Get-BlocType Domain.BlocDecisionResult),3)
foreach ($i in 0..2) {
    $choice=New-Dto BlocDecisionResult
    $choice.Path='Founding'
    $choice.Reason='AdmissionPassed'
    $choice.Leader=[string]'ABC'[$i]
    $choice.Applicant=[string]'BCA'[$i]
    $choice.Gain=5
    $choice.Delta=6
    $choices[$i]=$choice
}
$winner=$policy::Select($world,$choices)
Assert-Equal $winner.WorstRank 2
[Array]::Reverse($choices)
Assert-Equal ($policy::Select($world,$choices)).Identity $winner.Identity
foreach ($size in 9,15,30) {
    $world=New-World (@((100.0/$size))*$size) (@(1)*$size) ABCDEFGHIJKLMNOPQRSTUVWXYZ 40
    foreach ($clan in $world.Clans.Values) {$clan.Founder=$true}
    $world.Clans['A'].Name='家族 A=1'
    $sim=New-Ledger $world
    $watch=[Diagnostics.Stopwatch]::StartNew()
    $r=Invoke-Week $sim
    $elapsed=$watch.Elapsed.TotalMilliseconds
    Assert-Equal $r.Unavailable 0
    $records=[Collections.Generic.List[string]]::new()
    $sink=[Action[string,string]]{param($kind,$line) $records.Add("$kind $line")}
    $matrix=$logType.GetMethod('Matrix',$flags)
    $watch.Restart()
    $matrix.Invoke($log,@($world,0,$sink))
    $ms=$watch.Elapsed.TotalMilliseconds
    Assert-Equal @($records -like 'Pair *').Count ($size*($size-1)/2)
    $count=$records.Count
    $matrix.Invoke($log,@($world,1,$sink))
    Assert-Equal $records.Count $count
    Write-Host ('PASS n={0} unique={1} calls={2} engine={3:F2}ms matrix={4:F2}ms rows={5}' -f $size,$r.Unique.Count,$r.Calls,$elapsed,$ms,$count)
}

$x=New-World @(10,15) @(1,1) A 39
Assert-Equal ($policy::Evaluate($x,(Get-Scene $x),'Founding','B','A','test')).RiskVeto $true
Set-Pair $x A B 40
Assert-Equal ($policy::Evaluate($x,(Get-Scene $x),'Founding','B','A','test')).RiskVeto $false
Assert-Equal ($policy::Admission($true,4,-.001,1,1,0)) FounderLeaderPersonalLoss
Assert-Equal ($policy::Admission($false,5,1,1,.1,0)) AdmissionPassed
Assert-Equal ($policy::Admission($false,4,0,0,0,0)) AdmissionPassed
$x=New-World @(20,20,20) @(0,0,0) A 60
Add-Office $x tax 4 2 @{B=2;C=8}
$v=New-Dto ClanUtility
$v.R=.5
$scenarioType.GetMethod('Office',[Reflection.BindingFlags]'NonPublic,Static').Invoke($null,@($x,'B',$v,10.0))
Assert-Near $v.OfficeBase 1.6
Assert-Near $v.OfficeBonus .4
Assert-Near $v.OfficeTotal 2
$x=New-World @(30,20,15,10,25) @(1,1,1,1,1)
$prior=Get-Scene $x AB
Assert-Equal ($policy::Evaluate($x,$prior,'CounterFounding','D','C','test')).Detail NoSharedOpponent
Set-Pair $x C A -80
Set-Pair $x D A -80
Assert-Equal ($policy::Evaluate($x,(Get-Scene $x AB),'CounterFounding','D','C','test')).Accepted $true
$x.Clans['C'].SharePct=4
$x.Clans['D'].SharePct=4
Assert-Equal ($policy::Evaluate($x,(Get-Scene $x AB),'CounterFounding','D','C','test')).Detail PairPower
$x.Clans['A'].SharePct=10
Assert-Equal ($policy::Evaluate($x,(Get-Scene $x AB),'CounterFounding','D','C','test')).Detail Pressure
$x=New-World @(20,15,25,20,20) @(1,1,1,1,1)
Set-Pair $x C A -80
Set-Pair $x D A -80
Assert-Near (Get-Scene $x AB,CD).Groups['C'].CounterPool 0
Write-Host 'PASS risk 1.5 at 39/40, office 1.6+0.4, counter eligibility and overtaking'
