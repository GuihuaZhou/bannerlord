# Run in a fresh PowerShell 7 process after a Debug build. Use the restored MCM package from this project.
$module=Join-Path $PSScriptRoot '../ModifiedPolitics'
$ErrorActionPreference='Stop'
$bin=(Resolve-Path "$module/bin/Debug/netstandard2.0").Path
$assets=Get-Content "$module/obj/project.assets.json" -Raw | ConvertFrom-Json -AsHashtable
$pkg=$assets.libraries.Keys | Where-Object {$_ -like 'Bannerlord.MCM/*'} | Select-Object -First 1
$path=$assets.libraries[$pkg].path
$dll=$assets.libraries[$pkg].files | Where-Object {$_ -like 'lib/netstandard2.0/MCMv5.dll'}
$mcm=$assets.packageFolders.Keys | ForEach-Object {Join-Path $_ "$path/$dll"} | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
foreach($name in 'TaleWorlds.Library','TaleWorlds.ObjectSystem','TaleWorlds.Localization','TaleWorlds.CampaignSystem'){[void][Reflection.Assembly]::LoadFrom("$bin/$name.dll")}
[void][Reflection.Assembly]::LoadFrom($mcm)
$mod=[Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$type=$mod.GetType('ModifiedPolitics.Utils.Settings',$true)
$settings=[Activator]::CreateInstance($type)

$property=$type.GetProperty('LogAllKingdomFiefs')
if ($property.PropertyType -ne [bool] -or !$settings.LogAllKingdomFiefs) {throw 'Expected an enabled default for all kingdoms'}
$attributes=$property.GetCustomAttributes($false)
$toggle=$attributes | Where-Object {$_.GetType().Name -eq 'SettingPropertyBoolAttribute'}
if (!$toggle -or $toggle.RequireRestart) {throw 'Expected an MCM toggle with live changes'}
[xml]$cn=Get-Content -Raw -Encoding utf8 "$bin/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml"
foreach ($key in 'MP_LogAllKingdomFiefs','MP_LogAllKingdomFiefs_Desc','MP_ForeignElectionDeadline') {
    if ($cn.SelectNodes("//string[@id='$key']").Count -ne 1) {throw "Missing or duplicated translation $key"}
}
'PASS enabled live MCM toggle and packaged translations'

$diagnostics=$mod.GetType('ModifiedPolitics.SettlementAllocation.Diagnostics.SettlementAllocationDiagnostics',$true)
$scope=$diagnostics.GetMethod('ScopeFor',[Reflection.BindingFlags]'Static, NonPublic')
$playerRealm=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([TaleWorlds.CampaignSystem.Kingdom])
$away=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([TaleWorlds.CampaignSystem.Kingdom])
function Assert-SettlementLogScope($kingdom,$playerKingdom,$expected) {
    $actual=$scope.Invoke($null,[object[]]@($kingdom,$playerKingdom,$settings))
    if ($actual.ToString() -ne $expected) { throw "Expected $expected, got $actual" }
}
foreach ($all in $true,$false,$true) {
    $settings.LogAllKingdomFiefs=$all
    $foreign=if($all){'FileOnly'}else{'Suppressed'}
    Assert-SettlementLogScope $playerRealm $playerRealm 'PlayerKingdom'
    Assert-SettlementLogScope $away $playerRealm $foreign
    Assert-SettlementLogScope $away $null $foreign
    Assert-SettlementLogScope $null $playerRealm 'Suppressed'
    Assert-SettlementLogScope $null $null 'Suppressed'
}
if ($scope.Invoke($null,[object[]]@($away,$null,$null)).ToString() -ne 'FileOnly') {throw 'Wrong default without MCM'}
'PASS player, foreign, unaffiliated and missing kingdom routing across consecutive changes'

# Exercise the actual MCM settings object without an active campaign or any file writes.
$filter=$mod.GetType('ModifiedPolitics.Tool.ModLogger',$true).GetMethod('AllowsFileLevel',[Reflection.BindingFlags]'Static, NonPublic')
foreach ($index in 0,1,2,3,4,5) {
    $settings.FileMinLogLevel.SelectedIndex=$index
    foreach ($level in [Enum]::GetValues([ModifiedPolitics.Tool.LogLevel])) {
        if ($level -eq [ModifiedPolitics.Tool.LogLevel]::Disabled) {continue}
        $enabled=$filter.Invoke($null,[object[]]@($settings,$level))
        if ($enabled -ne ([int]$level -ge $index)) {throw "Wrong file threshold $index for $level"}
    }
}
$settings.FileMinLogLevel.SelectedIndex=0
$settings.EnableFileLogging=$false
if ($filter.Invoke($null,[object[]]@($settings,[ModifiedPolitics.Tool.LogLevel]::Error))) {throw 'File logging disabled'}
'PASS all file severity levels and master switch'
