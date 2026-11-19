using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using Helpers;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Armoury
{
    /// <summary>
    /// 619d - OKNO PRZEGLADU ARMII NA KARCIE STYLU 5 (katalog docs/WIDOKI-STYL5-KATALOG.md A1; klucz MCM ArmyReviewCard619). Zamiast lancucha okienek
    /// "Review the army" (OpenMainOld i jego podokna) jedna karta Card5 z prefabem ArmArmyCard5.xml i zakladkami: Men | Banners | Horses &amp; harness |
    /// Supplies | March | Pay | Kit | News | Last battle. Liczby te same co w dawnym oknie (CountMen, SaddleLaw.Pairs, MarchPace.Explain, KitPreview.Get,
    /// HorsesOf, MarchOf, PayOf, PlayerNews, KitGaps.Last) - liczone RAZ przy otwarciu (i od nowa przy kazdym powrocie z podokna), zakladka buduje sekcje
    /// z gotowych danych. Teksty stron dawnego okna (marsz, zold, sprzet, bitwa, wiesci) - akapity jako wiersze notatki (Card5RowVM.Note).
    /// CHORAGWIE: karta tylko POKAZUJE (kopia robocza z zapisu gry na czas budowy sekcji - te same Label/Approx/BannerHint); edycja zostaje w dawnych
    /// okienkach ("Edit banners" -> OpenBanners), bo tam sa wszystkie sprawdzenia (8 formacji, kazdy rodzaj wojska z choragwia, udzialy klasy = 100,
    /// bohaterowie odfiltrowani) i zapis do Order of Battle. Kazde "Back"/"Close" dawnych podokien wola OpenMain(false) - przy kluczu TAK to znowu karta
    /// (na ostatniej zakladce).
    /// OTWARCIE: OpenMain odklada karte do nastepnej klatki aplikacji (AppTick619) - nie z ticku menu ani z wnetrza zamykanego okienka; gdy karta nie wejdzie
    /// (klucz NIE, proba zdjec okien WindowPhotos, inna karta otwarta, brak prefabu/pergaminu, wyjatek) - dawne okienko OpenMainOld jak dotad.
    /// PAUZA jak w dawnym okienku (RegisterActiveStateDisableRequest - menu oczekiwania BK i obozu nie tyka), zdjeta przy zamknieciu i bezpiecznikiem w AppTick619.
    /// Karta zamyka sie sama przy zmianie ekranu/menu/starcie misji (Card5). Skroty "Party screen" i "Footmen's mounts" tylko z naszego menu obozu
    /// arm_camp_wait (zwykle menu); z menu oczekiwania BK i spoza obozu - wylaczone z powodem. Zadnego SwitchToMenu/ExitToLast.
    /// </summary>
    internal static partial class ArmyReview
    {
        internal const string CardKey619 = "przeglad-armii";
        private const string CardMovie619 = "ArmArmyCard5";
        private static readonly string[] Tabs619 = { "Men", "Banners", "Horses & tack", "Supplies", "March", "Pay", "Kit", "News", "Last battle" };
        internal static int TabCount619 { get { return Tabs619.Length; } }
        internal static readonly string[] TabFiles619 = { "ludzie", "choragwie", "konie", "zapasy", "marsz", "zold", "sprzet", "wiesci", "bitwa" };
        private const int TMen = 0, TBanners = 1, THorses = 2, TSupplies = 3, TMarch = 4, TPay = 5, TKit = 6, TNews = 7, TLast = 8;

        private static int _tab619;
        private static bool _pending619, _pendingLog619, _paused619, _photo619;
        private static int _pendingAt619;
        private static int _tickSeen619 = Environment.TickCount - 100000;   // Recenzja 619: ostatnia klatka AppTick619 (takt kart nie biegnie = dawne okno od razu)
        private static readonly object PauseToken619 = new object();
        private static int _cardOpens619, _cardFallbacks619;

        internal static bool CardOn619 { get { var s = Settings.Current; return s != null && s.ArmyReviewEnabled && s.ArmyReviewCard619; } }
        internal static bool CardOpen619 { get { return Card5.IsOpen && Card5.Key == CardKey619; } }

        /// <summary>Dane karty - liczone raz przy otwarciu.</summary>
        private sealed class CardData619
        {
            public MobileParty Mp;
            public int[] Fit = new int[5], Wnd = new int[5];
            public SaddleLaw.PairState Pairs;
            public MarchPace.Column Col;
            public KitPreview.Result Next;
            public HorseView Hv;
            public MarchView Mv;
            public PayView Pay;
            public string Menu;
            public bool InCamp, FromBk;
            public bool OobOk, Saved; public int Entries, Raised;
        }

        // ------------------------------------------------------------ wejscie (OpenMain z kazdego miejsca dawnego okna)
        private static void OpenMain(bool logIt)
        {
            if (CardOn619 && !WindowPhotos.Active && unchecked(Environment.TickCount - _tickSeen619) <= 2000)
            {
                _pending619 = true; _pendingLog619 |= logIt; _pendingAt619 = Environment.TickCount;
                return;
            }
            OpenMainOld(logIt);
        }

        private static void Pause619(bool on)
        {
            try
            {
                var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
                if (on && !_paused619 && gsm != null) { gsm.RegisterActiveStateDisableRequest(PauseToken619); _paused619 = true; }
                else if (!on && _paused619) { _paused619 = false; if (gsm != null) gsm.UnregisterActiveStateDisableRequest(PauseToken619); }
            }
            catch (Exception e) { _paused619 = false; Stumble("Card619.Pause", e); }
        }

        /// <summary>Co klatke aplikacji (SubModuleMain po RaidCard619.AppTick): bezpiecznik pauzy i odlozone otwarcie karty.</summary>
        internal static void AppTick619()
        {
            _tickSeen619 = Environment.TickCount;
            if (_paused619 && !CardOpen619) Pause619(false);
            if (!_pending619) return;
            bool log = _pendingLog619;
            try
            {
                if (Campaign.Current == null) { _pending619 = false; _pendingLog619 = false; return; }
                // dawne okienko jeszcze sie zamyka albo inne okno na ekranie - czekamy chwile, potem dawne okienko
                if (Card5Ask.AnyActive() && unchecked(Environment.TickCount - _pendingAt619) < 1500) return;
                _pending619 = false; _pendingLog619 = false;
                string err = (Card5Ask.AnyActive() ? "inne okienko na ekranie" : null) ?? (Card5.IsOpen && !CardOpen619 ? "inna karta otwarta (" + Card5.Key + ")" : null)
                             ?? OpenCard619(log, false);
                if (err != null)
                {
                    _cardFallbacks619++;
                    Log.Info(P + "karta przegladu (619d) nie weszla (" + err + ") - dawne okienko (zapasow w sesji " + _cardFallbacks619 + ").");
                    OpenMainOld(log);
                }
            }
            catch (Exception e)
            {
                Stumble("Card619.AppTick", e);
                _pending619 = false; _pendingLog619 = false;
                try { OpenMainOld(log); } catch (Exception e2) { Stumble("Card619.Fallback", e2); }
            }
        }

        // ------------------------------------------------------------ 619e: przycisk "Army" na pasku mapy (MapBarLaunch619)
        /// <summary>619e: powod, czemu przycisk "Army" jest teraz wylaczony (null - mozna): te same warunki co opcja "Review the army" (On, Can).</summary>
        internal static string BarBlocked619()
        {
            try
            {
                if (!On) return "Review the army is switched off in the mod settings (Army Review Enabled).";
                if (_pending619 || CardOpen619) return "The army review is already open.";
                string why;
                return Can(out why) ? null : why;
            }
            catch (Exception e) { Stumble("Card619.BarBlocked", e); return "Not now."; }
        }

        /// <summary>619e: klik "Army" (z klatki aplikacji) - ta sama droga co opcja menu (OpenSafe -> OpenMain: karta w nastepnej klatce albo dawne okienko).</summary>
        internal static void OpenFromBar619()
        {
            if (BarBlocked619() != null) return;
            OpenSafe();
        }

        internal static void CardGameEnd619() { _pending619 = false; _pendingLog619 = false; Pause619(false); }

        // ------------------------------------------------------------ dane
        private static string MenuNow619()
        {
            try { var mc = Campaign.Current != null ? Campaign.Current.CurrentMenuContext : null; return mc != null && mc.GameMenu != null ? mc.GameMenu.StringId : null; }
            catch { return null; }
        }

        private static CardData619 Compute619(bool logIt)
        {
            var d = new CardData619();
            var mp = MobileParty.MainParty;
            d.Mp = mp;
            CountMen(mp, d.Fit, d.Wnd);
            d.Pairs = SaddleLaw.Pairs(mp);
            try { d.Col = MarchPace.Explain(mp); } catch (Exception e) { Stumble("Explain", e); }
            try { d.Next = KitPreview.Get(false); } catch (Exception e) { Stumble("KitPreview", e); }
            try { d.Hv = HorsesOf(mp, d.Next, d.Fit); } catch (Exception e) { Stumble("HorsesOf", e); d.Hv = null; }
            try { d.Mv = MarchOf(mp); } catch (Exception e) { Stumble("MarchOf", e); }
            try { d.Pay = PayOf(mp); } catch (Exception e) { Stumble("Pay", e); }
            d.Menu = MenuNow619();
            d.InCamp = d.Menu == "arm_camp_wait";
            d.FromBk = d.Menu == "bk_camping_wait_menu";
            var b = Behavior();
            d.OobOk = b != null;
            try { if (b != null) { bool saved; int entries; var cur = ReadSlots(out saved, out entries); d.Saved = saved; d.Entries = entries; if (cur != null) foreach (var s in cur) if (s != null) d.Raised++; } }
            catch (Exception e) { Stumble("Card619.Read", e); }
            if (logIt)
            {
                // ta sama linia raportu co dawne okno (format AR-2): strony liczone z tych samych tekstow
                try
                {
                    List<string> pl = null, pn = null, ps = null, phd = null, pp = null, pw = null, pwh = null;
                    try { pl = Paginate(LastBattleText()); } catch { }
                    try { if (d.Next != null && d.Next.Ok) pn = NextPages(d.Next); } catch { }
                    try { if (d.Mv != null) { ps = Paginate(SpeedText(d.Mv)); phd = Paginate(HerdText(d.Mv, d.Col)); } } catch { }
                    try { if (d.Pay != null) { pp = Paginate(PayText(d.Pay)); pw = Paginate(WhoText(d.Pay)); pwh = Paginate(WhereText(d.Pay, mp)); } } catch { }
                    var pm = Paginate(MenText(mp, d.Fit, d.Wnd, d.Pairs, d.Next));
                    var ph = Paginate(d.Hv != null && d.Hv.Ok ? HorsePageText(mp, d.Pairs, d.Hv, d.Col) : HorseText(mp, d.Pairs));
                    var pmarch = Paginate(ColumnText(mp, d.Col, d.Pairs, d.Next, d.Hv));
                    Log.Info(ReportLine(mp, d.Fit, d.Wnd, d.Pairs, d.Col, pm, ph, pmarch, pl, d.Next, pn, d.Hv, d.Mv, ps, phd, d.Pay, pp, pw, pwh));
                    if (d.Next != null) Log.Info(KitPreview.LogLine(d.Next));
                }
                catch (Exception e) { Stumble("Card619.ReportLine", e); }
            }
            return d;
        }

        // ------------------------------------------------------------ otwarcie karty
        /// <summary>null - karta otwarta (albo gracz dostal powod, czemu nie teraz); inaczej powod zapasu.</summary>
        private static string OpenCard619(bool logIt, bool photo)
        {
            string why;
            if (!Can(out why)) { if (photo) return why; Log.Player(why, true); return null; }
            if (_work != null && !photo) { _work = null; _workPins = null; _dirty = false; }   // kopia robocza dawnego edytora nie przezywa powrotu do przegladu (jak LeaveBanners)
            var d = Compute619(logIt);
            int allFit = d.Fit[0] + d.Fit[1] + d.Fit[2] + d.Fit[3] + d.Fit[4];
            int allWnd = d.Wnd[0] + d.Wnd[1] + d.Wnd[2] + d.Wnd[3] + d.Wnd[4];
            var vm = new Card5VM("Review the army", (allFit + allWnd) + ((allFit + allWnd) == 1 ? " man" : " men") + " under your banner: " + allFit + " fit, " + allWnd + " wounded");   // 623s3: krotszy - miesci sie w naglowku
            vm.OnTab = delegate (Card5VM v, int i) { _tab619 = i; Fill619(v, i, d); };
            vm.SetTabs(new List<string>(Tabs619), Math.Max(0, Math.Min(Tabs619.Length - 1, _tab619)));
            Fill619(vm, vm.TabIndex, d);
            _photo619 = photo;
            string err = Card5.Open(vm, CardMovie619, CardKey619, delegate (string reason) { Pause619(false); });
            if (err != null) { try { vm.OnFinalize(); } catch { } return err; }
            if (!photo) Pause619(true);
            _cardOpens619++;
            Log.Info(P + "karta przegladu (619d) otwarta - zakladka " + Tabs619[vm.TabIndex] + ", menu " + (d.Menu ?? "-") + (photo ? " (zdjecia autotestu)" : "") + ", otwarc w sesji " + _cardOpens619
                     + " | ludzie " + allFit + "/" + allWnd + ", podglad " + (d.Next != null && d.Next.Ok ? "TAK" : "NIE") + ", konie " + (d.Hv != null && d.Hv.Ok ? "z podgladu" : "z Pairs")
                     + ", marsz " + (d.Mv != null && d.Mv.Ok ? "TAK" : "NIE") + ", zold " + (d.Pay != null ? "TAK" : "NIE") + ", ksiega koni " + HorseLedger619.DaysKept + " dni.");
            return null;
        }

        private static void Fill619(Card5VM vm, int tab, CardData619 d)
        {
            var list = new List<Card5SectionVM>();
            if (d != null)
            {
                try
                {
                    switch (tab)
                    {
                        case TMen: MenTab619(d, list); break;
                        case TBanners: BannersTab619(d, list); break;
                        case THorses: HorsesTab619(d, list); break;
                        case TSupplies: SuppliesTab619(d, list); break;
                        case TMarch: MarchTab619(d, list); break;
                        case TPay: PayTab619(d, list); break;
                        case TKit: KitTab619(d, list); break;
                        case TNews: NewsTab619(list); break;
                        default: LastTab619(list); break;
                    }
                }
                catch (Exception e)
                {
                    Stumble("Card619.Tab" + tab, e);
                    list.Clear();
                    list.Add(new Card5SectionVM("Not available", "", true).Add(Card5RowVM.Note("This part cannot be read now - the old Review the army window still shows it (MCM: Army Review As Parchment Card off).")));
                }
            }
            vm.SetSections(list);
            Buttons619(vm, tab, d);
        }

        // ------------------------------------------------------------ przyciski (na zakladke; najwyzej 4)
        private static void Buttons619(Card5VM vm, int tab, CardData619 d)
        {
            vm.ClearButtons();
            if (d == null) { var cx = new Card5ButtonVM("Close", null); vm.AddButton(cx, true, true); return; }
            string notCamp = d.FromBk ? "Not from the Banner Kings camp - it is a waiting menu. Use your own camp (Make camp)." : "Only from your own camp menu.";
            if (tab == TMen || tab == THorses)
            {
                vm.AddButton(new Card5ButtonVM("Party screen", delegate { try { PartyScreenHelper.OpenScreenAsNormal(); } catch (Exception e) { Stumble("Card619.Party", e); } },
                                               true, "Your party: troops, upgrades, prisoners.", d.InCamp, notCamp));
                string fsWhy = !d.InCamp ? notCamp : FootStable.Blocked619();
                vm.AddButton(new Card5ButtonVM("Footmen's mounts", delegate { FootStable.Open619(); }, true,
                                               "The horses and harness your footmen ride on the march, kept apart from your baggage.", fsWhy == null, fsWhy));
                if (tab == TMen) MusterButton622(vm);   // 622g: karta zbiorki armii (tylko przy kluczu ArmyMuster622)
            }
            else if (tab == TBanners)
            {
                bool w = d.OobOk;
                vm.AddButton(new Card5ButtonVM("Edit banners", delegate { try { _dBanners++; OpenBanners(true); } catch (Exception e) { Stumble("Card619.Edit", e); } }, true,
                                               "The banner editor: kind, share, commander, companions, filters, names, troop types - Save checks every kind of troop has a banner"
                                               + " and the shares add up, then writes the game's Order of Battle. Back returns here.",
                                               w, "The game's Order of Battle is not running in this campaign, so there is nothing to set."));
                vm.AddButton(new Card5ButtonVM("Return to game order", delegate { try { AskReset(); } catch (Exception e) { Stumble("Card619.Reset", e); } }, true,
                                               "Forget the banners: the next battle sorts your men by kind into the game's own formations.",
                                               w && d.Entries > 0, d.Entries <= 0 ? "No order is set - the game already sorts your men by kind." : "The game's Order of Battle is not running."));
            }
            else if (tab == TKit)
            {
                bool ok = d.Next != null && d.Next.Ok && d.Next.Rows.Count > 0;
                vm.AddButton(new Card5ButtonVM("Troop pages", delegate { try { _dReports++; OpenKitTypes(); } catch (Exception e) { Stumble("Card619.Kit", e); } }, true,
                                               "Every troop's page of the hand-out, with portraits - Back returns here.", ok, "The hand-out cannot be worked out now."));
            }
            var c = new Card5ButtonVM("Close", null, true, "Close the review (Esc).");
            vm.AddButton(c, true, true);
        }

        // ------------------------------------------------------------ pomocnicze
        private static string Cut619(string s, int max)
        {
            s = (s ?? "").Replace('\n', ' ');
            return s.Length <= max ? s : s.Substring(0, Math.Max(1, max - 3)).TrimEnd() + "...";
        }

        private static void Notes619(Card5SectionVM s, string text)
        {
            if (s == null || string.IsNullOrEmpty(text)) return;
            foreach (var para in text.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                var t = para.Trim('\n', ' ');
                if (t.Length > 0) s.Add(Card5RowVM.Note(t));
            }
        }

        private static string Pl619(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }
        private static string N619(float f) { return f.ToString("0.0", CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------ Men
        private static void MenTab619(CardData619 d, List<Card5SectionVM> list)
        {
            var mp = d.Mp;
            int allFit = d.Fit[0] + d.Fit[1] + d.Fit[2] + d.Fit[3] + d.Fit[4];
            int allWnd = d.Wnd[0] + d.Wnd[1] + d.Wnd[2] + d.Wnd[3] + d.Wnd[4];
            var s = new Card5SectionVM("Your men by kind", allFit + " fit, " + allWnd + " wounded", true, Card5RowVM.Plain,
                                       "Kind follows each man's troop - the same sorting the Order of Battle uses. A rider without a horse is still counted as cavalry.");
            var rows = new Card5RowVM[5];
            for (int k = 0; k < 4; k++)
                rows[k] = s.Add(KindName(k + 1), d.Fit[k] + " fit / " + d.Wnd[k] + " wounded", d.Wnd[k] > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
            rows[4] = s.Add("You and your companions", d.Fit[4] + " fit / " + d.Wnd[4] + " wounded", d.Wnd[4] > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
            var r = mp != null ? mp.MemberRoster : null;
            if (r != null)
            {
                var types = new List<KeyValuePair<int, TroopRosterElement>>();
                for (int i = 0; i < r.Count; i++)
                {
                    var el = r.GetElementCopyAtIndex(i);
                    if (el.Character == null || el.Number <= 0) continue;
                    types.Add(new KeyValuePair<int, TroopRosterElement>(el.Character.IsHero ? 4 : KindOf(el.Character), el));
                }
                types.Sort((a, b) => b.Value.Number.CompareTo(a.Value.Number));
                foreach (var kv in types)
                {
                    var el = kv.Value;
                    int w = Math.Max(0, Math.Min(el.Number, el.WoundedNumber));
                    string name = el.Character.IsHero ? (el.Character.HeroObject == Hero.MainHero ? "You" : el.Character.Name.ToString()) : el.Character.Name.ToString();
                    string val = el.Character.IsHero ? (w > 0 ? "wounded" : "fit") : (el.Number - w) + " / " + w;
                    rows[kv.Key].Add(Cut619(name, 40), val, w > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                }
            }
            int prisoners = mp != null && mp.PrisonRoster != null ? mp.PrisonRoster.TotalManCount : 0;
            if (prisoners > 0) s.Add("Prisoners in the column", prisoners.ToString());
            list.Add(s);

            // dlaczego pieszo
            int foot = d.Next != null && d.Next.Ok ? d.Next.Foot : FootInBattle(d.Pairs);
            var f = new Card5SectionVM("Why on foot", foot <= 0 ? "none" : Pl619(foot, "rider", "riders"), foot > 0, foot > 0 ? Card5RowVM.Loss : Card5RowVM.Plain,
                                       "Riders who will fight on foot in the next battle, and why - the same hand-out as Kit for the next battle.");
            if (!GarrisonKit.OwnKitOn) f.Add(Card5RowVM.Note("Riders take their horses from their troop kind (Troops Fight With Own Kit Only is off) - none goes on foot for want of a horse."));
            else if (foot <= 0) f.Add(Card5RowVM.Note("Every fit rider has a horse" + (SaddleLaw.On ? " and a harness" : "") + " - none will fight on foot."));
            else if (d.Next != null && d.Next.Ok)
            {
                foreach (var t in d.Next.Rows)
                {
                    if (t.Foot <= 0) continue;
                    var bits = new List<string>();
                    if (t.NoHorse > 0) bits.Add(t.NoHorse + " no horse");
                    if (t.NoSaddle > 0) bits.Add(t.NoSaddle + " no harness");
                    string reason = t.NoHorse > 0 && t.HorseWhy.Count > 0 ? t.HorseWhy[0].Text : t.NoSaddle > 0 && t.SaddleWhy.Count > 0 ? t.SaddleWhy[0].Text : null;
                    var row = new Card5RowVM(Cut619(t.Name + " x" + t.Riders, 40), string.Join(", ", bits.ToArray()), Card5RowVM.Loss, reason);
                    f.Add(row);
                }
            }
            else
            {
                if (d.Pairs.NoHorse > 0) f.Add("No horse in the troops' armoury", d.Pairs.NoHorse.ToString(), Card5RowVM.Loss);
                if (SaddleLaw.On && d.Pairs.NoSaddle > 0) f.Add("A horse but no harness", d.Pairs.NoSaddle.ToString(), Card5RowVM.Loss);
            }
            list.Add(f);

            var army = mp != null ? mp.Army : null;
            if (army != null && army.LeaderParty == mp)
            {
                var all = CommandedFit();
                var a = new Card5SectionVM("The army you lead", (all[0] + all[1] + all[2] + all[3]) + " fit", false, Card5RowVM.Plain, "Fit men of every party in your army - your banners share them out.");
                for (int k = 0; k < 4; k++) a.Add(KindName(k + 1), all[k].ToString());
                list.Add(a);
            }
        }

        // ------------------------------------------------------------ Banners (tylko odczyt)
        private static void BannersTab619(CardData619 d, List<Card5SectionVM> list)
        {
            if (!d.OobOk)
            {
                list.Add(new Card5SectionVM("Banners for the next battle", "not available", true).Add(Card5RowVM.Note("The game's Order of Battle is not running in this campaign, so there is nothing to set.")));
                return;
            }
            var keepW = _work; var keepP = _workPins; var keepD = _dirty; var keepF = _fromGame;
            try
            {
                bool saved; int entries;
                var cur = ReadSlots(out saved, out entries);
                _work = saved && cur != null ? cur : DefaultSlots();
                _workPins = new Dictionary<string, int>(_pins, StringComparer.Ordinal);
                var fit = ShareFit(_work, _workPins);
                var w1 = new int[Slots]; var w2 = new int[Slots];
                Weights(_work, fit, w1, w2);
                int raised = 0;
                foreach (var x in _work) if (x != null) raised++;
                var s = new Card5SectionVM("Banners for the next battle", saved ? Pl619(raised, "banner raised", "banners raised") : "the game's own order", true, Card5RowVM.Plain,
                                           "Each banner is one of the game's 8 formations: its kind of troops, a share of them, a commander and the companions in its ranks.");
                for (int i = 0; i < Slots; i++)
                {
                    var sl = _work[i];
                    if (sl == null) continue;
                    var row = new Card5RowVM(Cut619(Label(i), 40), Cut619(Approx(i, fit, w1) + PinnedTail(i), 24), Card5RowVM.Plain, BannerHint(i, fit, w1, w2));
                    row.Add("Commander", sl.Captain == null ? "none" : Cut619(HeroLine(sl.Captain), 26));
                    if (sl.Cls >= 1 && sl.Cls <= 4) row.Add("Share of the " + KindLower(sl.Cls), w1[i] + "% of " + fit[sl.Cls - 1]);
                    var fl = new List<string>();
                    for (int k = 1; k <= 6; k++) if (sl.Filt[k]) fl.Add(FilterNames[k]);
                    if (fl.Count > 0) row.Add("Filled first with", Cut619(string.Join(", ", fl.ToArray()), 26));
                    if (sl.Ranks.Count > 0) row.Add("Companions in the ranks", sl.Ranks.Count.ToString());
                    var pn = PinOn ? PinNames(_workPins, i) : new List<string>();
                    if (pn.Count > 0) row.Add("Troop types placed here", pn.Count.ToString());
                    s.Add(row);
                }
                list.Add(s);
                // rodzaje bez choragwi (zapis dopisze im "the rest")
                var missing = new List<string>();
                var all = CommandedFit();
                for (int k = 1; k <= 4; k++)
                {
                    if (all[k - 1] <= 0) continue;
                    bool cov = false;
                    for (int i = 0; i < Slots; i++) if (Covers(_work[i], k)) { cov = true; break; }
                    if (!cov) missing.Add(KindLower(k));
                }
                var n = new Card5SectionVM("How the banners work", "", false);
                var sb = new StringBuilder();
                sb.Append(!Writes ? "The review only shows the game's order (Army Review Writes Order Of Battle is off)."
                          : !saved ? "No order is set: this is how the game sorts your men by kind." : "This is the order of your next battle.");
                if (missing.Count > 0) sb.Append(" Your ").Append(string.Join(", ", missing.ToArray())).Append(missing.Count == 1 ? " has" : " have").Append(" no banner yet - one will be raised on saving.");
                n.Add(Card5RowVM.Note(sb.ToString()));
                n.Add(Card5RowVM.Note("Your men take their places in the banners when a field battle opens; when you command 20 men or more the Order of Battle screen shows them before the fight."
                                      + " Commanders, companions in the ranks and filters count only then" + OobOnly));
                n.Add(Card5RowVM.Note("Edit banners opens the banner editor. There you change kind, share, commander, companions, filters, names and troop types, and Save checks the order"
                                      + " before writing it: at most 8 banners, every kind of troop you have gets a banner, and the shares of each kind add up to 100."));
                list.Add(n);
            }
            finally { _work = keepW; _workPins = keepP; _dirty = keepD; _fromGame = keepF; }
        }

        // ------------------------------------------------------------ Horses & tack (623o: dawniej Horses & harness)
        private static void HorsesTab619(CardData619 d, List<Card5SectionVM> list)
        {
            var mp = d.Mp;
            var p = d.Pairs;
            var hv = d.Hv;
            var fs = FootStable.Current;
            int lame = HorseLedger619.LameNow();
            var bag = mp != null ? mp.ItemRoster : null;
            bool pv = hv != null && hv.Ok;
            // konie
            if (pv)
            {
                int spare = hv.LeftHorse + hv.Bag.Riding;
                var h = new Card5SectionVM("Horses", hv.Rode.Riding + " in use, " + spare + " spare", true, Card5RowVM.Plain,
                                           "Riding horses in the troops' armoury, in your baggage and in the footmen's stable.");
                if (hv.ArmRead)
                {
                    var a = hv.Arm;
                    h.Add(new Card5RowVM("In the troops' armoury", a.Riding.ToString()).Add("Plain", a.Plain.ToString()).Add("War", a.War.ToString()).Add("Noble", a.Noble.ToString()));
                    h.Add("Ridden in the next battle", hv.Rode.Riding.ToString());
                    h.Add(new Card5RowVM("Left in the troops' armoury", hv.LeftHorse.ToString(), Card5RowVM.Plain, "Horses the hand-out did not give to a fit rider.")
                          .Add("Waiting for wounded riders", hv.Reserve.ToString()).Add("Idle - more than any rider needs", hv.Idle.ToString(), hv.Idle > 0 ? Card5RowVM.Loss : Card5RowVM.Plain));
                    if (a.Other > 0) h.Add("Other mounts (camels and the like)", a.Other + " (" + hv.Rode.Other + " ridden)");
                }
                else h.Add(Card5RowVM.Note("The troops' armoury (Dynamic Troop Equipment) cannot be read now."));
                var b = hv.Bag;
                h.Add(new Card5RowVM("Spare horses in the baggage", b.Riding.ToString(), Card5RowVM.Plain, "On the march a spare horse carries a footman; otherwise it counts in the herd.")
                      .Add("Plain", b.Plain.ToString()).Add("War", b.War.ToString()).Add("Noble", b.Noble.ToString()));
                h.Add("In the footmen's stable", fs.Mounts.ToString());
                h.Add("Lame (all of yours)", lame.ToString(), lame > 0 ? Card5RowVM.Loss : Card5RowVM.Plain, "Horses with the lame flaw - in the baggage, the troops' armoury and the footmen's stable.");
                h.Add("Pack animals / livestock", hv.Packs + " / " + hv.Live);
                list.Add(h);
            }
            else
            {
                int exM = ExemptMounted(p);
                int inUse = p.Mounted + exM;
                var h = new Card5SectionVM("Horses", inUse + " in use, " + Math.Max(0, p.Horses - inUse) + " spare", true);
                h.Add("In the troops' armoury", p.Horses.ToString());
                h.Add("In use by riders", inUse.ToString());
                h.Add("Spare in the troops' armoury", Math.Max(0, p.Horses - inUse).ToString());
                h.Add("Spare horses in the baggage", (bag != null ? bag.NumberOfMounts : 0).ToString());
                h.Add("In the footmen's stable", fs.Mounts.ToString());
                h.Add("Lame (all of yours)", lame.ToString(), lame > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                list.Add(h);
            }
            // uprzaz
            if (pv)
            {
                int need = hv.SadFit + hv.M.NeedHarness;
                int spare = hv.LeftHarness + hv.BagHarness + fs.Harness;
                var u = new Card5SectionVM("Harness", hv.SadFit + " in use / " + need + " needed / " + spare + " spare", true, hv.M.NeedHarness > 0 && SaddleLaw.On ? Card5RowVM.Loss : Card5RowVM.Plain,
                                           SaddleLaw.On ? "A rider needs a horse and a harness (a saddle or a barding) from the troops' armoury." : "Rider Needs Harness is off - a horse is enough.");
                u.Add("On the horses ridden", hv.SadFit.ToString());
                u.Add("Short for fit riders", hv.M.NeedHarness.ToString(), hv.M.NeedHarness > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                if (hv.ArmRead)
                    u.Add(new Card5RowVM("Left in the troops' armoury", hv.LeftHarness.ToString()).Add("Idle", hv.IdleHarness.ToString()).Add("Waiting for wounded riders", hv.WHarness.ToString()));
                u.Add("In the baggage", hv.BagHarness.ToString());
                u.Add("In the footmen's stable", fs.Harness.ToString());
                if (hv.ArmRead && hv.Arm.HarnessOther > 0) u.Add("For camels and pack saddles", hv.Arm.HarnessOther.ToString());
                list.Add(u);
            }
            else
            {
                var u = new Card5SectionVM("Harness", p.Paired + " in use / " + p.FreeHarness + " spare", true);
                u.Add("In the troops' armoury", p.Harness.ToString());
                u.Add("On horses with riders", p.Paired.ToString());
                u.Add("Spare in the troops' armoury", p.FreeHarness.ToString());
                u.Add("In the baggage", SaddleLaw.BagFit(bag).ToString());
                u.Add("In the footmen's stable", fs.Harness.ToString());
                list.Add(u);
            }
            // jezdzcy
            if (pv)
            {
                var r = new Card5SectionVM("Riders", hv.Ready + " of " + hv.Riders + " ready", hv.Foot > 0, hv.Foot > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                r.Add("Fit men whose kit has a horse", hv.Riders.ToString());
                r.Add("Ready to ride", hv.Ready.ToString());
                r.Add(new Card5RowVM("On foot", hv.Foot.ToString(), hv.Foot > 0 ? Card5RowVM.Loss : Card5RowVM.Plain, "See Men - Why on foot.")
                      .Add("No horse for them", hv.NoHorse.ToString()).Add("A horse but no harness", hv.NoSaddle.ToString()));
                r.Add("Wounded riders (stay out)", hv.WRiders.ToString());
                var m = hv.M;
                if (m.NeedHorse > 0 || m.NeedHarness > 0)
                {
                    r.Add(new Card5RowVM("To put every rider in the saddle", "buy " + m.BuyHorse + " horses, " + m.BuyHarness + " harness", Card5RowVM.Loss)
                          .Add("Horses short", m.NeedHorse.ToString()).Add("Harness short", m.NeedHarness.ToString())
                          .Add("Horses already in your baggage", m.BagHorseFit.ToString()).Add("Harness already in your baggage", m.MoveHarness.ToString()));
                }
                list.Add(r);
            }
            // ksiega koni
            list.Add(LedgerSection619());
            // kto na czym jedzie
            try
            {
                var t = RiddenBy.PageText(MarchPairs.Main(false));
                if (!string.IsNullOrEmpty(t)) { var w = new Card5SectionVM("Who rides what", "", false); Notes619(w, t); list.Add(w); }
            }
            catch (Exception e) { Stumble("Card619.RiddenBy", e); }
            var more = new Card5SectionVM("The whole page", "", false, Card5RowVM.Plain, "The old Horses and harness page: by troop, what to buy or move, what stands idle.");
            Notes619(more, pv ? HorsePageText(mp, p, hv, d.Col) : HorseText(mp, p));
            list.Add(more);
        }

        private static Card5SectionVM LedgerSection619()
        {
            if (!HorseLedger619.On)
                return new Card5SectionVM("Horses worn out", "not tracked", false).Add(Card5RowVM.Note("Horse Ledger is off in MCM - horses killed, lamed, bought, sold, looted and moved are not counted."));
            int lost7 = HorseLedger619.Sum(HorseLedger619.Killed, 7) + HorseLedger619.Sum(HorseLedger619.Lame, 7);
            var s = new Card5SectionVM("Horses worn out", lost7 > 0 ? Pl619(lost7, "lost in 7 days", "lost in 7 days") : "none lost in 7 days", false, lost7 > 0 ? Card5RowVM.Loss : Card5RowVM.Plain,
                                       "Your riding horses, last 7 and 30 days: killed in battle, gone lame, bought, sold, taken as loot and moved to the footmen's stable.");
            for (int k = 0; k < HorseLedger619.Kinds; k++)
            {
                int a = HorseLedger619.Sum(k, 7), b = HorseLedger619.Sum(k, 30);
                int tone = (k == HorseLedger619.Killed || k == HorseLedger619.Lame) && b > 0 ? Card5RowVM.Loss : (k == HorseLedger619.Bought || k == HorseLedger619.Looted) && b > 0 ? Card5RowVM.Gain : Card5RowVM.Plain;
                string hint = k == HorseLedger619.Looted ? "Counted after each of your battles: your horses now, against your horses before the battle, the ones killed, bought and sold."
                            : k == HorseLedger619.Lame ? "New lame horses each day - not counting lame horses bought or taken as loot."
                            : k == HorseLedger619.ToStable ? "Horses moved from your baggage to the footmen's stable (they ride under your footmen on the march)." : null;
                s.Add(new Card5RowVM(HorseLedger619.Names[k], "7 days: " + a + " | 30 days: " + b, tone, hint));
            }
            var days = HorseLedger619.Recent(12);
            if (days.Count > 0)
            {
                var r = new Card5RowVM("By day (last " + HorseLedger619.KeepDays + " days kept)", days.Count + (days.Count == 1 ? " day" : " days"));
                string[] sh = { "killed", "lame", "bought", "sold", "looted", "to stable" };
                foreach (var kv in days)
                {
                    var bits = new List<string>();
                    for (int k = 0; k < HorseLedger619.Kinds; k++) if (kv.Value[k] > 0) bits.Add(kv.Value[k] + " " + sh[k]);
                    if (bits.Count == 0) continue;
                    string date;
                    try { date = CalendarText.Date(CampaignTime.Days(kv.Key), false); } catch { date = "Day " + kv.Key; }
                    r.Add(date, Cut619(string.Join(", ", bits.ToArray()), 30));
                }
                s.Add(r);
            }
            else s.Add(Card5RowVM.Note("Nothing recorded yet - the ledger starts with this version and keeps the last " + HorseLedger619.KeepDays + " days."));
            return s;
        }

        // ------------------------------------------------------------ Supplies
        private static void SuppliesTab619(CardData619 d, List<Card5SectionVM> list)
        {
            var mp = d.Mp;
            if (mp == null) return;
            float food = 0f, change = 0f; int days = -1;
            try { food = mp.Food; } catch { }
            try { change = mp.FoodChange; } catch { }
            try { days = mp.GetNumDaysForFoodToLast(); } catch { days = -1; }
            var f = new Card5SectionVM("Food", days >= 0 ? Pl619(days, "day left", "days left") : N619(food), true, days >= 0 && days < 5 ? Card5RowVM.Loss : Card5RowVM.Plain,
                                       "Food in your baggage and how fast your column eats it.");
            f.Add("Food in the baggage", N619(food));
            var ch = new Card5RowVM("Change per day", change.ToString("+0.0;-0.0;0", CultureInfo.InvariantCulture), change < 0f ? Card5RowVM.Loss : Card5RowVM.Gain,
                                    "The game's food model for your party (every mod's rule in it) - open the row for its parts.");
            try
            {
                var model = Campaign.Current != null && Campaign.Current.Models != null ? Campaign.Current.Models.MobilePartyFoodConsumptionModel : null;
                if (model != null)
                {
                    var en = model.CalculateDailyBaseFoodConsumptionf(mp, true);
                    var full = model.CalculateDailyFoodConsumptionf(mp, en);
                    foreach (var ln in full.GetLines())
                        if (Math.Abs(ln.Item2) > 0.0005f) ch.Add(Cut619(ln.Item1, 40), ln.Item2.ToString("+0.00;-0.00;0", CultureInfo.InvariantCulture), ln.Item2 < 0f ? Card5RowVM.Loss : Card5RowVM.Gain);
                }
            }
            catch (Exception e) { Stumble("Card619.FoodModel", e); }
            f.Add(ch);
            f.Add("Days it lasts", days >= 0 ? days.ToString() : "-");
            // zima
            var st = Settings.Current;
            float wb = 0f;
            bool winter = false;
            try { winter = WinterBite.WinterNow(); wb = WinterBite.PartyFoodBonus(mp); } catch { }
            int most = st != null ? Math.Max(0, st.WinterPartyFoodExtraPercent) : 0;
            f.Add("Winter extra", winter ? "+" + (wb * 100f).ToString("0", CultureInfo.InvariantCulture) + "% (most " + most + "%)" : "not winter", wb > 0f ? Card5RowVM.Loss : Card5RowVM.Plain,
                  "In winter an army eats more - up to " + most + "% in the coldest north, less in warmer realms and the south. Horse fodder is counted on its own.");
            // co w taborze
            var bag = mp.ItemRoster;
            if (bag != null)
            {
                var items = new List<KeyValuePair<string, int>>();
                for (int i = 0; i < bag.Count; i++)
                {
                    var el = bag.GetElementCopyAtIndex(i);
                    var it = el.EquipmentElement.Item;
                    if (it == null || el.Amount <= 0 || !it.IsFood) continue;
                    items.Add(new KeyValuePair<string, int>(it.Name.ToString(), el.Amount));
                }
                items.Sort((a, b) => b.Value.CompareTo(a.Value));
                var fr = new Card5RowVM("Kinds of food", items.Count.ToString(), Card5RowVM.Plain, "More kinds of food keep your men's morale up.");
                foreach (var kv in items) fr.Add(Cut619(kv.Key, 40), kv.Value.ToString());
                f.Add(fr);
            }
            list.Add(f);
            // wozy i udzwig
            float cap = 0f, w = 0f;
            try { cap = mp.InventoryCapacity; } catch { }
            try { w = mp.TotalWeightCarried; } catch { }
            int packs = bag != null ? bag.NumberOfPackAnimals : 0;
            var c = new Card5SectionVM("Carts and load", N619(w) + " of " + N619(cap) + " kg", true, w > cap && cap > 0f ? Card5RowVM.Loss : Card5RowVM.Plain,
                                   "What your column carries against what it can carry (the game's capacity model with carts, pack saddles and the footmen's mounts).");
            if (CampCart.CartOn) c.Add(new Card5RowVM("Carts", CampCart.Carts.ToString(), Card5RowVM.Plain, "Bought from a cartwright; each needs a pack animal to pull it.").Add("Pulled (a pack animal each)", CampCart.Pulled().ToString()));
            c.Add("Pack animals", packs.ToString());
            c.Add("Carried", N619(w) + " kg");
            c.Add("Can carry", N619(cap) + " kg");
            if (w > cap && cap > 0f) c.Add("Over the load", N619(w - cap) + " kg", Card5RowVM.Loss);
            list.Add(c);
        }

        // ------------------------------------------------------------ strony dawnego okna jako notatki
        private static void MarchTab619(CardData619 d, List<Card5SectionVM> list)
        {
            var mv = d.Mv;
            var sp = new Card5SectionVM("Speed", mv != null && mv.Ok ? N619(mv.Result) + " on the map" : "not available", true);
            if (mv != null) Notes619(sp, SpeedText(mv));
            list.Add(sp);
            var col = new Card5SectionVM("Marching column", d.Col != null ? "at most " + N619(d.Col.Cap) : "rule off", false);
            Notes619(col, ColumnText(d.Mp, d.Col, d.Pairs, d.Next, d.Hv));
            list.Add(col);
            if (mv != null)
            {
                var hd = new Card5SectionVM("Herd", "", false);
                Notes619(hd, HerdText(mv, d.Col));
                list.Add(hd);
            }
        }

        private static void PayTab619(CardData619 d, List<Card5SectionVM> list)
        {
            var v = d.Pay;
            if (v == null) { list.Add(new Card5SectionVM("Pay", "not available", true).Add(Card5RowVM.Note("The pay cannot be worked out now."))); return; }
            var a = new Card5SectionVM("Pay", v.Total + " a day", true); Notes619(a, PayText(v)); list.Add(a);
            var b = new Card5SectionVM("Who gets what", "", false); Notes619(b, WhoText(v)); list.Add(b);
            var c = new Card5SectionVM("Where it goes", "", false); Notes619(c, WhereText(v, d.Mp)); list.Add(c);
        }

        private static void KitTab619(CardData619 d, List<Card5SectionVM> list)
        {
            var pv = d.Next;
            if (pv == null || !pv.Ok)
            {
                list.Add(new Card5SectionVM("Kit for the next battle", "not available", true).Add(Card5RowVM.Note(pv != null && !string.IsNullOrEmpty(pv.Why) ? pv.Why : "The hand-out cannot be worked out now.")));
                return;
            }
            var top = new Card5SectionVM("Kit for the next battle", pv.Men + " men", true);
            Notes619(top, KitPreview.ListDesc(pv));
            list.Add(top);
            foreach (var t in pv.Rows)
            {
                if (t.Men <= 0) continue;
                string val = t.Missing > 0 ? t.Missing + " empty" : "full kit";
                if (t.Foot > 0) val += ", " + t.Foot + " on foot";
                var s = new Card5SectionVM(Cut619(t.Name + " x" + t.Men, 34), val, false, t.Missing > 0 || t.Foot > 0 ? Card5RowVM.Loss : Card5RowVM.Plain, KitPreview.RowHint(t));
                Notes619(s, KitPreview.TypeText(pv, t));
                list.Add(s);
            }
            var u = new Card5SectionVM("Unused in the troops' armoury", "", false, Card5RowVM.Plain, "What is left in the troops' armoury after the hand-out, and why no man took it.");
            Notes619(u, KitPreview.UnusedText(pv));
            list.Add(u);
        }

        private static void NewsTab619(List<Card5SectionVM> list)
        {
            var items = PlayerNews.Newest();
            if (items.Count == 0)
            {
                list.Add(new Card5SectionVM("Recent messages", "none yet", true).Add(Card5RowVM.Note("Messages about your men are kept here, the last " + PlayerNews.Keep + ". None since this campaign was loaded.")));
                return;
            }
            bool first = true;
            foreach (var it in items)
            {
                var s = new Card5SectionVM(Cut619(PlayerNews.Title(it), 44), Cut619(it.Topic, 20), first, Card5RowVM.Plain, PlayerNews.Hint(it));
                Notes619(s, PlayerNews.PageText(it));
                list.Add(s);
                first = false;
            }
        }

        private static void LastTab619(List<Card5SectionVM> list)
        {
            var b = KitGaps.Last;
            if (b == null || b.All == null)
            {
                list.Add(new Card5SectionVM("Last battle", "nothing recorded yet", true).Add(Card5RowVM.Note(GarrisonKit.OwnKitOn
                    ? "Recorded as your men take the field in a battle - what each of them went without. No battle of your men since this campaign was loaded."
                    : "Recorded only when Troops Fight With Own Kit Only is on - without it your men fight in their troop's full kit.")));
                return;
            }
            var a = b.All;
            int foot = a.Foot + a.NoSaddle;
            var s = new Card5SectionVM("Last battle - " + Cut619(BattleDate(b.When), 34), a.Men + " men", true, a.Missing > 0 || foot > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
            s.Add("Kit slots empty", a.Missing.ToString(), a.Missing > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
            s.Add("Riders on foot", foot.ToString(), foot > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
            list.Add(s);
            var t = new Card5SectionVM("The whole record", "", false);
            Notes619(t, LastBattleText());
            list.Add(t);
        }

        // ------------------------------------------------------------ zdjecia autotestu 618 (StewardReport618.ArmyShotStep)
        /// <summary>Otwiera karte na mapie z prawdziwymi danymi biezacej gry (bez pauzy, przyciski dzialaja jak u gracza - autotest ich nie klika). null - otwarta.</summary>
        internal static string PhotoCard619(int tab)
        {
            if (!On) return "klucz Army Review Enabled NIE";
            var s = Settings.Current;
            if (s == null || !s.ArmyReviewCard619) return "klucz Army Review As Parchment Card NIE";
            if (Card5.IsOpen) return "inna karta otwarta (" + Card5.Key + ")";
            if (Card5Ask.AnyActive()) return "okienko na ekranie";
            _tab619 = Math.Max(0, Math.Min(Tabs619.Length - 1, tab));
            string err = OpenCard619(false, true);
            if (err != null) return err;
            if (!CardOpen619) return "karta nie otwarta";
            PhotoExpand619();
            return null;
        }

        internal static bool PhotoOpen619 { get { return CardOpen619 && _photo619; } }

        internal static void PhotoTab619(int tab)
        {
            var vm = Card5.Current;
            if (vm == null || !CardOpen619) return;
            vm.SelectTab(tab);
            PhotoExpand619();
        }

        private static void PhotoExpand619()
        {
            var vm = Card5.Current;
            if (vm != null && CardOpen619) vm.ExpandAll(true);
        }

        internal static void PhotoClose619()
        {
            if (CardOpen619) Card5.Close("autotest zdjec");
            _photo619 = false;
            _tab619 = 0;
        }
    }
}
