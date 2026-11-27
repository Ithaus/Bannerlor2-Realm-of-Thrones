import os, sys, hashlib, datetime, shutil
sys.stdout.reconfigure(encoding='utf-8')
C = r'C:\Users\GAME\autotest-kopie'; D = r'D:\Backup-Bannerlord\autotest-kopie'
DO_DEL = len(sys.argv) > 1 and sys.argv[1] == 'usun'
granica = datetime.datetime(2026, 11, 19)
def md5(p):
    h = hashlib.md5()
    with open(p, 'rb') as f:
        for b in iter(lambda: f.read(1 << 22), b''): h.update(b)
    return h.hexdigest()
ok = zle = brak = mlode = 0; wolne = 0
for name in sorted(os.listdir(C)):
    pc = os.path.join(C, name)
    if not os.path.isdir(pc): continue
    try: dt = datetime.datetime.strptime(name[:19], '%Y-%m-%d_%H-%M-%S')
    except ValueError: print('POMIJAM (nazwa)', name); continue
    if dt >= granica: mlode += 1; continue
    pd = os.path.join(D, name)
    if not os.path.isdir(pd): brak += 1; print('BRAK NA D', name); continue
    # wynik.txt powstaje po skopiowaniu na D - dokopiuj brakujace pliki wynikow, zeby kopia na D byla pelna
    for fx in ('wynik.txt',):
        a = os.path.join(pc, fx); b = os.path.join(pd, fx)
        if os.path.isfile(a) and not os.path.isfile(b) and DO_DEL: shutil.copy2(a, b)
    same = True; size = 0
    for root, _, files in os.walk(pc):
        for fn in files:
            a = os.path.join(root, fn); b = os.path.join(pd, os.path.relpath(a, pc))
            sa = os.path.getsize(a); size += sa
            if not os.path.isfile(b) or os.path.getsize(b) != sa or md5(a) != md5(b):
                same = False; break
        if not same: break
    if same:
        ok += 1; wolne += size
        if DO_DEL: shutil.rmtree(pc)
    else:
        zle += 1; print('ROZNE', name)
print('zgodne %d (%.1f GB)%s, rozne %d, brak na D %d, mlodsze niz 7 dni %d' % (ok, wolne / 2**30, ' USUNIETE' if DO_DEL else '', zle, brak, mlode))
