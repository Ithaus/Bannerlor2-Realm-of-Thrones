# Krytyka R1 - styl B po rundzie 1 poprawek (foto-r1a, foto-r1b, foto-r1c), synteza 5 krytykow

**Srednia ogolna: 4,99 / 10** (229 unikalnych widokow; widok oceniany w kilku grupach = srednia tych ocen).
Bez 13 zlych zdjec (widok nie byl widoczny na zdjeciu): **5,13 / 10** (216 widokow).
Widokow < 9: **229 z 229**. Najwyzsza ocena: menu-ladowanie 7. Cel 9/10 AAA jest daleko: brakuje ok. 4 pkt.

## 0. Podsumowanie

| Grupa | Widokow | Srednia R1 | Bez zlych zdjec |
|---|---|---|---|
| A1: okna gry, BK, Diplomacy, kampania, druzyna, ekwipunek | 41 | 5,12 | 5,12 |
| A2: osady, karta osady, menu glowne, MCM, okienka, port, ROT | 51 | 5,28 | 5,28 |
| C1: 9 ekranow 624 | 52 | 4,80 | 4,83 |
| C2: karty, menu 624, Esc, dymki, dziennik, pasek | 73 | 5,23 | 5,43 |
| B: misja, bitwa, arena, scena, okazja | 25 | 4,04 | 4,58 |
| **Ogolem (unikalne)** | **229** | **4,99** | **5,13** |

Wedlug rodzaju widoku: pasek mapy 6,1; karty/osady/menu 624 5,17; okna gry/BK/kampania 5,12; MCM/okienka/port/ROT/dymki/dziennik 4,92; ekrany 624 4,80; misja/arena/scena 3,87.

### Porownanie z kryt-a1 (5,09) i kryt-c1 (5,2)

- **Widoki z A1** (28 wspolnych, bez zlych zdjec): **5,12 -> 5,40** (+0,28). Lepiej 16, gorzej 10, bez zmian 2.
  Najwiekszy postep: menu-glowne 3,5 -> 6; kampania-wyglad 3,75 -> 6 (pasek narzedzi widoczny, suwaki mosiezne); mcm-lista 4,75 -> 6,5; kampania-opcje 4,5 -> 6 (jeden ksztalt zakladek, suwaki); mcm-lista-inny-mod 4,75 -> 6; bk-start-kampanii (karty w skorze); okienka +0,25-0,5.
  Spadki: bk-postac 6 -> 5, kampania-zapis-wczytaj 4,75 -> 4 (baner zaslania), kampania-herb-studio 4,5 -> 4, town_wait_menus -1. Przyczyna: nowy kartusz tytulu i grubsza rama z warstwy globalnej (regresje), ktorych w A1 nie bylo.
- **Widoki z C1** (105 wspolnych, bez zlych zdjec): **5,23 -> 5,09** (-0,14). Lepiej 10, gorzej 35, bez zmian 60.
  Poprawione: ekran624-postac 4 -> 6 (drzewko perkow), dymek623n-zloto 3,5 -> 5, postac-edukacja i postac-wiara 3 -> 4, zadania i port +0,5, menu624 zamek-barracks +0,5.
  Bez zmian: 60 widokow, prawie wszystkie karty karta5 i sklepy (Card5.cs nie ruszony: wieniec, rama, pusty pergamin), wiekszosc 624.
  Gorzej: ostrzejsza ocena krolestwa i rodu 624 (-0,5 do -1,5), lewe menu osady (-0,5 do -0,8: wieniec teraz przecina nazwe), kuznia -0,5. Dodatkowo 5 widokow C2 spadlo do 2 przez zle zdjecia (ksiega rodu, 2 dymki, dziennik).
- **Wniosek:** runda 1 dala realny postep tylko tam, gdzie zmieniono zasoby warstwy globalnej (menu glowne, opcje, MCM, edytor wygladu, okienka). Nie zrobiono przebudowy ekranow wg makiet (Rod, Krolestwo, Postac, Ekwipunek, Druzyna), karty Card5 ani materialu (pergamin, rama). Warstwa globalna wprowadzila 2 regresje (kartusz tytulu, rama na zewnatrz), ktore zjadly czesc zysku.

### Co poprawiono (potwierdzone na zdjeciach)
G1 pasek narzedzi edytora wygladu; G2 suwaki mosiezne; G10 zakladki opcji jednego ksztaltu; G15 karty startu kampanii w skorze; zielony Done zniknal z Rodu BK; czerwony Cancel zniknal z Druzyny/Ekwipunku; menu glowne ma skore z mosiezna krawedzia; drzewko perkow 624 lepsze; Zadania: Done wysrodkowany; pergamin paska 6 czysty i ostry (uwaga Jeffa spelniona dla paska).

### Co zostalo z poprzednich rund (najwazniejsze)
M1 pergamin z plamami (624), M2 cienka rama, M3 wieniec karty, G1 zestaw przyciskow, G3 Done zielony w FaceGen/Banner/CampaignOptions, G5/G6/G8 pomaranczowe zaznaczenia, G7 checkbox/suwak, G8 zwoj powiadomien, G11 pas akcji pod popupem, G12 wiersze okienka-lista, E1-E3 Rod/Krolestwo/Postac wg makiet, E9-E11 Ekwipunek/Druzyna, E18-E21 encyklopedia, E25-E26 kuznia, E27/E29 przewijanie tnie wiersze, E34 pusty pergamin, P1 pusty panel notabli, P2 karta osady, N1-N3 nowe skorki, A1-A4 autotest.

## 1. Oceny wszystkich widokow (wg grup krytykow)

"przed" = ocena z kryt-a1 (srednia 4 soczewek) albo kryt-c1. "zle zdjecie" = na zdjeciu nie ma ocenianego widoku, ocena niewazna dla wygladu.

### Bieg A, czesc 1: okna gry, BK, Diplomacy, kampania, druzyna, ekwipunek - 41 widokow, srednia 5,12 (bez zlych zdjec: 5,12 z 41)

| widok | R1 | przed (A1/C1) | zmiana |
|---|---|---|---|
| bee-ksiega | 4 | - |  |
| bk-krolestwo | 5 | - |  |
| bk-krolestwo-dwor | 5 | - |  |
| bk-krolestwo-grupy | 5 | - |  |
| bk-krolestwo-kariera | 5 | - |  |
| bk-krolestwo-kraina | 5 | - |  |
| bk-krolestwo-prawa | 6 | - |  |
| bk-populacja | 5 | - |  |
| bk-postac | 5 | 6 | -1,00 |
| bk-postac-wiara | 4 | 4,25 | -0,25 |
| bk-projekt-wsi | 6 | - |  |
| bk-rod | 6 | 5,5 | +0,50 |
| bk-rod-domena | 2 | 2,25 | -0,25 |
| bk-rod-dwor | 5 | 5 | +0,00 |
| bk-start-kampanii | 6 | 5,75 | +0,25 |
| bk-tytuly | 5 | - |  |
| dipl-buntownicy | 5 | - |  |
| dipl-darowizna | 4 | - |  |
| dipl-nadanie-lenna | 6 | - |  |
| dipl-wojna | 5 | - |  |
| druzyna-jency | 6 | - |  |
| druzyna-lup | 5 | - |  |
| druzyna-okup | 6 | - |  |
| druzyna-wymiana | 5 | - |  |
| druzyna-zaloga | 6 | - |  |
| ekw-handel | 6 | - |  |
| ekw-schowek | 6 | - |  |
| kampania-armia-zbiorka | 5 | - |  |
| kampania-herb-edytor | 6 | 5,75 | +0,25 |
| kampania-herb-studio | 4 | 4,5 | -0,50 |
| kampania-krolestwo-armia | 5 | 4,75 | +0,25 |
| kampania-opcje-kampanii | 5 | 4,75 | +0,25 |
| kampania-opcje | 6 | 4,5 | +1,50 |
| kampania-powiadomienie | 6 | 6 | +0,00 |
| kampania-rozmowa-barter | 4 | - |  |
| kampania-rozmowa-bk-malzenstwo | 4 | - |  |
| kampania-rozmowa | 6 | - |  |
| kampania-szybkie-info | 5 | 5,5 | -0,50 |
| kampania-wyglad | 6 | 3,75 | +2,25 |
| kampania-zapis-jako | 5 | 4,75 | +0,25 |
| kampania-zapis-wczytaj | 4 | 4,75 | -0,75 |

### Bieg A, czesc 2: osady, karta osady, menu glowne, MCM, okienka, port, ROT - 51 widokow, srednia 5,28 (bez zlych zdjec: 5,28 z 51)

