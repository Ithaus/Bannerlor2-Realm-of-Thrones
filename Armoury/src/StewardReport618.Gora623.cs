using System;
using System.Collections.Generic;

namespace Armoury
{
    /// <summary>
    /// 623p - zdjecia gornej nakladki menu w stylu 1 (MenuOverlaySkin623) pod ta sama flaga co 618/619/622/623 (CrashScribe\armoury-raport618.flag, autotest
    /// LogGate 1/2). Nakladka stoi tylko w menu osady, spotkania, oblezenia albo armii - z czystej mapy nie da sie jej otworzyc bez wjazdu do osady albo
    /// spotkania (czas, skutki), wiec:
    ///  1. ZDJECIE PRZY OKAZJI: gdy flaga jest, a nakladka w stylu stoi od 1,5 s - raz na rodzaj w sesji: raport618-gora623p-osada (menu osady),
    ///     -spotkanie (spotkanie/oblezenie bez armii), -armia (gracz w armii). Po pierwszym takim zdjeciu jedno zdjecie tej samej nakladki BEZ stylu
    ///     (raport618-gora623p-[rodzaj]-off): styl wylaczony chwilowo (MenuOverlaySkin623.PhotoSkin, klucz MCM nietkniety), po 1,2 s zdjecie i z powrotem
    ///     klucz gracza. Menu zmienione w trakcie - zdjecie bez stylu przepada, klucz gracza wraca.
    ///  2. ETAP 180 (po zdjeciach 622h, przed koncem): nakladka stoi teraz - czekanie na zdjecia (do 8 s); inaczej linia "POMINIETE" z powodem.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _goraShots623;
        private static readonly HashSet<string> _goraDone623 = new HashSet<string>(StringComparer.Ordinal);
        private static string _goraSeen623, _goraOffKind623;
        private static int _goraSeenAt623, _goraOffAt623, _goraWait623;
        private static bool _goraOffDone623, _goraSkipLogged623;
        private static readonly Steady623 _goraDrawn623 = new Steady623();   // 623u: zdjecie po wyrenderowaniu stylu / wygladu gry
        // 299r3 (R2-69, R2-71): menu, w ktorym zrobiono zdjecie w stylu (para -off w tym samym menu), rodzaje z para -off, ponowienia pary
        private static string _goraMenu623, _goraOffMenu623;
        private static readonly HashSet<string> _goraOffSet623 = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int> _goraRetry623 = new Dictionary<string, int>(StringComparer.Ordinal);
        // 299r3 recenzja (R2-69): CrashScribe wstrzymany na czas pary "spotkanie" (wyjscie ze spotkania przed zdjeciem) - najwyzej 20 s
        private static bool _goraCs623;
        private static int _goraCsAt623;

        /// <summary>Krotkie wstrzymanie CrashScribe dla nakladki spotkania zwolnione, gdy para zrobiona / przepadla, menu inne albo po 20 s.
        /// Gdy w miedzyczasie wstrzymaly go widoki 299 (_v299Run) - ich wstrzymanie zostaje.</summary>
        private static void GoraCsCheck623(string kind)
        {
            if (!_goraCs623) return;
            bool busy = _goraOffKind623 == "spotkanie" || (kind == "spotkanie" && !_goraDone623.Contains("spotkanie"));
            if (busy && unchecked(Environment.TickCount - _goraCsAt623) < 20000) return;
            _goraCs623 = false;
            if (_v299Run) return;
            CsFreeShort299(busy ? "nakladka spotkania 623p: 20 s bez zdjecia" : "para zdjec nakladki spotkania 623p za nami");
        }

        /// <summary>299r3 (R2-69 "gora623p-spotkanie = obraz Deployment"): zdjecie nakladki tylko na mapie kampanii - bez misji, bez ekranu ladowania,
        /// MapScreen na wierzchu i stan mapy (w biegu B nakladka "spotkanie" stala jeszcze w trakcie ladowania bitwy).</summary>
        private static bool GoraOnMap623()
        {
            try
            {
                if (TaleWorlds.MountAndBlade.Mission.Current != null) return false;
                if (TaleWorlds.Engine.LoadingWindow.IsLoadingWindowActive) return false;
                var g = TaleWorlds.Core.Game.Current;
                if (g == null || g.GameStateManager == null || !(g.GameStateManager.ActiveState is TaleWorlds.CampaignSystem.GameState.MapState)) return false;
                return TaleWorlds.ScreenSystem.ScreenManager.TopScreen is SandBox.View.Map.MapScreen;
            }
            catch { return false; }
        }

        /// <summary>623u: klucz stanu ekranu dla zdjecia nakladki - rodzaj, styl, karta nad mapa, para zdjec karty menu (chwilowo drugi uklad karty).</summary>
        private static string GoraShotKey623(string kind, bool applied)
        {
            return (kind ?? "-") + "|" + (applied ? "S" : "G") + ((Card5.IsOpen || Card5Ask.AnyActive()) ? "k" : "-") + (_pairMenu623 != null ? "p" : "-")
                   + "|" + (Cur624() ?? "-") + (_menuOff623 != null ? "o" : "-");   // 299r3: menu i -off karty w kluczu stanu
        }

