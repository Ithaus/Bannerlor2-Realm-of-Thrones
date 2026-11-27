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
# 299r2 (GL2, krytyczne - regresja R1): ramy gry maja PRZEZROCZYSTY zewnetrzny margines w brzegu 9-slice - pedzle i prefaby wysuwaja je
# Extend* na zewnatrz widgetu (frame_9 zwykle 18, Frame1_frame 3..32, subpage_slick_frame_9 11-12, slick 5-6, gold 7), a widoczny obrys gry
# wypada przy krawedzi widgetu. Nasza rama od krawedzi sprite'a wychodzila 11-20 px na zewnatrz: przykrywala Done/Cancel (Leaderboard,
# Recruitment, Manage) i podpisy HEIR/LEADER (portrety BK). Teraz obrys tylko w wewnetrznej czesci brzegu (box = margines przezroczysty),
# polozenie jak oryginal na zdjeciach -off: okienko tak/nie (frame_9) +14 px, Leaderboard/Manage/Recruitment (Frame1) +20 px, portret BK +11 px.
# 299r2b (recenzja pkt 6: ramy za cienkie, bez kutego charakteru): obrys 10-12 px zelaza z mosiezna listwa w wewnetrznej czesci brzegu,
# 9-slice szerszy niz gry (nine_px) - box (zewnetrzny margines jak oryginal) bez zmian, rama rosnie tylko do srodka widgetu
add('frame_9', 1, 'okna', 'nine', (R.frame, dict(border=18, style='iron', seed=1)), c=24, box=(14, 14, 14, 14), nine_px=(32, 32, 32, 32))
# 299r3 (R2-4): pole edycji (MCM, Banner W/H/X/Y, CustomBattle) - wglebienie z 1 px mosiadzu na ciemnym zelazie, srodek przezroczysty
add('frame_small_9', 1, 'okna', 'nine', (R.input_frame, dict(seed=2)), c=16)
# 299r1 (uwaga Jeffa: ostro w 4K): plotna 'full' w 2x - gra 3840x2160 przy skali UI 2, region = docelowe piksele 4K, ziarno i krata
# generowane w pelnej rozdzielczosci (cell_px x2 - ta sama wielkosc na ekranie); duze we wlasnych plikach (solo)
# 299r4 (R3-12): band=0 - gladka skora pod trescia; plotna 'full' sa rozciagane z widgetem (Army Management 3x), wiec pas pikowki
# rozlewal sie pod listy. Krate niesie rama (frame_9 / Frame1_frame), nie plotno.
add('StdAssets\\standart_popup', 1, 'okna', 'full', (R.canvas, dict(seed=11, cell_px=168, vign=0.40, band=0)), scale=2.0, solo=True)
add('StdAssets\\Popup\\canvas', 1, 'okna', 'full', (R.canvas, dict(seed=12, cell_px=168, vign=0.35, band=0)), scale=2.0, solo=True)
add('Frame1_frame', 1, 'okna', 'nine', (R.frame, dict(border=18, style='iron', seed=3)), c=24, box=(18, 18, 19, 20), nine_px=(36, 36, 37, 38))
add('Frame1_canvas', 1, 'okna', 'nine', (R.canvas, dict(seed=14, cell_px=84, vign=0.30, band=0)), c='full', solo=True)   # 299r1b: 2x, wlasny plik
add('Encyclopedia\\canvas', 1, 'okna', 'full', None, share='StdAssets\\standart_popup')
# 299r3 (R2-2): plyta Esc (kampania i misja) - gladka ciemna skora bez pikowki (band=0), rama zelazo+mosiadz ok. 11 px
# 299r3b (recenzja pkt 4): plyta Esc - rama zelazo 10 px + mosiadz 3 px (frame_px w px regionu 2x), przeszycie, kartusz na gornej krawedzi
add('SPGeneral\\EscapeMenu\\escape_panel', 1, 'okna', 'full', (R.esc_plate, dict(seed=16, frame_px=38, stitch_px=30)), scale=2.0, solo=True)
# 299r3 (R2-2): ramka Game Tips (EscapeMenu.GameTip, Extend 16) - czarny prostokat gry -> gladka skora w ramie zelazo+mosiadz z kutymi narozami
# 299r3b (recenzja pkt 3): srodek Game Tips ok. 360x160 px (pole 400 x 150-230 z Extend 16) - gladka skora prawie 1:1, bez slojow
add('esc_menu_frame_canvas_9', 1, 'okna', 'nine', (R.panel_framed, dict(border=16, seed=17)), c=(360, 160), optional=True)
add('SPGeneral\\GameMenu\\panel_frame', 1, 'okna', 'full', (R.canvas, dict(seed=17, cell_px=168, vign=0.35, frame_px=26, band=0)), scale=2.0, solo=True)
add('StdAssets\\game_menu_hinges', 1, 'okna', 'full', (R.hinge, dict(seed=18)), scale=1.0)
add('General\\TooltipHint\\tooltip_frame', 1, 'dymki', 'full', (R.tip_bar, dict(seed=19)), scale=1.0)
add('General\\TooltipHint\\tooltip_title_base', 1, 'dymki', 'hnine', (R.header_plate, dict(seed=20)), nine=[10, 10, 0, 0])
add('General\\TooltipHint\\tooltip_divider_simple', 1, 'dymki', 'full', (R.divider_h, dict(kind='single', seed=21)), scale=1.0)
add('General\\TooltipHint\\tooltip_divider_abovestats', 1, 'dymki', 'full', (R.divider_h, dict(kind='double', seed=22)), scale=1.0)
add('StdAssets\\Popup\\divider', 1, 'okna', 'full', (R.divider_h, dict(kind='double', seed=23, center=True)), scale=1.0)
add('SPGeneral\\dent_leftlist', 1, 'okna', 'full', (R.canvas, dict(seed=24, cell_px=168, vign=0.25, recess=True, scale=2.0, band=0)), scale=2.0, solo=True)
add('stone_texture_overlay', 1, 'faktura', 'full', (R.overlay_grain, dict(seed=25)), scale=0.5, solo=True)
add('stone_texture_continuous', 1, 'faktura', 'full', (R.overlay_grain, dict(seed=26)), scale=0.5, solo=True)
add('gold_frame_9', 1, 'okna', 'nine', (R.frame, dict(border=11, style='brass', seed=27)), c=16, box=(6, 6, 6, 7), nine_px=(17, 17, 17, 18))
add('slick_frame_9', 1, 'okna', 'nine', (R.frame, dict(border=11, style='iron', seed=28, caps=True)), c=16, box=(5, 5, 5, 6), nine_px=(16, 16, 16, 17))
add('subpage_slick_frame_9', 1, 'okna', 'nine', (R.frame, dict(border=11, style='iron', seed=29, caps=True)), c=16, box=(10, 11, 11, 11), nine_px=(21, 22, 22, 22))
add('rounded_frame_9', 1, 'neutralne', 'nine', (R.neutral_round, dict(border=8, ring=True, seed=30)), c=16)
add('rounded_canvas_9', 1, 'neutralne', 'nine', (R.neutral_round, dict(border=8, seed=31)), c=16)
# G1 (krytyczne): oryginal ma z lewej ok. 40 px przezroczystosci - pod nim pasek narzedzi edytora (losuj, cofnij, obrot, ubranie);
# MCM rysuje ten sam sprite odbity (lista modow) - pas wypada od strony srodka ekranu jak w grze. Studnia = wneka panelu gry.
# 299r1b: box 36 (zdjecia: oryginal widoczny od x~1250, pasek narzedzi konczy sie na x~1268 przy 1080p) - 7 przyciskow paska widocznych,
# bez szczeliny; w MCM (odbity) panel konczy sie ok. x 562 jak oryginal (~565). Bez wneki w grafice (inny uklad MCM - patrz cc_panel).
add('General\\CharacterCreation\\character_creation_panel', 1, 'okna', 'full', (R.cc_panel, dict(seed=32)), scale=2.0, solo=True,
    box=(36, 0, 0, 0))
