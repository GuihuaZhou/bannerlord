# Production resources and reflection binding checks for the independent faction council movie.
$ErrorActionPreference='Stop'
$module=(Resolve-Path "$PSScriptRoot/../ModifiedPolitics").Path
$bin="$module/bin/Debug/netstandard2.0"
foreach($dll in Get-ChildItem $bin -Filter '*.dll'){try{[void][Reflection.Assembly]::LoadFrom($dll.FullName)}catch{}}
$a=[Reflection.Assembly]::LoadFrom("$bin/ModifiedPolitics.dll")
function Assert($condition,$message){if(!$condition){throw $message}}
$documents=@{}
foreach($name in 'FactionCouncil','FactionCouncilCard','FactionCouncilInfoPanel'){
    $source="$module/SettlementAllocation/UI/$name.xml"
    $built="$bin/GUI/Prefabs/$name.xml"
    Assert ((Get-FileHash $source).Hash -eq (Get-FileHash $built).Hash) "Stale movie: $name"
    $documents[$name]=[xml](Get-Content $built -Raw)
    Assert (!$documents[$name].SelectSingleNode("//*[starts-with(name(),'SettlementElection') or @DataSource='{SettlementElection}']")) "Shared kingdom binding in $name"
}
$main=$documents.FactionCouncil
$card=$documents.FactionCouncilCard
Assert ($main.SelectNodes("//ButtonWidget[@Command.Click='ExecuteNext']").Count -eq 1) 'One next-round button'
Assert ($main.SelectNodes("//KingdomDecisionPopupWidget[@IsKingsDecisionDone='@IsRulingDone' and @Command.FinalDone='ExecuteRulingDone']").Count -eq 1) 'Native completion widget closes only after the ruling seal'
Assert (!$main.SelectSingleNode("//*[@Command.FinalDone='ExecuteNext']")) 'Native completion controller must not advance faction rounds'
Assert ($main.SelectSingleNode("//ScrollablePanel[@HorizontalScrollbar='HorizontalScrollbar' and @AutoHideScrollBars='true']//FactionCouncilCard")) 'Horizontal candidate scrolling'
Assert (!$card.SelectSingleNode("//ScrollablePanel|//ScrollbarWidget|//Standard.VerticalScrollbar")) 'Supporter pages have no scrollbar'
Assert ($card.SelectSingleNode("//BrushWidget[@Brush='Popup.Frame' and @DoNotAcceptEvents='true']")) 'Finance-style frame does not intercept events'
Assert ($card.SelectSingleNode("//ListPanel[@DataSource='{Supporters}']//TextWidget[@Text='@Name']")) 'Supporter clan name is visible'
Assert ($card.SelectSingleNode("//ButtonWidget[@Command.Click='ExecutePreviousPage']") -and $card.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteNextPage']")) 'Independent supporter page controls'
Assert ($card.SelectSingleNode("//ButtonWidget[@Command.Click='ExecutePreviousPage' and @Brush='ButtonRightBigArrowBrush1']") -and $card.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteNextPage' and @Brush='ButtonLeftBigArrowBrush1']")) 'Reuse encyclopedia history arrows'
Assert (!$card.SelectSingleNode("//TextWidget[@Text='@PageText']")) 'Pagination has no numeric page label'
Assert ($card.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteSelect']")) 'Select a candidate or supporter'
Assert ($card.SelectNodes("//ButtonWidget[@Command.Click='ExecuteNegotiate' and @IsVisible='@ShowNegotiate' and @Brush='Encyclopedia.NoAudioButton']").Count -eq 2) 'Selected candidate and member expose text negotiation'
Assert ($card.SelectNodes("//ButtonWidget[@Command.Click='ExecuteNegotiate' and @IsEnabled='@CanNegotiate' and @UpdateChildrenStates='true']").Count -eq 2) 'Both negotiation actions reflect the disabled state in their children'
Assert ($card.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteSupport' and @IsVisible='@ShowSupport' and @IsEnabled='@CanSupport']")) 'Candidate card has direct support action'
Assert ($card.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteSupport' and @VerticalAlignment='Bottom']")) 'Support is below negotiation'
Assert ($card.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteNegotiate' and @VerticalAlignment='Top']")) 'Candidate negotiation is above support'
Assert ($card.SelectSingleNode("//BrushWidget[@Brush='SPOptions.Dropdown.Extension' and @SuggestedWidth='120' and @IsVisible='@SupportDropdownOpen']//ListPanel[@DataSource='{SupportChoices}']")) 'Support list is anchored to the card and uses the native dropdown background'
Assert (!$card.SelectSingleNode("//ListPanel[@DataSource='{SupportChoices}']//*[@Command.HoverBegin or @Command.HoverEnd or self::HintWidget]")) 'Vote options do not display hover tooltips'
Assert (!$main.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteConfirmSupport']")) 'Support list commits a selected tier without an extra confirmation'
Assert ($main.SelectNodes("//ButtonWidget[@Command.Click='ExecuteCancelSupport' and @IsVisible='@SupportChoosing']").Count -ge 2) 'Outside-click dismissal covers both main panels'
foreach($action in 'ExecuteSupport','ExecuteNegotiate'){
    $button=$card.SelectSingleNode("//ButtonWidget[@Command.Click='$action']")
    Assert ($button.SelectNodes("./Children/Widget[@Sprite='BlankWhiteSquare_9' and @DoNotAcceptEvents='true']").Count -eq 2) "$action has its own non-interactive border and fill"
    Assert ($button.GetAttribute('DoNotPassEventsToChildren') -eq 'true') "$action receives clicks itself"
}
$memberAction=$card.SelectSingleNode("//ListPanel[@DataSource='{Supporters}']//ButtonWidget[@Command.Click='ExecuteNegotiate']")
Assert ($memberAction.SelectNodes("./Children/Widget[@Sprite='BlankWhiteSquare_9' and @DoNotAcceptEvents='true']").Count -eq 2) 'Member negotiation matches candidate action border'
Assert ($card.SelectSingleNode("//ListPanel[@DataSource='{Supporters}']//ButtonWidget[@Command.Click='ExecuteRevoke' and @IsVisible='@ShowRevoke' and @IsEnabled='@CanRevoke']")) 'Selected player supporter may withdraw an eligible ballot'
Assert (!$main.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteSupportSelection' or @Command.Click='ExecuteNegotiateSelection']")) 'No shared action bar'
$viewType=$a.GetType('ModifiedPolitics.SettlementAllocation.Presentation.FactionCouncilVM',$true)
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$kingdomView=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($viewType)
$viewType.GetField('_kingdom',$flags).SetValue($kingdomView,$true)
Assert (!$viewType.GetProperty('CanTalk',$flags).GetValue($kingdomView)) 'A kingdom view without a paused live candidate session cannot negotiate'
Assert ($viewType.GetProperty('SettlementInfo').PropertyType.Name -eq 'FactionCouncilInfoVM') 'Settlement info must use the copied VM'
$sharedFields=@($viewType.GetFields([Reflection.BindingFlags]'Public,NonPublic,Instance') |
    Where-Object { $_.FieldType.Name -in @('SettlementElectionVM','SettlementElectionInfoVM','KingdomDecisionsVM') })
Assert ($sharedFields.Count -eq 0) 'Faction VM cannot own kingdom UI state'
$bindings=0
function Walk-Binding($node,[Type]$scope,[Type[]]$parents){
    if($node.NodeType -ne [Xml.XmlNodeType]::Element){return}
    if($documents.ContainsKey($node.Name)){
        Walk-Binding $documents[$node.Name].SelectSingleNode('/Prefab/Window/*') $scope $parents
        return
    }
    $itemScope=$null
    if($node.HasAttribute('DataSource')){
        $path=$node.GetAttribute('DataSource').Trim('{}')
        if($path -eq '..'){
            Assert ($parents.Count -gt 0) 'Missing parent VM'
            $scope=$parents[-1]
            $parents=if($parents.Count -gt 1){$parents[0..($parents.Count-2)]}else{@()}
        }else{
            $parents=@($parents)+@($scope)
            foreach($part in $path.Split('\')){
                $property=$scope.GetProperty($part)
                Assert ($null -ne $property) "Missing datasource $($scope.Name).$part"
                $scope=$property.PropertyType
            }
            if($scope.IsGenericType){
                $itemScope=$scope.GetGenericArguments()[0]
                $scope=$parents[-1]
                $parents=if($parents.Count -gt 1){$parents[0..($parents.Count-2)]}else{@()}
            }
        }
    }
    foreach($attr in $node.Attributes){
        if($attr.Name.StartsWith('Command.')){
            Assert (@($scope.GetMethods()|Where-Object Name -eq $attr.Value).Count -gt 0) "Missing command $($scope.Name).$($attr.Value)"
            $script:bindings++
        }elseif($attr.Value -match '^@([A-Za-z][A-Za-z0-9_]*)$'){
            $p=$scope.GetProperty($Matches[1])
            Assert ($null -ne $p) "Missing binding $($scope.Name).$($Matches[1])"
            if($attr.Name -eq 'Text'){Assert ($p.PropertyType -eq [string]) "Text needs string: $($scope.Name).$($p.Name)"}
            $script:bindings++
        }
    }
    foreach($child in $node.ChildNodes){
        if($child.Name -eq 'ItemTemplate' -and $itemScope){
            Walk-Binding $child $itemScope (@($parents)+@($scope))
        }else{Walk-Binding $child $scope $parents}
    }
}
Walk-Binding $main.SelectSingleNode('/Prefab/Window/*') ($a.GetType('ModifiedPolitics.SettlementAllocation.Presentation.FactionCouncilVM',$true)) @()
"PASS independent movie packaging, all $bindings VM bindings, horizontal cards and vertical supporter controls"
$language=[xml](Get-Content "$module/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml" -Raw)
$text=(Get-Content "$module/SettlementAllocation/Presentation/FactionCouncil*.cs" -Raw)-join [Environment]::NewLine
foreach($m in [regex]::Matches($text,'\{=(MP_[A-Za-z0-9_]+)\}([^"]+)')){
    $id=$m.Groups[1].Value
    $entry=$language.SelectNodes("//string[@id='$id']")
    Assert ($entry.Count -eq 1) "Missing translation $id"
    Assert (([regex]::Matches($m.Groups[2].Value,'\{[A-Z0-9_]+\}').Value -join ',') -eq
        ([regex]::Matches($entry[0].text,'\{[A-Z0-9_]+\}').Value -join ',')) "Placeholder mismatch $id"
}
'PASS independent faction UI localization'
# Regression for dump 2026-12-31_15.21.34: a float binding fails during card insertion,
# and the map global layer polls game keys even if the user has not pressed a shortcut.
$game=Join-Path ([IO.Path]::GetDirectoryName($bin)) '..'
$gameBin='D:/Steam/steamapps/common/Mount & Blade II Bannerlord/bin/Win64_Shipping_Client'
$widgets=[Reflection.Assembly]::LoadFrom("$gameBin/TaleWorlds.GauntletUI.ExtraWidgets.dll")
$fill=$widgets.GetType('TaleWorlds.GauntletUI.ExtraWidgets.FillBarWidget',$true)
$cardType=$a.GetType('ModifiedPolitics.SettlementAllocation.Presentation.FactionCouncilCardVM',$true)
$percentage=$cardType.GetProperty('Percentage')
foreach($attribute in 'CurrentAmount','InitialAmount'){
    Assert ($percentage.PropertyType -eq $fill.GetProperty($attribute).PropertyType) "Native FillBarWidget.$attribute type mismatch"
}
$uninitialized=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($fill)
$rejected=$false
try{$fill.GetProperty('CurrentAmount').SetValue($uninitialized,[single]47)}catch{
    $rejected=$_.Exception.GetBaseException() -is [ArgumentException]
}
Assert $rejected 'The old Single binding must reproduce the native setter failure'
$instance=[Reflection.BindingFlags]'Instance,NonPublic'
$cardVm=$cardType.GetConstructors($instance)[0].Invoke([object[]]@($null,$null))
$update=$cardType.GetMethod('Update',$instance)
$update.Invoke($cardVm,[object[]]@(7,15))
Assert ($percentage.GetValue($cardVm) -eq 46) 'Integer support percentage follows the kingdom widget contract'
$update.Invoke($cardVm,[object[]]@(0,0))
Assert ($percentage.GetValue($cardVm) -eq 0) 'Empty vote set must not divide by zero'
$screenSource=Get-Content "$module/SettlementAllocation/Presentation/FactionCouncilScreen.cs" -Raw
$focus=$screenSource.IndexOf('_layer.IsFocusLayer = true')
foreach($category in 'Generic','GenericPanelGameKeyCategory','GenericCampaignPanelsGameKeyCategory'){
    $registration=$screenSource.IndexOf('RegisterHotKeyCategory(HotKeyManager.GetCategory("'+$category+'"))')
    Assert ($registration -ge 0 -and $registration -lt $focus) "Register $category before exposing faction input"
}
'PASS native progress setter regression, integer values and map-navigation input registration'
'BLOCKED actual Gauntlet loading, clipping, scrollbar hiding, input and negotiation return: require initialized game and save'

Assert (!$main.SelectSingleNode("//*[@IsVisible='@HasChoices' or @Text='@ChoiceTitle' or @Id='FactionChoiceClip']")) 'Removed generic voting stance popup; support remains on cards'
