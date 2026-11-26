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
        private static readonly List<Widget> _bkOrig = new List<Widget>();      // 299r3: oryginalne okna BK z arkuszem B (biezacy przeglad)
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
            var l = DiplLayer(top) ?? FindLayer(top, BkParch624.LayerName);
            BkPoke(l);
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
                if (p != null) { layer = kl; mark = p; }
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
            if (c.Mark != null && c.Mark.Id == KdBkPanelId) { ApplyBkKingdom(c); return; }         // 299r3 R2-27/28: BK w ekranie krolestwa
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
            if (top == null || top.GetType().Name.IndexOf("Kingdom", StringComparison.Ordinal) < 0) { _kdBkLayer = null; _kdBkPanel = null; return null; }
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
                if (ReferenceEquals(r, _kdMissRoot) && ReferenceEquals(r.GetChild(0), _kdMissFirst)) continue;
                Walk(r, _kdFind, 20000);
                Widget found = null;
                for (int k = 0; k < _kdFind.Count && found == null; k++) if (_kdFind[k].Id == KdBkPanelId) found = _kdFind[k];
                _kdFind.Clear();
                if (found == null) { _kdMissRoot = r; _kdMissFirst = r.GetChild(0); continue; }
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
            var kc = ScreenSkin624.Ctx(Scr624.Kingdom);
            var cur = bw.ReadOnlyBrush;
            if (kc != null && cur != null && kc.Ours(cur)) return cur;
            // recenzja 299r3 (ryzyko scalania): przy dzialajacej skorce krolestwa NIE klonujemy sami - ona sklonowalaby nasz klon i po naszym Drop
            // przywrocila go (nasze pismo do zamkniecia ekranu); czekamy na jej klon (PzInk/PlatePass klonuja napisy panelu w kazdym przegladzie)
            if (kc != null && !kc.Dead && kc.HasTree && !c.Ours(cur)) return null;
            return c.Own(bw);
        }

        /// <summary>Pedzel gry napisu w ekranie krolestwa: lancuch ClonedFrom w dol, poki pedzel jest klonem skorki krolestwa albo naszym.</summary>
        private static Brush KdGame(Scr624Ctx c, BrushWidget bw)
        {
            var kc = ScreenSkin624.Ctx(Scr624.Kingdom);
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
                        // darowizna: tor, wypelnienie i rama suwaka - nazwy SPGeneral\SPOptions\..., ktore warstwa globalna ma w stylu B
                        var g = GameSprite("SPGeneral\\" + sn);
                        if (g != null) c.PutSpr(w, g);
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
            if (canvas is BrushWidget) Scr624Ctx.HideLayers(c.Own((BrushWidget)canvas));
            else c.PutSpr(canvas, null);
            for (int i = 0; i < _dpFrames.Count; i++) Scr624Ctx.HideLayers(c.Own(_dpFrames[i]));
            _dpFrames.Clear();
            if (c.InsertBg(canvas, "dipl_sheet", "sheet", -14f, -14f, -14f, -14f, 1f, 0) == null) c.Miss("arkusz 'sheet' popupu Diplomacy");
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
            _dpKeep.Clear();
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
        private static void DiplPlate(Scr624Ctx c, BrushWidget t, Sprite plate)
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
            c.Put(t, F624.SW, 140f);
            c.Put(t, F624.SH, 32f);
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
            Walk(p, _kdW, 12000);
            var body = BodyFont();
            for (int i = 1; i < _kdW.Count; i++)
            {
                var w = _kdW[i];
                var t = w.GetType();
                if (Scr624Ctx.IsType(t, "ScrollablePanel"))
                {
                    // tresc w ScrollablePanel z marginesem 24 j. od ramy arkusza (dol 48 - ostatni wiersz 40 j. wyzej niz dotad)
                    if (w.HeightSizePolicy == SizePolicy.StretchToParent)
                    {
                        MinMargin(c, w, F624.MT, 24f);
                        MinMargin(c, w, F624.MB, 48f);
                        MinMargin(c, w, F624.MR, 24f);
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
                    continue;
                }
                var bw = w as BrushWidget;
                if (bw == null)
                {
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
                    SetFont(KdBrush(c, bw), body, s != null && s.Length > 60 ? 18 : 0);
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
                var kc = ScreenSkin624.Ctx(Scr624.Kingdom);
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
                        if (ch != null && !ReferenceEquals(ch, w) && !Scr624Ctx.IsOurs(ch) && (ch is TextWidget || ch is RichTextWidget)) c.Put(ch, F624.MT, 6f);
                    }
            }
        }

        private static readonly HashSet<Widget> _kdFixed = new HashSet<Widget>();

        /// <summary>Ramka juz przestawiona przez nas na stala wysokosc (PutHP zapisuje polityke gry - przy kolejnym przegladzie widzimy Fixed).</summary>
        private static bool IsFixedByUs(Widget w)
        {
            if (w.HeightSizePolicy == SizePolicy.StretchToParent)
            {
                if (_kdFixed.Count > 400) _kdFixed.Clear();
                _kdFixed.Add(w);
                return true;
            }
            return _kdFixed.Contains(w);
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
                    if (Under(w, _bkOrig)) { MinMargin(c, w, F624.MB, 16f); MinMargin(c, w, F624.MR, 16f); }
                    FadeEdges(w, "fade" + fades++);
                    continue;
                }
                if (!InOrderPopup(w)) continue;
                var bw = w as BrushWidget;
                if (bw == null)
                {
                    if (OrigSpriteName(c, w) == "scrollable_field_9" && w.ParentWidget != null)
                    {
                        // Accept 16 j. pod polem kart (byl na krawedzi kart / na linii panelu)
                        var par = w.ParentWidget;
                        for (int k = 0; k < par.ChildCount; k++)
                        {
                            var b = par.GetChild(k) as ButtonWidget;
                            if (b == null || b.VerticalAlignment != VerticalAlignment.Bottom) continue;
                            float want = c.Orig(b, F624.MB) + c.Orig(b, F624.SH) + 16f;
                            MinMargin(c, w, F624.MB, want);
                            break;
                        }
                    }
                    continue;
                }
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == "SPOptions.Checkbox.Empty.Button")
                {
                    if (cbE == null) cbE = GameSprite("Crafting\\checkbox_empty");
                    var b = cbE != null ? c.Own(bw) : null;
                    if (b != null) { AllLayerSprites(b, cbE); c.Put(w, F624.SW, 24f); c.Put(w, F624.SH, 24f); }
                }
                else if (bn == "SPOptions.Checkbox.Full.Button")
                {
                    if (cbF == null) cbF = GameSprite("Crafting\\checkbox_full");
                    var b = cbF != null ? c.Own(bw) : null;
                    if (b != null) AllLayerSprites(b, cbF);
                }
                else if ((w is RichTextWidget || w is TextWidget) && w.ParentWidget != null)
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
            }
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

        /// <summary>Maska z gradientem (recenzja 299r3: jeden obrazek z gradientem alfy zamiast 8 plaskich pasow, bez nakladania w rogu): przy dolnej
        /// krawedzi okna przyciecia pas 32 j. (alfa 0 -&gt; 0,92 w dol, krzywa smoothstep), przy prawej pas 32 j. (0 -&gt; 0,92 w prawo) konczacy sie
        /// nad dolnym pasem - tresc drzewa gasnie w kolor pergaminu zamiast twardego ciecia. Obrazki 4 x 64 i 64 x 4 px tworzone w pamieci (PNG),
        /// barwione kolorem widzetu. Nasze widzety bez myszy (zdjete z widokiem). Brak tekstury - bez maski (twarde ciecie jak w grze).</summary>
        private static void FadeEdges(Widget rect, string key)
        {
            var down = FadeSprite(true);
            var right = FadeSprite(false);
            if (down == null || right == null) return;
            OwnFade(rect, key + "_b", down, true);
            OwnFade(rect, key + "_r", right, false);
        }

        private const float FadeSize = 32f;
        private static Sprite _fadeDown, _fadeRight;
        private static bool _fadeTried;
        private static TaleWorlds.Engine.Texture _fadeTexD, _fadeTexR;   // referencje - tekstury zyja do konca sesji (2 x 1 KB)

        private static Sprite FadeSprite(bool down)
        {
            if (!_fadeTried)
            {
                _fadeTried = true;
                try
                {
                    _fadeTexD = TaleWorlds.Engine.Texture.CreateFromMemory(FadePng(4, 64, true));
                    _fadeTexR = TaleWorlds.Engine.Texture.CreateFromMemory(FadePng(64, 4, false));
                    if ((object)_fadeTexD != null && _fadeTexD.IsValid)
                        _fadeDown = new Nine299Sprite("arm_n299_bk_fade_down", new TaleWorlds.TwoDimension.Texture(new EngineTexture(_fadeTexD)), 4, 64, SpriteNinePatchParameters.Empty);
                    if ((object)_fadeTexR != null && _fadeTexR.IsValid)
                        _fadeRight = new Nine299Sprite("arm_n299_bk_fade_right", new TaleWorlds.TwoDimension.Texture(new EngineTexture(_fadeTexR)), 64, 4, SpriteNinePatchParameters.Empty);
                }
                catch (Exception e) { Log.Error("Skin299New.FadeSprite", e); }
                if (_fadeDown == null || _fadeRight == null) Log.Info(P + "maska z gradientem drzew BK niedostepna - drzewa ciete jak w grze.");
            }
            return down ? _fadeDown : _fadeRight;
        }

        /// <summary>PNG RGBA w x h: biel, alfa wedlug smoothstep wzdluz osi (down - w dol, inaczej w prawo) od 0 do 0,92 (zlib z blokiem bez kompresji).</summary>
        private static byte[] FadePng(int w, int h, bool down)
        {
            int row = 1 + w * 4;
            var raw = new byte[h * row];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float t = down ? (y + 0.5f) / h : (x + 0.5f) / w;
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

        private static void OwnFade(Widget parent, string key, Sprite s, bool bottom)
        {
            string id = OurId + key;
            for (int i = 0; i < parent.ChildCount; i++) { var ch = parent.GetChild(i); if (ch != null && ch.Id == id) return; }
            var w = new Widget(parent.Context);
            w.Id = id;
            w.Sprite = s;
            w.Color = new Color(ParchFade.Red, ParchFade.Green, ParchFade.Blue, 1f);
            w.DoNotAcceptEvents = true;
            w.DoNotPassEventsToChildren = true;
            if (bottom)
            {
                w.WidthSizePolicy = SizePolicy.StretchToParent; w.HeightSizePolicy = SizePolicy.Fixed; w.SuggestedHeight = FadeSize;
                w.VerticalAlignment = VerticalAlignment.Bottom;
            }
            else
            {
                w.HeightSizePolicy = SizePolicy.StretchToParent; w.WidthSizePolicy = SizePolicy.Fixed; w.SuggestedWidth = FadeSize;
                w.HorizontalAlignment = HorizontalAlignment.Right; w.MarginBottom = FadeSize;   // konczy sie nad dolnym pasem - bez podwojnej alfy w rogu
            }
            parent.AddChild(w);
            _bk.Own.Add(w);
        }

        /// <summary>Okno projektow wsi: pusty krag biezacego projektu ukryty, gdy nic nie wybrano; napis wychodzacy za rame (Items Produced) zawijany
        /// w kolumnie do 32 j. od prawej krawedzi okna.</summary>
        private static void BkProject(Scr624Ctx c, Widget win)
        {
            var all = c.All(win);
            float k = c.K;
            float wr = Geom624.Ok ? Geom624.PosX(win) + Geom624.SizeX(win) : 0f;
            for (int i = 0; i < all.Count; i++)
            {
                var w = all[i];
                var bw = w as BrushWidget;
                if (bw != null && Scr624Ctx.BaseName(c.GameBrush(bw)) == "TownManagement.CurrentProject.DefaultBackground" && w.ParentWidget != null)
                {
                    var par = w.ParentWidget;
                    Widget vis = null;
                    for (int j = 0; j < par.ChildCount && vis == null; j++) { var ch = par.GetChild(j); if (ch != null && Scr624Ctx.IsType(ch.GetType(), "DevelopmentItemVisualWidget")) vis = ch; }
                    if (vis == null) continue;
                    bool none = string.IsNullOrEmpty(StrProp(vis, "SpriteCode"));
                    c.PutVis(w, !none);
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
}
