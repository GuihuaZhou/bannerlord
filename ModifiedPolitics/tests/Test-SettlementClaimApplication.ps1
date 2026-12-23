# Run with PowerShell 7 after building ModifiedPolitics Debug.
$ErrorActionPreference = 'Stop'
$module = Join-Path $PSScriptRoot '../ModifiedPolitics'
$bin = (Resolve-Path "$module/bin/Debug/netstandard2.0").Path
foreach ($name in 'TaleWorlds.Library','TaleWorlds.ObjectSystem','TaleWorlds.CampaignSystem') {
    [void][Reflection.Assembly]::LoadFrom("$bin/$name.dll")
}
$assembly = [Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$model = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementClaimApplicationModel',$true)
$static = [Reflection.BindingFlags]'Static,NonPublic'
$powerType = $assembly.GetType('ModifiedPolitics.ClanCooperation.Models.ClanPoliticalPower',$true)
$ctor = $powerType.GetConstructors($flags)[0]
$instance = [Activator]::CreateInstance($model,$true)
$evaluate = $model.GetMethods($flags).Where({$_.Name -eq 'Evaluate' -and $_.GetParameters()[1].ParameterType -eq $powerType})[0]
$policy = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementClaimWillingnessModel',$true)
$score = $policy.GetMethod('Score',$static)
function Read-Field($item,$name) { $item.GetType().GetProperty($name,$flags).GetValue($item) }
function Assert-Near($value,$expected,$tolerance=0.000001) {
    if ([double]::IsNaN($value) -or [Math]::Abs($value-$expected) -gt $tolerance) {
        throw "Expected $expected, received $value"
    }
}
function Get-Willingness($e,$h,$i,$c,$v,$a=2,$king=$false,$kingdom=0) {
    $row = $ctor.Invoke([object[]]@([double]$e,[double]$i,[int]$a,[int]$h))
    $score.Invoke($null,[object[]]@([double]$v,$row,[double]$kingdom,[int]$c,[bool]$king))
}
Assert-Near (Get-Willingness 0 0 0 0 400 2) 300
Assert-Near (Get-Willingness 0 0 0 0 400 2 $true) 400
Assert-Near (Get-Willingness 0 1 0 0 125) 0
Assert-Near (Get-Willingness 0 1 0 0 250) 140.625
foreach ($a in 0..2) { Assert-Near (Get-Willingness 0 1 0 0 250 $a) 140.625 }
Assert-Near (Get-Willingness 0 2 0 0 250 2) 0
Assert-Near (Get-Willingness 0 2 0 0 250 2 $false 1) 140.625
# Same estate count, different wealth. Check both shoulders of the wealth curve.
Assert-Near (Get-Willingness 1000 1 0 0 400 4) 225
Assert-Near (Get-Willingness 1600 1 0 0 400 4) 0
foreach ($bad in @(@(-1,1,1,0,100,2),@(0,-1,1,0,100,2),@(0,1,1,0,100,-1),
    @(0,1,[double]::NaN,0,100,2),@(0,1,1,0,[double]::PositiveInfinity,2))) {
    $rejected=$false
    try {Get-Willingness @bad} catch { $rejected=$_.Exception.GetBaseException() -is [ArgumentException] }
    if (!$rejected) {throw 'Invalid willingness input accepted.'}
}
'PASS willingness, adult floor, relative density, wealth and ruler preference'

$script:quoteCalls = [Collections.Generic.List[int]]::new()
$quote = [Func[int,int]]{ param($weight) $script:quoteCalls.Add($weight); return $script:prices[$weight] }
function Apply-Claim($e,$h,$i,$c,$v,$prices=@(0,20,60,100,150),$a=2) {
    $script:quoteCalls.Clear()
    $script:prices = $prices
    $inputs = $ctor.Invoke([object[]]@([double]$e,[double]$i,[int]$a,[int]$h))
    $w = Get-Willingness $e $h $i $c $v $a
    $evaluate.Invoke($instance,[object[]]@($null,$inputs,[double]$w,$quote))
}
function Assert-Application($result,$reason,$weight,$cost,$calls,$recorded) {
    if ((Read-Field $result Reason).ToString() -ne $reason -or (Read-Field $result Weight) -ne $weight -or
        (Read-Field $result Cost) -ne $cost -or ($script:quoteCalls -join ',') -ne $calls) {
        throw "Unexpected application outcome or quote order for $reason."
    }
    $attempts = @((Read-Field $result QuoteAttempts) | ForEach-Object {(Read-Field $_ Result).ToString()})
    if (($attempts -join ',') -ne $recorded) { throw "Unexpected quote outcomes: $attempts" }
}
$result = Apply-Claim 240 3 20 0 124.999
Assert-Application $result Unwilling 0 0 '' ''
$result = Apply-Claim 240 3 0 0 1200
Assert-Application $result NoPayablePositiveTier 0 0 '1' 'Unaffordable'
$result = Apply-Claim 0 1 16 0 150 @(0,16,1,100)
Assert-Application $result Applied 1 16 '1' 'Accepted'
$result = Apply-Claim 0 1 200 0 2000 @(0,20,60,201)
Assert-Application $result Applied 2 60 '3,2' 'Unaffordable,Accepted'
$result = Apply-Claim 0 1 120 0 2000 @(0,20,-1,100)
Assert-Application $result Applied 1 20 '2,1' 'InvalidQuote,Accepted'
if (!(Read-Field $result InvalidQuote)) { throw 'Invalid quote was lost after downgrade.' }
$result = Apply-Claim 0 1 120 0 2000 @(0,0,0,100)
Assert-Application $result NoPayablePositiveTier 0 0 '2,1' 'InvalidQuote,InvalidQuote'
$result = Apply-Claim 0 0 0 2 0
Assert-Application $result Unwilling 0 0 '' ''
$result = Apply-Claim 0 0 0 2 400
Assert-Application $result Landless 0 0 '1' 'Unaffordable'
if (!(Read-Field $result ShouldApply)) { throw 'Landless zero-vote applicant was dropped.' }
$result = Apply-Claim 0 0 150 0 100
Assert-Application $result Landless 1 20 '1' 'Accepted'
$result = Apply-Claim 0 0 300 0 800 @(0,14,42,70,105)
Assert-Application $result Landless 4 105 '4' 'Accepted'
$result = Apply-Claim 0 0 300 0 800 @(0,14,42,70,301)
Assert-Application $result Landless 3 70 '4,3' 'Unaffordable,Accepted'
'PASS quote downgrade and willingness-based landless budget'
$result = Apply-Claim 0 1 299.998 0 2000
Assert-Application $result Applied 3 100 '3' 'Accepted'
$result = Apply-Claim 0 1 300 0 2000
Assert-Application $result Applied 4 150 '4' 'Accepted'
# A cheap fourth-tier quote never lifts a nominal budget of 100 into tier four.
$result = Apply-Claim 0 1 200 0 2000 @(0,14,42,70,10)
Assert-Application $result Applied 3 70 '3' 'Accepted'
'PASS fourth-tier application, discounted affordability, ceiling and downgrade'

$fixtures = @(
    @(1532.0683,3,4771.9204,0,80.1093,2), @(1593.5439,2,1689.5828,0,80.1093,4),
    @(1153.4952,1,175.1951,0,80.1093,2), @(441.7464,3,500.9032,1,81.55,6),
    @(1042.9194,3,177.4498,-1,80.1093,2), @(912.3460,2,710.9622,1,80.1093,4),
    @(1243.4669,2,296.5646,-1,80.1093,2), @(1225.5174,5,247.4120,0,80.1093,2),
    @(162.0040,1,106.5062,0,80.1093,4), @(587.3088,2,264.1713,0,80.1093,6),
    @(76.2884,1,66.7509,-1,80.1093,2), @(69.2828,1,48.0109,1,80.1093,4)
)
# Independently calculated continuous scores in fixture order.
$expectedScores = @(0,0,0,0,0,0,0,0,36.895534,11.931097,0,32.972286)
$index = 0
$accepted = 0
foreach ($row in $fixtures) {
    $result = Apply-Claim $row[0] $row[1] $row[2] $row[3] $row[4] @(0,20,60,100,150) $row[5]
    Assert-Near (Read-Field $result Willingness) $expectedScores[$index++]
    if ((Read-Field $result ShouldApply)) { $accepted++ }
    if ((Read-Field $result ShouldApply) -ne ((Read-Field $result Willingness) -gt 0)) {throw 'Historical willingness disagrees with affordable application.'}
}
if ($accepted -ne 3) {throw "Unexpected historical castle applications: $accepted"}
"PASS historical castle fixture: $accepted of $($fixtures.Count) applied"

# The three pre-vote snapshots use the recorded estate totals and observed quote discounts.
$history = Import-Csv (Join-Path $PSScriptRoot 'fixtures/SettlementWillingness.csv')
if ($history.Count -ne 33) {throw 'Incomplete settlement fixture'}
foreach ($group in ($history | Group-Object Election)) {
    $avg = ($group.Group | Measure-Object Holdings -Sum).Sum / ($group.Group | Measure-Object Adults -Sum).Sum
    $claims = 0
    foreach ($row in $group.Group) {
        $w = Get-Willingness $row.Economy $row.Holdings $row.Influence $row.Calculating $row.Value $row.Adults ($row.Ruler -eq '1') $avg
        Assert-Near $w ([double]$row.Willingness) 0.00001
        $inputs = $ctor.Invoke([object[]]@([double]$row.Economy,[double]$row.Influence,[int]$row.Adults,[int]$row.Holdings))
        $script:prices = @(0,20,60,100,150) | ForEach-Object {[int]($_ * [double]$row.Discount)}
        $result = $evaluate.Invoke($instance,[object[]]@($null,$inputs,[double]$w,$quote))
        if ((Read-Field $result Weight) -ne [int]$row.Tier) {throw "Wrong tier in election $($group.Name)"}
        if (Read-Field $result ShouldApply) { $claims++ }
    }
    if ($claims -ne @(0,7,9,9)[[int]$group.Name]) { throw "Unexpected claims in election $($group.Name)" }
}
'PASS three historical elections: 33 willingness scores and opening vote tiers'

[xml]$xml = Get-Content -Raw -Encoding utf8 "$module/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml"
$source = Get-Content -Raw "$module/SettlementAllocation/Diagnostics/SettlementAllocationDiagnostics.cs"
foreach ($id in 'MP_ClaimEvaluation','MP_ClaimThresholdSummary','MP_NoClaimantsCooperationSummary','MP_ClaimYes','MP_ClaimNo') {
    $nodes = @($xml.SelectNodes("//*[@id='$id']"))
    $template = [regex]::Match($source, ('\{=' + $id + '\}([^"]*)'))
    $fields = '\{[A-Z_]+\}'
    if ($nodes.Count -ne 1 -or !$template.Success -or
        (([regex]::Matches($template.Groups[1].Value,$fields).Value | Sort-Object) -join ',') -ne
        (([regex]::Matches($nodes[0].text,$fields).Value | Sort-Object) -join ',')) {
        throw "Missing, duplicate, or inconsistent localization: $id"
    }
}
'PASS claim diagnostic localization'
