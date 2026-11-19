using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace Armoury
{
    /// <summary>
    /// 624m-b - PORZADEK MENU OSAD, drzewo (projekt ekrany624/projekt-menu-osad.md rozdz. 1-2, zadanie B; umowy w Settle624.Contract.cs).
    /// Dziala PO porzadku 623 (TownMenus / CastleMenus / VillageMenus.Apply - wola go VillageMenus.Apply na koncu) i PO BeeSeal / BeeGifts (te biegna
    /// przy OnSessionLaunched BEE, duzo wczesniej), raz na sesje. Klucz glowny SettleAffairs624 (od nastepnego wczytania); NIE = uklad 623 bez zmian.
    /// Zasady:
    ///  - opcje cudzych modow (BEE, BK, RC, GT, RB) przechodza do naszych podmenu jako TE SAME obiekty GameMenuOption (warunek, skutek, id bez zmian);
    ///    menu BEE ("bee_*_menu") i BK ("bannerkings", "bannerkings_actions") zostaja zarejestrowane - zapis zrobiony w nich wczyta sie normalnie;
    ///  - nic nie jest wyrejestrowane: opcje chowa owiniecie warunku (Gate.Hide) pod kluczem 624 (HideDeadBee624, HideBeeProjects624, HideBkGuard624,
    ///    LedgerTabs624 / MergeCouncil624 / DistrictCard624 - te trzy tylko, gdy karta C o id z umowy naprawde stoi w menu Affairs);
    ///  - wejscia "Living Economy" i "Banner Kings" zostaja w Affairs, ale sa widoczne tylko, gdy w starym menu zostalo cos widocznego (opcja, ktorej
    ///    plan nie zna - np. z nowej wersji moda); wtedy wejscie i "Back" dzialaja jak w 623;
    ///  - skutki przeniesionych cudzych opcji biegna w zakresie InquiryDivert624.Scope (zadanie D) i zapamietuja menu, z ktorego gracz kliknal:
    ///    prefiks na GameMenu.SwitchToMenu kieruje powroty BEE / BK / RC-dom / naprawy RB ("town", "castle", "village", "bannerkings") do tego menu;
    ///  - opisy podmenu to sam naglowek, zdania o opcjach w podpowiedziach (Gate.Tip);
    ///  - log "nic nie zginelo": kazda opcja widoczna w 623 (Affairs, menu BEE i BK, przenoszone opcje z wierzchu) z nowym miejscem albo kluczem,
    ///    ktory ja chowa; opcja bez miejsca i bez klucza = BLAD w logu.
    /// Bledy: przy wyjatku w polowie wszystko wraca (listy menu, warunki, skutki, napisy) - uklad 623. Bez stanu w zapisie.
    /// Sprawdzenia w dekompilacji (zadanie B):
    ///  - BEE policy (TownEconomyCampaignBehavior :1130-1381): mnozniki ida do BEE_ItemPriceFactorModel (plynnosc -> ceny), CaravanCampaignBehavior
    ///    (atrakcyjnosc dostaw), RouteDanger i do populacji BEE - nie tylko wirtualny skarbiec, wiec "Market rules (Living Economy)" zostaje w Rule;
    ///  - BK "Serve as guard" (BKSettlementActions :362-410, :1539): zloto z osady (GiveGoldAction), szansa XP broni, ryzyko ran, tylko bez krolestwa
    ///    i lenn - RC "Stand the night watch" daje to samo (placa, XP broni, bojka z rana) - BK chowany pod HideBkGuard624;
    ///  - BEE w zamku: "Build / Upgrade Training Camp" i "Train troops" zamyka BeeSeal (T_CAMP, T_TRAIN) przy LivingEconomySealed - chowane pod
    ///    HideDeadBee624; przy otwartym BEE ida do Barracks; "Cancel troop training" (tylko przy trwajacym szkoleniu, BeeSeal go nie zamyka) - Barracks.
    /// </summary>
    internal static class SettleMenus624
    {
        // ------------------------------------------------------------ nowe podmenu
        internal const string TownRule = "arm624_tm_rule_menu", TownNobles = "arm624_tm_nobles_menu", TownLearning = "arm624_tm_learning_menu",
                              TownOther = "arm624_tm_otherbk_menu", TownHouse = "arm624_tm_house_menu";
        internal const string CastleRule = "arm624_cm_rule_menu", CastleNobles = "arm624_cm_nobles_menu", CastleLearning = "arm624_cm_learning_menu",
                              CastleWork = "arm624_cm_work_menu", CastleOther = "arm624_cm_otherbk_menu";
        internal const string VillageLand = "arm624_vm_land_menu", VillageRule = "arm624_vm_rule_menu", VillageNobles = "arm624_vm_nobles_menu",
                              VillageOther = "arm624_vm_otherbk_menu";
        private const string Town = "town", Castle = "castle", Village = "village", Keep = "town_keep", Arena = "town_arena";
        private const string BeeTown = "bee_town_menu", BeeCastle = "bee_castle_menu", BeeVillage = "bee_village_menu", Bk = "bannerkings", BkAct = "bannerkings_actions";

        /// <summary>Podmenu 624: wejscie (id = menu bez "_menu") w menu Parent, "Back" do Parent. Widoczne, gdy choc jedna opcja w srodku jest widoczna.</summary>
        private sealed class Hub
        {
            public readonly string Menu, Parent, Label, Title, Head, TextVar, Back;
            public readonly GameMenuOption.LeaveType Icon;
            public string Opt { get { return Menu.Substring(0, Menu.Length - 5); } }

            public Hub(string menu, string parent, string label, string title, string head, string back, GameMenuOption.LeaveType icon)
            {
                Menu = menu; Parent = parent; Label = label; Title = title; Head = head; Back = back; Icon = icon;
                TextVar = menu.ToUpperInvariant() + "_TEXT";
            }

            public bool Condition(MenuCallbackArgs args)
            {
                args.optionLeaveType = Icon;
                if (!_on) return false;
                var kids = LiveKids(Menu);
                if (kids == null) return false;
                bool any = false;
                var names = new List<string>(kids.Count);
                foreach (var o in kids)
                {
                    GameMenuOption.IssueQuestFlags f;
                    if (!Holds(o, args.MenuContext, out f)) continue;
                    any = true;
                    args.OptionQuestData |= f;
                    try { names.Add(o.Text != null ? o.Text.ToString() : o.IdString); } catch { names.Add(o.IdString); }
                }
                if (any) args.Tooltip = new TextObject("{=!}" + string.Join(", ", names.ToArray()) + ".");
                return any;
            }

            public void Consequence(MenuCallbackArgs args) { GameMenu.SwitchToMenu(Menu); }   // zwykle menu - SwitchToMenu wolno

            public void Init(MenuCallbackArgs args)
            {
                try { args.MenuTitle = new TextObject("{=!}" + Title); } catch { }
                try
                {
                    var st = Settlement.CurrentSettlement;
                    try { if (st != null && st.SettlementComponent != null && !string.IsNullOrEmpty(st.SettlementComponent.WaitMeshName)) args.MenuContext.SetBackgroundMeshName(st.SettlementComponent.WaitMeshName); } catch { }
                    MBTextManager.SetTextVariable(TextVar, Head);
                }
                catch (Exception e) { Stumble("opis " + Menu, e); }
            }
        }

        private static readonly Hub[] Hubs =
        {
            new Hub(TownRule, TownMenus.MenuAffairs, "Rule of the town", "Rule of the Town", "The lordship of the town: its demesne, titles, estates and laws.", "Back to town affairs", GameMenuOption.LeaveType.Manage),
            new Hub(TownNobles, TownMenus.MenuAffairs, "Nobles and notables", "Nobles and Notables", "The great and the powerful of the town, and those who know them.", "Back to town affairs", GameMenuOption.LeaveType.Conversation),
            new Hub(TownLearning, TownMenus.MenuAffairs, "Learning", "Learning", "Scholars, books and the slow work of the mind.", "Back to town affairs", GameMenuOption.LeaveType.Wait),
            new Hub(TownOther, TownMenus.MenuAffairs, "Other Banner Kings matters", "Other Matters", "Other matters of the town.", "Back to town affairs", GameMenuOption.LeaveType.Submenu),
            new Hub(TownHouse, Town, "Your house", "Your House", "Your own roof in this town, and the strongbox you keep here.", "Back to town center", GameMenuOption.LeaveType.Manage),
            new Hub(CastleRule, CastleMenus.MenuAffairs, "Rule of the castle", "Rule of the Castle", "The lordship of the castle: its demesne, titles, estates and laws.", "Back to castle affairs", GameMenuOption.LeaveType.Manage),
            new Hub(CastleNobles, CastleMenus.MenuAffairs, "Nobles and notables", "Nobles and Notables", "The great and the powerful of the castle, and those who know them.", "Back to castle affairs", GameMenuOption.LeaveType.Conversation),
            new Hub(CastleLearning, CastleMenus.MenuAffairs, "Learning", "Learning", "Scholars, books and the slow work of the mind.", "Back to castle affairs", GameMenuOption.LeaveType.Wait),
            new Hub(CastleWork, CastleMenus.MenuAffairs, "Work and pastimes", "Work and Pastimes", "Service and sport around the castle.", "Back to castle affairs", GameMenuOption.LeaveType.Wait),
            new Hub(CastleOther, CastleMenus.MenuAffairs, "Other Banner Kings matters", "Other Matters", "Other matters of the castle.", "Back to castle affairs", GameMenuOption.LeaveType.Submenu),
            new Hub(VillageLand, VillageMenus.MenuAffairs, "Land and fiefs", "Land and Fiefs", "The village's land: who holds it, and what may be bought or sold.", "Back to village affairs", GameMenuOption.LeaveType.Trade),
            new Hub(VillageRule, VillageMenus.MenuAffairs, "Rule of the village", "Rule of the Village", "The lordship of the village: its demesne, works, quotas and market.", "Back to village affairs", GameMenuOption.LeaveType.Manage),
            new Hub(VillageNobles, VillageMenus.MenuAffairs, "Nobles and notables", "Nobles and Notables", "The headmen, the notables and the lords of the land.", "Back to village affairs", GameMenuOption.LeaveType.Conversation),
            new Hub(VillageOther, VillageMenus.MenuAffairs, "Other Banner Kings matters", "Other Matters", "Other matters of the village.", "Back to village affairs", GameMenuOption.LeaveType.Submenu),
        };

        // ------------------------------------------------------------ plan
        /// <summary>Wpis planu: opcja Id z menu From. Hide() przy Apply = TAK -> zostaje na miejscu z warunkiem false (Key do logu); inaczej idzie do menu To
        /// (null = zostaje na miejscu, tylko podpowiedz / brama). After = miejsce w menu docelowym (po tej opcji); bez - przed pierwszym "Leave".</summary>
        private sealed class Put
        {
            public readonly string From, Id, Who, Tip;
            public string[] To;
            public Func<bool> Hide;
            public string Key, After, Rename, Need;   // Need: wejscie starego menu - widoczne tylko, gdy w tym menu cos zostalo
            public Put(string from, string id, string who, string tip, params string[] to) { From = from; Id = id; Who = who; Tip = tip; To = to != null && to.Length > 0 ? to : null; }
        }

        private static Put P(string from, string id, string who, string tip, params string[] to) { return new Put(from, id, who, tip, to); }

        private static bool Card(string menu, string id)
        {
            var l = Items(Menu(menu));
            return l != null && IndexOf(l, id) >= 0;
        }

        private static bool BeeSealed { get { var s = Settings.Current; return s != null && s.LivingEconomySealed; } }

        private static List<Put> BuildPlan()
        {
            string TA = TownMenus.MenuAffairs, CA = CastleMenus.MenuAffairs, VA = VillageMenus.MenuAffairs;
            Func<bool> booksT = () => Settle624.BooksCardOn && Card(TA, Settle624.BooksTown);   // 624m-razem: klucz karty C (z ShopCards622), jak Settle624.ReplacedOn
            Func<bool> booksC = () => Settle624.BooksCardOn && Card(CA, Settle624.BooksCastle);
            Func<bool> booksV = () => Settle624.BooksCardOn && Card(VA, Settle624.BooksVillage);
            Func<bool> purseT = () => Settle624.PurseCardOn && Card(TA, Settle624.PurseTown);
            Func<bool> purseC = () => Settle624.PurseCardOn && Card(CA, Settle624.PurseCastle);
            Func<bool> distV = () => Settle624.DistrictCardOn && Card(VA, Settle624.DistrictVillage);
            Func<bool> dead = () => Settle624.HideDeadBee;
            Func<bool> proj = () => Settle624.HideBeeProjects;
            Func<bool> guard = () => Settle624.HideBkGuard;
            Func<bool> sealedTrain = () => Settle624.HideDeadBee && BeeSealed;
            const string kBooks = "LedgerTabs624 (karta ksiegi stoi w Affairs)", kPurse = "MergeCouncil624 (karta kasy stoi w Affairs)",
                         kDist = "DistrictCard624 (karta okregu stoi w Affairs)", kDead = "HideDeadBee624", kProj = "HideBeeProjects624", kGuard = "HideBkGuard624",
                         kTrain = "HideDeadBee624 (zamkniete przez BeeSeal - Living Economy Sealed)";
            string[] rule = { TownRule, CastleRule, VillageRule }, nobles = { TownNobles, CastleNobles, VillageNobles },
                     learn = { TownLearning, CastleLearning }, other = { TownOther, CastleOther, VillageOther };

            var l = new List<Put>
            {
                // --- miasto: wierzch i Affairs
                P(Town, "rc_home_enter_town", "RC", "Your house in this town - its chest, its strongbox and a bed of your own.", TownHouse),
                P(Town, "arm_vault_in_town", "Armoury", "Put gold into your strongbox here - it stays in this town, safe from the road.", TownHouse),
                P(Town, "arm_vault_out_town", "Armoury", "Take gold out of your strongbox here.", TownHouse),
                P(TA, "rc_home_buy_town", "RC", "A roof of your own, with a strongbox and a chest.", TownHouse),
                new Put(TA, "gt_proclaim_tourney", "GT", "Call the knights of the realm to your lists.", Arena),
                new Put(TA, "arm_garrison_kit_town", "Armoury", "Arms and armour for the men who hold the town.", Keep) { After = "manage_garrison" },
                new Put(TA, "arm_people_town", "Armoury", "Who lives here, who serves under arms, who is held or outlawed.") { Hide = booksT, Key = kBooks },
                new Put(TA, "arm_estates_town", "Armoury", "The estates of this place and how well they live.") { Hide = booksT, Key = kBooks },
                new Put(TA, "arm_realm_ledger_town", "Armoury", "The estates and plenty of the realm, its regions and the world.") { Hide = booksT, Key = kBooks },
                new Put(TA, "arm_towndebt_town", "Armoury", "What the town owes, to whom, and what it costs.") { Hide = booksT, Key = kBooks },
                new Put(TA, "arm_steward618", "Armoury", "What this stay has cost, written on parchment (sample figures).") { Hide = booksT, Key = kBooks },
                new Put(TA, "arm_townloan_borrow_town", "Armoury", "A loan from the townsfolk's purse.") { Hide = purseT, Key = kPurse },
                new Put(TA, "arm_townloan_repay_town", "Armoury", "Pay back what you owe.") { Hide = purseT, Key = kPurse },
                new Put(TA, "bee_town_root", "BEE", "What is left of Living Economy's town menu.") { Need = BeeTown },
                new Put(TA, "bannerkings_submenu", "BK", "What is left of Banner Kings' town menu.") { Need = Bk },
                // --- Living Economy, miasto
                new Put(BeeTown, "bee_town_view", "BEE", null) { Hide = dead, Key = kDead },
                new Put(BeeTown, "bee_town_policy", "BEE", "Living Economy's rules for the market: supplies, merchants and patrols. Not a tax.", TownRule) { Rename = "Market rules (Living Economy)" },
                new Put(BeeTown, "bee_town_tax_policy", "BEE", null) { Hide = dead, Key = kDead },
                new Put(BeeTown, "bee_town_project", "BEE", null) { Hide = proj, Key = kProj },
                new Put(BeeTown, "bee_town_treasury_contribute", "BEE", "Pay gold into the town's own purse.", TA) { Hide = purseT, Key = kPurse },
                new Put(BeeTown, "bee_town_armory", "BEE", null) { Hide = dead, Key = kDead },
                new Put(BeeTown, "bee_town_estates", "BEE", null) { Hide = dead, Key = kDead },
                new Put(BeeTown, "bee_town_invest_10k", "BEE", null) { Hide = dead, Key = kDead },
                new Put(BeeTown, "bee_town_invest_50k", "BEE", null) { Hide = dead, Key = kDead },
                new Put(BeeTown, "bee_town_invest_100k", "BEE", null) { Hide = dead, Key = kDead },
                new Put(BeeTown, "bee_town_notable_gift", "Armoury", "Gold for the notables of the town, for their goodwill.", TA) { Hide = purseT, Key = kPurse },
                // --- zamek
                new Put(Castle, "bannerkings_castle_submenu", "BK", "What is left of Banner Kings' castle menu.", CA) { Need = Bk },
                new Put(CA, "arm_people_castle", "Armoury", "Who lives here, who serves under arms, who is held or outlawed.") { Hide = booksC, Key = kBooks },
                new Put(CA, "arm_estates_castle", "Armoury", "The estates of this place and how well they live.") { Hide = booksC, Key = kBooks },
                new Put(CA, "arm_realm_ledger_castle", "Armoury", "The estates and plenty of the realm, its regions and the world.") { Hide = booksC, Key = kBooks },
                new Put(CA, "arm_townloan_borrow_castle", "Armoury", "A loan from the castle folk's purse.") { Hide = purseC, Key = kPurse },
                new Put(CA, "arm_townloan_repay_castle", "Armoury", "Pay back what you owe.") { Hide = purseC, Key = kPurse },
                new Put(CA, "bee_castle_root", "BEE", "What is left of Living Economy's castle menu.") { Need = BeeCastle },
                new Put(BeeCastle, "bee_castle_view", "BEE", null) { Hide = dead, Key = kDead },
                new Put(BeeCastle, "bee_castle_treasury_contribute", "BEE", "Pay gold into the castle's own purse.", CA) { Hide = purseC, Key = kPurse },
                new Put(BeeCastle, "bee_castle_project", "BEE", null) { Hide = proj, Key = kProj },
                new Put(BeeCastle, "bee_castle_training_camp", "BEE", "Living Economy's training camp.", CastleMenus.MenuBarracks) { Hide = sealedTrain, Key = kTrain },
                new Put(BeeCastle, "bee_castle_train_troops", "BEE", "Living Economy's paid drill.", CastleMenus.MenuBarracks) { Hide = sealedTrain, Key = kTrain },
                new Put(BeeCastle, "bee_castle_cancel_training", "BEE", "Stop the drill already paid for.", CastleMenus.MenuBarracks),
                // --- wies
                P(Village, LandSale.OptLord, "Armoury", "Talk to the lord about land in this village.", VillageLand),
                P(Village, SideVillageFief.OptVillage, "Armoury", "Ride to your own village nearby.", VillageLand),
                new Put(VA, "arm_people_village", "Armoury", "Who lives here, who serves under arms, who is held or outlawed.") { Hide = booksV, Key = kBooks },
                new Put(VA, "arm_estates_village", "Armoury", "The estates of this place and how well they live.") { Hide = booksV, Key = kBooks },
                new Put(VA, DistrictMenu.OptVillage, "Armoury", "The villages around, their lords, their herds and their works.") { Hide = distV, Key = kDist },
                new Put(VA, DistrictWorks.OptVillage, "Armoury", "Pay the villagers for boats, herds, ploughs or tools.") { Hide = distV, Key = kDist },
                new Put(VA, "arm_gear_fund", "Armoury", "Pay for the tools, boats or rows this village's hands lack, for a yearly rent.") { Hide = distV, Key = kDist },
                new Put(VA, "rc_home_buy_village", "RC", "A roof of your own, with a strongbox and a chest."),
                new Put(VA, "bee_village_root", "BEE", "What is left of Living Economy's village menu.") { Need = BeeVillage },
                new Put(VA, "bannerkings_village_submenu", "BK", "What is left of Banner Kings' village menu.") { Need = Bk },
                new Put(BeeVillage, "bee_village_view", "BEE", null) { Hide = dead, Key = kDead },
                new Put(BeeVillage, "bee_village_market_access", "BEE", "Living Economy's market access for the village.", VillageRule) { Rename = "Market access (Living Economy)" },
                new Put(BeeVillage, "bee_village_invest_5k", "BEE", null) { Hide = dead, Key = kDead },
                new Put(BeeVillage, "bee_village_invest_15k", "BEE", null) { Hide = dead, Key = kDead },
                new Put(BeeVillage, "bee_village_invest_30k", "BEE", null) { Hide = dead, Key = kDead },
                new Put(BeeVillage, DistrictWorks.OptBee, "Armoury", null) { Hide = dead, Key = kDead + " (ta sama opcja co Invest in the district's works w Village affairs)" },
                new Put(BeeVillage, "bee_village_notable_gift", "Armoury", "Gold for the notables of the village, for their goodwill.", VillageNobles),
                // --- Banner Kings: "bannerkings" (jedno menu dla miasta, zamku i wsi - warunki opcji same patrza na rodzaj osady)
                P(Bk, "manage_demesne", "BK", "Banner Kings' demesne: people, economy, laws and taxes.", rule),
                P(Bk, "manage_titles", "BK", "Banner Kings' titles and the hierarchy of the realm.", rule),
                P(Bk, "cultural_information", "BK", "Banner Kings' cultures of this land.", rule),
                P(Bk, "manage_estates", "BK", "Banner Kings' landed estates.", rule),
                P(Bk, "manage_guild", "BK", "Banner Kings' guild of this place.", rule),
                new Put(Bk, "castle_recruit_volunteers", "BK", "The castle's recruits.", Castle) { After = "open_stash" },
                new Put(Bk, "bannerkings_trade", "BK", "Trade with the castle's stores.", Castle) { After = "castle_recruit_volunteers" },
                P(Bk, "manage_projects", "BK", "Banner Kings' village projects.", VillageRule),
                P(Bk, "manage_grant_lands", "BK", "Grant lands of this village to a vassal knight.", VillageLand),
                P(Bk, "buy_land_vassal", "BK", "Buy land in this village.", VillageLand),
                P(Bk, "sell_land_vassal", "BK", "Sell your land here back to the lord.", VillageLand),
                P(Bk, "toggle_auto_supply", "BK", "Whether your land here supplies you on its own.", VillageRule),
                P(Bk, "conscript_slaves", "BK", "Put slaves to work on your land.", VillageRule),
                P(Bk, "configure_quotas", "BK", "How many slaves and guards your land keeps.", VillageRule),
                P(Bk, "buy_village_labor", "BK", "Hire the village's hands for your land.", VillageRule),
                // --- Banner Kings: "bannerkings_actions"
                P(BkAct, "action_ship", "BK", "Banner Kings' ship travel.", other),
                P(BkAct, "action_local_connections", "BK", "Sellswords who know the town.", TownNobles, CastleNobles),
                P(BkAct, "action_study", "BK", "Research and lessons from the learned.", learn),
                P(BkAct, "action_slave_transfer", "BK", "Move slaves between your party and this place.", other),
                P(BkAct, "action_meet_nobility", "BK", "Spend time with the high society of this place.", nobles),
                new Put(BkAct, "action_guard", "BK", "Banner Kings' guard duty for pay.", TownMenus.MenuWork, CastleWork) { Hide = guard, Key = kGuard + " (RC Stand the night watch daje to samo)" },
                P(BkAct, "action_train_guards", "BK", "Drill the town guard for pay.", TownMenus.MenuWork, CastleWork),
                P(BkAct, "action_hunt", "BK", "Hunt the game of the region.", TownMenus.MenuWork, CastleWork, VillageMenus.MenuWork),
                P(BkAct, "action_realm_politics", "BK", "The politics of your realm.", rule),
                P(BkAct, "bannerkings_telepathy", "BK", "Banner Kings' thought.", other),
                P(BkAct, "action_recruit_custom_levy", "BK", "Your own recruits.", other),
                P(BkAct, "action_recruit_custom_professional", "BK", "Your own recruits.", other),
            };
            return l;
        }

        // kolejnosc w Affairs (reszta: nieznane opcje na koncu przed "Back")
        private static readonly string[] TownOrder =
        {
            Settle624.BooksTown, Settle624.PurseTown, "arm_people_town", "arm_estates_town", "arm_realm_ledger_town", "arm_towndebt_town", "arm_steward618",
            "arm_townloan_borrow_town", "arm_townloan_repay_town", "bee_town_treasury_contribute", "bee_town_notable_gift",
            "arm624_tm_rule", "arm624_tm_nobles", "arm624_tm_learning", "arm624_tm_otherbk", "bee_town_root", "bannerkings_submenu",
        };
        private static readonly string[] CastleOrder =
        {
            Settle624.BooksCastle, Settle624.PurseCastle, "arm_people_castle", "arm_estates_castle", "arm_realm_ledger_castle",
            "arm_townloan_borrow_castle", "arm_townloan_repay_castle", "bee_castle_treasury_contribute",
            "arm624_cm_rule", "arm624_cm_nobles", "arm624_cm_learning", "arm624_cm_work", "arm624_cm_otherbk", "bee_castle_root", "bannerkings_castle_submenu",
        };
        private static readonly string[] VillageOrder =
        {
            Settle624.BooksVillage, Settle624.DistrictVillage, "arm_people_village", "arm_estates_village", DistrictMenu.OptVillage, DistrictWorks.OptVillage, "arm_gear_fund",
            "arm624_vm_land", "arm624_vm_rule", "arm624_vm_nobles", "rc_home_buy_village", "arm624_vm_otherbk", "bee_village_root", "bannerkings_village_submenu",
        };

        // ------------------------------------------------------------ owijki warunku i skutku
        /// <summary>Owijka warunku: Hide = opcja schowana (klucz 624); Need = wejscie starego menu widoczne tylko z czyms w srodku; Tip = podpowiedz,
        /// gdy oryginal jej nie ustawil.</summary>
        private sealed class Gate
        {
            internal GameMenuOption.OnConditionDelegate Orig;
            internal bool Hide;
            internal string Tip, Need;

            internal bool Cond(MenuCallbackArgs a)
            {
                if (Hide && !Settle624.ProbeOriginal) return false;   // 624m-razem: karta C pyta o oryginalny warunek schowanej opcji (umowa C)
                bool r = Orig == null || Orig(a);
                if (!r) return false;
                if (Need != null)
                {
                    bool left;
                    try { left = Leftover(Need, a != null ? a.MenuContext : null, 0); }
                    catch (Exception e) { Stumble("brama " + Need, e); left = true; }
                    if (!left) return false;
                }
                if (Tip != null && a != null && a.Tooltip == null)
                    try { a.Tooltip = new TextObject("{=!}" + Tip); } catch { }
                return true;
            }
        }

        /// <summary>Owijka skutku cudzej opcji w naszym menu: zakres okien (InquiryDivert624, zadanie D) i menu, z ktorego gracz kliknal (powroty).</summary>
        private sealed class Click
        {
            internal GameMenuOption.OnConsequenceDelegate Orig;
            internal string Id;
            internal bool Entry;   // Recenzja 624m-b: wejscie starego menu BEE / BK w Affairs - jego przejscie do "bannerkings" NIE jest powrotem

            internal void Run(MenuCallbackArgs a)
            {
                string prev = _clickFrom;
                bool prevEntry = _clickEntry;
                _clickFrom = CurrentMenu();
                _clickEntry = Entry;
                try
                {
                    using (InquiryDivert624.Scope(Id))
                    {
                        if (Orig != null) Orig(a);
                    }
                }
                finally { _clickFrom = prev; _clickEntry = prevEntry; }
            }
        }

        /// <summary>Stan opcji przed pierwsza zmiana (cofniecie przy bledzie).</summary>
        private sealed class Undo
        {
            internal GameMenuOption O;
            internal GameMenuOption.OnConditionDelegate Cond;
            internal GameMenuOption.OnConsequenceDelegate Cons;
            internal TextObject Text;
        }

        // ------------------------------------------------------------ stan sesji (bez mocnych odwolan do obiektow kampanii poza delegatami menu)
        private static bool _on, _clickEntry;
        private static string _clickFrom, _origin, _originSt;
        private static int _redirects, _stAll;
        private static readonly Dictionary<string, int> _st = new Dictionary<string, int>();
        private static FieldInfo _itemsField;
        private static PropertyInfo _textProp;
        private static WeakReference<GameMenuManager> _doneFor;
        private static bool _patched;

        /// <summary>Uklad 624 w tej sesji (opcje przeniesione). TownMenus / CastleMenus / VillageMenus: opis podmenu sam naglowek, wejscia licza opcje z listy menu.</summary>
        internal static bool On { get { return _on; } }

        /// <summary>624m-g: wynik testu "nic nie zginelo" z ostatniej przebudowy (TAK albo NIE z bledami); null - uklad 624 nie budowany.</summary>
        internal static string LostNote { get; private set; }

        /// <summary>Czy uklad 624 bedzie robiony przy tym wczytaniu (klucz glowny i trzy porzadki 623) - napisy wejsc "Work and pastimes" i podpowiedzi 623.</summary>
        internal static bool Planned
        {
            get
            {
                var s = Settings.Current;
                return s != null && Settle624.AffairsOn && s.TownMenuTidy && s.CastleMenuTidy && s.VillageMenuTidy;
            }
        }

        private static void Stumble(string where, Exception e)
        {
            _stAll++;
            int n; _st.TryGetValue(where, out n); n++; _st[where] = n;
            if (n <= 3 || n % 200 == 0) Log.Error("SettleMenus624." + where + " (potkniecie " + n + ")", e);
        }

        private static GameMenu Menu(string id)
        {
            try
            {
                var mgr = Campaign.Current != null ? Campaign.Current.GameMenuManager : null;
                return mgr != null ? mgr.GetGameMenu(id) : null;
            }
            catch { return null; }
        }

        private static List<GameMenuOption> Items(GameMenu menu)
        {
            if (menu == null) return null;
            if (_itemsField == null) _itemsField = AccessTools.Field(typeof(GameMenu), "_menuItems");
            return _itemsField != null ? _itemsField.GetValue(menu) as List<GameMenuOption> : null;
        }

        private static int IndexOf(List<GameMenuOption> items, string id)
        {
            for (int i = 0; i < items.Count; i++) if (items[i] != null && items[i].IdString == id) return i;
            return -1;
        }

        private static int FirstLeave(List<GameMenuOption> items)
        {
            for (int i = 0; i < items.Count; i++) if (items[i] != null && items[i].IsLeave) return i;
            return -1;
        }

        private static string CurrentMenu()
        {
            try
            {
                var mc = Campaign.Current != null ? Campaign.Current.CurrentMenuContext : null;
                return mc != null && mc.GameMenu != null ? mc.GameMenu.StringId : null;
            }
            catch { return null; }
        }

        private static bool Holds(GameMenuOption o, MenuContext mc, out GameMenuOption.IssueQuestFlags flags)
        {
            flags = GameMenuOption.IssueQuestFlags.None;
            if (o == null) return false;
            if (o.OnCondition == null) return true;
            try
            {
                var a = new MenuCallbackArgs(mc, o.Text);
                bool r = o.OnCondition(a);
                flags = a.OptionQuestData;
                return r;
            }
            catch (Exception e) { Stumble("warunek " + o.IdString, e); return true; }
        }

        /// <summary>Opcje (bez "Leave") menu w tej chwili - wejscia podmenu 623 i 624 licza widocznosc z nich, gdy uklad 624 dziala. Null poza ukladem 624.</summary>
        internal static List<GameMenuOption> LiveKids(string menu)
        {
            if (!_on || menu == null) return null;
            var l = Items(Menu(menu));
            if (l == null) return null;
            var r = new List<GameMenuOption>(l.Count);
            foreach (var o in l) if (o != null && !o.IsLeave) r.Add(o);
            return r;
        }

        /// <summary>Czy w starym menu (BEE / BK) zostalo cos widocznego poza "Leave"; "Take an action" BK liczy sie tylko z czyms w "bannerkings_actions".</summary>
        private static bool Leftover(string menu, MenuContext mc, int depth)
        {
            var l = Items(Menu(menu));
            if (l == null) return false;
            foreach (var o in l.ToArray())
            {
                if (o == null || o.IsLeave) continue;
                if (o.IdString == "bannerkings_action")
                {
                    if (depth < 2 && Leftover(BkAct, mc, depth + 1)) { GameMenuOption.IssueQuestFlags f0; if (Holds(o, mc, out f0)) return true; }
                    continue;
                }
                GameMenuOption.IssueQuestFlags f;
                if (Holds(o, mc, out f)) return true;
            }
            return false;
        }

        /// <summary>623: zdanie opisu opcji jako podpowiedz (uklad 624: opis podmenu to sam naglowek). Zdanie "Nazwa - opis" - zostaje opis. Nie rzuca.</summary>
        internal static void Tip(GameMenuOption o, string line)
        {
            try
            {
                if (o == null || string.IsNullOrEmpty(line)) return;
                int dash = line.IndexOf(" - ", StringComparison.Ordinal);
                string tip = dash > 0 ? line.Substring(dash + 3) : line;
                if (tip.Length > 0) tip = char.ToUpperInvariant(tip[0]) + tip.Substring(1);
                var g = o.OnCondition != null ? o.OnCondition.Target as Gate : null;
                if (g == null) { g = new Gate { Orig = o.OnCondition }; o.OnCondition = g.Cond; }
                g.Tip = tip;
            }
            catch (Exception e) { Stumble("podpowiedz " + (o != null ? o.IdString : "?"), e); }
        }

        /// <summary>BeeSeal / BeeGifts: opcja po id - najpierw w podanym menu, potem w menu osad i podmenu 623/624 (opcja mogla zostac przeniesiona).</summary>
        internal static GameMenuOption FindOption(GameMenuManager mgr, string preferredMenu, string id)
        {
            if (mgr == null || id == null) return null;
            var names = new List<string> { preferredMenu, TownMenus.MenuAffairs, CastleMenus.MenuAffairs, VillageMenus.MenuAffairs, CastleMenus.MenuBarracks, Town, Castle, Village };
            foreach (var h in Hubs) names.Add(h.Menu);
            foreach (var n in names)
            {
                if (n == null) continue;
                GameMenu m;
                try { m = mgr.GetGameMenu(n); } catch { m = null; }
                if (m == null) continue;
                foreach (var o in m.MenuOptions) if (o != null && o.IdString == id) return o;
            }
            return null;
        }

        // ------------------------------------------------------------ Apply

        /// <summary>VillageMenus.Apply (na koncu, po porzadku 623 miasta, zamku i wsi): rejestracja podmenu 624 (ZAWSZE - zapis zrobiony w nich wczyta sie
        /// normalnie), przy kluczu SettleAffairs624 przebudowa drzewa. Raz na sesje. Nie rzuca.</summary>
        internal static void Apply(CampaignGameStarter starter)
        {
            const string head = "Menu osad (624m-b): start | ";
            try
            {
                var mgr = Campaign.Current != null ? Campaign.Current.GameMenuManager : null;
                GameMenuManager done;
                if (mgr != null && _doneFor != null && _doneFor.TryGetTarget(out done) && ReferenceEquals(mgr, done)) { Log.Info(head + "drugie wolanie w tej samej sesji - juz zrobione, bez zmian."); return; }
                _on = false; _clickFrom = null; _origin = null; _originSt = null; _redirects = 0; _st.Clear(); _stAll = 0;
                if (starter == null || mgr == null) { Log.Info(head + "BRAK startera albo GameMenuManager - uklad 623."); return; }

                // 0) podmenu 624 z "Back" - zawsze
                foreach (var h in Hubs)
                {
                    var hh = h;
                    starter.AddGameMenu(h.Menu, "{=!}{" + h.TextVar + "}", h.Init, GameMenu.MenuOverlayType.SettlementWithBoth);
                    starter.AddGameMenuOption(h.Menu, h.Menu + "_back", "{=!}" + h.Back,
                        delegate (MenuCallbackArgs a) { a.optionLeaveType = GameMenuOption.LeaveType.Leave; return true; },
                        delegate (MenuCallbackArgs a) { GameMenu.SwitchToMenu(hh.Parent); }, true, -1);
                }
                _doneFor = new WeakReference<GameMenuManager>(mgr);

                if (!Settle624.AffairsOn) { Log.Info(head + "WYLACZONY w MCM (Settlement Affairs 624) - uklad 623, puste podmenu 624 zarejestrowane tylko dla zapisow."); return; }
                if (!TownMenus.IsOn || !CastleMenus.IsOn || !VillageMenus.IsOn)
                {
                    Log.Info(head + "porzadek 623 nie dziala w tej sesji (miasto " + (TownMenus.IsOn ? "tak" : "NIE") + ", zamek " + (CastleMenus.IsOn ? "tak" : "NIE")
                             + ", wies " + (VillageMenus.IsOn ? "tak" : "NIE") + ") - uklad 624 wymaga wszystkich trzech (wspolne menu BK); uklad 623 bez zmian.");
                    return;
                }

                // 1) karty C (Books624 / Purse624 / District624) - po utworzeniu Affairs, przed kolejnoscia
                Settle624.RegisterCards(starter);

                Build(starter, mgr, head);
            }
            catch (Exception e)
            {
                Stumble("Apply", e);
                Log.Info(head + "BLAD (" + e.Message + ") - uklad 623.");
            }
            try { Patch(); } catch (Exception e) { Stumble("latka powrotow", e); }
        }

        private static void Build(CampaignGameStarter starter, GameMenuManager mgr, string head)
        {
            var plan = BuildPlan();
            var lists = new Dictionary<string, List<GameMenuOption>>();
            Func<string, List<GameMenuOption>> L = id =>
            {
                List<GameMenuOption> x;
                if (lists.TryGetValue(id, out x)) return x;
                x = Items(mgr.GetGameMenu(id));
                lists[id] = x;
                return x;
            };

            // migawka: opcje widoczne w 623 (zrodla planu) - do linii "nic nie zginelo"
            var srcMenus = new[] { TownMenus.MenuAffairs, CastleMenus.MenuAffairs, VillageMenus.MenuAffairs, BeeTown, BeeCastle, BeeVillage, Bk, BkAct };
            var snap = new List<KeyValuePair<GameMenuOption, string>>();
            var seen = new HashSet<GameMenuOption>();
            foreach (var m in srcMenus)
            {
                var l = L(m);
                if (l == null) continue;
                foreach (var o in l) if (o != null && !o.IsLeave && seen.Add(o)) snap.Add(new KeyValuePair<GameMenuOption, string>(o, m));
            }
            foreach (var p in plan)
            {
                if (p.From != Town && p.From != Castle && p.From != Village) continue;
                var l = L(p.From);
                if (l == null) continue;
                foreach (var o in l) if (o != null && o.IdString == p.Id && seen.Add(o)) snap.Add(new KeyValuePair<GameMenuOption, string>(o, p.From));
            }

            var copies = new Dictionary<List<GameMenuOption>, List<GameMenuOption>>();
            Action<List<GameMenuOption>> touch = l => { if (l != null && !copies.ContainsKey(l)) copies[l] = new List<GameMenuOption>(l); };
            var undo = new List<Undo>();
            var undone = new HashSet<GameMenuOption>();
            Action<GameMenuOption> keep = o => { if (o != null && undone.Add(o)) undo.Add(new Undo { O = o, Cond = o.OnCondition, Cons = o.OnConsequence, Text = o.Text }); };
            var hidden = new Dictionary<GameMenuOption, string>();
            var missing = new List<string>();
            int moved = 0, wrapped = 0, renamed = 0;
            var cards = new StringBuilder();

            try
            {
                foreach (var cid in Settle624.CardOptionIds)
                {
                    string at = Card(TownMenus.MenuAffairs, cid) ? "miasto" : Card(CastleMenus.MenuAffairs, cid) ? "zamek" : Card(VillageMenus.MenuAffairs, cid) ? "wies" : "BRAK";
                    cards.Append(cards.Length > 0 ? ", " : "").Append(cid).Append(' ').Append(at);
                }

                foreach (var p in plan)
                {
                    var src = L(p.From);
                    if (src == null) { missing.Add(p.Id + " (" + p.Who + ", brak menu " + p.From + ")"); continue; }
                    var objs = new List<GameMenuOption>();
                    foreach (var o in src) if (o != null && o.IdString == p.Id) objs.Add(o);
                    if (objs.Count == 0) { missing.Add(p.Id + " (" + p.Who + ")"); continue; }
                    bool hide = false;
                    if (p.Hide != null) { try { hide = p.Hide(); } catch (Exception e) { Stumble("klucz " + p.Id, e); hide = false; } }
                    foreach (var o in objs)
                    {
                        keep(o);
                        // zawsze nowa owijka (nie zmieniamy istniejacej - cofniecie przywraca poprzedni warunek razem z jego stanem)
                        var g = new Gate { Orig = o.OnCondition };
                        o.OnCondition = g.Cond;
                        if (hide) { g.Hide = true; hidden[o] = p.Key; continue; }
                        if (p.Tip != null) g.Tip = p.Tip;
                        if (p.Need != null) g.Need = p.Need;
                        if (p.Rename != null && SetText(o, p.Rename)) renamed++;
                        bool foreign = p.Who != "Armoury";
                        if (p.To != null)
                        {
                            touch(src);
                            src.Remove(o);
                            foreach (var to in p.To)
                            {
                                var dst = L(to);
                                if (dst == null) throw new InvalidOperationException("brak menu docelowego " + to + " dla " + p.Id);
                                touch(dst);
                                int at = -1;
                                if (p.After != null) { at = IndexOf(dst, p.After); if (at >= 0) at++; }
                                if (at < 0 && to == Castle) at = IndexOf(dst, CastleMenus.HubBarracks);
                                if (at < 0) at = FirstLeave(dst);
                                if (at < 0 || at > dst.Count) at = dst.Count;
                                dst.Insert(at, o);
                            }
                            moved++;
                            // skutek: zakres okien i powroty - cudze opcje w NASZYCH menu (nie w menu gry town_keep / town_arena / castle)
                            if (foreign && p.To[0] != Keep && p.To[0] != Arena && p.To[0] != Castle && !(o.OnConsequence != null && o.OnConsequence.Target is Click))
                            { o.OnConsequence = new Click { Orig = o.OnConsequence, Id = p.Id, Entry = p.Need != null }.Run; wrapped++; }
                        }
                        else if (foreign && (p.Need != null) && !(o.OnConsequence != null && o.OnConsequence.Target is Click))
                        { o.OnConsequence = new Click { Orig = o.OnConsequence, Id = p.Id, Entry = true }.Run; wrapped++; }   // wejscia starych menu w Affairs: powrot "Back" BEE / "Leave" BK do Affairs
                    }
                }

                // naprawa RB w kuzni miasta i w koszarach zamku: powrot do podmenu (RB wraca do "town", w zamku tez - blad RB)
                foreach (var kv in new[] { new KeyValuePair<string, string>(TownMenus.MenuSmithy, "repair_equipment_town"), new KeyValuePair<string, string>(CastleMenus.MenuBarracks, "repair_equipment_castle") })
                {
                    var l = L(kv.Key);
                    if (l == null) continue;
                    foreach (var o in l)
                        if (o != null && o.IdString == kv.Value && !(o.OnConsequence != null && o.OnConsequence.Target is Click))
                        { keep(o); o.OnConsequence = new Click { Orig = o.OnConsequence, Id = kv.Value }.Run; wrapped++; }
                }

                // wejscia podmenu 624: w Affairs (kolejnosc nizej) i "Your house" w menu miasta po "Town affairs"
                foreach (var h in Hubs)
                {
                    var pl = L(h.Parent);
                    if (pl == null) throw new InvalidOperationException("brak menu " + h.Parent);
                    touch(pl);
                    int at = -1;
                    if (h.Parent == Town) { at = IndexOf(pl, TownMenus.HubAffairs); if (at >= 0) at++; else at = IndexOf(pl, "town_wait"); }
                    if (at < 0) at = FirstLeave(pl);
                    starter.AddGameMenuOption(h.Parent, h.Opt, "{=!}" + h.Label, h.Condition, h.Consequence, false, at);
                }

                // kolejnosc Affairs: plan, potem nieznane, "Back" na koncu
                Arrange(L(TownMenus.MenuAffairs), TownOrder, touch);
                Arrange(L(CastleMenus.MenuAffairs), CastleOrder, touch);
                Arrange(L(VillageMenus.MenuAffairs), VillageOrder, touch);

                _on = true;
            }
            catch (Exception e)
            {
                foreach (var kv in copies) { kv.Key.Clear(); kv.Key.AddRange(kv.Value); }
                foreach (var u in undo) { u.O.OnCondition = u.Cond; u.O.OnConsequence = u.Cons; SetTextObj(u.O, u.Text); }
                _on = false;
                Stumble("Build (cofniete)", e);
                Log.Info(head + "BLAD przy przebudowie (" + e.Message + ") - listy menu, warunki, skutki i napisy przywrocone: uklad 623.");
                return;
            }

            try { Report(head, snap, hidden, missing, moved, wrapped, renamed, cards.ToString(), L); }
            catch (Exception e) { Stumble("linia startu", e); }
        }

        private static void Arrange(List<GameMenuOption> l, string[] order, Action<List<GameMenuOption>> touch)
        {
            if (l == null) return;
            touch(l);
            var outL = new List<GameMenuOption>(l.Count);
            var used = new HashSet<GameMenuOption>();
            foreach (var id in order)
                foreach (var o in l) if (o != null && o.IdString == id && !o.IsLeave && used.Add(o)) outL.Add(o);
            foreach (var o in l) if (o != null && !o.IsLeave && used.Add(o)) outL.Add(o);
            foreach (var o in l) if (o != null && used.Add(o)) outL.Add(o);
            l.Clear(); l.AddRange(outL);
        }

        private static bool SetText(GameMenuOption o, string text)
        {
            return SetTextObj(o, new TextObject("{=!}" + text));
        }

        private static bool SetTextObj(GameMenuOption o, TextObject t)
        {
            try
            {
                if (_textProp == null) _textProp = AccessTools.Property(typeof(GameMenuOption), "Text");
                if (_textProp == null || t == null) return false;
                _textProp.SetValue(o, t, null);
                return true;
            }
            catch (Exception e) { Stumble("napis " + (o != null ? o.IdString : "?"), e); return false; }
        }

        /// <summary>Linia startu z testem "nic nie zginelo": kazda opcja z migawki - schowana (klucz), przeniesiona (menu) albo zostaje w starym menu BEE / BK
        /// (wejscie w Affairs zostaje i pokazuje sie, gdy cos w nim widac). Opcja nigdzie = BLAD.</summary>
        private static void Report(string head, List<KeyValuePair<GameMenuOption, string>> snap, Dictionary<GameMenuOption, string> hidden, List<string> missing,
                                   int moved, int wrapped, int renamed, string cards, Func<string, List<GameMenuOption>> L)
        {
            var placed = new List<string> { Town, Castle, Village, Keep, Arena, TownMenus.MenuAffairs, CastleMenus.MenuAffairs, VillageMenus.MenuAffairs,
                                            TownMenus.MenuWork, VillageMenus.MenuWork, TownMenus.MenuSmithy, CastleMenus.MenuBarracks };
            foreach (var h in Hubs) placed.Add(h.Menu);
            var old = new[] { BeeTown, BeeCastle, BeeVillage, Bk, BkAct };
            var sb = new StringBuilder();
            var errors = new List<string>();
            int nHidden = 0, nPlaced = 0, nOld = 0;
            foreach (var kv in snap)
            {
                var o = kv.Key;
                string where;
                string key;
                if (hidden.TryGetValue(o, out key)) { where = "ukryte: " + key; nHidden++; }
                else
                {
                    var at = new List<string>();
                    foreach (var m in placed) { var l = L(m); if (l != null && l.Contains(o)) at.Add(m); }
                    if (at.Count > 0) { where = string.Join("+", at.ToArray()); nPlaced++; }
                    else
                    {
                        string inOld = null;
                        foreach (var m in old) { var l = L(m); if (l != null && l.Contains(o)) { inOld = m; break; } }
                        if (inOld != null) { where = "zostaje w " + inOld + " (wejscie w Affairs widoczne, gdy cos w nim widac)"; nOld++; }
                        else { where = "ZGUBIONE"; errors.Add(o.IdString + " z " + kv.Value); }
                    }
                }
                sb.Append(sb.Length > 0 ? "; " : "").Append(o.IdString).Append(" (").Append(kv.Value).Append(") -> ").Append(where);
            }
            LostNote = errors.Count == 0 ? "TAK (opcji z 623 " + snap.Count + ")" : "NIE - BLEDY " + errors.Count + " [" + string.Join(", ", errors.ToArray()) + "]";
            Log.Info(head + "WLACZONY (Settlement Affairs 624) | przeniesione " + moved + ", skutki w zakresie okien i powrotow " + wrapped + ", nowe napisy " + renamed
                     + " | karty C: " + cards
                     + " | nie znaleziono " + missing.Count + (missing.Count > 0 ? " [" + string.Join(", ", missing.ToArray()) + "]" : "")
                     + " | NIC NIE ZGINELO: " + (errors.Count == 0 ? "TAK" : "NIE - BLEDY " + errors.Count + " [" + string.Join(", ", errors.ToArray()) + "]")
                     + " (opcji z 623 " + snap.Count + ": na nowym miejscu " + nPlaced + ", ukryte kluczem " + nHidden + ", w starym menu " + nOld + ")"
                     + " | " + sb);
            foreach (var m in new[] { Town, TownMenus.MenuAffairs, Castle, CastleMenus.MenuAffairs, VillageMenus.MenuAffairs })
            {
                var l = L(m);
                if (l == null) continue;
                var ids = new List<string>(l.Count);
                foreach (var o in l) ids.Add(o != null ? o.IdString : "?");
                Log.Info("Menu osad (624m-b): " + m + " teraz " + l.Count + " opcji: " + string.Join(", ", ids.ToArray()));
            }
        }

        // ------------------------------------------------------------ powroty: prefiks na GameMenu.SwitchToMenu

        private static void Patch()
        {
            if (_patched) return;
            var m = AccessTools.Method(typeof(GameMenu), "SwitchToMenu", new[] { typeof(string) });
            if (m == null) { Log.Info("Menu osad (624m-b): BRAK GameMenu.SwitchToMenu(string) - powroty BEE / BK / RB jak w 623."); _patched = true; return; }
            new Harmony("com.jeff.armoury").Patch(m, prefix: new HarmonyMethod(typeof(SettleMenus624), nameof(SwitchPre)));
            _patched = true;
            Log.Info("Menu osad (624m-b): latka powrotow wpieta (prefiks GameMenu.SwitchToMenu, dziala tylko przy ukladzie 624).");
        }

        private static bool IsBase(string id) { return id == Town || id == Castle || id == Village || id == Bk; }

        /// <summary>Nasze menu, w ktorych stoja przeniesione opcje BK (podmenu 624 i prace 623).</summary>
        private static bool IsHost(string id)
        {
            if (id == null) return false;
            if (id == TownMenus.MenuWork || id == VillageMenus.MenuWork) return true;
            foreach (var h in Hubs) if (h.Menu == id) return true;
            return false;
        }

        /// <summary>Menu cudzych modow, z ktorych powrot kierujemy do miejsca klikniecia: BEE, BK (z menu oczekiwania), dom RC.</summary>
        private static bool IsChain(string id)
        {
            if (id == null) return false;
            if (id.StartsWith("bee_", StringComparison.Ordinal) && id.EndsWith("_menu", StringComparison.Ordinal)) return true;
            return id == Bk || id.StartsWith("bannerkings_", StringComparison.Ordinal) || id == "rc_home";
        }

        private static void SwitchPre(ref string menuId)
        {
            try
            {
                if (!_on || menuId == null) return;
                var st = Settlement.CurrentSettlement;
                string stId = st != null ? st.StringId : null;
                string cur = CurrentMenu();
                string was = menuId;
                // zly rodzaj osady w cudzym powrocie: RB w zamku wraca do "town", BK w menu oczekiwania we wsi do "town"/"castle"
                if (st != null && st.IsCastle && menuId == Town) menuId = Castle;
                else if (st != null && st.IsVillage && (menuId == Town || menuId == Castle)) menuId = Village;

                if (_clickFrom != null)
                {
                    // wewnatrz skutku cudzej opcji z naszego menu (wejscie starego menu BK w Affairs: "bannerkings" to cel, nie powrot - Recenzja 624m-b)
                    if (!_clickEntry && IsBase(menuId) && menuId != _clickFrom) menuId = _clickFrom;
                    else { _origin = _clickFrom; _originSt = stId; }
                }
                else if (menuId == Bk && IsHost(cur))
                    menuId = cur;                               // Recenzja 624m-b: okno BK po kliknieciu (np. kwoty wsi) wraca do "bannerkings" - zostajemy w naszym menu
                else if (cur != null && IsChain(cur) && _origin != null && stId != null && stId == _originSt)
                {
                    // powrot z BEE / BK / domu RC do miejsca klikniecia; "Leave" z "bannerkings_actions" wraca do "bannerkings" jak w BK
                    if (IsBase(menuId) && !(cur == BkAct && menuId == Bk)) menuId = _origin;
                }
                else _origin = null;                            // kazde inne przejscie konczy lancuch

                if (menuId != was)
                {
                    _redirects++;
                    if (_redirects <= 10) Log.Info("Menu osad (624m-b): powrot " + (cur ?? "?") + " -> '" + was + "' skierowany do '" + menuId + "' (" + (st != null ? st.Name.ToString() : "?") + ")" + (_redirects == 10 ? " | dalsze bez logu" : ""));
                }
            }
            catch (Exception e) { Stumble("powrot", e); }
        }
    }
}
