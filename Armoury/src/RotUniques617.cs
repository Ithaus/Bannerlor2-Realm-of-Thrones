using System.Collections.Generic;

namespace Armoury
{
    /// <summary>
    /// 617b NAZWY WLASNE = UNIKAT (generowany: tools/rot_uniques617.py, spis docs/ROT-UNIKATY-617.md). O unikacie decyduje NAZWA widoczna
    /// w grze: imie osoby (PersonIds, limit 1), zakon o stalej liczbie czlonkow (OrderIds, limit = liczba czlonkow, pierwszenstwo czlonkow
    /// z kanonu - OrderMembers) albo nazwa szlacheckiego rodu z gry (HouseIds, limit 1, pierwszenstwo czlonkow rodu). Klucze MCM:
    /// UniqueProperNames617 (osoby i zakony), UniqueHouseGear617 (rody).
    /// </summary>
    internal static class RotUniques617
    {
        // osoby: id -> wlasciciel do tabeli imion UniqueCanon (pusty = bez pana)
        internal static readonly Dictionary<string, string> PersonIds = new Dictionary<string, string>
        {
            { "dunc_helmet", "" }, { "dunc_helmet2", "" }, { "harlaw_gauntlets", "Harras Harlaw" },
            { "harlaw_pauldrons2", "Harras Harlaw" }, { "harras_armor", "Harras Harlaw" }, { "harras_boots", "Harras Harlaw" },
            { "harras_helmet", "Harras Harlaw" }, { "manderly_helmet5", "Marlon Manderly" }, { "manderly_lord_armor2", "Marlon Manderly" },
            { "vardis_armor", "Vardis Egen" }, { "vardis_boots", "Vardis Egen" }, { "vardis_gloves", "Vardis Egen" },
            { "vardis_helmet", "Vardis Egen" }, { "vardis_shoulders", "Vardis Egen" }, { "vargo_armor", "Vargo Hoat" },
            { "vargo_boots", "Vargo Hoat" }, { "vargo_cloak", "Vargo Hoat" }, { "vargo_helmet", "Vargo Hoat" },
        };

        // zakony: id -> klucz zakonu
        internal static readonly Dictionary<string, string> OrderIds = new Dictionary<string, string>
        {
            { "dayne_armor", "kingsguard" }, { "dayne_boots", "kingsguard" }, { "dayne_gloves", "kingsguard" }, { "dayne_helmet", "kingsguard" },
            { "dorne_armor3", "sandsnakes" }, { "dorne_helmet8", "sandsnakes" }, { "dorne_shoulders4", "sandsnakes" }, { "dorne_shoulders7", "sandsnakes" },
            { "kg_armor", "kingsguard" }, { "kg_armor2", "kingsguard" }, { "kg_boots", "kingsguard" }, { "kg_boots2", "kingsguard" },
            { "kg_helmet", "kingsguard" }, { "kg_helmet2", "kingsguard" }, { "kingsguard_bracers", "kingsguard" }, { "kingsguard_bracers2", "kingsguard" },
            { "kingsguard_gloves", "kingsguard" }, { "kingsguard_gloves_with_bracers", "kingsguard" }, { "kingsguard_horse_armor", "kingsguard" }, { "kingsguard_pauldrons", "kingsguard" },
            { "kingsguard_pauldrons2", "kingsguard" }, { "kingsguard_pauldrons_with_cloak", "kingsguard" }, { "kingsguard_pauldrons_with_cloak2", "kingsguard" }, { "rainbow_cloak", "rainbow" },
            { "targ_kingsguard_shoulders", "kingsguard" },
        };

        // zakon -> limit sztuk kazdego wzoru (liczba czlonkow)
        internal static readonly Dictionary<string, int> OrderLimit = new Dictionary<string, int>
        {
            { "kingsguard", 7 },
            { "rainbow", 7 },
            { "sandsnakes", 8 },
        };

