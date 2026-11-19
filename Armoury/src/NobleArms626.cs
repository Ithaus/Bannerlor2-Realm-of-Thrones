using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// 626b (19.11, Jeff "ceny mieczy poziomu 6 sa za tanie czy V - przeciez to byly dziela sztuki") - BRON PANSKA t5-t6: OPRAWA W CENIE.
    /// Przyczyna (rozpoznanie 626): HistoricalPrices liczy bron z kosztu kowala - metal, paliwo, dni x dniowka, 25% zysku. Miecz t5 1 kg = 104 d, wykuty t6
    /// 136 d. Nie liczy oprawy: zlotnika i miecznika (rekojesc, jelec i glowica srebrzone albo zlocone, pochwa, polerowanie) - tego, co robilo z miecza
    /// rycerskiego (60-240 d) miecz panski (240-1 200 d, docs/CENY-HISTORYCZNE.md:184-186). t5 lezy w przedziale rycerskiego, t6 ponizej panskiego.
    /// Zmiana (klucz NobleArmsFinish): bron biala (jednoreczna, dwureczna, drzewcowa) t5 i t6 dostaje w koszcie historycznym (HistCostOf) czlon OPRAWY:
    ///   kruszec po istniejacych cenach moda - zloto z ceny sztaby (TradeGoodsPerKg goldingot 9 500 d/kg = 9.5 d/g), srebro z definicji monety (pens
    ///   = HistPennySilverGrams g czystego srebra, 1 d = 1 pens) - plus dni pracy zlotnika/miecznika x dniowka mistrza tego tieru (WageFor, ta sama co kowala),
    ///   a od calosci ten sam zysk HistProfitPercent. t5: 15 g srebra + 3 dni, t6: 15 g zlota + 30 g srebra + 12 dni (x NobleArmsGildingScale).
    ///   Wynik (mediana q = 1): miecz t5 104 -> ok. 152 d, t6 1H 184 -> ok. 548 d, t6 2H 245 -> ok. 609 d; z jakoscia RBM: mistrzowski t6 x2.5 ok. 1 370 d,
    ///   legendarny x5 ok. 2 740 d - gorna polka miecza panskiego (1-5 L) i ponad nia dla legendy; wies dalej warta wiecej (miecz valyrianski 60 000 d bez zmian).
    /// Jedna wycena (R7) - kazdy pens wartosci jest prawdziwym kosztem tej samej pracy:
    ///   - warsztat AI (WorkshopLaw): dni oprawy wchodza do dni sztuki (Needs) - rece warsztatu i place (DayWage) jak przy kuciu, wiec t6 jest rzadszy
    ///     z samej pracy (podaz); kruszec placi warsztat miastu przy starcie sztuki razem z surowcami (TryStart / ranking) - zloto: warsztat -> kasa miasta;
    ///     NobleArmsFinishMetal NIE = bez kruszcu i w wartosci, i w warsztacie (sama robota);
    ///   - naprawa (MendMaterial, GuildMend) i zegar kuzni gracza (ForgeClock) - BEZ oprawy (naprawia sie glownie, nie zlocenie); NobleArmsFinishInClock
    ///     TAK = dni oprawy takze przy kowadle gracza;
    ///   - wszystko, co czyta wartosc, idzie za nia samo: lup, sklepy (prawo podazy i popytu - przelicznik popytu kategorii liczony z nowych cen), skup
    ///     (sufit 10% ceny nowej, paczka 155), zlecenia (PriceDesign - nagroda proporcjonalnie, placi zleceniodawca), zakupy AI (sufit z ItemValue);
    ///     XP kowalstwa i badania czesci licza od wartosci sprzed przeliczenia - bez zmian.
    /// Wylaczone = bit w bit jak przed 626b. Stan tylko w ustawieniach (nic w zapisie). Linia startu "Bron panska (626b): ...".
    /// </summary>
    internal static class NobleArms626
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static bool On { get { var s = Settings.Current; return s != null && s.NobleArmsFinish && s.HistoricalPricesEnabled; } }

        internal static int TierOf(ItemObject it) { return Math.Max(1, Math.Min(6, (int)it.Tier + 1)); }

        /// <summary>Bron biala t5-t6 (jednoreczna, dwureczna, drzewcowa).</summary>
        internal static bool Applies(ItemObject it)
        {
            if (it == null || !On) return false;
            var t = it.ItemType;
            if (t != ItemObject.ItemTypeEnum.OneHandedWeapon && t != ItemObject.ItemTypeEnum.TwoHandedWeapon && t != ItemObject.ItemTypeEnum.Polearm) return false;
            return TierOf(it) >= 5;
        }

        private static float Scale { get { var s = Settings.Current; float f = s != null ? s.NobleArmsGildingScale : 1f; return float.IsNaN(f) ? 1f : Math.Max(0f, Math.Min(4f, f)); } }

        /// <summary>Zloto, pensy za gram - z ceny sztaby zlota w cenniku towarow (HistoricalPrices, goldingot).</summary>
        internal static float GoldPerG { get { return HistoricalPrices.TradeGoodPerKg("goldingot", 9500f) / 1000f; } }

        /// <summary>Srebro, pensy za gram - z definicji monety: pens = HistPennySilverGrams g czystego srebra.</summary>
        internal static float SilverPerG { get { var s = Settings.Current; float g = s != null ? s.HistPennySilverGrams : 1.32f; return 1f / Math.Max(0.1f, float.IsNaN(g) ? 1.32f : g); } }

        /// <summary>Kruszec oprawy w pensach (bez zysku); 0 - nie dotyczy albo NobleArmsFinishMetal NIE.</summary>
        internal static float MetalCost(ItemObject it)
        {
            if (!Applies(it)) return 0f;
            var s = Settings.Current;
            if (!s.NobleArmsFinishMetal) return 0f;
            float au = 0f, ag;
            if (TierOf(it) >= 6) { au = Math.Max(0f, s.NobleArmsGoldGramsT6); ag = Math.Max(0f, s.NobleArmsSilverGramsT6); }
            else ag = Math.Max(0f, s.NobleArmsSilverGramsT5);
            return (au * GoldPerG + ag * SilverPerG) * Scale;
        }

        /// <summary>Dni pracy zlotnika i miecznika przy oprawie; 0 - nie dotyczy.</summary>
        internal static float Days(ItemObject it)
        {
            if (!Applies(it)) return 0f;
            var s = Settings.Current;
            return Math.Max(0f, TierOf(it) >= 6 ? s.NobleArmsFinishDaysT6 : s.NobleArmsFinishDaysT5) * Scale;
        }

        /// <summary>Koszt oprawy w pensach bez zysku: kruszec + dni x dniowka mistrza tego tieru (HistoricalPrices.DayWageOf).</summary>
        internal static float Cost(ItemObject it)
        {
            if (!Applies(it)) return 0f;
            return MetalCost(it) + Days(it) * HistoricalPrices.DayWageOf(it);
        }

        /// <summary>Oprawa w wartosci sztuki (z zyskiem HistProfitPercent) - do linii logu.</summary>
        internal static float InValue(ItemObject it)
        {
            var s = Settings.Current;
            return s == null ? 0f : Cost(it) * (1f + Math.Max(0f, s.HistProfitPercent) / 100f);
        }

        /// <summary>Mnozniki ceny jakosci mistrzowskiej i legendarnej z grupy modyfikatorow sztuki (RBM: x2.5 / x5); 0 - brak.</summary>
        internal static void QualityMults(ItemObject it, out float master, out float legend)
        {
            master = 0f; legend = 0f;
            try
            {
                var g = it != null && it.ItemComponent != null ? it.ItemComponent.ItemModifierGroup : null;
                if (g == null || g.ItemModifiers == null) return;
                foreach (var m in g.ItemModifiers)
                {
                    if (m == null) continue;
                    if (m.ItemQuality == ItemQuality.Masterwork) master = Math.Max(master, m.PriceMultiplier);
                    else if (m.ItemQuality == ItemQuality.Legendary) legend = Math.Max(legend, m.PriceMultiplier);
                }
            }
            catch { }
        }

        /// <summary>Opis do linii "wykuty" (PriceOne): oprawa i ceny z jakoscia.</summary>
        internal static string Note(ItemObject it)
        {
            if (!Applies(it)) return "";
            float master, legend; QualityMults(it, out master, out legend);
            int v = it.Value;
            return " (bron panska t" + TierOf(it) + ": w tym oprawa " + Math.Round(InValue(it)).ToString(Inv) + " d"
                   + (master > 0f ? ", mistrzowska " + Math.Round(v * master).ToString(Inv) : "") + (legend > 0f ? ", legendarna " + Math.Round(v * legend).ToString(Inv) : "") + ")";
        }

        private static string Med(List<int> l)
        {
            if (l == null || l.Count == 0) return "-";
            l.Sort();
            double m = (l[(l.Count - 1) / 2] + l[l.Count / 2]) / 2.0;
            return m.ToString("0", Inv) + " (" + l.Count + " szt., " + l[0] + "-" + l[l.Count - 1] + ")";
        }

        /// <summary>Linia startu sesji (po HistoricalPrices.Apply; tylko log): mediany miecza jednorecznego t1-t6 (przed / po oprawie), bron biala t5-t6
        /// wedlug typu, przyklady z jakoscia, wies dla porownania.</summary>
        internal static void StartLine()
        {
            var s = Settings.Current;
            var mgr = MBObjectManager.Instance;
            if (s == null || mgr == null || Campaign.Current == null) return;
            if (!HistoricalPrices.On || !HistoricalPrices.Applied) { Log.Info("Bron panska (626b): ceny historyczne wylaczone - nic do liczenia."); return; }
            int stumbles = 0;
            float profit = 1f + Math.Max(0f, s.HistProfitPercent) / 100f;
            var sword = new List<int>[7]; var swordBefore = new List<int>[7];
            var oneH = new List<int>[7]; var twoH = new List<int>[7]; var pole = new List<int>[7];
            for (int i = 0; i < 7; i++) { sword[i] = new List<int>(); swordBefore[i] = new List<int>(); oneH[i] = new List<int>(); twoH[i] = new List<int>(); pole[i] = new List<int>(); }
            int covered = 0, coveredUnique = 0;
            var ex = new List<string>();
            foreach (var it in mgr.GetObjectTypeList<ItemObject>())
            {
                try
                {
                    if (it == null || it.Value <= 0) continue;
                    var type = it.ItemType;
                    if (type != ItemObject.ItemTypeEnum.OneHandedWeapon && type != ItemObject.ItemTypeEnum.TwoHandedWeapon && type != ItemObject.ItemTypeEnum.Polearm) continue;
                    if (ValyrianBlades.Is(it)) continue;
                    int t = TierOf(it);
                    bool ap = Applies(it);
                    if (ap) { if (ArmsPricing.IsUnique(it)) coveredUnique++; else covered++; }
                    if (it.NotMerchandise || ArmsPricing.IsUnique(it)) continue;
                    int before = Math.Max(1, (int)Math.Round(it.Value - (ap ? Cost(it) * profit : 0f)));
                    bool isSword = it.PrimaryWeapon != null && it.PrimaryWeapon.WeaponClass == WeaponClass.OneHandedSword;
                    if (isSword) { sword[t].Add(it.Value); swordBefore[t].Add(before); }
                    (type == ItemObject.ItemTypeEnum.OneHandedWeapon ? oneH : type == ItemObject.ItemTypeEnum.TwoHandedWeapon ? twoH : pole)[t].Add(it.Value);
                    if (ap && isSword && ex.Count < 4 && (t == 6 || ex.Count < 2))
                    {
                        float master, legend; QualityMults(it, out master, out legend);
                        ex.Add(it.StringId + " t" + t + " " + it.Weight.ToString("0.0#", Inv) + " kg: " + before + " -> " + it.Value
                               + (master > 0f ? ", mistrzowski " + Math.Round(it.Value * master).ToString(Inv) : "") + (legend > 0f ? ", legendarny " + Math.Round(it.Value * legend).ToString(Inv) : ""));
                    }
                }
                catch (Exception e) { if (stumbles++ == 0) Log.Error("NobleArms626.StartLine (sztuka)", e); }
            }
            var sw = new List<string>();
            for (int t = 1; t <= 6; t++) sw.Add("t" + t + " " + (t >= 5 && On ? Med(swordBefore[t]) + " -> " : "") + Med(sword[t]));
            Log.Info("Bron panska (626b): oprawa t5-t6 " + (On ? "[wl]" : "[wyl]") + " - zloto " + GoldPerG.ToString("0.00", Inv) + " d/g (sztaba), srebro " + SilverPerG.ToString("0.000", Inv)
                     + " d/g (pens " + s.HistPennySilverGrams.ToString("0.00", Inv) + " g), kruszec " + (s.NobleArmsFinishMetal ? "[wl]" : "[wyl]") + ", skala x" + Scale.ToString("0.0#", Inv)
                     + "; t5: " + s.NobleArmsSilverGramsT5.ToString("0.#", Inv) + " g srebra + " + s.NobleArmsFinishDaysT5.ToString("0.#", Inv) + " dni x " + HistoricalPrices.WageFor(5).ToString("0.#", Inv) + " d"
                     + ", t6: " + s.NobleArmsGoldGramsT6.ToString("0.#", Inv) + " g zlota + " + s.NobleArmsSilverGramsT6.ToString("0.#", Inv) + " g srebra + " + s.NobleArmsFinishDaysT6.ToString("0.#", Inv) + " dni x " + HistoricalPrices.WageFor(6).ToString("0.#", Inv) + " d"
                     + "; w zegarze kuzni gracza " + (s.NobleArmsFinishInClock ? "TAK" : "NIE") + " | objete sztuki " + covered + " (+ unikaty " + coveredUnique + ")"
                     + " | miecz jednoreczny na handel, bez unikatow (mediana przed -> po, liczba, zakres): " + string.Join(", ", sw.ToArray())
                     + " | bron biala t5 / t6: jednoreczna " + Med(oneH[5]) + " / " + Med(oneH[6]) + ", dwureczna " + Med(twoH[5]) + " / " + Med(twoH[6]) + ", drzewcowa " + Med(pole[5]) + " / " + Med(pole[6])
                     + " | przyklady: " + (ex.Count > 0 ? string.Join("; ", ex.ToArray()) : "-")
                     + " | dla porownania: miecz panski 240-1 200 d, rycerski 60-240 d, dochod roczny rycerza 4 800-9 600 d, miecz valyrianski " + s.HistValyrianPerMeasure.ToString("0", Inv) + " d za miare"
                     + " | potkniecia " + stumbles + ".");
        }
    }
}
