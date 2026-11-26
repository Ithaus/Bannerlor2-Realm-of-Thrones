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
| `pol1` / `pol2` | razem z `kampania299`: tylko pierwsza / druga polowa spisu kampanii (dwa krotsze biegi A1 i A2) |

Zdjecia `-off` powstaja tylko, gdy w Armoury jest przelacznik warstwy globalnej (zespol globalna paczki 299): `Armoury.GlobalSkin299.Photo(int)`
(0 = warstwa wylaczona na zdjecie, -1 = z powrotem klucz gracza; klucze MCM nietkniete), szukany po nazwie (bez zaleznosci przy kompilacji).
W logu linia `przelacznik warstwy globalnej: Armoury.GlobalSkin299.Photo(int)`; bez niego `BRAK` i brak `-off`.
`-off` sa w kampanii (widoki zwykle), w misji (kroki zwykle: hud, rbm-status, rozkazy, tablica, opcje) i w menu glownym (`menu-glowne-off`).

## Biegi (skrypt `C:\Users\GAME\bannerlord-autotest\test\bieg-bitwa-335.ps1`)

Zawsze na kopii zapisu autotestu (`-LoadSave autotest-przekierowany-<zapis>`), NIGDY przy wlaczonej grze Jeffa; po serii sprzatac plik flagi
i kopie zapisow (zasady jak przy kazdym autotescie zdjec).

### Limit czasu biegu - WAZNE
`autotest-bitwa-335.ps1` liczy limit z `-Days` (`dni x 25 s + 10 min`, miekki limit w grze o 3 min krotszy, przy bitwach o 8 min), a `bieg-bitwa-335.ps1`
nie przekazuje `-TimeoutMin`. Przy `-Days 2` limit to 11 min - bieg A zostalby zabity w polowie. Dlatego biegi A i C: `-Days 40` (limit 27 min).
Etap widokow sam liczy swoj budzet od miekkiego limitu CrashScribe (`Autotest.LimitS`; najwyzej 15 min, zapas 4 min na wyjazd, zapis i wyjscie) -
linia `budzet etapu widokow: N s`. Doby po etapie zwykle nie dobiegna do 40 - koniec "miekki limit" (kod 1) jest wtedy normalny; liczy sie spis zdjec.
Za malo czasu (widoki z powodem `limit N s etapu widokow`) - dwa biegi: slowa `kampania299 pol1`, potem `kampania299 pol2`.
Czas kampanii w etapie prawie stoi (ekrany, menu osad): co 25 s postoju etap pcha czas na 1,5 s (mapa: Play; osada: menu czekania jak "Wait here") -
inaczej CrashScribe po 60 s klika wyjscie z menu osady, a po 10 min postoju konczy bieg. W logu `czas kampanii pchniety`.

### Bieg A - kampania (ok. 15-20 min)
```
Set-Content -Encoding ascii "$env:USERPROFILE\Documents\Mount and Blade II Bannerlord\CrashScribe\armoury-raport618.flag" "kampania299 menu299"
& C:\Users\GAME\bannerlord-autotest\test\bieg-bitwa-335.ps1 -DllDir <katalog z Armoury.dll> -CsAt C:\Users\GAME\bannerlord-autotest\cs\CrashScribe-at-n393-hs.dll `
  -Tree <worktree> -Out C:\Users\GAME\bannerlord-autotest\test\at-299a.out.txt -Days 40 -LoadSave autotest-przekierowany-<zapis>
