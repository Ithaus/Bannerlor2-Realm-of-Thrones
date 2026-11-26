# -*- coding: utf-8 -*-
"""299-globalna: lista sprite'ow gry podmienianych przez GlobalSkin299 (6 fal z b299/globalna.md) i sposob rysowania kazdego.

Pola wpisu:
  name   - nazwa sprite'a gry (SpriteData.Sprites), jak w XML (backslash);
  wave   - fala 1..6 (MCM GlobalSkin299: fale 1 / 1-2 / 1-4 / calosc);
  group  - grupa do logu i podgladu;
  mode   - 'nine'  : 9-slice gry zostaje (te same brzegi w px), region zwarty: brzegi + srodek 'c' px;
           'hnine' : sprite gry bez 9-slice dostaje 9-slice poziomy [l, r, 0, 0] (konce przycisku/wiersza nie rozciagane),
                     region = szerokosc gry (albo zwarta 'rw'), wysokosc gry;
           'full'  : bez 9-slice, region = rozmiar gry x 'scale' (UV rozciaga sie na rozmiar widzetu jak w grze);
  draw   - (funkcja z rysuj.py, argumenty); funkcja dostaje (w, h) regionu jako pierwsze dwa argumenty;
  share  - nazwa innego wpisu o tym samym rozmiarze gry: ten sam prostokat atlasu (bez drugiej kopii w pamieci);
  solo   - wlasny plik atlasu, w ktorym sprite jest JEDYNY (rozmiar pliku = rozmiar regionu): nakladki OverlaySprite - BrushRenderer
           bierze overlaySprite.Texture (caly arkusz, bez UV czesci) i kafelkuje go w rozmiarze sprite'a;
  own    - (w, h, nine) dla naszych sprite'ow spoza gry (Arm299\\...) - nie przepinane w SpriteData, uzywa ich kod (regula G2);
  px     - rozmiar w grze (w, h) i 'nine9' (9-slice gry) - kontrola z SpriteData.xml modulow przy generowaniu.
Sprite'y barwione kolorem w prefabach/pedzlach maja wersje neutralne (neutral_round) - kolor nadaje gra.
Swiadomie POMINIETE (wykluczenia - patrz EXCLUDED): czcionki, BlankWhite*, ikony, herby, portrety; z fal: escape_menu_gradient_9 (gradient
barwiony na czarno - nieznany profil), General\\CharacterCreation\\character_creation_scroll_gradient (cien konca listy).
"""
import rysuj as R

# (name, wave, group, mode, opts, draw)
S = []


def add(name, wave, group, mode, draw, **opts):
    S.append(dict(name=name, wave=wave, group=group, mode=mode, draw=draw, **opts))


