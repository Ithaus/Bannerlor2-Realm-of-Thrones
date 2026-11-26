using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements;

namespace Armoury
{
    /// <summary>
    /// 622c - POZYCZKA OD RADY MIASTA / LUDZI ZAMKU NA KARCIE KSIEGI (ShopCards622.Ledger, klucz ShopCards622). Opcje "Borrow from ..." / "Repay ..." w menu
    /// wlasnego miasta i zamku otwieraja karte (zakladka Borrow / Repay) zamiast okienka z trzema kwotami. Te same sprawdzenia (TlBorrowCheck) i te same
    /// przelewy (TlPlayerBorrow / TlPlayerRepay - same obcinaja kwote do mozliwej). Klucz NIE / karta nie wejdzie - dawne okienko (TlBorrowCons / TlRepayCons).
    /// </summary>
    internal static partial class TownFolk
    {
        private static void TlBorrowEntry622(MenuCallbackArgs args)
        {
            if (!ShopCards622.On) { TlBorrowCons(args); return; }
            var st = Settlement.CurrentSettlement;
            var spec = TlLedgerSpec622(st, 0);
            spec.Fallback = delegate { TlBorrowCons(args); };
            ShopCards622.Request(spec);
        }

        private static void TlRepayEntry622(MenuCallbackArgs args)
        {
            if (!ShopCards622.On) { TlRepayCons(args); return; }
            var st = Settlement.CurrentSettlement;
            var spec = TlLedgerSpec622(st, 1);
            spec.Fallback = delegate { TlRepayCons(args); };
            ShopCards622.Request(spec);
        }

        internal static ShopCards622.Spec TlLedgerSpec622(Settlement st, int tab)
        {
            string title = st != null ? TlWho(st) : "Town loan";
            var sp = ShopCards622.Ledger("pozyczka-miasta", title, tab, delegate { return TlLedger622(st); }, null, null, true);
            sp.CrestPlace = st;   // 299r4 (R3-69): herb miasta/zamku pozyczki
            return sp;
        }

        /// <summary>Osada do zdjecia autotestu: wlasne miasto/zamek gracza z kiesa ludu albo osada, ktorej gracz jest winien (null - brak).</summary>
        internal static Settlement TlPhotoPlace622()
        {
            try
            {
                var c = Clan.PlayerClan;
                if (c == null) return null;
                foreach (var f in c.Fiefs) { var st = f != null ? f.Settlement : null; if (st != null && (st.IsTown || st.IsCastle)) return st; }
                foreach (var st in Settlement.All)
                    if (st != null && (st.IsTown || st.IsCastle) && st.StringId != null && DebtLadder.On && DebtLadder.TownDebt(c, st.StringId) > 0) return st;
            }
            catch { }
            return null;
        }

        private static ShopCards622.LedgerInfo TlLedger622(Settlement st)
        {
            var L = new ShopCards622.LedgerInfo();
            var c = Clan.PlayerClan; var s = Settings.Current; var h = Hero.MainHero;
            if (st == null || c == null || s == null || h == null) throw new InvalidOperationException("brak osady");
            string who = TlWho(st), place = st.IsTown ? "town" : "castle";
            long owe = DebtLadder.On && st.StringId != null ? DebtLadder.TownDebt(c, st.StringId) : 0;
            long gold = Math.Max(0, h.Gold);
            bool own = st.OwnerClan == c && TownLoanOn && DebtLadder.PlayerOnLadder;
            TlPlace p = null; long room = 0; string why = null;
            if (!own) why = "Only the folk of your own town or castle lend to you.";
            else if (!TlBorrowCheck(st, c, s, out p, out room, out why)) room = 0;
            L.BorrowMax = room; L.BorrowNo = why;
            L.BorrowRate = TlRate(s); L.OweRate = TlRate(s);
            L.Owe = owe;
            L.RepayMax = Math.Min(owe, gold);
            L.RepayNo = owe <= 0 ? "You owe " + TlWhom(st) + " nothing." : gold <= 0 ? "You have no gold to repay." : null;
            L.Lead = own && why == null
                ? who + " will lend you up to " + ShopCards622.N(room) + " denars today at " + (100 * TlRate(s)).ToString("0.#", Inv) + " parts in 100 a year, against the rents the "
                  + place + " pays you - at most " + N0(TlRentDays(s)) + " days of them. The coin comes from the savings of "
                  + (st.IsTown ? "the townsfolk and the merchants' coffer" : "the castle folk") + ", never from their bread money. You pay it back out of your steady income: "
                  + "all your creditors together take at most " + (100 * Math.Max(0f, s.AllInstalmentsMaxShare)).ToString("0", Inv) + "% of it a day. Miss three instalments "
                  + "and your creditors take the income of your villages until all is paid."
                : (owe > 0 ? "You owe " + TlWhom(st) + " " + ShopCards622.N(owe) + " denars." : who + " keeps your account.");
            L.Head("Your account with " + TlWhom(st));
            L.Add("You owe them", ShopCards622.Gold(owe), owe > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
            L.Add("Rate", (100 * TlRate(s)).ToString("0.#", Inv) + "% a year", Card5RowVM.Plain, "Interest is added every day.");
            if (p != null)
            {
                L.Add("Most they may lend you", ShopCards622.Gold((long)Math.Floor(p.Limit)), Card5RowVM.Plain, N0(TlRentDays(s)) + " days of the rent the " + place + " pays you.");
                L.Add("They can spare today", ShopCards622.Gold(room), room > 0 ? Card5RowVM.Gain : Card5RowVM.Plain, "Never their bread money - only what they hold above it.");
            }
            L.Add("Your purse", ShopCards622.Gold(gold));
            var place2 = st;
            L.Borrow = delegate (long amt)
            {
                long before = DebtLadder.TownDebt(Clan.PlayerClan, place2.StringId);
                TlPlayerBorrow(place2, amt);
                long after = DebtLadder.TownDebt(Clan.PlayerClan, place2.StringId);
                return after > before ? TlWho(place2) + " lends you " + ShopCards622.Gold(after - before) + ". You owe them " + ShopCards622.Gold(after) + "."
                                      : TlWho(place2) + " has nothing to lend now.";
            };
            L.Repay = delegate (long amt)
            {
                long before = DebtLadder.TownDebt(Clan.PlayerClan, place2.StringId);
                TlPlayerRepay(place2, amt);
                long after = DebtLadder.TownDebt(Clan.PlayerClan, place2.StringId);
                return after <= 0 ? "Your debt to " + TlWhom(place2) + " is paid."
                                  : "You repay " + ShopCards622.Gold(Math.Max(0, before - after)) + ". You still owe " + ShopCards622.Gold(after) + ".";
            };
            return L;
        }
    }
}
