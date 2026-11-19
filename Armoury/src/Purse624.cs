using System;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements;

namespace Armoury
{
    /// <summary>
    /// 624m-c - KASA RADY NA JEDNEJ KARCIE (klucz MergeCouncil624; wspolne czesci kart w Books624.cs). "The council's purse" (miasto) / "The castle's purse" (zamek)
    /// z zakladkami:
    ///  - Borrow / Repay: ta sama ksiega pozyczki rady co karta 622c (TownFolk.TlLedgerInfo624 + ShopCards622.FillLedgerSide - te same sprawdzenia i przelewy
    ///    TlPlayerBorrow / TlPlayerRepay). Borrow tam, gdzie stara opcja Borrow bylaby widoczna; Repay przy Borrow albo przy dlugu (stara opcja Repay).
    ///  - Contribute: wplata do kasy osady przez BEE TryPlayerContributeTreasury (projekt: ten sam prefiks BeeGifts.TryPre co menu BEE i ekrany BK - przelew
    ///    gracz -> kasa osady, zapas "wlasny", linia "BEE (E5/A5) wplata"). Wplata z karty tylko, gdy prawdziwa wplata jest czynna (BeeGifts.RealOn) i prefiks
    ///    BeeSeal (TownTryPre / CastleTryPre) naprawde siedzi na metodzie BEE - inaczej zloto poszloby do wirtualnego skarbca; wtedy przycisk otwiera stara opcje
    ///    BEE (ten sam skutek co dotad). Kwoty jak w dawnym oknie (miasto 10/50/100 tys., zamek 5/15/30 tys.), wyszarzenie z powodem z BeeGifts.CanPay.
    ///  - Gifts (miasto): notable osady (sila, relacja, przerwa po darze) i przycisk = stara opcja "Give gifts to the notables" (BeeGifts - kwoty, podzial, relacja).
    /// Zakladka Contribute / Gifts tylko, gdy stara opcja BEE bylaby widoczna (osada rodu gracza; BEE wczytany).
    /// </summary>
    internal static partial class Settle624
    {
        internal static bool PurseCardOn { get { return AffairsOn && MergeCouncil && ShopCards622.On; } }

        private static readonly int[] TownPay = { 10000, 50000, 100000 };   // jak okno kwot BeeGifts / BEE (SettlementActionService :195)
        private static readonly int[] CastlePay = { 5000, 15000, 30000 };   // jak okno kwot BeeGifts / BEE (SettlementActionService :350)

        private static string Ids(Settlement st, string town, string castle) { return st != null && st.IsCastle ? castle : town; }

        private static CardSt PurseOf(Settlement st)
        {
            var c = new CardSt { Place = st };
            if (st == null || !(st.IsTown || st.IsCastle)) return c;
            string borrow = Ids(st, "arm_townloan_borrow_town", "arm_townloan_borrow_castle"), repay = Ids(st, "arm_townloan_repay_town", "arm_townloan_repay_castle");
            string pay = Ids(st, "bee_town_treasury_contribute", "bee_castle_treasury_contribute");
            bool b = ProbeOption(borrow).Shown, r = ProbeOption(repay).Shown;
            if (b) AddTab(c, "Borrow", borrow, delegate (Card5VM vm, ShopCards622.Spec s, CardSt x) { FillLoan(vm, s, x, 0); });
            if (b || r) AddTab(c, "Repay", r ? repay : borrow, delegate (Card5VM vm, ShopCards622.Spec s, CardSt x) { FillLoan(vm, s, x, 1); });
            if (ProbeOption(pay).Shown) AddTab(c, "Contribute", pay, FillContribute);
            if (st.IsTown && ProbeOption("bee_town_notable_gift").Shown) AddTab(c, "Gifts", "bee_town_notable_gift", FillGifts);
            return c;
        }

        static partial void RegisterPurse624(CampaignGameStarter starter)
        {
            KeepConditions("arm_townloan_borrow_town", "arm_townloan_borrow_castle", "arm_townloan_repay_town", "arm_townloan_repay_castle",
                           "bee_town_treasury_contribute", "bee_castle_treasury_contribute", "bee_town_notable_gift");
            int n = 0;
            if (AddCardOption(starter, TownMenus.MenuAffairs, PurseTown, "The council's purse", delegate (MenuCallbackArgs a) { return PurseCond(a, 0); }, PurseCons)) n++;
            if (AddCardOption(starter, CastleMenus.MenuAffairs, PurseCastle, "The castle's purse", delegate (MenuCallbackArgs a) { return PurseCond(a, 1); }, PurseCons)) n++;
            Log.Info(PC + "kasa rady: opcje " + n + "/2 wpiete (klucz Merge Council 624 " + (AffairsOn && MergeCouncil ? "TAK" : "NIE") + ", karty ShopCards622 "
                     + (ShopCards622.On ? "TAK" : "NIE") + ") | wplata z karty: miasto " + PayRoute(false) + ", zamek " + PayRoute(true) + ".");
        }

