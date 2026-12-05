# Native kingdom decision UI reference index

HEAD: 779f4b7c64c2a5c8b1db8a9675cbd5b89996cf22

## Scope and method

Source: installed game DLLs under D:\Steam\steamapps\common\Mount & Blade II Bannerlord, not repository build outputs or Mod DLLs. Decompiled using dnSpy.Console's ILSpy backend. Direct references were enumerated from method-body IL using dnlib, including compiler-generated nested types, call/callvirt/newobj and method operands. This is a metadata call-site audit, not an interactive ILSpy Analyze UI run. Reflection, dynamically resolved calls and native engine behavior are outside this static scan. No Mod source changes, builds, deployment, commits or runtime acceptance tests.

Scanned the client bin and official module client DLLs (Native, SandBox, SandBoxCore, StoryMode, BirthAndDeath, CustomBattle, NavalDLC, Multiplayer), including generated managed DLLs for the requested call-site search. Native/unmanaged DLLs have no managed method bodies and were skipped. The caller list below is complete for direct matching IL references in this scope; repeated references in a method retain their IL offsets.

## Requested type names

MapScreen, GauntletKingdomScreen, KingdomState, CampaignUIHelper, ChangeClanInfluenceAction and INavigationHandler exist and have been exported. MapVM and IMapScreen do not exist in the scanned DLLs. MapScreen implements IMapStateHandler, IGameStateListener and IChatLogHandlerScreen. Related map presentation types are MapBarVM, MapNavigationVM and MapTimeControlVM, exported under their real names. INavigationHandler's concrete direct implementation is MapNavigationHandler; its navigation elements, permissions, helper and extension methods are exported. No fictitious MapVM.cs or IMapScreen.cs was created.

## Seven source trails

1. Notification creation/publication: Kingdom.AddDecision -> CampaignEventDispatcher / CampaignEvents.KingdomDecisionAdded -> DefaultLogsCampaignBehavior.OnKingdomDecisionAdded -> new KingdomDecisionMapNotification -> CampaignInformationManager.NewMapNoticeAdded -> MapNotificationVM / GauntletMapNotificationView. OnKingdomDecisionConcluded has the second constructor call site. MapNotificationVM maps KingdomDecisionMapNotification to KingdomVoteNotificationItemVM.
2. Expired player-king decision: KingdomDecision.NeedsPlayerResolution checks same player kingdom and either IsEnforced or TriggerTime.IsPast with player ruling clan. MapScreen.OnFrameTick queries unresolved decisions and calls OpenKingdom; this is distinct from the enforced critical-decision inquiry driven by OnHourlyTick / ShowNextKingdomDecisionPopup. GauntletKingdomScreen activates KingdomManagementVM; KingdomDecisionsVM.OnFrameTick / HandleNextDecision / HandleDecision asks for resolution with cancel disabled when NeedsPlayerResolution is true. KingdomDecisionProposalBehavior.UpdateKingdomDecisions also reads NeedsPlayerResolution when updating decisions.
3. Map to vote screen: KingdomVoteNotificationItemVM action -> Campaign.Current navigation handler's OpenKingdom(decision) extension -> KingdomNavigationElement.OpenView(parameters) / PrepareToOpenKingdomScreen / OpenKingdomAction -> GameStateManager.PushState(KingdomState) -> GauntletKingdomScreen.IGameStateListener.OnActivate -> Decision.HandleDecision(initial decision). MapScreen.OpenKingdom is a separate direct state-push entry without a preselected decision. MapNavigationVM/MapNavigationItemVM and GauntletMapBarGlobalLayer provide navigation-bar and panel shortcut entries.
4. Formal-vote exit restrictions: GauntletKingdomScreen.OnFrameTick sets MapScreen.NavigationHandler.IsNavigationLocked from Decision.IsActive. MapNavigationHelper.IsNavigationBarEnabled rejects locked navigation; element permission checks and MapNavigationExtensions route the UI. DecisionItemBaseVM owns active decision state and completion; KingdomManagementVM.OnFrameTick advances KingdomDecisionsVM. This is a UI/navigation restriction, not a global prohibition on every programmatic state pop: CloseKingdomScreen itself directly calls PopState.
5. ESC/close shortcuts: GauntletKingdomScreen.OnFrameTick handles only Confirm in the Decision.IsActive branch and reaches Exit / game key 40 / Confirm close handling only in the later non-vote branch. The global map-bar panel-switching path also routes through navigation permissions. EscapeMenuNavigationElement requires enabled navigation and an active MapState; GenericPanelGameKeyCategory and GenericCampaignPanelsGameKeyCategory expose actual bindings. InquiryData/InformationManager cover the modal query configuration; forced-decision queries disable the negative button.
6. Time/save restrictions: KingdomState is a menu state pushed over MapState. MapState.OnMapModeTick calls Campaign.RealTick/Tick only when the active state is that MapState; entering KingdomState removes that condition. GauntletMapBarGlobalLayer marks time control outside the map and disables its central control panel. MapScreen.IMapStateHandler.AfterTick accepts quicksave key 54 only with that MapScreen as TopScreen. Escape-menu saving cannot be reached through its normal permission path while KingdomState is active; SaveHandler auto-save also requires active MapState. This proves normal UI/state-path restrictions, not a blanket save ban for external code: SaveHandler methods should be inspected independently before claiming programmatic saves are rejected.
7. Influence insufficient balance: KingdomElection.HandleInfluenceCosts computes voter/override costs and calls ChangeClanInfluenceAction.Apply. That action adds the signed amount and dispatches OnClanInfluenceChanged; Clan.Influence setter assigns the value without clamping it to zero. Thus this mutation path can produce negative influence. DecisionOptionVM.RefreshSupportOptionEnabled checks available influence for the player's normal support buttons; those UI checks are not a second balance check in the action. The existing decision/model source remains the authority for each cost formula.

