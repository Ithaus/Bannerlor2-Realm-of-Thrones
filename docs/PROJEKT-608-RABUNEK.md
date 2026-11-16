# PROJEKT 608-611: rabunek wsi, Zelazni, furaz oblegajacych (16.11 noc)

Zgloszenie Jeffa (16.11): "tak zbadaj i napraw, i napraw - czy lupienie wsi naprawde zabiera wiekszosc produktow wsi i kasy, bo wydaje mi sie
ze wies zachowuje wiekszosc kasy i zasobow; plus pamietaj, ze jak jest oblezenie, to wojsko rabuje okoliczne wsie w celu zdobycia jedzenia".
Galaz noc/608-rabunek od af7adb0d (wgrane 275). Podstawa: trzy audyty (zelazni, lup, oblezenie) - tylko odczyt, logi 16.11.

## Odpowiedz na pytanie (liczby z logow 16.11)

Jeff ma racje: rabunek zabiera wsi ok. 1-2% zlota i towaru i ok. 2% spichlerza okregu (reszta 98%).
- Rabunek gracza Brass Bell (19-17-31, 20:37): kiesa wsi 15 882, wziete 323 (2.0%); okreg 82 osady, spalona 1; towar 19 szt.;
  zjedzone 1 980 racji, spalone 111 625 (ok. 2% z ok. 5.6 mln).
- Zelazni (WW1, dzien 109410): z kiesy 2 945 zl, z czego 2 913 to zelazna cena (50%); zwykly udzial = 32 zl (ok. 0.5%).
- Skrytki 362 (Roguery): 3 sesje 8 890 zl, sredni udzial 33% - jedyna droga, ktora zwykly lord bierze duzo zlota (tylko zlota).
- Jedzenie: napastnik dostaje tylko to, co zjadl w trakcie (DistrictRaid.Eat, `need = -FoodChange x days`); nic do taboru.
  Swiat w dobie: zjedzone 2 260 racji, spalone 19 326 przy 21.7 mld racji w spichlerzach.
- Furaz obozu (471b-3) bierze tylko zboze ze spichlerzy wsi okregu oblezonej osady; The Rills: 1 wies, 26-52 szt./dobe, 3-5 z 15 druzyn;
  jedzenie obozu 15.9 -> 9.8 doby w 13 dob. Furaz armii w polu (3.10): chcialy 33 szt., dostaly 3.

Przyczyny w kodzie:
1. Wies = okreg wielu osad (82-290). Krok pali `M = max(1, floor(ludzie/RaidDetachmentMen 200))` osad (DistrictRaid.Plan :461-489),
   udzial lupu `s0 = trafieni / ludzie w domu` (Loot :685) - ok. 1/82 do 1/290.
2. AI robi jeden krok i konczy (u AI krok = sesja, :430-440); gracz moze "Raid the next settlement" (NextStep :574) - AI nie. Lamie zasade
   "te same reguly dla AI i gracza".
3. Jedzenie ze spichlerza tylko zjadane (Eat :631-660), reszta trafionej czesci plonie (Devastation -> Famine.Burn).
4. Magazyn rynkowy wsi (Settlement.ItemRoster) prawie pusty; prawdziwe zapasy to spichlerz (Famine._barns), stada (VillageHerds) i kiesa.
5. Gra bez moda: rabunek AI przy < 8 dob jedzenia ma ocene 0 (AiMilitaryBehavior.GetFoodScoreForActionType :179-202) - glodny nie rabuje,
   tylko plynie/jedzie kupic. Sredniowiecze: odwrotnie - glod pcha do furazu.

Historia (chevauchee 1339/1346/1355, najazdy pogranicza, furaz pod oblezeniem): w zasiegu rabujacych ginelo wiekszosc ruchomego dobra -
do rabujacego szlo tyle, ile uniosl albo popedzil (zboze na wozach, bydlo, pieniadze, kosztownosci); czego nie uniosl - palil; chlopi
ratowali czesc ucieczka i skrytkami. Pod oblezeniem furazerzy ogolacali okolice w promieniu dnia marszu, potem siegali dalej albo glodowali.

