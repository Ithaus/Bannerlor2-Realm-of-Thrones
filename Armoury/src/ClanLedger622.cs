using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Workshops;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 622h - KSIEGA RODU NA KARCIE STYLU 5 (katalog docs/WIDOKI-STYL5-KATALOG.md, partia 5 "obok ekranow gry"; klucz MCM ClanLedger622).
    /// NOWA karta obok ekranu rodu gry (ekranu rodu nie ruszamy - BannerKings, RealisticCaptivity, NavalDLC, SideVillageFiefUi, pedzle ROT). Wejscie: przycisk
    /// "Ledger" nad zegarem paska mapy (MapBarLaunch619 - obok Army / Camp; widoczny przy kluczu ClanLedger622).
    /// Tresc (liczona RAZ przy otwarciu, tylko odczyt):
    ///  - zmiana dnia z czynnego modelu finansow (lancuch ROT -> BK -> NavalDLC, z liniami widoku Armoury - GoldForecast, wioski poboczne, prace okregu):
    ///    CalculateClanGoldChange(rod gracza, opisy TAK, pobranie NIE, szczegoly TAK) - ta sama suma co podpowiedz zlota na pasku (ta wola szczegoly NIE - linie
    ///    "Settlement income" i "Garrison and party" sa tu rozbite na lenna). Liczniki podgladu 305a przywrocone (CaravanSettle.Quiet622);
    ///  - LENNA: kazde miasto / zamek z liniami modelu, ktore nosza jego nazwe albo nazwe jego wsi (podatek, cla, wies, zaloga), plus dobrobyt, lojalnosc, zaloga
    ///    i zywnosc; linie bez lenna - "Other income" / "Other expenses" (zold druzyny, partie, karawany, najemnicy, BK, poprawki widoku 345 ...);
    ///  - warsztaty (kapital, zysk, wydatek dnia z modelu warsztatow), karawany (zloto handlowe, ludzie), wioski poboczne (SideVillageFief.ExpectEach - ta sama
    ///    liczba co zakladka Fiefs), dlugi (Bank w Braavos, rady miast, pozyczka korony na zold, okupy, reszta ksiegi DebtLadder, dlug wobec krolestwa gry) i staly
    ///    dochod (DebtLadder.DebtD - z tego licza sie raty).
    /// Otwarcie odlozone do klatki aplikacji (AppTick), pauza jak zbiorka armii (RegisterActiveStateDisableRequest), zdjeta przy zamknieciu i bezpiecznikiem.
    /// Karta zamyka sie przy zmianie ekranu/menu/starcie misji (Card5). Zadnego SwitchToMenu/ExitToLast, zadnych zmian zlota.
    /// </summary>
    internal static class ClanLedger622
    {
        internal const string P = "Ksiega rodu (622h): ";
        internal const string CardKey = "ksiega-rodu";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly object PauseToken = new object();

        private static bool _pending, _paused, _photo;
        private static int _pendingAt, _opens, _stumbles;
        private static string _from = "";

        internal static bool On { get { var s = Settings.Current; return s != null && s.ClanLedger622; } }
        internal static bool CardOpen { get { return Card5.IsOpen && Card5.Key == CardKey; } }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 8) Log.Error("ClanLedger622." + where + " (potkniecie " + _stumbles + ")", e);
        }

        /// <summary>Powod (po angielsku, dla gracza), czemu karty nie da sie teraz otworzyc; null - mozna.</summary>
        internal static string Blocked()
        {
            try
            {
                if (!On) return "The clan ledger is switched off in the mod settings (Clan Ledger Card).";
                if (Campaign.Current == null || Clan.PlayerClan == null || Hero.MainHero == null) return "No campaign is running.";
                var mp = MobileParty.MainParty;
                if (mp != null && mp.MapEvent != null) return "Not during a battle.";
                if (_pending || CardOpen) return "The clan ledger is already open.";
                return null;
            }
            catch (Exception e) { Stumble("Blocked", e); return "Not now."; }
        }

        internal static void Request(string from)
        {
            string why = Blocked();
            if (why != null)
            {
                try { InformationManager.DisplayMessage(new InformationMessage(why)); } catch { }
                return;
            }
            _pending = true; _from = from ?? ""; _pendingAt = Environment.TickCount;
        }

        private static void Pause(bool on)
        {
            try
            {
                var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
                if (on && !_paused && gsm != null) { gsm.RegisterActiveStateDisableRequest(PauseToken); _paused = true; }
                else if (!on && _paused) { _paused = false; if (gsm != null) gsm.UnregisterActiveStateDisableRequest(PauseToken); }
            }
            catch (Exception e) { _paused = false; Stumble("Pause", e); }
        }

        /// <summary>Co klatke aplikacji (SubModuleMain.Card5Tick): bezpiecznik pauzy, odlozone otwarcie.</summary>
        internal static void AppTick()
        {
            try
            {
                if (_paused && !CardOpen) Pause(false);
                if (!_pending) return;
                if (Campaign.Current == null) { _pending = false; return; }
                if ((Card5Ask.AnyActive() || (Card5.IsOpen && !CardOpen)) && unchecked(Environment.TickCount - _pendingAt) < 1500) return;
                _pending = false;
                string err = Card5Ask.AnyActive() ? "inne okienko na ekranie" : (Card5.IsOpen && !CardOpen) ? "inna karta otwarta (" + Card5.Key + ")" : Open(false);
                if (err != null)
                {
                    Log.Info(P + "karta nie weszla (" + err + ", z: " + _from + ").");
                    try { InformationManager.DisplayMessage(new InformationMessage("The clan ledger cannot open now.")); } catch { }
                }
            }
            catch (Exception e) { Stumble("AppTick", e); _pending = false; }
        }

        internal static void GameEnd() { _pending = false; Pause(false); }

        // ------------------------------------------------------------ napisy (po angielsku - widzi gracz)

        internal static string N(double v) { return Math.Round(v).ToString("N0", Inv); }
        internal static string Signed(double v) { long r = (long)Math.Round(v); return (r > 0 ? "+" : r < 0 ? "-" : "") + Math.Abs(r).ToString("N0", Inv); }
        internal static string Gold(double v) { return N(v) + " denars"; }
        internal static int Tone(double v) { return v >= 0.5 ? Card5RowVM.Gain : v <= -0.5 ? Card5RowVM.Loss : Card5RowVM.Plain; }
        internal static string Nm(TaleWorlds.Localization.TextObject t) { try { return t != null ? t.ToString() : "-"; } catch { return "?"; } }

        internal static string Cut(string s, int max)
        {
            s = (s ?? "").Replace('\n', ' ');
            return s.Length <= max ? s : s.Substring(0, Math.Max(1, max - 3)).TrimEnd() + "...";
        }

        internal static string DateText() { try { return CampMenuCard619.DateText(); } catch { return ""; } }

        // ------------------------------------------------------------ karta

        private sealed class Fief
        {
            public Town T;
            public string Name = "";
            public readonly List<string> Keys = new List<string>();
            public readonly List<KeyValuePair<string, float>> Lines = new List<KeyValuePair<string, float>>();
            public double Net;
        }

        private static string Open(bool photo)
        {
            var c = Clan.PlayerClan;
            if (c == null || Campaign.Current == null) return "brak rodu gracza";
            if (!photo) { string why = Blocked(); if (why != null && !why.StartsWith("The clan ledger is already", StringComparison.Ordinal)) return why; }
            Card5VM vm;
            try { vm = Build(c); }
            catch (Exception e) { Stumble("Build", e); return "wyjatek budowy karty " + e.GetType().Name; }
            _photo = photo;
            string err = Card5.Open(vm, null, CardKey, delegate (string how) { Pause(false); _photo = false; });
            if (err != null) { try { vm.OnFinalize(); } catch { } return err; }
            if (!photo) Pause(true);
            _opens++;
            Log.Info(P + "karta otwarta (z: " + (photo ? "zdjecie autotestu" : _from) + ") | sekcji " + vm.Sections.Count + " | otwarc w sesji " + _opens + ".");
            return null;
        }

        private static Card5VM Build(Clan c)
        {
            var fm = Campaign.Current.Models.ClanFinanceModel;
            ExplainedNumber en = CaravanSettle.Quiet622(delegate { return fm.CalculateClanGoldChange(c, true, false, true); });
            var lines = en.GetLines();
            double total = en.ResultNumber, inc = 0, exp = 0;

            // lenna: nazwa miasta/zamku i jego wsi
            var fiefs = new List<Fief>();
            foreach (var t in c.Fiefs)
            {
                if (t == null || t.Settlement == null) continue;
                var f = new Fief { T = t, Name = Nm(t.Name) };
                f.Keys.Add(f.Name);
                try { foreach (var v in t.Villages) if (v != null) f.Keys.Add(Nm(v.Name)); } catch { }
                fiefs.Add(f);
            }
            var otherInc = new List<KeyValuePair<string, float>>();
            var otherExp = new List<KeyValuePair<string, float>>();
            foreach (var ln in lines)
            {
                float v = ln.number;
                if (Math.Abs(v) < 0.5f) continue;
                if (v > 0) inc += v; else exp += v;
                string name = ln.name ?? "";
                Fief best = null; int bestLen = 0;
                foreach (var f in fiefs)
                    foreach (var k in f.Keys)
                        if (k.Length > bestLen && k.Length > 1 && name.IndexOf(k, StringComparison.Ordinal) >= 0) { best = f; bestLen = k.Length; }
                if (best != null) { best.Lines.Add(new KeyValuePair<string, float>(name, v)); best.Net += v; }
                else (v > 0 ? otherInc : otherExp).Add(new KeyValuePair<string, float>(name, v));
            }

            long gold = Hero.MainHero != null ? Hero.MainHero.Gold : 0;
            var vm = new Card5VM("Clan ledger", Nm(c.Name) + " - " + DateText());
            vm.IntroText = "Your purse holds " + Gold(gold) + ". Each day the clan " + (total >= 0 ? "gains " : "loses ") + Gold(Math.Abs(total))
                         + " (income " + Signed(inc) + ", expenses " + Signed(exp) + ").";

            // EACH DAY
            var day = new Card5SectionVM("Each day", Signed(total), true, Tone(total), "The same numbers as the gold tooltip on the top bar of the map - what the clan gains and spends in a day.");
            day.Add("Income", Signed(inc), Tone(inc));
            day.Add("Expenses", Signed(exp), Tone(exp));
            day.Add("Change each day", Signed(total), Tone(total));
            day.Add("Your purse", Gold(gold));
            if (total < -0.5 && gold > 0) day.Add("Purse lasts", N(Math.Floor(gold / -total)) + " days at this pace", gold / -total < 30 ? Card5RowVM.Loss : Card5RowVM.Plain);
            vm.AddSection(day);

            // FIEFS
            if (fiefs.Count > 0)
            {
                double fiefNet = 0; foreach (var f in fiefs) fiefNet += f.Net;
                var fs = new Card5SectionVM("Fiefs", fiefs.Count + (fiefs.Count == 1 ? " fief, " : " fiefs, ") + Signed(fiefNet) + " a day", true, Tone(fiefNet),
                                            "Each town and castle of your clan: its taxes, tariffs, villages and garrison wages. Open a line to see them.");
                fiefs.Sort(delegate (Fief a, Fief b) { return b.Net.CompareTo(a.Net); });
                foreach (var f in fiefs)
                {
                    var t = f.T;
                    var row = new Card5RowVM(Cut(f.Name + (t.IsTown ? " (town)" : " (castle)"), 40), Signed(f.Net) + " a day", Tone(f.Net));
                    foreach (var kv in f.Lines) row.Add(Cut(kv.Key, 44), Signed(kv.Value), Tone(kv.Value));
                    try { row.Add("Prosperity", N(t.Prosperity)); } catch { }
                    try { row.Add("Loyalty", N(t.Loyalty), t.Loyalty < 30f ? Card5RowVM.Loss : Card5RowVM.Plain); } catch { }
                    try
                    {
                        var g = t.GarrisonParty;
                        int men = g != null && g.MemberRoster != null ? g.MemberRoster.TotalManCount : 0;
                        row.Add("Garrison", N(men) + " men", men == 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                    }
                    catch { }
                    try { row.Add("Food in store", N(t.FoodStocks)); } catch { }
                    try { int vn = t.Villages != null ? t.Villages.Count : 0; if (vn > 0) row.Add("Villages", N(vn)); } catch { }
                    fs.Add(row);
                }
                vm.AddSection(fs);
            }

            // OTHER INCOME / EXPENSES
            AddLines(vm, "Other income", otherInc, "Income not tied to one fief: caravans and parties, the kingdom, mercenary pay, tribute, side villages and the other lines of the gold tooltip.");
            AddLines(vm, "Other expenses", otherExp, "Expenses not tied to one fief: the wages of your own party and of your clan's parties, caravans, mercenaries, tribute and the other lines of the gold tooltip.");

            try { Workshops(vm, c); } catch (Exception e) { Stumble("Build.workshops", e); }
            try { Caravans(vm, c); } catch (Exception e) { Stumble("Build.caravans", e); }
            try { SideVillages(vm); } catch (Exception e) { Stumble("Build.side", e); }
            try { Debts(vm, c); } catch (Exception e) { Stumble("Build.debts", e); }

            vm.FooterText = "Read only - nothing here is paid or changed. The game's clan screen stays as it is.";
            vm.AddButton(new Card5ButtonVM("Close", null, true, "Close the ledger (Enter or Esc)."), true, true);
            return vm;
        }

        private static void AddLines(Card5VM vm, string title, List<KeyValuePair<string, float>> list, string hint)
        {
            if (list.Count == 0) return;
            double sum = 0; foreach (var kv in list) sum += kv.Value;
            list.Sort(delegate (KeyValuePair<string, float> a, KeyValuePair<string, float> b) { return Math.Abs(b.Value).CompareTo(Math.Abs(a.Value)); });
            var s = new Card5SectionVM(title, Signed(sum) + " a day", false, Tone(sum), hint);
            foreach (var kv in list) s.Add(Cut(kv.Key, 46), Signed(kv.Value), Tone(kv.Value));
            vm.AddSection(s);
        }

        private static List<Hero> Members(Clan c)
        {
            var l = new List<Hero>();
            if (Hero.MainHero != null) l.Add(Hero.MainHero);
            try { foreach (var h in c.AliveLords) if (h != null && !l.Contains(h)) l.Add(h); } catch { }
            try { foreach (var h in c.Companions) if (h != null && !l.Contains(h)) l.Add(h); } catch { }
            return l;
        }

        private static void Workshops(Card5VM vm, Clan c)
        {
            var list = new List<Workshop>();
            foreach (var h in Members(c))
            {
                if (h.OwnedWorkshops == null) continue;
                foreach (Workshop w in h.OwnedWorkshops) if (w != null && !list.Contains(w)) list.Add(w);
            }
            if (list.Count == 0) return;
            long cap = 0; foreach (var w in list) cap += w.Capital;
            var s = new Card5SectionVM("Workshops", list.Count + (list.Count == 1 ? " workshop" : " workshops") + ", capital " + N(cap), false, Card5RowVM.Plain,
                                       "Workshops of your clan: their capital, what they made since they opened and what they spend each day. Their profit is paid with the clan's daily accounts.");
            foreach (var w in list)
            {
                string where = w.Settlement != null ? Nm(w.Settlement.Name) : "-";
                var row = new Card5RowVM(Cut(Nm(w.Name) + " in " + where, 40), "capital " + N(w.Capital), w.Capital < w.InitialCapital ? Card5RowVM.Loss : Card5RowVM.Plain);
                row.Add("Capital", Gold(w.Capital));
                row.Add("Capital at the start", Gold(w.InitialCapital));
                row.Add("Profit made", Gold(w.ProfitMade), w.ProfitMade > 0 ? Card5RowVM.Gain : Card5RowVM.Plain);
                try { row.Add("Spends each day", Gold(w.Expense), Card5RowVM.Loss); } catch { }
                if (w.Owner != null && w.Owner != Hero.MainHero) row.Add("Owner", Nm(w.Owner.Name));
                s.Add(row);
            }
            vm.AddSection(s);
        }

        private static void Caravans(Card5VM vm, Clan c)
        {
            var list = new List<MobileParty>();
            foreach (var h in Members(c))
            {
                if (h.OwnedCaravans == null) continue;
                foreach (var cv in h.OwnedCaravans) { var mp = cv != null ? cv.MobileParty : null; if (mp != null && mp.IsActive && !list.Contains(mp)) list.Add(mp); }
            }
            if (list.Count == 0) return;
            long tg = 0; foreach (var mp in list) tg += mp.PartyTradeGold;
            var s = new Card5SectionVM("Caravans", list.Count + (list.Count == 1 ? " caravan, " : " caravans, ") + N(tg) + " in trade gold", false, Card5RowVM.Plain,
                                       "Your clan's caravans and convoys: the gold they trade with and their men. What they bring home shows in Other income.");
            foreach (var mp in list)
            {
                var row = new Card5RowVM(Cut(Nm(mp.Name), 40), N(mp.PartyTradeGold) + " trade gold");
                try { if (mp.LeaderHero != null) row.Add("Led by", Nm(mp.LeaderHero.Name)); } catch { }
                try { row.Add("Men", N(mp.MemberRoster != null ? mp.MemberRoster.TotalManCount : 0)); } catch { }
                try { if (mp.Ships != null && mp.Ships.Count > 0) row.Add("Ships", N(mp.Ships.Count)); } catch { }
                try { row.Add("Where", mp.CurrentSettlement != null ? "in " + Nm(mp.CurrentSettlement.Name) : mp.IsCurrentlyAtSea ? "at sea" : "on the road"); } catch { }
                s.Add(row);
            }
            vm.AddSection(s);
        }

        private static void SideVillages(Card5VM vm)
        {
            if (!SideVillageFief.HasFief) return;
            var l = new List<KeyValuePair<SideVillageFief.Own, long>>();
            SideVillageFief.ExpectEach(l);
            if (l.Count == 0) return;
            long sum = 0; foreach (var kv in l) sum += kv.Value;
            var s = new Card5SectionVM("Side villages", l.Count + (l.Count == 1 ? " village, " : " villages, ") + "about " + N(sum) + " a day", false, Tone(sum),
                                       "Your side villages: each pays its share of its lord's tax - what the lord can give today.");
            foreach (var kv in l)
            {
                var o = kv.Key;
                string why; long due = SideVillageFief.Due(o, out why);
                var st = Settlement.Find(o.Dist);
                var row = new Card5RowVM(Cut(o.Name ?? "-", 40), kv.Value > 0 ? "about " + N(kv.Value) + " a day" : "nothing today", kv.Value > 0 ? Card5RowVM.Gain : Card5RowVM.Plain);
                row.Add("Lands of", st != null ? Nm(st.Name) : (o.Dist ?? "-"));
                if (due > kv.Value) row.Add("Its share of the tax", N(due) + " (the lord has less to give)", Card5RowVM.Loss);
                if (kv.Value <= 0 && !string.IsNullOrEmpty(why)) row.Add(Card5RowVM.Note(why));
                if (o.Price > 0) row.Add("Bought for", Gold(o.Price));
                s.Add(row);
            }
            vm.AddSection(s);
        }

        private static void Debts(Card5VM vm, Clan c)
        {
            var d = IronBank.DebtOf(c, false);
            long bank = d != null && d.Principal >= 1 ? (long)Math.Ceiling(d.Principal) : 0;
            long town = DebtLadder.TownDebt(c, null), crown = DebtLadder.CrownLoanOf(c), ransom = DebtLadder.RansomDebtOf(c), all = DebtLadder.OwedOf(c);
            long other = Math.Max(0, all - bank - town - crown - ransom);
            int kingdom = 0; try { kingdom = c.DebtToKingdom; } catch { }
            double steady = 0; try { steady = DebtLadder.DebtD(c); } catch { }
            long sum = all + Math.Max(0, kingdom);
            var s = new Card5SectionVM("Debts and loans", sum > 0 ? Gold(sum) + " owed" : "nothing owed", sum > 0, sum > 0 ? Card5RowVM.Loss : Card5RowVM.Plain,
                                       "What your clan owes: the Iron Bank, town councils and castle folk, the crown's loan toward war wages, ransoms and the rest.");
            if (bank > 0)
            {
                var r = new Card5RowVM("Iron Bank of Braavos", Gold(bank), Card5RowVM.Loss);
                r.Add("Rate", (d.Rate * 100).ToString("0.#", Inv) + "% a year");
                try { r.Add("Due by", CalendarText.DayStamp(d.DueDay)); } catch { }
                if (d.Missed > 0) r.Add("Missed instalments", d.Missed + " of 3", Card5RowVM.Loss);
                s.Add(r);
            }
            if (d != null && d.Defaulted) s.Add("Your name", "in the Bank's book of defaulters", Card5RowVM.Loss);
            if (town > 0) s.Add("Town councils and castle folk", Gold(town), Card5RowVM.Loss, "Loans from the folk of your towns and castles.");
            if (crown > 0) s.Add("The crown's war loan", Gold(crown), Card5RowVM.Loss, "While you serve that crown and it is at war, only its interest is due.");
            if (ransom > 0) s.Add("Ransoms", Gold(ransom), Card5RowVM.Loss);
            if (other > 0) s.Add("Wages owed and other debts", Gold(other), Card5RowVM.Loss);
            if (kingdom > 0) s.Add("Owed to your kingdom", Gold(kingdom), Card5RowVM.Loss);
            if (sum <= 0) s.Add(Card5RowVM.Note("Your clan owes nothing."));
            string stage = "-";
            try { stage = DebtLadder.StageOf(c); } catch { }
            if (stage == "zaleglosc") s.Add("Standing", "instalments missed", Card5RowVM.Loss);
            else if (stage == "zajecie") s.Add("Standing", "creditors take your villages' income", Card5RowVM.Loss);
            else if (stage == "wyprzedaz") s.Add("Standing", "creditors sell what you hold", Card5RowVM.Loss);
            else if (stage == "kredyt") s.Add("Standing", "paying on time");
            if (steady > 0) s.Add("Steady income", "about " + N(steady) + " a day", Card5RowVM.Plain, "Your instalments are counted from it.");
            vm.AddSection(s);
        }

        // ------------------------------------------------------------ autotest 618: zdjecie (prawdziwy rod gracza)

        internal static string PhotoOpen622()
        {
            if (!On) return "klucz Clan Ledger NIE";
            if (Card5.IsOpen) return "inna karta otwarta (" + Card5.Key + ")";
            if (Card5Ask.AnyActive()) return "okienko na ekranie";
            _from = "zdjecie";
            string err = Open(true);
            if (err != null) return err;
            try { if (Card5.Current != null) Card5.Current.ExpandAll(true); } catch { }
            return null;
        }

        internal static bool PhotoIsOpen { get { return _photo && CardOpen; } }

        internal static void PhotoClose()
        {
            if (_photo && CardOpen) Card5.Close("autotest zdjec");
            _photo = false;
        }
    }
}