| widok | R1 | przed (A1/C1) | zmiana |
|---|---|---|---|
| gora623p-osada (zdjecie = ekran ladowania, ocena z -off) | 4,5 | 4,75 | -0,25 |
| karta5-menu-lewo-town | 5,5 | 5,5 | +0,00 |
| karta5-menu-lewo-castle | 5,5 | 6,5 | -1,00 |
| karta5-menu-srodek-castle | 5,5 | - |  |
| karta5-menu-lewo-castle_dungeon | 5 | - |  |
| karta5-menu-srodek-castle_dungeon | 5 | - |  |
| karta5-menu-lewo-hideout_place | 5,5 | - |  |
| karta5-menu-srodek-hideout_place | 5,5 | - |  |
| karta5-menu-lewo-port_menu | 5 | - |  |
| karta5-menu-srodek-port_menu | 5 | - |  |
| karta5-menu-lewo-town_arena | 5 | - |  |
| karta5-menu-srodek-town_arena | 5 | - |  |
| karta5-menu-lewo-town_backstreet | 5,5 | - |  |
| karta5-menu-srodek-town_backstreet | 5,5 | - |  |
| karta5-menu-lewo-town_keep | 5 | - |  |
| karta5-menu-srodek-town_keep | 5 | - |  |
| karta5-menu-lewo-town_keep_dungeon | 5 | - |  |
| karta5-menu-srodek-town_keep_dungeon | 5 | - |  |
| karta5-menu-lewo-town_wait_menus | 5 | 5,75 | -0,75 |
| karta5-menu-srodek-town_wait_menus | 5 | 5,75 | -0,75 |
| karta5-menu-lewo-village | 5,5 | 6,5 | -1,00 |
| karta5-menu-srodek-village | 5,5 | - |  |
| mcm-lista | 6,5 | 4,75 | +1,75 |
| mcm-lista-armoury | 6 | 5,25 | +0,75 |
| mcm-lista-inny-mod | 6 | 4,75 | +1,25 |
| menu-glowne | 6 | 3,5 | +2,50 |
| menu-ladowanie | 7 | 7,25 | -0,25 |
| okienko-lista | 6 | 6,12 | -0,12 |
| okienko-tak-nie | 6,5 | 6 | +0,50 |
| okienko-tekst | 6,5 | 6,25 | +0,25 |
| osada-miasto | 5,5 | - |  |
| osada-arena | 5 | - |  |
| osada-czekanie | 5 | - |  |
| osada-kryjowka | 5,5 | - |  |
| osada-lochy | 5 | - |  |
| osada-port-menu | 5 | - |  |
| osada-twierdza | 5 | - |  |
| osada-wies | 5,5 | - |  |
| osada-zamek | 5,5 | - |  |
| osada-zamek-lochy | 5 | - |  |
| osada-zaulki | 5,5 | - |  |
| osada-ranking-turniejow | 4 | - |  |
| osada-werbunek | 4,5 | - |  |
| osada-zamek-werbunek | 4,5 | - |  |
| osada-wybor-oddzialu | 4 | - |  |
| osada-zarzadzanie | 4 | - |  |
| port-flota | 6 | - |  |
| port-handel | 6 | - |  |
| rot-wojny-fabularne | 4,5 | - |  |
| rot-wydarzenie | 4 | - |  |
| pasek623-6 (domyslny C1 pergamin w zelazie) | 6 | - |  |

### Bieg C, czesc 1: 9 ekranow 624 - 52 widokow, srednia 4,8 (bez zlych zdjec: 4,83 z 51)

| widok | R1 | przed (A1/C1) | zmiana |
|---|---|---|---|
| ekran624-postac | 6 | 4 | +2,00 |
| ekran624-postac-atrybut | 5,5 | - |  |
| ekran624-postac-cechy | 6 | - |  |
| ekran624-postac-edukacja | 4 | 3 | +1,00 |
| ekran624-postac-lista | 4,5 | 4 | +0,50 |
| ekran624-postac-perk | 5 | - |  |
| ekran624-postac-role | 6 | - |  |
| ekran624-postac-towarzysz | 6 | - |  |
| ekran624-postac-wejscie | 3 | 3 | +0,00 |
| ekran624-postac-wejscie-po | 6 | - |  |
| ekran624-postac-wiara | 4 | 3 | +1,00 |
| ekran624-ekwipunek | 5 | 5 | +0,00 |
| ekran624-ekwipunek-rozwiniety | 4,5 | 4,5 | +0,00 |
| ekran624-ekwipunek-szukaj | 5 | - |  |
| ekran624-ekwipunek-styl3 (zle zdjecie) | 3 | - |  |
| ekran624-druzyna | 5 | 5 | +0,00 |
| ekran624-druzyna-przewinieta | 5 | - |  |
| ekran624-druzyna-werbunek | 4 | - |  |
| ekran624-zadania | 5,5 | 5 | +0,50 |
| ekran624-zadania-stare | 5,5 | - |  |
| ekran624-krolestwo | 4,5 | 4,5 | +0,00 |
| ekran624-krolestwo-lenna | 4,5 | 4,5 | +0,00 |
| ekran624-krolestwo-armie | 4 | 4 | +0,00 |
| ekran624-krolestwo-bk | 3,5 | 4 | -0,50 |
| ekran624-krolestwo-dyplomacja | 3,5 | 4,5 | -1,00 |
| ekran624-krolestwo-klany | 5 | 5 | +0,00 |
| ekran624-krolestwo-polityka | 5 | 5,5 | -0,50 |
| ekran624-rod | 4,5 | 5 | -0,50 |
| ekran624-rod-czlonkowie | 5 | 5 | +0,00 |
| ekran624-rod-inne | 4,5 | 5,5 | -1,00 |
| ekran624-rod-lenna | 4 | 4 | +0,00 |
| ekran624-rod-partie | 4 | 5,5 | -1,50 |
| ekran624-encyklopedia | 5 | 5 | +0,00 |
| ekran624-encyklopedia-home | 6 | 6 | +0,00 |
| ekran624-encyklopedia-szukaj | 5 | 5,5 | -0,50 |
| ekran624-encyklopedia-jednostka | 5 | 5,5 | -0,50 |
| ekran624-encyklopedia-lista | 5 | 5 | +0,00 |
| ekran624-encyklopedia-strona-frakcja | 4 | 5 | -1,00 |
| ekran624-encyklopedia-strona-osada | 4,5 | 5 | -0,50 |
| ekran624-encyklopedia-strona-rod | 4,5 | 5 | -0,50 |
| ekran624-port | 5,5 | 5 | +0,50 |
| ekran624-port-czesc | 5 | 5 | +0,00 |
| ekran624-port-dymek | 5,5 | 5,5 | +0,00 |
| ekran624-kuznia | 5 | 5,5 | -0,50 |
| ekran624-kuznia-historia | 4 | 4 | +0,00 |
| ekran624-kuznia-kowal | 4,5 | 5 | -0,50 |
| ekran624-kuznia-oczyszczanie | 6 | 6 | +0,00 |
| ekran624-kuznia-szablon | 5 | 5 | +0,00 |
| ekran624-kuznia-wynik-uklad | 4 | 4,5 | -0,50 |
| ekran624-kuznia-wytapianie | 5,5 | 6 | -0,50 |
| ekran624-kuznia-zbroja-bk | 5 | 5,5 | -0,50 |
| ekran624-kuznia-zlecenia | 5 | 5 | +0,00 |

### Bieg C, czesc 2: karty karta5, menu 624, Esc, dymki, dziennik, pasek - 73 widokow, srednia 5,23 (bez zlych zdjec: 5,43 z 68)

| widok | R1 | przed (A1/C1) | zmiana |
|---|---|---|---|
| karta5-decyzja-kronika-wybor | 6 | 6 | +0,00 |
| karta5-decyzja-okup-oblegajacy | 5,5 | 5,5 | +0,00 |
| karta5-decyzja-okup-obronca | 5,5 | 5,5 | +0,00 |
| karta5-decyzja-poslaniec | 5,5 | 5,5 | +0,00 |
| karta5-decyzja-pozyczka-korony | 5,5 | 5,5 | +0,00 |
| karta5-decyzja-przejscie-384 | 6 | 6 | +0,00 |
| karta5-decyzja-reach-do-korony | 6 | 6 | +0,00 |
| karta5-decyzja-rody-do-korony | 6 | 6 | +0,00 |
| karta5-decyzja-sukcesja | 6 | 6,5 | -0,50 |
| karta5-decyzja-twierdza-374 | 6 | 6 | +0,00 |
| karta5-decyzja-unia-polnocy | 5,5 | 5,5 | +0,00 |
| karta5-decyzja-ziemia-lista | 5,5 | 6 | -0,50 |
| karta5-decyzja-ziemia-oferta | 5 | 5 | +0,00 |
| karta5-ksiega-rodu (zle zdjecie) | 2 | 5,5 | -3,50 |
| karta5-lup | 6 | 6 | +0,00 |
| karta5-lup-rozwinieta | 6 | 6 | +0,00 |
| karta5-menu-lewo-arm_cm_affairs_menu | 6 | 6,5 | -0,50 |
| karta5-menu-lewo-arm_cm_barracks_menu | 6 | 6 | +0,00 |
| karta5-menu-lewo-arm_vm_affairs_menu | 6 | 6,5 | -0,50 |
| karta5-menu-lewo-castle | 6 | 6,5 | -0,50 |
| karta5-menu-lewo-town | 6 | 5,5 | +0,50 |
| karta5-menu-lewo-town_wait_menus | 5 | 5,75 | -0,75 |
| karta5-menu-lewo-village | 6 | 6,5 | -0,50 |
| karta5-menu-srodek-arm_cm_affairs_menu | 5 | 5 | +0,00 |
| karta5-menu-srodek-arm_cm_barracks_menu | 6 | 5,5 | +0,50 |
| karta5-menu-srodek-arm_vm_affairs_menu | 5 | 5 | +0,00 |
| karta5-menu-srodek-town_wait_menus | 4,5 | 5,75 | -1,25 |
| karta5-okienko-wiele | 5 | 5,5 | -0,50 |
| karta5-pasek | 5 | 6 | -1,00 |
| karta5-podpowiedz | 5 | 5,5 | -0,50 |
| karta5-qohor625-nauka | 6 | 6 | +0,00 |
| karta5-qohor625-nauka-bez-perku | 6 | 6 | +0,00 |
| karta5-qohor625-nauka-zdana | 5,5 | 5,5 | +0,00 |
| karta5-qohor625-wiesc | 5,5 | 5,5 | +0,00 |
| karta5-rachunek | 5,5 | 6 | -0,50 |
| karta5-rachunek-rozwiniety | 5,5 | 5,5 | +0,00 |
| karta5-sklep-bank | 6 | 6 | +0,00 |
| karta5-sklep-dlugi-rady | 6 | 6 | +0,00 |
| karta5-sklep-dom-rodzinny | 5 | 5 | +0,00 |
| karta5-sklep-dom-wioska | 4,5 | 4,5 | +0,00 |
| karta5-sklep-karczma | 5 | 5 | +0,00 |
| karta5-sklep-kryjowka | 5 | 5 | +0,00 |
| karta5-sklep-ksiega-wsi | 6 | 6 | +0,00 |
| karta5-sklep-kuznia | 5 | 5 | +0,00 |
| karta5-sklep-markietani | 5 | 5 | +0,00 |
| karta5-sklep-musztra | 5,5 | 5,5 | +0,00 |
| karta5-sklep-naprawy | 5 | 5 | +0,00 |
| karta5-sklep-plotki | 6 | 6 | +0,00 |
| karta5-sklep-pozyczka-miasta | 6 | 6 | +0,00 |
| karta5-sklep-qohor | 4,5 | 5 | -0,50 |
| karta5-sklep-tablica | 4,5 | 4,5 | +0,00 |
| karta5-sklep-wioska-poboczna | 5 | 5 | +0,00 |
| karta5-sklep-wioska-wlasna | 4,5 | 4,5 | +0,00 |
| karta5-sklep-wioska-wrogo | 4,5 | 5 | -0,50 |
| karta5-sklep-wozownia | 5 | 5,5 | -0,50 |
| karta5-sklep-zajazd | 4,5 | 4,5 | +0,00 |
| gora623p-osada | 6 | 4,75 | +1,25 |
| menu624-624-wies-affairs | 5 | 5 | +0,00 |
| menu624-624-zamek-affairs | 5 | 5 | +0,00 |
| menu624-624-zamek-barracks | 6 | 5,5 | +0,50 |
| menu623x-esc | 5,5 | 6 | -0,50 |
| dymek623n-podpowiedz (zle zdjecie) | 2 | 5 | -3,00 |
| dymek623n-wlasciwosci (zle zdjecie) | 2 | 5 | -3,00 |
| dymek623n-zloto | 5 | 3,5 | +1,50 |
| dymek625-legendary-smith | 4,5 | 4 | +0,50 |
| dziennik623-rozwiniety (zle zdjecie) | 2 | 4,5 | -2,50 |
| dziennik623-zamkniety | 5 | 5 | +0,00 |
| dziennik623-zwiniety | 2 | 4,5 | -2,50 |
| pasek623-6 (domyslny C1 pergamin w zelazie) | 7 | - |  |
| pasek623-7 | 6,5 | - |  |
| pasek623-8 | 6,5 | - |  |
| pasek623-9 | 6 | - |  |
| pasek623-1..5+orn0-3 (zle zdjecie) | 5 | - |  |

