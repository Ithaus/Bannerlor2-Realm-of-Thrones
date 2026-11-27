using System;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 623i - zdjecia dziennika na pergaminie pod ta sama flaga co 618/619/622/623 (CrashScribe\armoury-raport618.flag, autotest LogGate 1/2), etapy 160-164,
    /// zaraz po zdjeciach paska mapy 623c (ta sama czysta mapa): 3 linie probne w kolorach gry (bialy, zielony, czerwony), potem stan wymuszony (bez zapisu do
    /// pliku stanu) zwiniety, rozwiniety, zamkniety - po 1,5 s zdjecie raport618-dziennik623-zwiniety / -rozwiniety / -zamkniety; na koniec stan gracza z powrotem.
    /// Klucz ParchmentLog623 NIE albo dziennik wylaczony - linia "POMINIETE" i dalej okno 618.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static readonly string[] LogShotNames623 = { "zwiniety", "rozwiniety", "zamkniety" };
        private static int _logIdx623;
        private static bool _logRefill623;

        /// <summary>299r5 (R4-83 "dziennik rozwiniety pusty"): linie rozwinietego dziennika z notki dziennika ("rozwinietych N"); -1 - nie wiadomo.</summary>
        private static int LogAll623()
        {
            try
            {
                var mt = System.Text.RegularExpressions.Regex.Match(MapChatLog.ParchPhotoNote623() ?? "", "rozwinietych (\\d+)");
                return mt.Success ? int.Parse(mt.Groups[1].Value, Inv) : -1;
            }
            catch { return -1; }
        }

        private static void LogLines623()
        {
            InformationManager.DisplayMessage(new InformationMessage("A raven from Riverrun - Lord Hoster Tully calls his banners."));
            InformationManager.DisplayMessage(new InformationMessage("Your party has grown - 12 recruits from the Twins have joined you under the banner of House Frey on the road north.", Color.ConvertStringToColor("#4CC24CFF")));
            InformationManager.DisplayMessage(new InformationMessage("Ser Jorah Mormont has been taken prisoner.", Color.ConvertStringToColor("#FF4040FF")));
            InformationManager.DisplayMessage(new InformationMessage("The harvest at Harrenhal is in - the granaries hold food for 40 days."));
        }

        private static void LogShotStep623()
        {
            try
            {
                switch (_shotStage)
                {
                    case 160:
                        if (!MapChatLog.ParchOn623)
                        {
                            Log.Info(P + "zdjecia dziennika na pergaminie (623i) POMINIETE: " + MapChatLog.ParchPhotoNote623() + ".");
                            _shotStage = 164; _shotAt = _shotClock + 0.2f;
                            return;
                        }
                        // 299r2 recenzja (7, A4): logi modow i kampanii z dziennika precz - na zdjeciu tylko 3 linie probne
                        ClearMsgs299();
                        LogLines623();   // 299r5 (R4-83): 4 linie probne (bylo 3)
                        _logIdx623 = 0; _logRefill623 = false;
                        MapChatLog.ParchPhotoState623(0);
                        _shotStage = 161; _shotAt = _shotClock + 1.5f;
                        return;
                    case 161:
                        // 299r5 (R4-83 "dziennik623-rozwiniety pusty - No messages yet"): przed zdjeciem rozwinietego co najmniej 3 linie w liscie -
                        // inaczej 4 linie jeszcze raz (raz) i 1,5 s na wjazd
                        if (_logIdx623 == 1 && !_logRefill623)
                        {
                            int all = LogAll623();
                            if (all >= 0 && all < 3)
                            {
                                _logRefill623 = true;
                                Log.Info(P + "dziennik rozwiniety ma " + all + " linii - 4 linie probne jeszcze raz przed zdjeciem (R4-83).");
                                LogLines623();
                                _shotAt = _shotClock + 1.5f;
                                return;
                            }
                        }
                        // 299r4 (R3-80): kursor w neutralnym miejscu, dymek osady zgaszony (komunikaty zostaja - linie probne dziennika)
                        if (!Calm299("log|" + _logIdx623, false)) { _shotAt = _shotClock + 0.1f; return; }
                        // 299r2 (kryt-r1 A1: dziennik623-rozwiniety = -zamkniety, dziennik pusty): Shot czyscil komunikaty przed zdjeciem - kasowal 3 linie
                        // probne; teraz Shot(.., false); linie w jezyku gry (bez "Log test (autotest)")
                        if (CalmSkip299 == null) Log.Info(P + "zdjecie dziennika na pergaminie 623i (" + MapChatLog.ParchPhotoNote623() + "): " + Shot("dziennik623-" + LogShotNames623[_logIdx623], false) + ".");   // 299r4 recenzja (8)
                        _logIdx623++;
                        if (_logIdx623 < LogShotNames623.Length)
                        {
                            MapChatLog.ParchPhotoState623(_logIdx623);
                            _shotAt = _shotClock + 1.5f;
                            return;
                        }
                        _shotStage = 164; _shotAt = _shotClock + 0.2f;
                        return;
                    default:
                        MapChatLog.ParchPhotoState623(-1);
                        Log.Info(P + "zdjecia dziennika na pergaminie 623i gotowe (raport618-dziennik623-zwiniety, -rozwiniety, -zamkniety); stan gracza z powrotem; dalej dymki gry 623n.");
                        _shotStage = 170; _shotAt = _shotClock + 1.0f;   // 623n: dymki gry na pergaminie (ta sama czysta mapa), potem okno 618 (TipGameShotStep623n)
                        return;
                }
            }
            catch (Exception e)
            {
                Stumble("LogShot623", e);
                try { MapChatLog.ParchPhotoState623(-1); } catch { }
                _shotStage = 0; _shotRun = false; _shotAt = _shotClock + 2.0f; _shotReady = 0f; _shotNeed = 2f;
            }
        }
    }
}
