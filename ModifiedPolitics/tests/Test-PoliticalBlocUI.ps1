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
$portrait = $panel.SelectSingleNode("//Widget[@IsVisible='@HasPortrait']")
if ($row.SuggestedHeight -ne $officePanel.SelectSingleNode("//ButtonWidget[@Command.Click='ExecuteSelect']").SuggestedHeight -or
    $row.SelectNodes('.//TextWidget').Count -ne 1 -or !$row.SelectSingleNode(".//TextWidget[@Text='@Name']") -or
    !$row.SelectSingleNode(".//MaskedTextureWidget[@DataSource='{Banner}']") -or
    $panel.OuterXml -match '@(SegmentWidth|SegmentColor|Header|Leader|CountText)\b') {
    throw 'Expected a compact faction row with only the banner and name'
}
if ($portrait.SuggestedWidth -ne $governor.SuggestedWidth -or $portrait.SuggestedHeight -ne $governor.SuggestedHeight) {
    throw 'Faction portrait does not match the governor card'
}
$detail = $panel.SelectSingleNode("//ListPanel[@DataSource='{Selected}']")
if (!$detail.SelectSingleNode(".//Widget[@IsVisible='@HasChair']//ButtonWidget[@Command.Click='ExecuteBlocAction']//TextWidget[@Text='@BlocActionText']")) {
    throw 'Faction action must be bound inside the chair panel'
}
$members = $detail.SelectSingleNode(".//ListPanel[@DataSource='{Members}']")
if ($members.SelectNodes(".//ButtonWidget[@Command.Click='ExecuteClanLink']").Count -ne 2 -or
    !$members.SelectSingleNode(".//ImageIdentifierWidget[@DataSource='{LeaderVisual\ImageIdentifier}']") -or
    !$panel.SelectSingleNode("//ListPanel[@Id='BlocList']//ButtonWidget[@Command.Click='ExecuteCreate' and @IsEnabled='@CanCreate']")) {
    throw 'Missing leader portrait, clan link or founding command'
}
if (!$detail.SelectSingleNode(".//TextWidget[@Text='@MembersTitle' and @IsVisible='@HasChair']") -or
    $members.SelectSingleNode(".//*[@Sprite='GradientDivider_9']")) {
    throw 'Unexpected independent heading or member row divider'
}
$dialog = $panel.SelectSingleNode("//BrushWidget[@DataSource='{Dialog}' and @Brush='Frame1Brush']")
if (!$dialog.SelectSingleNode(".//ListPanel[@IsVisible='@ShowTopics']//ButtonWidget[@Command.Click='ExecuteAction']") -or
    !$dialog.SelectSingleNode(".//ButtonWidget[@IsVisible='@Offering' and @Command.Click='ExecuteAction']") -or
    $dialog.SelectNodes(".//BarterItemCountControlButtonWidget[@Command.MoveOne]").Count -ne 2 -or
    !$dialog.SelectSingleNode(".//SliderWidget//ImageWidget[@Brush='Barter.Slider.Handle']")) {
    throw 'Missing negotiation topic, submission action or native barter controls'
}
if (!$dialog.SelectSingleNode(".//IntegerInputTextWidget[@IntText='@Gift' and @MinInt='0']") -or
    !$dialog.SelectSingleNode(".//SliderWidget[@ValueInt='@Gift' and @MinValueInt='0']") -or
    !$dialog.SelectSingleNode(".//ButtonWidget[@Command.Click='ExecuteAction' and @IsEnabled='@CanAct']")) {
    throw 'Invitation amount binding or action is missing'
}
if (!$members.SelectSingleNode(".//ButtonWidget[@Command.Click='ExecuteNegotiate' and @IsVisible='@CanNegotiate']//TextWidget[@Text='@NegotiateText']") -or
    !$members.SelectSingleNode(".//TextWidget[@Text='@Voice' and @Brush.TextHorizontalAlignment='Center']")) {
    throw 'Missing clan action or centered voice'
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
        !$screen.SelectSingleNode("//ListPanel[@DataSource='{Selected}']//ListPanel[@DataSource='{Members}']")) {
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
'PASS faction resources, both tab orders, selection paths and Chinese placeholders'