## Zasada wspolna (obieg)

Nic z niczego, nic nie znika bez ksiegi: zloto kiesa wsi -> wodz (SmallGold.PayRaidLoot, platnik E5/A7); towar magazyn wsi -> tabor
(GoodsLedger.FRaid), nadwyzka "spalone w rabunku"; zboze spichlerz -> tabor (Famine.Take, 20 racji/szt.), reszta trafionej czesci
Famine.Burn; stado VillageHerds.OnRaid. Bilanse v2 (_dBal1, _dBal3, WW1 bilans) musza zostac 0. AI i gracz - ten sam rachunek, rozni sie
tylko to, kto wydaje rozkaz. Kazda zmiana pod kluczem MCM (Settings.cs + McmSettings.cs recznie, CRLF); klucz off = zachowanie jak 275.
Watki AI (mysl) tylko odczyt migawek z watku glownego. Zapis zgodny wstecz (nowe pola na koncu wpisu r:, brak = 0).

---

## 608 Zelazni: glod -> rabunek, cele wzdluz wybrzeza, licznik portu, utkniecie (tag 608-zelazni)

Pliki: `WarFront334.Iron.cs` (IronOptions :94-110, IronPort :165-225, NearestPort), `ReaverLaw.cs` (FoodDays, LootEstimate, RaiderAtSea),
nowy `RaidHunger608.cs` (mysl AI, wspolna z 609/610), `Settings.cs`, `McmSettings.cs`, `ArmouryBehavior.cs` (rejestracja mysli i linii doby).

A. Glod wybiera rabunek (klucz `RaidWhenHungry`, wszystkie lordy AI w wojnie, Zelazni i Wolni Ludzie z flota):
- Postfiks mysli (ten sam punkt co IronPort, po grze): partia AI, nie w armii albo wodz armii, bez MapEvent/SiegeEvent, `FoodDays < NeededFoodsInDaysThresholdForRaid` (model gry, 8).
- Kandydat: najblizsza wroga wies w stanie Normal z `Famine.FoodOf >= potrzeba do progu` (ludzie/20 x prog x 20 racji), nie wypalona
  (DistrictRaid.BurnedOutNow false), nie oplacona okupem jej frakcji (VillageBook.RoomFor), droga AiHelper.GetBestNavigationType... (lad/morze).
- Warunek przewagi z 334e: sila lokalna wroga w zasiegu wzroku wsi < sila partii x (1/1.15) (ten sam prog co odsiecz 592) - AI walczy o zycie.
- Wybor: rabunek, gdy odleglosc do wsi <= odleglosc do portu Z1 x 1.0 (blizsza albo rowna) albo pan nie ma zlota na rynek (lead.Gold <= FamilyFloor);
  ocena jak Z1: `CanonWarBalance.Edge x max(best, FloorBase)`. Wtedy Z1 (port) nie dodaje oceny tej godziny.
- 609 daje partii zboze do taboru - po rabunku FoodDays > prog, petla rabunek -> glod -> port znika.
- Log dobowy: `Glod -> rabunek (608): dzien D | glodnych X, rabunek Y, port Z, bez wyjscia W | mediana dni jedzenia przed/po rabunku`.

B. Cele wzdluz wybrzeza (klucz `IronCoastTargets`): gdy najblizsze wsie Polnocy "(zlupiona)" (sito stan wsi), Zelazni dostaja oferte
RaidSettlement na wsie Normal dalej, osiagalne morzem (NavigationType Naval, dystans <= zasieg doby safe-sail x 2 z modelu statku),
najpierw z najwiekszym szacunkiem lupu (ReaverLaw.LootEstimate). Ocena = ocena gry dla najlepszej wsi Normal z mnoznikiem odleglosci gry.
Sprawdzic w logu, czy czujnosc 17 dob (RaidAlertMaxDays) zatyka wybrzeze: linia `Zelazni - cele (608): wsie Normal w zasiegu floty N, zlupione M, srednia czujnosc d`.
Po 609 wies wypalona lezy dluzej - to zgodne z historia (ziemia wypalona), dlatego cele dalsze sa konieczne, nie skrocenie czujnosci.

