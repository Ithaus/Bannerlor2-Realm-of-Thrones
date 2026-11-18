namespace Armoury
{
    /// <summary>
    /// 623c - zdjecia dolnego paska mapy w kazdym stylu pod ta sama flaga co 618/619/622 (CrashScribe\armoury-raport618.flag, autotest LogGate 1/2), etapy 150-152,
    /// PIERWSZE po 30 s na czystej mapie (przed oknem 618): styl wymuszony na chwile (MapBarSkin623.PhotoStyle) 1, 2, 3, 4, 5 i Off, po 2 s zdjecie
    /// raport618-pasek623-1 .. -5 i raport618-pasek623-off; potem z powrotem ustawienie gracza (klucz MapBarStyle623 w MCM nietkniety). Nic poza wygladem paska.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _barShots623;
        private static int _barIdx623;
        private static readonly int[] BarStyles623 = { 1, 2, 3, 4, 5, 0 };

        private static void BarShotStep623()
        {
            switch (_shotStage)
            {
                case 150:
                    _barIdx623 = 0;
                    MapBarSkin623.PhotoStyle(BarStyles623[0]);
                    _shotStage = 151; _shotAt = _shotClock + 2.0f;
                    return;
                case 151:
                    {
                        int st = BarStyles623[_barIdx623];
                        Log.Info(P + "zdjecie paska mapy 623c (" + MapBarSkin623.PhotoNote() + "): " + Shot("pasek623-" + (st == 0 ? "off" : st.ToString())) + ".");
                        _barIdx623++;
                        if (_barIdx623 < BarStyles623.Length)
                        {
                            MapBarSkin623.PhotoStyle(BarStyles623[_barIdx623]);
                            _shotAt = _shotClock + 2.0f;
                            return;
                        }
                        _shotStage = 152; _shotAt = _shotClock + 0.5f;
                        return;
                    }
                default:
                    MapBarSkin623.PhotoStyle(-1);
                    Log.Info(P + "zdjecia paska mapy 623c gotowe (raport618-pasek623-1..5, -off); styl wedlug MCM; dalej okno 618.");
                    _shotStage = 0; _shotRun = false; _shotAt = _shotClock + 2.0f; _shotReady = 0f;   // 623h: licznik czystej mapy od zera - naprawde 2 s po przywroceniu paska
                    _shotNeed = 2f;   // 623g: dalej po 2 s czystej mapy (nie 30 s od nowa) - karta rachunku i dymek 623e zanim autotest wjedzie do osady
                    return;
            }
        }
    }
}
