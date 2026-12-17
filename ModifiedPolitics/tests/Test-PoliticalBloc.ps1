# Exercise the production Debug assembly with PowerShell 7 delegate support.
if ($PSVersionTable.PSVersion.Major -lt 7) {
    & pwsh.exe -NoProfile -File $PSCommandPath
    exit $LASTEXITCODE
}
$ErrorActionPreference = 'Stop'
$module = Join-Path $PSScriptRoot '../ModifiedPolitics'
$bin = (Resolve-Path "$module/bin/Debug/netstandard2.0").Path
foreach ($name in 'TaleWorlds.Library','TaleWorlds.ObjectSystem','TaleWorlds.CampaignSystem','ModifiedPolitics') {
    $assembly = [Reflection.Assembly]::LoadFrom("$bin/$name.dll")
}
function Get-BlocType($name) { $assembly.GetType("ModifiedPolitics.PoliticalBloc.$name",$true) }
function Invoke-Policy($type,$method,[object[]]$values) {
    (Get-BlocType "Models.$type").GetMethod($method,[Reflection.BindingFlags]'Static,NonPublic,Public').Invoke($null,$values)
}
function Assert-Equal($actual,$expected) {
    if ($actual -ne $expected) { throw "Expected $expected got $actual at $((Get-PSCallStack)[1].ScriptLineNumber)" }
}
function Read-Field($obj,$name) { $obj.GetType().GetField($name,'Instance,NonPublic').GetValue($obj) }
foreach ($row in @(@(3,2000,1,$false),@(4,1000,1,$false),@(4,1000.01,1,$true),@(4,2000,0,$false),@(4,2000,1,$true))) {
    Assert-Equal (Invoke-Policy PoliticalBlocEligibilityModel Founder @($row[0],[double]$row[1],$row[2])) $row[3]
}
foreach ($row in @(@(0,$false,100),@(40,$true,45),@(50,$false,50),@(80,$false,20),@(110,$true,0))) {
    Assert-Equal (Invoke-Policy BlocJoinWillingnessModel Score $row[0,1]) $row[2]
}
$ErrorActionPreference = 'Stop'
function Assert-Near([double]$actual,[double]$expected,[double]$tolerance=1e-8) {
    if (![double]::IsFinite($actual) -or [Math]::Abs($actual-$expected) -gt $tolerance) {
        throw "Expected $expected got $actual at $((Get-PSCallStack)[1].ScriptLineNumber) $context"
    }
}
function New-Dto($name) { [Activator]::CreateInstance((Get-BlocType "Domain.$name")) }
function New-World([double[]]$powers,[int[]]$holdings,[string]$founders='A',[int]$relation=100,[int]$fit=100) {
    $x = New-Dto BlocInputs
    $x.Kingdom = 'world'
    $x.Name = 'Test'
    $x.Ruler = 'A'
    for ($i=0; $i -lt $powers.Length; $i++) {
        $c = New-Dto BlocClan
        $id = if ($i -lt 26) {[string][char](65+$i)} else {"Z$i"}
        $c.Id = $c.Name = $id
        $c.SharePct = $powers[$i]
        $c.Holdings = $holdings[$i]
        $c.Founder = $founders.Contains($id)
        $x.Clans.Add($id,$c)
    }
    foreach ($i in $x.Clans.Keys) { foreach ($j in $x.Clans.Keys) {
        if ($i -ne $j) { $x.Observe($i,$j,$relation,(100-$fit),$false) }
    }}
    return $x
}
function Set-Pair($x,$i,$j,[int]$r,[int]$fit=100) {
    $x.Observe($i,$j,$r,(100-$fit),$false)
    $x.Observe($j,$i,$r,(100-$fit),$false)
}
function Add-Office($x,$name,$limit,$occupied,$counts) {
    $o = New-Dto BlocOffice
    $o.Type = $name
    $o.Limit = $limit
    $o.Occupied = $occupied
    foreach ($key in $counts.Keys) { $o.Counts.Add($key,$counts[$key]) }
    $x.Offices.Add($o)
}
$rosterType = Get-BlocType Domain.BlocRoster
$scenarioType = Get-BlocType Models.BlocScenarioModel
function Get-Scene($x,[string[]]$groups=@()) {
    $rosters = [Array]::CreateInstance($rosterType,$groups.Length)
    for ($i=0;$i -lt $groups.Length;$i++) {
        $ids = [string[]]$groups[$i].ToCharArray()
        $rosters[$i] = [Activator]::CreateInstance($rosterType,@($ids[0],$ids[0],$ids))
    }
    $scenarioType::Evaluate($x,$rosters)
}
foreach ($i in 0..3) {
    $x = New-World @(30) @($i)
    $v = (Get-Scene $x).Values['A']
    Assert-Near $v.FiefBase (@(30,18,9,3)[$i])
    Assert-Near $v.G 0
}
$x = New-World @(25,25) @(1,1)
$s = Get-Scene $x AB
$g = $s.Groups['A']
Assert-Near $g.H .5
Assert-Near $g.B 20.8333333333
Assert-Near $g.P 70.8333333333
Assert-Near $g.L 11.9
foreach ($v in $s.Values.Values) { Assert-Near $v.G 9.9166666667 }
foreach ($power in 0,50) {
    $s = Get-Scene (New-World @($power,$power) @(0,0)) AB
    Assert-Near $s.Groups['A'].B 0
    Assert-Near $s.Values['A'].G (-.5)
}
$previous = 0
$increment = 100
foreach ($i in 0..100) {
    $b = Invoke-Policy BlocBenefitModel Bonus @(($i/100.0),.5)
    Assert-Equal ($b -ge 0 -and $b -le 25) $true
    if ($i) {
        $step = $i+$b-$previous
        Assert-Equal ($step -ge 0 -and $step -le ($increment+1e-9)) $true
        $increment = $step
    }
    $previous = $i+$b
}
$s = Get-Scene (New-World @(40,.00000001) @(1,1)) AB
Assert-Equal ($s.Groups['A'].B -lt .00001) $true
$x = New-World @(25,25,10) @(3,3,0)
Set-Pair $x A C -100
Set-Pair $x B C -100
Add-Office $x tax 4 2 @{C=2;B=8}
$s = Get-Scene $x ABC
foreach ($field in 'Q','R','W','FiefBonus','OfficeBonus','Counter') { Assert-Near $s.Values['C'].$field 0 }
Assert-Near $s.Values['C'].G (-.5)
Assert-Near $s.Values['A'].FiefBonus ($s.Groups['A'].B*.1)
$x.Clans['A'].Holdings=0
$before=(Get-Scene $x ABC).Values['A'].FiefBonus
$x.Clans['B'].Holdings=0
$s=Get-Scene $x ACB
Assert-Equal ($s.Values['A'].FiefBonus -lt $before) $true
Assert-Near ($s.Values['A'].FiefBonus+$s.Values['B'].FiefBonus) $s.Groups['A'].B
$x.Observe('A','B',0,50,$false)
Assert-Near $x.Cooperation('A','B') .25
Assert-Near (Get-Scene $x ABC).Groups['A'].B (Get-Scene $x BAC).Groups['B'].B
foreach ($bad in -1,101,[double]::NaN,[double]::NegativeInfinity,[double]::PositiveInfinity) {
    $x.Clans['A'].SharePct=$bad
    Assert-Equal ((Get-Scene $x).Error -like 'PoliticalPowerSnapshotUnavailable*') $true
}
$x.Clans['A'].SharePct=25
$x.Pairs.Clear()
Assert-Equal ((Get-Scene $x).Error -like 'PairDataUnavailable*') $true
Write-Output 'PASS M: baseline, H/B/P, marginal increments, Q/R, pool sharing, asymmetric inputs, invalid data'
$factor = Invoke-Policy BlocBenefitModel OfficeFactor @(4,2,2,10,60)
Assert-Near $factor .08
$x = New-World @(20,20,20) @(0,0,0) A 60
Add-Office $x tax 4 2 @{B=2;C=8}
Add-Office $x other 2 1 @{B=1;A=9}
foreach ($o in 'Marshal','disabled','filled','empty') {
    switch ($o) {
        Marshal { Add-Office $x $o 2 0 @{B=5} }
        disabled { Add-Office $x $o 0 0 @{B=5} }
        filled { Add-Office $x $o 2 2 @{B=5} }
        empty { Add-Office $x $o 2 0 @{} }
    }
}
$s = Get-Scene $x AB
Assert-Near $s.Values['B'].OfficeBase 1.6
Assert-Near $s.Values['B'].OfficeBonus ($factor*$s.Groups['A'].B)
$x.Ruler='C'
Assert-Near (Get-Scene $x AB).Values['B'].OfficeTotal 1.6
$x.Error='OfficeUnavailable'
Assert-Equal (Get-Scene $x).Error OfficeUnavailable
Write-Output 'PASS O: best ordinary vacancy, royal bonus, preserved nonroyal baseline, unavailable configuration'
foreach ($ratio in 0,.25,.5,.75,1,1.25) {
    Assert-Near (Invoke-Policy BlocBenefitModel Viability @([double]$ratio)) (@(0,.75,1,.75,0,0)[[int]($ratio*4)])
}
$x=New-World @(20,10,40,20,10) @(1,1,1,1,1)
$x.Player='C'
Assert-Near (Get-Scene $x AB).Pressure 0
$x.Player=$null
$x.Clans['C'].Cooldown=3
Assert-Near (Get-Scene $x AB).Pressure 0
$x=New-World @(30,20,15,5,10,20) @(1,1,1,1,1,1)
Set-Pair $x C A -70
$s=Get-Scene $x AB,CD
Assert-Near $s.Pressure .3872983346
Assert-Near $s.Groups['C'].CounterPool 0
Set-Pair $x D A -70
$s=Get-Scene $x AB,CDE
Assert-Equal ($s.Groups['C'].CounterPool -gt 0) $true
Assert-Near $s.Values['E'].Counter 0
Assert-Near ($s.Values['C'].Counter+$s.Values['D'].Counter) $s.Groups['C'].CounterPool
Assert-Near $s.Groups['A'].CounterPool 0
Assert-Near (Get-Scene $x AB,CDEF).Pressure 0
Write-Output 'PASS C: independent strength, single opponent, allocation, viability, tie and dominant exclusion'

