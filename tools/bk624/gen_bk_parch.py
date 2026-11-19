# -*- coding: utf-8 -*-
"""624m-e: kopie prefabow okien Banner Kings na pergaminie (Armoury/GUI/Prefabs/Arm624Bk*.xml).

Czyta oryginalne prefaby BK (tylko odczyt, folder gry), przepisuje je mechanicznie i zapisuje kopie z nazwami Arm624Bk*.
Wypisuje sumy SHA-256 (16 znakow) oryginalow - te same sumy sa w Armoury/src/BkParch624.cs (BkParch624.Sources); po aktualizacji
BK, ktora zmienia te pliki, BkParch624 sam wraca do okien BK. Wtedy: uruchomic ten skrypt na nowym BK, przejrzec roznice, przepisac
sumy do BkParch624.cs.

Uzycie:  python tools/bk624/gen_bk_parch.py ["<folder BannerKings.Redux/GUI/Prefabs>"]
"""
import hashlib
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..'))
OUT = os.path.join(REPO, 'Armoury', 'GUI', 'Prefabs')
BK_DEFAULT = r'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\BannerKings.Redux\GUI\Prefabs'

# prefab BK (sciezka wzgledna) -> nazwa naszej kopii
FILES = [
    ('PopulationWindow.xml', 'PopulationWindow'),
    ('Settlements/Management/OverviewPanel.xml', 'OverviewPanel'),
    ('Settlements/Management/EconomyPanel.xml', 'EconomyPanel'),
    ('Settlements/Management/DemesnePanel.xml', 'DemesnePanel'),
    ('Settlements/Management/MilitaryPanel.xml', 'MilitaryPanel'),
    ('Settlements/Management/ReligionPanel.xml', 'ReligionPanel'),
    ('Items/InformationElement.xml', 'InformationElement'),
    ('Items/CultureElement.xml', 'CultureElement'),
    ('Items/PopulationClassElement.xml', 'PopulationClassElement'),
    ('Settlements/TitlesWindow.xml', 'TitlesWindow'),
    ('Kingdom/Demesne/DemesneHierarchy.xml', 'DemesneHierarchy'),
    ('Items/TitleElement.xml', 'TitleElement'),
    ('Settlements/EstatesWindow.xml', 'EstatesWindow'),
    ('Innovation/CultureTabWindow.xml', 'CultureTabWindow'),
    ('Innovation/InnovationsTree.xml', 'InnovationsTree'),
    ('Innovation/InnovationElement.xml', 'InnovationElement'),
]
PREFIX = 'Arm624Bk'
RENAME = {n: PREFIX + n for _, n in FILES}

TEXT_TAGS = {'TextWidget', 'RichTextWidget', 'ChangeAmountTextWidget', 'AutoHideRichTextWidget'}
# pedzle napisow -> klon atramentem (BkParch624.InkBrushes, nazwa "Arm624Bk." + oryginal)
INK = {
    'Clan.Leader.Text', 'Clan.TabControl.Text', 'Encyclopedia.SubPage.Info.Text', 'Encyclopedia.SubPage.Title.Text',
    'Encyclopedia.SubPage.Header.Text', 'Encyclopedia.SubPage.Element.Name.Text', 'OverlayPopup.ButtonText',
    'TownManagement.Project.Name.Text', 'TownManagement.Description.Title.Text', 'TownManagement.Description.Value.Text',
    'Settlement.Property.PositiveChange.Text',
}
# pedzel, ktorego nie ma w grze (blad BK) -> nasz ciemnoczerwony
TEXT_SPECIAL = {'ClanFinance.NegativeChange': 'Arm624Bk.Negative'}
# napisy na wlasnym tle przycisku (zloty przycisk okna) - bez zmian
TEXT_KEEP = {'Popup.OkButton.Text'}

INK_COL = '#4A2E18'
PAPER_BASE = '#EFE3C2FF'
PAPER_SPRITE = 'arm_tip623_paper'

