# -*- coding: utf-8 -*-
"""
618 - prototyp okna "The steward's account": tekstury pergaminu w dwoch stylach (Jeff 17.11: "zrob prototyp 4 i 5 w grze").

  styl 4 "Zwoj z pieczecia"  -> Armoury/Images/Raport618/raport618_scroll.png
  styl 5 "Karta herbowa"     -> Armoury/Images/Raport618/raport618_heraldic.png       (pod herb gracza - drazek z sznurami, herb rysuje gra)
                                Armoury/Images/Raport618/raport618_heraldic_wolf.png  (zapas bez herbu - leb wilka w tarczy)

Wszystko rysowane "recznie": linie z drzeniem i podwojnym pociagnieciem, kreskowanie cieni, atrament przepuszczony przez ziarno papieru,
pergamin z szumu (wlokna, plamy z obwodka, piegi, ciemniejsze i nadpalone brzegi, poszarpana krawedz).
Uklad w jednostkach okna 900x1040 (prefab GUI/Prefabs/ArmStewardReport618.xml), rysowane 2x = 1800x2080, zapis 1.5x = 1350x1560
(Recenzja 618: mniej postrzepienia cienkich linii bez mipmap, mniejszy plik i szybsze dekodowanie). Polozenia, ktore musza sie zgadzac
z prefabem: ozdobnik pod podtytulem (top + 98), kartusze przyciskow (y 868..912, x 255..435 i 465..645), tarcza/herb (x 402..498, y 60..176).

Uzycie:  python -I tools/raport618/rysuj_raport618.py [katalog_wyjscia]
         (domyslnie Armoury/Images/Raport618 obok tego repo); seed staly - ten sam wynik przy kazdym uruchomieniu.
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

S = 2                      # pikseli na jednostke okna (rysowanie)
OUT_SCALE = 1.5            # pikseli na jednostke okna w zapisanym PNG (Recenzja 618, uwaga 4)
UW, UH = 900, 1040         # rozmiar okna w jednostkach Gauntlet
W, H = UW * S, UH * S
INK = np.array([52, 32, 18], np.float32)          # atrament (brazowy, jak tekst #4A2E18 - troche ciemniej)
TOP_SCROLL, TOP_HERALD = 140, 215                 # gora tresci w prefabie (ContentTop)
BTN_Y0, BTN_Y1 = 868, 912
BTNS = [(255, 435), (465, 645)]


def u(v):
    return v * S


def save_png(img, p):
    """Zmniejszenie z 2x do 1.5x (LANCZOS, alfa premnozona w PIL) i zapis."""
    ow, oh = int(round(UW * OUT_SCALE)), int(round(UH * OUT_SCALE))
    img.resize((ow, oh), Image.LANCZOS).save(p, optimize=True)


# ------------------------------------------------------------------ szum

def vnoise(h, w, scale, rng):
    gh, gw = max(2, int(h / scale) + 3), max(2, int(w / scale) + 3)
    g = rng.random((gh, gw)).astype(np.float32)
    im = Image.fromarray(g, 'F').resize((w, h), Image.BICUBIC)
    return np.clip(np.asarray(im, np.float32), 0, 1)


def fbm(h, w, scale, rng, oct=5, gain=0.55):
    tot = np.zeros((h, w), np.float32)
    amp, s, norm = 1.0, scale, 0.0
    for _ in range(oct):
        tot += vnoise(h, w, max(1.5, s), rng) * amp
        norm += amp
        amp *= gain
        s /= 2.0
    return tot / norm


def _box1(a, k, axis):
    if k < 1:
        return a
    pad = [(0, 0), (0, 0)]
    pad[axis] = (k + 1, k)
    p = np.pad(a, pad, mode='edge')
    c = np.cumsum(p, axis=axis, dtype=np.float64)
    if axis == 0:
        return ((c[2 * k + 1:] - c[:-2 * k - 1]) / (2 * k + 1)).astype(np.float32)
    return ((c[:, 2 * k + 1:] - c[:, :-2 * k - 1]) / (2 * k + 1)).astype(np.float32)


def blur(a, r):
    """Rozmycie gaussowskie (3 przejscia filtra pudelkowego; PIL nie rozmywa obrazow 'F')."""
    a = np.asarray(a, np.float32)
    if r <= 0.3:
        return a
    if r > 24:   # duze promienie: zmniejszenie, rozmycie, powiekszenie
        f = r / 12.0
        h, w = a.shape
        sm = np.asarray(Image.fromarray(a, 'F').resize((max(2, int(w / f)), max(2, int(h / f))), Image.BILINEAR), np.float32)
        sm = blur(sm, 12.0)
        return np.asarray(Image.fromarray(sm, 'F').resize((w, h), Image.BICUBIC), np.float32)
    k = max(1, int(round(math.sqrt(12 * r * r / 3 + 1) / 2 - 0.5))) if r >= 1 else 0
    if k == 0:   # male promienie: jadro 3x3 z waga
        wgt = min(1.0, r)
        out = a.copy()
        for axis in (0, 1):
            p = np.pad(out, [(1, 1), (0, 0)] if axis == 0 else [(0, 0), (1, 1)], mode='edge')
            if axis == 0:
                out = out * (1 - wgt * 0.5) + (p[:-2] + p[2:]) * (wgt * 0.25)
            else:
                out = out * (1 - wgt * 0.5) + (p[:, :-2] + p[:, 2:]) * (wgt * 0.25)
        return out
    for _ in range(3):
        a = _box1(a, k, 0)
        a = _box1(a, k, 1)
    return a


def smooth1d(n, scale, rng):
    k = max(3, int(n / max(scale, 1)) + 3)
    g = rng.normal(size=k)
    x = np.linspace(0, k - 1, n)
    v = np.interp(x, np.arange(k), g)
    ker = np.ones(max(1, int(scale / 2))) / max(1, int(scale / 2))
    if len(ker) > 1 and n > len(ker):
        v = np.convolve(np.pad(v, len(ker), mode='edge'), ker, mode='same')[len(ker):-len(ker)]
    return v


# ------------------------------------------------------------------ linie reczne

def resample(pts, step=3.0, closed=False):
    pts = [tuple(map(float, p)) for p in pts]
    if closed:
        pts = pts + [pts[0]]
    out = [pts[0]]
    for a, b in zip(pts, pts[1:]):
        d = math.hypot(b[0] - a[0], b[1] - a[1])
        n = max(1, int(d / step))
        for k in range(1, n + 1):
            t = k / n
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return np.array(out, np.float32)


def chaikin(pts, it=2, closed=False):
    p = np.array(pts, np.float32)
    for _ in range(it):
        if closed:
            q = np.roll(p, -1, axis=0)
            a = 0.75 * p + 0.25 * q
            b = 0.25 * p + 0.75 * q
            p = np.stack([a, b], 1).reshape(-1, 2)
        else:
            a = 0.75 * p[:-1] + 0.25 * p[1:]
            b = 0.25 * p[:-1] + 0.75 * p[1:]
            mid = np.stack([a, b], 1).reshape(-1, 2)
            p = np.vstack([p[:1], mid, p[-1:]])
    return p


def wobble(pts, amp, rng, scale=18):
    p = resample(pts, 3.0)
    if len(p) < 4:
        return p
    d = np.gradient(p, axis=0)
    n = np.stack([-d[:, 1], d[:, 0]], 1)
    n /= (np.linalg.norm(n, axis=1, keepdims=True) + 1e-6)
    off = smooth1d(len(p), scale, rng) * amp + rng.normal(0, amp * 0.12, len(p))
    return p + n * off[:, None]


class Ink:
    """Warstwa atramentu: strong (kontury, 255) i soft (kreskowanie, slabsze). Na koniec ziarno papieru i nacisk piora."""

    def __init__(self, rng):
        self.rng = rng
        self.strong = Image.new('L', (W, H), 0)
        self.soft = Image.new('L', (W, H), 0)

    def line(self, pts, w=2.4, amp=1.3, passes=2, closed=False, soft=False, val=255):
        layer = self.soft if soft else self.strong
        dr = ImageDraw.Draw(layer)
        base = list(pts) + ([pts[0]] if closed else [])
        for k in range(passes):
            q = wobble(base, amp * (1.0 if k == 0 else 1.25), self.rng)
            q = q + self.rng.normal(0, 0.7 if k else 0.25, 2)
            if k > 0 and len(q) > 12 and not closed:   # drugie pociagniecie troche krotsze albo dluzsze - jak reka
                a = int(self.rng.integers(0, max(1, len(q) // 14)))
                b = len(q) - int(self.rng.integers(0, max(1, len(q) // 14)))
                q = q[a:b]
            ww = w * (1.0 if k == 0 else 0.62)
            vv = val if k == 0 else int(val * 0.85)
            step = 7
            for i in range(0, len(q) - 1, step):
                seg = q[i:i + step + 1]
                if len(seg) < 2:
                    continue
                wi = max(1, int(round(ww * (0.8 + 0.4 * self.rng.random()))))
                dr.line([tuple(x) for x in seg], fill=vv, width=wi, joint='curve')

    def hatch(self, mask, angle, spacing, w=1.6, val=190, amp=0.9, gaps=0.12, cross=False):
        """Kreskowanie w obszarze mask (float 0..1, moze byc gradient - gestosc/sila). Linie z drzeniem, z przerwami."""
        tmp = Image.new('L', (W, H), 0)
        dr = ImageDraw.Draw(tmp)
        ys, xs = np.nonzero(mask > 0.02)
        if len(xs) == 0:
            return
        x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        R = math.hypot(x1 - x0, y1 - y0) / 2 + 10
        ca, sa = math.cos(math.radians(angle)), math.sin(math.radians(angle))
        t = -R
        while t < R:
            # linia prostopadla do kierunku (-sa, ca) przesunieta o t
            px, py = cx - sa * t, cy + ca * t
            a = (px - ca * R, py - sa * R)
            b = (px + ca * R, py + sa * R)
            q = wobble([a, b], amp, self.rng, scale=30)
            # przerwy
            n = len(q)
            i = 0
            while i < n - 1:
                ln = int(self.rng.integers(12, 60))
                seg = q[i:i + ln]
                if len(seg) > 1 and self.rng.random() > gaps:
                    dr.line([tuple(x) for x in seg], fill=val, width=max(1, int(round(w * (0.8 + 0.4 * self.rng.random())))))
                i += ln
            t += spacing * (0.85 + 0.3 * self.rng.random())
        arr = np.asarray(tmp, np.float32) * np.clip(mask, 0, 1)
        # gradient maski = rzadsze/slabsze kreski: losowe wygaszanie tam, gdzie maska < 1
        fade = vnoise(H, W, 6, self.rng)
        arr *= (fade < np.clip(mask, 0, 1) * 1.15).astype(np.float32) * 0.35 + 0.65
        cur = np.asarray(self.soft, np.float32)
        self.soft = Image.fromarray(np.maximum(cur, arr).astype(np.uint8), 'L')
        if cross:
            self.hatch(np.clip(mask * 1.6 - 0.6, 0, 1), angle + 70, spacing * 1.15, w, val, amp, gaps, False)

    def dots(self, pts, r=1.6):
        dr = ImageDraw.Draw(self.strong)
        for (x, y) in pts:
            rr = r * (0.7 + 0.6 * self.rng.random())
            dr.ellipse([x - rr, y - rr, x + rr, y + rr], fill=255)

    def flush(self, rgb, grain):
        """Atrament dotad narysowany -> na obraz; warstwy od nowa (to, co rysowane potem, przykrywa ten atrament)."""
        a = self.alpha(grain)
        self.strong = Image.new('L', (W, H), 0)
        self.soft = Image.new('L', (W, H), 0)
        return apply_ink(rgb, a), a

    def alpha(self, grain):
        a = np.maximum(np.asarray(self.strong, np.float32), np.asarray(self.soft, np.float32) * 0.85) / 255.0
        a = blur(a, 0.7)
        press = 0.72 + 0.28 * vnoise(H, W, 35, self.rng)
        return np.clip(a * press * (0.8 + 0.2 * grain), 0, 1)


# ------------------------------------------------------------------ pergamin

def parchment(rng, mask, light=(238, 222, 184), dark=(200, 166, 112), burn=(110, 70, 34), edge_r=70, edge_k=1.0):
    h, w = H, W
    t = 0.55 * fbm(h, w, 500, rng, 4) + 0.30 * fbm(h, w, 90, rng, 4) + 0.15 * vnoise(h, w, 4, rng)
    t = (t - t.min()) / (t.max() - t.min() + 1e-6)
    t = np.clip((t - 0.25) * 1.4, 0, 1)
    L = np.array(light, np.float32)
    D = np.array(dark, np.float32)
    rgb = L[None, None, :] * (1 - t[..., None] * 0.7) + D[None, None, :] * (t[..., None] * 0.7)
    # ziarno
    rgb += rng.normal(0, 3.2, (h, w, 1)).astype(np.float32)
    # wlokna
    fib = Image.new('L', (w, h), 0)
    dr = ImageDraw.Draw(fib)
    for _ in range(5200):
        x, y = rng.random() * w, rng.random() * h
        a = rng.normal(0.3, 0.6)
        ln = rng.uniform(8, 40)
        pts = [(x, y)]
        for k in range(4):
            a += rng.normal(0, 0.25)
            x += math.cos(a) * ln / 4
            y += math.sin(a) * ln / 4
            pts.append((x, y))
        dr.line(pts, fill=int(rng.integers(40, 120)), width=1)
    f = blur(np.asarray(fib, np.float32) / 255.0, 0.6)
    sign = (rng.random() > 0.5)
    rgb -= f[..., None] * 22
    # plamy z obwodka (zaschniete krople, slady kubka)
    for i in range(7):
        cx, cy = rng.uniform(0.1, 0.9) * w, rng.uniform(0.08, 0.92) * h
        r = rng.uniform(40, 170) * (1.0 if i < 7 else 0.6)
        yy, xx = np.ogrid[:h, :w]
        x0, x1 = int(max(0, cx - r * 1.6)), int(min(w, cx + r * 1.6))
        y0, y1 = int(max(0, cy - r * 1.6)), int(min(h, cy + r * 1.6))
        if x1 <= x0 or y1 <= y0:
            continue
        sub_n = vnoise(y1 - y0, x1 - x0, r / 3, rng)
        dy = (np.arange(y0, y1)[:, None] - cy)
        dx = (np.arange(x0, x1)[None, :] - cx)
        d = np.sqrt(dx * dx + dy * dy) / r + (sub_n - 0.5) * 0.55
        inside = np.clip((1.0 - d) * 6, 0, 1)
        ring = np.exp(-((d - 1.0) / 0.035) ** 2)
        strength = rng.uniform(0.35, 0.9)
        stain = np.array([150, 105, 55], np.float32)
        reg = rgb[y0:y1, x0:x1]
        mix = (inside * 0.08 + ring * 0.22) * strength
        reg[:] = reg * (1 - mix[..., None]) + stain * mix[..., None]
    # piegi (foxing)
    fox = Image.new('L', (w, h), 0)
    dr = ImageDraw.Draw(fox)
    for _ in range(140):
        x, y = rng.random() * w, rng.random() * h
        rr = rng.uniform(1.5, 9) if rng.random() < 0.85 else rng.uniform(10, 22)
        dr.ellipse([x - rr, y - rr, x + rr, y + rr], fill=int(rng.integers(60, 200)))
    fx = blur(np.asarray(fox, np.float32) / 255.0, 2.2)
    rgb = rgb * (1 - fx[..., None] * 0.35) + np.array([140, 90, 45], np.float32) * (fx[..., None] * 0.35)
    # brzegi: ciemniejsze i nadpalone
    e = blur(mask, edge_r)
    e2 = blur(mask, edge_r * 0.25)
    dist_dark = np.clip(1 - e * 1.25, 0, 1) ** 1.2
    burn_a = np.clip(1 - e2 * 1.6, 0, 1) ** 1.5 * edge_k
    nz = vnoise(h, w, 60, rng)
    dist_dark *= (0.7 + 0.6 * nz)
    rgb = rgb * (1 - dist_dark[..., None] * 0.55) + D[None, None, :] * 0.55 * (dist_dark[..., None] * 0.55)
    rgb = rgb * (1 - burn_a[..., None] * 0.85) + np.array(burn, np.float32) * (burn_a[..., None] * 0.85)
    return np.clip(rgb, 0, 255), vnoise(h, w, 2.0, rng)


def ragged_rect(x0, y0, x1, y1, amp_lr, amp_tb, rng, scale=14):
    """Maska kartki z nierowna (poszarpana) krawedzia: przesuniecie krawedzi szumem 1D + male wlokna."""
    yy = np.arange(H, dtype=np.float32)[:, None]
    xx = np.arange(W, dtype=np.float32)[None, :]
    def edge(n, amp):
        e = smooth1d(n, scale * 6, rng) * amp * 0.9 + smooth1d(n, scale, rng) * amp * 0.45 + smooth1d(n, 3, rng) * amp * 0.12
        # pojedyncze wyrwy (naderwania)
        for _ in range(int(n / 260)):
            c = rng.integers(0, n)
            wd = rng.uniform(6, 26)
            k = np.arange(n)
            e += np.exp(-((k - c) / wd) ** 2) * amp * rng.uniform(1.0, 2.6)
        return e
    dl = edge(H, amp_lr)
    dr_ = -edge(H, amp_lr)
    dt = edge(W, amp_tb)
    db = -edge(W, amp_tb)
    m = ((xx > x0 + dl[:, None]) & (xx < x1 + dr_[:, None]) & (yy > y0 + dt[None, :]) & (yy < y1 + db[None, :])).astype(np.float32)
    m = blur(m, 0.8)
    return m


def drop_shadow(alpha, off=(10, 16), r=18, k=0.55):
    a = Image.fromarray((alpha * 255).astype(np.uint8), 'L')
    sh = Image.new('L', (W, H), 0)
    sh.paste(a, off)
    s = np.asarray(sh.filter(ImageFilter.GaussianBlur(r)), np.float32) / 255.0
    return s * k


def compose(rgb, alpha, shadow):
    """RGBA: kartka nad cieniem. Piksele przezroczyste maja ciemny kolor (gdyby gra zignorowala alfe - ciemne tlo, nie biale)."""
    a = alpha + shadow * (1 - alpha)
    bg = np.array([18, 12, 8], np.float32)
    out = np.where(a[..., None] > 1e-4, (rgb * alpha[..., None] + bg * (shadow * (1 - alpha))[..., None]) / np.maximum(a, 1e-4)[..., None], bg)
    img = np.dstack([np.clip(out, 0, 255), np.clip(a * 255, 0, 255)]).astype(np.uint8)
    return Image.fromarray(img, 'RGBA')


def apply_ink(rgb, ink_a, color=INK):
    return rgb * (1 - ink_a[..., None]) + color[None, None, :] * ink_a[..., None]


def wash(rgb, mask, color, k=0.6, rng=None):
    m = np.clip(mask, 0, 1) * k
    if rng is not None:
        m = m * (0.75 + 0.5 * vnoise(H, W, 25, rng))   # nierowna akwarela
        # ciemniejszy brzeg plamy akwareli
        e = np.clip(mask - blur(mask, 3), 0, 1)
        m = np.clip(m + e * k * 1.2, 0, 1)
    c = np.array(color, np.float32)
    # mnozenie (farba przezroczysta - widac papier)
    return rgb * (1 - m[..., None]) + (rgb * c / 255.0) * m[..., None]


def poly_mask(pts, blur_r=0.8):
    im = Image.new('L', (W, H), 0)
    ImageDraw.Draw(im).polygon([tuple(map(float, p)) for p in pts], fill=255)
    a = np.asarray(im, np.float32) / 255.0
    return blur(a, blur_r) if blur_r > 0 else a


def ellipse_pts(cx, cy, rx, ry, n=90, a0=0.0, a1=2 * math.pi):
    return [(cx + rx * math.cos(a0 + (a1 - a0) * i / n), cy + ry * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]


def lin_grad_y(y0, y1):
    yy = np.arange(H, dtype=np.float32)[:, None]
    g = np.clip((yy - y0) / max(1, (y1 - y0)), 0, 1)
    return np.broadcast_to(g, (H, W)).copy()


def lin_grad_x(x0, x1):
    xx = np.arange(W, dtype=np.float32)[None, :]
    g = np.clip((xx - x0) / max(1, (x1 - x0)), 0, 1)
    return np.broadcast_to(g, (H, W)).copy()


# ------------------------------------------------------------------ wspolne ozdobniki

def flourish(ink, cy, half=150):
    """Zawijas pod podtytulem: linia z dwoma lukami i romb w srodku."""
    cx = u(UW / 2)
    cy = u(cy)
    hw = u(half)
    left = [(cx - hw + i * hw / 40, cy + math.sin(i / 40 * math.pi * 1.0) * -u(4) + (u(5) if i < 4 else 0) * (1 - i / 4)) for i in range(41)]
    right = [(cx + hw - i * hw / 40, cy + math.sin(i / 40 * math.pi * 1.0) * -u(4) + (u(5) if i < 4 else 0) * (1 - i / 4)) for i in range(41)]
    ink.line(left[:37], w=2.2)
    ink.line(right[:37], w=2.2)
    # zawijasy na koncach
    for sx in (-1, 1):
        x0 = cx + sx * hw
        curl = [(x0 + sx * u(-2) + sx * u(7) * math.cos(t) * (1 - t / 9), cy + u(1) - u(7) * math.sin(t) * (1 - t / 9)) for t in np.linspace(0.2, 5.6, 40)]
        ink.line(curl, w=2.0, passes=1)
    d = u(7)
    ink.line([(cx - d, cy - u(2)), (cx, cy - d - u(2)), (cx + d, cy - u(2)), (cx, cy + d - u(2))], w=2.2, closed=True)
    ink.dots([(cx - d - u(9), cy - u(3)), (cx + d + u(9), cy - u(3))], r=2.6)


def button_frames(ink):
    for (a, b) in BTNS:
        x0, x1, y0, y1 = u(a), u(b), u(BTN_Y0), u(BTN_Y1)
        r = u(10)
        # kartusz: prostokat z wcietymi rogami + druga, ciensza linia w srodku
        pts = [(x0 + r, y0), (x1 - r, y0), (x1, y0 + r), (x1, y1 - r), (x1 - r, y1), (x0 + r, y1), (x0, y1 - r), (x0, y0 + r)]
        ink.line(pts, w=2.4, closed=True)
        k = u(4)
        pts2 = [(x0 + r + k * 0.4, y0 + k), (x1 - r - k * 0.4, y0 + k), (x1 - k, y0 + r + k * 0.4), (x1 - k, y1 - r - k * 0.4), (x1 - r - k * 0.4, y1 - k),
                (x0 + r + k * 0.4, y1 - k), (x0 + k, y1 - r - k * 0.4), (x0 + k, y0 + r + k * 0.4)]
        ink.line(pts2, w=1.3, closed=True, passes=1)


WOLF = [(0.02, 0.42), (0.10, 0.385), (0.20, 0.355), (0.31, 0.325), (0.38, 0.295), (0.44, 0.235), (0.50, 0.19), (0.555, 0.10), (0.60, 0.00),
        (0.655, 0.09), (0.70, 0.20), (0.79, 0.29), (0.86, 0.43), (0.91, 0.60), (1.00, 0.80), (0.89, 0.775), (0.95, 0.93), (0.82, 0.86),
        (0.84, 1.00), (0.72, 0.90), (0.67, 1.00), (0.60, 0.885), (0.535, 0.975), (0.48, 0.84), (0.40, 0.71), (0.33, 0.615), (0.22, 0.585),
        (0.10, 0.565), (0.075, 0.545), (0.16, 0.525), (0.31, 0.485), (0.17, 0.47), (0.06, 0.47), (0.025, 0.455)]


def wolf_shape(x, y, s, flip=False):
    pts = []
    for (px, py) in WOLF:
        if flip:
            px = 1 - px
        pts.append((x + px * s, y + py * s))
    return pts


def draw_wolf(ink, x, y, s, flip=False, hatch=True, rng=None):
    pts = wolf_shape(x, y, s, flip)
    ink.line(pts, w=2.6, closed=True, amp=1.0)
    m = poly_mask(pts)
    fx = (lambda px: 1 - px) if flip else (lambda px: px)
    # oko, linia ucha, siersc na szyi, zeby
    ex, ey = x + fx(0.43) * s, y + 0.335 * s
    ink.line([(ex - s * 0.04, ey + s * 0.01), (ex, ey - s * 0.012), (ex + s * 0.04, ey + s * 0.004)], w=2.4, passes=1)
    ink.dots([(ex, ey)], r=2.4)
    ink.line([(x + fx(0.56) * s, y + 0.13 * s), (x + fx(0.60) * s, y + 0.05 * s), (x + fx(0.63) * s, y + 0.15 * s)], w=1.6, passes=1)
    for i in range(7):
        bx = 0.55 + 0.05 * i
        by = 0.42 + 0.06 * i
        ink.line([(x + fx(bx) * s, y + by * s), (x + fx(bx + 0.06) * s, y + (by + 0.10) * s)], w=1.4, passes=1)
    for i in range(4):
        tx = 0.09 + i * 0.05
        ink.line([(x + fx(tx) * s, y + 0.474 * s), (x + fx(tx + 0.012) * s, y + 0.50 * s), (x + fx(tx + 0.024) * s, y + 0.476 * s)], w=1.2, passes=1)
    ink.line([(x + fx(0.02) * s, y + 0.43 * s), (x + fx(0.05) * s, y + 0.41 * s)], w=3.0, passes=1)  # nos
    if hatch:
        gx = lin_grad_x(x + s * 0.3, x + s * 0.95) if not flip else 1 - lin_grad_x(x + s * 0.05, x + s * 0.7)
        gy = lin_grad_y(y + s * 0.2, y + s * 0.9)
        ink.hatch(m * np.clip(gx * 0.7 + gy * 0.5 - 0.15, 0, 1), 55, 5.0, w=1.3, val=200, cross=True)
    return m


def knot(ink_rgba, cx, cy, size, rng, p=3, q=4, rot=0.0, band=None, fill=(196, 150, 84, 120)):
    """Pleciony wezel (rzut wezla torusowego p,q): pasmo z obwodka atramentem. Najpierw cale pasmo jedna linia, potem w kazdym skrzyzowaniu
    pasmo "z wierzchu" (wieksza glebokosc z) rysowane jeszcze raz kawalkiem - z przerwa (widac papier) po bokach, wiec dolne pasmo znika pod spodem."""
    dr = ImageDraw.Draw(ink_rgba)
    n = 1600
    ph = np.linspace(0, 2 * math.pi, n, endpoint=False)
    r = np.cos(q * ph) * 0.42 + 1.0
    x = r * np.cos(p * ph + rot)
    y = r * np.sin(p * ph + rot)
    z = -np.sin(q * ph)
    sc = size / 2.0 / 1.45
    x = cx + x * sc + smooth1d(n, 80, rng) * 1.2
    y = cy + y * sc + smooth1d(n, 80, rng) * 1.2
    bw = band if band else max(8, int(size * 0.085))
    inkc = tuple(int(v) for v in INK) + (255,)
    def band_piece(idx, gap):
        seg = [(float(x[j % n]), float(y[j % n])) for j in idx]
        if gap:
            dr.line(seg, fill=(0, 0, 0, 0), width=bw + 7, joint='curve')
        dr.line(seg, fill=inkc, width=bw, joint='curve')
        dr.line(seg, fill=fill, width=max(1, bw - 6), joint='curve')
    band_piece(list(range(n + 3)), False)
    # skrzyzowania
    P = np.stack([x, y], 1)
    D = np.sqrt(((P[:, None, :] - P[None, :, :]) ** 2).sum(-1))
    step = float(np.mean(np.hypot(np.diff(x), np.diff(y))))
    near = int(bw * 3 / max(step, 0.1))
    ii, jj = np.nonzero(D < bw * 0.5)
    seen = []
    half = int(bw * 1.7 / max(step, 0.1))
    for a, b in zip(ii, jj):
        dd = min(abs(a - b), n - abs(a - b))
        if dd < near:
            continue
        over = a if z[a] > z[b] else b
        if any(min(abs(over - s_), n - abs(over - s_)) < half for s_ in seen):
            continue
        seen.append(over)
        band_piece(list(range(over - half, over + half + 1)), True)
    return ink_rgba


def paste_rgba(rgb, layer, grain):
    a = np.asarray(layer, np.float32)
    al = a[..., 3] / 255.0
    col = a[..., :3]
    # w layer: alfa 0 przy przerwie (bez zmian), atrament = INK z alfa 1, wypelnienie z alfa < 1
    al = al * (0.82 + 0.18 * grain)
    return rgb * (1 - al[..., None]) + col * al[..., None]


# ------------------------------------------------------------------ STYL 4: zwoj z pieczecia

def roller(rgb, ink, alpha, cy, x0, x1, rad, rng, grain, top=True):
    """Zwiniety pergamin (walec) z drewnianym drazkiem i galkami po bokach."""
    cy, x0, x1, rad = u(cy), u(x0), u(x1), u(rad)
    # drazek i galki
    rod_r = rad * 0.38
    knob_r = rad * 0.52
    wood_mask = np.zeros((H, W), np.float32)
    for side in (-1, 1):
        ex = x0 if side < 0 else x1
        rx0, rx1 = (ex - u(36), ex) if side < 0 else (ex, ex + u(36))
        rod = [(rx0, cy - rod_r), (rx1, cy - rod_r), (rx1, cy + rod_r), (rx0, cy + rod_r)]
        kx = ex + side * u(36) + side * knob_r * 0.6
        kn = ellipse_pts(kx, cy, knob_r, knob_r * 1.05, 60)
        neck = ellipse_pts(ex + side * u(30), cy, rod_r * 0.7, rod_r * 1.45, 40)
        m = np.maximum(np.maximum(poly_mask(rod), poly_mask(kn)), poly_mask(neck))
        wood_mask = np.maximum(wood_mask, m)
        ink.line(rod[:2], w=2.2)
        ink.line(rod[2:], w=2.2)
        ink.line(kn, w=2.4, closed=False)
        ink.line(neck, w=2.0, closed=False)
        # odblysk i kreskowanie na galce
        ink.hatch(poly_mask(kn) * lin_grad_y(cy - knob_r * 0.2, cy + knob_r), 35 if side < 0 else 145, 4.2, w=1.2, val=210, cross=True)
        ink.hatch(poly_mask(rod) * lin_grad_y(cy - rod_r * 0.1, cy + rod_r), 0, 3.6, w=1.0, val=190)
    # drewno: kolor z sloje
    wood = np.array([128, 80, 40], np.float32)
    wtex = 0.75 + 0.5 * blur(vnoise(H, W, 3, rng), 1.0) * (0.6 + 0.4 * np.sin(np.arange(W, dtype=np.float32)[None, :] / 5.0))
    gy = lin_grad_y(cy - rad * 0.6, cy + rad * 0.6)
    wcol = wood[None, None, :] * (wtex[..., None] * (1.15 - 0.5 * gy[..., None]))
    rgb[:] = rgb * (1 - wood_mask[..., None]) + wcol * wood_mask[..., None]
    alpha[:] = np.maximum(alpha, wood_mask)
    # walec pergaminu
    body = [(x0, cy - rad), (x1, cy - rad), (x1, cy + rad), (x0, cy + rad)]
    bm = poly_mask(body)
    endL = ellipse_pts(x0, cy, rad * 0.33, rad, 60)
    endR = ellipse_pts(x1, cy, rad * 0.33, rad, 60)
    bm = np.maximum(bm, np.maximum(poly_mask(endL), poly_mask(endR)))
    shade = lin_grad_y(cy - rad, cy + rad)
    hl = np.exp(-((np.arange(H, dtype=np.float32)[:, None] - (cy - rad * 0.45)) / (rad * 0.18)) ** 2)
    pcol = np.array([226, 204, 160], np.float32)
    tex = 0.92 + 0.08 * vnoise(H, W, 5, rng)
    col = pcol[None, None, :] * (tex[..., None] * (1.03 - 0.14 * shade[..., None])) + 8 * hl[..., None]   # Recenzja 618: cien robi pioro, nie gradient
    rgb[:] = rgb * (1 - bm[..., None]) + col * bm[..., None]
    alpha[:] = np.maximum(alpha, bm)
    # kontur walca
    ink.line([(x0, cy - rad), (x1, cy - rad)], w=2.6)
    ink.line([(x0, cy + rad), (x1, cy + rad)], w=2.8)
    ink.line(ellipse_pts(x1, cy, rad * 0.33, rad, 60), w=2.2)
    ink.line(ellipse_pts(x0, cy, rad * 0.33, rad, 60, math.pi / 2, math.pi * 1.5), w=2.2)
    # spirala zwinietego pergaminu na prawym koncu (widoczny przekroj)
    sp = []
    for i in range(160):
        t = i / 159
        a = t * 5.2 * math.pi
        rr = (0.18 + 0.82 * t) * rad * 0.92
        sp.append((x1 + math.cos(a) * rr * 0.33, cy + math.sin(a) * rr))
    ink.line(sp, w=1.3, passes=1, amp=0.6)
    # kreskowanie dolnej polowy walca (cien)
    ink.hatch(bm * np.clip((shade - 0.45) * 1.9, 0, 1), 90, 4.2, w=1.2, val=200, cross=True)
    # Recenzja 618: gorna polowa - kreski wzdluz walca (kontur obly), rzadkie przy odblysku, gestsze przy gornej krawedzi i ku srodkowi
    top_m = bm * np.clip(np.abs(shade - 0.27) / 0.24, 0, 1) ** 0.8 * (shade < 0.6) * 0.85
    ink.hatch(top_m, 0, 5.2, w=1.0, val=175, amp=0.7, gaps=0.2)
    ink.hatch(bm * np.clip((0.12 - shade) / 0.12, 0, 1) * 0.8, 90, 4.6, w=1.0, val=160)   # krotkie kreski tuz pod gorna krawedzia
    # linie wzdluz walca (zwoje)
    for k in range(3):
        yy = cy + rad * (0.35 + 0.18 * k)
        ink.line([(x0 + u(20) + rng.uniform(0, u(40)), yy), (x1 - u(30) - rng.uniform(0, u(60)), yy + rng.uniform(-2, 2))], w=1.1, passes=1, soft=True, val=180)
    return bm


def wax_seal(rgb, alpha, ink, cx, cy, r, rng, grain):
    cx, cy, r = u(cx), u(cy), u(r)
    rgb[:], _ = ink.flush(rgb, grain)   # atrament pod spodem (walec, kartusze) - wstazki go przykrywaja
    # wstazki (za pieczecia)
    ribbon_col = np.array([122, 26, 24], np.float32)
    rib_masks = []
    for (ang, ln, wd, flip) in ((-0.32, 2.3, 0.34, 1), (0.10, 2.0, 0.32, -1)):
        bx, by = cx + r * 0.1 * flip, cy + r * 0.4
        dx, dy = math.sin(ang), math.cos(ang)
        ex, ey = bx + dx * r * ln, by + dy * r * ln
        nx, ny = -dy, dx
        hw = r * wd
        wave = r * 0.12
        pts = [(bx + nx * hw, by + ny * hw), (bx + (ex - bx) * 0.5 + nx * (hw + wave), by + (ey - by) * 0.5 + ny * (hw + wave)),
               (ex + nx * hw, ey + ny * hw), (ex - dx * hw * 1.1, ey - dy * hw * 1.1), (ex - nx * hw, ey - ny * hw),
               (bx + (ex - bx) * 0.5 - nx * (hw - wave), by + (ey - by) * 0.5 - ny * (hw - wave)), (bx - nx * hw, by - ny * hw)]
        m = poly_mask(pts)
        rib_masks.append((m, pts, (bx, by, ex, ey, nx, ny, hw)))
    for m, pts, g in rib_masks:
        sh = 0.75 + 0.35 * vnoise(H, W, 30, rng)
        rgb[:] = rgb * (1 - m[..., None]) + ribbon_col[None, None, :] * sh[..., None] * m[..., None]
        alpha[:] = np.maximum(alpha, m)
        ink.line(pts, w=2.2, closed=True)
        bx, by, ex, ey, nx, ny, hw = g
        ink.hatch(m * 0.85, math.degrees(math.atan2(ey - by, ex - bx)) + 30, 4.0, w=1.1, val=150)
        # faldy
        for f in (0.3, 0.62):
            fx, fy = bx + (ex - bx) * f, by + (ey - by) * f
            ink.line([(fx + nx * hw * 0.9, fy + ny * hw * 0.9), (fx - nx * hw * 0.6 + (ex - bx) * 0.05, fy - ny * hw * 0.6 + (ey - by) * 0.05)], w=1.3, passes=1)
    rgb[:], _ = ink.flush(rgb, grain)   # kontury wstazek pod woskiem
    # wosk: wysokosc
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dx, dy = xx - cx, yy - cy
    ang = np.arctan2(dy, dx)
    d = np.sqrt(dx * dx + dy * dy)
    edge = np.ones_like(ang)
    for fq in range(2, 14):
        edge += rng.uniform(0.004, 0.05) / (1 + fq * 0.25) * np.sin(ang * fq + rng.uniform(0, 6.3))
    edge += 0.16 * np.exp(-((np.angle(np.exp(1j * (ang - 1.9)))) / 0.16) ** 2)   # wyciek wosku w dol
    edge += 0.10 * np.exp(-((np.angle(np.exp(1j * (ang + 2.6)))) / 0.12) ** 2)
    edge = r * edge
    rr = d / edge
    blob = np.clip((1 - rr) * r / 2.0, 0, 1)
    h = np.sqrt(np.clip(1 - np.clip(rr, 0, 1) ** 2, 0, 1)) * 0.9
    inner = np.clip((0.70 - d / r) * r / 2.0, 0, 1)
    h = h - inner * 0.35
    # obraczka z kropek
    ring_d = np.abs(d / r - 0.80)
    beads = (np.cos(ang * 28) * 0.5 + 0.5) * np.exp(-(ring_d / 0.035) ** 2)
    h += beads * 0.12
    # emblemat (Recenzja 618): prosta, czytelna tarcza z krokwia - wycisnieta (pole wglebione, obwodka i krokiew wypukle)
    shp = shield_outline(cx, cy - r * 0.44, r * 0.74, r * 0.88)
    shm = poly_mask(shp, 1.0)
    sh_in = poly_mask(shield_outline(cx, cy - r * 0.44 + r * 0.07, r * 0.58, r * 0.72), 1.0)
    chev = [(cx - r * 0.30, cy + r * 0.12), (cx, cy - r * 0.20), (cx + r * 0.30, cy + r * 0.12),
            (cx + r * 0.30, cy + r * 0.27), (cx, cy - r * 0.05), (cx - r * 0.30, cy + r * 0.27)]
    chm = poly_mask(chev, 1.0) * sh_in
    h += blur(shm, 1.4) * 0.30 - blur(sh_in, 1.4) * 0.22 + blur(chm, 1.2) * 0.30
    h += (vnoise(H, W, 6, rng) - 0.5) * 0.03
    h *= blob
    hb = blur(h, 1.5) * r * 0.35
    gy, gx = np.gradient(hb)
    nz = np.ones_like(gx)
    nl = np.sqrt(gx * gx + gy * gy + nz)
    L = np.array([-0.55, -0.65, 0.75])
    L /= np.linalg.norm(L)
    sh = (-gx * L[0] - gy * L[1] + nz * L[2]) / nl
    base = np.array([146, 32, 26], np.float32)   # Recenzja 618: wosk matowy, ciemniejszy, bez polysku
    col = base[None, None, :] * (0.62 + 0.42 * np.clip(sh, 0, 1)[..., None]) * (0.92 + 0.08 * grain[..., None])
    spec = np.clip(sh, 0, 1) ** 10 * 22
    col += spec[..., None] * np.array([1.0, 0.85, 0.8], np.float32)
    col = np.clip(col, 0, 255)
    rgb[:] = rgb * (1 - blob[..., None]) + col * blob[..., None]
    alpha[:] = np.maximum(alpha, blob)
    # cien pieczeci na papierze (pod nia, lekko w prawo-dol)
    edge_pts = [(cx + edge[int(np.clip(cy + math.sin(a) * r, 0, H - 1)), int(np.clip(cx + math.cos(a) * r, 0, W - 1))] * math.cos(a),
                 cy + edge[int(np.clip(cy + math.sin(a) * r, 0, H - 1)), int(np.clip(cx + math.cos(a) * r, 0, W - 1))] * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 140)]
    ink.line(edge_pts, w=2.0, passes=1, amp=0.6)
    # kreskowanie po stronie cienia
    ink.hatch(blob * np.clip((xx - cx + (yy - cy)) / (r * 1.6), 0, 1) * 0.9, 40, 4.0, w=1.0, val=170, cross=True)
    # znak obrysowany piorem (jak rysunek, nie render)
    ink.line(shp, w=1.6, closed=True, passes=1, amp=0.5)
    ink.line(chev, w=1.4, closed=True, passes=1, amp=0.4)
    ink.hatch(sh_in * (1 - chm) * 0.6, 135, 3.6, w=0.9, val=140)
    ink.line(ellipse_pts(cx, cy, r * 0.80 - u(3), r * 0.80 - u(3), 90), w=1.1, passes=1, amp=0.5, soft=True, val=170)
    return blob


def style_scroll(out_dir):
    rng = np.random.default_rng(6184)
    ink = Ink(rng)
    sheet = ragged_rect(u(94), u(60), u(806), u(985), u(4.0), u(1.0), rng, scale=12)
    rgb, grain = parchment(rng, sheet, edge_r=60, edge_k=1.3)
    alpha = sheet.copy()
    # cien pod gornym walcem i nad dolnym (zawijanie kartki)
    under_top = np.exp(-np.clip(np.arange(H, dtype=np.float32)[:, None] - u(78), 0, None) / u(16)) * (np.arange(H)[:, None] > u(60))
    under_bot = np.exp(-np.clip(u(962) - np.arange(H, dtype=np.float32)[:, None], 0, None) / u(12)) * (np.arange(H)[:, None] < u(985))
    sh = np.broadcast_to(np.clip(under_top * 0.55 + under_bot * 0.45, 0, 1), (H, W)) * sheet
    rgb = rgb * (1 - sh[..., None] * 0.45)
    ink.hatch(sheet * np.broadcast_to(np.clip(under_top * 1.3 - 0.15, 0, 1), (H, W)), 80, 4.6, w=1.0, val=150)
    # krawedzie kartki - lekki kontur olowkiem (tylko boki)
    # walce
    roller(rgb, ink, alpha, 52, 72, 828, 30, rng, grain, top=True)
    roller(rgb, ink, alpha, 992, 72, 828, 28, rng, grain, top=False)
    # ozdobnik pod podtytulem, kartusze przyciskow
    flourish(ink, TOP_SCROLL + 98)
    button_frames(ink)
    # pieczec
    wax_seal(rgb, alpha, ink, 752, 900, 50, rng, grain)
    ia = ink.alpha(grain)
    rgb = apply_ink(rgb, ia)
    alpha = np.maximum(alpha, ia * (alpha > 0.5))
    shadow = drop_shadow(alpha, off=(u(6), u(9)), r=u(9), k=0.6)
    img = compose(rgb, alpha, shadow)
    p = os.path.join(out_dir, 'raport618_scroll.png')
    save_png(img, p)
    return p


# ------------------------------------------------------------------ STYL 5: karta herbowa

def pennant(rgb, ink, pole_a, pole_b, length, rng, color, flip):
    """Proporzec na drzewcu: drzewce od pole_a (dol) do pole_b (gora, grot), proporzec z jaskolczym ogonem, falujacy."""
    ax, ay = u(pole_a[0]), u(pole_a[1])
    bx, by = u(pole_b[0]), u(pole_b[1])
    dx, dy = bx - ax, by - ay
    ln = math.hypot(dx, dy)
    ux, uy = dx / ln, dy / ln
    nx, ny = -uy, ux
    pw = u(3.2)
    pole = [(ax + nx * pw, ay + ny * pw), (bx + nx * pw, by + ny * pw), (bx - nx * pw, by - ny * pw), (ax - nx * pw, ay - ny * pw)]
    wood = poly_mask(pole)
    rgb[:] = wash(rgb, wood, (150, 100, 60), 0.75)
    ink.line(pole[:2], w=2.0)
    ink.line(pole[2:], w=2.0)
    # grot
    tip = [(bx + nx * u(6), by + ny * u(6)), (bx + ux * u(22), by + uy * u(22)), (bx - nx * u(6), by - ny * u(6))]
    ink.line(tip + [tip[0]], w=2.2)
    ink.hatch(poly_mask(tip) * 0.7, 30, 3.5, w=1.0, val=200)
    ink.line([(bx - ux * u(4) + nx * u(7), by - uy * u(4) + ny * u(7)), (bx - ux * u(4) - nx * u(7), by - uy * u(4) - ny * u(7))], w=2.4, passes=1)
    # proporzec - mocowanie przy grocie, leci w bok (flip: -1 w lewo, 1 w prawo), z falami
    L = u(length)
    hgt = u(56)
    sx = flip
    top0 = (bx - ux * u(10), by - uy * u(10))
    bot0 = (bx - ux * u(10) - ux * hgt, by - uy * u(10) - uy * hgt)
    upper, lower = [], []
    for i in range(41):
        t = i / 40
        wv = math.sin(t * math.pi * 2.2 + 0.3) * u(11) * t
        taper = 1 - 0.45 * t
        x_ = top0[0] + sx * L * t
        upper.append((x_, top0[1] + wv + u(10) * t))
        # dolna krawedz: przy drzewcu na drzewcu (ukos), dalej rownolegle do gornej
        xl = bot0[0] + (top0[0] - bot0[0]) * min(1.0, t * 3.0) + sx * L * t
        lower.append((xl, top0[1] + wv + u(10) * t + (bot0[1] - top0[1]) * taper))
    # jaskolczy ogon
    tx, ty_u = upper[-1]
    _, ty_l = lower[-1]
    mid = (tx - sx * u(26), (ty_u + ty_l) / 2)
    outline = upper + [mid] + lower[::-1]
    m = poly_mask(outline)
    rgb[:] = wash(rgb, m, color, 0.52, rng)
    # pas wzdluz proporca (druga barwa - jasniejsza)
    band = []
    for i in range(41):
        (x1_, y1_), (_, y2_) = upper[i], lower[i]
        band.append((x1_, y1_ + (y2_ - y1_) * 0.38))
    band2 = []
    for i in range(41):
        (x1_, y1_), (_, y2_) = upper[i], lower[i]
        band2.append((x1_, y1_ + (y2_ - y1_) * 0.62))
    bm = poly_mask(band[:38] + band2[:38][::-1])
    rgb[:] = wash(rgb, bm, (238, 214, 150), 0.55)
    ink.line(upper, w=2.4)
    ink.line(lower, w=2.4)
    ink.line([upper[-1], mid, lower[-1]], w=2.4)
    ink.line([upper[0], lower[0]], w=2.0, passes=1)
    ink.line(band[:38], w=1.2, passes=1)
    ink.line(band2[:38], w=1.2, passes=1)
    # cienie w dolinach fal - kreskowanie
    xs = np.arange(W, dtype=np.float32)[None, :]
    tt = np.clip((xs - top0[0]) * sx / L, 0, 1)
    shade = np.clip(-np.sin(tt * math.pi * 2.2 + 0.3 + math.pi / 2), 0, 1) * (tt > 0.05)
    ink.hatch(m * np.broadcast_to(shade, (H, W)) * 0.95, 70 if sx > 0 else 110, 4.0, w=1.1, val=190, cross=True)
    # Recenzja 618: caly plat cieniowany kreska wzdluz fal (olowek), a przy drzewcu i w ogonie gesciej
    ink.hatch(m * 0.55, 6 if sx > 0 else 174, 4.4, w=0.9, val=150, amp=0.8, gaps=0.25)
    near = np.clip(1 - tt * 3.0, 0, 1) + np.clip((tt - 0.8) * 4.0, 0, 1)
    ink.hatch(m * np.broadcast_to(near, (H, W)) * 0.8, 120 if sx > 0 else 60, 3.8, w=1.0, val=175)
    # faldy
    for t in (0.33, 0.78):
        i = int(t * 40)
        ink.line([upper[i], ((upper[i][0] + lower[i][0]) / 2 + sx * u(4), (upper[i][1] + lower[i][1]) / 2)], w=1.2, passes=1)


def frame_and_knots(rgb, ink, rng, grain, card, o=36, i_=47, kn=74, ks=86):
    # kn - srodek wezla od rogu karty, ks - rozmiar wezla (623a: karta waska ma mniejsze)
    x0, y0, x1, y1 = o, o, UW - o, UH - o
    a0, b0, a1, b1 = i_, i_, UW - i_, UH - i_
    gap = ks * 0.42
    # ramka: boki miedzy wezlami (zewnetrzna gruba, wewnetrzna cienka)
    for (xa, ya, xb, yb, w) in ((x0 + gap + kn - o, y0, x1 - gap - kn + o, y0, 3.0), (x0 + gap + kn - o, y1, x1 - gap - kn + o, y1, 3.0),
                                (x0, y0 + gap + kn - o, x0, y1 - gap - kn + o, 3.0), (x1, y0 + gap + kn - o, x1, y1 - gap - kn + o, 3.0),
                                (a0 + gap + kn - i_, b0, a1 - gap - kn + i_, b0, 1.6), (a0 + gap + kn - i_, b1, a1 - gap - kn + i_, b1, 1.6),
                                (a0, b0 + gap + kn - i_, a0, b1 - gap - kn + i_, 1.6), (a1, b0 + gap + kn - i_, a1, b1 - gap - kn + i_, 1.6)):
        ink.line([(u(xa), u(ya)), (u(xb), u(yb))], w=w, amp=1.4)
    # kropki miedzy liniami ramki
    pts = []
    for t in np.linspace(0, 1, max(12, int(46 * UW / 900))):
        xx = (x0 + gap + kn - o) + t * ((x1 - gap - kn + o) - (x0 + gap + kn - o))
        pts += [(u(xx), u((y0 + b0) / 2)), (u(xx), u((y1 + b1) / 2))]
    for t in np.linspace(0, 1, max(12, int(54 * UH / 1040))):
        yy = (y0 + gap + kn - o) + t * ((y1 - gap - kn + o) - (y0 + gap + kn - o))
        pts += [(u((x0 + a0) / 2), u(yy)), (u((x1 + a1) / 2), u(yy))]
    ink.dots(pts, r=1.5)
    # wezly w rogach
    layer = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for (cx, cy, rot) in ((kn, kn, 0.0), (UW - kn, kn, 0.4), (kn, UH - kn, 0.8), (UW - kn, UH - kn, 1.2)):
        knot(layer, u(cx), u(cy), u(ks), rng, p=3, q=4, rot=rot, fill=(176, 128, 62, 125))
        # kolko wokol wezla
        ink.line(ellipse_pts(u(cx), u(cy), u(ks * 0.56), u(ks * 0.56), 80), w=1.6, closed=False)
    return layer


def shield_outline(cx, top, w, h):
    pts = []
    hw = w / 2
    pts.append((cx - hw, top))
    pts.append((cx + hw, top))
    for i in range(1, 21):
        t = i / 20
        pts.append((cx + hw * (1 - t ** 2.0) ** 0.9 if t < 1 else cx, top + h * 0.45 + (h * 0.55) * t))
    for i in range(19, 0, -1):
        t = i / 20
        pts.append((cx - hw * (1 - t ** 2.0) ** 0.9, top + h * 0.45 + (h * 0.55) * t))
    return pts


def style_heraldic(out_dir, wolf, card5=False):
    """card5=True (619a): wspolna karta stylu 5 (Card5.cs, prefab ArmCard5.xml) - bez kartuszy przyciskow (przyciski 1-4 rysuje prefab), pliki card5_heraldic*.png."""
    rng = np.random.default_rng(6185 if wolf else 6186)
    ink = Ink(rng)
    card = ragged_rect(u(16), u(18), u(884), u(1022), u(1.6), u(1.6), rng, scale=12)
    # zagiety rog (prawy dolny) - lekko sciety
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    card *= np.clip((u(884 + 1022 - 30) - (xx + yy)) / 2.0, 0, 1)
    rgb, grain = parchment(np.random.default_rng(6185), card, light=(240, 226, 190), dark=(206, 172, 118), edge_r=55, edge_k=0.8)
    alpha = card.copy()
    ink.line([(u(884 - 30) + 2, u(1022)), (u(884), u(1022 - 30))], w=2.0, passes=1)
    knots = frame_and_knots(rgb, ink, rng, grain, card)
    # proporce na skrzyzowanych drzewcach za herbem
    pennant(rgb, ink, (432, 196), (296, 66), 150, rng, (176, 52, 40), -1)
    pennant(rgb, ink, (468, 196), (604, 66), 150, rng, (56, 84, 120), 1)
    cx = u(450)
    if wolf:
        # tarcza z lbem wilka (zapas, gdy gra nie da herbu)
        sh = shield_outline(cx, u(58), u(116), u(132))
        m = poly_mask(sh)
        rgb = rgb * (1 - m[..., None]) + np.array([236, 226, 200], np.float32) * m[..., None] * (0.97 + 0.03 * grain[..., None])
        rgb = wash(rgb, m, (205, 205, 200), 0.35)
        ink.line(sh, w=3.0, closed=True)
        ink.line(shield_outline(cx, u(63), u(106), u(122)), w=1.4, closed=True, passes=1)
        # drugie (dalsze) ucho za glowa
        ink.line([(cx - u(50) + u(90) * 0.66, u(72) + u(90) * 0.19), (cx - u(50) + u(90) * 0.75, u(72) + u(90) * 0.02),
                  (cx - u(50) + u(90) * 0.78, u(72) + u(90) * 0.24)], w=2.2)
        wm = draw_wolf(ink, cx - u(50), u(72), u(90), flip=False, rng=rng)
        rgb = wash(rgb, wm, (150, 150, 150), 0.55)
        # cien tarczy (kreski po prawej)
        ink.hatch(m * np.clip(lin_grad_x(cx + u(20), cx + u(58)), 0, 1) * 0.8, 80, 4.0, w=1.0, val=150)
    else:
        # drazek z galkami i sznurami - pod nim gra rysuje herb gracza (MaskedTextureWidget x 402..498, y 62..178)
        y = u(62)
        x0, x1 = u(392), u(508)
        rod = [(x0, y - u(3.5)), (x1, y - u(3.5)), (x1, y + u(3.5)), (x0, y + u(3.5))]
        rgb = wash(rgb, poly_mask(rod), (150, 100, 60), 0.8)
        ink.line(rod[:2], w=2.0)
        ink.line(rod[2:], w=2.0)
        for sx in (x0, x1):
            k = ellipse_pts(sx, y, u(6), u(6), 30)
            rgb = wash(rgb, poly_mask(k), (150, 100, 60), 0.8)
            ink.line(k, w=2.0)
        top = (cx, u(52))
        ink.line([(x0 + u(8), y), (cx - u(3), u(54)), top], w=1.6, passes=2)
        ink.line([(x1 - u(8), y), (cx + u(3), u(54)), top], w=1.6, passes=2)
        ink.line(ellipse_pts(cx, u(49), u(3.5), u(3.5), 20), w=1.8)
        # kutasy sznura
        for sx in (x0 - u(2), x1 + u(2)):
            ink.line([(sx, y + u(6)), (sx, y + u(40))], w=1.4, passes=1)
            for j in range(5):
                ink.line([(sx, y + u(36)), (sx - u(5) + j * u(2.5), y + u(54))], w=1.0, passes=1)
            ink.line(ellipse_pts(sx, y + u(37), u(3.5), u(3), 16), w=1.6, passes=1)
    flourish(ink, TOP_HERALD + 98)
    if not card5:
        button_frames(ink)
    rgb = paste_rgba(rgb, knots, grain)
    ia = ink.alpha(grain)
    rgb = apply_ink(rgb, ia)
    shadow = drop_shadow(alpha, off=(u(6), u(9)), r=u(9), k=0.6)
    img = compose(rgb, alpha, shadow)
    stem = 'card5_heraldic' if card5 else 'raport618_heraldic'
    p = os.path.join(out_dir, stem + ('_wolf.png' if wolf else '.png'))
    save_png(img, p)
    return p


def set_size(uw, uh):
    """623a: rozmiar karty w jednostkach okna (wszystkie funkcje czytaja UW/UH/W/H w chwili wywolania)."""
    global UW, UH, W, H
    UW, UH = uw, uh
    W, H = UW * S, UH * S


def style_heraldic_tall(out_dir, wolf):
    """623a: waska wysoka karta herbowa - menu jako karta po lewej (w miejscu menu gry). 500x880 jednostek (gra: 500 x 891, z paskiem spotkania 825).
    Polozenia, ktore musza sie zgadzac z CampCard5VM (tryb Left): drazek y 46, herb x 217..283, y 50..130, tytul y 140..176, podtytul 180..204,
    ozdobnik y 214, tresc y 226..800, x 42..458. Pliki card5_heraldic_tall(_wolf).png."""
    set_size(500, 880)
    try:
        rng = np.random.default_rng(6235 if wolf else 6236)
        ink = Ink(rng)
        card = ragged_rect(u(10), u(12), u(490), u(868), u(1.4), u(1.4), rng, scale=12)
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        card *= np.clip((u(490 + 868 - 24) - (xx + yy)) / 2.0, 0, 1)
        rgb, grain = parchment(np.random.default_rng(6235), card, light=(240, 226, 190), dark=(206, 172, 118), edge_r=40, edge_k=0.8)
        alpha = card.copy()
        ink.line([(u(490 - 24) + 2, u(868)), (u(490), u(868 - 24))], w=2.0, passes=1)
        knots = frame_and_knots(rgb, ink, rng, grain, card, o=24, i_=33, kn=50, ks=60)
        cx = u(250)
        pennant(rgb, ink, (236, 140), (154, 70), 56, rng, (176, 52, 40), -1)
        pennant(rgb, ink, (264, 140), (346, 70), 56, rng, (56, 84, 120), 1)
        if wolf:
            sh = shield_outline(cx, u(46), u(80), u(92))
            m = poly_mask(sh)
            rgb = rgb * (1 - m[..., None]) + np.array([236, 226, 200], np.float32) * m[..., None] * (0.97 + 0.03 * grain[..., None])
            rgb = wash(rgb, m, (205, 205, 200), 0.35)
            ink.line(sh, w=2.6, closed=True)
            ink.line(shield_outline(cx, u(50), u(72), u(84)), w=1.2, closed=True, passes=1)
            ink.line([(cx - u(34) + u(62) * 0.66, u(56) + u(62) * 0.19), (cx - u(34) + u(62) * 0.75, u(56) + u(62) * 0.02),
                      (cx - u(34) + u(62) * 0.78, u(56) + u(62) * 0.24)], w=2.0)
            wm = draw_wolf(ink, cx - u(34), u(56), u(62), flip=False, rng=rng)
            rgb = wash(rgb, wm, (150, 150, 150), 0.55)
            ink.hatch(m * np.clip(lin_grad_x(cx + u(14), cx + u(40)), 0, 1) * 0.8, 80, 4.0, w=1.0, val=150)
        else:
            y = u(46)
            x0, x1 = u(210), u(290)
            rod = [(x0, y - u(3)), (x1, y - u(3)), (x1, y + u(3)), (x0, y + u(3))]
            rgb = wash(rgb, poly_mask(rod), (150, 100, 60), 0.8)
            ink.line(rod[:2], w=1.8)
            ink.line(rod[2:], w=1.8)
            for sx in (x0, x1):
                k = ellipse_pts(sx, y, u(5), u(5), 30)
                rgb = wash(rgb, poly_mask(k), (150, 100, 60), 0.8)
                ink.line(k, w=1.8)
            top = (cx, u(36))
            ink.line([(x0 + u(6), y), (cx - u(3), u(38)), top], w=1.4, passes=2)
            ink.line([(x1 - u(6), y), (cx + u(3), u(38)), top], w=1.4, passes=2)
            ink.line(ellipse_pts(cx, u(33), u(3), u(3), 20), w=1.6)
            for sx in (x0 - u(2), x1 + u(2)):
                ink.line([(sx, y + u(5)), (sx, y + u(32))], w=1.3, passes=1)
                for j in range(5):
                    ink.line([(sx, y + u(29)), (sx - u(4) + j * u(2), y + u(44))], w=0.9, passes=1)
                ink.line(ellipse_pts(sx, y + u(30), u(3), u(2.6), 16), w=1.4, passes=1)
        flourish(ink, 214, half=110)
        rgb = paste_rgba(rgb, knots, grain)
        ia = ink.alpha(grain)
        rgb = apply_ink(rgb, ia)
        shadow = drop_shadow(alpha, off=(u(5), u(7)), r=u(7), k=0.6)
        img = compose(rgb, alpha, shadow)
        p = os.path.join(out_dir, 'card5_heraldic_tall' + ('_wolf.png' if wolf else '.png'))
        save_png(img, p)
        return p
    finally:
        set_size(900, 1040)


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(here, '..', '..', 'Armoury', 'Images', 'Raport618'))
    os.makedirs(out, exist_ok=True)
    only = sys.argv[2] if len(sys.argv) > 2 else 'all'
    done = []
    if only in ('all', 'scroll'):
        done.append(style_scroll(out))
    if only in ('all', 'heraldic'):
        done.append(style_heraldic(out, wolf=False))
    if only in ('all', 'wolf'):
        done.append(style_heraldic(out, wolf=True))
    if only == 'card5':
        # 619a: python -I tools/raport618/rysuj_raport618.py Armoury/Images/Card5 card5
        done.append(style_heraldic(out, wolf=False, card5=True))
        done.append(style_heraldic(out, wolf=True, card5=True))
    if only == 'card5tall':
        # 623a: python -I tools/raport618/rysuj_raport618.py Armoury/Images/Card5 card5tall
        done.append(style_heraldic_tall(out, wolf=False))
        done.append(style_heraldic_tall(out, wolf=True))
    for p in done:
        print(p, os.path.getsize(p))


if __name__ == '__main__':
    main()
