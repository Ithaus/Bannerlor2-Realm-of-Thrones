# 618 - prototyp okna "The steward's account" (raport z pobytu w miescie)

Jeff 17.11: "zrob prototyp 4 i 5 w grze". Cel: zobaczyc na zrzucie z gry, jak naprawde wygladaja dwa style z makiet - 4 "Zwoj z pieczecia" i 5 "Karta herbowa".
To prototyp wygladu: dane czesciowo prawdziwe, reszta przykladowa. Prawdziwa ksiega pobytu (co gracz wydal i zarobil w miescie) bedzie pozniej.

## Jak to otworzyc

- Menu miasta: **Steward's account (prototype)** (Recenzja 618: w podmenu **Town affairs** - wpis w planie TownMenus; bez porzadku menu m95 na koncu menu miasta). Klucz MCM `ReportPrototype618` (grupa "The steward's account (prototype)", domyslnie TAK).
- Styl startowy: klucz `ReportPrototypeStyle618` (4 = zwoj, 5 = karta herbowa, domyslnie 4).
- W oknie, z prawej strony karty, na przyciemnionym tle: przelacznik **Scroll / Heraldic** (zmienia styl od razu; Recenzja 618: zapamietany na sesje w pamieci, bez nadpisywania klucza MCM; autotest stylu gracza nie zmienia).
- Zamykanie: przycisk **Close**, Esc albo Enter. **Earlier stays** - w prototypie tylko komunikat (wczesniejszych pobytow jeszcze nie ma).
- Klikniecie wiersza **> Arms and armour bought** rozwija liste: Swords and axes 14, Spears and pikes 22, Mail hauberks 6, Shields 9, Arrows 12 sheaves.

## Co jest prawdziwe, a co przykladowe

| Pozycja | Skad |
|---|---|
| Miasto w podtytule | prawdziwe - miasto, w ktorym stoi gracz (poza miastem: ostatnio odwiedzona osada) |
| Daty "day X to day Y of the year R" | prawdziwe - od wjazdu do teraz (kalendarz Armoury, dzien roku + rok) |
| Days within the walls | prawdziwe - doby od wjazdu (zaczeta doba liczy sie jako cala, najmniej 1) |
| Purse at the gate X to Y | prawdziwe - zloto gracza przy wjezdzie i teraz |
| Bread, ale and lodging 412; Wages paid 1,860; Mending of mail and blades 238 | przykladowe |
| Arms and armour bought 5,630 (rozwiniecie 1,540 + 880 + 2,400 + 450 + 360) | przykladowe |
| Horses bought, 3 - 2,700; Loot sold to merchants + 3,950 (zielonkawo) | przykladowe |

Wjazd zapisuje `CampaignEvents.SettlementEntered` (tylko gracz, tylko miasto). Bez zapisu w grze: gdy gracz stal w miescie juz przy wczytaniu,
okno liczy od wczytania i notka pod tabela mowi to wprost ("Counted from the load, not from your arrival.").
Notka pod tabela zawsze mowi, ze reszta to liczby przykladowe.

## Jak to dziala

- Kod: `Armoury/src/StewardReport618.cs` (StewardReport618 - menu, wjazd, okno, autotest zdjec; StewardReport618VM, StewardRow618VM).
  Wpiecia: `ArmouryBehavior` (opcja menu po IronBank, nasluch SettlementEntered), `SubModuleMain.OnApplicationTick` (Report618Tick co klatke, z licznikiem
  bledow ladowania typu), `SubModuleMain.OnGameEnd` (GameEnd), `StoryPictures.AppTick` (tekstura nie jest zwalniana, dopoki okno otwarte).