FRAME = ('<Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" IsEnabled="false" DoNotAcceptEvents="true">'
         '<Children>'
         '<Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="3" VerticalAlignment="Top" Sprite="BlankWhiteSquare_9" Color="' + INK_COL + 'E0" />'
         '<Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="3" VerticalAlignment="Bottom" Sprite="BlankWhiteSquare_9" Color="' + INK_COL + 'E0" />'
         '<Widget WidthSizePolicy="Fixed" SuggestedWidth="3" HeightSizePolicy="StretchToParent" HorizontalAlignment="Left" Sprite="BlankWhiteSquare_9" Color="' + INK_COL + 'E0" />'
         '<Widget WidthSizePolicy="Fixed" SuggestedWidth="3" HeightSizePolicy="StretchToParent" HorizontalAlignment="Right" Sprite="BlankWhiteSquare_9" Color="' + INK_COL + 'E0" />'
         '<Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="1" VerticalAlignment="Top" MarginLeft="8" MarginRight="8" MarginTop="8" Sprite="BlankWhiteSquare_9" Color="' + INK_COL + '90" />'
         '<Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="1" VerticalAlignment="Bottom" MarginLeft="8" MarginRight="8" MarginBottom="8" Sprite="BlankWhiteSquare_9" Color="' + INK_COL + '90" />'
         '<Widget WidthSizePolicy="Fixed" SuggestedWidth="1" HeightSizePolicy="StretchToParent" HorizontalAlignment="Left" MarginLeft="8" MarginTop="8" MarginBottom="8" Sprite="BlankWhiteSquare_9" Color="' + INK_COL + '90" />'
         '<Widget WidthSizePolicy="Fixed" SuggestedWidth="1" HeightSizePolicy="StretchToParent" HorizontalAlignment="Right" MarginRight="8" MarginTop="8" MarginBottom="8" Sprite="BlankWhiteSquare_9" Color="' + INK_COL + '90" />'
         '</Children></Widget>')
PAPER = '<Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" Sprite="' + PAPER_SPRITE + '" DoNotAcceptEvents="true" IsEnabled="false" />'

TAG = re.compile(r'<(/?)([A-Za-z][A-Za-z0-9_.]*)((?:\s[^<>]*?)?)(/?)>', re.S)


def attr(attrs, name):
    m = re.search(r'(?<![A-Za-z.])' + re.escape(name) + r'\s*="([^"]*)"', attrs)
    return m.group(1) if m else None


def set_attr(attrs, name, value):
    pat = re.compile(r'(?<![A-Za-z.])' + re.escape(name) + r'\s*="[^"]*"')
    if value is None:
        return pat.sub('', attrs, count=1)
    if pat.search(attrs):
        return pat.sub(name + '="' + value + '"', attrs, count=1)
    return attrs + ' ' + name + '="' + value + '"'


