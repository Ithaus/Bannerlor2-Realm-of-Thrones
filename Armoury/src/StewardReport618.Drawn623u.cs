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
    /// </summary>
    internal static partial class StewardReport618
    {
        private const int DrawnFrames623 = 3;
        private const float CalmDt623 = 0.2f;
        private const int DrawnSpareMs623 = 8000;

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
                bool gap = unchecked(_frame623 - _seen) > 2;
                _seen = _frame623;
                if (gap || !string.Equals(key, _key, StringComparison.Ordinal))
                {
                    _key = key; _frame = _frame623; _tick = Environment.TickCount;
                    return false;
                }
                if (unchecked(Environment.TickCount - _tick) >= DrawnSpareMs623) return true;
                return unchecked(_frame623 - _frame) >= DrawnFrames623 && _calm623 >= DrawnFrames623;
            }

            internal void Reset() { _key = null; }
        }
    }
}
