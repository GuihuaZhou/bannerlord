# Production-policy reflection tests; live Campaign settlement, save reload and Gauntlet rendering require game evidence.
$ErrorActionPreference = 'Stop'
$module = Join-Path $PSScriptRoot '../ModifiedPolitics'
$bin = (Resolve-Path "$module/bin/Debug/netstandard2.0").Path
foreach ($name in 'TaleWorlds.Library','TaleWorlds.ObjectSystem','TaleWorlds.Localization','TaleWorlds.Core','TaleWorlds.CampaignSystem') {
    [void][Reflection.Assembly]::LoadFrom("$bin/$name.dll")
}
$a = [Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$s = [Reflection.BindingFlags]'Static,NonPublic'
$i = [Reflection.BindingFlags]'Instance,NonPublic'
function T($name) { $a.GetType("ModifiedPolitics.ClanInfluence.$name",$true) }
function Assert($ok,$message) { if (!$ok) { throw $message } }
function Near($actual,$expected,$tolerance=0.000001) { Assert ([Math]::Abs($actual-$expected) -le $tolerance) "Expected $expected, got $actual" }
function Reject([scriptblock]$body) { $rejected=$false; try { & $body | Out-Null } catch { $rejected=$true }; Assert $rejected 'Invalid input accepted' }
$model=T Models.ClanInfluenceDecayModel
function Decay([double]$stock,[double]$threshold,[double]$coefficient=0.02) { $model.GetMethod('CalculateDecay',$s).Invoke($null,[object[]]@($stock,$threshold,$coefficient)) }
$cases=@(@(-100,1500,0),@(0,1500,0),@(1499.9,1500,0),@(1500,1500,0),@(1501,1500,0.0000133333333333),@(1750,1500,0.833333333333333),@(2250,1500,7.5),@(3000,1500,30),@(3000,1750,17.8571428571429),@(4000,2000,40),@(4000,2250,27.2222222222222),@(4000,2500,18),@(4000,3000,6.66666666666667),@(5000,1500,163.333333333333),@(6000,3000,60),@(76500,1500,75000),@(100000,1500,98500))
foreach ($case in $cases) { Near (Decay $case[0] $case[1]) $case[2] }
Near (Decay 4000 1500 0.01) 41.6666666666667
foreach ($threshold in 1500,1750,2000,2250,2500,3000) {
    $previous=0
    foreach ($n in 0..1000) {
        $stock=$threshold*$n/10.0; $d=Decay $stock $threshold
        Assert ($d -ge $previous -and $d -ge 0 -and $d -le [Math]::Max(0,$stock-$threshold)) 'Monotonicity or excess protection failed'
        $previous=$d
    }
    Near (Decay ($threshold+200) $threshold) (4*(Decay ($threshold+100) $threshold))
    $d=Decay ([single]::MaxValue) $threshold
    Assert (![double]::IsInfinity($d) -and ![double]::IsNaN($d)) 'Native maximum stock overflowed'
}
foreach ($bad in 0,-1,[double]::NaN,[double]::PositiveInfinity,1e-100,1e100) { Reject { Decay 4000 $bad }; Reject { Decay 4000 1500 $bad } }
Reject { Decay ([double]::NaN) 1500 }; Reject { Decay ([double]::PositiveInfinity) 1500 }
'PASS M01-M18, monotonicity, quadratic behavior, float maximum and invalid inputs'

$managerType=T Config.ClanInfluenceConfigManager
$manager=$managerType.GetProperty('Instance',$s).GetValue($null)
function Manage($method,[object[]]$parameters=@()) { $managerType.GetMethod($method,$i).Invoke($manager,$parameters) }
function Ready { $managerType.GetProperty('IsReady',$i).GetValue($manager) }
$policy=T Config.InfluenceDecayPolicy
$parse=$policy.GetMethod('Parse',$s)
[xml]$xml=Get-Content "$module/ModuleData/clan_influence.xml" -Raw
$rows=@($xml.ClanInfluenceCultureConfigs.ClanInfluenceCultureConfig)
$expected=@{empire=@(3000,1500);aserai=@(2500,1750);vlandia=@(2250,2000);sturgia=@(2000,1750);khuzait=@(2000,1750);battania=@(1750,1750);nord=@(1500,1500)}
Assert ($rows.Count -eq 7) 'Culture count changed'
function LoadPolicies {
    Manage Clear
    foreach ($row in $rows) { Manage Stage @($parse.Invoke($null,[object[]]@($row,[string]$row.id))) }
    Assert (!(Ready)) 'Staged policies leaked'
    Manage Publish
}
LoadPolicies
foreach ($row in $rows) {
    Near ([double]$row.rulerDecayThreshold) $expected[$row.id][0]; Near ([double]$row.clanDecayThreshold) $expected[$row.id][1]; Near ([double]$row.decayCoefficient) 0.02
}
$evaluate=$model.GetMethod('TryEvaluatePolicy',$s)
function Evaluation($culture,$ruler,$stock) {
    $parameters=[object[]]@([string]$culture,[bool]$ruler,[double]$stock,$null,$null)
    Assert ($evaluate.Invoke($null,$parameters)) "Evaluation rejected: $($parameters[4])"
    return $parameters[3]
}
function Field($obj,$name) { $obj.GetType().GetProperty($name,$i).GetValue($obj) }
Near (Field (Evaluation empire $false 4000) Threshold) 1500
Near (Field (Evaluation empire $true 4000) Decay) 6.66666666666667
Near (Field (Evaluation vlandia $false 4000) Threshold) 2000
Near (Field (Evaluation vlandia $true 4000) Threshold) 2250
foreach ($culture in 'battania','nord') { Near (Field (Evaluation $culture $false 4000) Decay) (Field (Evaluation $culture $true 4000) Decay) }
$parameters=[object[]]@('unknown',$false,[double]4000,$null,$null)
Assert (!$evaluate.Invoke($null,$parameters) -and $parameters[4] -eq 'UnknownKingdomCulture') 'Unknown culture fallback failed'
Reject { Manage Stage @($parse.Invoke($null,[object[]]@($rows[0],'empire'))); Manage Stage @($parse.Invoke($null,[object[]]@($rows[0],'empire'))) }
Manage Clear; Reject { Manage Publish }; Assert (!(Ready)) 'Incomplete policies published'
foreach ($attribute in 'rulerDecayThreshold','clanDecayThreshold','decayCoefficient') {
    foreach ($bad in '0','-1','NaN','Infinity','1,5','1e-100','1e100','') {
        $row=$rows[0].CloneNode($true); $row.SetAttribute($attribute,$bad)
        Reject { $parse.Invoke($null,[object[]]@($row,'empire')) }
    }
}
Reject { $parse.Invoke($null,[object[]]@($rows[0],'vlandia')) }
$edited=$rows[0].CloneNode($true); $edited.SetAttribute('decayCoefficient','0.01')
$editedPolicy=$parse.Invoke($null,[object[]]@($edited,'empire'))
Near (Field $editedPolicy DecayCoefficient) 0.01
LoadPolicies
$scope=$model.GetMethod('IsEligible',$s)
$valid=[object[]]@($true,$true,$true,$true,$false,$true,$true,$false,$true)
Assert ($scope.Invoke($null,$valid)) 'Formal vassal eligibility failed'
foreach ($index in 0..8) { $invalid=$valid.Clone(); $invalid[$index]=!$invalid[$index]; Assert (!$scope.Invoke($null,$invalid)) "Scope guard $index failed" }
'PASS complete XML publication, exact culture thresholds, role/culture switches, fallback and shared eligibility guards'

$apply=$model.GetMethod('TryApply',$s)
foreach ($descriptions in $true,$false) {
    foreach ($case in @(@(12,4000,1500,-71.3333333333),@(12,4000,3000,5.33333333333),@(-4,3000,1500,-34),@(10,1500,1500,10),@(0,3000,1500,-30))) {
        $number=[TaleWorlds.CampaignSystem.ExplainedNumber]::new([single]$case[0],$descriptions,$null)
        $parameters=[object[]]@($number,[double](Decay $case[1] $case[2]),$null)
        Assert ($apply.Invoke($null,$parameters)) "Native additive composition rejected: $($parameters[2])"
        Near $parameters[0].ResultNumber $case[3] 0.00002
        if ($descriptions -and $case[1] -gt $case[2]) { Assert (@($parameters[0].GetLines()).Count -eq (1 + [int]($case[0] -ne 0))) 'Expected base and exactly one decay explanation' }
    }
}
$number=[TaleWorlds.CampaignSystem.ExplainedNumber]::new([single]12,$true,$null)
$number.AddFactor([single]0.2,$null)
$parameters=[object[]]@($number,[double]30,$null)
Assert (!$apply.Invoke($null,$parameters) -and $parameters[2] -eq 'UnsupportedInfluenceComposition') 'Unsupported factor not diagnosed'
Near $parameters[0].ResultNumber $number.ResultNumber
$number=[TaleWorlds.CampaignSystem.ExplainedNumber]::new([single]12,$true,$null)
$number.LimitMin([single]0)
$parameters=[object[]]@($number,[double]30,$null)
Assert (!$apply.Invoke($null,$parameters)) 'Clipping composition was accepted'
Near $parameters[0].ResultNumber 12
# UI/AI calculations receive fresh native results; repeated reads must not accumulate a second charge.
foreach ($read in 1..5) {
    $parameters=[object[]]@([TaleWorlds.CampaignSystem.ExplainedNumber]::new([single]12,$false,$null),[double]30,$null)
    Assert ($apply.Invoke($null,$parameters)) 'Repeated read failed'
    Near $parameters[0].ResultNumber -18
}
Assert ($null -eq $a.GetType('ModifiedPolitics.HeroOffices.Models.OfficeInfluenceModel')) 'Retired office model remains compiled'
Assert ($null -eq $a.GetType('ModifiedPolitics.HeroOffices.Patches.OfficeInfluencePatches')) 'Retired office patch remains compiled'
'PASS real ExplainedNumber additive integration in both modes, unsupported factor preservation and removed office types'

$observation=T Diagnostics.InfluenceDecayObservation
$band=$observation.GetMethod('Band',$s)
foreach ($case in @(@(1500,0),@(1501,1),@(2250,2),@(3000,3))) { Near ($band.Invoke($null,[object[]]@([double]$case[0],[double]1500))) $case[1] }
$e=Evaluation empire $false 4000
$previous=$observation.GetConstructors($i)[0].Invoke([object[]]@($e))
$change=$observation.GetMethod('Change',$s)
Assert ($null -eq $change.Invoke($null,[object[]]@($previous,$e))) 'Repeated observation not suppressed'
Assert ($change.Invoke($null,[object[]]@($previous,(Evaluation empire $true 4000))) -eq 'RoleChanged') 'Role transition missing'
Assert ($change.Invoke($null,[object[]]@($previous,(Evaluation empire $false 1400))) -eq 'ExitedDecay') 'Exit transition missing'
Assert ($change.Invoke($null,[object[]]@($previous,(Evaluation vlandia $false 4000))) -eq 'ThresholdChanged') 'Kingdom culture transition missing'
$filter=(T Diagnostics.ClanInfluenceDiagnostics).GetMethod('ShouldLog',$s)
$k=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([TaleWorlds.CampaignSystem.Kingdom])
$other=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([TaleWorlds.CampaignSystem.Kingdom])
Assert ($filter.Invoke($null,[object[]]@($k,$k))) 'Own kingdom filter failed'
Assert (!$filter.Invoke($null,[object[]]@($other,$k))) 'Foreign kingdom logs leaked'
Assert (!$filter.Invoke($null,[object[]]@($k,$null))) 'Kingdomless logs leaked'
Manage Clear; Assert (!(Ready)) 'Campaign policy clear failed'
'PASS diagnostic band transitions, deduplication, kingdom filter and campaign policy clear'

[xml]$cn=Get-Content "$module/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml" -Raw
$ids=@{}; foreach ($row in $cn.SelectNodes('//string')) { Assert (!$ids.ContainsKey($row.id)) "Duplicate key $($row.id)"; $ids[$row.id]=$row.text }
foreach ($source in Get-ChildItem "$module/ClanInfluence" -Recurse -Filter '*.cs') {
    foreach ($match in [regex]::Matches([IO.File]::ReadAllText($source.FullName),'\{=(MP_Influence\w+)\}([^"\r\n]*)')) {
        Assert ($ids.ContainsKey($match.Groups[1].Value)) "Missing translation $($match.Groups[1].Value)"
        $base=@([regex]::Matches($match.Groups[2].Value,'\{[A-Z_]+\}').Value | Sort-Object)
        $translated=@([regex]::Matches($ids[$match.Groups[1].Value],'\{[A-Z_]+\}').Value | Sort-Object)
        Assert (($base -join ',') -eq ($translated -join ',')) "Placeholder mismatch $($match.Groups[1].Value)"
    }
}
[xml]$manifest=Get-Content "$PSScriptRoot/../SubModule.xml" -Raw
Assert ($null -ne $manifest.SelectSingleNode('//XmlName[@id="ClanInfluenceCultureConfigs" and @path="clan_influence"]')) 'Manifest missing'
Assert (Test-Path "$bin/ModuleData/clan_influence.xml") 'Output resource missing'
$vm=$a.GetType('ModifiedPolitics.SettlementAllocation.Presentation.SettlementElectionVM',$true)
foreach ($price in 20,60,100,150) { Assert ($vm.GetMethod('DisplayVoteQuote',$s).Invoke($null,[object[]]@($price)) -eq [string]$price) 'Vote price display failed' }
[xml]$prefab=Get-Content "$module/SettlementAllocation/UI/SettlementElectionOptionItem.xml" -Raw
Assert (@($prefab.SelectNodes('//*[@SuggestedWidth="96" and @SuggestedHeight="55"]')).Count -eq 4) 'Vote widths differ'
'PASS localization key/placeholder parity, manifest/output resources and widened vote price display'
