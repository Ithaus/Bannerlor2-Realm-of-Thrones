using System;
using System.IO;
using System.Xml;

namespace CrashScribe
{
    internal static class Config
    {
        // --- co lapiemy ---
        public static bool CatchUnhandled = true;      // bledy, ktore i tak wywala gre
        public static bool CatchFirstChance = true;    // bledy zlapane gdzies dalej - czesto prawdziwa przyczyna
        public static bool OnlyModdedFirstChance = true; // ...ale tylko te, w ktorych widac jakiegos moda
        public static bool WrapModMethods = true;      // siec Harmony na metodach naszych modow
        // UW (zawieszenie 19.10 16:09, docs/noc-1920/zawieszenie-CHANGELOG.md): siec i straz miejsc gry NIE zakladaja sie na metody, ktorych kod JIT
        // ma 1-4 bajty (puste SyncData, lambdy "() => { }") - 5-bajtowy skok Harmony nachodzi na opis stosu (UNWIND_INFO) zaraz za kodem; GC, ktory
        // zastanie watek na tym skoku, zakleszcza gre. Rozmiar kodu czytamy z naglowka JIT (UnwindCore.NativeTiny); NetTinyIlBytes to tylko tani filtr
        // wstepny (sprawdzamy metody o ciele IL do tylu bajtow). Gdy naglowka nie da sie odczytac - pomijamy ostroznie po samym IL. Wyjatek z takiej
        // metody i tak lapie siec metody, ktora ja wola. false = siec na wszystkich metodach jak dotad (naprawe opisu stosu robi wtedy UnwindRepair).
        public static bool NetSkipTinyMethods = true;
        public static int NetTinyIlBytes = 12;         // filtr wstepny IL (bajty); w grze 19.10 wszystkie nasze metody z kodem JIT < 5 B mialy IL <= 9 B
        public static bool GcPulseLog = true;          // UW: linia "GC (UW)" raz na minute zegara (liczba odsmiecan pamieci gen0/1/2 i ich przyrost) - pomiar, jak czesto GC zatrzymuje watki gry
        // UW (zawieszenie 19.10 16:09): naprawa opisu stosu malych zalatanych metod (nasze i cudze: gra, BLSE, ButterLib, BK). Skok Harmony na metodzie o kodzie 1-4 B
        // psuje pierwszy bajt UNWIND_INFO (0x19); GC na tym skoku zakleszcza gre. Przepisujemy skok przez trampoline tak, by ten bajt znow byl 0x19 - bez zmiany dzialania latki.
        // Piszemy do pamieci tylko przy dokladnym wzorcu, inaczej pomijamy i liczymy (metoda zostaje jak byla). Linia "Opis stosu (UW)". false = nic nie ruszamy (metody zostaja zepsute).
        public static bool UnwindRepair = true;
        public static bool SwallowModErrors = true;    // zlapany blad w modzie: zapisz i jedz dalej zamiast CTD
        public static bool WrapCampaignHotspots = true;// dodatkowa siec na newralgicznych miejscach gry
        public static bool ShowInGame = true;          // krotka czerwona notka na ekranie, ze cos poszlo nie tak
        public static int MaxReportsPerSession = 300;
        public static bool Stage8ProfileLog = true;    // E8/0 (242): linia "Profil CS (E8/0)" raz na dobe - bledy pierwszej szansy i czas Blame.Culprits (tylko pomiar)
        public static int KeepSessions = 15;
        public static bool RepeatKeyByMessage = true;  // SCRIBE-KLUCZ-POWTOREK (11.10): powtorka = ten sam komunikat (cyfry/hex na '#') i, przy FirstChance, ten sam wolajacy z zywego stosu; linia powtorki z opisem; false = po staremu (typ + pierwsza ramka sladu)

        // mody objete siecia; puste = wszystkie spoza Native
        public static string WrapModules = "RealisticCaptivity,GrandTourney,Armoury";

        // --- werbunek ---
        public static bool LocalRecruits = true;   // ochotnicy wedle kultury OSADY, nie notabla (chlopi z Polnocy to Polnocnicy)

        // --- rozrusznik fabuly ROT (os serialu + tempo nadrabiania) ---
        public static bool FabulaPacerEnabled = true;  // fabula ROT idzie po kolei, wedle osi serialu
        public static int FabulaPaceDays = 4;          // najwyzej jedno wydarzenie fabularne na tyle dni
        public static float FabulaTimeScale = 4.33f;   // rozciagniecie calej osi fabuly: 1.0 = daty ROT bez zmian (rok 84 dni); 4.33 = rok 364 dni Armoury (Jeff 04.10: "rozciagniete") - lata zgadzaja sie z serialem
        public static bool WarsFollowRenlyDeath = true;    // 613a: wojny ROT Stannis - korona (Westerlands) i Reach - Stannis ruszaja po smierci Renly'ego z odstepem z osi ROT (135 - 120 = 15 dni od startu RenlyDeathEvent, czyli doba po smierci), bez rozciagania x FabulaTimeScale; false = dzien 135 x skala jak dotad
        public static bool FabulaHarrenhalResolve = true;  // 320a: martwe wydarzenia ROT (lancuch Harrenhal bez Clegane, hold Dorzecza bez Dorzecza) pomijane od razu przez ROT SkipEvent (w zapisie ROT)

        // --- Zew Nocnego Krola (patrz NightKingCall.cs) ---
        public static bool NightKingCallEnabled = true;   // trupy z mniejszych band Innych ida do najsilniejszej, az ta dobije do progu oblezenia ROT
        public static int NightKingCallTarget = 520;      // tyle ZDROWYCH trupow w jednej bandzie (ROT oblega od 500; zapas na rannych)
        public static int NightKingCallKeep = 40;         // tyle zdrowych zostaje kazdemu dawcy
        public static int NightKingCallKeepNk = 120;      // tyle zostaje Nocnemu Krolowi, gdy oddaje
        public static float NightKingCallFullness = 0.85f;

