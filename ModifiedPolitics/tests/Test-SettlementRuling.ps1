# Run with PowerShell 7 after building ModifiedPolitics Debug.
$ErrorActionPreference = 'Stop'
$module = Join-Path $PSScriptRoot '../ModifiedPolitics'
$bin = (Resolve-Path "$module/bin/Debug/netstandard2.0").Path
foreach ($name in 'TaleWorlds.Library', 'TaleWorlds.ObjectSystem', 'TaleWorlds.CampaignSystem', 'TaleWorlds.Core') {
    [void][Reflection.Assembly]::LoadFrom("$bin/$name.dll")
}
$assets = Get-Content -Raw "$module/obj/project.assets.json" | ConvertFrom-Json
$harmony = $assets.libraries.PSObject.Properties | Where-Object Name -like 'Lib.Harmony/*'
$packageRoot = $assets.packageFolders.PSObject.Properties.Name | Where-Object {
    Test-Path (Join-Path $_ "$($harmony.Value.path)/lib/netstandard2.0/0Harmony.dll")
} | Select-Object -First 1
if ($packageRoot) {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $packageRoot "$($harmony.Value.path)/lib/netstandard2.0/0Harmony.dll"))
}
$assembly = [Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$static = [Reflection.BindingFlags]'Static, NonPublic'
$instance = [Reflection.BindingFlags]'Instance, NonPublic'

function Get-Model($name) {
    $assembly.GetType("ModifiedPolitics.SettlementAllocation.Models.$name", $true)
}
function Get-Domain($name) {
    $assembly.GetType("ModifiedPolitics.SettlementAllocation.Domain.$name", $true)
}
function Assert-Equal($actual, $expected) {
    if ($actual -ne $expected) { throw "Expected '$expected', received '$actual'." }
}
function Assert-Near($actual, $expected) {
    if ([double]::IsNaN($actual) -or [Math]::Abs($actual - $expected) -gt 1e-6) {
        throw "Expected $expected, received $actual."
    }
}

$cost = Get-Model SettlementOverrideCostModel
$raw = $cost.GetMethod('Raw', $static)
$price = $cost.GetMethod('Price', $static)
$investment = $cost.GetMethod('Investment', $static)
foreach ($weight in 0..4) {
    Assert-Equal ($investment.Invoke($null,[object[]]@($weight))) @(0,20,60,100,150)[$weight]
}
$mathCases = @(
    @(10,@(0,0),0,0), @(10,@(1000),0,0), @(10,@(500,200,200,100),708,705),
    @(10,@(600,200,200),624,620), @(10,@(100,900),2916,2915),
    @(10,@(100,1350),4290.78478002378,4290), @(10,@(150,1350),4374,4370),
    @(10,@(0,1350),4050,4050), @(10,@(0,900),2700,2700),
    @(10,@(100,100,100,100,100,100,100,100,100,100),756,755),
    @(10,@(150,150,150,150,150,150,150,150,150,150),1134,1130),
    @(10,@(100,300,300,300),1944,1940), @(10,@(0,1500),4500,4500),
    @(19,@(20,20,20,20,20,0,0,0,0),65.6842105263,65),
    @(11,@(100,100,100,100,100,100,100,100,100,100,20),677.9070978264,675)
)
foreach ($case in $mathCases) {
    $value = $raw.Invoke($null,[object[]]@([int]$case[0],[long[]]$case[1],0))
    Assert-Near $value $case[2]
    Assert-Equal ($price.Invoke($null,[object[]]@([double]$value,100,$false))) $case[3]
}
foreach ($case in @(@(0,@(1)),@(1,@(151)),@(1,@(-1,10)))) {
    $rejected = $false
    try { $raw.Invoke($null,[object[]]@([int]$case[0],[long[]]$case[1],0)) } catch { $rejected = $true }
    Assert-Equal $rejected $true
}
# Legal distributions: every candidate's raw is bounded naturally; zero camps and permutations preserve quotes.
$random = [Random]::new(412)
foreach ($run in 1..200) {
    [long[]]$distribution = @(0,0,0,0)
    foreach ($voter in 1..10) { $distribution[$random.Next(4)] += @(0,20,60,100,150)[$random.Next(5)] }
    $total = ($distribution | Measure-Object -Sum).Sum
    foreach ($chosen in 0..3) {
        $value = $raw.Invoke($null,[object[]]@(10,$distribution,$chosen))
        if ($value -lt 0 -or $value -gt 3 * $total + 1e-6) { throw 'Natural raw bound failed' }
        $extended = [long[]]@($distribution + 0)
        Assert-Near ($raw.Invoke($null,[object[]]@(10,$extended,$chosen))) $value
    }
}
# Zeonica: compare the recorded split with the same opposition united behind one claimant.
foreach ($case in @(@(@(150,150,150,150,150,150,150,150,150,60,40,20,20),260),@(@(150,1340),1085))) {
    $value = $raw.Invoke($null,[object[]]@(28,[long[]]$case[0],0))
    Assert-Equal ($price.Invoke($null,[object[]]@([double]$value,70,$false))) $case[1]
}
Assert-Equal ($price.Invoke($null,[object[]]@([double]236,70,$false))) 165
Assert-Equal ($price.Invoke($null,[object[]]@([double]236,70,$true))) 132
Assert-Equal ($price.Invoke($null,[object[]]@([double]1430.26159334126,70,$false))) 1000
'PASS independent camp resistance, 150% participation, natural bounds, invalid input, and discount rounding'
foreach ($case in @(@(4.99,0),@(5,5),@(9.99,5),@(10,10),@(1201,1200))) {
    Assert-Equal ($price.Invoke($null,[object[]]@([double]$case[0],100,$false))) $case[1]
}
Assert-Equal ($price.Invoke($null,[object[]]@([double]128,80,$false))) 100
Assert-Equal ($price.Invoke($null,[object[]]@([double]128,80,$true))) 80
'PASS nominal investment, incremental resistance, skill/policy and rounding'

$blocked = $cost.GetMethod('Blocked', $static)
foreach ($case in @(
    @($true,$true,$false,1200,100,5000,$null),
    @($true,$true,$false,1201,0,100000,'AiAbsoluteLimit'),
    @($true,$true,$false,750,0,3000,'AiRelativeLimit'),
    @($true,$true,$false,745,100,3000,$null),
    @($true,$true,$false,1200,0,4800,'AiRelativeLimit'),
    @($true,$true,$false,0,0,0,$null),
    @($true,$true,$false,0,1,0,'InsufficientInfluence'),
    @($true,$true,$true,1500,0,2000,$null),
    @($true,$true,$true,400,100,500,$null),
    @($true,$true,$true,400,101,500,'InsufficientInfluence'),
    @($true,$false,$true,0,0,0,'KingOverrideDisallowed'),
    @($false,$false,$true,0,0,0,$null)
)) {
    Assert-Equal ($blocked.Invoke($null, [object[]]@($case[0],$case[1],$case[2],$case[3],$case[4],[double]$case[5],[int]$case[3]))) $case[6]
}
$subjective = $cost.GetMethod('SubjectiveCost',$static)
Assert-Near ($subjective.Invoke($null,[object[]]@(0,[double]0,2,-2,2))) 0
Assert-Near ($subjective.Invoke($null,[object[]]@(100,[double]1000,2,-2,2))) 168
Assert-Near ($subjective.Invoke($null,[object[]]@(100,[double]1000,-2,2,-2))) 72
'PASS permissions, AI thresholds, player affordability, and subjective cost'

$politics = Get-Model RulerPoliticalInterestModel
$signed = $politics.GetMethod('SignedRelation',$static)
foreach ($case in @(@(-100,-1),@(-60,-0.5),@(-20,0),@(0,0),@(20,0),@(60,0.5),@(100,1))) {
    Assert-Near ($signed.Invoke($null,[object[]]@([int]$case[0]))) $case[1]
}
$loyal = $politics.GetMethod('LoyaltyTrait',$static)
Assert-Near ($loyal.Invoke($null,[object[]]@($true,$false,$false))) 1
Assert-Near ($loyal.Invoke($null,[object[]]@($true,$true,$false))) 0.5
Assert-Near ($loyal.Invoke($null,[object[]]@($false,$true,$true))) -1
$noble = $politics.GetMethod('NobleWeight',$static)
Assert-Near ($noble.Invoke($null,[object[]]@([double]1.5))) (1.0 / 3)
$conc = $politics.GetMethod('Concentration',$static)
Assert-Near ($conc.Invoke($null,[object[]]@([double]3))) (1.0 / 3)
$threat = $politics.GetMethod('DirectThreat',$static)
foreach ($case in @(@(0.5,0),@(0.75,0.125),@(1,0.4),@(1.25,0.675),@(1.5,0.8),@(2,0.8))) {
    Assert-Near ($threat.Invoke($null,[object[]]@([double]$case[0],[double]1))) $case[1]
}
Assert-Near ($threat.Invoke($null,[object[]]@([double]1,[double]0))) 0.8
Assert-Near ($threat.Invoke($null,[object[]]@([double]0,[double]0))) 0
$support = $politics.GetMethod('Support',$static)
Assert-Near ($support.Invoke($null,[object[]]@([double]800,[double]0.5,[double]1,[double]0,[double]1))) 200
Assert-Near ($support.Invoke($null,[object[]]@([double]800,[double]0.5,[double]1,[double]1,[double]1))) 40
Assert-Near ($support.Invoke($null,[object[]]@([double]800,[double]1,[double]1,[double]0,[double]1))) 0
$capacityIndex = $politics.GetMethod('CapacityIndex',$static)
$capacityAdjustment = $politics.GetMethod('CapacityAdjustment',$static)
foreach($case in @(@(0,-1),@(1,-0.5),@(1.5,-0.25),@(2,0),@(3,0.5),@(4,1))){
    $index=$capacityIndex.Invoke($null,[object[]]@([double]$case[0])); Assert-Near $index $case[1]
    Assert-Near ($capacityAdjustment.Invoke($null,[object[]]@([double]800,[double]$index))) $(if ($index -gt 0) {80*$case[1]} else {400*$case[1]})
}
'PASS loyalty, noble weighting, support and projected threat'

$native = [TaleWorlds.CampaignSystem.Clan]
$ruler = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($native)
$applicant = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($native)
$other = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($native)
$eligible = [TaleWorlds.CampaignSystem.Clan[]]@($applicant,$other)
$voters = [TaleWorlds.CampaignSystem.Clan[]]@($ruler,$applicant,$other)
$electionType = Get-Domain SettlementElectionResult
$electionCtor = $electionType.GetConstructors($instance)[0]
$voteArray = [Array]::CreateInstance((Get-Domain ClanVote),0)
$claimArray = [Array]::CreateInstance((Get-Domain SettlementClaimEvaluation),0)
$cooperationArray = [Array]::CreateInstance((Get-Domain SettlementCooperation),0)
$resolve = Get-Model SettlementResolutionModel
$legal = $resolve.GetMethod('GetLegalRecipients',$static)
foreach ($case in @(
    @([TaleWorlds.CampaignSystem.Clan[]]@(), $null),
    @([TaleWorlds.CampaignSystem.Clan[]]@($applicant), $applicant)
)) {
    $election = $electionCtor.Invoke([object[]]@($null,$eligible,$voters,$case[0],$voteArray,$false,$claimArray,$null,$cooperationArray,$ruler))
    $choices = @($legal.Invoke($null,[object[]]@($election,$ruler)))
    if($case[0].Count -eq 0){
        Assert-Equal $choices.Count 2
        Assert-Equal ($choices -contains $applicant) $true
        Assert-Equal ($choices -contains $other) $true
    } else {
        Assert-Equal $choices.Count 1
        Assert-Equal ([object]::ReferenceEquals($choices[0],$case[1])) $true
    }
    Assert-Equal @($legal.Invoke($null,[object[]]@($election,$null))).Count 0
}
# The ruling must carry the prepared self score even with a negative projected capacity index.
$powerType = $assembly.GetType('ModifiedPolitics.ClanCooperation.Models.ClanPoliticalPowerSnapshot',$true)
$inputType = $assembly.GetType('ModifiedPolitics.ClanCooperation.Models.ClanPoliticalPower',$true)
$dictionaryType = [Collections.Generic.Dictionary`2].MakeGenericType($native,$inputType)
$inputs = [Activator]::CreateInstance($dictionaryType)
$inputs.Add($ruler, $inputType.GetConstructors($instance)[0].Invoke([object[]]@([double]800,[double]2000,4,3)))
$power = $powerType.GetConstructors($instance)[0].Invoke([object[]]@($inputs,[double]450))
$claims = [Array]::CreateInstance((Get-Domain SettlementClaimEvaluation),1)
$claims[0] = (Get-Domain SettlementClaimEvaluation).GetConstructors($instance)[0].Invoke([object[]]@(
    $ruler,[double]185.75,4,150,[Enum]::Parse((Get-Domain SettlementClaimReason),'Applied'),$null))
$royal = [TaleWorlds.CampaignSystem.Clan[]]@($ruler)
$selfElection = $electionCtor.Invoke([object[]]@($null,$royal,$royal,$royal,$voteArray,$false,$claims,$power,$cooperationArray,$ruler))
$interest = $politics.GetMethod('Evaluate',$static).Invoke($null,[object[]]@($selfElection,$ruler,$ruler,$false,$false,$false,$null))
Assert-Near ($interest.GetType().GetProperty('Benefit',$instance).GetValue($interest)) 185.75
Assert-Near ($interest.GetType().GetProperty('CapacityAdjustment',$instance).GetValue($interest)) 0
'PASS ruler uses prepared willingness exactly once without an additional capacity penalty'

# Replay the persisted XML through the real ruler evaluator. A lost claim makes the AI's self-award throw.
$ruler.StringId = 'council_ruler'
$archiveType = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Persistence.CouncilArchive',$true)
$record = $archiveType.GetMethod('Snapshot',$static).Invoke($null,[object[]]@($selfElection,'realm','town'))
$reloaded = $archiveType.GetMethod('Restore',$static).Invoke($null,[object[]]@(
    $record.ToString(),$null,$royal,$royal,$power,$false,$null,$ruler))
$reloadedInterest = $politics.GetMethod('Evaluate',$static).Invoke($null,[object[]]@(
    $reloaded,$ruler,$ruler,$false,$false,$false,$null))
Assert-Near ($reloadedInterest.GetType().GetProperty('Benefit',$instance).GetValue($reloadedInterest)) 185.75
'PASS saved AI ruler application survives a council XML round trip'

$evaluationType = Get-Domain SettlementRulingEvaluation
$rowCtor = $evaluationType.GetConstructors($instance)[0]
$rows = [Array]::CreateInstance($evaluationType,2)
$rows[0] = $rowCtor.Invoke([object[]]@($ruler,$true,[long]100,[double]128,120,0,[double]2000,'AiAbsoluteLimit',$null,[double]0,0,$null,$null,$false,0,$false,[double]0,$null))
$rows[1] = $rowCtor.Invoke([object[]]@($applicant,$false,[long]150,[double]0,0,0,[double]2000,$null,$null,[double]0,0,$null,$null,$false,0,$false,[double]0,$null))
Assert-Equal ([object]::ReferenceEquals($resolve.GetMethod('SelectAi',$static).Invoke($null,[object[]]@($election,$rows)), $rows[1])) $true
$changedQuote = $rowCtor.Invoke([object[]]@($applicant,$false,[long]150,[double]0,0,1,[double]2000,$null,$null,[double]0,0,$null,$null,$false,0,$false,[double]0,$null))
$matches = $evaluationType.GetMethod('MatchesQuote',$instance)
Assert-Equal ($matches.Invoke($rows[1],[object[]]@($rows[1]))) $true
Assert-Equal ($matches.Invoke($rows[1],[object[]]@($changedQuote))) $false
'PASS candidate/fallback eligibility, blocked-option scan, and changed displayed quote'

[xml]$translations = Get-Content -Raw -Encoding utf8 "$module/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml"
$source = (Get-Content -Raw "$module/SettlementAllocation/Diagnostics/SettlementAllocationDiagnostics.cs") +
    (Get-Content -Raw "$module/SettlementAllocation/Presentation/SettlementElectionVM.cs")
foreach ($id in 'MP_ResolutionPlanned','MP_ResolutionCandidate','MP_ResolutionFallback','MP_ResolutionNoVotes',
    'MP_ElectionRulingQuoteChanged','MP_ElectionOverridesCouncil','MP_ElectionRulerFallback') {
    $nodes = @($translations.SelectNodes("//*[@id='$id']"))
    $english = [regex]::Match($source, ('\{=' + $id + '\}([^"]*)'))
    Assert-Equal $nodes.Count 1
    Assert-Equal $english.Success $true
    $baseFields = [regex]::Matches($english.Groups[1].Value, '\{[A-Z_]+\}').Value | Sort-Object
    $translatedFields = [regex]::Matches($nodes[0].text, '\{[A-Z_]+\}').Value | Sort-Object
    Assert-Equal ($baseFields -join ',') ($translatedFields -join ',')
}
'PASS localization keys and placeholder parity'
