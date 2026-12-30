# Fourth-tier contracts and the production payment-plan seams. Native actions and Gauntlet rendering require game evidence.
$ErrorActionPreference = 'Stop'
$module = Join-Path $PSScriptRoot '../ModifiedPolitics'
$bin = (Resolve-Path "$module/bin/Debug/netstandard2.0").Path
foreach ($name in 'TaleWorlds.Library','TaleWorlds.ObjectSystem','TaleWorlds.Core','TaleWorlds.CampaignSystem') {
    [void][Reflection.Assembly]::LoadFrom("$bin/$name.dll")
}
$assembly = [Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$static = [Reflection.BindingFlags]'Static,NonPublic'
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
function Model($name) { $assembly.GetType("ModifiedPolitics.SettlementAllocation.Models.$name",$true) }
function Domain($name) { $assembly.GetType("ModifiedPolitics.SettlementAllocation.Domain.$name",$true) }
function Read($value,$name) { $value.GetType().GetProperty($name,$instance).GetValue($value) }
function Equal($actual,$expected) { if ($actual -ne $expected) { throw "Expected '$expected', got '$actual'" } }
function Reject([scriptblock]$action) {
    $failed = $false
    try { & $action | Out-Null } catch { $failed = $true }
    if (!$failed) { throw 'Expected rejected input' }
}
$tiers = Model SettlementVoteCostModel
$tier = $tiers.GetMethod('TierForLimit',$static)
$native = $tiers.GetMethod('ToNativeCompatibilityWeight',$static)
foreach ($case in @(@(19.999,0),@(20,1),@(59.999,1),@(60,2),@(99.999,2),@(100,3),@(149.999,3),@(150,4),@(1000,4))) {
    Equal ($tier.Invoke($null,[object[]]@([double]$case[0]))) $case[1]
}
Reject { $tier.Invoke($null,[object[]]@([double]::NaN)) }
Reject { $tier.Invoke($null,[object[]]@([double]::PositiveInfinity)) }
Reject { $native.Invoke($null,[object[]]@(5)) }
foreach ($weight in 0..4) { Equal ([int]$native.Invoke($null,[object[]]@($weight))) @(1,2,3,4,4)[$weight] }
$fourth = (Model SettlementVoteCostModel).GetMethod('PriceFourth',$static)
foreach ($case in @(@(0,150),@(-0.3,105),@(-0.217,117))) {
    Equal ($fourth.Invoke($null,[object[]]@([single]$case[0]))) $case[1]
}
foreach ($bonus in [single]::NaN,[single]::PositiveInfinity,-1,-2) {
    Reject { $fourth.Invoke($null,[object[]]@([single]$bonus)) }
}
'PASS fourth tier boundaries, float perk quotes and defined native enum adapter'

$resolve = Model SettlementResolutionModel
$ordinary = $resolve.GetMethod('OrdinaryPayment',$static)
foreach ($case in @(@(150,$true,$false,150),@(150,$false,$false,75),@(105,$true,$false,105),@(105,$false,$false,52),@(105,$false,$true,0))) {
    Equal ($ordinary.Invoke($null,[object[]]@($case[0],$case[1],$case[2]))) $case[3]
}
$fallbackPay = $resolve.GetMethod('FallbackPayment',$static)
foreach ($case in @(@(100,235,80.9,80,0),@(100,235,180,100,80),@(100,235,0,0,0),@(100,235,[double]::MaxValue,100,235))) {
    $paid = $fallbackPay.Invoke($null,[object[]]@($case[0],$case[1],[double]$case[2]))
    Equal $paid.Item1 $case[3]; Equal $paid.Item2 $case[4]
}
$clans = foreach ($id in 'A','B','C','D') {
    $clan = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([TaleWorlds.CampaignSystem.Clan])
    $clan.StringId = $id
    $clan
}
$a,$b,$c,$d = $clans
$rowType = Domain SettlementRulingEvaluation
$ctor = $rowType.GetConstructors($instance)[0]
function Row($clan,$ruling,$ordinary,$stock,$blocked=$null,$overriding=$false,$baseline=0,$paidRuling=$null,$paidOrdinary=$null,$fallback=$false,$investment=150) {
    $ctor.Invoke([object[]]@($clan,$overriding,[long]$investment,[double]$ruling,[int]$ruling,[int]$ordinary,
        [double]$stock,$blocked,$null,[double]0,[int]$baseline,$paidRuling,$paidOrdinary,$fallback,100,$false,[double]0,$null))
}
$listType = [Collections.Generic.List`1].MakeGenericType($rowType)
$fallback = $resolve.GetMethod('ApplyLowInfluenceFallback',$static)
$rows = [Activator]::CreateInstance($listType)
$rows.Add((Row $b 235 100 80.9 'InsufficientInfluence'))
$rows.Add((Row $a 500 100 80.9 'AiRelativeLimit' $true))
[void]$fallback.Invoke($null,[object[]]@($rows,[TaleWorlds.CampaignSystem.Clan[]]@($b)))
Equal (Read $rows[0] IsLowInfluenceFallback) $true
Equal (Read $rows[0] IsOverride) $false
Equal (Read $rows[0] PayableOrdinaryCost) 80
Equal (Read $rows[0] PayableRulingCost) 0
Equal (Read $rows[0] OrdinaryRelief) 20
Equal (Read $rows[0] RulingRelief) 235
Equal (Read $rows[1] Blocked) 'AiRelativeLimit'
# Any fully selectable option prevents relief, even if the council is unaffordable.
$rows = [Activator]::CreateInstance($listType)
$rows.Add((Row $b 235 0 80 'InsufficientInfluence'))
$rows.Add((Row $a 50 0 80))
[void]$fallback.Invoke($null,[object[]]@($rows,[TaleWorlds.CampaignSystem.Clan[]]@($b)))
Equal (Read $rows[0] IsLowInfluenceFallback) $false
# Stable tie: total fee, then nominal investment, then ordinal ID, independent of input order.
foreach ($reverse in $false,$true) {
    $rows = [Activator]::CreateInstance($listType)
    $candidates = if ($reverse) { @($c,$b) } else { @($b,$c) }
    foreach ($clan in $candidates) { $rows.Add((Row $clan 235 0 0 'InsufficientInfluence')) }
    [void]$fallback.Invoke($null,[object[]]@($rows,[TaleWorlds.CampaignSystem.Clan[]]@($b,$c)))
    Equal (Read ($rows | Where-Object { Read $_ IsLowInfluenceFallback }) Candidate) $b
}
# Structural and permission failures cannot become relief.
$rows = [Activator]::CreateInstance($listType)
$rows.Add((Row $a 235 0 0 'KingOverrideDisallowed' $true))
[void]$fallback.Invoke($null,[object[]]@($rows,[TaleWorlds.CampaignSystem.Clan[]]@()))
Equal (Read $rows[0] IsLowInfluenceFallback) $false
'PASS ordinary settlement, fractional/zero/large stock, deterministic relief and no arbitrary override'

$build = $resolve.GetMethod('BuildCosts',$static)
$charges = [Collections.Generic.Dictionary[TaleWorlds.CampaignSystem.Clan,int]]::new()
$charges.Add($b,52)
$plan = $build.Invoke($null,[object[]]@($charges,$a,(Row $a 235 0 1000)))
Equal $plan.Count 2; Equal $plan[$a] 235; Equal $plan[$b] 52; Equal $charges.ContainsKey($a) $false
$charges.Add($a,100)
$plan = $build.Invoke($null,[object[]]@($charges,$a,(Row $a 235 100 1000)))
Equal $plan[$a] 335
$charges[$a] = 80
$relief = Row $a 235 100 80.9 $null $false 235 0 80 $true
$plan = $build.Invoke($null,[object[]]@($charges,$a,$relief))
Equal $plan[$a] 80
$matches = $rowType.GetMethod('MatchesQuote',$instance)
Equal ($matches.Invoke($relief,[object[]]@($relief))) $true
Equal ($matches.Invoke($relief,[object[]]@((Row $a 235 100 81 $null $false 235 0 81 $true)))) $false
Equal ($matches.Invoke($relief,[object[]]@((Row $a 235 100 80.9 $null $false 235 0 80 $false)))) $false
$blocked = (Model SettlementOverrideCostModel).GetMethod('Blocked',$static)
Equal ($blocked.Invoke($null,[object[]]@($false,$true,$false,500,100,[double]600,0))) $null
Equal ($blocked.Invoke($null,[object[]]@($true,$true,$false,1430,100,[double]10000,1415))) 'AiAbsoluteLimit'
Equal ($blocked.Invoke($null,[object[]]@($true,$false,$true,0,0,[double]0,0))) 'KingOverrideDisallowed'
'PASS sole combined payment plan, unavoidable fees versus increment, and stale relief quote rejection'

$voteType = Domain ClanVote
$voteCtor = $voteType.GetConstructors($instance)[0]
function Vote($voter,$target,$weight,$price) { $voteCtor.Invoke([object[]]@($voter,$target,$price,$weight,$null)) }
function VoteArray($items) { $array = [Array]::CreateInstance($voteType,$items.Count); for($i=0;$i -lt $items.Count;$i++){ $array[$i]=$items[$i] }; return ,$array }
$validate = $resolve.GetMethod('ValidateVotes',$static)
$eligible = [TaleWorlds.CampaignSystem.Clan[]]@($a,$b,$c)
$claimants = [TaleWorlds.CampaignSystem.Clan[]]@($a,$b)
$votes = VoteArray @((Vote $a $a 4 105),(Vote $b $b 3 100),(Vote $c $null 0 0))
$checked = $validate.Invoke($null,[object[]]@($eligible,$claimants,$claimants,$votes))
Equal $checked.Item1[$a] 150; Equal $checked.Item1[$b] 100; Equal $checked.Item2.Count 2; Equal $checked.Item3 3
foreach ($invalid in @(
    @((Vote $a $a 5 150)), @((Vote $a $d 4 150)), @((Vote $d $a 4 150)),
    @((Vote $a $a 4 0)), @((Vote $a $a 0 1)), @((Vote $a $a 1 20),(Vote $a $b 4 150))
)) {
    $bad = VoteArray $invalid
    Reject { $validate.Invoke($null,[object[]]@($eligible,$claimants,$claimants,$bad)) }
}
'PASS real four-vote nominal investment and duplicate/unknown/invalid snapshot rejection'

$electionCtor = (Domain SettlementElectionResult).GetConstructors($instance)[0]
$claims = [Array]::CreateInstance((Domain SettlementClaimEvaluation),0)
$cooperation = [Array]::CreateInstance((Domain SettlementCooperation),0)
$fourVotes = VoteArray @((Vote $a $a 4 105),(Vote $b $b 3 100))
$election = $electionCtor.Invoke([object[]]@($null,$claimants,$eligible,$claimants,$fourVotes,$false,$claims,$null,$cooperation,$a))
Equal (Read $election TotalVotes) 7
Equal ((Read $election HighestVoteClans)[0]) $a
$singleVote = Vote $a $a 4 150
$single = $electionCtor.Invoke([object[]]@($null,[TaleWorlds.CampaignSystem.Clan[]]@($a),
    [TaleWorlds.CampaignSystem.Clan[]]@($a),[TaleWorlds.CampaignSystem.Clan[]]@($a),
    (VoteArray @($singleVote)),$false,$claims,$null,$cooperation,$a))
$free = $resolve.GetMethod('GetOrdinaryCost',$static).Invoke($null,[object[]]@($single,$null,$singleVote,$a))
Equal $free.Item1 0; Equal $free.Item3 'SingleEligibleVoter'
# Three light ballots and one full ballot tie by true votes despite 60 versus 100 nominal investment.
$tieVotes = VoteArray @((Vote $a $a 3 100),(Vote $b $b 1 20),(Vote $c $b 1 20),(Vote $d $b 1 20))
$tie = $electionCtor.Invoke([object[]]@($null,$claimants,[TaleWorlds.CampaignSystem.Clan[]]$clans,
    $claimants,$tieVotes,$false,$claims,$null,$cooperation,$a))
Equal (Read $tie HighestVoteClans).Count 2
Equal (Read $tie TotalVotes) 6
'PASS actual four-vote tally, highest-vote ties independent of investment, and no native quote for a sole voter'

# Frozen player self intent uses actual prices; pending tally includes it once, formal submission adds one ballot only.
$highest=(Model SettlementVoteCostModel).GetMethod('HighestPayablePlayerVote',$static)
$discount=[Func[int,int]]{param($w)@(0,14,42,70,105)[$w]}
foreach($case in @(@(105,4),@(104,3),@(13.999,0))){
    $intent=$highest.Invoke($null,[object[]]@($a,[double]$case[0],$discount))
    Equal (Read $intent VoteWeight) $case[1]
}
$seed=$highest.Invoke($null,[object[]]@($a,[double]105,$discount))
$extended=(Domain SettlementElectionResult).GetConstructors($instance)|Where-Object{$_.GetParameters().Count -eq 12}
$aiVotes=VoteArray @((Vote $b $b 3 100))
$pending=$extended.Invoke([object[]]@($null,$claimants,$eligible,$claimants,$aiVotes,$true,$claims,$null,$cooperation,$a,$seed,$null))
Equal (Read $pending TotalVotes) 7
Equal (Read $pending Votes).Count 1
Equal @((Read $pending DisplayVotes)).Count 2
$merge=(Domain SettlementElectionResult).GetMethod('WithPlayerVote',$instance)
Reject {$merge.Invoke($pending,[object[]]@((Vote $a $a 3 70)))}
Reject {$merge.Invoke($pending,[object[]]@((Vote $a $null 0 0)))}
$confirmed=$merge.Invoke($pending,[object[]]@($seed))
Equal (Read $confirmed TotalVotes) 7
Equal (Read $confirmed Votes).Count 2
Reject {$merge.Invoke($confirmed,[object[]]@($seed))}
'PASS player actual-price seeds, pending confirmation tally, fixed-tier service lock and one-time merge'

# Exercise the same production preparation gate with an actual compute counter and coordinator-shaped cache.
$preparation=(Model SettlementElectionPreparationModel).GetMethod('PrepareOnce',$static)
$decision=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([TaleWorlds.CampaignSystem.Election.SettlementClaimantDecision])
$cache=[Collections.Generic.Dictionary`2].MakeGenericType([TaleWorlds.CampaignSystem.Election.SettlementClaimantDecision],(Domain SettlementElectionResult))
$cached=[Activator]::CreateInstance($cache)
$script:preparations=0
$compute=[System.Management.Automation.LanguagePrimitives]::ConvertTo({$script:preparations++;$pending},$preparation.GetParameters()[7].ParameterType)
function Prepare($interactive,$deadline,$ruler,$claimPending,$failed){$preparation.Invoke($null,[object[]]@($interactive,$deadline,$ruler,$claimPending,$failed,$cached,$decision,$compute))}
foreach($noticeAction in 1..8){Equal (Prepare $false $false $false $false $false) $null}
Equal (Prepare $false $true $false $true $false) $null
Equal (Prepare $false $true $true $false $false) $null
Equal (Prepare $true $false $false $false $true) $null
Equal $script:preparations 0
[void](Prepare $true $false $false $false $false)
foreach($redraw in 1..8){[void](Prepare $true $false $false $false $false)}
Equal $script:preparations 1
$cached.Clear() # Represents only the coordinator's existing explicit invalidation boundary.
[void](Prepare $false $true $false $false $false)
Equal $script:preparations 2
'PASS production preparation gate: zero early/claim/forced-ruler/failed calls, one accepted UI preparation, cached reopen, and one unattended deadline'

[xml]$cards = Get-Content -Raw "$module/SettlementAllocation/UI/SettlementElectionOptionItem.xml"
Equal $cards.SelectNodes("//ButtonWidget[@Id='FourthStrength' and @Command.Click='ExecuteFourth' and @IsSelected='@SelectedFourth']").Count 1
Equal $cards.SelectNodes("//DecisionSupportStrengthListPanel[@CurrentIndex='@CurrentSupportWeightIndex']").Count 1
Equal $cards.SelectNodes("//*[@Text='@VoteWeightText']").Count 1
Equal $cards.SelectNodes("//*[@Text='@SponsorVoteWeight']").Count 1
Equal $cards.SelectNodes("//*[@Brush='Kingdom.VoteStrength4.Button']").Count 0
$vmType = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Presentation.SettlementElectionVM',$true)
$cardType = $assembly.GetType('ModifiedPolitics.SettlementAllocation.Presentation.SettlementElectionOptionVM',$true)
$vm = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($vmType)
$card = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($cardType)
$cardType.GetField('_owner',$instance).SetValue($card,$vm)
$cardType.GetField('<Clan>k__BackingField',$instance).SetValue($card,$a)
$vmType.GetField('_selected',$instance).SetValue($vm,$a)
$vmType.GetField('_hasSelection',$instance).SetValue($vm,$true)
foreach ($weight in 0..4) {
    $vmType.GetField('_weight',$instance).SetValue($vm,$weight)
    Equal ($cardType.GetProperty('CurrentSupportWeightIndex').GetValue($card)) @(-1,2,3,4,-1)[$weight]
    Equal ($cardType.GetProperty('SelectedFourth').GetValue($card)) ($weight -eq 4)
}
# Check every localized base template in changed domain files against the packaged CN resource.
[xml]$cn = Get-Content -Raw -Encoding utf8 "$module/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml"
$sources = Get-ChildItem "$module/SettlementAllocation" -Recurse -Filter '*.cs' | ForEach-Object { Get-Content -Raw -Encoding utf8 $_.FullName }
foreach ($match in [regex]::Matches(($sources -join "`n"),'\{=(MP_\w+)\}([^"\r\n]*)')) {
    $nodes = @($cn.SelectNodes("//*[@id='$($match.Groups[1].Value)']"))
    Equal $nodes.Count 1
    $english = [regex]::Matches($match.Groups[2].Value,'\{[A-Z_][A-Z_0-9]*\}').Value | Sort-Object
    $chinese = [regex]::Matches($nodes[0].text,'\{[A-Z_][A-Z_0-9]*\}').Value | Sort-Object
    if ($match.Groups[1].Value -like 'MP_Council*' -and ($match.Groups[2].Value + $nodes[0].text) -match '[\u2190-\u21ff\u2794-\u27bf]|\x2d\x3e') {
        throw "Use plain language for council messages: $($match.Groups[1].Value)"
    }
    Equal ($english -join ',') ($chinese -join ',')
}
'PASS fourth UI bindings, native enum indices, true vote badges, and full domain localization parity'
