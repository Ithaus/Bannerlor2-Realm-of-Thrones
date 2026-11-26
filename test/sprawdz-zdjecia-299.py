# -*- coding: utf-8 -*-
"""
299 - sprawdzenie zdjec autotestu "kazdy widok" wzgledem spisu test/zdjecia-299.txt.

Uzycie (Python 3, uruchamiac z -I):
  python -I test/sprawdz-zdjecia-299.py [--bieg A|B|C|all] [--od "2026-11-26 14:00"] [--dir FOLDER] [--log PLIK_LOGU_ARMOURY] [--spis PLIK]

  --bieg  ktore wpisy spisu sprawdzac (A kampania, B misja, C dawny lancuch, all - wszystkie; wpis "AB" nalezy do A i B). Domyslnie all.
  --od    zdjecia zrobione od tej chwili (czas pliku); domyslnie czas z nazwy logu Armoury (Armoury-RRRR-MM-DD_GG-MM-SS.log), a bez logu - ostatnie 3 godziny.
  --dir   folder zdjec; domyslnie Dokumenty\\Mount and Blade II Bannerlord\\CrashScribe\\zdjecia\\raport618.
  --log   log Armoury biegu (linie "zdjecia 299: POMINIETE <nazwa>: powod"); domyslnie najnowszy Modules\\Armoury\\Armoury-*.log w folderze gry (tylko odczyt).

Wypisuje: dla kazdego wpisu OK / BRAK / POMINIETE (powod z logu), osobno brakujace "-off", zdjecia spoza spisu (dodatkowe) i podsumowanie.
Kod wyjscia: 0 - brak BRAKOW we wpisach bez warunku ("-"), 1 - sa braki, 2 - blad wejscia (brak spisu / folderu).
Nic nie zmienia - tylko czyta.
"""
import argparse
import datetime as dt
import glob
import io
import os
import re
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


def read_skips(path):
    skips = {}
    if not path or not os.path.isfile(path):
        return skips
    with io.open(path, encoding="utf-8", errors="replace") as f:
        for ln in f:
            m = SKIP_RE.search(ln)
            if m:
                skips.setdefault(m.group(1), m.group(2))
                continue
            m = SKIP624_EXTRA_RE.search(ln)
            if m:
                scr = m.group(1) or "kuznia"
                skips.setdefault("ekran624-" + scr + "-" + m.group(2), m.group(3))
                continue
            m = SKIP624_SCREEN_RE.search(ln)
            if m:
                skips.setdefault("ekran624-" + m.group(1), m.group(2))
                skips.setdefault("ekran624-" + m.group(1) + "-*", m.group(2))   # caly ekran pominiety - takze jego dodatkowe zdjecia
                continue
            m = SKIP624_ROD_RE.search(ln)
            if m and m.group(1) in ROD624:
                skips.setdefault("ekran624-rod-" + ROD624[m.group(1)], m.group(2) or "bez skutku")
    return skips


def main():
    ap = argparse.ArgumentParser(description="Sprawdzenie zdjec 299 wzgledem spisu.")
    here = os.path.dirname(os.path.abspath(__file__))
    ap.add_argument("--spis", default=os.path.join(here, "zdjecia-299.txt"))
    ap.add_argument("--bieg", default="all")
    ap.add_argument("--od", default=None)
    ap.add_argument("--dir", default=os.path.join(docs_dir(), "Mount and Blade II Bannerlord", "CrashScribe", "zdjecia", "raport618"))
    ap.add_argument("--log", default=None)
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

    logp = a.log or newest_log()
    since = None
    if a.od:
        try:
            since = dt.datetime.strptime(a.od, "%Y-%m-%d %H:%M")
        except ValueError:
            print("BLAD: --od w formacie \"RRRR-MM-DD GG:MM\"")
            return 2
    if since is None:
        since = log_start(logp) or (dt.datetime.now() - dt.timedelta(hours=3))
    skips = read_skips(logp)

    shots = {}
    for fn in os.listdir(a.dir):
        m = SHOT_RE.match(fn)
        if not m:
            continue
        p = os.path.join(a.dir, fn)
        t = dt.datetime.fromtimestamp(os.path.getmtime(p))
        if t < since:
            continue
        size = os.path.getsize(p)
        shots.setdefault(m.group(1), []).append((t, size, fn))

    print("Zdjecia 299: folder " + a.dir)
    print("  od " + since.strftime("%Y-%m-%d %H:%M:%S") + ", log " + (logp or "BRAK") + ", bieg " + bieg + ", wpisow " + str(len(rows)) + ", zdjec w oknie czasu " + str(sum(len(v) for v in shots.values())))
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
            info = r["view"] + " (" + str(len(shots[n])) + " zdj.)"
            for (_, size, fn) in shots[n]:
                if size < 100000:
                    empty.append(fn + " (" + str(size) + " B)")
        elif n in skips or (n.startswith("ekran624-") and n.count("-") >= 2 and (n.rsplit("-", 1)[0] + "-*") in skips):
            pom += 1
            st = "POMINIETE"
            info = skips[n] if n in skips else "caly ekran: " + skips[n.rsplit("-", 1)[0] + "-*"]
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
            off_missing.append(n + "-off" + (" (" + skips[n + "-off"] + ")" if (n + "-off") in skips else ""))
        # recenzja 299: rozmiar takze dla zdjec -off (dysk C zeruje pliki)
        if r["off"] and (n + "-off") in shots:
            for (_, size, fn) in shots[n + "-off"]:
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
    if extra:
        print("Zdjecia spoza spisu (" + str(len(extra)) + ", np. dawny lancuch, dodatkowe kroki misji): " + ", ".join(extra[:60]) + (" ..." if len(extra) > 60 else ""))
    other_skips = sorted(k for k in skips if k not in known and not k.endswith("-*"))
    if other_skips:
        print("Inne linie POMINIETE z logu (" + str(len(other_skips)) + "):")
        for k in other_skips[:80]:
            print("  " + k + ": " + skips[k])
    # 299r1: przebieg etapu widokow kampanii (czas, wstrzymanie CrashScribe, limit) i lista widokow pomijanych po zawieszeniu
    notes = read_stage_notes(logp)
    if notes:
        print("Etap widokow (z logu):")
        for x in notes:
            print("  " + x)
    # 299r1 recenzja (12): oba warianty limitu ("limit N s etapu widokow", "limit N s (misja w toku)"); kolejnosc jak w logu (pierwszy pominiety)
    limit_skips = [k for k, v in skips.items() if LIMIT_RE.match(v)]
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
    print("PODSUMOWANIE: OK " + str(ok) + ", POMINIETE " + str(pom) + ", BRAK " + str(brak) + ", BRAK z warunkiem " + str(brak_cond) + ", brak -off " + str(len(off_missing)) + ".")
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
