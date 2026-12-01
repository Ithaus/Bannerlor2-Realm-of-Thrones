using System;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Armoury
{
    /// <summary>
    /// NOCLEG. Jeff (30.08, nowa zasada): wojsko ma SPAC - baza 6 godzin na dobe
    /// (w obozie, pod dachem, na postoju). Dlug snu eskaluje:
    ///   1 zarwana noc  - predkosc -25%, morale -25%; odespanie 6+3 = 9 h;
    ///   2 zarwane noce - kolumna sie slania (predkosc -40%, morale -40%),
    ///                    odespanie kosztuje 6+9 = 15 h;
    ///   3 zarwane noce - wojsko ZASYPIA gdzie stoi (partia staje, predkosc -90%,
    ///                    morale -95%), odespanie 6+15 = 21 h (wzor odsetek:
    ///                    3*(2*dlug-1) godzin ponad baze).
    /// Dlug spada do ZERA dopiero po przespaniu calej sumy (baza + odsetki);
    /// przespanie samej bazy nie dolicza nowego dlugu, ale stary zostaje.
    /// Do tego szybki oboz: klawisz O na mapie stawia oboz BannerKings od reki,
    /// a w menu obozu jest "Bed down until dawn" - spisz do switu z paskiem.
    /// W sluzbie ROT (SLUZBA) dlugu nie liczymy - o marszach decyduje lord.
    /// Umarli (Undead) dlugu nie znaja wcale.
    /// </summary>
    internal static partial class NightRest   // T10: czesc AI (ksiega snu AI, powody nocnego marszu) w NightMarch.cs
    {
        // dlug snu 0..5 i przespane godziny biezacej nocy
        internal static int Debt;
        // MUSZTRA-j (decyzja Jeffa 09.10 07:10 pkt 2, "noc bez snu = nastepny dzien bez cwiczen", od switu): dlug gracza zaraz po ostatnim swicie
        // (koniec SettleNight) - czyta tylko musztra (DawnDebtOf); predkosc i morale licza dlug biezacy (Debt). Jak AiSleep.DawnDebt w ksiedze AI.
        internal static int DawnDebt;
        private static double _playerDawnH = -1;   // chwila ostatniego rozliczenia switu gracza (godziny gry; tylko pamiec - po wczytaniu od nowa)
        private static float _restTonight;
        private static bool _credited;                  // dzisiejszy sen juz rozliczony (od reki, nie o swicie)
        private static Vec2 _lastPos;
        private static bool _hadPos;
        private static CampaignTime _sleepUntil = CampaignTime.Zero;
        private static string _sleepReturn = "camp";
        // sen w menu: WLASNY licznik, niezalezny od _restTonight - swit zeruje
        // _restTonight o 6:00 i pasek snu startowal OD NOWA w srodku nocy
        // (Jeff: "pasek raz i za chwile ponownie"); do tego flaga, zeby swit
        // nie doliczal dlugu komus, kto wlasnie spi
        private static bool _sleeping;
        private static CampaignTime _sleepStart = CampaignTime.Zero;
        // POPUP ZMIERZCHU (Jeff 31.08): 0 = pytaj, 1 = zawsze oboz, 2 = nie pytaj
        internal static int CampPromptMode;
        private static int _promptDay = -1;
        private static float _menuRest;
        private static float _menuTarget = 5f;
        private static float _menuBase;   // stan _restTonight w chwili polozenia sie
        // noc 15/16.10 (PlayerSleepGuard): sen w menu przez swit - _menuDawnCut = stan licznika snu w menu (_menuBase + _menuRest) o swicie (ta czesc
        // nalezy do starej doby i nie idzie drugi raz do nowej), _dawnOwed = brak do bazy starej doby, oceniany przy pobudce (dospane po swicie
        // >= brak - dlugu nie ma, te godziny ida na stara noc; mniej - noc nieprzespana). _dawnDeferredUp: dlug +1 z brakiem poprzedniego switu w tym samym
        // snie (drugi swit we snie) - do wzoru linii gracza. Tylko pamiec (wczytanie w trakcie snu = sen od nowa, jak dotad).
        private static float _menuDawnCut, _dawnOwed;
        private static int _dawnDeferredUp;
        // noc 15/16.10 (NightLedgerClock): stan poprzedniej godziny gracza - tick nadrabiany w tej samej klatce go powtarza (jak AI T10-R R7)
        private static bool _lastRestPlayer, _lastMovedPlayer;
        // noc 15/16.10 (NightMarchNotice): numer nocy obozu (NightClock.NightId) ostatniego pytania, ostrzezenia i komunikatu obozu automatycznego;
        // liczniki doby gracza do linii switu (godziny marszu w godzinach obozu, obozy automatyczne, sny przerwane poza menu) i tresc komunikatow switu
        private static long _promptNight = -1, _warnNight = -1, _campMsgNight = -1, _raidNight = -1;   // _raidNight: n26 styk - linia logu godziny obozu w rabunku wioski raz na noc
        private static int _marchHoursDay, _autoCampDay, _sleepCutDay;
        // m103-drobne (RaidCountsAsWork): chwila ostatniej klatki/godziny z rabunkiem druzyny gracza (jak CampDrill._lastDrillAt - bez zapisu), godziny rabunku doby
        // bez odpoczynku (do linii switu) i dzien ksiegi ostatniej linii "godzina rabunku = praca" (raz na dobe od switu)
        private static double _lastRaidAt = -1e9;
        private static int _raidWorkHoursDay;
        private static long _raidWorkLogDay = long.MinValue;
        private static bool _lastRaidSide;   // ostatnia klatka z rabunkiem: wioska poboczna (true) czy wies gry - tylko do linii logu
        private static string _lastDawnMsg;
        // noc 15/16.10 (PlayerSleepGuard, poprawka recenzji 1): splata dlugu CALYM snem w menu - cel snu (NeededHours) i dlug w chwili polozenia sie
        // (SleepInit; -1 = nie bylo SleepInit w tej sesji - wtedy bez splaty paskiem) oraz liczba switow w tym snie (do linii pobudki). Tylko pamiec.
        private static float _menuNeeded = -1f;
        private static int _menuDebt0, _menuDawns;
        // KA (16.10, karczmy - TownInns.cs): "Rouse the men early" w osadzie tylko podnosi flage - pobudke robi SleepTick (SwitchToMenu z opcji menu
        // oczekiwania = CTD, CLAUDE.md 7; ExitToLast w miescie laduje w town_outside - SmithMenu). Tylko pamiec
        private static bool _rouseAsked;
        // 315a (Jeff 01.11 "czemu koncze wypoczynek o 00.00 przeciez to bez sensu, wypoczynek powinien byc wtedy jak jest noc a konczyc sie jak wstaje slonce"):
        // sen w menu zaczety w nocy snu (MenuNight, przy obozie 21-3 godziny 18:00-2:59) poza noclegiem w karczmie trwa do switu gracza (PlayerDawn) - dotad
        // konczyl sie po NeededHours (18:00 + 6 h = 0:00) i kolumna szla noca 0-3. _dawnHoldH = bezwzgledna godzina tego switu (CampaignTime.ToHours), -1 = bez
        // czekania (sen za dnia do wyspania, jak dotad); _wakeWhy - powod pobudki do linii logu (ustawiany tuz przed LeaveSleep). Tylko pamiec - wczytanie
        // w snie wola SleepInit od nowa i liczy czekanie od nowa.
        private static double _dawnHoldH = -1;
        private static string _wakeWhy;
        // 316b (Jeff 01.11 "wypoczynek powinien byc wtedy jak jest noc a konczyc sie jak wstaje slonce"; log 01.11 22:56: 66 x "The column marched 1h through
        // the night, but the men rested 6h"): pobudka 315a o 3:00 zegara, a tick switu ksiegi (faza terminu, np. :38) o ok. 3:40 - godzina ksiegi 2:38-3:38
        // miala ruch od pobudki i szla do "marszu w godzinach obozu". _menuSleptHour: w godzinie ksiegi, ktora wlasnie mija, gracz spal w menu (SleepInit,
        // SleepTick) - taka godzina nie jest godzina marszu; zerowana w ticku godzinowym na stan snu. _menuSleptDay: spal w menu od ostatniego switu
        // ksiegi (do linii switu gracza). Tylko pamiec.
        private static bool _menuSleptHour, _menuSleptDay;
        /// <summary>316b: zmierzch o czasie - tick ksiegi tuz przed poczatkiem obozu (do CampStart najwyzej tyle godzin zegara) robi juz zmierzch (pytanie
        /// albo oboz z rozkazu "always make camp"), zamiast nastepnego ticku do godziny po zmierzchu. Przy fazie :38 oboz z rozkazu stawal o ok. 21:40
        /// i noc 21:42-3:00 dawala 5.3 h (dlug +1, log 01.11 01:17:43). 0.6 h: najblizszy tick zmierzchu z zapasem 0.1 h na opoznienie ticku (spoznienie
        /// najwyzej 0.4 h, w zapasie pelnej nocy NightFullSlackH 0.5 h).</summary>
        internal const double DuskLeadH = 0.6;

        /// <summary>KA: gracz spi w menu snu (arm_sleep_wait) - odczyt dla karczm (gojenie w dobrym domu tylko tej nocy).</summary>
        internal static bool SleepingNow { get { return _sleeping; } }
        /// <summary>KA: sluzba ROT gracza (o snie decyduje lord) - karczma niedostepna.</summary>
        internal static bool EnlistedNow { get { return RotEnlisted(); } }

        /// <summary>m103-drobne: druzyna gracza rabuje TERAZ - wioska poboczna (SideVillageVisit.RaidActive, menu oczekiwania arm_sidevil_raid bez MapEvent) albo wies gry
        /// (zdarzenie rabunku gry, gracz po stronie napastnika: sam, jako wodz armii albo doczepiony - doczepiona partia dostaje strone zdarzenia wodza, MobileParty.AttachedTo).
        /// Sam odczyt, bez alokacji (wolane co klatke z OnTickCore).</summary>
        internal static bool PlayerRaidingNow(out bool side)
        {
            side = SideVillageVisit.RaidActive;
            if (side) return !_sideHalt;   // 578: wioska poboczna stojaca na noc - ludzie spia (jak 577)
            var mp = MobileParty.MainParty;
            var me = mp != null ? mp.MapEvent : null;
            if (me == null || !me.IsRaid || mp.MapEventSide == null || mp.MapEventSide != me.AttackerSide) return false;
            // 577 (Raid Night Halt): rabunek stojacy na noc nie jest rabunkiem teraz - ludzie spia przy wsi (ksiega snu, ArmyRestDay, trening przed snem)
            return !RaidHaltHolds(me.Component as TaleWorlds.CampaignSystem.MapEvents.RaidEventComponent);
        }

        /// <summary>m103-drobne (klucz RaidCountsAsWork): w ostatniej godzinie gry druzyna gracza rabowala (klatka OnTickCore albo tick godzinowy) - ta godzina to
        /// praca, nie odpoczynek (jak CampDrill.DrilledLastHour). Czyta ksiega snu gracza (OnHourly) i dzien odpoczynku armii gracza (ArmyRestDay).</summary>
        internal static bool RaidedLastHour
        {
            get { var s = Settings.Current; return s != null && s.RaidCountsAsWork && CampaignTime.Now.ToHours - _lastRaidAt < 0.999; }
        }

        /// <summary>m103-drobne (klucz RaidCountsAsWork): godzina, ktora wlasnie minela, byla godzina rabunku druzyny gracza (stan teraz albo klatka z rabunkiem
        /// w ostatniej godzinie). Dla dnia odpoczynku armii gracza (ArmyRestDay - rabunek wsi gry jest tam juz zajeciem przez MapEvent, wioska poboczna nie).</summary>
        internal static bool RaidWorkHour()
        {
            var s = Settings.Current;
            if (s == null || !s.RaidCountsAsWork) return false;
            bool side;
            return PlayerRaidingNow(out side) || RaidedLastHour;
        }

        /// <summary>KA: nocleg oplacony w karczmie (TownInns.Commit, opcja zwyklego menu - SwitchToMenu wolno) - ten sam sen w menu co w obozie.</summary>
        internal static void BeginInnSleep()
        {
            _sleepReturn = "town";
            GameMenu.SwitchToMenu("arm_sleep_wait");
        }

        /// <summary>KA: menu osady do powrotu po snie w osadzie (karczma). Recenzja 16.10: oblezona twierdza - menu oblezenia (wzor PlayerArmyWaitBehavior:356).</summary>
        private static string SettlementMenu(TaleWorlds.CampaignSystem.Settlements.Settlement st)
        {
            if (st.IsFortification && st.SiegeEvent != null) return "menu_siege_strategies";
            return st.IsTown ? "town" : st.IsCastle ? "castle" : "village";
        }

        /// <summary>KA: cel snu w menu, gdyby gracz polozyl sie teraz (ten sam wzor co SleepInit - _menuTarget). Do przewidywanej pobudki w menu karczmy.</summary>
        internal static float SleepTargetNow() { return Math.Max(0.5f, NeededHours() - _restTonight); }

        /// <summary>Bezpiecznik snu w menu w godzinach zegara (SleepInit: _sleepUntil) - nikt nie spi wiecznie, ale przy dlugu zegar biegnie dluzej niz sen.</summary>
        internal static float SleepCapHours() { return Math.Max(14f, NeededHours() * 1.8f + 2f); }

        /// <summary>315a: bezwzgledna godzina switu gracza (PlayerDawn), do ktorej trwa sen w menu zaczety teraz - tylko w nocy snu (MenuNight: swit-9 do switu,
        /// wiec swit najwyzej 9 h przed nami); -1 = bez czekania (sen za dnia do wyspania jak dotad, klucz SleepUntilDawn wylaczony). Nocleg w karczmie ma
        /// wlasne czekanie (TownInns.HoldAbed) - SleepInit tego tam nie wola.</summary>
        private static double DawnHoldFromNow(Settings s)
        {
            if (s == null || !s.SleepUntilDawn) return -1;
            if (!SleepNightNow()) return -1;   // 315a poprawka recenzji (1): ten sam prog co TbsEnd - trening konczy sie "pelnym dniem" o 17:45-17:59 (315b: 20:45-20:59)
            double hd = CampaignTime.Now.CurrentHourInDay;
            double d = ((PlayerDawn - hd) % 24.0 + 24.0) % 24.0;
            if (d < 0.01) return -1;
            return CampaignTime.Now.ToHours + d;
        }

        /// <summary>315a poprawka recenzji (1): zapas przed noca snu (godziny zegara) - koniec treningu 311e "pelnym dniem" na tyle przed SleepNightStart to juz
        /// zmierzch snu (TbsEnd), a sen zaczety wtedy czeka do switu (DawnHoldFromNow). Jedna stala dla obu miejsc.</summary>
        internal const double SleepNightEdgeH = 0.25;

        /// <summary>315a poprawka recenzji (1): teraz jest noc snu - godzina w MenuNight albo do SleepNightStart zostalo najwyzej SleepNightEdgeH h zegara.
        /// 315b: takze noc obozu gracza (BedNight) i zapas SleepNightEdgeH przed BedNightStart - trening 311e konczy sie teraz o poczatku obozu (21:00,
        /// "pelnym dniem" 20:45-20:59); sen wieczorny od 18:00 dalej czeka do switu jak w 315a.</summary>
        internal static bool SleepNightNow()
        {
            int h = CampaignTime.Now.GetHourOfDay;
            if (MenuNight(h) || BedNight(h)) return true;
            double hd = CampaignTime.Now.CurrentHourInDay;
            double toNight = ((SleepNightStart - hd) % 24.0 + 24.0) % 24.0;
            double toBed = ((BedNightStart - hd) % 24.0 + 24.0) % 24.0;
            return toNight <= SleepNightEdgeH || toBed <= SleepNightEdgeH;
        }

        /// <summary>315a: godzina zegara H:MM (do linii logu snu).</summary>
        private static string Hm(double hourInDay)
        {
            int m = (int)Math.Round(((hourInDay % 24.0) + 24.0) % 24.0 * 60.0) % 1440;
            return (m / 60) + ":" + (m % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        // kary % za dlug 0..3 (Jeff 30.08: juz PIERWSZA zarwana noc boli -25%;
        // morale procentowo przez AddFactor - "spada o 95%", nie o 95 punktow)
        private static readonly int[] SpdPenalty = { 0, 25, 40, 90 };
        private static readonly int[] MorPenalty = { 0, 25, 40, 95 };

        /// <summary>Pora dnia po angielsku - do zegarka snu.</summary>
        private static string DayPart(int h)
        {
            if (h >= 5 && h < 7) return "dawn";
            if (h >= 7 && h < 11) return "morning";
            if (h >= 11 && h < 14) return "midday";
            if (h >= 14 && h < 18) return "afternoon";
            if (h >= 18 && h < 21) return "dusk";
            return "night";
        }

        /// <summary>Ile godzin snu zamyka rachunek: baza (SleepHoursNeeded, 6 h) bez wzgledu na dlug. 315c (Jeff 01.11 "sen wystarczy 6 godzin snu nic nie dosypiaja"):
        /// jedna pelna noc (21-3 = 6 h) wysypia i zeruje dlug - bez odsetek (bylo baza + 3*(2*dlug-1): dlug 1 9 h, 2 15 h, 3 21 h). Kara za noc bez snu zostaje (SettleNight).</summary>
        internal static float NeededHours()
        {
            var s = Settings.Current;
            float baza = s != null ? Math.Max(1f, s.SleepHoursNeeded) : 6f;
            float need = baza;   // 315c: bez odsetek dlugu
            return need + InnDrink.ExtraSleepH(need, _restTonight);   // m98-plotki: pijany gracz dosypia (baza + 1 h na kufel ponad prog od ostatniego kufla); trzezwy - 0
        }

        /// <summary>m98-plotki (recenzja gra, SmithMenu.AnvilShift): godziny snu liczone od teraz, bez odejmowania odpoczynku doby - trzezwy jak NeededHours,
        /// pijany max(potrzeba, brakujace do odespania). NeededHours dolicza pijanemu odpoczynek doby, bo menu snu odejmuje go od celu (_menuTarget); kowadlo nie odejmuje.</summary>
        internal static float NeededHoursFresh()
        {
            var s = Settings.Current;
            float baza = s != null ? Math.Max(1f, s.SleepHoursNeeded) : 6f;
            float need = baza;   // 315c: bez odsetek dlugu (jak NeededHours)
            return need + InnDrink.ExtraSleepH(need, 0f);
        }

        /// <summary>315c poprawka recenzji (1): zapas pelnej nocy - noc 21-3 to rowno 6 h, polozenie sie o 21:14 dawalo 5.8 h i dlug +1. JEDNA regula
        /// "przespana noc / baza" dla gracza (SettleNightCore, dlug odlozony, CreditRest, CreditWholeSleep, ZB-6, ostrzezenie marszu, linia switu, karczma)
        /// i AI (splata od reki, SettleAi) oraz marszu forsownego (doba wypoczynku).</summary>
        internal const float NightFullSlackH = 0.5f;

        /// <summary>315c: baza snu (SleepHoursNeeded) - prog przespanej nocy i splaty dlugu (takze dla pijanego: kufle wydluzaja tylko sen za dnia i odsypianie).</summary>
        internal static float BaseHours() { var s = Settings.Current; return s != null ? Math.Max(1f, s.SleepHoursNeeded) : 6f; }

        /// <summary>315c: noc pelna - odpoczynek (zaokraglony do 0.1 h jak w komunikatach i logu, "0.0") + NightFullSlackH >= potrzeba.</summary>
        internal static bool FullNight(float rest, float need)
        {
            return (float)Math.Round(rest, 1, MidpointRounding.AwayFromZero) + NightFullSlackH + 0.001f >= need;
        }

        // ------------------------------------------------------------ rachunek nocy
        internal static void OnHourly()
        {
            try
            {
                var s = Settings.Current;
                MasterSwitch(s);   // T10 poprawka recenzji: przelacznik glowny wylaczony w trakcie gry - jednorazowo wszystko na stare
                // noc 15/16.10 (NightLedgerClock): godzina ksiegi z terminu ticku godzinowego gry - raz na tick, przed ksiega AI i gracza (NightClock.cs)
                NightClock.Tick(s);
                if (s == null || !s.NightRestEnabled) { ForcedMarch.Cancel("ksiega snu wylaczona"); return; }   // R3-08c recenzja: bez ksiegi rozkaz schodzi
                // noc 15/16.10 (PlayerSleepGuard): sen w menu przerwany atakiem albo innym menu (gra przelacza menu na spotkanie, a _sleeping zdejmowal tylko
                // LeaveSleep) - koniec snu bez wywolan menu; PRZED ksiega AI, bo doczepieni do gracza czytaja _sleeping (SleepsWithLeader)
                if (_sleeping && s.PlayerSleepGuard)
                {
                    string menuId = MenuIdNow();
                    if (menuId != "arm_sleep_wait" && menuId != "?") EndSleepQuiet(s, menuId ?? "brak");
                }
                // T10 (uwaga krytyki 9, A07 3.10): swiat AI nie zalezy od stanu gracza - ksiega snu AI, oboz splaty
                // dlugu, oboz swiata i bandy biegna PRZED wyjsciami gracza (martwy gracz, gracz-Nieumarly);
                // ponizsze wyjscia dotycza juz tylko ksiegi gracza
                try { AiHourly(s, NightClock.Hour); } catch (Exception e) { Log.Error("NightRest.AiHourly", e); }
                var mp = MobileParty.MainParty;
                if (mp == null || Hero.MainHero == null || !Hero.MainHero.IsAlive) { ForcedMarch.Cancel("bohater gracza nie zyje"); return; }   // R3-08c recenzja
                // umarli nie spia: armia Innych nie zna dlugu snu
                if (Undead.Party(mp) || Undead.Character(Hero.MainHero.CharacterObject))
                { Debt = 0; DawnDebt = 0; _restTonight = 0f; ForcedMarch.Cancel("Nieumarli"); return; }

                var pos = mp.GetPosition2D;
                bool hadPos = _hadPos;   // noc 15/16.10: przed nadpisaniem - tick nadrabiany powtarza godzine tylko przy znanej poprzedniej pozycji
                // grupa11: krok godziny i prog "ruszyl sie" wspolne z musztra i ksiega AI (Drill.RestStep, Drill.RestHour);
                // bez poprzedniego odczytu krok 0 - godzina postoju jak dotad
                float step = _hadPos ? pos.Distance(_lastPos) : 0f;
                bool moved = step > Drill.RestStep;
                _lastPos = pos; _hadPos = true;
                if (moved && PlayerCamped)
                {
                    // ruszyl sie = oboz zwinal (takze oboz BK); namiot NIE moze
                    // jechac po mapie (Jeff to widzial) - schodzi wizerunek, nie tylko flaga
                    Tent(mp, false);
                    PlayerCamped = false;
                }

                // noc 15/16.10 (NightLedgerClock): godzina ksiegi z terminu ticku (klucz wylaczony - zegar gry, jak dotad)
                int h = NightClock.Hour;
                // T1: tick o godzinie h liczy godzine, ktora wlasnie minela - tick
                // konca obozu (6:00) liczy godzine 5-6 jako noc (inaczej oboz 0-6
                // dawal 5.6 h i dlug); sufit 12, zeby zle ustawienie nie robilo nocy z calej doby
                // poprawka recenzji: rowne godziny (brak obozu swiata) nie przesuwaja swita gracza - wtedy stary swit 6:00
                int dawn = PlayerDawn;
                bool night = LedgerNight(h);   // m97-oboz (recenzja): 10 tikow konczacych sie o swicie (swit 6 -> 21..6 jak dotad)
                // grupa11: czesc wspolna z musztra (osada, oboz obleznikow, krok <= 0.35 jedn.) - jedna funkcja Drill.RestHour;
                // morze i sluzba ROT to zasady snu (nie postoju) - dochodza tylko tutaj
                bool resting = Drill.RestHour(mp, step)
                               || (s.SleepAtSeaFree && ShipSpeed605.Afloat(mp))   // recenzja 605: woda = morze, przejscie, tratwa
                               || RotEnlisted();
                // noc 15/16.10 (NightLedgerClock, jak AI T10-R R7): tick nadrabiany w tej samej klatce - pozycja ta sama, wiec krok 0 dalby darmowy
                // odpoczynek; ta godzina wyglada jak poprzednia (odpoczynek i ruch). Zwijanie namiotu wyzej liczy prawdziwy krok, jak dotad
                bool movedH = moved;
                if (s.NightLedgerClock && NightClock.CatchUp && hadPos) { resting = _lastRestPlayer; movedH = _lastMovedPlayer; }
                _lastRestPlayer = resting; _lastMovedPlayer = movedH;
                // R3-08c (ForcedMarch.cs): godzina marszu forsownego - konce same, licznik zmeczenia; odpoczynek tej godziny sie nie liczy
                bool forced = ForcedMarch.Hour(s, mp, movedH);
                // spac mozna O KAZDEJ porze - noc liczy sie w calosci, dzien slabiej
                // (gwar obozu, upal, swiatlo); rachunek zamyka sie o swicie
                // m97-szkolenie (recenzja 4): godzina cwiczen z menu obozu ("Train the men") to praca, nie odpoczynek - jak w staminie (menu cwiczen poza InCampMenu)
                bool drilled = CampDrill.DrilledLastHour;
                bool enl = RotEnlisted();   // sluzba ROT raz na tick (odbicie) - dla nowych warunkow nocy gracza (m103-drobne: wyzej, czyta go tez rabunek)
                // m103-drobne (RaidCountsAsWork, Jeff - rabunek jako praca): godzina rabunku druzyny gracza (wioska poboczna albo wies gry po stronie napastnika) to praca
                // jak cwiczenia - bez odpoczynku tej godziny w ksiedze i w odsypianiu kufli; w sluzbie ROT o snie decyduje lord (resting jak dotad). Stan teraz albo
                // klatka z rabunkiem w ostatniej godzinie (OnTickCore - rabunek skonczony w srodku godziny)
                bool sideRaid = false;
                bool raided = false;
                if (s.RaidCountsAsWork && !enl) { raided = PlayerRaidingNow(out sideRaid); if (!raided && RaidedLastHour) { raided = true; sideRaid = _lastRaidSide; } }
                // 577 (Raid Night Halt): godzina ksiegi z nocnym postojem przy rabunku (postoj trwa w chwili ticku) to sen jak w obozie - nie praca, takze gdy poczatek
                // godziny jeszcze rabowal (zmierzch w srodku godziny; jak oboz rozbity o 21:00). Godzina wznowienia o swicie (postoj juz zdjety) - jak dotad.
                // Recenzja 577: walka w nocy (milicja/odsiecz, DefenderSide.TroopCount > 0) to nie sen - wtedy godzina jak rabunek (praca), sen przerwany
                // 578: takze rabunek wodza AI w cudzej armii stojacy na noc i wioska poboczna stojaca na noc (PlayerRaidHeld)
                bool raidHalt = !enl && PlayerRaidHeld();
                if (raidHalt) { raided = false; _haltTicksDay++; }
                bool work = drilled || raided;
                if (raided && resting && !forced && !drilled)
                {
                    _raidWorkHoursDay++;
                    long dayK = (long)Math.Floor((CampaignTime.Now.ToHours - PlayerDawn) / 24.0);   // doba od switu gracza (jak CampDrill.DawnIdx) - linia raz na dobe
                    if (dayK != _raidWorkLogDay)
                    {
                        _raidWorkLogDay = dayK;
                        Log.Info("Nocleg: gracz - godzina " + h + ":00 rabunku (" + (sideRaid ? "wioska poboczna" : "wies gry, gracz po stronie napastnika") + ") liczona jak praca - bez odpoczynku "
                                 + F1(night ? 1f : MBMath.ClampFloat(s.DayRestFactor, 0.1f, 1f)) + " h (Raid Counts As Work); odpoczynek doby " + F1(_restTonight) + " h, dlug " + Debt
                                 + " - kolejne godziny rabunku tej doby w linii switu.");
                    }
                }
                if (resting && !forced && !work) _restTonight += night ? 1f : MBMath.ClampFloat(s.DayRestFactor, 0.1f, 1f);
                if (raidHalt && resting && !forced && !work) _haltRestDay += night ? 1f : MBMath.ClampFloat(s.DayRestFactor, 0.1f, 1f);   // 577: do linii switu i wznowienia
                InnDrink.RestHour(resting && !forced && !work ? (night ? 1f : MBMath.ClampFloat(s.DayRestFactor, 0.1f, 1f)) : 0f, _sleeping);   // m98-plotki: odsypianie kufli tym samym odpoczynkiem (wlasny try)
                TownInns.NightHour(mp, night);   // 486: godzina nocy ksiegi w miescie - licznik do oplaty noclegu o swicie (wlasny try)

                // noc 15/16.10 (NightMarchNotice): numer nocy obozu - pytanie, ostrzezenie i komunikat obozu najwyzej raz na noc
                long nightId = NightClock.NightId(CampStart);
                bool captive = TaleWorlds.CampaignSystem.PlayerCaptivity.IsCaptive;
                // n26 styk (recenzja 97): rabunek wioski pobocznej (m97-wioski, menu oczekiwania bez MapEvent) to zajecie jak rabunek gry - bez namiotu, pytania,
                // obozu z rozkazu i ostrzezenia marszu; noc NIE odhaczona (pytanie padnie w pierwszej godzinie obozu z ruchem po rabunku)
                bool raidNow = SideVillageVisit.RaidActive;
                if (raidNow && InCamp(h) && _raidNight != nightId) { _raidNight = nightId; Log.Info("Nocleg: gracz - godzina obozu " + h + ":00 w trakcie rabunku wioski pobocznej - bez namiotu, pytania o nocleg i ostrzezenia (noc " + nightId + " nie odhaczona)."); }

                // NAMIOT SAM SIE STAWIA (Jeff 31.08: "jak spie, to czasami sie
                // nie uruchamia") - nocny postoj w polu to oboz, takze bez menu
                if (InCamp(h) && resting && !PlayerCamped && s.CampTentIcon && !forced
                    && mp.CurrentSettlement == null && mp.MapEvent == null
                    && mp.AttachedTo == null && !ShipSpeed605.Afloat(mp) && !raidNow)
                {
                    Tent(mp, true);
                    PlayerCamped = true;
                    // noc 15/16.10 (NightMarchNotice, Jeff 15.10 "nie rozbija obozu"): oboz automatyczny widac - komunikat raz na noc (bez menu i bez obozu BK:
                    // postoj noca i tak liczy sie jako sen); linia logu zawsze (diagnostyka), komunikat tylko przy kluczu, poza niewola i sluzba ROT
                    if (_campMsgNight != nightId)
                    {
                        _campMsgNight = nightId; _autoCampDay++;
                        // poprawka recenzji 6: oboz obleznikow to postoj (Drill.RestHour), ale nie nocny postoj kolumny - bez komunikatu co noc
                        bool show = s.NightMarchNotice && !_sleeping && !captive && !enl && mp.BesiegerCamp == null;
                        // m110-sam: bez wojska nie ma kolumny - tekst do gracza (oboz i sen licza sie jak dotad)
                        if (show) Msg(PartyWords.Pick("The column halts for the night - camp is pitched where it stands.",
                            "You halt for the night and make camp where you stand.",
                            "You and your companions halt for the night and make camp where you stand."), Colors.White);
                        Log.Info("Nocleg: gracz - oboz automatyczny o " + h + ":00 (postoj noca poza osada), noc " + nightId + (show ? "" : " - bez komunikatu") + ".");
                    }
                }

                // ROZLICZENIE OD REKI (Jeff: "sen ma byc aktualizowany zaraz po
                // wypoczynku, nie czekac do przeliczenia") - gdy tylko godziny
                // snu sie uzbieraja, dlug schodzi natychmiast; swit juz tego
                // nie liczy drugi raz
                CreditRest(s);

                // 311e (NightRest.TrainBeforeSleep.cs): postoj na trening przed noca snu - N godzin przed BedNightStart (315b: poczatek obozu, 21:00), z warunkami obozu z rozkazu i menu cwiczen
                TbsHour(s, mp, captive, enl, raidNow, forced);

                // ZMIERZCH (Jeff 31.08: "jade i zapada noc - popup czy rozbijamy
                // oboz, z auto-obozem albo wylaczeniem"). Pytamy TYLKO kolumne
                // w ruchu na czystej mapie; wybor trybu zyje w save.
                // JENIEC NIE DOWODZI (Jeff 01.09: "jako jeniec decydowalem
                // o noclegu bandytow - to nie moja sprawa") - w niewoli zero
                // pytan o oboz i zero auto-obozu
                // noc 15/16.10 (NightMarchNotice, Jeff 15.10 "nie pokazuje obozu"): pytanie (albo staly rozkaz "always make camp") w PIERWSZEJ godzinie obozu
                // z marszem, nie tylko w jednym ticku o CampStart (pominieta godzina, osada, walka albo postoj o 0:00 = tej nocy nic) - raz na noc i tylko,
                // gdy zostaja >= 2 h obozu (oboz o 5:00 na godzine nie ma sensu, dalej tylko ostrzezenie). Klucz wylaczony - stary warunek (h == CampStart, dzien zegara)
                bool promptHour = s.NightMarchNotice
                    ? InCamp(h) && Mod24(CampEnd - h) >= 2 && _promptNight != nightId
                    : h == CampStart && _promptDay != (int)CampaignTime.Now.ToDays;
                if (forced) promptHour = false;   // R3-08c: marsz forsowny - bez pytania o nocleg i bez obozu z rozkazu "always make camp"
                bool promptNow = false;
                // 316b: zmierzch o czasie - tick ksiegi tuz przed poczatkiem obozu (zegar najwyzej DuskLeadH h przed CampStart) robi zmierzch juz teraz, noc
                // pytania = nadchodzaca noc obozu (NightIdAhead - ten sam numer, co tick o CampStart, wiec nie pyta drugi raz). Tylko w nocy snu menu
                // (MenuNight - sen zaczety teraz czeka do switu jak od 21:00), bez otwartego menu (trening 311e w tej godzinie ma pierwszenstwo).
                long promptNightId = nightId;
                string duskEarly = null;
                if (s.NightMarchNotice && !promptHour && !forced && CampStart != CampEnd && !InCamp(h) && Mod24(CampStart - h) == 1)
                {
                    double hdNow = CampaignTime.Now.CurrentHourInDay;
                    double toDusk = ((CampStart - hdNow) % 24.0 + 24.0) % 24.0;
                    long ahead = NightClock.NightIdAhead(CampStart);
                    if (toDusk <= DuskLeadH && _promptNight != ahead && MenuNight(CampaignTime.Now.GetHourOfDay)
                        && Campaign.Current != null && Campaign.Current.CurrentMenuContext == null)
                    {
                        promptHour = true; promptNightId = ahead;
                        duskEarly = " [316b: tick ksiegi przed zmierzchem - zegar " + Hm(hdNow) + ", do poczatku obozu " + CampStart + ":00 " + F1((float)toDusk) + " h]";
                    }
                }
                // ZB-6 (przeglad 16.10, klucz NightPromptSkipWhenRested): ludzie juz sie wyspali tej doby (np. sen w menu skonczony w godzinach obozu - pobudka
                // o 3:00 i ruch kolumny dawaly zaraz "Night Falls - make camp?"): odpoczynek doby bez braku odlozonego >= NeededHours (baza + odsetki dlugu - ten sam
                // prog co splata od reki CreditRest), wiec marsz nie zrobi dlugu o swicie (SettleNight) i nie ma czego odsypiac - ani pytania, ani obozu z rozkazu
                // "always make camp"; noc odhaczona (raz na noc, jak pytanie), linia logu i licznik ZB
                // 331: kolumna jedzie do osady gry w zasiegu (PlayerSettlementOrderMaxHours) - bez pytania Night Falls i bez obozu z rozkazu "always make camp"; noc NIE
                // odhaczona (w osadzie warunek CurrentSettlement i tak zamyka pytanie; nowy cel w polu - pytanie w nastepnej godzinie obozu)
                if (promptHour && CampStart != CampEnd && movedH && s.NightfallPromptEnabled && CampPromptMode != 2 && !_sleeping && !PlayerCamped && !captive
                    && mp.CurrentSettlement == null && mp.MapEvent == null && PlayerEncounter.Current == null
                    && SettlementOrder331.Beats(mp, CampPromptMode == 1 ? "oboz o zmierzchu (always make camp)" : "pytanie o nocleg o zmierzchu (Night Falls)"))
                    promptHour = false;
                if (promptHour && CampStart != CampEnd && movedH && s.NightPromptSkipWhenRested && FullNight(_restTonight - Math.Max(0f, _dawnOwed), BaseHours())
                    && s.NightfallPromptEnabled && CampPromptMode != 2 && !_sleeping && !PlayerCamped && !captive
                    && mp.CurrentSettlement == null && mp.MapEvent == null && mp.AttachedTo == null && !ShipSpeed605.Afloat(mp)
                    && PlayerEncounter.Current == null && !enl && !raidNow)
                {
                    _promptDay = (int)CampaignTime.Now.ToDays;
                    _promptNight = promptNightId;   // 316b: noc zmierzchu (tick przed poczatkiem obozu - nadchodzaca)
                    promptHour = false;
                    ArmouryZb.NotePromptSkip();
                    Log.Info("Nocleg: gracz - zmierzch o " + h + ":00, kolumna w marszu, ale odpoczynek doby " + F1(_restTonight) + " h (bez braku " + F1(Math.Max(0f, _dawnOwed))
                             + " h) >= potrzeba " + F1(BaseHours()) + " h - zapas " + F1(NightFullSlackH) + " h (dlug " + Debt + ")" + duskEarly + " - bez pytania o nocleg (ZB-6, Night Prompt Skip When Rested), noc " + promptNightId + ".");
                }
                if (promptHour && CampStart != CampEnd && movedH
                    && s.NightfallPromptEnabled && CampPromptMode != 2 && !_sleeping && !PlayerCamped
                    && !captive
                    && mp.CurrentSettlement == null && mp.MapEvent == null
                    && mp.AttachedTo == null && !ShipSpeed605.Afloat(mp)
                    && PlayerEncounter.Current == null && !RotEnlisted() && !raidNow)
                {
                    _promptDay = (int)CampaignTime.Now.ToDays;
                    _promptNight = promptNightId;   // 316b
                    promptNow = true;
                    // noc 15/16.10: tryb zmierzchu w logu (zyl tylko w zapisie)
                    Log.Info("Nocleg: gracz - zmierzch o " + h + ":00, kolumna w marszu: tryb zmierzchu " + CampPromptMode
                             + (CampPromptMode == 1 ? " (always make camp - oboz z rozkazu)" : " (ask - pytanie Night Falls)") + duskEarly + ", noc " + promptNightId + ".");
                    if (CampPromptMode == 1)
                    {
                        Msg(PartyWords.Pick("Night falls - the column makes camp.", "Night falls - you make camp.",
                            "Night falls - you and your companions make camp."), Colors.White);   // m110-sam: bez wojska bez kolumny
                        // poprawka recenzji 2: z ticku godzinowego (przy kluczu czesciej niz dotad o 0:00) zawsze WLASNY oboz, nie oboz BK - flaga camping BK
                        // nie schodzi nigdy (BKCampingBehavior.cs:55-61, 126-135). W tej wersji BK zachowanie nie jest rejestrowane (Main.cs bez AddBehavior),
                        // wiec TryBkCamp i tak dawal false -> OwnCamp - bez zmiany zachowania. Klawisz O i pytanie Night Falls - MakeCampNow jak dotad
                        if (s.NightMarchNotice)
                        {
                            try { mp.SetMoveModeHold(); } catch (Exception e) { Log.Error("MakeCampNow", e); }
                            OwnCamp();
                        }
                        else MakeCampNow();
                    }
                    else { NightfallAsk(); _warnNight = promptNightId; }   // gracz zapytany - tej nocy bez osobnego ostrzezenia
                }

                // noc 15/16.10 (NightMarchNotice): marsz w godzinach obozu - licznik do linii switu (godzina, ktora wlasnie minela, jak pomiar ruchu AI:
                // InCamp(h - 1), wiec tick switu liczy jeszcze godzine 5-6) i ostrzezenie raz na noc (kolumna w ruchu w godzinie obozu, tylko gdy doba nie ma
                // jeszcze bazy - z baza dlugu o swicie nie bedzie); poza osada, morzem, armia cudzego wodza (doczepiony), niewola, spotkaniem i sluzba ROT
                // 316b: godzina ksiegi, w ktorej gracz spal w menu (takze sen skonczony pobudka o swicie przed tickiem switu), nie jest godzina marszu
                bool sleptHour = _sleeping || _menuSleptHour;
                _menuSleptHour = _sleeping;
                bool marchField = CampStart != CampEnd && movedH && !resting && !PlayerCamped && !sleptHour
                    && mp.CurrentSettlement == null && mp.MapEvent == null && mp.AttachedTo == null && !ShipSpeed605.Afloat(mp)
                    && PlayerEncounter.Current == null && !captive && !enl && !raidNow;
                if (marchField && InCamp(h - 1)) _marchHoursDay++;
                if (marchField && InCamp(h))
                {
                    float bazaW = Math.Max(1f, s.SleepHoursNeeded);
                    if (s.NightMarchNotice && _warnNight != nightId && !promptNow && !FullNight(_restTonight, bazaW))
                    {
                        _warnNight = nightId;
                        int nd = Math.Min(3, Debt + 1);
                        // m110-sam: bez wojska (sam albo sami towarzysze) - zdanie do gracza, kara snu ta sama
                        string they = PartyWords.NoTroops ? "you" : "they";
                        Msg(PartyWords.Pick("Your column marches on through the night - the men get no sleep. They have rested ",
                                "You press on through the night without sleep. You have rested ",
                                "You and your companions press on through the night without sleep. You have rested ") + F1(_restTonight) + "h of the "
                            + F1(bazaW) + "h " + they + " need today; fall short at dawn and " + they + " wake weary (speed -" + SpdPenalty[nd] + "%, morale -" + MorPenalty[nd] + "%).",
                            Colors.Yellow);
                        Log.Info("NocnyMarsz: gracz idzie noca - ostrzezenie o " + h + ":00 (odpoczynek doby " + F1(_restTonight) + " h z " + F1(bazaW)
                                 + " h, dlug " + Debt + "), noc " + nightId + ".");
                    }
                }

                // Jeff 15.10 ("cos zle liczy nieprzespane noce"): swit gracza rozliczal sie 2 razy tej samej doby (log 108858: dlug 0 -> 1 -> 2 w jednej sekundzie,
                // 108859: drugi raz godzine pozniej z 1.0 h odpoczynku) - tick godzinowy nadrabiany przy szybkim czasie ma te sama godzine doby. Jak u AI (T10-R R7):
                // swit raz na 12 h gry. Noc 15/16.10: odstep liczony godzina ksiegi (NightClock.NomH; klucz wylaczony - zegar, jak dotad)
                double nowAbsH = NightClock.NomH;
                if (h == dawn && (_playerDawnH < 0 || nowAbsH - _playerDawnH > 12.0 || nowAbsH < _playerDawnH))
                {
                    _playerDawnH = nowAbsH;
                    // T10 (uwaga krytyki 5, P10): linia ksiegi gracza o swicie - sam log, SettleNight bez zmian
                    int debtBefore = Debt; float restBefore = _restTonight; bool sleepingNow = _sleeping, creditedBefore = _credited;
                    int marchH = _marchHoursDay, autoCamps = _autoCampDay, cuts = _sleepCutDay;
                    _lastDawnMsg = null;
                    ForcedMarch.Dawn(s, restBefore, sleepingNow);   // R3-08c recenzja: zanik zmeczenia z odpoczynkiem doby PO godzinie 5-6, przed zerowaniem doby
                    SettleNight(s);
                    TownInns.DawnCharge(restBefore);   // 486: noc w miescie placona o swicie, po rozliczeniu dlugu snu (wlasny try)
                    LogPlayerDawn(s, restBefore, debtBefore, sleepingNow, creditedBefore, marchH, autoCamps, cuts, _menuSleptDay || sleepingNow);
                    _menuSleptDay = _sleeping;   // 316b: nowa doba - sen trwajacy przez swit liczy sie tez do niej
                    TbsDawnLine();   // 311e: linia doby treningu przed snem (wlasny try)
                    _marchHoursDay = 0; _autoCampDay = 0; _sleepCutDay = 0; _raidWorkHoursDay = 0;
                    RaidHaltDawnReset();   // 577: liczniki postoju nocnego przy rabunku - nowa doba
                }
                // T10: AiNightCamp i AiBanditRest przeniesione do AiHourly (przed wyjscia gracza)
            }
            catch (Exception e) { Log.Error("NightRest.OnHourly", e); }
        }

        /// <summary>Splata dlugu od reki - dopiero gdy uzbiera sie CALA suma
        /// (baza + odsetki wg NeededHours); wtedy dlug schodzi do zera.</summary>
        private static void CreditRest(Settings s)
        {
            // noc 15/16.10 (PlayerSleepGuard): przy dlugu odlozonym do pobudki (sen przez swit) godziny po swicie najpierw dospiewaja stara noc - do splaty
            // liczy sie tylko nadwyzka (bez odlozonego brak = 0, jak dotad)
            if (_credited || !FullNight(_restTonight - Math.Max(0f, _dawnOwed), BaseHours())) return;   // 315c: baza z zapasem (bez kufli i odsetek)
            _credited = true;
            if (Debt > 0)
            {
                // poprawka recenzji 3: splata takze w logu (dotad sam komunikat w grze)
                Log.Info("Nocleg: splata dlugu od reki - odpoczynek doby " + F2(_restTonight) + " h (bez braku " + F2(Math.Max(0f, _dawnOwed)) + " h) >= "
                         + F2(BaseHours()) + " h (zapas " + F1(NightFullSlackH) + " h), dlug " + Debt + " -> 0.");
                Debt = 0;   // odespali baze i wszystkie odsetki naraz
                // MUSZTRA-jp (recenzja 8): dzien cwiczen rozstrzyga swit (DawnDebt) - splata zdejmuje kare marszu od reki, a musztra wraca od nastepnego
                // switu (przespana baza jest juz w _restTonight, wiec swit nie doliczy dlugu); bez tego zdania "wake fresh" kloci sie z dniem bez cwiczen
                // m110-sam: bez wojska "you" i bez zdania o musztrze (nie ma kogo cwiczyc)
                Msg("The debt is paid in full - " + PartyWords.Men() + " wake fresh again."
                    + (!PartyWords.NoTroops && DawnDebt > 0 && s != null && s.DrillLaw ? " Drill resumes at the next dawn." : ""), Colors.Green);
            }
        }

        /// <summary>MUSZTRA-jp (recenzja 5, 8): zdanie o musztrze do komunikatu switu - swit z dlugiem snu zabiera dzien cwiczen (Drill.SleepDebt czyta
        /// DawnDebt), a niesplacony do nastepnego switu dlug zabiera tez nastepny. Tylko przy Drill Law (bez niej musztry gracza nie ma).</summary>
        private static string DrillNote(Settings s)
        {
            // m110-sam: bez zolnierzy nie ma musztry (towarzysze nie cwicza) - bez zdania o musztrze
            return Debt > 0 && s != null && s.DrillLaw && !PartyWords.NoTroops ? " No drill today - sleep a full night before the next dawn, or tomorrow's drill is lost too." : "";
        }

        // ------------------------------------------------------------ swiat tez spi
        private static readonly System.Collections.Generic.List<MobileParty> _tented =
            new System.Collections.Generic.List<MobileParty>();
        // wszyscy, ktorzy TEJ nocy poszli spac (z namiotem czy bez) - z tej listy
        // czesty refresh dobiera namioty wokol gracza
        private static readonly System.Collections.Generic.List<MobileParty> _camping =
            new System.Collections.Generic.List<MobileParty>();
        private static DateTime _lastTentRefresh = DateTime.MinValue;

        // ---- T1 (noc 08/09.10): JEDNA NOC OBOZU dla calego swiata. Jeff: "jak armia
        // idzie, to trzeba rozbic oboz - daj godziny od 24 do 6 rano". Godziny z MCM
        // (CampStartHour / CampEndHour, domyslnie 21 i 3 od m97-oboz - noc gry 22-2 cala w obozie; bylo 0 i 6), rowne godziny = brak obozu
        // (bez tego 0/0 uspiloby swiat na 24 h w trwajacej kampanii).
        internal static int CampStart { get { var s = Settings.Current; return Mod24(s != null ? s.CampStartHour : 21); } }
        internal static int CampEnd { get { var s = Settings.Current; return Mod24(s != null ? s.CampEndHour : 3); } }
        // m97-oboz (recenzja gry, krytyczne): okno pelnej stawki snu ZAKOTWICZONE O SWICIE, stalej dlugosci - bylo "od 21:00 do switu", co przy swicie 3:00
        // skracalo je z 10 tikow do 7 (oboz splaty dlugu 1 od 17:00 dawal 8.8 h z 9, gracz splacal dlug 2-5 h dluzej). Teraz przesuniecie godzin obozu
        // przesuwa cala noc snu: swit 6 -> ksiega 21..6 i menu 21:00-5:59 (dokladnie jak dotad), swit 3 -> ksiega 18..3 i menu 18:00-2:59.
        private const int SleepNightTicks = 10;   // tikow ksiegi pelnej stawki (tick o godzinie h liczy godzine h-1..h; swit-9 .. swit)
        /// <summary>Ksiega snu (gracz OnHourly i AI): tick o godzinie h w nocy snu = h w [swit-9, swit] (10 tikow, przez polnoc).</summary>
        internal static bool LedgerNight(int h) { return Mod24(h - (PlayerDawn - (SleepNightTicks - 1))) < SleepNightTicks; }
        /// <summary>Sen w menu i w karczmie (godzina zegara): noc snu = [swit-9, swit) - 9 godzin zegara, ktore ksiega liczy tikami swit-8 .. swit.</summary>
        internal static bool MenuNight(int h) { return Mod24(h - (PlayerDawn - (SleepNightTicks - 1))) < SleepNightTicks - 1; }
        /// <summary>Pierwsza godzina nocy snu (do logu): swit-9.</summary>
        internal static int SleepNightStart { get { return Mod24(PlayerDawn - (SleepNightTicks - 1)); } }
        // 315b (Jeff 01.11: "trening moze trwac poza nocna czyli od 21 do 3 w noc nie ma treningu a poza tymi godzinami jest okienko aby przeprowadzic trening"):
        // NOC OBOZU GRACZA = godziny obozu swiata (CampStart..CampEnd, przy 21-3 godziny 21:00-2:59) - wtedy ludzie leza i nie cwicza (CampDrill.DayHour,
        // musztra AI Drill.DayRestHours/DayDrillHours), trening przed snem 311e konczy sie o jej poczatku. Dotad ta granica byla MenuNight (swit-9 = 18:00).
        // Stawka snu (pelna od swit-9: LedgerNight ksiegi gracza i AI, MenuNight paska snu i karczmy) BEZ ZMIAN - na niej stoi splata dlugu AI (oboz splaty
        // od DebtCampHour, m97-oboz) i gracza; pelna noc 21-3 to 6 tikow ksiegi 22..3 = 6.0 h = baza. Rowne godziny obozu (swiat nie obozuje) - jak dotad MenuNight.
        /// <summary>315b: noc obozu gracza (godzina zegara) - bez musztry, lozko: godziny obozu swiata; rowne godziny obozu - MenuNight (swit 6: 21:00-5:59).</summary>
        internal static bool BedNight(int h) { return CampStart == CampEnd ? MenuNight(h) : InCamp(h); }
        /// <summary>315b: pierwsza godzina nocy obozu gracza (zmierzch musztry i treningu przed snem): CampStart; rowne godziny obozu - SleepNightStart.</summary>
        internal static int BedNightStart { get { return CampStart == CampEnd ? SleepNightStart : CampStart; } }
        private static int Mod24(int h) { return ((h % 24) + 24) % 24; }
        /// <summary>Swit rachunku snu gracza: koniec obozu, a przy rownych godzinach (swiat nie obozuje) stary swit 6:00.</summary>
        internal static int PlayerDawn { get { int st = CampStart, e = CampEnd; return st == e ? 6 : e; } }

        /// <summary>Czy tick o godzinie h jest godzina obozu (s..e-1, takze przez polnoc; s == e = nigdy).</summary>
        internal static bool InCamp(int h)
        {
            int st = CampStart, e = CampEnd, x = Mod24(h);
            if (st == e) return false;
            return st < e ? (x >= st && x < e) : (x >= st || x < e);
        }

        // straznik snu i zdejmowanie namiotow chodza na zegarze GRY (co 0.1 h), nie
        // na sekundach realnych - przy x8 sekunda to ok. 2 h gry i obudzony jechal
        // z namiotem do nastepnego przegladu (audyt 07: sr. 1.29, maks. 5.69 jedn.)
        private const double GuardStepHours = 0.1;
        private static CampaignTime _lastTentDrop = CampaignTime.Zero;
        // pozycja przy postawieniu namiotu AI - kto odjechal > 0.3 jedn., traci namiot
        private static readonly System.Collections.Generic.Dictionary<MobileParty, Vec2> _tentPos =
            new System.Collections.Generic.Dictionary<MobileParty, Vec2>();
        // f9-predkosc (MapSpeedPerf, sam widok): namioty AI stawiane i zdejmowane najwyzej po TentPerFrame na klatke ekranu mapy. Postawienie to encja z herbem
        // klanu (AddTentEntityForParty), zdjecie - przebudowa wizerunku partii (ClearVisualMemory); przy starcie obozu w gestym miejscu do AiTentCap (60) naraz
        // w klatce taktu godziny (AiNightCamp maks. 18-52 ms w logach Jeffa), o swicie tyle samo. Ksiega snu, rozkazy i _camping bez zmian - tylko chwila obrazka.
        private const int TentPerFrame = 8;
        private static readonly System.Collections.Generic.List<MobileParty> _tentClear = new System.Collections.Generic.List<MobileParty>();   // zdjecia switu czekajace
        private static bool _tentMore;   // RefreshNearbyTents zostawil kandydatow (budzet klatki) - TentFrameWork dobiera w nastepnej klatce
        // liczniki godziny (log w linii "AiNightCamp"): obudzenia wedlug rodzaju i zjazd
        private static float _wokenDriftSum, _wokenDriftMax;
        private static int _wokenHold, _wokenOurOrder, _wokenOther;
        private static int _tentDropsHour; private static float _tentDropMax;
        // stoper: czas HoldSleepers i DropMovedTents w ms na godzine gry
        private static int _holdCalls, _dropCalls; private static double _holdMsSum, _holdMsMax, _dropMsSum, _dropMsMax;
        // poprawki recenzji: faktyczny odstep przegladow w h gry (zjazd zalezy od niego, nie tylko od kroku 0.1),
        // potkniecia per partia (dlawiony log) i linia ustawien obozu przy kazdej zmianie
        private static double _holdDhMax, _dropDhMax;
        private static int _guardStumbles;
        private static int _cfgSig = -1;

        /// <summary>Nowa gra albo wczytanie (konstruktor ArmouryBehavior): stan nocy jednej
        /// kampanii nie przecieka do drugiej; zegary od zera = straznik rusza od reki.</summary>
        internal static void ResetWorld()
        {
            try
            {
                _camping.Clear(); _tented.Clear(); _bedPos.Clear(); _stillPos.Clear(); _tentPos.Clear(); _orders.Clear();
                _tentClear.Clear(); _tentMore = false;   // f9-predkosc: kolejka namiotow poprzedniej kampanii (jej wizerunkow juz nie ma)
                _lastHoldSweep = CampaignTime.Zero; _lastTentDrop = CampaignTime.Zero; _lastTentRefresh = DateTime.MinValue;
                _cfgSig = -1;
                _nightfallPending619 = false;   // Recenzja 619: odlozone pytanie zmierzchu nie przechodzi do nastepnej kampanii
                // T10 poprawka recenzji: pozycja gracza z poprzedniej kampanii nie liczy sie jako ruch - pierwsza godzina po wczytaniu
                // to postoj, tak samo dla gracza i dla partii AI (ksiega AI: brak poprzedniego odczytu = postoj)
                _hadPos = false;
                // recenzja MUSZTRA-j (uwagi 6, 13; CLAUDE.md 8.0 "stan czyszczony miedzy kampaniami"): dlug snu gracza nie przechodzi do nowej kampanii
                // w tym samym uruchomieniu gry (nowa gra nie wola Import) - inaczej zabieralby predkosc, morale i pierwszy dzien musztry bez zadnej nocy.
                // Wczytanie: Import (SyncData, po konstruktorze) ustawia te pola z zapisu jak dotad
                Debt = 0; DawnDebt = 0; _restTonight = 0f; _credited = false;
                // noc 15/16.10: zegar ksiegi i stan nocy gracza nowej paczki od zera (pamiec sesji, bez zapisu)
                NightClock.Reset();
                _lastRestPlayer = false; _lastMovedPlayer = false;
                _menuDawnCut = 0f; _dawnOwed = 0f; _dawnDeferredUp = 0;
                _menuNeeded = -1f; _menuDebt0 = 0; _menuDawns = 0;
                _dawnHoldH = -1; _wakeWhy = null;   // 315a: czekanie do switu z poprzedniej kampanii nie przechodzi
                _menuSleptHour = false; _menuSleptDay = false;   // 316b
                _promptNight = -1; _warnNight = -1; _campMsgNight = -1; _raidNight = -1;
                _marchHoursDay = 0; _autoCampDay = 0; _sleepCutDay = 0; _lastDawnMsg = null;
                _lastRaidAt = -1e9; _raidWorkHoursDay = 0; _raidWorkLogDay = long.MinValue;   // m103-drobne: rabunek gracza z poprzedniej kampanii nie jest praca tej godziny
                ResetRaidHalt();   // 577: postoj nocny przy rabunku poprzedniej kampanii / sprzed wczytania (tylko pamiec)
                // PlayerSleepGuard: flaga snu z poprzedniej kampanii / sprzed wczytania nie przechodzi (dotad zawieszony sen przezywal wczytanie zapisu
                // z mapy); wczytanie zapisu z menu snu ustawia ja od nowa w SleepInit (menu wstaje po konstruktorze)
                var sg = Settings.Current;
                if (sg == null || sg.PlayerSleepGuard) _sleeping = false;
                ResetHourCounters();
                ResetAi();   // T10: ksiega snu AI, snu dluznikow, alarmy, wstrzymani w osadach
                ResetGate(); // E7/O1 (228): zegar przegladu osad
                TbsReset();  // 311e: wybor treningu przed snem i liczniki - nowa kampania od MCM (wczytanie: Import z zapisu)
            }
            catch { }
        }

        /// <summary>E8/S (246, PLAN 8.11; recenzja T1 juz to wskazala): reszta stanu obozu GRACZA, ktorej ResetWorld nie obejmowal - nowa kampania albo
        /// wczytanie (konstruktor ArmouryBehavior przez StateHygiene.ResetAll; osobno od ResetWorld - pod kluczem StateHygieneEnabled). Dotad do konca
        /// procesu zyly: licznik potkniec namiotu (3 wywrotki w jednej kampanii gasily namioty takze w nastepnej), odcisk wizerunku z namiotem,
        /// dzien pytania o nocleg (ten sam numer dnia w drugiej kampanii = tego zmierzchu bez pytania) i flaga "gracz stoi obozem"
        /// (CampScene: bitwa w obozie). Stan jak po uruchomieniu gry: namiot stawia pierwsza godzina nocnego postoju (OnHourly) albo menu snu.
        /// Wizerunkow nie rusza (mapa nowej kampanii buduje je od nowa). Zwraca, ile z tych rzeczy zostalo w pamieci (do linii startu).</summary>
        internal static int ResetCamp()
        {
            int had = (PlayerCamped ? 1 : 0) + (_tentStrikes > 0 ? 1 : 0) + (_tentChildren >= 0 ? 1 : 0) + (_promptDay >= 0 || _promptNight >= 0 ? 1 : 0);
            _tentStrikes = 0; _tentChildren = -1; _promptDay = -1; PlayerCamped = false;
            _promptNight = -1; _warnNight = -1; _campMsgNight = -1; _raidNight = -1;   // noc 15/16.10 (NightMarchNotice): numery nocy pytania, ostrzezenia i obozu - jak dzien pytania
            return had;
        }

        private static void ResetHourCounters()
        {
            _wokenHour = 0; _wokenDriftSum = 0f; _wokenDriftMax = 0f; _wokenHold = 0; _wokenOurOrder = 0; _wokenOther = 0;
            _tentDropsHour = 0; _tentDropMax = 0f;
            _holdCalls = 0; _dropCalls = 0; _holdMsSum = 0; _holdMsMax = 0; _dropMsSum = 0; _dropMsMax = 0;
            _holdDhMax = 0; _dropDhMax = 0;
            ResetGateHour();   // E7/O1 (228): liczniki bramki i fazy snu - razem z wypisaniem linii
        }

        /// <summary>Potkniecie na jednej partii w straznikach: liczymy, log pierwsze 3 i co setne (bez gaszenia straznika).</summary>
        private static void GuardStumble(string where, MobileParty mp, Exception e)
        {
            _guardStumbles++;
            if (_guardStumbles <= 3 || _guardStumbles % 100 == 0)
            {
                string who = "?";
                try { who = mp != null ? mp.StringId : "null"; } catch { }
                Log.Error(where + " (partia " + who + ", potkniecie " + _guardStumbles + " w sesji)", e);
            }
        }

        /// <summary>Linia ustawien obozu swiata - przy pierwszym ticku i przy kazdej zmianie (MCM / Armoury.json).</summary>
        private static void LogCampConfig(Settings s)
        {
            int st = CampStart, e = CampEnd;
            int sig = st * 10000 + e * 100 + (s.AiCampsAtNight ? 10 : 0) + (s.ArmyLeadersAlwaysCamp ? 1 : 0)
                      + Math.Max(0, Math.Min(95, s.AiCampSkipPercent)) * 1000000;
            // T10: nowe przelaczniki i progi w tym samym podpisie (zmiana w MCM = nowa linia)
            sig = sig * 31 + (s.AiNightMarchByReason ? 1 : 0) * 8 + (s.AiSleepDebt ? 1 : 0) * 4 + (s.AiNightReliefWider ? 1 : 0) * 2 + (DryBuild ? 1 : 0);
            sig = sig * 31 + (int)Math.Round(s.AiNightsAwakeInChase * 100f) * 7 + (int)Math.Round(s.AiCampDangerRadius * 10f);
            sig = sig * 31 + s.MaxForcedNights;   // T10-R
            if (sig == _cfgSig) return;
            _cfgSig = sig;
            Log.Info("NightRest: oboz swiata " + (st == e ? "WYLACZONY (rowne godziny " + st + "/" + e + ")" : st + ":00-" + e + ":00")
                     + " (AiCampsAtNight=" + s.AiCampsAtNight + ", ArmyLeadersAlwaysCamp=" + s.ArmyLeadersAlwaysCamp
                     + ", AiCampSkipPercent=" + s.AiCampSkipPercent + ", swit gracza " + PlayerDawn + ":00, krok straznika "
                     + GuardStepHours.ToString("0.00", CultureInfo.InvariantCulture) + " h gry)."
                     + " T10: AiNightMarchByReason=" + s.AiNightMarchByReason + ", AiSleepDebt=" + s.AiSleepDebt
                     + ", AiNightReliefWider=" + s.AiNightReliefWider + ", AiNightsAwakeInChase="
                     + s.AiNightsAwakeInChase.ToString("0.##", CultureInfo.InvariantCulture) + ", promien alarmu "
                     + s.AiCampDangerRadius.ToString("0.#", CultureInfo.InvariantCulture) + " jedn., poscig do " + CampLen()
                     + " h marszu, odsiecz do " + (2 * CampLen()) + " h, oboz splaty dlugu 1 od " + DebtCampHour + ":00, noc snu (pelna stawka) " + SleepNightStart + ":00-" + PlayerDawn + ":00"
                     + ", noc obozu gracza (bez musztry, trening 311e do zmierzchu, 315b) " + BedNightStart + ":00-" + PlayerDawn + ":00"
                     + "; T10-R: MaxForcedNights=" + s.MaxForcedNights + (s.MaxForcedNights > 0 ? " (potem obowiazkowy odpoczynek do dlugu 0, ucieczka tylko przed wrogiem >= "
                        + CrushRatio.ToString("0.#", CultureInfo.InvariantCulture) + " x silniejszym; armia wedlug najbardziej zmeczonej partii)" : " (bez limitu - stare reguly)")
                     + (DryBuild ? " - DLL NA SUCHO (T10_DRY): tylko log, zachowanie i kary jak w T1" : "")
                     + (!DryBuild && !s.AiNightMarchByReason ? " - powody nocnego marszu tylko w logu (na sucho)" : "")
                     + (!DryBuild && !s.AiSleepDebt ? " - ksiega snu AI tylko w logu (na sucho)" : "") + ".");
        }

        private static string HourCountersText()
        {
            var ci = CultureInfo.InvariantCulture;
            return " Zjazd obudzonych: sr. " + (_wokenHour > 0 ? _wokenDriftSum / _wokenHour : 0f).ToString("0.00", ci)
                   + ", maks. " + _wokenDriftMax.ToString("0.00", ci)
                   + "; rodzaj: Hold bez rozkazu " + _wokenHold + ", rozkaz jak nasz zapamietany " + _wokenOurOrder
                   + ", inny rozkaz " + _wokenOther
                   + ". Namioty zdjete po zjezdzie: " + _tentDropsHour + " (maks. zjazd " + _tentDropMax.ToString("0.00", ci) + ")."
                   + " Stoper: HoldSleepers " + _holdCalls + " x, sr. " + (_holdCalls > 0 ? _holdMsSum / _holdCalls : 0).ToString("0.000", ci)
                   + " ms, maks. " + _holdMsMax.ToString("0.000", ci) + " ms; DropMovedTents " + _dropCalls + " x, sr. "
                   + (_dropCalls > 0 ? _dropMsSum / _dropCalls : 0).ToString("0.000", ci) + " ms, maks. " + _dropMsMax.ToString("0.000", ci) + " ms."
                   + " Odstep przegladow maks.: HoldSleepers " + _holdDhMax.ToString("0.000", ci) + " h, DropMovedTents "
                   + _dropDhMax.ToString("0.000", ci) + " h gry. Potkniecia straznikow w sesji: " + _guardStumbles + ".";
        }

        private static double MsSince(long t0)
        {
            return (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }

        /// <summary>Zegar gry: true, gdy od ostatniego przegladu minelo >= 0.1 h gry
        /// albo roznica jest ujemna (wczytany wczesniejszy zapis / nowa kampania).</summary>
        private static bool GuardDue(ref CampaignTime last, ref double dhMax)
        {
            var now = CampaignTime.Now;
            double dh = (now - last).ToHours;
            if (dh >= GuardStepHours || dh < 0)
            {
                // odstep > 1 h = pierwszy przeglad nocy / po wczytaniu - nie jest odstepem straznika
                if (dh <= 1.0 && dh > dhMax) dhMax = dh;
                last = now; return true;
            }
            return false;
        }

        /// <summary>
        /// T1: namioty AI z kolumn, ktore ruszyly - co 0.1 h GRY (koniec "jadacego
        /// namiotu"). Kazda partia z _tented, ktora odjechala > 0.3 jedn. od miejsca
        /// postawienia namiotu, traci namiot (odswiezenie namiotow postawi go od nowa,
        /// jesli straznik polozy ja spac w nowym miejscu). Lista _tented <= AiTentCap.
        /// </summary>
        private static void DropMovedTents()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                for (int i = _tented.Count - 1; i >= 0; i--)
                {
                    var t = _tented[i];
                    try
                    {
                        if (t == null || t == MobileParty.MainParty) continue;
                        Vec2 at;
                        if (!_tentPos.TryGetValue(t, out at)) continue;
                        float moved = t.GetPosition2D.Distance(at);
                        if (moved <= 0.3f) continue;
                        Tent(t, false);
                        _tented.RemoveAt(i);
                        _tentDropsHour++;
                        if (moved > _tentDropMax) _tentDropMax = moved;
                    }
                    catch (Exception e)
                    {
                        // jedna partia nie urywa przegladu; zepsuta wypada z listy, zeby nie potykac sie co 0.1 h
                        GuardStumble("DropMovedTents", t, e);
                        try { if (i < _tented.Count && _tented[i] == t) { _tented.RemoveAt(i); if (t != null) Tent(t, false); } } catch { }
                    }
                }
            }
            catch (Exception e) { Log.Error("DropMovedTents", e); }
            double ms = MsSince(t0);
            _dropCalls++; _dropMsSum += ms; if (ms > _dropMsMax) _dropMsMax = ms;
        }
        // ---- koniec T1 (pola i pomocnicze)

        // TWARDY SEN (Jeff 20.09: "AI i bandy nie spia, namiot sie porusza").
        // Ai.DisableForHours() gasi tylko WLASNE myslenie partii - nie blokuje
        // ruchu do celu, ktory ktos nada z zewnatrz. StrategicCampaignAI co
        // 4 godziny (takze 0:00 i 4:00) wola SetMove* na wodzach armii, gdy
        // TargetSettlement != cel - a po naszym Hold jest null, wiec rozkaz
        // pada ZAWSZE i kolumna jedzie cala noc z namiotem na plecach.
        // AIInfluence (zaciemniony) tez wola SetMove*. Dlatego: pozycja z chwili
        // polozenia sie + straznik co sekunde, ktory kladzie z powrotem kazdego,
        // kto dostal rozkaz albo sie przesunal, i liczy, kto go budzil.
        private static readonly System.Collections.Generic.Dictionary<MobileParty, Vec2> _bedPos =
            new System.Collections.Generic.Dictionary<MobileParty, Vec2>();
        private static CampaignTime _lastHoldSweep = CampaignTime.Zero;   // T1: zegar GRY, nie realny
        private static int _wokenHour;      // obudzeni cudza reka od ostatniego taktu godzinowego
        private static int _wokenSession;   // razem w sesji (do dlawienia logu)

        /// <summary>Straznik snu: kazdy spiacy, ktory ma cudzy rozkaz albo
        /// zjechal z legowiska, wraca na Hold. Wolane z OnTick co 0.1 h gry (T1).</summary>
        private static void HoldSleepers()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            bool phase = GateOn(Settings.Current);   // E7/O1 (228): faza snu - AI spiacego odnawiane przed terminem
            try
            {
                for (int i = _camping.Count - 1; i >= 0; i--)
                {
                    var mp = _camping[i];
                    try
                    {
                        // E7/O1 (228, O1-magazyn): legowisko wypada razem z obozem - inaczej SleepKind uznalby za spiacego partie, ktorej nikt nie pilnuje
                        if (mp == null || !mp.IsActive) { _camping.RemoveAt(i); if (mp != null) _bedPos.Remove(mp); continue; }
                        if (mp.MapEvent != null || mp.CurrentSettlement != null) continue;   // bitwa/osada - nie nasza sprawa
                        if (ShipSpeed605.SkipHold(mp)) continue;   // 605: na wodzie (morze, przejscie lad-morze, tratwa) nikt nie stoi w Hold
                        if (phase) KeepAsleep(mp, SkCamp);
                        Vec2 bed;
                        if (!_bedPos.TryGetValue(mp, out bed)) { bed = mp.GetPosition2D; _bedPos[mp] = bed; }
                        float drift = mp.GetPosition2D.Distance(bed);
                        bool ordered = mp.DefaultBehavior != TaleWorlds.CampaignSystem.Party.AiBehavior.Hold
                                       || mp.TargetSettlement != null || mp.TargetParty != null;
                        if (!ordered && drift <= 0.3f) continue;

                        string what = mp.DefaultBehavior.ToString()
                            + (mp.TargetSettlement != null ? " -> " + mp.TargetSettlement.Name : "")
                            + (mp.TargetParty != null ? " -> " + mp.TargetParty.Name : "");
                        // T1: rodzaj obudzenia (przed SetMoveModeHold) - sam zjazd na Hold,
                        // rozkaz taki jak nasz zapamietany przed snem, albo inny cudzy rozkaz
                        NightOrder mine;
                        bool same = false;   // F7: rozkaz taki jak zapamietany - nie ma czego dopisywac
                        if (!ordered) _wokenHold++;
                        else if (_orders.TryGetValue(mp, out mine) && mine != null && mine.Behavior == mp.DefaultBehavior
                                 && mine.Settlement == mp.TargetSettlement && mine.Party == mp.TargetParty) { _wokenOurOrder++; same = true; }
                        else _wokenOther++;
                        if (mp.IsLordParty) _wokenLord++; else if (mp.IsCaravan) _wokenCar++;   // E7/O1 (228): rodzaj obudzonych (tylko licznik)
                        // F7 (siatka): inny cudzy rozkaz, ktory ominal bramke, czeka do switu jak rozkaz zatrzymany bramka - zapis PRZED Hold (tylko przy kluczu)
                        // i we wlasnym try: potkniecie zapisu jest liczone, a straznik i tak kladzie partie
                        if (phase && ordered && !same) { try { KeepCaughtOrder(mp); } catch (Exception ex) { GuardStumble("KeepCaughtOrder", mp, ex); } }
                        _wokenDriftSum += drift; if (drift > _wokenDriftMax) _wokenDriftMax = drift;
                        mp.Ai.DisableForHours(1);
                        mp.SetMoveModeHold();
                        _bedPos[mp] = mp.GetPosition2D;   // spi tam, gdzie go zlapalismy
                        _wokenHour++; _wokenSession++;
                        // pierwsze trzy w calosci, potem co dwudziesty - liczniki biegna zawsze
                        if (_wokenSession <= 3 || _wokenSession % 20 == 0)
                            Log.Info("AiNightCamp: obudzony cudza reka " + mp.Name + " (rozkaz " + what
                                     + ", zjechal " + drift.ToString("0.00", CultureInfo.InvariantCulture)
                                     + (mp.Army != null ? ", wodz armii" : "")
                                     + ") - klade z powrotem. Razem w sesji: " + _wokenSession + ".");
                    }
                    catch (Exception e)
                    {
                        // jedna partia nie urywa przegladu; zepsuta wypada z listy (noc odnowi ja o pelnej godzinie)
                        GuardStumble("HoldSleepers", mp, e);
                        try { if (i < _camping.Count && _camping[i] == mp) { _camping.RemoveAt(i); if (mp != null) _bedPos.Remove(mp); } } catch { }   // E7/O1: legowisko razem z obozem
                    }
                }
            }
            catch (Exception e) { Log.Error("HoldSleepers", e); }
            double ms = MsSince(t0);
            _holdCalls++; _holdMsSum += ms; if (ms > _holdMsMax) _holdMsMax = ms;
        }

        /// <summary>
        /// NAMIOTY WOKOL GRACZA, ODSWIEZANE CZESTO (Jeff: "mijam obozy, a stoi
        /// konik - ma byc namiot"). Stary przydzial szedl raz na godzine GRY,
        /// wiec podjezdzajac do spiacego obozu w pol godziny widziales figurke.
        /// Teraz: co ~2 sekundy REALNE zdejmujemy namioty poza zasiegiem
        /// i obudzonym, a spiacym w zasiegu stawiamy - do limitu AiTentCap.
        /// Wizerunki ruszamy TYLKO przy zmianie stanu (pulapka z CLAUDE.md).
        /// </summary>
        private static void RefreshNearbyTents(Settings s)
        {
            try
            {
                // f9-predkosc (MapSpeedPerf): zdjecia switu z kolejki schodza PRZED kazdym nowym namiotem (najpierw zdjac, potem stawiac - jak dotad);
                // stawianie najwyzej TentPerFrame namiotow na wywolanie - reszta w nastepnych klatkach (TentFrameWork), zamiast do 60 encji z herbami w jednej klatce
                if (_tentClear.Count > 0) DrainTentClear(int.MaxValue);
                _tentMore = false;
                int budget = s.MapSpeedPerf ? TentPerFrame : int.MaxValue, made = 0;
                if (!s.CampTentIcon || MobileParty.MainParty == null) return;
                var me = MobileParty.MainParty.GetPosition2D;
                float radius = MathF.Max(5f, s.AiTentRadius);
                int hh = CampaignTime.Now.GetHourOfDay;
                bool nightNow = InCamp(hh);   // T1: jedna noc obozu
                for (int i = _tented.Count - 1; i >= 0; i--)
                {
                    var t = _tented[i];
                    bool asleep = t != null && t.Ai != null && t.Ai.IsDisabled;
                    bool still = t != null && nightNow && IsStill(t);
                    bool drop = t == null || !t.IsActive || t.MapEvent != null
                                || (!asleep && !still)
                                || t.GetPosition2D.Distance(me) > radius + 3f;
                    if (drop) { Tent(t, false); _tented.RemoveAt(i); }
                }
                foreach (var mp in _camping)
                {
                    if (_tented.Count >= Math.Max(0, s.AiTentCap)) break;
                    if (mp == null || !mp.IsActive || mp.MapEvent != null) continue;
                    if (mp.Ai == null || !mp.Ai.IsDisabled) continue;      // obudzony = zadnego namiotu
                    if (_tented.Contains(mp)) continue;
                    if (mp.GetPosition2D.Distance(me) > radius) continue;
                    if (made >= budget) { _tentMore = true; break; }   // f9: reszta w nastepnej klatce
                    Tent(mp, true);
                    _tented.Add(mp);
                    made++;
                }
                // NOCA kazda STOJACA kolumna w zasiegu wyglada jak oboz (Jeff
                // 31.08: "inni stoja konik lub piechur jakby nic; promien ~100")
                // - takze te, ktore zatrzymalo vanilla AI, nie nasz nocleg
                if (nightNow && !_tentMore)
                {
                    foreach (var mp in MobileParty.All)
                    {
                        if (_tented.Count >= Math.Max(0, s.AiTentCap)) break;
                        if (mp == null || !mp.IsActive || mp == MobileParty.MainParty) continue;
                        if (!mp.IsLordParty && !mp.IsCaravan) continue;
                        if (mp.CurrentSettlement != null || mp.MapEvent != null || mp.BesiegerCamp != null) continue;
                        if (mp.AttachedTo != null || ShipSpeed605.Afloat(mp)) continue;
                        if (_tented.Contains(mp)) continue;
                        if (mp.GetPosition2D.Distance(me) > radius) continue;
                        if (!IsStill(mp)) continue;
                        if (Undead.Party(mp)) continue;                    // umarli nie obozuja
                        if (made >= budget) { _tentMore = true; break; }   // f9: reszta w nastepnej klatce
                        Tent(mp, true);
                        _tented.Add(mp);
                        made++;
                    }
                }
                PruneStill(me, radius);
            }
            catch (Exception e) { Log.Error("RefreshNearbyTents", e); }
        }

        /// <summary>
        /// f9-predkosc (MapSpeedPerf): praca namiotow AI w klatce ekranu mapy (MapFramePostfix - raz na klatke, takze na pauzie): najpierw do TentPerFrame zdjec
        /// switu z kolejki, potem - gdy RefreshNearbyTents zostawil kandydatow - jeszcze jeden dobor (znowu najwyzej TentPerFrame postawien). Warunki jak przy
        /// wolaniu RefreshNearbyTents z taktu godzinowego (oboz swiata, ikony namiotow, godzina obozu) - bez "ktos spi": stojace kolumny nocy maja namiot takze przy
        /// pustym obozie swiata (recenzja calosci scalenia6); klucz wylaczony w trakcie gry - kolejka schodzi od reki.
        /// </summary>
        private static void TentFrameWork()
        {
            var s = Settings.Current;
            if (_tentClear.Count > 0) DrainTentClear(s != null && s.MapSpeedPerf ? TentPerFrame : int.MaxValue);
            if (!_tentMore) return;
            // recenzja calosci (scalenie6): bez warunku "ktos spi" (_camping) - _tentMore stawia tez petla stojacych kolumn nocy (RefreshNearbyTents), ktora nie pyta
            // o _camping; przy pustym obozie swiata reszta kolumn czekala na takt godzinowy po TentPerFrame na godzine gry (przed f9 - wszystkie w jednym wywolaniu)
            if (s == null || !s.MapSpeedPerf || !s.AiCampsAtNight || !s.CampTentIcon || Campaign.Current == null
                || !InCamp(CampaignTime.Now.GetHourOfDay))
            { _tentMore = false; return; }
            MapSpeedProfile.TentBacklogRuns++;
            RefreshNearbyTents(s);
        }

        /// <summary>f9-predkosc: zdjecie najwyzej n namiotow z kolejki switu (od konca listy). Kazdy namiot schodzi dokladnie raz (Tent(mp, false) jak dotad o swicie).</summary>
        private static void DrainTentClear(int n)
        {
            int k = 0;
            while (_tentClear.Count > 0 && k < n)
            {
                int i = _tentClear.Count - 1;
                var mp = _tentClear[i];
                _tentClear.RemoveAt(i);
                Tent(mp, false);
                k++;
            }
        }

        // czy partia stoi w miejscu: porownanie z pozycja z poprzedniego
        // odswiezenia namiotow (co ~2 s realne) - zadnych dodatkowych tickow.
        // T1 (uwaga S3): prog liczony od uplywu czasu GRY od pomiaru - "stoi" =
        // przesuniecie < 0.1 jedn. na godzine gry (najmniej 0.01 jedn.); przy x8
        // 2 s realne to kilka godzin gry i staly prog 0.08 przepuszczal wolne kolumny
        // poprawka recenzji: pomiar blizej niz 0.05 h gry od poprzedniego (pauza, dwa odswiezenia
        // w jednej klatce) nie jest pomiarem - zwraca poprzedni werdykt i nie nadpisuje bazy
        private const double StillMinHours = 0.05;
        private struct StillMark { public Vec2 Pos; public CampaignTime At; public bool Still; }
        private static readonly System.Collections.Generic.Dictionary<MobileParty, StillMark> _stillPos =
            new System.Collections.Generic.Dictionary<MobileParty, StillMark>();

        private static bool IsStill(MobileParty mp)
        {
            try
            {
                var pos = mp.GetPosition2D;
                var now = CampaignTime.Now;
                StillMark prev;
                bool known = _stillPos.TryGetValue(mp, out prev);
                double dh = known ? (now - prev.At).ToHours : -1;
                if (known && dh >= 0 && dh < StillMinHours) return prev.Still;   // za krotko - poprzedni werdykt
                bool still = false;                                // pierwszy pomiar, wczytanie albo stary pomiar - nie stoi
                if (known && dh >= 0 && dh <= 6)
                    still = prev.Pos.Distance(pos) < Math.Max(0.01f, 0.1f * (float)dh);
                _stillPos[mp] = new StillMark { Pos = pos, At = now, Still = still };
                return still;
            }
            catch { return false; }
        }

        private static void PruneStill(Vec2 me, float radius)
        {
            try
            {
                if (_stillPos.Count < 400) return;
                var drop = new System.Collections.Generic.List<MobileParty>();
                foreach (var kv in _stillPos)
                    if (kv.Key == null || !kv.Key.IsActive || kv.Key.GetPosition2D.Distance(me) > radius * 2f)
                        drop.Add(kv.Key);
                foreach (var k in drop) _stillPos.Remove(k);
            }
            catch { }
        }

        /// <summary>
        /// ROZKAZ ZAPAMIETANY NA NOC. Stare obozowanie wolalo SetMoveModeHold(),
        /// ktore KASUJE rozkaz lorda - o swicie AI zaczynalo myslec od zera,
        /// a przy dwoch podobnie kuszacych celach chodzilo tam i z powrotem
        /// (Jeff w armii: "bezsensowne lazenie"). Teraz rozkaz zapisujemy przed
        /// snem i oddajemy go o switku - lord budzi sie z tym, po co wyszedl.
        /// </summary>
        private sealed class NightOrder
        {
            public TaleWorlds.CampaignSystem.Party.AiBehavior Behavior;
            public TaleWorlds.CampaignSystem.Settlements.Settlement Settlement;
            public MobileParty Party;
            public bool Wake;   // poprawka 174b (recenzja): zamiast rozkazu - pobudka przez WakeHandler (karawana, ktorej kontrakt zwolniono w nocy)
            // E7/O1 (228): droga, port i punkt rozkazu zatrzymanego bramka (SleepGate) - ApplyOrder oddaje go ta sama droga; wpisy z RememberOrder
            // maja wartosci domyslne (Default, bez portu, bez punktu) - zachowanie jak dotad (zapamietywanie drogi przy zasnieciu - etap 8)
            public MobileParty.NavigationType Nav = MobileParty.NavigationType.Default;
            public bool Port;
            public CampaignVec2 Point;
            public bool HasPoint;
            public bool Gated;  // rozkaz zatrzymany bramka (nie zapamietany przy zasnieciu) - tylko liczniki
        }

        /// <summary>Poprawka 174b (recenzja): pobudka partii ze znacznikiem Wake (MaterialOrders.WakeAtDawn - decyzja BK ReleaseCaravanFromHold).</summary>
        internal static System.Action<MobileParty> WakeHandler;

        private static readonly System.Collections.Generic.Dictionary<MobileParty, NightOrder> _orders =
            new System.Collections.Generic.Dictionary<MobileParty, NightOrder>();

        /// <summary>174b: partia spi w nocnym obozie swiata (rozkaz zapamietany przed snem, swit go odda). Odczyt slownika O(1).
        /// Krytyka 174b (5): _orders czysci tylko galaz switu w AiNightCamp, a OnHourly wychodzi wczesniej przy NightRestEnabled = false
        /// albo martwym bohaterze gracza - stary wpis nie moze wtedy udawac snu, wiec sprawdzamy tez wylaczniki i godzine obozu.
        /// F7: przy SleepersHoldOrders ta sama definicja co bramka (SleepKind): legowisko _bedPos, dopoki oboz trwa - do ticku switu (CampHolds; zegar
        /// zostaje jako bezpiecznik - najdalej godzine po koncu obozu). Bez tego w oknie 6:00 - tick switu kontrakt surowca (MaterialOrders.ReleasePrefix)
        /// uznawal spiaca karawane za obudzona. Klucz wylaczony - jak dotad (_orders i godzina zegara).</summary>
        internal static bool IsCamping(MobileParty mp)
        {
            try
            {
                if (mp == null || (_orders.Count == 0 && _bedPos.Count == 0)) return false;
                var s = Settings.Current;
                if (s == null || !s.NightRestEnabled || !s.AiCampsAtNight) return false;
                int h = CampaignTime.Now.GetHourOfDay;
                if (GateOn(s)) return _bedPos.ContainsKey(mp) && CampHolds(s, h);
                return InCamp(h) && _orders.ContainsKey(mp);
            }
            catch { return false; }
        }

        /// <summary>594 (watek glowny, tylko odczyt): partia spi (oboz nocy, alarm nocy, sen dlugu) z zapamietanym rozkazem DefendSettlement tej osady -
        /// swit / pobudka go odda (ApplyOrder). 592 nie zrzuca wtedy stanu czekania odsieczy.</summary>
        internal static bool SleepsWithDefend(MobileParty mp, TaleWorlds.CampaignSystem.Settlements.Settlement st)
        {
            try
            {
                if (mp == null || st == null) return false;
                NightOrder o;
                if (_orders.Count > 0 && _orders.TryGetValue(mp, out o) && DefendOf(o, st)) return true;
                DebtSleeper ds;
                if (_debtSleep.Count > 0 && _debtSleep.TryGetValue(mp, out ds) && ds != null && DefendOf(ds.Order, st)) return true;
                AlarmInfo a;
                if (_alarmed.Count > 0 && _alarmed.TryGetValue(mp, out a) && a != null && DefendOf(a.Order, st)) return true;
            }
            catch { }
            return false;
        }

        private static bool DefendOf(NightOrder o, TaleWorlds.CampaignSystem.Settlements.Settlement st)
        {
            return o != null && !o.Wake && o.Behavior == TaleWorlds.CampaignSystem.Party.AiBehavior.DefendSettlement && o.Settlement == st;
        }

        /// <summary>174b.1 (krytyka 6): kontrakt surowca zwolniony albo dostarczony w nocy - swit nie oddaje karawanie zapamietanego celu kontraktu
        /// (np. obleganego albo wrogiego miasta). Spi dalej do switu jak kazda. Poprawka 174b (recenzja): wake = true (zywa karawana) - zamiast skasowania
        /// wpis dostaje znacznik pobudki: o swicie (albo przy nocnym alarmie) WakeHandler wola decyzje BK. Samo skasowanie dawalo o swicie postoj (nastepna
        /// godzina obozu zapamietywala juz Hold), a BK ruszal karawane dopiero w swoim ticku - dlawik BKROT raz na dobe, do ok. 23 h stania.</summary>
        internal static void ForgetOrder(MobileParty mp, bool wake = false)
        {
            try
            {
                if (mp == null || _orders.Count == 0 || !_orders.ContainsKey(mp)) return;
                if (wake && WakeHandler != null) _orders[mp] = new NightOrder { Behavior = TaleWorlds.CampaignSystem.Party.AiBehavior.Hold, Wake = true };
                else _orders.Remove(mp);
            }
            catch { }
        }

        private static void RememberOrder(MobileParty mp)
        {
            try
            {
                if (mp == null || _orders.ContainsKey(mp)) return;
                _orders[mp] = new NightOrder
                {
                    Behavior = mp.DefaultBehavior,
                    Settlement = mp.TargetSettlement,
                    Party = mp.TargetParty
                };
                Stage8World.NoteSleepOrder(mp);   // E8/P3 (245): tylko licznik - partia ze statkami, ktorej rozkaz przed snem mial inna droge albo port niz ten oddawany o swicie
            }
            catch { }
        }

        private static void GiveOrderBack(MobileParty mp)
        {
            try
            {
                NightOrder o;
                if (mp == null || !_orders.TryGetValue(mp, out o)) return;
                _orders.Remove(mp);
                ApplyOrder(mp, o, false);
            }
            catch { }
        }

        /// <summary>Oddaje zapamietany rozkaz (T10: wspolne dla obozu swiata i snu dluznikow; inSettlement = takze partii
        /// w osadzie - dluznik zwolniony w osadzie, gdy rozkaz zapamietano w polu).</summary>
        private static void ApplyOrder(MobileParty mp, NightOrder o, bool inSettlement)
        {
            bool pass = _gatePass;
            try
            {
                if (mp == null || o == null) return;
                if (!mp.IsActive || mp.MapEvent != null || (mp.CurrentSettlement != null && !inSettlement)) return;
                _gatePass = true;   // E7/O1 (228): nasze oddanie rozkazu - bramka SleepGate przepuszcza (takze decyzje BK z WakeHandler)
                // poprawka 174b: kontrakt surowca zwolniony w nocy - decyzja BK (WakeHandler) zamiast rozkazu; scalenie sklad8: w ApplyOrder, wiec kazda
                // droga oddania rozkazu (swit, alarm, wylacznik, T10) budzi karawane tak samo
                if (o.Wake) { var wh = WakeHandler; if (wh != null) wh(mp); return; }
                // E7/O1 (228): droga i port z rozkazu zatrzymanego bramka (wpisy z RememberOrder: Default, bez portu - jak dotad)
                var nav = o.Nav;
                bool port = o.Port;
                var st = o.Settlement; var tp = o.Party;
                // T10 poprawka recenzji: rozkaz sprzed snu (do ok. 29 h przy snie dlugu) moze byc juz niewazny - pokoj, osada przeszla na nasza
                // strone, cel juz nie wrog. Gra nie sprawdza wojny przy wejsciu w oblezenie (EncounterManager.StartSettlementEncounter), wiec
                // niewazny rozkaz nie wraca - AI decyduje od nowa
                var mf = mp.MapFaction;
                bool stWar = st != null && mf != null && st.MapFaction != null && st.MapFaction != mf && mf.IsAtWarWith(st.MapFaction);
                switch (o.Behavior)
                {
                    case TaleWorlds.CampaignSystem.Party.AiBehavior.GoToSettlement:
                        if (st != null) mp.SetMoveGoToSettlement(st, nav, port); break;
                    case TaleWorlds.CampaignSystem.Party.AiBehavior.BesiegeSettlement:
                        if (st != null && stWar) mp.SetMoveBesiegeSettlement(st, nav); break;
                    case TaleWorlds.CampaignSystem.Party.AiBehavior.RaidSettlement:
                        if (st != null && stWar) mp.SetMoveRaidSettlement(st, nav, port); break;
                    case TaleWorlds.CampaignSystem.Party.AiBehavior.DefendSettlement:
                        if (st != null && st.MapFaction == mf) mp.SetMoveDefendSettlement(st, port, nav); break;
                    case TaleWorlds.CampaignSystem.Party.AiBehavior.PatrolAroundPoint:
                        if (st != null) mp.SetMovePatrolAroundSettlement(st, nav, port);
                        else if (o.HasPoint) mp.SetMovePatrolAroundPoint(o.Point, nav);   // E7/O1: patrol wokol punktu (tylko rozkaz zatrzymany bramka)
                        break;
                    case TaleWorlds.CampaignSystem.Party.AiBehavior.EngageParty:
                        if (tp != null && tp.IsActive && Hostile(mp, tp)) mp.SetMoveEngageParty(tp, nav); break;
                    case TaleWorlds.CampaignSystem.Party.AiBehavior.EscortParty:
                        // E7/O1: eskorta do portu tylko, gdy eskortowany nadal stoi w osadzie (gra bierze jego CurrentSettlement)
                        if (tp != null && tp.IsActive) mp.SetMoveEscortParty(tp, nav, port && tp.CurrentSettlement != null); break;
                    case TaleWorlds.CampaignSystem.Party.AiBehavior.GoAroundParty:
                        if (tp != null && tp.IsActive) mp.SetMoveGoAroundParty(tp, nav); break;
                    case TaleWorlds.CampaignSystem.Party.AiBehavior.GoToPoint:
                        if (o.HasPoint) mp.SetMoveGoToPoint(o.Point, nav); break;   // E7/O1: tylko rozkaz zatrzymany bramka (zapamietany przy zasnieciu nie ma punktu - jak dotad AI)
                    default: break;   // Hold/None i reszta - niech AI zdecyduje na swiezo
                }
            }
            catch (Exception e) { AiStumble("ApplyOrder", mp, e); }   // T10 poprawka recenzji: liczone, nie polykane
            finally { _gatePass = pass; }
        }

        /// <summary>
        /// CALY SWIAT OBOZUJE. Godzina obozu (T1: CampStartHour-CampEndHour, domyslnie 21-3 od m97-oboz, wczesniej 0-6): partie lordow i karawany
        /// staja na nocleg (AI upione na godzine, wznawiane co tick nocy),
        /// z namiotem na mapie. NIE staja: scigani i uciekajacy (wrog w poblizu
        /// lub rozkaz ucieczki), armie w akcji (bitwa/oblezenie), zeglujacy,
        /// bandyci (nocni lowcy) i umarli - Inni nie znaja snu. O swicie
        /// namioty znikaja i AI budzi sie samo.
        /// </summary>
        // ---------------------------------------------------- NW O5 (noc 16.10, klucz AiCampFastScan): zagrozenia karawan w obozie nocy
        // Dotad kazda partia starej sciezki (karawany, lordowie przy wylaczonym AiNightMarchByReason) przegladala wszystkich lordow i bandy swiata (ok. 1700).
        // Teraz siatka mapy z tej samej migawki zagrozen (komorka nieco wieksza niz promien alarmu - kazdy wrog w promieniu lezy w jednej z 3 x 3 komorek wokol
        // partii, takze przy zaokragleniach float), w komorkach ten sam warunek co dotad. Wynik to "czy jest ktokolwiek", wiec kolejnosc nie ma znaczenia;
        // pozycje w tym ticku sie nie zmieniaja (petla daje tylko rozkazy). Siatka budowana co tick (promien z MCM moze sie zmienic), promien <= 0 - stara petla.
        // R9: co ThreatSampleEvery-te zapytanie liczy tez stara petla liniowa; rozny wynik = rozjazd (linia switu). Liczniki doby do linii switu (NightMarch).
        private const int ThreatSampleEvery = 64;
        private static readonly System.Collections.Generic.Dictionary<long, System.Collections.Generic.List<MobileParty>> _threatGrid =
            new System.Collections.Generic.Dictionary<long, System.Collections.Generic.List<MobileParty>>();
        private static readonly System.Collections.Generic.List<System.Collections.Generic.List<MobileParty>> _threatCells =
            new System.Collections.Generic.List<System.Collections.Generic.List<MobileParty>>();   // komorki do ponownego uzycia (bez przydzialow co godzine)
        private static int _threatCellsUsed;
        private static float _threatCell;
        private static long _thSeq;
        internal static long ThQueries, ThSamples, ThDiff, ThTicks;   // od poprzedniej linii switu (NightMarch.LogDawn zeruje)

        private static long CellKey(int cx, int cy) { return ((long)cx << 32) ^ (uint)cy; }

        private static void BuildThreatGrid(System.Collections.Generic.List<MobileParty> threats, float radius)
        {
            _threatGrid.Clear();
            for (int i = 0; i < _threatCellsUsed; i++) _threatCells[i].Clear();
            _threatCellsUsed = 0;
            _threatCell = radius * 1.01f + 0.01f;
            for (int i = 0; i < threats.Count; i++)
            {
                var t = threats[i];
                var p = t.GetPosition2D;
                long k = CellKey((int)Math.Floor(p.x / _threatCell), (int)Math.Floor(p.y / _threatCell));
                System.Collections.Generic.List<MobileParty> cell;
                if (!_threatGrid.TryGetValue(k, out cell))
                {
                    if (_threatCellsUsed < _threatCells.Count) cell = _threatCells[_threatCellsUsed];
                    else { cell = new System.Collections.Generic.List<MobileParty>(8); _threatCells.Add(cell); }
                    _threatCellsUsed++;
                    _threatGrid[k] = cell;
                }
                cell.Add(t);
            }
        }

        /// <summary>Ten sam warunek co dotad dla jednego zagrozenia: nie ta sama partia, inna frakcja, banda albo wojna, w promieniu.</summary>
        private static bool ThreatHits(MobileParty mp, IFaction mf, MobileParty t, float radius)
        {
            if (t == mp || t.MapFaction == mf) return false;
            bool hostile = t.IsBandit || (mf != null && t.MapFaction != null && mf.IsAtWarWith(t.MapFaction));
            if (!hostile) return false;
            return mp.GetPosition2D.Distance(t.GetPosition2D) <= radius;
        }

        private static bool DangerLinear(MobileParty mp, IFaction mf, System.Collections.Generic.List<MobileParty> threats, float radius)
        {
            foreach (var t in threats) if (ThreatHits(mp, mf, t, radius)) return true;
            return false;
        }

        private static bool DangerGrid(MobileParty mp, IFaction mf, float radius)
        {
            var p = mp.GetPosition2D;
            int cx = (int)Math.Floor(p.x / _threatCell), cy = (int)Math.Floor(p.y / _threatCell);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    System.Collections.Generic.List<MobileParty> cell;
                    if (!_threatGrid.TryGetValue(CellKey(cx + dx, cy + dy), out cell)) continue;
                    for (int i = 0; i < cell.Count; i++) if (ThreatHits(mp, mf, cell[i], radius)) return true;
                }
            return false;
        }

        // NW O5 (d): ShortTermBehavior bez ToString na kazda partie - tablice z tych samych slow (StartsWith "Flee" / "Engage") zbudowane raz na proces
        // z wartosci typu; wartosc spoza tablicy - stara droga (ToString)
        private static bool[] _stbFlee, _stbEngage;

        private static void StbTables()
        {
            if (_stbFlee != null) return;
            int max = 0;
            foreach (var o in Enum.GetValues(typeof(TaleWorlds.CampaignSystem.Party.AiBehavior))) max = Math.Max(max, (int)o);
            var fl = new bool[max + 1]; var en = new bool[max + 1];
            foreach (var o in Enum.GetValues(typeof(TaleWorlds.CampaignSystem.Party.AiBehavior)))
            {
                int i = (int)o; if (i < 0) continue;
                string n = o.ToString();
                fl[i] = n.StartsWith("Flee"); en[i] = n.StartsWith("Engage");
            }
            _stbEngage = en; _stbFlee = fl;
        }

        /// <summary>0 = nic, 1 = ucieczka ("Flee..."), 2 = poscig ("Engage...") - to samo, co StartsWith na ToString.</summary>
        internal static int StbKind(MobileParty mp)
        {
            var b = mp.ShortTermBehavior;
            int i = (int)b;
            StbTables();
            if (i >= 0 && i < _stbFlee.Length) return _stbFlee[i] ? 1 : _stbEngage[i] ? 2 : 0;
            string stb = b.ToString();
            return stb.StartsWith("Flee") ? 1 : stb.StartsWith("Engage") ? 2 : 0;
        }

        private static void AiNightCamp(Settings s, int h)
        {
            try
            {
                try { LogCampConfig(s); } catch { }   // poprawka recenzji: jakie godziny naprawde obowiazuja
                bool night = InCamp(h);   // T1: ticki 0..5 -> spia 0:00-6:00, o 6:00 pobudka
                if (!s.AiCampsAtNight || !night)
                {
                    _campNight = false;   // F7: tick switu - oboz swiata sie skonczyl (pierwsza rzecz galezi: bramka i straznik puszczaja od tej chwili)
                    // E7/O1 (228): swit - AI obozu i osady wlaczone (nasz termin), liczniki oddawanych rozkazow - PRZED linia i czyszczeniem _camping
                    try { DawnWake(s); } catch (Exception ex) { Log.Error("SleepGate.DawnWake", ex); }
                    bool dawnAny = _dawnAiCamp + _dawnAiTown + _dawnGated + _dawnDebtors > 0;
                    // T1: obudzenia z ostatniej godziny obozu (np. 5-6) - osobna linia, nie "AiNightCamp";
                    // poprawka recenzji: takze gdy byly same przeglady (stoper ostatniej godziny w logu)
                    if (_wokenHour > 0 || _tentDropsHour > 0 || _holdCalls > 0 || _dropCalls > 0 || dawnAny)
                        Log.Info("NightRest swit " + h + ":00: obudzonych cudza reka od poprzedniej godziny: " + _wokenHour + "." + HourCountersText() + GateText() + DawnText());
                    if (_wokenHour > 0 || _tentDropsHour > 0 || _holdCalls > 0 || _dropCalls > 0 || dawnAny) ResetHourCounters();
                    _tentPos.Clear();
                    if (_tented.Count > 0)
                    {
                        // f9-predkosc (MapSpeedPerf): zdjecia namiotow do kolejki - schodza po TentPerFrame na klatke (TentFrameWork); wylaczony klucz - wszystkie od reki
                        if (s.MapSpeedPerf)
                        {
                            _tentClear.AddRange(_tented);
                            MapSpeedProfile.TentClearQueued += _tented.Count;
                            if (_tentClear.Count > MapSpeedProfile.TentClearMax) MapSpeedProfile.TentClearMax = _tentClear.Count;
                        }
                        else foreach (var mp in _tented) Tent(mp, false);
                        _tented.Clear();
                    }
                    _tentMore = false;
                    _camping.Clear();
                    _bedPos.Clear();
                    // SWIT: kazdy uspiony lord dostaje z powrotem swoj rozkaz
                    // (T10: snu dluznikow ta galaz nie rusza - osobny slownik _debtSleep; lordowie wstrzymani w osadzie maja
                    // tylko AI wylaczone na godzine - rozkaz nietkniety, wiec nie ma czego oddawac)
                    if (_orders.Count > 0)
                    {
                        var wake = new System.Collections.Generic.List<MobileParty>(_orders.Keys);
                        foreach (var mp in wake) GiveOrderBack(mp);
                        _orders.Clear();
                    }
                    _townHold.Clear();
                    return;
                }
                _campNight = true;   // F7: tick nocy - oboz swiata trwa do ticku switu (CampHolds)

                // zagrozenia: partie lordow i bandytow (pogon nie zna pory snu) - stara sciezka T1 (karawany, bandy,
                // lordowie przy wylaczonym AiNightMarchByReason); T10 dla lordow szuka zagrozen przez lokator mapy (AlarmThreat)
                var threats = new System.Collections.Generic.List<MobileParty>();
                foreach (var mp in MobileParty.All)
                {
                    if (mp == null || !mp.IsActive) continue;
                    if (mp.IsLordParty || mp.IsBandit) threats.Add(mp);
                }
                // NW O5: siatka zagrozen z tej samej migawki (stoper sekcji zagrozen do linii switu)
                float dangerR = s.AiCampDangerRadius;
                bool grid = s.AiCampFastScan && dangerR > 0f;
                if (grid) { long tg = System.Diagnostics.Stopwatch.GetTimestamp(); BuildThreatGrid(threats, dangerR); ThTicks += System.Diagnostics.Stopwatch.GetTimestamp() - tg; }

                // T10: kto spal w chwili ticku (migawka - _camping zmienia sie w petli), tryb i liczniki godziny
                var campSet = new System.Collections.Generic.HashSet<MobileParty>(_camping);
                bool byReason = ByReason(s);
                bool debtOn = DebtOn(s);
                var tally = new NightTally();
                foreach (var mp in MobileParty.All)
                {
                    if (mp == null || !mp.IsActive || mp == MobileParty.MainParty) continue;
                    // bandyci obozuja TYLKO za przelacznikiem (Ai Bandits Camp Too,
                    // domyslnie OFF) - to wlaczenie ich hurtem polozylo gre 25.08,
                    // wiec wraca ostroznie i bez namiotow ponad limit
                    if (!mp.IsLordParty && !mp.IsCaravan && !(s.AiBanditsCampToo && mp.IsBandit)) continue;
                    AiSleep e = null;
                    if (mp.IsLordParty) _ai.TryGetValue(mp, out e);
                    // T10: lord w osadzie w godzinie obozu bez powodu nie wyjezdza (spi pod dachem - jak gracz, ktory nie rusza noca)
                    if (mp.IsLordParty && byReason && mp.CurrentSettlement != null && mp.MapEvent == null)
                    {
                        TownNight(mp, s, e, debtOn, campSet, tally);
                        continue;
                    }
                    if (mp.CurrentSettlement != null || mp.MapEvent != null || mp.BesiegerCamp != null)
                    {
                        if (e != null) Mark(e, StSkip);
                        continue;
                    }
                    if (mp.IsLordParty) _townHold.Remove(mp);   // wyjechal z osady (cudzy rozkaz) - dalej jak kazdy w polu
                    // T10: dluznik spi pod ksiega dlugu (AiDebtCamp) - oboz swiata go nie rusza
                    if (mp.IsLordParty && _debtSleep.ContainsKey(mp))
                    {
                        tally.DebtField++;
                        if (byReason) WorldClock7.MusterDebt(mp);   // E7/0 (224): czlonek albo wodz armii w polu spi snem dlugu (tylko licznik)
                        if (e != null) Mark(e, StDebt);
                        continue;
                    }
                    // T10: samotny lord i wodz armii - nocny marsz tylko z powodu (R1)
                    if (mp.IsLordParty && byReason)
                    {
                        LordNight(mp, s, e, campSet, debtOn, tally);
                        continue;
                    }

                    // ---- stara sciezka T1 (bez zmian w dzialaniu); dla lordow T10 liczy obok "na sucho", co by bylo ----
                    // nie kazda kolumna staje - czesc maszeruje przez cala noc
                    // (deterministycznie per partia i noc, zeby nie migotalo co godzine)
                    // T1 (uwaga S6): WODZ ARMII nie korzysta z pomijania - armia staje
                    // zawsze, chyba ze wrog blisko albo poscig / ucieczka (nizej)
                    // poprawka recenzji: wlasny wylacznik ArmyLeadersAlwaysCamp (wylaczony = wodz losuje jak kazdy lord)
                    bool armyLeader = s.ArmyLeadersAlwaysCamp && mp.Army != null && mp.Army.LeaderParty == mp;
                    // T10 na sucho: co powiedzialaby regula powodow - liczone PRZED skutkami starej sciezki (rozkaz spiacego jeszcze w _orders)
                    NReason dryR = NReason.None; bool dryAlarm = false, dryApplies = false;
                    if (mp.IsLordParty) { try { dryApplies = DryClassify(mp, s, e, campSet, out dryR, out dryAlarm); } catch (Exception ex) { dryApplies = false; AiStumble("DryClassify", mp, ex); } }
                    string cause = null;
                    if (!armyLeader && s.AiCampSkipPercent > 0 &&
                        (mp.Id.InternalValue + (uint)CampaignTime.Now.ToDays) % 100u
                            < (uint)Math.Max(0, Math.Min(95, s.AiCampSkipPercent))) cause = "los";
                    else if (ShipSpeed605.Afloat(mp)) cause = "morze";   // 605: takze przejscie lad-morze i tratwa (przy kluczu ShipSpeedHistoric)
                    else if (mp.Army != null && mp.Army.LeaderParty != mp) cause = "armia";   // eskorta idzie za wodzem
                    else if (Undead.Party(mp)) cause = "umarli";                                // Inni maszeruja noca
                    else
                    {
                        int sk = s.AiCampFastScan ? StbKind(mp) : -1;   // NW O5 (d): bez ToString - te same slowa
                        if (sk < 0) { string stb = mp.ShortTermBehavior.ToString(); sk = stb.StartsWith("Flee") ? 1 : stb.StartsWith("Engage") ? 2 : 0; }
                        if (sk == 1) cause = "ucieczka";                          // ucieczka i pogon
                        else if (sk == 2) cause = "poscig";
                    }
                    if (cause == null)
                    {
                        bool danger;
                        var mf = mp.MapFaction;
                        long tq = System.Diagnostics.Stopwatch.GetTimestamp();
                        if (grid)
                        {
                            // NW O5: siatka; R9 - co ThreatSampleEvery-te zapytanie takze stara petla liniowa
                            danger = DangerGrid(mp, mf, dangerR);
                            ThQueries++;
                            if (++_thSeq % ThreatSampleEvery == 0) { ThSamples++; if (DangerLinear(mp, mf, threats, dangerR) != danger) ThDiff++; }
                        }
                        else danger = DangerLinear(mp, mf, threats, dangerR);   // ten sam warunek co dotad (ThreatHits), pierwsze trafienie konczy
                        ThTicks += System.Diagnostics.Stopwatch.GetTimestamp() - tq;
                        if (danger)
                        {
                            if (_tented.Contains(mp)) { Tent(mp, false); _tented.Remove(mp); }
                            _camping.Remove(mp);
                            _bedPos.Remove(mp);
                            GiveOrderBack(mp);          // alarm w nocy - rozkaz wraca od reki
                            // E7/O1 recenzja: faza snu odnawia termin AI przed czasem (zostaje do ok. 1 h) - bez tego obudzony przez wroga (karawana przed banda)
                            // szedlby do celu z wylaczonym AI (bez oceny ucieczki); dotad termin mijal wlasnie o tej pelnej godzinie. Tylko nasz termin (<= 1.0 h).
                            if (GateOn(s)) { try { WakeOurs(mp); } catch (Exception ex) { GuardStumble("DangerWake", mp, ex); } }
                            cause = "wrog";             // wrog blisko - zwijaja sie i ida
                        }
                    }
                    if (mp.IsLordParty)
                    {
                        if (dryApplies) DryCount(mp, cause, dryR, dryAlarm, tally);
                        if (e != null) Mark(e, cause == null ? StSlept : (cause == "los" ? StOldLot : StOldOther));
                    }
                    else if (mp.IsCaravan && cause == "los") tally.CaravansLot++;
                    if (cause != null) continue;

                    RememberOrder(mp);              // po co wyszedl - zapisane przed snem
                    mp.Ai.DisableForHours(1);       // spia godzine; nocny tick odnowi
                    mp.SetMoveModeHold();
                    if (!_camping.Contains(mp)) { _camping.Add(mp); _bedPos[mp] = mp.GetPosition2D; }
                }
                // namioty wokol gracza (czesciej odswieza je OnTick - tu tylko takt godzinowy)
                RefreshNearbyTents(s);
                if (s.CampTentIcon) ReassertTents();   // konie nie wracaja na namioty

                // RAPORT NOCY: ilu spi i ilu trzeba bylo klasc z powrotem
                int lords = 0, caravans = 0, bandits = 0, armies = 0;
                foreach (var mp in _camping)
                {
                    if (mp == null) continue;
                    if (mp.IsCaravan) caravans++; else if (mp.IsBandit) bandits++; else lords++;
                    if (mp.Army != null && mp.Army.LeaderParty == mp) armies++;
                }
                Log.Info("AiNightCamp: " + h + ":00 - spi " + _camping.Count + " (lordow " + lords
                         + ", karawan " + caravans + ", band " + bandits + ", w tym wodzow armii " + armies
                         + "); obudzonych cudza reka od poprzedniej godziny: " + _wokenHour + "." + HourCountersText() + GateText());
                ResetHourCounters();   // T1: wszystkie liczniki godziny (byl sam _wokenHour)
                try { LogNightTally(h, byReason, tally); } catch (Exception e2) { Log.Error("AiNightCamp.T10", e2); }
            }
            catch (Exception e) { Log.Error("AiNightCamp", e); }
        }

        /// <summary>
        /// f9-predkosc (MapSpeedPerf): siatka pozycji lordow do AiBanditRest. Bok komorki C = 1.0625 x promien + 0.0625: kazda para z obliczonym Distance <= promien
        /// ma |dx|, |dy| <= promien x (1 + 4e-7), wiec numery komorek (Math.Floor w double) roznia sie najwyzej o 1 - przeglad 3 x 3 komorek zawiera wszystkie
        /// takie pary. W komorkach sprawdzany ten sam test co w starej petli (punkt bandy .Distance(pozycja lorda) <= promien) - siatka tylko pomija lordow, ktorzy
        /// nie moga go spelnic. Lord z NaN / nieskonczonoscia w pozycji - pominiety (Distance <= promien nigdy prawda); pozycja o numerze komorki ponad 1e8 -
        /// lista luzna, sprawdzana zawsze. Punkt bandy nieskonczony albo za daleki: -1 (decyduje stara petla).
        /// </summary>
        private sealed class BanditGrid
        {
            private readonly double _c;
            private readonly System.Collections.Generic.Dictionary<long, System.Collections.Generic.List<Vec2>> _cells =
                new System.Collections.Generic.Dictionary<long, System.Collections.Generic.List<Vec2>>();
            private readonly System.Collections.Generic.List<Vec2> _loose = new System.Collections.Generic.List<Vec2>();

            internal BanditGrid(System.Collections.Generic.List<MobileParty> lords, float r)
            {
                _c = r * 1.0625 + 0.0625;
                foreach (var t in lords)
                {
                    var p = t.GetPosition2D;
                    if (!Finite(p.x) || !Finite(p.y)) continue;
                    double fx = Math.Floor(p.x / _c), fy = Math.Floor(p.y / _c);
                    if (Math.Abs(fx) > 1e8 || Math.Abs(fy) > 1e8) { _loose.Add(p); continue; }
                    long k = Key((int)fx, (int)fy);
                    System.Collections.Generic.List<Vec2> l;
                    if (!_cells.TryGetValue(k, out l)) { l = new System.Collections.Generic.List<Vec2>(4); _cells[k] = l; }
                    l.Add(p);
                }
            }

            internal static bool Finite(float v) { return !float.IsNaN(v) && !float.IsInfinity(v); }
            private static long Key(int cx, int cy) { return ((long)cx << 32) | (uint)cy; }

            /// <summary>1 - jakis lord w promieniu, 0 - zaden, -1 - punkt bandy poza siatka (stara petla).</summary>
            internal int Any(Vec2 p, float r)
            {
                if (!Finite(p.x) || !Finite(p.y)) return -1;
                double fx = Math.Floor(p.x / _c), fy = Math.Floor(p.y / _c);
                if (Math.Abs(fx) > 1e8 || Math.Abs(fy) > 1e8) return -1;
                int cx = (int)fx, cy = (int)fy;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        System.Collections.Generic.List<Vec2> l;
                        if (!_cells.TryGetValue(Key(cx + dx, cy + dy), out l)) continue;
                        for (int i = 0; i < l.Count; i++) if (p.Distance(l[i]) <= r) return 1;
                    }
                for (int i = 0; i < _loose.Count; i++) if (p.Distance(_loose[i]) <= r) return 1;
                return 0;
            }
        }

        /// <summary>
        /// NATURY BAND (Jeff: "niektorzy poluja w dzien, inni w nocy, roznie").
        /// Kazda banda ma stala nature (z jej Id, nie zmienia sie): trzy na
        /// cztery to NOCNI lowcy - za dnia (10-16) leza w ukryciu, noca chodza;
        /// jedna na cztery to DZIENNI - poluja w sloncu, a klada sie noca
        /// (23-5). Miedzy oknami (swit, wieczor) wszyscy sa na nogach.
        /// Spoczynek = AI wstrzymane na godzine, bez namiotow (chowaja sie,
        /// nie obozuja). Pogon, ucieczka i wrogi lord w poblizu uniewazniaja
        /// drzemke. Nocnym sprzyja krotszy nocny zasieg wzroku podroznych.
        /// </summary>
        private static void AiBanditRest(Settings s, int h)
        {
            try
            {
                if (!s.BanditsRestByDay) return;
                bool dayWindow = h >= 10 && h <= 16;      // spia nocni lowcy
                bool nightWindow = InCamp(h);             // spia dzienni lowcy (T1: godziny obozu)
                if (!dayWindow && !nightWindow) return;

                var lords = new System.Collections.Generic.List<MobileParty>();
                foreach (var t in MobileParty.All)
                    if (t != null && t.IsActive && t.IsLordParty) lords.Add(t);

                // f9-predkosc (MapSpeedPerf): "czy jakis lord w promieniu" przez siatke pozycji lordow (BanditGrid) zamiast petli banda x wszyscy lordowie - ten sam
                // test Distance <= promien na tych samych parach, ta sama odpowiedz tak/nie (pozycje lordow stoja w tej petli: nikt sie nie rusza, Hold bandy nie
                // przesuwa nikogo). Co 64. zapytanie takze stara petla - roznice do linii "Predkosc mapy (f9)" (musza byc 0). Promien <= 0 / NaN - stara petla.
                float dangerR = s.AiCampDangerRadius;
                BanditGrid grid = s.MapSpeedPerf && dangerR > 0f && BanditGrid.Finite(dangerR) && lords.Count > 0 ? new BanditGrid(lords, dangerR) : null;

                foreach (var mp in MobileParty.All)
                {
                    if (mp == null || !mp.IsActive || !mp.IsBandit) continue;
                    if (mp.CurrentSettlement != null || mp.MapEvent != null) continue;
                    if (Undead.Party(mp)) continue;
                    if (HideoutVendetta.Hunting(mp)) continue;   // 570 D: banda w poscigu za skarbem (eskorta / sledzenie) nie drzemie - pogon nie zna pory
                    if (s.AiCampFastScan) { if (StbKind(mp) != 0) continue; }   // NW O5 (d): pogon nie zna pory - te same slowa bez ToString
                    else { string stb = mp.ShortTermBehavior.ToString(); if (stb.StartsWith("Flee") || stb.StartsWith("Engage")) continue; }   // pogon nie zna pory
                    bool dayHunter = mp.Id.InternalValue % 4u == 0u;   // stala natura bandy
                    if (dayWindow && dayHunter) continue;              // dzienny wlasnie poluje
                    if (nightWindow && !dayHunter) continue;           // nocny wlasnie poluje
                    bool danger = false;
                    int g = grid != null ? grid.Any(mp.GetPosition2D, dangerR) : -1;
                    if (g >= 0)
                    {
                        danger = g == 1;
                        MapSpeedProfile.GridQueries++;
                        if ((MapSpeedProfile.GridQueries & 63) == 1)
                        {
                            bool lin = false;
                            foreach (var t in lords)
                                if (mp.GetPosition2D.Distance(t.GetPosition2D) <= s.AiCampDangerRadius) { lin = true; break; }
                            MapSpeedProfile.GridSamples++;
                            if (lin != danger) MapSpeedProfile.GridDiff++;
                            danger = lin;   // w probce decyduje stara petla
                        }
                    }
                    else
                    {
                        foreach (var t in lords)
                            if (mp.GetPosition2D.Distance(t.GetPosition2D) <= s.AiCampDangerRadius) { danger = true; break; }
                    }
                    if (danger) continue;
                    mp.Ai.DisableForHours(1);
                    mp.SetMoveModeHold();
                }
            }
            catch (Exception e) { Log.Error("AiBanditRest", e); }
        }

        // ---------------------------------------------------- namiot na mapie
        // ZASADA z CLAUDE.md: licz potkniecia, nie gas funkcji. Stary _tentBroken
        // gasil namioty CALEMU swiatu po jednej wywrotce na jednej partii
        // (Jeff: "kiedys dzialalo, potem sie popsulo"). Teraz: 3 wywrotki
        // Z RZEDU wylaczaja, kazdy sukces zeruje licznik.
        private static int _tentStrikes;
        private const int TentStrikesMax = 3;
        // ile dzieci mial wizerunek gracza tuz po postawieniu namiotu - gdy
        // silnik mapy odbuduje figurke (menu, pauza, odswiezenie widoku),
        // liczba sie zmienia i namiot trzeba postawic OD NOWA (Jeff 27.08:
        // "jak jest oboz, to nie ma ikony namiotu")
        private static int _tentChildren = -1;
        private static DateTime _lastTentAssert = DateTime.MinValue;

        /// <summary>Gracz stoi obozem TERAZ - dla bitwy w obozie (CampScene). Stan niezalezny od ikony.</summary>
        internal static bool PlayerCamped;

        /// <summary>4 (namioty): wizerunek partii bez KeyNotFound. GetPartyVisual gry czyta slownik wprost ([party]) i wywraca sie,
        /// gdy partia nie ma wizerunku (dopiero powstala, zniknela, na morzu); GetVisualOfEntity robi TryGetValue (null = brak).</summary>
        private static object VisualOf(object mgr, PartyBase party)
        {
            if (mgr == null || party == null) return null;
            var safe = mgr.GetType().GetMethod("GetVisualOfEntity", BindingFlags.Public | BindingFlags.Instance);
            if (safe != null) return safe.Invoke(mgr, new object[] { party });
            var dict = mgr.GetType().GetField("_partiesAndVisuals", BindingFlags.NonPublic | BindingFlags.Instance);
            var d = dict != null ? dict.GetValue(mgr) as System.Collections.IDictionary : null;
            return d != null && d.Contains(party) ? d[party] : null;
        }

        /// <summary>f9-predkosc: stoper namiotu AI (tylko log, linia "Predkosc mapy (f9)") wokol TentCore - postawienie / zdjecie wizerunku bez zmian.</summary>
        internal static void Tent(MobileParty mp, bool on)
        {
            long tt = System.Diagnostics.Stopwatch.GetTimestamp();
            try { TentCore(mp, on); }
            finally { if (mp != null && mp != MobileParty.MainParty) MapSpeedProfile.Tent(on, System.Diagnostics.Stopwatch.GetTimestamp() - tt); }
        }

        private static void TentCore(MobileParty mp, bool on)
        {
            try
            {
                if (mp != null && mp == MobileParty.MainParty)
                {
                    PlayerCamped = on;
                    if (on) _campPos = mp.GetPosition2D;
                }
                // T1: miejsce namiotu AI - DropMovedTents zdejmuje go, gdy kolumna odjedzie
                else if (mp != null)
                {
                    if (on) _tentPos[mp] = mp.GetPosition2D; else _tentPos.Remove(mp);
                }
                var s = Settings.Current;
                if (_tentStrikes >= TentStrikesMax || mp == null || s == null || !s.CampTentIcon) return;
                var tMgr = QuartermasterLaw.FindType("SandBox.View.Map.Managers.MobilePartyVisualManager");
                var cur = tMgr != null ? tMgr.GetProperty("Current",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) : null;
                object mgr = cur != null ? cur.GetValue(null, null) : null;
                if (mgr == null) return;
                object vis = VisualOf(mgr, mp.Party);
                var pStrat = vis != null ? vis.GetType().GetProperty("StrategicEntity") : null;
                object strat = pStrat != null ? pStrat.GetValue(vis, null) : null;
                if (strat == null) return;
                var tEnt = strat.GetType();
                var removeAll = tEnt.GetMethod("RemoveAllChildren");
                if (on)
                {
                    // "map_icon_siege_camp_tent" to MULTIMESH, nie prefab - stad
                    // czerwone TEMP z Instantiate. Silnik ma na to GOTOWA metode,
                    // ktora stawia namiot Z CHORAGWIA klanu - wolamy ja wprost.
                    var mTent = vis.GetType().GetMethod("AddTentEntityForParty",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (mTent == null) { _tentStrikes = TentStrikesMax; Log.Info("Tent: brak AddTentEntityForParty - namioty wylaczone."); return; }
                    if (removeAll != null) removeAll.Invoke(strat, null);
                    mTent.Invoke(vis, new object[] { strat, mp.Party, false });
                    // figurki jezdzca i konia zyja OSOBNO od ikony - chowamy je,
                    // zeby kon nie stal na namiocie (tak samo robi oboz BK)
                    ShowAgentFigures(vis, false);
                    // odcisk palca: po tej liczbie dzieci straznik w OnTick poznaje,
                    // ze silnik odbudowal wizerunek i namiot zniknal
                    if (mp == MobileParty.MainParty)
                        _tentChildren = ChildCountOf(strat);
                }
                else
                {
                    if (mp == MobileParty.MainParty) _tentChildren = -1;
                    ShowAgentFigures(vis, true);
                    // wlasciwy reset silnika: czysci ikone i kaze odbudowac figurke
                    var mClear = vis.GetType().GetMethod("ClearVisualMemory",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (mClear != null) mClear.Invoke(vis, null);
                    else
                    {
                        if (removeAll != null) removeAll.Invoke(strat, null);
                        try { mp.Party.SetVisualAsDirty(); } catch { }
                    }
                }
                _tentStrikes = 0;   // udalo sie - licznik potkniec od zera
            }
            catch (Exception e)
            {
                _tentStrikes++;
                Log.Error("Tent (potkniecie " + _tentStrikes + "/" + TentStrikesMax + ")", e);
                if (_tentStrikes >= TentStrikesMax) Log.Info("Tent: " + TentStrikesMax + " wywrotki z rzedu - namioty wylaczone do konca sesji.");
            }
        }

        private static int ChildCountOf(object strat)
        {
            try
            {
                var p = strat.GetType().GetProperty("ChildCount");
                if (p != null) return (int)p.GetValue(strat, null);
                var m = strat.GetType().GetMethod("GetChildCount");
                if (m != null) return (int)m.Invoke(strat, null);
            }
            catch { }
            return -1;
        }

        /// <summary>
        /// STRAZNIK NAMIOTU GRACZA. Silnik mapy przy odswiezeniach widoku (menu,
        /// pauza, wczytanie) potrafi odbudowac wizerunek partii - namiot znika,
        /// wraca konik. Co pare sekund sprawdzamy odcisk palca (liczbe dzieci
        /// encji) i gdy sie nie zgadza, stawiamy namiot od nowa. To NIE jest
        /// robota co klatke (pulapka z CLAUDE.md) - raz na 5 s i tylko przy
        /// realnej zmianie.
        /// </summary>
        internal static void ReassertPlayerTent()
        {
            try
            {
                if (!PlayerCamped || _tentChildren < 0) return;
                var s = Settings.Current;
                if (s == null || !s.CampTentIcon || _tentStrikes >= TentStrikesMax) return;
                if ((DateTime.Now - _lastTentAssert).TotalSeconds < 5.0) return;
                _lastTentAssert = DateTime.Now;

                var tMgr = QuartermasterLaw.FindType("SandBox.View.Map.Managers.MobilePartyVisualManager");
                var cur = tMgr != null ? tMgr.GetProperty("Current",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) : null;
                object mgr = cur != null ? cur.GetValue(null, null) : null;
                if (mgr == null) return;
                object vis = VisualOf(mgr, MobileParty.MainParty.Party);
                var pStrat = vis != null ? vis.GetType().GetProperty("StrategicEntity") : null;
                object strat = pStrat != null ? pStrat.GetValue(vis, null) : null;
                if (strat == null) return;
                int now = ChildCountOf(strat);
                if (now == _tentChildren) return;   // namiot stoi - nic nie ruszamy
                Log.Info("Tent: silnik odbudowal wizerunek (dzieci " + _tentChildren + " -> " + now + ") - stawiam namiot od nowa.");
                Tent(MobileParty.MainParty, true);
            }
            catch { }
        }

        /// <summary>Figurki czlowieka, konia i mulow karawany - widoczne albo nie.</summary>
        private static void ShowAgentFigures(object vis, bool visible)
        {
            try
            {
                string[] props = { "HumanAgentVisuals", "MountAgentVisuals", "CaravanMountAgentVisuals" };
                foreach (var name in props)
                {
                    try
                    {
                        var p = vis.GetType().GetProperty(name);
                        object av = p != null ? p.GetValue(vis, null) : null;
                        if (av == null) continue;
                        var mGet = av.GetType().GetMethod("GetEntity");
                        object ent = mGet != null ? mGet.Invoke(av, null) : null;
                        if (ent == null) continue;
                        var mVis = ent.GetType().GetMethod("SetVisibilityExcludeParents");
                        if (mVis != null) mVis.Invoke(ent, new object[] { visible });
                    }
                    catch { }
                }
            }
            catch { }
        }

        /// <summary>Silnik potrafi przywrocic figurki w nocy - obozujacym chowamy je co godzine.</summary>
        private static void ReassertTents()
        {
            try
            {
                var tMgr = QuartermasterLaw.FindType("SandBox.View.Map.Managers.MobilePartyVisualManager");
                var cur = tMgr != null ? tMgr.GetProperty("Current",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) : null;
                object mgr = cur != null ? cur.GetValue(null, null) : null;
                if (mgr == null) return;


                foreach (var mp in _tented)
                {
                    try
                    {
                        if (mp == null || !mp.IsActive) continue;
                        object vis = VisualOf(mgr, mp.Party);
                        if (vis != null) ShowAgentFigures(vis, false);
                    }
                    catch { }
                }
            }
            catch { }
        }

        /// <summary>Swit ksiegi gracza. MUSZTRA-j: na kazdej sciezce (sluzba ROT -> 0, przespana baza -> dlug bez zmian, dlug +1) na koncu dlug o swicie
        /// = dlug po rozliczeniu (jak SettleAi: e.DawnDebt = e.Debt) - od tego switu do nastepnego musztra czyta DawnDebt.</summary>
        private static void SettleNight(Settings s)
        {
            try { SettleNightCore(s); }
            finally { DawnDebt = Debt; }
        }

        private static void SettleNightCore(Settings s)
        {
            // splata calego dlugu idzie OD REKI (CreditRest, prog NeededHours);
            // swit zamyka dobe: kto nie przespal nawet BAZY, temu rosnie dlug.
            // KTO WLASNIE SPI (_sleeping), ten dlugu nie dostaje - dospi po swicie.
            // Przespana baza przy niesplaconych odsetkach: dlug STOI w miejscu.
            float baza = Math.Max(1f, s.SleepHoursNeeded);
            float sleptH = _restTonight;
            bool sleptBase = _sleeping || FullNight(_restTonight, baza);   // 315c: zapas pelnej nocy
            bool paidInFull = _credited;
            // noc 15/16.10 (PlayerSleepGuard): sen w menu przez swit - licznik snu w menu od poprzedniego ciecia (pasek: "prawda o tym snie") przed
            // zerowaniem doby; od tej chwili sen w menu liczy sie do nowej doby (LeaveSleep odejmuje _menuDawnCut - stara doba nie idzie drugi raz)
            bool guard = _sleeping && s.PlayerSleepGuard;
            float menuNow = _menuBase + _menuRest - _menuDawnCut;
            bool notice = s.NightMarchNotice;
            _restTonight = 0f;
            _credited = false;
            _dawnDeferredUp = 0;
            if (_sleeping) _menuDawns++;   // poprawka recenzji 3: swity w tym snie - do linii pobudki ("przez swit"), takze przy wylaczonym kluczu
            if (guard) _menuDawnCut = _menuBase + _menuRest;
            if (RotEnlisted()) { Debt = 0; _dawnOwed = 0f; return; }   // w sluzbie spisz, kiedy kaza

            if (guard)
            {
                // kto spi, ten dlugu teraz nie dostaje (Jeff 31.08 "dospi po swicie") - ale brak do bazy czeka na pobudke (SettleDeferred): wstal przed
                // dospaniem = noc nieprzespana. Polozenie sie o 5:50 po calonocnym marszu nie kasuje juz kary
                float slept = Math.Max(sleptH, menuNow);
                if (_dawnOwed > 0f)
                {
                    // drugi swit w tym samym snie (dlug 2-3: sen do 40 h zegara): brak sprzed poprzedniego switu rozliczony teraz
                    float owed = _dawnOwed, had = slept;
                    int before = Debt;
                    _dawnOwed = 0f;
                    // poprawka recenzji 4: zapas 0.01 h na blad zaokraglenia float (rowne godziny nie daja falszywego +1); decyzja jawnie w linii (NO-7)
                    bool covered = slept + 0.01f >= owed;
                    if (covered) slept = Math.Max(0f, slept - owed);
                    else { Debt = Math.Min(3, Debt + 1); _dawnDeferredUp = Debt - before; }
                    Log.Info("Nocleg: swit we snie - dlug odlozony: po swicie " + F2(had) + " h z brakujacych " + F2(owed)
                             + " h (brak pokryty " + (covered ? "tak" : "nie") + ") -> dlug " + before + " -> " + Debt + " (brak z poprzedniego switu w tym samym snie).");
                }
                _dawnOwed = FullNight(slept, baza) ? 0f : baza - NightFullSlackH - slept;   // 315c: brak do bazy z zapasem
                if (_dawnOwed > 0f && notice)
                {
                    string they = PartyWords.NoTroops ? "you" : "they";   // m110-sam: bez wojska zdanie do gracza
                    MsgLog("Dawn finds " + PartyWords.Men() + " still abed - " + they + " need " + F1(_dawnOwed) + "h more sleep before " + they
                           + " rise, or last night counts as sleepless.", Colors.White);
                }
            }

            if (sleptBase)
            {
                // zegarek dla spiacych BEZ menu (postoj noca): ile nocy przespane.
                // CZAPKA DO POTRZEBY (Jeff 31.08: "pracuje w miescie, a on mysli
                // ze spalem 18h") - caly dzien w osadzie naliczal sie jak sen;
                // czlowiek spi ile trzeba (baza+odsetki), reszta doby to zycie
                // i praca, nie drzemka. Dlug i splata licza sie jak dotad.
                if (!_sleeping && sleptH >= 1f)
                {
                    float shown = Math.Min(sleptH, BaseHours());
                    // noc 15/16.10 (NightMarchNotice): marsz noca przy przespanej bazie - powiedziane wprost, dlaczego dlugu nie ma (zasada Jeffa 30.08:
                    // sen o kazdej porze, dzien slabiej - odpoczynek w osadzie za dnia pokrywa noc w marszu)
                    // poprawka recenzji 8: liczba w kulturze niezmiennej (kropka) - komunikat jest tez w logu
                    // m110-sam: bez wojska (sam albo sami towarzysze) - "you" zamiast kolumny i ludzi
                    if (notice && _marchHoursDay > 0)
                        MsgLog(PartyWords.Pick("The column marched ", "You travelled ", "You and your companions travelled ") + _marchHoursDay + "h through the night, but "
                               + (PartyWords.NoTroops ? "" : "the men ") + "rested " + shown.ToString("0.#", CultureInfo.InvariantCulture)
                               + "h today - no sleep debt.", Colors.White);
                    else
                        MsgLog("The night gave " + PartyWords.Men() + " about " + shown.ToString("0.#", CultureInfo.InvariantCulture) + "h of sleep.", Colors.White);
                }
                if (Debt > 0 && !paidInFull)
                    MsgLog(PartyWords.MenCap() + " slept, but not a full night - the weariness lingers until a night of "
                        + (int)Math.Ceiling(BaseHours()) + " hours' sleep." + DrillNote(s), Colors.Yellow);   // 315c: bez dosypiania - jedna pelna noc
                return;
            }

            Debt = Math.Min(3, Debt + 1);
            // noc 15/16.10 (NightMarchNotice): ile bylo odpoczynku tej doby wobec bazy - kara z liczbami
            string rested = notice ? " Rested " + F1(sleptH) + "h of the " + F1(baza) + "h needed." : "";
            // m110-sam: bez wojska (sam albo sami towarzysze) - kara ta sama, zdanie do gracza; DrillNote sam pomija musztre
            if (Debt == 1)
                MsgLog(PartyWords.Pick("The men marched through the night.", "You went without sleep last night.", "You and your companions went without sleep last night.")
                    + " One sleepless night - speed -" + SpdPenalty[1] + "%, morale -"
                    + MorPenalty[1] + "%; one full night's sleep (" + (int)Math.Ceiling(BaseHours()) + " hours) sets it right." + rested + DrillNote(s), Colors.Yellow);
            else if (Debt == 2)
                MsgLog("Second night without sleep - " + PartyWords.Pick("the column staggers", "you stagger on, half asleep", "you and your companions stagger on")
                    + " (speed -" + SpdPenalty[2] + "%, morale -"
                    + MorPenalty[2] + "%). One full night's sleep (" + (int)Math.Ceiling(BaseHours()) + " hours) sets it right." + rested + DrillNote(s), Colors.Red);
            else
            {
                MsgLog("Third sleepless night - " + PartyWords.Pick("the company collapses where it stands", "you collapse where you stand",
                        "you and your companions collapse where you stand") + " (speed -" + SpdPenalty[3]
                    + "%, morale -" + MorPenalty[3] + "%). " + (PartyWords.NoTroops ? "You" : "They") + " need a full night's sleep (" + (int)Math.Ceiling(BaseHours())
                    + " hours)." + rested + DrillNote(s), Colors.Red);
                // wojsko ZASYPIA: kolumna staje w miejscu (raz, przy zapasci -
                // jesli gracz mimo to pogna dalej, powlecze sie na 10% predkosci)
                try
                {
                    var mp = MobileParty.MainParty;
                    if (mp != null && mp.CurrentSettlement == null && mp.MapEvent == null
                        && !SettlementOrder331.Beats(mp, "zapasc po trzeciej nocy bez snu"))   // 331: do osady w zasiegu - dowlecze sie i spi w osadzie
                        mp.SetMoveModeHold();
                }
                catch { }
            }
        }

        private static void Msg(string t, Color c)
        {
            try { PlayerNews.Show(new InformationMessage(t, c)); } catch { }
        }

        private static string F2(float v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }

        /// <summary>Noc 15/16.10: komunikat switu gracza takze w logu (Log.Player / sam komunikat nie trafia do pliku) - tresc idzie tez do linii
        /// "gracz o swicie" (_lastDawnMsg). Linia logu zawsze (diagnostyka); nie rzuca wyjatku.</summary>
        private static void MsgLog(string t, Color c)
        {
            Msg(t, c);
            try
            {
                _lastDawnMsg = _lastDawnMsg == null ? t : _lastDawnMsg + " / " + t;
                Log.Info("NocnyMarsz: gracz - komunikat switu: " + t);
            }
            catch { }
        }

        /// <summary>Noc 15/16.10 (PlayerSleepGuard): id biezacego menu gry (null = mapa bez menu, "?" = blad odczytu - wtedy straznik nic nie robi).</summary>
        private static string MenuIdNow()
        {
            try
            {
                var c = Campaign.Current;
                var mc = c != null ? c.CurrentMenuContext : null;
                var gm = mc != null ? mc.GameMenu : null;
                return gm != null ? gm.StringId : null;
            }
            catch { return "?"; }
        }

        /// <summary>
        /// Noc 15/16.10 (PlayerSleepGuard): koniec snu w menu, ktory przerwalo spotkanie (atak - gra przelacza menu snu na "encounter") albo inne menu.
        /// Dotad _sleeping zdejmowal tylko LeaveSleep (pasek albo "Rouse the men early"), wiec kazdy kolejny swit mowil "sen w menu tak" bez kary
        /// (log 10-56-30, 11:47-12:01: 6 switow, odpoczynek 0.0-18.6 h), pytanie o nocleg bylo zablokowane, a doczepieni lordowie "spali z graczem".
        /// Same pola: sen z menu do doby (jak LeaveSleep, bez starej doby po swicie), flaga zdjeta, odlozony dlug rozliczony. BEZ wywolan GameMenu
        /// (pulapka CLAUDE.md - menu juz zmienila gra) i bez ruszania namiotu (zwinie go ruch - straznik w OnTick).
        /// </summary>
        private static void EndSleepQuiet(Settings s, string why)
        {
            try
            {
                float menuH = _menuBase + _menuRest - _menuDawnCut;
                _restTonight = Math.Max(_restTonight, menuH);
                _sleeping = false;
                _sleepCutDay++;
                string d = SettleDeferred(s, "sen przerwany");
                // poprawka recenzji 1: splata calym snem jak przy pobudce (przerwany sen ma zwykle niepelny pasek - wtedy nic)
                if (CreditWholeSleep(s)) d += "; splata calym snem";
                float clockH = 0f;
                try { clockH = (float)(CampaignTime.Now - _sleepStart).ToHours; } catch { }
                Log.Info("Nocleg: sen w menu przerwany poza menu snu (menu '" + why + "') - koniec snu: w menu " + F1(_menuRest) + " h (zegara " + F1(clockH)
                         + " h), odpoczynek doby " + F1(_restTonight) + " h, dlug " + Debt + d + ".");
                try
                {
                    Log.Info("Sen do switu (315a): koniec snu o " + Hm(CampaignTime.Now.CurrentHourInDay) + " (od " + Hm(_sleepStart.CurrentHourInDay) + ", zegara " + F1(clockH)
                             + " h, w menu " + F1(_menuRest) + " h) | powod: przerwany (menu '" + why + "')"
                             + (_dawnHoldH >= 0 ? " | czekanie do switu " + PlayerDawn + ":00 przerwane" : " | bez czekania do switu") + ".");
                }
                catch { }
                _dawnHoldH = -1; _wakeWhy = null;
                InnDrink.OnWake(_menuRest, false, "sen przerwany");   // m98-plotki (recenzja technika): odsypianie kufli z paska tego snu (wlasny try)
                TownInns.OnInterrupted(_menuRest, why);   // KA: sen w karczmie przerwany - premia tylko po przespanej bazie (wlasny try)
                _menuNeeded = -1f; _menuDawns = 0;
            }
            catch (Exception e) { _sleeping = false; Log.Error("NightRest.EndSleepQuiet", e); }
        }

        /// <summary>
        /// Noc 15/16.10 (PlayerSleepGuard, poprawka recenzji 1): splata dlugu CALYM snem w menu - "pasek jest prawda o tym snie" (Jeff 27.08). Ciecie switu
        /// (_menuDawnCut) przypisuje godziny snu do dob (stara / nowa - odpoczynek doby bez zmian), a splata liczy caly pasek: doba ksiegi daje najwyzej
        /// 18.4 h (10 tikow nocnych x 1.0 + 14 x 0.6), a dlug 1/2/3 wymaga 9/15/21 h - bez tego dlug 3 nie dalby sie odespac nigdy (bezpiecznik snu
        /// do 39.8 h zegara jest wlasnie po to), a pelny pasek po snie przez swit konczyl sie "Old weariness lingers". Warunki: pelny pasek (sen w menu
        /// od polozenia sie >= cel z SleepInit, zapas 0.01 h), dlug w tym snie nie urosl (brak po swicie - cel paska nieaktualny), splaty w tej dobie
        /// jeszcze nie bylo. Klucz wylaczony - jak dotad (wtedy LeaveSleep wpisuje caly sen do doby i splaca CreditRest). Zwraca, czy splacil.
        /// </summary>
        private static bool CreditWholeSleep(Settings s)
        {
            try
            {
                if (s == null || !s.PlayerSleepGuard || _credited || Debt <= 0 || _menuNeeded <= 0f) return false;
                float whole = _menuBase + _menuRest;
                if (!FullNight(whole, _menuNeeded) || Debt > _menuDebt0) return false;   // 315c: baza z zapasem
                int before = Debt;
                Debt = 0; _credited = true;
                // m110-sam: jak CreditRest - bez wojska "you" i bez zdania o musztrze
                Msg("The debt is paid in full - " + PartyWords.Men() + " wake fresh again."
                    + (!PartyWords.NoTroops && DawnDebt > 0 && s.DrillLaw ? " Drill resumes at the next dawn." : ""), Colors.Green);
                Log.Info("Nocleg: splata dlugu calym snem w menu - pasek " + F2(whole) + " h z " + F2(_menuNeeded) + " h (przez swit "
                         + (_menuDawns > 0 ? "tak, switow " + _menuDawns : "nie") + "), odpoczynek doby " + F2(_restTonight) + " h, dlug " + before + " -> 0.");
                return true;
            }
            catch (Exception e) { Log.Error("NightRest.CreditWholeSleep", e); return false; }
        }

        /// <summary>
        /// Noc 15/16.10 (PlayerSleepGuard): rozliczenie dlugu odlozonego przez swit (sen w menu, ktory przeszedl przez swit z odpoczynkiem ponizej bazy).
        /// Po swicie dospane (odpoczynek nowej doby po pobudce) >= brakujace godziny - dlugu nie ma, a te godziny ida na stara noc (z nowej doby schodza:
        /// jedna godzina snu nie liczy sie do dwoch dob); mniej - noc liczy sie jako nieprzespana (dlug +1, maks. 3; dlug o swicie dla musztry tez).
        /// Zawsze zeruje brak i ciecie switu. Zwraca kawalek linii logu ("" = nie bylo czego rozliczac).
        /// </summary>
        private static string SettleDeferred(Settings s, string how)
        {
            float owed = _dawnOwed;
            _dawnOwed = 0f; _menuDawnCut = 0f;
            if (owed <= 0f || s == null || !s.PlayerSleepGuard) return "";
            float after = _restTonight;
            int before = Debt;
            bool enlisted = RotEnlisted();   // w sluzbie ROT dlugu nie liczymy (jak swit)
            // poprawka recenzji 4: zapas 0.01 h na blad zaokraglenia float; decyzja jawnie w linii (NO-7 sprawdza ja, nie liczby po zaokragleniu)
            bool covered = after + 0.01f >= owed;
            if (!enlisted && covered) _restTonight = Math.Max(0f, after - owed);
            else if (!enlisted)
            {
                Debt = Math.Min(3, Debt + 1);
                DawnDebt = Math.Max(DawnDebt, Debt);
                // poprawka recenzji 7: sen przerwany atakiem / innym menu - gracz nie budzil ludzi sam
                // m110-sam: bez wojska (sam albo sami towarzysze) - zdanie o graczu, nie o ludziach
                string who = how == "sen przerwany"
                    ? PartyWords.Pick("The camp was roused before the men had slept their fill", "You were woken before you had slept your fill",
                        "You and your companions were roused before you had slept your fill")
                    : PartyWords.Pick("You roused the men before they had slept their fill", "You rose before you had slept your fill",
                        "You and your companions rose before you had slept your fill");
                Msg(who + " - last night counts as sleepless (speed -" + SpdPenalty[Debt] + "%, morale -" + MorPenalty[Debt] + "%).", Colors.Yellow);
            }
            string t = "dlug odlozony: po swicie " + F2(after) + " h z brakujacych " + F2(owed) + " h (brak pokryty " + (covered ? "tak" : "nie") + ") -> dlug "
                       + before + " -> " + Debt + (enlisted ? " (w sluzbie ROT)" : "");
            Log.Info("Nocleg: " + how + " po swicie - " + t + ".");
            return "; " + t;
        }

        // ------------------------------------------------------------ kary
        // T10 (R2, ta sama kara co gracz): dlug partii AI z ksiegi snu AI (slownik _aiPenalty, tylko dlug > 0).
        // Predkosc liczona ROWNOLEGLE (CampaignTickCacheDataStore.RealTick -> TWParallel) - slownik nigdy nie jest
        // zmieniany po publikacji: ksiega buduje NOWY obiekt w ticku godzinowym (watek glowny) i podmienia referencje.
        private static int DebtFor(MobileParty mobileParty)
        {
            if (mobileParty == MobileParty.MainParty) return Debt;
            var pen = _aiPenalty;
            int d;
            return pen != null && pen.Count > 0 && pen.TryGetValue(mobileParty, out d) ? d : 0;
        }

        /// <summary>
        /// grupa11 - JEDNO ZRODLO PRAWDY "KTO SPAL": dlug snu partii, ktory naprawde dziala - ten sam, ktory zabiera predkosc i morale
        /// (SpeedPostfix, MoralePostfix): gracz - jego ksiega (Debt), kazda inna partia lorda - ksiega snu AI T10 (R2), takze lordowie
        /// doczepieni do armii gracza (ida z nim noca, wiec ich ksiega liczy te same nieprzespane noce). 0 przy wylaczonym NightRestEnabled,
        /// przy wylaczonym AiSleepDebt / obozie swiata i w DLL na sucho (wtedy AI dlugu nie ma). MUSZTRA-j: kare musztry liczy juz dlug o swicie
        /// (DawnDebtOf ponizej); stad musztra bierze tylko dlug biezacy do linii (kontrola). Czyta podmieniany w calosci slownik kar - bezpieczne z kazdego watku.
        /// </summary>
        internal static int DebtOf(MobileParty mp)
        {
            if (mp == null) return 0;
            var s = Settings.Current;
            if (s == null || !s.NightRestEnabled) return 0;   // przelacznik glowny wylaczony = kary nie dzialaja, dlugu nie ma (jak SpeedPostfix)
            return DebtFor(mp);
        }

        /// <summary>
        /// MUSZTRA-j - dlug snu partii O OSTATNIM SWICIE (decyzja Jeffa 09.10 07:10 pkt 2: "noc bez snu = nastepny dzien bez cwiczen", od switu do switu,
        /// niezaleznie od godziny ticku treningu; gracz i AI tak samo). Czyta TYLKO musztra (Drill.SleepDebt). Gracz - DawnDebt (koniec SettleNight),
        /// kazda inna partia lorda - ksiega snu AI T10 (AiSleep.DawnDebt, ustawiany w SettleAi). Ta sama ksiega i ten sam dlug co DebtOf (predkosc i morale),
        /// rozni sie tylko chwila odczytu: splata w ciagu dnia zdejmuje kare marszu od reki, a dzien cwiczen jest juz stracony. 0 w tych samych warunkach
        /// co DebtOf: wylaczony NightRestEnabled, ksiega AI bez czynnego dlugu (AiDebtLive), a takze w chwili miedzy wlaczeniem dlugu AI w MCM a pierwszym
        /// tickiem ksiegi (_debtWasOn == false - slownik kar jest wtedy jeszcze pusty, ResetDebts zeruje DawnDebt dopiero w tym ticku).
        /// UWAGA: czyta slownik ksiegi _ai (zmieniany w ticku godzinowym) - TYLKO z watku glownego (tick treningu partii jest na glownym). Nie wolac
        /// z predkosci (liczona rownolegle) - ta czyta podmieniany w calosci slownik kar (DebtFor).
        /// </summary>
        internal static int DawnDebtOf(MobileParty mp)
        {
            if (mp == null) return 0;
            var s = Settings.Current;
            if (s == null || !s.NightRestEnabled) return 0;
            if (mp == MobileParty.MainParty) return DawnDebt;
            if (!AiDebtLive(s) || _debtWasOn == false) return 0;
            AiSleep e;
            return _ai.TryGetValue(mp, out e) && e != null ? e.DawnDebt : 0;
        }

        /// <summary>
        /// E4 bledy (11.10): partia PO POZYCJI (__0), nie po nazwie - nadpisania w modach nazywaja ja roznie (NavalDLCPartyMoraleModel: "party"),
        /// a Harmony przy nazwie bez pary rzucal "Parameter mobileParty not found" i model zostawal bez latki (jak MarchPace / TerrainEase).
        /// PatchModels wpina tylko metody z MobileParty na pozycji 0, wiec __0 to zawsze partia.
        /// </summary>
        internal static void SpeedPostfix(MobileParty __0, ref ExplainedNumber __result)
        {
            SpeedCore(__0, ref __result);
            // 501 (Litter501.cs): nosze gracza - na KONCU (po premii / karach snu, karczmy, kufli, marszu forsownym), procent wyniku, raz na lancuch;
            // niezalezne od NightRestEnabled (wlasny klucz LitterEnabled); bez noszy - jedno porownanie flagi
            Litter501.Speed(__0, ref __result);
        }

        private static void SpeedCore(MobileParty __0, ref ExplainedNumber __result)
        {
            try
            {
                var mobileParty = __0;
                var s = Settings.Current;
                if (s == null || !s.NightRestEnabled || mobileParty == null) return;
                // R3-08c (ForcedMarch.cs): marsz forsowny gracza +% od wyniku, raz na lancuch - PRZED kara dlugu (kara liczy sie od predkosci z premia)
                if (mobileParty == MobileParty.MainParty && ForcedMarch.Active && SpeedDepth.OutermostFinal) ForcedMarch.SpeedBonus(ref __result);
                // m98-plotki (DrinkDrunkHangover): gracz pijany albo skacowany - kara od wyniku, raz na lancuch modeli (niezaleznie od dlugu snu); bez stanu - nic
                if (mobileParty == MobileParty.MainParty && SpeedDepth.OutermostFinal) InnDrink.SpeedPenalty(ref __result, DryBuild);
                int d = DebtFor(mobileParty);
                if (d < 1)
                {
                    // KA (karczmy): wyspany w lozku gracz bez dlugu snu - premia do zmierzchu (TownInns.SpeedBonus; raz na lancuch modeli, jak kara)
                    // m98-plotki (recenzja gra, wazne): pijany albo skacowany - premii lozka nie ma (InnDrink.SpoilsRest; kac jej nie znosi do zera)
                    if (mobileParty == MobileParty.MainParty && SpeedDepth.OutermostFinal && !InnDrink.SpoilsRest) TownInns.SpeedBonus(ref __result);
                    return;
                }
                if (!SpeedDepth.OutermostFinal) return;          // lancuch modeli (ROT->RB->vanilla): kara tylko raz
                // 605 (ShipSpeedHistoric + SleepAtSeaFree): na wodzie zaloga spi na wachty - bez kary predkosci Sleepless nights (dlug z ladu splaca sie snem na pokladzie)
                if (ShipSpeed605.NoSleeplessAtSea(s, mobileParty)) return;
                // 593 (NoSleepPenaltyWhenFleeing): lord AI uciekajacy przed wrogiem (tylko w trakcie ucieczki, bez bocznego kroku 592 (3)) - bez kary predkosci, dlug zostaje;
                // gracz zawsze z kara. Odczyt zbioru podmienianego w calosci w watku glownym (FleeFreeFrame).
                if (mobileParty != MobileParty.MainParty && s.NoSleepPenaltyWhenFleeing && FleeFree(mobileParty)) return;
                // kara od WYNIKU (po suficie kolumny MarchPace - nasz postfix
                // biegnie ostatni), nie od bazy: -25% ma byc widoczne takze
                // w wolnej, objuczonej kolumnie. Vanillowy LimitMin(1) trzyma.
                // T10 (uwaga krytyki 5): Add() doklada do BAZY, ktora gra mnozy potem przez (1 + suma wspolczynnikow) -
                // wpis "-cut" zdejmowal cut x (1 + suma), np. -28.5% zamiast -25% przy +14%. Dzielimy jak MarchPace,
                // wiec kara jest dokladnie z tablicy (gracz i AI).
                // poprawka recenzji: DLL na sucho (T10_DRY) zostawia stary wzor - P0 porownuje sie z baza T1 bez innej kary gracza
                float cut = __result.ResultNumber * SpdPenalty[Math.Min(3, d)] / 100f;
                float f = DryBuild ? 1f : 1f + __result.SumOfFactors;
                if (cut > 0f) __result.Add(f > 0.01f ? -cut / f : -cut, _txtSleepless);
            }
            catch { }
        }

        /// <summary>E4 bledy (11.10): partia po pozycji (__0) - jak SpeedPostfix.</summary>
        internal static void MoralePostfix(MobileParty __0, ref ExplainedNumber __result)
        {
            try
            {
                var mobileParty = __0;
                var s = Settings.Current;
                if (s == null || !s.NightRestEnabled || mobileParty == null) return;
                // m98-plotki (DrinkDrunkHangover): kac gracza - kara morale (czynnik), raz na lancuch modeli; bez kaca - nic
                if (mobileParty == MobileParty.MainParty && SpeedDepth.OutermostMorale) InnDrink.MoralePenalty(ref __result, DryBuild);
                int d = DebtFor(mobileParty);
                if (d < 1)
                {
                    // KA (karczmy): premia morale wyspanego w lozku gracza bez dlugu snu (TownInns.MoraleBonus; raz na lancuch modeli)
                    if (mobileParty == MobileParty.MainParty && SpeedDepth.OutermostMorale && !InnDrink.SpoilsRest) TownInns.MoraleBonus(ref __result);   // m98-plotki: jak predkosc
                    return;
                }
                if (!SpeedDepth.OutermostMorale) return;         // lancuch modeli morale: kara tylko raz
                // procentowo ("morale spada o 95%"), nie punktowo - przy zapasci
                // z bazowego ~50 zostaje ~2-3, ponizej progu dezercji: spiacego
                // wojska pilnowac trzeba jak ognia
                // T10: wspolczynnik razy (1 + suma wspolczynnikow) - kara rowno z tablicy takze przy innych mnoznikach (jak Rations)
                float f = DryBuild ? 1f : 1f + __result.SumOfFactors;   // na sucho stary wzor (jak wyzej)
                float pct = MorPenalty[Math.Min(3, d)] / 100f;
                __result.AddFactor(f > 0.01f ? -pct * f : -pct, _txtSleepless);
            }
            catch { }
        }

        /// <summary>
        /// E4 bledy (11.10): postfiksy dla modeli, ktore nazywaja partie inaczej niz "mobileParty" (dzis: morale NavalDLC) - dawna latka po nazwie
        /// ich nie obejmowala. Wylacznik NightRestEveryModel (czytany przy kazdym wywolaniu, bo MCM wchodzi dopiero przy starcie kampanii):
        /// wylaczony = te modele wpiete, ale bez kary, jak przed poprawka. Kara dalej raz na partie (SpeedDepth - licznik na wszystkich modelach).
        /// </summary>
        internal static void SpeedPostfixOtherName(MobileParty __0, ref ExplainedNumber __result)
        {
            var s = Settings.Current;
            if (s == null || !s.NightRestEveryModel) return;
            SpeedPostfix(__0, ref __result);
        }

        internal static void MoralePostfixOtherName(MobileParty __0, ref ExplainedNumber __result)
        {
            var s = Settings.Current;
            if (s == null || !s.NightRestEveryModel) return;
            MoralePostfix(__0, ref __result);
        }

        private static readonly TextObject _txtSleepless = new TextObject("{=!}Sleepless nights");

        // ------------------------------------------------------------ klawisz O
        private static bool _keyDown;
        private static bool _askOpen;

        private static Vec2 _campPos;

        /// <summary>f9-predkosc: stoper haka klatki (TickEvent i klatka MapScreen; tylko log) wokol OnTickCore - dzialanie bez zmian.</summary>
        internal static void OnTick(float dt)
        {
            long th = System.Diagnostics.Stopwatch.GetTimestamp();
            try { OnTickCore(dt); }
            finally { MapSpeedProfile.Hook(MapSpeedProfile.HNight, System.Diagnostics.Stopwatch.GetTimestamp() - th); }
        }

        private static void OnTickCore(float dt)
        {
            try
            {
                var s = Settings.Current;
                if (s == null) return;
                DecisionCardFrame619(s);   // 619b: karta decyzji (Night Falls / panel O) - pauza mapy, odlozone pytanie zmierzchu z ticku godzinowego
                if (Campaign.Current != null) MasterSwitch(s);   // T10 poprawka recenzji: NightRestEnabled wylaczony w trakcie gry
                // grupa11-p: ksiega snu AI z zapisu od pierwszej klatki po wczytaniu (kary AI od reki, jak dlug gracza) - raz, potem _aiPending == null
                if (Campaign.Current != null) AiImportNow(s);
                // m103-drobne (RaidCountsAsWork): klatka z rabunkiem druzyny gracza - chwila do ksiegi snu (rabunek skonczony w srodku godziny i tak czyni ja godzina pracy)
                // 577 (Raid Night Halt): postoj nocny przy rabunku - PRZED odczytem rabunku (rabunek stojacy na noc nie jest praca tej klatki)
                RaidHaltFrame(s);
                FleeFreeFrame(s);     // 593: zbior lordow AI bez kary snu w ucieczce (migawka dla watkow predkosci)
                RaidHaltAiFrame(s);   // 578: wylacznik postoju AI, gracz w cudzej armii, koniec wioski pobocznej w postoju
                if (s.RaidCountsAsWork && Campaign.Current != null) { bool sideR; if (PlayerRaidingNow(out sideR)) { _lastRaidAt = CampaignTime.Now.ToHours; _lastRaidSide = sideR; } }

                // straznik co klatke: namiot nie jezdzi po mapie - gracz ruszyl,
                // wizerunek schodzi od reki (tick godzinowy bywal o godzine za pozno)
                if (PlayerCamped && Campaign.Current != null && MobileParty.MainParty != null
                    && MobileParty.MainParty.GetPosition2D.Distance(_campPos) > 0.25f)
                {
                    Tent(MobileParty.MainParty, false);
                    PlayerCamped = false;
                }

                // namiot gracza wraca, gdy silnik odbuduje wizerunek (raz na 5 s)
                if (PlayerCamped && Campaign.Current != null) ReassertPlayerTent();

                // mijane obozy dostaja namiot OD RAZU (refresh co ~2 s realne),
                // nie dopiero na godzinnym ticku kampanii
                if (s.AiCampsAtNight && s.CampTentIcon && Campaign.Current != null && _camping.Count > 0
                    && (DateTime.Now - _lastTentRefresh).TotalSeconds > 2.0)
                {
                    _lastTentRefresh = DateTime.Now;
                    int hh = CampaignTime.Now.GetHourOfDay;
                    if (InCamp(hh)) RefreshNearbyTents(s);
                }

                // T1: straznik snu co 0.1 h GRY (byl co ~1 s realna): cudze rozkazy
                // i przesuniecia wracaja na Hold; ujemna roznica = wczytanie - od reki
                if (s.AiCampsAtNight && Campaign.Current != null && _camping.Count > 0
                    && GuardDue(ref _lastHoldSweep, ref _holdDhMax))
                {
                    int hs = CampaignTime.Now.GetHourOfDay;
                    // F7: przy SleepersHoldOrders straznik pilnuje do ticku switu (ten sam tick budzi i oddaje rozkazy), nie do godziny zegara
                    if (CampHolds(s, hs)) HoldSleepers();
                }

                // E7/O1 (228): faza snu lordow wstrzymanych w osadzie (_townHold, tylko godziny obozu - swit czysci) - AI odnawiane przed terminem co 0.1 h GRY
                if (_townHold.Count > 0 && Campaign.Current != null && GateOn(s) && s.AiCampsAtNight && ByReason(s) && GuardDue(ref _lastTownSweep, ref _townDhMax))
                    KeepTownAsleep();

                // T1: namioty z kolumn, ktore ruszyly, schodza co 0.1 h GRY
                if (s.AiCampsAtNight && s.CampTentIcon && Campaign.Current != null && _tented.Count > 0
                    && GuardDue(ref _lastTentDrop, ref _dropDhMax))
                    DropMovedTents();

                // T10: straznik snu dluznikow (o kazdej godzinie - oboz splaty od 20:00, sen ciagly przez dzien)
                // i rozstrzygniecie alarmow (ucieczka albo z powrotem spac) - co 0.1 h GRY
                // poprawka recenzji: tylko przy wlaczonym przelaczniku glownym (wylaczony = MasterSwitch zwolnil wszystkich); stoper do linii switu
                if (s.NightRestEnabled && Campaign.Current != null && _debtSleep.Count > 0 && GuardDue(ref _lastDebtSweep, ref _debtDhMax))
                {
                    long tg = System.Diagnostics.Stopwatch.GetTimestamp();
                    HoldDebtSleepers();
                    GuardTime(tg);
                }
                if (s.NightRestEnabled && Campaign.Current != null && _alarmed.Count > 0 && GuardDue(ref _lastAlarmSweep, ref _alarmDhMax))
                {
                    long tg = System.Diagnostics.Stopwatch.GetTimestamp();
                    GuardAlarmed();
                    GuardTime(tg);
                }

                if (!s.QuickCampKey || _askOpen || _card619) return;   // 619b: karta decyzji otwarta - klawisz O czeka
                bool down = Input.IsKeyDown(InputKey.O);
                bool pressed = down && !_keyDown;
                _keyDown = down;
                if (!pressed) return;

                if (Campaign.Current == null || MobileParty.MainParty == null) return;
                var st = Game.Current != null && Game.Current.GameStateManager != null
                    ? Game.Current.GameStateManager.ActiveState as MapState : null;
                if (st == null || st.AtMenu) return;                        // tylko czysta mapa
                if (MobileParty.MainParty.CurrentSettlement != null) return;
                if (MobileParty.MainParty.IsCurrentlyAtSea) return;          // na pokladzie nie ma gdzie wbic palika
                if (PlayerEncounter.Current != null || MobileParty.MainParty.MapEvent != null) return;

                // NIE otwieramy menu prosto z ticku - to klablo gre (GameMenuVM
                // tykal w pol zbudowanego kontekstu). Pytajka jak w decyzji BK:
                // jej callback biegnie bezpieczna sciezka UI, ta sama co u nich.
                CampPanelAsk(false);   // 619b: panel obozowy wydzielony (ta sama tresc; karta stylu 5 albo stare okno wyboru)
            }
            catch { }
        }

        /// <summary>Panel obozowy klawisza O (dotad w srodku OnTickCore - 619b wydzielony bez zmian tresci; photo - autotest zdjec, wybor nic nie robi).</summary>
        private static void CampPanelAsk(bool photo)
        {
            try
            {
                _askOpen = true;
                // PANEL OBOZOWY (Jeff 31.08: "moge zmienic zdanie - to nie moze
                // byc stale"): klawisz O poza rozbiciem obozu przestawia nocna
                // polityke W KAZDEJ CHWILI - aktualny tryb oznaczony.
                string cur0 = CampPromptMode == 0 ? " (current)" : "";
                string cur1 = CampPromptMode == 1 ? " (current)" : "";
                string cur2 = CampPromptMode == 2 ? " (current)" : "";
                bool noTroops = PartyWords.NoTroops;   // m110-sam: bez wojska nie ma kolumny - opisy do gracza
                var copts = new System.Collections.Generic.List<InquiryElement>
                {
                    new InquiryElement(0, "Make camp here", null, true,
                        "Pitch the tents on this spot. Breaking camp leaves the party disorganized for a while."),
                    new InquiryElement(1, "Nightfall orders: ask me at dusk" + cur0, null, true,
                        noTroops ? "Each night on the march you will be asked whether to make camp." : "Each night on the march the column asks whether to make camp."),
                    new InquiryElement(2, "Nightfall orders: always make camp" + cur1, null, true,
                        noTroops ? "At dusk you make camp on your own - no questions." : "At dusk the column camps on its own - no questions."),
                    new InquiryElement(3, "Nightfall orders: never ask" + cur2, null, true,
                        "March freely at night; camp only when you press O.")
                };
                // R3-08c (ForcedMarch.cs): przelacznik marszu forsownego
                if (ForcedMarch.Offerable())
                    copts.Add(new InquiryElement(4, ForcedMarch.Active ? "End the forced march" : "Forced march", null, true, ForcedMarch.Hint()));
                // 312g (Jeff 01.11: "wchodze do obozu O i nie moge ustawic ile godzin maja cwiczyc moi ludzie"): trening przed snem tez z panelu O,
                // nie tylko z menu rozbitego obozu - to samo okno wyboru (TbsChoose), ten sam stan w zapisie
                if (CampDrill.PlayerRuleOn)
                    copts.Add(new InquiryElement(5, "Train before sleep: " + TbsLabel(TbsHours), null, true,
                        "How many hours before nightfall the column halts each day to drill in camp (off, or 1 to 8 hours)."));
                // 619b: wybor jako zmienna - ten sam dla karty stylu 5 i dla starego okna wyboru (zapas)
                Action<System.Collections.Generic.List<InquiryElement>> campPick =
                    delegate (System.Collections.Generic.List<InquiryElement> sel)
                    {
                        _askOpen = false;
                        try
                        {
                            if (sel == null || sel.Count == 0) return;
                            switch ((int)sel[0].Identifier)
                            {
                                case 0: MakeCampNow(); break;
                                case 1: CampPromptMode = 0; Msg(PartyWords.NoTroops ? "Nightfall orders: you will be asked at dusk." : "Nightfall orders: the column will ask at dusk.", Colors.White); break;
                                case 2: CampPromptMode = 1; Msg(PartyWords.NoTroops ? "Nightfall orders: you will make camp at dusk on your own." : "Nightfall orders: the column will camp at dusk on its own.", Colors.White); break;
                                case 3: CampPromptMode = 2; Msg("Nightfall orders: no questions - march at will.", Colors.White); break;
                                case 4: ForcedMarch.Toggle("klawisz O"); break;   // R3-08c
                                case 5: TbsChoose(); break;                         // 312g
                            }
                        }
                        catch (Exception e) { Log.Error("NightRest.CampPanel", e); }
                    };
                if (CampPanelCard619(copts, campPick, photo)) return;   // 619b: karta stylu 5 (klucz NightfallCard619); nie weszla - stare okno
                if (photo) { _askOpen = false; return; }   // autotest zdjec: bez starego okna
                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                    "Camp", "Pitch the tents - or set the standing orders for nightfall.",
                    copts, true, 1, 1, "Choose", GameTexts.FindText("str_cancel").ToString(),
                    campPick,
                    delegate (System.Collections.Generic.List<InquiryElement> _) { _askOpen = false; }));
            }
            catch (Exception e) { _askOpen = false; Log.Error("NightRest.CampPanelAsk", e); }
        }

        private static void NightfallAsk() { NightfallAskCore(false, false); }

        /// <summary>619b: fromFrame - wolane z klatki mapy (odlozone pytanie z ticku godzinowego); photo - autotest zdjec (wybor nic nie robi).</summary>
        private static void NightfallAskCore(bool fromFrame, bool photo)
        {
            try
            {
                if (!fromFrame && NightfallDefer619()) return;   // 619b: karta stylu 5 - otwarcie w nastepnej klatce mapy (nie z ticku godzinowego)
                if (!photo) VillageEntryDiag.Popup("Night Falls");   // 316e
                bool noTroops = PartyWords.NoTroops;   // m110-sam: bez wojska nie ma kolumny - tekst do gracza
                var opts = new System.Collections.Generic.List<InquiryElement>
                {
                    new InquiryElement(0, "Make camp", null, true,
                        "Pitch the tents here and bed down for the night."),
                    new InquiryElement(1, "March on", null, true,
                        "Ride through the darkness - the sleep debt will follow."),
                    new InquiryElement(2, "Always make camp at nightfall", null, true,
                        noTroops ? "From now on you make camp at dusk on your own - no more asking." : "From now on the column camps at dusk on its own - no more asking."),
                    new InquiryElement(3, "Never ask again", null, true,
                        "March freely at night; you can still camp with the O key.")
                };
                // R3-08c (ForcedMarch.cs): marsz forsowny zamiast zwyklego "March on"
                if (ForcedMarch.Offerable() && !ForcedMarch.Active)
                    opts.Add(new InquiryElement(4, "Forced march", null, true, ForcedMarch.Hint()));
                string nfText = noTroops ? "Darkness gathers and the road ahead disappears. Make camp?" : "Darkness gathers over the column and the road ahead disappears. Make camp?";
                // 619b: wybor jako zmienna - ten sam dla karty stylu 5 i dla starego okna wyboru (zapas)
                Action<System.Collections.Generic.List<InquiryElement>> nfPick =
                    delegate (System.Collections.Generic.List<InquiryElement> sel)
                    {
                        try
                        {
                            if (sel == null || sel.Count == 0) return;
                            switch ((int)sel[0].Identifier)
                            {
                                case 0: MakeCampNow(); break;
                                case 2: CampPromptMode = 1; MakeCampNow(); break;
                                case 3: CampPromptMode = 2;
                                        Msg("The nightfall question will trouble you no more.", Colors.White); break;
                                case 4: ForcedMarch.Start("pytanie Night Falls"); break;   // R3-08c
                            }
                        }
                        catch (Exception ex) { Log.Error("NightfallAsk.Selected", ex); }
                    };
                if ((fromFrame || photo) && NightfallCard619(nfText, opts, nfPick, photo)) return;   // 619b: karta stylu 5; nie weszla - stare okno
                if (photo) return;   // autotest zdjec: bez starego okna
                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                    "Night Falls",
                    nfText,
                    opts, true, 1, 1, "Choose", "Later",
                    nfPick,
                    delegate (System.Collections.Generic.List<InquiryElement> _) { }), true);
            }
            catch (Exception e) { Log.Error("NightfallAsk", e); }
        }

        /// <summary>Jedna sciezka obozu: BK jesli jest, inaczej nasz wlasny.</summary>
        internal static void MakeCampNow()
        {
            try
            {
                // OBOZ = STOP (Jeff 31.08: "spimy i idziemy jednoczesnie - bug").
                // Auto-oboz wchodzil w sen bez zdjecia rozkazu ruchu i ludzik
                // maszerowal przez cala noc z paskiem snu na ekranie.
                var mp = MobileParty.MainParty;
                if (mp != null) mp.SetMoveModeHold();
                if (!TryBkCamp()) OwnCamp();
            }
            catch (Exception e) { Log.Error("MakeCampNow", e); }
        }

        /// <summary>Wlasny oboz Armoury - gdy oboz BannerKings nie istnieje w tej kampanii.</summary>
        private static void OwnCamp()
        {
            try
            {
                GameMenu.ActivateGameMenu("arm_camp_wait");
                Tent(MobileParty.MainParty, true);
                Msg("You pitch camp.", Colors.White);
            }
            catch (Exception e) { Log.Error("NightRest.OwnCamp", e); }
        }

        private static bool TryBkCamp()
        {
            try
            {
                var t = QuartermasterLaw.FindType("BannerKings.Behaviours.Camping.BKCampingBehavior");
                if (t == null) return false;
                var get = typeof(Campaign).GetMethod("GetCampaignBehavior").MakeGenericMethod(t);
                var beh = get.Invoke(Campaign.Current, null);
                var m = t.GetMethod("MakeCamp", BindingFlags.Public | BindingFlags.Instance);
                if (beh == null || m == null) return false;
                m.Invoke(beh, new object[] { MobileParty.MainParty });
                // przez Tent(), nie gola flage: Tent ustawia TAKZE _campPos.
                // Stare `PlayerCamped = true` zostawialo _campPos z POPRZEDNIEGO
                // obozu i straznik w OnTick (dystans > 0.25) zwijal namiot
                // W NASTEPNEJ KLATCE - Jeff: "czasami nie tworzy sie namiot".
                Tent(MobileParty.MainParty, true);
                Msg("You pitch camp.", Colors.White);
                return true;
            }
            catch (Exception e) { Log.Error("NightRest.TryBkCamp", e); return false; }
        }

        // ------------------------------------------------------------ menu obozu
        internal static void AddMenus(CampaignGameStarter starter)
        {
            try
            {
                // zwykly postoj ("camp"): polozyc sie spac - o kazdej porze
                starter.AddGameMenuOption("camp", "arm_sleep_opt",
                    "{=!}Bed down and sleep", SleepOptionCondition,
                    delegate (MenuCallbackArgs a) { _sleepReturn = "camp"; GameMenu.SwitchToMenu("arm_sleep_wait"); }, false, 1);

                // WLASNY oboz (klawisz O, gdy obozu BK nie ma w kampanii).
                // ZWYKLE menu, nie "wait": oboz to twarda PAUZA - czas rusza
                // dopiero po wybraniu snu (arm_sleep_wait)
                starter.AddGameMenu("arm_camp_wait",
                    "{=!}{ARM_CAMP_TEXT}",
                    delegate (MenuCallbackArgs a)
                    {
                        SetCampBackground(a);
                        // m110-sam: tekst obozu wedlug skladu - bez wojska (sam albo sami towarzysze) bez "the men"
                        try
                        {
                            MBTextManager.SetTextVariable("ARM_CAMP_TEXT", PartyWords.Pick(
                                "You are encamped. The fires are lit, the men tend the horses and the wind worries the tents.",
                                "You are encamped. Your fire is lit, your gear is stowed and the wind worries your tent.",
                                "You are encamped. The fire is lit, you and your companions sit around it and the wind worries the tents."));
                        }
                        catch { }
                    });
                starter.AddGameMenuOption("arm_camp_wait", "arm_camp_sleep",
                    "{=!}Bed down and sleep", SleepOptionCondition,
                    delegate (MenuCallbackArgs a) { _sleepReturn = "arm_camp_wait"; GameMenu.SwitchToMenu("arm_sleep_wait"); }, false, 1);
                starter.AddGameMenuOption("arm_camp_wait", "arm_camp_break",
                    "{=!}Break camp and move on",
                    delegate (MenuCallbackArgs a) { a.optionLeaveType = GameMenuOption.LeaveType.Leave; return true; },
                    delegate (MenuCallbackArgs a)
                    {
                        // zwijanie obozu to chwila krzatania, nie pol dnia:
                        // dezorganizacja rowno GODZINE (vanillowy model dawalby kilka)
                        try
                        {
                            MobileParty.MainParty.SetDisorganized(true);
                            var f = AccessTools.Field(typeof(MobileParty), "_disorganizedUntilTime");
                            if (f != null) f.SetValue(MobileParty.MainParty, CampaignTime.HoursFromNow(1f));
                        }
                        catch { }
                        Tent(MobileParty.MainParty, false);
                        // m110-sam: bez wojska bez "kolumny" i "my" - zdanie do gracza (godzina dezorganizacji jak dotad)
                        Msg(PartyWords.Pick("The camp is struck - an hour to form the column, then we march.",
                            "You strike camp - an hour to pack up, then you move on.",
                            "You and your companions strike camp - an hour to pack up, then you move on."), Colors.Yellow);
                        GameMenu.ExitToLast();
                    }, true, 9);
                try { TbsAddMenus(starter); } catch (Exception e) { Log.Error("NightRest.TbsAddMenus", e); }   // 311e: "Train before sleep: N h" w menu obozu

                starter.AddWaitGameMenu("arm_sleep_wait",
                    "{=!}{ARM_SLEEP_TEXT}",
                    SleepInit, delegate (MenuCallbackArgs a) { return true; }, null, SleepTick,
                    GameMenu.MenuAndOptionType.WaitMenuShowProgressAndHoursOption);
                starter.AddGameMenuOption("arm_sleep_wait", "arm_sleep_stop",
                    "{=!}{ARM_SLEEP_STOP}",
                    delegate (MenuCallbackArgs a)
                    {
                        a.optionLeaveType = GameMenuOption.LeaveType.Leave;
                        // m110-sam: bez wojska nie ma kogo budzic - napis "Get up early" (warunek liczony przed napisem, jak TownMenus.SetBackLabel)
                        try { if (a.Text != null) a.Text.SetTextVariable("ARM_SLEEP_STOP", PartyWords.NoTroops ? "Get up early" : "Rouse the men early"); } catch { }
                        return true;
                    },
                    delegate (MenuCallbackArgs a)
                    {
                        // KA (karczmy): w osadzie pobudka z ticku snu (flaga) - z opcji menu oczekiwania nie wolno SwitchToMenu, a ExitToLast laduje w town_outside;
                        // zegar ruszamy sami (ratunek po wczytaniu w srodku menu oczekiwania - wzor SmithMenu "Step away"). Poza osada - jak dotad
                        var here = MobileParty.MainParty != null ? MobileParty.MainParty.CurrentSettlement : null;
                        _wakeWhy = "gracz (Rouse the men early)";   // 315a: powod pobudki do linii logu
                        if (here == null) { LeaveSleep(); return; }
                        _rouseAsked = true;
                        try { Campaign.Current.TimeControlMode = CampaignTimeControlMode.StoppablePlay; a.MenuContext.GameMenu.StartWait(); } catch { }
                    }, true, 9);

                // oboz BannerKings pilnuje wlasnego menu co tick - tam wystarczy STAC
                starter.AddGameMenuOption("bk_camping_wait_menu", "arm_sleep_bk",
                    "{=!}Bed down for the night", SleepOptionCondition,
                    delegate (MenuCallbackArgs a)
                    {
                        Msg("The men bed down. Keep the camp standing through the night and they wake rested.", Colors.White);
                    }, false, 1);
                Log.Info("Nocleg: klawisz O + spanie w menu obozu dodane (dlug snu " + Debt + ").");
            }
            catch (Exception e) { Log.Error("NightRest.AddMenus", e); }
        }

        /// <summary>
        /// WYJSCIE ZE SNU. NIE wolno przelaczac menu (SwitchToMenu) z wnetrza opcji
        /// menu oczekiwania - VM menu jest w polowie klatki i konczy sie to
        /// NullReference w GameMenuVM.OnFrameTick, czyli CTD w obozie
        /// (Jeff: "jak klikam Rouse the men early wywala gre"). Wychodzimy tak,
        /// jak od zawsze dziala sasiedni, dzialajacy przycisk "Break camp".
        /// </summary>
        private static void LeaveSleep()
        {
            try
            {
                _sleeping = false;
                // PASEK JEST PRAWDA O TYM SNIE. Rachunek doby (_restTonight)
                // nalicza sie pelnymi godzinnymi tickami i gubi brzegi (pierwsza
                // godzina po przyjezdzie pada na regule "moved", niepelne godziny
                // nie istnieja w tickach) - pasek mowil "wyspani", a swit liczyl
                // 4/5 i dawal dlug (Jeff 27.08: "przespalem noc i rano mam, ze
                // men nie spali"). Po pobudce dopisujemy przespane godziny
                // i od razu splacamy dlug.
                // noc 15/16.10 (PlayerSleepGuard): bez snu sprzed switu - ta czesc zostala w starej dobie (_menuDawnCut, 0 bez switu we snie i przy
                // wylaczonym kluczu); dotad caly sen z menu szedl drugi raz do nowej doby. Potem dlug odlozony przez swit (SettleDeferred), dopiero splata
                // poprawka recenzji 1: ciecie switu dotyczy tylko przypisania godzin do doby - dlug splaca CALY pasek (CreditWholeSleep), jak przed paczka
                int debtWake = Debt;
                float whole = _menuBase + _menuRest;
                _restTonight = Math.Max(_restTonight, whole - _menuDawnCut);
                var s = Settings.Current;
                string d = SettleDeferred(s, "pobudka");
                bool paidWhole = CreditWholeSleep(s);
                int debtRest = Debt;
                if (s != null) CreditRest(s);
                // poprawka recenzji 3: pobudka w logu - pelny pasek i dlug przed / po (prog NO-10: pelny pasek bez wzrostu dlugu w snie = dlug 0)
                try
                {
                    bool full = _menuNeeded > 0f && FullNight(whole, _menuNeeded);
                    float clockW = (float)(CampaignTime.Now - _sleepStart).ToHours;
                    Log.Info("Nocleg: pobudka - pasek " + F2(whole) + " h z celu " + (_menuNeeded > 0f ? F2(_menuNeeded) : "-") + " h (pelny pasek " + (full ? "tak" : "nie")
                             + "), zegara " + F1(clockW) + " h, przez swit " + (_menuDawns > 0 ? "tak (" + _menuDawns + ")" : "nie") + ", odpoczynek doby " + F2(_restTonight)
                             + " h, dlug na starcie snu " + _menuDebt0 + ", dlug " + debtWake + " -> " + Debt
                             + (paidWhole ? " (splata calym snem)" : debtRest > 0 && Debt == 0 ? " (splata od reki)" : "")
                             + (d.Length > 0 ? ", dlug odlozony rozliczony (linia wyzej)" : "") + ".");
                }
                catch { }
                bool innFull = _menuNeeded > 0f && FullNight(whole, _menuNeeded);   // KA: pelny pasek - do premii karczmy (TownInns.OnWake nizej)
                // 315a: linia snu gracza - od ktorej godziny, pobudka o ktorej, powod (swit / wyspani / bezpiecznik / gracz)
                string wakeWhy = _wakeWhy ?? "?";
                bool dawnWake = wakeWhy.StartsWith("swit", StringComparison.Ordinal);
                try
                {
                    float clockS = (float)(CampaignTime.Now - _sleepStart).ToHours;
                    Log.Info("Sen do switu (315a): pobudka o " + Hm(CampaignTime.Now.CurrentHourInDay) + " (od " + Hm(_sleepStart.CurrentHourInDay) + ", zegara " + F1(clockS)
                             + " h, w menu " + F1(_menuRest) + " h z celu " + F1(_menuTarget) + " h) | powod: " + wakeWhy
                             + (_dawnHoldH >= 0 ? " | czekanie do switu " + PlayerDawn + ":00 (Sleep Until Dawn)" : " | bez czekania do switu")
                             + " | odpoczynek doby " + F1(_restTonight) + " h, dlug " + Debt + ".");
                }
                catch { }
                _dawnHoldH = -1; _wakeWhy = null;
                _menuNeeded = -1f; _menuDawns = 0;
                // ZEGAREK SNU (Jeff 31.08): po pobudce liczby - ile zegara
                // uplynelo, ile snu sie NALICZYLO (dzien liczy sie slabiej)
                // i jaka byla jakosc; do tego przypomnienie o wiszacym dlugu
                try
                {
                    float clockH = (float)(CampaignTime.Now - _sleepStart).ToHours;
                    float effH = _menuRest;
                    int hh = CampaignTime.Now.GetHourOfDay;
                    string when = "It is " + hh + ":00, " + (dawnWake ? "dawn" : DayPart(hh)) + ". ";   // 315a: pobudka o swicie gracza (3:00 przy obozie 21-3) to swit
                    if (clockH < 0.5f)
                        Msg(when + "You barely closed your eyes - no rest to speak of.", Colors.White);
                    else
                    {
                        float q = clockH > 0.1f ? MBMath.ClampFloat(effH / clockH, 0f, 1f) : 1f;
                        string line;
                        if (q >= 0.9f)
                            line = when + "You slept " + clockH.ToString("0.#") + "h of sound night sleep.";
                        else if (q >= 0.7f)
                            line = when + "You slept " + clockH.ToString("0.#") + "h - fair rest, part of it by daylight ("
                                 + effH.ToString("0.#") + "h counted).";
                        else
                            line = when + "You slept " + clockH.ToString("0.#") + "h of fitful daylight sleep - it counted for "
                                 + effH.ToString("0.#") + "h.";
                        if (Debt > 0)
                            line += " The weariness lingers until a full night's sleep (" + (int)Math.Ceiling(BaseHours()) + "h).";   // 315c
                        Msg(line, Debt > 0 ? Colors.Yellow : Colors.White);
                    }
                }
                catch { }
                InnDrink.OnWake(_menuRest, innFull, "pobudka");   // m98-plotki (recenzja technika, wazne): pasek tego snu odsypia kufle; przed karczma - komunikat lozka wie o kacu (wlasny try)
                TownInns.OnWake(_menuRest, innFull);   // KA: sen w karczmie - stan "wypoczety" do zmierzchu albo bez premii (wlasny try; poza karczma nic)
                // KA: sen w osadzie (karczma) - bez namiotu, powrot do menu osady z ticku snu (LeaveSleep w osadzie wola tylko SleepTick - opcja
                // "Rouse the men early" podnosi tam flage); ExitToLast w miescie niszczy MenuContext i laduje w town_outside (SmithMenu)
                var here = MobileParty.MainParty != null ? MobileParty.MainParty.CurrentSettlement : null;
                if (here != null) { GameMenu.SwitchToMenu(SettlementMenu(here)); return; }   // recenzja 16.10: oblezona osada - menu oblezenia (SettlementMenu)
                // pobudka zwija namiot - chyba ze WLASNY oboz dalej stoi
                // (wtedy namiot nalezy do obozu, zwinie go "Break camp")
                if (_sleepReturn != "arm_camp_wait")
                    Tent(MobileParty.MainParty, false);
                GameMenu.ExitToLast();
            }
            catch (Exception e) { Log.Error("NightRest.LeaveSleep", e); }
        }

        private static bool SleepOptionCondition(MenuCallbackArgs args)
        {
            args.optionLeaveType = GameMenuOption.LeaveType.Wait;
            var s = Settings.Current;
            return s != null && s.NightRestEnabled;
        }

        /// <summary>Tlo menu obozu: grafika kultury (jak u armii), zapasowo ogolna - koniec z czerwonym "temp".</summary>
        internal static void SetCampBackground(MenuCallbackArgs args)   // m97-szkolenie: takze menu cwiczen (CampDrill)
        {
            try
            {
                string mesh = null;
                // Jeff 04.10: "czy te obrazki przy obozie musza byc z jezdzcami - nie ma obrazka obozu?"
                // 0 = grafika kultury (stare), 1 = oboz pod murami (vanilla), 2-10 = obrazki ROT z zycia w armii
                int pick = Settings.Current != null ? Settings.Current.CampBackground : 1;
                if (pick == 1) mesh = "wait_besieging";
                else if (pick == 2) mesh = "bg_enlistment";
                else if (pick >= 3 && pick <= 10) mesh = "bg_enlistment" + (pick - 1);
                if (mesh == null)
                try
                {
                    var f = Hero.MainHero != null ? Hero.MainHero.MapFaction : null;
                    if (f != null && f.Culture != null) mesh = f.Culture.EncounterBackgroundMesh;
                }
                catch { }
                if (string.IsNullOrEmpty(mesh)) mesh = "wait_fallback";
                args.MenuContext.SetBackgroundMeshName(mesh);
            }
            catch { try { args.MenuContext.SetBackgroundMeshName("wait_fallback"); } catch { } }
        }

        private static void SleepInit(MenuCallbackArgs args)
        {
            try
            {
                SetCampBackground(args);
                // SEN = NAMIOT NA MAPIE (Jeff: "jak spimy, ikona konia/czlowieka
                // ma sie zmienic w namiot"). Stawiamy raz, przy wejsciu w sen -
                // nie co klatke (pulapka wizerunkow z CLAUDE.md)
                if (MobileParty.MainParty != null && MobileParty.MainParty.CurrentSettlement == null)
                {
                    MobileParty.MainParty.SetMoveModeHold();   // sen = postoj, zaden marsz w tle
                    Tent(MobileParty.MainParty, true);
                }
                var s = Settings.Current;
                float needed = NeededHours();                  // baza + odsetki dlugu (do 21 h)
                // bezpiecznik: nikt nie spi wiecznie - ale przy dlugu snu suma
                // godzin ZEGARA bywa wieksza niz godzin SNU (dzien liczy sie slabiej)
                _sleepUntil = CampaignTime.HoursFromNow(SleepCapHours());   // max(14, needed x 1.8 + 2) - wzor w SleepCapHours (KA: przewidywana pobudka)
                bool again = _sleeping;   // noc 15/16.10: ponowne wejscie w menu snu w trakcie tego samego snu (wczytanie zapisu z menu, powrot do menu)
                _sleeping = true;
                _menuSleptHour = true; _menuSleptDay = true;   // 316b
                _sleepStart = CampaignTime.Now;
                _menuRest = 0f;
                _menuBase = _restTonight;
                // noc 15/16.10 (PlayerSleepGuard): liczniki snu w menu od nowa - ciecie switu dotyczylo starych; dlug odlozony przez swit zostaje tylko
                // w tym samym snie (_menuBase to juz odpoczynek nowej doby)
                _menuDawnCut = 0f;
                if (!again) { _dawnOwed = 0f; _menuDawns = 0; }
                // poprawka recenzji 1: cel calego snu i dlug przy polozeniu sie - do splaty calym paskiem (CreditWholeSleep)
                _menuNeeded = BaseHours(); _menuDebt0 = Debt;   // 315c poprawka recenzji (3): pelny pasek i splata calym snem wobec bazy (kufle tylko wydluzaja sen)
                InnDrink.OnSleepInit();   // m98-plotki: odpoczynek od kufla przy polozeniu sie (pobudka wyrownuje z paskiem; wlasny try)
                // cel snu: ile jeszcze brakuje DO wyspania - pasek liczy wlasne
                // godziny i NIE cofa sie, gdy swit wyzeruje rachunek doby
                _menuTarget = Math.Max(0.5f, needed - _restTonight);
                int h = CampaignTime.Now.GetHourOfDay;
                bool night = SleepNightNow();   // m97-oboz: 9 h zegara do switu gracza (swit 3 -> 18-2); 315a poprawka recenzji (1): z zapasem SleepNightEdgeH przed 18:00, jak czekanie do switu; 315b: i przed 21:00 (BedNightStart)
                _rouseAsked = false;
                // KA (karczmy): sen w osadzie po oplaconym noclegu - pobudka nie przed switem (gdy swit w 12 h), tlo miasta, wlasny tekst (null = jak dotad)
                string inn = TownInns.OnSleepInit(args);
                // 315a: sen zaczety w nocy snu poza karczma trwa do switu gracza (karczma trzyma wlasny swit - TownInns.HoldAbed)
                _dawnHoldH = inn == null ? DawnHoldFromNow(s) : -1;
                _wakeWhy = null;
                string untilDawn = " until dawn (" + PlayerDawn + ":00)";
                // m110-sam: bez wojska (sam albo sami towarzysze) - "You ..." zamiast "The men ..."
                MBTextManager.SetTextVariable("ARM_SLEEP_TEXT", inn ??
                    (_restTonight >= needed
                        ? PartyWords.MenCap() + " have already slept " + (PartyWords.NoTroops ? "your" : "their") + " fill today - "
                          + (_dawnHoldH >= 0 ? "but the night is long and " + (PartyWords.NoTroops ? "you sleep on" : "they sleep on") + untilDawn + "." : "but a little more never hurt.")
                        : (PartyWords.MenCap() + " bed down and sleep" + (_dawnHoldH >= 0 ? untilDawn + "." : night ? "." : " - by daylight the rest comes slower."))));
                try
                {
                    Log.Info("Sen do switu (315a): sen w menu od " + Hm(CampaignTime.Now.CurrentHourInDay) + " (powrot: " + (_sleepReturn ?? "?") + (again ? ", ponowne wejscie w ten sam sen" : "")
                             + ") | cel snu " + F1(_menuTarget) + " h (potrzeba " + F1(needed) + " h, odpoczynek doby " + F1(_restTonight) + " h, dlug " + Debt + ") | "
                             + (inn != null ? "nocleg w karczmie - pobudke trzyma karczma"
                                : _dawnHoldH >= 0 ? "pobudka nie przed switem " + PlayerDawn + ":00 (za " + F1((float)(_dawnHoldH - CampaignTime.Now.ToHours)) + " h zegara, noc obozu " + BedNightStart + ":00-" + PlayerDawn + ":00, pelna stawka od " + SleepNightStart + ":00)"
                                : (s != null && !s.SleepUntilDawn ? "klucz Sleep Until Dawn wylaczony" : "sen za dnia (poza noca snu " + SleepNightStart + ":00-" + PlayerDawn + ":00 i noca obozu " + BedNightStart + ":00-" + PlayerDawn + ":00)") + " - do wyspania")
                             + ".");
                }
                catch { }
                args.MenuContext.GameMenu.StartWait();
            }
            catch (Exception e) { Log.Error("NightRest.SleepInit", e); }
        }

        private static bool _interruptErr;   // pierwszy wyjatek do Log.Error (tick menu - bez zalewu logu)

        /// <summary>
        /// KA (recenzja 16.10, wniosek z kodu vanilli - nie sprawdzone w grze): sen w menu w osadzie przerwany przez stan gry. Vanilla w czekaniu w miescie co tick
        /// pyta EncounterGameMenuModel.GetGenericStateMenu (PlayerTownVisitCampaignBehavior:119-122, DefaultEncounterGameMenuModel:254-283) - tylko tak pokazuje
        /// oblezenie / bitwe pod murami; nasz arm_sleep_wait tego nie robil, wiec gracz spal przez oblezenie (HoldAbed do 12 h) z premia, a pobudka konczyla w zwyklym
        /// menu "town". Tu: tylko przy zagrozeniu (oblezenie osady, bitwa partii albo osady, cudza armia) - menu ze stanu gry (zwykle menu osady i null - menu
        /// oblezenia, gdy osada oblezona), koniec snu jak przerwany (EndSleepQuiet: godziny do doby, TownInns.OnInterrupted - premia tylko po przespanej bazie),
        /// komunikat i SwitchToMenu z ticku (jak vanilla). Bez zagrozenia - nic (zwykly nocleg nie zalezy od cudzych modeli menu).
        /// </summary>
        private static bool SettlementInterrupt(Settings s)
        {
            try
            {
                var mp = MobileParty.MainParty;
                var here = mp != null ? mp.CurrentSettlement : null;
                if (here == null) return false;
                bool siege = here.IsFortification && here.SiegeEvent != null;
                bool threat = siege || mp.MapEvent != null || (here.Party != null && here.Party.MapEvent != null) || (mp.Army != null && mp.Army.LeaderParty != mp);
                if (!threat) return false;
                string g = null;
                try { g = Campaign.Current.Models.EncounterGameMenuModel.GetGenericStateMenu(); } catch { g = null; }
                if (string.IsNullOrEmpty(g) || g == "arm_sleep_wait" || g == "town_outside" || g == "castle_outside" || g == "town_wait_menus" || g == "town" || g == "castle")
                    g = siege ? "menu_siege_strategies" : null;
                if (g == null) return false;
                string why = siege ? "oblezenie" : mp.MapEvent != null ? "bitwa druzyny" : here.Party != null && here.Party.MapEvent != null ? "bitwa osady" : "armia";
                if (_sleeping) EndSleepQuiet(s, "przerwanie w osadzie (" + why + ") -> " + g);
                else TownInns.OnInterrupted(_menuRest, "przerwanie w osadzie (" + why + ") -> " + g);   // menu snu bez SleepInit (wczytanie) - sam rachunek karczmy
                // m110-sam: bez wojska bez "the men" - sam bohater: "you are roused" / samo "Your rest is broken."
                Msg(siege ? "While you slept, a host arrived outside the walls - " + PartyWords.Men() + " are roused."
                          : (PartyWords.IsAlone ? "Your rest is broken." : "Your rest is broken - " + PartyWords.Men() + " are roused."), Colors.Yellow);
                Log.Info("Nocleg: sen w osadzie " + here.Name + " przerwany przez stan gry (" + why + ") - menu '" + g + "'.");
                GameMenu.SwitchToMenu(g);
                return true;
            }
            catch (Exception e) { if (!_interruptErr) { _interruptErr = true; Log.Error("NightRest.SettlementInterrupt", e); } return false; }
        }

        private static void SleepTick(MenuCallbackArgs args, CampaignTime dt)
        {
            try
            {
                var s = Settings.Current;
                // KA (recenzja 16.10): sen w osadzie - przerwania gry jak w czekaniu vanilli (town_wait_menus wola co tick SwitchToMenuIfThereIsAnInterrupt):
                // oblezenie, bitwa pod murami, armia. Samo rozpoczecie oblezenia menu nie przelacza, a straznik snu reaguje dopiero na zmiane menu
                if (SettlementInterrupt(s)) { _rouseAsked = false; return; }
                // KA (karczmy): "Rouse the men early" w osadzie - pobudka tutaj (SwitchToMenu z ticku, wzor vanilla i SmithMenu)
                if (_rouseAsked) { _rouseAsked = false; if (_wakeWhy == null) _wakeWhy = "gracz (Rouse the men early)"; LeaveSleep(); return; }
                // wlasne godziny snu: noc pelna stawka, dzien slabiej - te same
                // zasady co rachunek doby w OnHourly, ale bez jego zerowania
                int h = CampaignTime.Now.GetHourOfDay;
                bool night = MenuNight(h);   // m97-oboz: 9 h zegara do switu gracza (swit 6 -> 21-5 jak dotad, swit 3 -> 18-2)
                float day = s != null ? MBMath.ClampFloat(s.DayRestFactor, 0.1f, 1f) : 0.5f;
                // KA: w lozku karczmy sen idzie szybciej (wazone liczba ludzi w porzadnej karczmie i dobrym domu, x1.25); poza karczma 1 - jak dotad
                _menuRest += (float)dt.ToHours * (night ? 1f : day) * TownInns.SleepFactor();
                _menuSleptHour = true; _menuSleptDay = true;   // 316b: ta godzina ksiegi nie jest godzina marszu
                // KA: oplacony nocleg - pobudka nie przed switem (TownInns.HoldAbed; bezpiecznik _sleepUntil bez zmian)
                // 315a: sen zaczety w nocy snu - tez nie przed switem gracza (_dawnHoldH); 315c: i nie po nim (bez dosypiania)
                double nowH = CampaignTime.Now.ToHours;
                bool dawnHold = _dawnHoldH >= 0 && nowH < _dawnHoldH;
                bool cap = (float)(_sleepUntil - CampaignTime.Now).ToHours <= 0.02f;
                // 315c (Jeff 01.11 "sen wystarczy 6 godzin snu nic nie dosypiaja"): sen nocny (czekanie do switu 315a albo nocleg karczmy czekajacy do switu) konczy sie o swicie ZAWSZE -
                // bez dosypiania dlugu po swicie (dotad po swicie dalej do celu snu, przy dlugu 1 pobudka ok. 8:00). Sen za dnia - do wyspania jak dotad
                bool dawnEnd = (_dawnHoldH >= 0 && nowH >= _dawnHoldH) || TownInns.DawnPassed();
                if ((_menuRest >= _menuTarget && !TownInns.HoldAbed() && !dawnHold) || cap || dawnEnd)
                {
                    _wakeWhy = cap ? "bezpiecznik zegara snu" : dawnEnd || (_dawnHoldH >= 0 && nowH - _dawnHoldH < 0.5) ? "swit gracza" : "wyspani (cel snu)";
                    LeaveSleep();
                    return;
                }
                float prog = TownInns.Progress(Math.Min(1f, _menuRest / _menuTarget));
                if (_dawnHoldH >= 0 && _dawnHoldH > _sleepStart.ToHours)   // 315a: pasek przy czekaniu do switu - mniejsze z paska snu i zegara do switu (jak karczma)
                    prog = Math.Max(0f, Math.Min(prog, (float)((nowH - _sleepStart.ToHours) / (_dawnHoldH - _sleepStart.ToHours))));
                args.MenuContext.GameMenu.SetProgressOfWaitingInMenu(prog);
            }
            catch (Exception e) { Log.Error("NightRest.SleepTick", e); }
        }

        // ------------------------------------------------------------ sluzba ROT
        private static bool RotEnlisted()
        {
            try
            {
                var t = QuartermasterLaw.FindType("ROT.SubModule");
                var p = t != null ? t.GetProperty("EnlistmentBehavior", BindingFlags.Public | BindingFlags.Static) : null;
                object beh = p != null ? p.GetValue(null, null) : null;
                if (beh == null && t != null)
                {
                    var f = t.GetField("EnlistmentBehavior", BindingFlags.Public | BindingFlags.Static);
                    beh = f != null ? f.GetValue(null) : null;
                }
                if (beh == null) return false;
                var pe = beh.GetType().GetProperty("IsEnlisted", BindingFlags.Public | BindingFlags.Instance);
                return pe != null && pe.GetValue(beh, null) is bool b && b;
            }
            catch { return false; }
        }

        // ------------------------------------------------------------ save
        internal static string Export()
        {
            // MUSZTRA-j: piate pole - dlug o swicie (stary DLL czyta pola 0-3 i piate pomija; napis idzie przez SaveText.Sync - ArmouryBehavior "arm_nightrest")
            return Debt.ToString(CultureInfo.InvariantCulture) + ";" +
                   _restTonight.ToString(CultureInfo.InvariantCulture) + ";" +
                   (_credited ? "1" : "0") + ";" +
                   CampPromptMode.ToString(CultureInfo.InvariantCulture) + ";" +
                   DawnDebt.ToString(CultureInfo.InvariantCulture) + ";" +
                   _tbsSet.ToString(CultureInfo.InvariantCulture) + ";" +   // 311e: szoste pole - trening przed snem z menu obozu (-1 = wedlug MCM; stary DLL pole pomija)
                   _tbsDay.ToString(CultureInfo.InvariantCulture);          // 311e poprawka recenzji (3): siodme pole - doba switu ostatniego postoju (raz na dobe po wczytaniu)
        }

        internal static void Import(string data)
        {
            try
            {
                if (string.IsNullOrEmpty(data)) return;
                var parts = data.Split(';');
                if (parts.Length > 0) int.TryParse(parts[0], NumberStyles.Any, CultureInfo.InvariantCulture, out Debt);
                if (parts.Length > 1) float.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out _restTonight);
                _credited = parts.Length > 2 && parts[2] == "1";   // stary zapis (2 pola) = false
                CampPromptMode = 0;
                if (parts.Length > 3) int.TryParse(parts[3], NumberStyles.Any, CultureInfo.InvariantCulture, out CampPromptMode);
                if (CampPromptMode < 0 || CampPromptMode > 2) CampPromptMode = 0;
                Debt = Math.Max(0, Math.Min(3, Debt));   // stara skala szla do 5 - przytnij
                // MUSZTRA-j: dlug o swicie z piatego pola; stary zapis (bez pola) - dlug o swicie = dlug (jak ksiega AI: ResolveImport)
                int dd;
                DawnDebt = parts.Length > 4 && int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out dd) ? Math.Max(0, Math.Min(3, dd)) : Debt;
                // 311e: szoste pole - wybor z menu obozu; stary zapis (bez pola) albo zla wartosc = -1 (wedlug MCM)
                int tb;
                _tbsSet = parts.Length > 5 && int.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out tb) && tb >= 0 && tb <= TbsMax ? tb : -1;
                // 311e poprawka recenzji (3): siodme pole - doba ostatniego postoju; brak pola = long.MinValue (jak dotad)
                long td;
                _tbsDay = parts.Length > 6 && long.TryParse(parts[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out td) ? td : long.MinValue;
            }
            catch { }
        }

        // ------------------------------------------------------------ patche
        /// <summary>Tick ekranu mapy chodzi TAKZE na pauzie - klawisz O dziala w miejscu.</summary>
        internal static void MapFramePostfix()
        {
            try { OnTick(0f); } catch { }
            NightfallPendingFrame619();   // 619b: odlozone pytanie zmierzchu - karta tylko z klatki MapScreen (wlasny try)
            try { TentFrameWork(); }   // f9-predkosc: namioty AI po kilka na klatke (MapSpeedPerf)
            catch (Exception e) { _tentWorkStumbles++; if (_tentWorkStumbles <= 3 || _tentWorkStumbles % 1000 == 0) Log.Error("NightRest.TentFrameWork (potkniecie " + _tentWorkStumbles + ")", e); }
        }

        private static int _tentWorkStumbles;   // f9-predkosc: potkniecia pracy namiotow w klatce - log dlawiony (co klatke nie zalewa logu), funkcja dziala dalej

        internal static void ApplyAll(Harmony harmony)
        {
            try
            {
                var fails = new System.Collections.Generic.List<string>();   // E4 bledy: potkniecia per model (dotad catch {} bez sladu)
                int spd = PatchModels(harmony, typeof(PartySpeedModel), "CalculateFinalSpeed", "SpeedPostfix", "SpeedPostfixOtherName", fails);
                int mor = PatchModels(harmony, typeof(PartyMoraleModel), "GetEffectivePartyMorale", "MoralePostfix", "MoralePostfixOtherName", fails);

                // CampaignEvents.TickEvent staje razem z pauza - a gracz w miejscu
                // to pauza wlasnie. Dopinamy sie do klatki ekranu mapy (chodzi zawsze).
                var tMap = QuartermasterLaw.FindType("SandBox.View.Map.MapScreen");
                var mTick = tMap != null ? AccessTools.Method(tMap, "OnFrameTick") : null;
                if (mTick != null)
                    harmony.Patch(mTick, postfix: new HarmonyMethod(typeof(NightRest).GetMethod(
                        "MapFramePostfix", BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public)));

                _mapFrame619 = mTick != null;   // 619b: karta pytania zmierzchu tylko, gdy klatka mapy wpieta (inaczej stare okno z ticku godzinowego)
                Log.Info("Nocleg: kary snu wpiete (predkosc w " + spd + ", morale w " + mor + " modelach), "
                         + "klawisz O na klatce mapy: " + (mTick != null) + ".");
                if (fails.Count > 0)
                    Log.Info("Nocleg: kary snu NIE wpiete w " + fails.Count + " modelach: " + string.Join("; ", fails.ToArray()) + ".");
            }
            catch (Exception e) { Log.Error("NightRest.ApplyAll", e); }
        }

        /// <summary>
        /// Postfiks kary snu na kazda zadeklarowana metode modelu (pochodne w zaladowanych modach). E4 bledy (11.10): partia po pozycji (__0),
        /// wiec wpinamy tylko metody z MobileParty na pozycji 0; modele z partia nazwana inaczej niz "mobileParty" (dawna latka po nazwie ich nie
        /// obejmowala) dostaja postfiks *OtherName (wylacznik NightRestEveryModel). Potkniecie jednego modelu nie gasi reszty - trafia do "fails".
        /// </summary>
        private static int PatchModels(Harmony harmony, Type baseType, string method, string postfixName, string otherNamePostfixName,
                                       System.Collections.Generic.List<string> fails)
        {
            var post = new HarmonyMethod(typeof(NightRest).GetMethod(
                postfixName, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public))
            { priority = Priority.Last };
            var postOther = new HarmonyMethod(typeof(NightRest).GetMethod(
                otherNamePostfixName, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public))
            { priority = Priority.Last };
            int done = 0;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException rtle) { types = rtle.Types; }
                catch { continue; }
                foreach (var t in types)
                {
                    if (t == null || t.IsAbstract || !baseType.IsAssignableFrom(t)) continue;
                    try
                    {
                        var m = t.GetMethod(method, BindingFlags.Public | BindingFlags.NonPublic |
                                                    BindingFlags.Instance | BindingFlags.DeclaredOnly);
                        if (m == null || m.IsAbstract) continue;
                        var ps = m.GetParameters();
                        if (ps.Length < 1 || ps[0].ParameterType != typeof(MobileParty))
                        {
                            fails.Add(t.Name + "." + method + " (bez MobileParty na pozycji 0)");
                            continue;
                        }
                        harmony.Patch(m, postfix: ps[0].Name == "mobileParty" ? post : postOther);
                        done++;
                    }
                    catch (Exception e) { fails.Add(t.Name + "." + method + " (" + e.Message + ")"); }
                }
            }
            return done;
        }
    }
}