## Direct callers of requested members

### KingdomDecision.get_NeedsPlayerResolution

| Caller type | Method | IL offset | Assembly |
|---|---|---|---|
| TaleWorlds.CampaignSystem.CampaignBehaviors.KingdomDecisionProposalBehavior | UpdateKingdomDecisions | 0x004D | TaleWorlds.CampaignSystem.dll |
| TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.KingdomDecisionsVM | HandleDecision | 0x008E | TaleWorlds.CampaignSystem.ViewModelCollection.dll |
| TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.KingdomDecisionsVM | HandleDecision | 0x00BE | TaleWorlds.CampaignSystem.ViewModelCollection.dll |
| TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.KingdomDecisionsVM | HandleDecision | 0x015C | TaleWorlds.CampaignSystem.ViewModelCollection.dll |
| SandBox.View.Map.MapScreen/<>c | <OnFrameTick>b__228_0 | 0x0001 | SandBox.View.dll |

### KingdomDecision.get_NotifyPlayer

| Caller type | Method | IL offset | Assembly |
|---|---|---|---|
| TaleWorlds.CampaignSystem.CampaignBehaviors.DefaultLogsCampaignBehavior | OnKingdomDecisionAdded | 0x000D | TaleWorlds.CampaignSystem.dll |
| TaleWorlds.CampaignSystem.CampaignBehaviors.DefaultLogsCampaignBehavior | OnKingdomDecisionConcluded | 0x0022 | TaleWorlds.CampaignSystem.dll |
| SandBox.View.Map.MapScreen/<>c | <OnHourlyTick>b__212_1 | 0x0001 | SandBox.View.dll |
| SandBox.View.Map.MapScreen/<>c | <ShowNextKingdomDecisionPopup>b__217_0 | 0x0001 | SandBox.View.dll |

### KingdomDecision.get_PlayerExamined

