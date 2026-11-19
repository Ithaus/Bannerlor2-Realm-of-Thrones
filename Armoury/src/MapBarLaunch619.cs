using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Armoury
{
    /// <summary>
    /// 619e - PRZYCISKI STARTOWE KART STYLU 5 NA PASKU MAPY (katalog docs/WIDOKI-STYL5-KATALOG.md B "Map bar and HUD extensions"): dwa male przyciski na pergaminie
    /// nad lewa czescia zegara paska mapy - "Army" (karta przegladu armii 619d - ta sama droga co opcja "Review the army": ArmyReview.OpenFromBar619 -> OpenMain;
    /// przy kluczu ArmyReviewCard619 NIE - dawny lancuch okienek) i "Camp" (to samo co klawisz O: NightRest.CampFromBar619 -> CampPanelAsk; karta decyzji 619b
    /// albo dawne okno wyboru). Klucz MCM MapBarButtons619.
    /// LOGIKA TU (bez typow UIExtenderEx); wstawka prefabu MapBar i mixin MapBarVM - MapBarLaunchUi619.cs (rejestracja tylko, gdy klucz TAK przy starcie gry -
    /// inaczej pasek mapy dokladnie jak przed 619). Wylaczenie w trakcie gry chowa przyciski (IsShown).
    /// KLIK nic nie robi od razu: zaznacza akcje, a AppTick (klatka aplikacji, SubModuleMain.Card5Tick) sprawdza warunki jeszcze raz i otwiera okno - nigdy
    /// z ticku menu ani z wnetrza obslugi klikniecia paska. Zadnego SwitchToMenu/ExitToLast.
    /// STAN przyciskow (widoczne, czynne, powod wylaczenia w podpowiedzi) - co 0,25 s czasu rzeczywistego, tylko powiadomienia przy zmianie; zadnych liczb gry.
    /// </summary>
    internal static class MapBarLaunch619
    {
        internal const string P = "Przyciski paska (619e): ";
        private static ArmLaunch619VM _vm;
        private static object _owner;              // MapBarVM wlasciciela (mixin) - tylko do odczytu panelu zegara
        private static string _pending;
        private static float _acc;
        private static int _stumbles, _army, _camp;
        internal static int Applied;               // licznik nalozenia wstawki na prefab MapBar (getter Nodes UIExtenderEx)
        internal static string UiState = "nierejestrowane";

        internal static bool On { get { var s = Settings.Current; return s != null && s.MapBarButtons619; } }
        /// <summary>622h: przyciski Ledger (ksiega rodu) i Fleet (ksiega floty) w tym samym pasie - wlasne klucze ClanLedger622 / FleetLedger622.</summary>
        internal static bool LedgerOn { get { return ClanLedger622.On; } }
        internal static bool FleetOn { get { return FleetLedger622.On; } }
        internal static bool AnyOn { get { return On || LedgerOn || FleetOn; } }
        internal static bool Attached { get { return _vm != null; } }
        internal static bool Shown { get { return _vm != null && _vm.IsShown; } }

        internal static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 6) Log.Error("MapBarLaunch619." + where + " (potkniecie " + _stumbles + ")", e);
        }

        internal static void Attach(object owner, ArmLaunch619VM vm)
        {
            _owner = owner; _vm = vm; _acc = 1f;
            Log.Info(P + "przyciski Army i Camp podpiete do paska mapy (wstawka nalozona " + Applied + " raz(y), klucz Map Bar Buttons " + (On ? "TAK" : "NIE") + ").");
        }

        internal static void Detach(ArmLaunch619VM vm)
        {
            if (!ReferenceEquals(_vm, vm)) return;
            _vm = null; _owner = null; _pending = null;
        }

        internal static void GameEnd() { _pending = null; }

        // ------------------------------------------------------------ klik (z VM) i klatka aplikacji

        internal static void Click(string what)
        {
            var vm = _vm;
            if (vm == null || !Visible(vm, what)) return;
            string why = WhyOf(vm, what);
            if (why != null)
            {
                try { InformationManager.DisplayMessage(new InformationMessage(why)); } catch { }
                return;
            }
            _pending = what;
        }

        /// <summary>SubModuleMain.Card5Tick (co klatke): odlozony klik, a co 0,25 s stan przyciskow.</summary>
        internal static void AppTick(float dt)
        {
            if (_vm == null) return;
            try
            {
                if (_pending != null)
                {
                    string what = _pending;
                    _pending = null;
                    Run(what);
                    _acc = 1f;
                }
                _acc += dt;
                if (_acc < 0.25f) return;
                _acc = 0f;
                Refresh();
            }
            catch (Exception e) { Stumble("AppTick", e); _pending = null; }
        }

        private static bool Visible(ArmLaunch619VM vm, string what)
        {
            return what == "ledger" ? vm.LedgerShown : what == "fleet" ? vm.FleetShown : vm.IsShown;
        }

        private static string WhyOf(ArmLaunch619VM vm, string what)
        {
            return what == "army" ? vm.ArmyWhy : what == "camp" ? vm.CampWhy : what == "ledger" ? vm.LedgerWhy : vm.FleetWhy;
        }

        private static string BlockedOf(string what)
        {
            if (what == "army") return ArmyReview.BarBlocked619();
            if (what == "camp") return NightRest.CampBlocked619();
            if (what == "ledger") return ClanLedger622.Blocked();
            return FleetLedger622.Blocked();
        }

        private static void Run(string what)
        {
            // 623x: widok z paska po lewej (przyciski paska widoczne obok karty) - ten sam przycisk zamyka karte, inny przelacza na swoj widok
            if (Card5.IsLeft623 && Card5.IsLeftView623(Card5.Key))
            {
                string open = Card5.Key;
                Card5.Close("przycisk paska " + what);
                if (open == KeyOf(what)) { Log.Info(P + what + " - karta " + open + " zamknieta tym samym przyciskiem (623x)."); return; }
            }
            string why = Busy() ?? BlockedOf(what);
            if (why != null) { try { InformationManager.DisplayMessage(new InformationMessage(why)); } catch { } Log.Info(P + what + " - nie teraz (" + why + ")."); return; }
            if (what == "ledger")
            {
                Log.Info(P + "Ledger -> ksiega rodu (622h).");
                ClanLedger622.Request("pasek mapy");
            }
            else if (what == "fleet")
            {
                Log.Info(P + "Fleet -> ksiega floty (622h).");
                FleetLedger622.Request("pasek mapy");
            }
            else if (what == "army")
            {
                _army++;
                Log.Info(P + "Army -> przeglad armii (klik " + _army + " w sesji).");
                ArmyReview.OpenFromBar619();
            }
            else
            {
                _camp++;
                Log.Info(P + "Camp -> panel obozu jak klawisz O (klik " + _camp + " w sesji).");
                NightRest.CampFromBar619();
            }
        }

        /// <summary>623x: klucz karty Card5 widoku przycisku.</summary>
        private static string KeyOf(string what)
        {
            return what == "army" ? ArmyReview.CardKey619 : what == "fleet" ? FleetLedger622.CardKey : what == "ledger" ? ClanLedger622.CardKey : "oboz-panel";
        }

        /// <summary>Wspolne powody: inne okno na ekranie (karta, okienko gry, okno lupu, raport 618).</summary>
        private static string Busy()
        {
            if (Card5.IsOpen) return "Close the open card first.";
            if (Card5Ask.AnyActive()) return "Close the open window first.";
            if (SpoilsWindow.Busy) return "Close the spoils window first.";
            if (StewardReport618.IsOpen) return "Close the steward's account first.";
            return null;
        }

        private static bool CardCovers()
        {
            // 623a: karta menu po lewej (w miejscu menu gry) nie zaslania srodka dolu ekranu
            // 624z: waska karta menu na srodku konczy sie nad zegarem (623v) - tez nie zaslania; chowa tylko karta, ktorej dol schodzi na zegar
            try { return (CampMenuCard619.Loaded && CampMenuCard619.CoversBar624) || (Card5.IsOpen && !Card5.IsLeft623) || StewardReport618.IsOpen || SpoilsWindow.Busy; } catch { return false; }
        }

        private static bool PanelOn()
        {
            try
            {
                var mb = _owner as TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapBar.MapBarVM;
                var tc = mb != null ? mb.MapTimeControl : null;
                if (tc != null) return tc.IsCenterPanelEnabled;
            }
            catch { }
            var st = GameStateManager.Current != null ? GameStateManager.Current.ActiveState as MapState : null;
            return st != null && !st.AtMenu;
        }

        private static void Refresh()
        {
            var vm = _vm;
            if (vm == null) return;
            bool panel = Campaign.Current != null && Mission.Current == null && PanelOn()
                && !CardCovers();   // 622l: karta (menu jako karta, Card5, rachunek, lup) zaslania dol ekranu - przyciski schowane, zeby nie nachodzily na karte
            bool show = On && panel;
            bool ledger = LedgerOn && panel;
            bool fleet = FleetOn && panel && FleetLedger622.HasShips();   // 622h: Fleet tylko, gdy rod gracza ma statki
            vm.IsShown = show;
            vm.LedgerShown = ledger;
            vm.FleetShown = fleet;
            if (!show && !ledger && !fleet) return;
            // 623x: otwarty widok z paska po lewej - przyciski czynne: ten sam zamyka karte, inny przelacza (powody sprawdza Run po zamknieciu karty)
            if (Card5.IsLeft623 && Card5.IsLeftView623(Card5.Key))
            {
                if (show) { vm.SetArmy(null); vm.SetCamp(null); }
                if (ledger) vm.SetLedger(null);
                if (fleet) vm.SetFleet(null);
                return;
            }
            string busy = Busy();
            if (show)
            {
                vm.SetArmy(busy ?? ArmyReview.BarBlocked619());
                vm.SetCamp(busy ?? NightRest.CampBlocked619());
            }
            if (ledger) vm.SetLedger(busy ?? ClanLedger622.Blocked());
            if (fleet) vm.SetFleet(busy ?? FleetLedger622.Blocked());
        }

        // ------------------------------------------------------------ autotest zdjec (StewardReport618)

        /// <summary>null - przyciski widoczne na pasku (do zdjecia); inaczej powod.</summary>
        internal static string PhotoReady()
        {
            if (!AnyOn) return "klucze Map Bar Buttons / Clan Ledger / Fleet Ledger NIE";
            if (_vm == null) return "wstawka niepodpieta (" + UiState + ", nalozona " + Applied + " raz(y))";
            Refresh();
            return _vm.IsShown || _vm.LedgerShown || _vm.FleetShown ? null : "przyciski schowane (panel zegara nieczynny albo menu)";
        }

        internal static string PhotoNote()
        {
            var vm = _vm;
            return vm == null ? "-" : "Army " + (!vm.IsShown ? "schowany" : vm.ArmyWhy == null ? "czynny" : "wylaczony: " + vm.ArmyWhy)
                                    + ", Camp " + (!vm.IsShown ? "schowany" : vm.CampWhy == null ? "czynny" : "wylaczony: " + vm.CampWhy)
                                    + ", Ledger " + (!vm.LedgerShown ? "schowany" : vm.LedgerWhy == null ? "czynny" : "wylaczony: " + vm.LedgerWhy)
                                    + ", Fleet " + (!vm.FleetShown ? "schowany" : vm.FleetWhy == null ? "czynny" : "wylaczony: " + vm.FleetWhy);
        }

        /// <summary>Autotest: ta sama droga co klik gracza (zaznaczenie i otwarcie w nastepnej klatce). false - przycisk wylaczony.</summary>
        internal static bool PhotoClick(string what)
        {
            var vm = _vm;
            if (vm == null || !Visible(vm, what)) return false;
            if (WhyOf(vm, what) != null) return false;
            _pending = what;
            return true;
        }
    }

    /// <summary>619e: VM przyciskow paska (DataSource "{ArmLaunch619}" z mixinu MapBarVM). Wlasciwosci powiadamiaja tylko przy zmianie.</summary>
    public sealed class ArmLaunch619VM : ViewModel
    {
        private bool _shown, _armyOn = true, _campOn = true, _armyHover, _campHover;
        private string _armyWhy, _campWhy;

        // 622h: Ledger (ksiega rodu) i Fleet (ksiega floty) - widoczne wedlug wlasnych kluczy (LedgerShown / FleetShown)
        private bool _ledgerShown, _fleetShown, _ledgerOn = true, _fleetOn = true, _ledgerHover, _fleetHover;
        private string _ledgerWhy, _fleetWhy;
        internal string LedgerWhy { get { return _ledgerWhy; } }
        internal string FleetWhy { get { return _fleetWhy; } }
        internal void SetLedger(string why) { _ledgerWhy = why; LedgerOn = why == null; }
        internal void SetFleet(string why) { _fleetWhy = why; FleetOn = why == null; }
        [DataSourceProperty] public bool LedgerShown { get { return _ledgerShown; } set { if (value != _ledgerShown) { _ledgerShown = value; OnPropertyChangedWithValue(value, "LedgerShown"); } } }
        [DataSourceProperty] public bool FleetShown { get { return _fleetShown; } set { if (value != _fleetShown) { _fleetShown = value; OnPropertyChangedWithValue(value, "FleetShown"); } } }
        [DataSourceProperty] public string LedgerText { get { return "Ledger"; } }
        [DataSourceProperty] public string FleetText { get { return "Fleet"; } }
        [DataSourceProperty] public bool LedgerOn { get { return _ledgerOn; } set { if (value != _ledgerOn) { _ledgerOn = value; OnPropertyChangedWithValue(value, "LedgerOn"); OnPropertyChangedWithValue(!value, "LedgerOff"); OnPropertyChangedWithValue(LedgerHover, "LedgerHover"); } } }
        [DataSourceProperty] public bool LedgerOff { get { return !_ledgerOn; } }
        [DataSourceProperty] public bool FleetOn { get { return _fleetOn; } set { if (value != _fleetOn) { _fleetOn = value; OnPropertyChangedWithValue(value, "FleetOn"); OnPropertyChangedWithValue(!value, "FleetOff"); OnPropertyChangedWithValue(FleetHover, "FleetHover"); } } }
        [DataSourceProperty] public bool FleetOff { get { return !_fleetOn; } }
        [DataSourceProperty] public bool LedgerHover { get { return _ledgerHover && _ledgerOn; } }
        [DataSourceProperty] public bool FleetHover { get { return _fleetHover && _fleetOn; } }

        public void ExecuteLedger() { MapBarLaunch619.Click("ledger"); }
        public void ExecuteFleet() { MapBarLaunch619.Click("fleet"); }

        public void ExecuteLedgerHoverBegin()
        {
            _ledgerHover = true; OnPropertyChangedWithValue(LedgerHover, "LedgerHover");
            Hint(_ledgerWhy ?? "Clan ledger: what your clan gains and spends each day, fief by fief, with workshops, caravans, side villages and debts.");
        }

        public void ExecuteLedgerHoverEnd() { _ledgerHover = false; OnPropertyChangedWithValue(false, "LedgerHover"); Unhint(); }

        public void ExecuteFleetHoverBegin()
        {
            _fleetHover = true; OnPropertyChangedWithValue(FleetHover, "FleetHover");
            Hint(_fleetWhy ?? "Fleet ledger: your ships with their hulls, repairs, upkeep and speed.");
        }

        public void ExecuteFleetHoverEnd() { _fleetHover = false; OnPropertyChangedWithValue(false, "FleetHover"); Unhint(); }

        internal string ArmyWhy { get { return _armyWhy; } }
        internal string CampWhy { get { return _campWhy; } }

        internal void SetArmy(string why)
        {
            _armyWhy = why;
            ArmyOn = why == null;
        }

        internal void SetCamp(string why)
        {
            _campWhy = why;
            CampOn = why == null;
        }

        [DataSourceProperty] public bool IsShown { get { return _shown; } set { if (value != _shown) { _shown = value; OnPropertyChangedWithValue(value, "IsShown"); } } }
        [DataSourceProperty] public string ArmyText { get { return "Army"; } }
        [DataSourceProperty] public string CampText { get { return "Camp"; } }
        [DataSourceProperty] public bool ArmyOn { get { return _armyOn; } set { if (value != _armyOn) { _armyOn = value; OnPropertyChangedWithValue(value, "ArmyOn"); OnPropertyChangedWithValue(!value, "ArmyOff"); OnPropertyChangedWithValue(ArmyHover, "ArmyHover"); } } }
        [DataSourceProperty] public bool ArmyOff { get { return !_armyOn; } }
        [DataSourceProperty] public bool CampOn { get { return _campOn; } set { if (value != _campOn) { _campOn = value; OnPropertyChangedWithValue(value, "CampOn"); OnPropertyChangedWithValue(!value, "CampOff"); OnPropertyChangedWithValue(CampHover, "CampHover"); } } }
        [DataSourceProperty] public bool CampOff { get { return !_campOn; } }
        [DataSourceProperty] public bool ArmyHover { get { return _armyHover && _armyOn; } }
        [DataSourceProperty] public bool CampHover { get { return _campHover && _campOn; } }

        public void ExecuteArmy() { MapBarLaunch619.Click("army"); }
        public void ExecuteCamp() { MapBarLaunch619.Click("camp"); }

        public void ExecuteArmyHoverBegin()
        {
            _armyHover = true; OnPropertyChangedWithValue(ArmyHover, "ArmyHover");
            Hint(_armyWhy ?? "Review the army: your men, banners, horses and harness, supplies, march, pay, kit, news and the last battle.");
        }

        public void ExecuteArmyHoverEnd() { _armyHover = false; OnPropertyChangedWithValue(false, "ArmyHover"); Unhint(); }

        public void ExecuteCampHoverBegin()
        {
            _campHover = true; OnPropertyChangedWithValue(CampHover, "CampHover");
            Hint(_campWhy ?? "Camp: pitch the tents here or set the standing orders for nightfall (the same as the O key).");
        }

        public void ExecuteCampHoverEnd() { _campHover = false; OnPropertyChangedWithValue(false, "CampHover"); Unhint(); }

        private static void Hint(string t) { try { if (!string.IsNullOrEmpty(t)) ParchTip623.Show(t); } catch { } }
        private static void Unhint() { try { MBInformationManager.HideInformations(); } catch { } }
    }
}
