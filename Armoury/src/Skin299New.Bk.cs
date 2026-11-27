using System;
using System.Collections.Generic;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Layout;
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
        private static readonly List<Widget> _bkOrig = new List<Widget>();      // 299r3: oryginalne okna BK z arkuszem B (biezacy przeglad)
        private static bool _orderCards;   // 299r5: biezace okno CraftingOrderPopup ma karty (start kampanii / wybor wiary, nie malzenstwo)
        private static bool _orderFaith;   // 299r5 recenzja: karty z herbem (ReligionStartPopup) - wybor wiary, inny kartusz
        private static readonly string[] BkTitleBrushes = { "Arm624Bk.Encyclopedia.SubPage.Title.Text", "Arm624Bk.OverlayPopup.ButtonText" };
        private static readonly Color TabLine = Color.ConvertStringToColor("#4A2E18D0");   // kreska wybranej zakladki w kopii Arm624Bk (gen_bk_parch.py)
        private static readonly Color FrameInk = Color.ConvertStringToColor("#4A2E18E0");  // ramka atramentu kopii Arm624Bk ("Frame Border")
        private static readonly Color CardLine = Color.ConvertStringToColor("#F09A29FF");  // kreska pod nazwa karty startu (prefab BK)
        private static readonly Color ValueInk = Color.ConvertStringToColor("#4F3A12FF");
        private static readonly Color PlusInk = Color.ConvertStringToColor("#3F6B2AFF");
        private static readonly Color MinusInk = Color.ConvertStringToColor("#8E2A1AFF");
        private static readonly Color TitleInk = Color.ConvertStringToColor("#3A2A18FF");
        // rozmiary przyciskow akcji w Nowe299 (tools/stylB/nowe/nowe.py BK_BUTTONS)
        private static readonly int[][] BkSizes = { new[] { 280, 48 }, new[] { 240, 48 }, new[] { 200, 48 }, new[] { 150, 60 }, new[] { 120, 40 }, new[] { 360, 40 } };

        /// <summary>299r3: warstwa popupu Diplomacy (pierwsza z DiplLayers z trescia), a bez niej - warstwa okien BK na mapie.</summary>
        private static GauntletLayer BkLayer(ScreenBase top)
        {
            _bkOwner = top;
            var l = DiplLayer(top) ?? FindLayer(top, BkParch624.LayerName) ?? BkMapLayer(top);   // 299r5 (R4-38): popup malzenstwa pod rozmowa
            BkPoke(l);
            // 299r4 (R3-34): arkusz-rodzenstwo popupu Diplomacy (tlo CoverChildren) kopiuje polozenie i zmierzony rozmiar tla co klatke
            // (BkLayer wola Fresh z AppTick co klatke) - bez skoku po zmianie listy lenn
            var c = _bk.C;
            if (c.HasTree && !c.Dead) { try { c.Frame(); } catch (Exception e) { Stumble("BkFrame", e); } }
            try { FadeFrame(); SelBarFrame(); } catch (Exception e) { Stumble("BkFade", e); }
            return l;
        }

        private static int _bkAgain;       // 299r3 recenzja: ponowny przeglad w nastepnej klatce (uklad jeszcze niepoliczony)
        private static int _bkRetries;     // ile ponowien dla biezacego znacznika (najwyzej 12)
        private static Widget _bkRetryMark;
        private static bool _kdVisSeen;

        /// <summary>299r3 recenzja (miganie 0,5 s): BkLayer wola Fresh co klatke - gdy panel BK w ekranie krolestwa zmienil widocznosc albo przeglad
        /// prosil o ponowienie po pierwszej klatce, Tag0 widoku dostaje inny widzet (Fresh widzi zmiane i przeglad idzie od razu, bez blysku gry).</summary>
        private static void BkPoke(GauntletLayer l)
        {
            bool force = false;
            if (_bkAgain > 0) { _bkAgain--; force = true; }
            var p = _kdBkPanel;
            bool vis = p != null && p.IsVisible;
            if (vis != _kdVisSeen) { _kdVisSeen = vis; force = true; }
            if (!force) return;
            var root = l != null && l.UIContext != null ? l.UIContext.Root : null;
            Widget tag = root ?? p ?? _bk.C.Mark;
            if (tag != null) _bk.Tag0 = tag;   // korzen nigdy nie jest swoim pierwszym dzieckiem, panel/znacznik - nie jest pierwszym dzieckiem korzenia warstwy BK
        }

        /// <summary>Przeglad potrzebuje ukladu (Geom624 = 0 w pierwszej klatce po otwarciu) - jeszcze raz w nastepnej klatce, najwyzej 12 razy na znacznik.</summary>
        private static void BkRetry(Widget mark)
        {
            if (!ReferenceEquals(mark, _bkRetryMark)) { _bkRetryMark = mark; _bkRetries = 0; }
            if (_bkRetries >= 12) return;
            _bkRetries++;
            _bkAgain = 2;   // jedno zuzywa wywolanie BkLayer z BkTick w tej samej klatce
        }

        private static void BkTick(ScreenBase top, bool styleB)
        {
            var v = _bk;
            var c = v.C;
            if (c.Dead) return;
            var real = BkLayer(top);
            var owner = _bkOwner ?? top;
            var layer = styleB ? real : null;
            Widget mark = null;
            var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
            if (root != null)
            {
                bool same = ReferenceEquals(root, v.SeenRoot) && ReferenceEquals(v.Tag0, root.ChildCount > 0 ? root.GetChild(0) : null);
                if (same && c.HasTree && c.Mark != null && ReferenceEquals(c.Layer, layer) && c.LayerLive() && c.Alive(c.Mark)) mark = c.Mark;
                else mark = IsDiplLayer(layer) ? DiplMark(layer) : BkMark(layer);
            }
            // 299r3 (R2-27/R2-28): bez okna BK/Diplomacy - tresc BK w ekranie krolestwa (BannerKingsPanel, widoczny)
            if (mark == null && styleB)
            {
                Widget p;
                var kl = KdBkLayer(top, out p);
                if (p != null) { layer = kl; mark = p; owner = top; }
            }
            if (mark != null && B() == null) mark = null;
            Run(v, owner, layer, mark, _b, ApplyBk);
            if (_kdFlip.Count > 0 && (!c.HasRecords || c.Dead)) KdUnflip();   // wyglad gry (wylacznik, zamkniete okno) - stosy jak w prefabie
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
                else if (orig == null && (string.Equals(sn, BkOrigCanvas, StringComparison.Ordinal)
                                          || (sn == null && _bk.C.OrigSprite(w) != null && string.Equals(_bk.C.OrigSprite(w).Name, BkOrigCanvas, StringComparison.Ordinal)))) orig = w;   // 299r3: tlo juz zdjete (arkusz B)
            }
            _bkWalk.Clear();
            return m ?? orig;
        }

        private static void ApplyBk(Scr624Ctx c)
        {
            var root = c.Root;
            if (root == null || c.A == null) return;
            if (IsDiplLayer(c.Layer)) { ApplyDipl(c); return; }                                    // 299r3 R2-32: popupy Diplomacy
            if (c.Mark != null && (c.Mark.Id == KdBkPanelId || c.Mark.Id == ClanCourtId)) { ApplyBkKingdom(c); return; }   // 299r3 R2-27/28 (299r4 R3-37: dwor rodu)
            Sprite bn = c.A.Get("btn_parch_normal"), bh = c.A.Get("btn_parch_hover"), bp = c.A.Get("btn_parch_pressed"), bd = c.A.Get("btn_parch_disabled");
            var art = Art();
            Sprite cn = art != null ? art.Get("card_normal") : null, ch = art != null ? art.Get("card_hover") : null, cs = art != null ? art.Get("card_selected") : null;
            int sheets = 0;
            _bkSheets.Clear();
            _bkOrange.Clear();
            _orderCards = false;
            _orderFaith = false;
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
                // c) oryginalne okno BK (religie, projekty wsi) - 299r3 (R2-31): arkusz B (pergamin + rama zelaza) jak okna kopii, napisy atramentem
                //    (BkPost po przegladzie); bez grafiki arkusza - jak dotad ciemna skora B pod jasnym napisem BK
                var os = c.OrigSprite(w);
                if (os != null && string.Equals(os.Name, BkOrigCanvas, StringComparison.Ordinal))
                {
                    for (int k = 0; k < w.ChildCount; k++)
                    {
                        var g = w.GetChild(k);
                        if (g != null && !(g is BrushWidget) && string.Equals(SpriteName(g), BkCanvasGradient, StringComparison.Ordinal)) c.PutVis(g, false);
                    }
                    if (c.InsertBg(w, "n299_bk_orig_" + _bkOrig.Count, "sheet", -14f, -14f, -14f, -14f, 1f, 0) != null) { c.PutSpr(w, null); _bkOrig.Add(w); continue; }
                    var lea = art != null ? art.Get("bk_leather") : null;
                    if (lea == null) { c.Miss("obrazek bk_leather (Nowe299)"); continue; }
                    c.PutSpr(w, lea);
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
                    // 299r3 (R2-33): w popupach CraftingOrderPopup (malzenstwo, start kampanii) X zawsze 32 j. (kute kolko warstwy globalnej)
                    if (InOrderPopup(bw)) { c.Put(bw, F624.SW, 32f); c.Put(bw, F624.SH, 32f); }
                    else
                    {
                        if (bw.SuggestedWidth > 44.5f) c.Put(bw, F624.SW, 44f);
                        if (bw.SuggestedHeight > 44.5f) c.Put(bw, F624.SH, 44f);
                    }
                }
                else if (cn != null && NamedAny(game, BkCard))
                {
                    var b = c.Own(bw);
                    if (b != null) PlateBrush(b, cn, ch, ch, cs, cn);
                    _orderCards = true;
                    Walk(bw, _bkSub, 400);
                    for (int k = 1; k < _bkSub.Count; k++)
                    {
                        var x = _bkSub[k];
                        var xb = x as BrushWidget;
                        if (xb is TextWidget && Scr624Ctx.BaseName(c.GameBrush(xb)) == "Crafting.Order.Card.Header")
                        {
                            // 299r5 (R4-38): tytuly kart jedna wielkoscia (gra zmniejszala dlugie - "Robbed Caravaneer")
                            var hb = c.Own(xb);
                            if (hb != null) SetFont(hb, null, 22);
                            continue;
                        }
                        if (Scr624Ctx.IsType(x.GetType(), "MaskedTextureWidget")) _orderFaith = true;   // herb religii - ReligionStartPopup
                        if (x is BrushWidget) continue;
                        if (string.Equals(SpriteName(x), BkCardGradient, StringComparison.Ordinal)) c.PutVis(x, false);
                        else if (Near(x.Color, CardLine)) c.PutCol(x, BrassMid);
                    }
                    _bkSub.Clear();
                }
                else if (bw is TextWidget || bw is RichTextWidget)
                {
                    // 299r3 (R2-30): nazwa krolestwa i naglowki sekcji kopii (pomaranczowe na zdjeciach r2) - zawsze #3A2A18, poza przyciskami
                    Color? want = NamedAny(game, BkValue) ? ValueInk : NamedAny(game, BkPositive) ? PlusInk : NamedAny(game, BkNegative) ? MinusInk
                                  : NamedAny(game, BkTitleBrushes) && !InButton(bw) ? TitleInk : (Color?)null;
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
            BkPost(c, art);                 // 299r3: suwaki B, maski z gradientem, popupy CraftingOrderPopup, okna oryginalne BK
            _bkSheets.Clear();
            _bkOrig.Clear();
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
                // 299r3 (R2-29): zakladki jak ekrany B (skora z nitami, wybrana - jasny pergamin); bez nich - bk_tab_* z Nowe299
                Sprite tn = c.A.Get("tab_normal"), th = c.A.Get("tab_hover"), ts = c.A.Get("tab_selected");
                if (tn == null || ts == null) { tn = art != null ? art.Get("bk_tab_normal") : null; th = art != null ? art.Get("bk_tab_hover") : null; ts = art != null ? art.Get("bk_tab_selected") : null; }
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
                    // 299r4 (R3-40 Kultury): stan nieaktywny B - wyblakla tabliczka btn_parch_disabled grafiki ekranow (wczesniej = zwykla, "Change
                    // Fascination" nieaktywne wygladalo jak aktywne)
                    PlateBrush(b, n, h, p, h ?? n, bd ?? n);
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
                    if (!tab)
                    {
                        // 299r5 (R4-35): stan nieaktywny B - kosc z alfa 0,75 na szarej tabliczce btn_parch_disabled (recenzja: ciemny atrament dawal
                        // ok. 1,3:1, kosc >= 3:1)
                        var dis = tb.GetStyle("Disabled");
                        if (dis != null) { dis.FontColor = new Color(Bone.Red, Bone.Green, Bone.Blue, 0.75f); dis.TextGlowColor = Soot; }
                    }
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

    /// <summary>
    /// 299r3 (kryt-r2 R2-27..R2-33) - dalsza czesc skorki BK / Diplomacy (ten sam widok _bk, ten sam zapis i cofanie Scr624Ctx):
    ///   - popupy Diplomacy (warstwy GoldDonationLayer, GrantFiefLayer, RebelFactionsLayer, WarDetailLayer): jeden szablon popupu B - arkusz "sheet"
    ///     (pergamin + rama zelaza z mosiezna listwa) zamiast pikowanej skory (canvas / Frame1Canvas schowane, ramki Popup.Frame / Frame1.Border
    ///     bez warstw - rama jest w arkuszu), jasne napisy atramentem (InkPass; przyciski, herby i tabliczki bez zmian); darowizna - suwak na torze
    ///     B (sprite'y SPGeneral\SPOptions warstwy globalnej), Cancel/Accept w pasie akcji wewnatrz ramy (16 j. od dolu); raport wojny - pergamin
    ///     zamiast Standard.Background, procent War Exhaustion na tabliczce skory (podpis jasny na herbie); buntownicy - "Factions" w naszym kartuszu wewnatrz ramy,
    ///     okno nizsze, X na narozu;
    ///   - tresc BK w ekranie krolestwa (BannerKingsPanel; ekran skorkuje ScreenSkin624.Kingdom - tu TYLKO uklad, pismo opisow i widocznosc):
    ///     ScrollablePanel z marginesem 24 j. (dol 48), przycisk ustroju szerszy o napis + 32 j., puste kafle dziedzicow ukryte, ramki portretow
    ///     stalej wysokosci i podpisy 6 j. pod ramka, opisy pismem tekstowym (wersaliki tylko w naglowkach) 18 j., napis nieaktywnego przycisku
    ///     jasniejszy, dwor: kolumna lokalizacji szersza, naglowki 22 j. z odstepem 16 j., pusta skrzynka pod lista ukryta, tresc krotsza od
    ///     arkusza - na srodku;
    ///   - okna BK: suwaki B (sznur + zlota galka pionowo, lozysko + skora poziomo), maska drzewa z gradientem pergaminu (obrazek z gradientem alfy 32 j., dol i prawo bez nakladania),
    ///     okna oryginalne BK (projekty wsi, religie) na arkuszu B z atramentem, pusty krag projektu ukryty, napis wychodzacy za rame zawijany;
    ///   - popupy CraftingOrderPopup (malzenstwo, start kampanii): checkbox B (Crafting\checkbox_* warstwy globalnej, 24 j.), podpis PROPOSER /
    ///     PROPOSED 16 j. pod slotem, X 32 j., Accept w pasie akcji 16 j. pod polem kart.
    /// </summary>
    internal static partial class Skin299New
    {
        private static readonly string[] DiplLayers = { "GoldDonationLayer", "GrantFiefLayer", "RebelFactionsLayer", "WarDetailLayer" };
        private const string KdBkPanelId = "BannerKingsPanel";
        private const string ClanCourtId = "ClanCourtWidget";   // 299r4 (R3-37): dwor BK w ekranie rodu (ClanCourt.xml z BannerKingsCouncil)
        private static Scr624 _kdScr = Scr624.Kingdom;          // ekran biezacego przegladu ApplyBkKingdom (czyja skorka ma klony napisow)
        private static readonly Color ParchFade = Color.ConvertStringToColor("#CCAA6CFF");   // srednia pergaminu arkusza na zdjeciach r2 (maska drzewa)
        private static readonly List<Widget> _dpW = new List<Widget>();
        private static readonly List<BrushWidget> _dpFrames = new List<BrushWidget>();
        private static readonly HashSet<Widget> _dpKeep = new HashSet<Widget>();
        private static readonly List<Widget> _kdW = new List<Widget>();
        private static readonly List<Widget> _bpW = new List<Widget>();
        private static readonly List<Widget> _kdFind = new List<Widget>();
        private static readonly Func<Widget, bool> _diplExcept = DiplExcept;
        private static readonly Func<Widget, bool> _bkInkExcept = BkInkExcept;
        private static GauntletLayer _kdBkLayer;
        private static Widget _kdBkPanel, _kdMissRoot, _kdMissFirst;
        private static int _kdMissTick;
        private static TaleWorlds.TwoDimension.Font _bodyFont;
        private static bool _bodyFontTried;
        private static readonly Dictionary<Type, System.Reflection.PropertyInfo> _strProps = new Dictionary<Type, System.Reflection.PropertyInfo>();

        // ------------------------------------------------------------ warstwy

        private static GauntletLayer DiplLayer(ScreenBase top)
        {
            if (top == null) return null;
            for (int i = 0; i < DiplLayers.Length; i++)
            {
                var l = FindLayer(top, DiplLayers[i]);
                var r = l != null && l.UIContext != null ? l.UIContext.Root : null;
                if (r != null && r.ChildCount > 0) return l;
            }
            return null;
        }

        private static bool IsDiplLayer(GauntletLayer l) { return l != null && Array.IndexOf(DiplLayers, l.Name) >= 0; }

        /// <summary>Znacznik popupu Diplomacy: korzen filmu (pierwsze dziecko korzenia warstwy).</summary>
        private static Widget DiplMark(GauntletLayer l)
        {
            var r = l != null && l.UIContext != null ? l.UIContext.Root : null;
            return r != null && r.ChildCount > 0 ? r.GetChild(0) : null;
        }

        /// <summary>Ekran krolestwa z wstawka BK: warstwa i BannerKingsPanel (null, gdy panel niewidoczny - inna zakladka). Szukanie po drzewie raz
        /// na nowy korzen; potem tylko test, czy panel dalej wisi w tym drzewie.</summary>
        private static GauntletLayer KdBkLayer(ScreenBase top, out Widget panel)
        {
            panel = null;
            string tn = top != null ? top.GetType().Name : null;
            string pid = tn == null ? null : tn.IndexOf("Kingdom", StringComparison.Ordinal) >= 0 ? KdBkPanelId : tn.IndexOf("Clan", StringComparison.Ordinal) >= 0 ? ClanCourtId : null;
            if (pid == null) { _kdBkLayer = null; _kdBkPanel = null; return null; }
            if (_kdBkPanel != null && _kdBkPanel.Id != pid) { _kdBkLayer = null; _kdBkPanel = null; }
            var ls = top.Layers;
            if (ls == null) return null;
            if (_kdBkLayer != null && _kdBkPanel != null)
            {
                bool there = false;
                for (int i = 0; i < ls.Count && !there; i++) there = ReferenceEquals(ls[i], _kdBkLayer);
                var r = _kdBkLayer.UIContext != null ? _kdBkLayer.UIContext.Root : null;
                if (there && r != null && Attached(_kdBkPanel, r))
                {
                    panel = _kdBkPanel.IsVisible ? _kdBkPanel : null;
                    return _kdBkLayer;
                }
                _kdBkLayer = null; _kdBkPanel = null;
            }
            for (int i = 0; i < ls.Count; i++)
            {
                var g = ls[i] as GauntletLayer;
                var r = g != null && g.UIContext != null ? g.UIContext.Root : null;
                if (r == null || r.ChildCount == 0) continue;
                // recenzja r4 (pkt 4): pamiec "nie ma panelu" najwyzej 1 s - ClanCourtWidget / BannerKingsPanel moze powstac gleboko w drzewie dopiero
                // po przelaczeniu zakladki (pierwsze dziecko korzenia to samo)
                if (ReferenceEquals(r, _kdMissRoot) && ReferenceEquals(r.GetChild(0), _kdMissFirst) && unchecked(Environment.TickCount - _kdMissTick) < 1000) continue;
                Walk(r, _kdFind, 20000);
                Widget found = null;
                for (int k = 0; k < _kdFind.Count && found == null; k++) if (_kdFind[k].Id == pid) found = _kdFind[k];
                _kdFind.Clear();
                if (found == null) { _kdMissRoot = r; _kdMissFirst = r.GetChild(0); _kdMissTick = Environment.TickCount; continue; }
                _kdBkLayer = g; _kdBkPanel = found;
                panel = found.IsVisible ? found : null;
                return g;
            }
            return null;
        }

        private static bool Attached(Widget w, Widget root)
        {
            for (int i = 0; i < 80 && w != null; i++, w = w.ParentWidget) if (ReferenceEquals(w, root)) return true;
            return false;
        }

        /// <summary>Widzet i wszyscy rodzice do top widoczni.</summary>
        private static bool Shown(Widget w, Widget top)
        {
            for (int i = 0; i < 60 && w != null; i++, w = w.ParentWidget)
            {
                if (!w.IsVisible) return false;
                if (ReferenceEquals(w, top)) return true;
            }
            return true;
        }

        private static bool InOrderPopup(Widget w)
        {
            for (int i = 0; i < 24 && w != null; i++, w = w.ParentWidget) if (w.Id == "CraftingOrderPopup") return true;
            return false;
        }

        private static bool Under(Widget w, List<Widget> tops)
        {
            for (int i = 0; i < 40 && w != null; i++, w = w.ParentWidget) if (tops.Contains(w)) return true;
            return false;
        }

        // ------------------------------------------------------------ male pomocniki

        private static string TextOf(Widget w)
        {
            var t = w as TextWidget;
            if (t != null) return t.Text;
            var r = w as RichTextWidget;
            return r != null ? r.Text : null;
        }

        /// <summary>Wlasnosc tekstowa widzetu po nazwie (ImageIdentifierWidget.ImageId, DevelopmentItemVisualWidget.SpriteCode) - bez referencji typow.</summary>
        private static string StrProp(Widget w, string name)
        {
            if (w == null) return null;
            var t = w.GetType();
            System.Reflection.PropertyInfo p;
            if (!_strProps.TryGetValue(t, out p))
            {
                p = t.GetProperty(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
                if (p != null && p.PropertyType != typeof(string)) p = null;
                _strProps[t] = p;
            }
            try { return p != null ? p.GetValue(w, null) as string : null; } catch { return null; }
        }

        private static Sprite GameSprite(string name)
        {
            try { var sd = UIResourceManager.SpriteData; return sd != null ? sd.GetSprite(name) : null; } catch { return null; }
        }

        private static string OrigSpriteName(Scr624Ctx c, Widget w)
        {
            if (w == null || w is BrushWidget) return null;
            var s = c.OrigSprite(w);
            return s != null ? s.Name : null;
        }

        /// <summary>Kazda warstwa pedzla z obrazkiem (podstawa i style) - nowy obrazek, kolor bialy.</summary>
        private static void AllLayerSprites(Brush b, Sprite s)
        {
            if (b == null || s == null) return;
            var names = new List<string>();
            foreach (var l in b.Layers) if (l != null && l.Sprite != null) names.Add(l.Name);
            if (names.Count == 0 && b.GetLayer("Default") != null) names.Add("Default");
            foreach (var n in names) Scr624Ctx.LayerSprite(b, n, s, true);
        }

        /// <summary>Pismo tekstowe (opisy BK) - pismo pedzla Encyclopedia.SubPage.Info.Text gry.</summary>
        private static TaleWorlds.TwoDimension.Font BodyFont()
        {
            if (_bodyFontTried) return _bodyFont;
            _bodyFontTried = true;
            try
            {
                var bf = UIResourceManager.BrushFactory;
                var b = bf != null ? bf.GetBrush("Encyclopedia.SubPage.Info.Text") : null;
                _bodyFont = b != null ? b.Font : null;
            }
            catch { _bodyFont = null; }
            if (_bodyFont == null) Log.Info(P + "brak pisma Encyclopedia.SubPage.Info.Text - opisy BK zostaja pismem naglowkow.");
            return _bodyFont;
        }

        private static void SetFont(Brush b, TaleWorlds.TwoDimension.Font f, int size)
        {
            if (b == null) return;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                if (f != null && !ReferenceEquals(st.Font, f)) st.Font = f;
                if (size > 0 && st.FontSize != size) st.FontSize = size;
            }
        }

        /// <summary>Pedzel napisu w ekranie krolestwa: klon skorki krolestwa (ScreenSkin624.Kingdom - ona go przywraca), a bez niego - nasz klon
        /// z zapisem. Nie klonujemy klonu krolestwa (przeglad krolestwa sklonowalby go znowu).</summary>
        private static Brush KdBrush(Scr624Ctx c, BrushWidget bw)
        {
            var kc = ScreenSkin624.Ctx(_kdScr);
            var cur = bw.ReadOnlyBrush;
            // 299r4 recenzja (pkt 2): dwor rodu - pismo zostawiamy skorce rodu (jej klony i jej cofanie); nasze zmiany tylko przy skorce rodu wylaczonej
            if (_kdScr == Scr624.Clan && kc != null && !kc.Dead && (kc.HasTree || (cur != null && kc.Ours(cur)))) return null;
            if (kc != null && cur != null && kc.Ours(cur)) return KdForeign(cur);
            // recenzja 299r3 (ryzyko scalania): przy dzialajacej skorce krolestwa NIE klonujemy sami - ona sklonowalaby nasz klon i po naszym Drop
            // przywrocila go (nasze pismo do zamkniecia ekranu); czekamy na jej klon (PzInk/PlatePass klonuja napisy panelu w kazdym przegladzie)
            // 299r4 (R3-35/37/38): ALE pismo juz ciemne (Clan.Leader.Text BK - atrament) skorka krolestwa nie klonuje nigdy (PzInk tylko jasne
            // pismo) - czekanie dawalo zero zmian (opisy wersalikami, naglowki dworu 32 j. na zdjeciach r3). Wtedy klon nasz (krolestwo go nie rusza).
            if (kc != null && !kc.Dead && kc.HasTree && !c.Ours(cur) && KdLight(KdGame(c, bw))) return null;
            return c.Own(bw);
        }

        // 299r4 recenzja (pkt 2): pismo zmieniane w KLONIE skorki krolestwa - zapis pisma i rozmiaru kazdego stylu przed nasza pierwsza zmiana,
        // przywracany, gdy nasz widok sie zdejmuje (wylacznik MCM 299 przy dzialajacej skorce krolestwa - jej klon wraca do jej wygladu)
        private static readonly Dictionary<Brush, KeyValuePair<TaleWorlds.TwoDimension.Font, int>[]> _kdForeign = new Dictionary<Brush, KeyValuePair<TaleWorlds.TwoDimension.Font, int>[]>();

        private static Brush KdForeign(Brush b)
        {
            if (b == null || _kdForeign.ContainsKey(b)) return b;
            if (_kdForeign.Count > 600) _kdForeign.Clear();   // klony zamknietych ekranow (bez znaczenia)
            var st = new List<KeyValuePair<TaleWorlds.TwoDimension.Font, int>>();
            foreach (var s in b.Styles) st.Add(s != null ? new KeyValuePair<TaleWorlds.TwoDimension.Font, int>(s.Font, s.FontSize) : default(KeyValuePair<TaleWorlds.TwoDimension.Font, int>));
            _kdForeign[b] = st.ToArray();
            KdUndoHook();
            return b;
        }

        /// <summary>Przywrocenie pisma klonow skorki krolestwa (KdForeign) - wola nasz widzet-straznik po odlaczeniu od drzewa (DetachOwn widoku
        /// albo zamkniecie ekranu).</summary>
        internal static void KdForeignRestore()
        {
            foreach (var kv in _kdForeign)
            {
                int i = 0;
                foreach (var s in kv.Key.Styles)
                {
                    if (i >= kv.Value.Length) break;
                    var o = kv.Value[i++];
                    if (s == null) continue;
                    if (!ReferenceEquals(s.Font, o.Key)) s.Font = o.Key;
                    if (s.FontSize != o.Value) s.FontSize = o.Value;
                }
            }
            _kdForeign.Clear();
        }

        /// <summary>Straznik cofania: niewidoczny nasz widzet w panelu BK (_bk.Own - zdejmowany przy wylaczniku i zmianie drzewa); po odlaczeniu
        /// od korzenia przywraca pismo klonow skorki krolestwa.</summary>
        private static void KdUndoHook()
        {
            var p = _bk.C.Mark;
            if (p == null) return;
            string id = OurId + "kd_undo";
            for (int i = 0; i < p.ChildCount; i++) { var ch = p.GetChild(i); if (ch != null && ch.Id == id) return; }
            var g = new KdUndoWidget(p.Context);
            g.Id = id;
            g.IsVisible = false;
            g.DoNotAcceptEvents = true;
            g.WidthSizePolicy = SizePolicy.Fixed; g.HeightSizePolicy = SizePolicy.Fixed; g.SuggestedWidth = 0f; g.SuggestedHeight = 0f;
            p.AddChild(g);
            _bk.Own.Add(g);
        }

        private sealed class KdUndoWidget : Widget
        {
            internal KdUndoWidget(UIContext ctx) : base(ctx) { }
            protected override void OnDisconnectedFromRoot()
            {
                base.OnDisconnectedFromRoot();
                try { KdForeignRestore(); } catch { }
            }
        }

        /// <summary>Pedzel gry z jasnym pismem w ktorymkolwiek stylu (skorka krolestwa przemaluje go we wlasnym klonie - PzNeeds).</summary>
        private static bool KdLight(Brush g)
        {
            if (g == null) return true;
            foreach (var st in g.Styles) if (st != null && Ink624.Lum(st.FontColor) > 0.6f) return true;
            return false;
        }

        /// <summary>Pedzel gry napisu w ekranie krolestwa: lancuch ClonedFrom w dol, poki pedzel jest klonem skorki krolestwa albo naszym.</summary>
        private static Brush KdGame(Scr624Ctx c, BrushWidget bw)
        {
            var kc = ScreenSkin624.Ctx(_kdScr);
            var b = bw.ReadOnlyBrush;
            for (int i = 0; i < 8 && b != null && ((kc != null && kc.Ours(b)) || c.Ours(b)) && b.ClonedFrom != null; i++) b = b.ClonedFrom;
            return b;
        }

        private static void MinMargin(Scr624Ctx c, Widget w, F624 f, float v)
        {
            float o = c.Orig(w, f);
            c.Put(w, f, o < v ? v : o);
        }

        // ------------------------------------------------------------ R2-32: popupy Diplomacy

        private static void ApplyDipl(Scr624Ctx c)
        {
            var top = c.Mark;
            if (top == null) return;
            Walk(top, _dpW, 6000);
            _dpFrames.Clear();
            _dpKeep.Clear();
            Widget canvas = null, title = null, clip = null, border = null, box = null, close = null;
            Sprite plate = c.A.Get("btn_parch_normal");
            for (int i = 0; i < _dpW.Count; i++)
            {
                var w = _dpW[i];
                var bw = w as BrushWidget;
                if (bw == null)
                {
                    string sn = OrigSpriteName(c, w);
                    if (sn == "StdAssets\\Popup\\canvas") { if (canvas == null) canvas = w; }
                    else if (sn == "SPKingdom\\Decision\\namestone") title = w;
                    else if (sn != null && sn.StartsWith("SPOptions\\standart_slider_", StringComparison.Ordinal))
                    {
                        // darowizna: tor, wypelnienie i rama suwaka - 299r4: ustawia DiplSlider po InkPass (tor B 14 j. zawsze, takze gdy prefab
                        // podal nazwe bez SPGeneral i obrazka w grze nie ma)
                    }
                    else if (w.Id == "ScrollContainer") box = w;
                    else if (w.ClipContents && w.ParentWidget is BrushWidget && Scr624Ctx.BaseName(c.GameBrush((BrushWidget)w.ParentWidget)) == "Frame1.Border") clip = w;
                    continue;
                }
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == "Frame1Canvas") { if (canvas == null) canvas = w; }
                else if (bn == "Popup.Frame" || bn == "Frame1.Border") { _dpFrames.Add(bw); if (bn == "Frame1.Border" && border == null) border = w; }
                else if (Scr624Ctx.IsType(w.GetType(), "CriticalThresholdTextWidget"))
                {
                    // raport wojny: procent War Exhaustion na jednej tabliczce skory (jasny napis); podpis nad nia bez tabliczki - stoi na barwnym
                    // herbie (MaskedTextureWidget), wiec zostaje jasny jak w grze (atrament na czerwieni/szarosci herbu bylby nieczytelny)
                    DiplPlate(c, bw, plate);
                    var par = w.ParentWidget;
                    int idx = par != null ? par.GetChildIndex(w) : -1;
                    var lab = idx > 0 ? par.GetChild(idx - 1) as BrushWidget : null;
                    if (lab is TextWidget) _dpKeep.Add(lab);
                }
                else if (w.Id == "ClosePopupWidget") close = w;
            }
            _dpW.Clear();
            if (canvas == null) { c.Miss("tlo popupu Diplomacy (" + (c.Layer != null ? c.Layer.Name : "-") + ")"); return; }
            // material: pergamin B z rama zelaza (arkusz) zamiast pikowanej skory i ramy globalnej
            // 299r4 (R3-34, REGRESJA r3): arkusz NIE jako dziecko tla CoverChildren (Frame1Canvas ze stosem pionowym, canvas lenna) - dziecko
            // StretchToParent rozpychalo tlo na caly ekran (tresc w rogu). Rozmiar korzenia i tla zostaje z prefabu; arkusz wchodzi tylko tam, gdzie
            // rodzic ma staly rozmiar (Frame1.Border raportu wojny i buntownikow, canvas darowizny 700 x 200), a przy tle CoverChildren - jako
            // rodzenstwo tla (kopia polozenia i zmierzonego rozmiaru co klatke). Tlo gry dostaje tylko inny obrazek (brak = arkusz pod spodem).
            Widget host = DiplSheetHost(canvas, border);
            bool sib = host == null;
            if (sib && (canvas.ParentWidget == null || canvas.ParentWidget is ListPanel)) { c.Miss("miejsce na arkusz popupu Diplomacy (" + (c.Layer != null ? c.Layer.Name : "-") + ")"); _dpFrames.Clear(); return; }
            if (canvas is BrushWidget) Scr624Ctx.HideLayers(c.Own((BrushWidget)canvas));
            else c.PutSpr(canvas, null);
            for (int i = 0; i < _dpFrames.Count; i++) Scr624Ctx.HideLayers(c.Own(_dpFrames[i]));
            if (sib)
            {
                // tresc 28 j. od krawedzi arkusza (rama ok. 12 j. + 16 j. - pas akcji Grant Fief / Cancel wewnatrz ramy)
                for (int i = 0; i < _dpFrames.Count; i++)
                    for (int k = 0; k < _dpFrames[i].ChildCount; k++)
                    {
                        var ch = _dpFrames[i].GetChild(k);
                        if (!(ch is ListPanel) || Scr624Ctx.IsOurs(ch)) continue;
                        MinMargin(c, ch, F624.ML, 28f); MinMargin(c, ch, F624.MR, 28f);
                        MinMargin(c, ch, F624.MT, 28f); MinMargin(c, ch, F624.MB, 28f);
                    }
                if (c.InsertBgSibling(canvas, "dipl_sheet_s", "sheet", 0f, 1f) == null) c.Miss("arkusz 'sheet' popupu Diplomacy (rodzenstwo)");
            }
            else if (c.InsertBg(host, "dipl_sheet", "sheet", -14f, -14f, -14f, -14f, 1f, 0) == null) c.Miss("arkusz 'sheet' popupu Diplomacy");
            _dpFrames.Clear();
            // raport wojny: Standard.Background (ciemne tlo pod herbami) schowane - herby na pergaminie
            if (clip != null)
                for (int k = 0; k < clip.ChildCount; k++)
                {
                    var ch = clip.GetChild(k);
                    if (ch != null && !Scr624Ctx.IsOurs(ch) && !Scr624Ctx.IsType(ch.GetType(), "MaskedTextureWidget")) c.PutVis(ch, false);
                }
            DiplActionBand(c, canvas);
            // buntownicy: "Factions" w kartuszu WEWNATRZ ramy (recenzja 299r3: tytul gry lezy w prefabie przed Frame1Canvas, wiec rysuje sie pod
            // arkuszem - kartusz na jego miejscu bylby w 2/3 przykryty). Tytul gry schowany, nasz kartusz z napisem = ostatnie dziecko Frame1.Border
            // (rysowany nad trescia), tresc ramy przesunieta w dol o kartusz, okno nizsze (mniej pustki), X na narozu ramy
            float cartH = 0f;
            if (title != null && border != null)
            {
                string txt = null;
                BrushWidget src = null;
                for (int k = 0; k < title.ChildCount && src == null; k++)
                {
                    var t = title.GetChild(k) as BrushWidget;
                    if (t != null && !Scr624Ctx.IsOurs(t) && (t is TextWidget || t is RichTextWidget)) { src = t; txt = TextOf(t); }
                }
                var cart = DiplCartouche(c, border, src, txt);
                if (cart != null)
                {
                    c.PutVis(title, false);
                    cartH = cart.MarginTop + cart.SuggestedHeight + 6f;
                    for (int k = 0; k < border.ChildCount; k++)
                    {
                        var ch = border.GetChild(k);
                        if (ch == null || Scr624Ctx.IsOurs(ch) || ch.VerticalAlignment != VerticalAlignment.Top) continue;
                        c.Put(ch, F624.PY, c.Orig(ch, F624.PY) + cartH);
                    }
                }
                else c.Miss("kartusz 'cartouche' (tytul Factions)");
            }
            if (border != null && box != null && c.Orig(border, F624.SH) > 700f)
            {
                float bh = 600f + cartH;
                c.Put(border, F624.SH, bh);
                c.Put(box, F624.SH, Math.Min(c.Orig(box, F624.SH), 530f));
                // X gry: PY -375 = polowa 750 (naroze ramy) - przy nizszym oknie na nowym narozu
                if (close != null && Math.Abs(c.Orig(close, F624.PY) + c.Orig(border, F624.SH) * 0.5f) < 4f) c.Put(close, F624.PY, -bh * 0.5f);
            }
            c.InkPass(canvas, _diplExcept);
            DiplAfterInk(c, canvas.ParentWidget ?? canvas);
            DiplR5(c, canvas.ParentWidget ?? canvas, border, box, close, cartH);   // 299r5 (R4-36 / R4-37)
            _dpKeep.Clear();
        }

        /// <summary>299r4 (R3-34): rodzic arkusza popupu - widzet o stalym rozmiarze (dziecko StretchToParent nie zmienia jego rozmiaru): Frame1.Border
        /// (Frame1Canvas raportu wojny i buntownikow), canvas o stalym rozmiarze (darowizna). null - tlo CoverChildren: arkusz jako rodzenstwo.</summary>
        private static Widget DiplSheetHost(Widget canvas, Widget border)
        {
            if (border != null && border.WidthSizePolicy == SizePolicy.Fixed && border.HeightSizePolicy == SizePolicy.Fixed && !(border is ListPanel)) return border;
            if (canvas.WidthSizePolicy == SizePolicy.Fixed && canvas.HeightSizePolicy == SizePolicy.Fixed && !(canvas is ListPanel)) return canvas;
            return null;
        }

        /// <summary>299r4 (R3-34, R3-40): po InkPass popupu - napisy w naszych klonach bez czarnego obrysu i poswiaty gry (atrament #3A2A18 na pergaminie,
        /// "Donate Gold", "Confederation of ...", liczby sily); suwak darowizny na torze B (prefab Diplomacy podaje obrazki SPOptions\... bez SPGeneral -
        /// w grze puste): tor i wypelnienie z grafiki globalnej B (SPGeneral\SPOptions\..., lokalnie bar_empty / fill_ochre), rama suwaka schowana.</summary>
        private static void DiplAfterInk(Scr624Ctx c, Widget top)
        {
            var all = c.All(top);
            _dpW.Clear();
            for (int i = 0; i < all.Count; i++) _dpW.Add(all[i]);
            for (int i = 0; i < _dpW.Count; i++)
            {
                var w = _dpW[i];
                if (Scr624Ctx.IsOurs(w)) continue;
                var bw = w as BrushWidget;
                if (bw is TextWidget || bw is RichTextWidget)
                {
                    if (_dpKeep.Contains(w)) continue;
                    var cur = bw.ReadOnlyBrush;
                    if (cur != null && c.Ours(cur)) ScreenSkin624.PzStrip(cur);
                    continue;
                }
                if (Scr624Ctx.IsType(w.GetType(), "SliderWidget")) DiplSlider(c, w);
            }
            _dpW.Clear();
        }

        private static void DiplSlider(Scr624Ctx c, Widget s)
        {
            // lozysko i wypelnienie paskow ekranow B (12 j., wyrazny tor na pergaminie); bez nich - sprite'y globalne B (cienka linia)
            Sprite bed = c.A.Get("bar_empty") ?? GameSprite("SPGeneral\\SPOptions\\standart_slider_canvas");
            Sprite fill = c.A.Get("fill_ochre") ?? GameSprite("SPGeneral\\SPOptions\\standart_slider_fill");
            for (int k = 0; k < s.ChildCount; k++)
            {
                var ch = s.GetChild(k);
                if (ch == null || Scr624Ctx.IsOurs(ch) || ch is BrushWidget) continue;
                if (ch.Id == "Filler")
                {
                    if (fill == null) continue;
                    c.PutSpr(ch, null); c.Put(ch, F624.SH, 12f);   // okno przyciecia wypelnienia - bez wlasnego obrazka
                    for (int j = 0; j < ch.ChildCount; j++) { var f = ch.GetChild(j); if (f != null && !(f is BrushWidget) && !Scr624Ctx.IsOurs(f)) { c.PutSpr(f, fill); c.PutCol(f, Color.White); c.Put(f, F624.SH, 12f); } }
                }
                else if (ch.SuggestedWidth >= 390f) c.PutVis(ch, false);            // rama suwaka (400 x 65) - tor B ma wlasny brzeg
                else if (bed != null) { c.PutSpr(ch, bed); c.PutCol(ch, Color.White); c.Put(ch, F624.SW, 348f); c.Put(ch, F624.SH, 14f); }   // tor (362 x 38 -> 348 x 14)
            }
        }

        /// <summary>Nasz kartusz z tytulem popupu (cartouche grafiki ekranow B, 360 x 64 j.) u gory wewnatrz ramy: ostatnie dziecko border (nad trescia),
        /// bez myszy, napis atramentem #3A2A18 (klon pedzla tytulu gry, 30 j., bez obrysu i poswiaty). Ten sam klucz - ten sam widzet (napis
        /// odswiezany co przeglad). Zdjecie z widokiem (_bk.Own). null - brak grafiki.</summary>
        private static Widget DiplCartouche(Scr624Ctx c, Widget border, BrushWidget src, string text)
        {
            string id = OurId + "dipl_cart";
            Widget box = null;
            for (int i = 0; i < border.ChildCount && box == null; i++) { var ch = border.GetChild(i); if (ch != null && ch.Id == id) box = ch; }
            if (box == null)
            {
                var spr = c.A != null ? c.A.Get("cartouche") : null;
                if (spr == null) return null;
                Brush gb = src != null ? c.GameBrush(src) : null;
                if (gb == null) { try { var bf = UIResourceManager.BrushFactory; gb = bf != null ? bf.GetBrush("Kingdom.DecisionTitleBig.Text") : null; } catch { gb = null; } }
                if (gb == null) return null;
                var tb = gb.Clone();
                Scr624Ctx.Ink(tb, TitleInk);
                foreach (var st in tb.Styles) if (st != null) { st.TextGlowColor = Clear; st.TextOutlineAmount = 0f; st.TextBlur = 0f; st.TextShadowOffset = 0f; }
                SetFont(tb, null, 30);
                tb.TextHorizontalAlignment = TextHorizontalAlignment.Center;
                tb.TextVerticalAlignment = TextVerticalAlignment.Center;
                box = new Widget(border.Context);
                box.Id = id;
                box.Sprite = spr;
                box.WidthSizePolicy = SizePolicy.Fixed; box.HeightSizePolicy = SizePolicy.Fixed;
                box.SuggestedWidth = 360f; box.SuggestedHeight = 64f;
                box.HorizontalAlignment = HorizontalAlignment.Center; box.VerticalAlignment = VerticalAlignment.Top;
                box.MarginTop = 18f;   // pod listwa ramy arkusza
                box.DoNotAcceptEvents = true; box.DoNotPassEventsToChildren = true;
                var tw = new TextWidget(border.Context);
                tw.Id = id + "_t";
                tw.Brush = tb;
                tw.WidthSizePolicy = SizePolicy.StretchToParent; tw.HeightSizePolicy = SizePolicy.StretchToParent;
                tw.MarginLeft = 40f; tw.MarginRight = 40f;
                tw.DoNotAcceptEvents = true;
                box.AddChild(tw);
                border.AddChild(box);
                _bk.Own.Add(box);
            }
            var t = box.ChildCount > 0 ? box.GetChild(0) as TextWidget : null;
            if (t != null && text != null && !string.Equals(t.Text, text, StringComparison.Ordinal)) t.Text = text;
            return box;
        }

        /// <summary>Darowizna (DonateGold): przyciski Standard.TriplePopupCloseButtons leza POD popupem (drugie dziecko ListPanel) - popup wyzszy
        /// o przyciski + 16 j., przyciski podniesione do srodka ramy (pas akcji 16 j. nad dolna krawedzia).</summary>
        private static void DiplActionBand(Scr624Ctx c, Widget canvas)
        {
            var par = canvas.ParentWidget;
            if (canvas is BrushWidget || !(par is ListPanel) || par.ChildCount < 2 || par.GetChildIndex(canvas) != 0) return;
            var btns = par.GetChild(1);
            if (btns == null || Scr624Ctx.IsOurs(btns) || !Geom624.Ok) return;
            float bh = Geom624.SizeY(btns) * c.K;
            if (bh < 1f) { BkRetry(c.Mark); return; }   // jeszcze bez ukladu - ponowienie w nastepnej klatce (bez 0,5 s wygladu gry)
            float dy = bh + 16f;
            c.Put(canvas, F624.SH, c.Orig(canvas, F624.SH) + dy);
            c.Put(btns, F624.PY, c.Orig(btns, F624.PY) - dy);
        }

        /// <summary>Napis na tabliczce skory B (btn_parch_normal): stala ramka 140 x 32 j., napis jasny (czerwien krytyczna zostaje), wysrodkowany.</summary>
        private static void DiplPlate(Scr624Ctx c, BrushWidget t, Sprite plate, float pw = 150f, float ph = 32f)
        {
            _dpKeep.Add(t);
            if (plate == null) return;
            var b = c.Own(t);
            if (b == null) return;
            Scr624Ctx.LayerSprite(b, "Default", plate, true);
            var dl = b.GetLayer("Default");
            if (dl != null) dl.AlphaFactor = 1f;
            foreach (var st in b.Styles) { var sl = st != null ? st.GetLayer("Default") : null; if (sl != null) sl.AlphaFactor = 1f; }
            Scr624Ctx.ZeroOffsets(b);
            Scr624Ctx.InkLight(b, Bone);
            b.TextHorizontalAlignment = TextHorizontalAlignment.Center;
            b.TextVerticalAlignment = TextVerticalAlignment.Center;
            c.PutWP(t, SizePolicy.Fixed);
            c.PutHP(t, SizePolicy.Fixed);
            c.Put(t, F624.SW, pw);
            c.Put(t, F624.SH, ph);
        }

        /// <summary>InkPass popupu Diplomacy: przyciski (wlasne tabliczki, wiersze lenn, sortowanie), herby, tabliczki i tytul na ciemnym kamieniu
        /// raportu (tabbar_long) zostaja jasne.</summary>
        private static bool DiplExcept(Widget w)
        {
            if (w is ButtonWidget || _dpKeep.Contains(w)) return true;
            if (Scr624Ctx.IsType(w.GetType(), "MaskedTextureWidget")) return true;
            var s = !(w is BrushWidget) ? w.Sprite : null;
            return s != null && s.Name != null && s.Name.EndsWith("tabbar_long", StringComparison.Ordinal);
        }

        // ------------------------------------------------------------ R2-27 / R2-28: BK w ekranie krolestwa

        private static void ApplyBkKingdom(Scr624Ctx c)
        {
            var p = c.Mark;
            if (p == null) return;
            _kdScr = p.Id == ClanCourtId ? Scr624.Clan : Scr624.Kingdom;
            bool clan = _kdScr == Scr624.Clan;
            Walk(p, _kdW, 12000);
            var body = BodyFont();
            int fades = 0;
            for (int i = 1; i < _kdW.Count; i++)
            {
                var w = _kdW[i];
                var t = w.GetType();
                if (Scr624Ctx.IsType(t, "ScrollablePanel"))
                {
                    if (!clan) KdFlip(w);   // 299r5 recenzja (R4-32 / R4-33): Realm i Kariera czytane od gory
                    // tresc w ScrollablePanel z marginesem 24 j. od ramy arkusza (dol 48 - ostatni wiersz 40 j. wyzej niz dotad); 299r4 (R3-36):
                    // tez z lewej. Dwor rodu: BEZ zmian marginesow (recenzja r4 pkt 2 - skorka rodu ustawia ML rady, dwa zapisy "oryginalu" jednego
                    // pola psuly cofanie przy wylacznikach w roznej kolejnosci; uklad dworu rodu to zakres skorki rodu)
                    if (w.HeightSizePolicy == SizePolicy.StretchToParent && !clan)
                    {
                        MinMargin(c, w, F624.MT, 24f);
                        MinMargin(c, w, F624.MB, 48f);
                        MinMargin(c, w, F624.MR, 24f);
                        MinMargin(c, w, F624.ML, 24f);
                    }
                    continue;
                }
                if (w is ListPanel && w.Id == "VerticalList" && w.ParentWidget != null && w.ParentWidget.Id == "Rect")
                {
                    // tresc krotsza od arkusza (dwor, kariera) - na srodku wysokosci zamiast przy jednej krawedzi; dluzsza - jak w grze (przewijanie)
                    var rect = w.ParentWidget;
                    float ih = Geom624.Ok ? Geom624.SizeY(w) : 0f, rh = Geom624.Ok ? Geom624.SizeY(rect) : 0f;
                    if (ih > 1f && rh > 1f) c.PutVA(w, ih < rh - 8f ? VerticalAlignment.Center : VerticalAlignment.Top);
                    else if (Shown(w, p)) BkRetry(c.Mark);   // pierwsza klatka panelu - bez ukladu (ukryte podzakladki nie licza sie)
                    // 299r4 (R3-36): tresc dluzsza od okna - dolna krawedz okna przyciecia gasnie w pergamin (24 j.) zamiast twardego ciecia
                    if (!clan) BkMaskV(c, rect, "kdfade" + fades++, ih > rh + 1f);
                    continue;
                }
                var bw = w as BrushWidget;
                if (bw == null)
                {
                    if (KdR5(c, w)) continue;   // 299r5 (R4-33 / R4-34)
                    // pusta skrzynka pod lista (naglowek header_policies bez napisu - dwor) ukryta
                    if (OrigSpriteName(c, w) == "SPKingdom\\header_policies" && w.ParentWidget != null)
                    {
                        string s = null;
                        for (int k = 0; k < w.ChildCount && s == null; k++) { var ch = w.GetChild(k); if (ch is TextWidget || ch is RichTextWidget) s = TextOf(ch) ?? ""; }
                        if (s != null) c.PutVis(w.ParentWidget, s.Trim().Length > 0);
                    }
                    else if (w.Id == "CoreGrid" && Scr624Ctx.IsType(t, "GridWidget") && w.ChildCount > 0 && w.GetChild(0) is ListPanel)
                    {
                        // dwor: sloty urzednikow nie przy ramie (MUSICIAN dotykal prawej ramy)
                        MinMargin(c, w, F624.ML, 24f);
                        MinMargin(c, w, F624.MR, 24f);
                    }
                    continue;
                }
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == null) continue;
                if (bn == "TownManagement.Governor" && w is ButtonWidget) { KdGovernor(c, (ButtonWidget)w); continue; }
                if (!clan && w is ButtonWidget && KdSubTab(c, p, w)) continue;   // 299r4 (R3-38): podzakladki Realm/Laws/Court/Groups
                if (bn == "ButtonBrush2" && w is ButtonWidget)
                {
                    // Create / Request / Edit nieaktywne: napis rozjasniony, zeby nie zlewal sie z szara tabliczka. Recenzja 299r3: Widget.ColorFactor
                    // napis pomija (BrushRenderer.CreateTextMaterial bierze styl i Brush.Global*), a kolory stylow nadpisuje co przeglad skorka
                    // krolestwa (PzInk + PlatePass) - wiec Brush.GlobalColorFactor/GlobalAlphaFactor (nikt ich nie zmienia) w klonie napisu
                    for (int k = 0; k < w.ChildCount; k++)
                    {
                        var tx = w.GetChild(k) as BrushWidget;
                        if (!(tx is TextWidget || tx is RichTextWidget)) continue;
                        var tb = KdBrush(c, tx);
                        var g = KdGame(c, tx);
                        if (tb == null || g == null) continue;
                        bool dis = w.IsDisabled;
                        float cf = dis ? Math.Max(1.45f, g.GlobalColorFactor) : g.GlobalColorFactor, af = dis ? Math.Max(1.35f, g.GlobalAlphaFactor) : g.GlobalAlphaFactor;
                        if (tb.GlobalColorFactor != cf) tb.GlobalColorFactor = cf;
                        if (tb.GlobalAlphaFactor != af) tb.GlobalAlphaFactor = af;
                    }
                    continue;
                }
                if (!(w is TextWidget || w is RichTextWidget)) continue;
                if (bn == "Clan.Tuple.Name.Text" && w.ParentWidget is ListPanel)
                {
                    // dwor: imie tylko na swoja szerokosc - kolumna lokalizacji ("Staying at King's Landing") dostaje reszte i miesci sie w 1 linii
                    c.PutWP(w, SizePolicy.CoverChildren);
                    continue;
                }
                if (bn != "Clan.Leader.Text") continue;
                // recenzja 299r3: rozmiar z pedzla GRY (biezacy pedzel ma po pierwszym przebiegu juz 22 j. - naglowek dworu wpadal w galaz opisow)
                var rb = KdGame(c, bw);
                int size = rb != null ? rb.FontSize : 0;
                var cell = w.ParentWidget;
                if (size >= 26 && cell is ListPanel && cell.ParentWidget != null && Scr624Ctx.IsType(cell.ParentWidget.GetType(), "GridWidget")
                    && cell.ParentWidget.Id == "CoreGrid")
                {
                    // dwor: COURT PHYSICIAN / SMITH / MUSICIAN - 22 j., 16 j. nad slotem
                    SetFont(KdBrush(c, bw), null, 22);
                    MinMargin(c, w, F624.MB, 16f);
                    continue;
                }
                if (size > 0 && size <= 25)
                {
                    // opisy i podpisy: pismo tekstowe (wersaliki GoT tylko w naglowkach); dlugie opisy 18 j.
                    string s = TextOf(w);
                    bool lng = s != null && s.Length > 60;
                    SetFont(KdBrush(c, bw), body, lng ? 18 : 0);
                    // 299r4 (R3-35): dlugi opis o szerokosci tresci (NoPrivilegesText - jedna linia przez caly ekran, przez rame) - kolumna 900 j.
                    // z zawijaniem (wysokosc z tresci); status kontraktu (StretchToParent w kolumnie) zawija sie sam
                    // recenzja r4 (pkt 3): tylko napis faktycznie szerszy niz kolumna (pomiar po pierwszej klatce), nie w poziomym ListPanel
                    // (karta / wiersz), kolumna min(900, szerokosc najblizszego przodka o stalej szerokosci - 48)
                    float col = lng && c.Orig(w, F624.SW) < 1f && w.WidthSizePolicy == SizePolicy.CoverChildren ? KdColumn(c, w) : 0f;
                    if (col > 0f)
                    {
                        c.PutWP(w, SizePolicy.Fixed);
                        c.Put(w, F624.SW, col);
                        c.PutHP(w, SizePolicy.CoverChildren);
                        var tb = KdBrush(c, bw);
                        if (tb != null && c.Ours(tb) && tb.TextHorizontalAlignment != TextHorizontalAlignment.Center) tb.TextHorizontalAlignment = TextHorizontalAlignment.Center;
                    }
                }
            }
            _kdW.Clear();
        }

        /// <summary>Ramka TownManagement.Governor: z napisem (ustroj, sukcesja) - szersza o napis + 32 j. (bez ciecia "HER...CHY"); z portretem -
        /// pusty kafel w siatce ukryty, rozciagnieta ramka stalej wysokosci, podpis (HEIR / LEADER) 6 j. pod nia.</summary>
        private static void KdGovernor(Scr624Ctx c, ButtonWidget w)
        {
            Widget img = null;
            BrushWidget txt = null;
            for (int k = 0; k < w.ChildCount; k++)
            {
                var ch = w.GetChild(k);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (Scr624Ctx.IsType(ch.GetType(), "ImageIdentifierWidget")) img = ch;
                else if (txt == null && (ch is TextWidget || ch is RichTextWidget)) txt = (BrushWidget)ch;
            }
            if (img == null && txt != null)
            {
                string s = TextOf(txt);
                if (string.IsNullOrEmpty(s) || w.WidthSizePolicy != SizePolicy.Fixed) return;
                // szerokosc napisu w rozmiarze GRY (skorka krolestwa moze juz miec zmniejszone pismo w swoim klonie) - wieksza z miary pisma
                // i szacunku KdFitFrameText (wersaliki/cyfry 0,68, reszta 0,5 rozmiaru); +24: margines KdFitFrameText - przy tej szerokosci
                // skorka krolestwa zostawia pismo pelne
                var kc = ScreenSkin624.Ctx(_kdScr);
                var gb = kc != null ? kc.GameBrush(txt) : txt.ReadOnlyBrush;
                var rb = txt.ReadOnlyBrush;
                int gs = gb != null && gb.DefaultStyle != null && gb.DefaultStyle.FontSize > 0 ? gb.DefaultStyle.FontSize : 0;
                int cs = rb != null && rb.FontSize > 0 ? rb.FontSize : gs;
                float real = ScreenSkin624.TextUnitsW624(txt, s) * (gs > 0 && cs > 0 ? (float)gs / cs : 1f);
                float em = 0f;
                bool tag = false;
                for (int j = 0; j < s.Length; j++) { char ch = s[j]; if (ch == '<') tag = true; else if (ch == '>') tag = false; else if (!tag) em += char.IsUpper(ch) || char.IsDigit(ch) ? 0.68f : 0.5f; }
                float est = em * (gs > 0 ? gs : cs);
                float want = Math.Max(real, est) + txt.MarginLeft + txt.MarginRight + 32f + 24f;
                float o = c.Orig(w, F624.SW);
                c.Put(w, F624.SW, want > o + 1f ? Math.Min(want, 1100f) : o);
                return;
            }
            if (img == null) return;
            var par = w.ParentWidget;
            // 299r4 (R3-37): pusty slot rady (dwor krolestwa i rodu) - sylwetka B (portrait_slot grafiki ekranow) zamiast czarnego prostokata gry
            if (par is ListPanel && par.ParentWidget != null && Scr624Ctx.IsType(par.ParentWidget.GetType(), "GridWidget"))
                KdEmptySlot(c, w, string.IsNullOrEmpty(StrProp(img, "ImageId")));
            if (par != null && Scr624Ctx.IsType(par.GetType(), "GridWidget"))
            {
                c.PutVis(w, !string.IsNullOrEmpty(StrProp(img, "ImageId")));
                return;
            }
            if (IsFixedByUs(w))
            {
                float sh = c.Orig(w, F624.SH);
                c.PutHP(w, SizePolicy.Fixed);
                c.Put(w, F624.SH, sh > 20f ? sh : 100f);
                if (par != null)
                    for (int k = 0; k < par.ChildCount; k++)
                    {
                        var ch = par.GetChild(k);
                        // podpis 6 j. pod widoczna ramka (pedzel ramki wystaje ok. 4 j. poza widzet - stad 10)
                        if (ch != null && !ReferenceEquals(ch, w) && !Scr624Ctx.IsOurs(ch) && (ch is TextWidget || ch is RichTextWidget)) c.Put(ch, F624.MT, 10f);
                    }
            }
        }

        private static readonly HashSet<Widget> _kdFixed = new HashSet<Widget>();

        /// <summary>299r4 recenzja (pkt 3): szerokosc kolumny dlugiego opisu (j. prefabu) albo 0 - bez zmiany: napis niezmierzony, nie szerszy od
        /// kolumny, w poziomym ListPanel (karta, wiersz) albo bez przodka o stalej / rozciaganej szerokosci.</summary>
        private static float KdColumn(Scr624Ctx c, Widget w)
        {
            if (!Geom624.Ok) return 0f;
            float tw = Geom624.SizeX(w) * c.K;
            if (tw < 1f) return 0f;
            for (Widget p = w.ParentWidget; p != null; p = p.ParentWidget)
            {
                var lp = p as ListPanel;
                if (lp != null && lp.StackLayout != null && lp.StackLayout.LayoutMethod != TaleWorlds.GauntletUI.Layout.LayoutMethod.VerticalBottomToTop
                    && lp.StackLayout.LayoutMethod != TaleWorlds.GauntletUI.Layout.LayoutMethod.VerticalTopToBottom) return 0f;
                if (p.WidthSizePolicy == SizePolicy.CoverChildren) continue;
                float pw = Geom624.SizeX(p) * c.K;
                if (pw < 1f) return 0f;
                float col = Math.Min(900f, pw - 48f);
                return col >= 200f && tw > col + 1f ? col : 0f;
            }
            return 0f;
        }

        /// <summary>Ramka juz przestawiona przez nas na stala wysokosc (PutHP zapisuje polityke gry - przy kolejnym przegladzie widzimy Fixed).</summary>
        private static bool IsFixedByUs(Widget w)
        {
            // 299r4 (R3-40): tez ramka CoverChildren (lider grupy - portret rozciagniety, LEADER na dolnej krawedzi ramki)
            if (w.HeightSizePolicy == SizePolicy.StretchToParent || w.HeightSizePolicy == SizePolicy.CoverChildren)
            {
                if (_kdFixed.Count > 400) _kdFixed.Clear();
                _kdFixed.Add(w);
                return true;
            }
            return _kdFixed.Contains(w);
        }


        // ------------------------------------------------------------ 299r4: dwor, podzakladki, maski

        /// <summary>299r4 (R3-37): pusty slot rady - tlo slotu = portrait_slot (sylwetka B na pergaminie), krzyzyk gry (PlusButton) zostaje jako znak
        /// akcji. Slot zajety - bez zmian (portret kryje tlo). Klon pedzla przez KdBrush (klon skorki ekranu, gdy ona juz go ma).</summary>
        private static void KdEmptySlot(Scr624Ctx c, ButtonWidget w, bool empty)
        {
            if (!empty) return;
            var slot = c.A != null ? c.A.Get("portrait_slot") : null;
            if (slot == null) return;
            // ramka z portretem nie ma klonu skorki ekranu (ta klonuje tylko ramki z napisem) - nasz klon z zapisem (cofanie nasze). Recenzja r4
            // pkt 2: klonu skorki ekranu NIE zmieniamy (jej cofanie nie znaloby naszego obrazka); dwor rodu przy dzialajacej skorce rodu - jej zakres
            var kc = ScreenSkin624.Ctx(_kdScr);
            var cur = w.ReadOnlyBrush;
            if (kc != null && cur != null && kc.Ours(cur)) return;
            if (_kdScr == Scr624.Clan && kc != null && !kc.Dead && kc.HasTree) return;
            var b = c.Own(w);
            if (b == null) return;
            var dl = b.GetLayer("Default");
            if (dl != null && ReferenceEquals(dl.Sprite, slot)) return;
            Scr624Ctx.LayerSprite(b, "Default", slot, true);
        }

        private static TaleWorlds.TwoDimension.Font _capsFont;
        private static bool _capsTried;

        /// <summary>Pismo naglowkow BK (kapitaliki Gry o Tron - pedzel Clan.Leader.Text gry).</summary>
        private static TaleWorlds.TwoDimension.Font CapsFont()
        {
            if (_capsTried) return _capsFont;
            _capsTried = true;
            try { var bf = UIResourceManager.BrushFactory; var b = bf != null ? bf.GetBrush("Clan.Leader.Text") : null; _capsFont = b != null ? b.Font : null; }
            catch { _capsFont = null; }
            return _capsFont;
        }

        /// <summary>299r4 (R3-38): podzakladki BK w ekranie krolestwa (Realm / Laws / Court / Groups - 3..6 przyciskow w jednym ListPanel u gory panelu,
        /// do 100 j. od jego gornej krawedzi): napis kapitalikami 16 j. (mniejszy niz glowne zakladki 17 j.). true - przycisk obsluzony.</summary>
        private static bool KdSubTab(Scr624Ctx c, Widget p, Widget w)
        {
            var par = w.ParentWidget;
            if (!(par is ListPanel) || par.ChildCount < 3 || par.ChildCount > 6 || !Geom624.Ok) return false;
            for (int k = 0; k < par.ChildCount; k++) { var ch = par.GetChild(k); if (!(ch is ButtonWidget) && !Scr624Ctx.IsOurs(ch)) return false; }
            float dy = (Geom624.PosY(w) - Geom624.PosY(p)) * c.K;
            if (dy < -120f || dy > 100f) return false;
            var f = CapsFont();
            bool any = false;
            Walk(w, _bkSub, 32);
            for (int k = 1; k < _bkSub.Count; k++)
            {
                var tx = _bkSub[k] as BrushWidget;
                if (!(tx is TextWidget || tx is RichTextWidget)) continue;
                var tb = KdBrush(c, tx);
                if (tb == null) continue;
                SetFont(tb, f, 16);
                any = true;
            }
            _bkSub.Clear();
            return any;
        }

        /// <summary>299r5 (R4-31): JEDEN pomocnik maski okna przyciecia BK (ScrollablePanel krolestwa, osady, majatki, projekty, religie): u gory i u dolu
        /// pas 24 j. gradientu pergaminu - widoczny tylko, gdy tresc wystaje poza okno W TYM KIERUNKU (FadeFrame co klatke: po przewinieciu do konca
        /// dolny pas znika, gorny pojawia sie przy przewinieciu w dol). Bez twardego ciecia z obu stron. Okno o szerokosci z tresci (CoverChildren) -
        /// maski o zmierzonej szerokosci tresci (dziecko StretchToParent rozepchaloby okno). on - tresc w ogole dluzsza od okna.</summary>
        private static void BkMaskV(Scr624Ctx c, Widget rect, string key, bool on)
        {
            if (rect == null) return;
            float wv = -1f;
            if (rect.WidthSizePolicy != SizePolicy.StretchToParent && rect.WidthSizePolicy != SizePolicy.Fixed)
            {
                // recenzja r4 (pkt 6): szerokosc TRESCI (najszerszego nie-naszego dziecka), nie okna - maska nie trzyma okna przy starej szerokosci
                wv = 0f;
                if (Geom624.Ok)
                    for (int i = 0; i < rect.ChildCount; i++) { var ch = rect.GetChild(i); if (ch != null && !Scr624Ctx.IsOurs(ch)) wv = Math.Max(wv, Geom624.SizeX(ch) * c.K); }
                on = on && wv > 2f;
            }
            MaskStrip(rect, key + "_b", 0, on, wv);
            MaskStrip(rect, key + "_t", 2, on, wv);
        }

        /// <summary>Pas maski (nasz widzet, bez myszy, zdjety z widokiem) przy krawedzi dir (0 dol, 1 prawo, 2 gora, 3 lewo) okna przyciecia rect.
        /// wv &gt; 0 - stala szerokosc pasa poziomego; wv &lt; 0 - pas rozciagniety. Pasy pionowe koncza sie FadeSize przed pasami poziomymi (bez
        /// podwojnej alfy w rogu). Ten sam klucz - ten sam widzet.</summary>
        private static void MaskStrip(Widget rect, string key, int dir, bool on, float wv)
        {
            string id = OurId + key;
            Widget f = null;
            for (int i = 0; i < rect.ChildCount && f == null; i++) { var ch = rect.GetChild(i); if (ch != null && ch.Id == id) f = ch; }
            if (f == null)
            {
                if (!on) return;
                var s = FadeSprite(dir);
                if (s == null) return;
                f = new Widget(rect.Context);
                f.Id = id;
                f.Sprite = s;
                f.Color = new Color(ParchFade.Red, ParchFade.Green, ParchFade.Blue, 1f);
                f.DoNotAcceptEvents = true; f.DoNotPassEventsToChildren = true;
                if (dir == 0 || dir == 2)
                {
                    f.HeightSizePolicy = SizePolicy.Fixed; f.SuggestedHeight = FadeSize;
                    f.VerticalAlignment = dir == 0 ? VerticalAlignment.Bottom : VerticalAlignment.Top;
                    f.WidthSizePolicy = SizePolicy.StretchToParent;
                }
                else
                {
                    f.WidthSizePolicy = SizePolicy.Fixed; f.SuggestedWidth = FadeSize;
                    f.HorizontalAlignment = dir == 1 ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                    f.HeightSizePolicy = SizePolicy.StretchToParent;
                    f.MarginTop = FadeSize; f.MarginBottom = FadeSize;
                }
                f.IsVisible = false;   // FadeFrame pokaze po pomiarze
                rect.AddChild(f);
                _bk.Own.Add(f);
            }
            if (dir == 0 || dir == 2)
            {
                if (wv < 0f) { if (f.WidthSizePolicy != SizePolicy.StretchToParent) f.WidthSizePolicy = SizePolicy.StretchToParent; }
                else
                {
                    if (f.WidthSizePolicy != SizePolicy.Fixed) f.WidthSizePolicy = SizePolicy.Fixed;
                    if (wv > 2f && Math.Abs(f.SuggestedWidth - wv) > 0.5f) f.SuggestedWidth = wv;
                }
            }
            if (!on && f.IsVisible) f.IsVisible = false;
            FadeWatch(rect, f, dir, on);
        }

        // 299r4 recenzja (R3-36) / 299r5 (R4-31): maski zaniku pilnowane CO KLATKE (BkLayer) - widoczne tylko, gdy tresc wystaje poza okno przyciecia
        // W TYM KIERUNKU (dol / prawo / gora / lewo); po przewinieciu do konca maska znika (ostatni wiersz w pelni czytelny)
        private struct FadeLive { internal Widget Rect, Fade; internal int Dir; internal bool Allowed; }
        private static readonly List<FadeLive> _fadeLive = new List<FadeLive>();

        private static void FadeWatch(Widget rect, Widget fade, int dir, bool allowed)
        {
            for (int i = 0; i < _fadeLive.Count; i++)
                if (ReferenceEquals(_fadeLive[i].Fade, fade)) { var e = _fadeLive[i]; e.Allowed = allowed; e.Rect = rect; e.Dir = dir; _fadeLive[i] = e; return; }
            if (_fadeLive.Count > 96) _fadeLive.RemoveAt(0);
            _fadeLive.Add(new FadeLive { Rect = rect, Fade = fade, Dir = dir, Allowed = allowed });
        }

        private static void FadeFrame()
        {
            if (_fadeLive.Count == 0 || !Geom624.Ok) return;
            for (int i = _fadeLive.Count - 1; i >= 0; i--)
            {
                var e = _fadeLive[i];
                if (e.Fade == null || e.Rect == null || e.Fade.ParentWidget == null) { _fadeLive.RemoveAt(i); continue; }
                bool vis = false;
                if (e.Allowed && e.Rect.IsVisible)
                {
                    Widget inner = null;
                    for (int k = 0; k < e.Rect.ChildCount && inner == null; k++) { var ch = e.Rect.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) inner = ch; }
                    if (inner != null)
                    {
                        float ix = Geom624.PosX(inner), iy = Geom624.PosY(inner), rx = Geom624.PosX(e.Rect), ry = Geom624.PosY(e.Rect);
                        switch (e.Dir)
                        {
                            case 0: vis = iy + Geom624.SizeY(inner) > ry + Geom624.SizeY(e.Rect) + 1f; break;
                            case 1: vis = ix + Geom624.SizeX(inner) > rx + Geom624.SizeX(e.Rect) + 1f; break;
                            case 2: vis = iy < ry - 1f; break;
                            default: vis = ix < rx - 1f; break;
                        }
                    }
                }
                if (e.Fade.IsVisible != vis) e.Fade.IsVisible = vis;
            }
        }

        // ------------------------------------------------------------ okna BK: po przegladzie

        private static void BkPost(Scr624Ctx c, Skin299NewAssets art)
        {
            if (c.Root == null) return;
            Walk(c.Root, _bpW, 12000);
            Sprite track = c.A.Get("scroll_track"), knob = c.A.Get("scroll_knob"), hbed = c.A.Get("bar_empty"), hknob = c.A.Get("btn_parch_normal");
            Sprite cbE = null, cbF = null;
            int fades = 0;
            for (int i = 0; i < _bpW.Count; i++)
            {
                var w = _bpW[i];
                var t = w.GetType();
                if (Scr624Ctx.IsType(t, "ScrollbarWidget")) { BkScrollbar(c, w, track, knob, hbed, hknob); continue; }
                if (w.Id == "RightSideRect" && w.ClipContents)
                {
                    // drzewo / lista projektow: maska z gradientem pergaminu zamiast twardego ciecia; okno oryginalne - lista 16 j. od ramy
                    if (Under(w, _bkOrig)) { MinMargin(c, w, F624.MB, 24f); MinMargin(c, w, F624.MR, 24f); MinMargin(c, w, F624.ML, 24f); }   // 299r4 (R3-39): siatka 24 j. od ramy
                    TreeAlign(c, w);
                    FadeEdges(w, "fade" + fades++);
                    continue;
                }
                if (w.ClipContents && !Scr624Ctx.IsOurs(w) && w.ParentWidget != null && Scr624Ctx.IsType(w.ParentWidget.GetType(), "ScrollablePanel") && Geom624.Ok)
                {
                    // 299r4 (R3-36): kazde okno przewijania BK (zakladki osady, majatki, projekty, religie) - dolna krawedz gasnie w pergamin 24 j.,
                    // gdy tresc dluzsza od okna (ostatni wiersz nie ciety twardo)
                    Widget inner = null;
                    for (int k = 0; k < w.ChildCount && inner == null; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) inner = ch; }
                    float ih = inner != null ? Geom624.SizeY(inner) : 0f, rh = Geom624.SizeY(w);
                    BkMaskV(c, w, "bkfade" + fades++, rh > 1f && ih > rh + 1f);
                    continue;
                }
                // 299r4 (R3-40 Economy, R3-41): checkbox B (Crafting\checkbox_* warstwy globalnej, 24 j.) we WSZYSTKICH oknach BK, nie tylko w popupach
                var cbw = w as BrushWidget;
                string cbn = cbw != null ? Scr624Ctx.BaseName(c.GameBrush(cbw)) : null;
                if (cbn == "SPOptions.Checkbox.Empty.Button")
                {
                    if (cbE == null) cbE = GameSprite("Crafting\\checkbox_empty");
                    var b = cbE != null ? c.Own(cbw) : null;
                    if (b != null) { AllLayerSprites(b, cbE); c.Put(w, F624.SW, 24f); c.Put(w, F624.SH, 24f); }
                    continue;
                }
                if (cbn == "SPOptions.Checkbox.Full.Button")
                {
                    if (cbF == null) cbF = GameSprite("Crafting\\checkbox_full");
                    var b = cbF != null ? c.Own(cbw) : null;
                    if (b != null) AllLayerSprites(b, cbF);
                    continue;
                }
                if (!InOrderPopup(w)) continue;
                var bw = w as BrushWidget;
                if (bw == null)
                {
                    if (OrigSpriteName(c, w) == "scrollable_field_9" && w.ParentWidget != null)
                    {
                        // 299r4 (R3-40/R3-41): Accept w pasie akcji 20 j. nad krawedzia okna (rama globalna frame_9 wystaje 20 j. na zewnatrz - Accept
                        // nie na linii ramy), pole kart 16 j. nad Accept
                        var par = w.ParentWidget;
                        for (int k = 0; k < par.ChildCount; k++)
                        {
                            var b = par.GetChild(k) as ButtonWidget;
                            if (b == null || b.VerticalAlignment != VerticalAlignment.Bottom) continue;
                            float bmb = Math.Max(c.Orig(b, F624.MB), 20f);
                            c.Put(b, F624.MB, bmb);
                            MinMargin(c, w, F624.MB, bmb + c.Orig(b, F624.SH) + 16f);
                            break;
                        }
                    }
                    continue;
                }
                string isn = bw is ImageWidget ? SpriteName(w) : null;
                if (isn == "StdAssets\\Popup\\order_popup_canvas" || isn == "StdAssets\\Popup\\canvas_gradient")
                {
                    // 299r4 (R3-41 / R3-40 start kampanii): tlo okna - gladka ciemna skora B (bk_leather) zamiast kamienia / pikowanej skory z listwa;
                    // nasz widzet pod trescia w tym samym kontenerze (staly rozmiar z prefabu - rozmiar okna bez zmian)
                    var lea = art != null ? art.Get("bk_leather") : null;
                    if (lea == null) continue;
                    c.PutVis(w, false);
                    if (isn.EndsWith("order_popup_canvas", StringComparison.Ordinal) && w.ParentWidget != null) OrderLeather(w.ParentWidget, lea);
                    continue;
                }
                if (bw is ButtonWidget && w.Id == "CloseButton") { OrderClose(c, w); continue; }
                if (isn == "frame_9" && _orderCards) { OrderStart(c, w, _orderFaith ? "Choose Your Faith" : "Choose Your Beginning"); continue; }   // 299r5 (R4-38): rama B i kartusz
                if ((w is RichTextWidget || w is TextWidget) && w.ParentWidget != null)
                {
                    // PROPOSER / PROPOSED: 16 j. od slotu (podpis w tym samym ListPanel co ramka TownManagement.Governor)
                    var par = w.ParentWidget;
                    for (int k = 0; k < par.ChildCount; k++)
                    {
                        var g = par.GetChild(k) as ButtonWidget;
                        if (g == null || Scr624Ctx.BaseName(c.GameBrush(g)) != "TownManagement.Governor") continue;
                        MinMargin(c, w, F624.MT, 16f);
                        break;
                    }
                }
            }
            _bpW.Clear();
            for (int i = 0; i < _bkOrig.Count; i++)
            {
                c.InkPass(_bkOrig[i], _bkInkExcept);
                BkProject(c, _bkOrig[i]);
                // 299r4 (R3-39): przyciemnienie pod oknem (BlankWhiteSquare_9 #00000088 gry) mocniejsze - pasek zakladek miasta i PAUSED nie
                // przebijaja obok okna
                var dim = _bkOrig[i].ParentWidget;
                if (dim != null && OrigSpriteName(c, dim) == "BlankWhiteSquare_9" && dim.Color.Alpha < 0.8f)
                    c.PutCol(dim, new Color(0f, 0f, 0f, 0.82f));
            }
        }


        /// <summary>299r4 (R3-41): nasza gladka skora (bk_leather, jeden obrazek rozciagniety) jako pierwsze dziecko kontenera tla okna CraftingOrderPopup,
        /// bez myszy, zdjeta z widokiem. Ten sam klucz - ten sam widzet.</summary>
        private static void OrderLeather(Widget parent, Sprite lea)
        {
            string id = OurId + "order_leather";
            for (int i = 0; i < parent.ChildCount; i++) { var ch = parent.GetChild(i); if (ch != null && ch.Id == id) return; }
            var w = new Widget(parent.Context);
            w.Id = id;
            w.Sprite = lea;
            w.WidthSizePolicy = SizePolicy.StretchToParent; w.HeightSizePolicy = SizePolicy.StretchToParent;
            w.DoNotAcceptEvents = true; w.DoNotPassEventsToChildren = true;
            parent.AddChildAtIndex(w, 0);
            _bk.Own.Add(w);
        }

        /// <summary>299r4 (R3-41): X okna CraftingOrderPopup 32 j. WEWNATRZ ramy (16 j. od niej): srodek X liczony od srodka okna - okno (staly rozmiar,
        /// rodzenstwo X) ma kontener tla 35 j. od gory i prawej; X gry stal na narozu (MarginLeft = szerokosc, MarginBottom = wysokosc okna).</summary>
        private static void OrderClose(Scr624Ctx c, Widget x)
        {
            var par = x.ParentWidget;
            Widget pop = null;
            for (int k = 0; par != null && k < par.ChildCount && pop == null; k++)
            {
                var ch = par.GetChild(k);
                if (ch != null && !ReferenceEquals(ch, x) && !Scr624Ctx.IsOurs(ch) && ch.WidthSizePolicy == SizePolicy.Fixed && ch.HeightSizePolicy == SizePolicy.Fixed && ch.SuggestedWidth > 300f) pop = ch;
            }
            c.Put(x, F624.SW, 32f); c.Put(x, F624.SH, 32f);
            if (pop == null || x.HorizontalAlignment != HorizontalAlignment.Center || x.VerticalAlignment != VerticalAlignment.Center) return;
            float cx = pop.SuggestedWidth * 0.5f - 35f - 16f - 12f - 16f, cy = pop.SuggestedHeight * 0.5f - 35f - 16f - 12f - 16f;
            if (cx < 50f || cy < 50f) return;
            c.Put(x, F624.ML, 2f * cx);
            c.Put(x, F624.MB, 2f * cy);
        }

        /// <summary>Suwak B: pionowy - sznur scroll_track (8 j.) i zlota galka scroll_knob (16 j.); poziomy - lozysko bar_empty (10 j.) i uchwyt
        /// ze skory btn_parch_normal (20 j.). Zamiast szarej belki slider_thin_bed_* gry.</summary>
        private static void BkScrollbar(Scr624Ctx c, Widget sb, Sprite track, Sprite knob, Sprite hbed, Sprite hknob)
        {
            bool vert = sb.HeightSizePolicy == SizePolicy.StretchToParent && sb.WidthSizePolicy != SizePolicy.StretchToParent;
            for (int k = 0; k < sb.ChildCount; k++)
            {
                var ch = sb.GetChild(k);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var hb = ch as BrushWidget;
                if (hb != null)
                {
                    Sprite s = vert ? knob : hknob;
                    var b = s != null ? c.Own(hb) : null;
                    if (b == null) continue;
                    AllLayerSprites(b, s);
                    Scr624Ctx.ZeroOffsets(b);
                    if (vert) c.Put(ch, F624.SW, 16f);
                    else c.Put(ch, F624.SH, 20f);
                }
                else if (c.OrigSprite(ch) != null)
                {
                    Sprite s = vert ? track : hbed;
                    if (s == null) continue;
                    c.PutSpr(ch, s);
                    c.PutCol(ch, Color.White);
                    c.Put(ch, F624.Alpha, 1f);
                    if (vert) c.Put(ch, F624.SW, 8f);
                    else c.Put(ch, F624.SH, 10f);
                }
            }
        }

        /// <summary>Maska drzewa (kultury, tytuly, projekty wsi) z gradientem pergaminu - 299r5 (R4-31): ze WSZYSTKICH czterech stron (drzewo kultur
        /// przewijane poziomo - lewa i prawa krawedz gasna, gdy tresc tam wystaje; gora i dol tak samo). Widocznosc co klatke (FadeFrame). Brak
        /// tekstury - bez maski (twarde ciecie jak w grze).</summary>
        private static void FadeEdges(Widget rect, string key)
        {
            if (FadeSprite(0) == null || FadeSprite(1) == null) return;
            MaskStrip(rect, key + "_b", 0, true, -1f);
            MaskStrip(rect, key + "_t", 2, true, -1f);
            MaskStrip(rect, key + "_r", 1, true, -1f);
            MaskStrip(rect, key + "_l", 3, true, -1f);
        }

        /// <summary>299r4 recenzja (pkt 1): drzewo tytulow (InnerPanel w RightSideRect przewijanego panelu) na srodku okna TYLKO, gdy sie miesci; wyzsze
        /// (szersze) od okna - od gory (od lewej), inaczej przewijanie nie siega gornej (lewej) czesci drzewa. Pomiar po pierwszej klatce.</summary>
        private static void TreeAlign(Scr624Ctx c, Widget rect)
        {
            if (!Geom624.Ok) return;
            Widget inner = null;
            for (int k = 0; k < rect.ChildCount && inner == null; k++) { var ch = rect.GetChild(k); if (ch != null && ch.Id == "InnerPanel" && !Scr624Ctx.IsOurs(ch)) inner = ch; }
            if (inner == null || inner.HeightSizePolicy != SizePolicy.CoverChildren) return;
            float ih = Geom624.SizeY(inner), rh = Geom624.SizeY(rect), iw = Geom624.SizeX(inner), rw = Geom624.SizeX(rect);
            if (ih < 1f || rh < 1f) { BkRetry(c.Mark); return; }
            c.PutVA(inner, ih < rh - 8f ? VerticalAlignment.Center : VerticalAlignment.Top);
            if (iw > 1f && rw > 1f && inner.WidthSizePolicy == SizePolicy.CoverChildren && c.Orig(inner, F624.ML) < 1f)
                c.PutHA(inner, iw < rw - 8f ? HorizontalAlignment.Center : HorizontalAlignment.Left);
            if (iw > 1f && rw > 1f) TreeCenter(c, rect, iw, rw);   // 299r5 (R4-35): korzen drzewa tytulow na srodku, nie pusty rog
        }

        private const float FadeSize = 24f;   // 299r4 (R3-36): gradient zaniku 24 j.
        private static readonly Sprite[] _fadeSpr = new Sprite[4];
        private static readonly TaleWorlds.Engine.Texture[] _fadeTex = new TaleWorlds.Engine.Texture[4];   // referencje - tekstury zyja do konca sesji (4 x 1 KB)
        private static bool _fadeTried;

        /// <summary>Obrazek maski dla krawedzi dir (0 dol, 1 prawo, 2 gora, 3 lewo): biel z alfa rosnaca KU krawedzi.</summary>
        private static Sprite FadeSprite(int dir)
        {
            if (!_fadeTried)
            {
                _fadeTried = true;
                try
                {
                    for (int d = 0; d < 4; d++)
                    {
                        bool vert = d == 0 || d == 2;
                        int w = vert ? 4 : 64, h = vert ? 64 : 4;
                        _fadeTex[d] = TaleWorlds.Engine.Texture.CreateFromMemory(FadePng(w, h, vert, d >= 2));
                        if ((object)_fadeTex[d] != null && _fadeTex[d].IsValid)
                            _fadeSpr[d] = new Nine299Sprite("arm_n299_bk_fade_" + d, new TaleWorlds.TwoDimension.Texture(new EngineTexture(_fadeTex[d])), w, h, SpriteNinePatchParameters.Empty);
                    }
                }
                catch (Exception e) { Log.Error("Skin299New.FadeSprite", e); }
                if (_fadeSpr[0] == null || _fadeSpr[1] == null) Log.Info(P + "maska z gradientem drzew BK niedostepna - drzewa ciete jak w grze.");
            }
            return dir >= 0 && dir < 4 ? _fadeSpr[dir] : null;
        }

        /// <summary>PNG RGBA w x h: biel, alfa wedlug smoothstep wzdluz osi (down - pionowo, inaczej poziomo) od 0 do 0,92; rev - odwrotnie (gora / lewo)
        /// (zlib z blokiem bez kompresji).</summary>
        private static byte[] FadePng(int w, int h, bool down, bool rev)
        {
            int row = 1 + w * 4;
            var raw = new byte[h * row];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float t = down ? (y + 0.5f) / h : (x + 0.5f) / w;
                    if (rev) t = 1f - t;
                    float s = t * t * (3f - 2f * t);
                    int o = y * row + 1 + x * 4;
                    raw[o] = 255; raw[o + 1] = 255; raw[o + 2] = 255; raw[o + 3] = (byte)Math.Round(255f * 0.92f * s);
                }
            var z = new List<byte> { 0x78, 0x01, 0x01, (byte)(raw.Length & 0xFF), (byte)(raw.Length >> 8), (byte)(~raw.Length & 0xFF), (byte)((~raw.Length >> 8) & 0xFF) };
            z.AddRange(raw);
            uint a = 1, bb = 0;
            foreach (byte x in raw) { a = (a + x) % 65521; bb = (bb + a) % 65521; }
            uint ad = (bb << 16) | a;
            z.Add((byte)(ad >> 24)); z.Add((byte)(ad >> 16)); z.Add((byte)(ad >> 8)); z.Add((byte)ad);
            var o2 = new List<byte> { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            PngChunk(o2, "IHDR", new byte[] { (byte)(w >> 24), (byte)(w >> 16), (byte)(w >> 8), (byte)w, (byte)(h >> 24), (byte)(h >> 16), (byte)(h >> 8), (byte)h, 8, 6, 0, 0, 0 });
            PngChunk(o2, "IDAT", z.ToArray());
            PngChunk(o2, "IEND", new byte[0]);
            return o2.ToArray();
        }

        private static void PngChunk(List<byte> o, string type, byte[] d)
        {
            o.Add((byte)(d.Length >> 24)); o.Add((byte)(d.Length >> 16)); o.Add((byte)(d.Length >> 8)); o.Add((byte)d.Length);
            var td = new byte[4 + d.Length];
            for (int i = 0; i < 4; i++) td[i] = (byte)type[i];
            Array.Copy(d, 0, td, 4, d.Length);
            o.AddRange(td);
            uint crc = 0xFFFFFFFFu;
            foreach (byte x in td)
            {
                crc ^= x;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
            crc ^= 0xFFFFFFFFu;
            o.Add((byte)(crc >> 24)); o.Add((byte)(crc >> 16)); o.Add((byte)(crc >> 8)); o.Add((byte)crc);
        }

        /// <summary>Okno projektow wsi: pusty krag biezacego projektu ukryty, gdy nic nie wybrano; napis wychodzacy za rame (Items Produced) zawijany
        /// w kolumnie do 32 j. od prawej krawedzi okna.</summary>
        private static void BkProject(Scr624Ctx c, Widget win)
        {
            var all = c.All(win);
            float k = c.K;
            bool village = false;
            for (int i = 0; i < all.Count && !village; i++) village = all[i].Id == "CurrentProjectPanel";
            float wr = Geom624.Ok ? Geom624.PosX(win) + Geom624.SizeX(win) : 0f;
            for (int i = 0; i < all.Count; i++)
            {
                var w = all[i];
                if (village) ProjectR5(c, w);   // 299r5 (R4-35)
                var bw = w as BrushWidget;
                if (bw != null && Scr624Ctx.BaseName(c.GameBrush(bw)) == "TownManagement.CurrentProject.DefaultBackground" && w.ParentWidget != null)
                {
                    var par = w.ParentWidget;
                    Widget vis = null;
                    for (int j = 0; j < par.ChildCount && vis == null; j++) { var ch = par.GetChild(j); if (ch != null && Scr624Ctx.IsType(ch.GetType(), "DevelopmentItemVisualWidget")) vis = ch; }
                    if (vis == null) continue;
                    bool none = string.IsNullOrEmpty(StrProp(vis, "SpriteCode"));
                    // 299r4 (R3-39): czarny krag 193 j. (tlo biezacego projektu gry) zawsze ukryty - na pergaminie B to czarna plama; obraz
                    // projektu zostaje, gdy jest
                    c.PutVis(w, false);
                    c.PutVis(vis, !none);
                    continue;
                }
                if (!(w is TextWidget) || wr <= 1f || w.WidthSizePolicy != SizePolicy.CoverChildren) continue;
                float x0 = Geom624.PosX(w), x1 = x0 + Geom624.SizeX(w);
                float lim = wr - 32f / k;
                if (x1 <= lim || x0 >= lim) continue;
                float avail = (lim - x0) * k;
                if (avail < 60f) continue;
                c.PutWP(w, SizePolicy.Fixed);
                c.Put(w, F624.SW, avail);
                c.PutHP(w, SizePolicy.CoverChildren);
                // 299r4 (R3-39): wiersz siatki informacji (Items Produced) rosnie w DOL od gory komorki - zawiniety napis nie wchodzi na wiersz
                // wyzej (Goods Production); komorka siatki ma stala wysokosc 30 j.
                var cellW = w.ParentWidget;
                for (int up = 0; up < 3 && cellW != null && cellW.ParentWidget != null; up++, cellW = cellW.ParentWidget)
                    if (Scr624Ctx.IsType(cellW.ParentWidget.GetType(), "GridWidget")) { c.PutVA(cellW, VerticalAlignment.Top); MinMargin(c, cellW, F624.MT, 4f); break; }
            }
        }

        /// <summary>InkPass okien oryginalnych BK: przyciski z wlasna tabliczka (skora, kamien) zostaja z jasnym napisem.</summary>
        private static bool BkInkExcept(Widget w)
        {
            var b = w as ButtonWidget;
            if (b == null) return false;
            var g = _bk.C.GameBrush(b);
            var st = g != null ? g.DefaultStyle : null;
            if (g == null) return false;
            foreach (var l in g.Layers)
            {
                if (l == null || l.Sprite == null) continue;
                var sl = st != null ? st.GetLayer(l.Name) : null;
                bool hidden = sl != null ? sl.IsHidden : l.IsHidden;
                float a = sl != null ? sl.AlphaFactor : l.AlphaFactor;
                if (!hidden && a > 0.05f) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// 299r5 (kryt-r4 R4-31..R4-38) - runda 5 skorki BK / Diplomacy (ten sam widok _bk, zapis i cofanie Scr624Ctx, nasze widzety w _bk.Own):
    ///   - popup malzenstwa BK w rozmowie: warstwa BK wisi na MapScreen, a na wierzchu jest ekran rozmowy - szukamy jej tez tam (dotad popup zostawal
    ///     w wygladzie gry: checkbox, X 14 j., Accept na krawedzi, podpisy 8 j.);
    ///   - raport wojny: proporce 110 j. (procenty odsloniete), "War Exhaustion" na tabliczce skory nad procentem, separatory 1 j. atramentem,
    ///     tempo "25% / 25%" atramentem, dolny margines 24 j.;
    ///   - buntownicy: pasek sil wosk / ochra (zamiast blekitu i rozu), tlo uczestnikow bez czarnego kwadratu, wysokosc okna z tresci;
    ///   - nadanie lenna: naglowek tabeli skora z listwa (sort_bar), wiersze pergamin (row_light / row_hover / row_sel) z separatorem 1 j. i listwa
    ///     4 j. przy zaznaczonym, napisy atramentem, wysokosc listy z tresci; nadanie lenna i darowizna: Grant Fief / Accept glowny (mosiadz), Cancel
    ///     wtorny (skora), 16 j. odstepu, napis wysrodkowany w pionie;
    ///   - Realm: pasek legitymacji / wladzy korony na gorze (przed dziedzicami i sukcesja), separatory sekcji 24 j.; dwor: czarna nakladka slotu
    ///     (#00000099 BK) -> lekki cien atramentu;
    ///   - projekt wsi: duzy krag biezacego projektu ukryty (ikona jest w siatce), kolumny 410 j. zamiast 450 j. (dol nie wchodzi pod rame), pierscien
    ///     projektu mosiezny zamiast pomaranczowej poswiaty;
    ///   - start kampanii: rama B (frame_b, zelazo z mosiadzem, bez pergaminu - skora zostaje), kartusz "CHOOSE YOUR BEGINNING", tytuly kart 22 j.
    /// </summary>
    internal static partial class Skin299New
    {
        private static ScreenBase _bkOwner;     // ekran z warstwa BK biezacego przegladu (MapScreen, gdy popup BK jest pod rozmowa)
        private static readonly Color SepInk = new Color(0.29f, 0.18f, 0.09f, 0.45f);
        private static readonly Color WaxRed = Color.ConvertStringToColor("#8E2A1AFF");
        private static readonly Color Ochre = Color.ConvertStringToColor("#B07A2AFF");
        private static readonly Color SlotShade = new Color(0.29f, 0.18f, 0.09f, 0.22f);
        private static readonly List<Widget> _r5W = new List<Widget>();
        private static readonly List<ButtonWidget> _r5Btn = new List<ButtonWidget>();
        private struct SelBar { internal ButtonWidget Row; internal Widget Bar; }
        private static readonly List<SelBar> _selBars = new List<SelBar>();
        private static readonly HashSet<Widget> _centered = new HashSet<Widget>();

        /// <summary>299r5 (R4-38): warstwa BK na MapScreen, gdy na wierzchu jest inny ekran (rozmowa) i warstwa ma popup CraftingOrderPopup
        /// (propozycja malzenstwa). Okna mapy BK nad innym ekranem nie sa widoczne - tylko popup.</summary>
        private static GauntletLayer BkMapLayer(ScreenBase top)
        {
            ScreenBase ms;
            try { ms = SandBox.View.Map.MapScreen.Instance; } catch { return null; }
            if (ms == null || ReferenceEquals(ms, top)) return null;
            var l = FindLayer(ms, BkParch624.LayerName);
            var r = l != null && l.UIContext != null ? l.UIContext.Root : null;
            if (r == null) return null;
            for (int i = 0; i < r.ChildCount; i++)
            {
                var ch = r.GetChild(i);
                if (ch != null && ch.IsVisible && ch.Id == "CraftingOrderPopup") { _bkOwner = ms; return l; }
            }
            return null;
        }

        /// <summary>Separator 1 j. atramentem zamiast GradientDivider_9 gry (na pergaminie B niewidoczny).</summary>
        private static void InkSeparator(Scr624Ctx c, Widget w, float gap)
        {
            var white = GameSprite("BlankWhiteSquare_9");
            if (white == null) return;
            c.PutSpr(w, white);
            c.PutCol(w, SepInk);
            c.Put(w, F624.Alpha, 1f);
            c.Put(w, F624.SH, 1f);
            if (gap > 0f) { c.Put(w, F624.MT, gap); c.Put(w, F624.MB, gap); }
        }

        /// <summary>Kolor wszystkich warstw kazdego stylu pedzla (alfa warstw 1).</summary>
        private static void AllLayersColor(Brush b, Color col, float sat)
        {
            if (b == null) return;
            foreach (var l in b.Layers) if (l != null) { l.Color = col; l.AlphaFactor = 1f; if (sat != 0f) l.SaturationFactor = sat; }
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                foreach (var l in b.Layers)
                {
                    var sl = l != null ? st.GetLayer(l.Name) : null;
                    if (sl == null) continue;
                    sl.Color = col; sl.AlphaFactor = 1f;
                    if (sat != 0f) sl.SaturationFactor = sat;
                }
            }
        }

        /// <summary>Przycisk popupu Diplomacy: glowny - mosiadz btn_b_main (ciemny napis), wtorny - skora btn_parch (jasny napis); napis wysrodkowany
        /// w pionie i poziomie, bez przesuniec gry. false - brak grafiki.</summary>
        private static bool DiplBtn(Scr624Ctx c, ButtonWidget bw, bool main)
        {
            string k = main ? "btn_b_main_" : "btn_parch_";
            Sprite n = c.A.Get(k + "normal");
            if (bw == null || n == null) return false;
            Sprite h = c.A.Get(k + "hover") ?? n, p = c.A.Get(k + "pressed") ?? h, d = c.A.Get("btn_parch_disabled") ?? n;
            var b = c.Own(bw);
            if (b == null) return false;
            PlateBrush(b, n, h, p, h, d);
            Scr624Ctx.ZeroOffsets(b);
            _dpKeep.Add(bw);
            Walk(bw, _bkSub, 32);
            for (int i = 1; i < _bkSub.Count; i++)
            {
                var t = _bkSub[i] as BrushWidget;
                if (!(t is TextWidget || t is RichTextWidget)) continue;
                var tb = c.Own(t);
                if (tb == null) continue;
                if (main) { Scr624Ctx.Ink(tb, TitleInk); ScreenSkin624.PzStrip(tb); foreach (var st in tb.Styles) if (st != null) st.TextGlowColor = Clear; }
                else InkOnLeather(tb);
                tb.TextVerticalAlignment = TextVerticalAlignment.Center;
                tb.TextHorizontalAlignment = TextHorizontalAlignment.Center;
                Scr624Ctx.ZeroOffsets(tb);
                if (t.HeightSizePolicy == SizePolicy.StretchToParent) { c.Put(t, F624.MT, 0f); c.Put(t, F624.MB, 0f); }
                c.Put(t, F624.PY, 0f);
                _dpKeep.Add(t);
            }
            _bkSub.Clear();
            return true;
        }

        /// <summary>Po przegladzie popupu Diplomacy - poprawki rundy 5 wedlug warstwy.</summary>
        private static void DiplR5(Scr624Ctx c, Widget top, Widget border, Widget box, Widget close, float cartH)
        {
            string ln = c.Layer != null ? c.Layer.Name : null;
            Walk(top, _r5W, 6000);
            _r5Btn.Clear();
            Widget fiefList = null, rebelList = null;
            bool war = ln == "WarDetailLayer", rebels = ln == "RebelFactionsLayer", fief = ln == "GrantFiefLayer", gold = ln == "GoldDonationLayer";
            for (int i = 0; i < _r5W.Count; i++)
            {
                var w = _r5W[i];
                if (Scr624Ctx.IsOurs(w)) continue;
                var bw = w as BrushWidget;
                if (bw == null)
                {
                    string sn = OrigSpriteName(c, w);
                    if (sn == "GradientDivider_9") InkSeparator(c, w, war ? 12f : 0f);
                    else if (w.Id == "SettlementList") fiefList = w;
                    else if (w.Id == "RebelFactionItems") rebelList = w;
                    continue;
                }
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == null) continue;
                if (war && Scr624Ctx.IsType(w.GetType(), "MaskedTextureWidget") && w.ParentWidget != null && w.ParentWidget.ClipContents)
                {
                    // R4-36: proporzec 110 x 180 j. (proporcja 243 x 398) przy ramie, nad tabela - procenty odsloniete
                    bool left = w.HorizontalAlignment == HorizontalAlignment.Left;
                    c.Put(w, F624.SW, 110f); c.Put(w, F624.SH, 180f); c.Put(w, F624.PX, 0f);
                    c.Put(w, left ? F624.ML : F624.MR, 16f); c.Put(w, F624.MT, 16f);
                    continue;
                }
                if (war && bn == "ArmyManagement.Army.Tuple.Name" && w is TextWidget && w.ParentWidget is ListPanel)
                {
                    // podpis "War Exhaustion" nad procentem - tabliczka skory (proporzec juz go nie podpiera)
                    var par = w.ParentWidget;
                    int idx = par.GetChildIndex(w);
                    var nx = idx + 1 < par.ChildCount ? par.GetChild(idx + 1) : null;
                    if (nx != null && Scr624Ctx.IsType(nx.GetType(), "CriticalThresholdTextWidget")) DiplPlate(c, bw, c.A.Get("btn_parch_normal"), 150f, 28f);
                    continue;
                }
                if (war && Scr624Ctx.IsType(w.GetType(), "CriticalThresholdTextWidget")) { c.Put(w, F624.SW, 150f); continue; }
                if ((war || rebels) && bn == "Diplomacy.Faction.HelpButton" && (w is TextWidget || w is RichTextWidget))
                {
                    var tb = c.Own(bw);
                    if (tb != null) { Scr624Ctx.Ink(tb, TitleInk); ScreenSkin624.PzStrip(tb); }   // R4-36: tempo "25% / 25%" - kontrast >= 3:1
                    continue;
                }
                if (rebels && w.Id == "FillWidget" && w.ParentWidget != null && Scr624Ctx.IsType(w.ParentWidget.GetType(), "FillBarHorizontalWidget"))
                {
                    // R4-36: pasek sil - frakcja wosk, lojalisci ochra (pierwszy pasek rosnie w prawo)
                    var bar = w.ParentWidget;
                    bool first = bar.ParentWidget != null && bar.ParentWidget.GetChildIndex(bar) <= 1;
                    var fb = c.Own(bw);
                    AllLayersColor(fb, first ? WaxRed : Ochre, 0f);
                    if (fb != null && fb.GlobalAlphaFactor != 1f) fb.GlobalAlphaFactor = 1f;   // recenzja: Brush.AlphaFactor 0.6 z prefabu
                    var tr = bar as BrushWidget;
                    if (tr != null) { AllLayersColor(c.Own(tr), new Color(0.29f, 0.18f, 0.09f, 0.25f), 0f); c.Put(bar, F624.Alpha, 1f); }
                    continue;
                }
                if (rebels && (bn == "Encyclopedia.SubPage.Element" || bn == "Encyclopedia.SubPage.Element.Dead") && !(w is ButtonWidget))
                {
                    c.PutVis(w, false);   // R4-36: czarne tlo pod herbem uczestnika - herb (BannerCode) na pergaminie
                    continue;
                }
                if (fief && w is ButtonWidget && bn.StartsWith("Kingdom.Fiefs.Sort.", StringComparison.Ordinal))
                {
                    // R4-37: naglowek tabeli - skora z mosiezna listwa (zamiast czarnego kamienia)
                    var sb = c.A.Get("sort_bar");
                    var b = sb != null ? c.Own(bw) : null;
                    if (b != null) { PlateBrush(b, sb, sb, sb, sb, sb); Scr624Ctx.ZeroOffsets(b); }
                    continue;
                }
                if (fief && w is ButtonWidget && bn == "Kingdom.Item.Tuple") { FiefRow(c, (ButtonWidget)w); continue; }
                if (fief && bn == "Kingdom.Divider.White") { var b = c.Own(bw); if (b != null) AllLayersColor(b, SepInk, 0f); c.Put(w, F624.SH, 1f); continue; }
                if (w is ButtonWidget && (bn == "ButtonBrush2" || bn == "Popup.Done.Button" || bn == "Popup.Cancel.Button"
                    || bn == TripleDone || bn == TripleCancel)) _r5Btn.Add((ButtonWidget)w);
            }
            _r5W.Clear();
            // R4-37 / R4-36: hierarchia przyciskow - glowny mosiadz, wtorny skora, 16 j. odstepu
            if (fief && _r5Btn.Count >= 2)
            {
                DiplBtn(c, _r5Btn[0], true);
                DiplBtn(c, _r5Btn[1], false);
                if (_r5Btn[0].ParentWidget != null) c.Put(_r5Btn[0].ParentWidget, F624.MR, 8f);
                if (_r5Btn[1].ParentWidget != null) c.Put(_r5Btn[1].ParentWidget, F624.ML, 8f);
            }
            else if (gold)
            {
                // recenzja: DonateGold ma Standard.TriplePopupCloseButtons (Cancel z lewej, Accept z prawej, Reset na srodku) - Accept glowny,
                // Cancel wtorny, 16 j. odstepu od Resetu
                ButtonWidget done = null, cancel = null;
                for (int i = 0; i < _r5Btn.Count; i++)
                {
                    var b = _r5Btn[i];
                    string bn = Scr624Ctx.BaseName(c.GameBrush(b));
                    DiplBtn(c, b, bn == "Popup.Done.Button" || bn == TripleDone);
                    if (bn == TripleDone) done = b; else if (bn == TripleCancel) cancel = b;
                }
                if (done != null && cancel != null) TripleGap(c, cancel, done);
            }
            else if (rebels)
            {
                // recenzja: Join / Start Rebellion glowne, Leave (drugi Popup.Cancel.Button w rzedzie, po Join) wtorny
                for (int i = 0; i < _r5Btn.Count; i++) DiplBtn(c, _r5Btn[i], !RebelLeave(c, _r5Btn[i]));
            }
            _r5Btn.Clear();
            if (war && border != null)
            {
                // R4-36: dolny margines 24 j. (Fiefs 14 j. od ramy) - okno wyzsze o 12 j. (po 6 j. w gore i w dol), X dalej na narozu
                float oh = c.Orig(border, F624.SH);
                if (oh > 100f) { c.Put(border, F624.SH, oh + 12f); if (close != null) c.Put(close, F624.PY, c.Orig(close, F624.PY) - 6f); }
            }
            if (fief && fiefList != null) FiefHeight(c, fiefList);
            if (rebels && rebelList != null && border != null && box != null) RebelHeight(c, rebelList, border, box, close, cartH);
        }

        /// <summary>R4-37: wiersz lenna - pergamin (row_light / row_hover / row_sel), napisy atramentem, separator 1 j. u dolu, listwa 4 j. przy zaznaczonym
        /// (widocznosc co klatke z IsSelected - wiersz nie przekazuje stanu dzieciom).</summary>
        private static void FiefRow(Scr624Ctx c, ButtonWidget row)
        {
            Sprite rl = c.A.Get("row_light"), rh = c.A.Get("row_hover") ?? rl, rs = c.A.Get("row_sel") ?? rh;
            if (rl == null) return;
            var b = c.Own(row);
            if (b == null) return;
            PlateBrush(b, rl, rh, rh, rs, rl);
            Scr624Ctx.ZeroOffsets(b);
            Walk(row, _bkSub, 64);
            for (int i = 1; i < _bkSub.Count; i++)
            {
                var t = _bkSub[i] as BrushWidget;
                if (!(t is TextWidget || t is RichTextWidget)) continue;
                var tb = c.Own(t);
                if (tb == null) continue;
                Scr624Ctx.Ink(tb, TitleInk);
                ScreenSkin624.PzStrip(tb);
                foreach (var st in tb.Styles) if (st != null) st.TextGlowColor = Clear;
            }
            _bkSub.Clear();
            string sid = OurId + "gf_sep", bid = OurId + "gf_sel";
            Widget sep = null, bar = null;
            for (int i = 0; i < row.ChildCount; i++) { var ch = row.GetChild(i); if (ch == null) continue; if (ch.Id == sid) sep = ch; else if (ch.Id == bid) bar = ch; }
            if (sep == null)
            {
                var white = GameSprite("BlankWhiteSquare_9");
                if (white != null)
                {
                    sep = new Widget(row.Context) { Id = sid, Sprite = white, Color = SepInk, DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
                    sep.WidthSizePolicy = SizePolicy.StretchToParent; sep.HeightSizePolicy = SizePolicy.Fixed; sep.SuggestedHeight = 1f;
                    sep.VerticalAlignment = VerticalAlignment.Bottom;
                    row.AddChild(sep);
                    _bk.Own.Add(sep);
                }
            }
            if (bar == null)
            {
                var sb = c.A.Get("sel_bar");
                if (sb != null)
                {
                    bar = new Widget(row.Context) { Id = bid, Sprite = sb, DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
                    bar.WidthSizePolicy = SizePolicy.Fixed; bar.SuggestedWidth = 4f; bar.HeightSizePolicy = SizePolicy.StretchToParent;
                    bar.HorizontalAlignment = HorizontalAlignment.Left;
                    bar.IsVisible = row.IsSelected;
                    row.AddChild(bar);
                    _bk.Own.Add(bar);
                }
            }
            if (bar != null)
            {
                bool known = false;
                for (int i = 0; i < _selBars.Count && !known; i++) known = ReferenceEquals(_selBars[i].Bar, bar);
                if (!known) { if (_selBars.Count > 128) _selBars.RemoveAt(0); _selBars.Add(new SelBar { Row = row, Bar = bar }); }
            }
        }

        /// <summary>Co klatke (BkLayer): listwa zaznaczonego wiersza lenna wedlug IsSelected wiersza.</summary>
        private static void SelBarFrame()
        {
            for (int i = _selBars.Count - 1; i >= 0; i--)
            {
                var e = _selBars[i];
                if (e.Bar == null || e.Row == null || e.Bar.ParentWidget == null) { _selBars.RemoveAt(i); continue; }
                bool on = e.Row.IsSelected;
                if (e.Bar.IsVisible != on) e.Bar.IsVisible = on;
            }
        }

        private const string TripleDone = "Standard.TriplePopupCloseButtons.DoneButton", TripleCancel = "Standard.TriplePopupCloseButtons.CancelButton";

        /// <summary>Przycisk Leave frakcji buntownikow: Popup.Cancel.Button, przed nim w tym samym rodzicu drugi taki przycisk (Join).</summary>
        private static bool RebelLeave(Scr624Ctx c, ButtonWidget b)
        {
            var par = b.ParentWidget;
            if (par == null || Scr624Ctx.BaseName(c.GameBrush(b)) != "Popup.Cancel.Button") return false;
            int me = par.GetChildIndex(b);
            for (int k = 0; k < me; k++)
            {
                var o = par.GetChild(k) as ButtonWidget;
                if (o != null && Scr624Ctx.BaseName(c.GameBrush(o)) == "Popup.Cancel.Button") return true;
            }
            return false;
        }

        /// <summary>Darowizna: Cancel (z lewej) i kontener Accept (z prawej) wezsze od strony Resetu, az odstep od Resetu ma co najmniej 16 j.
        /// (w grze trzy czesci jednej listwy stykaja sie). Odstep liczony dla szerokosci z prefabu; pomiar po pierwszej klatce.</summary>
        private static void TripleGap(Scr624Ctx c, ButtonWidget cancel, ButtonWidget done)
        {
            var par = cancel.ParentWidget;
            if (par == null || !Geom624.Ok) return;
            Widget reset = null;
            for (int k = 0; k < par.ChildCount && reset == null; k++)
            {
                var o = par.GetChild(k) as ButtonWidget;
                if (o != null && !ReferenceEquals(o, cancel) && Scr624Ctx.BaseName(c.GameBrush(o)) == "Standard.TriplePopupCloseButtons.ResetButton") reset = o;
            }
            Widget dc = done.WidthSizePolicy == SizePolicy.StretchToParent && done.ParentWidget != null ? done.ParentWidget : done;
            if (reset == null || dc.WidthSizePolicy != SizePolicy.Fixed || cancel.WidthSizePolicy != SizePolicy.Fixed) return;
            float rx = Geom624.PosX(reset), rw = Geom624.SizeX(reset), cx = Geom624.PosX(cancel), cw = Geom624.SizeX(cancel), dx = Geom624.PosX(dc);
            if (rw < 1f || cw < 1f) { BkRetry(c.Mark); return; }
            float oc = c.Orig(cancel, F624.SW), od = c.Orig(dc, F624.SW);
            // zmierzony odstep + juz zabrana szerokosc = odstep przy szerokosci z prefabu (Cancel kurczy sie w prawo do lewej, Accept - w lewo)
            float gl = (rx - (cx + cw)) * c.K - (oc - cancel.SuggestedWidth);
            float gr = (dx - (rx + rw)) * c.K - (od - dc.SuggestedWidth);
            float cut = Math.Max(0f, 16f - Math.Min(gl, gr));
            if (oc > 80f + cut) c.Put(cancel, F624.SW, oc - cut);
            if (od > 80f + cut) c.Put(dc, F624.SW, od - cut);
        }

        /// <summary>R4-37: wysokosc listy lenn z tresci (okno przyciecia 400 j. i obszar 450 j. z prefabu - przy 3 lennach 130 j. pustki).</summary>
        private static void FiefHeight(Scr624Ctx c, Widget list)
        {
            if (!Geom624.Ok) return;
            var clip = list.ParentWidget;
            var w400 = clip != null && clip.ParentWidget != null && clip.ParentWidget.ParentWidget != null ? clip.ParentWidget.ParentWidget.ParentWidget : null;
            var w450 = w400 != null && w400.ParentWidget != null ? w400.ParentWidget.ParentWidget : null;
            if (w400 == null || w450 == null) return;
            float o400 = c.Orig(w400, F624.SH), o450 = c.Orig(w450, F624.SH);
            if (Math.Abs(o400 - 400f) > 1f || Math.Abs(o450 - 450f) > 1f) return;
            float h = Geom624.SizeY(list) * c.K;
            if (h < 1f) { BkRetry(c.Mark); return; }
            float nh = Math.Max(100f, Math.Min(o400, h + 4f));
            c.Put(w400, F624.SH, nh);
            c.Put(w450, F624.SH, o450 - o400 + nh);
        }

        /// <summary>R4-36: wysokosc okna buntownikow z tresci: lista frakcji (najwyzej 530 j.) + gorna czesc + 24 j. marginesu.</summary>
        private static void RebelHeight(Scr624Ctx c, Widget list, Widget border, Widget box, Widget close, float cartH)
        {
            if (!Geom624.Ok) return;
            float h = Geom624.SizeY(list) * c.K;
            if (h < 1f) { BkRetry(c.Mark); return; }
            float bh = Math.Max(120f, Math.Min(530f, h + 4f));
            float top = c.Orig(box, F624.PY) + cartH;
            float total = top + bh + 28f;
            c.Put(box, F624.SH, bh);
            c.Put(border, F624.SH, total);
            if (close != null) c.Put(close, F624.PY, -total * 0.5f);
        }

        /// <summary>R4-33 / R4-34: kingdom BK - nakladka slotu (#00000099 BK, czarne sloty dworu) -> lekki cien atramentu; separator sekcji 24 j.
        /// (kolejnosc sekcji Realm i Kariery - KdFlip).</summary>
        private static bool KdR5(Scr624Ctx c, Widget w)
        {
            string sn = OrigSpriteName(c, w);
            if (sn == "BlankWhiteSquare" && w.ParentWidget is ButtonWidget && w.Color.Alpha > 0.4f && w.Color.Red < 0.1f && w.Color.Green < 0.1f
                && Scr624Ctx.BaseName(c.GameBrush((ButtonWidget)w.ParentWidget)) == "TownManagement.Governor")
            {
                c.PutCol(w, SlotShade);
                return true;
            }
            if (sn == "SPGeneral\\TownManagement\\horizontal_divider" && _kdScr != Scr624.Clan)   // dwor rodu: uklad skorki rodu
            {
                MinMargin(c, w, F624.MT, 24f);
                MinMargin(c, w, F624.MB, 24f);
                return true;
            }
            return false;
        }

        // 299r5 recenzja (R4-32 / R4-33): w tej wersji gry VerticalBottomToTop uklada PIERWSZE dziecko NA DOLE (zdjecia bk-krolestwo(-off)
        // i bk-krolestwo-kariera r4: dziedzice na gorze, SUCCESSION pod przyciskiem, HEIR pod portretem, "0" nad "Points Gain"; BKFillBar
        // z VerticalTopToBottom ma podpis nad paskiem). KingdomRealm.xml i MercenaryCareer.xml sa pisane od gory - stosy tych dwoch podzakladek
        // przelaczone na VerticalTopToBottom: Realm = wybor krolestwa, THE CROWN, ustroj, paski wladzy / LEGITYMACJI / zmeczenia, separator,
        // SUCCESSION, sukcesja, opis, dziedzice (HEIR nad portretem); Kariera = status kontraktu przy gornej ramie, liczby (naglowek nad
        // wartoscia), PRIVILEGES, Request, LEVY / PROFESSIONAL z naglowkiem nad postacia i Create. Zapis pierwotnej metody, KdUnflip oddaje.
        private static readonly Dictionary<ListPanel, LayoutMethod> _kdFlip = new Dictionary<ListPanel, LayoutMethod>();
        private static readonly List<Widget> _kdFlipW = new List<Widget>();
        private static System.Reflection.MethodInfo _kdDirty;
        private static bool _kdDirtyTried;

        private static void KdFlip(Widget sp)
        {
            bool realm = sp.Id == "RealmScrollablePanel", career = false;
            if (!realm && sp.Id != "CouncilScrollablePanel") return;
            _kdFlipW.Clear();
            _kdFlipW.Add(sp);
            for (int i = 0; i < _kdFlipW.Count && i < 3000; i++)
            {
                var w = _kdFlipW[i];
                if (!realm && !career && Scr624Ctx.IsType(w.GetType(), "CharacterTableauWidget")) career = true;   // Kariera (Demesne ma ten sam Id panelu)
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _kdFlipW.Add(ch); }
            }
            if (realm || career)
            {
                for (int i = 0; i < _kdFlipW.Count; i++)
                {
                    var lp = _kdFlipW[i] as ListPanel;
                    if (lp == null || lp.StackLayout == null || lp.StackLayout.LayoutMethod != LayoutMethod.VerticalBottomToTop || _kdFlip.ContainsKey(lp)) continue;
                    if (_kdFlip.Count > 256) KdUnflip();
                    _kdFlip[lp] = LayoutMethod.VerticalBottomToTop;
                    lp.StackLayout.LayoutMethod = LayoutMethod.VerticalTopToBottom;
                    KdDirty(lp);
                }
            }
            _kdFlipW.Clear();
        }

        private static void KdUnflip()
        {
            foreach (var kv in _kdFlip)
            {
                try
                {
                    var lp = kv.Key;
                    if (lp != null && lp.StackLayout != null && lp.StackLayout.LayoutMethod == LayoutMethod.VerticalTopToBottom) { lp.StackLayout.LayoutMethod = kv.Value; KdDirty(lp); }
                }
                catch { }
            }
            _kdFlip.Clear();
        }

        private static void KdDirty(Widget w)
        {
            if (!_kdDirtyTried)
            {
                _kdDirtyTried = true;
                _kdDirty = typeof(Widget).GetMethod("SetMeasureAndLayoutDirty", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public, null, Type.EmptyTypes, null);
            }
            try { if (_kdDirty != null) _kdDirty.Invoke(w, null); } catch { }
        }

        /// <summary>R4-35: drzewo szersze od okna (tytuly) - raz na okno przewiniete poziomo na srodek (korzen drzewa widoczny zamiast pustego rogu).</summary>
        private static void TreeCenter(Scr624Ctx c, Widget rect, float iw, float rw)
        {
            // tylko drzewo tytulow (wezly EncyclopediaUnitTreeNodeItemBrushWidget) - drzewo kultur zaczyna sie od pierwszej epoki (od lewej)
            Widget inner = null;
            for (int k = 0; k < rect.ChildCount && inner == null; k++) { var ch = rect.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) inner = ch; }
            var n1 = inner != null && inner.ChildCount > 0 ? inner.GetChild(0) : null;
            var n2 = n1 != null && n1.ChildCount > 0 ? n1.GetChild(0) : null;
            if (n2 == null || !Scr624Ctx.IsType(n2.GetType(), "EncyclopediaUnitTreeNodeItemBrushWidget")) return;
            var sp = rect.ParentWidget as ScrollablePanel;
            var hs = sp != null ? sp.HorizontalScrollbar : null;
            if (hs == null || _centered.Contains(hs) || iw <= rw + 8f) return;
            // recenzja: suwak jeszcze bez zakresu (pierwsza klatka) - ponowienie; oznaczenie dopiero przy przewinieciu
            if (!(hs.MaxValue > hs.MinValue + 0.5f)) { BkRetry(c.Mark); return; }
            if (_centered.Count > 64) _centered.Clear();
            _centered.Add(hs);
            try { hs.ValueFloat = (hs.MinValue + hs.MaxValue) * 0.5f; } catch { }
        }

        /// <summary>R4-35: projekt wsi - duzy krag biezacego projektu ukryty bez obrazu (brak obrazu dawal czarne kolo 180 j.), kolumny 410 j.
        /// (dol nie wchodzi pod rame), pierscien projektu mosiezny (szarosc x mosiadz zamiast pomaranczowej poswiaty).</summary>
        private static void ProjectR5(Scr624Ctx c, Widget w)
        {
            if (w.Id == "CurrentProjectPanel" && w is ButtonWidget)
            {
                // recenzja: krag ukryty TYLKO bez obrazu projektu (pusty SpriteCode); z obrazem zostaje
                Widget vis = null;
                for (int j = 0; j < w.ChildCount && vis == null; j++) { var ch = w.GetChild(j); if (ch != null && Scr624Ctx.IsType(ch.GetType(), "DevelopmentItemVisualWidget")) vis = ch; }
                c.PutVis(w, vis != null && !string.IsNullOrEmpty(StrProp(vis, "SpriteCode")));
                return;
            }
            if (!(w is BrushWidget) && w.HeightSizePolicy == SizePolicy.Fixed && Math.Abs(c.Orig(w, F624.SH) - 450f) < 1f) { c.Put(w, F624.SH, 410f); return; }
            var bw = w as BrushWidget;
            if (bw == null) return;
            string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
            if (bn == "TownManagement.Project.Ring" || bn == "TownManagement.Daily.Project.Ring") AllLayersColor(c.Own(bw), Brass, -100f);
        }

        /// <summary>R4-38: start kampanii BK (popup CraftingOrderPopup z kartami) - rama B frame_b (zelazo + mosiadz, BEZ pergaminu - skora pod
        /// kartami zostaje) zamiast szarej frame_9 z nitami, kartusz "CHOOSE YOUR BEGINNING" na gornej krawedzi, tytuly kart jedna wielkoscia 22 j.</summary>
        private static void OrderStart(Scr624Ctx c, Widget frame9, string title)
        {
            var par = frame9.ParentWidget;
            if (par == null || par is ListPanel || c.A == null) return;
            string id = OurId + "order_frame_b";
            Widget fr = null;
            for (int i = 0; i < par.ChildCount && fr == null; i++) { var ch = par.GetChild(i); if (ch != null && ch.Id == id) fr = ch; }
            if (fr == null)
            {
                float l, r, t, b;
                var n9 = c.A.Nine("frame_b", out l, out r, out t, out b);
                if (n9 == null) { c.Miss("rama 'frame_b' startu kampanii"); return; }
                fr = Scr624Ctx.Slices9(par.Context, n9, l, r, t, b);
                if (fr.ChildCount > 0) fr.GetChild(0).IsVisible = false;   // srodek (pergamin) - skora okna zostaje
                fr.Id = id;
                fr.WidthSizePolicy = SizePolicy.StretchToParent; fr.HeightSizePolicy = SizePolicy.StretchToParent;
                fr.MarginLeft = frame9.MarginLeft; fr.MarginTop = frame9.MarginTop; fr.MarginRight = frame9.MarginRight; fr.MarginBottom = frame9.MarginBottom;
                par.AddChildAtIndex(fr, Math.Max(0, par.GetChildIndex(frame9)));
                _bk.Own.Add(fr);
            }
            c.PutVis(frame9, false);
            var cart = DiplCartouche(c, par, null, title);
            if (cart != null && Math.Abs(cart.MarginTop - 18f) < 0.5f) cart.MarginTop = -2f;   // na gornej krawedzi pola kart (pole 60 j. od gory)
        }
    }
}
