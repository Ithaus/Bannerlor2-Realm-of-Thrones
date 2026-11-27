# Krytyka R3 - styl B po rundzie 3 poprawek (foto-r3a, foto-r3b, foto-r3c), synteza 7 krytykow

**Srednia ogolna: 5,48 / 10** (229 unikalnych widokow; widok oceniany w kilku grupach = srednia tych ocen). R2: 5,08, R1: 4,99.
Bez 6 zlych zdjec / duplikatow (kampania-powiadomienie, dymek623n-podpowiedz, dymek623n-zloto, dymek625-legendary-smith, ekran624-zadania-stare, bk-gildia): **5,52 / 10**.
219 widokow wspolnych z R2: **5,13 -> 5,49 (+0,36)**; lepiej 120, gorzej 37, bez zmian 62.
Widokow < 9: **229 z 229**. Widokow >= 9: **brak**. Najwyzsze: rot-wydarzenie 7,5; ekran624-postac*, druzyna-upgrade, karty Qohor/zajazd/naprawy, menu-ladowanie, misja-opcje, pasek623-6 po 7.
Brak zdjec w R3 (byly w R2): bee-ksiega, ekran624-postac-edukacja, -postac-wiara, -postac-wejscie-po, -ekwipunek-styl3, misja-esc, scena-opcje, scena-rbm-status, gora623p-spotkanie, karta5-menu-lewo-prisoner_wait, karta5-menu-srodek-arm_cm_affairs_menu, karta5-sklep-wioska-* (3).

## 0. Podsumowanie

Runda 3 dala realny postep tam, gdzie zrobiono przebudowe wg makiet: Postac 624 (3 -> 7 przy wejsciu, ikony cech/rol, dymek perka), rod BK (domena 2 -> 5,5), Upgrade Troops, wydarzenie ROT (7,5), karty sklepow i decyzji (6,5-7, herb i wysokosc z tresci), Barter (lista naprawiona), pergamin kart (wlokno, winieta), portrety notabli wrocily.

Ale runda 3 wprowadzila **9 regresji krytycznych**, ktore zjadaja wiekszosc zysku i musza byc pierwsze w rundzie 4:
1. **Encyklopedia** - strony szczegolowe (bohater, jednostka, frakcja, osada, rod) zakryte pustym pergaminem (1-2/10).
2. **Ekwipunek 624** - bordowy prostokat 740x830 zaslania postac i sloty (2/10).
3. **Rozmowa** (kampania i scena) - pelnowysokosciowe panele skory zaslaniaja rozmowce (2-3/10).
4. **Popupy Diplomacy** - tlo rozciagniete na caly ekran, tresc w rogu, tytuly uciete (2/10).
5. **Zadania 624** - z logu zniknely wpisy (tylko pierwszy element).
6. **Gora ucieta** na Druzynie/Ekwipunku (A i C), Krolestwie/Rodzie 624 i BK - naglowki wyjechaly 30-60 px w gore.
7. **Krolestwo Fiefs** - Propose nieczytelny, koszt pusty.
8. **Zapis/Wczytaj** - nowa belka zaslania Day/Level.
9. **Port** - nazwa statku ucieta i przykryta piorem.

Do tego dwie paczki z R3 nie zadzialaly wcale: **misja** (HUD, tablica, rozstawienie, RBM = jak -off; w logu brak potwierdzenia nalozenia) i **material-karty** w biegu A (rama karty dalej cienka srebrna z nitami, kartusz pusty - bieg C widzi juz kute naroza i herb, wiec czesc kart dostala nowy material, a czesc nie; trzeba sprawdzic, ktore sciezki Card5/MenuCard622 laduja nowe atlasy).

Zeby dojsc do 9/10 w rundzie 4: (1) najpierw cofnac/naprawic regresje (kontrola pikselowa w autoteście: srodek ekranu nie moze byc jednolitym kolorem, naglowki >= 16 px od gory, porownanie z -off pod katem zniklej tresci); (2) jeden pas akcji (komponent) dla ekranow 624 i popupow gry, 16 px od ram; (3) dokonczyc material (rama 10-12 px, kute naroza, jeden pergamin) wszedzie, gdzie jeszcze jest 623; (4) przewijanie pelnymi wierszami z maska zaniku zamiast twardego ciecia (powtarza sie w ~40 widokach); (5) poprawic zdjecia (zle stany, brakujace widoki, ReShade, zwoje i dymki z poprzednich krokow).

## 1. Oceny wszystkich widokow

R2 = ocena z kryt-r2.md (z tej samej grupy, inaczej srednia R2 widoku; puste = widoku nie bylo w R2). Srednie grup licza kazdy wiersz grupy.

| Grupa | Widokow | Srednia R3 | Srednia R2 |
|---|---|---|---|
| A1: okna gry, BK, Diplomacy, druzyna, ekwipunek (bieg A) | 28 | 5,09 | 5,10 |
| A2: kampania, MCM, okienka, menu glowne (bieg A) | 22 | 5,55 | 5,64 |
| A3: osady, karta osady, port, ROT (bieg A) | 45 | 5,37 | 5,10 |
| C1: ekrany 624 postac, ekwipunek, druzyna, zadania, port (bieg C) | 19 | 5,61 | 4,80 |
| C2: ekrany 624 krolestwo, rod, encyklopedia, kuznia (bieg C) | 29 | 4,90 | 4,64 |
| C3: karty, menu 624, Esc, dymki, dziennik, pasek (bieg C) | 76 | 6,08 | 5,36 |
| B: misja, scena, okazja, karty spotkania (bieg B) | 18 | 4,67 | 4,39 |
| **Ogolem (unikalne)** | **229** | **5,48** | **5,08** |

### A1: okna gry, BK, Diplomacy, druzyna, ekwipunek (bieg A) - 28 widokow, srednia R3 5,09

| widok | R3 | R2 | zmiana |
|---|---|---|---|
| bk-gildia (to zakladka Economy BK, nie gildia) | 6 | 5 | +1,00 |
| bk-krolestwo | 4,5 | 5 | -0,50 |
| bk-krolestwo-dwor | 4,5 | 5 | -0,50 |
| bk-krolestwo-grupy | 6 | 5 | +1,00 |
| bk-krolestwo-kariera | 4 | 5 | -1,00 |
| bk-krolestwo-prawa | 5,5 | 6 | -0,50 |
| bk-kultury | 5,5 | 5,5 | +0,00 |
| bk-populacja | 6 | 5 | +1,00 |
| bk-postac | 7 | 6,5 | +0,50 |
| bk-postac-wiara | 6,5 | 5 | +1,50 |
| bk-projekt-wsi | 4,5 | 5,5 | -1,00 |
| bk-rod | 6,5 | 5,5 | +1,00 |
| bk-rod-domena | 5,5 | 2 | +3,50 |
| bk-rod-dwor | 4 | 5 | -1,00 |
| bk-start-kampanii | 5,5 | 6 | -0,50 |
| bk-tytuly | 5 | 4,5 | +0,50 |
| dipl-buntownicy | 2 | 5 | -3,00 |
| dipl-darowizna | 5 | 4 | +1,00 |
| dipl-nadanie-lenna | 2 | 6 | -4,00 |
| dipl-wojna | 2 | 4,5 | -2,50 |
| druzyna-jency | 5,5 | 5,5 | +0,00 |
| druzyna-lup | 5,5 | 5 | +0,50 |
| druzyna-okup | 5,5 | 5 | +0,50 |
| druzyna-wymiana | 6 | 5 | +1,00 |
| druzyna-zaloga | 6 | 5 | +1,00 |
| ekw-handel | 5,5 | 5,5 | +0,00 |
| ekw-lup | 5,5 | 5 | +0,50 |
| ekw-schowek | 5,5 | 5,5 | +0,00 |

### A2: kampania, MCM, okienka, menu glowne (bieg A) - 22 widokow, srednia R3 5,55

| widok | R3 | R2 | zmiana |
|---|---|---|---|
| kampania-rozmowa | 2 | 5 | -3,00 |
| kampania-rozmowa-bk-malzenstwo | 4 | 4,5 | -0,50 |
| kampania-rozmowa-barter | 5,5 | 3 | +2,50 |
| kampania-armia-zbiorka | 5 | 5 | +0,00 |
| kampania-krolestwo-armia | 5 | 5 | +0,00 |
| kampania-herb-edytor | 6,5 | 6 | +0,50 |
| kampania-herb-studio | 5 | 4,5 | +0,50 |
| kampania-opcje | 6 | 6,5 | -0,50 |
| kampania-opcje-kampanii | 6,5 | 6 | +0,50 |
| kampania-powiadomienie (zle zdjecie - brak powiadomienia) | 5 | 5 | +0,00 |
| kampania-szybkie-info | 5,5 | 6 | -0,50 |
| kampania-wyglad | 6,5 | 6,5 | +0,00 |
| kampania-zapis-jako | 5 | 5,5 | -0,50 |
| kampania-zapis-wczytaj | 5 | 5,5 | -0,50 |
| mcm-lista | 5,5 | 6 | -0,50 |
| mcm-lista-armoury | 6 | 6,5 | -0,50 |
| mcm-lista-inny-mod | 6 | 6 | +0,00 |
| menu-glowne | 6,5 | 6 | +0,50 |
| menu-ladowanie | 7 | 7 | +0,00 |
| okienko-lista | 6,5 | 6,5 | +0,00 |
| okienko-tak-nie | 6 | 6 | +0,00 |
| okienko-tekst | 6 | 6 | +0,00 |

### A3: osady, karta osady, port, ROT (bieg A) - 45 widokow, srednia R3 5,37

