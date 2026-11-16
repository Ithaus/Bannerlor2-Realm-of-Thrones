# PROJEKT 594-598: krol i wodz nie jezdza sami (bitwa, mapa, wojna)

Zgloszenie Jeffa 16.11 wieczorem (cytat w zadaniu workflow): w bitwie wodz konny ma obstawe konnicy, pieszy - gwardie piesza, ktora za nim idzie; na mapie krol i glowy rodow nie jezdza sami po ziemi wroga, zbieraja armie; jesli juz jada sami i widza wroga - wzywaja najblizszych choraszych; schwytanie krola konczy wojne (zmeczenie 100, srogie warunki).

Baza: galaz noc/scal-perki, HEAD c942a656 (590-593 czekaja na wgranie 273). Kazda paczka = osobny commit, osobny klucz MCM (Settings.cs + McmSettings.cs recznie, NIE gen_mcm.py), wpis CHANGELOG na gorze (Problem z dowodem / Przyczyna / Zmiana / Ryzyko / Status). Komentarze PL bez diakrytykow, napisy w grze po angielsku. Bez wgrywania i bez uruchamiania gry (Jeff gra).

## Dlaczego 335 nie domyka tematu (skrot audytow)

Bitwa (HeroCaution.Guard335.cs = G335):
- P1 RBM wylacza gwardie gry (`RBMAI/CanTeamHaveGeneralsFormationPatch.cs:10-13`) i co przeliczenie taktyki rozdziela ludzi do 4 szykow (`Tactics.cs:482-516`) - gwardia musi byc NASZYMI pozycjami skryptowymi, nie szykiem gry.
- P2 straz 335 powstaje dopiero przy zagrozeniu (wrog 10 m / jezdziec 20 m, `G335:60,282`) i biegnie do 80 m - spoznia sie (log 16-31-45, 17:51:02: 6 wezwanych, 0 dotarlo, wodz nieprzytomny).
- P3/P4 regula a) i b) zostawia wodza bez kontroli, gdy jest "w obrysie" szyku (`G335:512-538`); w szarzy obrys rosnie, wodz na lepszym koniu / z lepsza atletyka wyprzedza swoich (log 19-17-31, 20:44:21: wodz z eskorta sam 17.5 s).
- P5 regula c) stawia wodza 3 m za szykiem, ale nikogo przy nim (log 16-31-45, 18:27:31).
- P6 glowa rodu / krol / nastepca bez dowodzenia nie ma stanowiska ani gwardii (`G335:368-375`).
- P7 pomiar "samotnosci" (ktokolwiek swoj w 30 m, tylko dowodca) zaniza wynik do 0-7%.
- P8 ranny wodz odchodzi bez strazy (`HeroCaution.cs:476-491` bez Summon).
- P9 bohaterowie AI w druzynie Jeffa jako wodza - rola 0 (`G335:161`).

Mapa (LordEscort*.cs):
- Gra sama wysyla samotnych lordow za granice: najazd, samotne oblezenie, patrol wokol wrogich miast (`AiMilitaryBehavior.cs:158-176, 522-541`, `AiPatrollingBehavior.cs:165-179`), poscig bez patrzenia na ziemie.
- 223 dziala tylko na "slabego" (< 0.6) i nawet wtedy zostawia odsiecz osady krolestwa (`keepKin`, `LordEscort.cs:453-457, 604-609`) - Robb z 17 ludzmi 11 dob jechal na Maidenpool / The Rills.
- 335 (mapa) reaguje za pozno (para w 18 jedn., obroncy w 22.5 jedn. / 2 h - 4946 odczytow "bez obroncow"), porzuca pare "lacznie slabsza", a krol bywa OBRONCA zwyklej pani (Robb za Lanna Ryger przeciw Jeffowi, Blackfish za Katrina - pojmany).
- Rozpad armii (Robb, 5700 ludzi, glod) zostawia krola samego w glebi wroga; nic go nie odprowadza.

Wojna: pojmanie krola daje dzis ok. 0.1-0.4 pkt zmeczenia Diplomacy (WarExhaustionPerImprisonment 0.23), okup 178 uwalnia w 1-12 dob, K2 330 wymaga 21 dob niewoli i sily < 0.67 - przy obecnej sile nie ruszy nigdy.

## Pelna macierz (co dodaje ponad slowa Jeffa)

