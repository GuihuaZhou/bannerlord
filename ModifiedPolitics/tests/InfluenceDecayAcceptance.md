# Influence decay implementation and acceptance

Baseline: `main`, HEAD `4df5aef94cf4cf5aecf934e0e25cf7945bff25e6`.
Changes remain uncommitted. Only ModifiedPolitics source/resources/tests changed; pre-existing untracked plans were preserved. No deployment was performed.

## Rules and integration

`ModuleData/clan_influence.xml` owns these values. Culture comes from the current kingdom, and ruling status from its current ruling clan. All coefficients are 0.02.

| Kingdom culture | Ruling clan threshold | Member clan threshold |
|---|---:|---:|
| empire | 3000 | 1500 |
| aserai | 2500 | 1750 |
| vlandia | 2250 | 2000 |
| sturgia | 2000 | 1750 |
| khuzait | 2000 | 1750 |
| battania | 1750 | 1750 |
| nord | 1500 | 1500 |

For current influence I and threshold T, excess E=max(0,I-T), daily decay D=min(E,0.02*E²/T). No integer rounding, hard stock cap or historical reclaim occurs. Mercenaries, bandits, eliminated/kingdomless clans and invalid leaders/rulers are excluded. Formal minor-faction vassals are eligible. Unknown cultures/configuration failures retain native income.

`Main.OnGameStart` clears and loads the configuration through MBObjectManager, publishing only a fully validated set. `ClanInfluenceDecayPatch` appends a negative explanation to the native `DefaultClanPoliticsModel.CalculateInfluenceChange(Clan,bool)` result. `ClanVariablesCampaignBehavior` retains the sole daily influence action; the new domain never writes Clan.Influence. No new save keys or serialized identities are introduced.

Installed TaleWorlds.CampaignSystem.dll was inspected with dnSpy.Console: the default model's policy terms and DefaultIssueModel.GetIssueEffectOfClan use additive contributions; Immortal Charm's primary increment is Add. Native daily settlement obtains the active model result once and applies ChangeClanInfluenceAction once. A live campaign's actual model/third-party Harmony order is not established by static inspection. An overriding active model produces a session warning; unsupported factors or clipping limits preserve the native result and produce a bounded player-kingdom diagnostic. No multiplier adaptation or second payment action is invented.

The former OfficeInfluenceModel and OfficeInfluencePatches were removed, along with all seven passive-income descriptions and the daily office income summary field. Office appointments, other effects, XML policies and save structures were preserved.

Diagnostics use Campaign-owned, non-persistent observations, cleared on session/load and player kingdom changes. Only player-kingdom clan details are logged, on band/role/threshold transitions; estimates are labeled as estimates. Configuration failures remain global diagnostics.

Vote buttons retain their existing brushes and two-by-two arrangement. Width increases from 72 to 96, with a 20-unit horizontal gap, fitting the 240-unit card. Display prices now use the actual quote instead of the negative eligibility sentinel. Fixed applicant tiers and affordability checks are preserved. No extra “influence / 4 votes” caption is added.

## Verification

| Check | Result |
|---|---|
| Debug build against installed DLLs | PASS; existing architecture, deprecated API and BuildResources environment warnings |
| Test-ClanInfluenceDecay.ps1 | PASS: M01–M18, properties, XML validation/publication, shared scope/role seams, actual ExplainedNumber, translation parity, diagnostics and button widths |
| Existing six Test-Settlement*.ps1 scripts | PASS |
| Test-KingdomDecisionPrefabBindings.ps1 static/reflection checks | PASS |
| git diff --check and narrow source/resource review | PASS |
| Live active model, tooltip/day tick, instantaneous gains/payments | BLOCKED: requires initialized game and save |
| Existing/new save load/save/reload, office effects and no duplicate daily settlement | BLOCKED: requires game/save evidence |
| Gauntlet rendering at the user's resolution and disabled button legibility | BLOCKED: requires game screenshot after deployment |

Automated guards do not prove a live clan's native faction transitions, XML object registration lifecycle, Harmony installation order or save acceptance. These remain part of the blocked runtime checks. The prefab regression also reports its pre-existing full LoadFragment/runtime matrix as BLOCKED.

Run `pwsh -NoProfile -File ModifiedPolitics/tests/Test-ClanInfluenceDecay.ps1` after the Debug build. No commit, push or deployment is authorized by this implementation handoff.
