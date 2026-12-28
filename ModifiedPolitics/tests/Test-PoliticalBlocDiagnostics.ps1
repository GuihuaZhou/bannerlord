# Static parity checks complement the runtime scope and pipeline assertions.
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../ModifiedPolitics'
$code = Get-Content "$root/PoliticalBloc/Diagnostics/PoliticalBlocDiagnostics.cs" -Raw -Encoding utf8
$settings = Get-Content "$root/Utils/Settings.cs" -Raw -Encoding utf8
$cn = [xml](Get-Content "$root/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml" -Raw -Encoding utf8)
$templates = [regex]::Matches($code + $settings,'\{=(MP_PBV2_\w+|MP_Bloc\w+)\}([^"]*)"')
if ($templates.Count -lt 30 -or $code -match '[\u4e00-\u9fff]') { throw 'Unexpected bloc templates' }
foreach ($match in $templates) {
    $key = $match.Groups[1].Value
    $nodes = $cn.SelectNodes("//string[@id='$key']")
    if ($nodes.Count -ne 1) { throw "Missing or duplicate template $key" }
    $value = $nodes[0].GetAttribute('text')
    $expected = [regex]::Matches($match.Groups[2].Value,'\{\w+\}').Value | Sort-Object
    $actual = [regex]::Matches($value,'\{\w+\}').Value | Sort-Object
    if (($expected -join ',') -ne ($actual -join ',') -or $value -match '[=;；()（）]') { throw "Template mismatch $key" }
}
$behavior = Get-Content "$root/PoliticalBloc/Behaviors/PoliticalBlocBehavior.cs" -Raw
foreach ($event in 'OnSessionLaunchedEvent','WeeklyTickEvent','TickEvent','KingdomCreatedEvent','KingdomDestroyedEvent',
    'OnClanDestroyedEvent','OnClanChangedKingdomEvent','OnMercenaryServiceStartedEvent','OnMercenaryServiceEndedEvent',
    'OnClanLeaderChangedEvent','RulingClanChanged','KingdomDecisionConcluded','KingdomDecisionCancelled') {
    if ([regex]::Matches($behavior, "CampaignEvents\.$event\.AddNonSerializedListener").Count -ne 1) { throw $event }
}
if ($settings -notmatch 'LogAllKingdomBlocs\s*\{ get; set; \} = true;' -or
    $settings -notmatch 'LogBlocCalculations\s*\{ get; set; \}\s*\r?\n' -or
    $settings -notmatch 'LogBlocDecisionDetails\s*\{ get; set; \}\s*\r?\n') { throw 'Log defaults changed' }
Write-Output 'PASS XML distribution, event uniqueness, log defaults and localized template parity'
