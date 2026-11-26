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
    /// 299r1-nowe (2): OKNA BANNER KINGS na warstwie "BannerKingsMapView" (BkParch624.LayerName).
    ///   a) Nasze kopie Arm624Bk* (PopulationWindow - Overview/Economy/Demesne/Military/Religion, TitlesWindow, EstatesWindow, CultureTabWindow):
    ///      znacznik = widzet papieru arm_tip623_paper; jego rodzic (okno, kolor #EFE3C2) - kolor przezroczysty, papier i ramka atramentu kopii
    ///      ("Frame Border": kreski #4A2E18E0/90) schowane, pod trescia arkusz B "sheet" wspolnej grafiki ekranow (rama czarnego zelaza z mosiezna
    ///      listwa, kute naroza, pergamin B) wystajacy 14 j. poza tresc.
    ///      Przyciski Arm624Bk.Button rozroznione po rozmiarze: zakladki PopulationWindow (160 x 60 j.) - bk_tab_normal/hover/selected (ten sam ksztalt
    ///      i stany co zakladki Clan i Kingdom: skora z jasnym napisem, wybrana - pergamin z ciemnym napisem); akcje - bk_btn_WxH_* z Nowe299
    ///      w rozmiarze najblizszym przyciskowi (obrazki w rozmiarze docelowym, bez rozciagania obwodki); karty drzewa kultury (InnovationElement,
    ///      400 j., wysokosc z tresci) - bez zmian (atrament na pergaminie kopii). Popup.OkButton - jak akcja. Wartosci (TownManagement.Project.Name)
    ///      - ciemne zloto #4F3A12, zmiana dodatnia #3F6B2A, ujemna #8E2A1A (kryt-a1 N2: zolty na zoltym). X (Popup.CloseButton, Attribute.Close.Button)
    ///      najwyzej 44 j. (srodek dalej na narozu ramy - marginesy prefabu liczone od srodka).
    ///   b) Okno startu kampanii BK i inne okna z Id CraftingOrderPopup (start religii, propozycja malzenstwa): karty (Crafting.Order.Card) w skorze B
    ///      z mosiezna obwodka (card_normal/hover/selected z Nowe299 - cale obrazki 200 x 500 j., bez 9-slice), ciemny gradient karty schowany,
    ///      pomaranczowa kreska pod nazwa - mosiadz. Rama i tlo okna oraz Accept - warstwa globalna GlobalSkin299 (frame_9, canvas, przyciski).
    ///   c) Oryginalne okna BK bez naszej kopii (ReligionPopup - religie, VillageProjectWindow - projekty wsi): znacznik = okno z obrazkiem
    ///      attribute_popup_canvas; tlo -> gladka ciemna skora B bk_leather (jasny napis BK zostaje czytelny), ciemne gradienty schowane,
    ///      X najwyzej 44 j.; rama frame_9 - zelazo B z warstwy globalnej.
    /// Tresc, dane, VM BK i klikniecia bez zmian.
    /// </summary>
    internal static partial class Skin299New
    {
        private const string BkPaper = "arm_tip623_paper";
        private const string BkOrigCanvas = "CharacterDeveloper\\AttributePopup\\attribute_popup_canvas";
        private const string BkCanvasGradient = "StdAssets\\Popup\\canvas_gradient";
        private static readonly string[] BkButton = { "Arm624Bk.Button", "Popup.OkButton" };
        private static readonly string[] BkClose = { "Popup.CloseButton", "Attribute.Close.Button" };
        private static readonly string[] BkCard = { "Crafting.Order.Card" };
        private static readonly string[] BkValue = { "Arm624Bk.TownManagement.Project.Name.Text" };
        private static readonly string[] BkPositive = { "Arm624Bk.Settlement.Property.PositiveChange.Text" };
        private static readonly string[] BkNegative = { "Arm624Bk.Negative" };
        private const string BkCardGradient = "StdAssets\\Popup\\scrollable_field_gradient";
        private static readonly List<Widget> _bkWalk = new List<Widget>();
        private static readonly List<Widget> _bkSub = new List<Widget>();
        private static readonly List<Widget> _bkSheets = new List<Widget>();     // okna kopii Arm624Bk z arkuszem B (biezacy przeglad)
        private static readonly List<BrushWidget> _bkOrange = new List<BrushWidget>();   // pomaranczowe napisy - kandydaci na atrament
        private static readonly Color TabLine = Color.ConvertStringToColor("#4A2E18D0");   // kreska wybranej zakladki w kopii Arm624Bk (gen_bk_parch.py)
        private static readonly Color FrameInk = Color.ConvertStringToColor("#4A2E18E0");  // ramka atramentu kopii Arm624Bk ("Frame Border")
        private static readonly Color CardLine = Color.ConvertStringToColor("#F09A29FF");  // kreska pod nazwa karty startu (prefab BK)
        private static readonly Color ValueInk = Color.ConvertStringToColor("#4F3A12FF");
        private static readonly Color PlusInk = Color.ConvertStringToColor("#3F6B2AFF");
        private static readonly Color MinusInk = Color.ConvertStringToColor("#8E2A1AFF");
        private static readonly Color TitleInk = Color.ConvertStringToColor("#3A2A18FF");
        // rozmiary przyciskow akcji w Nowe299 (tools/stylB/nowe/nowe.py BK_BUTTONS)
        private static readonly int[][] BkSizes = { new[] { 280, 48 }, new[] { 240, 48 }, new[] { 200, 48 }, new[] { 150, 60 }, new[] { 120, 40 }, new[] { 360, 40 } };

        private static GauntletLayer BkLayer(ScreenBase top) { return FindLayer(top, BkParch624.LayerName); }

        private static void BkTick(ScreenBase top, bool styleB)
        {
            var v = _bk;
            var c = v.C;
            if (c.Dead) return;
            var real = BkLayer(top);
            var layer = styleB ? real : null;
            Widget mark = null;
            var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
            if (root != null)
            {
                bool same = ReferenceEquals(root, v.SeenRoot) && ReferenceEquals(v.Tag0, root.ChildCount > 0 ? root.GetChild(0) : null);
                if (same && c.HasTree && c.Mark != null && ReferenceEquals(c.Layer, layer) && c.LayerLive() && c.Alive(c.Mark)) mark = c.Mark;
                else mark = BkMark(layer);
            }
            if (mark != null && B() == null) mark = null;
            Run(v, top, layer, mark, _b, ApplyBk);
            Seen(v, real);
        }

        /// <summary>Znacznik okna: papier naszej kopii Arm624Bk, okno z Id CraftingOrderPopup, a bez nich - tlo oryginalnego okna BK
        /// (attribute_popup_canvas). null - okno BK bez naszej skorki.</summary>
        private static Widget BkMark(GauntletLayer layer)
        {
            var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
            if (root == null) return null;
            Walk(root, _bkWalk);
            Widget m = null, orig = null;
            for (int i = 0; i < _bkWalk.Count && m == null; i++)
            {
                var w = _bkWalk[i];
                string sn = SpriteName(w);
                if (string.Equals(sn, BkPaper, StringComparison.Ordinal) || string.Equals(w.Id, "CraftingOrderPopup", StringComparison.Ordinal)) m = w;
                else if (orig == null && string.Equals(sn, BkOrigCanvas, StringComparison.Ordinal)) orig = w;
            }
            _bkWalk.Clear();
            return m ?? orig;
        }

        private static void ApplyBk(Scr624Ctx c)
        {
            var root = c.Root;
            if (root == null || c.A == null) return;
            Sprite bn = c.A.Get("btn_parch_normal"), bh = c.A.Get("btn_parch_hover"), bp = c.A.Get("btn_parch_pressed"), bd = c.A.Get("btn_parch_disabled");
            var art = Art();
            Sprite cn = art != null ? art.Get("card_normal") : null, ch = art != null ? art.Get("card_hover") : null, cs = art != null ? art.Get("card_selected") : null;
            int sheets = 0;
            _bkSheets.Clear();
            _bkOrange.Clear();
            Walk(root, _bkWalk);
            for (int i = 0; i < _bkWalk.Count; i++)
            {
                var w = _bkWalk[i];
                string sn = SpriteName(w);
                // a) okno kopii Arm624Bk: arkusz B pod trescia, papier i ramka atramentu schowane
                if (string.Equals(sn, BkPaper, StringComparison.Ordinal) && w.ParentWidget != null)
                {
                    var win = w.ParentWidget;
                    c.PutVis(w, false);
                    c.PutCol(win, Clear);
                    for (int k = 0; k < win.ChildCount; k++)
                    {
                        var fb = win.GetChild(k);
                        if (fb == null || fb is BrushWidget || Scr624Ctx.IsOurs(fb) || fb.Sprite != null || fb.IsEnabled || fb.ChildCount == 0) continue;
                        var f0 = fb.GetChild(0);
                        if (f0 != null && Near(f0.Color, FrameInk)) c.PutVis(fb, false);
                    }
                    if (c.InsertBg(win, "n299_bk_sheet_" + sheets, "sheet", -14f, -14f, -14f, -14f, 1f, 0) == null) c.Miss("arkusz 'sheet' grafiki ekranow B");
                    else _bkSheets.Add(win);
                    sheets++;
                    continue;
                }
                // c) oryginalne okno BK (religie, projekty wsi): ciemna skora B pod jasnym napisem BK
                if (string.Equals(sn, BkOrigCanvas, StringComparison.Ordinal))
                {
                    var lea = art != null ? art.Get("bk_leather") : null;
                    if (lea == null) { c.Miss("obrazek bk_leather (Nowe299)"); continue; }
                    c.PutSpr(w, lea);
                    for (int k = 0; k < w.ChildCount; k++)
                    {
                        var g = w.GetChild(k);
                        if (g != null && !(g is BrushWidget) && string.Equals(SpriteName(g), BkCanvasGradient, StringComparison.Ordinal)) c.PutVis(g, false);
                    }
                    continue;
                }
                var bw = w as BrushWidget;
                if (bw == null) continue;
                var game = c.GameBrush(bw);
                if (game == null) continue;
                if (NamedAny(game, BkButton))
                {
                    BkButtonSkin(c, bw, art, bn, bh, bp, bd);
                }
                else if (NamedAny(game, BkClose))
                {
                    if (bw.SuggestedWidth > 44.5f) c.Put(bw, F624.SW, 44f);
                    if (bw.SuggestedHeight > 44.5f) c.Put(bw, F624.SH, 44f);
                }
                else if (cn != null && NamedAny(game, BkCard))
                {
                    var b = c.Own(bw);
                    if (b != null) PlateBrush(b, cn, ch, ch, cs, cn);
                    Walk(bw, _bkSub, 400);
                    for (int k = 1; k < _bkSub.Count; k++)
                    {
                        var x = _bkSub[k];
                        if (x is BrushWidget) continue;
                        if (string.Equals(SpriteName(x), BkCardGradient, StringComparison.Ordinal)) c.PutVis(x, false);
                        else if (Near(x.Color, CardLine)) c.PutCol(x, BrassMid);
                    }
                    _bkSub.Clear();
                }
                else if (bw is TextWidget || bw is RichTextWidget)
                {
                    Color? want = NamedAny(game, BkValue) ? ValueInk : NamedAny(game, BkPositive) ? PlusInk : NamedAny(game, BkNegative) ? MinusInk : (Color?)null;
                    // 299r2-nowe (kryt-r1 N5): pomaranczowe tytuly kopii Arm624Bk na pergaminie ("Kingdom of ...", "Demesne Information") - ciemny braz;
                    // recenzja 299r2: tylko gdy tlem napisu jest NASZ arkusz (po przegladzie - lista okien z arkuszem), nie skora/plakietka
                    if (!want.HasValue && OrangeOnParch(game) && !InButton(bw)) { _bkOrange.Add(bw); continue; }
                    if (want.HasValue)
                    {
                        var tb = c.Own(bw);
                        if (tb != null) Scr624Ctx.Ink(tb, want.Value);
                    }
                }
            }
            _bkWalk.Clear();
            for (int i = 0; i < _bkOrange.Count; i++)
            {
                var t = _bkOrange[i];
                if (!OnSheet(c, t)) continue;
                var tb = c.Own(t);
                if (tb != null) Scr624Ctx.Ink(tb, TitleInk);
            }
            _bkOrange.Clear();
            _bkSheets.Clear();
        }

        /// <summary>Napis lezy na arkuszu B: w gore drzewa dochodzi do okna z arkuszem, a po drodze zaden rodzic nie ma wlasnego tla (obrazek
        /// widzetu albo widoczna warstwa z obrazkiem w pedzlu gry - skora, plakietka, pasek).</summary>
        private static bool OnSheet(Scr624Ctx c, Widget w)
        {
            var p = w != null ? w.ParentWidget : null;
            for (int i = 0; i < 16 && p != null; i++, p = p.ParentWidget)
            {
                if (_bkSheets.Contains(p)) return true;
                if (Scr624Ctx.IsOurs(p)) continue;
                if (p.Sprite != null && p.IsVisible && p.Color.Alpha > 0.05f && p.AlphaFactor > 0.05f) return false;
                var pb = p as BrushWidget;
                var st = pb != null ? c.GameBrush(pb) : null;
                var ds = st != null ? st.DefaultStyle : null;
                if (ds == null) continue;
                foreach (var l in st.Layers)
                {
                    if (l == null) continue;
                    var sl = ds.GetLayer(l.Name);
                    bool hidden = sl != null ? sl.IsHidden : l.IsHidden;
                    float a = sl != null ? sl.AlphaFactor : l.AlphaFactor;
                    if (l.Sprite != null && !hidden && a > 0.05f) return false;
                }
            }
            return false;
        }

        /// <summary>Przycisk Arm624Bk.Button / Popup.OkButton wedlug roli (rozmiar z prefabu): karta drzewa kultury - bez zmian; zakladka 160 x 60 -
        /// bk_tab_*; akcja - bk_btn_WxH_* najblizszy rozmiarem (brak obrazka - btn_parch_* grafiki ekranow).</summary>
        private static void BkButtonSkin(Scr624Ctx c, BrushWidget bw, Skin299NewAssets art, Sprite bn, Sprite bh, Sprite bp, Sprite bd)
        {
            bool fixW = bw.WidthSizePolicy == SizePolicy.Fixed, fixH = bw.HeightSizePolicy == SizePolicy.Fixed;
            if (fixW && bw.SuggestedWidth >= 390f && !fixH) return;   // InnovationElement: karta drzewa kultury (tresc w atramencie kopii)
            bool tab = fixW && fixH && Math.Abs(bw.SuggestedWidth - 160f) < 1f && Math.Abs(bw.SuggestedHeight - 60f) < 1f;
            var b = c.Own(bw);
            if (b == null) return;
            if (tab)
            {
                Sprite tn = art != null ? art.Get("bk_tab_normal") : null, th = art != null ? art.Get("bk_tab_hover") : null, ts = art != null ? art.Get("bk_tab_selected") : null;
                if (tn == null || ts == null) { tn = c.A.Get("tab_normal"); th = c.A.Get("tab_hover"); ts = c.A.Get("tab_selected"); }
                if (tn == null) return;
                PlateBrush(b, tn, th, th, ts, tn);
                Scr624Ctx.ZeroOffsets(b);
            }
            else
            {
                float ww = fixW ? bw.SuggestedWidth : 360f, hh = fixH ? bw.SuggestedHeight : 40f;
                int[] best = null;
                float bestD = float.MaxValue;
                foreach (var sz in BkSizes)
                {
                    float d = Math.Abs(sz[1] - hh) * 4f + Math.Abs(sz[0] - ww);
                    if (d < bestD) { bestD = d; best = sz; }
                }
                string k = best != null ? "bk_btn_" + best[0] + "x" + best[1] + "_" : null;
                Sprite n = art != null && k != null ? art.Get(k + "normal") : null;
                if (n != null)
                {
                    Sprite h = art.Get(k + "hover"), p = art.Get(k + "pressed");
                    PlateBrush(b, n, h, p, h ?? n, n);
                }
                else if (bn != null) PlateBrush(b, bn, bh, bp, bh, bd);
                else return;
                Scr624Ctx.ZeroOffsets(b);
            }
            // napisy (kosc; wybrana zakladka - pergamin, wiec atrament) i kreska wybranej zakladki w przycisku
            Walk(bw, _bkSub, 64);
            for (int k = 1; k < _bkSub.Count; k++)
            {
                var x = _bkSub[k];
                var tw = x as BrushWidget;
                if (tw is TextWidget || tw is RichTextWidget)
                {
                    var tb = c.Own(tw);
                    if (tb == null) continue;
                    InkOnLeather(tb);
                    if (tab)
                    {
                        var sel = tb.GetStyle("Selected");
                        if (sel != null)
                        {
                            sel.FontColor = new Color(Ink624.Text.Red, Ink624.Text.Green, Ink624.Text.Blue, 1f);
                            sel.TextGlowColor = Clear;
                        }
                    }
                }
                else if (!(x is BrushWidget) && Near(x.Color, TabLine)) c.PutCol(x, Brass);
            }
            _bkSub.Clear();
        }

        /// <summary>299r2-nowe: pedzel kopii Arm624Bk (nazwa w lancuchu klonow zaczyna sie od "Arm624Bk.") z pomaranczowym pismem w stylu Default
        /// (nasycony, jasny: R &gt; 0,6, B &lt; 0,45, R - B &gt; 0,35) - tytuly okien BK, nieczytelne na pergaminie B.</summary>
        private static bool OrangeOnParch(Brush b)
        {
            bool ours = false;
            var x = b;
            for (int i = 0; i < 12 && x != null && !ours; i++, x = x.ClonedFrom) ours = x.Name != null && x.Name.StartsWith("Arm624Bk.", StringComparison.Ordinal);
            var st = b != null ? b.DefaultStyle : null;
            if (!ours || st == null) return false;
            var f = st.FontColor;
            return f.Red > 0.6f && f.Blue < 0.45f && f.Red - f.Blue > 0.35f && f.Green > 0.3f && f.Green < 0.85f;
        }

        /// <summary>Napis w przycisku (do 6 poziomow w gore) - jego kolor ustawia BkButtonSkin (skora, jasny napis).</summary>
        private static bool InButton(Widget w)
        {
            var p = w != null ? w.ParentWidget : null;
            for (int i = 0; i < 6 && p != null; i++, p = p.ParentWidget) if (p is ButtonWidget) return true;
            return false;
        }

        /// <summary>Kolor widzetu = kolor z prefabu (tolerancja 2/255) - kolory, ktore juz podmienilismy, nie lapia sie drugi raz.</summary>
        private static bool Near(Color a, Color b)
        {
            const float t = 2.5f / 255f;
            return Math.Abs(a.Red - b.Red) < t && Math.Abs(a.Green - b.Green) < t && Math.Abs(a.Blue - b.Blue) < t && Math.Abs(a.Alpha - b.Alpha) < t;
        }
    }
}
