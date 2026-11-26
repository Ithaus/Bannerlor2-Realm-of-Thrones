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
    /// okna), tekst na srodku tresci, przyciski 16 j. pod oknem. Z obrazem: uklad gry, przyciski 16 j. nad dolna krawedzia ekranu (byly na krawedzi).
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
        private const float EvButtonH = 64f;      // wysokosc przyciskow Standard.DialogCloseButtons (pedzel ROT) - do odstepu pod krotkim oknem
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
            if (c.InsertBg(frameBw, "n299_ev_sheet", "sheet", -12f, -12f, -12f, -12f, 1f, 0) == null) c.Miss("arkusz 'sheet' grafiki ekranow B");

            // obraz wydarzenia: BrushWidget w ramce (Sprite = @HeaderImage; BrushWidget.Sprite = obrazek warstwy Default pedzla)
            BrushWidget hdr = null;
            for (int i = 0; i < pic.ChildCount && hdr == null; i++) hdr = pic.GetChild(i) as BrushWidget;
            bool hasPic = hdr != null && hdr.Sprite != null;

            // pole tekstu: drugie dziecko tresci (1052 x 636, do dolu) i jego RichTextWidgety
            Widget textBox = null;
            for (int i = 0; i < content.ChildCount && textBox == null; i++)
            {
                var ch = content.GetChild(i);
                if (ch != null && !ReferenceEquals(ch, pic) && !Scr624Ctx.IsOurs(ch) && ch.ChildCount > 0 && ch.GetChild(0) is RichTextWidget) textBox = ch;
            }
            if (textBox != null)
            {
                for (int i = 0; i < textBox.ChildCount; i++)
                {
                    var tw = textBox.GetChild(i) as RichTextWidget;
                    if (tw == null) continue;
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

            if (hasPic)
            {
                c.PutVis(pic, true);                                   // obraz doszedl po pierwszym przegladzie - uklad gry z powrotem
                c.Put(win, F624.MT, c.Orig(win, F624.MT));
                c.Put(win, F624.MB, c.Orig(win, F624.MB));
                if (buttons != null) c.Put(buttons, F624.MB, EvGap);
                return;
            }
            // bez obrazu: ramka schowana, okno krotsze na srodku, tekst na srodku tresci, przyciski tuz pod oknem
            float H = c.ScreenHU;
            if (H < EvShortH + 2f * (EvButtonH + 2f * EvGap)) return;   // ekran za niski - uklad gry
            float m = (float)Math.Floor((H - EvShortH) / 2f);
            c.PutVis(pic, false);
            c.Put(win, F624.MT, m);
            c.Put(win, F624.MB, m);
            if (textBox != null) c.PutVA(textBox, VerticalAlignment.Center);
            if (buttons != null) c.Put(buttons, F624.MB, Math.Max(EvGap, m - EvGap - EvButtonH));
        }
    }
}
