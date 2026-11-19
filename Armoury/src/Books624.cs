using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace Armoury
{
    /// <summary>
    /// 624m-c - KARTY Z ZAKLADKAMI W MENU AFFAIRS OSAD (projekt ekrany624/projekt-menu-osad.md rozdz. 1 i 2, zadanie C). Trzy karty na wspolnej karcie Card5
    /// (ShopCards622: Request, zakladki, Run, Yield - zadnej drugiej ramki):
    ///  - "The town's / castle's / village's books" (ten plik, klucz LedgerTabs624): People / Livelihood / Realm / Council's debts / Steward;
    ///  - "The council's / castle's purse" (Purse624.cs, klucz MergeCouncil624): Borrow / Repay / Contribute / Gifts;
    ///  - "The district and its works" (District624.cs, klucz DistrictCard624): District / Works / Gear fund.
    /// ZASADA (projekt rozdz. 0 "opcje sie przenosi, nie przepisuje"): kazda zakladka stoi na STAREJ opcji menu (te same obiekty GameMenuOption, gdziekolwiek
    /// sa po przenosinach B). Zakladka jest na karcie dokladnie wtedy, gdy stara opcja bylaby widoczna (jej oryginalny warunek - Probe); tresc tylko do odczytu
    /// liczona tymi samymi funkcjami co dawne okno (PeopleMenu.Body, DailyLife.EstatesBuild / RealmBuild624, TownDebt.DebtSpec622, ksiega pozyczek 622c),
    /// a kazde dzialanie poza ksiega pozyczek i wplata to skutek starej opcji (RunOption: ten sam OnConsequence, wyszarzenie i powod z jej warunku).
    /// Zadnego nowego stanu, zadnego zapisu. Klucz NIE / brak kart (ShopCards622 NIE) - opcji 624 nie ma, stare zostaja (B chowa je tylko przy *CardOn).
    /// Karta nie wejdzie (inne okno, nie mapa...) - skutek starej opcji pierwszej zakladki (dawne okno jak dotad).
    /// Umowa z B: (1) B chowa stare opcje tylko, gdy BooksCardOn / PurseCardOn / DistrictCardOn; (2) owijka chowajaca B przy ProbeOriginal == true zwraca wynik
    /// oryginalnego warunku (zapas: oryginalne warunki zdjete przy rejestracji - _origCond - gdy B owija po RegisterCards). Linie "Karty osad (624m-c): ...".
    /// </summary>
    internal static partial class Settle624
    {
        internal const string PC = "Karty osad (624m-c): ";

        /// <summary>Klucze kart: B chowa stare opcje ksiag tylko przy true (inaczej nic by ich nie zastapilo).</summary>
        internal static bool BooksCardOn { get { return AffairsOn && LedgerTabs && ShopCards622.On; } }

        /// <summary>True na czas Probe: owijka chowajaca B ma wtedy zwrocic wynik oryginalnego warunku (stara opcja schowana w menu, ale zywa na karcie).</summary>
        internal static bool ProbeOriginal { get; private set; }

        /// <summary>Recenzja 624m-c: stara opcja -> opcja karty, na ktorej stoi jej zakladka (Council's debts i Steward sa w ksiegach, nie w kasie rady).</summary>
        private static readonly Dictionary<string, string> _tabHome = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "arm_people_town", BooksTown }, { "arm_estates_town", BooksTown }, { "arm_realm_ledger_town", BooksTown }, { "arm_towndebt_town", BooksTown }, { "arm_steward618", BooksTown },
            { "arm_people_castle", BooksCastle }, { "arm_estates_castle", BooksCastle }, { "arm_realm_ledger_castle", BooksCastle },
            { "arm_people_village", BooksVillage }, { "arm_estates_village", BooksVillage },
            { "arm_townloan_borrow_town", PurseTown }, { "arm_townloan_repay_town", PurseTown }, { "bee_town_treasury_contribute", PurseTown }, { "bee_town_notable_gift", PurseTown },
            { "arm_townloan_borrow_castle", PurseCastle }, { "arm_townloan_repay_castle", PurseCastle }, { "bee_castle_treasury_contribute", PurseCastle },
            { "arm_district_village", DistrictVillage }, { "arm_works_village", DistrictVillage }, { "arm_gear_fund", DistrictVillage },
        };

        /// <summary>Recenzja 624m-c: opcja karty, na ktorej stara opcja ma zakladke (null - zadna; log "nic nie zginelo" w B).</summary>
        internal static string CardOf(string oldId)
        {
            string c;
            return oldId != null && _tabHome.TryGetValue(oldId, out c) ? c : null;
        }

        /// <summary>Recenzja 624m-c: B moze schowac stara opcje tylko przy true - jej karta ma wlaczony klucz i jej opcja naprawde jest wpieta w menu Affairs
        /// w tej sesji (menu Affairs moglo nie istniec - wtedy stara opcja zostaje). Dostepnosc samego menu Affairs (wejscie z menu osady) sprawdza B.</summary>
        internal static bool ReplacedOn(string oldId)
        {
            string card = CardOf(oldId);
            if (card == null) return false;
            bool on = card == BooksTown || card == BooksCastle || card == BooksVillage ? BooksCardOn : card == DistrictVillage ? DistrictCardOn : PurseCardOn;
            return on && FindOption(card) != null;
        }

        private static readonly Dictionary<string, GameMenuOption.OnConditionDelegate> _origCond = new Dictionary<string, GameMenuOption.OnConditionDelegate>(StringComparer.Ordinal);
        private static readonly Dictionary<string, GameMenuOption> _opt = new Dictionary<string, GameMenuOption>(StringComparer.Ordinal);
        private static WeakReference<GameMenuManager> _optFor;
        private static int _optScanAt = Environment.TickCount - 100000, _cStumbles;
        private static readonly HashSet<string> _cErr = new HashSet<string>(StringComparer.Ordinal);

        private static void CStumble(string where, Exception e)
        {
            _cStumbles++;
            try { if (_cErr.Add(where) || _cStumbles % 50 == 0) Log.Error("Settle624 (C) " + where + " (potkniecie " + _cStumbles + ")", e); } catch { }
        }

        // ------------------------------------------------------------ stare opcje: wyszukiwanie, warunek, skutek

        /// <summary>Stara opcja po id w KAZDYM menu (po przenosinach B moze stac w innym menu niz dotad). Indeks na sesje (GameMenuManager), odswiezany
        /// przy braku id najwyzej co 2 s (opcje cudzych modow moga dojsc pozniej; brak BEE nie skanuje co klatke).</summary>
        internal static GameMenuOption FindOption(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            try
            {
                var mgr = Campaign.Current != null ? Campaign.Current.GameMenuManager : null;
                if (mgr == null) return null;
                GameMenuManager had;
                bool same = _optFor != null && _optFor.TryGetTarget(out had) && ReferenceEquals(had, mgr);
                GameMenuOption o;
                if (same && _opt.TryGetValue(id, out o)) return o;
                if (same && unchecked(Environment.TickCount - _optScanAt) < 2000) return null;
                if (!same) _origCond.Clear();   // nowa sesja (nowe GameMenuManager) - warunki poprzedniej sesji nieaktualne
                _opt.Clear();
                _optFor = new WeakReference<GameMenuManager>(mgr);
                _optScanAt = Environment.TickCount;
                var f = AccessTools.Field(typeof(GameMenuManager), "_gameMenus");
                var menus = f != null ? f.GetValue(mgr) as IDictionary : null;
                if (menus == null) return null;
                foreach (DictionaryEntry kv in menus)
                {
                    var m = kv.Value as GameMenu;
                    if (m == null) continue;
                    foreach (var x in m.MenuOptions)
                        if (x != null && x.IdString != null && !_opt.ContainsKey(x.IdString)) _opt[x.IdString] = x;
                }
                return _opt.TryGetValue(id, out o) ? o : null;
            }
            catch (Exception e) { CStumble("FindOption " + id, e); return null; }
        }

        /// <summary>Oryginalne warunki starych opcji przy rejestracji kart (zapas na owijke B zalozona pozniej).</summary>
        private static void KeepConditions(params string[] ids)
        {
            foreach (var id in ids)
            {
                var o = FindOption(id);
                if (o != null && o.OnCondition != null && !_origCond.ContainsKey(id)) _origCond[id] = o.OnCondition;
            }
        }

        internal sealed class Probe
        {
            public GameMenuOption O;
            public bool Shown, Enabled;
            public string Text = "", Tip = "";
        }

        private static MenuContext Ctx() { try { return Campaign.Current != null ? Campaign.Current.CurrentMenuContext : null; } catch { return null; } }

        /// <summary>Stara opcja tak, jak widzialaby ja gra teraz: widoczna, czynna, napis, podpowiedz (oryginalny warunek na swiezym MenuCallbackArgs).</summary>
        internal static Probe ProbeOption(string id)
        {
            var p = new Probe();
            var o = FindOption(id);
            if (o == null) return p;
            p.O = o;
            GameMenuOption.OnConditionDelegate cond;
            if (!_origCond.TryGetValue(id, out cond)) cond = o.OnCondition;
            var args = new MenuCallbackArgs(Ctx(), o.Text);
            bool was = ProbeOriginal;
            ProbeOriginal = true;
            try { p.Shown = cond == null || cond(args); }
            catch (Exception e) { CStumble("warunek " + id, e); p.Shown = false; }
            finally { ProbeOriginal = was; }
            p.Enabled = args.IsEnabled;
            try { p.Tip = args.Tooltip != null ? ShopCards622.Clean(args.Tooltip.ToString()) : ""; } catch { p.Tip = ""; }
            try { p.Text = ShopCards622.Clean(o.Text != null ? o.Text.ToString() : id); } catch { p.Text = id; }
            return p;
        }

        /// <summary>Skutek starej opcji (ten sam OnConsequence co klik w menu), tylko gdy jej warunek ja pokazuje i jest czynna. Okna cudzych modow
        /// w zakresie InquiryDivert624 (umowa D).</summary>
        internal static bool RunOption(string id)
        {
            try
            {
                var p = ProbeOption(id);
                if (p.O == null || p.O.OnConsequence == null) { Log.Info(PC + "stara opcja " + id + " nie znaleziona - nic."); return false; }
                if (!p.Shown) { Log.Player("This is not available here now.", true); return false; }
                if (!p.Enabled) { Log.Player(p.Tip.Length > 0 ? p.Tip : "This is not available now.", true); return false; }
                Log.Info(PC + "stara opcja " + id + " z karty (ten sam skutek co klik w menu).");
                using (InquiryDivert624.Scope("karta 624m: " + id))
                    p.O.OnConsequence(new MenuCallbackArgs(Ctx(), p.O.Text));
                return true;
            }
            catch (Exception e) { CStumble("RunOption " + id, e); return false; }
        }

        // ------------------------------------------------------------ karta z zakladkami (wspolne dla ksiag, kasy i okregu)

        internal sealed class Tab
        {
            public string Name, Opt;
            public Action<Card5VM, ShopCards622.Spec, CardSt> Fill;
        }

        internal sealed class CardSt
        {
            public Settlement Place;
            public readonly List<Tab> Tabs = new List<Tab>();
            public int Pay = -1;   // kasa: wybrana kwota wplaty
        }

        private static void AddTab(CardSt c, string name, string opt, Action<Card5VM, ShopCards622.Spec, CardSt> fill)
        {
            c.Tabs.Add(new Tab { Name = name, Opt = opt, Fill = fill });
        }

        private static string Names(CardSt c)
        {
            var n = new List<string>();
            foreach (var t in c.Tabs) n.Add(t.Name);
            return string.Join(", ", n.ToArray());
        }

        /// <summary>Karta na zadanie (ShopCards622.Request): nie wejdzie - skutek starej opcji zakladki startowej (dawne okno).</summary>
        private static void OpenCard(string key, string title, CardSt c, int tab)
        {
            if (c == null || c.Tabs.Count == 0) return;
            tab = Math.Max(0, Math.Min(c.Tabs.Count - 1, tab));
            var names = new List<string>();
            foreach (var t in c.Tabs) names.Add(t.Name);
            string first = c.Tabs[tab].Opt;
            ShopCards622.Request(new ShopCards622.Spec
            {
                Key = ShopCards622.KeyPrefix + key, Title = title, Tabs = names, Tab = tab, Sel = c, Pause = true, Fill = FillCard,
                Fallback = delegate { if (first != null) RunOption(first); }
            });
        }

        private static void FillCard(Card5VM vm, ShopCards622.Spec s)
        {
            var c = s.Sel as CardSt;
            if (c == null || c.Tabs.Count == 0) throw new InvalidOperationException("karta bez zakladek");
            int i = Math.Max(0, Math.Min(c.Tabs.Count - 1, s.Tab));
            c.Tabs[i].Fill(vm, s, c);
        }

        private static void CloseOnly(Card5VM vm, ShopCards622.Spec s)
        {
            ShopCards622.CloseButton(vm, s, "Close", null, true, true);
            vm.FooterText = "Enter or Esc - Close";
        }

        /// <summary>Zakladka dzialania starej opcji: opis (lead i podpowiedz opcji), przycisk = skutek starej opcji po zamknieciu karty (to samo okno co z menu),
        /// wyszarzony z powodem z jej warunku; Close (Esc).</summary>
        private static void OptionTab(Card5VM vm, ShopCards622.Spec s, string optId, string lead, string act, Action<Card5VM> facts = null)
        {
            var p = ProbeOption(optId);
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(s.Note)) sb.Append(s.Note).Append("\n\n");
            if (!string.IsNullOrEmpty(lead)) sb.Append(lead.Trim());
            if (p.Tip.Length > 0 && (lead == null || lead.IndexOf(p.Tip, StringComparison.Ordinal) < 0)) sb.Append(sb.Length > 0 ? "\n\n" : "").Append(p.Tip);
            vm.BodyTextValue = sb.ToString();
            if (facts != null) { try { facts(vm); } catch (Exception e) { CStumble("fakty " + optId, e); } }
            string id = optId;
            var b = ShopCards622.CloseButton(vm, s, act, delegate { RunOption(id); }, false, false);
            if (p.O == null || !p.Shown) b.SetEnabled(false, "Not available here now.");
            else if (!p.Enabled) b.SetEnabled(false, p.Tip.Length > 0 ? p.Tip : "Not available now.");
            ShopCards622.CloseButton(vm, s, "Close", null, true, true);
            vm.FooterText = "Esc - Close";
        }

        /// <summary>Opis i wiersze dawnego okna listy (tytul wiersza, pod nim dymek) jako przewijany tekst karty - jak ksiega wsi 622d.</summary>
        private static string ListText(string text, List<InquiryElement> list)
        {
            var sb = new StringBuilder((text ?? "").Replace("\nHover over a row for more.", "").Replace("Hover over a row for more.", "")
                                                   .Replace(" - hover over a row for its estates.", ".").TrimEnd());
            if (list != null)
                foreach (var el in list)
                {
                    if (el == null) continue;
                    sb.Append("\n\n").Append(el.Title ?? "");
                    if (!string.IsNullOrEmpty(el.Hint)) foreach (var l in el.Hint.Split('\n')) if (l.Trim().Length > 0) sb.Append("\n      ").Append(l.Trim());
                }
            return sb.ToString();
        }

        /// <summary>Opcja karty w menu Affairs (przed pierwsza opcja wyjscia; kolejnosc ustawia B po id). Drugie wolanie w tej samej sesji - bez dubla.</summary>
        private static bool AddCardOption(CampaignGameStarter starter, string menu, string id, string text,
                                          GameMenuOption.OnConditionDelegate cond, GameMenuOption.OnConsequenceDelegate cons)
        {
            var mgr = Campaign.Current != null ? Campaign.Current.GameMenuManager : null;
            var gm = mgr != null ? mgr.GetGameMenu(menu) : null;
            if (gm == null) { Log.Info(PC + "menu " + menu + " nie istnieje - opcja " + id + " niewpieta (stare opcje zostaja)."); return false; }
            int idx = -1, i = 0;
            foreach (var o in gm.MenuOptions)
            {
                if (o != null && o.IdString == id) return true;
                if (o != null && o.IsLeave && idx < 0) idx = i;
                i++;
            }
            starter.AddGameMenuOption(menu, id, "{=!}" + text, cond, cons, false, idx);
            _optScanAt = Environment.TickCount - 100000;   // indeks starych opcji od nowa (nowa opcja w menu)
            return true;
        }

        private static TextObject Tip(string t) { return new TextObject("{=!}" + (t ?? "").Replace("{", "(").Replace("}", ")")); }

        // ------------------------------------------------------------ ksiegi osady

        private static CardSt BooksOf(Settlement st)
        {
            var c = new CardSt { Place = st };
            if (st == null) return c;
            string m = st.IsTown ? "town" : st.IsCastle ? "castle" : st.IsVillage ? "village" : null;
            if (m == null) return c;
            if (ProbeOption("arm_people_" + m).Shown) AddTab(c, "People", "arm_people_" + m, FillPeople);
            if (ProbeOption("arm_estates_" + m).Shown) AddTab(c, "Livelihood", "arm_estates_" + m, FillLivelihood);
            if (!st.IsVillage && ProbeOption("arm_realm_ledger_" + m).Shown) AddTab(c, "Realm", "arm_realm_ledger_" + m, FillRealm);
            if (st.IsTown && ProbeOption("arm_towndebt_town").Shown) AddTab(c, "Council's debts", "arm_towndebt_town", FillDebts);
            if (st.IsTown && ProbeOption("arm_steward618").Shown) AddTab(c, "Steward", "arm_steward618", FillSteward);
            return c;
        }

        static partial void RegisterBooks624(CampaignGameStarter starter)
        {
            KeepConditions("arm_people_town", "arm_people_castle", "arm_people_village", "arm_estates_town", "arm_estates_castle", "arm_estates_village",
                           "arm_realm_ledger_town", "arm_realm_ledger_castle", "arm_towndebt_town", "arm_steward618");
            int n = 0;
            if (AddCardOption(starter, TownMenus.MenuAffairs, BooksTown, "The town's books", delegate (MenuCallbackArgs a) { return BooksCond(a, 0); }, BooksCons)) n++;
            if (AddCardOption(starter, CastleMenus.MenuAffairs, BooksCastle, "The castle's books", delegate (MenuCallbackArgs a) { return BooksCond(a, 1); }, BooksCons)) n++;
            if (AddCardOption(starter, VillageMenus.MenuAffairs, BooksVillage, "The village's books", delegate (MenuCallbackArgs a) { return BooksCond(a, 2); }, BooksCons)) n++;
            Log.Info(PC + "ksiegi osady: opcje " + n + "/3 wpiete (klucze Settle Affairs 624 i Ledger Tabs 624 " + (AffairsOn && LedgerTabs ? "TAK" : "NIE")
                     + ", karty ShopCards622 " + (ShopCards622.On ? "TAK" : "NIE") + " - " + (BooksCardOn ? "karta czynna" : "opcje ukryte, stare zostaja") + ").");
        }

        private static bool Kind(Settlement st, int kind)
        {
            return st != null && (kind == 0 ? st.IsTown : kind == 1 ? st.IsCastle : st.IsVillage);
        }

        private static bool BooksCond(MenuCallbackArgs a, int kind)
        {
            try
            {
                a.optionLeaveType = GameMenuOption.LeaveType.Manage;
                if (!BooksCardOn) return false;
                var st = Settlement.CurrentSettlement;
                if (!Kind(st, kind)) return false;
                var c = BooksOf(st);
                if (c.Tabs.Count == 0) return false;
                a.Tooltip = Tip("The books of this place on one parchment: " + Names(c) + ".");
                return true;
            }
            catch (Exception e) { CStumble("BooksCond", e); return false; }
        }

        private static void BooksCons(MenuCallbackArgs a)
        {
            try
            {
                var st = Settlement.CurrentSettlement;
                var c = BooksOf(st);
                if (c.Tabs.Count == 0) return;
                OpenCard("ksiegi-osady", "The books of " + (st.Name != null ? st.Name.ToString() : "this place"), c, 0);
            }
            catch (Exception e) { CStumble("BooksCons", e); }
        }

        private static void FillPeople(Card5VM vm, ShopCards622.Spec s, CardSt c)
        {
            string title;
            vm.BodyTextValue = PeopleMenu.Body(c.Place, out title) ?? "";
            CloseOnly(vm, s);
        }

        private static void FillLivelihood(Card5VM vm, ShopCards622.Spec s, CardSt c)
        {
            string title, text;
            var list = new List<InquiryElement>(32);
            bool ok = DailyLife.EstatesBuild(c.Place, out title, out text, list);
            vm.BodyTextValue = ListText(text, ok ? list : null);
            CloseOnly(vm, s);
        }

        private static void FillRealm(Card5VM vm, ShopCards622.Spec s, CardSt c)
        {
            string title, desc;
            var list = new List<InquiryElement>(64);
            DailyLife.RealmBuild624(c.Place, out title, out desc, list);
            vm.BodyTextValue = (string.IsNullOrEmpty(title) ? "" : title + "\n\n") + ListText(desc, list);
            CloseOnly(vm, s);
        }

        private static void FillDebts(Card5VM vm, ShopCards622.Spec s, CardSt c)
        {
            TownDebt.DebtSpec622(c.Place).Fill(vm, s);   // ta sama karta dlugow rady (622c) - fakty, Close
        }

        private static void FillSteward(Card5VM vm, ShopCards622.Spec s, CardSt c)
        {
            OptionTab(vm, s, "arm_steward618",
                      "The steward's account of this stay: the days you spent here and what your purse did meanwhile. It opens on its own parchment.\n\n"
                      + "A prototype - apart from the days and your purse, its lines are sample figures.",
                      "Open the account");
        }
    }
}