Dodane ponad zgloszenie: ochrona takze nastepcy i glow rodow (nie tylko krola); gwardia dobierana w czasie bitwy (ubywa w walce); zasady faz szarza / poscig / odwrot / ranny; wodz armii NIE szarzuje w ogole; krol nie zostaje "obronca" cudzej pary; eskorta krola po rozpadzie armii; zakaz najazdu / samotnego oblezenia / patrolu wrogich miast dla waznych; wezwanie konczy sie armia, gdy mozna ja zalozyc; schwytanie nastepcy / glowy rodu / czlonka rodu panujacego tez meczy wojne; ucieczka krola przed wykonaniem warunkow cofa polowe skoku.

Bitwa (wodz armii / kapitan / glowa rodu / krol / nastepca):

| kto \ faza | przed kontaktem | szarza | poscig | odwrot | zagrozenie | ranny |
|---|---|---|---|---|---|---|
| konny z gwardia konna | wodz armii, krol, nastepca: stanowisko za glownym szykiem, gwardia w polkolu 4-8 m; kapitan / glowa rodu: tyl wlasnej jazdy, gwardia wokol | wodz armii / krol / nastepca: nie szarzuje, zostaje za linia z gwardia; kapitan / glowa rodu: druga linia, smycz do srodka gwardii | nie dalej niz wlasna linia | odchodzi z gwardia pierwszy | gwardia juz jest + dowolanie 335 | gwardia eskortuje na tyl do konca |
| konny bez gwardii konnej (< 3 jezdzcow do gwardii) | przy piechocie, gwardia piesza wokol | stoi przy piechocie | stoi | z piechota | do srodka pieszego szyku + dowolanie | na tyl z gwardia piesza |
| pieszy z gwardia piesza | ostatnie szeregi (149), gwardia przed nim i po bokach | druga linia, 3-6 m za srodkiem gwardii | nie goni | z gwardia | gwardia zamyka krag + dowolanie | na tyl z gwardia |
| pieszy bez gwardii (< 3 kandydatow) | 3 m za najwiekszym pieszym szykiem | zostaje za linia | zostaje | odchodzi | 335 jak dzis | 149 + straz ze zwolania |
| ostatni szyk druzyny | walczy jak gra, gwardia przy nim | - | - | - | - | - |

Mapa (R1 wladca / nastepca, R2 glowa rodu z lennem, glowa rodu R3; reszta = "zagony", bez zakazu):

| stan | ziemia wlasna | pogranicze | ziemia wroga |
|---|---|---|---|
| wodz armii / czlonek armii | swobodnie (334e sila lokalna) | swobodnie | swobodnie |
| sam, bez zagrozenia | swobodnie; bez najazdu i samotnego oblezenia za granica | patrol tylko wokol wlasnych twierdz; bez najazdu i samotnego oblezenia; odsiecz tylko osady wlasnego rodu | ZAKAZ: zebrac armie / dolaczyc do armii, inaczej do najblizszej wlasnej twierdzy |
| sam, widzi silniejszego (sila lokalna wroga >= wlasna / 1.3) | wezwanie choraszych (597), jazda do nich / twierdzy | to samo | to samo, cel "do domu" pierwszy |
| sam, goniony | 335 + wezwanie | to samo | to samo |
| slaby (< 0.6) / ranny | 223/408, bez odsieczy cudzej osady | to samo | powrot z eskorta |
| oblezenie / w osadzie / bitwa | gra | gra | gra |

Wyjatki od zakazu: powrot do domu / twierdzy, ucieczka, pakt 384, partie prologu (`Prologue.Scripted`), StoryGuard, morze, regent 222 prowadzacy armie, glod (zakupy w najblizszym miescie neutralnym / wlasnym).

Wojna (schwytanie przez krolestwo w wojnie; NIE bandyci, NIE scena prologu `Prologue.HeldByScene`/`NedHeld`, NIE Nocna Straz / Wolni Ludzie / Inni; gracz-wladca strony = tylko linia logu):

