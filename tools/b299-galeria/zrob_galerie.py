# Galeria stylu B: kazdy widok x kazda runda (zdjecia 1080p) + oceny krytyk. Uruchom: python -I zrob_galerie.py
import os, re, json, shutil, sys, glob
sys.stdout.reconfigure(encoding='utf-8')
SRC = 'C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/f35eb1e5-5522-43ca-a1d6-fa530b58d8b8/scratchpad/b299'
DOC = 'C:/Users/GAME/Bannerlor2-Realm-of-Thrones/docs/b299'
OUT = 'C:/Users/GAME/b299-galeria'
ROUNDS = [('start', 'Start (przed R1)', ['foto-a', 'foto-b', 'foto-c']),
          ('r1', 'Runda 1', ['foto-r1a', 'foto-r1b', 'foto-r1c']),
          ('r2', 'Runda 2', ['foto-r2a', 'foto-r2b', 'foto-r2c']),
          ('r3', 'Runda 3', ['foto-r3a', 'foto-r3b', 'foto-r3c']),
          ('r4', 'Runda 4', ['foto-r4a', 'foto-r4b', 'foto-r4c']),
          ('r5', 'Runda 5', ['foto-r5a', 'foto-r5b', 'foto-r5c'])]
KRYT = {'r1': 'kryt-r1.md', 'r2': 'kryt-r2.md', 'r3': 'kryt-r3.md', 'r4': 'kryt-r4.md', 'r5': 'kryt-r5.md'}
def num(x):
    x = x.strip().replace(',', '.')
    try: return float(x)
    except: return None
def scores(path, col):
    d = {}
    if not os.path.exists(path): return d
    for l in open(path, encoding='utf-8'):
        if not l.startswith('|'): continue
        c = [t.strip() for t in l.strip().strip('|').split('|')]
        if len(c) <= col or not re.match(r'^[a-z0-9]', c[0]) or c[0] == 'widok': continue
        k = c[0].split(' ')[0]; v = num(c[col])
        if v is not None: d.setdefault(k, v)
    return d
sc = {r: scores(os.path.join(DOC, f), 1) for r, f in KRYT.items()}
st = scores(os.path.join(DOC, 'kryt-a1.md'), 2); st.update({k: v for k, v in scores(os.path.join(DOC, 'kryt-c1.md'), 1).items() if k not in st})
sc['start'] = st
views = {}   # base -> {round: [(rel, dirletter, off)]}
for r, lab, dirs in ROUNDS:
    for d in dirs:
        p = os.path.join(SRC, d)
        if not os.path.isdir(p): continue
        letter = d[-1].upper()
        for f in sorted(os.listdir(p)):
            if not f.endswith('.jpg'): continue
            nm = f[:-4]; off = nm.endswith('-off'); base = nm[:-4] if off else nm
            dst = os.path.join(OUT, 'img', r, d, f)
            if not os.path.exists(dst) or os.path.getsize(dst) != os.path.getsize(os.path.join(p, f)):
                os.makedirs(os.path.dirname(dst), exist_ok=True); shutil.copy2(os.path.join(p, f), dst)
            views.setdefault(base, {}).setdefault(r, []).append({'src': 'img/%s/%s/%s' % (r, d, f), 'bieg': letter, 'off': off})
def group(b):
    return b.split('-')[0]
data = []
for b in sorted(views):
    v = views[b]
    data.append({'w': b, 'g': group(b), 'r': {r: v.get(r, []) for r, _, _ in ROUNDS}, 's': {r: sc[r].get(b) for r, _, _ in ROUNDS}})
avg = {}
for r, _, _ in ROUNDS:
    vals = list(sc[r].values()); avg[r] = round(sum(vals) / len(vals), 2) if vals else None
meta = {'rounds': [[r, lab] for r, lab, _ in ROUNDS], 'avg': avg}
html = open(os.path.join(OUT, 'szablon.html'), encoding='utf-8').read()
html = html.replace('/*DANE*/', 'const META=' + json.dumps(meta, ensure_ascii=False) + ';\nconst DATA=' + json.dumps(data, ensure_ascii=False) + ';')
open(os.path.join(OUT, 'galeria-styl-B.html'), 'w', encoding='utf-8').write(html)
n = sum(len(x) for v in views.values() for x in v.values())
print('widokow', len(data), 'zdjec', n, 'srednie', avg)