        private static bool PurseCond(MenuCallbackArgs a, int kind)
        {
            try
            {
                a.optionLeaveType = GameMenuOption.LeaveType.Trade;
                if (!PurseCardOn) return false;
                var st = Settlement.CurrentSettlement;
                if (!Kind(st, kind)) return false;
                var c = PurseOf(st);
                if (c.Tabs.Count == 0) return false;
                a.Tooltip = Tip("The " + (kind == 0 ? "council's" : "castle folk's") + " purse on one parchment: " + Names(c) + ".");
                return true;
            }
            catch (Exception e) { CStumble("PurseCond", e); return false; }
        }

        private static void PurseCons(MenuCallbackArgs a)
        {
            try
            {
                var st = Settlement.CurrentSettlement;
                var c = PurseOf(st);
                if (c.Tabs.Count == 0) return;
                OpenCard("kasa-rady", st.IsCastle ? "The castle's purse" : "The council's purse", c, 0);
            }
            catch (Exception e) { CStumble("PurseCons", e); }
        }

        private static void FillLoan(Card5VM vm, ShopCards622.Spec s, CardSt c, int side)
        {
            ShopCards622.FillLedgerSide(vm, s, TownFolk.TlLedgerInfo624(c.Place), side);   // ksiega 622c: fakty, kwota, przycisk, Leave
        }

        // ------------------------------------------------------------ wplata do kasy osady

        private static Type BeeType(bool castle)
        {
            return QuartermasterLaw.FindType(castle ? "BetterEconomy.Behaviors.CastleEconomyCampaignBehavior" : "BetterEconomy.Behaviors.TownEconomyCampaignBehavior");
        }

        private static MethodInfo BeeTry(Type t)
        {
            return t == null ? null : AccessTools.Method(t, "TryPlayerContributeTreasury",
                new[] { typeof(Settlement), typeof(Hero), typeof(int), typeof(string).MakeByRefType() });
        }

        /// <summary>Wplata z karty mozliwa: prawdziwa wplata czynna i prefiks BeeSeal na metodzie BEE (inaczej null i powod do logu).</summary>
        private static MethodInfo PayMethod(bool castle, out string why)
        {
            why = null;
            if (!BeeGifts.RealOn) { why = "prawdziwa wplata nieczynna (Bee Player Gifts Real / Living Economy Sealed)"; return null; }
            var m = BeeTry(BeeType(castle));
            if (m == null) { why = "brak BEE TryPlayerContributeTreasury"; return null; }
            try
            {
                var info = Harmony.GetPatchInfo(m);
                string pre = castle ? "CastleTryPre" : "TownTryPre";
                if (info != null)
                    foreach (var p in info.Prefixes)
                        if (p != null && p.PatchMethod != null && p.PatchMethod.DeclaringType == typeof(BeeSeal) && p.PatchMethod.Name == pre) return m;
            }
            catch (Exception e) { CStumble("PatchInfo", e); }
            why = "prefiks BeeSeal na TryPlayerContributeTreasury niewpiety";
            return null;
        }

        private static string PayRoute(bool castle)
        {
            string why;
            return PayMethod(castle, out why) != null ? "karta (TryPlayerContributeTreasury + BeeGifts.TryPre)" : "stara opcja BEE (" + why + ")";
        }

        /// <summary>Wplata przez BEE TryPlayerContributeTreasury (prefiks BeeGifts.TryPre robi przelew); zdanie do karty.</summary>
        private static string PayNow(Settlement st, int amount, bool castle)
        {
            var me = Hero.MainHero;
            if (st == null || me == null) return "You cannot pay right now.";
            string why;
            var m = PayMethod(castle, out why);
            if (m == null) { Log.Info(PC + "wplata z karty niemozliwa (" + why + ")."); return "This payment cannot be made from here now."; }
            object inst = null;
            try { var pi = m.DeclaringType.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic); inst = pi != null ? pi.GetValue(null) : null; }
            catch (Exception e) { CStumble("BEE Instance", e); }
            if (inst == null) { Log.Info(PC + "wplata z karty niemozliwa (brak BEE Instance)."); return "This payment cannot be made from here now."; }
            int g0 = me.Gold;
            var args = new object[] { st, me, amount, null };
            bool ok = false;
            try { ok = (bool)m.Invoke(inst, args); }
            catch (Exception e) { CStumble("TryPlayerContributeTreasury", e); }
            int paid = g0 - me.Gold;
            string reason = args[3] as string;
            Log.Info(PC + "wplata z karty: " + (st.Name != null ? st.Name.ToString() : st.StringId) + " | kwota " + amount + " | wynik " + (ok ? "tak" : "nie")
                     + " | zeszlo z gracza " + paid + (reason != null ? " | powod: " + reason : ""));
            if (ok && paid > 0) return "You pay " + ShopCards622.Gold(paid) + " into the purse of " + (st.Name != null ? st.Name.ToString() : "this place") + ".";
            return string.IsNullOrEmpty(reason) ? "The payment could not be made." : reason;
        }

