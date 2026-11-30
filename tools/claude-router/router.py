# -*- coding: utf-8 -*-
"""
Router modeli dla Claude Code (Jeff, 15.11 / 30.11).

Jeden skrypt, kilka polecen:
  router.py prompt          - hook UserPromptSubmit: klasyfikuje zadanie (bez modelu, za darmo);
                              tu tez zapisuje /wynik (bo tylko hook zna id rozmowy)
  router.py stop            - hook Stop: liczy tokeny tury z transkryptow, dopisuje do dziennika
  router.py wynik ok|poprawki [uwaga]   - wynik recznie (bez id rozmowy: do ostatniego zadania w ogole)
  router.py ostatni-wynik   - pokaz ostatni zapisany wynik (dla skilla /wynik)
  router.py raport          - zestawienie z dziennika
  router.py tryb [cien|aktywny|wylaczony] - pokaz / ustaw tryb
  router.py wspolny [folder|wylacz]     - wspolny dziennik kilku komputerow (np. OneDrive)
  router.py test "tekst"    - pokaz klasyfikacje bez zapisu

Tryby:
  cien      - zapis w dzienniku + linijka dla Jeffa; Claude NIC nie dostaje (nic sie nie zmienia)
  aktywny   - jak cien + zalecenie trafia do kontekstu Claude'a
  wylaczony - hooki nic nie robia

Hook nigdy nie blokuje wiadomosci: kazdy blad konczy sie wyjsciem 0 bez wyniku (slad w bledy.log).
Komentarze bez polskich znakow (zasada repo).
"""
import json
import os
import re
import sys
import time
import unicodedata

HOME = os.path.expanduser("~")
DIR = os.path.join(HOME, ".claude", "router")
LOG = os.path.join(DIR, "dziennik.jsonl")          # dziennik lokalny (gdy brak wspolnego folderu)
MODE_FILE = os.path.join(DIR, "tryb.txt")
SHARED_CFG = os.path.join(DIR, "wspolny.txt")      # sciezka wspolnego folderu (np. OneDrive) - opcjonalnie
STATE_DIR = os.path.join(DIR, "stan")
ERR_LOG = os.path.join(DIR, "bledy.log")
def _host():
    import platform
    return re.sub(r"[^\w-]", "_", os.environ.get("COMPUTERNAME") or platform.node() or "komputer")
HOST = _host()

# ---------------------------------------------------------------- klasyfikacja

def fold(s):
    """male litery, bez polskich znakow (l z kreska tez)."""
    s = s.lower().replace("ł", "l")
    s = unicodedata.normalize("NFKD", s)
    return "".join(c for c in s if not unicodedata.combining(c))

# Wzorce na tekst po fold(). Po przegladzie 30.11: wiecej czasownikow zmiany, nazwy typow cudzych
# modow (BKVolunteerModel, BKROTPatch, DynamicTroopEquipment, Default*Model), slownictwo ekonomii i bitwy.
CUDZY = (r"dekompil|\bdec\b|latk\w* na|harmony|bannerkings|\bbk|\bdte\b|dynamictroop|\brot\b|\brot-|"
         r"realm of thrones|\brbm\b|betterecon|naval|spoils|cudz\w*|kod\w* gry|taleworlds|"
         r"realisticbannerlord|uiextender|\bdefault\w*model|campaignsystem|gamemenu|vanill")
RYZYKO = (r"ekonom|gospodar|\bcen[ayieo]?\b|cenami|cenow|handl|handel|karawan|mennic|kruszc|kruszec|"
          r"podat|\bzlot|dochod|zarob|\bzold|pensj|warsztat|bankrut|pozyczk|\bdlug|wydatk|\blup|"
          r"\bai\b|bitw|taktyk|szyk|formacj|oblez|morale|ucieczk|uciek|lucznik|piechot|jazd|szarz|"
          r"odwrot|fabul|dyplomac|wojn|rekrut|garnizon|\blord")
PROJEKT = (r"zaprojektuj|projektuj|projektowa|projekt (nowego|nowej|systemu|mechanik)|nowy system|"
           r"nowa mechanik|nowy mechanizm|nowa funkcj|przebuduj|refaktor|architektur|zaplanuj|"
           r"rozplanuj|wymysl")
PRZEGLAD = (r"przeglad|przejrz|recenz|audyt|review|adwersar|zweryfik|weryfik|\bocen|"
            r"sprawdz \w*\s?(zmian|kod|diff|latk|calosc)|kontrol\w* calosci|"
            r"czy (jest |to )?(dobr|poprawn|bezpieczn)")
CRASH = (r"crash(?!scribe)|\bctd\b|wywal|wysyp|sypie sie|zawies|zwiech|zacin|freez|czarny ekran|"
         r"wylacza sie|nie wczytuj|nie startuje|zamyka sie|gra padl|padl[aoy]? gra|nullreference|"
         r"wyjat|exception")
ZMIANA = (r"popraw|zmien|napraw|dodaj|usun|literowk|ustaw|przenies|zamien|\bfix|dopisz|wytnij|"
          r"cofnij|przywroc|napisz|\bzrob|zwieksz|zmniejsz|podnies|obniz|wylacz|wlacz|zaimplementuj|"
          r"dorob|przepisz|\bspraw\b|stworz|utworz|wprowadz|rozszerz|ogranicz|zablokuj")
