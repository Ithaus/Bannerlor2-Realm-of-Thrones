# Zdjecia "kazdy widok" (paczka 299) - jak uruchomic

Zdjecia robi Armoury tylko w autotescie: DLL autotestu CrashScribe (LogGate 1/2) + plik
`Dokumenty\Mount and Blade II Bannerlord\CrashScribe\armoury-raport618.flag`. W zwyklej grze (bez pliku) nic sie nie dzieje -
jedno porownanie na klatke. Zdjecia: `CrashScribe\zdjecia\raport618\raport618-<nazwa>-HHmmss.png` (BMP mimo .png, 3840x2160, ok. 24 MB).
Linie w logu Armoury: `Raport (618): zdjecia 299: zdjecie <nazwa> ...` i `... POMINIETE <nazwa>: powod`.

## Slowa w pliku flagi

Plik flagi moze byc pusty (= wszystko naraz, jak dotad plus nowe) albo zawierac slowa (spacja / przecinek / nowa linia):

| slowo | co robi |
|---|---|
| `stare` | dawny lancuch 618-625 (pasek 623c, karty 619/622, menu osad 624m-g, ekrany 624 z kuznia: nowe zdjecia -historia, -szablon) |
| `kampania299` | widoki kampanii 299 (etapy 240-247): rozmowa, barter, okienka, zapis, opcje, MCM, edukacja, wyglad, herb, armia, glosowanie, BK, Diplomacy, BetterEconomy, ROT, osady |
| `misja299` | zdjecia w misjach (bitwa, oblezenie, turniej, arena, scena) + "przy okazji" po bitwie (lup, jency, scena) |
| `menu299` | menu glowne (3 s po wejsciu, przed wczytaniem zapisu - autotest wczytuje po 8 s) i ekran ladowania |
| `bezoff` | bez zdjec `-off` (warstwa globalna GlobalSkin299 wylaczona) - krotszy bieg |

Zdjecia `-off` powstaja tylko, gdy w Armoury jest przelacznik warstwy globalnej (inny zespol paczki 299): typ `Armoury.GlobalSkin299`
z `PhotoSkin(int)` albo `PhotoMode`, albo klucz `Settings.GlobalSkin299` (bool, zmieniany tylko w pamieci na czas zdjecia i zawsze cofany).
Bez niego linia `przelacznik warstwy globalnej: BRAK` i brak `-off`.

## Biegi (skrypt `C:\Users\GAME\bannerlord-autotest\test\bieg-bitwa-335.ps1`)

Zawsze na kopii zapisu autotestu (`-LoadSave autotest-przekierowany-<zapis>`), NIGDY przy wlaczonej grze Jeffa; po serii sprzatac plik flagi
i kopie zapisow (zasady jak przy kazdym autotescie zdjec).

### Bieg A - kampania (ok. 15-20 min)
```
Set-Content -Encoding ascii "$env:USERPROFILE\Documents\Mount and Blade II Bannerlord\CrashScribe\armoury-raport618.flag" "kampania299 menu299"
& C:\Users\GAME\bannerlord-autotest\test\bieg-bitwa-335.ps1 -DllDir <katalog z Armoury.dll> -CsAt C:\Users\GAME\bannerlord-autotest\cs\CrashScribe-at-n393-hs.dll `
  -Tree <worktree> -Out C:\Users\GAME\bannerlord-autotest\test\at-299a.out.txt -Days 2 -LoadSave autotest-przekierowany-<zapis>
```
Widoki: ok. 70 wpisow spisu (z `-off` ok. 130 zdjec). Najlepszy zapis: gracz w krolestwie, z wlasnym miastem (zarzadzanie, zaloga, lochy),
dzieckiem 2-17 lat (edukacja), na czystej mapie (nie w oblezeniu - zapis Jeffa z 20.11 stal w oblezeniu). Czego zapis nie ma - linia POMINIETE z powodem.

### Bieg B - misja (ok. 20 min)
```
Set-Content -Encoding ascii "...\CrashScribe\armoury-raport618.flag" "misja299 menu299 bezoff"
& ...\bieg-bitwa-335.ps1 -DllDir ... -CsAt ...\CrashScribe-at-n393-hs.dll -Tree ... -Out ...\at-299b.out.txt -Days 1 `
  -Battles 3 -BattleSec 150 -LordBattles 1 -Tournament -LoadSave autotest-przekierowany-<zapis>
```
Kolejnosc w autotescie: turniej (-Tournament) -> arena (bez -NoArena) -> bitwy w polu (mocna, odwrot, slaba) -> bitwy z lordem.
Kazdy krok misji raz na bieg i rodzaj misji (kolejna bitwa robi tylko brakujace). Szyk przed bitwa: autotest konczy rozstawienie 2 s
po gotowosci - zdjecie po 0,6 s (moze sie nie udac przy dlugich klatkach - wtedy POMINIETE z powodem).

### Bieg C - dawny lancuch (ok. 20 min)
```
Set-Content -Encoding ascii "...\CrashScribe\armoury-raport618.flag" "stare"
& ...\bieg-bitwa-335.ps1 ... -Days 2 -LoadSave autotest-przekierowany-<zapis>
```
To samo co przed 299 (pasek, karty, menu osad, 9 ekranow 624) plus kuznia `-historia` i `-szablon`.
Pusty plik flagi = A + B + C naraz (dlugi bieg, ponad limit 18 min gry - nie polecane).

## Sprawdzenie po biegu
```
python -I test/sprawdz-zdjecia-299.py --bieg A                       # najnowszy log Armoury, zdjecia od jego startu
python -I test/sprawdz-zdjecia-299.py --bieg B --od "2026-11-26 14:00"
```
Wypisuje kazdy wpis spisu `test/zdjecia-299.txt`: OK / BRAK / POMINIETE (powod z logu), brakujace `-off`, za male pliki (dysk C zeruje),
zdjecia spoza spisu i inne linie POMINIETE. Kod 0 - brak BRAKOW we wpisach bez warunku.

## Limity czasu (zeby bieg nie zawisl)
- kampania: kazdy widok najwyzej Wait + 10 s na pokazanie, 8 s na `-off` i na kazdy dodatek, wjazd do osady 12 s, powrot na mape 4 proby,
  caly etap 240-247 najwyzej 15 min (reszta POMINIETA); misja w trakcie - etap czeka (limit 15 min dalej liczy);
- misja: warunek kroku najwyzej 20-90 s, wyrenderowanie 8 s, koniec misji - reszta krokow POMINIETA;
- menu glowne: najwyzej 7 s (potem POMINIETE - autotest wczytuje zapis po 8 s).
