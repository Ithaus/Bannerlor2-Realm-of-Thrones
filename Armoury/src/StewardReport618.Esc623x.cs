using System;

namespace Armoury
{
    /// <summary>
    /// 623x - zdjecia menu Esc mapy kampanii pod ta sama flaga co 618/619/622/623 (CrashScribe\armoury-raport618.flag), etapy 195-199, zaraz po dymkach gry 623n
    /// (ta sama czysta mapa). Menu otwierane prawdziwa droga gry (MapScreen.OpenEscapeMenu - ta sama co klawisz Esc): najpierw wymuszone na pergaminie
    /// (EscapeMenu623.PhotoMode = 1), po 1,5 s zdjecie raport618-menu623x-esc, zamkniecie; potem wymuszony wyglad gry/ROT (PhotoMode = 0) - zdjecie
    /// raport618-menu623x-esc-off. Klucz MCM EscapeMenuParchment623 nietkniety; na koncu PhotoMode = -1 (wedlug MCM). Dalej okno 618 jak po 623n.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static void EscShotStep623x()
        {
            try
            {
                switch (_shotStage)
                {
                    case 195:
                        {
                            Log.Info(P + "zdjecia menu Esc 623x: klucz EscapeMenuParchment623 " + (Settings.Current != null && Settings.Current.EscapeMenuParchment623 ? "TAK" : "NIE")
                                     + " (na zdjeciu wymuszony), latka " + EscapeMenu623.StatusText + ".");
                            EscapeMenu623.PhotoMode = 1;
                            string why = EscapeMenu623.PhotoOpen();
                            if (why != null)
                            {
                                Log.Info(P + "zdjecie menu Esc 623x pominiete - " + why + ".");
                                _shotStage = 199; _shotAt = _shotClock + 0.2f;
                                return;
                            }
                            _shotStage = 196; _shotAt = _shotClock + 1.5f;
                            return;
                        }
                    case 196:
                        Log.Info(P + "zdjecie menu Esc 623x (" + (EscapeMenu623.LastWasOurs ? "pergamin" : "MENU GRY - zapas, patrz linia 'Menu Esc na pergaminie'") + "): "
                                 + Shot("menu623x-esc") + ".");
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
                            _shotStage = 198; _shotAt = _shotClock + 1.5f;
                            return;
                        }
                    case 198:
                        Log.Info(P + "zdjecie menu Esc gry 623x (wyglad gry/ROT, klucz NIE): " + Shot("menu623x-esc-off") + ".");
                        EscapeMenu623.PhotoClose();
                        _shotStage = 199; _shotAt = _shotClock + 0.5f;
                        return;
                    default:
                        EscapeMenu623.PhotoClose();
                        EscapeMenu623.PhotoMode = -1;
                        Log.Info(P + "zdjecia menu Esc 623x gotowe (raport618-menu623x-esc, -esc-off); menu zamkniete, wyglad wedlug MCM; dalej okno 618.");
                        _shotStage = 0; _shotRun = false; _shotAt = _shotClock + 2.0f; _shotReady = 0f;   // 623h: licznik czystej mapy od zera - naprawde 2 s po zdjeciach
                        _shotNeed = 2f;   // 623g: dalej po 2 s czystej mapy (nie 30 s od nowa)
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
