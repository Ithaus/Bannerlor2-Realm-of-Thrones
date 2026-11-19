using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 622b - ZDJECIA KART DECYZJI (autotest pod flaga CrashScribe/armoury-raport618.flag, StewardReport618 etapy 80-89). Kazda karta otwiera sie raz z prawdziwymi
    /// obiektami biezacej gry (oblezenie z mapy, krolestwa, rody, wladcy, oferty ziemi rodu, twierdza wroga) - jako karta zdjecia (Card5Ask.PhotoNext: przyciski bez
    /// akcji, bez pauzy, nigdy okienko gry). Funkcje wolajace tylko buduja dane karty (budowniczy kart *Deal622) - zadnych liczników, umow, stanu okien; wyjatek:
    /// ShowList/ShowDeal ziemi (licznik okien doby LandSale +1). Nie da sie (brak oblezenia na mapie, brak rodu z dwoma doroslymi itd.) - powod, zdjecie pominiete.
    /// </summary>
    internal static class DecisionPhotos622
    {
        internal static readonly string[] Names =
        {
            "okup-obronca", "okup-oblegajacy", "rody-do-korony", "unia-polnocy", "reach-do-korony", "sukcesja", "poslaniec",
            "ziemia-lista", "ziemia-oferta", "pozyczka-korony", "twierdza-374", "przejscie-384"
        };

        private static void Nop() { }

        /// <summary>Otwiera karte zdjecia nr i (null - w kolejce Card5Ask; inaczej powod pominiecia).</summary>
        internal static string Open(int i)
        {
            if (i < 0 || i >= Names.Length) return "brak zdjecia " + i;
            string name = "decyzja-" + Names[i];
            try
            {
                if (Campaign.Current == null) return "brak kampanii";
                string why;
                Card5Ask.PhotoNext(name);
                try { why = Build(i); }
                finally { Card5Ask.PhotoNextClear(); }
                if (why != null) return why;
                return Card5Ask.PhotoPending ? null : "karta nie w kolejce (szczegoly wyzej w logu)";
            }
            catch (Exception e) { Card5Ask.PhotoNextClear(); Card5.Stumble("DecisionPhotos622." + name, e); return "wyjatek " + e.GetType().Name; }
        }

        private static string Build(int i)
        {
            switch (i)
            {
                case 0: return Siege(false);
                case 1: return Siege(true);
                case 2: return Clans();
                case 3: return Union();
                case 4: return Reach();
                case 5: return Succession();
                case 6: return PrisonerTerms384.PhotoEnvoy622();
                case 7: return LandSale.PhotoLand622(false);
                case 8: return LandSale.PhotoLand622(true);
                case 9: return Loan();
                case 10: { var st = EnemyKeep(); if (st == null) return "brak twierdzy innego rodu"; SiegeSurrender374.MenuCard622(st, st.OwnerClan != null ? st.OwnerClan.Leader : null, true); return null; }
                case 11: { var st = EnemyKeep(); if (st == null) return "brak twierdzy innego rodu"; PrisonerTerms384.PhotoMenuCard622(st, st.OwnerClan != null ? st.OwnerClan.Leader : null); return null; }
            }
            return "nieznane zdjecie";
        }

        private static Settlement EnemyKeep()
        {
            Settlement best = null;
            foreach (var st in Settlement.All)
            {
                if (st == null || !st.IsFortification || st.OwnerClan == null || st.OwnerClan == Clan.PlayerClan || st.OwnerClan.Leader == null) continue;
                if (st.SiegeEvent != null) return st;
                if (best == null) best = st;
            }
            return best;
        }

        private static string Siege(bool besieger)
        {
            var mgr = Campaign.Current.SiegeEventManager;
            if (mgr == null) return "brak SiegeEventManager";
            SiegeRansom.Judge j = null;
            foreach (var ev in mgr.SiegeEvents)
            {
                if (ev == null || ev.BesiegerCamp == null) continue;
                j = SiegeRansom.Evaluate(ev.BesiegerCamp, null);
                if (j != null && j.K != null) break;
                j = null;
            }
            if (j == null) return "brak oblezenia na mapie (karta okupu potrzebuje prawdziwego obozu)";
            string town = Card5Deal.Nm(j.St);
            if (!besieger)
            {
                long folk = j.K.FolkSum;
                Card5Ask.Decide(new InquiryData("Ransom for " + town, "The besiegers of " + town + " demand " + Card5Deal.Gold(j.Ransom) + " to lift the siege. If they are paid, they leave; if you refuse, they will storm the walls.",
                    true, true, "Pay", "Refuse", Nop, Nop), SiegeRansom.DefenderDeal622(j, folk), true);
                return null;
            }
            int my = Card5Deal.PlayerMen();
            long mine = j.Men > 0 ? j.Ransom * my / Math.Max(1, j.Men + my) : j.Ransom;
            long lead = mine / 3, men = mine - lead;
            Card5Ask.Decide(new InquiryData("Ransom of " + town, "The people of " + town + " offer " + Card5Deal.Gold(j.Ransom) + " to see your army gone. Take the ransom and lift the siege?",
                true, true, "Accept", "Refuse", Nop, Nop), SiegeRansom.BesiegerDeal622(j, mine, men, lead, 0), true);
            return null;
        }

        private static void TwoRealms(out Kingdom a, out Kingdom b)
        {
            a = null; b = null;
            foreach (var k in Kingdom.All)
            {
                if (k == null || k.IsEliminated || k.Clans.Count < 2) continue;
                if (a == null || k.Clans.Count > a.Clans.Count) a = k;
            }
            if (a == null) return;
            foreach (var k in Kingdom.All)
            {
                if (k == null || k.IsEliminated || k == a) continue;
                if (b == null || (a.IsAtWarWith(k) && !a.IsAtWarWith(b))) b = k;
            }
        }

        /// <summary>623s3 (zdjecia at-623r karta5-decyzja-reach-do-korony: podtytul "The North" i wilk Starkow; -rody-do-korony: "The Reach" i roza
        /// Tyrellow): krolestwa zdjecia jak w prawdziwej karcie - po id z kodu wydarzenia (WarTruce/KingInTheNorth/ReachJoinsCrown); TwoRealms
        /// (najwiekszy i jego wrog) tylko, gdy ktoregos z nich w grze nie ma.</summary>
        private static void Realms(string idA, string idB, out Kingdom a, out Kingdom b)
        {
            a = Prologue.KingdomById(idA); b = Prologue.KingdomById(idB);
            if (a != null && !a.IsEliminated && b != null && !b.IsEliminated && a != b) return;
            TwoRealms(out a, out b);
        }

        private static string Clans()
        {
            Kingdom n, c;
            Realms(WarTruce.NorthId, WarTruce.CrownId, out n, out c);
            if (n == null || c == null) return "brak dwoch krolestw";
            var clans = new List<Clan>();
            foreach (var cl in n.Clans)
                if (cl != null && !cl.IsEliminated && cl != n.RulingClan && cl != Clan.PlayerClan && !cl.IsUnderMercenaryService && clans.Count < 6) clans.Add(cl);
            if (clans.Count == 0) return "brak rodow do pokazania";
            var names = new List<string>();
            foreach (var cl in clans) names.Add(Card5Deal.ClanTitle(cl));
            Card5Ask.Decide(new InquiryData("The North has surrendered",
                "Should the lords of the North from outside the northern lands (" + string.Join(", ", names.ToArray()) + ") swear fealty to the crown?", true, true, "Yes", "No", Nop, Nop),
                WarTruce.ClansDeal622(n, c, clans), true);
            return null;
        }

        private static void Count(Kingdom k, out int clans, out int fiefs, out int parties, out int men)
        {
            clans = fiefs = parties = men = 0;
            foreach (var cl in k.Clans)
            {
                if (cl == null || cl.IsEliminated) continue;
                clans++; fiefs += cl.Fiefs.Count;
                foreach (var w in cl.WarPartyComponents)
                {
                    var mp = w != null ? w.MobileParty : null;
                    if (mp == null || !mp.IsActive) continue;
                    parties++;
                    if (mp.MemberRoster != null) men += mp.MemberRoster.TotalHealthyCount;
                }
            }
        }

        private static string Union()
        {
            Kingdom river, north;
            Realms(KingInTheNorth.NorthId, KingInTheNorth.RiverId, out north, out river);
            if (north == null || river == null) return "brak dwoch krolestw";
            int clans, fiefs, parties, men;
            Count(river, out clans, out fiefs, out parties, out men);
            Card5Ask.Decide(new InquiryData("The King in the North and the Trident",
                "Before Riverrun the river lords kneel to Robb Stark as the northmen did before them. (Autotest photo: the numbers are those of " + Card5Deal.Nm(river) + " today.)", true, false, "Continue", null, Nop, null),
                KingInTheNorth.UnionDeal622(river, north, clans, clans, 0, fiefs, parties, men, null), true);
            return null;
        }

        private static string Reach()
        {
            Kingdom crown, reach;
            Realms(ReachJoinsCrown.CrownId, ReachJoinsCrown.ReachId, out crown, out reach);
            if (crown == null || reach == null) return "brak dwoch krolestw";
            int clans, fiefs, parties, men;
            Count(reach, out clans, out fiefs, out parties, out men);
            var r = new KingInTheNorth.FoldResult { Clans = clans, Moved = clans, Fiefs1 = fiefs, Parties1 = parties, Men1 = men };
            Card5Ask.Decide(new InquiryData("The Reach Bends the Knee",
                "After the Blackwater, House Tyrell and the lords of the Reach swear fealty to the Iron Throne. (Autotest photo: the numbers are those of " + Card5Deal.Nm(reach) + " today.)", true, false, "Continue", null, Nop, null),
                ReachJoinsCrown.FoldDeal622(r, crown, null), true);
            return null;
        }

        private static string Succession()
        {
            foreach (var cl in Clan.All)
            {
                if (cl == null || cl.IsEliminated || cl == Clan.PlayerClan || cl.Leader == null || !cl.Leader.IsAlive || cl.IsMinorFaction) continue;
                Hero rival = null;
                foreach (var h in cl.Heroes)
                    if (h != null && h != cl.Leader && h.IsAlive && !h.IsChild && h != Hero.MainHero && h.Age >= 18) { rival = h; break; }
                if (rival == null) continue;
                string hn = Card5Deal.Nm(cl.Leader), rn = Card5Deal.Nm(rival);
                var rows = new List<InquiryElement>
                {
                    new InquiryElement("heir", "Stand with " + hn, null, true, hn + " will think better of you and " + rn + " worse. The house is more likely to make its peace."),
                    new InquiryElement("rival", "Speak for " + rn, null, true, rn + " will think better of you and " + hn + " worse. The house is less likely to make its peace."),
                    new InquiryElement("none", "Stay out of it", null, true, "You take no side.")
                };
                Card5Ask.Decide(new MultiSelectionInquiryData("A house divided", "The house of " + Card5Deal.ClanTitle(cl) + " is divided over the succession. " + rn + " will not bow to " + hn + ".",
                    rows, false, 1, 1, "Decide", null, delegate (List<InquiryElement> _) { }, null), FuneralRites.SuccDeal622(cl, cl.Leader, rival, null, null), true);
                return null;
            }
            return "brak rodu z dwoma doroslymi";
        }

        private static string Loan()
        {
            var s = Settings.Current;
            if (s == null) return "brak ustawien";
            Kingdom k = Clan.PlayerClan != null ? Clan.PlayerClan.Kingdom : null;
            if (k == null) foreach (var x in Kingdom.All) if (x != null && !x.IsEliminated) { k = x; break; }
            if (k == null) return "brak krolestwa";
            long limit = 0, owed = 0;
            try { limit = (long)Math.Floor(Math.Max(0, Math.Min(728, s.RoyalWarWageLoanLimitDays)) * Math.Max(0, DebtLadder.DebtD(Clan.PlayerClan))); } catch { limit = 0; }
            try { owed = DebtLadder.CrownLoanOf(Clan.PlayerClan); } catch { owed = 0; }
            long want = Math.Max(0, limit - owed);
            Card5Ask.Decide(new InquiryData("A loan from the crown", "Your house has served its free days in the armies of " + Card5Deal.Nm(k) + " this year. The crown no longer gives war wages away - it lends them, and only to houses in need. (Autotest photo: the sum is the room under your limit today.)",
                true, true, "Accept the loan", "Refuse", Nop, Nop), CrownWarLoan431.LoanDeal622(s, k, want, limit), true);
            return null;
        }
    }

    internal static partial class PrisonerTerms384
    {
        /// <summary>622b zdjecie: karta poslanca z wladcami w zasiegu (bez wladcow gracza - wszyscy wladcy krolestw), przyciski bez akcji.</summary>
        internal static string PhotoEnvoy622()
        {
            var list = EnvoyRulers();
            if (list.Count == 0)
                foreach (var k in Kingdom.All)
                    if (k != null && !k.IsEliminated && k.Leader != null && k.Leader != Hero.MainHero && list.Count < 6) list.Add(k.Leader);
            var rows = new List<InquiryElement>();
            foreach (var r in list)
            {
                double h = EnvoyHours(r);
                rows.Add(new InquiryElement(r.StringId, Name(r) + " of " + Realm(r.MapFaction) + (h >= 0 ? " - " + RideText(h) : ""), null, h >= 0,
                                            h >= 0 ? "Your envoy rides to " + Name(r) + " (" + RideText(h) + ")." : "Your envoy cannot reach him now."));
            }
            if (rows.Count == 0) return "brak wladcow";
            var st = Settlement.CurrentSettlement;
            // 623s3 (zdjecie at-623r karta5-decyzja-poslaniec: "Rides from -"): w grze poslaniec wyjezdza z osady, w ktorej jestes (opcja menu osady);
            // zdjecie robione na mapie - osada, w ktorej druzyna byla ostatnio
            if (st == null) try { var mp = TaleWorlds.CampaignSystem.Party.MobileParty.MainParty; st = mp != null ? mp.LastVisitedSettlement : null; } catch { st = null; }
            Card5Ask.Decide(new MultiSelectionInquiryData("Send an envoy",
                "Choose the ruler your envoy rides to. One envoy at a time; it costs nothing but time.", rows, true, 1, 1, "Send", "Back", delegate (List<InquiryElement> _) { }, null),
                EnvoyDeal622(rows, st, null, null), true);
            return null;
        }

        /// <summary>622b zdjecie: karta nad menu arm384_pass bez umowy (same warunki ogolne).</summary>
        internal static void PhotoMenuCard622(Settlement st, Hero lord) { MenuCard622(st, lord, null, true); }
    }

    internal static partial class LandSale
    {
        /// <summary>622b zdjecie: oferty ziemi pierwszego rodu, ktory cos ma (lista albo rachunek pierwszej oferty) - prawdziwe okna, akcje nie biegna (karta zdjecia).</summary>
        internal static string PhotoLand622(bool deal)
        {
            // 623s3 (zdjecie at-623r karta5-decyzja-ziemia-oferta: same zera i "Buy" przy ziemi, ktorej rod nie sprzedaje): rachunek tylko oferty na sprzedaz
            // (w grze rachunek otwiera sie tylko z niej - wiersze "does not sell" sa wylaczone); lista - najpierw rod, ktory cos sprzedaje
            for (int pass = 0; pass < 2; pass++)
                foreach (var c in Clan.All)
                {
                    if (c == null || c.IsEliminated || c == Clan.PlayerClan || c.Leader == null || !c.Leader.IsAlive || c.IsMinorFaction) continue;
                    if (c.Fiefs.Count == 0) continue;
                    var l = OffersOf(c.Leader);
                    if (l.Count == 0) continue;
                    Offer o = null;
                    foreach (var x in l) if (x.Ok) { o = x; break; }
                    if (o == null && pass == 0) continue;
                    if (!deal) { ShowList("Land of " + HouseOf(c), l); return null; }
                    if (o == null) return "zaden rod nie sprzedaje dzis ziemi (rachunek tylko z oferty na sprzedaz)";
                    ShowDeal(o);
                    return null;
                }
            return "brak rodu z ziemia do pokazania";
        }
    }
}