C. Licznik portu (bez klucza - tylko pomiar): `_dToPort` liczy rozne druzyny na dobe (HashSet<MobileParty> per kategoria), drugi licznik
druzyno-godzin zostaje pod nazwa "mysli". Linia Balans wojny (334): `do portu X druzyn (Y mysli)`.

D. Utkniecie (klucz `IronPortStuckSwap`): PortRec pamieta dystans przy wyborze; jesli po 24 h dystans nie spadl o >= 10% (partia nie
zbliza sie), port na czarna liste tej partii na 3 doby i wybor innego; brak innego albo partia < 10 ludzi z 0 jedzenia - Z1 nie dodaje
oceny (zwykle zachowanie gry: rozpad/kupno). Przypadek testowy: Cayne of the Wild Hares (1-8 ludzi, 0.0 dnia, Evenfall Hall od 109392).
Log: `Zelazni utkniety port (608): partia, port, dystans 24 h temu/teraz, nowy port`.

E. The Rills (diagnoza w tej paczce, naprawa tylko gdy blad): machiny "pozostalo" 5.69 -> 4.30 -> 5.61 -> 4.60 - sprawdzic w SiegeWalls OB1/OB2,
czy po odparciu szturmu budowa liczy sie od nowa albo machiny obroncow niszcza je szybciej niz budowa. Gdy blad (reset bez zniszczenia) -
poprawka pod `SiegeEngineNoReset608`. Gdy model (ostrzal obroncow) - zostaje, opis w CHANGELOG. Zamek 100 dob jedzenia wobec 20-40 z 471 -
sprawdzic zrodlo (dostawy spichlerza do twierdzy w oblezeniu? 471 rule) i zanotowac; bez zmiany liczb, jesli to model.

Obiektywy recenzji: (1) poprawnosc mysli AI - watek AI tylko odczyt migawek, brak petli port<->rabunek, odsiecz wlasnej twierdzy dalej wygrywa;
(2) pomiar i przypadki testowe - Cayne, Benfred Tallhart, 15 druzyn pod The Rills, liczniki druzyn vs mysli w linii doby.

---

## 609 Rabunek zabiera wiekszosc ruchomego dobra wsi (tag 609-lup)

Pliki: `DistrictRaid.cs` (Plan :461, Start, NextStep :574, prefiks ticku :395-440, Eat :631, Loot :681-800, MainShareOf :861, EndPre :876),
`RaidCache.cs` (362, Raw), `ReaverLaw.cs` (IronShare - zostaje jako minimum), `VillageHerds.cs` (OnRaid :168), `Famine.cs` (Take :369, Burn :326),
`SmallGold.cs` (PayRaidLoot :385), `Settings.cs`, `McmSettings.cs`.

A. AI rabuje krok po kroku jak gracz (klucz `RaidAiContinueSteps`): na koncu kroku AI (gdzie dzis `Loot; Win; finish`) decyzja tym samym
rachunkiem co okienko gracza (PlayerStepDone): dalej, gdy (a) Plan nastepnego kroku nie BurnedOut, (b) wolny udzwig taboru > 0 albo
FoodDays < prog oblezenia (NeededFoodsInDaysThresholdForSiege, 12), (c) brak zagrozenia: sila lokalna wroga (334e, migawka) w zasiegu
wzroku wsi < sila napastnika / 1.15, brak odsieczy w drodze. Inaczej Win (stan Looted, czujnosc). Wtedy NextStep (zeruje S*, LootGiven).
Zelazna cena i skrytki dalej raz na sesje (R2-3). Postoj nocny 578 i pamiec 580 bez zmian. Wies "Looted" = naprawde wypalona okolica.

