using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>
    /// 617c KLINGI RODOWE (Jeff 17.11: "mieczy valyrianskiej stali bylo wiecej w Westeros niz 17, mowi o tym ksiazka, i to samo w Essos").
    /// W ksiazkach stal valyrianska ma wiele starych domow Westeros (ok. 200 ostrzy) i stara krew Wolnych Miast (Volantis, Lys, magistrowie, Qohor);
    /// ROT dal swiatu 17 kling. Regula (jedna dla AI i gracza; kultura rodu, nie krolestwo - krolestwa sie zmieniaja; tier z gry w chwili nadania):
    ///  - rod szlachecki (nie bandyci, nie pomniejsza frakcja / najemnicy, nie wyeliminowany) z zywa glowa rodu;
    ///  - kultura Westeros (Dorne, Polnoc, Ziemie Korony, Smocza Skala, Reach, Dorzecze, Ziemie Burzy, Zelazne Wyspy, Dolina, Zachod) i tier 4+,
    ///    albo kultura Wolnego Miasta (Braavos, Lys, Myr, Lorath, Norvos, Pentos, Qohor, Tyrosh, Volantis) i tier 3+ (szlachta z krwia Valyrii);
    ///    Dothrakowie, Qarth, Ibben, Sarnor, Yi Ti, Wyspy Letnie, Ghis, Wolni Ludzie, Nocna Straz, Skagos, wygnancy Targaryenow - nie;
    ///  - rod nie ma klingi: zaden zywy czlonek nie niesie stali valyrianskiej (nazwanej ani seryjnej) i rod nie jest wlascicielem klingi ze stanu
    ///    startowego (Ice, Heartsbane, Red Rain... nawet zgubionej).
    /// Glowa rodu dostaje JEDNA bezimienna klinge (Serial; wybor wzoru stalym skrotem FNV z StringId rodu: Westeros koa_sword_tier_5 i _2.._7,
    /// dwureczny _8 tylko tier 5+; Essos _2.._7, blue, red) droga UniqueSpoils.Give (lord AI zaklada, rod gracza - do taboru). Rejestr +1 na sztuke
    /// (spis, straznik, dziedziczenie po poleglym, cena - jak kazda klinga); bilans gramow 563c: NoteLegacy (start w gore; nowa kampania - start
    /// liczy sie przy pierwszym spisie, juz z klingami). Jednorazowo: nowa kampania przy starcie, zapis Jeffa przy pierwszym wczytaniu - znacznik
    /// arm_vs_house617 (lista rod:wzor:bohater). Klucz MCM ValyrianHouseBlades617 (wylaczony - nic i bez znacznika). Bezimienne klingi nie sa
    /// unikatami z nazwy (Serial - rejestr VS).
    /// </summary>
    internal static partial class ValyrianBlades
    {
        private static string _house617;   // null = jeszcze nie nadano; "v1|clan:item:hero;..." = nadane (takze pusta lista)

        private static readonly HashSet<string> WesterosCul617 = new HashSet<string>
        { "aserai", "battania", "crownlands", "dragonstone", "reach", "river", "stormlands", "sturgia", "vale", "vlandia" };
        private static readonly HashSet<string> FreeCityCul617 = new HashSet<string>
        { "empire", "lyseni", "myrish", "nord", "norvos", "pentoshi", "qohorik", "tyroshi", "volantine" };
        private static readonly string[] WestPool617 = { "koa_sword_tier_5", "val_steel_sword_2", "val_steel_sword_3", "val_steel_sword_4", "val_steel_sword_5",
                                                         "val_steel_sword_6", "val_steel_sword_7" };
        private static readonly string[] EssosPool617 = { "val_steel_sword_2", "val_steel_sword_3", "val_steel_sword_4", "val_steel_sword_5", "val_steel_sword_6",
                                                          "val_steel_sword_7", "val_steel_sword_blue", "val_steel_sword_red" };
        private const string GreatBlade617 = "val_steel_sword_8";   // dwureczny - tylko rod tier 5+ (Westeros)

        internal static string ExportHouse617() { return _house617 ?? ""; }
        internal static void ImportHouse617(string s) { _house617 = string.IsNullOrEmpty(s) ? null : s; }
        internal static void ResetHouse617() { _house617 = null; }

        private static uint Fnv617(string s)
        {
            uint h = 2166136261;
            foreach (char ch in s ?? "") { h ^= ch; h *= 16777619; }
            return h;
        }

        /// <summary>Koniec OnSession (rejestr gotowy): nadanie raz na kampanie. Wolane przed spisem startowym, wiec linia spisu juz je widzi.</summary>
        private static void GrantHouse617()
        {
            if (_house617 != null || _reg == null) return;
            var s = Settings.Current;
            if (s == null || !s.ValyrianHouseBlades617) { Log.Info("Stal valyrianska 617c: klingi rodowe wylaczone (Valyrian House Blades) - nic nie nadano, znacznik nie postawiony."); return; }
            try
            {
                // rody, ktore juz maja klinge: zywy czlonek niesie stal valyrianska; wlasciciel klingi ze stanu startowego (nawet zgubionej)
                var hasBlade = new HashSet<Clan>();
                foreach (var h in Hero.AllAliveHeroes)
                    if (h != null && h.Clan != null && !hasBlade.Contains(h.Clan) && Pieces(h, null).Count > 0) hasBlade.Add(h.Clan);
                foreach (var kv in _owner)
                {
                    var o = FindHero(kv.Value);
                    if (o != null && o.Clan != null) hasBlade.Add(o.Clan);
                }
                if (_tplHeroes != null)
                    foreach (var l in _tplHeroes.Values) foreach (var h in l) if (h != null && h.Clan != null) hasBlade.Add(h.Clan);

                int regBefore = _reg.Values.Sum(), west = 0, essos = 0, grams = 0, skippedHas = 0, failed = 0;
                var rec = new StringBuilder("v1|");
                var lines = new List<string>();
                try
                {
                foreach (var c in Clan.All.OrderBy(x => x.StringId, StringComparer.Ordinal))
                {
                    if (c == null || c.IsEliminated || c.IsBanditFaction || c.IsMinorFaction || c.IsClanTypeMercenary) continue;
                    var lead = c.Leader;
                    if (lead == null || !lead.IsAlive || lead.IsDisabled) continue;
                    string cul = c.Culture != null ? c.Culture.StringId : null;
                    bool w = cul != null && WesterosCul617.Contains(cul) && c.Tier >= 4;
                    bool e = cul != null && FreeCityCul617.Contains(cul) && c.Tier >= 3;
                    if (!w && !e) continue;
                    if (hasBlade.Contains(c)) { skippedHas++; continue; }
                    var pool = w ? WestPool617 : EssosPool617;
                    uint hsh = Fnv617(c.StringId);
                    string id = w && c.Tier >= 5 && hsh % 4 == 0 ? GreatBlade617 : pool[(int)(hsh % (uint)pool.Length)];
                    var it = Item(id);
                    if (it == null) { failed++; continue; }
                    UniqueSpoils.Give(lead, new EquipmentElement(it), lead, null, "617c klinga rodowa " + c.Name, "an heirloom of House " + c.Name);
                    int n; _reg.TryGetValue(id, out n); _reg[id] = n + 1;
                    int g = SteelG(id);
                    grams += g;
                    if (w) west++; else essos++;
                    rec.Append(c.StringId).Append(':').Append(id).Append(':').Append(lead.StringId).Append(';');
                    lines.Add(c.Name + " (" + cul + ", tier " + c.Tier + (c == Clan.PlayerClan ? ", rod gracza" : "") + ") -> " + id + " u " + lead.Name);
                }
                }
                finally { _house617 = rec.ToString(); }   // znacznik zawsze po probie - wyjatek w polowie nie moze dac drugiego nadania przy nastepnym wczytaniu
                _measure.Clear();
                if (grams > 0) NoteLegacy(grams, "617c klingi rodowe (" + (west + essos) + ")");
                Log.Info("Stal valyrianska 617c: klingi rodowe - " + (west + essos) + " (Westeros " + west + ", Wolne Miasta " + essos + "), "
                         + KgText(grams) + " kg stali; rejestr " + regBefore + " -> " + _reg.Values.Sum() + " klng; rody z klinga juz wczesniej pominiete " + skippedHas
                         + (failed > 0 ? "; brak wzoru w grze " + failed : "") + ".");
                if (lines.Count > 0) Log.Info("Stal valyrianska 617c: lista - " + string.Join("; ", lines.ToArray()) + ".");
            }
            catch (Exception ex) { Log.Error("ValyrianBlades.GrantHouse617", ex); }
        }
    }
}
