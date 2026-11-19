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

        /// <summary>623u: klucz stanu ekranu dla zdjecia nakladki - rodzaj, styl, karta nad mapa, para zdjec karty menu (chwilowo drugi uklad karty).</summary>
        private static string GoraShotKey623(string kind, bool applied)
        {
            return (kind ?? "-") + "|" + (applied ? "S" : "G") + ((Card5.IsOpen || Card5Ask.AnyActive()) ? "k" : "-") + (_pairMenu623 != null ? "p" : "-");
        }

        internal static void GoraGameEnd623()
        {
            if (_goraOffKind623 != null) MenuOverlaySkin623.PhotoSkin(-1);
            _goraShots623 = false; _goraDone623.Clear(); _goraSeen623 = null; _goraOffKind623 = null; _goraOffDone623 = false; _goraSkipLogged623 = false; _goraWait623 = 0;
        }

        private static void GoraEndOff623()
        {
            _goraOffKind623 = null;
            MenuOverlaySkin623.PhotoSkin(-1);
        }

        /// <summary>Z MenuOverlaySkin623.AppTick co klatke: kind - rodzaj nakladki (null - brak), applied - nakladka w stylu. Bez flagi - jedno porownanie.</summary>
        internal static void GoraPhotoTick623(string kind, bool applied)
        {
            try
            {
                if (_goraOffKind623 != null)
                {
                    int el = unchecked(Environment.TickCount - _goraOffAt623);
                    if (!string.Equals(kind, _goraOffKind623, StringComparison.Ordinal))
                    {
                        Log.Info(P + "gorna nakladka (623p) - " + _goraOffKind623 + ": zdjecie bez stylu przepadlo (nakladka zmieniona na " + (kind ?? "brak") + ").");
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
                    Log.Info(P + "zdjecie gornej nakladki 623p BEZ stylu (" + MenuOverlaySkin623.PhotoNote() + ")" + _goraDrawn623.Note + ": " + Shot("gora623p-" + kind + "-off") + ".");
                    _goraOffDone623 = true;
                    GoraEndOff623();
                    return;
                }
                if (kind == null) { _goraSeen623 = null; return; }
                if (_goraDone623.Contains(kind) || !ShotWanted()) return;
                if (!string.Equals(_goraSeen623, kind, StringComparison.Ordinal)) { _goraSeen623 = kind; _goraSeenAt623 = Environment.TickCount; return; }
                bool drawn = _goraDrawn623.Drawn(GoraShotKey623(kind, applied));   // 623u: styl na zdjeciu dopiero po wyrenderowaniu
                if (unchecked(Environment.TickCount - _goraSeenAt623) < 1500) return;
                if (!applied)
                {
                    if (!_goraSkipLogged623) { _goraSkipLogged623 = true; Log.Info(P + "zdjecie gornej nakladki 623p POMINIETE - nakladka nie w stylu (" + MenuOverlaySkin623.PhotoNote() + ")."); }
                    return;
                }
                if (Card5.IsOpen || Card5Ask.AnyActive()) return;   // karta nad mapa - zdjecie pozniej
                if (_pairMenu623 != null || !drawn) return;   // 623u: karta menu chwilowo w drugim ukladzie albo stan jeszcze nie narysowany
                _goraDone623.Add(kind);
                Log.Info(P + "zdjecie gornej nakladki 623p (" + MenuOverlaySkin623.PhotoNote() + ")" + _goraDrawn623.Note + ": " + Shot("gora623p-" + kind) + ".");
                if (!_goraOffDone623)
                {
                    _goraOffKind623 = kind;
                    _goraOffAt623 = Environment.TickCount;
                    _goraDrawn623.Reset();
                    MenuOverlaySkin623.PhotoSkin(0);   // chwilowo wyglad gry (klucz MCM bez zmian)
                }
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
