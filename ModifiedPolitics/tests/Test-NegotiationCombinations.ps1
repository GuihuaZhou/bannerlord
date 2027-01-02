# Build ModifiedPolitics Debug first; this checks the production combination selector without a campaign.
$ErrorActionPreference = 'Stop'
$bin = (Resolve-Path "$PSScriptRoot/../ModifiedPolitics/bin/Debug/netstandard2.0").Path
$assembly = [Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$flags = [Reflection.BindingFlags]'Instance, NonPublic'
$static = [Reflection.BindingFlags]'Static, NonPublic'
$voteType = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.NegotiationVoteRequirement', $true)
$resourceType = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.NegotiationResourceRequirement', $true)
$candidateType = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.NegotiationCandidate', $true)
$selector = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.NegotiationCombinationModel', $true).GetMethod('Select', $static)
$bounded = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.NegotiationCombinationModel', $true).GetMethod('SelectBounded', $static)
$voteCtor = $voteType.GetConstructors($flags)[0]
$resourceCtor = $resourceType.GetConstructors($flags)[0]
$candidateCtor = $candidateType.GetConstructors($flags)[0]
$identity = $candidateType.GetProperty('Identity', $flags)
function Candidate($name, $target, $resource, $amount) {
    $votes = [Array]::CreateInstance($voteType, 1)
    $votes.SetValue($voteCtor.Invoke([object[]]@('meeting', 'voter', $target)), 0)
    $resources = [Array]::CreateInstance($resourceType, 1)
    $resources.SetValue($resourceCtor.Invoke([object[]]@($resource, [long]$amount)), 0)
    return $candidateCtor.Invoke([object[]]@($name, $votes, $resources))
}
function Select-Names($candidates, $limits, $weights) {
    $typed = [Array]::CreateInstance($candidateType, $candidates.Count)
    for ($i=0; $i -lt $candidates.Count; $i++) { $typed.SetValue($candidates[$i], $i) }
    $available = [Func[object,long]]{ param($key) return [long]$limits[$key] }.GetNewClosure()
    $funcType = [Func`2].MakeGenericType($candidateType.MakeArrayType(), [double])
    $score = { param($rows) $sum=0.0; foreach($row in $rows) { $sum += $weights[$identity.GetValue($row)] }; return $sum }.GetNewClosure() -as $funcType
    $result = $selector.Invoke($null, [object[]]@($typed, $available, $score))
    return @($result | ForEach-Object { $identity.GetValue($_) } | Sort-Object)
}
$a=Candidate 'A' 'one' 'gold' 5
$b=Candidate 'B' 'two' 'gold' 3
$c=Candidate 'C' 'two' 'gold' 3
$result=Select-Names @($a,$b,$c) @{gold=6} @{A=10;B=6;C=6}
if (($result -join ',') -ne 'B,C') { throw "Expected compatible B,C; got $result" }
$result=Select-Names @($b,$c) @{gold=5} @{B=6;C=6}
if ($result.Count -ne 1) { throw 'Shared money exceeded availability' }
$d=Candidate 'D' 'two' 'person' 1
$e=Candidate 'E' 'two' 'person' 1
$result=Select-Names @($d,$e) @{person=1} @{D=6;E=6}
if ($result.Count -ne 1) { throw 'An exclusive person was committed twice' }
$result=Select-Names @($d) @{person=1} @{D=-1}
if ($result.Count -ne 0) { throw 'A losing proposal beat the empty choice' }
$typed = [Array]::CreateInstance($candidateType, 2)
$typed.SetValue($b, 0); $typed.SetValue($c, 1)
$script:reads = 0
$available = [Func[object,long]]{ param($key) $script:reads++; return 6 }
$funcType = [Func`2].MakeGenericType($candidateType.MakeArrayType(), [double])
$joint = { param($rows) if ($rows.Length -eq 0) { return 0.0 }; if ($rows.Length -eq 2) { return 5.0 }; return 8.0 } -as $funcType
$result = $selector.Invoke($null, [object[]]@($typed, $available, $joint))
if ($result.Length -ne 1) { throw 'Nonadditive combination score was ignored' }
if ($script:reads -ne 1) { throw 'Resource availability was not captured once' }
$limited = $false
try { [void]$bounded.Invoke($null, [object[]]@($typed, $available, $joint, [long]1)) }
catch { $limited = $_.Exception.GetBaseException().Message -eq 'NegotiationSearchLimitExceeded' }
if (!$limited) { throw 'Exhausted search must not publish a partial result' }
'PASS compatible shared votes, competing votes, nonadditive combinations, resource snapshot, search limit and abstention'
