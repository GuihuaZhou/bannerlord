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
$actions=$round.GetType().GetField('Actions',$instance).GetValue($round)
function New-Decision($before,$after) {
    $action=[Activator]::CreateInstance((Get-LogRecordType CouncilActionTrace),$true)
    Set-LogValue $action Before $before
    Set-LogValue $action After $after
    $actions.Add($action)
    return $action
}
function Set-Offer($action,$from,[int]$price) {
    $offer=(Get-LogRecordType CouncilOffer).GetConstructors($instance)[0].Invoke([object[]]@($from,$rc,$price,$false))
    $bid=[Activator]::CreateInstance((Get-LogRecordType CouncilBidTrace),$true)
    Set-LogValue $bid Accepted $true
    Set-LogValue $bid Available (12000-$price)
    Set-LogValue $bid Relation 25
    Set-LogValue $bid Chance 81
    Set-LogValue $bid Roll 45
    Set-LogValue $bid BaseAmount $price
    Set-LogValue $action Offer $offer
    Set-LogValue $action Bid $bid
    return $offer
}
function Get-LogLines {
    $lines=$d.GetMethod('RoundLines',$static).Invoke($null,[object[]]@($round))
    foreach ($message in $lines) { $line.Invoke($null,[object[]]@('{=MP_CouncilLine}[Council] {V0}',[object[]]@($message))) }
}
$old=New-LogVote $rc $ra 60 2
$first=New-Decision (New-LogVote $rc $null 0 0) $old
$previous=Set-Offer $first $ra 1800
$second=New-Decision $old (New-LogVote $rc $rb 100 3)
Set-LogValue $second Replaced $previous
[void](Set-Offer $second $rb 2400)
$exit=New-Decision (New-LogVote $rd $rd 20 1) (New-LogVote $rd $null 0 0)
Set-LogValue $exit Withdrew $true
Set-LogValue $exit Supporters ([TaleWorlds.CampaignSystem.Clan[]]@($ra,$rb))
$projection=$mod.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementVoteProjection')
Set-LogValue $exit Elimination ($projection.GetConstructors($instance)[0].Invoke([object[]]@(1,2,4,3)))
foreach ($i in 1..8) {
    $blank=New-LogVote $rc $null 0 0
    [void](New-Decision $blank $blank)
}
$lines=@(Get-LogLines)
$lines
if ($lines.Count -ne 11 -or
    $lines[0] -notlike '*甲氏族愿向丙氏族*1800*丙氏族暂时接受*2票*10200*百分之81*' -or
    $lines[1] -notlike '*乙氏族愿向丙氏族*2400*3票*甲氏族原先预留的1800*' -or
    $lines[2] -notlike '*丁氏族*退选*落后4票*最多可落后3票*甲氏族*乙氏族*') {throw 'Missing live decisions'}
foreach ($i in 4..11) {
    if ($lines[$i-1] -notlike "*第${i}次决策*丙氏族继续弃权*") {throw "Missing abstention $i"}
}
$actions.Clear()
[void](New-Decision (New-LogVote $rc $null 0 0) (New-LogVote $rc $rb 60 2))
$free=@(Get-LogLines)
if ($free[0] -notlike '*丙氏族主动无偿支持乙氏族*2票*60点*') {throw 'Missing voluntary support'}
$actions.Clear()
$skipType=Get-LogRecordType CouncilBidSkip
foreach ($reason in 'Budget','Backed','Probability','Existing','Manual') {
    $skip=New-Decision $old $old
    Set-LogValue $skip Bidder $rb
    Set-LogValue $skip Skip ([Enum]::Parse($skipType,$reason))
    $bid=[Activator]::CreateInstance((Get-LogRecordType CouncilBidTrace),$true)
    if ($reason -in 'Probability','Existing') {
        Set-LogValue $bid Relation 25
        Set-LogValue $bid Chance 70
        Set-LogValue $bid Roll $(if ($reason -eq 'Probability'){74}else{23})
        Set-LogValue $bid Reserved 2000
        Set-LogValue $skip Proposed 1500
    }
    Set-LogValue $skip Bid $bid
}
$skips=@(Get-LogLines)
if ($skips.Count -ne 5 -or $skips[0] -notlike '*乙氏族没有向丙氏族报价*预算不足*' -or
    $skips[1] -notlike '*已经表示支持*' -or $skips[2] -notlike '*百分之70*74*' -or
    $skips[3] -notlike '*1500*2000*' -or $skips[4] -notlike '*玩家决定不报价*') {throw 'Missing skipped offers'}
foreach($entry in $lines+$free+$skips) {
    if (!$entry.StartsWith('[派系分封] ') -or $entry -match '\{V\d+\}|[|=→（）%]') { throw "Bad line $entry" }
}
'PASS chronological ballots, budget release, rank cut, plain Chinese and complete decision history'

