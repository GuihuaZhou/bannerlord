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


# Every meeting, settlement, and later payment line must be retrievable with one category search.
$source = Get-Content -LiteralPath "$module/SettlementAllocation/Diagnostics/CouncilDiagnostics.cs" -Raw -Encoding utf8
$writes = [regex]::Matches($source, 'ModLogger\.(?!(?:CanWriteToFile|RecordLocalization)\b)\w+\(')
if ($source -notmatch 'ModLogger\.FileDebug\(T\("\{=MP_CouncilLine\}\[Council\] \{V0\}", message\)\)' -or
    @($writes | Where-Object { $_.Value -notmatch 'ModLogger\.File(Debug|Info|Warn)\(' }).Count -ne 0 -or
    $source -notmatch 'PoliticalBlocDiagnostics.Allowed') {
    throw 'Council traces require the categorized Debug sink; submitted negotiation decisions use scoped file-only Debug/Warn.'
}
$line = $cn.SelectSingleNode("//string[@id='MP_CouncilLine']").text
if ($line -cne '[派系分封] {V0}') { throw 'Unexpected council line category' }
$category = $cn.SelectNodes("//string[starts-with(@id,'MP_Council') and contains(@text,'[派系分封]')]")
if ($category.Count -ne 1 -or $category[0].id -ne 'MP_CouncilLine') { throw 'Duplicate council category in a fragment' }
if (!$cn.SelectSingleNode("//string[@id='MP_CouncilWithdrawalReason']").text.StartsWith('[封地分配] ')) {
    throw 'The kingdom withdrawal log lost its allocation category'
}
'PASS categorized council traces, player-kingdom negotiation Debug/Warn and searchable, non-duplicated categories'

# The exact same bloc scope applies before collecting bids and when logging later instalments.
$bloc=$mod.GetType('ModifiedPolitics.PoliticalBloc.Diagnostics.PoliticalBlocDiagnostics',$true)
$allowed=$bloc.GetMethod('Allowed',[Reflection.BindingFlags]'Static,NonPublic')
if ($source -notmatch 'PoliticalBlocDiagnostics\.Visible\(kingdom\)' -or
    $source -match 'LogScope\.PlayerKingdom|LogAllKingdomFiefs|LogBlocDecisionDetails|LogBlocCalculations') {
    throw 'Council file scope or detail level is coupled to the wrong setting'
}
foreach ($all in $true,$false,$true) {
    $settings.LogAllKingdomBlocs=$all
    $settings.LogAllKingdomFiefs=!$all
    foreach ($case in @(@('north','north',$true),@('north','south',$all),@('north',$null,$all),@($null,$null,$false))) {
        $actual=$allowed.Invoke($null,[object[]]@($case[0],$case[1],$settings.LogAllKingdomBlocs))
        if ($actual -ne $case[2]) {throw "Unexpected bloc scope for $case, all=$all"}
    }
}
$details=$type.GetProperty('LogFiefCouncilDetails')
$toggle=$details.GetCustomAttributes($false) | Where-Object {$_.GetType().Name -eq 'SettingPropertyBoolAttribute'}
if (!$toggle -or $toggle.RequireRestart -or !$settings.LogFiefCouncilDetails -or
    $source -notmatch 'Enabled && Settings.Instance\?\.LogFiefCouncilDetails == true' -or
    $source -notmatch 'Details && Visible\(kingdom\)') {throw 'Missing independent live council detail switch'}
foreach ($key in 'MP_BlocCouncilDetails','MP_BlocCouncilDetailsHint') {
    if ($cn.SelectNodes("//string[@id='$key']").Count -ne 1) {throw "Missing or duplicate setting $key"}
}
'PASS council scope with and without a player kingdom, independent live detail switch and packaged translations'

$allocation=Get-Content -LiteralPath "$module/SettlementAllocation/Diagnostics/SettlementAllocationDiagnostics.cs" -Raw -Encoding utf8
if ([regex]::Matches($allocation,'\bVoteDistribution\(').Count -ne 2 -or
    $allocation -notmatch 'VoteDistribution\(plan\.Election\);') {throw 'Expected one confirmed ballot distribution'}
if ($allocation -notmatch '"APPLICATIONS", assessments.Count\(row => row.ShouldApply\) \+ \(eligible && playerApplied \? 1 : 0\)' -or
    $allocation -notmatch '"SHORTLIST", result.Simulation.InitialCandidates.Count' -or
    $allocation -notmatch '"FINAL", result.ClaimantClans.Count') {throw 'Application stages no longer use the matching snapshot'}
$summary=$cn.SelectSingleNode("//string[@id='MP_ClaimThresholdSummary']").text
$template=[regex]::Match($allocation,'\{=MP_ClaimThresholdSummary\}([^"]+)').Groups[1].Value
$fields='\{[A-Z_]+\}'
if (([regex]::Matches($template,$fields).Value | Sort-Object) -join ',' -cne
    (([regex]::Matches($summary,$fields).Value | Sort-Object) -join ',')) {throw 'Application template translations disagree'}
'PASS distinct application, shortlist and final counts, matching translations and one distribution at resolution'

