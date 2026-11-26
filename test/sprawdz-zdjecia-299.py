# -*- coding: utf-8 -*-
"""
299 - sprawdzenie zdjec autotestu "kazdy widok" wzgledem spisu test/zdjecia-299.txt.

Uzycie (Python 3, uruchamiac z -I):
  python -I test/sprawdz-zdjecia-299.py [--bieg A|B|C|all] [--od "2026-11-26 14:00"] [--dir FOLDER] [--log LOG [LOG ...]] [--spis PLIK]
                                        [--bez-duplikatow]

  --bieg  ktore wpisy spisu sprawdzac (A kampania, B misja, C dawny lancuch, all - wszystkie; wpis "AB" nalezy do A i B). Domyslnie all.
  --od    zdjecia zrobione od tej chwili (czas pliku); domyslnie czas z nazwy NAJWCZESNIEJSZEGO logu Armoury (Armoury-RRRR-MM-DD_GG-MM-SS.log),
          a bez logu - ostatnie 3 godziny.
  --dir   folder zdjec; domyslnie Dokumenty\\Mount and Blade II Bannerlord\\CrashScribe\\zdjecia\\raport618.
  --log   log(i) Armoury biegow (linie "zdjecia 299: POMINIETE <nazwa>: powod"); 299r2: kilka naraz (spacja albo przecinek), np. biegi A, B i C
          jednej serii - wynik laczny (OK z ktoregokolwiek biegu; przy kazdym wpisie litera biegu A/B/C). Litera z tresci logu (B - zdjecia misji,
          C - dawny lancuch 624, A - widoki kampanii) albo wprost: --log A=plik B=plik. Zdjecie nalezy do ostatniego logu, ktory zaczal sie
          przed nim (zapas 2 min); po czasie pliku OSTATNIEGO logu + 2 min zdjecia nie sa liczone (pozniejsze biegi).
          Domyslnie najnowszy Modules\\Armoury\\Armoury-*.log w folderze gry (tylko odczyt).
  --bez-duplikatow  bez porownania obrazow (299r2: domyslnie porownanie - zdjecie prawie takie samo jak poprzednie w tym biegu = duplikat
          "widok nie zmienil ekranu", -off prawie takie samo jak widok = warstwa nie zgaszona; czyta ok. 72 wiersze z kazdego BMP, kilka sekund).

Wypisuje: dla kazdego wpisu OK / BRAK / POMINIETE (powod z logu), osobno brakujace "-off", duplikaty, zdjecia spoza spisu (zgrupowane) i podsumowanie.
Kod wyjscia: 0 - brak BRAKOW we wpisach bez warunku ("-"), 1 - sa braki, 2 - blad wejscia (brak spisu / folderu / logu).
Nic nie zmienia - tylko czyta.
"""
import argparse
import datetime as dt
import glob
import io
import os
import re
import struct
import sys

GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord"
SHOT_RE = re.compile(r"^raport618-(.+)-(\d{6})\.png$", re.IGNORECASE)
SKIP_RE = re.compile(r"zdjecia 299: POMINIETE (\S+): (.*?)\.?\s*$")
# recenzja 299: dawny lancuch 624 (bieg C) pisze POMINIETE innymi slowami - nazwa zdjecia z linii
SKIP624_EXTRA_RE = re.compile(r"(?:kuznia|ekran (\S+)) \(624\): zdjecie -(\S+) POMINIETE \((.*)\)\.?\s*$")
SKIP624_SCREEN_RE = re.compile(r"zdjecia ekranu (\S+) \(624\) POMINIETE \((.*)\)\.?\s*$")
SKIP624_ROD_RE = re.compile(r"ekran rod \(624\): (Select\w+) bez skutku (.*?)\s*-\s*zdjecie pominiete")
ROD624 = {"SelectCourt": "dwor", "SelectDemesne": "domena"}
LOGNAME_RE = re.compile(r"Armoury-(\d{4})-(\d{2})-(\d{2})_(\d{2})-(\d{2})-(\d{2})\.log$", re.IGNORECASE)
# 299r2: przedrostki zdjec dawnego lancucha i dodatkow (spoza spisu) - zgrupowane w podsumowaniu zamiast dlugiej listy
EXTRA_GROUPS = ("ekran624-", "karta5-", "karta619-", "karta622-", "dymek6", "dziennik623", "gora623", "pasek623", "menu624", "rachunek", "okazja-")

