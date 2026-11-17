using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using Armoury.Villages;
using InformationManager = TaleWorlds.Library.InformationManager;
using InquiryData = TaleWorlds.Library.InquiryData;

namespace Armoury
{
    /// <summary>
    /// E7/R1 (235, PLAN 7.11 a, R15; projekt etapu 7 v2 rozdz. 3 "E7/R1"; RB = docs/PROJEKT-RABUNEK-OSADA-PO-OSADZIE-2026-10-07.md po poprawkach K1-K12) -
    /// RABUNEK OSADA PO OSADZIE DLA AI. Wies na mapie to okreg (n osad po ok. DistrictSettlementPeople ludzi - ksiega wiosek E4/11). Dotad gra konczyla rabunek
    /// po ok. 2.4 doby bez wzgledu na sile napastnika i dawala zloto za hearth oraz towar "z produkcji" i "zwykly lup" z niczego. Odtad (AI; rabunki z graczem - punkt GRACZ nizej, E7/R2):
    ///  - PRZEJECIE LUPIENIA: prefiks Priority.First na RaidEventComponent.Update (G :160) zwraca false w fazie lupienia (DefenderSide.TroopCount == 0, G :162).
    ///    Decyzja "rabunek prowadzi R1" zapada RAZ, w pierwszym wywolaniu prefiksu (przed Devastation.RaidPrefix i oknem W6): klucz RaidBySettlementEnabled,
    ///    wies objeta spustoszeniem (Devastation.Covers), wodzem jest partia ruchoma (od E7/R2 takze gracz i zdarzenie gracza). Prefiksy void po naszym false biegna dalej (Harmony
    ///    AffectsOriginal) - stad straznik Owns na gorze Devastation.RaidPrefix i SmallGold.RaidPre.
    ///  - KROK = m osad: m = min(Z, max(1, N / D)), Z = floor(Room / S_v) osad w zasiegu (Room E4/5 - pulap i dno 11 hearth), S_v = ludzie okregu / n,
    ///    D = RaidDetachmentMen. Postep w ludziach przeszukanych: += R x N x f x u x dt (R = DevastationPerRaiderDay, N = napastnicy na biezaco, f = mnoznik
    ///    modelu rabunku (perki BK, BKROT, NavalDLC - iloraz ResultNumber / BaseNumber), u = Room / zasieg na poczatku kroku, nie mniej niz UFloor - straznik
    ///    przeciw rabunkowi "na wieki" w okregu prawie wypalonym, licznik w linii). Punkty osady = punkty startu x (1 - 0.99 x postep) - w kroku nigdy 0 (K1).
    ///  - LUDZIE: co 5% kroku Devastation.StrikePeople - ten sam rdzen co Strike (PeopleBook.Move, zabici / las / uchodzcy, Famine.Burn, VillageBook.OnStrike
    ///    z kluczem sesji rs.Comp) i TEN SAM stan rabunku E4/5 (Devastation.StateOf): jency E4/9 przy koncu rabunku, nekromancja Innych (RaidDead), ksiega wiosek.
    ///  - JEDZENIE (K4): przy kazdym uderzeniu napastnicy dostaja ze spichlerza okregu (Famine.Take) zboze rowne swemu zuzyciu za ten czas (20 racji za sztuke).
    ///  - AI: jeden krok na sesje, potem koniec tak jak gra (G :307-313): punkty 0, AttackerVictory (setter internal - delegat), finish, SetLevelMaskIsDirty ->
    ///    OnBeforeFinalize: Looted -> RaidCompleted (jeden na sesje). RaidDamage = postep kroku w kazdym ticku (kara relacji gry, K3; 1 po pelnym kroku).
    ///    CZUJNOSC: po pelnym kroku wies zostaje Looted bez leczenia ceil(1 + 100 x d) dob (d = trafieni sesji / ludzie okregu), najwyzej RaidAlertMaxDays -
    ///    prefiks VillageHealCampaignBehavior.DailyTickSettlement tylko odklada leczenie (milicji nie rusza: +20 przy odbudowie zamyka E4/8).
    ///  - LUP tylko z zasobow wsi, raz na sesje (koniec kroku albo przerwanie - za zrobiona czesc): udzial s = trafieni sesji / ludzie w domu na starcie; zloto
    ///    s x kiesa wsi TA SAMA funkcja platnika co E5/A7 (SmallGold.PayRaidLoot -> LootPayer); towar s z magazynu wsi (Settlement.ItemRoster): konie i zywy
    ///    inwentarz ida z napastnikiem, reszta wedlug wolnego udzwigu taboru (najcenniejsze na kilogram najpierw), czego nie uniesie - "spalone w rabunku"
    ///    (ksiega towarow 146 FRaid, ArmsBook KRaid). Zadnego zlota za hearth, towaru "z produkcji" ani "zwyklego lupu" (G :176-188, :272-301 - z niczego).
    ///    OnItemsLooted jak oryginal (sluchacze tylko w grze - ROT, BKROT, BEE, DTE, NavalDLC nie sluchaja).
    ///  - NIEZALEZNY BILANS (v2, R1-test): wokol kazdej operacji pomiar kiesy wodza i wsi, magazynu wsi, rosterow napastnikow i spichlerza - linia podaje roznice.
    ///  - GRACZ (E7/R2, 236, PLAN 7.11 b; projekt etapu 7 v2 rozdz. 3 "E7/R2", RB rozdz. 4 i K1/K2/K10): rabunek ze zdarzeniem gracza prowadzi ta sama regula.
    ///    Wodzem jest AI (gracz w armii AI albo dolaczyl do rabunku) - regula AI: jeden krok i koniec gry (punkty 0, AttackerVictory, finish); zdarzenia gracza
    ///    MapEvent.Update nie konczy sam (G MapEvent.cs:1040-1044) - konczy je konsekwencja menu oczekiwania gry "raiding_village" przy pasku 100% (G GameMenu.cs:234-238
    ///    -> PlayerEncounter.Finish), dokladnie jak pelny rabunek w grze; do tego czasu prefiks trzyma finish (ss.Done). Wodzem jest GRACZ (sam albo jako wodz armii):
    ///    po kazdym pelnym kroku lup kroku (udzial s = trafieni kroku / ludzie w domu na poczatku kroku) i - przy kluczu RaidPlayerStepPopup - stan "czeka na decyzje":
    ///    punkty stoja na 1% punktow startu (pasek 99% - gra NIE wola konsekwencji menu, K1), a postfiks ticku menu (wait_menu_raiding_village_on_tick) otwiera
    ///    okienko InformationManager.ShowInquiry z pauza (wzorzec NightRest: flaga, okienko z ticku; pauza = MapState dostaje OnIdleTick, ani menu, ani kampania
    ///    nie tykaja): ilu trafiono, zabito, pojmano (plan E4/9), ilu ucieklo, lup, spichlerz, ile osad wioski stoi. "Raid the next settlement (about N days)"
    ///    (takze Escape - odwracalne, "End Raiding" jest zawsze w menu) - nowy krok od pelnych punktow (ten sam Plan co pierwszy krok); "End the raid" (takze Enter)
    ///    - koniec gry jak u AI. Okienko ustawia TYLKO wybor w sesji; wykonuje go prefiks kroku w najblizszym ticku kampanii (oryginal Update dalej nie biegnie).
    ///    Okreg bez osad w zasiegu - okienko z samym "End the raid". Opcja gry "End Raiding" (ta sama metoda co konsekwencja menu - G :99-100; isLeave, wiec gra
    ///    robi EndWait PRZED konsekwencja - K2): prefiks void na wait_menu_end_raiding_on_consequence przy >= 1 spalonej osadzie zamyka sesje jak "End the raid"
    ///    (czesc biezacego kroku rozliczona, punkty 0, AttackerVictory) i ZAWSZE przepuszcza oryginal (PlayerEncounter.Finish -> wies Looted, czujnosc) - bez wlasnego
    ///    StartWait i bez zadnego SwitchToMenu (CLAUDE.md 7); przy 0 osadach - gra (odwolany, wies Normal, czesc kroku w ksiedze). Po wczytaniu gra sama wznawia
    ///    oczekiwanie (GameMenuVM.Refresh -> RunWaitMenuCondition -> StartWait), sesja wraca z zapisu ze stanem decyzji i liczbami kroku, okienko otwiera sie znowu.
    ///    Klucz zdjety albo latki okienka niewpiete - gracz jak AI (jeden krok i koniec). Wyjatek okienka liczony; po MaxStumbles nieudanych prob - koniec jak AI.
    ///  - PAMIEC KROKU (580, RaidKeepsStepProgress): wodz AI mysli co godzine (AiPartyThinkBehavior.PartyHourlyAiTick, ROT AIThinkPatch - ta sama regula) i konczy
    ///    rabunek (FinalizeEvent), gdy najlepsza mysl nie jest rabunkiem tej wsi (u armii brak oferty w trakcie - 580b w LocalFront334e; takze odsiecz, spojnosc,
    ///    pokoj, gracz "End Raiding" przy 0 osadach). Przerwany krok (EndPre) zostawia przy wsi zrobiona czesc dla tej samej frakcji
    ///    do Today + RaidAlertMaxDays; nastepna sesja zaczyna pierwszy krok od niej (Prog = Struck = Done0, bez ponownego uderzenia), lup i RaidDamage licza tylko
    ///    przyrost (DmgOf w ticku, u w Loot), punkty osady w skali poprzedniej sesji (Hp0 z pamieci, nigdy wyzej niz teraz). Pelny krok skresla pamiec wsi. Zapis k:.
    ///    Recenzja 580: kara relacji gry idzie TYLKO przy AttackerVictory (CharacterRelationCampaignBehavior.OnRaidCompleted: winnerSide != Attacker -> nic),
    ///    przerwana sesja nie placi nic - pelny krok (Win, PlayerStepDone) placi pelne RaidDamage 1 takze po wznowieniu.
    /// Zapis: sekcje r: (sesje) i c: (czujnosc) klucza arm_district przez VillageBook.Export/Import (brak = sesja od nowa z punktow gry). Wyjatek per sesja liczony;
    /// po MaxStumbles w jednej sesji - sesja oddana grze (bez globalnego wylacznika, CLAUDE.md 7). Reset w konstruktorze ArmouryBehavior.
    /// </summary>
    internal static partial class DistrictRaid
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const double PointsKeep = 0.99;          // punkty osady w kroku: start x (1 - 0.99 x postep) - zero tylko na koniec sesji (K1)
        private const int Chunks = 20;                   // uderzenie StrikePeople co 5% kroku
        private const double RationsPerGrain = 20.0;     // skala zolnierza: 1 sztuka jedzenia = 20 czlowieko-dni (gra: zuzycie partii = ludzie / 20 na dobe; PROJEKT-GLOD 1.6)
        private const double UFloor = 0.25;              // najnizsze u kroku (okreg prawie wypalony: krok najwyzej 4x dluzszy niz w swiezym okregu zamiast setek dob)
        private const int MaxStumbles = 3;               // potkniec jednej sesji, po ktorych oddajemy ja grze
        private const int MaxDaysList = 40;              // dni na osade w linii doby (lista do mediany okna w sprawdz_logi)
        private const int ChoiceNext = 1, ChoiceEnd = 2; // E7/R2: wybor gracza z okienka (0 = jeszcze nie wybral)
        private const int FieldsR1 = 19, FieldsR2 = 31;  // pola wpisu sesji w zapisie: E7/R1 i z krokiem gracza (E7/R2)
        private const int FieldsR3 = 34;                 // 580: + Done0, DmgOff, HitPrev (krok wznowiony z pamieci wsi)
        private const int FieldsR4 = 35;                 // 609-lup: + LD0 (doby lupienia na poczatku biezacego kroku - wiele krokow AI)
        private const int LoopDays = 10, LoopStarts = 5; // 580: petla = ta sama para wodz-wies >= 5 startow rabunku w 10 dobach (linia doby)

        internal static bool On { get { var s = Settings.Current; return s != null && s.RaidBySettlementEnabled && _ready; } }
        /// <summary>E7/R2: okienko gracza po kazdej osadzie czynne (klucz i obie latki menu); nieczynne = gracz jak AI (jeden krok i koniec).</summary>
        internal static bool PopupOn { get { var s = Settings.Current; return s != null && s.RaidPlayerStepPopup && _popupReady; } }
        /// <summary>m97-wioski (Jeff 20.10: "pladrowanie wioski trzeba robic kazda osobno, nie tak, ze robi sie to z glownej"): rabunek wsi gry, ktory prowadzi gracz, pali tylko
        /// osady wsi gry - wioski poboczne gracz rabuje osobno z ich menu (SideVillageVisit). Klucze RaidBySettlementEnabled i SideVillagesEnterable; AI bez zmian.</summary>
        internal static bool PlayerMainOnly { get { return On && SideVillageVisit.On; } }
        /// <summary>609-lup A: lord AI rabuje krok po kroku (decyzja na koncu kroku - AiGoesOn). Off = 275 (jeden krok i koniec).</summary>
        internal static bool AiStepsOn { get { var s = Settings.Current; return s != null && s.RaidAiContinueSteps; } }
        /// <summary>609-lup B: udzial lupu z osad w zasiegu (ReachShare). Off = 275 (udzial trafionych s0).</summary>
        internal static bool ReachOn { get { var s = Settings.Current; return s != null && s.RaidLootByReach; } }
        /// <summary>609-lup C: zboze ze spichlerza do taboru do wolnego udzwigu (LootGrain). Off = 275 (tylko to, co zjedza).</summary>
        internal static bool FoodOn { get { var s = Settings.Current; return s != null && s.RaidFoodToCapacity; } }

        internal sealed class Sess
        {
            public RaidEventComponent Comp; public Village V; public Devastation.RaidState Rs;
            public bool Started, Done, Restored, BurnedOut, UClamped, Lord, LootGiven;
            public float Hp0 = 1f;
            public double Prog, Work, M, U, L0, Home0, Sv;   // postep i praca kroku w ludziach przeszukanych
            public double Struck;                            // ludzie kroku juz oddani do StrikePeople
            public double Hit, Dead, Fled, Ref;              // wynik uderzen tej sesji
            public double PdPend, EatDays, LootDays;         // osobodni od uderzenia, doby od posilku, doby lupienia razem
            public double StartH = double.NaN;               // 578: godzina kampanii poczatku kroku (Start) - doby zegara kroku z nocnym postojem (linia doby); bez zapisu
            public double F = 1.0;                           // ostatni znany mnoznik tempa z modelu rabunku
            public int Stumbles;
            // E7/R2 (236): krok po kroku u gracza. Liczby S* dotycza BIEZACEGO kroku (u AI jedyny krok = sesja): udzial lupu kroku i tresc okienka
            public bool Player, Ask, Shown;                  // wodzem jest gracz; pelny krok czeka na decyzje gracza; okienko tego kroku juz raz otwarte
            public int Choice, Steps, AskFails;              // wybor z okienka; pelne kroki sesji z osadami; nieudane proby okienka w tym kroku
            public double Settl;                             // osady spalone w pelnych krokach sesji
            public double SHit, SDead, SFled, SRef, SCap;    // trafieni, zabici, las, uchodzcy, plan pojmanych (E4/9) kroku
            public double SFoodBurn, SFoodEat;               // racje spichlerza spalone przy uderzeniach / zjedzone przez napastnikow w kroku (tylko sesja gracza)
            public long SGold, STake, SBurn;                 // lup kroku: zloto z kiesy wsi, sztuki zabrane, sztuki spalone w rabunku
            // m97-wioski: MainOnly - krok gracza pali tylko osady wsi gry (klucz SideVillagesEnterable; wioski poboczne rabuje sie osobno); Fid - frakcja napastnika
            // (wioski, ktore zaplacily jej okup, poza planem i lancuchem). Bez zapisu - Decide liczy od nowa po wczytaniu.
            public bool MainOnly; public string Fid;
            // 362: udzial wsi gry w ludziach okregu w domu na poczatku sesji gracza z MainOnly (skrytki: S x udzial - kiesa wspolna dla okregu, wioski poboczne
            // rabuje sie osobno, jak w SideVillageVisit); NaN - nie policzony (AI, po wczytaniu) - Loot liczy wtedy teraz
            public double CacheSh = double.NaN;
            // 580 (RaidKeepsStepProgress): krok wznowiony z pamieci wsi. Done0 - ludzie przeszukani w poprzednich sesjach, wniesieni do BIEZACEGO kroku (juz uderzeni,
            // lup za nich wydany wtedy - lup i RaidDamage w ticku licza tylko przyrost ponad Done0); DmgOff - ta czesc kroku jako ulamek (RaidDamage w ticku = q - DmgOff:
            // tempo rabunku gry AiMilitaryBehavior = RaidDamage / doby tej sesji; kara relacji po pelnym kroku zawsze 1 - recenzja 580, przerwanie kary nie placi;
            // NextStep zeruje); HitPrev - trafieni poprzednich sesji (tylko dlugosc czujnosci). Zapis w polach 32-34 wpisu r:.
            public double Done0, DmgOff, HitPrev;
            public bool Resumed;                             // krok wznowiony z pamieci w tej sesji gry (bez dni zegara - przerwa miedzy sesjami nie jest praca)
            public string PairKey;                           // 580: para wodz-wies (licznik petli startow)
            // 588 (PlayerRaidSummary): podsumowanie rabunku gracza - sumy CALEJ sesji (S* to biezacy krok). Bez zapisu: po wczytaniu liczby od wczytania (Restored).
            public bool PlayerIn, Lost, HaltPrev;            // gracz w armii napastnika (wodzem AI); napastnik przegral / przerwany walka; poprzedni tick stal na noc
            public double Purse0 = double.NaN;               // kiesa wsi na poczatku sesji (Decide; NaN - nie odczytana, wtedy przy pierwszym lupie)
            public double SessH0 = double.NaN;               // godzina kampanii poczatku sesji (doby zegara)
            public double TFoodEat, TFoodBurn;               // racje spichlerza zjedzone / spalone w sesji
            public long TGold, TPort, TTake, TTakeVal, TBurn, TMine;   // zloto z kiesy wsi, z nabrzeza portu (WW1), sztuki do taborow (wartosc), spalone, do taboru gracza
            public int Nights;                               // noce postoju (577/578) w sesji
            public bool SumsRestored;                        // 588 recenzja: sumy sesji odtworzone z sekcji s: zapisu (bez niej po wczytaniu - od wczytania)
            // 609-lup: krok po kroku u AI, udzial z zasiegu, zboze do taboru
            public bool StepCounted;                         // biezacy krok AI juz policzony w linii doby (RaidAiContinueSteps liczy na koncu kroku, nie w EndFin); bez zapisu
            public double LD0;                               // LootDays na poczatku biezacego kroku (dni na osade kroku przy wielu krokach AI); zapis pole 35 wpisu r:
            public double SR = double.NaN;                   // udzial lupu ostatniego kroku (sR - linia 588); bez zapisu
            public double Store0 = double.NaN;               // sztuki w magazynie wsi na poczatku sesji (towar % magazynu w linii doby); bez zapisu
            public long TStoreOut, THerd;                    // sesja: sztuki z magazynu wsi (do taborow + spalone); zwierzeta ze stada do taboru (588: "bez stada" tylko przy 0) - THerd w s:
            public double TGrain, TGrainBurn;                // sesja: zboze do taboru (szt.), racje spalone z udzialu 609 ponad spalone przy uderzeniach; bez zapisu
            public bool Watch { get { return Player || PlayerIn; } }
        }

