using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>299r3-misja R2-17: HUD misji - Posture/Stamina i paski wroga RBM (film CombatUI), ikony zbroi RBM (film PlayerArmorStatus),
    /// lista zabitych (SingleplayerKillfeed), gorny pasek sil (PowerLevelComparer w filmie SPScoreboard - Skin299Mission.Scoreboard.cs wola PowerFrame).
    /// Paski gry zostaja w drzewie (przezroczyste) - nasze lustra czytaja ich wartosci i widocznosc (wiazania RBM bez zmian).</summary>
    internal static partial class Skin299Mission
    {
        private static Widget _pP, _pS, _eH, _eP, _eS;
        private static Brush _hudFont;

        private static void ForgetHud()
        {
            _pP = _pS = _eH = _eP = _eS = null;
            _hudFont = null;
            _armorLast.Clear();
            _armorValAt = -1f; _armorValOk = false;
            _feedSeen.Clear();
            _feedRoot = null;
        }

        private static void HudFrame(View v, bool sweep, bool deploying)
        {
            var r = v.R;
            var m = v.Mark;
            if (sweep || _pP == null)
            {
                r.Prune();
                for (int i = 0; i < m.ChildCount; i++)
                {
                    var c = m.GetChild(i);
                    if (c == null || Scr624Ctx.IsOurs(c)) continue;
                    string sn = SpriteName(c);
                    if (sn != null && sn.StartsWith("HintBG", StringComparison.Ordinal)) { r.Put(c, Rec.F.Alpha, 0f); continue; }
                    string bn = BrushName(c);
                    if (Scr624Ctx.IsType(c.GetType(), "FillBar"))
                    {
                        if (bn == "PlayerPostureBarBrush") _pP = c;
                        else if (bn == "EnemyHealthBarBrush") _eH = c;
                        else if (bn == "EnemyPostureBarBrush") _eP = c;
                        else if (bn == "PlayerStaminaBarBrush") { if (c.VerticalAlignment == VerticalAlignment.Bottom) _pS = c; else _eS = c; }
                        HideBrush(r, c);   // 299r5 R4-24: FillBar rysuje z alfy pedzla, nie z AlphaFactor - stad jaskrawy pasek pod plyta B
                        continue;
                    }
                    var t = c as TextWidget;
                    if (t != null)
                    {
                        if (_hudFont == null) _hudFont = t.ReadOnlyBrush ?? t.Brush;
                        if (c.VerticalAlignment == VerticalAlignment.Bottom) HideBrush(r, c);   // napisy i liczby gracza - nasze w plycie (299r5: alfa pedzla)
                    }
                }
            }
            if (_hudFont == null) return;
            bool pp = _pP != null && _pP.IsVisible, ps = _pS != null && _pS.IsVisible;
            bool show = !deploying && (pp || ps);
            // plyta grupy 16 j. od dolu, po lewej od pasa ikon zbroi (16 + 38 + 6 j. od prawej krawedzi)
            var plate = Box(r, m, "hud_plate", Spr("hud_plate"), 300, 58, HorizontalAlignment.Right, VerticalAlignment.Bottom, 0, 0, 60, 16);
            Show(plate, show);
            if (show)
            {
                var lp = Text(r, plate, "hud_lp", _hudFont, 13, Bone, 66, 18, HorizontalAlignment.Left, VerticalAlignment.Top, 12, 9, 0, 0, TextHorizontalAlignment.Left, true);
                SetText(lp, "Posture"); Show(lp, pp);
                var lst = Text(r, plate, "hud_ls", _hudFont, 13, Bone, 66, 18, HorizontalAlignment.Left, VerticalAlignment.Top, 12, 31, 0, 0, TextHorizontalAlignment.Left, true);
                SetText(lst, "Stamina"); Show(lst, ps);
                Bar(r, plate, "hud_bp", _pP, "bar_frame", "fill_moss", 212, 18, 3, HorizontalAlignment.Left, 80, 9, 12, pp);
                Bar(r, plate, "hud_bs", _pS, "bar_frame", "fill_ochre", 212, 18, 3, HorizontalAlignment.Left, 80, 31, 12, ps);
            }
            // paski wroga (srodek u gory): koryta zelaza, krew / mech / ochra; r3b: pod gornym paskiem sil (16..31 j., herby do 48 j.) - od 52 j.
            Bar(r, m, "hud_eh", _eH, "bar_frame_s", "fill_blood", 214, 12, 2, HorizontalAlignment.Center, 0, 52, 0, !deploying && _eH != null && _eH.IsVisible);
            Bar(r, m, "hud_ep", _eP, "bar_frame_s", "fill_moss", 214, 12, 2, HorizontalAlignment.Center, 0, 66, 0, !deploying && _eP != null && _eP.IsVisible);
            Bar(r, m, "hud_es", _eS, "bar_frame_s", "fill_ochre", 214, 12, 2, HorizontalAlignment.Center, 0, 80, 0, !deploying && _eS != null && _eS.IsVisible);
        }

        private static void Bar(Rec r, Widget parent, string key, Widget src, string frame, string fill, float w, float h, float inset,
                                HorizontalAlignment ha, float ml, float mt, int font, bool visible)
        {
            float ratio = 0f; string val = null;
            if (visible && src != null)
            {
                double cur = Num(src, "InitialAmount"), max = Num(src, "MaxAmount");
                ratio = max > 0 ? (float)(cur / max) : 0f;
                if (font > 0) val = Short((int)Math.Round(cur)) + " / " + Short((int)Math.Round(max));
            }
            Mirror(r, parent, key, frame, fill, w, h, inset, ha, VerticalAlignment.Top, ml, mt, 0, 0, ratio, val, font > 0 ? _hudFont : null, font, visible);
        }

        // ------------------------------------------------------------ ikony zbroi RBM

        private static readonly Dictionary<Widget, Color> _armorLast = new Dictionary<Widget, Color>();
        // 299r5 R4-25 + r5b (recenzja p. 1): RBM daje #CC0000 i dla PUSTEGO slotu (wartosc 0), i dla zuzycia < 70% - kolor nie wystarcza.
        // Wartosc liczona jak w RBM (PlayerArmorStatus.OnMissionTick: modyfikator przedmiotu ModifyArmor(100), brak przedmiotu = 0) z wyposazenia
        // postaci gracza: pusty slot - kosc w alfie 0,4, 100 i wiecej - kosc/sepia #ead6a2, 90-99 #c9a46a, 80-89 ochra #a8833e,
        // 70-79 #9a5a2e, 1-69 krew #8e2a1a (zuzycie). Bez postaci gracza - kolor RBM przez najblizszy odpowiednik palety (jak dotad).
        private static readonly Color[] _armorFrom =
        {
            Color.ConvertStringToColor("#90EE90FF"), Color.ConvertStringToColor("#EEEEEEFF"), Color.ConvertStringToColor("#FFD580FF"),
            Color.ConvertStringToColor("#FFA500FF"), Color.ConvertStringToColor("#FF7518FF"), Color.ConvertStringToColor("#CC0000FF"),
        };
        private static readonly Color[] _armorTo =
        {
            Color.ConvertStringToColor("#EAD6A2FF"), Color.ConvertStringToColor("#EAD6A2FF"), Color.ConvertStringToColor("#C9A46AFF"),
            Color.ConvertStringToColor("#A8833EFF"), Color.ConvertStringToColor("#9A5A2EFF"), Color.ConvertStringToColor("#8E2A1AFF"),
        };
        private const float ArmorEmptyAlpha = 0.4f;

        private static Color ArmorMap(Color c)
        {
            int best = 1; float bd = float.MaxValue;
            for (int i = 0; i < _armorFrom.Length; i++)
            {
                float dr = c.Red - _armorFrom[i].Red, dg = c.Green - _armorFrom[i].Green, db = c.Blue - _armorFrom[i].Blue;
                float d = dr * dr + dg * dg + db * db;
                if (d < bd) { bd = d; best = i; }
            }
            return new Color(_armorTo[best].Red, _armorTo[best].Green, _armorTo[best].Blue, c.Alpha);
        }

        private static Color ArmorByValue(int v, float alpha)
        {
            if (v <= 0) return new Color(_armorTo[0].Red, _armorTo[0].Green, _armorTo[0].Blue, alpha * ArmorEmptyAlpha);
            int i = v >= 100 ? 1 : v >= 90 ? 2 : v >= 80 ? 3 : v >= 70 ? 4 : 5;
            return new Color(_armorTo[i].Red, _armorTo[i].Green, _armorTo[i].Blue, alpha);
        }

        /// <summary>Slot ikony z nazwy obrazka filmu PlayerArmorStatus: 0 helm, 1 ramiona (peleryna), 2 tulow, 3 rece, 4 nogi, 5 uprzaz; -1 inny.</summary>
        private static int ArmorSlot(string sn)
        {
            if (sn == null) return -1;
            if (sn.EndsWith("head_armor", StringComparison.Ordinal)) return 0;
            if (sn.EndsWith("cape", StringComparison.Ordinal)) return 1;
            if (sn.EndsWith("body_armor", StringComparison.Ordinal)) return 2;
            if (sn.EndsWith("hand_armor", StringComparison.Ordinal)) return 3;
            if (sn.EndsWith("leg_armor", StringComparison.Ordinal)) return 4;
            if (sn.EndsWith("mount", StringComparison.Ordinal)) return 5;
            return -1;
        }

        private static readonly int[] _armorVal = new int[6];
        private static float _armorValAt = -1f;
        private static bool _armorValOk, _armorValErr;

        /// <summary>Wartosci zbroi postaci gracza jak w RBM (co 0,25 s czasu misji). false - brak postaci gracza albo blad (kolory RBM).</summary>
        private static bool ArmorValues()
        {
            var mis = Mission.Current;
            if (mis == null || _armorValErr) return false;
            float now = mis.CurrentTime;
            if (_armorValAt >= 0f && now >= _armorValAt && now - _armorValAt < 0.25f) return _armorValOk;
            _armorValAt = now;
            _armorValOk = false;
            try
            {
                var a = mis.MainAgent;
                if (a == null || a.SpawnEquipment == null) return false;
                for (int k = 0; k < 6; k++) _armorVal[k] = 0;
                // jak RBM: indeksy 5..9 (Head, Body, Leg, Gloves, Cape), tylko przedmioty z ArmorComponent, slot z typu przedmiotu
                for (int i = (int)EquipmentIndex.Head; i <= (int)EquipmentIndex.Cape; i++)
                {
                    var el = a.SpawnEquipment[(EquipmentIndex)i];
                    var it = el.Item;
                    if (it == null || it.ArmorComponent == null) continue;
                    int v = el.ItemModifier != null ? el.ItemModifier.ModifyArmor(100) : 100;
                    switch (it.ItemType)
                    {
                        case ItemObject.ItemTypeEnum.HeadArmor: _armorVal[0] = v; break;
                        case ItemObject.ItemTypeEnum.Cape: _armorVal[1] = v; break;
                        case ItemObject.ItemTypeEnum.BodyArmor:
                        case ItemObject.ItemTypeEnum.ChestArmor: _armorVal[2] = v; break;
                        case ItemObject.ItemTypeEnum.HandArmor: _armorVal[3] = v; break;
                        case ItemObject.ItemTypeEnum.LegArmor: _armorVal[4] = v; break;
                    }
                }
                var mount = a.HasMount ? a.MountAgent : null;
                if (mount != null && mount.SpawnEquipment != null)
                {
                    var h = mount.SpawnEquipment[EquipmentIndex.HorseHarness];
                    if (h.Item != null) _armorVal[5] = h.ItemModifier != null ? h.ItemModifier.ModifyArmor(100) : 100;
                }
                _armorValOk = true;
            }
            catch (Exception e) { _armorValErr = true; Log.Error("Skin299Mission.ArmorValues (kolory RBM do konca sesji)", e); }
            return _armorValOk;
        }

        private static readonly List<Widget> _armorIcons = new List<Widget>();
        private const float ArmorK = 0.8f, ArmorPad = 8f, ArmorBottom = 16f, ArmorStripW = 38f;

        /// <summary>299r5 R4-25: ikony zbroi RBM w kolumnie 16 j. nad dolem ekranu i 16 j. od prawej; wysokosc pasa z liczby i polozenia ikon
        /// (najwyzsza krawedz ikony gry razy 0,8 + 2 x 8 j.), ikony 0,8 rozmiaru gry wysrodkowane w pasie - zadna nie wystaje ani nie jest ucieta.</summary>
        private static void ArmorFrame(View v, bool sweep, bool deploying)
        {
            var r = v.R;
            var m = v.Mark;
            _armorIcons.Clear();
            float top = 0f;
            for (int i = 0; i < m.ChildCount; i++)
            {
                var c = m.GetChild(i);
                if (c == null || Scr624Ctx.IsOurs(c)) continue;
                string sn = SpriteName(c);
                if (sn == null || sn.IndexOf("EquipmentIcons", StringComparison.Ordinal) < 0) continue;
                _armorIcons.Add(c);
                if (c.IsVisible) top = Math.Max(top, r.Orig(c, Rec.F.MB) + r.Orig(c, Rec.F.SH));
            }
            if (top <= 0f) top = 190f;
            float stripH = (float)Math.Round(top * ArmorK + 2 * ArmorPad);
            var strip = Box(r, m, "armor_strip", Spr("armor_strip"), ArmorStripW, stripH, HorizontalAlignment.Right, VerticalAlignment.Bottom, 0, 0, 16, ArmorBottom, 0);
            Show(strip, !deploying && _armorIcons.Count > 0);
            bool vals = _armorIcons.Count > 0 && ArmorValues();
            for (int i = 0; i < _armorIcons.Count; i++)
            {
                var c = _armorIcons[i];
                if (sweep)
                {
                    float w0 = r.Orig(c, Rec.F.SW), h0 = r.Orig(c, Rec.F.SH);
                    float w = (float)Math.Round(w0 * ArmorK), h = (float)Math.Round(h0 * ArmorK);
                    r.Put(c, Rec.F.SW, w); r.Put(c, Rec.F.SH, h);
                    r.Put(c, Rec.F.MR, 16f + (ArmorStripW - w) / 2f);
                    r.Put(c, Rec.F.MB, (float)Math.Round(ArmorBottom + ArmorPad + r.Orig(c, Rec.F.MB) * ArmorK));
                }
                r.Put(c, Rec.F.Alpha, deploying ? 0f : 1f);
                Color last;
                bool had = _armorLast.TryGetValue(c, out last);
                bool rbmSet = !had || c.Color != last;   // RBM ustawil nowy kolor (stan zbroi) po nas
                if (rbmSet) { r.PutCol(c, c.Color); r.RebaseCol(c, c.Color); }   // r3b (recenzja p. 7): Off wraca do biezacego koloru RBM
                int slot = ArmorSlot(SpriteName(c));
                var rbm = r.OrigCol(c);
                var want = vals && slot >= 0 ? ArmorByValue(_armorVal[slot], rbm.Alpha) : ArmorMap(rbm);
                r.PutCol(c, want);
                _armorLast[c] = want;
            }
        }

        // ------------------------------------------------------------ lista zabitych

        private static Widget _feedRoot;
        private static readonly HashSet<Widget> _feedSeen = new HashSet<Widget>();

        /// <summary>299r5 R4-26: lista zabitych 70 j. od gory ekranu (pod gornym paskiem sil z herbami i paskami wroga), wiersz na ciemnej skorze
        /// z listwa strony 2 j., ikony w sepii. Gra trzyma caly wiersz w alfie 0,5 (SetGlobalAlphaRecursively co klatke) - nasz wiersz
        /// (FeedRow299, pierwszy rysowany w tle wiersza) przed rysowaniem podwaja alfe tla wiersza i jego tresci (0,5 -> 1, zanik 0..0,5 -> 0..1).</summary>
        private static void FeedFrame(View v)
        {
            var r = v.R;
            if (_feedRoot == null || !ReferenceEquals(_feedRoot.ParentWidget, v.Mark))
            {
                _feedRoot = null;
                for (int i = 0; i < v.Mark.ChildCount; i++)
                {
                    var c = v.Mark.GetChild(i);
                    if (c != null && Scr624Ctx.IsType(c.GetType(), "SingleplayerGeneralKillFeedWidget")) { _feedRoot = c; break; }
                }
                if (_feedRoot == null) return;
            }
            r.Put(_feedRoot, Rec.F.MT, 70f);
            if (_feedSeen.Count > 64) { _feedSeen.RemoveWhere(w => w.ParentWidget == null); r.Prune(); }
            for (int i = 0; i < _feedRoot.ChildCount; i++)
            {
                var item = _feedRoot.GetChild(i);
                if (item == null) continue;
                var bg = item.FindChild("BackgroundWidget", false) ?? item.FindChild("BackgroundWidget", true);
                if (bg == null) continue;
                var ic = bg.FindChild("ItemContainer", false);
                if (_feedSeen.Add(item)) FeedStyle(r, bg, ic);
                // wiersz skory pod trescia: rozmiar z listy w wierszu (nie z wiersza - CoverChildren rosl by od naszego tla)
                float w = WU(ic);
                var row = bg.FindChild(OurId + "feed_row", false);
                if (row != null)
                {
                    Show(row, w > 1f);
                    if (w > 1f && Math.Abs(row.SuggestedWidth - w) > 0.5f) row.SuggestedWidth = w;
                }
                if (bg.Color.Alpha > 0f) r.PutCol(bg, Clear);   // kolor strony z VM (jasnozielony/czerwony) - nasza skora zamiast niego
                // ikona akcji: gra barwi ja przy pierwszym Update wiersza (czaszka czerwona) - po niej znow sepia
                var act = ic != null ? ic.FindChild("ActionIconWidget", false) : null;
                if (act != null && act.Color != Sepia) { r.RebaseCol(act, act.Color); r.PutCol(act, Sepia); }
            }
        }

        private static void FeedStyle(Rec r, Widget bg, Widget ic)
        {
            var src = r.OrigCol(bg);
            bool ally = src.Green >= src.Red;
            var row = FeedRow(r, bg, Math.Max(1f, WU(ic)));
            Box(r, row, "feed_l", Spr(ally ? "feed_l_ally" : "feed_l_enemy"), 10, -1, HorizontalAlignment.Left, VerticalAlignment.Top);
            Box(r, row, "feed_m", Spr("feed_m"), -1, -1, HorizontalAlignment.Left, VerticalAlignment.Top, 10, 0, 10, 0);
            Box(r, row, "feed_r", Spr("feed_r"), 10, -1, HorizontalAlignment.Right, VerticalAlignment.Top);
            Show(row, false);
            r.PutCol(bg, Clear);
            if (ic == null) return;
            var all = new List<Widget>();
            Walk(ic, all, 64);
            foreach (var w in all)
            {
                string id = w.Id ?? "";
                if (id.EndsWith("TypeBackgroundWidget", StringComparison.Ordinal))
                {
                    r.PutSpr(w, Spr("feed_disc"));
                    r.Put(w, Rec.F.SW, 27f); r.Put(w, Rec.F.SH, 27f);
                }
                else if (id == "MurdererTypeWidget" || id == "VictimTypeWidget")
                {
                    r.PutCol(w, Sepia);
                    r.Put(w, Rec.F.SW, 19f); r.Put(w, Rec.F.SH, 19f);
                    r.Put(w, Rec.F.ML, 0f); r.Put(w, Rec.F.MR, 0f);
                }
                else if (id == "ActionIconWidget") r.PutCol(w, Sepia);
                else if (w is TextWidget)
                {
                    var b = r.OwnBrush((BrushWidget)w);
                    if (b != null) { Scr624Ctx.Ink(b, Bone); foreach (var st in b.Styles) if (st != null) { st.TextGlowRadius = 0f; st.TextShadowOffset = 1f; } }
                }
            }
        }

        /// <summary>Nasz wiersz skory (FeedRow299) jako pierwsze dziecko tla wiersza listy zabitych.</summary>
        private static Widget FeedRow(Rec r, Widget bg, float w)
        {
            string id = OurId + "feed_row";
            for (int i = 0; i < bg.ChildCount; i++) { var c = bg.GetChild(i); if (c != null && c.Id == id) return c; }
            var x = new FeedRow299(bg.Context) { Id = id, DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
            bg.AddChildAtIndex(x, 0);
            r.Own(x);
            Lay(x, w, 29, HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 0, 0);
            return x;
        }

        // ------------------------------------------------------------ gorny pasek sil (PowerLevelComparer w filmie SPScoreboard)

        private static Widget _pcCont, _plc;
        internal const float PowerTop = 16f;
        /// <summary>Dol gornego paska sil z herbami (32 j. od jego gory) - arkusz tablicy zaczyna sie 8 j. nizej.</summary>
        private static float PowerBottom() { return _pcCont != null && _pcCont.IsVisible ? PowerTop + 32f : 0f; }

        private static void PowerFrame(View v, bool sweep)
        {
            var r = v.R;
            if (sweep || _plc == null || !ReferenceEquals(_pcCont != null ? _pcCont.ParentWidget : null, v.Mark))
            {
                _pcCont = null; _plc = null;
                for (int i = 0; i < v.Mark.ChildCount && _plc == null; i++)
                {
                    var c = v.Mark.GetChild(i);
                    if (c == null) continue;
                    for (int k = 0; k < c.ChildCount; k++)
                    {
                        var x = c.GetChild(k);
                        if (x != null && Scr624Ctx.IsType(x.GetType(), "PowerLevelComparerWidget")) { _pcCont = c; _plc = x; break; }
                    }
                }
                if (_plc == null) return;
                r.PutVis(_plc, false);
                // r3b (recenzja p. 2): pasek sil i herby 16 j. od gory ekranu (gra: 0 j.)
                r.Put(_pcCont, Rec.F.PY, r.Orig(_pcCont, Rec.F.PY) + PowerTop);
                for (int k = 0; k < _pcCont.ChildCount; k++)
                {
                    var x = _pcCont.GetChild(k);
                    if (x == null || Scr624Ctx.IsOurs(x) || ReferenceEquals(x, _plc)) continue;
                    string sn = SpriteName(x);
                    if (sn == "power_bar_frame_9") { r.Put(x, Rec.F.Alpha, 0f); continue; }
                    if (sn == "BlankWhiteSquare_9" && x.ChildCount >= 1)
                    {
                        // maly herb strony w zelaznym pierscieniu (zamiast zoltego kwadratu)
                        r.PutSpr(x, Spr("ring_banner"));
                        r.PutCol(x, Color.White);
                        r.Put(x, Rec.F.Alpha, 1f);
                        var b = x.GetChild(0);
                        r.Put(b, Rec.F.ML, 6f); r.Put(b, Rec.F.MR, 6f); r.Put(b, Rec.F.MT, 6f); r.Put(b, Rec.F.MB, 6f);
                    }
                }
            }
            if (_plc == null) return;
            float W = WU(_pcCont), H = HU(_pcCont);
            if (W < 20f || H < 4f) return;
            var root = Box(r, _pcCont, "pw", null, -1, -1, HorizontalAlignment.Left, VerticalAlignment.Top, 7, 0, 7, 3, 1);
            Solid(r, root, "pw_o", Iron, -1, -1, HorizontalAlignment.Left, VerticalAlignment.Top);
            Solid(r, root, "pw_b", BrassMid, -1, -1, HorizontalAlignment.Left, VerticalAlignment.Top, 2, 2, 2, 2);
            Solid(r, root, "pw_i", Pit, -1, -1, HorizontalAlignment.Left, VerticalAlignment.Top, 3, 3, 3, 3);
            double A = Num(_plc, "AttackerPower"), D = Num(_plc, "DefenderPower"), iA = Num(_plc, "InitialAttackerBattlePower"), iD = Num(_plc, "InitialDefenderBattlePower");
            float inner = W - 14f - 6f;
            float segA = iA + iD > 0 ? (float)(inner * iA / (iA + iD)) : inner / 2f;
            float segD = inner - segA;
            float fA = iA > 0 ? (float)Math.Max(0, Math.Min(1, A / iA)) * segA : 0f;
            float fD = iD > 0 ? (float)Math.Max(0, Math.Min(1, D / iD)) * segD : 0f;
            bool playerAtt = true;
            try { var pt = Mission.Current != null ? Mission.Current.PlayerTeam : null; playerAtt = pt == null || pt.Side == BattleSideEnum.Attacker; } catch { }
            var fa = Box(r, root, "pw_fa", Spr(playerAtt ? "fill_ochre" : "fill_wax"), (float)Math.Round(fA, 1), -1, HorizontalAlignment.Left, VerticalAlignment.Top, 3 + segA - fA, 3, 0, 3);
            Show(fa, fA > 0.5f);
            var fd = Box(r, root, "pw_fd", Spr(playerAtt ? "fill_wax" : "fill_ochre"), (float)Math.Round(fD, 1), -1, HorizontalAlignment.Left, VerticalAlignment.Top, 3 + segA, 3, 0, 3);
            Show(fd, fD > 0.5f);
            Solid(r, root, "pw_c", Brass, 2, -1, HorizontalAlignment.Left, VerticalAlignment.Top, 2 + segA, 1, 0, 1);
        }
    }

    /// <summary>299r5 R4-26: wiersz skory listy zabitych - przed narysowaniem (pierwsze dziecko tla wiersza, wiec przed trescia) podwaja alfe,
    /// ktora gra nadala wierszowi (0,5 w czasie postoju), na calym tle wiersza: skora, krazki, ikony i napisy w pelnym kryciu. Nastepna
    /// klatka gra ustawia 0,5 od nowa (Update przed rysowaniem) - wartosc nie narasta.</summary>
    internal sealed class FeedRow299 : Widget
    {
        internal FeedRow299(UIContext context) : base(context) { }

        protected override void OnRender(TwoDimensionContext twoDimensionContext, TwoDimensionDrawContext drawContext)
        {
            try
            {
                var bg = ParentWidget;
                if (bg != null) Skin299Mission.AlphaTree(bg, Math.Min(1f, AlphaFactor * 2f));
            }
            catch { }
            base.OnRender(twoDimensionContext, drawContext);
        }
    }
}
