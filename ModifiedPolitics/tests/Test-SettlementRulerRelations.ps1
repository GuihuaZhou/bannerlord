# Runs production final-camp regressions first, then the shared ruler-only assessment seam.
. "$PSScriptRoot/Test-SettlementRelations.ps1"
$cost=$assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementRulerRelationCostModel',$true)
$assess=$cost.GetMethod('Evaluate',$flags)
function Near($actual,$expected){if([Math]::Abs($actual-$expected) -gt 0.000001){throw "Expected $expected, got $actual"}}
$weight=$cost.GetMethod('Weight',$flags)
foreach($case in @(@(0,0.5),@(0.5,0.5),@(1,1),@(1.5,1.5),@(2,2),@(10,2))){Near ($weight.Invoke($null,[object[]]@([double]$case[0]))) $case[1]}
$everyone=[TaleWorlds.CampaignSystem.Clan[]]@(foreach($i in 0..12){
    $clan=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($clanType)
    $clan.StringId="R$i"
    $hero=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($heroType)
    $hero.StringId='R{0:D2}' -f $i
    $leaders.Add($clan,$hero)
    $clan
})
$ruler,$player=$everyone[0..1]
$claimants=[TaleWorlds.CampaignSystem.Clan[]]@($ruler,$player)
$votes=[Array]::CreateInstance($voteType,13)
for($i=0;$i -lt 13;$i++){
    $target=if($i -eq 0){$ruler}elseif($i -lt 10){$player}else{$null}
    $w=if($i -lt 2){4}elseif($i -lt 10){1}else{0}
    $votes[$i]=$constructor.Invoke([object[]]@($everyone[$i],$target,@(0,20,60,100,150)[$w],$w,$null))
}
$strengths=@(1,1.1739,1.5787,0.5,0.5,1.3485,1.4837,1.1380,0.5,0.5,1,1,1)
$power=[Func[TaleWorlds.CampaignSystem.Clan,double]]{param($clan) $strengths[[Array]::IndexOf($everyone,$clan)]}
$script:baseline=0;$script:reads=0
$reader=[Func[TaleWorlds.CampaignSystem.Clan,int]]{param($clan) $script:reads++;$script:baseline}
$evaluations=$assess.Invoke($null,[object[]]@($everyone,$claimants,$votes,$ruler,$claimants,$player,
    [TaleWorlds.CampaignSystem.Clan[]]@($player),$true,$reader,$power))
Near (Read-Property $evaluations[$player] Cost) 0
Near (Read-Property $evaluations[$ruler] Cost) 148.4505
Assert-Equal $script:reads 9
$details=Read-Property $evaluations[$ruler] Details
$playerDetail=$details|Where-Object{[object]::ReferenceEquals((Read-Property $_ Clan),$player)}
Assert-Equal (Read-Property $playerDetail BaselineDelta) -4
Assert-Equal (Read-Property $playerDetail CandidateDelta) -10
foreach($supporter in $details|Where-Object{![object]::ReferenceEquals((Read-Property $_ Clan),$player)}){
    Assert-Equal (Read-Property $supporter BaselineDelta) -6
    Assert-Equal (Read-Property $supporter CandidateDelta) -9
}
Near (286.9846 - 160.9137659 - (Read-Property $evaluations[$ruler] Cost)) -22.3796659
'PASS weights, one actual read per relevant pair, and synthetic 148.4505 / -22.3796659 balance fixture'

# Compare every ruler pair against the full production plan, including missing pairs and ±100 clipping.
foreach($town in $true,$false){foreach($before in 0,98,-98,100,-100){
    $script:baseline=$before
    $evaluations=$assess.Invoke($null,[object[]]@($everyone,$claimants,$votes,$ruler,$claimants,$player,
        [TaleWorlds.CampaignSystem.Clan[]]@($player),$town,$reader,$power))
    foreach($recipient in $claimants){
        $full=@($calculate.Invoke($null,[object[]]@($claimants,$votes,$ruler,$recipient,$town,($recipient -ne $player),$resolver)))
        foreach($detail in (Read-Property $evaluations[$recipient] Details)){
            $hero=$leaders[(Read-Property $detail Clan)]
            $row=$full|Where-Object{
                ([object]::ReferenceEquals((Read-Property $_ First),$leaders[$ruler]) -and [object]::ReferenceEquals((Read-Property $_ Second),$hero)) -or
                ([object]::ReferenceEquals((Read-Property $_ Second),$leaders[$ruler]) -and [object]::ReferenceEquals((Read-Property $_ First),$hero))
            }
            $planned=if($row){Read-Property $row Delta}else{0}
            $expected=$model.GetMethod('ClampTarget',$flags).Invoke($null,[object[]]@($before,$planned))-$before
            Assert-Equal (Read-Property $detail CandidateDelta) $expected
        }
    }
}}
'PASS O(MN) ruler forecast equals full ordinary/royal/grant plan for all candidates and native relationship boundaries'

