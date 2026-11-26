# -*- coding: utf-8 -*-
# 299r4-nowe-skorki: grafika rundy 4 dla Skin299New (kryt-r3 R3-29..R3-33). Wolane z nowe.py --r4 - zapis TYLKO tych obrazkow i ich wpisow w manifescie.
#   sw_row_on - wiersz wojen fabularnych ROT, wojna wlaczona (wybrany) BEZ szkarlatnej listwy z lewej (R3-32: czerwony pasek przy wierszu):
#               jasniejsza skora, mosiezna obwodka 2 j. i poswiata mosiadzu (747 x 65 j.).
# Rysowane w 4K (2 px = 1 j.), ziarna stale.


def build(nowe):
    """Slownik obrazkow rundy 4: nazwa -> (obraz RGBA, None, opis). nowe - modul nowe.py."""
    items = {}
    items['sw_row_on'] = (nowe.sw_row('selected', bar=False), None, 'wiersz wojen fabularnych ROT 747x65 j.: wybrany bez listwy wojny (299r4)')
    return items