| widok | R3 | R2 | zmiana |
|---|---|---|---|
| gora623p-osada | 5 | 4,5 | +0,50 |
| karta5-menu-lewo-arm_camp_drill_wait | 5 |  |  |
| karta5-menu-srodek-arm_camp_drill_wait | 5 |  |  |
| karta5-menu-lewo-arm_sleep_wait | 5 |  |  |
| karta5-menu-srodek-arm_sleep_wait | 5 |  |  |
| karta5-menu-lewo-castle | 5,5 | 5,5 | +0,00 |
| karta5-menu-srodek-castle | 5 | 5 | +0,00 |
| karta5-menu-lewo-castle_dungeon | 5,5 | 5,5 | +0,00 |
| karta5-menu-srodek-castle_dungeon | 5,5 | 5,5 | +0,00 |
| karta5-menu-lewo-hideout_place | 5,5 | 4,5 | +1,00 |
| karta5-menu-srodek-hideout_place | 5,5 | 5,5 | +0,00 |
| karta5-menu-lewo-port_menu | 6 | 5 | +1,00 |
| karta5-menu-srodek-port_menu | 5,5 | 5 | +0,50 |
| karta5-menu-lewo-town | 5 | 4,5 | +0,50 |
| karta5-menu-lewo-town_arena | 5,5 | 5 | +0,50 |
| karta5-menu-srodek-town_arena | 5,5 | 5 | +0,50 |
| karta5-menu-lewo-town_backstreet | 5,5 | 5 | +0,50 |
| karta5-menu-srodek-town_backstreet | 5,5 | 5 | +0,50 |
| karta5-menu-lewo-town_keep | 5,5 | 5,5 | +0,00 |
| karta5-menu-srodek-town_keep | 5 | 5 | +0,00 |
| karta5-menu-lewo-town_keep_dungeon | 5,5 | 5,5 | +0,00 |
| karta5-menu-srodek-town_keep_dungeon | 5,5 | 5,5 | +0,00 |
| karta5-menu-lewo-town_wait_menus | 5,5 | 5 | +0,50 |
| karta5-menu-lewo-village | 5 | 5 | +0,00 |
| karta5-menu-srodek-village | 5 | 5 | +0,00 |
| osada-miasto | 5 | 5 | +0,00 |
| osada-arena | 5,5 | 5 | +0,50 |
| osada-czekanie | 5,5 | 5 | +0,50 |
| osada-kryjowka | 5,5 | 5,5 | +0,00 |
| osada-lochy | 5,5 | 5,5 | +0,00 |
| osada-port-menu | 5 | 5 | +0,00 |
| osada-twierdza | 5 | 5 | +0,00 |
| osada-wies | 5 | 5 | +0,00 |
| osada-zamek | 5,5 | 5,5 | +0,00 |
| osada-zamek-lochy | 5,5 | 5,5 | +0,00 |
| osada-zaulki | 5,5 | 5 | +0,50 |
| osada-ranking-turniejow | 6 | 5,5 | +0,50 |
| osada-werbunek | 5,5 | 5 | +0,50 |
| osada-zamek-werbunek | 5 | 5 | +0,00 |
| osada-wybor-oddzialu | 4 | 4,5 | -0,50 |
| osada-zarzadzanie | 5 | 4,5 | +0,50 |
| port-flota | 5,5 | 5,5 | +0,00 |
| port-handel | 5,5 | 5,5 | +0,00 |
| rot-wojny-fabularne | 6 | 5,5 | +0,50 |
| rot-wydarzenie | 7,5 | 4 | +3,50 |

### C1: ekrany 624 postac, ekwipunek, druzyna, zadania, port (bieg C) - 19 widokow, srednia R3 5,61

| widok | R3 | R2 | zmiana |
|---|---|---|---|
| ekran624-postac | 7 | 5 | +2,00 |
| ekran624-postac-atrybut | 6,5 | 5,5 | +1,00 |
| ekran624-postac-cechy | 6,5 | 6 | +0,50 |
| ekran624-postac-lista | 6,5 | 4,5 | +2,00 |
| ekran624-postac-perk | 7 | 5 | +2,00 |
| ekran624-postac-role | 6,5 | 6 | +0,50 |
| ekran624-postac-towarzysz | 7 | 5 | +2,00 |
| ekran624-postac-wejscie | 7 | 3 | +4,00 |
| ekran624-ekwipunek | 2 | 4,5 | -2,50 |
| ekran624-ekwipunek-rozwiniety | 2 | 4,5 | -2,50 |
| ekran624-ekwipunek-szukaj | 2 | 4,5 | -2,50 |
| ekran624-druzyna | 6 | 4,5 | +1,50 |
| ekran624-druzyna-przewinieta | 6 | 4,5 | +1,50 |
| ekran624-druzyna-upgrade | 7 | 4 | +3,00 |
| ekran624-zadania | 5 | 6 | -1,00 |
| ekran624-zadania-stare (duplikat zadania) | 5 | 6 | -1,00 |
| ekran624-port | 6 | 4 | +2,00 |
| ekran624-port-czesc | 6 | 5 | +1,00 |
| ekran624-port-dymek | 5,5 | 5 | +0,50 |

### C2: ekrany 624 krolestwo, rod, encyklopedia, kuznia (bieg C) - 29 widokow, srednia R3 4,90

| widok | R3 | R2 | zmiana |
|---|---|---|---|
| ekran624-krolestwo | 6,5 | 4,5 | +2,00 |
| ekran624-krolestwo-lenna | 6,5 | 4,5 | +2,00 |
| ekran624-krolestwo-klany | 5 | 5 | +0,00 |
| ekran624-krolestwo-polityka | 5,5 | 4,5 | +1,00 |
| ekran624-krolestwo-armie | 5 | 4 | +1,00 |
| ekran624-krolestwo-dyplomacja | 5,5 | 3,5 | +2,00 |
| ekran624-krolestwo-bk | 4,5 | 3,5 | +1,00 |
| ekran624-rod | 6 | 4,5 | +1,50 |
| ekran624-rod-czlonkowie | 5,5 | 5 | +0,50 |
| ekran624-rod-partie | 6 | 4 | +2,00 |
| ekran624-rod-lenna | 6 | 4 | +2,00 |
| ekran624-rod-inne | 6 | 4,5 | +1,50 |
| ekran624-encyklopedia | 2 | 5 | -3,00 |
| ekran624-encyklopedia-home | 6,5 | 6 | +0,50 |
| ekran624-encyklopedia-szukaj | 6 | 5 | +1,00 |
| ekran624-encyklopedia-lista | 5 | 5 | +0,00 |
| ekran624-encyklopedia-jednostka | 1 | 5 | -4,00 |
| ekran624-encyklopedia-strona-frakcja | 1 | 4 | -3,00 |
| ekran624-encyklopedia-strona-osada | 1 | 4,5 | -3,50 |
| ekran624-encyklopedia-strona-rod | 1 | 4,5 | -3,50 |
| ekran624-kuznia | 5,5 | 5 | +0,50 |
| ekran624-kuznia-historia | 5 | 4 | +1,00 |
| ekran624-kuznia-kowal | 4,5 | 4,5 | +0,00 |
| ekran624-kuznia-szablon | 6,5 | 5 | +1,50 |
| ekran624-kuznia-zlecenia | 5,5 | 5 | +0,50 |
| ekran624-kuznia-wynik-uklad | 6,5 | 4 | +2,50 |
| ekran624-kuznia-oczyszczanie | 6 | 6 | +0,00 |
| ekran624-kuznia-wytapianie | 5,5 | 5,5 | +0,00 |
| ekran624-kuznia-zbroja-bk | 5,5 | 5 | +0,50 |

### C3: karty, menu 624, Esc, dymki, dziennik, pasek (bieg C) - 76 widokow, srednia R3 6,08

