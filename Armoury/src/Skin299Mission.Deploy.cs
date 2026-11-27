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

        private static void ForgetDeploy() { _deployState.Clear(); _deployFont = null; }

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
            DeployLayout(r, root, all);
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
                        // 299r5 R4-28: szary pasek gry zostawal (stan pedzla w rendererze) - pedzel gry ukryty, nasze wypelnienie ochra w Filler
                        // (Filler przycina do wartosci suwaka - nasz obrazek rozciagniety na cale pole pokazuje dokladnie udzial)
                        HideBrush(r, bw);
                        var filler = w.ParentWidget;
                        if (filler != null) Box(r, filler, "sfill", Spr("fill_ochre"), -1, -1, HorizontalAlignment.Left, VerticalAlignment.Top, 0, 0, 3, 0, 0);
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

        // ------------------------------------------------------------ 299r5 R4-28: uklad kart szyku

        private static readonly List<Widget> _items = new List<Widget>();

        /// <summary>299r5 R4-28: karty szyku z tresci - z wojskiem: max(gora 42 j. + lista klas + 6 + rzad dowodcow 80 j., filtry + 32 j.),
        /// puste: 90 j. (numer na medalionie, napis u dolu); odstep miedzy kartami 14 j.; listy kart po bokach przesuniete tak, by medalion
        /// pierwszej karty byl co najmniej 76 j. od gory ekranu. Duzy numer pustej formacji ukryty - numer na mosieznym medalionie 32 j.
        /// w rogu karty jak w kartach z wojskiem (medalion 32 j. dla wszystkich).</summary>
        private static void DeployLayout(Rec r, Widget root, List<Widget> all)
        {
            _items.Clear();
            for (int i = 0; i < all.Count; i++) if (all[i] != null && IsItemPanel(all[i])) _items.Add(all[i]);
            for (int i = 0; i < _items.Count; i++)
            {
                var item = _items[i];
                var child = item.FindChild("FormationItemChild", false);
                var card = child != null ? child.FindChild("Card", false) : null;
                var canvas = card != null ? card.FindChild("Canvas", false) : null;
                if (canvas == null) continue;
                bool has = Num(item, "HasFormation") > 0.5;
                float ch;
                if (has)
                {
                    var cw = canvas.FindChild("ClassWeightsList", false);
                    var fl = canvas.FindChild("FiltersList", true);
                    if (cw != null) r.Put(cw, Rec.F.MT, 42f);
                    float cwh = HU(cw), flh = HU(fl);
                    if (cwh < 1f) continue;   // przed pierwszym ukladem - nic nie zmieniaj
                    ch = Math.Max(42f + cwh + 6f + 80f, 20f + flh + 12f);
                }
                else ch = 90f;
                r.Put(child, Rec.F.SH, (float)Math.Ceiling(ch + 20f));
                r.Put(child, Rec.F.MB, 14f);
                // numer pustej formacji: medalion w rogu karty (jak plakietka numeru kart z wojskiem: 55x40 j., 15 j. od prawej, na gornej krawedzi)
                TextWidget big = null;
                for (int k = 0; k < canvas.ChildCount; k++)
                {
                    var t = canvas.GetChild(k) as TextWidget;
                    if (t != null && t.HorizontalAlignment == HorizontalAlignment.Center && t.VerticalAlignment == VerticalAlignment.Center
                        && t.ReadOnlyBrush != null && t.ReadOnlyBrush.DefaultStyle != null && t.ReadOnlyBrush.DefaultStyle.FontSize >= 40) { big = t; break; }
                }
                if (big != null && _deployFont == null) _deployFont = big.ReadOnlyBrush;   // kroj gry przed ukryciem (klon z alfa 0)
                if (big != null) HideBrush(r, big);
                var med = Box(r, card, "emedal", Spr("num_medal"), 55, 40, HorizontalAlignment.Right, VerticalAlignment.Top, 0, 0, 15, 0);
                Show(med, !has && big != null);
                if (!has && big != null && _deployFont != null)
                {
                    var nt = Text(r, med, "emedal_t", _deployFont, 20, InkDark, -1, -1, HorizontalAlignment.Left, VerticalAlignment.Top, 0, 0, 0, 1,
                                  TextHorizontalAlignment.Center, false);
                    SetText(nt, big.Text);
                }
            }
            // listy kart (LeftSideFormations / RightSideFormations - wysrodkowane w pionie): gora karty (medalion) >= 76 j.
            foreach (var id in new[] { "LeftSideFormations", "RightSideFormations" })
            {
                var list = root.FindChild(id, true);
                if (list == null || list.ChildCount == 0) continue;
                float mt0 = r.Orig(list, Rec.F.MT), mt = list.MarginTop;
                float top = TopU(list) - (mt - mt0) / 2f;   // gora przy marginesie gry (wysrodkowanie: margines przesuwa o polowe)
                float want = mt0 + Math.Max(0f, 2f * (56f - top));   // medalion 20 j. pod gora listy
                if (Math.Abs(want - mt) > 1f) r.Put(list, Rec.F.MT, (float)Math.Round(want));
            }
        }

        private static Brush _deployFont;

        private static readonly Func<Widget, bool> IsItemPanel = x => Scr624Ctx.IsType(x.GetType(), "OrderOfBattleFormationItemListPanel");

        // ------------------------------------------------------------ 299r4 R3-28: panel rozkazow (film OrderBar)

        private static readonly List<Widget> _ow = new List<Widget>();
        private static readonly Dictionary<Widget, int> _orderState = new Dictionary<Widget, int>();

        private static void ForgetOrder() { _orderState.Clear(); }

        private static readonly Func<Widget, bool> IsTroopCard = x => Scr624Ctx.IsType(x.GetType(), "OrderTroopItemBrushWidget") && BrushName(x) != null
            && BrushName(x).StartsWith("Order.Card.Background", StringComparison.Ordinal);

        /// <summary>Panel rozkazow: kafle rozkazow - ciemna skora w ramie zelaza 2 j. (Order.Item.Background.Square, warstwa Default), wybrany/aktywny -
        /// mosiezna obwodka (warstwa Highlight bez przesuniecia barwy na pomarancz), ikony i podpisy w kosci #ead6a2, klawisze F1..F9 i numery
        /// formacji na mosieznej plakietce (bialy obrazek klawisza razy mosiadz - litera zostaje ciemna). Karty formacji jak karty szyku: pergamin B
        /// w ramie zelaza (z wojskiem), skora (bez wojska / wylaczona), wybrana - mosiezna poswiata, podswietlenie wyboru - mosiezna obwodka.</summary>
        private static void OrderFrame(View v, bool sweep)
        {
            if (!sweep) return;
            var r = v.R;
            var root = v.Mark;
            if (!root.IsVisible) return;
            if (_orderState.Count > 2000) { _orderState.Clear(); r.Prune(); }
            Walk(root, _ow, 4000);
            OrderLayout(r);
            for (int i = 0; i < _ow.Count; i++)
            {
                var w = _ow[i];
                if (w == null) continue;
                if (w.Sprite != null && w.Sprite.Name != null && w.Sprite.Name.EndsWith("ammo_fillbar", StringComparison.Ordinal)) { r.PutCol(w, Brass); continue; }
                // klawisze (InputKeyVisualWidget - zwykly Widget z obrazkiem klawisza): mosiezna plakietka
                if (Scr624Ctx.IsType(w.GetType(), "InputKeyVisualWidget")) { r.PutCol(w, Brass); continue; }
                string sn = SpriteName(w);
                if (sn != null && sn.EndsWith("Morale@2x", StringComparison.Ordinal))
                {
                    var cardM = Ancestor(w, IsTroopCard, 6);
                    r.PutCol(w, cardM != null && CardParch(cardM) ? SepiaDark : Sepia);
                    continue;
                }
                var bw = w as BrushWidget;
                if (bw == null) continue;
                string bn = BrushName(w);
                if (bn == null) continue;
                var card = bn.StartsWith("Order.Card.Background", StringComparison.Ordinal) ? w : Ancestor(w.ParentWidget, IsTroopCard, 6);
                bool parch = card != null && CardParch(card);
                int want = card == null ? 3 : (parch ? 1 : 2);
                int state;
                if (_orderState.TryGetValue(w, out state) && state == want && r.Mine(bw)) continue;
                bool done = true;
                switch (bn)
                {
                    case "Order.Item.Background.Square":
                    {
                        var b = r.OwnBrush(bw);
                        if (b == null) break;
                        Scr624Ctx.LayerSprite(b, "Default", Spr("order_tile"), true);
                        Scr624Ctx.LayerSprite(b, "Highlight", Spr("order_tile_sel"), true);
                        foreach (var st in b.Styles)
                        {
                            var hl = st != null ? st.GetLayer("Highlight") : null;
                            if (hl == null) continue;
                            hl.HueFactor = 0f; hl.SaturationFactor = 0f; hl.ValueFactor = 0f;   // bez pomaranczowej barwy gry
                            if (st.Name == "PartiallyActive" && hl.AlphaFactor > 0.6f) hl.AlphaFactor = 0.6f;
                        }
                        Scr624Ctx.ZeroOffsets(b);
                        break;
                    }
                    case "Order.Card.Background.Melee":
                    case "Order.Card.Background.Ranged":
                    {
                        var b = r.OwnBrush(bw);
                        if (b == null) break;
                        Scr624Ctx.LayerSprite(b, "Default", Spr(parch ? "troop_card" : "troop_card_off"), true);
                        Scr624Ctx.LayerSprite(b, "Selected", Spr(parch ? "troop_card_sel" : "troop_card_off"), true);
                        Scr624Ctx.LayerSprite(b, "Disabled", Spr("troop_card_off"), true);
                        Opaque(b);
                        break;
                    }
                    case "Order.Card.Highlight.Melee":
                    case "Order.Card.Highlight.Ranged":
                    {
                        var b = r.OwnBrush(bw);
                        if (b == null) break;
                        // r4b: obrazek w proporcjach karty (137x229 j. z Extend 3 j.) - kwadrat order_tile_sel rozciagniety dawal grubsza rame u gory i dolu
                        Scr624Ctx.LayerSprite(b, "Default", Spr("card_hl") ?? Spr("order_tile_sel"), true);
                        foreach (var st in b.Styles)
                            foreach (var l in st.GetLayers()) if (l != null) { l.ColorFactor = 1f; l.AlphaFactor = 0.9f; l.Color = Color.White; }
                        break;
                    }
                    case "Order.Transfer.Card.Background":
                    {
                        // r4b: karta okna przenoszenia wojska - ciemna skora (podpisy w kosci jak poza karta), wybrana - mosiezna obwodka
                        var b = r.OwnBrush(bw);
                        if (b == null) break;
                        Scr624Ctx.LayerSprite(b, "Default", Spr("troop_card_off"), true);
                        Scr624Ctx.LayerSprite(b, "Selected", Spr("troop_card_off_sel") ?? Spr("troop_card_off"), true);
                        Scr624Ctx.LayerSprite(b, "Disabled", Spr("troop_card_off"), true);
                        Opaque(b);
                        break;
                    }
                    case "Order.Card.Captain.Frame":
                    {
                        var b = r.OwnBrush(bw);
                        if (b != null) Scr624Ctx.LayerColor(b, "Default", FrameBrass);
                        break;
                    }
                    case "Order.Icon":
                    case "Order.Troop.Icon":
                    case "Compass.Type.Base":
                    {
                        var b = r.OwnBrush(bw);
                        if (b == null) break;
                        var c = parch ? SepiaDark : Bone;
                        foreach (var l in b.Layers) if (l != null) Scr624Ctx.LayerColor(b, l.Name, c);
                        break;
                    }
                    default:
                        done = false;
                        break;
                }
                if (done) { _orderState[w] = want; continue; }
                var tw = w as TextWidget;
                if (tw == null) continue;
                {
                    var ink = parch ? InkDark : Bone;
                    var b = r.OwnBrush(bw);
                    if (b == null) continue;
                    Scr624Ctx.Ink(b, ink);
                    foreach (var st in b.Styles)
                    {
                        if (st == null) continue;
                        st.TextGlowRadius = 0f; st.TextBlur = 0f;
                        st.TextOutlineAmount = parch ? 0f : 0.15f;
                        st.TextOutlineColor = new Color(0.05f, 0.03f, 0.02f, 1f);
                        st.TextShadowOffset = parch ? 0f : 1f;
                    }
                    _orderState[w] = want;
                }
            }
        }

        private static readonly List<Widget> _cardsTmp = new List<Widget>();

        /// <summary>299r5 R4-29: karty formacji panelu rozkazow z tresci: gora 45 j. (morale) + wiersze klas + 22 j. (pasek amunicji), z dowodca
        /// + 86 j., filtry po prawej + 45 j.; najmniej 90 j. (gra: 223 j. prawie pustej karty). Listy kart (wysrodkowane w pionie) - pierwsza karta
        /// co najmniej 76 j. od gory ekranu.</summary>
        private static void OrderLayout(Rec r)
        {
            _cardsTmp.Clear();
            for (int i = 0; i < _ow.Count; i++) { var w = _ow[i]; if (w != null && IsTroopCard(w)) _cardsTmp.Add(w); }
            for (int i = 0; i < _cardsTmp.Count; i++)
            {
                var card = _cardsTmp[i];
                var cont = card.ParentWidget;
                if (cont == null || r.Orig(cont, Rec.F.SH) < 150f) continue;   // tylko kontener karty 131x223 (uklad pionowy)
                float rows = 0f, filt = 0f; bool cap = false;
                for (int k = 0; k < card.ChildCount; k++)
                {
                    var c = card.GetChild(k);
                    if (c == null || Scr624Ctx.IsOurs(c)) continue;
                    if (c is ListPanel && c.VerticalAlignment == VerticalAlignment.Top && Math.Abs(r.Orig(c, Rec.F.MT) - 45f) < 0.5f) rows = HU(c);
                    else if (c is ListPanel && c.VerticalAlignment == VerticalAlignment.Bottom && c.HorizontalAlignment == HorizontalAlignment.Right) filt = HU(c);
                    else if (!(c is ListPanel) && c.IsVisible && Math.Abs(c.SuggestedWidth - 70f) < 0.5f && Math.Abs(c.SuggestedHeight - 52f) < 0.5f) cap = true;
                }
                float h = Math.Max(90f, Math.Max(45f + rows + (cap ? 86f : 22f), filt > 1f ? filt + 45f : 0f));
                r.Put(cont, Rec.F.SH, (float)Math.Ceiling(h));
            }
            // listy kart: pierwsza karta (margines kontenera 30 j.) od 76 j.
            for (int i = 0; i < _cardsTmp.Count; i++)
            {
                var cont = _cardsTmp[i].ParentWidget;
                var list = cont != null ? cont.ParentWidget : null;
                if (list == null || list.ChildCount == 0 || !ReferenceEquals(list.GetChild(0), cont) || list.VerticalAlignment != VerticalAlignment.Center) continue;
                float mt0 = r.Orig(list, Rec.F.MT), mt = list.MarginTop;
                float top = TopU(list) - (mt - mt0) / 2f;
                float want = mt0 + Math.Max(0f, 2f * (46f - top));
                if (Math.Abs(want - mt) > 1f) r.Put(list, Rec.F.MT, (float)Math.Round(want));
            }
        }

        /// <summary>Karta formacji z wojskiem i wybieralna - pergamin; inaczej skora.</summary>
        private static bool CardParch(Widget card)
        {
            return Num(card, "CurrentMemberCount") > 0.5 && Num(card, "IsSelectable", 1) > 0.5;
        }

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