B. Udzial lupu z osad w zasiegu (klucz `RaidLootByReach`): udzial ruchomego dobra w kroku `sR = max(s0, sReach x (1 - h))`, gdzie
`sReach` = czesc okregu, do ktorej napastnik realnie dotarl w tym kroku = (osady spalone + osady w pasmie zasiegu z Plan: open) / ludzie w domu,
a pierwszy krok sesji uderza w glowna wies: `sReach >= MainShareOf(v)` (tam kiesa, dziesiecina, stodola - m96/BK). `h` = czesc uratowana przez
uciekinierow = 1 - S skrytek (RaidCache.Raw z Roguery wodza; ten sam wzor co 362 - zlodziej z wysokim Roguery wyciaga wiecej). Gracz MainOnly -
sReach z czesci wsi gry (CacheSh). sR stosowane do: zlota z kiesy wsi (PayRaidLoot), magazynu wsi (wedlug udzwigu, najcenniejsze na kg - jak dzis,
nadwyzka spalona), stada (VillageHerds.OnRaid(v, sR)). Zelazna cena: `max(sR, IronShare)`. Skrytki 362 zostaja jako doplata zlota (MAX, nie suma).
Spodziewane: pelna sesja AI (kilka krokow) bierze > 50% kiesy i magazynu glownej wsi; okreg dalej zostaje z ludzmi poza zasiegiem.

C. Jedzenie do taboru (klucz `RaidFoodToCapacity`): na koncu kazdego kroku (takze przerwanego - EndPre, udzial u) kazda partia napastnika
bierze ze spichlerza `Famine.Take(v, n, 20)` gdzie n = min(wolny udzwig / waga zboza, sR x spichlerz / 20 x u) - wodz najpierw; reszta
udzialu sR spichlerza Famine.Burn (to, co dzis i tak plonie, liczone razem - nie dwa razy). Bilans _dBal3 rozszerzony o "do taboru".
Przyklad: jedna osada Brass Bell ok. 68 tys. racji = 3 400 szt. zboza - pelne ladownie Zelaznych.

D. Poprawka 588: zwierzeta ze stada w wartosci towaru (TTakeVal) i napis "bez stada" tylko gdy stado 0.

Log: E7/R1 doby rozszerzona: `kroki AI na sesje mediana, sR mediana, zloto % kiesy, towar % magazynu, zboze do taboru szt., spalone racje`;
588 gracza: `wziete X (Y%)` z sR. Klucz off = 275.

Obiektywy recenzji: (1) obieg i bilanse - zloto/towar/zboze/stado z jednego platnika, nic dwa razy (zelazna cena, skrytki, sR = MAX),
bilanse v2 = 0, przerwany krok z u; (2) zgodnosc AI=gracz i zapis - ta sama decyzja kroku co okienko, zapis r: zgodny wstecz, MainOnly i okup.

---

## 610 Furazerzy obozu oblezniczego AI - prawdziwy rabunek okolicy (tag 610-furaz)

Pliki: `SiegeForage471.cs` (KeepDays/MaxDays :32, One :95-160, opinia :167-188, EndText), `DistrictRaid.cs` (nowe wejscie wspolne
`ForageStrike(v, men, party, share)` = StrikePeople + Loot sR + jedzenie z 609), `Devastation.cs` (StrikePeople :266), `LocalFront334e.Siege.cs`
(camp0 :435-439, sad :551-570), `SiegeWalls2.Hold.cs` (:66-77 jedzenie obozu), `Settings.cs`, `McmSettings.cs`.

- Kiedy (klucz `SiegeForageV2`, dobowo, caly oboz): zapas obozu = suma jedzenia / suma zuzycia; furaz rusza, gdy < `NeededFoodsInDaysThresholdForSiege`
  (model gry, 12) i uzupelnia do progu; stala 5/2 znika (zostaje tylko przy kluczu off).
- Skad: wsie wroga w promieniu R = pol doby marszu pieszego z modelu predkosci gry (DefaultPartySpeedCalculatingModel dla obozu, x 12 h);
  kolejnosc: wsie okregu oblezonej osady, potem od najblizszej; wies zlupiona/wypalona/pusty spichlerz na koniec. Zelazni: plus wsie wybrzeza w zasiegu floty.