No direct IL callers found in scanned assemblies. The property still exists; this does not imply its backing field is unused or that reflection cannot read it.

### KingdomDecisionsVM.get_IsCurrentDecisionActive

| Caller type | Method | IL offset | Assembly |
|---|---|---|---|
| TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.KingdomDecisionsVM | OnFrameTick | 0x0002 | TaleWorlds.CampaignSystem.ViewModelCollection.dll |
| SandBox.GauntletUI.Tutorial.TutorialHelper | get_IsKingdomDecisionPanelActiveAndHasOptions | 0x0037 | SandBox.GauntletUI.dll |

### KingdomDecisionsVM.get_IsActive

| Caller type | Method | IL offset | Assembly |
|---|---|---|---|
| SandBox.GauntletUI.GauntletKingdomScreen | get_IsMakingDecision | 0x000B | SandBox.GauntletUI.dll |
| SandBox.GauntletUI.GauntletKingdomScreen | OnFrameTick | 0x003B | SandBox.GauntletUI.dll |
| SandBox.GauntletUI.GauntletKingdomScreen | OnFrameTick | 0x0050 | SandBox.GauntletUI.dll |

### KingdomDecisionsVM.HandleDecision

| Caller type | Method | IL offset | Assembly |
|---|---|---|---|
| TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.KingdomDecisionsVM | OnFrameTick | 0x0073 | TaleWorlds.CampaignSystem.ViewModelCollection.dll |
| TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.KingdomDecisionsVM | HandleNextDecision | 0x0020 | TaleWorlds.CampaignSystem.ViewModelCollection.dll |
| SandBox.GauntletUI.GauntletKingdomScreen | TaleWorlds.Core.IGameStateListener.OnActivate | 0x014C | SandBox.GauntletUI.dll |

### KingdomDecisionMapNotification..ctor

| Caller type | Method | IL offset | Assembly |
|---|---|---|---|
| TaleWorlds.CampaignSystem.CampaignBehaviors.DefaultLogsCampaignBehavior | OnKingdomDecisionAdded | 0x0051 | TaleWorlds.CampaignSystem.dll |
| TaleWorlds.CampaignSystem.CampaignBehaviors.DefaultLogsCampaignBehavior | OnKingdomDecisionConcluded | 0x005E | TaleWorlds.CampaignSystem.dll |

### KingdomManagementVM.OnFrameTick

| Caller type | Method | IL offset | Assembly |
|---|---|---|---|
| SandBox.GauntletUI.GauntletKingdomScreen | OnFrameTick | 0x02F2 | SandBox.GauntletUI.dll |

## Exported source inventory

57 actual types were decompiled and written, including files whose content is unchanged in Git. Compiler-generated nested types are kept in their owning exported class; they are not standalone placeholder files.