MECHANIKA = r"changelog|zbuduj|\bbuild|kompil|scal|merge|commit|push|wgraj|wgranie|gen_mcm|skopiuj|stan-prac|csproj"
CZYTANIE = (r"przeczytaj|\blog\w*|znajdz|gdzie|pokaz|wypisz|stresc|streszcz|\bile\b|jaki|jaka|jakie|"
            r"co (padlo|jest|robi|sie stalo)|sprawdz|zestaw|lista|wyjasnij|opisz|dlaczego|czemu|"
            r"czy |co to|\?\s*$")
SZEROKO = (r"\bcal(a|e|y|o|ej|ego|ym|osc\w*)\b|wszystk|pelny|pelna|pelne|kazd[aeyo]|wielu plik|"
           r"kilka plik|\bseri[aei]\b|wszedzie")
ULTRA = r"ultracode|workflow"

LEVEL_ORDER = ["S", "M", "L"]

def classify(text):
    t = fold(text)
    has = lambda p: re.search(p, t) is not None
    kat = []
    for name, pat in (("cudzy_kod", CUDZY), ("ryzyko", RYZYKO), ("projekt", PROJEKT),
                      ("przeglad", PRZEGLAD), ("crash", CRASH), ("zmiana", ZMIANA),
                      ("mechanika", MECHANIKA), ("czytanie", CZYTANIE)):
        if has(pat):
            kat.append(name)
    szeroko = has(SZEROKO)
    ultra = has(ULTRA)
    zmienia = any(k in kat for k in ("zmiana", "mechanika", "projekt"))
    risky = "cudzy_kod" in kat or "ryzyko" in kat
    czyta = "czytanie" in kat

    if "projekt" in kat or "przeglad" in kat:
        lvl = "L"
    elif "crash" in kat:
        lvl = "L" if (zmienia or not czyta) else "M"   # samo czytanie logu crasha: M (ocena glowna)
    elif zmienia and risky:
        lvl = "L"          # twarda granica: zmiana w cudzym kodzie / ekonomii / AI
    elif zmienia:
        lvl = "M"
    elif risky:
        lvl = "M" if czyta else "L"   # pytanie o ryzykowny obszar: M; ryzyko bez jasnej intencji: L
    elif czyta:
        lvl = "S"
    else:
        lvl = "M"          # nie wiadomo -> ostroznie srodek
        kat.append("niejasne")
    if lvl == "S" and (len(text) > 600 or szeroko):
        lvl = "M"          # dlugie albo szerokie czytanie
    return lvl, kat, szeroko, ultra

def bump(lvl):
    i = LEVEL_ORDER.index(lvl)
    return LEVEL_ORDER[min(i + 1, 2)]

def outcome_bump(kat, entries=None):
    """Kategoria z >=2 'poprawki' w ostatnich 5 ocenionych zadaniach tej kategorii -> poziom w gore.
    Liczy wyniki reczne i automatyczne, ze wszystkich komputerow."""
    try:
        if entries is None:
            entries = read_log()
        tasks = tasks_with_outcomes(entries)
    except Exception:
        return []
    per = {}
    for x in tasks:
        if x["wynik"]:
            for k in x.get("kat", []):
                per.setdefault(k, []).append(x["wynik"])
    out = []
    for k in kat:
        if k == "niejasne":
            continue
        if per.get(k, [])[-5:].count("poprawki") >= 2:
            out.append(k)
    return out

def family(model):
    m = (model or "").lower()
    for f in ("haiku", "sonnet", "opus", "fable", "mythos"):
        if f in m:
            return "fable" if f == "mythos" else f
    return "?"

def recommend(lvl, kat, szeroko, ultra):
    zmienia = any(k in kat for k in ("zmiana", "mechanika", "projekt"))
    risky = "cudzy_kod" in kat or "ryzyko" in kat
    if lvl == "S":
        main = "dowolna (czytanie nie wymaga mocnego modelu)"
        helpers = "czytanie/szukanie -> agent czytacz (Haiku, low)"
    elif lvl == "M" and not zmienia:
        if "niejasne" in kat:
            main = "Opus 5.5 medium (zadanie niejasne - ocen sam)"
        elif risky or "crash" in kat:
            main = "Opus 5.5 medium (ocena: cudzy kod / ekonomia / AI / crash - nie tani model)"
        else:
            main = "Opus 5.5 medium (ocena wynikow czytania)"
        helpers = "czytanie/szukanie -> czytacz (Haiku, low), wnioski ocenia glowna rozmowa"
    elif lvl == "M":
        main = "Opus 5.5 medium (Sonnet wystarczy przy samej mechanice)"
        helpers = "edycja/build/CHANGELOG -> rzemieslnik (Sonnet, medium); czytanie -> czytacz (Haiku)"
        if "zmiana" in kat:
            helpers += "; zmiana idaca do gry -> przeglad recenzent (Opus, high)"
    else:
        main = "Opus 5.5 high albo Fable 5.2"
        parts = []
        if "projekt" in kat:
            parts.append("projekt -> architekt (Fable, high)")
        parts.append("przeglad -> recenzent (Opus, high)")
        parts.append("czytanie -> czytacz (Haiku)")
        helpers = "; ".join(parts)
    wf = "TAK" if (lvl == "L" and (szeroko or ultra)) else "NIE"
    return main, helpers, wf

