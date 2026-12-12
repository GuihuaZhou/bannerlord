# Exercises production XML helpers; Gauntlet input and full I/O fallback require integration evidence.
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path "$PSScriptRoot/../..").Path
$bin = "$repo/ModifiedPolitics/ModifiedPolitics/bin/Debug/netstandard2.0"
foreach ($dll in Get-ChildItem $bin -Filter '*.dll') { try { [void][Reflection.Assembly]::LoadFrom($dll.FullName) } catch { } }
[void][Reflection.Assembly]::LoadFrom("$env:USERPROFILE/.nuget/packages/bannerlord.uiextenderex/2.13.0/lib/netstandard2.0/Bannerlord.UIExtenderEx.dll")
$a = [Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$t = $a.GetType('ModifiedPolitics.SettlementAllocation.UI.SettlementElectionPrefabExtension',$true)
$flags = [Reflection.BindingFlags]'Static,NonPublic'
function Call($name,[object[]]$arguments) { $t.GetMethod($name,$flags).Invoke($null,$arguments) }
function Assert($condition,$reason) { if (!$condition) { throw $reason } }
function Reject([scriptblock]$action) { $failed=$false; try { & $action | Out-Null } catch { $failed=$true }; Assert $failed 'Expected rejection' }
function Compose($path) {
    $d=[xml](Get-Content $path -Raw)
    $original=$d.OuterXml
    $root=$d.SelectSingleNode('/Prefab/Window/Widget'); $children=$root.SelectSingleNode('./Children')
    $title=$children.SelectSingleNode('./Widget'); $popup=$children.SelectSingleNode('./KingdomDecisionPopupWidget')
    $titleXml=$title.OuterXml; $popupXml=$popup.OuterXml; $enabled=$root.GetAttribute('IsEnabled')
    $branch=Call WrapNativeElectionBranch @($children,$title,$popup)
    $root.SetAttribute('IsVisible','@IsElectionOverlayVisible')
    $main=Call ReadResource @('SettlementElection.xml')
    $e=$main.SelectSingleNode('/Prefab/Window/*')
    foreach ($name in 'SettlementElectionInfoPanel','SettlementElectionOptionItem') {
        Call Inline @($e,$name,(Call ReadResource @("$name.xml"))) | Out-Null
    }
    Call ValidateBindings @($e) | Out-Null
    # Reproduce the crash's old binding on the real composed fragment: reject it before Gauntlet binds the integer.
    $oldBinding=$e.CloneNode($true)
    $oldBinding.SelectSingleNode(".//TextWidget[@Text='@VoteWeightText']").SetAttribute('Text','@VoteWeight')
    Reject { Call ValidateBindings @($oldBinding) }
    $managed=$d.ImportNode($e,$true); [void]$children.AppendChild($managed)
    Call ValidateComposedElectionBindings @($root,$branch,$managed) | Out-Null
    Assert ($title.OuterXml -ceq $titleXml) 'Native title changed'
    Assert ($popup.OuterXml -ceq $popupXml) 'Native subtree changed (including panels, paths and commands)'
    Assert ($root.GetAttribute('IsEnabled') -ceq $enabled) 'Root enable changed'
    Assert (([xml](Get-Content $path -Raw)).OuterXml -ceq $original) 'Source polluted'
    foreach ($mutation in @(
        {param($r,$b,$m) $b.SelectSingleNode('./Children/KingdomDecisionPopupWidget').SetAttribute('IsVisible','@IsNativeElectionVisible')},
        {param($r,$b,$m) $b.SetAttribute('DataSource','{CurrentDecision}')},
        {param($r,$b,$m) [void]$b.SelectSingleNode('./Children').AppendChild($m)},
        {param($r,$b,$m) $b.SelectSingleNode('./Children/KingdomDecisionPopupWidget').RemoveAttribute('Command.FinalDone')},
        {param($r,$b,$m) $b.SelectSingleNode('./Children/KingdomDecisionPopupWidget').SetAttribute('DataSource','{Wrong}')}
    )) {
        $copy=$d.CloneNode($true); $r=$copy.SelectSingleNode('/Prefab/Window/Widget'); $b=$r.SelectSingleNode('./Children/Widget'); $m=$r.SelectSingleNode('./Children/KingdomDecisionPopupWidget')
        & $mutation $r $b $m
        Reject { Call ValidateComposedElectionBindings @($r,$b,$m) }
    }
    foreach ($kind in 'missingTitle','missingPopup','duplicatePopup','extra','duplicateWrapper') {
        $copy=[xml](Get-Content $path -Raw); $c=$copy.SelectSingleNode('/Prefab/Window/Widget/Children'); $ti=$c.SelectSingleNode('./Widget'); $po=$c.SelectSingleNode('./KingdomDecisionPopupWidget')
        switch ($kind) {
            missingTitle { [void]$c.RemoveChild($ti) }
            missingPopup { [void]$c.RemoveChild($po) }
            duplicatePopup { [void]$c.AppendChild($po.CloneNode($true)) }
            extra { [void]$c.AppendChild($copy.CreateElement('Widget')) }
            duplicateWrapper { $ti.SetAttribute('Id','ModifiedPoliticsNativeElectionBranch') }
        }
        Reject { Call WrapNativeElectionBranch @($c,$ti,$po) }
    }
    "PASS production wrapper, composed bindings, native subtree preservation, inline fourth tier and negative cases: $path"
}
$fixture="$repo/code/GUI/Prefabs/KingdomManagement/Decision/KingdomDecision.xml"
Compose $fixture
Compose $fixture
$installed='D:/Steam/steamapps/common/Mount & Blade II Bannerlord/Modules/SandBox/GUI/Prefabs/KingdomManagement/Decision/KingdomDecision.xml'
Compose $installed
$supporter=$a.GetType('ModifiedPolitics.SettlementAllocation.Presentation.SettlementElectionSupporterVM',$true)
$textWidget=[AppDomain]::CurrentDomain.GetAssemblies() | ForEach-Object { $_.GetType('TaleWorlds.GauntletUI.BaseTypes.TextWidget',$false) } | Where-Object { $_ } | Select-Object -First 1
Assert ($null -ne $textWidget) 'Installed TextWidget type not loaded'
Assert ($textWidget.GetProperty('Text').PropertyType -eq [string]) 'Native TextWidget.Text contract changed'
Assert ($supporter.GetProperty('VoteWeightText').PropertyType -eq $textWidget.GetProperty('Text').PropertyType) 'Supporter text binding has incompatible type'
Call RequireTextProperties @($supporter,[string[]]@('VoteWeightText')) | Out-Null
Reject { Call RequireTextProperties @($supporter,[string[]]@('VoteWeight')) }
foreach($weight in 0..4) {
    $vm=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($supporter)
    $supporter.GetField('<VoteWeight>k__BackingField',[Reflection.BindingFlags]'Instance,NonPublic').SetValue($vm,$weight)
    Assert ($supporter.GetProperty('VoteWeight').GetValue($vm) -eq $weight) 'Numeric vote changed'
    $label=$supporter.GetProperty('VoteWeightText').GetValue($vm)
    Assert ($label -is [string] -and $label -ceq $weight.ToString([Globalization.CultureInfo]::InvariantCulture)) 'Incorrect supporter vote text'
}
'PASS crash regression: native text contract, integer rejection, 0-4 string labels and obsolete XML binding rejection'
$language=[xml](Get-Content "$repo/ModifiedPolitics/ModifiedPolitics/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml" -Raw)
$ids=@{}; foreach ($s in $language.SelectNodes('//string')) { Assert (!$ids.ContainsKey($s.id)) "Duplicate localization: $($s.id)"; $ids[$s.id]=$true }
'PASS localization XML and unique IDs'
'BLOCKED full LoadFragment I/O fallback integration and Gauntlet/runtime R01-R22: require initialized game and test save'