# ---------------------------------------------------------------- F1 okna
add('frame_9', 1, 'okna', 'nine', (R.frame, dict(border=27, style='iron', seed=1)), c=24)
add('frame_small_9', 1, 'okna', 'nine', (R.frame, dict(border=9, style='iron', seed=2)), c=16)
add('StdAssets\\standart_popup', 1, 'okna', 'full', (R.canvas, dict(seed=11, cell_px=84, vign=0.40)), scale=1.0)
add('StdAssets\\Popup\\canvas', 1, 'okna', 'full', (R.canvas, dict(seed=12, cell_px=84, vign=0.35)), scale=1.0)
add('Frame1_frame', 1, 'okna', 'nine', (R.frame, dict(border=28, style='iron', seed=3)), c=24)
add('Frame1_canvas', 1, 'okna', 'nine', (R.canvas, dict(seed=14, cell_px=84, vign=0.30)), c='full')
add('Encyclopedia\\canvas', 1, 'okna', 'full', None, share='StdAssets\\standart_popup')
add('SPGeneral\\EscapeMenu\\escape_panel', 1, 'okna', 'full', (R.canvas, dict(seed=16, cell_px=84, vign=0.35, frame_px=13)), scale=1.0)
add('SPGeneral\\GameMenu\\panel_frame', 1, 'okna', 'full', (R.canvas, dict(seed=17, cell_px=84, vign=0.35, frame_px=13)), scale=1.0)
add('StdAssets\\game_menu_hinges', 1, 'okna', 'full', (R.hinge, dict(seed=18)), scale=1.0)
add('General\\TooltipHint\\tooltip_frame', 1, 'dymki', 'full', (R.tip_bar, dict(seed=19)), scale=1.0)
add('General\\TooltipHint\\tooltip_title_base', 1, 'dymki', 'hnine', (R.header_plate, dict(seed=20)), nine=[10, 10, 0, 0])
add('General\\TooltipHint\\tooltip_divider_simple', 1, 'dymki', 'full', (R.divider_h, dict(kind='single', seed=21)), scale=1.0)
add('General\\TooltipHint\\tooltip_divider_abovestats', 1, 'dymki', 'full', (R.divider_h, dict(kind='double', seed=22)), scale=1.0)
add('StdAssets\\Popup\\divider', 1, 'okna', 'full', (R.divider_h, dict(kind='double', seed=23, center=True)), scale=1.0)
add('SPGeneral\\dent_leftlist', 1, 'okna', 'full', (R.canvas, dict(seed=24, cell_px=84, vign=0.25, recess=True)), scale=1.0)
add('stone_texture_overlay', 1, 'faktura', 'full', (R.overlay_grain, dict(seed=25)), scale=0.5, solo=True)
add('stone_texture_continuous', 1, 'faktura', 'full', (R.overlay_grain, dict(seed=26)), scale=0.5, solo=True)
add('gold_frame_9', 1, 'okna', 'nine', (R.frame, dict(border=13, style='brass', seed=27)), c=16)
add('slick_frame_9', 1, 'okna', 'nine', (R.frame, dict(border=10, style='iron', seed=28)), c=16)
add('subpage_slick_frame_9', 1, 'okna', 'nine', (R.frame, dict(border=14, style='iron', seed=29)), c=16)
add('rounded_frame_9', 1, 'neutralne', 'nine', (R.neutral_round, dict(border=8, ring=True, seed=30)), c=16)
add('rounded_canvas_9', 1, 'neutralne', 'nine', (R.neutral_round, dict(border=8, seed=31)), c=16)
add('General\\CharacterCreation\\character_creation_panel', 1, 'okna', 'full', (R.canvas, dict(seed=32, cell_px=84, vign=0.35, frame_px=12)), scale=1.0)
add('text_box_9', 1, 'okna', 'nine', (R.input_well, dict(seed=33)), c=32)
add('General\\CharacterCreation\\name_input_area', 1, 'okna', 'hnine', (R.input_well, dict(seed=34, rim='brass')), nine=[8, 8, 0, 0])
add('CharacterDeveloper\\SkillBackgrounds\\skill_card', 1, 'karty', 'full', (R.card, dict(seed=35)), scale=1.0)
add('CharacterDeveloper\\SkillBackgrounds\\skill_card_selection', 1, 'karty', 'full', (R.card, dict(state='selected', seed=36)), scale=1.0)

# ---------------------------------------------------------------- F2 przyciski
# Role (projekt-291 pkt 8 i rundy 293-29x): zwykly = skora; Done / zatwierdzenie okna = czarne zelazo z mosiezna obwodka i 2 nitami,
# BEZ pieczeci (pieczec tylko akcja glowna ekranu, np. Propose - tego warstwa globalna nie rozpoznaje); Cancel = ciemna czerwien
# lakieru w tym samym osmiokacie (runda 29x pkt 441/472/492: "CANCEL = wzorzec czerwonej akcji, ciemna czerwien"). Napis gry jasny -
# na zelazie i czerwieni czytelny (tabliczka z jasnego mosiadzu wymagalaby ciemnego napisu, a pedzle napisow sa wspolne).
for nm, sd, fld, st in (('main_button_regular', 41, 'leather', 'normal'), ('main_button_regular_hover', 41, 'leather', 'hover'),
                        ('main_button_regular_big', 42, 'leather', 'normal'), ('main_button_regular_big_hover', 42, 'leather', 'hover')):
    add('General\\Button\\' + nm, 2, 'przyciski', 'hnine', (R.plate, dict(field=fld, state=st, seed=sd)), nine='auto')
