# Production fertility tests; no Campaign or real save is opened.
$ErrorActionPreference = 'Stop'
$module=Join-Path $PSScriptRoot '../ModifiedFamily'
$bin=(Resolve-Path "$module/bin/Debug/netstandard2.0").Path
foreach ($name in 'TaleWorlds.Library','TaleWorlds.ObjectSystem','TaleWorlds.Localization','TaleWorlds.SaveSystem','TaleWorlds.Core','TaleWorlds.CampaignSystem') {
    [void][Reflection.Assembly]::LoadFrom("$bin/$name.dll")
}
$assembly=[Reflection.Assembly]::LoadFrom("$bin/ModifiedFamily.dll")
$static=[Reflection.BindingFlags]'Static,NonPublic'
function T($name) { $assembly.GetType("ModifiedFamily.Pregnancy.$name",$true) }
function Assert($ok,$message) { if (!$ok) { throw $message } }
function Near($actual,$expected) { Assert ([Math]::Abs($actual-$expected) -lt 0.000001) "Expected $expected, got $actual" }
$pregnancy = (T Models.AiPregnancyChanceModel).GetMethod('Calculate',$static)
function Chance([double]$age,[int]$children,[bool]$perk=$false,[double]$bonus=0.3) {
    $pregnancy.Invoke($null,[object[]]@($age,$children,$perk,$bonus))
}
$expected = @(0.1104,0.019516147,0.007082163,0.00345,0.001974890,0.001251961,0.000851588)
foreach ($children in 0..6) { Near (Chance 25 $children) $expected[$children] }
Near (Chance 18 0) 0.144; Near (Chance 45 0) 0.0144
Near (Chance 17.99 0) 0; Near (Chance 45.01 0) 0
Near (Chance 25 0 $true) 0.14352
foreach ($bad in [double]::NaN,[double]::PositiveInfinity,[double]::NegativeInfinity,-1) { Near (Chance $bad 0) 0; Near (Chance 25 0 $true $bad) 0 }
Near (Chance 25 -1) 0
foreach ($age in 18..45) {
    $previous=2
    foreach ($children in 0..30) { $value=Chance $age $children; Assert ($value -ge 0 -and $value -lt $previous) 'Child monotonicity'; $previous=$value }
}
foreach ($children in 0..6) {
    $previous=2
    foreach ($age in 18..45) { $value=Chance $age $children; Assert ($value -gt 0 -and $value -lt $previous) 'Age monotonicity'; $previous=$value }
}
Assert ((Chance 25 ([int]::MaxValue)) -ge 0) 'Child count overflow'
Near (Chance 25 0 $true ([double]::MaxValue)) 1
'PASS P01-P06: fertility fixtures, boundaries, Virile, monotonicity and invalid/extreme inputs'

# Real native Hero instances with relationship fields initialized without a Campaign.
# Only fixture setup bypasses constructors; production Count reads the actual native getters.
$instance=[Reflection.BindingFlags]'Instance,NonPublic'
function New-HeroFixture {
    $hero=[Runtime.Serialization.FormatterServices]::GetUninitializedObject([TaleWorlds.CampaignSystem.Hero])
    [TaleWorlds.CampaignSystem.Hero].GetField('_children',$instance).SetValue($hero,(New-Object 'TaleWorlds.Library.MBList[TaleWorlds.CampaignSystem.Hero]'))
    return $hero
}
$counter=(T Models.CurrentCoupleChildrenModel).GetMethod('Count',$static)
function Common($mother,$spouse) { $counter.Invoke($null,[object[]]@($mother,$spouse)) }
$mother=New-HeroFixture; $spouse=New-HeroFixture; $former=New-HeroFixture
foreach ($n in 0..3) {
    $mother.Children.Clear()
    foreach ($j in 1..3) { $child=New-HeroFixture; $child.Mother=$mother; $child.Father=$former }
    if ($n -gt 0) { foreach ($j in 1..$n) { $child=New-HeroFixture; $child.Mother=$mother; $child.Father=$spouse } }
    Assert ((Common $mother $spouse) -eq $n) 'Current parent count'
    Near (Chance 32 (Common $mother $spouse)) (@(0.0768,0.0135764502,0.0049267223,0.0024)[$n])
}
foreach ($formerCount in 0,3,6) {
    $mother.Children.Clear()
    if ($formerCount -gt 0) { foreach ($j in 1..$formerCount) { $child=New-HeroFixture; $child.Mother=$mother; $child.Father=$former } }
    Near (Chance 32 (Common $mother $spouse)) 0.0768
}
$mother.Children.Clear()
$child=New-HeroFixture; $child.Mother=$mother; $child.Father=$spouse
$mother.Children.Add($null)
$unknown=New-HeroFixture; $unknown.Mother=$mother
$unrelated=New-HeroFixture; $unrelated.Mother=$former; $unrelated.Father=$spouse; $mother.Children.Add($unrelated)
Assert ((Common $mother $spouse) -eq 1) 'Null, unknown father and mismatched mother excluded'
Assert ((Common $mother $former) -eq 0) 'Changed spouse recomputes count'
Assert ((Common $mother $spouse) -eq 1) 'Returning to same spouse retains common children'
Near (Chance 32 0 $false) 0.0768
Near (Chance 32 0 $true) 0.09984
'PASS T02-T06,T08-T10: actual native Hero relationship getters through production counter; T15 numeric one-bonus policy'
'BLOCKED T07: dead/transferred native Hero lifecycle requires game evidence (counter has no lifecycle filter).'

