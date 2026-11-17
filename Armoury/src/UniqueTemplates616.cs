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
    /// Przy kazdym wczytaniu (szablony zyja w pamieci procesu; LegendaryLaw.OnSession, po SweepTemplates, przed TroopFit - wymogi jednostek z koncowego
    /// szablonu; NIE w OnSubModuleLoad - pamiec 23.10) kazdy unikat z UniqueCanon (limit 1, bez stali valyrianskiej - te zdejmuje LegendaryLaw) w kazdym
    /// MBEquipmentRoster (szablony jednostek, bohaterow i zestawy EquipmentSet) zamienia sie na UniqueLaw.StandInFor (ten sam typ, tier nie wyzszy,
    /// kultura postaci szablonu, inaczej kultura zestawu). Szablon wlasciciela tez: jego cialo w zapisie ma juz sztuke, a dzieci (CreateFrom - ten sam
    /// obiekt szablonu) nie dostana kopii. Posiadacza z XML liczy UniqueCanon z kopii sprzed czystek (CaptureTemplates).
    /// POMIJANE: szablony wedrowcow (nie-bohater, occupation Wanderer - Brienne ROTwanderer9, Sandor ROTwanderer3...): postac kanonu pojawia sie
    /// z szablonu stopniowo i ma przyjsc w swoim sprzecie (UniqueCompanions pilnuje, by wzor zyl raz); kon i uprzaz (sloty 10-11) poza prawem.
    /// Klucz MCM UniqueGearLawEnabled. Log: "UniqueCanon: szablony - N podmian w M wzorach (jednostki A, szablony bohaterow B)".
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
            var wanderer = new HashSet<MBEquipmentRoster>();
            foreach (var co in MBObjectManager.Instance.GetObjectTypeList<CharacterObject>())
            {
                if (co == null) continue;
                MBEquipmentRoster ro = null;
                try { ro = FRoster != null ? FRoster.GetValue(co) as MBEquipmentRoster : null; } catch { }
                if (ro == null) continue;
                bool w = false;
                try { w = !co.IsHero && co.Occupation == Occupation.Wanderer; } catch { }
                if (w) { wanderer.Add(ro); continue; }
                CharacterObject was;
                if (!owner.TryGetValue(ro, out was) || (was.OriginalCharacter != null && co.OriginalCharacter == null)) owner[ro] = co;
            }
            int swaps = 0, gone = 0, unitSwaps = 0, heroSwaps = 0, skippedWanderer = 0, rosters = 0;
            var ids = new Dictionary<string, int>();
            var done = new HashSet<Equipment>();   // zestaw wspoldzielony (EquipmentSet dodany do kilku postaci) - raz
            foreach (var wr in wanderer)          // zestaw wedrowca wspoldzielony z innym szablonem - nietkniety (wedrowiec ma przyjsc w swoim sprzecie)
                foreach (var eq in wr.AllEquipments) if (eq != null) done.Add(eq);
            foreach (var ro in MBObjectManager.Instance.GetObjectTypeList<MBEquipmentRoster>())
            {
                if (ro == null || ro.AllEquipments == null) continue;
                if (wanderer.Contains(ro)) { if (Has(ro)) skippedWanderer++; continue; }
                CharacterObject co;
                owner.TryGetValue(ro, out co);
                bool unit = co != null && !co.IsHero;
                BasicCultureObject cul = null;
                try { cul = co != null && co.Culture != null ? (BasicCultureObject)co.Culture : ro.EquipmentCulture; } catch { }
                bool touched = false;
                foreach (var eq in ro.AllEquipments)
                {
                    if (eq == null || !done.Add(eq)) continue;
                    for (int sl = 0; sl <= 9; sl++)
                    {
                        ItemObject it;
                        try { it = eq[(EquipmentIndex)sl].Item; } catch { continue; }
                        if (it == null || !UniqueGear.Is(it)) continue;
                        var sub = UniqueLaw.StandInFor(it, cul);
                        eq[(EquipmentIndex)sl] = sub != null ? new EquipmentElement(sub) : default(EquipmentElement);
                        swaps++; touched = true;
                        if (sub == null) gone++;
                        if (unit) unitSwaps++; else heroSwaps++;
                        int c; ids.TryGetValue(it.StringId, out c); ids[it.StringId] = c + 1;
                    }
                }
                if (touched) rosters++;
            }
            Log.Info("UniqueCanon: szablony - " + swaps + " podmian w " + rosters + " wzorach (jednostki " + unitSwaps + ", szablony bohaterow i zestawy " + heroSwaps
                     + (gone > 0 ? "; bez zamiennika - slot pusty " + gone : "") + "; szablony wedrowcow z unikatem pominiete " + skippedWanderer + ")"
                     + (ids.Count > 0 ? ": " + string.Join(", ", ids.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Take(25)
                                                                   .Select(kv => kv.Key + " x" + kv.Value).ToArray()) + (ids.Count > 25 ? ", ... +" + (ids.Count - 25) : "") : "") + ".");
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
