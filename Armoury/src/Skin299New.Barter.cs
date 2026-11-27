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
    /// 299r3-nowe-skorki (kryt-r2 R2-22): BARTER - prefab gry SandBox BarterScreen.xml, na mapie drugi film warstwy "MapConversation", w scenie warstwa
    /// "MissionBarter". Znacznik: Widget Id "CenterPanel" (912 x 555 j., Barter\barter_panel - czarny kamien warstwy globalnej).
    ///   - srodek wymiany: obrazek kamienia zdjety, rama gry (Frame1.Border) schowana, pod trescia arkusz B "sheet" (rama czarnego zelaza z mosiezna
    ///     listwa i kutymi narozami, pergamin B 4K) 16 j. od bokow; mosiezny pion (sep_v) miedzy listami ofert;
    ///   - panel podniesiony 24 j. nad dol ekranu (gra: VisualDefinition BottomMenu stawia go 19 j. POD dolem - Cancel/Gift przy krawedzi ekranu);
    ///     pas akcji (Standard.TripleDialogCloseButtons) 32 j. nad dolem arkusza = 16 j. nad rama; listy ofert koncza sie 12 j. nad pasem akcji;
    ///   - boczne panele (LeftPanel/RightPanel, Frame1Brush - pikowana skora z pustym polem pod lista): pedzel przezroczysty, pod trescia panel
    ///     gladkiej ciemnej skory B w ramie zelazo+mosiadz (conv_panel) - bez pikowania i nitow pod pustym miejscem.
    /// Kategorie (R2-1 - paski kryjace liste) naprawia warstwa globalna (glob-sprite). Dane, przeciaganie, przyciski i VM bez zmian.
    /// 299r4-nowe-skorki (kryt-r3 R3-30): tabliczki stron 16 j. od gory ekranu (imie 22 j. - dwie linie mieszcza sie w tabliczce); pasek postepu
    /// oferty (pusta czarna pigulka) schowany, gdy na stole nic nie ma; pusta kolumna oferty - napis "None" (tlumaczenie gry, #6b5535) i znak wodny (tron, alfa 0,12);
    /// gradient przewijania gry (ciemna smuga na pergaminie) schowany; Gift/Offer - glowny przycisk B (mosiezna tabliczka z grawerem), nieaktywny -
    /// pergamin z blado-brazowym napisem; Cancel - bordowa skora B. Stan pigulki i napisow co klatke (BarterFrame).
    /// </summary>
    internal static partial class Skin299New
    {
        private static readonly View _barter = new View("barter");
        private static readonly List<Widget> _btWalk = new List<Widget>();
        private static int _btKids = -1;
        private const string BtHeaderSprite = "Barter\\header_stone";
        private const string BtGradSprite = "General\\CharacterCreation\\character_creation_scroll_gradient";
        private const string BtPillSprite = "Barter\\slider_boxy_canvas";
        private static readonly Color BtEmpty = Color.ConvertStringToColor("#6B5535FF");
        private const float BtHdrTop = -2f;
        // 299r4 (R3-30): panel boczny MarginTop 25 + naglowek PositionYOffset -7 = 18 j.; tabliczka od 16 j.
        // 299r5: przygaszony, odbarwiony mosiadz nieaktywnego Gift (recenzja: 0,78 za malo rozni od aktywnego); napis pelny grawer -
        // kontrast liczony na b_btn_b_main_normal: aktywny 8,5:1, nieaktywny 3,7:1
        private static readonly Color BtDisTint = new Color(0.66f, 0.64f, 0.60f, 1f);
        // 299r4 (R3-30): pigulka postepu, listy ofert i ich napisy "Brak"/znaki wodne - stan co klatke (BarterFrame)
        private static Widget _btPill;
        private static Brush _btSrc;
        private static readonly Widget[] _btOffer = new Widget[2];
        private static readonly Widget[] _btNone = new Widget[2];
        private static readonly Widget[] _btMark = new Widget[2];
        // 299r4 (R3-30): pusta skora pod kategoriami bocznych paneli - slepo tloczony znak (tron, alfa 0,10), gdy lista go nie siega
        private static readonly Widget[] _btSideList = new Widget[2];
        private static readonly Widget[] _btSideMark = new Widget[2];
        private static readonly Color BtEmboss = Color.ConvertStringToColor("#C9A46AFF");
        private const float BtSideMarkSize = 220f;
        // 299r5 (R4-19): tabliczki stron (naglowek imienia) - gorna krawedz zmierzona po ulozeniu, 16 j. od gory ekranu (zdjecie R4: tabliczki
        // uciete u gory mimo wyliczonych 16 j. - VisualDefinition/dwie linie imienia przesuwaja naglowek); korekta MarginTop naglowka z zapisem
        private const float BtHdrGoal = 16f;
        private static readonly Widget[] _btHdrW = new Widget[2];
        private static readonly Widget[] _btHdrTab = new Widget[2];
        private static readonly float[] _btHdrPrevY = { -9999f, -9999f };
        private static readonly float[] _btHdrExtra = new float[2];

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
            _btSrc = null;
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
                int sk = bw.Id == "LeftPanel" ? 0 : 1;
                _btSideList[sk] = c.FindById(bw, sk == 0 ? "LeftPanelListPanel" : "RightPanelListPanel");
                var semb = Art() != null ? Art().Get("menu_emblem") : null;
                var sm = OwnImg(_barter, bw, "bt_side_mark" + sk, semb, 0f, 0f, 0f, 70f, 1);
                if (sm != null)
                {
                    if (sm.WidthSizePolicy != SizePolicy.Fixed) sm.WidthSizePolicy = SizePolicy.Fixed;
                    if (sm.HeightSizePolicy != SizePolicy.Fixed) sm.HeightSizePolicy = SizePolicy.Fixed;
                    if (sm.SuggestedWidth != BtSideMarkSize) { sm.SuggestedWidth = BtSideMarkSize; sm.SuggestedHeight = BtSideMarkSize; }
                    if (sm.HorizontalAlignment != HorizontalAlignment.Center) sm.HorizontalAlignment = HorizontalAlignment.Center;
                    if (sm.VerticalAlignment != VerticalAlignment.Bottom) sm.VerticalAlignment = VerticalAlignment.Bottom;
                    if (sm.Color != BtEmboss) sm.Color = BtEmboss;
                    if (sm.AlphaFactor != 0.10f) sm.AlphaFactor = 0.10f;
                }
                _btSideMark[sk] = sm;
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
                    var tab = NineBg(_barter, w, "bt_hdr_" + bw.Id + hn, "conv_panel", 32f, 6f, BtHdrTop, 6f, 10f, 0);
                    if (hn == 0 && !ReferenceEquals(_btHdrW[sk], w))
                    {
                        _btHdrW[sk] = w; _btHdrTab[sk] = tab; _btHdrPrevY[sk] = -9999f; _btHdrExtra[sk] = 0f;
                    }
                    else if (hn == 0) _btHdrTab[sk] = tab;
                    for (int t = 0; t < w.ChildCount; t++)
                    {
                        var tw = w.GetChild(t) as TextWidget;
                        if (tw == null) continue;   // imie (bezposrednie dziecko naglowka; zloto jest w GoldContainer)
                        var tb = c.Own(tw);
                        if (tb != null) { FontAll(tb, 22); InkOnLeather(tb); }
                        if (_btSrc == null) _btSrc = tw.ReadOnlyBrush;
                    }
                    hn++;
                }
                _btWalk.Clear();
                if (hn == 0) c.Miss("naglowek barteru (header_stone) w " + bw.Id);
            }

            // ---- 299r4 (R3-30): pigulka postepu, gradienty przewijania, puste kolumny, Gift/Cancel B
            _btPill = null;
            Walk(center, _btWalk, 600);
            for (int i = 0; i < _btWalk.Count; i++)
            {
                var w = _btWalk[i];
                if (w is BrushWidget) continue;
                // pigulka: po obrazku albo (warstwa globalna mogla podmienic obrazek) po ukladzie z prefabu - 273 x 28 j., MarginLeft 88, MarginTop 36
                if (_btPill == null && w.ParentWidget == center && w.HeightSizePolicy == SizePolicy.Fixed && Math.Abs(w.SuggestedWidth - 273f) < 1f
                    && Math.Abs(w.SuggestedHeight - 28f) < 1f && Math.Abs(w.MarginTop - 36f) < 1f) { _btPill = w; continue; }
                var os = c.OrigSprite(w);
                string sn = os != null ? os.Name : null;
                if (sn == null) continue;
                if (string.Equals(sn, BtPillSprite, StringComparison.Ordinal)) _btPill = w;
                else if (string.Equals(sn, BtGradSprite, StringComparison.Ordinal)) c.PutVis(w, false);
            }
            _btWalk.Clear();
            if (_btPill == null) c.Miss("pasek postepu oferty (" + BtPillSprite + ")");
            for (int k = 0; k < 2; k++)
            {
                var list = c.FindById(center, k == 0 ? "LeftOfferListPanel" : "RightOfferListPanel");
                var clip = list != null ? list.ParentWidget : null;
                _btOffer[k] = list;
                _btNone[k] = null;
                _btMark[k] = null;
                if (clip == null || clip is ListPanel) { c.Miss("lista oferty " + (k == 0 ? "lewa" : "prawa")); continue; }
                var art = Art();
                var em = art != null ? art.Get("menu_emblem") : null;
                var mk = OwnImg(_barter, clip, "bt_mark" + k, em, 0f, 0f, 0f, 40f, 0);
                if (mk != null)
                {
                    if (mk.WidthSizePolicy != SizePolicy.Fixed) mk.WidthSizePolicy = SizePolicy.Fixed;
                    if (mk.HeightSizePolicy != SizePolicy.Fixed) mk.HeightSizePolicy = SizePolicy.Fixed;
                    if (mk.SuggestedWidth != 150f) mk.SuggestedWidth = 150f;
                    if (mk.SuggestedHeight != 150f) mk.SuggestedHeight = 150f;
                    if (mk.HorizontalAlignment != HorizontalAlignment.Center) mk.HorizontalAlignment = HorizontalAlignment.Center;
                    if (mk.VerticalAlignment != VerticalAlignment.Center) mk.VerticalAlignment = VerticalAlignment.Center;
                    if (mk.Color != BtEmpty) mk.Color = BtEmpty;
                    if (mk.AlphaFactor != 0.12f) mk.AlphaFactor = 0.12f;
                }
                _btMark[k] = mk;
                if (_btSrc != null)
                {
                    var t = c.BText(clip, "bt_none" + k, _btSrc, 24, BtEmpty, 0f, 40f, HorizontalAlignment.Center, VerticalAlignment.Center,
                                    0f, 200f, 0f, 0f, TextHorizontalAlignment.Center, false, true);   // srodek 100 j. pod srodkiem pola - pod znakiem wodnym
                    Scr624Ctx.BSetText(t, new TaleWorlds.Localization.TextObject("{=koX9okuG}None").ToString());   // popr. (recenzja pkt 5): "None" z tlumaczeniem gry, nie polskie "Brak"
                    _btNone[k] = t;
                }
            }
            BtButtons(c, center);
            BarterFrame();
        }

        /// <summary>299r4 (R3-30): pas akcji barteru w stylu B - Gift/Offer (ConfirmButton) glowna mosiezna tabliczka z ciemnym grawerem, nieaktywny -
        /// pergamin (btn_parch_disabled) z blado-brazowym napisem alfa 0,6; Cancel - bordowa skora z jasnym napisem. Tylko wlasne klony pedzli.</summary>
        private static void BtButtons(Scr624Ctx c, Widget center)
        {
            var a = c.A;
            if (a == null) return;
            Sprite mainN = a.Get("btn_b_main_normal"), mainH = a.Get("btn_b_main_hover"), mainP = a.Get("btn_b_main_pressed");
            Sprite canN = a.Get("btn_b_cancel_normal"), canH = a.Get("btn_b_cancel_hover"), canP = a.Get("btn_b_cancel_pressed");
            Sprite dis = a.Get("btn_parch_disabled");
            if (mainN == null || canN == null) { c.Miss("przyciski B (btn_b_main/btn_b_cancel)"); return; }
            for (int k = 0; k < 2; k++)
            {
                var bw = c.FindById(center, k == 0 ? "ConfirmButton" : "CancelButton") as ButtonWidget;
                if (bw == null) { c.Miss(k == 0 ? "Gift/Offer (ConfirmButton)" : "Cancel (CancelButton)"); continue; }
                var b = c.Own(bw);
                if (b == null) continue;
                EnsureStyles(b);
                // 299r5 (R4-19): Gift/Offer nieaktywny = TA SAMA mosiezna tabliczka (przygaszona kolorem warstwy), napis ciemny grawer pelny -
                // kontrast >= 3:1 (pergamin btn_parch_disabled z blado-brazowym napisem byl nieczytelny: "Gift bez napisu")
                if (k == 0) PlateBrush(b, mainN, mainH ?? mainN, mainP ?? mainN, mainH ?? mainN, mainN);
                else PlateBrush(b, canN, canH ?? canN, canP ?? canN, canH ?? canN, canN);
                if (k == 0)
                {
                    // PlateBrush daje Disabled alfa 0,55 - nieaktywny Gift: ta sama tabliczka, pelna alfa, szary kolor warstwy
                    foreach (var st in b.Styles)
                    {
                        var sl = st != null && st.Name == "Disabled" ? st.GetLayer("Default") : null;
                        if (sl != null) { sl.AlphaFactor = 1f; sl.Color = BtDisTint; }
                    }
                }
                Scr624Ctx.ZeroOffsets(b);
                for (int i = 0; i < bw.ChildCount; i++)
                {
                    var tw = bw.GetChild(i) as TextWidget;
                    var tb = tw != null ? c.Own(tw) : null;
                    if (tb == null) continue;
                    EnsureStyles(tb);
                    foreach (var st in tb.Styles)
                    {
                        if (st == null) continue;
                        Color col = k == 0 ? Ink624.Text : Bone;
                        float al = 1f;
                        if (st.Name == "Disabled") { col = k == 0 ? Ink624.Text : Bone; al = k == 0 ? 1f : 0.5f; }
                        else if (k == 1 && st.Name == "Hovered") col = BrassLight;
                        st.FontColor = new Color(col.Red, col.Green, col.Blue, al);
                        st.TextGlowColor = k == 0 ? Clear : Soot;
                        st.TextOutlineAmount = 0f;
                        st.TextBlur = 0f;
                    }
                }
            }
        }

        /// <summary>299r5 (R4-19): gorna krawedz tabliczki strony 16 j. od gory ekranu - pomiar po ulozeniu (pozycja stala 2 klatki - nie w trakcie
        /// wjazdu paneli), korekta MarginTop naglowka gry (z zapisem; 0..80 j.).</summary>
        private static void BtHeaderTop(Scr624Ctx c)
        {
            if (!Geom624.Ok) return;
            for (int k = 0; k < 2; k++)
            {
                var hw = _btHdrW[k];
                var tab = _btHdrTab[k];
                if (hw == null || tab == null || !c.Alive(hw) || tab.ParentWidget != hw) continue;
                var ctx = hw.Context;
                float inv = ctx != null && ctx.CustomInverseScale > 0f ? ctx.CustomInverseScale : 1f;
                float y = Geom624.PosY(tab);
                if (Geom624.SizeY(tab) < 1f) continue;
                if (Math.Abs(y - _btHdrPrevY[k]) > 0.5f) { _btHdrPrevY[k] = y; continue; }
                float need = BtHdrGoal - y * inv;
                if (Math.Abs(need) <= 0.75f) continue;
                float extra = Math.Max(0f, Math.Min(80f, _btHdrExtra[k] + need));
                if (Math.Abs(extra - _btHdrExtra[k]) < 0.25f) continue;
                _btHdrExtra[k] = extra;
                c.Put(hw, F624.MT, c.Orig(hw, F624.MT) + extra);
                _btHdrPrevY[k] = -9999f;
            }
        }

        /// <summary>299r4 (R3-30): co klatke - pigulka postepu tylko przy ofercie na stole, "Brak" i znak wodny tylko w pustej kolumnie.</summary>
        private static void BarterFrame()
        {
            var c = _barter.C;
            if (c.Dead || !c.HasTree) return;
            try
            {
                bool any = false;
                for (int k = 0; k < 2; k++)
                {
                    var l = _btOffer[k];
                    if (l != null && !c.Alive(l)) l = null;
                    int n = 0;
                    for (int i = 0; l != null && i < l.ChildCount; i++) { var ch = l.GetChild(i); if (ch != null && ch.IsVisible && !Scr624Ctx.IsOurs(ch)) n++; }
                    if (n > 0) any = true;
                    var t = _btNone[k];
                    if (t != null && t.IsVisible != (n == 0)) t.IsVisible = n == 0;
                    var m = _btMark[k];
                    if (m != null && m.IsVisible != (n == 0)) m.IsVisible = n == 0;
                }
                if (_btPill != null && c.Alive(_btPill)) c.PutVis(_btPill, any);
                BtHeaderTop(c);
                // znak na pustej skorze bocznego panelu: tylko gdy dol listy kategorii jest min. 24 j. nad znakiem
                for (int k = 0; k < 2; k++)
                {
                    var m = _btSideMark[k];
                    var l = _btSideList[k];
                    if (m == null) continue;
                    bool show = false;
                    if (l != null && c.Alive(l) && Geom624.Ok)
                    {
                        float lb = Geom624.PosY(l) + Geom624.SizeY(l), mt = Geom624.PosY(m);
                        float sc = l.Context != null && l.Context.CustomScale > 0f ? l.Context.CustomScale : 1f;
                        show = Geom624.SizeY(m) > 1f && mt - lb >= 24f * sc;
                    }
                    if (m.IsVisible != show && (show || Geom624.SizeY(m) > 1f || !m.IsVisible)) m.IsVisible = show;
                }
            }
            catch (Exception e) { c.Stumble("BarterFrame", e); }
        }
    }
}