def current_model(transcript_path):
    """Model ostatniej odpowiedzi w transkrypcie glownej rozmowy (czytamy tylko koncowke)."""
    try:
        with open(transcript_path, "rb") as f:
            f.seek(0, 2)
            size = f.tell()
            f.seek(max(0, size - 400000))
            tail = f.read().decode("utf-8", "replace")
        for line in reversed(tail.splitlines()):
            if '"model"' not in line:
                continue
            try:
                d = json.loads(line)
            except Exception:
                continue
            m = (d.get("message") or {}).get("model")
            if m and m != "<synthetic>":
                return m
    except Exception:
        pass
    return None

# ---------------------------------------------------------------- dziennik

def ensure_dir():
    os.makedirs(STATE_DIR, exist_ok=True)

def now():
    return time.strftime("%Y-%m-%d %H:%M:%S")

def shared_dir():
    """Wspolny folder (OneDrive) albo None. Folder niedostepny (brak OneDrive) -> None: piszemy lokalnie."""
    try:
        with open(SHARED_CFG, encoding="utf-8") as f:
            p = f.read().strip()
        if p and os.path.isdir(p):
            return p
    except Exception:
        pass
    return None

def write_path():
    """Kazdy komputer pisze do WLASNEGO pliku we wspolnym folderze: synchronizacja OneDrive
    nie robi konfliktow, bo jeden plik ma jednego pisarza."""
    sd = shared_dir()
    return os.path.join(sd, "dziennik-%s.jsonl" % HOST) if sd else LOG

def log_files():
    """Wszystkie dzienniki do czytania: lokalny (jesli jest) + pliki wszystkich komputerow."""
    files = []
    if os.path.exists(LOG):
        files.append(LOG)
    sd = shared_dir()
    if sd:
        try:
            for fn in sorted(os.listdir(sd)):
                if fn.startswith("dziennik-") and fn.endswith(".jsonl"):
                    files.append(os.path.join(sd, fn))
        except OSError:
            pass
    return files

def append_log(entry):
    """Dopisanie pod blokada pliku: rownolegle hooki kilku rozmow nie gubia linii.
    Blokada zawsze lokalna (do pliku tego komputera pisze tylko ten komputer)."""
    ensure_dir()
    entry.setdefault("host", HOST)
    data = (json.dumps(entry, ensure_ascii=False) + "\n").encode("utf-8")
    target = write_path()
    lock_fd = os.open(LOG + ".lock", os.O_RDWR | os.O_CREAT)
    locked = False
    try:
        try:
            import msvcrt
            for _ in range(200):
                try:
                    os.lseek(lock_fd, 0, 0)
                    msvcrt.locking(lock_fd, msvcrt.LK_NBLCK, 1)
                    locked = True
                    break
                except OSError:
                    time.sleep(0.02)
        except ImportError:
            import fcntl
            fcntl.flock(lock_fd, fcntl.LOCK_EX)
            locked = True
        for i in range(10):
            try:
                with open(target, "ab") as f:
                    f.write(data)
                break
            except OSError:
                if i == 9 and target != LOG:
                    with open(LOG, "ab") as f:      # OneDrive trzyma plik: zapis lokalny (raport czyta oba)
                        f.write(data)
                elif i == 9:
                    raise
                time.sleep(0.05)
    finally:
        if locked:
            try:
                import msvcrt
                os.lseek(lock_fd, 0, 0)
                msvcrt.locking(lock_fd, msvcrt.LK_UNLCK, 1)
            except ImportError:
                pass
            except OSError:
                pass
        os.close(lock_fd)

def read_log():
    """Wpisy ze wszystkich dziennikow. W obrebie pliku kolejnosc dopisania (nie sortujemy - zmiana czasu
    czy NTP nie przestawi tury przed zadanie); miedzy plikami scalanie po czasie. Identyczne linie
    (np. kopia konfliktu OneDrive) liczone raz."""
    import heapq
    per_file = []
    seen = set()
    for p in log_files():
        rows = []
        try:
            with open(p, encoding="utf-8", errors="replace") as f:
                for line in f:
                    line = line.strip()
                    if not line or line in seen:
                        continue
                    seen.add(line)
                    try:
                        rows.append(json.loads(line))
                    except Exception:
                        pass
        except OSError:
            pass
        per_file.append(rows)
    return list(heapq.merge(*per_file, key=lambda e: str(e.get("ts") or "")))

def new_zid():
    import uuid
    return uuid.uuid4().hex[:12]

def tasks_with_outcomes(entries):
    """Zadania z kosztem i wynikiem. Wynik reczny (/wynik) zawsze wygrywa z automatycznym;
    automatyczny nie nadpisuje recznego. Stare wpisy bez zid: wynik do ostatniego zadania rozmowy."""
    tasks, by_zid = [], {}
    open_by_sid, last_by_sid = {}, {}
    for e in entries:
        t = e.get("t")
        sid = e.get("sid")
        if t == "zadanie":
            x = dict(e, usd=0.0, out=0, wynik=None, auto=False)
            tasks.append(x)
            if e.get("zid"):
                by_zid[e["zid"]] = x
            open_by_sid[sid] = x
            last_by_sid[sid] = x
        elif t == "meta":
            open_by_sid[sid] = None
        elif t == "tura":
            x = open_by_sid.get(sid)
            if x:
                x["usd"] += e.get("usd") or 0
                for part in ("glowna", "pomocnicy"):
                    for c in (e.get(part) or {}).values():
                        x["out"] += c.get("out", 0)
        elif t == "wynik":
            x = by_zid.get(e.get("zid")) if e.get("zid") else last_by_sid.get(sid)
            if not x:
                continue
            auto = bool(e.get("auto"))
            if auto and x["wynik"] and not x["auto"]:
                continue          # reczny juz jest
            x["wynik"] = e.get("wynik")
            x["auto"] = auto
    return tasks