        // --- Pochod Nocnego Krola (patrz NightKingCall.March) ---
        public static bool NightKingMarchEnabled = true;          // gotowa horda dostaje CEL: osada za Murem, ktorej garnizon zgniecie
        public static int NightKingMarchMin = 500;                // tylu ZDROWYCH musi miec horda, zanim damy jej cel (prog oblezenia ROT)
        public static float NightKingMarchOdds = 2.0f;            // ilu naszych na jednego obronce (garnizon + milicja); prog samego ROT to 2.5 i nie przepuszcza nic
        public static bool NightKingMarchRespectCooldown = true;  // szanujemy 5-dniowa przerwe ROT po kazdym oblezeniu
        public static bool NightKingMarchVerbose = true;          // raz na dzien wypisz tabelke osad za Murem z garnizonami i stanem wojny

        // --- Kalendarz Innych (T2 noc 08/09.10; patrz NightKingCall.OpenDay) ---
        public static bool NightKingCalendarEnabled = true;  // wylacznik calosci: Pochod i Zew czekaja na dzien celu
        public static int NightKingSiegeFromDay = 728;       // Piesc, Craster i minimum dla kazdego celu (poczatek 3. roku)
        public static bool NightKingRespectShackles = true;  // kajdany ROT 300/400/500 x FabulaTimeScale takze dla Pochodu
        public static int NightKingWallFromDay = 2184;       // Mur od 7. roku (serial s7 ok. 304 AC)
        public static int NightKingCallFromDay = 728;        // Zew spi do pierwszego terminu
        public static bool NightKingCalendarSiegeGate = true; // T2c (patrz NightKingGate.cs): Inni nie zaczynaja ani nie prowadza oblezenia / szturmu / rabunku zamknietego celu

        // --- Inni bez dosypki z niczego (T2b noc 08/09.10; patrz OthersGrowth.cs) ---
        public static bool OthersNoFreeGrowth = true;        // wylacznik calosci: Inni rosna tylko z nekromancji i odbitych jencow (+ szablon nowej bandy)
        public static bool OthersNoBirthDowry = true;        // bez +100 trupow ROT przy narodzinach bandy (zostaje szablon 53 + wodz)
        public static int OthersStartDowryDays = 2;          // bilans otwarcia: +100 przepuszczone w pierwszych N dobach kampanii (Jeff 07.10: 616 na start; 0 = bez wyjatku)
        public static bool OthersNoDailyWights = true;       // bez +2 trupow ROT dziennie na bande
        public static bool OthersNoMapVolunteers = true;     // bez "ochotnikow z mapy" gry (3-7 BasicTroop poza osada)

        // --- Reparacje w wojnach fabularnych ROT (T9 noc 08/09.10; patrz StorylineReparations.cs) ---
        public static bool StorylineWarNoReparations = true;  // pokoj w wojnie, ktora ROT i tak wypowiada od nowa nastepnej doby - bez reparacji Diplomacy (inne pokoje bez zmian)

        // --- Pokoj z biedy (E1 noc 09/10.10; patrz PovertyPeace.cs) ---
        public static bool PovertyPeace = true;  // krolestwo z pustym skarbcem: rzadziej wypowiada wojne (ocena BK), biedne rody chetniej glosuja za pokojem; wojny fabularne ROT bez zmian
        public static bool PovertyPeaceProposals = true;        // E1b: krolestwo z bieda skarbca >= 0.5 raz na 7 dob sklada wniosek o pokoj z wrogiem o najgorszym wyniku wojny (wojny niefabularne); false = tylko wnioski gry i BK
        public static bool PovertyPeaceArrearsMeasure = false;  // E1b: bieda z niedoplaty zwrotu zoldu korony (28 dob, wzgledem 25% i sredniej swiata) - wlaczyc po paczce 165; false = zapas skarbca (E1)

        // --- Oboz obleniczy (patrz Mends.RbSiegeCampFed) ---
        public static bool RbSiegeAttritionOnlyStarving = true; // straty obozu z RealisticBannerlord (2-5 dziennie, rosnace) tylko gdy oboz GLODUJE; garnizon - tylko gdy miasto bez zapasow // najsilniejsza banda pelna w tylu procentach limitu (ROT: oblezenie przy >= 0.8)

