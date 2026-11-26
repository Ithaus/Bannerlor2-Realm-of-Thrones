using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 622c - KARTY SKLEPOW I KSIAG (katalog docs/WIDOKI-STYL5-KATALOG.md, partia 3 "Shop and ledger cards", czesc 1). Klucz MCM ShopCards622 (domyslnie TAK).
    /// Wspolna karta Card5 (ten sam pergamin, herb, Enter/Esc, zamykanie przy zmianie ekranu/menu/misji) - zadnej drugiej ramki ani otwieracza. Dwa rodzaje:
    ///  1. KARTA NAD MENU SKLEPU (wozownia arm_cartwright, rzad markietanow arm_camp_sutlers, kuznia armoury_forge, warsztat naprawczy armoury_mend, Bank
    ///     arm_iron_bank): gdy gracz stoi w takim menu, karta otwiera sie sama w klatce aplikacji (po chwili spokoju - zadnego okienka, rozmowy, innej karty,
    ///     zmiany menu w toku). Fakty sklepu u gory (wozy, udzwig, uprzaz...), pod nimi KAZDA opcja tego menu jako wiersz wyboru - ten sam napis, ta sama szarosc
    ///     z powodem (warunek opcji gry liczony przy otwarciu i po kazdym przycisku), klik = opcja menu ta sama droga co klik w menu (Card5Ask.RunMenuOption:
    ///     to samo menu, warunek spelniony, MenuContext.InvokeConsequence). Opcja wyjscia menu = przycisk "Leave" (Esc - jak Esc w menu gry). Karta zamknieta
    ///     przyciskiem/Esc nie wraca, dopoki gracz nie wyjdzie z tego menu (menu gry zostaje jak dotad - zapas). Opcja otwiera ekran (handel, kuznia) albo
    ///     okienko - karta ustepuje i wraca po nim. Bank ma zamiast opcji ksiege (pkt 2).
    ///  2. KARTA NA ZADANIE (Request): ksiega pozyczek (Bank, rada miasta / ludzie zamku: zakladki Borrow / Repay, kwota - Less / More i A quarter / Half / All,
    ///     odsetki, termin, dlug teraz i po), dlugi rady miasta (sama ksiega), przesluchanie jencow, ksiega musztry. Otwarcie w nastepnej klatce aplikacji;
    ///     nie da sie (klucz NIE, autotest odpowiada okienkom, inne okno, brak prefabu...) - dawne okienko (Fallback) dokladnie jak dotad.
    /// Liczby karta liczy przy otwarciu i po przycisku (nowa tresc w nastepnej klatce), nigdy co klatke. Zadnego SwitchToMenu/ExitToLast z karty poza tym, co robila
    /// dawna opcja / dawne okienko (ta sama droga). Okienko gry na ekranie przy otwartej karcie - karta ustepuje (Yield). Linie "Karty sklepow i ksiag (622c): ...".
    /// </summary>
    internal static partial class ShopCards622
    {
        internal const string P = "Karty sklepow i ksiag (622c): ";
        internal const string KeyPrefix = "sklep-";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static bool On { get { var s = Settings.Current; return s != null && s.ShopCards622; } }

        /// <summary>Definicja karty: Fill buduje tresc (przy otwarciu i po przycisku).</summary>
        internal sealed class Spec
        {
            public string Key, Title, Subtitle;
            public Action<Card5VM, Spec> Fill;
            public Action Fallback;          // dawne okienko, gdy karta nie wejdzie (null - nic: menu zostaje)
            public bool Pause;               // pauza jak dawne okienko (ShowInquiry(..., true))
            public string Menu;              // karta nad menu (id menu) - null: karta na zadanie
            public bool Photo;               // zdjecie autotestu - przyciski bez akcji
            public List<string> Tabs;
            public int Tab;
            public long[] Amount = { -1, -1 };   // ksiega: kwota zakladki (-1 = domyslna)
            public string Note;              // ksiega/przesluchanie: wynik ostatniego przycisku (tekst nad faktami)
            public object Sel;               // wybrany wiersz (jeniec, kompania)
            public bool Ledger;              // 622d: karta pod kluczem LedgerCards622 (inaczej ShopCards622)
            public Action OnGone;            // 622d: karta zamknieta nie przyciskiem (zmiana menu, ekranu, ustapienie) - np. lektor plotek milknie
            public TaleWorlds.CampaignSystem.Settlements.Settlement CrestPlace;   // 299r4 (R3-69): herb tej osady w kartuszu (rada miasta, pozyczka)
        }

        internal static bool KeyOn(Spec s) { return s != null && (s.Ledger ? LedgerOn : On); }

        private static readonly Dictionary<string, Func<Spec>> _menus = new Dictionary<string, Func<Spec>>();
        private static Spec _want, _open;
        private static Card5VM _vm;
        private static int _wantAt, _frameSeen = Environment.TickCount - 100000, _menuSince, _quietUntil;
        private static string _lastMenu, _dismissed;
        private static bool _refresh, _yielding, _paused;
        private static readonly object PauseToken = new object();
        private static int _opens, _fallbacks, _yields, _stumbles;
        private static readonly HashSet<string> _failedMenu = new HashSet<string>();

        internal static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 12) Log.Error("ShopCards622." + where + " (potkniecie " + _stumbles + ")", e);
        }

        private static bool Say(int n) { return n <= 20 || n % 50 == 0; }

        internal static bool IsMine { get { return _open != null && Card5.IsOpen && Card5.Key != null && Card5.Key.StartsWith(KeyPrefix, StringComparison.Ordinal); } }

        // ------------------------------------------------------------ rejestr menu i zadania

        private static void EnsureMenus()
        {
            if (_menus.Count > 0) return;
            _menus["arm_cartwright"] = CartSpec;
            _menus["arm_camp_sutlers"] = SutlerSpec;
            _menus["armoury_forge"] = ForgeSpec;
            _menus["armoury_mend"] = MendSpec;
            _menus["arm_iron_bank"] = delegate { return IronBank.LedgerSpec622(0); };
            EnsureLedgerMenus();   // 622d
        }

        /// <summary>Karta na zadanie (z konsekwencji opcji menu albo z dawnego okna): otwarcie w nastepnej klatce aplikacji; klucz NIE / takt kart nie biegnie -
        /// Fallback od razu (dawne okienko).</summary>
        internal static void Request(Spec s)
        {
            if (s == null) return;
            if (!KeyOn(s) || unchecked(Environment.TickCount - _frameSeen) > 2000 || LogGateBusy())
            {
                if (s.Fallback != null) { try { s.Fallback(); } catch (Exception e) { Stumble("Fallback " + s.Key, e); } }
                return;
            }
            if (_want != null && !ReferenceEquals(_want, s))   // recenzja 622: wczesniejsze zadanie nie ginie bez sladu
            {
                var old = _want;
                if (string.Equals(old.Key, s.Key, StringComparison.Ordinal)) Log.Info(P + "zadanie karty " + s.Key + " powtorzone przed otwarciem - jedna karta.");
                else
                {
                    Log.Info(P + "zadanie karty " + old.Key + " wyparte przez " + s.Key + " przed otwarciem - dla " + old.Key + " dawne okienko.");
                    if (old.Fallback != null) { try { old.Fallback(); } catch (Exception e) { Stumble("Fallback " + old.Key, e); } }
                }
            }
            _want = s; _wantAt = Environment.TickCount;
        }

        private static bool LogGateBusy() { int m = LogGate.Mode; return m == 1 || m == 2; }

        /// <summary>Tresc karty od nowa w nastepnej klatce (po przycisku - lista, w ktorej kliknieto, nie znika w trakcie klikniecia).</summary>
        internal static void RefreshSoon() { _refresh = true; }

        internal static void Run(Spec s, Action a)
        {
            if (s == null || s.Photo || a == null) return;
            try { a(); } catch (Exception e) { Stumble("Akcja " + s.Key, e); }
            _refresh = true;
        }

        // ------------------------------------------------------------ takt (SubModuleMain - co klatke, po Card5Ask.AppTick)

        internal static void AppTick()
        {
            _frameSeen = Environment.TickCount;
            try { Tick(); }
            catch (Exception e) { Stumble("Tick", e); _want = null; }
        }

        private static void Tick()
        {
            if (_paused && !IsMine) PauseSet(false);
            if (_open != null && !Card5.IsOpen) Closed("karta zamknieta poza karta sklepu");   // bezpiecznik
            if (IsMine)
            {
                if (_open.Photo) return;
                bool game = false;
                try { game = InformationManager.IsAnyInquiryActive(); } catch { }
                if (game) { Yield("okienko gry na ekranie"); return; }
                if (_want != null) { Yield("nastepna karta " + _want.Key); return; }   // np. ksiega z opcji menu, gdy karta nad menu stoi
                if (_refresh)
                {
                    _refresh = false;
                    Build(_vm, _open);
                }
                return;
            }
            _refresh = false;
            string menu = CurrentMenu();
            if (!string.Equals(menu, _lastMenu, StringComparison.Ordinal))
            {
                _lastMenu = menu; _menuSince = Environment.TickCount;
                if (_dismissed != null && !string.Equals(_dismissed, menu, StringComparison.Ordinal)) _dismissed = null;
            }
            if (_want != null)
            {
                var w = _want;
                if (Campaign.Current == null) { _want = null; return; }
                if ((Card5Ask.AnyActive() || MenuPending()) && unchecked(Environment.TickCount - _wantAt) < 1500) return;
                _want = null;
                string why = NotReady(false) ?? Open(w);
                if (why != null)
                {
                    _fallbacks++;
                    if (Say(_fallbacks)) Log.Info(P + "karta " + w.Key + " nie weszla (" + why + ") - dawne okienko (razem " + _fallbacks + ").");
                    if (w.Fallback != null) { try { w.Fallback(); } catch (Exception e) { Stumble("Fallback " + w.Key, e); } }
                }
                return;
            }
            // karta nad menu sklepu
            if (menu == null || LogGateBusy()) return;
            EnsureMenus();
            Func<Spec> make;
            if (!_menus.TryGetValue(menu, out make) || string.Equals(_dismissed, menu, StringComparison.Ordinal)) return;
            if (!(_ledgerMenus.Contains(menu) ? LedgerOn : On)) return;   // 622d: menu kart karczmy/wiosek pod kluczem LedgerCards622
            if (unchecked(Environment.TickCount - _menuSince) < 250 || unchecked(Environment.TickCount - _quietUntil) < 0) return;
            if (NotReady(true) != null) return;
            Spec spec = null;
            try { spec = make(); } catch (Exception e) { Stumble("Spec " + menu, e); }
            string err = spec == null ? "brak karty" : Open(spec);
            if (err != null)
            {
                _dismissed = menu;   // nie probujemy co klatke - menu gry jak dotad
                if (_failedMenu.Add(menu + "|" + err)) Log.Info(P + "karta nad menu " + menu + " nie weszla (" + err + ") - menu gry jak dotad.");
            }
        }

        internal static string CurrentMenu()
        {
            try
            {
                var c = Campaign.Current;
                var mc = c != null ? c.CurrentMenuContext : null;
                return mc != null && mc.GameMenu != null ? mc.GameMenu.StringId : null;
            }
            catch { return null; }
        }

        private static bool MenuPending()
        {
            try { var c = Campaign.Current; return c != null && c.GameMenuManager != null && !string.IsNullOrEmpty(c.GameMenuManager.NextGameMenuId); }
            catch { return false; }
        }

        /// <summary>Karta tylko na mapie kampanii (takze z menu nad mapa): stan mapy, MapScreen, bez misji, rozmowy, okienka, innej karty i okien 618/619.</summary>
        private static string NotReady(bool menuCard)
        {
            var c = Campaign.Current;
            if (c == null) return "brak kampanii";
            var gsm = GameStateManager.Current;
            if (gsm == null || !(gsm.ActiveState is MapState)) return "nie stan mapy";
            if (Mission.Current != null) return "misja";
            var top = ScreenManager.TopScreen;
            if (top == null || !(top is SandBox.View.Map.MapScreen)) return "na wierzchu nie mapa (" + (top != null ? top.GetType().Name : "-") + ")";
            var cm = c.ConversationManager;
            if (cm != null && (cm.IsConversationInProgress || cm.IsConversationFlowActive)) return "rozmowa";
            if (Card5.IsOpen) return "inna karta otwarta (" + Card5.Key + ")";
            if (Card5Ask.AnyActive()) return "okienko na ekranie";
            if (SpoilsWindow.Busy) return "okno lupu";
            if (StewardReport618.IsOpen) return "okno raportu 618";
            if (menuCard && MenuPending()) return "menu w zmianie";
            return null;
        }

        // ------------------------------------------------------------ otwarcie, budowa, zamkniecie

        private static string Open(Spec s)
        {
            Card5VM vm = null;
            try
            {
                string date = "";
                try { date = CampMenuCard619.DateText(); } catch { }
                vm = new Card5VM(s.Title ?? "", s.Subtitle ?? date);
                vm.CrestPlace = s.CrestPlace;   // 299r4 (R3-69)
                if (s.Tabs != null && s.Tabs.Count > 0)
                {
                    var spec = s;
                    vm.OnTab = delegate (Card5VM v, int i) { spec.Tab = i; spec.Note = null; Build(v, spec); };
                    vm.SetTabs(s.Tabs, Math.Max(0, Math.Min(s.Tabs.Count - 1, s.Tab)));
                }
                if (!Build(vm, s)) { try { vm.OnFinalize(); } catch { } return "blad budowy karty"; }
                _open = s; _vm = vm; _refresh = false;
                string err = Card5.Open(vm, null, s.Key, Closed);
                if (err != null)
                {
                    _open = null; _vm = null;
                    try { vm.OnFinalize(); } catch { }
                    return err;
                }
                if (s.Pause && !s.Photo) PauseSet(true);
                _opens++;
                if (Say(_opens) || s.Photo)
                    Log.Info(P + "karta " + s.Key + " otwarta" + (s.Menu != null ? " nad menu " + s.Menu : "") + (s.Photo ? " (zdjecie autotestu)" : "")
                             + " | wierszy wyboru " + vm.ChoiceCount + ", faktow/wierszy listy " + vm.ItemCount + ", otwarc w sesji " + _opens + ".");
                return null;
            }
            catch (Exception e)
            {
                Stumble("Open " + s.Key, e);
                if (ReferenceEquals(_vm, vm)) { _open = null; _vm = null; }
                try { if (vm != null && !Card5.IsOpen) vm.OnFinalize(); } catch { }
                return "wyjatek " + e.GetType().Name;
            }
        }

        private static bool Build(Card5VM vm, Spec s)
        {
            if (vm == null || s == null) return false;
            try
            {
                vm.ClearContent();
                s.Fill(vm, s);
                vm.SyncChoices299();   // recenzja 299r4 pkt 4: w B dwa wybory znowu jako przyciski pasa (karta juz ubrana)
                return true;
            }
            catch (Exception e)
            {
                Stumble("Fill " + s.Key, e);
                try
                {
                    vm.ClearContent();
                    vm.BodyTextValue = "This card cannot be read now. Close it to use the old menu or window (mod settings: Shop And Ledger Cards off).";
                    vm.AddButton(new Card5ButtonVM("Close", null), true, true);
                }
                catch { }
                return false;
            }
        }

        private static void Closed(string why)
        {
            var s = _open;
            _open = null; _vm = null; _refresh = false;
            PauseSet(false);
            _quietUntil = Environment.TickCount + 400;
            if (s == null) return;
            bool byPlayer = why != null && (why.StartsWith("Esc", StringComparison.Ordinal) || why.StartsWith("przycisk", StringComparison.Ordinal) || why.StartsWith("Enter", StringComparison.Ordinal));
            if (s.Menu != null && byPlayer && !_yielding) _dismissed = s.Menu;
            if (s.OnGone != null && !s.Photo && (!byPlayer || _yielding)) { try { s.OnGone(); } catch (Exception e) { Stumble("OnGone " + s.Key, e); } }   // 622d
        }

        /// <summary>Karta ustepuje okienku (nasze 622a w Card5Ask.Tick albo okienko gry): zamknieta bez akcji, wroci po okienku (karta nad menu) - karta na
        /// zadanie wraca, gdy dawna droga zawola ja znowu.</summary>
        internal static bool Yield(string why)
        {
            if (!IsMine || _open.Photo) return false;
            _yields++;
            if (Say(_yields)) Log.Info(P + "karta " + _open.Key + " ustepuje (" + why + "; razem " + _yields + ").");
            _yielding = true;
            try { Card5.Close("ustepuje: " + why); } finally { _yielding = false; }
            return true;
        }

        private static void PauseSet(bool on)
        {
            try
            {
                var gsm = GameStateManager.Current;
                if (on && !_paused && gsm != null) { gsm.RegisterActiveStateDisableRequest(PauseToken); _paused = true; }
                else if (!on && _paused) { _paused = false; if (gsm != null) gsm.UnregisterActiveStateDisableRequest(PauseToken); }
            }
            catch (Exception e) { _paused = false; Stumble("Pause", e); }
        }

        internal static void GameEnd()
        {
            try
            {
                if (IsMine) { _yielding = true; try { Card5.Close("wyjscie z kampanii"); } finally { _yielding = false; } }
                _open = null; _vm = null; _want = null; _refresh = false; _dismissed = null; _lastMenu = null;
                PauseSet(false);
            }
            catch (Exception e) { Stumble("GameEnd", e); }
        }

        // ------------------------------------------------------------ pomocnicze do budowy

        private static readonly Regex Coin = new Regex("<img[^>]*Coin[^>]*>", RegexOptions.IgnoreCase);
        private static readonly Regex Tag = new Regex("<[^>]+>");
        private static readonly Regex Braces = new Regex(@"\{[^}]*\}");

        /// <summary>Napis menu do karty: ikona zlota = " denars", inne znaczniki zdjete.</summary>
        internal static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = Coin.Replace(s, " denars");
            s = Tag.Replace(s, "");
            return s.Replace("  denars", " denars").Trim();
        }

        internal static string Short(string h)
        {
            h = (h ?? "").Trim();
            return h.Length <= 150 && h.IndexOf('\n') < 0 ? h : "";
        }

        internal static string N(long v) { return v.ToString("N0", Inv); }
        internal static string Gold(long v) { return v.ToString("N0", Inv) + " denars"; }
        internal static string Kg(double v) { return Math.Round(v).ToString("N0", Inv) + " kg"; }

        internal static void Head(Card5VM vm, string t) { vm.AddFact(Card5RowVM.Head(t)); }
        internal static void Fact(Card5VM vm, string l, string v, int tone = Card5RowVM.Plain, string hint = null) { vm.AddFact(new Card5RowVM(l, v, tone, hint)); }

        internal static Card5ButtonVM Choice(Card5VM vm, Spec s, string text, Action act, bool enabled = true, string why = null, string detail = null, string tip = null)
        {
            var spec = s;
            var b = new Card5ButtonVM(text, act == null ? (Action)null : delegate { Run(spec, act); }, false, tip ?? detail, enabled, why);
            b.DetailText = Short(enabled ? detail : (why ?? detail));
            vm.AddChoice(b);
            return b;
        }

        /// <summary>Przycisk zamykajacy karte (Esc gdy cancel): akcja po zamknieciu (np. opcja wyjscia menu).</summary>
        internal static Card5ButtonVM CloseButton(Card5VM vm, Spec s, string text, Action after, bool isCancel = true, bool isDefault = false)
        {
            var spec = s;
            var b = new Card5ButtonVM(text, after == null ? (Action)null : delegate { if (!spec.Photo) { try { after(); } catch (Exception e) { Stumble("Zamkniecie " + spec.Key, e); } } }, true);
            vm.AddButton(b, isDefault, isCancel);
            return b;
        }

        internal static long PlayerGold() { try { return Hero.MainHero != null ? Hero.MainHero.Gold : 0; } catch { return 0; } }

        // ------------------------------------------------------------ karta nad menu: opcje menu jako wiersze wyboru

        /// <summary>Kazda widoczna opcja menu (warunek opcji gry - napis, szarosc, podpowiedz) jako wiersz wyboru; opcja wyjscia - przycisk "Leave" (Esc).
        /// Zdjecie (menu nie jest biezace): napisy opcji z definicji menu, wiersze szare z dopiskiem.</summary>
        internal static void MenuOptions(Card5VM vm, Spec s, string menuId)
        {
            var c = Campaign.Current;
            var mc = c != null ? c.CurrentMenuContext : null;
            var gm = c != null ? c.GameMenuManager : null;
            if (gm == null) return;
            if (s.Photo || mc == null || mc.GameMenu == null || mc.GameMenu.StringId != menuId)
            {
                var def = gm.GetGameMenu(menuId);
                if (def == null) return;
                foreach (var o in def.MenuOptions)
                {
                    if (o == null) continue;
                    string t = "";
                    // 623s3 (zdjecia at-623r karta5-sklep-karczma/-zajazd/-tablica/-wioska-poboczna/-wozownia: "arm_inn_q0", "about  denars"): napis tych opcji to
                    // sama zmienna ({=!}{ARM_INN_Q0} itd.), ktora ustawia warunek opcji - w grze menu wola go przed napisem (GetVirtualMenuOptionConditionsHold,
                    // potem GetVirtualMenuOptionText - napisy sa dobre); zdjecie czyta definicje menu bez warunku. Teraz warunek na swiezym MenuCallbackArgs
                    // bez kontekstu menu (jak testy CampInterrogation) - zmienne napisu ustawione, stan menu gry nieruszany; wyjatek w warunku - napis jak dotad
                    // Recenzja 623s3: (a) wynik warunku sie liczy - opcja, ktora gra by schowala (false), nie idzie na zdjecie; (b) opcja powtarzalna
                    // (arm_board_item - wpisy tablicy z MenuContext.GetCurrentRepeatableObject) bez kontekstu menu nie ma czego pokazac - pominieta;
                    // (c) warunki wolane tylko na zdjeciu - w zywej grze przy innym biezacym menu nie odpalaja sie z pustym kontekstem;
                    // napis pusty po zdjeciu zmiennych - wiersz pominiety (nie surowe id).
                    if (o.IsLeave) { CloseButton(vm, s, "Leave", null); continue; }
                    if (o.IsRepeatable) continue;
                    if (s.Photo && o.OnCondition != null)
                    {
                        bool hold = true;
                        try { hold = o.OnCondition(new MenuCallbackArgs((MenuContext)null, o.Text)); } catch { }   // wyjatek (brak kontekstu) - decyduje napis
                        if (!hold) continue;
                    }
                    try { t = Clean(o.Text != null ? o.Text.ToString() : ""); } catch { t = ""; }
                    t = Braces.Replace(t, "").Replace("()", "").Trim();   // zmienne napisu, ktorych warunek nie ustawil
                    if (t.Length == 0) continue;
                    Choice(vm, s, t, null, false);   // 299r1 (kryt-c1 A3): bez dopisku "Shown for the photo" na zdjeciu
                }
                return;
            }
            try { if (string.IsNullOrEmpty(vm.BodyTextValue)) vm.BodyTextValue = Clean(gm.GetMenuText(mc) != null ? gm.GetMenuText(mc).ToString() : ""); } catch { }
            int n = gm.GetVirtualMenuOptionAmount(mc);
            bool leave = false;
            for (int i = 0; i < n; i++)
            {
                GameMenuOption o = null;
                bool hold = false;
                try { hold = gm.GetVirtualMenuOptionConditionsHold(mc, i); o = gm.GetVirtualGameMenuOption(mc, i); } catch (Exception e) { Stumble("Warunek opcji " + menuId + "/" + i, e); }
                if (!hold || o == null) continue;
                string text = "", tip = "";
                bool en = true;
                try { var tt = gm.GetVirtualMenuOptionText(mc, i); text = Clean(tt != null ? tt.ToString() : o.IdString); } catch { text = o.IdString; }
                try { en = gm.GetVirtualMenuOptionIsEnabled(mc, i); } catch { }
                try { var tp = gm.GetVirtualMenuOptionTooltip(mc, i); tip = Clean(tp != null ? tp.ToString() : ""); } catch { }
                string id = o.IdString, mid = menuId;
                if (o.IsLeave && !leave)
                {
                    leave = true;
                    var b = CloseButton(vm, s, string.IsNullOrEmpty(text) ? "Leave" : text, delegate { Card5Ask.RunMenuOption(mid, id); });
                    if (!en) b.SetEnabled(false, tip.Length > 0 ? tip : "Not now.");
                    continue;
                }
                Choice(vm, s, text, delegate { _quietUntil = Environment.TickCount + 400; Card5Ask.RunMenuOption(mid, id); }, en, en ? null : (tip.Length > 0 ? tip : "Not now."), en ? tip : null, tip);
            }
            if (!leave) CloseButton(vm, s, "Close", null);
        }

        // ------------------------------------------------------------ karty nad menu: wozownia, markietani, kuznia, naprawy

        private static Spec CartSpec()
        {
            return new Spec
            {
                Key = KeyPrefix + "wozownia", Title = "The cartwright and saddler", Menu = "arm_cartwright",
                Fill = delegate (Card5VM vm, Spec s) { CampCart.Facts622(vm); MenuOptions(vm, s, "arm_cartwright"); }
            };
        }

        private static Spec SutlerSpec()
        {
            return new Spec
            {
                Key = KeyPrefix + "markietani", Title = "The sutlers' row", Menu = "arm_camp_sutlers",
                Fill = delegate (Card5VM vm, Spec s) { CampSutlers.Facts622(vm); MenuOptions(vm, s, "arm_camp_sutlers"); }
            };
        }

        private static Spec ForgeSpec()
        {
            return new Spec
            {
                Key = KeyPrefix + "kuznia", Title = "The forge", Menu = "armoury_forge",
                Fill = delegate (Card5VM vm, Spec s) { SmithFacts(vm); MenuOptions(vm, s, "armoury_forge"); }
            };
        }

        private static Spec MendSpec()
        {
            return new Spec
            {
                Key = KeyPrefix + "naprawy", Title = "The mending bench", Menu = "armoury_mend",
                Fill = delegate (Card5VM vm, Spec s) { SmithFacts(vm); MenuOptions(vm, s, "armoury_mend"); }
            };
        }

        private static void SmithFacts(Card5VM vm)
        {
            Head(vm, "At the anvil");
            Fact(vm, "Your purse", Gold(PlayerGold()));
            try { var h = Hero.MainHero; if (h != null) Fact(vm, "Your smithing", h.GetSkillValue(DefaultSkills.Crafting).ToString(Inv)); } catch { }
            try
            {
                var st = TaleWorlds.CampaignSystem.Settlements.Settlement.CurrentSettlement;
                if (st != null) Fact(vm, "Town", st.Name != null ? st.Name.ToString() : "-");
            }
            catch { }
        }
    }
}