### Bieg B: misja, bitwa, arena, scena, okazja - 25 widokow, srednia 4,04 (bez zlych zdjec: 4,58 z 18)

| widok | R1 | przed (A1/C1) | zmiana |
|---|---|---|---|
| misja-hud | 4 | - |  |
| misja-esc | 1,5 | - |  |
| misja-opcje | 6,5 | - |  |
| misja-rbm-status (zle zdjecie) | 3 | - |  |
| misja-rozkazy (zle zdjecie) | 3 | - |  |
| misja-szyk | 4 | - |  |
| misja-tablica (zle zdjecie) | 3,5 | - |  |
| misja-zabici | 4 | - |  |
| misja-koniec (zle zdjecie) | 3,5 | - |  |
| arena-hud | 4,5 | - |  |
| arena-opcje | 6,5 | - |  |
| scena-hud | 4,5 | - |  |
| scena-esc | 1,5 | - |  |
| scena-rbm-status (zle zdjecie) | 3,5 | - |  |
| okazja-druzyna-loot | 4,5 | - |  |
| gora623p-osada | 5,5 | 4,75 | +0,75 |
| gora623p-spotkanie | 5,5 | - |  |
| karta5-menu-lewo-encounter (zle zdjecie) | 1 | - |  |
| karta5-menu-lewo-prisoner_wait (zle zdjecie) | 1 | - |  |
| karta5-menu-lewo-town | 5,5 | 5,5 | +0,00 |
| karta5-menu-lewo-town_arena | 5 | - |  |
| karta5-menu-lewo-town_wait_menus | 5 | 5,75 | -0,75 |
| karta5-menu-srodek-encounter | 5 | - |  |
| karta5-menu-srodek-town_arena | 5 | - |  |
| karta5-menu-srodek-town_wait_menus | 4,5 | 5,75 | -1,25 |

## 2. Usterki bez duplikatow (wg zespolu i wagi)

Waga: K = krytyczna, D = duza, S = srednia, M = mala. "R" = regresja rundy 1. W nawiasie kody z kryt-a1/kryt-c1, jesli usterka zostala z poprzedniej rundy. Zgloszenia 5 krytykow polaczono w 74 usterki.

### GLOBALNA (GlobalSkin299*, Images/Global299, mapa podmian pedzli) - 20

**GL1 [K, R] Kartusz tytulu popupu rozjechany z napisem.** Widoki: kampania-opcje-kampanii, kampania-armia-zbiorka, kampania-krolestwo-armia, osada-ranking-turniejow, osada-werbunek, osada-zamek-werbunek, osada-wybor-oddzialu, osada-zarzadzanie. Napis lezy na gornej albo dolnej krawedzi kartusza (Leaderboard: 0 px do linii), pod/nad nim pusta ciemna skrzynka ok. 470x80 z rombami, w Manage zaslania koszyk.
Jak naprawic: pedzel kartusza na widgecie tekstu tytulu (nie na rodzicu) albo ten sam VerticalAlignment/MarginTop. Kartusz 40-48 px, tekst pionowo na srodku, min. 8 px marginesu, kartusz pol nad / pol pod gorna rama, min. 16 px od tresci. Gdzie sie nie da: zostawic luk gry i podmienic tylko teksture na zelazo B. Nigdy pusty kartusz.

**GL2 [K, R] Rama okna i ramka portretu rysowane na zewnatrz - przykrywaja przyciski i podpisy.** Widoki: osada-zarzadzanie, osada-ranking-turniejow (Done prawie caly pod rama), osada-werbunek, osada-zamek-werbunek (Cancel/Done przeciete w polowie), bk-krolestwo, bk-krolestwo-kraina, bk-krolestwo-grupy, ekran624-krolestwo-bk (HEIR/LEADER uciete). Na -off wszystko cale.
Jak naprawic: podmieniac tylko pedzel tla, bez zmiany wymiarow i marginesow widgetu; obrys rysowany do srodka (9-slice z przezroczystym marginesem zewnetrznym = 0). Jesli rama musi byc grubsza: pas przyciskow wyzej w kolejnosci rysowania. Test: na 4 widokach osady Done/Cancel cale z min. 12 px do ramy, podpis pod portretem BK min. 4 px pod rama.

**GL3 [K] Menu Esc w misji: pusta kamienna plyta bez przyciskow.** Widoki: misja-esc, scena-esc (1,5). Mozliwy wyscig ze zdjeciem (zrobione w tej samej sekundzie co "grafika wczytana") albo przezroczyste sprite'y przyciskow EscapeMenu misji.
Jak naprawic: najpierw sprawdzic recznie (Esc w bitwie, warstwa calosc). Jesli przyciski znikaja: przywrocic alfe sprite'ow przyciskow EscapeMenu w podmianie 299. Plyta Esc w stylu B: rama zelazo+mosiadz 12 px, tlo skora, przyciski jak w Opcjach. W autotescie zdjecie dopiero po "styl B na 152 sprite'ach" + 1 s.

**GL4 [D] Brak jednego zestawu przyciskow B (G1, G3).** Done zielony zelek z zolto-zielona obwodka (kampania-herb-edytor, -herb-studio, -wyglad, -opcje-kampanii); Done oliwkowy/szary (kampania-opcje, misja-opcje, arena-opcje - wyglada na wylaczony); Done MCM z gruba jaskrawozolta obwodka; Ready w szyku oliwkowy; Save/Load szare z blaskiem; Delete czerwony blysk z bialym konturem (zapis-*); Cancel postaci 624 czerwony blysk; karty karta5 i menu Esc = plaskie prostokaty, "Return to the Game" zielony tekst, Save As/Load/Exit szare; 624: kazdy ekran inny Done (z pieczecia, bez, czarny, jasnozolty); okienka: glowny i wtorny prawie identyczne; male przyciski nieaktywne (Grant Fief, Support, Make Peace) zlewaja sie z pergaminem.
Jak naprawic: jeden zestaw w 4K, stany normal/hover/pressed/disabled, dopisany do mapy podmian dla FaceGen, BannerEditor, CampaignOptions, Options (kampania i misja), MCM, SaveLoad, Deployment, kart i 624:
- glowny (Done/Confirm/Accept/Return/Ready): czarne zelazo, mosiezny rant 3 px #a8833e, tekst #ead6a2 wersalikami, opcjonalnie pieczec jako czesc 9-slice;
- wtorny (Cancel/Back): ciemna skora z ciemnym brazem;
- niszczacy (Delete/Leave Kingdom/Disband): matowy wosk #8a1a14, bez bialego konturu;
- reset: kuty medalion mosiezny;
- nieaktywny: metal przygaszony do 60-70%, tekst #6b5a40, wyrazny obrys. Zero zieleni i pomaranczu.

**GL5 [D] Pas akcji popupu: przyciski pod/na ramie, odstep < 16 px (G11).** Army Management (przyciski y~1022, rama 1008; w Krolestwie na pasku mapy), Donate Gold (Cancel/Accept 40 px pod popupem bez ramy), okienko-tak-nie / -tekst (10-12 px), MCM i opcje misji (0-5 px od krawedzi ekranu), bk-start-kampanii (Accept 0 px od kart), rot-wydarzenie (Continue przy krawedzi), kuznia-wynik (Done poza rama), druzyna-werbunek (Done poza popupem).
Jak naprawic: pedzel popupu z wlasnym pasem akcji 64 px wewnatrz ramy; przyciski 16 px od ramy, od tresci i od siebie. Gdy przyciski naleza do szablonu gry: przesunac kontener w gore o wysokosc pasa i powiekszyc popup. Ekranowe Cancel/Done min. 16 px nad krawedzia ekranu.