        // --- Oblezenie Harrenhal: przepustka BK (B6; patrz Mends.HarrenhalBkPass) ---
        public static bool HarrenhalBkArmyPass = true; // BK nie odmawia armii dowodcy jednego skryptowego CreateArmy oblezenia Harrenhal (Roose albo zastepca); false = po staremu (NRE polykany, zastepca)
        // --- Oblezenie Harrenhal: czekanie na Roose'a i sprzatanie po wydarzeniu (B6b; patrz Mends.HarrenhalWait, HarrenhalEnd, HarrenhalOldSaveCheck) ---
        public static bool HarrenhalWaitForRoose = true;     // Roose w bitwie albo w cudzym oblezeniu: proba odlozona (co godzine), zastepca dopiero po HarrenhalWaitHours; false = zastepca od razu (po staremu)
        public static int HarrenhalWaitHours = 72;           // limit czekania w godzinach gry (doba = 24 h niezaleznie od kalendarza Armoury); <= 0 = nie czekamy
        public static bool HarrenhalReleaseCommander = true; // koniec wydarzenia (postfiks CompleteEvent) i zmiana dowodcy (nasz port albo powrot sterow do ROT z Roose'em): armia oblezenia rozwiazana, dowodca odmrozony; false = jak ROT
        public static bool HarrenhalOldSaveFix = true;       // po wczytaniu: wydarzenie skonczone, a jego dowodca dalej zamrozony - odmrozenie (inni zamrozeni lordowie Polnocy tylko w logu)
        // --- Oblezenie Muru: sprzatanie dowodcy po wydarzeniu (B6c; patrz Mends.WallEnd, WallReleasePrev, WallOldSaveCheck) ---
        public static bool WallReleaseCommander = true;      // koniec wydarzenia (postfiks WallSiegeEvent.CompleteEvent) i zmiana dowodcy (nasz port albo powrot sterow do ROT z Mance'em): armia oblezenia rozwiazana, dowodca odmrozony; false = jak ROT
        public static bool WallOldSaveFix = true;            // po wczytaniu: oblezenie Muru skonczone, a jego dowodca dalej zamrozony - odmrozenie (inni zamrozeni lordowie Wolnych Ludzi tylko w logu)
        // --- Atuty BK z nagrody za bitwe (decyzja Jeffa 4, 12.10; patrz Mends.BkRewardPerks) ---
        public static bool BkBattleRewardPerks = true;       // latka BK BKBattleRewardTweakPatches nie wchodzi w 1.4.8 (nazwy parametrow) - nasze postfiksy z ta sama logika (CommanderWarband +25% wplywu, MercenaryFamousSellswords +20% i styl Cataphract +12% slawy), kazdy tylko gdy BK go nie ma; false = bez tych atutow

        // --- S9 (projekt oblezen 14.10, rozdz. 2; recenzja 14.10): BK bez nowych krolestw z rodow odchodzacych z lennem (patrz Mends.BkRebelKingdoms) ---
        public static bool BkRebelKingdoms = false;          // false (S9): secesja grupy radykalnej BK (RadicalGroup.TriggerRevolt / RebellionActions.CreateRebelKingdom - droga wszystkich panstw "County / Barony / Kingdom of" w fin30) - rody wychodza z lennem jako rody bez krolestwa (droga gry LeaveWithRebellion; po ustapieniu wladcy pokoj ze starym); bunt chlopski - BKClanBehavior._disableRebelKingdom = true (rod buntownikow po 30 dobach zostaje bez krolestwa); pliki BK nietkniete; true = jak dotad (BK robi krolestwa, latki secesji nie wpiete)

        // --- E8/M (247): edukacja BK gracza (patrz Quiet.KnownBkEducation, Mends.BkEducationCheck) ---
        public static bool QuietBkEducation = true;          // znany wyjatek BK CorrectPlayerEducation (finalizer BKROT go polyka): jedna linia zamiast bloku ERROR + raz na gre linia jezyka gracza w BK; false = blok ERROR jak dotad, bez linii

        // --- Z.3 (13.10): swaty lordow ROT szybciej (patrz MarriageFast.cs) ---
        // Pomiar w grze 13.10 (CHANGELOG "Z.3 SWATY ROT - pomiar w grze"): poza gra (sam ROT + BK na danych testu) nasza droga daje te same pary
        // i ten sam ciag losowy co oryginal; W GRZE NIE - model BK sam zuzywa generator gry w ocenie szansy (NpcCoupleMarriageChance), a my
        // pytamy o szanse rzadziej, wiec pary danego dnia sa inne, niz wylosowalby sam ROT (jak w dwoch rozgrywkach). Regula i szanse te same.
        public static bool MarriageFast = true;              // ROT CheckNPCMarriages liczone nasza droga: ta sama regula i te same szanse, ta sama doba - jedno przejscie po kandydatach przeciwnej plci, lord z zyjacym malzonkiem tylko "czy jest ktokolwiek"; pary w grze inne niz w samym ROT (wyzej); false = oryginal ROT bez latki
        public static bool MarriageFastShadow = false;       // bieg cienia: decyduje oryginal ROT, nasza droga tylko liczy od tego samego stanu generatora; linia doby "Swaty ROT (Z.3): klanow N, par stara droga A, nowa B, roznic R, czas stara X ms, nowa Y ms" - NARZEDZIE POMIARU, nie prog "0": w grze roznic stanu losowego jest ok. 85 rodow z 330 na dobe (BK losuje w ocenie szansy); wolniej niz kazda z drog osobno - tylko do testu
        public static bool MarriageOnlyViableCandidates = true;   // ZMIANA ROZGRYWKI (Jeff 13.10): wolny lord losuje tylko sposrod kandydatow, z ktorymi slub jest mozliwy (bez zyjacego malzonka, poza zalotami stanu >= 3, szansa modelu > 0) - dotad ponad polowa dziennych prob trafiala w kandydata bez szans; potrzebuje MarriageFast, nie dziala w biegu cienia; false = losowanie ROT jak dotad (ta sama regula co oryginal; poza gra takze te same pary, w grze nie - wyzej)
        public static float MarriageChanceScale = 0.17f;     // HAMULEC (Jeff 13.10: "Przyhamuj, aby sluby zawieraly sie rzadziej"; Jeff 14.10: "sluby - 48 slubow" na rok, zasada "1 dzien = 1 dzien"): mnoznik szansy slubu w rzucie wolnego lorda; pomiar: 113 slubow AI-AI na rok przed regula, 215 z regula bez hamulca, przy 0.7 291 w 728 dob (bieg dwuletni 13/14.10: 159 + 132). Od recenzji 14.10: przy MarriageTargetPerYear > 0 (domyslnie) to tylko mnoznik STARTOWY (pierwsze 1-2 doby po wczytaniu, zanim regulator ma srednia; 0.17 = model biegu dwuletniego dla roku 1-2); przy MarriageTargetPerYear = 0 - staly hamulec jak 13.10, TYLKO przy czynnej regule MarriageOnlyViableCandidates; zakres 0.1-1.0 (poza nim przyciecie z linia w logu - MarriageFast.OnSession); w biegu cienia nie dziala
        public static int MarriageTargetPerYear = 48;        // recenzja 14.10 (decyzja Jeffa "sluby - 48 slubow" na rok): REGULATOR - mnoznik doby = cel / CampaignTime.DaysInYear / srednia (28 dob) oczekiwanej liczby slubow przy mnozniku 1.0 (suma szans rzutow wolnych lordow naszej drogi), najwyzej 1.0, najmniej 0.02; staly mnoznik trzymal 48 tylko w roku 1-2 (pula wolnych lordow rosnie ok. 200 na rok - linia Z.3); dziala na kazdy rzut wolnego lorda naszej drogi (takze gdy regula MarriageOnlyViableCandidates stoi); 0 = staly MarriageChanceScale jak 13.10 (off); klucz NOWY - stary plik ustawien go nie ma, wiec dziala domyslna 48
        // --- Unikaty ROT - towarzysze (decyzja Jeffa 14.10 "jak jest martwy companion, to jest martwy"; patrz UniqueCompanions.cs) ---
        public static bool UniqueCompanionsStayDead = true;        // (1) unikat ROT, ktory naprawde zginal, zostaje na liscie zmarlych gry (UnregisterDeadHero) i ROT nie robi nowego (straz SpawnHero, lista zmarlych w zapisie); false = gra wymazuje, ROT odtwarza
        public static bool UniqueCompanionsMove = true;            // (2) TryKillCompanion gry: wolnego unikatu nie usuwa, tylko przenosi do miasta jego kultury (ta sama osoba); false = usuwa jak dotad (ROT robi nowego po wymazaniu)
        public static bool UniqueCompanionsDuplicateGuard = true;  // (3) raz na dobe: dwa zywe unikaty (bez rodzicow) z jednym wzorem - wolny drugi usuniety (Lost); false = bez straznika
        public static bool UniqueCompanionsChildren = true;        // (4) dziecko unikatu: zwykle imie (nie nazwa wzoru) i bez rzeczy wzoru rodzica przy narodzinach; false = jak w grze
        public static bool UniqueCompanionsLog = true;             // (5) linia doby "Unikaty ROT (UC)" - kazdy wzor: zywy / martwy / gdzie / rod / zawod, dzieci, liczniki; false = bez linii doby
        public static bool MarriageOffersPerYear = true;     // 14.10 (ta sama decyzja): oferty slubu dla rodu gracza (gra, MarriageOfferCampaignBehavior) na rok jak w roku gry 84 dni - caly proces rozciagniety x DaysInYear / 84: doba rodu AI przechodzi do rzutow gry z prawdopodobienstwem 84 / CampaignTime.DaysInYear (rok 364 = 0.231) i przerwa miedzy ofertami 7 x DaysInYear / 84 dob (30.3; gra 7 - recenzja 14.10); patrz MarriageOfferYear.cs; false = oferty jak w grze