        /// <summary>580: zrobiona czesc przerwanego kroku zapamietana przy wsi (id wsi gry) - nastepna sesja TEJ SAMEJ frakcji zaczyna od niej. Zapis k: w arm_district.</summary>
        private sealed class Mem { public string Fid; public int End; public double Done, Hp0, LootDays, Hit; }

        /// <summary>580: starty rabunku jednej pary wodz-wies (doby kampanii) - linia doby pokazuje petle (>= LoopStarts startow w LoopDays dob). Bez zapisu.</summary>
        private sealed class Pair { public readonly List<double> Starts = new List<double>(); public string Who, Where; public int Resumed; }

        internal sealed class EndCtx { public Sess Ss; public long Cap0; public double RaidDead; }

        /// <summary>Plan kroku przy stanie okregu teraz (Start i szacunek "about N days" okienka E7/R2 - jedna arytmetyka).</summary>
        private struct StepPlan { public double M, Work, U, L, Home, Sv, Open; public bool BurnedOut, UClamped; }   // 609-lup: Open - ludzie w domu w pasmie zasiegu (udzial lupu)

        private static readonly Dictionary<RaidEventComponent, Sess> _sess = new Dictionary<RaidEventComponent, Sess>();
        private static readonly HashSet<RaidEventComponent> _notMine = new HashSet<RaidEventComponent>();
        private static readonly Dictionary<string, string> _pendingR = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _pendingS = new Dictionary<string, string>(StringComparer.Ordinal);   // 588 recenzja: sumy podsumowania gracza z zapisu (s:)
        private static readonly Dictionary<string, int> _alert = new Dictionary<string, int>(StringComparer.Ordinal);   // id wsi -> doba konca czujnosci
        private static readonly Dictionary<string, Mem> _mem = new Dictionary<string, Mem>(StringComparer.Ordinal);    // 580: id wsi -> zrobiona czesc przerwanego kroku
        private static readonly Dictionary<string, Pair> _pairs = new Dictionary<string, Pair>(StringComparer.Ordinal); // 580: wodz|wies -> starty (petle)
        private static int _dMemSaved, _dMemResumed, _dMemOther, _dMemExpired, _dMemDropped, _dMemOff;
        private static double _dMemSavedWork, _dMemResumedWork, _dMemCut, _dMemQ0;
        private static int _pendingDays;
        private static bool _ready;
        /// <summary>577: prefiks kroku rabunku (UpdatePrefix) wpiety - bez niego postoj nocny przy rabunku nie zaczyna sie (NightRest.RaidHaltFrame).</summary>
        internal static bool UpdWired { get; private set; }
        private static long _dHaltTicks, _dHaltTicksAi;   // 577: tykniecia rabunku zatrzymane postojem nocnym gracza; 578: lordow AI (linia doby)
        private static readonly List<double> _dWallPer = new List<double>();   // 578: doby ZEGARA na osade krokow lordow AI (z nocami) - obok dob pracy (_dDaysPer)
        private static Action<Settlement, float> _setHp;
        private static Action<RaidEventComponent, float> _setDmg;
        private static Action<MapEvent, BattleState> _setBs;

        // liczniki doby
        private static int _dEnded, _dSteps, _dInterrupted, _dReleased, _dBurnedOut, _dUClamped, _dStarted, _dRestored, _dStrikes, _dAlertNew, _dHealHeld, _dAbandoned, _dStumbles;
        private static double _dSettl, _dHit, _dDead, _dFled, _dRef, _dRaidDead, _dCheckDead;
        private static long _dCap, _dGold, _dTake, _dTakeValue, _dBurn, _dBurnValue, _dEat;
        private static double _dBal1, _dBal2, _dBal3;
        private static long _dTicks;
        private static readonly List<double> _dDaysPer = new List<double>();
        private static readonly HashSet<string> _errSites = new HashSet<string>();
        private static readonly List<string> _wired = new List<string>(), _missing = new List<string>();
        private static bool _offLogged;

        // E7/R2 (236): okienko gracza. _ask = sesja gracza czekajaca na decyzje (zdarzenie gracza jest jedno naraz) - tick menu w zwyklej klatce konczy na null
        private static Sess _ask;
        private static bool _askOpen, _popupReady;
        private static readonly List<string> _wired2 = new List<string>(), _missing2 = new List<string>();
        private static int _dPStarted, _dPEnded, _dPWon, _dPCalled, _dPBroken, _dPSteps, _dAsk, _dShown, _dShownAgain, _dNoNext, _dNext, _dEndPopup, _dEndMenu, _dEndMenu0, _dAutoEnd, _dAskFail;
        private static double _dPSettl;

        // 609-lup: liczniki doby (kroki AI, udzial sR, zloto i towar jako czesc kiesy / magazynu sesji, zboze do taboru)
        private static int _dAiNext, _dAiStopBurned, _dAiStopFull, _dAiStopThreat, _dAiStopRelief, _dAiEndMid, _dAiSess;
        private static readonly List<double> _dAiStepsPer = new List<double>(), _dSRList = new List<double>(), _dGoldPct = new List<double>(), _dStorePct = new List<double>();
        private static long _dGrainTab;
        private static double _dGrainBurn;

        internal static void Reset()
        {
            _sess.Clear(); _notMine.Clear(); _pendingR.Clear(); _pendingS.Clear(); _alert.Clear(); _mem.Clear(); _pairs.Clear(); _pendingDays = 0; _offLogged = false;
            _ask = null; _askOpen = false; _stepPending619 = null; _stepCardSess619 = null; _stepPaused619 = false;
            try { RaidCard619.Reset(); } catch (Exception e) { Log.Error("RaidCard619.Reset", e); }   // 619c: historia rabunkow i karta konca od nowa (wczytanie - Import w SyncData)
            lock (_errSites) _errSites.Clear();
            NewDay();
        }

        private static void NewDay()
        {
            _dEnded = _dSteps = _dInterrupted = _dReleased = _dBurnedOut = _dUClamped = _dStarted = _dRestored = _dStrikes = _dAlertNew = _dHealHeld = _dAbandoned = _dStumbles = 0;
            _dSettl = _dHit = _dDead = _dFled = _dRef = _dRaidDead = _dCheckDead = 0.0;
            _dCap = _dGold = _dTake = _dTakeValue = _dBurn = _dBurnValue = _dEat = 0;
            _dBal1 = _dBal2 = _dBal3 = 0.0;
            _dTicks = 0; _dHaltTicks = 0; _dHaltTicksAi = 0;
            _dDaysPer.Clear(); _dWallPer.Clear();
            _dPStarted = _dPEnded = _dPWon = _dPCalled = _dPBroken = _dPSteps = _dAsk = _dShown = _dShownAgain = _dNoNext = _dNext = _dEndPopup = _dEndMenu = _dEndMenu0 = _dAutoEnd = _dAskFail = 0;
            _dPSettl = 0.0;
            _dMemSaved = _dMemResumed = _dMemOther = _dMemExpired = _dMemDropped = _dMemOff = 0;
            _dMemSavedWork = _dMemResumedWork = _dMemCut = _dMemQ0 = 0.0;
            _dAiNext = _dAiStopBurned = _dAiStopFull = _dAiStopThreat = _dAiStopRelief = _dAiEndMid = _dAiSess = 0;
            _dAiStepsPer.Clear(); _dSRList.Clear(); _dGoldPct.Clear(); _dStorePct.Clear();
            _dGrainTab = 0; _dGrainBurn = 0.0;
        }

        /// <summary>580: RaidDamage w TICKU tej sesji - bez czesci kroku wniesionej z pamieci (gra liczy z niego tempo rabunku: RaidDamage / doby tej sesji).
        /// Bez wznowienia (DmgOff 0) dokladnie jak dotad: po >= 1 pelnym kroku gracza 1, inaczej postep kroku q. Recenzja 580: NIE do kary relacji - przerwana sesja
        /// kary nie placi (wynik Defender), wiec pelny krok (Win, PlayerStepDone) ustawia 1 wprost.</summary>
        private static float DmgOf(Sess ss, double q)
        {
            double off = Clamp01(ss.DmgOff);
            return (float)Clamp01(ss.Steps > 0 ? 1.0 - off : q - off);
        }

        private static void Stumble(string where, Exception e)
        {
            _dStumbles++;
            bool first;
            lock (_errSites) first = _errSites.Add(where);
            if (first) Log.Error("DistrictRaid." + where, e);
        }

        private static int Today() { return (int)CampaignTime.Now.ToDays; }
        private static double Clamp01(double x) { return double.IsNaN(x) ? 0.0 : (x < 0.0 ? 0.0 : (x > 1.0 ? 1.0 : x)); }
        private static string F(double x, string f) { return x.ToString(f, Inv); }

        private static double TickDays()
        {
            // czas tego tykniecia mapy - ten sam, z ktorego gra liczy postep rabunku (DefaultRaidModel.CalculateHitDamage)
            try { double d = CampaignTime.DeltaTime.ToDays; return d > 0.0 && d < 1.0 ? d : 0.0; }
            catch (Exception e) { Stumble("TickDays", e); return 0.0; }
        }

        /// <summary>Czy rabunek prowadzi R1 (Devastation.RaidPrefix/EndPrefix, SmallGold.RaidPre - straznik przeciw podwojnemu liczeniu).</summary>
        internal static bool Owns(RaidEventComponent r)
        {
            return r != null && _sess.Count > 0 && _sess.ContainsKey(r);
        }

        // ------------------------------------------------------------ decyzja (raz na rabunek)
        private static Sess Decide(RaidEventComponent comp)
        {
            Sess ss;
            if (_sess.TryGetValue(comp, out ss)) return ss;
            if (_notMine.Contains(comp)) return null;
            bool mine = false, player = false;
            string fid = null, lid = null, lname = null;
            Village v = null;
            try
            {
                var c = Campaign.Current;
                var me = comp.MapEvent;
                var st = comp.MapEventSettlement;
                v = st != null ? st.Village : null;
                float per;
                var s = Settings.Current;
                // R = 0 dalby krok bez konca (postep stoi) - wtedy rabunek gry pod E4/5
                // E7/R2: zdarzenie gracza tez (wodz AI - regula AI, wodz gracz - krok po kroku z okienkiem)
                if (On && s.DevastationPerRaiderDay > 0f && c != null && c.GameStarted && me != null && v != null && Devastation.Covers(v, out per))
                {
                    var att = comp.AttackerSide;
                    var lp = att != null ? att.LeaderParty : null;
                    var mp = lp != null ? lp.MobileParty : null;
                    mine = mp != null;
                    player = mp != null && mp == MobileParty.MainParty;
                    try { var lf = lp.MapFaction; fid = lf != null ? lf.StringId : null; } catch { fid = null; }   // m97-wioski: ochrony wiosek po okupie
                    if (mp != null) { lid = mp.StringId; try { lname = mp.Name != null ? mp.Name.ToString() : lid; } catch { lname = lid; } }   // 580: petle startow
                }
            }
            catch (Exception e) { mine = false; Stumble("Decide", e); }
            if (!mine) { _notMine.Add(comp); return null; }
            ss = new Sess { Comp = comp, V = v, Player = player, Fid = fid, MainOnly = player && PlayerMainOnly };
            if (!player) { try { ss.PlayerIn = PlayerInSide(comp); } catch { ss.PlayerIn = false; } }   // 588: gracz w cudzej armii
            ss.Rs = Devastation.StateOf(comp, v, true);           // TEN SAM stan rabunku E4/5 (v2): jency E4/9, Inni, klucz sesji ksiegi wiosek
            _sess[comp] = ss;
            _dStarted++;
            try { Restore(ss); } catch (Exception e) { Stumble("Restore", e); }
            if (!ss.Restored) { try { NoteStart(ss, lid, lname); } catch (Exception e) { Stumble("NoteStart", e); } }
            SumBegin(ss);                                         // 588: kiesa wsi i zegar na poczatku sesji (po wczytaniu - od wczytania)
            if (ss.Watch) SnapNote619(ss);                        // 619c: migawka taboru gracza (karta konca, Show goods)
            if (!ss.Restored) { try { ss.Store0 = Pieces(v.Settlement.ItemRoster); } catch { ss.Store0 = double.NaN; } }   // 609-lup: towar % magazynu (linia doby)
            if (ss.Player && ss.Ask && !ss.Done) _ask = ss;       // E7/R2: wczytanie w stanie decyzji - tick menu otworzy okienko znowu
            return ss;
        }

        /// <summary>Sesja oddana grze (potkniecia): czesc kroku rozliczona, lup za zrobiona czesc; dalej rabunek gry pod E4/5 (ten sam stan rabunku).</summary>
        private static void Release(Sess ss, RaidEventComponent comp)
        {
            try
            {
                if (ss.Started && !ss.Done)
                {
                    double rest = Math.Min(ss.Prog, ss.Work) - ss.Struck;
                    if (rest > 1e-9) StrikeChunk(ss, rest, comp);
                    Loot(ss, comp);
                }
            }
            catch (Exception e) { Stumble("Release", e); }
            _sess.Remove(comp);
            _notMine.Add(comp);
            _dReleased++;
        }

        // ------------------------------------------------------------ 580: pamiec przerwanego kroku i petle startow
        /// <summary>580: start rabunku pary wodz-wies (nowa sesja, nie z zapisu) - do licznika petli w linii doby. Okno LoopDays, stare starty wypadaja.</summary>
        private static void NoteStart(Sess ss, string lid, string lname)
        {
            var st = ss.V != null ? ss.V.Settlement : null;
            if (lid == null || st == null || st.StringId == null) return;
            string key = lid + "|" + st.StringId;
            Pair p;
            if (!_pairs.TryGetValue(key, out p)) { p = new Pair(); _pairs[key] = p; }
            double now = CampaignTime.Now.ToDays;
            p.Starts.RemoveAll(d => d < now - LoopDays);
            p.Starts.Add(now);
            p.Who = lname ?? lid;
            try { p.Where = st.Name != null ? st.Name.ToString() : st.StringId; } catch { p.Where = st.StringId; }
            ss.PairKey = key;
        }

        /// <summary>
        /// 580: przerwany krok (EndPre, sesja zaczeta, nie zakonczona) - zrobiona czesc kroku zostaje przy wsi dla tej samej frakcji (Fid) do doby Today + RaidAlertMaxDays.
        /// Zrobiona czesc = min(Prog, Work) - razem z czescia wniesiona z pamieci (Done0), bo krok jest jeden. Ludzie juz uderzeni (EndPre rozlicza reszte przed nami),
        /// lup za nia wydany - wznowienie go nie powtarza (Loot liczy tylko przyrost); kara relacji przerwania nie dotyczy (wynik Defender) - placi pelny krok.
        /// Okreg wypalony / krok bez pracy / krok juz zaliczony (stan decyzji gracza) - nic do pamietania.
        /// </summary>
        private static void Remember(Sess ss)
        {
            var s = Settings.Current;
            if (s == null || !s.RaidKeepsStepProgress || ss.BurnedOut || !(ss.Work > 0.0)) return;
            var st = ss.V != null ? ss.V.Settlement : null;
            if (st == null || BadId(st.StringId) || BadId(ss.Fid)) return;
            // recenzja 580: krok juz zaliczony (stan decyzji gracza E7/R2 albo pelny postep) - nie pamietac, inaczej nastepna sesja spali wies bez pracy
            if (ss.Ask || ss.Prog >= ss.Work - 1e-9) return;
            double done = Math.Min(ss.Prog, ss.Work);
            if (!(done > 1e-6)) return;
            int days = Math.Max(1, Math.Min(60, s.RaidAlertMaxDays));
            // recenzja 580: po >= 1 pelnym kroku gracza sumy sesji (Hit, LootDays) obejmuja kroki juz spalone - pamiec bierze tylko biezacy krok
            // (trafieni kroku SHit; dob lupienia kroku nie liczymy osobno - 0, mediana dni na osade i tak liczy tylko AI)
            bool later = ss.Steps > 0;
            _mem[st.StringId] = new Mem { Fid = ss.Fid, End = Today() + days, Done = done, Hp0 = ss.Hp0, LootDays = later ? 0.0 : ss.LootDays, Hit = later ? ss.SHit : ss.Hit + ss.HitPrev };
            _dMemSaved++; _dMemSavedWork += Math.Max(0.0, done - ss.Done0);
        }

        /// <summary>
        /// 580: poczatek PIERWSZEGO kroku nowej sesji (Start, po Plan): pamiec tej wsi tej samej frakcji -> krok zaczyna od zrobionej czesci (Prog = Struck = Done0 -
        /// bez ponownego uderzenia), doby lupienia dodane (mediana dni na osade liczy caly krok), punkty osady w skali poprzedniej sesji (Hp0 z pamieci, nigdy wyzej niz
        /// punkty teraz - leczenie miedzy sesjami nie podnosi paska). Pamiec innej frakcji zostaje (ta frakcja moze wrocic). Krok mniejszy niz pamiec (okreg sie
        /// skurczyl) - Done0 = Work (krok konczy sie w pierwszym ticku), nadwyzka w linii jako "przycieta".
        /// </summary>
        private static void TryResume(Sess ss)
        {
            var s = Settings.Current;
            if (_mem.Count == 0 || s == null) return;
            var st = ss.V != null ? ss.V.Settlement : null;
            Mem m;
            if (st == null || st.StringId == null || !_mem.TryGetValue(st.StringId, out m)) return;
            if (!s.RaidKeepsStepProgress) { _dMemOff++; return; }
            if (m.End <= Today()) { _mem.Remove(st.StringId); _dMemExpired++; return; }
            if (ss.Fid == null || !string.Equals(m.Fid, ss.Fid, StringComparison.Ordinal)) { _dMemOther++; return; }
            _mem.Remove(st.StringId);
            if (ss.BurnedOut || !(ss.Work > 0.0)) { _dMemCut += m.Done; return; }
            double d = Math.Min(m.Done, ss.Work);
            if (!(d > 0.0)) return;
            _dMemCut += m.Done - d;
            ss.Done0 = d; ss.DmgOff = Clamp01(d / ss.Work);
            ss.Prog = d; ss.Struck = d;
            ss.HitPrev = Math.Max(0.0, m.Hit);
            ss.LootDays += Math.Max(0.0, m.LootDays);
            ss.Resumed = true;
            double keep = 1.0 - PointsKeep * ss.DmgOff;
            double hp0 = Math.Max(0.01, Math.Min(1.0, m.Hp0));
            if (hp0 * keep > ss.Hp0) hp0 = ss.Hp0 / keep;
            ss.Hp0 = (float)Math.Max(0.01, Math.Min(1.0, hp0));
            _dMemResumed++; _dMemResumedWork += d; _dMemQ0 += ss.DmgOff;
            Pair p;
            if (ss.PairKey != null && _pairs.TryGetValue(ss.PairKey, out p)) p.Resumed++;
        }

