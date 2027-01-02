# Build ModifiedPolitics Debug first. These are pure settlement decisions, not a game/save acceptance test.
$ErrorActionPreference = 'Stop'
$bin = (Resolve-Path "$PSScriptRoot/../ModifiedPolitics/bin/Debug/netstandard2.0").Path
$assembly = [Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$flags = [Reflection.BindingFlags]'Instance, NonPublic'
$static = [Reflection.BindingFlags]'Static, NonPublic'
$itemType = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.NegotiationSupportResult', $true)
$itemCtor = $itemType.GetConstructors($flags)[0]
$evaluate = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.NegotiationSettlementModel', $true).GetMethod('Evaluate', $static)
function Decision($firstDone, $firstMet, $secondDone, $secondMet, $due, $balance) {
    $rows = [Array]::CreateInstance($itemType, 2)
    $rows.SetValue($itemCtor.Invoke([object[]]@($firstDone,$firstMet)),0)
    $rows.SetValue($itemCtor.Invoke([object[]]@($secondDone,$secondMet)),1)
    return $evaluate.Invoke($null, [object[]]@($rows,[long]$due,[long]$balance)).ToString()
}
if ((Decision $true $false $false $false 100 0) -ne 'Waiting') { throw 'Must wait for all related meetings in the agreement phase' }
if ((Decision $true $true $true $false 100 0) -ne 'ConditionsUnmet') { throw 'Incomplete package must not charge' }
if ((Decision $true $true $true $true 100 99) -ne 'Defaulted') { throw 'Insufficient money must default' }
if ((Decision $true $true $true $true 100 100) -ne 'Ready') { throw 'Exact balance should allow settlement' }
if ((Decision $true $true $true $true 0 0) -ne 'Ready') { throw 'Free support requires no funds' }
'PASS phase meeting completion, cancelled or unmet conditions, insufficient-funds default and exact funds'