| widok | R3 | R2 | zmiana |
|---|---|---|---|
| karta5-decyzja-kronika-wybor | 6,5 | 6 | +0,50 |
| karta5-decyzja-okup-oblegajacy | 6,5 |  |  |
| karta5-decyzja-okup-obronca | 6,5 |  |  |
| karta5-decyzja-poslaniec | 7 | 5,5 | +1,50 |
| karta5-decyzja-pozyczka-korony | 6,5 | 5,5 | +1,00 |
| karta5-decyzja-przejscie-384 | 6,5 | 6 | +0,50 |
| karta5-decyzja-reach-do-korony | 7 | 6 | +1,00 |
| karta5-decyzja-rody-do-korony | 6,5 | 5,5 | +1,00 |
| karta5-decyzja-sukcesja | 7 | 6 | +1,00 |
| karta5-decyzja-twierdza-374 | 6,5 | 6 | +0,50 |
| karta5-decyzja-unia-polnocy | 6,5 | 5,5 | +1,00 |
| karta5-decyzja-ziemia-lista | 6,5 | 5,5 | +1,00 |
| karta5-decyzja-ziemia-oferta | 6 | 5 | +1,00 |
| karta5-ksiega-floty | 6 | 5 | +1,00 |
| karta5-ksiega-rodu | 6,5 | 5 | +1,50 |
| karta5-lup | 6,5 | 5,5 | +1,00 |
| karta5-lup-rozwinieta | 6,5 | 5,5 | +1,00 |
| karta5-menu-lewo-arm_cm_affairs_menu | 6,5 | 6 | +0,50 |
| karta5-menu-lewo-arm_cm_barracks_menu | 7 | 6 | +1,00 |
| karta5-menu-lewo-arm_vm_affairs_menu | 6,5 | 5,5 | +1,00 |
| karta5-menu-lewo-castle | 6 | 6 | +0,00 |
| karta5-menu-lewo-town | 6 | 6 | +0,00 |
| karta5-menu-lewo-town_wait_menus | 7 | 5 | +2,00 |
| karta5-menu-lewo-village | 6 | 5,5 | +0,50 |
| karta5-menu-srodek-arm_cm_barracks_menu | 7 | 6 | +1,00 |
| karta5-menu-srodek-arm_vm_affairs_menu | 6 | 5 | +1,00 |
| karta5-okienko-wiele | 6 | 6 | +0,00 |
| karta5-pasek | 5 | 5,5 | -0,50 |
| karta5-podpowiedz | 5,5 | 5 | +0,50 |
| karta5-qohor625-nauka | 7 | 6 | +1,00 |
| karta5-qohor625-nauka-bez-perku | 7 | 6 | +1,00 |
| karta5-qohor625-nauka-zdana | 7 | 5,5 | +1,50 |
| karta5-qohor625-wiesc | 5,5 | 5,5 | +0,00 |
| karta5-rachunek | 5,5 | 5 | +0,50 |
| karta5-rachunek-rozwiniety | 5,5 | 5 | +0,50 |
| karta5-sklep-bank | 6 | 6 | +0,00 |
| karta5-sklep-dlugi-rady | 6,5 | 5,5 | +1,00 |
| karta5-sklep-dom-rodzinny | 6,5 | 4,5 | +2,00 |
| karta5-sklep-dom-wioska | 7 | 4,5 | +2,50 |
| karta5-sklep-karczma | 6,5 | 5 | +1,50 |
| karta5-sklep-kryjowka | 6,5 | 4,5 | +2,00 |
| karta5-sklep-ksiega-wsi | 7 | 6 | +1,00 |
| karta5-sklep-kuznia | 6,5 |  |  |
| karta5-sklep-markietani | 6,5 |  |  |
| karta5-sklep-musztra | 6,5 | 5,5 | +1,00 |
| karta5-sklep-naprawy | 7 | 5 | +2,00 |
| karta5-sklep-plotki | 6,5 | 5,5 | +1,00 |
| karta5-sklep-pozyczka-miasta | 6,5 | 6 | +0,50 |
| karta5-sklep-qohor | 6,5 | 4,5 | +2,00 |
| karta5-sklep-tablica | 6 | 4,5 | +1,50 |
| karta5-sklep-zajazd | 7 | 4,5 | +2,50 |
| gora623p-osada | 6 | 6 | +0,00 |
| menu623x-esc | 5,5 | 5,5 | +0,00 |
| menu624-624-wies-affairs | 6,5 | 5 | +1,50 |
| menu624-624-zamek-affairs | 7 | 6 | +1,00 |
| menu624-624-zamek-barracks | 7 | 6 | +1,00 |
| dymek623n-podpowiedz (zle zdjecie - brak dymka) | 3 | 5 | -2,00 |
| dymek623n-wlasciwosci | 5 | 5 | +0,00 |
| dymek623n-zloto (zle zdjecie - brak dymka) | 2 | 4,5 | -2,50 |
| dymek625-legendary-smith (klatka przejscia) | 3 | 4 | -1,00 |
| dziennik623-rozwiniety | 7 | 6,5 | +0,50 |
| dziennik623-zamkniety | 6,5 | 6 | +0,50 |
| dziennik623-zwiniety | 7 | 5,5 | +1,50 |
| pasek623-6 (domyslny) | 7 | 7 | +0,00 |
| pasek623-7 | 6,5 | 6,5 | +0,00 |
| pasek623-8 | 6,5 | 6,5 | +0,00 |
| pasek623-9 | 6 | 6 | +0,00 |
| pasek623-1 | 5 | 5 | +0,00 |
| pasek623-1-orn0 | 5,5 | 5,5 | +0,00 |
| pasek623-1-orn1 | 5,5 | 5,5 | +0,00 |
| pasek623-1-orn2 | 4,5 | 4,5 | +0,00 |
| pasek623-1-orn3 | 4,5 | 4,5 | +0,00 |
| pasek623-2 | 4,5 | 4,5 | +0,00 |
| pasek623-3 | 4 | 4 | +0,00 |
| pasek623-4 | 4,5 | 4,5 | +0,00 |
| pasek623-5 | 4,5 | 4,5 | +0,00 |

### B: misja, scena, okazja, karty spotkania (bieg B) - 18 widokow, srednia R3 4,67

| widok | R3 | R2 | zmiana |
|---|---|---|---|
| misja-hud | 4 | 4 | +0,00 |
| misja-zabici | 3 | 4 | -1,00 |
| misja-rbm-status | 4 | 3 | +1,00 |
| misja-opcje | 7 | 7 | +0,00 |
| misja-szyk | 4,5 | 4,5 | +0,00 |
| misja-tablica | 4 | 4 | +0,00 |
| misja-koniec | 4,5 | 4,5 | +0,00 |
| misja-rozkazy | 4 |  |  |
| scena-hud | 4 | 4,5 | -0,50 |
| scena-esc | 3 |  |  |
| scena-rozmowa | 3 | 4 | -1,00 |
| okazja-druzyna-loot | 4 | 4,5 | -0,50 |
| gora623p-osada | 5 | 4 | +1,00 |
| karta5-menu-lewo-encounter | 6 | 5 | +1,00 |
| karta5-menu-srodek-encounter | 5,5 | 4,5 | +1,00 |
| karta5-menu-lewo-town | 6 | 5,5 | +0,50 |
| karta5-menu-lewo-town_wait_menus | 6,5 | 4,5 | +2,00 |
| karta5-menu-srodek-town_wait_menus | 6 | 4,5 | +1,50 |

Najwieksze spadki R2->R3: dipl-nadanie-lenna 6->2, ekran624-encyklopedia-jednostka 5->1, ekran624-encyklopedia-strona-osada 4,5->1, ekran624-encyklopedia-strona-rod 4,5->1, dipl-buntownicy 5->2, ekran624-encyklopedia 5->2, ekran624-encyklopedia-strona-frakcja 4->1, kampania-rozmowa 5->2, dipl-wojna 4,5->2, dymek623n-zloto 4,5->2, ekran624-ekwipunek 4,5->2, ekran624-ekwipunek-rozwiniety 4,5->2, ekran624-ekwipunek-szukaj 4,5->2, dymek623n-podpowiedz 5->3.

Najwieksze wzrosty R2->R3: ekran624-postac-wejscie 3->7, rot-wydarzenie 4->7,5, bk-rod-domena 2->5,5, ekran624-druzyna-upgrade 4->7, karta5-sklep-zajazd 4,5->7, karta5-sklep-dom-wioska 4,5->7, kampania-rozmowa-barter 3->5,5, ekran624-kuznia-wynik-uklad 4->6,5, karta5-sklep-qohor 4,5->6,5, karta5-sklep-naprawy 5->7.

## 2. Stan usterek z R2 (kryt-r2.md)

Ta sama usterka bywa oceniana w kilku grupach (rozne widoki) - podaje stan w kazdej grupie.

| id R2 | A1 | A2 | A3 | C1 | C2 | C3 | B | wynik |
|---|---|---|---|---|---|---|---|---|
| R2-1 Barter paski kryja liste | | naprawiona | | | | | | naprawiona |
| R2-2 | | | | | | | czesciowo | czesciowo |
| R2-3 jeden zestaw przyciskow B | | czesciowo | | | | | czesciowo | czesciowo |
| R2-4 kontrolki B | czesciowo | czesciowo | | | czesciowo | | | czesciowo |
| R2-5 pikowana skora pod trescia | | nie | naprawiona | | | | | czesciowo (osady tak, armia/opcje nie) |
| R2-6 Banner Builder | | czesciowo | | | | | | czesciowo |
| R2-7 kamien gry w Opcjach/MCM/Zapisie | | czesciowo | | | | | czesciowo | czesciowo |
| R2-8 zwoj powiadomien / dymek | | czesciowo | | | | czesciowo | | czesciowo |
| R2-9 pas akcji < 16 px | | nie | czesciowo | | | | nie | nie |
| R2-10 arkusz pod trescia | | nie | czesciowo | | | | nie | nie |
| R2-11 drobny uklad popupow | | nie | | | | | | nie |
| R2-12 polozenie zwoju/logow/dymkow | | czesciowo | | | | nie | | nie |
| R2-13 | | | czesciowo | | | czesciowo | czesciowo | czesciowo |
| R2-14, R2-15 | | | | | | | czesciowo | czesciowo |
| R2-16 | | | | | | czesciowo | | czesciowo |
| R2-17 HUD misji | | | | | | | nie | nie |
| R2-18 tablica wynikow | | | | | | | nie | nie |
| R2-19 rozstawienie | | | | | | | nie | nie |
| R2-20 | | | | | | | nie | nie |
| R2-21 okno rozmowy | | nie | | | | | czesciowo | nie (regresja) |
| R2-22 Barter srodek | | czesciowo | | | | | | czesciowo |
| R2-23 | | | naprawiona | | | | | naprawiona |
| R2-24 | | | czesciowo | | | | | czesciowo |
| R2-25 ksiega BEE | nie (brak zdjecia) | | | | | | | nie sprawdzono |
| R2-26 menu glowne | | czesciowo | | | | | | czesciowo |
| R2-27 BK Realm/Career/Groups | czesciowo | | | | czesciowo | | | czesciowo |
| R2-28 BK Court | czesciowo | | | | | | | czesciowo |
| R2-29 BK Populacja/Gildia | czesciowo | | | | | | | czesciowo |
| R2-30 BK Tytuly/Kultury | czesciowo | | | | | | | czesciowo |
| R2-31 BK Projekty i start | czesciowo | | | | | | | czesciowo |
| R2-32 popupy Diplomacy | nie (regresja) | | | | | | | nie |
| R2-33 popup malzenstwa BK | | nie | | | | | | nie |
| R2-34 .. R2-39 Krolestwo/Encyklopedia 624 | | | | | czesciowo | | | czesciowo (encyklopedia regresja) |
| R2-40 Zadania 624 | | | | czesciowo | | | | czesciowo (regresja wpisow) |
| R2-41 Rod BK / 624 | czesciowo | | | | czesciowo | | | czesciowo |
| R2-42 .. R2-46 Rod/Kuznia 624 | | | | | czesciowo | | | czesciowo |
| R2-47 Postac wg makiety | czesciowo | | | czesciowo | | | | czesciowo |
| R2-48 ikony cech/rol uciete | | | | naprawiona | | | | naprawiona |
| R2-49 popup Education | | | | nie (brak zdjecia) | | | | nie sprawdzono |
| R2-50 wiara / wybor postaci | czesciowo | | | nie (brak zdjecia) | | | | czesciowo |
| R2-51 lista postaci | | | | czesciowo | | | | czesciowo |
| R2-52 dymek perka | | | | naprawiona | | | | naprawiona |
| R2-53 animacja wejscia | | | | naprawiona | | | | naprawiona |
| R2-54 Druzyna wg makiety | czesciowo | | | czesciowo | | | | czesciowo |
| R2-55 Ekwipunek wg makiety | czesciowo | | | nie (regresja) | | | | nie |
| R2-56 puste listy Brak | czesciowo | | | czesciowo | | | | czesciowo |
| R2-57 popup Upgrade | | | | czesciowo | | | | czesciowo |
| R2-58 Port pas akcji | | | | naprawiona | | | | naprawiona |
| R2-59 Port tabliczki/Discard | | | czesciowo | czesciowo | | | | czesciowo (regresja nazwy) |
| R2-60 rama B | | | nie | czesciowo | | czesciowo | czesciowo | czesciowo |
| R2-61 pergamin 4K | | | nie | czesciowo | | czesciowo | czesciowo | czesciowo |
| R2-62 jeden pas akcji 624 | nie | | | nie | czesciowo | | nie | nie |
| R2-63 | | | czesciowo | | | czesciowo | naprawiona | czesciowo |
| R2-64 | | | czesciowo | | | czesciowo | czesciowo | czesciowo |
| R2-65 | | | | | | czesciowo | naprawiona | czesciowo |
| R2-66 | | | czesciowo | | | czesciowo | czesciowo | czesciowo |
| R2-67 | | | | | | nie | | nie |
| R2-68 | | | | | | czesciowo | | czesciowo |
| R2-69 zle/duplikowane zdjecia | czesciowo | nie | | | naprawiona (szukaj) | nie | czesciowo | czesciowo |
| R2-70 obce rzeczy na zdjeciach | | czesciowo | | | | nie | czesciowo | czesciowo |
| R2-71 | | | czesciowo | | | czesciowo | czesciowo | czesciowo |
| R2-72 bk-rod-domena / bee-ksiega | czesciowo | | | | | | | czesciowo |
| R2-73 postac naga | naprawiona | | | | | | nie (okazja-loot) | czesciowo |

