using System;
using System.Collections.Generic;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>299r3-misja R2-19: szyk przed bitwa (film OrderOfBattle). Karty formacji: pergamin B w ramie zelaza 3 j. (puste - ciemna skora, napis
    /// kapitalikami w kosci), wybrana - mosiezna poswiata, numer formacji na mosieznym medalionie, plakietka klasy w skorze z mosiezna obwodka,
    /// ikony na pergaminie w ciemnej sepii, suwak w korycie zelaza z ochra, znaczniki formacji na polu jako plakietki skory; panel portretow
    /// dowodcow na ciemnej skorze w ramce mosieznej (ramki portretow mosiezne zamiast bialych); pas Ready/Reset 40 j. nad dolem ekranu.
    /// Posture/Stamina i ikony zbroi chowa Hud (DeployActive).</summary>
    internal static partial class Skin299Mission
    {
        private static readonly List<Widget> _dw = new List<Widget>();
        private static readonly Dictionary<Widget, int> _deployState = new Dictionary<Widget, int>();

        private static void ForgetDeploy() { _deployState.Clear(); }

        private static readonly Color CapLeather = Color.ConvertStringToColor("#2A1B12F0");
        private static readonly Color FrameBrass = Color.ConvertStringToColor("#C9A45AFF");

        private static void DeploySweep(View v)
        {
            var r = v.R;
            var root = v.Mark;
            if (!root.IsVisible) return;
            r.Prune();
            if (_deployState.Count > 2000) _deployState.Clear();
            var ab = root.FindChild("ActionButtons", true);
            if (ab != null) r.Put(ab, Rec.F.MB, 40f);   // przyciski 16+ j. nad krawedzia (obrazek przycisku wystaje poza widzet)
            var cp = root.FindChild("CaptainsParent", true);
            if (cp != null)
            {
                r.PutSpr(cp, White(cp));
                r.PutCol(cp, CapLeather);
                r.Put(cp, Rec.F.Alpha, 1f);
                var list = cp.FindChild("CaptainsList", false);
                float W = Math.Max(WU(list), 250f), H = HU(list) + 20f;
                if (list != null && H > 21f)
                {
                    var fr = Box(r, cp, "cap_frame", null, W, H, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 0, 0, 0, 0);
                    Solid(r, fr, "cap_t", FrameBrass, -1, 2, HorizontalAlignment.Left, VerticalAlignment.Top);
                    Solid(r, fr, "cap_b", FrameBrass, -1, 2, HorizontalAlignment.Left, VerticalAlignment.Bottom);
                    Solid(r, fr, "cap_l", FrameBrass, 2, -1, HorizontalAlignment.Left, VerticalAlignment.Top);
                    Solid(r, fr, "cap_r", FrameBrass, 2, -1, HorizontalAlignment.Right, VerticalAlignment.Top);
                    Solid(r, fr, "cap_i", Iron, -1, 1, HorizontalAlignment.Left, VerticalAlignment.Top, 2, 2, 2, 0);
                }
            }
            Walk(root, _dw, 6000);
            var all = new List<Widget>(_dw);
            foreach (var w in all)
            {
                if (w == null) continue;
                // r3b (recenzja p. 8): najpierw tanie odrzucenie (zwykle widzety bez pedzla), dopiero potem szukanie karty w gore drzewa
                string sn = SpriteName(w);
                if (sn == "minimal_slider_bed_9") { r.PutSpr(w, Spr("slider_bed")); continue; }
                bool bannerIcon = sn != null && sn.EndsWith("equipment_type_banner", StringComparison.Ordinal);
                var bw = w as BrushWidget;
                string bn = null;
                if (!bannerIcon)
                {
                    if (bw == null) continue;
                    bn = BrushName(w);
                    if (bn == null) continue;
                }
                var item = Ancestor(w, IsItemPanel, 14);
                bool has = item != null && Num(item, "HasFormation") > 0.5;
                if (bannerIcon) { if (item != null) r.PutCol(w, has ? SepiaDark : Sepia); continue; }
                if (bw == null) continue;
                var drop = Ancestor(w.ParentWidget, x => BrushName(x) == "OrderOfBattle.FormationTypeSelection.Dropdown", 4);
                int state;
                // stan do porownania: pergamin/skora, nasz klon pedzla wciaz na widzecie
                int want = (has ? 1 : 2) + (drop != null ? (drop.SuggestedWidth < 80f ? 10 : 20) : 0);
                if (_deployState.TryGetValue(w, out state) && state == want && r.Mine(bw)) continue;
                bool done = true;
                switch (bn)
                {
                    case "OrderOfBattle.Formation.Canvas":
                    {
                        var b = r.OwnBrush(bw);
                        if (b == null) break;
                        if (item == null)
                        {
                            // znacznik formacji na polu - plakietka skory
                            Scr624Ctx.LayerSprite(b, "Default", Spr("pill"), true);
                            Scr624Ctx.LayerSprite(b, "Selected", Spr("pill_h"), true);
                            Scr624Ctx.LayerSprite(b, "Disabled", Spr("pill"), true);
                        }
                        else
                        {
                            Scr624Ctx.LayerSprite(b, "Default", Spr(has ? "card_parch" : "card_empty"), true);
                            Scr624Ctx.LayerSprite(b, "Selected", Spr(has ? "card_parch_sel" : "card_empty_h"), true);
                            Scr624Ctx.LayerSprite(b, "Disabled", Spr("card_empty"), true);
                            StyleLayer(b, "Hovered", "Selected", Spr(has ? "card_parch_h" : "card_empty_h"));
                            StyleLayer(b, "Pressed", "Selected", Spr(has ? "card_parch_h" : "card_empty_h"));
                        }
                        Opaque(b);
                        break;
                    }
                    case "OrderOfBattle.FormationTypeSelection.Dropdown":
                    {
                        var b = r.OwnBrush(bw);
                        if (b == null) break;
                        bool medal = w.SuggestedWidth < 80f;
                        Scr624Ctx.LayerSprite(b, "Default", Spr(medal ? "num_medal" : "pill"), true);
                        Scr624Ctx.LayerSprite(b, "Selected", Spr(medal ? "num_medal" : "pill_h"), true);
                        Scr624Ctx.LayerSprite(b, "Disabled", Spr(medal ? "num_medal" : "pill"), true);
                        Opaque(b);
                        break;
                    }
                    case "OrderOfBattle.CaptainSlot.Frame":
                    {
                        var b = r.OwnBrush(bw);
                        if (b != null) { Scr624Ctx.LayerColor(b, "Default", FrameBrass); Opaque(b); }
                        break;
                    }
                    case "OrderOfBattle.FormationClass.Slider.Fill":
                    {
                        var b = r.OwnBrush(bw);
                        if (b == null) break;
                        Scr624Ctx.LayerSprite(b, "Default", Spr("fill_ochre"), true);
                        Scr624Ctx.LayerSprite(b, "Selected", Spr("fill_ochre"), true);
                        break;
                    }
                    default:
                        done = false;
                        break;
                }
                if (done) { _deployState[w] = want; continue; }
                var tw = w as TextWidget;
                if (tw != null)
                {
                    if (item == null && Ancestor(w, x => BrushName(x) == "OrderOfBattle.Formation.Canvas", 4) == null) continue;
                    Color ink;
                    if (drop != null) ink = drop.SuggestedWidth < 80f ? InkDark : Bone;
                    else if (bn == "OrderOfBattle.NoFormation.Text") ink = Bone;
                    else if (item == null) ink = Bone;      // znacznik na polu (skora)
                    else ink = has ? InkDark : Bone;
                    var b = r.OwnBrush(bw);
                    if (b == null) continue;
                    Scr624Ctx.Ink(b, ink, bn == "OrderOfBattle.NoFormation.Text" ? 17 : 0);
                    foreach (var st in b.Styles)
                    {
                        if (st == null) continue;
                        st.TextGlowRadius = 0f; st.TextBlur = 0f; st.TextOutlineAmount = 0f;
                        st.TextShadowOffset = ink == InkDark ? 0f : 1f;
                    }
                    if (bn == "OrderOfBattle.NoFormation.Text" && tw.Text != null) r.PutText(tw, tw.Text.ToUpperInvariant());   // napis kapitalikami
                    _deployState[w] = want;
                    continue;
                }
                // ikony klas, filtrow, klodki i dodawania dowodcy w karcie: ciemna sepia na pergaminie, jasna na skorze i plakietce
                if (item != null && w.SuggestedWidth <= 80f && (bn.StartsWith("OrderOfBattle.", StringComparison.Ordinal)))
                {
                    if (bn.EndsWith(".Text", StringComparison.Ordinal) || bn == "TutorialHighlightBrush") continue;
                    var b = r.OwnBrush(bw);
                    if (b == null) continue;
                    var c = drop != null || !has ? Sepia : SepiaDark;
                    foreach (var l in b.Layers) if (l != null) Scr624Ctx.LayerColor(b, l.Name, c);
                    _deployState[w] = want;
                }
            }
        }

        private static readonly Func<Widget, bool> IsItemPanel = x => Scr624Ctx.IsType(x.GetType(), "OrderOfBattleFormationItemListPanel");

        private static void StyleLayer(Brush b, string style, string layer, Sprite s)
        {
            if (b == null || s == null) return;
            var st = b.GetStyle(style);
            var sl = st != null ? st.GetLayer(layer) : null;
            if (sl == null) return;
            sl.Sprite = s;
            sl.Color = Color.White;
        }
    }
}
