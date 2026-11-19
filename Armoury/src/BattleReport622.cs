using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;

namespace Armoury
{
    /// <summary>
    /// 622g - RAPORT BITWY NA KARCIE STYLU 5 (katalog docs/WIDOKI-STYL5-KATALOG.md, partia 5 "obok ekranow gry"; klucz MCM BattleReport622).
    /// NOWA karta OBOK tablicy wynikow gry (SPScoreboard / symulacja) - nie zamiast niej: tablica gry (takze siatka statkow bitwy morskiej) zostaje bez zmian,
    /// karta pokazuje sie dopiero na mapie, po zamknieciu tablicy i ekranow lupu, przed oknem/karta lupu 619 (ta sama bramka i ten sam 1 s spokoju co okno lupu -
    /// SpoilsWindow.Step woła Step622 przed raportem lupu).
    /// MIGAWKA STRAT (nowe sledzenie, tylko odczyt): latki SpoilsReport na PlayerEncounter.DoApplyMapEventResults - prefiks (Before: slawa, wplywy, morale,
    /// jency w taborze przed wynikiem) i postfiks (After: strony bitwy z MapEventSide/MapEventParty - na starcie, zabici, ranni, rozbici; straty druzyny gracza
    /// wedlug rodzaju i typu z DiedInBattle/WoundedInBattle/RoutedInBattle; udzial w walce z ContributionToBattle; roznica slawy i wplywow); finalizer DoEnd
    /// (Done) - raport gotowy. Ciosy gracza i towarzyszy: zdarzenie gry OnHeroCombatHitEvent (tylko ciosy powalajace, tylko druzyna gracza; licznik od nowa
    /// przy nowej bitwie gracza). Konie: licznik sesji ksiegi koni 619 (HorseLedger619.KilledRun) od poprzedniego raportu. Jency: roznica taboru jencow
    /// przy otwarciu karty wobec migawki sprzed wyniku (ekran lupu gry i Spoils of War juz za nami - bramka czeka na koniec Spoils).
    /// Karta: tytul z wynikiem i miejscem, herb przeciwnika w rogu, sekcje: The two sides, Your losses (rodzaj -> typ), Horses, Prisoners, Fame, Notable deeds,
    /// Allies. Przyciski: Loot (karta/okno lupu 619 od razu, gdy raport lupu czeka; inaczej wylaczony z powodem) i Close (Enter, Esc).
    /// Bez walki (zero strat obu stron i zero ciosow - poddanie, zbior ochotnikow) - bez karty. Gracz w niewoli albo raport starszy niz 2 dni - bez karty.
    /// Klucz NIE: nic nie liczy i nic nie pokazuje (okno lupu jak dotad). Zadnego SwitchToMenu/ExitToLast; karta zamyka sie tylko zmiana ekranu (jak okno lupu).
    /// </summary>
    internal static class BattleReport622
    {
        internal const string P = "Raport bitwy (622g): ";
        internal const string CardKey = "raport-bitwy";
        private const double AutotestCloseSec = 1.5, PhotoCloseSec = 12.0, ExpireDays = 2.0;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal sealed class Loss { public string Name = ""; public int Kind; public int Killed, Wounded, Routed; }
        internal sealed class Side { public string Leader = "", Faction = ""; public int Parties, Start, Killed, Wounded, Routed; }
        internal sealed class Ally { public string Name = ""; public int Start, Killed, Wounded; }

        internal sealed class Rep
        {
            public int Id;
            public string Place = "", Date = "";
            public int Outcome;                    // 1 wygrana, -1 przegrana, 0 bez rozstrzygniecia
            public bool Sea, Siege, Hideout, Raid;
            public readonly Side Mine = new Side(), Foe = new Side();
            public Banner FoeBanner;
            public string FoeName = "";
            public int OwnStart;
            public readonly List<Loss> Own = new List<Loss>();
            public readonly List<Ally> Allies = new List<Ally>();
            public float Renown, Influence, Morale;
            public int Horses;
            public int Struck, CompStruck, CompBestN;
            public string CompBest = "";
            public readonly List<string> LordsStruck = new List<string>();
            public float Share = -1f;
            public bool YouWounded;
            public readonly List<string> CompWounded = new List<string>();
            public Dictionary<CharacterObject, int> Pris0;
            public HashSet<Hero> PrisH0;
            public bool Ready, Shown;
            public double Day;
        }

        private sealed class Pre
        {
            public MapEvent Me;
            public float Renown, Influence, Morale;
            public Dictionary<CharacterObject, int> Pris;
            public HashSet<Hero> PrisH;
        }

