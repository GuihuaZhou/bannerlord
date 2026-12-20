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
$valueType = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Domain.SettlementClaimValue',$true)
$instance = [Activator]::CreateInstance($model,$true)
$evaluate = $model.GetMethods($flags).Where({$_.Name -eq 'Evaluate' -and $_.GetParameters().Count -eq 6})[0]
$threshold = $model.GetMethod('CalculateThreshold',[Reflection.BindingFlags]'Static,NonPublic')
function Read-Field($item,$name) { $item.GetType().GetProperty($name,$flags).GetValue($item) }
function Assert-Near($value,$expected,$tolerance=0.000001) {
    if ([double]::IsNaN($value) -or [Math]::Abs($value-$expected) -gt $tolerance) {
        throw "Expected $expected, received $value"
    }
}
function Get-Threshold($e,$h,$a,$i,$c) {
    $threshold.Invoke($null,[object[]]@([double]$e,[int]$h,[int]$a,[double]$i,[int]$c))
}
foreach ($row in @(@(80,1,2,43.75,67.8571428571),@(160,2,2,60.2941176471,100),
    @(240,3,2,75,125),@(900,1,4,106.8181818182,48.0769230769),
    @(1800,2,4,153.5714285714,67.8571428571),@(3000,5,2,239.2857142857,161.3636363636),
    @(400,5,10,43.75,67.8571428571))) {
    $actual=Get-Threshold $row[0] $row[1] $row[2] 0 0
    Assert-Near (Read-Field $actual ValueThreshold) $row[3]
    Assert-Near (Read-Field $actual CountThreshold) $row[4]
    Assert-Near (Read-Field $actual Final) ([Math]::Max($row[3],$row[4]))
}
foreach($a in 0..2){ if((Read-Field (Get-Threshold 80 1 $a 0 0) EffectiveAdults) -ne 2){throw 'Effective adult floor failed.'} }
if((Read-Field (Get-Threshold 80 1 4 0 0) EffectiveAdults) -ne 4){throw 'Actual adult count was not retained.'}
foreach($sourceCase in @(@(0,1,2,'Count'),@(3000,1,2,'Value'),@(0,3,1,'Count'))){
    if((Read-Field (Get-Threshold $sourceCase[0] $sourceCase[1] $sourceCase[2] 0 0) SelectedSource) -ne $sourceCase[3]){throw 'Wrong selected threshold source.'}
}
if ($null -ne (Get-Threshold 0 0 0 0 0)) { throw 'Landless threshold must be absent.' }
foreach ($bad in @(@(-1,1,2,0),@(0,-1,2,0),@(0,1,-1,0),@([double]::NaN,1,2,0),@([double]::PositiveInfinity,1,2,0),
    @(0,1,2,[double]::NaN),@(0,1,2,[double]::PositiveInfinity))) {
    try { [void](Get-Threshold $bad[0] $bad[1] $bad[2] $bad[3] 0); throw 'Invalid input accepted.' }
    catch [System.Management.Automation.MethodInvocationException] {
        if ($_.Exception.InnerException -isnot [ArgumentException]) { throw }
    }
}
'PASS value/count threshold formula, adult floor, selected source, and numeric boundaries'

