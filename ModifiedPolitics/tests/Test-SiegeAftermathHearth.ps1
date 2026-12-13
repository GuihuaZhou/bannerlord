# Run in a fresh PowerShell process after a Debug build. No campaign or save is loaded.
$ErrorActionPreference = 'Stop'
$module = (Resolve-Path "$PSScriptRoot/../ModifiedPolitics").Path
$bin = "$module/bin/Debug/netstandard2.0"
foreach ($name in 'TaleWorlds.Library','TaleWorlds.ObjectSystem','TaleWorlds.Localization','TaleWorlds.Core','TaleWorlds.CampaignSystem') {
    [void][Reflection.Assembly]::LoadFrom("$bin/$name.dll")
}
[void][Reflection.Assembly]::LoadFrom("$module/../../ModifiedArmy/ModifiedArmy/bin/Debug/netstandard2.0/ModifiedArmy.dll")
$a = [Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$ns = 'ModifiedPolitics.SettlementEconomy'
$type = $a.GetType("$ns.Behaviors.SettlementPopulationBehavior",$true)
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$behavior = [Activator]::CreateInstance($type)
$config = [Activator]::CreateInstance($a.GetType("$ns.Config.SettlementEconomyConfig",$true))
$read = $config.GetType().GetMethod('ReadSiegeAftermath',$flags)
$manager = $a.GetType("$ns.Config.SettlementEconomyConfigManager").GetField('Instance').GetValue($null)
$manager.Register($config)
$ledger = $type.GetField('_hearth',$flags).GetValue($behavior)
$apply = $type.GetMethod('OnSiegeAftermathApplied',$flags)
$site = [Runtime.Serialization.FormatterServices]::GetUninitializedObject([TaleWorlds.CampaignSystem.Settlements.Settlement])
$site.Town = [Runtime.Serialization.FormatterServices]::GetUninitializedObject([TaleWorlds.CampaignSystem.Settlements.Town])
function Invoke-Decision([string]$choice, [float]$expected) {
    $action = [Enum]::Parse($apply.GetParameters()[2].ParameterType,$choice)
    $apply.Invoke($behavior,@($null,$site,$action,$null,$null))
    $actual = $behavior.GetHearth($site)
    if ([float]::IsNaN($actual) -or [Math]::Abs($actual-$expected) -gt 0.001 -or
        $behavior.GetRecruitableHearth($site) -ne [Math]::Floor($actual)) { throw "$choice expected $expected, got $actual" }
}
[xml]$xml = Get-Content "$module/ModuleData/settlement_economy.xml" -Raw
$node = $xml.SelectSingleNode('//SiegeAftermath')
if (!$node) { throw 'Missing shipped ratios' }
$read.Invoke($config,@($node))
foreach ($castle in $false,$true) {
    $site.Town.GetType().GetField('_isCastle',$flags).SetValue($site.Town,$castle)
    $stock = if ($castle) {1000} else {3000}
    foreach ($choice in 'ShowMercy','Pillage','Devastate') {
        $ledger[$site] = [float]$stock
        Invoke-Decision $choice ($stock * @{ShowMercy=0.9;Pillage=0.7;Devastate=0.4}[$choice])
    }
}
$read.Invoke($config,[object[]](,$null))
$ledger[$site] = 3000
foreach ($expected in 1200,480,192) { Invoke-Decision Devastate $expected }
Invoke-Decision '99' 192
foreach ($stock in 0,0.1,100.5,10000) {
    $ledger[$site] = [float]$stock
    Invoke-Decision Devastate ($stock * 0.4)
}
foreach ($bad in 'NaN','Infinity','-0.1','1.1','bad','') {
    $node.SetAttribute('PillageHearthLossRatio',$bad)
    try { $read.Invoke($config,@($node)) }
    catch { if ($_.Exception.GetBaseException().Message -match 'PillageHearthLossRatio') { continue }; throw }
    throw "Accepted $bad"
}
$node.SetAttribute('PillageHearthLossRatio','0.25')
$read.Invoke($config,@($node))
$ledger[$site] = 100
Invoke-Decision Pillage 75
foreach ($ratio in 0,1) {
    $node.SetAttribute('PillageHearthLossRatio',[string]$ratio)
    $read.Invoke($config,@($node))
    Invoke-Decision Pillage (75 * (1-$ratio))
}
foreach ($bad in [float]::NaN,[float]::PositiveInfinity,[float]-1) {
    $ledger[$site] = $bad
    $apply.Invoke($behavior,@($null,$site,[Enum]::Parse($apply.GetParameters()[2].ParameterType,'Pillage'),$null,$null))
    if (!$ledger[$site].Equals($bad)) { throw 'Invalid stock overwritten' }
    $ledger[$site] = 100
    $config.GetType().GetProperty('PillageHearthLossRatio').SetValue($config,$bad)
    Invoke-Decision Pillage 100
}
$read.Invoke($config,[object[]](,$null))
Invoke-Decision ShowMercy 90
Invoke-Decision Pillage 63
$site.Town = $null
Invoke-Decision Devastate 63
$apply.Invoke($behavior,@($null,$null,[Enum]::Parse($apply.GetParameters()[2].ParameterType,'Pillage'),$null,$null))
if ($type.GetField('_transactions',$flags).GetValue($behavior).Count) { throw 'Unexpected transaction' }
'PASS siege aftermath ledger, recruitment reads and configuration'
