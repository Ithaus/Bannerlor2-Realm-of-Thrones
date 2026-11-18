namespace Armoury
{
    /// <summary>
    /// 622b - zdjecia kart decyzji (Card5Ask karta decyzji) pod ta sama flaga co 618/619/622a (CrashScribe/armoury-raport618.flag, CrashScribe/zdjecia/raport618/),
    /// etapy 80-82 po zdjeciach 622a: po kolei kazda karta z DecisionPhotos622.Names (raport618-karta5-decyzja-okup-obronca, -okup-oblegajacy, -rody-do-korony,
    /// -unia-polnocy, -reach-do-korony, -sukcesja, -poslaniec, -ziemia-lista, -ziemia-oferta, -pozyczka-korony, -twierdza-374, -przejscie-384). Prawdziwe obiekty
    /// biezacej gry, przyciski kart bez akcji. Nie da sie - linia "POMINIETA" z powodem i nastepna karta, gra bez zmian.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _decShots622;
        private static int _decIdx622, _decWait622;

        private static void DecisionShotStep622()
        {
            switch (_shotStage)
            {
                case 80:
                    {
                        Card5Ask.PhotoClose();
                        if (_decIdx622 >= DecisionPhotos622.Names.Length)
                        {
                            Log.Info(P + "karty decyzji (622b) po zdjeciach zamkniete.");
                            _shotStage = 99; _shotAt = _shotClock + 1.0f;
                            return;
                        }
                        string what = DecisionPhotos622.Names[_decIdx622];
                        string why = DecisionPhotos622.Open(_decIdx622);
                        if (why != null)
                        {
                            Log.Info(P + "karta decyzji (622b) - " + what + " POMINIETA: " + why + ".");
                            _decIdx622++; _shotAt = _shotClock + 0.5f;
                            return;
                        }
                        _decWait622 = 0;
                        _shotStage = 81; _shotAt = _shotClock + 2.0f;
                        return;
                    }
                case 81:
                    {
                        string what = DecisionPhotos622.Names[_decIdx622];
                        if (!Card5Ask.PhotoOpen)
                        {
                            if (Card5Ask.PhotoPending && ++_decWait622 < 8) { _shotAt = _shotClock + 0.5f; return; }
                            Log.Info(P + "karta decyzji (622b) - " + what + " nie otwarta (szczegoly wyzej w logu).");
                            _decIdx622++; _shotStage = 80; _shotAt = _shotClock + 0.5f;
                            return;
                        }
                        Log.Info(P + "zdjecie karty decyzji (622b) - " + what + ": " + Shot("karta5-decyzja-" + what) + ".");
                        _decIdx622++; _shotStage = 80; _shotAt = _shotClock + 1.0f;   // karta zdjeta w etapie 80 (silnik pisze zrzut z tej klatki)
                        return;
                    }
                default:
                    Card5Ask.PhotoClose();
                    _shotStage = 99; _shotAt = _shotClock + 1.0f;
                    return;
            }
        }
    }
}