| kto | para | skutek |
|---|---|---|
| wladca Polnocy u korony (F0/F3) | Polnoc-korona | K2k: 3 doby niewoli bez warunku sily -> kapitulacja 330 (cesja, danina 84 d, faza Z); zmeczenie Polnocy 100; Robb wraca przez PeaceHold |
| wladca Polnocy, faza F2 | Polnoc-korona | kapitulacja odlozona (jak dzis), zmeczenie 100 |
| wladca korony u Polnocy | Polnoc-korona | zmeczenie korony 100; rozejm 42 d na warunkach zwyciezcy (okup 178 + danina + zwrot twierdz ziem Polnocy); korona NIE kapituluje, bez stalego pokoju (sekcja H) |
| Bran / Jon na tronie korony | Polnoc-korona | staly pokoj wg H, bez zmian |
| krol, inna para | inne | zmeczenie 100 -> Diplomacy narzuca pokoj pokonanego; pary wymuszane przez ROT: tylko podwojny okup + log |
| nastepca | wszystkie | +30 |
| glowa rodu | wszystkie | +(3 + 2 x poziom rodu, max 6) = 5..15 |
| czlonek rodu panujacego | wszystkie | +10 |
| ten sam jeniec ponownie w 84 d | wszystkie | polowa przyrostu |
| ucieczka / uwolnienie przed warunkami | - | brak kapitulacji / rozejmu, polowa skoku wraca |

## Paczki (kolejnosc: to, co Jeff widzi najczesciej)

### 594 - Gwardia przyboczna w bitwie (stala obstawa wodza)
Klucz MCM `CommanderBodyguard594` (bool, domyslnie true; grupa "Commanders Keep Command Post"). Napis: "Commander Bodyguard - every AI commander, king, heir and clan leader keeps a personal guard of his own kind (riders for a mounted lord, foot for a foot lord) at his side for the whole battle."
- Nowy plik `Armoury/src/HeroCaution.Bodyguard594.cs` (partial HeroCaution), wywolywany z tego samego passu co 149/335, po `PostPass`.
- Przydzial w pierwszym passie po rozstawieniu (nie latka na Agent, nie OnSubModuleLoad): kandydaci tego samego rodzaju (konny/pieszy) z wlasnego szyku, potem z wlasnej druzyny (Origin party); bez bohaterow, choraszych, szykow gracza (`HasPlayerControlledTroop`, `HorsePursuit.PlayerForm`). Liczba = clamp(kandydaci/10, 3, 20), wodz armii / krol x1.5 (max 20). Najmocniejsi (poziom, potem zdrowie). Konny bez >= 3 jezdzcow -> gwardia piesza (jak macierz).
- Struktura `BodyGuard { Agent A; Man Of; int Slot; }` w tablicy wielokrotnego uzytku (bez alokacji w petli), `GuardSet` z 335 reuzyty.
- Ruch: `SetScriptedPosition` (bez flagi NeverAttack - gwardia sie broni) = pozycja wodza + przesuniecie slotu: konni klin/polkole za i po bokach 4-8 m; piesi 2-3 m przed wodzem od strony wroga (kierunek z `MedianTargetFormationPosition`) i po bokach. Odswiezanie co 0.25 s tylko gdy wodz przesunal sie >= 2 m (wzorem `GuardsStep`, `G335:667`). Rozdzielanie szykow przez RBM (`Tactics.cs:482-516`) nie przeszkadza - pozycja skryptowa jest niezalezna od szyku.
- Dobor co 10 s: polegli / uciekajacy zastepowani z szyku.
- Jeden wlasciciel czlowieka: `HeroCaution.IsBodyguardAnyThread(Agent)` z migawki (zbior indeksow kopiowany w watku glownym, wzorem `HuntAnyThread`); 148, 204, 333, 441, 447, 359 pomijaja strazników przy wyborze ludzi. Koniec zagrozenia 335 (`G335:679`) zwalnia tylko dowolanych, nie gwardie 594.
- Koniec: smierc / ucieczka wodza -> gwardia zwolniona (ClearScriptedPosition), wraca do szyku.
- Ranny (P8): w `HeroCaution.cs:481-485` przy przejsciu w tryb rannego `Summon` (dowolanie) gdy gwardia < 3 w 12 m.
- Pomiar (P7): co 0.5 s dla kazdego chronionego: "z gwardia" = >= 3 strazników w 12 m. Linia raz na bitwe:
  `Gwardia (594): chronieni N (wodz a / kapitan b / glowa rodu c / krol-nastepca d), gwardia start S koniec E, czas samotnosci X% (cel < 5%), dotarla przed kontaktem K/N, polegli z gwardia P, nieprzytomni bez gwardii U`
  oraz per bohater w trybie szczegolowym: `594 <heroId> rola=.. konny=.. gwardia=s/e sam=..s los=..`.
- Wydajnosc: <= 20 x kilku bohaterow na strone, krok co 0.25 s, bez LINQ i alokacji w petli; wyjatki per bohater licza potkniecia (3 -> wylaczenie dla tego bohatera).
- Test: autotest CrashScribe z `CommanderHuntInAutotest` (lowca 335) + -LordBattles: linia 594 obecna, czas samotnosci < 5%, dotarla przed kontaktem >= 80%, brak wyjatkow; regresja: linia 335 nie gorsza.

