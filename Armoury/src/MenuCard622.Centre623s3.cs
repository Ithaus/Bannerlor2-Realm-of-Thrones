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
    /// </summary>
    internal static partial class MenuCard622
    {
        internal const float CentreGap623 = 6f;          // odstep karty od dolu nakladki
        internal const float CardBottom623 = 1005.5f;    // dol karty po lewej (114,5 + 891 = 180,5 + 825)
        private const float OverlayZone623 = 260f;       // pomiar tylko w gornym pasie ekranu (dol nakladki ok. 160-180; wyskakujace listy siegajace nizej - pominiete)

        private static float _ovBottom = -1f;
        private static int _ovAt = Environment.TickCount - 100000, _ovLogs;
        private static float _ovLogged = -2f;

        /// <summary>623s3: rozmiar i pion karty na srodku przy nakladce menu ov (y - PositionYOffset przy VerticalAlignment Center, ekran 1080).</summary>
        internal static void CentreBox623(GameMenu.MenuOverlayType ov, out float h, out float y)
        {
            LayoutLeft(ov, out h, out y);
            if (ov == GameMenu.MenuOverlayType.None) return;
            if (!(ScreenManager.TopScreen is MapScreen)) return;   // misja (np. karczma) - nakladki mapy nie widac
            float want;
            float m = OverlayBottom623();
            if (m > 0f) want = m + CentreGap623;
            else if (ov == GameMenu.MenuOverlayType.SettlementWithBoth || ov == GameMenu.MenuOverlayType.SettlementWithCharacters
                     || ov == GameMenu.MenuOverlayType.SettlementWithParties) want = 180.5f;   // 623o: bez pomiaru - geometria paska spotkania
            else return;
            want = Math.Max(114.5f, Math.Min(OverlayZone623, want));
            h = CardBottom623 - want;
            y = want - (1080f - h) / 2f;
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
                    for (int i = 0; i < root.ChildCount; i++) Walk623(root.GetChild(i), root.Top, sc, ref best, ref n);
                }
            }
            catch (Exception e) { Stumble("OverlayBottom623", e); best = -1f; }
            _ovBottom = best;
            if (Math.Abs(best - _ovLogged) >= 2f && _ovLogs < 12)
            {
                _ovLogs++; _ovLogged = best;
                Log.Info("Karty (623s3): dol gornej nakladki menu " + (best > 0f ? best.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "-")
                         + " - karta na srodku od " + (best > 0f ? (Math.Max(114.5f, Math.Min(OverlayZone623, best + CentreGap623))).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "geometrii menu") + ".");
            }
            return best;
        }

        private static void Walk623(Widget w, float parentTop, float sc, ref float best, ref int n)
        {
            if (w == null || !w.IsVisible || ++n > 5000) return;
            float top = parentTop + w.Top;
            float tU = top / sc, hU = (w.Bottom - w.Top) / sc;
            if (tU >= OverlayZone623) return;   // dzieci nizej - poza gornym pasem
            if (hU > 1f && hU < OverlayZone623 && tU + hU <= OverlayZone623 && Draws623(w) && tU + hU > best) best = tU + hU;
            for (int i = 0; i < w.ChildCount; i++) Walk623(w.GetChild(i), top, sc, ref best, ref n);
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
            if (_paused != null && unchecked(Environment.TickCount - _pausedAt) < 1000) return _paused;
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
            if (t != null && t.Brush != null && t.Brush.Name == "Map.Paused.Text") return t;
            for (int i = 0; i < w.ChildCount; i++)
            {
                var r = FindPaused623(w.GetChild(i), ref n);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>Korzen warstwy paska mapy (GauntletMapBarGlobalLayer w ScreenManager._globalLayers - jak MapBarSkin623).</summary>
        private static Widget MapBarRoot623()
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
                for (int i = 0; i < 8 && t != null && !bar; i++, t = t.BaseType) bar = t.Name == "GauntletMapBarGlobalLayer";
                if (!bar) continue;
                var layer = gl.Layer as GauntletLayer;
                var ctx = layer != null ? layer.UIContext : null;
                return ctx != null ? ctx.Root : null;
            }
            return null;
        }
    }
}
