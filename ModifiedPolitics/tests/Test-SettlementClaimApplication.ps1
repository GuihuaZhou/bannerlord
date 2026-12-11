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
$evaluate = $model.GetMethods($flags).Where({$_.Name -eq 'Evaluate' -and $_.GetParameters().Count -eq 5})[0]
$threshold = $model.GetMethod('CalculateThreshold',[Reflection.BindingFlags]'Static,NonPublic')
function Read-Field($item,$name) { $item.GetType().GetProperty($name,$flags).GetValue($item) }
function Assert-Near($value,$expected,$tolerance=0.000001) {
    if ([double]::IsNaN($value) -or [Math]::Abs($value-$expected) -gt $tolerance) {
        throw "Expected $expected, received $value"
    }
}
function Get-Threshold($e,$h,$i,$c) {
    $threshold.Invoke($null,[object[]]@([double]$e,[int]$h,[double]$i,[int]$c))
}
foreach ($row in @(@(0,1,0,0,17.5),@(3000,3,0,0,175),@(3000,3,500,0,192.5),
    @(3000,1,500,1,148.225),@(3000,2,500,-1,147.2625),@(0,1,-5,-99,14),
    @(3000,3,0,99,210),@([double]::MaxValue,100,[double]::MaxValue,2,538.2))) {
    Assert-Near (Read-Field (Get-Threshold $row[0] $row[1] $row[2] $row[3]) Final) $row[4]
}
foreach ($h in 1..10) {
    Assert-Near (Read-Field (Get-Threshold 3000 $h 0 0) HoldingsMultiplier) @(0.7,0.85,1,1.05,1.1,1.15)[[Math]::Min($h,6)-1]
}
if ($null -ne (Get-Threshold 0 0 0 0)) { throw 'Landless threshold must be absent.' }
foreach ($bad in @(@(-1,1,0),@(0,-1,0),@([double]::NaN,1,0),@([double]::PositiveInfinity,1,0),
    @([double]::NegativeInfinity,1,0),@(0,1,[double]::NaN),@(0,1,[double]::PositiveInfinity))) {
    try { [void](Get-Threshold $bad[0] $bad[1] $bad[2] 0); throw 'Invalid input accepted.' }
    catch [System.Management.Automation.MethodInvocationException] {
        if ($_.Exception.InnerException -isnot [ArgumentException]) { throw }
    }
}
'PASS threshold formula, holding multipliers, and numeric boundaries'

$ctor = $valueType.GetConstructors($flags)[0]
$script:quoteCalls = [Collections.Generic.List[int]]::new()
$quote = [Func[int,int]]{ param($weight) $script:quoteCalls.Add($weight); return $script:prices[$weight] }
function Apply-Claim($e,$h,$i,$c,$v,$prices=@(0,20,60,100,150)) {
    $script:quoteCalls.Clear()
    $script:prices = $prices
    $value = $ctor.Invoke([object[]]@([single]$v,[single]1,[single]1,$null,[int]$h,[int]$h,[single]$v,[double]$e))
    $evaluate.Invoke($instance,[object[]]@($null,$value,[single]$i,[int]$c,$quote))
}
function Assert-Application($result,$reason,$weight,$cost,$calls,$recorded) {
    if ((Read-Field $result Reason).ToString() -ne $reason -or (Read-Field $result Weight) -ne $weight -or
        (Read-Field $result Cost) -ne $cost -or ($script:quoteCalls -join ',') -ne $calls) {
        throw "Unexpected application outcome or quote order for $reason."
    }
    $attempts = @((Read-Field $result QuoteAttempts) | ForEach-Object {(Read-Field $_ Result).ToString()})
    if (($attempts -join ',') -ne $recorded) { throw "Unexpected quote outcomes: $attempts" }
}
$result = Apply-Claim 3000 3 20 0 174.999
Assert-Application $result ValueBelowThreshold 0 0 '' ''
$result = Apply-Claim 3000 3 0 0 175
Assert-Application $result NoPayablePositiveTier 0 0 '1' 'Unaffordable'
$result = Apply-Claim 0 1 16 0 40 @(0,16,1,100)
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
    @(1532.0683,3,4771.9204,0,80.1093,149.3003,$false),
    @(1593.5439,2,1689.5828,0,80.1093,126.6437,$false),
    @(1153.4952,1,175.1951,0,80.1093,79.7552,$true),
    @(441.7464,3,500.9032,1,81.55,76.8472,$true),
    @(1042.9194,3,177.4498,-1,80.1093,96.9772,$false),
    @(912.3460,2,710.9622,1,80.1093,99.2121,$false),
    @(1243.4669,2,296.5646,-1,80.1093,92.8072,$false),
    @(1225.5174,5,247.4120,0,80.1093,131.3662,$false),
    @(162.0040,1,106.5062,0,80.1093,29.2518,$true),
    @(587.3088,2,264.1713,0,80.1093,67.3539,$true),
    @(76.2884,1,66.7509,-1,80.1093,20.9184,$true),
    @(69.2828,1,48.0109,1,80.1093,24.8930,$true)
)
$accepted = 0
foreach ($row in $fixtures) {
    $result = Apply-Claim $row[0] $row[1] $row[2] $row[3] $row[4]
    Assert-Near (Read-Field $result Threshold) $row[5] 0.0001
    if ($row[6]) {
        Assert-Application $result ValueMeetsThreshold 1 20 '1' 'Accepted'
        $accepted++
    }
    else { Assert-Application $result ValueBelowThreshold 0 0 '' '' }
}
"PASS historical castle fixture: $accepted of $($fixtures.Count) applied; borderline threshold 79.7552, value 80.1093"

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