# Trace actual quote calculations on frozen inputs. Enabling diagnostics must not reread game factors or change a quote.
$voterType=Get-LogRecordType CooperationVoter
$threatType=Get-LogRecordType CooperationThreat
$saturationType=$mod.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementFiefSaturation',$true)
$ctor=$voterType.GetConstructors($instance)[0]
$script:factorReads=0;$script:priceReads=0;$script:saturationReads=0
$threatFactory=[Management.Automation.LanguagePrimitives]::ConvertTo({param($candidate)
    $script:factorReads++
    $power=if($candidate -eq $ra){2.0}else{3.0}
    return $threatType.GetConstructors($instance)[0].Invoke([object[]]@([double]1,[double]$power,[int]-40,[double]1.2))
},$ctor.GetParameters()[6].ParameterType)
$priceFactory=[Func[int,int]]{param($weight) $script:priceReads++;return @(0,20,60,100,150)[$weight]}
$saturationFactory=[Management.Automation.LanguagePrimitives]::ConvertTo({param($candidate)
    $script:saturationReads++
    return $saturationType.GetConstructors($instance)[0].Invoke([object[]]@([double]3,[double]-1))
},$ctor.GetParameters()[8].ParameterType)
$input=$ctor.Invoke([object[]]@([double]1000,1,0,0,0,0,$threatFactory,$priceFactory,$saturationFactory,$false))
$method=$mod.GetType('ModifiedPolitics.SettlementAllocation.Models.FiefSupportPriceModel',$true).GetMethod('QuoteState',$static)
$nativeVotes=[Array]::CreateInstance((Get-LogRecordType ClanVote),1);$nativeVotes.SetValue((New-LogVote $rc $null 0 0),0)
$captured=[Collections.Generic.List[string]]::new()
$trace=[Action[string]]{param($text) $captured.Add($text)}
$arguments=[object[]]@($ra,$rc,[TaleWorlds.CampaignSystem.Clan[]]@($ra,$rb),$nativeVotes,$input,[double]0,5000,2500,$null)
$without=$method.Invoke($null,$arguments)
$withoutReads=@($script:factorReads,$script:priceReads,$script:saturationReads)
$script:factorReads=0;$script:priceReads=0;$script:saturationReads=0
$arguments[8]=$trace
$with=$method.Invoke($null,$arguments)
if($without.Item1 -ne $with.Item1 -or $without.Item2.GetType().GetProperty("VoteWeight",$instance).GetValue($without.Item2) -ne $with.Item2.GetType().GetProperty("VoteWeight",$instance).GetValue($with.Item2)){throw 'Logging changed the quote'}
if(($withoutReads -join ',') -ne '2,4,2' -or (@($script:factorReads,$script:priceReads,$script:saturationReads) -join ',') -ne '2,4,2'){throw 'Diagnostics reread game factors'}
$factorLines=@($captured|Where-Object {$_ -like '*基础威胁*关系修正*政治倾向修正*净收益*'})
if($factorLines.Count -lt 3){throw 'Missing actual factor arithmetic for alternatives, ceiling and submitted amount'}
if(($captured -join ' ') -match '\{V\d+\}') {throw 'Unresolved quote placeholders'}
'PASS actual quote factor arithmetic, Chinese samples, submitted amount and logging-on/off decision and input-read parity'
$captured|Where-Object {$_ -like '*基础威胁*'}|Select-Object -First 1

# Render the user's four-line refusal as one Chinese record using the actual context and domain explanation.
$contextType=$mod.GetType('ModifiedPolitics.SettlementAllocation.Diagnostics.NegotiationLogContext',$true)
$contextCtor=$contextType.GetConstructors($instance)|Where-Object {$_.GetParameters().Count -eq 6}
$merged=[Collections.Generic.List[string]]::new()
$contextHeader=[Func[string,string]]{param($id) return "评估${id}：瓦兰迪亚，泽翁尼卡，议会投票第3轮；芬·凯尔纳奇向戴·维戎报价4749第纳尔。"}
$allow=[Func[bool]]{return $true}
$emit=[Action[ModifiedPolitics.Tool.LogLevel,string]]{param($level,$text) $merged.Add($text)}
$flush=[Action]{}
$scope=$contextCtor.Invoke([object[]]@($contextHeader,$false,$allow,$allow,$emit,$flush))
$scope.GetType().GetMethod('Detail',$instance).Invoke($scope,[object[]]@($line.Invoke($null,[object[]]@('{=MP_NegotiationOnce}The reward is one whole payment after all support conditions are met; no gold is transferred on submission.',[object[]]@()))))
$refusal=$d.GetMethod('FactionRefusal',$static).Invoke($null,[object[]]@((New-LogClan '戴·洛塔德'),$false))
$scope.GetType().GetMethod('Reject',$instance).Invoke($scope,[object[]]@('FactionAbstentionConstraint',$refusal))
$scope.Dispose()
if($merged.Count -ne 1 -or $merged[0] -notlike '*戴·洛塔德*FactionAbstentionConstraint*没有改票*' -or
    [regex]::Matches($merged[0],'瓦兰迪亚，泽翁尼卡').Count -ne 1 -or $merged[0] -match '\{V\d+\}|第0轮表示初始状态'){
    throw 'The faction refusal must be one localized record with one header and complete payment/refusal evidence'
}
'PASS four-line faction refusal consolidated into one complete Chinese record'