        private static void FillContribute(Card5VM vm, ShopCards622.Spec s, CardSt c)
        {
            var st = c.Place;
            bool castle = st != null && st.IsCastle;
            string opt = castle ? "bee_castle_treasury_contribute" : "bee_town_treasury_contribute";
            string name = st != null && st.Name != null ? st.Name.ToString() : "this place";
            string why;
            if (PayMethod(castle, out why) == null)
            {
                OptionTab(vm, s, opt, "Pay gold into the purse of " + name + ".", "Open the payment");
                return;
            }
            var p = ProbeOption(opt);
            var me = Hero.MainHero;
            ShopCards622.Head(vm, "The purse of " + name);
            ShopCards622.Fact(vm, "Your purse", ShopCards622.Gold(me != null ? me.Gold : 0));
            try { ShopCards622.Fact(vm, castle ? "Castle purse" : "Town purse", ShopCards622.Gold(st.SettlementComponent.Gold)); } catch { }
            int pick = -1;
            string first = null;
            foreach (int amt in castle ? CastlePay : TownPay)
            {
                string no;
                bool ok = BeeGifts.CanPay(st, me, amt, castle, out no);
                if (ok && (c.Pay == amt || pick < 0)) pick = amt;
                if (!ok && first == null) first = no;
                int a = amt;
                ShopCards622.Choice(vm, s, "Pay " + ShopCards622.Gold(amt), delegate { c.Pay = a; s.Note = null; }, ok, no,
                                    c.Pay == amt ? "Chosen now." : "Set the amount to " + ShopCards622.Gold(amt) + ".");
            }
            if (c.Pay > 0 && pick != c.Pay) c.Pay = -1;
            if (c.Pay < 0) c.Pay = pick;
            int now = c.Pay;
            var sb = new System.Text.StringBuilder();
            if (!string.IsNullOrEmpty(s.Note)) sb.Append(s.Note).Append("\n\n");
            sb.Append("Pay gold into the purse of ").Append(name).Append('.');
            if (p.Tip.Length > 0) sb.Append("\n\n").Append(p.Tip);
            vm.BodyTextValue = sb.ToString();
            string reason = now > 0 ? null : (p.Tip.Length > 0 && !p.Enabled ? p.Tip : first ?? "Nothing can be paid now.");
            vm.AddButton(new Card5ButtonVM("Pay " + (now > 0 ? ShopCards622.N(now) : ""), delegate
            {
                ShopCards622.Run(s, delegate { s.Note = PayNow(st, now, castle); c.Pay = -1; });
            }, false, "Pay this into the purse now.", now > 0, reason));
            ShopCards622.CloseButton(vm, s, "Close", null, true, false);
            vm.FooterText = "Esc - Close";
        }

        // ------------------------------------------------------------ dary dla notabli

        private static void FillGifts(Card5VM vm, ShopCards622.Spec s, CardSt c)
        {
            var st = c.Place;
            OptionTab(vm, s, "bee_town_notable_gift", "Gold for the notables of " + (st != null && st.Name != null ? st.Name.ToString() : "this place")
                      + ", shared by their power.", "Choose a gift", delegate (Card5VM v)
            {
                if (st == null || st.Notables == null) return;
                ShopCards622.Head(v, "The notables");
                int n = 0;
                foreach (var h in st.Notables)
                {
                    if (h == null || !h.IsAlive || !h.IsNotable || h == Hero.MainHero || (h.Clan != null && h.Clan == Clan.PlayerClan)) continue;
                    bool cool = false;
                    try { var bm = TaleWorlds.CampaignSystem.BarterSystem.BarterManager.Instance; cool = bm != null && !bm.CanPlayerBarterWithHero(h); } catch { }
                    ShopCards622.Fact(v, h.Name != null ? h.Name.ToString() : h.StringId, "power " + (int)h.Power + ", relation " + (int)h.GetRelationWithPlayer(),
                                      cool ? Card5RowVM.Loss : Card5RowVM.Plain, cool ? "Took your gift or a barter only lately - gets nothing this time." : null);
                    n++;
                }
                if (n == 0) ShopCards622.Fact(v, "Notables", "none here");
            });
        }
    }
}
