using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// 616b (Jeff 17.11: "czy nie mamy unikatow x10 - usuwaj takie rzeczy jak Brienne armor, jesli jest wiecej niz 1"; docs/PROJEKT-616-UNIKATY.md 3/616b).
    /// SZABLONY BEZ UNIKATOW - zrodlo kopii nr 4 z audytu: dane ROT wpisaly unikaty do szablonow (Mormontowie - zbroja Lyanny, najemnicy ROT_mercenary1/2/4/5 -
    /// zbroja Jaime'a, edukacja dzieci NW - rekawice Renly'ego, losowane szablony Innych wight_bat_template_*, rodowe EquipmentSet z lords.xslt: Hightower,
    /// Lyanna, Clegane). Kazdy rekrut, zolnierz w bitwie, dziecko i nowy lord z takiego szablonu to kolejna sztuka z niczego.
    /// Przy kazdym wczytaniu (kazda gra buduje szablony od nowa z XML - MBObjectManager.Init; LegendaryLaw.OnSession, po SweepTemplates, przed TroopFit - wymogi jednostek z koncowego
    /// szablonu; NIE w OnSubModuleLoad - pamiec 23.10) kazdy unikat z UniqueCanon (limit 1, bez stali valyrianskiej - te zdejmuje LegendaryLaw) w kazdym
    /// MBEquipmentRoster (szablony jednostek, bohaterow i zestawy EquipmentSet) zamienia sie na UniqueLaw.StandInFor (ten sam typ, tier nie wyzszy,
    /// kultura postaci szablonu, inaczej kultura zestawu). Szablon wlasciciela tez: jego cialo w zapisie ma juz sztuke, a dzieci (CreateFrom - ten sam
    /// obiekt szablonu) nie dostana kopii. Posiadacza z XML liczy UniqueCanon z kopii sprzed czystek (CaptureTemplates).
    /// SZABLONY WEDROWCOW (nie-bohater, occupation Wanderer): postac kanonu pojawia sie z szablonu stopniowo i ma przyjsc w swoim sprzecie
    /// (UniqueCompanions pilnuje, by wzor zyl raz) - zostaja TYLKO jej wlasne unikaty wedlug tabeli imion (UniqueCanon.NamedOwnerIs: Brienne ROTwanderer9 -
    /// brienne_*, Jaime ROTwanderer1 - lion_sword, Sandor ROTwanderer3 - hound_*). Recenzja 616b: cudze unikaty w szablonach wedrowcow (Kinvara - suknia
    /// Melisandre, Shadow Shwani i Alyssa Storm - Renly, Aemon Vezos - zbroja Rhaegara, Ser Duncan - Lyanna, Rodrik Cassel - Ned) dawaly kopie z niczego
    /// przy kazdym pojawieniu i odrodzeniu - schodza jak w innych szablonach. Kon i uprzaz (sloty 10-11) poza prawem.
    /// Klucz MCM UniqueGearLawEnabled. Log: "UniqueCanon: szablony - N podmian w M wzorach (jednostki A, szablony bohaterow B, wedrowcy C)".
    /// </summary>
    internal static class UniqueTemplates616
    {
        private static readonly System.Reflection.FieldInfo FRoster = AccessTools.Field(typeof(BasicCharacterObject), "_equipmentRoster");

        internal static void Sweep()
        {
            var s = Settings.Current;
            if (s == null || !s.UniqueGearLawEnabled) { Log.Info("UniqueCanon: szablony - prawo unikatow wylaczone (Unique Gear Law Enabled), bez czystki."); return; }
            // szablon -> postac (kultura i rodzaj); wedrowcy pomijani
            var owner = new Dictionary<MBEquipmentRoster, CharacterObject>();
            var wanderer = new Dictionary<MBEquipmentRoster, CharacterObject>();
            foreach (var co in MBObjectManager.Instance.GetObjectTypeList<CharacterObject>())
            {
                if (co == null) continue;
                MBEquipmentRoster ro = null;
                try { ro = FRoster != null ? FRoster.GetValue(co) as MBEquipmentRoster : null; } catch { }
                if (ro == null) continue;
                bool w = false;
                try { w = !co.IsHero && co.Occupation == Occupation.Wanderer; } catch { }
                if (w) { if (!wanderer.ContainsKey(ro)) wanderer[ro] = co; continue; }
                CharacterObject was;
                if (!owner.TryGetValue(ro, out was) || (was.OriginalCharacter != null && co.OriginalCharacter == null)) owner[ro] = co;
            }
            int swaps = 0, gone = 0, unitSwaps = 0, heroSwaps = 0, wandSwaps = 0, keptWanderer = 0, keptKin = 0, rosters = 0;
            var ids = new Dictionary<string, int>();
            var g617 = new Dictionary<string, int[]>();   // 617b: grupa -> [jednostki, szablony bohaterow i zestawy, wedrowcy]
            var done = new HashSet<Equipment>();   // zestaw wspoldzielony (EquipmentSet dodany do kilku postaci) - raz
            // wedrowcy PIERWSI: zestaw wspoldzielony z innym szablonem zachowuje wlasne unikaty wedrowca (done - drugi szablon go nie rusza)
            var order = wanderer.Keys.Concat(MBObjectManager.Instance.GetObjectTypeList<MBEquipmentRoster>().Where(r => r != null && !wanderer.ContainsKey(r))).ToList();
            foreach (var ro in order)
            {
                if (ro == null || ro.AllEquipments == null) continue;
                CharacterObject co;
                CharacterObject wco;
                bool isW = wanderer.TryGetValue(ro, out wco);
                if (isW) co = wco; else owner.TryGetValue(ro, out co);
                string wname = null;
                if (isW) { try { wname = co.Name != null ? co.Name.ToString() : null; } catch { } }
                bool unit = co != null && !co.IsHero && !isW;
                Hero tplHero = null;   // recenzja 617 (kanon 5): szablon bohatera - rzecz jego rodu zostaje (kazdy bohater rodu nosi swoja)
                if (co != null && co.IsHero && !isW) { try { tplHero = co.HeroObject; } catch { } }
                BasicCultureObject cul = null;
                try { cul = co != null && co.Culture != null ? (BasicCultureObject)co.Culture : ro.EquipmentCulture; } catch { }
                bool touched = false;
                foreach (var eq in ro.AllEquipments)
                {
                    if (eq == null || !done.Add(eq)) continue;
                    for (int sl = 0; sl <= 11; sl++)   // 617b: takze uprzaz (11) - Clegane/Kingsguard Horse Armor; kon (10) - zaden kon nie jest na liscie
                    {
                        ItemObject it;
                        try { it = eq[(EquipmentIndex)sl].Item; } catch { continue; }
                        if (it == null || !UniqueGear.Is(it)) continue;
                        if (isW && UniqueCanon.NamedOwnerIs(it.StringId, wname)) { keptWanderer++; continue; }
                        // recenzja 617 (kod 3): wedrowiec kanonu zatrzymuje tez rzeczy swojego rodu i zakonu (Jaime Lannister - lannister_noble_armor,
                        // Theon Greyjoy - greyjoy_armor, Ser Beric Karstark - karstark_armor); nadmiar ponad limit zakonu - spis 616c
                        if (isW && UniqueCanon.KinByName(it.StringId, wname)) { keptWanderer++; continue; }
                        if (tplHero != null && UniqueCanon.HouseOf(it.StringId) != null && UniqueCanon.IsKin(it.StringId, tplHero)) { keptKin++; continue; }
                        var sub = UniqueLaw.StandInFor(it, cul);
                        eq[(EquipmentIndex)sl] = sub != null ? new EquipmentElement(sub) : default(EquipmentElement);
                        swaps++; touched = true;
                        if (sub == null) gone++;
                        if (isW) wandSwaps++; else if (unit) unitSwaps++; else heroSwaps++;
                        int c; ids.TryGetValue(it.StringId, out c); ids[it.StringId] = c + 1;
                        var g = UniqueCanon.Group617(it.StringId);
                        if (g != null) { int[] gc; if (!g617.TryGetValue(g, out gc)) g617[g] = gc = new int[4]; gc[isW ? 2 : unit ? 0 : 1]++; if (sub == null) gc[3]++; }
                    }
                }
                if (touched) rosters++;
            }
            Log.Info("UniqueCanon: szablony - " + swaps + " podmian w " + rosters + " wzorach (jednostki " + unitSwaps + ", szablony bohaterow i zestawy " + heroSwaps
                     + ", cudze w szablonach wedrowcow " + wandSwaps
                     + (gone > 0 ? "; bez zamiennika - slot pusty " + gone : "") + "; wlasne unikaty wedrowcow kanonu zostawione " + keptWanderer + "; rzeczy rodu w szablonach bohaterow tego rodu zostawione " + keptKin + ")"
                     + (ids.Count > 0 ? ": " + string.Join(", ", ids.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Take(25)
                                                                   .Select(kv => kv.Key + " x" + kv.Value).ToArray()) + (ids.Count > 25 ? ", ... +" + (ids.Count - 25) : "") : "") + ".");
            Log.Info("Unikaty 617b (szablony): podmiany nazw wlasnych u zolnierzy i w szablonach - "
                     + (g617.Count == 0 ? "brak" : string.Join(", ", g617.OrderBy(x => x.Key, StringComparer.Ordinal)
                         .Select(x => x.Key + ": jednostki " + x.Value[0] + ", szablony bohaterow/zestawy " + x.Value[1] + ", wedrowcy " + x.Value[2] + ", bez zamiennika (slot pusty) " + x.Value[3]).ToArray())) + ".");
        }

        /// <summary>Recenzja 616b (LegendaryLaw.SweepTemplates): szablony wedrowcow (nie-bohater, occupation Wanderer) - roster -> postac.</summary>
        internal static Dictionary<MBEquipmentRoster, CharacterObject> WandererRosters()
        {
            var d = new Dictionary<MBEquipmentRoster, CharacterObject>();
            foreach (var co in MBObjectManager.Instance.GetObjectTypeList<CharacterObject>())
            {
                if (co == null) continue;
                try
                {
                    if (co.IsHero || co.Occupation != Occupation.Wanderer) continue;
                    var ro = FRoster != null ? FRoster.GetValue(co) as MBEquipmentRoster : null;
                    if (ro != null && !d.ContainsKey(ro)) d[ro] = co;
                }
                catch { }
            }
            return d;
        }

        /// <summary>Recenzja 616b: wedrowiec kanonu zatrzymuje w szablonie swoj unikat (Jaime ROTwanderer1 - lion_sword) -
        /// wzor z UniqueCanon (bez stali valyrianskiej) i tabela imion wskazuje te postac.</summary>
        internal static bool WandererKeeps(CharacterObject co, ItemObject it)
        {
            try
            {
                if (co == null || it == null) return false;
                if (co.IsHero || co.Occupation != Occupation.Wanderer || !UniqueGear.Is(it)) return false;
                string nm = co.Name != null ? co.Name.ToString() : null;
                return UniqueCanon.NamedOwnerIs(it.StringId, nm) || UniqueCanon.KinByName(it.StringId, nm);   // recenzja 617 (kod 3): tez rod / zakon
            }
            catch { return false; }
        }

        private static bool Has(MBEquipmentRoster ro)
        {
            foreach (var eq in ro.AllEquipments)
            {
                if (eq == null) continue;
                for (int sl = 0; sl <= 9; sl++)
                {
                    try { if (UniqueGear.Is(eq[(EquipmentIndex)sl].Item)) return true; } catch { }
                }
            }
            return false;
        }
    }
}
