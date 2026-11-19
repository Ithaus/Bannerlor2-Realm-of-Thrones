# 624 - ekran druzyny (noc/624-party)

Wpis zmian: CHANGELOG.md ### 624-druzyna. Kod: Armoury/src/ScreenSkin624.Party.cs, Armoury/src/StewardReport618.Scr624Party.cs. Bez wlasnej grafiki (tylko wspolna Ekrany624/1_parchment).

## DO BAZY (nie zmienione - pliki bazy)

1. Scr624Ctx.FindById: Widget.FindChild(id, true) buduje (alokuje) liste CALEGO poddrzewa przy kazdym chybieniu; brak widzetu nie jest zapamietany (null w _find nie przechodzi warunku), wiec szukanie brakujacego Id powtarza sie co przeglad 0,5 s. Na druzynie z setkami jencow to kilkanascie tysiecy widzetow na wywolanie. Ekran druzyny szuka wiec tylko po bezposrednich dzieciach (lokalne Kid). Propozycja: zapamietac chybienie do nastepnego nowego drzewa albo szukac wlasnym przegladem bez alokacji.
2. Scr624Ctx.Rows: kazde wywolanie styluje WSZYSTKIE wiersze listy (StyleRows(r, true)); ekran rejestruje liste raz na drzewo (wlasna tablica RowWatcher), dalej pilnuje Frame przy zmianie liczby wierszy. Warto opisac w komentarzu Rows, ze nie wolac co przeglad.
3. Kolejnosc wierszy po sortowaniu bez zmiany liczby wierszy: naprzemienny odcien (row_light/row_alt) zostaje wedlug starego indeksu do nastepnej zmiany liczby wierszy - kosmetyka.