        // ------------------------------------------------------------ prefiks RaidEventComponent.Update(ref bool finish) - Priority.First
        public static bool UpdatePrefix(RaidEventComponent __instance, ref bool finish)
        {
            if (__instance == null) return true;
            Sess ss;
            try { ss = Decide(__instance); }
            catch (Exception e) { Stumble("UpdatePrefix(decyzja)", e); return true; }
            // 577 (Raid Night Halt): rabunek gry (nie R1) stojacy na noc - oryginal nie biegnie w fazie lupienia (bez CalculateHitDamage, zlota, towaru); jak G :164
            if (ss == null)
            {
                if (!NightRest.RaidHaltHolds(__instance)) return true;
                try { var me0 = __instance.MapEvent; if (me0 != null) me0.WasEverInLootingPhase = true; } catch { }
                if (NightRest.RaidHaltIsPlayer(__instance)) _dHaltTicks++; else _dHaltTicksAi++;
                return false;
            }
            long t0 = Stopwatch.GetTimestamp();
            try
            {
                var me = __instance.MapEvent;
                if (me == null) return true;
                // recenzja 578: zegar kroku od pierwszego ticku sesji (krok zaczety w nocy stoi przed Start - bez tego pierwsza noc wypadala z "dni zegara na osade")
                if (!ss.Started && double.IsNaN(ss.StartH)) ss.StartH = CampaignTime.Now.ToHours;
                var def = __instance.DefenderSide; var att = __instance.AttackerSide;
                if (!ss.Player) ss.PlayerIn = PlayerInSide(__instance);                 // 588 recenzja: gracz dolaczyl do armii / odszedl w trakcie (koniec - EndPre, bez zerowania)
                if (ss.PlayerIn) SnapNote619(ss);                                       // 619c: gracz dolaczyl - migawka (ta sama - nic)
                if (def == null || att == null || def.TroopCount > 0) return true;       // walka (milicja, odsiecz) - gra i MapEvent
                var v = ss.V; var st = v.Settlement;
                me.WasEverInLootingPhase = true;                                          // jak G :164 (odsiecz -> bitwa polowa, rabunek z morza)
                if (ss.Done) { finish = true; return false; }                             // zdarzenie gracza: konczy je konsekwencja menu gry przy pasku 100% (E7/R2)
                int men = att.TroopCount;
                if (ss.Ask)
                {
                    // E7/R2: pelny krok gracza czeka na decyzje - punkty stoja na 1% (pasek 99%, K1), okienko otwiera tick menu; tu TYLKO wykonanie wyboru
                    if (ss.Choice == 0 && !PopupOn) { ss.Choice = ChoiceEnd; _dAutoEnd++; }           // klucz zdjety w trakcie decyzji - koniec jak AI
                    if (ss.Choice == ChoiceNext) NextStep(ss, __instance, men, st);
                    else if (ss.Choice == ChoiceEnd) { Win(ss, __instance, me, st); finish = true; }
                    return false;
                }
                // 577 (Raid Night Halt): noc - postep kroku stoi (bez Prog, uderzen, spichlerza, LootDays i dni na osade); wybor z okienka E7/R2 wyzej dziala od reki
                // 578: takze rabunek lorda AI stojacy na noc (ten sam prefiks; AI decyduje dalej - postoj blokuje tylko postep)
                if (NightRest.RaidHaltHolds(__instance)) { if (ss.Player) _dHaltTicks++; else _dHaltTicksAi++; if (!ss.HaltPrev) { ss.HaltPrev = true; ss.Nights++; } return false; }
                ss.HaltPrev = false;                                                       // 588: noce postoju w sesji (przejscia do postoju)
                if (!ss.Started) { Start(ss, __instance, men); if (ss.Player) _dPStarted++; }
                double dt = TickDays();
                if (men > 0 && dt > 0.0)
                {
                    ss.F = Factor(att, st, ss.F);
                    double r = Math.Max(0f, Settings.Current.DevastationPerRaiderDay);
                    ss.Prog += r * men * ss.F * ss.U * dt;
                    ss.PdPend += men * dt; ss.EatDays += dt; ss.LootDays += dt;
                    double chunk = ss.Work / Chunks;
                    int guard = 0;
                    while (chunk > 0.0 && ss.Struck < ss.Work - 1e-9 && ss.Prog >= ss.Struck + chunk - 1e-9 && guard++ < Chunks + 1)
                        StrikeChunk(ss, Math.Min(chunk, ss.Work - ss.Struck), __instance);
                }
                double q = ss.Work > 0.0 ? Math.Min(1.0, ss.Prog / ss.Work) : 1.0;
                if (q >= 1.0 - 1e-9)
                {
                    // koniec kroku AI - dokladnie zakonczenie gry (G :307-313); oryginal nie biegnie (inaczej zloto i towar z niczego - G :179-188, :272-301)
                    if (ss.Work - ss.Struck > 1e-9) StrikeChunk(ss, ss.Work - ss.Struck, __instance);
                    Loot(ss, __instance);
                    if (ss.Player && PlayerStepDone(ss, __instance, st)) return false;    // E7/R2: gracz decyduje w okienku - pasek 99%, oryginal dalej nie biegnie
                    // 609-lup A: lord AI decyduje jak gracz w okienku - nastepna osada (ten sam Plan i NextStep) albo koniec (Win, Looted, czujnosc)
                    if (!ss.Player && AiStepsOn && AiGoesOn(ss, __instance, st, men)) { NextStep(ss, __instance, men, st); return false; }
                    Win(ss, __instance, me, st);
                    finish = true;
                    return false;
                }
                _setHp(st, ss.Hp0 * (float)(1.0 - PointsKeep * q));
                _setDmg(__instance, DmgOf(ss, q));                                        // E7/R2: w kolejnym kroku gracza kara relacji zostaje 1 (osada juz spalona); 580: bez czesci z pamieci
                return false;
            }
            catch (Exception e)
            {
                ss.Stumbles++;
                Stumble("UpdatePrefix", e);
                if (ss.Stumbles >= MaxStumbles) { Release(ss, __instance); return true; }
                return false;
            }
            finally { _dTicks += Stopwatch.GetTimestamp() - t0; }
        }

        /// <summary>
        /// Plan kroku przy stanie okregu TERAZ (bez zmiany stanu): osady okregu, Z w zasiegu, m, praca w ludziach, u, ludzie w domu (udzial lupu). Arytmetyka
        /// E7/R1 bez zmian - wydzielona, bo E7/R2 liczy nia takze nastepny krok gracza (przycisk "about N days" i sam krok - jedna regula).
        /// </summary>
        private static StepPlan Plan(Village v, int men, bool mainOnly = false, string fid = null)
        {
            var s = Settings.Current;
            var p = new StepPlan();
            double home, away, open, reach;
            if (!Devastation.DistrictPeople(v, out home, out away, out open, out reach)) { home = away = open = reach = 0.0; }
            double l = home + away;
            double n;
            if (!VillageBook.DistrictN(v, out n)) n = Math.Max(1.0, Math.Round(l / Math.Max(50, Math.Min(5000, s.DistrictSettlementPeople))));
            double sv = n > 0.0 ? l / n : 0.0;
            // m97-wioski: krok gracza - tylko osady wsi gry; kazdy napastnik - bez wiosek, ktore zaplacily okup jego frakcji. Zasieg i miejsce z czesci, ktore wolno palic
            // (ludzie na osade = l / n - ta sama miara co ksiega przy uderzeniu). Nic nie wykluczone - plan jak dotad (AI bez ochron bez zmian).
            double room, cap, nb;
            if ((mainOnly || fid != null) && VillageBook.RoomFor(v, mainOnly, fid, out room, out cap, out nb))
            {
                double svb = l / nb;
                open = Math.Min(open, room * svb);
                reach = cap * svb;
            }
            int d = Math.Max(20, Math.Min(2000, s.RaidDetachmentMen));
            double z = sv > 0.0 ? Math.Floor(open / sv) : 0.0;
            if (z >= 1.0) p.M = Math.Min(z, Math.Max(1.0, Math.Floor(men / (double)d)));
            else { p.M = 0.0; p.BurnedOut = true; }                            // okreg wypalony (Z = 0): nic do spalenia - koniec od razu (Looted, czujnosc 1 doba)
            p.Work = p.BurnedOut ? 0.0 : Math.Max(0.0, Math.Min(p.M * sv, open));
            p.U = reach > 0.0 ? open / reach : 0.0;
            if (p.U < UFloor) { p.U = UFloor; p.UClamped = true; }
            p.L = l; p.Home = home; p.Sv = sv; p.Open = Math.Max(0.0, open);
            return p;
        }

        /// <summary>Recenzja wyspy-wolni R2-7 (WW3 ReaverLaw.LootEstimate): okreg wsi wypalony TERAZ (Plan: Z = 0 osad w zasiegu - krok nic nie spali, lup 0).
        /// false - regula E7/R1 nieczynna albo wies poza spustoszeniem (rabunek gry). Tylko odczyt, bez kalibracji ludnosci.</summary>
        internal static bool BurnedOutNow(Village v)
        {
            if (!On || v == null || !Devastation.CoversQuiet(v)) return false;
            try { return Plan(v, 0).BurnedOut; }
            catch (Exception e) { Stumble("BurnedOutNow", e); return false; }
        }

        /// <summary>p6-okup (R3-03a, RaidTribute): szacunek jednego kroku rabunku AI TERAZ dla `men` napastnikow - ta sama arytmetyka co Start (Plan): udzial lupu
        /// s = praca kroku / ludzie w domu, doby kroku = praca / (DevastationPerRaiderDay x men x u), mnoznik modelu rabunku 1 (perki znane dopiero w zdarzeniu).
        /// Okreg wypalony - s = 0, doby 0. false - regula E7/R1 nieczynna, wies poza spustoszeniem albo R = 0 (rabunek gry - lup z innej reguly). Tylko odczyt.</summary>
        internal static bool StepEstimate(Village v, int men, out double share, out double days, string fid = null)
        {
            share = 0.0; days = 0.0;
            var s = Settings.Current;
            if (!On || v == null || men <= 0 || s == null || !(s.DevastationPerRaiderDay > 0f) || !Devastation.CoversQuiet(v)) return false;
            try
            {
                var p = Plan(v, men, false, fid);   // m97-wioski: fid - bez wiosek, ktore zaplacily okup tej frakcji (jak krok)
                if (p.BurnedOut || !(p.Work > 0.0)) return true;
                share = p.Home > 0.0 ? Clamp01(p.Work / p.Home) : 0.0;
                days = p.Work / (s.DevastationPerRaiderDay * (double)men * Math.Max(UFloor, p.U));
                if (double.IsNaN(days) || double.IsInfinity(days)) days = 0.0;
                return true;
            }
            catch (Exception e) { Stumble("StepEstimate", e); return false; }
        }

        /// <summary>Poczatek kroku: plan (Plan) do sesji i punkty startu.</summary>
        private static void Start(Sess ss, RaidEventComponent comp, int men)
        {
            var v = ss.V;
            ss.Started = true;
            if (double.IsNaN(ss.StartH)) ss.StartH = CampaignTime.Now.ToHours;   // 578: doby zegara kroku (linia doby); pierwszy krok - od pierwszego ticku (prefiks), nastepny - NextStep
            ss.Hp0 = Math.Max(0.01f, Math.Min(1f, v.Settlement.SettlementHitPoints));
            ss.MainOnly = ss.Player && PlayerMainOnly;   // m97-wioski: klucz czytany na kazdy krok
            var p = Plan(v, men, ss.MainOnly, ss.Fid);
            ss.M = p.M; ss.Work = p.Work; ss.U = p.U;
            ss.BurnedOut = p.BurnedOut; ss.UClamped = p.UClamped;
            if (p.BurnedOut) _dBurnedOut++;
            if (p.UClamped) _dUClamped++;
            ss.L0 = p.L; ss.Home0 = p.Home; ss.Sv = p.Sv;
            if (ss.MainOnly && ss.Steps == 0 && double.IsNaN(ss.CacheSh)) ss.CacheSh = MainShareOf(v);   // 362: przed pierwszym uderzeniem
            try { var lp = comp.AttackerSide.LeaderParty; var h = lp != null ? lp.LeaderHero : null; ss.Lord = h != null && h.IsLord; }
            catch { ss.Lord = false; }
            ss.Done0 = 0.0;
            // 580: pierwszy krok sesji - zrobiona czesc przerwanego kroku tej frakcji przy tej wsi (AI i gracz; kolejne kroki gracza - od zera jak dotad)
            if (ss.Steps == 0 && !ss.Resumed) { try { TryResume(ss); } catch (Exception e) { Stumble("TryResume", e); } }
        }

        /// <summary>Koniec sesji tak jak gra konczy pelny rabunek (G RaidEventComponent.cs:307-313): punkty 0, RaidDamage 1, AttackerVictory, maska poziomu wsi.
        /// `finish` ustawia wolajacy prefiks Update; przy "End Raiding" gracza (E7/R2) zdarzenie konczy PlayerEncounter.Finish gry.</summary>
        private static void Win(Sess ss, RaidEventComponent comp, MapEvent me, Settlement st)
        {
            ss.Done = true;
            ss.Ask = false;
            if (ReferenceEquals(_ask, ss)) _ask = null;
            _setHp(st, 0f);
            _setDmg(comp, 1f);                                               // recenzja 580: pelna kara relacji (przerwana sesja jej nie placila - wynik Defender)
            if (me.BattleState != BattleState.AttackerVictory) _setBs(me, BattleState.AttackerVictory);
            st.Party.SetLevelMaskIsDirty();
        }

        /// <summary>
        /// E7/R2: pelny krok gracza (lup kroku juz wydany). Liczniki krokow gracza ida tutaj (kroki AI - w EndFin). true = krok czeka na decyzje gracza: punkty
        /// na 1% punktow startu (pasek 99% - GameMenu.RunOnTick nie wola konsekwencji menu, K1), RaidDamage 1 (kara relacji gry za spalona osade, K3).
        /// false = koniec jak AI: okienko nieczynne (klucz, latki) albo okreg wypalony przed krokiem (nic nie spalono - nie ma o czym meldowac).
        /// </summary>
        private static bool PlayerStepDone(Sess ss, RaidEventComponent comp, Settlement st)
        {
            _dSteps++; _dSettl += ss.M; _dPSteps++; _dPSettl += ss.M;
            if (ss.M >= 1.0) { ss.Steps++; ss.Settl += ss.M; }
            if (ss.BurnedOut || !PopupOn) return false;
            ss.Ask = true; ss.Choice = 0; ss.AskFails = 0; ss.Shown = false;
            _ask = ss; _dAsk++;
            _setHp(st, ss.Hp0 * (float)(1.0 - PointsKeep));
            _setDmg(comp, 1f);                                               // recenzja 580: pelna kara relacji jak przed 580 (przerwanie nie placilo)
            return true;
        }

        /// <summary>E7/R2: "Raid the next settlement" - nowy krok tej samej sesji: liczniki kroku od zera, punkty osady pelne (pasek od 0), plan od stanu okregu teraz
        /// (Start). Sumy sesji (trafieni, zabici, doby lupienia, stan rabunku E4/5) zostaja - czujnosc, jency E4/9 i Inni licza cala sesje.</summary>
        private static void NextStep(Sess ss, RaidEventComponent comp, int men, Settlement st)
        {
            ss.Ask = false; ss.Choice = 0; ss.Shown = false;
            if (ReferenceEquals(_ask, ss)) _ask = null;
            ss.Prog = 0.0; ss.Struck = 0.0; ss.PdPend = 0.0; ss.LootGiven = false; ss.Done0 = 0.0; ss.DmgOff = 0.0;   // 580: Done0/DmgOff tylko w pierwszym kroku (recenzja 580: takze przy M < 1, Steps bez zmian)
            ss.SHit = ss.SDead = ss.SFled = ss.SRef = ss.SCap = ss.SFoodBurn = ss.SFoodEat = 0.0;
            ss.SGold = ss.STake = ss.SBurn = 0;
            ss.StepCounted = false; ss.LD0 = ss.LootDays;   // 609-lup: krok AI liczony od nowa, dni na osade tego kroku od teraz
            _setHp(st, 1f);
            ss.StartH = double.NaN;   // recenzja 578: zegar nowego kroku od teraz (Start)
            Start(ss, comp, men);
        }

        /// <summary>
        /// 609-lup A (RaidAiContinueSteps): koniec pelnego kroku lorda AI (lup kroku juz wydany) - TEN SAM rachunek co przycisk "Raid the next settlement" okienka gracza
        /// (ShowStep: Plan nastepnego kroku przy stanie okregu teraz, rate = R x N x f x u), plus to, co gracz widzi sam na mapie: (b) wolny udzwig taborow napastnika
        /// (choc jedna sztuka zboza) albo zapas jedzenia wodza ponizej progu oblezenia gry (MobilePartyAIModel.NeededFoodsInDaysThresholdForSiege, 12 dni - glod pcha
        /// do rabunku); (c) brak zagrozenia - wrog w zasiegu wzroku wodza od wsi i odsiecz w drodze do niej razem < sila napastnika / 1.15 (LocalFront334e.RaidThreat609,
        /// migawka 334e). true - nastepny krok (NextStep). Krok liczony tu (linia doby, Steps/Settl jak u gracza), wiec EndFin go nie liczy drugi raz.
        /// Zelazna cena i skrytki dalej raz na sesje (Loot: first = Steps 0); postoj nocny 578 i pamiec 580 bez zmian. Wyjatek - koniec jak 275 (Win), licznik potkniec.
        /// </summary>
        private static bool AiGoesOn(Sess ss, RaidEventComponent comp, Settlement st, int men)
        {
            CountAiStep(ss, true);
            try
            {
                var s = Settings.Current;
                if (s == null || ss.BurnedOut) { _dAiStopBurned++; return false; }
                var p = Plan(ss.V, men, false, ss.Fid);
                double rate = Math.Max(0f, s.DevastationPerRaiderDay) * men * ss.F * p.U;
                if (p.BurnedOut || p.M < 1.0 || !(p.Work > 0.0) || !(rate > 0.0)) { _dAiStopBurned++; return false; }
                var att = comp.AttackerSide;
                var lp = att != null ? att.LeaderParty : null;
                var lead = lp != null ? lp.MobileParty : null;
                if (lead == null) { _dAiStopBurned++; return false; }
                var grain = DefaultItems.Grain;
                double gw = grain != null ? Math.Max(0.1, (double)grain.Weight) : 1.0;
                bool room = FreeRoom(comp) >= gw;
                bool hungry = false;
                try
                {
                    float thr = Campaign.Current.Models.MobilePartyAIModel.NeededFoodsInDaysThresholdForSiege;
                    hungry = (float)lead.GetNumDaysForFoodToLast() < thr;
                }
                catch { hungry = false; }
                if (!room && !hungry) { _dAiStopFull++; return false; }
                double foe, mine; bool relief;
                double side = 0.0;                                              // recenzja 609 R2-4: sila calej strony napastnika (takze druzyny spoza armii wodza)
                foreach (var mep in att.Parties) { try { if (mep != null && mep.Party != null) side += mep.Party.EstimatedStrength; } catch { } }
                if (LocalFront334e.RaidThreat609(st, lead, side, out foe, out mine, out relief)) { _dAiStopThreat++; if (relief) _dAiStopRelief++; return false; }
                _dAiNext++;
                return true;
            }
            catch (Exception e) { ss.Stumbles++; Stumble("AiGoesOn", e); return false; }
        }