add('text_box_9', 1, 'okna', 'nine', (R.input_well, dict(seed=33, rim='brass', rim_px=1.0, base='#2a1a0e')), c=32)
add('General\\CharacterCreation\\name_input_area', 1, 'okna', 'hnine', (R.input_well, dict(seed=34, rim='brass')), nine=[8, 8, 0, 0])
add('CharacterDeveloper\\SkillBackgrounds\\skill_card', 1, 'karty', 'full', (R.card, dict(seed=35)), scale=2.0)
add('CharacterDeveloper\\SkillBackgrounds\\skill_card_selection', 1, 'karty', 'full', (R.card, dict(state='selected', seed=36)), scale=2.0)

# ---------------------------------------------------------------- F2 przyciski
# 299r1 (krytyka A1 G3/G11/G15, C1 G1) - HIERARCHIA jednego zestawu B dla wszystkich wariantow gry/ROT (zielone, oliwkowe, czerwone):
#   GLOWNY (Done/Load/Accept/Confirm): czarne zelazo, jasny mosiadz 3.5 px + grawerowana linia mosiezna wewnatrz, 2 nity;
#   DRUGORZEDNY (Cancel/zwykly): ciemna skora #2c1b10, rant ciemnego brazu (mosiadz x0.68), 2 nity;
#   NISZCZACY (Delete/Back czerwony): matowy wosk #8a1a14, rant ciemnego zelaza, bez nitow i bez jasnego konturu.
# Napis gry jasny na wszystkich trzech (kontrast >= 4.5:1). Pieczec tylko akcja glowna ekranu (nie warstwa globalna).
# box (G11): przyciski popupow i DialogClose maja przezroczysty margines 6-8 px z bokow (oryginaly ROT tez) - sasiednie przyciski
# i rama nie stykaja sie (12-16 px odstepu), choc uklad gry kladzie widzety na styk.
# 299r1b (recenzja pkt 3-4): GLOWNY wyraznie jasniejszy (jasny mosiadz x1.38, pole zelaza x1.35 - blizej Done z makiety);
# Cancel wszedzie DRUGORZEDNY (skora), wosk tylko Delete/Leave
# 299r3 (R2-3): glowny na czarnym zelazie z cieplym odcieniem (szare pole Done wygladalo na wylaczone), mosiadz 3 px
# 299r3b (recenzja pkt 5): glowny byl ciemniejszy niz Cancel (mediany 37/27/19 vs 43/26/16) - jasniejsze pole czarnego zelaza i rant mosiadzu
# 299r4 (R3-10): Yes/No, Cancel/Done wygladaly tak samo (oba brazowe pola) - teraz rozny MATERIAL: glowny kute zelazo + jasny mosiadz
# 3 px (#ead6a2) z grawerowana linia; wtorny gladka skora + mosiadz 2 px (ciemniejszy); niszczacy matowy wosk #8a1a14.
PRI = dict(field='forged', rim='pale', rim_px=3.0, inner_line=True)
SEC = dict(field='leather', rim='brass', rim_px=2.0, rim_level=0.80, field_level=0.80)
# 299r3 (R2-3): niszczacy - Popup.Button.Base mnozy ColorFactor 1.1, rant ciemnego zelaza bez jasnej fazy (bialy kontur na zdjeciu)
DES = dict(field='wax', rim='darkiron', nail=False, level=1.0, rim_px=2.5)   # 299r4b (recenzja): srednia pola ok. #8a1a14 (bylo 0.78 = #65130f)
# 299r5 (R4-10): w grze Delete wychodzil ok. #971a14..#a6231b (jaskrawy) - level 1.0 (srednia #8a1a14 przy ColorFactor 1.1 pedzla), rant 2.5 px


def btn(name, kind, seed, state='normal', box=None, optional=False, **kw):
    d = dict({'P': PRI, 'S': SEC, 'D': DES}[kind])
    d.update(kw)
    d.update(seed=seed, state=state)
    add(name, 2, 'przyciski', 'hnine', (R.plate, d), nine='auto', box=box, optional=optional)


for nm, sd, st in (('main_button_regular', 41, 'normal'), ('main_button_regular_hover', 41, 'hover'),
                   ('main_button_regular_big', 42, 'normal'), ('main_button_regular_big_hover', 42, 'hover')):
    btn('General\\Button\\' + nm, 'S', sd, st, box=(6, 4, 6, 4))