# porownanie obrazow (299r2)
DUP_COLS, DUP_ROWS = 128, 72
DUP_LEVEL = 10            # roznica jasnosci punktu (0-255), od ktorej punkt "zmieniony"
DUP_FRAC = 0.004          # mniej zmienionych punktow niz 0,4% = prawie to samo zdjecie


def docs_dir():
    up = os.environ.get("USERPROFILE") or os.path.expanduser("~")
    for d in (os.path.join(up, "Documents"), os.path.join(up, "OneDrive", "Documents")):
        if os.path.isdir(os.path.join(d, "Mount and Blade II Bannerlord")):
            return d
    return os.path.join(up, "Documents")


def read_spis(path):
    rows = []
    with io.open(path, encoding="utf-8") as f:
        for ln in f:
            ln = ln.rstrip("\r\n")
            if not ln.strip() or ln.lstrip().startswith("#"):
                continue
            c = ln.split("\t")
            while len(c) < 5:
                c.append("")
            rows.append({"name": c[0].strip(), "view": c[1].strip(), "run": c[2].strip().upper(), "off": c[3].strip().lower() == "tak", "cond": c[4].strip() or "-"})
    return rows


def newest_log():
    pat = os.path.join(GAME, "Modules", "Armoury", "Armoury-*.log")
    files = glob.glob(pat)
    return max(files, key=os.path.getmtime) if files else None


def log_start(path):
    m = LOGNAME_RE.search(os.path.basename(path or ""))
    if not m:
        return None
    y, mo, d, h, mi, s = (int(x) for x in m.groups())
    return dt.datetime(y, mo, d, h, mi, s)


def read_skips(path, skips, tag):
    """Linie POMINIETE z jednego logu do wspolnego slownika nazwa -> (powod, znacznik biegu); pierwszy powod zostaje."""
    if not path or not os.path.isfile(path):
        return
    def put(k, v):
        if k not in skips:
            skips[k] = (v, tag)
    with io.open(path, encoding="utf-8", errors="replace") as f:
        for ln in f:
            m = SKIP_RE.search(ln)
            if m:
                put(m.group(1), m.group(2))
                continue
            m = SKIP624_EXTRA_RE.search(ln)
            if m:
                scr = m.group(1) or "kuznia"
                put("ekran624-" + scr + "-" + m.group(2), m.group(3))
                continue
            m = SKIP624_SCREEN_RE.search(ln)
            if m:
                put("ekran624-" + m.group(1), m.group(2))
                put("ekran624-" + m.group(1) + "-*", m.group(2))   # caly ekran pominiety - takze jego dodatkowe zdjecia
                continue
            m = SKIP624_ROD_RE.search(ln)
            if m and m.group(1) in ROD624:
                put("ekran624-rod-" + ROD624[m.group(1)], m.group(2) or "bez skutku")


def log_letter(path):
    """299r2 recenzja (6): litera biegu z tresci logu - B (zdjecia misji), C (dawny lancuch 624), A (widoki kampanii); None - nie wiadomo."""
    sc = {"A": 0, "B": 0, "C": 0}
    try:
        with io.open(path, encoding="utf-8", errors="replace") as f:
            for ln in f:
                if "zdjecie misja-" in ln or "zdjecie bitwa-" in ln or "zdjecie turniej-" in ln or "zdjecie scena-" in ln:
                    sc["B"] += 1
                elif "ekran624-" in ln:
                    sc["C"] += 1
                elif "zdjecia 299: zdjecie " in ln or "widoki kampanii gotowe" in ln:
                    sc["A"] += 1
    except OSError:
        return None
    best = max(sc, key=lambda k: sc[k])
    return best if sc[best] > 0 else None