$serviceType = Get-BlocType Services.PoliticalBlocService
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$ctor = $serviceType.GetConstructors($flags)[0]
$blocs = [Activator]::CreateInstance($ctor.GetParameters()[0].ParameterType)
$members = [Activator]::CreateInstance($ctor.GetParameters()[1].ParameterType)
$cooldowns = [Activator]::CreateInstance($ctor.GetParameters()[2].ParameterType)
$service = $ctor.Invoke(@($blocs,$members,$cooldowns))
$now = [Activator]::CreateInstance([TaleWorlds.CampaignSystem.CampaignTime])
$valid = [Func[string,bool]]{param($id) $id -ne 'merc'}
$leaderCheck = [Func[string,bool]]{param($id) $id -ne 'small'}
$accept = [Func[string[],bool]]{$true}
$reject = [Func[string[],bool]]{$false}
function Invoke-Write($method,[object[]]$values) {
    $serviceType.GetMethod($method,$flags).Invoke($service,$values)
}
function New-Pair($leader,$other,$approve=$accept) {
    Invoke-Write TryCreateBloc @('k',$leader,$other,$now,1,$valid,$leaderCheck,$approve)
}
Assert-Equal (New-Pair a a) $false
Assert-Equal (New-Pair a merc) $false
Assert-Equal (New-Pair small a) $false
Assert-Equal (New-Pair a small $reject) $false
Assert-Equal $members.Count 0
Assert-Equal $blocs.Count 0
Assert-Equal (New-Pair a small) $true
Assert-Equal $members.Count 2
Assert-Equal (New-Pair b c) $true
Assert-Equal $blocs[1].BlocId 'bloc:k:2'
function Join-Pair($index,$kingdom,$id,$approve=$accept) {
    Invoke-Write TryJoinBloc @($blocs[$index],$kingdom,$id,$now,$valid,$approve)
}
Assert-Equal (Join-Pair 0 other d) $false
Assert-Equal (Join-Pair 0 k d $reject) $false
Assert-Equal (Join-Pair 0 k d) $true
Assert-Equal (Join-Pair 0 k d) $false
Assert-Equal (Join-Pair 1 k d) $false
Assert-Equal (New-Pair e f) $true
Assert-Equal (New-Pair g h) $true
Assert-Equal (New-Pair i j) $false
$old = $blocs[0]
Assert-Equal (Invoke-Write TryRemoveMember @($old,'d')) $true
Assert-Equal (Invoke-Write TryRemoveMember @($old,'small')) $true
Assert-Equal (Invoke-Write TryDissolveBloc @($old)) $false
Assert-Equal (Invoke-Write Independent @('a')) $true
Assert-Equal $members.Count 6
$members.Add($members[0])
$service = $ctor.Invoke(@($blocs,$members,$cooldowns))
Assert-Equal (Join-Pair 0 k new) $false
Assert-Equal $members.Count 7
Assert-Equal (Invoke-Write Independent @('b')) $false
Write-Output 'PASS service writes, collision, uniqueness, cleanup and isolation'
$behavior = Get-BlocType Behaviors.PoliticalBlocBehavior
$due = $behavior.GetMethod('Due',[Reflection.BindingFlags]'Static,NonPublic')
foreach ($case in @(@(-1,0,$true),@(2,2,$false),@(2,1,$false),@(2,5,$true))) {
    Assert-Equal $due.Invoke($null,@($case[0],$case[1])) $case[2]
}
$source = Get-Content "$module/PoliticalBloc/Behaviors/PoliticalBlocBehavior.cs" -Raw
$root = (Resolve-Path "$module/../..").Path
$files = Get-ChildItem $root -Recurse -File -Filter '*.cs' | Where-Object FullName -NotMatch '\\(bin|obj|\.vs)\\'
$refs = $files | Select-String '2026121301|ModifiedPolitics\.PoliticalBloc\..+\.v1|AddClassDefinition\(typeof\(PoliticalBloc|ConstructContainerDefinition\(typeof\(List<PoliticalBloc'
Assert-Equal @($refs | Where-Object Line -Match '2026121301').Count 1
foreach ($key in 'Blocs','Memberships','NextBlocSequence','LastProcessedWeek','Cooldowns') {
    $literal = [regex]::Escape("ModifiedPolitics.PoliticalBloc.$key.v1")
    Assert-Equal @($refs | Where-Object Line -Match $literal).Count 1
}
$n = 0
foreach ($record in 'PoliticalBlocRecord','PoliticalBlocMembershipRecord','PoliticalBlocCooldownRecord') {
    $n++
    Assert-Equal @($refs | Where-Object Line -Match "AddClassDefinition\(typeof\($record\), $n\)").Count 1
    Assert-Equal @($refs | Where-Object Line -Match "List<$record>").Count 1
    $fields = (Get-BlocType "Domain.$record").GetFields()
    Assert-Equal $fields.Count (@(4,5,2)[$n-1])
    $i = 0
    foreach ($field in $fields) {
        $i++
        Assert-Equal ($field.FieldType.Name -in 'CampaignTime','String','Int32') $true
        $attribute = $field.CustomAttributes | Where-Object AttributeType -Match SaveableField
        Assert-Equal $attribute.ConstructorArguments[0].Value $i
    }
}
$xml = [xml](Get-Content "$module/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml" -Raw -Encoding utf8)
$diagnostics = Get-Content "$module/PoliticalBloc/Diagnostics/PoliticalBlocDiagnostics.cs" -Raw
function Get-Tokens($s) { ([regex]::Matches($s,'\{[A-Z]+\}').Value | Sort-Object) -join ',' }
$templates = [regex]::Matches($diagnostics,'\{=(MP_PB_\w+)\}([^"]+)')
Assert-Equal ($templates.Count -ge 50) $true
foreach ($template in $templates) {
    $id = $template.Groups[1].Value
    $entries = $xml.SelectNodes("//string[@id='$id']")
    Assert-Equal $entries.Count 1
    Assert-Equal (Get-Tokens $entries[0].text) (Get-Tokens $template.Groups[2].Value)
}
Write-Output 'PASS weekly gate, schema IDs, v1 keys, XML and placeholders'
# Simulate a store without bloc keys. This exercises SyncData only, not the native serializer.
Add-Type -ReferencedAssemblies "$bin/TaleWorlds.CampaignSystem.dll" -TypeDefinition @"
public sealed class MissingBlocKeys : TaleWorlds.CampaignSystem.IDataStore {
    public bool IsSaving => false;
    public bool IsLoading => true;
    public object Blocs, Members, Cooldowns;
    public bool SyncData<T>(string key, ref T data) {
        object value = key.EndsWith(".Blocs.v1") ? Blocs : key.EndsWith(".Memberships.v1") ? Members :
            key.EndsWith(".Cooldowns.v1") ? Cooldowns : null;
        data = value == null ? default(T) : (T)value;
        return value != null;
    }
}
"@
$owner = [Activator]::CreateInstance($behavior)
$owner.SyncData([MissingBlocKeys]::new())
foreach ($name in '_memberships','_blocs','_cooldowns') {
    $list = $behavior.GetField($name,$flags).GetValue($owner)
    Assert-Equal ($null -eq $list) $false
    Assert-Equal $list.Count 0
}
Assert-Equal $behavior.GetField('_lastProcessedWeek',$flags).GetValue($owner) -1
Assert-Equal $behavior.GetField('_nextBlocSequence',$flags).GetValue($owner) 1
Write-Output 'PASS missing-key initialization (mock IDataStore only)'
foreach ($row in @(@($true,$true,$false,$true),@($true,$false,$true,$true),
    @($true,$false,$false,$false),@($false,$true,$false,$false))) {
    Assert-Equal (Invoke-Policy PoliticalBlocEligibilityModel IsHolding $row[0,1,2]) $row[3]
}
$normal = @($false,2,$false,$true,$false,$false,$false)
Assert-Equal (Invoke-Policy PoliticalBlocEligibilityModel RemovalReason $normal) $null
foreach ($row in @(@(0,$true,'KingdomEliminated'),@(1,1,'NoPartner'),@(2,$true,'ClanEliminated'),
    @(3,$false,'DifferentKingdom'),@(4,$true,'Mercenary'),@(5,$true,'Mercenary'),@(6,$true,'PlayerClan'))) {
    $values = $normal.Clone()
    $values[$row[0]] = $row[1]
    Assert-Equal (Invoke-Policy PoliticalBlocEligibilityModel RemovalReason $values) $row[2]
}
$ai = Get-Content "$module/PoliticalBloc/Coordinators/PoliticalBlocAiCoordinator.cs" -Raw
$snapshot = Get-Content "$module/ClanCooperation/Models/ClanPoliticalPowerSnapshot.cs" -Raw
foreach ($fragment in 'k.Clans.Where(c => Valid(c, k))','CaptureCurrent(_clans.Values','_power.Share(',
    'c != Clan.PlayerClan','type == OfficeType.Marshal','behavior.GetAssignment(h) == null','OfficeRules.IsEligible(',
    'FactionManager.GetRelationBetweenClans(','HeroHelper.NPCPoliticalDifferencesWithNPC(','HeroHelper.NPCPersonalityClashWithNPC(') {
    Assert-Equal ($ai.Contains($fragment)) $true
}
Assert-Equal ($ai -match 'TryAppoint|WarDisposition|WarPotential|WarTendency|PoliticalDistance') $false
foreach ($fragment in 'CaptureCore(clans, null, 0','CaptureCore(clans, target, targetEconomy','site != target && site.OwnerClan == clan && (site.IsTown || site.IsCastle)') {
    Assert-Equal ($snapshot.Contains($fragment)) $true
}
Assert-Equal ([regex]::Matches($source,'WeeklyTickEvent.AddNonSerializedListener').Count) 1
Assert-Equal ([regex]::Matches((Get-Content "$module/Main.cs" -Raw),'new .*PoliticalBlocBehavior\(').Count) 1
Write-Output 'PASS holdings, invalidity reasons and static native call-site checks'
$logType = Get-BlocType Diagnostics.PoliticalBlocDiagnostics
$log = [Activator]::CreateInstance($logType,$true)
$changed = $logType.GetMethod('Changed',$flags)
Assert-Equal ($changed.Invoke($log,@('summary:k','A'))) $true
Assert-Equal ($changed.Invoke($log,@('summary:k','A'))) $false
Assert-Equal ($changed.Invoke($log,@('summary:k','B'))) $true
Assert-Equal ($changed.Invoke($log,@('summary:other','B'))) $true
$logType.GetMethod('Reset',$flags).Invoke($log,$null)
Assert-Equal ($changed.Invoke($log,@('summary:k','B'))) $true
Assert-Equal ($xml.SelectNodes("//string[starts-with(@id,'MP_PB_') and starts-with(@text,'[王国派系]')]").Count -ge 13) $true
Assert-Equal ($diagnostics.Contains('else ModLogger.FileInfo(message)')) $true
Write-Output 'PASS worldwide logging routes, category and transition suppression'

