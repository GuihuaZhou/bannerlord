# Static Gauntlet checks against either the repository prefab or an installed kingdom screen.
param(
    [string]$KingdomPrefab = "$PSScriptRoot/../../code/GUI/Prefabs/KingdomManagement/KingdomManagement.xml",
    [string]$Configuration = 'Debug'
)
$ErrorActionPreference = 'Stop'
$module = "$PSScriptRoot/../ModifiedPolitics"
$bin = "$module/bin/$Configuration/netstandard2.0"
foreach ($file in 'PoliticalBloc/UI/BlocTab.xml','PoliticalBloc/UI/BlocPanel.xml',
                  'HeroOffices/UI/KingdomOfficeTab.xml','HeroOffices/UI/KingdomOfficesPanel.xml',
                  'ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml') {
    if ((Get-FileHash "$module/$file").Hash -ne (Get-FileHash "$bin/$file").Hash) {
        throw "Stale UI resource: $file"
    }
}
$panel = [xml](Get-Content "$bin/PoliticalBloc/UI/BlocPanel.xml" -Raw -Encoding UTF8)
$tab = [xml](Get-Content "$bin/PoliticalBloc/UI/BlocTab.xml" -Raw -Encoding UTF8)
$office = [xml](Get-Content "$bin/HeroOffices/UI/KingdomOfficeTab.xml" -Raw -Encoding UTF8)
$officePanel = [xml](Get-Content "$module/HeroOffices/UI/KingdomOfficesPanel.xml" -Raw)
$governor = ([xml](Get-Content "$module/KingdomFief/UI/KingdomGovernorCard.xml" -Raw)).DocumentElement
$row = $panel.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteSelect']")
$portrait = $panel.SelectSingleNode("//ButtonWidget[@IsVisible='@HasPortrait' and @Command.Click='ExecuteChairLink']")
if ($row.SuggestedHeight -ne $officePanel.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteSelect']").SuggestedHeight -or
    $row.SelectNodes('.//TextWidget').Count -ne 1 -or !$row.SelectSingleNode(".//TextWidget[@Text='@Name']") -or
    !$row.SelectSingleNode(".//MaskedTextureWidget[@DataSource='{Banner}']") -or
    $panel.OuterXml -match '@(SegmentWidth|SegmentColor|Header|Leader|CountText)\b') {
    throw 'Expected a compact faction row with only the banner and name'
}
if ($portrait.SuggestedWidth -ne $governor.SuggestedWidth -or $portrait.SuggestedHeight -ne $governor.SuggestedHeight) {
    throw 'Faction portrait does not match the governor card'
}
if (!$panel.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteMembers' and @IsSelected='@ShowingMembers']") -or
    !$panel.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteDecisions' and @IsSelected='@ShowingDecisions']") -or
    !$panel.SelectSingleNode("//Widget[@IsVisible='@ShowingMembers']//ListPanel[@DataSource='{Selected\Members}']") -or
    !$panel.SelectSingleNode("//ListPanel[@Id='BlocIssues']//ButtonWidget[@Command.Click='ExecuteEntry' and @HorizontalAlignment='Right' and @IsEnabled='@CanEnter']") -or
    !$panel.SelectSingleNode("//ListPanel[@Id='BlocIssues']//TextWidget[@Text='@Title' and @Brush.TextHorizontalAlignment='Left']") -or
    !$panel.SelectSingleNode("//ListPanel[@Id='BlocIssues']/ItemTemplate/Widget[@MarginBottom='16']") -or
    $panel.SelectSingleNode("//ListPanel[@Id='BlocIssues']/ItemTemplate/Widget[@Sprite or @Color or @Brush] | //ListPanel[@Id='BlocIssues']/ItemTemplate/Widget/Children/Widget[@Sprite or @Color or @Brush]")) {
    throw 'Faction overview, decision list, member positions or guarded election entry missing'
}
$detail = $panel.SelectSingleNode("//ListPanel[@Id='BlocDetails']")
if (!$detail.SelectSingleNode(".//Widget[@IsVisible='@HasChair']//ButtonWidget[@Command.Click='ExecuteBlocAction']//TextWidget[@Text='@BlocActionText']")) {
    throw 'Faction action must be bound inside the chair panel'
}
$sectionSwitch = $detail.SelectSingleNode("./Children/Widget[@Id='BlocSectionSwitch' and @IsVisible='@CanShowDecisions']")
if (!$sectionSwitch -or $sectionSwitch.SelectNodes("./Children/ButtonWidget").Count -ne 2 -or
    $sectionSwitch.SelectSingleNode("descendant-or-self::*[@Sprite or (@Brush and not(self::TextWidget))]") -or
    !$sectionSwitch.SelectSingleNode("preceding-sibling::ListPanel[@DataSource='{Selected}']//TextWidget[@Text='@Summary']") -or
    !$sectionSwitch.SelectSingleNode("following-sibling::Widget[@IsVisible='@ShowingDecisions']")) {
    throw 'Expected two frameless section switches below the shared faction summary'
}
foreach ($name in 'Members','Decisions') {
    $button = $sectionSwitch.SelectSingleNode("./Children/ButtonWidget[@Command.Click='Execute$name' and @IsSelected='@Showing$name' and @UpdateChildrenStates='true']")
    if (!$button -or !$button.SelectSingleNode("./Children/TextWidget[@Brush='Clan.TabControl.Text' and @Brush.FontSize='36' and @Text='@${name}Text' and @AlphaFactor='@${name}Alpha']")) {
        throw "Missing native text tab or selection style for $name"
    }
}
$members = $detail.SelectSingleNode(".//ListPanel[@DataSource='{Selected\Members}']")
if ($members.SelectNodes(".//ButtonWidget[@Command.Click='ExecuteClanLink']").Count -ne 2 -or
    !$members.SelectSingleNode(".//ImageIdentifierWidget[@DataSource='{LeaderVisual\ImageIdentifier}']") -or
    !$panel.SelectSingleNode("//ListPanel[@Id='BlocList']//ButtonWidget[@Command.Click='ExecuteCreate' and @IsEnabled='@CanCreate']")) {
    throw 'Missing leader portrait, clan link or founding command'
}
if (!$detail.SelectSingleNode(".//TextWidget[@Text='@MembersTitle' and @IsVisible='@Independent']") -or
    $members.SelectSingleNode(".//*[@Sprite='GradientDivider_9']")) {
    throw 'Unexpected independent heading or member row divider'
}
$dialog = $panel.SelectSingleNode("//BrushWidget[@DataSource='{Dialog}' and @Brush='Frame1Brush']")
foreach ($section in '@LeaderTitle','@Heading','@MembersTitle') {
    if (!$detail.SelectSingleNode(".//TextWidget[@Text='$section' and @Brush.TextHorizontalAlignment='Left']/following-sibling::*[1][@Sprite='GradientDivider_9']")) {
        throw "Missing faction heading or divider: $section"
    }
}
$surface = $dialog.SelectSingleNode(".//Widget[@Id='NegotiationSurface']")
$trade = $surface.SelectSingleNode(".//Widget[@Id='TradeBox']")
if (!$trade -or $dialog.SelectSingleNode(".//*[@Text='@Feedback' or @Text='@HintSymbol' or @DataSource='{FactorHint}']") -or
    !$dialog.SelectSingleNode("./Children/Widget[@Id='ClanProfile']//ButtonWidget[@Command.Click='ExecuteClanLink' and .//ImageIdentifierWidget[@DataSource='{LeaderVisual\ImageIdentifier}'] and .//MaskedTextureWidget[@DataSource='{Banner}']]") -or
    !$dialog.SelectSingleNode("./Children/ButtonWidget[@Command.Click='ExecuteBack' and @Brush='Popup.CloseButton' and @HorizontalAlignment='Right' and @VerticalAlignment='Top' and @MarginTop='8' and @MarginRight='8']") -or
    !$surface.SelectSingleNode(".//ButtonWidget[@Command.Click='ExecuteReset']") -or
    $dialog.SelectSingleNode(".//*[@Id='Acceptance' or @Text='@BackText']")) {
    throw 'Check profile, reset, close button and removal of acceptance bar'
}
if ($dialog.SelectNodes(".//ScrollablePanel").Count -ne 3 -or
    !$dialog.SelectSingleNode(".//ButtonWidget[@Command.Click='ExecuteFaction' and @IsSelected='@FactionActive']") -or
    !$dialog.SelectSingleNode(".//ButtonWidget[@Command.Click='ExecuteFiefs' and @IsEnabled='@CanDiscussFiefs']") -or
    !$surface.SelectSingleNode(".//Widget[@IsVisible='@FiefActive']//ScrollablePanel//ListPanel[@DataSource='{Positions}']") -or
    !$trade.SelectSingleNode(".//ScrollablePanel//GridWidget[@Id='ProposalGrid']//HintWidget[@IsVisible='@HasHint']") -or
    !$dialog.SelectSingleNode(".//BrushWidget[@Id='ProposalMenu']//ScrollablePanel//ListPanel[@DataSource='{Choices}']")) {
    throw 'Negotiation tabs, scrollable stances, draft cards or proposal menu are missing'
}
$menu = $dialog.SelectSingleNode("./Children/BrushWidget[@Id='ProposalMenu' and @Brush='SPOptions.Dropdown.Extension']")
$profile = $dialog.SelectSingleNode("./Children/Widget[@Id='ClanProfile']")
$category = $dialog.SelectSingleNode("./Children/Widget[.//TextWidget[@Text='@Category']]")
if (!$category -or $category.SelectSingleNode("descendant-or-self::*[@IsVisible or @IsHidden]") -or
    !$menu.SelectSingleNode(".//ButtonWidget[@Command.Click='ExecuteAddGold' and @IsVisible='@CanOfferGold']")) {
    throw 'Keep faction navigation visible regardless of the available proposals'
}
if (!$profile.SelectSingleNode(".//ButtonWidget[@Command.Click='ExecuteClanLink' and @SuggestedHeight='68']//TextWidget[@Text='@ClanName']") -or
    $profile.SelectNodes(".//TextWidget[@MarginTop='71']").Count -ne 7 -or
    $profile.SelectSingleNode(".//Widget[@SuggestedWidth='1']") -or
    $trade.SelectSingleNode(".//*[@IsVisible='@IsItem']//*[@Sprite='Barter\Gold' or @Sprite='General\Icons\Influence@2x']") -or
    $trade.SelectNodes(".//*[@IsVisible='@IsItem']//TextWidget[@MarginLeft='52']").Count -ne 2) {
    throw 'Check clan header, icon-free proposal tiles and retained text inset'
}
if ($profile.HorizontalAlignment -ne 'Center' -or !$dialog.SelectSingleNode("./Children/Widget[@Id='ProfileDivider']") -or
    $menu.SelectNodes(".//ImageWidget[@Brush='Standard.DropdownItem']").Count -ne 2 -or
    !$trade.SelectSingleNode(".//GridWidget[@DataSource='{DisplayItems}' and @ColumnCount='2']//ButtonWidget[@IsVisible='@IsAdd' and @Command.Click='ExecuteActivate']") -or
    !$trade.SelectSingleNode(".//*[@IsVisible='@IsItem']//ButtonWidget[@Command.Click='ExecuteRemove']") -or
    !$trade.SelectSingleNode(".//*[@IsVisible='@IsGold' and @Command.Click='ExecuteActivate']") -or
    $menu.MarginLeft -ne '@MenuLeft' -or $menu.MarginTop -ne '@MenuTop' -or
    $category.MarginTop -ne $surface.MarginTop -or $trade.HasAttribute('Sprite') -or
    !$dialog.SelectSingleNode(".//BrushWidget[@IsVisible='@ProposalOpen'][.//*[@DataSource='{Choices}'] and .//*[@Command.Click='ExecuteAddGold']]") -or
    !$surface.SelectSingleNode(".//ButtonWidget[@Command.Click='ExecuteReset']//*[@Text='@ResetText']") -or
    !$surface.SelectSingleNode(".//ButtonWidget[@Command.Click='ExecuteAction']")) {
    throw 'Check profile alignment, shared menu and local actions'
}
foreach ($command in 'ExecuteProposals','ExecuteAddGold','ExecuteConfirmGift','ExecuteCancelGift') {
    if (!$dialog.SelectSingleNode(".//ButtonWidget[@Command.Click='$command']")) { throw "Missing $command" }
}
foreach ($list in '{Choices}') {
    if (!$dialog.SelectSingleNode(".//*[@DataSource='$list']//ButtonWidget[@Command.Click='ExecuteMove']")) {
        throw "Missing proposal selection or removal in $list"
    }
}
$officeDetails = $officePanel.SelectSingleNode("//ListPanel[@Id='OfficeDetails']")
$holderRow = $officeDetails.SelectSingleNode(".//ListPanel[@DataSource='{Holders}']/ItemTemplate/Widget")
foreach ($side in 'MarginLeft','MarginRight') {
    $expected = [int]$officeDetails.GetAttribute($side) + [int]$holderRow.GetAttribute($side)
    if ([int]$detail.GetAttribute($side) -ne $expected) { throw "Faction content differs from office inset: $side" }
}
foreach ($heading in '@Heading','@MembersTitle') {
    if (!$detail.SelectSingleNode(".//TextWidget[@Text='$heading' and @MarginTop >= 30]")) { throw "Missing section spacing: $heading" }
}
$chairAction = $detail.SelectSingleNode(".//ButtonWidget[@Command.Click='ExecuteBlocAction']")
$memberAction = $members.SelectSingleNode(".//ButtonWidget[@Command.Click='ExecuteNegotiate']")
foreach ($attribute in 'SuggestedWidth','SuggestedHeight','HorizontalAlignment','VerticalAlignment','MarginRight','Brush') {
    if ($chairAction.GetAttribute($attribute) -ne $memberAction.GetAttribute($attribute)) { throw "Action mismatch $attribute" }
}
if ($dialog.SelectNodes(".//BarterItemCountControlButtonWidget[@Command.MoveOne]").Count -ne 2 -or
    !$dialog.SelectSingleNode(".//SliderWidget//ImageWidget[@Brush='Barter.Slider.Handle']")) {
    throw 'Missing native gold controls'
}
if (!$dialog.SelectSingleNode(".//IntegerInputTextWidget[@IntText='@Gift' and @MinInt='0']") -or
    !$dialog.SelectSingleNode(".//SliderWidget[@ValueInt='@Gift' and @MinValueInt='0']") -or
    !$dialog.SelectSingleNode(".//ButtonWidget[@Command.Click='ExecuteAction' and @IsEnabled='@CanAct']")) {
    throw 'Invitation amount binding or action is missing'
}
if (!$members.SelectSingleNode(".//ButtonWidget[@Command.Click='ExecuteNegotiate' and @IsVisible='@CanNegotiate']//TextWidget[@Text='@NegotiateText']") -or
    $members.SelectSingleNode(".//*[@Text='@Voice']")) {
    throw 'Missing clan action or unexpected member weight description'
}
$header = $panel.SelectSingleNode("//BrushListPanel/Children/Widget[@Sprite='SPKingdom\header_policies']")
if (!$header -or $header.HasChildNodes -or $header.SuggestedHeight -ne $officePanel.SelectSingleNode("//Widget[@Sprite='SPKingdom\header_policies']").SuggestedHeight) {
    throw 'Expected the empty office-style decorative header'
}
foreach ($selector in "@DataSource='{HeroVisual}'", "@IsVisible='@IsVacant'") {
    $slot = $officePanel.SelectSingleNode("//ButtonWidget[$selector]")
    if ($slot.SuggestedWidth -ne $portrait.SuggestedWidth -or $slot.SuggestedHeight -ne $portrait.SuggestedHeight) {
        throw "Office portrait size mismatch: $selector"
    }
}
$patches = Get-Content "$module/HeroOffices/UI/KingdomOfficePrefabExtensions.cs" -Raw
$widths = [regex]::Matches($patches, 'Value => "(\d+)"')
if ($widths.Count -ne 5) { throw 'Missing native tab widths' }
foreach ($width in $widths) {
    if ($width.Groups[1].Value -ne $tab.DocumentElement.SuggestedWidth) { throw 'Inconsistent kingdom tab widths' }
}
foreach ($order in 'office-first','bloc-first') {
    $screen = [xml](Get-Content $KingdomPrefab -Raw -Encoding UTF8)
    $tabs = $screen.SelectSingleNode('//KingdomTabControlListPanel/Children')
    $army = $tabs.SelectSingleNode("ButtonWidget[@Id='ArmiesTabButton']")
    $diplomacy = $tabs.SelectSingleNode("ButtonWidget[@Id='DiplomacyTabButton']")
    $officeNode = $screen.ImportNode($office.DocumentElement, $true)
    $blocNode = $screen.ImportNode($tab.DocumentElement, $true)
    foreach ($button in $officeNode, $blocNode) {
        if ($button.SuggestedHeight -ne $army.SuggestedHeight -or $button.PositionYOffset -ne $army.PositionYOffset -or
            $button.SuggestedWidth -ne $tab.DocumentElement.SuggestedWidth -or [int]$button.SuggestedWidth * 7 -gt 1380) {
            throw 'Kingdom tabs exceed the original six-tab span or differ from the native center tab'
        }
    }
    if ($order -eq 'office-first') { [void]$tabs.InsertAfter($officeNode, $army) }
    [void]$tabs.InsertBefore($blocNode, $diplomacy)
    if ($order -eq 'bloc-first') { [void]$tabs.InsertAfter($officeNode, $army) }
    if (($tabs.SelectNodes('ButtonWidget').Id -join ',') -notlike '*,ArmiesTabButton,OfficesTabButton,BlocsTabButton,DiplomacyTabButton') {
        throw "Unexpected kingdom navigation order: $order"
    }
    $anchor = $screen.SelectSingleNode("//DiplomacyPanel[@Id='DiplomacyPanel']")
    [void]$anchor.ParentNode.InsertAfter($screen.ImportNode($panel.DocumentElement, $true), $anchor)
    if (!$screen.SelectSingleNode("//Widget[@Id='BlocsPanel']//NavigatableListPanel[@DataSource='{Rows}']//ButtonWidget[@Command.Click='ExecuteSelect']") -or
        !$screen.SelectSingleNode("//ListPanel[@Id='BlocDetails']//ListPanel[@DataSource='{Selected\Members}']")) {
        throw 'Missing roster selection or member binding'
    }
}
$strings = [xml](Get-Content "$bin/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml" -Raw -Encoding UTF8)
$source = (Get-Content "$module/PoliticalBloc/UI/*.cs","$module/HeroOffices/UI/KingdomOfficeManagementVMMixin.cs" -Raw) -join [Environment]::NewLine
foreach ($match in [regex]::Matches($source, '\{=(MP_(?:Bloc\w+|PBV2_Royal))\}([^"]+)')) {
    $id = $match.Groups[1].Value
    $nodes = $strings.SelectNodes("//string[@id='$id']")
    if ($nodes.Count -ne 1) { throw "Missing or duplicate translation: $id" }
    $argsPattern = '\{[A-Z]+\}'
    if (([regex]::Matches($match.Groups[2].Value, $argsPattern).Value -join ',') -ne
        ([regex]::Matches($nodes[0].GetAttribute('text'), $argsPattern).Value -join ',')) {
        throw "Placeholder mismatch: $id"
    }
}
foreach ($expected in @{ MP_BlocNegotiated='协商成功'; MP_BlocNegotiationFailed='协商失败' }.GetEnumerator()) {
    if ($strings.SelectSingleNode("//string[@id='$($expected.Key)']").text -cne $expected.Value) {
        throw "Unexpected negotiation result text: $($expected.Key)"
    }
}
if ($source.Contains('MP_BlocPackageTerms') -or !$dialog.SelectSingleNode(".//TextWidget[@Text='@Notice']")) {
    throw 'Show only the negotiation result in the dialog'
}
'PASS faction resources, both tab orders, selection paths and Chinese placeholders'
