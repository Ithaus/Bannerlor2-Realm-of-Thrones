using System;
using System.Collections;
using System.Reflection;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 623s3 - KARTY NA SRODKU POD GORNA NAKLADKA I NAD NAPISEM PAUSED.
    /// 1. CentreBox623: kazda karta na srodku (Card5 - sklepy, ksiegi, bank, dlugi, decyzje, okienka, lup, przeglad armii; karta menu "na srodku" CampMenuCard619)
    ///    zaczyna sie 6 jednostek pod PRAWDZIWYM dolem gornej nakladki menu (warstwa "MapMenuOverlay" ekranu mapy: pasek osady, notable, pasek wojska, pasek
    ///    spotkania - takze w stylu 623p). Pomiar: widoczne widgety z obrazkiem albo napisem w gornych 260 jednostkach (suma Top po rodzicach / CustomScale -
    ///    jak MapChatLog.U), najwyzej co 0,25 s. Dol karty zostaje jak u karty po lewej (114,5 + 891 = 1005,5), wiec karta jest tylko o tyle nizsza, ile
    ///    zajmuje nakladka. Bez nakladki (mapa, misja) - rozmiar karty po lewej bez zmian; nakladka bez pomiaru - jak 623o (825 od 180,5).
    ///    Wczesniej (623o) karty Card5 braly geometrie menu (891 od 114,5) takze przy nakladce osady - gora karty wchodzila na imiona notabli i pasek wojska
    ///    (zdjecia at-623r karta5-sklep-*, -ksiega-*: "Alios the / ...onmonger"), a karta menu na srodku stala na sztywno od 180,5 (30 jednostek przerwy).
    /// 2. PausedText623: napis gry PAUSED (MapBar.xml, pedzel Map.Paused.Text, 150 nad dolem ekranu - warstwa paska mapy NAD warstwa menu) wypadal na dolne
    ///    opcje karty menu na srodku (zdjecie karta5-menu-srodek-town: "Go to the arena" pod napisem). Karta Card5 (warstwa 4500) i tak go zaslania; karta
    ///    menu jest w warstwie menu gry, wiec na czas karty menu na srodku napis jest schowany (jak przykryty karta), po zejsciu karty wraca (IsVisible jak
    ///    AutoHideIfEmpty gry: widoczny, gdy ma tekst). Pauze dalej pokazuje pasek czasu (przycisk pauzy).
    /// 3. 623v: dol karty na srodku 6 jednostek nad gora ramki zegara dolnego paska mapy (ClockTop623; dawniej 1005,5 - na tle srodka stylu od 988),
    ///    a baner powiadomienia gry (GameNotificationUI, warstwa 19007 nad karta) przy karcie na srodku konczy sie 4 jednostki nad jej gora (BannerTick623).
    /// </summary>
    internal static partial class MenuCard622
    {
        internal const float CentreGap623 = 6f;          // odstep karty od dolu nakladki
        internal const float CardBottom623 = 1005.5f;    // dol karty po lewej (114,5 + 891 = 180,5 + 825)
        private const float OverlayZone623 = 260f;       // pomiar tylko w gornym pasie ekranu (dol nakladki ok. 160-180; wyskakujace listy siegajace nizej - pominiete)

        private static float _ovBottom = -1f;
        private static int _ovAt = Environment.TickCount - 100000, _ovLogs;
        private static float _ovLogged = -2f;
        private static float _ovCand = -2f;   // Recenzja 623s3: nowy dol przyjmowany dopiero po 2 kolejnych zgodnych pomiarach (wjazd nakladki z -400, okienka)

        /// <summary>623s3: rozmiar i pion karty na srodku przy nakladce menu ov (y - PositionYOffset przy VerticalAlignment Center, ekran 1080).</summary>
        internal static void CentreBox623(GameMenu.MenuOverlayType ov, out float h, out float y)
        {
            LayoutLeft(ov, out h, out y);
            if (!(ScreenManager.TopScreen is MapScreen)) return;   // misja (np. karczma) - nakladki mapy ani paska mapy nie widac
            float top = y + (1080f - h) / 2f, bottom = top + h;   // geometria karty po lewej (dol 1005,5)
            bool b = CardDress299.On;   // 299r5 (R4-70): w B gora 16 j. pod nakladka, dol 24 j. nad paskiem mapy (zegar i boczne panele)
            if (ov != GameMenu.MenuOverlayType.None)
            {
                float m = OverlayBottom623();
                if (m > 0f) top = m + (b ? 16f : CentreGap623);
                else if (ov == GameMenu.MenuOverlayType.SettlementWithBoth || ov == GameMenu.MenuOverlayType.SettlementWithCharacters
                         || ov == GameMenu.MenuOverlayType.SettlementWithParties) top = 180.5f;   // 623o: bez pomiaru - geometria paska spotkania
                top = Math.Max(114.5f, Math.Min(OverlayZone623, top));
                bottom = CardBottom623;
            }
            // 623v: dol karty na srodku 6 jednostek nad gorna krawedzia ramki zegara (dolny pasek mapy, srodek) - karta po lewej (LayoutLeft) bez zmian
            float c = ClockTop623();
            if (b)
            {
                float lim = BarTopB - 24f;
                if (c > 0f) lim = Math.Min(lim, c - 24f);
                if (lim < bottom && lim - top >= 400f) bottom = lim;
            }
            else if (c > 0f && c - CentreGap623 < bottom && c - CentreGap623 - top >= 400f) bottom = c - CentreGap623;
            h = bottom - top;
            y = top - (1080f - h) / 2f;
        }

        private static float _clkTop = -1f, _clkLogged = -2f;
        private static int _clkAt = Environment.TickCount - 100000, _clkLogs;

        /// <summary>623v: gorna krawedz ramki zegara dolnego paska mapy (tlo srodka stylu ArmBar623Centre albo CenterPanel gry) w jednostkach ekranu 1080,
        /// liczona od dolu strony (rozmiar korzenia / CustomScale); -1 - paska nie widac albo ramka poza pasem karty na srodku. Najwyzej co 0,25 s.</summary>
        internal static float ClockTop623()
        {
            if (unchecked(Environment.TickCount - _clkAt) < 250) return _clkTop;
            _clkAt = Environment.TickCount;
            float best = -1f;
            try
            {
                var root = MapBarRoot623();
                var ctx = root != null ? root.Context : null;
                if (root != null && ctx != null && root.IsVisible)
                {
                    float sc = ctx.CustomScale;
                    if (sc <= 0.01f) sc = 1f;
                    var w = root.FindChild("ArmBar623Centre", true);
                    if (!Shown623(w, root)) w = root.FindChild("CenterPanel", true);
                    if (Shown623(w, root))
                    {
                        float topPx = 0f, leftPx = 0f; int n = 0;
                        for (Widget p = w; p != null && !ReferenceEquals(p, root) && n < 64; p = p.ParentWidget, n++) { topPx += p.Top; leftPx += p.Left; }
                        float pageH = (root.Bottom - root.Top) / sc, pageW = (root.Right - root.Left) / sc;
                        float fromBottom = pageH - topPx / sc, hU = (w.Bottom - w.Top) / sc;
                        float lU = leftPx / sc, rU = lU + (w.Right - w.Left) / sc, half = LeftW / 2f;
                        if (hU > 1f && fromBottom > 1f && fromBottom < OverlayZone623 && rU > pageW / 2f - half && lU < pageW / 2f + half)
                            best = (float)Math.Round((1080f - fromBottom) * 2f) * 0.5f;
                    }
                }
            }
            catch (Exception e) { Stumble("ClockTop623", e); best = -1f; }
            _clkTop = best;
            if (Math.Abs(best - _clkLogged) >= 2f && _clkLogs < 12)
            {
                _clkLogs++; _clkLogged = best;
                Log.Info("Karty (623v): gora ramki zegara paska mapy " + (best > 0f ? best.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "-")
                         + " - dol karty na srodku " + (best > 0f ? Math.Min(CardBottom623, best - CentreGap623).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : CardBottom623.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)) + ".");
            }
            return best;
        }

        private static bool Shown623(Widget w, Widget root)
        {
            if (w == null) return false;
            int n = 0;
            for (Widget p = w; p != null && n < 64; p = p.ParentWidget, n++)
            {
                if (!p.IsVisible) return false;
                if (ReferenceEquals(p, root)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------ 623v: banery powiadomien gry nad karta na srodku

        private const float BannerGap623 = 4f;   // odstep dolu baneru od gory karty
        private static Widget _ntf, _ntfRoot;
        private static float _ntfOrig;
        private static bool _ntfMoved;
        private static int _ntfAt = Environment.TickCount - 100000, _ntfLogs;

        /// <summary>623v: co klatke (SubModuleMain.Card5Tick). Baner gry u gory ekranu (GameNotificationUI: GameNotificationWidget, MarginTop 125, warstwa
        /// "GameNotification" 19007 - nad kazda karta) zaslanial gorny brzeg karty na srodku. Gdy karta stoi na srodku, baner jedzie w gore tak, by jego dol
        /// konczyl sie 4 jednostki nad gora karty (najwyzej do gory ekranu; nad gorna nakladka osady na czas baneru), po zejsciu karty - z powrotem MarginTop gry.
        /// Kolejka i czas baneru bez zmian. Karta po lewej - baner jak w grze.</summary>
        internal static void BannerTick623()
        {
            try
            {
                float top = CentreCardTop623();   // Recenzja 623v: w try - wyjatek nie przerywa reszty Card5Tick (sklepy, okienko karty, pasek)
                if (top <= 0f && !_ntfMoved) return;
                var w = NotificationWidget623();
                if (w == null) { _ntfMoved = false; return; }
                if (!_ntfMoved) _ntfOrig = w.MarginTop;
                if (top <= 0f)
                {
                    if (w.MarginTop != _ntfOrig) w.MarginTop = _ntfOrig;
                    _ntfMoved = false;
                    return;
                }
                float k = w.SuggestedWidth > 1f ? w.ScaledSuggestedWidth / w.SuggestedWidth : 0f;
                if (k <= 0.01f && w.Context != null) k = w.Context.CustomScale;
                if (k <= 0.01f) k = 1f;
                float hU = (w.Bottom - w.Top) / k;
                if (hU < 1f) hU = w.SuggestedHeight;
                float want = (float)Math.Round(Math.Max(0f, Math.Min(_ntfOrig, top - BannerGap623 - hU)) * 2f) * 0.5f;
                if (Math.Abs(w.MarginTop - want) >= 0.5f)
                {
                    w.MarginTop = want;
                    if (_ntfLogs < 6 && w.IsVisible)
                    {
                        _ntfLogs++;
                        Log.Info("Karty (623v): baner powiadomienia gry nad karta na srodku - gora karty " + top.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                                 + ", baner " + hU.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " wysoki, od " + want.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                                 + " (w grze " + _ntfOrig.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + ").");
                    }
                }
                _ntfMoved = true;
            }
            catch (Exception e) { Forget623(); Stumble("BannerTick623", e); }   // Recenzja 623v: baner z powrotem na MarginTop gry (samo _ntfMoved = false wzieloby przesuniety margines za oryginal)
        }

        /// <summary>623v: gora karty na srodku (jednostki ekranu 1080) - karta Card5 albo karta menu na srodku; -1 - takiej karty nie ma.</summary>
        private static float CentreCardTop623()
        {
            float top = -1f;
            var v5 = Card5.IsOpen && !Card5.IsLeft623 ? Card5.Current : null;   // 623x: widok z paska po lewej - baner jak w grze
            if (v5 != null && v5.CardH > 1f) top = v5.CardY + (1080f - v5.CardH) / 2f;
            float m = CampMenuCard619.CentreTop623;
            if (m > 0f && (top <= 0f || m < top)) top = m;
            return top;
        }

        private static Widget NotificationWidget623()
        {
            // wynik trzymany 1 s (takze "nie znaleziono"); nowy korzen warstwy (GauntletGameNotification.Initialize) - szukanie od nowa
            if (unchecked(Environment.TickCount - _ntfAt) < 1000 && (_ntf == null || _ntf.ParentWidget != null)) return _ntf;
            _ntfAt = Environment.TickCount;
            var root = GlobalRoot623("GauntletGameNotification");
            if (root == null) { Forget623(); return null; }
            if (_ntf != null && ReferenceEquals(root, _ntfRoot) && _ntf.ParentWidget != null) return _ntf;
            Forget623();
            _ntfRoot = root;
            int n = 0;
            _ntf = FindByType623(root, "GameNotificationWidget", ref n);
            return _ntf;
        }

        private static void Forget623()
        {
            var w = _ntf;
            if (w != null && _ntfMoved) { try { w.MarginTop = _ntfOrig; } catch { } }
            _ntf = null; _ntfRoot = null; _ntfMoved = false;
        }

        private static Widget FindByType623(Widget w, string type, ref int n)
        {
            if (w == null || ++n > 2000) return null;
            for (var t = w.GetType(); t != null && t != typeof(Widget); t = t.BaseType) if (t.Name == type) return w;
            for (int i = 0; i < w.ChildCount; i++)
            {
                var r = FindByType623(w.GetChild(i), type, ref n);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>623s3: dol gornej nakladki menu w jednostkach ekranu (1080); -1 - brak warstwy albo nic widocznego. Najwyzej co 0,25 s.</summary>
        internal static float OverlayBottom623()
        {
            if (unchecked(Environment.TickCount - _ovAt) < 250) return _ovBottom;
            _ovAt = Environment.TickCount;
            float best = -1f;
            try
            {
                var ms = MapScreen.Instance;
                var gl = ms != null ? ms.FindLayer<GauntletLayer>("MapMenuOverlay") : null;
                var ctx = gl != null ? gl.UIContext : null;
                var root = ctx != null ? ctx.Root : null;
                if (root != null && root.IsVisible)
                {
                    float sc = ctx.CustomScale;
                    if (sc <= 0.01f) sc = 1f;
                    int n = 0;
                    // Recenzja 623s3: tylko pas karty (srodek ekranu +/- polowa szerokosci karty LeftW) - boczne panele nie zmniejszaja karty
                    float mid = (root.Left + (root.Right - root.Left) / 2f) / sc, half = LeftW / 2f + 10f;
                    for (int i = 0; i < root.ChildCount; i++) Walk623(root.GetChild(i), root.Top, root.Left, sc, mid - half, mid + half, ref best, ref n);
                }
            }
            catch (Exception e) { Stumble("OverlayBottom623", e); best = -1f; }
            if (Math.Abs(best - _ovBottom) < 1f) { _ovCand = best; return _ovBottom; }
            if (Math.Abs(best - _ovCand) >= 1f) { _ovCand = best; return _ovBottom; }   // pierwszy pomiar nowej wartosci - czeka na drugi (animacja)
            _ovBottom = best;
            if (Math.Abs(best - _ovLogged) >= 2f && _ovLogs < 12)
            {
                _ovLogs++; _ovLogged = best;
                Log.Info("Karty (623s3): dol gornej nakladki menu " + (best > 0f ? best.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "-")
                         + " - karta na srodku od " + (best > 0f ? (Math.Max(114.5f, Math.Min(OverlayZone623, best + CentreGap623))).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "geometrii menu") + ".");
            }
            return best;
        }

        private static void Walk623(Widget w, float parentTop, float parentLeft, float sc, float bandL, float bandR, ref float best, ref int n)
        {
            if (w == null || !w.IsVisible || ++n > 5000) return;
            // Recenzja 623s3: okienka nakladki (OverlayPopup "PopupParent" po kliku notabla, wybor karty klanu) - nie czesc paska
            if (w.Id == "PopupParent" || w.GetType().Name.IndexOf("Popup", StringComparison.Ordinal) >= 0) return;
            float top = parentTop + w.Top, left = parentLeft + w.Left;
            float tU = top / sc, hU = (w.Bottom - w.Top) / sc;
            float lU = left / sc, rU = lU + (w.Right - w.Left) / sc;
            if (tU >= OverlayZone623) return;   // dzieci nizej - poza gornym pasem
            if (hU > 1f && hU < OverlayZone623 && tU + hU <= OverlayZone623 && rU > bandL && lU < bandR && Draws623(w) && tU + hU > best) best = tU + hU;
            for (int i = 0; i < w.ChildCount; i++) Walk623(w.GetChild(i), top, left, sc, bandL, bandR, ref best, ref n);
        }

        private static bool Draws623(Widget w)
        {
            var t = w as TextWidget;
            if (t != null) return !string.IsNullOrEmpty(t.Text);
            var r = w as RichTextWidget;
            if (r != null) return !string.IsNullOrEmpty(r.Text);
            return w.Sprite != null || (w is BrushWidget && !(w is ButtonWidget));
        }

        // ------------------------------------------------------------ napis PAUSED

        private static TextWidget _paused;
        private static Widget _pausedRoot;
        private static bool _pausedHidden;
        private static int _pausedAt = Environment.TickCount - 100000;
        private static FieldInfo _fGlobal623;
        private static bool _globalTried623;

        /// <summary>623s3: true - napis PAUSED schowany (karta menu na srodku); false - z powrotem jak w grze. Wolane co klatke widoku menu.</summary>
        internal static void PausedText623(bool hide)
        {
            if (!hide && !_pausedHidden) return;
            try
            {
                if (hide)
                {
                    var w = PausedWidget623();
                    if (w == null) return;
                    if (w.IsVisible) w.IsVisible = false;
                    _pausedHidden = true;
                }
                else
                {
                    _pausedHidden = false;
                    var w = _paused;
                    if (w != null) w.IsVisible = !string.IsNullOrEmpty(w.Text);
                }
            }
            catch (Exception e) { _pausedHidden = false; Stumble("PausedText623", e); }
        }

        private static TextWidget PausedWidget623()
        {
            // Recenzja 623s3: wynik (takze "nie znaleziono") trzymany 1 s - bez refleksji i przejscia paska co klatke.
            if (unchecked(Environment.TickCount - _pausedAt) < 1000) return _paused;
            _pausedAt = Environment.TickCount;
            var root = MapBarRoot623();
            if (root == null) { _paused = null; _pausedRoot = null; return null; }
            if (_paused != null && ReferenceEquals(root, _pausedRoot)) return _paused;
            _pausedRoot = root;
            int n = 0;
            _paused = FindPaused623(root, ref n);
            return _paused;
        }

        private static TextWidget FindPaused623(Widget w, ref int n)
        {
            if (w == null || ++n > 4000) return null;
            var t = w as TextWidget;
            // Recenzja 623s3: getter Brush zwraca klon "(Clone)" i klonuje pedzel - nazwa z ReadOnlyBrush po lancuchu ClonedFrom (jak MenuOverlaySkin623.BaseName).
            if (t != null && PausedBrushName623(t.ReadOnlyBrush) == "Map.Paused.Text") return t;
            for (int i = 0; i < w.ChildCount; i++)
            {
                var r = FindPaused623(w.GetChild(i), ref n);
                if (r != null) return r;
            }
            return null;
        }

        private static string PausedBrushName623(TaleWorlds.GauntletUI.Brush b)
        {
            for (int i = 0; i < 10 && b != null && b.ClonedFrom != null; i++) b = b.ClonedFrom;
            return b != null ? b.Name : null;
        }

        /// <summary>Korzen warstwy paska mapy (GauntletMapBarGlobalLayer w ScreenManager._globalLayers - jak MapBarSkin623).</summary>
        private static Widget MapBarRoot623() { return GlobalRoot623("GauntletMapBarGlobalLayer"); }

        /// <summary>623v: korzen warstwy globalnej typu o nazwie type (albo pochodnego) w ScreenManager._globalLayers; null - brak.</summary>
        private static Widget GlobalRoot623(string type)
        {
            if (!_globalTried623)
            {
                _globalTried623 = true;
                _fGlobal623 = typeof(ScreenManager).GetField("_globalLayers", BindingFlags.Static | BindingFlags.NonPublic);
            }
            if (_fGlobal623 == null) return null;
            var list = _fGlobal623.GetValue(null) as IEnumerable;
            if (list == null) return null;
            foreach (var o in list)
            {
                var gl = o as GlobalLayer;
                if (gl == null) continue;
                bool bar = false;
                var t = gl.GetType();
                for (int i = 0; i < 8 && t != null && !bar; i++, t = t.BaseType) bar = t.Name == type;
                if (!bar) continue;
                var layer = gl.Layer as GauntletLayer;
                var ctx = layer != null ? layer.UIContext : null;
                return ctx != null ? ctx.Root : null;
            }
            return null;
        }
    }
}
