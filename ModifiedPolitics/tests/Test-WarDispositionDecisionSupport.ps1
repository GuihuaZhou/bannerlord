# Executes the production scoring methods from the built module.
$ErrorActionPreference = 'Stop'
$bin = Join-Path $PSScriptRoot '../ModifiedPolitics/bin/Debug/netstandard2.0'
$a = [Reflection.Assembly]::LoadFrom((Resolve-Path "$bin/ModifiedPolitics.dll"))
$type = $a.GetType('ModifiedPolitics.Models.WarDisposition.Decisions.WarDispositionDecisionScore', $true)
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$native = $type.GetMethod('NativePreference', $flags)
$combined = $type.GetMethod('Combined', $flags)
$outcome = $type.GetMethod('Outcome', $flags)
function Assert($condition, $message) { if (!$condition) { throw $message } }
function Preference([single]$war, [single]$peace) {
    $native.Invoke($null, [object[]]@($war, $peace, [single]200))
}
function Combined([single]$disposition, [double]$preference) {
    $combined.Invoke($null, [object[]]@($disposition, $preference, [single]30))
}
function Outcome([double]$value, [bool]$war) {
    $outcome.Invoke($null, [object[]]@($value, $war, [double]0, [single]50, [single]2))
}
$previous = -2.0
foreach ($score in -100000,-1936.26,-200,-1,0,1,200,1936.26,100000) {
    $p = Preference $score (-$score)
    Assert ($p -ge -1 -and $p -le 1 -and $p -gt $previous) 'Normalization bounds or monotonicity failed'
    Assert ([Math]::Abs($p + (Preference (-$score) $score)) -lt 1e-12) 'Outcome symmetry failed'
    $previous = $p
    foreach ($d in -100,-45.37,-40,-30,-1,0,1,30,40,100) {
        $c = Combined $d $p
        $war = Outcome $c $true
        $peace = Outcome $c $false
        Assert ($war -ge 0 -and $war -le 200 -and $peace -ge 0 -and $peace -le 200 -and ($war -eq 0 -or $peace -eq 0)) 'Continuous support bounds failed'
        if ($d -le -30) { Assert ($war -eq 0) 'Strong negative inclination selected war' }
        if ($d -gt 30) { Assert ($war -gt 0) 'Strong positive inclination rejected war' }
    }
}
Assert ((Outcome 0 $true) -eq 0 -and (Outcome 0 $false) -eq 0) 'Tie policy failed'
Assert ((Outcome (Combined 0 (Preference 200 0)) $true) -gt 0) 'Neutral disposition lost native preference'
Assert ((Outcome (Combined 0 (Preference 0 200)) $true) -eq 0) 'Neutral disposition lost peace preference'
Assert ((Combined -40 (Preference ([single]::MaxValue) (-[single]::MaxValue))) -le -10) 'Extreme native score overrode disposition'
$p = Preference 1936.26 -1936.26
$c = Combined -45.37 $p
Assert ((Outcome $c $true) -eq 0) 'Reported declaration regression'
"PASS bounds, monotonicity, symmetry, dominance, ties and continuous complementary results"
"Reported example: normalized war score $([Math]::Round(100+100*$p,2)), native contribution $([Math]::Round(30*$p,2)), combined $([Math]::Round($c,2)), continuous preferred support"
[xml]$xml = Get-Content (Join-Path $PSScriptRoot '../ModifiedPolitics/ModuleData/war_disposition.xml') -Raw
Assert ($xml.WarDispositionConfigs.WarDispositionConfig.DecisionSupport.nativeWeight -eq '30') 'Unexpected native weight'
Assert ($xml.WarDispositionConfigs.WarDispositionConfig.DecisionSupport.nativeHalfSaturation -eq '200') 'Unexpected half saturation'
'PASS XML decision defaults'
$probability = $type.GetMethod('Participation', $flags)
$rollMethod = $type.GetMethod('Roll', $flags)
foreach ($row in @(@(0,0),@(10,0.104),@(20,0.352),@(30,0.648),@(40,0.896),@(50,1))) {
    $actual = $probability.Invoke($null,[object[]]@([double]$row[0],[single]50))
    Assert ([Math]::Abs($actual-$row[1]) -lt 1e-10) 'Participation probability table failed'
}
$count = 0
foreach ($i in 0..9999) {
    $key = "DeclareWar|kingdom|proposer|target|clan_$i|123.5"
    $draw = $rollMethod.Invoke($null,[object[]]@($key))
    Assert ($draw -eq $rollMethod.Invoke($null,[object[]]@($key))) 'Unstable draw'
    Assert ($draw -ge 0 -and $draw -lt 1) 'Invalid draw bounds'
    if ($draw -lt 0.352) { $count++ }
    $war = $outcome.Invoke($null,[object[]]@([double]-20,$true,[double]$draw,[single]50,[single]2))
    $peace = $outcome.Invoke($null,[object[]]@([double]-20,$false,[double]$draw,[single]50,[single]2))
    Assert ($war -eq 0 -and ($peace -eq 0 -or $peace -eq 40)) 'Abstention or support mapping failed'
}
Assert ([Math]::Abs($count/10000.0 - 0.352) -lt 0.02) 'Participation distribution failed'
"PASS smooth probability table, stable draws, complementary participation and 10000-clan distribution: $count votes"