- Kto: wirtualny oddzial (bez nowej partii na mapie): ludzi tylu, ilu trzeba do udzwigu potrzebnego zboza (waga zboza / udzwig na czlowieka z modelu);
  najwyzej tyle, by q_obl obozu bez oddzialu zostal w stanie KONTYNUUJ (<= 0.8); inaczej furazu nie ma. Oddzial nieobecny 1 dobe - camp0 w sadzie 334e
  pomniejszony (pamiec sesji, bez zapisu).
- Ryzyko: milicja wsi > oddzial - odparci, straty proporcjonalne (ksiega ludzi), bez lupu; wroga partia w zasiegu wzroku wsi (pamiec odsieczy 334e) silniejsza - wsi nie rusza.
- Lup tymi samymi funkcjami co 609 (ForageStrike): zboze do potrzeb obozu ze spichlerza, stado, magazyn wedlug udzwigu, zloto sR do wodza; wies:
  StrikePeople (zabici, las, uchodzcy, spalenie czesci spichlerza), przy wypaleniu stan Looted + czujnosc (E7/R1), opinia -1/dobe (max 20) jak dzis, wiesci E7/W1.
- Log dobowy: `Furaz obozu (610): oblezenie X | zapas obozu d -> d' (prog 12) | oddzial N ludzi, wsie [..], odparci k, straty s | zboze, stado, towar, zloto | bilans przybylo-ubylo 0`.
  Linia 334e: jedzenie obozu = caly oboz, nie tylko wodz.

Obiektywy recenzji: (1) logika wojny i sad oblezenia - prog z modelu, oslabienie obozu, ryzyko, brak wiecznego furazu z jednej wsi, AI walczy o zycie;
(2) obieg i wydajnosc - jedna sciezka lupu z 609, bilans 0, petla dobowa bez kosztu na tick, wyjatki per oboz licza potkniecia.

---

## 611 Gracz pod oblezeniem i armie na wrogiej ziemi (tag 611-gracz-armie)

Pliki: `SiegeArmoury.cs` (menu_siege_strategies :35, :73-74), `SiegeWalls.Time471.cs` (Out471 :208-213), `SiegeForage471.cs` (IsMainParty :115),
`ScorchedEarth.cs` (:145), `Leaks310.cs` (Forage), `Settings.cs`, `McmSettings.cs`.

- Gracz (klucz `SiegeForagePlayerMenu`): opcja menu oblezenia "Send foragers (~N food, M men away 1 day)" - ten sam rachunek co 610; gracz decyduje.
  Klucz `SiegeForagePlayerAuto` (domyslnie off) - automat jak AI. Te same zasady, inny rozkaz.
- Armie w polu na wrogiej ziemi (klucz `ForageFromGranary`): Leaks310.Forage bierze ze spichlerza wsi w promieniu (Famine.Take), nie z pustego
  ItemRoster, ilosc = zuzycie ludzie/20 na dobe (dzis 1 + ludzie/250); wies traci ludzi jak dzis (DevastationPerForagerDay).
- Log: `Furaz w polu (611): armie X, chcialy Y szt., dostaly Z, ze spichlerzy R racji` i `Furaz gracza (611)`.

Obiektywy recenzji: (1) UI i gracz - napisy po angielsku krotkie, menu tylko gdy oblezenie gracza, brak furazu bez rozkazu przy auto off;
(2) obieg i rownosc AI/gracz - ta sama funkcja co 610, brak podwojnego furazu (610 + 611 + Leaks310 na tej samej partii w tej samej dobie).

## Kolejnosc i test

609 najpierw (rdzen lupu, ForageStrike), potem 608 (glod -> rabunek korzysta z jedzenia do taboru), 610 (furaz przez ForageStrike), 611.
Test: autotest 120 dob z sumami kies, spichlerzy i ksiegi towarow; bilanse v2 = 0; Zelazni: rabunki z lupem/dobe, druzyny ponizej progu,
do portu (druzyny); The Rills: zapas obozu, furaz, sad oblezenia. Ryzyko: wyrazne ubozenie wsi frontu i wiecej zlota u najezdzcow - zamierzone.