# Tied council choices may improve relations with a stronger clan: signed cost is a benefit, not clamped away.
$pairCandidates=[TaleWorlds.CampaignSystem.Clan[]]@($everyone[1],$everyone[2])
$pairVotes=[Array]::CreateInstance($voteType,2)
for($i=0;$i -lt 2;$i++){$pairVotes[$i]=$constructor.Invoke([object[]]@($pairCandidates[$i],$pairCandidates[$i],20,1,$null))}
$zero=[Func[TaleWorlds.CampaignSystem.Clan,int]]{param($clan)0}
$unequal=[Func[TaleWorlds.CampaignSystem.Clan,double]]{param($clan)if([object]::ReferenceEquals($clan,$pairCandidates[0])){0.5}else{2.0}}
$signed=$assess.Invoke($null,[object[]]@($everyone,$pairCandidates,$pairVotes,$ruler,$pairCandidates,$pairCandidates[0],$pairCandidates,$true,$zero,$unequal))
Near (Read-Property $signed[$pairCandidates[0]] Cost) 0
Near (Read-Property $signed[$pairCandidates[1]] Cost) -82.5
$noRead=[Func[TaleWorlds.CampaignSystem.Clan,int]]{throw 'No-council assessment read native relation'}
$none=$assess.Invoke($null,[object[]]@($everyone,$pairCandidates,$pairVotes,$ruler,$pairCandidates,$null,$pairCandidates,$true,$noRead,$unequal))
Near (Read-Property $none[$pairCandidates[1]] Cost) 0
'PASS signed relationship improvements, tied highest votes, and zero-cost no-council path'

# Independent political relation cost affects only Net/ranking, never the actual price quote or payment dictionary.
$evaluationType=$assembly.GetType('ModifiedPolitics.SettlementAllocation.Domain.SettlementRulingEvaluation',$true)
$evaluationCtor=$evaluationType.GetConstructors($members)[0]
$interestType=$assembly.GetType('ModifiedPolitics.SettlementAllocation.Domain.RulerPoliticalInterest',$true)
$interestCtor=$interestType.GetConstructors($members)[0]
$interest=$interestCtor.Invoke([object[]]@([double]0,[double]0,[double]0,0,[double]0,[double]0,[double]0,[double]0,[double]0,[double]20,2,0,[double]2,[double]0,[double]0))
$strongRelation=$signed[$pairCandidates[1]] # signed opportunity benefit of -82.5 from production assessment.
$plain=$evaluationCtor.Invoke([object[]]@($pairCandidates[1],$false,[long]20,[double]100,100,0,[double]1000,$null,$interest,[double]0,100,$null,$null,$false,100,$false,[double]0,$null))
$withRelation=$evaluationCtor.Invoke([object[]]@($pairCandidates[1],$false,[long]20,[double]100,100,0,[double]1000,$null,$interest,[double]0,100,$null,$null,$false,100,$false,[double]0,$strongRelation))
Near (Read-Property $plain Net) 20
Near (Read-Property $withRelation Net) 102.5
Assert-Equal ($evaluationType.GetMethod('MatchesQuote',$members).Invoke($withRelation,[object[]]@($plain))) $true
$resolution=$assembly.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementResolutionModel',$true)
$charges=[Collections.Generic.Dictionary[TaleWorlds.CampaignSystem.Clan,int]]::new()
$paid=$resolution.GetMethod('BuildCosts',$flags).Invoke($null,[object[]]@($charges,$ruler,$withRelation))
Assert-Equal $paid[$ruler] 100
'PASS relation cost changes political Net while MatchesQuote and the actual payment ledger remain unchanged'
