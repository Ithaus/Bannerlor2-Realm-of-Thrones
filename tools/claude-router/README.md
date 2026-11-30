# Router modeli dla Claude Code

Cel: oszczędzać tokeny bez utraty jakości. Proste rzeczy robią tańsze modele, a projekt, przegląd, cudzy kod, ekonomia i AI zostają na mocnym modelu.

Router jest zainstalowany **globalnie** (`C:\Users\GAME\.claude`), więc działa w każdym projekcie. Źródła są w tym folderze w repo, a git przenosi je na drugi komputer.

## Co robi

| Element | Gdzie | Co robi |
|---|---|---|
| Hook przy każdej wiadomości | `~/.claude/router/router.py prompt` | Klasyfikuje zadanie po słowach kluczowych, bez modelu, za darmo. Pokazuje linijkę `ROUTER: poziom S/M/L ... teraz: <model>`. |
| Hook na koniec tury | `router.py stop` | Liczy tokeny tury z transkryptów (główna rozmowa i pomocnicy osobno, według modelu). Pokazuje `ROUTER tura: ...` i zapisuje wynik w dzienniku. |
| Agent `czytacz` | Haiku, low | Czyta logi, szuka w kodzie, robi zestawienia. Niczego nie zmienia. |
| Agent `rzemieslnik` | Sonnet, medium | Zmiana w jednym pliku, CHANGELOG, build, commit. |
| Agent `architekt` | Fable, high | Projekt, złożona logika AI i ekonomii, plan łatki na cudzy mod. |
| Agent `recenzent` | Opus, high | Adwersaryjny przegląd przed wgraniem. |
| `/tanio <zadanie>` | Sonnet 5.5 medium | Jedna tura na tańszym modelu. |
| `/mocno <zadanie>` | Fable 5.2 high | Jedna tura na najmocniejszym modelu. |
| Wynik automatyczny | hook przy wiadomości | Twoja następna wiadomość ocenia poprzednie zadanie: skarga („nie działa”, „dalej”, „źle”, „crash”, „cofnij” ...) = `poprawki`, brak skargi = `ok`. |
| `/wynik ok` albo `/wynik poprawki [uwaga]` | | Ręczna ocena ostatniego zadania. Zawsze wygrywa z automatyczną. |
| Wspólny dziennik | `OneDrive\ClaudeRouter` | Oba komputery piszą do jednego folderu, każdy do własnego pliku. Raport liczy wszystko razem. |
| `/router-raport` | | Zestawienie: poziomy, koszt na zadanie, ok i poprawki. |
| `/router [cien\|aktywny\|wylaczony]` | | Pokazuje albo zmienia tryb. `/router test <zadanie>` pokazuje klasyfikację bez zapisu. `/router wspolny` pokazuje, gdzie jest dziennik. |

## Co i gdzie łapie

- **Każde konto Claude na tym komputerze i każdy projekt.** Router jest w ustawieniach użytkownika Windows, nie w koncie Claude. Działa w zakładce Code aplikacji, w terminalu `claude` i we wtyczce do edytora, razem z agentami i workflow.
- **Nie łapie** zwykłego czatu na claude.ai, telefonu ani sesji w chmurze (claude.ai/code), bo one nie działają na Twoim komputerze.
- **Po restarcie komputera nic nie trzeba robić.** To nie jest program w tle: Claude Code uruchamia skrypt sam przy każdej wiadomości.
- **Jest zainstalowany lokalnie, nie z serwera.** Pliki leżą w `C:\Users\GAME\.claude`. Źródła są w repo, a dziennik synchronizuje OneDrive.

Skille `/wynik`, `/router` i `/router-raport` same chodzą na Haiku, więc prawie nic nie kosztują.

## Poziomy

