using System;

namespace Armoury
{
    /// <summary>
    /// 623x - zdjecia menu Esc mapy kampanii pod ta sama flaga co 618/619/622/623 (CrashScribe\armoury-raport618.flag), etapy 195-199, zaraz po dymkach gry 623n
    /// (ta sama czysta mapa). Menu otwierane prawdziwa droga gry (MapScreen.OpenEscapeMenu - ta sama co klawisz Esc): najpierw wymuszone na pergaminie
    /// (EscapeMenu623.PhotoMode = 1), po 1,5 s zdjecie raport618-menu623x-esc, zamkniecie; potem wymuszony wyglad gry/ROT (PhotoMode = 0) - zdjecie
    /// raport618-menu623x-esc-off. Klucz MCM EscapeMenuParchment623 nietkniety; na koncu PhotoMode = -1 (wedlug MCM). Dalej okno 618 jak po 623n.
    /// 623z (at-623z 10:17:11-17): autotest CrashScribe (HandleEscMenu) zamyka KAZDE menu Esc mapy po 1 s widocznosci ("OKNO menu Esc gry ... -> zamykam
    /// [Return to the Game]") - zdjecie po 1,5 s lapalo mape bez menu. Teraz zdjecie, gdy menu stoi co najmniej 5 klatek i 250 ms (jak 623u), najpozniej
    /// po 850 ms; menu zamkniete przed zdjeciem - linia z powodem zamiast pustego zdjecia.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static int _escOpenTick623x, _escOpenFrame623x;

        /// <summary>623z: start odliczania od otwarcia menu (zdjecie przed zamknieciem przez autotest CrashScribe po 1 s).</summary>
        private static void EscOpened623x()
        {
            _escOpenTick623x = Environment.TickCount;
            _escOpenFrame623x = _frame623;
        }

        /// <summary>623z: true - etap zrobiony (zdjecie albo linia, ze menu juz zamkniete); false - jeszcze za wczesnie, ten sam etap w nastepnym kroku.</summary>
        private static bool EscShot623x(string kind, string label)
        {
            int ms = unchecked(Environment.TickCount - _escOpenTick623x);
            int frames = unchecked(_frame623 - _escOpenFrame623x);
            if (!EscapeMenu623.PhotoIsOpen)
            {
                Log.Info(P + "zdjecie menu Esc 623x (" + kind + ") POMINIETE - menu zamkniete przed zdjeciem po " + ms + " ms (" + frames
                         + " klatek; zamknal je ktos inny - autotest CrashScribe zamyka menu Esc gry po 1 s widocznosci).");
                return true;
            }
            if ((frames < DrawnFrames623 || ms < DrawnMinMs623) && ms < 850) return false;
            Log.Info(P + "zdjecie menu Esc 623x (" + label + ", po " + ms + " ms, " + frames + " klatek od otwarcia): " + Shot(kind) + ".");
            return true;
        }

        private static void EscShotStep623x()
        {
            try
            {
                switch (_shotStage)
                {
                    case 195:
                        {
                            Log.Info(P + "zdjecia menu Esc 623x: klucz EscapeMenuParchment623 " + (Settings.Current != null && Settings.Current.EscapeMenuParchment623 ? "TAK" : "NIE")
                                     + " (na zdjeciu wymuszony), latka " + EscapeMenu623.StatusText + " - liczniki przed otwarciem.");
                            EscapeMenu623.PhotoMode = 1;
                            string why = EscapeMenu623.PhotoOpen();
                            if (why != null)
                            {
                                Log.Info(P + "zdjecie menu Esc 623x pominiete - " + why + ".");
                                _shotStage = 199; _shotAt = _shotClock + 0.2f;
                                return;
                            }
                            EscOpened623x();
                            _shotStage = 196; _shotAt = _shotClock + 0.5f;
                            return;
                        }
                    case 196:
                        if (!EscShot623x("menu623x-esc", EscapeMenu623.LastWasOurs ? "pergamin" : "MENU GRY - zapas, patrz linia 'Menu Esc na pergaminie'")) { _shotAt = _shotClock; return; }
                        EscapeMenu623.PhotoClose();
                        EscapeMenu623.PhotoMode = 0;
                        _shotStage = 197; _shotAt = _shotClock + 1.0f;
                        return;
                    case 197:
                        {
                            string why = EscapeMenu623.PhotoOpen();
                            if (why != null)
                            {
                                Log.Info(P + "zdjecie menu Esc gry 623x pominiete - " + why + ".");
                                _shotStage = 199; _shotAt = _shotClock + 0.2f;
                                return;
                            }
                            EscOpened623x();
                            _shotStage = 198; _shotAt = _shotClock + 0.5f;
                            return;
                        }
                    case 198:
                        if (!EscShot623x("menu623x-esc-off", EscapeMenu623.LastWasOurs ? "PERGAMIN mimo wymuszonego NIE" : "wyglad gry/ROT, klucz NIE")) { _shotAt = _shotClock; return; }
                        EscapeMenu623.PhotoClose();
                        _shotStage = 199; _shotAt = _shotClock + 0.5f;
                        return;
                    default:
                        EscapeMenu623.PhotoClose();
                        EscapeMenu623.PhotoMode = -1;
                        Log.Info(P + "zdjecia menu Esc 623x gotowe (raport618-menu623x-esc, -esc-off; latka " + EscapeMenu623.StatusText + "); menu zamkniete, wyglad wedlug MCM; dalej okno 618.");
                        _shotStage = 0; _shotRun = false; _shotAt = _shotClock + 2.0f; _shotReady = 0f;   // 623h: licznik czystej mapy od zera - naprawde 2 s po zdjeciach
                        _shotNeed = 2f;   // 623g: dalej po 2 s czystej mapy (nie 30 s od nowa); 623z: bez czystej mapy przez 30 s - dalej mimo to (ShotBlock623z)
                        return;
                }
            }
            catch (Exception e)
            {
                Stumble("EscShot623x", e);
                try { EscapeMenu623.PhotoClose(); } catch { }
                EscapeMenu623.PhotoMode = -1;
                _shotStage = 0; _shotRun = false; _shotAt = _shotClock + 2.0f; _shotReady = 0f; _shotNeed = 2f;
            }
        }
    }
}