def split_logs(vals):
    out = []
    for v in vals or []:
        for x in v.split(","):
            x = x.strip()
            if x:
                out.append(x)
    return out


def thumb(path):
    """Szkic jasnosci DUP_COLS x DUP_ROWS z BMP 24-bit (silnik zapisuje BMP mimo .png). None - inny format albo blad."""
    try:
        with open(path, "rb") as f:
            hdr = f.read(54)
            if len(hdr) < 54 or hdr[:2] != b"BM":
                return None
            off = struct.unpack_from("<I", hdr, 10)[0]
            w, h = struct.unpack_from("<ii", hdr, 18)
            bpp = struct.unpack_from("<H", hdr, 28)[0]
            if bpp not in (24, 32) or w <= 0 or h == 0:
                return None
            bp = bpp // 8
            hh = abs(h)
            stride = (w * bp + 3) & ~3
            out = []
            for r in range(DUP_ROWS):
                y = int((r + 0.5) * hh / DUP_ROWS)
                fy = (hh - 1 - y) if h > 0 else y   # BMP z dodatnia wysokoscia - wiersze od dolu
                f.seek(off + fy * stride)
                row = f.read(stride)
                if len(row) < w * bp:
                    return None
                for c in range(DUP_COLS):
                    x = int((c + 0.5) * w / DUP_COLS) * bp
                    b, g, rr = row[x], row[x + 1], row[x + 2]
                    out.append((rr * 30 + g * 59 + b * 11) // 100)
            return out
    except (OSError, struct.error):
        return None


def changed_frac(a, b):
    if a is None or b is None or len(a) != len(b):
        return None
    n = sum(1 for x, y in zip(a, b) if abs(x - y) >= DUP_LEVEL)
    return n / float(len(a))


def main():
    ap = argparse.ArgumentParser(description="Sprawdzenie zdjec 299 wzgledem spisu.")
    here = os.path.dirname(os.path.abspath(__file__))
    ap.add_argument("--spis", default=os.path.join(here, "zdjecia-299.txt"))
    ap.add_argument("--bieg", default="all")
    ap.add_argument("--od", default=None)
    ap.add_argument("--dir", default=os.path.join(docs_dir(), "Mount and Blade II Bannerlord", "CrashScribe", "zdjecia", "raport618"))
    ap.add_argument("--log", nargs="+", default=None)
    ap.add_argument("--bez-duplikatow", dest="nodup", action="store_true")
    a = ap.parse_args()

    if not os.path.isfile(a.spis):
        print("BLAD: brak spisu " + a.spis)
        return 2
    if not os.path.isdir(a.dir):
        print("BLAD: brak folderu zdjec " + a.dir)
        return 2
    rows = read_spis(a.spis)
    bieg = a.bieg.upper()
    if bieg != "ALL":
        rows = [r for r in rows if bieg in r["run"]]

    logs = split_logs(a.log)
    if not logs:
        nl = newest_log()
        logs = [nl] if nl else []
    # 299r2 recenzja (6): litery biegow A/B/C (wprost "A=plik" albo z tresci logu), nie numery
    given = {}
    for i, lp in enumerate(logs):
        if len(lp) > 2 and lp[1] == "=" and lp[0].upper() in "ABCDEFGH":
            given[i] = lp[0].upper()
    logs = [lp[2:] if i in given else lp for i, lp in enumerate(logs)]
    for lp in logs:
        if not os.path.isfile(lp):
            print("BLAD: brak logu " + lp)
            return 2
    order = sorted(range(len(logs)), key=lambda i: log_start(logs[i]) or dt.datetime.fromtimestamp(os.path.getmtime(logs[i])))
    logs = [logs[i] for i in order]
    given = {order.index(i): v for i, v in given.items()}
    tags = []
    for i, lp in enumerate(logs):
        tg = given.get(i) or log_letter(lp)
        if not tg or tg in tags:
            tg = next(c for c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ" if c not in tags and c not in given.values())
        tags.append(tg)
    # kolejnosc czasu (z nazwy logu, inaczej czas pliku)
    starts = [log_start(p) or dt.datetime.fromtimestamp(os.path.getmtime(p)) for p in logs]

    since = None
    if a.od:
        try:
            since = dt.datetime.strptime(a.od, "%Y-%m-%d %H:%M")
        except ValueError:
            print("BLAD: --od w formacie \"RRRR-MM-DD GG:MM\"")
            return 2
    if since is None:
        since = (min(starts) - dt.timedelta(minutes=2)) if starts else (dt.datetime.now() - dt.timedelta(hours=3))
    skips = {}
    for lp, tg in zip(logs, tags):
        read_skips(lp, skips, tg)

    # 299r2 recenzja (6): gorna granica - czas pliku ostatniego logu + 2 min (zdjecia pozniejszych biegow nie trafiaja do ostatniego logu)
    until = (dt.datetime.fromtimestamp(os.path.getmtime(logs[-1])) + dt.timedelta(minutes=2)) if logs else None

    def run_of(t):
        """Znacznik biegu zdjecia: ostatni log, ktory zaczal sie przed zdjeciem (zapas 2 min - log powstaje chwile po starcie gry)."""
        tg = "?"
        for st, x in zip(starts, tags):
            if t >= st - dt.timedelta(minutes=2):
                tg = x
        return tg

    shots = {}
    allshots = []
    for fn in os.listdir(a.dir):
        m = SHOT_RE.match(fn)
        if not m:
            continue
        p = os.path.join(a.dir, fn)
        t = dt.datetime.fromtimestamp(os.path.getmtime(p))
        if t < since or (until is not None and not a.od and t > until):
            continue
        size = os.path.getsize(p)
        rec = (t, size, fn, run_of(t), m.group(1))
        shots.setdefault(m.group(1), []).append(rec)
        allshots.append(rec)

    print("Zdjecia 299: folder " + a.dir)
    print("  od " + since.strftime("%Y-%m-%d %H:%M:%S") + (" do " + until.strftime("%H:%M:%S") if until is not None and not a.od else "") + ", bieg " + bieg + ", wpisow " + str(len(rows)) + ", zdjec w oknie czasu " + str(len(allshots)))
    if logs:
        for lp, tg, st in zip(logs, tags, starts):
            print("  log " + tg + ": " + lp + " (start " + st.strftime("%H:%M:%S") + ", zdjec " + str(sum(1 for x in allshots if x[3] == tg)) + ")")
    else:
        print("  log BRAK")
    ok = brak = pom = brak_cond = 0
    off_missing = []
    empty = []
    print("")
    print("%-34s %-11s %s" % ("NAZWA", "STAN", "WIDOK / POWOD"))
    for r in rows:
        n = r["name"]
        if n in shots:
            ok += 1
            st = "OK"
            runs = sorted(set(x[3] for x in shots[n]))
            info = r["view"] + " (" + str(len(shots[n])) + " zdj., log " + "+".join(runs) + ")"
            for (_, size, fn, _, _) in shots[n]:
                if size < 100000:
                    empty.append(fn + " (" + str(size) + " B)")
        elif n in skips or (n.startswith("ekran624-") and n.count("-") >= 2 and (n.rsplit("-", 1)[0] + "-*") in skips):
            pom += 1
            st = "POMINIETE"
            if n in skips:
                info = skips[n][0] + " [log " + skips[n][1] + "]"
            else:
                v = skips[n.rsplit("-", 1)[0] + "-*"]
                info = "caly ekran: " + v[0] + " [log " + v[1] + "]"
        else:
            if r["cond"] == "-":
                brak += 1
                st = "BRAK"
            else:
                brak_cond += 1
                st = "BRAK(war.)"
            info = r["view"] + ("" if r["cond"] == "-" else " | warunek: " + r["cond"])
        print("%-34s %-11s %s" % (n, st, info))
        if r["off"] and n in shots and (n + "-off") not in shots:
            off_missing.append(n + "-off" + (" (" + skips[n + "-off"][0] + ")" if (n + "-off") in skips else ""))
        # recenzja 299: rozmiar takze dla zdjec -off (dysk C zeruje pliki)
        if r["off"] and (n + "-off") in shots:
            for (_, size, fn, _, _) in shots[n + "-off"]:
                if size < 100000:
                    empty.append(fn + " (" + str(size) + " B)")

    known = set(r["name"] for r in rows) | set(r["name"] + "-off" for r in rows)
    extra = sorted(k for k in shots if k not in known and bieg == "ALL")
    print("")
    if off_missing:
        print("Brak zdjec -off (" + str(len(off_missing)) + "; bez klucza GlobalSkin299 albo przy slowie bezoff to normalne):")
        for x in off_missing:
            print("  " + x)
    if empty:
        print("Podejrzanie male pliki (dysk C zeruje? sprawdzic):")
        for x in empty:
            print("  " + x)

    # 299r2: duplikaty - zdjecie prawie takie samo jak poprzednie w tym samym biegu (widok nie zmienil ekranu: brak zakladki, dymka,
    # dziennika itd.) i -off prawie takie samo jak widok (warstwa nie zgaszona albo widok bez skorki B)
    dups = []
    same_off = []
    if not a.nodup and allshots:
        cache = {}

        def th(rec):
            if rec[2] not in cache:
                cache[rec[2]] = thumb(os.path.join(a.dir, rec[2]))
            return cache[rec[2]]
        by_run = {}
        for rec in allshots:
            by_run.setdefault(rec[3], []).append(rec)
        for tg, lst in sorted(by_run.items()):
            lst.sort(key=lambda x: (x[0], x[2]))
            prev = None
            seen = {}   # grupa widoku (dwa pierwsze czlony nazwy, np. bk-krolestwo) -> wczesniejsze zdjecia tej grupy w biegu
            for rec in lst:
                if rec[4].endswith("-off"):
                    continue   # pary -off porownywane osobno
                grp = "-".join(rec[4].split("-")[:2])
                cands = ([prev] if prev is not None else []) + [x for x in seen.get(grp, []) if x is not prev]
                for c in cands:
                    if c[4] == rec[4]:
                        continue   # to samo zdjecie zrobione drugi raz (kolejna misja) - nie duplikat widoku
                    fr = changed_frac(th(c), th(rec))
                    if fr is not None and fr < DUP_FRAC:
                        dups.append((tg, rec[4], c[4], fr))
                        break
                seen.setdefault(grp, []).append(rec)
                prev = rec
        for name, lst in sorted(shots.items()):
            if not name.endswith("-off") or name[:-4] not in shots:
                continue
            on = sorted(shots[name[:-4]], key=lambda x: x[0])[-1]
            off = sorted(lst, key=lambda x: x[0])[-1]
            fr = changed_frac(th(on), th(off))
            if fr is not None and fr < DUP_FRAC:
                same_off.append((name[:-4], fr))
        if dups:
            print("Zdjecia prawie takie same jak poprzednie w biegu (" + str(len(dups)) + "; widok nie zmienil ekranu - sprawdzic, czy jest na zdjeciu):")
            for tg, n, p, fr in dups:
                print("  [log %s] %s = %s (zmienione punkty %.2f%%)" % (tg, n, p, fr * 100.0))
        if same_off:
            print("Pary z -off prawie takie same (" + str(len(same_off)) + "; warstwa globalna nie zgaszona albo widok bez skorki B):")
            for n, fr in same_off:
                print("  %s / %s-off (zmienione punkty %.2f%%)" % (n, n, fr * 100.0))

    if extra:
        groups = {}
        rest = []
        for k in extra:
            g = next((p for p in EXTRA_GROUPS if k.startswith(p)), None)
            if g:
                groups.setdefault(g, []).append(k)
            else:
                rest.append(k)
        print("Zdjecia spoza spisu (" + str(len(extra)) + ", dawny lancuch i dodatki widokow): " +
              ", ".join(g + "* " + str(len(v)) for g, v in sorted(groups.items())) + (" | inne: " + ", ".join(rest[:40]) + (" ..." if len(rest) > 40 else "") if rest else ""))
    other_skips = sorted(k for k in skips if k not in known and not k.endswith("-*"))
    if other_skips:
        print("Inne linie POMINIETE z logu (" + str(len(other_skips)) + "):")
        for k in other_skips[:80]:
            print("  " + k + ": " + skips[k][0] + " [log " + skips[k][1] + "]")
    # 299r1: przebieg etapu widokow kampanii (czas, wstrzymanie CrashScribe, limit) i lista widokow pomijanych po zawieszeniu
    for lp, tg in zip(logs, tags):
        notes = read_stage_notes(lp)
        if notes:
            print("Etap widokow (log " + tg + "):")
            for x in notes:
                print("  " + x)
    # 299r1 recenzja (12): oba warianty limitu ("limit N s etapu widokow", "limit N s (misja w toku)"); kolejnosc jak w logu (pierwszy pominiety)
    limit_skips = [k for k, v in skips.items() if LIMIT_RE.match(v[0])]
    if limit_skips:
        print("UWAGA: etap widokow NIE zmiescil sie w budzecie - " + str(len(limit_skips)) + " widokow pominietych limitem (od " + limit_skips[0] + ").")
    hang_file = os.path.join(os.path.dirname(os.path.dirname(a.dir)), HANG_SKIP_FILE)
    if os.path.isfile(hang_file):
        with io.open(hang_file, encoding="utf-8", errors="replace") as f:
            hl = [x.rstrip("\r\n") for x in f if x.strip() and not x.lstrip().startswith("#")]
        if hl:
            print("Widoki pomijane po zawieszeniu (" + hang_file + "; usunac linie, by znow probowac):")
            for x in hl:
                c = x.split("\t")
                print("  " + c[0] + ": " + (c[1] if len(c) > 1 else "") + (" (wpis " + c[2] + ", wazny 24 h)" if len(c) > 2 else " (bez daty - na stale)"))
    print("")
    print("PODSUMOWANIE: OK " + str(ok) + ", POMINIETE " + str(pom) + ", BRAK " + str(brak) + ", BRAK z warunkiem " + str(brak_cond) + ", brak -off " + str(len(off_missing)) +
          (", duplikaty " + str(len(dups)) + ", -off bez zmian " + str(len(same_off)) if not a.nodup else "") + ".")
    return 1 if brak > 0 else 0


HANG_SKIP_FILE = "armoury-zdjecia299-pomijane.txt"
LIMIT_RE = re.compile(r"limit \d+ s( etapu widokow| \(misja w toku\))")
STAGE_RE = re.compile(r"zdjecia 299: (budzet etapu widokow.*|widoki kampanii gotowe.*|autotest CrashScribe (?:WSTRZYMANY|wznowiony).*|ZAWIESZENIE w poprzednim biegu.*|poprzedni bieg skonczyl sie w trakcie.*|widoki pomijane po zawieszeniu.*)$")


def read_stage_notes(path):
    out = []
    if not path or not os.path.isfile(path):
        return out
    with io.open(path, encoding="utf-8", errors="replace") as f:
        for ln in f:
            m = STAGE_RE.search(ln.rstrip("\r\n"))
            if m:
                out.append(ln[:10].strip() + " " + m.group(1))
    return out


if __name__ == "__main__":
    sys.exit(main())
