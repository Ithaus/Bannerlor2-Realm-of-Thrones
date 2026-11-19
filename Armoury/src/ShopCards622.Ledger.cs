using System;
using System.Collections.Generic;

namespace Armoury
{
    /// <summary>
    /// 622c - KSIEGA POZYCZEK NA KARCIE (Bank w Braavos, rada miasta / ludzie zamku). Zakladki Borrow / Repay; kwota: Less / More (krok = dziesiata czesc tego,
    /// co mozna teraz) i wiersze A quarter / Half / All (te same kwoty co dawne okienko: 25 / 50 / 100%); fakty: dlug teraz, stopa roczna, odsetki od tej kwoty,
    /// dlug i kiesa po, termin; przycisk "Borrow N" / "Repay N" wola TE SAME funkcje co dawne okienko (BorrowNow / RepayNow / TlPlayerBorrow / TlPlayerRepay -
    /// one same sprawdzaja wszystko jeszcze raz i obcinaja kwote do mozliwej). Wynik w tekscie karty, liczby od nowa. Leave (Esc) - zamyka karte (w Banku -
    /// opcja wyjscia menu). Bez Enter (zadna kwota nie pada przypadkiem - dawne okienko tez nie mialo nic zaznaczonego).
    /// </summary>
    internal static partial class ShopCards622
    {
        internal sealed class LedgerInfo
        {
            public string Lead;
            public readonly List<Card5Deal.Fact> Facts = new List<Card5Deal.Fact>();
            public long BorrowMax, RepayMax, Owe;
            public string BorrowNo, RepayNo;
            public double BorrowRate, OweRate;   // ulamek roczny (0.10 = 10%)
            public double BorrowFee;             // recenzja 622: oplata doliczana do dlugu przy pozyczce (ulamek kwoty; Bank 0.02, rada miasta 0)
            public Func<long, string> Borrow, Repay;   // wykonanie (dawna funkcja); zwraca zdanie do karty
            public string LeaveText = "Leave";
            public Action Leave;                       // po zamknieciu (null - tylko zamkniecie)

            public LedgerInfo Head(string t) { Facts.Add(new Card5Deal.Fact { L = t ?? "", V = "", Head = true }); return this; }
            public LedgerInfo Add(string l, string v, int tone = Card5RowVM.Plain, string hint = null) { Facts.Add(new Card5Deal.Fact { L = l ?? "", V = v ?? "", Tone = tone, Hint = hint }); return this; }
        }

        internal static readonly List<string> LedgerTabs = new List<string> { "Borrow", "Repay" };

        /// <summary>Karta ksiegi: read liczy stan przy otwarciu i po kazdym przycisku.</summary>
        internal static Spec Ledger(string key, string title, int tab, Func<LedgerInfo> read, Action fallback, string menu = null, bool pause = true)
        {
            return new Spec
            {
                Key = KeyPrefix + key, Title = title, Tabs = LedgerTabs, Tab = Math.Max(0, Math.Min(1, tab)), Fallback = fallback, Menu = menu, Pause = pause,
                Fill = delegate (Card5VM vm, Spec s) { FillLedger(vm, s, read()); }
            };
        }

        private static long Step(long max)
        {
            if (max <= 0) return 1;
            long raw = Math.Max(1, max / 10);
            long p = 1;
            while (p * 10 <= raw) p *= 10;
            long nice = raw >= 5 * p ? 5 * p : raw >= 2 * p ? 2 * p : p;
            return Math.Max(1, nice);
        }

        private static void FillLedger(Card5VM vm, Spec s, LedgerInfo L) { FillLedgerSide(vm, s, L, s.Tab == 1 ? 1 : 0); }

