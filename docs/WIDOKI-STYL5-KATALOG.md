# Style-5 view catalogue: merged and deduplicated

**Checked first (read only, nothing changed):**
- The prototype is in `.../scratchpad/n618/Armoury/src/StewardReport618.cs` and `.../scratchpad/n618/Armoury/GUI/Prefabs/ArmStewardReport618.xml`.
- `n618/Armoury/Images/Raport618/` does not exist. The parchment PNGs (`raport618_heraldic.png`, `raport618_heraldic_wolf.png`, `raport618_scroll.png`) are in `.../scratchpad/nscal/Armoury/GUI/Prefabs/`.
- `StewardReport618.cs` is not yet merged into `nscal/Armoury/src`.
- Our own prefabs in nscal today: `ArmSpoilsWindow.xml`, `ArmMapVillageTooltip.xml`, `ArmBurnedVillageLabels.xml`, `ArmVillageNameLabels.xml`.
- `ArmyReview.Battle.cs` also exists. None of the four readers listed it.

All scratchpad paths are under `C:/Users/GAME/AppData/Local/Temp/claude/bfd708ab6e1d6456/264cfac3-8338-4c40-91b8-6c1304da3584/scratchpad/`.

**The four techniques used below:**
- **OWN:** our own window, built like the steward report prototype 618 (GauntletLayer at layer 4500, LoadMovie, parchment PNG loaded by StoryPictures.Acquire). The old popup stays as a backup.
- **MENU-CARD:** the game's existing text-menu screen is swapped for our parchment card. It keeps the same menu data (GameMenuVM) and the same layer, and can be limited to chosen menus (by MenuId) and switched off in MCM. This keeps every mod's options, greyed-out options, shortcuts and wait bars.
- **REPLACE-FILE:** a copy of the game's screen file under the same name in Armoury, which then replaces the original.
- **BRUSH:** only colours and backgrounds change.

## A) Views the player asked for

**A1. Army view: soldiers, banners, horses and harness, supplies, pay, march, kit, news**
- **Where it is now:** `ArmyReview.cs`, `.March.cs`, `.Pay.cs`, `.Kit.cs`, `.Pin.cs`, `.News.cs`, `.Battle.cs`. It is a chain of multi-choice popups opened from option `arm_camp_review` in `arm_camp_wait` and `arm_bk_review` in `bk_camping_wait_menu`.
- **Technique:** OWN.
- **Difficulty:** L.
- **Data:** almost all of it already exists: HorseView, Herdbook, the riders/horse/harness pairing check (`SaddleLaw.Pairs`), PayView, MarchView, KitPreview, `KitGaps.Last`, GearState, `FootStable`.
- **Missing data:**
  - A Supplies tab: food days, food change and winter extra, from `MobileParty.Food`/`FoodChange` and `QuartermasterLaw`.
  - "Horses worn out over time": a new player horse ledger saved under a new key such as `arm_horse_ledger`. It would record horses killed in battle, gone lame, bought or sold, taken as loot, and moved to the footmen's stable.
  - History of harness wear.
- **Main risks:**
  - Banner editing must keep its checks (8 slots, every troop class present, shares add up to 100), or battles will not start.
  - The numbers are heavy to calculate. Compute them when the window opens and after each button, not every frame.
  - The BannerKings camp menu is a wait menu. From it the card can only open windows; no switching menus.
- **Buttons:** tabs Men | Banners | Horses & harness | Supplies | March | Pay | Kit | News. Expandable rows ("Why on foot"). Banner share +/-, Rename, Save, "Return to game order". Shortcuts to "Party screen" and "Footmen's mounts" (disabled when opened from the BannerKings menu). Close.

**A2. Raid of a village: decision after each settlement, and the report at the end**
- **Where it is now:**
  - Step popup: `DistrictRaid.cs:1292` (ShowInquiry with "Raid the next settlement" / "End the raid").
  - End report: one text message, `DistrictRaid.Summary588.cs`.
  - Side villages: `SideVillageVisit.Raid.cs` (FinishRaid, menus `arm_sidevil_hostile` and `arm_sidevil_raid`) and `RaidTribute.cs`.
  - Siege foraging: `DistrictRaid.Forage610.cs` and `SiegeForage471.Player611.cs`.