        internal static void GoraGameEnd623()
        {
            _goraCs623 = false;
            if (_goraOffKind623 != null) MenuOverlaySkin623.PhotoSkin(-1);
            _goraShots623 = false; _goraDone623.Clear(); _goraSeen623 = null; _goraOffKind623 = null; _goraOffDone623 = false; _goraSkipLogged623 = false; _goraWait623 = 0;
            _goraMenu623 = null; _goraOffMenu623 = null; _goraOffSet623.Clear(); _goraRetry623.Clear();
        }

        private static void GoraEndOff623()
        {
            _goraOffKind623 = null;
            MenuOverlaySkin623.PhotoSkin(-1);
            CsAttackFree299("gora623");   // 299r4: para zrobiona albo przepadla - CrashScribe moze klikac Attack (wpis nakladki)
            PairThaw299("gora623");      // 299r4 recenzja (7): tryb czasu sprzed pary z powrotem
        }

        /// <summary>Z MenuOverlaySkin623.AppTick co klatke: kind - rodzaj nakladki (null - brak), applied - nakladka w stylu. Bez flagi - jedno porownanie.</summary>
        internal static void GoraPhotoTick623(string kind, bool applied)
        {
            try
            {
                GoraCsCheck623(kind);
                if (_goraOffKind623 != null)
                {
                    int el = unchecked(Environment.TickCount - _goraOffAt623);
                    string offMenu = Cur624();
                    if (!string.Equals(kind, _goraOffKind623, StringComparison.Ordinal) || !string.Equals(offMenu, _goraOffMenu623, StringComparison.Ordinal) || !GoraOnMap623())
                    {
                        // 299r3 (R2-71 "osada on/off w roznym stanie menu"): menu zmienione - para przepada, oba zdjecia od nowa przy nastepnej okazji (najwyzej 2 razy)
                        string k0 = _goraOffKind623;
                        int tries;
                        _goraRetry623.TryGetValue(k0, out tries);
                        Log.Info(P + "gorna nakladka (623p) - " + k0 + ": zdjecie bez stylu przepadlo (nakladka " + (kind ?? "brak") + ", menu " + (_goraOffMenu623 ?? "-") + " -> " + (offMenu ?? "-")
                                 + (tries < 2 ? ") - para od nowa przy nastepnej okazji." : ") - bez pary -off (2 proby)."));
                        if (tries < 2) { _goraRetry623[k0] = tries + 1; _goraDone623.Remove(k0); }
                        GoraEndOff623();
                        return;
                    }
                    // 623u: wyglad gry na zdjeciu dopiero po wyrenderowaniu (w at-623t zdjecie -off o 03:41:42 mialo jeszcze styl - jedna dluga klatka switu)
                    bool drawnOff = _goraDrawn623.Drawn(GoraShotKey623(kind, applied));
                    if (applied || el < 1200 || !drawnOff)
                    {
                        if (el > 9000) { Log.Info(P + "gorna nakladka (623p) - " + kind + ": styl nie zszedl albo wyglad gry nie narysowany w 9 s - bez zdjecia bez stylu."); GoraEndOff623(); }
                        return;
                    }
                    if (_gs299Owners > 0) return;   // 299r3: warstwa globalna chwilowo wylaczona przez inne zdjecie - czekamy
                    if (!Prime299("go|" + kind)) return;   // 299r3 (R2-70/71): czysta klatka, portrety wczytane
                    Log.Info(P + "zdjecie gornej nakladki 623p BEZ stylu (" + MenuOverlaySkin623.PhotoNote() + ", menu " + (offMenu ?? "-") + ")" + _goraDrawn623.Note + ": " + Shot("gora623p-" + kind + "-off") + ".");
                    _goraOffDone623 = true;
                    _goraOffSet623.Add(kind);
                    GoraEndOff623();
                    return;
                }
                if (kind == null) { _goraSeen623 = null; return; }
                if (_goraDone623.Contains(kind) || !ShotWanted()) return;
                if (!GoraOnMap623()) { _goraSeen623 = null; return; }   // 299r3 (R2-69): tylko na mapie (nie w trakcie ladowania misji)
                string menuNow = Cur624();
                if (!string.Equals(_goraSeen623, kind, StringComparison.Ordinal) || !string.Equals(_goraMenu623, menuNow, StringComparison.Ordinal))
                {
                    _goraSeen623 = kind; _goraMenu623 = menuNow; _goraSeenAt623 = Environment.TickCount;
                    // 299r3 recenzja (R2-69): spotkanie - CrashScribe wstrzymany na czas pary (bramka 1,5 s + render + czysta klatka, potem -off)
                    if (kind == "spotkanie" && !_goraCs623 && CsHoldShort299()) { _goraCs623 = true; _goraCsAt623 = Environment.TickCount; }
                    else if (kind == "spotkanie" && !_goraCs623) CsAttackHold299("gora623", 15000);   // 299r4: etap Battle - krok Attack wstrzymany od razu
                    return;
                }
                bool drawn = _goraDrawn623.Drawn(GoraShotKey623(kind, applied));   // 623u: styl na zdjeciu dopiero po wyrenderowaniu
                if (unchecked(Environment.TickCount - _goraSeenAt623) < 1500) return;
                if (!applied)
                {
                    if (!_goraSkipLogged623) { _goraSkipLogged623 = true; Log.Info(P + "zdjecie gornej nakladki 623p POMINIETE - nakladka nie w stylu (" + MenuOverlaySkin623.PhotoNote() + ")."); }
                    return;
                }
                if (Card5.IsOpen || Card5Ask.AnyActive()) return;   // karta nad mapa - zdjecie pozniej
                if (_pairMenu623 != null || !drawn) return;   // 623u: karta menu chwilowo w drugim ukladzie albo stan jeszcze nie narysowany
                if (_menuOff623 != null || _gs299Owners > 0) return;   // 299r3: karta menu albo widok chwilowo bez warstwy globalnej
                // 299r4 (R3-82 "gora623p-osada: -off z inna kamera"; R3-83 "brak gora623p-spotkanie"): czas STOP, kamera stoi od 0,6 s; w menu spotkania
                // CrashScribe (etap Battle - bez wstrzymania krokow) nie klika Attack do konca pary
                PairFreeze299("gora623");
                if (kind == "spotkanie" && !_goraCs623) CsAttackHold299("gora623", 15000);
                if (!CamStill299()) return;
                if (!Prime299("g|" + kind)) return;   // 299r3 (R2-70/71): czysta klatka - logi, zwoje, dymki (Food in the stores), kursor, portrety notabli
                _goraDone623.Add(kind);
                Log.Info(P + "zdjecie gornej nakladki 623p (" + MenuOverlaySkin623.PhotoNote() + ", menu " + (menuNow ?? "-") + ")" + _goraDrawn623.Note + ": " + Shot("gora623p-" + kind) + ".");
                // 299r3 (R2-71): para -off dla kazdego rodzaju (dotad tylko pierwszy), od razu w tym samym menu
                if (!_goraOffSet623.Contains(kind))
                {
                    _goraOffKind623 = kind;
                    _goraOffMenu623 = menuNow;
                    _goraOffAt623 = Environment.TickCount;
                    _goraDrawn623.Reset();
                    MenuOverlaySkin623.PhotoSkin(0);   // chwilowo wyglad gry (klucz MCM bez zmian)
                }
                else { CsAttackFree299("gora623"); PairThaw299("gora623"); }   // 299r4 recenzja (4, 7): bez -off - wstrzymanie i czas od razu wracaja
            }
            catch (Exception e)
            {
                Stumble("GoraPhotoTick623", e);
                try { GoraEndOff623(); } catch { }
            }
        }

