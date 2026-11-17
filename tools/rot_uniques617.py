"""617b - NAZWY WLASNE = UNIKAT (Jeff 17.11: "Wszystko ma byc unikatem co ma nazwy wlasne - zabierz zolnierzom i usun, a daj im zamienniki").
Generator Armoury/src/RotUniques617.cs (+ docs/ROT-UNIKATY-617.md) z danych ROT w folderze gry (tylko odczyt XML).
Regula: o unikacie decyduje NAZWA WIDOCZNA W GRZE (tekst z ROT-Core Languages/EN, inaczej tekst po {=..} w XML) - jak 05.10
("Northern Leather Boots to nie unikat, to buty z Polnocy"). Samo id z imieniem (jon_snow_boots, jonsnow_*, jaime_clothes, podrick_armor2)
NIE robi unikatu.
 - OSOBA (limit 1): imie postaci w nazwie, ktorego sito 05.10/616 nie zlapalo - lista PERSON_ADD (z wlascicielem do tabeli imion).
 - ZAKON o stalej liczbie czlonkow: limit = liczba czlonkow (Gwardia Krolewska 7, Teczowa Gwardia 7, Zmijowe Bekarcice 8) - ORDERS.
 - ROD (limit 1): nazwa szlacheckiego rodu z gry (spclans.xml, is_noble, nie bandyci/najemnicy/mniejsze frakcje) jako cale slowo w nazwie.
   Nazwy miejsc (Casterly Rock, Dragonstone...) i ludow - nie.
Bez zmian (typ, bez limitu): giant_ (rasa), whitewalker_ / White Walker * (Inni - rasa), luki z surowca, Straz Miejska goldcloak_*,
smoki (zwierze, nie sprzet - ich liczba to sprawa ROT-Dragon; zamiennika nie ma).
Uzycie: python tools/rot_uniques617.py  (z katalogu repo; folder gry - sciezka GAME ponizej)."""
import os, re, glob, collections
import xml.etree.ElementTree as ET

GAME = r"C:/Program Files (x86)/Steam/steamapps/common/Mount & Blade II Bannerlord/Modules"
REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MODS = ["ROT-Content", "ROT-Core", "ROT-Dragon", "ROT-Map", "ROTBattleAtmosphere", "ROT_AIInfluence_Compat", "ROT_Hideouts", "BKROTPatch"]

# --- obecne listy (RotUniques.cs) - zeby nie dublowac
def cs_set(src, name):
    m = re.search(r"\b" + name + r"\b[^{]*\{(.*?)\};", src, re.S)
    return set(re.findall(r'"([^"]+)"', m.group(1))) if m else set()
rot = open(os.path.join(REPO, "Armoury", "src", "RotUniques.cs"), encoding="utf-8").read()
OLD = cs_set(rot, "Ids") | cs_set(rot, "AddIds")
UNI_PREF = sorted(cs_set(rot, "UniformPrefixes"))
UNI_IDS = cs_set(rot, "UniformIds")
vb = open(os.path.join(REPO, "Armoury", "src", "ValyrianBlades.cs"), encoding="utf-8").read()
VS = cs_set(vb, "Named") | cs_set(vb, "Serial")

def uniform(i):
    return i in UNI_IDS or any(i.startswith(p) for p in UNI_PREF)

# --- teksty EN
lang = {}
for f in glob.glob(os.path.join(GAME, "*", "ModuleData", "Languages", "EN", "*.xml")):
    try:
        for s in ET.parse(f).getroot().iter("string"):
            if s.get("id"): lang[s.get("id")] = s.get("text") or ""
    except Exception: pass

def shown(raw):
    raw = raw or ""
    m = re.match(r"\{=([^}]*)\}(.*)", raw)
    if m:
        t = lang.get(m.group(1))
        return (t if t is not None else m.group(2)).strip()
    return raw.strip()

items, clans = {}, []
for mod in MODS:
    for f in glob.glob(os.path.join(GAME, mod, "ModuleData", "**", "*.xml"), recursive=True):
        try: root = ET.parse(f).getroot()
        except Exception: continue
        for el in root.iter():
            if el.tag in ("Item", "CraftedItem") and el.get("id"):
                t = el.get("Type") or "Crafted"
                items[el.get("id")] = dict(id=el.get("id"), name=shown(el.get("name")), type=t)
            elif el.tag == "Faction" and el.get("id") and el.get("is_noble") == "true" \
                    and el.get("is_bandit") != "true" and el.get("is_outlaw") != "true" and el.get("is_minor_faction") != "true" \
                    and el.get("is_mafia") != "true" and el.get("is_clan_type_mercenary") != "true":
                clans.append(shown(el.get("name")))

