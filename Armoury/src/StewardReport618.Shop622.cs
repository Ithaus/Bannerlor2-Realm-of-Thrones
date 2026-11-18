namespace Armoury
{
    /// <summary>
    /// 622c - zdjecia kart sklepow i ksiag (ShopCards622.PhotoOpenAt) pod ta sama flaga co 618/619/622a/b, etapy 110-111 po zdjeciach 622b: po kolei kazda karta
    /// z ShopCards622.PhotoNames (raport618-karta5-sklep-wozownia, -markietani, -kuznia, -naprawy, -bank, -pozyczka-miasta, -dlugi-rady, -jency, -musztra).
    /// Prawdziwe dane biezacej gry, przyciski kart bez akcji. Nie da sie - linia "POMINIETA" z powodem i nastepna karta, gra bez zmian.
    /// 622d: dalej karty karczm, wiosek i ksiegi wsi (LedgerCards622) - ta sama lista PhotoNames, pliki raport618-karta5-sklep-karczma, -zajazd, -tablica, -plotki,
    /// -wioska-poboczna, -wioska-wrogo, -wioska-wlasna, -wioska-przeglad, -dom-wioska, -ksiega-wsi, -qohor, -kryjowka, -dom-rodzinny (okup-turnieju - zawsze POMINIETA).
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _shopShots622;
        private static int _shopIdx622;

        private static void ShopShotStep622()
        {
            switch (_shotStage)
            {
                case 110:
                    {
                        ShopCards622.PhotoClose();
                        if (_shopIdx622 >= ShopCards622.PhotoNames.Length)
                        {
                            Log.Info(P + "karty sklepow i ksiag (622c) po zdjeciach zamkniete.");
                            _shotStage = 99; _shotAt = _shotClock + 1.0f;
                            return;
                        }
                        string what = ShopCards622.PhotoNames[_shopIdx622];
                        string why = ShopCards622.PhotoOpenAt(_shopIdx622);
                        if (why != null)
                        {
                            Log.Info(P + "karta sklepu/ksiegi (622c) - " + what + " POMINIETA: " + why + ".");
                            _shopIdx622++; _shotAt = _shotClock + 0.5f;
                            return;
                        }
                        _shotStage = 111; _shotAt = _shotClock + 2.0f;
                        return;
                    }
                case 111:
                    {
                        string what = ShopCards622.PhotoNames[_shopIdx622];
                        if (!ShopCards622.PhotoOpen)
                        {
                            Log.Info(P + "karta sklepu/ksiegi (622c) - " + what + " zamknieta przed zdjeciem.");
                            _shopIdx622++; _shotStage = 110; _shotAt = _shotClock + 0.5f;
                            return;
                        }
                        Log.Info(P + "zdjecie karty sklepu/ksiegi (622c) - " + what + ": " + Shot("karta5-sklep-" + what) + ".");
                        _shopIdx622++; _shotStage = 110; _shotAt = _shotClock + 1.0f;   // karta zdjeta w etapie 110 (silnik pisze zrzut z tej klatki)
                        return;
                    }
                default:
                    ShopCards622.PhotoClose();
                    _shotStage = 99; _shotAt = _shotClock + 1.0f;
                    return;
            }
        }
    }
}
