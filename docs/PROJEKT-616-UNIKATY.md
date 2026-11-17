# Paczka 616 - unikaty: spis swiata, usuwanie kopii, zamkniete zrodla

Galaz `noc/scal-perki` (worktree nscal, HEAD b5f36020 = 277 + 614). Polecenie Jeffa 17.11: "wielki audyt przedmiotow - kopie zbroi
z imieniem (np. 7 x unikat bohatera), bronie z imieniem, stal valyrianska, czy nie mamy unikatow x10 - i popraw od razu, usuwajac
z gry takie rzeczy jak Brienne armor, jesli jest wiecej niz 1". Zasady: obieg (nic z niczego), AI jak gracz, klucz MCM, zapis Jeffa
tylko przez naprawe w modzie (przy wczytaniu i raz na dobe), skan swiata raz na dobe / po wczytaniu, nie co tick.

## 1. Co znalazly audyty (dane + swiat, 17.11)

Stan swiata Jeffa (log 17.11 01:22, dzien 109445, `Logs/2026-11-17_01-22-37/unikaty.log`):

| Co | Liczby |
|---|---|
| Stal valyrianska | 17 klingi = rejestr 17, bilans 13430 g = start `[OK]`. Na starcie kampanii bylo 23 (vigilance 5, blackfyre 2, lady_forlorn2 2) - spis 16.11 13:03 zamienil 6 nadmiarowych na zwykla stal. DZIALA. |
| melisandre_dress | x57 (na bohaterach), poza spisem (prog "nosi > 3 = nie unikat") |
| blackfish_shoulders | x5-6; blackfish_armor x2 (Moredo, Forrest - nie Blackfish); log "Wymiana graczowi blackfish_shoulders x4" |
| gold_cloak_* | x4-5 kazda czesc, gold_cloak_bracers x7 do magazynu gracza (to mundur Clegane - typ, nie unikat) |
| lyanna_armor / _shoulders | x3 / x4 (Maege, Lyanna, Baelor Blacktyde; 4 jednostki Mormontow w danych) |
| mace_armor/_helmet/_bracers | po x3 (Mace, Hobert, Alan) |
| bolton_sword | x3 (Roose, Roderick, Cley) |
| dany_hair/_dress/_boots | x2 (Daenerys, Rhaelle); margaery_crown/_dress x2 (Margaery, Rhonda) |
| ygritte_armor | x2 (Ragwyle, Ferny - Ygritte nie ma); weirwood_bow x4 |
| brienne_armor | na polkach wielu miast (towar Crownlands; nikt jej nie nosi w XML) |
| Nie zmierzone | magazyny DTE AI, zbrojownie zalog 171 (511 344 szt. w 227 zalogach), zestawy cywilne - spis ich nie liczy |

Przyczyny (od najwiekszej):
1. **Trzy listy nie pokrywaja sie**: RotUniques (157 id: warsztaty, AI nie kupuje, wycena, kronika, turnieje) vs UniqueGear = Mends.UniquePrefixes
   (23 prefiksy + 6 id Gory: drzwi DTE, zdejmowanie z cudzych bohaterow, czystka targow) vs LegendaryLaw/ValyrianBlades (tylko bronie).
   Loras, Mace, Lyanna, Blackfish, Bronn, Podrick, Jaime, Ned, Renly (buty/ubranie/rekawice), Ygritte, Tormund, Margaery, suknia Sansy -
   nie przechodza przez zadne sito kopii.
2. **Prog `UniqueMaxWearers = 3`** (UniqueSpoils.BuildCommon): im wiecej kopii, tym mniej pilnujemy - Melisandre x57 sama przestala byc unikatem.
3. **Wlasciciel = kazdy z przedmiotem w szablonie** (UniqueLaw.InTemplate/MayWear). Dzieci i bohaterowie z `CreateFrom`/`CreateSpecialHero`
   (BK, ROT) dziedzicza szablon -> Rhaelle w sukni Daenerys, Hobert i Alan w zbroi Mace'a, 57 sukien Melisandre.
