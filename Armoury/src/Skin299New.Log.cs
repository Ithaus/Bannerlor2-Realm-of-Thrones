using System;
using System.Collections.Generic;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 299r1-nowe (3): DZIENNIK KAMPANII (GUI/Prefabs/ArmParchLog623.xml, warstwa "ArmParchLog623" - MapChatLog.Parch623.cs). Krytyka kryt-c1 N2.
    /// Panel (Id ArmLog623Panel): piec warstw ramki z kolorow (FrameColor, CordColor, #EBDDB6, LineColor, #EFE3C2) przezroczyste, pod nimi arkusz B
    /// bez narozy "sheet_plain" (rama zelazo + mosiezna listwa, pergamin B) wystajacy 10 j. poza panel. Naglowek (Id ArmLog623Head) na skorzanej belce
    /// z trzech obrazkow Nowe299 log_head_l/m/r (kute konce 16 j., mosiezne listwy, srodek ok. 1:1), tytul "Log" w kolorze kosci, ikony zwin/rozwin i zamknij (kreski #4A2E18) - mosiadz, cienka kreska
    /// pod naglowkiem schowana (belka ma wlasna). Uchwyt suwaka - mosiadz sredni. Zamkniety dziennik (Id ArmLog623Open): warstwy ramki przezroczyste,
    /// pod spodem plakietka skory z mosiezna obwodka (log_plaque_l/m/r, 32 j.), napis kosc. Linie wiadomosci min. 18 j. (kryt-c1 N2). Kolory linii wiadomosci (z gry, przyciemnione) - bez zmian.
    /// </summary>
    internal static partial class Skin299New
    {
        private const string LogLayerName = "ArmParchLog623";
        private static readonly Color LogInk = Color.ConvertStringToColor("#4A2E18FF");      // kreski ikon naglowka (prefab)
        private static readonly Color LogInkFaint = Color.ConvertStringToColor("#4A2E1860"); // kreska pod naglowkiem (prefab)
        private static readonly Color LogHandle = Color.ConvertStringToColor("#4A2E18C0");   // uchwyt suwaka (prefab)
        private static readonly List<Widget> _logWalk = new List<Widget>();

        private static GauntletLayer LogLayer(ScreenBase top) { return FindLayer(top, LogLayerName); }

        private static void LogTick(ScreenBase top, bool styleB)
        {
            var v = _log;
            var c = v.C;
            if (c.Dead) return;
            var real = LogLayer(top);
            var layer = styleB ? real : null;
            Widget mark = null;
            if (layer != null)
            {
                if (c.HasTree && c.Mark != null && ReferenceEquals(c.Layer, layer) && c.LayerLive() && c.Alive(c.Mark)) mark = c.Mark;
                else
                {
                    var root = layer.UIContext != null ? layer.UIContext.Root : null;
                    mark = FindId(root, "ArmLog623Panel");
                }
            }
            if (mark != null && B() == null) mark = null;
            Run(v, top, layer, mark, _b, ApplyLog);
            Seen(v, real);
        }

        private static Widget FindId(Widget root, string id)
        {
            Walk(root, _logWalk, 2000);
            Widget m = null;
            for (int i = 0; i < _logWalk.Count && m == null; i++) if (string.Equals(_logWalk[i].Id, id, StringComparison.Ordinal)) m = _logWalk[i];
            _logWalk.Clear();
            return m;
        }

        private static void ApplyLog(Scr624Ctx c)
        {
            var panel = c.Mark;
            if (panel == null || c.A == null) return;
            // ramka panelu: lancuch pierwszych dzieci (5 warstw koloru)
            Widget x = null;
            for (int i = 0; i < panel.ChildCount && x == null; i++) { var ch = panel.GetChild(i); if (ch != null && !Scr624Ctx.IsOurs(ch)) x = ch; }   // pierwsze dziecko gry (nasze tlo jest przed nim)
            for (int i = 0; i < 5 && x != null && !Scr624Ctx.IsOurs(x); i++)
            {
                c.PutCol(x, Clear);
                x = x.ChildCount > 0 ? x.GetChild(0) : null;
            }
            // 299r2 (kryt-r1 E3, zdjecie dziennik623-zwiniety: pusty pergamin x 1410-1920, y 0-915): arkusz NIE jako dziecko panelu - panel ma wysokosc
            // z dzieci (CoverChildren), a dziecko StretchToParent rozpychalo go do calej strony (gora z naglowkiem i wpisami nad ekranem). Arkusz jako
            // rodzenstwo pod panelem: polozenie i zmierzona wysokosc panelu kopiowane co klatke (Frame w AppTick), 10 j. zapasu z kazdej strony.
            c.RemoveBg("n299_log_sheet");
            if (c.InsertBgSibling(panel, "n299_log_sheet_s", "sheet_plain", 10f, 1f) == null) c.Miss("arkusz 'sheet_plain' grafiki ekranow B");

            var head = c.FindById(c.Root, "ArmLog623Head");
            if (head != null)
            {
                // recenzja 299r1: belka z trzech obrazkow w rozmiarze docelowym (kute konce 16 j., srodek ok. 1:1) zamiast sort_bar 32 j. rozciagnietego 12x
                c.RemoveBg("n299_log_head");
                if (OwnThree(_log, head, "log_head", "log_head", 16f, 16f, 0) == null) c.Miss("belka log_head (Nowe299)");
                LogHead(c, head);
            }
            LogFonts(c, head, open0(c));
            var handle = c.FindById(c.Root, "ArmLog623Handle");
            if (handle != null && Near(handle.Color, LogHandle)) c.PutCol(handle, BrassMid);

            var open = c.FindById(c.Root, "ArmLog623Open");
            if (open != null)
            {
                for (int i = 0; i < open.ChildCount; i++)
                {
                    var ch = open.GetChild(i);
                    if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                    if (ch is BrushWidget)
                    {
                        if (ch is TextWidget) { var tb = c.Own((BrushWidget)ch); if (tb != null) InkOnLeather(tb); }
                    }
                    else if (ch.Sprite != null && (ch.Id == null || ch.Id.Length == 0)) c.PutCol(ch, Clear);   // warstwy ramki (rozety maja Id i bez obrazka)
                }
                // plakietka 32 j. z trzech obrazkow (konce 20 j.) zamiast btn_parch 52 j. scisnietego do 32
                c.RemoveBg("n299_log_open");
                if (OwnThree(_log, open, "log_open", "log_plaque", 20f, 20f, 0) == null) c.Miss("plakietka log_plaque (Nowe299)");
            }
        }

        private static Widget open0(Scr624Ctx c) { return c.FindById(c.Root, "ArmLog623Open"); }

        /// <summary>kryt-c1 N2: tekst dziennika min. 15 px na zdjeciu 1080p - linie wiadomosci (prefab 16 j.) i pusty napis listy do 18 j.
        /// (kolory linii z gry bez zmian). Naglowek i plakietka maja wlasne rozmiary.</summary>
        private static void LogFonts(Scr624Ctx c, Widget head, Widget open)
        {
            Walk(c.Mark, _logWalk, 2000);
            for (int i = 1; i < _logWalk.Count; i++)
            {
                var w = _logWalk[i] as BrushWidget;
                if (w == null || !(w is TextWidget || w is RichTextWidget) || Under(w, head) || Under(w, open)) continue;
                var cur = w.ReadOnlyBrush;
                if (cur == null || cur.FontSize >= 18) continue;
                var tb = c.Own(w);
                if (tb == null) continue;
                foreach (var st in tb.Styles) if (st != null && st.FontSize < 18) st.FontSize = 18;
            }
            _logWalk.Clear();
        }

        private static bool Under(Widget w, Widget anc)
        {
            if (anc == null) return false;
            for (var x = w; x != null; x = x.ParentWidget) if (ReferenceEquals(x, anc)) return true;
            return false;
        }

        // 299r5 (kryt-r4 R4-23): przyciski zwin/rozwin i zamknij - mosiezne groty 20 j. (log_btn_*) na plakietce B zamiast ciemnych kwadratow
        private static ButtonWidget _logBtnT, _logBtnX;
        private static Widget _logPlus, _logGrotT, _logGrotX;

        /// <summary>299r5 (R4-23): kwadraty przyciskow naglowka przezroczyste (kolor z zapisem), "x" schowany, w kazdym przycisku nasz grot 20 x 20 j.;
        /// za para przyciskow plakietka skory B (log_plaque, 3 czesci). Stan (zwiniety/rozwiniety, najechanie, wcisniecie) - LogFrame co klatke.
        /// Bez obrazkow log_btn_* (stara grafika) - przyciski jak w r4.</summary>
        private static void LogButtons(Scr624Ctx c, Widget head)
        {
            var a = Art();
            if (a == null || a.Get("log_btn_x_normal") == null || a.Get("log_btn_min_normal") == null || a.Get("log_btn_max_normal") == null) return;
            ListPanel lp = null;
            for (int i = 0; i < head.ChildCount && lp == null; i++) { var ch = head.GetChild(i) as ListPanel; if (ch != null && !Scr624Ctx.IsOurs(ch)) lp = ch; }
            if (lp == null) { c.Miss("przyciski dziennika (ListPanel naglowka)"); return; }
            ButtonWidget bt = null, bx = null;
            for (int i = 0; i < lp.ChildCount; i++)
            {
                var b = lp.GetChild(i) as ButtonWidget;
                if (b == null) continue;
                bool hasText = false;
                for (int k = 0; k < b.ChildCount; k++) if (b.GetChild(k) is TextWidget) hasText = true;
                if (hasText) bx = b; else bt = b;
            }
            if (bt == null || bx == null) { c.Miss("przyciski zwin/zamknij dziennika"); return; }
            Widget plus = null;
            foreach (var b in new[] { bt, bx })
                for (int k = 0; k < b.ChildCount; k++)
                {
                    var ch = b.GetChild(k);
                    if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                    if (ch is TextWidget) { c.PutVis(ch, false); continue; }
                    if (ch.Sprite != null) c.PutCol(ch, Clear);
                    if (ReferenceEquals(b, bt) && ch.WidthSizePolicy == SizePolicy.Fixed && Math.Abs(ch.SuggestedHeight - 12f) < 0.5f && Math.Abs(ch.SuggestedWidth - 2f) < 0.5f) plus = ch;
                }
            _logBtnT = bt; _logBtnX = bx; _logPlus = plus;
            _logGrotT = OwnImg(_log, bt, "log_grot_t", a.Get("log_btn_min_normal"), 2f, 2f, 2f, 2f, bt.ChildCount);
            _logGrotX = OwnImg(_log, bx, "log_grot_x", a.Get("log_btn_x_normal"), 2f, 2f, 2f, 2f, bx.ChildCount);
            // plakietka B za para przyciskow (24 + 6 + 24 j. + 8 j. z kazdej strony), na prawym koncu belki
            var pl = OwnThree(_log, head, "log_btn_plaque", "log_plaque", 20f, 20f, 1);
            if (pl != null)
            {
                if (pl.WidthSizePolicy != SizePolicy.Fixed) pl.WidthSizePolicy = SizePolicy.Fixed;
                if (pl.HeightSizePolicy != SizePolicy.Fixed) pl.HeightSizePolicy = SizePolicy.Fixed;
                if (pl.SuggestedWidth != 70f) pl.SuggestedWidth = 70f;
                if (pl.SuggestedHeight != 30f) pl.SuggestedHeight = 30f;
                if (pl.HorizontalAlignment != HorizontalAlignment.Right) pl.HorizontalAlignment = HorizontalAlignment.Right;
                if (pl.VerticalAlignment != VerticalAlignment.Center) pl.VerticalAlignment = VerticalAlignment.Center;
                if (pl.MarginRight != 0f) pl.MarginRight = 0f;
            }
            LogFrame();
        }

        /// <summary>Co klatke: grot rozwin (w gore) przy zwinietym dzienniku, zwin (w dol) przy rozwinietym; najechanie/wcisniecie - jasniejszy/ciemniejszy mosiadz.</summary>
        private static void LogFrame()
        {
            var c = _log.C;
            if (c.Dead || !c.HasTree) return;
            try
            {
                var a = Art();
                if (a == null) return;
                LogGrot(a, _logGrotT, _logBtnT, _logPlus != null && _logPlus.IsVisible ? 1 : 0);
                LogGrot(a, _logGrotX, _logBtnX, 2);
            }
            catch (Exception e) { c.Stumble("LogFrame", e); }
        }

        // 299r5 (recenzja): 9 gotowych nazw duszkow grotow [rodzaj min/max/x][stan normal/hover/pressed] - bez skladania napisow co klatke
        private static readonly string[,] LogGrotNames =
        {
            { "log_btn_min_normal", "log_btn_min_hover", "log_btn_min_pressed" },
            { "log_btn_max_normal", "log_btn_max_hover", "log_btn_max_pressed" },
            { "log_btn_x_normal", "log_btn_x_hover", "log_btn_x_pressed" },
        };

        private static void LogGrot(Skin299NewAssets a, Widget g, ButtonWidget b, int kind)
        {
            if (g == null || b == null || g.ParentWidget != b) return;
            int st = b.IsPressed ? 2 : b.IsHovered ? 1 : 0;
            var s = a.Get(LogGrotNames[kind, st]) ?? a.Get(LogGrotNames[kind, 0]);
            if (s != null && !ReferenceEquals(g.Sprite, s)) g.Sprite = s;
        }

        private static void LogHead(Scr624Ctx c, Widget head)
        {
            LogButtons(c, head);
            Walk(head, _logWalk, 200);
            for (int i = 1; i < _logWalk.Count; i++)
            {
                var w = _logWalk[i];
                if (w is TextWidget)
                {
                    var tb = c.Own((BrushWidget)w);
                    if (tb != null) InkOnLeather(tb);
                }
                else if (!(w is BrushWidget))
                {
                    if (Scr624Ctx.IsOurs(w)) continue;
                    if (Near(w.Color, LogInk)) c.PutCol(w, Brass);
                    else if (Near(w.Color, LogInkFaint) && ReferenceEquals(w.ParentWidget, head)) c.PutVis(w, false);
                }
            }
            _logWalk.Clear();
        }
    }
}