btn('General\\Button\\main_button_done', 'P', 43, box=(6, 4, 6, 4))
btn('General\\Button\\main_button_done_hover', 'P', 43, 'hover', box=(6, 4, 6, 4))
btn('StdAssets\\Popup\\button_default', 'S', 44, box=(8, 3, 8, 3))
btn('StdAssets\\Popup\\button_default_hover', 'S', 44, 'hover', box=(8, 3, 8, 3))
btn('StdAssets\\Popup\\done_button', 'P', 45, box=(8, 3, 8, 3))
btn('StdAssets\\Popup\\done_button_hover', 'P', 45, 'hover', box=(8, 3, 8, 3))
add('done_button_9', 2, 'przyciski', 'nine', (R.plate, dict(PRI, seed=46, corner=16)), c=64, box=(8, 0, 8, 0))
add('done_button_hover_9', 2, 'przyciski', 'nine', (R.plate, dict(PRI, state='hover', seed=46, corner=16)), c=64, box=(8, 0, 8, 0))
add('button_default_9', 2, 'przyciski', 'nine', (R.plate, dict(SEC, seed=146, corner=16)), c=64, box=(8, 0, 8, 0), optional=True)
add('button_default_hover_9', 2, 'przyciski', 'nine', (R.plate, dict(SEC, state='hover', seed=146, corner=16)), c=64, box=(8, 0, 8, 0), optional=True)
btn('StdAssets\\standart_popup_button', 'P', 47, box=(8, 6, 8, 6))
btn('StdAssets\\Popup\\standart_popup_button_cancel', 'S', 48, box=(8, 6, 8, 6))
btn('StdAssets\\button_wide_flat', 'S', 49, box=(6, 4, 6, 4))
btn('StdAssets\\button_wide_hover_flat', 'S', 49, 'hover', box=(6, 4, 6, 4))
btn('SPGeneral\\SPScoreboard\\bottom_button', 'S', 50, box=(6, 4, 6, 4))
# Options / Encyclopedia / Clan / MCM (Standard.DialogCloseButtons): ROT rysuje zielony Done i oliwkowy Cancel w kamiennych barkach,
# widoczna czesc ok. 21-316 x 26-75 z 337x75 (zdjecie kampania-opcje-off)
btn('StdAssets\\main_button_done_below', 'P', 141, box=(24, 26, 24, 2), optional=True)
btn('StdAssets\\main_button_done_below_hover', 'P', 141, 'hover', box=(24, 26, 24, 2), optional=True)
btn('StdAssets\\main_button_regular_below', 'S', 142, box=(24, 26, 24, 2), optional=True)
btn('StdAssets\\main_button_regular_below_hover', 'S', 142, 'hover', box=(24, 26, 24, 2), optional=True)
btn('StdAssets\\triple_button_left', 'S', 143, box=(8, 4, 8, 4), optional=True)
btn('StdAssets\\triple_button_right', 'P', 144, box=(8, 4, 8, 4), optional=True)
btn('StdAssets\\triple_popup_button_left', 'S', 145, box=(8, 3, 8, 3), optional=True)
btn('StdAssets\\triple_popup_button_right', 'P', 146, box=(8, 3, 8, 3), optional=True)
btn('StdAssets\\single_button_bottom_canvas', 'P', 147, box=(10, 6, 10, 6), optional=True)
btn('StdAssets\\delete_button_regular', 'D', 148, box=(8, 4, 8, 4), optional=True)
btn('StdAssets\\delete_button_hovered', 'D', 148, 'hover', box=(8, 4, 8, 4), optional=True)
# 299r3 (R2-3): reszta zestawu B - Cancel ROT (ButtonBrush3), aktualizacja zapisu, reset (kuty medalion), rama rzedu przyciskow
btn('General\\Button\\button_cancel', 'S', 150, box=(6, 4, 6, 4), optional=True)
btn('General\\Button\\button_cancel_hover', 'S', 150, 'hover', box=(6, 4, 6, 4), optional=True)
btn('StdAssets\\update_save_button', 'P', 151, box=(8, 4, 8, 4), optional=True)
btn('StdAssets\\update_button_hovered', 'P', 151, 'hover', box=(8, 4, 8, 4), optional=True)
add('StdAssets\\triple_button_mid', 2, 'medaliony', 'full', (R.medal, dict(glyph='reset', seed=152, ring=0.12)), scale=2.0, box=(8, 2, 8, 2), optional=True)
add('StdAssets\\triple_popup_button_mid', 2, 'medaliony', 'full', (R.medal, dict(glyph='reset', seed=153, ring=0.12)), scale=2.0, box=(6, 2, 6, 2), optional=True)
add('StdAssets\\triple_button_frame', 2, 'przyciski', 'full', (R.shadow_band, dict(seed=154, a=0.40)), scale=1.0, optional=True)
add('StdAssets\\triple_popup_button_frame', 2, 'przyciski', 'full', (R.shadow_band, dict(seed=155, a=0.40)), scale=1.0, optional=True)
add('StdAssets\\rectangle_button', 2, 'male przyciski', 'full', (R.plate, dict(field='leather', shape='rrect', seed=156, nail=False, rim_px=2.0, corner=5)), scale=2.0, optional=True)
add('PartyScreen\\troop_upgrade_button_pressed', 2, 'male przyciski', 'full', (R.plate, dict(field='leather', shape='rrect', state='pressed', seed=64, nail=False, rim_px=2.0, corner=5)), scale=2.0, optional=True)
for i, nm in enumerate(('tournament_sort_button_1', 'tournament_sort_button_2', 'tournament_sort_button_4')):
    add('SPGeneral\\SPScoreboard\\' + nm, 3, 'naglowki', 'full', (R.col_header, dict(seed=157 + i)), scale=2.0, optional=True)
for nm, st in (('wide_rectangle_button_default', 'normal'), ('wide_rectangle_button_hovered', 'hover'), ('wide_rectangle_button_pressed', 'pressed')):
    btn('StdAssets\\' + nm, 'S', 149, st, box=(4, 2, 4, 2), optional=True, rim_px=2.5, corner=8)
