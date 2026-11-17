using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// E6/K1 (211, PLAN 6.11, R9/R10/R14; projekt etapu 6 v2 rozdz. 3 "E6/K1", krytyka K1-13, K1-14, KB E60-okno-po-DTE) - KON GINIE TYLKO ZABITY;
    /// DOBYTEK ROZBITYCH; KONIE Z NICZEGO ZAMKNIETE.
    /// DTE (dekompilacja v1.4.7, EveryoneCampaignBehavior i DynamicTroopMissionLogic): w misji kon jezdzca wraca do zbrojowni (ItemsToRecover zwyciezcy, zwrot
    /// z agentow) nawet, gdy padl - DTE nie patrzy na agenta konia; w autobitwie konie nie gina wcale; po bitwie GetAllLootItems KOPIUJE zbrojownie pokonanych
    /// do zwyciezcow, nie zdejmujac ich u pokonanych (ocalaly pokonany zostaje z konmi - kon z niczego); zbrojownia rozbitej partii znika z partia.
    ///  (1) HorsesDieOnlyKilled. MISJA: HorseFateMission (MissionLogic) pamieta konia kazdego jezdzca-szeregowego partii przy spawnie (OnAgentBuild - kon jest
    ///      juz posadzony, G Mission.SpawnAgent: SetMountAgentBeforeBuild przed OnAgentBuild jezdzca); agent konia zabity (AgentState.Killed) = zgon; po zwrotach
    ///      DTE (postfiks DynamicTroopMissionLogic.OnEndMission) ten przedmiot schodzi ze zbrojowni wlasciciela (gracz: ArmyArmory, AI: PartyArmories);
    ///      nie ma go tam - licznik "poza zbrojownia wlasciciela". Recenzja: jezdziec POKONANEJ strony zdjety z pola przed rozliczeniem DTE (prefiks
    ///      FinalizeMission - ta sama regula isDefeated) - DTE nie oddaje mu rynsztunku (kon zszedl ze zbrojowni przy spawnie), a zabojca dostaje kopie
    ///      (LootedItems, DropRate 1) - padly kon schodzi u zabojcy, bez kopii tylko zgon (dotad K1 zdejmowal pokonanemu innego, zywego konia, a padly zyl
    ///      u zabojcy). Obserwacja W: misja z zabitymi jezdzcami ->
    ///      W = zgony koni / zgony jezdzcow (suma z zapisu, arm_horsefate). AUTOBITWA (prefiks DTE EveryoneCampaignBehavior.OnMapEventEnded - po poleglych
    ///      MapEvent, przed rozdaniem lupu; bitwa z misja pominieta): za zabitych konnych szeregowych (DiedInBattle, IsMounted) partia AI traci
    ///      zabici x W x udzial jezdzcow z koniem (Stables.Balance sprzed bitwy - zabici dopisani) koni ze zbrojowni (ulamek - losowanie; rycerz: bojowy,
    ///      szlachetny, zwykly; reszta: zwykly, bojowy, szlachetny; w kategorii losowo wedlug liczby). Do HorseDeathRatioMinBattles obserwacji W = 1.0.
    ///      LUP: migawka koni zbrojowni zwyciezcow w prefiksie, w postfiksie konie, ktore DTE dopisalo zwyciezcom, schodza ze zbrojowni pokonanych
    ///      (lup = przeniesienie, nie kopia); droga autorozstrzygniecia gracza (DistributePlayerSimulationLoot - lup z poleglych) bez zmian.
    ///  (2) SpoilsOfBrokenParties (R14). GoodsLedger.OnPartyDestroyed -> Spoils PRZED licznikami "przepadlo" (bez niszczyciela tylko porzucenie znane: rozwiazanie
    ///      gry, druzyna lorda, tabor wsi, karawana, banda - bez wirtualnych dostaw BK PopulationPartyComponent): tabor (towar i konie; bez unikatow - UniqueSpoils
    ///      biegnie po nas; bez sztuk NotMerchandise, zadaniowych i choragwi) oraz konie zbrojowni DTE partii (jesli DTE jeszcze jej nie zdjal) - do
    ///      zwyciezcow wedlug wkladu (ContributionToBattle z migawki MapEventEnded; jak zloto A6 - proporcja, reszta najwiekszym), zaloga/milicja/osada -
    ///      na polke swojej osady, Inni - nic; ponad udzwig zwyciezcy - na polke najblizszej przyjaznej warowni; bez zwyciezcy (rozwiazanie) - polka osady
    ///      rozwiazania albo najblizszej przyjaznej warowni (kasa osady nie placi - porzucony dobytek). BK BKCaravansBehavior.OnMapEventEnded (zwycieska
    ///      karawana wyrzuca zwierzeta ponad ludzi i towar ponad udzwig): roznica rosteru - na polke najblizszej przyjaznej warowni; f16-ksiega: to samo dla
    ///      kopii gry CaravansCampaignBehavior.OnMapEventEnded (ten sam kod, biegnie zwykle pierwsza - dotad jej zrzut znikal, licznik osobno).
    ///  (3) VeteranKeepsHorse. Konny zolnierz, ktory staje w karczmie (PeopleBook.VetCommit, klasa konna), bierze wolnego konia swojej kategorii ze zbrojowni
    ///      partii (Balance bez niego) do puli koni miasta (zapis arm_horsefate); najem konnego najemnika przez AI (RecruitKit) - kon z puli zamiast wzorca;
    ///      karczma pokazuje typ konny tylko do liczby koni w puli, bez koni - typ pieszy (Veterans.Sync); konie ponad konnych weteranow miasta (odeszli do domu,
    ///      najal gracz z kompletem DTE) - na polke miasta raz na dobe; gracz bez zmian (zbrojownia gracza nietknieta).
    ///  (4) NewPartyHorsesFromSeat (K1-14). Prefiks HeroSpawnCampaignBehavior.GiveInitialItemsToParty: ta sama liczba koni i zywnosci co gra (G :280-309),
    ///      ale z polki siedziby rodu (ClanBudget.Seat; siedziba nieoblegana i nie wroga) za zloto wodza (najwyzej przydzial sprzetu 166) - ShelfBuy, zaplata
    ///      GiveGoldAction wodz -> osada; czego nie ma albo za co nie ma zlota - brak. Gra nie biegnie (zero z niczego).
    ///  (5) TroopSwapNeedsHorse. Zamiana ROT pieszego na konnego w kazdej krainie (RotHorseGuard - dotad tylko Dothrakowie): kon z wolnych zbrojowni / taboru,
    ///      inaczej pieszy tego samego tieru z puli rodu.
    /// Linia doby "Konie - smierc, lup, dobytek (E6/K1)"; pozycje K1 i zgony jako ujscie w linii "Konie (E6/0)" (HorseBook). Stan czyszczony w Reset.
    /// </summary>
    internal static class HorseFate
    {
        // ------------------------------------------------------------ klucze
        internal static bool DieOn { get { var s = Settings.Current; return s != null && s.HorsesDieOnlyKilled; } }
        internal static bool SpoilsOn { get { var s = Settings.Current; return s != null && s.SpoilsOfBrokenParties; } }
        internal static bool VetHorseOn { get { var s = Settings.Current; return s != null && s.VeteranKeepsHorse && PeopleBook.VetLive; } }
        internal static bool SeatOn { get { var s = Settings.Current; return s != null && s.NewPartyHorsesFromSeat; } }
        // E8/L (252, R6): lup to przeniesienie - wszystkie rodzaje sztuk w tym samym oknie DTE (osobny klucz; konie dalej wedlug HorsesDieOnlyKilled)
        internal static bool TransferOn { get { var s = Settings.Current; return s != null && s.LootIsTransfer; } }
        /// <summary>E8/L: okno DTE EveryoneCampaignBehavior.OnMapEventEnded wpiete (prefiks + postfiks) - bez niego "Send troops" zostaje po staremu.</summary>
        internal static bool DteWindowWired { get { return _wDte == "wpiete"; } }

        private const int Cats = 5;
        private static readonly int[] OrdHigh = { 1, 2, 0 }, OrdLow = { 0, 1, 2 };

        // ------------------------------------------------------------ zapis: obserwacje W i pula koni weteranow
        private static long _obs, _obsRiders, _obsHorses;
        private static readonly Dictionary<string, Dictionary<ItemObject, int>> _vetPool = new Dictionary<string, Dictionary<ItemObject, int>>();
        private static string _pending;

        // ------------------------------------------------------------ misja
        private sealed class MDeath { public MobileParty Party; public ItemObject Item; public Agent Rider; public BattleSideEnum Side; }
        private static readonly List<MDeath> _mDeaths = new List<MDeath>();
        private static int _mRiders, _mHorses;
        private static MapEvent _missionEvent;
        // recenzja K1: DTE FinalizeMission nie oddaje POKONANEJ stronie rynsztunku jezdzcow zdjetych z pola przed rozliczeniem (kon zszedl ze zbrojowni przy
        // spawnie), a zabojca (strona zwycieska) dostaje kopie (LootedItems, DropRate) - padly kon zylby u zabojcy, a K1 zdejmowal pokonanemu innego, zywego konia
        private static readonly Dictionary<Agent, MobileParty> _mRiderGone = new Dictionary<Agent, MobileParty>();   // jezdziec zdjety z pola przed rozliczeniem DTE -> zabojca (strona przeciwna) albo null
        // m109-lup: jezdzcy powaleni przez gracza albo towarzysza (kon zabojcy = jego jezdziec) - ich lup idzie w calosci do kolejki ekranu (BattlefieldLaw,
        // cialo po ciele), wiec padly kon szukany najpierw tam (TakeKill)
        private static readonly HashSet<Agent> _mRiderHero = new HashSet<Agent>();
        private static BattleSideEnum _mDefeated = BattleSideEnum.None;   // strona pokonana w rozliczeniu DTE (prefiks FinalizeMission, ten sam MissionResult)
        private static bool _mFinalized;
        private static System.Reflection.FieldInfo _fDteEnded, _fDteInit;
        private static Type _tDteLogic;

        // ------------------------------------------------------------ migawki bitwy
        private sealed class Win { public PartyBase Party; public double W; }
        private sealed class Beaten { public List<Win> Wins; public bool SimWin; public int Day; }
        private static readonly Dictionary<MobileParty, Beaten> _beaten = new Dictionary<MobileParty, Beaten>();
        private sealed class LootSnapshot { public List<KeyValuePair<MobileParty, Dictionary<ItemObject, int>>> Win; public List<MobileParty> Lose; public bool Horses, Rest; }
        private sealed class SimSnapshot { public Dictionary<ItemObject, int> Before; }   // E8/L: zbrojownia druzyny gracza przed lupem DTE z "Send troops"
        private sealed class BkSnap { public List<KeyValuePair<MobileParty, Dictionary<EquipmentElement, int>>> Rows; public bool Game; }   // f16-ksiega: Game - kopia gry (CaravansCampaignBehavior)

        // ------------------------------------------------------------ wpiecie
        private static string _wMission = "nie wpieta", _wDte = "nie wpiete", _wBk = "nie wpiete", _wGift = "nie wpiete", _wFin = "nie wpiete", _wGame = "nie wpiete";
        private static bool _endWired;
        private static System.Reflection.FieldInfo _playerArmory;
        [ThreadStatic] private static bool _giftRun;

        // ------------------------------------------------------------ liczniki doby
        private static readonly long[] _dDeadMission = new long[Cats], _dDeadAuto = new long[Cats];
        private static long _dMissionOutside, _dMissionKiller, _dMissionGone, _dMissionRiders, _dMissionHorses, _dObsNew, _dAutoKilled, _dAutoExp, _dAutoNoHorse, _dAutoParties;
        private static long _dLootMoved, _dLootCopies, _dLootCopiesMissing;
        // E8/L (252): przeniesienie pozostalych rodzajow (rodzaje jak w pomiarze E8/P2) i dzialka z "Send troops" - liczniki linii "Lup i dary (E8/L)"
        private static readonly long[] _dTrGained = new long[P2Kinds], _dTrTaken = new long[P2Kinds];
        private static long _dTrEvents, _dTrMissing, _dTrGar, _dTrLord, _dTrOther, _dTrParties, _dSimEvents, _dSimGained, _dSimShare;
        private static long _dSpWinPcs, _dSpWinHorses, _dSpShelfPcs, _dSpShelfHorses, _dSpArmHorses, _dSpOverflow, _dSpLeft, _dSpParties, _dSpNoWhere, _dSpSkip;
        private static long _dBkPcs, _dBkHorses;
        private static long _dGamePcs, _dGameHorses;   // f16-ksiega: zrzut zwycieskiej karawany w kopii gry (CaravansCampaignBehavior.OnMapEventEnded) na polki
        // P3/Z3-B (TRIAZ-3 O2-3 zmiana B): dobytek na polki wedlug rodzaju osady (zamki / miasta), osobno zelazo i drewno; towar nie-zywnosciowy przekierowany z zamku do miasta
        private static long _dShCastle, _dShTown, _dShIronCastle, _dShIronTown, _dShWoodCastle, _dShWoodTown, _dShToTown, _dShNoTown;
        private static readonly Dictionary<object, Settlement> _townMemo = new Dictionary<object, Settlement>();   // miasto dla zwyciezcy / zamku - na czas jednego rozdania dobytku
        private static long _dVetIn, _dVetNoHorse, _dVetPlayer, _dVetHire, _dVetHireNone, _dVetOut, _dVetFootShown, _dMercTemplate;
        private static long _dGiftHorses, _dGiftFood, _dGiftNoHorse, _dGiftNoFood, _dGiftGold, _dGiftParties, _dGiftNoSeat;
        private static long _dGiftHadHorse, _dGiftSaddles, _dGiftNoSaddle, _dGiftSaddleGold;   // P2/C3: konie, ktore partia juz miala (bez zakupu), siodla z polki siedziby / brak, zloto za siodla
        private static long _dRotHorse, _dRotFoot, _dRotKeep;
        private static int _stumbles, _dStumbles;
        private static readonly HashSet<string> _errSites = new HashSet<string>();

        internal static void Reset()
        {
            _obs = _obsRiders = _obsHorses = 0; _vetPool.Clear(); _pending = null;
            _mDeaths.Clear(); _mRiders = _mHorses = 0; _missionEvent = null; _beaten.Clear();
            _mRiderGone.Clear(); _mRiderHero.Clear(); _mDefeated = BattleSideEnum.None; _mFinalized = false;
            ClearDay(); _stumbles = 0; _errSites.Clear(); _giftRun = false;
            _p2Event = null; _p2Win.Clear(); _p2WinBefore.Clear(); _p2Lose.Clear(); _p2Open.Clear();   // E8/P2 (244): pomiar kopii lupu - stan miedzy kampaniami
            BattlefieldLaw.LReset();   // E8/L (252): liczniki "Send troops" i flaga listy trofeow - ten sam moment
        }

        private static void ClearDay()
        {
            Array.Clear(_dDeadMission, 0, Cats); Array.Clear(_dDeadAuto, 0, Cats);
            _dMissionOutside = _dMissionKiller = _dMissionGone = _dMissionRiders = _dMissionHorses = _dObsNew = _dAutoKilled = _dAutoExp = _dAutoNoHorse = _dAutoParties = 0;
            _dLootMoved = _dLootCopies = _dLootCopiesMissing = 0;
            Array.Clear(_dTrGained, 0, _dTrGained.Length); Array.Clear(_dTrTaken, 0, _dTrTaken.Length);   // E8/L (252)
            _dTrEvents = _dTrMissing = _dTrGar = _dTrLord = _dTrOther = _dTrParties = _dSimEvents = _dSimGained = _dSimShare = 0;
            _dSpWinPcs = _dSpWinHorses = _dSpShelfPcs = _dSpShelfHorses = _dSpArmHorses = _dSpOverflow = _dSpLeft = _dSpParties = _dSpNoWhere = _dSpSkip = 0;
            _dBkPcs = _dBkHorses = 0; _dGamePcs = _dGameHorses = 0;
            _dShCastle = _dShTown = _dShIronCastle = _dShIronTown = _dShWoodCastle = _dShWoodTown = _dShToTown = _dShNoTown = 0; _townMemo.Clear();
            _dVetIn = _dVetNoHorse = _dVetPlayer = _dVetHire = _dVetHireNone = _dVetOut = _dVetFootShown = _dMercTemplate = 0;
            _dGiftHorses = _dGiftFood = _dGiftNoHorse = _dGiftNoFood = _dGiftGold = _dGiftParties = _dGiftNoSeat = 0;
            _dGiftHadHorse = _dGiftSaddles = _dGiftNoSaddle = _dGiftSaddleGold = 0;
            _dRotHorse = _dRotFoot = _dRotKeep = 0;
            _dStumbles = 0;
            Array.Clear(_dP2Kept, 0, P2Kinds); Array.Clear(_dP2Moved, 0, P2Kinds);   // E8/P2 (244)
            _dP2Events = _dP2Gained = _dP2NoCopy = _dP2KeptGar = _dP2KeptLord = _dP2KeptOther = _dP2KeptParties = _dP2MovedParties = 0;
        }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++; _dStumbles++;
            if (_errSites.Add(where)) Log.Error("HorseFate." + where, e);
        }

        // ------------------------------------------------------------ pomocnicze
        private static int Lv(ItemObject it) { return it != null && Stables.IsPlainMount(it) ? Stables.Level(it.ItemCategory) : -1; }
        private static bool IsHorse(ItemObject it) { return it != null && it.ItemType == ItemObject.ItemTypeEnum.Horse; }

        private static int HighFrom
        {
            get { var c = Settings.Current; return c != null ? Math.Min(c.WarHorseFromTier, c.NobleHorseFromTier) : 4; }
        }

        private static int[] OrderFor(CharacterObject ch) { return ch != null && ch.Tier >= HighFrom ? OrdHigh : OrdLow; }

        private static Dictionary<ItemObject, int> ArmOf(MobileParty mp)
        {
            var all = AiGear.Armories();
            Dictionary<ItemObject, int> a;
            return all != null && mp != null && all.TryGetValue(mp.Id, out a) ? a : null;
        }

        internal static ItemRoster PlayerArmory()   // C4: takze CaptiveArmory (zbrojownia gracza do zdobywcy)
        {
            try
            {
                if (_playerArmory == null)
                {
                    var t = AccessTools.TypeByName("DynamicTroopEquipmentReupload.ArmyArmory");
                    _playerArmory = t != null ? AccessTools.Field(t, "Armory") : null;
                }
                return _playerArmory != null ? _playerArmory.GetValue(null) as ItemRoster : null;
            }
            catch { return null; }
        }

        /// <summary>Kon wybranego stopnia (kolejnosc order) ze slownika: w stopniu losowo wedlug liczby sztuk. allow[lv] &gt; 0 - limit na stopien (null = bez).</summary>
        private static ItemObject TakeLevel(Dictionary<ItemObject, int> d, int[] order, int[] allow)
        {
            if (d == null) return null;
            foreach (int lv in order)
            {
                if (allow != null && allow[lv] <= 0) continue;
                int tot = 0;
                foreach (var kv in d) if (kv.Value > 0 && Lv(kv.Key) == lv) tot += kv.Value;
                if (tot <= 0) continue;
                int pick = MBRandom.RandomInt(tot);
                ItemObject hit = null;
                foreach (var kv in d)
                {
                    if (kv.Value <= 0 || Lv(kv.Key) != lv) continue;
                    if (pick < kv.Value) { hit = kv.Key; break; }
                    pick -= kv.Value;
                }
                if (hit == null) continue;
                int c = d[hit];
                if (c <= 1) d.Remove(hit); else d[hit] = c - 1;
                if (allow != null) allow[lv]--;
                return hit;
            }
            return null;
        }

        private static int Rnd(double x)
        {
            if (!(x > 0)) return 0;
            int n = (int)Math.Floor(x);
            if (MBRandom.RandomFloat < x - n) n++;
            return n;
        }

        private static int Cat(ItemObject it) { int c = HorseBook.Cat(it); return c < 0 ? 0 : c; }

        /// <summary>Polka targu osady: wies - jej miasto/zamek; tylko osada z Town (miasto, zamek).</summary>
        private static Settlement MarketOf(Settlement st)
        {
            if (st == null) return null;
            if (st.IsVillage && st.Village != null) st = st.Village.Bound;
            return st != null && st.Town != null && st.ItemRoster != null ? st : null;
        }

        /// <summary>P3/Z3-B (TRIAZ-3 O2-3 zmiana B): towar handlowy, ktory nie jest jedzeniem, koniem ani uprzeza - w zamku jest martwy (zamek go nie zuzywa,
        /// karawany tam nie jezdza; bieg roczny: ok. 1 200-1 350 lup zelaza rocznie z dobytku rozbitych trafialo za darmo na polki zamkow). Klucz SpoilsNonFoodToTown.</summary>
        private static bool DeadInCastle(ItemObject it)
        {
            var s = Settings.Current;
            if (s == null || !s.SpoilsNonFoodToTown || it == null || !it.IsTradeGood) return false;
            if (it.HasHorseComponent || it.ItemType == ItemObject.ItemTypeEnum.Horse || it.ItemType == ItemObject.ItemTypeEnum.HorseHarness) return false;
            var c = it.ItemCategory;
            return c != null && !TownFolk.IsFoodCategory(c);
        }

        /// <summary>P3/Z3-B: najblizsze MIASTO (ta sama kolejnosc co NearestMarket) dla klucza rozdania (zwyciezca albo zamek) - z pamieci jednego rozdania.</summary>
        private static Settlement TownFor(object key, Vec2 pos, IFaction f)
        {
            Settlement m;
            if (key != null && _townMemo.TryGetValue(key, out m)) return m;
            m = NearestMarket(pos, f, true);
            if (key != null) _townMemo[key] = m;
            return m;
        }

        private static void NoteShelf(Settlement m, ItemObject it, long k)
        {
            if (m == null || it == null || k <= 0) return;
            bool castle = m.IsCastle;
            if (castle) _dShCastle += k; else _dShTown += k;
            if (it.StringId == "iron") { if (castle) _dShIronCastle += k; else _dShIronTown += k; }
            else if (it.StringId == "hardwood") { if (castle) _dShWoodCastle += k; else _dShWoodTown += k; }
        }

        /// <summary>P3/Z4 (LordDiscard): najblizsze miasto wedlug reguly NearestMarket - polka dla towaru, ktory gra kasuje lordowi ponad udzwig.</summary>
        internal static Settlement NearestTown(Vec2 pos, IFaction f) { return NearestMarket(pos, f, true); }

        /// <summary>Najblizsza warownia (miasto, zamek) tej samej frakcji, nieoblegana; dalej niewroga; na koniec dowolna. townsOnly (P3/Z3-B) - tylko miasta.</summary>
        private static Settlement NearestMarket(Vec2 pos, IFaction f, bool townsOnly = false)
        {
            Settlement b1 = null, b2 = null, b3 = null; float d1 = float.MaxValue, d2 = float.MaxValue, d3 = float.MaxValue;
            foreach (var t in Town.AllFiefs)
            {
                var st = t != null ? t.Settlement : null;
                if (st == null || st.ItemRoster == null) continue;
                if (townsOnly && !st.IsTown) continue;
                float d = pos.IsValid ? pos.DistanceSquared(st.GetPosition2D) : 0f;
                if (d < d3) { d3 = d; b3 = st; }
                if (st.IsUnderSiege) continue;
                bool same = f != null && st.MapFaction == f;
                bool war = f != null && st.MapFaction != null && f.IsAtWarWith(st.MapFaction);
                if (same && d < d1) { d1 = d; b1 = st; }
                if (!war && d < d2) { d2 = d; b2 = st; }
            }
            return b1 ?? b2 ?? b3;
        }

        private static Vec2 PosOf(MobileParty mp)
        {
            try { return mp.GetPosition2D; } catch { return Vec2.Invalid; }
        }

        // ================================================================ (1) MISJA
        internal static void OnMissionInit(Mission m)
        {
            if (m == null || !DieOn || Campaign.Current == null) return;
            try
            {
                // dane poprzedniej misji bez rozliczenia (nie powinno sie zdarzyc - HorseFateMission rozlicza misje bez logiki DTE): droga wlasciciela, potem stan od nowa
                if (_mDeaths.Count > 0 || _mRiders > 0) { _mDefeated = BattleSideEnum.None; ApplyMission(); }
                _mRiderGone.Clear(); _mRiderHero.Clear(); _mDefeated = BattleSideEnum.None; _mFinalized = false;
                m.AddMissionBehavior(new HorseFateMission());
                var me = MapEvent.PlayerMapEvent;
                if (me != null) _missionEvent = me;
                _wMission = "wpieta";
            }
            catch (Exception e) { Stumble("OnMissionInit", e); }
        }

        internal static void NoteMissionHorse(MobileParty owner, ItemObject it, Agent rider, BattleSideEnum side)
        {
            if (owner == null || it == null) return;
            _mHorses++;
            _mDeaths.Add(new MDeath { Party = owner, Item = it, Rider = rider, Side = side });
        }

        internal static void NoteMissionRider() { _mRiders++; }

        /// <summary>Jezdziec zdjety z pola (zabity, ranny, rozbity, usuniety) przed rozliczeniem DTE: zabojca ze strony przeciwnej (zabity/ranny) albo null.
        /// m109-lup: heroKill - powalil go gracz albo towarzysz (zabojca = druzyna gracza).</summary>
        internal static void NoteMissionRiderGone(Agent rider, MobileParty killer, bool heroKill = false)
        {
            if (rider == null || _mFinalized) return;   // po rozliczeniu DTE rynsztunek juz wrocil (jezdziec byl czynny) - droga wlasciciela
            _mRiderGone[rider] = killer;
            if (heroKill) _mRiderHero.Add(rider); else _mRiderHero.Remove(rider);
        }

        /// <summary>Prefiks DTE DynamicTroopMissionLogic.FinalizeMission (prywatna; pierwsze wywolanie robi zwroty): strona pokonana wedlug tej samej reguly co DTE
        /// (isDefeated: bitwa rozstrzygnieta, PlayerDefeated - strona gracza, PlayerVictory - strona przeciwna). Nie rzuca.</summary>
        public static void FinalizePrefix(object __instance, MissionResult __0)
        {
            try
            {
                if (_mFinalized || __instance == null) return;
                if (_fDteEnded != null && (bool)_fDteEnded.GetValue(__instance)) return;     // kolejne wywolanie - DTE nic juz nie oddaje
                if (_fDteInit != null && !(bool)_fDteInit.GetValue(__instance)) return;      // rozdzielacze nie ruszyly - DTE nic nie zdjal ani nie odda (droga wlasciciela)
                var mb = __instance as MissionBehavior;
                var team = mb != null && mb.Mission != null ? mb.Mission.PlayerTeam : null;
                if (team == null || Campaign.Current == null || Campaign.Current.MainParty == null) return;
                _mFinalized = true;
                if (__0 == null || !__0.BattleResolved) _mDefeated = BattleSideEnum.None;
                else if (__0.PlayerDefeated) _mDefeated = team.Side;
                else if (__0.PlayerVictory) _mDefeated = team.Side == BattleSideEnum.Attacker ? BattleSideEnum.Defender : BattleSideEnum.Attacker;
                else _mDefeated = BattleSideEnum.None;
            }
            catch (Exception e) { Stumble("FinalizePrefix", e); }
        }

        /// <summary>Postfiks DTE DynamicTroopMissionLogic.OnEndMission (po zwrotach) albo koniec misji bez DTE: zgony koni schodza ze zbrojowni wlascicieli.</summary>
        public static void EndMissionPostfix() { ApplyMission(); }

        /// <summary>HorseFateMission.OnEndMission: misja bez logiki DTE (albo DTE bez wpiecia) - rozliczenie od razu (DTE nie ruszal zbrojowni); z logika DTE - postfiks DTE.</summary>
        internal static void MissionEnded(Mission m)
        {
            bool dte = false;
            try
            {
                if (_endWired && _tDteLogic != null && m != null)
                    foreach (var b in m.MissionBehaviors) if (b != null && _tDteLogic.IsInstanceOfType(b)) { dte = true; break; }
            }
            catch { dte = _endWired; }
            if (!dte) { _mDefeated = BattleSideEnum.None; ApplyMission(); }
        }

        /// <summary>Zdejmuje jedna sztuke konia ze zbrojowni partii (gracz: ArmyArmory, AI: PartyArmories). true - zdjeta.</summary>
        private static bool TakeOne(MobileParty p, ItemObject it, HashSet<MobileParty> touched, ref ItemRoster pa)
        {
            if (p == null || it == null) return false;
            if (p == MobileParty.MainParty)
            {
                if (pa == null) pa = PlayerArmory();
                if (pa == null) return false;
                for (int i = 0; i < pa.Count; i++)
                {
                    var el = pa.GetElementCopyAtIndex(i);
                    if (el.Amount <= 0 || el.EquipmentElement.Item != it) continue;
                    pa.AddToCounts(el.EquipmentElement, -1);
                    return true;
                }
                return false;
            }
            var arm = ArmOf(p);
            int c;
            if (arm == null || !arm.TryGetValue(it, out c) || c <= 0) return false;
            if (c <= 1) arm.Remove(it); else arm[it] = c - 1;
            touched.Add(p);
            return true;
        }

        private static void ApplyMission()
        {
            try
            {
                if (_mDeaths.Count == 0 && _mRiders == 0) return;
                var touched = new HashSet<MobileParty>();
                ItemRoster pa = null;
                foreach (var d in _mDeaths)
                {
                    int cat = Cat(d.Item);
                    try
                    {
                        MobileParty killer = null;
                        bool gone = d.Rider != null && _mRiderGone.TryGetValue(d.Rider, out killer);
                        if (gone && _mDefeated != BattleSideEnum.None && d.Side == _mDefeated)
                        {
                            // pokonany: DTE nie oddal mu rynsztunku jezdzca zdjetego z pola (kon zszedl z jego zbrojowni przy spawnie); kopia konia poszla zabojcy
                            // jako lup z ciala - padly kon schodzi u zabojcy; bez kopii (zabojca spoza bitwy, DropRate) - kon juz poza stanem, tylko zgon
                            if (killer != null && TakeKill(killer, d.Item, d.Rider, touched, ref pa)) _dMissionKiller++;
                            else _dMissionGone++;
                            _dDeadMission[cat]++;
                            if (d.Party == MobileParty.MainParty) HorseLedger619.Note(HorseLedger619.Killed, 1);   // 619d: ksiega koni gracza
                            continue;
                        }
                        if (Perk510Gold.VetSaves(d.Party)) continue;   // 510 (perk 67): Veterinarian - kon tylko ranny, wraca (nie schodzi ze zbrojowni)
                        if (TakeOne(d.Party, d.Item, touched, ref pa)) { _dDeadMission[cat]++; if (d.Party == MobileParty.MainParty) HorseLedger619.Note(HorseLedger619.Killed, 1); }   // 619d: ksiega koni gracza
                        else _dMissionOutside++;
                    }
                    catch (Exception e) { Stumble("ApplyMission(kon)", e); }
                }
                if (_mRiders > 0) { _obs++; _obsRiders += _mRiders; _obsHorses += _mHorses; _dObsNew++; }
                _dMissionRiders += _mRiders; _dMissionHorses += _mHorses;
                foreach (var mp in touched) HorseState.Refresh(mp);
            }
            catch (Exception e) { Stumble("ApplyMission", e); }
            finally
            {
                _mDeaths.Clear(); _mRiders = _mHorses = 0; _mRiderGone.Clear(); _mRiderHero.Clear(); _mDefeated = BattleSideEnum.None; _mFinalized = false;
                BattlefieldLaw.ClearArmoryCopies();   // m109-lup (recenzja L2): kopie koni w zbrojowni wazne tylko dla tej misji
                LootTally.ReleaseAgents();            // m109-lup (recenzja R4): bez agentow (i misji) w pamieci do zamkniecia pomiaru bitwy
            }
        }

        /// <summary>m109-lup (klucz FallenRiderHorsesLooted): padly kon jezdzca pokonanej strony u zabojcy. ApplyMission biegnie po DTE HandlePartyItems
        /// (postfiks OnEndMission), wiec kopia konia z lupu gracza lezy juz w kolejce ekranu (BattlefieldLaw.AfterDtePartyItems) - dotad TakeOne szukal jej
        /// tylko w zbrojowni wojska i zdejmowal tam konia gracza o tym samym id (padly zyl na liscie trofeow, gdyby Spoils go nie polknal). Teraz: powalil
        /// gracz albo towarzysz (cala sztuka do kolejki) - najpierw kolejka, potem zbrojownia; powalil zolnierz (trzecia kapitana) - najpierw zbrojownia, potem
        /// kolejka. Kon, ktory wedlug pomiaru nie wszedl do lupu gracza (odrzut DTE) - nic nie schodzi. Inni zabojcy i klucz NIE - TakeOne jak dotad.
        /// Recenzja L2: ze zbrojowni najwyzej tyle, ile kopii z lupu tej misji tam zostalo po zdjeciu dzialki (BattlefieldLaw.ArmoryCopiesLeft) - dotad
        /// TakeOne bral dowolna sztuke tego id, wiec przy dwoch padlych koniach zolnierskich zdejmowal kopie i konia gracza, a kopia padlego zostawala
        /// w kolejce; dzialka nie liczona w tej misji (-1) - zbrojownia bez limitu, jak dotad. Recenzja R1: pomiar bitwy otwarty przed zdjeciem z kolejki
        /// (otwarcie liczy kolejke jako "wczesniej").</summary>
        private static bool TakeKill(MobileParty killer, ItemObject it, Agent rider, HashSet<MobileParty> touched, ref ItemRoster pa)
        {
            var s = Settings.Current;
            if (killer != MobileParty.MainParty || s == null || !s.FallenRiderHorsesLooted) return TakeOne(killer, it, touched, ref pa);
            try
            {
                LootTally.Touch();
                if (LootTally.HorseLootState(rider) == 0) { LootTally.DeadHorse(rider, 2); return false; }
                bool hero = rider != null && _mRiderHero.Contains(rider);
                int left = BattlefieldLaw.ArmoryCopiesLeft(it);
                if (hero && BattlefieldLaw.TakeQueuedHorse(it)) { LootTally.DeadHorse(rider, 0); return true; }
                if (left != 0 && TakeOne(killer, it, touched, ref pa)) { BattlefieldLaw.UseArmoryCopy(it); LootTally.DeadHorse(rider, 1); return true; }
                if (!hero && BattlefieldLaw.TakeQueuedHorse(it)) { LootTally.DeadHorse(rider, 0); return true; }
                LootTally.DeadHorse(rider, 3);
                return false;
            }
            catch (Exception e) { Stumble("TakeKill", e); return false; }
        }

        /// <summary>W z misji: do HorseDeathRatioMinBattles obserwacji 1.0.</summary>
        internal static double W
        {
            get
            {
                var s = Settings.Current;
                int min = s != null ? Math.Max(1, s.HorseDeathRatioMinBattles) : 50;
                return _obs >= min && _obsRiders > 0 ? (double)_obsHorses / _obsRiders : 1.0;
            }
        }

        // ================================================================ (1) AUTOBITWA I LUP - okno DTE OnMapEventEnded
        public static void DtePrefix(MapEvent __0, out object __state)
        {
            __state = null;
            try
            {
                if (__0 == null) return;
                bool mission = ReferenceEquals(__0, _missionEvent);
                if (mission) _missionEvent = null;
                P2LootBefore(__0);   // E8/P2 (244): sumy zbrojowni zwyciezcow (bez koni) przed rozdaniem lupu DTE - tylko pomiar, wlasny try
                // E8/L (252): migawka takze przy samym LootIsTransfer (pozostale rodzaje); zgony koni autobitwy i lup koni dalej tylko przy HorsesDieOnlyKilled
                bool die = DieOn, rest = TransferOn;
                if (die && !mission) AutoDeaths(__0);
                // E8/L (PLAN 8.6c): "Send troops" wygrane przez gracza - DTE dopisze lup z poleglych do zbrojowni druzyny (DistributePlayerSimulationLoot);
                // migawka zbrojowni przed, w postfiksie dzialka kapitana z przybytku idzie do kolejki na ekran lupow (LootSnap te droge pomija jak dotad)
                if (BattlefieldLaw.SimOneLoot(__0)) { __state = new SimSnapshot { Before = ArmsOf(MobileParty.MainParty, true, true) }; return; }
                if (!die && !rest) return;
                __state = LootSnap(__0, die, rest);
            }
            catch (Exception e) { Stumble("DtePrefix", e); }
        }

        public static void DtePostfix(MapEvent __0, object __state)
        {
            var sn = __state as LootSnapshot;
            if (sn != null) { try { LootMove(sn); } catch (Exception e) { Stumble("DtePostfix", e); } }
            var sim = __state as SimSnapshot;
            if (sim != null) { try { SimShare(sim, __0); } catch (Exception e) { Stumble("DtePostfix(Send troops)", e); } }   // E8/L (252)
            P2LootAfter(__0);   // E8/P2 (244): po LootMove - ile sztuk innych niz konie zostalo u pokonanych jako kopia (tylko pomiar, wlasny try)
        }

        // ================================================================ E8/P2 (244, PLAN 8.6b): POMIAR - kopie lupu DTE u pokonanych, wszystkie rodzaje poza konmi
        // DTE DistributeLootRandomly (dekompilacja v1.4.7: GetAllLootItems bierze slownik SanitizePartyArmory pokonanego - TEN SAM, bez czyszczenia) dopisuje
        // zwyciezcom cala zbrojownie pokonanych; konie zdejmuje u pokonanych LootMove (E6/K1), reszta zostaje. Dla partii rozbitej w tej bitwie to przeniesienie
        // (gra niszczy ja po MapEventEnded, DTE kasuje zbrojownie), kopia zostaje u pokonanego, ktory przezyl. Pomiar: suma sztuk (bez koni) zbrojowni zwyciezcow
        // przed i po oknie DTE = dopisane; sztuki (bez koni) u pokonanych po oknie = kopie (gdy pokonani maja wiecej, niz dopisano - czarna lista DTE - proporcja);
        // los pokonanego (ocalal / rozbity) rozstrzyga sie po rozliczeniu bitwy przez gre - sprawdzany przy nastepnym koncu bitwy albo w takcie doby.
        // Tylko odczyt slownikow - nic nie schodzi i nic nie dochodzi; E8/L zamieni kopie na przeniesienie (wtedy "kopie u ocalalych" = 0, prog L-1).
        private const int P2Kinds = 5;
        private static readonly string[] P2KindNames = { "bron", "pociski", "zbroja", "tarcze", "uprzaz i inne" };
        private sealed class P2Loser { public MobileParty Party; public long[] Pcs = new long[P2Kinds]; }
        private static MapEvent _p2Event;
        private static readonly List<MobileParty> _p2Win = new List<MobileParty>(), _p2Lose = new List<MobileParty>();
        private static readonly List<long> _p2WinBefore = new List<long>();
        private static readonly List<P2Loser> _p2Open = new List<P2Loser>();
        private static readonly long[] _dP2Kept = new long[P2Kinds], _dP2Moved = new long[P2Kinds];
        private static long _dP2Events, _dP2Gained, _dP2NoCopy, _dP2KeptGar, _dP2KeptLord, _dP2KeptOther, _dP2KeptParties, _dP2MovedParties;

        private static bool P2On { get { var s = Settings.Current; return s != null && s.Stage8MeasureLog; } }

        private static int P2Kind(ItemObject it)
        {
            switch (it.ItemType)
            {
                case ItemObject.ItemTypeEnum.OneHandedWeapon:
                case ItemObject.ItemTypeEnum.TwoHandedWeapon:
                case ItemObject.ItemTypeEnum.Polearm:
                case ItemObject.ItemTypeEnum.Bow:
                case ItemObject.ItemTypeEnum.Crossbow: return 0;
                case ItemObject.ItemTypeEnum.Arrows:
                case ItemObject.ItemTypeEnum.Bolts:
                case ItemObject.ItemTypeEnum.Thrown: return 1;
                case ItemObject.ItemTypeEnum.HeadArmor:
                case ItemObject.ItemTypeEnum.BodyArmor:
                case ItemObject.ItemTypeEnum.LegArmor:
                case ItemObject.ItemTypeEnum.HandArmor:
                case ItemObject.ItemTypeEnum.Cape: return 2;
                case ItemObject.ItemTypeEnum.Shield: return 3;
                default: return 4;
            }
        }

        /// <summary>Suma sztuk zbrojowni partii bez koni (gracz: ArmyArmory DTE); byKind != null - dopisuje rozbicie na rodzaje. Tylko odczyt.</summary>
        private static long P2Sum(MobileParty mp, long[] byKind)
        {
            long t = 0;
            if (mp == MobileParty.MainParty)
            {
                var pa = PlayerArmory();
                if (pa == null) return 0;
                for (int i = 0; i < pa.Count; i++)
                {
                    var el = pa.GetElementCopyAtIndex(i);
                    var it = el.EquipmentElement.Item;
                    if (el.Amount <= 0 || it == null || IsHorse(it)) continue;
                    t += el.Amount; if (byKind != null) byKind[P2Kind(it)] += el.Amount;
                }
                return t;
            }
            var arm = ArmOf(mp);
            if (arm == null) return 0;
            foreach (var kv in arm)
            {
                if (kv.Value <= 0 || kv.Key == null || IsHorse(kv.Key)) continue;
                t += kv.Value; if (byKind != null) byKind[P2Kind(kv.Key)] += kv.Value;
            }
            return t;
        }

        private static void P2LootBefore(MapEvent me)
        {
            try
            {
                P2Settle();   // pokonani poprzedniej bitwy - gra juz ja rozliczyla
                _p2Event = null; _p2Win.Clear(); _p2WinBefore.Clear(); _p2Lose.Clear();
                if (!P2On || me.WinningSide == BattleSideEnum.None) return;
                if (me.IsPlayerSimulation && me.WinningSide == me.PlayerSide) return;   // DTE DistributePlayerSimulationLoot - lup z poleglych, inna droga (jak LootSnap)
                var win = me.WinningSide == BattleSideEnum.Attacker ? me.AttackerSide : me.DefenderSide;
                var lose = me.WinningSide == BattleSideEnum.Attacker ? me.DefenderSide : me.AttackerSide;
                if (win == null || lose == null) return;
                foreach (var mep in lose.Parties)
                {
                    var mp = mep != null && mep.Party != null ? mep.Party.MobileParty : null;
                    if (mp != null && !mp.IsMainParty && ArmOf(mp) != null) _p2Lose.Add(mp);
                }
                if (_p2Lose.Count == 0) return;
                foreach (var mep in win.Parties)
                {
                    var mp = mep != null && mep.Party != null ? mep.Party.MobileParty : null;
                    if (mp != null) { _p2Win.Add(mp); _p2WinBefore.Add(P2Sum(mp, null)); }
                }
                _p2Event = me;
            }
            catch (Exception e) { _p2Event = null; Stumble("P2LootBefore", e); }
        }

        private static void P2LootAfter(MapEvent me)
        {
            try
            {
                if (_p2Event == null || !ReferenceEquals(_p2Event, me)) return;
                _p2Event = null;
                long gained = 0;
                for (int i = 0; i < _p2Win.Count; i++) { long d = P2Sum(_p2Win[i], null) - _p2WinBefore[i]; if (d > 0) gained += d; }
                if (gained <= 0) return;   // DTE nie rozdal lupu (odwrot, brak waznych zwyciezcow) albo pokonani bez sprzetu
                _dP2Events++; _dP2Gained += gained;
                long have = 0;
                var rows = new List<P2Loser>();
                foreach (var mp in _p2Lose)
                {
                    var r = new P2Loser { Party = mp };
                    long t = P2Sum(mp, r.Pcs);
                    if (t > 0) { rows.Add(r); have += t; }
                }
                if (have <= 0) { _dP2NoCopy += gained; return; }   // u pokonanych nic nie zostalo - przeniesienie (po E8/L)
                double scale = have > gained ? (double)gained / have : 1.0;
                foreach (var r in rows)
                {
                    if (scale < 1.0) for (int k = 0; k < P2Kinds; k++) r.Pcs[k] = (long)Math.Round(r.Pcs[k] * scale);
                    _p2Open.Add(r);
                }
            }
            catch (Exception e) { Stumble("P2LootAfter", e); }
        }

        /// <summary>Los pokonanych z lupem DTE: partia czynna ze zbrojownia - kopia zostala (ocalaly); inaczej - przeniesienie (rozbita, zbrojownia skasowana).</summary>
        private static void P2Settle()
        {
            if (_p2Open.Count == 0) return;
            foreach (var r in _p2Open)
            {
                var mp = r.Party;
                bool alive = mp != null && mp.IsActive && ArmOf(mp) != null;
                long t = 0;
                for (int k = 0; k < P2Kinds; k++) { t += r.Pcs[k]; if (alive) _dP2Kept[k] += r.Pcs[k]; else _dP2Moved[k] += r.Pcs[k]; }
                if (!alive) { _dP2MovedParties++; continue; }
                _dP2KeptParties++;
                if (mp.IsGarrison) _dP2KeptGar += t; else if (mp.IsLordParty) _dP2KeptLord += t; else _dP2KeptOther += t;
            }
            _p2Open.Clear();
        }

        private static void P2Line(int day)
        {
            if (!P2On) return;
            P2Settle();
            long kept = 0, moved = 0;
            for (int k = 0; k < P2Kinds; k++) { kept += _dP2Kept[k]; moved += _dP2Moved[k]; }
            var sb = new StringBuilder();
            sb.Append("Lup DTE - kopie (E8/P2): dzien ").Append(day).Append(" | bitew z lupem DTE ").Append(_dP2Events).Append(", dopisane zwyciezcom (bez koni) ").Append(_dP2Gained)
              .Append(" szt. | kopie u ocalalych pokonanych ").Append(kept).Append(" szt. w ").Append(_dP2KeptParties).Append(" partiach (zalogi ").Append(_dP2KeptGar)
              .Append(", partie lordow ").Append(_dP2KeptLord).Append(", inne ").Append(_dP2KeptOther).Append(";");
            for (int k = 0; k < P2Kinds; k++) sb.Append(k == 0 ? " " : ", ").Append(P2KindNames[k]).Append(' ').Append(_dP2Kept[k]);
            sb.Append(") | u rozbitych (przeniesienie) ").Append(moved).Append(" szt. w ").Append(_dP2MovedParties).Append(" partiach | dopisane bez sztuk u pokonanych ").Append(_dP2NoCopy)
              .Append(" | konie (E6/K1): dopisane ").Append(_dLootMoved).Append(", kopie zdjete ").Append(_dLootCopies).Append(" | okno DTE ").Append(_wDte).Append('.');
            Log.Info(sb.ToString());
        }

        private static void Horsed(int[] horses, int high, int low, out int hh, out int hl)
        {
            var h = (int[])horses.Clone();
            int rh = high, rl = low, t;
            t = Math.Min(rh, h[1]); h[1] -= t; rh -= t;
            t = Math.Min(rh, h[2]); h[2] -= t; rh -= t;
            for (int lv = 0; lv < 3; lv++) { t = Math.Min(rl, h[lv]); h[lv] -= t; rl -= t; }
            t = Math.Min(rh, h[0]); h[0] -= t; rh -= t;
            hh = high - rh; hl = low - rl;
        }

        private static void AutoDeaths(MapEvent me)
        {
            double w = W;
            int hf = HighFrom;
            foreach (var side in new[] { me.AttackerSide, me.DefenderSide })
            {
                if (side == null || side.Parties == null) continue;
                foreach (var mep in side.Parties)
                {
                    try
                    {
                        var mp = mep != null && mep.Party != null ? mep.Party.MobileParty : null;
                        if (mp == null || mp.IsMainParty || Undead.Party(mp)) continue;
                        var died = mep.DiedInBattle;
                        if (died == null || died.TotalManCount <= 0) continue;
                        var arm = ArmOf(mp);
                        if (arm == null) continue;
                        int kh = 0, kl = 0;
                        var adj = new Dictionary<CharacterObject, int>();
                        for (int i = 0; i < died.Count; i++)
                        {
                            var ch = died.GetCharacterAtIndex(i);
                            int n = died.GetElementNumber(i);
                            if (ch == null || ch.IsHero || !ch.IsMounted || n <= 0) continue;
                            if (ch.Tier >= hf) kh += n; else kl += n;
                            int a0; adj.TryGetValue(ch, out a0); adj[ch] = a0 + n;
                        }
                        if (kh + kl <= 0) continue;
                        var b = Stables.Balance(mp, adj);   // sklad sprzed bitwy: zabici dopisani
                        int high = b.RidersHigh, low = b.Riders - b.RidersHigh, hh, hl;
                        Horsed(b.Horses, high, low, out hh, out hl);
                        double eh = high > 0 ? kh * w * hh / high : 0.0, el = low > 0 ? kl * w * hl / low : 0.0;
                        int dh = Rnd(eh), dl = Rnd(el), got = 0;
                        for (int k = 0; k < dh; k++) { if (Perk510Gold.VetSaves(mp)) continue; var it = TakeLevel(arm, OrdHigh, null); if (it == null) break; _dDeadAuto[Cat(it)]++; got++; }
                        for (int k = 0; k < dl; k++) { if (Perk510Gold.VetSaves(mp)) continue; var it = TakeLevel(arm, OrdLow, null); if (it == null) break; _dDeadAuto[Cat(it)]++; got++; }   // 510 (perk 67): Veterinarian - padly kon partii z perkiem z szansa tylko ranny (wraca)
                        _dAutoKilled += kh + kl; _dAutoExp += dh + dl; _dAutoNoHorse += (kh + kl) - (int)Math.Round((high > 0 ? (double)kh * hh / high : 0) + (low > 0 ? (double)kl * hl / low : 0));
                        _dAutoParties++;
                        if (got > 0) HorseState.Refresh(mp);
                    }
                    catch (Exception e) { Stumble("AutoDeaths(partia)", e); }
                }
            }
        }

        /// <summary>Sztuki zbrojowni partii (gracz: ArmyArmory DTE, suma po stanach): konie (horses) i / albo pozostale rodzaje (rest - E8/L). Tylko odczyt.</summary>
        private static Dictionary<ItemObject, int> ArmsOf(MobileParty mp, bool horses, bool rest)
        {
            var d = new Dictionary<ItemObject, int>();
            if (mp == MobileParty.MainParty)
            {
                var pa = PlayerArmory();
                if (pa != null)
                    for (int i = 0; i < pa.Count; i++)
                    {
                        var el = pa.GetElementCopyAtIndex(i);
                        var it = el.EquipmentElement.Item;
                        if (el.Amount <= 0 || it == null || !(IsHorse(it) ? horses : rest)) continue;
                        int n; d.TryGetValue(it, out n); d[it] = n + el.Amount;
                    }
                return d;
            }
            var arm = ArmOf(mp);
            if (arm != null) foreach (var kv in arm) if (kv.Value > 0 && kv.Key != null && (IsHorse(kv.Key) ? horses : rest)) d[kv.Key] = kv.Value;
            return d;
        }

        /// <summary>horses - konie (E6/K1, HorsesDieOnlyKilled); rest - pozostale rodzaje (E8/L, LootIsTransfer).</summary>
        private static LootSnapshot LootSnap(MapEvent me, bool horses, bool rest)
        {
            if (me.WinningSide == BattleSideEnum.None) return null;
            if (me.IsPlayerSimulation && me.WinningSide == me.PlayerSide) return null;   // DTE DistributePlayerSimulationLoot - lup z poleglych, inna droga
            var win = me.WinningSide == BattleSideEnum.Attacker ? me.AttackerSide : me.DefenderSide;
            var lose = me.WinningSide == BattleSideEnum.Attacker ? me.DefenderSide : me.AttackerSide;
            if (win == null || lose == null) return null;
            var sn = new LootSnapshot { Win = new List<KeyValuePair<MobileParty, Dictionary<ItemObject, int>>>(), Lose = new List<MobileParty>(), Horses = horses, Rest = rest };
            foreach (var mep in lose.Parties)
            {
                var mp = mep != null && mep.Party != null ? mep.Party.MobileParty : null;
                if (mp != null && !mp.IsMainParty && ArmOf(mp) != null) sn.Lose.Add(mp);
            }
            if (sn.Lose.Count == 0) return null;
            foreach (var mep in win.Parties)
            {
                var mp = mep != null && mep.Party != null ? mep.Party.MobileParty : null;
                if (mp != null) sn.Win.Add(new KeyValuePair<MobileParty, Dictionary<ItemObject, int>>(mp, ArmsOf(mp, horses, rest)));
            }
            return sn;
        }

        private static void LootMove(LootSnapshot sn)
        {
            var gained = new Dictionary<ItemObject, int>();
            foreach (var kv in sn.Win)
            {
                var now = ArmsOf(kv.Key, sn.Horses, sn.Rest);
                foreach (var x in now)
                {
                    int b; kv.Value.TryGetValue(x.Key, out b);
                    if (x.Value > b) { int g; gained.TryGetValue(x.Key, out g); gained[x.Key] = g + (x.Value - b); }
                }
            }
            if (gained.Count == 0) return;
            var touched = new HashSet<MobileParty>();
            HashSet<MobileParty> stripped = null;   // E8/L: pokonani, ktorym zeszly sztuki inne niz konie (licznik partii)
            bool anyRest = false;                   // E8/L: zwyciezcy dostali w tej bitwie sztuki inne niz konie (licznik bitew)
            foreach (var g in gained)
            {
                // E8/L (252, R6): ta sama regula dla kazdego rodzaju sztuki - co DTE dopisalo zwyciezcom, schodzi ze zbrojowni pokonanych (konie: liczniki
                // E6/K1 i odswiezenie stanu koni jak dotad; pozostale: liczniki linii "Lup i dary (E8/L)" wedlug rodzaju i wedlug tego, komu zeszlo)
                bool horse = IsHorse(g.Key);
                int kind = horse ? 0 : P2Kind(g.Key);
                int left = g.Value;
                if (horse) _dLootMoved += g.Value; else { _dTrGained[kind] += g.Value; anyRest = true; }
                foreach (var mp in sn.Lose)
                {
                    if (left <= 0) break;
                    var arm = ArmOf(mp);
                    int c;
                    if (arm == null || !arm.TryGetValue(g.Key, out c) || c <= 0) continue;
                    int k = Math.Min(c, left);
                    if (c - k > 0) arm[g.Key] = c - k; else arm.Remove(g.Key);
                    left -= k;
                    if (horse) { _dLootCopies += k; touched.Add(mp); continue; }
                    _dTrTaken[kind] += k;
                    if (mp.IsGarrison) _dTrGar += k; else if (mp.IsLordParty) _dTrLord += k; else _dTrOther += k;
                    if (stripped == null) stripped = new HashSet<MobileParty>();
                    stripped.Add(mp);
                }
                if (left > 0) { if (horse) _dLootCopiesMissing += left; else _dTrMissing += left; }
            }
            if (anyRest) _dTrEvents++;
            if (stripped != null) _dTrParties += stripped.Count;
            foreach (var mp in touched) HorseState.Refresh(mp);
        }

        // ================================================================ E8/L (252, PLAN 8.6c): "Send troops" - jedna droga lupu
        // DTE DistributePlayerSimulationLoot (dekompilacja v1.4.7 :471-598) dopisuje sprzet poleglych i rannych pokonanych do zbrojowni druzyny gracza w calosci
        // (ArmyArmory.AddItemToArmory, bez ekranu), a ekran dostawal osobno loterie Spoils za tych samych ludzi. Teraz: przybytek zbrojowni w oknie DTE = lup
        // tej bitwy; dzialka kapitana (PlayerLootSharePercent - "auto-resolved battles use this share for everything", wpis 82) schodzi ze zbrojowni do kolejki
        // BattlefieldLaw na ekran lupow, reszta zostaje ludziom; loterie tnie BattlefieldLaw (AfterGenerateLoot, CutCasualtyLootPrefix). Konie pokonanych bez
        // zmian (E6/K1 tej drogi nie rusza). Nic nie powstaje: sztuki tylko przechodza ze zbrojowni druzyny na ekran gracza.
        private static void SimShare(SimSnapshot sn, MapEvent me)
        {
            var now = ArmsOf(MobileParty.MainParty, true, true);
            var gained = new Dictionary<ItemObject, int>();
            int total = 0;
            foreach (var x in now)
            {
                int b; sn.Before.TryGetValue(x.Key, out b);
                if (x.Value > b) { gained[x.Key] = x.Value - b; total += x.Value - b; }
            }
            _dSimEvents++; _dSimGained += total;
            _dSimShare += BattlefieldLaw.QueueSimShare(gained, total);
            BattlefieldLaw.SimShareNoScreen(me);   // recenzja E8/L: oblezenie i morze - ekran Spoils nie przyjdzie, dzialka od razu do sakw (bez godziny w kolejce)
        }

        /// <summary>E8/L (252): polka najblizszej przyjaznej warowni dla porzuconego dobytku (regula (2): ta sama frakcja i nieoblegana, dalej niewroga,
        /// na koniec dowolna) - dla trofeow zostawionych na polu (SpoilsSeal.RemnantPostfix).</summary>
        internal static Settlement AbandonedShelf(MobileParty mp)
        {
            try { return mp != null ? NearestMarket(PosOf(mp), mp.MapFaction) : null; } catch { return null; }
        }

        /// <summary>E8/L (252): linia doby "Lup i dary (E8/L)" - przeniesienie lupu DTE (pozostale rodzaje), "Send troops", dar dla miasta i trofea zostawione
        /// na polu (liczniki Spoils z SpoilsSeal.TakeLPart). Tylko log.</summary>
        private static void LLine(int day)
        {
            var s = Settings.Current;
            if (s == null) return;
            long g = 0, t = 0;
            for (int k = 0; k < P2Kinds; k++) { g += _dTrGained[k]; t += _dTrTaken[k]; }
            var sb = new StringBuilder();
            sb.Append("Lup i dary (E8/L): dzien ").Append(day)
              .Append(" | przeniesienie [").Append(s.LootIsTransfer ? "wl" : "wyl").Append("]: bitew z lupem DTE innym niz konie ").Append(_dTrEvents)
              .Append(", dopisane zwyciezcom ").Append(g).Append(" szt., zdjete u pokonanych ").Append(t).Append(" szt. w ").Append(_dTrParties).Append(" partiach (zalogi ")
              .Append(_dTrGar).Append(", partie lordow ").Append(_dTrLord).Append(", inne ").Append(_dTrOther).Append(";");
            for (int k = 0; k < P2Kinds; k++) sb.Append(k == 0 ? " " : ", ").Append(P2KindNames[k]).Append(' ').Append(_dTrTaken[k]);
            sb.Append("), brak u pokonanych ").Append(_dTrMissing)
              .Append(" | Send troops [").Append(s.SendTroopsOneLoot ? "wl" : "wyl").Append("]: bitew ").Append(_dSimEvents).Append(", lup DTE z poleglych ").Append(_dSimGained)
              .Append(" szt., dzialka kapitana na ekran ").Append(_dSimShare).Append(" szt., ").Append(BattlefieldLaw.TakeSimCut())
              .Append(" | ").Append(SpoilsSeal.TakeLPart())
              .Append(" | okno DTE ").Append(_wDte).Append(" | potkniecia (sesja) ").Append(_stumbles + SpoilsSeal.LStumbles + BattlefieldLaw.LStumbles).Append('.');
            Log.Info(sb.ToString());
        }

        // ================================================================ (2) DOBYTEK ROZBITYCH
        /// <summary>Nasluch MapEventEnded (przed HandleMapEventEnd - partie pokonanych jeszcze zyja): zwyciezcy i ich wklad dla kazdej pokonanej partii.</summary>
        internal static void OnMapEventEnded(MapEvent me)
        {
            if (me == null || !SpoilsOn) return;
            try
            {
                if (me.WinningSide == BattleSideEnum.None) return;
                var win = me.WinningSide == BattleSideEnum.Attacker ? me.AttackerSide : me.DefenderSide;
                var lose = me.WinningSide == BattleSideEnum.Attacker ? me.DefenderSide : me.AttackerSide;
                if (win == null || lose == null) return;
                var wins = new List<Win>();
                foreach (var mep in win.Parties) if (mep != null && mep.Party != null) wins.Add(new Win { Party = mep.Party, W = Math.Max(0, mep.ContributionToBattle) });
                var b = new Beaten { Wins = wins, SimWin = me.IsPlayerSimulation && me.WinningSide == me.PlayerSide, Day = (int)CampaignTime.Now.ToDays };
                foreach (var mep in lose.Parties)
                {
                    var mp = mep != null && mep.Party != null ? mep.Party.MobileParty : null;
                    if (mp != null) _beaten[mp] = b;
                }
            }
            catch (Exception e) { Stumble("OnMapEventEnded", e); }
        }

        private sealed class Dest { public MobileParty Party; public Settlement Shelf; public double W; }

        private static Dest DestOf(PartyBase pb, MobileParty victim, double w)
        {
            if (pb == null) return null;
            if (pb.IsSettlement) { var m = MarketOf(pb.Settlement); return m != null ? new Dest { Shelf = m, W = w } : null; }
            var mp = pb.MobileParty;
            if (mp == null || mp == victim || !mp.IsActive || Undead.Party(mp)) return null;   // Inni dobytku nie biora (jak 3.2)
            if (mp.IsGarrison || mp.IsMilitia) { var m = MarketOf(mp.CurrentSettlement ?? mp.HomeSettlement); return m != null ? new Dest { Shelf = m, W = w } : null; }
            if (mp.ItemRoster == null) return null;
            return new Dest { Party = mp, W = w };
        }

        private static void Put(Dest d, EquipmentElement el, int k, bool horse)
        {
            if (k <= 0) return;
            if (d.Party != null)
            {
                bool over = false;
                if (!horse && !d.Party.IsMainParty)
                {
                    try { over = d.Party.TotalWeightCarried + el.Weight * k > d.Party.InventoryCapacity; } catch { over = false; }
                }
                if (!over)
                {
                    d.Party.ItemRoster.AddToCounts(el, k);
                    _dSpWinPcs += k; if (horse) _dSpWinHorses += k;
                    return;
                }
                // P3/Z3-B: towar nie-zywnosciowy ponad udzwig zwyciezcy - na targ najblizszego miasta (brak miasta: jak dotad, najblizsza warownia)
                Settlement m = null;
                bool dead = DeadInCastle(el.Item);
                if (dead) { m = TownFor(d.Party, PosOf(d.Party), d.Party.MapFaction); if (m == null) _dShNoTown += k; }
                if (m == null) m = NearestMarket(PosOf(d.Party), d.Party.MapFaction);
                if (m == null) { _dSpNoWhere += k; return; }
                m.ItemRoster.AddToCounts(el, k);
                _dSpOverflow += k; _dSpShelfPcs += k;
                NoteShelf(m, el.Item, k);
                return;
            }
            var shelf = d.Shelf;
            if (shelf.IsCastle && DeadInCastle(el.Item))
            {
                // P3/Z3-B: polka zamku (zaloga albo milicja zwyciezca, rozwiazanie partii przy zamku) - towar nie-zywnosciowy na targ najblizszego miasta
                var mt = TownFor(shelf, shelf.GetPosition2D, shelf.MapFaction);
                if (mt != null && mt.ItemRoster != null) { shelf = mt; _dShToTown += k; } else _dShNoTown += k;
            }
            shelf.ItemRoster.AddToCounts(el, k);
            _dSpShelfPcs += k; if (horse) _dSpShelfHorses += k;
            NoteShelf(shelf, el.Item, k);
        }

        /// <summary>Podzial a sztuk wedlug wag (proporcja, reszta najwiekszym ulamkom) - jak podzial lupu zlota.</summary>
        private static int[] Split(int a, List<Dest> ds)
        {
            var k = new int[ds.Count];
            double tw = 0; foreach (var d in ds) tw += d.W;
            if (tw <= 0) { for (int i = 0; i < ds.Count; i++) ds[i].W = 1; tw = ds.Count; }
            int sum = 0;
            var frac = new double[ds.Count];
            for (int i = 0; i < ds.Count; i++) { double x = a * ds[i].W / tw; k[i] = (int)Math.Floor(x); frac[i] = x - k[i]; sum += k[i]; }
            while (sum < a)
            {
                int best = 0;
                for (int i = 1; i < ds.Count; i++) if (frac[i] > frac[best]) best = i;
                k[best]++; frac[best] = -1; sum++;
            }
            return k;
        }

        /// <summary>GoodsLedger.OnPartyDestroyed (przed licznikami "przepadlo"): tabor i konie zbrojowni rozbitej albo rozwiazanej partii - do zwyciezcow albo osady.</summary>
        internal static void Spoils(MobileParty mp, PartyBase destroyer)
        {
            if (mp == null || !SpoilsOn || mp.IsMainParty) return;
            try
            {
                _townMemo.Clear();   // P3/Z3-B: pamiec miasta tylko na jedno rozdanie (oblezenia i wojny sie zmieniaja)
                Beaten b;
                bool had = _beaten.TryGetValue(mp, out b);
                if (had) _beaten.Remove(mp);
                bool fromBattle = had && destroyer != null;   // HandleMapEventEnd niszczy z przywodca strony przeciwnej; bez niszczyciela - rozwiazanie, nie lup tej bitwy
                if (!fromBattle && destroyer == null)
                {
                    // bez niszczyciela tylko porzucenie znane: rozwiazanie gry, druzyna lorda, tabor wsi, karawana, banda. Wykluczone wirtualne dostawy BK
                    // (PopulationPartyComponent: towar dopisany miastu/zapasom bez zdjecia z taboru, potem DestroyPartyAction - towar na polce bylby drugi raz)
                    string tn = "";
                    try { tn = mp.PartyComponent != null ? mp.PartyComponent.GetType().FullName ?? "" : ""; } catch { tn = ""; }
                    bool known = mp.IsDisbanding || mp.IsLordParty || mp.IsVillager || mp.IsCaravan || mp.IsBandit;
                    if (!known || tn.Contains("PopulationPartyComponent")) { _dSpSkip++; return; }
                }
                var ds = new List<Dest>();
                if (fromBattle) foreach (var w in b.Wins) { var d = DestOf(w.Party, mp, w.W); if (d != null) ds.Add(d); }
                else if (destroyer != null) { var d = DestOf(destroyer, mp, 1); if (d != null) ds.Add(d); }
                if (ds.Count == 0)
                {
                    // bez zwyciezcy (rozwiazanie, Inni): polka osady rozwiazania albo najblizszej przyjaznej warowni - porzucony dobytek
                    Settlement at = null;
                    try { if (mp.IsDisbanding && mp.TargetSettlement != null) at = MarketOf(mp.TargetSettlement); } catch { }
                    if (at == null) at = MarketOf(mp.CurrentSettlement);
                    if (at == null) at = NearestMarket(PosOf(mp), mp.MapFaction);
                    if (at != null) ds.Add(new Dest { Shelf = at, W = 1 });
                }
                // tabor
                var r = mp.ItemRoster;
                var moves = new List<KeyValuePair<EquipmentElement, int>>();
                if (r != null)
                    for (int i = 0; i < r.Count; i++)
                    {
                        var el = r.GetElementCopyAtIndex(i);
                        var it = el.EquipmentElement.Item;
                        if (el.Amount <= 0 || it == null) continue;
                        if (it.NotMerchandise || it.IsBannerItem || el.EquipmentElement.IsQuestItem || UniqueSpoils.Is(it)) { _dSpLeft += el.Amount; continue; }
                        moves.Add(new KeyValuePair<EquipmentElement, int>(el.EquipmentElement, el.Amount));
                    }
                // konie zbrojowni DTE (jesli DTE jeszcze jej nie zdjal); bitwa autorozstrzygniecia gracza - lup DTE z poleglych juz byl (bez drugiego)
                // przy bitwie bez okna lupu K1 (HorsesDieOnlyKilled wylaczone) DTE skopiowal zbrojownie zwyciezcom - bez drugiego lupu (jak dotad DTE zdejmie ja z partia)
                var arm = (fromBattle && (b.SimWin || !DieOn)) ? null : ArmOf(mp);
                var armMoves = new List<KeyValuePair<ItemObject, int>>();
                // E8/H (271, RiderNeedsHarness): uprzaz zbrojowni rozbitej partii idzie razem z konmi (dotad znikala ze zbrojownia) - jezdziec = kon + uprzaz
                // P2/C3 (audyt zbior-e8 [ustawienia]): przy LootIsTransfer WYLACZONYM okno DTE tej bitwy sledzi same konie (LootSnap rest = false) - DTE skopiowal
                // uprzaz zwyciezcom, a LootMove jej u pokonanego nie zdjal, wiec przeniesienie tutaj dawaloby DRUGA sztuke. Uprzaz z lupu bitwy tylko wtedy, gdy
                // okno DTE zdjelo juz kopie (TransferOn); inaczej znika ze zbrojownia jak przed E8/H. Ten sam wzor co straz koni wyzej (!DieOn -> arm = null).
                // Rozwiazanie partii (nie lup bitwy) - bez zmian.
                bool withHarness = SaddleLaw.KeyOn && (!fromBattle || TransferOn);
                if (arm != null)
                    foreach (var kv in arm)
                        if (kv.Value > 0 && kv.Key != null && (IsHorse(kv.Key) || (withHarness && kv.Key.ItemType == ItemObject.ItemTypeEnum.HorseHarness)))
                            armMoves.Add(new KeyValuePair<ItemObject, int>(kv.Key, kv.Value));
                if (moves.Count == 0 && armMoves.Count == 0) return;
                if (ds.Count == 0) { foreach (var m in moves) _dSpNoWhere += m.Value; return; }
                foreach (var m in moves)
                {
                    bool horse = IsHorse(m.Key.Item);
                    var k = Split(m.Value, ds);
                    r.AddToCounts(m.Key, -m.Value);
                    for (int i = 0; i < ds.Count; i++) Put(ds[i], m.Key, k[i], horse);
                }
                foreach (var m in armMoves)
                {
                    var k = Split(m.Value, ds);
                    arm.Remove(m.Key);
                    var el = new EquipmentElement(m.Key);
                    bool horse = IsHorse(m.Key);
                    for (int i = 0; i < ds.Count; i++) Put(ds[i], el, k[i], horse);
                    if (horse) _dSpArmHorses += m.Value; else SaddleLaw.NoteSpoil(m.Value);   // E8/H: uprzaz - jak sztuka taboru (udzwig zwyciezcy, inaczej polka)
                }
                _dSpParties++;
            }
            catch (Exception e) { Stumble("Spoils", e); }
        }

        // BK BKCaravansBehavior.OnMapEventEnded: zwycieska karawana wyrzuca zwierzeta ponad ludzi i towar ponad udzwig - na polke najblizszej przyjaznej warowni
        public static void BkPrefix(MapEvent __0, out object __state) { __state = Snap(__0, false, "BkPrefix"); }

        // f16-ksiega: ta sama regula dla kopii gry CaravansCampaignBehavior.OnMapEventEnded (ten sam kod co BK: zwierzeta ponad ludzi, potem towar ponad udzwig
        // od najtanszego). Oba sluchacze MapEventEnded biegna po kolei - kto pierwszy, ten zrzuca; dotad latana byla tylko kopia BK, a zrzut gry znikal bez sladu
        // (fin93 d109135 zelazo -56: A17 D5 "CaravansCampaignBehavior 0/-56"; BK na polki 0 w 160 z 161 dob)
        public static void GamePrefix(MapEvent __0, out object __state) { __state = Snap(__0, true, "GamePrefix"); }

        private static BkSnap Snap(MapEvent me, bool game, string where)
        {
            try
            {
                if (me == null || !SpoilsOn) return null;
                var sn = new BkSnap { Rows = new List<KeyValuePair<MobileParty, Dictionary<EquipmentElement, int>>>(), Game = game };
                foreach (var pb in me.InvolvedParties)
                {
                    var mp = pb != null ? pb.MobileParty : null;
                    if (mp == null || !mp.IsCaravan || mp.ItemRoster == null) continue;
                    var d = new Dictionary<EquipmentElement, int>();
                    for (int i = 0; i < mp.ItemRoster.Count; i++)
                    {
                        var el = mp.ItemRoster.GetElementCopyAtIndex(i);
                        if (el.Amount > 0) { int n; d.TryGetValue(el.EquipmentElement, out n); d[el.EquipmentElement] = n + el.Amount; }
                    }
                    sn.Rows.Add(new KeyValuePair<MobileParty, Dictionary<EquipmentElement, int>>(mp, d));
                }
                return sn.Rows.Count > 0 ? sn : null;
            }
            catch (Exception e) { Stumble(where, e); return null; }
        }

        public static void BkPostfix(object __state)
        {
            var sn = __state as BkSnap;
            if (sn == null) return;
            try
            {
                foreach (var row in sn.Rows)
                {
                    var mp = row.Key;
                    if (mp == null || mp.ItemRoster == null) continue;
                    Settlement m = null, mTown = null; bool townAsked = false;
                    foreach (var kv in row.Value)
                    {
                        int ix = mp.ItemRoster.FindIndexOfElement(kv.Key);
                        int now = ix >= 0 ? mp.ItemRoster.GetElementNumber(ix) : 0;
                        int gone = kv.Value - now;
                        if (gone <= 0) continue;
                        if (m == null) m = NearestMarket(PosOf(mp), mp.MapFaction);
                        if (m == null) { _dSpNoWhere += gone; continue; }
                        // P3/Z3-B: towar nie-zywnosciowy wyrzucony przez zwycieska karawane - na targ najblizszego miasta (brak miasta: jak dotad)
                        var to = m;
                        if (m.IsCastle && DeadInCastle(kv.Key.Item))
                        {
                            if (!townAsked) { townAsked = true; mTown = NearestMarket(PosOf(mp), mp.MapFaction, true); }
                            if (mTown != null) { to = mTown; _dShToTown += gone; } else _dShNoTown += gone;
                        }
                        to.ItemRoster.AddToCounts(kv.Key, gone);
                        if (sn.Game) { _dGamePcs += gone; if (IsHorse(kv.Key.Item)) _dGameHorses += gone; }   // f16-ksiega: kopia gry osobno w linii doby
                        else { _dBkPcs += gone; if (IsHorse(kv.Key.Item)) _dBkHorses += gone; }
                        NoteShelf(to, kv.Key.Item, gone);
                    }
                }
            }
            catch (Exception e) { Stumble("BkPostfix", e); }
        }

        // ================================================================ (3) KON WETERANA
        private static Dictionary<ItemObject, int> PoolOf(Settlement town, bool make)
        {
            if (town == null || town.StringId == null) return null;
            EnsureLoaded();
            Dictionary<ItemObject, int> p;
            if (!_vetPool.TryGetValue(town.StringId, out p) && make) { p = new Dictionary<ItemObject, int>(); _vetPool[town.StringId] = p; }
            return p;
        }

        /// <summary>Konie w puli karczmy miasta (Veterans.Sync - typ konny tylko do tej liczby).</summary>
        internal static int VetHorsesIn(Settlement town)
        {
            var p = PoolOf(town, false);
            int n = 0, har = 0;
            if (p != null)
                foreach (var kv in p)
                {
                    if (IsHorse(kv.Key)) n += Math.Max(0, kv.Value);
                    else if (SaddleLaw.Fits(kv.Key)) har += Math.Max(0, kv.Value);
                }
            // E8/H (271): typ konny w karczmie tylko do liczby PAR (kon + uprzaz) w puli - jezdziec = kon + uprzaz; regula wylaczona - konie jak dotad
            return SaddleLaw.On ? Math.Min(n, har) : n;
        }

        /// <summary>E8/H (271): uprzaz z puli karczmy dla najemnika, ktory dostal z niej konia (para weterana); null - brak pasujacej.</summary>
        internal static ItemObject VetHireHarness(Settlement town, ItemObject horse) { return SaddleLaw.VetHire(PoolOf(town, false), horse); }

        /// <summary>E8/H (271): uprzaz w pulach karczm - czesc stanu ksiegi uzbrojenia E6/0 i linii "Jezdzcy i uprzaz (E8/H)" (tylko odczyt).</summary>
        internal static void VetPoolHarness(Action<ItemObject, int> f)
        {
            EnsureLoaded();
            foreach (var p in _vetPool.Values) foreach (var kv in p) if (kv.Value > 0 && kv.Key != null && !IsHorse(kv.Key)) f(kv.Key, kv.Value);
        }

        internal static void NoteVetFootShown() { _dVetFootShown++; }
        internal static void NoteMercTemplateHorse(int n) { if (n > 0) _dMercTemplate += n; }

        /// <summary>PeopleBook.VetCommit (klasa konna, t ludzi w karczmie): kazdy bierze wolnego konia swojej kategorii ze zbrojowni partii do puli miasta.</summary>
        internal static void VetTakeHorses(MobileParty party, CharacterObject troop, Settlement town, int n)
        {
            if (n <= 0 || troop == null || town == null || !VetHorseOn) return;
            try
            {
                if (party == null) { _dVetNoHorse += n; return; }
                if (party.IsMainParty) { _dVetPlayer += n; return; }   // zbrojownia gracza nietknieta
                var arm = ArmOf(party);
                if (arm == null) { _dVetNoHorse += n; return; }
                var b = Stables.Balance(party, new Dictionary<CharacterObject, int> { { troop, -n } });   // wolne bez odchodzacych
                var allow = new[] { b.Free[0], b.Free[1], b.Free[2] };
                var pool = PoolOf(town, true);
                int got = 0;
                for (int k = 0; k < n; k++)
                {
                    var it = TakeLevel(arm, OrderFor(troop), allow);
                    if (it == null) break;
                    int c; pool.TryGetValue(it, out c); pool[it] = c + 1;
                    got++;
                }
                _dVetIn += got; _dVetNoHorse += n - got;
                SaddleLaw.VetTake(party, arm, pool, troop, n, got);   // E8/H (271): weteran zabiera tez uprzaz (para) - wolna w zbrojowni partii po jego odejsciu
                if (got > 0) HorseState.Refresh(party);
            }
            catch (Exception e) { Stumble("VetTakeHorses", e); }
        }

        /// <summary>RecruitKit (najem konnego najemnika przez AI): kon z puli miasta (kategoria wedlug tieru) albo null.</summary>
        internal static ItemObject VetHireHorse(Settlement town, CharacterObject troop)
        {
            try
            {
                var p = PoolOf(town, false);
                var it = TakeLevel(p, OrderFor(troop), null);
                if (it == null && p != null)
                {
                    // egzotyczny albo juczny w puli (spoza IsPlainMount) - pierwszy z brzegu
                    foreach (var kv in p) if (kv.Value > 0 && IsHorse(kv.Key)) { it = kv.Key; break; }   // E8/H: w puli lezy tez uprzaz weteranow - to nie wierzchowiec
                    if (it != null) { int c = p[it]; if (c <= 1) p.Remove(it); else p[it] = c - 1; }
                }
                if (it != null) _dVetHire++; else _dVetHireNone++;
                return it;
            }
            catch (Exception e) { Stumble("VetHireHorse", e); return null; }
        }

        /// <summary>Raz na dobe: konie ponad konnych weteranow miasta (odeszli do domu, najal ich gracz z kompletem DTE) - na polke miasta (porzucone).
        /// Wylaczony klucz - cala pula na polki (nic w nicosc).</summary>
        private static void VetPoolDaily()
        {
            EnsureLoaded();
            if (_vetPool.Count == 0) return;
            bool on = VetHorseOn;
            var drop = new List<string>();
            foreach (var kv in _vetPool)
            {
                try
                {
                    var st = Settlement.Find(kv.Key);
                    // E8/H (271): w puli leza konie i - od E8/H - uprzaz weteranow (para). Konie liczone osobno (jak dotad wobec konnych weteranow miasta);
                    // uprzaz ponad konie, ktore zostaja w puli, idzie na polke miasta razem z nimi (regula wylaczona - cala uprzaz na polke: nic w nicosc)
                    int total = 0, harness = 0;
                    foreach (var x in kv.Value) { if (IsHorse(x.Key)) total += Math.Max(0, x.Value); else harness += Math.Max(0, x.Value); }
                    if (total + harness <= 0) { drop.Add(kv.Key); continue; }
                    int mounted = 0, old;
                    if (on && st != null) PeopleBook.VetInTown(st, out mounted, out old);
                    int excess = total - (on ? mounted : 0);
                    int excessHar = harness - (SaddleLaw.On ? total - Math.Max(0, excess) : 0);
                    if (excess <= 0 && excessHar <= 0) continue;
                    var m = MarketOf(st);
                    if (m == null) continue;
                    var cheap = new List<ItemObject>(kv.Value.Keys);
                    cheap.Sort((a, b) => a.Value.CompareTo(b.Value));
                    foreach (var it in cheap)
                    {
                        bool horse = IsHorse(it);
                        int ex = horse ? excess : excessHar;
                        if (ex <= 0) continue;
                        int c = kv.Value[it];
                        int k = Math.Min(c, ex);
                        if (k <= 0) continue;
                        if (c - k > 0) kv.Value[it] = c - k; else kv.Value.Remove(it);
                        m.ItemRoster.AddToCounts(new EquipmentElement(it), k);
                        if (horse) { excess -= k; _dVetOut += k; } else { excessHar -= k; SaddleLaw.NoteVetOut(k); }
                    }
                    if (kv.Value.Count == 0) drop.Add(kv.Key);
                }
                catch (Exception e) { Stumble("VetPoolDaily", e); }
            }
            foreach (var k in drop) _vetPool.Remove(k);
        }

        /// <summary>HorseBook (stan koni): konie zbrojowni gracza (DTE ArmyArmory) wedlug kategorii - zgon konia gracza w misji schodzi ze stanu (ujscie), lup DTE
        /// dla gracza i zdjecie kopii u pokonanych AI - przeniesienie w stanie.</summary>
        internal static void PlayerArmoryCats(long[] dst)
        {
            var pa = PlayerArmory();
            if (pa == null) return;
            for (int i = 0; i < pa.Count; i++)
            {
                var el = pa.GetElementCopyAtIndex(i);
                int c = HorseBook.Cat(el.EquipmentElement.Item);
                if (c >= 0 && el.Amount > 0) dst[c] += el.Amount;
            }
        }

        /// <summary>561 (DeadMounts561): z puli weteranow schodza wierzchowce, ktorych nikt nie moze trzymac (jednorozec, kon umarlych) - ujscie, note liczy.</summary>
        internal static void Purge561(Func<ItemObject, bool> bad, Action<ItemObject, int> note)
        {
            EnsureLoaded();
            var drop = new List<string>();
            foreach (var kv in _vetPool)
            {
                if (kv.Value == null) continue;
                List<ItemObject> kill = null;
                foreach (var x in kv.Value) if (x.Key != null && x.Value > 0 && bad(x.Key)) { if (kill == null) kill = new List<ItemObject>(); kill.Add(x.Key); }
                if (kill == null) continue;
                foreach (var it in kill) { int n = kv.Value[it]; kv.Value.Remove(it); note(it, n); }
                if (kv.Value.Count == 0) drop.Add(kv.Key);
            }
            foreach (var k in drop) _vetPool.Remove(k);
        }

        /// <summary>HorseBook (stan koni): konie w pulach karczm wedlug kategorii.</summary>
        internal static void VetPoolCats(long[] dst)
        {
            EnsureLoaded();
            foreach (var p in _vetPool.Values) foreach (var kv in p) { int c = HorseBook.Cat(kv.Key); if (c >= 0 && kv.Value > 0) dst[c] += kv.Value; }
        }

        // ================================================================ (4) DARY STARTOWE Z POLKI SIEDZIBY
        /// <summary>ArmsFromPeople.GiftsFin: true - dary obsluzyl K1 (zakup z polki, nie dar z niczego) - licznik darow E4/8 bez tej sztuki. Odczyt zeruje.</summary>
        internal static bool TakeGiftRun() { bool r = _giftRun; _giftRun = false; return r; }

        public static bool GiftPrefix(MobileParty __0)
        {
            if (__0 == null || !SeatOn) return true;
            if (Campaign.Current == null || !Campaign.Current.GameStarted) return true;   // nowa kampania - dorobek startowy jak w grze (stan wyjsciowy ksiegi), jak SpawnGrain
            _giftRun = true;
            try { SeatGifts(__0); } catch (Exception e) { Stumble("GiftPrefix", e); }   // wyjatek - w strone braku (gra nie daje z niczego)
            return false;
        }

        private static void SeatGifts(MobileParty party)
        {
            _dGiftParties++;
            // te same liczby co gra (G HeroSpawnCampaignBehavior.GiveInitialItemsToParty): wierzchowce x7, zywnosc x0.1 produkcji wsi w zasiegu
            var want = new Dictionary<ItemObject, int>();
            float range = 2f * Campaign.Current.EstimatedAverageLordPartySpeed * (float)CampaignTime.HoursInDay;
            foreach (var st in Campaign.Current.Settlements)
            {
                if (st == null || !st.IsVillage || st.Village == null || st.Village.VillageType == null) continue;
                float ratio;
                float dist = Campaign.Current.Models.MapDistanceModel.GetDistance(party, st, false, party.NavigationCapability, out ratio);
                if (!(dist < range)) continue;
                foreach (var pr in st.Village.VillageType.Productions)
                {
                    var it = pr.Item1;
                    if (it == null) continue;
                    float f = (it.ItemType == ItemObject.ItemTypeEnum.Horse && it.HorseComponent != null && it.HorseComponent.IsRideable && !it.HorseComponent.IsPackAnimal) ? 7f : (it.IsFood ? 0.1f : 0f);
                    if (f <= 0f) continue;
                    float men = ((float)party.MemberRoster.TotalManCount + 2f) / 200f;
                    int n = MBRandom.RoundRandomized(f * pr.Item2 * (1f - dist / range) * men);
                    if (n > 0) { int c; want.TryGetValue(it, out c); want[it] = c + n; }
                }
            }
            if (want.Count == 0) return;
            var lord = party.LeaderHero;
            var clan = party.ActualClan ?? (lord != null ? lord.Clan : null);
            Settlement seat = null;
            try { seat = clan != null ? ClanBudget.Seat(clan) : null; } catch { seat = null; }
            if (seat != null && (seat.IsUnderSiege || seat.Town == null || seat.ItemRoster == null || (party.MapFaction != null && seat.MapFaction != null && party.MapFaction.IsAtWarWith(seat.MapFaction)))) seat = null;
            if (seat == null || lord == null)
            {
                _dGiftNoSeat++;
                foreach (var kv in want) { if (IsHorse(kv.Key)) _dGiftNoHorse += kv.Value; else _dGiftNoFood += kv.Value; }
                return;
            }
            int budget = Math.Max(0, lord.Gold);
            int cap = 0;
            bool capped = lord.Clan != null && ClanBudget.GearCap(lord.Clan, out cap);
            if (capped) budget = Math.Min(budget, cap);
            int paid = 0;
            var shelf = seat.ItemRoster;
            // P2/C3 (audyt zbior-e8 [zderzenia] + TRIAZ-2 H-1 Poprawka 2): JEDNA regula daru koni - partia kupuje przy siedzibie tylko te konie, ktorych jeszcze
            // nie ma, i do kupionego konia bierze siodlo. (1) Konie pod siodlo, ktore partia juz ma (zbrojownia DTE + tabor - w dobach 1-3 nowej kampanii
            // dorobek startowy E8/T daje konia i rzad kazdemu jezdzcy przed tym darem), schodza z potrzeby z wzoru gry: bez drugiego zaopatrzenia.
            // (2) Po koniach i zywnosci: siodlo do kazdego kupionego konia pod siodlo, najwyzej tylu jezdzcom objetym regula, ilu nie ma jeszcze uprzezy.
            SaddleLaw.PairState ps = null;
            int haveMounts = 0, boughtPlain = 0;
            try { ps = SaddleLaw.Pairs(party); haveMounts = ps.Horses + Stables.CountAnyMounts(party.Party); }
            catch (Exception e) { Stumble("SeatGifts(stan)", e); ps = null; haveMounts = 0; }
            // konie najpierw, potem zywnosc
            var order = new List<KeyValuePair<ItemObject, int>>(want);
            order.Sort((a, b) => (IsHorse(b.Key) ? 1 : 0).CompareTo(IsHorse(a.Key) ? 1 : 0));
            foreach (var kv in order)
            {
                bool horse = IsHorse(kv.Key);
                int need = kv.Value;
                if (horse && haveMounts > 0 && Stables.IsPlainMount(kv.Key))
                {
                    int cut = Math.Min(need, haveMounts);
                    need -= cut; haveMounts -= cut; _dGiftHadHorse += cut;
                }
                // ta sama sztuka, potem ta sama kategoria (kon pod siodlo tej samej kategorii; zywnosc tej samej kategorii)
                for (int pass = 0; pass < 2 && need > 0; pass++)
                {
                    for (int i = 0; i < shelf.Count && need > 0; i++)
                    {
                        var el = shelf.GetElementCopyAtIndex(i);
                        var it = el.EquipmentElement.Item;
                        if (el.Amount <= 0 || it == null) continue;
                        bool match = pass == 0 ? it == kv.Key
                                               : it != kv.Key && it.ItemCategory == kv.Key.ItemCategory && (!horse || (Stables.IsPlainMount(it) && it.HorseComponent != null && it.HorseComponent.IsRideable));
                        if (!match) continue;
                        int left = budget - paid;
                        if (left <= 0) break;
                        int cost, first, last;
                        var cel = el.EquipmentElement;
                        int took = ShelfBuy.Take(shelf, cel, Math.Min(need, el.Amount), left, () => Stables.ShelfPrice(seat, cel), out cost, out first, out last);
                        if (took <= 0) continue;
                        party.ItemRoster.AddToCounts(cel, took);
                        paid += cost; need -= took;
                        if (horse) { _dGiftHorses += took; if (Stables.IsPlainMount(cel.Item)) boughtPlain += took; } else _dGiftFood += took;
                        i = -1;   // polka sie zmienila (usuniety wiersz) - od nowa
                    }
                }
                if (need > 0) { if (horse) _dGiftNoHorse += need; else _dGiftNoFood += need; }
            }
            if (boughtPlain > 0 && ps != null) paid += SeatSaddles(party, seat, ps, boughtPlain, budget - paid);
            if (paid > 0)
            {
                GiveGoldAction.ApplyForCharacterToSettlement(lord, seat, paid);
                if (capped && lord.Clan != null) ClanBudget.GearSpent(lord.Clan, paid);
                _dGiftGold += paid;
            }
        }

        /// <summary>
        /// P2/C3 (TRIAZ-2 H-1 Poprawka 2; bieg 2: wojny fabuly ROT w dobie 22 - 291 nowych partii i 739 koni z polek siedzib w 2 doby, "z koniem bez uprzezy"
        /// 116 -> 567): nowa druzyna kupuje przy siedzibie siodlo do kazdego konia kupionego w tym darze - PARY, nie "mniej koni". Tylko partie pod regula E8/H
        /// (SaddleLaw.Ruled). Ile: min(kupione konie pod siodlo, jezdzcy objeci regula bez uprzezy w zbrojowni i taborze). Sztuki najtansze najpierw, filtry
        /// jak AiGear.BuySaddles (rodzina konia, bez unikatow, czarnej listy DTE, dodatnich stanow i ponad sufit ceny - AiBuyRules bez licznikow wizyty AI),
        /// kazda po swojej cenie (ShelfBuy.Take), bez podlogi polki - jak konie w tym darze. Sztuka do taboru jak kon (SaddleLaw.Avail liczy tabor, postoj
        /// przenosi do zbrojowni przed zakupem AiGear - bez podwojnego kupna). Platnik i budzet te same co konie: reszta "budget - paid" (kiesa wodza,
        /// przydzial sprzetu rodu), zaplata razem z konmi jednym przelewem do siedziby (wolajacy). Zwraca koszt.
        /// </summary>
        private static int SeatSaddles(MobileParty party, Settlement seat, SaddleLaw.PairState ps, int boughtPlain, int budget)
        {
            int spent = 0;
            try
            {
                if (party == null || seat == null || seat.Town == null || seat.ItemRoster == null || budget <= 0 || !SaddleLaw.Ruled(party.Party)) return 0;
                int want = Math.Min(boughtPlain, Math.Max(0, ps.Riders - ps.Harness - SaddleLaw.BagFit(party.ItemRoster)));
                if (want <= 0) return 0;
                var shelf = seat.ItemRoster;
                var cands = new List<KeyValuePair<EquipmentElement, int>>();   // sztuka -> cena z przegladu
                var stock = new List<int>();
                for (int i = 0; i < shelf.Count; i++)
                {
                    var el = shelf.GetElementCopyAtIndex(i);
                    var it = el.EquipmentElement.Item;
                    if (el.Amount <= 0 || !SaddleLaw.Fits(it)) continue;
                    if (ArmsPricing.IsUnique(it) || !AiGear.DteTakes(it) || AiBuyRules.Barred(el.EquipmentElement, false)) continue;
                    int price = seat.Town.MarketData.GetPrice(el.EquipmentElement, party, false, seat.Party);
                    if (price <= 0 || AiBuyRules.OverCap(el.EquipmentElement, price, false)) continue;
                    cands.Add(new KeyValuePair<EquipmentElement, int>(el.EquipmentElement, price));
                    stock.Add(el.Amount);
                }
                var ord = new int[cands.Count];
                for (int i = 0; i < ord.Length; i++) ord[i] = i;
                Array.Sort(ord, (x, y) => cands[x].Value != cands[y].Value ? cands[x].Value.CompareTo(cands[y].Value) : x.CompareTo(y));
                bool fresh = true;   // cena z przegladu wazna do pierwszego zakupu (polka ta sama), potem liczona od nowa
                int left = want;
                for (int oi = 0; oi < ord.Length && left > 0 && spent < budget; oi++)
                {
                    var cel = cands[ord[oi]].Key;
                    int price = fresh ? cands[ord[oi]].Value : seat.Town.MarketData.GetPrice(cel, party, false, seat.Party);
                    if (price <= 0 || price > budget - spent) continue;
                    if (AiBuyRules.OverCap(cel, price, false)) continue;
                    int cost, first, last;
                    int took = ShelfBuy.Take(shelf, cel, Math.Min(left, stock[ord[oi]]), budget - spent, () => seat.Town.MarketData.GetPrice(cel, party, false, seat.Party), out cost, out first, out last, price, cap: AiBuyRules.CapPrice(cel));
                    if (took <= 0) continue;
                    fresh = false;
                    party.ItemRoster.AddToCounts(cel, took);
                    spent += cost; left -= took;
                    _dGiftSaddles += took;
                }
                if (left > 0) _dGiftNoSaddle += left;
                _dGiftSaddleGold += spent;
            }
            catch (Exception e) { Stumble("SeatSaddles", e); }   // wyjatek - w strone braku; sztuki juz zdjete sa w taborze i w koszcie (spent)
            return spent;
        }

        // ================================================================ (5) ZAMIANY ROT (liczniki - RotHorseGuard)
        internal static void NoteRot(int horse, int foot, int keep) { _dRotHorse += horse; _dRotFoot += foot; _dRotKeep += keep; }

        // ================================================================ ksiega koni (HorseBook) i linia doby
        /// <summary>Zgony koni dnia (zdjete ze zbrojowni - ujscie w ksiedze) wedlug kategorii.</summary>
        internal static void DeathsCats(long[] dst)
        {
            for (int i = 0; i < Cats; i++) dst[i] += _dDeadMission[i] + _dDeadAuto[i];
        }

        private static string Row(long[] a) { var p = new string[Cats]; for (int i = 0; i < Cats; i++) p[i] = a[i].ToString(CultureInfo.InvariantCulture); return string.Join("/", p); }

        /// <summary>Pozycje K1 w linii "Konie (E6/0)" (przeniesienia - informacyjnie, poza mianownikiem).</summary>
        internal static string BookPart()
        {
            long dm = 0, da = 0; for (int i = 0; i < Cats; i++) { dm += _dDeadMission[i]; da += _dDeadAuto[i]; }
            return "polegle (misja " + dm + " / autobitwa " + da + ", W " + W.ToString("0.00", CultureInfo.InvariantCulture) + ") " + Row(Sum(_dDeadMission, _dDeadAuto))
                   + " | przeniesienia: lup zwyciezcow " + _dLootMoved + " (kopie DTE zdjete u pokonanych " + _dLootCopies + "), dobytek rozbitych do zwyciezcow " + _dSpWinHorses
                   + ", porzucone do osad " + (_dSpShelfHorses + _dBkHorses + _dGameHorses) + ", pula weteranow +" + _dVetIn + "/-" + (_dVetHire + _dVetOut)
                   + ", dary startowe z polki: konie " + _dGiftHorses + ", zywnosc " + _dGiftFood + " / brak " + _dGiftNoHorse + "/" + _dGiftNoFood;
        }

        private static long[] Sum(long[] a, long[] b) { var r = new long[Cats]; for (int i = 0; i < Cats; i++) r[i] = a[i] + b[i]; return r; }

        internal static void Daily()
        {
            try { VetPoolDaily(); } catch (Exception e) { Stumble("Daily(pula)", e); }
            try
            {
                int day = (int)CampaignTime.Now.ToDays;
                // migawki zwyciezcow starsze niz doba - partia nie zostala zniszczona w tej bitwie
                var old = new List<MobileParty>();
                foreach (var kv in _beaten) if (kv.Value.Day < day - 1) old.Add(kv.Key);
                foreach (var k in old) _beaten.Remove(k);
                var s = Settings.Current;
                string yn(bool b) => b ? "TAK" : "NIE";
                bool any = s != null && (s.HorsesDieOnlyKilled || s.SpoilsOfBrokenParties || s.VeteranKeepsHorse || s.NewPartyHorsesFromSeat || s.TroopSwapNeedsHorse);
                long pool = 0; foreach (var p in _vetPool.Values) foreach (var x in p) if (IsHorse(x.Key)) pool += Math.Max(0, x.Value);   // E8/H: konie (uprzaz puli - linia "Jezdzcy i uprzaz (E8/H)")
                int min = s != null ? Math.Max(1, s.HorseDeathRatioMinBattles) : 50;
                var sb = new StringBuilder();
                sb.Append("Konie - smierc, lup, dobytek (E6/K1): dzien ").Append(day).Append(any ? " | CZYNNE" : " | WYLACZONE (wszystkie klucze K1)")
                  .Append(": konie gina zabite ").Append(yn(DieOn)).Append(", dobytek rozbitych ").Append(yn(SpoilsOn)).Append(", kon weterana ").Append(yn(VetHorseOn))
                  .Append(", dary z polki siedziby ").Append(yn(SeatOn)).Append(", zamiany ROT ").Append(yn(s != null && s.TroopSwapNeedsHorse && RotHorseGuard.AllOn))
                  .Append(" | polegle w misji (zdjete ze zbrojowni) ").Append(Row(_dDeadMission)).Append(", poza zbrojownia wlasciciela ").Append(_dMissionOutside)
                  .Append(", pokonani bez zwrotu DTE: kopia lupu u zabojcy zdjeta ").Append(_dMissionKiller).Append(", kon zszedl juz przy wejsciu w pole ").Append(_dMissionGone)
                  .Append(" (zgony koni ").Append(_dMissionHorses).Append(" / jezdzcow ").Append(_dMissionRiders).Append(", nowych obserwacji ").Append(_dObsNew).Append(")")
                  .Append(" | polegle w autobitwie ").Append(Row(_dDeadAuto)).Append(" (zabitych jezdzcow ").Append(_dAutoKilled).Append(", bez konia ok. ").Append(_dAutoNoHorse)
                  .Append(", wylosowanych zgonow ").Append(_dAutoExp).Append(", partii ").Append(_dAutoParties).Append(")")
                  .Append(" | W ").Append(W.ToString("0.000", CultureInfo.InvariantCulture)).Append(" (obserwacji ").Append(_obs).Append("/").Append(min)
                  .Append(", z misji ").Append(_obsRiders > 0 ? ((double)_obsHorses / _obsRiders).ToString("0.000", CultureInfo.InvariantCulture) : "-").Append(")")
                  .Append(" | lup DTE: dopisane zwyciezcom ").Append(_dLootMoved).Append(", kopie zdjete u pokonanych ").Append(_dLootCopies).Append(", brak u pokonanych ").Append(_dLootCopiesMissing)
                  .Append(" | dobytek rozbitych (partii ").Append(_dSpParties).Append("): do zwyciezcow sztuk ").Append(_dSpWinPcs).Append(" (koni ").Append(_dSpWinHorses)
                  .Append("), na polki osad ").Append(_dSpShelfPcs).Append(" (koni ").Append(_dSpShelfHorses).Append(", ponad udzwig ").Append(_dSpOverflow)
                  .Append("), w tym konie zbrojowni rozbitych ").Append(_dSpArmHorses).Append(", BK karawany na polki ").Append(_dBkPcs).Append(" (koni ").Append(_dBkHorses)
                  .Append("), karawany gry na polki (f16-ksiega) ").Append(_dGamePcs).Append(" (koni ").Append(_dGameHorses)
                  .Append("), zostalo w taborze (unikaty, nie-towar) ").Append(_dSpLeft).Append(", bez miejsca ").Append(_dSpNoWhere)
                  .Append(", pominiete partie bez niszczyciela (inne mody, dostawy BK) ").Append(_dSpSkip)
                  .Append(", polki wedlug osady (P3/Z3-B, klucz ").Append(yn(s != null && s.SpoilsNonFoodToTown)).Append("): zamki ").Append(_dShCastle).Append(", miasta ").Append(_dShTown)
                  .Append(", towar nie-zywnosciowy z zamku do miasta ").Append(_dShToTown).Append(", bez miasta ").Append(_dShNoTown)
                  .Append("; zelazo zamki/miasta ").Append(_dShIronCastle).Append('/').Append(_dShIronTown).Append(", drewno zamki/miasta ").Append(_dShWoodCastle).Append('/').Append(_dShWoodTown)
                  .Append(LordDiscard.Segment())   // P3/Z4: towar kasowany lordom przez gre (ponad udzwig) - liczniki doby
                  .Append(" | pula weteranow: +").Append(_dVetIn).Append(" (bez konia ").Append(_dVetNoHorse).Append(", gracz bez zmian ").Append(_dVetPlayer).Append(") / -")
                  .Append(_dVetHire + _dVetOut).Append(" (najem ").Append(_dVetHire).Append(", na polki ").Append(_dVetOut).Append("), stan ").Append(pool)
                  .Append(", karczma z typem pieszym zamiast konnego ").Append(_dVetFootShown).Append(" | najemnik: kon z puli ").Append(_dVetHire)
                  .Append(", bez konia ").Append(_dVetHireNone).Append(", kon z wzorca ").Append(_dMercTemplate)
                  .Append(" | dary startowe (partii ").Append(_dGiftParties).Append("): z polki konie ").Append(_dGiftHorses).Append(", zywnosc ").Append(_dGiftFood)
                  .Append(", brak koni ").Append(_dGiftNoHorse).Append(", brak zywnosci ").Append(_dGiftNoFood).Append(", bez siedziby ").Append(_dGiftNoSeat)
                  .Append(", zloto do siedzib ").Append(_dGiftGold).Append(", z niczego 0")
                  .Append("; siodla z polki siedziby (P2/C3) ").Append(_dGiftSaddles).Append(" / brak ").Append(_dGiftNoSaddle).Append(", w tym zloto za siodla ").Append(_dGiftSaddleGold)
                  .Append(", konie nie kupione - partia juz je miala ").Append(_dGiftHadHorse)
                  .Append(" | zamiany ROT na konnego: z koniem ").Append(_dRotHorse).Append(", na pieszego ").Append(_dRotFoot).Append(", zostal konny bez konia ").Append(_dRotKeep)
                  .Append(" | wpiecie: misja ").Append(_wMission).Append(", okno DTE ").Append(_wDte).Append(", BK karawany ").Append(_wBk).Append(", karawany gry ").Append(_wGame).Append(", rozliczenie DTE ").Append(_wFin).Append(", dary ").Append(_wGift)
                  .Append(" | potkniecia dzis ").Append(_dStumbles).Append(" (razem ").Append(_stumbles).Append(").");
                Log.Info(sb.ToString());
            }
            catch (Exception e) { Stumble("Daily", e); }
            try { P2Line((int)CampaignTime.Now.ToDays); } catch (Exception e) { Stumble("P2Line", e); }   // E8/P2 (244): "Lup DTE - kopie (E8/P2)" - przed zerowaniem dnia (tylko log)
            try { LLine((int)CampaignTime.Now.ToDays); } catch (Exception e) { Stumble("LLine", e); }     // E8/L (252): "Lup i dary (E8/L)" - przed zerowaniem dnia (tylko log)
            ClearDay();
        }

        // ================================================================ zapis
        internal static string Export()
        {
            EnsureLoaded();
            var sb = new StringBuilder();
            sb.Append("w:").Append(_obs).Append(':').Append(_obsRiders).Append(':').Append(_obsHorses).Append('\n');
            foreach (var kv in _vetPool)
            {
                if (kv.Value.Count == 0) continue;
                sb.Append("p:").Append(kv.Key).Append(':');
                bool first = true;
                foreach (var x in kv.Value)
                {
                    if (x.Key == null || x.Value <= 0) continue;
                    if (!first) sb.Append(',');
                    sb.Append(x.Key.StringId).Append('=').Append(x.Value);
                    first = false;
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }

        internal static void Import(string data)
        {
            _pending = data;
            _obs = _obsRiders = _obsHorses = 0; _vetPool.Clear();
        }

        /// <summary>Rozwiazanie zapisu przy pierwszym uzyciu (przedmioty po wczytaniu - jak RecruitKit _pending).</summary>
        private static void EnsureLoaded()
        {
            if (_pending == null) return;
            string data = _pending; _pending = null;
            try
            {
                foreach (var line in data.Split('\n'))
                {
                    if (line.Length < 2) continue;
                    if (line.StartsWith("w:"))
                    {
                        var p = line.Split(':');
                        if (p.Length >= 4)
                        {
                            long.TryParse(p[1], out _obs); long.TryParse(p[2], out _obsRiders); long.TryParse(p[3], out _obsHorses);
                        }
                    }
                    else if (line.StartsWith("p:"))
                    {
                        int a = line.IndexOf(':', 2);
                        if (a < 0) continue;
                        string town = line.Substring(2, a - 2);
                        var d = new Dictionary<ItemObject, int>();
                        foreach (var pair in line.Substring(a + 1).Split(','))
                        {
                            int e = pair.IndexOf('=');
                            if (e <= 0) continue;
                            int n;
                            if (!int.TryParse(pair.Substring(e + 1), out n) || n <= 0) continue;
                            var it = MBObjectManager.Instance.GetObject<ItemObject>(pair.Substring(0, e));
                            if (it == null) continue;
                            int c; d.TryGetValue(it, out c); d[it] = c + n;
                        }
                        if (d.Count > 0) _vetPool[town] = d;
                    }
                }
            }
            catch (Exception e) { Stumble("EnsureLoaded", e); }
        }

        // ================================================================ latki
        internal static void ApplyAll(Harmony h)
        {
            try
            {
                var tEvery = AccessTools.TypeByName("DynamicTroopEquipmentReupload.EveryoneCampaignBehavior");
                var m = tEvery != null ? AccessTools.Method(tEvery, "OnMapEventEnded", new[] { typeof(MapEvent) }) : null;
                if (m != null)
                {
                    h.Patch(m, prefix: new HarmonyMethod(typeof(HorseFate), nameof(DtePrefix)) { priority = Priority.First },
                            postfix: new HarmonyMethod(typeof(HorseFate), nameof(DtePostfix)) { priority = Priority.Last });
                    _wDte = "wpiete";
                }
                else _wDte = "BRAK (DTE EveryoneCampaignBehavior.OnMapEventEnded)";
            }
            catch (Exception e) { _wDte = "BLAD"; Log.Error("HorseFate.ApplyAll(DTE okno)", e); }
            try
            {
                var tLogic = AccessTools.TypeByName("DynamicTroopEquipmentReupload.DynamicTroopMissionLogic");
                var m = tLogic != null ? AccessTools.Method(tLogic, "OnEndMission") : null;
                if (m != null) { h.Patch(m, postfix: new HarmonyMethod(typeof(HorseFate), nameof(EndMissionPostfix))); _endWired = true; _tDteLogic = tLogic; }
                // recenzja K1: strona pokonana w rozliczeniu DTE (bez wpiecia - droga wlasciciela jak dotad)
                var fin = tLogic != null ? AccessTools.Method(tLogic, "FinalizeMission") : null;
                _fDteEnded = tLogic != null ? AccessTools.Field(tLogic, "_isMissionEnded") : null;
                _fDteInit = tLogic != null ? AccessTools.Field(tLogic, "_areDistributorsInitialized") : null;
                if (fin != null && _fDteEnded != null && _fDteInit != null)
                { h.Patch(fin, prefix: new HarmonyMethod(typeof(HorseFate), nameof(FinalizePrefix)) { priority = Priority.First }); _wFin = "wpiete"; }
                else _wFin = "BRAK (DTE FinalizeMission) - padle konie pokonanych droga wlasciciela";
            }
            catch (Exception e) { Log.Error("HorseFate.ApplyAll(DTE koniec misji)", e); }
            try
            {
                var tBk = AccessTools.TypeByName("BannerKings.Behaviours.BKCaravansBehavior");
                var m = tBk != null ? AccessTools.Method(tBk, "OnMapEventEnded", new[] { typeof(MapEvent) }) : null;
                if (m != null)
                {
                    h.Patch(m, prefix: new HarmonyMethod(typeof(HorseFate), nameof(BkPrefix)), postfix: new HarmonyMethod(typeof(HorseFate), nameof(BkPostfix)));
                    _wBk = "wpiete";
                }
                else _wBk = "BRAK (BK BKCaravansBehavior.OnMapEventEnded)";
            }
            catch (Exception e) { _wBk = "BLAD"; Log.Error("HorseFate.ApplyAll(BK karawany)", e); }
            try
            {
                // f16-ksiega: kopia gry tej samej reguly (metoda zadeklarowana w CaravansCampaignBehavior - DeclaredMethod, CLAUDE.md 7 "latka na metode dziedziczona")
                var m = AccessTools.DeclaredMethod(typeof(CaravansCampaignBehavior), "OnMapEventEnded", new[] { typeof(MapEvent) });
                if (m != null)
                {
                    h.Patch(m, prefix: new HarmonyMethod(typeof(HorseFate), nameof(GamePrefix)), postfix: new HarmonyMethod(typeof(HorseFate), nameof(BkPostfix)));
                    _wGame = "wpiete";
                }
                else _wGame = "BRAK (CaravansCampaignBehavior.OnMapEventEnded)";
            }
            catch (Exception e) { _wGame = "BLAD"; Log.Error("HorseFate.ApplyAll(karawany gry)", e); }
            try
            {
                var m = AccessTools.Method(typeof(HeroSpawnCampaignBehavior), "GiveInitialItemsToParty", new[] { typeof(MobileParty) });
                if (m != null)
                {
                    // Last: po prefiksie pomiaru E4/8 (ArmsFromPeople.GiftsPre - migawka taboru); jego finalizer pyta TakeGiftRun
                    h.Patch(m, prefix: new HarmonyMethod(typeof(HorseFate), nameof(GiftPrefix)) { priority = Priority.Last });
                    _wGift = "wpiete";
                }
                else _wGift = "BRAK (GiveInitialItemsToParty)";
            }
            catch (Exception e) { _wGift = "BLAD"; Log.Error("HorseFate.ApplyAll(dary)", e); }
        }
    }

    /// <summary>E6/K1 (211): zgony koni w misji - kon kazdego jezdzca-szeregowego partii pamietany przy spawnie; agent konia zabity = zgon (HorseFate).</summary>
    internal sealed class HorseFateMission : MissionLogic
    {
        private sealed class Rec { public MobileParty Party; public ItemObject Item; public Agent Rider; public BattleSideEnum Side; }
        private readonly Dictionary<Agent, Rec> _mounts = new Dictionary<Agent, Rec>();
        private readonly HashSet<Agent> _riders = new HashSet<Agent>();

        private static MobileParty PartyOf(Agent a)
        {
            try
            {
                var pb = a.Origin != null ? a.Origin.BattleCombatant as PartyBase : null;
                return pb != null ? pb.MobileParty : null;
            }
            catch { return null; }
        }

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            try
            {
                if (agent == null || !agent.IsHuman || agent.MountAgent == null) return;
                if (agent.Character == null || agent.Character.IsHero) return;   // konie bohaterow - ich rynsztunek, poza zbrojownia
                var mp = PartyOf(agent);
                if (mp == null) return;
                var it = agent.SpawnEquipment[EquipmentIndex.Horse].Item;
                if (it == null) return;
                _mounts[agent.MountAgent] = new Rec { Party = mp, Item = it, Rider = agent, Side = agent.Team != null ? agent.Team.Side : BattleSideEnum.None };
                _riders.Add(agent);
            }
            catch { }
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            try
            {
                if (affectedAgent == null) return;
                if (affectedAgent.IsMount)
                {
                    Rec r;
                    if (_mounts.TryGetValue(affectedAgent, out r))
                    {
                        if (agentState == AgentState.Killed) HorseFate.NoteMissionHorse(r.Party, r.Item, r.Rider, r.Side);
                        _mounts.Remove(affectedAgent);
                    }
                    return;
                }
                if (_riders.Remove(affectedAgent))
                {
                    if (agentState == AgentState.Killed) HorseFate.NoteMissionRider();
                    // recenzja K1: zabity/ranny jezdziec - kopie jego rynsztunku DTE daje partii zabojcy ze strony przeciwnej (LootedItems); rozbity/usuniety - bez kopii
                    MobileParty killer = null;
                    bool heroKill = false;
                    if ((agentState == AgentState.Killed || agentState == AgentState.Unconscious) && affectorAgent != null && affectorAgent.Team != null
                        && affectedAgent.Team != null && affectorAgent.Team.Side != affectedAgent.Team.Side)
                    {
                        killer = PartyOf(affectorAgent);
                        // m109-lup: powalil gracz albo towarzysz (kon zabojcy = jego jezdziec, jak BattlefieldLaw.KillerKind)
                        var a = affectorAgent.IsMount && affectorAgent.RiderAgent != null ? affectorAgent.RiderAgent : affectorAgent;
                        heroKill = killer == MobileParty.MainParty && (a == Agent.Main || a.IsHero);
                    }
                    HorseFate.NoteMissionRiderGone(affectedAgent, killer, heroKill);
                }
            }
            catch { }
        }

        protected override void OnEndMission()
        {
            try { HorseFate.MissionEnded(Mission); } catch { }
            _mounts.Clear(); _riders.Clear();
            base.OnEndMission();
        }
    }
}