add('General\\Button\\main_button_done', 2, 'przyciski', 'hnine', (R.plate, dict(field='iron', seed=43)), nine='auto')
add('General\\Button\\main_button_done_hover', 2, 'przyciski', 'hnine', (R.plate, dict(field='iron', state='hover', seed=43)), nine='auto')
add('StdAssets\\Popup\\button_default', 2, 'przyciski', 'hnine', (R.plate, dict(field='leather', seed=44)), nine='auto')
add('StdAssets\\Popup\\button_default_hover', 2, 'przyciski', 'hnine', (R.plate, dict(field='leather', state='hover', seed=44)), nine='auto')
add('StdAssets\\Popup\\done_button', 2, 'przyciski', 'hnine', (R.plate, dict(field='iron', seed=45)), nine='auto')
add('StdAssets\\Popup\\done_button_hover', 2, 'przyciski', 'hnine', (R.plate, dict(field='iron', state='hover', seed=45)), nine='auto')
add('done_button_9', 2, 'przyciski', 'nine', (R.plate, dict(field='iron', seed=46, corner=16)), c=64)
add('done_button_hover_9', 2, 'przyciski', 'nine', (R.plate, dict(field='iron', state='hover', seed=46, corner=16)), c=64)
add('StdAssets\\standart_popup_button', 2, 'przyciski', 'hnine', (R.plate, dict(field='iron', seed=47)), nine='auto')
add('StdAssets\\Popup\\standart_popup_button_cancel', 2, 'przyciski', 'hnine', (R.plate, dict(field='red', seed=48, level=0.82)), nine='auto')
add('StdAssets\\button_wide_flat', 2, 'przyciski', 'hnine', (R.plate, dict(field='leather', seed=49)), nine='auto')
add('StdAssets\\button_wide_hover_flat', 2, 'przyciski', 'hnine', (R.plate, dict(field='leather', state='hover', seed=49)), nine='auto')
add('SPGeneral\\SPScoreboard\\bottom_button', 2, 'przyciski', 'hnine', (R.plate, dict(field='leather', seed=50)), nine='auto')
add('StdAssets\\close_button', 2, 'medaliony', 'full', (R.medal, dict(glyph='x', seed=51)), scale=2.0)
add('StdAssets\\close_button_hover', 2, 'medaliony', 'full', (R.medal, dict(glyph='x', state='hover', seed=51)), scale=2.0)
add('StdAssets\\close_button_pressed', 2, 'medaliony', 'full', (R.medal, dict(glyph='x', state='pressed', seed=51)), scale=2.0)
add('StdAssets\\leave_button', 2, 'medaliony', 'full', (R.medal, dict(glyph='door', seed=52)), scale=2.0)
add('StdAssets\\prev_button', 2, 'przyciski', 'full', (R.medal, dict(glyph='left', seed=53, field='leather')), scale=2.0)
add('StdAssets\\prev_button_hover', 2, 'przyciski', 'full', (R.medal, dict(glyph='left', state='hover', seed=53, field='leather')), scale=2.0)
add('StdAssets\\checkbox_empty', 2, 'przyciski', 'full', (R.check_box, dict(full=False, seed=54)), scale=2.0)
add('StdAssets\\checkbox_full', 2, 'przyciski', 'full', (R.check_box, dict(full=True, seed=54)), scale=2.0)
add('StdAssets\\arrow_little', 2, 'strzalki', 'full', (R.glyph_only, dict(glyph='left', seed=55)), scale=2.0)
add('StdAssets\\arrow_little_disabled', 2, 'strzalki', 'full', (R.glyph_only, dict(glyph='left', state='disabled', seed=55)), scale=2.0, optional=True)
add('StdAssets\\arrow_pointing_left', 2, 'strzalki', 'full', (R.glyph_only, dict(glyph='left', seed=56)), scale=2.0)
add('StdAssets\\arrow_thiqq_pointing_left', 2, 'strzalki', 'full', (R.glyph_only, dict(glyph='left', seed=57)), scale=2.0)
add('StdAssets\\expanded', 2, 'strzalki', 'full', (R.glyph_only, dict(glyph='down', seed=58)), scale=2.0)
add('StdAssets\\collapsed', 2, 'strzalki', 'full', (R.glyph_only, dict(glyph='right', seed=58)), scale=2.0)
add('StdAssets\\plus_button', 2, 'medaliony', 'full', (R.medal, dict(glyph='plus', seed=59)), scale=2.0)
add('Crafting\\bottom_crafting_button_canvas', 2, 'przyciski', 'hnine', (R.plate, dict(field='leather', seed=60, shape='rrect', nail=False)), nine='auto')
for nm, st, sd in (('done_button', 'normal', 61), ('done_pressed', 'pressed', 61), ('stock_button', 'normal', 62),
                   ('stock_button_pressed', 'pressed', 62), ('dynamic_button', 'normal', 63)):
    add('SPGeneral\\InventoryPartyExtension\\Extension\\' + nm, 2, 'male przyciski', 'full',
        (R.plate, dict(field='leather', shape='rrect', state=st, seed=sd, nail=False, rim_px=2.0, corner=4)), scale=2.0)
