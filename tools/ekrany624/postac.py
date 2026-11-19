# -*- coding: utf-8 -*-
"""
624 - grafika EKRANU POSTACI (CharacterDeveloper) w stylu 623: dokladne rozmiary elementow, ktore rysuje pedzel gry (warstwa pedzla rozciaga
obrazek na caly widzet - bez 9 wycinkow), wiec obrazek ma rozmiar widzetu i nic sie nie znieksztalca.

Wynik: Armoury/Images/Ekrany624/1_parchment/postac/  atlas.png + manifest.json (kontrakt C#: ScreenSkinAssets624, Get("postac/<nazwa>")).
PNG = 2x jednostek gry (render do 4K), RGBA.

Obrazki:
  tile, tile_hover, tile_sel        - kafel umiejetnosci 178x137 (siatka 6 wierszy): jasny pergamin, ramka atrament-zloto; najechany - jasniejszy
                                      ze zlotym sznurem; wybrany - czerwona ramka (rubryka)
  tile_s, tile_s_hover, tile_s_sel  - to samo 178x117,5 (siatka 7 wierszy - Naval: Mariner/Boatswain/Shipmaster)
  attr, attr_hover, attr_sel        - kafel atrybutu (VIG/CTR...): wstega ochry na pergaminie
  name_btn, name_btn_hover, name_btn_pressed - tabliczka imienia (przycisk listy postaci 434x47)
  perk_empty                        - lozysko paska perkow 1000x185: ciemniejszy pergamin, linie atramentu u gory i u dolu
Uzycie (z katalogu repo):  python -I tools/ekrany624/postac.py
"""
import json
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rysuj_wspolne624 as W   # noqa: E402

P = W.P
OUT = os.path.join(W.OUT, 'postac')


def tile(w, h, state, seed):
    st = {'normal': 'normal', 'hover': 'hover', 'sel': 'pressed'}[state]
    im = P.plaque_solid(w, h, st, seed=seed, ch=9)
    if state == 'sel':
        # wybrany: lekkie cieple podswietlenie i druga czerwona linia wewnatrz ramki
        c = P.Canvas(w, h)
        c.paint_img(im, 0, 0)
        X, Y = P.grid(w, h)
        d = P.sd_chamfer(X, Y, 2, 2, w - 2, h - 2, 9)
        a = P.cover(d)
        c.paint('#e9c27a', a * 0.10)
        c.paint(W.RUB, a * P.band(-d, 9.0, 11.0) * 0.85)
        im = c.image()
    return im


def attr(w, h, state, seed):
    st = {'normal': 'normal', 'hover': 'hover', 'sel': 'pressed'}[state]
    base = P.plaque_solid(w, h, st, seed=seed, ch=7, corner_marks=False)
    c = P.Canvas(w, h)
    c.paint_img(base, 0, 0)
    X, Y = P.grid(w, h)
    d = P.sd_chamfer(X, Y, 10, 10, w - 10, h - 10, 4)
    a = P.cover(d)
    mott = P.fbm(h, w, 12, W.rng(seed + 5), 3)
    col = P.lerp(W.PAL['ochre'], '#ffffff', 0.18 + 0.10 * mott)
    c.paint(col, a * (0.42 if state != 'hover' else 0.30))
    c.paint(P.INK_D, a * P.band(-d, 0, 1.4) * 0.6)
    return c.image()


def perk_empty(w, h, seed):
    c = P.Canvas(w, h)
    X, Y = P.grid(w, h)
    t = P.parchment(w, h, W.rng(seed), 1.0, light=0.0) * 0.82
    c.paint(t, np.ones((h, w), np.float32))
    c.paint('#5b3517', np.clip(1 - Y / 18, 0, 1) * 0.18)
    c.paint(P.INK_D, P.band(Y, 0, 2.5) * 0.85)
    c.paint(P.INK_D, P.band(Y, h - 2.5, h) * 0.85)
    W.smooth_cord_h(c, 0, w, 3, 9, alpha=0.9)
    W.smooth_cord_h(c, 0, w, h - 9, h - 3, alpha=0.9)
    return c.image()


def main():
    os.makedirs(OUT, exist_ok=True)
    images, meta = {}, {}

    def add(name, im, game, desc):
        im = im.convert('RGBA')
        images[name] = im
        meta[name] = {'game_w': game[0], 'game_h': game[1], 'desc': desc}

    for st, sfx in (('normal', ''), ('hover', '_hover'), ('sel', '_sel')):
        add('tile' + sfx, tile(356, 274, st, 201), (178, 137), 'kafel umiejetnosci (' + st + ')')
        add('tile_s' + sfx, tile(356, 235, st, 202), (178, 117.5), 'kafel umiejetnosci, siatka 7 wierszy (' + st + ')')
        add('attr' + sfx, attr(120, 232, st, 203), (60, 116), 'kafel atrybutu (' + st + ')')
    for st, sfx in (('normal', ''), ('hover', '_hover'), ('pressed', '_pressed')):
        add('name_btn' + sfx, P.plaque_solid(868, 94, st, seed=204, ch=8), (434, 47), 'tabliczka imienia (' + st + ')')
    add('perk_empty', perk_empty(1000, 186, 205), (1000, 185), 'lozysko paska perkow (render 1x - plaskie tlo)')

    pos, ah = W.pack(list(images.items()))
    atlas = Image.new('RGBA', (2048, ah), (0, 0, 0, 0))
    for n, im in images.items():
        atlas.paste(im, pos[n])
        meta[n]['atlas'] = {'x': pos[n][0], 'y': pos[n][1], 'w': im.width, 'h': im.height}
    atlas.save(os.path.join(OUT, 'atlas.png'), optimize=True)
    man = {'version': '624-postac', 'atlas': {'file': 'atlas.png', 'w': 2048, 'h': ah}, 'images': meta}
    with open(os.path.join(OUT, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, indent=1, sort_keys=True)
    im = Image.open(os.path.join(OUT, 'atlas.png'))
    assert im.mode == 'RGBA', 'atlas nie RGBA'
    print('atlas.png', im.size, im.mode, os.path.getsize(os.path.join(OUT, 'atlas.png')), 'B; obrazkow:', len(images))


if __name__ == '__main__':
    main()
