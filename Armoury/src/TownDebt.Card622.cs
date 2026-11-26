using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace Armoury
{
    /// <summary>
    /// 622c - DLUGI RADY MIASTA NA KARCIE KSIEGI (klucz ShopCards622). Opcja "The council's debts" otwiera karte zamiast okienka z tekstem: wierzyciele (kupcy,
    /// rzemieslnicy, notable, Bank), odsetki rocznie i tygodniowo, co rada trzyma przed splata, ubytek dobrobytu na dobe, ostatni podatek nadzwyczajny.
    /// Te same wzory co dawne okienko (DebtPopup) - tylko odczyt. Klucz NIE / karta nie wejdzie - dawne okienko.
    /// </summary>
    internal static partial class TownDebt
    {
        private static void DebtEntry622(Settlement st)
        {
            var spec = DebtSpec622(st);
            spec.Fallback = DebtPopup;
            ShopCards622.Request(spec);
        }

        /// <summary>Miasto do zdjecia autotestu: pierwsza ksiega rady z dlugiem (null - zadna rada nie ma dlugu).</summary>
        internal static Settlement PhotoTown622()
        {
            try
            {
                foreach (var kv in _b)
                {
                    var b = kv.Value;
                    if (b == null || b.Total < 1) continue;
                    var st = b.St ?? Settlement.Find(kv.Key);
                    if (st != null && st.Town != null) return st;
                }
            }
            catch { }
            return null;
        }

        internal static ShopCards622.Spec DebtSpec622(Settlement st)
        {
            return new ShopCards622.Spec
            {
                Key = ShopCards622.KeyPrefix + "dlugi-rady", Title = "The council's debts", Subtitle = st != null ? NameOf(st) : null, Pause = true,
                CrestPlace = st,   // 299r4 (R3-69): herb miasta, ktorego rada jest winna (nie osady, w ktorej stoisz)
                Fill = delegate (Card5VM vm, ShopCards622.Spec s) { FillDebt622(vm, s, st); }
            };
        }

        private static void FillDebt622(Card5VM vm, ShopCards622.Spec spec, Settlement st)
        {
            var s = Settings.Current;
            if (st == null || st.Town == null || s == null) throw new InvalidOperationException("brak miasta");
            Book b; _b.TryGetValue(st.StringId, out b);
            var t = st.Town;
            double tot = b != null ? b.Total : 0, n = 0;
            if (b != null) foreach (var v in b.N.Values) n += v[0];
            double lim = Limit(t, s), year = Math.Max(28, IronBank.DaysPerYearNow());
            double intYear = b != null ? (b.P + b.R + n) * Clamp(s.TownDebtRate, 0, 0.5) + b.B * Clamp(s.TownDebtBankRate, 0, 1) : 0;
            double q = lim > 0 ? Math.Min(1.0, tot / lim) : 1.0;
            vm.BodyTextValue = "The council of " + NameOf(st) + " owes " + N0(tot) + " denars (it may owe at most " + N0(lim) + ")."
                               + (b != null && tot >= InsolventShare * lim && tot >= 1 ? "\n\nThe council is near the end of its credit: it will tax its burghers and notables to pay." : "");
            ShopCards622.Head(vm, "What the council owes");
            ShopCards622.Fact(vm, "In all", N0(tot) + " denars", tot >= 1 ? Card5RowVM.Loss : Card5RowVM.Plain);
            ShopCards622.Fact(vm, "The most it may owe", N0(lim) + " denars");
            if (b != null && tot >= 1)
            {
                ShopCards622.Fact(vm, "Merchant families", N0(b.P) + " denars");
                ShopCards622.Fact(vm, "Craftsmen", N0(b.R) + " denars");
                ShopCards622.Fact(vm, "Notables", N0(n) + " denars");
                ShopCards622.Fact(vm, "Iron Bank of Braavos", N0(b.B) + " denars");
                ShopCards622.Head(vm, "What it costs the town");
                ShopCards622.Fact(vm, "Interest a year", "about " + N0(intYear) + " denars", Card5RowVM.Loss, "About " + N0(intYear / year * 7) + " denars a week.");
                ShopCards622.Fact(vm, "Kept before paying back", N0(Math.Max(TownPurse.Reserve(t), DsTowns.TdKeep(st))) + " denars", Card5RowVM.Plain,
                                  "The council pays back from what its coffers hold above the merchants' stock and the next dues, before the lord's dues can rise again.");
                ShopCards622.Fact(vm, "Prosperity lost a day", "about " + (Clamp(s.TownDebtProsperityPerDay, 0, 10) * q).ToString("0.0", Inv), Card5RowVM.Loss);
            }
            if (b != null && b.LevyDay != int.MinValue)
                ShopCards622.Fact(vm, "Last extraordinary tax", b.LastLevy + " denars, " + Math.Max(0, Today - b.LevyDay) + " days ago");
            ShopCards622.CloseButton(vm, spec, "Close", null, true, true);
            vm.FooterText = "Enter or Esc - Close";
        }
    }
}