# Render the production stance formatter against the packaged translations, including multi-digit variables.
$traceType=$mod.GetType('ModifiedPolitics.SettlementAllocation.Diagnostics.StanceTrace',$true)
$stanceModel=$mod.GetType('ModifiedPolitics.SettlementAllocation.Models.SettlementStanceModel',$true)
$threat=$threatType.GetConstructors($instance)[0].Invoke([object[]]@(1.0,1.0,0,1.0))
$saturation=$saturationType.GetConstructors($instance)[0].Invoke([object[]]@(-2.0,1.0))
$ra=New-LogClan '戴·热兰'
$rb=New-LogClan '库洛夫'
$rc=New-LogClan '阿尔蒙德'
function Get-StanceRecord([bool]$details,$owner=$ra) {
    $trace=$traceType.GetConstructors($instance)[0].Invoke([object[]]@(
        [TaleWorlds.Localization.TextObject]::new('泽翁尼卡'),$owner.Name,$details))
    [void]$traceType.GetMethod('Factors',$instance).Invoke($trace,[object[]]@(100.0,5.0,0.0,0.0))
    [void]$stanceModel.GetMethod('Self',$static).Invoke($null,[object[]]@($owner,500.0,100.0,3,$trace))
    foreach($candidate in @($ra,$rb,$rc)) {
        if($candidate -eq $owner){continue}
        $price=if($candidate -eq $rb){20}else{40}
        [void]$stanceModel.GetMethod('Rival',$static).Invoke($null,[object[]]@($candidate,5.0,$threat,$saturation,$price,100.0,$trace))
    }
    return $trace.ToString()
}
$brief=Get-StanceRecord $false
$record=Get-StanceRecord $true
if($brief -ne '针对泽翁尼卡，戴·热兰的立场如下：支持自己获封，评分为13分；对库洛夫获封持中立态度，评分为0分；反对阿尔蒙德获封，评分为-4分。') {
    throw "Unexpected stance summary $brief"
}
if(!$record.StartsWith($brief) -or $record.Substring($brief.Length) -match '评分为'){throw "Repeated or changed results $record"}
foreach($sample in '该氏族有100点影响力','基础分为10','库洛夫获封','阿尔蒙德获封','差额带来5分收益','投入40点影响力，扣除8分') {
    if(!$record.Contains($sample)){throw "Missing $sample in $record"}
}
if($record -match '[a-zA-Z{}()（）\[\]【】=＝|｜]'){throw "Untranslated or non-prose stance log $record"}
$bufferType=$mod.GetType('ModifiedPolitics.Tool.FileLogBatch',$true)
$output=[Text.StringBuilder]::new()
$sink=[Action[string]]{param($chunk) [void]$output.Append($chunk)}
$batch=$bufferType.GetConstructors($instance)[0].Invoke([object[]]@($sink,65536))
foreach($owner in @($ra,$rb)) {
    $entry=Get-StanceRecord $true $owner
    [void]$bufferType.GetMethod('Append',$instance).Invoke($batch,[object[]]@($entry,$false))
}
[void]$bufferType.GetMethod('Flush',$instance).Invoke($batch,$null)
$rows=$output.ToString().TrimEnd() -split '\r?\n'
if($rows.Count -ne 2 -or $rows[0] -ne $record -or $rows[1] -notmatch '库洛夫的立场如下' -or $rows[1] -notmatch '反对戴·热兰获封') {
    throw 'Two owners of the same allocation must produce independent records'
}
foreach($row in $rows) {
    foreach($field in '立场如下','评分低于','支持自己获封') {
        if([regex]::Matches($row,$field).Count -ne 1){throw "Missing or repeated $field in $row"}
    }
}
'PASS two clans in one file batch retain separate stance records and independent factors'
$failure=$mod.GetType('ModifiedPolitics.SettlementAllocation.Diagnostics.SettlementLogText').GetMethod('Failure',$static)
foreach($code in 'InvalidStanceOption','DuplicateStanceTarget','InvalidStanceReplacement') {
    $reason=$failure.Invoke($null,[object[]]@([InvalidOperationException]::new($code)))
    if($reason -notmatch '立场' -or $reason -match '[a-zA-Z{}]'){throw "Untranslated $code $reason"}
}
'PASS Chinese stance header, observer, self, rivals, all attitudes and failure reasons'
$merged[0]
