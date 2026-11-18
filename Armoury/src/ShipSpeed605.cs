using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Armoury
{
    /// <summary>
    /// 605 STATKI - PREDKOSC HISTORYCZNA + MORZE BEZ POSTOJOW (Jeff 16.11: "rob glowna wersje"; wczesniej "statek moze plynac non stop", na morzu nie dzialaja
    /// reguly snu i postoju). Klucz ShipSpeedHistoric (wylaczony = NavalDLC jak dotad, reguly snu jak przed 605).
    /// Dowod (logi Jeffa 16.11, 16_22-20-38.log:9782 i :7508): flota gracza 13 statkow, 226 ludzi, przy brzegu 1.78 (baza 2.75, Over fleet size -0.56 = -20%,
    /// tempo swiata x0.75); ten sam oddzial konno po trakcie 3.14. Statek byl wolniejszy od konnicy na godzine ruchu - historycznie 1.2-1.8 raza szybszy.
    /// Przyczyna (dekompilacja NavalDLC 1.4.8): kadluby w ship_hulls.xml maja predkosc 2.7-3.0 (roznica +-5%, historycznie ok. 1.7 raza), kara floty
    /// 0.2 / (1 + e^(-0.5 (n - 6))) zaczyna sie od 4 statkow i dochodzi do -20% (NavalDLCPartySpeedCalculationModel.cs:141-155), sufit morza 10 (:208) po tempie
    /// swiata 7.5 (WorldPace.cs FinalPostfix mnozy granice), kat wiatru bez sprowadzenia do 0-180 stopni (:216 - kurs i wiatr po dwoch stronach +-180 stopni
    /// traca premie z wiatru w plecy).
    /// Zmiana (wszystko przy kluczu, tylko odczyt w watkach roboczych, bez alokacji w sciezce predkosci):
    ///  (a) premia kadluba (tabela Hull) w postfiksie NavalDLCCampaignShipParametersModel.GetCampaignSpeedBonusFactor - mnoznikowo: (1 + ulepszenia) x (1 + premia) - 1,
    ///      wiec ulepszenia (zagle, wiosla, galion) dalej daja swoj procent. Czyta to TYLKO Ship.GetCampaignSpeed (Ship.cs:464) -> model predkosci mapy
    ///      (NavalDLCPartySpeedCalculationModel.cs:186, :251). Bitwa morska (NavalDLC.Missions*, MissionShip, ShipHull w misji) tego nie wola - sprawdzone grep
    ///      po calej dekompilacji NavalDLC (z misjami) i TaleWorlds.CampaignSystem: GetCampaignSpeed / CampaignSpeedBonusFactor tylko w Ship.cs i modelu predkosci.
    ///      Kadluby fabuly DLC (storyline, q1-q5, burning) bez premii. Bez zmian XML i zapisu.
    ///  (b) sufit morza 10 -> 12 (po tempie swiata 75% = 9): MarchPace.SpeedPostfix (zewnetrzny poziom lancucha, przed sztormem i WorldPace) podnosi LimitMax,
    ///      gdy na morzu stoi dokladnie sufit NavalDLC (10); inny sufit (cudzy mod) nietkniety - licznik w linii doby.
    ///  (c) kara Over fleet size: 0 do 5 statkow, potem -1.5% za kazdy kolejny, najwyzej -12% (perki Shore Master / Fleet Commander mnoza ja jak w grze) -
    ///      postfiks prywatnej CalculateNavalBaseSpeed: AddFactor(stara kara - nowa kara), ta sama liczba statkow co gra (z doczepionymi).
    ///  (d) kat wiatru: postfiks prywatnej CalculateWindBoostForParty - gdy surowa roznica katow > 180 stopni, liczymy jeszcze raz z 360 - roznica (wzor gry :219-226,
    ///      z perkiem FairWinds); w pozostalych przypadkach wynik gry bez zmian.
    ///  (e) reguly snu i postoju na morzu: Afloat (na morzu, w przejsciu lad-morze albo na tratwie) - nikt nie kladzie spac, nie trzyma w Hold i nie nalicza kary
    ///      predkosci "Sleepless nights" (NightRest.SpeedCore, HoldSleepers, NightMarch LordNight / AiDebtCamp / straznik dluznikow / alarm, ArmyRestDay, trening
    ///      przed snem 311e). Sen na pokladzie liczy sie jak dotad (SleepAtSeaFree). Dlug z ladu zostaje i splaca sie snem na wachty.
    /// Linia doby: "Statki (605): dzien N ...".
    /// </summary>
    internal static partial class ShipSpeed605
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string P = "Statki (605): ";
        private const float NavalCap = 10f;        // NavalDLCPartySpeedCalculationModel.MaximumNavalSpeed
        private const float NewCap = 12f;          // po tempie swiata 75% = 9
        private const int FleetFree = 5;           // tyle statkow bez kary
        private const float FleetStep = 0.015f;    // za kazdy kolejny statek
        private const float FleetMax = 0.12f;      // najwyzej

        // (a) premia kadluba - id z Modules/NavalDLC/ModuleData/ship_hulls.xml (ROT nie ma wlasnych kadlubow); propozycja 605 po sceptyku
        private static readonly Dictionary<string, float> Hull = new Dictionary<string, float>(StringComparer.Ordinal)
        {
            { "northern_light_ship", 1.39f },      // Light Longship (snekkja)
            { "nord_medium_ship", 1.19f },         // Drakkar
            { "northern_medium_ship", 1.27f },     // Longship
            { "empire_medium_ship", 1.20f },       // Liburna
            { "battanian_light_ship", 1.14f },     // Birlinn
            { "eastern_trade_ship", 1.14f },       // Dhow
            { "northern_trade_ship", 1.03f },      // Knarr
            { "eastern_medium_ship", 1.09f },      // Sambuk
            { "nord_mediumballista_ship", 0.92f }, // Battle Knarr
            { "battanian_medium_ship", 0.99f },    // Barlinnger
            { "western_light_ship", 0.88f },       // Western Galley
            { "central_light_ship", 0.88f },       // Eastern Galley
            { "western_medium_ship", 0.76f },      // Cog
            { "empire_trade_ship", 0.76f },        // Corbita
            { "empire_heavy_ship", 0.82f },        // Dromon
            { "eastern_heavy_ship", 0.82f },       // Dromakion
            { "aserai_heavy_ship", 0.82f },        // Ghurab
            { "sturgia_heavy_ship", 0.71f },       // Lodya
            { "western_trade_ship", 0.65f },       // Trade Cog
            { "fishing_ship", 0.50f },             // Fishing Ship
            { "vlandia_heavy_ship", 0.59f },       // Roundship
            { "khuzait_heavy_ship", 0.59f },       // Qalguk
            { "southern_fishing_ship", 0.50f },    // Southern Fishing Ship
        };

        private static readonly TextObject _txtFleet = new TextObject("{=!}Fleet keeps formation");

        // Recenzja 605: perki NavalDLC powstaja dopiero przy starcie kampanii (NavalDLCManager.InitializeNavalGameObjects) i kazda kampania
        // ma nowe obiekty - zamiast zapamietanego obiektu z menu (zawsze null) trzymamy delegat gettera i czytamy perk przy kazdym obliczeniu (bez alokacji)
        private static Func<PerkObject> _gShore, _gFleetCmd, _gFairWinds;
        private static string _hookNote = "nie wpinane";
        private static bool _hullHooked, _baseHooked, _windHooked;

        // liczniki doby (watki robocze - przyblizone, tylko log)
        private static long _hullCalls, _hullMiss, _fleetCalls, _fleetChanged, _windCalls, _windFixed, _capRaised, _capOther;
        private static int _seaSkips, _sleeplessSkips;
        private static int _stumbles;

        internal static bool On(Settings s) { return s != null && s.ShipSpeedHistoric; }

        /// <summary>(e) Partia na wodzie: na morzu, a przy kluczu takze w przejsciu lad-morze i na tratwie. Bez klucza - tylko IsCurrentlyAtSea (jak dotad).</summary>
        internal static bool Afloat(MobileParty mp)
        {
            if (mp == null) return false;
            if (mp.IsCurrentlyAtSea) return true;
            var s = Settings.Current;
            return On(s) && (mp.IsTransitionInProgress || mp.IsInRaftState);
        }

        /// <summary>(e) Straznik snu: partia na wodzie nie jest trzymana w Hold (licznik do linii doby). Wolane tylko w watku glownym.</summary>
        internal static bool SkipHold(MobileParty mp)
        {
            if (mp == null || !On(Settings.Current)) return false;
            if (!(mp.IsCurrentlyAtSea || mp.IsTransitionInProgress || mp.IsInRaftState)) return false;
            _seaSkips++;
            return true;
        }

        /// <summary>(e) Kara "Sleepless nights" do predkosci nie dziala na wodzie (zaloga spi na wachty; SleepAtSeaFree). Watki robocze - tylko odczyt.</summary>
        internal static bool NoSleeplessAtSea(Settings s, MobileParty mp)
        {
            if (!On(s) || !s.SleepAtSeaFree || mp == null) return false;
            if (!(mp.IsCurrentlyAtSea || mp.IsTransitionInProgress || mp.IsInRaftState)) return false;
            _sleeplessSkips++;
            return true;
        }

        // ------------------------------------------------------------------ latki
        internal static void ApplyAll(Harmony h)
        {
            var notes = new StringBuilder();
            try
            {
                var tParam = AccessTools.TypeByName("NavalDLC.GameComponents.NavalDLCCampaignShipParametersModel");
                var tSpeed = AccessTools.TypeByName("NavalDLC.GameComponents.NavalDLCPartySpeedCalculationModel");
                if (tParam == null || tSpeed == null) { _hookNote = "BRAK (brak NavalDLC) - nic nie zmieniamy"; Log.Info(P + "latki: " + _hookNote + "."); return; }
                _hullHooked = One(h, tParam, "GetCampaignSpeedBonusFactor", "HullPostfix", notes, "premia kadluba");
                _baseHooked = One(h, tSpeed, "CalculateNavalBaseSpeed", "FleetPostfix", notes, "kara floty");
                _windHooked = One(h, tSpeed, "CalculateWindBoostForParty", "WindPostfix", notes, "kat wiatru");
                var tPerks = AccessTools.TypeByName("NavalDLC.CharacterDevelopment.NavalPerks+Shipmaster");
                _gShore = Getter(tPerks, "ShoreMaster");
                _gFleetCmd = Getter(tPerks, "FleetCommander");
                _gFairWinds = Getter(tPerks, "FairWinds");
                notes.Append(", perki ").Append(_gShore != null && _gFleetCmd != null && _gFairWinds != null ? "gettery gotowe" : "NIEKOMPLETNE (perki pominiete)");
            }
            catch (Exception e) { notes.Append(" | wyjatek ").Append(e.GetType().Name); Log.Error("ShipSpeed605.ApplyAll", e); }
            _hookNote = notes.ToString();
            Log.Info(P + "latki: " + _hookNote + ".");
        }

        /// <summary>Kotwica: dokladnie 1 metoda o tej nazwie zadeklarowana w typie - inaczej BRAK i nic nie wpinamy.</summary>
        private static bool One(Harmony h, Type t, string name, string patch, StringBuilder notes, string what)
        {
            if (notes.Length > 0) notes.Append(", ");
            var found = new List<MethodInfo>();
            foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (m.Name == name) found.Add(m);
            if (found.Count != 1) { notes.Append(what).Append(" BRAK (").Append(name).Append(": ").Append(found.Count).Append(" metod)"); return false; }
            h.Patch(found[0], postfix: new HarmonyMethod(typeof(ShipSpeed605).GetMethod(patch, BindingFlags.Public | BindingFlags.Static)));
            notes.Append(what).Append(" wpieta (").Append(name).Append(')');
            return true;
        }

        /// <summary>Delegat statycznego gettera perka (NavalPerks.Shipmaster.X) - null, gdy brak wlasciwosci albo innego typu.</summary>
        private static Func<PerkObject> Getter(Type t, string name)
        {
            try
            {
                var m = t != null ? AccessTools.PropertyGetter(t, name) : null;
                return m != null ? Delegate.CreateDelegate(typeof(Func<PerkObject>), m, false) as Func<PerkObject> : null;
            }
            catch { return null; }
        }

        /// <summary>Biezacy perk kampanii (poza kampania / przed InitializeNavalGameObjects - null).</summary>
        private static PerkObject Perk(Func<PerkObject> g)
        {
            if (g == null) return null;
            try { return g(); }
            catch { return null; }
        }

        // ------------------------------------------------------------------ (a) premia kadluba (watki robocze)
        public static void HullPostfix(Ship __0, ref float __result)
        {
            try
            {
                if (!On(Settings.Current) || __0 == null) return;
                var hull = __0.ShipHull;
                if (hull == null) return;
                _hullCalls++;
                float b;
                if (!Hull.TryGetValue(hull.StringId ?? "", out b)) { _hullMiss++; return; }
                __result = (1f + __result) * (1f + b) - 1f;
            }
            catch { _stumbles++; }
        }

        /// <summary>Premia kadluba z tabeli (0 = brak w tabeli) - linia doby.</summary>
        private static float HullBonus(Ship sh)
        {
            float b;
            return sh != null && sh.ShipHull != null && Hull.TryGetValue(sh.ShipHull.StringId ?? "", out b) ? b : 0f;
        }

        // ------------------------------------------------------------------ (c) kara floty (watki robocze)
        private static int FleetCount(MobileParty mp)
        {
            int n = mp.Ships != null ? mp.Ships.Count : 0;
            var att = mp.AttachedParties;
            if (att != null)
                for (int i = 0; i < att.Count; i++) { var a = att[i]; if (a != null && a.Ships != null) n += a.Ships.Count; }
            return n;
        }

        /// <summary>Kara gry (bez perkow) przy n statkach - wzor NavalDLCPartySpeedCalculationModel.cs:141-145.</summary>
        internal static float OldFleet(int n)
        {
            if (n <= 3) return 0f;
            return 0.2f / (1f + (float)Math.Exp(-0.5 * ((n - 3) - 3f)));
        }

        /// <summary>Kara 605 (bez perkow): 0 do 5 statkow, -1.5% za kazdy kolejny, najwyzej -12%.</summary>
        internal static float NewFleet(int n)
        {
            if (n <= FleetFree) return 0f;
            float v = FleetStep * (n - FleetFree);
            return v > FleetMax ? FleetMax : v;
        }

        private static float PerkMul(MobileParty mp)
        {
            float m = 1f;
            var shore = Perk(_gShore); var cmd = Perk(_gFleetCmd);
            if (shore != null && mp.HasPerk(shore, true)) m *= 1f + shore.SecondaryBonus;
            if (cmd != null && mp.HasPerk(cmd)) m *= 1f + cmd.PrimaryBonus;
            return m;
        }

        public static void FleetPostfix(MobileParty __0, ref ExplainedNumber __result)
        {
            try
            {
                if (!On(Settings.Current) || __0 == null) return;
                // recenzja 605: bez wlasnych statkow gra wychodzi wczesnie z ExplainedNumber(4) bez kary floty (:68-71) - nie ma czego zmieniac
                if (__0.Ships == null || __0.Ships.Count == 0) return;
                _fleetCalls++;
                int n = FleetCount(__0);
                if (n <= 3) return;   // gra kary nie dala
                float delta = (OldFleet(n) - NewFleet(n)) * PerkMul(__0);
                if (delta > 0.0001f || delta < -0.0001f) { __result.AddFactor(delta, _txtFleet); _fleetChanged++; }
            }
            catch { _stumbles++; }
        }

        // ------------------------------------------------------------------ (d) kat wiatru (watki robocze)
        public static void WindPostfix(MobileParty __0, ref float __result)
        {
            try
            {
                if (!On(Settings.Current) || __0 == null) return;
                _windCalls++;
                var c = Campaign.Current;
                if (c == null || c.Models == null || c.Models.MapWeatherModel == null) return;
                Vec2 wind = c.Models.MapWeatherModel.GetWindForPosition(__0.Position);
                float len = wind.Length;
                if (len <= 0f) return;
                float d = Math.Abs(__0.Bearing.RotationInRadians - wind.RotationInRadians) * 57.29578f;
                if (d <= 180f) return;          // gra liczyla dobrze
                float a = 360f - d;             // prawdziwy kat 0-180
                if (a >= 120f) return;          // ta sama galaz gry (>= 120 stopni) - wynik gry bez zmian
                float v = len * (1f - a / 120f) * 1.5f;   // MBMath.Map(a, 0, 120, len, 0) x 1.5
                if (v < 0f) v = 0f; else if (v > 1.5f) v = 1.5f;
                var fair = Perk(_gFairWinds);
                if (fair != null && __0.HasPerk(fair)) v += fair.PrimaryBonus;
                __result = v;
                _windFixed++;
            }
            catch { _stumbles++; }
        }

        // ------------------------------------------------------------------ (b) sufit morza (MarchPace.SpeedPostfix, zewnetrzny poziom lancucha)
        internal static void Cap(MobileParty mp, ref ExplainedNumber r)
        {
            try
            {
                if (mp == null || !SpeedDepth.OutermostFinal) return;
                if (!On(Settings.Current)) return;
                if (!mp.IsCurrentlyAtSea || mp.IsTransitionInProgress) return;
                float lim = r.LimitMaxValue;
                if (lim >= float.MaxValue * 0.5f) return;
                if (Math.Abs(lim - NavalCap) <= 0.001f) { r.LimitMax(NewCap); _capRaised++; }
                else _capOther++;
            }
            catch { _stumbles++; }
        }

        // ------------------------------------------------------------------ linia doby (watek glowny)
        internal static void Daily()
        {
            var s = Settings.Current;
            if (s == null) return;
            try { Line(s, (int)CampaignTime.Now.ToDays); }
            catch (Exception e) { if (_stumbles++ < 3) Log.Error("ShipSpeed605.Daily", e); }
            _hullCalls = 0; _hullMiss = 0; _fleetCalls = 0; _fleetChanged = 0; _windCalls = 0; _windFixed = 0; _capRaised = 0; _capOther = 0;
            _seaSkips = 0; _sleeplessSkips = 0;
        }

        private static string F2(double v) { return v.ToString("0.00", Inv); }
        private static string Avg(double sum, int n) { return n > 0 ? F2(sum / n) : "-"; }

        private static void Line(Settings s, int day)
        {
            var c = Campaign.Current;
            if (c == null || c.MapSceneWrapper == null) return;
            double aiCoast = 0, aiOpen = 0, plCoast = 0, plOpen = 0, ride = 0, hullRatio = 0, oldPen = 0, newPen = 0;
            int nAiCoast = 0, nAiOpen = 0, nPlCoast = 0, nPlOpen = 0, nRide = 0, nHull = 0, nFleet = 0, nBig = 0, maxShips = 0;
            var main = MobileParty.MainParty;
            foreach (var mp in MobileParty.All)
            {
                try
                {
                    if (mp == null || !mp.IsActive || mp.MapEvent != null || mp.CurrentSettlement != null) continue;
                    if (mp.AttachedTo != null) continue;
                    bool pl = mp == main;
                    if (mp.IsCurrentlyAtSea)
                    {
                        if (mp.IsTransitionInProgress || mp.Ships == null || mp.Ships.Count == 0) continue;
                        float sp = mp.Speed;
                        bool open = c.MapSceneWrapper.GetFaceTerrainType(mp.CurrentNavigationFace) == TerrainType.OpenSea;
                        if (pl) { if (open) { plOpen += sp; nPlOpen++; } else { plCoast += sp; nPlCoast++; } }
                        else { if (open) { aiOpen += sp; nAiOpen++; } else { aiCoast += sp; nAiCoast++; } }
                        // ile baza floty (srednia + najwolniejszy) / 2 zyskala na premii kadluba - z premia / bez
                        float sum = 0f, mn = float.MaxValue, sum0 = 0f, mn0 = float.MaxValue;
                        var ships = mp.Ships;
                        for (int i = 0; i < ships.Count; i++)
                        {
                            var sh = ships[i];
                            if (sh == null) continue;
                            float v = sh.GetCampaignSpeed();
                            float v0 = On(s) ? v / (1f + HullBonus(sh)) : v;
                            sum += v; sum0 += v0;
                            if (v < mn) mn = v;
                            if (v0 < mn0) mn0 = v0;
                        }
                        int k = ships.Count;
                        if (k > 0 && sum0 > 0f) { hullRatio += ((sum / k + mn) * 0.5f) / ((sum0 / k + mn0) * 0.5f); nHull++; }
                        int n = FleetCount(mp);
                        if (n > maxShips) maxShips = n;
                        if (n > 3)
                        {
                            nFleet++;
                            oldPen += OldFleet(n);
                            newPen += On(s) ? NewFleet(n) : OldFleet(n);
                            if (n > FleetFree) nBig++;
                        }
                    }
                    else if (mp.IsLordParty && mp.IsMoving && !mp.IsTransitionInProgress)
                    {
                        // porownanie: lord konno (>= 90% ludzi na koniach) na trakcie
                        var party = mp.Party;
                        int men = party.NumberOfAllMembers;
                        if (men <= 0 || party.NumberOfMenWithHorse < 0.9f * men) continue;
                        var pos = mp.GetPosition2D;
                        if (MapRoads.KindAt(pos.x, pos.y) != 2) continue;
                        ride += mp.Speed; nRide++;
                    }
                }
                catch { _stumbles++; }
            }
            double rideAvg = nRide > 0 ? ride / nRide : 0;
            double seaAll = (aiCoast + aiOpen + plCoast + plOpen);
            int nSea = nAiCoast + nAiOpen + nPlCoast + nPlOpen;
            var sb = new StringBuilder(900);
            sb.Append(P).Append("dzien ").Append(day).Append(" | klucz ShipSpeedHistoric ").Append(On(s) ? "TAK" : "nie")
              .Append(" | gracz przy brzegu ").Append(Avg(plCoast, nPlCoast)).Append(" / otwarte morze ").Append(Avg(plOpen, nPlOpen))
              .Append(" | AI przy brzegu ").Append(Avg(aiCoast, nAiCoast)).Append(" (").Append(nAiCoast).Append(") / otwarte morze ").Append(Avg(aiOpen, nAiOpen)).Append(" (").Append(nAiOpen).Append(')')
              .Append(" | konny lord na trakcie ").Append(nRide > 0 ? F2(rideAvg) : "-").Append(" (").Append(nRide).Append(')')
              .Append(", statek / konny ").Append(nRide > 0 && nSea > 0 && rideAvg > 0 ? F2(seaAll / nSea / rideAvg) : "-")
              .Append(" | premia kadluba: baza floty x").Append(Avg(hullRatio, nHull)).Append(" (").Append(nHull).Append(" flot)")
              .Append(" | kara floty (> 3 statki, ").Append(nFleet).Append(" flot, ").Append(nBig).Append(" > 5, najwiecej ").Append(maxShips).Append("): gra -")
              .Append(nFleet > 0 ? (100.0 * oldPen / nFleet).ToString("0.0", Inv) : "-").Append("% -> teraz -")
              .Append(nFleet > 0 ? (100.0 * newPen / nFleet).ToString("0.0", Inv) : "-").Append('%')
              .Append(" | doba: wywolania premii ").Append(_hullCalls).Append(" (bez tabeli ").Append(_hullMiss).Append("), kara floty ").Append(_fleetChanged).Append('/').Append(_fleetCalls)
              .Append(", wiatr poprawiony ").Append(_windFixed).Append('/').Append(_windCalls)
              .Append(", sufit 10->12 ").Append(_capRaised).Append(" (inny sufit ").Append(_capOther).Append(')')
              .Append(", na wodzie bez postoju ").Append(_seaSkips).Append(", bez kary Sleepless ").Append(_sleeplessSkips)
              .Append(" | potkniecia ").Append(_stumbles)
              .Append(" | perki kampanii ").Append(Perk(_gShore) != null && Perk(_gFleetCmd) != null && Perk(_gFairWinds) != null ? "sa" : "BRAK")
              .Append(" | latki: ").Append(_hookNote).Append('.');
            Log.Info(sb.ToString());
        }
    }
}
