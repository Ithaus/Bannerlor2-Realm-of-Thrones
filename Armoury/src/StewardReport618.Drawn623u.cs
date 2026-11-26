using System;

namespace Armoury
{
    /// <summary>
    /// 623u - ZDJECIE DOPIERO PO WYRENDEROWANIU ZMIANY. Utilities.TakeScreenshot zapisuje ostatnia narysowana klatke. W at-623t (03:41:38-03:41:45) przy
    /// wjezdzie do Meereen i swicie (dlugie klatki - doba kampanii, wczytania zachowan) zdjecia mialy stan sprzed kilku sekund: "karta5-menu-lewo-town"
    /// pokazywalo mape bez menu, "gora623p-osada" karte wozowni zamknieta sekunde wczesniej, "gora623p-osada-off" i "karta5-menu-lewo-town_wait_menus"
    /// - nakladke w stylu i karte menu na srodku (stan z 03:41:39-41, sprzed powrotu na lewo i zdjecia stylu), choc kod juz ustawil lewo i wyglad gry.
    /// Odstep liczony zegarem (1,2 s / 1,5 s) mijal w JEDNEJ dlugiej klatce. Teraz kazde zdjecie karty menu i gornej nakladki czeka, az od ostatniej zmiany
    /// stanu (uklad karty, styl nakladki, karta nad menu) minely co najmniej 3 klatki, a 3 ostatnie byly bez zaciecia (krotsze niz 0,2 s); zapas - 8 s od zmiany.
    /// Recenzja 623u: 5 spokojnych klatek i co najmniej 250 ms od zmiany (watek renderu bywa kilka klatek z tylu); zapas 5 s - krotszy niz limity
    /// czekania na zdjecie (9 s), wiec przy stale dlugich klatkach zdjecie powstaje z dopiskiem "(zapas 5 s)" w logu.
    /// </summary>
    internal static partial class StewardReport618
    {
        private const int DrawnFrames623 = 5;
        private const int DrawnMinMs623 = 250;
        private const float CalmDt623 = 0.2f;
        private const int DrawnSpareMs623 = 5000;

        private static int _frame623, _calm623;

        private static void FrameCount623(float dt)
        {
            _frame623++;
            _calm623 = dt > 0f && dt < CalmDt623 ? _calm623 + 1 : 0;
        }

        /// <summary>Znacznik stanu do zdjecia: zmiana klucza = nowy poczatek odliczania klatek.</summary>
        private sealed class Steady623
        {
            private string _key;
            private int _frame, _tick, _seen;

            /// <summary>true - stan "key" trwa od co najmniej 3 klatek i 3 ostatnie klatki byly spokojne (albo 8 s od zmiany). Wolane co klatke; przerwa
            /// w wolaniu (widok bez ticku) - odliczanie od nowa.</summary>
            internal bool Drawn(string key)
            {
                Spare = false;
                // 299r2 (kryt-r1 A1/A8): ekran ladowania na wierzchu - nic nie jest "wyrenderowane" (gora623p-osada i karta5-menu-lewo-encounter /
                // -prisoner_wait w 299r1 = ekran ladowania, piksel w piksel jak menu-ladowanie); odliczanie od nowa po zejsciu ekranu ladowania
                bool loading = false;
                try { loading = TaleWorlds.Engine.LoadingWindow.IsLoadingWindowActive; } catch { }
                if (loading) { _key = null; _seen = _frame623; return false; }
                bool gap = unchecked(_frame623 - _seen) > 2;
                _seen = _frame623;
                if (gap || !string.Equals(key, _key, StringComparison.Ordinal))
                {
                    _key = key; _frame = _frame623; _tick = Environment.TickCount;
                    return false;
                }
                int ms = unchecked(Environment.TickCount - _tick);
                if (unchecked(_frame623 - _frame) >= DrawnFrames623 && _calm623 >= DrawnFrames623 && ms >= DrawnMinMs623) return true;
                if (ms >= DrawnSpareMs623) { Spare = true; return true; }
                return false;
            }

            /// <summary>Recenzja 623u: ostatnie true z zapasu czasu (klatki ciagle dlugie) - do dopisku w logu.</summary>
            internal bool Spare { get; private set; }

            internal string Note { get { return Spare ? " (zapas 5 s - klatki ciagle dlugie)" : ""; } }

            internal void Reset() { _key = null; Spare = false; }
        }
    }
}