Podsumowanie: naprawione 8 (R2-1, -23, -48, -52, -53, -58 oraz czesciowo -63/-65 w B), czesciowo ~45, nie ~14, w tym 3 regresje (R2-21, R2-32, R2-55).

## 3. Usterki R3 bez duplikatow (pogrupowane wg paczek rundy 4)

Waga: K = krytyczna, D = duza, S = srednia, M = mala. Kazda usterka ma jedna paczke-wlasciciela.

### Paczka r4-glob-okna (GlobalSkin299.cs, .Sweep.cs, .Layout.cs - uklad popupow gry, pas akcji, zwoj)

| id | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| R3-1 | D | kampania-armia-zbiorka, kampania-krolestwo-armia | Cancel/Done pod dolna rama, na pasku mapy (y 1010-1040), pasek statystyk nachodzi na Done; prawy panel 600x650 pustki, nazwy 3-liniowe | pas akcji wewnatrz ramy (przycisk + 2x16 px), dol ramy >= 24 px nad paskiem mapy; kolumna Name szersza, max 2 linie z wielokropkiem; prawy panel z naglowkiem i lista czlonkow; nieaktywny Done z dymkiem powodu |
| R3-2 | S | okienko-tak-nie, okienko-tekst, okienko-lista, kampania-opcje-kampanii | przyciski 6-12 px nad rama; okienko-lista 130 px pustki, X na narozniku; opcje-kampanii: ostatni wiersz 24 px nad Done bez separatora | pas akcji 16 px od ramy; wysokosc okienka = wiersze + pas; X 12 px wewnatrz naroza; maska listy konczy sie 16 px nad pasem |
| R3-3 | D | kampania-opcje, mcm-lista*, misja-opcje | Cancel/Done 0-5 px od dolu ekranu; brak arkusza pod trescia (pol ekranu pustej sceny); MCM: 130 px pustki pod Mods, '+' za krawedzia, ostatni wiersz uciety, znikly separatory pod naglowkami grup (na -off sa) | pas 64 px, przyciski 24 px nad dolem; arkusz ciemnej skory w ramie B 16 px od ekranu; lista Mods od naglowka + 16 px, '+' wewnatrz, maska z gradientem; nie usuwac separatorow 1 px (przywrocic w mosiadzu) |
| R3-4 | D | kampania-zapis-jako, -wczytaj | REGRESJA: belka statystyk zaslania 'Day/Level', liczby 2 px od dolu; Delete nachodzi na liste modulow; tytul i tabliczka imienia 10 px / nad krawedzia | belka nizsza albo Day/Level 16 px nad nia; liczby >= 16 px od dolu; Delete w pasie akcji pod lista (lista z maska 16 px nad Delete); tytul 24 px od gory |
| R3-5 | D | osada-zarzadzanie, osada-werbunek, osada-zamek-werbunek, osada-ranking-turniejow | zarzadzanie bez Done, okno do dolu ekranu, ostatni rzad uciety, czarne kolo projektu, tytul malymi literami; werbunek: 60% pustki, ostatni rzad uciety, X na ramie, okno do dolu; ranking: nazwy 2-liniowe, 150 px pustki, brak Done | okna max 90% wysokosci z pasem akcji 64 px wewnatrz ramy; wysokosc z tresci; przewijanie pelnymi wierszami z maska; kolo projektu ukryte bez obrazu; tytuly wersalikami; marginesy 24 px; X 12 px wewnatrz ramy |
| R3-6 | D | osada-wybor-oddzialu | bez zmian od R2: czarny kamien, 1000x530 czerni, zielony pasek zycia, Cancel/Done pod rama | szablon werbunku (gladka skora + rama B), wysokosc z tresci, karty na pergaminie, pasek zycia wosk/ochra, pas akcji wewnatrz ramy |
| R3-7 | D | kampania-szybkie-info, karta5-qohor625-wiesc, karta5-sklep-bank/-kuznia/-naprawy/..., karta5-pasek, misja-szyk, misja-rozkazy | zwoj powiadomien: plaski prostokat bez ramy, przesuniety nizej (zaslania plakietki, kartusz karty, oddzialy w misji), tekst 3-liniowy dotyka gory ekranu, portret wystaje 40 px, imie bialym fontem gry z obrysem | zwoj kolejkowac, gdy otwarta karta Card5/menu624/popup (pokazac po zamknieciu) albo kotwiczyc ponizej y=160, nigdy nad prostokatem karty; w misji pozycja jak w grze (y 140-250); max 2 linie, padding 16 px; portret w medalionie wewnatrz wysokosci zwoju, podpis serifem #3a2a18 |
| R3-8 | M | kampania-wyglad, kampania-herb-edytor, -studio | tytuly CHARACTER CUSTOMIZATION / BANNER EDITOR / Banner Builder 10 px od gory albo uciete; 250 px pustki pod suwakami wygladu | tytuly 24 px od gory na tabliczce; panel wygladu dopasowany do tresci |

### Paczka r4-glob-material (GlobalSkin299.Assets.cs, .Ink.cs, tools/stylB/globalna, Images/Global299 - wyglad kontrolek, przyciskow, sprite)

| id | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| R3-9 | K | scena-esc, misja-esc | Esc w scenie/misji bez ani jednego przycisku (540x720 pustej skory), na -off tez pusto; log 'widocznych przyciskow 0' | ustalic, czy przyciski maja alfa 0 / pusta lista EscapeMenuItems; jesli nie ma ich tez recznie - przywrocic (szablon przycisku z Opcji B); stan widocznosci nie moze zalezec od animacji wejscia |
| R3-10 | D | okienka, opcje, MCM, misja-opcje, kuznia-historia, Diplomacy | przycisk glowny = wtorny (Yes/No, Cancel/Done identyczne albo odwrotna hierarchia) | glowny: zelazo + mosiadz 3 px, tekst #ead6a2; wtorny: gladka ciemna skora + mosiadz 2 px; niszczacy (Delete, Discard, Leave Kingdom): matowy wosk #8a1a14 bez polysku; nieaktywny kontrast >= 3:1. Udostepnic jako nazwane sprite/brush dla innych paczek |
| R3-11 | D | MCM, darowizna, Economy BK, encyklopedia-lista, ekw-rozwiniety, malzenstwo | kontrolki nie B: pola wartosci czarne z szara obwodka, checkboxy czarne kwadraty, dropdowny czarne belki, suwak bez toru albo oliwkowy, pasek przewijania gola listwa | checkbox 20 px mosiadz z ptaszkiem, dropdown skora + mosiadz 2 px, pole wglebiona skora + 1 px mosiadzu, suwak wglebiony tor + mosiezny uchwyt, scrollbar B ukryty gdy tresc sie miesci - podmiana sprite domyslnych brushy gry (dziala tez w ekranach modow) |
| R3-12 | D | kampania-armia-zbiorka, -krolestwo-armia, -opcje-kampanii, malzenstwo | pikowana krata z cwiekami (panel_leather) pod trescia | gladka ciemna skora, krata tylko w pasach brzegowych ramy |
| R3-13 | S | kampania-herb-studio, -edytor, kampania-wyglad | studio: panele z jasnego pomaranczowego drewna/khaki, zaznaczona warstwa kremowa plyta, pola W/H/X/Y czarne, probki bez ramek; wyglad: lewy pasek narzedzi szary kamien | panele ciemna skora + rama zelazo; zaznaczenie pergamin + listwa mosiezna 4 px; pola jak R3-11; probki w ramce zelaza 2 px; pasek narzedzi FaceGen skora z ikonami mosieznymi |
| R3-14 | S | kampania-opcje, mcm-*, misja-opcje | gorny luk 'Options/Mod Options' nadal ksztaltu kamiennego luku gry | kartusz B (skora + mosiezna listwa) zamiast luku |
| R3-15 | S | zwoj powiadomien (wszystkie), dymki | sprite zwoju plaski bez ramy i listwy; dymek rama 1 px | zwoj: pergamin 4K z mosiezna listwa i rama zelaza 2 px, kute konce; dymek: rama zelazo + mosiadz 3 px, cien, padding 16 px |
| R3-16 | M | menu623x-esc (font przyciskow), wszystkie przyciski B | napisy przyciskow fontem dekoracyjnym z podwojnym obrysem (drgaja) | font przyciskow = serif kart #ead6a2 bez obrysu (w Ink) |