# G14: X byl zlotym pierscieniem ~80 px wystajacym poza rame - widoczny medalion 44/84 (ok. 40 px na ekranie), srodek bez zmian
# (na narozu ramy), kute zelazo z cienkim mosieznym rantem; pole klikniecia gry bez zmian
add('StdAssets\\close_button', 2, 'medaliony', 'full', (R.medal, dict(glyph='x', seed=51, ring=0.10)), scale=2.0, box=(20, 20, 20, 20))
add('StdAssets\\close_button_hover', 2, 'medaliony', 'full', (R.medal, dict(glyph='x', state='hover', seed=51, ring=0.10)), scale=2.0, box=(20, 20, 20, 20))
add('StdAssets\\close_button_pressed', 2, 'medaliony', 'full', (R.medal, dict(glyph='x', state='pressed', seed=51, ring=0.10)), scale=2.0, box=(20, 20, 20, 20))
add('StdAssets\\leave_button', 2, 'medaliony', 'full', (R.medal, dict(glyph='door', seed=52)), scale=2.0)
# 299r5 (R4-13): Wstecz (Standard.BackButton 125x64 obok Done w edytorach) - przycisk WTORNY z grotem, ta sama wysokosc co Done
add('StdAssets\\prev_button', 2, 'przyciski', 'full', (R.plate_glyph, dict(SEC, glyph='left', seed=53, nail=False)), scale=2.0, box=(6, 2, 6, 2))
add('StdAssets\\prev_button_hover', 2, 'przyciski', 'full', (R.plate_glyph, dict(SEC, glyph='left', state='hover', seed=53, nail=False)), scale=2.0, box=(6, 2, 6, 2))
# 299r5 (R4-11): pole wyboru B - wglebiona skora w ramce mosiadzu 2 px, gruby ptaszek #ead6a2
add('StdAssets\\checkbox_empty', 2, 'przyciski', 'full', (R.check_box_b, dict(full=False, seed=54)), scale=2.0)
add('StdAssets\\checkbox_full', 2, 'przyciski', 'full', (R.check_box_b, dict(full=True, seed=54)), scale=2.0)
# 299r2 (GL8): pozostale pola wyboru gry w tym samym ksztalcie B - filtry kuzni (tiery) i encyklopedii byly czarnym kwadratem gry
add('Crafting\\checkbox_empty', 2, 'przyciski', 'full', None, share='StdAssets\\checkbox_empty', optional=True)
add('Crafting\\checkbox_full', 2, 'przyciski', 'full', None, share='StdAssets\\checkbox_full', optional=True)
add('Encyclopedia\\list_filters_checkbox', 2, 'przyciski', 'full', (R.check_box_b, dict(full=False, seed=154)), scale=2.0, box=(2, 2, 2, 2), optional=True)
add('Encyclopedia\\list_filters_checkbox_full', 2, 'przyciski', 'full', (R.check_box_b, dict(full=True, seed=154)), scale=2.0, box=(2, 2, 2, 2), optional=True)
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
# G10: jeden ksztalt zakladki w kazdym stanie (bez ukosu na skrajnych) - aktywna jasniejsza z mosiezna listwa
add('StdAssets\\page_button_left', 3, 'zakladki', 'hnine', (R.tab, dict(seed=72)), nine=[16, 16, 0, 0])
add('StdAssets\\page_button_left_selected', 3, 'zakladki', 'hnine', (R.tab, dict(state='selected', seed=72)), nine=[16, 16, 0, 0])
# G4: kartusz zamiast plaskiej oliwkowej tabliczki. Naglowek popupu (tabbar_popup 592x161): oryginal widoczny ok. 58..534 x 58..139 -
# kartusz w tej czesci (osadzony na gornej krawedzi ramy, uszy na koncach), reszta przezroczysta; konce nierozciagane (9-slice 100 px).
# Tytul ekranu / Search / nazwa (tabliczka 434x47): kartusz na cala wysokosc (pole wpisu tez ciemne - wglebienie B, nie przycisk).
# 299r2 (GL1, krytyczne - regresja R1): box (58, 58, 58, 20) kladl kartusz w wierszach 58..141, a prefaby kladzie tytul w wierszach ok. 53..63
# z 161 (bez odwrocenia: Recruitment/Army/TownManagement/TroopSelection - srodek tekstu H/2-22..25; z VerticalFlip="true": Leaderboard,
# CampaignOptions, BoardGame - srodek H/2+17..20, po odwroceniu tez 61..63). Oryginal ROT widoczny w wierszach ok. 17..106 (zdjecia -off).
# Kartusz B w wierszach 19..93 (74 px, srodek 56): tekst kazdego prefabu w srodku z >= 10 px marginesu, takze po odwroceniu; bez uszu
# (uszy u gory po VerticalFlip ladowaly na dole); w Manage kartusz konczy sie nad koszykiem.
# 299r2b (recenzja GL1): plytsze wklesle konce (notch 0.5) i romby tuz przy nich - romb konczy sie ok. 96 px od krawedzi sprite'a, w nierozciaganym
# koncu 9-slice (100 px); dlugi tytul (CampaignOptions, inne jezyki) ma caly rozciagany srodek bez ozdob
add('StdAssets\\tabbar_popup', 3, 'naglowki', 'hnine', (R.cartouche, dict(seed=73, ears=False, notch=0.5, rhomb_gap=8)), nine=[100, 100, 0, 0], box=(58, 19, 58, 68))
# 299r1b (recenzja pkt 6): tabliczka sluzy tez jako pole wpisu (Search, nazwa krolestwa, wybor postaci) - prosty wariant bez
# wkleslych koncow i rombow, tekst nie wejdzie na ozdobe; 9-slice 14 px (rama + linia grawerowana)
# 299r5 (R4-12): pole Search (SaveLoad.Search.Button) / tabliczka tytulu - wglebiona skora + 1 px mosiadzu (bylo jasne podwojne zloto
# z czarnym srodkiem); jasny tekst gry (#F9EAD2) czytelny, na kartuszu tabbar_long tytul lezy we wnece
add('StdAssets\\tabbar_long_namebox', 3, 'naglowki', 'hnine', (R.input_well, dict(seed=74, rim='brass', rim_px=1.0, base='#2e1c10')), nine=[14, 14, 0, 0])
add('StdAssets\\scroll_header', 3, 'naglowki', 'full', (R.plate, dict(field='iron', shape='rrect', seed=75, nail=False, rim_px=2.0, corner=4)), scale=2.0)
add('Clan\\header', 3, 'naglowki', 'hnine', (R.cartouche, dict(seed=76)), nine=[60, 60, 0, 0])
add('SPKingdom\\header_policies', 3, 'naglowki', 'hnine', None, share='Clan\\header')   # 299r1b: ten sam prostokat (pamiec)
# G5: naglowki kolumn Army Management - pas skory z mosiezna listwa i separatorem
for i, nm in enumerate(('header_gather_army_1', 'header_gather_army_2', 'header_gather_army_3', 'header_gather_army_4',
                        'header_gather_army_5', 'header_gather_army_6', 'header_gather_army_1_2')):
    add('ArmyManagement\\' + nm, 3, 'naglowki', 'full', (R.col_header, dict(seed=181 + i, last=(nm == 'header_gather_army_6'))), scale=2.0, optional=True)
add('Crafting\\header_button1', 3, 'naglowki', 'hnine', (R.plate, dict(field='leather', shape='rrect', seed=78, nail=False, corner=4)), nine=[10, 10, 0, 0])
add('Crafting\\header_button1_pressed', 3, 'naglowki', 'hnine', (R.plate, dict(field='leather', shape='rrect', state='pressed', seed=78, nail=False, corner=4)), nine=[10, 10, 0, 0])

