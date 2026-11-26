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
    /// "sort_bar" (mosiezne listwy u gory i u dolu), tytul "Log" w kolorze kosci, ikony zwin/rozwin i zamknij (kreski #4A2E18) - mosiadz, cienka kreska
    /// pod naglowkiem schowana (belka ma wlasna). Uchwyt suwaka - mosiadz sredni. Zamkniety dziennik (Id ArmLog623Open): warstwy ramki przezroczyste,
    /// pod spodem plakietka skory z mosiezna obwodka "btn_parch_normal", napis kosc. Kolory linii wiadomosci (z gry, przyciemnione) - bez zmian.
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
            if (c.InsertBg(panel, "n299_log_sheet", "sheet_plain", -10f, -10f, -10f, -10f, 1f, 0) == null) c.Miss("arkusz 'sheet_plain' grafiki ekranow B");

            var head = c.FindById(c.Root, "ArmLog623Head");
            if (head != null)
            {
                c.InsertBg(head, "n299_log_head", "sort_bar", 0f, 0f, 0f, 0f, 1f, 0);
                LogHead(c, head);
            }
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
                c.InsertBg(open, "n299_log_open", "btn_parch_normal", 0f, 0f, 0f, 0f, 1f, 0);
            }
        }

        private static void LogHead(Scr624Ctx c, Widget head)
        {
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
                    if (Near(w.Color, LogInk)) c.PutCol(w, Brass);
                    else if (Near(w.Color, LogInkFaint) && ReferenceEquals(w.ParentWidget, head)) c.PutVis(w, false);
                }
            }
            _logWalk.Clear();
        }
    }
}