# Check the arithmetic used for the diagnostic fields in isolation. No campaign objects or RNG needed.
$policy = $mod.GetType('ModifiedPolitics.SettlementAllocation.Models.CouncilNegotiationModel',$true)
$quote = $policy.GetMethod('QuoteBid',[Reflection.BindingFlags]'Static,NonPublic')
foreach ($case in @(
    # remaining, competing, draw, price, raised, capped
    @(2000, 0, 74, 1000, $false, $false),
    @(2000, 0, 75, 0, $false, $false),
    @(2000, 1200, 1, 1321, $true, $false),
    @(1100, 1200, 1, 1100, $true, $true),
    @(900, [int]::MaxValue, 1, 900, $false, $true)
)) {
    $result = $quote.Invoke($null, [object[]]@($case[0],10000,0,$case[1],0,$false,1,$case[2]))
    if ($result.Item1 -ne $case[3] -or $result.Item2 -ne 75 -or $result.Item3 -ne $case[2] -or
        $result.Item5 -ne $case[4] -or $result.Item6 -ne $case[5]) { throw "Wrong quote diagnostics for $case" }
    if ($result.Item1 -gt 0 -and $result.Item4 -ne 1000) { throw 'Wrong base bid' }
}
'PASS probability threshold, base bid, rival increase and budget cap'

# Expected game decisions must not become warnings merely because an offer was refused.
$offerLevel=$mod.GetType('ModifiedPolitics.SettlementAllocation.Diagnostics.CouncilDiagnostics',$true).GetMethod('OfferLevel',[Reflection.BindingFlags]'Static,NonPublic')
foreach($reason in @('FactionPromiseBinding','FactionAbstentionConstraint','NoFeasibleQuoteWithinBudgetOrIneligible','GiftBelowMinimum','NegotiationBudgetExceeded','NegotiationResourceConflict','PlayerDeclined','CombinationNotImproved','ParticipantIneligible','MeetingUnavailable')){
    if($offerLevel.Invoke($null,[object[]]@($reason)).ToString() -ne 'Debug'){throw "Expected Debug for $reason"}
}
foreach($reason in @('NegotiationInvalidSubmission','NegotiationSearchLimitExceeded','NativeTransferException','UnexpectedInternalFailure')){
    if($offerLevel.Invoke($null,[object[]]@($reason)).ToString() -ne 'Warn'){throw "Expected Warn for $reason"}
}
$refusalBody=[regex]::Match($source,'(?s)internal static string FactionRefusal.*?(?=internal static void Agreement\()').Value
if(!$refusalBody -or $refusalBody -match 'ModLogger\.' -or $refusalBody -notmatch 'MP_NegotiationFactionRefusal'){throw 'Faction refusals must be payloads owned by the merged evaluation, without a duplicate standalone log'}
'PASS expected refusals use Debug; malformed internal requests, search exhaustion and unknown execution failures retain Warn'

# MCM's process singleton needs the game host. Exercise its existing level predicate with
# the real settings object and check the production composition without substituting a singleton.
if($source -notmatch 'NegotiationDetailsEnabled => ModLogger.CanWriteToFile\(LogLevel.Debug\) && Settings.Instance\?\.LogFiefCouncilDetails != false'){
    throw 'Negotiation traces must compose the existing severity and details controls'
}
function Test-DetailsGate {
    $settings.LogFiefCouncilDetails -and $filter.Invoke($null,[object[]]@($settings,[ModifiedPolitics.Tool.LogLevel]::Debug))
}
$settings.EnableFileLogging=$true;$settings.FileMinLogLevel.SelectedIndex=0;$settings.LogFiefCouncilDetails=$true
if(!(Test-DetailsGate)){throw 'Debug/details should enable negotiation calculation traces'}
$settings.LogFiefCouncilDetails=$false
if(Test-DetailsGate){throw 'Existing details switch must suppress calculations'}
$settings.LogFiefCouncilDetails=$true;$settings.FileMinLogLevel.SelectedIndex=1
if(Test-DetailsGate){throw 'Info must suppress calculation traces'}
$settings.FileMinLogLevel.SelectedIndex=0;$settings.EnableFileLogging=$false
if(Test-DetailsGate){throw 'File master switch must suppress calculation traces'}
if($type.GetProperty('NegotiationLogScope')){throw 'No new MCM coverage control is authorized'}
'PASS reused MCM file level, master switch and calculation detail switch; no new MCM option'

$submission = Get-Content "$module/SettlementAllocation/Services/FiefNegotiationService.cs" -Raw
if($submission -notmatch 'Action<string> trace = log.DetailsEnabled \? log.Detail' -or $submission -match 'CouncilDiagnostics.PlayerOffer\('){
    throw 'Player calculations must use correlated Debug details; explicit command results must retain the same context'
}
$logger = Get-Content "$module/Utils/ModLogger.cs" -Raw
if($logger -notmatch '_activeBatch.Append\(line, level >= LogLevel.Warn\)' -or
    $logger -notmatch 'else WriteFileContent\(line \+ Environment.NewLine\)'){
    throw 'Scoped batches must preserve immediate warnings and unscoped writes'
}
foreach($key in 'MP_CouncilActionPerformance','MP_ActionNext','MP_ActionOffer','MP_OfferReasonRewardFulfilled'){
    if($cn.SelectNodes("//string[@id='$key']").Count -ne 1){throw "Missing/duplicate $key"}
}
'PASS correlated player Debug factors, Info summaries, immediate warnings and localized whole-action performance diagnostics'

$context = Get-Content "$module/SettlementAllocation/Diagnostics/NegotiationLogContext.cs" -Raw
if($context -notmatch 'NegotiationLogContext : IDisposable' -or
    $context -notmatch '_write\(_level, Line\(string.Join' -or $context -match 'MP_NegotiationBegin' -or
    $submission -notmatch 'using var log = new NegotiationLogContext'){
    throw 'Each offer must publish one consolidated diagnostic record at its explicit boundary'
}
'PASS scoped diagnostic lifetime publishes one completed evaluation without repeated start/header records'
