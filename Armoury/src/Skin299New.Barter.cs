using System;
using System.Collections.Generic;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 299r3-nowe-skorki (kryt-r2 R2-22): BARTER - prefab gry SandBox BarterScreen.xml, na mapie drugi film warstwy "MapConversation", w scenie warstwa
    /// "MissionBarter". Znacznik: Widget Id "CenterPanel" (912 x 555 j., Barter\barter_panel - czarny kamien warstwy globalnej).
    ///   - srodek wymiany: obrazek kamienia zdjety, rama gry (Frame1.Border) schowana, pod trescia arkusz B "sheet" (rama czarnego zelaza z mosiezna
    ///     listwa i kutymi narozami, pergamin B 4K) 16 j. od bokow; mosiezny pion (sep_v) miedzy listami ofert;
    ///   - panel podniesiony 24 j. nad dol ekranu (gra: VisualDefinition BottomMenu stawia go 19 j. POD dolem - Cancel/Gift przy krawedzi ekranu);
    ///     pas akcji (Standard.TripleDialogCloseButtons) 32 j. nad dolem arkusza = 16 j. nad rama; listy ofert koncza sie 12 j. nad pasem akcji;
    ///   - boczne panele (LeftPanel/RightPanel, Frame1Brush - pikowana skora z pustym polem pod lista): pedzel przezroczysty, pod trescia panel
    ///     gladkiej ciemnej skory B w ramie zelazo+mosiadz (conv_panel) - bez pikowania i nitow pod pustym miejscem.
    /// Kategorie (R2-1 - paski kryjace liste) naprawia warstwa globalna (glob-sprite). Dane, przeciaganie, przyciski i VM bez zmian.
    /// </summary>
    internal static partial class Skin299New
    {
        private static readonly View _barter = new View("barter");
        private static readonly List<Widget> _btWalk = new List<Widget>();
        private static int _btKids = -1;
        private const string BtHeaderSprite = "Barter\\header_stone";

        private static GauntletLayer BarterLayer(ScreenBase top)
        {
            return FindLayer(top, "MapConversation") ?? FindLayer(top, "MissionBarter");
        }

        /// <summary>Barter na mapie to DRUGI film warstwy rozmowy - pierwszy widzet korzenia sie nie zmienia; test liczby dzieci korzenia co klatke.</summary>
        private static bool BarterFresh(ScreenBase top)
        {
            if (_barter.C.Dead) return false;
            var l = BarterLayer(top);
            var root = l != null && l.UIContext != null ? l.UIContext.Root : null;
            int n = root != null ? root.ChildCount : -1;
            if (n == _btKids) return Fresh(_barter, top, BarterLayer);
            _btKids = n;
            return true;
        }

        private static void BarterTick(ScreenBase top, bool styleB)
        {
            var v = _barter;
            var c = v.C;
            if (c.Dead) return;
            var real = BarterLayer(top);
            var layer = styleB ? real : null;
            Widget mark = null;
            var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
            if (root != null && root.ChildCount > 0)
            {
                if (c.HasTree && c.Mark != null && ReferenceEquals(c.Layer, layer) && c.LayerLive() && c.Alive(c.Mark)) mark = c.Mark;
                else
                {
                    for (int r = root.ChildCount - 1; r >= 0 && mark == null; r--)
                    {
                        Walk(root.GetChild(r), _btWalk, 400);
                        for (int i = 0; i < _btWalk.Count && mark == null; i++)
                        {
                            var w = _btWalk[i];
                            // recenzja 299r3 (pkt 6): po Id i rodzenstwie LeftPanel/RightPanel - nie po nazwie obrazka (glob-sprite moze go podmienic)
                            if (!(w is BrushWidget) && string.Equals(w.Id, "CenterPanel", StringComparison.Ordinal) && BtHasSides(w)) mark = w;
                        }
                        _btWalk.Clear();
                    }
                }
            }
            if (mark != null && (B() == null || Art() == null)) mark = null;
            Run(v, top, layer, mark, _b, ApplyBarter);
            Seen(v, real);
        }

        private static bool BtHasSides(Widget center)
        {
            var p = center.ParentWidget;
            for (int i = 0; p != null && i < p.ChildCount; i++)
            {
                var ch = p.GetChild(i);
                if (ch != null && (ch.Id == "LeftPanel" || ch.Id == "RightPanel")) return true;
            }
            return false;
        }

        private const float BtLift = 19f + 24f;   // VisualDefinition BottomMenu: PositionYOffset 19 (pod dolem ekranu) + 24 j. nad dolem
        private const float BtActMB = 32f;        // pas akcji nad dolem arkusza (rama ok. 16 j. + 16 j.)

        private static void ApplyBarter(Scr624Ctx c)
        {
            var center = c.Mark;
            var screen = center != null ? center.ParentWidget : null;
            if (center == null || screen == null || c.A == null) return;

            c.PutSpr(center, null);
            c.Put(center, F624.MB, BtLift);
            if (c.InsertBg(center, "bt_sheet", "sheet", 16f, 8f, 16f, 0f, 1f, 0) == null) c.Miss("arkusz 'sheet' grafiki ekranow B");

            float actH = 0f;
            Widget acts = null;
            for (int i = 0; i < center.ChildCount; i++)
            {
                var ch = center.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var bw = ch as BrushWidget;
                if (bw != null && ch.GetType() == typeof(BrushWidget) && string.Equals(Scr624Ctx.BaseName(c.GameBrush(bw)), "Frame1.Border", StringComparison.Ordinal))
                {
                    c.PutVis(ch, false);
                    continue;
                }
                if (ch.GetType().Name == "DialogButtonsParentWidget") { acts = ch; actH = ch.SuggestedHeight; }
            }
            if (acts != null) c.Put(acts, F624.MB, BtActMB);
            else c.Miss("pas akcji barteru (DialogButtonsParentWidget)");
            if (actH <= 0f) actH = 64f;
            float listMB = BtActMB + actH + 12f;

            // listy ofert: dwa widzety 398 x 370 j. przy dole (MarginBottom 88)
            for (int i = 0; i < center.ChildCount; i++)
            {
                var ch = center.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch) || ch.HeightSizePolicy != SizePolicy.Fixed || ch.VerticalAlignment != VerticalAlignment.Bottom) continue;
                if (Math.Abs(c.Orig(ch, F624.SW) - 398f) > 1f || Math.Abs(c.Orig(ch, F624.SH) - 370f) > 1f) continue;
                float omb = c.Orig(ch, F624.MB);
                c.Put(ch, F624.MB, listMB);
                c.Put(ch, F624.SH, Math.Max(200f, 370f - Math.Max(0f, listMB - omb)));
            }
            var sep = c.InsertBg(center, "bt_sep", "sep_v", 0f, 100f, 0f, listMB, 1f, 1);
            if (sep != null)
            {
                if (sep.WidthSizePolicy != SizePolicy.Fixed) sep.WidthSizePolicy = SizePolicy.Fixed;
                if (sep.SuggestedWidth != 6f) sep.SuggestedWidth = 6f;
                if (sep.HorizontalAlignment != HorizontalAlignment.Center) sep.HorizontalAlignment = HorizontalAlignment.Center;
            }

            // boczne panele: skora B z faktura i slepym tloczeniem w ramie (recenzja 299r3: bt_panel zamiast plaskiej conv_panel; bez nowej
            // grafiki - conv_panel)
            string side = Art() != null && Art().Get("bt_panel_c") != null ? "bt_panel" : "conv_panel";
            float sideC = side == "bt_panel" ? 48f : 32f;
            for (int i = 0; i < screen.ChildCount; i++)
            {
                var bw = screen.GetChild(i) as BrushWidget;
                if (bw == null || (bw.Id != "LeftPanel" && bw.Id != "RightPanel")) continue;
                var b = c.Own(bw);
                if (b != null) Scr624Ctx.HideLayers(b);
                NineBg(_barter, bw, "bt_" + bw.Id, side, sideC, 0f, 0f, 0f, 0f, 0);
                // recenzja 299r3: kamienny naglowek (header_stone 496 x 104 j.: imie, zloto, portret) -> tabliczka skory B w ramie zelazo+mosiadz
                Walk(bw, _btWalk, 400);
                int hn = 0;
                for (int k = 0; k < _btWalk.Count; k++)
                {
                    var w = _btWalk[k];
                    if (w is BrushWidget || Scr624Ctx.IsOurs(w)) continue;
                    var os = c.OrigSprite(w);
                    if (os == null || !string.Equals(os.Name, BtHeaderSprite, StringComparison.Ordinal)) continue;
                    c.PutSpr(w, null);
                    NineBg(_barter, w, "bt_hdr_" + bw.Id + hn, "conv_panel", 32f, 6f, 12f, 6f, 10f, 0);
                    hn++;
                }
                _btWalk.Clear();
                if (hn == 0) c.Miss("naglowek barteru (header_stone) w " + bw.Id);
            }
        }
    }
}