4. **Szablony w danych ROT**: jednostki Mormontow (lyanna_*), najemnicy ROT_mercenary1/2/4/5 (jaime_leather2), edukacja dzieci NW (renly_gloves),
   losowane szablony Innych (Night King, ice_spear, Tormund), rodowe szablony xslt (Hightower x3, Lyanna x3, Clegane x2).
   ColdStart.FillToTemplate, RecruitKit, nabor DTE dosypuja to "z niczego".
5. **Kuznia**: opanowany wzor unikatu (UniqueLore, Jeff 30.08 "moge kuc wiecej niz jeden") pozwala wykuc ten sam id ponownie (Forge.LegendAllowed).
6. **Bez listy**: lion_sword (Kingslayer's Sword), durrandons_grief, aemon_* (nie w RotUniques - turniej RBM moze dac), barristan_sword,
   viper_spear, ice_spear, dragonglass_axe poza zbiorem legend.

## 2. Decyzje (Claude, wedlug zasad Jeffa)

### 2.1 Jedna lista: `UniqueCanon`
Nowy plik `Armoury/src/UniqueCanon.cs` - JEDYNE zrodlo prawdy, z ktorego biora: UniqueGear.Is, UniqueSpoils.Is, ArmsPricing.IsUnique, UniqueLaw,
ColdStart, RecruitKit, GearFit, LegendaryLaw (bronie spoza VS), filtr nagrod, kuznia. Mends (CrashScribe) dostaje te sama liste id
(osobna DLL - "AKTUALIZUJ OBIE RAZEM") + przy starcie sesji Armoury czyta refleksja `Mends.UniquePrefixes/UniqueIds` i loguje ROZNICE
(linia `UniqueCanon: Mends rozni sie o ...`), zeby listy wiecej sie nie rozjechaly.

- **Limit 1** (prawdziwe unikaty): RotUniques minus typy ponizej, plus: `lion_sword`, `durrandons_grief`, `aemon_armor/_helmet/_pauldrons/_gauntlets/_boots`,
  `houndskull`, `barristan_sword`, `viper_spear`, `ice_spear`, `dragonglass_axe`, `jaime_leather`, `jaime_leather2` (regula nazwy z 05.10: "Jaime Northern
  Armor" ma imie; mundur z 30.08 zastapiony dzisiejszym poleceniem), `lyanna_armor`, `lyanna_shoulders`, korony (Uniques.cs).
- **Typy (bez limitu, zwykly sprzet)** - zdjete z RotUniques: `gold_cloak_*`, `rot_horse_armor19` (mundur domu Clegane, 8 jednostek),
  `giant_*` (rasa - GiantGear), `whitewalker_*`, `nightking_blade/_boots/_bracers`, `ice_sword2`, `white_walker_saddle` (Inni),
  `weirwood_bow`, `dragonbone_bow`, `goldenheart_longbow` (Jeff 20.10: kucie z surowca, Goldenheart zwykly luk), `kg_*`/`kingsguard_*`/`dayne_*`
  (mundur Gwardii - kingsguard_gloves nosi 40 lordow i 33 jednostki, wiec "x7" nie da sie utrzymac bez rozbierania wojska ROT).
  Mechanizm limitu N jest w tabeli (`Limit` na id), ale w 616 zaden typ nie ma limitu - zostawiamy to Jeffowi jako opcje.
- **Stal valyrianska**: ids z `ValyrianBlades` sa w Canon z flaga `Vs` - liczy i naprawia TYLKO ValyrianBlades (rejestr = wzorzec).
  Spis 616 pokazuje je w podsumowaniu z liczb ValyrianBlades i sprawdza zgodnosc: kazdy id z rejestru jest w Canon, zaden id Canon z `Vs`
  nie jest poza rejestrem; roznica = linia ERROR `UniqueCanon: VS niezgodne`. Nic sie nie dubluje.
- **Konie/smoki** (slot 10/11, `dragon_*`): poza prawem jak dotad (UniqueLaw - "kon i uprzaz poza prawem").

### 2.2 Wlasciciel - jedna postac z kanonu
- Kandydat = bohater z XML, nie kopia: `CharacterObject.OriginalCharacter == null` (kopie z `CreateFrom` maja OriginalCharacter - ten sam test co GiantGear).
- Gdy w XML ma go kilku: tabela imion (rozszerzone `UniqueLaw.Owners`): ned_clothes -> Eddard; robb_crown -> Robb; renly_* -> Renly; melisandre_dress -> Melisandre
  (Kinvara traci - ma wlasna suknie zastepcza); lyanna_* -> Lyanna; mace_* -> Mace; durrandons_grief -> glowa rodu Dondarrion (gdy brak - najnizszy StringId);
  lion_sword/jaime_* -> Jaime; brienne_* -> Brienne; dany_* -> Daenerys; margaery_* -> Margaery; ygritte_armor -> Ygritte; wildling_medium_armor -> Tormund;
  bolton_sword -> Roose; itd. Bez tabeli i bez wlasciciela w XML (brienne_armor, aemon_*, rhaegar_*, tyrell_sword...) = "bez pana": 1 sztuka dla kogokolwiek wg kolejnosci 2.3.
- Mapa id -> StringId wlasciciela liczona przy PIERWSZYM spisie kampanii i zapisana (`arm_uniq_owner`, napis SaveText, brak klucza = policz od nowa - zgodne wstecz).
- Wlasciciel nie zyje: nikt nie dziedziczy prawa automatycznie - zostaje jedna sztuka tam, gdzie lezy, wg kolejnosci 2.3 (lup/spadek ida dotychczasowa droga UniqueSpoils).

### 2.3 Kolejnosc pierwszenstwa (ktora sztuka zostaje)
0. wlasciciel kanonu, zywy, ma ja przy sobie (zestaw bojowy/cywilny/ukrycia albo roster wlasnej partii);
1. rod gracza (gracz, towarzysze, czlonkowie rodu; tabor, schowki, magazyn DTE gracza, magazyn wojenny Spoils);
2. inny bohater (glowa rodu przed czlonkiem);
3. roster partii AI / karawana;
4. magazyn DTE partii AI, zbrojownia zalogi 171 (`AiGear.Armories()` - ten sam slownik DTE);
5. targ / sklep / woz kupca (TradeCarts - tylko licznik, jak w ValyrianBlades);
- nie do zmiany (tylko liczone): kuznia w toku (projekt "van"), nagroda turnieju juz wylosowana na dzis.

**Gracz ma kopie, a wlasciciel kanonu zyje i tez ma**: oryginal nigdy nie opuscil wlasciciela, wiec u gracza jest kopia - zamienia sie
(zgodnie z "wiecej niz 1 - usuwac"). Komunikat (EN, czerwony raz, potem zbiorczo):
`"Loras Tyrell's Armor: the true piece is worn by Loras Tyrell - yours was a copy. The quartermaster gave you <zamiennik> in its place."`
Gdy wlasciciel NIE ma (zdobyty od niego uczciwie: lup, okup, spadek) - sztuka gracza jest ta jedyna i zostaje (priorytet 1 bije 2-5).
Zasada jest symetryczna dla AI (AI lord z kopia przegrywa z wlascicielem tak samo).

### 2.4 Usuniecie = zamiana na zwykly odpowiednik, bez zlota
Nadmiarowa sztuka znika z gry; w tym samym miejscu zostaje `UniqueLaw.StandInFor(item, kultura posiadacza, noszacy)` - ten sam typ i tier,
w granicy umiejetnosci noszacego. Brak zamiennika = sama znika (pusty slot / -1 w rosterze).
Uzasadnienie: (a) obieg - kopie powstaly z niczego, wiec nie oddajemy za nie zlota; zamiennik jest tanszy od unikatu, wiec wartosc swiata
spada, nie rosnie; (b) zolnierz DTE i zestaw zalogi 171 nie zostaja bez pancerza (liczby kompletow wg typu sie zgadzaja, zbrojownie nie "gubia"
zestawow); (c) ta sama droga co sprawdzony straznik stali valyrianskiej i UniqueLaw. Rekompensata zlotem - NIE.

## 3. Kroki

### 616a - UniqueCanon + spis unikatow (tylko pomiar)
- `UniqueCanon.cs`: `Ids` (limit 1), `Uniform` (typy), `IsLimited(item)`, `Limit(id)`, `OwnerOf(id)`, `IsVs(id)`; budowa raz na sesje.
  `RotUniques.cs` zostaje jako dane (generator `tools/rot_uniques.py` dopisuje sekcje UNIFORM i ADD); `UniqueGear.Is` NA RAZIE bez zmian (zmiana w 616b).
- `UniqueCensus.cs`: Gather wzorem `ValyrianBlades.Gather` (wspolne helpery wyciagnac, nie kopiowac): bohaterowie zywi (bojowy, cywilny, ukrycia;
  wiezniowie i nieaktywni tez), rostery partii (MobileParty.All), targi i schowki (Settlement.ItemRoster/Stash), magazyn DTE gracza,
  `AiGear.Armories()` (magazyny DTE AI + zbrojownie zalog 171), magazyn wojenny Spoils, wozy TradeCarts, kuznia w toku.
  Szybka sciezka: `AnyIn(roster)` po HashSet id (jak PerfD2) - jeden przebieg na dobe po ValyrianBlades.Daily (doba LegendaryLaw), plus spis
  po wczytaniu (godzina po starcie sesji, gdy TradeCarts juz odtworzone - jak "dzien" w LegendaryLaw).
- Log: glowny log jedna linia `Unikaty (spis, dzien N): W wzorow, S sztuk, nadmiar X w Y wzorach; najwiecej: melisandre_dress x57, ...; VS: 17/17 OK`;
  `unikaty.log` - na kazdy id z nadmiarem: `loras_armor x7 (pan: Loras Tyrell, ma) - nosi Loras Tyrell; magazyn DTE partii X x3; targ Lannisport x1; ...`.
- Kontrola zgodnosci z ValyrianBlades (2.1) i z Mends (refleksja).
- Klucz MCM `UniqueCensus` (bool, domyslnie true): "Count every named unique in the world after loading and once a day, and write who holds each copy
  to the log." - recznie Settings.cs + McmSettings.cs (CRLF), wyjatki licza potkniecia (`_stumbles`, max 2 ERROR na dobe).

### 616b - zamkniecie zrodel nowych kopii
- `UniqueGear.Is` -> `UniqueCanon.IsLimited` (bez Vs - te pilnuje ValyrianBlades); Mends.UniquePrefixes/UniqueIds w CrashScribe ta sama lista
  (pelne id zamiast prefiksow tam, gdzie prefiks lapalby typ). Tym samym drzwi DTE (IntakePlayer/IntakeAi), czystka magazynow, zdejmowanie
  z cudzych bohaterow i czystka targow obejmuja cala liste.
- `UniqueLaw.MayWear`: zamiast InTemplate -> `UniqueCanon.OwnerOf(id) == h` albo bez pana. Kopie z CreateFrom przestaja byc "wlascicielami".
- **Szablony w pamieci** (po wczytaniu akcji, nie w OnSubModuleLoad - pamiec 23.10): `TemplateSweep` jak LegendaryLaw.SweepTemplates, ale dla
  wszystkich `IsLimited`: CharacterObject nie-bohaterowie (jednostki Mormontow, ROT_mercenary*, edukacja dzieci NW...) i losowane szablony
  bohaterow (wight_bat_template_*, rodowe EquipmentSet z xslt) -> StandInFor. Szablon wlasciciela tez (jego cialo ma juz sztuke; nowi krewni
  nie dostana kopii). Log: `UniqueCanon: szablony - N podmian w M wzorach (jednostki A, szablony bohaterow B)`.
- `UniqueSpoils`: prog `UniqueMaxWearers` przestaje dzialac (`Is` = Canon; `BuildCommon` usuniety, pole w Settings zostaje - zgodnosc,
  opis MCM "no longer used (616)"). NotMerchandise dla wszystkich `IsLimited` w pamieci (jak dotad dla czesci).
- ColdStart.FillToTemplate, RecruitKit.TemplateItems, GearFit (filtr), AiGear.AddToArmory -> `IsLimited` daje zamiennik.
- Kuznia: `Forge.LegendAllowed` - dla `IsLimited` UniqueLore NIE pozwala wykuc, gdy sztuka istnieje w swiecie (ostatni spis + zywe sprawdzenie
  rodu gracza): "<name> already exists (held by X) - there can be only one." Gdy jedynej sztuki nie ma (zniszczona/przetopiona) - wolno wykuc te jedna.
  Czesci z przetopu legendy (SmeltTab) bez zmian - wykuta z nich bron ma NOWE id, wiec nie jest kopia. Dla legend spoza Canon zostaje decyzja 30.08.
- LegendaryLaw: bronie Canon spoza VS (lion_sword, durrandons_grief, barristan_sword, viper_spear, ice_spear, dragonglass_axe) do zbioru legend
  (szablony zolnierzy, targi, bagaze AI, magazyny DTE).
- Turnieje: `ValyrianBlades.PrizePostfix` juz bierze `ArmsPricing.IsUnique` - po zmianie listy lapie aemon_*/lion_sword; dopisac prefix na
  TXP `OnSelectPrize` (gracz wybiera nagrode) - pozycje IsLimited z listy wyboru zamieniane StandInFor (sprawdzic w dek/ typ i metode; brak = log raz).
- Klucz MCM: istniejacy `UniqueGearLawEnabled` (opis rozszerzony: "...every named unique, not only the old list"), + `UniqueForgeOnlyIfNone` (true):
  "A mastered pattern of a named unique can be forged only when no piece of it exists in the world." (wylaczony = stara regula 30.08).

### 616c - usuwanie nadmiaru (naprawa zapisu Jeffa)
- `UniqueCensus.Fix(copies)` po spisie (wczytanie + doba): dla kazdego id z nadmiarem sortuj kopie wg 2.3 (stabilnie: przy remisie najstarszy
  zapis - nizsza pozycja w petli, deterministycznie), zostaw `Limit(id)` pierwszych, reszte zamien w miejscu (2.4):
  bohater -> slot `eq[s] = StandInFor(...)`; roster -> `AddToCounts(el,-1)` + `AddToCounts(sub,+1)`; DTE/zalogi -> slownik `[it]--`, `[sub]++`;
  Spoils -> `StockSwap`; targ -> roster jak wyzej; woz/kuznia/nagroda - tylko liczone.
- Gracz: zbiorczy komunikat (EN) "N copies of named gear were found in your hands and stores - the true pieces belong to their owners;
  ordinary gear of the same kind took their place." + po jednej linii na przedmiot (max 5, reszta "...and K more").
- Log: `Unikaty (naprawa, dzien N): zamienionych X, zniknelo bez zamiennika Y, u gracza Z; melisandre_dress 57 -> 1 (56: bohaterowie 56); ...`
  oraz wpisy `Kronika unikatow: kopia <id> u <gdzie> -> <zamiennik>` w unikaty.log.
- Klucz MCM `UniqueCopyGuard` (bool, true): "A named unique exists only once: each day (and after loading) any copy beyond the first - by owner,
  then your house, then other heroes, parties, armouries and markets - becomes ordinary gear of the same kind. Off = only counted."
  Wylaczony = spis liczy, nic nie zmienia (jak ValyrianGuard).
- Pierwsza naprawa na zapisie Jeffa jest duza (Melisandre 56, Mace 2x3, Lyanna, Blackfish...) - jedna linia w logu na id, bez spamu.
- Bez zapisu stanu poza `arm_uniq_owner` (2.2); zgodne wstecz.

## 4. Test (po 616c, nie na grze Jeffa)
Autotest na kopii zapisu (autotest-przekierowany-*), 2 doby: linia spisu przy wczytaniu, naprawa z liczbami (oczekiwane: melisandre_dress 57 -> 1,
mace_* 3 -> 1, lyanna 3 -> 1, brienne_armor na polkach -> 1 albo 0 nadmiaru), druga doba "nadmiar 0" (zrodla zamkniete), VS 17/17 OK, 0 ERROR,
sprawdz_logi bez nowych potkniec. Sprzatnac kopie zapisu po serii. Wgranie tylko na "wgraj" / stala zgode, gdy Jeff nie gra.

## 5. Do decyzji Jeffa (wykonane domyslnie, odwracalne kluczem)
- Kuznia: opanowany wzor unikatu nie wykuje drugiej sztuki, gdy pierwsza istnieje (zmienia decyzje 30.08; klucz `UniqueForgeOnlyIfNone`).
- Jaime Northern Armor i Lyanna Mormont Armor = unikat (nazwa), u zolnierzy zamiennik (north_leather / mormont_armor).
- Kingsguard i Clegane = mundury bez limitu (nie x7).