        // --- P1 audytu modow 14.10: tytuly BannerKings na mapie ROT (patrz BkTitles.cs) ---
        public static bool BkTitlesUseRotFile = true;   // AM-26: sciezka pliku tytulow ROT ustawiana przed KAZDYM odczytem BK (InitializeTitles nowej gry i RetrofitOrphanedTitles kazdego wczytania) - dotad BKROTPatch ustawial ja tylko dla nowej gry, a wczytanie w nowym procesie bralo kalradyjski titles.xml BK (30 ksiestw Calradii w kampanii); false = jak dotad (b47fecc3)
        public static bool BkTitlesVillageFix = true;   // AUD-P1-5 (tylko z BkTitlesUseRotFile; BkTitles.FixVillages): wies przy twierdzy z tytulem BK bez wlasnego tytulu dostaje go w pierwszej godzinie sesji (biegnaca kampania) - lordship jak BK przy starcie gry (CreateLordship: de iure posiadacza twierdzy, kontrakt i suweren twierdzy, wasal twierdzy); BK sam nie dorabia; linia 'Mends: tytuly BK (AUD-P1-5)' z nazwami wsi; false = tylko nazwy (dorobione tytuly zostaja w zapisie)
        public static bool BkTitlesRot818 = true;       // AM-27 (tylko z BkTitlesUseRotFile): nasz plik tytulow dla mapy ROT 8.1.8 (zasob DLL, zapisywany do Documents\...\CrashScribe\bk_titles_rot818.xml) zamiast titles_6_3.xml BKROT z ROT 6.x - kazde z 97 miast i 130 zamkow z tytulem (dotad 25 bez), Lorath / Ibben / Qarth z tytulem krolewskim; false = titles_6_3 BKROT

