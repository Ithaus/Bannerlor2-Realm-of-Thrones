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
    ///    stworzony z szablonu, ktory nie jest bohaterem (Brienne = ROTwanderer9, Sandor = ROTwanderer3); dziecko i kopia z CreateFrom maja
    ///    OriginalCharacter = postac-bohater i NIE sa kandydatami (Rhaelle w sukni Daenerys, Hobert w zbroi Mace'a). Gdy kandydatow jest kilku -
    ///    tabela imion OwnerNames. Bez kandydata = "bez pana". Mapa liczona przy pierwszym spisie kampanii i zapisana (arm_uniq_owner).
    /// W 616a tylko lista i pomiar (UniqueCensus); UniqueGear/UniqueLaw/UniqueSpoils przechodza na Canon w 616b.
    /// </summary>
    internal static class UniqueCanon
    {
        private static HashSet<string> _limited;                 // limit 1, bez VS (budowa raz na sesje)
        private static readonly List<string> _missing = new List<string>();   // id z listy bez przedmiotu w danych gry
        private static int _crowns;
        private static Dictionary<string, string> _owner;        // id -> StringId wlasciciela ("" = bez pana); null = jeszcze nie liczone
        private static readonly Dictionary<string, Hero> _ownerHero = new Dictionary<string, Hero>();
        private static bool _ownerLoaded;

        // Wlasciciele wedlug imienia (rozszerzone UniqueLaw.Owners). Klucz = pelne id albo poczatek id (pierwszy pasujacy wygrywa - pelne id
        // przed prefiksami), wartosc = fragmenty imienia w kolejnosci pierwszenstwa, rozdzielone '|'. Melisandre bez Kinvary (ma wlasna suknie).
        private static readonly string[][] OwnerNames = {
            new[] { "ned_clothes", "Eddard|Ned Stark" },
            new[] { "robb_crown", "Robb" },
            new[] { "sansa_crown", "Sansa" },
            new[] { "baratheon_crown", "Robert Baratheon|Stannis" },
            new[] { "baratheon_hammer", "Robert Baratheon" },
            new[] { "joffrey_crown", "Joffrey|Tommen" },
            new[] { "euron_", "Euron" },
            new[] { "bolton_sword", "Roose" },
            new[] { "ygritte_armor", "Ygritte" },
            new[] { "wildling_medium_armor", "Tormund" },
            new[] { "lion_sword", "Jaime" },
            new[] { "barristan_sword", "Barristan" },
            new[] { "viper_spear", "Oberyn" },
            new[] { "houndskull", "Sandor" },
            new[] { "bull_helmet", "Gendry" },
            new[] { "gendry_hammer", "Gendry" },
            new[] { "needle", "Arya" },
            new[] { "lightbringer", "Stannis" },
            new[] { "mountain_", "Gregor" },
            new[] { "renly_", "Renly" },
            new[] { "melisandre_", "Melisandre" },
            new[] { "lyanna_", "Lyanna Mormont" },
            new[] { "mace_", "Mace" },
            new[] { "dany_", "Daenerys" },
            new[] { "margaery_", "Margaery" },
            new[] { "jaime_", "Jaime" },
            new[] { "brienne_", "Brienne" },
            new[] { "loras_", "Loras" },
            new[] { "blackfish_", "Brynden|Blackfish" },
            new[] { "podrick_", "Podrick" },
            new[] { "bronn_", "Bronn" },
            new[] { "ramsay_", "Ramsay" },
            new[] { "cersei_", "Cersei" },
            new[] { "stannis_", "Stannis" },
            new[] { "nightking_", "Night King" },
            new[] { "hound_", "Sandor" },
            new[] { "tyrion_", "Tyrion" },
            new[] { "varys_", "Varys" },
            new[] { "baelish_", "Baelish|Petyr" },
            new[] { "rhaegar_", "Rhaegar" },
        };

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
            return IsLimited(id) ? 1 : int.MaxValue;
        }

        internal static string BuildLine()
        {
            return "UniqueCanon: " + Limited.Count + " wzorow z limitem 1 (w tym koron " + _crowns + "), stal valyrianska " + ValyrianBlades.AllIds.Count()
                   + " wzorow (ValyrianBlades), typy bez limitu: prefiksy " + RotUniques.UniformPrefixes.Length + " + id " + RotUniques.UniformIds.Count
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

        /// <summary>Postac z kanonu: bohater z XML albo wedrowiec z szablonu-nie-bohatera. Kopia z CreateFrom bohatera (dziecko, krewny BK) - nie.</summary>
        internal static bool CanonBody(Hero h)
        {
            try
            {
                var co = h != null ? h.CharacterObject : null;
                if (co == null) return false;
                var o = co.OriginalCharacter;
                return o == null || o.HeroObject == null;
            }
            catch { return false; }
        }

        /// <summary>Uzupelnia mape wlascicieli o wzory bez wpisu (pierwszy spis kampanii; nowy wzor po aktualizacji listy). Zwraca, ile dopisano.</summary>
        internal static int EnsureOwners(out int lord, out int none)
        {
            lord = 0; none = 0;
            var todo = Limited.Where(id => _owner == null || !_owner.ContainsKey(id)).ToList();
            if (todo.Count == 0) return 0;
            if (_owner == null) _owner = new Dictionary<string, string>();
            var need = new HashSet<string>(todo);
            // posiadacze z kanonu: szablon XML i biezace zestawy
            var holders = new Dictionary<string, List<Hero>>();
            var bodies = new List<Hero>();
            Action<Hero> scan = h =>
            {
                if (h == null || !CanonBody(h)) return;
                bodies.Add(h);
                var seen = new HashSet<string>();
                Action<Equipment> eqScan = eq =>
                {
                    if (eq == null) return;
                    for (int s = 0; s <= 9; s++)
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
                    var ro = FRoster != null ? FRoster.GetValue(h.CharacterObject) as MBEquipmentRoster : null;
                    if (ro != null && ro.AllEquipments != null) foreach (var eq in ro.AllEquipments) eqScan(eq);
                }
                catch { }
                foreach (var eq in ValyrianBlades.Sets(h)) eqScan(eq);
            };
            foreach (var h in Hero.AllAliveHeroes) scan(h);
            foreach (var h in Hero.DeadOrDisabledHeroes) scan(h);
            foreach (var id in todo)
            {
                List<Hero> l; holders.TryGetValue(id, out l);
                // tabela imion rozstrzyga sama: nikogo o tym imieniu (Ygritte nie zyje w tej kampanii) = bez pana, nie "ktokolwiek, kto nosi"
                bool named;
                Hero pick = ByName(id, bodies, l, out named);
                if (!named && id == "durrandons_grief") pick = HouseHead("Dondarrion");
                if (!named && pick == null && l != null && l.Count > 0)
                    pick = l.OrderBy(x => x.Clan != null && x.Clan.Leader == x ? 0 : 1).ThenBy(x => x.IsAlive ? 0 : 1)
                            .ThenBy(x => x.StringId, StringComparer.Ordinal).First();
                _owner[id] = pick != null ? pick.StringId : "";
                if (pick != null) { _ownerHero[id] = pick; lord++; } else none++;
            }
            return todo.Count;
        }

        /// <summary>Tabela imion: postac z kanonu o tym imieniu (pierwszy fragment, ktory kogos znajduje); posiadacz przed nie-posiadaczem,
        /// bohater z XML przed wedrowcem, zywy przed martwym, potem najnizszy StringId. named = id ma wpis w tabeli (wtedy null = bez pana).</summary>
        private static Hero ByName(string id, List<Hero> bodies, List<Hero> holders, out bool named)
        {
            named = false;
            string parts = null;
            for (int i = 0; i < OwnerNames.Length && parts == null; i++)
                if (id == OwnerNames[i][0] || (OwnerNames[i][0].EndsWith("_", StringComparison.Ordinal) && id.StartsWith(OwnerNames[i][0], StringComparison.Ordinal)))
                    parts = OwnerNames[i][1];
            if (parts == null) return null;
            named = true;
            foreach (var part in parts.Split('|'))
            {
                if (part.Length == 0) continue;
                var hit = bodies.Where(h => NameHas(h, part)).ToList();
                if (hit.Count == 0) continue;
                return hit.OrderBy(h => holders != null && holders.Contains(h) ? 0 : 1)
                          .ThenBy(h => { try { return h.CharacterObject.OriginalCharacter == null ? 0 : 1; } catch { return 1; } })
                          .ThenBy(h => h.IsAlive ? 0 : 1).ThenBy(h => h.StringId, StringComparer.Ordinal).First();
            }
            return null;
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
                foreach (var c in Clan.All)
                {
                    if (c == null || c.Name == null || c.Leader == null) continue;
                    if (c.Name.ToString().IndexOf(house, StringComparison.OrdinalIgnoreCase) >= 0) return c.Leader;
                }
            }
            catch { }
            return null;
        }

        internal static bool OwnersFromSave { get { return _ownerLoaded; } }

        // ------------------------------------------------------------ zgodnosc list
        /// <summary>(1) stal valyrianska: kazdy wzor rejestru ValyrianBlades jest na liscie unikatow (RotUniques/AddIds) i nie jest typem; zaden unikat
        /// z limitem 1 o nazwie "Valyrian" (bron) nie jest poza rejestrem - rozjazd = ERROR "UniqueCanon: VS niezgodne". (2) Mends (CrashScribe, osobna
        /// DLL) - prefiksy i id czytane refleksja; roznica tylko w logu (616b wyrowna liste Mends).</summary>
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
                var pre = AccessTools.Field(t, "UniquePrefixes");
                var ids = AccessTools.Field(t, "UniqueIds");
                var p = pre != null ? pre.GetValue(null) as string[] : null;
                var i = ids != null ? ids.GetValue(null) as string[] : null;
                if (p == null || i == null) { Log.Info("UniqueCanon: Mends bez pol UniquePrefixes/UniqueIds - bez porownania list."); return; }
                Func<string, bool> mends = id => id != null && (Array.IndexOf(i, id) >= 0 || p.Any(x => id.StartsWith(x, StringComparison.Ordinal)));
                var notInMends = Limited.Where(id => !mends(id)).OrderBy(x => x, StringComparer.Ordinal).ToList();
                var extra = new List<string>();
                foreach (var it in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                    if (it != null && mends(it.StringId) && !IsLimited(it.StringId)) extra.Add(it.StringId);
                extra.Sort(StringComparer.Ordinal);
                if (notInMends.Count == 0 && extra.Count == 0) { Log.Info("UniqueCanon: Mends zgodny (" + p.Length + " prefiksow, " + i.Length + " id)."); return; }
                Log.Info("UniqueCanon: Mends rozni sie o " + (notInMends.Count + extra.Count) + " (Mends " + p.Length + " prefiksow + " + i.Length + " id; wyrowna 616b): unikaty poza Mends "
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
