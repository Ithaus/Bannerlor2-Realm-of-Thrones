using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Workshops;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// WARSZTAT JAKO FIRMA (Jeff 04.10: "warsztaty AI robia wyrob z jednej jednostki surowca bez
    /// wzgledu na tier i nikt nie placi - zrob to"; plan zatwierdzony, strata rafinacji 20%).
    ///
    /// Vanilla 1.4.8 (WorkshopsCampaignBehavior.TickOneProductionCycleForNotableWorkshop :750):
    /// uzbrojenie robi glownie ukryty warsztat "artisans" w kazdym miescie (~13 szt./dzien, z tego
    /// ~8 bez surowca), wyzsze tiery biora 1 jednostke rudy/drewna/skory na sztuke bez wzgledu na
    /// wyrob, a dla linii z nie-towarem flaga effectCapital = false - zadnego zlota.
    ///
    /// Podmieniamy cykl TYLKO dla linii, ktorych wszystkie wyjscia to uzbrojenie (nie towar handlowy):
    ///  1. wyrob WYBIERANY (Jeff: "co brakuje i ma najlepsza marze"): ranking dnia wszystkich wyrobow
    ///     linii uzbrojenia warsztatu wedle zysku na roboczodzien przy cenach targu (brak = wyzsza cena);
    ///  2. receptura z ArmsPricing.CostOf (waga, materialy, gatunek metalu, dni pracy x jakosc):
    ///     metal -> ruda: 1 ruda (10 kg) daje 1.5 kg surowki, kazdy stopien gatunku x1.25 (strata 20%);
    ///     wegiel -> drewno: 5 drewna na rude (dymarka) + 0.25 drewna na kg metalu (kuznia);
    ///     skora/len/drewno wedle receptury, len zastepowalny welna; ulamki jako dlug warsztatu;
    ///  3. czas: pula roboczodni warsztatu (WorkshopWorkersArtisans / WorkshopWorkers ludzi dziennie,
    ///     najwyzej 60 dni zapasu) - kolczuga zjada tygodnie, grot strzaly chwile;
    ///  4. pieniadze: warsztat placi miastu za surowce (cena targu) i place (WorkshopWagePerDay za
    ///     roboczodzien - zostaja w miescie), miasto placi warsztatowi cene wyrobu z targu;
    ///  5. produkuje TYLKO z zyskiem >= WorkshopMinProfitPercent - zawalona polka obniza cene i hamuje
    ///     produkcje, wojna i braki ja nakrecaja, droga ruda zatrzymuje drogie zbroje.
    /// Linie z towarami (mieso, narzedzia, wino...) i warsztaty GRACZA zostaja vanilla - poza poprawka 174b (PlayerWorkshopsSameRule): linie bez wsadu
    /// (zbroja, strzaly) zamkniete i ruda dla strzelarzy tak jak u notabli (PlayerCyclePrefix, PlayerGatePostfix).
    /// </summary>
    internal static partial class WorkshopLaw   // E8/O2 (266): druga czesc klasy w WorkshopLawFast.cs (pamieci i klucze - te same liczby, mniej pracy)
    {
        /// <summary>Nowa gra/wczytanie: stare przedmioty i pule z poprzedniej kampanii (audyt 04.10 - ryzyko zepsucia save).</summary>
        internal static void Reset() { _pending = null; _market.Clear(); _marketDay = -1; _handsStart = -1f; _handsDay = -1; _ore = _wood = _leather = _linen = _wool = null; _owed.Clear(); _labor.Clear(); _rank.Clear(); _wip.Clear(); _plans.Clear(); _wipBasket.Clear(); NewDay174(); _soldierItems = null; _madeByType.Clear(); _dayStamp = -1; _made = _skipLoss = _skipMat = _skipLabor = _skipGold = _skipFletch = 0; _dayRevenue = _dayCost = 0; Array.Clear(_skipMatBy, 0, _skipMatBy.Length);
            _plFree = _plHeld = _plStumbles = 0; _plErrLogged = false; _freeRawByType.Clear();   // AM-30
            _plFirmCycles = _plFirmMade = _plFirmGame = _plFirmShops = 0; _plFirmRev = _plFirmCost = 0; _plFirmCall = false; _plFirmSeen.Clear();   // 305b
            _plSkipLoss = _plSkipMat = _plSkipLabor = _plSkipGold = _plSkipFletch = _plNoneMade = 0; Array.Clear(_plSkipMatBy, 0, _plSkipMatBy.Length);   // 307c
            WorkshopTrade.Reset();   // warsztaty towarowe w nowej monecie: stan czyszczony razem z warsztatami zbrojnymi (ta metoda idzie z konstruktora ArmouryBehavior)
            TownCrafts.Reset();      // paczka 148: rzemioslo miasta - dlugi wsadu i rak, srednie zuzycia (przed SyncData wczytania)
            TownFletchers.Reset();   // paczka 172: strzelarze miasta - dlugi surowca i rak, kandydaci, liczniki (przed SyncData wczytania)
            KomisReset();            // 429 (A5): zapisy komisu broni (przed SyncData wczytania)
            FastReset();             // E8/O2 (266): pamieci nazw linii i zakazanych oraz liczniki (nowa kampania = nowe obiekty przedmiotow i typow warsztatow)
        }
        private static ItemObject _ore, _wood, _leather, _linen, _wool;
        private static readonly int[] _skipMatBy = new int[4];      // "brak surowca" wedlug surowca: ruda, drewno, skora, len albo welna (tylko licznik)
        private static readonly Dictionary<Workshop, float[]> _owed = new Dictionary<Workshop, float[]>();     // ruda, drewno, skora, len
        private static readonly Dictionary<Workshop, KeyValuePair<float, int>> _labor = new Dictionary<Workshop, KeyValuePair<float, int>>();
        private static int _dayStamp = -1, _made, _skipLoss, _skipMat, _skipLabor, _skipGold, _skipFletch;
        private static int _plFree, _plHeld, _plStumbles;   // poprawka 174b (recenzja): warsztaty gracza - cykle linii bez wsadu zamkniete, cykle czekajace na strzelarzy
        // 305b (PlayerArmsAsFirm): warsztat gracza - linie broni i zbroi Z WSADEM jako firma (ta sama regula co u notabla): cykle przez firme, sztuki, utarg, koszt, cykle
        // oddane grze (wyjatek / brak miasta w CyclePrefix); _plFirmCall - CyclePrefix wolany z PlayerFirm (warsztat gracza nie wraca do gry)
        private static int _plFirmCycles, _plFirmMade, _plFirmGame, _plFirmShops; private static long _plFirmRev, _plFirmCost; private static bool _plFirmCall;
        private static readonly HashSet<Workshop> _plFirmSeen = new HashSet<Workshop>();
        // 307c (krytyk 307 'warsztaty_inwestycje' waga 4): powody postoju cykli firmy gracza (ten sam podzial co liczniki swiata w CyclePrefix) - tylko log
        private static int _plSkipLoss, _plSkipMat, _plSkipLabor, _plSkipGold, _plSkipFletch, _plNoneMade; private static readonly int[] _plSkipMatBy = new int[4];
        private static bool _plErrLogged;
        private static long _dayRevenue, _dayCost;
        private static readonly Dictionary<ItemObject.ItemTypeEnum, int> _madeByType = new Dictionary<ItemObject.ItemTypeEnum, int>();

        internal static bool On { get { var s = Settings.Current; return s != null && s.WorkshopLawEnabled; } }

        private static bool AllOutputsArms(WorkshopType.Production p)
        {
            if (p.Outputs == null || p.Outputs.Count == 0) return false;   // Production to struct
            foreach (var o in p.Outputs) if (o.Item1 == null || o.Item1.IsTradeGood) return false;
            return true;
        }

        private static void Resolve()
        {
            if (_ore != null) return;
            _ore = MBObjectManager.Instance.GetObject<ItemObject>("iron");
            _wood = MBObjectManager.Instance.GetObject<ItemObject>("hardwood");
            _leather = MBObjectManager.Instance.GetObject<ItemObject>("leather");
            _linen = MBObjectManager.Instance.GetObject<ItemObject>("linen");
            _wool = MBObjectManager.Instance.GetObject<ItemObject>("wool");
        }

        private static int _tanned, _woven;
        private static bool TanOrWeave(WorkshopType.Production p, Workshop w)
        {
            try
            {
                var s = Settings.Current;
                // paczka 148: rzemioslo miasta (TownCrafts) przerabia skory, len i welne wedle wartosci w dobie miasta - tu 1:1 juz nie;
                // linia zostaje zablokowana jak reszta "z niczego" (_freeRawBlocked)
                if (TownCrafts.Active) return false;
                if (s.ArtisanTanWeavePerCycle <= 0 || w == null || w.Settlement == null || w.Settlement.Town == null) return false;
                string outId = null;
                foreach (var o in p.Outputs) if (o.Item1 != null) { outId = o.Item1.StringId; break; }
                string inId = outId == "leather" ? "hides" : outId == "linen" ? "flax" : null;
                if (inId == null) return false;
                var inIt = MBObjectManager.Instance.GetObject<ItemObject>(inId);
                var outIt = MBObjectManager.Instance.GetObject<ItemObject>(outId);
                var shelf = w.Settlement.Town.Owner.ItemRoster;
                if (inIt == null || outIt == null || shelf == null) return false;
                int n = Math.Min(s.ArtisanTanWeavePerCycle, shelf.GetItemNumber(inIt));
                if (n <= 0) return false;
                shelf.AddToCounts(inIt, -n);
                shelf.AddToCounts(outIt, n);
                CampaignEventDispatcher.Instance.OnItemProduced(outIt, w.Settlement, n);
                if (outId == "leather") _tanned += n; else _woven += n;
                return true;
            }
            catch { return false; }
        }

        private static float UnitKg(ItemObject it) { return it != null && it.Weight > 0.05f ? it.Weight : 10f; }

        // wpis 50: kopalnia BK robi rude bez wsadu (praca gornikow - to nie "z niczego"), ale w starych sztukach po 10 kg;
        // przy ladunku 100 kg puszczamy co HistBulkUnitFactor-ty cykl, zeby kg rudy sie nie zmienily
        private static bool BulkLineSkip(WorkshopType.Production p)
        {
            try
            {
                if (p.Inputs != null && p.Inputs.Count > 0) return false;
                foreach (var o in p.Outputs)
                {
                    if (o.Item1 == null) continue;
                    string id = o.Item1.StringId;
                    if (id != "iron" && id != "hardwood") return false;
                }
                Resolve();
                float scale = HistoricalPrices.CountScale(_ore);   // E6/R1 (214): lupa liczy sie jak ladunek rudy (nie waga 15 kg)
                return scale > 1.01f && MBRandom.RandomFloat > 1f / scale;
            }
            catch { return false; }
        }

        internal static int StepsOf(CraftingMaterials g)   // internal: MendMaterial (naprawa u kwatermistrza) liczy metal tym samym przelicznikiem gatunku
        {
            switch (g)
            {
                case CraftingMaterials.Iron1: return 0;
                case CraftingMaterials.Iron2: return 1;
                case CraftingMaterials.Iron3: return 2;
                case CraftingMaterials.Iron4: return 3;
                case CraftingMaterials.Iron5: return 4;
                case CraftingMaterials.Iron6: return 5;
                default: return 1;
            }
        }

        /// <summary>Potrzeby surowcow na sztuke: ruda, drewno, skora, len (jednostki rynku), roboczodni.</summary>
        /// <summary>
        /// Placa za jeden roboczodzien przy tej sztuce w tym miescie (pensy). Jeff 07.10 ("wszystko, co dotyczy placenia, musi byc
        /// spojne"): te same dni (HistDays) i ta sama dniowka mistrza wedle tieru (HistoricalPrices.DayWageOf), z ktorych liczy sie
        /// wartosc sztuki - dotad warsztat placil 3 d za dzien nad plyta t6 wycenionym po 10.5 d i roznice bral jako zysk - razy poziom
        /// plac miasta (TownWage). Przy wylaczonym WorkshopWageByTier albo bez cen historycznych - WorkshopWagePerDay jak dotad.
        /// </summary>
        internal static float DayWage(ItemObject it, Town town)
        {
            var s = Settings.Current;
            if (s == null || !s.WorkshopWageByTier) return Math.Max(0f, s != null ? s.WorkshopWagePerDay : 3f);
            float w = HistoricalPrices.On && it != null ? HistoricalPrices.DayWageOf(it) : Math.Max(0f, s.WorkshopWagePerDay);
            return w * TownWage.Index(town);
        }

        internal static float[] Needs(ItemObject it, out float days)
        {
            days = 0f;
            var c = ArmsPricing.CostOf(it);
            if (c == null) return null;
            var s = Settings.Current;
            float crudePerOre = Math.Max(0.1f, s.WorkshopCrudeKgPerOre);
            // wpis 50: liczone w KG, potem na jednostki rynku wedle ich wagi (ladunek rudy/drewna 100 kg)
            Resolve();
            float oreKg = c.MetalKg > 0f ? c.MetalKg / crudePerOre * 10f * (float)Math.Pow(1.25, StepsOf(c.Grade)) : 0f;
            // E6/R1 (214): przy wytopie przy kopalni (Bloomery.On) dymarka jest w okregu kopalni - kuznia miasta pali tylko wegiel kowalski,
            // a metal liczy sie w lupach (lupa = metal ze 100 kg rudy: CountKg; waga lupy 15 kg dalaby 6.7 x zelaza)
            float woodKg = c.WoodKg + (Bloomery.On ? 0f : oreKg * Math.Max(0f, s.WorkshopWoodPerOre)) + c.MetalKg * Math.Max(0f, s.WorkshopForgeWoodPerMetalKg);
            float ore = oreKg / HistoricalPrices.CountKg(_ore);
            float wood = woodKg / UnitKg(_wood);
            days = Math.Max(0.05f, HistoricalPrices.On ? HistoricalPrices.HistDays(it, c) : c.Days);
            days += NobleArms626.Days(it);   // 626b: oprawa broni panskiej t5-t6 - rece i place warsztatu jak w wartosci (0 poza nia)
            return new[] { ore, wood, c.LeatherKg / UnitKg(_leather), c.LinenKg / UnitKg(_linen) };
        }

        private static int Available(ItemRoster r, ItemObject it)
        {
            return it != null && r != null ? r.GetItemNumber(it) : 0;
        }

        /// <summary>Stan polki dla licznika "brak surowca": ruda, drewno, skora, len, welna - liczony raz na przebieg rankingu.</summary>
        private static int[] ShelfHave(ItemRoster shelf)
        {
            return new[] { Available(shelf, _ore), Available(shelf, _wood), Available(shelf, _leather), Available(shelf, _linen), Available(shelf, _wool) };
        }

        /// <summary>Ktorych surowcow brakuje na te sztuke (bit 0 ruda, 1 drewno, 2 skora, 3 len albo welna) - ten sam warunek co
        /// przy rozpoczeciu sztuki, ale sprawdzony dla WSZYSTKICH czterech (petla startu staje na pierwszym braku). Sam odczyt.</summary>
        private static int MissMask(int[] have, float[] owed, float[] need)
        {
            int mask = 0;
            for (int m = 0; m < 4; m++)
            {
                int take = (int)Math.Floor(owed[m] + need[m]);
                if (take <= 0) continue;
                var mi = m == 0 ? _ore : (m == 1 ? _wood : (m == 2 ? _leather : _linen));
                int h = have[m];
                if (m == 3 && h < take && _wool != null) { mi = _wool; h = have[4]; }   // welna za len
                if (mi == null || h < take) mask |= 1 << m;
            }
            return mask;
        }

        public static bool CyclePrefix(WorkshopsCampaignBehavior __instance, WorkshopType.Production production, Workshop workshop, ref bool __result)
        {
            long tc = Cost174.Begin(Cost174.SCycle);   // 174b.5 F6 (probka 1/16, tylko log)
            MemoReset();                               // 174b.5 F4: pamiec cen i stanu surowca tylko w obrebie jednego cyklu
            _planBuiltNow = false;                     // E8/0 (242): czy ten cykl zbudowal plan doby warsztatu (tylko pomiar)
            int pc = DayProfile.Caller; DayProfile.Caller = DayProfile.CWorkshop;   // E8/0: wolajacy cen - warsztaty (tylko pomiar)
            try
            {
                // paczka 172: linia "arrows" (strzaly i belty) - BK robi z niej towar handlowy (BKItemCategories :122), wiec szla droga gry
                // BEZ wsadu (artisans x4, fletcher x1) i z mnoznikiem BK - snopy z niczego. Przy czynnych strzelarzach miasta (TownFletchers)
                // zamknieta w warsztatach notabli: jedna droga amunicji - z rudy i drewna. Warsztat gracza tu nie przychodzi (ForPlayerWorkshop - poprawka 174b: PlayerCyclePrefix).
                if (TownFletchers.ClosesLine(production, workshop)) { TownFletchers.NoteClosed(production, workshop); SupplySignal.RuleHeld(); __result = false; return false; }   // 435-L1-p: poza wykorzystaniem u
                // KONIEC SUROWCOW Z NICZEGO (Jeff 04.10, docs/AUDYT-TOWARY.md 6.2): ukryty warsztat BK
                // "artisans" w kazdym miescie mial linie BEZ wsadu, ktore robily drewno, rude, skory surowe,
                // mieso, skore i plotno z powietrza. Surowce maja przychodzic ze wsi (wiesniacy, karawany).
                if (FreeRawLine(production, workshop))
                {
                    int d0 = (int)CampaignTime.Now.ToDays;
                    if (_dayStamp != d0) { Flush(); _dayStamp = d0; }
                    // wpis 64 (test 15:54: skora ~50 i plotno ~20 sztuk na swiat po 150-1000 d, a skor surowych 3000 i lnu 700
                    // na polkach - za malo garbarni i tkalni): linie skory i plotna rzemieslnikow miasta nie robia ich z niczego,
                    // tylko garbuja skory surowe i tkaja len z wlasnego targu (1 -> 1)
                    if (TanOrWeave(production, workshop)) { __result = true; return false; }
                    _freeRawBlocked++;
                    NoteFreeRaw(workshop, false);   // AM-30: licznik wedlug typu
                    SupplySignal.RuleHeld();        // 435-L1-p: linia surowca bez wsadu zamknieta regula - poza wykorzystaniem u
                    __result = false;
                    return false;
                }
                if (BulkLineSkip(production)) { SupplySignal.RuleHeld(); __result = false; return false; }   // 435-L1-p: kopalnia co N-ty cykl pracuje - poza wykorzystaniem u
                if (Bloomery.TownMineBlocked(production, workshop)) { __result = false; return false; }   // E6/R1 (214): kopalnia BK w miescie/zamku - lupa tylko z drewnem z polki tego miasta
                if (ToolsByUse.Held(production, workshop)) { __result = false; return false; }   // E6/R3 (215): linia narzedzi przy zapasie miasta >= 30 dni popytu - cykl nie idzie (wsad zostaje)
                if (!On || !AllOutputsArms(production) || workshop == null || workshop.Settlement == null) return true;
                if (workshop.Owner == Hero.MainHero && !_plFirmCall) return true;          // warsztaty gracza - vanilla (305b: PlayerArmsAsFirm - linie broni z wsadem przez PlayerFirm)
                if (!Campaign.Current.GameStarted) return true;           // start gry - vanilla zapelnia rynki
                var town = workshop.Settlement.Town;
                if (town == null) return true;
                Resolve();

                // CECHY Z WLASNYMI REKAMI I ROBOTA W TOKU (wpis 48, Jeff 04.10: "tak" na wariant B).
                // Wczesniej rece byly wspolna pula warsztatu, a linie szly po kolei: ubrania i lekka zbroja zjadaly cala pule,
                // do kolczugi (45 dni) i plyty (36-44) nigdy nie dochodzilo. Teraz: kazdy cech warsztatu (krawiec, platnerz,
                // miecznik, lucznik, tarczownik, siodlarz) dostaje rowna czesc rak, a w cechu kazda czynna linia swoja czesc;
                // linia ma JEDNA sztuke w robocie - surowce kupione na start, praca dochodzi codziennie, gotowa idzie na targ.
                // Rece rzemieslnikow miasta wedle dobrobytu (WorkshopProsperityPerHand), warsztaty notabli - WorkshopWorkers.
                var s = Settings.Current;
                int day = (int)CampaignTime.Now.ToDays;
                if (_dayStamp != day) { Flush(); _dayStamp = day; }
                if (_kLots.Count > 0 || _kPending != null) KomisSettle(town, day);   // 429 (A5): raz na dobe na miasto - zaplata za sztuki z komisu, ktore zeszly z polki (wlasny try)
                FastSync();   // E8/O2 (266): tryb kluczy _wip / _rank wedlug WorkshopLawFast - przed pierwszym odczytem obu slownikow w tym cyklu
                string line = LineKey(production);
                float floor;
                float share = LineShare(__instance, workshop, production, town, day, out floor);
                var key = new KeyValuePair<Workshop, string>(workshop, line);
                Wip w;
                if (!_wip.TryGetValue(key, out w)) { w = new Wip { Day = day, Labor = share }; _wip[key] = w; }
                int addDays = Math.Max(0, day - w.Day);
                w.Labor += share * addDays;
                w.Day = day;
                float planDays = PlanDays;   // 174.1: bank roboty i plan (E) z jednego klucza WorkshopPlanDays (domyslnie 60 - jak dotad)
                float bankCap = share * planDays + (w.Item != null ? w.Days : 0f);
                // n22f-naprawy2: pelny bank roboty w ukrytym warsztacie = rece tej linii dzis bez roboty (robota przepada) - naprawy biora je najpierw (GuildMend)
                if (addDays > 0 && share > 0f && w.Labor > bankCap + 0.001f && workshop.WorkshopType.IsHidden && GuildMend.On) GuildMend.NoteStuck(town, GuildOf(production), share);
                w.Labor = Math.Min(w.Labor, bankCap);   // reka bez roboty nie odklada wiecej niz plan (2 miesiace)

                float[] owed;
                if (!_owed.TryGetValue(workshop, out owed)) { owed = new float[4]; _owed[workshop] = owed; }
                var shelf = town.Owner.ItemRoster;
                bool any = false;
                float minProfit = 1f + Math.Max(0f, s.WorkshopMinProfitPercent) / 100f;
                bool planOn = FollowMaterial;
                int guardMax = PiecesPerCycleMax;   // 174.3: dotad stala 8 - przy rekach x2 szybkie linie duzych miast staly na liczniku
                for (int guard = 0; guard < guardMax; guard++)
                {
                    if (w.Item == null)
                    {
                        // nowa sztuka: pierwsza z rankingu linii, na ktora sa surowce i pieniadze (174.1: ranking wedlug braku koszyka, potem zysku
                        // na roboczodzien - WorkshopChooseByShortage); bramka zysku, surowiec i kapital - jak dotad, po prawdziwej cenie polki
                        int reason = 0; bool started = false, planRej = false, held = false;   // 174b.3: held - ktoras sztuke zatrzymala oferta strzelarzy
                        int miss = 0; int[] shelfHave = null;      // licznik "brak surowca" wedlug surowca (tylko log)
                        float planCap = w.Labor + Math.Max(share, floor) * planDays;
                        var cands = Candidates(__instance, workshop, production, town, day);
                        for (int ci = 0; ci < cands.Count && !started; ci++)
                        {
                            var c = cands[ci];
                            Start st;
                            int r = TryStart(c, shelf, owed, workshop, town, minProfit, out st, ref miss, ref shelfHave);
                            if (r == 5) { held = true; continue; }
                            if (r != 0) { reason = Math.Max(reason, r); continue; }
                            // (E) 174.1: nie zaczynaj sztuki, ktorej nie skonczysz w planie - podloga: rowny podzial rak cechu (linia ze sztuka w robocie ja ma)
                            if (planOn && c.Days > planCap) { _rejPlan++; planRej = true; continue; }
                            // (C) 174.1: w koszyku ZBROI z brakiem (tier <= WorkshopMunitionMaxTier) czesc rozpoczetych sztuk to najszybsza w robocie ("na amunicje");
                            // recenzja 174: tylko zbroja (specyfikacja 3.2 C i pytanie 3 Jeffa) - bron, tarcze, luki i kusze bez zmian
                            bool mun = false;
                            if (MunitionOn && c.Short > 0f && c.Basket % 10 <= MunitionMaxTier && ArmourKind(c.Item))
                            {
                                w.MunAcc += MunitionShare;
                                if (w.MunAcc >= 1f)
                                {
                                    w.MunAcc -= 1f;
                                    Cand qc; Start qs;
                                    if (Quickest(cands, c, shelf, owed, workshop, town, minProfit, planOn, planCap, out qc, out qs)) { c = qc; st = qs; }
                                    mun = true;
                                }
                            }
                            DoStart(c, st, shelf, owed, workshop, town, w, mun);
                            started = true;
                        }
                        if (!started)
                        {
                            if (reason == 1 && !held) _skipLoss++;
                            else if (reason == 2) { _skipMat++; for (int m = 0; m < 4; m++) if ((miss & (1 << m)) != 0) _skipMatBy[m]++; MaterialOrders.NoteMissMask(town, miss); }   // 174.2: sygnal zamowienia surowca
                            else if (reason == 4) { _skipGold++; EcoAudit427.WsStart(); }   // 427 A1: powod - kapital warsztatu ponizej kosztu surowca (sam licznik)
                            // 174b.3: ruda zostala strzelarzom - osobny licznik (nie "brak surowca"); sygnal zamowienia rudy idzie (miastu naprawde brakuje rudy dla obu cechow),
                            // ale bez licznika miast z "brakiem rudy" w linii nazw (krytyka 7)
                            else if (held) { _skipFletch++; TownFletchers.NoteHeld(town); MaterialOrders.NoteMissMask(town, 1, false); }
                            else if (planRej) _skipPlan++;
                            break;
                        }
                    }
                    if (w.Labor < w.Days) { _skipLabor++; break; }      // sztuka w robocie
                    int wagesI = MBRandom.RoundRandomized(w.Days * DayWage(w.Item, town));
                    int rev = MBRandom.RoundRandomized(Revenue(town, w.Item));
                    // E5/A1 (poprawka po recenzji): miasto kupuje wyrob tylko z nadwyzki ponad zapas kupcow (TownPurse.BuyFloor; wylaczone A1 / TownPaysFromSurplus - 0, cala kasa jak dotad);
                    // gotowa sztuka czeka u warsztatu (w.Item zostaje), place nie ida - towar zostaje u sprzedajacego, jak w pozostalych sciezkach
                    // 427 A1: ten sam warunek rozpisany na dwa powody (kasa miasta / kapital na place) - do licznika pomiaru; wynik warunku bez zmiany
                    bool townShort427 = town.Gold - TownPurse.BuyFloor(town, 0) < rev, wageShort427 = workshop.Capital < wagesI;
                    // 429 (A5, ArmsConsign): sztuka, ktorej miasto nie moze dzis kupic, idzie na polke w komis - zloto nie rusza, zaplata i place przy sprzedazy (KomisSettle);
                    // ponad limit komisu miasta / koszyka, u gracza i przy wylaczonym kluczu - czeka jak dotad
                    bool komis429 = (townShort427 || wageShort427) && KomisAccept(workshop, town, w.Item);
                    if ((townShort427 || wageShort427) && !komis429) { _skipGold++; EcoAudit427.WsReady(town, townShort427, wageShort427, rev, wagesI); break; }   // gotowa czeka na kupca / na place
                    ItemModifier mod = null;
                    try { var g = w.Item.ItemComponent != null ? w.Item.ItemComponent.ItemModifierGroup : null; if (g != null) mod = g.GetRandomItemModifierProductionScoreBased(); } catch { }
                    mod = QualityScarcity.Roll(w.Item, mod, QualityScarcity.SrcWorkshop);   // m96-jakosc: legendarna i mistrzowska rzadko i w limicie rodzaju przedmiotu (klucz Quality Scarcity)
                    if (!komis429)
                    {
                    workshop.ChangeGold(-wagesI);
                    int folk = TownFolk.Earn(workshop.Settlement, wagesI, TownFolk.KCraftPaid);   // E5/B1 (R11, KL L7): place cyklu do kiesy ludu W70/R30 (arytmetyka - nie rzuca)
                    town.ChangeGold(wagesI - folk);             // place wydane w miescie (E5/B1: wprost do ludu)
                    town.ChangeGold(-rev);
                    workshop.ChangeGold(rev);
                    MoneyLedger.Note(MoneyLedger.NShop, workshop.Settlement, wagesI - folk);   // ksiega przeplywow osad (tylko liczniki) - czesc w kasie
                    MoneyLedger.Note(MoneyLedger.NShop, workshop.Settlement, -rev);
                    try { TownFolk.Note(workshop.Settlement, wagesI, TownFolk.KCraftPaid); } catch { }   // E5/0 (195): place cyklu juz wyplacone - kontrola plac 35% (tylko licznik)
                    }
                    else KomisAdd(workshop, town, w.Item, rev, wagesI, day, townShort427, wageShort427);   // 429: zapis komisu - sztuka idzie na polke nizej ta sama droga, bez zlota
                    shelf.AddToCounts(new EquipmentElement(w.Item, mod, null, false), 1);
                    CampaignEventDispatcher.Instance.OnItemProduced(w.Item, workshop.Settlement, 1);
                    // 305b (PlayerArmsAsFirm): sztuka warsztatu gracza oddana miastu daje Handel jak w cyklu gry (TickOneProductionCycleForPlayerWorkshop -> OnProductionProducedToWarehouse)
                    if (_plFirmCall) { try { TaleWorlds.CampaignSystem.CharacterDevelopment.SkillLevelingManager.OnProductionProducedToWarehouse(new EquipmentElement(w.Item, mod, null, false)); } catch (Exception e) { PlayerStumble(e); } }
                    Measure174b.NoteArrival(workshop.Settlement, w.Item, 1, Measure174b.ArrWorkshop);   // 174b.0 M1: nowa sztuka na polce (tylko licznik)
                    any = true;
                    int cost = w.MatCost + (komis429 ? 0 : wagesI);   // 429: w komisie place i utarg dopiero przy sprzedazy (linia "Komis broni (429)")
                    _made++; _dayRevenue += komis429 ? 0 : rev; _dayCost += cost; Note(w.Item, komis429 ? 0 : rev, cost);
                    int k; _madeByType.TryGetValue(w.Item.ItemType, out k); _madeByType[w.Item.ItemType] = k + 1;
                    NoteFinished(town, w.Item, w.Days, production);   // 174.1: licznik koszyka w robocie, zrobione t5-6, zuzyte rece cechu, q t1-t3
                    w.Labor -= w.Days;
                    w.Item = null; w.Days = 0f; w.MatCost = 0;
                    if (komis429) break;   // 429: najwyzej jedna sztuka w komis na cykl linii - odlozona robota (bank do 60 dni) nie zalewa polki w jedna dobe
                }
                __result = any;
                return false;
            }
            catch (Exception e) { Log.Error("WorkshopLaw.Cycle", e); return true; }
            finally { MemoReset(); DayProfile.Caller = pc; DayProfile.Cycle(_planBuiltNow, Cost174.EndDt(Cost174.SCycle, tc)); _planBuiltNow = false; }
        }

        // ------------------------------------------------------------ 174b.5 F4: pamiec cen surowca i stanu polki w jednym cyklu
        // Klucz waznosci: ta sama polka (referencja), VersionNo i Count - DoStart zmienia polke, wiec wszystko liczy sie od nowa. Cena surowca zalezy od
        // przedmiotu, nie tylko od m (krytyka 11b: m = 3 to len albo welna) - miejsce w pamieci wedlug przedmiotu (ruda, drewno, skora, len, welna).
        private static ItemRoster _mShelf;
        private static int _mVer = -1, _mCnt = -1;
        private static readonly float[] _mPrice = new float[5];
        private static readonly int[] _mPriceM = new int[5], _mAvail = new int[5];
        private static readonly bool[] _mHasPrice = new bool[5], _mHasAvail = new bool[5];

        private static void MemoReset() { _mShelf = null; _mVer = -1; _mCnt = -1; }

        private static int MemoSlot(ItemObject it)
        {
            if (it == null) return -1;
            if (it == _ore) return 0;
            if (it == _wood) return 1;
            if (it == _leather) return 2;
            if (it == _linen) return 3;
            if (it == _wool) return 4;
            return -1;
        }

        private static void MemoCheck(ItemRoster shelf)
        {
            int v = shelf.VersionNo, c = shelf.Count;
            if (ReferenceEquals(shelf, _mShelf) && v == _mVer && c == _mCnt) return;
            _mShelf = shelf; _mVer = v; _mCnt = c;
            Array.Clear(_mHasPrice, 0, 5); Array.Clear(_mHasAvail, 0, 5);
        }

        private static int AvailableMemo(ItemRoster shelf, ItemObject it)
        {
            int k = MemoSlot(it);
            if (k < 0 || shelf == null) return Available(shelf, it);
            MemoCheck(shelf);
            if (!_mHasAvail[k]) { _mAvail[k] = Available(shelf, it); _mHasAvail[k] = true; }
            return _mAvail[k];
        }

        private static float MatPriceMemo(Town town, ItemRoster shelf, ItemObject it, int m)
        {
            int k = MemoSlot(it);
            if (k < 0 || shelf == null) return MatPrice(town, it, m);
            MemoCheck(shelf);
            if (!_mHasPrice[k] || _mPriceM[k] != m) { _mPrice[k] = MatPrice(town, it, m); _mPriceM[k] = m; _mHasPrice[k] = true; }
            return _mPrice[k];
        }

        // ------------------------------------------------------------ 174.1: start sztuki (wydzielone z petli bez zmiany warunkow)
        private struct Start { public int[] Take; public ItemObject[] Mats; public int Mc; }

        /// <summary>Warunki startu sztuki jak dotad: surowiec na polce (welna za len), zysk >= WorkshopMinProfitPercent po prawdziwej cenie, kapital na surowiec.
        /// 0 = mozna; 1 bez zysku, 2 brak surowca (miss - ktore), 4 brak zlota.</summary>
        private static int TryStart(Cand c, ItemRoster shelf, float[] owed, Workshop workshop, Town town, float minProfit, out Start st, ref int miss, ref int[] shelfHave)
        {
            long tc = Cost174.Begin(Cost174.STryStart);   // 174b.5 F6 (probka 1/16, tylko log)
            try { return TryStartCore(c, shelf, owed, workshop, town, minProfit, out st, ref miss, ref shelfHave); }
            finally { Cost174.End(Cost174.STryStart, tc); }
        }

        private static int TryStartCore(Cand c, ItemRoster shelf, float[] owed, Workshop workshop, Town town, float minProfit, out Start st, ref int miss, ref int[] shelfHave)
        {
            st = new Start { Take = new int[4], Mats = new[] { _ore, _wood, _leather, _linen } };
            var need = c.Need;
            for (int m = 0; m < 4; m++)
            {
                float want = owed[m] + need[m];
                st.Take[m] = (int)Math.Floor(want);
                if (st.Take[m] <= 0) continue;
                var mi = st.Mats[m];
                int have = AvailableMemo(shelf, mi);   // 174b.5 F4: z pamieci cyklu (ta sama wersja polki)
                if (m == 3 && have < st.Take[m] && _wool != null) { mi = _wool; have = AvailableMemo(shelf, mi); st.Mats[m] = mi; }   // welna za len
                if (mi == null || have < st.Take[m])
                {
                    try { if (shelfHave == null) shelfHave = ShelfHave(shelf); miss |= MissMask(shelfHave, owed, need); } catch { }
                    return 2;
                }
            }
            // koszt surowcow od zuzycia (ulamki tez), po cenie historycznej / targowej
            float matCost = 0f;
            for (int m = 0; m < 4; m++) if (need[m] > 0f) matCost += need[m] * MatPriceMemo(town, shelf, st.Mats[m], m);   // 174b.5 F4: 0 x skonczona cena = 0 - tylko potrzebne surowce
            matCost += NobleArms626.MetalCost(c.Item);   // 626b: kruszec oprawy (zloto, srebro) kupiony w miescie razem z surowcami - ta sama kwota co w wartosci
            float revenue = Revenue(town, c.Item);
            if (revenue < (matCost + c.Days * DayWage(c.Item, town)) * minProfit) return 1;
            st.Mc = MBRandom.RoundRandomized(matCost);
            if (workshop.Capital < st.Mc) return 4;
            // 174b.3 (FletchersBidForOre): ruda dla tego, kto wiecej na niej zarobi. Wczorajsza oferta strzelarzy miasta (pracuja w postfiksie DailyTickTown,
            // PO warsztatach - "oferta z dzis" nie istnieje w chwili pracy warsztatu) = zysk strzelarzy na ladunek rudy i ile ladunkow ich dzisiejsze rece zuzyja.
            // Gdy po starcie tej sztuki na polce zostaloby mniej rudy niz te ladunki, a zysk tej sztuki na ladunek rudy jest mniejszy niz oferta - sztuka czeka
            // (kod 5, "czeka na strzelarzy"; nie wlicza sie do "brak surowca"). Bez stalego limitu ladunkow - sam rachunek zysku i rece strzelarzy.
            if (st.Take[0] > 0 && need[0] > 0f)
            {
                float offer; int loads;
                if (TownFletchers.OreOffer(town, out offer, out loads) && AvailableMemo(shelf, st.Mats[0]) - st.Take[0] < loads)
                {
                    float mine = (revenue - matCost - c.Days * DayWage(c.Item, town)) / need[0];
                    if (offer > mine) return 5;
                }
            }
            return 0;
        }

        private static void DoStart(Cand c, Start st, ItemRoster shelf, float[] owed, Workshop workshop, Town town, Wip w, bool munition)
        {
            for (int m = 0; m < 4; m++)
            {
                if (st.Take[m] > 0 && st.Mats[m] != null) { shelf.AddToCounts(st.Mats[m], -st.Take[m]); OreLedger.NoteWorkshop(st.Mats[m], st.Take[m]); MaterialOrders.NoteUse(town, st.Mats[m], st.Take[m]); }
                owed[m] = owed[m] + c.Need[m] - st.Take[m];
            }
            workshop.ChangeGold(-st.Mc);
            town.ChangeGold(st.Mc);                   // surowce kupione od miasta
            MoneyLedger.Note(MoneyLedger.NShop, workshop.Settlement, st.Mc);       // ksiega przeplywow osad (tylko licznik)
            try { TownFolk.Sale(workshop.Settlement, st.Mc, TownFolk.MixGoods); } catch { }   // E5/0 (195): surowce kupione od kupcow (tylko licznik)
            w.Item = c.Item; w.Days = c.Days; w.MatCost = st.Mc;
            _started++;
            WipBasketAdd(town, c.Basket, +1);
            if (munition) NoteMunition(c.Item);
        }

        /// <summary>(C) najszybsza w robocie sztuka koszyka c0 (remis - zysk na dzien), ktora mozna dzis zaczac i skonczyc w planie.</summary>
        private static bool Quickest(List<Cand> cands, Cand c0, ItemRoster shelf, float[] owed, Workshop workshop, Town town, float minProfit, bool planOn, float planCap, out Cand best, out Start bestSt)
        {
            best = null; bestSt = new Start();
            int miss = 0; int[] have = null;
            foreach (var c in cands)
            {
                if (c.Basket != c0.Basket || c == c0) continue;
                if (best != null && (c.Days > best.Days || (c.Days == best.Days && c.PerDay <= best.PerDay))) continue;
                if (c.Days > c0.Days || (c.Days == c0.Days && c.PerDay <= c0.PerDay)) continue;   // nie szybsza niz wybrana
                if (planOn && c.Days > planCap) continue;
                Start st;
                if (TryStart(c, shelf, owed, workshop, town, minProfit, out st, ref miss, ref have) != 0) continue;
                best = c; bestSt = st;
            }
            return best != null;
        }

        private static FieldInfo _itemsInCategory;
        private static readonly Dictionary<KeyValuePair<Workshop, string>, KeyValuePair<int, List<Cand>>> _rank = new Dictionary<KeyValuePair<Workshop, string>, KeyValuePair<int, List<Cand>>>(WorkshopLineKeys.Instance);   // E8/O2 (266): wlasne porownanie klucza - ta sama rownosc

        /// <summary>Pozycja rankingu dnia (174.1): przedmiot, koszyk (typ*10+tier), potrzeby i dni, przychod i koszt z tego samego przebiegu, popyt d i polka s
        /// koszyka w tym miescie (z SupplyDemand.Factor, ktory juz liczy przychod - bez nowych wywolan), brak koszyka i waga braku.</summary>
        private sealed class Cand
        {
            public ItemObject Item; public int Basket; public float[] Need; public float Days, Rev, Cost, MatCost, PerDay, D, Short, W; public int S;
        }

        /// <summary>Ranking dnia: wszystko z linii uzbrojenia warsztatu (kultura miasta albo neutralne, a gdy takich brak - wszystko). Dotad wedlug szacunku
        /// zysku na roboczodzien przy dzisiejszych cenach; 174.1 (WorkshopChooseByShortage, Jeff 04.10 "co brakuje i ma najlepsza marze"): najpierw koszyki
        /// wedlug braku - waga W = mnoznik polki bez sufitu / z sufitem (przy pustej polce i 60 zamowieniach ok. 2.1; sufit x4 nie odroznial "brak 60 zbroi"
        /// od "brak 15 pantofli") razy najlepszy zysk na dzien w koszyku - potem w koszyku zysk na dzien. Przedmioty cywilne bez zolnierza (ladys_shoe i podobne)
        /// poza liniami zbrojnymi. Filtr unikatow, legend i WorkshopForbiddenIds bez zmian.</summary>
        private static List<Cand> Candidates(WorkshopsCampaignBehavior beh, Workshop workshop, WorkshopType.Production production, Town town, int day)
        {
            KeyValuePair<int, List<Cand>> cached;
            // CECHY (Jeff 04.10: "zbrojmistrz, platnerz i lucznik to zupelnie inne role - lucznik nie zrobi miecza"):
            // ranking tylko z LINII, ktorej cykl wlasnie biegnie - wczesniej ukryty "artisans" (97 miast, linie na wszystko)
            // wybieral najoplacalniejsza sztuke ze wszystkich linii i robil same luki
            string line = LineKey(production);
            var key = new KeyValuePair<Workshop, string>(workshop, line);
            if (_rank.TryGetValue(key, out cached) && cached.Key == day) return cached.Value;
            var list = new List<Cand>();
            try
            {
                if (_itemsInCategory == null) _itemsInCategory = AccessTools.Field(typeof(WorkshopsCampaignBehavior), "_itemsInCategory");
                var dict = _itemsInCategory != null ? _itemsInCategory.GetValue(beh) as Dictionary<ItemCategory, List<ItemObject>> : null;
                var pool = new List<ItemObject>(); var foreign = new List<ItemObject>();
                var seen = new HashSet<ItemObject>();
                bool byShort = ChooseByShortage;
                bool fast = FastOn;   // E8/O2 (266): pamiec zakazanych i mnoznik polki raz na koszyk (WorkshopLawFast.cs); off = jak dotad
                // E6/M1 (207): kowale krainy kuja wedlug lancucha (wlasne -> pokrewne -> region -> wspolne -> nic), bez wzorow rodowych innych krain,
                // bez unikatow; pusta linia NIE bierze juz calej obcej puli (rece przechodza do innej linii cechu). Wylaczone - jak dotad.
                bool m1 = CraftRealm.Active;
                string realm = m1 ? CraftRealm.RealmOfTown(town) : null;
                if (dict != null)
                    foreach (var p in new[] { production })
                    {
                        if (!AllOutputsArms(p)) continue;
                        foreach (var o in p.Outputs)
                        {
                            List<ItemObject> items;
                            if (o.Item1 == null || !dict.TryGetValue(o.Item1, out items)) continue;
                            foreach (var it in items)
                            {
                                if (it == null || !seen.Add(it) || ArmsPricing.IsUnique(it) || LegendaryLaw.IsLegend(it) || (fast ? ForbiddenFast(it) : Forbidden(it))) continue;   // Jeff 04.10: zadnych unikatow rodow, klingi valyrianskiej ani legend z warsztatu
                                if (byShort && CivilianOnly(it)) { _civSkipped++; continue; }   // 174.1: stroj mieszczan (ladys_shoe) - nie wyrob linii zbrojnej
                                bool local = m1 ? CraftRealm.Allowed(realm, it) : (it.Culture == null || it.Culture.StringId == "neutral_culture" || it.Culture == town.Culture);
                                (local ? pool : foreign).Add(it);
                            }
                        }
                    }
                if (m1) CraftRealm.NoteLine(pool.Count == 0 && foreign.Count > 0);   // E6/M1: linia-doba bez wzoru krainy (licznik "cykle utracone przez M1")
                else if (pool.Count == 0) pool = foreign;
                // najwyzej WorkshopCandidates sztuk do rankingu (losowa probka, zeby dzien nie stal)
                int max = Math.Max(5, Settings.Current.WorkshopCandidates);
                while (pool.Count > max) pool.RemoveAt(MBRandom.RandomInt(pool.Count));
                var s = Settings.Current;
                Resolve();
                float pOre = MatPrice(town, _ore, 0), pWood = MatPrice(town, _wood, 1), pLea = MatPrice(town, _leather, 2), pLin = MatPrice(town, _linen, 3);
                float elast = MBMath.ClampFloat(s.SupplyDemandElasticity, 0.05f, 2f), lo = MBMath.ClampFloat(s.SupplyDemandMinFactor, 0.01f, 1f), hi = Math.Max(1f, s.SupplyDemandMaxFactor);
                if (fast) _basketF.Clear();   // E8/O2 (266): mnoznik polki raz na koszyk TEGO przebiegu (inne miasto albo inna chwila = od nowa)
                foreach (var it in pool)
                {
                    float days;
                    var need = Needs(it, out days);
                    if (need == null) continue;
                    float mat = need[0] * pOre + need[1] * pWood + need[2] * pLea + need[3] * pLin + NobleArms626.MetalCost(it);   // 626b: kruszec oprawy
                    float cost = mat + days * DayWage(it, town);
                    float d; int sh;
                    float revenue = fast ? RevenueFast(town, it, out d, out sh) : Revenue(town, it, out d, out sh);
                    float perDay = (revenue - cost) / Math.Max(0.1f, days);
                    if (perDay <= 0f) continue;
                    var c = new Cand { Item = it, Basket = (int)it.ItemType * 10 + TierOf(it), Need = need, Days = days, Rev = revenue, Cost = cost, MatCost = mat, PerDay = perDay, D = d, S = sh, W = 1f };
                    // brak koszyka w miescie: popyt - polka - sztuki w robocie; waga braku = mnoznik bez sufitu / z sufitem (>= 1) liczony z sztukami w robocie
                    int wipB = WipBasket(town, c.Basket);
                    c.Short = Math.Max(0f, d - sh - wipB);
                    if (c.Short > 0f)
                    {
                        float fn = (float)Math.Pow((d + 1f) / (sh + wipB + 1f), elast);
                        float fc = MBMath.ClampFloat(fn, lo, hi);
                        c.W = fc > 0f ? Math.Max(1f, fn / fc) : 1f;
                    }
                    NoteBasketDay(town, c);
                    list.Add(c);
                }
                if (list.Count == 0) NoteEmpty(workshop, line, town, pool, pOre, pWood, pLea, pLin);
                if (byShort)
                {
                    // koszyki wedlug W x najlepszy zysk na dzien w koszyku (malejaco), w koszyku - zysk na dzien
                    var bestPd = new Dictionary<int, float>();
                    foreach (var c in list) { float b; if (!bestPd.TryGetValue(c.Basket, out b) || c.PerDay > b) bestPd[c.Basket] = c.PerDay; }
                    list.Sort((x, y) =>
                    {
                        float kx = x.W * bestPd[x.Basket], ky = y.W * bestPd[y.Basket];
                        int r = ky.CompareTo(kx);
                        if (r != 0) return r;
                        r = x.Basket.CompareTo(y.Basket);
                        return r != 0 ? r : y.PerDay.CompareTo(x.PerDay);
                    });
                }
                else list.Sort((x, y) => y.PerDay.CompareTo(x.PerDay));
            }
            catch (Exception e) { Log.Error("WorkshopLaw.Candidates", e); }
            _rank[key] = new KeyValuePair<int, List<Cand>>(day, list);
            return list;
        }

        private static int TierOf(ItemObject it) { try { return Math.Max(1, Math.Min(6, (int)it.Tier + 1)); } catch { return 1; } }

        /// <summary>Zbroja ludzi (helm, korpus, nogi, rece, plaszcz) - zakres (C) "na amunicje"; bez uprzezy koni.</summary>
        private static bool ArmourKind(ItemObject it)
        {
            if (it == null) return false;
            var t = it.ItemType;
            return t == ItemObject.ItemTypeEnum.HeadArmor || t == ItemObject.ItemTypeEnum.BodyArmor || t == ItemObject.ItemTypeEnum.LegArmor
                || t == ItemObject.ItemTypeEnum.HandArmor || t == ItemObject.ItemTypeEnum.Cape || t == ItemObject.ItemTypeEnum.ChestArmor;
        }

        // ------------------------------------------------------------ 174.1: przedmioty cywilne bez zolnierza
        // Civilian="true" i nieobecne w zadnym wzorcu oddzialu - lista raz na sesje. ladys_shoe (t1, SandBoxCore) nie wystepuje w zadnym wzorcu oddzialu ROT:
        // krawcy szyli 110-150 par dziennie jako "buty wojska" (A171). Poza liniami zbrojnymi i poza ColdStart.
        // Recenzja 174: WZORZEC ODDZIALU = postac nie-bohater o zawodzie zolnierskim (Soldier, Mercenary, Bandit, Gangster, CaravanGuard, Guard, PrisonGuard,
        // BannerBearer) albo osiagalna z drzew kultur (BasicTroop, EliteBasicTroop i ich UpgradeTargets - oddzialy innych modow bez zawodu). Dotad brane byly
        // wszystkie postaci nie-bohaterow: mieszczanki, wiesniaczki i dzieci maja ladys_shoe w bojowym EquipmentRoster (ROT notablesROT.xml townswoman_qartheen,
        // SandBoxCore village_woman_empire), wiec filtr nie odcinal glownego celu.
        private static HashSet<ItemObject> _soldierItems;
        internal static bool CivilianOnly(ItemObject it)
        {
            if (it == null || !it.IsCivilian) return false;
            if (_soldierItems == null)
            {
                var set = new HashSet<ItemObject>();
                try
                {
                    var troops = new HashSet<CharacterObject>();
                    foreach (var ch in CharacterObject.All) if (ch != null && !ch.IsHero && SoldierTrade(ch.Occupation)) troops.Add(ch);
                    var stack = new Stack<CharacterObject>();
                    foreach (var cu in MBObjectManager.Instance.GetObjectTypeList<CultureObject>())
                    {
                        if (cu == null) continue;
                        if (cu.BasicTroop != null) stack.Push(cu.BasicTroop);
                        if (cu.EliteBasicTroop != null) stack.Push(cu.EliteBasicTroop);
                    }
                    var seen = new HashSet<CharacterObject>();
                    while (stack.Count > 0)
                    {
                        var ch = stack.Pop();
                        if (ch == null || ch.IsHero || !seen.Add(ch)) continue;
                        troops.Add(ch);
                        if (ch.UpgradeTargets != null) foreach (var u in ch.UpgradeTargets) if (u != null) stack.Push(u);
                    }
                    foreach (var ch in troops)
                        foreach (var eq in ch.BattleEquipments)
                        {
                            if (eq == null) continue;
                            for (int sl = 0; sl < 12; sl++) { var x = eq[(EquipmentIndex)sl].Item; if (x != null) set.Add(x); }
                        }
                }
                catch (Exception e) { Log.Error("WorkshopLaw.CivilianOnly", e); }
                if (set.Count == 0) return false;   // postaci jeszcze nie wczytane - nie zgadujemy
                _soldierItems = set;
            }
            return !_soldierItems.Contains(it);
        }

        private static bool SoldierTrade(Occupation o)
        {
            return o == Occupation.Soldier || o == Occupation.Mercenary || o == Occupation.Bandit || o == Occupation.Gangster || o == Occupation.CaravanGuard
                || o == Occupation.Guard || o == Occupation.PrisonGuard || o == Occupation.BannerBearer;
        }

        private static string LineKeyOld(WorkshopType.Production p)   // E8/O2 (266): stara droga; LineKey (z pamiecia na liste wyjsc linii) w WorkshopLawFast.cs
        {
            var parts = new List<string>();
            try { foreach (var o in p.Outputs) if (o.Item1 != null) parts.Add(o.Item1.StringId); } catch { }
            return string.Join("+", parts.ToArray());
        }

        // ------------------------------------------------------------ cechy (wpis 48)
        private sealed class Wip { public ItemObject Item; public float Days, Labor, MunAcc; public int MatCost, Day; }   // MunAcc: 174.1 (C) licznik sztuk "na amunicje" linii
        private static readonly Dictionary<KeyValuePair<Workshop, string>, Wip> _wip = new Dictionary<KeyValuePair<Workshop, string>, Wip>(WorkshopLineKeys.Instance);   // E8/O2 (266): wlasne porownanie klucza - ta sama rownosc i kolejnosc wpisow (zapis bez zmian)
        // 174.1: plan rak warsztatu na dobe - udzial i podloga kazdej linii (LineShare)
        private sealed class LinePlan { public string Key, Guild; public bool Wip, Active; public float Short, Share, Floor, Labor; public List<Cand> Rank; }
        private static readonly Dictionary<Workshop, KeyValuePair<int, Dictionary<string, LinePlan>>> _plans = new Dictionary<Workshop, KeyValuePair<int, Dictionary<string, LinePlan>>>();
        private static int _started;

        /// <summary>Cech linii wedle kategorii wyrobu.</summary>
        internal static string GuildOf(WorkshopType.Production p)
        {
            try
            {
                foreach (var o in p.Outputs)
                {
                    string id = o.Item1 != null ? o.Item1.StringId : "";
                    if (id == "garment") return "krawiec";
                    if (id.EndsWith("_armor")) return "platnerz";
                    if (id.StartsWith("melee_weapons")) return "miecznik";
                    if (id == "arrows" || id.StartsWith("ranged_weapons")) return "lucznik";
                    if (id.StartsWith("shield")) return "tarczownik";
                    if (id.StartsWith("horse_equipment")) return "siodlarz";
                    return id;
                }
            }
            catch { }
            return "?";
        }

        // wpis 58: test 15:31 - warsztaty robily 80-106 lukow ravens_teeth_longbow, weirwood_bow i giant_bow dziennie
        // (Value 90-200 tys., nie sa NotMerchandise) - przedmioty magiczne i lore nie wychodza z warsztatu miasta
        private static string[] _forbid; private static string _forbidSrc;
        internal static bool Forbidden(ItemObject it)
        {
            var src = Settings.Current.WorkshopForbiddenIds ?? "";
            if (_forbid == null || _forbidSrc != src)
            {
                _forbidSrc = src;
                var l = new List<string>();
                foreach (var p in src.Split(',')) { var t = p.Trim().ToLowerInvariant(); if (t.Length > 0) l.Add(t); }
                _forbid = l.ToArray();
            }
            string id = (it.StringId ?? "").ToLowerInvariant();
            foreach (var f in _forbid) if (id.Contains(f)) return true;
            return false;
        }

        // wpis 59: test 15:31 - cena, jaka miasto placilo warsztatowi (sprzedaz, klient bez partii), wychodzila 4-8% wartosci
        // (miecz 34 -> 2, plyta konska 7861 -> 441; trzymala ja tylko podloga zlomu 5%) - zaden warsztat poza lukami nic nie robil.
        // Vanilla daje sprzedajacemu 60-80%; cos w lancuchu modeli cen (AIInfluence - kod zaciemniony) tnie dalej. Rzemieslnik
        // sprzedawal na targu sam: dostaje cene, jaka placi kupujacy (cena kupna z targu), minus marze kupca (WorkshopSellShare).
        // wpis 68 (Jeff 04.10: "droga 2" - ulamki pensa w rachunkach): gra zna tylko pensy calkowite - drobiazg za 3 d nie
        // tanial ponizej 1 d, a cene lancucha modeli psuly cudze mody. Decyzja warsztatu liczona W ULAMKACH: wartosc x mnoznik
        // NASZEGO prawa podazy i popytu (polka, popyt, zamowienia, oczekiwania wojenne) x udzial rzemieslnika; zaplata
        // miedzy warsztatem a miastem zaokraglana losowo (srednio co do grosza).
        private static float Revenue(Town town, ItemObject it)
        {
            float d; int sh;
            return Revenue(town, it, out d, out sh);
        }

        /// <summary>174.1: ten sam przychod, a z tego samego wywolania SupplyDemand.Factor popyt d i polka s koszyka (bez prawa podazy: 0 / 0).</summary>
        private static float Revenue(Town town, ItemObject it, out float d, out int sh)
        {
            d = 0f; sh = 0;
            if (town == null || it == null) return 0f;
            float f = 1f;
            try { if (SupplyDemand.Active) f = SupplyDemand.Factor(town.Settlement, it, false, out d, out sh); } catch { }
            float arms = 1f;   // wpis 88 (audyt pkt 9): drozejaca skora/ruda podnosi cene w sklepie - i zarobek warsztatu
            try { arms = ArmsPricing.Multiplier(town.Settlement, it); } catch { }
            return RevenueOf(it, f, arms);
        }

        /// <summary>Paczka 172: wzor przychodu rzemieslnika (wartosc x mnoznik podazy i popytu koszyka x mnoznik wyceny x udzial rzemieslnika) -
        /// jeden dla warsztatow zbrojnych i strzelarzy miasta (TownFletchers liczy Factor raz na koszyk).</summary>
        internal static float RevenueOf(ItemObject it, float factor, float arms)
        {
            if (it == null) return 0f;
            return Math.Max(0.01f, it.Value * factor * arms * MBMath.ClampFloat(Settings.Current.WorkshopSellShare, 0.05f, 1f));
        }

        internal static float GuildWeight(string g)
        {
            var s = Settings.Current;
            switch (g)
            {
                case "krawiec": return Math.Max(0f, s.GuildShareTailor);
                case "platnerz": return Math.Max(0f, s.GuildShareArmourer);
                case "miecznik": return Math.Max(0f, s.GuildShareWeaponsmith);
                case "siodlarz": return Math.Max(0f, s.GuildShareSaddler);
                case "lucznik": return Math.Max(0f, s.GuildShareBowyer);
                case "tarczownik": return Math.Max(0f, s.GuildShareShieldwright);
                default: return 0.05f;
            }
        }

        /// <summary>Roboczodni dziennie warsztatu: rzemieslnicy miasta wedle dobrobytu, warsztat notabla stale.</summary>
        // ile ukrytych warsztatow rzemieslnikow ma miasto (zwykle 1) - zeby odjac naprawy raz, nie w kazdym
        private static int ActiveSmithWorkshops(Town town)
        {
            int n = 0;
            try { foreach (var w in town.Workshops) if (w != null && w.WorkshopType != null && w.WorkshopType.IsHidden) n++; } catch { }
            return Math.Max(1, n);
        }

        /// <summary>Dawny wzor rak rzemieslnikow miasta: dobrobyt / WorkshopProsperityPerHand w granicach WorkshopArtisansMin..Max. 174.3: ColdStart i cel
        /// zapasu karawan licza dalej nim (ColdStartLegacyHands, CaravanBulkLegacyHands); TownHands nigdy nie daje mniej.</summary>
        internal static float LegacyTownHands(Town town)
        {
            var s = Settings.Current;
            float per = Math.Max(50f, s.WorkshopProsperityPerHand);
            return MBMath.ClampFloat(town.Prosperity / per, Math.Max(0.1f, s.WorkshopArtisansMin), Math.Max(s.WorkshopArtisansMin, s.WorkshopArtisansMax));
        }

        /// <summary>
        /// Rece rzemieslnikow broni, zbroi i amunicji miasta (roboczodni dziennie). 174.3 (WorkshopHandsByPeople): od ludnosci RYNKU miasta z tabeli
        /// krain (miasto + wsie, ktore w nim handluja - TradeBound gry; PopulationLaw.TablePeopleOf - od E4/4 przy TownPeopleFrozen ludzie ksiegi PeopleOf, jedna
        /// definicja; wylaczone - suma swiata stala jak dotad) x poziom placy (TownWage.Index -
        /// bogate miasto ma wiecej mistrzow; osrodki eksportowe 3-5 na 1000 mieszczan wobec 1-3 w zwyklych):
        ///   rece = max(dawny wzor, min(WorkshopHandsMaxPerTown, WorkshopHandsPer1000People x ludzie rynku / 1000 x indeks placy)).
        /// Nikt nie schodzi ponizej dawnego wzoru z dobrobytu (max) - Zelazne Wyspy, Castle Black, Dragonstone zostaja przy dawnych. Od E4/4 (jedna definicja)
        /// ludnosc rynku to ludzie ksiegi: w starym zapisie (hearth napuchniety stala gry) pierwsza sesja zmienia sume i podzial rynkow wobec wzoru tabeli -
        /// rece wiekszosci miast rosna, miasta krain spustoszonych traca czesc rak wobec wczoraj (nie ponizej dawnego wzoru); szczegoly w PopulationLaw.TablePeopleOf.
        /// Historia [S z H]: 0.3-0.6 rzemieslnika broni, zbroi
        /// i amunicji na 1000 mieszkancow kraju; 0.10 (ze strzelarzami ok. 0.15) to krok 1 - polowa minimum, razem z kopalniami x1.5 i lasem wsi x1.6.
        /// </summary>
        internal static float TownHands(Town town)
        {
            float old = LegacyTownHands(town);
            var s = Settings.Current;
            if (s == null || !s.WorkshopHandsByPeople || town == null) return old;
            float byPeople = Math.Min(Math.Max(1f, s.WorkshopHandsMaxPerTown), Math.Max(0f, s.WorkshopHandsPer1000People) * MarketPeople(town) / 1000f * TownWage.Index(town));
            float h = Math.Max(old, byPeople);
            // N5-C (poprawka 5 po biegu rocznym): krok 2 rak rzemieslnikow broni - x WorkshopHandsStep dla kazdego miasta (takze na dawnym wzorze), sufit
            // WorkshopHandsMaxPerTown bez zmian (nigdy mniej niz bez kroku). Bieg roczny: rece zajete w 98%, brak zbroi korpusu t3-4 ok. 4 900 szt. przy 45 dziennie,
            // ruda indeks 0.52, drewno 0.16. Rzemioslo miasta (x2) i strzelarze (x0.6) licza od tych samych rak - sa zajeci w 17% i 12%, wiec bez skutku
            float step = HandsStep;
            if (step > 1f) h = Math.Max(h, Math.Min(h * step, Math.Max(1f, s.WorkshopHandsMaxPerTown)));
            return h;
        }

        /// <summary>N5-C: krok rak rzemieslnikow broni (1 = wylaczony; tylko przy WorkshopHandsByPeople).</summary>
        internal static float HandsStep { get { var s = Settings.Current; return s != null && s.WorkshopHandsByPeople ? MBMath.ClampFloat(s.WorkshopHandsStep, 1f, 3f) : 1f; } }

        internal static float Hands(Workshop workshop, Town town)
        {
            var s = Settings.Current;
            if (!workshop.WorkshopType.IsHidden) return Math.Max(0.1f, s.WorkshopWorkers) * PeopleMarket.WorkersScale(town);   // GL-2 (P2 d): 6 roboczodni x m_t (1 = klucz wylaczony)
            return TownHands(town);
        }

        // 174.3: ludzie rynku miasta z tabeli krain - pamiec dnia (jeden przebieg osad na dobe)
        private static readonly Dictionary<Town, float> _market = new Dictionary<Town, float>();
        private static int _marketDay = -1, _marketTries;
        private static float _marketOut;
        private static bool _marketErrLogged;
        internal static float MarketPeople(Town town)
        {
            if (town == null) return 0f;
            int day = (int)CampaignTime.Now.ToDays;
            // recenzja 174: pusta tabela (PopulationScale 0, wyjatek, ludnosc jeszcze nie gotowa) - najwyzej 3 przebiegi osad na dobe, nie przy kazdym TownHands
            if (day != _marketDay || (_market.Count == 0 && _marketTries < 3))
            {
                if (day != _marketDay) _marketTries = 0;
                _marketTries++;
                _market.Clear(); _marketOut = 0f; _marketDay = day;
                try
                {
                    foreach (var st in Settlement.All)
                    {
                        if (st == null) continue;
                        Town t = null;
                        if (st.IsTown) t = st.Town;
                        else if (st.IsVillage && st.Village != null) { var tb = st.Village.TradeBound; t = tb != null ? tb.Town : null; }
                        else continue;
                        float p = PopulationLaw.TablePeopleOf(st);
                        if (p <= 0f) continue;
                        if (t == null || !t.IsTown) { _marketOut += p; continue; }
                        float v; _market.TryGetValue(t, out v); _market[t] = v + p;
                    }
                }
                catch (Exception e) { _planStumbles++; if (!_marketErrLogged) { _marketErrLogged = true; Log.Error("WorkshopLaw.MarketPeople", e); } }
            }
            float r; return _market.TryGetValue(town, out r) ? r : 0f;
        }

        // 174.3: rece swiata - pierwszy pomiar sesji i dzisiejszy (linia "Warsztaty: dzien" - tabela stala, wiec zmiana tylko z dobrobytu i placy)
        private static float _handsStart = -1f;
        private static int _handsDay = -1; private static float _handsToday;
        private static float WorldHands()
        {
            int day = (int)CampaignTime.Now.ToDays;
            if (day == _handsDay) return _handsToday;
            float w = 0f;
            try { foreach (var t in Town.AllTowns) if (t != null && t.IsTown) w += TownHands(t); } catch { }
            _handsDay = day; _handsToday = w;
            if (_handsStart < 0f) _handsStart = w;
            return w;
        }

        /// <summary>174.3: linia startowa "Rece (174)" (OnSessionLaunched, po ColdStart).</summary>
        internal static void HandsStartLine()
        {
            try
            {
                var s = Settings.Current;
                var inv = CultureInfo.InvariantCulture;
                float world = 0f, legacy = 0f, west = 0f, essos = 0f; int onLegacy = 0, towns = 0;
                var list = new List<float>();
                var byKingdom = new Dictionary<string, float[]>();
                float people = 0f;
                foreach (var t in Town.AllTowns)
                {
                    if (t == null || !t.IsTown) continue;
                    float h = TownHands(t), o = LegacyTownHands(t);
                    world += h; legacy += o; towns++; list.Add(h);
                    if (h <= o + 1e-3f) onLegacy++;
                    people += MarketPeople(t);
                    string c = t.Settlement.Culture != null ? t.Settlement.Culture.StringId : "";
                    if (PopulationLaw.WesterosCultures.Contains(c)) west += h; else essos += h;
                    string k = t.Settlement.MapFaction != null ? t.Settlement.MapFaction.Name.ToString() : "-";
                    float[] a; if (!byKingdom.TryGetValue(k, out a)) { a = new float[2]; byKingdom[k] = a; }
                    a[0] += o; a[1] += h;
                }
                list.Sort();
                var kl = new List<KeyValuePair<string, float[]>>(byKingdom);
                kl.Sort((x, y) => y.Value[1].CompareTo(x.Value[1]));
                var kp = new List<string>();
                foreach (var kv in kl) kp.Add(kv.Key + " " + kv.Value[0].ToString("0", inv) + " -> " + kv.Value[1].ToString("0", inv));
                int oreT = 0, oreK = 0;
                try { CaravanBulk.SumsFor("iron", out oreT, out oreK); } catch { }
                float total = PopulationLaw.TableTotal();
                _handsStart = world; _handsDay = (int)CampaignTime.Now.ToDays; _handsToday = world;
                Log.Info("Rece (174): " + (s.WorkshopHandsByPeople ? "wzor ludnosc rynku (tabela krain) x poziom placy, nie mniej niz dawny wzor" : "WYLACZONE - dawny wzor (dobrobyt)")
                         + " - swiat " + world.ToString("0", inv) + " roboczodni (Westeros " + west.ToString("0", inv) + ", Essos " + essos.ToString("0", inv) + "; dawny wzor " + legacy.ToString("0", inv) + "); "
                         + s.WorkshopHandsPer1000People.ToString("0.###", inv) + " na 1000 ludzi rynku (ludnosc z tabeli " + (people / 1e6f).ToString("0.00", inv) + " mln w rynkach miast, poza rynkiem "
                         + (_marketOut / 1e6f).ToString("0.00", inv) + " mln, tabela razem " + (total / 1e6f).ToString("0.00", inv) + " mln); miasto min/mediana/max "
                         + (list.Count > 0 ? list[0].ToString("0", inv) + "/" + list[list.Count / 2].ToString("0", inv) + "/" + list[list.Count - 1].ToString("0", inv) : "-") + "; na dawnym wzorze " + onLegacy + " z " + towns + " miast"
                         + "; wedlug krolestw (dawne -> nowe) [" + string.Join(", ", kp.ToArray()) + "]; ColdStart " + (s.ColdStartLegacyHands ? "na dawnych rekach" : "NA NOWYCH rekach")
                         + ", cel karawan " + (s.CaravanBulkLegacyHands ? "na dawnych rekach" : "NA NOWYCH rekach") + "; suma celow rudy " + oreT + ", Keep " + oreK
                         + "; kopalnie x" + Math.Max(0f, s.MineOutputStep).ToString("0.##", inv) + ", las wsi x" + Math.Max(0f, s.WoodlotStep).ToString("0.##", inv)
                         + ", BK gnicie surowcow trwalych " + (s.BkRawNoRot ? (RawNoRot.Hooked ? "wylaczone (drewno, len, welna 0.2%)" : "BRAK latki") : "jak w BK (MCM)")
                         + "; krok rak (N5-C, Workshop Hands Step) x" + HandsStep.ToString("0.00", inv) + " - w liczbach tej linii"
                         + "; petla cyklu do " + PiecesPerCycleMax + " szt.");
            }
            catch (Exception e) { Log.Error("WorkshopLaw.HandsStartLine", e); }
        }

        private static int PiecesPerCycleMax { get { var s = Settings.Current; return s == null ? 8 : Math.Max(1, Math.Min(1000, s.WorkshopPiecesPerCycleMax)); } }

        // ------------------------------------------------------------ 174.1: RECE IDA DO SUROWCA, WYROB WEDLUG BRAKU (te same rece, zero nowego surowca)
        internal static bool FollowMaterial { get { var s = Settings.Current; return s != null && s.WorkshopHandsFollowMaterial; } }
        internal static bool FreedByShortage { get { var s = Settings.Current; return s != null && s.WorkshopFreedHandsByShortage; } }
        internal static bool ChooseByShortage { get { var s = Settings.Current; return s != null && s.WorkshopChooseByShortage; } }
        private static bool MunitionOn { get { var s = Settings.Current; return s != null && s.WorkshopMunitionGrade && s.WorkshopMunitionShare > 0f; } }
        private static int MunitionMaxTier { get { var s = Settings.Current; return s == null ? 3 : Math.Max(1, Math.Min(6, s.WorkshopMunitionMaxTier)); } }
        private static float MunitionShare { get { var s = Settings.Current; return s == null ? 0.5f : MBMath.ClampFloat(s.WorkshopMunitionShare, 0f, 1f); } }
        private static float PlanDays { get { var s = Settings.Current; return s == null ? 60f : MBMath.ClampFloat(s.WorkshopPlanDays, 14f, 120f); } }

        /// <summary>
        /// Czesc rak dla linii (roboczodni dziennie). floor = rowny podzial rak cechu miedzy jego czynne linie (podloga planu (E) i linii ze sztuka w robocie).
        /// Dotad: rece / czynne cechy (wagi Paryza 1292) / czynne linie po rowno, czynna = ma cos oplacalnego PO CENACH - kowal bez rudy dostawal swoja czesc
        /// i nic nie robil (624-980 cykli/d "brak rudy" = 25-35% rak swiata). 174.1:
        ///  (A) czynna = sztuka w robocie albo start mozliwy DZIS (surowiec na polce, zysk, kapital) i (E) skonczy w planie (WorkshopHandsFollowMaterial);
        ///      rece cechu bez czynnej linii ida do czynnych cechow wedlug braku ich koszykow (WorkshopFreedHandsByShortage; brak braku - wagi Paryza);
        ///  (D) w cechu: WorkshopLineShortageShare rak wedlug braku linii, reszta po rowno; linia ze sztuka w robocie ma podloge rownego podzialu
        ///      ("dokoncz zaczete"), pozostale skaluja sie tak, zeby suma = rece cechu (kontrola w logu).
        /// Wylaczone klucze = dzisiejszy podzial. Plan liczony raz na warsztat na dobe.
        /// </summary>
        private static bool _planBuiltNow;   // E8/0 (242): ustawiane w LineShare przy budowie planu doby, czytane i zerowane w CyclePrefix (tylko pomiar)

        private static float LineShare(WorkshopsCampaignBehavior beh, Workshop workshop, WorkshopType.Production production, Town town, int day, out float floor)
        {
            floor = 0f;
            KeyValuePair<int, Dictionary<string, LinePlan>> c;
            if (!_plans.TryGetValue(workshop, out c) || c.Key != day)
            {
                c = new KeyValuePair<int, Dictionary<string, LinePlan>>(day, BuildPlan(beh, workshop, town, day));
                _plans[workshop] = c;
                _planBuiltNow = true;   // E8/0 (242): pierwszy cykl doby warsztatu (tylko pomiar)
            }
            LinePlan lp;
            if (!c.Value.TryGetValue(LineKey(production), out lp) || !lp.Active) return 0f;
            floor = lp.Floor;
            return lp.Share;
        }

        private static readonly string[] GuildOrder = { "krawiec", "platnerz", "miecznik", "siodlarz", "lucznik", "tarczownik" };

        private static Dictionary<string, LinePlan> BuildPlan(WorkshopsCampaignBehavior beh, Workshop workshop, Town town, int day)
        {
            var plan = new Dictionary<string, LinePlan>();
            try
            {
                var s = Settings.Current;
                bool follow = FollowMaterial, freedByShort = FreedByShortage;
                float alpha = MBMath.ClampFloat(s.WorkshopLineShortageShare, 0f, 1f);
                float planDays = PlanDays;
                Resolve();
                var shelf = town.Owner != null ? town.Owner.ItemRoster : null;
                float[] owed; if (!_owed.TryGetValue(workshop, out owed)) owed = new float[4];
                int[] have = shelf != null ? ShelfHave(shelf) : new int[5];
                float minProfit = 1f + Math.Max(0f, s.WorkshopMinProfitPercent) / 100f;
                int capital = workshop.Capital;
                foreach (var p in workshop.WorkshopType.Productions)
                {
                    if (!AllOutputsArms(p)) continue;
                    string key = LineKey(p);
                    if (plan.ContainsKey(key)) continue;
                    var lp = new LinePlan { Key = key, Guild = GuildOf(p), Rank = Candidates(beh, workshop, p, town, day) };
                    Wip w;
                    if (_wip.TryGetValue(new KeyValuePair<Workshop, string>(workshop, key), out w) && w != null) { lp.Wip = w.Item != null; lp.Labor = w.Labor; }
                    var seenB = new HashSet<int>();
                    foreach (var cnd in lp.Rank) if (cnd.Short > 0f && seenB.Add(cnd.Basket)) lp.Short += cnd.Short;
                    plan[key] = lp;
                }
                if (plan.Count == 0) return plan;
                // (A) czynna linia: sztuka w robocie albo start mozliwy dzis (pierwsze przejscie bez planu (E))
                Func<LinePlan, float, bool> startable = (lp, cap) =>
                {
                    foreach (var cnd in lp.Rank)
                    {
                        if (cnd.Days > cap) continue;
                        if (MissMask(have, owed, cnd.Need) != 0) continue;
                        if (cnd.Rev < cnd.Cost * minProfit) continue;
                        if (capital < (int)Math.Ceiling(cnd.MatCost)) continue;
                        return true;
                    }
                    return false;
                };
                foreach (var lp in plan.Values) lp.Active = follow ? (lp.Wip || startable(lp, float.MaxValue)) : lp.Rank.Count > 0;
                float H = Hands(workshop, town);
                var hg = new Dictionary<string, float>(); var extraG = new Dictionary<string, float>(); var nG = new Dictionary<string, int>();
                float repairs = 0f;
                float carp = 0f, carpOwn = 0f;   // R3-09a: rece ciesli przy tarczach w wojnie (ShieldWarHelp) - poza rekami H
                for (int round = 0; round < 3; round++)
                {
                    hg.Clear(); extraG.Clear(); nG.Clear(); repairs = 0f; carp = carpOwn = 0f;
                    var shortG = new Dictionary<string, float>();
                    float wAll = 0f, wAct = 0f, shortAll = 0f;
                    var guilds = new HashSet<string>();
                    foreach (var lp in plan.Values)
                    {
                        if (guilds.Add(lp.Guild)) wAll += GuildWeight(lp.Guild);
                        if (!lp.Active) continue;
                        int n; nG.TryGetValue(lp.Guild, out n); nG[lp.Guild] = n + 1;
                        float sg; shortG.TryGetValue(lp.Guild, out sg); shortG[lp.Guild] = sg + lp.Short;
                    }
                    foreach (var g in nG.Keys) { wAct += GuildWeight(g); shortAll += shortG[g]; }
                    if (wAct <= 0f || wAll <= 0f) break;
                    float freed = H * Math.Max(0f, wAll - wAct) / wAll;
                    // wpis 91 + 174.0 (e): kowale, ktorzy wczoraj naprawiali, i konserwacja zapasu na polce - mniej rak platnerzy i miecznikow (ukryty warsztat)
                    float smithW = GuildWeight("platnerz") + GuildWeight("miecznik"), repairPool = 0f;
                    if (workshop.WorkshopType.IsHidden && smithW > 0f)   // n22f-naprawy2: bez godzin z rak bezczynnych i linii z pelnym bankiem (0 przy wylaczonym MendIdleHandsFirst)
                        repairPool = (Math.Max(0f, SmithHours.ManDaysYesterday(town) - GuildMend.SmithFreeManDaysYesterday(town)) + ArmsLeaks.UpkeepManDays(town)) / Math.Max(1, ActiveSmithWorkshops(town));
                    // recenzja 174: cech kowali nieczynny (miasto bez rudy) - jego czesc napraw i konserwacji odchodzi od rak zwolnionych, zanim pojda do innych
                    // cechow (dotad te same rece liczyly sie dwa razy: naprawy w SmithHours i praca w innym cechu; konserwacja byla darmowa)
                    if (repairPool > 0f)
                        foreach (var g in GuildOrder)
                        {
                            if ((g != "platnerz" && g != "miecznik") || !guilds.Contains(g) || nG.ContainsKey(g)) continue;
                            float cutI = Math.Min(Math.Min(freed, H * GuildWeight(g) / wAll), repairPool * GuildWeight(g) / smithW);
                            freed -= cutI; repairs += cutI;
                        }
                    // R3-02 (GuildMend): naprawy siodlarzy, krawcow, lukarzy i tarczownikow wczoraj - mniej rak tego cechu dzis (jak kowale wyzej); cech nieczynny - od rak zwolnionych
                    if (workshop.WorkshopType.IsHidden && GuildMend.On)
                        foreach (var g in GuildOrder)
                        {
                            if (g == "platnerz" || g == "miecznik" || !guilds.Contains(g) || nG.ContainsKey(g)) continue;
                            float gr = GuildMend.ManDaysYesterday(town, g) / Math.Max(1, ActiveSmithWorkshops(town));
                            if (gr <= 0f) continue;
                            float cutI = Math.Min(Math.Min(freed, H * GuildWeight(g) / wAll), gr);
                            freed -= cutI; repairs += cutI;
                        }
                    foreach (var g in nG.Keys)
                    {
                        float own = H * GuildWeight(g) / wAll;
                        float extra = freedByShort && shortAll > 0f ? freed * shortG[g] / shortAll : freed * GuildWeight(g) / wAct;
                        float h = own + extra;
                        if (repairPool > 0f && (g == "platnerz" || g == "miecznik"))
                        {
                            float cut = Math.Min(h, repairPool * GuildWeight(g) / smithW);
                            h -= cut; repairs += cut;
                        }
                        if (workshop.WorkshopType.IsHidden && g != "platnerz" && g != "miecznik")
                        {
                            float gr = GuildMend.ManDaysYesterday(town, g) / Math.Max(1, ActiveSmithWorkshops(town));   // R3-02: 0 przy wylaczonym MendHoursByGuild
                            if (gr > 0f) { float cut = Math.Min(h, gr); h -= cut; repairs += cut; }
                        }
                        hg[g] = h; extraG[g] = extra;
                    }
                    // R3-09a: rece ciesli PO petli cechow, czyli po wszystkich cieciach napraw (naprawy robia rzemieslnicy cechu, nie ciesle); own jak wyzej
                    foreach (var g in nG.Keys)
                        if (ShieldWarHelp.IsShieldGuild(g)) { carpOwn = H * GuildWeight(g) / wAll; carp = ShieldWarHelp.ExtraHands(town, carpOwn); hg[g] += carp; }
                    if (!follow || round == 2) break;
                    // (E) plan: linia bez sztuki w robocie jest czynna, gdy cos skonczy w planie z rownego podzialu jako podloga
                    bool changed = false;
                    foreach (var lp in plan.Values)
                    {
                        if (!lp.Active || lp.Wip) continue;
                        float h; int n;
                        if (!hg.TryGetValue(lp.Guild, out h) || !nG.TryGetValue(lp.Guild, out n) || n <= 0) continue;
                        if (!startable(lp, lp.Labor + h / n * planDays)) { lp.Active = false; changed = true; _planIdleLines++; }
                    }
                    if (!changed) break;
                }
                // (D) linie cechu wedlug braku, podloga dla zaczetych, suma = rece cechu
                float toLines = 0f;
                foreach (var g in hg.Keys)
                {
                    var lines = new List<LinePlan>();
                    foreach (var lp in plan.Values) if (lp.Active && lp.Guild == g) lines.Add(lp);
                    int n = lines.Count;
                    if (n == 0) continue;
                    float h = hg[g], fl = h / n, sumShort = 0f;
                    foreach (var lp in lines) sumShort += lp.Short;
                    var raw = new float[n];
                    for (int i = 0; i < n; i++) raw[i] = alpha > 0f && sumShort > 0f ? h * ((1f - alpha) / n + alpha * lines[i].Short / sumShort) : fl;
                    var fixd = new bool[n];
                    for (int it = 0; it <= n; it++)
                    {
                        float rem = h, restRaw = 0f; int free = 0;
                        for (int i = 0; i < n; i++) { if (fixd[i]) rem -= fl; else { restRaw += raw[i]; free++; } }
                        bool changed = false;
                        for (int i = 0; i < n; i++)
                        {
                            if (fixd[i]) { lines[i].Share = fl; continue; }
                            lines[i].Share = restRaw > 0f ? raw[i] * rem / restRaw : (free > 0 ? rem / free : 0f);
                            if (lines[i].Wip && lines[i].Share < fl - 1e-4f) { fixd[i] = true; changed = true; }
                        }
                        if (!changed) break;
                    }
                    float sum = 0f;
                    foreach (var lp in lines) { lp.Floor = fl; sum += lp.Share; }
                    if (h > 0.01f) _devMax = Math.Max(_devMax, Math.Abs(sum - h) / h);
                    toLines += sum;
                    int gi = Array.IndexOf(GuildOrder, g);
                    if (gi >= 0) { _gAssigned[gi] += h; _gFreed[gi] += extraG[g]; }
                }
                _hands += H + carp; _handsLines += toLines; _handsRepair += repairs;
                if (carp > 0f) ShieldWarHelp.Note(town, carp, carpOwn);   // R3-09a
                if (workshop.WorkshopType.IsHidden) NotePlanForMend(GuildMend.PlanRow(town), plan, hg, H);   // n22f-naprawy2
            }
            catch (Exception e) { _planStumbles++; if (!_planErrLogged) { _planErrLogged = true; Log.Error("WorkshopLaw.BuildPlan", e); } }   // recenzja 174: raz w logu, reszta w liczniku potkniec
            return plan;
        }

        /// <summary>n22f-naprawy2 (GuildMend, MendIdleHandsFirst): WLASNE rece cechow z planu doby ukrytego warsztatu - [0..4] rece cechu bez czynnej
        /// linii (przeniesione do linii innych cechow - pracuja, nie sa bezczynne), [5..9] wlasne rece cechu przy jego liniach, [10] = 1 caly warsztat
        /// bez czynnej linii (rece bezczynne). Poprawka po recenzji n22f-naprawy2: rece linii = wlasna czesc cechu (H x waga / wagi cechow planu), nie hg -
        /// hg zawiera rece przeniesione z innych cechow (liczone juz w [0..4] tamtych cechow) i ciesli przy tarczach (R3-09a; naprawy robia rzemieslnicy
        /// cechu, nie ciesle). Ta sama czesc co "own" w BuildPlan, wiec limit napraw automatycznych (procent [0..9]) i jutrzejsze ciecie wedlug wag
        /// platnerz/miecznik (repairPool) licza od tych samych rak. Cech bez linii w tym warsztacie (nie ma go w planie) - jego czesc jak rece linii
        /// (ostroznie: naprawy automatyczne biora z niej najwyzej limit). Raz na dobe.</summary>
        private static void NotePlanForMend(float[] row, Dictionary<string, LinePlan> plan, Dictionary<string, float> hg, float H)
        {
            if (row == null || row.Length < 11) return;
            Array.Clear(row, 0, 11);   // [11] - doba planu (GuildMend.PlanRow)
            if (hg.Count == 0) { row[10] = 1f; return; }
            float wAll = 0f, wSum = 0f;
            int present = 0;
            for (int i = 0; i < GuildOrder.Length; i++)
            {
                wSum += GuildWeight(GuildOrder[i]);
                foreach (var lp in plan.Values) if (lp.Guild == GuildOrder[i]) { present |= 1 << i; wAll += GuildWeight(GuildOrder[i]); break; }
            }
            for (int i = 0; i < GuildOrder.Length; i++)
            {
                string g = GuildOrder[i];
                int k = GuildMend.TradeOfGuild(g);
                if (k < 0) continue;
                if ((present & (1 << i)) != 0) { if (wAll > 0f) row[(hg.ContainsKey(g) ? 5 : 0) + k] += H * GuildWeight(g) / wAll; }
                else if (wSum > 0f) row[5 + k] += H * GuildWeight(g) / wSum;
            }
        }

        // ------------------------------------------------------------ 174.1: koszyki w robocie (miasto -> koszyk), liczniki doby
        private static readonly Dictionary<Town, Dictionary<int, int>> _wipBasket = new Dictionary<Town, Dictionary<int, int>>();
        private static int BasketOf(ItemObject it) { return it != null ? (int)it.ItemType * 10 + TierOf(it) : 0; }
        private static int WipBasket(Town t, int b) { Dictionary<int, int> d; int n; return t != null && _wipBasket.TryGetValue(t, out d) && d.TryGetValue(b, out n) ? n : 0; }
        private static void WipBasketAdd(Town t, int b, int delta)
        {
            if (t == null) return;
            Dictionary<int, int> d;
            if (!_wipBasket.TryGetValue(t, out d)) { d = new Dictionary<int, int>(); _wipBasket[t] = d; }
            int n; d.TryGetValue(b, out n); d[b] = Math.Max(0, n + delta);
        }
        /// <summary>Po wczytaniu (174.0b): licznik koszykow w robocie z _wip.</summary>
        private static void RebuildWipBasket()
        {
            _wipBasket.Clear();
            foreach (var kv in _wip)
            {
                var ws = kv.Key.Key; var w = kv.Value;
                var t = ws != null && ws.Settlement != null ? ws.Settlement.Town : null;
                if (w != null && w.Item != null && t != null) WipBasketAdd(t, BasketOf(w.Item), +1);
            }
        }

        private static float _hands, _handsLines, _handsRepair, _devMax;
        private static readonly float[] _gAssigned = new float[6], _gFreed = new float[6], _gUsed = new float[6];
        private static int _rejPlan, _skipPlan, _planIdleLines, _civSkipped, _mun, _madeT56, _planStumbles;
        private static bool _planErrLogged;   // recenzja 174: Log.Error planu raz na sesje gry (potkniecia liczy _planStumbles)
        private static readonly float[] _qMun = new float[7], _qAll = new float[7];
        private static readonly int[] _qMunN = new int[7], _qAllN = new int[7];
        private static readonly Dictionary<int, float[]> _worldBasket = new Dictionary<int, float[]>();   // koszyk -> [popyt, polka, w toku, brak] (suma miast, raz na miasto na dobe)
        private static readonly Dictionary<Town, HashSet<int>> _seenTB = new Dictionary<Town, HashSet<int>>();
        private static readonly Dictionary<int, int> _madeBasket = new Dictionary<int, int>();

        private static void NewDay174()
        {
            _hands = _handsLines = _handsRepair = _devMax = 0f;
            Array.Clear(_gAssigned, 0, 6); Array.Clear(_gFreed, 0, 6); Array.Clear(_gUsed, 0, 6);
            _rejPlan = _skipPlan = _planIdleLines = _civSkipped = _mun = _madeT56 = _planStumbles = 0;
            Array.Clear(_qMun, 0, 7); Array.Clear(_qAll, 0, 7); Array.Clear(_qMunN, 0, 7); Array.Clear(_qAllN, 0, 7);
            _worldBasket.Clear(); _seenTB.Clear(); _madeBasket.Clear();
        }

        private static void NoteBasketDay(Town town, Cand c)
        {
            try
            {
                HashSet<int> seen;
                if (!_seenTB.TryGetValue(town, out seen)) { seen = new HashSet<int>(); _seenTB[town] = seen; }
                if (!seen.Add(c.Basket)) return;
                float[] a;
                if (!_worldBasket.TryGetValue(c.Basket, out a)) { a = new float[5]; _worldBasket[c.Basket] = a; }
                a[0] += c.D; a[1] += c.S; a[2] += WipBasket(town, c.Basket); a[3] += c.Short; if (c.Short > 0f) a[4] += 1f;
            }
            catch { }
        }

        private static void NoteFinished(Town town, ItemObject it, float days, WorkshopType.Production production)
        {
            try
            {
                int b = BasketOf(it), t = b % 10;
                WipBasketAdd(town, b, -1);
                int n; _madeBasket.TryGetValue(b, out n); _madeBasket[b] = n + 1;
                if (t >= 5) _madeT56++;
                int gi = Array.IndexOf(GuildOrder, GuildOf(production));
                if (gi >= 0) _gUsed[gi] += days;
                if (t >= 1 && t <= 3) { _qAll[t] += ArmsPricing.QualityOf(it); _qAllN[t]++; }
            }
            catch { }
        }

        private static void NoteMunition(ItemObject it)
        {
            try { _mun++; int t = BasketOf(it) % 10; if (t >= 1 && t <= 6) { _qMun[t] += ArmsPricing.QualityOf(it); _qMunN[t]++; } } catch { }
        }

        /// <summary>Dopisek 174.1 do linii "Warsztaty: dzien".</summary>
        private static string Text174()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            float idle = Math.Max(0f, _hands - _handsLines - _handsRepair);
            sb.Append(" | rece (174.1): ").Append(_hands.ToString("0", inv)).Append(" roboczodni (liniom ").Append(_handsLines.ToString("0", inv)).Append(", naprawy i konserwacja ")
              .Append(_handsRepair.ToString("0", inv)).Append(", bezczynne ").Append(idle.ToString("0", inv)).Append(" = ").Append(_hands > 0f ? (100f * idle / _hands).ToString("0.0", inv) : "0").Append("%), cechy [");
            for (int i = 0; i < 6; i++) { if (i > 0) sb.Append(", "); sb.Append(GuildOrder[i]).Append(' ').Append(_gAssigned[i].ToString("0", inv)).Append('/').Append(_gUsed[i].ToString("0", inv)); }
            float freed = 0f; for (int i = 0; i < 6; i++) freed += _gFreed[i];
            sb.Append("] (przydzielone/w zrobionych sztukach); rece przeniesione z cechow bez roboty: ").Append(freed.ToString("0", inv)).Append(" (");
            for (int i = 0; i < 6; i++) { if (i > 0) sb.Append(", "); sb.Append(GuildOrder[i]).Append(' ').Append(_gFreed[i].ToString("0", inv)); }
            sb.Append(FreedByShortage ? "; wedlug braku" : "; wagi Paryza").Append("); kontrola: suma udzialow linii = rece cechow (odchylenie max ").Append((100f * _devMax).ToString("0.00", inv)).Append("%)");
            int shortB = 0; foreach (var a in _worldBasket.Values) shortB += (int)a[4];
            sb.Append("; wybor: ").Append(ChooseByShortage ? "wedlug braku" : "wedlug zysku").Append(", koszyki z brakiem (miasto x koszyk) ").Append(shortB).Append(", sztuk \"na amunicje\" ").Append(_mun).Append(" (srednie q [");
            for (int t = 1; t <= 3; t++) { if (t > 1) sb.Append(", "); sb.Append('t').Append(t).Append(' ').Append(_qMunN[t] > 0 ? (_qMun[t] / _qMunN[t]).ToString("0.00", inv) : "-"); }
            sb.Append("]; wszystkich zrobionych t1-t3 [");
            for (int t = 1; t <= 3; t++) { if (t > 1) sb.Append(", "); sb.Append('t').Append(t).Append(' ').Append(_qAllN[t] > 0 ? (_qAll[t] / _qAllN[t]).ToString("0.00", inv) : "-"); }
            sb.Append("]), kandydatow odrzuconych \"nie skonczy w planie\" ").Append(_rejPlan).Append(" (cykli bez startu z tego powodu ").Append(_skipPlan).Append(", linii nieczynnych przez plan ").Append(_planIdleLines)
              .Append("); zrobiono t5-6: ").Append(_madeT56).Append(" szt.; cywilnych pominietych ").Append(_civSkipped).Append(" (pozycji rankingu)");
            if (_planStumbles > 0) sb.Append("; potkniecia planu ").Append(_planStumbles);
            try
            {
                float wh = WorldHands();   // 174.3: rece swiata (tabela stala - zmiana tylko z dobrobytu i placy)
                sb.Append("; rece swiata ").Append(wh.ToString("0", inv)).Append(" (zmiana od startu ").Append(_handsStart > 0f ? ((wh / _handsStart - 1f) * 100f).ToString("+0.0;-0.0", inv) : "0").Append("%)")
                  .Append(", krok rak (N5-C) x").Append(HandsStep.ToString("0.00", inv));
            }
            catch { }
            return sb.ToString();
        }

        /// <summary>Linia "Warsztaty (diagnoza): najwiekszy brak" - 6 koszykow swiata z najwiekszym brakiem (suma miast).</summary>
        private static void DiagShort()
        {
            try
            {
                if (_worldBasket.Count == 0) return;
                var l = new List<KeyValuePair<int, float[]>>(_worldBasket);
                l.Sort((a, b) => b.Value[3].CompareTo(a.Value[3]));
                var parts = new List<string>();
                for (int i = 0; i < l.Count && i < 6; i++)
                {
                    var a = l[i].Value; int made; _madeBasket.TryGetValue(l[i].Key, out made);
                    parts.Add((ItemObject.ItemTypeEnum)(l[i].Key / 10) + " t" + (l[i].Key % 10) + ": popyt " + (int)a[0] + ", polka " + (int)a[1] + ", w toku " + (int)a[2] + ", brak " + (int)a[3]
                              + " w " + (int)a[4] + " miastach, zrobiono dzis " + made);
                }
                Log.Info("Warsztaty (diagnoza): najwiekszy brak - [" + string.Join("; ", parts.ToArray()) + "] (" + parts.Count + " koszykow swiata; popyt i polka z rankingow warsztatow - miasta, ktore dzis liczyly ten koszyk).");
            }
            catch { }
        }


        /// <summary>Cena jednostki surowca dla warsztatu (m: 0 ruda, 1 drewno, 2 skora, 3 len/welna). Gra zna tylko pensy calkowite:
        /// ruda (0.75 d za 10 kg) i drewno (0.35 d) stoja na 1-2 d, czyli 2-5x historii - wtedy cena historyczna za kg x waga;
        /// skora, len, welna (dziesiatki pensow) - cena targu (brak = drozej).</summary>
        internal static float MatPrice(Town town, ItemObject it, int m)   // internal: MendMaterial - material do naprawy po tej samej cenie, co warsztaty
        {
            if (it == null) return 0f;
            var s = Settings.Current;
            // cena surowcow od niedoboru (RawPrice): przy popycie z prawdziwego zuzycia warsztat placi za rude i drewno cene targu,
            // jak za skore i len - ladunek po 8 d i 4 d miesci sie w calych pensach, a stala cena historyczna dawala w jednym
            // miescie dwie ceny rudy (rzemieslnik 7.5 d, kuznia narzedzi cene targu) i kazala kasie miasta doplacac do drogiej rudy
            if (HistoricalPrices.On && it.Value < 10 && !RawPrice.UseOn)
            {
                float perKg = m == 0 ? s.HistIronOrePerKg : m == 1 ? s.HistWoodPerKg : m == 2 ? s.HistLeatherPerKg : s.HistLinenPerKg;
                return perKg * Math.Max(0.1f, it.Weight);
            }
            return town.GetItemPrice(it, null, false);
        }

        private static int InProgress() { int n = 0; foreach (var w in _wip.Values) if (w.Item != null) n++; return n; }

        // ------------------------------------------------------------ 174.0b: robota w toku w zapisie gry (audyt 05.10 W7)
        // Dotad _wip (sztuki w robocie - surowiec juz zdjety z polki i zaplacony), _owed (dlug ulamkowy surowca) i zamowienia SupplyDemand._unmet
        // zyly tylko w pamieci sesji: kazde wczytanie kasowalo zaczete zbroje razem z kupiona ruda (ujscie w nicosc), dlug ulamkowy dawal kazdemu
        // warsztatowi znowu do 1 jednostki surowca za darmo, a zamowienia startowaly od zera. Teraz klucz "arm_workshops" (SaveText.Sync, kawalki),
        // rozwiazanie na obiekty gry w OnSessionLaunched (w SyncData osad jeszcze nie ma do znalezienia). Warsztat, ktorego nie ma albo ktory zmienil
        // typ, i przedmiot, ktorego nie ma - pominiete (surowiec tej sztuki przepada - jawnie w linii po wczytaniu). Stary zapis: pusto, jak dotad.
        // Rekordy (~): W|osada|indeks warsztatu|typ warsztatu|linia|przedmiot|dni|praca|koszt surowca|dzien  oraz  O|osada|indeks|typ|ruda|drewno|skora|len
        private static string _pending;
        internal static bool SaveOn { get { var s = Settings.Current; return s != null && s.WorkshopStateInSave; } }

        private static string F(float v) { return v.ToString("R", CultureInfo.InvariantCulture); }
        private static float PF(string t) { float v; return float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0f; }

        private static bool WorkshopRef(Workshop w, out string sid, out int ix, out string type)
        {
            sid = null; ix = -1; type = null;
            try
            {
                var st = w != null ? w.Settlement : null;
                var town = st != null ? st.Town : null;
                if (town == null || town.Workshops == null || w.WorkshopType == null) return false;
                ix = Array.IndexOf(town.Workshops, w);
                if (ix < 0) return false;
                sid = st.StringId; type = w.WorkshopType.StringId;
                return !string.IsNullOrEmpty(sid) && !string.IsNullOrEmpty(type);
            }
            catch { return false; }
        }

        internal static string Export()
        {
            try
            {
                if (_pending != null) ResolvePending("zapis przed startem sesji");
                if (!SaveOn) return "";
                var sb = new StringBuilder();
                int nW = 0, nO = 0, nSkip = 0;
                foreach (var kv in _wip)
                {
                    string sid, type; int ix;
                    var w = kv.Value;
                    if (w == null || !WorkshopRef(kv.Key.Key, out sid, out ix, out type) || (kv.Key.Value ?? "").IndexOf('|') >= 0) { nSkip++; continue; }
                    if (w.Item != null) nW++;
                    sb.Append("W|").Append(sid).Append('|').Append(ix).Append('|').Append(type).Append('|').Append(kv.Key.Value ?? "").Append('|')
                      .Append(w.Item != null ? w.Item.StringId : "").Append('|').Append(F(w.Days)).Append('|').Append(F(w.Labor)).Append('|')
                      .Append(w.MatCost).Append('|').Append(w.Day).Append('~');
                }
                foreach (var kv in _owed)
                {
                    string sid, type; int ix;
                    var o = kv.Value;
                    if (o == null || o.Length < 4 || (o[0] == 0f && o[1] == 0f && o[2] == 0f && o[3] == 0f) || !WorkshopRef(kv.Key, out sid, out ix, out type)) continue;
                    sb.Append("O|").Append(sid).Append('|').Append(ix).Append('|').Append(type).Append('|').Append(F(o[0])).Append('|').Append(F(o[1]))
                      .Append('|').Append(F(o[2])).Append('|').Append(F(o[3])).Append('~');
                    nO++;
                }
                Log.Info("Warsztaty (zapis 174): zapis gry - sztuk w toku " + nW + " (w pamieci " + InProgress() + "), dlugow surowca " + nO + " warsztatow, pozycji bez osady/warsztatu pominietych " + nSkip
                         + ", zamowien " + SupplyDemand.OrdersCount() + "; " + sb.Length + " znakow.");
                return sb.ToString();
            }
            catch (Exception e) { Log.Error("WorkshopLaw.Export", e); return ""; }
        }

        /// <summary>Z SyncData: tylko zapamietanie - rozwiazanie w ResolvePending (OnSessionLaunched).</summary>
        internal static void Import(string s)
        {
            _wip.Clear(); _owed.Clear();
            _pending = string.IsNullOrEmpty(s) ? null : s;
        }

        private static Workshop FindWorkshop(string sid, string ixs, string type)
        {
            Settlement st = null;
            try { st = TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObject<Settlement>(sid); } catch { }
            var town = st != null ? st.Town : null;
            int ix;
            if (town == null || town.Workshops == null || !int.TryParse(ixs, NumberStyles.Integer, CultureInfo.InvariantCulture, out ix) || ix < 0 || ix >= town.Workshops.Length) return null;
            var w = town.Workshops[ix];
            return w != null && w.WorkshopType != null && w.WorkshopType.StringId == type ? w : null;
        }

        /// <summary>174.0b: robota w toku z zapisu na obiekty gry (OnSessionLaunched; awaryjnie z Export) i linia "Warsztaty (zapis 174)".</summary>
        internal static void ResolvePending(string why)
        {
            var s = _pending;
            _pending = null;
            string unmet = SupplyDemand.ImportReport();
            if (string.IsNullOrEmpty(s))
            {
                if (unmet != null) Log.Info("Warsztaty (zapis 174): " + why + " - sztuk w toku w zapisie brak (stary zapis albo pusty stan); " + unmet + ".");
                return;
            }
            if (!SaveOn)
            {
                Log.Info("Warsztaty (zapis 174): " + why + " - zapis ma robote w toku, ale Workshop State In Save = off - pominieta (jak dotad: surowiec zaczetych sztuk przepada).");
                return;
            }
            Resolve();
            int pieces = 0, banks = 0, skipped = 0, owedN = 0, owedSkip = 0;
            var mat = new float[4]; var lost = new float[4];
            var om = TaleWorlds.ObjectSystem.MBObjectManager.Instance;
            foreach (var rec in s.Split('~'))
            {
                if (rec.Length == 0) continue;
                try
                {
                    var a = rec.Split('|');
                    if (a.Length == 10 && a[0] == "W")
                    {
                        ItemObject it = null;
                        if (a[5].Length > 0) { try { it = om.GetObject<ItemObject>(a[5]); } catch { } }
                        float days = PF(a[6]), labor = PF(a[7]);
                        int mc, day;
                        int.TryParse(a[8], NumberStyles.Integer, CultureInfo.InvariantCulture, out mc);
                        int.TryParse(a[9], NumberStyles.Integer, CultureInfo.InvariantCulture, out day);
                        var w = FindWorkshop(a[1], a[2], a[3]);
                        if (w == null || (a[5].Length > 0 && it == null))
                        {
                            skipped++;
                            if (it != null) { float d0; var nd = Needs(it, out d0); if (nd != null) for (int m = 0; m < 4; m++) lost[m] += nd[m]; }
                            continue;
                        }
                        var wip = new Wip { Item = it, Days = it != null ? days : 0f, Labor = Math.Max(0f, labor), MatCost = it != null ? mc : 0, Day = day };
                        _wip[new KeyValuePair<Workshop, string>(w, a[4])] = wip;
                        if (it != null) { pieces++; float d1; var nd = Needs(it, out d1); if (nd != null) for (int m = 0; m < 4; m++) mat[m] += nd[m]; }
                        else banks++;
                    }
                    else if (a.Length == 8 && a[0] == "O")
                    {
                        var w = FindWorkshop(a[1], a[2], a[3]);
                        if (w == null) { owedSkip++; continue; }
                        _owed[w] = new[] { PF(a[4]), PF(a[5]), PF(a[6]), PF(a[7]) };
                        owedN++;
                    }
                }
                catch (Exception e) { Log.Error("WorkshopLaw.ResolvePending", e); skipped++; }
            }
            RebuildWipBasket();   // 174.1: licznik koszykow w robocie miasta z wczytanych sztuk
            var inv = CultureInfo.InvariantCulture;
            Log.Info("Warsztaty (zapis 174): " + why + " - wczytano sztuk w toku " + pieces + " (surowca: ruda " + mat[0].ToString("0.0", inv) + ", drewno " + mat[1].ToString("0.0", inv)
                     + ", skora " + mat[2].ToString("0.0", inv) + ", len " + mat[3].ToString("0.0", inv) + " jednostek rynku), linii z odlozona praca bez sztuki " + banks
                     + ", pominieto " + skipped + " (warsztatu albo przedmiotu juz nie ma - surowiec przepadl: ruda " + lost[0].ToString("0.0", inv) + ", drewno " + lost[1].ToString("0.0", inv)
                     + ", skora " + lost[2].ToString("0.0", inv) + ", len " + lost[3].ToString("0.0", inv) + "), dlugow surowca " + owedN + " warsztatow (pominieto " + owedSkip + "); "
                     + (unmet ?? "zamowien w zapisie brak") + ".");
        }

        private static void Flush()
        {
            if (_dayStamp < 0) return;
            if (_made > 0 || _skipLoss + _skipMat + _skipLabor + _skipGold + _freeRawBlocked + _swappedSmith + _skipFletch + _plFree + _plHeld > 0)
            {
                var parts = new List<string>();
                foreach (var kv in _madeByType) parts.Add(kv.Key + " " + kv.Value);
                Log.Info("Warsztaty: dzien " + _dayStamp + " - wykonano " + _made + " szt. [" + string.Join(", ", parts.ToArray())
                         + "], koszt " + _dayCost + ", sprzedaz " + _dayRevenue + "; odpuszczone: bez zysku " + _skipLoss
                         + ", brak surowca " + _skipMat + " [ruda " + _skipMatBy[0] + ", drewno " + _skipMatBy[1] + ", skora " + _skipMatBy[2] + ", len/welna " + _skipMatBy[3]
                         + " - cykl liczony przy kazdym surowcu, ktorego zabraklo na ktoras sztuke z rankingu], czeka na strzelarzy (ruda dla strzelarzy, 174b.3) " + _skipFletch + ", w robocie (cykle) " + _skipLabor + ", brak zlota/kupca " + _skipGold + "; rozpoczete sztuki " + _started + ", w toku teraz " + InProgress()
                         + (TownCrafts.Active ? " | garbowanie i tkanie 1:1 wylaczone (rzemioslo miasta 148 - linia \"Rzemioslo miasta\")" : " | rzemieslnicy miasta wygarbowali skor " + _tanned + ", utkali plotna " + _woven) + " | z niczego zablokowane: cykle rzemieslnikow " + _freeRawBlocked + ", sztabki/wegiel z losowania -> ruda/drewno " + _swappedSmith + Text174()
                         + " | warsztaty gracza (poprawka 174b, jedna regula" + (Settings.Current != null && Settings.Current.PlayerWorkshopsSameRule ? "" : " - WYLACZONA") + "): cykle linii bez wsadu (zbroja, strzaly) zamkniete "
                         + _plFree + ", czeka na strzelarzy " + _plHeld + (_plStumbles > 0 ? ", potkniecia " + _plStumbles : "") + EcoAudit427.WsText(_skipGold) + ".");
            }
            // 305b (PlayerArmsAsFirm): linia doby warsztatow gracza z liniami broni z wsadem (tylko gdy ktorys cykl przyszedl)
            if (_plFirmCycles + _plFirmGame > 0)
                Log.Info("Warsztaty gracza jak firma (305b): dzien " + _dayStamp + " - klucz " + (Settings.Current != null && Settings.Current.PlayerArmsAsFirm ? "TAK" : "NIE")
                         + " | warsztatow " + _plFirmShops + ", cykli linii broni/zbroi z wsadem przez firme " + _plFirmCycles + ", sztuk " + _plFirmMade + ", sprzedaz miastu " + _plFirmRev
                         + ", koszt (surowiec + place) " + _plFirmCost + ", wynik " + (_plFirmRev - _plFirmCost) + " | cykli oddanych grze (wyjatek albo brak miasta) " + _plFirmGame
                         + " | powody cykli bez sztuki (307c): cykli bez sztuki " + _plNoneMade + ", w robocie " + _plSkipLabor + ", brak surowca " + _plSkipMat + " [ruda " + _plSkipMatBy[0] + ", drewno " + _plSkipMatBy[1]
                         + ", skora " + _plSkipMatBy[2] + ", len/welna " + _plSkipMatBy[3] + "], brak zlota/kupca " + _plSkipGold + ", bez zysku " + _plSkipLoss + ", czeka na strzelarzy " + _plSkipFletch
                         + (_plStumbles > 0 ? " | potkniecia warsztatow gracza " + _plStumbles : "") + " | cykl gry pominiety w kazdym cyklu firmy (bron nie powstaje za darmo).");
            if (_freeRawByType.Count > 0)   // AM-30 (audyt 14.10): zablokowane cykle linii bez wsadu wedlug typu warsztatu
            {
                var fr = new List<string>();
                foreach (var kv in _freeRawByType) fr.Add(kv.Key + " " + kv.Value);
                fr.Sort(StringComparer.Ordinal);
                Log.Info("Warsztaty bez wsadu (AM-30): dzien " + _dayStamp + " - zablokowane cykle linii bez wsadu wedlug typu [" + string.Join(", ", fr.ToArray())
                         + "] (wszystkie typy " + (Settings.Current != null && Settings.Current.WorkshopNoFreeRawAllTypes ? "TAK" : "NIE - tylko ukryci rzemieslnicy") + ").");
                _freeRawByType.Clear();
            }
            KomisFlush(_dayStamp);   // 429 (A5): linia "Komis broni (429)" z kontrolami zamkniecia (wlasny try)
            FlushDiag();
            DiagShort();   // 174.1: najwiekszy brak swiata (koszyki)
            NewDay174();
            _made = _skipLoss = _skipMat = _skipLabor = _skipGold = _freeRawBlocked = _swappedSmith = _started = _tanned = _woven = _skipFletch = 0; _dayRevenue = _dayCost = 0; _madeByType.Clear();
            EcoAudit427.WsZero();   // 427 A1: powody "brak zlota/kupca" razem z licznikiem doby
            _plFree = _plHeld = _plStumbles = 0;
            _plFirmCycles = _plFirmMade = _plFirmGame = _plFirmShops = 0; _plFirmRev = _plFirmCost = 0; _plFirmSeen.Clear();   // 305b
            _plSkipLoss = _plSkipMat = _plSkipLabor = _plSkipGold = _plSkipFletch = _plNoneMade = 0; Array.Clear(_plSkipMatBy, 0, _plSkipMatBy.Length);   // 307c
            Array.Clear(_skipMatBy, 0, _skipMatBy.Length);
        }

        // ------------------------------------------------------------ diagnoza (wpis 46, tylko log)
        // Test 14:05 po wpisie 44: dalej same luki po ~6800 zl sztuka, zbrojarze nic. Zanim cokolwiek zmienimy -
        // log: CO warsztaty robia (id, Value, cena sprzedazy, koszt) i DLACZEGO warsztat ma pusty ranking
        // (najlepsza sztuka: cena wobec kosztu surowcow i pracy).
        private static readonly Dictionary<ItemObject, int[]> _diagMade = new Dictionary<ItemObject, int[]>();
        private static readonly Dictionary<string, int> _diagEmpty = new Dictionary<string, int>();
        private static readonly Dictionary<string, string> _diagEmptySample = new Dictionary<string, string>();

        private static void Note(ItemObject it, int revenue, int cost)
        {
            int[] a;
            if (!_diagMade.TryGetValue(it, out a)) { a = new int[3]; _diagMade[it] = a; }
            a[0]++; a[1] += revenue; a[2] += cost;
        }

        private static void NoteEmpty(Workshop workshop, string line, Town town, List<ItemObject> pool, float pOre, float pWood, float pLea, float pLin)
        {
            try
            {
                string wt = workshop.WorkshopType.StringId + "/" + line;
                int n; _diagEmpty.TryGetValue(wt, out n); _diagEmpty[wt] = n + 1;
                if (_diagEmptySample.ContainsKey(wt)) return;
                if (pool.Count == 0) { _diagEmptySample[wt] = town.Name + ": brak kandydatow (pula pusta)"; return; }
                var s = Settings.Current;
                ItemObject best = null; float bestPd = float.MinValue; string bestTxt = "";
                foreach (var it in pool)
                {
                    float days; var need = Needs(it, out days);
                    if (need == null) continue;
                    float cost = need[0] * pOre + need[1] * pWood + need[2] * pLea + need[3] * pLin + NobleArms626.MetalCost(it) + days * DayWage(it, town);   // 626b: kruszec oprawy
                    float revenue = Revenue(town, it);
                    float pd = (revenue - cost) / Math.Max(0.1f, days);
                    if (pd > bestPd)
                    {
                        bestPd = pd; best = it;
                        bestTxt = it.StringId + " (Value " + it.Value + ", cena " + revenue + ") koszt " + (int)cost
                                  + " = ruda " + need[0].ToString("0.0") + "x" + pOre.ToString("0.##") + " drewno " + need[1].ToString("0.0") + "x" + pWood.ToString("0.##")
                                  + " skora " + need[2].ToString("0.0") + "x" + pLea.ToString("0.##") + " len " + need[3].ToString("0.0") + "x" + pLin.ToString("0.##")
                                  + " dni " + days.ToString("0.0") + "x" + DayWage(it, town).ToString("0.##");
                    }
                }
                _diagEmptySample[wt] = town.Name + ": najlepsza " + (best != null ? bestTxt : "brak receptury") + " (pula " + pool.Count + ")";
            }
            catch { }
        }

        private static void FlushDiag()
        {
            try
            {
                if (_diagMade.Count > 0)
                {
                    var l = new List<KeyValuePair<ItemObject, int[]>>(_diagMade);
                    l.Sort((a, b) => b.Value[1].CompareTo(a.Value[1]));
                    var parts = new List<string>();
                    for (int i = 0; i < l.Count && i < 6; i++)
                        parts.Add(l[i].Key.StringId + " x" + l[i].Value[0] + " (Value " + l[i].Key.Value + ", sprzedaz srednio " + (l[i].Value[1] / l[i].Value[0]) + ", koszt " + (l[i].Value[2] / l[i].Value[0]) + ")");
                    Log.Info("Warsztaty (diagnoza): najwiecej utargu - " + string.Join("; ", parts.ToArray()) + ".");
                }
                if (_diagEmpty.Count > 0)
                {
                    var parts = new List<string>();
                    foreach (var kv in _diagEmpty)
                    {
                        string sm; _diagEmptySample.TryGetValue(kv.Key, out sm);
                        parts.Add(kv.Key + " x" + kv.Value + " [" + sm + "]");
                    }
                    Log.Info("Warsztaty (diagnoza): pusty ranking (zadna sztuka nie daje zysku) - " + string.Join(" | ", parts.ToArray()) + ".");
                }
            }
            catch { }
            _diagMade.Clear(); _diagEmpty.Clear(); _diagEmptySample.Clear();
        }

        private static int _freeRawBlocked, _swappedSmith;
        private static readonly HashSet<string> FreeRawCats = new HashSet<string> { "hardwood", "iron", "hides", "meat", "leather", "linen" };

        // AM-30 (audyt modow 14.10, regula A): typy, w ktorych linia bez wsadu to wydobycie, nie "z niczego" - kopalnia BK (ruda ze ziemi; ma wlasne
        // reguly: Bloomery.TownMineBlocked, BulkLineSkip). Reszta typow z linia bez wsadu i surowcem jako wyrobem - zablokowana jak ukryci rzemieslnicy.
        private static readonly HashSet<string> FreeRawExtraction = new HashSet<string> { "mines" };
        private static readonly Dictionary<string, int> _freeRawByType = new Dictionary<string, int>();   // AM-30: zablokowane cykle doby wedlug typu (gracz z "gracz:")

        /// <summary>Linia bez wsadu, ktora robi surowiec z powietrza: ukryty "artisans" (b47fecc3), a przy WorkshopNoFreeRawAllTypes (AM-30) kazdy typ
        /// poza wydobyciem (kopalnia) - np. rzeznik BK, ktorego wsadu (chicken / goose - id przedmiotow, nie kategorie) gra nie przeczytala.</summary>
        private static bool FreeRawLine(WorkshopType.Production p, Workshop w)
        {
            try
            {
                var s = Settings.Current;
                if (s == null || !s.WorkshopNoFreeRaw || w == null || w.WorkshopType == null) return false;
                return FreeRawRecipe(p, w.WorkshopType.StringId, s);
            }
            catch { return false; }
        }

        /// <summary>Sama receptura (bez warsztatu) - takze do linii startu sesji AM-30 (WorkshopInputsFix).</summary>
        internal static bool FreeRawRecipe(WorkshopType.Production p, string typeId, Settings s)
        {
            try
            {
                if (s == null || !s.WorkshopNoFreeRaw) return false;
                if (typeId != "artisans" && (!s.WorkshopNoFreeRawAllTypes || typeId == null || FreeRawExtraction.Contains(typeId))) return false;
                if (p.Inputs != null && p.Inputs.Count > 0) return false;
                if (p.Outputs == null || p.Outputs.Count == 0) return false;
                foreach (var o in p.Outputs) if (o.Item1 == null || !FreeRawCats.Contains(o.Item1.StringId)) return false;
                return true;
            }
            catch { return false; }
        }

        /// <summary>AM-30: licznik zablokowanego cyklu wedlug typu warsztatu (linia "Warsztaty bez wsadu (AM-30)" w Flush).</summary>
        private static void NoteFreeRaw(Workshop w, bool player)
        {
            try
            {
                string k = (player ? "gracz:" : "") + (w != null && w.WorkshopType != null ? w.WorkshopType.StringId : "?");
                int n; _freeRawByType.TryGetValue(k, out n); _freeRawByType[k] = n + 1;
            }
            catch { }
        }

        /// <summary>Losowanie wyrobu z kategorii: wegiel (kategoria drewna) i sztabki (kategoria zelaza)
        /// tylko z wytopu - warsztat i kopalnia daja surowiec, nie gotowa stal (w tym valyrianska).
        /// E6/M1 (207): wyrob uzbrojenia wedlug lancucha krainy miasta (CraftRealm.FilterRandom - rozlaczne z zamiana wegla i sztabek).</summary>
        public static void RandomItemPostfix(WorkshopsCampaignBehavior __instance, ItemCategory __0, Town __1, ref EquipmentElement __result)
        {
            CraftRealm.FilterRandom(__instance, __0, __1, ref __result);
            try
            {
                var s = Settings.Current;
                if (s == null || !s.WorkshopNoFreeRaw) return;
                var it = __result.Item;
                if (it == null) return;
                string id = it.StringId ?? "";
                if (id != "charcoal" && !id.StartsWith("ironIngot")) return;
                Resolve();
                var raw = id == "charcoal" ? _wood : _ore;
                if (raw == null) return;
                __result = new EquipmentElement(raw);
                _swappedSmith++;
            }
            catch { }
        }

        // ------------------------------------------------------------ poprawka 174b (recenzja, wazna): warsztaty GRACZA - ta sama regula
        // Warsztat gracza szedl sciezka gry (TickOneProductionCycleForPlayerWorkshop), a dwa typy BK, ktore gracz moze kupic, maja linie z pustym <Inputs>
        // (workshops.xml: armorsmithy - light_armor x1 przy 1.5, fletcher - arrows x1 przy 1.5): zbroja i strzaly z niczego, akurat te towary, ktorych brak
        // leczy 174b. U notabli te linie sa zamkniete (ClosesLine) albo zastapione prawdziwa produkcja z surowca (AllOutputsArms -> CyclePrefix). Jedna
        // regula gracz/AI i "nic z niczego" (Jeff 09.10): przy PlayerWorkshopsSameRule linia strzal przy czynnych strzelarzach (ClosesLine) i linia uzbrojenia
        // BEZ wsadu przy czynnym WorkshopLaw nie robia cyklu takze u gracza. Linie gracza Z wsadem zostaja sciezka gry (prawdziwy surowiec z polki albo magazynu).
        private static void PlayerStumble(Exception e)
        {
            _plStumbles++;
            if (!_plErrLogged) { _plErrLogged = true; Log.Error("WorkshopLaw.PlayerWorkshop", e); }   // raz w logu, reszta w liczniku potkniec
        }

        private static void RollDay()
        {
            int d0 = (int)CampaignTime.Now.ToDays;
            if (_dayStamp != d0) { Flush(); _dayStamp = d0; }
        }

        public static bool PlayerCyclePrefix(WorkshopsCampaignBehavior __instance, WorkshopType.Production __0, Workshop __1, ref bool __result)
        {
            try
            {
                var s = Settings.Current;
                if (s == null || __1 == null || __1.Settlement == null) return true;
                // E8/B (258, RC8 poz. 30): kopalnia BK w rekach gracza - ten sam dlawik co u notabla (BulkLineSkip: przy ladunku 100 kg tylko co
                // HistBulkUnitFactor-ty cykl, zeby kg rudy sie nie zmienily). Dotad warsztat gracza go omijal: x10 metalu z niczego. Wlasny klucz.
                // Kopalnia w takim cyklu pracuje (ladunek zbiera sie z dziesieciu cykli) - znacznik ostatniej pracy idzie dalej, zeby ekran rodu
                // nie pisal "Halted" (LastRunCampaignTime czyta tylko ten ekran; gra stawia go po udanym cyklu).
                if (s.PlayerMineBulkSkip && BulkLineSkip(__0)) { SmallFixes8.NotePlayerMine(); __1.UpdateLastRunTime(); SupplySignal.RuleHeld(); __result = false; return false; }
                if (!s.PlayerWorkshopsSameRule) return PlayerFirm(__instance, __0, __1, ref __result);   // 305b: klucz PlayerArmsAsFirm niezalezny od 174b
                // audyt 13.10 (drobne, [zloto]): kopalnia BK w rekach gracza - ta sama regula dymarki co u notabla (E6/R1, CyclePrefix): lupa tylko
                // z drewnem z polki tego miasta, kupionym z kapitalu warsztatu (zloto do kasy miasta). Dotad cykl gracza omijal TownMineBlocked i lupy
                // powstawaly bez spalonego drewna. Tu tylko sprawdzenie i rezerwacja - drewno schodzi w Bloomery.CyclePostfix po udanym cyklu gry.
                if (Bloomery.TownMineBlocked(__0, __1, true)) { __result = false; return false; }
                bool noInput = __0.Inputs == null || __0.Inputs.Count == 0;   // Production to struct
                if (ToolsByUse.Held(__0, __1, true)) { __result = false; return false; }   // E6/R3 (215): linia narzedzi gracza - ta sama regula co u notabli (licznik w ToolsByUse)
                // AM-30 (regula A): linia bez wsadu z surowcem (np. rzeznik BK: kura / ges, ktorych gra nie przeczytala) - ta sama regula co u notabli
                if (s.WorkshopNoFreeRawAllTypes && FreeRawLine(__0, __1)) { RollDay(); NoteFreeRaw(__1, true); SupplySignal.RuleHeld(); __result = false; return false; }
                if (!TownFletchers.ClosesLine(__0, __1) && !(noInput && On && AllOutputsArms(__0))) return PlayerFirm(__instance, __0, __1, ref __result);   // 305b: linia broni z wsadem - firma
                RollDay();
                _plFree++;
                SupplySignal.RuleHeld();   // 435-L1-p: zamknieta linia strzal / linia uzbrojenia bez wsadu gracza - poza wykorzystaniem u
                __result = false;
                return false;
            }
            catch (Exception e) { PlayerStumble(e); return true; }
        }

        /// <summary>
        /// 305b (PlayerArmsAsFirm, diagnoza 31.10 "WARSZTATY GRACZA" ustalenie 1): linia broni albo zbroi Z WSADEM w warsztacie gracza szla droga gry
        /// (WorkshopsCampaignBehavior.RunTownWorkshop 1.4.8: flag3 = false dla nie-towaru, wiec TickOneProductionCycleForPlayerWorkshop z effectCapital = false -
        /// ConsumeInputFromTownMarket i ProduceAnOutputToTown nie ruszaja zlota): zelazo znikalo z polki, bron pojawiala sie na polce, nikt nikomu nie placil,
        /// a warsztat gracza nic nie zarabial. Teraz ta sama firma co u notabla (CyclePrefix: rece WorkshopWorkers x m_t, surowiec z polki z kapitalu do kasy miasta,
        /// place do kiesy ludu, miasto placi cene wyrobu do kapitalu) - wspolna metoda, nie kopia. Zwrot false do gry: wsad schodzi z polki RAZ (DoStart), gra nie
        /// robi drugiej sztuki za darmo. Zysk zostaje w kapitale, wyplata zwykla droga gry (CalculateOwnerIncomeFromWorkshop) i D11-3. Znacznik pracy (ekran rodu)
        /// po cyklu z gotowa sztuka albo ze sztuka w robocie (gra stawia go tylko po cyklu towarowym - "Halted"). Sztuki firmy w cyklu gracza licza sie do puli
        /// doplaty ludu jak u notabla (TownFolk.CsPlayerSuspend - bez tego CsAdd bralby je za zbiorcze zdarzenie gry). Linie bez wsadu dalej zamkniete (174b),
        /// strzaly - TownFletchers.ClosesLine (przed ta metoda), ruda dla strzelarzy - kod 5 w TryStart (PlayerGatePostfix nie przychodzi, bo gra nie rusza).
        /// true = cykl idzie do gry (klucz NIE, nie bron z wsadem, wyjatek w firmie - jak dotad).
        /// </summary>
        /// <summary>
        /// 305f (przeglad scalenia 305a-e): koszt surowca sztuk w robocie warsztatu (_wip, MatCost zaplacony z kasy warsztatu przy DoStart). Sztuka przechodzi z warsztatem
        /// do nowego wlasciciela (klucz _wip bez wlasciciela) - WorkshopTrade.Build dolicza te kwote do ceny (jak kapital w kasie), wiec poprzedni wlasciciel dostaje
        /// zwrot surowca, ktory kupil, a nowy placi za sztuke, ktora skonczy i sprzeda. Ta sama kwota po obu stronach (kupno i odkup). Tylko odczyt.
        /// </summary>
        internal static int WipMatCost(Workshop w)
        {
            try
            {
                if (!On || w == null || w.WorkshopType == null || _wip.Count == 0) return 0;
                FastSync();   // tryb kluczy _wip jak w cyklu (E8/O2)
                long sum = 0;
                foreach (var p in w.WorkshopType.Productions)
                {
                    if (!AllOutputsArms(p)) continue;
                    Wip x;
                    if (_wip.TryGetValue(new KeyValuePair<Workshop, string>(w, LineKey(p)), out x) && x != null && x.Item != null) sum += Math.Max(0, x.MatCost);
                }
                return (int)Math.Min(int.MaxValue, sum);
            }
            catch (Exception e) { PlayerStumble(e); return 0; }
        }

        private static bool PlayerFirm(WorkshopsCampaignBehavior beh, WorkshopType.Production p, Workshop w, ref bool result)
        {
            var s = Settings.Current;
            if (s == null || !s.PlayerArmsAsFirm || !On || beh == null || w == null || w.Settlement == null || w.Owner != Hero.MainHero) return true;
            if (p.Inputs == null || p.Inputs.Count == 0 || !AllOutputsArms(p)) return true;   // Production to struct
            if (Campaign.Current == null || !Campaign.Current.GameStarted) return true;
            RollDay();   // przed odczytem licznikow doby - CyclePrefix nie zrobi Flush w srodku (ta sama doba)
            int made0 = _made; long rev0 = _dayRevenue, cost0 = _dayCost;
            int sl0 = _skipLoss, sm0 = _skipMat, sb0 = _skipLabor, sg0 = _skipGold, sf0 = _skipFletch;   // 307c
            int m00 = _skipMatBy[0], m10 = _skipMatBy[1], m20 = _skipMatBy[2], m30 = _skipMatBy[3];
            int csp = 0; bool go = true, susp = false;
            try
            {
                csp = TownFolk.CsPlayerSuspend(); susp = true;
                _plFirmCall = true;
                go = CyclePrefix(beh, p, w, ref result);
            }
            catch (Exception e) { PlayerStumble(e); go = true; }
            finally { _plFirmCall = false; if (susp) TownFolk.CsPlayerResume(csp); }
            if (go) { _plFirmGame++; return true; }
            try
            {
                _plFirmCycles++;
                if (_plFirmSeen.Add(w)) _plFirmShops++;
                _plFirmMade += Math.Max(0, _made - made0); _plFirmRev += Math.Max(0L, _dayRevenue - rev0); _plFirmCost += Math.Max(0L, _dayCost - cost0);
                // 307c: powod cyklu bez sztuki (roznica licznikow swiata w tym jednym cyklu firmy)
                _plSkipLoss += Math.Max(0, _skipLoss - sl0); _plSkipMat += Math.Max(0, _skipMat - sm0); _plSkipLabor += Math.Max(0, _skipLabor - sb0);
                _plSkipGold += Math.Max(0, _skipGold - sg0); _plSkipFletch += Math.Max(0, _skipFletch - sf0);
                _plSkipMatBy[0] += Math.Max(0, _skipMatBy[0] - m00); _plSkipMatBy[1] += Math.Max(0, _skipMatBy[1] - m10); _plSkipMatBy[2] += Math.Max(0, _skipMatBy[2] - m20); _plSkipMatBy[3] += Math.Max(0, _skipMatBy[3] - m30);
                if (_made - made0 <= 0) _plNoneMade++;
                Wip wip;
                if (result || (_wip.TryGetValue(new KeyValuePair<Workshop, string>(w, LineKey(p)), out wip) && wip != null && wip.Item != null)) w.UpdateLastRunTime();
            }
            catch (Exception e) { PlayerStumble(e); }
            return false;
        }

        /// <summary>Postfiks CanPlayerWorkshopProduceThisCycle (gra sama policzyla koszt wsadu z polki miasta i utarg cyklu): 174b.3 dla warsztatu gracza - ta
        /// sama regula co TryStart notabla. Gdy linia bierze rude z POLKI miasta (koszt wsadu > 0; wsad z magazynu gracza ma koszt 0 i polki nie rusza), oferta
        /// strzelarzy jest wazna, po cyklu zostaloby na polce mniej rudy niz ich ladunki, a zysk cyklu na ladunek rudy (utarg - wsad; warsztat gracza nie ma
        /// plac od cyklu - placi stale utrzymanie) jest mniejszy niz oferta - cykl czeka (licznik "czeka na strzelarzy" warsztatow gracza).</summary>
        public static void PlayerGatePostfix(WorkshopType.Production __0, Workshop __1, int __2, int __3, ref bool __result)
        {
            if (!__result) return;
            try
            {
                var s = Settings.Current;
                if (s == null || !s.PlayerWorkshopsSameRule || !s.FletchersBidForOre || __2 <= 0 || __1 == null || __1.Settlement == null) return;
                var town = __1.Settlement.Town;
                if (town == null || town.Owner == null || town.Owner.ItemRoster == null || __0.Inputs == null) return;
                Resolve();
                if (_ore == null || _ore.ItemCategory == null) return;
                int oreIn = 0;
                foreach (var i in __0.Inputs) if (i.Item1 == _ore.ItemCategory) oreIn += Math.Max(0, i.Item2);
                if (oreIn <= 0) return;
                float offer; int loads;
                if (!TownFletchers.OreOffer(town, out offer, out loads)) return;
                if (Available(town.Owner.ItemRoster, _ore) - oreIn >= loads) return;
                float mine = (float)(__3 - __2) / oreIn;
                if (offer <= mine) return;
                __result = false;
                RollDay();
                _plHeld++;
                TownFletchers.NoteHeld(town);
                MaterialOrders.NoteMissMask(town, 1, false);   // jak u notabli: sygnal zamowienia rudy, bez listy miast z cyklami "brak rudy"
            }
            catch (Exception e) { PlayerStumble(e); }
        }

        internal static void ApplyAll(Harmony h)
        {
            try
            {
                var m = AccessTools.Method(typeof(WorkshopsCampaignBehavior), "TickOneProductionCycleForNotableWorkshop");
                if (m == null) { Log.Info("WorkshopLaw: brak TickOneProductionCycleForNotableWorkshop - warsztaty vanilla."); return; }
                h.Patch(m, prefix: new HarmonyMethod(typeof(WorkshopLaw), nameof(CyclePrefix)));
                // poprawka 174b (recenzja): warsztaty gracza - ta sama regula (wylacznik PlayerWorkshopsSameRule w samych latkach)
                bool plCyc = false, plGate = false;
                try
                {
                    var mp = AccessTools.Method(typeof(WorkshopsCampaignBehavior), "TickOneProductionCycleForPlayerWorkshop");
                    if (mp != null) { h.Patch(mp, prefix: new HarmonyMethod(typeof(WorkshopLaw), nameof(PlayerCyclePrefix))); plCyc = true; }
                    var mg = AccessTools.Method(typeof(WorkshopsCampaignBehavior), "CanPlayerWorkshopProduceThisCycle");
                    if (mg != null && mg.GetParameters().Length >= 4 && mg.GetParameters()[2].ParameterType == typeof(int) && mg.GetParameters()[3].ParameterType == typeof(int))
                    { h.Patch(mg, postfix: new HarmonyMethod(typeof(WorkshopLaw), nameof(PlayerGatePostfix))); plGate = true; }
                }
                catch (Exception e) { Log.Error("WorkshopLaw.ApplyAll(warsztaty gracza)", e); }
                Log.Info("WorkshopLaw: warsztaty gracza (poprawka 174b, jedna regula) - linie bez wsadu " + (plCyc ? "wpiete" : "BRAK TickOneProductionCycleForPlayerWorkshop")
                         + ", ruda dla strzelarzy " + (plGate ? "wpieta" : "BRAK CanPlayerWorkshopProduceThisCycle") + "; " + (Settings.Current != null && Settings.Current.PlayerWorkshopsSameRule ? "CZYNNE" : "wylaczone w MCM (jak w grze)")
                         + " | 305b linie broni/zbroi z wsadem jako firma (Player Arms As Firm): " + (Settings.Current != null && Settings.Current.PlayerArmsAsFirm ? "TAK" : "NIE") + ", wpiete " + (plCyc ? "1/1" : "0/1") + ".");
                var ri = AccessTools.Method(typeof(WorkshopsCampaignBehavior), "GetRandomItemAux");
                if (ri != null) h.Patch(ri, postfix: new HarmonyMethod(typeof(WorkshopLaw), nameof(RandomItemPostfix)));
                Log.Info("WorkshopLaw: koniec surowcow z niczego - rzemieslnicy bez wsadu " + (Settings.Current != null && Settings.Current.WorkshopNoFreeRaw ? "ZABLOKOWANI" : "wolni (MCM)")
                         + ", losowanie sztabek/wegla " + (ri != null ? "wpiete" : "BRAK GetRandomItemAux") + ".");
                Log.Info("WorkshopLaw: warsztaty uzbrojenia jako firmy " + (On ? "CZYNNE" : "wylaczone w MCM") + ".");
            }
            catch (Exception e) { Log.Error("WorkshopLaw.ApplyAll", e); }
        }
    }
}
