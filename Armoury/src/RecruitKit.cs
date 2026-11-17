using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// KOMPLET REKRUTA (wpis 92; Jeff 05.10: "tak" - przy werbunku AI zbrojownia dostaje tylko to, co notabl naprawde kupil,
    /// plus wlasny dobytek rekruta tieru 1). Dotad DTE (OnTroopRecruited) wkladal do zbrojowni CALY komplet wzorca z niczego,
    /// a to, co notabl kupil na targu przy awansie ochotnika (VolunteerKit), przepadalo.
    ///  - Awans X -> Y w puli notabla: komplet Y = komplet X (albo dobytek X, ktory Y tez nosi) + kupione na targu.
    ///  - Ochotnik znika z puli bez werbunku: jego kupione rzeczy notabl sprzedaje na targu (cena skupu, nie wiecej niz kasa).
    ///  - Werbunek AI tieru 2+: do zbrojowni ida zapisane komplety; tier 1 - wlasny dobytek (komplet DTE jak dotad).
    ///  - Ochotnicy z poczatku kampanii (dorobek stuleci, ColdStart) maja komplet wzorca.
    /// 171 (docs/paczki/171-zbrojenie-zalog.md; Jeff 08.10 "tak potwierdzam" (2): rekrut bez kompletu przychodzi z tym, co ma):
    ///  - Kit.Own = dobytek czlowieka (z domu) osobno od Items (kupione przez notabla): dobytek idzie z nim, notabl sprzedaje tylko kupione (Z5).
    ///  - Bez zapisu: wolny czlowiek przynosi dobytek - rzeczy przodka tieru 1 jego linii, ktore jego oddzial tez nosi (regula wpisu 92, Z3);
    ///    najemnik z karczmy dodatkowo konia i rzad z wzorca (160; od E4/10 typ konny stoi w karczmie tylko z konnych weteranow - mniej koni z wzorca, ale kon
    ///    zwolnionego zostaje w zbrojowni starego pana: dalej kon z wzorca przy najmie, do kroku sprzetu po etapie 4 - recenzja E4/10 R2-4);
    ///    jeniec - nic (Z4); echo ROT - nic (ten sam czlowiek, Z1).
    ///  - HouseLevies (OnSwap): komplet X przechodzi na Y; swiezy ochotnik tieru 2+ (OnFresh): zapis z kupionymi czesciami kluczowymi;
    ///    autowerbunek zalogi (OnGarrisonTook): komplet do zbrojowni zalogi zamiast sieroty.
    /// Gracz: bez zmian (DTE), zdejmujemy tylko zapisy. E8/T (263, PLAN 1.12): przy PlayerRecruitNoFreeKit gracz ta sama sciezka co AI - PlayerRecruit.cs
    /// (okno werbunku i najmu gracza) bierze rzeczy z PlayerVolunteer / PlayerMerc ponizej, komplet DTE dla tieru 2+ zablokowany.
    /// GearFit (noc 15/16.10, klucz GearFitKits): kazde przekazanie rzeczy do zbrojowni (AI 5-8, gracz, zaloga) idzie przez FitHandover - sztuka, ktorej
    /// czlowiek nie uzyje (umiejetnosc, siodlo, kultura), nie wchodzi do zbrojowni: kupiona - notabl ja sprzedaje, dobytek - czlowiek sprzedaje (sakiewka ludzi);
    /// w zamian rzecz z domu tego samego rodzaju. Zapisy kompletow z dawnych zakupow i zamian HouseLevies przechodza filtr przy werbunku (naprawa wsteczna).
    /// </summary>
    internal static class RecruitKit
    {
        internal static bool On { get { var s = Settings.Current; return s != null && s.KitFromNotable && s.VolunteerKitEnabled; } }
        internal static bool FreshOn { get { return On && Settings.Current.FreshVolunteerKit; } }
        // A10 / PLAN 1.5: dobytek wedlug rodzaju sprzetu (klucz RecruitOwnByKind; off = po id, stan 449d453)
        internal static bool ByKind { get { var s = Settings.Current; return s != null && s.RecruitOwnByKind; } }

        private class Kit
        {
            internal CharacterObject Troop; internal bool Template;
            internal List<EquipmentElement> Items = new List<EquipmentElement>();   // kupione (notabl) - na targ przy odejsciu
            internal List<EquipmentElement> Own = new List<EquipmentElement>();     // 171: dobytek - idzie z czlowiekiem
        }
        private static readonly Dictionary<Hero, List<Kit>> _kits = new Dictionary<Hero, List<Kit>>();
        private static int _dayKits, _dayLegacy, _dayTier1, _daySold, _dayStamp = -1;
        // 171: liczniki doby (linie 1-3)
        private static int _dOwnNotable, _dOwnMerc, _dOwnNoSource, _dPrisoner, _dEcho, _dRecPcs, _dOwnPcs, _dMercHorsePcs, _dMountedNoHorse;
        private static int _dFreshBought, _dFreshOwn, _dFreshPcs, _dSwap, _dSwapNoKit;
        private static int _dGarMen, _dGarRec, _dGarOwn, _dGarT1, _dGarPcs, _dGarT1Pcs, _dGarPlayer, _stumbles, _errDay = -1;
        // recenzja 171: pan zalogi placi notablowi za kupione rzeczy (A5); rzeczy na targ bez zaplaty (kasa pusta); brak Y wobec X przy echu ROT
        private static int _dGarPaid, _dGarPaidGold, _dGarUnpaid, _daySoldFree, _dEchoKnown;
        private static int _dGarPaidPurse, _dGarPaidLord;   // poprawki sklad7: z tego z sakiewki zalogi / od pana
        private static long _dEchoGap;
        // A10: dobytek wedlug rodzaju - wyliczenia (wszystkie / bez zakupu notabla), sztuki: ten sam przedmiot, ten sam rodzaj; sloty pokryte zakupem; wartosc
        private static int _dKindCalls, _dKindNoBuy, _dKindNoBuyPcs, _dKindSame, _dKindKind, _dKindCovered;
        private static long _dKindValue;
        private static readonly HashSet<Settlement> _dGarTowns = new HashSet<Settlement>();
        private static readonly HashSet<string> _errWhere = new HashSet<string>();
        private static readonly int[] _tRec = new int[7], _tOwn = new int[7], _tPrisoner = new int[7], _tEcho = new int[7];
        // 171: mapa rodzicow (cel awansu -> oddzialy, z ktorych sie awansuje) i przodek tieru 1 - raz na sesje
        private static Dictionary<CharacterObject, List<CharacterObject>> _parents;
        private static readonly Dictionary<CharacterObject, CharacterObject> _root = new Dictionary<CharacterObject, CharacterObject>();
        internal static int SeedConverted;   // B5: zapisy sprzed startu zamienione na dorobek (linia ColdStart)
        // 161: zapis z SyncData czeka na rozwiazanie do startu sesji - w SyncData bohaterowie gry nie sa jeszcze
        // do znalezienia (MBObjectManager.GetObject<Hero> = null), wiec dotad KAZDE wczytanie gubilo wszystkie komplety
        private static string _pending;

        internal static void Reset()
        {
            _kits.Clear(); _pending = null; _dayKits = _dayLegacy = _dayTier1 = _daySold = 0; _dayStamp = -1;
            ClearDay171(); _stumbles = 0; _errDay = -1; _errWhere.Clear();
            _parents = null; _root.Clear(); SeedConverted = 0; _gap.Clear(); _paidItems.Clear();
            PlayerRecruit.Reset();   // E8/T (263): okno i liczniki rekruta gracza - ta sama chwila
        }

        private static void ClearDay171()
        {
            _dOwnNotable = _dOwnMerc = _dOwnNoSource = _dPrisoner = _dEcho = _dRecPcs = _dOwnPcs = _dMercHorsePcs = _dMountedNoHorse = 0;
            _dFreshBought = _dFreshOwn = _dFreshPcs = _dSwap = _dSwapNoKit = 0;
            _dGarMen = _dGarRec = _dGarOwn = _dGarT1 = _dGarPcs = _dGarT1Pcs = _dGarPlayer = 0;
            _dGarPaid = _dGarPaidGold = _dGarUnpaid = _daySoldFree = _dEchoKnown = 0; _dEchoGap = 0; _dGarPaidPurse = _dGarPaidLord = 0;
            _dKindCalls = _dKindNoBuy = _dKindNoBuyPcs = _dKindSame = _dKindKind = _dKindCovered = 0; _dKindValue = 0;
            _dGarTowns.Clear();
            Array.Clear(_tRec, 0, 7); Array.Clear(_tOwn, 0, 7); Array.Clear(_tPrisoner, 0, 7); Array.Clear(_tEcho, 0, 7);
        }

        /// <summary>Wyjatek przy jednym czlowieku/notablu: liczony w linii "Pule ochotnikow (171)", Log.Error najwyzej raz na dobe z miejsca.</summary>
        internal static void Stumble(string where, Exception e)
        {
            _stumbles++;
            try
            {
                int d = (int)CampaignTime.Now.ToDays;
                if (d != _errDay) { _errDay = d; _errWhere.Clear(); }
                if (_errWhere.Add(where)) Log.Error("RecruitKit." + where, e);
            }
            catch { }
        }

        private static int TierIdx(CharacterObject c) { int t = c != null ? c.Tier : 0; return Math.Max(0, Math.Min(6, t)); }

        private static List<EquipmentElement> TemplateItems(CharacterObject c)
        {
            var l = new List<EquipmentElement>();
            Equipment eq = null; try { eq = c != null ? c.FirstBattleEquipment : null; } catch { }
            if (eq == null) return l;
            BasicCultureObject cul = null; try { cul = c.Culture; } catch { }
            // 616b: unikat z wzorca (zbroja Lyanny u Mormontow, Jaime'a u najemnikow) -> zamiennik kultury; szablony czysci UniqueTemplates616, tu zapas
            for (int i = 0; i < (int)EquipmentIndex.NumEquipmentSetSlots; i++) { var it = UniqueLaw.KitItem(eq[i].Item, cul); if (it != null && SupplyDemand.Equipmentish(it)) l.Add(new EquipmentElement(it)); }
            return l;
        }

        private static Kit Pop(Hero n, CharacterObject c)
        {
            List<Kit> l; if (n == null || c == null || !_kits.TryGetValue(n, out l)) return null;
            for (int i = 0; i < l.Count; i++) if (l[i].Troop == c) { var k = l[i]; l.RemoveAt(i); if (l.Count == 0) _kits.Remove(n); return k; }
            return null;
        }

        private static void Push(Hero n, Kit k) { List<Kit> l; if (!_kits.TryGetValue(n, out l)) _kits[n] = l = new List<Kit>(); l.Add(k); }

        /// <summary>Rzeczy czlowieka: wzorzec (dorobek stuleci) + dobytek + kupione.</summary>
        private static List<EquipmentElement> Materialize(Kit k)
        {
            var l = new List<EquipmentElement>(); if (k == null) return l;
            if (k.Template) l.AddRange(TemplateItems(k.Troop));
            l.AddRange(k.Own);
            l.AddRange(k.Items);
            return l;
        }

        /// <summary>GearFit: rzeczy CZLOWIEKA z zapisu (wzorzec dorobku stuleci + dobytek) - bez kupionych przez notabla (te osobno, notabl je sprzedaje).</summary>
        private static List<EquipmentElement> OwnRecord(Kit k)
        {
            var l = new List<EquipmentElement>(); if (k == null) return l;
            if (k.Template) l.AddRange(TemplateItems(k.Troop));
            l.AddRange(k.Own);
            return l;
        }

        // ------------------------------------------------------------ 171 B1: dobytek wolnego czlowieka
        private static void BuildParents()
        {
            if (_parents != null) return;
            _parents = new Dictionary<CharacterObject, List<CharacterObject>>();
            try
            {
                foreach (var c in MBObjectManager.Instance.GetObjectTypeList<CharacterObject>())
                {
                    if (c == null || c.IsHero || c.UpgradeTargets == null) continue;
                    foreach (var t in c.UpgradeTargets)
                    {
                        if (t == null) continue;
                        List<CharacterObject> l;
                        if (!_parents.TryGetValue(t, out l)) _parents[t] = l = new List<CharacterObject>();
                        if (!l.Contains(c)) l.Add(c);
                    }
                }
            }
            catch (Exception e) { Stumble("BuildParents", e); }
        }

        /// <summary>Przodek tieru 1 linii awansu (najpierw tej samej kultury), najwyzej 6 krokow w gore; null - brak.</summary>
        private static CharacterObject Tier1Root(CharacterObject y)
        {
            if (y == null) return null;
            CharacterObject r;
            if (_root.TryGetValue(y, out r)) return r;
            BuildParents();
            r = null;
            if (y.Tier <= 1) r = y;
            else
            {
                var frontier = new List<CharacterObject> { y };
                var seen = new HashSet<CharacterObject> { y };
                for (int step = 0; step < 6 && r == null && frontier.Count > 0; step++)
                {
                    var same = new List<CharacterObject>(); var other = new List<CharacterObject>();
                    foreach (var c in frontier)
                    {
                        List<CharacterObject> ps;
                        if (!_parents.TryGetValue(c, out ps)) continue;
                        foreach (var p in ps) if (p != null && seen.Add(p)) { if (p.Culture == y.Culture) same.Add(p); else other.Add(p); }
                    }
                    foreach (var p in same) if (p.Tier <= 1) { r = p; break; }
                    if (r == null) foreach (var p in other) if (p.Tier <= 1) { r = p; break; }
                    frontier = same; frontier.AddRange(other);
                }
            }
            _root[y] = r;
            return r;
        }

        /// <summary>Rzeczy oddzialu root, ktore oddzial y tez nosi (bez koni i rzedow).</summary>
        private static List<EquipmentElement> Shared(CharacterObject root, CharacterObject y)
        {
            var l = new List<EquipmentElement>();
            if (root == null || y == null || root == y) return l;
            var have = new HashSet<ItemObject>(); foreach (var e in TemplateItems(root)) have.Add(e.Item);
            foreach (var e in TemplateItems(y)) if (have.Contains(e.Item) && !MenPurse.HorseKind(e.Item)) l.Add(e);
            return l;
        }

        /// <summary>Dobytek wolnego czlowieka (Z3, regula wpisu 92): rzeczy przodka tieru 1 jego linii, ktore oddzial y tez nosi
        /// (A10: przy RecruitOwnByKind - tego samego rodzaju, OwnByKind).</summary>
        private static List<EquipmentElement> OwnOf(CharacterObject y)
        {
            if (y == null) return new List<EquipmentElement>();
            var root = RootOf(y);
            return ByKind ? OwnByKind(root, y, null) : Shared(root, y);
        }

        private static CharacterObject RootOf(CharacterObject y) { return y == null ? null : (Tier1Root(y) ?? (y.Culture != null ? y.Culture.BasicTroop : null)); }

        /// <summary>
        /// A10 / PLAN 1.5 (projekt 175 rozdz. 1.9 "171": dobytek po RODZAJU zamiast po id): rodzaj sprzetu jak w zamianie 175 (CrashScribe Army175Gear.WKey) -
        /// bron i tarcza: typ + klasa broni glownej; pancerz, amunicja: typ. Zamiana 175 daje przodkowi t1 i oddzialowi rozne zamienniki tego samego rodzaju,
        /// wiec czesc wspolna po id spadla 366 -> 239 sztuk wzorcow (wartosc -58%; w biegu 120 dob 0.007 sztuki na czlowieka "z tym co ma").
        /// </summary>
        private static int KindOf(ItemObject it)
        {
            var t = it.ItemType;
            bool weapon = t == ItemObject.ItemTypeEnum.OneHandedWeapon || t == ItemObject.ItemTypeEnum.TwoHandedWeapon || t == ItemObject.ItemTypeEnum.Polearm
                || t == ItemObject.ItemTypeEnum.Bow || t == ItemObject.ItemTypeEnum.Crossbow || t == ItemObject.ItemTypeEnum.Sling || t == ItemObject.ItemTypeEnum.Thrown
                || t == ItemObject.ItemTypeEnum.Pistol || t == ItemObject.ItemTypeEnum.Musket || t == ItemObject.ItemTypeEnum.Shield;
            if (!weapon) return (int)t * 1000;
            int wc = 0;
            try { wc = it.PrimaryWeapon != null ? (int)it.PrimaryWeapon.WeaponClass : 0; } catch { wc = 0; }
            return (int)t * 1000 + 1 + wc;
        }

        /// <summary>
        /// A10: dobytek po rodzaju. Kazdy slot wzorca y (bez koni i rzedow) dostaje najwyzej jedna rzecz: kupiona przez notabla (bought - slot pokryty, bez
        /// dobytku; zakupy VolunteerKit bez zmian) albo rzecz przodka t1 z domu - najpierw ten sam przedmiot (jak regula po id), potem ten sam rodzaj
        /// (KindOf). Rzecz z domu to przedmiot PRZODKA (czlowiek przynosi swoja kurte, nie kurte oddzialu); kazda rzecz przodka najwyzej raz.
        /// </summary>
        private static List<EquipmentElement> OwnByKind(CharacterObject root, CharacterObject y, List<EquipmentElement> bought)
        {
            var l = new List<EquipmentElement>();
            if (root == null || y == null || root == y) return l;
            Day();   // liczniki A10 do tej doby (awanse w puli przychodza przed pierwszym werbunkiem doby)
            var pool = new List<EquipmentElement>();
            var rootItems = new HashSet<ItemObject>();
            foreach (var e in TemplateItems(root)) if (!MenPurse.HorseKind(e.Item)) { pool.Add(e); rootItems.Add(e.Item); }
            var need = new List<ItemObject>();
            foreach (var e in TemplateItems(y)) if (!MenPurse.HorseKind(e.Item)) need.Add(e.Item);
            int covered = 0;
            if (bought != null)
                foreach (var b in bought)
                {
                    if (b.Item == null) continue;
                    int at = need.IndexOf(b.Item);
                    // zakup tego samego typu pokrywa slot; najpierw slot, ktorego przodek nie ma (regula po id i tak go nie dawala)
                    if (at < 0) for (int i = 0; i < need.Count; i++) if (need[i].ItemType == b.Item.ItemType && !rootItems.Contains(need[i])) { at = i; break; }
                    if (at < 0) for (int i = 0; i < need.Count; i++) if (need[i].ItemType == b.Item.ItemType) { at = i; break; }
                    if (at >= 0) { need.RemoveAt(at); covered++; }
                }
            int same = 0, kind = 0;
            var rest = new List<ItemObject>();
            foreach (var it in need)
            {
                int at = -1;
                for (int i = 0; i < pool.Count; i++) if (pool[i].Item == it) { at = i; break; }
                if (at >= 0) { l.Add(pool[at]); pool.RemoveAt(at); same++; } else rest.Add(it);
            }
            foreach (var it in rest)
            {
                int k = KindOf(it), at = -1;
                for (int i = 0; i < pool.Count; i++) if (KindOf(pool[i].Item) == k) { at = i; break; }
                if (at >= 0) { l.Add(pool[at]); pool.RemoveAt(at); kind++; }
            }
            _dKindCalls++; _dKindSame += same; _dKindKind += kind; _dKindCovered += covered;
            if (bought == null) { _dKindNoBuy++; _dKindNoBuyPcs += l.Count; }
            foreach (var e in l) if (e.Item != null) _dKindValue += Math.Max(0, e.Item.Value);
            return l;
        }

        // ------------------------------------------------------------ pule ochotnikow
        /// <summary>Awans w puli: komplet przechodzi na nowy szczebel i rosnie o kupione sztuki.</summary>
        internal static void OnUpgrade(Hero n, CharacterObject x, CharacterObject y, List<EquipmentElement> bought)
        {
            if (!On || n == null || x == null || y == null) return;
            var old = Pop(n, x);
            var k = new Kit { Troop = y };
            if (old != null)
            {
                // wzorzec ColdStart X staje sie dobytkiem: to rzeczy tego czlowieka, nie wzorzec Y
                k.Own.AddRange(old.Own);
                if (old.Template) k.Own.AddRange(TemplateItems(old.Troop));
                k.Items.AddRange(old.Items);
            }
            else
            {
                // 171 B4: dobytek tieru 1 linii X, ktory Y tez nosi (dla X tieru 1 - jak dotad, tylko jako dobytek)
                var root = x.Tier <= 1 ? x : (Tier1Root(x) ?? (x.Culture != null ? x.Culture.BasicTroop : null));
                // A10: po rodzaju - sloty, ktorych notabl nie kupil (dodatki bez towaru), rzecz przodka z domu
                k.Own.AddRange(ByKind ? OwnByKind(root, y, bought) : Shared(root, y));
            }
            if (bought != null) k.Items.AddRange(bought);
            Push(n, k);
        }

        /// <summary>Ochotnik zniknal z puli bez werbunku: notabl sprzedaje jego kupione rzeczy na targu (dobytek odchodzi z nim).</summary>
        internal static void OnVanished(Hero n, CharacterObject x, Settlement market)
        {
            if (!On) return;
            SellOff(n, Pop(n, x), market);
        }

        /// <summary>171 A2: HouseLevies zamienia szlacheckiego X na czlowieka rodu Y - ten sam czlowiek, te same rzeczy.</summary>
        internal static void OnSwap(Hero n, CharacterObject x, CharacterObject y)
        {
            var s = Settings.Current;
            if (!On || s == null || !s.HouseLeviesKeepKit || n == null || x == null || y == null) return;
            Day();
            var k = Pop(n, x);
            if (k == null) { _dSwapNoKit++; return; }
            var nk = new Kit { Troop = y, Template = false };
            nk.Own.AddRange(k.Own);
            if (k.Template) nk.Own.AddRange(TemplateItems(k.Troop));   // wzorzec ColdStart X staje sie dobytkiem
            nk.Items = k.Items;
            Push(n, nk);
            _dSwap++;
        }

        /// <summary>171 A3: swiezy ochotnik tieru 2+ - zapis kupionych czesci kluczowych (bought) albo sam dobytek (null - notabl nie kupil).</summary>
        internal static void OnFresh(Hero n, CharacterObject y, List<EquipmentElement> bought)
        {
            if (!FreshOn || n == null || y == null) return;
            Day();
            var k = new Kit { Troop = y };
            k.Own.AddRange(ByKind ? OwnByKind(RootOf(y), y, bought) : OwnOf(y));   // A10: sloty kupione przez notabla bez dobytku
            if (bought != null) k.Items.AddRange(bought);
            Push(n, k);
            if (bought != null) { _dFreshBought++; _dFreshPcs += bought.Count; } else _dFreshOwn++;
        }

        /// <summary>171 A5: autowerbunek zalogi wzial X z puli notabla - jego rzeczy do zbrojowni zalogi (zaloga poza systemem - GarrisonArmory.InSystem - notabl sprzedaje je jak dotad).</summary>
        internal static void OnGarrisonTook(Hero n, CharacterObject x, MobileParty garrison, Settlement place)
        {
            if (!On || n == null || x == null) return;
            Day();
            var s = Settings.Current;
            var owner = place != null ? place.OwnerClan : null;
            if (garrison == null || !GarrisonArmory.InSystem(place))   // sklad7: zaloga gracza w systemie, gdy ma sakiewke (K1) albo GarrisonBuysGearPlayer
            {
                OnVanished(n, x, MarketOfNotable(n));   // jak dotad, tylko od razu (bez czekania na Reconcile)
                if (garrison != null) _dGarPlayer++;
                return;
            }
            List<EquipmentElement> items;
            var market = MarketOfNotable(n);   // GearFit: targ notabla - tu idzie to, czego zolnierz zalogi nie uzyje
            if (x.Tier <= 1)
            {
                // dobytek tieru 1 (regula wpisu 92, jak przy werbunku do partii); GearFit: ta sama regula co komplet DTE tieru 1 (sztuka wzorca w miejsce nieuzywalnej)
                items = TemplateItems(x);
                if (GearFit.On) { try { GearFit.FitHomeKit(x, items); } catch (Exception e) { Stumble("FitHomeKit", e); } }
                _dGarT1++; _dGarT1Pcs += items.Count;
            }
            else
            {
                var k = Pop(n, x);
                if (k != null)
                {
                    _dGarRec++;
                    // recenzja 171: rzeczy, ktore notabl KUPIL, nie przechodza do zalogi za darmo - zaloga placi za nie notablowi cene skupu jego targu
                    // (tyle, ile notabl dostawal dotad, gdy sprzedawal je przy odejsciu ochotnika); czego nie oplaci - notabl sprzedaje na targu jak dotad.
                    // Poprawki sklad7: ta sama regula co AiGear.TryBuyCore - najpierw sakiewka zalogi (GarrisonPurseEnabled), potem kiesa pana, ale
                    // Twoja kiesa tylko przy GarrisonBuysGearPlayer (dotad placil zawsze pan, takze Ty - bez wylacznika i bez komunikatu)
                    var lordHero = owner != null ? owner.Leader : null;
                    bool lordPays = !(lordHero != null && lordHero == Hero.MainHero && (s == null || !s.GarrisonBuysGearPlayer));
                    // GearFit: kupione, ktorych zolnierz nie uzyje, notabl sprzedaje od razu (zaloga za nie nie placi); dobytek nieuzywalny - do sakiewki zalogi
                    var fitBought = new List<EquipmentElement>();
                    items = FitHandover(n, x, k.Items, OwnRecord(k), garrison, market, GearFit.PathGarrison, fitBought, lordHero);   // dobytek i dorobek stuleci - rzeczy czlowieka
                    var unpaid = PayForBought(n, fitBought, lordHero, garrison, lordPays);
                    k.Items = new List<EquipmentElement>();
                    items.AddRange(_paidItems);
                    if (unpaid.Count > 0) SellOff(n, new Kit { Troop = x, Items = unpaid }, market);
                }
                else { items = FitHandover(null, x, null, OwnOf(x), garrison, market, GearFit.PathGarrison, null, owner != null ? owner.Leader : null); _dGarOwn++; }
            }
            GearFit.CheckEntry(x, items);   // GearFit (po recenzji): kontrola na wejsciu do zbrojowni zalogi (licznik, ma byc 0)
            foreach (var e in items)
                if (e.Item != null && AiGear.AddToArmory(garrison, e.Item, 1))
                {
                    _dGarPcs++;
                    try { AiWear.NoteBought(garrison, e, 1); } catch { }   // recenzja 171: obita kupiona przez notabla zostaje obita w zalodze
                }
            _dGarMen++;
            if (place != null) _dGarTowns.Add(place);
        }

        private static readonly List<EquipmentElement> _paidItems = new List<EquipmentElement>();

        /// <summary>
        /// Recenzja 171 (A5): zaloga kupuje od notabla rzeczy, ktore ten kupil ochotnikowi - cena skupu targu notabla (MenPurse.SellPrice), sztuka po sztuce,
        /// dopoki starcza zlota. Poprawki sklad7 (regula AiGear.TryBuyCore, K1 A6): najpierw sakiewka zalogi (przy GarrisonPurseOn), reszta kiesa pana
        /// tylko gdy lordPays (zaloga AI albo GarrisonBuysGearPlayer). Oplacone -> _paidItems, reszta (zwracana) - notabl sprzeda na targu.
        /// Przelew sakiewka/pan -> notabl (nic nie powstaje).
        /// </summary>
        private static List<EquipmentElement> PayForBought(Hero notable, List<EquipmentElement> bought, Hero payer, MobileParty garrison, bool lordPays)
        {
            _paidItems.Clear();
            var unpaid = new List<EquipmentElement>();
            if (bought == null || bought.Count == 0) return unpaid;
            var market = MarketOfNotable(notable);
            bool purseOn = garrison != null && MenUpgrade.GarrisonPurseOn;
            bool lordOk = lordPays && payer != null && payer.IsAlive;
            foreach (var e in bought)
            {
                if (e.Item == null) continue;
                int price = Math.Max(0, MenPurse.SellPrice(e, market, null));
                long can = (purseOn ? MenPurse.Get(garrison) : 0) + (lordOk ? Math.Max(0, payer.Gold) : 0);
                if (notable == null || can < price) { unpaid.Add(e); continue; }
                int fromPurse = purseOn ? MenPurse.Take(garrison, price) : 0;
                if (price - fromPurse > 0) payer.ChangeHeroGold(-(price - fromPurse));   // can >= price: reszta jest u pana (lordOk)
                notable.ChangeHeroGold(price);
                _paidItems.Add(e);
                _dGarPaid++; _dGarPaidGold += price; _dGarPaidPurse += fromPurse; _dGarPaidLord += price - fromPurse;
            }
            _dGarUnpaid += unpaid.Count;
            return unpaid;
        }

        /// <summary>
        /// 171 A1: echo werbunku ROT pominiete (ten sam czlowiek, bez drugiego kompletu). Recenzja 171: x = oddzial, ktory czlowiek mial przed zamiana
        /// (ROT ExchangeClanTroops, parametr troop); liczymy, ile sztuk wzorca Y nie pokrywa wzorzec X (te same koszyki i zastepstwo tierow co AiGear.Deficit) -
        /// to nowy popyt na targu (pan dokupuje), ktory dotad dostawal Y z niczego. Tylko licznik, pamiec na pare X-Y.
        /// </summary>
        internal static void NoteEcho(CharacterObject x, CharacterObject troop, int amount)
        {
            if (amount <= 0) return;
            try { Day(); } catch { }
            _dEcho += amount; _tEcho[TierIdx(troop)] += amount;
            try { if (x != null && troop != null) { if (x != troop) _dEchoGap += (long)GapOf(x, troop) * amount; _dEchoKnown += amount; } } catch (Exception e) { Stumble("NoteEcho", e); }
        }

        private static readonly Dictionary<CharacterObject, Dictionary<CharacterObject, int>> _gap = new Dictionary<CharacterObject, Dictionary<CharacterObject, int>>();

        /// <summary>Sztuki wzorca y (sl. 0-9, bez koni - jak AiGear.Deficit) niepokryte wzorcem x: koszyk typ x tier, zastepstwo - wyzsze tiery, potem t-1.</summary>
        private static int GapOf(CharacterObject x, CharacterObject y)
        {
            Dictionary<CharacterObject, int> byY; int g;
            if (_gap.TryGetValue(x, out byY) && byY.TryGetValue(y, out g)) return g;
            var need = Buckets(y); var spare = Buckets(x);
            foreach (var k in new List<int>(need.Keys)) { int s; if (spare.TryGetValue(k, out s) && s > 0) { int c = Math.Min(s, need[k]); need[k] -= c; spare[k] = s - c; } }
            g = 0;
            foreach (var k in new List<int>(need.Keys))
            {
                int d = need[k]; if (d <= 0) continue;
                int type = k / 10, t = k % 10;
                var order = new List<int>(); for (int tt = t + 1; tt <= 6; tt++) order.Add(tt); if (t > 1) order.Add(t - 1);
                foreach (var tt in order) { int sk = type * 10 + tt, sp; if (!spare.TryGetValue(sk, out sp) || sp <= 0) continue; int c = Math.Min(d, sp); d -= c; spare[sk] = sp - c; if (d <= 0) break; }
                g += d;
            }
            if (byY == null) _gap[x] = byY = new Dictionary<CharacterObject, int>();
            byY[y] = g;
            return g;
        }

        private static Dictionary<int, int> Buckets(CharacterObject c)
        {
            var b = new Dictionary<int, int>();
            Equipment eq = null; try { eq = c != null ? c.Equipment : null; } catch { }
            if (eq == null) return b;
            for (int sl = 0; sl < 10; sl++)
            {
                var it = eq[(EquipmentIndex)sl].Item;
                if (it == null || !SupplyDemand.Equipmentish(it)) continue;
                int k = AiGear.Bucket(it); int v; b.TryGetValue(k, out v); b[k] = v + 1;
            }
            return b;
        }

        /// <summary>
        /// Kupione rzeczy kompletu na targ: notabl dostaje cene skupu, dopoki kasa miasta ma zloto (dobytek odchodzi z czlowiekiem). Recenzja 171: czego kasa
        /// nie oplaci, i tak trafia na polke targu (bez zaplaty - jak rzeczy zmarlego notabla w Reconcile); dotad przepadalo, bo komplet byl juz zdjety z zapisu.
        /// </summary>
        private static int SellOff(Hero n, Kit k, Settlement market)
        {
            if (k == null) return 0;
            int gold, free;
            int sold = SellOffCore(n, k.Items, market, out gold, out free);
            _daySold += sold; _daySoldFree += free;
            return sold;
        }

        /// <summary>Wydzielone z SellOff bez zmiany zachowania (GearFit, noc 15/16.10 - ta sama sprzedaz notabla dla sztuk, ktorych rekrut nie uzyje): kazda sztuka
        /// na polke targu; notabl dostaje cene skupu, dopoki kasa miasta ma zloto (free - na polke bez zaplaty). Bez targu - nic (wolajacy sprawdza targ).</summary>
        private static int SellOffCore(Hero n, List<EquipmentElement> items, Settlement market, out int gold, out int free)
        {
            gold = 0; free = 0;
            if (items == null || items.Count == 0 || market == null || market.Town == null || market.ItemRoster == null) return 0;
            int sold = 0;
            foreach (var e in items)
            {
                if (e.Item == null) continue;
                int price = MenPurse.SellPrice(e, market, null);
                market.ItemRoster.AddToCounts(e, 1);
                if (n == null || market.Town.Gold < price) { free++; continue; }
                market.Town.ChangeGold(-price);
                MoneyLedger.Note169(MoneyLedger.N169Other, market, -price, TownFolk.BBack);   // paczka 169: linia kas (tylko licznik); E5/0: likwidacja z calej kasy (BBack)
                n.ChangeHeroGold(price);
                sold++; gold += price;
                SellByCondition.NoteSale(SellByCondition.Notable, e, 1, price);   // ksiega skupu sprzetu (tylko log)
            }
            return sold;
        }

        // ------------------------------------------------------------ GearFit (noc 15/16.10): do zbrojowni tylko to, czego zolnierz uzyje
        /// <summary>
        /// GearFit (Jeff 15.10: "rekrutuje ludzi, maja uzbrojenie, ktorego nie moga uzywac - oddaj bron"): rzeczy czlowieka przy przekazaniu do zbrojowni
        /// (werbunek AI i gracza, najem z karczmy, autowerbunek zalog). Kazda sztuka przez GearFit.ForTroop(troop, sztuka, kit). Uzywalna - do wyniku (kupione
        /// przy boughtOut != null do boughtOut: wolajacy za nie placi - zaloga, PayForBought). Nieuzywalna NIE znika: kupiona przez notabla - notabl sprzedaje ja
        /// na swoim targu (SellOffCore: cena skupu, kasa pusta - na polke bez zaplaty, regula recenzji 171); dobytek czlowieka - czlowiek sprzedaje ja na tym
        /// targu, zloto do sakiewki ludzi partii (SellOwn). W zamian rzecz z domu tego samego rodzaju (HomeFor, regula 92/A10). Bez targu - jak dotad (sztuka
        /// idzie z czlowiekiem). Wylacznik GearFitKits - wszystko jak dotad.
        /// Poprawki po recenzji (noc 15/16.10): x (odrzucone na targ) liczone w chwili decyzji - ksiega x = x1 + x2 + x3 sprawdza sprzedaz, a nie sama siebie;
        /// kontrola "do zbrojowni nieuzywalnych" przeniesiona na wejscie do zbrojowni (GearFit.CheckEntry u wolajacych); garLord - pan osady zalogi: przy
        /// zalodze bez sakiewki (GarrisonPurseEnabled off) zloto za jej dobytek dostaje on (regula 171), nie martwa sakiewka.
        /// </summary>
        private static List<EquipmentElement> FitHandover(Hero notable, CharacterObject troop, List<EquipmentElement> bought, List<EquipmentElement> own, MobileParty party, Settlement market, int path, List<EquipmentElement> boughtOut = null, Hero garLord = null)
        {
            var res = new List<EquipmentElement>();
            var bOut = boughtOut ?? res;
            if (!GearFit.On || troop == null)
            {
                if (own != null) res.AddRange(own);
                if (bought != null) bOut.AddRange(bought);
                return res;
            }
            bool mk = market != null && market.Town != null && market.ItemRoster != null;
            int n = 0, u = 0, x = 0, x1 = 0, g1 = 0, x2 = 0, g2 = 0, x3 = 0, keep = 0, home = 0;
            var rejected = new List<ItemObject>();
            var badBought = new List<EquipmentElement>();
            var kept = new List<EquipmentElement>();
            // wyjatek przy jednej sztuce - sztuka idzie z czlowiekiem jak dotad (w strone "jak przed GearFit", nigdy w nicosc), potkniecie liczone
            if (own != null)
                foreach (var e in own)
                {
                    if (e.Item == null) continue;
                    n++;
                    bool fit = true;
                    try { fit = GearFit.ForTroop(troop, e.Item, true); } catch (Exception ex) { Stumble("FitHandover", ex); }
                    if (fit) { res.Add(e); u++; continue; }
                    if (!mk) { kept.Add(e); keep++; continue; }
                    x++;   // decyzja: na targ (ksiega x = x1 + x2 + x3)
                    int g; bool paid;
                    try { paid = SellOwn(market, e, party, out g, garLord); }
                    catch (Exception ex) { Stumble("SellOwn", ex); x--; kept.Add(e); keep++; continue; }   // sztuka nie trafila na polke - zostaje z czlowiekiem
                    rejected.Add(e.Item);
                    if (paid) { x2++; g2 += g; } else x3++;
                }
            if (bought != null)
                foreach (var e in bought)
                {
                    if (e.Item == null) continue;
                    n++;
                    bool fit = true;
                    try { fit = GearFit.ForTroop(troop, e.Item, true); } catch (Exception ex) { Stumble("FitHandover", ex); }
                    if (fit) { bOut.Add(e); u++; continue; }
                    if (!mk) { kept.Add(e); keep++; continue; }
                    badBought.Add(e);
                    x++;   // decyzja: notabl sprzedaje na targu
                }
            if (badBought.Count > 0)
            {
                int gold = 0, free = 0, sold = 0;
                // targ sprawdzony (mk) - kazda sztuka na polke, z zaplata albo bez; wyjatek - potkniecie (rozjazd x z x1 + x3 widac w linii doby), werbunek biegnie dalej
                try { sold = SellOffCore(notable, badBought, market, out gold, out free); } catch (Exception ex) { Stumble("SellOffCore", ex); }
                x1 += sold; g1 += gold; x3 += free;
                foreach (var e in badBought) rejected.Add(e.Item);
            }
            try
            {
                foreach (var bad in rejected)
                {
                    var hf = HomeFor(troop, bad, res, bOut);
                    if (hf != null) { res.Add(new EquipmentElement(hf)); home++; }
                }
            }
            catch (Exception ex) { Stumble("FitHandover(dom)", ex); }
            res.AddRange(kept);
            GearFit.NoteHandover(path, n, u, x, x1, g1, x2, g2, x3, keep, home);   // keep = dozwolone nieuzywalne dla GearFit.CheckEntry na wejsciu
            return res;
        }

        /// <summary>GearFit: dobytek, ktorego czlowiek nie uzyje, sprzedaje on sam na targu (jak nadwyzki ludzi gracza - SellPlayerSurplus): sztuka zawsze na polke;
        /// kupiec placi cene skupu z nadwyzki kasy ponad zapas kupcow (TownPurse.BuyFloor), zloto do sakiewki ludzi partii. Bez sakiewki (MenPurseEnabled off,
        /// brak partii) albo bez zlota w kasie - na polke bez zaplaty (false). Nic nie powstaje: kasa miasta -> sakiewka ludzi, sztuka -> polka.
        /// Poprawka po recenzji: zaloga bez sakiewki (MenUpgrade.GarrisonPurseOn false - jej sakiewki nikt nie wydaje) - zloto dostaje pan osady (garLord;
        /// regula 171, jak nadwyzki zalog w MenPurse.SellArmorySurplus: ChangeHeroGold + ClanIncomeBook KThird); bez zywego pana - na polke bez zaplaty.</summary>
        private static bool SellOwn(Settlement market, EquipmentElement e, MobileParty party, out int gold, Hero garLord = null)
        {
            gold = 0;
            market.ItemRoster.AddToCounts(e, 1);   // wyjatek tutaj - sztuka nie jest na polce, wolajacy zostawia ja czlowiekowi
            try
            {
                if (party == null || !MenPurse.On) return false;
                bool toLord = party.IsGarrison && !MenUpgrade.GarrisonPurseOn;
                if (toLord && (garLord == null || !garLord.IsAlive)) return false;
                int price = Math.Max(0, MenPurse.SellPrice(e, market, party));
                if (price <= 0 || market.Town.Gold - TownPurse.BuyFloor(market.Town, 0) < price) return false;
                market.Town.ChangeGold(-price);
                if (toLord)
                {
                    garLord.ChangeHeroGold(price);
                    if (garLord != Hero.MainHero) ClanIncomeBook.NoteInflow(garLord, price, ClanIncomeBook.KThird);   // paczka 169: D rodu (tylko licznik), jak nadwyzki zalog
                    GearFit.NoteOwnToLord(price);
                }
                else MenPurse.Add(party, price);
                gold = price;
                MoneyLedger.Note169(MoneyLedger.N169Surplus, market, -price);   // paczka 169: linia kas (tylko licznik) - jak SellPlayerSurplus
                SellByCondition.NoteSale(SellByCondition.Men, e, 1, price);    // ksiega skupu sprzetu (tylko log)
                Measure174b.NoteSurplusSale(e.Item, 1, price);                   // 174b.0 M3 (tylko licznik)
                Measure174b.NoteArrival(market, e.Item, 1, Measure174b.ArrPurse);
                return true;
            }
            catch (Exception ex) { Stumble("SellOwn", ex); return gold > 0; }   // sztuka juz na polce: bez zaplaty (x3) albo zaplacona (x2)
        }

        /// <summary>GearFit: rzecz z domu w miejsce odrzuconej - przedmiot przodka tieru 1 linii (RootOf) tego samego rodzaju (KindOf), ktorego zolnierz uzyje
        /// i ktorego jeszcze nie ma (regula 92/A10: dobytek z domu). Bez koni i rzedow (dobytek ich nie obejmuje). null - brak.</summary>
        private static ItemObject HomeFor(CharacterObject troop, ItemObject bad, List<EquipmentElement> have, List<EquipmentElement> have2)
        {
            if (troop == null || bad == null || MenPurse.HorseKind(bad)) return null;
            var root = RootOf(troop);
            if (root == null) return null;
            int k = KindOf(bad);
            foreach (var e in TemplateItems(root))
            {
                var it = e.Item;
                if (it == null || it == bad || MenPurse.HorseKind(it) || KindOf(it) != k) continue;
                bool dup = false;
                foreach (var h in have) if (h.Item == it) { dup = true; break; }
                if (!dup && have2 != null && !ReferenceEquals(have2, have)) foreach (var h in have2) if (h.Item == it) { dup = true; break; }
                if (dup || !GearFit.ForTroop(troop, it, true)) continue;
                return it;
            }
            return null;
        }

        /// <summary>GearFit: targ, na ktorym rekrut sprzedaje to, czego nie uzyje - targ notabla (jak SellOff), inaczej targ osady werbunku; null - bez targu.</summary>
        private static Settlement MarketFor(Hero notable, Settlement settlement)
        {
            Settlement m = null;
            try { if (notable != null) m = MarketOfNotable(notable); } catch { }
            try { if (m == null && settlement != null) m = VolunteerKit.MarketOf(settlement); } catch { }
            return m;
        }

        private static int HorsePcs(List<EquipmentElement> l)
        {
            int n = 0;
            if (l != null) foreach (var e in l) if (MenPurse.HorseKind(e.Item)) n++;
            return n;
        }

        private static Settlement MarketOfNotable(Hero n)
        {
            Settlement st = null;
            try { st = n.HomeSettlement ?? n.CurrentSettlement; } catch { }
            if (st == null) return null;
            // recenzja 171: notabl zamku sprzedaje tam, gdzie kupuje (A4) - miasto handlowe wsi zamku, bez miast wroga; inaczej linia prosta jak dotad
            if (st.IsCastle) { Settlement m = null; try { m = ArmyClothing.MarketTown(st); } catch { } if (m != null) return m; }
            return VolunteerKit.MarketOf(st);
        }

        /// <summary>
        /// 161: uzgodnienie kompletow z pulami ochotnikow (raz na dobe i po wczytaniu). Komplet bez ochotnika w puli
        /// to sierota (ochotnik odszedl poza zdarzeniami, ktore widzi VolunteerKit) - w tescie rocznym 12 927 kompletow
        /// u 2760 notabli. Nadmiar wobec puli: kupione rzeczy notabl sprzedaje na targu (jak przy odejsciu ochotnika);
        /// notabl nie zyje albo nie jest juz notablem: kupione rzeczy wracaja na targ jego osady bez zaplaty (zloto zmarlego
        /// nikomu by nie przypadlo). Zostaja najnowsze komplety danego oddzialu. Dobytek (171) odchodzi z ludzmi.
        /// </summary>
        internal static void Reconcile(string why)
        {
            if (!On || _kits.Count == 0) return;
            int before = 0, extra = 0, dead = 0, deadNotables = 0, sold = 0, returned = 0;
            foreach (var n in new List<Hero>(_kits.Keys))
            {
                var l = _kits[n];
                before += l.Count;
                bool gone = n == null || !n.IsAlive || !n.IsNotable || n.VolunteerTypes == null;
                if (gone)
                {
                    var market = n != null ? MarketOfNotable(n) : null;
                    foreach (var k in l)
                    {
                        if (market == null || market.ItemRoster == null) continue;
                        foreach (var e in k.Items) if (e.Item != null) { market.ItemRoster.AddToCounts(e, 1); returned++; }
                    }
                    dead += l.Count; deadNotables++;
                    _kits.Remove(n);
                    continue;
                }
                var pool = new Dictionary<CharacterObject, int>();
                foreach (var c in n.VolunteerTypes) if (c != null) { int v; pool.TryGetValue(c, out v); pool[c] = v + 1; }
                var kept = new Dictionary<CharacterObject, int>();
                var drop = new List<Kit>();
                for (int i = l.Count - 1; i >= 0; i--)
                {
                    var k = l[i];
                    int have = 0, room = 0;
                    if (k.Troop != null) { kept.TryGetValue(k.Troop, out have); pool.TryGetValue(k.Troop, out room); }
                    if (k.Troop != null && have < room) { kept[k.Troop] = have + 1; continue; }
                    drop.Add(k);
                    l.RemoveAt(i);
                }
                if (drop.Count > 0)
                {
                    var market = MarketOfNotable(n);
                    foreach (var k in drop) sold += SellOff(n, k, market);
                    extra += drop.Count;
                }
                if (l.Count == 0) _kits.Remove(n);
            }
            if (extra + dead > 0 || why != "doba")
            {
                int after = 0; foreach (var l in _kits.Values) after += l.Count;
                Log.Info("Komplet rekruta: uzgodnienie z pulami (" + why + ") - kompletow " + before + " -> " + after + " u " + _kits.Count + " notabli; nadmiar wobec puli "
                         + extra + " (kupione rzeczy sprzedane " + sold + " szt.), notable zmarli/bez puli " + deadNotables + " (" + dead + " kompletow, rzeczy na targ " + returned + " szt.).");
            }
        }

        /// <summary>
        /// Prefiks DTE OnTroopRecruited (AI): zamiast kompletu z niczego - zapisane komplety ochotnikow; 171 B2 - kazdy przypadek bez zapisu
        /// "z tym, co ma" (jeniec nic, najemnik dobytek + kon i rzad, ochotnik bez zapisu i czlowiek z drogi - dobytek). Echo ROT odcina AiGear.
        /// </summary>
        internal static bool OnRecruited(Hero recruiterHero, Settlement settlement, Hero recruitmentSource, CharacterObject troop, int amount)
        {
            if (!On || recruiterHero == null || troop == null || amount <= 0) return true;
            Day();
            // gracz: komplet DTE bez zmian, ale zapis kompletow tych ochotnikow zdejmujemy (inaczej zostalby sierota w puli)
            if (recruiterHero == Hero.MainHero) { for (int i = 0; i < amount; i++) Pop(recruitmentSource, troop); return true; }
            var s = Settings.Current;
            bool what = s.RecruitBringsWhatHeHas;
            // 2: jeniec - obszukany, jego sprzet wzial zwyciezca w lupie (Z4)
            if (what && RecruitSources.InPrisonerRecruit)
            {
                _dPrisoner += amount; _tPrisoner[TierIdx(troop)] += amount;
                if (troop.IsMounted) _dMountedNoHorse += amount;
                return false;
            }
            if (troop.Tier <= 1) { _dayTier1 += amount; return true; }   // 3: wlasny dobytek rekruta - komplet DTE jak dotad
            var mp = recruiterHero.PartyBelongedTo;
            if (mp == null) return true;                                 // 4: DTE i tak wychodzi
            var market = MarketFor(recruitmentSource, settlement);       // GearFit: tu rekrut sprzedaje to, czego nie uzyje
            for (int i = 0; i < amount; i++)
            {
                var k = Pop(recruitmentSource, troop);
                List<EquipmentElement> items;
                if (k != null)                                                                                                // 5: z zapisu notabla
                {
                    // GearFit: kupione przez notabla osobno od rzeczy czlowieka (dorobek stuleci i dobytek) - do zbrojowni tylko to, czego uzyje
                    items = FitHandover(recruitmentSource, troop, k.Items, OwnRecord(k), mp, market, GearFit.PathAi);
                    _dayKits++; _dRecPcs += items.Count; _tRec[TierIdx(troop)]++;
                }
                else if (!what) { items = TemplateItems(troop); _dayLegacy++; }                                               // wylacznik: wzorzec jak dotad
                else
                {
                    items = OwnOf(troop);
                    int horse = 0;
                    if (recruitmentSource != null) { _dOwnNotable++; if (troop.IsMounted) _dMountedNoHorse++; }                // 6: ochotnik bez zapisu
                    else if (settlement != null)                                                                              // 7: najemnik z karczmy
                    {
                        _dOwnMerc++;
                        VetKit.Hire(settlement, troop, items);   // C3: komplet weterana z puli karczmy zastepuje dobytek z domu tych rodzajow
                        horse = MercHorseKit(settlement, troop, items);   // E8/T (263): ta sama regula konia i rzedu dla AI i gracza (wydzielone bez zmian)
                    }
                    else { _dOwnNoSource++; if (troop.IsMounted) _dMountedNoHorse++; }                                        // 8: bez zrodla (ochotnik z mapy, inne mody)
                    items = FitHandover(null, troop, null, items, mp, market, GearFit.PathAi);   // GearFit: dobytek, ktorego nie uzyje, sprzedaje sam
                    _dMercHorsePcs += Math.Min(horse, HorsePcs(items));
                    _dOwnPcs += items.Count; _tOwn[TierIdx(troop)]++;
                }
                GearFit.CheckEntry(troop, items);   // GearFit (po recenzji): kontrola na wejsciu do zbrojowni partii (licznik, ma byc 0)
                foreach (var e in items)
                {
                    if (e.Item == null) continue;
                    if (AiGear.AddToArmory(mp, e.Item, 1)) AiWear.NoteBought(mp, e, 1);
                }
            }
            return false;
        }

        /// <summary>
        /// Kon i rzad najemnika z karczmy - wspolne dla AI (OnRecruited, przypadek 7) i gracza (E8/T). Zwraca liczbe dolozonych sztuk.
        /// 160: kon najemnika z wzorca; E4/10 (167): typ konny tylko z konnego weterana; E6/K1 (211, VeteranKeepsHorse): kon z puli koni weteranow tej karczmy
        /// (kon zwolnionego konnego), nie z wzorca; brak konia w puli - bez konia i bez rzedu (karczma pokazuje typ konny tylko do liczby koni w puli -
        /// Veterans.Sync); rzad nadal z wzorca (poza zakresem K1). E8/H (271, RiderNeedsHarness): rzad z puli weteranow razem z koniem (para), nie ze wzorca.
        /// </summary>
        private static int MercHorseKit(Settlement settlement, CharacterObject troop, List<EquipmentElement> items)
        {
            int added = 0;
            bool vetHorse = HorseFate.VetHorseOn && troop.IsMounted;
            ItemObject vh = vetHorse ? HorseFate.VetHireHorse(settlement, troop) : null;
            if (vh != null) { items.Add(new EquipmentElement(vh)); added++; }
            // E8/H (271): jezdziec = kon + uprzaz - rzad najemnika idzie z koniem z puli weteranow karczmy (weteran zabral pare - HorseFate.VetTakeHorses),
            // nie ze wzorca z niczego; w puli nie ma pasujacej uprzezy - najemnik przychodzi z samym koniem (najemca dokupi siodlo)
            bool pair = vetHorse && SaddleLaw.On;
            if (pair && vh != null && SaddleLaw.Needs(troop))
            {
                var har = HorseFate.VetHireHarness(settlement, vh);
                if (har != null) { items.Add(new EquipmentElement(har)); added++; }
            }
            int tplHorse = 0, tplHar = 0;
            foreach (var e in TemplateItems(troop))
                if (MenPurse.HorseKind(e.Item))
                {
                    if (vetHorse && (e.Item.ItemType == ItemObject.ItemTypeEnum.Horse || vh == null)) continue;
                    if (pair && e.Item.ItemType == ItemObject.ItemTypeEnum.HorseHarness) continue;   // E8/H: rzad tylko z puli
                    items.Add(e); added++;
                    if (e.Item.ItemType == ItemObject.ItemTypeEnum.Horse) tplHorse++; else tplHar++;
                }
            HorseFate.NoteMercTemplateHorse(tplHorse);
            SaddleLaw.NoteMercTemplate(tplHar);   // rzad ze wzorca (regula wylaczona albo bez puli weteranow) - tylko licznik
            return added;
        }

        // ------------------------------------------------------------ E8/T (263, PLAN 1.12): rekrut gracza ta sama sciezka co AI
        internal const int PlRecord = 0, PlTemplate = 1, PlOwn = 2, PlMerc = 3;

        /// <summary>
        /// E8/T: rzeczy ochotnika tieru 2+ zwerbowanego przez gracza u notabla - te same przypadki co OnRecruited dla AI: 5 zapis notabla (kupione + dobytek
        /// + dorobek stuleci; zapis zdjety z puli - bez sieroty, ktora notabl sprzedalby na targu), wylacznik RecruitBringsWhatHeHas - wzorzec jak dotad,
        /// 6 ochotnik bez zapisu - dobytek. Tier 1 tu nie trafia (komplet DTE = wlasny dobytek, jak u AI).
        /// </summary>
        internal static List<EquipmentElement> PlayerVolunteer(Hero notable, CharacterObject troop, out int kind)
        {
            var s = Settings.Current;
            var k = Pop(notable, troop);
            // GearFit (noc 15/16.10): do Twojej zbrojowni tylko to, czego rekrut uzyje - reszte sprzedaje notabl (kupione) albo rekrut (dobytek, sakiewka ludzi)
            Settlement here = null; try { here = Settlement.CurrentSettlement; } catch { }
            if (k != null) { kind = PlRecord; return FitHandover(notable, troop, k.Items, OwnRecord(k), MobileParty.MainParty, MarketFor(notable, here), GearFit.PathPlayer); }
            if (s != null && !s.RecruitBringsWhatHeHas) { kind = PlTemplate; return TemplateItems(troop); }
            kind = PlOwn;
            return FitHandover(null, troop, null, OwnOf(troop), MobileParty.MainParty, MarketFor(notable, here), GearFit.PathPlayer);
        }

        /// <summary>E8/T: rzeczy najemnika z karczmy najetego przez gracza - przypadek 7 OnRecruited: dobytek oraz kon i rzad (MercHorseKit); wylacznik - wzorzec.</summary>
        internal static List<EquipmentElement> PlayerMerc(Settlement town, CharacterObject troop, out int kind, out int horsePcs)
        {
            var s = Settings.Current;
            horsePcs = 0;
            if (s != null && !s.RecruitBringsWhatHeHas) { kind = PlTemplate; return TemplateItems(troop); }
            kind = PlMerc;
            var items = OwnOf(troop);
            VetKit.Hire(town, troop, items);   // C3: komplet weterana z puli karczmy - ta sama regula co u AI (przypadek 7)
            horsePcs = MercHorseKit(town, troop, items);
            items = FitHandover(null, troop, null, items, MobileParty.MainParty, MarketFor(null, town), GearFit.PathPlayer);   // GearFit: jak u AI (przypadek 7)
            horsePcs = Math.Min(horsePcs, HorsePcs(items));
            return items;
        }

        /// <summary>Dorobek stuleci: ochotnicy tieru 2+ w pulach na starcie kampanii maja komplet wzorca (171 B5: tyle zapisow, ilu ochotnikow).</summary>
        internal static int SeedCampaignStart()
        {
            int n = 0;
            SeedConverted = 0;
            foreach (var h in Hero.AllAliveHeroes)
            {
                if (h == null || !h.IsNotable || h.VolunteerTypes == null) continue;
                var pool = new Dictionary<CharacterObject, int>();
                foreach (var c in h.VolunteerTypes) if (c != null && c.Tier >= 2) { int v; pool.TryGetValue(c, out v); pool[c] = v + 1; }
                if (pool.Count == 0) continue;
                List<Kit> l; _kits.TryGetValue(h, out l);
                var have = new Dictionary<CharacterObject, int>();
                if (l != null)
                    foreach (var k in l)
                    {
                        if (k.Troop == null) continue;
                        // warunek bezpieczenstwa (krytyka 5): zapis z kupionymi rzeczami sprzed startu - kupione wracaja na targ, potem dorobek
                        if (k.Items.Count > 0) SellOff(h, k, MarketOfNotable(h));
                        if (k.Items.Count > 0 || k.Own.Count > 0 || !k.Template) SeedConverted++;
                        k.Template = true; k.Items.Clear(); k.Own.Clear();
                        int v; have.TryGetValue(k.Troop, out v); have[k.Troop] = v + 1;
                        n++;
                    }
                foreach (var kv in pool)
                {
                    int e; have.TryGetValue(kv.Key, out e);
                    for (int i = e; i < kv.Value; i++) { Push(h, new Kit { Troop = kv.Key, Template = true }); n++; }
                }
            }
            return n;
        }

        private static void Day()
        {
            int d = (int)CampaignTime.Now.ToDays;
            if (d == _dayStamp) return;
            if (_dayStamp >= 0) Flush();
            _dayKits = _dayLegacy = _dayTier1 = _daySold = 0; ClearDay171(); _dayStamp = d;
        }

        private static string Tiers(int[] a, int from)
        {
            var sb = new StringBuilder();
            for (int t = from; t <= 6; t++) { if (t > from) sb.Append(", "); sb.Append('t').Append(t).Append(' ').Append(a[t]); }
            return sb.ToString();
        }

        private static void Flush()
        {
            var s = Settings.Current;
            bool what = s == null || s.RecruitBringsWhatHeHas;
            int own = _dOwnNotable + _dOwnMerc + _dOwnNoSource;
            int st = _stumbles + RecruitSources.TakeStumbles(); _stumbles = 0;
            if ((_dayKits + _dayLegacy + _dayTier1 + _daySold + _daySoldFree + own + _dPrisoner + _dEcho) > 0)
            {
                // 1. linia dnia (zastepuje "Komplet rekruta: dzien ..." sprzed 171)
                var sb = new StringBuilder();
                sb.Append("Komplet rekruta: dzien ").Append(_dayStamp).Append(" - werbunek AI: z zapisu notabla ").Append(_dayKits);
                if (what)
                    sb.Append(", z tym co ma ").Append(own).Append(" (notabl bez zapisu ").Append(_dOwnNotable).Append(", najemnik z karczmy ").Append(_dOwnMerc)
                      .Append(", bez zrodla ").Append(_dOwnNoSource).Append("), jeniec bez niczego ").Append(_dPrisoner);
                if (!what || _dayLegacy > 0) sb.Append(", bez zapisu (wzorzec) ").Append(_dayLegacy);
                sb.Append(", tier 1 z wlasnym dobytkiem ").Append(_dayTier1)
                  .Append("; duplikat ROT pominiety ").Append(_dEcho).Append(" (ten sam czlowiek, bez drugiego kompletu; echo: brak Y wobec X ").Append(_dEchoGap)
                  .Append(" szt. u ").Append(_dEchoKnown).Append(" ludzi - pan dokupuje)")
                  .Append("; do zbrojowni szt.: z zapisu ").Append(_dRecPcs).Append(", z tym co ma ").Append(_dOwnPcs)
                  .Append(PeopleBook.VetLive ? ", konie konnych weteranow z karczmy (167) " : ", konie i rzedy najemnikow z wzorca (160) ").Append(_dMercHorsePcs)
                  .Append("; konni bez konia (do 167) ").Append(_dMountedNoHorse)
                  .Append("; rzeczy ochotnikow, ktorzy odeszli, sprzedane ").Append(_daySold).Append(" szt. (na polke bez zaplaty - kasa miasta pusta ").Append(_daySoldFree).Append(")");
                // A10 (dopisek NA KONCU - pola wyzej czyta narzedzie): dobytek z domu wedlug rodzaju
                if (s != null && s.RecruitOwnByKind)
                    sb.Append(" | dobytek z domu (A10, wedlug rodzaju: tak): wyliczen ").Append(_dKindCalls).Append(" (bez zakupu notabla ").Append(_dKindNoBuy)
                      .Append(": szt. ").Append(_dKindNoBuyPcs).Append(", na czlowieka ").Append((_dKindNoBuy > 0 ? (double)_dKindNoBuyPcs / _dKindNoBuy : 0.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                      .Append("), szt. ten sam przedmiot ").Append(_dKindSame).Append(", ten sam rodzaj ").Append(_dKindKind)
                      .Append(" (tyle dodaje regula rodzaju), wartosc ").Append(_dKindValue).Append(" zl; sloty kupione przez notabla (bez dobytku) ").Append(_dKindCovered);
                else sb.Append(" | dobytek z domu (A10, wedlug rodzaju: nie - po id, jak 449d453)");
                Log.Info(sb.ToString());
                // 2. tiery
                Log.Info("Komplet rekruta (tiery): dzien " + _dayStamp + " - z zapisu " + Tiers(_tRec, 2) + " | z tym co ma " + Tiers(_tOwn, 2)
                         + " | jeniec " + Tiers(_tPrisoner, 1) + " | duplikat ROT " + Tiers(_tEcho, 1) + ".");
            }
            if ((_dFreshBought + _dFreshOwn + _dSwap + _dSwapNoKit + _dGarMen + _dGarPlayer + st) > 0)
            {
                // 3. pule ochotnikow (171)
                Log.Info("Pule ochotnikow (171): dzien " + _dayStamp + " - swiezi ochotnicy t2+ " + (_dFreshBought + _dFreshOwn) + " (notabl kupil " + _dFreshBought
                         + ", z tym co ma " + _dFreshOwn + "; szt. " + _dFreshPcs + "); HouseLevies: komplet przeniesiony " + _dSwap + ", bez zapisu " + _dSwapNoKit
                         + "; autowerbunek zalog: ludzi " + _dGarMen + " w " + _dGarTowns.Count + " twierdzach (z zapisu " + _dGarRec + ", z tym co ma " + _dGarOwn
                         + ", tier 1 " + _dGarT1 + "), do zbrojowni zalog " + _dGarPcs + " szt. (w tym dobytek tieru 1 " + _dGarT1Pcs + "; kupione przez notabla oplacone "
                         + _dGarPaid + " szt. za " + _dGarPaidGold + " zl (z sakiewki zalogi " + _dGarPaidPurse + " / od pana " + _dGarPaidLord + "), bez zaplaty - na targ " + _dGarUnpaid + "); zalogi gracza poza systemem "
                         + _dGarPlayer + "; potkniecia " + st + ".");
            }
        }

        // ------------------------------------------------------------ zapis: notabl>oddzial>T|przedmiot:stan,+dobytek:stan,...~
        internal static string Export()
        {
            if (_pending != null) ResolvePending("zapis przed startem sesji");
            var sb = new StringBuilder();
            foreach (var kv in _kits)
                foreach (var k in kv.Value)
                {
                    if (kv.Key == null || k.Troop == null) continue;
                    sb.Append(kv.Key.StringId).Append('>').Append(k.Troop.StringId).Append('>').Append(k.Template ? "T" : "-").Append('>');
                    bool first = true;
                    for (int i = 0; i < k.Items.Count; i++) AppendItem(sb, k.Items[i], false, ref first);
                    for (int i = 0; i < k.Own.Count; i++) AppendItem(sb, k.Own[i], true, ref first);   // 171: dobytek z przedrostkiem '+'
                    sb.Append('~');
                }
            return sb.ToString();
        }

        private static void AppendItem(StringBuilder sb, EquipmentElement e, bool own, ref bool first)
        {
            if (e.Item == null) return;
            if (!first) sb.Append(',');
            first = false;
            if (own) sb.Append('+');
            sb.Append(e.Item.StringId); if (e.ItemModifier != null) sb.Append(':').Append(e.ItemModifier.StringId);
        }

        /// <summary>Z SyncData: tylko zapamietanie - rozwiazanie w ResolvePending (start sesji).</summary>
        internal static void Import(string s)
        {
            _kits.Clear();
            _pending = string.IsNullOrEmpty(s) ? null : s;
        }

        /// <summary>Z OnSessionLaunched (i awaryjnie z Export): komplety z zapisu na zywych bohaterow gry.</summary>
        internal static void ResolvePending(string why)
        {
            var s = _pending;
            _pending = null;
            if (string.IsNullOrEmpty(s)) return;
            var om = MBObjectManager.Instance;
            var heroes = new Dictionary<string, Hero>();
            try { foreach (var hh in Hero.AllAliveHeroes) if (hh != null && hh.StringId != null) heroes[hh.StringId] = hh; } catch { }
            try { foreach (var hh in Hero.DeadOrDisabledHeroes) if (hh != null && hh.StringId != null && !heroes.ContainsKey(hh.StringId)) heroes[hh.StringId] = hh; } catch { }
            int recs = 0, noHero = 0, noTroop = 0, ok = 0, ownPcs = 0;
            foreach (var rec in s.Split('~'))
            {
                var a = rec.Split('>'); if (a.Length != 4) continue;
                recs++;
                Hero h; if (!heroes.TryGetValue(a[0], out h)) { try { h = om.GetObject<Hero>(a[0]); } catch { h = null; } }
                CharacterObject c = null; try { c = om.GetObject<CharacterObject>(a[1]); } catch { }
                if (h == null) { noHero++; continue; }
                if (c == null) { noTroop++; continue; }
                ok++;
                var k = new Kit { Troop = c, Template = a[2] == "T" };
                foreach (var tok0 in a[3].Split(','))
                {
                    if (tok0.Length == 0) continue;
                    bool own = tok0[0] == '+';
                    var tok = own ? tok0.Substring(1) : tok0;
                    if (tok.Length == 0) continue;
                    var p = tok.Split(':');
                    ItemObject it = null; try { it = om.GetObject<ItemObject>(p[0]); } catch { }
                    if (it == null) continue;
                    ItemModifier m = null; if (p.Length > 1) { try { m = om.GetObject<ItemModifier>(p[1]); } catch { } }
                    if (own) { k.Own.Add(new EquipmentElement(it, m)); ownPcs++; } else k.Items.Add(new EquipmentElement(it, m));
                }
                Push(h, k);
            }
            Log.Info("Komplet rekruta: z zapisu (" + why + ") " + ok + " kompletow z " + recs + " (brak notabla " + noHero + ", brak oddzialu " + noTroop + "; dobytek " + ownPcs + " szt.).");
            Reconcile("po wczytaniu");
        }
    }
}