add('PartyScreen\\troop_upgrade_button_default', 2, 'male przyciski', 'full',
    (R.plate, dict(field='leather', shape='rrect', seed=64, nail=False, rim_px=2.0, corner=5)), scale=2.0)
add('General\\CharacterCreation\\character_creation_panel_extension_button', 2, 'male przyciski', 'full',
    (R.plate, dict(field='leather', shape='rrect', seed=65, nail=False, rim_px=2.0, corner=4)), scale=2.0)

# ---------------------------------------------------------------- F3 zakladki i naglowki
add('StdAssets\\page_button_center', 3, 'zakladki', 'hnine', (R.tab, dict(seed=71)), nine=[16, 16, 0, 0])
add('StdAssets\\page_button_center_selected', 3, 'zakladki', 'hnine', (R.tab, dict(state='selected', seed=71)), nine=[16, 16, 0, 0])
add('StdAssets\\page_button_left', 3, 'zakladki', 'hnine', (R.tab, dict(seed=72, slant=True)), nine=[30, 16, 0, 0])
add('StdAssets\\page_button_left_selected', 3, 'zakladki', 'hnine', (R.tab, dict(state='selected', seed=72, slant=True)), nine=[30, 16, 0, 0])
add('StdAssets\\tabbar_popup', 3, 'naglowki', 'hnine', (R.header_plate, dict(seed=73)), nine=[16, 16, 0, 0])   # tabliczka tytulu okien (encyklopedia, druzyna)
add('StdAssets\\tabbar_long_namebox', 3, 'naglowki', 'hnine', (R.header_plate, dict(seed=74)), nine=[12, 12, 0, 0])
add('StdAssets\\scroll_header', 3, 'naglowki', 'full', (R.plate, dict(field='iron', shape='rrect', seed=75, nail=False, rim_px=2.0, corner=4)), scale=2.0)
add('Clan\\header', 3, 'naglowki', 'hnine', (R.header_plate, dict(seed=76)), nine=[12, 12, 0, 0])
add('SPKingdom\\header_policies', 3, 'naglowki', 'hnine', (R.header_plate, dict(seed=77)), nine=[12, 12, 0, 0])
add('Crafting\\header_button1', 3, 'naglowki', 'hnine', (R.plate, dict(field='leather', shape='rrect', seed=78, nail=False, corner=4)), nine=[10, 10, 0, 0])
add('Crafting\\header_button1_pressed', 3, 'naglowki', 'hnine', (R.plate, dict(field='leather', shape='rrect', state='pressed', seed=78, nail=False, corner=4)), nine=[10, 10, 0, 0])