# Validate the compiled ownership boundary and attributed target without running the game.
$politicsBin=(Resolve-Path "$PSScriptRoot/../../ModifiedPolitics/ModifiedPolitics/bin/Debug/netstandard2.0").Path
$politics=[Reflection.Assembly]::LoadFrom("$politicsBin/ModifiedPolitics.dll")
Assert ($null -eq $politics.GetType('ModifiedPolitics.ClanDevelopment.Patches.NativePregnancyChancePatch')) 'Old political pregnancy patch still compiled'
Assert ($null -eq $politics.GetType('ModifiedPolitics.ClanDevelopment.Models.AiPregnancyChanceModel')) 'Duplicate fertility model still compiled'
Assert (!(@($assembly.GetReferencedAssemblies().Name) -contains 'ModifiedPolitics')) 'Family depends on Politics'
Assert (!(@($politics.GetReferencedAssemblies().Name) -contains 'ModifiedFamily')) 'Politics depends on Family'
$harmony=Join-Path $env:USERPROFILE '.nuget/packages/lib.harmony/2.4.2/lib/net472/0Harmony.dll'
[void][Reflection.Assembly]::LoadFrom($harmony)
Assert ($null -eq $assembly.GetType('ModifiedFamily.Pregnancy.Models.PregnancyEligibilityModel')) 'Obsolete identity gate still compiled'
$patch=T Patches.NativePregnancyChancePatch
$attribute=@($patch.GetCustomAttributes($false) | Where-Object { $_.GetType().Name -eq 'HarmonyPatch' })
Assert ($attribute.Count -eq 1) 'Pregnancy patch not attributed once'
Assert ($attribute[0].info.declaringType -eq [TaleWorlds.CampaignSystem.GameComponents.DefaultPregnancyModel]) 'Wrong pregnancy target type'
Assert ($attribute[0].info.methodName -eq 'GetDailyChanceOfPregnancyForHero') 'Wrong pregnancy target method'
Assert ($attribute[0].info.argumentTypes.Count -eq 1 -and $attribute[0].info.argumentTypes[0] -eq [TaleWorlds.CampaignSystem.Hero]) 'Wrong pregnancy overload'
Assert ($null -eq $patch.GetMethod('TryInstall',$static)) 'Explicit installer restored'
$prefix=$patch.GetMethod('Prefix',$static)
Assert ($prefix.ReturnType -eq [bool] -and $prefix.GetParameters()[2].ParameterType -eq [single].MakeByRefType()) 'Prefix return/result contract changed'
$native=[TaleWorlds.CampaignSystem.GameComponents.DefaultPregnancyModel].GetMethod('GetDailyChanceOfPregnancyForHero',[type[]]@([TaleWorlds.CampaignSystem.Hero]))
Assert ($native.ReturnType -eq [single] -and !$native.IsStatic -and !$native.IsAbstract) 'Native pregnancy signature changed'
[xml]$xml=[IO.File]::ReadAllText((Resolve-Path "$module/ModuleData/Languages/CNs/modifiedfamily-zho-CN.xml"))
$source=[IO.File]::ReadAllText((Resolve-Path "$module/Pregnancy/Diagnostics/PregnancyDiagnostics.cs"))
foreach ($match in [regex]::Matches($source,'\{=(MF_Pregnancy_[^}]+)\}([^"\r\n]+)')) {
    $id=$match.Groups[1].Value; $rows=@($xml.base.strings.string | Where-Object id -eq $id)
    Assert ($rows.Count -eq 1) "Localization ID missing/duplicated: $id"
    $en=@([regex]::Matches($match.Groups[2].Value,'\{([A-Z_]+)\}') | ForEach-Object Value | Sort-Object -Unique)
    $cn=@([regex]::Matches($rows[0].text,'\{([A-Z_]+)\}') | ForEach-Object Value | Sort-Object -Unique)
    Assert (($en -join ',') -eq ($cn -join ',')) "Placeholder mismatch: $id"
}
'PASS single compiled attributed pregnancy entry, unchanged native/Prefix signatures, no cross-module dependency and localization parity'
'BLOCKED T11-T13,T17-T20,T22(live),T23: actual Prefix identities, native contact, saves, conflicts, runtime logging and demographics require game evidence.'

