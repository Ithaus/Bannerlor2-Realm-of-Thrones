using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 618 - PROTOTYP okna "The steward's account" (Jeff 17.11: "zrob prototyp 4 i 5 w grze"): raport z pobytu w miescie na pergaminie, w dwoch stylach
    /// z makiet - 4 "zwoj z pieczecia" i 5 "karta herbowa" - zeby Jeff zobaczyl na zrzucie z gry, jak to wyglada. Docs: docs/PROJEKT-618-RAPORT.md.
    /// OKNO: wlasna warstwa Gauntlet (wzor SpoilsWindow: GauntletLayer 4500, LoadMovie, fokus, ograniczenia wejscia), prefab GUI/Prefabs/ArmStewardReport618.xml.
    /// Pergamin = tekstura z pliku Images/Raport618/*.png (StoryPictures.Acquire - walidacja bajtow, Texture.CreateFromMemory, sprite "arm_&lt;nazwa&gt;";
    /// zwolnienie po zamknieciu - StoryPictures.Drop, a AppTick obrazkow czeka, dopoki okno otwarte). Tekstury rysuje skrypt tools/raport618/rysuj_raport618.py.
    /// Styl 5: herb rodu gracza (BannerImageIdentifierVM + MaskedTextureWidget z pedzlem Clan.TornBanner) pod drazkiem narysowanym w teksturze; bez herbu -
    /// tekstura z lbem wilka w tarczy.
    /// DANE: PRAWDZIWE - miasto, dni w murach (od wjazdu gracza - CampaignEvents.SettlementEntered; wjazd sprzed wczytania = od wczytania, notka to mowi),
    /// sakiewka przy bramie i teraz (Hero.MainHero.Gold); 299r5 (R4-86): wiersze pobytu z ksiegi StewardReport618.Stay299.cs (handel i zold w miescie).
    /// Bez zapisu w grze - po wczytaniu ksiega liczy od wczytania.
    /// WEJSCIE: menu miasta "Steward's account (prototype)" (klucz MCM ReportPrototype618), styl startowy ReportPrototypeStyle618 (4/5), w oknie przelacznik
    /// Scroll / Heraldic. Esc i Enter zamykaja (w nastepnej klatce - jak okno lupu).
    /// AUTOTEST ZDJEC: DLL autotestu CrashScribe (LogGate 1/2) + plik CrashScribe\armoury-raport618.flag: na mapie, 30 s (czas rzeczywisty) po wczytaniu - okno
    /// w stylu 4, zdjecie, styl 5 z rozwinieta lista broni, zdjecie, zamkniecie. Zdjecia CrashScribe\zdjecia\raport618\raport618-scroll|heraldic-HHmmss.png
    /// (silnik zapisuje BMP mimo rozszerzenia). Linie "Raport (618): ...".
    /// </summary>
    internal static partial class StewardReport618
    {
        internal const string P = "Raport (618): ";
        internal const string FlagName = "armoury-raport618.flag";
        private const string Movie = "ArmStewardReport618";
        private const string Dir = "Raport618";
        private const string OptId = "arm_steward618";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static GauntletLayer _layer;
        private static object _movie;
        private static ScreenBase _screen;
        private static StewardReport618VM _vm;
        private static string _sprite;
        private static string _closeKey;
        private static int _stumbles, _opens;

        // pobyt (bez zapisu - prototyp)
        private static string _stayId;
        private static CampaignTime _stayFrom;
        private static CampaignTime _stayTo;          // Recenzja 618 (6): dzien wyjazdu (OnSettlementLeftEvent); _left = pobyt zamkniety przy bramie
        private static bool _left;
        private static int _stayGoldOut = -1;         // sakiewka przy wyjezdzie
        private static int _style = -1;               // Recenzja 618 (9): styl wybrany przelacznikiem - na sesje, bez zapisu w ustawieniach
        private static int _stayGold = -1;
        private static bool _staySeen;

        internal static bool IsOpen { get { return _layer != null; } }

        private static bool On { get { var s = Settings.Current; return s != null && s.ReportPrototype618; } }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 6) Log.Error("StewardReport618." + where + " (potkniecie " + _stumbles + ")", e);
        }

        // ------------------------------------------------------------ menu miasta i wjazd

        internal static void AddMenus(CampaignGameStarter starter)
        {
            starter.AddGameMenuOption("town", OptId, "{=!}Steward's account",   // 299r5 (R4-86): bez "(prototype)" - ksiega pobytu z prawdziwych danych
                delegate (MenuCallbackArgs a)
                {
                    a.optionLeaveType = GameMenuOption.LeaveType.Manage;
                    if (!On) return false;
                    var st = Settlement.CurrentSettlement;
                    return st != null && st.IsTown;
                },
                delegate (MenuCallbackArgs a)
                {
                    if (OpenCard619("menu miasta")) return;   // 619e: wspolna karta stylu 5 (klucz StewardCard619); nie weszla - dawne okno 618
                    Open(StartStyle(), false, "menu miasta");
                },
                false, -1);
            Log.Info(P + "opcja menu miasta wpieta (klucz Report Prototype " + (On ? "TAK" : "NIE") + ", styl " + (Settings.Current != null ? Settings.Current.ReportPrototypeStyle618 : 4) + ").");
        }

        /// <summary>CampaignEvents.SettlementEntered: wjazd gracza do miasta - dzien i sakiewka przy bramie.</summary>
        internal static void OnEntered(MobileParty p, Settlement st, Hero h)
        {
            try
            {
                if (p == null || !p.IsMainParty || st == null || !st.IsTown) return;
                StayHooks299();   // 299r5 (R4-86): sluchacze ksiegi pobytu (handel, zold) - raz na kampanie
                _stayId = st.StringId;
                _stayFrom = CampaignTime.Now;
                _stayGold = Hero.MainHero != null ? Hero.MainHero.Gold : 0;
                _staySeen = true;
                _left = false; _stayGoldOut = -1;
                StayReset299(st.Name != null ? st.Name.ToString() : st.StringId);
            }
            catch (Exception e) { Stumble("OnEntered", e); }
        }

        /// <summary>CampaignEvents.OnSettlementLeftEvent (Recenzja 618, uwaga 6): wyjazd gracza z miasta pobytu - dzien i sakiewka przy wyjezdzie;
        /// okno otwarte potem na mapie pokazuje zamkniety pobyt (dni do wyjazdu, nie do dzis).</summary>
        internal static void OnLeft(MobileParty p, Settlement st)
        {
            try
            {
                if (p == null || !p.IsMainParty || st == null || !st.IsTown || _stayId != st.StringId || _left) return;
                _stayTo = CampaignTime.Now;
                _stayGoldOut = Hero.MainHero != null ? Hero.MainHero.Gold : 0;
                _left = true;
                StayArchive299(_stayGold, _stayGoldOut, Math.Max(1, (int)Math.Ceiling((_stayTo - _stayFrom).ToDays - 1e-6)));   // 299r5 (R4-86): "Earlier stays"
            }
            catch (Exception e) { Stumble("OnLeft", e); }
        }

        // ------------------------------------------------------------ dane okna

        internal sealed class Data
        {
            public string Town, From, To, Note;
            public int Days, Gate, Now;
            public bool Seen, InTown;
        }

        private static Data Collect()
        {
            var d = new Data();
            StayHooks299();   // 299r5 (R4-86): gracz stal w miescie przy wczytaniu - sluchacze od teraz
            var st = Settlement.CurrentSettlement;
            var mp = MobileParty.MainParty;
            if (st == null && mp != null) st = mp.LastVisitedSettlement;
            d.InTown = Settlement.CurrentSettlement != null && Settlement.CurrentSettlement.IsTown;
            d.Town = st != null && st.Name != null ? st.Name.ToString() : "the town";
            int gold = Hero.MainHero != null ? Hero.MainHero.Gold : 0;
            // na mapie po wyjezdzie: zamkniety pobyt z OnLeft (miasto pobytu, nie ostatnie odwiedzone)
            if (!d.InTown && _left && _stayId != null && _stayGold >= 0)
            {
                var stay = Settlement.Find(_stayId);
                if (stay != null) { st = stay; d.Town = stay.Name != null ? stay.Name.ToString() : d.Town; }
            }
            if (_stayGold < 0 || st == null || _stayId != st.StringId)
            {
                // wjazdu nie widzielismy (gracz stal w miescie przy wczytaniu) - liczymy od teraz
                _stayId = st != null ? st.StringId : null;
                _stayFrom = CampaignTime.Now;
                _stayGold = gold;
                _staySeen = false;
                _left = false; _stayGoldOut = -1;
                StayReset299(st != null && st.Name != null ? st.Name.ToString() : d.Town);
            }
            bool closed = _left && !d.InTown;
            CampaignTime end = closed ? _stayTo : CampaignTime.Now;
            double days = (end - _stayFrom).ToDays;
            d.Days = Math.Max(1, (int)Math.Ceiling(days - 1e-6));
            d.Gate = _stayGold;
            d.Now = closed && _stayGoldOut >= 0 ? _stayGoldOut : gold;
            d.Seen = _staySeen;
            d.From = DayText(_stayFrom);
            d.To = DayText(end);
            if (_stayFrom.GetYear == end.GetYear)
            {
                d.From = "day " + (_stayFrom.GetDayOfYear + 1).ToString(Inv);
                d.To = "day " + (end.GetDayOfYear + 1).ToString(Inv) + " of the year " + end.GetYear.ToString(Inv);
            }
            // Recenzja 618 (7): notka krotsza - najwyzej 2 wiersze nad kartuszami przyciskow
            // 299r5 (R4-86): bez atrapy "Prototype ... sample figures" - wszystkie wiersze z ksiegi pobytu (StewardReport618.Stay299.cs)
            d.Note = d.Seen ? "Kept by your steward from the day you rode in." : "Kept from the moment the game was loaded, not from your arrival.";
            return d;
        }

        private static string DayText(CampaignTime t)
        {
            return "day " + (t.GetDayOfYear + 1).ToString(Inv) + " of " + t.GetYear.ToString(Inv);
        }

        internal static string N(int v) { return v.ToString("N0", Inv); }

        // ------------------------------------------------------------ okno

        private static string Stem(int style, bool banner)
        {
            if (style == 4) return "raport618_scroll";
            return banner ? "raport618_heraldic" : "raport618_heraldic_wolf";
        }

        /// <summary>Recenzja 618 (2): herb gracza jako VM; null = brak herbu albo wyjatek przy budowie - wtedy tekstura z wilkiem (nie pusty drazek).</summary>
        private static BannerImageIdentifierVM MakeBanner()
        {
            try
            {
                var b = Clan.PlayerClan != null ? Clan.PlayerClan.Banner : null;
                // 619a: nineGrid TAK - jak ekran rodu gry (ClanManagementVM: pedzel Clan.TornBanner); bez tego pedzel wycinal z obrazka drazek i tlo (ciemnoczerwony proporzec zamiast herbu)
                return b != null && !string.IsNullOrEmpty(b.BannerCode) ? new BannerImageIdentifierVM(b, true) : null;
            }
            catch (Exception e) { Stumble("MakeBanner", e); return null; }
        }

        private static int StartStyle()
        {
            if (_style == 4 || _style == 5) return _style;
            var s = Settings.Current;
            return s != null && s.ReportPrototypeStyle618 == 5 ? 5 : 4;
        }

        internal static bool Open(int style, bool armsOpen, string why)
        {
            try
            {
                if (_layer != null) Close("ponowne otwarcie");
                var top = ScreenManager.TopScreen;
                if (top == null) { Log.Info(P + "okno NIE otwarte (" + why + "): brak ekranu."); return false; }
                var bvm = MakeBanner();
                bool banner = bvm != null;
                string how;
                string sprite = StoryPictures.Acquire(StylB299.Sub(Dir, Stem(style, banner)), Stem(style, banner), out how);   // 299: styl B - Raport618/6_leather_iron
                if (sprite == null)
                {
                    try { if (bvm != null) bvm.OnFinalize(); } catch { }
                    Log.Info(P + "okno NIE otwarte (" + why + "): pergamin " + Stem(style, banner) + " - " + how + ".");
                    return false;
                }
                var data = Collect();
                var vm = new StewardReport618VM(data, style, armsOpen, sprite, bvm);
                var layer = new GauntletLayer("ArmStewardReport618", 4500);
                _vm = vm; _layer = layer; _screen = top; _sprite = sprite; _closeKey = null;
                _movie = layer.LoadMovie(Movie, vm);
                if (_movie == null) { Log.Info(P + "okno NIE otwarte (" + why + "): brak prefabu " + Movie + "."); Close("brak prefabu"); return false; }
                layer.InputRestrictions.SetInputRestrictions();
                layer.IsFocusLayer = true;
                top.AddLayer(layer);
                ScreenManager.TrySetFocus(layer);
                _opens++;
                Log.Info(P + "okno otwarte (" + why + ") - styl " + style + (style == 5 ? (banner ? " z herbem gracza" : " z wilkiem (brak herbu)") : "") + ", pergamin " + how
                         + " | " + data.Town + ", dni " + data.Days + (data.Seen ? "" : " (od wczytania)") + ", sakiewka " + data.Gate + " -> " + data.Now
                         + (data.InTown ? "" : " | poza miastem") + " | otwarc w sesji " + _opens + ".");
                return true;
            }
            catch (Exception e) { Stumble("Open", e); Close("blad otwarcia"); return false; }
        }

        internal static void SetStyle(int style)
        {
            if (_vm == null || style == _vm.Style) return;
            try
            {
                bool banner = _vm.HasBanner;
                string how;
                string sprite = StoryPictures.Acquire(StylB299.Sub(Dir, Stem(style, banner)), Stem(style, banner), out how);   // 299: styl B - Raport618/6_leather_iron
                if (sprite == null) { Log.Info(P + "styl " + style + " NIE zmieniony: " + how + "."); return; }
                _sprite = sprite;
                _vm.SetStyle(style, sprite);
                if (!_shotRun) _style = style;   // Recenzja 618 (9): na sesje w pamieci, bez nadpisywania ustawien MCM; autotest nie zmienia stylu gracza
                Log.Info(P + "styl " + style + " - pergamin " + how + ".");
            }
            catch (Exception e) { Stumble("SetStyle", e); }
        }

        internal static void Close(string why)
        {
            var l = _layer; var scr = _screen;
            _layer = null; _screen = null; _closeKey = null;
            try
            {
                if (l != null)
                {
                    try { l.InputRestrictions.ResetInputRestrictions(); } catch { }
                    try { l.IsFocusLayer = false; ScreenManager.TryLoseFocus(l); } catch { }
                    if (_movie is GauntletMovieIdentifier m) l.ReleaseMovie(m);
                    if (scr != null && scr.HasLayer(l)) scr.RemoveLayer(l);
                    else if (ScreenManager.TopScreen != null && ScreenManager.TopScreen.HasLayer(l)) ScreenManager.TopScreen.RemoveLayer(l);
                }
            }
            catch (Exception e) { Stumble("Close", e); }
            _movie = null;
            try { if (_vm != null) _vm.OnFinalize(); } catch (Exception e) { Stumble("Close.OnFinalize", e); }
            bool was = _vm != null;
            _vm = null;
            if (_sprite != null) { try { StoryPictures.Drop(_sprite); } catch { } _sprite = null; }
            if (was) Log.Info(P + "okno zamkniete (" + why + ").");
        }

        internal static void GameEnd()
        {
            Close("wyjscie z kampanii");
            _stayId = null; _stayGold = -1; _staySeen = false; _left = false; _stayGoldOut = -1; _style = -1;
            _book299 = new StayBook299(); _earlier299.Clear(); _hookCamp299 = null;   // 299r5 (R4-86): ksiega pobytu od zera
            _shotDone = false; _shotStage = 0; _shotReady = 0f; _want = -1; _shotRun = false; _askShots622 = false; _decShots622 = false; _decIdx622 = 0; _shopShots622 = false; _shopIdx622 = 0; _menuShots622 = false; _menuShot622.Clear(); _menuSeen622 = null; _ledgerShots622 = false; _battleShots622 = false; _barShots623 = false; _qohorShots625 = false; _shotNeed = 30f; _shotZeroAt = -1f; _shotZeroLog = 0f;
            ViewsGameEnd299();   // 299: widoki kampanii od zera, warstwa globalna jak w MCM
        }

        /// <summary>SubModuleMain.OnApplicationTick (co klatke): klawisze, zmiana ekranu, autotest zdjec.</summary>
        internal static void AppTick(float dt)
        {
            FrameCount623(dt);   // 623u: licznik klatek dla zdjec (stan na zdjeciu dopiero po wyrenderowaniu)
            Tick299(dt);         // 299: zdjecia kazdego widoku - klatki widokow kampanii, misja, przy okazji, menu glowne (bez pliku flagi jedno porownanie)
            if (_layer != null)
            {
                try { FrameTick(); }
                catch (Exception e) { Stumble("FrameTick", e); Close("blad ticku"); }
            }
            ShotTick(dt);
            if (_want == 1 || _pixShots299 > 0)
            {
                try { PixPump299(); NoticeFrame299(); }   // 299r4 (R3-79, R3-81): kontrola pikselowa zdjec, kolumna powiadomien mapy ukryta
                catch (Exception e) { Stumble("PixPump299", e); }
            }
        }

        private static void FrameTick()
        {
            var l = _layer;
            if (_screen == null || !ReferenceEquals(ScreenManager.TopScreen, _screen) || !_screen.HasLayer(l)) { Close("zmiana ekranu"); return; }
            if (_closeKey != null) { string k = _closeKey; _closeKey = null; Close(k); return; }
            var inp = l.Input;
            if (inp == null) return;
            if (inp.IsKeyReleased(InputKey.Escape)) { _closeKey = "Esc"; return; }
            if (inp.IsKeyReleased(InputKey.Enter) || inp.IsKeyReleased(InputKey.NumpadEnter)) _closeKey = "Enter";
        }

        // ------------------------------------------------------------ autotest zdjec (flaga armoury-raport618.flag)

        private static int _want = -1, _shotStage;
        private static float _shotReady, _shotClock, _shotAt, _shotAcc;
        private static float _shotNeed = 30f;   // 623g: czysta mapa przed pierwszym etapem 30 s; po zdjeciach paska 623c tylko 2 s (at-623: 30 s od nowa - gracz wjechal do miasta, cala reszta przepadla)
        private static bool _shotDone, _shotRun;
        private const float ShotCleanMax623z = 30f;      // 623z: dalszy ciag lancucha czeka na czysta mape najwyzej tyle s (czas rzeczywisty)
        private static float _shotZeroAt = -1f, _shotZeroLog;

        /// <summary>623z: powod, dla ktorego mapa nie jest czysta do zdjec (null - czysta). hard = misja albo stan inny niz mapa (tam nie wymuszamy).</summary>
        private static string ShotBlock623z(GameStateManager gsm, out bool hard)
        {
            hard = true;
            if (Campaign.Current == null) return "brak kampanii";
            if (gsm == null) return "brak GameStateManager";
            if (Mission.Current != null) return "misja";
            if (!(gsm.ActiveState is MapState)) return "na wierzchu " + (gsm.ActiveState != null ? gsm.ActiveState.GetType().Name : "-");
            hard = false;
            if (Card5Ask.AnyActive()) return "okienko karty (Card5Ask)";
            if (SpoilsWindow.Busy) return "okno lupu";
            if (Card5.IsOpen) return "karta 5 " + Card5.Key;
            var mp = MobileParty.MainParty;
            if (mp != null && mp.MapEvent != null) return "bitwa na mapie";
            if (mp != null && mp.SiegeEvent != null) return "oblezenie";
            if (mp != null && mp.CurrentSettlement != null)
            {
                string menu = null;
                try { menu = Campaign.Current.CurrentMenuContext != null && Campaign.Current.CurrentMenuContext.GameMenu != null ? Campaign.Current.CurrentMenuContext.GameMenu.StringId : null; } catch { }
                return "gracz w osadzie " + mp.CurrentSettlement.Name + (menu != null ? ", menu " + menu : "");
            }
            if (TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.Current != null) return "spotkanie (PlayerEncounter)";
            return null;
        }

        internal static string ShotDir()
        {
            var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return Path.Combine(Path.Combine(docs, "Mount and Blade II Bannerlord"), "CrashScribe");
        }

        private static bool ShotWanted()
        {
            if (_want >= 0) return _want == 1;
            if (Campaign.Current == null) return false;   // tryb LogGate pewny dopiero w kampanii
            _want = 0;
            int m = LogGate.Mode;
            if (m != 1 && m != 2) return false;
            try { if (File.Exists(Path.Combine(ShotDir(), FlagName))) _want = 1; } catch { }
            if (_want == 1) Log.Info(P + "autotest zdjec - plik " + FlagName + " jest; okno po 30 s na mapie.");
            return _want == 1;
        }

        private static void ShotTick(float dt)
        {
            if (_shotDone || !ShotWanted()) return;
            _shotClock += dt;
            _shotAcc += dt;
            if (_shotAcc < 0.25f) return;
            float step = _shotAcc;
            _shotAcc = 0f;
            // 299r3 (R2-70): w trakcie lancucha zdjec (poza dziennikiem 623i - linie probne - i widokami 299 z wlasna bramka) logi modow i zwoje
            // czyszczone co krok (0,25 s) - nie dorastaja do zdjec kart, ktore nie maja bramki czystej klatki
            if (_shotStage > 0 && _shotStage != 99 && !(_shotStage >= 160 && _shotStage < 170) && !(_shotStage >= 240 && _shotStage < 250) && Mission.Current == null) ClearMsgs299();
            try { ShotStep(step); }
            catch (Exception e)
            {
                Stumble("ShotStep", e);
                Close("autotest - wyjatek");
                _shotRun = false;
                Log.Info(P + "autotest zdjec przerwany wyjatkiem " + e.GetType().Name + ".");
                _shotDone = true;
                ShotKitBack299("wyjatek ShotStep");   // 299r3 recenzja (1): zbroja bohatera i dolozone oddzialy z powrotem takze po wyjatku
            }
        }

        private static string Shot(string kind, bool clearMsgs = true)
        {
            string dir = Path.Combine(Path.Combine(ShotDir(), "zdjecia"), "raport618");
            Directory.CreateDirectory(dir);
            string name = "raport618-" + kind + "-" + DateTime.Now.ToString("HHmmss", Inv) + ".png";
            DirtyAtShot299(kind);   // 299r5 (R4-83): menu Esc / Game Tips / Saving... na zdjeciu - linia BLAD w raporcie
            Regres299(kind);        // 299r5 (R4-87): kontrole regresji z drzewa widzetow (FORGE, FINANCE, Manage Troops, X w ramie, naglowki, Stamina)
            if (clearMsgs) ClearMsgs299();   // 299r2: bez czyszczenia dla zdjec dziennika (623i) - czyszczenie kasowalo linie probne, dziennik byl pusty; 299r1 recenzja (7, A4): komunikaty (logi modow, kampanii) nie na zdjeciu - takze lancuch 624, karty, 623p, karta5
            TaleWorlds.Engine.Utilities.TakeScreenshot(Path.Combine(dir, name).Replace('\\', '/'));
            ShotPath299(kind, Path.Combine(dir, name));   // 299r3: pelna sciezka do porownania zdjec (druzyna-przewinieta)
            PixQueue299(kind, Path.Combine(dir, name));   // 299r4 (R3-79): kontrola pikselowa po zapisie pliku (watek w tle)
            CursorAfterShot299();                         // 299r3 (R2-70): kursor ukryty na czas zdjecia wraca 3 klatki pozniej
            return "zdjecia\\raport618\\" + name;
        }

        private static void ShotStep(float step)
        {
            var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
            if (_shotStage == 0)
            {
                bool hard;
                string block = ShotBlock623z(gsm, out hard);   // 622: zdjecia dopiero na czystej mapie (bez osady, spotkania, bitwy, oblezenia)
                bool forced = false;
                if (_barShots623)
                {
                    // 623z: dalszy ciag lancucha (po 623c/i/n/x) - czekanie na czysta mape najwyzej 30 s, potem dalej mimo to (at-623z: autotest CrashScribe
                    // osadzil gracza w The Eyrie w menu town_wait_menus w trakcie zdjec 623x i lancuch stal 4 min do konca biegu)
                    if (_shotZeroAt < 0f) _shotZeroAt = _shotClock;
                    float waited = _shotClock - _shotZeroAt;
                    if (block != null)
                    {
                        _shotReady = 0f;
                        if (waited < ShotCleanMax623z) return;
                        if (hard)
                        {
                            if (waited >= _shotZeroLog) { _shotZeroLog = waited + ShotCleanMax623z; Log.Info(P + "autotest zdjec - czekam na mape " + (int)waited + " s (" + block + ") - w misji / poza mapa nie wymuszam, czekam dalej."); }
                            return;
                        }
                        Log.Info(P + "autotest zdjec - czysta mapa nie przyszla przez " + (int)waited + " s (" + block + ") - dalej mimo to (623z; okno 618 i reszta lancucha nad menu).");
                        forced = true;
                    }
                    else
                    {
                        _shotReady += step;
                        if (_shotReady < _shotNeed) return;
                    }
                }
                else
                {
                    if (block != null) { _shotReady = 0f; return; }
                    _shotReady += step;
                    if (_shotReady < _shotNeed) return;
                }
                _shotZeroAt = -1f; _shotZeroLog = 0f;
                if (!_barShots623 && Flag299On && !Want299("stare"))
                {
                    // 299: bieg bez dawnego lancucha (plik flagi bez slowa "stare") - wszystkie dawne etapy oznaczone jako zrobione, od razu widoki 299 (etap 99 -> 240)
                    _barShots623 = true; _askShots622 = true; _decShots622 = true; _shopShots622 = true; _menuShots622 = true; _battleShots622 = true; _ledgerShots622 = true;
                    _goraShots623 = true; _qohorShots625 = true; _scrShots624 = true;
                    SettleShotsPending624();   // raz na kampanie - oznacza 624m-g jako zrobione
                    Log.Info(P299 + "dawny lancuch zdjec 618-625 POMINIETY (brak slowa \"stare\" w pliku flagi).");
                    _shotStage = 99; _shotAt = _shotClock + 0.5f; _shotRun = false;
                    return;
                }
                if (!_barShots623) { _barShots623 = true; _shotStage = 150; _shotAt = _shotClock + 0.5f; _shotRun = true; return; }   // 623c: style paska mapy najpierw - czysta mapa pewna
                // 619e: przy kluczu StewardCard619 karta stylu 5 zamiast dawnego okna (etapy 60-62), potem karty 619a-d od etapu 5
                if (CardShotOpen619()) { _shotStage = 60; _shotAt = _shotClock + 2.5f; _shotRun = true; return; }
                if (!Open(4, false, "autotest zdjec"))
                {
                    // 623z: dawniej koniec calego lancucha (tu juz zawsze po 623c - _barShots623); teraz dalej karty 619a
                    Log.Info(P + "autotest zdjec - okno 618 sie nie otworzylo" + (forced ? " (mapa niewyczyszczona)" : "") + " - dalej karty stylu 5 (619).");
                    _shotStage = 5; _shotAt = _shotClock + 1.0f; _shotRun = false;   // jak po zamknieciu okna 618 (etap 4)
                    return;
                }
                _shotStage = 1; _shotAt = _shotClock + 2.5f; _shotRun = true;
                return;
            }
            // 299r4 (R3-80): bez TipGameKeep623n co klatke - ponowne pokazanie restartowalo animacje (zdjecie w klatce zaniku); czeka TipWait299
            if (_shotClock < _shotAt) return;
            if (_shotStage >= 5) { CardShotStep(); return; }   // 619a: karty stylu 5 po oknie 618
            if (!IsOpen)
            {
                // 623z: dawniej koniec calego lancucha; teraz dalej karty 619a (reszta lancucha nie zalezy od okna 618)
                Log.Info(P + "autotest zdjec - okno 618 zamkniete przed zdjeciem (etap " + _shotStage + ") - dalej karty stylu 5 (619).");
                _shotRun = false;
                _shotStage = 5; _shotAt = _shotClock + 1.0f;
                return;
            }
            switch (_shotStage)
            {
                case 1:
                    Log.Info(P + "zdjecie styl 4 (zwoj): " + Shot("scroll") + ".");
                    _shotStage = 2; _shotAt = _shotClock + 1.0f;
                    return;
                case 2:
                    SetStyle(5);
                    if (_vm != null && !_vm.ArmsOpen) _vm.ExecuteToggleArms();
                    Log.Info(P + "styl 5, lista broni " + (_vm != null && _vm.ArmsOpen ? "rozwinieta" : "ZWINIETA") + ".");
                    _shotStage = 3; _shotAt = _shotClock + 2.5f;
                    return;
                case 3:
                    Log.Info(P + "zdjecie styl 5 (karta herbowa): " + Shot("heraldic") + ".");
                    _shotStage = 4; _shotAt = _shotClock + 1.0f;
                    return;
                default:
                    Close("autotest zdjec");
                    _shotRun = false;
                    Log.Info(P + "autotest zdjec - okno 618 gotowe (2 zdjecia w CrashScribe\\zdjecia\\raport618, BMP mimo rozszerzenia .png); dalej karty stylu 5 (619).");
                    _shotStage = 5; _shotAt = _shotClock + 1.0f;
                    return;
            }
        }

        /// <summary>619a: zdjecia kart stylu 5 pod ta sama flaga - karta lupu (ostatni prawdziwy raport sesji, bez niego probny) zwinieta i rozwinieta.
        /// Nie da sie (klucz NIE, okno lupu zajete, brak prefabu) - linia logu i koniec, gra bez zmian.</summary>
        private static void CardShotStep()
        {
            switch (_shotStage)
            {
                case 5:
                    {
                        string note;
                        string why = SpoilsWindow.PhotoCard619(out note);
                        if (why != null)
                        {
                            Log.Info(P + "karta 5 lupu (619a) POMINIETA: " + why + ".");
                            _shotStage = 9;
                            return;
                        }
                        Log.Info(P + "karta 5 lupu (619a) otwarta - " + note + ".");
                        _shotStage = 6; _shotAt = _shotClock + 2.5f;
                        return;
                    }
                case 6:
                    if (!SpoilsWindow.PhotoOpen) { Log.Info(P + "karta 5 lupu zamknieta przed zdjeciem."); _shotStage = 9; return; }
                    Log.Info(P + "zdjecie karty 5 lupu (sekcje jak przy otwarciu): " + Shot("karta5-lup") + ".");
                    SpoilsWindow.PhotoExpandAll();
                    _shotStage = 7; _shotAt = _shotClock + 2.0f;
                    return;
                case 7:
                    if (!SpoilsWindow.PhotoOpen) { Log.Info(P + "karta 5 lupu zamknieta przed drugim zdjeciem."); _shotStage = 9; return; }
                    Log.Info(P + "zdjecie karty 5 lupu (wszystko rozwiniete): " + Shot("karta5-lup-rozwinieta") + ".");
                    _shotStage = 8; _shotAt = _shotClock + (TipShotBegin623() ? 1.5f : 1.0f);   // 623e: dymek na pergaminie (raz - gdy nie bylo karty rachunku)
                    return;
                case 8:
                    TipShotTake623();
                    SpoilsWindow.ClosePhoto();
                    _shotStage = 9;
                    return;
                case 9:
                    Log.Info(P + "autotest zdjec - karty 618/619a gotowe (raport618-scroll, -heraldic, -karta5-lup, -karta5-lup-rozwinieta); dalej karty obozu 619b.");
                    _shotStage = 20; _shotAt = _shotClock + 1.0f;
                    return;
                default:
                    if (_shotStage >= 150 && _shotStage < 160) { BarShotStep623(); return; }   // 623c: pasek mapy w 5 stylach i Off
                    if (_shotStage >= 160 && _shotStage < 170) { LogShotStep623(); return; }   // 623i: dziennik na pergaminie (zwiniety, rozwiniety, zamkniety)
                    if (_shotStage >= 170 && _shotStage < 180) { TipGameShotStep623n(); return; }   // 623n: dymki gry na pergaminie (wlasciwosci, zloto, podpowiedz)
                    if (_shotStage >= 180 && _shotStage < 190) { GoraShotStep623(); return; }   // 623p: gorna nakladka menu (osada, spotkanie, armia) - czekanie na zdjecia przy okazji
                    if (_shotStage >= 195 && _shotStage < 200) { EscShotStep623x(); return; }   // 623x: menu Esc mapy na pergaminie i w wygladzie gry, potem okno 618
                    if (_shotStage >= 200 && _shotStage < 210) { SettleShotStep624(); return; }   // 624m-g: porzadek menu osad (wjazd autotestu do miasta, zamku i wsi)
                    if (_shotStage >= 230 && _shotStage < 240) { QohorShotStep625(); return; }   // 625a: dymek Legendary Smith i karty sekretu Qohoru
                    if (_shotStage >= 240 && _shotStage < 250) { ViewShotStep299(); return; }   // 299: kazdy widok kampanii (rozmowa, barter, okienka, zapis, opcje, MCM, okna modow, osady...)
                    if (_shotStage >= 210 && _shotStage < 230) { ScrShotStep624(); return; }   // 624: ekrany gry w stylu 623 (postac, ekwipunek, druzyna, zadania, encyklopedia, rod, krolestwo, port, kuznia)
                    if (_shotStage >= 20 && _shotStage < 30) { CampShotStep(); return; }   // 619b
                    if (_shotStage >= 30 && _shotStage < 40) { RaidShotStep(); return; }   // 619c
                    if (_shotStage >= 40 && _shotStage < 50) { ArmyShotStep(); return; }   // 619d
                    if (_shotStage >= 50 && _shotStage < 60) { BarShotStep(); return; }    // 619e: przyciski paska mapy
                    if (_shotStage >= 60 && _shotStage < 70) { StewardShotStep(); return; }   // 619e: karta rachunku (przed etapem 5)
                    if (_shotStage >= 70 && _shotStage < 80) { AskShotStep622(); return; }    // 622a: wspolne okienko na karcie
                    if (_shotStage >= 80 && _shotStage < 90) { DecisionShotStep622(); return; }   // 622b: karty decyzji
                    if (_shotStage >= 110 && _shotStage < 120) { ShopShotStep622(); return; }   // 622c: karty sklepow i ksiag
                    if (_shotStage >= 120 && _shotStage < 130) { MenuShotStep622(); return; }   // 622e: karty menu (wies, miasto, podmenu)
                    if (_shotStage >= 130 && _shotStage < 140) { BattleShotStep622(); return; }   // 622g: raport bitwy, zbiorka armii
                    if (_shotStage >= 140 && _shotStage < 150) { LedgerShotStep622(); return; }   // 622h: ksiega rodu, ksiega floty, wybor Kroniki
                    if (!_askShots622) { _askShots622 = true; _shotStage = 70; _shotAt = _shotClock + 1.0f; return; }   // 622a: po kartach 619, przed koncem
                    if (!_decShots622) { _decShots622 = true; _decIdx622 = 0; _shotStage = 80; _shotAt = _shotClock + 1.0f; return; }   // 622b: po 622a, przed koncem
                    if (!_shopShots622) { _shopShots622 = true; _shopIdx622 = 0; _shotStage = 110; _shotAt = _shotClock + 1.0f; return; }   // 622c: po 622b, przed koncem
                    if (!_menuShots622) { _menuShots622 = true; _shotStage = 120; _shotAt = _shotClock + 1.0f; return; }   // 622e: po 622c/d, przed koncem
                    if (!_battleShots622) { _battleShots622 = true; _shotStage = 130; _shotAt = _shotClock + 1.0f; return; }   // 622g: po 622e/f, przed koncem
                    if (!_ledgerShots622) { _ledgerShots622 = true; _shotStage = 140; _shotAt = _shotClock + 1.0f; return; }   // 622h: po 622g, przed koncem
                    if (!_goraShots623) { _goraShots623 = true; _shotStage = 180; _shotAt = _shotClock + 1.0f; return; }   // 623p: po 622h, przed koncem
                    if (SettleShotsPending624()) { _shotStage = 200; _shotAt = _shotClock + 1.0f; return; }   // 624m-g: po 623p, przed koncem (raz na kampanie)
                    if (!_qohorShots625) { _qohorShots625 = true; _shotStage = 230; _shotAt = _shotClock + 1.0f; return; }   // 625a: po 623p, przed koncem
                    if (!_scrShots624) { ScrShotsBegin624(); return; }   // 624: ekrany gry (etapy 210-216) - po 623p, przed koncem
                    if (!_v299Shots && Want299("kampania299")) { ViewsBegin299(); return; }   // 299: widoki kampanii (etapy 240-247) - po ekranach 624, przed koncem
                    Log.Info(P + "autotest zdjec - koniec (CrashScribe\\zdjecia\\raport618: raport618-scroll, -heraldic, -karta5-lup, -karta5-lup-rozwinieta, -karta5-zmierzch,"
                             + " -karta5-oboz-panel, -karta5-menu-lewo-arm_camp_wait, -karta5-menu-srodek-arm_camp_wait, -karta5-rabunek-krok, -karta5-rabunek-koniec, -karta5-rabunek-towar, -karta5-rabunek-dawne,"
                             + " -karta5-armia-ludzie/-choragwie/-konie/-zapasy/-marsz/-zold/-sprzet/-wiesci/-bitwa, -karta5-rachunek, -karta5-rachunek-rozwiniety (619e, zamiast -scroll/-heraldic),"
                             + " -karta5-pasek, -karta5-pasek-armia, -karta5-pasek-oboz, -karta5-okienko-lista/-strona/-wiele (622a), -karta5-sklep-* (622c: wozownia, markietani, kuznia, naprawy, bank, pozyczka-miasta, dlugi-rady, jency, musztra; 622d: karczma, zajazd, tablica, plotki, wioska-poboczna, wioska-wrogo, wioska-wlasna, wioska-przeglad, dom-wioska, ksiega-wsi, qohor, kryjowka, dom-rodzinny), -karta5-menu-[id menu] (622e/622f: przy wejsciu w menu z rejestru), -karta5-raport-bitwy, -karta5-zbiorka-armii (622g), -karta5-ksiega-rodu, -karta5-ksiega-floty, -karta5-decyzja-kronika-wybor (622h), -dymek625-legendary-smith, -karta5-qohor625-wiesc/-nauka/-nauka-bez-perku/-nauka-zdana (625a), -karta5-decyzja-* (622b: okup-obronca, okup-oblegajacy, rody-do-korony, unia-polnocy, reach-do-korony, sukcesja, poslaniec, ziemia-lista, ziemia-oferta, pozyczka-korony, twierdza-374, przejscie-384); BMP mimo rozszerzenia .png).");
                    _shotDone = true;
                    ShotKitBack299("koniec zdjec");   // 299r3 recenzja (1)
                    PixSummary299("koniec lancucha zdjec");   // 299r4 (R3-79)
                    return;
            }
        }

        private static int _campWait;
        private static bool _campFirstLeft623;

        /// <summary>619c: zdjecia kart rabunku pod ta sama flaga - karta kroku (tylko gdy naprawde otwarta: gracz w rabunku czeka na decyzje) i karta konca z ostatniego
        /// wpisu historii rabunkow zapisu (podsumowanie rozwiniete, Show goods, Earlier raids). Nie da sie (klucz NIE, brak rabunku w historii, inne okno) - linia logu, dalej.</summary>
        private static void RaidShotStep()
        {
            string why;
            switch (_shotStage)
            {
                case 30:
                    why = DistrictRaid.PhotoStep619();
                    if (why != null) Log.Info(P + "karta 5 kroku rabunku (619c) POMINIETA: " + why + ".");
                    else Log.Info(P + "zdjecie karty 5 kroku rabunku: " + Shot("karta5-rabunek-krok") + ".");
                    _shotStage = 31; _shotAt = _shotClock + 1.0f;
                    return;
                case 31:
                    why = RaidCard619.PhotoFinal();
                    if (why != null) { Log.Info(P + "karta 5 konca rabunku (619c) POMINIETA: " + why + "."); _shotStage = 40; return; }
                    RaidCard619.PhotoExpand();
                    _shotStage = 32; _shotAt = _shotClock + 2.5f;
                    return;
                case 32:
                    if (!RaidCard619.PhotoOpen) { Log.Info(P + "karta 5 konca rabunku zamknieta przed zdjeciem."); _shotStage = 40; return; }
                    Log.Info(P + "zdjecie karty 5 konca rabunku: " + Shot("karta5-rabunek-koniec") + ".");
                    RaidCard619.PhotoMode(1);
                    _shotStage = 33; _shotAt = _shotClock + 2.0f;
                    return;
                case 33:
                    if (!RaidCard619.PhotoOpen) { Log.Info(P + "karta 5 konca rabunku zamknieta przed zdjeciem towaru."); _shotStage = 40; return; }
                    Log.Info(P + "zdjecie karty 5 konca rabunku - Show goods: " + Shot("karta5-rabunek-towar") + ".");
                    RaidCard619.PhotoMode(2);
                    _shotStage = 34; _shotAt = _shotClock + 2.0f;
                    return;
                case 34:
                    if (!RaidCard619.PhotoOpen) { Log.Info(P + "karta 5 konca rabunku zamknieta przed zdjeciem historii."); _shotStage = 40; return; }
                    Log.Info(P + "zdjecie karty 5 konca rabunku - Earlier raids (" + RaidCard619.HistoryCount + "): " + Shot("karta5-rabunek-dawne") + ".");
                    _shotStage = 35; _shotAt = _shotClock + 1.0f;
                    return;
                default:
                    RaidCard619.PhotoClose();
                    Log.Info(P + "karta 5 konca rabunku po zdjeciach zamknieta.");
                    _shotStage = 40;
                    return;
            }
        }

        private static int _armyTab619;

        /// <summary>619d: zdjecia karty przegladu armii pod ta sama flaga - karta otwarta na mapie z prawdziwymi danymi biezacej gry, jedno zdjecie na zakladke
        /// (wszystko rozwiniete): raport618-karta5-armia-ludzie, -choragwie, -konie, -zapasy, -marsz, -zold, -sprzet, -wiesci, -bitwa. Nie da sie (klucz NIE,
        /// gracz w bitwie/na morzu, inne okno lub karta) - linia logu i koniec, gra bez zmian. Etapy 40 (otwarcie), 41..49 (zdjecie i nastepna zakladka).</summary>
        private static void ArmyShotStep()
        {
            if (_shotStage == 40)
            {
                _armyTab619 = 0;
                string why = ArmyReview.PhotoCard619(0);
                if (why != null) { Log.Info(P + "karta 5 przegladu armii (619d) POMINIETA: " + why + "."); _shotStage = 50; return; }
                _shotStage = 41; _shotAt = _shotClock + 2.5f;
                return;
            }
            if (!ArmyReview.PhotoOpen619)
            {
                Log.Info(P + "karta 5 przegladu armii zamknieta przed zdjeciem zakladki " + _armyTab619 + ".");
                _shotStage = 50;
                return;
            }
            int t = _armyTab619;
            Log.Info(P + "zdjecie karty 5 przegladu armii (uklad " + Card5.PlaceNote623 + ") - zakladka " + t + ": " + Shot("karta5-armia-" + ArmyReview.TabFiles619[t]) + ".");
            _armyTab619++;
            if (_armyTab619 >= ArmyReview.TabCount619 || _armyTab619 >= ArmyReview.TabFiles619.Length)
            {
                ArmyReview.PhotoClose619();
                Log.Info(P + "karta 5 przegladu armii po " + _armyTab619 + " zdjeciach zamknieta.");
                _shotStage = 50;
                return;
            }
            ArmyReview.PhotoTab619(_armyTab619);
            _shotStage = 41 + Math.Min(8, _armyTab619); _shotAt = _shotClock + 2.0f;
        }

        /// <summary>619b: zdjecia kart obozu pod ta sama flaga - pytanie Night Falls i panel O (karty decyzji, wybory nic nie robia, zamkniecie = Later/Cancel)
        /// i menu obozu arm_camp_wait (otwarte samo, bez namiotu; po zdjeciu wyjscie z menu i czas jak przed). Prawdziwe dane biezacej gry. Nie da sie (klucz NIE,
        /// gracz w osadzie/bitwie/na morzu, inne okno) - linia logu i nastepny krok, gra bez zmian.</summary>
        private static void CampShotStep()
        {
            string why;
            switch (_shotStage)
            {
                case 20:
                    why = NightRest.PhotoDecision619("zmierzch");
                    if (why != null) { Log.Info(P + "karta 5 Night Falls (619b) POMINIETA: " + why + "."); _shotStage = 22; _shotAt = _shotClock + 0.5f; return; }
                    _shotStage = 21; _shotAt = _shotClock + 2.5f;
                    return;
                case 21:
                    if (NightRest.PhotoDecisionOpen619) Log.Info(P + "zdjecie karty 5 Night Falls: " + Shot("karta5-zmierzch") + ".");
                    else Log.Info(P + "karta 5 Night Falls zamknieta przed zdjeciem.");
                    NightRest.PhotoDecisionClose619();
                    _shotStage = 22; _shotAt = _shotClock + 1.5f;
                    return;
                case 22:
                    why = NightRest.PhotoDecision619("oboz-panel");
                    if (why != null) { Log.Info(P + "karta 5 panelu O (619b) POMINIETA: " + why + "."); _shotStage = 24; _shotAt = _shotClock + 0.5f; return; }
                    _shotStage = 23; _shotAt = _shotClock + 2.5f;
                    return;
                case 23:
                    if (NightRest.PhotoDecisionOpen619) Log.Info(P + "zdjecie karty 5 panelu O (uklad " + Card5.PlaceNote623 + "): " + Shot("karta5-oboz-panel") + ".");
                    else Log.Info(P + "karta 5 panelu O zamknieta przed zdjeciem.");
                    NightRest.PhotoDecisionClose619();
                    _shotStage = 24; _shotAt = _shotClock + 1.5f;
                    return;
                case 24:
                    why = CampMenuCard619.PhotoOpen();
                    if (why != null) { Log.Info(P + "karta 5 menu obozu (619b) POMINIETA: " + why + "."); _shotStage = 30; return; }
                    Log.Info(P + "menu obozu " + CampMenuCard619.MenuId + " otwarte do zdjecia (bez namiotu).");
                    _campWait = 0;
                    _shotStage = 25; _shotAt = _shotClock + 2.0f;
                    return;
                case 25:
                    if (!CampMenuCard619.PhotoReady)
                    {
                        if (++_campWait < 12) { _shotAt = _shotClock + 0.5f; return; }
                        Log.Info(P + "karta 5 menu obozu nie zaladowana po 8 s (menu gry albo inne menu) - bez zdjecia.");
                        _shotStage = 26; return;
                    }
                    {
                        // 623a: zdjecie w ukladzie z klucza MCM, potem chwilowo w drugim (etap 27) i powrot do klucza
                        bool ready;
                        bool left = CampMenuCard619.PlacedLeft(out ready);
                        if (!ready && ++_campWait < 12) { _shotAt = _shotClock + 0.5f; return; }
                        Log.Info(P + "zdjecie karty 5 menu obozu (" + CampMenuCard619.PhotoNote() + ", uklad " + Placement623(left) + "): "
                                 + Shot("karta5-menu-" + Placement623(left) + "-" + CampMenuCard619.MenuId) + ".");
                        _campFirstLeft623 = left;
                        _campWait = 0;
                        CampMenuCard619.PhotoPlacement623(left ? 2 : 1);
                        _shotStage = 27; _shotAt = _shotClock + 1.5f;
                    }
                    return;
                case 27:
                    {
                        bool ready;
                        bool left = CampMenuCard619.PlacedLeft(out ready);
                        if (!CampMenuCard619.PhotoReady) { Log.Info(P + "menu obozu zamkniete przed drugim zdjeciem (623a)."); }
                        else if (!ready || left == _campFirstLeft623)
                        {
                            if (++_campWait < 10) { _shotAt = _shotClock + 0.5f; return; }
                            Log.Info(P + "karta 5 menu obozu - drugi uklad nie stanal w 5 s (623a), bez drugiego zdjecia.");
                        }
                        else Log.Info(P + "zdjecie karty 5 menu obozu (uklad " + Placement623(left) + "): " + Shot("karta5-menu-" + Placement623(left) + "-" + CampMenuCard619.MenuId) + ".");
                        CampMenuCard619.PhotoPlacement623(0);
                        _shotStage = 26; _shotAt = _shotClock + 1.0f;
                    }
                    return;
                default:
                    CampMenuCard619.PhotoClose();
                    Log.Info(P + "menu obozu po zdjeciu zamkniete.");
                    _shotStage = 30;
                    return;
            }
        }
    }

    internal sealed class StewardRow618VM : ViewModel
    {
        private readonly string _label, _value;
        private readonly bool _gain;
        internal StewardRow618VM(string label, string value, bool gain = false) { _label = label ?? ""; _value = value ?? ""; _gain = gain; }
        [DataSourceProperty] public string Label { get { return _label; } }
        [DataSourceProperty] public string Value { get { return _value; } }
        [DataSourceProperty] public bool IsGain { get { return _gain; } }
        [DataSourceProperty] public bool IsPlain { get { return !_gain; } }
    }

    internal sealed class StewardReport618VM : ViewModel
    {
        private readonly MBBindingList<StewardRow618VM> _top = new MBBindingList<StewardRow618VM>();
        private readonly MBBindingList<StewardRow618VM> _arms = new MBBindingList<StewardRow618VM>();
        private readonly MBBindingList<StewardRow618VM> _bottom = new MBBindingList<StewardRow618VM>();
        private readonly StewardReport618.Data _d;
        private readonly BannerImageIdentifierVM _banner;
        private string _sprite;
        private int _style;
        private bool _armsOpen;

        private string _armsValue = "0";

        internal StewardReport618VM(StewardReport618.Data d, int style, bool armsOpen, string sprite, BannerImageIdentifierVM banner)
        {
            _d = d; _style = style; _armsOpen = armsOpen; _sprite = sprite ?? "";
            _banner = banner;
            // 299r5 (R4-86): wiersze z prawdziwej ksiegi pobytu (StewardReport618.Stay299.cs) zamiast przykladowych liczb
            _armsValue = StewardReport618.StayRows618(d, _top, _arms, _bottom);
        }

        internal int Style { get { return _style; } }
        internal bool HasBanner { get { return _banner != null; } }
        private bool _hoverEarlier, _hoverClose;

        internal void SetStyle(int style, string sprite)
        {
            _style = style;
            _sprite = sprite ?? "";
            OnPropertyChanged("ParchmentSprite");
            OnPropertyChanged("ContentTop");
            OnPropertyChanged("ContentWidth");
            OnPropertyChanged("ShowBanner");
            OnPropertyChanged("StyleScrollText");
            OnPropertyChanged("StyleHeraldicText");
        }

        [DataSourceProperty] public string ParchmentSprite { get { return _sprite; } }
        [DataSourceProperty] public float ContentTop { get { return _style == 4 ? 140f : 215f; } }
        /// <summary>Recenzja 618 (5): zwoj - tresc 620 (x 140..760, poszarpany brzeg papieru do x ~105), karta 660 (wewnetrzna ramka x 47..853).</summary>
        [DataSourceProperty] public float ContentWidth { get { return _style == 4 ? 620f : 660f; } }
        [DataSourceProperty] public bool HoverEarlier { get { return _hoverEarlier; } }
        [DataSourceProperty] public bool HoverClose { get { return _hoverClose; } }
        [DataSourceProperty] public bool ShowBanner { get { return _style == 5 && _banner != null; } }
        [DataSourceProperty] public BannerImageIdentifierVM Banner { get { return _banner; } }
        [DataSourceProperty] public string Title { get { return "THE STEWARD'S ACCOUNT"; } }
        [DataSourceProperty] public string Subtitle { get { return "of the stay in " + _d.Town + ", " + _d.From + " to " + _d.To; } }
        [DataSourceProperty] public MBBindingList<StewardRow618VM> RowsTop { get { return _top; } }
        [DataSourceProperty] public MBBindingList<StewardRow618VM> ArmsItems { get { return _arms; } }
        [DataSourceProperty] public MBBindingList<StewardRow618VM> RowsBottom { get { return _bottom; } }
        [DataSourceProperty] public bool ArmsOpen { get { return _armsOpen; } }
        [DataSourceProperty] public string ArmsLabel { get { return (_armsOpen ? "-  " : ">  ") + "Arms and armour bought"; } }
        [DataSourceProperty] public string ArmsValue { get { return _armsValue; } }
        [DataSourceProperty] public string PurseLabel { get { return "Purse at the gate"; } }
        [DataSourceProperty] public string PurseValue { get { return StewardReport618.N(_d.Gate) + "  to  " + StewardReport618.N(_d.Now); } }
        [DataSourceProperty] public string Note { get { return _d.Note; } }
        [DataSourceProperty] public string EarlierText { get { return "Earlier stays"; } }
        [DataSourceProperty] public string CloseText { get { return "Close"; } }
        [DataSourceProperty] public string StyleTitle { get { return "Style"; } }
        [DataSourceProperty] public string StyleScrollText { get { return (_style == 4 ? "> " : "   ") + "Scroll"; } }
        [DataSourceProperty] public string StyleHeraldicText { get { return (_style == 5 ? "> " : "   ") + "Heraldic"; } }

        public void ExecuteToggleArms()
        {
            _armsOpen = !_armsOpen;
            OnPropertyChanged("ArmsOpen");
            OnPropertyChanged("ArmsLabel");
        }

        // Recenzja 618 (8): reakcja przyciskow na kursor - kreska atramentem pod napisem
        public void ExecuteHoverEarlier() { _hoverEarlier = true; OnPropertyChanged("HoverEarlier"); }
        public void ExecuteUnhoverEarlier() { _hoverEarlier = false; OnPropertyChanged("HoverEarlier"); }
        public void ExecuteHoverClose() { _hoverClose = true; OnPropertyChanged("HoverClose"); }
        public void ExecuteUnhoverClose() { _hoverClose = false; OnPropertyChanged("HoverClose"); }

        public void ExecuteEarlier()
        {
            StewardReport618.StayEarlier618();
        }

        public void ExecuteClose() { StewardReport618.Close("przycisk Close"); }

        public void ExecuteStyleScroll() { StewardReport618.SetStyle(4); }

        public void ExecuteStyleHeraldic() { StewardReport618.SetStyle(5); }

        public override void OnFinalize()
        {
            base.OnFinalize();
            try { if (_banner != null) _banner.OnFinalize(); } catch { }
        }
    }
}