        /// <summary>609-lup: wolny udzwig wszystkich partii napastnika (InventoryCapacity - TotalWeightCarried, nie mniej niz 0).</summary>
        private static double FreeRoom(RaidEventComponent comp)
        {
            double sum = 0.0;
            var att = comp != null ? comp.AttackerSide : null;
            if (att == null) return 0.0;
            foreach (var mep in att.Parties)
            {
                var mp = mep != null && mep.Party != null ? mep.Party.MobileParty : null;
                if (mp == null) continue;
                try { sum += Math.Max(0.0, mp.InventoryCapacity - mp.TotalWeightCarried); } catch { }
            }
            return sum;
        }

        /// <summary>Krok lorda AI w linii doby (dawniej tylko EndFin): kroki, osady, dni pracy na osade tego kroku (LootDays - LD0), doby zegara (578).
        /// multi (609-lup A) - takze Steps/Settl sesji jak u gracza (zelazna cena i skrytki raz na sesje, osady w podsumowaniu 588).</summary>
        private static void CountAiStep(Sess ss, bool multi)
        {
            if (ss.StepCounted) return;
            ss.StepCounted = true;
            _dSteps++; _dSettl += ss.M;
            double ld = Math.Max(0.0, ss.LootDays - ss.LD0);
            if (ss.Lord && ss.M >= 1.0 && _dDaysPer.Count < 4096) _dDaysPer.Add(ld / ss.M);
            // 578: doby zegara kroku (z nocnym postojem i walka) - kroki zaczete w tej sesji gry (StartH bez zapisu)
            // 580: krok wznowiony z pamieci - bez dni zegara (przerwa miedzy sesjami to nie krok; dni pracy wyzej licza caly krok); 609: kolejne kroki AI nie sa wznowione
            if (ss.Lord && ss.M >= 1.0 && (!ss.Resumed || ss.Steps > 0) && ss.DmgOff <= 0.0 && !double.IsNaN(ss.StartH) && _dWallPer.Count < 4096) _dWallPer.Add(Math.Max(0.0, CampaignTime.Now.ToHours - ss.StartH) / 24.0 / ss.M);
            if (multi && ss.M >= 1.0) { ss.Steps++; ss.Settl += ss.M; }
        }

        /// <summary>Mnoznik tempa z czynnego modelu rabunku (perki gry, BK, BKROT, NavalDLC - wszystko AddFactor): ResultNumber / BaseNumber; przy bazie 0 - poprzedni.</summary>
        private static double Factor(MapEventSide att, Settlement st, double prev)
        {
            try
            {
                var en = Campaign.Current.Models.RaidModel.CalculateHitDamage(att, st.SettlementHitPoints);
                double b = en.BaseNumber;
                if (b > 1e-12) { double f = en.ResultNumber / b; if (f > 0.0 && !double.IsInfinity(f)) return f; }
            }
            catch (Exception e) { Stumble("Factor", e); }
            return prev;
        }

        /// <summary>Uderzenie: `people` ludzi przeszukanej czesci kroku przez Devastation.StrikePeople (wspolny rdzen, ten sam stan rabunku), potem posilek ze spichlerza.</summary>
        private static void StrikeChunk(Sess ss, double people, RaidEventComponent comp)
        {
            if (!(people > 0.0)) return;
            double pd = ss.PdPend > 0.0 ? ss.PdPend : 1e-9;
            double d, f, r;
            // E7/R2 (tylko sesja gracza - liczby okienka): plan pojmanych E4/9 i racje spichlerza spalone przy tym uderzeniu (Famine.Burn w rdzeniu Hit) - odczyt przed i po
            double c0 = 0.0, b0 = 0.0, b1;
            bool hasB = false;
            if (ss.Player) c0 = ss.Rs != null ? ss.Rs.CapWould : 0.0;
            if (ss.Watch || FoodOn) hasB = Famine.FoodOf(ss.V, out b0);             // 588: takze gracz w cudzej armii (podsumowanie); 609-lup C: spalone kroku u kazdego (LootGrain)
            // m97-wioski: krok gracza (tylko wies gry) albo napastnik, ktoremu wioski zaplacily okup - uderzenie nie wieksze niz miejsce czesci, ktore wolno palic, TERAZ
            // (ludzie okregu maleja z kazdym uderzeniem, osady zapelniaja sie szybciej niz praca kroku - bez obciecia ludzie szliby z domow innych wiosek bez palenia)
            double ask = people, room, cap, nb, hh, aw, op, rc;
            if ((ss.MainOnly || ss.Fid != null) && VillageBook.RoomFor(ss.V, ss.MainOnly, ss.Fid, out room, out cap, out nb) && Devastation.DistrictPeople(ss.V, out hh, out aw, out op, out rc))
                ask = Math.Min(people, room * (hh + aw) / nb);
            double h = 0.0; d = f = r = 0.0;
            if (ask > 1e-9)
            {
                VillageBook.ForceMain = ss.MainOnly;
                try { h = Devastation.StrikePeople(ss.V, ask, pd, ss.Rs, null, out d, out f, out r); }
                finally { VillageBook.ForceMain = false; }
            }
            ss.Struck += people; ss.PdPend = 0.0;
            ss.Hit += h; ss.Dead += d; ss.Fled += f; ss.Ref += r;
            ss.SHit += h; ss.SDead += d; ss.SFled += f; ss.SRef += r;
            if (ss.Player && ss.Rs != null) ss.SCap += Math.Max(0.0, ss.Rs.CapWould - c0);
            if (hasB && Famine.FoodOf(ss.V, out b1)) { double fb = Math.Max(0.0, b0 - b1); ss.SFoodBurn += fb; ss.TFoodBurn += fb; }
            _dHit += h; _dDead += d; _dFled += f; _dRef += r; _dStrikes++;
            Eat(ss, comp);
        }

        /// <summary>K4: kazda partia napastnika dostaje ze spichlerza okregu zboze rowne swemu zuzyciu od ostatniego posilku (Famine.Take, 20 racji za sztuke).</summary>
        private static void Eat(Sess ss, RaidEventComponent comp)
        {
            double days = ss.EatDays;
            ss.EatDays = 0.0;
            if (!(days > 0.0)) return;
            var grain = DefaultItems.Grain;
            var att = comp.AttackerSide;
            if (grain == null || att == null) return;
            foreach (var mep in att.Parties)
            {
                try
                {
                    var mp = mep != null && mep.Party != null ? mep.Party.MobileParty : null;
                    if (mp == null || mp.ItemRoster == null) continue;
                    double need = Math.Max(0f, -mp.FoodChange) * days;
                    int pieces = MBRandom.RoundRandomized((float)need);
                    if (pieces <= 0) continue;
                    double f0, f1;
                    bool hasF = Famine.FoodOf(ss.V, out f0);
                    int g0 = mp.ItemRoster.GetItemNumber(grain);
                    int got = Famine.Take(ss.V, pieces, RationsPerGrain);
                    if (got <= 0) continue;
                    var gf = GoodsLedger.Begin(GoodsLedger.FRaid, mp);
                    try { mp.ItemRoster.AddToCounts(grain, got); }
                    finally { GoodsLedger.End(gf); }
                    int g1 = mp.ItemRoster.GetItemNumber(grain);
                    double drop = hasF && Famine.FoodOf(ss.V, out f1) ? f0 - f1 : got * RationsPerGrain;
                    ss.SFoodEat += drop;                                     // E7/R2: zjedzone w tym kroku (okienko gracza)
                    ss.TFoodEat += drop;                                     // 588: w sesji
                    _dEat += got;
                    _dBal3 += (g1 - g0) * RationsPerGrain - drop;            // niezalezny bilans: zjedzone (zboze w taborze) - ubytek spichlerza
                }
                catch (Exception e) { Stumble("Eat", e); }
            }
        }

        private static long Pieces(ItemRoster r)
        {
            long n = 0;
            if (r == null) return 0;
            for (int i = 0; i < r.Count; i++) { var el = r.GetElementCopyAtIndex(i); if (el.Amount > 0) n += el.Amount; }
            return n;
        }

        /// <summary>
        /// Lup kroku (raz na krok; u AI krok = sesja): udzial s = trafieni kroku / ludzie w domu na poczatku kroku. Zloto s x kiesa wsi przez SmallGold.PayRaidLoot
        /// (platnik E5/A7); towar s z magazynu wsi - konie i zywy inwentarz z napastnikiem, reszta wedlug wolnego udzwigu (najcenniejsze na kilogram najpierw),
        /// nadwyzka "spalone w rabunku". E7/R2: kolejny krok gracza bierze udzial z tego, co w kiesie i magazynie ZOSTALO (nic dwa razy).
        /// </summary>
        private static void Loot(Sess ss, RaidEventComponent comp)
        {
            if (ss.LootGiven) return;
            ss.LootGiven = true;
            double s0 = ss.Home0 > 0.0 ? Clamp01(ss.SHit / ss.Home0) : 0.0;
            var v = ss.V; var st = v.Settlement;
            var att = comp.AttackerSide;
            var lp = att != null ? att.LeaderParty : null;
            // wyspy-wolni WW1 (zelazna cena): wodz z krolestwa najezdzcow (Zelazne Wyspy, Wolni Ludzie; AI i gracz-wasal) bierze udzial max(s, Q x u), u = postep
            // kroku (1 po pelnym kroku, przerwany - zrobiona czesc); ten sam udzial z kiesy wsi i z magazynu wsi. Inni (Dothrakowie) i klucz off - s jak dotad.
            // Recenzja R2-3: zelazna cena i nabrzeze RAZ NA SESJE (pierwszy krok - ss.Steps 0; u AI krok = sesja) - kolejne kroki gracza biora s (trafieni kroku /
            // ludzie w domu) z tego, co zostalo, jak w 63aaaedf; inaczej gracz w jednej sesji bralby 50/75/87.5/94% kiesy za kilka spalonych osad.
            int rg = ReaverLaw.RaidGroup(lp);
            bool first = ss.Steps == 0;
            // 580: u = czesc kroku zrobiona W TEJ SESJI (bez Done0 z pamieci - za nia zelazna cena / skrytki poszly przy przerwaniu poprzedniej sesji)
            double u = ss.Work > 0.0 ? Clamp01((Math.Min(ss.Prog, ss.Work) - ss.Done0) / ss.Work) : 0.0;
            // 609-lup B (RaidLootByReach): sR = max(s0, sReach x (1 - h) x u) - udzial z osad, do ktorych napastnik dotarl, nie tylko spalonych (ReachShare). Off - s0 (275)
            double sR = s0;
            if (ReachOn && u > 0.0) { try { sR = ReachShare(ss, s0, u, first, lp != null ? lp.LeaderHero : null); } catch (Exception e) { sR = s0; Stumble("Loot(sR)", e); } }
            ss.SR = sR;
            if (_dSRList.Count < 4096) _dSRList.Add(sR);
            double s = first ? ReaverLaw.IronShare(rg, sR, u) : sR;   // towar i stado; zloto ze skrytek (362, RaidCache) - nizej, tylko zloto; zelazna cena = max(sR, Q x u)
            // R3-06c (p5-stada): stado okregu najpierw - ubytek stada za udzial s, zwierzeta do taboru wodza (liczba do okienka gracza); znacznik rabunku takze przy s = 0 (VillageHerds; wlasny try w srodku)
            if (!ss.Player && !ss.PlayerIn) { try { ss.PlayerIn = PlayerInSide(comp); } catch { } }   // 588: gracz dolaczyl do armii w trakcie
            try
            {
                long hv;
                long hn = VillageHerds.OnRaid(v, s, lp != null ? lp.MobileParty : null, out hv);
                ss.STake += hn; ss.TTake += hn;
                ss.THerd += hn; ss.TTakeVal += hv;                                  // 609-lup D (588): zwierzeta stada w wartosci towaru sesji
            }
            catch (Exception e) { Stumble("Loot(stado)", e); }
            if (!(s > 0.0)) return;
            // Recenzja R1-1: rabunek z morza jak w grze i NavalDLC - napastnik na morzu (MapEvent.IsNavalMapEvent dla rabunku jest zawsze false: pozycja wsi na ladzie)
            bool sea = rg >= 0 && first && ReaverLaw.RaiderAtSea(att);
            if (rg >= 0 && first) { try { var bnd = v.Bound; if (bnd != null && bnd.HasPort) ReaverLaw.NotePort(rg); } catch { } }
            if (sea) ReaverLaw.NoteSea(rg);
            // zloto - jeden platnik (kiesa wsi), wodz napastnika; bez wodza nic (jak gra G :177)
            try
            {
                var leader = lp != null ? lp.LeaderHero : null;
                if (leader != null)
                {
                    long g0 = leader.Gold, v0 = v.Gold;
                    if (double.IsNaN(ss.Purse0)) ss.Purse0 = Math.Max(0L, v0);   // 588: kiesa nieodczytana na starcie - przed pierwszym lupem
                    long due = (long)Math.Round(sR * Math.Max(0, v.Gold));      // 609-lup B: sR (klucz off - sR = s0, jak 275)
                    long paid = SmallGold.PayRaidLoot(v, leader, due);
                    // WW1: przyrost zelaznej ceny ponad s - OSOBNY przelew tym samym platnikiem (kiesa wsi -> wodz), do kosza WW2 (ReaverLaw.NoteIronGold)
                    long extra = 0;
                    if (s > sR)
                    {
                        long dueI = (long)Math.Round(s * Math.Max(0L, v0)) - paid;
                        if (dueI > 0) extra = SmallGold.PayRaidLoot(v, leader, dueI);
                        if (extra > 0) ReaverLaw.NoteIronGold(leader, extra);
                    }
                    // 362 (RaidCache): skrytki wsi wedlug Roguery wodza - RAZ NA SESJE (pierwszy krok, jak zelazna cena). Zloto razem = max(s0, zelazna cena, S x u) x kiesa
                    // przed lupem (v0): doplata = round(S x u x v0) - to, co juz poszlo (s0 i zelazna cena) - MAX, nie suma. Ten sam platnik (kiesa wsi -> wodz, najwyzej
                    // tyle, ile w kiesie). U najezdzcow doplata ponad zelazna cene idzie do kosza WW2 tak jak zelazna cena (to ten sam "lup ponad s"). Towar - bez zmian (s).
                    int rogS = 0;
                    double sRaw = first ? RaidCache.Raw(leader, out rogS) : 0.0;
                    // gracz z MainOnly pali tylko wies gry - skrytki z jej czesci kiesy okregu (wioski poboczne - osobno, SideVillageVisit); AI pali lancuchem - cala kiesa
                    double sc = sRaw * u * (ss.MainOnly ? (double.IsNaN(ss.CacheSh) ? MainShareOf(v) : ss.CacheSh) : 1.0);
                    long topUp = 0, cacheGold = 0;
                    if (sc > 0.0)
                    {
                        long target = (long)Math.Round(sc * Math.Max(0L, v0));
                        long dueC = target - paid - extra;
                        if (dueC > 0) topUp = SmallGold.PayRaidLoot(v, leader, dueC);
                        if (topUp > 0 && rg >= 0) ReaverLaw.NoteIronGold(leader, topUp);
                        // zloto ze skrytek (podstawa XP i komunikatu) = sama doplata: ponad max(s0, zelazna cena), do S x u x kiesa. Recenzja 362 (1-3, 2-1): nie wliczac
                        // przyrostu zelaznej ceny (extra) - to lup sprzed 362, bez tortur; inaczej najezdzca z S < Q dostawal XP i komunikat za zloto, ktore i tak bral.
                        cacheGold = Math.Max(0L, topUp);
                    }
                    long g1 = leader.Gold, v1 = v.Gold;
                    ss.SGold += paid + extra + topUp;
                    ss.TGold += paid + extra + topUp;                           // 588: z kiesy wsi w sesji
                    _dGold += paid + extra + topUp;
                    _dBal1 += (g1 - g0) - (v0 - v1);                          // niezalezny bilans: przyrost kiesy wodza - ubytek kiesy wsi
                    ReaverLaw.NoteVillageGold(rg, leader, v, paid, extra + topUp, (g1 - g0) - (v0 - v1));
                    if (sRaw > 0.0)
                        RaidCache.After(leader, st, rogS, sRaw, sRaw * u, v0 > 0 ? (paid + extra + topUp) / (double)v0 : 0.0, cacheGold, topUp, ss.Player, false);
                    // WW1 nabrzeze: rabunek z morza wsi portu - Qw x u kiesy W portu ponad zapas dni (kiesa ludu -> wodz); raz na sesje (sea tylko w pierwszym kroku)
                    if (sea) { long wf = ReaverLaw.Waterfront(rg, leader, v, u); ss.SGold += wf; ss.TPort += wf; }   // 588: nabrzeze osobno (kiesa portu, nie wsi)
                }
            }
            catch (Exception e) { Stumble("Loot(zloto)", e); }
            LootGoods(ss, comp, s, rg);
            // 609-lup C (RaidFoodToCapacity): zboze ze spichlerza do taboru PO towarze (najcenniejsze na kilogram najpierw - zboze tanie), reszta udzialu sR spichlerza plonie
            // Recenzja 609 R1-1: udzial spichlerza zawsze z zasiegu (ReachShare) - przy B off sR = s0, a s0 juz spalone w uderzeniach (Devastation StrikeChunk), wiec C
            // samo nie ladowaloby nic; tu C ma wlasny udzial z osad, do ktorych napastnik dotarl (ten sam wzor co B, tylko spichlerz; zloto i towar dalej z sR)
            if (FoodOn)
            {
                try
                {
                    double sF = sR;
                    if (!ReachOn && u > 0.0) { try { sF = ReachShare(ss, s0, u, first, lp != null ? lp.LeaderHero : null); } catch (Exception e) { sF = sR; Stumble("Loot(sF)", e); } }
                    LootGrain(ss, comp, sF);
                }
                catch (Exception e) { Stumble("Loot(zboze)", e); }
            }
        }