$ctor = $valueType.GetConstructors($flags)[0]
$script:quoteCalls = [Collections.Generic.List[int]]::new()
$quote = [Func[int,int]]{ param($weight) $script:quoteCalls.Add($weight); return $script:prices[$weight] }
function Apply-Claim($e,$h,$i,$c,$v,$prices=@(0,20,60,100,150),$a=2) {
    $script:quoteCalls.Clear()
    $script:prices = $prices
    $value = $ctor.Invoke([object[]]@([single]$v,[single]1,[single]1,$null,[int]$h,[int]$h,[single]$v,[double]$e))
    $evaluate.Invoke($instance,[object[]]@($null,$value,[single]$i,[int]$c,[int]$a,$quote))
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
Assert-Application $result ValueBelowThreshold 0 0 '' ''
$result = Apply-Claim 240 3 0 0 125
Assert-Application $result NoPayablePositiveTier 0 0 '1' 'Unaffordable'
$result = Apply-Claim 0 1 16 0 100 @(0,16,1,100)
Assert-Application $result ValueMeetsThreshold 1 16 '1' 'Accepted'
$result = Apply-Claim 0 1 200 0 2000 @(0,20,60,201)
Assert-Application $result ValueMeetsThreshold 2 60 '3,2' 'Unaffordable,Accepted'
$result = Apply-Claim 0 1 120 0 2000 @(0,20,-1,100)
Assert-Application $result ValueMeetsThreshold 1 20 '2,1' 'InvalidQuote,Accepted'
if (!(Read-Field $result InvalidQuote)) { throw 'Invalid quote was lost after downgrade.' }
$result = Apply-Claim 0 1 120 0 2000 @(0,0,0,100)
Assert-Application $result NoPayablePositiveTier 0 0 '2,1' 'InvalidQuote,InvalidQuote'
$result = Apply-Claim 0 0 0 2 0
Assert-Application $result Landless 0 0 '4,3,2,1' 'Unaffordable,Unaffordable,Unaffordable,Unaffordable'
if (!(Read-Field $result ShouldApply)) { throw 'Landless zero-vote applicant was dropped.' }
'PASS threshold equality, nominal tiers, quote downgrade, and zero-vote landless applicant'
$result = Apply-Claim 0 0 150 0 0
Assert-Application $result Landless 4 150 '4' 'Accepted'
$result = Apply-Claim 0 0 105 0 0 @(0,14,42,70,105)
Assert-Application $result Landless 4 105 '4' 'Accepted'
$result = Apply-Claim 0 0 104 0 0 @(0,14,42,70,105)
Assert-Application $result Landless 3 70 '4,3' 'Unaffordable,Accepted'
$result = Apply-Claim 0 1 299.998 0 2000
Assert-Application $result ValueMeetsThreshold 3 100 '3' 'Accepted'
$result = Apply-Claim 0 1 300 0 2000
Assert-Application $result ValueMeetsThreshold 4 150 '4' 'Accepted'
# A cheap fourth-tier quote never lifts a nominal budget of 100 into tier four.
$result = Apply-Claim 0 1 200 0 2000 @(0,14,42,70,10)
Assert-Application $result ValueMeetsThreshold 3 70 '3' 'Accepted'
'PASS fourth-tier application, discounted affordability, ceiling and downgrade'

$fixtures = @(
    @(1532.0683,3,4771.9204,0,80.1093,2), @(1593.5439,2,1689.5828,0,80.1093,4),
    @(1153.4952,1,175.1951,0,80.1093,2), @(441.7464,3,500.9032,1,81.55,6),
    @(1042.9194,3,177.4498,-1,80.1093,2), @(912.3460,2,710.9622,1,80.1093,4),
    @(1243.4669,2,296.5646,-1,80.1093,2), @(1225.5174,5,247.4120,0,80.1093,2),
    @(162.0040,1,106.5062,0,80.1093,4), @(587.3088,2,264.1713,0,80.1093,6),
    @(76.2884,1,66.7509,-1,80.1093,2), @(69.2828,1,48.0109,1,80.1093,4)
)
$accepted = 0; $valueLed=0; $countLed=0
foreach ($row in $fixtures) {
    $result = Apply-Claim $row[0] $row[1] $row[2] $row[3] $row[4] @(0,20,60,100,150) $row[5]
    $details=Read-Field $result ThresholdDetails
    $expected=(Read-Field $details SelectedThreshold)*(Read-Field $details InfluenceMultiplier)*(Read-Field $details CalculatingMultiplier)
    Assert-Near (Read-Field $result Threshold) $expected
    if((Read-Field $details SelectedSource) -eq 'Value'){$valueLed++}else{$countLed++}
    if($row[4] -ge $expected){
        if((Read-Field $result Reason).ToString() -ne 'ValueMeetsThreshold'){throw 'Historical replay should apply.'};$accepted++
    } elseif((Read-Field $result Reason).ToString() -ne 'ValueBelowThreshold'){throw 'Historical replay should decline.'}
}
"PASS historical castle fixture: $accepted of $($fixtures.Count) applied; value-led=$valueLed count-led=$countLed"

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