        // --- P3 audytu modow 14.10 (RAPORT-AUDYT-MODOW.md rozdz. 3 i 5; kazdy klucz false = zachowanie b47fecc3) ---
        public static bool NotablesKeepSettlementCulture = true;   // AM-20 droga B (decyzja Jeffa 14.10, docs/STAN-PRAC.md 19:20 UTC): notable ZAWSZE w kulturze swojej osady - BK BKNotableBehavior.ApplyNotableCultureConversion zablokowane w calosci (bez zmiany kultury, bez kosztu wplywu, bez relacji -8; wszystkie drogi: doba HandleCultureConversions, rada PromoteCulture, rozmowa gracza), opcja rozmowy 'convert to my culture' wylaczona z opisem, zadanie rady PromoteCulture nic nie losuje; LocalLevies dalej prostuje WSZYSTKICH notabli do kultury osady (b47fecc3) - kultura calej osady zmienia sie dalej przez asymilacje BK, notable ida za nia; false = BK nawraca jak dotad (b47fecc3)
        public static bool LocalLeviesPreachersOnly = false;  // AM-20 droga A (alternatywa, NIE domyslnie; dziala tylko przy NotablesKeepSettlementCulture=false - nigdy obie naraz; tylko z LocalRecruits): krok 1 LocalLevies (kultura osady dla notabla) tylko dla kaplanow i bez kaplana z kultura glowy rodu pana - rzemieslnicy i kupcy podbitego miasta raz przyjmuja kulture pana jak w BK; obcy ochotnicy do kosza dalej u wszystkich; false = kazdy notabl dostaje kulture osady (b47fecc3)
        public static bool CultureTemplateRepair = true;      // AM-29: przy kazdym starcie sesji z list wzorcow kultur (lord / notable / rebel) wylatuja wpisy niegotowe z ROT-Content (np. spc_brotherhood_2 w lord_templates Westerlands - ok. 16% szansy na wywrotke przy zakladaniu rodu towarzysza) + siatka na CreateNewHeroForNewCompanionClan; false = listy jak dotad (b47fecc3)
        public static bool StopBkrotProsperityReset = true;   // AM-01: zdjete 3 prefiksy BKROT EarlyHeal (getter Town.Prosperity, CalculateLoyaltyChange, CalculateSecurityChange) - twierdza ponizej 100 dobrobytu nie dostaje juz 2000 / 4000 z niczego; w zamian straz NaN / Inf na Town.set_Prosperity, NaN w zapisie -> 0 przy starcie sesji; linia doby (NaN, czy prefiks BKROT wrocil); false = BKROT EarlyHeal jak dotad (b47fecc3)
        public static bool LorathFaithFix = true;             // AM-28: postfiks BKROT CultureHelpers.IsCultureEssosi - kultura nord (Lorath w ROT 8.1.8; BKROT zna stara 'lorathi') jest kultura Essos dla wiar BKROT; null w kulturach ulubionych wiary Pattern -> nord; w kampanii sprzed naprawy (zaden bohater nord bez wiary) jednorazowe nadanie wiary jak BK przy starcie gry; false = Lorath bez wiary BK (b47fecc3)
        // --- P2 audytu 14.10 (AM-10/11/12/15/18 + karawany): samowywolania BKROT - transpiler callvirt na sobie -> call modelu BK (patrz BkrotSelfCall.cs) ---
        // Kazdy klucz czytany raz przy starcie gry; false = ta metoda BKROT nielatana (samowywolanie, straznik zwraca 0 - stan b47fecc3).
        public static bool BkrotFixLegitimacy = true;        // AM-10: BKROTLegitimacyModel.CalculateKingdomLegitimacy -> BKLegitimacyModel (cel prawowitosci krolestw BK zamiast 0 + blogoslawienstwa ROT)
        public static bool BkrotFixInfluence = true;         // AM-11: BKROTInfluenceModel.CalculateInfluenceCap i CalculateInfluenceChange -> BKInfluenceModel (limit i zmiana wplywu w rachunkach BK: koszty wnioskow, pakty handlowe, armie BK, sukcesja, tytuly)
        public static bool BkrotFixArmyCost = true;          // AM-12: BKROTArmyModel.CalculatePartyInfluenceCost -> BKArmyManagementModel (Call Banners i laczenie armii BK kosztuja wplyw)
        public static bool BkrotFixCulture = true;           // AM-15: BKROTCultureModel.CalculateAcceptanceGain i CalculateCultureWeight -> BKCultureModel (asymilacja i akceptacja kultur BK zamiast 1.0 / stoi; lojalnosc z asymilacji -4..+4 zamiast stale +4; kultura osady moze przejsc na kulture pana) - OD NOWEJ KAMPANII
        public static bool BkrotCultureBlessingsOwnerOnly = true; // AM-15 klucz 2 (tylko przy BkrotFixCulture): blogoslawienstwa ROT pana (wagi +25/+25/+50, akceptacja +0.04/+0.04/+0.08) tylko dla kultury pana, nie dla kazdej kultury osady; false = jak BKROT
        public static bool BkrotFixSpouseScore = true;       // AM-18: BKROTMarriageModel.GetSpouseScore -> BKMarriageModel (ocena malzonka w kontrakcie malzenskim BK gracza)
        // B10b (ERRORS.md A7 klasa 7; decyzja Jeffa 14.10 "tak napraw"): atuty BK z bitew (Warband +25% wplywu, Famous Sellswords +20% slawy,
        // Cataphract +12% slawy) - postfiksy na DefaultBattleRewardModel (BkBattlePerks.cs); false = atuty bez dzialania jak dotad.
        public static bool BkBattlePerksFix = true;
        // 15.10 (wywrotka d767 testu 6-letniego, Blackwater ROT): armia wydarzenia ROT tworzona, gdy Kingdom.CreateArmy jej nie utworzyl; GatherArmyAction bez armii pomijany (RotStoryArmies.cs)
        public static bool RotStoryArmyGuard = true;
        // 15.10 (Jeff: "czemu ma dwa razy piety?"): BK MapInfoPietyPatches dodaje nowa pozycje poboznosci przy kazdym odswiezeniu paska mapy (BkPietyBar.cs)
        public static bool BkPietyBarOnce = true;
        // 15.10 (test 6-letni, "Denerys napraw"): tron fabularny ROT (StoryThrone.cs) - monarchie ROT (ustroj w pliku tytulow inny niz Republic), dopoki wladca
        // ze startu zyje i rzadzi: bez zmian ustroju / uzurpacji BK i bez wymuszonego wyboru wladcy (wybory republiki BK, abdykacja Diplomacy; sukcesja po smierci
        // jak dotad); zywy i wolny wladca ze startu w swoim krolestwie wraca na tron (poza tronem oddanym fabula ROT - Nocna Straz) i wychodzi z frakcji buntu
        // Diplomacy; jego rod nie odchodzi w secesji S9. false = jak dotad (BK moze zmienic ustroj i co rok wybierac innego wladce).
        public static bool StoryThroneGuard = true;
        public static bool BkrotFixCaravanIncome = true;     // BKROTClanFinanceModel.CalculateOwnerIncomeFromCaravan -> BKClanFinanceModel (przy RealisticCaravanIncome = true BK i tak daje 0)

