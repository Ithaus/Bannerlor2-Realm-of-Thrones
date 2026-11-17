using System;
using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// PRAWO PODAZY I POPYTU dla uzbrojenia (Jeff 04.10: "ceny maja zostac jak sa,
    /// trzeba zmienic prawo podazy i popytu - jesli wykuje 10 mieczy tieru 6, to
    /// nagle beda mniej warte, bo jest ich wiecej, niz jest zapotrzebowanie").
    ///
    /// Cena bazowa = prawdziwa wartosc przedmiotu (Value) - nietknieta. Vanilla ma
    /// podaz/popyt, ale dla wszystkiego, co nie jest towarem handlowym, zaciska mnoznik
    /// do 0.8-1.3 (DefaultTradeItemPriceFactorModel.GetBasePriceFactor - sprawdzone
    /// w 1.4.8), wiec dziesiec mieczy na polce prawie nie rusza ceny.
    ///
    /// Nasza regula, w miescie i zamku, dla kazdego "koszyka" = typ przedmiotu x tier:
    ///   popyt D = PopytBazowy x (zamoznosc / zamoznosc wzorcowa, 0.3-3) x waga tieru
    ///             (t1 1.0 ... t6 0.15 - na rycerski miecz jest mniej chetnych)
    ///   podaz S = sztuk tego koszyka na polce (przy sprzedazy + ta jedna sprzedawana);
    ///   mnoznik = ((D + 1) / (S + 1)) ^ elastycznosc, w granicach Min..Max.
    /// Pusta polka przy duzym popycie = drozej, zawalona polka = taniej - dla KUPNA
    /// i SPRZEDAZY, dla gracza i dla AI. Ekran handlu dziala na zywej polce miasta,
    /// wiec dziesiaty sprzedany miecz juz widzi dziewiec poprzednich.
    ///
    /// Towar jak kazdy: co dzien kupcy wywoza TradePercent nadwyzki z zawalonych polek
    /// do najblizszej osady, ktorej brakuje (patrz DailyTrade) - nic nie znika w prozni,
    /// a popyt wojenny bierze sie z PRAWDZIWYCH zakupow armii (osobna zmiana), nie z mnoznika.
    ///
    /// Nasycony rynek (MarketGlut) milczy, gdy to prawo dziala (kara za nadmiar liczylaby
    /// sie dwa razy). Od 07.10 nie stawia tez swojej podlogi 5% PRZED nami (pokretla Jeffa:
    /// "najnizsza cena tak, ale zalezna od podazy i popytu za rupiecie") - jedyna podloga
    /// to MinSellPercentOfValue, liczona na koncu, po mnozniku polki, i nie wyzsza niz cena, jakiej ta polka
    /// zada za te sama sztuke (recenzja: bez petli "kup rupiec tanio, sprzedaj za podloge"). Wylacznik OneScrapFloor.
    /// </summary>
    internal static class SupplyDemand
    {
        private static readonly float[] TierWeight = { 1.0f, 0.9f, 0.7f, 0.5f, 0.3f, 0.15f };
        private static readonly Dictionary<string, int> _loggedHour = new Dictionary<string, int>();

        internal static bool Active
        {
            get { var c = Settings.Current; return c != null && c.SupplyDemandEnabled; }
        }

        internal static bool Equipmentish(ItemObject it)
        {
            if (it == null) return false;
            switch (it.ItemType)
            {
                case ItemObject.ItemTypeEnum.HeadArmor:
                case ItemObject.ItemTypeEnum.BodyArmor:
                case ItemObject.ItemTypeEnum.LegArmor:
                case ItemObject.ItemTypeEnum.HandArmor:
                case ItemObject.ItemTypeEnum.Cape:
                case ItemObject.ItemTypeEnum.OneHandedWeapon:
                case ItemObject.ItemTypeEnum.TwoHandedWeapon:
                case ItemObject.ItemTypeEnum.Polearm:
                case ItemObject.ItemTypeEnum.Shield:
                case ItemObject.ItemTypeEnum.Bow:
                case ItemObject.ItemTypeEnum.Crossbow:
                case ItemObject.ItemTypeEnum.Arrows:
                case ItemObject.ItemTypeEnum.Bolts:
                case ItemObject.ItemTypeEnum.Thrown:
                case ItemObject.ItemTypeEnum.Horse:
                case ItemObject.ItemTypeEnum.HorseHarness:
                    return true;
                default:
                    return false;   // towary handlowe maja wlasny, zywy rynek vanilla (0.1-10)
            }
        }

        private static int TierOf(ItemObject it)
        {
            try { return Math.Max(1, Math.Min(6, (int)it.Tier + 1)); } catch { return 1; }
        }

        private static bool SameBucket(ItemObject a, ItemObject b)
        {
            return a != null && b != null && a.ItemType == b.ItemType && TierOf(a) == TierOf(b);
        }

        /// <summary>Popyt miasta na jeden koszyk (typ x tier).</summary>
        // ------------------------------------------------------------ zamowienia (wpis 67)
        // Jeff 04.10: "skoro czegos brakuje, to powinno sie najbardziej oplacac - nie dziala logika podazy i popytu". Popyt byl
        // STALY (dobrobyt x 4 sztuki na rodzaj); ochotnik bez zbroi i lord z brakami odchodzili z niczym, a rynek tego nie
        // widzial. Teraz kazda nieudana proba zakupu zapisuje sie w miescie jako zamowienie na rodzaj i tier, podnosi popyt
        // (a wiec cene i oplacalnosc dla warsztatow) i codziennie wygasa (SupplyDemandOrderDecay).
        private static readonly Dictionary<string, float> _unmet = new Dictionary<string, float>();
        private static int _noted;
        private static string Key(Settlement st, ItemObject.ItemTypeEnum type, int tier) { return (st != null ? st.StringId : "-") + "|" + (int)type + "|" + tier; }

        internal static void NoteUnmet(Settlement market, ItemObject.ItemTypeEnum type, int tier, float n)
        {
            if (market == null || n <= 0f) return;
            tier = Math.Max(1, Math.Min(6, tier));
            string k = Key(market, type, tier);
            float v; _unmet.TryGetValue(k, out v);
            _unmet[k] = Math.Min(v + n, Math.Max(1f, Settings.Current.SupplyDemandOrderCap));
            _noted++;
        }

        internal static void DecayOrders()
        {
            float keep = MBMath.ClampFloat(1f - Settings.Current.SupplyDemandOrderDecay, 0f, 1f);
            var keys = new List<string>(_unmet.Keys);
            float total = 0f;
            foreach (var k in keys) { float v = _unmet[k] * keep; if (v < 0.2f) _unmet.Remove(k); else { _unmet[k] = v; total += v; } }
            if (_noted > 0 || total > 0f) Log.Info("PodazPopyt: zamowienia - nowych dzis " + _noted + ", otwartych " + _unmet.Count + " (razem " + (int)total + " szt. czeka na towar).");
            _noted = 0;
        }

        internal static void ResetOrders() { _unmet.Clear(); _noted = 0; _onceSeen.Clear(); _loggedHour.Clear(); _imported = -1; _importedPieces = 0f; _keys = new System.Runtime.CompilerServices.ConditionalWeakTable<Settlement, string[]>(); _topRef = null; _topOpen = false; TradeExportMemo.Reset(); }   // E8/O3 (267): pamiec celow wywozu od zera

        // 174.0b: zamowienia (sygnal popytu dla warsztatow) w zapisie gry - klucz "arm_unmet" (SaveText.Sync); dotad startowaly od zera po kazdym wczytaniu.
        // Klucz zamowienia ("osada|typ|tier") nie zalezy od obiektow gry - wczytanie od razu w SyncData. Wylacznik WorkshopStateInSave.
        private static int _imported = -1; private static float _importedPieces;
        internal static int OrdersCount() { return _unmet.Count; }

        internal static string ExportOrders()
        {
            if (!WorkshopLaw.SaveOn) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var kv in _unmet)
            {
                if (kv.Key.IndexOf('=') >= 0 || kv.Key.IndexOf('~') >= 0) continue;
                sb.Append(kv.Key).Append('=').Append(kv.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('~');
            }
            return sb.ToString();
        }

        internal static void ImportOrders(string s)
        {
            _imported = -1; _importedPieces = 0f;
            if (string.IsNullOrEmpty(s) || !WorkshopLaw.SaveOn) return;
            _unmet.Clear(); _imported = 0;
            float cap = Math.Max(1f, Settings.Current.SupplyDemandOrderCap);
            foreach (var rec in s.Split('~'))
            {
                int i = rec.LastIndexOf('=');
                if (i <= 0) continue;
                float v;
                if (!float.TryParse(rec.Substring(i + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) || v <= 0f) continue;
                _unmet[rec.Substring(0, i)] = Math.Min(v, cap);
                _imported++; _importedPieces += Math.Min(v, cap);
            }
        }

        /// <summary>Opis wczytanych zamowien do linii "Warsztaty (zapis 174)" (raz; null - nic nie wczytano).</summary>
        internal static string ImportReport()
        {
            if (_imported < 0) return null;
            string r = "zamowien " + _imported + " (szt. " + (int)_importedPieces + ")";
            _imported = -1;
            return r;
        }

        // wpis 81 (audyt 05.10, pkt 1 - petla drozenia): ten sam niezaspokojony kupiec (garnizon co dzien, notabl z cofnietym
        // awansem co dzien) wpisywal to samo zamowienie od nowa - przy wygaszaniu 15% stan rosl do ~6.7x dziennego wpisu,
        // do sufitu 60, a cena polki szla na x4. Teraz jeden kupiec zamawia dany rodzaj (miasto x typ x tier) raz na
        // SupplyDemandOrderRepeatDays dni - zamowienie to potrzeba, nie licznik prob.
        private static readonly Dictionary<string, int> _onceSeen = new Dictionary<string, int>();
        internal static int OnceClears;   // E3-Z1 (noc-ekonomia3 czesc 2): ile razy slownik dedupu wpisu 81 przepelnil sie i zostal wyczyszczony (od startu procesu; linia liczy przyrost)
        // tb (AmmoOrders): zwraca, czy zamowienie weszlo (false - ten kupiec zamowil ten rodzaj w tym miescie w ostatnich SupplyDemandOrderRepeatDays dobach) - tylko licznik
        internal static bool NoteUnmetOnce(object who, Settlement market, ItemObject.ItemTypeEnum type, int tier, float n)
        {
            if (who == null || market == null || n <= 0f) return false;
            int day = (int)CampaignTime.Now.ToDays, last;
            string k = who.GetHashCode() + "|" + Key(market, type, Math.Max(1, Math.Min(6, tier)));
            if (_onceSeen.TryGetValue(k, out last) && day - last < Math.Max(1, Settings.Current.SupplyDemandOrderRepeatDays)) return false;
            _onceSeen[k] = day;
            if (_onceSeen.Count > 20000) { _onceSeen.Clear(); OnceClears++; }   // E3-Z1: licznik czyszczen (linia "Dozbrajanie", cel 0) - Z1 ma wlasny slownik
            NoteUnmet(market, type, tier, n);
            if (type == ItemObject.ItemTypeEnum.Arrows || type == ItemObject.ItemTypeEnum.Bolts) TownFletchers.NoteUnmet(type);   // 172: "AI bez towaru" (tylko licznik)
            return true;
        }

        /// <summary>tb (AmmoOrders, tylko log): otwarte zamowienia jednego typu we wszystkich osadach (sztuk i koszykow) - klucz "osada|typ|tier".</summary>
        internal static float OpenOrders(ItemObject.ItemTypeEnum type, out int baskets)
        {
            baskets = 0;
            float sum = 0f;
            string ty = "|" + ((int)type).ToString(System.Globalization.CultureInfo.InvariantCulture) + "|";
            foreach (var kv in _unmet)
            {
                int a = kv.Key.LastIndexOf('|');
                if (a <= 0) continue;
                int b = kv.Key.LastIndexOf('|', a - 1);
                if (b < 0 || string.CompareOrdinal(kv.Key, b, ty, 0, ty.Length) != 0) continue;
                sum += kv.Value; baskets++;
            }
            return sum;
        }

        internal static float Demand(Settlement st, ItemObject it)
        {
            return Demand(st, it.ItemType, TierOf(it));
        }

        /// <summary>Popyt na koszyk: zamoznosc x waga tieru x (1 + premia oczekiwan wojennych frakcji).</summary>
        internal static float Demand(Settlement st, ItemObject.ItemTypeEnum type, int tier)
        {
            var c = Settings.Current;
            float prosp = 1f;
            try
            {
                float p = st.Town != null ? st.Town.Prosperity : 0f;
                prosp = MBMath.ClampFloat(p / Math.Max(1f, c.SupplyDemandRefProsperity), 0.3f, 3f);
                if (st.IsCastle) prosp *= 0.5f;   // zamek to garnizon, nie targ
                // OCZEKIWANIA WOJENNE (ArmsPricing): kupcy doliczaja zakupy, ktorych sie spodziewaja
                if (type != ItemObject.ItemTypeEnum.Horse) prosp *= 1f + ArmsPricing.WarPremium(st.MapFaction);
            }
            catch { }
            tier = Math.Max(1, Math.Min(6, tier));
            float orders = 0f;
            try { var m = st != null && st.IsVillage && st.Village != null && st.Village.Bound != null ? st.Village.Bound : st; if (_unmet.Count > 0) _unmet.TryGetValue(KeyCached(m, type, tier), out orders); } catch { }
            return Math.Max(0.1f, Math.Max(0f, c.SupplyDemandBase) * prosp * TierWeight[tier - 1] + orders * Math.Max(0f, c.SupplyDemandOrderWeight));
        }

        // 174b.5 F1: klucz zamowienia bez sklejania napisu przy kazdej cenie - napis "osada|typ|tier" (ten sam co Key) budowany raz na osade i koszyk;
        // slownik _unmet i format zapisu arm_unmet bez zmian
        private static System.Runtime.CompilerServices.ConditionalWeakTable<Settlement, string[]> _keys = new System.Runtime.CompilerServices.ConditionalWeakTable<Settlement, string[]>();
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Settlement, string[]>.CreateValueCallback MakeKeys = st => new string[64 * 8];
        private static string KeyCached(Settlement st, ItemObject.ItemTypeEnum type, int tier)
        {
            int ty = (int)type;
            if (st == null || ty < 0 || ty >= 64 || tier < 1 || tier > 6) return Key(st, type, tier);
            var a = _keys.GetValue(st, MakeKeys);
            int i = ty * 8 + tier;
            var k = a[i];
            if (k == null) { k = Key(st, type, tier); a[i] = k; }
            return k;
        }

        /// <summary>SUBSTYTUCJA (Jeff 04.10: "wojsko patrzy, jaki jest najlepszy pancerz do ceny"):
        /// gdy na polce nie ma ani jednej sztuki tieru wyzej, czesc tamtego popytu przechodzi
        /// na ten tier - kupujacy biora gorsze, ale dostepne.</summary>
        private static float Substitution(Settlement st, ItemObject it)
        {
            try
            {
                var c = Settings.Current;
                if (!c.SubstitutionEnabled) return 0f;
                int t = TierOf(it);
                if (t >= 6) return 0f;
                int higher = 0;
                var shelf = st.ItemRoster;
                var view = ShelfView(shelf);
                if (view != null) { foreach (var kv in view) if (kv.Key.ItemType == it.ItemType && TierOf(kv.Key) == t + 1) { higher += kv.Value; break; } }
                else
                {
                    higher = ShelfIndex.Count(shelf, it.ItemType, t + 1);   // 174b.5 F1: koszyk t+1 z pamieci polki (ta sama definicja: jest sztuka -> > 0)
                    if (higher < 0)
                    {
                        higher = 0;
                        for (int i = 0; i < shelf.Count; i++)
                        {
                            var el = shelf.GetElementCopyAtIndex(i);
                            var x = el.EquipmentElement.Item;
                            if (el.Amount > 0 && x != null && x.ItemType == it.ItemType && TierOf(x) == t + 1) { higher += el.Amount; break; }
                        }
                    }
                }
                if (higher > 0) return 0f;
                return MBMath.ClampFloat(c.SubstitutionShare, 0f, 1f) * Demand(st, it.ItemType, t + 1);
            }
            catch { return 0f; }
        }

        // ZAMROZONA POLKA (audyt dziur B1, Jeff 04.10 "napraw"): w jednym ekranie handlu gracz mogl
        // wykupic polke "na kredyt" (zloto liczone dopiero przy Done), sprzedac swoje po cenie pustej
        // polki i odkupic towar za te sama cene - rozrzut x0.25..x2. Gdy ekran handlu jest otwarty,
        // stan polki bierzemy z chwili jego otwarcia; po zamknieciu wraca zywy stan.
        private static readonly Dictionary<ItemRoster, List<KeyValuePair<ItemObject, int>>> _frozen = new Dictionary<ItemRoster, List<KeyValuePair<ItemObject, int>>>();

        // 174b.5 F1 (krytyka 11c): wynik zapamietany tylko dla tej samej referencji TopScreen - ekran otwarty w srodku klatki zmienia referencje,
        // wiec migawka _frozen powstaje przy pierwszym wywolaniu po otwarciu, jak dotad
        private static object _topRef;
        private static bool _topOpen;

        private static bool TradeScreenOpen()
        {
            try
            {
                var top = TaleWorlds.ScreenSystem.ScreenManager.TopScreen;
                if (ReferenceEquals(top, _topRef)) return _topOpen;
                bool open = top != null && top.GetType().Name.IndexOf("Inventory", StringComparison.OrdinalIgnoreCase) >= 0;
                _topRef = top; _topOpen = open;
                return open;
            }
            catch { return false; }
        }

        private static List<KeyValuePair<ItemObject, int>> ShelfView(ItemRoster shelf)
        {
            if (shelf == null) return null;
            if (!TradeScreenOpen()) { if (_frozen.Count > 0) _frozen.Clear(); return null; }
            List<KeyValuePair<ItemObject, int>> snap;
            if (_frozen.TryGetValue(shelf, out snap)) return snap;
            snap = new List<KeyValuePair<ItemObject, int>>();
            for (int i = 0; i < shelf.Count; i++)
            {
                var el = shelf.GetElementCopyAtIndex(i);
                if (el.Amount > 0 && el.EquipmentElement.Item != null) snap.Add(new KeyValuePair<ItemObject, int>(el.EquipmentElement.Item, el.Amount));
            }
            _frozen[shelf] = snap;
            return snap;
        }

        // paczka 145 (wycena zamowienia kowala bez ruszania polki): na czas jednego wywolania modelu ceny Stock odejmuje sztuki,
        // ktore zamowienie juz "zdjelo" z koszyka tej polki - cena kolejnej sztuki jak po prawdziwym zdjeciu, a polka nietknieta.
        // Poza takim wywolaniem (Hold ... Release) - zero, nic sie nie zmienia.
        [ThreadStatic] private static ItemRoster _heldShelf;
        [ThreadStatic] private static ItemObject _heldBucket;
        [ThreadStatic] private static int _held;

        internal static void Hold(ItemRoster shelf, ItemObject bucketOf, int taken)
        {
            _heldShelf = taken > 0 ? shelf : null; _heldBucket = bucketOf; _held = Math.Max(0, taken);
        }

        internal static void Release() { _heldShelf = null; _heldBucket = null; _held = 0; }

        // paczka 299b (sonda PriceWalk299b, ProbeEquipWalk): na czas wywolania modelu ceny Stock DODAJE n sztuk koszyka (typ x tier) tej polki - cena k-tej sprzedanej sztuki
        // tak, jakby gracz sprzedal juz k - 1 w tej wizycie; polka nietknieta. Tylko w try/finally na watku sondy; poza nia zero.
        [ThreadStatic] private static ItemRoster _virtShelf;
        [ThreadStatic] private static int _virtType, _virtTier, _virtN;

        /// <summary>Ile sztuk tego koszyka lezy na polce.</summary>
        internal static int Stock(ItemRoster shelf, ItemObject it, int dir = 0)
        {
            int n = 0;
            if (shelf == null) return 0;
            var view = ShelfView(shelf);
            int frozen = -1;
            if (view != null) { frozen = 0; foreach (var kv in view) if (SameBucket(kv.Key, it)) frozen += kv.Value; }
            n = it != null ? ShelfIndex.Count(shelf, it.ItemType, TierOf(it)) : -1;   // 174b.5 F1: zywa polka z pamieci (ten sam warunek: Amount > 0, typ i tier)
            if (n < 0)
            {
                n = 0;
                for (int i = 0; i < shelf.Count; i++)
                {
                    var el = shelf.GetElementCopyAtIndex(i);
                    if (el.Amount > 0 && SameBucket(el.EquipmentElement.Item, it)) n += el.Amount;
                }
            }
            if (_heldShelf != null && ReferenceEquals(shelf, _heldShelf) && SameBucket(_heldBucket, it)) n = Math.Max(0, n - _held);   // paczka 145: wycena
            if (_virtShelf != null && ReferenceEquals(shelf, _virtShelf) && it != null && (int)it.ItemType == _virtType && TierOf(it) == _virtTier) n = Math.Max(0, n + _virtN);   // 299b: sonda
            // Audyt ponowny K1: wlasne transakcje gracza w ekranie handlu tylko mu szkodza:
            // sprzedaz (dir +1) - wiekszy zapas (cena spada z kazda sprzedana sztuka, wlasny wykup jej nie podnosi);
            // kupno (dir -1) - mniejszy zapas (cena rosnie z kazda kupiona sztuka, wlasna sprzedaz jej nie obniza).
            if (frozen < 0 || dir == 0) return n;
            return dir > 0 ? Math.Max(frozen, n) : Math.Min(frozen, n);
        }

        /// <summary>430 (A6): ile sztuk koszyka (typ x tier) przybylo na polce od otwarcia ekranu handlu - sprzedaz gracza netto w tej wizycie (odkup i kupno z tego
        /// koszyka zdejmuja). -1 = ekran handlu zamkniety (brak migawki polki). Tylko odczyt; ta sama migawka i ten sam licznik polki co Stock.</summary>
        internal static int VisitAdded(ItemRoster shelf, ItemObject it)
        {
            if (shelf == null || it == null) return -1;
            var view = ShelfView(shelf);
            if (view == null) return -1;
            int frozen = 0;
            foreach (var kv in view) if (SameBucket(kv.Key, it)) frozen += kv.Value;
            int n = ShelfIndex.Count(shelf, it.ItemType, TierOf(it));
            if (n < 0)
            {
                n = 0;
                for (int i = 0; i < shelf.Count; i++)
                {
                    var el = shelf.GetElementCopyAtIndex(i);
                    if (el.Amount > 0 && SameBucket(el.EquipmentElement.Item, it)) n += el.Amount;
                }
            }
            return Math.Max(0, n - frozen);
        }

        /// <summary>430 (A6): zamkniecie ekranu handlu - przyrost kazdego koszyka sprzetu na polce wobec migawki z otwarcia (klucz typ x 8 + tier -> sztuki > 0).
        /// Migawki nie tworzy (brak = nic nie bylo wyceniane na tej polce w tej wizycie - pusto). Tylko odczyt.</summary>
        internal static void VisitDeltas(ItemRoster shelf, Dictionary<int, int> into)
        {
            if (shelf == null || into == null || !TradeScreenOpen()) return;
            List<KeyValuePair<ItemObject, int>> snap;
            if (!_frozen.TryGetValue(shelf, out snap) || snap == null) return;
            var live = new Dictionary<int, int>();
            for (int i = 0; i < shelf.Count; i++)
            {
                var el = shelf.GetElementCopyAtIndex(i);
                var x = el.EquipmentElement.Item;
                if (el.Amount <= 0 || x == null || !Equipmentish(x)) continue;
                int k = (int)x.ItemType * 8 + TierOf(x), v;
                live.TryGetValue(k, out v); live[k] = v + el.Amount;
            }
            foreach (var kv in snap)
            {
                if (kv.Key == null || !Equipmentish(kv.Key)) continue;
                int k = (int)kv.Key.ItemType * 8 + TierOf(kv.Key), v;
                if (live.TryGetValue(k, out v)) live[k] = v - kv.Value;
            }
            foreach (var kv in live) if (kv.Value > 0) into[kv.Key] = kv.Value;
        }

        /// <summary>430-p: zdjecie migawki jednej polki (koniec transakcji gracza) - nastepna wycena w ekranie handlu zrobi nowa, juz po transakcji.</summary>
        internal static void DropSnapshot(ItemRoster shelf) { if (shelf != null && _frozen.Count > 0) _frozen.Remove(shelf); }

        /// <summary>430 (A6): klucz koszyka pamieci sprzedazy gracza (typ x 8 + tier) - ten sam koszyk co prawo podazy.</summary>
        internal static int BucketKey(ItemObject it) { return (int)it.ItemType * 8 + TierOf(it); }

        internal static float Factor(Settlement st, ItemObject it, bool isSelling, out float d, out int s)
        {
            var c = Settings.Current;
            d = Demand(st, it) + Substitution(st, it);
            s = Stock(st.ItemRoster, it, isSelling ? 1 : -1) + (isSelling ? 1 : 0);
            // 299b (klucz PriceFlatterAllItems): cena widzi polke z pamiecia koszyka (ShelfMemory.Eff = Share x s + (1 - Share) x M, w granicy rownowagi popytu d;
            // 299c: Share = udzial od razu PriceInstantShare, M idzie za polka tempem Pace);
            // s zostaje fizyczne - wolajacy licza z niego brak
            float se = ShelfMemory.Eff(st, it, s, d);
            float f = (float)Math.Pow((d + 1f) / (se + 1f), MBMath.ClampFloat(c.SupplyDemandElasticity, 0.05f, 2f));
            float lo = MBMath.ClampFloat(c.SupplyDemandMinFactor, 0.01f, 1f);
            float hi = Math.Max(1f, c.SupplyDemandMaxFactor);
            return MBMath.ClampFloat(f, lo, hi);
        }

        // ZAGNIEZDZENIE: BEE_ItemPriceFactorModel.GetPrice w srodku wola
        // DefaultTradeItemPriceFactorModel.GetPrice, a latka siedzi na obu - mnoznik
        // liczymy tylko raz, w najbardziej zewnetrznym wywolaniu
        [ThreadStatic] private static int _depth;

        public static void PricePrefix() { _depth++; }
        // finalizer biegnie ZAWSZE (takze po wyjatku) - licznik nie zostanie zawyzony na stale
        public static Exception PriceFinalizer(Exception __exception) { if (_depth > 0) _depth--; return __exception; }

        /// <summary>
        /// Czy te transakcje wycenia prawo podazy (miasto/zamek, sprzet, nie zbrojownia) - wtedy podloge zlomu
        /// stawiamy MY, PO mnozniku polki, a ScrapFloor nie stawia drugiej przed nami (pokretla Jeffa 07.10).
        /// </summary>
        internal static bool Prices(PartyBase merchant, ItemObject item)
        {
            try
            {
                if (!Active || merchant == null) return false;
                var st = merchant.Settlement;
                if (st == null || (!st.IsTown && !st.IsCastle)) return false;
                if (QuartermasterEscrow.Active) return false;           // zbrojownia, nie targ
                return Equipmentish(item);
            }
            catch { return false; }
        }

        // ------------------------------------------------------------ E8/R (254, PLAN 8.5c): kon przy sprzedazy liczony raz
        // Cena sprzedazy z lancucha gry ma juz czynnik podazy gry: kon i zwierze juczne to u gry towar handlowy i zwierze
        // (DefaultTradeItemPriceFactorModel.GetBasePriceFactor: 0.1-10, wykladnik 0.3; bron i zbroja tylko 0.8-1.3), a PricePostfix mnozyl ja jeszcze przez
        // polke 0.25-4 - ta sama podaz dwa razy. Kupno juz idzie z wartosci (RetailFromWorth). Teraz podstawa sprzedazy = wartosc ze stanem x mnoznik sprzedazy
        // gry BEZ czynnika podazy: 1 / (1 + kara handlowa czynnego modelu) - Handel, perki, wojna, zamek i kara BK zostaja; potem polka, podloga i ksiega jak
        // dotad. Kara ujemna liczona jak 0 (cena nie ponad wartosc), wiec przy tej samej polce sprzedaz <= wartosc x polka < kupno (wartosc x marza x polka):
        // petla "kup konia i sprzedaj w tym samym miescie" nie zarabia. Tylko gdy kupno idzie z wartosci (ceny historyczne i RetailFromWorth) - inaczej kupno
        // mialoby czynnik gry, a sprzedaz nie. Wylacznik HorseSellFromWorth = false: kod sprzed paczki.
        [ThreadStatic] private static int _horseForce;   // proba kup-sprzedaj (ProbeHorse): 0 = wedlug ustawien, 1 = stara droga, 2 = nowa droga
        [ThreadStatic] private static bool _quiet;       // proba: bez linii "PodazPopyt" gracza i bez sladu w ksiedze skupu
        private static long _hsN, _hsOld, _hsNew;        // wyceny sprzedazy koni nowa droga od ostatniej linii doby: ile, suma stara droga, suma nowa (tylko log)

        internal static bool HorseSellOn
        {
            get { var s = Settings.Current; return s != null && s.HorseSellFromWorth && s.RetailFromWorth && HistoricalPrices.On; }
        }

        /// <summary>E8/R: podstawa ceny sprzedazy konia = wartosc ze stanem / (1 + kara handlowa czynnego modelu), te same argumenty co GetPrice. -1 = nie policzono
        /// (zostaje cena gry; potkniecie liczone).</summary>
        private static float HorseSaleBase(TradeItemPriceFactorModel model, EquipmentElement el, MobileParty client, PartyBase merchant, float inStore, float supply, float demand)
        {
            try
            {
                if (model == null || el.Item == null) return -1f;
                float tp = model.GetTradePenalty(el.Item, client, merchant, true, inStore, supply, demand);
                if (float.IsNaN(tp) || float.IsInfinity(tp)) return -1f;
                return (float)el.ItemValue / (1f + Math.Max(0f, tp));
            }
            catch (Exception e) { MarketAndCrown.Stumble("HorseSaleBase", e); return -1f; }
        }

        /// <summary>E8/R: odczyt i wyzerowanie licznika wycen sprzedazy koni (linia doby "Rynek i korona (E8/R)").</summary>
        internal static void TakeHorseTally(out long n, out long oldSum, out long newSum)
        {
            n = System.Threading.Interlocked.Exchange(ref _hsN, 0);
            oldSum = System.Threading.Interlocked.Exchange(ref _hsOld, 0);
            newSum = System.Threading.Interlocked.Exchange(ref _hsNew, 0);
        }

        /// <summary>
        /// E8/R: proba kup-sprzedaj jednej sztuki konia na polce tej osady (tylko odczyt): cena kupna z polki, potem - z polka pomniejszona o te jedna sztuke
        /// (Hold, jak przy wycenie zamowienia kowala) - cena sprzedazy stara droga i nowa droga, tym samym lancuchem modeli cen co ekran handlu
        /// (TownMarketData.GetPrice z partia osady jako kupcem). Nie zmienia polki, zlota ani ksiag; false = osada poza prawem podazy.
        /// </summary>
        internal static bool ProbeHorse(Settlement st, EquipmentElement el, MobileParty client, out int buy, out int sellOld, out int sellNew)
        {
            buy = sellOld = sellNew = 0;
            if (st == null || st.Town == null || st.ItemRoster == null || el.Item == null || !Prices(st.Party, el.Item)) return false;
            bool q = _quiet; int hf = _horseForce;
            try
            {
                _quiet = true;
                var md = st.Town.MarketData;
                _horseForce = 0; buy = md.GetPrice(el, client, false, st.Party);
                Hold(st.ItemRoster, el.Item, 1);
                _horseForce = 1; sellOld = md.GetPrice(el, client, true, st.Party);
                _horseForce = 2; sellNew = md.GetPrice(el, client, true, st.Party);
                return true;
            }
            finally { Release(); _horseForce = hf; _quiet = q; }
        }

        /// <summary>299b: dopisek linii handlu gracza - pamiec koszyka (pusty przy kluczu wylaczonym).</summary>
        private static string PlayerMemo(Settlement st, ItemObject item)
        {
            float m = ShelfMemory.M(st, item.ItemType, TierOf(item));
            return float.IsNaN(m) ? "" : " (w pamieci " + m.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ")";
        }

        /// <summary>
        /// 299b: sonda ceny gracza za k-ta sprzedana sztuke (k z listy) - tym samym lancuchem modeli co ekran handlu (TownMarketData.GetPrice, partia osady jako kupiec),
        /// z k - 1 sztukami tego koszyka dodanymi do polki tylko na czas wyceny (Stock, try/finally) i krzywa gry (RawPrice.GameCurve: bez pamieci polki = 299) albo 299b.
        /// Nie zmienia polki, zlota ani ksiag (_quiet - bez linii handlu gracza i bez sladu w ksiedze skupu). false = osada poza prawem podazy.
        /// </summary>
        internal static bool ProbeEquipWalk(Settlement st, EquipmentElement el, int[] units, bool gameCurve, int[] prices, bool selling = true)
        {
            if (st == null || st.Town == null || st.ItemRoster == null || el.Item == null || MobileParty.MainParty == null || !Prices(st.Party, el.Item)) return false;
            for (int i = 0; i < units.Length; i++) prices[i] = ProbeEquipAt(st, el, selling ? Math.Max(0, units[i] - 1) : -Math.Max(0, units[i] - 1), selling, gameCurve);
            return true;
        }

        /// <summary>
        /// 299b po recenzji: cena gracza jednej sztuki (sprzedaz albo kupno) tym samym lancuchem co ekran handlu (TownMarketData.GetPrice, partia osady jako kupiec), z virt
        /// sztukami koszyka dopisanymi do polki (ujemne - zdjete; Stock, try/finally) i krzywa gry (bez pamieci = 299) albo 299b. Kupno k-tej sztuki w wizycie: virt = -(k - 1);
        /// sprzedaz k-tej: virt = k - 1; odsprzedaz po kupnie n sztuk: virt = -n + (k - 1). Bez zmian polki, zlota i ksiag (_quiet). -1 = osada poza prawem podazy.
        /// </summary>
        internal static int ProbeEquipAt(Settlement st, EquipmentElement el, int virt, bool selling, bool gameCurve)
        {
            if (st == null || st.Town == null || st.ItemRoster == null || el.Item == null || MobileParty.MainParty == null || !Prices(st.Party, el.Item)) return -1;
            bool q = _quiet, gc = RawPrice.GameCurve;
            var vs = _virtShelf; int vt = _virtType, vr = _virtTier, vn = _virtN;
            try
            {
                _quiet = true; RawPrice.GameCurve = gameCurve;
                _virtShelf = virt != 0 ? st.ItemRoster : null; _virtType = (int)el.Item.ItemType; _virtTier = TierOf(el.Item); _virtN = virt;
                return st.Town.MarketData.GetPrice(el, MobileParty.MainParty, selling, st.Party);
            }
            finally { _virtShelf = vs; _virtType = vt; _virtTier = vr; _virtN = vn; RawPrice.GameCurve = gc; _quiet = q; }
        }

        /// <summary>299b: mnoznik polki (Factor) z n sztukami koszyka dodanymi do polki na czas wyceny (n ujemne - zdjete) i krzywa gry albo 299b - sonda PriceWalk299b.</summary>
        internal static float FactorProbe(Settlement st, ItemObject it, bool isSelling, int virt, bool gameCurve, out float d, out int s)
        {
            var vs = _virtShelf; int vt = _virtType, vr = _virtTier, vn = _virtN; bool gc = RawPrice.GameCurve;
            try
            {
                _virtShelf = virt != 0 ? st.ItemRoster : null; _virtType = (int)it.ItemType; _virtTier = TierOf(it); _virtN = virt; RawPrice.GameCurve = gameCurve;
                return Factor(st, it, isSelling, out d, out s);
            }
            finally { _virtShelf = vs; _virtType = vt; _virtTier = vr; _virtN = vn; RawPrice.GameCurve = gc; }
        }

        /// <summary>299b: ceny gracza kupna i sprzedazy jednej sztuki przy dzisiejszym stanie (krzywa gry albo 299b) - podstawy marzy i kary do petli opoznionej sondy.</summary>
        internal static bool ProbeBuySell(Settlement st, EquipmentElement el, bool gameCurve, out int buy, out int sell)
        {
            buy = sell = 0;
            if (st == null || st.Town == null || st.ItemRoster == null || el.Item == null || MobileParty.MainParty == null || !Prices(st.Party, el.Item)) return false;
            bool q = _quiet, gc = RawPrice.GameCurve;
            try
            {
                _quiet = true; RawPrice.GameCurve = gameCurve;
                var md = st.Town.MarketData;
                buy = md.GetPrice(el, MobileParty.MainParty, false, st.Party);
                sell = md.GetPrice(el, MobileParty.MainParty, true, st.Party);
                return true;
            }
            finally { RawPrice.GameCurve = gc; _quiet = q; }
        }

        /// <summary>299b: mnoznik polki celu wywozu kupcow - ta sama liczba w starej petli DailyTradeCore i w TradeExportMemo.PickCore (R9): polka celu po dostawie (dh + 1,
        /// dh z towarem w drodze) przez pamiec koszyka. Klucz wylaczony - (dd + 1) / (dh + 2) jak dotad (bit w bit).</summary>
        internal static float DstShelf(Settlement dst, ItemObject probe, float dd, int dh, float elast, float lo, float hi, bool phys)
        {
            return DstShelfRow(phys ? null : ShelfMemory.Row(dst), ShelfMemory.Slot(probe), (float)RawPrice.Share, dd, dh, elast, lo, hi);   // 299c: udzial od razu (dotad tempo); 138c: phys - bez pamieci (wiersz null = polka fizyczna); klucz czytany raz na wywoz doby (DailyTradeCore)
        }

        /// <summary>138c (klucz TradeExportPhysicalShelf): decyzja wywozu kupcow - mnoznik polki CELU z polki fizycznej: (dd + 1) / (dh + 2) z towarem w drodze
        /// i dzisiejszymi dostawami w calej wadze, jak przed 299b (bieg 299a). Zrodlo (138c po recenzji) zostaje z pamieci polki (ShelfMemory.Eff) w obu polozeniach klucza -
        /// to ta sama polka, z ktorej liczy sie cena placona u zrodla (ShelfBuy.Take przez GetPrice -> Factor), wiec zrodlo dopiero co zapelnione (M ponizej polki) nie wyglada
        /// taniej, niz kupiec za nie zaplaci (mniej wywozu z przepelnionego wczoraj celu - ping-pong). Powod (autotest 138b wobec 299a): przez pamiec 299b sztuka w drodze
        /// i dzisiejsza dostawa wazyly w celu tylko udzial od razu (0.06), a granica rownowagi (ShelfMemory.Bound) trzymala cel w rownowadze na 1.0 az do ok. 16 x popytu -
        /// wywoz 3 614 -> 10 989 szt. juz w 1. dobie (M = polka), towar w drodze 9.5 -> 30.5 tys. szt., przewiezione zloto 0.20 -> 1.31 mln zl/d. Ceny straganow (takze cena,
        /// ktora kupiec placi u zrodla - ShelfBuy.Take przez GetPrice) bez zmian - dalej z pamieci 299b. NIE - pamiec jak w 299b / 299c.</summary>
        internal static bool ExportPhysical
        {
            get { var c = Settings.Current; return c != null && c.TradeExportPhysicalShelf; }
        }

        /// <summary>299b po recenzji (koszt wywozu): to samo z wierszem pamieci celu i udzialem od razu p (299c: RawPrice.Share) rozwiazanymi raz (TradeExportMemo) -
        /// ta sama funkcja w obu drogach R9.</summary>
        internal static float DstShelfRow(float[] row, int slot, float p, float dd, int dh, float elast, float lo, float hi)
        {
            return MBMath.ClampFloat((float)Math.Pow((dd + 1f) / (ShelfMemory.EffRow(row, slot, p, dh + 1, dd) + 1f), elast), lo, hi);
        }

        /// <summary>Postfix na GetPrice kazdego modelu cen - po MarketGlut (rejestrowany pozniej).</summary>
        public static void PricePostfix(TradeItemPriceFactorModel __instance, EquipmentElement __0, MobileParty __1, PartyBase __2, bool __3, float __4, float __5, float __6, ref int __result)
        {
            if (_depth > 1) return;                                     // wewnetrzny model - zewnetrzny policzy
            long tc = 0;
            try
            {
                var item = __0.Item;
                if (!Prices(__2, item)) { SellByCondition.Seen(__0, __3, __result, -1); return; }   // ksiega skupu (tylko log): sprzedaz poza prawem podazy
                tc = Cost174.Begin(Cost174.SPrice); Cost174.NotePriceArms();   // 174b.5 F6: koszt naszej warstwy ceny (probka 1/16, tylko log)
                var st = __2.Settlement;
                float d; int s;
                float shelfF = Factor(st, item, __3, out d, out s);
                // PODSTAWA x SUROWCE (ArmsPricing): cena konkretnej sztuki z kosztu wykucia w granicach
                // bezpiecznika i koszt odtworzenia przy dzisiejszych cenach surowcow w okolicy
                float arms = ArmsPricing.Multiplier(st, item);
                float f = shelfF * arms;
                // 430 (A6, Jeff 11.11 "tak ale rozsadnie"): sprzedaz gracza w ekranie handlu - sufit premii pustej polki maleje z kazda sztuka tego koszyka sprzedana
                // w tym miescie (PlayerSale430.CapShelf: mniejsza z dwoch - mnoznik polki albo sufit; nigdy iloczyn, wiec spadek polki z zapasem nie liczy sie dwa razy;
                // polka <= 1 - bez zmian). Poza ekranem handlu (satK < 0), sondy (_quiet), AI i klucz NIE - f jak dotad (bit w bit).
                float satShelf = shelfF, satCap = 0f, satK = -1f;
                if (__3 && !_quiet && __1 != null && __1.IsMainParty && PlayerSale430.On)
                {
                    int vis = VisitAdded(st.ItemRoster, item);
                    if (vis >= 0)
                    {
                        satShelf = PlayerSale430.CapShelf(st, BucketKey(item), shelfF, vis, out satCap, out satK);
                        if (satShelf < shelfF) f = satShelf * arms;
                    }
                }
                int before = __result;
                // 300b (Jeff 29.10 "ceny zalezne sa od persuazion i trade"): strona gracza (gracz, jego rod z przywodca, nie karawana) - marza kupca x czynnik targu h
                // (PlayerHaggle.MarkupPct), sufit odkupu zamiast 1/10 ceny nowej, zacisk "kupno-1"; klucz wylaczony - mk = RetailMarkupPercent jak dotad (bit w bit)
                bool side = __1 != null && PlayerHaggle.On && PlayerHaggle.Side(__1);
                float mk = side ? PlayerHaggle.MarkupPct(__1, __2) : Math.Max(0f, Settings.Current.RetailMarkupPercent);
                // wpis 70 (Jeff 05.10: "czy ceny w sklepie sa odpowiednie?"): przy kupnie lancuch modeli cen (gra + cudze mody,
                // najpewniej AIInfluence) dawal juz ~2x wartosci PRZED nasza warstwa (log: karstark_boots 145 -> 211 przy wartosci 73).
                // Cena kupna sprzetu = wartosc sztuki (ze stanem) x nasz mnoznik x marza kupca - bez cudzych narzutow.
                float baseP = __result;
                if (!__3 && HistoricalPrices.On && Settings.Current.RetailFromWorth)
                    baseP = Math.Max(1, __0.ItemValue) * (1f + mk / 100f);
                // CENA SPRZEDAZY OD STANU (B2, 07.10): gdy gra dala swoje minimum 1 zl, bierzemy prawdziwy ulamek (wartosc ze stanem x mnoznik
                // ceny aktywnego modelu) i dopiero go mnozymy przez polke - "1 zl x polka" placilo za wrak tarczy wartej 2 zl 4-6 zl. Wylacznik SellPriceByCondition.
                bool byCond = __3 && SellByCondition.On;
                if (byCond && before <= 1) baseP = SellByCondition.Fraction(__instance, __0, __1, __2, __4, __5, __6);
                // E8/R (254, PLAN 8.5c): kon przy sprzedazy liczony raz - podstawa bez czynnika podazy gry (opis przy HorseSaleBase); horseOld = podstawa stara droga (do linii)
                float horseOld = -1f;
                if (__3 && item.ItemType == ItemObject.ItemTypeEnum.Horse && (_horseForce == 2 || (_horseForce == 0 && HorseSellOn)))
                {
                    float hb = HorseSaleBase(__instance, __0, __1, __2, __4, __5, __6);
                    if (hb >= 0f) { horseOld = baseP; baseP = hb; }
                }
                int np = (int)Math.Round(baseP * f);
                __result = np < 1 ? 1 : np;
                if (satK >= 0f && satShelf < shelfF && SellByCondition.InPlayerTransfer) PlayerSale430.NoteCut((long)Math.Round(baseP * shelfF * arms) - np);   // 430: tylko licznik linii doby
                int floorP = 0, capP = 0, bound = 0;
                // wpis 88 (audyt pkt 10): podloga zlomu (MinSellPercentOfValue) liczyla sie PRZED nami - mnoznik polki 0.25 sciagal ja do 1.25%
                if (__3 && Settings.Current.MinSellPercentOfValue > 0 && item.Value > 0)
                {
                    // B1 (07.10): podloga od WARTOSCI ZE STANEM - wrak (x0.1) ma podloge 0.2% wartosci nowej, legenda 10%; wylacznik: od czystej, jak w 127
                    int floor = Math.Max(1, (int)((byCond ? __0.ItemValue : item.Value) * Settings.Current.MinSellPercentOfValue / 100f));
                    // POKRETLA JEFFA 07.10 (recenzja; "zero darmowej kasy"): podloga nie placi wiecej, niz TA polka zada za TE
                    // sama sztuke (wartosc ze stanem x marza x ten sam mnoznik polki i surowcow, polka juz z ta sztuka) - inaczej
                    // "zmasakrowany" rupiec (cena x0.03) kupiony z zawalonej polki za ~0.8% wartosci szedl z powrotem za 2%
                    // (a przy dawnej podlodze 5% takze rupiecie x0.08 / x0.1). Wylacznik OneScrapFloor = false: jak w 126.
                    if (Settings.Current.OneScrapFloor && HistoricalPrices.On && Settings.Current.RetailFromWorth)
                    {
                        int ask = (int)Math.Round(Math.Max(1, __0.ItemValue) * (1f + mk / 100f) * f);
                        if (ask < floor) floor = Math.Max(1, ask);
                    }
                    floorP = floor;
                    if (__result < floor) { __result = floor; bound = 1; }
                }
                // B3 (decyzja Jeffa 07.10 "tak"): kupiec nie da za sztuke wiecej niz SellCapPercentOfNewAsk (10%) ceny, jaka TA polka zada za NOWA
                // sztuke tej jakosci - czyli nie wiecej, niz sam bierze za jej wrak; sufit wygrywa z podloga
                if (byCond)
                {
                    // 300b B (klucz PlayerRebuyCap): dla strony gracza zamiast sufitu 1/10 ksiega odkupu - nie wiecej, niz gracz zaplacil TU za gorsza sztuke tej rzeczy
                    // (po recenzji: sufit tylko partii gracza - to jego zakupy; partie rodu bez sufitu; MenPurse.SellPlayerSurplus zuzywa wpisy jak ekran handlu)
                    if (side && PlayerHaggle.RebuyOn) { capP = __1.IsMainParty ? RebuyLedger.Cap(st, __0) : 0; if (capP > 0 && __result > capP) { __result = capP; bound = 3; } }
                    else { capP = SellByCondition.Cap(__0, f, mk); if (capP > 0 && __result > capP) { __result = capP; bound = 2; } }
                }
                // 300b A5: bez arbitrazu - sprzedaz strony gracza najwyzej cena kupna tej sztuki przy f sprzedazy (<= f kupna) minus 1 zl
                int askP = 0;
                if (__3 && side && HistoricalPrices.On && Settings.Current.RetailFromWorth)
                {
                    askP = Math.Max(1, (int)Math.Round(Math.Max(1, __0.ItemValue) * (1f + mk / 100f) * f) - 1);
                    if (__result > askP) { __result = askP; bound = 4; }
                }
                // 430 (A6): kupiec nie placi graczowi za sztuke wiecej niz Player Sale Ceil Percent jej wartosci ze stanem (0 = bez pulapu); po wszystkich granicach,
                // podloga (2% wartosci) zawsze nizsza od pulapu
                int ceilP = 0;
                if (satK >= 0f)
                {
                    // 430-p: pulap maleje ze sztukami ku cenie bez premii niedoboru (polka najwyzej x1, te same surowce i podstawa); nie ponizej podlogi zlomu
                    ceilP = PlayerSale430.CeilAt(__0, Math.Max(1, (int)Math.Round(baseP * Math.Min(shelfF, 1f) * arms)), satK);
                    if (ceilP > 0 && floorP > 0 && ceilP < floorP) ceilP = floorP;
                    if (ceilP > 0 && __result > ceilP)
                    {
                        if (SellByCondition.InPlayerTransfer) PlayerSale430.NoteCeil(__result - ceilP);
                        __result = ceilP; bound = 5;
                    }
                }
                if (horseOld >= 0f && _horseForce == 0)   // E8/R (254): wycena sprzedazy konia nowa droga - ile dalaby stara (ta sama polka i podloga; konie bez sufitu) - tylko licznik
                {
                    int op = (int)Math.Round(horseOld * f);
                    if (op < 1) op = 1;
                    if (floorP > 0 && op < floorP) op = floorP;
                    System.Threading.Interlocked.Increment(ref _hsN); System.Threading.Interlocked.Add(ref _hsOld, op); System.Threading.Interlocked.Add(ref _hsNew, __result);
                }
                if (!_quiet) SellByCondition.Seen(__0, __3, __result, bound);   // ksiega skupu (tylko log); E8/R: proba kup-sprzedaj nie zostawia sladu w ksiedze

                // log: handel gracza, raz na godzine gry na koszyk i miejsce
                if (__1 == MobileParty.MainParty && !_quiet)   // E8/R: proba kup-sprzedaj (ProbeHorse) nie pisze linii handlu gracza
                {
                    string key = st.StringId + "|" + item.ItemType + "|" + TierOf(item) + "|" + (__3 ? "s" : "b");
                    int hour = (int)CampaignTime.Now.ToHours;
                    int last;
                    if (!_loggedHour.TryGetValue(key, out last) || last != hour)
                    {
                        _loggedHour[key] = hour;
                        Log.Info("PodazPopyt: " + st.Name + " " + item.ItemType + " t" + TierOf(item)
                                 + " (" + item.StringId + ") " + (__3 ? "SPRZEDAZ" : "KUPNO")
                                 + ": na polce " + s + PlayerMemo(st, item) + ", popyt " + d.ToString("0.0")
                                 + " -> polka x" + shelfF.ToString("0.00") + ", podstawa+surowce x" + arms.ToString("0.00")
                                 + " (podstawa " + (int)ArmsPricing.BaseOf(item) + ", surowce x" + ArmsPricing.MaterialIndex(st, item).ToString("0.00")
                                 + (ArmsPricing.IsUnique(item) ? ", UNIKAT" : "") + ") = x" + f.ToString("0.00")
                                 + " (" + before + " -> " + __result + ", wartosc " + item.Value
                                 + (__3 ? SellByCondition.Bounds(__0, floorP, capP, bound) : "")
                                 + (side ? PlayerHaggle.Explain(__instance, __0, __1, __2, __3, __4, __5, __6, askP) : "")
                                 + (satK >= 0f ? PlayerSale430.Explain(satK, satCap, satShelf < shelfF, ceilP, bound == 5) : "") + ").");
                    }
                }
            }
            catch { }
            finally { long dt = Cost174.EndDt(Cost174.SPrice, tc); if (dt > 0) DayProfile.PriceSample(dt); }   // E8/0 (242): probka ceny do wolajacego (tylko pomiar)
        }

        /// <summary>
        /// WYWOZ NADWYZKI (Jeff 04.10: "jak kupuja, to gdzie potem sprzedaja - nie znika
        /// 15% w prozni"). Nic nie znika: co dzien kupcy zabieraja TradePercent nadwyzki
        /// koszyka ponad popyt z zawalonej polki i wioza ja do NAJBLIZSZEJ osady (w zasiegu
        /// TradeRange), ktorej w tym koszyku brakuje. Osada docelowa PLACI osadzie zrodlowej;
        /// bez zlota nie kupuje. Gdy nikt w zasiegu nie potrzebuje - towar zostaje
        /// na polce i cena zostaje niska, az ktos kupi.
        /// sklad8-p (przeglad sklad8, uwaga 3; decyzja Jeffa 09.10 ok. 08:00 "jedna zasada dla wszystkich: kazda kupowana sztuka po swojej cenie
        /// z popytu i podazy, bez ukrytego rabatu hurtowego AI"): kupiec placi cene straganu zrodla sztuka po sztuce - cena (TownMarketData.GetPrice,
        /// jak gracz na straganie; z mnoznikiem polki, surowcami i stanem sztuki), zdjecie sztuki, cena nastepnej od nowa (ShelfBuy.Take). Dotad:
        /// jedna cena za cala partie stosu = wartosc x SupplyDemandTradePricePercent (50%) x mnoznik zawalonej polki zrodla (ustawienie usuniete).
        /// Wybor celu (arbitraz) bez zmian - i tak liczyl cene zrodla bez rabatu (srcIdx).
        /// </summary>
        /// <summary>E6/R3 (215): uprzaz na polkach miast i zamkow ze spisu DailyTradeCore (-1 = spisu tej doby nie bylo) - linia "Uprzaz (215)".</summary>
        internal static int HarnessOnShelves = -1;

        /// <summary>E6/R3 (215): najpierw wozy w drodze (TradeCarts - dostawy przed wywozem), potem wywoz, na koncu linia wozow - takze przy wylaczonym prawie
        /// podazy i popytu (oplacone wozy dojezdzaja). Wszystko w oknie MoneyLedger MTrade (zwroty zawroconych wozow).</summary>
        internal static void DailyTrade()
        {
            HarnessOnShelves = -1;
            // KS-R4 r4-kupcy H5: splata rachunkow kredytu kupcow KS-H (cel -> zrodlo, od najstarszego, ponad 0.5 x zapas kupcow; wojna - rachunek przepada) przed wozami kupcow
            try { KsFoodCredit.PayDaily(); } catch (Exception e) { Log.Error("KsFoodCredit.PayDaily", e); }
            try { TradeCarts.Arrivals(); } catch (Exception e) { Log.Error("TradeCarts.Arrivals", e); }
            // KS-R3 G1: kupcy zywnosci (KS-H) - dostawy i zakupy jedzenia PRZED wywozem broni; wlasna pozycja "Przeplywy osad" (MKsH) w oknie MTrade
            try { MoneyLedger.Mark(MoneyLedger.MTrade); } catch { }
            try { KsFoodCarts.Arrivals(); } catch (Exception e) { Log.Error("KsFoodCarts.Arrivals", e); }
            // r4-glodbunt: glod miast doby (KsHunger.Daily) i pan miasta placi za dowoz - nawias wokol zakupow KS-H (Before: doplata kasy glodnego miasta z kiesy pana,
            // After: kasa placi najpierw do swojego budzetu, pan reszte, niewydane wraca do pana od razu); klucze wylaczone - tylko pomiar/linia, zloto nie rusza
            try { KsLordFood.Before(); } catch (Exception e) { Log.Error("KsLordFood.Before", e); }
            try { KsFoodCarts.Daily(); } catch (Exception e) { Log.Error("KsFoodCarts.Daily", e); }
            try { KsLordFood.After(); } catch (Exception e) { Log.Error("KsLordFood.After", e); }
            try { MoneyLedger.Mark(MoneyLedger.MKsH); } catch { }
            int pc = DayProfile.Caller; DayProfile.Caller = DayProfile.CExport;   // E8/0 (242): wolajacy cen - wywoz kupcow (tylko pomiar)
            try { DailyTradeCore(); }
            finally { DayProfile.Caller = pc; try { TradeCarts.Flush(); } catch (Exception e) { Log.Error("TradeCarts.Flush", e); } try { KsFoodCarts.Flush(); } catch (Exception e) { Log.Error("KsFoodCarts.Flush", e); } }
            TradeExportMemo.Daily();   // E8/O3 (267): linia doby "Wywoz kupcow (E8/O3)" (sam log) - takze gdy wywozu nie bylo
        }

        private static void DailyTradeCore()
        {
            try
            {
                if (!Active) return;
                var c = Settings.Current;
                float share = MBMath.ClampFloat(c.SupplyDemandTradePercent, 0f, 100f) / 100f;
                if (share <= 0f) return;
                float range = Math.Max(1f, c.SupplyDemandTradeRange);
                bool carts = TradeCarts.On;   // E6/R3 (215): wywoz wozem - sztuki w drodze licza sie do polki celu, oblezone osady bez handlu
                bool exoticHome = c.ExoticMountsNeverVanish;   // r2-konie: wielblad, rydwan, slon, mamut tylko do celu, ktory je trzyma (MountLaw) - zostaja u zrodla
                int exoticHeld = 0;
                bool vsOff = UniqueSpoils.KeptOn617d();   // 617d: stal valyrianska poza hurtem kupcow
                int harness = 0;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();   // sklad8-p: czas wywozu (wyceny sztuka po sztuce) - tylko log

                // stan: osada -> koszyk -> sztuk; probka przedmiotu koszyka do liczenia popytu
                var places = new List<Settlement>();
                var stock = new Dictionary<Settlement, Dictionary<int, int>>();
                var sample = new Dictionary<int, ItemObject>();
                foreach (var st in Settlement.All)
                {
                    if (st == null || (!st.IsTown && !st.IsCastle) || st.ItemRoster == null || st.Town == null) continue;
                    places.Add(st);
                    var b = new Dictionary<int, int>();
                    var shelf = st.ItemRoster;
                    for (int i = 0; i < shelf.Count; i++)
                    {
                        var el = shelf.GetElementCopyAtIndex(i);
                        var it = el.EquipmentElement.Item;
                        if (el.Amount <= 0 || !Equipmentish(it)) continue;
                        // 617d (at-279: klingi rodowe 617c w wozach kupcow): stal valyrianska nie jest towarem hurtu - kupcy jej nie wywoza (klucz Valyrian House Blades Kept)
                        if (vsOff && ValyrianBlades.Is(it)) continue;
                        int k = (int)it.ItemType * 10 + TierOf(it);
                        int n; b.TryGetValue(k, out n); b[k] = n + el.Amount;
                        if (!sample.ContainsKey(k)) sample[k] = it;
                        if (it.ItemType == ItemObject.ItemTypeEnum.HorseHarness) harness += el.Amount;   // E6/R3 (215): spis uprzezy na polkach (linia "Uprzaz")
                    }
                    stock[st] = b;
                }
                HarnessOnShelves = harness;

                int moved = 0, deals = 0, stuck = 0, held = 0, tradeEvals = 0; long paid = 0;   // 138c: held - czesc stuck wstrzymana rezerwa kramu (ShopReserve), nie brakiem odbiorcy
                // 171 C8 (Z6): zamek nie jest targiem broni - kupcy nie wioza tam broni natychmiast, bez drogi; zaloga zamku zamawia w miescie
                // (GarrisonCarts). Zamek zostaje ZRODLEM: jego zapas ponad popyt kupcy wywoza do miast
                bool noCastles = GarrisonCarts.On;
                bool exportPhys = ExportPhysical;   // 138c: klucz raz na wywoz doby - ta sama wartosc do DstShelf, TradeExportMemo.Begin i linii doby (NoteDay)
                // E8/O3 (267): cele w zasiegu kazdego zrodla z pamieci z kluczem, popyt i mnoznik ceny raz na osade w koszyku (TradeExportMemo.cs);
                // fast = false (TradeExportFast wylaczony albo potkniecie) - ponizej dokladnie kod sprzed paczki
                bool fast = TradeExportMemo.Begin(places, stock, range, exportPhys);
                foreach (var kv in sample)
                {
                    int key = kv.Key; var probe = kv.Value;
                    int si = -1;   // E8/O3: indeks zrodla w spisie places
                    if (fast) TradeExportMemo.Bucket(probe);
                    // recenzja 171: tylko bron i zbroje - konie i rzedy kupcy woza do zamkow jak dotad (zaloga ich nie zamawia, gracz kupuje je na polce zamku)
                    bool noCastlesHere = noCastles && !MenPurse.HorseKind(probe);
                    foreach (var src in places)
                    {
                        si++;
                        int have; stock[src].TryGetValue(key, out have);
                        if (have <= 0) continue;
                        if (carts && src.IsUnderSiege) continue;   // E6/R3 (215): z oblezonej osady woz nie wyjedzie
                        float srcD = fast ? TradeExportMemo.SrcDemand(si, src, probe) : Demand(src, probe);   // E8/O3: popyt zrodla z pamieci koszyka
                        float surplus = have - srcD;
                        if (surplus <= 0f) continue;
                        int toShip = (int)Math.Ceiling(surplus * share);
                        // 299b: mnoznik polki zrodla (strona kupna, bez + 1) przez pamiec koszyka w granicy rownowagi; nadwyzka i toShip - polka fizyczna
                        float srcDem = fast ? srcD : Demand(src, probe);
                        // 138c po recenzji: zrodlo z pamieci takze przy kluczu TradeExportPhysicalShelf - decyzja liczy z tej samej polki, z ktorej kupiec placi (GetPrice -> Factor)
                        float srcFactor = (float)Math.Pow((srcDem + 1f) / (ShelfMemory.Eff(src, probe, have, srcDem) + 1f), MBMath.ClampFloat(c.SupplyDemandElasticity, 0.05f, 2f));
                        srcFactor = MBMath.ClampFloat(srcFactor, MBMath.ClampFloat(c.SupplyDemandMinFactor, 0.01f, 1f), 1f);
                        var srcPos = src.GetPosition2D;
                        var poor = new HashSet<Settlement>();   // odbiorcy bez zlota - do konca tego przebiegu
                        while (toShip > 0)
                        {
                            // ARBITRAZ (docs/MODEL-MATERIALOW.md): kupiec wiezie tam, gdzie zarobi najwiecej -
                            // cena w celu (polka po dostawie x podstawa x surowce) minus cena u zrodla minus
                            // koszt drogi (TradeTransportPercentPer100 wartosci na 100 jednostek mapy);
                            // brak w celu to nie warunek, tylko powod, dla ktorego tam drozej
                            Settlement best = null; float bestProfit = 0f; int bestCap = 0; float bestDist = 0f;
                            float elast = MBMath.ClampFloat(c.SupplyDemandElasticity, 0.05f, 2f);
                            float srcIdx = fast ? 0f : srcFactor * ArmsPricing.Multiplier(src, probe);   // E8/O3: przy pamieci liczy go PickStart
                            float perDist = Math.Max(0f, c.TradeTransportPercentPer100) / 100f / 100f;
                            // E8/O3 (267): pk 1 - cel wybrany nowa droga (petla ponizej nie biegnie), pk 2 - probka R9 (co 64. wybor: obie drogi, PickEnd
                            // porownuje i zostawia wynik starej), pk 0 - stara droga. Petla starej drogi bez zmian
                            int pk = fast ? TradeExportMemo.PickStart(si, src, probe, key, noCastlesHere, carts, poor, c, elast, srcFactor, perDist, out srcIdx) : 0;
                            if (pk != 1)
                            foreach (var dst in places)
                            {
                                if (dst == src || poor.Contains(dst)) continue;
                                if (noCastlesHere && dst.IsCastle) continue;
                                if (carts && dst.IsUnderSiege) continue;   // E6/R3 (215): do oblezonej osady woz nie wjedzie
                                float dist = srcPos.Distance(dst.GetPosition2D);
                                if (dist > range) continue;
                                int dh; stock[dst].TryGetValue(key, out dh);
                                if (carts) dh += TradeCarts.Incoming(dst, key);   // E6/R3 (215): towar w drodze do celu jak na jego polce (wiesc z drogi)
                                float dd = Demand(dst, probe);
                                float dstShelf = DstShelf(dst, probe, dd, dh, elast, MBMath.ClampFloat(c.SupplyDemandMinFactor, 0.01f, 1f), Math.Max(1f, c.SupplyDemandMaxFactor), exportPhys);   // 299b: przez pamiec polki; 138c: z kluczem - polka fizyczna
                                float profit = dstShelf * ArmsPricing.Multiplier(dst, probe) - srcIdx - perDist * dist;
                                if (profit <= bestProfit) continue;
                                best = dst; bestProfit = profit; bestCap = Math.Max(1, (int)Math.Ceiling(dd) - dh); bestDist = dist;
                            }
                            if (pk != 0) TradeExportMemo.PickEnd(pk, src, probe, srcIdx, ref best, ref bestProfit, ref bestCap, ref bestDist);   // E8/O3
                            if (best == null) { stuck += toShip; break; }
                            // przenosimy sztuki koszyka ze zrodla (od konca polki), placi odbiorca
                            int want = Math.Min(toShip, bestCap);
                            // 174b.4: wywoz kupcow to tez hurt - z polki MIASTA-zrodla nie zabiera ostatniej sztuki pasma zbroi (rezerwa kramu)
                            int resFree = ShopReserve.FreeBand(src, probe.ItemType, TierOf(probe));
                            if (resFree <= 0) { stuck += toShip; held += toShip; break; }
                            want = Math.Min(want, resFree);
                            int got = 0;
                            long paid0 = paid;   // E8/O3: zloto tej transakcji do probki (sam licznik)
                            var shelf = src.ItemRoster;
                            var market = src;   // zrodlo do wyceny (zmienna lokalna dla lambdy)
                            for (int i = shelf.Count - 1; i >= 0 && got < want; i--)
                            {
                                var el = shelf.GetElementCopyAtIndex(i);
                                var it = el.EquipmentElement.Item;
                                if (el.Amount <= 0 || it == null || (int)it.ItemType * 10 + TierOf(it) != key) continue;
                                if (vsOff && ValyrianBlades.Is(it)) continue;   // 617d: stal valyrianska nie jedzie wozem kupcow
                                // r2-konie (PLAN 6.9): koszyk "kon tieru t" niosl wielblady Qarthu do miast, ktore ich nie trzymaja - tam LegendaryLaw kasowal je z polki;
                                // teraz sztuka egzotyczna jedzie tylko do celu, ktory ja trzyma, inaczej zostaje na polce zrodla (ten sam warunek co SweepMarkets)
                                if (exoticHome && it.ItemType == ItemObject.ItemTypeEnum.Horse && MountLaw.IsExotic(it) && !MountLaw.AllowedForSettlement(best, it)) { exoticHeld += el.Amount; continue; }
                                // sklad8-p (uwaga 3, ceny hurtu Jeffa 09.10 08:00): kazda sztuka po cenie straganu zrodla, liczonej od nowa po zdjeciu poprzedniej
                                // (ShelfBuy.Take - jak gra w SellItemsAction); sztuka tylko, gdy odbiorce stac na nia z reszty kasy. Stan sztuki w cenie (wartosc
                                // ze stanem - ItemValue - jak B4). Dotad: wartosc x 50% x mnoznik zawalonej polki, jedna cena za n sztuk stosu.
                                // B-2: odbiorca-ZAMEK placi tylko z nadwyzki kasy ponad zapas kupcow (CastlePurse.Spendable; miasto - cala kasa jak dotad)
                                var eel = el.EquipmentElement;
                                int cost, first, last;
                                int n = ShelfBuy.Take(shelf, eel, Math.Min(want - got, el.Amount), CastlePurse.Spendable(best.Town),
                                                      () => market.Town.MarketData.GetPrice(eel, null, false, market.Party), out cost, out first, out last, 0, false);
                                if (n <= 0) break;   // odbiorcy nie stac na kolejna sztuke (jak dotad przy afford <= 0)
                                tradeEvals += n;
                                // E6/R3 (215): sztuka zdjeta z polki zrodla (ShelfBuy.Take) jedzie wozem - na polke celu po czasie drogi (TradeCarts.Arrivals);
                                // przy wylaczonym ArmsTradeByCart - od razu, jak dotad. Cel placi przy zakupie (bez zmian)
                                if (carts) TradeCarts.Ship(src, best, eel, n, cost, bestDist);
                                else
                                {
                                    best.ItemRoster.AddToCounts(eel, n);
                                    Measure174b.NoteArrival(best, it, n, Measure174b.ArrTrade);   // 174b.0 M1: nowa sztuka na polce (tylko licznik)
                                }
                                best.Town.ChangeGold(-cost);
                                src.Town.ChangeGold(cost);
                                try { TownFolk.OnTownCoin(best, -cost, TownFolk.BOurs); } catch { }   // E5/0 (195): zakup kasy odbiorcy - czesc ponizej zapasu kupcow (tylko licznik)
                                got += n; paid += cost;
                            }
                            if (pk == 2) TradeExportMemo.SampleDeal(got, paid - paid0);   // E8/O3: sztuki i zloto po wyborze policzonym obiema drogami (sam licznik)
                            if (got <= 0) { poor.Add(best); continue; }   // biedny odbiorca - pomijamy go dzis
                            int sh; stock[src].TryGetValue(key, out sh); stock[src][key] = sh - got;
                            // E6/R3: przy wozach sztuki sa juz w TradeCarts.Incoming celu (doliczane przy wyborze) - polka celu bez zmian, inaczej liczone dwa razy
                            if (!carts) { int dh2; stock[best].TryGetValue(key, out dh2); stock[best][key] = dh2 + got; }
                            toShip -= got; moved += got; deals++;
                        }
                    }
                }
                TradeExportMemo.NoteDay(places.Count, range, moved, deals, paid, stuck, held, exportPhys, tradeEvals,
                                        (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);   // E8/O3 (267): liczby wywozu do linii doby (sam licznik)
                if (moved > 0 || stuck > 0)
                    Log.Info("PodazPopyt: kupcy wywiezli " + moved + " szt. nadwyzki uzbrojenia w " + deals + " transakcjach miedzy osadami (zaplacone "
                             + paid + " zlota, kazda sztuka po cenie straganu zrodla - wycen " + tradeEvals + ", czas wywozu "
                             + ((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                             + " ms); " + stuck + " szt. bez odbiorcy w zasiegu " + (int)range + " - zostaja na polkach" + TradeCarts.Brief()
                             + (exoticHome && exoticHeld > 0 ? "; egzotyczne wierzchowce zatrzymane u zrodla (cel ich nie trzyma, r2-konie) " + exoticHeld + " szt.-prob" : "") + ".");
            }
            catch (Exception e) { Log.Error("SupplyDemand.DailyTrade", e); }
        }

        internal static void ApplyAll(Harmony h)
        {
            try
            {
                int patched = 0;
                var seen = new HashSet<Type>();
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type[] types;
                    try { types = asm.GetTypes(); } catch { continue; }
                    foreach (var t in types)
                    {
                        try
                        {
                            if (t == null || t.IsAbstract || !typeof(TradeItemPriceFactorModel).IsAssignableFrom(t)) continue;
                            var m = t.GetMethod("GetPrice", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                            if (m == null || m.DeclaringType != t || seen.Contains(t)) continue;
                            seen.Add(t);
                            // Priority.Last i rejestracja PO MarketGlut - biegniemy po nim (MarketGlut milczy, gdy dzialamy)
                            h.Patch(m, prefix: new HarmonyMethod(typeof(SupplyDemand), "PricePrefix") { priority = Priority.First },
                                       postfix: new HarmonyMethod(typeof(SupplyDemand), "PricePostfix") { priority = Priority.Last },
                                       finalizer: new HarmonyMethod(typeof(SupplyDemand), "PriceFinalizer"));
                            patched++;
                        }
                        catch { }
                    }
                }
                Log.Info("PodazPopyt: prawo podazy i popytu dla uzbrojenia " + (Active ? "CZYNNE" : "wylaczone w MCM")
                         + " (" + patched + " modeli cen).");
            }
            catch (Exception e) { Log.Error("SupplyDemand.ApplyAll", e); }
        }
    }
}
