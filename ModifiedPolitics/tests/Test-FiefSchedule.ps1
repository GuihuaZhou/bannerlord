# Campaign-free regression for the production phase journal. Native references are bound by their stable IDs.
$ErrorActionPreference = 'Stop'
$bin=(Resolve-Path "$PSScriptRoot/../ModifiedPolitics/bin/Debug/netstandard2.0").Path
foreach($dll in Get-ChildItem $bin -Filter '*.dll'){try{[void][Reflection.Assembly]::LoadFrom($dll.FullName)}catch{}}
$assembly=[Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$static=[Reflection.BindingFlags]'Static,NonPublic'
$type=$assembly.GetType('ModifiedPolitics.SettlementAllocation.Persistence.FiefSchedule',$true)
function Assert($value,$message){if(!$value){throw $message}}
function New-Native($type,$id) {
    $value=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($type)
    $value.StringId=$id
    return $value
}
$kingdom=New-Native ([TaleWorlds.CampaignSystem.Kingdom]) realm
$site=New-Native ([TaleWorlds.CampaignSystem.Settlements.Settlement]) site
$a=New-Native ([TaleWorlds.CampaignSystem.Clan]) leader_a
$b=New-Native ([TaleWorlds.CampaignSystem.Clan]) leader_b
$c=New-Native ([TaleWorlds.CampaignSystem.Clan]) member
$d=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([TaleWorlds.CampaignSystem.Election.SettlementClaimantDecision])
$d.GetType().BaseType.GetField('_kingdom',$flags).SetValue($d,$kingdom)
$d.GetType().GetField('Settlement').SetValue($d,$site)
$journal=[Activator]::CreateInstance($type,$true)
$rosters=[TaleWorlds.CampaignSystem.Clan[][]]@(@($a,$c),@($b))
$type.GetMethod('Create',$flags).Invoke($journal,[object[]]@($d,$rosters,[double]100))
$entry=$type.GetMethod('Find',$flags).Invoke($journal,[object[]]@($d))
Assert (@($entry.Elements('meeting')).Count -eq 2) 'Issues must exist immediately for both factions'
Assert ([double]$entry.Attribute('deadline') -eq 103) 'Response deadline must start at admission'
$script:draws=0
$draw=[Func[int]]{$script:draws++;return $script:draws}
$type.GetMethod('Begin',$flags).Invoke($journal,[object[]]@($d,[double]101,$draw))
Assert ([double]$entry.Attribute('deadline') -eq 104) 'Early response starts a fresh three-day council window'
$meetings=@($entry.Elements('meeting'))
Assert ([double]$meetings[0].Attribute('due') -eq 102 -and [double]$meetings[1].Attribute('due') -eq 103) 'Fixed random dates'
$type.GetMethod('Begin',$flags).Invoke($journal,[object[]]@($d,[double]102,$draw))
Assert ($script:draws -eq 2) 'Refreshing must not redraw'
$due=$type.GetMethod('Due',$static)
Assert (!$due.Invoke($null,[object[]]@($entry,$meetings[0],[double]101.9))) 'No premature meeting'
Assert ($due.Invoke($null,[object[]]@($entry,$meetings[0],[double]102))) 'Meeting on its saved date'
$root=$type.GetField('_root',$flags)
$xml=$root.GetValue($journal).ToString()
$loaded=[Activator]::CreateInstance($type,$true)
$root.SetValue($loaded,[Xml.Linq.XElement]::Parse($xml))
Assert ($root.GetValue($loaded).ToString() -ceq $xml) 'Reload preserves stage and meeting dates'
Assert (!$type.GetMethod('Ready',$flags).Invoke($journal,[object[]]@($d))) 'Kingdom preparation blocked during councils'
$all=$type.GetMethod('AllFinished',$static)
$meetings[0].SetAttributeValue('state','done')
Assert (!$all.Invoke($null,[object[]]@($entry))) 'One outstanding faction blocks the kingdom'
$meetings[1].SetAttributeValue('state','expired')
Assert ($all.Invoke($null,[object[]]@($entry))) 'Unheld player-led council may expire'
$entry.SetAttributeValue('phase','kingdom')
Assert ($type.GetMethod('Ready',$flags).Invoke($journal,[object[]]@($d))) 'Ready only after phase transition'
$type.GetMethod('End',$flags).Invoke($journal,[object[]]@($d))
Assert (!$type.GetMethod('Has',$flags).Invoke($journal,[object[]]@($d))) 'Cancellation removes schedule'
'PASS immediate issues, early response, fixed daily dates, reload, all-faction gate and unheld expiry'