- [MapScreen.cs](MapScreen.cs)
- [GauntletKingdomScreen.cs](GauntletKingdomScreen.cs)
- [KingdomState.cs](KingdomState.cs)
- [CampaignUIHelper.cs](CampaignUIHelper.cs)
- [ChangeClanInfluenceAction.cs](ChangeClanInfluenceAction.cs)
- [INavigationHandler.cs](INavigationHandler.cs)
- [DefaultLogsCampaignBehavior.cs](DefaultLogsCampaignBehavior.cs)
- [KingdomDecisionProposalBehavior.cs](KingdomDecisionProposalBehavior.cs)
- [KingdomDecision.cs](KingdomDecision.cs)
- [KingdomDecisionMapNotification.cs](KingdomDecisionMapNotification.cs)
- [KingdomDecisionsVM.cs](KingdomDecisionsVM.cs)
- [TutorialHelper.cs](TutorialHelper.cs)
- [MapNavigationHandler.cs](MapNavigationHandler.cs)
- [MapBarVM.cs](MapBarVM.cs)
- [MapNavigationVM.cs](MapNavigationVM.cs)
- [MapTimeControlVM.cs](MapTimeControlVM.cs)
- [IMapStateHandler.cs](IMapStateHandler.cs)
- [MapState.cs](MapState.cs)
- [KingdomManagementVM.cs](KingdomManagementVM.cs)
- [DecisionItemBaseVM.cs](DecisionItemBaseVM.cs)
- [KingdomElection.cs](KingdomElection.cs)
- [Clan.cs](Clan.cs)
- [Campaign.cs](Campaign.cs)
- [GameState.cs](GameState.cs)
- [GameStateManager.cs](GameStateManager.cs)
- [SaveHandler.cs](SaveHandler.cs)
- [CampaignInformationManager.cs](CampaignInformationManager.cs)
- [MapNotificationVM.cs](MapNotificationVM.cs)
- [KingdomVoteNotificationItemVM.cs](KingdomVoteNotificationItemVM.cs)
- [MapNotificationItemBaseVM.cs](MapNotificationItemBaseVM.cs)
- [INavigationElement.cs](INavigationElement.cs)
- [MapNavigationElementBase.cs](MapNavigationElementBase.cs)
- [KingdomNavigationElement.cs](KingdomNavigationElement.cs)
- [EscapeMenuNavigationElement.cs](EscapeMenuNavigationElement.cs)
- [GauntletMapBarGlobalLayer.cs](GauntletMapBarGlobalLayer.cs)
- [GauntletMapNotificationView.cs](GauntletMapNotificationView.cs)
- [MapSaveView.cs](MapSaveView.cs)
- [GauntletMapSaveView.cs](GauntletMapSaveView.cs)
- [GenericPanelGameKeyCategory.cs](GenericPanelGameKeyCategory.cs)
- [GenericCampaignPanelsGameKeyCategory.cs](GenericCampaignPanelsGameKeyCategory.cs)
- [CharacterDeveloperNavigationElement.cs](CharacterDeveloperNavigationElement.cs)
- [ClanNavigationElement.cs](ClanNavigationElement.cs)
- [ClanScreenPermissionEvent.cs](ClanScreenPermissionEvent.cs)
- [InventoryNavigationElement.cs](InventoryNavigationElement.cs)
- [PartyNavigationElement.cs](PartyNavigationElement.cs)
- [QuestsNavigationElement.cs](QuestsNavigationElement.cs)
- [MapNavigationHelper.cs](MapNavigationHelper.cs)
- [NavigationPermissionItem.cs](NavigationPermissionItem.cs)
- [MapNavigationItemVM.cs](MapNavigationItemVM.cs)
- [Kingdom.cs](Kingdom.cs)
- [CampaignEventDispatcher.cs](CampaignEventDispatcher.cs)
- [CampaignEvents.cs](CampaignEvents.cs)
- [DecisionOptionVM.cs](DecisionOptionVM.cs)
- [KingdomDecisionPopupWidget.cs](KingdomDecisionPopupWidget.cs)
- [MapNavigationExtensions.cs](MapNavigationExtensions.cs)
- [InformationManager.cs](InformationManager.cs)
- [InquiryData.cs](InquiryData.cs)

## DLL fingerprints

| DLL | SHA-256 |
|---|---|
| TaleWorlds.CampaignSystem.dll | D7E5C67A04EF83964C882FDA2A1F20F0E2AFAF2BFE31345ED31D1061C495D462 |
| TaleWorlds.CampaignSystem.ViewModelCollection.dll | 4CBE024692CA9A3619A3B3C90CA6FA5772376B066A82327ABF5226B72F05268D |
| SandBox.View.dll | 6BA0692BBD5C5E4A8E9FEA8C655688F0DCF33D58E84E6E06DD900D5E3EC68614 |
| SandBox.GauntletUI.dll | 7103BBC21E1CAB63F8417CDE8D17E55E0F4F9099A1700153F5769A79A17B59F7 |
