namespace Armoury
{
    /// <summary>
    /// 623c - zdjecia dolnego paska mapy w kazdym stylu pod ta sama flaga co 618/619/622 (CrashScribe\armoury-raport618.flag, autotest LogGate 1/2), etapy 150-152,
    /// PIERWSZE po 30 s na czystej mapie (przed oknem 618): styl wymuszony na chwile (MapBarSkin623.PhotoStyle) 1-5, 6-9 (299r1: rodzina B) i Off, po 2 s zdjecie
    /// raport618-pasek623-1 .. -9 i raport618-pasek623-off; potem z powrotem ustawienie gracza (klucz MapBarStyle623 w MCM nietkniety). Nic poza wygladem paska.
    /// 623m: potem styl 1 z kazda opcja ozdobnikow (raport618-pasek623-1-orn0 .. -orn3: brak, sam sznur, arras i sznur, arras, sznur i choragwie); klucz
    /// MapBarOrnaments623 tez nietkniety - po zdjeciach styl i ozdobniki wedlug ustawien gracza.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _barShots623;
        private static int _barIdx623;
        private static readonly int[] BarStyles623 = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 0, 1, 1, 1, 1 };   // 299r1: 6..9 = rodzina B (zdjecia pasek623-6 .. -9)
        private static readonly int[] BarOrns623 = { -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, 0, 1, 2, 3 };   // 623m: -1 = ozdobniki gracza

        private static void BarShotStep623()
        {
            switch (_shotStage)
            {
                case 150:
                    _barIdx623 = 0;
                    PairFreeze299("pasek623");   // 299r5 (R4-85 "pasek -off inna godzina"): czas STOP na cala serie stylow (te sama godzina na kazdym zdjeciu)
                    MapBarSkin623.PhotoStyle(BarStyles623[0], BarOrns623[0]);
                    _shotStage = 151; _shotAt = _shotClock + 2.0f;
                    return;
                case 151:
                    {
                        int st = BarStyles623[_barIdx623], orn = BarOrns623[_barIdx623];
                        string nm = "pasek623-" + (st == 0 ? "off" : st.ToString()) + (orn >= 0 ? "-orn" + orn : "");
                        PairFreeze299("pasek623");   // 299r5 recenzja (1): odswiezenie co krok - zapas 20 s w PairFreezeFrame299 nie odmrozi czasu w srodku serii (14 zdjec)
                        if (!Calm299("bar|" + nm, true)) { _shotAt = _shotClock + 0.1f; return; }   // 299r4 (R3-80): kursor w neutralnym miejscu, dymek osady zgaszony
                        if (CalmSkip299 == null) Log.Info(P + "zdjecie paska mapy 623c (" + MapBarSkin623.PhotoNote() + "): " + Shot(nm) + ".");   // 299r4 recenzja (8): bez spokoju - POMINIETE (linia BLAD w Calm299)
                        _barIdx623++;
                        if (_barIdx623 < BarStyles623.Length)
                        {
                            MapBarSkin623.PhotoStyle(BarStyles623[_barIdx623], BarOrns623[_barIdx623]);
                            _shotAt = _shotClock + 2.0f;
                            return;
                        }
                        _shotStage = 152; _shotAt = _shotClock + 0.5f;
                        return;
                    }
                default:
                    MapBarSkin623.PhotoStyle(-1);
                    PairThaw299("pasek623");
                    Log.Info(P + "zdjecia paska mapy 623c gotowe (raport618-pasek623-1..9, -off, -1-orn0..3); styl i ozdobniki wedlug MCM; dalej dziennik na pergaminie 623i.");
                    _shotStage = 160; _shotAt = _shotClock + 1.0f;   // 623i: dziennik na pergaminie w trzech stanach, dalej na tej samej czystej mapie
                    return;
            }
        }
    }
}
