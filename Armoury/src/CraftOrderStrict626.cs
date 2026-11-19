using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using TaleWorlds.CampaignSystem.CraftingSystem;
using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>
    /// 626a (19.11, Jeff "zaostrz") - ZLECENIA KOWALSKIE: KAZDA WYMAGANA LICZBA OSOBNO.
    /// Gra (dekompilacja TaleWorlds.CampaignSystem 1.4.8, CraftingOrder.CheckForBonusesAndPenalties): sumuje WSZYSTKIE statystyki, ktore roznia sie od
    /// projektu (zasieg, szybkosci, obrazenia, wywazenie) i porownuje sume wykutej z suma projektu; sprawdza tylko RODZAJ obrazen, nie ich wielkosc.
    /// Zrzut Jeffa: wymagane 102/94/94/5/11/95, wykute 75/98/113/4/7/110 - zasieg 75 z 102 (74%), a klient "zadowolony", bo nadwyzka szybkosci i ciecia
    /// pokryla brak zasiegu.
    /// Teraz (klucz CraftOrderStrictStats): postfiks tej metody sprawdza zasieg i KAZDE wymagane obrazenia (ciecie, pchniecie, pocisk) osobno: wykuta >=
    /// CraftOrderStatTolerance (0.95) x wymog; obrazenia wykutej z modyfikatorem sztuki tak jak liczy gra (ItemModifier.ModifyDamage). Gdy ktorakolwiek nie
    /// spelnia - suma wykutej schodzi tuz pod sume projektu. Z tej jednej metody korzystaja naraz (sprawdzone w dekompilacji): wynik i tekst okna
    /// (CraftingCampaignBehavior.GetOrderResult - "The client is displeased" / "This is worse than what I've asked for. I'm cutting N"), kwota zaplaty
    /// (CalculateOrderPriceDifference - przy porazce 0.5 x nagroda x min(1, wartosc wykutej / wartosc projektu), ta sama, ktora placi zleceniodawca przez
    /// GiverPay), XP zlecenia (GetOrderExperience x0.5 - takze SmithXpRule.OrderBonus, ktory czyta ten udzial) i perki relacji w CompleteOrder.
    /// Tekst i kwota sa wiec spojne bez osobnych latek. Kto oddaje zlecenie: tylko bohater wybrany w kuzni gracza (gracz albo towarzysz) - AI nie kuje
    /// zlecen (CS.VMC.cs:71744), wiec regula obejmuje kazde oddane zlecenie. Szybkosci i wywazenie dalej liczy suma gry (poza wymogiem Jeffa).
    /// Klucz wylaczony = gra bit w bit. Bez stanu w zapisie. Linia przy kazdej nowej ocenie (zlecenie, sztuka, modyfikator): "Kuznia (626a): ...".
    /// </summary>
    internal static class CraftOrderStrict626
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static bool On { get { var s = Settings.Current; return s != null && s.CraftOrderStrictStats; } }

        internal static float Tol
        {
            get
            {
                var s = Settings.Current;
                float t = s != null ? s.CraftOrderStatTolerance : 0.95f;
                if (float.IsNaN(t)) t = 0.95f;
                return Math.Max(0.5f, Math.Min(1f, t));
            }
        }

        private static int _stumbles, _checked, _failed;
        private static object _lastOrder, _lastItem, _lastMod;

        /// <summary>Statystyki objete wymogiem Jeffa: zasieg i obrazenia.</summary>
        internal static bool Checked(CraftingTemplate.CraftingStatTypes t)
        {
            return t == CraftingTemplate.CraftingStatTypes.WeaponReach || t == CraftingTemplate.CraftingStatTypes.SwingDamage
                   || t == CraftingTemplate.CraftingStatTypes.ThrustDamage || t == CraftingTemplate.CraftingStatTypes.MissileDamage;
        }

        /// <summary>Czy wykuta liczba nie spelnia wymogu (cur &lt; tol x req, z zapasem na zaokraglenie floatow).</summary>
        internal static bool Short(float req, float cur, float tol)
        {
            return req > 0f && cur + 0.001f < tol * req;
        }

        private static string Name(CraftingTemplate.CraftingStatTypes t)
        {
            switch (t)
            {
                case CraftingTemplate.CraftingStatTypes.WeaponReach: return "zasieg";
                case CraftingTemplate.CraftingStatTypes.SwingDamage: return "ciecie";
                case CraftingTemplate.CraftingStatTypes.ThrustDamage: return "pchniecie";
                case CraftingTemplate.CraftingStatTypes.MissileDamage: return "pocisk";
                default: return t.ToString();
            }
        }

        /// <summary>Postfiks CraftingOrder.CheckForBonusesAndPenalties(craftedItem, itemModifier, out craftedStatsSum, out requiredStatsSum, out thrust, out swing).</summary>
        public static void CheckPostfix(CraftingOrder __instance, ItemObject __0, ItemModifier __1, ref float __2, ref float __3)
        {
            if (!On) return;
            try
            {
                var design = __instance != null ? __instance.PreCraftedWeaponDesignItem : null;
                if (design == null || __0 == null) return;
                WeaponComponentData wr, wc;
                var req = __instance.GetStatDataForItem(design, out wr);
                var got = __instance.GetStatDataForItem(__0, out wc);
                if (req == null || got == null) return;
                float tol = Tol;
                bool fail = false;
                var parts = new List<string>();
                foreach (var r in req)
                {
                    if (!r.IsValid || !Checked(r.Type)) continue;
                    float cur = 0f;
                    foreach (var g in got) if (g.Type == r.Type) { cur = g.CurValue; break; }   // jak gra: pierwsza o tym typie, brak = 0
                    if (__1 != null && (r.Type == CraftingTemplate.CraftingStatTypes.SwingDamage || r.Type == CraftingTemplate.CraftingStatTypes.ThrustDamage))
                        cur = __1.ModifyDamage((int)cur);                                       // jak gra (pocisk i zasieg - bez modyfikatora, jak w grze)
                    bool sh = Short(r.CurValue, cur, tol);
                    if (sh) fail = true;
                    parts.Add(Name(r.Type) + " " + cur.ToString("0.#", Inv) + "/" + r.CurValue.ToString("0.#", Inv)
                              + (r.CurValue > 0f ? " (" + (cur / r.CurValue).ToString("0.00", Inv) + ")" : "") + (sh ? " ZA MALO" : ""));
                }
                float sumWas = __2;
                if (fail)
                {
                    if (!(__3 > 0f)) __3 = 1f;                                   // liczba za mala zawsze rozni sie od wymogu, wiec suma gry > 0 - tylko na wszelki wypadek
                    __2 = Math.Max(0.01f, Math.Min(__2, __3 * 0.999f));          // tuz pod wymog: gra uzna "displeased" (0.01 - CalculateOrderPriceDifference nie bierze sumy ~0 za brak roznic)
                }
                if (!ReferenceEquals(_lastOrder, __instance) || !ReferenceEquals(_lastItem, __0) || !ReferenceEquals(_lastMod, __1))
                {
                    _lastOrder = __instance; _lastItem = __0; _lastMod = __1;
                    _checked++; if (fail) _failed++;
                    Log.Info("Kuznia (626a): zlecenie " + design.StringId + " - wykuta " + __0.StringId + (__1 != null ? " [" + __1.StringId + "]" : "")
                             + ": " + (parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "brak zasiegu i obrazen w wymogu")
                             + " | prog " + tol.ToString("0.00", Inv) + " kazdej liczby osobno -> " + (fail ? "NIESPELNIONE (klient niezadowolony: ok. polowa zaplaty, polowa XP)" : "spelnione - dalej suma gry")
                             + " | suma gry " + sumWas.ToString("0.#", Inv) + "/" + __3.ToString("0.#", Inv) + (fail ? " -> " + __2.ToString("0.#", Inv) : "")
                             + " | ocen w sesji " + _checked + ", niespelnionych " + _failed + ", potkniecia " + _stumbles + ".");
                }
            }
            catch (Exception e)
            {
                _stumbles++;
                if (_stumbles <= 3) Log.Error("CraftOrderStrict626.CheckPostfix", e);
            }
        }

        /// <summary>Proba arytmetyki przy starcie (przypadek ze zrzutu Jeffa i granice progu) - tylko log.</summary>
        internal static string SelfTest()
        {
            int ok = 0, all = 0;
            Action<bool> chk = b => { all++; if (b) ok++; };
            chk(Short(102f, 75f, 0.95f));        // zrzut Jeffa: zasieg 75/102 - za malo
            chk(!Short(94f, 98f, 0.95f));        // ciecie 98/94 - dosc
            chk(!Short(94f, 113f, 0.95f));       // pchniecie 113/94 - dosc
            chk(Short(100f, 94.9f, 0.95f));      // 0.949 - za malo
            chk(!Short(100f, 95f, 0.95f));       // 0.95 - dosc
            chk(!Short(102f, 96.9f, 0.95f));     // 0.95 x 102 = 96.9 - dosc (zapas na float)
            chk(!Short(0f, 0f, 0.95f));          // brak wymogu
            return ok + "/" + all;
        }

        internal static void Wire(Harmony h, Action<string, bool> want)
        {
            bool ok = false;
            try
            {
                var m = AccessTools.Method(typeof(CraftingOrder), "CheckForBonusesAndPenalties",
                    new[] { typeof(ItemObject), typeof(ItemModifier), typeof(float).MakeByRefType(), typeof(float).MakeByRefType(), typeof(bool).MakeByRefType(), typeof(bool).MakeByRefType() });
                var g = AccessTools.Method(typeof(CraftingOrder), "GetStatDataForItem");
                if (m != null && g != null) { h.Patch(m, postfix: new HarmonyMethod(typeof(CraftOrderStrict626), nameof(CheckPostfix))); ok = true; }
            }
            catch (Exception e) { Log.Error("CraftOrderStrict626.Wire", e); }
            want("626a: zasieg i kazde obrazenia osobno >= prog (postfiks CraftingOrder.CheckForBonusesAndPenalties)", ok);
            Log.Info("Kuznia (626a): zlecenia - kazda wymagana liczba osobno: " + (ok ? "wpiete" : "BRAK latki") + ", Craft Order Strict Stats " + (On ? "CZYNNE" : "wylaczone")
                     + ", prog " + Tol.ToString("0.00", Inv) + " (zasieg, ciecie, pchniecie, pocisk; obrazenia z modyfikatorem sztuki jak w grze) | proba arytmetyki " + SelfTest() + ".");
        }
    }
}
