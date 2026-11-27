using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 622d - KARTY KARCZM, WIOSEK I KSIEG, czesc 2 partii 3 (katalog docs/WIDOKI-STYL5-KATALOG.md "Shop and ledger cards"). Klucz MCM LedgerCards622 (domyslnie TAK).
    /// Ta sama wspolna karta Card5 i ten sam mechanizm co 622c (ShopCards622: rejestr kart nad menu, Request, Yield, Run, MenuOptions) - zadnej drugiej ramki ani otwieracza.
    ///  1. KARTY NAD MENU (opcje menu jako wiersze wyboru, klik = Card5Ask.RunMenuOption - ta sama droga co klik w menu; opcja wyjscia = "Leave"/Esc; tekst menu nad
    ///     faktami): karczma miasta arm_inn, zajazd przy szlaku arm_roadinn, tablica ogloszen arm_board i kartka arm_board_note, wioska poboczna arm_sidevil i jej wrogie
    ///     akcje arm_sidevil_hostile, wlasna wioska arm_side_fief, dom we wsi arm_side_home, mistrzowie Qohoru arm_qohor_masters, kryjowka po walce arm_hideout_search
    ///     (zwykle menu; opcja "Leave without searching" robi swoje ExitToLast jak dotad - z klikniecia, nigdy z ticku), dom rodzinny RealisticCaptivity rc_home (skrzynia,
    ///     skarbiec Put/Take, sprzedaz - menu RC, liczby odbiciem bez zmiany DLL RC). Menu oczekiwania (arm_qohor_wait, arm_hideout_search_wait...) - BEZ karty
    ///     (MENU-CARD w partii 4).
    ///  2. KARTY STRON (PageCard622): plotki (Rumours.ShowPage - kazda strona dalej przez ShowPage: lektor Lektor.GossipPage, kryjowki HideoutSight.Heard) - Previous /
    ///     Hear more / Enough talk; "Look over your village" (SideVillageFief) - calosc na jednej przewijanej stronie, Done.
    ///  3. KSIEGA WSI SPLADROWANEJ (VillageLedger622, menu village_looted): zakladki Estates (DailyLife.EstatesBuild - wiersze z dymkami jako tekst) / People
    ///     (PeopleMenu.Body) / After the raid (stan wsi, ogniska, odbudowa, kto spladrowal, slad wojny ksiegi stanow) - tekst przewija sie (dawniej wychodzil poza okno ROT).
    ///  4. Okup broni po pojedynku turnieju (GrandTourney.TourneyRansom.ShowNext) - karta decyzji 622b (GtRansom622, transpiler wywolania okienka).
    /// Pobor z wioski (SideVillageVisit.Levy) - lista z portretami idzie juz przez Card5Ask (622a: wiersze z obrazkiem) - bez zmian.
    /// Linie "Karty karczm i wiosek (622d): ...".
    /// </summary>
    internal static partial class ShopCards622
    {
        internal const string PL = "Karty karczm i wiosek (622d): ";

        internal static bool LedgerOn { get { var s = Settings.Current; return s != null && s.LedgerCards622; } }

        private static readonly HashSet<string> _ledgerMenus = new HashSet<string>(StringComparer.Ordinal);

        private static void EnsureLedgerMenus()
        {
            LMenu("arm_inn", "karczma", delegate { return "The inn" + At(); }, InnFacts);
            LMenu("arm_roadinn", "zajazd", delegate { var i = RoadInn(); return i != null && !string.IsNullOrEmpty(i.Name) ? i.Name : "The roadside inn"; }, RoadInnFacts);
            LMenu("arm_board", "tablica", delegate { return "The notice board" + At(); }, BoardFacts);
            LMenu("arm_board_note", "tablica-kartka", delegate { return "A note on the board" + At(); }, BoardFacts);
            LMenu(SideVillageVisit.Menu, "wioska-poboczna", SideName, SideFacts);
            LMenu(SideVillageVisit.HostileMenu, "wioska-wrogo", delegate { return SideName() + " - a hostile act"; }, HostileFacts);
            LMenu(SideVillageFief.Menu, "wioska-wlasna", delegate { return SideVillageFief.MenuName ?? "Your village"; }, OwnVillageFacts);
            LMenu(SideVillageHome.HomeMenu, "dom-wioska", delegate { return HomeTitle622(); }, OwnVillageFacts);
            LMenu("arm_qohor_masters", "qohor", delegate { return "The masters of Qohor"; }, QohorFacts);
            LMenu("arm_hideout_search", "kryjowka", delegate { return "The hideout"; }, HideoutFacts);
            LMenu("rc_home", "dom-rodzinny", delegate { return "Your house" + At(); }, RcHomeFacts);
        }

        private static void LMenu(string id, string key, Func<string> title, Action<Card5VM> facts)
        {
            if (string.IsNullOrEmpty(id)) return;
            _ledgerMenus.Add(id);
            _menus[id] = delegate { return MenuSpec622(id, key, title, facts); };
        }

        internal static Spec MenuSpec622(string id, string key, Func<string> title, Action<Card5VM> facts)
        {
            string t = null;
            try { t = title != null ? title() : null; } catch { t = null; }
            return new Spec
            {
                Key = KeyPrefix + key, Title = string.IsNullOrEmpty(t) ? "Here" : t, Menu = id, Ledger = true,
                Fill = delegate (Card5VM vm, Spec s)
                {
                    if (facts != null) { try { facts(vm); } catch (Exception e) { Stumble("Fakty " + id, e); } }
                    MenuOptions(vm, s, id);
                    // 299r5 (R4-74: tablica bez ogloszen, zajazd bez noclegu, 'A hostile act' bez akcji, dom we wsi - sama 'Your company'): karta bez wyborow
                    // dostaje pusty stan slowami gracza (co tu jest i kiedy wrocic), nie sama tabelke
                    try
                    {
                        if (CardDress299.On && vm.ChoiceCount == 0 && vm.ItemCount == 0)   // recenzja r5: wylacznik B cofa tez puste stany
                        {
                            string e = EmptyState622(key);
                            string b = (vm.BodyTextValue ?? "").Trim();
                            vm.BodyTextValue = b.Length >= 3 ? b + "\n\n" + e : e;
                        }
                    }
                    catch (Exception e) { Stumble("Pusty stan " + id, e); }
                }
            };
        }

        /// <summary>Recenzja r5 pkt 2 (tytul 'Your house in your village', gdy MenuName == null): wioska otwartego menu, inaczej wioska domu
        /// (SideVillageFief.Name), inaczej sam 'Your house'. Poza B jak dotad.</summary>
        private static string HomeTitle622()
        {
            if (!CardDress299.On) return "Your house in " + (SideVillageFief.MenuName ?? "your village");
            string n = null;
            try { n = SideVillageFief.MenuName; if (string.IsNullOrEmpty(n)) n = SideVillageFief.Name; } catch { n = null; }
            return string.IsNullOrEmpty(n) ? "Your house" : "Your house in " + n;
        }

        /// <summary>299r5 (R4-74): napis pustego stanu karty nad menu bez zadnej opcji (poza wyjsciem).</summary>
        private static string EmptyState622(string key)
        {
            switch (key)
            {
                case "tablica":
                case "tablica-kartka": return "No notices today. New ones go up as word of bandits, bounties and work comes in - look again in a day or two.";
                case "zajazd": return "The innkeeper has no bed or table to offer you just now. Come back later in the day.";
                case "karczma": return "The inn has nothing to offer you just now. Come back later in the day.";
                // recenzja r5 pkt 2: bez zgadywania przyczyny - w grze zablokowane akcje stoja jako wylaczone wiersze z powodem w dymku (RaidCondition,
                // TributeCondition); karta bez wierszy = brak rekordu wioski (np. zdjecie autotestu) - napis neutralny
                case "wioska-wrogo": return "Nothing can be done here by force right now.";
                case "dom-wioska": return "Your house stands quiet. Nothing in it needs you today.";
                case "wioska-poboczna": return "The villagers have nothing for you today.";
                case "wioska-wlasna": return "Your village is quiet today. Nothing needs your word.";
                default: return "Nothing more to do here right now.";
            }
        }

        // ------------------------------------------------------------ fakty kart nad menu (tylko odczyt; liczone przy otwarciu i po przycisku)

        private static string At()
        {
            try { var st = Settlement.CurrentSettlement; return st != null && st.Name != null ? " of " + st.Name : ""; } catch { return ""; }
        }

        private static void PartyFacts(Card5VM vm)
        {
            var mp = MobileParty.MainParty;
            if (mp == null) return;
            try
            {
                int all = mp.MemberRoster.TotalManCount, hurt = mp.MemberRoster.TotalWounded;
                Fact(vm, "Your party", N(all) + (hurt > 0 ? " (" + N(hurt) + " wounded)" : ""), Card5RowVM.Plain, "Men in your party, you among them.");
            }
            catch { }
            try
            {
                int days = mp.GetNumDaysForFoodToLast();
                Fact(vm, "Food", days >= 999 ? "plenty" : N(days) + (days == 1 ? " day" : " days"), days < 3 ? Card5RowVM.Loss : Card5RowVM.Plain);
            }
            catch { }
            Fact(vm, "Your purse", Gold(PlayerGold()));
        }

        private static void InnFacts(Card5VM vm)
        {
            Head(vm, "At the inn");
            try { int c = TownInns.VisitCost(); if (c > 0) Fact(vm, "A night in the common room", Gold(c), Card5RowVM.Plain, "For your whole party, as the innkeeper reckons it now."); } catch { }
            PartyFacts(vm);
        }

        private static RoadsideInns.Inn RoadInn() { try { return RoadsideInns.CurrentOrNear(); } catch { return null; } }

        private static void RoadInnFacts(Card5VM vm)
        {
            Head(vm, "At the roadside inn");
            var inn = RoadInn();
            try { if (inn != null && inn.Village != null) Fact(vm, "Nearest village", inn.Village.Name != null ? inn.Village.Name.ToString() : "-"); } catch { }
            try { int c = TownInns.VisitCost(); if (c > 0) Fact(vm, "A night in the common room", Gold(c), Card5RowVM.Plain, "For your whole party, as the innkeeper reckons it now."); } catch { }
            PartyFacts(vm);
        }

        private static void BoardFacts(Card5VM vm)
        {
            Head(vm, "Your company");
            PartyFacts(vm);
        }

        private static string SideName()
        {
            try { var r = SideVillageVisit.Rec(SideVillageVisit.CurrentUid622); if (r != null && !string.IsNullOrEmpty(r.Name)) return r.Name; } catch { }
            return "A side village";
        }

        private static void SideFacts(Card5VM vm)
        {
            Head(vm, "Your company");
            PartyFacts(vm);
            try { int c = TownInns.VisitCost(); if (c > 0) Fact(vm, "A night under a roof here", Gold(c), Card5RowVM.Plain, "For your whole party, as the villagers reckon it now."); } catch { }
        }

        private static void HostileFacts(Card5VM vm)
        {
            Head(vm, "Your company");
            PartyFacts(vm);
            Fact(vm, "What it costs", "the villagers' goodwill", Card5RowVM.Loss, "Raiding or squeezing tribute out of a village angers its lord and its folk, as the menu says.");
        }

        private static void OwnVillageFacts(Card5VM vm)
        {
            Head(vm, "Your company");
            PartyFacts(vm);
        }

        private static void QohorFacts(Card5VM vm)
        {
            Head(vm, "Your company");
            PartyFacts(vm);
        }

        private static void HideoutFacts(Card5VM vm)
        {
            Head(vm, "The search");
            var s = Settings.Current;
            int men = 1;
            try { men = Math.Max(1, MobileParty.MainParty.MemberRoster.TotalManCount); } catch { }
            float solo = Math.Max(2f, s != null ? s.HideoutSearchSoloHours : 24f);
            float perMan = Math.Max(0f, s != null ? s.HideoutSearchPerManHours : 0.5f);
            float min = Math.Max(0.5f, s != null ? s.HideoutSearchMinHours : 2f);
            float hrs = Math.Max(min, solo - perMan * (men - 1));   // ten sam rachunek co HideoutPurge.SearchInit (tylko odczyt)
            Fact(vm, "Hands to search", N(men));
            Fact(vm, "A search takes about", hrs.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " hours", Card5RowVM.Plain,
                 "Alone you turn every bedroll yourself; each man shortens it, down to a short search with a large band.");
            Fact(vm, "While you search", "bands nearby may come back", Card5RowVM.Loss, "Plundering their den draws the bands around to win it back.");
            Fact(vm, "Your purse", Gold(PlayerGold()));
        }

        private static void RcHomeFacts(Card5VM vm)
        {
            Head(vm, "Your house");
            var st = Settlement.CurrentSettlement;
            try
            {
                var t = Type.GetType("RealisticCaptivity.Homes, RealisticCaptivity");
                if (t != null && st != null)
                {
                    const BindingFlags F = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
                    var vault = t.GetField("Vault", F) != null ? t.GetField("Vault", F).GetValue(null) as IDictionary<string, int> : null;
                    var stash = t.GetField("Stash", F) != null ? t.GetField("Stash", F).GetValue(null) as IDictionary<string, ItemRoster> : null;
                    int gold;
                    if (vault != null && vault.TryGetValue(st.StringId, out gold)) Fact(vm, "In the strongbox", Gold(gold), gold > 0 ? Card5RowVM.Gain : Card5RowVM.Plain);
                    ItemRoster chest;
                    if (stash != null && stash.TryGetValue(st.StringId, out chest) && chest != null)
                    {
                        int kinds = 0, pieces = 0;
                        for (int i = 0; i < chest.Count; i++) { int a = chest.GetElementNumber(i); if (a > 0) { kinds++; pieces += a; } }
                        Fact(vm, "In the family chest", pieces == 0 ? "nothing" : N(pieces) + (pieces == 1 ? " piece" : " pieces") + " (" + N(kinds) + (kinds == 1 ? " kind" : " kinds") + ")");
                    }
                }
            }
            catch (Exception e) { Stumble("RcHomeFacts", e); }
            Fact(vm, "Your purse", Gold(PlayerGold()));
        }

        // ------------------------------------------------------------ karty stron (plotki, przeglad wioski)

        internal sealed class PageSt
        {
            public string Title, NextText, DoneText;
            public List<string> Pages;
            public int I;
            public Action<int> Go;
            public Action Stop;
        }

        private static bool _pagePhoto;
        private static string _pagePhotoErr;

        /// <summary>Strona i na karcie (klucz LedgerCards622): karta tej strony juz otwarta - nowa strona w tej samej karcie; inaczej karta w nastepnej klatce
        /// (nie wejdzie - fallback: dawne okienko tej strony). go(k) - przejscie na strone k (wolajacy wola swoje ShowPage - lektor itd.); stop - "Close"/Esc i karta
        /// zamknieta inaczej niz przyciskiem. false - klucz NIE (wolajacy pokazuje dawne okienko sam).</summary>
        internal static bool PageCard622(string key, string title, List<string> pages, int i, Action<int> go, Action stop, Action fallback, bool pause,
                                         string nextText = "Next", string doneText = "Close")
        {
            if (pages == null || pages.Count == 0) return false;
            if (!_pagePhoto && !LedgerOn) return false;
            var st = new PageSt { Title = title ?? "", Pages = pages, I = Math.Max(0, Math.Min(pages.Count - 1, i)), Go = go, Stop = stop, NextText = nextText ?? "Next", DoneText = doneText ?? "Close" };
            string k = KeyPrefix + key;
            if (_pagePhoto)
            {
                var ps = new Spec { Key = k, Title = st.Title, Ledger = true, Sel = st, Fill = FillPage, Photo = true };
                _pagePhotoErr = NotReady(false) ?? Open(ps);
                return true;
            }
            if (IsMine && _open.Key == k && !_open.Photo)
            {
                _open.Sel = st; _open.Title = st.Title;
                _refresh = true;
                return true;
            }
            Request(new Spec { Key = k, Title = st.Title, Ledger = true, Pause = pause, Sel = st, Fill = FillPage, Fallback = fallback, OnGone = stop });
            return true;
        }

        private static void FillPage(Card5VM vm, Spec s)
        {
            var st = s.Sel as PageSt;
            if (st == null) return;
            vm.TitleText = st.Title;
            vm.BodyTextValue = st.Pages[st.I] ?? "";
            var spec = s;
            bool more = st.I + 1 < st.Pages.Count;
            if (st.I > 0)
            {
                int k = st.I - 1;
                vm.AddButton(new Card5ButtonVM("Previous", delegate { Run(spec, delegate { if (st.Go != null) st.Go(k); }); }, false));
            }
            if (more)
            {
                int k = st.I + 1;
                vm.AddButton(new Card5ButtonVM(st.NextText, delegate { Run(spec, delegate { if (st.Go != null) st.Go(k); }); }, false), true, false);
            }
            CloseButton(vm, s, st.DoneText, st.Stop, true, !more);
        }

        // ------------------------------------------------------------ ksiega wsi spladrowanej

        internal static readonly string[] VillageTabs = { "Estates", "People", "After the raid" };

        /// <summary>Opcja "Estates and livelihood" / "People of this land" w menu village_looted (klucz LedgerCards622): karta ksiegi wsi z zakladka tab w nastepnej
        /// klatce (nie wejdzie - fallback: dawne okno). false - nie ta sytuacja (klucz NIE, nie wies, nie menu village_looted) - wolajacy pokazuje dawne okno.</summary>
        internal static bool VillageLedger622(Settlement st, int tab, Action fallback)
        {
            try
            {
                if (!LedgerOn || st == null || !st.IsVillage) return false;
                if (!string.Equals(CurrentMenu(), "village_looted", StringComparison.Ordinal)) return false;
                var s = VillageLedgerSpec(st, tab);
                s.Fallback = fallback;
                s.Pause = true;
                Request(s);
                return true;
            }
            catch (Exception e) { Stumble("VillageLedger622", e); return false; }
        }

        private static Spec VillageLedgerSpec(Settlement st, int tab)
        {
            return new Spec
            {
                Key = KeyPrefix + "ksiega-wsi", Title = "The ledger of " + (st.Name != null ? st.Name.ToString() : "the village"), Ledger = true,
                Tabs = new List<string>(VillageTabs), Tab = tab, Sel = st, Fill = FillVillageLedger
            };
        }

        private static void FillVillageLedger(Card5VM vm, Spec s)
        {
            var st = s.Sel as Settlement;
            if (st == null) return;
            switch (s.Tab)
            {
                case 0:
                    {
                        string title, text;
                        var list = new List<InquiryElement>(16);
                        bool ok = DailyLife.EstatesBuild(st, out title, out text, list);
                        var sb = new StringBuilder((text ?? "").Replace("\nHover over a row for more.", "").Replace("Hover over a row for more.", "").TrimEnd());
                        if (ok)
                            foreach (var el in list)
                            {
                                if (el == null) continue;
                                sb.Append("\n\n").Append(el.Title ?? "");
                                if (!string.IsNullOrEmpty(el.Hint)) foreach (var l in el.Hint.Split('\n')) if (l.Trim().Length > 0) sb.Append("\n      ").Append(l.Trim());
                            }
                        vm.BodyTextValue = sb.ToString();
                        break;
                    }
                case 1:
                    {
                        string title;
                        vm.BodyTextValue = PeopleMenu.Body(st, out title) ?? "";
                        break;
                    }
                default:
                    RaidFacts(vm, st);
                    break;
            }
            CloseButton(vm, s, "Close", null, true, true);
        }

        private static void RaidFacts(Card5VM vm, Settlement st)
        {
            var v = st.Village;
            Head(vm, "The village now");
            if (v != null)
            {
                string state = v.VillageState == Village.VillageStates.Looted ? "looted" : v.VillageState == Village.VillageStates.BeingRaided ? "being raided" : "standing";
                Fact(vm, "State", state, v.VillageState == Village.VillageStates.Normal ? Card5RowVM.Plain : Card5RowVM.Loss,
                     "A looted village yields nothing to its lord or the market until it is rebuilt.");
                try { Fact(vm, "Hearths", N((long)Math.Round(v.Hearth))); } catch { }
            }
            try
            {
                float hp = st.SettlementHitPoints;
                Fact(vm, "Rebuilt so far", ((int)Math.Round(hp * 100f)).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%", hp >= 0.999f ? Card5RowVM.Gain : Card5RowVM.Loss,
                     "When the fields and barns are whole again the village works as before.");
            }
            catch { }
            try
            {
                var la = st.LastAttackerParty;
                if (la != null && la.Name != null) Fact(vm, "Last raided by", la.Name.ToString() + (la.MapFaction != null && la.MapFaction.Name != null ? " (" + Card5Deal.Nm(la.MapFaction) + ")" : ""));
            }
            catch { }
            try { if (st.OwnerClan != null && st.OwnerClan.Name != null) Fact(vm, "Its lord", Card5Deal.ClanTitle(st.OwnerClan)); } catch { }
            string war = null;
            try { war = DailyLife.RaidText622(st); } catch (Exception e) { Stumble("RaidText622", e); }
            string menu = null;
            try
            {
                var c = Campaign.Current;
                var mc = c != null ? c.CurrentMenuContext : null;
                if (mc != null && mc.GameMenu != null && mc.GameMenu.StringId == "village_looted" && c.GameMenuManager != null)
                {
                    var t = c.GameMenuManager.GetMenuText(mc);
                    menu = Clean(t != null ? t.ToString() : "");
                }
            }
            catch { }
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(menu)) sb.Append(menu);
            if (!string.IsNullOrEmpty(war)) { if (sb.Length > 0) sb.Append("\n\n"); sb.Append(war); }
            if (sb.Length == 0) sb.Append("The book of the estates has no more about this raid yet.");
            vm.BodyTextValue = sb.ToString();
        }

        // ------------------------------------------------------------ zdjecia autotestu (ShopCards622.Photo - PhotoNames po 9 kartach 622c)

        private static string LedgerPhotoAt(string name)
        {
            if (!LedgerOn) return "klucz LedgerCards622 NIE";
            EnsureMenus();
            Spec s = null;
            string why = null;
            switch (name)
            {
                case "karczma": s = PhotoMenu("arm_inn"); break;
                case "zajazd": s = PhotoMenu("arm_roadinn"); break;
                case "tablica": s = PhotoMenu("arm_board"); break;
                case "wioska-poboczna": s = PhotoMenu(SideVillageVisit.Menu); break;
                case "wioska-wrogo": s = PhotoMenu(SideVillageVisit.HostileMenu); break;
                case "wioska-wlasna": s = PhotoMenu(SideVillageFief.Menu); break;
                case "dom-wioska": s = PhotoMenu(SideVillageHome.HomeMenu); break;
                case "qohor": s = PhotoMenu("arm_qohor_masters"); break;
                case "kryjowka": s = PhotoMenu("arm_hideout_search"); break;
                case "dom-rodzinny": s = PhotoMenu("rc_home"); if (s == null) why = "menu rc_home nie istnieje (RealisticCaptivity nie wczytany)"; break;
                case "plotki":
                    {
                        why = NotReady(false);
                        if (why != null) return why;
                        var pages = Rumours.PhotoPages622();
                        if (pages == null || pages.Count == 0) return "plotki wylaczone albo brak stron";
                        return PagePhoto(delegate { PageCard622("plotki", "Gossip by the hearth" + (pages.Count > 1 ? " (1/" + pages.Count + ")" : ""), pages, 0, null, null, null, false, "Hear more", "Enough talk"); });
                    }
                case "wioska-przeglad":
                    {
                        if (!SideVillageFief.HasFief) return "gracz nie ma wlasnej wioski pobocznej";
                        why = NotReady(false);
                        if (why != null) return why;
                        return PagePhoto(SideVillageFief.LookPhoto622);
                    }
                case "ksiega-wsi":
                    {
                        var v = NearestVillage();
                        if (v == null) return "brak wsi na mapie";
                        s = VillageLedgerSpec(v, 2);   // zakladka After the raid - pozostale to dawne okna (sprawdzone w 622a)
                        break;
                    }
                case "okup-turnieju":
                    return "okup broni GrandTourney - karta decyzji tylko po prawdziwym pojedynku (bez zmyslonej oferty w zdjeciu)";
                default: return "nieznana karta";
            }
            if (why != null) return why;
            if (s == null) return "brak karty";
            s.Photo = true; s.Menu = null; s.Pause = false; s.Fallback = null; s.OnGone = null;
            why = NotReady(false);
            if (why != null) return why;
            return Open(s);
        }

        private static Spec PhotoMenu(string id)
        {
            Func<Spec> make;
            if (id == null || !_menus.TryGetValue(id, out make)) return null;
            try
            {
                var gm = Campaign.Current != null ? Campaign.Current.GameMenuManager : null;
                if (gm == null || gm.GetGameMenu(id) == null) return null;
            }
            catch { return null; }
            return make();
        }

        private static string PagePhoto(Action open)
        {
            _pagePhoto = true; _pagePhotoErr = "karta strony nie otwarta";
            try { open(); }
            catch (Exception e) { Stumble("PagePhoto", e); _pagePhotoErr = "wyjatek " + e.GetType().Name; }
            finally { _pagePhoto = false; }
            return _pagePhotoErr;
        }

        private static Settlement NearestVillage()
        {
            var mp = MobileParty.MainParty;
            if (mp == null) return null;
            Settlement best = null, looted = null;
            float bd = float.MaxValue, ld = float.MaxValue;
            try
            {
                var at = mp.GetPosition2D;
                foreach (var st in Settlement.All)
                {
                    if (st == null || !st.IsVillage || st.Village == null) continue;
                    float d = st.GetPosition2D.DistanceSquared(at);
                    if (d < bd) { bd = d; best = st; }
                    if (st.Village.VillageState == Village.VillageStates.Looted && d < ld) { ld = d; looted = st; }
                }
            }
            catch { }
            return looted ?? best;
        }
    }
}