### 595 - Smycz wodza: nie wyprzedza gwardii; krol / nastepca / glowa rodu chronieni bez dowodzenia
Klucz MCM `CommanderLeash595` (bool, domyslnie true) i `CommanderLeashPlayerAllies595` (bool, domyslnie true). Napis: "Commander Leash - an AI commander never rides ahead of his guard; army leaders, kings and heirs stay behind the charge; kings, heirs and clan leaders are guarded even when they lead no troops."
- `G335:368` (RoleCmd -> PostPass): rola 1 (glowa rodu / wladca / nastepca) tez przechodzi `PostPass` + gwardie 594 (dzis wraca do drogi 149).
- Reguly a) i b) (`G335:512-538`): zamiast "w obrysie = bez kontroli" - jesli przy wodzu < 3 strazników 594 w 12 m, pozycja skryptowa wodza = srodek gwardii (smycz). Wodz armii (`t.GeneralAgent`), krol i nastepca: zawsze stanowisko c) za glownym szykiem z gwardia, takze gdy maja eskorte konna (nie szarzuja).
- Kapitan / glowa rodu w szarzy: cel = srodek gwardii 3-6 m za jej czolem (pieszy) / druga linia jazdy (konny); poscig: smycz do linii wlasnego szyku (nie dalej niz mediana szyku + 10 m w strone wroga).
- Odwrot na rozkaz (szyk w odwrocie): wodz z gwardia odchodzi pierwszy (pozycja tylna jak 149).
- P9: bohaterowie AI w druzynie gracza-wodza, ktorych szyk prowadzi AI (nie `HasPlayerControlledTroop`), dostaja role 2/1 (pod-klucz `CommanderLeashPlayerAllies595`).
- Wyjatek: ostatni szyk druzyny / brak innych szykow -> zachowanie gry (walczy z gwardia).
- Linia logu (dopisek do linii 594): `smycz 595: wyprzedzil gwardie W razy, sredni dystans przed gwardia D m, wodz armii w pierwszej linii F razy (cel 0), chronieni bez dowodzenia R`.
- Test: jak 594 + wodz armii bez kontaktu wrecz przed gwardia (F = 0); bitwy nie dluzsze o > 15%.

### 596 - Mapa: wazni lordowie nie jezdza sami po ziemi wroga (+ eskorta po rozpadzie armii)
Klucze MCM `NoLoneLordsInEnemyLand596` i `EscortAfterArmyDispersed596` (bool, domyslnie true). Napis: "Kings and Clan Leaders Never Ride Alone - a ruler, heir or clan leader without an army stays out of enemy land: he gathers or joins an army, or rides home."
- Nowy plik `Armoury/src/LordEscort.LoneLord596.cs`. Ziemia: wlasciciel najblizszej twierdzy (miasto/zamek) - tablica per osada liczona raz na dobe i przy zmianie wlasciciela (`OnSettlementOwnerChanged`); pogranicze = najblizsza twierdza swoja/sojusznicza, ale wroga blizej niz `Campaign.GetAverageDistanceBetweenClosestTwoTownsWithNavigationType`. Sam = poza armia (albo wodz armii bez doczepionych) i sojusznicze partie lordow w 22.5 jedn. daja < 1.3 sily lokalnej wroga (migawka 591, prog 530 `AiAttackEdgePercent`). Migawka waznych (R1, R2, glowa rodu R3; `RankOf`, `LordEscort.cs:200`, ~100 osob) w watku glownym co godzine; watki AI tylko czytaja.
- Postfiks `Priority.Last` na `AiHourlyTick` (po 223, 334, 590-592): dla waznego samego na pograniczu / ziemi wroga ocena -1 dla: RaidSettlement, BesiegeSettlement bez WillGatherArmy, PatrolAroundPoint wokol twierdzy nie-wlasnej frakcji, DefendSettlement osady innego rodu na ziemi wroga (albo gdy slaby). Zostaje: WillGatherArmy (wynik x1.5), dolaczenie do armii (krok 1 223), obrona wlasnych osad. Gdy nic nie zostaje -> cel do najblizszej wlasnej twierdzy (jak 223).
- `GetBestInitiativeBehavior`: wazny sam nie sciga celu na ziemi wroga, chyba ze przewaga >= 1.3.
- 223: zdjac `keepKin` dla R1-R3 przy wypelnieniu < 0.6 (`LordEscort.cs:453-457, 604-609`).
- 334: weto BK (`WarFront334.Theatre.cs:356-392`) dla waznego samego nie daje dalekiego celu na ziemi wroga - zastepczy cel = wlasna twierdza / zebranie armii.
- 222 (`RescueHunt.cs:73`): lowcy bez R1 i nastepcow.
- Eskorta po rozpadzie: `CampaignEvents.ArmyDispersed` - gdy wodzem byl wazny lord na pograniczu / ziemi wroga, najblizsi (jego rod, dla krola - lordowie krolestwa) w dobie drogi dostaja EscortParty na niego, az suma >= 1.3 sily wroga w zasiegu wzroku; koniec: wlasna ziemia / twierdza albo `AiArmsWaitMaxDays`. Wyjatki jak w macierzy.
- Linia doby: `596 sami wazni: pogranicze A (R1 a1) / ziemia wroga B (R1 b1) | zadania: najazd r, oblezenie s, patrol p, odsiecz d, poscig c | zablokowane Z, do domu H, armia zebrana G | eskorta po rozpadzie E (dojechali e)`. Etykieta "sam silny" w `LordEscort.Probe.cs:85` -> "poza 223 (wypelnienie x.xx)".
- Test: autotest 120 dob: "ziemia wroga B" spada >= 80% wzgledem przebiegu bez klucza; liczba zdobytych twierdz nie spada > 15% (armie dalej ida); pojmania glow rodow przez krolestwa nie rosna.

