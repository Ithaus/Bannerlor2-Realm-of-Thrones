# 624 - ekran portu / floty Naval (noc/624-port)

Plan 624 pkt 3.8. Pliki: `Armoury/src/ScreenSkin624.Port.cs`, `Armoury/src/StewardReport618.Scr624Port.cs`,
`Armoury/Images/Ekrany624/1_parchment/port/` (atlas.png + manifest.json), `tools/ekrany624/port.py`.

## Miejsce nad paskiem (RoomPort624 - klucz ScreenRoom624, takze bez wygladu)
- LeftPanel nad linia + 16 i Done nad linia + 6 - baza (tabela RoomTable, ApplyRoomBase).
- MainActionButtons (Buy/Sell): MarginBottom = max(200, linia + 24).
- TotalCost: z waskiego pasa nad Done do prawej kolumny, nad Buy/Sell (HorizontalAlignment Right, wysrodkowany wzgledem MainActionButtons,
  MarginBottom = MainActionButtons + jego wysokosc + 8). W CheckClear.
- Klawisze kamery (VisualDefinition "CameraControls"): MarginBottom = linia + 12, MarginRight 400 (na lewo od prawej kolumny 24 + 340 + tlo).
  Stan Extended (rozwiniety pasek) animuje MarginBottom - przeglad co 0,5 s ustawia od nowa, Put najwyzej 3 cofniecia, potem log raz.

## Wyglad (ApplyPort624 - ScreenSkin624 + ScreenSkin624Port, pasek w stylu 1)
- Statek 3D odkryty: BEZ lnu na calym ekranie (scena statku jest pod warstwa ekranu); gradienty main_menu_gradient_left_9 alfa 0,65 -> 0,35.
- Pas arrasu 150 j. za TopPanel; naglowki flot (Port.Roster.Button.Background) na kartuszu `port/roster` (kartusz w dolnych 70 j. pola 91 j. -
  przycisk wisi 21 j. nad ekranem), rama gry ukryta, cien gradientu przezroczysty, napisy atramentem (ostrzezenie wagi/zalogi czerwienia).
  Miniatury statkow nietkniete.
- Lewa kolumna: `sheet_plain` jako rodzenstwo LeftPanel (InsertBgSibling - uklad, rozmiar i alfa co klatke: rozwiniety panel ulepszen
  i przyciemnienie przy sterowaniu kamera ida razem). Sloty: ramka Port.Slot.Button.Frame w kolorze mosiadzu (RowWatcher), suwak atramentem
  i zlotem, tlo panelu ulepszen lagodny wash zamiast czerni, kreska i romb w ochrze. Kolory poziomow czesci bez zmian.
- Prawa kolumna: RightPanel 340 j. (gra 300), MarginRight 24; tlo `sheet` w korzeniu tuz przed RightPanel, od gory RightPanel - 28 do linii + 4
  (obejmuje statystyki, Repair, Buy/Sell, TotalCost), alfa z RightPanel co klatke (TickPort624). Nazwa statku Galahad 30 atramentem, podkreslenie
  zlotem, ikona edycji atramentem opisow. Statystyki (RowWatcher): nazwa #4A3520 22 j. szer. 180, wartosc #2B1D12 22 j., premia zielen #3E6B2E /
  kara czerwien #7A1F17, bez czarnego obrysu, co drugi wiersz `row_alt`. Repair/RepairAll/SendToClan: `port/btn_side` (tabliczka ze sznurem
  249x56), napisy atramentem; Buy `port/btn_buy` (zielony wosk), Sell `port/btn_sell` (czerwony wosk) 290x56, napisy jasne jak w grze; stany
  przez ColorFactor pedzli gry. MainActionButtons wysrodkowane pod kolumna (MarginRight 44). TotalCost atramentem.
- Dymek czesci (InspectionPanel): papier `tip_paper` w FrameDimensionSyncWidget miedzy tlem gry a rama, MarginTop 6 - wstega koloru poziomu z tla
  gry u gory (i 15 j. z lewej - ExtendLeft tla gry); naglowki atramentem, wiersze wlasciwosci (RowWatcher) definicja #4A3520, wartosc #2B1D12.
- InkPass(RightPanel) jako siatka bezpieczenstwa dla nowych jasnych napisow NavalDLC.

## Zdjecia autotestu (StewardReport618.Scr624Port.cs)
- Otwarcie: `PortStateHelper.OpenAsManageFleet(pusta lista)` (jak ikona statku w pasku), tylko gdy NavalDLC wczytany (typ GauntletPortScreen
  w domenie), gracz ma statki i nie trwa bitwa; inaczej `POMINIETE` z powodem. Uwaga: gra zezwala na flote z paska tylko na morzu - autotest
  otwiera tez na ladzie (handler ManageFleet nie sprawdza miejsca, to tylko zasada przycisku paska).
- `raport618-ekran624-port`, `-port-off` (baza), `-port-czesc`: pierwszy slot statku zaznaczony (VM ExecuteSelect - panel ulepszen rozwiniety)
  i pierwsza dostepna czesc "najechana" (ExecuteInspectBegin - dymek czesci). Potem odznaczenie, koniec najechania, zamkniecie bazy (PopState).

## DO BAZY / do scalenia
- Skrypt autotestu kopiuje z Images tylko .png/.jpg: przed autotestem skopiowac do gry takze
  `Images/Ekrany624/1_parchment/port/manifest.json` (jak wspolny manifest.json - uwaga recenzji bazy). Bez niego: log
  "grafika ekranu 'port' NIE wczytana" i "brak obrazek 'port/...'" - przyciski i naglowki flot zostaja jak w grze, reszta w stylu.
- Brak lokalnych odpowiednikow bazy - wszystko z Scr624Ctx/ScreenSkinAssets624 bez zmian.