**GL6 [D] Dolny pas Cancel / reset / Done w stylu gry.** Widoki: osada-wybor-oddzialu (cala rama i tlo z kamienia, karty oddzialow plaska bordowa skora z jaskrawozielonymi paskami), osada-werbunek, osada-zamek-werbunek, port-flota, port-handel.
Jak naprawic: dopisac pedzle dolnego pasa PartyScreen/Recruitment/Port: skora B, mosiezna obwodka 3 px, Done jak GL4, kolo reset jako kuty medalion. Manage Troops: rama i tlo jak Recruitment, paski zdrowia #3f6b2a w ramce zelaza.

**GL7 [D] Pomaranczowe zaznaczenia i elementy Banner Buildera (G5, G6, G8).** mcm-lista-inny-mod (zaznaczony mod = pomaranczowy zelek), dipl-nadanie-lenna (zaznaczony wiersz pomaranczowy, naglowki kolumn szary kamien), kampania-herb-studio (plaski khaki, dropdown Background pomaranczowy, pola W/H/X/Y i kafle warstw z gry).
Jak naprawic: zaznaczenie = wiersz 14% ciemniejszy + listwa 6 px #8c1c1c z lewej + 1-2 px mosiadzu, tekst #ead6a2, hover +6%. Naglowek kolumn = listwa skory, wersaliki. Banner Builder w skorze B jak Character Customization, dropdown skora z mosiezna obwodka.

**GL8 [D] Kontrolki B: checkbox, suwak, dropdown, pole edycji (G6, G7).** Checkbox = czarny kwadrat (karta5-okienko-wiele, -sklep-musztra, -decyzja-ziemia-lista, ekran624-rod-inne, kuznia filtry tierow, encyklopedia filtry, kampania-rozmowa-bk-malzenstwo); suwak czarny vanilla (rod-inne Store Outputs), suwak bez toru (dipl-darowizna), suwak przewijania szara/czarna belka (bk-tytuly, krolestwo-armie, karty); dropdown czarny/bordowy/jaskrawozolty (postac-lista, zadania Sort by, encyklopedia Sort By); pola EditableText MCM czarne z podwojna szara ramka; Search w rot-wojny-fabularne z jaskrawozolta ramka.
Jak naprawic: checkbox 20 px: zelazna ramka, pergaminowe wnetrze, woskowy znacznik. Suwak: tor w ramie zelaza z mosieznym wypelnieniem, galka kuta; suwak przewijania: rynna skorzana + zelazny uchwyt. Dropdown: skora z mosiezna obwodka 1 px i kutym grotem. Pole edycji: wglebiona skora z cieniem wewnetrznym i 1 px mosiadzu. Zaznaczony wiersz listy: wtloczony pergamin -10% z mosiezna kreska z lewej.

**GL9 [D] Dymki: zaslaniaja wartosci i sa w obcej skorce (P4, G13).** Dymek wewnatrz karty zaslania kolumne wartosci (karta5-sklep-wioska-wrogo, -decyzja-okup-*, -kronika-wybor, -pozyczka-korony, -rachunek, -podpowiedz, -okienko-wiele, dymek623n-zloto, town_wait: "Fit to fight", "Your gold"); dymek perka 210x650 w lewym gornym rogu (dymek625-legendary-smith, ekran624-postac-perk); rama dymka = cienka mosiezna linia, padding 8 px, pergamin gry.
Jak naprawic: pozycja poza karta, 12 px od jej prawej krawedzi na wysokosci wiersza (unikac prostokata kolumny wartosci); dymek perka przy perku. Skorka: pergamin B, rama zelazo+mosiadz 3-4 px, padding 16 px, min. szerokosc 360 px (420 dla dlugich opisow), tekst 15 px, tytul wersalikami B, separator przed "Active / Required", wartosci 16 px od prawej ramy; min. 16 px od innych paneli i krawedzi ekranu.

**GL10 [D] Zwoj powiadomien gry na UI (G8).** Zwoj ("Your party is starving", "Your relation is increased", "1 troop have deserted") na y 90-200: na gornej nakladce i portretach notabli (gora623p-osada, karta5-sklep-zajazd, karta5-pasek), na zakladkach i naglowkach 624 (rod, rod-partie: podpis portretu na "Size"), na liscie Troops (okazja-druzyna-loot), w scenie. Material = blady zwoj gry.
Jak naprawic: sprite zwoju na tabliczke B (pergamin wyciszony, brzegi -26%, koncowki z zelaza albo skora + mosiezna listwa); pozycja: na mapie y >= 160 i miedzy panelami, w ekranach 624 ponizej gornej listwy (y >= 200) w pustej strefie albo nad paskiem statusu; min. 16 px od paneli; podpis portretu w kroju B bez nakladania na kolumny.