        /// <summary>Towar kroku z magazynu wsi (wydzielone z Loot w 609-lup bez zmian w regule): udzial s, konie i zywy inwentarz z napastnikiem, reszta wedlug wolnego
        /// udzwigu (najcenniejsze na kilogram najpierw), nadwyzka "spalone w rabunku". 610-furaz: rdzen ruchu towaru (GoodsCore) wspolny z furazem obozu (ForageStrike).</summary>
        private static void LootGoods(Sess ss, RaidEventComponent comp, double s, int rg)
        {
            var v = ss.V; var st = v.Settlement;
            var att = comp.AttackerSide;
            var lp = att != null ? att.LeaderParty : null;
            // towar z magazynu wsi
            try
            {
                var roster = st.ItemRoster;
                if (roster == null || roster.Count == 0) return;
                // partie napastnika: wodz najpierw, wolny udzwig
                var parties = new List<MobileParty>();
                if (lp != null && lp.MobileParty != null) parties.Add(lp.MobileParty);
                if (att != null) foreach (var mep in att.Parties) { var mp = mep != null && mep.Party != null ? mep.Party.MobileParty : null; if (mp != null && !parties.Contains(mp)) parties.Add(mp); }
                if (parties.Count == 0) return;
                var free = new List<double>();
                foreach (var mp in parties)
                {
                    double cap = 0.0;
                    try { cap = Math.Max(0.0, mp.InventoryCapacity - mp.TotalWeightCarried); } catch { cap = 0.0; }
                    free.Add(cap);
                }
                var g = GoodsCore(st, parties, free, s, rg);
                if (g == null) return;
                _dTakeValue += g.TakeVal; _dBurnValue += g.BurnVal;
                _dTake += g.Take; _dBurn += g.Burn;
                ss.STake += g.Take; ss.SBurn += g.Burn;
                ss.TTake += g.Take; ss.TBurn += g.Burn;                         // 588: sesja; wartosc i czesc gracza (tabor druzyny gracza w armii)
                ss.TStoreOut += g.Take + g.Burn;                                // 609-lup: towar % magazynu sesji (linia doby)
                var mainP = MobileParty.MainParty;
                for (int k = 0; k < g.P.Count; k++)
                {
                    ss.TTakeVal += (long)g.El[k].Item.Value * g.N[k];
                    if (mainP != null && ReferenceEquals(parties[g.P[k]], mainP)) ss.TMine += g.N[k];
                }
                _dBal2 += g.Bal;                                                // niezalezny bilans: towar napastnika + spalone - ubytek magazynu
            }
            catch (Exception e) { Stumble("Loot(towar)", e); }
        }

        /// <summary>610-furaz: wynik ruchu towaru z magazynu wsi (GoodsCore) - sztuki do taborow i spalone, ich wartosc, ruchy (partia, przedmiot, ile), bilans.</summary>
        private sealed class GoodsMove
        {
            public long Take, Burn, TakeVal, BurnVal, Bal;
            public readonly List<int> P = new List<int>(); public readonly List<EquipmentElement> El = new List<EquipmentElement>(); public readonly List<int> N = new List<int>();
        }

        /// <summary>
        /// Rdzen ruchu towaru z magazynu wsi (609 LootGoods, 610 ForageStrike - jedna regula): udzial s kazdej pozycji; konie i zywy inwentarz ida z pierwsza partia
        /// (wodz), reszta wedlug wolnego udzwigu `free` (najcenniejsze na kilogram najpierw); czego nie uniosa - spalone (uzbrojenie: ArmsBook.Sink). Ramka ksiegi FRaid
        /// tylko na prawdziwe ruchy; lista OnItemsLooted po ramce. null - nic do wziecia. Rzuca (wola w try).
        /// </summary>
        private static GoodsMove GoodsCore(Settlement st, List<MobileParty> parties, List<double> free, double s, int rg)
        {
            var roster = st != null ? st.ItemRoster : null;
            if (roster == null || roster.Count == 0 || parties == null || parties.Count == 0 || !(s > 0.0)) return null;
            var plan = new List<KeyValuePair<EquipmentElement, int>>();
            for (int i = 0; i < roster.Count; i++)
            {
                var el = roster.GetElementCopyAtIndex(i);
                if (el.Amount <= 0 || el.EquipmentElement.Item == null) continue;
                int want = MBRandom.RoundRandomized(el.Amount * (float)s);
                if (want > el.Amount) want = el.Amount;
                if (want > 0) plan.Add(new KeyValuePair<EquipmentElement, int>(el.EquipmentElement, want));
            }
            if (plan.Count == 0) return null;
            plan.Sort((a, b) =>
            {
                bool aa = Walks(a.Key.Item), bb = Walks(b.Key.Item);
                if (aa != bb) return aa ? -1 : 1;
                return PerKg(b.Key.Item).CompareTo(PerKg(a.Key.Item));
            });
            var got = new List<ItemRoster>();
            long p0 = 0;
            foreach (var mp in parties) { got.Add(new ItemRoster()); p0 += Pieces(mp.ItemRoster); }
            long v0 = Pieces(roster);
            var g = new GoodsMove();
            // audyt 13.10 (drobne, [sztuki]): lista dla OnItemsLooted (got[]) budowana PO ramce FRaid. Dotad tymczasowy roster dostawal sztuki
            // wewnatrz ramki, a podsluch ksiegi (GoodsLedger.Tap) liczy kazdy ItemRoster.AddToCounts bez pytania, czyj to roster - kazda zabrana
            // sztuka byla w ksiedze falszywa produkcja "zboze ze spichlerza okregu dla napastnikow" i falszywym "bez wyjasnienia", a "spalone"
            // wychodzilo za male. W ramce tylko prawdziwe ruchy (magazyn wsi -> tabor); tu ruchy do listy (partia, przedmiot, ile).
            var gf = GoodsLedger.Begin(GoodsLedger.FRaid, st);
            try
            {
                foreach (var kv in plan)
                {
                    var el = kv.Key; var it = el.Item; int n = kv.Value;
                    roster.AddToCounts(el, -n);
                    int left = n;
                    if (Walks(it))
                    {
                        parties[0].ItemRoster.AddToCounts(el, left); g.P.Add(0); g.El.Add(el); g.N.Add(left);
                        g.Take += left; g.TakeVal += (long)it.Value * left; left = 0;
                    }
                    else
                    {
                        double w = Math.Max(0f, it.Weight);
                        for (int p = 0; p < parties.Count && left > 0; p++)
                        {
                            int fit = w > 1e-6 ? (int)Math.Min(left, Math.Floor(free[p] / w)) : left;
                            if (fit <= 0) continue;
                            parties[p].ItemRoster.AddToCounts(el, fit); g.P.Add(p); g.El.Add(el); g.N.Add(fit);
                            free[p] -= fit * w; left -= fit;
                            g.Take += fit; g.TakeVal += (long)it.Value * fit;
                        }
                    }
                    if (left > 0)
                    {
                        g.Burn += left; g.BurnVal += (long)it.Value * left;
                        ArmsBook.Sink(ArmsBook.KRaid, it, left);                   // uzbrojenie - ujscie z przyczyna (E6/0); towar handlowy - ramka FRaid ksiegi 146
                    }
                }
            }
            finally { GoodsLedger.End(gf); }
            long v1 = Pieces(roster), p1 = 0;
            foreach (var mp in parties) p1 += Pieces(mp.ItemRoster);
            if (rg >= 0) { long tv = 0; for (int k = 0; k < g.P.Count; k++) tv += (long)g.El[k].Item.Value * g.N[k]; ReaverLaw.NoteGoods(rg, g.Take, tv); }   // WW1: towar najezdzcow
            g.Bal = (p1 - p0) + g.Burn - (v0 - v1);
            for (int k = 0; k < g.P.Count; k++) got[g.P[k]].AddToCounts(g.El[k], g.N[k]);   // lista zdarzenia - juz poza ramka FRaid
            for (int p = 0; p < parties.Count; p++)
            {
                if (got[p].Count == 0) continue;
                try { CampaignEventDispatcher.Instance.OnItemsLooted(parties[p], got[p]); }   // jak oryginal (G :302-305): znaczniki nowych przedmiotow gry
                catch (Exception e) { Stumble("Loot(OnItemsLooted)", e); }
            }
            // lista zyla tylko na czas zdarzenia (sluchacze gry jej nie trzymaja: znaczniki gracza, XP rabunku): zdjecie wpisow znosi ja do zera
            // takze w ramce ZEWNETRZNEJ ksiegi (koniec rabunku wywolany z ticku dobowego partii / osady) - bez ramki podsluch konczy sie od razu
            for (int k = 0; k < g.P.Count; k++) got[g.P[k]].AddToCounts(g.El[k], -g.N[k]);
            return g;
        }

        private static bool Walks(ItemObject it) { return it != null && (it.HasHorseComponent || it.IsAnimal); }

        /// <summary>
        /// 609-lup B (RaidLootByReach): udzial lupu kroku sR = max(s0, sReach x (1 - h) x u). sReach - czesc okregu, do ktorej napastnik w tym kroku dotarl:
        /// (trafieni kroku + ludzie w domu w pasmie zasiegu TERAZ, Plan.Open - ta sama miara Room co uderzenie; m97: gracz MainOnly i okup frakcji jak w kroku)
        /// / ludzie w domu na poczatku kroku. Pierwszy krok sesji uderza w glowna wies (kiesa, dziesiecina, stodola - m96/BK): sReach >= MainShareOf (gracz MainOnly
        /// - CacheSh, czesc wsi gry). 1 - h = S skrytek (RaidCache.RawAny - ten sam wzor co 362 bez klucza 362: zlodziej z wysokim Roguery wyciaga wiecej, reszte
        /// chlopi ukryja albo uniosa). u - czesc kroku zrobiona w tej sesji (przerwany krok - mniej). Tylko odczyt.
        /// </summary>
        private static double ReachShare(Sess ss, double s0, double u, bool first, Hero leader)
        {
            var v = ss.V;
            if (v == null || !(ss.Home0 > 0.0)) return s0;
            var p = Plan(v, 0, ss.MainOnly, ss.Fid);
            double reach = Clamp01((Math.Max(0.0, ss.SHit) + p.Open) / ss.Home0);
            if (first)
            {
                double fl = ss.MainOnly ? (double.IsNaN(ss.CacheSh) ? MainShareOf(v) : ss.CacheSh) : MainShareOf(v);
                if (fl > reach) reach = fl;
            }
            int rog;
            double keep = Clamp01(RaidCache.RawAny(leader, out rog));
            return Math.Max(s0, Clamp01(reach * keep * Clamp01(u)));
        }

        /// <summary>
        /// 609-lup C (RaidFoodToCapacity): koniec kroku (takze przerwanego - u w sR): ubytek spichlerza kroku = sR x (spichlerz teraz + spalone przy uderzeniach kroku
        /// + zjedzone w kroku). Od tego odejmujemy to, co juz spalone i zjedzone (bez liczenia dwa razy); reszta: kazda partia napastnika (wodz najpierw) bierze
        /// Famine.Take(v, n, 20) zboza, n = min(wolny udzwig / waga zboza, reszta / 20); czego nie uniosa - Famine.Burn (plonie). Obieg: racje spichlerza ->
        /// zboze w taborze (ramka ksiegi FRaid jak posilek K4) albo spalone; bilans _dBal3: zboze w taborze x 20 - ubytek spichlerza.
        /// </summary>
        private static void LootGrain(Sess ss, RaidEventComponent comp, double sR)
        {
            var v = ss.V;
            double f1;
            if (v == null || !(sR > 0.0) || !Famine.FoodOf(v, out f1) || !(f1 > 0.0)) return;
            double before = Math.Max(0.0, ss.SFoodBurn) + Math.Max(0.0, ss.SFoodEat);
            double rest = Clamp01(sR) * (f1 + before) - before;
            if (!(rest > RationsPerGrain * 0.5)) return;
            var grain = DefaultItems.Grain;
            var att = comp.AttackerSide;
            if (grain != null && att != null)
            {
                double gw = Math.Max(0.1, (double)grain.Weight);
                var parties = new List<MobileParty>();
                var lp = att.LeaderParty;
                if (lp != null && lp.MobileParty != null) parties.Add(lp.MobileParty);
                foreach (var mep in att.Parties) { var mp = mep != null && mep.Party != null ? mep.Party.MobileParty : null; if (mp != null && !parties.Contains(mp)) parties.Add(mp); }
                foreach (var mp in parties)
                {
                    int pool = (int)Math.Floor(rest / RationsPerGrain);
                    if (pool <= 0) break;
                    try
                    {
                        if (mp.ItemRoster == null) continue;
                        double free = 0.0;
                        try { free = Math.Max(0.0, mp.InventoryCapacity - mp.TotalWeightCarried); } catch { free = 0.0; }
                        int n = (int)Math.Min(pool, Math.Floor(free / gw));
                        if (n <= 0) continue;
                        double fa, fb;
                        bool hasF = Famine.FoodOf(v, out fa);
                        int g0 = mp.ItemRoster.GetItemNumber(grain);
                        int got = Famine.Take(v, n, RationsPerGrain);
                        if (got <= 0) break;
                        var gf = GoodsLedger.Begin(GoodsLedger.FRaid, mp);
                        try { mp.ItemRoster.AddToCounts(grain, got); }
                        finally { GoodsLedger.End(gf); }
                        int g1 = mp.ItemRoster.GetItemNumber(grain);
                        double drop = hasF && Famine.FoodOf(v, out fb) ? fa - fb : got * RationsPerGrain;
                        rest -= drop;
                        ss.TGrain += got; _dGrainTab += got;
                        _dBal3 += (g1 - g0) * RationsPerGrain - drop;            // niezalezny bilans: zboze do taboru - ubytek spichlerza
                    }
                    catch (Exception e) { Stumble("LootGrain(partia)", e); }
                }
            }
            if (!(rest > 0.0)) return;
            double fc, fd;
            if (!Famine.FoodOf(v, out fc) || !(fc > 0.0)) return;
            Famine.Burn(v, Math.Min(1.0, rest / fc));
            double burned = Famine.FoodOf(v, out fd) ? Math.Max(0.0, fc - fd) : 0.0;
            ss.TGrainBurn += burned; ss.TFoodBurn += burned; ss.SFoodBurn += burned; _dGrainBurn += burned;
        }

        /// <summary>362: udzial wsi gry w ludziach okregu w domu (VillageBook.PartsOf). Ksiega nieczynna albo okreg nieznany - 1 (MainOnly i tak nic wtedy nie wyklucza).</summary>
        private static double MainShareOf(Village v)
        {
            try
            {
                var pv = new List<VillageBook.PartView>();
                if (!VillageBook.PartsOf(v, pv)) return 1.0;
                double all = 0.0, main = 0.0;
                foreach (var p in pv) { if (p == null) continue; all += p.Home; if (p.Main) main += p.Home; }
                return all > 0.0 ? Clamp01(main / all) : 1.0;
            }
            catch (Exception e) { Stumble("MainShareOf", e); return 1.0; }
        }
        private static double PerKg(ItemObject it) { return it == null ? 0.0 : it.Value / Math.Max(0.1, (double)it.Weight); }

        // ------------------------------------------------------------ koniec rabunku: RaidEventComponent.OnBeforeFinalize - prefiks i finalizer Priority.First
        public static void EndPre(RaidEventComponent __instance, out EndCtx __state)
        {
            __state = null;
            Sess ss;
            if (__instance == null || !_sess.TryGetValue(__instance, out ss)) return;
            try
            {
                if (!ss.Player && !ss.PlayerIn) { try { ss.PlayerIn = PlayerInSide(__instance); } catch { } }   // 588 recenzja: gracz w armii od ostatniego ticku (rabunek przegrany - bez Loot)
                if (ss.Started && !ss.Done)
                {
                    // przerwany krok (AI, odsiecz, pokoj): czesc kroku w ksiedze, lup za zrobiona czesc - gdy napastnik nie przegral; bez czujnosci (punkty > 0 -> Normal)
                    double rest = Math.Min(ss.Prog, ss.Work) - ss.Struck;
                    if (rest > 1e-9) StrikeChunk(ss, rest, __instance);
                    var att = __instance.AttackerSide;
                    bool lost = __instance.BattleState == BattleState.DefenderVictory || att == null || att.TroopCount <= 0;
                    if (!lost) Loot(ss, __instance);
                    ss.Lost = lost;                                                // 588: podsumowanie - przerwany walka
                    // RaidDamage za zrobiona czesc (kara relacji gry K3 idzie tylko przy AttackerVictory - tu nie placi, recenzja 580); E7/R2: po >= 1 pelnym kroku 1
                    _setDmg(__instance, DmgOf(ss, ss.Work > 0.0 ? Math.Min(1.0, ss.Prog / ss.Work) : 0.0));   // 580: bez czesci z pamieci
                    // 580: zrobiona czesc kroku zostaje przy wsi (nastepna sesja tej frakcji zaczyna od niej); wlasny try - pamiec nie psuje rozliczenia
                    try { Remember(ss); } catch (Exception e) { Stumble("Remember", e); }
                }
                __state = new EndCtx { Ss = ss, Cap0 = Devastation.CapTakenAll, RaidDead = Devastation.RaidDead(__instance) };
            }
            catch (Exception e) { Stumble("EndPre", e); }
        }

        public static Exception EndFin(RaidEventComponent __instance, EndCtx __state, Exception __exception)
        {
            try
            {
                if (__state != null && __state.Ss != null && __state.Ss.Started)
                {
                    var ss = __state.Ss;
                    _dEnded++;
                    if (ss.Player) _dPEnded++;
                    _dRaidDead += __state.RaidDead; _dCheckDead += ss.Dead;
                    _dCap += Devastation.CapTakenAll - __state.Cap0;              // jency E4/9 z tej sesji (BK ExecuteCapture na RaidCompleted -> ThrallLaw)
                    try { ReaverLaw.NoteCaptives(ReaverLaw.RaidGroup(__instance.AttackerSide != null ? __instance.AttackerSide.LeaderParty : null), Devastation.CapTakenAll - __state.Cap0); } catch { }   // WW1: thralle najezdzcow (tylko licznik)
                    if (ss.Watch) { try { Summary(ss, __instance, Devastation.CapTakenAll - __state.Cap0); } catch (Exception e) { Stumble("Summary588", e); } }   // 588: rabunek gracza
                    if (!ss.Player)
                    {
                        // 609-lup: sesja AI w linii doby - pelne kroki, zloto jako czesc kiesy na starcie, towar jako czesc magazynu na starcie (sesje z zapisu - bez czesci)
                        _dAiSess++;
                        if (_dAiStepsPer.Count < 4096) _dAiStepsPer.Add(ss.Steps > 0 ? ss.Steps : (ss.Done && ss.M >= 1.0 ? 1 : 0));
                        if (!ss.Restored && !double.IsNaN(ss.Purse0) && ss.Purse0 >= 1.0 && _dGoldPct.Count < 4096) _dGoldPct.Add(100.0 * ss.TGold / ss.Purse0);
                        if (!ss.Restored && !double.IsNaN(ss.Store0) && ss.Store0 >= 1.0 && _dStorePct.Count < 4096) _dStorePct.Add(100.0 * ss.TStoreOut / ss.Store0);
                    }
                    if (ss.Done)
                    {
                        if (ss.Player) _dPWon++;                                  // E7/R2: kroki gracza policzone przy kazdym pelnym kroku (PlayerStepDone); mediana lordow - tylko AI
                        else CountAiStep(ss, false);                                  // 609-lup: krok AI policzony juz na koncu kroku (AiGoesOn) - tu nic drugi raz
                        var v = ss.V;
                        // 580: krok skonczony - pamiec tej wsi juz niepotrzebna (takze pamiec innej frakcji: osady kroku spalone)
                        if (v != null && v.Settlement != null && v.Settlement.StringId != null && _mem.Remove(v.Settlement.StringId)) _dMemDropped++;
                        if (v != null && v.VillageState == Village.VillageStates.Looted && v.Settlement != null && v.Settlement.StringId != null)
                        {
                            var s = Settings.Current;
                            double d = ss.L0 > 0.0 ? (ss.Hit + ss.HitPrev) / ss.L0 : 0.0;   // 580: z trafionymi poprzednich sesji tego kroku (HitPrev)
                            int days = (int)Math.Ceiling(1.0 + 100.0 * d);
                            days = Math.Max(1, Math.Min(Math.Max(1, Math.Min(60, s != null ? s.RaidAlertMaxDays : 17)), days));
                            _alert[v.Settlement.StringId] = Today() + days;
                            _dAlertNew++;
                        }
                    }
                    else
                    {
                        _dInterrupted++;
                        if (ss.Player) { if (ss.Steps > 0) _dPBroken++; else _dPCalled++; }
                    }
                }
            }
            catch (Exception e) { Stumble("EndFin", e); }
            finally
            {
                if (__instance != null) { _sess.Remove(__instance); _notMine.Remove(__instance); }
                if (_ask != null && ReferenceEquals(_ask.Comp, __instance)) _ask = null;
            }
            return __exception;
        }