# ---------------------------------------------------------------- F4 suwaki
# G2 (krytyczne): rama suwaka zaslaniala podpisy (Voice Pitch/Height/Weight/Build) - oryginal 400x65 jest widoczny tylko w pasie
# ok. 8..392 x 14..55 (reszta przezroczysta), wiec rama B w tym pasie: 2.5 px ciemnego zelaza + 1 px mosiadzu; wypelnienie matowe
# #a8833e; galka = waski kuty uchwyt 16x40 z 38x64 (tor + 4 px), reszta przezroczysta.
# 299r5 (R4-11): tor wglebiony (cien u gory, mosiezna warga u dolu), wypelnienie ochra #a8833e, uchwyt mosiezny
add('SPGeneral\\SPOptions\\standart_slider_canvas', 4, 'suwaki', 'hnine', (R.slider_bed, dict(seed=81)), nine=[16, 16, 0, 0], box=(0, 4, 0, 4))
add('SPGeneral\\SPOptions\\standart_slider_frame', 4, 'suwaki', 'hnine', (R.slider_frame_thin, dict(seed=82)), nine=[30, 30, 0, 0], box=(8, 14, 8, 10))
add('SPGeneral\\SPOptions\\standart_slider_fill', 4, 'suwaki', 'hnine', (R.slider_fill_matte, dict(seed=83)), nine=[12, 12, 0, 0], box=(0, 6, 0, 6))
add('SPGeneral\\SPOptions\\standart_slider_knob', 4, 'suwaki', 'full', (R.knob_forged, dict(seed=84)), scale=2.0, box=(11, 12, 11, 12))
add('SPGeneral\\SPOptions\\standart_slider_knob_hover', 4, 'suwaki', 'full', (R.knob_forged, dict(state='hover', seed=84)), scale=2.0, box=(11, 12, 11, 12))
# G5: ArrowSelector / dropdown ze strzalkami (opcje, MCM, opcje kampanii) - zamiast kamienia gry: pole jak wglebienie B, strzalki
# mosiezne na zelaznym klinie; oryginaly z przezroczystym marginesem (pole 331x65 widoczne ok. 15..316 x 14..51)
for nm, sd, wd in (('standart_dropdown_with_arrows_mid', 191, 331), ('standart_dropdown_with_arrows_mid_hover', 191, 331),
                   ('standart_dropdown_with_arrows_mid_small', 192, 220), ('standart_dropdown_with_arrows_mid_hover_small', 192, 220)):
    add('SPGeneral\\SPOptions\\' + nm, 4, 'selektory', 'hnine', (R.dropdown_plate, dict(seed=sd, state='hover' if 'hover' in nm else 'normal')),
        nine=[24, 24, 0, 0], box=(14, 14, 14, 14), optional=True)
for nm, gl, st in (('standart_dropdown_with_arrows_left', 'left', 'normal'), ('standart_dropdown_with_arrows_left_hover', 'left', 'hover'),
                   ('standart_dropdown_with_arrows_right', 'right', 'normal'), ('standart_dropdown_with_arrows_right_hover', 'right', 'hover')):
    add('SPGeneral\\SPOptions\\' + nm, 4, 'selektory', 'full', (R.arrow_plate, dict(glyph=gl, state=st, seed=193)), scale=2.0,
        box=(14, 16, 14, 16), optional=True)
# 299r3 (R2-4): zaznaczenie w liscie rozwijanej ochra (jasny tekst gry czytelny, kontrast > 4:1)
add('StdAssets\\dropdown_hover_flat', 4, 'selektory', 'hnine', (R.row, dict(state='ochre', seed=194)), nine=[8, 8, 0, 0], optional=True)
add('SPGeneral\\SPOptions\\standart_dropdown_extension', 4, 'selektory', 'full', (R.panel_framed, dict(border=10, seed=195)), scale=2.0, optional=True)
add('Crafting\\dropdown', 4, 'selektory', 'hnine', (R.dropdown_plate, dict(seed=196)), nine=[16, 16, 0, 0], optional=True)
add('role_selection_dropdown_canvas_9', 4, 'selektory', 'hnine', (R.dropdown_plate, dict(seed=197)), nine=[17, 17, 0, 0], optional=True)
add('StdAssets\\simple_dropdown_arrow_left', 4, 'selektory', 'full', (R.arrow_plate, dict(glyph='left', seed=198)), scale=2.0, box=(14, 16, 14, 16), optional=True)
add('StdAssets\\filters_checkbox', 2, 'przyciski', 'full', (R.check_box_b, dict(full=False, seed=199)), scale=3.0, optional=True)
add('StdAssets\\filters_checkbox_full', 2, 'przyciski', 'full', (R.check_box_b, dict(full=True, seed=199)), scale=3.0, optional=True)
# suwaki B: armia/barter (boxy), szyk (minimal), wyglad (property), paski przewijania gry
add('SPGeneral\\MapOverlay\\Army\\slider_boxy_canvas', 4, 'suwaki', 'hnine', (R.slider_bed, dict(seed=201)), nine=[14, 14, 0, 0], optional=True)
add('SPGeneral\\MapOverlay\\Army\\slider_boxy_fill', 4, 'suwaki', 'hnine', (R.slider_fill_matte, dict(seed=202)), nine=[8, 8, 0, 0], optional=True)
add('Barter\\slider_boxy_canvas', 4, 'suwaki', 'hnine', None, share='SPGeneral\\MapOverlay\\Army\\slider_boxy_canvas', optional=True)
add('Barter\\slider_boxy_fill', 4, 'suwaki', 'hnine', None, share='SPGeneral\\MapOverlay\\Army\\slider_boxy_fill', optional=True)
add('minimal_slider_bed_9', 4, 'suwaki', 'hnine', (R.slider_bed, dict(seed=203)), nine=[10, 10, 0, 0], optional=True)
add('minimal_slider_fill_9', 4, 'suwaki', 'hnine', (R.slider_fill_matte, dict(seed=204)), nine=[5, 5, 0, 0], optional=True)
add('StdAssets\\minimal_slider_knob', 4, 'suwaki', 'full', (R.knob_forged, dict(seed=205)), scale=3.0, optional=True)
add('FaceGen\\property_slider_knob', 4, 'suwaki', 'full', (R.knob_forged, dict(seed=206)), scale=3.0, optional=True)
add('slider_thin_horizontal_9', 4, 'suwaki', 'nine', (R.knob, dict(seed=207, rivet=False)), c=24, optional=True)
# 299r5 (R4-12): pasek przewijania B - waski tor 10 px z mosiezna warga, mosiezne groty na koncach, uchwyt pret 10 px (byly czarny pret 22 px
# i czarne kwadraciki: nadanie lenna, Upgrade, zadania, projekt wsi)
add('Scrollbar.Vertical.Handle', 4, 'suwaki', 'nine', (R.handle_v, dict(seed=208)), c=24, optional=True)
add('General\\Scrollbar.Vertical1\\scroller_bed', 4, 'suwaki', 'full', (R.track_v, dict(seed=209)), scale=1.0, box=(20, 20, 20, 20), optional=True)
add('General\\Scrollbar.Vertical1\\scroller_bed_noscroll', 4, 'suwaki', 'full', None, share='General\\Scrollbar.Vertical1\\scroller_bed', optional=True)
add('General\\Scrollbar.Vertical1\\scroller_stop_top', 4, 'suwaki', 'full', (R.track_cap, dict(seed=210, cap_px=28.0)), scale=2.0, box=(22, 22, 22, 22), optional=True)
add('General\\Scrollbar.Vertical1\\scroller_stop_bottom', 4, 'suwaki', 'full', None, share='General\\Scrollbar.Vertical1\\scroller_stop_top', optional=True)
# G5/G7: wiersze zapisow i naglowek kampanii (SaveLoad) - skora B z separatorem, wybrany z mosiezna listwa
add('SaveLoad\\load_tuple', 5, 'wiersze', 'hnine', (R.row, dict(seed=195)), nine=[8, 8, 0, 0], optional=True)
add('SaveLoad\\load_tuple_selected', 5, 'wiersze', 'hnine', (R.row, dict(state='selected', seed=195)), nine=[8, 8, 0, 0], optional=True)
add('SaveLoad\\load_collapser', 5, 'wiersze', 'hnine', None, share='Clan\\clan_collapser', optional=True)
# 299r2 (GL16): wiersze okienka z lista (MultiSelectionQueryPopup, Popup.SelectionElement.Tuple 447x65) byly czarnymi plytami gry z szara
# ramka - skora B z separatorem, wybrany z mosiezna listwa (jak wiersze zapisow); 2 px przezroczyste z bokow (odstep 5 px w liscie zostaje)
add('StdAssets\\Popup\\tuple', 5, 'wiersze', 'hnine', (R.row, dict(seed=198)), nine=[10, 10, 0, 0], box=(2, 1, 2, 1), optional=True)
add('StdAssets\\Popup\\tuple_selected', 5, 'wiersze', 'hnine', (R.row, dict(state='selected', seed=198)), nine=[10, 10, 0, 0], box=(2, 1, 2, 1), optional=True)
# 299r2 (GL8): zwykla lista rozwijana Opcji (standart_dropdown 400x65, ten sam profil co rama suwaka i ArrowSelector) - wglebienie B
add('SPGeneral\\SPOptions\\standart_dropdown', 4, 'selektory', 'hnine', (R.dropdown_plate, dict(seed=199)), nine=[24, 24, 0, 0],
    box=(14, 14, 14, 14), optional=True)
