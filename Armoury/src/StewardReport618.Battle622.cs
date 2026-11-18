namespace Armoury
{
    /// <summary>
    /// 622g - zdjecia kart raportu bitwy i zbiorki armii pod ta sama flaga co 618/619/622a-f (CrashScribe\armoury-raport618.flag, autotest LogGate 1/2), etapy 130-134
    /// po zdjeciach kart menu (622e/f):
    ///  - raport618-karta5-raport-bitwy: karta raportu z ostatniej prawdziwej bitwy sesji (wszystko rozwiniete). Bez bitwy w sesji - "POMINIETA" z powodem
    ///    (bitwy nie wywolujemy - skutki); karta pokazuje sie sama po bitwie i zamyka po 1,5 s w autotescie;
    ///  - raport618-karta5-zbiorka-armii: karta zbiorki armii z prawdziwa armia gracza (wszystko rozwiniete). Gracz bez armii - "POMINIETA" (armii nie zakladamy -
    ///    wplywy, skutki). Przyciski kart bez klikania; zamkniecie = zwykle zamkniecie karty, gra bez zmian.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _battleShots622;

        private static void BattleShotStep622()
        {
            switch (_shotStage)
            {
                case 130:
                    {
                        string why = BattleReport622.PhotoOpen622();
                        if (why != null) { Log.Info(P + "karta raportu bitwy (622g) POMINIETA: " + why + "."); _shotStage = 132; _shotAt = _shotClock + 0.5f; return; }
                        _shotStage = 131; _shotAt = _shotClock + 2.5f;
                        return;
                    }
                case 131:
                    if (BattleReport622.PhotoIsOpen) Log.Info(P + "zdjecie karty raportu bitwy (622g): " + Shot("karta5-raport-bitwy") + ".");
                    else Log.Info(P + "karta raportu bitwy (622g) zamknieta przed zdjeciem.");
                    _shotStage = 132; _shotAt = _shotClock + 1.0f;
                    return;
                case 132:
                    {
                        BattleReport622.PhotoClose();
                        string why = ArmyMuster622.PhotoOpen622();
                        if (why != null) { Log.Info(P + "karta zbiorki armii (622g) POMINIETA: " + why + "."); _shotStage = 134; _shotAt = _shotClock + 0.5f; return; }
                        _shotStage = 133; _shotAt = _shotClock + 2.5f;
                        return;
                    }
                case 133:
                    if (ArmyMuster622.PhotoIsOpen) Log.Info(P + "zdjecie karty zbiorki armii (622g): " + Shot("karta5-zbiorka-armii") + ".");
                    else Log.Info(P + "karta zbiorki armii (622g) zamknieta przed zdjeciem.");
                    _shotStage = 134; _shotAt = _shotClock + 1.0f;
                    return;
                default:
                    BattleReport622.PhotoClose();
                    ArmyMuster622.PhotoClose();
                    Log.Info(P + "karty 622g (raport bitwy, zbiorka armii) - zdjecia gotowe albo pominiete.");
                    _shotStage = 99; _shotAt = _shotClock + 1.0f;
                    return;
            }
        }
    }
}