# --- osoby (limit 1): imie w nazwie widocznej; wlasciciel do tabeli imion UniqueCanon (pusty = bez pana)
PERSON_ADD = collections.OrderedDict([
    ("dunc_helmet", ""), ("dunc_helmet2", ""),                       # Dunk (Ser Duncan the Tall) - postaci nie ma w swiecie: bez pana
    ("harras_armor", "Harras Harlaw"), ("harras_helmet", "Harras Harlaw"), ("harras_boots", "Harras Harlaw"),
    ("harlaw_pauldrons2", "Harras Harlaw"), ("harlaw_gauntlets", "Harras Harlaw"),
    ("manderly_lord_armor2", "Marlon Manderly"), ("manderly_helmet5", "Marlon Manderly"),
    ("vardis_armor", "Vardis Egen"), ("vardis_helmet", "Vardis Egen"), ("vardis_boots", "Vardis Egen"),
    ("vardis_shoulders", "Vardis Egen"), ("vardis_gloves", "Vardis Egen"),
    ("vargo_armor", "Vargo Hoat"), ("vargo_helmet", "Vargo Hoat"), ("vargo_cloak", "Vargo Hoat"), ("vargo_boots", "Vargo Hoat"),
])
# --- zakony o stalej liczbie czlonkow: slowo w nazwie widocznej -> (klucz, limit, czlonkowie z kanonu - pierwszenstwo)
ORDERS = [
    ("Kingsguard", "kingsguard", 7, ["Barristan Selmy", "Jaime Lannister", "Arys Oakheart", "Meryn Trant", "Boros Blount", "Mandon Moore",
                                     "Preston Greenfield", "Balon Swann", "Osmund Kettleblack", "Loras Tyrell", "Sandor Clegane", "Arthur Dayne",
                                     "Gerold Hightower", "Oswell Whent", "Jonothor Darry", "Lewyn Martell"]),
    ("Rainbow Guard", "rainbow", 7, ["Loras Tyrell", "Brienne of Tarth", "Emmon Cuy", "Robar Royce", "Parmen Crane", "Bryce Caron", "Guyard Morrigen"]),
    ("Sandsnake", "sandsnakes", 8, ["Obara Sand", "Nymeria Sand", "Tyene Sand", "Sarella Sand", "Elia Sand", "Obella Sand", "Dorea Sand", "Loreza Sand"]),
]
# rody: nazwa z gry, pierwsze slowo przed ',' (Baratheon,Renly -> Baratheon); tylko jedno slowo z wielkiej litery
NOT_HOUSE = {"Snow", "Others", "Pirates", "Hunter", "Fell", "Stout", "Piper", "Reed", "Lo", "Cox", "Giantsbane", "Sixskins", "Stone", "Rivers",
             "Sand", "Storm", "Hill", "Waters", "Flowers", "Pyke"}
houses = set()
for c in clans:
    w = re.split(r"[,\-]", c)[0].strip()
    if re.fullmatch(r"[A-Z][a-z]+", w) and w not in NOT_HOUSE: houses.add(w)
SKIP_TYPES = {"Horse", "Goods", "Animal", "Banner", "Book"}

person, order, house = {}, {}, {}
for i, it in sorted(items.items()):
    n, t = it["name"], it["type"]
    if t in SKIP_TYPES or i in VS: continue
    if i in PERSON_ADD: person[i] = PERSON_ADD[i]; continue
    hit = None
    for word, key, lim, _ in ORDERS:
        if re.search(r"\b" + re.escape(word) + r"\b", n): hit = key; break
    if hit: order[i] = hit; continue
    # 617b: mundur domu Clegane (gold_cloak_*, rot_horse_armor19) byl na liscie Ids, ale jako typ (Uniform 616) - teraz rod
    former_uniform = i.startswith("gold_cloak_") or i == "rot_horse_armor19"
    if (i in OLD and not former_uniform) or uniform(i): continue
    h = [w for w in houses if re.search(r"\b" + re.escape(w) + r"\b", n)]
    if h: house[i] = sorted(h)[0]

# --- RotUniques617.cs
def block(pairs, per=4):
    out = []
    for k in range(0, len(pairs), per):
        out.append("            " + " ".join(pairs[k:k + per]))
    return out
cs = ["using System.Collections.Generic;", "", "namespace Armoury", "{", "    /// <summary>",
      "    /// 617b NAZWY WLASNE = UNIKAT (generowany: tools/rot_uniques617.py, spis docs/ROT-UNIKATY-617.md). O unikacie decyduje NAZWA widoczna",
      "    /// w grze: imie osoby (PersonIds, limit 1), zakon o stalej liczbie czlonkow (OrderIds, limit = liczba czlonkow, pierwszenstwo czlonkow",
      "    /// z kanonu - OrderMembers) albo nazwa szlacheckiego rodu z gry (HouseIds, limit 1, pierwszenstwo czlonkow rodu). Klucze MCM:",
      "    /// UniqueProperNames617 (osoby i zakony), UniqueHouseGear617 (rody).", "    /// </summary>",
      "    internal static class RotUniques617", "    {",
      "        // osoby: id -> wlasciciel do tabeli imion UniqueCanon (pusty = bez pana)",
      "        internal static readonly Dictionary<string, string> PersonIds = new Dictionary<string, string>", "        {"]
cs += block(['{ "%s", "%s" },' % (k, v) for k, v in person.items()], 3)
cs += ["        };", "",
       "        // zakony: id -> klucz zakonu",
       "        internal static readonly Dictionary<string, string> OrderIds = new Dictionary<string, string>", "        {"]
