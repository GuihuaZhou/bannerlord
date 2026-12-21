# Run from Test-PoliticalBloc.ps1 against the production diagnostics and policy projections.
$staticFlags = [Reflection.BindingFlags]'Static,NonPublic,Public'
function Invoke-Diagnostic($method,[object[]]$arguments) {
    $logType.GetMethod($method,$staticFlags).Invoke($null,$arguments)
}
foreach ($row in @(@('a','a',$true),@('a','b',$false),@('a',$null,$false),@($null,'a',$false),@($null,$null,$false),@('','',$false))) {
    Assert-Equal (Invoke-Diagnostic ShouldLog $row[0,1]) $row[2]
}
foreach ($name in 'Snapshot','Changes','Summary','Matrix','Record','Fields','Header') {
    Assert-Equal ($null -eq $logType.GetMethod($name,[Reflection.BindingFlags]'Instance,Static,NonPublic,Public')) $true
}
Assert-Equal ($diagnostics -match '[\u4e00-\u9fff]') $false
foreach ($template in $templates) {
    $id=$template.Groups[1].Value
    $cn=[string]$xml.SelectSingleNode("//string[@id='$id']").text
    $body=[regex]::Replace($cn,'\{[A-Z]+\}','1')
    if ($id -eq 'MP_PBL_Entry') {$body=$body.Substring($body.IndexOf(']')+1)}
    Assert-Equal ($body -match '[\p{P}\p{S}-[，。]]') $false
    Assert-Equal ($body.Contains('周')) $false
}
$dirty="城·堡 A=1 | bad(id): detail;`r`n at A.B(-0.00001)"
$clean=Invoke-Diagnostic Clean @($dirty)
Assert-Equal ($clean -match '[=|():;\r\n·_]') $false
Assert-Equal ($clean.Contains('-0.00001')) $true
Assert-Equal (Invoke-Diagnostic N @([double]3.843,$null)) '3.843'
Assert-Equal (Invoke-Diagnostic N @([double]3.999999,[Nullable[double]]4)) '3.999999'
Assert-Equal (Invoke-Diagnostic N @([double]-.000002,$null)) '-0.000002'

# Names replace whole IDs, including overlapping IDs in exceptions. Unknown IDs are never shown as labels.
$names=[Collections.Generic.Dictionary[string,string]]::new()
$names.Add('clan_1','First clan')
$names.Add('clan_10','Tenth clan')
$nameText=Invoke-Diagnostic DisplayNames @('clan_1 clan_10 clan_missing bloc:world:99 player_faction',$names)
Assert-Equal ($nameText.Contains('First clan') -and $nameText.Contains('Tenth clan')) $true
Assert-Equal ($nameText -match 'clan_|bloc:|player_faction') $false
$nameWorld=New-World @(25,25) @(1,1) A 100
$nameWorld.Clans['A'].Name='Named clan'
$nameText=Invoke-Diagnostic InputEvidence @($nameWorld,'PoliticalPowerSnapshotUnavailable:clan/A')
Assert-Equal ($nameText.Contains('Named clan')) $true
$nameText=Invoke-Diagnostic InputEvidence @($nameWorld,'PoliticalPartitionUnavailable:missing_internal_identity')
Assert-Equal ($nameText.Contains('missing_internal_identity')) $false

# A rejection must contain only observed gate evidence, with the exact failed threshold.
$x=New-World @(25,25) @(1,1) A 100
$scene=Get-Scene $x
$d=New-Dto BlocDecisionResult
$d.Applicant='B'; $d.Leader='A'; $d.Path='Founding'; $d.Key='test'; $d.Before=$scene
$d.Reason='NoExpectedBenefit'; $d.Gain=3.843
$text=Invoke-Diagnostic Evidence @($x,$d)
Assert-Equal ($text.Contains('3.843') -and $text.Contains('4.000')) $true
Assert-Equal ($text -match 'leader utility|incumbent') $false
$d.Gain=3.999999
Assert-Equal ((Invoke-Diagnostic Evidence @($x,$d)).Contains('3.999999')) $true
$d.Reason='CounterFoundingInsufficient'; $d.Detail='PairPower'
Assert-Equal ((Invoke-Diagnostic Evidence @($x,$d)).Contains('50.000')) $true
$d.Detail='Pressure'
Assert-Equal ((Invoke-Diagnostic Evidence @($x,$d)).Contains('0.250')) $true
$d.Reason='LeaderClanRelationTooLow'; $d.Detail='Reverse'; $d.Stage='Relation'
$x.Observe('A','B',-70,0,$false)
Assert-Equal ((Invoke-Diagnostic Evidence @($x,$d)).Contains('-70')) $true
$d.Reason='SevereMemberCompatibilityConflict'; $d.Detail=$null; $d.Conflict='A'; $d.Stage='Compatibility'
$x.Observe('B','A',20,90,$false)
Assert-Equal ((Invoke-Diagnostic Evidence @($x,$d)).Contains('10')) $true
$x.Clans['B'].Cooldown=2
$d.Reason='RejoinCooldown'
Assert-Equal ((Invoke-Diagnostic Evidence @($x,$d)).Contains([string](2*[TaleWorlds.CampaignSystem.CampaignTime]::DaysInWeek))) $true

# Exercise every actually reachable failure through the real evaluator and new evidence formatter.
$seen=[Collections.Generic.HashSet[string]]::new()
$diagnosticPolicy=Get-BlocType Models.BlocJoinWillingnessModel
foreach ($relation in -90,-60,0,39,100) {
    foreach ($power in 1,10,25,40) {
        $w=New-World @($power,25,20,10) @(1,1,0,1) A $relation
        foreach ($group in @('', 'AC')) {
            $prior=if($group) {Get-Scene $w $group} else {Get-Scene $w}
            foreach ($path in 'Founding','CounterFounding','Join') {
                $key=if($path -eq 'Join') {'A'} else {'test'}
                $decision=$diagnosticPolicy::Evaluate($w,$prior,$path,'B','A',$key)
                $evidence=Invoke-Diagnostic Evidence @($w,$decision)
                Assert-Equal ([string]::IsNullOrWhiteSpace($evidence)) $false
                Assert-Equal ($evidence -match '\{[A-Z]+\}') $false
                [void]$seen.Add($decision.Reason)
            }
        }
    }
}
Write-Output "PASS diagnostic filters, removal of replay and reports, punctuation, localization, threshold precision and $($seen.Count) evaluator outcomes"
