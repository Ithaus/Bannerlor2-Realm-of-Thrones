# Raport rundy 5 (wf_10696119-073)

### glob-uklad
**Raport 299r5-glob-uklad: poprawki po recenzji (commit 6d12d923 na galezi w-toku/b299r5-glob-uklad)**

Build Release przechodzi z 0 bledow. Gry nie uruchamialem, nic nie wgrane. Zmiany sa tylko w `Armoury/src/GlobalSkin299.Layout.cs` i w `CHANGELOG.md`.

**Usterki R4 (stan po poprawkach):**
- **Zrobione:** R4-1, R4-2, R4-3, R4-9.
- **Czesciowo:**
  - R4-4: brak naglowka MEMBERS, znaku wodnego i dymka powodu nieaktywnego Done.
  - R4-5: '+' w MCM idzie do ramy tylko wtedy, gdy wystaje poza nia. Separator nadal ma wysokosc widzetu, a nie 1 px.
  - R4-6, R4-8.
  - R4-7: werbunek ma ok. 92% wysokosci zamiast max 90%, brak jednego wzoru pasa.

**Punkty recenzji:**
1. Zrobione. Ikona bez napisu jest rogiem tylko, gdy wystaje poza rame. Kotwiczy sie do ramy, przy ktorej ja znaleziono, a nie do najwiekszej w zasiegu.
2. Zrobione. Luka pod naglowkiem dla stalej wysokosci przesuwa liste wedlug wyrownania (Top -d, Center -d/2, Bottom 0).
3. Zrobione czesciowo:
   - zostal tylko gradient `character_creation_scroll_gradient`, ktory gra kladzie na dole list (sprawdzone w prefabach BK);
   - zanik pokazuje sie tylko, gdy lista nie jest przewinieta do konca;
   - gdy tekstura nie jest wczytana, zaniku nie ma.
   Wlasny gradient w kolorze pergaminu musialby zrobic glob-material.
4. Zrobione. Rama do pasa akcji rozciaga tylko warstwy o tym samym prostokacie co rama (+-3 px) i plotno `standart_popup`.
5. Zrobione. Ekran pelny z opakowania filmu tylko dla ekranow: Option, SaveLoad, BannerEditor, BannerBuilder, CharacterCreation, FaceGen, Barber, MCM, ModOption. Inne trafiaja do logu jako "ekran spoza listy".
6. Zrobione. Napis w przycisku nie jest juz tytulem. Kasowana jest tylko tabliczka `tabbar_long`/`tabbar_standart`, jesli rozni sie od tabliczki z napisem.
7. Zrobione. Chowany jest tylko film paska mapy (Id MapBar, InfoBarWidget, MapBarScreenCenterScopeTarget). Gdy u dolu zostaje inna nakladka, granica sie nie zmienia.
8. Niezrobione: stala 14 px linii frame_9 w VisB i PopupCanvas trzeba uzgodnic z glob-material.
9. Zrobione: doc-komentarz NotifLines przeniesiony nad metode, komentarz BarsTick poprawiony.

**Do sprawdzenia na zdjeciach R5:**
- kampania-armia: reset i ikony na miejscu, tlo paneli nie wchodzi pod przyciski;
- mcm: '+' przy 'Mods' (moze zostac na krawedzi), luka pod naglowkiem;
- kampania-opcje-kampanii: zanik albo jego brak, gdy tekstura nie jest wczytana;
- options, zapis, herb-edytor: jeden kartusz; w logu szukac "ekran spoza listy";
- osada-wybor-oddzialu: tlo do pasa akcji;
- okna na mapie: dziennik czatu widoczny, pas akcji nad nim.

**Ryzyka przy scalaniu:**
- Gdyby glob-material zmienil rame frame_9 (Extend albo linia 14), pas akcji i plotno moga sie rozjechac.
- Mapa-nakladki: MapBarSkin623 chowa korzen warstwy, a ja chowam film paska. Trzeba sprawdzic, czy `_bgCentre` nie zostaje.
- Zanik zalezy od kategorii sprite'ow General\CharacterCreation. Na mapie moze go nie byc.
- Jesli nazwa ekranu CharacterCreation albo BannerBuilder sie nie zgadza, te ekrany straca naglowek, belke i arkusz.

Skrypty poprawek: `C:\Users\GAME\AppData\Local\Temp\claude\5d18f27799668334\2222e53b-fb65-4938-a151-964fb4f31af4\scratchpad\b299\r5-glob-uklad\fix1.py`, `fix2.py`, `fix3.py` (ten sam katalog).