- Okno: wlasna warstwa Gauntlet jak okno lupu (`GauntletLayer` 4500, `LoadMovie`, fokus, ograniczenia wejscia, zdjecie warstwy przy zmianie ekranu).
  Prefab `Armoury/GUI/Prefabs/ArmStewardReport618.xml`: przyciemnione tlo (`BlankWhiteSquare_9` #000000B8), karta 900x1040 na srodku.
- Pergamin: jedna tekstura PNG z `Armoury/Images/Raport618/` przez `StoryPictures.Acquire` (sprawdzenie bajtow pliku, `Texture.CreateFromMemory`,
  sprite `arm_raport618_*`). Podmiana PNG dziala bez przebudowy DLL (plik sprawdzany przy kazdym otwarciu).
  - `raport618_scroll.png` - styl 4: rozwiniety pergamin z poszarpanymi bokami, drewniane walki u gory i dolu (zwiniety pergamin ze spirala na koncu,
    galki, kreskowanie cienia), woskowa czerwona pieczec z wstazkami w prawym dolnym rogu (wosk cieniowany z mapy wysokosci, wycisniety leb wilka).
  - `raport618_heraldic.png` - styl 5 z herbem: podwojna ramka atramentem z kropkami, plecione wezly w rogach (pasmo z przerwami pod spodem),
    proporce (czerwony i niebieski) na skrzyzowanych drzewcach z grotami, drazek ze sznurem i kutasami - pod nim gra rysuje **prawdziwy herb rodu gracza**
    (`BannerImageIdentifierVM(Clan.PlayerClan.Banner)` + `MaskedTextureWidget` z pedzlem gry `Clan.TornBanner`, x 402..498, y 68..184).
  - `raport618_heraldic_wolf.png` - styl 5 bez herbu (zapas): w tym miejscu tarcza z lbem wilka.
- Tekst: pedzel gry `Kingdom.Voter.TupleName.Text` (czcionka Galahad - jedyna szeryfowa w grze, ciemny atrament bez poswiaty), kolor #4A2E18
  (podtytul i rozwiniecie #5A3A22, notka #6A4A30, lup #3E6B2E). Tytul wielkimi literami (Galahad nie ma kapitalikow ani kursywy - podtytul i notka
  sa prosta czcionka, jasniejszym atramentem).
- Polozenia narysowane na teksturze musza sie zgadzac z prefabem: gora tresci (`ContentTop` 140 zwoj, 215 karta), zawijas pod podtytulem (gora + 98),
  kartusze przyciskow (y 868..912, x 255..435 i 465..645), herb.

## Grafika - skrypt

`python -I tools/raport618/rysuj_raport618.py [katalog]` (domyslnie `Armoury/Images/Raport618`; PIL + numpy, bez scipy; stale ziarno = ten sam wynik).
Obraz rysowany 1800x2080 (2x okna), zapisany 1350x1560 (1.5x, LANCZOS - Recenzja 618: mniej postrzepienia cienkich linii bez mipmap, ok. 2.4-3 MB), RGBA - przezroczyste tlo poza kartka z miekkim cieniem; piksele przezroczyste maja ciemny kolor (gdyby gra pominela alfe - ciemne tlo).
Wszystko "recznie": linie z drzeniem (szum 1D wzdluz normalnej), podwojne pociagniecie (drugie ciensze, przesuniete, krotsze/dluzsze), kreskowanie cieni
z przerwami i wygaszaniem, atrament przepuszczony przez ziarno papieru i nacisk piora; pergamin z szumu (plamy barwy, wlokna, zaschniete krople
z obwodka, piegi, ciemniejsze i nadpalone brzegi, naderwania krawedzi).

## Autotest zdjec

Tylko z DLL autotestu CrashScribe (`LogGate.Mode` 1/2) i plikiem `Documents\Mount and Blade II Bannerlord\CrashScribe\armoury-raport618.flag`:
na mapie (MapState, bez misji, bez zapytania, bez okna lupu), 30 s czasu rzeczywistego od wczytania -> okno w stylu 4 -> po 2,5 s zdjecie
`CrashScribe\zdjecia\raport618\raport618-scroll-HHmmss.png` -> styl 5 + rozwinieta lista broni -> po 2,5 s zdjecie `raport618-heraldic-HHmmss.png`
-> zamkniecie. Silnik (`TaleWorlds.Engine.Utilities.TakeScreenshot`) zapisuje BMP mimo rozszerzenia .png - zamiana na PNG po stronie watku glownego.
Linie logu Armoury: `Raport (618): ...` (otwarcie z opisem pergaminu i danych, styl, nazwy zdjec, koniec). Okno otwiera sie takze poza miastem
(wtedy podtytul ma ostatnio odwiedzona osade).

## Do zrobienia po decyzji Jeffa

Wybor stylu (albo oba z przelacznikiem), potem prawdziwa ksiega pobytu: wydatki na jedzenie i nocleg, zold, naprawy, zakupy broni/zbroi wedlug rodzaju,
konie, sprzedaz lupu - zapisywane w trakcie pobytu (z zapisem gry), "Earlier stays" z poprzednimi pobytami, opcja menu na wlasciwym miejscu (przed "Leave").
