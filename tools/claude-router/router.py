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
LOG = os.path.join(DIR, "dziennik.jsonl")
MODE_FILE = os.path.join(DIR, "tryb.txt")
STATE_DIR = os.path.join(DIR, "stan")
ERR_LOG = os.path.join(DIR, "bledy.log")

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

def outcome_bump(kat):
    """Kategoria z >=2 'poprawki' w ostatnich 5 wynikach tej kategorii -> poziom w gore.
    Wynik laczony z ostatnim zadaniem TEJ SAMEJ rozmowy (sid)."""
    try:
        entries = read_log()
    except Exception:
        return []
    per = {}
    last_task = {}
    for e in entries:
        if e.get("t") == "zadanie":
            last_task[e.get("sid")] = e
        elif e.get("t") == "wynik":
            task = last_task.get(e.get("sid"))
            if task:
                for k in task.get("kat", []):
                    per.setdefault(k, []).append(e.get("wynik"))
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

def append_log(entry):
    """Dopisanie pod blokada pliku: rownolegle hooki kilku rozmow nie gubia linii."""
    ensure_dir()
    data = (json.dumps(entry, ensure_ascii=False) + "\n").encode("utf-8")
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
        with open(LOG, "ab") as f:
            f.write(data)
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
    if not os.path.exists(LOG):
        return []
    out = []
    with open(LOG, encoding="utf-8", errors="replace") as f:
        for line in f:
            line = line.strip()
            if line:
                try:
                    out.append(json.loads(line))
                except Exception:
                    pass
    return out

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
    if tp and os.path.exists(tp) and load_state(sid) is None:
        save_state(sid, baseline(tp))
    low = fold(text.strip())
    # Powiadomienia automatyczne (<task-notification>, <side-sessions-event>, <cross-session-message> ...)
    # tez przechodza przez ten hook. To nie nowe zadanie Jeffa: bez wpisu, ich tokeny ida do biezacego zadania.
    if re.match(r"<[a-z][a-z0-9_-]*[\s>]", low):
        return
    if low.startswith(META_PREFIX):
        if low.startswith("/wynik"):
            parts = text.strip().split(None, 2)
            res = parts[1].lower() if len(parts) > 1 else ""
            if res in ("ok", "poprawki"):
                last = None
                for e in reversed(read_log()):
                    if e.get("t") == "zadanie" and e.get("sid") == sid:
                        last = e
                        break
                append_log({"t": "wynik", "ts": now(), "sid": sid, "wynik": res,
                            "uwaga": (parts[2] if len(parts) > 2 else "")[:200],
                            "do_zadania": (last or {}).get("zadanie", "")[:80]})
        append_log({"t": "meta", "ts": now(), "sid": sid})   # zamyka zadanie: tura polecenia nie jest mu liczona
        return
    lvl, kat, szeroko, ultra = classify(text)
    bumped = outcome_bump(kat)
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

    append_log({"t": "zadanie", "ts": now(), "sid": sid, "poziom": lvl,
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

def scan_file(path, st, delta):
    """Czyta tylko nowe bajty pliku. Ten sam message.id moze wystapic w wielu liniach (i w kilku
    plikach rozmowy, np. kopia w transkrypcie forka) - liczymy tylko przyrost ponad najwiekszy
    widziany stan danego id."""
    files = st["files"]
    ids = st["ids"]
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
        if e.get("t") == "zadanie":
            last = e
            break
    append_log({"t": "wynik", "ts": now(), "sid": (last or {}).get("sid"), "wynik": args[0],
                "uwaga": " ".join(args[1:])[:200],
                "do_zadania": (last or {}).get("zadanie", "")[:80]})
    print("Zapisano: %s -> %s" % (args[0], (last or {}).get("zadanie", "(brak zadania)")[:80]))

def cmd_ostatni_wynik():
    for e in reversed(read_log()):
        if e.get("t") == "wynik":
            print("Ostatni wynik (%s): %s -> %s %s" % (e.get("ts"), e.get("wynik"),
                  e.get("do_zadania") or "(brak zadania w tej rozmowie)",
                  ("| " + e["uwaga"]) if e.get("uwaga") else ""))
            return
    print("Brak zapisanych wynikow. Uzycie: /wynik ok  albo  /wynik poprawki [uwaga]")

def cmd_raport():
    entries = read_log()
    if not entries:
        print("Dziennik pusty: %s" % LOG)
        return
    tasks = []
    open_by_sid = {}    # zadanie, ktoremu liczymy tury (zamyka je polecenie /wynik, /router)
    last_by_sid = {}    # ostatnie zadanie rozmowy (do niego idzie wynik)
    for e in entries:
        t = e.get("t")
        sid = e.get("sid")
        if t == "zadanie":
            e = dict(e, usd=0.0, out=0, wynik=None)
            tasks.append(e)
            open_by_sid[sid] = e
            last_by_sid[sid] = e
        elif t == "meta":
            open_by_sid[sid] = None
        elif t == "tura":
            task = open_by_sid.get(sid)
            if task:
                task["usd"] += e.get("usd") or 0
                for part in ("glowna", "pomocnicy"):
                    for c in (e.get(part) or {}).values():
                        task["out"] += c.get("out", 0)
        elif t == "wynik":
            task = last_by_sid.get(sid)
            if task:
                task["wynik"] = e.get("wynik")
    print("Dziennik: %s  (zadan: %d)" % (LOG, len(tasks)))
    print()
    print("%-6s %5s %10s %10s %6s %9s" % ("poziom", "zadan", "sr. $", "sr. wyj.", "ok", "poprawki"))
    for lvl in LEVEL_ORDER:
        ts = [x for x in tasks if x.get("poziom") == lvl]
        if not ts:
            continue
        n = len(ts)
        print("%-6s %5d %10.2f %10s %6d %9d" % (lvl, n, sum(x["usd"] for x in ts) / n,
              fmt_k(sum(x["out"] for x in ts) / n), sum(1 for x in ts if x["wynik"] == "ok"),
              sum(1 for x in ts if x["wynik"] == "poprawki")))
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
