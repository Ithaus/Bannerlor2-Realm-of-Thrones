# -*- coding: utf-8 -*-
# 299: caly styl B od zera (ziarna stale - ten sam wynik): Ekrany624 (+postac, port), Pasek623, Gora623, Card5, Raport618, potem sprawdz.py.
# Uruchom z korzenia repo: python -I tools/stylB/wszystko.py   (kod wyjscia = wynik sprawdz.py)
import os, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ekrany, pasek, gora, karty, sprawdz

if __name__ == '__main__':
    t0 = time.time()
    ekrany.build_shared(); print('Ekrany624 wspolne', flush=True)
    ekrany.build_postac(); print('Ekrany624 postac', flush=True)
    ekrany.build_port(); print('Ekrany624 port', flush=True)
    # 299r1: dolny pasek mapy NIE jest przerysowywany (Jeff wybiera jego styl osobno) - tylko z argumentem "pasek"
    if 'pasek' in sys.argv[1:]:
        pasek.build(); print('Pasek623', flush=True)
    gora.build(); print('Gora623', flush=True)
    karty.build(); print('Card5 + Raport618', flush=True)
    print('czas %.0f s' % (time.time() - t0), flush=True)
    sys.exit(sprawdz.main())