### 597 - Wezwanie choraszych + poprawki ochrony na mapie (335)
Klucz MCM `BannermenCallToLord597` (bool, domyslnie true). Napis: "Bannermen Rally to Their Lord - a king or clan leader who meets a stronger enemy alone summons his nearest bannermen to guard him."
- Nowy plik `Armoury/src/LordEscort.Call597.cs`. Wyzwalacz (watek glowny, co godzine z migawki 591): wazny sam widzi wroga w `SeeingRange`, sila lokalna wroga (z sojusznikami w 2R) >= wlasna / 1.3 i wrog moze go dogonic (predkosc). Gracz liczy sie jak kazdy wrog.
- Kogo: krol - lordowie krolestwa; nastepca i glowa rodu - wlasny rod (R2 dodatkowo lordowie krolestwa, gdy rod nie wystarcza). Zasieg doba drogi (`CivilWorksFrontRange` 60), najblizsi pierwsi, az suma z wolajacym >= 1.3 sily napastnika. Pierwszenstwo nad zadaniami wezwanego poza: bitwa, oboz oblezniczy, obrona wlasnej oblezonej osady; czlonek armii -> wolany wodz armii (cala armia).
- Wezwani: EscortParty na wolajacego (zbieraja sie przy nim, nie wpadaja pojedynczo). Wolajacy jedzie do najblizszego wezwanego albo twierdzy, kierunek omijajacy wroga (kat > 60 st, jak `LordEscort.Guard335.cs:393`). Grupa >= 1.3 sily wroga -> wolno atakowac razem. Gdy `CanLordCreateArmy` = tak -> armia z wezwanych.
- Koniec: wrog poza wzrokiem 6 h, wolajacy w twierdzy albo powstala armia; max 3 doby.
- Poprawki 335 (mapa, pod tym samym kluczem): R1 i nastepca nigdy obronca cudzej pary (`Protectable`, `:304`); R2 obronca tylko wlasnego rodu albo gdy grupa bez niego >= 1.3; napastnik = gracz -> margines 1.3 zamiast 1.0 (`:288`, `:361`); para waznego "lacznie slabsza" nie odpada - przechodzi do wezwania 597.
- Linia doby: `597 wezwania: W (krol k, glowa rodu g) | wezwanych n, dojechalo d, sr. czas dojazdu h | koniec: armia a / twierdza t / wrog odszedl o / pojmany przed dojazdem p | krol obronca cudzej pary 0 (zablokowane b)`.
- Test: 120 dob; pojmania R1-R2 przez krolestwa mniej niz bez klucza; p / W < 20%; koszt 597 < 2 ms na godzine gry przy ~100 waznych (ArmouryProfiler).