# Skarga w nastepnej wiadomosci = poprzednie zadanie wyszlo zle (wynik automatyczny "poprawki").
# Tekst po fold(), tylko poczatek (wklejony log z "crash"/"blad" to nie skarga). Brak skargi = "ok" (auto).
# Po przegladzie 30.11: bez ogolnych slow ("znow", "ponownie", "to samo", "padl", "wywal", "brakuje",
# "regres"), bo lapaly zwykle polecenia; crash liczy sie tylko z "dalej/nadal/znowu/po zmianie".
UPORCZYWE = r"(dalej|nadal|wciaz|znowu|znow|ciagle|teraz|po (tej |twojej )?(zmian|poprawc|wgrani)\w*|od (tej zmiany|wgrania))"
OBJAW = r"(crash\w*(?!scribe)|ctd|wywal\w*|wysyp\w*|sypie|zawies\w*|zwiech\w*|blad|bledy|wyjat\w*|exception|nie dziala|nie wczytuje|nie startuje)"
SKARGA = (r"^nie\s*[,.!]|nie dziala|nie zadzialal|nie poprawil|nie zmienil|nie zrobil|nic sie nie zmienil|"
          r"dalej nie|nadal nie|wciaz nie|znowu nie|dalej jest|nadal jest|wciaz jest|"
          r"ten sam (blad|problem|crash)|to samo co (przedtem|wczesniej)|"
          r"\bzle\b|bledn\w* (wynik|liczb|kod|odpowiedz|zmian)|nie o to|to nie to|nie tak\b|zrob(cie)? to inaczej|"
          r"\bcofnij|przywroc (poprzedni|stara|stare|stary|to)|zepsul|popsul|psuje (sie|gre|zapis)|gorzej niz|"
          r"pomylil|klamies|nieprawda|zapomnial|pominal|"
          + UPORCZYWE + r"\s+(sie\s+)?" + OBJAW + "|" + OBJAW + r"\s+(sie\s+)?" + UPORCZYWE)
POCHWALA = r"(juz|teraz) (nie |dziala|jest ok|jest dobrze)|\bnie \w+ juz\b|nie ma juz|zniknel\w*|naprawione|dziala!|dzieki|super|swietnie"

def is_complaint(text):
    t = fold(text)[:300]
    if re.search(POCHWALA, t):
        return False
    return re.search(SKARGA, t) is not None

def get_mode():
    try:
        with open(MODE_FILE, encoding="utf-8") as f:
            m = f.read().strip()
            if m in ("cien", "aktywny", "wylaczony"):
                return m
    except Exception:
        pass
    return "cien"

def note_error(where):
    try:
        import traceback
        ensure_dir()
        with open(ERR_LOG, "a", encoding="utf-8") as f:
            f.write("%s %s\n%s\n" % (now(), where, traceback.format_exc()))
    except Exception:
        pass

def read_stdin_json():
    raw = sys.stdin.buffer.read().decode("utf-8", "replace")
    return json.loads(raw) if raw.strip() else {}

def emit(obj):
    sys.stdout.write(json.dumps(obj, ensure_ascii=True))
    sys.stdout.flush()

# ---------------------------------------------------------------- stan (przesuniecia w transkryptach)

def state_path(sid):
    return os.path.join(STATE_DIR, re.sub(r"[^\w-]", "_", sid or "_") + ".json")

def load_state(sid):
    try:
        with open(state_path(sid), encoding="utf-8") as f:
            return json.load(f)
    except Exception:
        return None

def save_state(sid, st):
    ensure_dir()
    p = state_path(sid)
    tmp = p + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(st, f)
    os.replace(tmp, p)        # atomowo: urwany zapis nie zostawia uszkodzonego stanu

def session_files(tp):
    files = [tp]
    sess_dir = os.path.splitext(tp)[0]
    if os.path.isdir(sess_dir):
        for root, _dirs, fs in os.walk(sess_dir):
            for fn in fs:
                if fn.endswith(".jsonl"):
                    files.append(os.path.join(root, fn))
    return files

def baseline(tp):
    """Stan startowy: przesuniecie = obecny rozmiar kazdego pliku, nic nie liczymy.
    Dzieki temu wznowiona stara rozmowa nie wlicza calej historii do jednego zadania."""
    st = {"files": {}, "ids": {}}
    for p in session_files(tp):
        try:
            st["files"][p] = os.path.getsize(p)
        except OSError:
            pass
    return st

# ---------------------------------------------------------------- hook: prompt

META_PREFIX = ("/wynik", "/router")   # /router i /router-raport

