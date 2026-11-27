using System;
using System.Collections.Generic;
using System.IO;
using TaleWorlds.Core;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 299r3 (kryt-r2 R2-70, R2-71) - CZYSTA KLATKA DO ZDJECIA. W rundzie 2 na zdjeciach byly dymki gry (The Eyrie, armia Benefort, Food in the stores),
    /// zwoje szybkich informacji ("Your party is starving"), logi modow (CrashScribe, RBM, Diplomacy, [ROT Atmosphere]) i czarne sloty portretow:
    /// komunikaty czyszczone w tej samej klatce co zdjecie nic nie daja (TakeScreenshot zapisuje klatke juz narysowana), a zdjecia gornej nakladki,
    /// kart menu i ekranow 624 nie mialy przygotowania wcale. Teraz kazde zdjecie przechodzi bramke Clean299 (Prime299):
    ///  1. start: komunikaty wyczyszczone (InformationManager.ClearAllMessages - dziennik SPChatLog i log mapy), zwoj szybkiej informacji zamkniety
    ///     (MBInformationManager.ClearQuickInformations), dymek zgaszony, kursor w neutralny rog i ukryty (MouseManager.ShowCursor - z powrotem 3 klatki
    ///     po zdjeciu, najpozniej po 3,5 s, ukryty co klatke);
    ///  2. czekanie: co najmniej 4 klatki i 250 ms bez nowego komunikatu (sluchacz InformationManager.DisplayMessageInternal - nowy log = czyszczenie
    ///     i odliczanie od nowa), bez dymka (InformationManager.GetIsAnyTooltipActive - gaszony i od nowa), po zamknieciu zwoju 1,2 s na zanik
    ///     (gdy zwoj byl w ostatnich 12 s), wszystkie widoczne portrety/herby (ImageIdentifierWidget z ImageId) maja juz teksture;
    ///  3. zapas: najpozniej po 3 s zdjecie mimo to, z linia w logu (co nie bylo czyste).
    /// Okna szybkie (CrashScribe zamyka po 1 s) - tryb "quick": tylko krok 1 i 2 klatki. Zdjecia dymkow (623n, perk, port-dymek) - tryb "tips":
    /// dymek i kursor nietkniete. Zdjecie szybkiej informacji - bez zamykania zwoju (KeepQuick299).
    /// Tylko pod flaga autotestu zdjec; wyglad gry nie jest zmieniany.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _clean299Hooked;
        private static int _msg299Count, _quick299Tick;
        private static bool _quick299Seen;   // 299r4 recenzja (1): flaga zamiast int.MinValue/2 (przekrecenie po 12,4 doby pracy komputera)
        private static int _primeAt299, _primeFrame299, _primeMsg299, _primeQuickAt299;
        private static bool _primeQuickShut299;
        private static int _primePend299 = -1, _primePendAt299;
        private static string _primeWhy299;
        private static bool _cursor299Hidden;
        private static int _cursor299Frame, _cursor299Back = -1, _cursor299At;
        private static int _primeLast299;                     // 299r3 recenzja (2): czas ostatniego wolania bramki
        private static int _primeTip299;                      // 299r4 (R3-80): powroty dymka w bramce - obrot punktu kursora
        private static int _imgPend299 = -1, _imgPendAt299;   // 299r3 recenzja (5): wynik ImagesPending299 pamietany 100 ms
        private static readonly Dictionary<Type, System.Reflection.PropertyInfo> _imgProp299 = new Dictionary<Type, System.Reflection.PropertyInfo>();
        internal static bool KeepQuick299;   // widok szybkiej informacji - zwoj zostaje
        private const int PrimeCapMs299 = 3000;

        /// <summary>Sluchacze komunikatow i szybkich informacji (raz na proces, tylko pod flaga).</summary>
        private static void CleanHook299()
        {
            if (_clean299Hooked) return;
            _clean299Hooked = true;
            try
            {
                InformationManager.DisplayMessageInternal += m => { _msg299Count++; };
                MBInformationManager.FiringQuickInformation += (a, b, c, d, e) => { _quick299Tick = Environment.TickCount; _quick299Seen = true; };
            }
            catch (Exception e) { Stumble("CleanHook299", e); }
        }

        /// <summary>Co klatke z Tick299: kursor z powrotem po zdjeciu (3 klatki) albo po 3,5 s (bramka porzucona); do tego czasu ukryty co klatke
        /// (ScreenManager moze go pokazac przy zmianie warstw). Po koncu lancucha zdjec (takze po wyjatku) zbroja bohatera i dolozone oddzialy wracaja,
        /// gdy tylko ekran druzyny jest zamkniety i nie trwa misja (299r3 recenzja (1)).</summary>
        private static void CleanFrame299()
        {
            CleanHook299();
            if (_shotDone && !_kitOk299 && (_kit299Old != null || _partyExtra624.Count > 0) && TaleWorlds.MountAndBlade.Mission.Current == null) ShotKitBack299("koniec zdjec (klatka)");
            PairFreezeFrame299();     // 299r4 recenzja (7): porzucone zatrzymanie czasu pary - tryb z powrotem po 20 s
            ChBkRestoreFrame624();    // 299r4 recenzja (11): LatestMouseDown/UpWidget z powrotem po oknie BK
            if (_goraCs623) GoraCsCheck623(MenuOverlaySkin623.Kind);   // 299r3: wstrzymanie CrashScribe dla nakladki spotkania zwolnione takze bez ticku nakladki
            if (!_cursor299Hidden) return;
            bool back = _cursor299Back >= 0 ? unchecked(_frame623 - _cursor299Back) >= 3 : unchecked(Environment.TickCount - _cursor299At) > PrimeCapMs299 + 500;
            if (back) { CursorShow299(); return; }
            try { TaleWorlds.Engine.MouseManager.ShowCursor(false); } catch { }
        }

        /// <summary>299r3 recenzja (1): koniec lancucha zdjec (zwykly albo wyjatek) - ekwipunek bojowy bohatera i oddzialy dolozone na zdjecie listy z powrotem.
        /// Oddzialy czekaja, gdy ekran druzyny jeszcze otwarty (PartyExtraBack624 wraca bez zmian) - wtedy ponownie z CleanFrame299.</summary>
        internal static void ShotKitBack299(string why)
        {
            if (TaleWorlds.MountAndBlade.Mission.Current == null) Kit299Back(why);
            PartyExtraBack624(why);
        }

        private static void CursorHide299()
        {
            try
            {
                TaleWorlds.Engine.MouseManager.ShowCursor(false);
                _cursor299Hidden = true;
                _cursor299Frame = _frame623;
                _cursor299At = Environment.TickCount;
                _cursor299Back = -1;
            }
            catch (Exception e) { Stumble("CursorHide299", e); }
        }

        internal static void CursorShow299()
        {
            if (!_cursor299Hidden) return;
            _cursor299Hidden = false;
            _cursor299Back = -1;
            // 299r3 recenzja (R2-70): widocznosc jak chce ScreenManager (w bitwie bez warstwy z kursorem - ukryty), nie zawsze "pokaz"
            bool vis = true;
            try { vis = ScreenManager.GetMouseVisibility(); } catch { }
            try { TaleWorlds.Engine.MouseManager.ShowCursor(vis); } catch (Exception e) { Stumble("CursorShow299", e); }
        }

        /// <summary>Z Shot: kursor wraca 3 klatki po zdjeciu (klatka zdjecia jeszcze bez kursora).</summary>
        private static void CursorAfterShot299()
        {
            if (_cursor299Hidden) _cursor299Back = _frame623;
        }

        /// <summary>Bramka czystej klatki (opis klasy). true - zdjecie teraz; false - wolajacy wraca za chwile z tym samym kluczem.</summary>
        internal static bool Clean299(string key, bool mouse, bool quick, bool tips)
        {
            CleanHook299();
            int now = Environment.TickCount;
            // 299r3 recenzja (2): ten sam klucz po przerwie > 1 s (np. karta nad mapa wstrzymala wolajacego) - bramka od nowa, nie zdjecie od razu
            // (wolajacy pytaja co 0,1-0,25 s; 1 s zapasu na dlugie klatki 4K)
            if (_prime299 == key && unchecked(now - _primeLast299) > 1000) _prime299 = null;
            _primeLast299 = now;
            // jedna bramka naraz: inne zdjecie (np. nakladka i karta menu w tej samej chwili) czeka na swoja kolej - bez tego klucze
            // przelaczalyby bramke co klatke i zadne zdjecie by nie powstalo; porzucona bramka wygasa po zapasie + 0,5 s
            if (!quick && _prime299 != null && _prime299 != key && unchecked(now - _primeAt299) < PrimeCapMs299 + 500) return false;   // okno szybkie (1 s) wchodzi od razu
            if (_prime299 != key)
            {
                _prime299 = key;
                _primeAt299 = now; _primeFrame299 = _frame623; _primeMsg299 = _msg299Count; _primeWhy299 = null;
                _primePend299 = -1; _primePendAt299 = now;
                _primeTip299 = 0;
                ClearMsgs299();
                _primeQuickShut299 = false;
                if (!KeepQuick299 && _quick299Seen && unchecked(now - _quick299Tick) < 12000)
                {
                    try { MBInformationManager.ClearQuickInformations(); } catch (Exception e) { Stumble("Clean299 zwoj", e); }
                    _primeQuickShut299 = true; _primeQuickAt299 = now;
                }
                if (!tips)
                {
                    if (mouse) { MouseAway299(); CursorHide299(); }
                    else { try { InformationManager.HideTooltip(); } catch { } }
                }
                return false;
            }
            int ms = unchecked(now - _primeAt299);
            if (quick)
            {
                // 299r5 (R4-83): okno szybkie tez bez menu Esc / Game Tips / Saving... (zamkniecie i najwyzej 0,6 s czekania - okno gry zyje ok. 1 s)
                string qd = Dirty299(key, true);
                if (qd != null && ms < 600) return false;
                if (unchecked(_frame623 - _primeFrame299) < 2 && ms < 400) return false;
                _prime299 = null;
                return true;
            }
            string why = null;
            if (_msg299Count != _primeMsg299)
            {
                // nowy komunikat (log moda, wiesc) po czyszczeniu - czyszczenie i odliczanie od nowa
                _primeMsg299 = _msg299Count;
                ClearMsgs299();
                _primeFrame299 = _frame623;
                why = "nowy komunikat";
            }
            if (!tips)
            {
                bool tip = false;
                try { tip = InformationManager.GetIsAnyTooltipActive(); } catch { }
                if (tip)
                {
                    try { InformationManager.HideTooltip(); } catch { }
                    _primeFrame299 = _frame623; why = why ?? "dymek";
                    // 299r4 (R3-80): dymek wraca (kursor nad osada / druzyna na mapie) - kursor w nastepny neutralny punkt
                    if (mouse && ++_primeTip299 % 3 == 0) MouseSpot299(_primeTip299 / 3);
                }
            }
            if (!ReshadeOk299()) why = why ?? "napis ReShade (start procesu albo napis na poprzednim zdjeciu)";   // 299r4 (R3-84)
            if (!KeepQuick299 && _quick299Seen && unchecked(now - _quick299Tick) < 12000)
            {
                if (!_primeQuickShut299 || unchecked(_quick299Tick - _primeQuickAt299) > 0)
                {
                    try { MBInformationManager.ClearQuickInformations(); } catch { }
                    _primeQuickShut299 = true; _primeQuickAt299 = now;
                }
                if (unchecked(now - _primeQuickAt299) < 1200) why = why ?? "zwoj szybkiej informacji gasnie";
            }
            // portrety: czekamy, dopoki liczba widocznych bez tekstury maleje (wczytywanie); stala przez 0,8 s - to widzety, ktorych gra nie rysuje
            // (np. przyciete w liscie) - nie blokuja zdjecia
            int pend = ImagesPending299();
            if (pend != _primePend299) { _primePend299 = pend; _primePendAt299 = now; }
            if (pend > 0 && unchecked(now - _primePendAt299) < 800) why = why ?? ("portrety bez tekstury: " + pend);
            // 299r5 (R4-83): menu Esc (z Game Tips) zamykane, zapis gry (Saving...) - czekamy do 10 s; potem zdjecie z linia BLAD
            string dirty = Dirty299(key, true);
            if (dirty != null) { why = why ?? dirty; _primeFrame299 = _frame623; }
            bool calm = unchecked(_frame623 - _primeFrame299) >= 4 && ms >= 250;
            if (why == null && calm) { _prime299 = null; return true; }
            _primeWhy299 = why ?? _primeWhy299;
            if (ms < PrimeCapMs299 || (!ReshadeOk299() && ms < 13000) || (dirty != null && ms < 10000)) return false;   // 299r4 (R3-84): napis ReShade - do 13 s
            if (dirty != null) PixReport299(key + "\tBLAD\tczysta klatka: " + dirty + " po 10 s - zdjecie mimo to");
            Log.Info(P299 + "czysta klatka " + key + ": zapas " + (PrimeCapMs299 / 1000) + " s - zdjecie mimo to (" + (_primeWhy299 ?? "klatki niespokojne") + ").");
            _prime299 = null;
            return true;
        }

        // ------------------------------------------------------------ drzewo widzetow ekranu na wierzchu

        /// <summary>Korzenie drzew Gauntlet warstw ekranu na wierzchu (aktywne warstwy).</summary>
        internal static List<Widget> Roots299()
        {
            var l = new List<Widget>();
            try
            {
                var scr = ScreenManager.TopScreen;
                if (scr == null || scr.Layers == null) return l;
                foreach (var x in scr.Layers)
                {
                    var g = x as TaleWorlds.Engine.GauntletUI.GauntletLayer;
                    if (g == null || !g.IsActive || g.UIContext == null || g.UIContext.Root == null) continue;
                    l.Add(g.UIContext.Root);
                }
            }
            catch (Exception e) { Stumble("Roots299", e); }
            return l;
        }

        /// <summary>Korzen drzewa warstwy obiektu (pole/wlasciwosc typu GauntletLayer: _gauntletLayer, Layer, _layer albo pierwsze pasujace).</summary>
        internal static Widget LayerRoot299(object owner)
        {
            if (owner == null) return null;
            object l = RGet299(owner, "_gauntletLayer") ?? RGet299(owner, "Layer") ?? RGet299(owner, "_layer") ?? RGet299(owner, "GauntletLayer");
            if (!(l is TaleWorlds.Engine.GauntletUI.GauntletLayer))
            {
                l = null;
                for (var t = owner.GetType(); t != null && l == null; t = t.BaseType)
                    foreach (var f in t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
                        if (typeof(TaleWorlds.Engine.GauntletUI.GauntletLayer).IsAssignableFrom(f.FieldType)) { l = f.GetValue(owner); if (l != null) break; }
            }
            var g = l as TaleWorlds.Engine.GauntletUI.GauntletLayer;
            return g != null && g.UIContext != null ? g.UIContext.Root : null;
        }

        /// <summary>Widoczne portrety/herby (ImageIdentifierWidget z ImageId) bez tekstury na ekranie na wierzchu - czarne sloty (R2-71).</summary>
        internal static int ImagesPending299()
        {
            // 299r3 recenzja (5): przeglad drzewa najwyzej co 100 ms (bramka pyta czesciej - nakladka co klatke)
            int now = Environment.TickCount;
            if (_imgPend299 >= 0 && unchecked(now - _imgPendAt299) < 100) return _imgPend299;
            int n = 0;
            try { foreach (var r in Roots299()) n += ImagesPendingIn299(r, 0); }
            catch (Exception e) { Stumble("ImagesPending299", e); }
            _imgPend299 = n; _imgPendAt299 = now;
            return n;
        }

        /// <summary>Wlasciwosc ImageId typu ImageIdentifierWidget (pamietana na typ; null - typ nie jest portretem).</summary>
        private static System.Reflection.PropertyInfo ImgProp299(Type t)
        {
            System.Reflection.PropertyInfo p;
            if (_imgProp299.TryGetValue(t, out p)) return p;
            p = null;
            if (TypeNamed299Type(t, "ImageIdentifierWidget"))
                for (var b = t; b != null && p == null; b = b.BaseType)
                    p = b.GetProperty("ImageId", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly);
            if (p != null && (p.PropertyType != typeof(string) || p.GetIndexParameters().Length != 0)) p = null;
            _imgProp299[t] = p;
            return p;
        }

        private static bool TypeNamed299Type(Type t, string name)
        {
            for (; t != null; t = t.BaseType) if (t.Name == name) return true;
            return false;
        }

        private static int ImagesPendingIn299(Widget w, int depth)
        {
            if (w == null || !w.IsVisible || depth > 40) return 0;
            int n = 0;
            var tw = w as TextureWidget;
            if (tw != null && tw.Texture == null && (w.Right - w.Left) > 4f && (w.Bottom - w.Top) > 4f)
            {
                var ip = ImgProp299(w.GetType());
                string id = null;
                if (ip != null) { try { id = ip.GetValue(w, null) as string; } catch { } }
                if (!string.IsNullOrEmpty(id)) n++;
            }
            for (int i = 0; i < w.ChildCount; i++) n += ImagesPendingIn299(w.GetChild(i), depth + 1);
            return n;
        }

        /// <summary>Przyciski widoczne w pelni (IsVisible calej sciezki, alfa &gt;= 0,98 calej sciezki, rozmiar &gt; 10 px) w drzewie - menu Esc po animacji (R2-69).</summary>
        internal static int ButtonsShown299(Widget root)
        {
            return ButtonsIn299(root, 1f, 0);
        }

        private static int ButtonsIn299(Widget w, float alpha, int depth)
        {
            if (w == null || !w.IsVisible || depth > 40) return 0;
            float a = alpha * w.AlphaFactor;
            if (a < 0.98f) return 0;
            int n = w is ButtonWidget && (w.Right - w.Left) > 10f && (w.Bottom - w.Top) > 10f && !w.IsDisabled ? 1 : 0;
            for (int i = 0; i < w.ChildCount; i++) n += ButtonsIn299(w.GetChild(i), a, depth + 1);
            return n;
        }

        /// <summary>Widzet o Id w drzewie (pierwszy).</summary>
        internal static Widget FindId299(Widget w, string id, int depth = 0)
        {
            if (w == null || depth > 40) return null;
            if (w.Id == id) return w;
            for (int i = 0; i < w.ChildCount; i++) { var r = FindId299(w.GetChild(i), id, depth + 1); if (r != null) return r; }
            return null;
        }

        // ------------------------------------------------------------ porownanie dwoch zdjec (R2-69: druzyna-przewinieta = druzyna)

        private static readonly Dictionary<string, string> _shotFull299 = new Dictionary<string, string>(StringComparer.Ordinal);

        private static void ShotPath299(string kind, string full) { _shotFull299[kind] = full; }

        /// <summary>299r4 recenzja (2): pelna sciezka ostatniego zdjecia rodzaju; null - brak.</summary>
        private static string ShotFull299(string kind) { string f; return _shotFull299.TryGetValue(kind, out f) ? f : null; }

        /// <summary>Udzial roznych probek (co 1009. bajt po naglowku) dwoch zdjec 0..1; -1 - brak pliku, inny rozmiar albo blad. Engine pisze BMP mimo .png.</summary>
        internal static double ShotDiff299(string kindA, string kindB)
        {
            string a, b;
            if (!_shotFull299.TryGetValue(kindA, out a) || !_shotFull299.TryGetValue(kindB, out b)) return -1;
            try
            {
                if (!File.Exists(a) || !File.Exists(b)) return -1;
                byte[] x = File.ReadAllBytes(a), y = File.ReadAllBytes(b);
                if (x.Length != y.Length || x.Length < 4096) return -1;
                long all = 0, diff = 0;
                for (int i = 1024; i < x.Length; i += 1009) { all++; if (Math.Abs(x[i] - y[i]) > 6) diff++; }
                return all > 0 ? (double)diff / all : -1;
            }
            catch (Exception e) { Stumble("ShotDiff299", e); return -1; }
        }

        internal static void ShotDrop299(string kind)
        {
            string a;
            if (!_shotFull299.TryGetValue(kind, out a)) return;
            try { if (File.Exists(a)) File.Delete(a); } catch (Exception e) { Stumble("ShotDrop299", e); }
            _shotFull299.Remove(kind);
        }
    }
}