        private static Pre _pre;
        private static Rep _pend, _last;
        private static int _nextId, _shown, _dropped, _stumbles;
        private static bool _cardOpen, _photo;
        private static long _openedAt;
        private static int _horseMark;
        // ciosy bohaterow druzyny gracza (OnHeroCombatHitEvent) - od nowa przy nowej bitwie gracza
        private static MapEvent _hitMe;
        private static int _hitYou, _hitComp;
        private static readonly Dictionary<string, int> _hitBy = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly List<string> _hitLords = new List<string>();

        internal static bool On { get { var s = Settings.Current; return s != null && s.BattleReport622; } }
        internal static bool CardOpen { get { return _cardOpen && Card5.IsOpen && Card5.Key == CardKey; } }
        /// <summary>Raport gotowy czeka albo karta otwarta (SpoilsWindow.IsOpen - Kronika i sceny prologu czekaja; okno lupu czeka w Step).</summary>
        internal static bool Busy { get { return _cardOpen || Waiting; } }
        internal static bool Waiting { get { var r = _pend; return r != null && r.Ready && !r.Shown; } }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 8) Log.Error("BattleReport622." + where + " (potkniecie " + _stumbles + ")", e);
        }

        private static string N(long v) { return v.ToString("N0", Inv); }

        internal static void Reset()
        {
            _pre = null; _pend = null; _last = null; _cardOpen = false; _photo = false;
            _horseMark = HorseLedger619.KilledRun; _hitMe = null; _hitYou = _hitComp = 0; _hitBy.Clear(); _hitLords.Clear();
        }

        internal static void GameEnd() { _pre = null; _pend = null; _hitMe = null; }

        // ------------------------------------------------------------ zdarzenia (tylko odczyt)

        /// <summary>OnHeroCombatHitEvent: cios bohatera. Liczy tylko ciosy powalajace bohaterow druzyny gracza w bitwie gracza.</summary>
        internal static void OnHeroHit(CharacterObject attacker, CharacterObject attacked, PartyBase party, WeaponComponentData weapon, bool isFatal, int xp)
        {
            if (!isFatal || attacker == null || party == null || party != PartyBase.MainParty) return;
            try
            {
                if (!On) return;
                var me = MapEvent.PlayerMapEvent;
                if (me == null) return;
                if (!ReferenceEquals(me, _hitMe)) { _hitMe = me; _hitYou = _hitComp = 0; _hitBy.Clear(); _hitLords.Clear(); }
                var h = attacker.HeroObject;
                if (h == Hero.MainHero)
                {
                    _hitYou++;
                    if (attacked != null && attacked.IsHero && _hitLords.Count < 6)
                    {
                        string nm = attacked.Name != null ? attacked.Name.ToString() : "";
                        if (nm.Length > 0 && !_hitLords.Contains(nm)) _hitLords.Add(nm);
                    }
                }
                else
                {
                    _hitComp++;
                    string nm = attacker.Name != null ? attacker.Name.ToString() : "?";
                    int n; _hitBy.TryGetValue(nm, out n); _hitBy[nm] = n + 1;
                }
            }
            catch (Exception e) { Stumble("OnHeroHit", e); }
        }

        private static Dictionary<CharacterObject, int> PrisSnap(MobileParty mp, out HashSet<Hero> heroes)
        {
            var d = new Dictionary<CharacterObject, int>();
            heroes = new HashSet<Hero>();
            var r = mp != null ? mp.PrisonRoster : null;
            if (r == null) return d;
            for (int i = 0; i < r.Count; i++)
            {
                var el = r.GetElementCopyAtIndex(i);
                if (el.Character == null || el.Number <= 0) continue;
                if (el.Character.IsHero) { if (el.Character.HeroObject != null) heroes.Add(el.Character.HeroObject); continue; }
                int n; d.TryGetValue(el.Character, out n); d[el.Character] = n + el.Number;
            }
            return d;
        }

        /// <summary>Prefiks DoApplyMapEventResults (z SpoilsReport.ApplyResultsPrefix, przed jego kluczami): stan przed wynikiem.</summary>
        internal static void Before(MapEvent me)
        {
            _pre = null;
            try
            {
                if (!On || me == null || !me.IsPlayerMapEvent) return;
                var p = new Pre { Me = me };
                var cl = Clan.PlayerClan; var mp = MobileParty.MainParty;
                p.Renown = cl != null ? cl.Renown : 0f;
                p.Influence = cl != null ? cl.Influence : 0f;
                p.Morale = mp != null ? mp.Morale : 0f;
                p.Pris = PrisSnap(mp, out p.PrisH);
                _pre = p;
            }
            catch (Exception e) { Stumble("Before", e); _pre = null; }
        }

        private static Side SumSide(MapEventSide side)
        {
            var s = new Side();
            if (side == null) return s;
            try
            {
                var lp = side.LeaderParty;
                s.Leader = lp != null ? (lp.LeaderHero != null && lp.LeaderHero.Name != null ? lp.LeaderHero.Name.ToString() : (lp.Name != null ? lp.Name.ToString() : "")) : "";
                s.Faction = side.MapFaction != null && side.MapFaction.Name != null ? Card5Deal.Nm(side.MapFaction) : "";   // 623v: rod przez ClanTitle
                foreach (var p in side.Parties)
                {
                    if (p == null) continue;
                    s.Parties++;
                    s.Start += p.HealthyManCountAtStart;
                    if (p.DiedInBattle != null) s.Killed += p.DiedInBattle.TotalManCount;
                    if (p.WoundedInBattle != null) s.Wounded += p.WoundedInBattle.TotalManCount;
                    if (p.RoutedInBattle != null) s.Routed += p.RoutedInBattle.TotalManCount;
                }
            }
            catch (Exception e) { Stumble("SumSide", e); }
            return s;
        }

        private static void AddLosses(Dictionary<CharacterObject, Loss> map, TroopRoster r, int what)
        {
            if (r == null) return;
            for (int i = 0; i < r.Count; i++)
            {
                var el = r.GetElementCopyAtIndex(i);
                var ch = el.Character;
                if (ch == null || el.Number <= 0) continue;
                Loss l;
                if (!map.TryGetValue(ch, out l))
                {
                    l = new Loss { Kind = ch.IsHero ? 4 : ArmyReview.KindOf(ch) };
                    l.Name = ch.IsHero ? (ch.HeroObject == Hero.MainHero ? "You" : (ch.Name != null ? ch.Name.ToString() : "?")) : (ch.Name != null ? ch.Name.ToString() : ch.StringId);
                    map[ch] = l;
                }
                if (what == 0) l.Killed += el.Number; else if (what == 1) l.Wounded += el.Number; else l.Routed += el.Number;
            }
        }

        /// <summary>Postfiks DoApplyMapEventResults (z SpoilsReport.ApplyResultsPostfix): migawka bitwy - raport czeka na DoEnd.</summary>
        internal static void After(MapEvent me)
        {
            var pre = _pre; _pre = null;
            try
            {
                if (!On || me == null) return;
                var mainSide = PartyBase.MainParty != null ? PartyBase.MainParty.Side : BattleSideEnum.None;
                if (mainSide != BattleSideEnum.Attacker && mainSide != BattleSideEnum.Defender) return;
                var mine = me.GetMapEventSide(mainSide);
                var foe = me.GetMapEventSide(mainSide == BattleSideEnum.Attacker ? BattleSideEnum.Defender : BattleSideEnum.Attacker);
                var r = new Rep { Id = ++_nextId, Day = CampaignTime.Now.ToDays, Date = CampaignTime.Now.ToString() };
                r.Sea = me.IsNavalMapEvent; r.Siege = me.IsSiegeAssault || me.IsSallyOut || me.IsSiegeOutside || me.IsSiegeAmbush; r.Hideout = me.IsHideoutBattle; r.Raid = me.IsRaid;
                r.Outcome = me.WinningSide == mainSide ? 1 : (me.DefeatedSide == mainSide ? -1 : 0);
                try
                {
                    var st = me.MapEventSettlement;
                    if (st == null) { try { st = SpoilsWindow.NearestPlace(me.Position.ToVec2()); } catch { } }
                    r.Place = st != null && st.Name != null ? st.Name.ToString() : "";
                }
                catch { r.Place = ""; }
                SideInto(r.Mine, mine); SideInto(r.Foe, foe);
                try
                {
                    var lp = foe != null ? foe.LeaderParty : null;
                    r.FoeBanner = lp != null ? lp.Banner : null;
                    if (r.FoeBanner == null && foe != null && foe.MapFaction != null) r.FoeBanner = foe.MapFaction.Banner;
                    r.FoeName = r.Foe.Leader;
                }
                catch (Exception e) { Stumble("After.banner", e); }
                // druzyna gracza i sojusznicy
                MapEventParty own = null; long contribAll = 0;
                if (mine != null)
                    foreach (var p in mine.Parties)
                    {
                        if (p == null) continue;
                        contribAll += Math.Max(0, p.ContributionToBattle);
                        if (p.Party == PartyBase.MainParty) { own = p; continue; }
                        r.Allies.Add(new Ally
                        {
                            Name = p.Party != null && p.Party.Name != null ? p.Party.Name.ToString() : "?",
                            Start = p.HealthyManCountAtStart,
                            Killed = p.DiedInBattle != null ? p.DiedInBattle.TotalManCount : 0,
                            Wounded = p.WoundedInBattle != null ? p.WoundedInBattle.TotalManCount : 0
                        });
                    }
                if (own != null)
                {
                    r.OwnStart = own.HealthyManCountAtStart;
                    var map = new Dictionary<CharacterObject, Loss>();
                    AddLosses(map, own.DiedInBattle, 0);
                    AddLosses(map, own.WoundedInBattle, 1);
                    AddLosses(map, own.RoutedInBattle, 2);
                    foreach (var kv in map)
                    {
                        r.Own.Add(kv.Value);
                        if (kv.Key.IsHero && kv.Key.HeroObject != Hero.MainHero && kv.Value.Wounded > 0) r.CompWounded.Add(kv.Value.Name);
                    }
                    if (mine != null && mine.Parties.Count > 1 && contribAll > 0) r.Share = (float)Math.Max(0, own.ContributionToBattle) / contribAll;
                }
                try { r.YouWounded = Hero.MainHero != null && Hero.MainHero.IsWounded; } catch { }
                // slawa, wplywy, morale - roznica wobec stanu sprzed wyniku (bez migawki: udzial druzyny z gry)
                var cl = Clan.PlayerClan; var mp = MobileParty.MainParty;
                if (pre != null && ReferenceEquals(pre.Me, me))
                {
                    r.Renown = (cl != null ? cl.Renown : 0f) - pre.Renown;
                    r.Influence = (cl != null ? cl.Influence : 0f) - pre.Influence;
                    r.Morale = (mp != null ? mp.Morale : 0f) - pre.Morale;
                    r.Pris0 = pre.Pris; r.PrisH0 = pre.PrisH;
                }
                else if (own != null)
                {
                    r.Renown = own.GainedRenown; r.Influence = own.GainedInfluence;
                }
                // ciosy bohaterow
                if (ReferenceEquals(_hitMe, me))
                {
                    r.Struck = _hitYou; r.CompStruck = _hitComp;
                    r.LordsStruck.AddRange(_hitLords);
                    foreach (var kv in _hitBy) if (kv.Value > r.CompBestN) { r.CompBestN = kv.Value; r.CompBest = kv.Key; }
                }
                _hitMe = null; _hitYou = _hitComp = 0; _hitBy.Clear(); _hitLords.Clear();
                // konie (ksiega koni 619 - licznik sesji)
                int k = HorseLedger619.KilledRun;
                r.Horses = Math.Max(0, k - _horseMark);
                _horseMark = k;
                int casualties = r.Mine.Killed + r.Mine.Wounded + r.Mine.Routed + r.Foe.Killed + r.Foe.Wounded + r.Foe.Routed;
                if (casualties <= 0 && r.Struck + r.CompStruck <= 0)
                {
                    Log.Info(P + "bitwa bez walki (zero strat obu stron, poddanie albo odwrot) - bez karty | " + Brief(r) + ".");
                    return;
                }
                if (_pend != null && !_pend.Shown) { _dropped++; Log.Info(P + "raport " + _pend.Id + " nie pokazany - zastapiony nowa bitwa (" + r.Id + ")."); }
                _pend = r;
                Log.Info(P + "migawka bitwy " + r.Id + " | " + Brief(r) + ".");
            }
            catch (Exception e) { Stumble("After", e); }
        }

        private static void SideInto(Side to, MapEventSide from)
        {
            var s = SumSide(from);
            to.Leader = s.Leader; to.Faction = s.Faction; to.Parties = s.Parties; to.Start = s.Start; to.Killed = s.Killed; to.Wounded = s.Wounded; to.Routed = s.Routed;
        }

        private static string Brief(Rep r)
        {
            return (r.Outcome > 0 ? "wygrana" : r.Outcome < 0 ? "przegrana" : "bez rozstrzygniecia") + (r.Sea ? ", morze" : "") + (r.Siege ? ", oblezenie" : "") + (r.Hideout ? ", kryjowka" : "")
                   + " | nasi " + r.Mine.Start + " (zab. " + r.Mine.Killed + ", ran. " + r.Mine.Wounded + ", rozb. " + r.Mine.Routed + ", partii " + r.Mine.Parties + ")"
                   + " | wrog " + r.Foe.Start + " (zab. " + r.Foe.Killed + ", ran. " + r.Foe.Wounded + ", rozb. " + r.Foe.Routed + ", partii " + r.Foe.Parties + ")"
                   + " | druzyna " + r.OwnStart + ", typow ze stratami " + r.Own.Count + " | konie " + r.Horses + " | slawa " + r.Renown.ToString("0.#", Inv) + ", wplywy " + r.Influence.ToString("0.#", Inv)
                   + " | ciosy " + r.Struck + "/" + r.CompStruck + (r.Share >= 0 ? " | udzial " + (r.Share * 100f).ToString("0", Inv) + "%" : "");
        }

        /// <summary>Finalizer DoEnd (z SpoilsReport.DoEndFinalizer): raport gotowy do pokazania.</summary>
        internal static void Done(string how)
        {
            try
            {
                var r = _pend;
                if (r == null || r.Ready) return;
                r.Ready = true;
                Log.Info(P + "raport " + r.Id + " gotowy (" + how + ").");
            }
            catch (Exception e) { Stumble("Done", e); }
        }

        // ------------------------------------------------------------ pokazanie (SpoilsWindow.Step - ta sama bramka co okno lupu, przed raportem lupu)

        /// <summary>SpoilsWindow.Step (4 razy na sekunde): raport bez DoEnd (spotkanie juz zamkniete) - gotowy; powody porzucenia. true - raport czeka na karte.</summary>
        internal static bool StepWaiting()
        {
            var r = _pend;
            if (r == null) return false;
            try
            {
                if (!r.Ready && PlayerEncounter.Current == null && (MobileParty.MainParty == null || MobileParty.MainParty.MapEvent == null)) Done("spotkanie zamkniete bez DoEnd");
                if (!r.Ready || r.Shown) return false;
                string why = !On ? "klucz Battle Report NIE"
                           : (Hero.MainHero == null || Hero.MainHero.IsPrisoner) ? "gracz w niewoli"
                           : CampaignTime.Now.ToDays - r.Day > ExpireDays ? "raport starszy niz 2 dni (bramka nie przepuscila)" : null;
                if (why != null) { r.Shown = true; _pend = null; _dropped++; Log.Info(P + "raport " + r.Id + " bez karty: " + why + "."); return false; }
                return true;
            }
            catch (Exception e) { Stumble("StepWaiting", e); _pend = null; return false; }
        }

        /// <summary>Bramka okna lupu przepuscila (1 s spokoju): karta. Nie weszla - raport porzucony (to nowy widok, nie ma starego).</summary>
        internal static void ShowNow(bool autotest)
        {
            var r = _pend;
            if (r == null) return;
            string err = Open(r, false);
            if (err != null)
            {
                r.Shown = true; _pend = null; _dropped++;
                Log.Info(P + "karta raportu " + r.Id + " nie weszla (" + err + ") - bez karty, dalej okno lupu jak dotad.");
                return;
            }
            if (!autotest) { try { Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop; } catch { } }
        }

        private static string Open(Rep r, bool photo)
        {
            Card5VM vm;
            try { vm = Build(r); }
            catch (Exception e) { Stumble("Build", e); return "wyjatek budowy karty " + e.GetType().Name; }
            string err = Card5.Open(vm, null, CardKey, delegate (string how) { OnClosed(r, how); });
            if (err != null) { try { vm.OnFinalize(); } catch { } return err; }
            _cardOpen = true; _photo = photo; _openedAt = Stopwatch.GetTimestamp();
            if (!photo) { r.Shown = true; _shown++; }
            Log.Info(P + "karta raportu " + r.Id + " otwarta" + (photo ? " (zdjecie autotestu)" : "") + " | pokazanych w sesji " + _shown + ", porzuconych " + _dropped + ".");
            return null;
        }

        private static void OnClosed(Rep r, string how)
        {
            _cardOpen = false;
            bool wasPhoto = _photo; _photo = false;
            if (wasPhoto) return;
            _last = r;
            if (ReferenceEquals(_pend, r)) _pend = null;
        }

        /// <summary>Co klatke (SpoilsWindow.AppTick), gdy karta otwarta: zgodnosc z Card5 i bezpiecznik autotestu (jak okno lupu - inaczej test stoi).</summary>
        internal static void FrameTick()
        {
            if (!_cardOpen) return;
            try
            {
                if (!Card5.IsOpen || Card5.Key != CardKey) { _cardOpen = false; _photo = false; return; }
                int m = LogGate.Mode;
                if (m != 1 && m != 2) return;
                double lim = _photo ? PhotoCloseSec : AutotestCloseSec;
                if ((Stopwatch.GetTimestamp() - _openedAt) / (double)Stopwatch.Frequency >= lim) Card5.Close("autotest " + lim.ToString("0.0", Inv) + " s");
            }
            catch (Exception e) { Stumble("FrameTick", e); }
        }

        // ------------------------------------------------------------ tresc karty

        private static int Tone(double v) { return v > 0.05 ? Card5RowVM.Gain : v < -0.05 ? Card5RowVM.Loss : Card5RowVM.Plain; }
        private static string Signed(double v) { long n = (long)Math.Round(v); return (n > 0 ? "+" : "") + N(n); }
        private static string Men(int n) { return N(n) + (n == 1 ? " man" : " men"); }

        private static string Cut(string s, int max)
        {
            s = (s ?? "").Replace('\n', ' ');
            return s.Length <= max ? s : s.Substring(0, Math.Max(1, max - 3)).TrimEnd() + "...";
        }

        private static string LossText(int killed, int wounded, int routed)
        {
            var parts = new List<string>();
            if (killed > 0) parts.Add(N(killed) + " killed");
            if (wounded > 0) parts.Add(N(wounded) + " wounded");
            if (routed > 0) parts.Add(N(routed) + " fled");
            return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "no losses";
        }

        private static string TitleOf(Rep r)
        {
            string what = r.Outcome > 0 ? "Victory" : r.Outcome < 0 ? "Defeat" : "The fighting broke off";
            string where = r.Sea ? (r.Place.Length > 0 ? " at sea off " + r.Place : " at sea")
                         : r.Hideout ? " at the hideout" + (r.Place.Length > 0 ? " near " + r.Place : "")
                         : r.Siege ? (r.Place.Length > 0 ? " at the walls of " + r.Place : " at the walls")
                         : (r.Place.Length > 0 ? " near " + r.Place : "");
            return what + where;
        }

        internal static Card5VM Build(Rep r)
        {
            var vm = new Card5VM(TitleOf(r), r.Date ?? "");
            vm.KeepOnMenuChange = true;   // jak karta lupu - zamyka tylko zmiana ekranu
            string foe = r.Foe.Leader.Length > 0 ? r.Foe.Leader + (r.Foe.Faction.Length > 0 && r.Foe.Faction != r.Foe.Leader ? " of " + r.Foe.Faction : "") : "the enemy";
            vm.IntroText = (r.Mine.Parties > 1 ? "You and your allies, " : "Your company, ") + Men(r.Mine.Start) + ", against " + foe + ", " + Men(r.Foe.Start) + ".";
            try
            {
                if (r.FoeBanner != null && !string.IsNullOrEmpty(r.FoeBanner.BannerCode)) vm.SetOther(new BannerImageIdentifierVM(r.FoeBanner, true), Cut(r.Foe.Leader, 22));
            }
            catch (Exception e) { Stumble("Build.banner", e); }

            // THE TWO SIDES
            var sides = new Card5SectionVM("The two sides", Men(r.Mine.Start) + " against " + Men(r.Foe.Start), true, Card5RowVM.Plain,
                                           "Men fit to fight when the battle began, and what became of them.");
            var my = sides.Add("Your side" + (r.Mine.Leader.Length > 0 ? ": " + Cut(r.Mine.Leader, 26) : ""), LossText(r.Mine.Killed, r.Mine.Wounded, r.Mine.Routed),
                               r.Mine.Killed > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
            my.Add("Took the field", Men(r.Mine.Start));
            if (r.Mine.Parties > 1) my.Add("Parties", N(r.Mine.Parties));
            my.Add("Killed", N(r.Mine.Killed), r.Mine.Killed > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
            my.Add("Wounded", N(r.Mine.Wounded));
            if (r.Mine.Routed > 0) my.Add("Fled the field", N(r.Mine.Routed));
            var en = sides.Add("Enemy" + (r.Foe.Leader.Length > 0 ? ": " + Cut(r.Foe.Leader, 30) : ""), LossText(r.Foe.Killed, r.Foe.Wounded, r.Foe.Routed),
                               r.Foe.Killed > 0 ? Card5RowVM.Gain : Card5RowVM.Plain);
            if (r.Foe.Faction.Length > 0) en.Add("Banner", Cut(r.Foe.Faction, 30));
            en.Add("Took the field", Men(r.Foe.Start));
            if (r.Foe.Parties > 1) en.Add("Parties", N(r.Foe.Parties));
            en.Add("Killed", N(r.Foe.Killed), r.Foe.Killed > 0 ? Card5RowVM.Gain : Card5RowVM.Plain);
            en.Add("Wounded", N(r.Foe.Wounded));
            if (r.Foe.Routed > 0) en.Add("Fled the field", N(r.Foe.Routed));
            sides.Add("Outcome", r.Outcome > 0 ? "the field is yours" : r.Outcome < 0 ? "the field is theirs" : "no one held the field", r.Outcome > 0 ? Card5RowVM.Gain : r.Outcome < 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
            vm.AddSection(sides);

            // YOUR LOSSES - rodzaj, rozwiniecie: typy
            int k = 0, w = 0, f = 0;
            foreach (var l in r.Own) { k += l.Killed; w += l.Wounded; f += l.Routed; }
            var loss = new Card5SectionVM("Your losses", LossText(k, w, f), k + w + f > 0, k > 0 ? Card5RowVM.Loss : Card5RowVM.Plain,
                                          "Your own company only - by kind of troop; open a line to see each troop.");
            loss.Add("Your men who took the field", Men(r.OwnStart));
            for (int kind = 0; kind <= 4; kind++)
            {
                var list = new List<Loss>();
                int kk = 0, ww = 0, ff = 0;
                foreach (var l in r.Own) if (l.Kind == kind) { list.Add(l); kk += l.Killed; ww += l.Wounded; ff += l.Routed; }
                if (list.Count == 0) continue;
                list.Sort(delegate (Loss a, Loss b) { return (b.Killed * 3 + b.Wounded + b.Routed).CompareTo(a.Killed * 3 + a.Wounded + a.Routed); });
                var row = loss.Add(kind == 4 ? "You and your companions" : ArmyReview.KindName(kind + 1), LossText(kk, ww, ff), kk > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                int shown = 0, rk = 0, rw = 0, rf = 0;
                foreach (var l in list)
                {
                    if (shown < 12) { row.Add(Cut(l.Name, 40), LossText(l.Killed, l.Wounded, l.Routed), l.Killed > 0 ? Card5RowVM.Loss : Card5RowVM.Plain); shown++; }
                    else { rk += l.Killed; rw += l.Wounded; rf += l.Routed; }
                }
                if (rk + rw + rf > 0) row.Add("Other troops", LossText(rk, rw, rf));
            }
            vm.AddSection(loss);

            // HORSES - ksiega koni 619
            {
                int lame = 0, have = -1;
                try { have = HorseLedger619.Holdings(out lame); } catch { have = -1; }
                var hs = new Card5SectionVM("Horses", r.Horses > 0 ? N(r.Horses) + (r.Horses == 1 ? " horse killed" : " horses killed") : "none killed", false,
                                            r.Horses > 0 ? Card5RowVM.Loss : Card5RowVM.Plain, "From the horse ledger: your riding horses killed under your men in this battle.");
                hs.Add("Killed under your men", N(r.Horses), r.Horses > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                if (have >= 0) hs.Add("Riding horses you have now", N(have) + (lame > 0 ? " (" + N(lame) + " lame)" : ""));
                if (!HorseLedger619.On) hs.Add(Card5RowVM.Note("The horse ledger is switched off (Horse Ledger in the mod settings), so horses killed are not counted."));
                vm.AddSection(hs);
            }

            // PRISONERS - roznica taboru jencow wobec stanu sprzed wyniku
            PrisonersSection(vm, r);

            // FAME
            if (Math.Abs(r.Renown) >= 0.5f || Math.Abs(r.Influence) >= 0.5f || Math.Abs(r.Morale) >= 0.5f)
            {
                var fame = new Card5SectionVM("Fame", Math.Abs(r.Renown) >= 0.5f ? Signed(r.Renown) + " renown" : Math.Abs(r.Influence) >= 0.5f ? Signed(r.Influence) + " influence" : Signed(r.Morale) + " morale",
                                              false, Tone(Math.Abs(r.Renown) >= 0.5f ? r.Renown : Math.Abs(r.Influence) >= 0.5f ? r.Influence : r.Morale),
                                              "What the battle did to your name, your say in the realm and your men's spirits.");
                if (Math.Abs(r.Renown) >= 0.5f) fame.Add("Renown", Signed(r.Renown), Tone(r.Renown));
                if (Math.Abs(r.Influence) >= 0.5f) fame.Add("Influence", Signed(r.Influence), Tone(r.Influence));
                if (Math.Abs(r.Morale) >= 0.5f) fame.Add("Morale of your men", Signed(r.Morale), Tone(r.Morale));
                vm.AddSection(fame);
            }

            // NOTABLE DEEDS
            var deeds = new Card5SectionVM("Notable deeds", "", true, Card5RowVM.Plain, "What stood out in the fighting.");
            if (r.Struck > 0)
            {
                var row = deeds.Add("You struck down", r.Struck == 1 ? "1 foe" : N(r.Struck) + " foes", Card5RowVM.Gain);
                foreach (var nm in r.LordsStruck) row.Add(Cut(nm, 40), "a lord", Card5RowVM.Gain);
            }
            if (r.CompStruck > 0)
            {
                var row = deeds.Add("Your companions struck down", r.CompStruck == 1 ? "1 foe" : N(r.CompStruck) + " foes", Card5RowVM.Gain);
                if (r.CompBest.Length > 0) row.Add("The boldest: " + Cut(r.CompBest, 30), N(r.CompBestN));
            }
            if (r.Outcome > 0 && r.Mine.Start > 0 && r.Foe.Start >= r.Mine.Start * 3 / 2)
                deeds.Add("Won against the odds", Men(r.Mine.Start) + " against " + N(r.Foe.Start), Card5RowVM.Gain);
            if (r.Share >= 0f && r.Mine.Parties > 1)
                deeds.Add("Your company's share of the fighting", (r.Share * 100f).ToString("0", Inv) + "%");
            if (r.Foe.Routed > 0 && r.Outcome > 0) deeds.Add("Enemies who fled the field", N(r.Foe.Routed));
            if (r.YouWounded) deeds.Add("You were wounded", "", Card5RowVM.Loss);
            if (r.CompWounded.Count > 0)
            {
                var row = deeds.Add("Companions wounded", N(r.CompWounded.Count), Card5RowVM.Loss);
                foreach (var nm in r.CompWounded) row.Add(Cut(nm, 40), "wounded", Card5RowVM.Loss);
            }
            if (deeds.Count == 0) deeds.Add(Card5RowVM.Note("No single deed stood out."));
            vm.AddSection(deeds);

            // ALLIES
            if (r.Allies.Count > 0)
            {
                var al = new Card5SectionVM("Allies", N(r.Allies.Count) + (r.Allies.Count == 1 ? " party" : " parties"), false, Card5RowVM.Plain, "Other parties that fought on your side.");
                var sorted = new List<Ally>(r.Allies);
                sorted.Sort(delegate (Ally a, Ally b) { return b.Start.CompareTo(a.Start); });
                int shown = 0;
                foreach (var a in sorted)
                {
                    if (shown++ >= 14) { al.Add("Other parties", N(sorted.Count - 14)); break; }
                    al.Add(Cut(a.Name, 34) + " (" + N(a.Start) + ")", LossText(a.Killed, a.Wounded, 0), a.Killed > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                }
                vm.AddSection(al);
            }

            // PRZYCISKI: Loot (okno/karta lupu 619 od razu) i Close
            string lootWhy = SpoilsWindow.LootWhy622();
            vm.AddButton(new Card5ButtonVM("Loot", delegate { SpoilsWindow.LootNow622(); }, true,
                                           "The account of the spoils of this battle: coin, gear, prisoners and what was left on the field.", lootWhy == null, lootWhy));
            vm.AddButton(new Card5ButtonVM("Close", null, true, "Close the report (Enter or Esc). The account of the spoils, if any, follows."), true, true);
            if (lootWhy == null) vm.FooterText = "The account of the spoils follows - or open it now with Loot.";
            return vm;
        }

        private static void PrisonersSection(Card5VM vm, Rep r)
        {
            try
            {
                if (r.Pris0 == null) return;
                HashSet<Hero> heroes;
                var now = PrisSnap(MobileParty.MainParty, out heroes);
                var gained = new List<KeyValuePair<CharacterObject, int>>();
                int troops = 0;
                foreach (var kv in now)
                {
                    int b; r.Pris0.TryGetValue(kv.Key, out b);
                    int d = kv.Value - b;
                    if (d > 0) { gained.Add(new KeyValuePair<CharacterObject, int>(kv.Key, d)); troops += d; }
                }
                var lords = new List<Hero>();
                foreach (var h in heroes) if (r.PrisH0 == null || !r.PrisH0.Contains(h)) lords.Add(h);
                if (troops + lords.Count <= 0) return;
                var ps = new Card5SectionVM("Prisoners", N(troops + lords.Count) + " taken", false, Card5RowVM.Gain, "Captives now in your train that were not there before the battle.");
                if (troops > 0)
                {
                    var row = ps.Add("Soldiers", N(troops));
                    gained.Sort(delegate (KeyValuePair<CharacterObject, int> a, KeyValuePair<CharacterObject, int> b) { return b.Value.CompareTo(a.Value); });
                    int shown = 0, rest = 0;
                    foreach (var kv in gained)
                    {
                        if (shown < 12) { row.Add(Cut(kv.Key.Name != null ? kv.Key.Name.ToString() : kv.Key.StringId, 40), N(kv.Value)); shown++; }
                        else rest += kv.Value;
                    }
                    if (rest > 0) row.Add("Others", N(rest));
                }
                if (lords.Count > 0)
                {
                    var row = ps.Add("Lords and ladies", N(lords.Count), Card5RowVM.Gain);
                    foreach (var h in lords) row.Add(Cut(h.Name != null ? h.Name.ToString() : "?", 40), h.Clan != null && h.Clan.Name != null ? Cut(Card5Deal.ClanTitle(h.Clan), 24) : "");
                }
                vm.AddSection(ps);
            }
            catch (Exception e) { Stumble("Prisoners", e); }
        }

        // ------------------------------------------------------------ autotest 618: zdjecie karty (ostatni prawdziwy raport sesji)

        internal static string PhotoOpen622()
        {
            if (!On) return "klucz Battle Report NIE";
            if (Card5.IsOpen) return "inna karta otwarta (" + Card5.Key + ")";
            if (Card5Ask.AnyActive()) return "okienko na ekranie";
            var r = _last ?? (_pend != null && _pend.Ready ? _pend : null);
            if (r == null) return "w tej sesji nie bylo bitwy z raportem (karta pokazuje sie sama po bitwie)";
            string err = Open(r, true);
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