def cmd_prompt():
    mode = get_mode()
    if mode == "wylaczony":
        return
    d = read_stdin_json()
    text = d.get("prompt") or ""
    if not isinstance(text, str) or not text.strip():
        return
    sid = d.get("session_id")
    tp = d.get("transcript_path") or ""
    if tp and load_state(sid) is None:
        # stara rozmowa: start od obecnego miejsca; nowa (transkryptu jeszcze nie ma): liczymy od zera
        # (rozgaleziona rozmowa moze dostac kopie starej historii: "od" pomija linie sprzed tej chwili)
        save_state(sid, baseline(tp) if os.path.exists(tp) else {"files": {}, "ids": {}, "od": time.time() - 5})
    low = fold(text.strip())
    # Powiadomienia automatyczne (<task-notification>, <side-sessions-event>, <cross-session-message> ...)
    # tez przechodza przez ten hook. To nie nowe zadanie Jeffa: bez wpisu, ich tokeny ida do biezacego zadania.
    if re.match(r"<[a-z][a-z0-9_-]*[\s>]", low):
        return
    entries = read_log()
    last = None
    turn_ended = False     # czy po ostatnim zadaniu tej rozmowy byl koniec tury (hook Stop)
    for e in reversed(entries):
        if e.get("sid") != sid:
            continue
        if e.get("t") in ("tura", "stop"):
            turn_ended = True
        if e.get("t") == "zadanie":
            last = e
            break
    if low.startswith(META_PREFIX):
        if low.startswith("/wynik"):
            parts = text.strip().split(None, 2)
            res = parts[1].lower() if len(parts) > 1 else ""
            if res in ("ok", "poprawki"):
                append_log({"t": "wynik", "ts": now(), "sid": sid, "zid": (last or {}).get("zid"),
                            "wynik": res, "auto": False,
                            "uwaga": (parts[2] if len(parts) > 2 else "")[:200],
                            "do_zadania": (last or {}).get("zadanie", "")[:80]})
        append_log({"t": "meta", "ts": now(), "sid": sid})   # zamyka zadanie: tura polecenia nie jest mu liczona
        return
    # Wynik automatyczny poprzedniego zadania tej rozmowy (tylko gdy nie ma jeszcze zadnego wyniku;
    # reczny /wynik i tak wygrywa w raporcie):
    # - skarga = poprawki (takze w trakcie pracy albo po Esc: "nie, zrob to inaczej");
    # - brak skargi = ok, ale TYLKO gdy tura sie skonczyla (hook Stop). Wiadomosc wyslana w trakcie pracy
    #   albo po przerwaniu (Esc nie odpala Stop) bez skargi zostawia poprzednie zadanie bez oceny.
    # Kazda wiadomosc Jeffa jest nowym zadaniem z wlasna klasyfikacja (przeglad 30.11: wiadomosci
    # w trakcie pracy to czesto nowe polecenia, nie dopiski).
    if last is not None:
        prev = [x for x in tasks_with_outcomes(entries)
                if x.get("sid") == sid and x.get("ts") == last.get("ts") and x.get("zadanie") == last.get("zadanie")]
        complaint = is_complaint(text)
        if prev and not prev[-1]["wynik"] and (complaint or turn_ended):
            res = "poprawki" if complaint else "ok"
            w = {"t": "wynik", "ts": now(), "sid": sid, "zid": last.get("zid"), "wynik": res, "auto": True,
                 "uwaga": ("skarga: " + text.strip().replace("\n", " ")[:120]) if res == "poprawki" else "",
                 "do_zadania": (last.get("zadanie") or "")[:80]}
            append_log(w)
            entries.append(w)
    lvl, kat, szeroko, ultra = classify(text)
    bumped = outcome_bump(kat, entries)
    if bumped:
        lvl = bump(lvl)
    main, helpers, wf = recommend(lvl, kat, szeroko, ultra)
    model = current_model(tp)
    fam = family(model)
    effort = d.get("effort")
    if isinstance(effort, dict):
        effort = effort.get("level") or json.dumps(effort)
    hint = ""
    if lvl == "L" and fam in ("haiku", "sonnet"):
        hint = " | UWAGA: zadanie L na %s - rozwaz /mocno albo nowa rozmowe na Opus/Fable" % fam
    elif lvl == "S" and fam == "fable":
        hint = " | czytanie mozna zlecic czytaczowi (Haiku)"
    tag = "cien" if mode == "cien" else "aktywny"
    line = "ROUTER [%s]: poziom %s (%s) | glowna: %s | workflow/ultracode: %s | teraz: %s%s%s" % (
        tag, lvl, ",".join(kat), main, wf, model or "?",
        (" / " + str(effort)) if effort else "", hint)
    if bumped:
        line += " | podbite po poprawkach: " + ",".join(bumped)

    append_log({"t": "zadanie", "ts": now(), "sid": sid, "zid": new_zid(), "poziom": lvl,
                "kat": kat, "wf": wf, "model": model, "effort": effort, "tryb": mode,
                "zadanie": text.strip().replace("\n", " ")[:160]})

    out = {"systemMessage": line}
    if mode == "aktywny":
        ctx = ("Router modeli (klasyfikacja slow kluczowych, bez modelu): poziom %s, kategorie %s. "
               "Zalecenie: glowna rozmowa %s; pomocnicy: %s; workflow/ultracode: %s. "
               "Projekt, przeglad, zmiany w cudzym kodzie (BK, DTE, ROT, RBM, gra), ekonomia i AI "
               "zostaja na mocnym modelu; tani model tylko czyta i streszcza. Gdy zlecasz agenta, podaj "
               "w odpowiedzi jego nazwe i model, np. [czytacz / Haiku]. Zalecenie jest podpowiedzia: jesli "
               "zadanie okaze sie trudniejsze, podnies poziom i powiedz o tym.") % (lvl, ",".join(kat), main, helpers, wf)
        out["hookSpecificOutput"] = {"hookEventName": "UserPromptSubmit", "additionalContext": ctx}
    emit(out)

