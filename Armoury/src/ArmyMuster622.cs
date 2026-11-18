using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 622g - ZBIORKA ARMII NA KARCIE STYLU 5 (katalog docs/WIDOKI-STYL5-KATALOG.md, partia 5 "obok ekranow gry"; klucz MCM ArmyMuster622).
    /// NOWA karta obok ekranu gry: ekranu zarzadzania armia gry (ArmyManagement - NavalDLC ma wlasne pliki i model) NIE ruszamy. Wejscia:
    ///  - maly przycisk "Details" nad nakladka armii na mapie (ArmyMusterUi622: wstawka prefabu ArmyOverlay + mixin ArmyMenuOverlayVM, UIExtenderEx; rejestracja
    ///    tylko przy kluczu TAK przy starcie gry - przy NIE nakladka dokladnie jak w grze);
    ///  - przycisk "Army muster" na zakladce Men karty przegladu armii 619 (ArmyReview.Card619 - tylko przy kluczu TAK; z karty zbiorki "Back" wraca do przegladu).
    /// Tresc (liczona RAZ przy otwarciu, tylko odczyt): armia - wodz, partie, ludzie zdrowi/ranni, spojnosc i jej dzienna zmiana z modelu gry
    /// (ArmyManagementCalculationModel.CalculateDailyCohesionChange z opisem - tylko odczyt), najkrotsze jedzenie, konie i uprzaz razem; potem kazda partia:
    /// gdzie jest (prowadzi / w kolumnie / w drodze), ludzie wedlug rodzaju, ranni, jedzenie w dniach (MobileParty.GetNumDaysForFoodToLast), morale, konie
    /// i uprzaz (SaddleLaw.Pairs - te same liczby co przeglad armii i przydzial koni DTE), wierzchowce w taborze. Spojnosc w grze jest JEDNA na cala armie -
    /// karta nie wymysla spojnosci partii (pokazuje jej stan w kolumnie).
    /// Otwarcie odlozone do klatki aplikacji (AppTick), pauza jak przeglad armii (RegisterActiveStateDisableRequest), zdjeta przy zamknieciu i bezpiecznikiem.
    /// Karta zamyka sie przy zmianie ekranu/menu/starcie misji (Card5). Zadnego SwitchToMenu/ExitToLast.
    /// </summary>
    internal static class ArmyMuster622
    {
        internal const string P = "Zbiorka armii (622g): ";
        internal const string CardKey = "zbiorka-armii";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly object PauseToken = new object();

        private static bool _pending, _paused, _photo, _fromReview;
        private static int _pendingAt, _opens, _stumbles;
        private static string _from = "";

        internal static bool On { get { var s = Settings.Current; return s != null && s.ArmyMuster622; } }
        internal static bool CardOpen { get { return Card5.IsOpen && Card5.Key == CardKey; } }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 8) Log.Error("ArmyMuster622." + where + " (potkniecie " + _stumbles + ")", e);
        }

        /// <summary>Powod (po angielsku, dla gracza), czemu karty nie da sie teraz otworzyc; null - mozna.</summary>
        internal static string Blocked()
        {
            try
            {
                if (!On) return "The army muster is switched off in the mod settings (Army Muster Card).";
                var mp = MobileParty.MainParty;
                if (Campaign.Current == null || mp == null || Hero.MainHero == null) return "No campaign is running.";
                if (mp.Army == null) return "You do not march with an army.";
                if (mp.MapEvent != null) return "Not during a battle.";   // oblezenie - wolno (karta tylko czyta; zmiana menu oblezenia ja zamyka)
                if (Hero.MainHero.IsPrisoner) return "Not now.";
                if (_pending || CardOpen) return "The army muster is already open.";
                return null;
            }
            catch (Exception e) { Stumble("Blocked", e); return "Not now."; }
        }

        /// <summary>Klik (przycisk nakladki albo karty przegladu): karta w nastepnej klatce aplikacji.</summary>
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

        /// <summary>Co klatke aplikacji (SubModuleMain.Card5Tick): bezpiecznik pauzy, stan przyciskow nakladki, odlozone otwarcie.</summary>
        internal static void AppTick(float dt)
        {
            try
            {
                if (_paused && !CardOpen) Pause(false);
                ArmyMusterUi622Bridge.Tick(dt);
                if (!_pending) return;
                if (Campaign.Current == null) { _pending = false; return; }
                // okienko jeszcze sie zamyka albo inna karta (np. przegladu - zamyka sie w tej klatce) - chwila czekania, potem powod
                if ((Card5Ask.AnyActive() || (Card5.IsOpen && !CardOpen)) && unchecked(Environment.TickCount - _pendingAt) < 1500) return;
                _pending = false;
                string err = Card5Ask.AnyActive() ? "inne okienko na ekranie" : (Card5.IsOpen && !CardOpen) ? "inna karta otwarta (" + Card5.Key + ")" : Open(false);
                if (err != null)
                {
                    Log.Info(P + "karta nie weszla (" + err + ", z: " + _from + ").");
                    try { InformationManager.DisplayMessage(new InformationMessage("The army muster cannot open now.")); } catch { }
                }
            }
            catch (Exception e) { Stumble("AppTick", e); _pending = false; }
        }

        internal static void GameEnd() { _pending = false; Pause(false); }

        // ------------------------------------------------------------ dane

        private sealed class PartyRow
        {
            public MobileParty Mp;
            public string Name = "", Where = "";
            public int Order;
            public int[] Fit = new int[5], Wnd = new int[5];
            public int Days; public float Food, Morale;
            public SaddleLaw.PairState Pairs;
            public bool ArmKnown;
            public int BaggageMounts;
        }

        private static string PartyName(MobileParty p)
        {
            try
            {
                var h = p.LeaderHero;
                if (h != null && h.Name != null) return h == Hero.MainHero ? "Your company" : h.Name.ToString();
                return p.Name != null ? p.Name.ToString() : "?";
            }
            catch { return "?"; }
        }

        private static PartyRow Read(MobileParty p, Army army)
        {
            var r = new PartyRow { Mp = p, Name = PartyName(p) };
            ArmyReview.CountMen(p, r.Fit, r.Wnd);
            try { r.Days = p.GetNumDaysForFoodToLast(); } catch { r.Days = -1; }
            try { r.Food = p.Food; } catch { }
            try { r.Morale = p.Morale; } catch { }
            try { r.Pairs = SaddleLaw.Pairs(p); } catch (Exception e) { Stumble("Pairs", e); r.Pairs = new SaddleLaw.PairState(); }
            try
            {
                if (p.IsMainParty) r.ArmKnown = true;
                else { var all = AiGear.Armories(); Dictionary<ItemObject, int> arm; r.ArmKnown = all != null && all.TryGetValue(p.Id, out arm) && arm != null; }
            }
            catch { r.ArmKnown = false; }
            try { r.BaggageMounts = p.ItemRoster != null ? p.ItemRoster.NumberOfMounts : 0; } catch { }
            try
            {
                if (p == army.LeaderParty) { r.Where = "Leads the army"; r.Order = 0; }
                else if (p.AttachedTo == army.LeaderParty) { r.Where = "Marching in the column"; r.Order = 1; }
                else
                {
                    float d = -1f;
                    try { d = p.GetPosition2D.Distance(army.LeaderParty.GetPosition2D); } catch { }
                    r.Where = "On the way to join" + (d >= 0f ? " (" + d.ToString("0", Inv) + " leagues off)" : "");
                    r.Order = 2;
                }
            }
            catch { r.Where = "-"; r.Order = 3; }
            return r;
        }

        private static int Sum(int[] a) { int s = 0; foreach (var v in a) s += v; return s; }
        private static string N(long v) { return v.ToString("N0", Inv); }

        private static string Cut(string s, int max)
        {
            s = (s ?? "").Replace('\n', ' ');
            return s.Length <= max ? s : s.Substring(0, Math.Max(1, max - 3)).TrimEnd() + "...";
        }

        // ------------------------------------------------------------ karta

        private static string Open(bool photo)
        {
            var mp = MobileParty.MainParty;
            var army = mp != null ? mp.Army : null;
            if (army == null || army.LeaderParty == null) return "gracz nie jest w armii";
            if (!photo) { string why = Blocked(); if (why != null && !why.StartsWith("The army muster is already", StringComparison.Ordinal)) return why; }
            _fromReview = _from == "przeglad";
            var rows = new List<PartyRow>();
            foreach (var p in army.Parties)
            {
                if (p == null) continue;
                try { rows.Add(Read(p, army)); } catch (Exception e) { Stumble("Read", e); }
            }
            rows.Sort(delegate (PartyRow a, PartyRow b)
            {
                int c = a.Order.CompareTo(b.Order);
                return c != 0 ? c : (Sum(b.Fit) + Sum(b.Wnd)).CompareTo(Sum(a.Fit) + Sum(a.Wnd));
            });
            Card5VM vm;
            try { vm = Build(army, rows); }
            catch (Exception e) { Stumble("Build", e); return "wyjatek budowy karty " + e.GetType().Name; }
            _photo = photo;
            string err = Card5.Open(vm, null, CardKey, delegate (string how) { Pause(false); _photo = false; });
            if (err != null) { try { vm.OnFinalize(); } catch { } return err; }
            if (!photo) Pause(true);
            _opens++;
            Log.Info(P + "karta otwarta (z: " + (photo ? "zdjecie autotestu" : _from) + ") | partii " + rows.Count + ", spojnosc " + army.Cohesion.ToString("0.#", Inv) + " | otwarc w sesji " + _opens + ".");
            return null;
        }

        private static Card5VM Build(Army army, List<PartyRow> rows)
        {
            int fit = 0, wnd = 0, riders = 0, mounted = 0, paired = 0, noSaddle = 0, horses = 0;
            int minDays = int.MaxValue; string minWho = "";
            foreach (var r in rows)
            {
                fit += Sum(r.Fit); wnd += Sum(r.Wnd);
                riders += r.Pairs.Riders; mounted += r.Pairs.Mounted; paired += r.Pairs.Paired; noSaddle += r.Pairs.NoSaddle; horses += r.Pairs.Horses;
                if (r.Days >= 0 && r.Days < minDays) { minDays = r.Days; minWho = r.Name; }
            }
            string leader = army.LeaderParty.LeaderHero != null && army.LeaderParty.LeaderHero.Name != null ? army.LeaderParty.LeaderHero.Name.ToString() : PartyName(army.LeaderParty);
            string armyName = army.Name != null ? army.Name.ToString() : "The army";
            var vm = new Card5VM("Army muster", armyName + " - " + N(rows.Count) + (rows.Count == 1 ? " party, " : " parties, ") + N(fit + wnd) + " men");
            vm.IntroText = "Led by " + leader + ". " + N(fit) + " fit to fight, " + N(wnd) + " wounded.";
            try
            {
                var b = army.LeaderParty.LeaderHero != null && army.LeaderParty.LeaderHero.Clan != null ? army.LeaderParty.LeaderHero.Clan.Banner : null;
                if (b != null && !string.IsNullOrEmpty(b.BannerCode) && army.LeaderParty != MobileParty.MainParty)
                    vm.SetOther(new TaleWorlds.Core.ViewModelCollection.ImageIdentifiers.BannerImageIdentifierVM(b, true), Cut(leader, 22));
            }
            catch (Exception e) { Stumble("Build.banner", e); }

            // THE ARMY
            var a = new Card5SectionVM("The army", army.Cohesion.ToString("0", Inv) + " cohesion", true, army.Cohesion <= 30f ? Card5RowVM.Loss : Card5RowVM.Plain,
                                       "The whole army: cohesion is one for all parties - when it runs out, the army breaks up.");
            var coh = a.Add("Cohesion", army.Cohesion.ToString("0", Inv) + " / 100", army.Cohesion <= 30f ? Card5RowVM.Loss : Card5RowVM.Plain);
            try
            {
                var model = Campaign.Current.Models.ArmyManagementCalculationModel;
                var en = model.CalculateDailyCohesionChange(army, true);
                coh.Add("Change each day", (en.ResultNumber > 0 ? "+" : "") + en.ResultNumber.ToString("0.#", Inv), en.ResultNumber < 0 ? Card5RowVM.Loss : Card5RowVM.Gain);
                int shown = 0;
                foreach (var ln in en.GetLines())
                {
                    if (shown++ >= 10) break;
                    if (Math.Abs(ln.number) < 0.05f) continue;
                    coh.Add(Cut(ln.name, 40), (ln.number > 0 ? "+" : "") + ln.number.ToString("0.#", Inv), ln.number < 0 ? Card5RowVM.Loss : Card5RowVM.Gain);
                }
            }
            catch (Exception e) { Stumble("Build.cohesion", e); }
            a.Add("Parties", N(rows.Count));
            a.Add("Men fit to fight", N(fit));
            a.Add("Wounded", N(wnd), wnd > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
            if (minDays != int.MaxValue) a.Add("Food runs out first", Cut(minWho, 22) + ": " + N(minDays) + (minDays == 1 ? " day" : " days"), minDays < 3 ? Card5RowVM.Loss : Card5RowVM.Plain);
            a.Add("Riders mounted", N(mounted) + " of " + N(riders), mounted < riders ? Card5RowVM.Loss : Card5RowVM.Plain);
            a.Add("Horses in harness", N(paired) + (noSaddle > 0 ? ", " + N(noSaddle) + " without" : ""), noSaddle > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
            vm.AddSection(a);

            // KAZDA PARTIA
            foreach (var r in rows)
            {
                int f = Sum(r.Fit), w = Sum(r.Wnd);
                var s = new Card5SectionVM(Cut(r.Name, 40), N(f) + " fit, " + N(w) + " wounded", false, w > 0 ? Card5RowVM.Loss : Card5RowVM.Plain, r.Where);
                s.Add("Where", r.Where);
                var men = s.Add("Men", N(f + w));
                for (int k = 0; k < 5; k++)
                {
                    if (r.Fit[k] + r.Wnd[k] <= 0) continue;
                    men.Add(k == 4 ? "Lords and companions" : ArmyReview.KindName(k + 1), N(r.Fit[k]) + " fit / " + N(r.Wnd[k]) + " wounded", r.Wnd[k] > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                }
                s.Add("Wounded", N(w), w > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                s.Add("Food", r.Days >= 0 ? N(r.Days) + (r.Days == 1 ? " day" : " days") + " (" + r.Food.ToString("0", Inv) + " food)" : "-", r.Days >= 0 && r.Days < 3 ? Card5RowVM.Loss : Card5RowVM.Plain);
                s.Add("Morale", r.Morale.ToString("0", Inv), r.Morale < 30f ? Card5RowVM.Loss : Card5RowVM.Plain);
                var pr = r.Pairs;
                if (r.ArmKnown)
                {
                    var hr = s.Add("Horses", N(pr.Mounted) + " of " + N(pr.Riders) + " riders mounted", pr.Mounted < pr.Riders ? Card5RowVM.Loss : Card5RowVM.Plain);
                    hr.Add("Riding horses in the troops' armoury", N(pr.Horses));
                    if (pr.NoHorse > 0) hr.Add("Riders with no horse", N(pr.NoHorse), Card5RowVM.Loss);
                    if (r.BaggageMounts > 0) hr.Add("Mounts in the baggage", N(r.BaggageMounts));
                    var hn = s.Add("Harness", N(pr.Paired) + " horses harnessed", pr.NoSaddle > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                    if (pr.NoSaddle > 0) hn.Add("Horses without harness", N(pr.NoSaddle), Card5RowVM.Loss);
                    hn.Add("Harness in the armoury", N(pr.Harness));
                    if (pr.FreeHarness > 0) hn.Add("Spare harness", N(pr.FreeHarness));
                    if (pr.HarnessOther > 0) hn.Add("Harness for camels or elephants", N(pr.HarnessOther));
                }
                else
                {
                    s.Add("Horses and harness", "not counted yet");
                    s.Add(Card5RowVM.Note("This party's armoury has not been counted yet - horses and harness show after its next stop in a town or castle."));
                    if (r.BaggageMounts > 0) s.Add("Mounts in the baggage", N(r.BaggageMounts));
                }
                vm.AddSection(s);
            }

            if (_fromReview)
                vm.AddButton(new Card5ButtonVM("Back", delegate { ArmyReview.OpenFromMuster622(); }, true, "Back to the review of your own men."));
            vm.AddButton(new Card5ButtonVM("Close", null, true, "Close the muster (Enter or Esc)."), true, true);
            return vm;
        }

        // ------------------------------------------------------------ autotest 618: zdjecie (prawdziwa armia gracza)

        internal static string PhotoOpen622()
        {
            if (!On) return "klucz Army Muster NIE";
            if (Card5.IsOpen) return "inna karta otwarta (" + Card5.Key + ")";
            if (Card5Ask.AnyActive()) return "okienko na ekranie";
            var mp = MobileParty.MainParty;
            if (mp == null || mp.Army == null) return "gracz nie jest w armii (karta tylko dla armii)";
            if (mp.MapEvent != null) return "gracz w bitwie";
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