        private static void GoraShotStep623()
        {
            string k = MenuOverlaySkin623.Kind;
            if (_shotStage == 180)
            {
                if (k == null)
                {
                    Log.Info(P + "zdjecia gornej nakladki (623p) POMINIETE: gracz na mapie bez menu osady i spotkania (" + MenuOverlaySkin623.PhotoNote() + ")"
                             + " - otwarcie wymagaloby wjazdu do osady albo spotkania (czas, skutki); zdjecia robia sie same przy wejsciu w takie menu"
                             + " (raport618-gora623p-osada, -spotkanie, -armia i raz -[rodzaj]-off)"
                             + (_goraDone623.Count > 0 ? ", juz zrobione: " + string.Join(", ", new List<string>(_goraDone623).ToArray()) : "") + ".");
                    _shotStage = 99; _shotAt = _shotClock + 1.0f;
                    return;
                }
                _goraWait623 = 0;
                _shotStage = 181; _shotAt = _shotClock + 0.5f;
                return;
            }
            // 181: zdjecia robi tick nakladki (styl, potem bez stylu) - najwyzej 8 s
            bool pending = _goraOffKind623 != null || (k != null && MenuOverlaySkin623.Applied != 0 && !_goraDone623.Contains(k));
            if (pending && ++_goraWait623 < 16) { _shotAt = _shotClock + 0.5f; return; }
            if (_goraOffKind623 != null) { Log.Info(P + "gorna nakladka (623p) - zdjecie bez stylu nie skonczone w 8 s."); GoraEndOff623(); }
            Log.Info(P + "zdjecia gornej nakladki (623p): " + (_goraDone623.Count > 0 ? string.Join(", ", new List<string>(_goraDone623).ToArray()) : "brak") + (_goraOffDone623 ? " + bez stylu" : "")
                     + " (" + MenuOverlaySkin623.PhotoNote() + ").");
            _shotStage = 99; _shotAt = _shotClock + 1.0f;
        }
    }
}
