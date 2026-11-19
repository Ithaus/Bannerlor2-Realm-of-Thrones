namespace Armoury
{
    /// <summary>
    /// 622h - zdjecia kart ksiegi rodu, ksiegi floty i wyboru Kroniki pod ta sama flaga co 618/619/622a-g (CrashScribe\armoury-raport618.flag, autotest LogGate 1/2),
    /// etapy 140-146 po zdjeciach 622g:
    ///  - raport618-karta5-ksiega-rodu: prawdziwy rod gracza (wszystko rozwiniete);
    ///  - raport618-karta5-ksiega-floty: prawdziwe statki rodu gracza; rod bez statkow - "POMINIETA" (statkow nie kupujemy - zloto, skutki);
    ///  - raport618-karta5-decyzja-kronika-wybor: pierwszy wiersz Kroniki z opcjami z danych (karta zdjecia Card5Ask - przyciski bez akcji, bez stanu Kroniki).
    /// Zamkniecie = zwykle zamkniecie karty, gra bez zmian.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _ledgerShots622;

        private static void LedgerShotStep622()
        {
            switch (_shotStage)
            {
                case 140:
                    {
                        string why = ClanLedger622.PhotoOpen622();
                        if (why != null) { Log.Info(P + "karta ksiegi rodu (622h) POMINIETA: " + why + "."); _shotStage = 142; _shotAt = _shotClock + 0.5f; return; }
                        _shotStage = 141; _shotAt = _shotClock + 2.5f;
                        return;
                    }
                case 141:
                    if (ClanLedger622.PhotoIsOpen) Log.Info(P + "zdjecie karty ksiegi rodu (622h, uklad " + Card5.PlaceNote623 + "): " + Shot("karta5-ksiega-rodu") + ".");
                    else Log.Info(P + "karta ksiegi rodu (622h) zamknieta przed zdjeciem.");
                    _shotStage = 142; _shotAt = _shotClock + 1.0f;
                    return;
                case 142:
                    {
                        ClanLedger622.PhotoClose();
                        string why = FleetLedger622.PhotoOpen622();
                        if (why != null) { Log.Info(P + "karta ksiegi floty (622h) POMINIETA: " + why + "."); _shotStage = 144; _shotAt = _shotClock + 0.5f; return; }
                        _shotStage = 143; _shotAt = _shotClock + 2.5f;
                        return;
                    }
                case 143:
                    if (FleetLedger622.PhotoIsOpen) Log.Info(P + "zdjecie karty ksiegi floty (622h, uklad " + Card5.PlaceNote623 + "): " + Shot("karta5-ksiega-floty") + ".");
                    else Log.Info(P + "karta ksiegi floty (622h) zamknieta przed zdjeciem.");
                    _shotStage = 144; _shotAt = _shotClock + 1.0f;
                    return;
                case 144:
                    {
                        FleetLedger622.PhotoClose();
                        string why = Chronicle.PhotoChoice622();
                        if (why != null) { Log.Info(P + "karta wyboru Kroniki (622h) POMINIETA: " + why + "."); _shotStage = 146; _shotAt = _shotClock + 0.5f; return; }
                        _shotStage = 145; _shotAt = _shotClock + 2.5f;
                        return;
                    }
                case 145:
                    if (Card5Ask.PhotoOpen) Log.Info(P + "zdjecie karty wyboru Kroniki (622h): " + Shot("karta5-decyzja-kronika-wybor") + ".");
                    else Log.Info(P + "karta wyboru Kroniki (622h) nie otworzyla sie przed zdjeciem.");
                    _shotStage = 146; _shotAt = _shotClock + 1.0f;
                    return;
                default:
                    ClanLedger622.PhotoClose();
                    FleetLedger622.PhotoClose();
                    Card5Ask.PhotoClose();
                    Log.Info(P + "karty 622h (ksiega rodu, ksiega floty, wybor Kroniki) - zdjecia gotowe albo pominiete.");
                    _shotStage = 99; _shotAt = _shotClock + 1.0f;
                    return;
            }
        }
    }
}