### Paczka r4-mapa-nakladki (MenuOverlaySkin623*.cs, MapBarSkin623*.cs, NameplateFontUi.cs, MapChatLog*.cs, ParchTip623.cs, ParchGameTip623.cs, SteelTooltip.cs, tools/stylB/gora.py, pasek*.py, Images/Gora623, Images/Pasek623)

| id | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| R3-17 | D | karta5-okienko-wiele, -podpowiedz, okup*, kronika-wybor, dymek623n-wlasciwosci | dymki w stalym miejscu (x 975-1430, y 555-620) zaslaniaja nazwy i wartosci karty; dymek wlasciwosci na srodku mapy | dymek przy kursorze/elemencie z odstepem 12 px, odbicie od krawedzi, nigdy w prostokacie karty (po prawej gdy miejsce), min. 300 px szerokosci |
| R3-18 | S | gora623p-osada, menu624-*, karta5-* (gora), karta5-menu-*-encounter | gorna nakladka przylega do gory ekranu (glowy notabli uciete), osobny pasek mini-ikon oddzialow bez ramy, liczby 10-11 px, podpisy ciete wg liczby znakow ('Clayton the W...' choc miesci sie); encounter: tarcze stron bez bannera, pasek sil jaskrawy, nazwy uciete, tytul 'Battle' pod gora | nakladka 16 px od gory, portrety w mosieznej ramce 2 px w calosci; mini-pasek w ten sam panel albo usunac; liczby 14-16 px #ead6a2; ciecie wg zmierzonej szerokosci tekstu; panel w ramie B z cieniem; encounter: BannerCode stron w tarczy, pasek wosk/ochra w ramce zelaza, ten sam pergamin co karta |
| R3-19 | S | karta5-menu-srodek-port_menu, osada-port-menu | pasek ikon druzyny gornej nakladki nachodzi na naroznik karty srodkowej | dolna krawedz nakladki publikowac (wysokosc faktyczna) albo ukryc pasek druzyny przy karcie srodkowej |
| R3-20 | M | karta5-menu-*, gora623p-osada | plakietki mapy ciete przez UI ('Armed Caravan of Gilwo...', 'WI...') | plakietke przecinajaca prostokat UI ukrywac w calosci albo przygaszac do 30%; przy karcie srodkowej przygaszac wszystkie |
| R3-21 | D | wszystkie ekrany pelne 624, BK, okazja-druzyna-loot, kampania-armia | pod pelnymi ekranami widac dolna nawigacje 623 i pasek statystyk mapy; log mapy ('You have gained 6 influence') rysuje sie nad ekranem pelnym | gdy otwarty ekran pelny (Party, Inventory, Clan, Kingdom, Character, Quests, Encyclopedia, Forge, Port, BK) - pasek mapy, nawigacja 623 i log mapy ukryte |
| R3-22 | M | pasek623-6 i widoki mapy | lewa nawigacja 5 px od krawedzi i dotyka dolu, chevron 20 px od prawej, ikony predkosci 14 px szare, data 13 px, plakietki Army/Fleet 60x24 | margines 16 px (albo kute naroze przy krawedzi), ikony predkosci 24 px mosiezne z aktywna, data 16 px, plakietki min. 32 px |
| R3-23 | M | pasek623-1..5, -1-orn0..3 | style 1-5 w innym stylu (cienkie ikony, kamien, jaskrawa czerwien, tapiseria pod liczbami) | wycofac 1-5 z wyboru albo zrobic z nich warianty materialu 6 (ten sam zestaw ikon i rama); do wyboru 6-9 |

### Paczka r4-misja (Skin299Mission*.cs, tools/stylB/misja, Images/Misja299, 1 linia w SubModuleMain.cs)