# ---------------------------------------------------------------- F4 suwaki
add('SPGeneral\\SPOptions\\standart_slider_canvas', 4, 'suwaki', 'hnine', (R.groove, dict(seed=81)), nine=[16, 16, 0, 0])
add('SPGeneral\\SPOptions\\standart_slider_frame', 4, 'suwaki', 'hnine', (R.slider_frame, dict(seed=82)), nine=[22, 22, 0, 0])
add('SPGeneral\\SPOptions\\standart_slider_fill', 4, 'suwaki', 'hnine', (R.slider_fill, dict(seed=83)), nine=[12, 12, 0, 0])
add('SPGeneral\\SPOptions\\standart_slider_knob', 4, 'suwaki', 'full', (R.knob, dict(seed=84)), scale=2.0)
add('SPGeneral\\SPOptions\\standart_slider_knob_hover', 4, 'suwaki', 'full', (R.knob, dict(state='hover', seed=84)), scale=2.0)
add('slider_thin_vertical_9', 4, 'suwaki', 'nine', (R.knob, dict(seed=85, rivet=False)), c=24)
add('scrollbar_9', 4, 'suwaki', 'nine', (R.groove, dict(seed=86)), c=16)
add('scroll_button_9', 4, 'suwaki', 'nine', (R.knob, dict(seed=87, rivet=False)), c=16)
add('SPGeneral\\SPRecruitment\\slider_thin_bed_vertical', 4, 'suwaki', 'full', (R.divider_v, dict(seed=88)), scale=1.0)
add('mcm_entry', 4, 'wiersze', 'hnine', (R.row, dict(seed=89)), nine=[8, 8, 0, 0])
add('mcm_entry_selected', 4, 'wiersze', 'hnine', (R.row, dict(state='selected', seed=89)), nine=[8, 8, 0, 0])

# ---------------------------------------------------------------- F5 wiersze
add('Clan\\clan_tuple', 5, 'wiersze', 'hnine', (R.row, dict(seed=91)), nine=[8, 8, 0, 0])
add('Clan\\clan_tuple_selected', 5, 'wiersze', 'hnine', (R.row, dict(state='selected', seed=91)), nine=[8, 8, 0, 0])
add('Clan\\clan_tuple_tip', 5, 'wiersze', 'hnine', (R.row, dict(state='locked', seed=92)), nine=[8, 8, 0, 0])
add('Clan\\clan_collapser', 5, 'wiersze', 'hnine', (R.row, dict(band=True, seed=93)), nine=[8, 8, 0, 0])
add('SPKingdom\\kingdom_tuple', 5, 'wiersze', 'hnine', (R.row, dict(seed=94)), nine=[8, 8, 0, 0])
add('SPKingdom\\policy_collapser_default', 5, 'wiersze', 'hnine', (R.row, dict(band=True, seed=95)), nine=[8, 8, 0, 0])
add('Barter\\barter_collapser', 5, 'wiersze', 'hnine', (R.row, dict(band=True, seed=96)), nine=[8, 8, 0, 0])
add('SPGeneral\\GameMenu\\troop_selection_card_default', 5, 'karty', 'full', (R.card, dict(seed=97)), scale=1.0)
add('SPGeneral\\GameMenu\\troop_selection_card_selected', 5, 'karty', 'full', (R.card, dict(state='selected', seed=97)), scale=1.0)
add('oob_slot_canvas_9', 5, 'wiersze', 'nine', (R.input_well, dict(seed=98)), c=10)
add('card_canvas_default_9', 5, 'neutralne', 'nine', (R.neutral_round, dict(border=15, seed=99)), c=16)