        // --- NW (noc 16.10, rozpoznanie wydajnosci WGRANIA 61; tryb autotestu - TestMode.cs) ---
        public static bool MarriageLazyDraw = true;     // O1 (MarriageFast.PickViableLazy): wolny lord przy regule MarriageOnlyViableCandidates losuje kandydatow po kolei i ocenia tylko wylosowanych (ta sama regula, te same szanse, inny ciag losowy); false = pelna lista jak dotad
        public static bool EconomyAuditWeekly = true;   // O2 (EconomyAudit.Due): audyt ekonomii (economy-*.csv, linia EKONOMIA) raz na 7 dob i raz po wczytaniu; w autotescie bez pomiaru klatki codziennie; false = codziennie jak dotad
        public static bool ScribeKeepOpen = true;       // O9 (Scribe.Raw): log sesji otwartym plikiem (kazdy zapis od razu u systemu, zamkniecie przy wyjsciu); false = plik otwierany na kazdy zapis jak dotad

        // --- noc 17/18.10, paczka rot-wydarzenia (RAPORT-4-LATA rozdz. 2 pkt 6 "Joffrey zyje po Purpurowych Godach"; RotEventFx.cs) ---
        public static bool RotEventFx = true;               // glowny: kontekst wydarzen ROT + linie "ROT wydarzenie: <id> skutek ... wykonany / odroczony / zablokowany przez <kto>" i "ROT wydarzenia (RX)", zapis cs_rotfx_v1; false = nic nie wpiete (stan sprzed paczki), ponizsze klucze martwe
        public static bool RotEventDeathNow = true;         // smierc z wydarzenia ROT odlozona przez gre znakiem smierci (druzyna w bitwie / oblezeniu) - wykonana w pierwszej godzinie bez bitwy (oblezenie nie czeka; ta sama droga co gra po bitwie oblezenia); false = gra zabija dopiero po koncu oblezenia (tylko pomiar)
        public static bool RotEventHeirKeepsTitles = true;  // glowa rodu wyznaczona przez wydarzenie ROT (Cersei po Joffreyu, Bran po Robbie...) dziedziczy tytuly BK zabitego (suweren bez linii sukcesji / wyborow BK, reszta tytulow); false = BK wybiera dziedzica jak dotad (KL: Meryn Trant krolem)
        public static bool RotEventRulerInKingdom = true;   // tron z wydarzenia ROT dla rodu spoza krolestwa: rod niezalezny najpierw dolacza, rod w innym krolestwie / wybity / najemny / gracza - przekazanie pominiete; false = jak dotad (krolestwo moze dostac wladce spoza siebie - Nocna Straz w tescie 4 lat)

        // --- noc 17/18.10, paczka f19-kanon-a (Jeff: "stannis nie ma sojuszu z dorzeczem to bzdura!"; CanonAlliances.cs, PovertyPeace.cs) ---
        public static bool CanonAlliances = true;             // (2) sojusze jak w kronikach: w Westeros AI zawiera tylko Polnoc + Dorzecze, Stormlands + Reach (za zycia Renly'ego), Korona + Reach (po jego smierci); Stannis i Nocna Straz zadnych; Essos wolne; krolestwo gracza (gracz krolem) poza regula; false = sojusze jak w grze
        public static bool CanonAlliancesBreakOnLoad = true;  // (3) tylko z CanonAlliances: w pierwszej godzinie po wczytaniu sojusze AI spoza listy zerwane (EndAlliance gry - bez kary relacji; porozumienia wezwan zamkniete przed nim, kazde osobno); false = istniejace sojusze trwaja do konca
        public static bool CanonReachNorthWar = true;         // (4) po smierci Renly'ego (ROT OnRenlysDeath) wlaczona wojna fabularna ROT FIVE_KINGS_REACH_NORTH (Reach - Polnoc), ktora ROT ma zapisana, ale nigdy jej nie wlacza; wypowiada ja ROT (EnforceWars), raz; false = jak w ROT
        public static bool PovertyPeaceSkipOneOff = true;     // (5) E1: ubytek skarbca na dobe bez jednorazowych odplywow (przelew skarbca stolicy, okup) - doba ze spadkiem ponad 3 x max(mediana zmian z 7 dob, sasiednie doby, 1000) nie wchodzi do sredniej, ubytek nigdy wiekszy niz dotad; ta sama regula dla wszystkich krolestw; false = srednia z pierwszej i ostatniej doby jak dotad

        // --- 305c (31.10, Jeff: "sprawdz save i logi i popraw inne rzeczy"; DragonShips.cs) ---
        public static bool RotDragonShipsOnLand = true;       // smok ROT (AIDragon.RefreshAllCachedTargets -> ROTDragonMissionBehavior.GetAllShipPositions) w misji bez NavalShipsLogic (bitwa ladowa): pusta lista od razu, bez spisu encji sceny i bez AmbiguousMatchException ROT (GetMethod("HasScriptOfType") bez typow - 2 przeciazenia) co odswiezenie; wynik ten sam (oryginal i tak zwraca pusta liste); false = jak w ROT

        // --- 311f (31.10, Jeff: "sprawdz czemu mapa wojen stoi"; PovertyPeace.cs - krok 1 rozp311e) ---
        // --- 353 (07.11, Jeff: "tak rob"; SaiStrength353.cs): StrategicCampaignAI145 NearbyEnemyLordStrength - wynik oryginalu zapamietany na godzine gry ---
        public static bool SaiStrengthCache = true;   // ten sam cel / frakcja / promien w tej samej godzinie gry = liczba policzona przez oryginal w tej godzinie (bez ponownego przegladu wszystkich lordow); linia doby "Mends: SAI sila wrogow (353)"; false = latka nie wpieta (po restarcie gry)

