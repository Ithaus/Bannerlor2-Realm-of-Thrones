using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 619c - KARTY RABUNKU WSI W STYLU 5 (katalog A2). Wspolne czesci dla karty kroku (DistrictRaid.Card619.cs) i karty konca rabunku (ten plik):
    ///  - MIGAWKA (nowe sledzenie, tylko odczyt): tabor gracza (ItemRoster), ludzie, ranni, jency w druzynie, relacja pana wsi i notabli, wina u frakcji wsi - na starcie
    ///    rabunku gracza (DistrictRaid.Decide / krok ze stanem PlayerIn, SideVillageVisit.BeginRaid). Bez zapisu: po wczytaniu migawka od wczytania ("since loading").
    ///  - KARTA KONCA: zamiast komunikatu 588 (DistrictRaid.Summary / SideVillageVisit.FinishRaid) - karta otwiera sie, gdy ekran sie uspokoi (mapa albo menu bez zmiany
    ///    przez 20 klatek, bez misji, okna wyboru gry, innej karty i okna lupu), najdalej 20 s czasu rzeczywistego poza misja - potem dawny komunikat. Zadnego SwitchToMenu.
    ///    Liczby relacji, winy, jencow i ludzi czytane przy otwarciu (gra placi kare relacji w RaidCompleted - po OnBeforeFinalize, gdzie konczy sie sesja); towar - przy koncu.
    ///  - HISTORIA: ostatnie 20 rabunkow gracza (klucz zapisu arm_raid_history619, jeden napis przez SaveText.Sync, kilkanascie KB najwyzej).
    /// Klucze MCM: RaidFinalCard619 (karta konca + historia + migawka), RaidStepCard619 (karta kroku). NIE - dawny komunikat / dawne okienko co do znaku.
    /// </summary>
    internal static class RaidCard619
    {
        internal const string P = "Karta rabunku (619c): ";
        internal const string StepKey = "rabunek-krok", FinalKey = "rabunek-koniec";
        private const int MaxHistory = 20, MaxItemsSaved = 14, StableFrames = 20, WaitMs = 20000;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static bool FinalOn { get { var s = Settings.Current; return s != null && s.RaidFinalCard619; } }
        internal static bool StepOn { get { var s = Settings.Current; return s != null && s.RaidStepCard619; } }

        // ------------------------------------------------------------ migawka na starcie rabunku

        internal sealed class Item { public string Key, Name; public int Count, Value; }

        private sealed class Snap
        {
            public object Tag; public bool SinceLoad;
            public readonly Dictionary<string, int> Items = new Dictionary<string, int>(StringComparer.Ordinal);
            public int Men, Wounded, Pris, RelLord, RelNot; public float Crime;
            public bool HasLord, HasFaction;
        }

        private static Snap _snap;

        private static string KeyOf(EquipmentElement el)
        {
            return el.Item.StringId + "|" + (el.ItemModifier != null ? el.ItemModifier.StringId : "");
        }

        private static string NameOf(EquipmentElement el)
        {
            string n = el.Item.Name != null ? el.Item.Name.ToString() : el.Item.StringId;
            try { if (el.ItemModifier != null && el.ItemModifier.Name != null) { string m = el.ItemModifier.Name.ToString(); if (!string.IsNullOrEmpty(m)) n = m + " " + n; } } catch { }
            return n;
        }

        private static Hero LordOf(Settlement st)
        {
            try { var c = st != null ? st.OwnerClan : null; return c != null ? c.Leader : null; } catch { return null; }
        }

        private static void People(Settlement st, Snap s)
        {
            var me = Hero.MainHero;
            s.HasLord = false; s.RelLord = 0; s.RelNot = 0; s.HasFaction = false; s.Crime = 0f;
            if (me == null || st == null) return;
            var lord = LordOf(st);
            if (lord != null && lord != me) { s.HasLord = true; s.RelLord = me.GetRelation(lord); }
            try { if (st.Notables != null) foreach (var h in st.Notables) if (h != null && h != me) s.RelNot += me.GetRelation(h); } catch { }
            try { var f = st.MapFaction; if (f != null) { s.HasFaction = true; s.Crime = f.MainHeroCrimeRating; } } catch { }
        }

        private static Snap Take(object tag, Settlement st, bool sinceLoad)
        {
            var mp = MobileParty.MainParty;
            if (mp == null) return null;
            var s = new Snap { Tag = tag, SinceLoad = sinceLoad };
            var r = mp.ItemRoster;
            if (r != null)
                for (int i = 0; i < r.Count; i++)
                {
                    var e = r.GetElementCopyAtIndex(i);
                    if (e.EquipmentElement.Item == null || e.Amount <= 0) continue;
                    string k = KeyOf(e.EquipmentElement);
                    int n; s.Items.TryGetValue(k, out n); s.Items[k] = n + e.Amount;
                }
            if (mp.MemberRoster != null) { s.Men = mp.MemberRoster.TotalManCount; s.Wounded = mp.MemberRoster.TotalWounded; }
            if (mp.PrisonRoster != null) s.Pris = mp.PrisonRoster.TotalManCount;
            People(st, s);
            return s;
        }

        /// <summary>Migawka rabunku gracza (tag - zdarzenie rabunku albo "side:uid"). Ta sama migawka - nic. Wolane przy starcie, z kroku (gracz dolaczyl) i po wczytaniu.</summary>
        internal static void EnsureSnap(object tag, Settlement st, bool sinceLoad)
        {
            if (tag == null || (!FinalOn && !StepOn)) return;
            if (_snap != null && Equals(_snap.Tag, tag)) return;
            try
            {
                _snap = Take(tag, st, sinceLoad);
                if (_snap != null) Log.Info(P + "migawka taboru na starcie rabunku " + (st != null && st.Name != null ? st.Name.ToString() : "?") + (sinceLoad ? " (od wczytania)" : "")
                                         + ": pozycji " + _snap.Items.Count + ", ludzi " + _snap.Men + ", jencow " + _snap.Pris + ".");
            }
            catch (Exception e) { _snap = null; Card5.Stumble("Raid619.EnsureSnap", e); }
        }

        /// <summary>Towar, ktorego przybylo w taborze od migawki (najcenniejsze najpierw). known = false - brak migawki tego rabunku.</summary>
        internal static List<Item> Gained(object tag, out bool known, out bool sinceLoad)
        {
            var list = new List<Item>();
            known = false; sinceLoad = false;
            var s = _snap;
            var mp = MobileParty.MainParty;
            if (s == null || !Equals(s.Tag, tag) || mp == null || mp.ItemRoster == null) return list;
            known = true; sinceLoad = s.SinceLoad;
            var now = new Dictionary<string, Item>(StringComparer.Ordinal);
            var r = mp.ItemRoster;
            for (int i = 0; i < r.Count; i++)
            {
                var e = r.GetElementCopyAtIndex(i);
                if (e.EquipmentElement.Item == null || e.Amount <= 0) continue;
                string k = KeyOf(e.EquipmentElement);
                Item it;
                if (!now.TryGetValue(k, out it)) { it = new Item { Key = k, Name = NameOf(e.EquipmentElement), Value = Math.Max(0, e.EquipmentElement.Item.Value) }; now[k] = it; }
                it.Count += e.Amount;
            }
            foreach (var it in now.Values)
            {
                int n0; s.Items.TryGetValue(it.Key, out n0);
                int d = it.Count - n0;
                if (d > 0) list.Add(new Item { Key = it.Key, Name = it.Name, Count = d, Value = it.Value });
            }
            list.Sort((a, b) => ((long)b.Count * b.Value).CompareTo((long)a.Count * a.Value));
            return list;
        }

        // ------------------------------------------------------------ wpis historii

        internal sealed class Rec
        {
            public int Day, Kind, How, Burned, N, Nights, Dead, Fled, Refugees;   // Kind 0 - wies gry z osadami, 1 - wioska poboczna; How 0 pelny, 1 gracz wczesniej, 2 przerwany
            public bool Army, SinceLoad, NoSnap, Finalized, HasLord, HasFaction;
            public bool SnapLoad;   // Recenzja 619: migawka taboru (towar, jency, straty) od wczytania - osobno od SinceLoad (zloto i doby, sumy s:)
            public string Name = "?", Lord = "", Faction = "";
            public long Gold, Port, Goods, Mine, Captives;
            public double Purse0 = -1, Days = -1;
            public int DMen, DWounded, DPris, DRelLord, DRelNot, ItemsMore;
            public float DCrime;
            public List<Item> Items = new List<Item>();
            // bez zapisu: dawny komunikat (zapas) i miejsce do odczytu relacji przy otwarciu
            public string Msg; public bool Bad, Settled; public Settlement St; public object Tag;
        }

        private static readonly List<Rec> _hist = new List<Rec>();   // najstarszy pierwszy
        private static Rec _pending;
        private static int _stable, _since;
        private static string _lastMenu;
        private static bool _cardOpen, _timeSaved, _photo;
        private static CampaignTimeControlMode _time;

        internal static int HistoryCount { get { return _hist.Count; } }

        internal static void Reset()
        {
            _hist.Clear(); _pending = null; _snap = null; _stable = 0; _lastMenu = null; _cardOpen = false; _timeSaved = false; _photo = false;
        }

        /// <summary>Koniec rabunku gracza z podsumowaniem 588. true - karta konca czeka na spokojny ekran (wolajacy NIE pokazuje dawnego komunikatu);
        /// false - klucz NIE albo blad (wolajacy pokazuje dawny komunikat jak dotad).</summary>
        internal static bool Finish(object tag, Settlement st, string name, int kind, int how, bool army, int burned, int n, long gold, long port, double purse0,
                                    long goods, long mine, double dead, double fled, double refugees, long captives, int nights, double days, bool sinceLoad, string msg, bool bad)
        {
            if (!FinalOn) return false;
            try
            {
                if (_pending != null) Flush("nastepny rabunek przed otwarciem karty");
                var r = new Rec
                {
                    Day = (int)CampaignTime.Now.ToDays, Kind = kind, How = how, Army = army, Name = Clean(name), Burned = burned, N = n, Gold = gold, Port = port, Purse0 = purse0,
                    Goods = goods, Mine = mine, Dead = (int)Math.Round(Math.Max(0.0, dead)), Fled = (int)Math.Round(Math.Max(0.0, fled)), Refugees = (int)Math.Round(Math.Max(0.0, refugees)),
                    Captives = captives, Nights = nights, Days = days, SinceLoad = sinceLoad, Msg = msg, Bad = bad, St = st, Tag = tag
                };
                bool known, snapLoad;
                var items = Gained(tag, out known, out snapLoad);
                r.NoSnap = !known;
                if (known && snapLoad) r.SnapLoad = true;   // Recenzja 619: nie nadpisuje SinceLoad sum (zloto liczone za caly rabunek, gdy zapis mial sumy s:)
                for (int i = 0; i < items.Count; i++) { if (i < MaxItemsSaved) { items[i].Name = Clean(items[i].Name); r.Items.Add(items[i]); } else r.ItemsMore += items[i].Count; }
                _hist.Add(r);
                while (_hist.Count > MaxHistory) _hist.RemoveAt(0);
                _pending = r; _stable = 0; _lastMenu = null; _since = Environment.TickCount;
                Log.Info(P + "koniec rabunku " + r.Name + " - karta czeka na spokojny ekran (pozycji towaru " + items.Count + (known ? "" : ", bez migawki") + ", historia " + _hist.Count + ").");
                return true;
            }
            catch (Exception e) { Card5.Stumble("Raid619.Finish", e); _pending = null; return false; }
        }

        /// <summary>Odczyt zmian od migawki (relacja, wina, jency, ludzie) - przy otwarciu karty albo przy zapasowym komunikacie. Raz na wpis.</summary>
        private static void Settle(Rec r)
        {
            if (r == null || r.Settled) return;
            r.Settled = true;
            try
            {
                var s = _snap;
                if (s == null || !Equals(s.Tag, r.Tag)) return;
                var now = Take(r.Tag, r.St, false);
                if (now == null) return;
                r.Finalized = true;
                r.DMen = now.Men - s.Men; r.DWounded = now.Wounded - s.Wounded; r.DPris = now.Pris - s.Pris;
                r.HasLord = s.HasLord && now.HasLord; r.DRelLord = now.RelLord - s.RelLord; r.DRelNot = now.RelNot - s.RelNot;
                r.HasFaction = s.HasFaction && now.HasFaction; r.DCrime = now.Crime - s.Crime;
                var lord = LordOf(r.St);
                r.Lord = Clean(lord != null && lord.Name != null ? lord.Name.ToString() : "");
                try { r.Faction = Clean(r.St != null && r.St.MapFaction != null && r.St.MapFaction.Name != null ? r.St.MapFaction.Name.ToString() : ""); } catch { }
            }
            catch (Exception e) { Card5.Stumble("Raid619.Settle", e); }
            finally { _snap = null; }   // migawka zuzyta - nastepny rabunek bierze swoja
        }

        private static void Flush(string why)
        {
            var r = _pending;
            _pending = null;
            if (r == null) return;
            Settle(r);
            Log.Info(P + "karta konca " + r.Name + " NIE otwarta (" + why + ") - dawny komunikat.");
            try { if (!string.IsNullOrEmpty(r.Msg)) Log.Player(r.Msg, r.Bad); } catch { }
        }

        // ------------------------------------------------------------ takt (SubModuleMain - co klatke, po Card5.AppTick)

        private static string MenuId()
        {
            try { var c = Campaign.Current; var mc = c != null ? c.CurrentMenuContext : null; return mc != null && mc.GameMenu != null ? mc.GameMenu.StringId : null; }
            catch { return null; }
        }

        /// <summary>null - mozna otworzyc karte (mapa albo menu gry na MapScreen, bez misji, okna wyboru, karty i okna lupu).</summary>
        internal static string ScreenNotReady()
        {
            var c = Campaign.Current;
            if (c == null || MobileParty.MainParty == null) return "brak kampanii";
            if (Mission.Current != null) return "misja";
            var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
            if (gsm == null || !(gsm.ActiveState is MapState)) return "nie stan mapy";
            var top = ScreenManager.TopScreen;
            if (top == null || top.GetType().Name != "MapScreen") return "na wierzchu nie mapa";
            if (InformationManager.IsAnyInquiryActive()) return "okno wyboru gry";
            if (Card5.IsOpen) return "inna karta (" + Card5.Key + ")";
            if (SpoilsWindow.Busy) return "okno lupu";
            return null;
        }

        internal static void AppTick()
        {
            try { DistrictRaid.StepFrame619(); } catch (Exception e) { Card5.Stumble("Raid619.StepFrame", e); }
            if (_cardOpen && (!Card5.IsOpen || Card5.Key != FinalKey)) Closed("karta zamknieta poza przyciskiem");
            var r = _pending;
            if (r == null) return;
            try
            {
                if (Campaign.Current == null) { _pending = null; return; }
                if (Mission.Current != null) { _since = Environment.TickCount; _stable = 0; return; }
                if (unchecked(Environment.TickCount - _since) > WaitMs) { Flush("ekran nie uspokoil sie w 20 s"); return; }
                if (!FinalOn) { Flush("klucz Raid Final Card wylaczony w trakcie"); return; }
                string why = ScreenNotReady();
                string menu = MenuId();
                if (why != null || !string.Equals(menu, _lastMenu, StringComparison.Ordinal)) { _stable = 0; _lastMenu = menu; return; }
                if (++_stable < StableFrames) return;
                _pending = null;
                Settle(r);
                string err = OpenFinal(r, false);
                if (err != null)
                {
                    Log.Info(P + "karta konca " + r.Name + " nie weszla (" + err + ") - dawny komunikat.");
                    try { if (!string.IsNullOrEmpty(r.Msg)) Log.Player(r.Msg, r.Bad); } catch { }
                }
            }
            catch (Exception e) { Card5.Stumble("Raid619.AppTick", e); _pending = null; try { if (r != null && !string.IsNullOrEmpty(r.Msg)) Log.Player(r.Msg, r.Bad); } catch { } }
        }

        internal static void GameEnd()
        {
            if (_pending != null) Log.Info(P + "karta konca " + _pending.Name + " porzucona (wyjscie z kampanii przed spokojnym ekranem; wpis historii " + (_pending.Settled ? "rozliczony przy zapisie" : "bez rozliczenia") + ").");
            _pending = null; _snap = null; if (_cardOpen) { try { Card5.Close("wyjscie z kampanii"); } catch { } } _cardOpen = false;
        }

        // ------------------------------------------------------------ karta konca

        private sealed class View
        {
            public Rec R; public int Mode;   // 0 podsumowanie, 1 towar, 2 dawne rabunki
            public Card5ButtonVM Goods, Earlier;
        }

        private static string Num(long v) { return v.ToString("N0", Inv); }
        private static string Signed(long v) { return (v > 0 ? "+" : v < 0 ? "-" : "") + Math.Abs(v).ToString("N0", Inv); }

        private static string Title(Rec r)
        {
            return r.How == 2 ? "The raid on " + r.Name + " is broken off" : r.How == 1 ? "You end the raid on " + r.Name : "The raid on " + r.Name + " is over";
        }

        private static string OpenFinal(Rec r, bool photo)
        {
            var vm = new Card5VM(Title(r), DayText(r.Day));
            var view = new View { R = r };
            vm.IntroText = Intro(r);
            vm.SetSections(Summary(r));
            vm.AddButton(new Card5ButtonVM("Done", null, true, "Close the report."), true, true);
            view.Goods = vm.AddButton(new Card5ButtonVM("Show goods", delegate { Toggle(vm, view, 1); }, false, "Every kind of goods that came into your baggage during this raid."));
            view.Earlier = vm.AddButton(new Card5ButtonVM("Earlier raids", delegate { Toggle(vm, view, 2); }, false, "Your last " + MaxHistory + " raids, newest first."));
            vm.FooterText = "Enter or Esc - Done";
            bool atMap = MenuId() == null;
            var c = Campaign.Current;
            _photo = photo;
            _timeSaved = !photo && atMap && c != null;
            if (_timeSaved) _time = c.TimeControlMode;
            _cardOpen = true;
            string err = Card5.Open(vm, null, FinalKey, Closed);
            if (err != null) { _cardOpen = false; _timeSaved = false; try { vm.OnFinalize(); } catch { } return err; }
            if (_timeSaved) c.TimeControlMode = CampaignTimeControlMode.Stop;
            Log.Info(P + "karta konca " + r.Name + " otwarta" + (photo ? " (autotest zdjec)" : "") + (_timeSaved ? ", mapa stoi do zamkniecia" : "") + ".");
            return null;
        }

        private static void Closed(string why)
        {
            if (!_cardOpen) return;
            _cardOpen = false;
            try { var c = Campaign.Current; if (_timeSaved && c != null) c.TimeControlMode = _time; } catch (Exception e) { Card5.Stumble("Raid619.Closed", e); }
            _timeSaved = false; _photo = false;
        }

        private static void Toggle(Card5VM vm, View v, int mode)
        {
            v.Mode = v.Mode == mode ? 0 : mode;
            v.Goods.TextValue = v.Mode == 1 ? "Show summary" : "Show goods";
            v.Earlier.TextValue = v.Mode == 2 ? "This raid" : "Earlier raids";
            if (v.Mode == 1) { vm.IntroText = "Goods that came into your baggage during the raid on " + v.R.Name + "."; vm.SetSections(GoodsSections(v.R.Items, v.R.ItemsMore, !v.R.NoSnap, v.R.SnapLoad, true)); }
            else if (v.Mode == 2) { vm.IntroText = _hist.Count > 0 ? "Your last " + _hist.Count + " raids, newest first. Click a raid to see more." : "No raids recorded yet."; vm.SetSections(HistorySections()); }
            else { vm.IntroText = Intro(v.R); vm.SetSections(Summary(v.R)); }
        }

        internal static string DayText(int day)
        {
            try { return CampaignTime.Days(day).ToString(); } catch { return "Day " + day.ToString(Inv); }
        }

        private static string Intro(Rec r)
        {
            string who = r.Army ? "The army" : PartyWords.NoTroops ? "You" : "Your men";
            string what = r.Kind == 1 ? who + " plundered " + r.Name + " and took " + Num(r.Gold) + " denars"
                        : who + " burned " + Num(r.Burned) + " of " + Num(r.N) + " settlements of " + r.Name + " and took " + Num(r.Gold) + " denars";
            return what + (r.Port > 0 ? " (+" + Num(r.Port) + " from the port)" : "") + (r.Goods > 0 ? " and " + Num(r.Goods) + " pieces of goods." : ".");
        }

        private static List<Card5SectionVM> Summary(Rec r)
        {
            var list = new List<Card5SectionVM>();
            // osady
            var s1 = new Card5SectionVM("Settlements raided", r.Kind == 1 ? "1 village" : Num(r.Burned) + " of " + Num(r.N), true);
            if (r.Kind == 1)
            {
                s1.Add("Side village", r.Name);
                if (r.N > 0) s1.Add("Homesteads burned", Num(r.Burned) + " of " + Num(r.N));   // Recenzja 619: jak dawny komunikat 588 ("br of nw settlements burned")
            }
            else { s1.Add("Settlements burned", Num(r.Burned)); s1.Add("Still standing", Num(Math.Max(0, r.N - r.Burned))); }
            if (r.Days >= 0) s1.Add(r.Kind == 1 ? "Days of work" : "Days of raiding", r.Days.ToString(r.Days < 10 ? "0.#" : "0", Inv));
            if (r.Nights > 0) s1.Add("Nights in camp by the village", Num(r.Nights));
            list.Add(s1);
            // zloto
            var s2 = new Card5SectionVM("Coin", r.Army ? "the army took " + Num(r.Gold + r.Port) + " denars" : "+" + Num(r.Gold + r.Port) + " denars", true,
                r.Army ? Card5RowVM.Plain : Card5RowVM.Gain,
                r.Army ? "In another lord's army the coin goes to the army's leader, as in the game." : null);
            s2.Add(r.Army ? "The army took from the village purse" : "From the village purse", Num(r.Gold), r.Army ? Card5RowVM.Plain : Card5RowVM.Gain);
            if (r.Purse0 >= 1.0)
            {
                s2.Add("The purse held", Num((long)Math.Round(r.Purse0)));
                s2.Add("Share taken", Math.Round(100.0 * r.Gold / r.Purse0).ToString("0", Inv) + "%");
            }
            if (r.Port > 0) s2.Add("From the port", Num(r.Port), r.Army ? Card5RowVM.Plain : Card5RowVM.Gain);
            if (r.SinceLoad) s2.Add("Counted", "since the game was loaded");
            list.Add(s2);
            // towar
            var s3 = new Card5SectionVM("Goods taken", Num(r.Goods) + " pieces", true);
            if (r.Army && r.Mine > 0) s3.Add("Into your own baggage", Num(r.Mine));
            if (r.NoSnap) s3.Add("Item by item", "not tracked for this raid");
            else
            {
                int shown = 0;
                foreach (var it in r.Items) { if (shown++ >= 6) break; s3.Add(it.Name, "x " + Num(it.Count), Card5RowVM.Gain); }
                int rest = 0; for (int i = 6; i < r.Items.Count; i++) rest += r.Items[i].Count;
                rest += r.ItemsMore;
                if (rest > 0) s3.Add("More (Show goods)", "x " + Num(rest));
                if (r.Items.Count == 0) s3.Add("Into your baggage", "nothing new");
            }
            list.Add(s3);
            // ludzie wsi
            var s4 = new Card5SectionVM("People of the village", Num(r.Dead + r.Fled + r.Refugees + (int)r.Captives) + " killed or driven off", false);
            s4.Add("Killed", Num(r.Dead));
            s4.Add("Gone to the woods", Num(r.Fled));
            s4.Add("Fled to the castle and the neighbours", Num(r.Refugees));
            if (r.Captives > 0) s4.Add("Taken captive", Num(r.Captives));
            list.Add(s4);
            // jency i rekruci, relacje, straty - odczyt przy otwarciu karty
            if (r.Finalized)
            {
                var s5 = new Card5SectionVM("Prisoners and recruits", Signed(r.DPris) + " prisoners", false, r.DPris > 0 ? Card5RowVM.Gain : Card5RowVM.Plain);
                s5.Add("Prisoners in your party", Signed(r.DPris), r.DPris > 0 ? Card5RowVM.Gain : r.DPris < 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                s5.Add("Change in your men (net)", Signed(r.DMen), r.DMen > 0 ? Card5RowVM.Gain : r.DMen < 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                list.Add(s5);
                var s6 = new Card5SectionVM("Relations and crime", r.HasLord ? Signed(r.DRelLord) + " with the lord" : "", false, r.DRelLord < 0 || r.DCrime > 0.05f ? Card5RowVM.Loss : Card5RowVM.Plain);
                if (r.HasLord) s6.Add(r.Lord.Length > 0 ? r.Lord + ", lord of the village" : "Lord of the village", Signed(r.DRelLord), r.DRelLord < 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                s6.Add("Village notables (together)", Signed(r.DRelNot), r.DRelNot < 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                if (r.HasFaction) s6.Add("Crime rating" + (r.Faction.Length > 0 ? " with " + r.Faction : ""), (r.DCrime >= 0 ? "+" : "-") + Math.Abs(r.DCrime).ToString("0.#", Inv),
                                         r.DCrime > 0.05f ? Card5RowVM.Loss : Card5RowVM.Plain);
                list.Add(s6);
                int lost = Math.Max(0, -r.DMen);
                var s7 = new Card5SectionVM("Losses", lost > 0 ? Num(lost) + " men fewer" : "none", false, lost > 0 || r.DWounded > 0 ? Card5RowVM.Loss : Card5RowVM.Plain,
                    "Your men now against the start of the raid: men who joined are set against men killed, captured or gone.");
                s7.Add("Fewer men than at the start (net)", Num(lost), lost > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                s7.Add("Wounded", Signed(r.DWounded), r.DWounded > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                if (r.SnapLoad) s7.Add("Counted", "since the game was loaded");
                list.Add(s7);
            }
            else
            {
                var s5 = new Card5SectionVM("Prisoners, relations and losses", "not known", false);
                s5.Add("Not tracked for this raid", "-");
                list.Add(s5);
            }
            return list;
        }

        /// <summary>Lista towaru (karta kroku i karta konca). items - najcenniejsze najpierw.</summary>
        internal static List<Card5SectionVM> GoodsSections(List<Item> items, int more, bool known, bool sinceLoad, bool final)
        {
            var list = new List<Card5SectionVM>();
            if (!known)
            {
                var s0 = new Card5SectionVM("Goods by item", "not known", true);
                s0.Add("Not tracked for this raid (it began before loading or before the card was on)", "-");
                list.Add(s0);
                return list;
            }
            long pieces = more, worth = 0;
            foreach (var it in items) { pieces += it.Count; worth += (long)it.Count * it.Value; }
            var s = new Card5SectionVM(final ? "Into your baggage" : "Into your baggage so far", Num(pieces) + " pieces", true, pieces > 0 ? Card5RowVM.Gain : Card5RowVM.Plain,
                "Net change of your baggage since the raid began: food your men ate on the way is already taken off.");
            foreach (var it in items) s.Add(it.Name, "x " + Num(it.Count) + (it.Value > 0 ? "   (" + Num((long)it.Count * it.Value) + " d.)" : ""), Card5RowVM.Gain);
            if (more > 0) s.Add("Other goods", "x " + Num(more));
            if (items.Count == 0 && more <= 0) s.Add("Nothing new in your baggage", "-");
            list.Add(s);
            var s2 = new Card5SectionVM("Worth at base prices", Num(worth) + " denars", false);
            s2.Add("Counted", sinceLoad ? "since the game was loaded" : "since the raid began");
            list.Add(s2);
            return list;
        }

        private static List<Card5SectionVM> HistorySections()
        {
            var list = new List<Card5SectionVM>();
            if (_hist.Count == 0)
            {
                var s0 = new Card5SectionVM("No raids yet", "", true);
                s0.Add("Your raids will be listed here", "-");
                list.Add(s0);
                return list;
            }
            for (int i = _hist.Count - 1; i >= 0; i--)
            {
                var r = _hist[i];
                var s = new Card5SectionVM(DayText(r.Day) + " - " + r.Name + (r.How == 2 ? " (broken off)" : r.How == 1 ? " (ended early)" : ""), "+" + Num(r.Gold + r.Port) + " d.", i == _hist.Count - 1, Card5RowVM.Gain);
                s.Add(r.Kind == 1 ? "Side village" : "Settlements burned", r.Kind == 1 ? "plundered" : Num(r.Burned) + " of " + Num(r.N));
                var g = s.Add("Goods taken", Num(r.Goods) + " pieces");
                foreach (var it in r.Items) g.Add(it.Name, "x " + Num(it.Count));
                if (r.ItemsMore > 0) g.Add("Other goods", "x " + Num(r.ItemsMore));
                s.Add("People killed / driven off", Num(r.Dead) + " / " + Num(r.Fled + r.Refugees));
                if (r.Captives > 0) s.Add("Taken captive", Num(r.Captives));
                if (!r.NoSnap && r.Finalized)
                {
                    if (r.HasLord) s.Add("Lord of the village", Signed(r.DRelLord), r.DRelLord < 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                    if (r.DMen < 0) s.Add("Men lost", Num(-r.DMen), Card5RowVM.Loss);
                }
                if (r.Army) s.Add("In another lord's army", "the army took the coin");
                list.Add(s);
            }
            return list;
        }

        // ------------------------------------------------------------ zapis (arm_raid_history619)

        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s) sb.Append(ch == '|' || ch == ';' || ch == '~' || ch == '\n' || ch == '\r' ? ' ' : ch);
            return sb.ToString();
        }

        internal static string Export()
        {
            // Recenzja 619: karta konca czeka na spokojny ekran, a gracz zapisuje - wpis historii rozliczony juz teraz (relacje, wina, straty w zapisie);
            // tylko odczyt stanu gry, karta dalej moze sie otworzyc (Settle raz na wpis)
            if (_pending != null) { try { Settle(_pending); } catch (Exception e) { Card5.Stumble("Raid619.Export.Settle", e); } }
            if (_hist.Count == 0) return "";
            var sb = new StringBuilder(4096);
            sb.Append("v1");
            foreach (var r in _hist)
            {
                sb.Append('\n');
                sb.Append(r.Day).Append('|').Append(r.Kind).Append('|').Append(r.How).Append('|').Append(r.Army ? 1 : 0).Append('|').Append(Clean(r.Name)).Append('|')
                  .Append(r.Burned).Append('|').Append(r.N).Append('|').Append(r.Gold).Append('|').Append(r.Port).Append('|').Append(r.Purse0.ToString("0", Inv)).Append('|')
                  .Append(r.Goods).Append('|').Append(r.Mine).Append('|').Append(r.Dead).Append('|').Append(r.Fled).Append('|').Append(r.Refugees).Append('|').Append(r.Captives).Append('|')
                  .Append(r.Nights).Append('|').Append(r.Days.ToString("0.##", Inv)).Append('|').Append(LoadFlags(r)).Append('|').Append(r.NoSnap ? 1 : 0).Append('|')
                  .Append(r.Finalized ? 1 : 0).Append('|').Append(r.DMen).Append('|').Append(r.DWounded).Append('|').Append(r.DPris).Append('|')
                  .Append(r.HasLord ? 1 : 0).Append('|').Append(r.DRelLord).Append('|').Append(r.DRelNot).Append('|').Append(r.HasFaction ? 1 : 0).Append('|')
                  .Append(r.DCrime.ToString("0.##", Inv)).Append('|').Append(Clean(r.Lord)).Append('|').Append(Clean(r.Faction)).Append('|').Append(r.ItemsMore).Append('|');
                for (int i = 0; i < r.Items.Count; i++)
                {
                    var it = r.Items[i];
                    if (i > 0) sb.Append(';');
                    sb.Append(Clean(it.Name)).Append('~').Append(it.Count).Append('~').Append(it.Value);
                }
            }
            return sb.ToString();
        }

        /// <summary>Recenzja 619: pole 18 zapisu historii - 0 nic, 1 zloto i migawka od wczytania (tez dawne zapisy 619c), 2 tylko zloto, 3 tylko migawka.</summary>
        private static int LoadFlags(Rec r) { return r.SinceLoad && r.SnapLoad ? 1 : r.SinceLoad ? 2 : r.SnapLoad ? 3 : 0; }

        internal static void Import(string s)
        {
            _hist.Clear();
            if (string.IsNullOrEmpty(s)) return;
            int bad = 0;
            var lines = s.Split('\n');
            if (lines.Length == 0 || lines[0] != "v1") { Log.Info(P + "historia rabunkow - nieznana wersja zapisu, pominieta."); return; }
            for (int li = 1; li < lines.Length; li++)
            {
                try
                {
                    var a = lines[li].Split('|');
                    if (a.Length != 33) { bad++; continue; }
                    var r = new Rec
                    {
                        Day = I(a[0]), Kind = I(a[1]), How = I(a[2]), Army = a[3] == "1", Name = a[4], Burned = I(a[5]), N = I(a[6]), Gold = L(a[7]), Port = L(a[8]), Purse0 = D(a[9]),
                        Goods = L(a[10]), Mine = L(a[11]), Dead = I(a[12]), Fled = I(a[13]), Refugees = I(a[14]), Captives = L(a[15]), Nights = I(a[16]), Days = D(a[17]),
                        SinceLoad = a[18] == "1" || a[18] == "2", SnapLoad = a[18] == "1" || a[18] == "3", NoSnap = a[19] == "1", Finalized = a[20] == "1", DMen = I(a[21]), DWounded = I(a[22]), DPris = I(a[23]),
                        HasLord = a[24] == "1", DRelLord = I(a[25]), DRelNot = I(a[26]), HasFaction = a[27] == "1", DCrime = (float)D(a[28]), Lord = a[29], Faction = a[30], ItemsMore = I(a[31])
                    };
                    if (a[32].Length > 0)
                        foreach (var e in a[32].Split(';'))
                        {
                            var b = e.Split('~');
                            if (b.Length == 3) r.Items.Add(new Item { Name = b[0], Count = I(b[1]), Value = I(b[2]) });
                        }
                    _hist.Add(r);
                }
                catch { bad++; }
            }
            while (_hist.Count > MaxHistory) _hist.RemoveAt(0);
            Log.Info(P + "historia rabunkow z zapisu: " + _hist.Count + " wpisow" + (bad > 0 ? ", zepsutych " + bad : "") + ".");
        }

        private static int I(string s) { int v; return int.TryParse(s, NumberStyles.Integer, Inv, out v) ? v : 0; }
        private static long L(string s) { long v; return long.TryParse(s, NumberStyles.Integer, Inv, out v) ? v : 0; }
        private static double D(string s) { double v; return double.TryParse(s, NumberStyles.Float, Inv, out v) && !double.IsNaN(v) && !double.IsInfinity(v) ? v : -1; }

        // ------------------------------------------------------------ autotest zdjec (StewardReport618)

        /// <summary>Karta konca z ostatniego wpisu historii (prawdziwe dane zapisu). null - otwarta; inaczej powod (bez zdjecia).</summary>
        internal static string PhotoFinal()
        {
            if (!FinalOn) return "klucz Raid Final Card NIE";
            if (_hist.Count == 0) return "brak rabunkow gracza w historii tego zapisu";
            if (_pending != null) return "karta konca czeka na otwarcie";
            string why = ScreenNotReady();
            if (why != null) return why;
            return OpenFinal(_hist[_hist.Count - 1], true);
        }

        internal static bool PhotoOpen { get { return _cardOpen && Card5.IsOpen && Card5.Key == FinalKey; } }

        /// <summary>Przelacza widok otwartej karty konca (1 towar, 2 dawne rabunki) - autotest zdjec.</summary>
        internal static void PhotoMode(int mode)
        {
            if (!PhotoOpen) return;
            var vm = Card5.Current;
            if (vm == null) return;
            foreach (var b in vm.Buttons)
            {
                if (mode == 1 && (b.Text == "Show goods")) { Card5.Press(b, "autotest"); return; }
                if (mode == 2 && (b.Text == "Earlier raids")) { Card5.Press(b, "autotest"); return; }
            }
        }

        internal static void PhotoExpand() { var vm = Card5.Current; if (PhotoOpen && vm != null) vm.ExpandAll(true); }

        internal static void PhotoClose() { try { if (PhotoOpen) Card5.Close("autotest zdjec"); } catch (Exception e) { Card5.Stumble("Raid619.PhotoClose", e); } }
    }
}