```
Widoki: ok. 85 wpisow spisu (z `-off` ok. 150 zdjec). Najlepszy zapis: gracz w krolestwie, z wlasnym miastem (zarzadzanie, zaloga, lochy),
dzieckiem 2-17 lat (edukacja), na czystej mapie (nie w oblezeniu - zapis Jeffa z 20.11 stal w oblezeniu). Czego zapis nie ma - linia POMINIETE z powodem.

### Bieg B - misja (ok. 20 min)
```
Set-Content -Encoding ascii "...\CrashScribe\armoury-raport618.flag" "misja299 menu299"
& ...\bieg-bitwa-335.ps1 -DllDir ... -CsAt ...\CrashScribe-at-n393-hs.dll -Tree ... -Out ...\at-299b.out.txt -Days 1 `
  -Battles 3 -BattleSec 150 -LordBattles 1 -Tournament -LoadSave autotest-przekierowany-<zapis>
```
Kolejnosc w autotescie: turniej (-Tournament) -> arena (bez -NoArena) -> bitwy w polu (mocna, odwrot, slaba) -> bitwy z lordem.
Kazdy krok misji raz na bieg i rodzaj misji (kolejna bitwa robi tylko brakujace). Szyk przed bitwa: autotest konczy rozstawienie 2 s
po gotowosci - zdjecie szybkie (5 klatek i 250 ms, najpozniej 0,85 s; bez -off). Menu Esc: tylko zachowanie MissionEscapeMenuView
(nie opcje w misji ani BoundaryCrossingView). RBM: pasek stanu oddzialow (UnitStatusMissionView) wlaczany na zdjecie i wylaczany.

### Bieg C - dawny lancuch (ok. 20 min)
```
Set-Content -Encoding ascii "...\CrashScribe\armoury-raport618.flag" "stare"
& ...\bieg-bitwa-335.ps1 ... -Days 40 -LoadSave autotest-przekierowany-<zapis>
```
To samo co przed 299 (pasek, karty, menu osad, 9 ekranow 624) plus kuznia `-historia` i `-szablon`. Spis C obejmuje tez zakladki BK
rodu (`ekran624-rod-dwor`, `-domena`) i postaci (`ekran624-postac-edukacja`, `-wiara` - plik postaci robi zespol postac); te same zakladki
sa tez w biegu A (`bk-rod-*`, `bk-postac-*`). Skrypt sprawdzajacy czyta takze linie POMINIETE dawnego lancucha 624.
Pusty plik flagi = A + B + C naraz (dlugi bieg, ponad limit 18 min gry - nie polecane).

## Oslony zdjec (299r1)
- **CrashScribe wstrzymany:** na czas widokow kampanii kroki StepRun/StepSettle CrashScribe sa pomijane (latka Harmony; etap zostaje, okienka
  dostaja te same odpowiedzi) - nie osadza druzyny w miescie, nie konczy rozmowy, nie przewija czasu; limit czasu biegu i zamykanie okien gry
  dzialaja. Druzyna w osadzie CrashScribe wychodzi z niej przed widokiem, czas STOP (`wyjazd z osady ... osadzona przez autotest CrashScribe`). W logu `autotest CrashScribe WSTRZYMANY` /
  `wznowiony`. Bitwa w srodku etapu - CrashScribe wznowiony do jej konca.
- **Zawieszenie:** `CrashScribe\armoury-zdjecia299-widok.txt` (START/OK) - gdy gra zawisnie na widoku (jest `hang-*.log` albo `crash*.log`),
  nastepny bieg dopisuje widok do `CrashScribe\armoury-zdjecia299-pomijane.txt` (nazwa TAB powod TAB data) i pomija go z powodem przez 24 h.
  Usuniecie linii = widok znow probowany; linia bez daty = pomijany na stale.
- **Kursor i komunikaty:** kursor w lewy gorny rog (1,1), dymek zgaszony; komunikaty czyszczone, gdy widok gotowy, a zdjecie w nastepnym kroku
  (takze menu glowne, kroki misji - tam bez ruszania myszy; lancuch 624 i jego ekrany - kursor przed kazdym krokiem).
- **-off:** kazdy widok, dodatek i okno szybkie (ponowne otwarcie przy wylaczonej warstwie); bez slowa `bezoff`.

