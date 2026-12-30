# Standalone formatter checks on fixed records. Never run a meeting, dispatch a campaign event or call the game logger.
# Use a fresh PowerShell 7 process so the test's in-memory language selection stays local.
$ErrorActionPreference='Stop'
$bin=(Resolve-Path "$PSScriptRoot/../ModifiedPolitics/bin/Debug/netstandard2.0").Path
foreach($name in 'TaleWorlds.Library','TaleWorlds.ObjectSystem','TaleWorlds.Localization','TaleWorlds.Core','TaleWorlds.CampaignSystem'){[void][Reflection.Assembly]::LoadFrom("$bin/$name.dll")}
$mod=[Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$static=[Reflection.BindingFlags]'Static,NonPublic,Public'
$instance=[Reflection.BindingFlags]'Instance,NonPublic,Public'
$d=$mod.GetType('ModifiedPolitics.SettlementAllocation.Diagnostics.CouncilDiagnostics')
$dict=[TaleWorlds.Localization.LocalizedTextManager].GetField('_gameTextDictionary',$static).GetValue($null)
[xml]$cn=Get-Content -LiteralPath "$bin/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml" -Raw -Encoding utf8
foreach($node in $cn.SelectNodes('//string')) {$dict[$node.id]=$node.text}
[TaleWorlds.Localization.MBTextManager].GetField('_activeTextLanguageId',$static).SetValue($null,'简体中文')
$line=$d.GetMethod('T',$static)

function Get-LogRecordType([string]$name) { $mod.GetType('ModifiedPolitics.SettlementAllocation.Domain.'+$name,$true) }
function New-LogClan([string]$name) {
    $c=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([TaleWorlds.CampaignSystem.Clan])
    $c.GetType().GetField('<Name>k__BackingField',$instance).SetValue($c, [TaleWorlds.Localization.TextObject]::new($name))
    return $c
}
function Set-LogValue($obj,$field,$value) {
    $obj.GetType().GetField($field,$instance).SetValue($obj,$value)
}
function New-LogVote($from,$to,[int]$influence,[int]$weight) {
    (Get-LogRecordType ClanVote).GetConstructors($instance)[0].Invoke([object[]]@($from,$to,$influence,$weight,$null))
}
$ra=New-LogClan '甲氏族'
$rb=New-LogClan '乙氏族'
$rc=New-LogClan '丙氏族'
$rd=New-LogClan '丁氏族'
$round=[Activator]::CreateInstance((Get-LogRecordType CouncilRoundTrace),$true)
Set-LogValue $round Round 1
$priorType=[System.Collections.Generic.Dictionary`2].MakeGenericType([TaleWorlds.CampaignSystem.Clan],(Get-LogRecordType ClanVote))
$prior=[Activator]::CreateInstance($priorType)
$prior.Add($rc, (New-LogVote $rc $null 0 0))
$prior.Add($rd, (New-LogVote $rd $rb 150 4))
$changes=[Array]::CreateInstance((Get-LogRecordType ClanVote),1)
$changes[0]=New-LogVote $rc $ra 60 2
Set-LogValue $round Changed $changes
Set-LogValue $round Withdrawals ([TaleWorlds.CampaignSystem.Clan[]]@())
Set-LogValue $round Applicants ([TaleWorlds.CampaignSystem.Clan[]]@($ra,$rb))
$entries=$round.GetType().GetField('Details',$instance).GetValue($round)
function Add-LogOffer($from,$to,[int]$amount,[bool]$weekly,[string]$result) {
    $offer=(Get-LogRecordType CouncilOffer).GetConstructors($instance)[0].Invoke([object[]]@($from,$to,$amount,$weekly))
    $trace=[Activator]::CreateInstance((Get-LogRecordType CouncilBidTrace),$true)
    Set-LogValue $trace Sequence ($entries.Count+1)
    if($result){Set-LogValue $trace $result $true}
    $entries.Add($offer,$trace)
    return $trace
}
function Get-LogLines([bool]$calc) {
    $lines=$d.GetMethod('RoundLines',$static).Invoke($null,[object[]]@($round,$prior,$calc))
    foreach ($message in $lines) { $line.Invoke($null,[object[]]@('{=MP_CouncilLine}[Council] {V0}',[object[]]@($message))) }
}
$first=Add-LogOffer $ra $rc 1800 $false Accepted
$second=Add-LogOffer $rb $rc 2400 $false ''
$third=Add-LogOffer $ra $rd 3000 $true NoImprovement
Set-LogValue $round Bids 3
Set-LogValue $round Accepted 1
$basic=@(Get-LogLines $false)
if ($basic.Count -ne 6 -or $basic[0] -notlike '*甲氏族、乙氏族共提出3份报价*' -or
    $basic[1] -notlike '*甲氏族愿向丙氏族一次支付1800*' -or $basic[2] -notlike '*甲氏族愿向丁氏族分三周支付3000*' -or
    $basic[3] -notlike '*乙氏族愿向丙氏族一次支付2400*' -or
    $basic[4] -notlike '*丙氏族暂时接受甲氏族的报价*拒绝了乙氏族的报价*改为给甲氏族投2票*原先弃权*' -or
    $basic[5] -notlike '*丁氏族拒绝了甲氏族的报价*继续给乙氏族投4票*' -or
    ($basic -join '') -match '剩余预算|出价后还剩|金钱加成|主持|\{V\d+\}') {throw 'Basic offer and vote clauses are incomplete or repeated'}
Set-LogValue $first Before ([double]2.5)
Set-LogValue $first Value ([double]2.8)
Set-LogValue $first Bonus ([double]0.4)
Set-LogValue $first Support ([double]2.4)
Set-LogValue $first Relation 25
Set-LogValue $first Chance 81
Set-LogValue $first Roll 45
Set-LogValue $first BaseAmount 1800
Set-LogValue $first Available 10200
Set-LogValue $first RecipientGold 62000
Set-LogValue $first Weight 2
Set-LogValue $first Price 60
Set-LogValue $first Stock ([double]500)
Set-LogValue $first Limit ([double]75)
$detail=@(Get-LogLines $true)
if ($detail[1] -notlike '*可投2票，实际需要60点*') { throw 'Missing support strength' }
if ($detail[1] -notlike '*甲氏族愿向丙氏族*出价概率81%*金钱加成0.4分*计入金钱后才超过原方案*') { throw 'Missing detailed offer reasoning' }
if ($detail[4] -cne $basic[4] -or $detail[5] -cne $basic[5]) {throw 'Details changed response text'}
$re=New-LogClan '戊氏族'
$rf=New-LogClan '己氏族'
$rg=New-LogClan '庚氏族'
$prior.Add($re,(New-LogVote $re $null 0 0))
$prior.Add($rf,(New-LogVote $rf $null 0 0))
$prior.Add($rg,(New-LogVote $rg $ra 20 1))
$fourth=Add-LogOffer $rb $re 600 $false ''
Set-LogValue $fourth Failure ([Enum]::Parse((Get-LogRecordType SupportFailure),'NoInfluence'))
$fifth=Add-LogOffer $rb $rf 700 $true Unattended
$sixth=Add-LogOffer $ra $re 1100 $true Conflict
Set-LogValue $round Bids 6
$busy=@(Get-LogLines $true)
if (($busy -join '') -notlike '*共提出6份报价*4份展开计算过程*' -or
    ($busy -join '') -notlike '*原本选中了甲氏族的报价*协议未生效*没有影响力，无法支持乙氏族*' -or
    ($busy -join '') -notlike '*己氏族因玩家未参与协商*未回应乙氏族的报价*') {throw 'Wrong conflict, no-tier or absent player handling'}
foreach ($amount in 1800,2400,3000,600,700,1100) {
    if (($busy -join '') -notlike "*支付${amount}第纳尔*") {throw "Dropped price $amount"}
}
# Sample each pricing failure with the same offer so the response must identify its actual cause.
$entries.Clear()
$failed=Add-LogOffer $rb $re 600 $false ''
Set-LogValue $round Bids 1
Set-LogValue $round Accepted 0
Set-LogValue $round Changed ([Array]::CreateInstance((Get-LogRecordType ClanVote),0))
Set-LogValue $failed Before ([double]0)
Set-LogValue $failed Stock ([double]12)
Set-LogValue $failed Price 14
Set-LogValue $failed Limit ([double]10)
foreach ($reason in @(@('LowInterest','*合计5分*只愿投入10点影响力*低于一票的标准投入20点*戊氏族不愿为乙氏族*'),
    @('Unaffordable','*仅有12点影响力*实际需要14点*戊氏族影响力余额不足*'),
    @('InvalidQuote','*戊氏族查询支持乙氏族的投票费用时出错*'))) {
    Set-LogValue $failed Failure ([Enum]::Parse((Get-LogRecordType SupportFailure),$reason[0]))
    if ($reason[0] -eq 'LowInterest') {
        Set-LogValue $failed Stock ([double]500)
        Set-LogValue $failed Benefit ([double]4)
        Set-LogValue $failed Bonus ([double]1)
    } else {
        Set-LogValue $failed Stock ([double]12)
    }
    $plainText=(Get-LogLines $true) -join ''
    if($plainText -notlike $reason[1] -or $plainText -like '*合计0分*'){throw $plainText}
}

Set-LogValue $failed Failure ([Enum]::Parse((Get-LogRecordType SupportFailure),'LowInterest'))
Set-LogValue $failed Stock ([double]2000)
Set-LogValue $failed Benefit ([double]-18)
Set-LogValue $failed Bonus ([double]4)
Set-LogValue $failed Limit ([double]0)
$signedText=(Get-LogLines $true) -join ''
if ($signedText -notlike '*合作收益-18分，金钱加成4分，合计-14分*投入0点影响力*戊氏族不愿为乙氏族*') {
    throw $signedText
}

# An applicant may withdraw and an earlier supporter may lose its target without receiving a new bid.
$entries.Clear()
$withdraw=Add-LogOffer $rb $ra 2700 $false Accepted
$prior.Add($ra,(New-LogVote $ra $ra 100 3))
$changes=[Array]::CreateInstance((Get-LogRecordType ClanVote),2)
$changes[0]=New-LogVote $ra $rb 60 2
$changes[1]=New-LogVote $rg $null 0 0
Set-LogValue $round Bids 1
Set-LogValue $round Changed $changes
Set-LogValue $round Withdrawals ([TaleWorlds.CampaignSystem.Clan[]]@($ra))
$exits=@(Get-LogLines $false)
if ($exits[2] -notlike '*甲氏族暂时接受乙氏族的报价*放弃自己的申请*改为给乙氏族投2票*原先自投3票*' -or
    $exits[3] -notlike '*甲氏族退选*庚氏族撤回*1票*改为弃权*') {throw 'Missing withdrawal or cancelled support'}
$entries.Clear()
Set-LogValue $round Changed ([Array]::CreateInstance((Get-LogRecordType ClanVote),0))
Set-LogValue $round Withdrawals ([TaleWorlds.CampaignSystem.Clan[]]@())
Set-LogValue $round Accepted 0
Set-LogValue $round Bids 0
$quiet=@(Get-LogLines $false)
if ($quiet.Count -ne 1 -or $quiet[0] -notlike '*甲氏族、乙氏族未提出报价。') {throw 'Unidentified empty round'}
$changes[0]=New-LogVote $re $rb 60 2
$changes[1]=New-LogVote $ra $null 0 0
Set-LogValue $round Changed $changes
Set-LogValue $round Withdrawals ([TaleWorlds.CampaignSystem.Clan[]]@($ra))
$free=@(Get-LogLines $true)
if ($free[1] -notlike '*戊氏族主动无偿支持乙氏族*2票*60点*' -or
    $free[2] -notlike '*甲氏族放弃申请*弃权*') {throw 'Missing voluntary support or self withdrawal'}
foreach ($entry in $basic+$detail+$busy+$exits+$quiet+$free) {
    if (!$entry.StartsWith('[派系分封] ') -or $entry -match '\{V\d+\}') {throw "Badly formatted line: $entry"}
}
'PASS recipient decisions, old and new ballots, no offers, conflicts, absence and bounded calculations'