        // zakon -> czlonkowie z kanonu (pelne imiona jak w grze; pierwszenstwo przy podziale sztuk)
        internal static readonly Dictionary<string, string[]> OrderMembers = new Dictionary<string, string[]>
        {
            { "kingsguard", new[] { "Barristan Selmy", "Jaime Lannister", "Arys Oakheart", "Meryn Trant", "Boros Blount", "Mandon Moore", "Preston Greenfield", "Balon Swann", "Osmund Kettleblack", "Loras Tyrell", "Sandor Clegane", "Arthur Dayne", "Gerold Hightower", "Oswell Whent", "Jonothor Darry", "Lewyn Martell" } },
            { "rainbow", new[] { "Loras Tyrell", "Brienne of Tarth", "Emmon Cuy", "Robar Royce", "Parmen Crane", "Bryce Caron", "Guyard Morrigen" } },
            { "sandsnakes", new[] { "Obara Sand", "Nymeria Sand", "Tyene Sand", "Sarella Sand", "Elia Sand", "Obella Sand", "Dorea Sand", "Loreza Sand" } },
        };

        // rody: id -> nazwa rodu (cale slowo w nazwie rodu w grze)
        internal static readonly Dictionary<string, string> HouseIds = new Dictionary<string, string>
        {
            { "arryn_archer_armor", "Arryn" }, { "arryn_archer_helmet", "Arryn" }, { "arryn_boots", "Arryn" }, { "arryn_chausses", "Arryn" },
            { "arryn_gambeson", "Arryn" }, { "arryn_gloves", "Arryn" }, { "arryn_helmet", "Arryn" }, { "arryn_pauldrons", "Arryn" },
            { "arryn_pauldrons2", "Arryn" }, { "arryn_pauldrons_cape", "Arryn" }, { "arryn_pauldrons_cape2", "Arryn" }, { "arryn_shield", "Arryn" },
            { "arryn_winged_armor", "Arryn" }, { "baratheon_antler_helmet", "Baratheon" }, { "baratheon_archers_helmet", "Baratheon" }, { "baratheon_barbute", "Baratheon" },
            { "baratheon_boots", "Baratheon" }, { "baratheon_cloak", "Baratheon" }, { "baratheon_gambeson", "Baratheon" }, { "baratheon_helmet", "Baratheon" },
            { "baratheon_helmet3", "Baratheon" }, { "baratheon_helmet_with_mail", "Baratheon" }, { "baratheon_king_clothes", "Baratheon" }, { "baratheon_plate_gloves", "Baratheon" },
            { "baratheon_shield", "Baratheon" }, { "baratheon_shield2", "Baratheon" }, { "baratheon_shoulder", "Baratheon" }, { "baratheon_spear", "Baratheon" },
            { "blackwood_armor", "Blackwood" }, { "blackwood_armor2", "Blackwood" }, { "blackwood_armor3", "Blackwood" }, { "blackwood_boots", "Blackwood" },
            { "blackwood_boots2", "Blackwood" }, { "blackwood_cloak", "Blackwood" }, { "blackwood_cloak2", "Blackwood" }, { "blackwood_gloves", "Blackwood" },
            { "blackwood_helmet", "Blackwood" }, { "blackwood_helmet2", "Blackwood" }, { "blackwood_helmet3", "Blackwood" }, { "blackwood_lord_armor", "Blackwood" },
            { "bolton_armor", "Bolton" }, { "bolton_boots", "Bolton" }, { "bolton_boots2", "Bolton" }, { "bolton_gauntlets", "Bolton" },
            { "bolton_gorget", "Bolton" }, { "bolton_gorget_bevor", "Bolton" }, { "bolton_helmet", "Bolton" }, { "bolton_helmet2", "Bolton" },
            { "bolton_helmet3", "Bolton" }, { "bolton_kite_shield", "Bolton" }, { "bolton_knight_armor", "Bolton" }, { "bolton_knight_helmet", "Bolton" },
            { "bolton_knight_pauldrons", "Bolton" }, { "bolton_knight_pauldrons_with_cloak", "Bolton" }, { "bolton_oval_shield", "Bolton" }, { "bolton_plate", "Bolton" },
            { "bolton_plate_boots", "Bolton" }, { "bolton_sallet", "Bolton" }, { "bolton_shield", "Bolton" }, { "bolton_spear", "Bolton" },
            { "bracken_armor", "Bracken" }, { "bracken_boots", "Bracken" }, { "bracken_cloak", "Bracken" }, { "bracken_cloak2", "Bracken" },
            { "bracken_gloves", "Bracken" }, { "bracken_gorget", "Bracken" }, { "bracken_heavy_armor", "Bracken" }, { "bracken_heavy_boots", "Bracken" },
            { "bracken_heavy_helmet", "Bracken" }, { "bracken_helmet", "Bracken" }, { "bracken_lord_armor", "Bracken" }, { "celtigar_armor", "Celtigar" },
            { "celtigar_boots", "Celtigar" }, { "celtigar_gloves", "Celtigar" }, { "celtigar_greaves", "Celtigar" }, { "celtigar_helmet", "Celtigar" },
            { "celtigar_knight_armor", "Celtigar" }, { "celtigar_knight_helmet", "Celtigar" }, { "celtigar_lord_armor", "Celtigar" }, { "celtigar_pauldrons", "Celtigar" },
            { "celtigar_pauldrons2", "Celtigar" }, { "celtigar_shoulders", "Celtigar" }, { "cerwin_armor", "Cerwyn" }, { "cerwin_boots", "Cerwyn" },
            { "cerwin_cloak", "Cerwyn" }, { "cerwin_helmet", "Cerwyn" }, { "dany_sash", "Targaryen" }, { "dayne_armor2", "Dayne" },
            { "dayne_armor3", "Dayne" }, { "dayne_gloves2", "Dayne" }, { "dayne_helmet2", "Dayne" }, { "dayne_helmet3", "Dayne" },
            { "dayne_helmet4", "Dayne" }, { "dayne_leather_boots", "Dayne" }, { "dayne_mace", "Dayne" }, { "dayne_pauldrons", "Dayne" },
            { "dayne_plate", "Dayne" }, { "dayne_plate_boots", "Dayne" }, { "dayne_plate_gloves", "Dayne" }, { "dayne_shield", "Dayne" },
            { "dayne_shoulders", "Dayne" }, { "dondarion_armor", "Dondarrion" }, { "dondarion_armor2", "Dondarrion" }, { "dondarion_boots", "Dondarrion" },
            { "dondarion_boots2", "Dondarrion" }, { "dondarion_coif", "Dondarrion" }, { "dondarion_gloves", "Dondarrion" }, { "dondarion_gloves2", "Dondarrion" },
            { "dondarion_helmet", "Dondarrion" }, { "dondarion_helmet2", "Dondarrion" }, { "dondarion_helmet3", "Dondarrion" }, { "dondarion_leather", "Dondarrion" },
            { "dondarion_pauldrons", "Dondarrion" }, { "dorne_armor", "Martell" }, { "dreadguard_armor", "Bolton" }, { "dreadguard_boots", "Bolton" },
            { "dreadguard_bracers", "Bolton" }, { "dreadguard_helmet", "Bolton" }, { "dreadguard_pauldrons", "Bolton" }, { "frey_armor", "Frey" },
            { "frey_boots", "Frey" }, { "frey_gorget", "Frey" }, { "frey_helmet", "Frey" }, { "frey_helmet2", "Frey" },
            { "frey_helmet3", "Frey" }, { "glover_armor", "Glover" }, { "glover_helmet", "Glover" }, { "glover_pauldrons", "Glover" },
            { "gold_cloak_armor", "Clegane" }, { "gold_cloak_boots", "Clegane" }, { "gold_cloak_bracers", "Clegane" }, { "gold_cloak_helmet", "Clegane" },
            { "gold_cloak_pauldrons", "Clegane" }, { "grafton_armor", "Grafton" }, { "grafton_axe", "Grafton" }, { "grafton_billhook", "Grafton" },
            { "grafton_boots", "Grafton" }, { "grafton_gloves", "Grafton" }, { "grafton_helmet", "Grafton" }, { "grafton_helmet2", "Grafton" },
            { "grafton_helmet3", "Grafton" }, { "grafton_plate", "Grafton" }, { "grafton_plate2", "Grafton" }, { "grafton_plated_boots", "Grafton" },
            { "grafton_shield", "Grafton" }, { "grafton_shoulders", "Grafton" }, { "grafton_shoulders2", "Grafton" }, { "grafton_shoulders3", "Grafton" },
            { "grafton_spear", "Grafton" }, { "greyjoy_armor", "Greyjoy" }, { "greyjoy_gambeson", "Greyjoy" }, { "greyjoy_shield", "Greyjoy" },
            { "harlaw_boots", "Harlaw" }, { "harlaw_gambeson", "Harlaw" }, { "harlaw_gloves", "Harlaw" }, { "harlaw_helmet", "Harlaw" },
            { "harlaw_helmet2", "Harlaw" }, { "harlaw_pauldrons", "Harlaw" }, { "harlaw_plate", "Harlaw" }, { "hightower_armor", "Hightower" },
            { "hightower_barbute", "Hightower" }, { "hightower_bracers", "Hightower" }, { "hightower_garb", "Hightower" }, { "hightower_great_helmet", "Hightower" },
            { "hightower_lord_armor", "Hightower" }, { "hightower_shoulders", "Hightower" }, { "hightower_surcoat", "Hightower" }, { "jon_snow_gorget", "Stark" },
            { "karstark_armor", "Karstark" }, { "karstark_boots", "Karstark" }, { "karstark_coif", "Karstark" }, { "karstark_coif_down", "Karstark" },
            { "karstark_gorget", "Karstark" }, { "karstark_lord_armor", "Karstark" }, { "lan_knight_armor", "Lannister" }, { "lan_knight_boots", "Lannister" },
            { "lannister_armor", "Lannister" }, { "lannister_boots", "Lannister" }, { "lannister_bracers_with_gloves", "Lannister" }, { "lannister_cape", "Lannister" },
            { "lannister_gambeson", "Lannister" }, { "lannister_gloves", "Lannister" }, { "lannister_helm_light", "Lannister" }, { "lannister_helm_open", "Lannister" },
            { "lannister_helmet", "Lannister" }, { "lannister_kite_shield", "Lannister" }, { "lannister_light_armor", "Lannister" }, { "lannister_lion_top", "Lannister" },
            { "lannister_noble_armor", "Lannister" }, { "lannister_noble_gorget", "Lannister" }, { "lannister_noble_top", "Lannister" }, { "lannister_noble_vam", "Lannister" },
            { "lannister_officer_armor", "Lannister" }, { "lannister_officer_paul", "Lannister" }, { "lannister_paul", "Lannister" }, { "lannister_pauldrons_cape", "Lannister" },
            { "lannister_pauldrons_with_cape", "Lannister" }, { "lannister_plate_gloves", "Lannister" }, { "lannister_scout_armor", "Lannister" }, { "lannister_shield", "Lannister" },
            { "lannister_soldier_armor", "Lannister" }, { "lannister_soldier_armor2", "Lannister" }, { "lannister_sword", "Lannister" }, { "lannister_top", "Lannister" },
            { "mallister_armor", "Mallister" }, { "mallister_armor2", "Mallister" }, { "mallister_boots", "Mallister" }, { "mallister_dagger", "Mallister" },
            { "mallister_gloves", "Mallister" }, { "mallister_gloves2", "Mallister" }, { "mallister_hammer", "Mallister" }, { "mallister_helmet", "Mallister" },
            { "mallister_helmet2", "Mallister" }, { "mallister_helmet3", "Westerling" }, { "mallister_pauldrons", "Mallister" }, { "mallister_plate", "Mallister" },
            { "mallister_plated_boots", "Mallister" }, { "mallister_plated_boots2", "Mallister" }, { "mallister_shield", "Mallister" }, { "mallister_shoulders", "Mallister" },
            { "mallister_sword", "Mallister" }, { "manderly_armor", "Manderly" }, { "manderly_boots", "Manderly" }, { "manderly_bracers", "Manderly" },
            { "manderly_bracers2", "Manderly" }, { "manderly_chainmail", "Manderly" }, { "manderly_gorget", "Manderly" }, { "manderly_heater_shield", "Manderly" },
            { "manderly_heavy_gloves", "Manderly" }, { "manderly_heavy_shoulders", "Manderly" }, { "manderly_helmet", "Manderly" }, { "manderly_helmet2", "Manderly" },
            { "manderly_helmet3", "Manderly" }, { "manderly_helmet4", "Manderly" }, { "manderly_leather_armor", "Manderly" }, { "manderly_light_armor", "Manderly" },
            { "manderly_lord_armor", "Manderly" }, { "manderly_lord_gloves", "Manderly" }, { "manderly_lord_shoulders", "Manderly" }, { "manderly_lord_sword", "Manderly" },
            { "manderly_pauldrons", "Manderly" }, { "manderly_plate", "Manderly" }, { "manderly_plated_boots", "Manderly" }, { "manderly_shield", "Manderly" },
            { "manderly_shoulders", "Manderly" }, { "manderly_spear", "Manderly" }, { "manderly_spear2", "Manderly" }, { "manderly_sword", "Manderly" },
            { "manderly_trident", "Manderly" }, { "martell_plate", "Martell" }, { "martell_scimitar", "Martell" }, { "martell_shield", "Martell" },
            { "martell_sword", "Martell" }, { "mormont_armor", "Mormont" }, { "mormont_boots", "Mormont" }, { "mormont_bracers", "Mormont" },
            { "mormont_helmet", "Mormont" }, { "mormont_lord_helmet", "Mormont" }, { "mormont_pauldrons", "Mormont" }, { "mormont_shield", "Mormont" },
            { "north_plate2", "Stark" }, { "northern_sword", "Stark" }, { "padded_horse_armor1", "Arryn" }, { "padded_horse_armor10", "Baratheon" },
            { "padded_horse_armor2", "Bolton" }, { "padded_horse_armor3", "Greyjoy" }, { "padded_horse_armor4", "Lannister" }, { "padded_horse_armor5", "Martell" },
            { "padded_horse_armor6", "Stark" }, { "padded_horse_armor7", "Targaryen" }, { "padded_horse_armor8", "Tully" }, { "padded_horse_armor9", "Tyrell" },
            { "reach_armor3", "Tyrell" }, { "rot_horse_armor10", "Tully" }, { "rot_horse_armor11", "Tyrell" }, { "rot_horse_armor12", "Arryn" },
            { "rot_horse_armor13", "Lannister" }, { "rot_horse_armor17", "Manderly" }, { "rot_horse_armor18", "Dayne" }, { "rot_horse_armor19", "Clegane" },
            { "rot_horse_armor20", "Royce" }, { "rot_horse_armor22", "Bracken" }, { "rot_horse_armor23", "Blackwood" }, { "rot_horse_armor28", "Dondarrion" },
            { "rot_horse_armor29", "Yronwood" }, { "rot_horse_armor3", "Baratheon" }, { "rot_horse_armor4", "Bolton" }, { "rot_horse_armor5", "Greyjoy" },
            { "rot_horse_armor6", "Hightower" }, { "rot_horse_armor8", "Targaryen" }, { "rot_horse_armor9", "Targaryen" }, { "rot_horse_mail", "Stark" },
            { "rot_horse_mail2", "Stark" }, { "rot_horse_saddle3", "Stark" }, { "royce_armor", "Royce" }, { "royce_armor_female", "Royce" },
            { "royce_barbute", "Royce" }, { "royce_pauldrons", "Royce" }, { "royce_pauldrons_female", "Royce" }, { "stark_armor_2", "Stark" },
            { "stark_armor_4", "Stark" }, { "stark_boots_1", "Stark" }, { "stark_boots_2", "Stark" }, { "stark_dagger", "Stark" },
            { "stark_gambeson", "Stark" }, { "stark_helmet", "Stark" }, { "stark_helmet_2", "Stark" }, { "stark_helmet_3", "Stark" },
            { "stark_horse_armor", "Stark" }, { "stark_horse_armor2", "Stark" }, { "stark_knight_armor", "Stark" }, { "stark_knight_armor_2", "Stark" },
            { "stark_knight_bevor", "Stark" }, { "stark_knight_gauntlets", "Stark" }, { "stark_knight_greaves", "Stark" }, { "stark_knight_helm", "Stark" },
            { "stark_knight_helm_2", "Stark" }, { "stark_lord_armor", "Stark" }, { "stark_lord_armor2", "Stark" }, { "stark_lord_boots", "Stark" },
            { "stark_lord_boots2", "Stark" }, { "stark_lord_bracers", "Stark" }, { "stark_lord_bracers2", "Stark" }, { "stark_lord_helmet", "Stark" },
            { "stark_lord_helmet2", "Stark" }, { "stark_lord_pauldrons", "Stark" }, { "stark_lord_pauldrons2", "Stark" }, { "stark_lord_pauldrons_cloak", "Stark" },
            { "stark_lord_pauldrons_cloak2", "Stark" }, { "stark_plate_boots", "Stark" }, { "stark_shield", "Stark" }, { "stark_sword_1", "Stark" },
            { "targ_plate", "Targaryen" }, { "targ_shield", "Targaryen" }, { "targaryen_shield2", "Targaryen" }, { "targaryen_shield3", "Targaryen" },
            { "tarly_armor", "Tarly" }, { "tarly_gambeson", "Tarly" }, { "tarly_garb", "Tarly" }, { "tarly_gloves", "Tarly" },
            { "tarly_gorget", "Tarly" }, { "tarly_guard_helmet", "Tarly" }, { "tarly_helmet", "Tarly" }, { "tarly_light_armor", "Tarly" },
            { "tarly_light_armor2", "Tarly" }, { "tarly_pauldrons", "Tarly" }, { "tarly_soldier_armor", "Tarly" }, { "tarth_armor", "Tarth" },
            { "tarth_armor2", "Tarth" }, { "tarth_coif", "Tarth" }, { "tarth_gloves", "Tarth" }, { "tarth_helmet", "Tarth" },
            { "tarth_helmet2", "Tarth" }, { "tarth_helmet3", "Tarth" }, { "tarth_shoulders", "Tarth" }, { "tully_cape", "Tully" },
            { "tully_coif", "Tully" }, { "tully_gorget", "Tully" }, { "tully_helmet", "Tully" }, { "tully_lord_gorget", "Tully" },
            { "tully_scale_armor", "Tully" }, { "tully_shoes", "Tully" }, { "tully_shoulders", "Tully" }, { "tyrell_bracers", "Tyrell" },
            { "tyrell_helmet", "Tyrell" }, { "tyrell_shield", "Tyrell" }, { "umber_armor", "Umber" }, { "umber_armor2", "Umber" },
            { "umber_boots", "Royce" }, { "umber_boots2", "Umber" }, { "umber_cloak", "Umber" }, { "umber_cloak2", "Umber" },
            { "umber_gloves", "Umber" }, { "umber_helmet", "Umber" }, { "umber_helmet2", "Umber" }, { "velaryon_armor", "Velaryon" },
            { "velaryon_axe", "Velaryon" }, { "velaryon_bracers", "Velaryon" }, { "velaryon_cutlass", "Velaryon" }, { "velaryon_helmet", "Velaryon" },
            { "velaryon_pauldrons", "Velaryon" }, { "velaryon_soldier_armor", "Velaryon" }, { "velaryon_soldier_bracers", "Velaryon" }, { "velaryon_soldier_helmet", "Velaryon" },
            { "velaryon_soldier_pauldrons", "Velaryon" }, { "west_archer_gorget", "Lannister" }, { "westerling_armor", "Westerling" }, { "westerling_armor2", "Westerling" },
            { "westerling_axe", "Westerling" }, { "westerling_boots", "Westerling" }, { "westerling_gloves", "Westerling" }, { "westerling_hammer", "Westerling" },
            { "westerling_helmet", "Westerling" }, { "westerling_helmet2", "Westerling" }, { "westerling_helmet3", "Westerling" }, { "westerling_mace", "Westerling" },
            { "westerling_pauldrons", "Westerling" }, { "westerling_plated_boots", "Westerling" }, { "westerling_shield", "Westerling" }, { "westerling_shoulders", "Westerling" },
            { "yronwood_plate", "Yronwood" }, { "yronwood_sword", "Yronwood" },
        };
    }
}
