using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Armoury
{
    /// <summary>
    /// 204 "Jazda na strzelca" (26.10, Jeff ok. 22:15 po bitwie z WGRANIEM 126: "w bitwie strzelam do jezdzca nawet jak nie trafie a jezdzcy widza ze do nich
    /// strzelam to nie stoja jak kretyni tylko jada w moim kierunku, maja mnie odstraszac nawet jak strzelam do ich piechoty, nawet jak strzelam obok nich ...
    /// za malo sa agresywni maja oslaniac i pilnowac i bronic sie"; zasada stala "AI robi wszystko aby nie dac sie zabic"). Klucz RidersRunDownShooters.
    /// Przyczyna (log Jeffa 26.10 21:57 / 22:07, projekt 204): kontra 157 wchodzila tylko po trafieniu samego jezdzca, pomijala szyk w "szarzy" (przejazd RBM
    /// 56 z 58 s), najwyzej 2 jezdzcow na 20 s; RBM nie szarzuje na konnego strzelca (RBMBehaviorCavalryCharge ChargeCavalry / ChargeHorseArchers = false,
    /// cel tylko ClosestSignificantlyLargeEnemyFormation), a rozkazy calego szyku nadpisuje kazdy wolny tick zachowania - zostaje sterowanie pojedynczym
    /// jezdzcem (wzor 148/157 i NavalDLC Quest5SetPieceBattleMissionController: SetAutomaticTargetSelection(false) + SetTargetAgent).
    ///
    /// WYKRYCIE (glowny watek, kolejka zdarzen 140 - ShieldsUp.Drain wola OnFire przed bramkami 140, wiec dziala takze przy kluczu 140 NIE): konny czlowiek
    /// (MountAgent != null) z druzyny wroga, ktorego pocisk: trafil czlowieka albo konia strony (trafienie), upadl w 4.5 m od jej ludzi (pudlo - punkt zderzenia,
    /// MissRadius 140), strzal AI z celem w czlowieka strony (cel AI), strzal gracza / AI bez celu - punkt upadku z balistyki 140 w 8 m od ludzi (pudlo) albo
    /// tor wylot-upadek w 8 m od krawedzi szyku strony (przelot; promien szyku najwyzej 40 m - RadiusCap 148). Zapytania o ludzi najwyzej 12 na klatke
    /// (QueriesPerFrame 140, licznik "ponad limit klatki"). Strzelec zauwazony = Threat; kazdy jego dalszy strzal liczy sie do okna 5 s (dwie strony bitwy -
    /// kazdy jego pocisk leci w te strone).
    /// ODPOWIEDZ (pass co 1 s, sterowanie co 0.25 s - PassEvery / TrackEvery 148): poziom L1 oddzial (2 + padlo od niego - PerVictim 148 jeden za jednego)
    /// z najblizszego szyku konnicy, ktory NIE szarzuje (szarza wodza zostaje); L2 caly szyk (strzelec w 110 m od szyku konnicy - zasieg szarzy oslony RBM
    /// i odleglosc zatrzymania szarzy RBM, albo ShieldsUpFormationShots pociskow w 5 s, albo ktos padl od niego): wszyscy wolni jezdzcy najblizszego szyku
    /// (takze w szarzy RBM, poza zwarciem) i kazdego szyku konnicy w 110 m; L3 cala jazda (dalszy ogien - znowu tyle pociskow w 5 s po 5 s od L2): kazdy szyk
    /// konnicy strony w 250 m (MaxFromMain 148, noca polowa). Samotny nekajacy (bez nietknietej formacji swojej strony w 80 m - IntactRadius 148) zawsze
    /// co najmniej L2; strona, ktora wrog lamie (Broke 148), tylko L1 - chyba ze nekajacy samotny.
    /// Jezdziec: AI, konno, z bronia do walki wrecz (konny lucznik z amunicja - rola strzelecka), nie bohater (149), nie chorazy (RBM), nie smok, nie umarly,
    /// nie w panice / odwrocie (139/143), nie w poscigu 148, nie zajety (CanBeAssignedForScriptedMovement - gra), nie w zwarciu (wrog inny niz strzelec w 6 m -
    /// RaiseNear 140; najwyzej 64 zapytania na pass - QueriesPerPass 140), kon nie zajechany (HorseAiRestBelow 136), w 250 m od strzelca, po przerwie 30 s
    /// (CounterCool 157). Szyki gracza (PlayerForm), szyki w odwrocie (rozkaz Retreat albo BehaviorRetreat) - nigdy.
    /// Sterowanie: cel na strzelca + pozycja skryptowa co 0.25 s (najwyzej 96 na krok - TrackPerStep 148): co drugi jezdziec w punkt przeciecia (wyprzedzenie
    /// min(v_strzelca x d / v_jezdzca, d)), co drugi odcina ucieczke (punkt 30 m za strzelcem od strony naszego szyku - odleglosc oslony RBM pod ostrzalem);
    /// w 30 m prosto na niego. Strzelec w 15 m od nietknietego szyku pieszego swojej strony (CounterFootGap 157): zaslona 30 m przed wlasnym szykiem pieszym,
    /// bez wjazdu w wlocznie. Lucznicy (piesi i konni) strony w zasiegu (MissileRangeAdjusted / MaximumMissileRange gry) dostaja cel na strzelca, gdy nikt
    /// z ich strony nie stoi w 8 m od niego (LandRadius 140 - FF); najwyzej 96 nowych na pass.
    /// Koniec epizodu: strzelec padl (od jezdzcow / innych), odpedzony (dalej niz jego zasieg od kazdego szyku strony i cisza ShieldsUpHoldSeconds), wszyscy
    /// jezdzcy zawroceni (konie, smycz 250 m od miejsca szyku, odwrot wodza, panika), koniec bitwy, klucz. Jezdziec po powrocie: cel automatyczny, pozycja
    /// skryptowa zdjeta (jak 148), przerwa 30 s.
    /// Watki: OnFire / pass / krok - glowny watek; OnHit bywa z ticku asynchronicznego - tylko tablice wedlug Agent.Index i Interlocked, ciosy w strzelca do
    /// kolejki pod lockiem. Nic nie trafia do zapisu - stan jednej misji (Begin / End). Wyjatek = licznik "potkniecia jazda" (bez wylacznika).
    /// Linie: "Jazda na strzelca (204) start / poziom / kontakt / koniec" (najwyzej 12 na bitwe) i "Jazda na strzelca (204): misja ..." raz na bitwe polowa.
    /// Recenzja 204: strzelec AI w nietknietym szyku swojej strony (szyk konnych lucznikow) = zagrozenie szyku - tylko L1, z jednego szyku najwyzej PerVictim
    /// jezdzcow naraz na wszystkich takich strzelcow (FormGroup); czlowiek 204 z wrogiem innym niz strzelec w RaiseNear oddany grze (zwarcie, wlasny limit zapytan
    /// z obrotem, zwarcie zapamietane ShieldsUp.Window s); jezdziec w CounterFootGap od nietknietego szyku strony strzelca zawraca (jak OIntact 148); zapytanie
    /// o zwarcie tylko dla potrzebnych najblizszych; sprawdzenie swoich przy strzelcu ma wlasny limit (bez niego cel lucznikow zdjety); odpedzony i odciecie
    /// mierzone od ludzi szyku, ktorzy nie jada za strzelcem (FI.Rest).
    /// Recenzja 204 (2): koszt passu ograniczony - najwyzej ThreatsPerPass strzelcow na pass (gracz i nekajacy testu zawsze, reszta po kolei z obrotem) i najwyzej
    /// ScanPerPass ludzi przejrzanych w szykach (Take / RangedPass; reszta w nastepnym passie), czas passu mierzony (linia bitwy "koszt passu"); strona, ktora
    /// wrog lamie (i strzelec w szyku), obniza juz podniesiony poziom do L1 i oddaje nadwyzke jezdzcow ponad oddzial (powrot "nadwyzka po obnizeniu", przerwa).
    /// Recenzja 204 (3): sprawdzenie swoich w 8 m od strzelca (zdjecie celu lucznikow) co pass dla kazdego strzelca z lucznikami 204, takze odlozonego w obrocie;
    /// do limitu przegladu licza sie tylko ludzie do wziecia (nie juz pod 204, nie piesi / bez amunicji), gracz i nekajacy testu najwyzej pol limitu.
    /// </summary>
    internal static partial class HorsePursuit
    {
        // ------------------------------------------------------------ stale 204 (zrodla - opis klasy)
        internal const float HuntClose = 110f;       // RBM: zasieg szarzy oslony skrzydla pod ostrzalem i odleglosc zatrzymania szarzy
        internal const float HuntScreen = 30f;       // RBM: oslona skrzydla pod ostrzalem 30 m przy wlasnej piechocie
        private const int HuntMaxLines = 12;         // linii epizodow na bitwe
        private const int HuntBlowCap = 256;
        // recenzja 204 (koszt): strzelcow na pass (2 x QueriesPerFrame 140; gracz i nekajacy testu poza limitem) i ludzi przejrzanych w szykach na pass
        // (8 x QueriesPerPass 140) - bez tego pass rosl jak strzelcy x jezdzcy (100 konnych lucznikow AI x 300 jezdzcow = dziesiatki tysiecy sprawdzen co 1 s)
        private const int ThreatsPerPass = 2 * ShieldsUp.QueriesPerFrame;
        private const int ScanPerPass = 8 * ShieldsUp.QueriesPerPass;

        private const byte RoleIntercept = 0, RoleCut = 1, RoleRanged = 2;
        // wykrycie
        private const int DHit = 0, DMiss = 1, DPass = 2, DAi = 3, DKinds = 4;
        private static readonly string[] DName = { "trafienie", "pudlo", "przelot", "cel AI" };
        // wynik epizodu
        private const int HDownRiders = 0, HDownOthers = 1, HAway = 2, HLeash = 3, HHorses = 4, HRetreat = 5, HEnded = 6, HOther = 7, HKinds = 8;
        private static readonly string[] HName = { "padl od jezdzcow", "padl od innych", "odpedzony", "uszedl poza smycz", "konie", "odwrot wodza", "koniec bitwy", "inne" };
        // koniec jezdzca / lucznika
        // recenzja 204: UMelee - wrog inny niz strzelec w RaiseNear (bron sie sam), UIntact - jezdziec w CounterFootGap od nietknietego szyku strony strzelca
        // (bez wjazdu w jego szyk, jak OIntact 148), UNoCheck - lucznicy bez sprawdzenia swoich przy strzelcu (limit zapytan) - cel zdjety
        private const int UGone = 0, UPanic = 1, UHorse = 2, ULeash = 3, URetreat = 4, UPlayer = 5, UKey = 6, UEnded = 7, UOther = 8, UThreat = 9, URange = 10, UFriend = 11,
                          UMelee = 12, UIntact = 13, UNoCheck = 14, UTrim = 15, UTime = 16, UZone = 17, UPs344 = 18, URole = 19, UKinds = 20;   // UTrim - recenzja 204 (2): nadwyzka po obnizeniu poziomu; UTime - 283: piechota 60 s
        // nie wyslani (rozni ludzie)
        private const int NwMelee = 0, NwPanic = 1, NwChase = 2, NwHero = 3, NwBanner = 4, NwHorse = 5, NwFar = 6, NwPlayer = 7, NwLosing = 8, NwBusy = 9, NwCool = 10,
                          NwQuery = 11, NwOther = 12, NwIntact = 13, NwZone = 14, NwKinds = 15;   // 333: UZone / NwZone - strefa armii strzelca (HorsePursuit.Bait333.cs)
        private static readonly string[] LName = { "-", "oddzial", "szyk", "cala jazda" };

        private sealed class Threat
        {
            public Agent S;
            public int Side, SSide, First = -1, Level, MeleeEver, Melee, Ranged, RidersLost, Blows, LastEnd = -1, Ep;
            public int Hits, Misses, Pass, AiTgt;
            public readonly Queue<float> Shots = new Queue<float>();
            public float LastFire, L2At, Start, FirstContact = -1f, MaxFar;
            public bool Active, Screen, LosingNoted;
            public int FfPass = -1;   // recenzja 204 (3): pass, w ktorym sprawdzono swoich przy strzelcu (_hPassN)
            public bool Group;   // recenzja 204: strzelec AI w nietknietym szyku swojej strony (konni lucznicy szykiem) - tylko L1, wspolny limit PerVictim z szyku
            public Vec2 ScreenC = Vec2.Invalid, EscC = Vec2.Invalid;
            public float ScreenR;
            public readonly List<Hunter> Hs = new List<Hunter>();
            // 283: rodzaj (pocisk / cios, konno / pieszo - na zywo), ofiara (szyk, lucznicy, chorazy, wodz), tier, piechota, postoje, linie epizodu
            public int Kind, Tier = 1, MeleeHits, Foot, FootEver, Halt4, Halt5, DownAtEnd;
            public float LastShot = -1f, LastMelee = -1f, GoneAt = -1f;
            public float FootCool;   // recenzja 283 (3): do kiedy piechota (R2) nie rusza na tego nekajacego po powrocie ze smyczy / czasu / konny uszedl
            public bool Lone, Leader, OnArchers, OnBanner, H4Used, H5Used, Line204, Rx, DownByResp;
            public Formation VicF, LeaderF;
            public Vec2 VicAt = Vec2.Invalid;   // 550: miejsce ofiary / sztandaru (smycz R2 szyku ofiary przy szerokiej linii)
            public readonly HashSet<Formation> BannerFs = new HashSet<Formation>();   // recenzja 550 (1): szyki, przy ktorych sztandarze byl juz pierwszy kontakt (szkoda raz na szyk)
            public float LastHarm = -1f;   // 311a: ostatnie trafienie czlowieka strony pociskiem (zegar epizodu oslony)
            public CovEp Cov;              // 311a: epizod oslony (null - brak)
            public bool Z333;              // 333: brama strefy armii strzelca dziala (konny i pieszy strzelec, klucz; bez nekajacego wrecz 283)
            public Formation ZEx;          // 333: szyk samego strzelca (poza strefa)
            public float Gap333 = float.MaxValue;   // 333: odleglosc strzelca od strefy swojej armii (ostatni pass)
            public readonly St344 Q = new St344();   // 344: stan grupy wobec strzelca (HorsePursuit.Front344.cs)
        }

        private sealed class Hunter
        {
            public Agent A;
            public Formation F;
            public Threat T;
            public byte Role;
            public bool Group;   // wyslany na strzelca w szyku (licznik FormGroup)
            public float Start, Range;
            public int Fails;
            public bool Step;   // 283: lucznik na punkcie kroku (pozycja skryptowa - zdejmuje EndHunter)
            public int Blk;     // 283: passow z rzedu z FriendInWay silnika
            public Vec2 StepAt = Vec2.Invalid;   // poprawka 132b: punkt kroku (ponowna pozycja z NoAttack / bez)
            public bool Hold;                     // poprawka 132b: krok z NoAttack (nekajacy wrecz w zwarciu ze swoimi)
            public Formation Home;                // poprawka 132b: R2 straz strzelcow - smycz od szyku strzezonego, nie od swojego
            public Vec2 Anchor = Vec2.Invalid;    // 291: R2 - smycz od miejsca wyslania (szyk idzie dalej z armia, ArmyMarchesPastHarassers)
            public bool Anchor550;                // 550b: Anchor = miejsce ofiary / sztandaru (nie 291 - bez licznika _l291LeashBack)
            public Vec2 RideFrom = Vec2.Invalid;  // 291b: jezdziec - srodek ludzi szyku przy wyslaniu (smycz LeashHome, gdy w poscigu jedzie caly szyk)
            public float LeashAt = -1f;           // 305c: chwila ostatniego sprawdzenia smyczy piechoty (czas do nastepnego - z odstepu)
            public byte Cov, CovSt;               // 311a: rola oslony (CvFlankL/R, CvRushL/R; 0 - brak), stan obchodzacego (w drodze / stoi)
            public int CovBlind;                  // 311a: kontroli z rzedu bez linii u stojacego obchodzacego
            public float Leash;                   // 311a: smycz szturmujacego (0 - InfRearm jak R2)
            public float CovAt;                   // 311a (recenzja 4): chwila wyslania obchodzacego na punkt (limit drogi CovMoveMax)
            public byte Z4;                       // 344: rola wobec strzelca - ZFrontRole (stoi przodem), ZKontraRole (kontra calej grupy) - HorsePursuit.Front344.cs
            public Vec2 FrontAt = Vec2.Invalid;   // 344: punkt frontu (pozycja przy wejsciu w F, przycieta przed strefa)
        }

        private struct FI
        {
            public Formation F;
            public Vec2 C;
            public Vec2 Rest;   // recenzja 204: srodek ludzi szyku bez jezdzcow 204 (odpedzony / kierunek odciecia - mediana szyku jedzie z poscigiem)
            public float R;
            public int N;
            public bool Cav, Ha, Foot, Rng, Player, Retreat, Charging;
            public bool Role;      // 441: szyk w roli jazdy Armoury (Player = true - jeden wlasciciel; bez licznika szyku gracza)
            public float Gap;      // 283: odleglosc do najblizszego szyku wroga (poprawka 132b: nietknietego - od IntactMin ludzi; bez takiego MarchToContact.EnemyGap)
            public bool Engaged;   // 283: w zwarciu (Gap <= ContactGap 25 m)
            public float D;        // poprawka 132b: glebokosc szyku (Formation.Depth - miara EnemyGap)
            public float FootGap;  // poprawka 132b: odleglosc do najblizszego nietknietego PIESZEGO szyku wroga (postoj R4/R5 - linia wroga, nie jezdzcy wokol)
            public bool Pf;        // 283: oslona skrzydla (BehaviorProtectFlank)
            public Agent Cap;      // 283: dowodca szyku (R6)
        }

        // ------------------------------------------------------------ stan misji (glowny watek)
        private static bool _hKey;
        private static float _hold = 8f;
        private static int _shots3 = 3, _hFrameQ, _hQPass, _hNewRanged, _hRot, _hQChk, _hQFriend, _hChkRot;
        private static readonly Dictionary<Agent, Threat> Threats = new Dictionary<Agent, Threat>();
        private static readonly List<Threat> ThreatList = new List<Threat>();
        private static readonly List<Threat> ThreatTmp = new List<Threat>();
        private static readonly Dictionary<Agent, Hunter> Hunters = new Dictionary<Agent, Hunter>();
        private static readonly List<Hunter> HList = new List<Hunter>();
        private static readonly Dictionary<Agent, float> HuntCool = new Dictionary<Agent, float>();
        private static readonly Dictionary<Agent, int> DownBy = new Dictionary<Agent, int>();
        private static readonly List<FI>[] HForms = { new List<FI>(), new List<FI>() };
        private static readonly List<Agent> HUnits = new List<Agent>();
        private static readonly Action<Agent> HCollect = a => HUnits.Add(a);
        private static readonly MBList<Agent> HBuf = new MBList<Agent>();
        private static readonly List<KeyValuePair<float, Agent>> HCand = new List<KeyValuePair<float, Agent>>();
        private static readonly List<int> RangedForms = new List<int>();
        private static readonly List<float> RangedRange = new List<float>();
        private static readonly StringBuilder HFormsTxt = new StringBuilder(128);
        // recenzja 204: jezdzcy 204 wedlug szyku (wszyscy / na strzelcow w szyku), zwarcie zapamietane (bez ponownego zapytania), lista kontroli zwarcia
        private static readonly Dictionary<Formation, int> FormRiders = new Dictionary<Formation, int>(), FormGroup = new Dictionary<Formation, int>();
        private static readonly Dictionary<Agent, float> MeleeUntil = new Dictionary<Agent, float>();
        // 347d (344 GNear): szyk bez wolnych jezdzcow wedlug ostatniego przegladu kontry (Take przy ZKontraRole) - do kiedy GNear go pomija
        private static readonly Dictionary<Formation, float> NoFreeF = new Dictionary<Formation, float>();
        private static readonly HashSet<Formation> NoFreeOth = new HashSet<Formation>();   // 347d-r: NoFreeF z odrzucen nieczasowych
        private static readonly List<Hunter> HChk = new List<Hunter>();
        // recenzja 204 (2): koszt passu (obrot strzelcow, ludzie przejrzani, czas), obnizenie poziomu (nadwyzka jezdzcow)
        private static readonly List<KeyValuePair<float, Hunter>> HTrim = new List<KeyValuePair<float, Hunter>>();
        private static int _hScan, _hScanOff, _hThrRot, _hScanCut, _hScanMax, _hThrMax, _hThrDefer, _hPassN, _hLower;
        // recenzja 204 (3): limit przegladu biezacego strzelca (gracz / nekajacy testu - pol ScanPerPass), sprawdzenia swoich poza kolejka strzelcow
        private static int _hScanCap = ScanPerPass, _hFfOut;
        private static long _hPassTicks, _hPassMaxTicks;
        // tablice wedlug Agent.Index (OnHit z dowolnego watku): strzelcy z Threat, lucznicy z celem 204 (rola strzelecka)
        private static Agent[] _hunted, _aiming;
        private static readonly object HLock = new object();
        private static readonly List<int> BlowQ = new List<int>();

        // ------------------------------------------------------------ liczniki misji
        private static readonly int[] HDet = new int[DKinds], HOut = new int[HKinds], HEpL = new int[4], UEnd = new int[UKinds], Nw = new int[NwKinds];
        internal static int HunterRoleEnds441 { get { return UEnd[URole] + FEnd[URole]; } }   // 441-p: powroty jezdzcow 204 i piechoty 283 przez role szyku
        private static readonly HashSet<int> HGroupShooters = new HashSet<int>();
        private static int _hGroupCut, _hGroupMax, _hChkOver;
        private static readonly HashSet<int> HShooters = new HashSet<int>(), HRiders = new HashSet<int>(), HHorseArch = new HashSet<int>(), HFootArch = new HashSet<int>();
        private static readonly HashSet<long> NwSeen = new HashSet<long>();
        private static readonly HashSet<Formation> HFormsSent = new HashSet<Formation>(), NwPlayerForms = new HashSet<Formation>();
        private static int _hPlayerShooter, _hFrameOver, _hShotsSeen, _hEp, _hSentCharge, _hRangedShots, _hContactN, _hFromPlayer, _hLeft, _hRidersLost, _hSets,
                           _hLines, _hStum, _hDropped, _hEscal, _hScreenSec, _hRangedCap, _hFriendBlock;
        private static float _hContactSum, _hContactMin = float.MaxValue, _hContactMax, _hMaxFar;
        private static int _hBlows, _hFFMissile, _hFFMelee;   // Interlocked (OnHit)

        // ------------------------------------------------------------ dla innych paczek (dowolny watek)

        /// <summary>BannerCompanies.Pickup: czlowiek pod sterowaniem 204 (jezdziec w poscigu za strzelcem albo lucznik z celem na strzelca). Bez blokady.</summary>
        internal static bool HuntAnyThread(Agent a)
        {
            return CounterAnyThread(a) || In(Volatile.Read(ref _aiming), a);
        }

        private static bool In(Agent[] k, Agent a)
        {
            if (k == null || a == null) return false;
            int i = a.Index;
            return i >= 0 && i < k.Length && ReferenceEquals(k[i], a);
        }

        // ------------------------------------------------------------ poczatek / koniec misji

        private static void HuntBegin(Settings c)
        {
            _hKey = c != null && c.RidersRunDownShooters;
            _hold = c != null ? Math.Max(2f, Math.Min(30f, c.ShieldsUpHoldSeconds)) : 8f;           // jak ShieldsUp.Begin
            _shots3 = c != null ? Math.Max(1, Math.Min(20, c.ShieldsUpFormationShots)) : 3;          // jak ShieldsUp.Begin
            ReactBegin(c);   // 283 (przed testem - scenariusz zalezy od klucza 283)
            CoverBegin(c);   // 311a
            HuntTestBegin(c);
        }

        private static void HuntClear()
        {
            Volatile.Write(ref _hunted, null);
            Volatile.Write(ref _aiming, null);
            Threats.Clear(); ThreatList.Clear(); ThreatTmp.Clear(); Hunters.Clear(); HList.Clear(); HuntCool.Clear(); DownBy.Clear();
            HForms[0].Clear(); HForms[1].Clear(); HUnits.Clear(); HBuf.Clear(); HCand.Clear(); RangedForms.Clear(); RangedRange.Clear();
            lock (HLock) BlowQ.Clear();
            FormRiders.Clear(); FormGroup.Clear(); MeleeUntil.Clear(); HChk.Clear(); HGroupShooters.Clear(); NoFreeF.Clear(); NoFreeOth.Clear();
            _hQChk = _hQFriend = _hChkRot = _hGroupCut = _hGroupMax = _hChkOver = 0;
            HTrim.Clear();
            _hScan = _hScanOff = _hThrRot = _hScanCut = _hScanMax = _hThrMax = _hThrDefer = _hPassN = _hLower = _hFfOut = 0;
            _hScanCap = ScanPerPass;
            _hPassTicks = _hPassMaxTicks = 0L;
            Array.Clear(HDet, 0, HDet.Length); Array.Clear(HOut, 0, HOut.Length); Array.Clear(HEpL, 0, HEpL.Length);
            Array.Clear(UEnd, 0, UEnd.Length); Array.Clear(Nw, 0, Nw.Length);
            HShooters.Clear(); HRiders.Clear(); HHorseArch.Clear(); HFootArch.Clear(); NwSeen.Clear(); HFormsSent.Clear(); NwPlayerForms.Clear();
            _hFrameQ = _hQPass = _hNewRanged = _hRot = 0;
            _hPlayerShooter = _hFrameOver = _hShotsSeen = _hEp = _hSentCharge = _hRangedShots = _hContactN = _hFromPlayer = _hLeft = _hRidersLost = _hSets = 0;
            _hLines = _hStum = _hDropped = _hEscal = _hScreenSec = _hRangedCap = _hFriendBlock = 0;
            _hContactSum = 0f; _hContactMin = float.MaxValue; _hContactMax = 0f; _hMaxFar = 0f;
            Interlocked.Exchange(ref _hBlows, 0); Interlocked.Exchange(ref _hFFMissile, 0); Interlocked.Exchange(ref _hFFMelee, 0);
            ReactClear();   // 283
            CoverClear();   // 311a
            Bait333Clear(); // 333
            HuntTestClear();
        }

        /// <summary>End (przed linia): epizody zakonczone ("koniec bitwy"), ludzie oddani grze, nekajacy testu zwolniony; potem liczba ludzi wciaz pod
        /// sterowaniem (oczekiwane 0).</summary>
        private static void HuntEndAll(float now)
        {
            ThreatTmp.Clear();
            ThreatTmp.AddRange(ThreatList);
            for (int i = 0; i < ThreatTmp.Count; i++)
            {
                try { EndThreat(ThreatTmp[i], HEnded, now); } catch (Exception e) { HStumble("HorsePursuit.JazdaKoniec", e); }
            }
            ThreatTmp.Clear();
            for (int i = HList.Count - 1; i >= 0; i--)
            {
                if (i >= HList.Count) continue;
                try { EndHunter(HList[i], UEnded, now, false, false); }
                catch (Exception e) { HStumble("HorsePursuit.JazdaKoniec", e); if (i < HList.Count) DropHunter(HList[i]); }
            }
            try { TestEnd(Mission.Current, "koniec bitwy", now); } catch (Exception e) { HStumble("HorsePursuit.JazdaTest", e); }
            Volatile.Write(ref _rLive, 0);
            try { HaltEndAll(); } catch (Exception e) { RStumble("HorsePursuit.NekanieKoniec", e); }   // 283: postoje zwolnione
            try { CoverEndAll(); } catch (Exception e) { CvStumble("HorsePursuit.OslonaKoniec", e); }   // 311a: pod sterowaniem na koniec (oczekiwane 0)
            _hLeft = CountIn(Volatile.Read(ref _countering)) + CountIn(Volatile.Read(ref _aiming)) + HList.Count;
            _rLeft = _hLeft;   // 283: ten sam stan (piechota 283 w _countering)
        }

        private static void HStumble(string where, Exception e)
        {
            _hStum++;
            Stumble(where, e);
        }

        // ------------------------------------------------------------ wykrycie (ShieldsUp.Drain, glowny watek)

        /// <summary>ShieldsUp.Drain na poczatku kolejki klatki: limit zapytan klatki od zera.</summary>
        internal static void FireFrame() { _hFrameQ = 0; }

        /// <summary>Zdarzenie z kolejki 140 (k: 1 strzal - p wylot, vel predkosc; 2 zderzenie - v ofiara albo null = pudlo, p punkt zderzenia).</summary>
        internal static void OnFire(Mission m, byte k, Agent s, Agent v, Vec3 p, Vec3 vel)
        {
            if (!_live || m == null || s == null) return;
            var w = _m;
            if (w == null || !ReferenceEquals(w.Target, m)) return;
            try
            {
                float now = m.CurrentTime;
                Hunter rh;
                // strzal lucznika 204 w strzelca (cel ustawiony przez 204 - czy SI gry strzela w nasz cel)
                if (k == 1 && Hunters.TryGetValue(s, out rh) && rh.Role == RoleRanged)
                {
                    Agent tg = null;
                    try { tg = s.GetTargetAgent(); } catch { tg = null; }
                    if (tg != null && (ReferenceEquals(tg, rh.T.S) || ReferenceEquals(tg, rh.T.S.MountAgent))) _hRangedShots++;
                }
                if (!s.IsHuman || !s.IsActive()) return;
                int ss = SideOf(s.Team);
                if (ss < 0) return;
                int side = 1 - ss;
                Threat t;
                Threats.TryGetValue(s, out t);
                bool test = ReferenceEquals(s, _tA);
                bool mounted = s.MountAgent != null;
                if (!mounted)
                {
                    // 283: pieszy strzelec - tylko przy kluczu 283; nowy tylko gracz, nekajacy testu albo samotny (AI w swoim szyku to zwykla bitwa)
                    if (!_rKey) return;
                    if (t == null && !s.IsMainAgent && !test && IntactNear(ss, s.Position.AsVec2, IntactRadius)) return;
                }
                if (k == 1)
                {
                    if (mounted) _hShotsSeen++; else _rFootShots++;
                    if (test) { _tShots++; BaitShot(); }   // 333t: strzaly przynety wedlug fazy
                    Agent tg = null;
                    if (s.IsAIControlled && !s.IsMainAgent) { try { tg = s.GetTargetAgent(); } catch { tg = null; } }
                    if (tg != null && tg.IsMount) tg = tg.RiderAgent;
                    bool ai = tg != null && tg.IsHuman && tg.IsActive() && SideOf(tg.Team) == side;
                    if (t != null)
                    {
                        Fire(t, now);
                        if (ai) { Detect(t, DAi, test, now); Victim(t, tg, false); }
                        return;
                    }
                    int kind = -1;
                    if (ai) kind = DAi;
                    else
                    {
                        Vec2 land;
                        if (!ShieldsUp.Land(p, vel, out land)) return;
                        if (NearMen(m, land, ShieldsUp.LandRadius, s.Team)) kind = DMiss;
                        else if (PassNear(side, p.AsVec2, land)) kind = DPass;
                    }
                    if (kind < 0) return;
                    t = Notice(s, ss, side, kind, now, true);
                    Fire(t, now);
                    Detect(t, kind, test, now);
                    if (ai) Victim(t, tg, false);
                    return;
                }
                if (k != 2) return;
                if (v != null)
                {
                    Agent hv = v.IsMount ? v.RiderAgent : v;
                    if (hv == null || !hv.IsHuman || SideOf(hv.Team) != side) return;   // kon bez jezdzca, swoj w swojego
                    if (t == null) { t = Notice(s, ss, side, DHit, now, true); Fire(t, now); }
                    else t.LastFire = now;
                    Detect(t, DHit, test, now);
                    Victim(t, hv, true);
                    CoverHarm(t, now);   // 311a: zegar oslony od ostatniej szkody
                    return;
                }
                if (test) _tMissAll++;   // 291 (J204-1): pocisk nekajacego testu, ktory w nikogo nie trafil - takze z dala od ludzi
                if (!NearMen(m, p.AsVec2, ShieldsUp.MissRadius, s.Team)) return;
                if (t == null) { t = Notice(s, ss, side, DMiss, now, true); Fire(t, now); }
                else t.LastFire = now;
                Detect(t, DMiss, test, now);
            }
            catch (Exception e) { HStumble("HorsePursuit.JazdaWykrycie", e); }
        }

        private static void Fire(Threat t, float now)
        {
            t.Shots.Enqueue(now);
            while (t.Shots.Count > 0 && now - t.Shots.Peek() > ShieldsUp.Window) t.Shots.Dequeue();
            while (t.Shots.Count > 64) t.Shots.Dequeue();
            t.LastFire = now;
        }

        private static void Detect(Threat t, int kind, bool test, float now)
        {
            t.LastShot = now;   // 283: ostatnia szkoda pociskiem (rodzaj strzelec / wrecz)
            if (t.First < 0) t.First = kind;   // recenzja 283 (M3): zagrozenie zauwazone ciosem - pierwsze wykrycie pociskiem do linii 204 (bez "wykrycie ?")
            if (_rKey) RDet[KindNow(t)]++;
            if (t.S != null && t.S.MountAgent != null) HDet[kind]++;   // 204: linia liczy konnych strzelcow (jak dotad)
            if (kind == DHit) t.Hits++; else if (kind == DMiss) t.Misses++; else if (kind == DPass) t.Pass++; else t.AiTgt++;
            if (!test) return;
            _tDet++;
            if (kind == DMiss || kind == DPass) _tMissPass++;
        }

        /// <summary>Nowe zagrozenie. shot - strzelec (204: lista strzelcow linii; 283: nekajacy wrecz bez niej).</summary>
        private static Threat Notice(Agent s, int ss, int side, int kind, float now, bool shot)
        {
            var t = new Threat { S = s, SSide = ss, Side = side, First = kind, LastFire = now, Tier = TierOf(s) };
            Threats[s] = t;
            ThreatList.Add(t);
            MarkIn(ref _hunted, s, true);
            if (shot && s.MountAgent != null && HShooters.Add(s.Index) && s.IsMainAgent) _hPlayerShooter++;
            return t;
        }

        /// <summary>Ktos z ludzi strony (wrog druzyny strzelca) w promieniu - najwyzej QueriesPerFrame zapytan na klatke.</summary>
        private static bool NearMen(Mission m, Vec2 p, float r, Team shooterTeam)
        {
            if (_hFrameQ >= ShieldsUp.QueriesPerFrame) { _hFrameOver++; return false; }
            _hFrameQ++;
            bool any = false;
            m.GetNearbyEnemyAgents(p, r, shooterTeam, HBuf);
            for (int i = 0; i < HBuf.Count; i++)
            {
                var a = HBuf[i];
                if (a != null && a.IsHuman && a.IsActive()) { any = true; break; }
            }
            HBuf.Clear();
            return any;
        }

        /// <summary>Tor wylot-upadek w LandRadius od krawedzi szyku strony (srodek szyku do odcinka minus promien) - szyki z ostatniego passu.</summary>
        private static bool PassNear(int side, Vec2 a, Vec2 b)
        {
            var fl = HForms[side];
            Vec2 ab = b - a;
            float l2 = ab.x * ab.x + ab.y * ab.y;
            for (int i = 0; i < fl.Count; i++)
            {
                var fi = fl[i];
                Vec2 c = fi.C;
                float u = l2 > 0.01f ? ((c.x - a.x) * ab.x + (c.y - a.y) * ab.y) / l2 : 0f;
                if (u < 0f) u = 0f; else if (u > 1f) u = 1f;
                var q = new Vec2(a.x + ab.x * u, a.y + ab.y * u);
                if (q.Distance(c) - fi.R <= ShieldsUp.LandRadius) return true;
            }
            return false;
        }

        /// <summary>Zasieg strzelca wedlug gry: MissileRangeAdjusted (roznica wysokosci do najblizszego szyku wroga), bez niego MaximumMissileRange.</summary>
        private static float ShooterRange(Agent s)
        {
            float r = 0f;
            try { r = s.MissileRangeAdjusted; } catch { r = 0f; }
            if (r <= 1f) { try { r = s.MaximumMissileRange; } catch { r = 0f; } }
            return r;
        }

        // ------------------------------------------------------------ szyki stron (pass)

        private static bool FormRetreat(Formation f)
        {
            if (f.GetReadonlyMovementOrderReference().OrderEnum == MovementOrder.MovementOrderEnum.Retreat) return true;
            var ai = f.AI;
            return ai != null && ai.ActiveBehavior is BehaviorRetreat;
        }

        private static void BuildHForms(Mission m)
        {
            HForms[0].Clear(); HForms[1].Clear();
            var teams = m.Teams;
            int nt = teams != null ? teams.Count : 0;
            for (int i = 0; i < nt; i++)
            {
                Team t;
                try { t = teams[i]; } catch { continue; }
                int s = SideOf(t);
                if (s < 0) continue;
                var fl = t.FormationsIncludingSpecialAndEmpty;
                int nf = fl != null ? fl.Count : 0;
                for (int j = 0; j < nf; j++)
                {
                    var f = fl[j];
                    if (f == null || f.CountOfUnits <= 0) continue;
                    var q = f.QuerySystem;
                    if (q == null) continue;
                    var mp = f.CachedMedianPosition;
                    Vec2 c = mp.IsValid ? mp.AsVec2 : f.CachedAveragePosition;
                    if (!c.IsValid) continue;
                    bool cav = q.IsCavalryFormation || q.IsRangedCavalryFormation;
                    // 441 (jeden wlasciciel): szyk w roli jazdy Armoury - 204 / 283 / 311a / 344 traktuja go jak szyk gracza (nie biora z niego jezdzcow)
                    bool role = Doctrine.C441Hard(f);   // 444-p: WAIT nie blokuje; 441-p: licznik w NotePlayerForm (szyk w zasiegu odpowiedzi), nie co przebieg
                    var fi = new FI
                    {
                        F = f, C = c, N = f.CountOfUnits, R = Math.Min(RadiusCap, 0.5f * Math.Max(f.Width, f.Depth)),
                        Cav = cav, Ha = q.IsRangedCavalryFormation, Foot = !cav && (q.IsInfantryFormation || q.IsRangedFormation), Rng = !cav && q.IsRangedFormation,
                        Player = PlayerForm(f) || f.HasPlayerControlledTroop || role, Role = role
                    };
                    fi.Rest = c;
                    int rc;
                    if (FormRiders.TryGetValue(f, out rc) && rc > 0) fi.Rest = RestPos(f);
                    if (!fi.Player)
                    {
                        try { fi.Retreat = FormRetreat(f); } catch { fi.Retreat = false; }
                        try { fi.Charging = ShieldsUp.FormCharging(f); } catch { fi.Charging = false; }
                    }
                    fi.FootGap = float.MaxValue;
                    if (_rKey)
                    {
                        // 283: zwarcie szyku (ContactGap MarchToContact), oslona skrzydla, dowodca; szyk nie w zwarciu - cios w niego to nekanie (OnHit)
                        try { fi.Gap = MarchToContact.EnemyGap(f); } catch { fi.Gap = float.MaxValue; }
                        try { fi.D = f.Depth; } catch { fi.D = 0f; }
                        try { fi.Pf = f.AI != null && f.AI.ActiveBehavior is BehaviorProtectFlank; } catch { fi.Pf = false; }
                        try { fi.Cap = f.Captain; } catch { fi.Cap = null; }
                    }
                    else fi.Gap = float.MaxValue;
                    HForms[s].Add(fi);
                }
            }
            if (_rKey) HFormsGaps();
        }

        /// <summary>Poprawka 132b: odleglosc do szyku wroga liczona po szykach stron z tego passu, tylko od nietknietych (IntactMin ludzi 148 - jak "samotny").
        /// Autotest 132b: Gap z CachedClosestEnemyFormation gry bral kazdy szyk wroga - 2 piesi lucznicy proby B (szyk 1 gracza "l2") albo szyk gracza jadacy za nim
        /// robily z szyku ofiary "zwarcie" (piechota 283 nie szla, postoj nie stawal). Ta sama miara co EnemyGap (mediany minus pol glebokosci obu). FootGap - tylko
        /// piesze szyki wroga (piechota, lucznicy): postoj R4/R5 trzyma odleglosc od linii wroga, a jezdzcy wokol szyku sa powodem postoju, nie przeszkoda
        /// (sredniowieczna odpowiedz na jazde - stanac i zewrzec szyk). Bez nietknietego szyku wroga - Gap z gry jak dotad.</summary>
        private static void HFormsGaps()
        {
            for (int s = 0; s < 2; s++)
            {
                var fl = HForms[s];
                var el = HForms[1 - s];
                for (int i = 0; i < fl.Count; i++)
                {
                    var fi = fl[i];
                    float g = float.MaxValue, gf = float.MaxValue;
                    for (int j = 0; j < el.Count; j++)
                    {
                        var e = el[j];
                        if (e.N < IntactMin) continue;
                        float d = Math.Max(0f, fi.C.Distance(e.C) - 0.5f * (fi.D + e.D));
                        if (d < g) g = d;
                        if (e.Foot && d < gf) gf = d;
                    }
                    if (g < float.MaxValue) fi.Gap = g;
                    fi.FootGap = gf;
                    fi.Engaged = fi.Gap <= MarchToContact.ContactGap;
                    fl[i] = fi;
                    QuietSet(fi.F, fi.Engaged);
                }
            }
        }

        /// <summary>Recenzja 204: srodek ludzi szyku, ktorzy nie jada za strzelcem (jezdzcy 204 pominieci); wszyscy jada - miejsce szyku (Home).</summary>
        private static Vec2 RestPos(Formation f)
        {
            Vec2 p;
            return TryRestPos(f, out p) ? p : Home(f);
        }

        /// <summary>291b: jak RestPos; false = w szyku nie ma czynnego czlowieka poza jezdzcami / piechota w poscigu (p niewazne).</summary>
        private static bool TryRestPos(Formation f, out Vec2 p)
        {
            HUnits.Clear();
            f.ApplyActionOnEachUnit(HCollect);
            float x = 0f, y = 0f;
            int n = 0;
            for (int i = 0; i < HUnits.Count; i++)
            {
                var a = HUnits[i];
                if (a == null || !a.IsActive()) continue;
                Hunter h;
                if (Hunters.TryGetValue(a, out h) && h.Role != RoleRanged) continue;
                var q = a.Position.AsVec2;
                x += q.x; y += q.y; n++;
            }
            HUnits.Clear();
            p = n > 0 ? new Vec2(x / n, y / n) : Vec2.Invalid;
            return n > 0;
        }

        private static void Bump(Dictionary<Formation, int> d, Formation f, int by)
        {
            if (f == null) return;
            int c;
            d.TryGetValue(f, out c);
            c += by;
            if (c <= 0) d.Remove(f); else d[f] = c;
        }

        // ------------------------------------------------------------ pass (co 1 s, po Pass 148 - BuildSides: panika, nietkniete szyki)

        private static void HuntPass(Mission m, float now)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                var c = Settings.Current;
                _hKey = c != null && c.RidersRunDownShooters;
                _rKey = c != null && c.FormationsAnswerHarassers;            // 283: klucze z MCM na zywo (jak 204)
                _leashAhead = c != null && c.InfantryLeashLookahead;         // 305c
                _rHaltKey = _rKey && c.ArmyHaltsForHarassers;
                _rMarchOn = _rKey && c.ArmyMarchesPastHarassers;             // 291
                _bannerGuard = _rKey && c.BannerGuardsAnswer;                // 550
                CoverKeys(c);                                                // 311a
                _zOn = _hKey && c.CavalryFaceShooterAtArmyEdge;             // 344: konnica z glowa wobec strzelca (strefa armii strzelca 333, stany F / K / PS / R)
                Volatile.Write(ref _rLive, _rKey ? 1 : 0);                   // OnHit: kolejka wrecz tylko po rozstawieniu (Tick wola pass po IsDeploymentFinished)
                _hQPass = 0;
                _hQChk = 0;
                _hQFriend = 0;
                _hNewRanged = 0;
                _hScan = 0;
                _rRays = 0;
                BuildHForms(m);
                try { ZoneBuild(); } catch (Exception e) { _zStum++; HStumble("HorsePursuit.Strefa333", e); }   // 333
                DrainBlows(m, now);
                if (_rKey) DrainMelee(m, now);
                HuntersPass(m, now);
                HuntersMelee(m, now);
                ThreatsRun(m, now);
                try { ShooterPosPass(now); } catch (Exception e) { _zStum++; HStumble("HorsePursuit.Strzelcy344", e); }   // 344: strzelcy dla MarchToContact, A344-6
                try { HaltPass(m, now); } catch (Exception e) { RStumble("HorsePursuit.NekaniePostoj", e); }   // 283: R4/R5 zwolnienia (takze przy kluczu NIE)
                HuntTrack(m, now);
                try { HuntTestStep(m, now, true); } catch (Exception e) { HStumble("HorsePursuit.JazdaTest", e); }
            }
            finally
            {
                long dt = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
                _hPassTicks += dt;
                if (dt > _hPassMaxTicks) _hPassMaxTicks = dt;
                _hPassN++;
                if (_hScan > _hScanMax) _hScanMax = _hScan;
                if (_rKey)
                {
                    _rTicks += dt;   // 283: caly pass 204 + 283 (wspolne szyki, przeglad i promienie)
                    if (dt > _rMaxTicks) _rMaxTicks = dt;
                    _rPassN++;
                    if (_rRays > _rRayMax) _rRayMax = _rRays;
                }
            }
        }

        /// <summary>Recenzja 204 (koszt): gracz i nekajacy testu co pass; reszta strzelcow po kolei z obrotem, najwyzej ThreatsPerPass na pass i tylko do
        /// wyczerpania ScanPerPass (strzelec bez kolejki w tym passie - pierwszy w nastepnym).</summary>
        private static void ThreatsRun(Mission m, float now)
        {
            ThreatTmp.Clear();
            ThreatTmp.AddRange(ThreatList);
            int nt = ThreatTmp.Count;
            if (nt > _hThrMax) _hThrMax = nt;
            _hScanCap = ScanPerPass / 2;   // recenzja 204 (3): gracz / nekajacy testu nie zabieraja calego limitu reszcie strzelcow
            try
            {
                for (int i = 0; i < nt; i++)
                {
                    if (ThreatPrio(ThreatTmp[i])) RunThreat(m, ThreatTmp[i], now);
                }
            }
            finally { _hScanCap = ScanPerPass; }
            int start = _hThrRot > 0 && _hThrRot < nt ? _hThrRot : 0;
            int next = 0, done = 0;
            for (int k = 0; k < nt; k++)
            {
                int i = (start + k) % nt;
                var t = ThreatTmp[i];
                if (ThreatPrio(t)) continue;
                if (done >= ThreatsPerPass || _hScan >= ScanPerPass)
                {
                    next = i;
                    _hThrDefer++;
                    break;
                }
                RunThreat(m, t, now);
                done++;
            }
            _hThrRot = next;
            // recenzja 204 (3): swoi przy strzelcu sprawdzani co pass dla kazdego strzelca z lucznikami 204 - takze odlozonego w obrocie (bez tego lucznicy
            // strzelali w zwarcie przy nim do jego kolejki, a przy graczu zabierajacym limit - wcale); wlasny limit _hQFriend jak w RangedPass
            for (int i = 0; i < nt; i++)
            {
                var t = ThreatTmp[i];
                if (t.Ranged <= 0 || t.S == null || !Threats.ContainsKey(t.S) || !t.S.IsActive()) continue;
                if (_rKey)
                {
                    // 283: zamiast kuli 8 m - stan linii wedlug silnika u kazdego przypisanego lucznika (bez zapytan; krok albo cel zdjety)
                    try { RangedRecheck(m, t, now); }
                    catch (Exception e) { RStumble("HorsePursuit.NekanieLinia", e); }
                    continue;
                }
                if (t.FfPass == _hPassN) continue;
                _hFfOut++;
                try { FriendsBlock(m, t, t.S.Position.AsVec2, now); }
                catch (Exception e) { HStumble("HorsePursuit.JazdaFF", e); }
            }
            ThreatTmp.Clear();
        }

        private static bool ThreatPrio(Threat t)
        {
            var s = t.S;
            return s != null && (s.IsMainAgent || ReferenceEquals(s, _tA));
        }

        private static void RunThreat(Mission m, Threat t, float now)
        {
            if (t.S == null || !Threats.ContainsKey(t.S)) return;
            try { ThreatPass(m, t, now); }
            catch (Exception e)
            {
                HStumble("HorsePursuit.JazdaStrzelec", e);
                try { EndThreat(t, HOther, now); } catch { RemoveThreat(t); }
            }
        }

        /// <summary>Kontrola ludzi pod sterowaniem 204 (co 1 s).</summary>
        private static void HuntersPass(Mission m, float now)
        {
            for (int i = HList.Count - 1; i >= 0; i--)
            {
                if (i >= HList.Count) continue;
                var h = HList[i];
                try
                {
                    int why = HunterCheck(m, h, now, true);
                    if (why >= 0) EndHunter(h, why, now, why != UGone && why != UKey && why != UEnded, false);
                }
                catch (Exception e)
                {
                    HStumble("HorsePursuit.JazdaJezdziec", e);
                    if (++h.Fails >= FailsOut)
                    {
                        _hDropped++;
                        try { EndHunter(h, UOther, now, true, false); } catch { DropHunter(h); }
                    }
                }
            }
        }

        /// <summary>Recenzja 204: czlowiek 204 (jezdziec albo lucznik) z wrogiem innym niz strzelec w RaiseNear - oddany grze (cel automatyczny, bron sie sam),
        /// zwarcie zapamietane na ShieldsUp.Window (bez ponownego wyslania i zapytania). Wlasny limit QueriesPerPass, kolejka z obrotem (kazdy po kolei).</summary>
        private static void HuntersMelee(Mission m, float now)
        {
            int n = HList.Count;
            if (n == 0) return;
            int start = _hChkRot > 0 && _hChkRot < n ? _hChkRot : 0;
            HChk.Clear();
            for (int k = 0; k < n; k++) HChk.Add(HList[(start + k) % n]);
            int next = 0;
            for (int k = 0; k < HChk.Count; k++)
            {
                var h = HChk[k];
                Hunter cur;
                if (h.A == null || !Hunters.TryGetValue(h.A, out cur) || !ReferenceEquals(cur, h)) continue;   // zwolniony wczesniej w tym passie
                if (_hQChk >= ShieldsUp.QueriesPerPass) { _hChkOver++; next = (start + k) % n; break; }
                _hQChk++;
                try
                {
                    var a = h.A;
                    if (!a.IsActive()) continue;
                    if (!EnemyNear(m, a, h.T.S)) continue;
                    MeleeUntil[a] = now + ShieldsUp.Window;
                    EndHunter(h, UMelee, now, true, false);
                }
                catch (Exception e)
                {
                    HStumble("HorsePursuit.JazdaZwarcie", e);
                    if (++h.Fails >= FailsOut)
                    {
                        _hDropped++;
                        try { EndHunter(h, UOther, now, true, false); } catch { DropHunter(h); }
                    }
                }
            }
            HChk.Clear();
            _hChkRot = next;
        }

        /// <summary>Wrog (czlowiek, nie strzelec) w RaiseNear od a - jedno zapytanie (licznik zapytan po stronie wolajacego).</summary>
        private static bool EnemyNear(Mission m, Agent a, Agent shooter)
        {
            bool locked = false;
            m.GetNearbyEnemyAgents(a.Position.AsVec2, ShieldsUp.RaiseNear, a.Team, HBuf);
            for (int i = 0; i < HBuf.Count; i++)
            {
                var x = HBuf[i];
                if (x == null || !x.IsHuman || !x.IsActive() || ReferenceEquals(x, shooter)) continue;
                locked = true;
                break;
            }
            HBuf.Clear();
            return locked;
        }

        /// <summary>305c (InfantryLeashLookahead): pieszy oddzial przekroczy smycz do nastepnego sprawdzenia - dystans + predkosc x odstep od ostatniego
        /// sprawdzenia (0.25..2 s; pierwsze - 1 s w passie, 0.25 s w kroku sterowania - recenzja 305c). Licznik zawroconych z wyprzedzeniem i najwieksza prognoza.</summary>
        private static bool LeashAhead(Hunter h, Agent a, float dh, float now, bool pass, float lim)
        {
            float gap = h.LeashAt >= 0f ? now - h.LeashAt : (pass ? PassEvery : TrackEvery);
            if (gap < 0.25f) gap = 0.25f; else if (gap > 2f) gap = 2f;
            h.LeashAt = now;
            float v = a.GetRealGlobalVelocity().AsVec2.Length;
            float pred = dh + v * gap;
            if (pred > _rLeashPredMax) _rLeashPredMax = pred;
            if (pred <= lim) return false;   // 311a: smycz szturmujacego (FootLim), inaczej InfRearm
            _rLeashEarly++;
            return true;
        }

        /// <summary>-1 = dalej, inaczej przyczyna konca U*. pass = takze kon, smycz, odwrot szyku, klucz, zasieg lucznika.</summary>
        private static int HunterCheck(Mission m, Hunter h, float now, bool pass)
        {
            var a = h.A;
            if (a == null || !a.IsActive()) return UGone;
            if (a.IsRunningAway || SurvivalMode.InPanic(a) || Withdrawing(a)) return UPanic;
            if (!ReferenceEquals(a.Formation, h.F)) return UOther;
            if (m.MissionEnded || a.GetComponent<VictoryComponent>() != null) return UEnded;
            if (h.F == null || PlayerForm(h.F)) return UPlayer;
            if (Doctrine.C441Hard(h.F)) return URole;   // 441 / 441-p: szyk jezdzca dostal role jazdy Armoury - jezdziec wraca (osobna przyczyna, w linii 441); 444-p: WAIT nie
            var s = h.T.S;
            if (s == null || !s.IsActive()) return UThreat;
            // recenzja 204: jezdziec nie wjezdza w nietkniety szyk strony strzelca (jak OIntact 148; zaslona przy piechocie trzyma 30 m od jej krawedzi);
            // 283: piechota tez nie wbiega w jego szyk
            bool rider = h.Role == RoleIntercept || h.Role == RoleCut;
            if (h.Role != RoleRanged && IntactNear(h.T.SSide, a.Position.AsVec2, CounterFootGap)) return UIntact;
            // 333: jezdziec w strefie armii strzelca (jej szyk podszedl albo punkt poza siatka) - wraca sam
            if (rider && _zOn && h.T.Z333 && ZoneGap(h.T.SSide, a.Position.AsVec2, h.T.ZEx) < 0f) { _zRiderIn++; return UZone; }
            // 305c (InfantryLeashLookahead): smycz piechoty takze w kroku sterowania (co 0.25 s), nie tylko w passie co 1 s
            if (!pass && _leashAhead && h.Role == RoleFoot && _rKey)
            {
                float dk = FootLeash(h, a.Position.AsVec2);
                if (dk > _rFootFar) _rFootFar = dk;
                float lk = FootLim(h);   // 311a
                if (dk > lk || LeashAhead(h, a, dk, now, false, lk)) { if (h.Anchor.IsValid && h.Cov == 0 && !h.Anchor550) _l291LeashBack++; _rLeashStep++; return ULeash; }
            }
            if (!pass) return rider && a.MountAgent == null ? UOther : -1;
            // klucze: jezdzcy 204, piechota 283, lucznicy - ktorykolwiek (283 sam strzela, gdy jazda wylaczona)
            if (rider ? !_hKey : (h.Role == RoleFoot ? !_rKey : !_hKey && !_rKey)) return UKey;
            if (FormRetreat(h.F)) return URetreat;
            if (h.Role == RoleRanged)
            {
                if (!a.IsRangedCached) return UOther;
                if (a.Position.AsVec2.Distance(s.Position.AsVec2) > h.Range) return URange;
                // 283: krok, a szyk odszedl; 311a: obchodzacy - smycz od celu (HuntClose), nie od szyku (luk 20-40 m od celu bywa dalej niz 50 m od szyku)
                if (h.Step && (h.Cov != 0 ? a.Position.AsVec2.Distance(s.Position.AsVec2) > HuntClose
                                          : a.Position.AsVec2.Distance(FootHome(h.F)) > MarchToContact.InfRearm)) return ULeash;
                return -1;
            }
            if (h.Role == RoleFoot)
            {
                // 283 R8: smycz 50 m od szyku (InfRearm), 60 s (MaxSeconds 148), konny nekajacy (nie w walce wrecz) dalej niz 30 m - piechota konia nie dogoni
                float dh = FootLeash(h, a.Position.AsVec2);   // poprawka 132b: straz strzelcow - od drogi do szyku strzezonego
                if (dh > _rFootFar) _rFootFar = dh;
                float lim = FootLim(h);   // 311a: szturmujacy - smycz do celu + 25 m
                if (dh > lim) { if (h.Anchor.IsValid && h.Cov == 0 && !h.Anchor550) _l291LeashBack++; return ULeash; }   // recenzja 311a (4): szturmujacy - bez licznika 291
                if (_leashAhead && LeashAhead(h, a, dh, now, true, lim)) { if (h.Anchor.IsValid && h.Cov == 0 && !h.Anchor550) _l291LeashBack++; return ULeash; }   // 305c: zawrot z wyprzedzeniem
                if (now - h.Start >= MaxSeconds) return UTime;
                if (s.MountAgent != null && !MeleeKind(h.T) && a.Position.AsVec2.Distance(s.Position.AsVec2) > HuntScreen) return URange;
                return -1;
            }
            if (a.MountAgent == null) return UOther;
            if (Blown(HorseS(a))) return UHorse;
            float df = a.Position.AsVec2.Distance(LeashHome(h));   // 291b: od szyku, nie od celu drogi / starego punktu szarzy
            if (df > h.T.MaxFar) h.T.MaxFar = df;
            if (df > _hMaxFar) _hMaxFar = df;
            if (df > _rideLeash) return ULeash;   // 291c: 360 m (Jeff), noca polowa
            return -1;
        }

        private static void ThreatPass(Mission m, Threat t, float now)
        {
            var s = t.S;
            if (s == null || !s.IsActive()) { EndThreat(t, HOther, now); return; }
            while (t.Shots.Count > 0 && now - t.Shots.Peek() > ShieldsUp.Window) t.Shots.Dequeue();
            Vec2 sp = s.Position.AsVec2;
            var fl = HForms[t.Side];
            float dAll = float.MaxValue, dCav = float.MaxValue, dFoot = float.MaxValue;
            int iCav = -1, iNear = -1, iFoot = -1;
            for (int i = 0; i < fl.Count; i++)
            {
                var fi = fl[i];
                float e = Math.Max(0f, sp.Distance(fi.C) - fi.R);
                float ea = Math.Max(0f, sp.Distance(fi.Rest) - fi.R);   // recenzja 204: odpedzony / odciecie od ludzi, ktorzy nie jada za strzelcem
                if (ea < dAll) { dAll = ea; iNear = i; }
                if (fi.Foot && e < dFoot) { dFoot = e; iFoot = i; }
                if (fi.Cav && !fi.Player && !fi.Retreat && e < dCav) { dCav = e; iCav = i; }
            }
            t.EscC = iNear >= 0 ? fl[iNear].Rest : Vec2.Invalid;
            bool screen = FootNear(m, s);
            t.Screen = screen && iFoot >= 0;
            if (t.Screen) { t.ScreenC = fl[iFoot].C; t.ScreenR = fl[iFoot].R; }
            if (t.Screen && t.Active) _hScreenSec++;
            if (m.MissionEnded) { EndThreat(t, HEnded, now); return; }
            bool rx = _rKey;
            bool lone = !IntactNear(t.SSide, sp, IntactRadius);
            if (rx) ReactRefresh(m, t, sp, lone);   // 283: rodzaj na zywo, samotny, wodz w 10 m
            bool mounted = s.MountAgent != null;
            float range = rx && MeleeKind(t) ? HuntScreen : ShooterRange(s);   // 283: nekajacy wrecz - "odpedzony" dalej niz 30 m (HuntScreen)
            if (rx && range <= 1f) range = HuntScreen;
            bool quiet = now - t.LastFire >= _hold;
            // 311a: samotny strzelec, ktory trafil ludzi strony, zyje wlasnym zegarem (CoverHoldSeconds po szkodzie) - cisza (schowal sie i laduje) nie konczy
            if (rx && CoverKeep(m, t, sp, lone, dAll, now)) quiet = false;
            if (quiet && dAll > range && !KontraRuns(t, now)) { EndThreat(t, HAway, now); return; }   // odpedzony (albo zapomniany, gdy bez epizodu); 347f: nie w trakcie kontry z jezdzcami
            if (quiet && !t.Active) { EndThreat(t, HOther, now); return; }     // zauwazony, ale bez jezdzcow i cicho - zapomniany (nowy strzal = nowe wykrycie)
            if (quiet && rx && t.Melee + t.Foot <= 0) { EndThreat(t, HOther, now); return; }   // 283: epizod tylko lucznikow / postoju - cisza konczy
            // poziom
            int lvl = 1;
            int down;
            DownBy.TryGetValue(s, out down);
            if (dCav <= HuntClose || t.Shots.Count >= _shots3 || down > 0) lvl = 2;
            if (lone && lvl < 2) lvl = 2;
            if (t.Level >= 2 && now - t.L2At >= ShieldsUp.Window && t.Shots.Count >= _shots3) lvl = 3;
            if (rx)
            {
                // 283 R3: pieszy nekajacy - oddzial na miare R2, cala wolna jazda przy 3 szkodach w 5 s albo powalonym; samotny konny, ktory kogos powalil, dal
                // 3 szkody w 5 s albo uderzyl w lucznikow - od razu cala jazda; wodz (R6) - zawsze cala jazda
                // recenzja 283 (4): pieszy przy swoim nietknietym szyku (gracz w swojej linii) - zwykla bitwa, bez calej jazdy
                if (!mounted) lvl = lone && (t.Shots.Count >= _shots3 || down > 0) ? 3 : 1;
                else if (lone && (down > 0 || t.Shots.Count >= _shots3 || t.OnArchers)) lvl = 3;
                if (t.Leader) lvl = 3;
            }
            // recenzja 204 (2): strona lamana obniza takze juz podniesiony poziom (t.Level), nie tylko nowy; samotny nekajacy dalej co najmniej L2
            bool losing = !lone && !(rx && t.Leader) && (lvl > 1 || t.Level > 1) && Broke(t.SSide, t.Side);
            if (losing)
            {
                lvl = 1;
                if (!t.LosingNoted) { t.LosingNoted = true; Nw[NwLosing]++; }
            }
            // recenzja 204: strzelec AI w nietknietym szyku swojej strony (np. szyk konnych lucznikow) - zagrozenie szyku, nie jednego czlowieka: tylko L1,
            // jezdzcy z szyku bez szarzy, razem na wszystkich takich strzelcow najwyzej PerVictim z jednego szyku (157: dwoch z szyku); samotny i gracz - bez zmian
            // recenzja 283 (2): strzelec AI w nietknietym szyku zostaje "szyk na szyk" (L1, PerVictim z szyku, bez postoju) takze przy wodzu - wodza oslania jego szyk
            // poprawka 132a: nekajacy testu stoi za graczem (jak w OnFire / MeleeEvent / ThreatPrio) - nie "szyk na szyk" (L1, PerVictim, bez piechoty i postoju)
            t.Group = !lone && !s.IsMainAgent && !ReferenceEquals(s, _tA);
            if (t.Group)
            {
                HGroupShooters.Add(s.Index);
                lvl = 1;
            }
            if (losing || t.Group)
            {
                if (t.Level > 1) { t.Level = 1; _hLower++; }
                // 344: front i kontra to obrona (strona przegrywajaca tez sie broni) - bez przycinania do oddzialu L1
                if (t.Melee > 0 && !(losing && !t.Group && (t.Q.St == SF || t.Q.St == SK))) Trim(t, PerVictim + down, now);   // nadwyzka ponad oddzial L1 wraca (takze jezdzcy L2/L3 sprzed wejscia w szyk)
            }
            int prev = t.Level;
            if (lvl > t.Level)
            {
                if (t.Level < 2 && lvl >= 2) t.L2At = now;
                t.Level = lvl;
            }
            if (!_hKey && !rx) return;   // klucz NIE: tylko wykrycia (bez sterowania); 283 bez 204 - bez jazdy, reszta macierzy dziala
            int sent = 0, sentCharge = 0;
            HFormsTxt.Length = 0;
            // 344: konnica z glowa wobec strzelca - poscig / front / kontra / powrot szykiem (HorsePursuit.Front344.cs; strefa armii strzelca 333)
            int bm = BFull;
            try { bm = BaitGate(m, t, sp, now, rx, losing); } catch (Exception e) { _zStum++; HStumble("HorsePursuit.Brama344", e); bm = BFull; }
            if (!_hKey) { }
            else if (bm == BNone || bm == BFront) { }
            else if (bm == BKontra) KontraTake(m, t, fl, now, ref sent, ref sentCharge);
            else if (t.Level <= 1 || bm == BLight)   // BLight: najwyzej oddzial L1 (przy armii strzelca, szybszy strzelec, pamiec przynety)
            {
                // najblizszy szyk konnicy AI bez szarzy (szarza wodza zostaje), w smyczy od strzelca
                int best = -1;
                float bd = float.MaxValue;
                for (int i = 0; i < fl.Count; i++)
                {
                    var fi = fl[i];
                    if (!fi.Cav || fi.Retreat || fi.Charging) continue;
                    float e = Math.Max(0f, sp.Distance(fi.C) - fi.R);
                    if (fi.Player) { NotePlayerForm(t, fi, e); continue; }
                    if (e > _maxFrom || e >= bd) continue;
                    if (rx && fi.Engaged) continue;   // 283: oddzial nie z szyku w zwarciu
                    bd = e;
                    best = i;
                }
                // 283: oddzial na miare zagrozenia (PerVictim x tier nekajacego / tier szyku + padlo); 204: PerVictim + padlo
                int want = best < 0 ? 0 : (rx ? RWant(t, FormTier(fl[best].F), down) : PerVictim + down) - t.Melee;
                if (want > 0) Take(m, t, fl[best], want, now, ref sent, ref sentCharge);
            }
            else
            {
                for (int i = 0; i < fl.Count; i++)
                {
                    var fi = fl[i];
                    if (!fi.Cav || fi.Retreat) continue;
                    float e = Math.Max(0f, sp.Distance(fi.C) - fi.R);
                    bool use = t.Level >= 3 ? e <= _maxFrom : (i == iCav || e <= HuntClose);
                    if (!use) continue;
                    if (fi.Player) { NotePlayerForm(t, fi, e); continue; }
                    Take(m, t, fi, int.MaxValue, now, ref sent, ref sentCharge);
                }
            }
            if (bm == BFull || bm == BLight) BaitFullSent(t, now, sent);   // 333
            if (t.Q.KPend) { try { KontraConfirm(t, now, sent); } catch (Exception e) { t.Q.KPend = false; _zStum++; HStumble("HorsePursuit.Kontra344", e); } }   // 347b A344-3b
            int foot = 0, halted = 0;
            if (rx)
            {
                if (sent > 0) for (int i = 0; i < t.Hs.Count; i++) if (t.Hs[i].Role != RoleRanged && t.Hs[i].Role != RoleFoot && t.Hs[i].A != null) RCavSent.Add(t.Hs[i].A.Index);
                foot = FootPass(m, t, sp, now, down);       // R2 (R6 / R7 - szyk wodza / ofiary pierwszy)
                halted = HaltAsk(t, sp, now, down);         // R4 / R5
            }
            int archers = rx ? RangedPassR(m, t, sp, now) : RangedPass(m, t, sp, now);   // R1 / R1b
            if (!t.Active)
            {
                if (t.Melee > 0 || (rx && (t.Foot > 0 || t.Ranged > 0 || halted > 0))) StartEp(t, now, sent, sentCharge, archers, dAll, down);
            }
            else if (t.Level > prev && sent > 0 && t.Line204)
            {
                _hEscal++;
                if (_hLines < HuntMaxLines)
                {
                    _hLines++;
                    Log.Info("Jazda na strzelca (204) poziom: " + LName[t.Level] + " po " + (now - t.Start).ToString("0.0", Inv) + " s | strzelec " + Who(s)
                             + " | pociskow w 5 s " + t.Shots.Count + ", padlo od niego " + down + " | szyki [" + HFormsTxt + "] | +jezdzcow " + sent
                             + " (z szyku w szarzy " + sentCharge + "), razem " + t.Melee + ", lucznikow na cel " + t.Ranged);
                }
            }
        }

        /// <summary>Szyk gracza w zasiegu odpowiedzi - nie rusza (ludzi szyku liczonych raz na bitwe).</summary>
        private static void NotePlayerForm(Threat t, FI fi, float e)
        {
            if (fi.Role) { Doctrine.C441NoteSkip(1, fi.F); return; }   // 441: szyk w roli jazdy Armoury - liczony w linii 441 (441-p: rozne szyki), nie jako szyk gracza
            if (NwPlayerForms.Add(fi.F)) Nw[NwPlayer] += fi.N;
        }

        /// <summary>Recenzja 204 (2): po obnizeniu poziomu (strona lamana, strzelec w szyku) zostaje najwyzej keep jezdzcow najblizszych strzelcowi; strzelec
        /// w szyku - jezdziec liczony do FormGroup (najwyzej PerVictim z jednego szyku), ponad to wraca. Reszta oddana grze z przerwa (powrot "nadwyzka").</summary>
        private static void Trim(Threat t, int keep, float now)
        {
            var s = t.S;
            if (s == null) return;
            Vec2 sp = s.Position.AsVec2;
            HTrim.Clear();
            bool loose = false;
            for (int i = 0; i < t.Hs.Count; i++)
            {
                var h = t.Hs[i];
                if (h.Role == RoleRanged || h.A == null) continue;
                if (t.Group && !h.Group) loose = true;
                HTrim.Add(new KeyValuePair<float, Hunter>(h.A.Position.AsVec2.Distance(sp), h));
            }
            if (HTrim.Count <= keep && !loose) { HTrim.Clear(); return; }
            if (HTrim.Count > 1) HTrim.Sort((x, y) => x.Key.CompareTo(y.Key));
            int kept = 0;
            for (int i = 0; i < HTrim.Count; i++)
            {
                var h = HTrim[i].Value;
                Hunter cur;
                if (!Hunters.TryGetValue(h.A, out cur) || !ReferenceEquals(cur, h)) continue;   // zwolniony wczesniej (koniec epizodu)
                bool ok = kept < keep;
                if (ok && t.Group && !h.Group)
                {
                    int g;
                    FormGroup.TryGetValue(h.F, out g);
                    if (g >= PerVictim) ok = false;
                    else
                    {
                        h.Group = true;
                        Bump(FormGroup, h.F, 1);
                        if (g + 1 > _hGroupMax) _hGroupMax = g + 1;
                    }
                }
                if (ok) { kept++; continue; }
                EndHunter(h, UTrim, now, true, false);
            }
            HTrim.Clear();
        }

        /// <summary>Wolni jezdzcy wrecz szyku do Threat (want = int.MaxValue: wszyscy; inaczej najblizsi strzelcowi). Recenzja 204 (2): najwyzej ScanPerPass
        /// ludzi przejrzanych na pass (wszystkie Take i RangedPass razem; przy cieciu poczatek przegladu przesuwany - kazdy po kolei).</summary>
        private static void Take(Mission m, Threat t, FI fi, int want, float now, ref int sent, ref int sentCharge)
        {
            // 283 R3: szyk w zwarciu zostaje (chyba ze wodz, wartosc szyku ofiary, polowa strzelcow strony), oslona skrzydla przed jazda wroga zostaje
            int pull;
            bool kt = _z4Next == ZKontraRole;   // 347b A344-3c: powody odrzucenia kontry (KontraConfirm)
            if (!CavAllowed(t, fi, out pull)) { if (kt) _ktCav++; return; }
            int cap = want;
            if (t.Group)
            {
                int g;
                FormGroup.TryGetValue(fi.F, out g);
                int room = Math.Max(0, PerVictim - g);
                if (room <= 0) { _hGroupCut++; if (kt) { _ktCap++; _ktTimed = false; } return; }   // szyk oddal juz limit - bez przegladu
                if (room < cap) cap = room;
            }
            int left = _hScanCap - _hScan;
            if (left <= 0) { _hScanCut++; if (kt) { _ktCap++; _ktTimed = false; } return; }
            // 347d: szyk bez wolnych w przegladzie kontry (bez ciecia limitu) - GNear pomija go do konca przerwy / zwarcia odrzuconych (gdy wszystkie odrzucenia
            // sa czasowe), inaczej ZAnswer s; przewaga 344 nie liczy ludzi, ktorych nie da sie wyslac
            int ktCut0 = kt ? _ktCap + KtNo[NwQuery] : 0;
            float ktFree = float.MaxValue;
            bool ktOther = false;
            HUnits.Clear();
            fi.F.ApplyActionOnEachUnit(HCollect);   // gra iteruje swoje listy - my tylko zbieramy
            HCand.Clear();
            Vec2 sp = t.S.Position.AsVec2;
            int nu = HUnits.Count, off = nu > left ? _hScanOff % nu : 0, used = 0;
            for (int k = 0; k < nu; k++)
            {
                int u = off + k;
                if (u >= nu) u -= nu;
                var a = HUnits[u];
                int why = Elig(m, a, t, now);
                if (why == -2) { if (kt) _ktSkip++; continue; }   // recenzja 204 (3): juz pod 204 / pieszy / konny lucznik - poza limitem przegladu (347d: pod 204 - GFree)
                if (used >= left) { _hScanCut++; _hScanOff += k; if (kt) _ktCap++; break; }   // reszta szyku w nastepnym passie (poczatek przesuniety)
                used++;
                if (why >= 0)
                {
                    NoteNw(a, why);
                    if (kt)
                    {
                        KtNo[why]++;
                        float tu;
                        if (why == NwCool && HuntCool.TryGetValue(a, out tu)) { if (tu < ktFree) ktFree = tu; }
                        else if (why == NwMelee && MeleeUntil.TryGetValue(a, out tu)) { if (tu < ktFree) ktFree = tu; }
                        else ktOther = true;
                    }
                    continue;
                }
                HCand.Add(new KeyValuePair<float, Agent>(a.Position.AsVec2.Distance(sp), a));
                if (kt) _ktCand++;
                if (_rKey) RCavFree.Add(a.Index);   // 283: wolna jazda (do wyslania)
            }
            _hScan += used;
            HUnits.Clear();
            if (t.Group && HCand.Count > cap) _hGroupCut++;
            // najblizsi strzelcowi najpierw; zapytanie o zwarcie tylko dla potrzebnych (recenzja 204: limit zapytan nie idzie na ludzi, ktorych nie wyslemy)
            if (HCand.Count > 1) HCand.Sort((x, y) => x.Key.CompareTo(y.Key));
            int n = 0;
            for (int i = 0; i < HCand.Count && n < cap; i++)
            {
                var a = HCand[i].Value;
                if (_hQPass >= ShieldsUp.QueriesPerPass)
                {
                    for (int j = i; j < HCand.Count; j++) NoteNw(HCand[j].Value, NwQuery);
                    if (kt) KtNo[NwQuery] += HCand.Count - i;
                    break;
                }
                _hQPass++;
                if (EnemyNear(m, a, t.S))
                {
                    MeleeUntil[a] = now + ShieldsUp.Window;   // zapamietane - nastepne passy bez zapytania
                    NoteNw(a, NwMelee);
                    if (kt) { KtNo[NwMelee]++; if (now + ShieldsUp.Window < ktFree) ktFree = now + ShieldsUp.Window; }
                    continue;
                }
                StartHunter(t, a, fi, (byte)(t.MeleeEver % 2 == 0 ? RoleIntercept : RoleCut), 0f, now);
                n++;
            }
            HCand.Clear();
            if (n <= 0)
            {
                if (kt && _ktCap + KtNo[NwQuery] == ktCut0)
                {
                    bool oth = ktOther || ktFree == float.MaxValue;
                    NoFreeF[fi.F] = oth ? now + ZAnswer : Math.Max(now + ZAnswer, ktFree);
                    // 347d-r: odrzucenia nieczasowe - pusta kontra nie cofa zdarzenia A344-2, blokada nie zdejmuje trafien A344-4
                    if (oth) { NoFreeOth.Add(fi.F); _ktTimed = false; } else NoFreeOth.Remove(fi.F);
                }
                else if (kt) _ktTimed = false;   // ciecie limitu przegladu / zapytania - nie wiadomo, czy szyk ma wolnych
                return;
            }
            NotePull(pull, n);
            sent += n;
            if (fi.Charging) sentCharge += n;
            if (HFormsTxt.Length > 0) HFormsTxt.Append(", ");
            HFormsTxt.Append(fi.F.FormationIndex).Append(' ').Append(n).Append('/').Append(fi.N).Append(fi.Charging ? " w szarzy" : "");
        }

        private static void NoteNw(Agent a, int why)
        {
            if (NwSeen.Add(((long)a.Index << 4) | (long)why)) Nw[why]++;
        }

        /// <summary>-1 = moze (zwarcie sprawdza Take), -2 = pominiety bez licznika (pieszy, juz pod 204, konny lucznik z amunicja - rola strzelecka), inaczej Nw*.</summary>
        private static int Elig(Mission m, Agent a, Threat t, float now)
        {
            if (a == null || !a.IsActive() || !a.IsHuman || Hunters.ContainsKey(a)) return -2;
            if (a.IsMainAgent || !a.IsAIControlled) return NwPlayer;
            var mt = a.MountAgent;
            if (mt == null) return -2;
            if (HeroCaution.IsBodyguardAnyThread(a)) return -2;   // 594: straznik gwardii przybocznej
            if (a.IsHero) return NwHero;
            if (MarchToContact.IsDragon(mt) || Undead.Character(a.Character)) return NwOther;
            if (Banner(a)) return NwBanner;
            if (a.IsRangedCached) return -2;
            if (a.IsRunningAway || SurvivalMode.InPanic(a) || Withdrawing(a)) return NwPanic;
            Rider r;
            if (RidingAnyThread(a) || (Riders.TryGetValue(a, out r) && r.St == RChase)) return NwChase;
            if (m.MissionEnded || a.GetComponent<VictoryComponent>() != null) return NwOther;
            float cu;
            if (HuntCool.TryGetValue(a, out cu) && now < cu) return NwCool;
            if (Blown(HorseS(a))) return NwHorse;
            if (a.Position.AsVec2.Distance(t.S.Position.AsVec2) > _maxFrom) return NwFar;
            if (!a.CanBeAssignedForScriptedMovement()) return NwBusy;   // pozycja skryptowa kogos innego (143 / 149 / 158), odlaczony, przy obiekcie
            float mu;
            if (MeleeUntil.TryGetValue(a, out mu) && now < mu) return NwMelee;   // recenzja 204: zwarcie z ostatnich ShieldsUp.Window s - bez zapytania
            if (IntactNear(t.SSide, a.Position.AsVec2, CounterFootGap)) return NwIntact;   // recenzja 204: przy nietknietym szyku strony strzelca
            if (_zOn && t.Z333 && ZoneGap(t.SSide, a.Position.AsVec2, t.ZEx) < ZClampGap) return NwZone;   // 333: kandydat przy strefie armii strzelca
            return -1;   // zapytanie o zwarcie w Take - tylko dla potrzebnych, najblizszych
        }

        /// <summary>Lucznicy strony (piesi i konni lucznicy z amunicja) w zasiegu strzelca - cel na niego, gdy nikt z ich strony nie stoi w 8 m od niego.
        /// Zwraca liczbe nowych.</summary>
        private static int RangedPass(Mission m, Threat t, Vec2 sp, float now)
        {
            // szyki lucznikow w zasiegu (zasieg szyku wedlug pierwszego czlowieka z amunicja - bez wolania gry u kazdego)
            var fl = HForms[t.Side];
            RangedForms.Clear();
            RangedRange.Clear();
            for (int i = 0; i < fl.Count; i++)
            {
                var fi = fl[i];
                if (fi.Player || fi.Retreat || !(fi.Rng || fi.Ha)) continue;   // piesi lucznicy i szyki konnych lucznikow
                var u0 = fi.F.GetFirstUnit();
                float range = 0f;
                if (u0 != null && u0.IsActive() && u0.IsRangedCached) range = ShooterRange(u0);
                if (range <= 1f || Math.Max(0f, sp.Distance(fi.C) - fi.R) > range) continue;
                RangedForms.Add(i);
                RangedRange.Add(range);
            }
            if (RangedForms.Count == 0 && t.Ranged <= 0) return 0;
            if (FriendsBlock(m, t, sp, now)) return 0;
            int n = 0;
            for (int j = 0; j < RangedForms.Count; j++)
            {
                if (_hNewRanged >= TrackPerStep) { _hRangedCap++; break; }
                if (_hScan >= _hScanCap) { _hScanCut++; break; }   // recenzja 204 (2): wspolny limit przegladu ludzi na pass
                var fi = fl[RangedForms[j]];
                float range = RangedRange[j];
                HUnits.Clear();
                fi.F.ApplyActionOnEachUnit(HCollect);
                int nu = HUnits.Count, off = nu > _hScanCap - _hScan ? _hScanOff % nu : 0;
                for (int k = 0; k < nu && _hNewRanged < TrackPerStep; k++)
                {
                    int u = off + k;
                    if (u >= nu) u -= nu;
                    var a = HUnits[u];
                    // recenzja 204 (3): juz pod 204 (takze na innego strzelca) i bez amunicji - poza limitem przegladu
                    if (a == null || !a.IsActive() || !a.IsHuman || Hunters.ContainsKey(a) || !a.IsRangedCached) continue;
                    if (_hScan >= _hScanCap) { _hScanCut++; _hScanOff += k; break; }   // reszta szyku w nastepnym passie (poczatek przesuniety)
                    _hScan++;
                    if (!a.IsAIControlled || a.IsMainAgent || a.IsHero) continue;
                    if (Banner(a) || Undead.Character(a.Character) || HeroCaution.IsBodyguardAnyThread(a)) continue;   // 594: straznik gwardii
                    var mt = a.MountAgent;
                    if (mt != null && MarchToContact.IsDragon(mt)) continue;
                    if (a.IsRunningAway || SurvivalMode.InPanic(a) || Withdrawing(a) || RidingAnyThread(a)) continue;
                    if (!a.CanBeAssignedForScriptedMovement()) continue;
                    float mu;
                    if (MeleeUntil.TryGetValue(a, out mu) && now < mu) continue;   // recenzja 204: w zwarciu - bron sie, nie strzelaj do dalekiego
                    if (a.Position.AsVec2.Distance(sp) > range) continue;
                    StartHunter(t, a, fi, RoleRanged, range, now);
                    _hNewRanged++;
                    n++;
                }
                HUnits.Clear();
            }
            return n;
        }

        /// <summary>FF: swoi w LandRadius od strzelca - lucznicy 204 zdejmuja cel (jedno zapytanie na strzelca na pass; recenzja 204: wlasny limit, nie po
        /// jezdzcach; bez sprawdzenia - cel zdjety, nie trzymany). Recenzja 204 (3): wolane z RangedPass i co pass z ThreatsRun dla strzelca bez ThreatPass
        /// (znacznik FfPass). true = bez nowych lucznikow w tym passie.</summary>
        private static bool FriendsBlock(Mission m, Threat t, Vec2 sp, float now)
        {
            t.FfPass = _hPassN;
            if (_hQFriend >= ShieldsUp.QueriesPerPass)
            {
                for (int i = t.Hs.Count - 1; i >= 0; i--)
                {
                    if (i >= t.Hs.Count) continue;
                    var h = t.Hs[i];
                    if (h.Role == RoleRanged) EndHunter(h, UNoCheck, now, false, false);
                }
                return true;
            }
            _hQFriend++;
            bool friends = false;
            m.GetNearbyEnemyAgents(sp, ShieldsUp.LandRadius, t.S.Team, HBuf);
            for (int i = 0; i < HBuf.Count; i++)
            {
                var x = HBuf[i];
                if (x != null && x.IsHuman && x.IsActive()) { friends = true; break; }
            }
            HBuf.Clear();
            if (friends)
            {
                if (t.Ranged > 0)
                {
                    _hFriendBlock++;
                    for (int i = t.Hs.Count - 1; i >= 0; i--)
                    {
                        if (i >= t.Hs.Count) continue;
                        var h = t.Hs[i];
                        if (h.Role == RoleRanged) EndHunter(h, UFriend, now, false, false);
                    }
                }
                return true;
            }
            return false;
        }

        private static Hunter StartHunter(Threat t, Agent a, FI fi, byte role, float range, float now)
        {
            CleanShot.Yield(a);   // 310: nasz wpis czystego strzalu zdjety (wstrzymanie ognia tez) - cel ustawia 204/283 ponizej
            var h = new Hunter { A = a, F = fi.F, T = t, Role = role, Start = now, Range = range, Z4 = role == RoleRanged || role == RoleFoot ? ZNone : _z4Next };   // 344: rola wobec strzelca
            Hunters[a] = h;
            HList.Add(h);
            t.Hs.Add(h);
            a.SetAutomaticTargetSelection(false);
            a.SetTargetAgent(t.S);
            if (fi.Player) { _hFromPlayer++; if (_rKey) _rFromPlayer++; }   // nie powinno sie zdarzyc (kontrola - oczekiwane 0)
            bool test = ReferenceEquals(t.S, _tA);
            if (role == RoleRanged)
            {
                MarkIn(ref _aiming, a, true);
                t.Ranged++;
                if (a.MountAgent != null) HHorseArch.Add(a.Index); else HFootArch.Add(a.Index);
                if (_rKey) RArch.Add(a.Index);
                if (test) _tArch++;
                return h;
            }
            if (role == RoleFoot)
            {
                // 283 R2: pieszy oddzial - cel na nekajacego, pozycja skryptowa na nim co 0.25 s (Steer), bez capu marszu (PostSpeed / CapFor - _countering)
                MarkCounter(a, true);
                t.Foot++;
                t.FootEver++;
                Bump(FormFoot, fi.F, 1);
                RFoot.Add(a.Index);
                RFootForms.Add(fi.F);
                if (test) _tFoot++;
                Steer(h, now);
                return h;
            }
            MarkCounter(a, true);
            t.Melee++;
            t.MeleeEver++;
            h.Group = t.Group;
            h.RideFrom = fi.Rest;   // 291b: smycz, gdy w poscigu jedzie caly szyk (LeashHome)
            Bump(FormRiders, fi.F, 1);
            if (h.Group)
            {
                Bump(FormGroup, fi.F, 1);
                int g;
                FormGroup.TryGetValue(fi.F, out g);
                if (g > _hGroupMax) _hGroupMax = g;
            }
            HRiders.Add(a.Index);
            HFormsSent.Add(fi.F);
            if (fi.Charging) _hSentCharge++;
            if (test) _tRiders++;
            Steer(h, now);
            return h;
        }

        private static void StartEp(Threat t, float now, int sent, int sentCharge, int archers, float dist, int down)
        {
            t.Active = true;
            t.Start = now;
            t.FirstContact = -1f;
            t.Blows = 0;
            t.RidersLost = 0;
            t.MaxFar = 0f;
            t.LastEnd = -1;
            t.Ep = ++_hEp;
            if (ReferenceEquals(t.S, _tA)) _tEp++;
            // 204: linie i liczniki epizodow tylko dla konnego strzelca (jak dotad); 283: linia "Nekanie (283) start" dla kazdego epizodu przy kluczu
            t.Line204 = t.S != null && t.S.MountAgent != null && !(_rKey && MeleeKind(t));
            t.Rx = _rKey;
            if (t.Rx) ReactStartLine(t, dist);
            if (!t.Line204) return;
            if (_hLines >= HuntMaxLines) return;
            _hLines++;
            var s = t.S;
            Log.Info("Jazda na strzelca (204) start: strzelec " + Who(s) + " (" + (s.IsMainAgent ? "gracz" : "AI") + ", konno, " + Weapon(s) + ") | strona "
                     + (t.Side == 1 ? "atak" : "obrona") + " | wykrycie " + (t.First >= 0 ? DName[t.First] : "?") + ", pociskow w 5 s " + t.Shots.Count
                     + ", padlo od niego " + down + " | poziom " + LName[t.Level] + (t.Screen ? " (zaslona - strzelec przy swojej piechocie)" : "")
                     + " | szyki [" + HFormsTxt + "] | jezdzcow " + sent + " (z szyku w szarzy " + sentCharge + "), lucznikow na cel " + archers
                     + " | odleglosc od szyku " + F0(dist) + " m");
        }

        /// <summary>Koniec epizodu: wynik, linia, wszyscy ludzie strzelca oddani grze (przerwa jezdzcow).</summary>
        private static void EndEp(Threat t, int outcome, float now)
        {
            if (!t.Active) return;
            t.Active = false;
            if (t.Line204)
            {
                HOut[outcome]++;
                HEpL[Math.Max(1, Math.Min(3, t.Level))]++;
            }
            float dur = Math.Max(0f, now - t.Start);
            for (int i = t.Hs.Count - 1; i >= 0; i--)
            {
                if (i >= t.Hs.Count) continue;
                var h = t.Hs[i];
                try { EndHunter(h, UThreat, now, outcome != HEnded, false); }
                catch (Exception e) { HStumble("HorsePursuit.JazdaKoniecEpizodu", e); DropHunter(h); }
            }
            t.Level = 0;
            t.L2At = 0f;
            if (t.Rx)
            {
                int dn;
                DownBy.TryGetValue(t.S, out dn);
                t.DownAtEnd = dn;
                ReactEndLine(t, outcome, dur);
            }
            if (!t.Line204) return;
            if (_hLines >= HuntMaxLines) return;
            _hLines++;
            Log.Info("Jazda na strzelca (204) koniec: " + HName[outcome] + " po " + dur.ToString("0.0", Inv) + " s | strzelec " + Who(t.S) + " | jezdzcy padli "
                     + t.RidersLost + ", ciosy w strzelca " + t.Blows + ", kontakt " + (t.FirstContact >= 0f ? (t.FirstContact - t.Start).ToString("0.0", Inv) + " s" : "-")
                     + ", najdalej od szyku " + F0(t.MaxFar) + " m");
        }

        private static void EndThreat(Threat t, int outcome, float now)
        {
            // 311a: epizod oslony zamkniety bez zwalniania - ludzi (takze 311a) zwalnia petla nizej, wynik 283 z EndEp
            if (t.Cov != null) CoverEnd(t, outcome == HDownRiders || outcome == HDownOthers ? CeDown : outcome == HEnded ? CeEnded : CeOther, now, false);
            // 347d-r: cofniete 347d "HAway = dobry wynik" - at347 l.794/796 i l.821/822: "odpedzony" 1 s po kontrze, strzelec w fazie ucieczki skryptu
            // testu i z powrotem po 3 s (l.804 [13:24:06], [13:24:13]) - HAway nie mowi, ze odpedzila go kontra
            try { Front344End(t, outcome == HDownRiders || outcome == HDownOthers, now, HName[outcome]); } catch (Exception e) { _zStum++; HStumble("HorsePursuit.Front344", e); }   // 344: wynik kontry
            if (t.Active) EndEp(t, outcome, now);
            for (int i = t.Hs.Count - 1; i >= 0; i--)
            {
                if (i >= t.Hs.Count) continue;
                var h = t.Hs[i];
                try { EndHunter(h, UThreat, now, false, false); } catch (Exception e) { HStumble("HorsePursuit.JazdaKoniecStrzelca", e); DropHunter(h); }
            }
            RemoveThreat(t);
        }

        private static void RemoveThreat(Threat t)
        {
            Threat cur;
            if (t.S != null && Threats.TryGetValue(t.S, out cur) && ReferenceEquals(cur, t)) Threats.Remove(t.S);
            ThreatList.Remove(t);
            MarkIn(ref _hunted, t.S, false);
            try { t.GoneAt = Mission.Current != null ? Mission.Current.CurrentTime : 0f; } catch { t.GoneAt = 0f; }   // 283: postoj trzyma jeszcze ShieldsUpHoldSeconds
        }

        /// <summary>Czlowiek oddany grze: cel automatyczny, pozycja skryptowa zdjeta (jak 148 Uncontrol; force - przed pierwszym ruchem 143).</summary>
        private static void EndHunter(Hunter h, int why, float now, bool cool, bool force)
        {
            var t = h.T;
            var a = h.A;
            if (a != null)
            {
                Hunter cur;
                if (Hunters.TryGetValue(a, out cur) && ReferenceEquals(cur, h)) Hunters.Remove(a);
            }
            HList.Remove(h);
            t.Hs.Remove(h);
            bool rider = h.Role == RoleIntercept || h.Role == RoleCut;
            bool foot = h.Role == RoleFoot;   // 283
            bool cov = h.Cov != 0;            // 311a
            if (cov) { _cvEnded++; h.Cov = 0; }
            if (foot) FEnd[why]++; else UEnd[why]++;
            if (rider) { MarkCounter(a, false); t.Melee--; t.LastEnd = why; Bump(FormRiders, h.F, -1); if (h.Group) Bump(FormGroup, h.F, -1); }
            else if (foot)
            {
                MarkCounter(a, false); t.Foot--; t.LastEnd = why; Bump(FormFoot, h.F, -1);
                // recenzja 283 (3): powrot bez dogonienia - przerwa na nekajacego (nie co pass nowi ludzie z tego samego szyku)
                if (why == ULeash || why == UTime || why == URange) { t.FootCool = now + CounterCool; _rFootCoolN++; }
            }
            else { MarkIn(ref _aiming, a, false); t.Ranged--; }
            if (a != null && a.IsActive())
            {
                try { a.SetAutomaticTargetSelection(true); a.InvalidateTargetAgent(); } catch { }
                // pozycja skryptowa: jezdzcy, piechota 283 i lucznicy na punkcie kroku 283 (odwrot rannego 143 - jego pozycja zostaje, chyba ze force)
                if ((rider || foot || h.Step) && (force || a.IsRunningAway || !Withdrawing(a)))
                {
                    try { if ((a.GetScriptedFlags() & Agent.AIScriptedFrameFlags.GoToPosition) != 0) { a.DisableScriptedMovement(); if (cov) _cvRel++; } } catch { }
                }
            }
            if (cool && (rider || foot) && a != null) HuntCool[a] = now + CounterCool;
            // recenzja 311a (5): ostatni szturmujacy przy zywym epizodzie oslony - epizod 283 trwa (obchodzacy zostaja; konczy go cisza po koncu oslony)
            if ((rider || foot) && t.Active && t.Melee + t.Foot <= 0 && !(cov && t.Cov != null)) EndEp(t, Outcome(why), now);
        }

        /// <summary>Po wyjatku przy zwalnianiu - tylko wypisanie ze stanu (bez wolania gry).</summary>
        private static void DropHunter(Hunter h)
        {
            if (h.A != null) { Hunters.Remove(h.A); MarkCounter(h.A, false); MarkIn(ref _aiming, h.A, false); }
            HList.Remove(h);
            if (h.T != null)
            {
                if (h.T.Hs.Remove(h))
                {
                    if (h.Role == RoleFoot) { h.T.Foot--; Bump(FormFoot, h.F, -1); }
                    else if (h.Role != RoleRanged) { h.T.Melee--; Bump(FormRiders, h.F, -1); if (h.Group) Bump(FormGroup, h.F, -1); }
                    else h.T.Ranged--;
                }
            }
        }

        private static int Outcome(int why)
        {
            switch (why)
            {
                case UHorse: return HHorses;
                case ULeash: return HLeash;
                case URetreat: return HRetreat;
                case UEnded: return HEnded;
                default: return HOther;
            }
        }

        // ------------------------------------------------------------ sterowanie (co 0.25 s i po kazdym passie)

        private static void HuntTrack(Mission m, float now)
        {
            DrainBlows(m, now);
            int n = HList.Count;
            if (n > 0)
            {
                int budget = TrackPerStep;
                int start = _hRot > 0 && _hRot < n ? _hRot : 0;
                int next = 0;
                for (int k = 0; k < n; k++)
                {
                    int i = start + k;
                    if (i >= n) i -= n;
                    if (i >= HList.Count) break;
                    var h = HList[i];
                    if (h.Role == RoleRanged) continue;
                    if (budget <= 0) { next = i; break; }
                    budget--;
                    try
                    {
                        int why = HunterCheck(m, h, now, false);
                        if (why >= 0) { EndHunter(h, why, now, why != UGone && why != UEnded, false); n = HList.Count; continue; }
                        Steer(h, now);
                    }
                    catch (Exception e)
                    {
                        HStumble("HorsePursuit.JazdaCel", e);
                        if (++h.Fails >= FailsOut)
                        {
                            _hDropped++;
                            try { EndHunter(h, UOther, now, true, false); } catch { DropHunter(h); }
                            n = HList.Count;
                        }
                    }
                }
                _hRot = next;
            }
            try { CoverTick(m, now); } catch (Exception e) { CvStumble("HorsePursuit.Oslona", e); }   // 311a: ukrycie, obejscie (epizod co 0.5 s)
            try { HuntTestStep(m, now, false); } catch (Exception e) { HStumble("HorsePursuit.JazdaTest", e); }
        }

        /// <summary>Punkt jezdzca: w 30 m prosto na strzelca; dalej co drugi w punkt przeciecia, co drugi 30 m za strzelcem (odciecie ucieczki od naszego szyku);
        /// strzelec przy swojej piechocie - zaslona 30 m przed naszym szykiem pieszym.</summary>
        private static void Steer(Hunter h, float now)
        {
            var t = h.T;
            var s = t.S;
            var a = h.A;
            if (s == null || !s.IsActive()) return;
            Vec2 sp = s.Position.AsVec2;
            float d = a.Position.AsVec2.Distance(sp);
            if (d <= ShieldsUp.RaiseNear && t.Active && t.FirstContact < 0f) Contact(t, a, d, now);
            Vec2 p = sp;
            // 344 F: jezdziec stoi na punkcie frontu przodem do strzelca (bez zawracania tylem); cel dalej strzelec (cios, gdy podjedzie)
            if (h.Z4 == ZFrontRole && h.FrontAt.IsValid && h.Role != RoleFoot)
            {
                var wf = s.GetWorldPosition();
                if (!wf.IsValid) return;
                wf.SetVec2(h.FrontAt);
                if (wf.GetNavMesh() == UIntPtr.Zero) { wf = a.GetWorldPosition(); h.FrontAt = a.Position.AsVec2; }
                Vec2 fd = sp - h.FrontAt;
                float rot = fd.Length > 0.5f ? fd.RotationInRadians : a.LookDirection.AsVec2.RotationInRadians;
                a.SetScriptedPositionAndDirection(ref wf, rot, false, Agent.AIScriptedFrameFlags.None);
                _hSets++;
                return;
            }
            if (h.Role == RoleFoot) { if (h.Cov >= CvRushL) p = RushPoint(h, sp, d); }   // 283: piechota prosto na nekajacego (smycz 50 m trzyma ja przy szyku); 311a: szturm z boku, w 12 m prosto
            else if (t.Screen && t.ScreenC.IsValid)
            {
                Vec2 c = t.ScreenC;
                float dc = c.Distance(sp);
                if (dc > 0.1f) p = c + (sp - c) * (Math.Min(t.ScreenR + HuntScreen, dc) / dc);
            }
            else if (d > HuntScreen)
            {
                if (h.Role == RoleIntercept || h.Z4 == ZKontraRole)   // 344 K: przeciecie, bez odciecia (w Rb prosto - galaz wyzej)
                {
                    var sm = s.MountAgent ?? s;
                    Vec2 vel = sm.Velocity.AsVec2;
                    float vs = vel.Length;
                    if (vs > 0.5f)
                    {
                        float vr = 0f;
                        var am = a.MountAgent;
                        try { vr = am != null ? am.GetMaximumForwardUnlimitedSpeed() : 0f; } catch { vr = 0f; }
                        if (vr < vs) vr = vs;
                        float lead = Math.Min(vs * d / vr, d);
                        p = sp + vel * (lead / vs);
                    }
                }
                else if (t.EscC.IsValid)
                {
                    Vec2 e = sp - t.EscC;
                    float le = e.Length;
                    if (le > 0.1f) p = sp + e * (Math.Min(HuntScreen, d) / le);
                }
            }
            if (_zOn && t.Z333 && h.Role != RoleFoot) p = ZoneClamp(t, p);   // 333: punkt jezdzca nie pod lukami armii strzelca
            var wp = s.GetWorldPosition();
            if (!wp.IsValid) return;
            if (p.x != sp.x || p.y != sp.y)
            {
                var wq = wp;
                wq.SetVec2(p);
                if (wq.GetNavMesh() != UIntPtr.Zero) wp = wq;   // punkt poza siatka - prosto na strzelca
            }
            a.SetScriptedPosition(ref wp, false, Agent.AIScriptedFrameFlags.None);
            _hSets++;
        }

        private static void Contact(Threat t, Agent a, float d, float now)
        {
            t.FirstContact = now;
            float dt = Math.Max(0f, now - t.Start);
            _hContactN++;
            _hContactSum += dt;
            if (dt < _hContactMin) _hContactMin = dt;
            if (dt > _hContactMax) _hContactMax = dt;
            if (ReferenceEquals(t.S, _tA) && _tContact < 0f) _tContact = dt;
            if (!t.Line204 || _hLines >= HuntMaxLines) return;   // 283: linia kontaktu 204 tylko w epizodzie konnego strzelca
            _hLines++;
            Log.Info("Jazda na strzelca (204) kontakt: po " + dt.ToString("0.0", Inv) + " s, jezdziec " + Who(a) + ", " + d.ToString("0.0", Inv) + " m | strzelec " + Who(t.S));
        }

        /// <summary>Ciosy jezdzcow 204 w strzelca (z OnHit, dowolny watek) - przypisanie do strzelca na glownym watku; cios = takze kontakt.</summary>
        private static void DrainBlows(Mission m, float now)
        {
            int n;
            lock (HLock) { n = BlowQ.Count; }
            if (n == 0) return;
            int[] idx;
            lock (HLock) { idx = BlowQ.ToArray(); BlowQ.Clear(); }
            for (int i = 0; i < idx.Length; i++)
            {
                for (int j = 0; j < ThreatList.Count; j++)
                {
                    var t = ThreatList[j];
                    if (t.S == null || t.S.Index != idx[i] || !t.Active) continue;
                    t.Blows++;
                    if (t.FirstContact < 0f && t.S.IsActive())
                    {
                        Agent best = null;
                        float bd = float.MaxValue;
                        for (int k = 0; k < t.Hs.Count; k++)
                        {
                            var h = t.Hs[k];
                            if (h.Role == RoleRanged || h.A == null) continue;
                            float d = h.A.Position.AsVec2.Distance(t.S.Position.AsVec2);
                            if (d < bd) { bd = d; best = h.A; }
                        }
                        if (best != null) Contact(t, best, bd, now);
                    }
                    break;
                }
            }
        }

        // ------------------------------------------------------------ zdarzenia (OnHit - dowolny watek; OnRemoved, BeforeWithdraw - glowny)

        /// <summary>OnHit (bywa z ticku asynchronicznego): cios wrecz jezdzca 204 w strzelca albo jego konia; trafienie jezdzca / lucznika 204 przez wlasna
        /// strone (FF). Tylko tablice wedlug Agent.Index, Interlocked i kolejka pod lockiem.</summary>
        private static void HuntOnHit(Agent victim, Agent affector, in Blow blow)
        {
            Agent vic = victim.IsMount ? victim.RiderAgent : victim;
            Agent att = affector.IsMount ? affector.RiderAgent : affector;
            if (vic == null || att == null || ReferenceEquals(vic, att)) return;
            CoverOnHit(att, vic);   // 311a: nekajacy z obejsciem trafiony (tablica, Interlocked)
            if (!blow.IsMissile && CounterAnyThread(att) && In(Volatile.Read(ref _hunted), vic))
            {
                Interlocked.Increment(ref _hBlows);
                lock (HLock) { if (BlowQ.Count < HuntBlowCap) BlowQ.Add(vic.Index); }
                return;
            }
            ReactOnHit(att, vic, in blow);   // 283: cios wrecz w szyk, ktory nie jest w zwarciu - kolejka nekania
            var at = att.Team;
            var vt = vic.Team;
            if (!MissionTeams.Valid(at) || !MissionTeams.Valid(vt) || at.Side != vt.Side) return;
            // 283: FF od lucznikow z celem 283 (pocisk lucznika pod sterowaniem w swojego)
            if (blow.IsMissile && Volatile.Read(ref _rLive) != 0 && In(Volatile.Read(ref _aiming), att)) Interlocked.Increment(ref _rFfArch);
            if (!HuntAnyThread(vic)) return;
            if (blow.IsMissile) Interlocked.Increment(ref _hFFMissile); else Interlocked.Increment(ref _hFFMelee);
        }

        /// <summary>OnRemoved (glowny watek): padlo od konnego (do poziomu), czlowiek 204 padl, strzelec padl (od jezdzcow 204 / od innych), nekajacy testu.</summary>
        private static void HuntRemoved(Mission m, Agent a, Agent by, bool down)
        {
            float now = m != null ? m.CurrentTime : 0f;
            try { CoverRemoved(a, by != null && by.IsMount ? by.RiderAgent : by, down); } catch (Exception e) { CvStumble("HorsePursuit.OslonaStrata", e); }   // 311a: przed zwolnieniem
            if (down && by != null)
            {
                Agent k = by.IsMount ? by.RiderAgent : by;
                // 204: padlo od konnego; 283: od kazdego (pieszy nekajacy - jeden za jednego R2, poziom jazdy)
                if (k != null && k.IsHuman && (k.MountAgent != null || _rKey) && a.Team != null && k.Team != null && a.Team.IsEnemyOf(k.Team))
                {
                    int c;
                    DownBy.TryGetValue(k, out c);
                    DownBy[k] = c + 1;
                }
            }
            Hunter h;
            if (Hunters.TryGetValue(a, out h))
            {
                if (down && h.Role == RoleFoot) _rFootLost++;
                else if (down && h.Role != RoleRanged) { h.T.RidersLost++; _hRidersLost++; }
                EndHunter(h, UGone, now, false, false);
            }
            Threat t;
            if (Threats.TryGetValue(a, out t))
            {
                bool byRider = false;
                if (by != null)
                {
                    Agent k = by.IsMount ? by.RiderAgent : by;
                    Hunter bh;
                    if (k != null && Hunters.TryGetValue(k, out bh) && ReferenceEquals(bh.T, t))
                    {
                        if (bh.Role == RoleIntercept || bh.Role == RoleCut) byRider = true;
                        else t.DownByResp = true;   // 283: padl od lucznika / piechoty z celem na niego
                    }
                }
                EndThreat(t, down ? (byRider ? HDownRiders : HDownOthers) : HOther, now);
            }
            if (ReferenceEquals(a, _tA)) TestEnd(m, down ? "padl" : "zszedl z pola", now);
        }

        /// <summary>BeforeWithdraw (143, przed pierwszym ruchem odwrotu): czlowiek 204 oddany grze, pozycja zdjeta; nekajacy testu zwolniony.</summary>
        private static void HuntBeforeWithdraw(Agent a)
        {
            float now = 0f;
            try { now = Mission.Current != null ? Mission.Current.CurrentTime : 0f; } catch { }
            Hunter h;
            if (Hunters.TryGetValue(a, out h)) EndHunter(h, UPanic, now, true, true);
            if (ReferenceEquals(a, _tA)) TestEnd(Mission.Current, "odwrot rannego", now);
        }

        // ------------------------------------------------------------ pomocnicze

        private static string Who(Agent a)
        {
            if (a == null) return "?";
            if (a.IsMainAgent) return "gracz";
            string id = "?";
            try { id = a.Character != null ? (a.Character.StringId ?? "?") : "?"; } catch { }
            return id + "#" + a.Index;
        }

        private static string Weapon(Agent a)
        {
            try
            {
                var w = a.WieldedWeapon;
                var d = w.IsEmpty ? null : w.CurrentUsageItem;
                return d != null ? d.WeaponClass.ToString() : "?";
            }
            catch { return "?"; }
        }

        // ------------------------------------------------------------ linia bitwy (raz na bitwe polowa)

        private static void HuntWrite()
        {
            if (!_field) return;
            int wyk = HDet[DHit] + HDet[DMiss] + HDet[DPass] + HDet[DAi];
            int eps = HEpL[1] + HEpL[2] + HEpL[3];
            var sb = new StringBuilder(2000);
            sb.Append("Jazda na strzelca (204): misja ").Append(_kind).Append(", klucz ").Append(_hKey ? "TAK" : "NIE (tylko wykrycia, bez sterowania)")
              .Append(" (konny strzelec wroga zauwazony po trafieniu, pudle w ").Append(ShieldsUp.MissRadius.ToString("0.0", Inv)).Append(" m od ludzi, upadku / przelocie w ")
              .Append(F0(ShieldsUp.LandRadius)).Append(" m, celu AI; L1 oddzial ").Append(PerVictim).Append(" + padlo od niego z szyku bez szarzy, L2 szyk (")
              .Append(F0(HuntClose)).Append(" m od konnicy, ").Append(_shots3).Append(" pociskow w ").Append(F0(ShieldsUp.Window)).Append(" s albo ktos padl), L3 cala jazda w ")
              .Append(F0(_maxFrom)).Append(" m (noc ").Append(_night ? "TAK" : "NIE").Append("); cisza ").Append(F0(_hold)).Append(" s; zaslona ").Append(F0(HuntScreen))
              .Append(" m przy piechocie strzelca w ").Append(F0(CounterFootGap)).Append(" m; kon ponizej ").Append(_restBelow).Append("; przerwa ").Append(F0(CounterCool))
              .Append(" s; szyki gracza, bohaterowie, chorazowie, smoki, umarli nigdy)")
              .Append(" | wykrycia ").Append(wyk).Append(" (trafienia ").Append(HDet[DHit]).Append(", pudla przy ludziach ").Append(HDet[DMiss]).Append(", przelot obok szyku ")
              .Append(HDet[DPass]).Append(", cel AI ").Append(HDet[DAi]).Append("; strzelcow ").Append(HShooters.Count).Append(", w tym gracz ").Append(_hPlayerShooter)
              .Append("; strzalow konnych ").Append(_hShotsSeen).Append("; ponad limit klatki ").Append(_hFrameOver).Append(')')
              .Append(" | epizody ").Append(eps).Append(" (L1 ").Append(HEpL[1]).Append(" / L2 ").Append(HEpL[2]).Append(" / L3 ").Append(HEpL[3])
              .Append("; podniesien poziomu ").Append(_hEscal).Append(", sekund zaslony ").Append(_hScreenSec).Append(')')
              .Append(" | jezdzcy wyslani ").Append(HRiders.Count).Append(" (szykow ").Append(HFormsSent.Count).Append(", z szyku w szarzy ").Append(_hSentCharge)
              .Append(", konni lucznicy na cel ").Append(HHorseArch.Count).Append(", lucznicy pieszo na cel ").Append(HFootArch.Count).Append(", strzaly w strzelca ")
              .Append(_hRangedShots).Append(", cel zdjety - swoi przy strzelcu ").Append(_hFriendBlock).Append(", limit lucznikow ").Append(_hRangedCap).Append(')')
              .Append(" | kontakt ").Append(_hContactN).Append(" (sr. ").Append(_hContactN > 0 ? (_hContactSum / _hContactN).ToString("0.0", Inv) : "-")
              .Append(" / min ").Append(_hContactN > 0 ? _hContactMin.ToString("0.0", Inv) : "-").Append(" / max ").Append(_hContactN > 0 ? _hContactMax.ToString("0.0", Inv) : "-")
              .Append(" s; ciosy w strzelca ").Append(Volatile.Read(ref _hBlows)).Append(')')
              .Append(" | wyniki ");
            for (int i = 0; i < HKinds; i++) sb.Append(i > 0 ? ", " : "").Append(HName[i]).Append(' ').Append(HOut[i]);
            sb.Append(" | nie wyslani: w zwarciu ").Append(Nw[NwMelee]).Append(", panika/odwrot ").Append(Nw[NwPanic]).Append(", poscig 148 ").Append(Nw[NwChase])
              .Append(", bohater ").Append(Nw[NwHero]).Append(", chorazy ").Append(Nw[NwBanner]).Append(", kon ").Append(Nw[NwHorse]).Append(", daleko ").Append(Nw[NwFar])
              .Append(", szyk gracza ").Append(Nw[NwPlayer]).Append(", strona przegrywa ").Append(Nw[NwLosing]).Append(", zajety ").Append(Nw[NwBusy]).Append(", przerwa ")
              .Append(Nw[NwCool]).Append(", limit zapytan ").Append(Nw[NwQuery]).Append(", smok/umarly ").Append(Nw[NwOther]).Append(", przy szyku strzelca ").Append(Nw[NwIntact])
              .Append(" | powroty: padl ").Append(UEnd[UGone]).Append(", panika ").Append(UEnd[UPanic]).Append(", kon ").Append(UEnd[UHorse]).Append(", smycz ")
              .Append(UEnd[ULeash]).Append(", odwrot wodza ").Append(UEnd[URetreat]).Append(", gracz przejal ").Append(UEnd[UPlayer]).Append(", klucz ").Append(UEnd[UKey])
              .Append(", koniec bitwy ").Append(UEnd[UEnded]).Append(", koniec strzelca ").Append(UEnd[UThreat]).Append(", poza zasiegiem ").Append(UEnd[URange])
              .Append(", swoi przy strzelcu ").Append(UEnd[UFriend]).Append(", inne ").Append(UEnd[UOther]).Append(", zwarcie ").Append(UEnd[UMelee])
              .Append(", przy szyku strzelca ").Append(UEnd[UIntact]).Append(", bez sprawdzenia FF ").Append(UEnd[UNoCheck]).Append(", nadwyzka po obnizeniu ").Append(UEnd[UTrim])
              .Append(", strefa armii strzelca 333 ").Append(UEnd[UZone]).Append(", powrot szykiem 344 ").Append(UEnd[UPs344])   // recenzja 344 D6: powroty PS osobno
              .Append("; najdalej od szyku ").Append(F0(_hMaxFar)).Append(" m")
              .Append("; jezdzcy padli ").Append(_hRidersLost)
              .Append(" | strzelcy w szyku ").Append(HGroupShooters.Count).Append(" (najwiecej z jednego szyku ").Append(_hGroupMax).Append(", limit ").Append(PerVictim)
              .Append(", ucietych limitem ").Append(_hGroupCut).Append("; kontrola zwarcia ponad limit ").Append(_hChkOver).Append(')')
              .Append(" | koszt passu sr. ").Append(_hPassN > 0 ? (_hPassTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / _hPassN).ToString("0.000", Inv) : "-")
              .Append(" / max ").Append(_hPassN > 0 ? (_hPassMaxTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("0.000", Inv) : "-")
              .Append(" ms (passow ").Append(_hPassN).Append("; ludzi przejrzanych najwiecej ").Append(_hScanMax).Append(" na pass, limit ").Append(ScanPerPass)
              .Append(", ciec przegladu ").Append(_hScanCut).Append("; strzelcow naraz najwiecej ").Append(_hThrMax).Append(", na pass ").Append(ThreatsPerPass)
              .Append(", passow z odlozonymi ").Append(_hThrDefer).Append("; obnizen poziomu ").Append(_hLower).Append("; FF poza kolejka ").Append(_hFfOut).Append(')')
              .Append(" | z szyku gracza ").Append(_hFromPlayer).Append(" (oczekiwane 0)")
              .Append(" | pod sterowaniem 204 na koniec ").Append(_hLeft).Append(" (oczekiwane 0)")
              .Append(" | FF w jezdzcow ").Append(Volatile.Read(ref _hFFMissile) + Volatile.Read(ref _hFFMelee)).Append(" (pociski ").Append(Volatile.Read(ref _hFFMissile))
              .Append(", wrecz ").Append(Volatile.Read(ref _hFFMelee)).Append(')')
              .Append(" | cap marszu pominiety ").Append(Volatile.Read(ref _cCapSkip)).Append(", odswiezen celu ").Append(_hSets)
              .Append(" | test: ").Append(TestSummary())
              .Append(" | potkniecia jazda ").Append(_hStum).Append(" (wypadli ").Append(_hDropped).Append(").");
            Log.Info(sb.ToString());
        }
    }
}