# Feed real service-created rows into the mock old schema and repeat across review boundaries.
$blocs.Clear()
$members.Clear()
$service = $ctor.Invoke(@($blocs,$members,$cooldowns))
Assert-Equal (New-Pair alpha beta) $true
Assert-Equal (Join-Pair 0 k gamma) $true
$mock = [MissingBlocKeys]::new()
$mock.Blocs = $blocs
$mock.Members = $members
$owner.SyncData($mock)
Assert-Equal $behavior.GetField('_blocs',$flags).GetValue($owner).Count 1
Assert-Equal $behavior.GetField('_memberships',$flags).GetValue($owner).Count 3
Assert-Equal $behavior.GetField('_cooldowns',$flags).GetValue($owner).Count 0
function Test-Review($id,[int]$week,[bool]$loss,$expected) {
    Invoke-Write BeginWeek @($week)
    Assert-Equal (Invoke-Write Review @($blocs[0],$id,[double]$week,$loss,0)) $expected
}


Invoke-Write BeginWeek @(2)
$preview = $service.PreviewReview($blocs[0],'beta',2.0,$true)
Assert-Equal $preview.Next 1
Assert-Equal $members[1].UnprofitableWeeks 0
Assert-Equal $members[1].LastReviewedWeek 0
Test-Review beta 2 $true $false
Assert-Equal $members[1].UnprofitableWeeks $preview.Next
Test-Review beta 3 $true $false
Test-Review beta 4 $false $false
Assert-Equal $members[1].UnprofitableWeeks 0
Test-Review beta 5 $true $false
Test-Review beta 5 $true $false
Test-Review beta 7 $true $false
$service = $ctor.Invoke(@($blocs,$members,$cooldowns))
Test-Review beta 8 $true $true
Assert-Equal $members.Count 2
Assert-Equal (Join-Pair 0 k beta) $false
Assert-Equal (New-Pair beta delta) $false
Assert-Equal (New-Pair delta beta) $false
$mock.Cooldowns = $cooldowns
$owner.SyncData($mock)
$service = $ctor.Invoke(@($blocs,$members,$behavior.GetField('_cooldowns',$flags).GetValue($owner)))
Invoke-Write BeginWeek @(11)
Assert-Equal (Invoke-Write Remaining @('beta')) 1
Assert-Equal (Join-Pair 0 k beta) $false
Invoke-Write BeginWeek @(12)
Assert-Equal (Join-Pair 0 k beta) $true
Assert-Equal (Invoke-Write TryRemoveMember @($blocs[0],'gamma')) $true
Assert-Equal $cooldowns.Count 0
Test-Review alpha 13 $true $false
Test-Review alpha 14 $true $true
Assert-Equal $blocs.Count 0
Assert-Equal $members.Count 0
Assert-Equal (Invoke-Write Remaining @('alpha')) 4
Assert-Equal (Invoke-Write Remaining @('beta')) 0
Write-Output 'PASS old ledger, consecutive reviews, voluntary exit, cooldown reload, expiry and dissolution'