        // ------------------------------------------------------------ E7/R2 (236): okienko gracza po kazdej osadzie
        /// <summary>
        /// Postfiks VillageHostileActionCampaignBehavior.wait_menu_raiding_village_on_tick (G :504 - tick menu oczekiwania "raiding_village"; GameMenu.RunOnTick wola go
        /// tylko przy czynnym oczekiwaniu, co klatke). Zwykla klatka: jedno porownanie z null. Gdy sesja gracza czeka na decyzje - otwiera okienko (wzorzec NightRest:
        /// flaga, okienko z ticku; ZADNEGO SwitchToMenu - CLAUDE.md 7). Okienko z pauza zatrzymuje MapState (OnIdleTick), wiec tick nie biegnie, dopoki stoi;
        /// _askOpen przy ticku = okienko czeka w kolejce za innym albo ktos je zamknal bez wyboru (HideInquiry) - wtedy otwieramy znowu, najwyzej MaxStumbles razy
        /// na krok (potem ta sesja konczy jak AI - licznik "okienko zawiodlo", nic sie nie gasi).
        /// </summary>
        public static void MenuTickPostfix()
        {
            var ss = _ask;
            if (ss == null) return;
            try
            {
                if (!ss.Ask || ss.Done || !Owns(ss.Comp)) { _ask = null; return; }       // sesja skonczona albo oddana grze
                if (ss.Choice != 0 || !PopupOn) return;                                   // wybor czeka na tick kampanii; klucz zdjety - prefiks kroku konczy jak AI
                if (_askOpen)
                {
                    if (InformationManager.IsAnyInquiryActive() || StepBusy619(ss)) return;   // 619c: karta kroku czeka na klatke albo jest otwarta
                    _askOpen = false;                                                     // zamkniete bez wyboru - nieudana proba (bez petli otwierania co klatke)
                    if (++ss.AskFails >= MaxStumbles) { ss.Choice = ChoiceEnd; _dAskFail++; return; }
                }
                var me = MapEvent.PlayerMapEvent;
                if (me == null || !ReferenceEquals(me.Component, ss.Comp) || me.DiplomaticallyFinished) return;   // pokoj: Update nie biegnie - gracz konczy opcja gry
                ShowStep(ss);
            }
            catch (Exception e)
            {
                _askOpen = false;
                Stumble("R2.MenuTick", e);
                if (++ss.AskFails >= MaxStumbles && ss.Choice == 0) { ss.Choice = ChoiceEnd; _dAskFail++; }   // okienko zawodzi - ta sesja konczy jak AI (bez wylacznika)
            }
        }

        private static string DaysText(double days)
        {
            double d = Math.Max(0.1, days);
            return d < 10.0 ? F(d, "0.#") : F(d, "0");
        }

        /// <summary>Okienko pelnego kroku gracza: liczby kroku z sesji (po wczytaniu - z zapisu), wioska z ogniem i jej osady z ksiegi wiosek, plan nastepnego kroku.
        /// Tylko odczyt; przyciski ustawiaja wybor w sesji (wykonuje go prefiks kroku w ticku kampanii).</summary>
        private static void ShowStep(Sess ss) { ShowStepCore(ss, false); }

        /// <summary>619c: fromFrame - drugie wywolanie z klatki aplikacji (karta kroku, StepFrame619): bez licznikow pokazan; karta nie weszla - stare okienko.</summary>
        private static void ShowStepCore(Sess ss, bool fromFrame)
        {
            var s = Settings.Current;
            var v = ss.V; var comp = ss.Comp;
            var att = comp.AttackerSide;
            int men = att != null ? att.TroopCount : 0;
            var p = Plan(v, men, ss.Player && PlayerMainOnly, ss.Fid);   // m97-wioski: nastepny krok gracza - tylko osady wsi gry
            double rate = Math.Max(0f, s.DevastationPerRaiderDay) * men * ss.F * p.U;          // ludzi przeszukanych na dobe - ta sama regula co krok (R x N x f x u)
            bool next = !p.BurnedOut && p.M >= 1.0 && p.Work > 0.0 && rate > 0.0;
            string vname, dname; int burned, n; bool sb, wb;
            if (!VillageBook.LootNews(v, comp, out vname, out dname, out burned, out n, out sb, out wb) || string.IsNullOrEmpty(vname))
            {
                // ksiega wiosek nieczynna: wies gry i osady okregu z ludzi
                vname = v.Settlement != null && v.Settlement.Name != null ? v.Settlement.Name.ToString() : "?";
                n = Math.Max(1, (int)Math.Round(ss.Sv > 0.0 ? ss.L0 / ss.Sv : 1.0));
                burned = Math.Max(0, Math.Min(n, n - (int)Math.Round(ss.Sv > 0.0 ? p.Home / ss.Sv : n)));
            }
            int people = Math.Max(0, (int)Math.Round(ss.SHit));
            int k = Math.Max(0, Math.Min(people, (int)Math.Round(ss.SDead)));
            int o = Math.Max(0, Math.Min(people - k, (int)Math.Round(ss.SFled)));
            int c = Devastation.CaptivesLive ? Math.Max(0, Math.Min(people - k - o, (int)Math.Round(ss.SCap))) : 0;   // plan E4/9: do lochu przy koncu wygranego rabunku
            int r = people - k - o - c;
            string items = ss.STake <= 0 && ss.SBurn <= 0 ? VillageTexts.Make(VillageTexts.RaidItemsNone).ToString()
                         : ss.SBurn > 0 ? VillageTexts.Make(VillageTexts.RaidItemsBurned, "TAKEN", (int)ss.STake, "BURNED", (int)ss.SBurn).ToString()
                         : VillageTexts.Make(VillageTexts.RaidItems, "TAKEN", (int)ss.STake).ToString();
            double home = ss.Home0;
            string lost = home > 0.0 ? F((ss.SFoodBurn + ss.SFoodEat) / home, "0.0") : "0";      // dni jedzenia gospodarzy (racje / ludzie w domu - jak Famine.DaysOf)
            string ate = home > 0.0 ? F(ss.SFoodEat / home, "0.0") : "0";
            int m = Math.Max(1, (int)Math.Round(ss.M));
            string title = VillageTexts.Make(VillageTexts.RaidStepTitle, "VILLAGE", vname).ToString();
            string body = VillageTexts.Make(m >= 2 ? VillageTexts.RaidStepBodyMany : VillageTexts.RaidStepBody, "VILLAGE", vname, "M", m, "PEOPLE", people, "K", k, "C", c,
                                            "R", r, "O", o, "ITEMS", items, "GOLD", (int)ss.SGold, "DAYS_FOOD", lost, "FOOD", ate,
                                            "STANDING", Math.Max(0, n - burned), "N", n).ToString();
            if (!next) body += " " + VillageTexts.Make(VillageTexts.RaidStepNoMore).ToString();
            try { string pl = PurseLine(ss); if (pl != null) body += "\n\n" + pl; } catch (Exception e) { Stumble("PurseLine588", e); }   // 588: kiesa wsi i wziete dotad
            string end = VillageTexts.Make(VillageTexts.RaidEnd).ToString();
            string nxt = null;
            var d619 = new StepData619 { Title = title, Village = vname, M = m, People = people, K = k, C = c, R = r, O = o, Standing = Math.Max(0, n - burned), N = n,
                                         Gold = ss.SGold, Take = ss.STake, Burn = ss.SBurn, Items = items, Lost = lost, Ate = ate, Next = next,
                                         NoMore = VillageTexts.Make(VillageTexts.RaidStepNoMore).ToString() };   // 619c: liczby karty kroku (te same co tekst okienka)
            if (next)
            {
                int pm = Math.Max(1, (int)Math.Round(p.M));
                // 578 (4): doby zegara - noce obozu bez postepu (nocny postoj 577), dokladnie godzina po godzinie od teraz (srednio x 24/18 przy nocy 21-3)
                string days619 = DaysText(NightRest.RaidWallDays(p.Work / rate));
                d619.NextM = pm; d619.NextDays = days619;
                nxt = VillageTexts.Make(pm >= 2 ? VillageTexts.RaidNextMany : VillageTexts.RaidNext, "M", pm, "DAYS", days619).ToString();
                // n20-napisy: przycisk okna ma 164 px - dawny napis ("Raid the next settlement (about N days)") idzie do tekstu okna, na przycisku "Raid on"
                if (ShortLabels.On) { body += "\n\n" + nxt + "."; nxt = VillageTexts.Make(VillageTexts.RaidNextShort).ToString(); }
            }
            if (!fromFrame)
            {
                if (ss.Shown) _dShownAgain++; else { _dShown++; if (!next) _dNoNext++; }
                ss.Shown = true;
            }
            _askOpen = true;
            // Enter = "End the raid" (przycisk twierdzacy), Escape = "Raid the next settlement" (RB 4 pkt 4: odwracalne - "End Raiding" jest zawsze w menu);
            // bez nastepnej osady sam przycisk "End the raid" (Escape nic nie robi)
            Action onEnd = delegate { _askOpen = false; if (ss.Ask && ss.Choice == 0) { ss.Choice = ChoiceEnd; _dEndPopup++; } };
            Action onNext = null;
            if (next) onNext = delegate { _askOpen = false; if (ss.Ask && ss.Choice == 0) { ss.Choice = ChoiceNext; _dNext++; } };
            // 619c (RaidStepCard619): karta stylu 5 z tymi samymi wyborami - z ticku menu tylko zaznaczenie, karta w nastepnej klatce aplikacji; nie weszla - okienko
            d619.OnEnd = onEnd; d619.OnNext = onNext;
            if (!fromFrame && StepDefer619(ss)) return;
            if (fromFrame && StepCard619(ss, d619, false)) return;
            InformationManager.ShowInquiry(new InquiryData(title, body, true, next, end, nxt, onEnd, onNext), true);
        }

        /// <summary>
        /// Prefiks VOID VillageHostileActionCampaignBehavior.wait_menu_end_raiding_on_consequence (G :381-385) - jedna metoda gry dla opcji "End Raiding" i dla konca
        /// paska menu (G :99-100). Oryginal (PlayerEncounter.Finish) biegnie ZAWSZE - tu tylko: gracz konczy opcja po >= 1 spalonej osadzie w tej sesji (takze w srodku
        /// nastepnego kroku albo w stanie decyzji) = "End the raid": czesc biezacego kroku do ksiegi, lup za nia, koniec gry (punkty 0, AttackerVictory), wiec Finish
        /// finalizuje zdarzenie jako pelny rabunek (wies Looted, RaidCompleted napastnika, czujnosc). Inaczej zdarzenie konczyloby sie "odwolane" (wies Normal) mimo
        /// spalonych osad (K2). Nie dotyczy: sesja juz zakonczona (pasek 100%), 0 osad (gra: odwolany), wodz AI, walka z obroncami, pokoj.
        /// </summary>
        public static void EndRaidingPrefix()
        {
            try
            {
                var me = MapEvent.PlayerMapEvent;
                var comp = me != null ? me.Component as RaidEventComponent : null;
                if (comp == null) return;
                var ss = Decide(comp);                       // takze sesja z zapisu, zanim pobiegl pierwszy tick mapy
                if (ss == null || !ss.Player || !ss.Started || ss.Done) return;
                var def = comp.DefenderSide; var att = comp.AttackerSide;
                if (def == null || att == null || def.TroopCount > 0 || att.TroopCount <= 0 || me.DiplomaticallyFinished || me.HasWinner) return;
                if (ss.Steps < 1) { _dEndMenu0++; return; }
                double rest = Math.Min(ss.Prog, ss.Work) - ss.Struck;
                if (!ss.Ask && rest > 1e-9) StrikeChunk(ss, rest, comp);
                Loot(ss, comp);
                Win(ss, comp, me, ss.V.Settlement);
                _dEndMenu++;
            }
            catch (Exception e) { Stumble("R2.EndRaiding", e); }
        }

        /// <summary>
        /// 609-lup A: prefiks MapEvent.FinalizeEvent (VOID, oryginal biegnie ZAWSZE). Lord AI po >= 1 pelnym kroku (RaidAiContinueSteps) konczy rabunek w srodku
        /// nastepnego kroku (mysl co godzine - 580, odwrot przed wrogiem) - dokladnie jak gracz opcja "End Raiding" po >= 1 osadzie (EndRaidingPrefix): czesc biezacego
        /// kroku do ksiegi, lup za nia, Win (punkty 0, AttackerVictory) PRZED FinalizeEventAux, wiec gra konczy zdarzenie jak pelny rabunek (Looted, RaidCompleted
        /// napastnika, kara relacji, jency E4/9, czujnosc). Bez tego spalone osady konczylyby sie wsia Normal. Nie dotyczy: gracz-wodz (EndRaidingPrefix), walka
        /// z obroncami, napastnik bez ludzi, pokoj, zdarzenie z wynikiem. Zwykla klatka: jedno sprawdzenie typu komponentu.
        /// </summary>
        public static void FinalizePrefix(MapEvent __instance)
        {
            try
            {
                var comp = __instance != null ? __instance.Component as RaidEventComponent : null;
                if (comp == null || _sess.Count == 0) return;
                Sess ss;
                if (!_sess.TryGetValue(comp, out ss) || ss == null || ss.Player || !ss.Started || ss.Done || ss.Steps < 1 || !AiStepsOn) return;
                if (__instance.IsFinalized || __instance.DiplomaticallyFinished || __instance.HasWinner) return;
                var def = comp.DefenderSide; var att = comp.AttackerSide;
                if (def == null || att == null || def.TroopCount > 0 || att.TroopCount <= 0 || ss.V == null || ss.V.Settlement == null) return;
                // Recenzja 609 R2-1: koniec bez wojny (wies przeszla na frakcje w pokoju z napastnikiem - SettlementClaimant, rozpad klanu, wyjscie z krolestwa)
                // nie jest rabunkiem do konca - gra konczy go jak dzis (EndPre: lup za zrobiona czesc, pamiec 580, wies Normal)
                var alp = att.LeaderParty;
                var af = alp != null ? alp.MapFaction : null;
                var vf = ss.V.Settlement.MapFaction;
                if (af == null || vf == null || !FactionManager.IsAtWarAgainstFaction(af, vf)) return;
                double rest = Math.Min(ss.Prog, ss.Work) - ss.Struck;
                if (rest > 1e-9) StrikeChunk(ss, rest, comp);
                Loot(ss, comp);
                ss.StepCounted = true;                                       // czesciowy krok nie jest pelnym krokiem (linia doby)
                Win(ss, comp, __instance, ss.V.Settlement);
                _dAiEndMid++;
            }
            catch (Exception e) { Stumble("FinalizePrefix609", e); }
        }

        // ------------------------------------------------------------ czujnosc: VillageHealCampaignBehavior.DailyTickSettlement - prefiks (tylko odklada leczenie)
        /// <summary>608-zelazni B (linia "Zelazni - cele (608)"): doby czujnosci wsi do konca (0 - brak). Watek glowny (linia doby).</summary>
        internal static int AlertLeft(Settlement st)
        {
            try
            {
                int end;
                if (st == null || st.StringId == null || !_alert.TryGetValue(st.StringId, out end)) return 0;
                return Math.Max(0, end - Today());
            }
            catch { return 0; }
        }

        public static bool HealPrefix(Settlement settlement)
        {
            try
            {
                // recenzja E7/R1: wylacznik zdjety (MCM) - wies leczy sie jak w grze takze z czujnoscia z zapisu albo sprzed zdjecia (off = stan sprzed R1)
                if (_alert.Count == 0 || !On || settlement == null || !settlement.IsVillage || settlement.StringId == null) return true;
                int end;
                if (!_alert.TryGetValue(settlement.StringId, out end)) return true;
                var v = settlement.Village;
                if (Today() < end && v != null && v.VillageState == Village.VillageStates.Looted) { _dHealHeld++; return false; }
                return true;
            }
            catch (Exception e) { Stumble("HealPrefix", e); return true; }
        }

        // ------------------------------------------------------------ zapis (VillageBook.Export / ApplyPending)
        private static bool BadId(string id) { return string.IsNullOrEmpty(id) || id.IndexOf('|') >= 0 || id.IndexOf('=') >= 0 || id.IndexOf(';') >= 0 || id.IndexOf('/') >= 0; }

