using System;
using System.Collections.Generic;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 624 - EKRAN PORTU / FLOTY NavalDLC (GauntletPortScreen, film "PortScreen", korzen PortScreenWidget) w stylu 623 (plan 624 pkt 3.8).
    /// Statek 3D na srodku zostaje odkryty (bez lnu na calym ekranie - scena statku to SceneLayer POD warstwa ekranu); pergamin tylko w kolumnach.
    /// MIEJSCE NAD PASKIEM (RoomPort624 - takze bez wygladu, przy kluczu ScreenRoom624; LeftPanel + 16 i Done robi baza):
    ///   MainActionButtons (Buy/Sell) MarginBottom = max(200, linia + 24); TotalCost z waskiego pasa nad Done do prawej kolumny, nad Buy/Sell
    ///   (wysrodkowany wzgledem MainActionButtons); lista klawiszy kamery (VisualDefinition "CameraControls") nad linia + 12 W MIEJSCU GRY (prawy dol,
    ///   MarginRight gry). Recenzja: MarginRight 400 kladl klawisze (ok. 345 j. szerokosci) na przycisk Done (ramka 713 j. na srodku dolu) - teraz prawa
    ///   kolumna pergaminu konczy sie NAD klawiszami kamery. Stany Default/Extended (rozwiniety pasek, 60/96) animuja MarginBottom - podnosimy WARTOSCI
    ///   STANOW VisualDefinition (zapis w _portCamMB, przywracanie w ForgetPort624), wiec animacja gry sama jedzie do naszych wartosci (bez walki z Put).
    /// WYGLAD (ApplyPort624 - klucz ScreenSkin624 + ScreenSkin624Port, pasek w stylu 1):
    ///   gradienty main_menu_gradient_left_9 alfa 0,65 -&gt; 0,35; pas arrasu 150 j. za TopPanel (naglowki flot na kartuszu, napisy atramentem,
    ///   miniatury statkow nietkniete - nazwy w ramce miniatury na ciemnym gradiencie gry zostaja jasne); kolumna lewa (sloty i ulepszenia) =
    ///   tlo-rodzenstwo LeftPanel (ListPanel - InsertBgSibling, uklad i alfa kopiowane co klatke, wiec przyciemnienie przy sterowaniu kamera
    ///   i rozwiniecie panelu ulepszen ida razem); kolumna prawa 340 j. = nasze tlo w korzeniu tuz przed RightPanel, od gory RightPanel do linii
    ///   (obejmuje statystyki, Repair, Buy/Sell i TotalCost; dol nad klawiszami kamery), alfa z RightPanel co klatke (TickPort624). Nazwa statku Galahad 30 atramentem,
    ///   statystyki: nazwa #4A3520, wartosc #2B1D12, premia zielen / kara czerwien, co drugi wiersz row_alt; Repair/RepairAll/SendToClan -
    ///   tabliczka ze sznurem (port/btn_side), Buy - zielony wosk, Sell - czerwony wosk (napisy jasne, jak w grze); sloty: ramka mosiadzu,
    ///   suwak atramentem/zlotem; kolory poziomow czesci (braz/srebro/zloto/diament) BEZ ZMIAN; dymek czesci (InspectionPanel) na papierze
    ///   tip_paper, z wstega koloru poziomu 6 j. u gory (tlo gry pod spodem), naglowki i wartosci atramentem, definicje #4A3520.
    /// Nie ruszamy: Id, rodzicow, sciezek PortScreenWidget (LeftPanel\SlotsPanel, LeftPanel\UpgradesPanel\...), wrapperow zadnych; nasze widzety
    /// bez myszy (IsPointInsideMeasuredArea slotow/ulepszen - klik poza = odznaczenie - liczy sie tylko na widzetach gry). Bez referencji do DLL
    /// NavalDLC - pedzle i typy po nazwach. Zaden inny mod nie rusza ekranu portu (rozpoznanie 624).
    /// </summary>
    internal static partial class ScreenSkin624
    {
        private const float PortColW = 340f;        // szerokosc RightPanel (gra 300)
        private const float PortColMR = 24f;        // prawy margines RightPanel (gra 20)
        private const float PortPadR = 16f;         // o ile tlo prawej kolumny wystaje poza RightPanel
        private const float PortPadL = 14f;         // o ile tlo lewej kolumny wystaje poza LeftPanel
        private const float PortCamGap = 8f;        // odstep dolu prawej kolumny nad klawiszami kamery
        private static readonly Color PortBrassDef = Color.ConvertStringToColor("#8A6A2EFF");
        private static Color PortBrass { get { return Ink624.Pal("port_brass", PortBrassDef); } }   // 299: z manifestu stylu ekranow
        private static readonly Color PortClear = Color.ConvertStringToColor("#FFFFFF00");
        private static readonly Color PortWash = Color.ConvertStringToColor("#5B351726");
        private static readonly Color PortTrack = Color.ConvertStringToColor("#2B1D1280");
        private static readonly Color PortOchreDef = Color.ConvertStringToColor("#A8742ACC");
        private static Color PortOchre { get { return Ink624.Pal("port_ochre", PortOchreDef); } }   // 299: z manifestu stylu ekranow

        private static Action<Scr624Ctx, Widget, int> _portStatRow, _portSlotRow, _portTipRow;
        private static readonly List<Widget> _portList = new List<Widget>();
        private static readonly List<Widget> _portSub = new List<Widget>();
        private static Widget _portColR, _portRight, _portArras, _portTop;   // nasze tla w korzeniu i panele, z ktorych biora alfe (TickPort624)
        private static Widget _portCam;                                        // klawisze kamery (przywracanie MarginBottom w ForgetPort624)
        private static readonly Dictionary<VisualState, float> _portCamMB = new Dictionary<VisualState, float>();   // stan VisualDefinition -> MarginBottom gry
        private static TaleWorlds.TwoDimension.Font _portFont;
        private static bool _portFontTried;

        // ------------------------------------------------------------ miejsce nad paskiem (takze bez wygladu)

        static partial void RoomPort624(Scr624Ctx c)
        {
            var scr = c.Mark;
            if (scr == null) return;
            if (!PortLineOk(c)) { if (PtB(c)) PortCloseFallbackB(c, scr); return; }   // 624z: linia poza ekranem (at-623z2: 1186 j.) - uklad portu jak w grze, zamiast klawiszy i Buy/Sell pod ekranem
            var bottom = c.FindById(scr, "BottomPanel");
            var mab = bottom != null ? c.FindById(bottom, "MainActionButtons") : null;
            if (PtB(c)) { PortPlaceB(c, scr); mab = null; bottom = null; }   // 299r3 (R2-58/R2-59): uklad B - Discard pod Send to Clan, pas akcji stale nad paskiem
            else if (mab != null && c.ParentAtBottom(mab)) c.RoomAbove("MainActionButtons", mab, 24f);   // max(200 z gry, linia + 24)
            else if (mab == null && !PtB(c)) c.Miss("MainActionButtons (Buy/Sell)");

            // TotalCost: z pasa nad Done do prawej kolumny, nad Buy/Sell (plan 3.8)
            var cost = bottom != null ? c.FindById(bottom, "TotalCost") : null;
            if (cost != null && mab != null && c.ParentAtBottom(cost))
            {
                float k = c.Ctx != null && c.Ctx.CustomInverseScale > 0f ? c.Ctx.CustomInverseScale : 1f;
                float w = Geom624.SizeX(cost) * k, mw = mab.SuggestedWidth > 1f ? mab.SuggestedWidth : 300f;
                float mh = Math.Max(Geom624.SizeY(mab) * k, 56f);
                c.PutHA(cost, HorizontalAlignment.Right);
                c.Put(cost, F624.MR, (float)Math.Round(mab.MarginRight + Math.Max(0f, (mw - w) / 2f)));
                c.Put(cost, F624.MB, (float)Math.Round(mab.MarginBottom + mh + 8f));
                c.WatchClear("TotalCost", cost);
            }

            // klawisze kamery (VisualDefinition CameraControls, prawy dol): nad linia + 12 w miejscu gry; wartosci stanow Default/Extended podniesione
            // (animacja gry jedzie do nich sama - Put walczylby z kazda zmiana stanu paska i po 3 cofnieciach oddal wartosc gry)
            var cam = PortCamera(scr);
            if (cam != null)
            {
                if (c.Line > 0f)
                {
                    float floor = c.Line + 12f;
                    var vd = cam.VisualDefinition;
                    float want = Math.Max(cam.MarginBottom, floor);
                    if (vd != null && vd.VisualStates != null)
                    {
                        foreach (var vs in vd.VisualStates.Values)
                        {
                            if (vs == null || !vs.GotMarginBottom) continue;
                            float o;
                            if (!_portCamMB.TryGetValue(vs, out o)) { o = vs.MarginBottom; _portCamMB[vs] = o; }
                            float v = Math.Max(o, floor);
                            if (vs.MarginBottom != v) vs.MarginBottom = v;
                        }
                        VisualState cur;
                        if (cam.CurrentState != null && vd.VisualStates.TryGetValue(cam.CurrentState, out cur) && cur != null && cur.GotMarginBottom) want = cur.MarginBottom;
                    }
                    _portCam = cam;
                    if (cam.MarginBottom < want) cam.MarginBottom = want;   // stan juz dograny - od razu; w trakcie animacji gra i tak dojedzie do want
                    c.WatchClear("CameraControls", cam);
                }
            }
            else c.Miss("lista klawiszy kamery (VisualDefinition CameraControls)");
        }

        /// <summary>624z: linia BottomLine624 w rozsadnym zakresie (0 .. 40% wysokosci ekranu w j.). Zdjecie at-623z2 podalo "linia 1186 j." (wiecej niz caly
        /// ekran) - prawa kolumna pergaminu dostala MarginBottom 1190 i zniknela (statystyki atramentem na scenie 3D). Linie liczy baza (Room); tu tylko
        /// obrona portu: poza zakresem - bez podnoszenia ukladu (log raz na drzewo), kolumna liczona bez linii.</summary>
        private static bool PortLineOk(Scr624Ctx c)
        {
            float h = 1080f;
            if (c.Root != null && c.Ctx != null && Geom624.Ok)
            {
                float k = c.Ctx.CustomInverseScale > 0f ? c.Ctx.CustomInverseScale : 1f;
                float rh = Geom624.SizeY(c.Root) * k;
                if (rh > 1f) h = rh;
            }
            bool ok = c.Line > 0f && c.Line < h * 0.4f;
            if (!ok && c.Line > 0f) c.Miss("linia " + c.Line.ToString("0") + " j. poza ekranem portu (wysokosc " + h.ToString("0") + " j.) - port bez podnoszenia nad pasek");
            return ok;
        }

        /// <summary>Gorna krawedz klawiszy kamery od dolu ekranu (j.) w najwyzszym stanie (Extended) - 0, gdy brak/ukryte.</summary>
        private static float PortCamTop(Scr624Ctx c, Widget cam)
        {
            if (cam == null || !cam.IsVisible) return 0f;
            float mb = cam.MarginBottom;
            var vd = cam.VisualDefinition;
            if (vd != null && vd.VisualStates != null)
                foreach (var vs in vd.VisualStates.Values) if (vs != null && vs.GotMarginBottom && vs.MarginBottom > mb) mb = vs.MarginBottom;
            float k = c.Ctx != null && c.Ctx.CustomInverseScale > 0f ? c.Ctx.CustomInverseScale : 1f;
            return mb + Math.Max(Geom624.SizeY(cam) * k, 50f);
        }

        private static Widget PortCamera(Widget scr)
        {
            for (int i = 0; i < scr.ChildCount; i++)
            {
                var w = scr.GetChild(i);
                var vd = w != null ? w.VisualDefinition : null;
                if (vd != null && vd.Name == "CameraControls") return w;
            }
            return null;
        }

        // ------------------------------------------------------------ wyglad

        static partial void ApplyPort624(Scr624Ctx c)
        {
            var scr = c.Mark;
            if (scr == null || c.A == null) return;
            var top = c.FindById(scr, "TopPanel");
            var left = c.FindById(scr, "LeftPanel");
            var right = c.FindById(scr, "RightPanel");
            var bottom = c.FindById(scr, "BottomPanel");
            var mab = bottom != null ? c.FindById(bottom, "MainActionButtons") : null;
            bool b3 = PtB(c);
            if (b3) PortPlaceB(c, scr);   // R2-58: pas Cancel/Confirm nad paskiem od pierwszego przegladu, w obu stanach lewego panelu

            // gradienty po bokach statku: 0,65 -> 0,35 (statek 3D odkryty, kolumny maja wlasny pergamin)
            for (int i = 0; i < scr.ChildCount; i++)
            {
                var w = scr.GetChild(i);
                if (w == null || w is BrushWidget || Scr624Ctx.IsOurs(w)) continue;
                var s = c.OrigSprite(w);
                if (s != null && s.Name == "main_menu_gradient_left_9") c.Put(w, F624.Alpha, 0.35f);
            }

            // pas arrasu za naglowkami flot (TopPanel nie ma tla; wstawiony w korzen tuz przed TopPanel)
            if (top != null)
            {
                var t = c.InsertBg(scr, "port_arras", "top_arras", 0f, 0f, 0f, 0f, top.AlphaFactor, scr.GetChildIndex(top));
                if (t != null)
                {
                    if (t.HeightSizePolicy != SizePolicy.Fixed) t.HeightSizePolicy = SizePolicy.Fixed;
                    float th = b3 ? PortArrasB + Math.Min(24f, _portRosterDy) : Scr624Ctx.TopBand;   // 299r3 (R2-59): pas skory konczy sie nad miniaturami statkow; 299r4: + zejscie tabliczek
                    if (t.SuggestedHeight != th) t.SuggestedHeight = th;
                    if (t.VerticalAlignment != VerticalAlignment.Top) t.VerticalAlignment = VerticalAlignment.Top;
                }
                _portArras = t; _portTop = top;
                PortRosters(c, top);
            }
            else c.Miss("TopPanel");

            // lewa kolumna: sloty i panel ulepszen (LeftPanel to ListPanel - tlo jako rodzenstwo, uklad i alfa kopiowane co klatke)
            if (left != null)
            {
                c.InsertBgSibling(left, "port_left", "sheet_plain", PortPadL);
                PortLeft(c, left);
            }
            else c.Miss("LeftPanel");

            // prawa kolumna: RightPanel 340 j., tlo od gory RightPanel do linii (obejmuje Buy/Sell i TotalCost z BottomPanel)
            if (right != null)
            {
                c.Put(right, F624.SW, PortColW);
                c.Put(right, F624.MR, PortColMR);
                if (mab != null) c.Put(mab, F624.MR, PortColMR + Math.Max(0f, (PortColW - mab.SuggestedWidth) / 2f));
                // dol kolumny: linia + 4, ale nad klawiszami kamery (prawy dol, oba stany paska); Buy/Sell (200) zostaje na pergaminie
                float line = PortLineOk(c) ? c.Line : GameLine;
                float colB = Math.Max(line + 4f, PortCamTop(c, PortCamera(scr)) + PortCamGap);
                if (mab != null) colB = Math.Min(colB, Math.Max(line + 4f, mab.MarginBottom - 12f));
                // 624z: kolumna zawsze siega ponizej tresci RightPanel (statystyki, Repair, Send to Clan) - inaczej zly margines chowa caly pergamin
                float k = c.Ctx != null && c.Ctx.CustomInverseScale > 0f ? c.Ctx.CustomInverseScale : 1f;
                float rootH = Geom624.Ok ? Geom624.SizeY(scr) * k : 0f, rH = Geom624.Ok ? Geom624.SizeY(right) * k : 0f;
                if (rootH > 1f && rH > 1f)
                {
                    float under = rootH - (Geom624.PosY(right) - Geom624.PosY(scr)) * k - rH - 12f;   // od dolu tresci RightPanel do dolu ekranu
                    if (under > 0f && colB > under) colB = under;
                }
                if (b3 && _portColB > 0f) colB = Math.Max(line + 4f, _portColB);   // 299r3: kolumna konczy sie 16 j. pod Discard
                if (colB < 0f) colB = 0f;
                // 299r5 (R4-50: naroza karty statku jak sruby): w B rama B z kutymi okuciami (frame_b, pergamin spod ramy jak sheet)
                if (b3 && c.A.Get("frame_b") != null) c.RemoveBg("port_right");
                var bg = c.InsertBg(scr, b3 && c.A.Get("frame_b") != null ? "port_right_b" : "port_right", b3 && c.A.Get("frame_b") != null ? "frame_b" : "sheet", 0f, Math.Max(0f, right.MarginTop - 28f), PortColMR - PortPadR, colB,
                                    right.AlphaFactor, scr.GetChildIndex(right));
                if (bg != null)
                {
                    if (bg.WidthSizePolicy != SizePolicy.Fixed) bg.WidthSizePolicy = SizePolicy.Fixed;
                    if (bg.SuggestedWidth != PortColW + 2f * PortPadR) bg.SuggestedWidth = PortColW + 2f * PortPadR;
                    if (bg.HorizontalAlignment != HorizontalAlignment.Right) bg.HorizontalAlignment = HorizontalAlignment.Right;
                }
                _portColR = bg; _portRight = right;
                PortRight(c, right);
            }
            else c.Miss("RightPanel");

            // Buy / Sell: wosk zielony / czerwony (napis jasny jak w grze)
            if (mab != null)
            {
                _portList.Clear();
                c.FindAllByBrush(mab, "Port.Buy.Button", _portList);
                for (int i = 0; i < _portList.Count; i++) PortButton(c, _portList[i] as BrushWidget, "port/btn_buy", false);
                _portList.Clear();
                c.FindAllByBrush(mab, "Port.Sell.Button", _portList);
                for (int i = 0; i < _portList.Count; i++)
                {
                    // 299r4 (R3-46): Discard = przycisk niszczacy B - ta sama bordowa skora w mosieznej obwodce co Cancel pasa akcji (r3: jaskrawy wosk)
                    if (b3 && PortDestroyB(c, _portList[i] as BrushWidget)) continue;
                    PortButton(c, _portList[i] as BrushWidget, b3 ? "party/port_discard" : "port/btn_sell", false);   // R2-59: Discard = przycisk niszczacy (matowy wosk)
                    if (!b3) continue;
                    // recenzja r3 pkt 8: matowy wosk bez rozjasnien gry (najechany 1,3 x - nasycona czerwien): spokojne stany
                    var db = c.Own(_portList[i] as BrushWidget);
                    if (db != null) { PortFactor(db, "Default", 0.92f); PortFactor(db, "Hovered", 1.02f); PortFactor(db, "Pressed", 0.85f); }
                }
                _portList.Clear();
            }
            // TotalCost na pergaminie prawej kolumny - atrament (RichText bez pedzla Port.* - po jasnosci)
            var cost = bottom != null ? c.FindById(bottom, "TotalCost") : null;
            if (cost != null) c.InkPass(cost);

            PortTooltip(c, c.FindById(scr, "InspectionPanel"));
            if (b3) PortExtrasB(c, scr);
        }

        /// <summary>Naglowki flot (PortRosterButton): kartusz port/roster zamiast tla gry, rama gry ukryta, cien gradientu przezroczysty, napisy atramentem.</summary>
        private static void PortRosters(Scr624Ctx c, Widget top)
        {
            var roster = (PtB(c) ? c.A.Get("party/port_roster") : null) ?? c.A.Get("port/roster");   // R2-59: tabliczka z kotwicami, bez 4 pieczeci
            _portList.Clear();
            c.FindAllByBrush(top, "Port.Roster.Button.Background", _portList);
            for (int i = 0; i < _portList.Count; i++)
            {
                var btn = _portList[i] as BrushWidget;
                var b = c.Own(btn);
                if (b == null) continue;
                if (roster != null)
                {
                    Scr624Ctx.LayerSprite(b, "Default", roster, true);
                    // jasny kartusz: stany przez ColorFactor bez przepalenia do bieli (gra: 1 / 1,3 / 0,8 / 1,5 / 0,6)
                    PortFactor(b, "Default", 0.9f); PortFactor(b, "Hovered", 1.0f); PortFactor(b, "Pressed", 0.82f); PortFactor(b, "Selected", 1.05f);
                    // 624z: flota bez statkow (Discard / 0 ships) - styl Disabled gry (ColorFactor 0,6, SaturationFactor -50) robil szara plyte;
                    // wyblakly pergamin zamiast szarosci (napis i tak blednie - styl Disabled napisow gry)
                    PortFactor(b, "Disabled", 0.8f); PortUnsat(b);
                }
                else c.Miss("obrazek 'port/roster'");
                for (int k = 0; k < btn.ChildCount; k++)
                {
                    var ch = btn.GetChild(k);
                    if (ch == null || ch is BrushWidget || Scr624Ctx.IsOurs(ch)) continue;
                    var s = c.OrigSprite(ch);
                    if (s != null && s.Name == "scrollable_field_gradient_9") c.PutCol(ch, PortClear);   // ciemny cien pod napisem gry
                }
                _portSub.Clear();
                _portSub.AddRange(c.All(btn));
                for (int k = 0; k < _portSub.Count; k++)
                {
                    var w = _portSub[k] as BrushWidget;
                    if (w == null || ReferenceEquals(w, btn)) continue;
                    string n = Scr624Ctx.BaseName(c.GameBrush(w));
                    if (n == "Port.Roster.Button.Frame") { var fb = c.Own(w); if (fb != null) Scr624Ctx.HideLayers(fb); }
                    else if (n == "Port.Roster.Button.Info.Warning.Text") PortText(c, w, Ink624.Rubric, 0);
                    else if (n != null && n.StartsWith("Port.Roster.Button.", StringComparison.Ordinal) && n.EndsWith(".Text", StringComparison.Ordinal)) PortText(c, w, Ink624.Text, 0);
                }
                _portSub.Clear();
                if (PtB(c)) { PortRosterOneLineB(c, btn); PortRosterDownB(c, btn); }
            }
            _portList.Clear();
        }

        /// <summary>299r4 (R3-46): gorna krawedz widocznej tabliczki floty (obrazek: gorne 21 z 91 j. przezroczyste) 16 j. pod krawedzia ekranu
        /// (r3: przycieta u gory). Przesuniecie z ukladu bez naszego (MarginTop gry z zapisu), najwyzej 60 j.; pas skory pod tabliczkami rosnie razem.</summary>
        private static void PortRosterDownB(Scr624Ctx c, Widget btn)
        {
            if (!Geom624.Ok || Geom624.SizeY(btn) < 1f) return;
            float k = c.K, h = Geom624.SizeY(btn) * k;
            float top0 = Geom624.PosY(btn) * k - (btn.MarginTop - c.Orig(btn, F624.MT)) + h * (21f / 91f);
            float dy = (float)Math.Ceiling(Math.Min(60f, Math.Max(0f, PortRosterTop - top0)));
            c.Put(btn, F624.MT, c.Orig(btn, F624.MT) + dy);
            if (dy > _portRosterDy) _portRosterDy = dy;
        }

        // 299r5 (R4-50: tabliczki gorne uciete y 20-80): widoczna gora tabliczki 36 j. pod krawedzia (r4: 16) - dol nad miniaturami (od y 108)
        private const float PortRosterTop = 36f, PortPenGap = 16f, PortStatIn = 10f;
        private static float _portRosterDy;

        /// <summary>299r4 (R3-46): nazwa statku cala - pismo ROT kapitalikami zmniejszane do szerokosci kolumny (MaxWidth gry 225 j. -> kolumna minus
        /// pioro); ponizej 18 pkt - wezsze pismo Galahad. ScrollingTextWidget gry ucinal 'CRIMSON FA..' i przewijal tylko po najechaniu.</summary>
        private static void PortNameFitB(Scr624Ctx c, BrushWidget name, Brush b)
        {
            var tw = name as TextWidget;
            if (tw == null) return;
            // ScrollingTextWidget trzyma w Text wersje skrocona ('CRIMSON FA...') - pelna nazwa w ActualText
            string full = tw.Text;
            try { var pa = name.GetType().GetProperty("ActualText"); var v = pa != null ? pa.GetValue(name, null) as string : null; if (!string.IsNullOrEmpty(v)) full = v; } catch { }
            if (string.IsNullOrEmpty(full)) return;
            float avail = PortColW - 2f * PortStatIn - 29f - PortPenGap - 16f;   // kolumna - marginesy - pioro (29 j.) - odstep
            c.PutMember(name, "MaxWidth", avail);
            float bfs = b.FontSize > 0 ? b.FontSize : 26f;
            float fit = avail * 0.94f;   // zapas na odstepy liter (gra mierzy slowa z 0,25 odstepu)
            float w1 = TextUnitsW624(name, full) / bfs;
            if (w1 <= 0f) return;
            int fs = (int)Math.Floor(Math.Min(26f, fit / w1));
            if (fs < 18)
            {
                var g = PortFont();
                if (g != null)
                {
                    foreach (var st in b.Styles) if (st != null && !ReferenceEquals(st.Font, g)) st.Font = g;
                    w1 = TextUnitsW624(name, full) / bfs;
                    if (w1 > 0f) fs = (int)Math.Floor(Math.Min(26f, fit / w1));
                }
                if (fs < 14) fs = 14;
            }
            foreach (var st in b.Styles) if (st != null && st.FontSize != fs) st.FontSize = fs;
        }

        /// <summary>299r4 (R3-46): przycisk niszczacy B (btn_b_cancel_*: bordowa skora, mosiezna obwodka, jasny napis); false - brak grafiki.</summary>
        private static bool PortDestroyB(Scr624Ctx c, BrushWidget bw)
        {
            TaleWorlds.TwoDimension.Sprite n = c.A.Get("btn_b_cancel_normal");
            if (bw == null || n == null) return false;
            TaleWorlds.TwoDimension.Sprite h = c.A.Get("btn_b_cancel_hover") ?? n, p = c.A.Get("btn_b_cancel_pressed") ?? n, dis = c.A.Get("btn_parch_disabled") ?? n;
            var b = c.Own(bw);
            if (b == null) return false;
            Scr624Ctx.HideLayers(b, "Frame");
            Scr624Ctx.StyleStates(b, "Default", n, h, p, h, dis);
            foreach (var st in b.Styles) { var l = st != null ? st.GetLayer("Default") : null; if (l == null) continue; if (l.ColorFactor != 1f) l.ColorFactor = 1f; if (l.SaturationFactor != 0f) l.SaturationFactor = 0f; if (l.HueFactor != 0f) l.HueFactor = 0f; if (l.ValueFactor != 0f) l.ValueFactor = 0f; }
            _portSub.Clear();
            _portSub.AddRange(c.All(bw));
            for (int i = 0; i < _portSub.Count; i++)
            {
                var w = _portSub[i] as BrushWidget;
                if (w == null || ReferenceEquals(w, bw) || !(w is TextWidget || w is RichTextWidget)) continue;
                PortText(c, w, Ink624.Light, 0);
            }
            _portSub.Clear();
            return true;
        }

        /// <summary>Recenzja r3 (R2-59): tabliczka floty bez wlasciciela (Discard / 0 ships) - nazwa i liczba statkow w JEDNEJ linii, dol linii 16 j.
        /// nad dolem tabliczki. Uklad gry: pionowy ListPanel (nazwa 26 j. nad liczba 18 j., MarginBottom 22) - tu tylko przesuniecia PositionX/YOffset
        /// (z zapisem, przywracane): nazwa w lewo, liczba w prawo i w gore, srodki obu na wspolnej osi. Bez pomiaru szerokosci - uklad gry.</summary>
        private static void PortRosterOneLineB(Scr624Ctx c, Widget btn)
        {
            if (!Geom624.Ok) return;
            float k = c.K;
            for (int i = 0; i < btn.ChildCount; i++)
            {
                var lp = btn.GetChild(i) as ListPanel;
                if (lp == null || Scr624Ctx.IsOurs(lp) || lp.ChildCount < 2) continue;
                var nameLp = lp.GetChild(0) as ListPanel;
                var cnt = lp.GetChild(1) as TextWidget;
                if (nameLp == null || cnt == null || Scr624Ctx.BaseName(c.GameBrush(cnt)) != "Port.Roster.Button.Info.Text") continue;
                float wN = Geom624.SizeX(nameLp) * k;
                float wC = TextUnitsW624(cnt, cnt.Text);
                if (wN < 1f || wC < 1f) return;   // jeszcze bez ukladu - nastepny przeglad
                const float gap = 10f, nameH = 26f, cntH = 18f, wantBottom = 16f;
                float total = wN + gap + wC;
                float mb = c.Orig(lp, F624.MB);
                // os linii od dolu panelu: dol linii (wantBottom od dolu tabliczki) + polowa nazwy
                float axis = wantBottom - mb + nameH / 2f;
                c.Put(nameLp, F624.PX, (float)Math.Round((wN - total) / 2f));
                c.Put(nameLp, F624.PY, (float)Math.Round((cntH + nameH / 2f) - axis));
                c.Put(cnt, F624.PX, (float)Math.Round((total - wC) / 2f));
                c.Put(cnt, F624.PY, (float)Math.Round(cntH / 2f - axis));
                return;
            }
        }

        /// <summary>Sloty (ramka mosiadzu, wiersze listy przez RowWatcher), suwak slotow, tlo panelu ulepszen (lagodny wash zamiast czerni).</summary>
        private static void PortLeft(Scr624Ctx c, Widget left)
        {
            var slots = c.FindById(left, "SlotsInnerPanel");
            if (slots != null) c.Rows("port_slots", slots, _portSlotRow ?? (_portSlotRow = PortSlotRow));
            var sb = c.FindById(left, "SlotsScrollbar");
            if (sb != null)
            {
                for (int i = 0; i < sb.ChildCount; i++)
                {
                    var ch = sb.GetChild(i);
                    if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                    if (ch is BrushWidget) { var hb = c.Own((BrushWidget)ch); if (hb != null) Scr624Ctx.LayerColor(hb, "Default", Ink624.Gold); }
                    else c.PutCol(ch, PortTrack);
                }
            }
            var ubg = c.FindById(left, "UpgradesPanelBackgroundContainer");
            if (ubg != null)
            {
                for (int i = 0; i < ubg.ChildCount; i++)
                {
                    var ch = ubg.GetChild(i);
                    if (ch == null || ch is BrushWidget || Scr624Ctx.IsOurs(ch)) continue;
                    var s = c.OrigSprite(ch);
                    if (s != null && s.Name == "horizontal_gradient_divider_9")
                    {
                        c.PutCol(ch, PortWash);
                        // 299r4 (R3-46): panel czesci do zawartosci - pas tla gry ma staly 300 j. (r3: ok. 100 j. pustki z prawej przy 3 kolumnach czesci);
                        // szerokosc pasa = szerokosc siatki czesci - 16 j. (kontener tla: strzalka 30 + kreska 2 + pas), z pomiaru
                        var ui = PtB(c) ? c.FindById(left, "UpgradesInnerPanel") : null;
                        float iw = ui != null && Geom624.Ok ? Geom624.SizeX(ui) * c.K : 0f;
                        if (iw > 60f && iw < 900f) c.Put(ch, F624.SW, Math.Min(c.Orig(ch, F624.SW), (float)Math.Round(iw - 16f)));
                    }
                    else if (s != null && s.Name == "BlankWhiteSquare_9") c.PutCol(ch, PortOchre);           // pionowa kreska
                    else if (ch.ChildCount > 0)                                                               // strzalka (romb)
                    {
                        var d = ch.GetChild(0);
                        if (d != null && !(d is BrushWidget) && !Scr624Ctx.IsOurs(d)) c.PutCol(d, PortOchre);
                    }
                }
            }
        }

        private static void PortSlotRow(Scr624Ctx c, Widget row, int index)
        {
            if (c.A == null) return;
            _portSub.Clear();
            _portSub.AddRange(c.All(row));
            for (int i = 0; i < _portSub.Count; i++)
            {
                var w = _portSub[i] as BrushWidget;
                if (w == null) continue;
                if (Scr624Ctx.BaseName(c.GameBrush(w)) != "Port.Slot.Button.Frame") continue;
                var b = c.Own(w);
                if (b != null) Scr624Ctx.LayerColor(b, "Default", PortBrass);
            }
            _portSub.Clear();
        }

        /// <summary>Prawa kolumna: nazwa statku, podkreslenie, ikona edycji, statystyki (RowWatcher), Repair/RepairAll/SendToClan, reszta jasnych napisow.</summary>
        private static void PortRight(Scr624Ctx c, Widget right)
        {
            var name = c.FindById(right, "NameTextWidget") as BrushWidget;
            if (name != null)
            {
                bool gotB = PtB(c);
                var b = PortText(c, name, Ink624.Text, gotB ? 26 : 30);
                if (b != null && gotB) NoHalo624(b);
                if (b != null)
                {
                    var f = gotB ? (PortFontB() ?? PortFont()) : PortFont();
                    if (f != null) foreach (var st in b.Styles) if (st != null && !ReferenceEquals(st.Font, f)) st.Font = f;
                    if (gotB) PortNameFitB(c, name, b);
                }
            }
            else c.Miss("NameTextWidget (nazwa statku)");
            var ul = c.FindByBrush(right, "Port.Ship.Name.Underline") as BrushWidget;
            if (ul != null) { var b = c.Own(ul); if (b != null) Scr624Ctx.LayerColor(b, "Default", c.A != null && c.A.Style == StylB299.Style ? PortBrass : Ink624.Gold); }   // 299 recenzja: B - mosiadz na pergaminie (Gold B = jasny akcent suwaka na torze); styl 1 jak dotad
            var ed = c.FindByBrush(right, "Kingdom.Name.Edit.Icon") as BrushWidget;
            if (ed != null) { var b = c.Own(ed); if (b != null) Scr624Ctx.LayerColor(b, "Default", Ink624.Desc); }
            // 299r4 (R3-46): pioro osobno, 16 j. od konca nazwy (gra: MarginLeft 5 - r3 nachodzilo na ostatnia litere)
            // 299r5 (R4-50: zdjecie - pioro 8-10 j. od tytulu przy ML 16): pole nazwy konczy sie ok. 7 j. przed koncem liter (odstep liter gry) - ML 24
            if (ed != null && PtB(c) && ed.ParentWidget != null) c.Put(ed.ParentWidget, F624.ML, Math.Max(c.Orig(ed.ParentWidget, F624.ML), PortPenGap + 8f));

            var stats = c.FindById(right, "ShipStats");
            if (stats != null)
            {
                // 299r4 (R3-46): tabela 24 j. od ramy (r3: 15 j.) - wiersze o PortStatIn wezej z obu stron
                if (PtB(c)) { c.Put(stats, F624.ML, Math.Max(c.Orig(stats, F624.ML), PortStatIn)); c.Put(stats, F624.MR, Math.Max(c.Orig(stats, F624.MR), PortStatIn)); }
                c.Rows("port_stats", stats, _portStatRow ?? (_portStatRow = PortStatRow));
            }
            else c.Miss("ShipStats");

            var ab = c.FindById(right, "ActionButtons");
            if (ab != null)
            {
                foreach (var bn in PortSideBrushes)
                {
                    _portList.Clear();
                    c.FindAllByBrush(ab, bn, _portList);
                    for (int i = 0; i < _portList.Count; i++)
                        if (!(PtB(c) && PortSideB(c, _portList[i] as BrushWidget))) PortButton(c, _portList[i] as BrushWidget, "port/btn_side", true);
                }
                _portList.Clear();
            }
            c.InkPass(right);   // reszta jasnych napisow na pergaminie (siatka bezpieczenstwa: nowe napisy NavalDLC)
        }

        /// <summary>299r5 (R4-50: Repair / Send to Clan napis #b89a70 na skorze 2,5:1): przycisk wtorny B jak Cancel pasa akcji (postac/kit_cancel:
        /// skora, mosiezny rant 2 j.), napis #ead6a2 pismem B, nieaktywny - przygaszona skora z napisem #8a7656 (ok. 3,2:1); dymek gry zostaje
        /// (HintWidget przycisku). false - brak grafiki (stary wyglad).</summary>
        private static bool PortSideB(Scr624Ctx c, BrushWidget bw)
        {
            if (bw == null || !KitOwns(c)) return false;
            var a = c.A;
            TaleWorlds.TwoDimension.Sprite n = a.Get("postac/kit_cancel");
            if (n == null) return false;
            var b = c.Own(bw);
            if (b == null) return false;
            BarPlate(b, n, a.Get("postac/kit_cancel_h") ?? n, a.Get("postac/kit_cancel_p") ?? n, a.Get("postac/kit_cancel_d") ?? n);
            _portSub.Clear();
            _portSub.AddRange(c.All(bw));
            for (int i = 0; i < _portSub.Count; i++)
            {
                var w = _portSub[i] as BrushWidget;
                if (w == null || ReferenceEquals(w, bw) || !(w is TextWidget || w is RichTextWidget)) continue;
                var tb = c.Own(w);
                if (tb == null) continue;
                Scr624Ctx.Ink(tb, KitText, 0);
                ChBSerif(tb);
                foreach (var st in tb.Styles)
                {
                    if (st == null) continue;
                    if (st.Name == "Disabled") { if (st.FontColor != KitTextOff) st.FontColor = KitTextOff; if (st.TextAlphaFactor < 1f) st.TextAlphaFactor = 1f; }
                    st.TextGlowRadius = 0f; st.TextBlur = 0f; st.TextOutlineAmount = 0f;
                    st.TextShadowOffset = st.Name == "Disabled" ? 0f : 1f;
                }
            }
            _portSub.Clear();
            return true;
        }

        private static readonly string[] PortSideBrushes = { "Port.Repair.Button", "Port.RepairAll.Button", "Port.SendToClan.Button" };

        private static void PortStatRow(Scr624Ctx c, Widget row, int index)
        {
            if (c.A == null) return;
            if (!(row is BrushWidget))
            {
                var alt = c.A.Get("row_alt");
                if (alt != null) c.PutSpr(row, (index & 1) == 1 ? alt : c.OrigSprite(row));
            }
            for (int k = 0; k < row.ChildCount; k++)
            {
                var w = row.GetChild(k) as BrushWidget;
                if (w == null || !(w is TextWidget)) continue;
                string n = Scr624Ctx.BaseName(c.GameBrush(w));
                bool tb = c.A != null && c.A.Get("party/hdr") != null && c.A.Style == StylB299.Style;
                // 299r4 (R3-46): kolumny 55/45 szerokosci tabeli (kolumna 340 - 2 x PortStatIn), odstep 12 j. miedzy nazwa a wartoscia
                if (n == "Port.Ship.Stat.Name.Text") { PortText(c, w, Ink624.Desc, 22); c.Put(w, F624.SW, tb ? (float)Math.Round((PortColW - 2f * PortStatIn) * 0.55f) - 6f : 180f); }
                else if (n == "Port.Ship.Stat.Value.Text") { PortText(c, w, Ink624.Text, 22); if (tb) c.Put(w, F624.ML, Math.Max(c.Orig(w, F624.ML), 6f)); }
                else if (n == "Port.Ship.Stat.BonusValue.Text")
                {
                    var b = c.Own(w);
                    if (b == null) continue;
                    foreach (var st in b.Styles)
                    {
                        if (st == null) continue;
                        var col = st.Name == "Positive" ? Ink624.Green : st.Name == "Negative" ? Ink624.Rubric : Ink624.Text;
                        if (st.FontColor != col) st.FontColor = col;
                        if (st.FontSize != 22) st.FontSize = 22;
                        if (st.TextOutlineAmount != 0f) st.TextOutlineAmount = 0f;
                        if (st.TextGlowRadius != 0f) st.TextGlowRadius = 0f;
                    }
                }
            }
        }

        /// <summary>Dymek czesci: papier tip_paper w DimensionSyncWidget ramy (miedzy tlem gry a rama, MarginTop 6 - wstega koloru poziomu z tla gry),
        /// naglowki atramentem, wiersze wlasciwosci (RowWatcher - tworzone przy kazdym najechaniu) definicja #4A3520 / wartosc #2B1D12.</summary>
        private static void PortTooltip(Scr624Ctx c, Widget insp)
        {
            if (insp == null) { c.Miss("InspectionPanel (dymek czesci)"); return; }
            var fds = c.FindById(insp, "FrameDimensionSyncWidget");
            // alfa = biezaca alfa dymku (PortPieceInspectionWidget co klatke SetGlobalAlphaRecursively; 1 przy ukrytym dymku = papier mignalby sam)
            bool tipB = PtB(c) && c.A.Get("party/img_well") != null;
            if (fds != null && !(fds is ListPanel))
            {
                // 299r4 (R3-47): w stylu B rama B (zelazo + mosiadz, pergamin w srodku) zamiast papieru bez ramy; rama gry ukryta
                c.RemoveBg(tipB ? "port_tip" : "port_tip_b");
                // (wstega koloru poziomu czesci - tlo gry - zostaje 6 j. nad rama, jak dotad nad papierem)
                c.InsertBg(fds, tipB ? "port_tip_b" : "port_tip", tipB ? "frame_b_plain" : "tip_paper", 0f, 6f, 0f, 0f, insp.AlphaFactor, 1);
                if (tipB)
                {
                    _portList.Clear();
                    c.FindAllByBrush(fds, "Port.ShipPiece.Tooltip.Frame", _portList);
                    c.FindAllByBrush(fds, "Port.ShipPiece.Tooltip.Frame.Bottom", _portList);
                    for (int i = 0; i < _portList.Count; i++) { var fb = c.Own(_portList[i] as BrushWidget); if (fb != null) Scr624Ctx.HideLayers(fb); }
                    _portList.Clear();
                    // recenzja r4 pkt 9 (R3-47): kotwice w gornych rogach ramy (przy tytule czesci), alfa dymku
                    PortTipAnchor(c, fds, "port_tip_anc_l", true, insp.AlphaFactor);
                    PortTipAnchor(c, fds, "port_tip_anc_r", false, insp.AlphaFactor);
                }
            }
            else c.Miss("FrameDimensionSyncWidget dymku czesci");
            if (tipB)
            {
                // obraz czesci na wglebionej skorze (gra: jasnoniebieskie tlo miniatury) w ramce mosieznej; szara ramka gry ukryta
                var thb = c.FindByBrush(insp, "Port.ShipPiece.Tooltip.Thumbnail.Background") as BrushWidget;
                if (thb != null)
                {
                    var tb = c.Own(thb);
                    if (tb != null) Scr624Ctx.HideLayers(tb);
                    c.InsertBg(thb, "port_tip_well", "party/img_well", 0f, 0f, 0f, 0f, 1f, 0);
                    for (int i = 0; i < thb.ChildCount; i++)
                    {
                        var ch = thb.GetChild(i);
                        if (ch == null || ch is BrushWidget || Scr624Ctx.IsOurs(ch)) continue;
                        var sp = c.OrigSprite(ch);
                        if (sp != null && sp.Name == "rounded_frame_9") c.PutVis(ch, false);
                    }
                    c.InsertBg(thb, "port_tip_rim", "party/thumb_rim", 0f, 0f, 0f, 0f, 1f, thb.ChildCount);
                }
                _portInsp = insp;
            }
            _portList.Clear();
            c.FindAllByBrush(insp, "Port.ShipPiece.Stat.Header.Text", _portList);
            for (int i = 0; i < _portList.Count; i++) PortText(c, _portList[i] as BrushWidget, Ink624.Text, 0);
            _portList.Clear();
            var props = c.FindByType(insp, "PortPieceTooltipPropertiesListPanel");
            if (props != null) c.Rows("port_tip", props, _portTipRow ?? (_portTipRow = PortTipRow));
        }

        private static void PortTipRow(Scr624Ctx c, Widget row, int index)
        {
            if (c.A == null) return;
            for (int k = 0; k < row.ChildCount; k++)
            {
                var w = row.GetChild(k) as BrushWidget;
                if (w == null || !(w is TextWidget || w is RichTextWidget)) continue;
                string n = Scr624Ctx.BaseName(c.GameBrush(w));
                PortText(c, w, n == "Port.ShipPiece.Stat.Definition.Text" ? Ink624.Desc : Ink624.Text, 0);
            }
        }

        /// <summary>Przycisk portu: warstwa Default = nasz obrazek (bialy kolor warstwy - kolor daje obrazek), rama gry ukryta; stany przez ColorFactor gry.
        /// ink - napisy przycisku atramentem (tabliczka jasna); Buy/Sell - napis jasny jak w grze (wosk ciemny).</summary>
        private static void PortButton(Scr624Ctx c, BrushWidget bw, string art, bool ink)
        {
            if (bw == null) return;
            var s = c.A.Get(art);
            if (s == null) { c.Miss("obrazek '" + art + "'"); return; }
            var b = c.Own(bw);
            if (b == null) return;
            Scr624Ctx.LayerSprite(b, "Default", s, true);
            Scr624Ctx.HideLayers(b, "Frame");
            // 624z: przycisk wylaczony (Send to Clan statku flagowego) - styl Disabled gry (0,7 / SaturationFactor -60) robil szary prostokat
            // z szarym napisem; teraz wyblakla tabliczka i napis wyblaklym atramentem (nadal widac, ze nieczynny)
            PortFactor(b, "Disabled", 0.82f); PortUnsat(b);
            if (!ink) return;
            _portSub.Clear();
            _portSub.AddRange(c.All(bw));
            for (int i = 0; i < _portSub.Count; i++)
            {
                var w = _portSub[i] as BrushWidget;
                if (w == null || ReferenceEquals(w, bw) || !(w is TextWidget || w is RichTextWidget)) continue;
                var tb = PortText(c, w, Ink624.Text, 0);
                var ds = tb != null ? tb.GetStyle("Disabled") : null;
                if (ds != null)
                {
                    if (ds.FontColor != Ink624.Faded) ds.FontColor = Ink624.Faded;
                    if (ds.TextAlphaFactor < 0.85f) ds.TextAlphaFactor = 0.85f;
                }
            }
            _portSub.Clear();
        }

        /// <summary>Napis: wlasny klon, kolor we wszystkich stylach (size &gt; 0 - rozmiar), bez obrysu i poswiaty (czarny obrys gry na pergaminie brudzi).</summary>
        private static Brush PortText(Scr624Ctx c, BrushWidget w, Color col, int size)
        {
            if (w == null) return null;
            var b = c.Own(w);
            if (b == null) return null;
            Scr624Ctx.Ink(b, col, size);
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                if (st.TextOutlineAmount != 0f) st.TextOutlineAmount = 0f;
                if (st.TextGlowRadius != 0f) st.TextGlowRadius = 0f;
            }
            return b;
        }

        /// <summary>Warstwa Default w kazdym stylu bez odbarwienia gry (SaturationFactor 0) - nasz obrazek ma wlasne kolory.</summary>
        private static void PortUnsat(Brush b)
        {
            foreach (var st in b.Styles)
            {
                var l = st != null ? st.GetLayer("Default") : null;
                if (l != null && l.SaturationFactor != 0f) l.SaturationFactor = 0f;
            }
        }

        private static void PortFactor(Brush b, string style, float f)
        {
            var st = b.GetStyle(style);
            var l = st != null ? st.GetLayer("Default") : null;
            if (l != null && l.ColorFactor != f) l.ColorFactor = f;
        }

        private static TaleWorlds.TwoDimension.Font PortFont()
        {
            if (_portFontTried) return _portFont;
            _portFontTried = true;
            try { _portFont = UIResourceManager.FontFactory != null ? UIResourceManager.FontFactory.GetFont("Galahad") : null; }
            catch { _portFont = null; }
            if (_portFont == null) Log.Info(P + "port: czcionki Galahad brak - nazwa statku w czcionce gry.");
            return _portFont;
        }

        // ------------------------------------------------------------ co klatke: alfa naszych tel w korzeniu (PortScreenWidget przyciemnia panele
        // do 0,2 przy sterowaniu kamera - SetGlobalAlphaRecursively na TopPanel/LeftPanel/RightPanel/BottomPanel)

        static partial void TickPort624(Scr624Ctx c)
        {
            PortAlpha(_portColR, _portRight);
            PortAlpha(_portArras, _portTop);
            // 299r3 (R2-58): pas Cancel/Confirm stale nad paskiem - gra/animacja zmienila margines miedzy przegladami: od razu z powrotem
            var cl = _portClose;
            if (cl != null && cl.ParentWidget != null && _portCloseMB > 0f)
            {
                if (cl.MarginBottom < _portCloseMB - 0.5f) cl.MarginBottom = _portCloseMB;
                if (cl.PositionYOffset > _portClosePY + 0.5f) cl.PositionYOffset = _portClosePY;   // recenzja r3 pkt 2: takze przesuniecie w dol
            }
            PortTipBelowB(c);
            // 299r5 (R4-50): rama wyboru miniatury wedlug stanu przycisku statku
            // 299r5b (recenzja): alfa ramy = alfa miniatury (gra przygasza panele przy ruchu kamery), martwe wpisy (miniatura zdjeta) wypadaja
            _portSelGone.Clear();
            foreach (var kv in _portSel)
            {
                var fw0 = kv.Key != null ? kv.Key.ParentWidget : null;
                if (fw0 == null || kv.Value == null || kv.Value.ParentWidget == null) { _portSelGone.Add(kv.Key); continue; }
                float al = kv.Value.IsSelected ? fw0.AlphaFactor : 0f;
                if (kv.Key.AlphaFactor != al) kv.Key.AlphaFactor = al;
            }
            for (int i = 0; i < _portSelGone.Count; i++) _portSel.Remove(_portSelGone[i]);
            _portSelGone.Clear();
            var up = _portUpg;
            bool uv = up != null && up.IsVisible;
            if (up != null && uv != _portUpgVis) { _portUpgVis = uv; c.Resweep = true; }   // lewy panel rozwiniety/zwiniety - wysokosc paska od razu
        }

        private static void PortAlpha(Widget ours, Widget from)
        {
            if (ours == null || from == null || ours.ParentWidget == null) return;
            float a = from.AlphaFactor;
            if (ours.AlphaFactor != a) ours.AlphaFactor = a;
        }

        // ------------------------------------------------------------ 299r3: styl B (krytyka R2-58, R2-59), grafika party/ (tools/stylB/ekrany_party.py)

        private const float PortArrasB = 96f;   // pas skory pod tabliczkami flot (miniatury statkow od ok. 110 j. leza na niebie)
        private static Widget _portClose, _portUpg;
        private static float _portCloseMB, _portClosePY, _portColB;
        private static bool _portUpgVis;
        private static TaleWorlds.TwoDimension.Font _portFontB;
        private static bool _portFontBTried;
        private static readonly Color PortFrameN = Color.ConvertStringToColor("#8A6A2EFF");
        private static readonly Color PortFrameH = Color.ConvertStringToColor("#C9A04EFF");
        private static readonly Color PortFrameS = Color.ConvertStringToColor("#F0D48AFF");

        /// <summary>Uklad B (bez czekania na koniec animacji wejscia): pas Cancel/Reset/Confirm 16 j. nad paskiem i nie nizej niz 120 j. od dolu
        /// (1080p: dol &lt;= y 960) w obu stanach lewego panelu; lewy pasek slotow wysokosci zawartosci (dol &gt;= 16 j. nad paskiem); Discard 16 j. pod
        /// Send to Clan (pod prawa kolumna), koszt pod Discard, nad klawiszami kamery.</summary>
        private static void PortPlaceB(Scr624Ctx c, Widget scr)
        {
            // recenzja r3 pkt 2 (R2-58): bez pomiaru (Geom624, linia, wysokosc ekranu) pas Cancel/Confirm i tak nad paskiem - staly zapas 120 j.
            // (wczesniej cichy return: przy zwinietym lewym panelu pas zostawal w miejscu gry, pod paskiem mapy)
            if (!Geom624.Ok || c.Line <= 0f || !PortLineOk(c)) { c.Miss("pomiar ukladu portu (Geom624/linia) - pas Cancel/Confirm na stalym zapasie 120 j."); PortCloseFallbackB(c, scr); return; }
            float k = c.K, H = c.ScreenHU;
            if (H < 400f) { c.Miss("wysokosc ekranu portu - pas Cancel/Confirm na stalym zapasie 120 j."); PortCloseFallbackB(c, scr); return; }
            // 299r5 (R4-46 REGRESJA): pas Cancel/Confirm nalezy do komponentu Kit (ta sama Y co na innych ekranach 624, dol 22 j. nad krawedzia)
            // - port go NIE przestawia (r4: MarginBottom portu 120 j. + wymuszanie co klatke w TickPort624 dawaly pas na y 910-955)
            var close = KitOwns(c) ? null : PortCloseB(c, scr);
            if (KitOwns(c)) { _portClose = null; _portCloseMB = 0f; }
            if (close != null)
            {
                // min. 16 j. nad paskiem (krytyka R2-58) i nie nizej niz 120 j. od dolu (1080p: dol <= y 960)
                float want = Math.Max(c.Orig(close, F624.MB), Math.Max(c.Line + 16f, Math.Max(PortCloseMinB, (float)Math.Round(H * 0.1112f))));
                PortCloseSet(c, close, want);
            }
            var left = c.FindById(scr, "LeftPanel");
            if (left != null)
            {
                var slots = c.FindById(left, "SlotsInnerPanel");
                float ch = slots != null && Geom624.SizeY(slots) >= 1f ? Geom624.SizeY(slots) * k + 10f : 0f;
                var upg = c.FindById(left, "UpgradesPanel");
                _portUpg = upg;
                if (upg != null && upg.IsVisible)
                {
                    var ui = c.FindById(upg, "UpgradesInnerPanel");
                    if (ui != null && Geom624.SizeY(ui) >= 1f) ch = Math.Max(ch, Geom624.SizeY(ui) * k + 10f);
                }
                if (ch > 20f)
                {
                    float mb = Math.Max(c.Line + 16f, (float)Math.Floor(H - left.MarginTop - ch - 24f));
                    c.Put(left, F624.MB, Math.Max(c.Orig(left, F624.MB), mb));
                    c.WatchClear("LeftPanel", left);
                }
            }
            var right = c.FindById(scr, "RightPanel");
            var bottom = c.FindById(scr, "BottomPanel");
            var mab = bottom != null ? c.FindById(bottom, "MainActionButtons") : null;
            var cost = bottom != null ? c.FindById(bottom, "TotalCost") : null;
            if (right == null || mab == null || Geom624.SizeY(right) < 1f) return;
            float rBottom = (Geom624.PosY(right) + Geom624.SizeY(right)) * k;
            float mh = Math.Max(Geom624.SizeY(mab) * k, 56f);
            bool cv = cost != null && cost.IsVisible && Geom624.SizeY(cost) >= 1f;
            float chh = cv ? Geom624.SizeY(cost) * k : 0f;
            float camTop = PortCamTop(c, PortCamera(scr));
            float minMB = Math.Max(c.Line + 24f, camTop + 8f) + (cv ? chh + 8f : 0f);
            float mabMB = (float)Math.Round(Math.Max(minMB, H - (rBottom + 16f) - mh));
            c.Put(mab, F624.MB, mabMB);
            c.WatchClear("MainActionButtons", mab);
            if (cost != null)
            {
                float w = Geom624.SizeX(cost) * k, mw = mab.SuggestedWidth > 1f ? mab.SuggestedWidth : 300f;
                c.PutHA(cost, HorizontalAlignment.Right);
                c.Put(cost, F624.MR, (float)Math.Round(PortColMR + Math.Max(0f, (PortColW - mab.SuggestedWidth) / 2f) + Math.Max(0f, (mw - w) / 2f)));
                c.Put(cost, F624.MB, (float)Math.Round(mabMB - chh - 8f));
                c.WatchClear("TotalCost", cost);
            }
            _portColB = (cv ? mabMB - chh - 8f : mabMB) - 16f;
        }

        private const float PortCloseMinB = 120f;

        /// <summary>Pas Cancel/Reset/Confirm portu: najpierw w drzewie ekranu (TripleDialogCloseButtons jest dzieckiem PortScreenWidget), potem w korzeniu.</summary>
        private static Widget PortCloseB(Scr624Ctx c, Widget scr)
        {
            return (scr != null ? FindCloseButtons(c, scr) : null) ?? FindCloseButtons(c, c.Root);
        }

        private static void PortCloseSet(Scr624Ctx c, Widget close, float want)
        {
            c.Put(close, F624.MB, want);
            // pas lezy na dole ekranu (PositionYOffset gry 0) - przesuniecie w dol (animacja/inny mod) cofane w TickPort624
            c.Put(close, F624.PY, Math.Min(0f, c.Orig(close, F624.PY)));
            _portClose = close; _portCloseMB = want; _portClosePY = Math.Min(0f, c.Orig(close, F624.PY));
            c.WatchClear("przyciski zamkniecia", close);
        }

        /// <summary>Bez pomiaru ukladu: pas zamkniecia max(gra, linia + 16, 120 j.) - linia tylko, gdy w rozsadnym zakresie.</summary>
        private static void PortCloseFallbackB(Scr624Ctx c, Widget scr)
        {
            if (KitOwns(c)) { _portClose = null; _portCloseMB = 0f; return; }   // 299r5 (R4-46): pas Kit - polozenie komponentu
            var close = PortCloseB(c, scr);
            if (close == null) { c.Miss("przyciski zamkniecia portu"); return; }
            float line = c.Line > 0f && c.Line < 400f ? c.Line + 16f : 0f;
            PortCloseSet(c, close, Math.Max(c.Orig(close, F624.MB), Math.Max(line, PortCloseMinB)));
        }

        /// <summary>R2-59: ramki miniatur statkow w mosiadzu (stany: zwykly / najechany / wybrany), klawisze W/A/S/D na mosieznych plakietkach.</summary>
        private static void PortExtrasB(Scr624Ctx c, Widget scr)
        {
            _portList.Clear();
            c.FindAllByBrush(scr, "Port.Ship.Image.Frame", _portList);
            c.FindAllByBrush(scr, "Port.Ship.Image.Frame.FullHealth", _portList);
            for (int i = 0; i < _portList.Count; i++)
            {
                var fw = _portList[i] as BrushWidget;
                var b = c.Own(fw);
                if (b == null) continue;
                // 299r4 (R3-46): ramka zelazo + mosiadz (9 wycinkow) NAD ramka gry - ramka gry zostaje pod spodem jako poswiata stanu (najechany/wybrany)
                string rk;
                if (!_portRimKeys.TryGetValue(fw, out rk)) { rk = "port_rim" + (++_portRimSeq); _portRimKeys[fw] = rk; }
                c.InsertBg(fw, rk, "party/thumb_rim", 0f, 0f, 0f, 0f, 1f, fw.ChildCount);
                // 299r5 (R4-50: wybrana miniatura bez wyroznienia - poswiata ramki gry pod ramka B): mosiezna rama 3 j. NAD ramka B,
                // widoczna tylko przy wybranym statku (ShipButton.IsSelected; TickPort624 co klatke)
                var shipBtn = fw.ParentWidget as ButtonWidget;
                if (shipBtn != null && c.A.Get("postac/sel_rim3") != null)
                {
                    var sel = c.InsertBg(fw, rk + "_s", "postac/sel_rim3", -1f, -1f, -1f, -1f, shipBtn.IsSelected ? 1f : 0f, fw.ChildCount);
                    if (sel != null) { sel.DoNotAcceptEvents = true; _portSel[sel] = shipBtn; }
                }
                // podpis klasy (Port.Ship.Tuple.HullName.Text, gra: 20 j. POD miniatura - na niebie / pod panelem czesci) w miniaturze nad nazwa
                if (shipBtn != null)
                    for (int k = 0; k < shipBtn.ChildCount; k++)
                    {
                        var hw = shipBtn.GetChild(k) as TextWidget;
                        if (hw == null || Scr624Ctx.IsOurs(hw) || Scr624Ctx.BaseName(c.GameBrush(hw)) != "Port.Ship.Tuple.HullName.Text") continue;
                        // 299r5b (recenzja: PY -32 = dol-32..dol-14 na nazwie statku dol-32..dol-10): podpis NAD nazwa (dol-54..dol-36, 4 j. odstepu)
                        c.Put(hw, F624.PY, -54f);
                        c.Put(hw, F624.SH, 18f);
                        var hb = c.Own(hw);
                        if (hb != null)
                            foreach (var st in hb.Styles)
                            {
                                if (st == null) continue;
                                if (st.FontSize != 15) st.FontSize = 15;
                                if (st.FontColor != KitText) st.FontColor = KitText;
                                st.TextOutlineAmount = 0.1f; st.TextOutlineColor = new Color(0f, 0f, 0f, 1f); st.TextGlowRadius = 0f;
                            }
                    }
                foreach (var l in b.Layers) if (l != null) l.Color = PortFrameN;
                foreach (var st in b.Styles)
                {
                    if (st == null) continue;
                    var col = st.Name == "Hovered" ? PortFrameH : st.Name == "Selected" || st.Name == "Pressed" ? PortFrameS : PortFrameN;
                    foreach (var l in st.GetLayers()) if (l != null && l.Color != col) l.Color = col;
                }
            }
            _portList.Clear();
            var cam = PortCamera(scr);
            if (cam == null) return;
            _portSub.Clear();
            _portSub.AddRange(c.All(cam));
            // 299r4 (R3-46): klawisze W/A/S/D mosiezne - obrazek klawisza gry (jasny z ciemna litera) razy mosiadz srednio-ciemny (r3: #D9B464 dawal
            // prawie biale plakietki); litera zostaje ciemna
            for (int i = 0; i < _portSub.Count; i++)
            {
                var kw = _portSub[i];
                if (kw == null || Scr624Ctx.IsOurs(kw) || !Scr624Ctx.IsType(kw.GetType(), "InputKeyVisualWidget")) continue;
                c.PutCol(kw, PortKeyBrass);
                // recenzja r4 pkt 9 (R3-46): plakietka - mosiezna obwodka (thumb_rim, srodek przezroczysty, 9 wycinkow) NAD obrazkiem klawisza,
                // na krawedzi klawisza (pole 50 j., klawisz ok. 22 j.; rodzice to ListPanel - tlo-rodzenstwo niemozliwe, dziecko rysuje sie nad klawiszem)
                string kk;
                if (!_portRimKeys.TryGetValue(kw, out kk)) { kk = "port_key" + (++_portRimSeq); _portRimKeys[kw] = kk; }
                var rim = c.InsertBg(kw, kk, "party/thumb_rim", PortKeyInset, PortKeyInset, PortKeyInset, PortKeyInset, 1f, kw.ChildCount);
                if (rim != null) rim.DoNotAcceptEvents = true;
            }
            _portSub.Clear();
        }

        private static readonly Color PortKeyBrass = Color.ConvertStringToColor("#B08A3EFF");
        private const float PortKeyInset = 13f;   // klawisz gry ok. 22 j. na srodku pola 50 j. (zdjecie r3 port-dymek) - obwodka 24 j. tuz na jego krawedzi
        private static readonly Dictionary<Widget, string> _portRimKeys = new Dictionary<Widget, string>();
        private static readonly Dictionary<Widget, ButtonWidget> _portSel = new Dictionary<Widget, ButtonWidget>();
        private static readonly List<Widget> _portSelGone = new List<Widget>();
        private static int _portRimSeq;

        /// <summary>R2-59: nazwa statku kapitalikami - pismo ROT "Game of Thrones" (same wersaliki), atrament #24180c bez konturu.</summary>
        private static TaleWorlds.TwoDimension.Font PortFontB()
        {
            if (_portFontBTried) return _portFontB;
            _portFontBTried = true;
            try { _portFontB = UIResourceManager.FontFactory != null ? UIResourceManager.FontFactory.GetFont("Game of Thrones") : null; }
            catch { _portFontB = null; }
            if (_portFontB == null) Log.Info(P + "port: czcionki 'Game of Thrones' (ROT) brak - nazwa statku w Galahad.");
            return _portFontB;
        }

        /// <summary>299r4 (R3-47): dymek czesci nie nachodzi na karuzele statkow - gorna krawedz co najmniej 12 j. pod dolem TopPanel (MarginTop
        /// dymku z zapisem; gra ustawia jego polozenie przesunieciami, margines dodaje sie do nich). Co klatke, tylko gdy dymek widoczny.</summary>
        private static void PortTipBelowB(Scr624Ctx c)
        {
            var insp = _portInsp;
            var top = _portTop;
            if (insp == null || top == null || insp.ParentWidget == null || !Geom624.Ok || !insp.IsVisible || insp.AlphaFactor < 0.01f) return;
            if (Geom624.SizeY(top) < 1f || Geom624.SizeY(insp) < 1f) return;
            float k = c.K;
            float limit = (Geom624.PosY(top) + Geom624.SizeY(top)) * k + 12f;
            float cur = insp.MarginTop - c.Orig(insp, F624.MT);
            float top0 = Geom624.PosY(insp) * k - cur;
            float want = (float)Math.Ceiling(Math.Max(0f, limit - top0));
            // recenzja r4 pkt 9: dol dymku najwyzej 8 j. nad linia dolnego paska (wysoki dymek przy nizszej karuzeli nie wjezdza pod pasek) -
            // przy braku miejsca dymek zostaje wyzej (moze dotknac karuzeli; lepsze niz ucieta tresc)
            float scrH = c.ScreenHU;
            if (scrH > 100f)
            {
                float bottomMax = scrH - Math.Max(c.Line, 0f) - 8f;
                float room = bottomMax - (top0 + Geom624.SizeY(insp) * k);
                if (want > room) want = (float)Math.Floor(Math.Max(0f, room));
            }
            if (Math.Abs(want - cur) > 0.5f) c.Put(insp, F624.MT, c.Orig(insp, F624.MT) + want);
        }

        private static Widget _portInsp;

        private const float PortAncSize = 22f, PortAncSide = 9f, PortAncTop = 14f;   // rama od 6 j.; kotwica 8 j. pod jej gora, 9 j. od boku

        private static void PortTipAnchor(Scr624Ctx c, Widget fds, string key, bool left, float alpha)
        {
            if (c.A.Get("party/tip_anchor") == null) return;
            var w = c.InsertBg(fds, key, "party/tip_anchor", left ? PortAncSide : 0f, PortAncTop, left ? 0f : PortAncSide, 0f, alpha, fds.ChildCount);
            if (w == null) return;
            if (w.WidthSizePolicy != SizePolicy.Fixed) w.WidthSizePolicy = SizePolicy.Fixed;
            if (w.HeightSizePolicy != SizePolicy.Fixed) w.HeightSizePolicy = SizePolicy.Fixed;
            if (w.SuggestedWidth != PortAncSize) w.SuggestedWidth = PortAncSize;
            if (w.SuggestedHeight != PortAncSize) w.SuggestedHeight = PortAncSize;
            var ha = left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            if (w.HorizontalAlignment != ha) w.HorizontalAlignment = ha;
            if (w.VerticalAlignment != VerticalAlignment.Top) w.VerticalAlignment = VerticalAlignment.Top;
        }

        static partial void ForgetPort624(Scr624Ctx c)
        {
            _portInsp = null; _portRosterDy = 0f; _portRimKeys.Clear(); _portSel.Clear();
            // wartosci stanow VisualDefinition klawiszy kamery z powrotem (i biezacy MarginBottom wedlug stanu, gdy widzet zyje)
            if (_portCamMB.Count > 0)
            {
                float back = -1f;
                foreach (var kv in _portCamMB)
                {
                    try
                    {
                        if (kv.Key.MarginBottom != kv.Value) kv.Key.MarginBottom = kv.Value;
                        if (_portCam != null && kv.Key.State == _portCam.CurrentState) back = kv.Value;
                    }
                    catch { }
                }
                try { if (_portCam != null && back >= 0f && _portCam.MarginBottom != back) _portCam.MarginBottom = back; } catch { }
                _portCamMB.Clear();
            }
            _portCam = null;
            _portClose = null; _portCloseMB = 0f; _portClosePY = 0f; _portUpg = null; _portUpgVis = false; _portColB = 0f;
            _portColR = null; _portRight = null; _portArras = null; _portTop = null;
            _portList.Clear(); _portSub.Clear();
        }
    }
}
