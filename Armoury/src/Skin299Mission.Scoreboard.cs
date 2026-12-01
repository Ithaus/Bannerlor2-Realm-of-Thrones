using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;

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
            _qbState = 0; _qbGame = false;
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
            // 299r5 R4-30: uklad arkusza z tresci co przeglad (0,2 s) i przy pierwszej klatce (marginesy gry jeszcze nie zmienione)
            if (sweep || _main.MarginBottom != 32f && _main.MarginBottom == r.Orig(_main, Rec.F.MB)) BoardLayout(r, v.Mark);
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
                    HideBrush(r, c); HideBrush(r, vic); HideBrush(r, def); HideBrush(r, c.FindChild("Retreat", true));   // 299r5: BrushWidget - alfa pedzla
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

        /// <summary>299r5 R4-30: arkusz z tresci - naglowek 211 j. + tresc przewijana (InnerPanel) + 10 + pas przyciskow 110 j., najwyzej 85%
        /// wysokosci ekranu, wysrodkowany, co najmniej 32 j. od gory (i 8 j. pod paskiem sil z herbami) i 32 j. od dolu. Lista nagrod z tresci
        /// (gra: 465 j. stale po otwarciu), pas przyciskow (Retreat/Done) i plakietka klawisza na dole arkusza.</summary>
        private static void BoardLayout(Rec r, Widget root)
        {
            var page = _main.ParentWidget;
            float ph = HU(page);
            if (ph < 200f) { r.Put(_main, Rec.F.MT, Math.Max(32f, PowerBottom() + 8f)); r.Put(_main, Rec.F.MB, 32f); return; }
            // lista nagrod: wiersze 43 j. + 12 j.
            var rewards = _main.FindChild("BattleRewards", true);
            var rl = rewards != null ? rewards.FindChild("ListPanel", false) : null;
            if (rl != null)
            {
                r.PutVisDef(rl);   // r5b: bez animacji gry 0 -> 465 j. / 0 -> 30 j. (0,6 s) walczacej z naszym ukladem
                int n = 0;
                for (int i = 0; i < rl.ChildCount; i++) { var c = rl.GetChild(i); if (c != null && c.IsVisible) { n++; r.Put(c, Rec.F.MB, 12f); } }
                if (rl.SuggestedHeight > 1f || n > 0) r.Put(rl, Rec.F.SH, n * 55f);
                r.Put(rl, Rec.F.MT, n > 0 ? 16f : 0f);
                r.Put(rl, Rec.F.MB, n > 0 ? 8f : 0f);
            }
            var inner = _main.FindChild("InnerPanel", true);
            float content = 211f + HU(inner) + 10f + 110f + 16f;
            float top0 = Math.Max(32f, PowerBottom() + 8f);
            float maxH = Math.Min(ph * 0.85f, ph - top0 - 32f);
            float h = Math.Max(420f, Math.Min(content, maxH));
            float mt = Math.Max(top0, (ph - h) / 2f);
            float mb = Math.Max(32f, ph - h - mt);
            r.Put(_main, Rec.F.MT, (float)Math.Round(mt));
            r.Put(_main, Rec.F.MB, (float)Math.Round(mb));
            // przyciski (ControlButtonsPanel 107 j., poza MainContents) i klawisze - w pasie dolnym arkusza
            var cbp = root.FindChild("ControlButtonsPanel", true);
            if (cbp != null) r.Put(cbp, Rec.F.MB, (float)Math.Round(mb + 4f));
            var ikp = root.FindChild("InputKeysPanel", true);
            if (ikp != null) r.Put(ikp, Rec.F.MB, (float)Math.Round(mb + 16f));
            RetreatButton(r, root);
            KeyPlate(r);
        }

        /// <summary>299r5 R4-30: Retreat w trakcie bitwy - przycisk niszczacy B (pedzel Arm299.Button.Destructive paczki glob-material,
        /// bez niego - wlasny obrazek btn_retreat), Done po bitwie - jak dotad (przycisk gry w stylu globalnym). Napis w kosci.</summary>
        private static void RetreatButton(Rec r, Widget root)
        {
            var qb = root.FindChild("QuitButton", true) as BrushWidget;
            if (qb == null) return;
            bool over = _title is TextWidget && !string.IsNullOrEmpty(((TextWidget)_title).Text);
            int want = over ? 2 : 1;
            if (_qbState == want && (_qbGame || r.Mine(qb))) return;
            Sprite n = null, hv = null, pr = null;
            try
            {
                var bf = TaleWorlds.Engine.GauntletUI.UIResourceManager.BrushFactory;
                string bn = over ? "Arm299.Button.Primary" : "Arm299.Button.Destructive";
                var d = bf != null ? bf.GetBrush(bn) : null;
                if (d != null && d.Name == bn)
                {
                    n = d.DefaultLayer != null ? d.DefaultLayer.Sprite : null;
                    var sh = d.GetStyle("Hovered"); var sp = d.GetStyle("Pressed");
                    hv = sh != null && sh.DefaultLayer != null ? sh.DefaultLayer.Sprite : null;
                    pr = sp != null && sp.DefaultLayer != null ? sp.DefaultLayer.Sprite : null;
                }
            }
            catch { n = null; }
            if (n == null && !over) { n = Spr("btn_retreat"); hv = Spr("btn_retreat_h"); pr = n; }
            if (n == null)
            {
                // r5b (recenzja p. 2): Done bez pedzla B (warstwa globalna wylaczona) - pedzel gry z powrotem (wczesniej zostawal czerwony
                // obrazek Retreat z trakcji bitwy); przycisk w wygladzie gry / warstwy globalnej
                r.RestoreBrush(qb);
                _qbState = want; _qbGame = true;
                return;
            }
            var b = r.OwnBrush(qb);
            if (b == null || b.Layers == null) return;
            string layer = null;
            foreach (var l in b.Layers) if (l != null) { layer = l.Name; break; }
            if (layer == null) return;
            _qbGame = false;
            Scr624Ctx.StyleStates(b, layer, n, hv ?? n, pr ?? n, hv ?? n, null);
            Opaque(b);
            for (int i = 0; i < qb.ChildCount; i++)
            {
                var t = qb.GetChild(i) as TextWidget;
                if (t == null) continue;
                var tb = r.OwnBrush(t);
                if (tb == null) continue;
                Scr624Ctx.Ink(tb, Bone);
                foreach (var st in tb.Styles) if (st != null) { st.TextAlphaFactor = 1f; st.TextGlowRadius = 0f; st.TextShadowOffset = 1f; }
            }
            _qbState = want;
        }

        private static int _qbState;
        private static bool _qbGame;

        /// <summary>299r5 R4-30: podpowiedz klawisza 'Show Cursor': plakietka skory w mosieznej obwodce 32 j. (r5b: key_pill 9-slice - konce
        /// osmiokata nie rozciagane przy dowolnej szerokosci napisu), ikona klawisza 22 j. w kosci,
        /// napis 20 j. szeryfowym krojem B (Galahad) w kosci - na srodku pasa przyciskow arkusza.</summary>
        private static void KeyPlate(Rec r)
        {
            var sm = _main.FindChild("ShowMouseIconWidget", false);
            if (sm == null) return;
            ListPanel list = null;
            for (int i = 0; i < sm.ChildCount; i++) { list = sm.GetChild(i) as ListPanel; if (list != null) break; }
            if (list == null) return;
            r.Put(sm, Rec.F.MB, 37f);
            for (int i = 0; i < list.ChildCount; i++)
            {
                var c = list.GetChild(i);
                if (c == null) continue;
                var t = c as TextWidget;
                if (t == null)
                {
                    r.Put(c, Rec.F.SW, 22f); r.Put(c, Rec.F.SH, 22f); r.Put(c, Rec.F.ML, 10f);
                    r.PutCol(c, Bone);
                    continue;
                }
                if (r.Mine(t)) continue;
                var tb = r.OwnBrush(t);
                if (tb == null) continue;
                TaleWorlds.TwoDimension.Font serif = null;
                try { serif = TaleWorlds.Engine.GauntletUI.UIResourceManager.FontFactory.GetFont("Galahad"); } catch { }
                foreach (var st in tb.Styles)
                {
                    if (st == null) continue;
                    if (serif != null) st.Font = serif;
                    st.FontSize = 20; st.FontColor = Bone; st.TextAlphaFactor = 1f;
                    st.TextGlowRadius = 0f; st.TextOutlineAmount = 0f; st.TextShadowOffset = 1f;
                }
                r.Put(t, Rec.F.ML, 6f); r.Put(t, Rec.F.MR, 12f);
            }
            float w = WU(list), h = 32f;
            var plate = Box(r, sm, "key_plate", Spr("key_pill") ?? Spr("pill"), Math.Max(60f, w + 8f), h, HorizontalAlignment.Left, VerticalAlignment.Center, 0, 0, 0, 0, 0);
            Show(plate, w > 1f);
        }

        /// <summary>299r5 R4-30: tarcza strony przy kartuszu - herb z BannerCode strony (ImageId/AdditionalArgs/TextureProviderName tarczy gry,
        /// czyli BannerVisual strony) w ImageIdentifierWidget, na ciemnym polu w mosieznym pierscieniu 72 j.; tarcza gry ukryta.</summary>
        private static void ShieldMedal(Rec r, Widget shield)
        {
            r.PutVis(shield, false);
            var p = shield.ParentWidget;
            bool left = shield.HorizontalAlignment == HorizontalAlignment.Left;
            var med = Box(r, p, left ? "shield_l" : "shield_r", null, 72, 72, left ? HorizontalAlignment.Left : HorizontalAlignment.Right, VerticalAlignment.Top, 6, 24, 6, 0);
            if (med == null) return;
            Solid(r, med, "shield_pit", Pit, 44, 44, HorizontalAlignment.Center, VerticalAlignment.Center);
            var ban = med.FindChild(OurId + "shield_ban", false);
            if (ban == null && !_bannerFail)
            {
                try
                {
                    Type it = null;
                    foreach (var tn in new[] { "TaleWorlds.GauntletUI.ExtraWidgets.ImageIdentifierWidget", "TaleWorlds.MountAndBlade.GauntletUI.Widgets.ImageIdentifierWidget" })
                    { it = HarmonyLib.AccessTools.TypeByName(tn); if (it != null) break; }
                    if (it == null) { var src0 = SmallBannerSrc(); it = src0 != null ? src0.GetType() : null; }
                    if (it != null)
                    {
                        ban = Activator.CreateInstance(it, med.Context) as Widget;
                        if (ban != null)
                        {
                            ban.Id = OurId + "shield_ban"; ban.DoNotAcceptEvents = true; ban.DoNotPassEventsToChildren = true;
                            Lay(ban, 40, 40, HorizontalAlignment.Center, VerticalAlignment.Center, 0, 0, 0, 0);
                            var pit = med.FindChild(OurId + "shield_pit", false);
                            med.AddChildAtIndex(ban, pit != null ? med.GetChildIndex(pit) + 1 : 0);
                            r.Own(ban);
                        }
                    }
                }
                catch (Exception e) { _bannerFail = true; Log.Info(P + "herb na tarczy stron niedostepny (" + e.GetType().Name + ") - sam medalion."); }
            }
            if (ban != null) CopyBannerProps(shield, ban);
            Box(r, med, "shield_ring", Spr("medal"), -1, -1, HorizontalAlignment.Left, VerticalAlignment.Top);
        }

        private static Widget SmallBannerSrc()
        {
            if (_pcCont == null) return null;
            for (int k = 0; k < _pcCont.ChildCount; k++)
            {
                var x = _pcCont.GetChild(k);
                var b = x != null && x.ChildCount > 0 ? x.GetChild(0) : null;
                if (b != null && Scr624Ctx.IsType(b.GetType(), "ImageIdentifierWidget")) return b;
            }
            return null;
        }

        private static readonly string[] _banProps = { "TextureProviderName", "AdditionalArgs", "ImageId" };

        /// <summary>Wlasciwosci tekstury herbu z widzetu gry (ImageId na koncu - zmiana ImageId laduje teksture); tylko zmienione.</summary>
        private static void CopyBannerProps(Widget src, Widget dst)
        {
            var ts = src.GetType(); var td = dst.GetType();
            foreach (var name in _banProps)
            {
                var ps = ts.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
                var pd = td.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
                if (ps == null || pd == null || !ps.CanRead || !pd.CanWrite || !pd.CanRead) continue;
                var v = ps.GetValue(src, null);
                if (!Equals(pd.GetValue(dst, null), v)) pd.SetValue(dst, v, null);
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
                if (Scr624Ctx.IsType(w.GetType(), "MaskedTextureWidget") && r.Orig(w, Rec.F.SH) >= 300f)
                {
                    // wielkie proporce konca bitwy (198x462): 299r5 R4-30 - MaskedTextureWidget rysuje z pedzla (AlfaFactor bez skutku, stad byly
                    // widoczne); ukryte, a ich pas (FlagsSuccess/Defeat/Retreat, 462 j.) zwiniety - srodek arkusza z tresci; herb strony w medalionach
                    r.PutVis(w, false);
                    var fp = w.ParentWidget;
                    if (fp != null && fp.Id != null && fp.Id.StartsWith("Flags", StringComparison.Ordinal)) { r.PutVisDef(fp); r.Put(fp, Rec.F.SH, 0f); }
                    continue;
                }
                if (Scr624Ctx.IsType(w.GetType(), "MaskedTextureWidget") && Math.Abs(r.Orig(w, Rec.F.SH) - 125f) < 1f && w.ParentWidget != null && w.ParentWidget.Id == "Shields")
                {
                    // tarcze stron obok kartusza: herb z BannerCode strony (ta sama tekstura co tarcza gry) w mosieznym medalionie 72 j.
                    ShieldMedal(r, w);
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
                    Scr624Ctx.LayerSprite(b, "Default", Spr("reward_cart") ?? Spr("reward_parch"), true);   // 299r5 R4-30: kartusz B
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
                // Jeff 01.12 "zostaw stare kolory": liczby zyskow i strat (zabici, awans, polegli, ranni, zbiegli) zostaja w kolorach gry
                if (!reward && (bn == "ScoreboardKillItem" || bn == "ScoreboardReadyToUpgradeItem" || bn == "ScoreboardDeadItem"
                    || bn == "ScoreboardWoundedItem" || bn == "ScoreboardRoutedItem")) continue;
                {
                    var src = tw.ReadOnlyBrush;
                    var fc = src != null && src.DefaultStyle != null ? src.DefaultStyle.FontColor : Color.White;
                    Color want = ink ?? Bone;
                    if (reward) want = Spr("reward_cart") != null ? Bone : InkDark;
                    else if (ink == null && fc.Green > fc.Red + 0.15f && fc.Blue > fc.Red) want = BrassLight;   // gracz i jego druzyna (#8CDBB5) - jasny mosiadz
                    var b = r.OwnBrush(bw);
                    if (b == null) continue;
                    Scr624Ctx.Ink(b, want);
                    foreach (var st in b.Styles)
                    {
                        if (st == null) continue;
                        st.TextGlowRadius = 0f;
                        st.TextGlowColor = new Color(0.07f, 0.05f, 0.03f, 0.6f);
                        st.TextShadowOffset = reward && want == InkDark ? 0f : 1f;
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