        /// <summary>624m-c: ta sama ksiega, strona podana wprost (0 Borrow, 1 Repay; kwota w s.Amount[side]) - karta kasy rady (Purse624) ma wiecej zakladek
        /// i Borrow / Repay nie zawsze na indeksach 0 / 1.</summary>
        internal static void FillLedgerSide(Card5VM vm, Spec s, LedgerInfo L, int side)
        {
            if (L == null) throw new InvalidOperationException("brak danych ksiegi");
            int tab = side == 1 ? 1 : 0;
            bool borrow = tab == 0;
            long gold = PlayerGold();
            vm.BodyTextValue = (string.IsNullOrEmpty(s.Note) ? "" : s.Note + "\n\n") + (L.Lead ?? "");
            foreach (var f in L.Facts) vm.AddFact(f.Head ? Card5RowVM.Head(f.L) : new Card5RowVM(f.L, f.V, f.Tone, f.Hint));
            long max = Math.Max(0, borrow ? L.BorrowMax : L.RepayMax);
            string no = borrow ? L.BorrowNo : L.RepayNo;
            if (no == null && max <= 0) no = borrow ? "Nothing can be borrowed now." : "Nothing to repay now.";
            if (no == null && (borrow ? L.Borrow : L.Repay) == null) no = "Not here.";
            Head(vm, borrow ? "Borrow" : "Repay");
            long step = Step(max);
            long amt = s.Amount[tab];
            if (no == null && (amt <= 0 || amt > max))
            {
                amt = Math.Max(1, (long)(max * 0.25));   // jak pierwsza kwota dawnego okienka
                if (amt > max) amt = max;
            }
            s.Amount[tab] = no == null ? amt : -1;
            if (no != null)
            {
                Fact(vm, "Not now", "-", Card5RowVM.Loss, no);
                vm.BodyTextValue = vm.BodyTextValue + "\n\n" + no;
            }
            else
            {
                Fact(vm, "Amount", Gold(amt));
                if (borrow)
                {
                    long fee = (long)Math.Round(amt * Math.Max(0.0, L.BorrowFee));
                    if (fee > 0) Fact(vm, "Fee", Gold(fee), Card5RowVM.Loss, Pct(L.BorrowFee) + " of the loan, added to what you owe.");
                    Fact(vm, "Interest on it a year", "about " + Gold((long)Math.Round((amt + fee) * Math.Max(0.0, L.BorrowRate))), Card5RowVM.Loss,
                         "At " + Pct(L.BorrowRate) + " a year" + (fee > 0 ? ", on the loan and its fee." : "."));
                    Fact(vm, "You will owe", Gold(L.Owe + amt + fee), Card5RowVM.Loss);
                    Fact(vm, "Your purse after", Gold(gold + amt), Card5RowVM.Gain);
                    Fact(vm, "Most you can borrow now", Gold(max));
                }
                else
                {
                    long left = Math.Max(0, L.Owe - amt);
                    Fact(vm, "You owe now", Gold(L.Owe), Card5RowVM.Loss);
                    Fact(vm, "Left to owe after", Gold(left), left <= 0 ? Card5RowVM.Gain : Card5RowVM.Plain);
                    Fact(vm, "Your purse after", Gold(Math.Max(0, gold - amt)), Card5RowVM.Loss);
                    Fact(vm, "Interest saved a year", "about " + Gold((long)Math.Round(amt * Math.Max(0.0, L.OweRate))), Card5RowVM.Gain, "At " + Pct(L.OweRate) + " a year.");
                }
                foreach (var share in new[] { 0.25, 0.5, 1.0 })
                {
                    long a = (long)(max * share);
                    if (a <= 0) continue;
                    long pick = a;
                    string name = share >= 1.0 ? (borrow ? "All they will lend" : (a >= L.Owe ? "All you owe" : "All you can pay")) : share >= 0.5 ? "Half" : "A quarter";
                    Choice(vm, s, name + ": " + Gold(a), delegate { s.Amount[tab] = pick; s.Note = null; }, true, null,
                           a == amt ? "Chosen now." : "Set the amount to " + Gold(a) + ".");
                }
            }
            long cur = amt;
            vm.AddButton(new Card5ButtonVM("Less", delegate { Run(s, delegate { s.Amount[tab] = Math.Max(Math.Min(step, max), cur - step); s.Note = null; }); }, false,
                                           "Lower the amount by " + Gold(step) + ".", no == null && cur > step, no ?? "This is the smallest amount."));
            vm.AddButton(new Card5ButtonVM("More", delegate { Run(s, delegate { s.Amount[tab] = Math.Min(max, cur + step); s.Note = null; }); }, false,
                                           "Raise the amount by " + Gold(step) + ".", no == null && cur < max, no ?? "This is the most you can now."));
            var act = borrow ? L.Borrow : L.Repay;
            vm.AddButton(new Card5ButtonVM((borrow ? "Borrow " : "Repay ") + (no == null ? N(cur) : ""), delegate
            {
                Run(s, delegate
                {
                    string r = act != null ? act(cur) : null;
                    s.Note = r;
                    s.Amount[0] = -1; s.Amount[1] = -1;
                });
            }, false, borrow ? "Take this loan now." : "Pay this back now.", no == null && act != null, no));
            CloseButton(vm, s, L.LeaveText ?? "Leave", L.Leave);
            vm.FooterText = "Less / More change the amount.      Esc - " + (L.LeaveText ?? "Leave");
        }

        internal static string Pct(double rate) { return (rate * 100.0).ToString("0.#", Inv) + "%"; }
    }
}