- **S, czytanie**: logi, wyszukiwanie, pytania. Pomocnik: `czytacz` (Haiku). Wnioski ocenia główna rozmowa.
- **M, mała zmiana**: poprawka, wpis, build, commit. Główna rozmowa: Opus 5.5 medium. Pomocnik: `rzemieslnik` (Sonnet). Jeśli zmiana idzie do gry, przegląd robi `recenzent`.
- **L, projekt albo ryzyko**: projekt, przegląd, crash, **zmiana w cudzym kodzie (BK, DTE, ROT, RBM, gra), ekonomii albo AI**. Główna rozmowa: Opus 5.5 high albo Fable 5.2.
- **Workflow/ultracode: TAK** tylko na poziomie L, gdy zadanie jest szerokie („cały”, „wszystkie”, „pełny audyt”) albo sam napiszesz „ultracode”. W każdym innym przypadku: NIE.
- **Twarda granica**: zmian w cudzym kodzie, ekonomii i AI router nigdy nie ocenia niżej niż L.
- **Ostrożność**: niejasne zadanie dostaje M, nie S.
- **Podbijanie**: jeśli w kategorii są co najmniej 2 „poprawki” w ostatnich 5 ocenionych zadaniach (ręcznie albo automatycznie, z obu komputerów), kolejne zadania z tej kategorii dostają poziom wyżej.

## Tryby

- **cien** (domyślny, na start): router tylko zapisuje i pokazuje Ci linijkę. Claude nic od niego nie dostaje, więc praca idzie jak dotąd. Daj mu 3–5 dni, potem `/router-raport`.
- **aktywny**: zalecenie trafia też do Claude'a jako notka w kontekście, a Claude podaje, którego agenta i modelu użył. To nadal podpowiedź, nie przymus.
- **wylaczony**: hooki nic nie robią.

```
/router aktywny
```

## Jak wyłączyć

- Na chwilę: `/router wylaczony`. Z powrotem: `/router cien`.
- Całkiem, w terminalu:

```bash
python tools/claude-router/install.py --usun
```

Usuwa hooki, agentów i skille. Dziennik zostaje w `~/.claude/router/`.

## Instalacja albo aktualizacja (też na drugim komputerze)

```bash
python tools/claude-router/install.py
```

Skrypt kopiuje pliki do `~/.claude` i dopisuje dwa hooki do `~/.claude/settings.json`. Jeśli na komputerze jest OneDrive, ustawia wspólny dziennik w `OneDrive\ClaudeRouter`, a dotychczasowy dziennik lokalny tam przenosi. Na drugim komputerze musi to być to samo konto OneDrive. Ręcznie: `python ~/.claude/router/router.py wspolny <folder>`, wyłączenie: `... wspolny wylacz`. Cudzych hooków nie rusza, a starą wersję zapisuje jako `settings.json.router-bak`. Hooki wchodzą od następnej wiadomości, agenci i skille najpewniej w nowej rozmowie.

## Ważne ograniczenia

- **Hook nie zmienia modelu rozmowy.** Model wybierasz Ty przy otwieraniu rozmowy. Zmienić go na jedną turę mogą tylko `/tanio` i `/mocno`.
- **Rozgałęzienie rozmowy (fork) zawsze ma model rodzica.** Tańszy model może dostać tylko nowy agent.
- **Jeśli ultracode jest włączone dla sesji, ma pierwszeństwo przed routerem.** Największa oszczędność to nie włączać ultracode przy drobnych zadaniach.
- **Klasyfikacja po słowach kluczowych się myli.** Dlatego na start jest tryb cienia i dziennik.
- **`$` w dzienniku to szacunek według cen API**, nie zużycie limitu subskrypcji. Służy do porównań między poziomami.
- **Rozmowa wznowiona albo zaczęta przed instalacją jest liczona dopiero od następnej wiadomości.** Wcześniejszej historii router nie dolicza.
- **Powiadomienia automatyczne** (koniec workflow, wiadomości z innych sesji) nie są nowymi zadaniami. Ich tokeny idą do bieżącego zadania.
- **`/wynik` trafia do ostatniego zadania tej rozmowy**, także gdy masz otwartych kilka.
- **Wynik automatyczny to zgadywanie po słowach.** Skargą jest na przykład „dalej nie działa”, „nadal crash”, „źle”, „cofnij” albo „nie, zrób inaczej”. Samo „crash” bez „dalej”, „nadal” czy „po zmianie” skargą nie jest, a pochwała („już działa”, „nie ma już błędu”) nigdy. Liczy się tylko początek wiadomości, więc wklejony log nie jest skargą. W razie wątpliwości wpisz `/wynik`, bo ręczny zawsze wygrywa.
- **Bez oceny zostają:** ostatnie zadanie rozmowy, po którym nic już nie napisałeś, oraz zadanie przerwane przez Esc albo przez nową wiadomość wysłaną w trakcie pracy, jeśli ta wiadomość nie jest skargą. „ok” router daje tylko wtedy, gdy Claude skończył turę.
- **Odpowiedź na pytanie Claude'a** („1 tak, 2 nie”) liczy się jako „ok” dla poprzedniego zadania.
- **Klasyfikacja jest w razie wątpliwości ostrożna.** Pytania o cudzy kod, ekonomię i AI dostają co najmniej M, a zmiany w nich zawsze L. Fałszywy alarm w górę jest tańszy niż zaniżony poziom.