- **Technique:** OWN, one prefab such as `ArmRaidCard.xml` with a step layout and a final layout.
- **Difficulty:** M.
- **Data:** the totals already exist in `Sess` and are saved in `arm_district`, section `s:`.
- **Missing data:** goods listed item by item (take a snapshot of the party's item roster at the start and end of the raid) and an "Earlier raids" history (new save key).
- **Main risks:**
  - The step card is opened from a timer tick inside a wait menu, with the game paused and a retry counter (AskFails). It must keep exactly one decision per step and the same Enter/Esc meaning.
  - The wait-menu progress bar (`raiding_village`) must stay a game menu.
  - The village news message must still be skipped when the summary covers it.
- **Buttons:**
  - Step card: Raid next settlement / End raid / Show goods.
  - Final card: Done / Show goods / Earlier raids.
  - Optional decision card at `arm_sidevil_hostile`: Demand tribute / Raid / Leave.
- **The menu itself:** `village_looted` (after the raid) and `village_hostile_action` (choosing to raid) can get MENU-CARD later (M). Do not touch `raiding_village` beyond MENU-CARD, which keeps the loot icons grid.

**A3. Loot after battle, siege or tournament**
- **Where it is now:** `SpoilsWindow.cs` and `ArmSpoilsWindow.xml`, which already is our own window, currently in the ROT event look. Data comes from `SpoilsReport.cs`, `LootTally.cs` and `LootWear.cs`.
- **Technique:** OWN, a reskin: a new prefab (for example `ArmSpoilsWindow5.xml`) with the parchment PNG and the player's banner. The old ROT prefab stays as a backup.
- **Difficulty:** S–M.
- **Missing data:** pass the `LootTally` category and reason counters up to the report, the player's own horses killed in that battle, and the player's gear that wore down in that battle.
- **Main risks:**
  - Do not change *when* the window shows. Its trigger conditions are delicate (Prologue.SceneGate, the Spoils of War `realistic_loot_*` menus, the GrandTourney queue).
  - The WindowPhotos/SpoilsAtlas autotest is pinned to the old 640x360 size.
  - The tournament variant uses the same window.
- **Buttons:** expand per section (Coin / Gear / Finest spoils / Prisoners / Losses / Fame). "Left on the field" with the reasons. Done. No buttons that change the loot (the report is read-only by design).
- **Not feasible:** the vanilla loot inventory screen (`Inventory.xml` in loot mode). It is a huge screen with drag-and-drop and a 3D model, ROT recolours it with 85 brushes, and BannerKings hooks it in code.

**A4. Camp decisions**
- **Where it is now:**
  - `arm_camp_wait` (`NightRest.cs:2457`) is a normal menu with a hard pause, not a wait menu.
  - Its options: `arm_camp_sleep`, `arm_camp_drill`, `arm_camp_train_pre`, `arm_camp_walk...` (CampWalk), `arm_camp_sutlers_row`, `arm_camp_question`, `arm_camp_review`, `arm_footmen_mounts_camp`, `arm_camp_break`.
  - With BannerKings, the camp is BannerKings' own `bk_camping_wait_menu` (a wait menu).
- **Answer to the player's question:** the decisions do not have to slide in on the left. They can be a parchment card.
- **Two possible techniques:**
  - **(a) MENU-CARD filtered to `arm_camp_wait`.** Recommended. It keeps any options other mods add, keeps the context that walking (opens a mission) and drill (starts a wait) need, and keeps the hard pause.
  - **(b) OWN card over the menu.** It opens when the menu starts, closes when the menu id changes, and runs the menu options' own conditions and consequences.
- **Difficulty:** S–M.
- **Main risks:**
  - Options switch menus (to `arm_sleep_wait`, `arm_camp_drill_wait`, `arm_camp_sutlers`) and CampWalk opens a mission. The card must close before the action and come back afterwards.
  - The camp key (O, `NightRest.MakeCampNow`) and TownStay open the menu from a tick and must not be blocked.
  - Option conditions are only re-checked when the menu refreshes (`CampInterrogation.cs:49`).
- **Buttons:**
  - Sleep; Train the men; Train before sleep (hours toggle); Walk the camp; Sutlers' row (only in an army); Question prisoners (with the number of prisoners); Review the army (opens A1); Footmen's mounts; Break camp.
  - Greyed-out buttons explain why in a tooltip.
  - Header: time of day, weather or winter, sleep debt, morale, wounded, food days, camp fever during sieges.
- **Related, same prefab in a "decision" layout:**
  - "Night falls / Make camp here" popups (`NightRest.cs:2307-2324` and `2358-2370`). S.
  - The sutlers' menu `arm_camp_sutlers` (9 services, repair list). M.
  - Question the prisoners (`CampInterrogation`). S.

**Shared components (batch 1, used by every later window):**
1. `ArmCard5` base prefab: parchment frame, banner shield, header, scrolling body, tab strip, expandable row, button row, tooltip.
2. A generic card view model: title, sections, rows, tabs, 1–4 buttons with actions.
3. Texture lifetime handling (`StoryPictures.Acquire` and AppTick; re-register the sprite after SpriteData reload).
4. Close the card on screen or menu change (like `Report618Tick`), Esc/Enter handling, focus, input restrictions.
5. MCM switch per window, with the old popup or menu as backup.
6. Autotest photo support (`WindowPhotos`).

## B) Our mod's windows, popups and menus

| View | Where it is now | Technique | Diff. | Main risk | Buttons |
|---|---|---|---|---|---|
| Steward's account (618) | n618 StewardReport618 | already style 5; merge into nscal, fill with real data | S | not merged yet; part of the numbers are samples | expand rows, Close |
| Generic info/decision popup (~45 files call ShowInquiry, ~32 use multi-choice lists) | Wyceny20, MoneyWeight, BeeGifts, CastellanLevy, GarrisonKit, `VillageGear.Fund` `arm_gear_fund`, Ravens, `QohorMasters.Own`, CrownWarLoan431, etc. | OWN: one wrapper function, so all call sites switch at once, with the popup as backup | M | must reproduce pause/Esc/Enter behaviour for popups called from wait-menu ticks | 1–3 buttons, list rows |
| Decision events: siege surrender `arm374_yield`, prisoner terms `arm384_pass`/Envoy385d, succession (FuneralRites), WarTruce.Surrender, SiegeRansom, KingInTheNorth, ReachJoinsCrown, DungeonFate, LandSale | listed classes | OWN decision card | M | some run inside wait menus or encounters; never SwitchToMenu/ExitToLast from a wait menu | 2–4 choice buttons |
| Looted village: Estates and livelihood + People of this land | `DailyLife.View.cs` (`arm_estates_village_looted`), `PeopleMenu.cs` | OWN "village ledger" card | M | low; today the text overflows the 480 px ROT popup | tabs Estates / People / After the raid |
| Cartwright | `CampCart.cs` `arm_cartwright` | OWN shop card | S | low | Buy cart, Buy saddle, Break cart, Leave; shows carts/capacity/harness in use |
| Iron Bank, town debt, town loan | `IronBank.cs` `arm_iron_bank`, `TownDebt.cs`, `TownFolk.TownLoan.cs` | OWN ledger card | M | low | Borrow / Repay with amount +/- |
| Forge and mending | `SmithMenu.cs` `armoury_forge`, `armoury_mend` (15 multi-choice lists); wait menus `arm_work_wait`, `arm_project_wait` | OWN card for the choices; wait menus via MENU-CARD only | L | many steps; the crafting screen itself belongs to ROT | Forge, Mend all, Work for hire, Projects, Orders |
| Crafted weapon result | `CraftPopup.cs` (vanilla `NewCraftedWeaponPopup`) | leave as is | – | Jeff asked on 29.08 for this to look exactly like vanilla | – |
| Muster book | `MusterBook.cs` (`army_armory_submenu`) | merge into A1 Kit tab | M | link with DTE equipment pins | troop, slot, item |
| Inns, roadside inns, gossip, notice board | `TownInns` `arm_inn`, `RoadsideInns` `arm_roadinn`, `Rumours.cs`, `NoticeBoard` `arm_board`/`arm_board_note` | OWN page cards | M | the narrator (`Lektor.Live`) hooks `Rumours.ShowPage`; keep that call | Next / Previous / Close |
| Side villages | `SideVillageVisit` `arm_sidevil`, `SideVillageHome` `arm_side_home`, `SideVillageFief` `arm_side_fief`, Levy, Walk | OWN village card (levy list with portraits) | M | low | Recruit, Walk, Home, Fief, Hostile |
| Qohor masters, hideout search | `arm_qohor_masters`, `arm_hideout_search` (+ their wait menus) | OWN for the normal menu; wait menus via MENU-CARD | M | `HideoutPurge.cs:595`: ExitToLast destroys the menu context and crashes the game | Search / Leave |
| Town, village and castle submenus | `TownMenus.cs` `arm_tm_*`, `VillageMenus.cs` `arm_vm_*`, `CastleMenus.cs` `arm_cm_*` | MENU-CARD | M | they hold options moved in from other mods; an own card would have to list them | – |
| Chronicle / story windows | `StoryWindow.cs` (ROT EventScreen), `Chronicle.Choice.cs`, `Prologue*.cs` | keep the ROT event window for the text; OWN card for the Chronicle *choice* | M | narrator and autotest hook EventScreen/EventPopupState | choice buttons on the card |
| Map labels and village tooltip | `MapVillageLook.cs` + `ArmMapVillageTooltip.xml` | BRUSH: parchment background on the tooltip | S | – | – |
| Map bar and HUD extensions | `MapSpeedUi.cs`, `MarchHudUi.cs` (extend MapBar), `HorseWindBarUi.cs` (battle HUD) | small parchment launch buttons on MapBar | S | AIInfluence and BannerKings also insert into MapBar, so items can overlap | "Army report", "Camp" |
| RealisticCaptivity / GrandTourney (our mods) | `rc_home`, `rc_work_*`, `gt_proclaim_tourney`, TourneyRansom | OWN for `rc_home` and ransom; wait menus via MENU-CARD | S | low | chest Put/Take/Sell |
| Messages (chat log, quick info) | `MapChatLog.cs`, `PlayerNews` | not feasible / no value; show them in the A1 News tab instead | – | vanilla layers | – |

## C) Vanilla full screens

| Screen | Technique | Diff. | Main risk | Proposal |
|---|---|---|---|---|
| All text menus (`Native/GUI/Prefabs/GameMenu/GameMenu.xml`) | MENU-CARD, rolled out per menu | M | game updates renaming fields in GauntletMenuBaseView/GameMenuVM; long descriptions; the portrait strip on top must stay visible; the exact LoadMovie spot is **not yet confirmed in decompiled code** | order: `arm_camp_wait` → village/looted → town/castle → encounter/captivity → siege last or never |
| Siege menus (`IsInSiegeMode`, GameMenuSiege*) | leave for now | L | siege engines and walls widgets break easily | – |
| Party screen (`PartyScreen.xml`, 60 KB) | not feasible to reskin; one launch button added to it, opening A1 | L / S | ROT recolours it with 64 brushes and replaces PartyTroopManagerPopUp | "Army report" |
| Inventory / trade / loot / footmen's stash (`Inventory.xml`) | not feasible; at most a small parchment side panel | L | ROT (85 brushes, InventoryTooltip); 3D model, drag-and-drop; BannerKings code hooks | – |
| After-battle scoreboard (`SPScoreboard*.xml`) | no other mod overrides it; OWN "Battle report" card after it closes (background BRUSH optional) | M | naval ships grid must stay; RBM has its own BattleStats | "Loot" opens A3 |
| Army management (gather army) | OWN "Army muster" card; do not reskin | M | NavalDLC replaces 3 of its files | cohesion, food, horses, harness per party |
| Army overlay on the map (`ArmyOverlay.xml`) | small added button | S | none found | "Details" opens card |
| Clan screen | OWN "Clan ledger" income card | M / L | BannerKings, RealisticCaptivity, NavalDLC, Armoury (`SideVillageFiefUi`), ROT 107 brushes | expandable income/expense rows |
| Town management | 618 already covers this | S | BannerKings extension | – |
| Barter (`BarterScreen.xml`) | REPLACE-FILE with parchment background; no other mod touches it | M | game updates | – |
| Tournament | parchment background on the brackets | M | GrandTourney, TournamentsXPanded, ROT leaderboard | – |
| Conversation | parchment strip behind the text only | M | AIInfluence dialogue, voice-acting patches | – |
| NavalDLC port | OWN "Fleet ledger" card (upkeep, repair, speeds from package 605) | M | DLC updates; 3D ship preview | Repair, Sell |
| Character, kingdom, encyclopedia, quests, recruitment, escape menu, crafting, save/load, options, character creation, banner editor, face editor | **do not reskin** | L | heavily owned by ROT, BannerKings, Diplomacy (+DiplomacyUI), AIInfluence, MCM and HeraldryStudio | at most OWN cards for single kingdom decisions and a quest journal |
| Game popups and notifications (Single/Multi/TextQueryPopup, SceneNotification, MapNotification) | **not globally**: every mod uses them and ROT replaces all three; only our own calls via the B wrapper | – | – | – |

## D) Other mods' screens

BannerKings Redux (48 GUI files), Diplomacy (21), AIInfluence (20, versioned `_v14` files), ROT-Content/ROT-Core (75; event window, popups), Spoils of War `realistic_loot_*` menus, HeraldryStudio, MCM.

- **Verdict:** do not reskin. The only way would be replacing their files, which breaks on each of their updates and depends on load order.
- **Exception:** the Spoils of War menus could later get MENU-CARD, because they are ordinary game menus. This is look only; their logic stays theirs.

## Feasibility verdict

**Realistic:**
- About 25 of our own parchment cards with buttons. All our popups and our normal menus are fully under our control.
- A parchment look for all text menus through MENU-CARD, rolled out per menu with a switch, with no logic copied.
- The four requested views are all feasible. For three of them (A2–A4) the data is already calculated; A1's horses, harness, pay and march numbers already exist too. New tracking is needed only for:
  - horses worn out over time;
  - harness wear history;
  - the Supplies tab;
  - the raid goods list;
  - losses per battle.

**Not reskin:**
- **Party, Inventory/loot/stash, Kingdom, Clan tabs, Character, Encyclopedia, Quests, Crafting, Escape, character creation:** huge screens with 3D and drag-and-drop, already restyled by ROT brushes or replaced files, and extended by BannerKings, Diplomacy and NavalDLC. A reskin would fight their changes and break on every patch.
- **Wait menus with a progress bar** (sleep, drill, raid, hideout search, forge work, captivity, BannerKings camp): they must stay game menus. MENU-CARD changes only their look.
- **Do not rebuild menus as separate windows that copy their options** (technique C). It loses focus, shortcuts, Esc and wait-menu ticks.
- **Global popups and the global GameMenu file.**

**Honest limits:**
- "Every view" in the literal sense is not achievable. About 60–70% of what the player sees during a campaign can be style 5: our windows, all menus, loot, raid, camp and army.
- The big vanilla screens stay in the ROT look, with only a launch button into our parchment cards.
- MENU-CARD needs one decompilation check first (the exact spot where GauntletMenuBaseView loads the GameMenu movie, and where it handles option shortcuts).

## Recommended order (batches)

1. **Batch 1:** the shared components above, then:
   - A3 loot reskin (cheapest; proves the frame);
   - A4 camp (MENU-CARD on `arm_camp_wait` as the technique pilot, plus the Night falls card);
   - A2 raid step and final cards;
   - A1 army view with tabs (Supplies tab and the horse ledger included);
   - "Army report" and "Camp" buttons on MapBar and ArmyOverlay;
   - merge 618 into nscal.
2. **Batch 2:** the generic popup wrapper (all ~45 ShowInquiry call sites) and the decision card for siege surrender, prisoner terms, succession, truce and ransom.
3. **Batch 3:** our shop and ledger cards: Cartwright, Sutlers, Question prisoners, Iron Bank/loans/debt, village ledger, side villages, inns/gossip/notice board, Qohor, hideout, rc_home.
4. **Batch 4:** MENU-CARD for village, `village_looted`, `village_hostile_action`, `raiding_village`, town, castle, `arm_tm_*`/`arm_vm_*`/`arm_cm_*`, then encounter, captivity, hideout, BannerKings camp and `realistic_loot_*`.
5. **Batch 5:** new cards next to vanilla screens: Battle report after the scoreboard, Army muster, Clan ledger, Fleet ledger, Chronicle choice card. Optional: Barter, Tournament background.
6. **Never or last:** siege menus, Party, Inventory, Kingdom, Character, Encyclopedia, Quests, Crafting, creation/options screens, other mods' screens.

## Views the readers likely missed

1. **Order of Battle / deployment screen before battle** (Native OrderOfBattle prefab). It relates to A1 banners; recommend no reskin.
2. **Battle HUD:** agent status / `HorseWindBarUi` and order bar. Mission layer; leave it.
3. **Battle report after battle** (`ArmyReview.Battle.cs` exists, not described by any reader). It is a natural A1/A3 card.
4. **Persuasion and conversation option list,** and AIInfluence's PopUpDialogue/TextQuery.
5. **Kingdom vote popup on the map** (KingdomDecision notification). Could be an OWN decision card that only shows the result.
6. **Map tooltips:** party, settlement and army hover tooltips (ROT replaces the Property/Rundown tooltips). Leave them.
7. **Siege map overlay** (MapSiege*) and **EncounterOverlay** strength bars.
8. **Settlement nameplates and the time controls.**
9. **Garrison and donate-troops screens:** both are the Party screen in another mode, same verdict.
10. **Workshops, caravans, companion roles:** vanilla clan popups.
11. **Ransom broker and prisoner selling:** a menu plus the Party screen.
12. **Loading screens and scene notifications** (marriage, death, coronation). ROT replaces SceneNotification.
13. **MCM settings for Armoury:** owned by MCM, not feasible.
14. **Wounded and healing info, the morale tooltip:** belong in the A1 Men tab.
15. **Tournament betting and arena practice menus.**
16. **Map events from `Ravens.cs` delayed news, BanditCheer, ShipsToPort181 quick info.** Could go into the A1 News tab.
17. **CrashScribe:** messages only, no windows (confirmed by the readers). Nothing to do.