        /// <summary>"|r:id=hp0/prog/work/m/u/l0/home0/sv/struck/pd/hit/dead/fled/ref/capw/eat/loot/f/flagi[/kroki/osady/shit/sdead/sfled/sref/scap/sspal/szjedz/szloto/stowar/sspalone];...
        /// |c:id=doba;..." - sesje w toku i czujnosc. E7/R2: 12 pol kroku gracza po flagach (zapis R1 z 19 polami wczytuje sie dalej), flaga 16 = czeka na decyzje,
        /// 32 = zakonczona, a zdarzenie gracza jeszcze czeka na konsekwencje menu gry (u AI sesja zakonczona znika w tym samym ticku - do zapisu nie trafia).</summary>
        internal static void Export(StringBuilder sb)
        {
            int nr = 0, nc = 0;
            sb.Append("|r:");
            bool first = true;
            foreach (var ss in _sess.Values)
            {
                if (ss == null || !ss.Started || ss.V == null || ss.V.Settlement == null || BadId(ss.V.Settlement.StringId)) continue;
                var rs = ss.Rs;
                if (!first) sb.Append(';');
                first = false;
                int flags = (ss.BurnedOut ? 1 : 0) | (ss.UClamped ? 2 : 0) | (ss.Lord ? 4 : 0) | (ss.LootGiven ? 8 : 0) | (ss.Ask ? 16 : 0) | (ss.Done ? 32 : 0);
                sb.Append(ss.V.Settlement.StringId).Append('=')
                  .Append(F(ss.Hp0, "R")).Append('/').Append(F(ss.Prog, "R")).Append('/').Append(F(ss.Work, "R")).Append('/').Append(F(ss.M, "R")).Append('/')
                  .Append(F(ss.U, "R")).Append('/').Append(F(ss.L0, "R")).Append('/').Append(F(ss.Home0, "R")).Append('/').Append(F(ss.Sv, "R")).Append('/')
                  .Append(F(ss.Struck, "R")).Append('/').Append(F(ss.PdPend, "R")).Append('/').Append(F(ss.Hit, "R")).Append('/').Append(F(ss.Dead, "R")).Append('/')
                  .Append(F(ss.Fled, "R")).Append('/').Append(F(ss.Ref, "R")).Append('/').Append(F(rs != null ? rs.CapWould : 0.0, "R")).Append('/')
                  .Append(F(ss.EatDays, "R")).Append('/').Append(F(ss.LootDays, "R")).Append('/').Append(F(ss.F, "R")).Append('/').Append(flags.ToString(Inv))
                  .Append('/').Append(ss.Steps.ToString(Inv)).Append('/').Append(F(ss.Settl, "R")).Append('/').Append(F(ss.SHit, "R")).Append('/').Append(F(ss.SDead, "R"))
                  .Append('/').Append(F(ss.SFled, "R")).Append('/').Append(F(ss.SRef, "R")).Append('/').Append(F(ss.SCap, "R")).Append('/').Append(F(ss.SFoodBurn, "R"))
                  .Append('/').Append(F(ss.SFoodEat, "R")).Append('/').Append(ss.SGold.ToString(Inv)).Append('/').Append(ss.STake.ToString(Inv)).Append('/').Append(ss.SBurn.ToString(Inv))
                  .Append('/').Append(F(ss.Done0, "R")).Append('/').Append(F(ss.DmgOff, "R")).Append('/').Append(F(ss.HitPrev, "R"))   // 580: pola 32-34
                  .Append('/').Append(F(ss.LD0, "R"));                                                                                 // 609-lup: pole 35
                nr++;
            }
            foreach (var kv in _pendingR)                                       // wczytane, a jeszcze nieodebrane (zapis zaraz po wczytaniu) - nie gubimy
            {
                if (BadId(kv.Key)) continue;
                if (!first) sb.Append(';');
                first = false;
                sb.Append(kv.Key).Append('=').Append(kv.Value);
                nr++;
            }
            sb.Append("|c:"); first = true;
            int today = Today();
            foreach (var kv in _alert)
            {
                if (BadId(kv.Key) || kv.Value <= today) continue;
                if (!first) sb.Append(';');
                first = false;
                sb.Append(kv.Key).Append('=').Append(kv.Value.ToString(Inv));
                nc++;
            }
            // 580: pamiec przerwanych krokow "|k:id=frakcja/doba konca/zrobione/hp0/doby lupienia/trafieni;..." (starsze DLL te sekcje pomijaja)
            int nk = 0;
            sb.Append("|k:"); first = true;
            foreach (var kv in _mem)
            {
                var m = kv.Value;
                if (m == null || BadId(kv.Key) || BadId(m.Fid) || m.End <= today) continue;
                if (!first) sb.Append(';');
                first = false;
                sb.Append(kv.Key).Append('=').Append(m.Fid).Append('/').Append(m.End.ToString(Inv)).Append('/').Append(F(m.Done, "R")).Append('/').Append(F(m.Hp0, "R"))
                  .Append('/').Append(F(m.LootDays, "R")).Append('/').Append(F(m.Hit, "R"));
                nk++;
            }
            // 588 recenzja: sumy podsumowania rabunku gracza "|s:id=kiesa0/godz0/zloto/port/towar/wartosc/spalone/gracza/zjedz/sspal/noce/wArmii;..." (starsze DLL sekcje pomijaja)
            sb.Append("|s:"); first = true;
            foreach (var ss in _sess.Values)
            {
                if (ss == null || !ss.Started || !ss.Watch || ss.V == null || ss.V.Settlement == null || BadId(ss.V.Settlement.StringId)) continue;
                if (!first) sb.Append(';');
                first = false;
                sb.Append(ss.V.Settlement.StringId).Append('=').Append(F(ss.Purse0, "R")).Append('/').Append(F(ss.SessH0, "R")).Append('/').Append(ss.TGold.ToString(Inv))
                  .Append('/').Append(ss.TPort.ToString(Inv)).Append('/').Append(ss.TTake.ToString(Inv)).Append('/').Append(ss.TTakeVal.ToString(Inv)).Append('/').Append(ss.TBurn.ToString(Inv))
                  .Append('/').Append(ss.TMine.ToString(Inv)).Append('/').Append(F(ss.TFoodEat, "R")).Append('/').Append(F(ss.TFoodBurn, "R")).Append('/').Append(ss.Nights.ToString(Inv))
                  .Append('/').Append(ss.PlayerIn ? "1" : "0").Append('/').Append(ss.THerd.ToString(Inv));   // 609-lup D: pole 13 - zwierzeta stada
            }
            foreach (var kv in _pendingS)                                       // wczytane, a nieodebrane - razem z wpisem r: (inaczej zgubione)
            {
                if (BadId(kv.Key) || !_pendingR.ContainsKey(kv.Key)) continue;
                if (!first) sb.Append(';');
                first = false;
                sb.Append(kv.Key).Append('=').Append(kv.Value);
            }
            try { var s = Settings.Current; if (s != null && s.LogEnabled) Log.Info("Rabunek osada po osadzie (E7/R1): zapis - sesji " + nr + ", czujnosc " + nc + " wsi, pamiec krokow (580) " + nk + " wsi."); }
            catch { }
        }

        /// <summary>Wczytanie (VillageBook.ApplyPending - po Reset konstruktora): sesje czekaja na swoj rabunek (pierwsze wywolanie prefiksu przy tej wsi), czujnosc od razu.</summary>
        internal static void Import(string sr, string sc, string sk = null, string sm588 = null)
        {
            _pendingR.Clear(); _pendingS.Clear(); _alert.Clear(); _mem.Clear(); _pairs.Clear(); _pendingDays = 0;
            int bad = 0;
            if (!string.IsNullOrEmpty(sr))
                foreach (var item in sr.Split(';'))
                {
                    int eq = item.IndexOf('=');
                    if (eq <= 0) { if (item.Length > 0) bad++; continue; }
                    string id = item.Substring(0, eq), body = item.Substring(eq + 1);
                    int nf = body.Split('/').Length;
                    if (nf != FieldsR1 && nf != FieldsR2 && nf != FieldsR3 && nf != FieldsR4) { bad++; continue; }        // 19 pol = zapis E7/R1, 31 = z krokiem gracza (E7/R2), 34 = z pamiecia kroku (580)
                    _pendingR[id] = body;
                }
            if (!string.IsNullOrEmpty(sc))
                foreach (var item in sc.Split(';'))
                {
                    int eq = item.IndexOf('='), end;
                    if (eq <= 0 || !int.TryParse(item.Substring(eq + 1), NumberStyles.Integer, Inv, out end)) { if (item.Length > 0) bad++; continue; }
                    _alert[item.Substring(0, eq)] = end;
                }
            // 588 recenzja: sumy podsumowania gracza (s:) - 12 pol; zepsuty wpis pominiety (podsumowanie od wczytania)
            if (!string.IsNullOrEmpty(sm588))
                foreach (var item in sm588.Split(';'))
                {
                    int eq = item.IndexOf('=');
                    int nf = eq > 0 ? item.Substring(eq + 1).Split('/').Length : 0;
                    if (eq <= 0 || (nf != 12 && nf != 13)) { if (item.Length > 0) bad++; continue; }   // 609-lup: 13 pol (+ stado), 12 - zapis sprzed 609
                    _pendingS[item.Substring(0, eq)] = item.Substring(eq + 1);
                }
            // 580: pamiec przerwanych krokow (k:) - zepsuty wpis pominiety (krok od zera jak przed 580)
            if (!string.IsNullOrEmpty(sk))
                foreach (var item in sk.Split(';'))
                {
                    int eq = item.IndexOf('=');
                    if (eq <= 0) { if (item.Length > 0) bad++; continue; }
                    var a = item.Substring(eq + 1).Split('/');
                    int end; double done, hp0, ld, hit;
                    if (a.Length != 6 || BadId(a[0]) || !int.TryParse(a[1], NumberStyles.Integer, Inv, out end)
                        || !double.TryParse(a[2], NumberStyles.Float, Inv, out done) || !double.TryParse(a[3], NumberStyles.Float, Inv, out hp0)
                        || !double.TryParse(a[4], NumberStyles.Float, Inv, out ld) || !double.TryParse(a[5], NumberStyles.Float, Inv, out hit)
                        || double.IsNaN(done) || double.IsInfinity(done) || !(done > 0.0) || double.IsNaN(hp0) || double.IsNaN(ld) || double.IsInfinity(ld) || double.IsNaN(hit) || double.IsInfinity(hit))
                    { bad++; continue; }
                    _mem[item.Substring(0, eq)] = new Mem { Fid = a[0], End = end, Done = done, Hp0 = Math.Max(0.01, Math.Min(1.0, hp0)), LootDays = Math.Max(0.0, ld), Hit = Math.Max(0.0, hit) };
                }
            try
            {
                var s = Settings.Current;
                if (s != null && s.LogEnabled)
                    Log.Info("Rabunek osada po osadzie (E7/R1): wczytanie - sesji " + _pendingR.Count + ", czujnosc " + _alert.Count + " wsi, pamiec krokow (580) " + _mem.Count + " wsi" + (bad > 0 ? ", zepsute wpisy " + bad : "")
                             + (sr == null && sc == null ? " (zapis bez sekcji r:/c: - stary zapis albo bez rabunkow)" : "") + ".");
            }
            catch { }
        }

        private static void Restore(Sess ss)
        {
            var st = ss.V != null ? ss.V.Settlement : null;
            string body;
            if (st == null || st.StringId == null || !_pendingR.TryGetValue(st.StringId, out body)) return;
            _pendingR.Remove(st.StringId);
            string sbody;                                                // 588 recenzja: sumy podsumowania gracza - odbierane razem z wpisem r:
            if (_pendingS.TryGetValue(st.StringId, out sbody)) _pendingS.Remove(st.StringId); else sbody = null;
            var a = body.Split('/');
            var x = new double[18];
            for (int i = 0; i < 18; i++)
                if (!double.TryParse(a[i], NumberStyles.Float, Inv, out x[i]) || double.IsNaN(x[i]) || double.IsInfinity(x[i])) return;   // zepsuty wpis - sesja od nowa z punktow gry
            int flags;
            if (!int.TryParse(a[18], NumberStyles.Integer, Inv, out flags)) return;
            // E7/R2: 12 pol kroku gracza po flagach; zapis E7/R1 (19 pol) - jedyny krok = sesja
            bool r2 = a.Length >= FieldsR2;
            var y = new double[FieldsR2 - FieldsR1];
            if (r2)
                for (int i = 0; i < y.Length; i++)
                    if (!double.TryParse(a[FieldsR1 + i], NumberStyles.Float, Inv, out y[i]) || double.IsNaN(y[i]) || double.IsInfinity(y[i])) return;   // zepsuty wpis - sesja od nowa
            // 580: pola 32-34 (Done0, DmgOff, HitPrev) - zapis sprzed 580 bez nich: krok bez wznowienia (0)
            var z = new double[FieldsR3 - FieldsR2];
            if (a.Length >= FieldsR3)
                for (int i = 0; i < z.Length; i++)
                    if (!double.TryParse(a[FieldsR2 + i], NumberStyles.Float, Inv, out z[i]) || double.IsNaN(z[i]) || double.IsInfinity(z[i])) return;   // zepsuty wpis - sesja od nowa
            ss.Hp0 = (float)Math.Max(0.01, Math.Min(1.0, x[0])); ss.Prog = Math.Max(0.0, x[1]); ss.Work = Math.Max(0.0, x[2]); ss.M = Math.Max(0.0, x[3]);
            ss.U = Math.Max(UFloor, Math.Min(1.0, x[4])); ss.L0 = x[5]; ss.Home0 = x[6]; ss.Sv = x[7]; ss.Struck = Math.Max(0.0, x[8]); ss.PdPend = Math.Max(0.0, x[9]);
            ss.Hit = x[10]; ss.Dead = x[11]; ss.Fled = x[12]; ss.Ref = x[13];
            ss.EatDays = Math.Max(0.0, x[15]); ss.LootDays = Math.Max(0.0, x[16]); ss.F = x[17] > 0.0 ? x[17] : 1.0;
            ss.BurnedOut = (flags & 1) != 0; ss.UClamped = (flags & 2) != 0; ss.Lord = (flags & 4) != 0; ss.LootGiven = (flags & 8) != 0;
            if (r2)
            {
                ss.Steps = (int)Math.Max(0.0, Math.Min(10000.0, y[0])); ss.Settl = Math.Max(0.0, y[1]);
                ss.SHit = Math.Max(0.0, y[2]); ss.SDead = Math.Max(0.0, y[3]); ss.SFled = Math.Max(0.0, y[4]); ss.SRef = Math.Max(0.0, y[5]); ss.SCap = Math.Max(0.0, y[6]);
                ss.SFoodBurn = Math.Max(0.0, y[7]); ss.SFoodEat = Math.Max(0.0, y[8]);
                ss.SGold = (long)Math.Max(0.0, y[9]); ss.STake = (long)Math.Max(0.0, y[10]); ss.SBurn = (long)Math.Max(0.0, y[11]);
                ss.Done = (flags & 32) != 0;                              // zdarzenie gracza zapisane miedzy koncem sesji a konsekwencja menu - prefiks dalej trzyma finish
                ss.Ask = ss.Player && !ss.Done && (flags & 16) != 0;      // stan decyzji tylko u gracza-wodza (Decide ustawia Player przed Restore)
            }
            else { ss.SHit = ss.Hit; ss.SDead = ss.Dead; ss.SFled = ss.Fled; ss.SRef = ss.Ref; ss.SCap = Math.Max(0.0, x[14]); }
            ss.Done0 = Math.Max(0.0, Math.Min(ss.Work, z[0])); ss.DmgOff = Clamp01(z[1]); ss.HitPrev = Math.Max(0.0, z[2]);   // 580 (zero bez pol)
            // 609-lup: pole 35 (LD0) - zapis sprzed 609 bez niego: 0 (jedyny krok AI = sesja)
            double ld0;
            if (a.Length >= FieldsR4 && double.TryParse(a[FieldsR3], NumberStyles.Float, Inv, out ld0) && !double.IsNaN(ld0) && !double.IsInfinity(ld0)) ss.LD0 = Math.Max(0.0, Math.Min(ss.LootDays, ld0));
            ss.Started = true; ss.Restored = true;
            if (sbody != null) { try { RestoreSums(ss, sbody); } catch (Exception e) { Stumble("RestoreSums588", e); } }
            if (ss.Rs != null) { ss.Rs.Hit = ss.Hit; ss.Rs.Dead = ss.Dead; ss.Rs.CapWould = Math.Max(0.0, x[14]); }   // stan rabunku bez zapisu - odtworzony z sesji (jency E4/9, Inni)
            _dRestored++;
        }

        // ------------------------------------------------------------ doba (ArmouryBehavior - po VillageNews.Daily)
        internal static void Daily()
        {
            try
            {
                int today = Today();
                // czujnosc: wpisy po terminie albo wsie juz nie Looted
                if (_alert.Count > 0)
                {
                    var drop = new List<string>();
                    foreach (var kv in _alert) if (kv.Value <= today) drop.Add(kv.Key);
                    foreach (var k in drop) _alert.Remove(k);
                }
                // rabunki zakonczone bez OnBeforeFinalize (nie powinno sie zdarzyc) - bez wiszacych wpisow
                if (_notMine.Count > 0)
                {
                    var gone = new List<RaidEventComponent>();
                    foreach (var c in _notMine) { var me = c != null ? c.MapEvent : null; if (me == null || me.IsFinalized) gone.Add(c); }
                    foreach (var c in gone) _notMine.Remove(c);
                }
                if (_sess.Count > 0)
                {
                    var gone = new List<RaidEventComponent>();
                    foreach (var kv in _sess) { var me = kv.Key != null ? kv.Key.MapEvent : null; if (me == null || me.IsFinalized) gone.Add(kv.Key); }
                    foreach (var c in gone) { _sess.Remove(c); _dAbandoned++; }
                }
                // 580: pamiec krokow po terminie; pary bez startu w oknie petli
                if (_mem.Count > 0)
                {
                    var drop = new List<string>();
                    foreach (var kv in _mem) if (kv.Value == null || kv.Value.End <= today) drop.Add(kv.Key);
                    foreach (var k in drop) { _mem.Remove(k); _dMemExpired++; }
                }
                if (_pairs.Count > 0)
                {
                    double now = CampaignTime.Now.ToDays;
                    var drop = new List<string>();
                    foreach (var kv in _pairs) { kv.Value.Starts.RemoveAll(d => d < now - LoopDays); if (kv.Value.Starts.Count == 0) drop.Add(kv.Key); }
                    foreach (var k in drop) _pairs.Remove(k);
                }
                int unclaimed = 0;
                if (_pendingR.Count > 0 && ++_pendingDays >= 2) { unclaimed = _pendingR.Count; _pendingR.Clear(); _pendingS.Clear(); }   // sesje z zapisu bez rabunku po wczytaniu
                Line(today, unclaimed);
                LineR2(today);
            }
            catch (Exception e) { Stumble("Daily", e); }
            finally { NewDay(); }
        }

        private static double Median(List<double> xs)
        {
            if (xs.Count == 0) return double.NaN;
            var a = new List<double>(xs); a.Sort();
            int n = a.Count;
            return (n % 2) == 1 ? a[n / 2] : 0.5 * (a[n / 2 - 1] + a[n / 2]);
        }