add('SPGeneral\\SPOptions\\standart_dropdown_hover', 4, 'selektory', 'hnine', (R.dropdown_plate, dict(seed=199, state='hover')), nine=[24, 24, 0, 0],
    box=(14, 14, 14, 14), optional=True)
add('scrollable_field_9', 5, 'wiersze', 'nine', (R.input_well, dict(seed=197, rim='brass', rim_px=1.0, base='#24170e')), c=32, optional=True)
add('slider_thin_vertical_9', 4, 'suwaki', 'nine', (R.knob, dict(seed=85, rivet=False)), c=24)
add('scrollbar_9', 4, 'suwaki', 'nine', (R.groove_b, dict(seed=86)), c=16)
add('scroll_button_9', 4, 'suwaki', 'nine', (R.scroll_handle, dict(seed=87, rad_px=5.5)), c=16)   # 299r5: mosiadz jak uchwyty suwakow
add('SPGeneral\\SPRecruitment\\slider_thin_bed_vertical', 4, 'suwaki', 'full', (R.divider_v, dict(seed=88)), scale=1.0)
# G6: MCM.Setting.Item mnozy sprite: Default #FFEBC1, Selected #FFC349 x1.3 (pomaranczowy zelek) - kolor wstepnie podzielony (tint)
add('mcm_entry', 4, 'wiersze', 'hnine', (R.row, dict(seed=89)), nine=[8, 8, 0, 0], tint=('#FFEBC1', 1.0))
# 299r1b (recenzja pkt 7): podzial czesciowy (wykladnik 0.5) - surowy sprite bez fioletu, inna barwa pedzla nie daje fioletu
# 299r3 (R2-7): wybrany mod - jasna skora ochry + mosiezna listwa z lewej; barwa pedzla podzielona w calosci (bez pomaranczowego blysku)
# 299r3b (recenzja pkt 6): jasny pergamin B + mosiezna listwa z lewej; GlobalSkin299.Ink zeruje barwe stylu Selected pedzla MCM.Setting.Item
# (Color bialy, ColorFactor 1) i daje ciemny napis (styl Selected pedzla MCM.Item.Name) - sprite bez podzialu barwa
add('mcm_entry_selected', 4, 'wiersze', 'hnine', (R.row, dict(state='mcmparch', seed=89)), nine=[8, 8, 0, 0])

# ---------------------------------------------------------------- F5 wiersze
add('Clan\\clan_tuple', 5, 'wiersze', 'hnine', (R.row, dict(seed=91)), nine=[8, 8, 0, 0])
add('Clan\\clan_tuple_selected', 5, 'wiersze', 'hnine', (R.row, dict(state='selected', seed=91)), nine=[8, 8, 0, 0])
add('Clan\\clan_tuple_tip', 5, 'wiersze', 'hnine', (R.row, dict(state='locked', seed=92)), nine=[8, 8, 0, 0])
add('Clan\\clan_collapser', 5, 'wiersze', 'hnine', (R.row, dict(band=True, seed=93)), nine=[8, 8, 0, 0])
# 299r1b: te same rozmiary gry i wyglad - wspolny prostokat atlasu (pamiec arkuszy 2x)
add('SPKingdom\\kingdom_tuple', 5, 'wiersze', 'hnine', None, share='Clan\\clan_tuple')
add('SPKingdom\\policy_collapser_default', 5, 'wiersze', 'hnine', None, share='Clan\\clan_collapser')
# 299r3 (R2-1, REGRESJA R2): sprite 523x140 rysowany z Extend 24/34/34/33 (Barter.Left/RightPanel.Toggle, prawy odbity) - nasz pelny
# prostokat wychodzil 34 px nad i pod wiersz i zakrywal Denars / przedmioty. Tresc tylko w czesci widocznej (box symetryczny 34 px z bokow = max Extend L/R:
# po odbiciu ten sam obrys), reszta przezroczysta; konce 9-slice obejmuja margines.
# 299r3b (recenzja pkt 7): ten sam sprite w lewym (Extend L24 R34) i odbity w prawym panelu - tylko box symetryczny daje ten sam obrys
# w obu; 29/29 = odchylka 5 px z kazdej strony (bylo 10 px z lewej)
add('Barter\\barter_collapser', 5, 'wiersze', 'hnine', (R.row, dict(band=True, seed=96)), nine=[44, 44, 0, 0], box=(29, 34, 29, 33))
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
btn('StdAssets\\standart_popup_button_hover', 'P', 47, 'hover', box=(8, 6, 8, 6), optional=True)
btn('StdAssets\\Popup\\standart_popup_button_cancel_hover', 'S', 48, 'hover', box=(8, 6, 8, 6), optional=True)
add('StdAssets\\leave_button_hover', 2, 'medaliony', 'full', (R.medal, dict(glyph='door', state='hover', seed=52)), scale=2.0, optional=True)
add('StdAssets\\plus_button_hover', 2, 'medaliony', 'full', (R.medal, dict(glyph='plus', state='hover', seed=59)), scale=1.25, optional=True)
add('StdAssets\\plus_button_pressed', 2, 'medaliony', 'full', (R.medal, dict(glyph='plus', state='pressed', seed=59)), scale=1.25, optional=True)
add('Crafting\\bottom_crafting_button_canvas_hover', 2, 'przyciski', 'hnine', (R.plate, dict(field='leather', state='hover', seed=60, shape='rrect', nail=False)), nine='auto', optional=True)
add('SPGeneral\\InventoryPartyExtension\\Extension\\dynamic_button_pressed', 2, 'male przyciski', 'full',
    (R.plate, dict(field='leather', shape='rrect', state='pressed', seed=63, nail=False, rim_px=2.0, corner=4)), scale=2.0, optional=True)