# ---------------------------------------------------------------- F6 podzialki
add('SPGeneral\\TownManagement\\horizontal_divider', 6, 'podzialki', 'full', (R.divider_h, dict(kind='double', seed=101)), scale=1.0)
add('GradientDivider_9', 6, 'neutralne', 'nine', (R.divider_h, dict(kind='single', seed=102, neutral=True)), c=24)
add('Clan\\divider_mid', 6, 'podzialki', 'full', (R.divider_h, dict(kind='single', seed=103)), scale=1.0)
add('Encyclopedia\\divider_vertical', 6, 'podzialki', 'full', (R.divider_v, dict(seed=104)), scale=1.0)
add('SPGeneral\\SPOptions\\options_divider_flat', 6, 'podzialki', 'full', (R.divider_h, dict(kind='single', seed=105)), scale=1.0)

# ---------------------------------------------------------------- stany uzupelniajace (komplet stanow - inaczej mruga styl gry; sprawdzone w SpriteData)
add('StdAssets\\standart_popup_button_hover', 2, 'przyciski', 'hnine', (R.plate, dict(field='iron', state='hover', seed=47)), nine='auto', optional=True)
add('StdAssets\\Popup\\standart_popup_button_cancel_hover', 2, 'przyciski', 'hnine', (R.plate, dict(field='red', state='hover', seed=48, level=0.82)), nine='auto', optional=True)
add('StdAssets\\leave_button_hover', 2, 'medaliony', 'full', (R.medal, dict(glyph='door', state='hover', seed=52)), scale=2.0, optional=True)
add('StdAssets\\plus_button_hover', 2, 'medaliony', 'full', (R.medal, dict(glyph='plus', state='hover', seed=59)), scale=1.25, optional=True)
add('StdAssets\\plus_button_pressed', 2, 'medaliony', 'full', (R.medal, dict(glyph='plus', state='pressed', seed=59)), scale=1.25, optional=True)
add('Crafting\\bottom_crafting_button_canvas_hover', 2, 'przyciski', 'hnine', (R.plate, dict(field='leather', state='hover', seed=60, shape='rrect', nail=False)), nine='auto', optional=True)
add('SPGeneral\\InventoryPartyExtension\\Extension\\dynamic_button_pressed', 2, 'male przyciski', 'full',
    (R.plate, dict(field='leather', shape='rrect', state='pressed', seed=63, nail=False, rim_px=2.0, corner=4)), scale=2.0, optional=True)
add('Clan\\clan_collapser_pressed', 5, 'wiersze', 'hnine', (R.row, dict(band=True, seed=93)), nine=[8, 8, 0, 0], optional=True)
add('Barter\\barter_collapser_hover', 5, 'wiersze', 'hnine', (R.row, dict(band=True, seed=96, tone=1.08)), nine=[8, 8, 0, 0], optional=True)
add('Barter\\barter_collapser_pressed', 5, 'wiersze', 'hnine', (R.row, dict(band=True, seed=96, tone=0.9)), nine=[8, 8, 0, 0], optional=True)

# ---------------------------------------------------------------- nasze (spoza SpriteData gry) - regula G2 tla paneli BlankWhiteSquare_9
add('Arm299\\panel_leather', 6, 'regula G2', 'nine', (R.panel_leather, dict(border=24, seed=131)), c=64, own=(160, 160, (24, 24, 24, 24)))

# swiadomie pominiete z list fal (do manifestu jako 'excluded' - log i audyt nie licza ich jako braku)
EXCLUDED = {
    'escape_menu_gradient_9': 'gradient barwiony na czarno w pedzlach - nieznany profil oryginalu, zostaje gry',
    'General\\CharacterCreation\\character_creation_scroll_gradient': 'cien konca listy (Encyclopedia.Scroll.Shadow) - zostaje gry',
    'StdAssets\\Popup\\canvas_gradient': 'gradient alfy (cien pasow, barwiony #000000 w NavalDLC PortUpgradePiece; skorki 624 Clan/Forge go chowaja) - '
                                           'nieprzezroczysta skora dalaby czarne pasy - zostaje gry',
}