        private static void Line(int today, int unclaimed)
        {
            var s = Settings.Current;
            if (s == null || !s.LogEnabled) return;
            int day = today - 1;
            if (!On)
            {
                if (!_offLogged)
                {
                    _offLogged = true;
                    Log.Info("Rabunek osada po osadzie (E7/R1): dzien " + day + " | WYLACZONE (" + (!s.RaidBySettlementEnabled ? "Raid By Settlement Enabled w MCM" : "latki niewpiete: " + string.Join(", ", _missing.ToArray()))
                             + ") - rabunek AI jak w E4/5 (spustoszenie od osobodni, lup z kiesy wsi E5/A7).");
                }
                if (_sess.Count == 0 && _alert.Count == 0 && _dEnded == 0) return;
            }
            double check = _dHit - _dDead - _dFled - _dRef;
            double med = Median(_dDaysPer);
            int act = 0, actR = 0;
            foreach (var ss in _sess.Values) if (ss != null && ss.Started && !ss.Done) { act++; if (ss.Restored) actR++; }
            var sb = new StringBuilder(1600);
            sb.Append("Rabunek osada po osadzie (E7/R1): dzien ").Append(day)
              .Append(" | sesji ").Append(_dEnded).Append(" (AI ").Append(_dEnded - _dPEnded).Append(", gracz ").Append(_dPEnded).Append(')')
              .Append(", krokow ").Append(_dSteps).Append(" (osad ").Append(F(_dSettl, "0")).Append(')')
              .Append(", dni na osade mediana ").Append(double.IsNaN(med) ? "-" : F(med, "0.00")).Append(" (lordowie ").Append(_dDaysPer.Count);
            if (_dDaysPer.Count > 0)
            {
                sb.Append(": ");
                for (int i = 0; i < _dDaysPer.Count && i < MaxDaysList; i++) sb.Append(i > 0 ? "/" : "").Append(F(_dDaysPer[i], "0.00"));
            }
            sb.Append(')');
            // 578: doby zegara na osade (z nocnym postojem AI) - dni na osade wyzej to doby samej pracy (LootDays)
            double medW = Median(_dWallPer);
            sb.Append(", dni zegara na osade (z nocami, 578) mediana ").Append(double.IsNaN(medW) ? "-" : F(medW, "0.00")).Append(" (krokow ").Append(_dWallPer.Count).Append(')')
              .Append(", przerwanych ").Append(_dInterrupted).Append(" (").Append(_dEnded > 0 ? F(100.0 * _dInterrupted / _dEnded, "0") : "0").Append("%)");
            sb.Append(" | trafieni ").Append(F(_dHit, "0.##")).Append(" = zabici ").Append(F(_dDead, "0.##")).Append(" + las ").Append(F(_dFled, "0.##"))
              .Append(" + jency 0 + uchodzcy ").Append(F(_dRef, "0.##")).Append(" (kontrola ").Append(F(check, "0.000")).Append("; uderzen ").Append(_dStrikes).Append(')');
            sb.Append(" | lup: zloto z kiesy wsi ").Append(_dGold).Append(" zl, towar z magazynu ").Append(_dTake).Append(" szt. (").Append(_dTakeValue).Append(" zl), spalone w rabunku ")
              .Append(_dBurn).Append(" szt. (").Append(_dBurnValue).Append(" zl), jedzenie ze spichlerza ").Append(_dEat).Append(" szt. (").Append(F(_dEat * RationsPerGrain, "0")).Append(" racji)");
            sb.Append(" | bilans (v2): zloto wodza - kiesa wsi ").Append(F(_dBal1, "0")).Append(", towar + spalone - magazyn ").Append(F(_dBal2, "0"))
              .Append(", zjedzone + do taboru - spichlerz ").Append(F(_dBal3, "0.###"));
            sb.Append(" | jency z rabunkow R1 ").Append(_dCap).Append(", zabici w stanie rabunku (RaidDead) ").Append(F(_dRaidDead, "0.#")).Append(" (zabici R1 ").Append(F(_dCheckDead, "0.#")).Append(')');
            sb.Append(" | czujnosc: wsi ").Append(_alert.Count).Append(" (nowe ").Append(_dAlertNew).Append(", leczenie wstrzymane ").Append(_dHealHeld).Append(')');
            sb.Append(" | w toku: sesji ").Append(act).Append(" (z zapisu ").Append(actR).Append("), nowych ").Append(_dStarted).Append(", podjetych z zapisu ").Append(_dRestored);
            if (unclaimed > 0) sb.Append(", z zapisu bez rabunku ").Append(unclaimed);
            sb.Append(" | okreg wypalony ").Append(_dBurnedOut).Append(", u przyciete do ").Append(F(UFloor, "0.00")).Append(' ').Append(_dUClamped)
              .Append(", oddane grze (potkniecia) ").Append(_dReleased);
            if (_dAbandoned > 0) sb.Append(", porzucone bez konca rabunku ").Append(_dAbandoned);
            // 580: pamiec przerwanych krokow i petle startow
            sb.Append(" | pamiec krokow (580, ").Append(s.RaidKeepsStepProgress ? "TAK" : "NIE - Raid Keeps Step Progress w MCM").Append("): zapamietane przy przerwaniu ").Append(_dMemSaved)
              .Append(" (praca tych sesji ").Append(F(_dMemSavedWork, "0.#")).Append(" ludzi), wznowione z pamieci ").Append(_dMemResumed)
              .Append(" (odzyskana praca ").Append(F(_dMemResumedWork, "0.#")).Append(" ludzi, sr. czesc kroku ").Append(_dMemResumed > 0 ? F(_dMemQ0 / _dMemResumed, "0.00") : "-")
              .Append(", przycieta - krok mniejszy ").Append(F(_dMemCut, "0.#")).Append("), pamiec innej frakcji (zostaje) ").Append(_dMemOther)
              .Append(", po terminie ").Append(_dMemExpired).Append(", skreslone po pelnym kroku ").Append(_dMemDropped);
            if (_dMemOff > 0) sb.Append(", pominiete - klucz NIE ").Append(_dMemOff);
            sb.Append(", w pamieci ").Append(_mem.Count).Append(" wsi");
            {
                int loops = 0, best = 0; Pair bp = null;
                foreach (var p in _pairs.Values) { int n = p.Starts.Count; if (n >= LoopStarts) { loops++; if (n > best) { best = n; bp = p; } } }
                sb.Append(" | petle (ta sama para wodz-wies >= ").Append(LoopStarts).Append(" startow w ").Append(LoopDays).Append(" dobach): par ").Append(loops);
                if (bp != null) sb.Append(", najwiecej ").Append(bp.Who).Append(" -> ").Append(bp.Where).Append(' ').Append(best).Append(" startow (wznowien z pamieci ").Append(bp.Resumed).Append(')');
            }
            // 609-lup: kroki AI na sesje, udzial sR, zloto i towar jako czesc kiesy / magazynu sesji, zboze do taboru, spalone racje
            {
                double mSt = Median(_dAiStepsPer), mSr = Median(_dSRList), mG = Median(_dGoldPct), mT = Median(_dStorePct);
                sb.Append(" | 609 lup (krok po kroku AI ").Append(s.RaidAiContinueSteps ? "TAK" : "NIE").Append(", z zasiegu ").Append(s.RaidLootByReach ? "TAK" : "NIE")
                  .Append(", zboze do taboru ").Append(s.RaidFoodToCapacity ? "TAK" : "NIE").Append("): sesji AI ").Append(_dAiSess)
                  .Append(", kroki AI na sesje mediana ").Append(double.IsNaN(mSt) ? "-" : F(mSt, "0.#"))
                  .Append(" (dalej ").Append(_dAiNext).Append(", koniec: wypalone ").Append(_dAiStopBurned).Append(", pelne wozy ").Append(_dAiStopFull)
                  .Append(", zagrozenie ").Append(_dAiStopThreat).Append(" w tym odsiecz ").Append(_dAiStopRelief).Append(", w srodku kroku po >= 1 osadzie ").Append(_dAiEndMid).Append(')')
                  .Append(", sR mediana ").Append(double.IsNaN(mSr) ? "-" : F(mSr, "0.000")).Append(" (krokow ").Append(_dSRList.Count).Append(')')
                  .Append(", zloto % kiesy mediana ").Append(double.IsNaN(mG) ? "-" : F(mG, "0.0")).Append(" (sesji ").Append(_dGoldPct.Count).Append(')')
                  .Append(", towar % magazynu mediana ").Append(double.IsNaN(mT) ? "-" : F(mT, "0.0")).Append(" (sesji ").Append(_dStorePct.Count).Append(')')
                  .Append(", zboze do taboru ").Append(_dGrainTab).Append(" szt. (").Append(F(_dGrainTab * RationsPerGrain, "0")).Append(" racji)")
                  .Append(", spalone racje (ponad uderzenia) ").Append(F(_dGrainBurn, "0"));
            }
            sb.Append(" | czas ").Append(F(_dTicks * 1000.0 / Stopwatch.Frequency, "0.0")).Append(" ms");
            if (_dHaltTicks > 0) sb.Append(" | postoj nocny gracza (577): tykniec rabunku bez postepu ").Append(_dHaltTicks);
            if (_dHaltTicksAi > 0) sb.Append(" | postoj nocny lordow AI (578): tykniec rabunku bez postepu ").Append(_dHaltTicksAi);
            sb.Append(" | potkniecia ").Append(_dStumbles).Append('.');
            Log.Info(sb.ToString());
        }

        /// <summary>E7/R2: linia doby okienka gracza - tylko w dobach, w ktorych gracz rabowal (albo jego sesja jest w toku).</summary>
        private static void LineR2(int today)
        {
            var s = Settings.Current;
            if (s == null || !s.LogEnabled) return;
            int live = 0, wait = 0;
            foreach (var ss in _sess.Values) if (ss != null && ss.Player && ss.Started && !ss.Done) { live++; if (ss.Ask) wait++; }
            int any = _dPStarted + _dPEnded + _dPSteps + _dAsk + _dShown + _dShownAgain + _dNext + _dEndPopup + _dEndMenu + _dEndMenu0 + _dAutoEnd + _dAskFail;
            if (any == 0 && live == 0) return;
            var sb = new StringBuilder(700);
            sb.Append("Okienko rabunku gracza (E7/R2): dzien ").Append(today - 1)
              .Append(" | okienko ").Append(PopupOn ? "TAK" : (!s.RaidPlayerStepPopup ? "NIE (Raid Player Step Popup w MCM - gracz jak AI)" : "NIE (latki niewpiete - gracz jak AI)"))
              .Append(" | sesji gracza: nowych ").Append(_dPStarted).Append(", zakonczonych ").Append(_dPEnded).Append(" (spalone ").Append(_dPWon)
              .Append(", odwolane przy 0 osadach ").Append(_dPCalled).Append(", przerwane po >= 1 osadzie ").Append(_dPBroken).Append(')')
              .Append(" | krokow pelnych ").Append(_dPSteps).Append(" (osad ").Append(F(_dPSettl, "0")).Append(')')
              .Append(" | okienek ").Append(_dShown).Append(" z ").Append(_dAsk).Append(" decyzji (ponownie ").Append(_dShownAgain).Append(", bez nastepnej osady ").Append(_dNoNext).Append(')')
              .Append(" | wybory: nastepna ").Append(_dNext).Append(", koniec ").Append(_dEndPopup)
              .Append("; End Raiding po >= 1 osadzie ").Append(_dEndMenu).Append(", przy 0 osadach ").Append(_dEndMenu0)
              .Append("; koniec bez okienka (klucz zdjety w decyzji) ").Append(_dAutoEnd).Append(", okienko zawiodlo ").Append(_dAskFail)
              .Append(" | w toku ").Append(live).Append(" (w decyzji ").Append(wait).Append(").");
            Log.Info(sb.ToString());
        }

        // ------------------------------------------------------------ wpiecia (SubModuleMain - po Devastation)
        internal static void ApplyAll(Harmony h)
        {
            _wired.Clear(); _missing.Clear(); _ready = false;
            if (h == null) { _missing.Add("Harmony"); StartLine(); return; }
            try
            {
                var hp = AccessTools.PropertySetter(typeof(Settlement), "SettlementHitPoints");
                var dmg = AccessTools.PropertySetter(typeof(RaidEventComponent), "RaidDamage");
                var bs = AccessTools.PropertySetter(typeof(MapEvent), "BattleState");
                if (hp != null) _setHp = (Action<Settlement, float>)Delegate.CreateDelegate(typeof(Action<Settlement, float>), hp); else _missing.Add("Settlement.SettlementHitPoints (setter)");
                if (dmg != null) _setDmg = (Action<RaidEventComponent, float>)Delegate.CreateDelegate(typeof(Action<RaidEventComponent, float>), dmg); else _missing.Add("RaidEventComponent.RaidDamage (setter)");
                if (bs != null) _setBs = (Action<MapEvent, BattleState>)Delegate.CreateDelegate(typeof(Action<MapEvent, BattleState>), bs); else _missing.Add("MapEvent.BattleState (setter)");
            }
            catch (Exception e) { _missing.Add("settery (" + e.GetType().Name + ")"); Log.Error("DistrictRaid.ApplyAll(settery)", e); }
            if (_setHp == null || _setDmg == null || _setBs == null) { StartLine(); return; }
            bool upd = false, end = false;
            try
            {
                var m = AccessTools.Method(typeof(RaidEventComponent), "Update", new[] { typeof(bool).MakeByRefType() });
                if (m != null && m.DeclaringType == typeof(RaidEventComponent))
                {
                    h.Patch(m, prefix: new HarmonyMethod(typeof(DistrictRaid), nameof(UpdatePrefix)) { priority = Priority.First });
                    upd = true; UpdWired = true; _wired.Add("krok rabunku (Update, First)");
                }
                else _missing.Add("RaidEventComponent.Update");
            }
            catch (Exception e) { _missing.Add("RaidEventComponent.Update (" + e.GetType().Name + ")"); Log.Error("DistrictRaid.ApplyAll(Update)", e); }
            if (upd)
            {
                try
                {
                    var m = AccessTools.Method(typeof(RaidEventComponent), "OnBeforeFinalize");
                    if (m != null && m.DeclaringType == typeof(RaidEventComponent) && m.GetParameters().Length == 0)
                    {
                        h.Patch(m, prefix: new HarmonyMethod(typeof(DistrictRaid), nameof(EndPre)) { priority = Priority.First },
                                   finalizer: new HarmonyMethod(typeof(DistrictRaid), nameof(EndFin)) { priority = Priority.First });
                        end = true; _wired.Add("koniec rabunku (OnBeforeFinalize)");
                    }
                    else _missing.Add("RaidEventComponent.OnBeforeFinalize");
                }
                catch (Exception e) { _missing.Add("RaidEventComponent.OnBeforeFinalize (" + e.GetType().Name + ")"); Log.Error("DistrictRaid.ApplyAll(OnBeforeFinalize)", e); }
                // 609-lup A: koniec rabunku AI w srodku kroku po >= 1 osadzie jak "End Raiding" gracza. Brak - taki rabunek konczy sie jak przerwany (Normal, pamiec 580)
                try
                {
                    // Recenzja 609 R2-3: prywatna FinalizeEventAux (duza - JIT jej nie wkleja; publiczna FinalizeEvent to jednolinijkowiec - wklejenie albo zawieszenie GC
                    // na malej metodzie z detourem, 19.10). Zwykly koniec (FinishBattle) tez tu wchodzi - prefiks go pomija (Done, HasWinner, DiplomaticallyFinished)
                    var m = AccessTools.Method(typeof(MapEvent), "FinalizeEventAux", Type.EmptyTypes);
                    if (m != null && m.DeclaringType == typeof(MapEvent))
                    {
                        h.Patch(m, prefix: new HarmonyMethod(typeof(DistrictRaid), nameof(FinalizePrefix)) { priority = Priority.First });
                        _wired.Add("609 koniec AI po >= 1 osadzie (MapEvent.FinalizeEventAux)");
                    }
                    else _missing.Add("MapEvent.FinalizeEventAux (609: przerwany rabunek AI po >= 1 osadzie konczy sie jak przerwany)");
                }
                catch (Exception e) { _missing.Add("MapEvent.FinalizeEventAux (" + e.GetType().Name + ")"); Log.Error("DistrictRaid.ApplyAll(FinalizeEventAux)", e); }
            }
            try
            {
                var m = AccessTools.Method(typeof(VillageHealCampaignBehavior), "DailyTickSettlement", new[] { typeof(Settlement) });
                if (m != null)
                {
                    h.Patch(m, prefix: new HarmonyMethod(typeof(DistrictRaid), nameof(HealPrefix)));
                    _wired.Add("czujnosc (VillageHealCampaignBehavior.DailyTickSettlement)");
                }
                else _missing.Add("VillageHealCampaignBehavior.DailyTickSettlement (czujnosc nieczynna - wies leczy sie jak w grze)");
            }
            catch (Exception e) { _missing.Add("DailyTickSettlement (" + e.GetType().Name + ")"); Log.Error("DistrictRaid.ApplyAll(czujnosc)", e); }
            // prefiks Update bez konca rabunku liczylby sesje bez rozliczenia - R1 czynne tylko z obiema latkami
            _ready = upd && end;
            StartLine();
            ApplyPopup(h);
        }

        /// <summary>
        /// E7/R2: dwie latki menu rabunku gracza (metody prywatne statyczne VillageHostileActionCampaignBehavior - klasa bez konstruktora statycznego, wiec wpiecie
        /// przy starcie gry jest bezpieczne; PeopleUnit lata te sama klase od E4). Okienko czynne tylko z OBIEMA: sam tick bez prefiksu "End Raiding" zostawialby
        /// rabunek po spalonej osadzie jako "odwolany" (K2). Brak - gracz jak AI (jeden krok i koniec), R1 bez zmian.
        /// </summary>
        private static void ApplyPopup(Harmony h)
        {
            _wired2.Clear(); _missing2.Clear(); _popupReady = false;
            bool tick = false, cons = false;
            if (!_ready) _missing2.Add("rabunek osada po osadzie (E7/R1) nieczynny");
            else
            {
                try
                {
                    var m = AccessTools.Method(typeof(VillageHostileActionCampaignBehavior), "wait_menu_raiding_village_on_tick", new[] { typeof(MenuCallbackArgs), typeof(CampaignTime) });
                    if (m != null && m.IsStatic)
                    {
                        h.Patch(m, postfix: new HarmonyMethod(typeof(DistrictRaid), nameof(MenuTickPostfix)));
                        tick = true; _wired2.Add("okienko (tick menu raiding_village)");
                    }
                    else _missing2.Add("VillageHostileActionCampaignBehavior.wait_menu_raiding_village_on_tick");
                }
                catch (Exception e) { _missing2.Add("wait_menu_raiding_village_on_tick (" + e.GetType().Name + ")"); Log.Error("DistrictRaid.ApplyPopup(tick)", e); }
                try
                {
                    var m = AccessTools.Method(typeof(VillageHostileActionCampaignBehavior), "wait_menu_end_raiding_on_consequence", new[] { typeof(MenuCallbackArgs) });
                    if (m != null && m.IsStatic)
                    {
                        h.Patch(m, prefix: new HarmonyMethod(typeof(DistrictRaid), nameof(EndRaidingPrefix)));
                        cons = true; _wired2.Add("End Raiding (wait_menu_end_raiding_on_consequence)");
                    }
                    else _missing2.Add("VillageHostileActionCampaignBehavior.wait_menu_end_raiding_on_consequence");
                }
                catch (Exception e) { _missing2.Add("wait_menu_end_raiding_on_consequence (" + e.GetType().Name + ")"); Log.Error("DistrictRaid.ApplyPopup(End Raiding)", e); }
            }
            _popupReady = _ready && tick && cons;
            var s = Settings.Current;
            Log.Info("Okienko rabunku gracza (E7/R2): latki przy starcie gry - " + (_popupReady ? "GOTOWE" : "NIECZYNNE (gracz rabuje jak AI: jeden krok i koniec)")
                     + "; wpiete: " + (_wired2.Count > 0 ? string.Join(", ", _wired2.ToArray()) : "nic")
                     + "; BRAK: " + (_missing2.Count > 0 ? string.Join(", ", _missing2.ToArray()) : "-")
                     + (s != null ? "; ustawienie startowe przed MCM: klucz " + (s.RaidPlayerStepPopup ? "TAK" : "NIE") : "") + ".");
        }

        private static void StartLine()
        {
            var s = Settings.Current;
            Log.Info("Rabunek osada po osadzie (E7/R1): latki przy starcie gry - " + (_ready ? "GOTOWE" : "NIECZYNNE") + "; wpiete: " + (_wired.Count > 0 ? string.Join(", ", _wired.ToArray()) : "nic")
                     + "; BRAK: " + (_missing.Count > 0 ? string.Join(", ", _missing.ToArray()) : "-")
                     + (s != null ? "; ustawienia startowe przed MCM (stan - linia doby): klucz " + (s.RaidBySettlementEnabled ? "TAK" : "NIE") + ", oddzial " + s.RaidDetachmentMen
                                    + " ludzi, czujnosc najwyzej " + s.RaidAlertMaxDays + " dob, R " + F(Math.Max(0f, s.DevastationPerRaiderDay), "0.##") + " czlowieka na zbrojnego na dobe" : "") + ".");
        }
    }
}