## Pokazowy przebieg (sprawdzony `router.py test`, 30.11)

**1. Czytanie logu**: „przeczytaj log CrashScribe i powiedz co padło”
```
poziom  : S  (czytanie)
glowna  : dowolna (czytanie nie wymaga mocnego modelu)
pomocnicy: czytanie/szukanie -> agent czytacz (Haiku, low)
workflow/ultracode: NIE
```
Główna rozmowa wysyła `czytacz` (Haiku) i dostaje krótkie streszczenie z cytatami i liniami logu, zamiast tysięcy linii we własnym kontekście.

**2. Mała poprawka w jednym pliku**: „popraw literówkę w komunikacie w Camp.cs”
```
poziom  : M  (zmiana)
glowna  : Opus 5.5 medium (Sonnet wystarczy przy samej mechanice)
pomocnicy: edycja/build/CHANGELOG -> rzemieslnik (Sonnet, medium); czytanie -> czytacz (Haiku);
           zmiana idaca do gry -> przeglad recenzent (Opus, high)
workflow/ultracode: NIE
```

**3. Projekt nowego systemu**: „zaprojektuj nowy system mennicy i kruszcu”
```
poziom  : L  (ryzyko,projekt)
glowna  : Opus 5.5 high albo Fable 5.2
pomocnicy: projekt -> architekt (Fable, high); przeglad -> recenzent (Opus, high); czytanie -> czytacz (Haiku)
workflow/ultracode: NIE   (TAK dopiero przy "caly/pelny audyt" albo jawnym "ultracode")
```

Przykładowa linijka na koniec tury:
```
ROUTER tura: glowna opus: wyj 38k, nowe 274k, cache 3.1M | pomocnicy: haiku x4 wyj 8k | ~3.62 $ wg cen API
```

## Korekta progów po kilku dniach

1. Po zadaniach, które poszły do testu, wpisuj `/wynik ok` albo `/wynik poprawki`.
2. Po 3–5 dniach uruchom `/router-raport`. Patrz na dwie rzeczy: które poziomy dostają poprawki i ile kosztują zadania S oraz M zrobione na Fable.
3. Słowa kluczowe są na górze `router.py` (`CUDZY`, `RYZYKO`, `PROJEKT` ...). Po zmianie uruchom ponownie `install.py`.
4. Gdy raport pokaże, że jest dobrze, przełącz na `/router aktywny`.

## Pliki

- `OneDrive\ClaudeRouter\dziennik-<KOMPUTER>.jsonl`: dziennik każdego komputera. Linie typu `zadanie`, `tura`, `stop` i `wynik` (`auto: true` = ocena automatyczna). Bez OneDrive: `~/.claude/router/dziennik.jsonl`.
- `~/.claude/router/wspolny.txt`: ścieżka wspólnego folderu.
- `~/.claude/router/tryb.txt`: tryb.
- `~/.claude/router/stan/`: przesunięcia w transkryptach, żeby nie liczyć tokenów dwa razy.
- `~/.claude/router/bledy.log`: błędy hooków. Hook nigdy nie blokuje wiadomości.
