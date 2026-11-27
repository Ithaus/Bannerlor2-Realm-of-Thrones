using System;
using System.Collections.Generic;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 299r2-nowe (N4, kryt-r1): OKNO WYDARZENIA ROT (ROT.Screens.EventScreen, warstwa "EventScreen", prefab ROT-Core EventXml.xml; te same okna
    /// pokazuje StoryWindow - Kronika, sceny prologu). Znacznik: ramka obrazu wydarzenia (Widget frame_9, 1052 x 636 j. - tylko EventXml; prefaby
    /// Blackwater bez zmian). Standard.Window: kamienne plyty pedzla Frame1Brush przezroczyste (wlasny klon), pod trescia arkusz B "sheet"
    /// (rama czarnego zelaza z mosiezna listwa i kutymi narozami, pergamin B 4K) wystajacy 12 j. poza okno; tekst gorny i dolny - atrament B
    /// (ciemny na pergaminie), min. 22 j.; kartusz tytulu ze smoczymi glowami (TitleHeader) bez zmian - element-bohater.
    /// Bez obrazu (HeaderImage pusty - np. okna bez ilustracji): pusta ramka obrazu schowana, okno skrocone do 640 j. na srodku ekranu (marginesy
    /// okna). Z obrazem: okno od gory ekranu, arkusz 16 j. nad dolem ekranu (byl 12 j. pod nim - bez dolnej ramy).
    /// Recenzja 299r2: w obu ukladach pas akcji 96 j. WEWNATRZ arkusza (przyciski 16 j. nad dolna rama - zasada G11), teksty gorny i dolny jeden
    /// pod drugim wg zmierzonej wysokosci (gra: jedno pole z przesunieciem -55/+95 j. - nachodzily od ok. 5 linii), grupa na srodku pola tekstu;
    /// obrazek "event-bg" korzenia Standard.Window zgaszony (wystawal 18 j. nad arkuszem po bokach kartusza tytulu).
    /// Tresc, przyciski (wyglad z warstwy globalnej), lektor i klikniecia bez zmian.
    /// 299r3 (kryt-r2 R2-23): w grze dziala prefab ROT-Content (Standard.ROTPanel, pedzel ROTPanelBrush) - ApplyEventRot ponizej; droga ROT-Core zostaje.
    /// 299r4 (kryt-r3 R3-33): kartusz tytulu ze smokami ROT (ROTDragonHeader - czarny kamien, inny material) zdjety - tytul na kartuszu B
    /// (cartouche grafiki ekranow B: mosiadz z woskowymi pieczeciami, 68 j., szerokosc z dlugosci tytulu) z ciemnym grawerem 30 j.; rama zewnetrzna B
    /// (ev_iron: czarne zelazo 12 j. z mosiezna listwa i kutymi rogami) na scianie skory; pole tekstu = zmierzona wysokosc tekstu (bylo min. 140 j.
    /// i tekst na srodku pola - ok. 140 j. pustki nad Continue), Continue 32 j. pod tekstem.
    /// </summary>
    internal static partial class Skin299New
    {
        private const string EventLayerName = "EventScreen";
        private static readonly View _event = new View("okno wydarzenia ROT");
        private static readonly string[] EvFrame = { "Frame1Brush" };
        private static readonly List<Widget> _evWalk = new List<Widget>();
        private const float EvShortH = 640f;      // okno bez obrazu
        private const float EvGap = 16f;          // przyciski od krawedzi ekranu / od okna
        private const int EvMinFont = 22;

        private static GauntletLayer EventLayer(ScreenBase top) { return FindLayer(top, EventLayerName); }

        private static void EventTick(ScreenBase top, bool styleB)
        {
            var v = _event;
            var c = v.C;
            if (c.Dead) return;
            var real = EventLayer(top);
            var layer = styleB ? real : null;
            Widget mark = null;
            if (layer != null)
            {
                if (c.HasTree && c.Mark != null && ReferenceEquals(c.Layer, layer) && c.LayerLive() && c.Alive(c.Mark)) mark = c.Mark;
                else mark = EventMark(layer) ?? EventMarkRot(layer);   // 299r3: ROT-Content (Standard.ROTPanel) nadpisuje EventXml ROT-Core
            }
            if (mark != null && B() == null) mark = null;
            Run(v, top, layer, mark, _b, ApplyEvent);
            Seen(v, real);
        }

        /// <summary>Ramka obrazu wydarzenia EventXml: Widget z obrazkiem frame_9 o rozmiarze 1052 x 636 j. null - inny prefab (Blackwater) albo brak.</summary>
        private static Widget EventMark(GauntletLayer layer)
        {
            var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
            if (root == null) return null;
            Walk(root, _evWalk, 1500);
            Widget m = null;
            for (int i = 0; i < _evWalk.Count && m == null; i++)
            {
                var w = _evWalk[i];
                if (w is BrushWidget || w.WidthSizePolicy != SizePolicy.Fixed || w.HeightSizePolicy != SizePolicy.Fixed) continue;
                if (Math.Abs(w.SuggestedWidth - 1052f) > 1f || Math.Abs(w.SuggestedHeight - 636f) > 1f) continue;
                if (string.Equals(SpriteName(w), "frame_9", StringComparison.Ordinal)) m = w;
            }
            _evWalk.Clear();
            return m;
        }

        private static void ApplyEvent(Scr624Ctx c)
        {
            if (c.Mark is BrushWidget) { ApplyEventRot(c); return; }   // 299r3: znacznik ROT-Content to pedzel ROTPanelBrush
            var pic = c.Mark;
            var content = pic != null ? pic.ParentWidget : null;                 // LogicalChildrenLocation Standard.Window (MarginTop 60)
            var frameBw = content != null ? content.ParentWidget as BrushWidget : null;   // pedzel Frame1Brush (kamien ROT)
            var win = frameBw != null ? frameBw.ParentWidget : null;              // Standard.Window: 1024 j., wysokosc ekranu
            if (win == null || !NamedAny(c.GameBrush(frameBw), EvFrame)) { c.Miss("uklad Standard.Window okna wydarzenia"); return; }

            // kamien -> arkusz B pod trescia (pierwsze dziecko pedzla okna)
            var fb = c.Own(frameBw);
            if (fb != null) Scr624Ctx.HideLayers(fb);
            c.PutSpr(win, null);                                         // "event-bg" korzenia okna (wystawal nad arkuszem)
            if (c.InsertBg(frameBw, "n299_ev_sheet", "sheet", -12f, -12f, -12f, -12f, 1f, 0) == null) c.Miss("arkusz 'sheet' grafiki ekranow B");

            // obraz wydarzenia: BrushWidget w ramce (Sprite = @HeaderImage; BrushWidget.Sprite = obrazek warstwy Default pedzla)
            BrushWidget hdr = null;
            for (int i = 0; i < pic.ChildCount && hdr == null; i++) hdr = pic.GetChild(i) as BrushWidget;
            bool hasPic = hdr != null && hdr.Sprite != null;

            // pole tekstu: drugie dziecko tresci (1052 x 636, do dolu) i jego RichTextWidgety (gorny @EventUpperText, dolny @EventLowerText)
            Widget textBox = null;
            for (int i = 0; i < content.ChildCount && textBox == null; i++)
            {
                var ch = content.GetChild(i);
                if (ch != null && !ReferenceEquals(ch, pic) && !Scr624Ctx.IsOurs(ch) && ch.ChildCount > 0 && ch.GetChild(0) is RichTextWidget) textBox = ch;
            }
            RichTextWidget upper = null, lower = null;
            if (textBox != null)
            {
                for (int i = 0; i < textBox.ChildCount; i++)
                {
                    var tw = textBox.GetChild(i) as RichTextWidget;
                    if (tw == null) continue;
                    if (upper == null) upper = tw; else if (lower == null) lower = tw;
                    var tb = c.Own(tw);
                    if (tb == null) continue;
                    int size = 0;
                    var ds = tb.DefaultStyle;
                    if (ds != null && ds.FontSize < EvMinFont) size = EvMinFont;
                    Scr624Ctx.Ink(tb, Ink624.Text, size);
                    foreach (var st in tb.Styles) { if (st == null) continue; st.TextGlowColor = Clear; st.TextOutlineAmount = 0f; }
                }
            }
            else c.Miss("pole tekstu okna wydarzenia");

            // przyciski (Standard.DialogCloseButtons: ListPanel do dolu korzenia prefabu, rodzenstwo okna)
            Widget buttons = null;
            var top = win.ParentWidget;
            for (int i = 0; top != null && i < top.ChildCount && buttons == null; i++)
            {
                var ch = top.GetChild(i);
                if (ch is ListPanel && !ReferenceEquals(ch, win) && ch.VerticalAlignment == VerticalAlignment.Bottom) buttons = ch;
            }

            // recenzja 299r2 (G11 kryt-r1): w obu ukladach pas akcji WEWNATRZ arkusza - tresc konczy sie EvBand j. nad dolna krawedzia pedzla okna
            // (= wewnetrzna krawedz ramy arkusza, ktory wystaje 12 j.), przyciski 16 j. nad rama; arkusz 16 j. nad dolem ekranu
            float H = c.ScreenHU;
            float winMT, winMB;
            if (hasPic)
            {
                c.PutVis(pic, true);                                   // obraz doszedl po pierwszym przegladzie - uklad gry z powrotem
                winMT = c.Orig(win, F624.MT);
                winMB = EvGap + EvSheetOut;
            }
            else
            {
                if (H < EvShortH + 2f * EvGap + 2f * EvSheetOut) return;   // ekran za niski - uklad gry
                winMT = winMB = (float)Math.Floor((H - EvShortH) / 2f);
                c.PutVis(pic, false);
            }
            c.Put(win, F624.MT, winMT);
            c.Put(win, F624.MB, winMB);
            c.Put(content, F624.MB, EvBand);
            if (buttons != null) c.Put(buttons, F624.MB, winMB + EvGap);
            if (textBox == null) return;

            // pole tekstu: od dolu obrazu (+16 j.) albo od gory tresci do dolu tresci; teksty jeden pod drugim z ZMIERZONA wysokoscia gornego
            // (gra: oba wysrodkowane w jednym polu z przesunieciem -55/+95 j. - przy kilku liniach nachodzily), grupa wysrodkowana w polu
            float contentTop = winMT + FrameTop + ContentTop;
            float contentBottom = H - winMB - EvBand;
            float boxTop = hasPic ? winMT + FrameTop + ContentTop + c.Orig(pic, F624.PY) + c.Orig(pic, F624.SH) + EvGap : contentTop;
            float boxH = (float)Math.Floor(contentBottom - boxTop);
            if (boxH < 120f) return;                                   // za malo miejsca - uklad gry pola tekstu
            c.Put(textBox, F624.SH, boxH);
            c.PutVA(textBox, VerticalAlignment.Bottom);
            float upH = 0f, loH = 0f;
            if (upper != null) { EvTextTop(c, upper); upH = MeasureH(c, upper); }
            if (lower != null) { EvTextTop(c, lower); loH = MeasureH(c, lower); }
            float gap = upH > 0f && loH > 0f ? EvTextGap : 0f;
            float group = upH + gap + loH;
            float y0 = group > 0f && group < boxH ? (float)Math.Floor((boxH - group) / 2f) : 0f;
            if (upper != null) c.Put(upper, F624.MT, y0);
            if (lower != null) c.Put(lower, F624.MT, y0 + upH + gap);
        }

        private const float EvSheetOut = 12f;     // arkusz wystaje poza pedzel okna
        private const float EvBand = 96f;         // pas akcji: 16 + przycisk 64 + 16
        private const float EvTextGap = 24f;      // odstep gornego i dolnego tekstu
        private const float FrameTop = 30f;       // Standard.Window: pedzel okna MarginTop 30
        private const float ContentTop = 60f;     // tresc (LogicalChildrenLocation) MarginTop 60

        /// <summary>Tekst wydarzenia od gory pola, wysokosc z tresci (bez przesuniecia gry).</summary>
        private static void EvTextTop(Scr624Ctx c, Widget w)
        {
            c.PutHP(w, SizePolicy.CoverChildren);
            c.PutVA(w, VerticalAlignment.Top);
            c.Put(w, F624.PY, 0f);
        }

        /// <summary>Wysokosc widzetu po ostatnim ukladzie w jednostkach UI (0 - jeszcze nie ulozony albo pusty tekst).</summary>
        private static float MeasureH(Scr624Ctx c, Widget w)
        {
            if (!Geom624.Ok || !w.IsVisible) return 0f;
            return (float)Math.Ceiling(Geom624.SizeY(w) * c.K);
        }

        // ------------------------------------------------------------ 299r3: prefab ROT-Content (Standard.ROTPanel)

        private static readonly string[] EvRotFrame = { "ROTPanelBrush" };
        private const float EvRotPanelW = 1300f;      // Standard.ROTPanel 1300 x 1000 j. na srodku ekranu
        private const float EvRotImgTop = 120f;       // gora bloku obrazu od gory panelu (gra 65 j. - kartusz tytulu ze smokami do 105 j. zaslanial gore obrazu)
        private const float EvRotContentTop = 90f;    // gora tresci (LogicalChildrenLocation) od gory panelu
        private const float EvRycW = 560f, EvRycH = 315f;
        private const float EvEdge = 16f;             // panel od krawedzi ekranu (gora/dol) - Continue min. 40 j. od dolu ekranu
        private const float EvBandGap = 44f;          // Continue 44 j. nad dolem panelu = 32 j. nad brzegiem arkusza, 16 j. nad rama
        private const int EvRotFont = 20;             // recenzja 299r3: krytyka 17-18 px - pismo 20 j. (wersaliki ok. 14 px, linia ok. 18 px w 1080p)
        private const float EvImgMinH = 360f;         // obraz wydarzenia najmniej 360 j. wysokosci przy dlugim tekscie

        // popr. (recenzja pkt 2): teksty okna ROT i wysokosc grupy uzyta w ostatnim przegladzie - pomiar co klatke (EvTextChanged)
        private static RichTextWidget _evUp, _evLo;
        private static float _evGroup = -1f;
        private static int _evRe;
        private const int EvReMax = 8;                  // najwyzej 8 wymuszonych przegladow na jedno okno (zabezpieczenie przed hustawka)

        /// <summary>Co klatke: wysokosc tekstow okna ROT inna niz uzyta w ostatnim przegladzie (tekst zmierzony dopiero po pierwszym ukladzie
        /// albo zmieniony) - true wymusza przeglad skorki w tej klatce. Tanie: dwa odczyty rozmiaru.</summary>
        private static bool EvTextChanged()
        {
            var c = _event.C;
            if (c.Dead || !c.HasTree || _evRe >= EvReMax || !Geom624.Ok) return false;
            var up = _evUp; var lo = _evLo;
            if (up == null && lo == null) return false;
            if ((up != null && !c.Alive(up)) || (lo != null && !c.Alive(lo))) { _evUp = null; _evLo = null; return false; }
            float upH = up != null ? MeasureH(c, up) : 0f, loH = lo != null ? MeasureH(c, lo) : 0f;
            float gap = upH > 0f && loH > 0f ? EvTextGap : 0f;
            float group = upH + gap + loH;
            if (Math.Abs(group - _evGroup) <= 0.5f) return false;
            _evRe++;
            return true;
        }

        private const string EvDragonSprite = "ROTDragonHeader";
        private const float EvTitleH = 68f;             // kartusz B (cartouche 3 wycinki, 68 j.)
        private const int EvTitleFont = 30;

        /// <summary>299r4 (R3-33): naglowek tytulu Standard.ROTPanel (Widget ROTDragonHeader 910 x 130 j., MarginTop -25, napis 35 j. z
        /// PositionYOffset 10): obrazek smokow zdjety, pod napisem kartusz B 68 j. wysrodkowany na napisie (srodek 75 j. od gory naglowka = 50 j.
        /// od gory panelu, kartusz na gornej ramie sciany), szerokosc z dlugosci tytulu (360-860 j.); napis ciemny grawer 30 j. bez poswiaty.</summary>
        private static void EvTitle(Scr624Ctx c, Widget panel)
        {
            Widget hdr = null;
            for (int i = 0; i < panel.ChildCount && hdr == null; i++)
            {
                var ch = panel.GetChild(i);
                if (ch == null || ch is BrushWidget || Scr624Ctx.IsOurs(ch)) continue;
                var os = c.OrigSprite(ch);
                if (os != null && string.Equals(os.Name, EvDragonSprite, StringComparison.Ordinal)) hdr = ch;
            }
            if (hdr == null) { c.Miss("naglowek tytulu (" + EvDragonSprite + ")"); return; }
            c.PutSpr(hdr, null);
            TextWidget tw = null;
            for (int i = 0; i < hdr.ChildCount && tw == null; i++) tw = hdr.GetChild(i) as TextWidget;
            string tx = tw != null ? (tw.Text ?? "") : "";
            float hw = c.Orig(hdr, F624.SW), hh = c.Orig(hdr, F624.SH);
            if (hw <= 0f) hw = 910f;
            if (hh <= 0f) hh = 130f;
            // 299r5 (R4-18: pieczecie zaslanialy litery 'A RAVEN ARRIVES'): szerokosc = tekst + 2 x (pieczec 70 j. + 16 j.); tekst zmierzony na
            // zdjeciu 1080p: wersaliki 30 j. = 23,3 px/znak (bylo liczone 19) - liczymy 24 j./znak; za dlugi tytul - mniejsze pismo (min. 22 j.)
            const float seal = 70f + 16f;
            int font = EvTitleFont;
            float maxW = hw - 50f;
            float textW = tx.Length * 24f * font / 30f;
            if (textW + 2f * seal > maxW && tx.Length > 0)
            {
                font = Math.Max(22, (int)Math.Floor(30f * (maxW - 2f * seal) / (tx.Length * 24f)));
                textW = tx.Length * 24f * font / 30f;
            }
            float w = Math.Max(360f, Math.Min(maxW, textW + 2f * seal));
            float side = (float)Math.Floor((hw - w) / 2f);
            float center = hh / 2f + 10f;                                            // napis gry: PositionYOffset 10
            float top = (float)Math.Round(center - EvTitleH / 2f);
            var cart = c.InsertBg(hdr, "ev_title_cart", "cartouche", side, top, side, Math.Max(0f, hh - top - EvTitleH), 1f, 0);
            if (cart == null) c.Miss("kartusz tytulu (cartouche grafiki ekranow B)");
            if (tw == null) return;
            var tb = c.Own(tw);
            if (tb == null) return;
            Scr624Ctx.Ink(tb, Ink624.Text, font);
            foreach (var st in tb.Styles) { if (st == null) continue; st.TextGlowColor = Clear; st.TextOutlineAmount = 0f; st.TextShadowOffset = 0f; }
        }

        /// <summary>Okno ROT-Content: pedzel ROTPanelBrush (kamienna plyta) w korzeniu Standard.ROTPanel.</summary>
        private static Widget EventMarkRot(GauntletLayer layer)
        {
            var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
            if (root == null) return null;
            Walk(root, _evWalk, 1500);
            Widget m = null;
            for (int i = 0; i < _evWalk.Count && m == null; i++)
            {
                var bw = _evWalk[i] as BrushWidget;
                if (bw != null && bw.GetType() == typeof(BrushWidget) && NamedAny(bw.ReadOnlyBrush, EvRotFrame) && bw.ParentWidget != null) m = bw;
            }
            _evWalk.Clear();
            return m;
        }

        /// <summary>299r3 (kryt-r2 R2-23): okno wydarzenia prefabu ROT-Content (EventXml z Standard.ROTPanel nadpisuje prefab ROT-Core - skorka r2
        /// nie znajdowala znacznika i okno zostawalo kamienne). Kamienna plyta przezroczysta; pod trescia sciana ciemnej skory B w ramie zelazo+mosiadz
        /// (conv_panel), na niej arkusz B (pergamin w ramie czarnego zelaza) 28 j. od brzegu sciany. Obraz wydarzenia w minirami zelaza B (frame_cord,
        /// kamienne ramki frame_9 zdjete); bez obrazu - rycina sepia 560 x 315 j. (ev_rycina: Zelazny Tron na wachlarzu mieczy) zamiast pustego pola
        /// 1024 x 576 j. Tekst gorny i dolny atramentem 24 j., jeden pod drugim (zmierzone wysokosci), od obrazu +16 j. Wysokosc panelu z tresci
        /// (najwyzej ekran - 2 x 16 j.), Continue 44 j. nad dolem panelu = 16 j. nad rama arkusza (min. 60 j. od dolu ekranu); blok obrazu 15 j. pod kartuszem tytulu. Kartusz tytulu ze smokami (ROTDragonHeader) - bez zmian.</summary>
        private static void ApplyEventRot(Scr624Ctx c)
        {
            var frameBw = c.Mark as BrushWidget;
            var panel = frameBw != null ? frameBw.ParentWidget : null;
            Widget content = null;
            for (int i = 0; frameBw != null && i < frameBw.ChildCount && content == null; i++)
            {
                var ch = frameBw.GetChild(i);
                if (ch != null && !Scr624Ctx.IsOurs(ch)) content = ch;
            }
            var overlay = panel != null ? panel.ParentWidget : null;
            if (panel == null || content == null || overlay == null) { c.Miss("uklad Standard.ROTPanel okna wydarzenia"); return; }

            var fb = c.Own(frameBw);
            if (fb != null) Scr624Ctx.HideLayers(fb);
            NineBg(_event, panel, "ev_wall", "conv_panel", 32f, -10f, 20f, -10f, -6f, 0);
            // 299r4 (R3-33): rama zewnetrzna B (zelazo + mosiadz, kute rogi) na scianie skory - nad sciana, pod trescia
            var wf = NineBg(_event, panel, "ev_wframe", "ev_iron", 32f, -10f, 20f, -10f, -6f, 1);
            if (wf != null && panel.GetChildIndex(wf) != 1) wf.SetSiblingIndex(1);
            EvTitle(c, panel);
            if (c.InsertBg(frameBw, "n299_ev_sheet", "sheet", 18f, 18f, 18f, 12f, 1f, 0) == null) c.Miss("arkusz 'sheet' grafiki ekranow B");

            // blok obrazu: zewnetrzny i wewnetrzny frame_9 (CoverChildren), obraz (BrushWidget 1024 x 576, marginesy 18) i ramka nakladana 1060 x 612
            Widget imgOuter = null, imgInner = null, overlayFrame = null, textBox = null;
            BrushWidget hdr = null;
            for (int i = 0; i < content.ChildCount; i++)
            {
                var ch = content.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var os = c.OrigSprite(ch);
                if (imgOuter == null && !(ch is BrushWidget) && os != null && string.Equals(os.Name, "frame_9", StringComparison.Ordinal)) imgOuter = ch;
                else if (textBox == null && ch.ChildCount > 0 && ch.GetChild(0) is RichTextWidget) textBox = ch;
            }
            for (int i = 0; imgOuter != null && i < imgOuter.ChildCount && imgInner == null; i++)
            {
                var ch = imgOuter.GetChild(i);
                if (ch != null && !Scr624Ctx.IsOurs(ch)) imgInner = ch;
            }
            for (int i = 0; imgInner != null && i < imgInner.ChildCount; i++)
            {
                var ch = imgInner.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (hdr == null && ch is BrushWidget) hdr = (BrushWidget)ch;
                else if (overlayFrame == null && !(ch is BrushWidget)) overlayFrame = ch;
            }
            if (imgOuter == null || imgInner == null || hdr == null) { c.Miss("blok obrazu okna wydarzenia (frame_9)"); return; }
            bool hasPic = hdr.Sprite != null;
            c.PutSpr(imgOuter, null);
            c.PutSpr(imgInner, null);
            c.Put(imgOuter, F624.PY, EvRotImgTop - EvRotContentTop);   // blok obrazu 15 j. pod kartuszem tytulu
            float imgW0 = hasPic ? c.Orig(hdr, F624.SW) : EvRycW, imgH0 = hasPic ? c.Orig(hdr, F624.SH) : EvRycH;
            if (imgW0 <= 0f || imgH0 <= 0f) { imgW0 = EvRycW; imgH0 = EvRycH; }

            // przyciski: ListPanel Standard.DialogCloseButtons (rodzenstwo panelu)
            Widget buttons = null;
            for (int i = 0; i < overlay.ChildCount && buttons == null; i++)
            {
                var ch = overlay.GetChild(i);
                if (ch is ListPanel && !ReferenceEquals(ch, panel)) buttons = ch;
            }
            float btnH = buttons != null ? MeasureH(c, buttons) : 0f;
            if (btnH <= 0f) btnH = 64f;
            float band = EvBandGap + btnH + 16f;

            // tekst: dwa RichTextWidget jeden pod drugim, wysokosc zmierzona
            RichTextWidget upper = null, lower = null;
            for (int i = 0; textBox != null && i < textBox.ChildCount; i++)
            {
                var tw = textBox.GetChild(i) as RichTextWidget;
                if (tw == null) continue;
                if (upper == null) upper = tw; else if (lower == null) lower = tw;
                var tb = c.Own(tw);
                if (tb == null) continue;
                Scr624Ctx.Ink(tb, Ink624.Text, EvRotFont);
                foreach (var st in tb.Styles) { if (st == null) continue; st.TextGlowColor = Clear; st.TextOutlineAmount = 0f; }
            }
            float upH = 0f, loH = 0f;
            if (upper != null) { EvTextTop(c, upper); upH = MeasureH(c, upper); }
            if (lower != null) { EvTextTop(c, lower); loH = MeasureH(c, lower); }
            float gap = upH > 0f && loH > 0f ? EvTextGap : 0f;
            float group = upH + gap + loH;
            // 299r4 (R3-33): wysokosc pola z tresci (przed pierwszym ukladem tekst niezmierzony - 140 j.); popr. (recenzja pkt 2): zapas 12 j.
            // (bylo 4 - ryzyko uciecia ostatniej linii), a EvTextChanged co klatke porownuje zmierzona wysokosc z ta tutaj i wymusza przeglad
            // w nastepnej klatce (nie po 0,5 s), az wynik jest staly
            float textH = group > 0f ? Math.Max(48f, group + 12f) : 140f;
            if (!ReferenceEquals(_evUp, upper) || !ReferenceEquals(_evLo, lower)) _evRe = 0;
            _evUp = upper; _evLo = lower; _evGroup = group;

            // recenzja 299r3 (pkt 1): najpierw tekst, potem obraz - gdy calosc nie miesci sie w ekranie, obraz zmniejszany proporcjonalnie do wolnego
            // miejsca (najmniej EvImgMinH j. wysokosci); dopiero gdy i to za malo, pole tekstu skraca sie (tekst nadal nie wchodzi na Continue - przyciski
            // stoja w pasie akcji pod polem tekstu, a pole ma swoja wysokosc)
            float H = c.ScreenHU;
            float maxH = H - 2f * EvEdge;
            if (maxH < 400f) return;                                   // ekran za niski - uklad gry
            float fixedH = EvRotImgTop + 36f + 16f + textH + 16f + band;   // wszystko poza samym obrazem
            float imgH = imgH0;
            if (fixedH + imgH > maxH) imgH = Math.Max(Math.Min(EvImgMinH, imgH0), (float)Math.Floor(maxH - fixedH));
            float imgW = (float)Math.Floor(imgW0 * imgH / imgH0);
            c.Put(hdr, F624.SW, imgW);
            c.Put(hdr, F624.SH, imgH);
            var ryc = Art() != null ? Art().Get("ev_rycina") : null;
            var rw = OwnImg(_event, hdr, "ev_ryc", ryc);
            if (rw != null && rw.IsVisible == hasPic) rw.IsVisible = !hasPic;
            if (overlayFrame != null)
            {
                c.PutSpr(overlayFrame, null);
                c.Put(overlayFrame, F624.SW, imgW + 36f);
                c.Put(overlayFrame, F624.SH, imgH + 36f);
                // recenzja 299r3 (pkt 7): rama czarnego zelaza 12 j. z mosiadzem i kutymi rogami (ev_iron, Nowe299) zamiast cienkiej frame_cord
                NineBg(_event, overlayFrame, "ev_frame", "ev_iron", 32f, 4f, 4f, 4f, 4f, 0);
            }
            float blockH = imgH + 36f;
            float textTop = EvRotImgTop + blockH + 16f;                // od gory panelu
            float panelH = (float)Math.Ceiling(textTop + textH + 16f + band);
            if (panelH > maxH) { panelH = maxH; textH = Math.Max(80f, panelH - band - 16f - textTop); }
            c.Put(panel, F624.SH, panelH);
            c.PutVA(panel, VerticalAlignment.Center);
            float bottomGap = (float)Math.Floor((H - panelH) / 2f);
            if (buttons != null) c.Put(buttons, F624.MB, bottomGap + EvBandGap);

            if (textBox == null) { c.Miss("pole tekstu okna wydarzenia"); return; }
            c.PutVA(textBox, VerticalAlignment.Top);
            c.Put(textBox, F624.MB, 0f);
            c.Put(textBox, F624.MT, textTop - EvRotContentTop);
            c.Put(textBox, F624.SH, textH);
            float y0 = group > 0f && group < textH ? (float)Math.Floor((textH - group) / 2f) : 0f;
            if (upper != null) c.Put(upper, F624.MT, y0);
            if (lower != null) c.Put(lower, F624.MT, y0 + upH + gap);
        }
    }
}