**GL11 [D] Log wiadomosci mapy i czat na UI.** Czarny prostokat logu (raven from..., [BEE INFO] na jaskrawej zieleni, roz/zolty) na dole lewego panelu osady (y 800-990) i jego ramie; "[ROT Atmosphere] Sound events cleared" (cyjan) na liscie jencow; logi modow (CrashScribe, RBM, Diplomacy) na pasie menu glownego.
Jak naprawic: log nad paskiem nawigacji poza lewym panelem (albo lewy panel krotszy o log + 16 px); tlo logu ciemna skora z cieniem, kolory wpisow z palety B (#ead6a2, mosiadz, wosk). [BEE INFO] tylko w trybie debug. Przy pelnoekranowych ekranach (Party, Inventory) log ukryty.

**GL12 [D] HUD misji poza stylem B.** Widoki: misja-hud, -zabici, -koniec, -tablica, arena-hud, scena-hud, misja-szyk. Identyczny z -off. Posture/Stamina gole jaskrawozielone/zolte bez ramki, "5465 / 5465" wychodzi poza pasek, paski 4 px od krawedzi, gorny pasek sil czerwono-zolty, kafle zabitych zielone/rozowe polprzezroczyste.
Jak naprawic: dodac HUD misji do fali globalnej. Posture/Stamina: rama zelazo 2 px z mosiezna listwa, wypelnienie #3f6b2a i ochra, tekst #ead6a2 z cieniem, liczba zaokraglona, 16 px od krawedzi. Kafle zabitych: skora/pergamin B z obwodka zelaza. Pasek sil: rama zelazo, pola herbow w mosiadzu, kolory wosk/ochra.

**GL13 [D] Szyk (Deployment): karty i Ready.** misja-szyk: karty 1-3 mleczne szare, 4-8 ciemne szyby, Ready oliwkowy, karta 8 na paskach Posture/Stamina.
Jak naprawic: karty pergamin B w ramce zelaza, puste ze skory, wersaliki; Ready = przycisk glowny GL4; na czas rozstawienia ukryc Posture/Stamina albo kolumne kart 60 px wyzej.

**GL14 [S] Zapis / Wczytaj.** kampania-zapis-jako, -wczytaj: Delete czerwony blysk, dolna belka statystyk z kamienia, kamienny luk nad tabliczka imienia, lista modulow pod Delete ("Re..." uciete).
Jak naprawic: Delete = niszczacy GL4, 16 px nad lista; belka i luk w zelazie B; lista modulow krotsza o wysokosc Delete + 16 px.

**GL15 [S] Edytor herbu: kafle godel i probki.** kampania-herb-edytor: kafle szary kamien, probki koloru bez ramek, siatka bez wglebionej ramki.
Jak naprawic: kafel ciemna skora + 1 px mosiadzu + cien wewnetrzny, wybrany z obwodka mosiezna 2 px; probki z obwodka 1 px zelaza; siatka we wglebionej ramce.

**GL16 [S] Okienko z lista (G12).** okienko-lista: wiersze = czarne plyty gry z szara ramka, 130 px pustki pod lista, podtytul 8 px pod tytulem, tytul bez wersalikow.
Jak naprawic: wiersze jak przyciski skory B (normal/hover/selected z mosiezna listwa), wysokosc listy wg tresci, tytul wersalikami szeryfowymi 20-24 px, 16 px do tresci.

**GL17 [S] MCM: prawa czesc bez panelu.** mcm-lista, -armoury, -inny-mod: ustawienia na rozmytej scenie, gorny pas i luk z kamienia, 130 px przerwy miedzy "Mods" a lista.
Jak naprawic: panel skory B w ramie za trescia moda, gorny pas w zelazie B, lista 24 px pod naglowkiem.

**GL18 [S] Opcje: tlo i kolory.** kampania-opcje (kamienny luk za tabliczka Options, pol ekranu bez tla), misja-opcje, arena-opcje (tlo = rozmyta gra, "Refresh Rate" pomaranczowy).
Jak naprawic: luk w zelazie B albo ukryty; tresc na arkuszu ciemnej skory w ramie B; tytul opisu #c9a052/#ead6a2.

**GL19 [M] Drobne w oknach gry.** kampania-wyglad: pusty ciemny pas nad Done (y 905-950) - przezroczysty/ukryty. bk-start-kampanii: pusty pas 60 px z lewej - karty wysrodkowac z marginesem 24 px. misja-esc / scena-esc: Game Tips czarny prostokat - skora B z rama zelazo, strzalki kute z mosiadzu, tytul wersalikami #ead6a2.

**GL20 [M] Paski zycia przez sciany.** scena-hud, scena-esc, scena-rbm-status: paski nad glowami za kamienna sciana. Ukrywac bez linii widzenia albo w scenach cywilnych.

### MATERIAL (tools/stylB, Images/*/6_leather_iron) - 5

**M1 [K] Pergamin z plamami, jasny i plaski (M1; uwaga Jeffa).** Wszystkie ekran624-* (najmocniej Krolestwo prawy panel 1300x770, Zadania, Rod, Port, kuznia, encyklopedia): miekkie plamy 200-400 px, brak wlokna, wyglada jak rozciagnieta mala tekstura. Do tego na jednym ekranie osady sa 3 rozne pergaminy (gorna nakladka, karta, pasek 6).
Jak naprawic: jeden pergamin B natywnie 4K - bezszwowy kafel 2048 px rysowany 1:1 (nie stretch), plamy niskiej czestotliwosci <= 40%, ziarno/wlokno wysokiej czestotliwosci, srodek ok. #c9aa74, winieta brzegow -25% jako osobny 9-slice. Ten sam plik co w pasku 6 (ktory jest czysty) dla arkuszy 624, kart, gornej nakladki, dymkow i popupow.

**M2 [K] Rama cienka, bez kutych narozy (M2).** Wszystkie ekran624-*, popupy 624, karty karta5, menu624, menu Esc, lewy panel osady, okna osady (srebrnoszara stal z cienka zlota linia, srebrne kwadraty w rogach): 4-6 px, kolkowe nity, brak mosieznej listwy, pasa skory i cienia arkusza. Gorna listwa 624 (y 140-190) z kropkami ucieta na krawedziach ekranu.
Jak naprawic: 9-slice wg projekt-291 sek. 3: profil 10-12 px@1080p (zelazo #100f0d/#3e3a35/#b9b2a6, faza, mosiezna listwa 2-3 px, opcja: 9 px zelaza #2c2c30 + 3 px brazu), kute naroza 48-64 px nierozciagane, cien arkusza 0/6 px blur 18 alfa 0,55, cien wewnetrzny 6-7 px. Natywnie 4K, jeden zasob dla wszystkich. Gorna listwa 624 zakonczona narozami 16 px od krawedzi ekranu.

**M3 [K] Kartusz karty: wieniec z gwiazdkami i pusty proporzec (M3, P2).** Wszystkie karta5-*, menu624-*, menu623x-esc, lewy panel osady, gora623p-*: srebrno-biala galazka z czerwonymi gwiazdkami wokol pustego bordowego proporca; gwiazdki przecinaja tytul (Eyrie, Meereen, Stonedance, Karda, Affairs, Barracks - 0 px). Clipart, nie GoT. Herb osobno w prawym rogu (tylko na czesci kart). Pogorszone wzgledem C1 (kolizja z tytulem).
Jak naprawic (zasob + Card5.cs): usunac wieniec. Kartusz B: mosiezna tabliczka z nazwa albo pieczec woskowa z herbem wlasciciela osady/rodu (herb z prawego rogu do srodka); gdy brak herbu - herb gracza, nigdy pusty proporzec. Opcjonalne boczne elementy kontekstowe w sepii (galazka czardrzewa). Ozdoba min. 16 px nad tytulem (tytul 24 px nizej albo kartusz 30% mniejszy).

**M4 [D] Pikowana skora z cwiekami pod trescia.** osada-zarzadzanie, -werbunek, -zamek-werbunek, okienko-*, rot-wojny-fabularne: zlote cwieki w kazdym oczku pod tekstem i ikonami = szum (zasada 291: tloczenie tylko w wolnych polach).
Jak naprawic: pod trescia gladka ciemna skora (kontrast kraty -60%, bez cwiekow), pikowanie z cwiekami tylko w pasach brzegowych.

**M5 [S] Dolny pasek mapy styl 6 (C1 pergamin w zelazie) - ocena 6,1 (6 / 7 / 6,5 wg krytykow).** Dobre: pergamin czysty i ostry, prawy pas statystyk czytelny, styl 6 zostaje domyslny. Do poprawy:
- drugi rzad liczb (905, 15.0, 55/1) 8-15 px od dolnej krawedzi ekranu/ramy (< 16 px);
- rama zelazna 3-4 px bez nitow i narozy, prawy koniec wychodzi poza ekran (chevron x~1900), lewa nawigacja: pierwsza ikona ucieta przy x=0, kafle nierowne;
- trzy moduly w roznych materialach: lewy pas ikon ciemne drewno, srodek (data, Army/Fleet/Ledger/Camp) inny material; Army/Fleet/... maja ok. 13 px (krytycy A) - krytyk C uznal plakietki zelazne za dobre;
- czerwono-zielona belka (HP/morale) nad prawym pasem (y~970) wystaje z paska;
- zegar: pusty granatowy krag bez mosieznego pierscienia; "Log 2" i miecze bez odstepu;
- czerwien liczb ujemnych spoza palety.
Jak naprawic: wysokosc +12 px albo rzedy 4-6 px blizej srodka (>= 16 px do ramy); jedna rama 10-12 px z faza, nitami co ok. 160 px i kutymi okuciami na rogach dla 3 modulow, caly pasek i nawigacja 16 px od krawedzi ekranu; srodek w tym samym pergaminie; Army/Fleet/Ledger/Camp jako zelazne tabliczki z mosiezna obwodka, wersaliki 13-15 px; kafle nawigacji 70x56 z mosiezna ramka, aktywny jasniejszy z poswiata; belka HP/morale w ramce zelaza z matowymi kolorami albo w pasku; mosiezny pierscien zegara z cieniem; 16 px miedzy Log a mieczami; liczby min. 14 px, ujemne #8e2a1a. Warianty 7 (za cienka rama zlota), 8 i 9 (inny kolor bazy niz karty) - tylko do wyboru, 6 domyslny.

### EKRANY (ScreenSkin624.*, Card5.cs, MenuOverlaySkin623, MapBarSkin623, CampMenuCard619) - 25

**E1 [K] Rod nie wg makieta-rod (E1, E3).** bk-rod, bk-rod-dwor, bk-rod-domena, ekran624-rod, -czlonkowie, -inne, -lenna, -partie: styl 623; brak ramy zelazo/mosiadz, kartusza z medalionami, niszy lukowej za postacia (postac na skorze), tabliczek TRAITS/SKILLS; umiejetnosci bez nazw; Finance maly box w rogu; Clan Tier goly tekst i cienki pasek 3/4; LEADER goly tekst; herb klanu pusty czerwony prostokat; pasek wplywu jaskrawa czerwien; 150 px pustki nad Traits; tabliczka imienia tylko na -czlonkowie.
Jak naprawic: ScreenSkin624.Clan na zasoby B: rama 12 px, pergamin B, kartusz z medalionami, zakladki wersalikami, nisza lukowa (gradient + rama), tabliczka imienia zawsze, naglowki "* TRAITS * / * SKILLS *", siatka 6x4 z nazwa kapitalikami nad wartoscia, Finance trzecia kolumna pelnej wysokosci (wyrozniony Daily Change, ramka Stags/Expected), tabliczka CLAN TIER z czerwonymi medalionami 3/4 na koncach mosieznego paska, tabliczka LEADER, prawdziwy herb klanu.

**E2 [K] Krolestwo: prawy panel nie wg makieta-B-krolestwo (E2, E5).** ekran624-krolestwo, -lenna, -armie, -klany, -polityka, -dyplomacja, -bk, bk-krolestwo-*, kampania-krolestwo-armia: uklad gry na golym pergaminie, brak kolumn MILITARY/ECONOMY, "Walls : 2" przy obrazie, "Villages" wielkim krojem w pustce, propozycja na 2 linie ("(Low support)" urwane), koszt 509 przy ramie, "Crakehall" na gornej ramie, wielkie puste pola (klany 650-1880 x 520-820). Storyline Wars i Leave Kingdom w starym wygladzie (Leave = jaskrawa czerwien), tytul = tabliczka 623 z pieczeciami.
Jak naprawic: tabliczka nazwy nad panelem; obraz osady w ramie B; kolumny "* MILITARY * / * ECONOMY *" z liniami 1 px, wiersze 70 px ikona-nazwa-wartosc-(zmiana); VILLAGES i PROPOSAL jako sekcje; przycisk z kosztem w srodku; grawer herbu wlasciciela w pustym polu; Klany: Members/Fiefs w sekcjach, akcje w jednym pasie 24 px nad rama; kartusz z glowami jelenia; Leave Kingdom = niszczacy GL4.

**E3 [K] Dziennik zwiniety: pusty prostokat pergaminu na pol ekranu (N2).** dziennik623-zwiniety: x 1410-1920, y 0-915, bez ramy, naglowka i tresci, zaslania mape.
Jak naprawic: tlo skorki przypiac do widgetu listy wpisow (ClipContents), nie do rodzica pelnej wysokosci. Dziennik B: pergamin, rama zelazo+mosiadz, naglowek na skorzanej belce, kute ikony zwin/zamknij, tekst min. 15 px; zwiniety = zelazna plakietka "Log" jak w pasku 6.

**E4 [D] Krolestwo: naglowek, zakladki, lewa lista (E14, E15).** ekran624-krolestwo-*: tytul rodu 2-4 px od pieczeci, zakladki = duze ciemne skrzynki z tekstem 26 px, lewa lista przy x=0-8 bez ramy, ostatni wiersz uciety.
Jak naprawic: tytul -20% albo szersza tabliczka, 16 px do pieczeci; zakladki 44 px, kapitaliki rozstrzelone 16-18 px, aktywna jasna z trojkatem; lewa lista w ramie 9-slice 16 px od krawedzi ekranu, ClipContents, przewijanie pelnymi wierszami.

**E5 [D] BK Realm/Career: tresc poza ramka.** bk-krolestwo, -kraina, -kariera, -prawa, ekran624-krolestwo-bk: "HEREDITARY MONARCHY" szerszy niz przycisk (jasny tekst na pergaminie), opis wersalikami 4 linie bez interlinii, RULER LEGITIMACY / War Fatigue / ALLOWS... uciete przez dolna rame, "475 DAYS SERVED" 10 px od ramy, pusty kafel portretu.
Jak naprawic: tresc BK w masce z suwakiem pionowym i 24 px marginesu; przycisk ustroju auto-szerokosc +32 px (albo tekst ciemny #3a2a18 na pergaminie); opis 18 px z interlinia 1,2; blok paskow 40 px wyzej; pusty slot ukryc.

**E6 [D] Dyplomacja 624: kolizje tekstu.** ekran624-krolestwo-dyplomacja: podpisy herbow zaslaniane przez nastepny rzad, opisy propozycji na herbach, "Wars/Alliances" na krawedzi kafelkow, Make Peace/Propose i koszty na dolnej ramie, tytul na ikonie mieczy, naglowek "Diplomacy" ciemny na ciemnym.
Jak naprawic: sekcje co 24 px; naglowek 12 px nad kafelkami; podpis 6 px pod ramka (wiersz +22 px); opisy w osobnym wierszu; przyciski z kosztem w srodku min. 24 px nad rama; tytul 16 px od ikony; naglowek #E8D9B0.

**E7 [D] Armie 624: siatka partii.** ekran624-krolestwo-armie: podpisy na sobie i na portretach (9 px, 3 linie), puste sylwetki, nazwa armii 4 linie i ucieta z lewej, blok Disband przy ramie, tytul armii przez caly panel.
Jak naprawic: komorka +24 px na 2-liniowy podpis z wielokropkiem min. 13 px; kolumna Army Name szersza z clipem, 16 px od krawedzi; blok akcji 24 px nad rama; suwak GL8.

**E8 [D] Lenna/inne rodu 624.** ekran624-rod-lenna, -rod-inne: tytul panelu wyblakly na gornej ramie, "Garrison Wages: -195" uciete, Patrol/Coastal Patrol 10 px, Village works 9 linii bez ramy, strzalka na tekscie Gulltown.
Jak naprawic: tytul na tabliczce B nad rama; kolumna wartosci z clipem 16 px od linii; Village works jako karta z naglowkiem i przewijaniem; kontrolki GL8.

**E9 [D] Court (BK) bez arkusza.** bk-rod-dwor, bk-krolestwo-dwor: naglowki COURT PHYSICIAN/SMITH/MUSICIAN 0-4 px od slotow, selektor Entertain Feasts poza rama (x~1890), pusta ciemna skrzynka pod lista dworzan, lokalizacje na 2 linie ("Staying at King's / Landing"), gorna polowa prawego arkusza pusta.
Jak naprawic: arkusz pergaminu B pod stanowiska; naglowek 17 px z 16 px odstepu nad slotem; selektory min. 24 px od ramy; skrzynke ukryc; kolumna lokalizacji szersza albo wielokropek; sloty w ramkach mosiadz na skorze.

**E10 [D] Druzyna i Ekwipunek nie wg makieta-ekwipunek (E9, E10, E11).** druzyna-*, ekw-handel, ekw-schowek, ekran624-druzyna, -przewinieta, -werbunek, -ekwipunek, -rozwiniety, -szukaj, okazja-druzyna-loot: styl 623 (pikowana skora, jasny pergamin, pieczecie, cienkie listwy); srodek Druzyny skora z rombami zamiast sceny; paski zdrowia jaskrawy plastik; strzalki = czarne trojkaty; naglowki Troops/Prisoners plaskie; Custom i liczniki jak w grze; lewy panel Discard pusty; liczniki 16502/28301 male przy krawedzi, moneta dotyka; czarne kropki w wierszach; nazwy na 2 linie; plakietka wagi 48.4 pod rama Done; popup Recruit Prisoners z vanilla wnetrzem i drugim Cancel/Done pod spodem; przy pelnym ekranie widac pasek mapy i nawigacje (okazja).
Jak naprawic: panele w ramie 12 px, pergamin B, kartusze tytulow z mosiadzem; srodek Druzyny przezroczysty na scene; paski zdrowia w ramce zelaza #3f6b2a/#8e2a1a matowe; strzalki = kute groty; naglowki grup = pas skory z mosiezna listwa; Discard: grawer wrzaku alfa 20% + przerywane pole zrzutu 24 px; liczniki w pasie pod tytulem 16 px od linii; kropki -> mosiezny znacznik; nazwy 1 linia z wielokropkiem; waga nad pasem przyciskow (y <= 880); rozwiniecie = wglebienie pergaminu z medalionami -/+; popup werbunku: pergamin z wierszami B, Done w pasie popupu, przyciski ekranu pod popupem ukryte; pasek 623 i nawigacja ukryte przy ekranach pelnych.

**E11 [D] Encyklopedia (E18-E21).** ekran624-encyklopedia-*: okruszki niewidoczne, pas do polowy szerokosci; koszty Send Raven/Messenger niewidoczne; podpisy w siatkach uciete przez nastepny wiersz, puste kafle osad; Previous/Next na tresci; "Culture" na ramie obrazu; Sort By jaskrawozolty; pusty brazowy owal nad jednostka, nogi uciete.
Jak naprawic: okruszki #E8D9B0 / aktywny #D9A441 na pasie pelnej szerokosci; koszty #3A2A18; komorki +22 px na podpis; stopka 48 px na Previous/Next; dropdown GL8; owal ukryc, kamera wyzej.

**E12 [D] Kuznia: popupy vanilla i wynik (E24-E26).** ekran624-kuznia-historia, -kowal, -szablon, -zlecenia, -wynik-uklad: wnetrza czarno-grafitowe; historia: Done czarny nieczytelny, Cancel przezroczysty, nazwy 3 linie na sobie; wynik: etykiety 0 px od lewej, brak wartosci od Swing Speed w dol, podglad na pikowanej skorze, "Practical Smith" uciety.
Jak naprawic: karty = ciemna skora/drewno z cienka zlota ramka i winieta, tekst 16 px od krawedzi; przyciski GL4; nazwy 1 linia z wielokropkiem; wynik: margines 24 px, naprawic kolumne wartosci, podglad w ramie B na ciemnym tle, Done w pasie popupu.

**E13 [D] Karta osady: wysokosc stala, pusty pergamin (E34, P2).** karta5-sklep-dom-wioska, -wioska-wlasna, -wioska-wrogo, -tablica, -qohor, -dom-rodzinny, -kryjowka, -zajazd, -wioska-poboczna, karta5-decyzja-poslaniec, -qohor625-nauka-zdana, town_wait_menus, town_arena, castle_dungeon, town_keep_dungeon, menu623x-esc: karta ok. 820 px, 300-600 px pustego pergaminu nad Leave.
Jak naprawic: wysokosc karty z tresci (min. ok. 420 px, max 85% ekranu), przycisk 24 px pod ostatnim wierszem; w pustych sklepach rycina miejsca w sepii alfa <= 25% albo opis.

**E14 [D] Karta osady: przewijanie tnie wiersze (E27, E29).** karta5-menu-srodek-arm_*_affairs_menu, menu624-*-affairs, karta5-sklep-wozownia, karta5-lup*, -sklep-bank, -decyzja-okup-obronca, -pozyczka-korony: "Back to the castle", "Buy a house", "Your purse" itd. widoczne do polowy liter.
Jak naprawic: wysokosc okna listy = calkowita liczba wierszy (krok 48 px) albo maska zaniku 24 px; w menu osady wysokosc z liczby opcji (do 85% ekranu), dopiero potem przewijanie pelnymi wierszami; suwak GL8.

**E15 [D] Panel notabli i gorna nakladka (P1).** karta5-*-port_menu, -castle_dungeon, -town_arena, -town_keep_dungeon, osada-arena, -lochy, -port-menu, -zamek-lochy, gora623p-osada, gora623p-spotkanie: pusty jasny pergamin ok. 960x145 (tylko "+"), 1 portret w ogromnym panelu; drugi maly pasek z 3 ikonami 623; plaski pergamin bez ramy, ikony ciemne piktogramy, liczby zmian 10-11 px, portrety bez ramek, podpisy notabli w obcym kroju na 2 linie, schodek na x 620-960; w spotkaniu 8 pustych ciemnych slotow, tarcze w kropki, pasek sil jaskrawy.
Jak naprawic: MenuOverlaySkin623: tlo panelu notabli zwezac do liczby portretow, przy 0 chowac; jeden pas w materiale paska 6 (albo skora B) z dolna listwa zelazo-mosiadz 10 px i cieniem, jedna ciagla krawedz; liczby min. 14 px w kolorach palety; portrety w ramce mosieznej 2 px, podpisy kapitalikami B 13-14 px w 1 linii z wielokropkiem; puste sloty ukryc; tarcze = bannery stron; pasek sil wosk/ochra.

**E16 [D] Port (E22).** port-flota, port-handel, ekran624-port, -czesc, -dymek: gorne tabliczki z jasnego pergaminu z 2-4 duzymi czerwonymi pieczeciami sciskajacymi tekst ("Discard 0 ships" na 2 linie), napis 5 px od krawedzi, "Crimson Falcon" jasny konturowy na pergaminie, miniatury bez ramki B, lewy pasek prawie pusty, Discard 170 px pod Send to Clan, Cargo Capacity 10 px od ramy, skroty W/A/S/D biale plakietki gry, pas skory ucina niebo.
Jak naprawic: mosiezne tabliczki 9-slice z kotwica/herbem zamiast pieczeci, tekst 1 linia min. 12 px od krawedzi; nazwa statku grawer #24180c; miniatury w ramie B, aktywna ze zlotym obrysem; lewy pasek wg zawartosci; Discard 16 px pod Send to Clan; tabela 2 kolumny z marginesem 24 px; skroty w mosieznych plakietkach; pas skory tylko pod tabliczkami z gradientem.

**E17 [S] Pieczecie przy Done i na tabliczkach (E33).** bk-rod*, druzyna-*, ekw-*, ekran624-druzyna, -port: pieczec przyklejona do lewej krawedzi Done (wchodzi na rame, tekst przesuniety, na Party wchodzi na przycisk reset); kartusz nazwy druzyny za krotki - "Captured on the road (autotest 299)", "Companions' warband" pod obiema pieczeciami (druzyna-lup, -wymiana); po 2 pieczecie na Dismiss/Party/imieniu.
Jak naprawic: pieczec jako lewa koncowka 9-slice pedzla Done albo osobny widget 8 px od ramy, tekst wysrodkowany w czesci bez pieczeci; najwyzej jedna pieczec na tabliczce; tekst miedzy pieczeciami z marginesem 8 px, autoskalowanie do min. 14 px albo wielokropek, ewentualnie kartusz rozciagany wg tekstu.

**E18 [S] Karta osady: tabele i opcje.** karta5-* (tabele), karta5-decyzja-*, sklepy (wozownia, karczma, kuznia, markietani, naprawy, qohor, kryjowka, dom-rodzinny, wioska-poboczna): wiersze 22-30 px, tekst 6-9 px od separatorow, wartosci zawijane mimo miejsca ("The King in the / North"), naglowki sekcji tuz nad kreska; opcje nieaktywne jasnoszare (kontrast 2:1), aktywne bez punktora i tla.
Jak naprawic: wiersz min. 40 px, tekst pionowo na srodku, naglowek 12 px nad kreska, kolumna wartosci min. 55% (zawija sie etykieta), separatory 1 px #2a1b10 alfa 35%. Opcja aktywna #2a1b10 z punktorem (kuta glowka), hover = wtloczony pergamin z mosiezna kreska z lewej; nieaktywna #6b5a40 alfa 80% + klodka i powod w dymku; wiersz 40-48 px.

**E19 [S] Obraz w karcie zle przyciety / bez ramki.** gora623p-spotkanie, karta5-menu-srodek-encounter, -lewo-town, karty areny i lochow (brak obrazu): rozmyte zblizenie futra na bialym tle; cienka linia zamiast ramki.
Jak naprawic: kadr do focal point, dla spotkan z banda obraz kultury/terenu; ramka miniatur: zelazo 2 + mosiadz 1-3 px z faza + cien wewnetrzny; brak obrazu = rycina w sepii.

**E20 [S] Menu Esc kampanii.** menu623x-esc: tytul "Karda" przeciety wiencem (M3), 100 px pustki pod Exit, Game Tips luzny pergamin na lewym panelu (zaslania "Held by"); -off (pikowana skora) wyglada lepiej.
Jak naprawic: wysokosc do ostatniego przycisku + 24 px; przyciski GL4 (Return = glowny); Game Tips w ramie B nad dolnym paskiem albo z prawej, 16 px od paneli; skora z -off jako scianka pod arkuszem.

**E21 [S] Zadania 624.** ekran624-zadania, -zadania-stare: tytul czarny 48 px w 2 rozjechanych liniach, "Quest Given By" w szarej ramie z pusta sylwetka, Sort by bordowy, ikony z czerwonym X stare.
Jak naprawic: tytul kroj B ciemny braz 32-36 px wyrownany do lewej; pole zleceniodawcy w mosieznej ramce z herbem/pieczecia; dropdown GL8; ikony stanu mosiezne.

**E22 [S] Kuznia: drobne.** ekran624-kuznia, -wytapianie, -zbroja-bk, -oczyszczanie: filtry tierow czarne (GL8); czarne kropki w wierszach; przycisk na zakladce CRAFT podpisany REFINE (blad BK); panel Difficulty bez ramy przy x=0; SMELT nieaktywny prawie niewidoczny; 150 px pustki u gory; pas "Select an item to smelt" czarny.
Jak naprawic: kropki -> mosiezny znacznik; etykieta CRAFT; panel Difficulty w ramie B 16 px od krawedzi; nieaktywny wg GL4; pas sceny = skora z listwa.

**E23 [S] Grupa MCM z data (E6).** mcm-lista-armoury: "Camp and baggage (night 20 / 21.10)" na 2 wierszach z 2 strzalkami.
Jak naprawic: nazwa grupy w ustawieniach Armoury -> "Camp and baggage"; przejrzec inne grupy z datami.

**E24 [M] Drobne kolizje 624.** polityka: "22%" na "Consider abolishing", pasek poparcia vanilla; rod-partie: korony rol na ramkach portretow, naglowki Roles/Assignees pomaranczowe; kuznia: ikony reset/obrot bez tla, "Pin stats" przy krawedzi.
Jak naprawic: procent 8 px nad paskiem; pasek poparcia = mosiezna rynna wosk-zloto; naglowki ciemny braz kapitalikami; ikony w medalionach B; 16 px od krawedzi.

**E25 [M] Plakietki nazw osad pod UI.** karta5-*, osada-*: SHARP POINT, MASSEY wchodza pod gorna nakladke i karte. Z-order: plakietki mapy pod UI albo przyciete maska.

### POSTAC (ScreenSkin624.Character + BK Character) - 5

**P1 [K] Brak Done i reset w stanie ustalonym.** ekran624-postac, -atrybut, -cechy, -perk, -role, -towarzysz, -wejscie-po, -wiara, -edukacja, -lista: tylko czerwony Cancel na x~1085; na klatce animacji Done jest pod ekranem (y~1075).
Jak naprawic: pas wg makiety: Cancel x 630-795, Done 815-1105, reset 1125-1170, y 1005-1060, zakotwiczony do dolu ekranu po animacji (nie offset od pozycji startowej); sprawdzic IsVisible/szerokosc Done i kolejnosc warstw z paskiem statusu.

**P2 [D] Postac BK nie wg makieta-postac (E3).** bk-postac, bk-postac-wiara: styl 623, Cancel czerwony blysk z bialym konturem, Done niewidoczny, lancuszki przy XP jak sznurek kolek, zakladki Decisions/Education/Faith male, panel perkow pusty prostokat.
Jak naprawic: na zasoby B wg makiety; pas Cancel/Done/reset nad paskiem mapy (Cancel = niszczacy/wtorny GL4); lancuch tylko jako separator; perki w ramie zelaza; zakladki wersalikami 12-13 px.

**P3 [D] Wiara, edukacja, perk, lista, atrybut 624 (E7, E8).** Wiara: podpisy uciete przez nastepny rzad, puste sloty szare. Edukacja: teksty na sobie ("Trade penalty" na "GLADIATOR"), naglowki Lifestyle/Languages pod trescia, jasne zolte przyciski. Dymek perka w lewym gornym rogu (GL9). Lista postaci = czarny prostokat (GL8). Atrybut: "+" czarny medalion z czerwonym krzyzykiem, duza pustka.
Jak naprawic: wiara: komorka +40 px, podpis z wielokropkiem, puste sloty ukryc; edukacja: naglowek nad trescia, siatka 8 px, statystyki w osobnej kolumnie 24 px odstepu, przyciski GL4; medalion "+" mosiezny.

**P4 [S] Drzewko perkow i fokus.** ekran624-postac, -wejscie-po, -towarzysz: brak pretow miedzy parami, zablokowane perki pelne czarne tarcze, wartosc 136 40 px nad ramka bez wskaznika, medalion fokusu szary bez opisu, kapitaliki ze stylizowanym "O" mniej czytelne.
Jak naprawic: prety 2 px, zablokowane alfa 35% w kolorze graweru, wskaznik poziomu przy gornej krawedzi pola; kapitaliki szeryfowe bez stylizowanego "O" (jak makieta).

**P5 [S] Animacja wejscia (E31).** ekran624-postac-wejscie: tresc leci nad gola skora bez pergaminu i ramy, lewy panel bez ramy przy x=0, Cancel/Done poza ekranem.
Jak naprawic: pergamin i ramy jako dzieci animowanych widgetow albo zamiast slajdu przenikanie 150 ms.

### NOWE (skorek jeszcze nie ma) - 10

**N1 [D] Ksiega Living Economy.** bee-ksiega: tylko pikowana skora z cienka szara ramka, brak arkusza, kartusza, zakladek (zwykly tekst), Close goly napis; lista pusta ("0 towns tracked").
Jak naprawic: skorka wg wzoru ScreenSkin624.Kit: rama 12 px, arkusz pergaminu B pod tabela, zakladki B, Close = X B 36-40 px. Zdjecie po kilku dniach gry (z danymi).

**N2 [D] Barter.** kampania-rozmowa-barter: naglowki kategorii (Fiefs/Prisoners/Item) leza na liscie (Denars, Sand Steed uciete), lewa kolumna skora, prawa czarny kamien, srodek czarny, Gift szary, cienkie stalowe ramy.
Jak naprawic: kategorie jako zwijane naglowki w tym samym przewijanym kontenerze co wiersze; jeden material obu list (skora B, separator); srodek ciemna skora z wglebionymi polami; przyciski GL4.

**N3 [D] ROT Storyline Wars.** rot-wojny-fabularne: Done na srodku "Edit Storyline Wars" (kolizja tez w -off, teraz bardziej razi), Search z jaskrawozolta ramka, 110 px pustej skory pod lista, wiersze nasycona czerwien z czarnymi pustymi kwadratami.
Jak naprawic: pas akcji 64 px z Done i Edit obok siebie (16 px); lista do pasa; wiersze w skorze/pergaminie B z mosiezna listwa, czerwien tylko jako waska listwa wojny; puste pola herbu ukryc albo tarcza; Search wg GL8.

**N4 [D] Okno wydarzenia ROT.** rot-wydarzenie: kamienne plyty, ciemne puste pole obrazu ok. 1030x560, tekst 15 px na kamieniu, Continue przy dolnej krawedzi ekranu.
Jak naprawic: rama zelazo/mosiadz, pole obrazu w ramce miniatur albo ukryte przy braku obrazu, tekst na pergaminie B, Continue = glowny GL4 16 px nad krawedzia; smocze glowy przy tytule zostawic (element-bohater).

**N5 [S] Okna BK: Populacja, Tytuly, Projekty (N2).** bk-populacja: akcje = bialy tekst z czarnym obrysem. bk-tytuly: podpisy nad portretami i nazwy na dole uciete ("Lordship of Rook's Rest"), tytul pomaranczowy na pergaminie, suwak poziomy szara belka. bk-projekt-wsi: ostatni rzad (Marketplace) ucieta rama, pusty czarny krag.
Jak naprawic: akcje jako przyciski GL4, liczby #3f6b2a/#8e2a1a; tytul #3a2a18 albo w kartuszu; kafle z miejscem na 2 linie; suwak GL8; siatki w masce z marginesem 24 px; krag ukryc albo obraz.

**N6 [S] Okna Diplomacy.** dipl-buntownicy (tabliczka gry wystaje zza popupu, podpis Leader uciety, 50% pustej skory), dipl-wojna (czarne tlo, War Exhaustion na banerach - slaby kontrast), dipl-darowizna (suwak bez toru).
Jak naprawic: popup Factions o wysokosci tresci, tytul jako kartusz B (GL1); War Report: srodek na pergaminie B albo ciemnej skorze, banery przyciemnione za tekstem albo tekst w kartuszach; Donate: suwak GL8 ok. 60% szerokosci.

**N7 [S] Popup malzenstwa BK.** kampania-rozmowa-bk-malzenstwo: czarny kamien, PROPOSER/PROPOSED przeciete rama slotu, checkboxy czarne, X bardzo maly, popup zaslania rozmowe.
Jak naprawic: rama i tlo B (skora + arkusz), podpisy 8-16 px pod rama, checkbox GL8, X 36-40 px na narozu.

**N8 [S] Popup wyboru postaci BK (N3).** bk-postac-wiara: imiona przyciete przez nastepny rzad, puste kafle bez sylwetki, rama inna niz B.
Jak naprawic: komorka o linie wyzsza albo imie z wielokropkiem w 1 linii; sylwetka w pustym kaflu; rama B.

**N9 [S] Menu glowne - dokonczenie.** menu-glowne (6, bylo 3,5): miecz logo wystaje poza pas, brak separatorow i widocznego hover, 300 px pustki pod Exit Game, nity tylko z prawej, brak narozy.
Jak naprawic: logo na kartuszu w obrysie pasa, separatory 1 px wygaszane, hover z mosiezna kreska, kute naroza gora/dol, rycina w sepii w dolnej pustce.

**N10 [S] Ekran Party po bitwie (lup).** okazja-druzyna-loot: w calosci ROT/gra (czerwone pieczecie, blady pergamin, zielony pasek 100%). Rozwiazanie razem z E10 (ta sama skorka B dla Party).

### AUTOTEST (skrypty zdjec 618/299, Raport618) - 9

**A1 [D] Zdjecia bez ocenianego widoku (13 ocen niewaznych + kilka duplikatow).** Ekran ladowania zamiast karty: karta5-menu-lewo-encounter, -prisoner_wait, gora623p-osada (bieg A). Brak widoku: misja-rbm-status, scena-rbm-status, misja-rozkazy, misja-tablica, misja-koniec (sam HUD), karta5-ksiega-rodu (tylko mapa), dymek623n-podpowiedz, -wlasciwosci (brak dymka), dziennik623-rozwiniety = -zamkniety (brak dziennika). Duplikaty: bk-krolestwo-kraina = bk-krolestwo, bk-krolestwo-kariera bez podswietlonej zakladki, ekran624-postac-cechy/-role = postac/towarzysz, druzyna-przewinieta = druzyna, encyklopedia-szukaj bez wynikow, kampania-szybkie-info = powiadomienie, zadania-stare = zadania.
Jak naprawic: po kazdej akcji czekac na warunek (koniec ladowania + widoczny pasek mapy / widget karty / widget dymka / ekran wyniku po MissionResult) i porownac hash z poprzednim zdjeciem; bez widocznego widoku plik oznaczac POMINIETE. Konkretnie: Tab przytrzymany do zdjecia, rozkazy przez OrderController/klawisz, kursor na elemencie z tooltipem + 0,5 s, Log klikniety i animacja, klik podzakladek BK (Kraina/Demesne, Career), PARTY ROLE, przewijanie partii z > 10 wierszami, wyszukiwanie "horse" + 0,5 s.

**A2 [K] bk-rod-domena pusta.** Zadna zakladka nie wybrana, brak tresci (E2/A1 bez zmian).
Jak naprawic: kliknac Fiefs (Demesne) i czekac na zaladowanie; jesli tresc jest na -off, a nie na skorce, to skorka 624 chowa panel bez Frame1Brush - poprawic chowanie ramki (wtedy zespol ekrany).

**A3 [S] Pary -off przesuniete o krok, niepelne, w roznym stanie.** Bieg B: misja-esc-off = Opcje, arena-esc-off = Opcje, misja-tablica-off = rbm-status, scena-rbm-status-off = HUD. Brak -off dla karta5-* i czesci okienek/MCM. gora623p-osada i -off w roznym stanie menu.
Jak naprawic: -off robic od razu po zdjeciu z warstwa, przed nastepnym krokiem (albo w Raport618 nadawac nazwe kroku widocznego na ekranie); para dla kazdego widoku, w tym samym stanie i dacie.

**A4 [S] Obce rzeczy na zdjeciach.** Logi modow na menu glownym, konwoje na mapie (town_wait_menus), baner autotestu na zapis-wczytaj (zaslania liste i Search), kursor i dymki na kartach (encounter, town_wait), [BEE INFO].
Jak naprawic: przed zdjeciem InformationManager.Clear + odczekac znikniecie banera, kursor w neutralny rog, etykiety ruchomych partii wylaczone albo kamera bez konwojow.

**A5 [S] Atrapa na rachunku.** karta5-rachunek, -rozwiniety, -podpowiedz: "Prototype: days and purse are true, the rest are sample figures" (A3 z rundy 0). Usunac dopisek, otwierac na prawdziwych danych.

**A6 [S] ekran624-ekwipunek-styl3 w innym stylu.** Ciemne vanilla panele, inne ikony i pasek. Ustalic: jesli to swiadoma opcja wyboru stylu - wylaczyc z serii B; jesli nie - wymusic skorke B niezaleznie od stylu paska.

**A7 [M] Atrapy autotestu w tresci.** "Captured on the road (autotest 299)" w nazwie druzyny (druzyna-lup) - nazwa testowa wydluza tekst i myli ocene kartusza; uzywac realistycznych nazw.

**A8 [M] Zdjecie gory osady bez stanu ustalonego.** gora623p-osada (bieg A) = ekran ladowania (patrz A1); powtorzyc pare on/off po pelnym wczytaniu.

**A9 [M] Zdjecia przy animacji.** ekran624-postac-wejscie i misja-esc/scena-esc w sekundzie wczytania grafiki - robic 2 klatki (w trakcie i po 1 s), ocena tylko klatki ustalonej.

### Liczba usterek na zespol

| Zespol | K | D | S | M | Razem |
|---|---|---|---|---|---|
| globalna | 3 | 10 | 5 | 2 | 20 |
| material | 3 | 1 | 1 | 0 | 5 |
| ekrany | 3 | 13 | 7 | 2 | 25 |
| postac | 1 | 2 | 2 | 0 | 5 |
| nowe | 0 | 4 | 6 | 0 | 10 |
| autotest | 1 | 1 | 4 | 3 | 9 |
| **razem** | **11** | **31** | **25** | **7** | **74** |

## 3. 10 zmian, ktore najbardziej podniosa srednia

Szacunek wzrostu = przyrost ocen dotknietych widokow / 229.

1. **Cofnac 2 regresje warstwy globalnej (GL1 kartusz tytulu, GL2 rama i ramka portretu na zewnatrz).** Male zmiany w pedzlach, 15+ widokow z 4-5 wraca do 5,5-6, znika wrazenie "bledu". Ok. +0,05 sredniej, ale to warunek kazdej dalszej rundy (dzis kazda nowa ozdoba psuje uklad).
2. **Material jeden dla wszystkich: pergamin B 4K bez plam (M1) + rama 9-slice 10-12 px z kutymi narozami i cieniem (M2) + pikowanie tylko w pasach brzegowych (M4).** Dotyka ok. 200 widokow (624, karty, okna, popupy); kazdy krytyk podaje to jako glowny powod "nie AAA". Ok. +0,8 do +1,0.
3. **Karta osady Card5 (M3 + E13 + E14 + E18 + E19): kartusz z herbem zamiast wienca, wysokosc z tresci, przewijanie pelnymi wierszami, wiersze 40-48 px, opcje z punktorem i czytelnym stanem nieaktywnym, obraz w ramce.** Ok. 100 widokow karta5/osada/menu624 (srednia 5,17, 60 bez zmian od C1). Ok. +0,6.
4. **Jeden zestaw przyciskow B i pas akcji 64 px (GL4 + GL5 + GL6 + E17 pieczecie).** Dotyka prawie wszystkich ekranow i popupow; usuwa zielone/pomaranczowe/szare zelki i przyciski na ramach. Ok. +0,4.
5. **Ekrany Krolestwo i Rod wg makiet (E1, E2, E4-E9) - BK i 624 razem, jedna skorka.** Ok. 30 widokow na 3,5-5, makiety sa gotowe. Ok. +0,3.
6. **Autotest: prawdziwe zdjecia (A1-A4, A9).** 13 widokow ocenionych 1-3 tylko dlatego, ze nie bylo ich na zdjeciu, i ok. 10 duplikatow. Poprawione zdjecia same podniosa srednia o ok. +0,2 i pokaza realne usterki (dymki, dziennik, tablica, koniec bitwy).
7. **Misja: Esc z przyciskami (GL3) + HUD (GL12) + szyk (GL13) + opcje (GL18, Game Tips).** Grupa B ma 3,87; menu Esc 1,5 to najgorszy widok, ktory gracz widzi w kazdej bitwie. Ok. +0,15.
8. **Postac: Done/reset (P1) + Postac BK wg makieta-postac (P2) + wiara/edukacja (P3).** 13 widokow, brak Done to blad funkcjonalny. Ok. +0,1.
9. **Druzyna, Ekwipunek, Port wg makieta-ekwipunek (E10, E16, N10).** Ok. 20 widokow na 4-6, najczesciej uzywane ekrany w grze. Ok. +0,15.
10. **Kontrolki i nakladki B globalnie: checkbox/suwak/dropdown/pola (GL8), zaznaczenia (GL7), dymki (GL9), zwoj powiadomien (GL10), log mapy (GL11), dziennik (E3), panel notabli i gorna nakladka (E15).** Elementy, ktore wchodza na kazdy ekran i dzis zaslaniaja tresc albo sa w stylu gry. Ok. +0,3.

Zmiany 1-4 sa wspolne dla wszystkich ekranow i powinny isc pierwsze; bez nich przebudowa ekranow wg makiet (5, 8, 9) dalej bedzie wygladac na "nie ten material". Realny cel po nastepnej rundzie przy zrobieniu 1-6: srednia ok. 7-7,5; do 9/10 potrzebne sa wszystkie 10 plus nowe skorki N1-N9.
