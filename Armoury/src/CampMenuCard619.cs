using System;
using System.Collections.Generic;
using PropertyChangedEventArgs = System.ComponentModel.PropertyChangedEventArgs;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu;
using TaleWorlds.CampaignSystem.ViewModelCollection.Quests;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 619b - MENU OBOZU NA KARCIE STYLU 5 (katalog docs/WIDOKI-STYL5-KATALOG.md A4, technika MENU-CARD). Menu obozu arm_camp_wait (NightRest.AddMenus) wyglada
    /// jak karta herbowa na srodku ekranu zamiast wysuwanego menu z lewej. To NADAL to samo menu gry: ten sam widok gry (SandBox.GauntletUI.Menu.GauntletMenuBaseView),
    /// ta sama warstwa "MapMenuView", ten sam GameMenuVM - podmieniony jest tylko film Gauntlet ("GameMenu" -> "ArmCampCard5"). Dzieki temu zostaja: wszystkie opcje
    /// (takze dopisane przez inne mody), ich warunki, wlaczenie/wylaczenie z powodem, odswiezanie, klawisz wyjscia gry (MapScreen - GetLeaveMenuOption) i twarda pauza
    /// obozu. Klik opcji wola GameMenuItemVM.ExecuteAction - dokladnie skutek opcji (menu snu/musztry/markietanow, spacer po obozie = misja, zwiniecie obozu).
    /// LATKI (Harmony na typie z SandBox.GauntletUI, znalezionym po nazwie): OnInitialize (postfiks - widok tworzony z klatki MapScreen, nie z kliku),
    /// OnFrameTick (prefiks - PODMIANA ODLOZONA: wejscie do arm_camp_wait laduje karte, wyjscie do innego menu laduje "GameMenu"; nigdy w OnActivate/
    /// OnMenuContextRefreshed - to biegnie w srodku kliku opcji, a zwolnienie filmu z klikanym przyciskiem to wywrotka jak NightRest LeaveSleep),
    /// OnFinalize (postfiks - gra zwolnila nasz film z pola _movie, my zwalniamy VM, herb i pergamin), OnActivate/OnResume/OnMenuContextRefreshed (postfiks - tylko
    /// znacznik "liczby do przeliczenia"; liczy klatka). Blad podmiany: z powrotem "GameMenu" + linia logu; po 3 bledach karta wylaczona do konca sesji.
    /// Klucz MCM CampMenuCard619 (NIE = stare menu gry dokladnie jak dotad; przelaczenie w trakcie dziala w nastepnej klatce).
    /// Menu obozu BannerKings (bk_camping_wait_menu) - NIE: to menu oczekiwania z paskiem, a obecna wersja BK nie rejestruje zachowania obozu (NightRest:
    /// TryBkCamp daje false) - zostaje menu gry.
    /// 622e: jedna technika dla wielu menu - rejestr MenuCard622 (id menu -> klucz MCM grupy, tytul, liczby). Menu obozu to pierwszy wpis (klucz CampMenuCard619
    /// jak dotad); dalej wies, miasto/zamek i nasze podmenu oraz menu oczekiwania (622e). Przejscie miedzy dwoma menu z rejestru w tym samym widoku - ten sam
    /// film, nowy tytul i liczby (bez przeladowania); menu spoza rejestru - z powrotem "GameMenu". Rozmowa na mapie - podmiana czeka.
    /// </summary>
    internal static class CampMenuCard619
    {
        internal const string P = "Karta obozu (619b): ";
        internal const string Movie = "ArmCampCard5";
        private const string VanillaMovie = "GameMenu";
        internal const string MenuId = "arm_camp_wait";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static Type _viewType;
        private static FieldInfo _fMovie, _fLayer;
        private static PropertyInfo _pVm;
        private static MethodInfo _mGain;
        private static bool _hooked;

        private static object _owner;          // widok gry z nasza karta
        private static string _ownerMenu;      // 622e: menu, dla ktorego karta stoi (zmiana w rejestrze - nowy tytul i liczby)
        private static int _factsAt = Environment.TickCount - 100000, _menuSwaps;
        private static CampCard5VM _vm;
        private static string _sprite;
        private static object _vanillaRetry;   // Recenzja 619: widok, ktoremu nie wrocil film menu gry (jedna ponowna proba)
        private static object _skipView;      // widok i menu, dla ktorych karta nie weszla (bez prob co klatke)
        private static string _skipMenu;
        private static bool _dirty, _broken;
        private static int _fails, _stumbles, _loads, _restores;

        internal static bool Loaded { get { return _vm != null; } }
        internal static bool Hooked { get { return _hooked; } }

        // ------------------------------------------------------------ 623a: karta po lewej (w miejscu menu gry) albo na srodku
        internal const string StemLeft = "card5_heraldic_tall";
        private static int _placeOverride;     // 0 - klucz MCM; 1 - po lewej, 2 - na srodku (tylko zdjecia autotestu, na chwile)
        private static bool _placed;           // polozenie widgetu GameMenuParent ustawione dla biezacego filmu
        private static int _placeTries, _placeSwitches;
        private static bool _tallMissingLogged, _placeFailLogged;
        private static int _placeFailWant = -1;   // 623d: uklad (1 lewo, 0 srodek), ktory nie wszedl dla tej karty - bez ponownych prob co klatke (odczyt pliku)

        /// <summary>623a: karta ma stac po lewej (klucz MenuCardPlacement623 = 0, chyba ze zdjecie autotestu chwilowo wymusza uklad).</summary>
        internal static bool WantLeft
        {
            get
            {
                if (_placeOverride != 0) return _placeOverride == 1;
                return MenuCard622.PlacementLeft;
            }
        }

        /// <summary>623a: karta stoi teraz po lewej (dziennik MapChatLog idzie obok niej jak obok menu gry; przyciski paska mapy 622l nie musza sie chowac).</summary>
        internal static bool LeftDocked { get { var vm = _vm; return vm != null && vm.IsLeft; } }

        /// <summary>624z (at-623z2 karta5-menu-srodek-*, menu624-*: przyciski Army/Fleet/Ledger/Camp znikaly z zegara przy karcie menu na srodku): karta zaslania
        /// pas przyciskow zegara (dolny pasek mapy, srodek) tylko wtedy, gdy jej dol schodzi ponizej gornej krawedzi ramki zegara (MenuCard622.ClockTop623).
        /// Waska karta na srodku konczy sie 6 jednostek nad zegarem (623v CentreBox623) - nie zaslania; po lewej - nie zaslania; duza karta 900x1040 (nie waska) - zaslania.</summary>
        internal static bool CoversBar624
        {
            get
            {
                var vm = _vm;
                if (vm == null || vm.IsLeft) return false;
                if (!vm.IsTall) return true;
                float c = MenuCard622.ClockTop623();
                if (c <= 0f) return false;   // zegara nie widac (inny ekran) - nie ma czego zaslaniac
                float bottom = vm.CardY + (1080f + vm.CardH) / 2f;
                return bottom > c + 1f;
            }
        }

        /// <summary>623v: gora karty menu na srodku (jednostki ekranu 1080, PositionYOffset przy VerticalAlignment Center); -1 - karta po lewej, brak karty albo ekran inny niz mapa.</summary>
        internal static float CentreTop623
        {
            get
            {
                var vm = _vm;
                if (vm == null || vm.IsLeft || vm.CardH <= 1f || !(TaleWorlds.ScreenSystem.ScreenManager.TopScreen is SandBox.View.Map.MapScreen)) return -1f;
                return vm.CardY + (1080f - vm.CardH) / 2f;
            }
        }

        /// <summary>623a: zdjecia autotestu - 0 = klucz MCM, 1 = wymus lewo, 2 = wymus srodek (przelaczenie w nastepnej klatce widoku menu).</summary>
        internal static void PhotoPlacement623(int mode) { _placeOverride = mode == 1 || mode == 2 ? mode : 0; }

        /// <summary>623a: uklad, w ktorym karta stoi teraz i jest juz polozona (zdjecie dopiero wtedy).</summary>
        /// <summary>Recenzja 623u: pion karty (CardY/CardH zaokraglone) do klucza zdjecia karty menu.</summary>
        internal static string BoxKey623() { var vm = _vm; return vm == null ? "" : "|" + Math.Round(vm.CardY).ToString(System.Globalization.CultureInfo.InvariantCulture) + "/" + Math.Round(vm.CardH).ToString(System.Globalization.CultureInfo.InvariantCulture); }

        internal static bool PlacedLeft(out bool ready) { var vm = _vm; ready = vm != null && _placed; return vm != null && vm.IsLeft; }

        private static string Stem(bool banner, bool left) { return (left ? StemLeft : "card5_heraldic") + (banner ? "" : "_wolf"); }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 8) Log.Error("CampMenuCard619." + where + " (potkniecie " + _stumbles + ")", e);
        }

        private static bool KeyOn
        {
            get { var s = Settings.Current; return s != null && s.CampMenuCard619; }
        }

        // ------------------------------------------------------------ latki

        internal static void ApplyAll(Harmony h)
        {
            try
            {
                _viewType = AccessTools.TypeByName("SandBox.GauntletUI.Menu.GauntletMenuBaseView");
                if (_viewType == null) { Log.Info(P + "brak typu GauntletMenuBaseView - karta obozu wylaczona, menu gry jak dotad."); return; }
                _fMovie = AccessTools.Field(_viewType, "_movie");
                _fLayer = AccessTools.Field(_viewType, "_layerAsGauntletLayer");
                _pVm = AccessTools.Property(_viewType, "GameMenuDataSource");
                _mGain = AccessTools.Method(_viewType, "GainGamepadNavigationAfterSeconds");
                var mInit = AccessTools.Method(_viewType, "OnInitialize");
                var mTick = AccessTools.Method(_viewType, "OnFrameTick");
                var mFin = AccessTools.Method(_viewType, "OnFinalize");
                if (_fMovie == null || _fLayer == null || _pVm == null || mInit == null || mTick == null || mFin == null
                    || _fMovie.FieldType != typeof(GauntletMovieIdentifier) || !typeof(GauntletLayer).IsAssignableFrom(_fLayer.FieldType))
                {
                    Log.Info(P + "widok menu gry inny niz w 1.3 (pola _movie/_layerAsGauntletLayer/GameMenuDataSource albo metody) - karta obozu wylaczona, menu gry jak dotad.");
                    return;
                }
                var self = typeof(CampMenuCard619);
                h.Patch(mInit, postfix: new HarmonyMethod(self.GetMethod("InitPostfix", BindingFlags.NonPublic | BindingFlags.Static)));
                h.Patch(mTick, prefix: new HarmonyMethod(self.GetMethod("TickPrefix", BindingFlags.NonPublic | BindingFlags.Static)));
                h.Patch(mFin, postfix: new HarmonyMethod(self.GetMethod("FinalizePostfix", BindingFlags.NonPublic | BindingFlags.Static)));
                int marks = 0;
                foreach (var n in new[] { "OnActivate", "OnResume", "OnMenuContextRefreshed", "OnBackgroundMeshNameSet" })
                {
                    var m = AccessTools.Method(_viewType, n);
                    if (m == null) continue;
                    h.Patch(m, postfix: new HarmonyMethod(self.GetMethod("MarkPostfix", BindingFlags.NonPublic | BindingFlags.Static)));
                    marks++;
                }
                _hooked = true;
                var cs = Settings.Current;
                Log.Info(P + "wpieta (GauntletMenuBaseView: OnInitialize, OnFrameTick, OnFinalize + " + marks + " znaczniki odswiezenia) | klucz Camp Menu As Parchment Card "
                         + (KeyOn ? "TAK" : "NIE") + " | menu " + MenuId + " (menu obozu BannerKings bez zmian) | 622e: wies " + (cs != null && cs.MenuCardVillage622 ? "TAK" : "NIE")
                         + ", miasto/zamek " + (cs != null && cs.MenuCardTown622 ? "TAK" : "NIE") + ", nasze menu " + (cs != null && cs.MenuCardOurMenus622 ? "TAK" : "NIE")
                         + " | 622f: spotkanie/kryjowka " + (cs != null && cs.MenuCardEncounter622 ? "TAK" : "NIE") + ", niewola/praca RC " + (cs != null && cs.MenuCardCaptivity622 ? "TAK" : "NIE")
                         + ", BannerKings/Spoils of War " + (cs != null && cs.MenuCardOtherMods622 ? "TAK" : "NIE") + " (oblezenie - zawsze menu gry)"
                         + " | 623a: wszystkie pozostale menu " + (cs != null && cs.MenuCardAllMenus623 ? "TAK" : "NIE") + ", uklad " + (WantLeft ? "po lewej" : "na srodku") + ".");
            }
            catch (Exception e) { _hooked = false; Log.Error("CampMenuCard619.ApplyAll", e); }
        }

        private static void InitPostfix(object __instance)
        {
            try { Sync(__instance); } catch (Exception e) { Stumble("InitPostfix", e); }
        }

        private static void TickPrefix(object __instance)
        {
            try
            {
                Sync(__instance);
                bool mine = _vm != null && ReferenceEquals(_owner, __instance);
                if (mine) { PlacementTick(__instance); FitLog623(__instance); Dress299Tick(__instance); }
                if (mine && _vm != null && _vm.WaitTick299()) { _factsAt = Environment.TickCount; _dirty = false; }   // 299r4 (R3-74): zegar i pasek co takt
                if (mine && _vm != null) MenuCard622.PausedText623(!_vm.IsLeft);   // 623s3: napis PAUSED gry nie na dolnych opcjach karty na srodku
                if (mine && StampChanged299()) _dirty = true;   // 299r5 (R4-69): lewa karta - nowy dzien albo zmiana zlota (np. pod karta na srodku)
                // 622e: liczby po opcji/odswiezeniu najczesciej raz na sekunde (menu oczekiwania odswieza sie czesto) - nigdy co klatke
                if (_dirty && mine && unchecked(Environment.TickCount - _factsAt) >= 1000)
                {
                    _dirty = false;
                    _factsAt = Environment.TickCount;
                    _vm.RefreshFacts();
                }
                if (mine) StewardReport618.MenuCardPhotoTick622(_ownerMenu);
            }
            catch (Exception e) { Stumble("TickPrefix", e); }
        }

        private static long _stamp299 = long.MinValue;

        /// <summary>299r5 (R4-69: lewa karta pokazywala 'Day 82, 11 denars' przy srodkowej karcie i pasku 'Day 85-93'): znacznik dzien + zloto gracza -
        /// true, gdy sie zmienil od ostatniego sprawdzenia (liczby karty przeliczane najczesciej raz na sekunde - _dirty).</summary>
        private static bool StampChanged299()
        {
            long st;
            try
            {
                var h = Hero.MainHero;
                st = (long)Math.Floor(CampaignTime.Now.ToDays) * 100000000L + (h != null ? h.Gold : 0);
            }
            catch { return false; }
            if (st == _stamp299) return false;
            bool first = _stamp299 == long.MinValue;
            _stamp299 = st;
            return !first;
        }

        /// <summary>299r5 (R4-69): karta na srodku (Card5) otwarta albo zamknieta - liczby lewej karty menu od nowa w najblizszym takcie.</summary>
        internal static void FactsSoon299()
        {
            if (_vm == null) return;
            _dirty = true;
            _factsAt = unchecked(Environment.TickCount - 1000);
        }

        private static void MarkPostfix(object __instance)
        {
            if (ReferenceEquals(_owner, __instance)) _dirty = true;
        }

        private static void FinalizePostfix(object __instance)
        {
            try
            {
                if (ReferenceEquals(_skipView, __instance)) { _skipView = null; _skipMenu = null; }
                if (ReferenceEquals(_vanillaRetry, __instance)) _vanillaRetry = null;
                if (!ReferenceEquals(_owner, __instance)) return;
                // gra juz zwolnila film z pola _movie (nasz) - zostaja VM, herb i pergamin
                Drop("koniec widoku menu");
            }
            catch (Exception e) { Stumble("FinalizePostfix", e); }
        }

        // ------------------------------------------------------------ podmiana filmu

        private static string MenuOf(object view)
        {
            var mv = view as SandBox.View.Menu.MenuView;
            var mc = mv != null ? mv.MenuContext : null;
            var gm = mc != null ? mc.GameMenu : null;
            return gm != null ? gm.StringId : null;
        }

        private static void Sync(object view)
        {
            if (view == null || !_hooked) return;
            if (_vanillaRetry != null && ReferenceEquals(_vanillaRetry, view)) { RetryVanilla(view); return; }
            string menu = MenuOf(view);
            if (MenuCard622.Talking()) return;   // 622e: rozmowa na mapie - warstwa menu wstrzymana, podmiana po rozmowie
            var entry = MenuCard622.Find(menu);
            bool mine = _vm != null && ReferenceEquals(_owner, view);
            bool want = !_broken && entry != null && MenuCard622.Wanted(entry);
            if (want && !mine)
            {
                if (ReferenceEquals(_skipView, view) && _skipMenu == menu) return;
                if (_vm != null) { Log.Info(P + "karta przy innym widoku menu - zwalniam."); Drop("inny widok"); }
                string why = Load(view, entry, menu);
                if (why != null)
                {
                    _skipView = view; _skipMenu = menu;
                    Log.Info(Pfx(entry) + "karta nie weszla dla menu " + menu + " (" + why + ") - menu gry jak dotad.");
                }
            }
            else if (want && mine && !string.Equals(menu, _ownerMenu, StringComparison.Ordinal))
            {
                // 622e: drugie menu z rejestru w tym samym widoku (np. miasto -> podmenu) - ten sam film, nowy tytul, uklad i liczby
                _menuSwaps++;
                if (_menuSwaps <= 30 || _menuSwaps % 100 == 0) Log.Info(Pfx(entry) + "karta: menu " + (_ownerMenu ?? "-") + " -> " + menu + " (" + entry.Name + ", zmian " + _menuSwaps + ").");
                _ownerMenu = menu;
                _vm.SetEntry(entry, menu);
                _factsAt = Environment.TickCount; _dirty = false;
            }
            else if (!want && mine)
            {
                string why;
                if (entry == null) why = "menu " + (menu ?? "-");
                else if (_broken) why = "karta wylaczona po bledach";
                else if (!entry.On()) why = "klucz MCM NIE (" + entry.Name + ")";
                else why = "menu " + menu + ": " + (MenuCard622.BlockReason(entry) ?? "warunek");
                Restore(view, why);
            }
            if (!want && _skipView != null) { _skipView = null; _skipMenu = null; }
        }

        /// <summary>623a: polozenie karty w poziomie - po lewej w miejscu menu gry (GameMenuParent: HorizontalAlignment Left, MarginLeft 27) albo na srodku
        /// (jak 622). Rozmiary i przesuniecie w pionie daje VM (wiazania); wyrownania w poziomie nie wiazemy, wiec ustawiamy je na widgecie filmu.</summary>
        private static void Place(object view)
        {
            var vm = _vm;
            if (vm == null || view == null) return;
            try
            {
                var layer = _fLayer.GetValue(view) as GauntletLayer;
                var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
                var w = root != null ? root.FindChild("GameMenuParent", true) : null;
                if (w == null) return;
                MenuCard622.PlaceH623(w, vm.IsLeft);   // 623x: wspolny uklad lewy (takze widoki Card5 z paska mapy)
                // 623d: jedna siatka lupu zamiast dwoch (ukryta tez budowala miniatury) - kolumny z kodu; ColumnCount nie da sie wiazac z VM karty, bo siatka ma
                // DataSource={PlunderItems} (atrybuty wiaza sie z lista, pulapka 622k)
                // 623o: kolumny wedlug pergaminu (waska karta po lewej i na srodku - 6, duza karta 622 - 10)
                int cols = vm.IsTallCard ? 6 : 10;
                var grid = root.FindChild("ArmPlunderGrid623", true) as TaleWorlds.GauntletUI.BaseTypes.GridWidget;
                if (grid != null && grid.ColumnCount != cols) grid.ColumnCount = cols;
                _placed = true;
            }
            catch (Exception e) { Stumble("Place", e); }
        }

        private static int _fitAt, _fitLogs;

        // ------------------------------------------------------------ 299r3: rama B (CardDress299), wysokosc z tresci (R2-64)

        private static int _dressN;
        private static TaleWorlds.GauntletUI.BaseTypes.Widget _dressBox, _dressContent;

        /// <summary>299r3: co 3 takty znaczniki A299* (nowe wiersze opcji), co takt pomiar tresci - karta tak wysoka jak tresc (min. 420), dol pola tresci na
        /// krawedzi pelnego wiersza (bez ucietych "Trade", "Wait here"); lewy panel osady i karta na srodku tak samo.</summary>
        private static void Dress299Tick(object view)
        {
            var vm = _vm;
            if (vm == null) return;
            var layer = _fLayer.GetValue(view) as GauntletLayer;
            var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
            if (root == null) return;
            if ((++_dressN % 3) == 1)
            {
                bool b = CardDress299.Dress(root);
                if (b != vm.IsB) vm.SetB299(b);
            }
            if (!vm.IsB || !vm.IsTallCard) return;
            if (_dressBox == null || _dressBox.ParentWidget == null) { _dressBox = root.FindChild("GameMenuParent", true); _dressContent = null; }
            if (_dressBox != null && _dressContent == null) _dressContent = _dressBox.FindChild("Content", true);
            float cu, vu;
            if (CardDress299.Measure(_dressContent, vm.BodyHMax, out cu, out vu)) vm.Fit299(vu, cu > vu + 1f);
        }

        /// <summary>623j: nowy uklad karty - pomiar dziennika (FitLog623) w najblizszym takcie, bez czekania 0,25 s na stary limit.</summary>
        internal static void RefitSoon623() { _fitAt = unchecked(Environment.TickCount - 1000); }

        /// <summary>623g (zdjecie at-623 karta5-menu-lewo-town: dziennik gry w lewym dolnym rogu zaslanial dolne opcje karty po lewej): co 0,25 s - karta po lewej,
        /// dziennik w rogu (MapChatLog.LeftLogTopPx) - przewijana tresc karty konczy sie 12 jednostek nad polem wiadomosci (wszystkie opcje widoczne albo do
        /// przewiniecia nad dziennikiem). Pergamin i reszta karty bez zmian; dziennik obok menu albo karta na srodku - tresc pelnej wysokosci.
        /// 623i: dziennik na pergaminie po prawej (MapChatLog.ParchShown623, klucz ParchmentLog623) - dziennik gry schowany, karta po lewej pelnej wysokosci.</summary>
        private static void FitLog623(object view)
        {
            var vm = _vm;
            if (vm == null || unchecked(Environment.TickCount - _fitAt) < 250) return;
            _fitAt = Environment.TickCount;
            float maxBottom = -1f;
            try { vm.Rebox623(); } catch (Exception e) { Stumble("Rebox623", e); }   // 623s3: gora karty na srodku pod nakladka menu
            try
            {
                float logTop = vm.IsLeft && !MapChatLog.ParchShown623 ? MapChatLog.LeftLogTopPx : -1f;
                if (logTop > 0f)
                {
                    var layer = _fLayer.GetValue(view) as GauntletLayer;
                    var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
                    var w = root != null ? root.FindChild("GameMenuParent", true) : null;
                    if (w != null && w.SuggestedHeight > 1f && w.ScaledSuggestedHeight > 1f)
                    {
                        float k = w.ScaledSuggestedHeight / w.SuggestedHeight;   // piksele na jednostke karty
                        float top = 0f;
                        int n = 0;
                        for (var p = w; p != null && n < 64; p = p.ParentWidget, n++) top += p.Top;
                        maxBottom = (logTop - top) / k - 12f;
                    }
                }
                float before = vm.BodyH;
                if (vm.FitBody623(maxBottom) && _fitLogs < 4)
                {
                    _fitLogs++;
                    Log.Info(P + "623g: karta menu " + (_ownerMenu ?? "-") + " po lewej - tresc " + (maxBottom > 0f ? "nad dziennikiem" : "pelnej wysokosci") + " (BodyH "
                             + before.ToString("0", Inv) + " -> " + vm.BodyH.ToString("0", Inv) + ").");
                }
            }
            catch (Exception e) { Stumble("FitLog623", e); }
        }

        /// <summary>623a: z ticku widoku z karta - klucz MCM (albo zdjecie autotestu) zmienil uklad: nowy pergamin (waski/duzy), uklad VM i polozenie widgetu.
        /// Polozenie, ktore nie weszlo przy ladowaniu - jeszcze kilka prob.</summary>
        private static void PlacementTick(object view)
        {
            var vm = _vm;
            if (vm == null) return;
            bool want = WantLeft;
            if (want == vm.IsLeft) _placeFailWant = -1;   // 623d: klucz wrocil - nastepna zmiana probuje od nowa
            else if (_placeFailWant != (want ? 1 : 0))
            {
                bool left = want;
                bool tall = StoryPictures.FindFile(Card5.Dir, Stem(false, true)) != null;   // 623o: waski pergamin takze na srodku
                if (left && !tall) { left = false; _placeFailWant = 1; }
                if (left != vm.IsLeft && tall == vm.IsTallCard)
                {
                    // 623o: ten sam pergamin po lewej i na srodku - tylko polozenie w poziomie (bez ponownego wczytania tekstury)
                    vm.SetPlacement(left, null, tall);
                    _placed = false; _placeTries = 0;
                    _placeSwitches++;
                    if (_placeSwitches <= 20 || _placeSwitches % 100 == 0)
                        Log.Info(P + "623o: karta menu " + (_ownerMenu ?? "-") + " - uklad " + (left ? "po lewej" : "na srodku") + " (ta sama waska karta, zmian " + _placeSwitches + ").");
                }
                else if (left != vm.IsLeft)
                {
                    string stem = Stem(vm.HasBanner, tall);
                    if (StoryPictures.FindFile(Card5.Dir, stem) == null) stem = Stem(false, tall);
                    string how;
                    string sprite = StoryPictures.Acquire(StylB299.Sub(Card5.Dir, stem), stem, out how);   // 299: styl B
                    if (sprite == null)
                    {
                        if (!_placeFailLogged) { _placeFailLogged = true; Log.Info(P + "623a: pergamin " + stem + " nie wszedl (" + how + ") - uklad karty bez zmian."); }
                        _placeFailWant = want ? 1 : 0;
                        if (!_placed && _placeTries < 10) { _placeTries++; Place(view); }
                        return;
                    }
                    _sprite = sprite;
                    vm.SetPlacement(left, sprite, tall);
                    _placed = false; _placeTries = 0;
                    _placeSwitches++;
                    if (_placeSwitches <= 20 || _placeSwitches % 100 == 0)
                        Log.Info(P + "623a: karta menu " + (_ownerMenu ?? "-") + " - uklad " + (left ? "po lewej" : "na srodku") + " (pergamin " + how + ", zmian " + _placeSwitches + ").");
                }
            }
            if (!_placed && _placeTries < 10) { _placeTries++; Place(view); }
        }

        private static void Gain(object view)
        {
            try { if (_mGain != null) _mGain.Invoke(view, new object[] { 0.25f }); } catch (Exception e) { Stumble("Gain", e); }
        }

        private static string Pfx(MenuCardEntry622 e) { return e == null || e.Camp ? P : MenuCard622.P; }

        /// <summary>null - karta zaladowana; inaczej powod (menu gry zostaje albo wraca).</summary>
        private static string Load(object view, MenuCardEntry622 entry, string menu)
        {
            var layer = _fLayer.GetValue(view) as GauntletLayer;
            var gvm = _pVm.GetValue(view, null) as GameMenuVM;
            var old = _fMovie.GetValue(view) as GauntletMovieIdentifier;
            if (layer == null || gvm == null) return "brak warstwy albo GameMenuVM";
            string why = Card5.Unavailable(Movie);
            if (why != null) return why;
            BannerImageIdentifierVM bvm = CardDress299.ContextBannerVM();   // 299r3 (R2-63): herb wlasciciela osady / przywodcy spotkanej partii; brak - gracz
            bool left = WantLeft;
            bool tall = StoryPictures.FindFile(Card5.Dir, Stem(false, true)) != null;   // 623o: na srodku ta sama waska karta co po lewej
            if (!tall)
            {
                left = false;   // 623a: brak waskiego pergaminu - duza karta 622 na srodku (duzego pergaminu nie rozciagamy)
                if (!_tallMissingLogged) { _tallMissingLogged = true; Log.Info(P + "623a: brak pliku " + Stem(false, true) + ".png w Images/Card5 - karta menu na srodku (duza karta 622) zamiast waskiej."); }
            }
            string stem = Stem(bvm != null, tall);
            if (StoryPictures.FindFile(Card5.Dir, stem) == null) { try { if (bvm != null) bvm.OnFinalize(); } catch { } bvm = null; stem = Stem(false, tall); }
            string how;
            string sprite = StoryPictures.Acquire(StylB299.Sub(Card5.Dir, stem), stem, out how);   // 299: styl B
            if (sprite == null) { try { if (bvm != null) bvm.OnFinalize(); } catch { } return "pergamin " + stem + " - " + how; }
            CampCard5VM vm = null;
            bool released = false, assigned = false;
            try
            {
                vm = new CampCard5VM(gvm, sprite, bvm, entry, menu, left, tall);
                bvm = null;
                try { MBInformationManager.HideInformations(); } catch { }
                if (old != null) { layer.ReleaseMovie(old); released = true; }
                var nm = layer.LoadMovie(Movie, vm);
                if (nm == null) throw new InvalidOperationException("LoadMovie " + Movie + " = null");
                _fMovie.SetValue(view, nm);
                assigned = true;
                try { ScreenManager.TrySetFocus(layer); } catch { }
                Gain(view);
                _owner = view; _vm = vm; _sprite = sprite; _dirty = false; _ownerMenu = menu; _factsAt = Environment.TickCount;
                _placed = false; _placeTries = 0; _placeFailWant = -1;
                Place(view);
                _dressN = 0; _dressBox = null; _dressContent = null;
                try { vm.SetB299(CardDress299.Dress(layer.UIContext != null ? layer.UIContext.Root : null)); } catch (Exception e) { Stumble("Dress299", e); }   // 299r3: rama B
                _loads++;
                if (_loads <= 40 || _loads % 100 == 0)
                    Log.Info(Pfx(entry) + "karta zaladowana dla menu " + menu + " (" + (vm.HasBanner ? "herb z kontekstu" : "wilk - brak herbu") + ", pergamin " + how + (vm.IsB ? " + rama B 299r3" : "") + ") | opcji " + vm.Options.Count
                             + ", liczb " + vm.Facts.Count + ", skala " + vm.CardScale.ToString("0.00", Inv) + ", uklad " + (vm.IsLeft ? "po lewej" : "na srodku")
                             + (_placed ? "" : " (polozenie w nastepnej klatce)") + " | zaladowan w sesji " + _loads + ".");
                return null;
            }
            catch (Exception e)
            {
                Stumble("Load", e);
                Fail();
                if (released && !assigned)
                {
                    if (!LoadVanilla(view, layer, gvm)) _vanillaRetry = view;
                }
                try { if (vm != null) vm.OnFinalize(); else if (bvm != null) bvm.OnFinalize(); } catch { }
                try { StoryPictures.Drop(sprite); } catch { }
                return "wyjatek " + e.GetType().Name;
            }
        }

        private static void Fail()
        {
            _fails++;
            if (_fails >= 3 && !_broken) { _broken = true; Log.Info(P + "3 bledy podmiany - karta obozu wylaczona do konca sesji, menu gry jak dotad."); }
        }

        private static void Restore(object view, string why)
        {
            try
            {
                var layer = _fLayer.GetValue(view) as GauntletLayer;
                var gvm = _pVm.GetValue(view, null) as GameMenuVM;
                var cur = _fMovie.GetValue(view) as GauntletMovieIdentifier;
                if (layer != null && gvm != null)
                {
                    try { MBInformationManager.HideInformations(); } catch { }
                    // Recenzja 619: pole _movie zostaje przy zwolnionym filmie do udanego LoadMovie - null wywrocilby OnFinalize gry
                    // (GauntletLayer.ReleaseMovie(null) czyta MovieName), a drugie zwolnienie juz zwolnionego to tylko FailedAssert.
                    if (cur != null) layer.ReleaseMovie(cur);
                    if (!LoadVanilla(view, layer, gvm)) { _vanillaRetry = view; Log.Info(P + "menu gry nie wrocilo - ponowna proba w nastepnej klatce."); }
                }
                _restores++;
            }
            catch (Exception e) { Stumble("Restore", e); Fail(); }
            Drop(why);
        }

        /// <summary>Recenzja 619: wczytuje film menu gry; pole _movie widoku ustawiane tylko po udanym LoadMovie. false - nie wyszlo (pole zostaje puste).</summary>
        private static bool LoadVanilla(object view, GauntletLayer layer, GameMenuVM gvm)
        {
            try
            {
                var nm = layer.LoadMovie(VanillaMovie, gvm);
                if (nm == null) return false;
                _fMovie.SetValue(view, nm);
                try { ScreenManager.TrySetFocus(layer); } catch { }
                Gain(view);
                return true;
            }
            catch (Exception e) { Stumble("LoadVanilla", e); return false; }
        }

        /// <summary>Recenzja 619: druga (ostatnia) proba przywrocenia menu gry po nieudanym Restore - z ticku widoku, nie z kliku.</summary>
        private static void RetryVanilla(object view)
        {
            if (view == null || !ReferenceEquals(_vanillaRetry, view)) return;
            _vanillaRetry = null;
            try
            {
                var layer = _fLayer.GetValue(view) as GauntletLayer;
                var gvm = _pVm.GetValue(view, null) as GameMenuVM;
                if (layer == null || gvm == null) return;
                var cur = _fMovie.GetValue(view) as GauntletMovieIdentifier;
                if (cur != null && cur.Movie != null && !cur.Movie.IsReleased) return;   // film juz jest (np. podmieniony gdzie indziej)
                Log.Info(P + "ponowna proba menu gry: " + (LoadVanilla(view, layer, gvm) ? "wrocilo." : "nie wyszlo."));
            }
            catch (Exception e) { Stumble("RetryVanilla", e); }
        }

        private static void Drop(string why)
        {
            var vm = _vm; string sprite = _sprite;
            string was = _ownerMenu;
            _vm = null; _owner = null; _sprite = null; _dirty = false; _ownerMenu = null; _placed = false; _placeFailWant = -1;
            MenuCard622.PausedText623(false);   // 623s3: napis PAUSED z powrotem jak w grze
            if (_placeOverride != 0)
            {
                _placeOverride = 0;   // 623a: zdjecie w drugim ukladzie przerwane - nastepna karta wedlug klucza MCM
                try { StewardReport618.MenuCardGone623(); } catch { }
            }
            try { if (vm != null) vm.OnFinalize(); } catch (Exception e) { Stumble("Drop.OnFinalize", e); }
            if (sprite != null) { try { StoryPictures.Drop(sprite); } catch { } }
            if (vm != null && (_restores <= 40 || _restores % 100 == 0)) Log.Info(P + "karta zdjeta (menu " + (was ?? "-") + ") (" + why + ") | zaladowan " + _loads + ", powrotow do menu gry " + _restores + ", bledow " + _fails + ".");
        }

        internal static void GameEnd()
        {
            // widok menu konczy sie razem z ekranem mapy (FinalizePostfix); tu tylko bezpiecznik pamieci
            if (_vm != null) Drop("wyjscie z kampanii");
            _skipView = null; _skipMenu = null; _photoTime = false; _vanillaRetry = null; _placeOverride = 0;
        }

        // ------------------------------------------------------------ liczby obozu (przy zaladowaniu i po kliku/odswiezeniu menu - nie co klatke)

        private static string SeasonName(CampaignTime.Seasons s)
        {
            switch (s)
            {
                case CampaignTime.Seasons.Spring: return "Spring";
                case CampaignTime.Seasons.Summer: return "Summer";
                case CampaignTime.Seasons.Autumn: return "Autumn";
                default: return "Winter";
            }
        }

        private static string WeatherName(MapWeatherModel.WeatherEvent w, out int tone)
        {
            tone = Card5RowVM.Plain;
            switch (w)
            {
                case MapWeatherModel.WeatherEvent.LightRain: return "light rain";
                case MapWeatherModel.WeatherEvent.HeavyRain: tone = Card5RowVM.Loss; return "heavy rain";
                case MapWeatherModel.WeatherEvent.Snowy: return "snow";
                case MapWeatherModel.WeatherEvent.Blizzard: tone = Card5RowVM.Loss; return "blizzard";
                default: return "clear";
            }
        }

        internal static string Nights(int n) { return n == 0 ? "none" : n + (n == 1 ? " night" : " nights"); }
        internal static string Days(int n) { return n + (n == 1 ? " day" : " days"); }

        /// <summary>Liczby obozu (prawdziwe dane biezacej gry): pora, pora roku i pogoda, dlug snu, odpoczynek doby, morale, zdolni, ranni, jedzenie, zaraza (w oblezeniu).</summary>
        internal static List<Card5RowVM> BuildFacts()
        {
            var list = new List<Card5RowVM>();
            var mp = MobileParty.MainParty;
            if (Campaign.Current == null || mp == null) return list;
            try
            {
                var now = CampaignTime.Now;
                int h = now.GetHourOfDay;
                bool night = MenuCard622.Night299(now, h);   // 299r4 (R3-74): ta sama noc co sen i musztra (21:00 to juz noc)
                list.Add(new Card5RowVM("Hour", h.ToString("00", Inv) + ":00, " + (night ? "night" : "day"), Card5RowVM.Plain,
                    "The hour of the day. While you stay in camp time stands still - it moves only when you sleep, train or walk the camp."));
            }
            catch (Exception e) { Stumble("Facts.Hour", e); }
            try
            {
                bool winter = WinterBite.WinterNow();
                string season = SeasonName(WesterosClimate.Now());
                int tone = winter ? Card5RowVM.Loss : Card5RowVM.Plain;
                string wtxt = null;
                var wm = Campaign.Current.Models != null ? Campaign.Current.Models.MapWeatherModel : null;
                if (wm != null)
                {
                    int wt;
                    var p = mp.GetPosition2D;
                    wtxt = WeatherName(wm.GetWeatherEventInPosition(p), out wt);
                    if (wt == Card5RowVM.Loss) tone = Card5RowVM.Loss;
                }
                list.Add(new Card5RowVM("Season", season + (wtxt != null ? ", " + wtxt : ""), tone,
                    "The season and the weather where you stand." + (winter ? " Winter: the party eats more and the horses need fodder." : "")));
            }
            catch (Exception e) { Stumble("Facts.Season", e); }
            try
            {
                int d = NightRest.Debt;
                list.Add(new Card5RowVM("Sleep owed", Nights(d), d == 0 ? Card5RowVM.Gain : Card5RowVM.Loss,
                    "Nights without enough sleep (at most 3). Sleep owed slows the march and lowers morale until you sleep it off."));
                float r = NightRest.RestTodayHours619, need = NightRest.BaseHours();
                list.Add(new Card5RowVM("Rest today", r.ToString("0.#", Inv) + " of " + need.ToString("0.#", Inv) + " h", r >= need ? Card5RowVM.Gain : Card5RowVM.Plain,
                    "Hours of rest counted for this day; at dawn they are weighed against the hours the party needs."));
            }
            catch (Exception e) { Stumble("Facts.Sleep", e); }
            try
            {
                float m = mp.Morale;
                list.Add(new Card5RowVM("Morale", ((int)Math.Round(m)).ToString(Inv), m < 30f ? Card5RowVM.Loss : (m >= 70f ? Card5RowVM.Gain : Card5RowVM.Plain),
                    "The party's morale (0 to 100)."));
            }
            catch (Exception e) { Stumble("Facts.Morale", e); }
            try
            {
                var ro = mp.MemberRoster;
                if (ro != null)
                {
                    int total = ro.TotalManCount, wounded = ro.TotalWounded;
                    list.Add(new Card5RowVM("Fit to fight", Card5.N(Math.Max(0, total - wounded)) + " of " + Card5.N(total), Card5RowVM.Plain,
                        "Men in your party able to fight, you and your companions included."));
                    list.Add(new Card5RowVM("Wounded", wounded == 0 ? "none" : Card5.N(wounded), wounded == 0 ? Card5RowVM.Gain : (wounded * 4 > total ? Card5RowVM.Loss : Card5RowVM.Plain),
                        "Wounded men in your party, heroes included."));
                }
            }
            catch (Exception e) { Stumble("Facts.Men", e); }
            try
            {
                int fd = mp.GetNumDaysForFoodToLast();
                bool none = mp.TotalFoodAtInventory <= 0;
                list.Add(new Card5RowVM("Food", none ? "none left" : Days(fd), none || fd < 3 ? Card5RowVM.Loss : Card5RowVM.Plain,
                    "How many days the food in your baggage lasts at the present rate of eating."));
            }
            catch (Exception e) { Stumble("Facts.Food", e); }
            try
            {
                var camp = mp.BesiegerCamp;
                SiegeEvent ev = camp != null ? camp.SiegeEvent : null;
                if (ev != null)
                {
                    int days = (int)ev.SiegeStartTime.ElapsedDaysUntilNow;
                    var s = Settings.Current;
                    string val; int tone;
                    if (s == null || !s.SiegeSicknessEnabled) { val = "none"; tone = Card5RowVM.Plain; }
                    else if (CampFever.Spared(ev) != null) { val = "spared"; tone = Card5RowVM.Gain; }
                    else
                    {
                        int incub = Math.Max(1, s.SiegeSicknessIncubationDays);
                        if (days < incub) { val = "stirs in " + Days(incub - days); tone = Card5RowVM.Plain; }
                        else { val = "rife"; tone = Card5RowVM.Loss; }
                    }
                    list.Add(new Card5RowVM("Camp fever", val, tone,
                        "Long sieges breed camp fever: the sick lie down among the wounded and some of them die. This is day " + (days + 1) + " of the siege."));
                }
            }
            catch (Exception e) { Stumble("Facts.Fever", e); }
            return list;
        }

        internal static string DateText()
        {
            try { return CampaignTime.Now.ToString(); } catch { return ""; }
        }

        /// <summary>Krotka linia stanu do kart decyzji (Night Falls, panel O): dlug snu, morale, jedzenie.</summary>
        internal static string StatusLine()
        {
            try
            {
                var mp = MobileParty.MainParty;
                if (mp == null) return "";
                int fd = mp.GetNumDaysForFoodToLast();
                return "Sleep owed: " + Nights(NightRest.Debt) + "   -   Morale " + ((int)Math.Round(mp.Morale)).ToString(Inv)
                       + "   -   Food: " + (mp.TotalFoodAtInventory <= 0 ? "none left" : Days(fd));
            }
            catch (Exception e) { Stumble("StatusLine", e); return ""; }
        }

        // ------------------------------------------------------------ autotest zdjec (StewardReport618, flaga armoury-raport618.flag)

        private static bool _photoTime;
        private static CampaignTimeControlMode _photoMode;

        /// <summary>Otwiera menu obozu do zdjecia (bez namiotu, bez skutkow - tylko ActivateGameMenu). null - otwarte; inaczej powod pominiecia.</summary>
        internal static string PhotoOpen()
        {
            if (!_hooked) return "latki karty obozu nie wpiete";
            if (!KeyOn) return "klucz Camp Menu As Parchment Card NIE";
            if (_broken) return "karta wylaczona po bledach";
            var c = Campaign.Current;
            var mp = MobileParty.MainParty;
            if (c == null || mp == null) return "brak kampanii";
            var st = GameStateManager.Current != null ? GameStateManager.Current.ActiveState as MapState : null;
            if (st == null || st.AtMenu || c.CurrentMenuContext != null) return "nie czysta mapa (menu albo inny stan)";
            if (Mission.Current != null) return "misja";
            if (mp.CurrentSettlement != null || mp.MapEvent != null || mp.IsCurrentlyAtSea || PlayerEncounter.Current != null || mp.BesiegerCamp != null)
                return "gracz w osadzie, bitwie, oblezeniu, spotkaniu albo na morzu";
            if (NightRest.SleepingNow || NightRest.PlayerCamped) return "gracz juz spi albo stoi w obozie";
            _photoMode = c.TimeControlMode;
            _photoTime = true;
            GameMenu.ActivateGameMenu(MenuId);
            return null;
        }

        /// <summary>622e: id menu, dla ktorego karta stoi teraz (null - menu gry).</summary>
        internal static string LoadedMenu { get { return _vm != null ? _ownerMenu : null; } }

        /// <summary>Menu obozu z autotestu stoi, a karta zaladowana.</summary>
        internal static bool PhotoReady { get { return _vm != null && Campaign.Current != null && Campaign.Current.CurrentMenuContext != null
                                                       && Campaign.Current.CurrentMenuContext.GameMenu != null && Campaign.Current.CurrentMenuContext.GameMenu.StringId == MenuId; } }

        internal static string PhotoNote()
        {
            var vm = _vm;
            return vm == null ? "-" : "opcji " + vm.Options.Count + ", liczb " + vm.Facts.Count;
        }

        /// <summary>Wyjscie z menu obozu po zdjeciu (zwykle menu, nie menu oczekiwania - ExitToLast z taktu aplikacji, nie z ticku menu) i czas jak przed zdjeciem.</summary>
        internal static void PhotoClose()
        {
            try
            {
                var c = Campaign.Current;
                if (c != null && c.CurrentMenuContext != null && c.CurrentMenuContext.GameMenu != null && c.CurrentMenuContext.GameMenu.StringId == MenuId)
                    GameMenu.ExitToLast();
                if (_photoTime && c != null) c.TimeControlMode = _photoMode;
            }
            catch (Exception e) { Stumble("PhotoClose", e); }
            _photoTime = false;
        }
    }

    /// <summary>619b: korzen filmu ArmCampCard5 - pergamin, herb, naglowek z liczbami obozu, GameMenuVM gry (Menu) i lustro opcji (Options).
    /// 622e: wpis rejestru MenuCard622 (tytul, podtytul, liczby), uklad z nakladki menu (skala i przesuniecie - przy skali 1 dokladnie liczby 619b), obrazek menu gry.</summary>
    /// <summary>622k: para liczb w jednym wierszu karty menu (lewa i prawa kolumna); prawa moze byc pusta.</summary>
    internal sealed class CampFactPairVM : ViewModel
    {
        private readonly Card5RowVM _l, _r; private readonly float _s;
        internal CampFactPairVM(Card5RowVM l, Card5RowVM r, float s) { _l = l; _r = r ?? new Card5RowVM("", ""); _s = s > 0f ? s : 1f; if (r == null) _r.SetScale(_s); }
        [DataSourceProperty] public Card5RowVM Left { get { return _l; } }
        [DataSourceProperty] public Card5RowVM Right { get { return _r; } }
        [DataSourceProperty] public bool HasRight { get { return !string.IsNullOrEmpty(_r.Label); } }
        [DataSourceProperty] public float GapW { get { return 12f * _s; } }
        [DataSourceProperty] public float CampRowH { get { return Card5RowVM.CampRowHeight; } }
    }

    internal sealed class CampCard5VM : ViewModel
    {
        private readonly GameMenuVM _menu;
        private readonly MBBindingList<CampOptionRowVM> _options = new MBBindingList<CampOptionRowVM>();
        private readonly MBBindingList<Card5RowVM> _facts = new MBBindingList<Card5RowVM>();
        private readonly MBBindingList<CampFactPairVM> _factPairs = new MBBindingList<CampFactPairVM>();   // 622k: liczby parami (dwie kolumny bez GridWidget - atrybuty widgetu z DataSource wiaza sie do listy, nie do karty)
        private string _sprite;
        private BannerImageIdentifierVM _banner;
        private string _subtitle = "", _title = "", _bg = "";
        private bool _hooked;
        private MenuCardEntry622 _entry;
        private string _menuId;
        private float _s = 1f, _y;
        private bool _bgReady;
        // 623a: uklad po lewej (waski pergamin w miejscu menu gry) - wlasne rozmiary; na srodku liczone ze skali _s jak w 622
        private bool _left;
        private bool _tall;   // 623o: waski wysoki pergamin (po lewej i - od 623o - takze na srodku); false tylko bez pliku card5_heraldic_tall (duza karta 622)
        private float _cardW, _cardH, _bannerTop, _bannerW, _bannerH, _titleTop, _titleW, _subTop, _bodyTop, _bodyW, _bodyH, _bodyX, _gridW, _cellW, _picW, _picH, _rowS = 1f;

        // 299r3: karta B (CardDress299) - staly uklad naglowka, kartusz herbu, wysokosc z tresci, opcje B, rama obrazu
        private bool _b;
        private float _bodyHMax, _fitBody = -1f;
        internal float BodyHMax { get { return _bodyHMax; } }

        internal void SetB299(bool b)
        {
            if (b == _b) return;
            _b = b; _fitBody = -1f;
            foreach (var r in _options) { try { r.SetB(_b); } catch { } }
            Relayout();
            RefreshFacts();
            foreach (var n in BProps) OnPropertyChanged(n);
        }

        internal void Fit299(float visible, bool overflow)
        {
            bool fade = _b && overflow;
            if (fade != _fade299) { _fade299 = fade; OnPropertyChanged("ShowFade299"); }
            if (!_b || Math.Abs(visible - _fitBody) < 1f) return;
            _fitBody = visible;
            Relayout();
        }

        private bool _fade299;
        /// <summary>Recenzja 299r3 (R2-64): tresc dluzsza niz pole - maska zaniku 20 j. u dolu pola (fade_b), po przewinieciu wiersz nie konczy sie ostra krawedzia.</summary>
        [DataSourceProperty] public bool ShowFade299 { get { return _fade299; } }

        private static readonly string[] BProps = { "IsB", "NotB", "ShowCrest", "CrestTop", "DividerTop", "PicShiftY", "ShowEngrPort", "ShowEngrArena",
                                                    "ShowEmblemCrown", "ShowEngr", "ShowPicture", "PicH", "PicEngrH", "MenuTextC", "MenuTextL", "ShowWaitCaption", "MenuText" };

        // ------------------------------------------------------------ 299r4 (kryt-r3 R3-69, R3-71, R3-74, R3-75, R3-76)

        private string _bannerCode;
        /// <summary>R3-69: herb kartusza liczony od nowa przy kazdej zmianie liczb (zmiana menu w tym samym widoku: miasto -> port, oboz -> sen) -
        /// dotad zostawal herb z chwili wczytania karty (Hook/Sweetport z herbem poprzedniej osady). Gracz bez herbu z godlem - znak korony.</summary>
        private void RefreshCrest()
        {
            if (!_b || !_tall) return;
            Banner nb = null;
            try { string why; nb = CardDress299.ContextBanner(out why); } catch { nb = null; }
            string code = nb != null ? nb.BannerCode : "";
            if (_bannerCode != null && code == _bannerCode) return;
            if (_bannerCode == null && _banner == null && code.Length == 0) { _bannerCode = ""; return; }
            var old = _banner;
            _banner = nb != null ? CardDress299.BannerVM(nb) : null;
            _bannerCode = code;
            try { if (old != null && !ReferenceEquals(old, _banner)) old.OnFinalize(); } catch { }
            OnPropertyChanged("Banner"); OnPropertyChanged("ShowBanner"); OnPropertyChanged("ShowCrest"); OnPropertyChanged("ShowEmblemCrown");
            OnPropertyChanged("CrestInitial"); OnPropertyChanged("ShowCrestInitial");
        }
        [DataSourceProperty] public bool ShowEmblemCrown { get { return _b && _tall && _banner == null; } }
        /// <summary>299r5 (R4-67): herb jednolity - inicjal rodu na polu herbu w kartuszu.</summary>
        [DataSourceProperty] public string CrestInitial { get { return _b && _tall && _banner != null ? CardDress299.InitialFor(_banner.Id) : ""; } }
        [DataSourceProperty] public bool ShowCrestInitial { get { return CrestInitial.Length > 0; } }

        private string _engr;
        /// <summary>R3-76: rycina sepia slotu obrazu wedlug rodzaju miejsca (arena, port, lochy, zaulek/karczma, twierdza, kryjowka, oboz; inaczej rodzaj
        /// osady). Slot obrazu zawsze obecny - bez osady i bez obrazu menu rycina obozu.</summary>
        private string EngrFor()
        {
            string m = _menuId ?? "";
            Func<string, bool> has = delegate (string x) { return m.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0; };
            if (has("arena") || has("tournament")) return "arena";
            if (has("dungeon") || has("prison")) return "dungeon";
            if (m.StartsWith("port", StringComparison.OrdinalIgnoreCase) || has("_port") || has("harbour") || has("shipyard")) return "port";
            if (has("backstreet") || has("tavern") || has("_inn")) return "tavern";
            if (has("barrack") || has("recruit") || has("garrison")) return "barracks";   // 299r5 (R4-72): koszary - wlasna rycina
            if (has("keep") || has("lords_hall") || has("lordshall")) return "keep";
            if (has("hideout")) return "hideout";
            if (has("camp") || has("sleep") || has("drill") || has("night")) return "camp";
            try
            {
                var s = Settlement.CurrentSettlement;
                if (s != null)
                {
                    if (s.IsHideout) return "hideout";
                    if (has("wait") && (s.IsTown || s.IsCastle)) return "wait";   // recenzja r5 pkt 7: czekanie w miescie/zamku - brama i klepsydra
                    if (s.IsVillage) return "village";
                    if (s.IsCastle) return "castle";
                    if (s.IsTown) return "town";
                }
            }
            catch { }
            return null;   // recenzja pkt 1: spotkanie z partia / menu bez osady - bez ryciny (nie oboz)
        }
        [DataSourceProperty] public bool ShowEngr { get { return _engr != null; } }
        /// <summary>R3-71: obraz 72 j. przy wiecej niz 6 opcjach (lista ma miejsce), inaczej 104 j.</summary>
        [DataSourceProperty] public float PicH { get { return _b && _tall ? (_options.Count > 6 ? 72f : 104f) : _picH; } }
        /// <summary>Rycina 388 x 96 j. w proporcji, kadrowana do PicH.</summary>
        [DataSourceProperty] public float PicEngrH { get { return _picW * 96f / 388f; } }

        // R3-75: opis menu bez "(Undefined hideout type)"; R3-71: w B wyrownany do lewej
        [DataSourceProperty] public string MenuText
        {
            get
            {
                string t = "";
                try { t = _menu != null ? (_menu.ContextText ?? "") : ""; } catch { t = ""; }
                t = CleanText(t);
                if (t.Trim().Length < 3) t = "";   // 299r5 (R4-74): '.' jako opis karty spotkania - bez pustego akapitu
                // R3-71 (recenzja pkt 6): w B przy dlugiej liscie opcji (> 6) opis najwyzej 4 linie - do konca zdania, ktore sie miesci
                if (_b && _tall && _options.Count > 6) t = Lines4(t, _bodyW - 34f, 18f);
                return t;
            }
        }

        /// <summary>Opis menu przyciety do 4 linii pismem font w polu w: ostatnie pelne zdanie, ktore sie miesci (inaczej slowa + "..."). Tekst z linkami
        /// (&lt;a ...&gt;) zostaje caly - ciecie rozerwaloby znacznik.</summary>
        internal static string Lines4(string t, float w, float font)
        {
            if (string.IsNullOrEmpty(t) || t.IndexOf('<') >= 0 || Card5.Lines(t, w, font) <= 4) return t;
            int best = -1;
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if ((c == '.' || c == '!' || c == '?') && (i + 1 == t.Length || t[i + 1] == ' ' || t[i + 1] == '\n'))
                {
                    if (Card5.Lines(t.Substring(0, i + 1), w, font) <= 4) best = i + 1; else break;
                }
            }
            if (best > 20) return t.Substring(0, best);
            string cut = t;
            while (cut.Length > 20 && Card5.Lines(cut + "...", w, font) > 4)
            {
                int sp = cut.LastIndexOf(' ');
                cut = sp > 10 ? cut.Substring(0, sp) : cut.Substring(0, cut.Length - 10);
            }
            return cut.TrimEnd(',', ';', ':', ' ') + "...";
        }
        internal static string CleanText(string t)
        {
            if (string.IsNullOrEmpty(t)) return "";
            int i = t.IndexOf("(Undefined", StringComparison.OrdinalIgnoreCase);
            if (i >= 0)
            {
                int j = t.IndexOf(')', i);
                if (j > i) t = (t.Substring(0, i) + t.Substring(j + 1)).Trim();
            }
            return t;
        }
        [DataSourceProperty] public bool MenuTextC { get { return !_b; } }
        [DataSourceProperty] public bool MenuTextL { get { return _b; } }
        public void ExecuteLink(string link) { try { if (_menu != null) _menu.ExecuteLink(link); } catch (Exception e) { Log.Error("CampCard5VM.ExecuteLink", e); } }
        private void OnMenuProp(object s, PropertyChangedEventArgs e)
        {
            if (e != null && e.PropertyName == "ContextText") OnPropertyChanged("MenuText");
        }

        // R3-74: pasek menu oczekiwania - podpis z tej samej wartosci co pasek (Progress), zegar karty co takt
        private string _waitCaption = "";
        private int _hourSeen = -1, _pctSeen = -1;
        private string _progSeen;
        [DataSourceProperty] public string WaitCaption { get { return _waitCaption; } }
        [DataSourceProperty] public bool ShowWaitCaption { get { return _b && _waitCaption.Length > 0; } }
        /// <summary>R3-74 / recenzja 299r4 pkt 5: co klatke tylko liczba calkowita procentu i odczyt napisu gry (bez nowych napisow); podpis budowany
        /// przy zmianie: "40% - 3 h left" (godziny z napisu paska gry - pierwsza liczba), bez liczby - sam procent.</summary>
        internal bool WaitTick299()
        {
            bool refreshed = false;
            try
            {
                var pl = _menu != null ? _menu.ProgressItemList : null;
                if (pl != null && pl.Count > 0 && pl[0] != null)
                {
                    var it = pl[0];
                    int pct = (int)Math.Round(Math.Max(0f, Math.Min(100f, it.Progress)));
                    string pt = null;
                    try { pt = it.ProgressText; } catch { pt = null; }
                    if (pct != _pctSeen || !ReferenceEquals(pt, _progSeen))
                    {
                        _pctSeen = pct; _progSeen = pt;
                        string cap = pct.ToString(CultureInfo.InvariantCulture) + "%";
                        int hrs = FirstNumber(pt);
                        if (hrs >= 0) cap += " - " + hrs.ToString(CultureInfo.InvariantCulture) + " h left";
                        if (cap != _waitCaption) { _waitCaption = cap; OnPropertyChanged("WaitCaption"); OnPropertyChanged("ShowWaitCaption"); }
                    }
                    int h = CampaignTime.Now.GetHourOfDay;
                    if (h != _hourSeen) { if (_hourSeen >= 0) { RefreshFacts(); refreshed = true; } _hourSeen = h; }
                }
                else if (_waitCaption.Length > 0) { _waitCaption = ""; _pctSeen = -1; _progSeen = null; OnPropertyChanged("WaitCaption"); OnPropertyChanged("ShowWaitCaption"); }
            }
            catch { }
            return refreshed;
        }

        /// <summary>Pierwsza liczba calkowita w napisie (np. "3 hours left" - 3); -1 - brak.</summary>
        private static int FirstNumber(string s)
        {
            if (string.IsNullOrEmpty(s)) return -1;
            int v = -1;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= '0' && c <= '9') { v = (v < 0 ? 0 : v * 10) + (c - '0'); if (v > 100000) return -1; }
                else if (v >= 0) break;
            }
            return v;
        }

        /// <summary>R3-74: tytul kart oczekiwania (dotad pusty pas 60 j.): musztra, noc (w osadzie - jej nazwa), pusty tytul - nazwa osady albo oboz.</summary>
        private string WaitTitle(string t)
        {
            try
            {
                var s = Settlement.CurrentSettlement;
                if (_menuId == "arm_camp_drill_wait") return "Camp - Drill";
                if (_menuId == "arm_sleep_wait") return (s != null && s.Name != null ? s.Name.ToString() : "Camp") + " - Night";
                if (string.IsNullOrEmpty(t)) return s != null && s.Name != null ? s.Name.ToString() : (PartyWords.NoTroops ? "Your Camp" : "The Camp");
            }
            catch { }
            return t;
        }

        private CampOptionRowVM Row(GameMenuItemVM it)
        {
            var r = new CampOptionRowVM(it, _tall);
            if (_b) r.SetB(true);
            return r;
        }

        internal CampCard5VM(GameMenuVM menu, string sprite, BannerImageIdentifierVM banner, MenuCardEntry622 entry, string menuId, bool left, bool tall)
        {
            _menu = menu; _sprite = sprite ?? ""; _banner = banner; _entry = entry; _menuId = menuId; _left = left; _tall = tall || left;
            Rebuild();
            if (_menu != null && _menu.ItemList != null) { _menu.ItemList.ListChanged += OnItems; _hooked = true; }
            if (_menu != null) { try { _menu.PropertyChanged += OnMenuProp; } catch { } }
            Relayout();
            RefreshFacts();
        }

        /// <summary>622e: inne menu z rejestru w tym samym widoku - nowy wpis, uklad i liczby (opcje odswieza gra przez ItemList).</summary>
        internal void SetEntry(MenuCardEntry622 entry, string menuId)
        {
            _entry = entry; _menuId = menuId;
            Relayout();
            RefreshFacts();
        }

        private void Relayout()
        {
            var ov = GameMenu.MenuOverlayType.None;
            try
            {
                var mc = _menu != null ? _menu.MenuContext : null;
                if (mc != null && mc.GameMenu != null) ov = mc.GameMenu.OverlayType;
            }
            catch { }
            float s, y;
            if (_tall)
            {
                // 623o: na srodku ta sama karta co po lewej (rozmiar, pion, uklad) - polozenie w poziomie ustawia Place
                // 623a: po lewej - wysokosc i pion jak menu gry; polozenia z pergaminu card5_heraldic_tall (500x880 jednostek projektu, f - rozciagniecie w pionie)
                float h;
                // Recenzja 623o: na srodku przy nakladce osady karta nie moze wchodzic pod portrety notabli; po lewej menu gry stoi obok nakladki - bez zmian.
                // 623s3: na srodku od zmierzonego dolu nakladki (MenuCard622.CentreBox623 - jak kazda karta Card5), nie na sztywno od 180,5
                if (_left) MenuCard622.LayoutLeft(ov, out h, out y);
                else MenuCard622.CentreBox623(ov, out h, out y);
                float f = h / MenuCard622.LeftDesignH;
                if (Math.Abs(h - _cardH) >= 1f || Math.Abs(y - _y) >= 1f) _bodyMaxBottom = -1f;   // 623h: stary limit liczony od poprzedniej gory/wysokosci karty - pelna tresc do nowego pomiaru FitLog623 (do 0,25 s)
                CampMenuCard619.RefitSoon623();   // 623j: po kazdym ukladzie po lewej limit mierzony od nowa w najblizszym takcie
                _s = 1f; _y = y;
                _cardW = MenuCard622.LeftW; _cardH = h;
                _bannerTop = 50f * f; _bannerW = 66f; _bannerH = 80f;
                _titleTop = 142f * f; _titleW = 420f; _subTop = 182f * f;
                _bodyTop = 228f * f; _bodyW = 416f; _bodyH = BodyCap623(572f * f); _bodyX = 4f;
                _gridW = 388f; _cellW = 388f; _picW = 388f; _picH = 76f;
                _rowS = _gridW / 338f;
                if (_b)
                {
                    // 299r3 (R2-60/63/64): rama B 9-slice - naglowek w stalych jednostkach (kartusz 22..123, tytul 140, podtytul 182, ozdobnik 210),
                    // tresc od 226 do 36 j. nad dolem karty (rama 12 + 24); karta nizsza, gdy tresc krotsza (gora karty zostaje)
                    _bannerTop = 44f; _bannerW = 55f; _bannerH = 67f;
                    _titleTop = 140f; _subTop = 182f; _bodyTop = 226f;
                    _picH = 96f;
                    // 299r5 (R4-70): na srodku gora = dol nakladki + 16, dol = pasek - 24 liczy MenuCard622.CentreBox623 (dawne -18 j. tu zbedne)
                    _bodyH = BodyCap623(h - _bodyTop - CardDress299.BottomPad);
                    _bodyHMax = _bodyH;
                    if (_fitBody > 0f && _fitBody < _bodyH - 0.5f)
                    {
                        float nh = Math.Max(CardDress299.MinH, h - (_bodyH - _fitBody));
                        _bodyH -= h - nh;
                        _cardH = nh;
                        _y = y + (nh - h) / 2f;
                    }
                }
                else _bodyHMax = _bodyH;
            }
            else
            {
                MenuCard622.Layout(_entry, ov, out s, out y);
                _s = s; _y = y;
                _cardW = 900f * s; _cardH = 1040f * s;
                _bannerTop = 68f * s; _bannerW = 96f * s; _bannerH = 116f * s;
                _titleTop = 215f * s; _titleW = 700f * s; _subTop = 265f * s;
                _bodyTop = 322f * s; _bodyW = 730f * s; _bodyH = 622f * s; _bodyX = 8f * s;   // 622l: tresc konczy sie nad dolnymi rozetami pergaminu
                _gridW = 700f * s; _cellW = 350f * s; _picW = 680f * s; _picH = 120f * s;
                _rowS = s;
            }
            foreach (var n in LayoutProps) OnPropertyChanged(n);
        }

        /// <summary>623s3: karta na srodku - nakladka menu urosla/zmalala (pomiar MenuCard622.OverlayBottom623) - nowy uklad; true - zmieniony.</summary>
        internal bool Rebox623()
        {
            if (_left || !_tall) return false;
            var ov = GameMenu.MenuOverlayType.None;
            try
            {
                var mc = _menu != null ? _menu.MenuContext : null;
                if (mc != null && mc.GameMenu != null) ov = mc.GameMenu.OverlayType;
            }
            catch { }
            float h, y;
            MenuCard622.CentreBox623(ov, out h, out y);
            if (Math.Abs(h - _cardH) < 1f && Math.Abs(y - _y) < 1f) return false;
            Relayout();
            return true;
        }

        private float _bodyMaxBottom = -1f;   // 623g: dol tresci karty po lewej (jednostki karty od jej gory) - nad dziennikiem; -1 bez limitu

        private float BodyCap623(float full)
        {
            if (!_tall || _bodyMaxBottom <= 0f) return full;
            return Math.Min(full, Math.Max(160f, _bodyMaxBottom - _bodyTop));   // 623h: minimum 160 nigdy ponad pelna wysokosc
        }

        /// <summary>623g: nowy limit dolu tresci (CampMenuCard619.FitLog623); true - wysokosc tresci zmieniona.</summary>
        internal bool FitBody623(float maxBottom)
        {
            if (Math.Abs(maxBottom - _bodyMaxBottom) < 1f) return false;
            _bodyMaxBottom = maxBottom;
            if (!_tall) return false;
            if (_b) { float before = _bodyH; Relayout(); return Math.Abs(before - _bodyH) >= 1f; }   // 299r3: uklad B liczy limit w Relayout
            float f = _cardH / MenuCard622.LeftDesignH;
            float h = BodyCap623(572f * f);
            if (Math.Abs(h - _bodyH) < 1f) return false;
            _bodyH = h;
            OnPropertyChanged("BodyH");
            return true;
        }

        private static readonly string[] LayoutProps = { "CardW", "CardH", "CardY", "BannerTop", "BannerW", "BannerH", "TitleTop", "TitleW", "SubTop", "BodyTop", "BodyW",
                                                         "BodyH", "BodyX", "GridW", "CellW", "PicW", "PicH", "PicInnerH", "IsLeft", "IsCentre", "IsTall", "IsBig", "ShowDim", "InkW" };

        /// <summary>623a: nowy uklad (po lewej / na srodku) z nowym pergaminem - rozmiary, liczby (jedna kolumna po lewej) i wiersze opcji (mniejsze pismo po lewej).
        /// 623o: tall - waski pergamin (po lewej zawsze; na srodku tez, gdy plik jest) - sprite null, gdy pergamin bez zmian (tylko polozenie w poziomie).</summary>
        internal void SetPlacement(bool left, string sprite, bool tall)
        {
            if (left != _left) _bodyMaxBottom = -1f;   // 623j: limit z poprzedniego pobytu po lewej (inna gora dziennika) - nie uzywac, pomiar od nowa
            _left = left;
            _tall = tall || left;
            if (!string.IsNullOrEmpty(sprite)) { _sprite = sprite; OnPropertyChanged("ParchmentSprite"); }
            Relayout();
            foreach (var r in _options) { try { r.SetLeft(_tall); } catch { } }
            RefreshFacts();
        }

        internal bool IsTallCard { get { return _tall; } }

        internal float CardScale { get { return _s; } }

        internal bool HasBanner { get { return _banner != null; } }

        /// <summary>Lustro ItemList gry - jeden wiersz na opcje, w tej samej kolejnosci (zmiana listy w srodku kliku - jak lista gry w starym filmie).</summary>
        private void OnItems(object sender, ListChangedEventArgs e)
        {
            try
            {
                var src = _menu != null ? _menu.ItemList : null;
                if (src == null) return;
                switch (e.ListChangedType)
                {
                    case ListChangedType.ItemAdded:
                        if (e.NewIndex >= 0 && e.NewIndex <= _options.Count && e.NewIndex < src.Count) _options.Insert(e.NewIndex, Row(src[e.NewIndex]));
                        else { Rebuild(); return; }
                        break;
                    case ListChangedType.ItemBeforeDeleted:
                        if (e.NewIndex >= 0 && e.NewIndex < _options.Count) { var r = _options[e.NewIndex]; _options.RemoveAt(e.NewIndex); r.OnFinalize(); }
                        return;   // licznik zgodny dopiero po ItemDeleted
                    case ListChangedType.ItemDeleted:
                        break;
                    default:
                        Rebuild();
                        return;
                }
                if (_options.Count != src.Count) Rebuild();
                OnPropertyChanged("PicH"); OnPropertyChanged("PicShiftY"); OnPropertyChanged("MenuText");   // 299r4 (R3-71): obraz nizszy i opis krotszy przy dlugiej liscie
            }
            catch (Exception ex) { Log.Error("CampCard5VM.OnItems", ex); }
        }

        private void Rebuild()
        {
            foreach (var r in _options) { try { r.OnFinalize(); } catch { } }
            _options.Clear();
            var src = _menu != null ? _menu.ItemList : null;
            if (src == null) return;
            for (int i = 0; i < src.Count; i++) _options.Add(Row(src[i]));
        }

        internal void RefreshFacts()
        {
            foreach (var f in _facts) { try { f.OnFinalize(); } catch { } }
            _facts.Clear();
            _factPairs.Clear();
            List<Card5RowVM> rows = null;
            try { rows = _entry != null && _entry.Facts != null ? _entry.Facts(_menuId) : CampMenuCard619.BuildFacts(); }
            catch (Exception e) { Log.Error("CampCard5VM.RefreshFacts " + (_menuId ?? "-"), e); }
            int vmax = Math.Max(8, (int)(0.62f * 338f * _rowS / 9f));   // recenzja 622: wartosc w jednej linii pola ValueW (pismo 19 - ok. 9 px na znak); 299r3: pole do 62% wiersza
            if (rows != null) foreach (var f in rows)
                {
                    f.SetScale(_rowS);
                    if (_b) f.ClipToWidth(f.RowW, 19f); else f.ClipValue(vmax);   // 299r5 (R4-69): w B wartosc w 1 linii kolumny ValueW
                    _facts.Add(f);
                }
            if (_tall) { foreach (var f in _facts) _factPairs.Add(new CampFactPairVM(f, null, _rowS)); }   // 623a: waska karta - jedna kolumna
            else for (int i = 0; i < _facts.Count; i += 2) _factPairs.Add(new CampFactPairVM(_facts[i], i + 1 < _facts.Count ? _facts[i + 1] : null, _s));
            try { _subtitle = _entry != null && _entry.Subtitle != null ? (_entry.Subtitle(_menuId, _menu) ?? "") : CampMenuCard619.DateText(); } catch { _subtitle = ""; }
            try { _title = _entry != null && _entry.Title != null ? (_entry.Title(_menuId, _menu) ?? "") : (PartyWords.NoTroops ? "Your Camp" : "The Camp"); } catch { _title = ""; }
            if (_b && _tall) _title = WaitTitle(_title);   // 299r4 (R3-74)
            RefreshCrest();                                 // 299r4 (R3-69)
            if (_tall && _b)
            {
                _title = Fit(_title.ToUpperInvariant(), (int)(_titleW / 18f));   // 299r3 (R2-63): tytul wersalikami (szersze o ok. 20%)
                if (EngrFor() == "hideout") _subtitle = "Hideout - " + CampMenuCard619.DateText();   // 299r5 (R4-74): bez 'Before the hideo... -'
                _subtitle = FitSub(_subtitle, _titleW);                             // R2-64: podtytul bez "Wi..." - mniejsze pismo zamiast ciecia
            }
            else if (_tall)
            {
                _title = Fit(_title, (int)(_titleW / 15f));        // 623a: po lewej pismo 30 i 18
                _subtitle = Fit(_subtitle, (int)(_titleW / 9f));
            }
            else
            {
                _title = Fit(_title, (int)(700f * _s / 19f));       // recenzja 622: tytul (pismo 40) i podtytul (21) w jednej linii - stala wysokosc pola
                _subtitle = Fit(_subtitle, (int)(700f * _s / 10f));
            }
            try { _bg = _menu != null ? (_menu.Background ?? "") : ""; } catch { _bg = ""; }
            _bgReady = _entry != null && _entry.Picture && SpriteReady(_bg);
            // 299r4 (R3-76) / recenzja pkt 1: rycina tylko gdy menu nie ma wlasnego obrazu (albo wies - obraz gry to samo niebo); spotkanie bez osady - bez ryciny
            string ek = _b && _tall ? EngrFor() : null;
            // 299r5d (JEFF 27.11: "zdjecia w prostokacie byly dobre, po co to zmieniac ... teraz wyglada slabo te rysunki"): obraz menu gry
            // (zdjecie miasta, zamku, wsi...) ma pierwszenstwo ZAWSZE; rycina sepii tylko gdy menu nie ma wlasnego obrazu. Nie zamieniac zdjec na ryciny.
            if (ek != null && _bgReady) ek = null;
            _engr = ek != null && CardArt299.Engraving(ek) != null ? ek : null;
            CardDress299.EngrKind = _engr;
            OnPropertyChanged("ShowEngr"); OnPropertyChanged("PicH");
            OnPropertyChanged("Subtitle"); OnPropertyChanged("Title"); OnPropertyChanged("MenuBackground"); OnPropertyChanged("ShowPicture");
            OnPropertyChanged("ShowEngrPort"); OnPropertyChanged("ShowEngrArena"); OnPropertyChanged("PicShiftY");
            OnPropertyChanged("SubL"); OnPropertyChanged("SubM"); OnPropertyChanged("SubS"); OnPropertyChanged("ShowCrest");
        }

        private int _subSize = 18;

        /// <summary>299r3 (R2-64: podtytul "Year 301, Day 99, Wi..."): pismo 18, 16 albo 14 - pierwsze, w ktorym podtytul miesci sie w jednej linii;
        /// dopiero dluzszy niz linia pismem 14 - skrocony.</summary>
        private string FitSub(string s, float w)
        {
            s = (s ?? "").Replace('\n', ' ');
            if (Card5.Lines(s, w, 18f) == 1) _subSize = 18;
            else if (Card5.Lines(s, w, 16f) == 1) _subSize = 16;
            else
            {
                // 299r4 (R3-75): podtytul nie mniejszy niz 16. Recenzja pkt 8: data zostaje - skracane jest miejsce ("Before the hid... - Summer 12, 301");
                // dopiero gdy na miejsce zostaje < 8 znakow - samo miejsce (data jest tez na pasku mapy)
                _subSize = 16;
                int k = s.LastIndexOf(" - ", StringComparison.Ordinal);
                int total = (int)(w / 8f * 0.92f);
                if (k > 0)
                {
                    string place = s.Substring(0, k), date = s.Substring(k + 3);
                    int room = total - date.Length - 3;
                    if (room >= 8) s = Fit(place, room) + " - " + date;
                    else s = Fit(place, total);
                }
                else s = Fit(s, total);
            }
            OnPropertyChanged("SubL"); OnPropertyChanged("SubM"); OnPropertyChanged("SubS");
            return s;
        }
        [DataSourceProperty] public bool SubL { get { return _tall && (!_b || _subSize == 18); } }
        [DataSourceProperty] public bool SubM { get { return _tall && _b && _subSize == 16; } }
        [DataSourceProperty] public bool SubS { get { return _tall && _b && _subSize == 14; } }

        private static string Fit(string s, int max)
        {
            s = (s ?? "").Replace('\n', ' ');
            return max < 8 || s.Length <= max ? s : s.Substring(0, max - 3).TrimEnd() + "...";
        }

        [DataSourceProperty] public string ParchmentSprite { get { return _sprite; } }
        [DataSourceProperty] public bool ShowBanner { get { return _banner != null; } }
        [DataSourceProperty] public BannerImageIdentifierVM Banner { get { return _banner; } }
        [DataSourceProperty] public string Title { get { return _title; } }
        [DataSourceProperty] public string MenuBackground { get { return _bg; } }
        [DataSourceProperty] public bool ShowPicture { get { return _bgReady && _engr == null; } }   // wies: rycina zamiast nieba (reszta - obraz menu)
        [DataSourceProperty] public bool IsB { get { return _b; } }
        [DataSourceProperty] public bool NotB { get { return !_b; } }
        [DataSourceProperty] public bool ShowCrest { get { return _b && _tall; } }   // 299r4 (R3-69): herb albo znak korony - nigdy pusty kartusz
        [DataSourceProperty] public float CrestTop { get { return 22f; } }
        [DataSourceProperty] public float DividerTop { get { return 210f; } }
        /// <summary>299r3 (R2-66): kadr obrazu menu do punktu ok. 62% wysokosci (nie srodek - wies to bylo niebo, zamek ciemna sciana): obraz w pasku
        /// przesuniety w gore o 12% nadmiaru.</summary>
        [DataSourceProperty] public float PicShiftY { get { return _b ? -(PicInnerH - PicH) * 0.12f : 0f; } }
        /// <summary>299r3 (R2-66): brak obrazu menu - rycina sepia (port: kotwica, arena: szranki) zamiast dziury.</summary>
        [DataSourceProperty] public bool ShowEngrPort { get { return _b && _tall && !_bgReady && _menuId != null && _menuId.IndexOf("port", StringComparison.OrdinalIgnoreCase) >= 0; } }
        [DataSourceProperty] public bool ShowEngrArena { get { return _b && _tall && !_bgReady && _menuId != null && _menuId.IndexOf("arena", StringComparison.OrdinalIgnoreCase) >= 0; } }

        /// <summary>622e: obrazek menu gry tylko, gdy sprite jest w SpriteData (inaczej pusta ramka) - sprawdzane przy liczeniu, nie co klatke.</summary>
        private static bool SpriteReady(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            try
            {
                var data = UIResourceManager.SpriteData;
                var sp = data != null ? data.GetSprite(name) : null;
                return sp != null;
            }
            catch { return false; }
        }

        // 622e: uklad karty (skala 1 = liczby 619b: 900x1040 na srodku); 623a: po lewej wlasne liczby (Relayout)
        [DataSourceProperty] public float CardW { get { return _cardW; } }
        [DataSourceProperty] public float CardH { get { return _cardH; } }
        [DataSourceProperty] public float CardY { get { return _y; } }
        [DataSourceProperty] public float BannerTop { get { return _bannerTop; } }
        [DataSourceProperty] public float BannerW { get { return _bannerW; } }
        [DataSourceProperty] public float BannerH { get { return _bannerH; } }
        [DataSourceProperty] public float TitleTop { get { return _titleTop; } }
        [DataSourceProperty] public float TitleW { get { return _titleW; } }
        [DataSourceProperty] public float SubTop { get { return _subTop; } }
        [DataSourceProperty] public float BodyTop { get { return _bodyTop; } }
        [DataSourceProperty] public float BodyW { get { return _bodyW; } }
        [DataSourceProperty] public float BodyH { get { return _bodyH; } }
        [DataSourceProperty] public float BodyX { get { return _bodyX; } }
        [DataSourceProperty] public float GridW { get { return _gridW; } }
        [DataSourceProperty] public float CellW { get { return _cellW; } }
        [DataSourceProperty] public float PicW { get { return _picW; } }
        [DataSourceProperty] public float PicInnerH { get { return _picW * 891f / 493f; } }
        /// <summary>623a: uklad po lewej (mniejsze pismo tytulu i opcji, siatka lupu 6 kolumn, bez przyciemnienia mapy) albo na srodku (622).</summary>
        [DataSourceProperty] public bool IsLeft { get { return _left; } }
        [DataSourceProperty] public bool IsCentre { get { return !_left; } }
        /// <summary>623o: uklad waskiej karty (pismo tytulu 30 / opcji 20, liczby w jednej kolumnie) - po lewej i na srodku; IsBig - duza karta 622 (zapas bez pliku).</summary>
        [DataSourceProperty] public bool IsTall { get { return _tall; } }
        [DataSourceProperty] public bool IsBig { get { return !_tall; } }
        [DataSourceProperty] public bool ShowDim { get { return !_left; } }
        [DataSourceProperty] public float InkW { get { return _tall ? 300f : 420f; } }
        [DataSourceProperty] public string Subtitle { get { return _subtitle; } }
        [DataSourceProperty] public GameMenuVM Menu { get { return _menu; } }
        [DataSourceProperty] public MBBindingList<CampOptionRowVM> Options { get { return _options; } }
        [DataSourceProperty] public MBBindingList<Card5RowVM> Facts { get { return _facts; } }
        [DataSourceProperty] public MBBindingList<CampFactPairVM> FactPairs { get { return _factPairs; } }

        public override void OnFinalize()
        {
            base.OnFinalize();
            if (_hooked) { try { _menu.ItemList.ListChanged -= OnItems; } catch { } _hooked = false; }
            foreach (var r in _options) { try { r.OnFinalize(); } catch { } }
            foreach (var f in _facts) { try { f.OnFinalize(); } catch { } }
            try { if (_banner != null) _banner.OnFinalize(); } catch { }
            _banner = null;
            try { if (_menu != null) _menu.PropertyChanged -= OnMenuProp; } catch { }
            if (CardDress299.EngrKind == _engr) CardDress299.EngrKind = null;
        }
    }

    /// <summary>619b: wiersz opcji karty obozu - lustro GameMenuItemVM gry (napis, wlaczenie, podpowiedz, opcja wyjscia). Klik = ExecuteAction gry (skutek opcji);
    /// wylaczona - powod w wiadomosci (jak przyciski Card5), najechanie - podpowiedz gry (u wylaczonej: powod).</summary>
    internal sealed class CampOptionRowVM : ViewModel
    {
        private readonly GameMenuItemVM _it;
        private bool _hover, _hooked, _left;

        internal CampOptionRowVM(GameMenuItemVM it, bool left)
        {
            _it = it; _left = left;
            try { _lastQuests = it != null ? it.Quests : null; _lastKey = it != null ? it.ShortcutKey : null; } catch { }
            if (_it != null)
            {
                _it.PropertyChanged += OnSrc;
                _it.PropertyChangedWithValue += OnSrcValue;
                _it.PropertyChangedWithBoolValue += OnSrcBool;
                _hooked = true;
            }
        }

        private void OnSrc(object s, PropertyChangedEventArgs e) { Changed(); }
        private void OnSrcValue(object s, PropertyChangedWithValueEventArgs e) { Changed(); }
        private void OnSrcBool(object s, PropertyChangedWithBoolValueEventArgs e) { Changed(); }

        private void Changed()
        {
            OnPropertyChanged("Text"); OnPropertyChanged("IsEnabled"); OnPropertyChanged("IsDisabled"); OnPropertyChanged("Shown");
            OnPropertyChanged("ShowPlain"); OnPropertyChanged("ShowLeave"); OnPropertyChanged("IsHover");
            TextChanged();
            // recenzja 622: listy znacznikow zadan / klawisza pada tylko przy zmianie listy (inaczej Gauntlet buduje je od nowa przy kazdej zmianie opcji)
            object q = Quests, k = ShortcutKey;
            if (!ReferenceEquals(q, _lastQuests)) { _lastQuests = q; OnPropertyChanged("Quests"); }
            if (!ReferenceEquals(k, _lastKey)) { _lastKey = k; OnPropertyChanged("ShortcutKey"); }
        }

        private object _lastQuests, _lastKey;

        /// <summary>Recenzja 622: nazwy zadan opcji (podpowiedz znacznika zadania w menu gry) - dopisane do podpowiedzi wiersza.</summary>
        private string QuestTip()
        {
            try
            {
                var qs = _it != null ? _it.Quests : null;
                if (qs == null || qs.Count == 0) return null;
                var sb = new System.Text.StringBuilder();
                foreach (var q in qs)
                {
                    var h = q != null ? q.QuestHint : null;
                    string s = h != null && h.HintText != null ? h.HintText.ToString() : null;
                    if (string.IsNullOrEmpty(s)) continue;
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(s);
                }
                return sb.Length > 0 ? sb.ToString() : null;
            }
            catch { return null; }
        }

        private bool En { get { try { return _it != null && _it.IsEnabled; } catch { return false; } } }
        private bool Leave
        {
            get
            {
                try { return _it != null && _it.GameMenuOption != null && _it.GameMenuOption.IsLeave; } catch { return false; }
            }
        }

        private string Tip()
        {
            try
            {
                var h = _it != null ? _it.ItemHint : null;
                var t = h != null ? h.HintText : null;
                string s = t != null ? t.ToString() : null;
                return string.IsNullOrEmpty(s) ? null : s;
            }
            catch { return null; }
        }

        [DataSourceProperty] public string Text { get { try { return _it != null ? (_it.Item ?? "") : ""; } catch { return ""; } } }
        [DataSourceProperty] public bool IsEnabled { get { return En; } }
        [DataSourceProperty] public bool IsDisabled { get { return !En; } }
        [DataSourceProperty] public bool ShowPlain { get { return En && !Leave; } }
        [DataSourceProperty] public bool ShowLeave { get { return En && Leave; } }
        [DataSourceProperty] public bool IsHover { get { return _hover && En; } }
        /// <summary>623a: napis opcji w dwoch rozmiarach - na srodku pismo 23 (jak 622), po lewej 20 (waska karta).</summary>
        [DataSourceProperty] public bool TxtPlain { get { return !_left && ShowPlain; } }
        [DataSourceProperty] public bool TxtLeave { get { return !_left && ShowLeave; } }
        [DataSourceProperty] public bool TxtOff { get { return !_left && !En; } }
        [DataSourceProperty] public bool TxtPlainL { get { return _left && ShowPlain; } }
        [DataSourceProperty] public bool TxtLeaveL { get { return _left && ShowLeave; } }
        [DataSourceProperty] public bool TxtOffL { get { return _left && !En; } }

        // 299r3 (R2-65): opcja w stylu B - punktor-medalion, ciemny napis 18; hover - skora z jasnym napisem i mosiezna listwa 4 j.; wylaczona - przygaszona
        // (powod w dymku). Opcja wyjscia - ciemna rubryka. Styl inny niz B - wyglad 623 (TxtPlain*/NotB).
        private bool _b;
        internal void SetB(bool b)
        {
            if (b == _b) return;
            _b = b;
            OnPropertyChanged("IsB"); OnPropertyChanged("NotB"); BChanged();
        }
        private void BChanged()
        {
            OnPropertyChanged("BPlain"); OnPropertyChanged("BLeave"); OnPropertyChanged("BHover"); OnPropertyChanged("BOff");
            OnPropertyChanged("BBulletOn"); OnPropertyChanged("BBulletOff"); OnPropertyChanged("RowH");
        }
        [DataSourceProperty] public bool IsB { get { return _b; } }
        [DataSourceProperty] public bool NotB { get { return !_b; } }
        // 299r4 (R3-73): czerwien tylko dla opcji niszczacych (atak, rabunek, egzekucja...) - wyjscie/powrot ("Stop waiting", "Back to town") zwykla czernia
        [DataSourceProperty] public bool BPlain { get { return _b && En && !_hover && !Card5.Destructive(Text); } }
        [DataSourceProperty] public bool BLeave { get { return _b && En && !_hover && Card5.Destructive(Text); } }
        /// <summary>299r5 (R4-70): najmniejsza wysokosc wiersza (wiersz rosnie z napisem - CoverChildren): 44 j. w B, 46 j. poza B.
        /// Recenzja r5 pkt 4: w B dolna granica z szacunku linii napisu (LinesB, 44 + 22 na kazda nastepna linie) - gdyby RichTextWidget nie podal
        /// wysokosci przy CoverChildren, dlugie opcje i tak sie nie naloza; pomiar Gauntlet moze wiersz tylko powiekszyc.</summary>
        [DataSourceProperty] public float RowH { get { return _b ? 44f + (Card5.LinesB(Text, 290f, 18f) - 1) * 22f : 46f; } }
        /// <summary>299r5 (R4-70: puste przerwy 60-90 j. po ukrytych opcjach): opcja bez napisu (ukryta przez gre albo inny mod) zwija wiersz.</summary>
        [DataSourceProperty] public bool Shown { get { return !string.IsNullOrWhiteSpace(Text); } }
        [DataSourceProperty] public bool BHover { get { return _b && En && _hover; } }
        [DataSourceProperty] public bool BOff { get { return _b && !En; } }
        [DataSourceProperty] public bool BBulletOn { get { return _b && En; } }
        [DataSourceProperty] public bool BBulletOff { get { return _b && !En; } }

        internal void SetLeft(bool left)
        {
            if (_left == left) return;
            _left = left;
            TextChanged();
        }

        private void TextChanged()
        {
            if (_b) BChanged();
            OnPropertyChanged("TxtPlain"); OnPropertyChanged("TxtLeave"); OnPropertyChanged("TxtOff");
            OnPropertyChanged("TxtPlainL"); OnPropertyChanged("TxtLeaveL"); OnPropertyChanged("TxtOffL");
        }
        /// <summary>622e: znaczniki zadan opcji (jak w menu gry) i klawisz pada (tylko kontroler - na klawiaturze niewidoczny, jak w menu gry).</summary>
        [DataSourceProperty] public MBBindingList<QuestMarkerVM> Quests { get { try { return _it != null ? _it.Quests : null; } catch { return null; } } }
        [DataSourceProperty] public ViewModel ShortcutKey { get { try { return _it != null ? _it.ShortcutKey : null; } catch { return null; } } }

        public void ExecuteClick()
        {
            if (_it == null) return;
            try { MBInformationManager.HideInformations(); } catch { }
            if (!En)
            {
                string r = Tip();
                if (r != null) { try { InformationManager.DisplayMessage(new InformationMessage(r)); } catch { } }
                return;
            }
            _it.ExecuteAction();   // skutek opcji gry (MenuContext.InvokeConsequence) - jak klik w starym menu
        }

        public void ExecuteHoverBegin()
        {
            _hover = true; OnPropertyChanged("IsHover"); if (_b) BChanged();
            string t = Tip(), qt = QuestTip();
            if (qt != null) t = t != null ? t + "\n\n" + qt : qt;
            if (t != null) { try { ParchTip623.Show(t); } catch { } }
        }

        public void ExecuteHoverEnd()
        {
            _hover = false; OnPropertyChanged("IsHover"); if (_b) BChanged();
            try { MBInformationManager.HideInformations(); } catch { }
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            if (_hooked && _it != null)
            {
                try { _it.PropertyChanged -= OnSrc; _it.PropertyChangedWithValue -= OnSrcValue; _it.PropertyChangedWithBoolValue -= OnSrcBool; } catch { }
                _hooked = false;
            }
        }
    }
}
