using System;
using System.Collections.Generic;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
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

            Sprite bn = art.Get("bk_btn_120x40_normal"), bh = art.Get("bk_btn_120x40_hover"), bp = art.Get("bk_btn_120x40_pressed");
            Sprite rh = c.A.Get("row_hover"), rs = c.A.Get("row_sel");
            for (int i = 0; i < inner.ChildCount; i++)
            {
                var ch = inner.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var tw = ch as TextWidget;
                if (tw != null)
                {
                    // tytul (u gory, MarginTop 0) - atrament; podtytul - atrament opisu
                    var tb = c.Own(tw);
                    if (tb != null) Scr624Ctx.Ink(tb, ch.MarginTop < 1f ? Ink624.Text : Ink624.Desc);
                    continue;
                }
                var btn = ch as ButtonWidget;
                if (btn != null) { LedgerPlate(c, btn, bn, bh, bp); continue; }   // Close
                if (ch is ListPanel)
                {
                    // zakladki (MarginTop 58) i naglowki kolumn (MarginTop 156) - ItemTemplate z przyciskami
                    bool tabs = ch.MarginTop < 100f;
                    for (int k = 0; k < ch.ChildCount; k++)
                    {
                        var hb = ch.GetChild(k) as ButtonWidget;
                        if (hb == null) continue;
                        if (tabs) LedgerPlate(c, hb, bn, bh, bp);
                        else LedgerHeader(c, hb);
                    }
                    continue;
                }
                if (ch.ChildCount > 0) LedgerRows(c, ch, rh, rs);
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
                Scr624Ctx.Ink(tb, Ink624.Text);
                var hs = tb.GetStyle("Hovered");
                if (hs != null) hs.FontColor = Ink624.Rubric;
                foreach (var st in tb.Styles) if (st != null) { st.TextGlowColor = Clear; st.TextOutlineAmount = 0f; }
            }
        }

        /// <summary>Wiersze tabeli (RowsListPanel w panelu przewijanym): tlo tylko przy najechaniu/wcisnieciu, komorki atramentem B.</summary>
        private static void LedgerRows(Scr624Ctx c, Widget box, Sprite hover, Sprite sel)
        {
            Walk(box, _lgWalk, 15000);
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
    }
}
