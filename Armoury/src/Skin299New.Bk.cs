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
    ///      znacznik = widzet papieru arm_tip623_paper; jego rodzic (okno, kolor #EFE3C2) - kolor przezroczysty, papier schowany, pod trescia arkusz B
    ///      "sheet" wspolnej grafiki ekranow (rama czarnego zelaza z mosiezna listwa, kute naroza, pergamin B) wystajacy 14 j. poza tresc.
    ///      Przyciski Arm624Bk.Button (zakladki i akcje) i Popup.OkButton - skora z mosiezna obwodka (btn_parch_*; wybrana zakladka - tab_hover:
    ///      jasniejsza skora z poswiata mosiadzu), napisy w nich - kosc bez obrysu; kreska wybranej zakladki - mosiadz. X (Popup.CloseButton) 44 j.
    ///      (srodek dalej na narozu ramy - marginesy prefabu liczone od srodka).
    ///   b) Okno startu kampanii BK (CampaignStartPopup, Id CraftingOrderPopup): karty (Crafting.Order.Card) w skorze B z mosiezna obwodka
    ///      (card_normal/hover/selected z Nowe299, 9-slice silnika), ciemny gradient karty schowany, pomaranczowa kreska pod nazwa - mosiadz.
    ///      Rama i tlo okna oraz Accept - warstwa globalna GlobalSkin299 (frame_9, canvas, przyciski).
    /// Tresc, dane, VM BK i klikniecia bez zmian.
    /// </summary>
    internal static partial class Skin299New
    {
        private const string BkPaper = "arm_tip623_paper";
        private static readonly string[] BkButton = { "Arm624Bk.Button", "Popup.OkButton" };
        private static readonly string[] BkClose = { "Popup.CloseButton" };
        private static readonly string[] BkCard = { "Crafting.Order.Card" };
        private const string BkCardGradient = "StdAssets\\Popup\\scrollable_field_gradient";
        private static readonly List<Widget> _bkWalk = new List<Widget>();
        private static readonly List<Widget> _bkSub = new List<Widget>();
        private static readonly Color TabLine = Color.ConvertStringToColor("#4A2E18D0");   // kreska wybranej zakladki w kopii Arm624Bk (gen_bk_parch.py)
        private static readonly Color CardLine = Color.ConvertStringToColor("#F09A29FF");  // kreska pod nazwa karty startu (prefab BK)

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

        /// <summary>Znacznik okna: papier naszej kopii Arm624Bk albo okno startu kampanii (Id CraftingOrderPopup). null - okno BK bez naszej skorki.</summary>
        private static Widget BkMark(GauntletLayer layer)
        {
            var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
            if (root == null) return null;
            Walk(root, _bkWalk);
            Widget m = null;
            for (int i = 0; i < _bkWalk.Count && m == null; i++)
            {
                var w = _bkWalk[i];
                if (string.Equals(SpriteName(w), BkPaper, StringComparison.Ordinal) || string.Equals(w.Id, "CraftingOrderPopup", StringComparison.Ordinal)) m = w;
            }
            _bkWalk.Clear();
            return m;
        }

        private static void ApplyBk(Scr624Ctx c)
        {
            var root = c.Root;
            if (root == null || c.A == null) return;
            Sprite bn = c.A.Get("btn_parch_normal"), bh = c.A.Get("btn_parch_hover"), bp = c.A.Get("btn_parch_pressed"), bd = c.A.Get("btn_parch_disabled");
            Sprite tsel = c.A.Get("tab_hover");
            var art = Art();
            Sprite cn = art != null ? art.Get("card_normal") : null, ch = art != null ? art.Get("card_hover") : null, cs = art != null ? art.Get("card_selected") : null;
            int sheets = 0;
            Walk(root, _bkWalk);
            for (int i = 0; i < _bkWalk.Count; i++)
            {
                var w = _bkWalk[i];
                // a) okno kopii Arm624Bk: arkusz B pod trescia
                if (string.Equals(SpriteName(w), BkPaper, StringComparison.Ordinal) && w.ParentWidget != null)
                {
                    var win = w.ParentWidget;
                    c.PutVis(w, false);
                    c.PutCol(win, Clear);
                    if (c.InsertBg(win, "n299_bk_sheet_" + sheets, "sheet", -14f, -14f, -14f, -14f, 1f, 0) == null) c.Miss("arkusz 'sheet' grafiki ekranow B");
                    sheets++;
                    continue;
                }
                var bw = w as BrushWidget;
                if (bw == null) continue;
                var game = c.GameBrush(bw);
                if (game == null) continue;
                if (NamedAny(game, BkButton))
                {
                    var b = c.Own(bw);
                    if (b != null && bn != null) { PlateBrush(b, bn, bh, bp, tsel ?? bh, bd); Scr624Ctx.ZeroOffsets(b); }
                    // napisy i kreska wybranej zakladki w przycisku
                    Walk(bw, _bkSub, 64);
                    for (int k = 1; k < _bkSub.Count; k++)
                    {
                        var x = _bkSub[k];
                        var tw = x as BrushWidget;
                        if (tw is TextWidget || tw is RichTextWidget)
                        {
                            var tb = c.Own(tw);
                            if (tb != null) InkOnLeather(tb);
                        }
                        else if (!(x is BrushWidget) && Near(x.Color, TabLine)) c.PutCol(x, Brass);
                    }
                    _bkSub.Clear();
                }
                else if (NamedAny(game, BkClose))
                {
                    c.Put(bw, F624.SW, 44f);
                    c.Put(bw, F624.SH, 44f);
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
            }
            _bkWalk.Clear();
        }

        /// <summary>Kolor widzetu = kolor z prefabu (tolerancja 2/255) - kolory, ktore juz podmienilismy, nie lapia sie drugi raz.</summary>
        private static bool Near(Color a, Color b)
        {
            const float t = 2.5f / 255f;
            return Math.Abs(a.Red - b.Red) < t && Math.Abs(a.Green - b.Green) < t && Math.Abs(a.Blue - b.Blue) < t && Math.Abs(a.Alpha - b.Alpha) < t;
        }
    }
}