### glob-material
Recenzja paczki glob-material jest poprawiona, commit 4b4f57ab na galezi w-toku/b299r5-glob-material. Build Release ma 0 bledow, atlas przegenerowany skryptem gen_globalna.py (232 sprite'y). Gry nie uruchamialem, nic nie wgrane.

**Punkty recenzji:**
- **p.1 podpis zwoju - zrobione.** Wraca jasny napis Galahad #EAD6A2 bez obrysu, na plytce gry 27%. Ciemny #3A2A18 bez plytki lezal na ubraniu i mapie (ok. 1:1). Jasny jest czytelny z medalionem i bez niego, wiec nie zalezy juz od glob-uklad.
- **p.2 medalion - zrobione.** `Arm299\scroll_medal` to teraz sama rama (zelazo 3 px + mosiadz 2 px) z przezroczystym srodkiem. Instrukcja w CHANGELOG poprawiona: medalion idzie jako dziecko AnnouncerImageIdentifier (indeks 0, StretchToParent), nie do LayoutListPanel.
- **p.3 kopia pedzla - zrobione w kodzie, niesprawdzone w grze.** Zmiana idzie tez na kopie pedzla zywego widzetu podpisu, z cofaniem. Przelaczenie MCM w trakcie kampanii powinno dzialac od razu.
- **p.4 uchwyty paskow przewijania - zrobione.** Mosiezny pret jak w uchwytach suwakow: Scrollbar.Vertical.Handle, `Arm299\scroll_handle(_hover)` i scroll_button_9.
- **p.5 numery i zwyciestwa w rankingu - nie.** To napisy bez wlasnego pedzla, czyli na pedzlu domyslnym gry. Jego zmiana zmienilaby kazdy taki napis w calej grze. Do zrobienia przez prefab rankingu.
- **p.6 kafle godel - czesciowo.** Symbol to obrazek gry bez pedzla (jasny tan, alfa 0.8), wiec koloru #EAD6A2 nie da sie ustawic. Kafel przyciemnilem do #26170c dla wiekszego kontrastu.
- **p.7 drobne:**
  - opis `tile_dark` poprawiony;
  - przelacznik nieaktywny i zaznaczony nadal pokazuje puste pole, jest tylko opisany w CHANGELOG (pole do odczytu robic warstwami Checkbox.Empty/Full);
  - nieaktywne przyciski gry dalej sa przyciemnionym zwyklym obrazkiem, nie `btn_disabled`.

**Do sprawdzenia na zdjeciach w grze:**
- kampania-szybkie-info: podpis, takze po przelaczeniu MCM w trakcie gry;
- kampania-herb-edytor: kontrast symboli na ciemnym kaflu;
- dipl-nadanie-lenna i lista MCM: mosiezne uchwyty;
- osada-ranking-turniejow.

**Ryzyka przy scalaniu:**
- Atlas trzeba przegenerowac skryptem `gen_globalna.py`, nie scalac plikow PNG.
- glob-uklad musi wpiac medalion wedlug nowej instrukcji. Stara (pierwsze dziecko LayoutListPanel) zepchnie portret w bok.
- Kod czyta prywatne funkcje glob-uklad (FindNotif, FindChildId z GlobalSkin299.Layout.cs). Zmiana ich nazw zepsuje build.
- scroll_button_9 jest uzywany szeroko (Standard.ScrollablePanel), wiec mosiezny uchwyt pojawi sie we wszystkich listach.

Symulacje sa w C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/b299/r5-glob-material/sym2-zwoj.png, sym2-lenna.png i sym2-herb.png.

### nowe-skorki
Paczka nowe-skorki: poprawki po recenzji. Commit 4dcb1d9e na galezi w-toku/b299r5-nowe-skorki, build Release 0 bledow. Gry nie uruchamialem, nic nie wgrane. Zmiany tylko w plikach zespolu i na koncu CHANGELOG.md.

**Usterki R4:**
- **R4-17:** zrobione. Daty to RichText i rozmiar pisma nie dzialal bez odswiezenia; teraz po `FontAll` jest `RtFontRefresh`. Liczba "od" stoi do prawej, "do" do lewej, obie przy ikonie (problemy 1 i 2 z recenzji).
- **R4-18, R4-20, R4-23:** zrobione w e0059562, teraz bez zmian.
- **R4-19:** zrobione. Nieaktywny Gift ma szarszy kolor tabliczki i pelny napis. Kontrast policzylem na obrazku przycisku: aktywny 8,5:1, nieaktywny 3,7:1. Stary komentarz przy `BtDisTint` poprawiony.
- **R4-21:** zrobione w kodzie. Pas menu (menu_strip) jest jasniejszy (srodek #2A1D14) i ma widoczne ziarno skory. Porownanie starego z nowym: C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/b299/r5-nowe-skorki/strip_cmp.png
- **R4-22:** zrobione w kodzie, w grze niesprawdzone. Ksiega chowa juz tylko wlasny dymek, cudzych dymkow gry i modow nie zamyka. Wysokosc listy liczy sie z prawdziwej wysokosci pierwszego wiersza, mierzonej po pierwszej klatce. X ma dalej 26 j.; "12 px" przyjalem jako odstep od brzegu okna i tyle teraz wynosi.
- **Drobne:** przyciski dziennika uzywaja 9 gotowych nazw obrazkow, bez skladania napisow co klatke.

**Do sprawdzenia na zdjeciach z gry:**
- wojny ROT: daty 14 px przy ikonie, jedna nazwa na pole;
- Gift nieaktywny: szary, z czytelnym napisem;
- menu glowne: faktura pasa i hover;
- ksiega BEE: ostatni wiersz caly, X 12 j. od rogu, dymek na Depot (nie wiadomo, czy wiersz w ogole lapie najechanie myszy);
- dziennik zwiniety i rozwiniety;
- kartusz "A RAVEN ARRIVES", tabliczki stron barteru 16 j. od gory, "Click to continue" w pasie panelu.

**Ryzyka przy scalaniu:**
- Skin299New.Conv.cs wola `ScreenSkin624.ChBSerif` z pliku zespolu s624-postac-port. Jesli tam zmieni sie nazwa albo podpis, scalenie sie nie zbuduje, wiec po scaleniu trzeba sprawdzic build.
- `RtFontRefresh` siega do ukrytego pola gry `_lastFontBrush`. W innej wersji gry tylko wpisze uwage do logu, nic sie nie wywroci.
- Pomiar wiersza ksiegi zmienia wysokosc listy dopiero w drugiej klatce. Moze byc widoczne jedno mrugniecie.
- Na koncu CHANGELOG.md beda konflikty z innymi zespolami; wystarczy zostawic wpisy wszystkich.

### misja
Poprawki po recenzji sa w commicie 739aef12 na galezi w-toku/b299r5-misja (na 83562086). Build Release ma 0 bledow. Gry nie uruchamialem i nic nie wgralem, wiec wszystko ponizej trzeba jeszcze sprawdzic testem z bitwa (bieg-bitwa.ps1 -Battles).

**Usterki R4:**
- **R4-25, zbroja: zrobione w kodzie** (recenzja p. 1). RBM nie przechowuje liczb w PlayerArmorStatusVM, tylko kolory. Dlatego licze wartosc tak samo jak RBM: z wyposazenia postaci gracza, ModifyArmor(100), co 0,25 s. Kolory:
  - pusty slot: kosc w alfie 0,4;
  - 100 i wiecej: #ead6a2;
  - 90-99: #c9a46a; 80-89: #a8833e; 70-79: #9a5a2e;
  - krew #8e2a1a tylko przy 1-69.
  Bez postaci gracza albo po bledzie wraca stara mapa kolorow RBM.
- **R4-27, paski nad glowami: zrobione** (p. 3 i 4). BAR_HEIGHT 36 -> 66, czyli ok. 5-6 j. na pasek. Rama UnitFrame299 co klatke bierze alfe paska zycia.
- **R4-30, tablica: czesciowo.**
  - Done po bitwie bez pedzla Arm299.Button.Primary dostaje z powrotem pedzel gry (nowe Rec.RestoreBrush, p. 2).
  - Animacje gry (BattleRewardsList 0,6 s, BannerContainer 0,45 s) sa wylaczone na widzetach, ktore ukladamy (Rec.PutVisDef, p. 5). Wylacznik MCM przywraca animacje i wartosci koncowe stanu, a nie te z polowy animacji.
  - Nowa plakietka key_pill 120x32 j. z 9-slice (p. 6).
  - btn_retreat to teraz osmiokat w mosieznej obwodce.
  - Na arkuszu zamiast kraty rombow przy ramie sa dwie tloczone linie, wiec 9-slice nie tnie wzoru (p. 7).
  - Proporce z herbem dalej ukryte, nie pokazane.
- **R4-24: nie ruszane.** Zielony kwadrat nadal niepotwierdzony, bo log obejmuje tylko filmy z napisem "Stamina".
- **R4-26, R4-28, R4-29:** bez zmian, w recenzji byly zrobione.

**Do sprawdzenia na zdjeciach z gry:**
- ikony zbroi: bez zbroi (blade, bez czerwieni), w pelnej zbroi, w zuzytej;
- grubosc paskow nad glowami w 4K, w tym czy 66 nie jest za grube z bliska;
- brak ciemnych prostokatow przy zanikaniu paskow;
- tablica przy otwarciu nie skacze;
- Done po bitwie z warstwa globalna wylaczona;
- konce plakietki "Show Cursor";
- pas y1060-1080 i zielony kwadrat (R4-24).

**Ryzyka przy scalaniu:**
- Klasa Rec (Skin299Mission.cs) dostala RestoreBrush, PutVisDef i slownik _vdefs. Sa tylko w plikach misji.
- Generator misja.py nie daje identycznych bajtow przy kazdym uruchomieniu. Karty, order_tile i troop_card* wyszly inne, wiec cofnalem je do wersji z repo. Zmienione obrazki to tylko sheet, btn_retreat(_h) i nowy key_pill.
- Paczka dalej zalezy od stylB_core.py zespolu "karty" i od nazw pedzli glob-material.

Skrypty edycji i podglad grafik sa w C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/b299/r5-misja/ (ed_armor.py, ed_board2.py, ed_py2.py, mont2.png).

### bk-dipl
Recenzja paczki bk-dipl: poprawki w commicie 04aa105c (galaz w-toku/b299r5-bk-dipl). Build Release ma 0 bledow, nowych ostrzezen w moim pliku nie ma. Gry nie uruchamialem, wiec ponizszego nie widzialem jeszcze w grze.

**Punkty recenzji:**
- **1 (R4-33): recenzja sie myli co do kierunku, naprawa inna.** Na zdjeciach r4 (tez -off) kolejnosc jest odwrocona: dziedzice na gorze, HEIR pod portretem, w Karierze "0" nad "Points Gain". W tej grze VerticalBottomToTop kladzie pierwsze dziecko na dole, wiec PutSibling dawal paski na gore. Usunalem PutSibling. Zamiast tego Realm i Kariera ukladaja sie teraz od gory, z zapisem i cofaniem przy wylaczniku MCM. Paski wladzy, legitymacji i zmeczenia sa nad SUCCESSION, a naglowki nad trescia.
- **2:** napis nieaktywnego przycisku ma teraz kolor kosci z alfa 0,75. Symulacja daje kontrast ok. 3,5:1: `C:\Users\GAME\AppData\Local\Temp\claude\5d18f27799668334\2222e53b-fb65-4938-a151-964fb4f31af4\scratchpad\b299\r5-bk-dipl\dis-kosc.png`.
- **3:** okno religii rozpoznaje sie po herbie w kartach i dostaje kartusz "Choose Your Faith".
- **4 (R4-32): czesciowo.** Status kontraktu jest przy gornej ramie, a LEVY / PROFESSIONAL maja naglowek nad postacia. Nie zrobione: skrzynka do tresci i opis w kolumnie 900 j. (zostaje kod z r4).
- **5 (R4-31): nie ruszone poza zanikiem** – brak marginesu 24 j., pelnych wierszy i suwaka tylko przy przepelnieniu.
- **6:** srodek drzewa liczony dopiero, gdy suwak ma zakres; wczesniej BkRetry.
- **7:** pusty klocek lewej kolumny zmniejszony do 240 j. (700 + 240 = 940) w Culture i Titles.
- **8:** krag projektu wsi ukryty tylko przy pustym SpriteCode.
- **9:** Leave jest przyciskiem wtornym (skora), pasek sil ma pelna alfe. Nakladajace sie ikony nie zrobione.
- **10:** w darowiznie dotad nie lapalismy przyciskow (to Standard.TriplePopupCloseButtons). Teraz Accept jest glowny, Cancel wtorny, odstep od Resetu 16 j.
- **11 (R4-34): bez zmian.**
- **12:** komentarz poprawiony. Reczne poprawki XML nie sa przeniesione do `gen_bk_parch.py`, bo `tools/bk624` jest poza moim zakresem plikow.

**Do sprawdzenia na zdjeciach:**
- bk-krolestwo: kolejnosc od gory i paski nad SUCCESSION.
- bk-krolestwo-kariera: czy nic nie wychodzi pod rame.
- Change Fascination nieaktywny.
- start kampanii i okno religii (kartusz).
- drzewo tytulow na srodku.
- projekt wsi z obrazem i bez.
- dipl-darowizna (czy Cancel/Accept nie sa za waskie) i dipl-buntownicy.
- dol okna kultur.

**Ryzyka:**
- Przelaczenie kierunku stosow dotyczy tylko RealmScrollablePanel i CouncilScrollablePanel z CharacterTableauWidget (Kariera). Demesne, Laws i Court sa nadal odwrocone.
- Przyciski TriplePopupCloseButtons skorkuje tez warstwa globalna (glob-material), wiec moga sie nadpisywac.
- Regeneracja `gen_bk_parch.py` skasuje reczne poprawki XML.
- Hipoteza o warstwie popupu malzenstwa (BkMapLayer) nadal niesprawdzona.

Zmienione pliki:
- `C:\Users\GAME\AppData\Local\Temp\claude\5d18f27799668334\2222e53b-fb65-4938-a151-964fb4f31af4\scratchpad\r5-bk-dipl\Armoury\src\Skin299New.Bk.cs`
- `C:\Users\GAME\AppData\Local\Temp\claude\5d18f27799668334\2222e53b-fb65-4938-a151-964fb4f31af4\scratchpad\r5-bk-dipl\Armoury\GUI\Prefabs\Arm624BkCultureTabWindow.xml`
- `C:\Users\GAME\AppData\Local\Temp\claude\5d18f27799668334\2222e53b-fb65-4938-a151-964fb4f31af4\scratchpad\r5-bk-dipl\Armoury\GUI\Prefabs\Arm624BkTitlesWindow.xml`
- `C:\Users\GAME\AppData\Local\Temp\claude\5d18f27799668334\2222e53b-fb65-4938-a151-964fb4f31af4\scratchpad\r5-bk-dipl\CHANGELOG.md`

### s624-druzyna-ekw
Wszystkie zasadne punkty recenzji naprawione poza czterema: okazja-loot, napis Discard, pusty popup przy 1 wierszu i odstep przed kolumna # (szczegoly nizej). Build Release ma 0 bledow, commit ea680056 na galezi w-toku/b299r5-s624-druzyna-ekw. Gry nie uruchamialem, w grze nic nie sprawdzone, nic nie wgrane.

**Stan usterek R4:**
- **R4-39, R4-45:** zrobione w poprzednim commicie, bez zmian.
- **R4-43 zrobione:**
  - Herb pustej listy przyciety do 520x292 px, nie jest juz splaszczony.
  - Kreski pustej sekcji maja teraz 260 j. szerokosci i przerwe 132 j., wiec dluzsze tlumaczenia "Empty" mieszcza sie miedzy nimi.
- **R4-40 zrobione:**
  - Napis MOUNT chowa sie w trybie Stealth razem z koniem, sprawdzane co klatke.
  - Doszedl slot Discard: pole z podwojna linia w pustej liscie Discard. To linia ciagla, nie kreskowana jak w makiecie, bo kreski rozciagniete na caly panel bylyby nierowne.
  - Nowe ikony zakladek: kapelusz z piorem i glowa w kapturze z peleryna.
- **R4-41 zrobione:** pole Search bez plamistego szumu i bez pasa cienia w polowie wysokosci.
  - Odstep przed kolumna # zostawilem. Wedlug kodu tekst konczy sie 18 j. przed #: 12 j. przerwy w InvNameGap i 6 j. zapasu. Recenzent liczyl tylko te 6 j.
- **R4-42 czesciowo:**
  - Zanik jest teraz takze u gory obu list (Druzyna i Ekwipunek).
  - Przewijanie ustawia wiersz pod przypietym naglowkiem TROOPS/PRISONERS.
  - Panele sa >= 24 j. nad pasem takze bez pasa komponentu (pomiar Cancel/Done).
  - Okazja-loot nie ruszalem. Na zdjeciu kartusz PARTY zaslania pasek ReShade, wiec przesuniecie tresci o 56-64 j. zepsuloby zwykly widok.
- **R4-44 czesciowo:** zanim gra policzy uklad, popup zostawia miejsce na etykiety zmian, wiec naglowek na nie nie wejdzie. Pustka ok. 130 j. przy 1 wierszu zostaje, bo zadanie wymaga minimum 3 wierszy.
- **Drobne:** IsWarned jest zapamietywane osobno dla kazdego typu napisu. Klucz {=arm299r5dsc} dalej bez tlumaczenia: mod nie ma zadnych plikow jezykowych.

**Do sprawdzenia na zdjeciach z gry:**
- proporcje herbu w pustej liscie,
- MOUNT po przelaczeniu na Stealth,
- zanik u gory przewinietej druzyny i czy wiersz pod TROOPS nie jest uciety,
- pole Discard w pustej liscie,
- ikony zakladek strojow,
- X popupu Upgrade,
- ramki miniatur w porcie (powinny byc jak przed ta paczka).

**Ryzyka przy scalaniu:**
- Ramka miniatur Druzyny i Ekwipunku ma osobny klucz `party/thumb_rim_b`. Stary `party/thumb_rim` jest jak w rundzie 4, wiec port (zespol s624-postac-port) sie nie zmienia.
- Zaleznosci od CharacterB.cs i Kit.cs bez zmian; dochodzi `FindCloseButtons` z ScreenSkin624.Room.cs.
- `PtSnapWatch`, `PtFade` i `PtFadeRec` maja nowe parametry z wartosciami domyslnymi, wiec stare wywolania dzialaja. `_ptFades` miesci teraz do 8 zanikow.
- `PtCapsFont` nadal zmienia kroj wszedzie, gdzie jest wolany.
- Atlas party jest w calosci przegenerowany i ma 48 obrazkow.

Podglady grafik:
- C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/b299/r5-s624-druzyna-ekw/podglad_r5b.png
- C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/b299/r5-s624-druzyna-ekw/podglad_r5c.png
- C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/b299/r5-s624-druzyna-ekw/sym_ekw.png (nalozone na zdjecie z gry)

### s624-postac-port
Raport po poprawkach (commit 9732eac1 na galezi w-toku/b299r5-s624-postac-port, katalog C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/r5-s624-postac-port). Build Release: 0 bledow. Gry nie uruchamialem.

**Bledy z recenzji:**
1. **Preciki perkow (krytyczny): naprawione.** Wszystkie preciki leza teraz w jednej naszej nakladce na liscie perkow (indeks 0, czyli pod tarczami). Nakladka wchodzi raz, przed petla po perkach, wiec indeksy perkow juz sie nie przesuwaja. Klucz precika bierze sie z tozsamosci gornej tarczy. Preciki perkow innej umiejetnosci sa zdejmowane. Wrocila oszczednosc z r4 (wpis `m.Key=-1` usuniety). Kontener gry `CharacterDeveloperPerksContainerWidget` bierze tylko `PerkItemButtonWidget` - sprawdzilem w dekompilacji.
2. **Podpis klasy w porcie: naprawiony.** PY -54, czyli podpis zajmuje dol-54..dol-36, nad nazwa statku.
3. **ClipContents: bez zmiany zachowania.** Cechy sa podniesione o clipDy, a lista rol ma stala pozycje (_bSB-58). Kolumna nic nie traci, wiec dodalem tylko ograniczenie clipDy do 151, zeby MarginTop nie byl ujemny.
4. **R4-51: zrobione.** Wspolny pergamin #dac18b, srednia postacB #dac08c (cel #d9c08a-#e3cd9a). Brush nic nie przyciemnia (BBuild nie ustawia koloru ani alfy).
5. **Niskie: zrobione.**
   - Faith: napis gry z wiara jest ukryty, a jego tekst idzie do linii opisu, wiec nic sie nie powtarza.
   - Herb: przy tym samym imieniu w roznych rodach herbu nie ma, imie z tytulem tez jest rozpoznawane.
   - `_portSel` usuwa martwe wpisy.
   - Rama wyboru bierze alfe miniatury.

**Stan usterek:**
- R4-46: zrobione.
- R4-47: zrobione w kodzie.
- R4-48: czesciowo. Nie ma pelnych rzedow ani nazw z wielokropkiem.
- R4-49: czesciowo. Lista postaci dalej zaslania kartusz.
- R4-50: czesciowo. W panelu czesci zostalo ok. 120 j. pustki.
- R4-51: zrobione.

**Do sprawdzenia na zdjeciach z gry:**
- postac-perk: po jednym preciku na pare, takze po zmianie umiejetnosci (liczba dzieci PerksList = perki + 1).
- Miniatury portu: klasa nad nazwa i czy nie wchodzi na rysunek statku.
- postac-role: dol kolumny.
- Pergamin: jasnosc na wszystkich ekranach 624 i na kartach (te same pliki).
- Faith: linia opisu i herby.

**Ryzyka przy scalaniu:**
- Pliki binarne atlas.png i sheet_fill4k.png (Ekrany624/6_leather_iron) sa wspolne. Przy konflikcie trzeba je wygenerowac od nowa: `ekrany.py shared`, z `PARCH_B = '#dac18b'`.
- Jasniejszy pergamin zmienia tez wyglad kart (Card5 bierze sheet_fill4k) i ekranow innych zespolow 624. Trzeba to zglosic zespolom karty, druzyna-ekw, rod-kuznia i krol-encyk.
- CHANGELOG: dopisalem linie z koncem LF w pliku CRLF.

### s624-krol-encyk
RAPORT 299r5-s624-krol-encyk, poprawki po recenzji (commit f45cccbc na galezi w-toku/b299r5-s624-krol-encyk)

Build Release przechodzi z 0 bledow, w trzech plikach nie ma juz znakow sterujacych. Gry nie uruchamialem, niczego nie wgrywalem. Zmienione pliki: Armoury/src/ScreenSkin624.Kingdom.cs, ScreenSkin624.Encyclopedia.cs, ScreenSkin624.Quests.cs i wpis w CHANGELOG.md.

**Punkty recenzji:**
- **Zrobione:**
  - pkt 1: pasek postepu zadan. Kamien w stylu Disabled jest pustym lozyskiem (bar_empty), reszta ochra.
  - pkt 2: bajty 0x08 zamienione na `\b`. Nazwa `Arm299\btn_destructive` jest juz poprawna, a grafika globalna przycisku Leave Kingdom moze sie wlaczyc.
  - pkt 3: zanik nad stopka encyklopedii rysuje sie nad trescia (ostatnie dziecko i RenderLate). Ma szerokosc najszerszego okna przewijania i pomija ciemna kolumne bohatera.
  - pkt 4: herby stron dyplomacji maja najwyzej 2 rzedy. Kolumn jest co najmniej polowa herbow, komorka i herb zmniejszaja sie najwyzej do 0,5.
  - pkt 5: kartusz z nazwa krolestwa pisany wersalikami.
  - pkt 6: kafel osady bez szkicu znow jest ukryty, drzeworyt zamku usuniety.
  - pkt 7: INFO w klanach bierze wartosci po kolumnie strzalki sortowania (Id plus polozenie), listy sa statyczne.
  - pkt 8: EncLightSweep zostawia jasny napis na naszych ciemnych plytach i ubranych przyciskach (bez pergaminowego btn_parch).
  - pkt 11: tytul zadania stoi 24 j. od linii ramy, tresc idzie za nim.
- **Czesciowo:** z-order ImageIdentifier z R4-53 nie jest zrobiony.
- **Nie zrobione:**
  - pkt 9: przeskok przyciskow po intro i po okolo 1 s.
  - pkt 10: tarcza pod portretem partii i komorki bez crest.

**Do sprawdzenia na zdjeciach z gry:**
- zadanie z czescia celow: czy segmenty roznia sie stanem; R4-58 tytul i tresc 24 px od ramy;
- Leave Kingdom z warstwa globalna (matowy btn_destructive);
- dyplomacja z ponad 10 rodami na strone;
- dol stron bohatera, jednostki i osady: zanik nad tekstem, nie na Skills;
- strona rodu bez szkicow osad: kafle ukryte, podpisy zostaja;
- INFO w klanach: poprawne podpisy przy liczbach;
- kartusz krolestwa wersalikami.

**Ryzyka:**
- Pomiary ukladu (INFO, zanik, margines tytulu) dzialaja od drugiej klatki, wiec przy pierwszym otwarciu moze byc jeden przeskok.
- Zalozylem, ze linia ramy arkusza zadan jest 16 j. od brzegu (jak EncFrameIn). Jesli rama q_right ma inny wciecie, tytul przesunie sie o kilka jednostek.
- Przy ponad 20 herbach na strone komorki dochodza do minimum, a wtedy grid moze wyjsc poziomo poza okno.
- Przy scalaniu: korzystam z GlobalSkin299.Named299 i IsOurs z galezi glob-uklad oraz z ChBSerif i PzLink z galezi postac-port. Nazwy sa bez zmian. W innych plikach poza moim zakresem tez sa bajty 0x08 (BattleSense.cs, InventoryLookTest.cs, PrisonGarrison621.cs, tylko w komentarzach), zostawilem je.

### s624-rod-kuznia
Raport z poprawek po recenzji, paczka 299r5-s624-rod-kuznia. Commit a9e1018e na galezi w-toku/b299r5-s624-rod-kuznia. Build Release przechodzi (0 bledow). Gry nie uruchamialem, nic nie wgrane.

**Punkty recenzji:**
1. **Zrobione (prawie w calosci).** Straz Finance robi najwyzej 3 przeglady na otwarcie ekranu, licznik zeruje sie w RodForget. `PositionXOffset=0` zostal bez zapisu, celowo: zapisana wartosc gry to 300 (start animacji), wiec przywrocenie wypchneloby kolumne za ekran takze przy wylaczonym wygladzie. Uzasadnienie jest w komentarzu w kodzie.
2. **Zrobione (R4-65).** Dodalem postfiks Harmony na ClanManagementVM.RefreshValues, RefreshCategoryValues i RefreshDailyValues. Wpina sie leniwie przy pierwszym otwarciu ekranu rodu (nie w OnSubModuleLoad). Po kazdym odswiezeniu VM idzie przeglad, najwyzej raz na 10 klatek. Kazdy przeglad buduje Finance bez wzgledu na zakladke i widocznosc kolumny.
3. **Zrobione (R4-61).** Gora listy zbroi BK liczy sie teraz z proporcji do wysokosci kategorii w jednostkach, tak jak dla broni. Mnozenie przez `c.K` usuniete.
4. **Czesciowo.**
   - R4-59: skrawek "s" przy x1880 to koncowka napisu "Pin stats" wystajaca spod siatki (porownalem z -off). Powinien zniknac razem z poprawionym ukladem siatki, sprawdzi to dopiero zdjecie.
   - Nie zrobione: medaliony pieczeci jak w Krolestwie (R4-64), strzalka zakladki Inne w osobnej kolumnie i checkbox B (R4-66), przesuniecie napisow ucinanych przez pasek trudnosci (R4-62).
5. **Zrobione.** `OverlayMethod` zmienia sie juz tylko na naszym klonie pedzla, wspolny pedzel gry jest nietkniety.
6. **Zrobione.** PropertyInfo `MaxedColor` jest zapamietany dla danego typu.
7. **Zrobione.** Gdy pomiar gornego rzedu FORGE sie nie uda, idzie dodatkowy przeglad w nastepnej klatce, najwyzej 2 na otwarcie. Dodatkowo co 0,5 s i tak jest zwykly przeglad.

Grafiki (`act_band`, `back_h`) nie przerabialem.

**Co sprawdzic na zdjeciach z gry:**
- FORGE: widac Orders (6), Free Build i Pin stats, nie ma skrawka "s".
- Zbroja BK przy skali UI innej niz 100%: "All Armour" w ramie, lista 16 j. pod nia.
- Rod: herb widoczny po przelaczeniu -off/on. Jezli tarcza jest nadal biala, przyczyna jest gdzie indziej, bo to dalej tylko wniosek z kodu.
- Finance na Members widoczny. W logu wpis "przebudowa Finance po odswiezeniu ClanManagementVM (metod: N)" z N > 0, a "Finance zniknal" najwyzej raz.

**Ryzyka przy scalaniu:**
- Nowa latka Harmony ma id `com.jeff.armoury.rod299r5`. Jezli inny zespol tez patchuje ClanManagementVM, latki sie nie kloca (to tylko postfiksy).
- Kod dalej zalezy od `ChBSerif` (zespol s624-postac-port) i od obrazka `fade_b` z atlasu globalnego (glob-material). Zmiana nazwy ktoregos z nich zepsuje build.
- Atlas rod zostal przegenerowany w poprzednim commicie. Inny zespol, ktory go przegeneruje, nadpisze 5 nowych obrazkow.
- Zmienione pliki to tylko ScreenSkin624.Clan.cs, ScreenSkin624.Forge.cs i CHANGELOG.md (wpis dopisany na koncu).

Zmienione pliki:
- C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/r5-s624-rod-kuznia/Armoury/src/ScreenSkin624.Clan.cs
- C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/r5-s624-rod-kuznia/Armoury/src/ScreenSkin624.Forge.cs

### karty
**Raport po poprawkach paczki karty (commit 849e6b9f, galaz w-toku/b299r5-karty): build Release 0 bledow, sprawdz.py 0 bledow, gra nieuruchamiana, nic nie wgrane.**

**Poprawki z recenzji:**
1. **Wylacznik B:** zrobione. Separator tysiecy w wierszach, zapis "Karda (Baratheon)" i puste stany kart dzialaja tylko w stylu B. Poza B wszystko jest jak przed runda 5.
2. **Wioska wroga (R4-74):** zrobione. Sprawdzilem kod: w grze zablokowane akcje sa widoczne jako wylaczone wiersze z powodem w dymku. Pusta karta na zdjeciu r4 to zdjecie autotestu bez rekordu wioski (log: "wierszy wyboru 0", menu town_wait_menus). Napis jest teraz neutralny. Tytul domu we wsi bierze nazwe wioski domu, bez "your village".
3. **Przyciski decyzji (R4-71):** zrobione, z jednym odstepstwem. Przy 1-2 przyciskach z dlugim napisem kazdy przycisk ma cala szerokosc. Przy 3-4 przyciskach przycisk ma 52 j., a napis idzie w 2 liniach (ok. 28 znakow), czyli nie w 1 linii, jak chce R4-71. Kazdy przyciety napis trafia do logu gry, a sprawdz.py (opcja --log) go wypisuje.
4. **Wysokosc wiersza opcji (R4-70):** wiersz ma najmniejsza wysokosc z szacunku liczby linii napisu, wiec nie spadnie do 44 j. nawet bez pomiaru tekstu. Zanik i suwak B na dole listy (okup, musztra): nie zrobione.
5. **Tabela "In short" (R4-74):** zrobione. Bierze tylko co najmniej 3 linie "Etykieta: wartosc" jedna za druga, a pojedyncze "Warning: ..." zostaja w tekscie.
6. **Herb (R4-67):** czesciowo. Pedzel Clan.TornBanner to tylko maska ksztaltu tarczy (plik pedzla w SandBox i ROT-Content), wiec nie zaslania herbu. Na herbach z dwukolorowym tlem godlo liczy sie teraz wzgledem obu kolorow tla, wiec mniej rodow dostaje herb krolestwa. Zdjecia z gry jeszcze nie ma.
7. **Ryciny (R4-72):** koszary narysowane od nowa: sala z cieniem, manekiny z workiem i tarcza, wlocznie oparte o kozly, cienie. Doszla nowa rycina czekania w miescie i zamku (brama, lawa z klepsydra). Sprawdzilem ja symulacja na zdjeciu karty The Eyrie. Rama zostaje bez zmian (ok. 7/10).

**Do sprawdzenia na zdjeciach w grze:**
- karta decyzji z 3-4 przyciskami i dlugim napisem;
- wiersze opcji z 2-3 liniami;
- odstep 24 j. nad paskiem dla stylow paska 6-9;
- karta Esc;
- herb na Sharp Point i Hook;
- rycina czekania (town_wait_menus) i koszar (zamek, barracks).

**Ryzyka przy scalaniu:**
- Uklad karty srodkowej korzysta z pomiaru paska zespolu mapa-nakladki.
- Pliki ArmCampCard5.xml i ArmEscapeMenu623.xml sa spoza wzorca ArmCard5*.xml (zaden inny zespol ich nie bierze).
- Na koncu CHANGELOG.md moze wyjsc konflikt z innymi zespolami.
- Nowy wpis "wait" jest w MenuCard622.Art299.cs i w karty_b4.py. Jesli inny zespol tez zmieni liste rycin, kolejnosc musi zostac zgodna.

### mapa-nakladki
Raport mapa-nakladki, dopracowanie po recenzji. Commit e2b16369 na galezi w-toku/b299r5-mapa-nakladki. Build Release: 0 bledow. Gry nie uruchamialem i nic nie wgrywalem.

**Punkty recenzji**
- **1. Kotwica dymka: zrobione.** Ukryty dymek kasuje kotwice. Kotwica liczy sie od nowa po przerwie dluzszej niz 150 ms albo gdy zmieni sie najechany widzet w warstwach lub na pasku.
- **2. Szerokosc wierszy: zrobione.** Sprawdzilem kod gry: gra ustawia wartosci w rzedzie jedna po drugiej, wiec wartosc nie przesuwa sie drugi raz. Szerokosc wiersza liczy sie teraz z samej tresci (nazwa + wartosc) i moze tez maleć. Wartosc konczy sie rowno z kreska.
- **3. Kreska wiersza: zrobione.** Wiersz ma teraz dwie czesci: tresc i pod nia osobna kreske 1 j. jednym kolorem, bez rozciaganej tekstury.
- **4. Cien: zrobione.** Miekki cien z 3 warstw w obu dymkach, 2 j. w lewo i w gore, 6 j. w prawo i w dol.
- **5. Pas naglowka: bez zmian.** Gra sama rozciaga pas na szerokosc listy, wiec poprawka nie byla potrzebna. R4-78 dostal za to wyrownanie kolumn: nazwy w jednej szerokosci, wartosci w jednej linii.
- **6. CardBoxes: zrobione.** Przejscie drzewa ma wlasny try/finally i limit 1500 widzetow. Bledy z tego miejsca nie licza sie juz do 20 potkniec, po ktorych dymki sie wylaczaja.
- **7. Spotkanie: zrobione.** HorizontalAlignment jest teraz zapisywany i przywracany po wylaczeniu.
- **R4-80 (MCM): zrobione.** Style 1-5 i ozdobniki sa opisane jako "retired - shows 6". Numery opcji zostaly, wiec zapisane ustawienia graczy dzialaja.

**Czego nie zrobilem**
- R4-75: ramka mosiezna 2 j. przy portretach, mini-pasek w panelu i gora kart przy y 0.
- R4-81: styl 7 i ujednolicenie materialow stylu 6.
- R4-82: zielone tabliczki z gry.
- Grafika paska 6. Puste kolo na symulacji to miejsce na tarcze slonca gry, nie usterka.

**Do sprawdzenia na zdjeciach z gry**
- Dymek zlota z krotkimi i dlugimi wierszami: czy wartosci koncza sie na kresce i czy kreska jest ostra.
- Cien obu dymkow.
- Dymek osady: czy kolumna wartosci jest rowna. Szczegolnie dymek druzyny z oddzialami, bo tam gra sama ustala szerokosci.
- Najechanie kolejno 2-3 przyciskow paska: czy dymek idzie za zrodlem.
- Spotkanie przy 2 portretach na strone (560 j. na strone).

**Ryzyka przy scalaniu**
- Zmienilem McmSettings.cs, ktory nie jest w zadnym zakresie: tylko napisy w 3 miejscach.
- Prefaby ArmParch*623.xml maja nowe sciezki Shadow\Shadow2\Shadow3\...
- Zespol autotest dalej robi zdjecia pasek623-1..5 i -orn, ktore teraz pokazuja styl 6. Trzeba je usunac z listy po ich stronie.
- pasek_rodzina.py importuje stylB_core.py zespolu karty.
- Sprite arm_tip299_rowline zostal w kodzie, ale nic go juz nie uzywa.

### autotest
**Raport paczki autotest po recenzji (commit d97efed1 na galezi w-toku/b299r5-autotest, poprzedni 70e4663e).** Build Release przechodzi z 0 bledow. Gry nie uruchamialem i nic nie wgralem, wiec zadna poprawka nie jest jeszcze sprawdzona na zdjeciach.

**Usterki:**
- **R4-83: prawie zrobione.**
  - Napis "Saving..." jest teraz wykrywany tez po tekscie na ekranie.
  - Kamera rozmowy ma tryb zapasowy: zdjecie powstaje z linia BLAD, wiec nie znika.
  - Zostaje jedna rzecz: menu Esc spoza mapy (np. nad barterem) jest tylko wykrywane, nie zamykane. Wtedy jest 10 s czekania i linia BLAD.
- **R4-84: zrobione.** Lista zabitych: wiek zabicia sprawdzam teraz takze po bramce, wiec zdjecie powstaje najwyzej 1 s po zabiciu. Wpisu testowego dalej nie ma.
- **R4-85: zrobione.** Czas STOP dla paska 623 odswiezam w kazdym kroku serii, wiec pasek623-off ma te sama godzine. Pary -off dla HUD w misji zaleza od tego, czy zespoly misja i karty dodadza Photo(int).
- **R4-86: zrobione w moim zakresie, nie pokazuje juz prawie pustej karty.**
  - Glowne wiersze sa zawsze widoczne: jedzenie, zold, bron i zbroje, konie, sprzedaz. Zero pokazuje sie jako "none".
  - Rozwiniecie broni bez zakupow pokazuje "Nothing bought here", wiec -rozwiniety rozni sie od -rachunek.
  - -podpowiedz bierze dymek z prawdziwego wiersza "Food and drink".
  - W dekompilacji sprawdzilem, ze Item2 to suma cen sztuk, wiec podzial na wiersze jest dobry.
  - Etykiety ucinam trzema kropkami "..." zamiast znaku wielokropka.
- **R4-87: zrobione.** Kontrola "naglowek-16px" daje teraz UWAGA, nie ALARM. Usunalem tez martwy drugi blok `if (v.NoShot)` w Views299.

**Co sprawdzic na zdjeciach w grze:**
- pasek623-1 i pasek623-off: ta sama godzina,
- karta5-rachunek, -rozwiniety i -podpowiedz,
- scena-rozmowa i czy w raporcie jest przy niej linia BLAD,
- misja-zabici i arena-zabici (wpis do 1 s po zabiciu),
- zdjecia po autozapisie (bez "Saving..."),
- plik kontrola-299-regresje.txt.

**Ryzyka przy scalaniu:**
- Tekst "sample figures" zostal poza moim zakresem, trzeba go przypisac przy scalaniu:
  - Armoury/src/SettleMenus624.cs:171 (zespol karty),
  - Armoury/src/Books624.cs:379 (zaden zespol nie ma tego pliku),
  - Armoury/src/McmSettings.cs:3536-3561: podpowiedz i grupa "(prototype)".
- Zespoly misja i karty musza dodac Photo(int) (0 = wylaczone, -1 = jak w MCM), inaczej misja nie ma par -off dla HUD.
- Bramki czekaja do 10 s przy kazdym zdjeciu wszystkich zespolow, wiec bieg sie wydluzy.
- Karta rachunku z pustej ksiegi ma wiele wierszy "none". To prawdziwe dane, ale wyglada skromnie (ok. 6/10). Prawdziwego zakupu w autotescie nie dodalem, zeby nie zmieniac zapisu.

Zmienione pliki:
- C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/r5-autotest/Armoury/src/StewardReport618.Bar623.cs
- C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/r5-autotest/Armoury/src/StewardReport618.Stay299.cs
- C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/r5-autotest/Armoury/src/StewardReport618.Regres299.cs
- C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/r5-autotest/Armoury/src/StewardReport618.Mission299.cs
- C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/r5-autotest/Armoury/src/StewardReport618.Views299.cs
- C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/2222e53b-fb65-4938-a151-964fb4f31af4/scratchpad/r5-autotest/CHANGELOG.md