## Sprawdzenie po biegu
```
python -I test/sprawdz-zdjecia-299.py --bieg A                       # najnowszy log Armoury, zdjecia od jego startu
python -I test/sprawdz-zdjecia-299.py --bieg B --od "2026-11-26 14:00"
python -I test/sprawdz-zdjecia-299.py --log <log A> <log C> <log B>  # 299r2: cala seria naraz (spacja albo przecinek)
```
Wypisuje kazdy wpis spisu `test/zdjecia-299.txt`: OK / BRAK / POMINIETE (powod z logu), brakujace `-off`, za male pliki (dysk C zeruje),
zdjecia spoza spisu (zgrupowane po przedrostku) i inne linie POMINIETE. Kod 0 - brak BRAKOW we wpisach bez warunku.
299r2: przy kilku logach wynik laczny - OK z ktoregokolwiek biegu, przy wpisie litera biegu (A widoki kampanii, B misja, C dawny lancuch 624 -
z tresci logu; wprost `--log A=plik B=plik`); okno czasu od najwczesniejszego logu do czasu pliku ostatniego logu + 2 min (bez `--od`). Porownanie obrazow (wylacza `--bez-duplikatow`; 72 wiersze z kazdego BMP, ok. 2 s): "prawie takie same jak poprzednie"
(zdjecie = wczesniejsze tej samej grupy widoku albo poprzednie w biegu - widok nie zmienil ekranu: brak zakladki, ekran ladowania itd.)
i "pary z -off prawie takie same" (warstwa nie zgaszona albo widok bez skorki B). Prog: mniej niz 0,4% punktow zmienionych o 10+ poziomow.

## Oslony zdjec (299r2)
- **Misja - -off pod wlasciwa nazwa:** w 299r1 -off robil sie pod nazwa NASTEPNEGO kroku (misja-hud -> misja-rbm-status-off, rozkazy -> tablica-off,
  opcje -> esc-off), nastepny krok nie byl otwierany, a rozkazy zostawaly otwarte; stad brak misja-hud-off/-rozkazy-off/-opcje-off, arena-hud-off,
  arena-opcje-off, scena-hud-off i tablica bez tablicy. Teraz "zrobione wczesniej" sprawdzane tylko przed startem kroku.
- **Misja - widok sprawdzany przed zdjeciem:** rozkazy (IsToggleOrderShown), tablica i koniec (ShowScoreboard), opcje, Esc, paski RBM (ile widocznych),
  rozmowa. Widoku nie widac - jedno ponowne otwarcie, potem `POMINIETE ...: widoku nie widac na ekranie (powod)` zamiast zdjecia samego HUD.
- **Tablica wynikow:** gra zamyka ja w nastepnej klatce bez trzymanego Tab - na czas zdjecia `_forceScoreboardToggle` = true (tryb przelacznika), potem
  wartosc z powrotem. `misja-koniec` otwiera tablice wyniku (gra pokazuje ja dopiero po Tab).
- **Rozmowa:** tylko w scenie (`scena-rozmowa`, pierwszy krok sceny - misja w scenie trwa 3-7 s) - krok sam zaczyna rozmowe z najblizsza przyjazna postacia (najpierw nie-bohater), nic nie
  wybiera, konczy ja po zdjeciu. Linie `misja-rozmowa` / `arena-rozmowa` znikaja (w bitwie i na arenie rozmow nie ma).
- **Ekran ladowania:** zadne zdjecie "po wyrenderowaniu" (Steady623) nie powstaje, gdy ekran ladowania stoi (299r1: gora623p-osada,
  karta5-menu-lewo-encounter / -prisoner_wait = ekran ladowania).
- **Dziennik 623i:** zdjecia bez czyszczenia komunikatow (czyszczenie kasowalo 3 linie probne - dziennik pusty, rozwiniety = zamkniety).
- **Dymki 623n:** dymek pokazywany od nowa w kazdej klatce, gdy zgasnie, az do zdjecia (wszystkie trzy - podpowiedz tez jest dymkiem
  GauntletInformationView); dymek nie stoi (GetIsAnyTooltipActive) po jeszcze jednym pokazaniu - POMINIETE zamiast zdjecia mapy.