add('Clan\\clan_collapser_pressed', 5, 'wiersze', 'hnine', (R.row, dict(band=True, seed=93)), nine=[8, 8, 0, 0], optional=True)
add('Barter\\barter_collapser_hover', 5, 'wiersze', 'hnine', (R.row, dict(band=True, seed=96, tone=1.08)), nine=[44, 44, 0, 0], box=(29, 34, 29, 33), optional=True)
add('Barter\\barter_collapser_pressed', 5, 'wiersze', 'hnine', (R.row, dict(band=True, seed=96, tone=0.9)), nine=[44, 44, 0, 0], box=(29, 34, 29, 33), optional=True)

# ---------------------------------------------------------------- 299r3
# R2-5: wewnetrzne kamienne skrzynki werbunku ROT -> wglebiona gladka skora z mosiezna listwa; tabela rankingu turniejow na skorze
# 299r3b (recenzja pkt 8): w 1x listwa mosiadzu miekka w 4K - wlasny 9-slice (gra nie ma) w 2x: brzegi ostre, srodek gladkiej skory
# rozciagany ok. 2x rowno w obu osiach (c > 64 - wysokosc srodka z proporcji gry); pamiec jak 1x
add('SPGeneral\\SPRecruitment\\left_dent', 1, 'okna', 'nine', (R.dent_leather, dict(seed=261)), nine_px=(24, 24, 24, 24), c=520, optional=True)
add('SPGeneral\\SPRecruitment\\right_dent', 1, 'okna', 'nine', (R.dent_leather, dict(seed=262)), nine_px=(24, 24, 24, 24), c=200, optional=True)
add('SPGeneral\\SPScoreboard\\tournament_canvas', 1, 'okna', 'nine', (R.canvas, dict(seed=263, cell_px=84, vign=0.30, band=0, frame_px=8)),
    nine_px=(24, 24, 24, 24), c=380, optional=True)
# R2-7: kamienny luk z zawijasami za tabliczka tytulu (Options, MCM, zapis; odwrocony = belka statystyk zapisu) i pas naglowka
# 299r3b (recenzja pkt 6): kartusz za tabliczka tytulu (namebox 434x47 w wierszach ok. 32-79 luku, srodek x) - wklesle konce z rombami po bokach napisu
# 299r4 (R3-14): luk (skosne boki, lukowaty dol) zastapiony prostym kartuszem B - skora w ramie zelazo + mosiadz, wklesle konce
# z rombami i uszami; tabliczka napisu gry (tabbar_long_namebox 434x47, wiersze ok. 32-79) lezy na srodku kartusza
add('StdAssets\\tabbar_long', 3, 'naglowki', 'full', (R.title_band, dict(seed=264)), scale=2.0, box=(70, 14, 70, 44), optional=True)
add('StdAssets\\top_header', 3, 'naglowki', 'full', (R.top_band, dict(seed=265)), scale=2.0, solo=True, optional=True)
# R2-8: zwoj powiadomien (GameNotification) - pergamin B z mosiezna listwa; GlobalSkin299.Ink wylacza nakladke papieru i przyciemnienie 0.45
# 299r3b (recenzja pkt 2): srodek 460 px (byl 16) - zwoj 600-1020 px szeroki ma srodek 40-460 px, czyli sciskany albo 1:1, nigdy
# rozciagany (bez smug i szwow); pelne 1185 w 2x nie miesci sie w arkuszu 2048
add('notification_popup_9', 1, 'dymki', 'nine', (R.scroll_parch, dict(seed=266)), c=(460, 14), optional=True)
# R2-6: Banner Builder / edytor herbu (Panel.* mnozy ColorFactor 0.6 i nakladke - wypelnienie jasniejsze)
add('panel_background_9', 1, 'okna', 'nine', (R.panel_framed, dict(border=22, seed=267, fill_level=1.55)), c=360, optional=True)   # 299r3b: srodek 360 (byl 64 - sloje)
add('panel_dent_9', 1, 'okna', 'nine', (R.well_framed, dict(seed=268, rim='brass', fill='leather', fill_level=1.5)), c=300, optional=True)
# 299r5 (R4-13): kafel godla - ciemna skora w ramce mosiadzu 2 px (jasny symbol gry >= 4.5:1; byl jasny krem - symbole niewidoczne)
add('General\\CharacterCreation\\facegen_card', 5, 'karty', 'full', (R.tile_dark, dict(seed=269)), scale=2.0, box=(10, 10, 10, 10), optional=True)
# 299r4 (R3-13): zaznaczona warstwa / karta - pergamin + listwa mosiezna 4 px (GlobalSkin299.Ink zeruje barwienie pedzla FaceGen.Card)
# 299r5 (R4-13): zaznaczony kafel - jasniejsza skora, listwa mosiadzu 4 px, cieple swiatlo (pergamin zjadal jasny symbol gry - kontrast < 1.5:1)
add('General\\CharacterCreation\\facegen_card_selected', 5, 'karty', 'full', (R.tile_dark, dict(seed=270, state='selected')), scale=2.0, box=(14, 14, 14, 14), optional=True)
add('General\\CharacterCreation\\character_creation_panel_extension', 1, 'okna', 'full', (R.ext_strip, dict(seed=321)), scale=2.0, optional=True)
add('General\\CharacterCreation\\color_box', 5, 'karty', 'full', (R.swatch, dict(seed=271)), scale=2.0, optional=True)
# 299r5 (R4-13): zaznaczona probka - mosiadz 2 px z ciemna obwodka 1 px po obu stronach (widoczna na jasnej i ciemnej probce)
add('General\\CharacterCreation\\color_box_selection', 5, 'karty', 'full', (R.swatch_ring, dict(seed=272, px=2.0)), scale=2.0, box=(2, 2, 2, 2), optional=True)
# lista rozwijana 'Background' Banner Buildera: sprite'y gry z 'banner' w nazwie sa wykluczone w G0 - nasze wersje 'own',
# podpina je GlobalSkin299.Ink (SpriteRemap) na warstwach pedzla Collapsible.ButtonBrush
add('Arm299\\collapsible_expanded', 4, 'selektory', 'hnine', (R.plate, dict(field='dark', rim='brass', shape='rrect', seed=273, nail=False, rim_px=2.0, corner=4)), nine=[25, 25, 0, 0], own=(92, 53, (25, 25, 0, 0)))
add('Arm299\\collapsible_collapsed', 4, 'selektory', 'hnine', (R.plate, dict(field='dark', rim='bronze', shape='rrect', seed=273, nail=False, rim_px=2.0, corner=4)), nine=[25, 25, 0, 0], own=(92, 53, (25, 25, 0, 0)))
add('Arm299\\collapsible_pressed', 4, 'selektory', 'hnine', (R.plate, dict(field='dark', rim='brass', shape='rrect', state='pressed', seed=273, nail=False, rim_px=2.0, corner=4)), nine=[30, 30, 0, 0], own=(92, 53, (30, 30, 0, 0)))

