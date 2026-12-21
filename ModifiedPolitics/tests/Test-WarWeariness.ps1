# Executes production calculation, configuration helpers and the manager's date mutation policy.
$ErrorActionPreference = 'Stop'
$module = Join-Path $PSScriptRoot '../ModifiedPolitics'
$bin = (Resolve-Path "$module/bin/Debug/netstandard2.0").Path
foreach ($name in 'TaleWorlds.Library','TaleWorlds.ObjectSystem','TaleWorlds.Localization','TaleWorlds.Core','TaleWorlds.SaveSystem','TaleWorlds.CampaignSystem') {
    [void][Reflection.Assembly]::LoadFrom("$bin/$name.dll")
}
$a = [Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$calc = $a.GetType('ModifiedPolitics.Models.WarDisposition.Calculation.WarDispositionDailyReturnCalculator',$true)
$rate = $calc.GetMethod('GetWarRate')
function Assert($ok,$message) { if (!$ok) { throw $message } }
function Near($actual,$expected,$epsilon=0.00001) { Assert ([Math]::Abs($actual-$expected) -lt $epsilon) "Expected $expected, got $actual" }
function Rate([double]$days,[int]$enemies,[double]$base=0.004,[double]$time=5,[double]$half=200,[double]$enemy=2,[double]$count=3) {
    $rate.Invoke($null,[object[]]@($days,$enemies,$base,$time,$half,$enemy,$count))
}
function Reject([scriptblock]$action) { $rejected=$false; try { & $action | Out-Null } catch { $rejected=$true }; Assert $rejected "Invalid input accepted: $action" }
$rows=@(@(0,1,1.5,1.8,2),@(50,2,3,3.6,4),@(100,2.666667,4,4.8,5.333333),@(200,3.5,5.25,6.3,7),@(400,4.333333,6.5,7.8,8.666667),@(600,4.75,7.125,8.55,9.5),@(1000,5.166667,7.75,9.3,10.333333))
foreach ($row in $rows) { foreach ($n in 1..4) { Near ((Rate $row[0] $n)/0.004) $row[$n] } }
foreach ($w in -100,0,80,100) { Near ((-100-$w)*(Rate 400 2)) ((-100-$w)*0.026) }
Near (Rate 400 0) 0.004
Near (Rate -1 1) 0.004
Assert ((Rate 0.5 1) -gt (Rate 0 1)) 'Fractional days lost'
$previous=0
foreach ($d in 0..2000) { $r=Rate ($d/2.0) 4; Assert ($r -ge $previous -and $r -le 0.072) 'Time monotonicity'; $previous=$r }
foreach ($d in 1,20,200,400,1000) { Assert (((Rate ($d+1) 1)-(Rate $d 1)) -lt ((Rate $d 1)-(Rate ($d-1) 1))) 'Marginal growth not decreasing' }
$previous=0
foreach ($n in 1..100) { $r=Rate 400 $n; Assert ($r -ge $previous) 'Enemy monotonicity'; $previous=$r }
Near (Rate ([double]::MaxValue) ([int]::MaxValue) 1) 1
Near (Rate 400 2 0) 0
foreach ($bad in [double]::NaN,[double]::PositiveInfinity) { Reject { Rate $bad 1 }; Reject { Rate 1 1 $bad } }
Reject { Rate 1 -1 }; Reject { Rate 1 1 1.1 }; Reject { Rate 1 1 0.004 -1 }; Reject { Rate 1 1 0.004 5 0 }; Reject { Rate 1 1 0.004 5 200 2 0 }
'PASS numerical table, bounds, fractional days, monotonicity, saturation and invalid inputs'
$config=$a.GetType('ModifiedPolitics.WarDisposition.Config.WarDispositionConfig',$true)
$optional=$config.GetMethod('Optional',[Reflection.BindingFlags]'Static,NonPublic')
[xml]$xml=Get-Content "$module/ModuleData/war_disposition.xml" -Raw
$node=$xml.WarDispositionConfigs.WarDispositionConfig.DailyReturn.WarWeariness
foreach ($case in @(@('timeMaxBonus',5,$false),@('timeHalfSaturationDays',200,$true),@('enemyMaxBonus',2,$false),@('enemyHalfSaturationCount',3,$true))) {
    Near ($optional.Invoke($null,[object[]]@($node,$case[0],[single]$case[1],$case[2]))) $case[1]
    $old=$node.CloneNode($true); $old.RemoveAttribute($case[0])
    Near ($optional.Invoke($null,[object[]]@($old,$case[0],[single]$case[1],$case[2]))) $case[1]
    foreach ($bad in '-1','NaN','Infinity','','1,5') { $invalid=$node.CloneNode($true); $invalid.SetAttribute($case[0],$bad); Reject { $optional.Invoke($null,[object[]]@($invalid,$case[0],[single]$case[1],$case[2])) } }
    if ($case[2]) { $invalid=$node.CloneNode($true); $invalid.SetAttribute($case[0],'0'); Reject { $optional.Invoke($null,[object[]]@($invalid,$case[0],[single]$case[1],$case[2])) } }
}
$read=$config.GetMethod('ReadWeariness',[Reflection.BindingFlags]'Instance,NonPublic')
$instance=[Activator]::CreateInstance($config)
[void]$read.Invoke($instance,[object[]]@($node))
$configManager=$a.GetType('ModifiedPolitics.WarDisposition.Config.WarDispositionConfigManager',$true)
$active=$configManager.GetField('Instance').GetValue($null)
$configManager.GetMethod('Register').Invoke($active,[object[]]@($instance))
$daily=$calc.GetMethod('GetWarDailyChange',[type[]]@([single],[single],[int]))
foreach ($w in -100,0,80,100) { Near ($daily.Invoke($null,[object[]]@([single]$w,[single]400,2))) ((-100-$w)*0.026) }
foreach ($bad in 'NaN','Infinity','-1','1.1') {
    $invalid=$node.CloneNode($true); $invalid.SetAttribute('rate',$bad)
    Reject { $read.Invoke($instance,[object[]]@($invalid)) }
}
$invalid=$node.CloneNode($true); $invalid.SetAttribute('timeMaxBonus','3e38'); $invalid.SetAttribute('enemyMaxBonus','3e38')
Reject { $read.Invoke($instance,[object[]]@($invalid)) }
$resolve=$calc.GetMethod('ResolveNativeWarDuration',[Reflection.BindingFlags]'Static,NonPublic')
foreach ($case in @(@(400,1000,0,$false,400),@(-1,1000,10,$false,10),@(1002,1000,10,$false,10),@(400,1000,10,$true,10),@([single]::NaN,1000,0,$false,0),@([single]::PositiveInfinity,1000,0,$false,0),@(400,1000,2000,$true,1000))) {
    Near ($resolve.Invoke($null,[object[]]@([single]$case[0],[single]$case[1],[single]$case[2],[bool]$case[3]))) $case[4]
}
'PASS production daily deltas, complete weariness validation and old-save date validation/fallback'
'PASS shipped XML, missing-attribute defaults and invalid XML parameters'
$manager=$a.GetType('ModifiedPolitics.Models.WarDisposition.WarDispositionManager',$true)
$transition=$manager.GetMethod('ApplyWarStateTransition',[Reflection.BindingFlags]'Static,NonPublic')
$dates=[Collections.Generic.Dictionary[TaleWorlds.CampaignSystem.Kingdom,TaleWorlds.CampaignSystem.CampaignTime]]::new()
# Standalone harness has no campaign bootstrap; establish a synthetic native tick/day conversion.
[TaleWorlds.CampaignSystem.CampaignTime].GetField('TimeTicksPerDay',[Reflection.BindingFlags]'Static,Public,NonPublic').SetValue($null,[long]86400000)
$kingdoms=@{}
foreach ($name in 'A','B','C','D') { $kingdoms[$name]=[Runtime.Serialization.FormatterServices]::GetUninitializedObject([TaleWorlds.CampaignSystem.Kingdom]) }
$wars=@{}
$timeline=@(@(0,'A','B',1,0,1),@(100,'A','C',1,100,2),@(200,'A','B',0,200,1),@(300,'A','D',1,300,2),@(400,'A','C',0,400,1),@(500,'A','D',0,-1,0),@(550,'A','B',1,0,1))
foreach ($event in $timeline) {
    $day,$first,$second,$on,$expectedDays,$expectedCount=$event
    $wars["$first$second"]=[bool]$on
    $now=[TaleWorlds.CampaignSystem.CampaignTime]::Days(10000+$day)
    foreach ($side in $first,$second) {
        $count=@($wars.Keys | Where-Object { $_.Contains($side) -and $wars[$_] }).Count
        $args=[object[]]@($dates,$kingdoms[$side],$count,$now)
        [void]$transition.Invoke($null,$args)
        Assert (!$transition.Invoke($null,$args)) 'Duplicate callback changed dates'
        Assert ($dates.ContainsKey($kingdoms[$side]) -eq ($count -gt 0)) 'Bilateral state failed'
    }
    if ($expectedDays -ge 0) { Near ((10000+$day)-$dates[$kingdoms.A].ToDays) $expectedDays 0.002 } else { Assert (!$dates.ContainsKey($kingdoms.A)) 'Peace retained date' }
}
# Partial elimination preserves an ongoing war; removing the last enemy clears the date.
$now=[TaleWorlds.CampaignSystem.CampaignTime]::Days(11000)
$before=$dates[$kingdoms.A]
[void]$transition.Invoke($null,[object[]]@($dates,$kingdoms.A,1,$now))
Assert ($dates[$kingdoms.A] -eq $before) 'Ongoing-war date reset'
[void]$transition.Invoke($null,[object[]]@($dates,$kingdoms.A,0,$now))
[void]$transition.Invoke($null,[object[]]@($dates,$kingdoms.A,1,$now))
Assert ($dates[$kingdoms.A] -eq $now) 'Same-day restart failed'
Near ($calc.GetMethod('GetPeaceDailyChange').Invoke($null,[object[]]@([single]-65,[single]0,0))) 0.325
'PASS bilateral diplomacy timeline, duplicates, partial elimination, full peace, same-day restart and legacy peace formula'
$results=@()
foreach ($initial in -100,-40,0,40,100) { foreach ($n in 1..4) { foreach ($gain in -2,0,1,2,4,6) { foreach ($mode in 'old','new','migrated400') {
    $w=[double]$initial; $minimum=$w; $maximum=$w; $below=$null
    foreach ($day in 1..1000) {
        $r=if ($mode -eq 'old') { 0.004 } else { Rate ($day+$(if ($mode -eq 'migrated400'){400}else{0})) $n }
        $w=[Math]::Clamp($w+(-100-$w)*$r, [double]-100, [double]100)
        $w=[Math]::Clamp($w+$gain, [double]-100, [double]100)
        if ($null -eq $below -and $w -lt 50) { $below=$day }
        $minimum=[Math]::Min($minimum,$w); $maximum=[Math]::Max($maximum,$w)
        Assert ($w -ge -100 -and $w -le 100) 'Simulation escaped bounds'
    }
    $results += [pscustomobject]@{Mode=$mode;Initial=$initial;Enemies=$n;DailyEventGain=$gain;FirstBelow50=$below;Minimum=$minimum;Maximum=$maximum;Final=$w}
} } } }
# Synthetic overlapping-war schedule matches the bilateral event timeline, then remains at war.
foreach ($gain in 0,2,4) {
    $w=80.0; $minimum=$w; $maximum=$w; $below=$null
    foreach ($day in 0..999) {
        $n=if ($day -lt 100) {1} elseif ($day -lt 200) {2} elseif ($day -lt 300) {1} elseif ($day -lt 400) {2} elseif ($day -lt 500) {1} elseif ($day -lt 550) {0} else {1}
        if ($n -gt 0) {
            $duration=if ($day -ge 550) {$day-550} else {$day}
            $w=[Math]::Clamp($w+(-100-$w)*(Rate $duration $n), [double]-100, [double]100)
        } else {
            $change=$calc.GetMethod('GetPeaceDailyChange').Invoke($null,[object[]]@([single]$w,[single]0,($day-500)))
            $w=[Math]::Clamp($w+$change, [double]-100, [double]100)
            if ([Math]::Abs($w) -le 1) {$w=0}
        }
        $w=[Math]::Clamp($w+$gain, [double]-100, [double]100)
        if ($null -eq $below -and $w -lt 50) {$below=$day}
        $minimum=[Math]::Min($minimum,$w); $maximum=[Math]::Max($maximum,$w)
    }
    $results += [pscustomobject]@{Mode='diplomacyTimeline';Initial=80;Enemies='variable';DailyEventGain=$gain;FirstBelow50=$below;Minimum=$minimum;Maximum=$maximum;Final=$w}
}$results | Export-Csv (Join-Path $PSScriptRoot 'WarWearinessSimulation.csv') -Encoding utf8
'PASS 363 synthetic 1000-day simulations; order: daily return, clamp, event gain, clamp'
[xml]$localization=Get-Content "$module/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml" -Raw
$source=Get-Content "$module/WarDisposition/Models/Persistence/WarWearinessDiagnostics.cs" -Raw
foreach ($match in [regex]::Matches($source,'\{=(MP_Weariness_\w+)\}([^"\r\n]+)')) {
    $translated=@($localization.base.strings.string | Where-Object id -eq $match.Groups[1].Value)
    Assert ($translated.Count -eq 1) "Missing or duplicate translation $($match.Groups[1])"
    $english=([regex]::Matches($match.Groups[2].Value,'\{[A-Z]+\}').Value | Sort-Object) -join ','
    $chinese=([regex]::Matches($translated[0].text,'\{[A-Z]+\}').Value | Sort-Object) -join ','
    Assert ($english -eq $chinese) 'Translation placeholders differ'
}
'PASS localization XML and placeholder parity'
'BLOCKED live game: native event delivery, old-save load, save/reload serializer round trip, kingdom elimination and peace recovery require a running campaign'
