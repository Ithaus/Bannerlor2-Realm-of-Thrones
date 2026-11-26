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
                else mark = EventMark(layer);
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
    }
}