def transform(text, short, stats):
    out = []
    pos = 0
    pending = []   # wstawki po najblizszym <Children> (kolejka: wstawka dla ostatnio otwartego elementu z Children)
    for m in TAG.finditer(text):
        out.append(text[pos:m.start()])
        pos = m.end()
        close, tag, attrs, selfc = m.group(1), m.group(2), m.group(3) or '', m.group(4)
        if tag == 'Children' and not close and pending:
            out.append(m.group(0))
            out.append(pending.pop())
            continue
        if close:
            out.append('</' + RENAME.get(tag, tag) + '>')
            continue
        ntag = RENAME.get(tag, tag)
        if ntag != tag:
            stats['tag'] += 1
        brush = attr(attrs, 'Brush')
        sprite = attr(attrs, 'Sprite')
        insert = None
        replace_whole = None
        if tag in TEXT_TAGS and brush is not None:
            if brush in INK:
                attrs = set_attr(attrs, 'Brush', 'Arm624Bk.' + brush); stats['ink'] += 1
            elif brush in TEXT_SPECIAL:
                attrs = set_attr(attrs, 'Brush', TEXT_SPECIAL[brush]); stats['ink'] += 1
            elif brush not in TEXT_KEEP:
                raise SystemExit('nieznany pedzel napisu %s w %s' % (brush, short))
        if tag == 'ButtonWidget' and brush in ('ButtonBrush2', 'Header.Tab.Center') or (short == 'InnovationElement' and tag == 'ButtonWidget' and brush == 'Encyclopedia.SubPage.Element'):
            if brush == 'Header.Tab.Center':
                sel = attr(attrs, 'IsSelected')
                if sel and sel.startswith('@') and not selfc:
                    insert = ('<Widget WidthSizePolicy="Fixed" SuggestedWidth="96" HeightSizePolicy="Fixed" SuggestedHeight="2" HorizontalAlignment="Center" '
                              'VerticalAlignment="Bottom" MarginBottom="9" Sprite="BlankWhiteSquare_9" Color="' + INK_COL + 'D0" IsVisible="' + sel + '" DoNotAcceptEvents="true" />')
            attrs = set_attr(attrs, 'Brush', 'Arm624Bk.Button'); stats['button'] += 1
        lb = attr(attrs, 'LineBrush')
        if lb == 'Encyclopedia.CharacterTree.Line':
            attrs = set_attr(attrs, 'LineBrush', 'Arm624Bk.Line'); stats['line'] += 1
        alb = attr(attrs, 'AlternateLineBrush')
        if alb == 'Encyclopedia.CharacterTree.Line.Alternative':
            attrs = set_attr(attrs, 'AlternateLineBrush', 'Arm624Bk.LineAlt'); stats['line'] += 1
        if attr(attrs, 'Id') == 'LineContainer' and sprite == 'BlankWhiteSquare_9' and attr(attrs, 'Color') is None:
            attrs = set_attr(attrs, 'Color', INK_COL + 'FF'); stats['line'] += 1
        if sprite is not None:
            s = sprite
            if s == 'CharacterDeveloper\\AttributePopup\\attribute_popup_canvas':
                if selfc:
                    raise SystemExit('tlo okna bez dzieci w ' + short)
                attrs = set_attr(attrs, 'Sprite', 'BlankWhiteSquare_9')
                attrs = set_attr(attrs, 'Color', PAPER_BASE)
                insert = PAPER; stats['paper'] += 1
            elif s in ('frame_9', 'CharacterDeveloper\\AttributePopup\\attribute_popup_frame'):
                if not selfc:
                    raise SystemExit('ramka z dziecmi w ' + short)
                replace_whole = FRAME; stats['frame'] += 1
            elif s in ('StdAssets\\top_header', 'StdAssets\\Popup\\canvas_gradient', 'StdAssets\\scroll_hide',
                       'General\\CharacterCreation\\character_creation_scroll_gradient'):
                attrs = set_attr(attrs, 'Sprite', None); stats['dark'] += 1
            elif s == 'SPGeneral\\TownManagement\\horizontal_divider':
                attrs = set_attr(attrs, 'Sprite', 'BlankWhiteSquare_9')
                attrs = set_attr(attrs, 'Color', INK_COL + '90')
                if attr(attrs, 'SuggestedHeight') == '7':
                    attrs = set_attr(attrs, 'SuggestedHeight', '2')
                stats['divider'] += 1
            elif s == 'Encyclopedia\\divider_vertical':
                attrs = set_attr(attrs, 'Sprite', 'BlankWhiteSquare_9')
                attrs = set_attr(attrs, 'Color', INK_COL + '70')
                stats['divider'] += 1
        if replace_whole is not None:
            out.append(replace_whole)
            continue
        out.append('<' + ntag + attrs + selfc + '>')
        if insert is not None:
            pending.append(insert)
    out.append(text[pos:])
    if pending:
        raise SystemExit('niewstawione elementy w ' + short)
    return ''.join(out)


def main():
    bk = sys.argv[1] if len(sys.argv) > 1 else BK_DEFAULT
    import xml.dom.minidom
    rows = []
    for rel, short in FILES:
        src = os.path.join(bk, *rel.split('/'))
        raw = open(src, 'rb').read()
        h = hashlib.sha256(raw).hexdigest()[:16]
        text = raw.decode('utf-8-sig').replace('\r\n', '\n')
        stats = dict(tag=0, ink=0, button=0, line=0, paper=0, frame=0, dark=0, divider=0)
        body = transform(text, short, stats)
        head = ('\n            <!-- Armoury 624m-e: kopia prefabu Banner Kings ' + rel + ' (sha256 ' + h + ') na pergaminie - NIE EDYTOWAC RECZNIE,\n'
                '     tworzy tools/bk624/gen_bk_parch.py (atrament zamiast jasnych napisow, papier zamiast ciemnego tla, ramka atramentem;\n'
                '     wiazania i VM bez zmian). Wczytuje BkParch624 zamiast ' + short + ', gdy suma oryginalu sie zgadza. -->\n')
        if body.count('<Window>') != 1:
            raise SystemExit('brak jednego <Window> w ' + short)
        body = body.replace('<Window>', '<Window>' + head.rstrip('\n'), 1)   # komentarz w <Window>, jak w naszych prefabach
        xml.dom.minidom.parseString(body.encode('utf-8'))   # poprawny XML
        dst = os.path.join(OUT, PREFIX + short + '.xml')
        with open(dst, 'wb') as f:
            f.write(body.replace('\n', '\r\n').encode('utf-8'))
        rows.append((rel, short, h, stats))
        print('%-48s %-24s %s %s' % (rel, PREFIX + short, h, ' '.join('%s=%d' % kv for kv in stats.items() if kv[1])))
    print()
    for rel, short, h, _ in rows:
        print('            new Src("%s", "%s"),' % (rel, h))


if __name__ == '__main__':
    main()