# ---------------------------------------------------------------- 299r4: NAZWANE sprite'y B dla innych paczek (R3-10, R3-11, R3-15)
# GlobalSkin299.Ink wpisuje je do SpriteData pod tymi nazwami (zawsze - przy Off wskazuja oryginal gry) i sklada z nich pedzle
# Arm299.Button.Primary / .Secondary / .Destructive / .Disabled, Arm299.Button.Text, Arm299.Field, Arm299.Dropdown, Arm299.Checkbox(.Full),
# Arm299.Scrollbar.Handle / .Bed, Arm299.Bubble, Arm299.Scroll (opis w CHANGELOG).
for nm, kind, st in (('btn_primary', 'P', 'normal'), ('btn_primary_hover', 'P', 'hover'), ('btn_primary_pressed', 'P', 'pressed'),
                     ('btn_secondary', 'S', 'normal'), ('btn_secondary_hover', 'S', 'hover'), ('btn_secondary_pressed', 'S', 'pressed'),
                     ('btn_destructive', 'D', 'normal'), ('btn_destructive_hover', 'D', 'hover'), ('btn_destructive_pressed', 'D', 'pressed'),
                     ):
    d = dict({'P': PRI, 'S': SEC, 'D': DES}[kind])
    d.update(seed=401 + ('PSD'.index(kind)), state=st)
    add('Arm299\\' + nm, 2, 'nazwane', 'hnine', (R.plate, d), nine=[40, 40, 0, 0], own=(300, 64, (40, 40, 0, 0)))
# 299r5 (R4-10): nieaktywny - matowa wyblakla skora w plaskim rancie #6b5a40 2 px, bez nitow (napis #9a8a6a >= 3:1)
add('Arm299\\btn_disabled', 2, 'nazwane', 'hnine', (R.plate_disabled, dict(seed=404)), nine=[40, 40, 0, 0], own=(300, 64, (40, 40, 0, 0)))
add('Arm299\\field', 1, 'nazwane', 'nine', (R.input_well, dict(seed=411, rim='brass', rim_px=1.0, base='#2a1a0e')), c=32, own=(48, 48, (8, 8, 8, 8)), nine_px=(8, 8, 8, 8))
add('Arm299\\dropdown', 4, 'nazwane', 'hnine', (R.dropdown_plate, dict(seed=412, arrow=True)), nine=[16, 16, 0, 0], own=(240, 40, (16, 16, 0, 0)))
add('Arm299\\dropdown_hover', 4, 'nazwane', 'hnine', (R.dropdown_plate, dict(seed=412, state='hover', arrow=True)), nine=[16, 16, 0, 0], own=(240, 40, (16, 16, 0, 0)))
add('Arm299\\check_empty', 2, 'nazwane', 'full', (R.check_box_b, dict(full=False, seed=413, box_px=40)), scale=2.0, own=(24, 24, ()))
add('Arm299\\check_full', 2, 'nazwane', 'full', (R.check_box_b, dict(full=True, seed=413, box_px=40)), scale=2.0, own=(24, 24, ()))
add('Arm299\\scroll_handle', 4, 'nazwane', 'nine', (R.scroll_handle, dict(seed=414)), c=8, own=(12, 24, (5, 5, 8, 8)), nine_px=(5, 5, 8, 8))
add('Arm299\\scroll_handle_hover', 4, 'nazwane', 'nine', (R.scroll_handle, dict(seed=414, state='hover')), c=8, own=(12, 24, (5, 5, 8, 8)), nine_px=(5, 5, 8, 8))
add('Arm299\\scroll_bed', 4, 'nazwane', 'nine', (R.groove_b, dict(seed=415)), c=8, own=(10, 24, (4, 4, 8, 8)), nine_px=(4, 4, 8, 8))
add('Arm299\\bubble', 1, 'nazwane', 'nine', (R.bubble, dict(seed=416)), c=24, own=(64, 64, (20, 20, 20, 20)), nine_px=(20, 20, 20, 20))
add('Arm299\\scroll', 1, 'nazwane', 'nine', (R.scroll_parch, dict(seed=417)), c=(200, 14), own=(400, 100, (100, 100, 43, 43)), nine_px=(100, 100, 43, 43))
# 299r5 (R4-14): medalion portretu zwoju powiadomien (zelazo 3 px + mosiadz 2 px, wnetrze ciemniejszy pergamin) - pod portret gry
# (AnnouncerImageIdentifier 96x72 po NotifShape); 9-slice 24 px - wysokosc zwoju bez znieksztalcen
add('Arm299\\scroll_medal', 1, 'nazwane', 'nine', (R.scroll_medal, dict(seed=431)), c=(64, 40), own=(112, 88, (24, 24, 24, 24)), nine_px=(24, 24, 24, 24))

# ---------------------------------------------------------------- nasze (spoza SpriteData gry) - regula G2 tla paneli BlankWhiteSquare_9
add('Arm299\\panel_leather', 6, 'regula G2', 'nine', (R.panel_leather, dict(border=24, seed=131)), c=64, own=(160, 160, (24, 24, 24, 24)))

# swiadomie pominiete z list fal (do manifestu jako 'excluded' - log i audyt nie licza ich jako braku)
EXCLUDED = {
    'escape_menu_gradient_9': 'gradient barwiony na czarno w pedzlach - nieznany profil oryginalu, zostaje gry',
    'General\\CharacterCreation\\character_creation_scroll_gradient': 'cien konca listy (Encyclopedia.Scroll.Shadow) - zostaje gry',
    'StdAssets\\Popup\\canvas_gradient': 'gradient alfy (cien pasow, barwiony #000000 w NavalDLC PortUpgradePiece; skorki 624 Clan/Forge go chowaja) - '
                                           'nieprzezroczysta skora dalaby czarne pasy - zostaje gry',
}
