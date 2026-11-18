using System;

namespace Armoury
{
    /// <summary>
    /// 622a - zdjecia wspolnego okienka na karcie (Card5Ask) pod ta sama flaga co 618/619 (CrashScribe/armoury-raport618.flag, CrashScribe/zdjecia/raport618/),
    /// etapy 70-76 po kartach 619 (przed koncem): raport618-karta5-okienko-lista (dawne okienko "Review the army" - wybor jednego), -okienko-strona (strona "Your men" -
    /// tekst i dwa przyciski), -okienko-wiele (typy wojska druzyny z portretami - wybor kilku, dwa pierwsze zaznaczone do zdjecia). Prawdziwe dane biezacej gry,
    /// przyciski kart bez akcji. Nie da sie (gracz w osadzie/bitwie/na morzu, inne okno, brak szeregowych) - linia "POMINIETA" i dalej, gra bez zmian.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _askShots622;
        private static int _askWait622;

        private static void AskShotStep622()
        {
            string why;
            switch (_shotStage)
            {
                case 70:
                case 72:
                case 74:
                    {
                        string what = _shotStage == 70 ? "lista" : _shotStage == 72 ? "strona" : "wiele";
                        Card5Ask.PhotoClose();   // karta poprzedniego zdjecia
                        why = _shotStage == 74 ? Card5Ask.PhotoTroops() : ArmyReview.PhotoAsk622(what);
                        if (why != null)
                        {
                            Log.Info(P + "karta 5 okienka (622a) - " + what + " POMINIETA: " + why + ".");
                            _shotStage = _shotStage == 74 ? 99 : _shotStage + 2; _shotAt = _shotClock + 0.5f;
                            return;
                        }
                        _askWait622 = 0;
                        _shotStage++; _shotAt = _shotClock + 2.0f;
                        return;
                    }
                case 71:
                case 73:
                case 75:
                    {
                        string what = _shotStage == 71 ? "lista" : _shotStage == 73 ? "strona" : "wiele";
                        if (!Card5Ask.PhotoOpen)
                        {
                            if (Card5Ask.PhotoPending && ++_askWait622 < 8) { _shotAt = _shotClock + 0.5f; return; }
                            Log.Info(P + "karta 5 okienka (622a) - " + what + " nie otwarta (szczegoly wyzej w logu).");
                            Card5Ask.PhotoClose();
                            _shotStage = _shotStage == 75 ? 99 : _shotStage + 1; _shotAt = _shotClock + 0.5f;
                            return;
                        }
                        if (_shotStage == 75 && _askWait622 < 100)
                        {
                            Card5Ask.PhotoSelect(2);   // znaczki zaznaczenia widac na zdjeciu
                            _askWait622 = 100; _shotAt = _shotClock + 1.0f;
                            return;
                        }
                        Log.Info(P + "zdjecie karty 5 okienka (622a) - " + what + ": " + Shot("karta5-okienko-" + what) + ".");
                        _shotStage++; _shotAt = _shotClock + 1.0f;   // karta zdjeta w nastepnym etapie (silnik pisze zrzut z tej klatki)
                        return;
                    }
                default:
                    Card5Ask.PhotoClose();
                    Log.Info(P + "karty 5 okienka (622a) po zdjeciach zamkniete.");
                    _shotStage = 99; _shotAt = _shotClock + 1.0f;
                    return;
            }
        }
    }
}