- **Rozkazy:** tylko gdy gracz ma oddzialy pod soba (PlayerHasAnyTroopUnderThem) i pasek ma zestawy (OrderSets) - inaczej POMINIETE (pusty pasek).
- **Dziennik 623i:** przed 3 liniami probnymi czyszczenie komunikatow (logi modow nie na zdjeciu).
- **Cel dob po widokach:** po etapie widokow cel dob CrashScribe skracany do tego, co miesci sie w miekkim limicie (25 s/dobe, zapas 180 s) -
  linia `cel dob CrashScribe skrocony z X do Y`; bieg A konczy sie "dotarl", nie "miekki limit".
- **Napisy probne jak w grze:** bez "(autotest 299)" w tytulach okienek, nazwach druzyn (lup: "Captives", wymiana: "Sworn Swords"), powiadomieniu,
  szybkiej informacji (3 s zamiast 6 s - baner nie wchodzi na zapis-wczytaj), wydarzeniu ROT i dzienniku.
- **Widoki kampanii:** ekw-lup (klucz lupu PartyBase.MainParty - z kluczem osady ekran sie nie otwieral), bk-kultury / -religie / -gildia w miescie (BK otwiera je
  z menu osady), bk-krolestwo-kraina usuniete (bk-krolestwo to juz Realm), barter zamykany tylko raz (NRE w 299r1).
- **ekran624-ekwipunek-styl3** to swiadomie wyglad gry (pasek w stylu 3) - nie oceniac w serii B.

## Wyjscie z gry: "wyjscie-wisi" (bieg A 26.11)
Wywrotka silnika przy wyjsciu - nie nasza wina; ale "NIE DOTARL" (miekki limit, doba 942/960) to czas zjedzony przez widoki - od 299r2 cel dob skracany. Etap widokow skonczyl sie o 14:01 (CrashScribe wznowiony, okna zamkniete), bieg skonczyl sie miekkim limitem 24 min (doby nie dobiegly do 40 -
opisane wyzej jako normalne), potem QuitGame: silnik zwolnil juz cala czesc zarzadzana ("There are no living managed objects") i wywrocil sie w kodzie
natywnym (0xC0000005, TaleWorlds.Native, bez ramek zarzadzanych) - "znany blad silnika przy wyjsciu", w logach skryptu w 200 z 816 biegow od 22.10;
26.11 takze bieg C (wynik OK) i bieg 12:49. Okno bledu silnika czeka na klikniecie, skrypt zabija proces - stad etykieta "wyjscie-wisi".
Czysto wyszedl tylko bieg B (misja; 71 tekstur RT przy wyjsciu wobec 135-142 w biegach z ekranami kampanii) - mozliwy zwiazek z liczba tekstur
ekranow, ale zaden obiekt zarzadzany nie zostal; zdjecia nie zostawiaja otwartego okna.

## Limity czasu (zeby bieg nie zawisl)
- kampania: kazdy widok najwyzej Wait + 10 s na pokazanie, 8 s na `-off` i na kazdy dodatek, wjazd do osady 12 s, powrot na mape 4 proby,
  caly etap 240-247 najwyzej 15 min albo mniej - do miekkiego limitu biegu bez 4 min (reszta POMINIETA); misja w trakcie - etap czeka (limit dalej liczy);
- misja: warunek kroku najwyzej 20-90 s, wyrenderowanie 8 s, koniec misji - reszta krokow POMINIETA;
- menu glowne: najwyzej 7 s, `-off` do 7,5 s od wejscia (potem POMINIETE - autotest wczytuje zapis po 8 s; ladowanie zawsze cofa warstwe).
