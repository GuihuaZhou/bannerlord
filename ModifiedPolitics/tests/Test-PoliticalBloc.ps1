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
    (Get-BlocType "Models.$type").GetMethod($method,[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,$values)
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
foreach ($n in 0..3) {
    Assert-Equal (Invoke-Policy BlocBenefitModel Fief @($n,40.0)) (@(100,60,30,10)[$n])
}
Assert-Equal (Invoke-Policy BlocBenefitModel Fief @(0,8.0)) 20
foreach ($n in -100,0,100) { Assert-Equal (Invoke-Policy BlocBenefitModel Support @($n)) (@(0,0.5,1)[($n+100)/100]) }
foreach ($r in @(@($false,2,0,0),@($true,2,0,50),@($true,2,2,0),@($true,0,0,0))) {
    Assert-Equal (Invoke-Policy BlocBenefitModel Office @($r[0],$r[1],$r[2],1,2,100)) $r[3]
}
foreach ($r in @(@(-39,0,0),@(-100,0,1),@(0,-50,0.5))) {
    Assert-Equal (Invoke-Policy CounterBlocAlignmentModel Hostility @($r[0],[int[]]@($r[1],$r[0]))) $r[2]
}
foreach ($r in @(@(0,1,0),@(1,0,0),@(1,1,25))) {
    Assert-Equal (Invoke-Policy CounterBlocAlignmentModel Alignment @([double]$r[0],[double]$r[1],10.0,40.0)) $r[2]
}
function Invoke-Pair([int]$leader,[int]$member,[double]$power=1,[int]$raw=0,[double]$office=50) {
    $blocked = $leader -le -60 -or $member -le -80
    $decision = Invoke-Policy BlocJoinWillingnessModel Evaluate @('a',[string[]]@('l','m'),
        [Func[string,int]]{param($id) if ($id -eq 'l') {$leader} else {$member}},
        [Func[string,Tuple[int,bool]]]{param($id) if ($blocked) {throw 'late trait read'}
            if ($raw -lt 0) {return $null}
            if ($id -eq 'm') {return [Tuple]::Create($raw,$false)}
            [Tuple]::Create(0,$false)},
        [Func[string,double]]{param($id) if ($blocked) {throw 'late share read'}
            if ($id -eq 'a') {$power} else {10.0}},
        [Func[int]]{3},[Func[double]]{$office},[Func[double,double]]{0.0})
    Read-Field (Invoke-Policy BlocAdmissionWillingnessModel Evaluate @($decision)) Reason
}
foreach ($r in -61,-60) { Assert-Equal (Invoke-Pair $r 0) LeaderClanRelationTooLow }
foreach ($r in -81,-80) { Assert-Equal (Invoke-Pair 0 $r) ExistingMemberRelationTooLow }
Assert-Equal (Invoke-Pair -59 -79) AdmissionPassed
Assert-Equal (Invoke-Pair 0 0 1 81) SevereMemberCompatibilityConflict
Assert-Equal (Invoke-Pair 0 0 1 80) AdmissionPassed
Assert-Equal (Invoke-Pair 0 0 1 -1) TraitUnavailable
Assert-Equal (Invoke-Pair 39 0 15) LeadershipRiskTooHigh
Assert-Equal (Invoke-Pair 40 0 15) AdmissionPassed
Assert-Equal (Invoke-Pair 0 0 0) AdmissionRejected
Assert-Equal (Invoke-Pair 0 0 1 0 0) NoExpectedBenefit
Assert-Equal (Invoke-Pair 0 0 ([double]::NaN)) PoliticalPowerSnapshotUnavailable
Assert-Equal (Invoke-Pair 0 0 ([double]::PositiveInfinity)) PoliticalPowerSnapshotUnavailable
Assert-Equal (Invoke-Pair 0 0 1 0 ([double]::NaN)) OfficeUnavailable
Write-Output 'PASS models and short circuits'

$serviceType = Get-BlocType Services.PoliticalBlocService
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$ctor = $serviceType.GetConstructors($flags)[0]
$blocs = [Activator]::CreateInstance($ctor.GetParameters()[0].ParameterType)
$members = [Activator]::CreateInstance($ctor.GetParameters()[1].ParameterType)
$service = $ctor.Invoke(@($blocs,$members))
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
$service = $ctor.Invoke(@($blocs,$members))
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
foreach ($key in 'Blocs','Memberships','NextBlocSequence','LastProcessedWeek') {
    $literal = [regex]::Escape("ModifiedPolitics.PoliticalBloc.$key.v1")
    Assert-Equal @($refs | Where-Object Line -Match $literal).Count 1
}
$n = 0
foreach ($record in 'PoliticalBlocRecord','PoliticalBlocMembershipRecord') {
    $n++
    Assert-Equal @($refs | Where-Object Line -Match "AddClassDefinition\(typeof\($record\), $n\)").Count 1
    Assert-Equal @($refs | Where-Object Line -Match "List<$record>").Count 1
    $fields = (Get-BlocType "Domain.$record").GetFields()
    Assert-Equal $fields.Count (5-$n)
    $i = 0
    foreach ($field in $fields) {
        $i++
        Assert-Equal ($field.FieldType.Name -in 'CampaignTime','String') $true
        $attribute = $field.CustomAttributes | Where-Object AttributeType -Match SaveableField
        Assert-Equal $attribute.ConstructorArguments[0].Value $i
    }
}
$xml = [xml](Get-Content "$module/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml" -Raw -Encoding utf8)
$diagnostics = Get-Content "$module/PoliticalBloc/Diagnostics/PoliticalBlocDiagnostics.cs" -Raw
function Get-Tokens($s) { ([regex]::Matches($s,'\{[A-Z]+\}').Value | Sort-Object) -join ',' }
$templates = [regex]::Matches($diagnostics,'\{=(MP_PB_\w+)\}([^"]+)')
Assert-Equal $templates.Count 32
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
    public bool SyncData<T>(string key, ref T data) { data = default(T); return false; }
}
"@
$owner = [Activator]::CreateInstance($behavior)
$owner.SyncData([MissingBlocKeys]::new())
foreach ($name in '_memberships','_blocs') {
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
Assert-Equal ($xml.SelectNodes("//string[starts-with(@id,'MP_PB_') and starts-with(@text,'[王国派系]')]").Count) 10
Assert-Equal ($diagnostics.Contains('else ModLogger.FileInfo(message)')) $true
Write-Output 'PASS worldwide logging routes, category and transition suppression'
