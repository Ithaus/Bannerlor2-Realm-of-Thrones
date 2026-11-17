using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// 177-2 STAL VALYRIANSKA - SKONCZONY ZASOB (Jeff 09.10, decyzja 24a; projekt docs/PROJEKT-177-STAL-VALYRIANSKA-2026-10-09.md rozdz. 4
    /// i "Krytyka i odpowiedzi"). Prawdziwa stal valyrianska jest tylko w istniejacych klingach ROT; nikt nie robi nowej.
    ///  1. SPIS: 29 wzorow (19 nazwanych + 10 seryjnych "Valyrian Steel Sword"; bez Euron's Axe - ani ksiazki, ani ROT nie nazywaja go
    ///     valyrianskim, krytyka pkt 27). MIARA stali z klingi, nie z typu (krytyka pkt 18): miecz dwureczny z klinga co najmniej
    ///     ValyrianGreatswordMinCm (105 cm) = 2 miary - Lod 140.3, Heartsbane 114.5, Blackfyre 111, Brightroar (oba) 108; reszta 1 miara
    ///     (Longclaw 103 - poltorak, Despair 100, Orphanmaker 96.9, Nightfall 92, type 8 89.7 - ta sama klinga co type 2-4).
    ///  2. REJESTR (ile sztuk kazdego wzoru jest w swiecie): stan startowy ROT, liczony RAZ z szablonow postaci (BasicCharacterObject.
    ///     _equipmentRoster, zestaw bojowy i cywilny) - kazdy bohater zywy, nieaktywny albo zmarly PO starcie kampanii, ktorego szablon
    ///     niesie klinge; szablon wspolny (wedrowiec odrodzony z tego samego wzoru) liczy sie raz. Nazwana legenda - najwyzej JEDNA
    ///     (Vigilance: ROT dal jeden szablon trzem Hightowerom - Jeff 30.08 "jedna na swiecie"; krytyka pkt 19). Odczyt PRZED
    ///     LegendaryLaw.SweepTemplates (ta podmienia klingi w szablonach w pamieci sesji). Rejestr w zapisie (SaveText, klucz
    ///     arm_vs_registry, wlasny try); zmienia go tylko przekucie w Qohorze (177-3).
    ///  3. STRAZNIK (codziennie, po czystce magazynow AI): kazda sztuka w swiecie - bohaterowie (zestaw bojowy, cywilny i ukrycia; recenzja 177:
    ///     rod gracza - kazdy slot to osobna sztuka, bohater spoza rodu gracza - najwiecej w jednym zestawie, bo szablon ROT powtarza klinge
    ///     w zestawie cywilnym; Pieces), tabory, targi, schowki gracza, magazyny DTE (gracza i AI), magazyn wojenny Spoils, u mistrzow Qohoru.
    ///     Ponad rejestr = kopia z niczego (dowolne zrodlo) -> zwykly odpowiednik (LegendaryLaw.ReplacementFor: liczba sztuk ta sama, stal
    ///     zwykla), linia "Z NICZEGO"; zostaja najpierw: u mistrzow Qohoru (przyjete po straznika - GuardNow), wlasciciel ze stanu startowego,
    ///     inni bohaterowie, rzeczy gracza (z magazynem wojennym), tabory, polki, magazyny DTE AI. Ponizej rejestru = UBYTEK -> ERROR w logu
    ///     (bramka testu; krytyka pkt 20). Klinga w magazynie DTE partii AI idzie do wodza partii (zaklada), bez wodza - na polke miasta
    ///     najblizszego partii (krytyka pkt 3-4: wlasciciela szukamy przez UniqueLaw.FindParty).
    ///  4. PIERWSZE WCZYTANIE Z 177 (nowa kampania albo zapis Jeffa; znacznik arm_vs_mark): przy pierwszym spisie dobowym (magazyn DTE
    ///     gracza DTE odtwarza dopiero po sesji) klingi brakujace wobec stanu startowego wracaja: najpierw z poleglych (do dziedzica), potem
    ///     odtworzone u wlasciciela ze stanu startowego albo jego dziedzica (klingi zgubione przez dawne bledy - Truth u zywego Tregara,
    ///     Longclaw u Jona; krytyka pkt 16 i 19). Zgubiony klucz rejestru przy obecnym znaczniku = bezpieczny domysl: rejestr = wiecej
    ///     z (stan startowy, obecny stan) - niczego nie zamieniamy (krytyka pkt 6).
    ///  5. Przetop VS zablokowany w zwyklej kuzni (ValyrianNoSmelt): lista Smelt bez VS, prefiks DoSmelting (Priority.First) "Only the
    ///     masters of Qohor can work Valyrian steel."; SmeltTab.DoSmeltingPostfix nie odkrywa czesci VS (krytyka pkt 5). Wylaczone - przetop
    ///     niszczy klinge i rejestr maleje (recenzja 177; postfiks DoSmelting liczy sztuki w taborze przed i po).
    ///  6. Kopie z niczego zamkniete u zrodla: karawana posilkow DTE (GetRandomGearItems -> zamienniki), nagroda turniejowa (postfiks
    ///     FightTournamentGame.GetTournamentPrize - TournamentsXPanded bierze nagrode bez filtra NotMerchandise; krytyka pkt 2 i 23).
    /// </summary>
    internal static partial class ValyrianBlades
    {
        private static readonly string[] Named = {
            "ice_sword", "longclaw_sword", "brightroar", "brightroar2", "blackfyre", "heartsbane", "nightfall", "whyt_sword", "assist_sword",
            "oathkeeper_sword", "ww2_sword", "darksister", "lady_forlorn2", "lady_forlorn", "lamentation", "red_rain", "vigilance_sword", "truth",
            "celtigar_axe"
        };
        private static readonly string[] Serial = {
            "koa_sword_tier_5", "val_steel_sword_2", "val_steel_sword_3", "val_steel_sword_4", "val_steel_sword_5", "val_steel_sword_6",
            "val_steel_sword_7", "val_steel_sword_8", "val_steel_sword_blue", "val_steel_sword_red"
        };
        private static readonly HashSet<string> NamedSet = new HashSet<string>(Named);
        private static readonly HashSet<string> AllSet = new HashSet<string>(Named.Concat(Serial));

        // wariant B 177-2 (QohorMasters.Own): miecze wykute przez mistrzow Qohoru wedlug projektu gracza - id wyrobu kuzni (crafted_item_N), zawsze
        // 1 miara i 1 sztuka w rejestrze; lista w zapisie rejestru (czesc 4). Jedna definicja "to jest VS" - spis, straznik, przetop, cena, unikat.
        private static readonly HashSet<string> _own = new HashSet<string>();
        internal static int OwnCount { get { return _own.Count; } }
        internal static bool IsOwn(string id) { return id != null && _own.Contains(id); }

        internal static IEnumerable<string> AllIds { get { return Named.Concat(Serial).Concat(_own.ToList()); } }
        internal static IEnumerable<string> SerialIds { get { return Serial; } }
        internal static bool IsId(string id) { return id != null && (AllSet.Contains(id) || _own.Contains(id)); }

        /// <summary>Wariant B: nowy miecz wlasnego projektu gracza - id do spisu (wlasciciel ze "stanu startowego" = gracz); rejestr +1 robi RegistryMove.</summary>
        internal static void AddOwn(string id, string ownerHeroId, int grams = 0)
        {
            if (string.IsNullOrEmpty(id)) return;
            _own.Add(id);
            _measure.Clear();
            if (grams > 0) _gram[id] = grams;   // 563c: gramy stali klingi (kucie ze sztab, Qohor) - bilans liczy ten zapis
            if (!string.IsNullOrEmpty(ownerHeroId)) _owner[id] = ownerHeroId;
            if (_reg != null && !_reg.ContainsKey(id)) _reg[id] = 0;
        }

        // ------------------------------------------------------------ 563c: masa stali wzoru (gramy)
        private static readonly Dictionary<string, int> _gram = new Dictionary<string, int>();   // id -> g (zapis rejestru, czwarte pole rekordu)
        private static readonly HashSet<string> _gramDiffLogged = new HashSet<string>();

        /// <summary>563c: gramy stali valyrianskiej wzoru - zapisane (pierwszy odczyt w kampanii), inaczej masa klingi z gry (BladeG); bez klingi - miary x 800 g.</summary>
        internal static int SteelG(string id)
        {
            int g;
            if (id != null && _gram.TryGetValue(id, out g) && g > 0) return g;
            var it = Item(id);
            g = BladeG(it != null ? it.WeaponDesign : null);
            if (g <= 0)
            {
                g = MeasureG * Math.Max(1, Measures(it));
                if (_gramDiffLogged.Add("?" + id))
                    Log.Info("Stal valyrianska 563c: wzor " + id + (it == null ? " nie istnieje w grze" : " bez klingi w projekcie") + " - masa przyjeta " + g + " g (miary x " + MeasureG + ").");
            }
            if (IsId(id)) _gram[id] = g;
            return g;
        }

        /// <summary>563c: baza klng w gramach - rejestr x gramy wzoru.</summary>
        internal static int BaseGrams()
        {
            int g = 0;
            if (_reg == null) return 0;
            foreach (var kv in _reg) if (kv.Value > 0) g += kv.Value * SteelG(kv.Key);
            return g;
        }

        /// <summary>563c: linia startu - gramy wzorow (nazwane i seryjne; wlasne zbiorczo); zapis rozny od gry - raz na wzor w sesji.</summary>
        private static string GramsLine()
        {
            var parts = new List<string>();
            foreach (var id in Named.Concat(Serial))
            {
                int g = SteelG(id);
                var it = Item(id);
                int live = BladeG(it != null ? it.WeaponDesign : null);
                parts.Add(id + " " + g);
                if (live > 0 && live != g && _gramDiffLogged.Add(id))
                    Log.Info("Stal valyrianska 563c: masa wzoru " + id + ": zapis " + g + " g, gra " + live + " g - bilans liczy zapis.");
            }
            int own = 0;
            foreach (var id in _own) own += Registered(id) * SteelG(id);
            return string.Join(", ", parts.ToArray()) + "; wlasne projekty " + _own.Count + " (w rejestrze " + own + " g)";
        }
        internal static bool Is(ItemObject it) { return it != null && IsId(it.StringId); }
        internal static bool IsNamed(string id) { return id != null && NamedSet.Contains(id); }

        // ------------------------------------------------------------ miara
        private static readonly Dictionary<ItemObject, int> _measure = new Dictionary<ItemObject, int>();

        /// <summary>Dlugosc klingi w cm (WeaponDesign, kawalek Blade, ze skala); 0 - brak projektu.</summary>
        internal static float BladeCm(ItemObject it)
        {
            try
            {
                var d = it != null ? it.WeaponDesign : null;
                if (d == null || d.UsedPieces == null) return 0f;
                foreach (var el in d.UsedPieces)
                    if (el != null && el.CraftingPiece != null && el.CraftingPiece.PieceType == CraftingPiece.PieceTypes.Blade)
                        return el.ScaledLength * 100f;
            }
            catch { }
            return 0f;
        }

        /// <summary>Ile stali niesie klinga: 2 = wielki miecz dwureczny (klinga >= ValyrianGreatswordMinCm), 1 = reszta; 0 - nie VS.</summary>
        internal static int Measures(ItemObject it)
        {
            if (!Is(it)) return 0;
            if (_own.Contains(it.StringId)) return 1;   // wariant B: wlasny projekt - zawsze 1 miara (wejscie 1 miary, klinga ponizej progu)
            int m;
            if (_measure.TryGetValue(it, out m)) return m;
            float min = Settings.Current != null ? Settings.Current.ValyrianGreatswordMinCm : 105f;
            m = it.ItemType == ItemObject.ItemTypeEnum.TwoHandedWeapon && BladeCm(it) >= min ? 2 : 1;
            _measure[it] = m;
            return m;
        }

        internal static ItemObject Item(string id)
        {
            try { return id != null ? MBObjectManager.Instance.GetObject<ItemObject>(id) : null; } catch { return null; }
        }

        // ------------------------------------------------------------ rejestr i zapis
        private static Dictionary<string, int> _reg;                                         // null = brak (pierwsze wczytanie z 177 / zgubiony klucz)
        private static Dictionary<string, string> _owner = new Dictionary<string, string>();  // id -> StringId wlasciciela ze stanu startowego
        private static bool _markLoaded, _recoverPending, _guardOffLogged;
        private static Dictionary<string, int> _tplCount;                                    // sesja: szablony z klinga (przed SweepTemplates)
        private static Dictionary<string, List<Hero>> _tplHeroes;
        private static Dictionary<string, string> _where = new Dictionary<string, string>();  // ostatni spis: id -> gdzie
        private static Dictionary<string, int> _lastCount = new Dictionary<string, int>();
        private static readonly HashSet<string> _lossLogged = new HashSet<string>();
        private static string _lastSummary = "";
        private static int _stumbles;

        internal static void Reset()
        {
            _reg = null; _owner = new Dictionary<string, string>(); _markLoaded = false; _recoverPending = false; _guardOffLogged = false; _smeltId = null;
            _tplCount = null; _tplHeroes = null; _where = new Dictionary<string, string>(); _lastCount = new Dictionary<string, int>();
            _lossLogged.Clear(); _lastSummary = ""; _stumbles = 0; _measure.Clear(); _own.Clear(); _dteGone = 0; _dteWeapon = 0; _dteOther = 0; _prizeSwaps = 0; _smeltBlocked = 0;
            _gram.Clear(); _gramDiffLogged.Clear();   // 563c
            ResetIngots();   // 563: sztaby, bilans, projektant
            ResetHouse617();   // 617c: znacznik klng rodowych
        }

        /// <summary>"v1|R|id:liczba:wlasciciel:gramy;..." (R = odzysk po pierwszym wczytaniu jeszcze czeka; gramy - 563c, starszy zapis bez pola). Pusto - rejestru brak.</summary>
        internal static string Export()
        {
            if (_reg == null) return "";
            var sb = new StringBuilder("v1|").Append(_recoverPending ? "R" : "-").Append('|');
            foreach (var kv in _reg)
            {
                string o; _owner.TryGetValue(kv.Key, out o);
                sb.Append(kv.Key).Append(':').Append(kv.Value.ToString(CultureInfo.InvariantCulture)).Append(':').Append(o ?? "")
                  .Append(':').Append(SteelG(kv.Key).ToString(CultureInfo.InvariantCulture)).Append(';');
            }
            if (_own.Count > 0) sb.Append('|').Append(string.Join(",", _own.ToArray()));   // wariant B: czesc 4 - wlasne projekty gracza
            return sb.ToString();
        }

        internal static void Import(string s)
        {
            _reg = null; _owner = new Dictionary<string, string>(); _recoverPending = false; _gram.Clear();
            if (string.IsNullOrEmpty(s) || !s.StartsWith("v1|")) return;
            var parts = s.Split('|');
            if (parts.Length < 3) return;
            _recoverPending = parts[1] == "R";
            _own.Clear();
            if (parts.Length > 3) foreach (var id in parts[3].Split(',')) if (id.Length > 0) _own.Add(id);   // wariant B: najpierw lista wlasnych (IsId ponizej)
            var reg = new Dictionary<string, int>();
            foreach (var rec in parts[2].Split(';'))
            {
                if (rec.Length == 0) continue;
                var f = rec.Split(':');
                if (f.Length < 2 || !IsId(f[0])) continue;
                int n; if (!int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) continue;
                reg[f[0]] = Math.Max(0, n);
                if (f.Length > 2 && f[2].Length > 0) _owner[f[0]] = f[2];
                int g; if (f.Length > 3 && int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out g) && g > 0) _gram[f[0]] = g;   // 563c
            }
            foreach (var id in AllIds) if (!reg.ContainsKey(id)) reg[id] = IsOwn(id) ? 1 : 0;   // wariant B: wlasny projekt - zawsze jedna sztuka
            _reg = reg;
        }

        internal static string ExportMark() { return _reg != null ? "1" : ""; }
        internal static void ImportMark(string s) { _markLoaded = s == "1"; }

        /// <summary>Wlasciciel klingi ze stanu startowego (StringId bohatera) - Qohor (177-3): czy klinga jest "obca" dla rodu.</summary>
        internal static Hero StartOwner(string id)
        {
            string o;
            if (id == null || !_owner.TryGetValue(id, out o) || string.IsNullOrEmpty(o)) return null;
            return FindHero(o);
        }

        internal static Hero FindHero(string stringId)
        {
            if (string.IsNullOrEmpty(stringId)) return null;
            try
            {
                foreach (var h in Hero.AllAliveHeroes) if (h != null && h.StringId == stringId) return h;
                foreach (var h in Hero.DeadOrDisabledHeroes) if (h != null && h.StringId == stringId) return h;
            }
            catch { }
            return null;
        }

        /// <summary>616a (UniqueCensus): klingi wedlug ostatniego spisu i suma rejestru (linia "Unikaty (spis)": VS a/b).</summary>
        internal static int LastCensusTotal { get { return _lastCount.Values.Sum(); } }
        internal static int RegistryTotal { get { return _reg != null ? _reg.Values.Sum() : 0; } }
        internal static bool HasRegistry { get { return _reg != null; } }
        /// <summary>616a: wzory rejestru bez wlasnych projektow gracza (kontrola zgodnosci z UniqueCanon).</summary>
        internal static IEnumerable<string> BaseIds { get { return Named.Concat(Serial); } }

        internal static int Registered(string id) { int n; return _reg != null && id != null && _reg.TryGetValue(id, out n) ? n : 0; }

        /// <summary>Przekucie w Qohorze (177-3): z rejestru schodzi wejscie, dochodzi wynik - stal ani nie przybywa, ani nie ubywa (miary).</summary>
        internal static void RegistryMove(IEnumerable<string> from, IEnumerable<string> to)
        {
            if (_reg == null) return;
            foreach (var id in from) if (IsId(id)) { int n; _reg.TryGetValue(id, out n); _reg[id] = Math.Max(0, n - 1); }
            foreach (var id in to) if (IsId(id)) { int n; _reg.TryGetValue(id, out n); _reg[id] = n + 1; }
        }

        internal static int BaseMeasures()
        {
            int m = 0;
            if (_reg == null) return 0;
            foreach (var kv in _reg) m += kv.Value * Measures(Item(kv.Key));
            return m;
        }

        // ------------------------------------------------------------ szablony (PRZED LegendaryLaw.SweepTemplates)
        private static readonly FieldInfo FRoster = AccessTools.Field(typeof(BasicCharacterObject), "_equipmentRoster");

        /// <summary>Kto ma klinge w szablonie (stan startowy ROT). Bohaterowie zywi, nieaktywni i zmarli PO starcie kampanii (zmarli przed
        /// startem ROT - nie). Szablon wspolny liczy sie raz.</summary>
        internal static void CaptureTemplates()
        {
            _tplCount = new Dictionary<string, int>(); _tplHeroes = new Dictionary<string, List<Hero>>();
            try
            {
                if (FRoster == null) { Log.Info("Stal valyrianska: brak pola BasicCharacterObject._equipmentRoster - stanu startowego nie odczytam."); return; }
                double start = 0;
                try { start = Campaign.Current.Models.CampaignTimeModel.CampaignStartTime.ToDays; } catch { }
                var seenRoster = new HashSet<object>();
                var heroes = new List<Hero>();
                foreach (var h in Hero.AllAliveHeroes) if (h != null) heroes.Add(h);
                foreach (var h in Hero.DeadOrDisabledHeroes) if (h != null) heroes.Add(h);
                foreach (var h in heroes)
                {
                    if (h.IsDead)
                    {
                        double dd = h.DeathDay.ToDays;
                        if (dd < start - 0.5 || dd > 1e9) continue;   // martwy od startu ROT (albo bez daty)
                    }
                    var ro = h.CharacterObject != null ? FRoster.GetValue(h.CharacterObject) as MBEquipmentRoster : null;
                    if (ro == null) continue;
                    // poprawka recenzji 177: sztuk na szablon = najwiecej w JEDNYM zestawie (ta sama regula co spis bohatera spoza rodu gracza -
                    // zestaw cywilny i ukrycia powtarza bojowy; dwie klingi w dwoch slotach jednego zestawu to dwie sztuki)
                    var ids = new Dictionary<string, int>();
                    foreach (var eq in ro.AllEquipments)
                    {
                        if (eq == null) continue;
                        var inSet = new Dictionary<string, int>();
                        for (int s = 0; s <= (int)EquipmentIndex.ExtraWeaponSlot; s++)
                        {
                            var it = eq[(EquipmentIndex)s].Item;
                            if (!Is(it)) continue;
                            int c; inSet.TryGetValue(it.StringId, out c); inSet[it.StringId] = c + 1;
                        }
                        foreach (var kv in inSet) { int was; if (!ids.TryGetValue(kv.Key, out was) || kv.Value > was) ids[kv.Key] = kv.Value; }
                    }
                    if (ids.Count == 0) continue;
                    bool firstRoster = seenRoster.Add(ro);
                    foreach (var kv in ids)
                    {
                        List<Hero> l; if (!_tplHeroes.TryGetValue(kv.Key, out l)) _tplHeroes[kv.Key] = l = new List<Hero>();
                        l.Add(h);
                        if (firstRoster) { int n; _tplCount.TryGetValue(kv.Key, out n); _tplCount[kv.Key] = n + kv.Value; }
                    }
                }
            }
            catch (Exception e) { Log.Error("ValyrianBlades.CaptureTemplates", e); }
        }

        private static Dictionary<string, int> TemplateRegistry()
        {
            var reg = new Dictionary<string, int>();
            foreach (var id in AllIds)
            {
                int n = 0;
                if (_tplCount != null) _tplCount.TryGetValue(id, out n);
                reg[id] = IsOwn(id) ? 1 : IsNamed(id) ? Math.Min(1, n) : n;   // wariant B: wlasny projekt nie ma szablonu - jedna sztuka
            }
            return reg;
        }

        /// <summary>Wlasciciel nazwanej klingi ze stanu startowego: zywy posiadacz szablonu, ktory ja nosi i jest glowa rodu; potem nosi;
        /// potem glowa rodu; potem pierwszy zywy; potem pierwszy.</summary>
        private static string ChooseOwner(string id)
        {
            List<Hero> l;
            if (_tplHeroes == null || !_tplHeroes.TryGetValue(id, out l) || l.Count == 0) return "";
            Func<Hero, bool> alive = h => h != null && h.IsAlive && !h.IsDisabled;
            Func<Hero, bool> holds = h => Holds(h, id);
            Func<Hero, bool> leader = h => h.Clan != null && h.Clan.Leader == h;
            var pick = l.FirstOrDefault(h => alive(h) && holds(h) && leader(h)) ?? l.FirstOrDefault(h => alive(h) && holds(h))
                       ?? l.FirstOrDefault(h => alive(h) && leader(h)) ?? l.FirstOrDefault(alive) ?? l[0];
            return pick != null ? pick.StringId : "";
        }

        internal static bool Holds(Hero h, string id)
        {
            if (h == null) return false;
            foreach (var eq in Sets(h))
                for (int s = 0; s <= (int)EquipmentIndex.ExtraWeaponSlot; s++) { var it = eq[(EquipmentIndex)s].Item; if (it != null && it.StringId == id) return true; }
            return false;
        }

        // ------------------------------------------------------------ sztuki na bohaterze (poprawka recenzji 177)
        /// <summary>Zestawy bohatera z bronia: bojowy, cywilny i ukrycia (Hero.StealthEquipment, gra 1.4.8; bez wspolnego zestawu domyslnego
        /// Campaign.DefaultStealthEquipment - bohater bez wlasnego dostaje ten jeden obiekt dla wszystkich, zmiana w nim zmienilaby kazdego).</summary>
        internal static List<Equipment> Sets(Hero h)
        {
            var l = new List<Equipment>(3);
            if (h == null) return l;
            if (h.BattleEquipment != null) l.Add(h.BattleEquipment);
            if (h.CivilianEquipment != null && !ReferenceEquals(h.CivilianEquipment, h.BattleEquipment)) l.Add(h.CivilianEquipment);
            try
            {
                var st = h.StealthEquipment;
                Equipment def = null;
                try { def = Campaign.Current != null ? Campaign.Current.DefaultStealthEquipment : null; } catch { }
                if (st != null && !ReferenceEquals(st, def) && !l.Any(x => ReferenceEquals(x, st))) l.Add(st);
            }
            catch { }
            return l;
        }

        /// <summary>Rod gracza (gracz, towarzysze, rodzina): kazdy slot to osobna sztuka - gracz zaklada je z ekwipunku, zestaw cywilny i ukrycia biora
        /// przedmiot z taboru jak bojowy. Bohater spoza rodu gracza: zestawy z szablonu ROT - ta sama klinga w bojowym i cywilnym to JEDNA sztuka
        /// (Despair; recenzja 177 sprawdzila XML), wiec sztuk tyle, ile najwiecej w jednym zestawie.</summary>
        internal static bool Physical(Hero h)
        {
            return h != null && (h == Hero.MainHero || (h.Clan != null && h.Clan == Clan.PlayerClan));
        }

        /// <summary>Jedna sztuka stali valyrianskiej na bohaterze: sloty, w ktorych ja widac (u bohatera spoza rodu gracza - k-ta w bojowym, k-ta
        /// w cywilnym i k-ta w ukryciu to ta sama sztuka).</summary>
        internal sealed class Piece
        {
            public string Id; public EquipmentElement El; public bool Battle;
            public readonly List<KeyValuePair<Equipment, int>> Slots = new List<KeyValuePair<Equipment, int>>();
        }

        internal static List<Piece> Pieces(Hero h, string onlyId) { return Pieces(h, onlyId, Is, (int)EquipmentIndex.ExtraWeaponSlot); }

        /// <summary>616a: ta sama regula sztuk dla dowolnego sita (UniqueCensus - unikaty z UniqueCanon, sloty 0..lastSlot). Dla stali valyrianskiej
        /// wolane z Is i ExtraWeaponSlot - wynik jak dotad.</summary>
        internal static List<Piece> Pieces(Hero h, string onlyId, Func<ItemObject, bool> match, int lastSlot)
        {
            var res = new List<Piece>();
            if (h == null) return res;
            var sets = Sets(h);
            bool phys = Physical(h);
            var perId = new Dictionary<string, List<KeyValuePair<Equipment, int>>[]>();
            var order = new List<string>();
            for (int k = 0; k < sets.Count; k++)
            {
                var eq = sets[k];
                for (int s = 0; s <= lastSlot; s++)
                {
                    var el = eq[(EquipmentIndex)s];
                    if (el.IsEmpty || !match(el.Item) || (onlyId != null && el.Item.StringId != onlyId)) continue;
                    if (phys)
                    {
                        var p = new Piece { Id = el.Item.StringId, El = el, Battle = ReferenceEquals(eq, h.BattleEquipment) };
                        p.Slots.Add(new KeyValuePair<Equipment, int>(eq, s));
                        res.Add(p);
                        continue;
                    }
                    List<KeyValuePair<Equipment, int>>[] lists;
                    if (!perId.TryGetValue(el.Item.StringId, out lists))
                    {
                        perId[el.Item.StringId] = lists = new List<KeyValuePair<Equipment, int>>[sets.Count];
                        for (int j = 0; j < sets.Count; j++) lists[j] = new List<KeyValuePair<Equipment, int>>();
                        order.Add(el.Item.StringId);
                    }
                    lists[k].Add(new KeyValuePair<Equipment, int>(eq, s));
                }
            }
            foreach (var id in order)
            {
                var lists = perId[id];
                int n = lists.Max(x => x.Count);
                for (int j = 0; j < n; j++)
                {
                    var p = new Piece { Id = id };
                    for (int k = 0; k < lists.Length; k++)
                    {
                        if (j >= lists[k].Count) continue;
                        var sl = lists[k][j];
                        if (p.Slots.Count == 0) p.El = sl.Key[(EquipmentIndex)sl.Value];
                        if (ReferenceEquals(sl.Key, h.BattleEquipment)) p.Battle = true;
                        p.Slots.Add(sl);
                    }
                    res.Add(p);
                }
            }
            return res;
        }

        /// <summary>Zdejmuje z bohatera sztuki stali valyrianskiej (wszystkie albo tylko id, najwyzej max) i zwraca kazda raz - z modyfikatorem.</summary>
        internal static List<EquipmentElement> TakePieces(Hero h, string onlyId, int max)
        {
            var got = new List<EquipmentElement>();
            foreach (var p in Pieces(h, onlyId))
            {
                if (got.Count >= max) break;
                foreach (var sl in p.Slots) sl.Key[(EquipmentIndex)sl.Value] = EquipmentElement.Invalid;
                got.Add(p.El);
            }
            return got;
        }

        // ------------------------------------------------------------ start sesji (koniec LegendaryLaw.OnSession)
        internal static void OnSession()
        {
            try
            {
                var tpl = TemplateRegistry();
                int tplBlades = tpl.Values.Sum();
                if (_reg == null)
                {
                    // zabezpieczenie: szablony bez zadnej klingi przy klingach w swiecie = odczyt stanu startowego zawiodl (np. szablony juz
                    // przeczyszczone w tym procesie) - rejestr z niego zamienilby KAZDA klinge w zwykla stal; wtedy bezpieczny domysl jak nizej
                    int present = Gather().Where(kv => kv.Key != IngotId).Sum(kv => kv.Value.Count);   // 563: same klingi (sztaby osobno)
                    _startG = -1;   // 563 (563c: gramy): rejestr klng budowany od nowa - start bilansu przy pierwszym spisie dobowym
                    bool tplFailed = tplBlades == 0 && present > 0;
                    if (tplFailed) Log.Error("ValyrianBlades.OnSession", new InvalidOperationException("Stal valyrianska: szablony postaci bez zadnej klingi przy " + present + " klingach w swiecie - stanu startowego nie odczytano; bezpieczny domysl (rejestr = obecny stan), nic nie zamieniane"));
                    if (_markLoaded || tplFailed)
                    {
                        // zgubiony klucz rejestru przy obecnym znaczniku 177: bezpieczny domysl - nic nie zamieniamy
                        var now = Gather();
                        var reg = new Dictionary<string, int>();
                        foreach (var id in AllIds) { List<Copy> l; int have = now.TryGetValue(id, out l) ? l.Count : 0; int t0; tpl.TryGetValue(id, out t0); reg[id] = Math.Max(t0, have); }
                        _reg = reg; _recoverPending = false;
                        Log.Info("Stal valyrianska: UWAGA - zapis ma znacznik 177, ale rejestru nie wczytano; bezpieczny domysl (wiecej ze stanu startowego i obecnego), nic nie zamieniane.");
                    }
                    else
                    {
                        _reg = tpl; _recoverPending = true;
                        Log.Info("Stal valyrianska: pierwsze wczytanie z 177 - rejestr ze stanu startowego ROT (szablony postaci): " + tplBlades + " klng, "
                                 + BaseMeasures() + " miar; nadwyzka i braki przy pierwszym spisie dobowym (kopie -> zwykla stal, brakujace -> wlasciciel albo dziedzic).");
                    }
                    foreach (var id in AllIds) if (!_owner.ContainsKey(id) || string.IsNullOrEmpty(_owner[id])) _owner[id] = ChooseOwner(id);
                }
                GrantHouse617();   // 617c: klingi rodowe - raz na kampanie (znacznik arm_vs_house617), przed spisem startowym
                FixHouse617("wczytanie");   // 617d: klingi rodowe 617c z polek targow wracaja do glowy rodu (raz, do 31 dob na wozy kupcow)
                var copies = Gather();
                Summary(copies, true);
                var miss = new List<string>();
                foreach (var id in AllIds)
                {
                    int have = copies.ContainsKey(id) ? copies[id].Count : 0;
                    if (have != Registered(id)) miss.Add(id + " " + have + "/" + Registered(id));
                }
                Log.Info("Stal valyrianska: stan startowy wedlug szablonow " + tplBlades + " klng; rejestr " + _reg.Values.Sum() + " klng, " + BaseMeasures() + " miar"
                         + (miss.Count > 0 ? "; roznice do spisu dobowego (sztuk/rejestr): " + string.Join(", ", miss.ToArray()) : "; spis zgodny z rejestrem") + ".");
            }
            catch (Exception e) { Log.Error("ValyrianBlades.OnSession", e); }
        }

        // ------------------------------------------------------------ spis
        private enum K { Hero, Roster, Armory, Stock, Fixed, Cart }
        private sealed class Copy
        {
            public string Id; public K Kind; public int Pri; public string Where; public string PlayerWhere;
            public Hero Hero; public ItemRoster Roster; public EquipmentElement El; public IDictionary Armory; public object ArmoryKey; public object Stock; public bool Player;
        }

        private static Dictionary<string, List<Copy>> Gather()
        {
            var map = new Dictionary<string, List<Copy>>();
            Action<Copy> add = c => { List<Copy> l; if (!map.TryGetValue(c.Id, out l)) map[c.Id] = l = new List<Copy>(); l.Add(c); };
            var seen = new HashSet<Hero>();
            // perf-d2d3 (PerfValyrianCensus): ten sam spis, mniej pracy - bohater bez zadnej klingi w zadnym zestawie nie przechodzi przez Pieces (alokacje),
            // a napis miejsca ("tabor " + nazwa partii, "targ " + nazwa osady - TextObject.ToString przy kazdej z ok. 9 tys. partii i osad) liczony tylko,
            // gdy w rosterze jest klinga; wyniki te same (kontrola w probce 1/64 - PerfD2.VsProbe). Klucz wylaczony = stara droga 1:1.
            bool fast = PerfD2.ValyrianOn;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            foreach (var h in Hero.AllAliveHeroes) HeroCopies(h, add, seen, fast);
            foreach (var h in Hero.DeadOrDisabledHeroes) if (h != null && h.IsDisabled) HeroCopies(h, add, seen, fast);
            foreach (var mp in MobileParty.All)
            {
                if (mp == null || mp.ItemRoster == null) continue;
                if (fast && !PerfD2.VsRoster(!AnyIn(mp.ItemRoster), mp.ItemRoster)) continue;   // perf-d2d3: roster bez klingi - RosterCopies niczego by nie dodal
                bool pl = mp == MobileParty.MainParty;
                // tabor AI: tylko prawdziwe (gra nie lupi NotMerchandise; tam odklada Wear)
                RosterCopies(mp.ItemRoster, pl ? 3 : 5, pl ? "tabor gracza" : "tabor " + mp.Name, pl ? "in your baggage" : null, add);
            }
            foreach (var st in Settlement.All)
            {
                if (st == null) continue;
                if (st.ItemRoster != null && (!fast || PerfD2.VsRoster(!AnyIn(st.ItemRoster), st.ItemRoster))) RosterCopies(st.ItemRoster, 6, "targ " + st.Name, null, add);
                if (st.Stash != null && (!fast || PerfD2.VsRoster(!AnyIn(st.Stash), st.Stash))) RosterCopies(st.Stash, 3, "schowek gracza " + st.Name, "in your stash at " + st.Name, add);
            }
            var dte = QuartermasterLaw.DteArmory();
            if (dte != null) RosterCopies(dte, 3, "magazyn DTE gracza", "in your armoury", add);
            ArmoryCopies(add);
            StockpileCopies(add);
            // 177-3: klingi u mistrzow (wejscie do wydania) - nie do zmiany; przyjete dopiero po straznika dla tego wzoru (GuardNow)
            QohorMasters.AddCensus((id, where) => add(new Copy { Id = id, Kind = K.Fixed, Pri = 4, Where = where }));
            ForgeCensus(add);   // 563: miecz VS na wykonczeniu w kuzni gracza (projekt "van") - nie do zmiany
            // F1 (test zbiorczy 5-8): klingi w wozach kupcow (TradeCarts, 215) - sztuka zeszla z polki zrodla, na polke celu wejdzie po czasie drogi;
            // bez tego spis widzial "ubytek" przez cala droge (ERROR Census, darksister 4 doby). Miejsce nie do zmiany (Surplus - tylko notka),
            // kolejnosc zostawiania jak polka (Pri 6). Napis staly (bez liczby dob) - linia "zmiany" raz przy wyjezdzie i raz przy dojechaniu.
            try
            {
                TradeCarts.ForEachCartLine((src, dst, el, n) =>
                {
                    if (!Is(el.Item) && !IsIngot(el.Item)) return;   // 563: sztaby w wozach kupcow tez
                    string w = TradeCarts.RoadLabel(src, dst);
                    for (int k = 0; k < n; k++) add(new Copy { Id = el.Item.StringId, Kind = K.Cart, Pri = 6, El = el, Where = w });
                });
            }
            catch (Exception ex) { if (_stumbles++ < 2) Log.Error("ValyrianBlades.Carts", ex); }
            PerfD2.VsGatherTicks(System.Diagnostics.Stopwatch.GetTimestamp() - t0, fast);   // perf-d2d3: czas spisu (tylko linia "Szybkosc doby")
            return map;
        }

        /// <summary>Sztuki na bohaterze (poprawka recenzji 177 - dawniej jeden wpis na id): kazda sztuka osobno wedlug Pieces - rod gracza kazdy
        /// slot (bojowy, cywilny, ukrycia), reszta najwiecej w jednym zestawie (zestaw cywilny szablonu ROT powtarza bojowy).</summary>
        private static void HeroCopies(Hero h, Action<Copy> add, HashSet<Hero> seen, bool fast)
        {
            if (h == null || !seen.Add(h)) return;
            // perf-d2d3 (PerfValyrianCensus): zaden slot broni w zestawie bojowym, cywilnym i ukrycia nie niesie klingi (nadzbior zestawow Sets) - Pieces
            // dalby pusta liste; kontrola w probce 1/64 (PerfD2.VsHero: Pieces policzone i porownane - pusta)
            if (fast && !MayHold(h) && PerfD2.VsHero(h)) return;
            var pieces = Pieces(h, null);
            if (pieces.Count == 0) return;
            bool player = Physical(h);
            foreach (var p in pieces)
            {
                string o; _owner.TryGetValue(p.Id, out o);
                int pri = o == h.StringId ? 0 : (h == Hero.MainHero || (h.Clan != null && h.Clan.Leader == h)) ? 1 : 2;
                add(new Copy
                {
                    Id = p.Id, Kind = K.Hero, Pri = pri, Hero = h, Player = player,
                    Where = (h.IsDisabled ? "nieaktywny " : "nosi ") + h.Name + (p.Battle ? "" : " (zestaw cywilny/ukrycia)"),
                    PlayerWhere = h == Hero.MainHero ? "you carry" : "carried by " + h.Name
                });
            }
        }

        /// <summary>perf-d2d3: czy roster ma choc jedna sztuke stali valyrianskiej (ten sam warunek co RosterCopies: Amount > 0 i Is).</summary>
        internal static bool AnyIn(ItemRoster r)
        {
            for (int i = 0; i < r.Count; i++)
            {
                var el = r.GetElementCopyAtIndex(i);
                if (el.Amount > 0 && (Is(el.EquipmentElement.Item) || IsIngot(el.EquipmentElement.Item))) return true;   // 563: roster z samymi sztabami tez
            }
            return false;
        }

        /// <summary>perf-d2d3: ile sztuk stali valyrianskiej dodalby RosterCopies (stara droga liczenia - do probki).</summary>
        internal static int CountIn(ItemRoster r)
        {
            int n = 0;
            for (int i = 0; i < r.Count; i++)
            {
                var el = r.GetElementCopyAtIndex(i);
                if (el.Amount <= 0 || !(Is(el.EquipmentElement.Item) || IsIngot(el.EquipmentElement.Item))) continue;   // 563: jak AnyIn
                n += el.Amount;
            }
            return n;
        }

        /// <summary>perf-d2d3: czy bohater MOZE niesc klinge - slot broni (0..ExtraWeaponSlot, jak Pieces) w zestawie bojowym, cywilnym albo ukrycia
        /// (takze wspolny domyslny - nadzbior Sets). Odczyt zestawu ukrycia z bledem - true (stara droga).</summary>
        private static bool MayHold(Hero h)
        {
            if (AnyVsSlot(h.BattleEquipment) || AnyVsSlot(h.CivilianEquipment)) return true;
            Equipment st;
            try { st = h.StealthEquipment; } catch { return true; }
            return AnyVsSlot(st);
        }

        private static bool AnyVsSlot(Equipment eq)
        {
            if (eq == null) return false;
            for (int s = 0; s <= (int)EquipmentIndex.ExtraWeaponSlot; s++)
            {
                var el = eq[(EquipmentIndex)s];
                if (!el.IsEmpty && Is(el.Item)) return true;
            }
            return false;
        }

        private static void RosterCopies(ItemRoster r, int pri, string where, string playerWhere, Action<Copy> add)
        {
            for (int i = 0; i < r.Count; i++)
            {
                var el = r.GetElementCopyAtIndex(i);
                // 563: sztaby pod kluczem IngotId (petle po AllIds ich nie widza; spis sztab - DailyIngots/IngotSummary)
                if (el.Amount <= 0 || !(Is(el.EquipmentElement.Item) || IsIngot(el.EquipmentElement.Item))) continue;
                for (int n = 0; n < el.Amount; n++)
                    add(new Copy { Id = el.EquipmentElement.Item.StringId, Kind = K.Roster, Pri = pri, Roster = r, El = el.EquipmentElement, Player = playerWhere != null, PlayerWhere = playerWhere, Where = where });
            }
        }

        private static IDictionary PartyArmories()
        {
            try
            {
                var t = AccessTools.TypeByName("DynamicTroopEquipmentReupload.EveryoneCampaignBehavior");
                var f = t != null ? AccessTools.Field(t, "PartyArmories") : null;
                return f != null ? f.GetValue(null) as IDictionary : null;
            }
            catch { return null; }
        }

        private static void ArmoryCopies(Action<Copy> add)
        {
            var map = PartyArmories();
            if (map == null) return;
            foreach (DictionaryEntry e in map)
            {
                var inner = e.Value as IDictionary;
                if (inner == null) continue;
                foreach (DictionaryEntry kv in inner)
                {
                    var it = kv.Key as ItemObject;
                    if (!Is(it)) continue;
                    int n = 0; try { n = Convert.ToInt32(kv.Value); } catch { }
                    // magazyn DTE partii AI - ostatni w kolejce: trafiaja tam tylko kopie (lup DTE z poleglych bohaterow, dawne karawany posilkow)
                    for (int k = 0; k < n; k++) add(new Copy { Id = it.StringId, Kind = K.Armory, Pri = 7, Armory = inner, ArmoryKey = e.Key, El = new EquipmentElement(it), Where = "magazyn DTE partii AI" });
                }
            }
        }

        // magazyn wojenny Spoils of War (gracz): QuartermasterBehavior._stockpileManager._stockpiles -> WarStockpile.ItemIds / ItemCounts /
        // ItemIsLooted (zwykle listy, rownolegle - krytyka pkt 12). Recenzja 177: to RZECZY GRACZA (Pri 3, do zamiany jak tabor), nie miejsce
        // "nie do zmiany" - przed 177 loteria Spoils w symulacji kopiowala tu klingi pokonanych bohaterow; kopia nie moze wypierac prawdziwej klingi.
        private static Type _tQm;
        private static void StockpileCopies(Action<Copy> add)
        {
            try
            {
                ForEachStockpile((key, sp, ids, counts) =>
                {
                    string town = null;
                    try { var st = MBObjectManager.Instance.GetObject<Settlement>(key as string); if (st != null) town = st.Name.ToString(); } catch { }
                    for (int i = 0; i < ids.Count && i < counts.Count; i++)
                        if (IsId(ids[i]) || ids[i] == IngotId)   // 563: sztaby tez (gdy Spoils przyjmuje towary)
                            for (int k = 0; k < counts[i]; k++)
                                add(new Copy { Id = ids[i], Kind = K.Stock, Pri = 3, Player = true, Stock = sp, Where = "magazyn wojenny Spoils " + key,
                                               PlayerWhere = "in your war stockpile" + (town != null ? " at " + town : "") });
                });
            }
            catch (Exception ex) { if (_stumbles++ < 2) Log.Error("ValyrianBlades.Stockpile", ex); }
        }

        /// <summary>616a: wspolne wyjscie do magazynow wojennych Spoils of War (gracz) - klucz osady, obiekt WarStockpile i jego rownolegle listy
        /// ItemIds / ItemCounts. Brak Spoils = nic. Wyjatek wychodzi do wolajacego (kazdy liczy wlasne potkniecia).</summary>
        internal static void ForEachStockpile(Action<object, object, List<string>, List<int>> f)
        {
            if (_tQm == null) _tQm = AccessTools.TypeByName("RealisticLoot.Behaviors.QuartermasterBehavior");
            if (_tQm == null || Campaign.Current == null) return;
            var get = typeof(Campaign).GetMethod("GetCampaignBehavior");
            var qm = get != null ? get.MakeGenericMethod(_tQm).Invoke(Campaign.Current, null) : null;
            var mgr = qm != null ? AccessTools.Field(_tQm, "_stockpileManager").GetValue(qm) : null;
            var dict = mgr != null ? AccessTools.Field(mgr.GetType(), "_stockpiles").GetValue(mgr) as IDictionary : null;
            if (dict == null) return;
            foreach (DictionaryEntry e in dict)
            {
                var sp = e.Value;
                if (sp == null) continue;
                var ids = AccessTools.Property(sp.GetType(), "ItemIds").GetValue(sp, null) as List<string>;
                var counts = AccessTools.Property(sp.GetType(), "ItemCounts").GetValue(sp, null) as List<int>;
                if (ids == null || counts == null) continue;
                f(e.Key, sp, ids, counts);
            }
        }

        /// <summary>Magazyn wojenny: jedna sztuka id -> zamiennik (ta sama pozycja "z lupu" albo nie; listy rownolegle jak WarStockpile.AddItem
        /// i sprzedaz automatyczna Spoils - pusta pozycja znika ze wszystkich trzech list).</summary>
        internal static bool StockSwap(object sp, string id, ItemObject repl)   // 616c: tez UniqueCensus.Fix; recenzja 616c: true = pozycja byla i zmniejszona
        {
            try
            {
                if (sp == null) return false;
                var t = sp.GetType();
                var ids = AccessTools.Property(t, "ItemIds").GetValue(sp, null) as List<string>;
                var counts = AccessTools.Property(t, "ItemCounts").GetValue(sp, null) as List<int>;
                var pLoot = AccessTools.Property(t, "ItemIsLooted");
                var looted = pLoot != null ? pLoot.GetValue(sp, null) as List<bool> : null;
                if (ids == null || counts == null) return false;
                int i = -1;
                for (int j = 0; j < ids.Count && j < counts.Count; j++) if (ids[j] == id && counts[j] > 0) { i = j; break; }
                if (i < 0) return false;
                bool lo = looted != null && i < looted.Count && looted[i];
                counts[i]--;
                if (counts[i] <= 0)
                {
                    ids.RemoveAt(i); counts.RemoveAt(i);
                    if (looted != null && i < looted.Count) looted.RemoveAt(i);
                }
                if (repl == null) return true;
                for (int j = 0; j < ids.Count && j < counts.Count; j++)
                    if (ids[j] == repl.StringId && (looted == null || j >= looted.Count || looted[j] == lo)) { counts[j]++; return true; }
                ids.Add(repl.StringId); counts.Add(1);
                if (looted != null) { while (looted.Count < ids.Count - 1) looted.Add(false); looted.Add(lo); }
                return true;
            }
            catch (Exception e) { if (_stumbles++ < 3) Log.Error("ValyrianBlades.StockSwap", e); return false; }
        }

        // ------------------------------------------------------------ straznik dobowy
        /// <summary>Wolane z doby LegendaryLaw, zaraz po czystce magazynow AI (jedno przejscie po swiecie na dobe).</summary>
        internal static void Daily()
        {
            if (_reg == null) return;
            try
            {
                var s = Settings.Current;
                FixHouse617("doba");   // 617d: przed spisem - klingi rodowe, ktore dojechaly wozem kupcow na polke, wracaja do glowy rodu
                var copies = Gather();
                int fromNothing = 0, recovered = 0, fromDead = 0, moved = 0, smelted = 0;
                var notes = new List<string>();
                // recenzja 177: wylaczony straznik tylko liczy - pierwszy spis z 177 (zamiana kopii, odzysk brakujacych) czeka na wlaczenie
                bool recover = _recoverPending && s.ValyrianGuard;
                foreach (var id in AllIds)
                {
                    List<Copy> l; copies.TryGetValue(id, out l);
                    if (l == null) l = new List<Copy>();
                    int allowed = Registered(id);
                    if (l.Count > allowed && s.ValyrianGuard) fromNothing += Surplus(id, l, notes);
                    else if (l.Count < allowed && recover)
                    {
                        int need = allowed - l.Count;
                        fromDead += FromDead(id, ref need, notes);
                        if (need > 0 && SmeltedByPlayer(Item(id)))
                        {
                            // recenzja 177: przed 177 przetop VS byl dozwolony, a SmeltTab odkrywal wtedy WSZYSTKIE czesci klingi (jedyna droga do
                            // nich - SmeltTab.DoSmeltingPostfix); czesci odkryte w kuzni gracza = klinga przetopiona, jej stal jest juz sztabami -
                            // nie odtwarzamy (nic z niczego), rejestr w dol jak przy przetopie z ValyrianNoSmelt wylaczonym
                            int was = Registered(id);
                            _reg[id] = Math.Max(0, was - need);
                            NoteLoss((was - _reg[id]) * SteelG(id));   // 563c: legalna strata (gramy) - start bilansu w dol
                            notes.Add(id + " przetopiona przez gracza przed 177 (czesci klingi odkryte w kuzni) - nie odtwarzam, rejestr " + was + " -> " + _reg[id]);
                            smelted += need;
                        }
                        else recovered += Restore(id, need, notes);
                    }
                    // klinga w magazynie DTE partii AI - do wodza tej partii (zaklada), bez wodza - na polke
                    foreach (var c in l.Where(x => x.Kind == K.Armory).ToList()) { if (MoveFromArmory(c, notes)) moved++; }
                }
                // 563: sztaby - nadwyzka ponad rejestr sztab -> Castle-forged Steel, ubytek -> ERROR
                fromNothing += DailyIngots(copies, notes);
                if (recover)
                {
                    _recoverPending = false;
                    Log.Info("Stal valyrianska: pierwszy spis z 177 - kopii ponad stan startowy zamienionych na zwykla stal " + fromNothing + ", odzysk z poleglych " + fromDead
                             + ", odtworzone u wlasciciela ze stanu startowego albo dziedzica " + recovered + ", przetopione przez gracza przed 177 (bez odtwarzania, rejestr w dol) " + smelted + ".");
                }
                else if (_recoverPending && !_guardOffLogged)
                {
                    _guardOffLogged = true;
                    Log.Info("Stal valyrianska: straznik wylaczony (Valyrian Guard) - tylko spis; pierwszy spis z 177 (kopie -> zwykla stal, brakujace -> wlasciciel) czeka na wlaczenie.");
                }
                if (notes.Count > 0) Log.Info("Stal valyrianska: dzien " + (int)CampaignTime.Now.ToDays + " - " + string.Join(" | ", notes.ToArray()) + ".");
                Summary(fromNothing + recovered + fromDead + moved + smelted > 0 ? Gather() : copies, false);
            }
            catch (Exception e) { Log.Error("ValyrianBlades.Daily", e); }
            try { Daily563(); } catch (Exception e) { Log.Error("ValyrianBlades.Daily563", e); }
        }

        /// <summary>Nadwyzka ponad rejestr -> zwykly odpowiednik w tym samym miejscu. Kolejnosc zostawiania: u mistrzow Qohoru (nie do zmiany - klinga
        /// wchodzi tam dopiero po straznika dla swojego wzoru, GuardNow, wiec to prawdziwa stal), potem wedlug Pri: wlasciciel startowy 0, gracz i glowy
        /// rodow 1, inni bohaterowie 2, rzeczy gracza 3 (tabor, schowki, magazyn DTE gracza, magazyn wojenny Spoils), tabory AI 5, targi 6, wozy kupcow 6 (F1: po targach - Gather dopisuje je na koncu; nie do zmiany, tylko notka), magazyny
        /// DTE AI 7. Zamienione sztuki schodza z listy l.</summary>
        private static int Surplus(string id, List<Copy> l, List<string> notes)
        {
            int allowed = Registered(id);
            if (l == null || l.Count <= allowed) return 0;
            var order = l.OrderBy(c => c.Kind == K.Fixed ? 0 : 1).ThenBy(c => c.Pri).ToList();
            int n = 0;
            for (int i = allowed; i < order.Count; i++)
            {
                var c = order[i];
                // F1: sztuka w wozie kupcow (K.Cart) - tez tylko notka; kopie zamieni spis po dojechaniu na polke (wtedy jest K.Roster)
                if (c.Kind == K.Fixed || c.Kind == K.Cart) { notes.Add(id + " nadwyzka w miejscu nie do zmiany (" + c.Where + ")"); continue; }
                var repl = Forge(id, c);
                n++;
                notes.Add("Z NICZEGO +1 " + id + " " + c.Where + " -> " + (repl != null ? repl.StringId : "nic"));
                l.Remove(c);
            }
            return n;
        }

        /// <summary>Straznik dla jednego wzoru, teraz (recenzja 177): przed przyjeciem klingi przez mistrzow Qohoru - kopia z niczego nie przechodzi
        /// przez Qohor jako "prawdziwa" (tam jest nie do zmiany, a przekucie przesuwa rejestr). True - cos zamienione na zwykla stal.</summary>
        internal static bool GuardNow(string id)
        {
            if (_reg == null || !IsId(id) || Settings.Current == null || !Settings.Current.ValyrianGuard) return false;
            try
            {
                var copies = Gather();
                List<Copy> l; copies.TryGetValue(id, out l);
                var notes = new List<string>();
                int n = Surplus(id, l, notes);
                if (notes.Count > 0) Log.Info("Stal valyrianska: dzien " + (int)CampaignTime.Now.ToDays + " (przed przyjeciem w Qohorze) - " + string.Join(" | ", notes.ToArray()) + ".");
                return n > 0;
            }
            catch (Exception e) { Log.Error("ValyrianBlades.GuardNow", e); return false; }
        }

        /// <summary>Kopia ponad rejestr: w tym miejscu zostaje zwykly odpowiednik (liczba sztuk ta sama, stal zwykla). Jedna kopia = jedna sztuka.</summary>
        private static ItemObject Forge(string id, Copy c)
        {
            var it = Item(id);
            ItemObject repl = null;
            try { repl = LegendaryLaw.ReplacementFor(it); } catch { }
            var replEl = repl != null ? new EquipmentElement(repl) : EquipmentElement.Invalid;
            switch (c.Kind)
            {
                case K.Hero:
                    {
                        // recenzja 177: JEDNA sztuka (dawniej kazdy slot z tym id - dwie klingi za jedna nadwyzke); najpierw sztuka spoza zestawu
                        // bojowego (cywilny/ukrycia), zeby bohater zostal z bronia w reku; sztuka bohatera spoza rodu gracza - wraz z blizniakiem
                        var p = Pieces(c.Hero, id).OrderBy(x => x.Battle ? 1 : 0).FirstOrDefault();
                        if (p != null) foreach (var sl in p.Slots) sl.Key[(EquipmentIndex)sl.Value] = replEl;
                    }
                    break;
                case K.Roster:
                    c.Roster.AddToCounts(c.El, -1);
                    if (repl != null) c.Roster.AddToCounts(replEl, 1);
                    break;
                case K.Armory:
                    {
                        int n = 0; try { n = Convert.ToInt32(c.Armory[it]); } catch { }
                        if (n <= 1) c.Armory.Remove(it); else c.Armory[it] = n - 1;
                        if (repl != null) { int r = 0; try { if (c.Armory.Contains(repl)) r = Convert.ToInt32(c.Armory[repl]); } catch { } c.Armory[repl] = r + 1; }
                    }
                    break;
                case K.Stock:
                    StockSwap(c.Stock, id, repl);
                    break;
            }
            // recenzja 177: nazwa posiadacza i miejsca (dawniej "you hold" - takze o klindze towarzysza albo w magazynie)
            if (c.Player && it != null)
                Log.Player("There is more " + it.Name + " in the world than was ever forged: the one " + (c.PlayerWhere ?? "you keep") + " is a fine forgery"
                           + (repl != null ? " - only " + repl.Name + "." : ", worth nothing."), true);
            return repl;
        }

        /// <summary>Odzysk z poleglych (pierwsze wczytanie): klinga na bohaterze zmarlym PO starcie kampanii idzie do jego dziedzica - kazda sztuka.</summary>
        private static int FromDead(string id, ref int need, List<string> notes)
        {
            int n = 0;
            try
            {
                double start = 0;
                try { start = Campaign.Current.Models.CampaignTimeModel.CampaignStartTime.ToDays; } catch { }
                foreach (var h in Hero.DeadOrDisabledHeroes)
                {
                    if (need <= 0) break;
                    if (h == null || !h.IsDead || h.DeathDay.ToDays < start - 0.5 || !Holds(h, id)) continue;
                    var got = TakePieces(h, id, need);
                    if (got.Count == 0) continue;
                    var heir = UniqueSpoils.HeirOf(h);
                    foreach (var el in got)
                    {
                        UniqueSpoils.Give(heir, el, h, null, "odzysk z poleglego " + h.Name, "recovered from the fallen " + h.Name);
                        need--; n++;
                    }
                    notes.Add("odzysk " + id + (got.Count > 1 ? " x" + got.Count : "") + " z poleglego " + h.Name + " -> " + (heir != null ? heir.Name.ToString() : "polka miasta"));
                }
            }
            catch (Exception e) { Log.Error("ValyrianBlades.FromDead", e); }
            return n;
        }

        /// <summary>Odtworzenie wedlug stanu startowego (pierwsze wczytanie): klinga zgubiona przez dawne bledy kodu wraca do wlasciciela ze
        /// stanu startowego (gdy zyje i jej nie ma), inaczej do jego dziedzica, na koniec na polke.</summary>
        private static int Restore(string id, int need, List<string> notes)
        {
            int n = 0;
            var it = Item(id);
            if (it == null || need <= 0) return 0;
            var cands = new List<Hero>();
            var o = StartOwner(id);
            if (o != null) cands.Add(o);
            List<Hero> l;
            if (_tplHeroes != null && _tplHeroes.TryGetValue(id, out l)) foreach (var h in l) if (!cands.Contains(h)) cands.Add(h);
            foreach (var h in cands)
            {
                if (need <= 0) break;
                if (h == null || Holds(h, id)) continue;
                Hero to = h.IsAlive && !h.IsDisabled ? h : UniqueSpoils.HeirOf(h);
                if (to != null && Holds(to, id)) continue;
                UniqueSpoils.Give(to, new EquipmentElement(it), h, null, "stan startowy (" + h.Name + ")", "returned to its rightful line");
                notes.Add("odtworzona " + id + " -> " + (to != null ? to.Name.ToString() : "polka miasta") + " (wlasciciel startowy " + h.Name + ")");
                need--; n++;
            }
            if (need > 0) notes.Add("UWAGA: " + id + " brakuje " + need + " - nikt ze stanu startowego (rejestr bez zmian)");
            return n;
        }

        private static readonly FieldInfo FTemplate = AccessTools.Field(typeof(WeaponDesign), "Template");

        /// <summary>Czy gracz rozebral ten wzor w kuzni przed 177: wszystkie czesci projektu klingi (poza danymi z gory) odkryte u gracza. Czesci
        /// stali valyrianskiej sa ukryte w projektancie (losowe odkrycie gry ich nie bierze - CraftingCampaignBehavior.OpenNewPart pomija
        /// IsHiddenOnDesigner); odkrywal je tylko SmeltTab.DoSmeltingPostfix przy przetopie legendy (do 177 takze VS).</summary>
        private static bool SmeltedByPlayer(ItemObject it)
        {
            try
            {
                var d = it != null ? it.WeaponDesign : null;
                var beh = Campaign.Current != null ? Campaign.Current.GetCampaignBehavior<CraftingCampaignBehavior>() : null;
                var tpl = d != null && FTemplate != null ? FTemplate.GetValue(d) as CraftingTemplate : null;
                if (beh == null || tpl == null || d.UsedPieces == null) return false;
                int n = 0;
                foreach (var el in d.UsedPieces)
                {
                    var piece = el != null ? el.CraftingPiece : null;
                    if (piece == null || piece.IsEmptyPiece || piece.IsGivenByDefault) continue;
                    if (!beh.IsOpened(piece, tpl)) return false;
                    n++;
                }
                return n > 0;
            }
            catch { return false; }
        }

        private static bool MoveFromArmory(Copy c, List<string> notes)
        {
            try
            {
                var it = c.El.Item;
                int n = 0; try { n = Convert.ToInt32(c.Armory[it]); } catch { }
                if (n <= 0) return false;
                if (n <= 1) c.Armory.Remove(it); else c.Armory[it] = n - 1;
                MobileParty mp = null;
                try { if (c.ArmoryKey is MBGUID) mp = UniqueLaw.FindParty((MBGUID)c.ArmoryKey); } catch { }
                Hero lead = mp != null ? mp.LeaderHero : null;
                if (lead == null && mp != null && mp.Party != null) lead = mp.Party.Owner;
                string name = mp != null ? mp.Name.ToString() : null;
                // recenzja 177: bez wodza i wlasciciela - miasto najblizsze partii (at = mp), nie pierwsze miasto swiata
                UniqueSpoils.Give(lead, new EquipmentElement(it), lead, null, "magazyn DTE " + (name ?? "partii"), name != null ? "from the stores of " + name : "from a war band's stores", mp);
                notes.Add(it.StringId + " z magazynu DTE " + (name ?? "nieznanej partii") + " -> " + (lead != null ? lead.Name.ToString() : "polka miasta"));
                return true;
            }
            catch (Exception e) { if (_stumbles++ < 3) Log.Error("ValyrianBlades.MoveFromArmory", e); return false; }
        }

        /// <summary>Linia spisu: przy starcie sesji zawsze, potem tylko gdy cos sie zmienilo. Ubytek wobec rejestru = ERROR (raz na wzor,
        /// do nastepnej zmiany).</summary>
        private static void Summary(Dictionary<string, List<Copy>> copies, bool start)
        {
            int blades = 0, grams = 0, onHeroes = 0, bags = 0, shelves = 0, stash = 0, dte = 0, stock = 0, qohor = 0, carts = 0;
            var where = new Dictionary<string, string>();
            var changes = new List<string>();
            foreach (var id in AllIds)
            {
                List<Copy> l; copies.TryGetValue(id, out l);
                int n = l != null ? l.Count : 0;
                blades += n; grams += n * SteelG(id);   // 563c: gramy wzoru
                if (l != null)
                    foreach (var c in l)
                    {
                        if (c.Kind == K.Hero) onHeroes++;
                        else if (c.Kind == K.Armory || c.Where.StartsWith("magazyn DTE")) dte++;
                        else if (c.Where.StartsWith("targ")) shelves++;
                        else if (c.Where.StartsWith("schowek")) stash++;
                        else if (c.Where.StartsWith("magazyn wojenny")) stock++;
                        else if (c.Where.StartsWith("u mistrzow")) qohor++;
                        else if (c.Kind == K.Cart) carts++;   // F1: po rodzaju, nie po napisie - inaczej klinga w wozie wpadalaby do "tabory"
                        else bags++;
                    }
                string w = l != null && l.Count > 0 ? string.Join("; ", l.Select(c => c.Where).ToArray()) : "";
                if (w.Length > 0) where[id] = w;
                int was; _lastCount.TryGetValue(id, out was);
                string ww; _where.TryGetValue(id, out ww);
                if (!start && (was != n || (ww ?? "") != w)) changes.Add(id + ": " + (w.Length > 0 ? w : "nigdzie"));
                int reg = Registered(id);
                if (n < reg && !_recoverPending && !start)   // przy starcie sesji nie: magazyn DTE gracza DTE odtwarza dopiero po sesji
                {
                    if (_lossLogged.Add(id + "|" + n))
                        Log.Error("ValyrianBlades.Census", new InvalidOperationException("Stal valyrianska: UBYTEK -" + (reg - n) + " - " + id + " (jest " + n + ", rejestr " + reg + "), ostatnio: " + ((ww ?? "").Length > 0 ? ww : "nieznane")));
                }
                else _lossLogged.RemoveWhere(x => x.StartsWith(id + "|"));
                _lastCount[id] = n;
            }
            _where = where;
            string sum = "Stal valyrianska: dzien " + (int)CampaignTime.Now.ToDays + " - " + blades + " klng, " + KgText(grams) + " kg (rejestr " + (_reg != null ? _reg.Values.Sum() : 0)
                         + " klng, baza " + KgText(BaseGrams()) + " kg): na bohaterach " + onHeroes + ", tabory " + bags + ", targi " + shelves + ", schowki gracza " + stash
                         + ", magazyny DTE " + dte + ", magazyn wojenny " + stock + ", u mistrzow Qohoru " + qohor + ", w drodze wozem " + carts
                         + IngotSummary(copies, grams, start);   // 563c: sztaby, skrzynki i bilans w gramach (stan / baza / start)
            if (start || changes.Count > 0 || sum != _lastSummary)
                Log.Info(sum + (changes.Count > 0 ? "; zmiany: " + string.Join(" | ", changes.ToArray()) : "") + ".");
            _lastSummary = sum;
        }

        /// <summary>Dla kroniki unikatow: gdzie jest kazda klinga wedlug ostatniego spisu (takze miejsca, ktorych kronika nie widzi).</summary>
        internal static Dictionary<string, string> ElsewhereFromCensus() { return new Dictionary<string, string>(_where); }

        // ------------------------------------------------------------ latki: przetop, karawana DTE, nagroda turniejowa
        private static int _smeltBlocked, _dteWeapon, _dteOther, _dteGone, _prizeSwaps;

        internal static void ApplyAll(Harmony h)
        {
            var got = new List<string>();
            try
            {
                var mDo = AccessTools.Method(typeof(CraftingCampaignBehavior), "DoSmelting");
                if (mDo != null)
                {
                    h.Patch(mDo, prefix: new HarmonyMethod(typeof(ValyrianBlades), nameof(SmeltPrefix)) { priority = Priority.First },
                                 postfix: new HarmonyMethod(typeof(ValyrianBlades), nameof(SmeltPostfix)) { priority = Priority.Last });
                    got.Add("przetop");
                }
                var tVm = QuartermasterLaw.FindType("TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.Smelting.SmeltingVM");
                var mRefresh = tVm != null ? AccessTools.Method(tVm, "RefreshList") : null;
                if (mRefresh != null) { h.Patch(mRefresh, postfix: new HarmonyMethod(typeof(ValyrianBlades), nameof(SmeltListPostfix)) { priority = Priority.Last }); got.Add("lista Smelt"); }
            }
            catch (Exception e) { Log.Error("ValyrianBlades.ApplyAll(przetop)", e); }
            try
            {
                var t = AccessTools.TypeByName("DynamicTroopEquipmentReupload.CutTheirSupplyBehavior");
                var m = t != null ? AccessTools.Method(t, "GetRandomGearItems") : null;
                if (m != null) { h.Patch(m, postfix: new HarmonyMethod(typeof(ValyrianBlades), nameof(DteGearPostfix))); got.Add("karawana DTE"); }
            }
            catch (Exception e) { Log.Error("ValyrianBlades.ApplyAll(DTE)", e); }
            try
            {
                var m = AccessTools.Method(typeof(TaleWorlds.CampaignSystem.TournamentGames.FightTournamentGame), "GetTournamentPrize");
                if (m != null) { h.Patch(m, postfix: new HarmonyMethod(typeof(ValyrianBlades), nameof(PrizePostfix)) { priority = Priority.Last }); got.Add("nagroda turniejowa"); }
            }
            catch (Exception e) { Log.Error("ValyrianBlades.ApplyAll(turniej)", e); }
            Log.Info("ValyrianBlades: latki wpiete - " + (got.Count > 0 ? string.Join(", ", got.ToArray()) : "ZADNA") + ".");
        }

        // przetop dozwolony: ile sztuk tej klingi bylo w taborze przed przetopem (recenzja 177); 563: kowal i miary - sztaby w postfiksie
        private static string _smeltId;
        private static int _smeltBefore;

        /// <summary>Zwykla kuznia nie rusza stali valyrianskiej (kanon: przekuwac umie tylko Qohor) - niezaleznie od CraftingEnabled. 563 (ValyrianIngots):
        /// kowal z perkiem Legendary Smith (563d) przetapia klinge w stal wedlug masy klingi (563c: sztaby + skrzynka resztek); bez perku - blokada jak w 177. Przed przetopem straznik tego wzoru (GuardNow):
        /// kopia z niczego nie "wypierze" sie w prawdziwe sztaby.</summary>
        public static bool SmeltPrefix(Hero currentCraftingHero, EquipmentElement equipmentElement)
        {
            _smeltId = null; _smeltHero = null; _smeltG = 0;
            try
            {
                var item = equipmentElement.Item;
                if (!Is(item)) return true;
                var s = Settings.Current;
                var r = MobileParty.MainParty != null ? MobileParty.MainParty.ItemRoster : null;
                if (!s.ValyrianIngots)
                {
                    // stara droga 177 1:1: NoSmelt TAK - blokada, NIE - przetop, w ktorym stal ginie (postfiks: rejestr w dol, NoteLoss)
                    if (!s.ValyrianNoSmelt)
                    {
                        if (r != null && _reg != null) { _smeltId = item.StringId; _smeltBefore = r.GetItemNumber(item); _smeltG = SteelG(item.StringId); }
                        return true;
                    }
                    _smeltBlocked++;
                    Log.Player("Only the masters of Qohor can work Valyrian steel.", true);
                    Log.Info("ValyrianBlades: przetop " + item.StringId + " zablokowany (zwykla kuznia).");
                    return false;
                }
                if (!SmeltAllowed(currentCraftingHero))   // 614: kazdy kowal - odmowa tylko bez kowala
                {
                    _smeltBlocked++;
                    Log.Player("There is no smith to melt this Valyrian blade.", true);
                    Log.Info("ValyrianBlades: przetop " + item.StringId + " zablokowany - brak kowala (614: przetop bez progu perku).");
                    return false;
                }
                if (r == null || _reg == null) return false;   // bez rejestru nie ma bilansu - nie przetapiamy
                // recenzja 563: liczy sie WYBRANA pozycja (wzor + modyfikator), nie wszystkie sztuki wzoru - straznik mogl zamienic akurat ja,
                // a DoSmelting zdjalby wtedy sztuke z nieistniejacej pozycji (ujemny stos) i dal sztaby za klinge, ktora zostaje w spisie
                if (GuardNow(item.StringId) && ElementCount(r, equipmentElement) <= 0)
                {
                    Log.Player("This blade was a forgery - there is no Valyrian steel in it.", true);
                    Log.Info("ValyrianBlades: przetop " + item.StringId + " - klinga gracza byla kopia z niczego (straznik zamienil ja przed przetopem), przetop odwolany (563).");
                    return false;
                }
                _smeltId = item.StringId; _smeltBefore = r.GetItemNumber(item); _smeltHero = currentCraftingHero; _smeltG = SteelG(item.StringId);
                return true;
            }
            catch (Exception e) { Stumble563("SmeltPrefix", e); return !Is(equipmentElement.Item); }   // VS przy bledzie - bez przetopu (bez bilansu)
        }

        /// <summary>Recenzja 563: liczba sztuk dokladnie tej pozycji taboru (wzor + modyfikator); brak pozycji - 0.</summary>
        private static int ElementCount(ItemRoster r, EquipmentElement el)
        {
            int i = r.FindIndexOfElement(el);
            return i >= 0 ? r.GetElementNumber(i) : 0;
        }

        /// <summary>Postfiks DoSmelting (Priority.Last): sztuk ubylo z taboru (niezaleznie od tego, ktory prefiks wykonal przetop). 563 (ValyrianIngots):
        /// klinga -> sztaby (rejestr klingi w dol, rejestr sztab w gore - stali nie ubywa). Bez sztab (recenzja 177): stal ginie, rejestr w dol, NoteLoss.</summary>
        public static void SmeltPostfix(EquipmentElement equipmentElement)
        {
            var id = _smeltId;
            _smeltId = null;
            if (id == null) return;
            try
            {
                var r = MobileParty.MainParty != null ? MobileParty.MainParty.ItemRoster : null;
                if (r == null || equipmentElement.Item == null || equipmentElement.Item.StringId != id) return;
                int gone = _smeltBefore - r.GetItemNumber(equipmentElement.Item);
                if (gone <= 0) return;
                if (IngotsOn) { SmeltToIngots(id, equipmentElement.Item, gone, r); return; }
                int was = Registered(id);
                for (int i = 0; i < gone; i++) RegistryMove(new[] { id }, new string[0]);
                NoteLoss(gone * (_smeltG > 0 ? _smeltG : SteelG(id)));   // 563c: gramy
                Log.Info("Kronika unikatow: " + id + " przetopiona w kuzni gracza (Valyrian No Smelt wylaczone) - stal valyrianska stracona, rejestr " + was + " -> " + Registered(id) + ".");
            }
            catch (Exception e) { if (_stumbles++ < 3) Log.Error("ValyrianBlades.SmeltPostfix", e); }
            finally { _smeltHero = null; _smeltG = 0; }
        }

        /// <summary>Lista Smelt bez klng valyrianskich (tylko odejmuje). 563: przy sztabach klingi zostaja, gdy ktos w partii moze je przetopic (faktycznego
        /// kowala sprawdza SmeltPrefix - SmeltingVM.RefreshList kowala nie zna).</summary>
        public static void SmeltListPostfix(object __instance)
        {
            try
            {
                if (!Settings.Current.ValyrianNoSmelt) return;
                if (IngotsOn && AnySmelterInParty()) return;
                var list = Traverse.Create(__instance).Property("SmeltableItemList").GetValue() as IList;
                if (list == null) return;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var vm = list[i];
                    if (vm == null) continue;
                    object el = null;
                    try { el = Traverse.Create(vm).Property("EquipmentElement").GetValue(); } catch { }
                    if (el is EquipmentElement && Is(((EquipmentElement)el).Item)) list.RemoveAt(i);
                }
            }
            catch (Exception e) { if (_stumbles++ < 3) Log.Error("ValyrianBlades.SmeltList", e); }
        }

        /// <summary>Karawana posilkow DTE losuje NOWY sprzet z puli kultury (CutTheirSupplyBehavior.GetRandomGearItems) - kazda legenda i unikat
        /// -> zwykly odpowiednik (bron: LegendaryLaw.ReplacementFor; reszta: UniqueLaw.StandInFor w kulturze karawany; krytyka pkt 11);
        /// bez zamiennika - wypada.</summary>
        public static void DteGearPostfix(BasicCultureObject culture, List<ItemObject> __result)
        {
            try
            {
                if (__result == null || !Settings.Current.NoConjuredLegends) return;
                for (int i = __result.Count - 1; i >= 0; i--)
                {
                    var it = __result[i];
                    if (it == null || !(LegendaryLaw.IsLegend(it) || ArmsPricing.IsUnique(it) || Is(it))) continue;
                    ItemObject repl = null;
                    if (it.HasWeaponComponent) { try { repl = LegendaryLaw.ReplacementFor(it); } catch { } }
                    if (repl == null) { try { repl = UniqueLaw.StandInFor(it, culture); } catch { } }
                    if (repl == null) { __result.RemoveAt(i); _dteGone++; continue; }
                    __result[i] = repl;
                    if (it.HasWeaponComponent) _dteWeapon++; else _dteOther++;
                }
            }
            catch (Exception e) { if (_stumbles++ < 3) Log.Error("ValyrianBlades.DteGear", e); }
        }

        /// <summary>Nagroda turniejowa (wanilia albo TournamentsXPanded - jego prefiks bierze nagrode z Items.All bez filtra NotMerchandise,
        /// pula elitarna to kazdy przedmiot tieru 5+): legenda, unikat albo VS -> zwykly odpowiednik (postfiks idzie po kazdym prefiksie).</summary>
        public static void PrizePostfix(TaleWorlds.CampaignSystem.TournamentGames.FightTournamentGame __instance, ref ItemObject __result)
        {
            try
            {
                var it = __result;
                if (it == null) return;
                // 424-p: sprzet olbrzyma nie jest nagroda takze wtedy, gdy nagrode wybral cudzy kod (RBM, Tournaments XPanded) albo jest juz wylosowana -
                // osobny warunek, niezalezny od NoConjuredLegends (listy modelu sieje HistoricalPrices.PrizeListPostfix, ale to tylko zapas tych modow)
                bool giant = GiantGear.On && GiantGear.Is(it);
                if (!giant && (!Settings.Current.NoConjuredLegends || !(LegendaryLaw.IsLegend(it) || ArmsPricing.IsUnique(it) || Is(it)))) return;
                ItemObject repl = null;
                if (it.HasWeaponComponent) { try { repl = LegendaryLaw.ReplacementFor(it); } catch { } }
                if (repl == null)
                {
                    BasicCultureObject cul = null;
                    try { cul = __instance != null && __instance.Town != null ? __instance.Town.Culture : null; } catch { }
                    try { repl = UniqueLaw.StandInFor(it, cul); } catch { }
                }
                if (repl == null && giant)
                {
                    // zapas: pierwsza sztuka z odsianej listy zwyklych nagrod modelu (przedzial gry 1600-5000; HistoricalPrices sam go przelicza)
                    try
                    {
                        var l = __instance != null && __instance.Town != null ? Campaign.Current.Models.TournamentModel.GetRegularRewardItems(__instance.Town, 1600, 5000) : null;
                        if (l != null) foreach (var c in l) if (c != null && !GiantGear.Is(c)) { repl = c; break; }
                    }
                    catch { }
                }
                if (repl != null && GiantGear.Is(repl)) repl = null;
                if (repl == null) return;
                __result = repl;
                _prizeSwaps++;
                if (giant) GiantGear.PrizeSifted++;
                Log.Info("ValyrianBlades: nagroda turniejowa " + it.StringId + " -> " + repl.StringId + " (unikat nie powstaje z niczego).");
            }
            catch (Exception e) { if (_stumbles++ < 3) Log.Error("ValyrianBlades.Prize", e); }
        }

        /// <summary>Linia doby latek (tylko gdy cos zlapaly).</summary>
        internal static void DailyPatches()
        {
            if (_smeltBlocked + _dteWeapon + _dteOther + _dteGone + _prizeSwaps == 0) return;
            Log.Info("ValyrianBlades: dzien " + (int)CampaignTime.Now.ToDays + " - karawany posilkow DTE: legend/unikatow -> zamienniki " + (_dteWeapon + _dteOther)
                     + " (bron " + _dteWeapon + ", reszta " + _dteOther + "), bez zamiennika " + _dteGone + "; nagrody turniejowe zamienione " + _prizeSwaps
                     + "; przetop VS zablokowany " + _smeltBlocked + ".");
            _smeltBlocked = _dteWeapon = _dteOther = _dteGone = _prizeSwaps = 0;
        }
    }
}
