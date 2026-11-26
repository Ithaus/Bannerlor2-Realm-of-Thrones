using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Data;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 299r2-nowe (N1, kryt-r1): KSIEGA LIVING ECONOMY (BetterEconomy.UI.Gauntlet.LedgerScreen, warstwa "BEE_Ledger" na ekranie mapy,
    /// prefab BetterEconomy/GUI/Prefabs/BetterEconomyLedger.xml). Znacznik: BrushWidget z pedzlem Encyclopedia.Frame (okno 1640 x 920 j.).
    ///   - rama gry (Encyclopedia.Frame) przezroczysta, plotno (Encyclopedia\canvas - pikowana skora) schowane, pod trescia arkusz B "sheet"
    ///     (rama czarnego zelaza 12 j. z mosiezna listwa i kutymi narozami, pergamin B 4K) wystajacy 12 j. poza okno - jak okna BK;
    ///   - tytul i podtytul - atrament B na pergaminie (byly jasne #EED9A0/#C8B89A);
    ///   - zakladki (Tabs) i Close: skora w mosieznej obwodce z jasnym napisem (bk_btn_120x40_* z Nowe299 - rozmiar docelowy, stany najechania
    ///     i wcisniecia); naglowki kolumn: bez tla, ciemny atrament;
    ///   - wiersze tabeli: bez tla w spoczynku (pergamin), najechanie/wcisniecie - row_hover/row_sel wspolnej grafiki ekranow B; komorki -
    ///     atrament B (byly #E0D6B8 - jasny na pergaminie). Pasek statusu wiersza (RowColor) bez zmian.
    /// Dane, kolumny, sortowanie, klikniecia i VM BetterEconomy bez zmian. Okno tylko przy pasku mapy w stylu B (jak okna BK).
    /// Recenzja 299r2: zakladki (145 x 40 j.) - bee_tab_145x40_* (ksztalt i stany zakladek B; AKTYWNA - pergamin z ciemnym napisem: stan Selected
    /// przycisku z TabVM.IsSelected BetterEconomy, prefab go nie wiaze), Close (140 x 40 j.) - bk_btn_140x40_* (obrazki w rozmiarze docelowym, bez
    /// rozciagania obwodki z 120 j.); kreska pod podtytulem (Encyclopedia\list_divider) - mosiezna kreska B; szyna przewijania - sznur B, uchwyt
    /// w mosiadzu. Wiersze: przeglad tylko po zmianie listy (liczba, pierwszy i ostatni wiersz RowsListPanel - tani test co klatke, LedgerFresh),
    /// nie co 0,5 s - bez jasnego tekstu przez chwile po zmianie zakladki.
    /// 299r3 (kryt-r2 R2-25): tytul na kartuszu B (cartouche - mosiezna tabliczka z pieczeciami, 760 x 60 j. na srodku, napis atramentem);
    /// zakladka wybrana naprawde wyrozniona - pedzel Encyclopedia.FilterListButton nie mial stylu Selected (stan Selected rysowal sie jak Default),
    /// w naszym klonie brakujace style dopisane (EnsureStyles); stan z TabVM.IsSelected (GauntletView._viewModel albo wlasnosc ViewModel, log raz
    /// przy braku); Close z zestawu B (btn_parch_* wspolnej grafiki ekranow - jak przyciski ekranow 624); naglowki kolumn na pasku skory B
    /// (sort_bar, rodzenstwo listy naglowkow) z jasnym napisem (Ink624.Plate, najechanie PlateHover).
    /// </summary>
    internal static partial class Skin299New
    {
        private const string LedgerLayerName = "BEE_Ledger";
        private static readonly View _ledger = new View("ksiega Living Economy");
        private static readonly string[] LgFrame = { "Encyclopedia.Frame" };
        private static readonly string[] LgButton = { "Encyclopedia.FilterListButton" };
        private const string LgCanvas = "Encyclopedia\\canvas";
        private static readonly string[] LgQuiet = { "Default", "Disabled" };   // style wiersza bez tla (pergamin arkusza)
        private static readonly List<Widget> _lgWalk = new List<Widget>();
        private const string LgDivider = "Encyclopedia\\list_divider";
        private const string LgScrollBed = "SPGeneral\\SPRecruitment\\slider_thin_bed_vertical";
        private static readonly string[] LgHandle = { "Encyclopedia.Scroll.Handle.Vertical" };
        private static Widget _lgRows;             // RowsListPanel biezacego drzewa
        private static int _lgCount = -1;          // podpis listy wierszy po ostatnim przegladzie (liczba, pierwszy, ostatni)
        private static Widget _lgFirst, _lgLast;
        private static FieldInfo _fViewModel;
        private static bool _fVmTried, _tabMissLogged;
        private static readonly Dictionary<Type, PropertyInfo> _isSel = new Dictionary<Type, PropertyInfo>();

        /// <summary>Tani test co klatke: lista wierszy ksiegi inna niz przy ostatnim przegladzie (zmiana zakladki, sortowanie, nowe dane).</summary>
        private static bool LedgerFresh()
        {
            var r = _lgRows;
            if (r == null || !_ledger.C.HasTree) return false;
            int n = r.ChildCount;
            if (n != _lgCount) return true;
            return n > 0 && (!ReferenceEquals(r.GetChild(0), _lgFirst) || !ReferenceEquals(r.GetChild(n - 1), _lgLast));
        }

        private static void LedgerRowsSeen(Widget r)
        {
            _lgRows = r;
            int n = r != null ? r.ChildCount : -1;
            _lgCount = n;
            _lgFirst = n > 0 ? r.GetChild(0) : null;
            _lgLast = n > 0 ? r.GetChild(n - 1) : null;
        }

        /// <summary>TabVM.IsSelected BetterEconomy z modelu widoku przycisku (GauntletView._viewModel). null - brak (inna wersja).</summary>
        private static bool? TabSelected(Widget btn)
        {
            try
            {
                if (!_fVmTried)
                {
                    _fVmTried = true;
                    _fViewModel = typeof(GauntletView).GetField("_viewModel", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (_fViewModel == null) Log.Info(P + "pole GauntletView._viewModel nie istnieje - aktywna zakladka ksiegi bez wyroznienia.");
                }
                if (_fViewModel == null) return null;
                var gv = btn.GetComponent<GauntletView>();
                var vm = gv != null ? _fViewModel.GetValue(gv) : null;
                if (vm == null && gv != null)
                {
                    // 299r3: zapas - publiczna wlasnosc ViewModel (inne wersje GauntletView)
                    var pv = gv.GetType().GetProperty("ViewModel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    vm = pv != null ? pv.GetValue(gv, null) : null;
                }
                if (vm == null)
                {
                    if (!_tabMissLogged) { _tabMissLogged = true; Log.Info(P + "ksiega: brak modelu widoku zakladki (" + (gv == null ? "brak GauntletView" : "pusty _viewModel") + ") - wybrana zakladka bez wyroznienia."); }
                    return null;
                }
                PropertyInfo pi;
                var t = vm.GetType();
                if (!_isSel.TryGetValue(t, out pi))
                {
                    pi = t.GetProperty("IsSelected", BindingFlags.Instance | BindingFlags.Public);
                    if (pi != null && pi.PropertyType != typeof(bool)) pi = null;
                    _isSel[t] = pi;
                }
                return pi != null ? (bool?)(bool)pi.GetValue(vm, null) : null;
            }
            catch { return null; }
        }

        private static GauntletLayer LedgerLayer(ScreenBase top) { return FindLayer(top, LedgerLayerName); }

        private static void LedgerTick(ScreenBase top, bool styleB)
        {
            var v = _ledger;
            var c = v.C;
            if (c.Dead) return;
            var real = LedgerLayer(top);
            var layer = styleB ? real : null;
            Widget mark = null;
            var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
            if (root != null)
            {
                if (c.HasTree && c.Mark != null && ReferenceEquals(c.Layer, layer) && c.LayerLive() && c.Alive(c.Mark)) mark = c.Mark;
                else
                {
                    Walk(root, _lgWalk, 200);
                    for (int i = 0; i < _lgWalk.Count && mark == null; i++)
                    {
                        var bw = _lgWalk[i] as BrushWidget;
                        if (bw != null && NamedAny(c.GameBrush(bw), LgFrame) && bw.ParentWidget != null) mark = bw;
                    }
                    _lgWalk.Clear();
                }
            }
            if (mark != null && (B() == null || Art() == null)) mark = null;
            Run(v, top, layer, mark, _b, ApplyLedger);
            Seen(v, real);
        }

        private static void ApplyLedger(Scr624Ctx c)
        {
            var frame = c.Mark as BrushWidget;
            var win = frame != null ? frame.ParentWidget : null;
            var art = Art();
            if (win == null || art == null || c.A == null) return;
            if (c.Records == 0) _lgCount = -1;                            // nowe drzewo albo po przywroceniu - wiersze od nowa

            var fb = c.Own(frame);
            if (fb != null) Scr624Ctx.HideLayers(fb);
            Widget inner = null;
            for (int i = 0; i < win.ChildCount; i++)
            {
                var ch = win.GetChild(i);
                if (ch == null || ReferenceEquals(ch, frame) || Scr624Ctx.IsOurs(ch)) continue;
                if (string.Equals(SpriteName(ch), LgCanvas, StringComparison.Ordinal)) c.PutVis(ch, false);
                else if (ch.ChildCount > 0) inner = ch;
            }
            if (c.InsertBg(win, "n299_bee_sheet", "sheet", -12f, -12f, -12f, -12f, 1f, 0) == null) c.Miss("arkusz 'sheet' grafiki ekranow B");
            if (inner == null) { c.Miss("tresc ksiegi BetterEconomy"); return; }

            Sprite bn = art.Get("bk_btn_140x40_normal") ?? art.Get("bk_btn_120x40_normal"), bh = art.Get("bk_btn_140x40_hover") ?? art.Get("bk_btn_120x40_hover"),
                   bp = art.Get("bk_btn_140x40_pressed") ?? art.Get("bk_btn_120x40_pressed");
            Sprite tn = art.Get("bee_tab_145x40_normal"), th = art.Get("bee_tab_145x40_hover"), ts = art.Get("bee_tab_145x40_selected");
            Sprite rh = c.A.Get("row_hover"), rs = c.A.Get("row_sel");
            for (int i = 0; i < inner.ChildCount; i++)
            {
                var ch = inner.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var tw = ch as TextWidget;
                if (tw != null)
                {
                    // tytul (u gory, MarginTop 0) - atrament; podtytul - atrament opisu
                    bool title = c.Orig(ch, F624.MT) < 1f;
                    var tb = c.Own(tw);
                    if (tb != null) Scr624Ctx.Ink(tb, title ? Ink624.Text : Ink624.Desc);
                    if (title)
                    {
                        // 299r3: kartusz B na srodku nad zakladkami (zakladki od 58 j.) - tytul wysrodkowany w tabliczce
                        c.PutHA(ch, HorizontalAlignment.Center);
                        c.Put(ch, F624.SW, 760f);
                        c.Put(ch, F624.SH, 60f);
                        c.Put(ch, F624.MT, -10f);
                        if (tb != null && tb.TextHorizontalAlignment != TextHorizontalAlignment.Center) tb.TextHorizontalAlignment = TextHorizontalAlignment.Center;
                        if (tb != null) foreach (var st in tb.Styles) if (st != null) { st.TextGlowColor = Clear; st.TextOutlineAmount = 0f; }
                        c.InsertBgSibling(ch, "bee_title", "cartouche", 0f, 1f);
                    }
                    continue;
                }
                var btn = ch as ButtonWidget;
                if (btn != null) { LedgerPlate(c, btn, c.A.Get("btn_parch_normal") ?? bn, c.A.Get("btn_parch_hover") ?? bh, c.A.Get("btn_parch_pressed") ?? bp); continue; }   // Close - zestaw B (299r3)
                if (ch is ListPanel)
                {
                    // zakladki (MarginTop 58) i naglowki kolumn (MarginTop 156) - ItemTemplate z przyciskami
                    bool tabs = ch.MarginTop < 100f;
                    if (!tabs) c.InsertBgSibling(ch, "bee_heads", "sort_bar", 0f, 1f);   // 299r3: naglowki kolumn na pasku skory B
                    for (int k = 0; k < ch.ChildCount; k++)
                    {
                        var hb = ch.GetChild(k) as ButtonWidget;
                        if (hb == null) continue;
                        if (tabs) LedgerTab(c, hb, tn, th, ts, bn, bh, bp);
                        else LedgerHeader(c, hb);
                    }
                    continue;
                }
                if (ch.ChildCount > 0) { LedgerRows(c, ch, rh, rs); continue; }
                // kreska pod podtytulem - mosiezna kreska B (1 j., wygaszona ku koncom)
                if (string.Equals(SpriteName(ch), LgDivider, StringComparison.Ordinal))
                {
                    var sep = art.Get("menu_sep");
                    if (sep != null) { c.PutSpr(ch, sep); c.Put(ch, F624.Alpha, 1f); }
                }
            }
        }

        /// <summary>Zakladka: ksztalt i stany zakladek B (145 x 40 j.), aktywna (TabVM.IsSelected) - stan Selected: pergamin, ciemny napis.
        /// Bez obrazkow zakladki - przycisk skory jak Close.</summary>
        private static void LedgerTab(Scr624Ctx c, ButtonWidget btn, Sprite tn, Sprite th, Sprite ts, Sprite bn, Sprite bh, Sprite bp)
        {
            if (tn == null || ts == null) { LedgerPlate(c, btn, bn, bh, bp); return; }
            if (!NamedAny(c.GameBrush(btn), LgButton)) return;
            var b = c.Own(btn);
            if (b == null) return;
            EnsureStyles(b);   // 299r3: pedzel gry bez stylu Selected - wybrana zakladka wygladala jak zwykla
            PlateBrush(b, tn, th ?? tn, th ?? tn, ts, tn);
            Scr624Ctx.ZeroOffsets(b);
            var sel = TabSelected(btn);
            if (sel.HasValue) c.PutMember(btn, "IsSelected", sel.Value);
            for (int k = 0; k < btn.ChildCount; k++)
            {
                var t = btn.GetChild(k) as TextWidget;
                if (t == null) continue;
                var tb = c.Own(t);
                if (tb == null) continue;
                EnsureStyles(tb);
                InkOnLeather(tb);
                var st = tb.GetStyle("Selected");
                if (st != null) { st.FontColor = new Color(Ink624.Text.Red, Ink624.Text.Green, Ink624.Text.Blue, 1f); st.TextGlowColor = Clear; }
            }
        }

        /// <summary>Zakladka / Close: skora w mosieznej obwodce (obrazek w rozmiarze docelowym), napis kosc.</summary>
        private static void LedgerPlate(Scr624Ctx c, ButtonWidget btn, Sprite n, Sprite h, Sprite p)
        {
            if (n == null || !NamedAny(c.GameBrush(btn), LgButton)) return;
            var b = c.Own(btn);
            if (b == null) return;
            PlateBrush(b, n, h ?? n, p ?? h ?? n, h ?? n, n);
            Scr624Ctx.ZeroOffsets(b);
            for (int k = 0; k < btn.ChildCount; k++)
            {
                var t = btn.GetChild(k) as TextWidget;
                if (t == null) continue;
                var tb = c.Own(t);
                if (tb != null) InkOnLeather(tb);
            }
        }

        /// <summary>Naglowek kolumny: bez tla (pergamin arkusza), napis atramentem B; najechanie - rubryka.</summary>
        private static void LedgerHeader(Scr624Ctx c, ButtonWidget btn)
        {
            if (!NamedAny(c.GameBrush(btn), LgButton)) return;
            var b = c.Own(btn);
            if (b != null) Scr624Ctx.HideLayers(b);
            for (int k = 0; k < btn.ChildCount; k++)
            {
                var t = btn.GetChild(k) as TextWidget;
                if (t == null) continue;
                var tb = c.Own(t);
                if (tb == null) continue;
                EnsureStyles(tb);
                Scr624Ctx.Ink(tb, Ink624.Plate);   // 299r3: jasny napis na pasku skory
                var hs = tb.GetStyle("Hovered");
                if (hs != null) hs.FontColor = Ink624.PlateHover;
                foreach (var st in tb.Styles) if (st != null) { st.TextGlowColor = Soot; st.TextOutlineAmount = 0f; }
            }
        }

        /// <summary>Wiersze tabeli (RowsListPanel w panelu przewijanym): tlo tylko przy najechaniu/wcisnieciu, komorki atramentem B.</summary>
        private static void LedgerRows(Scr624Ctx c, Widget box, Sprite hover, Sprite sel)
        {
            Widget rows = _lgRows != null && c.Alive(_lgRows) ? _lgRows : null;
            if (rows == null)
            {
                Walk(box, _lgWalk, 64);
                for (int i = 0; i < _lgWalk.Count && rows == null; i++)
                    if (string.Equals(_lgWalk[i].Id, "RowsListPanel", StringComparison.Ordinal)) rows = _lgWalk[i];
                _lgWalk.Clear();
                if (rows == null) c.Miss("lista wierszy ksiegi (RowsListPanel)");
                _lgCount = -1;
            }
            LedgerScroll(c, box);
            if (rows != null)
            {
                // lista bez zmian od ostatniego przegladu - wiersze juz w stylu B (przeglad co 0,5 s nie chodzi po tysiacach komorek)
                _lgRows = rows;
                if (!LedgerFresh()) return;
                LedgerRowsSeen(rows);
            }
            Walk(rows ?? box, _lgWalk, 15000);
            for (int i = 1; i < _lgWalk.Count; i++)
            {
                var w = _lgWalk[i];
                var btn = w as ButtonWidget;
                if (btn != null)
                {
                    if (hover == null || !NamedAny(c.GameBrush(btn), LgButton)) continue;
                    var b = c.Own(btn);
                    if (b == null) continue;
                    PlateBrush(b, hover, hover, sel ?? hover, sel ?? hover, hover);
                    Scr624Ctx.ZeroOffsets(b);
                    foreach (var name in LgQuiet)
                    {
                        var st = b.GetStyle(name);
                        var sl = st != null ? st.GetLayer("Default") : null;
                        if (sl != null) sl.AlphaFactor = 0f;
                    }
                    continue;
                }
                var tw = w as TextWidget;
                if (tw == null) continue;
                var tb = c.Own(tw);
                if (tb == null) continue;
                Scr624Ctx.Ink(tb, Ink624.Text);
                foreach (var st in tb.Styles) if (st != null) { st.TextGlowColor = Clear; st.TextOutlineAmount = 0f; }
            }
            _lgWalk.Clear();
        }

        /// <summary>Szyna przewijania wierszy: sznur B zamiast jasnej szyny gry, uchwyt w mosiadzu (warstwy pedzla przyciemnione kolorem).</summary>
        private static void LedgerScroll(Scr624Ctx c, Widget box)
        {
            Widget bar = null;
            for (int i = 0; i < box.ChildCount && bar == null; i++) bar = box.GetChild(i) as ScrollbarWidget;
            if (bar == null) return;
            var track = c.A != null ? c.A.Get("scroll_track") : null;
            for (int i = 0; i < bar.ChildCount; i++)
            {
                var w = bar.GetChild(i);
                if (w == null || Scr624Ctx.IsOurs(w)) continue;
                var bw = w as BrushWidget;
                if (bw == null)
                {
                    if (track != null && string.Equals(SpriteName(w), LgScrollBed, StringComparison.Ordinal)) c.PutSpr(w, track);
                    continue;
                }
                if (!NamedAny(c.GameBrush(bw), LgHandle)) continue;
                var b = c.Own(bw);
                if (b == null) continue;
                foreach (var l in b.Layers) if (l != null) l.Color = BrassMid;
                foreach (var st in b.Styles)
                {
                    if (st == null) continue;
                    var sl = st.GetLayer("Default");
                    if (sl != null) sl.Color = BrassMid;
                }
            }
        }
    }
}