| id | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| R3-24 | K | misja-hud, -zabici, -rbm-status, -szyk, -tablica, -koniec, -rozkazy, scena-hud | skorka misji niewidoczna: log tylko 'grafika wczytana 35 obrazkow', HUD = -off (Posture/Stamina jaskrawa zielen/zolc 2-4 px od dolu, '5465/5465' poza belka, ikony zbroi RBM czerwone uciete przy x 1895-1915, pasek sil #ff3040) | sprawdzic wpiecie (MissionScreen OnMissionScreenInitialize/AddLayer, nazwy prefabow RBM PostureVisual i PlayerArmorStatus, wywolanie z SubModuleMain); logowac kazde nalozenie ('HUD B nalozony: n elementow'); wyglad wg R2-17: rama zelazo 2 px + mosiezna listwa, #3f6b2a / ochra #a8833e, liczby 5.5k, grupa 16 px od krawedzi |
| R3-25 | D | misja-szyk | rozstawienie bez zmian: karty formacji mleczne szyby, numery bez medalionu, karta 8 przykrywa Posture, Ready/Reset 5 px od dolu | karty pergamin B w ramie zelaza 2-3 px, puste ciemna skora z kapitalikami, numer na medalionie, Posture/Stamina ukryte w Deployment, pas Ready/Reset 24 px nad dolem |
| R3-26 | D | misja-tablica, misja-koniec | tablica: postrzepiony prostokat bez ramy, gradienty zielony/rozowy, liczby cyjan/rozowe, proporce stron gladkie (brak tekstury), Victory bez kartusza | arkusz skory w ramie B 16 px od gory/dolu, tabliczki stron z renderowanym BannerCode, wiersze bez gradientow z separatorami 1 px, liczby #ead6a2 / straty #8e2a1a / zyski #3f6b2a, Victory na kartuszu |
| R3-27 | S | misja-rbm-status, scena | paski RBM nad glowami = -off (oliwkowa belka bez ramy), widoczne przez korony drzew | log nalozenia na 1. ticku z liczba paskow; rama zelaza 1 px, wypelnienie matowe; ukrywac przy zaslonieciu (raycast kamera-glowa) i w scenach cywilnych |
| R3-28 | S | misja-rozkazy | panel rozkazow: szare kamienne kafle, plakietki F1-F9 biale, wybrane pomaranczowe; karta formacji pusty brazowy prostokat | kafle ciemna skora w ramie zelaza 2 px, ikony sepia #ead6a2, klawisz na mosieznej plakietce, wybrany z mosiezna obwodka; karta formacji jak karty Deploy |

### Paczka r4-nowe-skorki (Skin299New.cs, .Conv.cs, .Barter.cs, .Event.cs, .Wars.cs, .Menu.cs, .Ledger.cs, .Log.cs, .Assets.cs, tools/stylB/nowe, Images/Nowe299)

| id | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| R3-29 | K | kampania-rozmowa, kampania-rozmowa-bk-malzenstwo (tlo), scena-rozmowa | REGRESJA: pelnowysokosciowe nieprzezroczyste panele skory (kampania x 205-925 i 955-1735; scena 710x1060 bez gornej ramy) zaslaniaja rozmowce; imie niewidoczne, linia NPC w srodku pustki, odpowiedzi bez ramy | wycofac pelnoekranowe tla; panel tylko w dolnej 1/3 (max 300-400 px, od y >= 680-760), szerokosc 900-1100 px, skora alfa 0,85, rama zelazo+mosiadz ze wszystkich stron; imie na tabliczce z herbem 16 px nad tekstem; odpowiedzi jako wiersze z hoverem, padding 16-24 px; zloto sceny w medalionie B. Kontrola: obszar x 700-1220, y 150-700 rozny od tla panelu (twarz widoczna) |
| R3-30 | S | kampania-rozmowa-barter | puste kolumny 250-500 px pustej skory, tabliczki stron uciete u gory, pusta czarna pigulka (x 595-865, y 540), Gift wyglada na wylaczony | tabliczki 16 px od gory; pigulka ukryta bez oferty; puste kolumny z 'Brak' #6b5535 i znakiem wodnym; Gift jako przycisk glowny B z wyraznym stanem nieaktywnym |
| R3-31 | M | menu-glowne | on = off; miecz logo wystaje poza kartusz, brak hover, dolne naroza ciete | logo przyciete do kartusza, hover = mosiezna listwa, kute dolne naroza 16 px od dolu |
| R3-32 | S | rot-wojny-fabularne | daty 9-10 px, nazwy 2-liniowe, czerwony pasek przy wierszu, tytul bez tabliczki, naroza 623 | daty 13-14 px w osobnej kolumnie, nazwa 1 linia z wielokropkiem, pasek usunac, tytul na kartuszu, rama B |
| R3-33 | M | rot-wydarzenie | tabliczka tytulu czarny kamien ze smokami ROT (inny material), 140 px pustki nad Continue, rama zewnetrzna bez mosiadzu | tytul na kartuszu B (smoki jako grawer mosiezny albo usunac), wysokosc okna z tresci, rama B |

### Paczka r4-bk-dipl (Skin299New.Bk.cs, BkParch624.cs, BkBridge624.cs, GUI/Prefabs/Arm624Bk*.xml, Arm299Dipl*.xml)

| id | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| R3-34 | K | dipl-buntownicy, dipl-nadanie-lenna, dipl-wojna | REGRESJA: tlo popupow Diplomacy rozciagniete na 1920x1080, tresc w lewym gornym rogu, tytuly uciete, X w pustce, banery wojny uciete z procentami na nich (tez na -off) | nie zmieniac rozmiaru korzenia ani tla (HorizontalAlignment/SuggestedWidth z oryginalu), podmieniac tylko sprite istniejacego tla; pasy akcji 16 px w ramie. Kontrola: srodek ekranu nie jest pergaminem, rama w promieniu 0,6 ekranu od srodka |
| R3-35 | D | bk-krolestwo-kariera | opis 'NO PRIVILEGES YET!...' jedna linia wersalikow przez caly ekran przecina rame; status kontraktu dotyka ramy; lewa skrzynka 650x690 z 2 elementami | opis w kolumnie max 900 px, mala litera 18 px, interlinia 1,2; status jako tabliczka 16 px od ramy; skrzynka do tresci albo sekcja 'Levy' |
| R3-36 | D | bk-krolestwo, -prawa, -dwor, bk-tytuly, bk-kultury, bk-postac-wiara, bk-projekt-wsi, bk-krolestwo-grupy, ekran624-krolestwo-bk | twarde ciecie maska bez marginesu (WAR FATIGUE, Slave Duties, sloty dworu, portrety, innowacje, podpisy projektow, ostatni wiersz grup) | maska ScrollablePanel z marginesem 24-32 px i gradientem zaniku 24 px, przewijanie pelnymi wierszami; Court sloty przesunac do srodka arkusza |
| R3-37 | D | bk-rod-dwor, bk-krolestwo-dwor | dwor bez ukladu: gola pikowana skora, sloty jako czarne prostokaty, dropdown przy krawedzi ekranu, mala pusta skrzynka; gorne 450 px puste | arkusz pergaminu B pod sekcja, sloty z naglowkami 22 px i 16 px odstepu, pusty slot sylwetka B 'wolne', dropdowny 16 px od ramy, skrzynke ukryc, opis roli w pustej czesci |
| R3-38 | S | bk-krolestwo, ekran624-krolestwo-bk | Realm: pusty szary slot portretu, opis 4 linie wersalikow, RULER LEGITIMACY niewidoczne, 250 px pustki; podzakladki mixed case wieksze niz glowne | pusty slot ukryc, opis 18 px mala litera, sekcje co 24 px z separatorem, legitymacja nad SUCCESSION; podzakladki kapitaliki 16 px |
| R3-39 | S | bk-projekt-wsi | NOWA kolizja 'Goods Production' / 'Items Produced', czarny krag 180 px, siatka od krawedzi popupu, pomaranczowa poswiata, wystaje pasek 'Infrastructure' i PAUSED | Items Produced osobny wiersz (+24 px), krag ukryty albo ikona w ramce, siatka z marginesem 24 px, zaznaczenie mosiezny pierscien, popup zakrywa pasek zakladek |
| R3-40 | S | bk-krolestwo-grupy, bk-populacja, dipl-darowizna, bk-gildia (Economy), bk-start-kampanii, bk-tytuly, bk-kultury | grupy: LEADER na ramce portretu; populacja: naglowki nachodza na 1. wiersz; darowizna: suwak bez toru, tekst z czarnym obrysem; Economy: kontrolki czarne; start kampanii: ciemny kamien, Accept na ramie; tytuly: drzewo w rogu, podpis 4 linie; kultury: pusta polowa, Change Fascination bez stanu | podpis 6 px pod ramka; wiersz naglowka +22 px z separatorem; kontrolki z R3-11 (sprite globalne) + tekst #3a2a18 bez obrysu; start: rama i tlo B, Accept w pasie 16 px; drzewo wysrodkowane, komorka min. 200 px, podpis max 2 linie; stan nieaktywny B |
| R3-41 | S | kampania-rozmowa-bk-malzenstwo | popup bez zmian: checkboxy czarne, X 14 px, PROPOSER 6 px pod slotem, Accept na linii panelu, tlo z pikowana listwa | checkbox B, X 32 px wewnatrz ramy, podpis 16 px pod slotem, Accept w pasie 16 px nad rama, tlo gladka skora |

### Paczka r4-s624-party-inv-port (ScreenSkin624.Party.cs, .Inventory.cs, .Port.cs, tools/stylB/ekrany_party.py, Images/Ekrany624/6_leather_iron/party)

| id | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| R3-42 | K | ekran624-ekwipunek, -rozwiniety, -szukaj (i ekw-* bieg A: bordowa plyta 720x170 pod pasem) | REGRESJA: nieprzezroczysty bordowy prostokat x 590-1330, y 0-830 zaslania postac, sloty, zakladki, imie | tlo srodka przezroczyste; proporzec z makiety waski (ok. 120x520) po lewej za postacia, z-order pod tableau i slotami; bordowa plyte pod pasem usunac. Kontrola: srodek nie > 60% jednego koloru |
| R3-43 | K | druzyna-* (A), ekw-* (A), ekran624-druzyna*, okazja-druzyna-loot | REGRESJA: gora ucieta - kartusz PARTY, imie, tytuly paneli i linia wagi na y 0-60; panele 10-12 px od bokow | zjechac zawartosc o 56-64 px (gorny margines jak w Postaci), tytuly >= 16-24 px od gory, boki 16 px; kontrola: wiersz y 0-16 bez tekstu |
| R3-44 | S | ekran624-druzyna, -przewinieta, druzyna-* (A) | strzalki transferu plaskie pomaranczowe, szare kolka wiersza (x 1862), chipy Custom bez obwodki, miniatury bez ramek, naglowki z ozdobnym O; 'Brak' tylko w czesci pustych list; ostatni wiersz jencow uciety | strzalki grawerowane mosiadz 24 px, miniatury w ramce mosieznej, kolka ukryte, chip = przycisk wtorny B, naglowki kapitalikami B, znak wodny przy kazdej pustej liscie i sekcji, przewijanie pelnymi wierszami |
| R3-45 | S | ekw-handel/-lup/-schowek, ekran624-ekwipunek-rozwiniety | dlugie nazwy wchodza w kolumne #, ostatni wiersz uciety, prawa lista 85% pusta, brak Discard (koksownik), Search jasny bez obwodki; rozwiniety wiersz: oliwkowy suwak, +/- ciemne kwadraty | kolumna Name z clipem i wielokropkiem 12 px przed #, pelne wiersze, znak wodny pod krotka lista, Discard z grafika, Search jak pole B; suwak i +/- ze sprite B (R3-11) |
| R3-46 | D | port-flota, port-handel, ekran624-port, -czesc | REGRESJA: nazwa statku 'CRIMSON FA..' ucieta i przykryta piorem; Discard jaskrawa czerwien; plakietki W/A/S/D biale; miniatury z ramkami gry; statystyki zlepione / 15 px od ramy; tabliczki gorne przyciete; panel czesci 100 px pustki | tytul kapitalikami B z auto-skalowaniem albo 2 linie, pioro osobno 16 px od tytulu; Discard = niszczacy B; plakietki mosiezne; strzalka kuta; miniatury w ramce mosieznej; tabela 55/45, 24 px od ramy; tabliczki 16 px pod krawedzia; panel do zawartosci |
| R3-47 | S | ekran624-port-dymek | dymek czesci bez ramy, nachodzi na karuzele, obraz na jasnoniebieskim tle | rama B, kotwica 12 px od czesci z odbiciem od karuzeli, obraz na wglebionej skorze |
| R3-48 | M | ekran624-druzyna-upgrade | 60% pustki przy 1 wierszu, scrollbar czarny, Done ciemna skora, tytul z ozdobnym O | wysokosc do wierszy (min. 3), scrollbar B, Done glowny B, kapitaliki B |

### Paczka r4-s624-krol-encyk (ScreenSkin624.Kingdom.cs, .Encyclopedia.cs, .Quests.cs)

| id | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| R3-49 | K | ekran624-encyklopedia (bohater), -jednostka, -strona-frakcja, -strona-osada, -strona-rod | REGRESJA: tresc stron szczegolowych zakryta pustym pergaminem (na -off jest) | pergamin jako dziecko indeks 0 rodzica albo podmiana Sprite istniejacego tla - nie nowy widget na koncu listy dzieci; kontrola: obszar tresci > 5% ciemnych pikseli tekstu |
| R3-50 | K | ekran624-zadania, -zadania-stare | REGRESJA: z logu zniknely wpisy poza pierwszym ('Raided Village Count 2/3', '236 days ago...'), 430 px pustego pergaminu; ikona stanu czerwony X, Sort by bordowa plyta, scrollbar czarny, maly portret zleceniodawcy w duzym boxie | kontener wpisow ScrollablePanel CoverChildren, bez clipu do 1. elementu, sprawdzic z-order nowego tla; pasek postepu w ramce zelaza z klockami wosk/ochra; ikona stanu tusz/mosiadz; dropdown i scrollbar B; portret 96 px w ramce z imieniem |
| R3-51 | D | ekran624-krolestwo, -lenna | REGRESJA: Propose ciemnobordowy na bordowym (1,3:1), okienko kosztu puste (brak 506) | tekst #ead6a2 (nieaktywny #b89a70, >= 3:1), TextWidget kosztu w tabliczce zwiazany z InfluenceCost, wyrownany do prawej 8 px przed ikona |
| R3-52 | D | ekran624-krolestwo* (wszystkie), bk-krolestwo* (naglowek) | naglowek wyjechal 30-40 px w gore: kartusz tytulu, Storyline Wars, Leave Kingdom uciete; tytul miedzy czerwonymi pieczeciami; Leave Kingdom jaskrawy | kartusz ze srodkiem na y=68 (1080p), >= 16-24 px od gory, medaliony herbu zamiast pieczeci; Leave Kingdom = niszczacy B; portret lidera w calosci |
| R3-53 | S | ekran624-krolestwo-dyplomacja | REGRESJA: aktywna zakladka DIPLOMACY podniesiona 12 px, napis na krawedzi; sekcje Alliances puste z kreskami, tytul przyklejony do ikony, ostatni wiersz uciety | ten sam offset Y aktywnej zakladki; sekcje '* WARS * / * ALLIANCES * / * PACTS *', pusta = 'None' kursywa, kreski usunac, 16 px od ikony, pelne wiersze |
| R3-54 | D | ekran624-krolestwo-klany | nie przebudowane: goly tekst nazwy, olbrzymi pusty proporzec + drugi, MEMBERS/FIEFS innym krojem, opis dotyka ramy, przyciski stare, koszt pod przyciskiem | tabliczka nazwy, sekcje jak MILITARY, Clan.Banner 96 px bez kopii, opisy 24 px od ramy max 2 linie, przyciski B z kosztem wewnatrz |
| R3-55 | S | ekran624-krolestwo, -lenna (OWNER), -polityka, -armie | OWNER: dwa herby, nazwa 3 linie z 'Keep' ucietym, LEADER goly; polityka: efekty przyklejone do herbu, Road Tolls uciete; armie: podpisy 10-14 px 3 linie, dolny rzad uciety, komorki bez portretu, 250 px pustki | jeden herb 48 px + nazwa 2 linie z wielokropkiem, LEADER na tabliczce; sekcja '* EFFECTS *' 24 px od herbu (120 px), pelne wiersze; komorka 140 px (portret 64 + 2 linie 13 px), brak portretu = herb, naglowek '* PARTIES *' |
| R3-56 | S | ekran624-encyklopedia-lista, -szukaj, -home | filtry czarne kwadraty, szare nazwy 2:1, ostatnie wiersze uciete, strzalki blade; podpowiedzi uciete bez wielokropka i zaslaniaja okruszki; home: bialy tekst na jasnych obrazach | checkbox B 20 px, szare nazwy #6b5a40 >= 3:1, pelne wiersze, strzalki tusz; lista min. 360 px z wielokropkiem i ramka 1 px; napisy kategorii na ciemnej tabliczce |

### Paczka r4-s624-rod-kuznia (ScreenSkin624.Clan.cs, ScreenSkin624.Forge.cs, tools/stylB/ekrany_rod.py)

| id | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| R3-57 | D | ekran624-rod, -rod-czlonkowie | bledne podpisy umiejetnosci w ostatnim rzedzie (Theology/Lordship/Scholarship podpisane LEADERSHIP/STEWARD/CHARM) - zle dane | podpis z SkillObject.Name tej samej komorki, nie z tablicy 18 nazw modulo; sprawdzic 24 umiejetnosci ROT/BK |
| R3-58 | D | ekran624-rod (wszystkie zakladki), bk-rod | naglowek wyjechal w gore: kartusz 'Karda', herb, portret LEADER uciete; tabliczka LEADER nachodzi na zakladke Members | jak R3-52 (kartusz srodek y=68), herb/portret 16 px od gory, LEADER 6 px pod portretem, zakladki od prawej krawedzi tabliczki + 16 px |
| R3-59 | D | ekran624-rod* | panel FINANCE stracil wiersze Stags/Expected (na -off sa), na -czlonkowie wcale nie wyswietlony | zachowac 5 wierszy wiazania, budowac panel w OnFinalize niezaleznie od kolejnosci odswiezenia; dopisac wykres/pozycje dochodow w pustej czesci |
| R3-60 | S | ekran624-rod*, bk-rod | herb klanu pusty czerwony prostokat (naglowek i proporce za portretami czlonkow), cechy 24 px bez medalionow, nazwy umiejetnosci 8-10 px szare, kreski '-' pod cechami, zakladki mixed case; bk-rod: cien postaci wychodzi z niszy | Clan.Banner (BannerCode) w tarczy; proporce usunac albo herb 20 px; cechy w medalionach 56 px; podpisy 12 px kapitaliki #3a2a18; usunac '-'; zakladki kapitaliki jak Krolestwo; clip modelu w niszy |
| R3-61 | S | ekran624-rod-lenna, bk-rod-domena, -rod-partie, -rod-inne | Garrison Wages dotyka ramy, separator przecina 'No Coastal Guard Edict', Profit '-1...', gubernator na golej skorze; partie: nazwa ucieta, podpisy 8-10 px, 'Garrison of...' ucieta, portrety 40 px; inne: Income '+...', strzalka w srodku wiersza, ostatni wiersz uciety | wartosci z clipem 16 px od ramy, Profit min. 70-90 px, Village works padding 16 px, gubernator w ramce na tabliczce; tabliczka auto-szerokosc do 320 px, podpisy 12 px, portrety 56 px; Income min. 80 px, strzalka osobna kolumna, pelne wiersze, status na plakietce |
| R3-62 | S | ekran624-kuznia (wszystkie) | rzad filtrow tierow przy y 0-40 uciety; panele do dolu ekranu, FORGE/CRAFT na krawedzi i przygaszony; 'Difficulty: 50' przy ramie; panel Difficulty 320x550 | prawy panel y 64-1016, filtry jako checkboxy B wewnatrz, przycisk akcji 24 px nad dolem #ead6a2, etykiety 16 px od ram, panel Difficulty 200 px |
| R3-63 | S | ekran624-kuznia-historia, -kowal, -zlecenia, -szablon, -wynik-uklad, -zbroja-bk, -wytapianie, -oczyszczanie | nazwy ciete do 10 znakow, hierarchia Done/Cancel odwrocona, imie 'PRZEMYSLA-W', lista perkow ucieta, etykiety lamane na 2 linie, Difficulty neon, karty bez ikony, Done na podgladzie broni, PATTERN KNOWN zielony, spinner, czarne punktory, ostatnie wiersze uciete | nazwa 1 linia z wielokropkiem 240 px; Done glowny / Cancel wtorny (sprite R3-10); imie 18 px bez dzielenia; etykieta+wartosc 1 linia; ochra/wosk zamiast neonu; ikona klasy broni zastepcza; pas akcji 64 px pod podgladem; status ochra; punktory mosiezne; pelne wiersze; popup kowala szerokosc do kart |

### Paczka r4-s624-postac-kit (ScreenSkin624.cs, .Kit.cs, .Assets.cs, .Pismo.cs, .Room.cs, .Character.cs, .CharacterB.cs, tools/stylB/postacB, tools/stylB/ekrany.py, Images/Ekrany624/6_leather_iron/postac)

| id | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| R3-64 | D | wszystkie ekrany 624 (postac, druzyna, ekwipunek, port, zadania, krolestwo, rod, kuznia, encyklopedia), bk-postac | pas akcji w 4 wersjach: Postac osobne Cancel/Done przy pasku mapy, Druzyna/Ekw/Port zrosniety pas przyklejony do paneli, Zadania sam Done; Cancel plaski jaskrawoczerwony, Done plaski zolty; nieaktywny DONE 1,5:1 | jeden komponent pasa w Kit (Cancel wtorny skora + mosiadz 2 px, Done glowny zelazo + mosiadz 3 px #ead6a2, reset kuty medalion osobno, 16 px odstepu), nakladany z ScreenSkin624.cs na wszystkie ekrany (paczki ekranow nie rysuja wlasnego), ta sama Y, >= 16 px nad krawedzia, >= 24 px od paneli; nieaktywny #6b5a40 na przygaszonym zlocie >= 3:1 |
| R3-65 | S | ekran624-postac* | kroj sans vanilla w naglowkach kafli, tytule, zakladkach, FOCUS POINTS; zakladki DECISIONS/EDUCATION/FAITH bez paddingu i stanu aktywnej; dymek perka innym krojem | kapitaliki szeryfowe B (Pismo) we wszystkich naglowkach; zakladki padding 16 px, aktywna jasniejsza z trojkatem; jeden kroj dymkow |
| R3-66 | S | ekran624-postac-role, -cechy, -atrybut, -lista, -perk, -towarzysz | linie drzewka perkow przechodza przez zablokowane ikony (z-order), ikony rol raz wysrodkowane, raz przy prawej krawedzi | linie pod ikonami z alfa zablokowanego perka; kontener ikon rol HorizontalAlignment Center |
| R3-67 | M | ekran624-postac-atrybut, -lista | popup atrybutu: X poza rama, 250 px pustki, naglowek krojem gry; lista: brak obwodki i cienia, pierwszy wiersz przy krawedzi, zaznaczenie szersze | X 12 px wewnatrz; wysokosc do tresci; obwodka 2 px, cien 8 px, padding 8 px, wiersze 34 px, zaznaczenie w szerokosci wiersza |
| R3-68 | M | bk-postac, bk-postac-wiara | lancuszki XP jak sznurek kolek, kartusz SKILLS uciety nad panelem (y 55), zaznaczony wiersz portretow bez wyjasnienia | kuty lancuch z grafiki B, kartusz 16 px nad panelem, zaznaczenie mosiezna obwodka 3 px |

### Paczka r4-karty (Card5.cs, MenuCard622*.cs, CampMenuCard619.cs, ShopCards622*.cs, EscapeMenu623.cs, SettleMenus624.cs, *Card622.cs/*Card619.cs, tools/stylB/karty.py, stylB_core.py, sprawdz.py, Images/Card5)

| id | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| R3-69 | K | karta5-menu-* i osada-* biegu A (poza kryjowka), menu624-*, karta5-sklep-bank/-qohor/-kryjowka/-dlugi-rady | kartusz pusty bordowy proporzec (bieg A) albo herb z zlego kontekstu (Hook/Sweetport z Targaryenem/Arrynem, Bank/Qohor/rada z sokolem Eyrie) | herb = Settlement.OwnerClan.Banner (oboz/sen - gracz, niewola - porywacze); instytucje osobny znak (Bank - moneta/klucz Braavos, Qohor - koziol, kryjowka - kultura bandytow, rada - herb miasta); sprawdzic, czy pedzel tarczy nie nadpisuje ImageIdentifier we wszystkich sciezkach (Card5, MenuCard622.*, SettleMenus624) |
| R3-70 | K | karta5-*, osada-*, menu624-*, menu623x-esc, lewy panel osady | rama karty dalej 4-6 px srebrnoszara z nitami bez mosiadzu, kutych narozy i cienia; w biegu A pergamin plaski - sciezki A nie laduja nowych atlasow; w C naroza jak sruby i trzy odcienie pergaminu | sprawdzic, ktore sciezki laduja Images/Card5 i 6_leather_iron (nazwy sprite w ArmCard5*.xml); jeden 9-slice 4K: zelazo 10-12 px z faza + mosiadz 2-3 px, kute naroza 48-64 px (lisc/okucie), cien 0/6 blur 18 a 0,55; jeden plik pergaminu dla karty, nakladki i paska 6 (eksport do Gora623/Pasek623 bez edycji ich kodu) |
| R3-71 | D | karta5-menu-lewo/srodek castle/town/village/town_keep/hideout/port/vm_affairs, osada-*, rody-do-korony, ksiega-floty | lista opcji ucieta bez sygnalu, suwak goly pret; lewy panel stala wysokosc ~850 px mimo miejsca | wysokosc z tresci do y = gora paska - 24 px (85% ekranu); potem maska zaniku 24 px + przewijanie pelnymi wierszami + suwak B; obraz 70-120 px przy > 6-7 opcjach, opis max 3-4 linie wyrownany do lewej |
| R3-72 | S | karta5-*, menu624-*, gora623p-osada | tekst 5-8 px od linii podzialu w wierszach danych (uwaga Jeffa: min. 16 px); etykiety sekcji 6 px nad linia | wiersz danych min. 40-44 px przy tekscie 18 px, naglowek sekcji 16 px nad linia i 12 px pod; mniej wierszy + przewijanie zamiast sciskania |
| R3-73 | S | karta5-sklep-karczma/-kuznia/-qohor/-markietani, karta5-decyzja-*, town_wait | romb-punktor rozjezdza sie z tekstem, opcje jasnoszare bez hover (2,5:1), decyzje bez przyciskow a inne karty z przyciskami; 'Stop waiting' na czerwono | punktor do 1. linii, aktywna #3a2a18 18 px z medalionem, hover pergamin + listwa 4 px, wylaczona przygaszona z dymkiem; decyzje: dwa przyciski B w pasie; czerwien tylko dla niszczacych |
| R3-74 | S | karta5-menu-*-arm_camp_drill_wait, -arm_sleep_wait | brak tytulu (60 px pustki), podpis paska '0 hour' przy polowie, 'Hour 21:00, day' w nocy, godzina inna niz zegar mapy | tytul 'CAMP - DRILL' / 'CAMP - NIGHT' (albo nazwa armii), podpis z tego samego zrodla co pasek, pora z CampaignTime.IsNightTime, odswiezanie co tick |
| R3-75 | S | karta5-menu-*-hideout_place, osada-kryjowka | tekst gry '(Undefined hideout type)', podtytul 12-13 px | odfiltrowac prefiks (typ z kultury bandytow albo pominac), podtytul 15-16 px jak inne karty |
| R3-76 | S | karta5-menu-*-village/-castle/-town/-dungeon/-backstreet/-keep, osada-*, encounter | obrazy przypadkowe (wies = gora i niebo), zaulki i twierdza bez obrazu, rycina areny prymitywny wektor; encounter - tors bez focal | komplet rycin sepia jednej kreski (wies, zamek, miasto, lochy, zaulek/karczma, twierdza, oboz, kryjowka, arena wg kotwicy) albo kadr do focal point; slot obrazu zawsze obecny |
| R3-77 | S | karta5-podpowiedz, -rachunek, -rachunek-rozwiniety, -ksiega-floty, -ksiega-rodu, -ziemia-oferta | atrapa 'Prototype: ... sample figures', wartosci zawijane, ostatni wiersz uciety; ksiegi sciana tekstu, wiele kolorow liczb, przyciski roznych rozmiarow | usunac dopisek i podpiac dane; etykieta 60% / wartosc 40% bez zawijania; tabele etykieta/wartosc z naglowkami; czerwien strata / zielen zysk tylko w wartosciach; przyciski pasa 200x40 |
| R3-78 | S | menu623x-esc | 'Exit to Main Menu' wyglada na wylaczony, kartusz z pustym proporcem, ikona myszy Game Tips nachodzi na tekst, strzalki czarne | stan wylaczony z IsDisabled, herb gracza albo inicjal/korona, ikona klawisza w plakietce 20 px wyrownana, strzalki mosiezne groty (font przyciskow - R3-16 glob-material) |

### Paczka r4-autotest (StewardReport618*.cs, GUI/Prefabs/ArmStewardReport618.xml, tools/raport618, AutotestBattleKit.cs)

| id | waga | widoki | co | jak naprawic |
|---|---|---|---|---|
| R3-79 | D | wszystkie | brak kontroli regresji: zdjecia z zaslonieta trescia przeszly bez alarmu | kontrole pikselowe po kazdym zdjeciu, wynik w logu i raporcie: (a) srodek ekranu nie > 60% jednego koloru (ekwipunek, popupy Diplomacy, rozmowa); (b) pas y 0-16 bez tekstu/ramy ucietej (porownanie gornych 60 px z -off); (c) strony encyklopedii i log zadan: > 5% ciemnych pikseli tekstu w obszarze tresci, nie mniej niz -off |
| R3-80 | D | dymek623n-podpowiedz, -zloto, dymek625-legendary-smith, kampania-powiadomienie, karta5-pasek, dziennik623-*, pasek623-* | zle zdjecia: brak dymka/powiadomienia, klatka zaniku, dymek osady uciety nad paskiem | najechac na element i czekac na alfa 1 >= 500 ms; powiadomienie wywolac i czekac; przed zdjeciami paska/dziennika kursor w neutralny rog i zanik dymka; brak polprzezroczystych warstw (porownanie 2 klatek) |
| R3-81 | D | wszystkie (zwoje, logi) | na zdjeciach zwoje 'Decreased morale by 5', 'Villages around...', log 'You have gained 6 influence', zwoje dekretu na -off | przed kazdym zdjeciem InformationManager.Clear, zamkniecie zwojow i powiadomien mapy, wyczyszczenie logu mapy i logow modow; zdjecie dopiero po zaniku |
| R3-82 | S | pary -off (osada-czekanie, gora623p-osada, osada-miasto, encounter) | -off w innym stanie (inna karta, kamera, liczebnosc) | -off od razu po -on w tym samym menu i pozycji, gra zapauzowana, bez ruchu kamery |
| R3-83 | S | brakujace: bee-ksiega, ekran624-postac-edukacja, -postac-wiara, misja-esc, scena-opcje, scena-rbm-status, gora623p-spotkanie, arena; zadania-stare = duplikat; bk-gildia = Economy | kroki pominiete albo zle | przywrocic kroki (bee-ksiega po >= 1 dniu ze sledzonymi miastami, edukacja, wiara), zadania-stare z innym zadaniem, bk-gildia -> wlasciwy ekran albo nazwa bk-ekonomia; misja w scenie dluzsza (nie konczyc przed opcje/esc), Esc: czekac do 5 s na >= 3 przyciski i bez tego nie robic zdjecia |
| R3-84 | S | wszystkie (gora ekranu), misja-zabici | napis ReShade zaslania gorne 55 px (tabliczki, kartusze, kill feed) | odczekac 10-15 s na zanik ReShade przed pierwszym zdjeciem (albo powtorzyc zdjecie, gdy lewy gorny rog rozni sie od -off); kill feed: zdjecie po 1-2 zabiciach |
| R3-85 | M | okazja-druzyna-loot | postac naga na zdjeciu | przed zdjeciem dac postaci pelny ekwipunek |

## 4. Paczki rundy 4 (zakresy plikow rozlaczne; CHANGELOG.md wspolny)

| paczka | usterki | zakres plikow | szac. zysk sumy ocen |
|---|---|---|---|
| r4-s624-krol-encyk | R3-49..56 | ScreenSkin624.Kingdom/.Encyclopedia/.Quests.cs | +40 |
| r4-s624-party-inv-port | R3-42..48 | ScreenSkin624.Party/.Inventory/.Port.cs, ekrany_party.py, Images/Ekrany624/6_leather_iron/party | +38 |
| r4-bk-dipl | R3-34..41 | Skin299New.Bk.cs, BkParch624.cs, BkBridge624.cs, Arm624Bk*.xml, Arm299Dipl*.xml | +35 |
| r4-misja | R3-24..28 | Skin299Mission*.cs, tools/stylB/misja, Images/Misja299, 1 linia SubModuleMain | +22 |
| r4-karty | R3-69..78 | Card5.cs, MenuCard622*.cs, CampMenuCard619.cs, ShopCards622*.cs, EscapeMenu623.cs, SettleMenus624.cs, karty.py, stylB_core.py, Images/Card5 | +45 |
| r4-glob-okna | R3-1..8 | GlobalSkin299.cs, .Sweep.cs, .Layout.cs | +25 |
| r4-glob-material | R3-9..16 | GlobalSkin299.Assets.cs, .Ink.cs, tools/stylB/globalna, Images/Global299 | +22 |
| r4-nowe-skorki | R3-29..33 | Skin299New.cs, .Conv/.Barter/.Event/.Wars/.Menu/.Ledger/.Log/.Assets.cs, Images/Nowe299 | +12 |
| r4-s624-rod-kuznia | R3-57..63 | ScreenSkin624.Clan.cs, .Forge.cs, ekrany_rod.py | +20 |
| r4-s624-postac-kit | R3-64..68 | ScreenSkin624.cs, .Kit/.Assets/.Pismo/.Room/.Character/.CharacterB.cs, postacB, ekrany.py, Images/.../postac | +18 |
| r4-mapa-nakladki | R3-17..23 | MenuOverlaySkin623*.cs, MapBarSkin623*.cs, NameplateFontUi.cs, MapChatLog*.cs, ParchTip623.cs, ParchGameTip623.cs, SteelTooltip.cs, gora.py, pasek*.py, Images/Gora623, Images/Pasek623 | +20 |
| r4-autotest | R3-79..85 | StewardReport618*.cs, ArmStewardReport618.xml, tools/raport618, AutotestBattleKit.cs | +15 (zle zdjecia) |

Zaleznosci: sprite przyciskow i kontrolek (R3-10, R3-11) robi glob-material i nadaje nazwy brushy; paczki ekranow tylko ich uzywaja (do czasu scalenia - lokalny fallback). Pas akcji 624 (R3-64) jest w Kit i naklada sie z ScreenSkin624.cs; paczki ekranow usuwaja swoje wlasne pasy, ale nie rysuja nowych. Pergamin wspolny (R3-70) generuje r4-karty w stylB_core.py; Gora623/Pasek623 tylko podmieniaja plik.

## 5. Widoki >= 9

Brak. Najblizej: rot-wydarzenie 7,5; ekran624-postac / -perk / -towarzysz / -wejscie, ekran624-druzyna-upgrade, karta5-decyzja-poslaniec / -sukcesja / -reach-do-korony, karta5-qohor625-nauka*, karta5-sklep-zajazd / -naprawy / -dom-wioska / -ksiega-wsi, menu624-624-zamek-*, dziennik623-rozwiniety / -zwiniety, pasek623-6, menu-ladowanie, misja-opcje, karta5-menu-lewo-town_wait_menus - po 7.