# ---------------------------------------------------------------- hook: stop (tokeny)

# Ceny API $/mln tokenow (cennik z 03.11.2026): (fragment id modelu, wejscie, wyjscie, odczyt cache).
# Kolejnosc wazna: dokladniejsze id najpierw. Odczyt cache bez podanej ceny = 0.1 x wejscie (szacunek).
# Zapis cache: 5 min = 1.25 x wejscie, 1 h = 2 x wejscie. Haiku 5.5 > 100K promptu: 0.5 / 2.5.
# Tryb fast (usage.speed == "fast"): x2.
PRICES = [
    ("fable-5-2", 8.0, 40.0, 0.20), ("mythos-5-2", 8.0, 40.0, 0.20),
    ("fable", 10.0, 50.0, 1.00), ("mythos", 10.0, 50.0, 1.00),
    ("opus-5-5", 4.0, 20.0, 0.20), ("opus", 5.0, 25.0, 0.50),
    ("sonnet-5-5", 2.0, 10.0, 0.10), ("sonnet-4", 3.0, 15.0, 0.30), ("sonnet", 2.0, 10.0, 0.20),
    ("haiku-5-5", 0.10, 0.50, 0.01), ("haiku", 1.0, 5.0, 0.10),
]

def msg_usd(model, v, speed):
    m = (model or "").lower()
    p = None
    for key, pin, pout, pread in PRICES:
        if key in m:
            p = (key, pin, pout, pread)
            break
    if not p:
        return 0.0
    key, pin, pout, pread = p
    i, cw5, cw1, cr, out = v
    if key == "haiku-5-5" and (i + cw5 + cw1 + cr) > 100000:
        pin, pout, pread = 0.50, 2.50, 0.05
    c = (i * pin + cw5 * pin * 1.25 + cw1 * pin * 2.0 + cr * pread + out * pout) / 1e6
    return c * (2.0 if speed == "fast" else 1.0)

def line_time(d):
    """Czas linii transkryptu (pole timestamp, ISO UTC) w sekundach; brak/blad = nieskonczonosc (liczymy)."""
    ts = d.get("timestamp")
    if not isinstance(ts, str):
        return float("inf")
    try:
        from datetime import datetime
        return datetime.fromisoformat(ts.replace("Z", "+00:00")).timestamp()
    except Exception:
        return float("inf")

def scan_file(path, st, delta):
    """Czyta tylko nowe bajty pliku. Ten sam message.id moze wystapic w wielu liniach (i w kilku
    plikach rozmowy, np. kopia w transkrypcie forka) - liczymy tylko przyrost ponad najwiekszy
    widziany stan danego id."""
    files = st["files"]
    ids = st["ids"]
    since = st.get("od")
    off = files.get(path, 0)
    try:
        size = os.path.getsize(path)
    except OSError:
        return
    if size < off:
        off = 0
    if size == off:
        return
    with open(path, "rb") as f:
        f.seek(off)
        chunk = f.read()
    end = chunk.rfind(b"\n")
    if end < 0:
        return
    chunk = chunk[:end + 1]
    files[path] = off + len(chunk)
    for raw in chunk.split(b"\n"):
        if b'"usage"' not in raw:
            continue
        try:
            d = json.loads(raw.decode("utf-8", "replace"))
        except Exception:
            continue
        msg = d.get("message") or {}
        u = msg.get("usage")
        mid = msg.get("id")
        if not isinstance(u, dict) or not mid:
            continue
        cc = u.get("cache_creation") or {}
        cw1 = cc.get("ephemeral_1h_input_tokens") or 0
        cw5 = max(0, (u.get("cache_creation_input_tokens") or 0) - cw1)
        v = [u.get("input_tokens") or 0, cw5, cw1, u.get("cache_read_input_tokens") or 0,
             u.get("output_tokens") or 0]
        is_new = mid not in ids
        old = ids.get(mid, [0, 0, 0, 0, 0])
        diff = [max(0, a - b) for a, b in zip(v, old)]
        if not any(diff):
            continue
        ids.pop(mid, None)   # wstaw na koniec: przycinanie zostawia najnowsze
        ids[mid] = [max(a, b) for a, b in zip(v, old)]
        if since and line_time(d) < since:
            continue         # skopiowana historia sprzed startu nowej rozmowy: zapamietane, nieliczone
        model = msg.get("model")
        fam = family(model)
        a = delta.setdefault(fam, {"in": 0, "cw5": 0, "cw1": 0, "cr": 0, "out": 0, "n": 0, "usd": 0.0})
        a["in"] += diff[0]; a["cw5"] += diff[1]; a["cw1"] += diff[2]; a["cr"] += diff[3]; a["out"] += diff[4]
        if is_new:
            a["n"] += 1
        a["usd"] += msg_usd(model, diff, u.get("speed"))

def fmt_k(n):
    return ("%.1fM" % (n / 1e6)) if n >= 1e6 else ("%dk" % round(n / 1000.0))

