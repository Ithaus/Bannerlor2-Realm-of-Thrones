using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;

namespace Armoury
{
    /// <summary>
    /// 622c - BANK W BRAAVOS NA KARCIE KSIEGI (ShopCards622.Ledger, klucz ShopCards622). Karta nad menu arm_iron_bank (otwiera sie sama w menu Banku) i z opcji
    /// "Ask for a loan" / "Repay what you owe" (zakladka Borrow / Repay). Te same sprawdzenia i ta sama wyplata/splata co dawne okienko (BorrowNow / RepayNow);
    /// po wyplacie/splacie menu Banku od nowa (SwitchToMenu(Menu) - jak dawne okienko). Klucz NIE / karta nie wejdzie - dawne okienka BorrowDialog / RepayDialog.
    /// </summary>
    internal static partial class IronBank
    {
        private static void BorrowEntry622(int tab)
        {
            if (!ShopCards622.On) { if (tab == 0) BorrowDialog(); else RepayDialog(); return; }
            var spec = LedgerSpec622(tab);
            spec.Fallback = tab == 0 ? (Action)BorrowDialog : RepayDialog;
            ShopCards622.Request(spec);
        }

        internal static ShopCards622.Spec LedgerSpec622(int tab)
        {
            return ShopCards622.Ledger("bank", "The Iron Bank of Braavos", tab, Ledger622, null, Menu, true);
        }

        private static ShopCards622.LedgerInfo Ledger622()
        {
            var c = Clan.PlayerClan;
            var d = Of(c, false);
            var L = new ShopCards622.LedgerInfo();
            L.Lead = BankText();
            int lim = Limit(c);
            int room = Math.Max(0, lim - (int)(d != null ? d.Principal : 0));
            string no = null;
            if (DebtLadder.PlayerOnLadder && !DebtLadder.CanBorrow(c, out no)) { no = (no ?? "").Trim(); if (no.Length == 0) no = "The Iron Bank will not lend you now."; }
            else no = null;
            if (no == null && room <= 0) no = "The Iron Bank will not lend you more.";
            L.BorrowMax = room; L.BorrowNo = no;
            L.BorrowRate = RateFor(c, d);
            L.BorrowFee = Math.Max(0f, Settings.Current.IronBankLoanFeePercent) / 100.0;   // jak Lend: d.Principal += amount + fee
            long owe = d != null && d.Principal >= 1 ? (long)Math.Ceiling(d.Principal) : 0;
            long gold = ShopCards622.PlayerGold();
            L.Owe = owe; L.OweRate = d != null ? d.Rate : 0;
            L.RepayMax = Math.Min(owe, gold);
            L.RepayNo = owe <= 0 ? "You owe the Iron Bank nothing." : gold <= 0 ? "You have no gold to repay." : null;
            L.Head("Your account with the Bank");
            L.Add("Lending limit", ShopCards622.Gold(lim), Card5RowVM.Plain, "What the keyholders will lend your house in all.");
            L.Add("Still to borrow", ShopCards622.Gold(room), room > 0 ? Card5RowVM.Gain : Card5RowVM.Plain);
            L.Add("Rate for a new loan", ShopCards622.Pct(L.BorrowRate) + " a year");
            if (L.BorrowFee > 0) L.Add("Fee on a new loan", ShopCards622.Pct(L.BorrowFee), Card5RowVM.Loss, "Added to what you owe when you borrow.");
            if (owe > 0)
            {
                L.Add("You owe", ShopCards622.Gold(owe), Card5RowVM.Loss);
                L.Add("Your rate", ShopCards622.Pct(d.Rate) + " a year");
                L.Add("Due by", CalendarText.DayStamp(d.DueDay), Card5RowVM.Plain, "The Bank takes its instalment every day.");
                if (d.Missed > 0) L.Add("Missed instalments", d.Missed + " of 3", Card5RowVM.Loss, "At three the Bank calls you a defaulter.");
            }
            if (d != null && d.Defaulted) L.Add("Your name", "in the book of defaulters", Card5RowVM.Loss);
            L.Add("Your purse", ShopCards622.Gold(gold));
            L.Borrow = delegate (long amt)
            {
                var c2 = Clan.PlayerClan;
                int got = BorrowNow(c2, Of(c2, false), (int)Math.Min(int.MaxValue, amt));
                if (ShopCards622.CurrentMenu() == Menu) GameMenu.SwitchToMenu(Menu);   // jak dawne okienko (zwykle menu)
                return got > 0 ? "The Iron Bank lends you " + ShopCards622.Gold(got) + "." : "The Iron Bank lends you nothing.";
            };
            L.Repay = delegate (long amt)
            {
                var c2 = Clan.PlayerClan;
                var d2 = Of(c2, false);
                if (d2 == null || d2.Principal < 1) return "You owe the Iron Bank nothing.";
                int pay = RepayNow(c2, d2, (int)Math.Min(int.MaxValue, amt));
                if (ShopCards622.CurrentMenu() == Menu) GameMenu.SwitchToMenu(Menu);
                return "You repay " + ShopCards622.Gold(pay) + " to the Iron Bank." + (d2.Principal < 1 ? " Your debt is paid." : "");
            };
            L.LeaveText = "Leave";
            L.Leave = delegate { Card5Ask.RunMenuOption(Menu, "arm_iron_bank_leave"); };
            return L;
        }
    }
}
