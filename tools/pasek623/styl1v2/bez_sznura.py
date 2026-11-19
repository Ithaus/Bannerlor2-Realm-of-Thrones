# -*- coding: utf-8 -*-
"""
623m - styl 1, opcja ozdobnikow "None": panele bez arrasu i BEZ zlotego sznura (sam pergamin, podwojna ramka atramentem,
rozety w narozach, oprawa tarczy). Te same rozmiary i marginesy 3-slice co panel_*.png - kod (MapBarSkin623) podmienia tylko plik.
Uzywa panele.py z tego katalogu (ten sam seed 62320 + 1/2/3 co panele.main), sznur wylaczony podmiana panele.cord_layer.

Uzycie:  python -I bez_sznura.py <katalog_wyjscia>     (np. Armoury/Images/Pasek623/1_parchment/orn)
Wynik:   panel_left_bare.png, panel_centre_bare.png, panel_right_bare.png
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import panele  # noqa: E402


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, 'bare')
    os.makedirs(out, exist_ok=True)
    panele.cord_layer = lambda *a, **k: None     # bez sznura
    seed = 62320
    for key, fn, n, size in (('panel_left', panele.panel_left_img, 1, (1000, 124)),
                             ('panel_centre', panele.panel_centre_img, 2, (1040, 172)),
                             ('panel_right', panele.panel_right_img, 3, (1080, 200))):
        im = fn(seed + n, tap=False)
        assert im.size == size, (key, im.size)
        im.save(os.path.join(out, key + '_bare.png'), optimize=True)
        print(key + '_bare.png', im.size)


if __name__ == '__main__':
    main()