def cmd_stop():
    mode = get_mode()
    if mode == "wylaczony":
        return
    d = read_stdin_json()
    tp = d.get("transcript_path")
    sid = d.get("session_id") or "?"
    if not tp or not os.path.exists(tp):
        return
    st = load_state(sid)
    if st is None or "files" not in st:
        save_state(sid, baseline(tp))   # brak stanu: punkt startowy, bez liczenia historii
        append_log({"t": "stop", "ts": now(), "sid": sid})
        return
    main_delta, helper_delta = {}, {}
    files = session_files(tp)
    scan_file(tp, st, main_delta)
    for p in files[1:]:
        scan_file(p, st, helper_delta)
    if len(st["ids"]) > 4000:   # zostaw najnowsze (dict trzyma kolejnosc wstawiania)
        st["ids"] = dict(list(st["ids"].items())[-3000:])
    save_state(sid, st)
    if not main_delta and not helper_delta:
        append_log({"t": "stop", "ts": now(), "sid": sid})   # koniec tury bez nowych tokenow (znacznik dla dopiskow)
        return
    cost = sum(c["usd"] for c in main_delta.values()) + sum(c["usd"] for c in helper_delta.values())
    append_log({"t": "tura", "ts": now(), "sid": sid, "glowna": main_delta, "pomocnicy": helper_delta,
                "usd": round(cost, 4)})
    parts = ["%s: wyj %s, nowe %s, cache %s" % (fam, fmt_k(c["out"]), fmt_k(c["in"] + c["cw5"] + c["cw1"]),
             fmt_k(c["cr"])) for fam, c in sorted(main_delta.items())]
    hp = ["%s x%d wyj %s" % (fam, c["n"], fmt_k(c["out"])) for fam, c in sorted(helper_delta.items())]
    line = "ROUTER tura: glowna %s" % ("; ".join(parts) or "-")
    if hp:
        line += " | pomocnicy: " + "; ".join(hp)
    line += " | ~%.2f $ wg cen API" % cost
    emit({"systemMessage": line})

# ---------------------------------------------------------------- wynik / raport / tryb

def cmd_wynik(args):
    if not args or args[0] not in ("ok", "poprawki"):
        print("Uzycie: router.py wynik ok|poprawki [uwaga]")
        return
    last = None
    for e in reversed(read_log()):
        if e.get("t") == "zadanie" and e.get("host", HOST) == HOST:
            last = e
            break
    append_log({"t": "wynik", "ts": now(), "sid": (last or {}).get("sid"), "zid": (last or {}).get("zid"),
                "wynik": args[0], "auto": False, "uwaga": " ".join(args[1:])[:200],
                "do_zadania": (last or {}).get("zadanie", "")[:80]})
    print("Zapisano: %s -> %s" % (args[0], (last or {}).get("zadanie", "(brak zadania)")[:80]))

def cmd_ostatni_wynik():
    """Dla skilla /wynik: ostatni wynik RECZNY (ten wlasnie wpisany) + ostatni automatyczny."""
    shown = set()
    for e in reversed(read_log()):
        if e.get("t") != "wynik" or e.get("host", HOST) != HOST:
            continue
        kind = "auto" if e.get("auto") else "reczny"
        if kind in shown:
            continue
        shown.add(kind)
        print("Ostatni wynik %s (%s): %s -> %s %s" % (kind, e.get("ts"), e.get("wynik"),
              e.get("do_zadania") or "(brak zadania w tej rozmowie)",
              ("| " + e["uwaga"]) if e.get("uwaga") else ""))
        if len(shown) == 2:
            break
    if not shown:
        print("Brak zapisanych wynikow. Uzycie: /wynik ok  albo  /wynik poprawki [uwaga]")

def cmd_raport():
    entries = read_log()
    if not entries:
        print("Dziennik pusty: %s" % (", ".join(log_files()) or write_path()))
        return
    tasks = tasks_with_outcomes(entries)
    hosts = {}
    for x in tasks:
        h = x.get("host") or "wpisy sprzed 30.11 (bez nazwy)"
        hosts[h] = hosts.get(h, 0) + 1
    print("Dzienniki: %s" % "; ".join(log_files()))
    print("Zadan: %d  (komputery: %s)" % (len(tasks), ", ".join("%s %d" % kv for kv in sorted(hosts.items()))))
    print("Wyniki: 'ok' i 'poprawki' lacznie; w nawiasie ile z nich automatycznych (z nastepnej wiadomosci).")
    print()
    print("%-6s %5s %10s %10s %10s %12s" % ("poziom", "zadan", "sr. $", "sr. wyj.", "ok (auto)", "popr. (auto)"))
    for lvl in LEVEL_ORDER:
        ts = [x for x in tasks if x.get("poziom") == lvl]
        if not ts:
            continue
        n = len(ts)
        cnt = lambda w, a=None: sum(1 for x in ts if x["wynik"] == w and (a is None or x["auto"] == a))
        print("%-6s %5d %10.2f %10s %10s %12s" % (lvl, n, sum(x["usd"] for x in ts) / n,
              fmt_k(sum(x["out"] for x in ts) / n), "%d (%d)" % (cnt("ok"), cnt("ok", True)),
              "%d (%d)" % (cnt("poprawki"), cnt("poprawki", True))))
    print()
    print("Poziom x model glownej rozmowy (koszt laczny $):")
    grid = {}
    for x in tasks:
        k = (x.get("poziom"), family(x.get("model")))
        g = grid.setdefault(k, [0, 0.0])
        g[0] += 1; g[1] += x["usd"]
    for (lvl, fam), (n, c) in sorted(grid.items()):
        print("  %s na %-7s %4d zadan  %8.2f $" % (lvl, fam, n, c))
    print()
    kat = {}
    for x in tasks:
        for k in x.get("kat", []):
            s = kat.setdefault(k, [0, 0, 0])
            s[0] += 1
            if x["wynik"] == "ok": s[1] += 1
            if x["wynik"] == "poprawki": s[2] += 1
    print("Kategorie (zadan / ok / poprawki):")
    for k, (n, ok, bad) in sorted(kat.items(), key=lambda kv: -kv[1][0]):
        print("  %-11s %4d %4d %4d" % (k, n, ok, bad))
    print()
    print("Uwaga: $ to szacunek wg cen API, nie zuzycie limitu subskrypcji. Tura liczona przy hooku Stop;")
    print("koncowka odpowiedzi i agenci w tle moga wejsc dopiero do nastepnej tury.")