$policy = Get-BlocType Models.BlocJoinWillingnessModel
$retention = Get-BlocType Models.BlocRetentionModel
$fixture = @(Import-Csv "$PSScriptRoot/fixtures/PoliticalBloc_Phase2_V2_FoundingReplay.csv" -Encoding utf8)
Assert-Equal $fixture.Count 122
$seen = @{}
$byKingdom = @{}
$examples = @{}
$replay = foreach ($row in $fixture) {
    $context = "CSV line $($row.line) $($row.kingdom) $($row.leader) / $($row.applicant)"
    $seen.Add("$($row.kingdom)/$($row.leader)/$($row.applicant)",1)
    $need = @{'1'=0;'1.0'=0;'0.6'=1;'0.3'=2;'0.1'=3}
    $h = @($need[$row.leader_demand],$need[$row.applicant_demand])
    if ($null -in $h) { throw $context }
    # Old observations only give one direction. No office vacancies or external blocs.
    $x = New-World @($row.leader_share_pct,$row.applicant_share_pct) $h A $row.relation $row.compatibility
    $before = Get-Scene $x
    $d = $policy::Evaluate($x,$before,'Founding','B','A','fixture')
    # Risk veto short-circuits normal scoring. Compare its counterfactual too, without bypassing admission.
    $after = $policy::Project($x,$before,'fixture','A','B')
    $g = $after.Groups['fixture']
    Assert-Near $g.B $row.expected_bonus 1e-6
    Assert-Near $after.Values['B'].G $row.expected_applicant_net 1e-6
    Assert-Near $after.Values['A'].G $row.expected_leader_personal_net 1e-6
    Assert-Near $g.L $row.expected_leader_utility 1e-6
    Assert-Equal $d.RiskVeto ([bool]::Parse($row.leadership_risk))
    Assert-Equal $d.Accepted ([bool]::Parse($row.expected_pass_fief_only))
    if ($d.Accepted) { $byKingdom[$row.kingdom]++ }
    if ("$($row.leader)/$($row.applicant)" -in '巴努·萨兰/巴努·哈巴卜','芬·登吉尔/芬·埃因加尔','涅雷采斯/多伦托斯','戴·梅罗克/戴·塔利维尔') {
        Assert-Equal $d.Accepted $true
        $examples[$row.line]=$x
        Write-Host ("{0} B={1:F6} partnerG={2:F6} leaderG={3:F6} L={4:F6}" -f $context,$g.B,$after.Values['B'].G,$after.Values['A'].G,$g.L)
    }
    [pscustomobject]@{line=$row.line;kingdom=$row.kingdom;leader=$row.leader;applicant=$row.applicant;bonus=$g.B;partnerG=$after.Values['B'].G;leaderG=$after.Values['A'].G;leaderL=$g.L;risk=$d.RiskVeto;accepted=$d.Accepted;reason=$d.Reason}
}
Assert-Equal $examples.Count 4
Assert-Equal @($replay | Where-Object accepted).Count 67
Assert-Equal @($replay | Where-Object { !$_.accepted }).Count 55
$byKingdom | Format-Table | Out-Host
Write-Output 'PASS 122 independent golden rows, 67 accepted / 55 rejected'

. "$PSScriptRoot/Test-PoliticalBlocSimulation.ps1"
