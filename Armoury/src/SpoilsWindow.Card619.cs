using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>
    /// 619a - OKNO LUPU NA KARCIE STYLU 5 (katalog A3: reskin, OWN). Te same warunki pokazania co dotad (Step/Gate/SkipWhy bez zmian), ten sam raport
    /// i ta sama tresc (Build - liczby jak w starym oknie), inny wyglad: wspolna karta Card5 z prefabem ArmSpoilsCard5.xml (pergamin, herb gracza).
    /// Sekcje rozwijane (znak w ramce): Coin, Gear (grupy - rozwiniecie z lista sztuk), Finest spoils, Prisoners (oddzialy i lordowie z imion),
    /// Losses, Fame, Left on the field (z ekranu trofeow + przyczyny z pomiaru LootTally - Rep.Why). Tylko odczyt, przycisk Done (Enter i Esc).
    /// Turniej: sekcje turnieju (The lists, Coin, The prize and the arms, Losses, Fame, Finest spoils).
    /// Klucz MCM SpoilsWindowCard619 (TAK): NIE albo karta nie weszla (brak prefabu/pergaminu, wyjatek) - stare okno ArmSpoilsWindow.xml jak dotad.
    /// Proba obrazkow lupu (SpoilsAtlas - wymuszony sprite 640x360) zawsze w starym oknie; proba zdjec okien (WindowPhotos 5-7) - karta, gdy klucz TAK.
    /// </summary>
    internal static partial class SpoilsWindow
    {
        private const string CardMovie = "ArmSpoilsCard5";
        private const string CardKey = "lup";
        private static bool _cardOpen;
        private static SpoilsReport.Rep _lastReal;   // ostatni prawdziwy raport pokazany w sesji (zdjecie karty w autotescie 618)
        private static readonly CultureInfo CInv = CultureInfo.InvariantCulture;

        private static bool CardWanted()
        {
            var s = Settings.Current;
            return s != null && s.SpoilsWindowCard619;
        }

        /// <summary>Przyczyny "Left on the field" z pomiaru LootTally (bitwy raportu) - dopisane do Rep.Why (wiele wywolan sumuje, zabrane bitwy znikaja).</summary>
        private static void TakeWhy(SpoilsReport.Rep r)
        {
            try
            {
                if (r == null || r.Test || r.Kind == SpoilsReport.KTourney) return;
                var w = LootTally.TakeReasons(r.Mes);
                if (w == null) return;
                if (r.Why == null) r.Why = new long[LootTally.WCols];
                for (int i = 0; i < LootTally.WCols && i < w.Length; i++) r.Why[i] += w[i];
            }
            catch (Exception e) { Stumble("TakeWhy", e); }
        }

        /// <summary>null - karta otwarta; inaczej powod (okno wola stare okno).</summary>
        private static string ShowCard(SpoilsReport.Rep r, Content c, bool photo)
        {
            if (!photo) TakeWhy(r);
            Card5VM vm;
            try { vm = BuildCard(r, c); }
            catch (Exception e) { Stumble("BuildCard", e); return "wyjatek budowy karty " + e.GetType().Name; }
            RemoveLayer();   // nigdy dwoch warstw naraz (stare okno nie powinno byc otwarte - bezpiecznik)
            _closeKey = null;
            _fileSprite = null;   // pergamin karty zwalnia Card5
            string why = Card5.Open(vm, CardMovie, CardKey, OnCardClosed);
            if (why != null) { try { vm.OnFinalize(); } catch { } return why; }
            _cardOpen = true;
            LastPicture = "karta 5 (pergamin z herbem)";
            return null;
        }

        private static void OnCardClosed(string how)
        {
            if (!_cardOpen) return;
            _cardOpen = false;
            _photo = false;
            FinishShown("zamkniete: " + how);
        }

        /// <summary>Co klatke, gdy karta otwarta: bezpiecznik autotestu (jak FrameTick starego okna) i zgodnosc z Card5.</summary>
        private static void CardTick()
        {
            try
            {
                if (!Card5.IsOpen || Card5.Key != CardKey) { OnCardClosed("karta zamknieta poza oknem lupu"); return; }
                double lim = _photo ? PhotoCloseSec : AutotestCloseSec;
                if (Autotest() && Sec(_openedAt) >= lim) Close("autotest " + lim.ToString("0.0", CInv) + " s");
            }
            catch (Exception e) { Stumble("CardTick", e); }
        }

        // ------------------------------------------------------------ autotest 618/619: zdjecie karty lupu

        /// <summary>619a (StewardReport618 - plik armoury-raport618.flag): karta lupu z ostatnim prawdziwym raportem sesji, a bez niego z raportem probnym
        /// (WindowPhotos.TestRep krok 5). null - otwarta (note - skad dane); inaczej powod pominiecia.</summary>
        internal static string PhotoCard619(out string note)
        {
            note = null;
            if (!CardWanted()) return "klucz Spoils Window As Parchment Card NIE";
            if (Busy || SpoilsReport.AnyReady) return "okno lupu zajete albo raport czeka";
            SpoilsReport.Rep r = _lastReal;
            if (r != null) note = "dane prawdziwe - raport " + r.Id + " (" + TitleOf(r) + ")";
            else
            {
                string n;
                try { r = WindowPhotos.TestRep(5, out n); } catch (Exception e) { Stumble("PhotoCard619.TestRep", e); r = null; n = null; }
                if (r == null) return "brak raportu (ani prawdziwego, ani probnego)";
                note = "dane PROBNE (w tej sesji nie bylo okna lupu) - " + n;
            }
            string why = ShowPhoto(r);
            if (why != null) return why;
            if (!_cardOpen) { ClosePhoto(); return "karta nie weszla - otwarte stare okno (zamkniete)"; }
            return null;
        }

        /// <summary>619a: rozwija/zwija wszystkie sekcje karty lupu (zdjecie).</summary>
        internal static void PhotoExpandAll()
        {
            try { if (_cardOpen && Card5.Current != null) Card5.Current.ExpandAll(true); } catch (Exception e) { Stumble("PhotoExpandAll", e); }
        }

        // ------------------------------------------------------------ tresc karty

        private static string Pcs(long n) { return N(n) + (n == 1 ? " piece" : " pieces"); }

        private static int Tone(long v) { return v > 0 ? Card5RowVM.Gain : v < 0 ? Card5RowVM.Loss : Card5RowVM.Plain; }

        private static int ToneOf(string value)
        {
            if (string.IsNullOrEmpty(value)) return Card5RowVM.Plain;
            string v = value.TrimStart('~', ' ');
            if (v.StartsWith("+", StringComparison.Ordinal)) return Card5RowVM.Gain;
            if (v.StartsWith("-", StringComparison.Ordinal)) return Card5RowVM.Loss;
            return Card5RowVM.Plain;
        }

        private static Section Find(Content c, string title)
        {
            foreach (var s in c.Sections) if (s.Title == title) return s;
            return null;
        }

        /// <summary>Wiersze sekcji tresci na karte: wiersz z etykieta od dwoch spacji to rozwiniecie poprzedniego (np. "from your purse / your men's purse").</summary>
        private static void CopyRows(Section from, Card5SectionVM to)
        {
            if (from == null) return;
            Card5RowVM last = null;
            foreach (var row in from.Rows)
            {
                string label = row.Label ?? "";
                if (last != null && label.StartsWith("  ", StringComparison.Ordinal)) { last.Add(label.Trim(), row.Value, ToneOf(row.Value)); continue; }
                last = to.Add(label, row.Value, ToneOf(row.Value));
            }
        }

        internal static Card5VM BuildCard(SpoilsReport.Rep r, Content c)
        {
            var vm = new Card5VM(c.Title, r.Date ?? "");
            vm.KeepOnMenuChange = true;   // Recenzja 619: jak dawne okno - zamyka tylko zmiana ekranu (raport nie liczy sie jako pokazany po samej zmianie menu)
            vm.IntroText = c.Place ?? "";
            vm.FooterText = c.Total ?? "";
            var done = new Card5ButtonVM("Done", null, true, "Close the account of the spoils (Enter or Esc).");
            vm.AddButton(done, true, true);
            var used = new HashSet<string>(StringComparer.Ordinal);
            if (r.Kind == SpoilsReport.KTourney) TourneySections(vm, r, c, used);
            else BattleSections(vm, r, c, used);
            // sekcje tresci, ktorych karta nie zna (gdyby Build dostal nowa) - jak sa
            foreach (var s in c.Sections)
            {
                if (used.Contains(s.Title)) continue;
                var cs = new Card5SectionVM(s.Title, "");
                CopyRows(s, cs);
                if (cs.Count > 0) vm.AddSection(cs);
            }
            return vm;
        }

        private static void BattleSections(Card5VM vm, SpoilsReport.Rep r, Content c, HashSet<string> used)
        {
            // COIN (wiersze Build bez zmian; podsumowanie = do kiesy gracza teraz)
            var coinSrc = Find(c, "Coin"); used.Add("Coin");
            long purse = r.CoinTotal;
            var coin = new Card5SectionVM("Coin", (purse >= 0 ? "+" : "-") + N(Math.Abs(purse)) + " denars", true, Tone(purse),
                                          "Coin that came to your purse now, what your men keep as their pay, and what the crown and the king will take or give at dawn.");
            CopyRows(coinSrc, coin);
            if (coin.Count > 0) vm.AddSection(coin);

            // GEAR - grupy jak w Build; rozwiniecie grupy = sztuki wedlug wartosci
            used.Add("Gear and goods");
            var groups = new List<SpoilsReport.Gain>[GroupNames.Length];
            var gn = new long[GroupNames.Length]; var gw = new long[GroupNames.Length];
            foreach (var g in r.Gear.Values)
            {
                if (g == null || g.E.Item == null || g.N <= 0) continue;
                int k = GroupOf(g.E.Item);
                if (groups[k] == null) groups[k] = new List<SpoilsReport.Gain>();
                groups[k].Add(g);
                gn[k] += g.N; gw[k] += (long)Math.Max(0, g.E.ItemValue) * g.N;
            }
            long allN = 0, allW = 0;
            for (int k = 0; k < GroupNames.Length; k++) { allN += gn[k]; allW += gw[k]; }
            var gear = new Card5SectionVM("Gear", allN > 0 ? Pcs(allN) + ", worth " + N(allW) : "", false, Card5RowVM.Plain,
                                          "Arms, armour, horses and goods your party carried off. Open a line to see each piece.");
            for (int k = 0; k < GroupNames.Length; k++)
            {
                if (gn[k] <= 0) continue;
                var row = gear.Add(GroupNames[k] + ": " + Pcs(gn[k]), "worth " + N(gw[k]));
                var list = groups[k];
                list.Sort(delegate (SpoilsReport.Gain a, SpoilsReport.Gain b) { return ((long)b.E.ItemValue * b.N).CompareTo((long)a.E.ItemValue * a.N); });
                int shown = 0; long restN = 0, restW = 0;
                foreach (var g in list)
                {
                    long w = (long)Math.Max(0, g.E.ItemValue) * g.N;
                    if (shown < 14) { row.Add(Cut(ElName(g.E) + (g.N > 1 ? " x" + N(g.N) : ""), 44), N(w)); shown++; }
                    else { restN += g.N; restW += w; }
                }
                if (restN > 0) row.Add("Other pieces: " + N(restN), N(restW));
            }
            if (gear.Count > 0) vm.AddSection(gear);

            // FINEST SPOILS
            FinestSection(vm, c);

            // PRISONERS
            used.Add("Prisoners");
            int troops = r.TroopCount;
            if (troops + r.Lords.Count > 0 || r.RansomWorth > 0)
            {
                var pris = new Card5SectionVM("Prisoners", N(troops + r.Lords.Count) + " taken", false, Card5RowVM.Plain,
                                              "Captives your party took. The ransom is only an estimate of what they would fetch.");
                if (troops > 0)
                {
                    var tr = pris.Add("Soldiers taken", N(troops));
                    var tl = new List<KeyValuePair<CharacterObject, int>>(r.Troops);
                    tl.Sort(delegate (KeyValuePair<CharacterObject, int> a, KeyValuePair<CharacterObject, int> b) { return b.Value.CompareTo(a.Value); });
                    int shown = 0, rest = 0;
                    foreach (var kv in tl)
                    {
                        if (kv.Key == null || kv.Value <= 0) continue;
                        if (shown < 12) { string nm; try { nm = kv.Key.Name != null ? kv.Key.Name.ToString() : kv.Key.StringId; } catch { nm = "-"; } tr.Add(Cut(nm, 44), N(kv.Value)); shown++; }
                        else rest += kv.Value;
                    }
                    if (rest > 0) tr.Add("Others", N(rest));
                }
                if (r.Lords.Count > 0)
                {
                    var lr = pris.Add("Lords and ladies taken", N(r.Lords.Count));
                    foreach (var h in r.Lords) lr.Add(Cut(SpoilsReport.Nm(h), 44), "");
                }
                if (r.RansomWorth > 0) pris.Add("Ransom if bought out (estimate)", "~" + N(r.RansomWorth) + " denars");
                if (pris.Count > 0) vm.AddSection(pris);
            }

            // LOSSES
            used.Add("The cost");
            if (r.Fallen + r.Wounded > 0)
            {
                var loss = new Card5SectionVM("Losses", N(r.Fallen) + " fallen", false, r.Fallen > 0 ? Card5RowVM.Loss : Card5RowVM.Plain, "Your own men lost in the fighting.");
                if (r.Fallen > 0) loss.Add("Your fallen", N(r.Fallen), Card5RowVM.Loss);
                if (r.Wounded > 0) loss.Add("Your wounded", N(r.Wounded));
                vm.AddSection(loss);
            }

            // FAME
            used.Add("Renown");
            FameSection(vm, r);

            // LEFT ON THE FIELD - z ekranu trofeow i przyczyny z pomiaru
            LeftSection(vm, r);
        }

        private static void FinestSection(Card5VM vm, Content c)
        {
            if (c.Finest.Count == 0) return;
            var fin = new Card5SectionVM("Finest spoils", N(c.Finest.Count) + (c.Finest.Count == 1 ? " piece" : " pieces"), false, Card5RowVM.Plain,
                                         "The most valuable pieces of the spoils, by the worth of one piece.");
            foreach (var f in c.Finest)
                fin.Add(Cut(ElName(f.E) + (f.N > 1 ? " x" + N(f.N) : ""), 44), "worth " + N(f.E.ItemValue) + (f.N > 1 ? " each" : ""));
            vm.AddSection(fin);
        }

        private static void FameSection(Card5VM vm, SpoilsReport.Rep r)
        {
            long ren = (long)Math.Round(r.Renown), inf = (long)Math.Round(r.Influence);
            if (ren == 0 && inf == 0) return;
            var fame = new Card5SectionVM("Fame", ren != 0 ? (ren > 0 ? "+" : "") + N(ren) + " renown" : (inf > 0 ? "+" : "") + N(inf) + " influence", false, Tone(ren != 0 ? ren : inf),
                                          "Renown and influence the deed won you.");
            if (ren != 0) fame.Add("Renown", (ren > 0 ? "+" : "") + N(ren), Tone(ren));
            if (inf != 0) fame.Add("Influence", (inf > 0 ? "+" : "") + N(inf), Tone(inf));
            vm.AddSection(fame);
        }

        private static readonly string[] WhyLabels =
        {
            "Broken by the killing blow",            // WCios
            "Cracked beyond use",                    // WPek
            "Borrowed kit, never theirs to lose",    // WZast
            "Never taken as loot",                   // WOdrz
            "Lost for other reasons",                // WInne
            "Horses that died on the field",         // WPadle
            "Forfeit: kept by the host or unsearched", // WPrzep
            "Dragon-forged, beyond any looter",      // WSmok
            "Renowned arms, claimed by custom",      // WLeg
            "Giants' gear and beasts you cannot use", // WEgz
            "Too badly damaged to keep",             // WZnisz
            "Wrecks too ruined to salvage",          // WWrak
        };

        private static void LeftSection(Card5VM vm, SpoilsReport.Rep r)
        {
            long whyN = 0;
            if (r.Why != null) foreach (var v in r.Why) whyN += Math.Max(0, v);
            if (r.LeftN <= 0 && whyN <= 0) return;
            var left = new Card5SectionVM("Left on the field", Pcs(r.LeftN + whyN), false, Card5RowVM.Plain,
                                          "What stayed behind: pieces you did not take from the spoils screen, and pieces that never reached it, with the reason.");
            if (r.LeftN > 0) left.Add("Not taken from the spoils: " + Pcs(r.LeftN), "worth " + N(r.LeftW));
            if (r.Why != null)
                for (int i = 0; i < r.Why.Length && i < WhyLabels.Length; i++)
                    if (r.Why[i] > 0) left.Add(WhyLabels[i], Pcs(r.Why[i]));
            vm.AddSection(left);
        }

        private static void TourneySections(Card5VM vm, SpoilsReport.Rep r, Content c, HashSet<string> used)
        {
            var lists = Find(c, "The lists"); used.Add("The lists");
            if (lists != null && lists.Rows.Count > 0)
            {
                var ls = new Card5SectionVM("The lists", "", true, Card5RowVM.Plain, "The champion, your bouts and the final.");
                CopyRows(lists, ls);
                vm.AddSection(ls);
            }
            var coinSrc = Find(c, "Coin"); used.Add("Coin");
            if (coinSrc != null && coinSrc.Rows.Count > 0)
            {
                long purse = r.CoinTotal;
                var coin = new Card5SectionVM("Coin", (purse >= 0 ? "+" : "-") + N(Math.Abs(purse)) + " denars", true, Tone(purse), "Prize money, wagers and purses of the tourney.");
                CopyRows(coinSrc, coin);
                vm.AddSection(coin);
            }
            var prize = Find(c, "The prize and the arms"); used.Add("The prize and the arms");
            if (prize != null && prize.Rows.Count > 0)
            {
                var ps = new Card5SectionVM("The prize and the arms", r.GearWorth > 0 ? "worth " + N(r.GearWorth) : "", false, Card5RowVM.Plain, "The prize and the horse and armour yielded to you.");
                CopyRows(prize, ps);
                vm.AddSection(ps);
            }
            var cost = Find(c, "The cost"); used.Add("The cost");
            if (cost != null && cost.Rows.Count > 0)
            {
                var t = r.T;
                var ls = new Card5SectionVM("Losses", t != null && t.LostW > 0 ? "worth " + N(t.LostW) : "", false, Card5RowVM.Loss, "Horse and armour your company yielded in the lists.");
                CopyRows(cost, ls);
                vm.AddSection(ls);
            }
            used.Add("Renown");
            FameSection(vm, r);
            FinestSection(vm, c);
        }
    }
}