cs += block(['{ "%s", "%s" },' % (k, v) for k, v in sorted(order.items())], 4)
cs += ["        };", "",
       "        // zakon -> limit sztuk kazdego wzoru (liczba czlonkow)",
       "        internal static readonly Dictionary<string, int> OrderLimit = new Dictionary<string, int>", "        {"]
cs += ['            { "%s", %d },' % (key, lim) for _, key, lim, _ in ORDERS]
cs += ["        };", "",
       "        // zakon -> czlonkowie z kanonu (pelne imiona jak w grze; pierwszenstwo przy podziale sztuk)",
       "        internal static readonly Dictionary<string, string[]> OrderMembers = new Dictionary<string, string[]>", "        {"]
for _, key, lim, mem in ORDERS:
    cs.append('            { "%s", new[] { %s } },' % (key, ", ".join('"%s"' % m for m in mem)))
cs += ["        };", "",
       "        // rody: id -> nazwa rodu (cale slowo w nazwie rodu w grze)",
       "        internal static readonly Dictionary<string, string> HouseIds = new Dictionary<string, string>", "        {"]
cs += block(['{ "%s", "%s" },' % (k, v) for k, v in sorted(house.items())], 4)
cs += ["        };", "    }", "}", ""]
open(os.path.join(REPO, "Armoury", "src", "RotUniques617.cs"), "w", encoding="utf-8", newline="").write("\r\n".join(cs))

# --- CrashScribe Mends (osobna DLL, "AKTUALIZUJ OBIE RAZEM"): ta sama lista 617b w dwoch zbiorach - recenzja 617 (kanon 1): Mends.IsUniqueGear
# pyta klucze MCM Armoury (UniqueProperNames617 - osoby i zakony, UniqueHouseGear617 - rody) przez ArmouryFloat, jak Armoury UniqueCanon
names = sorted(set(person) | set(order))
hids = sorted(set(house))
ms = ["namespace CrashScribe", "{", "    // 617b (generowany: tools/rot_uniques617.py) - nazwy wlasne = unikat. Ta sama lista co Armoury RotUniques617, w dwoch zbiorach pod",
      "    // kluczami MCM Armoury: UniqueNames617 (osoby, zakony - UniqueProperNames617), UniqueHouse617 (rody - UniqueHouseGear617); Mends.IsUniqueGear617.",
      "    internal static partial class Mends", "    {"]
for nm, ids in (("UniqueNames617", names), ("UniqueHouse617", hids)):
    ms += ["        private static readonly System.Collections.Generic.HashSet<string> %s = new System.Collections.Generic.HashSet<string>" % nm, "        {"]
    for k in range(0, len(ids), 6): ms.append("            " + ", ".join('"%s"' % x for x in ids[k:k + 6]) + ",")
    ms += ["        };", ""]
ms += ["    }", "}", ""]
open(os.path.join(REPO, "CrashScribe", "src", "Mends617.cs"), "w", encoding="utf-8", newline="").write("\r\n".join(ms))

# --- spis do docs
byh = collections.Counter(house.values())
md = ["# Unikaty 617b - nazwy wlasne (generowany: tools/rot_uniques617.py)", "",
      "Regula (Jeff 17.11): przedmiot z imieniem osoby, nazwa rodu albo wlasna nazwa w NAZWIE WIDOCZNEJ W GRZE = unikat.",
      "Osoba i rod - 1 sztuka; zakon o stalej liczbie czlonkow - tyle sztuk, ilu czlonkow. Zolnierze dostaja zamiennik (ta sama klasa, tier nie wyzszy, bez nazwy wlasnej).",
      "", "Razem: osoby %d, zakony %d, rody %d (w %d rodach)." % (len(person), len(order), len(house), len(byh)), "",
      "## Osoby (limit 1)", "", "| id | nazwa w grze | wlasciciel |", "|---|---|---|"]
md += ["| `%s` | %s | %s |" % (k, items[k]["name"], v or "bez pana") for k, v in person.items() if k in items]
md += ["", "## Zakony", "", "| id | nazwa w grze | zakon (limit) |", "|---|---|---|"]
lims = {key: lim for _, key, lim, _ in ORDERS}
md += ["| `%s` | %s | %s (%d) |" % (k, items[k]["name"], v, lims[v]) for k, v in sorted(order.items())]
md += ["", "## Rody (limit 1)", "", "| rod | ile wzorow | wzory |", "|---|---|---|"]
for h, c in byh.most_common():
    md.append("| %s | %d | %s |" % (h, c, ", ".join("`%s` (%s)" % (k, items[k]["name"]) for k, v in sorted(house.items()) if v == h)))
open(os.path.join(REPO, "docs", "ROT-UNIKATY-617.md"), "w", encoding="utf-8", newline="").write("\r\n".join(md) + "\r\n")
print("osoby", len(person), "zakony", len(order), "rody", len(house), "w", len(byh), "rodach;", dict(byh.most_common()))
missing = [k for k in PERSON_ADD if k not in items]
if missing: print("BRAK w danych:", missing)
