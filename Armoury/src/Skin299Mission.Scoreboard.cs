using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>299r3-misja R2-18: tablica wynikow (Tab) i koniec bitwy (film SPScoreboard). Arkusz ciemnej skory w ramie B (16 j. od gory i dolu
    /// ekranu) pod MainContents, tabliczki stron (ally_bar/enemy_bar) z herbem strony w mosieznym medalionie, wielkie proporce konca bitwy zdjete,
    /// separatory 1 j. mosiadzu, wiersze druzyn w skorze, liczby w kosci (straty czerwien, zyski mech), ikony kolumn w sepii, wynik na kartuszu,
    /// nagrody na tabliczkach pergaminu atramentem. Gorny pasek sil (ten sam film) - PowerFrame (Hud).</summary>
    internal static partial class Skin299Mission
    {
        private static Widget _main, _header, _title;
        private static readonly HashSet<Widget> _boardSeen = new HashSet<Widget>();
        private static readonly List<Widget> _bw = new List<Widget>();
        private static readonly Dictionary<Widget, Widget> _bannerSrc = new Dictionary<Widget, Widget>();
        private static bool _bannerFail;

        private static readonly List<TextWidget> _clipped = new List<TextWidget>();

        private static void ForgetBoard()
        {
            foreach (var t in _clipped) { try { t.ClipContents = false; } catch { } }
            _clipped.Clear();
            _main = _header = _title = null;
            _boardSeen.Clear();
            _bannerSrc.Clear();
            _pcCont = _plc = null;
        }

        private static void BoardFrame(View v, bool sweep)
        {
            PowerFrame(v, sweep);
            var r = v.R;
            if (_main == null || !Under(_main, v.Mark, 6))
            {
                _main = v.Mark.FindChild("MainContents", true);
                _header = _main != null ? _main.FindChild("Header", true) : null;
                _title = null;
                var tt = _header != null ? _header.FindChild("Title", true) : null;
                if (tt != null) for (int i = 0; i < tt.ChildCount; i++) if (tt.GetChild(i) is TextWidget) { _title = tt.GetChild(i); break; }
                _boardSeen.Clear();
                if (_main == null) return;
            }
            if (!_main.IsVisible) return;
            // r3b (recenzja p. 2): cala tresc (nie tylko arkusz) 8 j. pod gornym paskiem sil z herbami (16 + 32 j.), 16 j. od dolu ekranu
            r.Put(_main, Rec.F.MT, Math.Max(16f, PowerBottom() + 8f));
            r.Put(_main, Rec.F.MB, 16f);
            // arkusz skory pod trescia (zamiast highscore_bar_9 z alfa 0,75); 9-slice 64 j. (manifest nine_u)
            var sheet = Box(r, _main, "sheet", Spr("sheet"), -1, -1, HorizontalAlignment.Left, VerticalAlignment.Top, 0, 0, 0, 0, 0);
            if (sweep)
            {
                r.Prune();
                BoardSweep(r, v.Mark);
            }
            // wynik na kartuszu (tytul gry niepusty tylko po bitwie)
            if (_header != null)
            {
                string res = _title is TextWidget ? ((TextWidget)_title).Text : null;
                bool over = !string.IsNullOrEmpty(res);
                string kind = "cart_retreat";
                for (int i = 0; i < _header.ChildCount; i++)
                {
                    var c = _header.GetChild(i);
                    if (c == null || c.Id != "TitleBackground") continue;
                    var vic = c.FindChild("Victory", true); var def = c.FindChild("Defeat", true);
                    if (vic != null && vic.IsVisible) kind = "cart_victory"; else if (def != null && def.IsVisible) kind = "cart_defeat";
                    r.Put(vic, Rec.F.Alpha, 0f); r.Put(def, Rec.F.Alpha, 0f); r.Put(c.FindChild("Retreat", true), Rec.F.Alpha, 0f);
                }
                if (over && kind == "cart_retreat")
                {
                    if (res.IndexOf("ictor", StringComparison.OrdinalIgnoreCase) >= 0) kind = "cart_victory";
                    else if (res.IndexOf("efeat", StringComparison.OrdinalIgnoreCase) >= 0) kind = "cart_defeat";
                }
                var cart = Box(r, _header, "cart", Spr(kind), 560, 72, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 67, 0, 0, 0);
                Show(cart, over);
            }
        }

        private static bool Under(Widget w, Widget anc, int max)
        {
            for (int i = 0; i < max && w != null; i++, w = w.ParentWidget) if (ReferenceEquals(w, anc)) return true;
            return false;
        }

        private static void BoardSweep(Rec r, Widget root)
        {
            Walk(root, _bw, 6000);
            var list = new List<Widget>(_bw);
            foreach (var w in list)
            {
                if (w == null) continue;
                string sn = SpriteName(w);
                if (sn == "highscore_bar_9") { r.Put(w, Rec.F.Alpha, 0f); continue; }
                if (sn != null && sn.EndsWith("bottom_divider", StringComparison.Ordinal))
                {
                    // separator 1 j. mosiadzu
                    r.PutSpr(w, White(w)); r.PutCol(w, BrassMid); r.Put(w, Rec.F.SH, 1f); r.Put(w, Rec.F.Alpha, 0.85f);
                    continue;
                }
                if (sn != null && (sn.EndsWith("ally_bar", StringComparison.Ordinal) || sn.EndsWith("enemy_bar", StringComparison.Ordinal)))
                {
                    SidePlate(r, w, sn.EndsWith("ally_bar", StringComparison.Ordinal));
                    continue;
                }
                if (Scr624Ctx.IsType(w.GetType(), "MaskedTextureWidget") && w.SuggestedHeight >= 300f)
                {
                    // wielkie proporce konca bitwy (198x462) - puste prostokaty bez godla; herb strony jest w medalionie tabliczki
                    r.Put(w, Rec.F.Alpha, 0f);
                    continue;
                }
                if (!_boardSeen.Add(w)) continue;
                var bw = w as BrushWidget;
                if (bw == null) continue;
                string bn = BrushName(w);
                if (bn == null) continue;
                if (bn == "Scoreboard.PartyHeaderButton")
                {
                    var b = r.OwnBrush(bw);
                    if (b == null) continue;
                    Scr624Ctx.LayerSprite(b, "Default", Spr("party_row"), true);
                    Scr624Ctx.StyleStates(b, "Default", Spr("party_row"), Spr("party_row_h"), Spr("party_row_h"), null, null);
                    Opaque(b);
                    continue;
                }
                if (bn == "Scoreboard.BattleRewards.ItemBackground")
                {
                    var b = r.OwnBrush(bw);
                    if (b == null) continue;
                    Scr624Ctx.LayerSprite(b, "Default", Spr("reward_parch"), true);
                    Opaque(b);
                    continue;
                }
                if (bn == "ScoreboardUnitRowBrush")
                {
                    // separator wiersza 1 j.
                    Solid(r, w, "rowsep", new Color(BrassMid.Red, BrassMid.Green, BrassMid.Blue, 0.35f), -1, 1, HorizontalAlignment.Left, VerticalAlignment.Bottom);
                    continue;
                }
                var tw = w as TextWidget;
                Color? ink = null;
                bool reward = Ancestor(w, x => BrushName(x) == "Scoreboard.BattleRewards.ItemBackground", 4) != null;
                switch (bn)
                {
                    case "ScoreboardRemainingItem": ink = Bone; break;
                    case "ScoreboardKillItem":
                    case "ScoreboardReadyToUpgradeItem": ink = Gain; break;
                    case "ScoreboardDeadItem":
                    case "ScoreboardWoundedItem":
                    case "ScoreboardRoutedItem": ink = Loss; break;
                }
                if (tw == null)
                {
                    // ikony kolumn (SortButtonWidget z pedzlem kolumny): sepia
                    if (ink != null)
                    {
                        var b = r.OwnBrush(bw);
                        if (b != null) Scr624Ctx.LayerColor(b, "Default", Sepia);
                    }
                    else if (bn == "Scoreboard.Sort.ArrowBrush")
                    {
                        var b = r.OwnBrush(bw);
                        if (b != null) Scr624Ctx.LayerColor(b, "Default", Brass);
                    }
                    continue;
                }
                {
                    var src = tw.ReadOnlyBrush;
                    var fc = src != null && src.DefaultStyle != null ? src.DefaultStyle.FontColor : Color.White;
                    Color want = ink ?? Bone;
                    if (reward) want = InkDark;
                    else if (ink == null && fc.Green > fc.Red + 0.15f && fc.Blue > fc.Red) want = BrassLight;   // gracz i jego druzyna (#8CDBB5) - jasny mosiadz
                    var b = r.OwnBrush(bw);
                    if (b == null) continue;
                    Scr624Ctx.Ink(b, want);
                    foreach (var st in b.Styles)
                    {
                        if (st == null) continue;
                        st.TextGlowRadius = 0f;
                        st.TextGlowColor = new Color(0.07f, 0.05f, 0.03f, 0.6f);
                        st.TextShadowOffset = reward ? 0f : 1f;
                    }
                    StopColorAnim(b, want);
                }
            }
        }

        /// <summary>Warstwy pedzla w pelnej alfie i kolorze (gra przyciemnia wiersze i pasy nagrod alfa 0,65-0,8).</summary>
        private static void Opaque(Brush b)
        {
            foreach (var l in b.Layers) if (l != null) { l.AlphaFactor = 1f; l.ColorFactor = 1f; }
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                foreach (var l in st.GetLayers()) if (l != null) { l.AlphaFactor = 1f; if (st.Name == "Default" || st.Name == "Opened") l.ColorFactor = 1f; }
            }
            Scr624Ctx.ZeroOffsets(b);
        }

        /// <summary>Animacja zmiany wartosci (ValueChangeAnimation) migala kolorem gry (cyjan/roz) - klatki koloru pisma na nasz kolor.</summary>
        private static void StopColorAnim(Brush b, Color c)
        {
            try
            {
                foreach (var anim in b.GetAnimations())
                {
                    if (anim == null) continue;
                    var lists = new List<BrushLayerAnimation>();
                    if (anim.StyleAnimation != null) lists.Add(anim.StyleAnimation);
                    foreach (var la in anim.GetLayerAnimations()) if (la != null) lists.Add(la);
                    foreach (var la in lists)
                        foreach (var prop in la.Collections)
                        {
                            if (prop == null || (prop.PropertyType != BrushAnimationProperty.BrushAnimationPropertyType.FontColor
                                                 && prop.PropertyType != BrushAnimationProperty.BrushAnimationPropertyType.TextGlowColor)) continue;
                            foreach (var kf in prop.KeyFrames) if (kf != null) kf.InitializeAsColor(kf.Time, c);
                        }
                }
            }
            catch (Exception e) { if (!_animLogged) { _animLogged = true; Log.Info(P + "animacja koloru liczb tablicy bez zmian (" + e.GetType().Name + ")."); } }
        }

        private static bool _animLogged;

        /// <summary>Tabliczka strony: skora w ramie (obrazek strony), nazwa strony przesunieta za medalion, herb strony w mosieznym pierscieniu.</summary>
        private static void SidePlate(Rec r, Widget bar, bool ally)
        {
            r.PutSpr(bar, Spr(ally ? "side_ally" : "side_enemy"));
            r.Put(bar, Rec.F.Alpha, 1f);
            r.Put(bar, Rec.F.ML, 0f); r.Put(bar, Rec.F.MR, 0f);
            var p = bar.ParentWidget;
            if (p == null) return;
            for (int i = 0; i < p.ChildCount; i++)
            {
                var t = p.GetChild(i) as TextWidget;
                if (t == null || t.HorizontalAlignment != HorizontalAlignment.Left || r.Orig(t, Rec.F.SW) < 200f) continue;
                // r3b (recenzja p. 3): nazwa za medalionem (4 + 52 + 2 j.), prawa krawedz jak w grze (20 + 250 = 270 j.) - kolumna "Remaining"
                // zaczyna sie ok. 280 j.; czcionka 36 -> 30, dluga nazwa przycinana do pola (ClipContents)
                float ml0 = r.Orig(t, Rec.F.ML), sw0 = r.Orig(t, Rec.F.SW);
                r.Put(t, Rec.F.ML, 58f);
                r.Put(t, Rec.F.SW, Math.Max(120f, ml0 + sw0 - 58f));
                if (!t.ClipContents) { t.ClipContents = true; _clipped.Add(t); }
                var tb = r.OwnBrush(t);
                if (tb != null) foreach (var st in tb.Styles) if (st != null && st.FontSize > 30) st.FontSize = 30;
            }
            if (!bar.IsVisible) return;
            // strona: korzen naglowka (630 j.) wyrownany do lewej = atakujacy
            var head = Ancestor(p, x => x.SuggestedWidth >= 600f && x.WidthSizePolicy == SizePolicy.Fixed, 6);
            bool attackers = head == null || head.HorizontalAlignment != HorizontalAlignment.Right;
            var med = Box(r, p, "medal", null, 52, 52, HorizontalAlignment.Left, VerticalAlignment.Center, 4, 0, 0, 0);
            // r3b: ciemne pole pod herbem (krazek z pierscienia - herb kwadratowy, rogi pola nie swieca)
            Solid(r, med, "medal_pit", Pit, 32, 32, HorizontalAlignment.Center, VerticalAlignment.Center);
            if (med == null) return;
            if (!_bannerFail && med.FindChild(OurId + "banner", false) == null) CloneBanner(r, med, attackers);
            Box(r, med, "medal_ring", Spr("medal"), -1, -1, HorizontalAlignment.Left, VerticalAlignment.Top);
        }

        /// <summary>Herb strony: kopia ImageIdentifierWidget malego herbu z paska sil (ta sama tekstura - ImageId, AdditionalArgs, TextureProviderName).</summary>
        private static void CloneBanner(Rec r, Widget med, bool attackers)
        {
            try
            {
                if (_pcCont == null) return;
                Widget src = null;
                int side = 0;
                for (int k = 0; k < _pcCont.ChildCount; k++)
                {
                    var x = _pcCont.GetChild(k);
                    if (x == null || x.ChildCount < 1 || Scr624Ctx.IsOurs(x)) continue;
                    var b = x.GetChild(0);
                    if (b == null || !Scr624Ctx.IsType(b.GetType(), "ImageIdentifierWidget")) continue;
                    bool left = x.HorizontalAlignment == HorizontalAlignment.Left;
                    if (left == attackers) { src = b; side = 1; break; }
                }
                if (src == null || side == 0) return;
                var t = src.GetType();
                var nw = Activator.CreateInstance(t, med.Context) as Widget;
                if (nw == null) return;
                nw.Id = OurId + "banner";
                nw.DoNotAcceptEvents = true;
                nw.DoNotPassEventsToChildren = true;
                // r3b (recenzja p. 4): herb 28 j. - kwadrat wpisany w wnetrze pierscienia (promien ok. 20,7 j.), rogi nie wystaja
                Lay(nw, -1, -1, HorizontalAlignment.Left, VerticalAlignment.Top, 12, 12, 12, 12);
                nw.Sprite = src.Sprite;
                foreach (var name in new[] { "TextureProviderName", "AdditionalArgs", "ImageTypeCode", "ImageId" })
                {
                    var pi = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
                    if (pi != null && pi.CanRead && pi.CanWrite) pi.SetValue(nw, pi.GetValue(src, null), null);
                }
                var pit = med.FindChild(OurId + "medal_pit", false);
                int at = pit != null ? med.GetChildIndex(pit) + 1 : 0;
                med.AddChildAtIndex(nw, Math.Min(at, med.ChildCount));   // nad ciemnym polem, pod pierscieniem
            }
            catch (Exception e)
            {
                _bannerFail = true;
                Log.Info(P + "herb strony na tabliczce niedostepny (" + e.GetType().Name + ": " + e.Message + ") - sam medalion.");
            }
        }
    }
}
