using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// WYCENA UZBROJENIA (Jeff 04.10, "zbuduj pelny system" - docs/MODEL-MATERIALOW.md, kroki 2-4).
    /// Cena w miescie = Podstawa x Wskaznik surowcow x Wskaznik oczekiwan(w popycie) x Wskaznik polki.
    /// Ten plik liczy Podstawe, Wskaznik surowcow i premie wojenne; polka zyje w SupplyDemand.
    ///
    /// KOSZT WYKUCIA KONKRETNEJ SZTUKI (Jeff: "nie tylko cena za tier - dwie zbroje t6 roznia sie
    /// waga i pancerzem"): metal = waga x udzial metalu (wedle typu i MaterialType) x 1.4 strat kucia,
    /// gatunek wedle tieru (t1-2 zelazo kute ... t5-6 stal szlachetna), wegiel 1 szt. na kg metalu,
    /// skora/len/drewno wedle typu, praca w dniach (tabela wedle typu i tieru, kolczuga 5 dni/kg,
    /// plyta 1.5 dnia/kg) x jakosc (Effectiveness sztuki / mediana jej typu i tieru, 0.6-1.8),
    /// stawka warsztatu SmithDayWage, zysk SmithProfitPercent. Ceny surowcow = Value (po MaterialLaw).
    ///
    /// PODSTAWA (suwak ArmsPriceBand): cena z gry przycieta do [koszt / B, koszt x B]; B=1 = cena
    /// z kosztu (opcja 2), B=2 = opcja 3. UNIKATY (NotMerchandise albo straz bitewna CrashScribe:
    /// unikaty/lore) - bez przyciecia: ich cena to prestiz, nie metal (Jeff: "Ramsay plyta moze byc
    /// tylko jedna, nikt jej nie bedzie kul").
    ///
    /// WSKAZNIK SUROWCOW (koszt odtworzenia, Jeff: "rynek dziala z wyprzedzeniem"): raz dziennie dla
    /// kazdego miasta lokalne ceny rudy, drewna, skory i lnu / ich Value (vanilla rynek 0.1-10),
    /// metal = 0.3 ruda + 0.7 drewno (wegiel robi koszt zelaza); sztuka dostaje srednia wazona swoich
    /// skladnikow; dochodzi plynnie (MaterialIndexInertia dziennie). Zamek bierze najblizsze miasto.
    ///
    /// OCZEKIWANIA WOJENNE (Jeff: "jak wybucha wojna, ceny ida w gore, bo wiedza, ze zaraz beda
    /// kupowac bron"): przy wypowiedzeniu wojny obie strony dostaja premie popytu WarExpectationBase
    /// x (sila wroga / sila wlasna, 0.5-2), wygasa wykladniczo w WarExpectationDays; prawdziwe zakupy
    /// armii (AiGear) ja potwierdzaja albo nie. Premia zyje w pamieci sesji (po wczytaniu od zera).
    /// </summary>
    internal static class ArmsPricing
    {
        internal static void ClearCostCache() { _cost.Clear(); }   // wpis 87 (audyt pkt 11c): przyklady z Build liczone przed cenami historycznymi
        /// <summary>E8/K (255): projekt zlecenia kowalskiego wyceniony raz (HistoricalPrices.PriceDesign) nie zostaje w pamieci kosztu i unikatow - zlecen przybywa kilkanascie na dobe.</summary>
        internal static void Forget(ItemObject it) { if (it == null) return; _cost.Remove(it); _unique.Remove(it); }

        internal static void Reset() { _cost.Clear(); _effMedian.Clear(); _idx.Clear(); _nearestTown.Clear(); _war.Clear(); _unique.Clear(); _built = false; _ore = _wood = _leather = _linen = null; _helmK = -1f; _helmKn = 0; }
        internal sealed class Cost
        {
            public float Metal, Charcoal, Leather, Linen, Wood, Special, Labor, Total;
            // ilosci fizyczne - dla warsztatow (WorkshopLaw): kg metalu danego gatunku, skory, lnu, drewna, dni pracy (z jakoscia)
            public float MetalKg, LeatherKg, LinenKg, WoodKg, Days; public CraftingMaterials Grade;
            // 321a: tier (Recipes.Grade) i waga do kosztu, z ktorych policzono ten rachunek - RefreshAfterFinalStats porownuje je z ostatecznymi
            public int Tier; public float Kg;
        }

        private static readonly Dictionary<ItemObject, Cost> _cost = new Dictionary<ItemObject, Cost>();
        private static readonly Dictionary<int, float> _effMedian = new Dictionary<int, float>();
        private static ItemObject _ore, _wood, _leather, _linen;
        private static bool _built;

        // indeksy surowcow per miasto: [ruda, drewno, skora, len]
        private static readonly Dictionary<Settlement, float[]> _idx = new Dictionary<Settlement, float[]>();
        private static readonly Dictionary<Settlement, Settlement> _nearestTown = new Dictionary<Settlement, Settlement>();
        // premia oczekiwan wojennych per frakcja
        private static readonly Dictionary<IFaction, float> _war = new Dictionary<IFaction, float>();

        private static readonly float[] DaysWeapon = { 1f, 2f, 3f, 5f, 8f, 12f };
        private static readonly float[] DaysPole = { 0.5f, 1f, 1.5f, 2.5f, 4f, 6f };
        private static readonly float[] DaysThrown = { 0.5f, 0.8f, 1f, 1.5f, 2f, 3f };
        private static readonly float[] DaysShield = { 1f, 1.5f, 2f, 3f, 4f, 5f };
        private static readonly float[] DaysBow = { 2f, 3f, 4f, 6f, 8f, 12f };
        // E8/C (253, PLAN 8.5f): luk dlugi kosztowal 12 d bialy i 18 d malowany (1341) - przy dniowce lukmistrza wedlug tieru to 1.5-2.5 dnia, nie 2-12 dni
        // (luk t6 wychodzil 159 d). t1-2 schodza razem z t3, inaczej luk t2 bylby drozszy od t3. Klucz HistBowDaysNew; wylaczony = DaysBow
        private static readonly float[] DaysBowWar = { 1.5f, 1.5f, 1.5f, 1.7f, 2f, 2.5f };
        private static readonly float[] DaysXbow = { 3f, 4f, 6f, 8f, 10f, 14f };
        // wpis 52: snop t6 nie 3x drozszy od t1 (12-16 d). sklad8-s S2: grot bodkin i grot plaski to ta sama robota - t1-4 jednakowo,
        // t5-6 (grot stalowany) +17% jak w 1341 (14 d za snop wobec 12 d, Close Rolls); dotad 0.30-0.50 (+67%)
        private static readonly float[] DaysAmmo = { 0.3f, 0.3f, 0.3f, 0.3f, 0.35f, 0.35f };
        // sklad8-s S2: grot kuty z preta traci glownie zgorzeline (15-25%), nie 40% jak blacha - sredni grot 14 g + 2.8 g straty (groty 10-20 g)
        private const float AmmoHeadLoss = 1.2f;
        // sklad8-s S2: rozrzut ceny snopa 12-16 d (+-15%) - jakosc strzal i beltow w dniach pracy najwyzej 1.15 (dotad 1.8: kolczan t6 7.2 dnia)
        private const float AmmoQualityMax = 1.15f;
        private static readonly float[] DaysCape = { 0.5f, 1f, 1.5f, 2f, 4f, 6f };

        internal static bool PricingOn { get { var s = Settings.Current; return s != null && s.ArmsCostPricingEnabled; } }

        // 321a: jedna regula tieru wyrobu - Recipes.Grade (1..6, ItemTiers.Tier1 == 0), ta sama co kwit kuzni i linia 319c
        private static int TierOf(ItemObject it) { return Recipes.Grade(it); }

        private static readonly Dictionary<ItemObject, bool> _unique = new Dictionary<ItemObject, bool>();
        internal static bool IsUnique(ItemObject it)
        {
            if (it == null) return false;
            bool u;
            if (_unique.TryGetValue(it, out u)) return u;     // straz CrashScribe przez refleksje - raz na przedmiot
            try { u = it.NotMerchandise || QuartermasterLaw.BarredInBattle(it) || (it.StringId != null && (RotUniques.Ids.Contains(it.StringId) || UniqueCanon.IsLimited(it.StringId))); } catch { u = false; }   // wpis 60: spis unikatow ROT (docs/ROT-UNIKATY.md); 616b: + UniqueCanon (aemon_*, lion_sword... - nagroda turniejowa PrizePostfix)
            _unique[it] = u;
            return u;
        }

        private static float KgPrice(ItemObject it)
        {
            if (it == null) return 0f;
            float w = it.Weight > 0.01f ? it.Weight : 1f;
            return it.Value / w;
        }

        /// <summary>sklad8-s S2: gatunek GROTU strzal i beltow - groty masowe z zelaza (Towton 1461, Holm Hill 1471: prawie bez stali, "ilosc ponad
        /// jakosc" - Starley i Cubitt, Historical Metallurgy 48), t5-6 grot stalowany = zelazo ze stalowym ostrzem (70% zelaza x 2.5 d/kg + 30% stali
        /// x 6 d/kg = ok. 3.5 d/kg = Iron3). Dotad jak bron i zbroja (t4 Iron4, t5-6 Iron5 - stal szlachetna: 2x rudy). Tylko Arrows/Bolts;
        /// bron miotana (Thrown), bron i zbroja - GradeFor bez zmian.</summary>
        private static CraftingMaterials AmmoGrade(ItemObject it, int tier)
        {
            // 319c (Jeff 02.11 "6 tier strzal powinien castle-forged miec groty, 5 tier poziom nizej etc."): grot wedlug tieru jak bron (GradeFor):
            // t1-2 Iron2, t3 Iron3, t4 Iron4, t5 Iron5, t6 Iron6 (z Tier6CastleSteel). Pociski balisty (ballista_c_projectile*) zostaja przy S2 -
            // 17 sztab stali zamkowej na serie bez potrzeby. Wylaczone AmmoHeadsByTier = regula S2 (t1-4 Iron2, t5-6 Iron3). Cache CostOf - po wczytaniu.
            var s = Settings.Current;
            if (s != null && s.AmmoHeadsByTier && !IsSiegeAmmo(it)) return GradeFor(tier);
            return tier <= 4 ? CraftingMaterials.Iron2 : CraftingMaterials.Iron3;
        }

        internal static bool IsSiegeAmmo(ItemObject it)
        {
            try { return it != null && it.StringId != null && it.StringId.IndexOf("ballista", StringComparison.OrdinalIgnoreCase) >= 0; } catch { return false; }
        }

        private static bool ArrowsOrBolts(ItemObject it)
        {
            return it != null && (it.ItemType == ItemObject.ItemTypeEnum.Arrows || it.ItemType == ItemObject.ItemTypeEnum.Bolts);
        }

        private static CraftingMaterials GradeFor(int tier)
        {
            switch (tier)
            {
                case 1: case 2: return CraftingMaterials.Iron2;
                case 3: return CraftingMaterials.Iron3;
                case 4: return CraftingMaterials.Iron4;
                case 5: return CraftingMaterials.Iron5;
                // 177-1 (Jeff 09.10, 24a): t6 = stal zamkowa (Iron6), jak w kuzni gracza (Recipes.IronForTier) - jedna regula tieru 6 dla warsztatow,
                // napraw i wyceny; wylaczone Tier6CastleSteel - stara regula (t6 ze stali szlachetnej). Cache CostOf - zmiana dopiero po wczytaniu.
                default: return Settings.Current != null && Settings.Current.Tier6CastleSteel ? CraftingMaterials.Iron6 : CraftingMaterials.Iron5;
            }
        }

        /// <summary>E8/C (253, PLAN 8.5d, regula R7 "jedna wycena"): WAGA DO KOSZTU. Rzad konski ROT ma wagi spoza swiata (bardy 140-145 kg, "siodla" 100 kg,
        /// kropierze 80 kg) przy pancerzu 20-88 - liczony jak 140 kg plyty dawal barde t6 za 11 522 d i siodlo za 1 626 d (historia: siodlo 24-60, barda 480-2 400).
        /// Uprzaz liczymy z wagi prawdziwej: min(waga gry, max(3 kg, HarnessKgPerArmor x pancerz konia)) - sztuki o rozsadnej wadze zostaja przy swojej. Ta sama liczba
        /// w wartosci (Compute -> HistCost), w warsztacie (WorkshopLaw.Needs z CostOf), w kwicie kuzni gracza (Recipes.BuildRecipe), w przetopie (z kwitu)
        /// i w materiale naprawy (MendMaterial z CostOf). Waga sztuki w ekwipunku bez zmian. Inne typy i klucz 0 - waga gry.</summary>
        internal static float CostWeight(ItemObject it)
        {
            if (it == null) return 0f;
            float w = it.Weight;
            try
            {
                var s = Settings.Current;
                if (s != null && it.ItemType == ItemObject.ItemTypeEnum.HeadArmor) return HelmCostWeight(it, w, s);   // N9 (noc 16.10): helm plytowy z pancerza glowy
                if (s == null || s.HarnessKgPerArmor <= 0f || it.ItemType != ItemObject.ItemTypeEnum.HorseHarness || it.ArmorComponent == null) return w;
                // 419: lader plytowy ROT z sufitem pancerza liczy koszt z wartosci sprzed sufitu (HorseBarding419.BookBody) - wycena bez zmian
                float real = Math.Max(3f, s.HarnessKgPerArmor * Math.Max(0, HorseBarding419.BookBody(it, it.ArmorComponent.BodyArmor)));
                return Math.Min(w, real);
            }
            catch { return w; }
        }

        // ------------------------------------------------------------ N9 (noc 16.10, audyt ekonomii 15.10 rozdz. 3.1 "helmy"): jedna regula helmu plytowego
        // Dotad helm plytowy t1-3 szedl wzorem napiersnika (dni = 1.5 x waga + tier), a t4-6 regula E8/C (waga x HelmDaysPerKg + 0.5 x (t - 3)) - helm t3 (mediana
        // 58 d) wychodzil drozszy od t4 (40 d; linia "Cennik (E8/C)" 15.10). Teraz (klucz HelmOneRule): (1) ta sama regula dni dla kazdego tieru, czlon tieru
        // 0.5 x max(0, t - 3); (2) waga do kosztu = min(waga gry, max(0.5 kg, k x pancerz glowy)), k = mediana (waga / pancerz glowy) wszystkich helmow
        // plytowych swiata (liczona raz na sesje; RBM i ROT maja rozne skale pancerza, wiec stala w kg na punkt bylaby zla dla jednej z nich) - helm ciezki jak na
        // swoja ochrone liczy sie jak typowy, lzejszy zostaje przy swojej wadze (jak uprzaz E8/C). Ta sama waga w wartosci, warsztacie, kwicie kuzni gracza,
        // przetopie i naprawie (R7 "jedna wycena"). Wylaczony klucz albo HelmDaysPerKg 0 - jak dotad. _oldHelm: rachunek "przed" do linii startu (NightEcon).
        private static float _helmK = -1f;
        private static int _helmKn;
        [ThreadStatic] private static bool _oldHelm;

        private static bool HelmRuleOn(Settings s) { return s != null && s.HelmOneRule && s.HelmDaysPerKg > 0f && !_oldHelm; }

        private static bool PlateHelm(ItemObject it)
        {
            return it != null && it.ItemType == ItemObject.ItemTypeEnum.HeadArmor && it.ArmorComponent != null && it.ArmorComponent.MaterialType == ArmorComponent.ArmorMaterialTypes.Plate;
        }

        /// <summary>k helmu: mediana (waga / pancerz glowy) helmow plytowych swiata (waga > 0.05 kg, pancerz > 0); raz na sesje (Build, Reset), 0 - brak danych.</summary>
        internal static float HelmKgPerArmor()
        {
            if (_helmK >= 0f) return _helmK;
            var l = new List<float>();
            try
            {
                foreach (var it in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    try
                    {
                        if (!PlateHelm(it) || it.Weight <= 0.05f || it.ArmorComponent.HeadArmor <= 0) continue;
                        l.Add(it.Weight / RotData418.BookHead(it, it.ArmorComponent.HeadArmor));   // 418-p: dany_hair z pancerza sprzed 418 (mediana jak dotad)
                    }
                    catch { }
                }
            }
            catch { }
            l.Sort();
            _helmKn = l.Count;
            _helmK = l.Count > 0 ? l[l.Count / 2] : 0f;
            return _helmK;
        }

        internal static int HelmKCount { get { return _helmKn; } }

        private static float HelmCostWeight(ItemObject it, float w, Settings s)
        {
            if (!HelmRuleOn(s) || !PlateHelm(it)) return w;
            int h = RotData418.BookHead(it, it.ArmorComponent.HeadArmor);   // 418-p: dany_hair z pancerza sprzed 418
            float k = HelmKgPerArmor();
            if (h <= 0 || !(k > 0f)) return w;
            return Math.Min(w, Math.Max(0.5f, k * h));
        }

        /// <summary>N9: koszt sztuki wedlug starej reguly helmu (przed N9) - bez pamieci kosztu; tylko do linii startu (tabela przed / po).</summary>
        internal static Cost ComputeOldHelm(ItemObject it)
        {
            _oldHelm = true;
            try { return Compute(it); }
            finally { _oldHelm = false; }
        }

        private static int Stack(ItemObject it)
        {
            try { var w = it.PrimaryWeapon; return w != null && w.MaxDataValue > 0 ? w.MaxDataValue : 1; } catch { return 1; }
        }

        // ------------------------------------------------------------ koszt wykucia
        internal static void Build()
        {
            try
            {
                _cost.Clear(); _effMedian.Clear(); _unique.Clear();
                _helmK = -1f; _helmKn = 0;   // N9: k helmu od nowa (definicje przedmiotow tej sesji)
                _ore = MBObjectManager.Instance.GetObject<ItemObject>("iron");
                _wood = MBObjectManager.Instance.GetObject<ItemObject>("hardwood");
                _leather = MBObjectManager.Instance.GetObject<ItemObject>("leather");
                _linen = MBObjectManager.Instance.GetObject<ItemObject>("linen");
                var lists = new Dictionary<int, List<float>>();
                foreach (var it in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (it == null || !SupplyDemand.Equipmentish(it) || it.ItemType == ItemObject.ItemTypeEnum.Horse) continue;
                    int k = (int)it.ItemType * 10 + TierOf(it);
                    List<float> l;
                    if (!lists.TryGetValue(k, out l)) lists[k] = l = new List<float>();
                    if (it.Effectiveness > 0f) l.Add(it.Effectiveness);
                }
                foreach (var kv in lists)
                {
                    if (kv.Value.Count == 0) continue;
                    kv.Value.Sort();
                    _effMedian[kv.Key] = kv.Value[kv.Value.Count / 2];
                }
                _built = true;
                // przyklad do logu: kilka sztuk z ich kosztem i podstawa
                var s = Settings.Current;
                var sample = new List<string>();
                foreach (var id in new[] { "ramsay_armor", "sturgian_fortified_armor", "casterly_heavy_helm", "battania_sword_5_t5", "stark_boots_1" })
                {
                    var it = MBObjectManager.Instance.GetObject<ItemObject>(id);
                    if (it == null) continue;
                    var c = CostOf(it);
                    sample.Add(id + " (" + it.ItemType + " t" + TierOf(it) + ", " + it.Weight.ToString("0.0") + " kg): wartosc " + it.Value
                               + ", koszt wykucia " + (c != null ? (int)c.Total : 0) + ", podstawa " + (int)BaseOf(it) + (IsUnique(it) ? " (UNIKAT - prestiz)" : ""));
                }
                Log.Info("ArmsPricing: wycena uzbrojenia " + (PricingOn ? "CZYNNA" : "wylaczona") + " - bezpiecznik x" + s.ArmsPriceBand.ToString("0.0")
                         + ", praca " + s.SmithDayWage + "/dzien, zysk " + s.SmithProfitPercent + "%. Przyklady: " + string.Join("; ", sample.ToArray()));
                // C5 (Jeff 14.10): czas kucia gracza wedlug dni kowala - te same sztuki
                try
                {
                    var ex = new List<ItemObject>();
                    foreach (var id in new[] { "ramsay_armor", "sturgian_fortified_armor", "casterly_heavy_helm", "battania_sword_5_t5", "stark_boots_1" })
                        ex.Add(MBObjectManager.Instance.GetObject<ItemObject>(id));
                    Log.Info(ForgeClock.Examples(ex));
                }
                catch (Exception e) { Log.Error("ArmsPricing.Build(C5)", e); }
            }
            catch (Exception e) { Log.Error("ArmsPricing.Build", e); }
        }

        /// <summary>321a (Jeff 03.11: "Ravens Teeth strzaly biora zwykle zelazo a inne strzaly forged steel"): pamiec kosztu napelnia sie w NASZYM
        /// OnSessionLaunched (HistoricalPrices.Apply, StartStock, ColdStart, linie startu), a ROT przy RBM (ROTRBMCompatibility.ModifyBowsAndArrows,
        /// tez OnSessionLaunched, po nas) przepisuje potem statystyki i wage swoich lukow i strzal - ItemObject.Tier gra liczy NA ZYWO z tych statystyk
        /// (ItemValueModel.CalculateTier), wiec ravens_teeth_arrows ma t6, a rachunek w pamieci zostal z t1 (grot Iron2, waga sprzed zmiany) do konca
        /// sesji: kwit kuzni (Recipes.MassKg - c.Grade), warsztaty (WorkshopLaw.Needs), naprawy (MendMaterial). Jedna regula: rachunek liczony z tieru
        /// i wagi OSTATECZNYCH - w OnAfterSessionLaunched (po OnSessionLaunched wszystkich modow) zdejmujemy z pamieci kazdy rachunek, ktorego tier
        /// albo waga do kosztu nie zgadza sie z dzisiejszymi; nastepne CostOf liczy go od nowa. Zwraca opis zdjetych (do linii startu).</summary>
        internal static List<string> RefreshAfterFinalStats(out int checkedN)
        {
            var res = new List<string>();
            checkedN = 0;
            try
            {
                var stale = new List<KeyValuePair<ItemObject, Cost>>();
                foreach (var kv in _cost)
                {
                    if (kv.Key == null || kv.Value == null) continue;
                    checkedN++;
                    int t = TierOf(kv.Key);
                    float w = Math.Max(0.01f, CostWeight(kv.Key));
                    if (t != kv.Value.Tier || Math.Abs(w - kv.Value.Kg) > 0.0005f) stale.Add(kv);
                }
                foreach (var kv in stale)
                {
                    _cost.Remove(kv.Key);
                    var n = CostOf(kv.Key);
                    res.Add(kv.Key.StringId + " t" + kv.Value.Tier + "->t" + (n != null ? n.Tier : TierOf(kv.Key))
                            + (kv.Value.MetalKg > 0f || (n != null && n.MetalKg > 0f) ? " " + kv.Value.Grade + "->" + (n != null ? n.Grade.ToString() : "-") : "")
                            + " " + kv.Value.Kg.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "->"
                            + (n != null ? n.Kg.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) : "-") + " kg");
                }
            }
            catch (Exception e) { Log.Error("ArmsPricing.RefreshAfterFinalStats", e); }
            return res;
        }

        /// <summary>321a: rachunek w pamieci kosztu liczony z innego tieru niz dzisiejszy (Recipes.Grade); brak rachunku - false. Tylko do linii startu.</summary>
        internal static bool CachedTierDiffers(ItemObject it)
        {
            Cost c;
            return it != null && _cost.TryGetValue(it, out c) && c != null && c.Tier != TierOf(it);
        }

        internal static Cost CostOf(ItemObject it)
        {
            if (it == null) return null;
            Cost c;
            if (_cost.TryGetValue(it, out c)) return c;
            c = Compute(it);
            _cost[it] = c;
            return c;
        }

        private static Cost Compute(ItemObject it)
        {
            var s = Settings.Current;
            var c = new Cost();
            try
            {
                int t = TierOf(it);
                float w = Math.Max(0.01f, CostWeight(it));   // E8/C: uprzaz z wagi prawdziwej, reszta - waga gry
                bool ammo = ArrowsOrBolts(it);
                var grade = ammo ? AmmoGrade(it, t) : GradeFor(t);   // 319c: grot strzaly wedlug tieru jak bron (balista i wylaczone AmmoHeadsByTier - S2), reszta jak dotad
                var metalItem = Recipes.MaterialItem(grade);
                var charItem = Recipes.MaterialItem(CraftingMaterials.Charcoal);
                float metalKg = 0f, leatherKg = 0f, linenKg = 0f, woodKg = 0f, days = 0f, special = 0f;
                var mat = it.ArmorComponent != null ? it.ArmorComponent.MaterialType : ArmorComponent.ArmorMaterialTypes.None;
                switch (it.ItemType)
                {
                    case ItemObject.ItemTypeEnum.HeadArmor:
                    case ItemObject.ItemTypeEnum.BodyArmor:
                    case ItemObject.ItemTypeEnum.LegArmor:
                    case ItemObject.ItemTypeEnum.HandArmor:
                    case ItemObject.ItemTypeEnum.HorseHarness:
                        if (mat == ArmorComponent.ArmorMaterialTypes.Plate) { metalKg = w * 0.9f * 1.4f; linenKg = w * 0.1f; days = t > 3 ? w * (1.5f + 1.0f * (t - 3)) + t : w * 1.5f + t; }   // wpis 52: pelna zbroja t6 16 L (1374) - wyzsze tiery to praca hartowania i dopasowania
                        else if (mat == ArmorComponent.ArmorMaterialTypes.Chainmail) { metalKg = w * 0.9f * 1.4f; linenKg = w * 0.1f; days = w * 5f; }
                        else if (mat == ArmorComponent.ArmorMaterialTypes.Leather) { leatherKg = w * 0.85f * 1.2f; metalKg = w * 0.15f * 1.4f; days = w * 1f + t; }
                        else { linenKg = w * 1.1f; days = w * 0.7f + t * 0.5f; }
                        break;
                    case ItemObject.ItemTypeEnum.Cape:
                        linenKg = w * 1.1f; days = DaysCape[t - 1];
                        if (t >= 5) { leatherKg = w * 0.5f; }                 // futro na lepszych plaszczach
                        break;
                    case ItemObject.ItemTypeEnum.OneHandedWeapon:
                        metalKg = w * 0.85f * 1.4f; woodKg = w * 0.15f; days = DaysWeapon[t - 1]; break;
                    case ItemObject.ItemTypeEnum.TwoHandedWeapon:
                        metalKg = w * 0.85f * 1.4f; woodKg = w * 0.15f; days = DaysWeapon[t - 1] * 1.3f; break;
                    case ItemObject.ItemTypeEnum.Polearm:
                        metalKg = w * 0.35f * 1.4f; woodKg = w * 0.65f * 1.5f; days = DaysPole[t - 1]; break;
                    case ItemObject.ItemTypeEnum.Thrown:
                        { int n = Stack(it); metalKg = w * n * 0.3f * 1.4f; woodKg = w * n * 0.7f * 1.5f; days = DaysThrown[t - 1]; }
                        break;
                    case ItemObject.ItemTypeEnum.Shield:
                        metalKg = w * 0.1f * 1.4f; woodKg = w * 0.8f * 1.5f; leatherKg = w * 0.1f; days = DaysShield[t - 1]; break;
                    case ItemObject.ItemTypeEnum.Bow:
                        woodKg = w * 2f; special = 20f * t; days = DaysBow[t - 1]; break;
                    case ItemObject.ItemTypeEnum.Crossbow:
                        metalKg = w * 0.3f * 1.4f; woodKg = w * 0.7f * 1.5f; days = DaysXbow[t - 1]; break;
                    case ItemObject.ItemTypeEnum.Arrows:
                    case ItemObject.ItemTypeEnum.Bolts:
                        { int n = Stack(it); metalKg = w * n * 0.15f * AmmoHeadLoss; woodKg = w * n * 0.85f * 1.5f; days = DaysAmmo[t - 1]; }   // sklad8-s S2: strata kucia grotu 1.2 (dotad 1.4)
                        break;
                    default:
                        return null;
                }
                // E8/C (253, PLAN 8.5e-f): helm plytowy t4-6 - dni z wagi i pol dnia za kazdy tier ponad trzeci (dotad wzor napiersnika: helm t5 2.4 kg = 13.4 dnia
                // mistrza = 176 d przy bascinecie za 48 d); luki - tabela DaysBowWar. Metal, len i drewno bez zmian
                // N9 (noc 16.10, HelmOneRule): ta sama regula dla helmow plytowych WSZYSTKICH tierow (czlon tieru od zera do t3), w - waga do kosztu (CostWeight)
                if (it.ItemType == ItemObject.ItemTypeEnum.HeadArmor && mat == ArmorComponent.ArmorMaterialTypes.Plate && s.HelmDaysPerKg > 0f && (t >= 4 || HelmRuleOn(s)))
                    days = w * s.HelmDaysPerKg + 0.5f * Math.Max(0, t - 3);
                else if (it.ItemType == ItemObject.ItemTypeEnum.Bow && s.HistBowDaysNew)
                    days = DaysBowWar[t - 1];
                // jakosc konkretnej sztuki wzgledem jej typu i tieru (Jeff: pancerz, jaki daje)
                float q = 1f;
                float med;
                if (it.Effectiveness > 0f && _effMedian.TryGetValue((int)it.ItemType * 10 + t, out med) && med > 0f)
                    q = MBMath.ClampFloat(it.Effectiveness / med, 0.6f, ammo ? AmmoQualityMax : 1.8f);   // sklad8-s S2: strzaly i belty do 1.15
                c.Metal = metalKg * KgPrice(metalItem);
                // ~0.5 kg wegla na kg metalu po cenie kg wegla; N2 (noc 16.10): z prawdziwej wagi bryly - dotad "Value x 2 x 0.5" zakladalo bryle 0.5 kg
                // (przy 0.5 kg wynik ten sam; przy 5 kg cena za kg = Value / 5). Przy cenach historycznych koszt sztuki liczy HistCost (FuelPerMetalKg), nie to pole
                c.Charcoal = metalKg * (charItem != null ? 0.5f * KgPrice(charItem) : 9f);
                c.Leather = leatherKg * KgPrice(_leather);
                c.Linen = linenKg * KgPrice(_linen);
                c.Wood = woodKg * KgPrice(_wood);
                c.Special = special;
                c.MetalKg = metalKg; c.LeatherKg = leatherKg; c.LinenKg = linenKg; c.WoodKg = woodKg; c.Days = days * q; c.Grade = grade;
                c.Tier = t; c.Kg = w;   // 321a
                c.Labor = days * q * Math.Max(0f, s.SmithDayWage);
                float raw = c.Metal + c.Charcoal + c.Leather + c.Linen + c.Wood + c.Special + c.Labor;
                c.Total = raw * (1f + Math.Max(0f, s.SmithProfitPercent) / 100f);
            }
            catch { return null; }
            return c;
        }

        /// <summary>174.1: jakosc sztuki wzgledem mediany skutecznosci jej typu i tieru (q w dniach pracy, 0.6-1.8; 1 - brak danych). Tylko odczyt (log).</summary>
        internal static float QualityOf(ItemObject it)
        {
            try
            {
                if (it == null) return 1f;
                int t = TierOf(it); float med;
                if (it.Effectiveness > 0f && _effMedian.TryGetValue((int)it.ItemType * 10 + t, out med) && med > 0f) return MBMath.ClampFloat(it.Effectiveness / med, 0.6f, ArrowsOrBolts(it) ? AmmoQualityMax : 1.8f);   // sklad8-s S2: jak w Compute
            }
            catch { }
            return 1f;
        }

        /// <summary>Podstawa ceny: wartosc z gry w granicach bezpiecznika, unikaty bez granic.</summary>
        internal static float BaseOf(ItemObject it)
        {
            if (it == null) return 0f;
            float v = it.Value;
            if (HistoricalPrices.On) return v;   // wartosc historyczna (HistoricalPrices) juz jest kosztem - bez widelek w skali gry
            if (!PricingOn || IsUnique(it) || it.ItemType == ItemObject.ItemTypeEnum.Horse) return v;
            var c = CostOf(it);
            if (c == null || c.Total <= 0f) return v;
            float b = Settings.Current.ArmsPriceBand;
            if (b <= 1.001f) return c.Total;
            return MBMath.ClampFloat(v, c.Total / b, c.Total * b);
        }

        // ------------------------------------------------------------ wskaznik surowcow
        private static float LocalRatio(Settlement town, ItemObject it)
        {
            try
            {
                if (town == null || town.Town == null || it == null || it.Value <= 0) return 1f;
                int p = town.Town.MarketData.GetPrice(it, null, false, null);
                var s = Settings.Current;   // surowiec drozszy niz x2 jedzie z sasiedniego miasta - transport ogranicza roznice (Jeff 04.10: skora x5 = garb bandyty za 20 tys.)
                return MBMath.ClampFloat(p / (float)it.Value, Math.Max(0.05f, s.MaterialRatioMin), Math.Max(s.MaterialRatioMin, s.MaterialRatioMax));
            }
            catch { return 1f; }
        }

        private static Settlement MarketOf(Settlement st)
        {
            if (st == null) return null;
            if (st.IsTown) return st;
            Settlement t;
            if (_nearestTown.TryGetValue(st, out t)) return t;
            float best = float.MaxValue;
            var pos = st.GetPosition2D;
            foreach (var x in Settlement.All)
            {
                if (x == null || !x.IsTown) continue;
                float d = pos.Distance(x.GetPosition2D);
                if (d < best) { best = d; t = x; }
            }
            _nearestTown[st] = t;
            return t;
        }

        /// <summary>Codzienny przelicznik: indeksy surowcow per miasto (z bezwladnoscia), wygaszanie premii wojennych, spis.</summary>
        internal static void Daily()
        {
            try
            {
                var s = Settings.Current;
                if (!_built) Build();
                float inertia = MBMath.ClampFloat(s.MaterialIndexInertia, 0.01f, 1f);
                if (s.MaterialIndexEnabled)
                {
                    foreach (var st in Settlement.All)
                    {
                        if (st == null || !st.IsTown) continue;
                        var target = new[] { LocalRatio(st, _ore), LocalRatio(st, _wood), LocalRatio(st, _leather), LocalRatio(st, _linen) };
                        float[] cur;
                        if (!_idx.TryGetValue(st, out cur)) { _idx[st] = target; continue; }
                        for (int i = 0; i < 4; i++) cur[i] += (target[i] - cur[i]) * inertia;
                    }
                }
                // premie wojenne gasna
                float days = Math.Max(1f, s.WarExpectationDays);
                var keys = new List<IFaction>(_war.Keys);
                foreach (var f in keys)
                {
                    float v = _war[f] * (1f - 1f / days);
                    if (v < 0.01f) _war.Remove(f); else _war[f] = v;
                }
                Census();
            }
            catch (Exception e) { Log.Error("ArmsPricing.Daily", e); }
        }

        /// <summary>Wskaznik surowcow konkretnej sztuki w osadzie (1 = ceny normalne).</summary>
        internal static float MaterialIndex(Settlement st, ItemObject it)
        {
            try
            {
                var s = Settings.Current;
                if (!s.MaterialIndexEnabled) return 1f;
                var m = MarketOf(st);
                float[] ix;
                if (m == null || !_idx.TryGetValue(m, out ix)) return 1f;
                var c = CostOf(it);
                if (c == null) return 1f;
                float raw = c.Metal + c.Charcoal + c.Leather + c.Linen + c.Wood + c.Special + c.Labor;
                if (raw <= 0f) return 1f;
                float metalIdx = 0.3f * ix[0] + 0.7f * ix[1];
                float now = c.Metal * metalIdx + c.Charcoal * ix[1] + c.Leather * ix[2] + c.Linen * ix[3] + c.Wood * ix[1] + c.Special + c.Labor;
                return MBMath.ClampFloat(now / raw, Math.Max(0.05f, s.MaterialIndexMin), Math.Max(s.MaterialIndexMin, s.MaterialIndexMax));
            }
            catch { return 1f; }
        }

        /// <summary>Laczny mnoznik ceny w osadzie wzgledem Value: podstawa x surowce (bez polki).</summary>
        internal static float Multiplier(Settlement st, ItemObject it)
        {
            try
            {
                if (it == null || it.Value <= 0) return 1f;
                if (it.ItemType == ItemObject.ItemTypeEnum.Horse) return 1f;
                float m = 1f;
                if (PricingOn) m *= BaseOf(it) / it.Value;
                if (!IsUnique(it)) m *= MaterialIndex(st, it);   // prestiz nie zalezy od ceny rudy
                return MBMath.ClampFloat(m, 0.02f, 50f);
            }
            catch { return 1f; }
        }

        // ------------------------------------------------------------ oczekiwania wojenne
        internal static void OnWarDeclared(IFaction a, IFaction b, DeclareWarAction.DeclareWarDetail detail)
        {
            try
            {
                var s = Settings.Current;
                if (s == null || !s.WarExpectationEnabled) return;
                if (a == null || b == null || a.IsBanditFaction || b.IsBanditFaction) return;
                Bump(a, b, s); Bump(b, a, s);
            }
            catch (Exception e) { Log.Error("ArmsPricing.OnWarDeclared", e); }
        }

        private static void Bump(IFaction own, IFaction enemy, Settings s)
        {
            float ratio = MBMath.ClampFloat(enemy.CurrentTotalStrength / Math.Max(1f, own.CurrentTotalStrength), 0.5f, 2f);
            float add = Math.Max(0f, s.WarExpectationBase) * ratio;
            float cur; _war.TryGetValue(own, out cur);
            _war[own] = Math.Min(3f, cur + add);
            Log.Info("ArmsPricing: wojna " + own.Name + " z " + enemy.Name + " - kupcy oczekuja zakupow broni: premia popytu +"
                     + (add * 100f).ToString("0") + "% (sila wroga/wlasna " + ratio.ToString("0.00") + "), razem " + (_war[own] * 100f).ToString("0") + "%.");
        }

        internal static float WarPremium(IFaction f)
        {
            float v;
            return f != null && _war.TryGetValue(f, out v) ? v : 0f;
        }

        /// <summary>E8/R (254, PLAN 8.5b): ile frakcji ma dzis premie oczekiwan wojennych i jaka najwyzsza (linia "Rynek i korona (E8/R)"; tylko odczyt).</summary>
        internal static int WarPremiumCount(out float max)
        {
            max = 0f;
            foreach (var kv in _war) if (kv.Value > max) max = kv.Value;
            return _war.Count;
        }

        // ------------------------------------------------------------ spis
        private static void Census()
        {
            try
            {
                var perType = new Dictionary<ItemObject.ItemTypeEnum, int>();
                int total = 0;
                foreach (var st in Settlement.All)
                {
                    if (st == null || (!st.IsTown && !st.IsCastle) || st.ItemRoster == null) continue;
                    var r = st.ItemRoster;
                    for (int i = 0; i < r.Count; i++)
                    {
                        var el = r.GetElementCopyAtIndex(i);
                        var it = el.EquipmentElement.Item;
                        if (el.Amount <= 0 || !SupplyDemand.Equipmentish(it)) continue;
                        int n; perType.TryGetValue(it.ItemType, out n); perType[it.ItemType] = n + el.Amount;
                        total += el.Amount;
                    }
                }
                var oreL = new List<float>(); var woodL = new List<float>(); var leaL = new List<float>(); var linL = new List<float>();
                foreach (var kv in _idx) { oreL.Add(kv.Value[0]); woodL.Add(kv.Value[1]); leaL.Add(kv.Value[2]); linL.Add(kv.Value[3]); }
                oreL.Sort(); woodL.Sort(); leaL.Sort(); linL.Sort();
                var parts = new List<string>();
                foreach (var kv in perType) parts.Add(kv.Key + " " + kv.Value);
                var wars = new List<string>();
                foreach (var kv in _war) wars.Add(kv.Key.Name + " +" + (kv.Value * 100f).ToString("0") + "%");
                // BILANS SUROWCOW (Jeff 04.10: "sprawdz, ile tego sie produkuje na swiecie i czy mamy dopasowane"):
                // zapasy surowcow kuzni na targach miast i liczba warsztatow kazdego typu
                var raw = new Dictionary<string, int>();
                var shops = new Dictionary<string, int>();
                foreach (var st in Settlement.All)
                {
                    if (st == null || !st.IsTown || st.Town == null || st.ItemRoster == null) continue;
                    foreach (var id in new[] { "iron", "hardwood", "charcoal", "ironIngot1", "ironIngot2", "ironIngot3", "ironIngot4", "ironIngot5", "ironIngot6", "leather", "hides", "linen", "flax", "wool", "meat" })
                    {
                        var it = MBObjectManager.Instance.GetObject<ItemObject>(id);
                        if (it == null) continue;
                        int n; raw.TryGetValue(id, out n); raw[id] = n + st.ItemRoster.GetItemNumber(it);
                    }
                    try
                    {
                        foreach (var w in st.Town.Workshops)
                        {
                            if (w == null || w.WorkshopType == null) continue;
                            string k = w.WorkshopType.StringId ?? "?";
                            int n; shops.TryGetValue(k, out n); shops[k] = n + 1;
                        }
                    }
                    catch { }
                }
                var rawParts = new List<string>(); foreach (var kv in raw) rawParts.Add(kv.Key + " " + kv.Value);
                var shopParts = new List<string>(); foreach (var kv in shops) shopParts.Add(kv.Key + " " + kv.Value);
                Log.Info("Rynek surowcow: zapasy na targach miast [" + string.Join(", ", rawParts.ToArray()) + "]; warsztaty [" + string.Join(", ", shopParts.ToArray()) + "].");
                Log.Info("Rynek broni: na polkach " + total + " szt. [" + string.Join(", ", parts.ToArray()) + "]; indeks rudy min/med/max "
                         + Q(oreL, 0f) + "/" + Q(oreL, 0.5f) + "/" + Q(oreL, 1f) + ", drewna " + Q(woodL, 0f) + "/" + Q(woodL, 0.5f) + "/" + Q(woodL, 1f)
                         + ", skory " + Q(leaL, 0f) + "/" + Q(leaL, 0.5f) + "/" + Q(leaL, 1f) + ", lnu " + Q(linL, 0f) + "/" + Q(linL, 0.5f) + "/" + Q(linL, 1f)
                         + "; premie wojenne: " + (wars.Count > 0 ? string.Join(", ", wars.ToArray()) : "brak") + ".");
            }
            catch { }
        }

        private static string Q(List<float> l, float q)
        {
            if (l.Count == 0) return "-";
            int i = Math.Min(l.Count - 1, (int)(q * (l.Count - 1)));
            return l[i].ToString("0.00");
        }
    }
}