        public static bool PeaceSkipForbiddenProposal = true;   // wniosek gry o pokoj (ConsiderPeace), ktorego zgody gry nie dopuszczaja (ROT: wojna fabularna wymuszona; Diplomacy), nie powstaje - gra i tak anulowalaby go w StartElection, ale dopiero po pobraniu wplywow wnioskodawcy; wymaga PovertyPeace; false = jak w grze (wplyw przepada)

        // --- 617e (17.11, crash at-279d: NRE w MissionScreen.ApplyBannerTextureToMesh z petli ThumbnailCache; Mends617e.cs) ---
        public static bool BannerArmourGuard617e = true;   // herb na zbroi (using_tableau): siatka bez materialu/shadera = herb pominiety zamiast NRE w odroczonym callbacku gry, ktory wywraca gre; raport na koniec misji "Mends: herb na zbroi (617e)"; false = latka nie wpieta (po restarcie gry)

        internal static void Load(string moduleDataDir)
        {
            try
            {
                var path = Path.Combine(moduleDataDir, "CrashScribe.settings.xml");
                if (!File.Exists(path)) return;
                var doc = new XmlDocument();
                doc.Load(path);
                var root = doc.DocumentElement;
                if (root == null) return;
                foreach (XmlNode n in root.ChildNodes)
                {
                    if (n.NodeType != XmlNodeType.Element) continue;
                    var v = n.InnerText.Trim();
                    switch (n.Name)
                    {
                        case "CatchUnhandled": CatchUnhandled = B(v); break;
                        case "CatchFirstChance": CatchFirstChance = B(v); break;
                        case "OnlyModdedFirstChance": OnlyModdedFirstChance = B(v); break;
                        case "WrapModMethods": WrapModMethods = B(v); break;
                        case "NetSkipTinyMethods": NetSkipTinyMethods = B(v); break;
                        case "NetTinyIlBytes": NetTinyIlBytes = I(v, NetTinyIlBytes); break;
                        case "GcPulseLog": GcPulseLog = B(v); break;
                        case "UnwindRepair": UnwindRepair = B(v); break;
                        case "SwallowModErrors": SwallowModErrors = B(v); break;
                        case "WrapCampaignHotspots": WrapCampaignHotspots = B(v); break;
                        case "ShowInGame": ShowInGame = B(v); break;
                        case "MaxReportsPerSession": MaxReportsPerSession = I(v, MaxReportsPerSession); break;
                        case "Stage8ProfileLog": Stage8ProfileLog = B(v); break;
                        case "KeepSessions": KeepSessions = I(v, KeepSessions); break;
                        case "RepeatKeyByMessage": RepeatKeyByMessage = B(v); break;
                        case "WrapModules": WrapModules = v; break;
                        case "LocalRecruits": LocalRecruits = B(v); break;
                        case "FabulaPacerEnabled": FabulaPacerEnabled = B(v); break;
                        case "FabulaPaceDays": FabulaPaceDays = I(v, FabulaPaceDays); break;
                        case "FabulaTimeScale": FabulaTimeScale = F(v, FabulaTimeScale); break;
                        case "FabulaHarrenhalResolve": FabulaHarrenhalResolve = B(v); break;
                        case "WarsFollowRenlyDeath": WarsFollowRenlyDeath = B(v); break;
                        case "NightKingCallEnabled": NightKingCallEnabled = B(v); break;
                        case "NightKingCallTarget": NightKingCallTarget = I(v, NightKingCallTarget); break;
                        case "NightKingCallKeep": NightKingCallKeep = I(v, NightKingCallKeep); break;
                        case "NightKingCallKeepNk": NightKingCallKeepNk = I(v, NightKingCallKeepNk); break;
                        case "NightKingCallFullness": NightKingCallFullness = F(v, NightKingCallFullness); break;
                        case "NightKingMarchEnabled": NightKingMarchEnabled = B(v); break;
                        case "NightKingMarchMin": NightKingMarchMin = I(v, NightKingMarchMin); break;
                        case "NightKingMarchOdds": NightKingMarchOdds = F(v, NightKingMarchOdds); break;
                        case "NightKingMarchRespectCooldown": NightKingMarchRespectCooldown = B(v); break;
                        case "NightKingMarchVerbose": NightKingMarchVerbose = B(v); break;
                        case "NightKingCalendarEnabled": NightKingCalendarEnabled = B(v); break;
                        case "NightKingSiegeFromDay": NightKingSiegeFromDay = I(v, NightKingSiegeFromDay); break;
                        case "NightKingRespectShackles": NightKingRespectShackles = B(v); break;
                        case "NightKingWallFromDay": NightKingWallFromDay = I(v, NightKingWallFromDay); break;
                        case "NightKingCallFromDay": NightKingCallFromDay = I(v, NightKingCallFromDay); break;
                        case "NightKingCalendarSiegeGate": NightKingCalendarSiegeGate = B(v); break;
                        case "OthersNoFreeGrowth": OthersNoFreeGrowth = B(v); break;
                        case "OthersStartDowryDays": OthersStartDowryDays = I(v, OthersStartDowryDays); break;
                        case "OthersNoBirthDowry": OthersNoBirthDowry = B(v); break;
                        case "OthersNoDailyWights": OthersNoDailyWights = B(v); break;
                        case "OthersNoMapVolunteers": OthersNoMapVolunteers = B(v); break;
                        case "StorylineWarNoReparations": StorylineWarNoReparations = B(v); break;
                        case "PovertyPeace": PovertyPeace = B(v); break;
                        case "PovertyPeaceProposals": PovertyPeaceProposals = B(v); break;
                        case "PovertyPeaceArrearsMeasure": PovertyPeaceArrearsMeasure = B(v); break;
                        case "RbSiegeAttritionOnlyStarving": RbSiegeAttritionOnlyStarving = B(v); break;
                        case "HarrenhalBkArmyPass": HarrenhalBkArmyPass = B(v); break;
                        case "HarrenhalWaitForRoose": HarrenhalWaitForRoose = B(v); break;
                        case "HarrenhalWaitHours": HarrenhalWaitHours = I(v, HarrenhalWaitHours); break;
                        case "HarrenhalReleaseCommander": HarrenhalReleaseCommander = B(v); break;
                        case "HarrenhalOldSaveFix": HarrenhalOldSaveFix = B(v); break;
                        case "WallReleaseCommander": WallReleaseCommander = B(v); break;
                        case "WallOldSaveFix": WallOldSaveFix = B(v); break;
                        case "BkBattleRewardPerks": BkBattleRewardPerks = B(v); break;
                        case "BkRebelKingdoms": BkRebelKingdoms = B(v); break;
                        case "QuietBkEducation": QuietBkEducation = B(v); break;
                        case "MarriageFast": MarriageFast = B(v); break;
                        case "MarriageFastShadow": MarriageFastShadow = B(v); break;
                        case "MarriageOnlyViableCandidates": MarriageOnlyViableCandidates = B(v); break;
                        case "MarriageChanceScale": MarriageChanceScale = F(v, MarriageChanceScale); break;   // zakres pilnuje MarriageFast.OnSession (tu log jeszcze nie jest otwarty)
                        case "MarriageTargetPerYear": MarriageTargetPerYear = I(v, MarriageTargetPerYear); break;   // zakres pilnuje MarriageFast.OnSession
                        case "MarriageOffersPerYear": MarriageOffersPerYear = B(v); break;
                        case "UniqueCompanionsStayDead": UniqueCompanionsStayDead = B(v); break;
                        case "UniqueCompanionsMove": UniqueCompanionsMove = B(v); break;
                        case "UniqueCompanionsDuplicateGuard": UniqueCompanionsDuplicateGuard = B(v); break;
                        case "UniqueCompanionsChildren": UniqueCompanionsChildren = B(v); break;
                        case "UniqueCompanionsLog": UniqueCompanionsLog = B(v); break;
                        case "BkTitlesUseRotFile": BkTitlesUseRotFile = B(v); break;
                        case "BkTitlesRot818": BkTitlesRot818 = B(v); break;
                        case "BkTitlesVillageFix": BkTitlesVillageFix = B(v); break;
                        case "NotablesKeepSettlementCulture": NotablesKeepSettlementCulture = B(v); break;
                        case "LocalLeviesPreachersOnly": LocalLeviesPreachersOnly = B(v); break;
                        case "CultureTemplateRepair": CultureTemplateRepair = B(v); break;
                        case "StopBkrotProsperityReset": StopBkrotProsperityReset = B(v); break;
                        case "LorathFaithFix": LorathFaithFix = B(v); break;
                        case "BkrotFixLegitimacy": BkrotFixLegitimacy = B(v); break;
                        case "BkrotFixInfluence": BkrotFixInfluence = B(v); break;
                        case "BkrotFixArmyCost": BkrotFixArmyCost = B(v); break;
                        case "BkrotFixCulture": BkrotFixCulture = B(v); break;
                        case "BkrotCultureBlessingsOwnerOnly": BkrotCultureBlessingsOwnerOnly = B(v); break;
                        case "BkrotFixSpouseScore": BkrotFixSpouseScore = B(v); break;
                        case "BkrotFixCaravanIncome": BkrotFixCaravanIncome = B(v); break;
                        case "BkBattlePerksFix": BkBattlePerksFix = B(v); break;
                        case "RotStoryArmyGuard": RotStoryArmyGuard = B(v); break;
                        case "BkPietyBarOnce": BkPietyBarOnce = B(v); break;
                        case "StoryThroneGuard": StoryThroneGuard = B(v); break;
                        case "MarriageLazyDraw": MarriageLazyDraw = B(v); break;
                        case "EconomyAuditWeekly": EconomyAuditWeekly = B(v); break;
                        case "ScribeKeepOpen": ScribeKeepOpen = B(v); break;
                        case "RotEventFx": RotEventFx = B(v); break;
                        case "RotEventDeathNow": RotEventDeathNow = B(v); break;
                        case "RotEventHeirKeepsTitles": RotEventHeirKeepsTitles = B(v); break;
                        case "RotEventRulerInKingdom": RotEventRulerInKingdom = B(v); break;
                        case "CanonAlliances": CanonAlliances = B(v); break;
                        case "CanonAlliancesBreakOnLoad": CanonAlliancesBreakOnLoad = B(v); break;
                        case "CanonReachNorthWar": CanonReachNorthWar = B(v); break;
                        case "PovertyPeaceSkipOneOff": PovertyPeaceSkipOneOff = B(v); break;
                        case "RotDragonShipsOnLand": RotDragonShipsOnLand = B(v); break;
                        case "PeaceSkipForbiddenProposal": PeaceSkipForbiddenProposal = B(v); break;
                        case "SaiStrengthCache": SaiStrengthCache = B(v); break;
                        case "BannerArmourGuard617e": BannerArmourGuard617e = B(v); break;
                    }
                }
            }
            catch { }
        }

        private static bool B(string v) { return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase); }
        private static int I(string v, int d) { int r; return int.TryParse(v, out r) ? r : d; }
        private static float F(string v, float d)
        {
            float r;
            return float.TryParse(v, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out r) ? r : d;
        }
    }
}