def cmd_tryb(args):
    if args:
        m = args[0]
        if m not in ("cien", "aktywny", "wylaczony"):
            print("Tryby: cien | aktywny | wylaczony")
            return
        ensure_dir()
        with open(MODE_FILE, "w", encoding="utf-8") as f:
            f.write(m)
    print("Tryb routera: %s" % get_mode())

def cmd_wspolny(args):
    """Wspolny dziennik kilku komputerow (folder synchronizowany, np. OneDrive).
    router.py wspolny <folder>  - ustaw i przenies tam dotychczasowy dziennik lokalny
    router.py wspolny wylacz    - wroc do dziennika lokalnego
    router.py wspolny           - pokaz stan"""
    off_mark = os.path.join(DIR, "wspolny-wylaczony.txt")   # install.py nie wlacza go wtedy z powrotem
    if args and args[0] == "wylacz":
        if os.path.exists(SHARED_CFG):
            os.remove(SHARED_CFG)
        ensure_dir()
        with open(off_mark, "w", encoding="utf-8") as f:
            f.write(now())
        print("Wspolny dziennik wylaczony. Ten komputer pisze do %s" % LOG)
        return
    if args:
        folder = os.path.abspath(os.path.expandvars(os.path.expanduser(" ".join(args))))
        os.makedirs(folder, exist_ok=True)
        ensure_dir()
        # Najpierw odsuniecie lokalnego dziennika (jesli hook innej rozmowy go trzyma - proba kilka razy;
        # gdy sie nie uda, nic nie zmieniamy). Dopiero potem kopia i wlaczenie wspolnego folderu.
        keep = None
        if os.path.exists(LOG) and os.path.getsize(LOG) > 0:
            keep = os.path.join(DIR, "dziennik-przeniesiony-%s.jsonl" % time.strftime("%Y%m%d-%H%M%S"))
            for i in range(50):
                try:
                    os.replace(LOG, keep)
                    break
                except OSError:
                    if i == 49:
                        print("BLAD: dziennik %s jest zajety, sprobuj ponownie (nic nie zmieniono)" % LOG)
                        sys.exit(1)
                    time.sleep(0.1)
        with open(SHARED_CFG, "w", encoding="utf-8") as f:
            f.write(folder)
        if os.path.exists(off_mark):
            os.remove(off_mark)
        if keep:
            with open(keep, "rb") as src:
                data = src.read()
            if not data.endswith(b"\n"):
                data += b"\n"
            with open(write_path(), "ab") as dst:
                dst.write(data)
            print("Przeniesiono %d bajtow dziennika do %s (kopia: %s)" % (len(data), write_path(), keep))
    sd = shared_dir()
    if sd:
        print("Wspolny dziennik: %s" % sd)
        print("Ten komputer (%s) pisze do: %s" % (HOST, write_path()))
        print("Czytane pliki: %s" % "; ".join(log_files()))
    elif os.path.exists(SHARED_CFG):
        print("Wspolny folder ustawiony, ale niedostepny - zapis lokalny: %s" % LOG)
    else:
        print("Dziennik lokalny: %s  (wspolny: router.py wspolny <folder>)" % LOG)

def cmd_test(args):
    text = " ".join(args)
    lvl, kat, szeroko, ultra = classify(text)
    main, helpers, wf = recommend(lvl, kat, szeroko, ultra)
    print("zadanie : %s" % text)
    print("poziom  : %s  (%s)" % (lvl, ",".join(kat)))
    print("glowna  : %s" % main)
    print("pomocnicy: %s" % helpers)
    print("workflow/ultracode: %s" % wf)

def main():
    args = sys.argv[1:]
    cmd = args[0] if args else ""
    try:
        if cmd == "prompt":
            cmd_prompt()
        elif cmd == "stop":
            cmd_stop()
        elif cmd == "wynik":
            cmd_wynik(args[1:])
        elif cmd == "ostatni-wynik":
            cmd_ostatni_wynik()
        elif cmd == "raport":
            cmd_raport()
        elif cmd == "tryb":
            cmd_tryb(args[1:])
        elif cmd == "wspolny":
            cmd_wspolny(args[1:])
        elif cmd == "test":
            cmd_test(args[1:])
        else:
            print(__doc__)
    except Exception:
        note_error(cmd)
        if cmd not in ("prompt", "stop"):
            raise
    sys.exit(0)

if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        try:
            sys.stdout.reconfigure(encoding="utf-8")
        except Exception:
            pass
    main()
