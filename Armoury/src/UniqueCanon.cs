using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// 616a (Jeff 17.11: "czy nie mamy unikatow x10 - usuwaj z gry takie rzeczy jak Brienne armor, jesli jest wiecej niz 1"; docs/PROJEKT-616-UNIKATY.md 2.1, 2.2).
    /// JEDNA LISTA UNIKATOW - jedno zrodlo prawdy zamiast trzech rozjechanych list (RotUniques, UniqueGear/Mends, LegendaryLaw/ValyrianBlades).
    ///  - Limit 1: RotUniques.Ids + RotUniques.AddIds + korony (id "_crown", pancerz glowy - jak Uniques.cs) minus typy RotUniques.Uniform*
    ///    (mundury Clegane'ow i Gwardii, rasa olbrzymow, Inni, luki z surowca - zwykly sprzet bez limitu).
    ///  - Stal valyrianska (IsVs = ValyrianBlades.IsId): tez w Canon, ale liczy i pilnuje jej TYLKO ValyrianBlades (limit = rejestr).
    ///  - Wlasciciel (OwnerOf): jedna postac z kanonu. Kandydat = bohater z XML (CharacterObject.OriginalCharacter == null) albo wedrowiec ROT
    ///    stworzony z szablonu wedrowca (occupation Wanderer: Brienne = ROTwanderer9, Sandor = ROTwanderer3); dziecko i kopia z CreateFrom maja
    ///    OriginalCharacter = postac-bohater i NIE sa kandydatami (Rhaelle w sukni Daenerys, Hobert w zbroi Mace'a). Gdy kandydatow jest kilku -
    ///    tabela imion OwnerNames. Bez kandydata = "bez pana". Mapa liczona przy pierwszym spisie kampanii i zapisana (arm_uniq_owner).
    /// W 616a tylko lista i pomiar (UniqueCensus). 616b: UniqueGear.Is = IsCensusId (Mends ta sama lista), UniqueLaw.MayWear z OwnerOf,
    /// UniqueSpoils.Is = Canon (bez progu UniqueMaxWearers), szablony w pamieci czysci UniqueTemplates616 - dlatego CaptureTemplates zapamietuje
    /// unikaty szablonow XML PRZED czystkami (co wczytanie - recenzja 616b), a EnsureOwners i UniqueLaw.OldMayWear szukaja posiadacza w tej kopii.
    /// </summary>
    internal static class UniqueCanon
    {
        private static HashSet<string> _limited;                 // limit 1, bez VS (budowa raz na sesje)
        private static readonly List<string> _missing = new List<string>();   // id z listy bez przedmiotu w danych gry
        private static int _crowns;
        private static Dictionary<string, string> _owner;        // id -> StringId wlasciciela ("" = bez pana); null = jeszcze nie liczone
        private static readonly Dictionary<string, Hero> _ownerHero = new Dictionary<string, Hero>();
        private static bool _ownerLoaded;
        private static bool _namesOn = true, _houseOn = true;     // 617b: klucze MCM z chwili budowy listy (UniqueProperNames617, UniqueHouseGear617)

        // Wlasciciele wedlug imienia (rozszerzone UniqueLaw.Owners). Klucz = pelne id albo poczatek id (pierwszy pasujacy wygrywa - pelne id
        // przed prefiksami), wartosc = fragmenty imienia w kolejnosci pierwszenstwa, rozdzielone '|'. Melisandre bez Kinvary (ma wlasna suknie).
        // Recenzja 616a: pelne imiona, jak je wyswietla gra (ROT-Core Languages/EN) - samo imie trafialo w innych (Gregor -> Gregor Forrester,
        // Robb -> Robb Footly, Joffrey -> Joffrey Lydden, Brynden -> Brynden Blackwood). Fragment jednowyrazowy (Gendry, Melisandre, Ygritte) lapie
        // tylko cale imie albo bohatera z XML / posiadacza z szablonu XML (ByName).
        private static readonly string[][] OwnerNames = {
            new[] { "ned_clothes", "Eddard Stark" },
            new[] { "robb_crown", "Robb Stark" },
            new[] { "sansa_crown", "Sansa Stark" },
            new[] { "baratheon_crown", "Robert Baratheon|Stannis Baratheon" },
            new[] { "baratheon_hammer", "Robert Baratheon" },
            new[] { "joffrey_crown", "Joffrey Baratheon|Tommen Baratheon" },
            new[] { "euron_", "Euron Greyjoy" },
            new[] { "bolton_sword", "Roose Bolton" },
            new[] { "ygritte_armor", "Ygritte" },
            new[] { "wildling_medium_armor", "Tormund Giantsbane" },
            new[] { "lion_sword", "Jaime Lannister" },
            new[] { "barristan_sword", "Barristan Selmy" },
            new[] { "viper_spear", "Oberyn Martell" },
            new[] { "houndskull", "Sandor Clegane" },
            new[] { "bull_helmet", "Gendry" },
            new[] { "gendry_hammer", "Gendry" },
            new[] { "needle", "Arya Stark" },
            new[] { "lightbringer", "Stannis Baratheon" },
            new[] { "mountain_", "Gregor Clegane" },
            new[] { "renly_", "Renly Baratheon" },
            new[] { "melisandre_", "Melisandre" },
            new[] { "mace_", "Mace Tyrell" },
            new[] { "lyanna_", "Lyanna Mormont" },   // 616b: lyanna_armor/_shoulders znowu unikatem (Maege i Baelor Blacktyde nosza kopie)
            new[] { "dany_", "Daenerys Targaryen|Daenerys" },
            new[] { "margaery_", "Margaery Tyrell" },
            new[] { "jaime_", "Jaime Lannister" },
            new[] { "brienne_", "Brienne of Tarth" },
            new[] { "loras_", "Loras Tyrell" },
            new[] { "blackfish_", "Brynden Blackfish Tully|Blackfish" },
            new[] { "podrick_", "Podrick Payne" },
            new[] { "bronn_", "Bronn of the Blackwater|Bronn" },
            new[] { "ramsay_", "Ramsay Snow|Ramsay Bolton" },
            new[] { "cersei_", "Cersei Lannister" },
            new[] { "stannis_", "Stannis Baratheon" },
            new[] { "nightking_", "Night King" },
            new[] { "hound_", "Sandor Clegane" },
            new[] { "tyrion_", "Tyrion Lannister" },
            new[] { "varys_", "Lord Varys|Varys" },
            new[] { "baelish_", "Petyr Baelish" },
            new[] { "rhaegar_", "Rhaegar Targaryen|Rhaegar" },
        };

        // 616b: unikaty w szablonach (MBEquipmentRoster) sprzed czystek LegendaryLaw.SweepTemplates i UniqueTemplates616.
        // Recenzja 616b: KAZDE wczytanie (i nowa kampania) buduje szablony od nowa - Game.CreateGame/LoadSaveGame wolaja MBObjectManager.Init(),
        // Game.Destroy niszczy stare obiekty. Kopia kluczowana obiektami z poprzedniej gry nic by nie znalazla (EnsureOwners zapisalby "bez pana"
        // na stale w arm_uniq_owner), dlatego kopia jest robiona w kazdej grze (_tplGame), zanim pierwsza czystka tej gry ruszy szablony.
        private static Dictionary<MBEquipmentRoster, string[]> _tplSnap;
        private static Game _tplGame;

        /// <summary>616b: zapamietaj unikaty (limit 1) w kazdym szablonie, zanim czystki je podmienia. Wolane w LegendaryLaw.OnSession przed SweepTemplates;
        /// drugie wolanie w tej samej grze - nic (szablony sa juz wyczyszczone, kopia z pierwszego zostaje prawdziwa).</summary>
        internal static void CaptureTemplates()
        {
            var g = Game.Current;
            if (_tplSnap != null && g != null && ReferenceEquals(g, _tplGame)) return;
            _tplSnap = null; _tplGame = g;
            var snap = new Dictionary<MBEquipmentRoster, string[]>();
            int ids = 0;
            try
            {
                foreach (var ro in MBObjectManager.Instance.GetObjectTypeList<MBEquipmentRoster>())
                {
                    if (ro == null || ro.AllEquipments == null) continue;
                    HashSet<string> got = null;
                    foreach (var eq in ro.AllEquipments)
                    {
                        if (eq == null) continue;
                        for (int s = 0; s <= 11; s++)   // 617b: takze uprzaz (11) - Clegane Horse Armor, Kingsguard Horse Armor
                        {
                            ItemObject it;
                            try { it = eq[(EquipmentIndex)s].Item; } catch { continue; }
                            if (it == null || !IsCensusId(it.StringId)) continue;
                            if (got == null) got = new HashSet<string>();
                            got.Add(it.StringId);
                        }
                    }
                    if (got == null) continue;
                    snap[ro] = got.ToArray();
                    ids += got.Count;
                }
            }
            catch (Exception e) { Log.Error("UniqueCanon.CaptureTemplates", e); }
            _tplSnap = snap;
            Log.Info("UniqueCanon: szablony przed czystkami (ta gra) - " + snap.Count + " szablonow z unikatem (" + ids + " wpisow); posiadacz z XML liczony z tej kopii.");
        }

        /// <summary>Recenzja 616b: unikat w szablonie XML tej postaci (albo jej szablonu wedrowca) SPRZED czystek - UniqueLaw.OldMayWear (zywy szablon
        /// jest juz wyczyszczony przez UniqueTemplates616, wiec stara regula zdejmowalaby oryginaly wlascicielom przy pierwszym wczytaniu z 616).
        /// null = brak kopii z tej gry (pytaj zywy szablon).</summary>
        internal static bool? InXmlTemplate(CharacterObject co, string id)
        {
            var snap = _tplSnap;
            if (snap == null || co == null || id == null || !ReferenceEquals(Game.Current, _tplGame)) return null;
            try
            {
                string[] got;
                var ro = FRoster != null ? FRoster.GetValue(co) as MBEquipmentRoster : null;
                if (ro != null && snap.TryGetValue(ro, out got) && Array.IndexOf(got, id) >= 0) return true;
                var tpl = co.OriginalCharacter;
                var rt = tpl != null && FRoster != null ? FRoster.GetValue(tpl) as MBEquipmentRoster : null;
                if (rt != null && !ReferenceEquals(rt, ro) && snap.TryGetValue(rt, out got) && Array.IndexOf(got, id) >= 0) return true;
            }
            catch { }
            return false;
        }

        /// <summary>Recenzja 616b: czy tabela imion (OwnerNames) wskazuje dla tego wzoru postac o tym imieniu - szablon wedrowca zatrzymuje TYLKO swoje
        /// unikaty (Brienne ROTwanderer9 - brienne_*, Jaime ROTwanderer1 - lion_sword); cudze (Kinvara - suknia Melisandre, Shadow Shwani/Alyssa Storm -
        /// Renly, Aemon Vezos - Rhaegar, Ser Duncan - Lyanna, Rodrik Cassel - Ned) schodza. Wzor bez wpisu w tabeli - false (schodzi).
        /// Fragment jednowyrazowy (Gendry, Melisandre) - tylko cale imie; wielowyrazowy - jako cale slowa w imieniu ("Lord Petyr Baelish").</summary>
        internal static bool NamedOwnerIs(string id, string name)
        {
            if (id == null || string.IsNullOrEmpty(name)) return false;
            string parts = PartsFor(id);
            if (parts == null) return false;
            name = name.Trim();
            foreach (var part in parts.Split('|'))
            {
                if (part.Length == 0) continue;
                if (part.IndexOf(' ') < 0) { if (string.Equals(name, part, StringComparison.OrdinalIgnoreCase)) return true; }
                else if (WordsIn(name, part)) return true;
            }
            return false;
        }

        /// <summary>Fragmenty imienia wlasciciela z tabeli OwnerNames; 617b: dalej osoby z RotUniques617.PersonIds (Harras Harlaw, Vardis Egen...). null = bez wpisu.</summary>
        private static string PartsFor(string id)
        {
            for (int i = 0; i < OwnerNames.Length; i++)
                if (id == OwnerNames[i][0] || (OwnerNames[i][0].EndsWith("_", StringComparison.Ordinal) && id.StartsWith(OwnerNames[i][0], StringComparison.Ordinal)))
                    return OwnerNames[i][1];
            string p;
            if (_namesOn && RotUniques617.PersonIds.TryGetValue(id, out p) && !string.IsNullOrEmpty(p)) return p;
            return null;
        }

        private static bool WordsIn(string n, string part)
        {
            int at = 0;
            while ((at = n.IndexOf(part, at, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                bool l = at == 0 || !char.IsLetter(n[at - 1]);
                int e = at + part.Length;
                bool r = e >= n.Length || !char.IsLetter(n[e]);
                if (l && r) return true;
                at++;
            }
            return false;
        }

        internal static void Reset()
        {
            _limited = null; _missing.Clear(); _crowns = 0; _owner = null; _ownerHero.Clear(); _ownerLoaded = false;
        }

        // ------------------------------------------------------------ lista
        /// <summary>Budowa listy raz na sesje (LegendaryLaw.OnSession -> UniqueCensus.OnSession); pierwsze pytanie przed nia buduje leniwie.</summary>
        internal static void Build()
        {
            var set = new HashSet<string>();
            foreach (var id in RotUniques.Ids) set.Add(id);
            foreach (var id in RotUniques.AddIds) set.Add(id);
            // 617b (Jeff 17.11: "wszystko ma byc unikatem, co ma nazwy wlasne"): osoby i zakony (UniqueProperNames617), rody (UniqueHouseGear617)
            var st = Settings.Current;
            _namesOn = st == null || st.UniqueProperNames617;
            _houseOn = st == null || st.UniqueHouseGear617;
            if (_namesOn)
            {
                foreach (var id in RotUniques617.PersonIds.Keys) set.Add(id);
                foreach (var id in RotUniques617.OrderIds.Keys) set.Add(id);
            }
            if (_houseOn) foreach (var id in RotUniques617.HouseIds.Keys) set.Add(id);
            else set.RemoveWhere(id => RotUniques617.HouseIds.ContainsKey(id));   // mundur Clegane'ow (gold_cloak_*) jest tez w RotUniques.Ids
            _crowns = 0;
            _missing.Clear();
            var known = new HashSet<string>();
            try
            {
                foreach (var it in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (it == null || it.StringId == null) continue;
                    known.Add(it.StringId);
                    // korony jak Uniques.cs: id "_crown" i pancerz glowy
                    if (it.StringId.EndsWith("_crown", StringComparison.Ordinal) && it.ItemType == ItemObject.ItemTypeEnum.HeadArmor && set.Add(it.StringId)) _crowns++;
                }
            }
            catch { known = null; }
            set.RemoveWhere(id => IsUniform(id) || ValyrianBlades.IsId(id));
            if (known != null) foreach (var id in set) if (!known.Contains(id)) _missing.Add(id);
            _limited = set;
        }

        private static HashSet<string> Limited { get { if (_limited == null) Build(); return _limited; } }

        /// <summary>Unikaty z limitem 1 (bez stali valyrianskiej - te ma ValyrianBlades).</summary>
        internal static IEnumerable<string> Ids { get { return Limited; } }
        internal static bool IsCensusId(string id) { return id != null && Limited.Contains(id); }

        /// <summary>Typ (mundur, rasa, Inni, luki z surowca) - zwykly sprzet bez limitu, choc nazwa jak unikat.</summary>
        internal static bool IsUniform(string id)
        {
            if (id == null) return false;
            if (RotUniques.UniformIds.Contains(id)) return true;
            for (int i = 0; i < RotUniques.UniformPrefixes.Length; i++)
                if (id.StartsWith(RotUniques.UniformPrefixes[i], StringComparison.Ordinal)) return true;
            return false;
        }

        internal static bool IsVs(string id) { return ValyrianBlades.IsId(id); }
        internal static bool IsLimited(string id) { return id != null && (Limited.Contains(id) || IsVs(id)); }
        internal static bool IsLimited(ItemObject it) { return it != null && IsLimited(it.StringId); }

        /// <summary>Ile sztuk wolno: unikat 1, stal valyrianska wedlug rejestru ValyrianBlades (co najmniej 1), reszta bez limitu.</summary>
        internal static int Limit(string id)
        {
            if (IsVs(id)) return Math.Max(1, ValyrianBlades.Registered(id));
            if (!IsLimited(id)) return int.MaxValue;
            // 617a: sztuki wykute przez gracza (UniqueForged617, tylko rosnie) sa legalne - takze sprzedane albo dane komus
            return BaseLimit(id) + UniqueForged617.Count(id);
        }

        /// <summary>617b: limit z kanonu - zakon o stalej liczbie czlonkow = liczba czlonkow (Gwardia Krolewska 7, Teczowa Gwardia 7, Zmijowe Bekarcice 8), reszta 1.</summary>
        internal static int BaseLimit(string id)
        {
            var o = OrderOf(id);
            int n;
            if (o != null && RotUniques617.OrderLimit.TryGetValue(o, out n)) return n;
            return 1;
        }

        /// <summary>617b: klucz zakonu (kingsguard, rainbow, sandsnakes) albo null.</summary>
        internal static string OrderOf(string id)
        {
            if (id == null || !Limited.Contains(id) || !_namesOn) return null;
            string o;
            return RotUniques617.OrderIds.TryGetValue(id, out o) ? o : null;
        }

        /// <summary>617b: rod z nazwy wzoru (Stark, Lannister, Clegane...) albo null.</summary>
        internal static string HouseOf(string id)
        {
            if (id == null || !Limited.Contains(id) || !_houseOn) return null;
            string h;
            return RotUniques617.HouseIds.TryGetValue(id, out h) ? h : null;
        }

        /// <summary>617b: grupa do logu - "osoby", "zakony", "rody" (nowe w 617) albo null (lista 616).</summary>
        internal static string Group617(string id)
        {
            if (id == null || !Limited.Contains(id)) return null;
            if (_namesOn && RotUniques617.PersonIds.ContainsKey(id)) return "osoby";
            if (OrderOf(id) != null) return "zakony";
            if (HouseOf(id) != null) return "rody";
            return null;
        }

        /// <summary>617b: "swoj" dla wzoru - czlonek zakonu z kanonu (imie z RotUniques617.OrderMembers) albo czlonek rodu z nazwy wzoru (pierwsze slowo
        /// nazwy rodu w grze: "Baratheon,Renly" -> Baratheon). Pierwszenstwo w spisie zaraz po wlascicielu z kanonu - przed rodem gracza (jak wlasciciel:
        /// sztuka swoich jest prawdziwa, u obcego kopia). Gracz w tym rodzie / zakonie - tez swoj (te same zasady dla AI i gracza).</summary>
        internal static bool IsKin(string id, Hero h)
        {
            if (h == null || id == null) return false;
            try
            {
                var o = OrderOf(id);
                if (o != null)
                {
                    string[] m;
                    string n = h.Name != null ? h.Name.ToString() : null;
                    if (string.IsNullOrEmpty(n) || !RotUniques617.OrderMembers.TryGetValue(o, out m)) return false;
                    foreach (var x in m) if (WordsIn(n, x)) return true;
                    return false;
                }
                var house = HouseOf(id);
                // recenzja 617: tez nazwisko w imieniu (Jaime Lannister w klanie Gwardii, Jeor Mormont w Nocnej Strazy)
                return house != null && (ClanIs(h.Clan, house) || (h.Name != null && WordsIn(h.Name.ToString(), house)));
            }
            catch { return false; }
        }

        /// <summary>617b: nazwa rodu w grze (pierwsze slowo przed ',' albo '-') rowna rodowi z nazwy wzoru.</summary>
        internal static bool ClanIs(Clan c, string house)
        {
            if (house == null) return false;
            return string.Equals(HouseKey(c), house, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Recenzja 617 (kanon 3, 9): rod bez galezi - pierwszy czlon nazwy klanu przed ',' albo '-' ("Baratheon, Joffrey" -> Baratheon,
        /// "Tully,Blackfish" -> Tully); null bez nazwy.</summary>
        internal static string HouseKey(Clan c)
        {
            if (c == null || c.Name == null) return null;
            string n = c.Name.ToString();
            int k = n.IndexOfAny(new[] { ',', '-' });
            if (k >= 0) n = n.Substring(0, k);
            n = n.Trim();
            return n.Length > 0 ? n : null;
        }

        /// <summary>Recenzja 617 (kod 3): "swoj" wedlug samego imienia - szablon wedrowca nie ma jeszcze bohatera ani klanu. Zakon: imie czlonka z kanonu
        /// (RotUniques617.OrderMembers); rod: nazwa rodu z wzoru jako cale slowo w imieniu ("Ser Beric Karstark" - karstark_armor, "Jaime Lannister" -
        /// lannister_noble_armor, "Theon Greyjoy" - greyjoy_armor).</summary>
        internal static bool KinByName(string id, string name)
        {
            if (id == null || string.IsNullOrEmpty(name)) return false;
            try
            {
                name = name.Trim();
                var o = OrderOf(id);
                if (o != null)
                {
                    string[] m;
                    if (!RotUniques617.OrderMembers.TryGetValue(o, out m)) return false;
                    foreach (var x in m) if (WordsIn(name, x)) return true;
                    return false;
                }
                var house = HouseOf(id);
                return house != null && WordsIn(name, house);
            }
            catch { return false; }
        }

        internal static string BuildLine()
        {
            return "UniqueCanon: " + Limited.Count + " wzorow z limitem 1 (w tym koron " + _crowns + "), stal valyrianska " + ValyrianBlades.AllIds.Count()
                   + " wzorow (ValyrianBlades), typy bez limitu: prefiksy " + RotUniques.UniformPrefixes.Length + " + id " + RotUniques.UniformIds.Count
                   + "; 617b: osoby " + (_namesOn ? RotUniques617.PersonIds.Count.ToString(CultureInfo.InvariantCulture) : "wyl.")
                   + ", zakony " + (_namesOn ? RotUniques617.OrderIds.Count + " (limit = liczba czlonkow)" : "wyl.")
                   + ", rody " + (_houseOn ? RotUniques617.HouseIds.Count.ToString(CultureInfo.InvariantCulture) : "wyl.")
                   + "; 617a: wykute przez gracza ponad kanon " + UniqueForged617.Total
                   + (_missing.Count > 0 ? "; brak w danych gry " + _missing.Count + ": " + string.Join(", ", _missing.ToArray()) : "") + ".";
        }

        // ------------------------------------------------------------ wlasciciel
        /// <summary>Wlasciciel z kanonu (zywy albo martwy); null = bez pana albo mapa jeszcze nie liczona. Stal valyrianska - wlasciciel startowy rejestru.</summary>
        internal static Hero OwnerOf(string id)
        {
            if (id == null) return null;
            if (IsVs(id)) return ValyrianBlades.StartOwner(id);
            string o;
            if (_owner == null || !_owner.TryGetValue(id, out o) || string.IsNullOrEmpty(o)) return null;
            Hero h;
            if (_ownerHero.TryGetValue(id, out h)) return h;
            h = ValyrianBlades.FindHero(o);
            _ownerHero[id] = h;
            return h;
        }

        internal static bool OwnerKnown(string id) { return _owner != null && id != null && _owner.ContainsKey(id); }

        /// <summary>"v1|id:wlasciciel;..." (pusty wlasciciel = bez pana). Pusto - mapy brak (policz przy spisie).</summary>
        internal static string ExportOwners()
        {
            if (_owner == null) return "";
            var sb = new StringBuilder("v1|");
            foreach (var kv in _owner) sb.Append(kv.Key).Append(':').Append(kv.Value ?? "").Append(';');
            return sb.ToString();
        }

        internal static void ImportOwners(string s)
        {
            _owner = null; _ownerHero.Clear(); _ownerLoaded = false;
            if (string.IsNullOrEmpty(s) || !s.StartsWith("v1|", StringComparison.Ordinal)) return;
            var map = new Dictionary<string, string>();
            foreach (var rec in s.Substring(3).Split(';'))
            {
                if (rec.Length == 0) continue;
                int k = rec.IndexOf(':');
                if (k <= 0) continue;
                map[rec.Substring(0, k)] = rec.Substring(k + 1);
            }
            _owner = map;
            _ownerLoaded = true;
        }

        private static readonly FieldInfo FRoster = AccessTools.Field(typeof(BasicCharacterObject), "_equipmentRoster");

        /// <summary>Postac z kanonu: bohater z XML albo wedrowiec z szablonu wedrowca (occupation Wanderer, nie bohater). Kopia z CreateFrom bohatera
        /// (dziecko, krewny BK) - nie; postac z szablonu kultury (mieszczanin, lord BK z szablonu) - nie (recenzja 616a).</summary>
        internal static bool CanonBody(Hero h)
        {
            try
            {
                var co = h != null ? h.CharacterObject : null;
                if (co == null) return false;
                var o = co.OriginalCharacter;
                return o == null || (o.HeroObject == null && o.Occupation == Occupation.Wanderer);
            }
            catch { return false; }
        }

        private static bool XmlHero(Hero h)
        {
            try { return h != null && h.CharacterObject != null && h.CharacterObject.OriginalCharacter == null; } catch { return false; }
        }

        /// <summary>Wzory z tabeli imion, ktorych postaci jeszcze nie ma w swiecie (wedrowiec ROT tworzony stopniowo) - bez wpisu w mapie, nastepny spis szuka znowu.</summary>
        internal static int PendingNamed { get; private set; }

        /// <summary>Uzupelnia mape wlascicieli o wzory bez wpisu (pierwszy spis kampanii; nowy wzor po aktualizacji listy; postac z tabeli imion, ktorej
        /// jeszcze nie bylo). Posiadacz = TYLKO szablon XML (recenzja 616a: w starej kampanii biezace zestawy niosa kopie z lupu, a mapa zapisuje sie
        /// na stale); biezace zestawy rozstrzygaja tylko remis w tabeli imion. Zwraca, ile wpisow dopisano.</summary>
        internal static int EnsureOwners(out int lord, out int none)
        {
            lord = 0; none = 0;
            var todo = Limited.Where(id => _owner == null || !_owner.ContainsKey(id)).ToList();
            if (todo.Count == 0) { PendingNamed = 0; return 0; }
            if (_owner == null) _owner = new Dictionary<string, string>();
            var need = new HashSet<string>(todo);
            bool snapOk = _tplSnap != null && ReferenceEquals(Game.Current, _tplGame);   // recenzja 616b: kopia z poprzedniej gry = obce obiekty
            var holders = new Dictionary<string, List<Hero>>();       // szablon XML postaci (i szablon wedrowca)
            var wearers = new Dictionary<string, HashSet<Hero>>();    // biezace zestawy - tylko remis w ByName
            var bodies = new List<Hero>();
            Action<Hero> scan = h =>
            {
                if (h == null || !CanonBody(h)) return;
                bodies.Add(h);
                var seen = new HashSet<string>();
                Action<MBEquipmentRoster> snapScan = r =>
                {
                    string[] got;
                    if (r == null || _tplSnap == null || !_tplSnap.TryGetValue(r, out got)) return;
                    foreach (var sid in got)
                    {
                        if (!need.Contains(sid) || !seen.Add(sid)) continue;
                        List<Hero> l;
                        if (!holders.TryGetValue(sid, out l)) holders[sid] = l = new List<Hero>();
                        l.Add(h);
                    }
                };
                Action<Equipment> xmlScan = eq =>
                {
                    if (eq == null) return;
                    for (int s = 0; s <= 11; s++)
                    {
                        ItemObject it;
                        try { it = eq[(EquipmentIndex)s].Item; } catch { continue; }
                        if (it == null || it.StringId == null || !need.Contains(it.StringId) || !seen.Add(it.StringId)) continue;
                        List<Hero> l;
                        if (!holders.TryGetValue(it.StringId, out l)) holders[it.StringId] = l = new List<Hero>();
                        l.Add(h);
                    }
                };
                try
                {
                    var co = h.CharacterObject;
                    var ro = FRoster != null ? FRoster.GetValue(co) as MBEquipmentRoster : null;
                    // 616b: kopia sprzed czystek szablonow (CaptureTemplates, z TEJ gry); bez kopii - zywy szablon jak w 616a
                    if (snapOk) snapScan(ro);
                    else if (ro != null && ro.AllEquipments != null) foreach (var eq in ro.AllEquipments) xmlScan(eq);
                    var tpl = co.OriginalCharacter;   // wedrowiec: szablon (gdyby CreateFrom nie przepisal rosteru)
                    var rt = tpl != null && FRoster != null ? FRoster.GetValue(tpl) as MBEquipmentRoster : null;
                    if (rt != null && !ReferenceEquals(rt, ro))
                    {
                        if (snapOk) snapScan(rt);
                        else if (rt.AllEquipments != null) foreach (var eq in rt.AllEquipments) xmlScan(eq);
                    }
                }
                catch { }
                foreach (var eq in ValyrianBlades.Sets(h))
                {
                    if (eq == null) continue;
                    for (int s = 0; s <= 11; s++)
                    {
                        ItemObject it;
                        try { it = eq[(EquipmentIndex)s].Item; } catch { continue; }
                        if (it == null || it.StringId == null || !need.Contains(it.StringId)) continue;
                        HashSet<Hero> w;
                        if (!wearers.TryGetValue(it.StringId, out w)) wearers[it.StringId] = w = new HashSet<Hero>();
                        w.Add(h);
                    }
                }
            };
            foreach (var h in Hero.AllAliveHeroes) scan(h);
            foreach (var h in Hero.DeadOrDisabledHeroes) scan(h);
            int written = 0, pending = 0;
            foreach (var id in todo)
            {
                List<Hero> l; holders.TryGetValue(id, out l);
                HashSet<Hero> w; wearers.TryGetValue(id, out w);
                // tabela imion rozstrzyga sama: nikogo o tym imieniu = jeszcze bez wpisu (postac moze sie pojawic), nie "ktokolwiek, kto nosi"
                if (OrderOf(id) != null)
                {
                    // 617b: zakon (limit = liczba czlonkow) - bez jednego pana; pierwszenstwo maja czlonkowie z kanonu (IsKin)
                    _owner[id] = ""; written++; none++;
                    continue;
                }
                bool named;
                Hero pick = ByName(id, bodies, l, w, out named);
                if (named && pick == null) { pending++; continue; }
                if (!named && id == "durrandons_grief") pick = HouseHead("Dondarrion");
                if (!named && pick == null && l != null && l.Count > 0)
                    pick = l.OrderBy(x => IsKin(id, x) ? 0 : 1).ThenBy(x => XmlHero(x) ? 0 : 1).ThenBy(x => x.Clan != null && x.Clan.Leader == x ? 0 : 1).ThenBy(x => x.IsAlive ? 0 : 1)
                            .ThenBy(x => x.StringId, StringComparer.Ordinal).First();
                _owner[id] = pick != null ? pick.StringId : "";
                written++;
                if (pick != null) { _ownerHero[id] = pick; lord++; } else none++;
            }
            PendingNamed = pending;
            return written;
        }

        /// <summary>Tabela imion: postac z kanonu o tym imieniu (pierwszy fragment, ktory kogos znajduje); posiadacz z XML przed innymi, bohater z XML
        /// przed wedrowcem, nosi teraz przed nie nosi, zywy przed martwym, potem najnizszy StringId. Fragment jednowyrazowy: cale imie albo bohater z XML /
        /// posiadacz z XML. named = id ma wpis w tabeli (wtedy null = postaci jeszcze nie ma).</summary>
        private static Hero ByName(string id, List<Hero> bodies, List<Hero> holders, HashSet<Hero> wearers, out bool named)
        {
            named = false;
            string parts = PartsFor(id);
            if (parts == null) return null;
            named = true;
            foreach (var part in parts.Split('|'))
            {
                if (part.Length == 0) continue;
                bool single = part.IndexOf(' ') < 0;
                var hit = bodies.Where(h => NameHas(h, part) && (!single || NameIs(h, part) || XmlHero(h) || (holders != null && holders.Contains(h)))).ToList();
                if (hit.Count == 0) continue;
                return hit.OrderBy(h => holders != null && holders.Contains(h) ? 0 : 1)
                          .ThenBy(h => XmlHero(h) ? 0 : 1)
                          .ThenBy(h => wearers != null && wearers.Contains(h) ? 0 : 1)
                          .ThenBy(h => h.IsAlive ? 0 : 1).ThenBy(h => h.StringId, StringComparer.Ordinal).First();
            }
            return null;
        }

        private static bool NameIs(Hero h, string part)
        {
            try { return h.Name != null && string.Equals(h.Name.ToString().Trim(), part, StringComparison.OrdinalIgnoreCase); } catch { return false; }
        }

        /// <summary>Fragment imienia jako cale slowo(a) w imieniu bohatera (bez rozroznienia wielkosci liter; "Mace" nie lapie "Macey").</summary>
        private static bool NameHas(Hero h, string part)
        {
            string n;
            try { n = h.Name != null ? h.Name.ToString() : null; } catch { n = null; }
            if (string.IsNullOrEmpty(n)) return false;
            int at = 0;
            while ((at = n.IndexOf(part, at, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                bool l = at == 0 || !char.IsLetter(n[at - 1]);
                int e = at + part.Length;
                bool r = e >= n.Length || !char.IsLetter(n[e]);
                if (l && r) return true;
                at++;
            }
            return false;
        }

        private static Hero HouseHead(string house)
        {
            try
            {
                Clan best = null;   // kilka rodow z ta nazwa (BK) - najnizszy StringId rodu, jak w projekcie
                foreach (var c in Clan.All)
                {
                    if (c == null || c.Name == null || c.Leader == null || c.StringId == null) continue;
                    if (c.Name.ToString().IndexOf(house, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (best == null || string.CompareOrdinal(c.StringId, best.StringId) < 0) best = c;
                }
                if (best != null) return best.Leader;
            }
            catch { }
            return null;
        }

        internal static bool OwnersFromSave { get { return _ownerLoaded; } }

        // ------------------------------------------------------------ zgodnosc list
        /// <summary>(1) stal valyrianska: kazdy wzor rejestru ValyrianBlades jest na liscie unikatow (RotUniques/AddIds) i nie jest typem; zaden unikat
        /// z limitem 1 o nazwie "Valyrian" (bron) nie jest poza rejestrem - rozjazd = ERROR "UniqueCanon: VS niezgodne". (2) Mends (CrashScribe, osobna
        /// DLL) - Mends.IsUniqueGear czytane refleksja (616b: ta sama lista - pelne id + korony); roznica tylko w logu.</summary>
        internal static void CheckConsistency()
        {
            var bad = new List<string>();
            foreach (var id in ValyrianBlades.BaseIds)
            {
                if (!RotUniques.Ids.Contains(id) && !RotUniques.AddIds.Contains(id)) bad.Add(id + " (rejestr VS, poza lista unikatow)");
                else if (IsUniform(id)) bad.Add(id + " (rejestr VS, a typ bez limitu)");
            }
            try
            {
                foreach (var id in Limited)
                {
                    var it = MBObjectManager.Instance.GetObject<ItemObject>(id);
                    if (it == null || !it.HasWeaponComponent || it.Name == null) continue;
                    if (it.Name.ToString().IndexOf("Valyrian", StringComparison.OrdinalIgnoreCase) >= 0) bad.Add(id + " (\"" + it.Name + "\" poza rejestrem VS)");
                }
            }
            catch { }
            if (bad.Count > 0)
                Log.Error("UniqueCanon", new InvalidOperationException("UniqueCanon: VS niezgodne - " + string.Join(", ", bad.ToArray())));
            else Log.Info("UniqueCanon: VS zgodne z ValyrianBlades (" + ValyrianBlades.BaseIds.Count() + " wzorow rejestru na liscie, zadnej broni \"Valyrian\" poza rejestrem).");
            MendsDiff();
        }

        private static void MendsDiff()
        {
            try
            {
                var t = AccessTools.TypeByName("CrashScribe.Mends");
                if (t == null) { Log.Info("UniqueCanon: Mends (CrashScribe) nie znaleziony - bez porownania list."); return; }
                // 616b: metoda Mends.IsUniqueGear (pelne id + korony z typu przedmiotu), nie same tablice
                var mi = AccessTools.Method(t, "IsUniqueGear", new[] { typeof(ItemObject) });
                if (mi == null || mi.ReturnType != typeof(bool)) { Log.Info("UniqueCanon: Mends bez metody IsUniqueGear(ItemObject) - bez porownania list."); return; }
                var fn = (Func<ItemObject, bool>)Delegate.CreateDelegate(typeof(Func<ItemObject, bool>), mi);
                var notInMends = new List<string>();
                var extra = new List<string>();
                int known = 0;
                foreach (var it in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (it == null || it.StringId == null) continue;
                    bool m = fn(it), c = IsCensusId(it.StringId);
                    if (c) known++;
                    if (c && !m) notInMends.Add(it.StringId);
                    else if (m && !c) extra.Add(it.StringId);
                }
                notInMends.Sort(StringComparer.Ordinal);
                extra.Sort(StringComparer.Ordinal);
                if (notInMends.Count == 0 && extra.Count == 0) { Log.Info("UniqueCanon: Mends zgodny (" + known + " wzorow z limitem 1 w danych gry - ta sama lista)."); return; }
                Log.Info("UniqueCanon: Mends rozni sie o " + (notInMends.Count + extra.Count) + " (AKTUALIZUJ OBIE RAZEM: Armoury RotUniques + CrashScribe Mends.UniqueIds): unikaty poza Mends "
                         + notInMends.Count + Sample(notInMends) + "; Mends lapie poza lista unikatow " + extra.Count + Sample(extra) + ".");
            }
            catch (Exception e) { Log.Error("UniqueCanon.MendsDiff", e); }
        }

        private static string Sample(List<string> l)
        {
            if (l.Count == 0) return "";
            const int max = 15;
            return " (" + string.Join(", ", l.Take(max).ToArray()) + (l.Count > max ? ", ... +" + (l.Count - max).ToString(CultureInfo.InvariantCulture) : "") + ")";
        }
    }
}
