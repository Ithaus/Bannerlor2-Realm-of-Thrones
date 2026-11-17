using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>
    /// 616a SPIS UNIKATOW SWIATA - tylko pomiar (docs/PROJEKT-616-UNIKATY.md 3/616a). Kto ma kazdy unikat z UniqueCanon (limit 1, bez stali
    /// valyrianskiej - te liczy ValyrianBlades), gdzie i ile sztuk. Sam spis nic nie zmienia (usuwanie nadmiaru - 616c, Fix ponizej).
    /// Miejsca: zywi bohaterowie (zestaw bojowy, cywilny i ukrycia; wiezniowie i nieaktywni tez - regula sztuk ValyrianBlades.Pieces: rod gracza
    /// kazdy slot, reszta najwiecej w jednym zestawie), tabory partii (MobileParty.All), targi i schowki osad, magazyn DTE gracza, magazyny DTE
    /// partii AI i zbrojownie zalog 171 (AiGear.Armories - ten sam slownik DTE), magazyn wojenny Spoils, wozy kupcow (TradeCarts) i kuznia gracza
    /// w toku (dwa ostatnie - tylko licznik, nie do zmiany).
    /// Kiedy: raz na dobe (doba LegendaryLaw, zaraz po ValyrianBlades.Daily) i raz po wczytaniu - przy pierwszej godzinie gry po starcie sesji,
    /// gdy wozy TradeCarts sa juz odtworzone. Klucz MCM UniqueCensus.
    /// Log: glowny - jedna linia "Unikaty (spis, dzien N): ..."; Logs/(sesja)/unikaty.log - linia "Unikaty (spis) - id xN (pan: ...)" dla kazdego
    /// wzoru z nadmiarem (po wczytaniu wszystkie, na dobe - tylko zmienione).
    /// 616c NAPRAWA (Fix, po spisie): nadmiar ponad Limit(id) zamienia sie W MIEJSCU na zwykly odpowiednik (UniqueLaw.StandInFor) - zostaje 1 sztuka
    /// wedlug pierwszenstwa 2.3 (wlasciciel z kanonu przy sobie, rod gracza, glowa rodu, inny bohater, tabor AI, magazyn DTE AI / zbrojownia zalogi,
    /// targ). Woz kupca i kuznia w toku - tylko liczone. Bez zlota (kopie powstaly z niczego). Klucz MCM UniqueCopyGuard (wylaczony = tylko spis).
    /// </summary>
    internal static class UniqueCensus
    {
        // pierwszenstwo (2.3; uzyje 616c): wlasciciel 0, rod gracza 10, glowa rodu 20, inny bohater 21, tabor AI 30, magazyn DTE AI / zaloga 40, targ i woz 50
        // integracja 278: PriOwnerCiv - sztuka wlasciciela tylko w zestawie cywilnym/ukrycia (stare zapisy: blizniak po zdobyczy bojowej) - przegrywa
        // z rodem gracza, wygrywa z innymi bohaterami
        // 617b: PriKin - swoj dla wzoru (czlonek zakonu z kanonu, czlonek rodu z nazwy wzoru; UniqueCanon.IsKin) - po wlascicielu, przed rodem gracza
        private const int PriOwner = 0, PriKin = 5, PriPlayer = 10, PriOwnerCiv = 11, PriLeader = 20, PriHero = 21, PriBag = 30, PriArmory = 40, PriMarket = 50;

        internal enum Kind { Hero, Bag, Market, Stash, PlayerDte, Armory, Garrison, Stock, Cart, Forge }

        internal sealed class Copy
        {
            public string Id; public Kind Kind; public int Pri; public string Where; public bool Fixed;
            public Hero Hero; public ItemRoster Roster; public object Ref;
            public string En; public bool Mine;   // 616b: kto ma (EN, dla kuzni) i czy to rzecz rodu gracza
            public BasicCultureObject Cul;        // 616c: kultura posiadacza - dla zamiennika (UniqueLaw.StandInFor)
            public bool Kin;                      // recenzja 617 (kanon 5): bohater swoj dla wzoru (UniqueCanon.IsKin) - przy rzeczy rodu poza limitem
        }

        // 616b (kuznia, Forge.LegendAllowed): ostatni spis - ile sztuk kazdego wzoru jest POZA rodem gracza i u kogo pierwsza (wedlug pierwszenstwa)
        private static readonly Dictionary<string, KeyValuePair<int, string>> _lastOther = new Dictionary<string, KeyValuePair<int, string>>();
        private static bool _lastValid;

        /// <summary>616b: czy ostatni spis widzial sztuke tego wzoru poza rodem gracza (rod gracza kuznia sprawdza na zywo). false bez spisu (wylaczony,
        /// pierwsza godzina po wczytaniu) - wtedy tylko zywe sprawdzenie.</summary>
        internal static bool HeldElsewhere(string id, out int count, out string who)
        {
            count = 0; who = null;
            KeyValuePair<int, string> kv;
            if (!_lastValid || id == null || !_lastOther.TryGetValue(id, out kv)) return false;
            count = kv.Key; who = kv.Value;
            return count > 0;
        }

        internal static bool HasCensus { get { return _lastValid; } }

        private static bool _pendingLoad, _offLogged;
        private static int _stumbles;
        private static readonly Dictionary<string, string> _lastDetail = new Dictionary<string, string>();

        internal static bool On { get { var s = Settings.Current; return s != null && s.UniqueCensus; } }

        internal static void Reset()
        {
            _pendingLoad = false; _offLogged = false; _guardOffLogged = false; _stumbles = 0; _lastDetail.Clear(); _lastOther.Clear(); _lastValid = false;
        }

        /// <summary>Koniec LegendaryLaw.OnSession (po ValyrianBlades.OnSession): lista, zgodnosc list, spis czeka na pierwsza godzine gry.</summary>
        internal static void OnSession()
        {
            _stumbles = 0;
            _lastDetail.Clear();
            _lastOther.Clear(); _lastValid = false;
            try { UniqueCanon.Build(); Log.Info(UniqueCanon.BuildLine()); } catch (Exception e) { Stumble("UniqueCanon.Build", e); }
            try { UniqueCanon.CheckConsistency(); } catch (Exception e) { Stumble("UniqueCanon.CheckConsistency", e); }
            _pendingLoad = true;
        }

        /// <summary>Godzina gry: tylko pierwsza po starcie sesji robi spis (jedno porownanie flagi w kazdej innej).</summary>
        internal static void Hourly()
        {
            if (!_pendingLoad) return;
            _pendingLoad = false;
            Run(true);
        }

        /// <summary>Doba LegendaryLaw, po ValyrianBlades.Daily.</summary>
        internal static void Daily()
        {
            _stumbles = 0;
            bool load = _pendingLoad;   // doba przed pierwsza godzina po wczytaniu - ten spis jest spisem po wczytaniu
            _pendingLoad = false;
            Run(load);
        }

        private static void Stumble(string where, Exception e)
        {
            if (_stumbles++ < 2) Log.Error(where, e);
        }

        // ------------------------------------------------------------ spis
        private static void Run(bool load)
        {
            if (!On)
            {
                if (!_offLogged) { _offLogged = true; Log.Info("Unikaty (spis): wylaczony w ustawieniach (Unique Census)."); }
                return;
            }
            _offLogged = false;
            try
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                int newOwners = 0, lords = 0, none = 0;
                try { newOwners = UniqueCanon.EnsureOwners(out lords, out none); } catch (Exception e) { Stumble("UniqueCanon.EnsureOwners", e); }
                var map = Gather();
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                Report(map, load, ms, newOwners, lords, none);
                // 616c: naprawa po spisie (linia spisu pokazuje stan PRZED naprawa); zamienione sztuki schodza z list mapy, wiec kuznia (Remember)
                // widzi stan PO naprawie
                try { Fix(map); } catch (Exception e) { Stumble("UniqueCensus.Fix", e); }
                Remember(map);
            }
            catch (Exception e) { Stumble("UniqueCensus.Run", e); }
        }

        /// <summary>616b: zapamietaj sztuki, ktorych kuznia NIE sprawdza na zywo (Forge.HeldByPlayerSide). Pierwsza wedlug pierwszenstwa 2.3 - jej posiadacz
        /// idzie do napisu. Recenzja 616b: dawniej pomijane bylo wszystko "Mine" - schowek gracza w miescie, magazyn wojenny Spoils, tabory i zbrojownie
        /// partii rodu bez bohatera na czele (zalogi, karawany) nie byly widziane ani tu, ani na zywo (zbroja Brienne w schowku + druga z kuzni).</summary>
        private static void Remember(Dictionary<string, List<Copy>> map)
        {
            _lastOther.Clear();
            var live = new HashSet<ItemRoster>();   // tabory, ktore kuznia sprawdza na zywo: gracza i partii prowadzonych przez zywego bohatera rodu
            try
            {
                if (MobileParty.MainParty != null && MobileParty.MainParty.ItemRoster != null) live.Add(MobileParty.MainParty.ItemRoster);
                if (Clan.PlayerClan != null)
                    foreach (var h in Clan.PlayerClan.Heroes)
                    {
                        if (h == null || !h.IsAlive) continue;
                        var hp = h.PartyBelongedTo;
                        if (hp != null && hp.LeaderHero == h && hp.ItemRoster != null) live.Add(hp.ItemRoster);
                    }
            }
            catch { }
            foreach (var kv in map)
            {
                int n = 0; Copy best = null;
                foreach (var c in kv.Value)
                {
                    if (c.Mine && LiveChecked(c, live)) continue;
                    n++;
                    if (best == null || c.Pri < best.Pri) best = c;
                }
                if (n > 0) _lastOther[kv.Key] = new KeyValuePair<int, string>(n, best.En ?? "someone");
            }
            _lastValid = true;
        }

        /// <summary>Recenzja 616b: sztuka rodu gracza, ktora Forge.HeldByPlayerSide widzi sama (zestaw zywego bohatera rodu, tabor z live, magazyn DTE gracza, kuznia).</summary>
        private static bool LiveChecked(Copy c, HashSet<ItemRoster> live)
        {
            switch (c.Kind)
            {
                case Kind.Hero: return c.Hero != null && c.Hero.IsAlive && c.Hero.Clan == Clan.PlayerClan;
                case Kind.PlayerDte: return true;
                case Kind.Forge: return true;
                case Kind.Bag: return c.Roster != null && live.Contains(c.Roster);
                default: return false;
            }
        }

        internal static Dictionary<string, List<Copy>> Gather()
        {
            var map = new Dictionary<string, List<Copy>>();
            Action<Copy> add = c => { List<Copy> l; if (!map.TryGetValue(c.Id, out l)) map[c.Id] = l = new List<Copy>(); l.Add(c); };
            Func<ItemObject, bool> match = it => it != null && UniqueCanon.IsCensusId(it.StringId);

            try
            {
                var seen = new HashSet<Hero>();
                foreach (var h in Hero.AllAliveHeroes) HeroCopies(h, match, add, seen);
                foreach (var h in Hero.DeadOrDisabledHeroes) if (h != null && h.IsDisabled) HeroCopies(h, match, add, seen);
            }
            catch (Exception e) { Stumble("UniqueCensus.Heroes", e); }

            try
            {
                foreach (var mp in MobileParty.All)
                {
                    if (mp == null || mp.ItemRoster == null || !AnyIn(mp.ItemRoster)) continue;   // szybkie odrzucenie po HashSet id
                    PartyCopies(mp, add);   // lambda z napisem miejsca dopiero po trafieniu (recenzja 616a: bez obiektu na kazda partie)
                }
            }
            catch (Exception e) { Stumble("UniqueCensus.Parties", e); }

            try
            {
                foreach (var st in Settlement.All)
                {
                    if (st == null) continue;
                    if (st.ItemRoster != null && AnyIn(st.ItemRoster)) SettlementCopies(st.ItemRoster, Kind.Market, PriMarket, "targ ", "the market of ", false, st, add);
                    if (st.Stash != null && AnyIn(st.Stash)) SettlementCopies(st.Stash, Kind.Stash, PriPlayer, "schowek gracza ", "your stash in ", true, st, add);
                }
            }
            catch (Exception e) { Stumble("UniqueCensus.Settlements", e); }

            try
            {
                var dte = QuartermasterLaw.DteArmory();
                if (dte != null && AnyIn(dte)) RosterCopies(dte, Kind.PlayerDte, PriPlayer, () => "magazyn DTE gracza", () => "your quartermaster's stores", true, null, PlayerCul(), add);
            }
            catch (Exception e) { Stumble("UniqueCensus.PlayerDte", e); }

            try { ArmoryCopies(add); } catch (Exception e) { Stumble("UniqueCensus.Armories", e); }

            try
            {
                var pc = PlayerCul();
                ValyrianBlades.ForEachStockpile((key, sp, ids, counts) =>
                {
                    for (int i = 0; i < ids.Count && i < counts.Count; i++)
                        if (UniqueCanon.IsCensusId(ids[i]))
                            for (int k = 0; k < counts[i]; k++)
                                add(new Copy { Id = ids[i], Kind = Kind.Stock, Pri = PriPlayer, Where = "magazyn wojenny Spoils " + key, Ref = sp, En = "your war stores", Mine = true, Cul = pc });
                });
            }
            catch (Exception e) { Stumble("UniqueCensus.Stockpile", e); }

            try
            {
                TradeCarts.ForEachCartLine((src, dst, el, n) =>
                {
                    if (!match(el.Item)) return;
                    string w = "woz " + TradeCarts.RoadLabel(src, dst);
                    for (int k = 0; k < n; k++) add(new Copy { Id = el.Item.StringId, Kind = Kind.Cart, Pri = PriMarket, Fixed = true, Where = w, En = "a merchant's cart" });
                });
            }
            catch (Exception e) { Stumble("UniqueCensus.Carts", e); }

            try
            {
                ValyrianBlades.ForEachForgeWork(match, (it, town, n) =>
                {
                    for (int k = 0; k < n; k++) add(new Copy { Id = it.StringId, Kind = Kind.Forge, Pri = PriPlayer, Fixed = true, Where = "kuznia gracza " + town + " (wykonczenie)", En = "your forge", Mine = true });
                });
            }
            catch (Exception e) { Stumble("UniqueCensus.Forge", e); }
            return map;
        }

        private static void HeroCopies(Hero h, Func<ItemObject, bool> match, Action<Copy> add, HashSet<Hero> seen)
        {
            if (h == null || !seen.Add(h)) return;
            // szybkie odrzucenie bez alokacji (recenzja 616a): sloty 0-9 zestawow wprost, Sets/Pieces dopiero po trafieniu
            bool any = AnySlot(h.BattleEquipment, match) || AnySlot(h.CivilianEquipment, match);
            if (!any) { try { any = AnySlot(h.StealthEquipment, match); } catch { } }
            if (!any) return;
            bool player = ValyrianBlades.Physical(h);
            bool leader = h.Clan != null && h.Clan.Leader == h;
            foreach (var p in ValyrianBlades.Pieces(h, null, match, 11))   // 617b: sloty 0-11 (uprzaz rodu/zakonu; kon 10 - smoki i konie poza lista)
            {
                var owner = UniqueCanon.OwnerOf(p.Id);
                bool kin = UniqueCanon.IsKin(p.Id, h);
                int pri = owner == h ? (p.Battle ? PriOwner : PriOwnerCiv) : kin ? PriKin : player ? PriPlayer : leader ? PriLeader : PriHero;
                string state = h.IsDisabled ? "nieaktywny " : h.IsPrisoner ? "w niewoli " : "nosi ";
                add(new Copy { Id = p.Id, Kind = Kind.Hero, Pri = pri, Hero = h, Ref = p, Where = state + h.Name + (p.Battle ? "" : " (cywilny/ukrycie)"),
                               En = h.Name != null ? h.Name.ToString() : "a lord", Mine = player, Cul = h.Culture, Kin = kin });
            }
        }

        private static bool AnySlot(Equipment eq, Func<ItemObject, bool> match)
        {
            if (eq == null) return false;
            for (int s = 0; s <= 11; s++)   // 617b: z uprzeza
            {
                try { var el = eq[(EquipmentIndex)s]; if (!el.IsEmpty && match(el.Item)) return true; } catch { }
            }
            return false;
        }

        private static void PartyCopies(MobileParty mp, Action<Copy> add)
        {
            bool pl = mp == MobileParty.MainParty || (Clan.PlayerClan != null && mp.ActualClan == Clan.PlayerClan);
            RosterCopies(mp.ItemRoster, Kind.Bag, pl ? PriPlayer : PriBag, () => (pl ? "tabor gracza " : mp.IsCaravan ? "karawana " : mp.IsGarrison ? "tabor zalogi " : "tabor ") + mp.Name,
                         () => pl ? "your baggage" : "the baggage of " + mp.Name, pl, mp.LeaderHero, PartyCul(mp), add);
        }

        private static void SettlementCopies(ItemRoster r, Kind kind, int pri, string label, string en, bool mine, Settlement st, Action<Copy> add)
        {
            BasicCultureObject cul = null;
            try { cul = mine ? PlayerCul() : st.Culture; } catch { }
            RosterCopies(r, kind, pri, () => label + st.Name, () => en + st.Name, mine, null, cul, add);
        }

        private static bool AnyIn(ItemRoster r)
        {
            for (int i = 0; i < r.Count; i++)
            {
                var el = r.GetElementCopyAtIndex(i);
                var it = el.EquipmentElement.Item;
                if (el.Amount > 0 && it != null && UniqueCanon.IsCensusId(it.StringId)) return true;
            }
            return false;
        }

        /// <summary>Sztuki unikatow w rosterze; napis miejsca liczony tylko przy trafieniu. Tabor partii wlasciciela kanonu - pierwszenstwo wlasciciela.</summary>
        private static void RosterCopies(ItemRoster r, Kind kind, int pri, Func<string> where, Func<string> en, bool mine, Hero lead, BasicCultureObject cul, Action<Copy> add)
        {
            string w = null, e = null;
            for (int i = 0; i < r.Count; i++)
            {
                var el = r.GetElementCopyAtIndex(i);
                var it = el.EquipmentElement.Item;
                if (el.Amount <= 0 || it == null || !UniqueCanon.IsCensusId(it.StringId)) continue;
                if (w == null) { w = where(); e = en(); }
                bool own = lead != null && UniqueCanon.OwnerOf(it.StringId) == lead;
                bool kin = !own && lead != null && UniqueCanon.IsKin(it.StringId, lead);   // 617b: tabor swojego (rod / zakon)
                for (int n = 0; n < el.Amount; n++)
                    add(new Copy { Id = it.StringId, Kind = kind, Pri = own ? PriOwner : kin ? Math.Min(pri, PriKin) : pri, Roster = r, Ref = el.EquipmentElement,
                                   Where = own ? w + " (tabor wlasciciela)" : kin ? w + " (tabor swojego)" : w,
                                   En = own || kin ? lead.Name.ToString() : e, Mine = mine, Cul = cul });
            }
        }

        /// <summary>Magazyny DTE partii AI i zbrojownie zalog 171 - jeden slownik DTE (AiGear.Armories). Partia rodu gracza - pierwszenstwo rodu gracza.</summary>
        private static void ArmoryCopies(Action<Copy> add)
        {
            var dict = AiGear.Armories();
            if (dict == null) return;
            foreach (var kv in dict)
            {
                var inner = kv.Value;
                if (inner == null) continue;
                string w = null, en = null; bool garrison = false, pl = false; BasicCultureObject cul = null;
                foreach (var e in inner)
                {
                    var it = e.Key;
                    if (it == null || e.Value <= 0 || !UniqueCanon.IsCensusId(it.StringId)) continue;
                    if (w == null)
                    {
                        var mp = UniqueLaw.FindParty(kv.Key);
                        garrison = mp != null && mp.IsGarrison;
                        pl = mp != null && Clan.PlayerClan != null && mp.ActualClan == Clan.PlayerClan;
                        cul = PartyCul(mp);
                        w = mp == null ? "magazyn DTE partii (nieznanej)"
                            : garrison ? "zbrojownia zalogi " + (mp.CurrentSettlement != null ? mp.CurrentSettlement.Name.ToString() : mp.Name.ToString())
                            : "magazyn DTE " + mp.Name;
                        en = mp == null ? "a lord's armoury"
                            : garrison ? "the armoury of " + (mp.CurrentSettlement != null ? mp.CurrentSettlement.Name.ToString() : mp.Name.ToString())
                            : "the armoury of " + mp.Name;
                    }
                    for (int k = 0; k < e.Value; k++)
                        add(new Copy { Id = it.StringId, Kind = garrison ? Kind.Garrison : Kind.Armory, Pri = pl ? PriPlayer : PriArmory, Ref = inner, Where = w, En = en, Mine = pl, Cul = cul });
                }
            }
        }

        private static BasicCultureObject PlayerCul()
        {
            try { return Hero.MainHero != null ? Hero.MainHero.Culture : null; } catch { return null; }
        }

        private static BasicCultureObject PartyCul(MobileParty mp)
        {
            try
            {
                if (mp == null) return null;
                if (mp.ActualClan != null && mp.ActualClan.Culture != null) return mp.ActualClan.Culture;
                return mp.Party != null ? mp.Party.Culture : null;
            }
            catch { return null; }
        }

        // ------------------------------------------------------------ 616c naprawa
        internal static bool GuardOn { get { var s = Settings.Current; return s != null && s.UniqueCopyGuard; } }

        private static bool _guardOffLogged;
        private const int MaxChronicle = 400;   // wpisow "Kronika unikatow: kopia ..." na jedna naprawe (pierwsza na zapisie Jeffa ok. 100)
        private const int MaxIdsInLine = 60;    // wzorow w linii glownego logu

        private static string KindPl(Kind k)
        {
            switch (k)
            {
                case Kind.Hero: return "bohaterowie";
                case Kind.Bag: return "tabory";
                case Kind.Market: return "targi";
                case Kind.Stash: return "schowki gracza";
                case Kind.PlayerDte: return "magazyn DTE gracza";
                case Kind.Armory: return "magazyny DTE AI";
                case Kind.Garrison: return "zbrojownie zalog";
                case Kind.Stock: return "magazyn wojenny";
                case Kind.Cart: return "wozy";
                default: return "kuznia";
            }
        }

        /// <summary>616c (PROJEKT-616 par. 2.3, 2.4, 3/616c): dla kazdego wzoru z nadmiarem zostaje Limit(id) sztuk wedlug pierwszenstwa (Pri rosnaco;
        /// przy remisie kolejnosc spisu - OrderBy jest stabilny, wiec deterministycznie), reszta zamienia sie w miejscu na zwykly odpowiednik.
        /// Wlasciciel z kanonu przy sobie (Pri 0) bije rod gracza (10): gdy on ma swoja sztuke, u gracza jest kopia. Gdy jej nie ma (zdobyta
        /// uczciwie) - sztuka gracza zostaje. AI tak samo. Stal valyrianska poza tym (IsCensusId jej nie zawiera - pilnuje ValyrianBlades).
        /// Woz kupca i kuznia w toku (Fixed) - tylko liczone. Zamienione sztuki schodza z list mapy (Remember widzi stan po naprawie).</summary>
        private static void Fix(Dictionary<string, List<Copy>> map)
        {
            if (!GuardOn)
            {
                if (!_guardOffLogged) { _guardOffLogged = true; Log.Info("Unikaty (naprawa): wylaczona w ustawieniach (Unique Copy Guard) - tylko spis."); }
                return;
            }
            _guardOffLogged = false;
            int swapped = 0, gone = 0, mine = 0, ownDup = 0, fixedLeft = 0, failed = 0, chron = 0;
            var g617 = new Dictionary<string, int[]>();   // 617b: grupa -> [bohaterowie, reszta]
            var notes = new List<string>();
            var player = new List<string>();
            foreach (var id in map.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList())
            {
                if (UniqueCanon.IsVs(id)) continue;
                var l = map[id];
                int lim = UniqueCanon.Limit(id);
                if (l == null || l.Count <= lim) continue;
                ItemObject it = null;
                try { it = TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObject<ItemObject>(id); } catch { }
                if (it == null) continue;
                var order = l.OrderBy(c => c.Pri).ToList();
                // recenzja 617: kto zostaje (zamiast "pierwsze lim wedlug pierwszenstwa")
                //  1) kuznia gracza w toku (kod 1) - nie zajmuje miejsca: ksiega wykutych rosnie dopiero przy wydaniu, a do tego czasu kopia z kuzni
                //     wypchnelaby oryginal (lim jeszcze bez niej); sama i tak jest nie do zmiany (Fixed);
                //  2) rzecz rodu (kanon 5): kazdy bohater tego rodu zatrzymuje JEDNA swoja sztuke poza limitem - limit dotyczy swiata poza rodem;
                //  3) miejsca z kuzni (kod 2): UniqueForged617.Count najpierw dla sztuk rodu gracza (Mine) - swoi i wlasciciel bija rod gracza tylko w
                //     miejscach z kanonu (BaseLimit); niewykorzystane miejsca z kuzni (wykuta sztuka sprzedana / dana) - wedlug pierwszenstwa jak reszta.
                int baseLim = UniqueCanon.BaseLimit(id), forged = UniqueForged617.Count(id);
                bool houseId = UniqueCanon.HouseOf(id) != null;
                var keep = new HashSet<Copy>();
                foreach (var c in order) if (c.Kind == Kind.Forge) keep.Add(c);
                if (houseId)
                {
                    var kinHeroes = new HashSet<Hero>();
                    foreach (var c in order) if (c.Kind == Kind.Hero && c.Kin && c.Hero != null && !keep.Contains(c) && kinHeroes.Add(c.Hero)) keep.Add(c);
                }
                int reserved = 0;
                foreach (var c in order) { if (reserved >= forged) break; if (c.Mine && !keep.Contains(c)) { keep.Add(c); reserved++; } }
                int slots = baseLim + forged - reserved;
                foreach (var c in order) { if (slots <= 0) break; if (!keep.Contains(c)) { keep.Add(c); slots--; } }
                if (keep.Count >= l.Count) continue;
                var kept = order.FirstOrDefault(c => keep.Contains(c) && c.Kind != Kind.Forge) ?? order[0];
                int before = l.Count, fixedHere = 0;
                var perKind = new Dictionary<Kind, int>();
                foreach (var c in order)
                {
                    if (keep.Contains(c)) continue;
                    if (c.Fixed) { fixedHere++; continue; }   // zamieni nastepny spis, gdy sztuka dojedzie na polke / wyjdzie z kuzni
                    ItemObject sub = null;
                    bool ok = false;
                    try { ok = Swap(c, it, out sub); }
                    catch (Exception e) { Stumble("UniqueCensus.Fix(" + id + ")", e); ok = false; }
                    if (!ok) { failed++; continue; }
                    l.Remove(c);
                    if (sub != null) swapped++; else gone++;
                    int pk; perKind.TryGetValue(c.Kind, out pk); perKind[c.Kind] = pk + 1;
                    var grp = UniqueCanon.Group617(id);
                    if (grp != null)
                    {
                        int[] gc; if (!g617.TryGetValue(grp, out gc)) g617[grp] = gc = new int[3];
                        gc[c.Kind == Kind.Hero ? 0 : 1]++;
                        if (sub == null) gc[2]++;   // recenzja 617 (kanon 7): bez zamiennika
                    }
                    if (c.Mine)
                    {
                        mine++;
                        // recenzja 616c: zostaje tez sztuka gracza (wlasciciel nie zyje / nie ma swojej) - inny napis, nic nie poszlo do kogos innego
                        if (kept.Mine) ownDup++;
                        player.Add(it.Name + " (" + (c.En ?? "yours") + "): " + (kept.Mine ? "a duplicate - you keep the one with " + (kept.En ?? "your stores") : "the true piece stays with " + (kept.En ?? "its owner")) + " - "
                                   + (sub != null ? sub.Name + " took its place." : "nothing took its place."));
                    }
                    if (chron++ < MaxChronicle)
                        Log.Info("Kronika unikatow: kopia " + id + " u " + c.Where + " -> " + (sub != null ? sub.StringId : "nic (brak zamiennika)")
                                 + " (zostaje: " + kept.Where + ").");
                }
                fixedLeft += fixedHere;
                if (perKind.Count > 0 || fixedHere > 0)
                    notes.Add(id + " " + before + " -> " + l.Count + " (" + (before - l.Count) + ": "
                              + string.Join(", ", perKind.OrderBy(x => (int)x.Key).Select(x => KindPl(x.Key) + " " + x.Value).ToArray())
                              + (fixedHere > 0 ? (perKind.Count > 0 ? "; " : "") + "nie do zmiany " + fixedHere : "") + ")");
            }
            if (chron > MaxChronicle) Log.Info("Kronika unikatow: ... i " + (chron - MaxChronicle) + " kopii wiecej (liczby w glownym logu, linia Unikaty (naprawa).");
            if (g617.Count > 0)
                Log.Info("Unikaty 617b (naprawa, dzien " + (int)CampaignTime.Now.ToDays + "): podmiany nazw wlasnych - "
                         + string.Join(", ", g617.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + ": bohaterowie " + x.Value[0] + ", tabory/magazyny/zbrojownie/targi " + x.Value[1] + (x.Value[2] > 0 ? " (bez zamiennika " + x.Value[2] + ")" : "")).ToArray()) + ".");
            if (notes.Count == 0 && failed == 0) return;
            Log.Info("Unikaty (naprawa, dzien " + (int)CampaignTime.Now.ToDays + "): zamienionych " + swapped + ", bez zamiennika " + gone + ", u gracza " + mine
                     + (fixedLeft > 0 ? ", nie do zmiany (woz/kuznia) " + fixedLeft : "") + (failed > 0 ? ", nieudanych " + failed : "")
                     + (notes.Count > 0 ? "; " + string.Join("; ", notes.Take(MaxIdsInLine).ToArray())
                        + (notes.Count > MaxIdsInLine ? "; ... i " + (notes.Count - MaxIdsInLine) + " wzorow wiecej" : "") : "") + ".");
            if (player.Count > 0)
            {
                Log.Player(player.Count + (player.Count == 1 ? " copy" : " copies") + " of named gear " + (player.Count == 1 ? "was" : "were")
                           + " found in your hands and stores - " + (ownDup == player.Count ? "you keep one of each" : ownDup > 0 ? "you keep one of each of your own; the rest belong to their owners" : "the true pieces belong to their owners")
                           + "; ordinary gear of the same kind took their place.", true);
                foreach (var s in player.Take(5)) Log.Player(s);
                if (player.Count > 5) Log.Player("...and " + (player.Count - 5) + " more.");
            }
        }

        // ------------------------------------------------------------ 616d decyzja dla rodu gracza (magazyn DTE, tabor, drzwi DTE)

        /// <summary>616d: ile sztuk wzoru wolno miec rodowi gracza wedlug pierwszenstwa 616c (2.3, ta sama kolejnosc co Fix): Limit(id) miejsc,
        /// pierwsze bierze wlasciciel z kanonu, gdy zyje i ma swoja sztuke przy sobie (PriOwner 0 bije PriPlayer 10 - UniqueLaw.OwnerHolds: zestaw
        /// bojowy albo tabor partii, ktora prowadzi); wlasciciel nie zyje, nie ma swojej sztuki (zdobyta uczciwie), wzor bez pana albo mapa jeszcze
        /// nie zna wzoru (nadmiar zalatwi pozniej spis) - miejsce jest dla rodu gracza. why - powod po polsku do logu, whyEn - dla gracza.</summary>
        internal static int PlayerShare(ItemObject it, out string why, out string whyEn)
        {
            why = null; whyEn = null;
            string id = it != null ? it.StringId : null;
            int lim = UniqueCanon.Limit(id);
            if (lim == int.MaxValue) { why = "bez limitu"; return int.MaxValue; }
            Hero owner = null;
            try { owner = UniqueCanon.OwnerOf(id); } catch { }
            // recenzja 617 (kod 2, kanon 5): miejsca z kanonu (BaseLimit) zajmuja wlasciciel i swoi; miejsca z kuzni (UniqueForged617) sa dla rodu
            // gracza; rzecz rodu - swoi (takze wlasciciel ze swoich) poza limitem, wiec nie zajmuja miejsca
            int baseLim = UniqueCanon.BaseLimit(id), forged = UniqueForged617.Count(id);
            bool houseId = UniqueCanon.HouseOf(id) != null;
            int taken = owner != null && owner.IsAlive && !(houseId && UniqueCanon.IsKin(id, owner)) && UniqueLaw.OwnerHolds(owner, it) ? 1 : 0;
            // 617b: swoi spoza rodu gracza (czlonkowie zakonu z kanonu) ze swoja sztuka zajmuja miejsca z kanonu przed graczem
            Hero kin1 = null;
            int kin = houseId ? 0 : KinHolding(id, it, owner, baseLim - taken, out kin1);
            if (taken + kin > 0)
            {
                var who = taken > 0 ? owner : kin1;
                why = taken > 0 ? "wlasciciel " + owner.Name + " zyje i ma swoja sztuke" : "swoi (rod/zakon) maja " + kin + " szt., np. " + kin1.Name;
                if (taken > 0 && kin > 0) why += "; swoi maja " + kin;
                whyEn = taken > 0 ? owner.Name + " still has the true piece" : (kin > 1 ? kin + " of its rightful bearers, " + who.Name + " among them, hold theirs" : who.Name + " holds the true piece");
                return Math.Max(0, baseLim - taken - kin) + forged;
            }
            why = !UniqueCanon.OwnerKnown(id) ? "wzor jeszcze bez wpisu w mapie wlascicieli" : owner == null ? "bez pana"
                : !owner.IsAlive ? "wlasciciel " + owner.Name + " nie zyje" : "wlasciciel " + owner.Name + " nie ma swojej sztuki";
            whyEn = "you already have one";
            return lim;
        }

        /// <summary>617b: ilu "swoich" (UniqueCanon.IsKin) spoza rodu gracza i poza wlascicielem trzyma swoja sztuke (UniqueLaw.OwnerHolds) - najwyzej max.
        /// Rod: bohaterowie rodow o tej nazwie; zakon: zywi bohaterowie o imionach z RotUniques617.OrderMembers.</summary>
        private static int KinHolding(string id, ItemObject it, Hero owner, int max, out Hero first)
        {
            first = null;
            if (max <= 0) return 0;
            int n = 0;
            try
            {
                string house = UniqueCanon.HouseOf(id);
                IEnumerable<Hero> pool = null;
                if (house != null)
                {
                    var l = new List<Hero>();
                    foreach (var c in Clan.All) if (c != null && c != Clan.PlayerClan && UniqueCanon.ClanIs(c, house)) l.AddRange(c.Heroes);
                    pool = l;
                }
                else if (UniqueCanon.OrderOf(id) != null) pool = Hero.AllAliveHeroes;
                if (pool == null) return 0;
                foreach (var h in pool)
                {
                    if (h == null || h == owner || !h.IsAlive || ValyrianBlades.Physical(h) || !UniqueCanon.IsKin(id, h) || !UniqueLaw.OwnerHolds(h, it)) continue;
                    if (first == null) first = h;
                    if (++n >= max) break;
                }
            }
            catch { }
            return n;
        }

        /// <summary>616d: decyzja dla n sztuk wzoru u rodu gracza w jednym miejscu: ile zostaje (reszta - nadmiar do zamiany). others = sztuki rodu
        /// gracza w innych miejscach (PlayerSideCount). Powod nadmiaru: wlasciciel ma oryginal (PlayerShare = 0) albo rod gracza ma juz sztuke.</summary>
        internal static int PlayerKeep(ItemObject it, int n, int others, out string why, out string whyEn)
        {
            int share = PlayerShare(it, out why, out whyEn);
            if (share == int.MaxValue) return n;
            int keep = Math.Max(0, Math.Min(n, share - others));
            if (keep < n && share > 0)
            {
                why = "rod gracza ma juz " + (others + keep) + " szt. (" + why + ")";
                whyEn = "you already have one";
            }
            return keep;
        }

        /// <summary>616d: sztuki wzoru u rodu gracza poza danym miejscem (except - roster pomijany; skipDte - magazyn DTE gracza pomijany): tabory
        /// partii rodu (z taborem gracza), zestawy zywych bohaterow rodu (sloty 0-9, kazdy zestaw osobno - regula Physical), magazyn DTE gracza,
        /// schowki gracza w osadach, magazyny DTE i zbrojownie partii rodu, magazyn wojenny Spoils, kuznia w toku. Te same miejsca co spis (Mine).</summary>
        internal static int PlayerSideCount(ItemObject it, ItemRoster except, bool skipDte, ItemRoster dte)
        {
            if (it == null) return 0;
            int n = 0;
            var pc = Clan.PlayerClan;
            try
            {
                foreach (var mp in MobileParty.All)
                {
                    if (mp == null || mp.ItemRoster == null || ReferenceEquals(mp.ItemRoster, except)) continue;
                    if (mp != MobileParty.MainParty && (pc == null || mp.ActualClan != pc)) continue;
                    n += mp.ItemRoster.GetItemNumber(it);
                }
            }
            catch { }
            try
            {
                if (pc != null)
                    foreach (var h in pc.Heroes)
                    {
                        if (h == null || !h.IsAlive) continue;
                        foreach (var eq in ValyrianBlades.Sets(h))
                        {
                            if (eq == null) continue;
                            for (int s = 0; s <= 11; s++) { try { if (eq[(EquipmentIndex)s].Item == it) n++; } catch { } }   // 617b: z uprzeza
                        }
                    }
            }
            catch { }
            try { if (!skipDte && dte != null && !ReferenceEquals(dte, except)) n += dte.GetItemNumber(it); } catch { }
            try
            {
                foreach (var st in Settlement.All)
                    if (st != null && st.Stash != null && !ReferenceEquals(st.Stash, except)) n += st.Stash.GetItemNumber(it);
            }
            catch { }
            try
            {
                var dict = AiGear.Armories();
                if (dict != null && pc != null)
                    foreach (var kv in dict)
                    {
                        int c;
                        if (kv.Value == null || !kv.Value.TryGetValue(it, out c) || c <= 0) continue;
                        var mp = UniqueLaw.FindParty(kv.Key);
                        if (mp != null && mp.ActualClan == pc) n += c;
                    }
            }
            catch { }
            try
            {
                string id = it.StringId;
                ValyrianBlades.ForEachStockpile((key, sp, ids, counts) =>
                {
                    for (int i = 0; i < ids.Count && i < counts.Count; i++) if (ids[i] == id) n += counts[i];
                });
            }
            catch { }
            try { ValyrianBlades.ForEachForgeWork(x => x == it, (x, town, k) => n += k); } catch { }
            return n;
        }

        /// <summary>616c: jedna sztuka c -> zamiennik w tym samym miejscu (2.4). false = sztuki juz tam nie ma (nic nie zmienione).
        /// Bohater: wszystkie sloty tej sztuki (u bohatera spoza rodu gracza bojowy+cywilny to jedna sztuka); roster: -1 / +1; slownik DTE
        /// i zalog: [it]--, [sub]++ (klucz usuwany przy 0); Spoils: StockSwap. Brak zamiennika = sztuka znika.</summary>
        private static bool Swap(Copy c, ItemObject it, out ItemObject sub)
        {
            sub = null;
            switch (c.Kind)
            {
                case Kind.Hero:
                    {
                        var p = c.Ref as ValyrianBlades.Piece;
                        if (p == null || c.Hero == null || p.Slots.Count == 0) return false;
                        foreach (var sl in p.Slots)
                        {
                            var cur = sl.Key[(EquipmentIndex)sl.Value];
                            if (cur.IsEmpty || cur.Item != it) return false;
                        }
                        sub = UniqueLaw.StandInFor(it, c.Cul ?? c.Hero.Culture, c.Hero);
                        var el = sub != null ? new EquipmentElement(sub) : EquipmentElement.Invalid;
                        foreach (var sl in p.Slots) sl.Key[(EquipmentIndex)sl.Value] = el;
                        return true;
                    }
                case Kind.Bag:
                case Kind.Market:
                case Kind.Stash:
                case Kind.PlayerDte:
                    {
                        if (c.Roster == null || !(c.Ref is EquipmentElement)) return false;
                        var el = (EquipmentElement)c.Ref;
                        int idx = c.Roster.FindIndexOfElement(el);
                        if (idx < 0 || c.Roster.GetElementNumber(idx) <= 0) return false;
                        sub = UniqueLaw.StandInFor(it, c.Cul, null);
                        c.Roster.AddToCounts(el, -1);
                        if (sub != null) c.Roster.AddToCounts(new EquipmentElement(sub), 1);
                        return true;
                    }
                case Kind.Armory:
                case Kind.Garrison:
                    {
                        var d = c.Ref as Dictionary<ItemObject, int>;
                        int n;
                        if (d == null || !d.TryGetValue(it, out n) || n <= 0) return false;
                        sub = UniqueLaw.StandInFor(it, c.Cul, null);
                        if (n <= 1) d.Remove(it); else d[it] = n - 1;
                        if (sub != null) { int r; d.TryGetValue(sub, out r); d[sub] = r + 1; }
                        return true;
                    }
                case Kind.Stock:
                    {
                        if (c.Ref == null) return false;
                        sub = UniqueLaw.StandInFor(it, c.Cul, null);
                        // recenzja 616c: StockSwap mowi, czy pozycja jeszcze byla (sprzedaz Spoils mogla ja zabrac) - inaczej "nieudanych"
                        if (!ValyrianBlades.StockSwap(c.Ref, c.Id, sub)) { sub = null; return false; }
                        return true;
                    }
                default:
                    return false;   // woz, kuznia - nie do zmiany
            }
        }

        // ------------------------------------------------------------ log
        private static void Report(Dictionary<string, List<Copy>> map, bool load, double ms, int newOwners, int lords, int none)
        {
            var inv = CultureInfo.InvariantCulture;
            int pieces = 0, surplus = 0, surplusIds = 0, owners = 0, ownersHave = 0;
            int heroes = 0, bags = 0, markets = 0, stashes = 0, dte = 0, armories = 0, garrisons = 0, stock = 0, carts = 0, forge = 0;
            var over = new List<KeyValuePair<string, int>>();
            foreach (var kv in map)
            {
                int n = kv.Value.Count;
                pieces += n;
                foreach (var c in kv.Value)
                {
                    switch (c.Kind)
                    {
                        case Kind.Hero: heroes++; break;
                        case Kind.Bag: bags++; break;
                        case Kind.Market: markets++; break;
                        case Kind.Stash: stashes++; break;
                        case Kind.PlayerDte: dte++; break;
                        case Kind.Armory: armories++; break;
                        case Kind.Garrison: garrisons++; break;
                        case Kind.Stock: stock++; break;
                        case Kind.Cart: carts++; break;
                        case Kind.Forge: forge++; break;
                    }
                }
                if (UniqueCanon.OwnerOf(kv.Key) != null) { owners++; if (kv.Value.Any(c => c.Pri == PriOwner)) ownersHave++; else if (kv.Value.Any(c => c.Pri == PriOwnerCiv)) ownersHave++; }
                int lim = UniqueCanon.Limit(kv.Key);
                if (n > lim) { surplus += n - lim; surplusIds++; over.Add(new KeyValuePair<string, int>(kv.Key, n)); }
            }
            over.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
            string vs = !ValyrianBlades.HasRegistry ? "brak rejestru"
                : ValyrianBlades.LastCensusTotal + "/" + ValyrianBlades.RegistryTotal + (ValyrianBlades.LastCensusTotal == ValyrianBlades.RegistryTotal ? " OK" : " ROZJAZD");
            var sb = new StringBuilder("Unikaty (spis, dzien ").Append((int)CampaignTime.Now.ToDays).Append(load ? ", po wczytaniu" : "").Append("): ")
                .Append(map.Count).Append(" wzorow w swiecie (z ").Append(UniqueCanon.Ids.Count()).Append(" na liscie), ").Append(pieces).Append(" sztuk, nadmiar ")
                .Append(surplus).Append(" w ").Append(surplusIds).Append(" wzorach");
            if (over.Count > 0) sb.Append("; najwiecej: ").Append(string.Join(", ", over.Take(10).Select(x => x.Key + " x" + x.Value).ToArray()));
            sb.Append("; miejsca: bohaterowie ").Append(heroes).Append(", tabory ").Append(bags).Append(", targi ").Append(markets).Append(", schowki gracza ").Append(stashes)
              .Append(", magazyn DTE gracza ").Append(dte).Append(", magazyny DTE AI ").Append(armories).Append(", zbrojownie zalog ").Append(garrisons)
              .Append(", magazyn wojenny ").Append(stock).Append(", wozy ").Append(carts).Append(", kuznia ").Append(forge)
              .Append("; wlasciciele: ").Append(ownersHave).Append(" z ").Append(owners).Append(" ma swoja sztuke");
            if (newOwners > 0) sb.Append(" (mapa wlascicieli: dopisano ").Append(newOwners).Append(" wzorow - z panem ").Append(lords).Append(", bez pana ").Append(none).Append(')');
            if ((newOwners > 0 || load) && UniqueCanon.PendingNamed > 0) sb.Append(" (czeka na postac z tabeli imion: ").Append(UniqueCanon.PendingNamed).Append(" wzorow)");
            sb.Append("; VS: ").Append(vs).Append("; czas ").Append(ms.ToString("0.0", inv)).Append(" ms.");
            Log.Info(sb.ToString());

            // szczegoly do unikaty.log: po wczytaniu kazdy wzor z nadmiarem, na dobe - tylko zmieniony
            var now = new HashSet<string>();
            foreach (var o in over)
            {
                now.Add(o.Key);
                string d = Detail(o.Key, map[o.Key]);
                string was;
                if (!load && _lastDetail.TryGetValue(o.Key, out was) && was == d) continue;
                _lastDetail[o.Key] = d;
                Log.Info(d);
            }
            foreach (var k in _lastDetail.Keys.Where(k => !now.Contains(k)).ToList())
            {
                _lastDetail.Remove(k);
                Log.Info("Unikaty (spis) - " + k + ": nadmiaru juz nie ma (jest " + (map.ContainsKey(k) ? map[k].Count : 0) + ").");
            }
        }

        private static string Detail(string id, List<Copy> l)
        {
            var owner = UniqueCanon.OwnerOf(id);
            string pan = owner == null ? "bez pana" : "pan: " + owner.Name + (!owner.IsAlive ? ", nie zyje" : l.Any(c => c.Pri == PriOwner || c.Pri == PriOwnerCiv) ? ", ma" : ", nie ma");
            var groups = l.OrderBy(c => c.Pri).GroupBy(c => c.Where).Select(g => g.Key + (g.Count() > 1 ? " x" + g.Count() : "") + (g.First().Fixed ? " (nie do zmiany)" : "")).ToList();
            const int max = 40;
            return "Unikaty (spis) - " + id + " x" + l.Count + " (" + pan + "): " + string.Join("; ", groups.Take(max).ToArray())
                   + (groups.Count > max ? "; ... i " + (groups.Count - max) + " miejsc wiecej" : "") + ".";
        }
    }
}
