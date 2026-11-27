# Synteza krytyki A1 - styl B (b299/foto-a), 4 soczewki

Srednia ogolna: **5.09 / 10** (32 widoki). Do celu 9/10 brakuje ok. 4 pkt. Zaden widok nie ma sredniej >= 8, a 16 widokow ma ponizej 5.

Uwaga z mojego przegladu zdjec, ktora zmienia diagnoze czesci krytykow: `-off` wylacza TYLKO warstwe globalna GlobalSkin299. Skorki 623/624 (Rod, Postac, karta osady, gora, pasek) sa wlaczone na obu zdjeciach z pary. Jesli widok jest "identyczny z -off", to nie znaczy, ze ScreenSkin624.Clan/Character nie dziala. Znaczy, ze te skorki sa nadal w stylu 623 (pikowana skora z koronami, jasny len/pergamin, czerwone pieczecie) i nie zostaly przerobione na styl B (czarne zelazo + mosiadz, pergamin B #c9aa74). Na bk-rod kartusz "Karda" z pieczeciami i pikowane tlo pochodza z 624. Zielony Done i wyprany pergamin pochodza z gry albo z 623.

## 1. Oceny widokow (soczewki 1/2/3/4, srednia, minimum), od najgorszego

| widok | oceny | srednia | min |
|---|---|---|---|
| bk-rod-domena | 3 / 2 / 2 / 2 | 2.25 | 2 |
| menu-glowne | 3 / 4 / 4 / 3 | 3.50 | 3 |
| kampania-wyglad | 4 / 4 / 3 / 4 | 3.75 | 3 |
| bk-gildia | 4 / 5 / 4 / 4 | 4.25 | 4 |
| bk-kultury | 4 / 5 / 4 / 4 | 4.25 | 4 |
| bk-postac-wiara | 4 / 5 / 4 / 4 | 4.25 | 4 |
| kampania-herb-studio | 5 / 6 / 3 / 4 | 4.50 | 3 |
| kampania-opcje | 4 / 6 / 4 / 4 | 4.50 | 4 |
| gora623p-osada | 5 / 5 / 5 / 4 | 4.75 | 4 |
| kampania-krolestwo-armia | 4 / 6 / 4 / 5 | 4.75 | 4 |
| kampania-opcje-kampanii | 4 / 6 / 4 / 5 | 4.75 | 4 |
| kampania-zapis-jako | 4 / 6 / 4 / 5 | 4.75 | 4 |
| kampania-zapis-wczytaj | 4 / 6 / 4 / 5 | 4.75 | 4 |
| mcm-lista | 4 / 6 / 4 / 5 | 4.75 | 4 |
| mcm-lista-inny-mod | 4 / 6 / 4 / 5 | 4.75 | 4 |
| bk-religie | 5 / 6 / 5 / 4 | 5.00 | 4 |
| bk-rod-dwor | 5 / 5 / 5 / 5 | 5.00 | 5 |
| mcm-lista-armoury | 5 / 6 / 5 / 5 | 5.25 | 5 |
| bk-rod | 5 / 6 / 6 / 5 | 5.50 | 5 |
| kampania-szybkie-info | 5 / 7 / 6 / 4 | 5.50 | 4 |
| karta5-menu-lewo-town | 5 / 7 / 6 / 4 | 5.50 | 4 |
| bk-start-kampanii | 5 / 7 / 6 / 5 | 5.75 | 5 |
| kampania-herb-edytor | 6 / 7 / 4 / 6 | 5.75 | 4 |
| karta5-menu-lewo-town_wait_menus | 5 / 7 / 6 / 5 | 5.75 | 5 |
| karta5-menu-srodek-town_wait_menus | 5 / 7 / 6 / 5 | 5.75 | 5 |
| bk-postac | 6 / 6 / 7 / 5 | 6.00 | 5 |
| bk-postac-edukacja | 6 / 6 / 7 / 5 | 6.00 | 5 |
| kampania-powiadomienie | 6 / 7 / 6 / 5 | 6.00 | 5 |
| okienko-tak-nie | 6 / 6 / 6 / 6 | 6.00 | 6 |
| okienko-lista | 6.5 / 6 / 6 / 6 | 6.12 | 6 |
| okienko-tekst | 6 / 7 / 6 / 6 | 6.25 | 6 |
| menu-ladowanie | 7 / 7 / 8 / 7 | 7.25 | 7 |

## 2. Usterki polaczone (bez duplikatow)

Waga: K = krytyczna, D = duza, S = srednia, M = mala. W nawiasie: ile soczewek z 4 zglosilo usterke.

### Zespol: globalna (GlobalSkin299*.cs + tools/stylB/globalna, Images/Global299)

| # | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| G1 | K (4/4) | kampania-wyglad, kampania-herb-edytor | Prawy panel jest szerszy niz w grze (lewa krawedz x~1228 zamiast ~1250) i zaslania pionowy pasek narzedzi: losuj, cofnij/ponow, obrot, ubranie. Widac z niego tylko skrawek x~1200-1225. | Podmieniac tylko pedzel tla, bez zmiany MarginLeft/SuggestedWidth. 9-slice z marginesami oryginalu, rama rysowana do srodka, bez obrysu na zewnatrz. Jesli rama musi wystawac, kontener paska narzedzi idzie wyzej w kolejnosci rysowania. Test: widac 7 przyciskow paska. Pusty ciemny pas nad Done (y~910-950) zrobic przezroczysty. |
| G2 | K (4/4) | kampania-wyglad oraz kazdy suwak (opcje, MCM, herb) | Rama suwaka jest wyzsza od oryginalu (ok. 6 px jasnej obwodki). Zaslania polowe podpisow Voice Pitch/Height/Weight/Build. Wypelnienie to jaskrawy zloty plastik, galka wyglada jak czarna pastylka. | Rama/tor, wypelnienie i galka w wysokosci oryginalu (~30-34 px przy 1080p). Rama 2-3 px ciemnego zelaza (#3e3a35/#100f0d). Wypelnienie matowy mosiadz #a8833e bez blasku. Galka jako kuty nit, najwyzej tor + 4 px. Jesli cos ma byc wieksze, rosnie tylko w dol. Sprawdzic tez w Options i MCM. |
| G3 | K (4/4) | bk-rod*, kampania-opcje, kampania-zapis-*, kampania-krolestwo-armia, bk-postac* | Czesc przyciskow zostala z gry: Done zielony, Cancel czerwony lub oliwkowy, Delete czerwony. Na innych ekranach te same przyciski sa juz w stylu B, wiec wyglad rozjezdza sie w jednej sesji. Przyciski glowny i drugorzedny wygladaja identycznie. | Ze zrzutu drzewa widzetow z tych ekranow zebrac liste pedzli przyciskow: Standard/Done/Confirm/Cancel, Popup.Button, Clan/Encyclopedia Done, SaveLoad Save/Load/Delete, large z Options, warianty ROT. Brakujace dopisac do mapy podmian. Glowny: zelazo z jasniejszym mosiadzem, tekst #ead6a2. Drugorzedny: ciemne zelazo/skora. Niszczacy: matowy wosk #8a1a14 bez bialego konturu. Kontrast >= 4.5:1. |
| G4 | D (4/4) | kampania-opcje, kampania-opcje-kampanii, kampania-krolestwo-armia, mcm-*, kampania-zapis-* | Tabliczka tytulu to plaski oliwkowo-zloty prostokat. Litery wychodza poza jej krawedz, a pod spodem zostal kamienny luk gry. W popupach (Campaign Options, Army Management) tabliczka ma ~580x150 px, wchodzi na rame i dotyka "Difficulty Presets". | Rozdzielic dwa pedzle: tytul ekranu i naglowek popupu. Oba jako ciemny kartusz z mosiezna rama i nierozciaganymi koncowkami (wzor "CRAKEHALL" z makiety B), wysokosc 40-48 px, w srodku min. 8 px pionowego marginesu. W popupie kartusz siedzi na gornej krawedzi ramy (pol nad, pol pod), min. 16 px od tresci. Kamienny luk zastapic zelazem B albo ukryc. Wariant awaryjny: wrocic do oryginalnej ciemnej tabliczki. |
| G5 | D (4/4) | kampania-zapis-*, kampania-krolestwo-armia, okienko-lista, kampania-opcje-kampanii, mcm-* | Wiersze list, naglowki kolumn, ArrowSelector i selektory opcji zostaly szarym/czarnym kamieniem gry na brazowej skorze. Na jednym ekranie sa trzy materialy. | Nowe pedzle: wiersz (normal/hover/selected), naglowek kolumn, ArrowSelector, pole selektora. Wiersz: ciemna skora albo przyciemniony pergamin, separator 1 px wygaszany na koncach. Hover jasniejszy. Selected z mosiezna listwa 2-3 px z lewej. Naglowek kolumn: listwa ze skory, napisy wersalikami. |
| G6 | D (4/4) | mcm-lista-inny-mod, kampania-herb-studio | Zaznaczenie w MCM i dropdown Background maja jaskrawy pomaranczowy gradient jak zelek. Zasady 291 tego zabraniaja. | Ciemniejsza skora, mosiezna listwa z lewej, lekka zlota poswiata tekstu, bez pomaranczu. Dropdown: skora z mosiezna obwodka. |
| G7 | D (4/4) | kampania-zapis-*, pola MCM | Search to zolto-oliwkowy pasek z tekstem zlotym na zlotym, wyglada jak przycisk. W MCM pola liczb, wyszukiwanie i preset Custom to czarne prostokaty z szara ramka. Dolna belka statystyk zapisu zostala kamienna. | Jeden pedzel EditableText: wglebiona ciemna skora z wewnetrznym cieniem, 1 px mosiadzu, jasny tekst. Wzor: pole w okienko-tekst, tam juz jest dobrze. Dolna belka SaveLoad w zelazie B. |
| G8 | D (3/4) | kampania-herb-studio, kampania-herb-edytor | Banner Builder: plaski khaki, pola W/H/X/Y i kafle warstw z gry. Kafle godel i probki kolorow sa szare jak w grze, pod siatka nie ma wewnetrznej ramy. | Pedzle Banner Buildera w obiciu jak panel Character Customization. Kafel: ciemna skora, 1 px mosiadzu, cien wewnetrzny, wybrany z obwodka. Probki kolorow z obwodkami, pod siatka wglebiona ramka. |
| G9 | D (3/4) | mcm-lista, mcm-lista-armoury, mcm-lista-inny-mod | Prawa czesc MCM nie ma panelu, ustawienia wisza na rozmytej scenie. Gorny pas jest kamienny, wiersze nie maja separatorow, miedzy "Mods" a lista jest przerwa ~130 px. | Panel skory B w ramie za trescia moda. Gorny pas w zelazie B. Separatory jak w G5. |
| G10 | S (3/4) | kampania-opcje | Wybrana zakladka jest skorzana i ma ukos. Pozostale sa kamienne albo pomaranczowe. Ramy przy Calibrate maja inna grubosc niz suwaki. | Jeden ksztalt zakladki (prostokat z faza) w kazdym stanie, jak na pasku z makiety B-krolestwo. Aktywna jasniejsza, z mosiezna kreska. |
| G11 | S (4/4) | okienko-tak-nie, okienko-tekst, kampania-opcje-kampanii, kampania-krolestwo-armia | Przyciski stykaja sie z rama i ze soba (0 px). W Army Management wychodza poza popup. | Pedzel popupu z dolnym pasem akcji ~64 px. Przyciski 16 px od ramy i 16 px od siebie (minimum 12). |
| G12 | S (3/4) | okienko-lista | Wiersze wyboru to czarne plyty gry. Pod lista zostaje ~130 px pustki. | Wiersze jak w G5, wysokosc listy dopasowana do tresci. |
| G13 | S (2/4) | tooltip osady (karta5, gora623p, bk-religie, opcje-kampanii) | Tooltip ma zolto-zielony pergamin gry i jasna zielonkawa ramke. | Pergamin B #c9aa74 z wyciszona tekstura, rama 2-3 px zelazo/mosiadz, separatory wygaszane na koncach. |
| G14 | M (4/4) | okienko-lista, bk-gildia, bk-kultury, bk-postac-wiara | X to zloty pierscien ~80 px. Wystaje poza rame i zaslania naroze albo portret. | Ok. 36-40 px, kute zelazo z mosieznym rantem, srodek na narozu ramy, min. 16 px od tytulu. |
| G15 | M (2/4) | bk-start-kampanii | Karty startu to czarny kamien gry. Accept ma inny ksztalt niz Done. | Karty w skorze albo pergaminie B z kartuszem nazwy. Accept na pedzlu Done B (G3). |
| G16 | M (1/4) | kampania-powiadomienie, kampania-krolestwo-armia | Wstega powiadomienia ROT bez zmian. | Pas pergaminu B z mosieznymi koncami albo swiadomy wyjatek dopisany w projekt-291. |

### Zespol: ekrany624 (ScreenSkin624.*.cs + ScreenSkin624.Assets)

| # | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| E1 | K (4/4) | bk-rod, bk-rod-dwor, bk-rod-domena | Skorka 624 Rodu jest w stylu 623, nie B. Brakuje ramy zelazo/mosiadz, kartusza imienia (imie "Przemyslaw" jest wyblakle i przyciete rama arkusza), luku z postacia, czardrzewa, wersalikow i medalionow Clan Tier. Nad Traits jest ~180 px pustki. Done jest zielony, z gry, uciety dolem ekranu. Pasek wplywu nachodzi na "3/Clan Tier". | ScreenSkin624.Clan.cs przepiac na zasoby B wg makieta-rod.jpg: rama 12 px, pergamin B, kartusz imienia min. 16 px od ramy, Traits/Skills z separatorem. Done B w pasku dolnym, min. 16 px nad krawedzia. Pasek wplywu w ramce. |
| E2 | K (4/4) | bk-rod-domena | Ekran pusty: nie ma wybranej zakladki ani tresci. Kod mowi: "BK Demesne (bez Frame1Brush) zostaje na lnie". | Recznie kliknac Fiefs/Demesne i porownac z -off. Jesli tresc istnieje, to skorka chowa panel: sprawdzic chowanie ramki gry (BrushListPanel._clonedBrush) dla zakladki bez Frame1Brush. Jesli nie istnieje, to sprawa autotestu (A1). |
| E3 | D (4/4) | bk-postac, bk-postac-edukacja | Skorka Postaci w stylu 623. Party Role jest uciete do "RTY ROLE". Cancel to czerwony blyszczacy guzik z biala obwodka, Done schowany pod paskiem. Lancuszki przy XP wygladaja jak sznurek kolek. Panel perkow to pusty prostokat bez polaczen. Zakladki Decisions/Education/Faith sa male, bez wersalikow. | ScreenSkin624.Character.cs/CharacterB.cs na zasoby B wg makieta-postac.jpg. Pas Cancel/Done/reset nad paskiem mapy, Cancel w matowym wosku. Party Role zwezic albo przesunac. Lancuch tylko jako separator. Perki w ramie zelaza. Zakladki wersalikami 12-13 px z rozstrzeleniem. |
| E4 | D (2/4) | bk-rod-dwor | Zakladka Court lezy na golej skorze. Naglowki stanowisk dotykaja portretow (0-4 px), selektory wychodza za prawa krawedz. Pod lista pusty zloty prostokat, sloty dworzan czarne. | Arkusz pergaminu pod stanowiska, naglowki 17 px z 16 px odstepu, margines selektorow 24 px. Sloty w ramkach mosiadz na skorze, pusty pas ukryc. |
| E5 | D (2/4) | kampania-krolestwo-armia | Ekran Krolestwa pod popupem nie przypomina makiety B (Storyline Wars i Leave Kingdom w starym wygladzie). | Sprawdzic w logu, czy ScreenSkin624.Kingdom sie naklada. Przepiac na zasoby B wg makieta-B-krolestwo. |
| E6 | M (1/4) | mcm-lista-armoury | Grupa "Camp and baggage (night 20 / 21.10)" lamie sie na 2 wiersze. | Zmienic nazwe grupy MCM na "Camp and baggage". Przejrzec, czy inne grupy nie maja dat w nazwie. |

### Zespol: karty-pasek-gora (Card5.cs, CampMenuCard619.cs, MapBarSkin623*.cs, MenuOverlaySkin623*.cs)

| # | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| P1 | K (4/4) | gora623p-osada | W podmenu (Smithy) prawy panel notabli to pusty jasny pergamin 960x145. W Town ten sam panel ma 6 portretow. | MenuOverlaySkin623.cs: przy pustej albo niewidocznej liscie notabli chowac tlo albo zwezac je do tresci. Sprawdzic, czy tlo jest pod lista, a nie nad nia. |
| P2 | D (4/4) | karta5-*, gora623p-osada, bk-gildia | Karta osady i gorna nakladka maja jasny pergamin 623 z cienka listwa. Brakuje ramy zelazo/mosiadz z p.3 projektu. Herb z dwiema flagami wyglada jak clipart. Obraz w cienkiej linii. Krotkie menu zostawia ~300 px pustki. | Card5.cs (i dla spojnosci CampMenuCard619.cs): rama 12 px zelazo+mosiadz z kutymi narozami, pergamin B, obraz w ramce z faza, kartusz nazwy, herb wlasciciela. Wysokosc karty wg tresci albo rycina w sepii na dole. Gora w materiale paska dolnego: skora, dolna mosiezna listwa, cien. |
| P3 | K? (1/4, do sprawdzenia) | wszystkie widoki mapy | Jedna soczewka uznala dolny pasek za niezmieniony. -off nie wylacza MapBarSkin623, wiec para zdjec tego nie rozstrzyga. Pasek nie wyglada jak dol makiety B-krolestwo. | Sprawdzic w logu stan MapBarSkin623 (_applied/_dead/_mcmBroken). Potem zrownac MapBarSkin623.Assets z dolem makiety B. |
| P4 | M (1/4) | karta5-menu-srodek-town_wait_menus | Dymek zaslania wiersz "Your gold". | Dymek pozycjonowac poza karta. |

### Zespol: nowa-skorka

| # | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| N1 | D (4/4) | menu-glowne | Menu ROT identyczne z -off: szaro-niebieski pas, pomaranczowa poswiata. To pierwszy ekran gry. | Skorka InitialScreen: pas skory z zelazna listwa i kutymi narozami, wersaliki w kolorze kosci/zlota bez poswiaty, hover z mosiezna kreska, logo na kartuszu. |
| N2 | D (4/4) | bk-gildia, bk-kultury, bk-religie | Okna BannerKings sa bez zmian poza X: rozmyty jasny pergamin, zakladki-duchy, bialy tekst z czarnym obrysem, zolty na zoltym. Trzecia kolumna kultur jest ucieta. | Skorka okien BK (wzor ScreenSkin624.Kit) albo podmiana pedzli BK w warstwie: rama 12 px, pergamin B, zakladki z makiety, akcje jako przyciski B, liczby #3f6b2a/#8e2a1a. Kolumny w masce z suwakiem poziomym. |
| N3 | S (4/4) | bk-postac-wiara | Popup wyboru postaci: imiona przyciete przez nastepny rzad, puste kafle, inna rama. | Sprawdzic, czy kafel urosl przez nowa rame z warstwy (wtedy poprawka w globalnej). Jesli nie: komorka o linie wyzsza albo wielokropek w imieniu, w pustym kaflu sylwetka, rama B. |

### Zespol: autotest

| # | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| A1 | D (4/4) | bk-religie, bk-postac-edukacja, kampania-szybkie-info, bk-rod-domena, kampania-powiadomienie, bk-postac-wiara | Zdjecia pokazuja nie ten widok: religie to mapa z dymkiem, edukacja = postac, szybkie-info = baner, domena pusta, wiara = popup zamiast zakladki Faith. | Poprawic klikniecia (Education/Faith, religie BK, szybkie info, Fiefs), czekac na zaladowanie, sprawdzac, ze obraz sie zmienil. Zdjecia powtorzyc. |
| A2 | S (4/4) | menu-glowne, mcm-*, kampania-krolestwo-armia | Na UI leza logi: CrashScribe, RBM, czerwony UIExtenderEx "Failed to apply extension" (DiplomacyPanel), wiadomosci kampanii. | Przed zdjeciem InformationManager.Clear i odczekac. Sprawdzic, czy blad DiplomacyPanel pojawia sie tez w logu z -off. |
| A3 | M (3/4) | bk-start-kampanii, kampania-opcje-kampanii, kampania-krolestwo-armia, karta5-menu-lewo-town, gora623p-osada | Tooltipy i banery zaslaniaja tresc. Widac tez gasnacy prostokat po tooltipie. | Przed zdjeciem kursor poza okna i odczekac koniec animacji. |
| A4 | M (1/4) | edukacja, wiara, szybkie-info, karta5-*, okienka, mcm-armoury/inny-mod | Czesc widokow nie ma pary -off. | Robic pare -off do kazdego widoku. |

## 3. 10 najwazniejszych zmian (najwiekszy wzrost sredniej)

1. **Komplet przyciskow B w GlobalSkin299 (G3+G11+G15):** objac wszystkie warianty Done/Cancel/Save/Load/Delete/Accept/Confirm (zielone, czerwone i oliwkowe z gry, Clan/Encyclopedia/SaveLoad/Options-large/ROT). Ustalic hierarchie glowny/drugorzedny/niszczacy (wosk #8a1a14) i marginesy popupu 16 px. Dotyczy ~14 widokow.
2. **Kartusz tytulu zamiast plaskiej zoltej tabliczki (G4):** osobne pedzle dla tytulu ekranu i naglowka popupu. Ciemny mosiezny kartusz 40-48 px osadzony na ramie, kamienny luk zastapiony zelazem albo ukryty. Dotyczy 8 widokow: opcje, zapisy, MCM x3, opcje kampanii, armia.
3. **Wiersze list, naglowki kolumn, selektory i pola edycji w materiale B (G5+G7+G12):** znika kamien gry i czarne plyty z zapisow, armii, okienka-lista, MCM i opcji kampanii, a z nim zolte pole Search.
4. **Edytor postaci i herbu bez regresji (G1+G2+G8):** panel w marginesach oryginalu, wiec wraca pasek narzedzi. Suwaki w wysokosci oryginalu i matowym mosiadzu, wiec podpisy sa cale. Kafle i Banner Builder w skorze. Usuwa jedyne krytyczne usterki, ktore zabieraja funkcje.
5. **Ekran Rodu na zasobach B (E1+E2+E4):** rama zelazo/mosiadz, pergamin B, kartusz imienia, Done B w pasku. Naprawiona pusta Domena (BK Demesne bez Frame1Brush) i arkusz dla Court. Trzy widoki ze srednia od 2.25 do 5.5.
6. **Skorka okien BannerKings (N2+N3+G14):** gildia, kultury, religie i popup postaci z rama B, zakladkami z makiety i pergaminem B. Mniejszy X na narozu. Cztery widoki po ~4.25.
7. **Skorka menu glownego (N1):** pierwszy ekran gry, srednia 3.5. Pas skory z zelazem, napisy bez pomaranczowej poswiaty, hover mosiezny.
8. **Karta osady i gorna nakladka w materiale B (P1+P2, potem P3):** schowany pusty panel notabli, rama 12 px zelazo/mosiadz, pergamin B, karta wysoka wg tresci, gora w materiale paska. Sprawdzic tez zgodnosc MapBarSkin623 z dolem makiety B. Dotyczy ~6 widokow mapy.
9. **Zaznaczenia, zakladki, tooltipy i panel MCM bez plastiku (G6+G9+G10+G13):** zamiast pomaranczu mosiezna listwa, jeden ksztalt zakladki opcji, panel za ustawieniami MCM, tooltip na pergaminie B.
10. **Ekran Postaci na zasobach B i nowe zdjecia (E3+A1+A2+A3):** matowy Cancel, Done nad paskiem, cale Party Role, perki w ramie. Do tego poprawione kroki autotestu (Education/Faith/religie/szybkie info/Fiefs), czyszczenie logow i kursora oraz para -off do kazdego widoku. Bez nowych zdjec 6 ocen jest zanizonych albo niewiarygodnych.

**Srednia ogolna: 5.09 / 10**