### 598 - Krol w niewoli konczy wojne (zgodnie z 330 sekcja H)
Klucz MCM `CaptiveKingEndsWar598` (bool, domyslnie true; grupa "Pokoj kanonu (264)", `Settings.cs:5569-5577`, `McmSettings.cs:12214-12246`, kopiowanie `:17101-17109`). Wylaczony = jak dzis.
- Nowy plik `Armoury/src/CaptiveKing598.cs`; `HeroPrisonerTaken` / `HeroPrisonerReleased` rejestrowane PO `Ransom178.RegisterEvents` (`ArmouryBehavior.cs:2085`).
- Warunki i wyjatki: porywacz z krolestwa w wojnie z krolestwem jenca; nie bandyci, nie `Prologue.HeldByScene`/`NedHeld` (jak `RescueHunt.cs:422`), nie Nocna Straz / Wolni Ludzie / Inni; gracz-wladca strony -> tylko linia logu.
- Skok zmeczenia: odbiciem `WarExhaustionManager.AddDivineWarExhaustion(Kingdom, Kingdom, int)` (`:703`, ustawia wartosc -> podajemy obecna + przyrost); Instance jak `WarTruce.cs:194-195`. Wartosci z macierzy.
- Polnoc: nowy prog K2k w `WarTruce.Surrender.cs:43-58` (`DueKind`, `SurrenderSide`) i `:145-157` (`StepCounters`): wladca Polnocy u korony 3 doby -> kapitulacja 330 (cesja `BookHoldings.TransferFor` jak `:310`, danina 84 d, faza Z). F2 - odlozone (liczniki zerowane `WarTruce.cs:819-826` jak dzis). Nowy licznik w zapisie `arm_k330`.
- Korona: nowe `WarTruce.KingRansomTruce` -> `StartTruce` (`WarTruce.cs:403`) z pominieciem tylko bramy 84 dob i karencji 7 d (`Gate`, `:244-255`), nie w F2; 42 doby; okup ceny `Ransom178.cs:166` ze skarbca (gotowka albo dlug ratami 96), danina przez rozejm, zwrot twierdz ziem Polnocy (lustro cesji). Bez kapitulacji, bez stalego pokoju; Bran/Jon - H bez zmian.
- Inne pary: zmeczenie 100, pokoj pokonanego robi Diplomacy (`ConsiderPeaceActions`); pary wymuszane przez ROT (`CanonPeaceLock`) -> bez skoku, tylko podwojny okup + log.
- Okup czeka: `Ransom178.cs:641` dopisac `|| CaptiveKing598.HoldRansom(__0)` (max 7 dob, az warunki wejda).
- Ucieczka / uwolnienie przed warunkami: brak kapitulacji / rozejmu, polowa skoku wraca.
- Napisy (EN): "{KING} has been taken captive by {CAPTOR}. {KINGDOM} is broken by the loss of its king." / "With {KING} in chains, {KINGDOM} yields to {WINNER}." / korona: "With {KING} in chains, {KINGDOM} buys a truce of 42 days and pays a king's ransom." / "{KING} has escaped captivity - {KINGDOM} fights on."
- Linia logu: `598 jeniec <hero> (krol|nastepca|glowa rodu|rod panujacy) <krolestwo> u <porywacz>: zmeczenie a->b, skutek=K2k za 3 d|rozejm 42 d okup X|pokoj Diplomacy|tylko log (powod)`; linia 330 rozszerzona o `K2k k/3`.
- Ryzyka: Krwawe Gody (`RedWeddingEvent.cs:262` wymaga zywego Robba i istniejacej Polnocy - spelnione; ROT uwalnia Robba w wydarzeniu `:181`); rozrusznik fabuly CrashScribe (`Fabula.cs:401-414`) - rozejm ta sama droga co 330; wpis "Divine" w rozbiciu Diplomacy - akceptowane.
- Test: `WarTruce.Test.cs` - czyste funkcje (`DueKind` z K2k, `SurrenderSide`, korona nigdy 1); autotest 220 dob: brak kapitulacji z prologu (Ned), linia 598 przy kazdym pojmaniu krola, rozejmow 330 nie wiecej niz x1.5 przebiegu bazowego.

## Kolejnosc commitow i kolizje
594 -> 595 (zalezy od gwardii 594) -> 596 -> 597 (uzywa definicji waznego / samego / ziemi z 596) -> 598 (niezalezna). Kazdy commit buduje sie z kodem wyjscia 0 (`dotnet build Armoury.csproj -c Release -v q --nologo -p:GameLibs=C:/Users/GAME/Bannerlor2-Realm-of-Thrones/libs`). Wgranie dopiero w osobnym kroku po autotestach i gdy Jeff nie gra.
