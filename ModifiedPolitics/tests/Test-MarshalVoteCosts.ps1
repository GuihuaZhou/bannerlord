# Use production decision methods and inspect the actual game's AI affordability loop.
$ErrorActionPreference='Stop'
$bin=(Resolve-Path "$PSScriptRoot/../ModifiedPolitics/bin/Debug/netstandard2.0").Path
$h=[Reflection.Assembly]::LoadFrom("$HOME/.nuget/packages/lib.harmony/2.4.2/lib/net$([Math]::Min(10,[Environment]::Version.Major)).0/0Harmony.dll")
foreach($n in 'TaleWorlds.Library','TaleWorlds.ObjectSystem','TaleWorlds.CampaignSystem','ModifiedPolitics'){$asm=[Reflection.Assembly]::LoadFrom("$bin/$n.dll")}
$method=[TaleWorlds.CampaignSystem.Election.KingdomDecision].GetMethod('DetermineSupportOption')
$il=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($method)
$type=$asm.GetType('ModifiedPolitics.HeroOffices.Decisions.MarshalOfficeDecision',$true)
$decision=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($type)
$quote=$type.GetMethod('GetInfluenceCostOfSupportInternal',[Reflection.BindingFlags]'Instance,NonPublic')
$tiers=$quote.GetParameters()[0].ParameterType
foreach($dismissal in $false,$true) {
    $type.GetField('_isDismissal',[Reflection.BindingFlags]'Instance,NonPublic').SetValue($decision,$dismissal)
    foreach($row in @(@('Choose',0),@('StayNeutral',0),@('SlightlyFavor',10),@('StronglyFavor',20),@('FullyPush',30))) {
        $tier=[Enum]::Parse($tiers,$row[0])
        if($quote.Invoke($decision,@($tier)) -ne $row[1]){throw "Wrong marshal price $dismissal $tier"}
    }
}
$patch=$asm.GetType('ModifiedPolitics.HeroOffices.Patches.MarshalSupportThresholdPatch',$true)
$patched=$patch.GetMethod('Transpiler',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,(,$il))
$quotes=@($patched | Where-Object {$_.operand.Name -in 'Threshold','GetInfluenceCostOfSupport'})
if(($quotes.operand.Name -join ',') -ne 'Threshold,Threshold,Threshold,GetInfluenceCostOfSupport'){throw 'Unexpected AI price calls'}
if($patched.Count -ne $il.Count){throw 'Unexpected instruction count'}
for($i=0;$i -lt $il.Count;$i++){
    if($patched[$i].operand.Name -ne 'Threshold' -and ![object]::ReferenceEquals($il[$i],$patched[$i])){throw "Unexpected edit at $i"}
}
$threshold=$type.GetMethod('GetWillingnessThreshold',[Reflection.BindingFlags]'Instance,NonPublic')
$baseCalls=@([HarmonyLib.PatchProcessor]::GetOriginalInstructions($threshold) | Where-Object {
    $_.opcode -eq [Reflection.Emit.OpCodes]::Call -and $_.operand -eq $quote.GetBaseDefinition()
})
if($baseCalls.Count -ne 1){throw 'Expected native base price in AI willingness'}
'PASS marshal appointment and dismissal prices, native willingness and separate affordability'
