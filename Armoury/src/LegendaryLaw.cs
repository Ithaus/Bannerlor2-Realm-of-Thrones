using System;
using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// PRAWO LEGEND. Jeff 28.08: "legendarne bronie sa unikatowe - nie moga
    /// wszyscy wojacy w nich biegac". ROT wpisal nazwane klingi (value 100k+,
    /// Brightroar, Widow's Wail...) do SZABLONOW elitarnych jednostek - kazdy
    /// taki zolnierz rodzil sie z unikatem. Trzy ostrza tego prawa:
    /// (1) SweepTemplates przy kazdym wczytaniu: w wyposazeniu jednostek
    ///     NIE-bohaterow legenda schodzi, wchodzi najlepszy ZWYKLY odpowiednik
    ///     tej samej klasy broni (bohaterowie nosza swoje klingi dalej);
    /// (2) ReplacementFor jest uzywane tez przy spawnie misji (DragonUnmount) -
    ///     gdyby DTE ubralo szeregowego w legende ze swojego magazynu;
    /// (3) jednorazowa czystka sakw gracza: z kazdej klingi zostaje JEDEN
    ///     egzemplarz (najlepszy stan), nadwyzki znikaja.
    /// </summary>
    internal sealed class LegendaryLaw : CampaignBehaviorBase
    {
        private bool _playerCulledAll;
        private static readonly Dictionary<ItemObject, ItemObject> Repl = new Dictionary<ItemObject, ItemObject>();

        // bronie-persony BEZ wpisanego value (CraftedItem liczy wartosc z czesci,
        // wiec prog 100k ich nie lapal - stad 6 mlotow Roberta u Jeffa; audyt
        // 28.08 po ROTassets.xml). Reszta legend ma value 150k-350k i lapie sie
        // progiem.
        private static readonly HashSet<string> LegendIds = new HashSet<string>
        {
            "baratheon_hammer",   // Robert Baratheon's Hammer - jest JEDEN na swiecie
            "needle",             // Needle - igla Aryi
            "gendry_hammer",      // Gendry's Hammer
            // 616b (audyt unikatow 17.11): bronie z imieniem z UniqueCanon spoza stali valyrianskiej i spoza progu 100k - nie byly na zadnej liscie
            // (szablony zolnierzy, targi, bagaze AI, magazyny DTE)
            "lion_sword",         // Kingslayer's Sword
            "durrandons_grief",   // Durrandon's Grief
            "barristan_sword",    // miecz Barristana
            "viper_spear",        // wlocznia Oberyna
            "ice_spear",          // Ice Spear
            "dragonglass_axe"     // topor ze smoczego szkla
        };

        // SERYJNE KLINGI VALYRIANSKIE (Jeff 14.09: "czemu valyrianska stal jest
        // powszechna, jakby kazdy na rogu mogl walczyc elitarna bronia - to ma
        // byc unikatowe"). ROTassets.xml daje im value 200k, tier 6, ale
        // is_merchandise=TRUE - wiec prog "100k + NotMerchandise" je przepuszczal
        // i lezaly w workach z lupem, magazynach DTE i rekach szeregowych
        // (screen 14.09: 25 sztuk po 3% w sakwach). Decyzja z 29.08 ("maja
        // zostac zwyklym drogim sprzetem") ODWROCONA na zyczenie Jeffa.
        // Ta sama lista co CrashScribe.Mends.BladePrefixes - trzymac w zgodzie.
        private static readonly string[] LegendPrefixes = {
            "val_steel_sword_", "koa_sword_", "whyt_sword", "skull_sword"
        };

        private static bool HasLegendPrefix(string id)
        {
            if (id == null) return false;
            for (int i = 0; i < LegendPrefixes.Length; i++)
                if (id.StartsWith(LegendPrefixes[i], StringComparison.Ordinal)) return true;
            return false;
        }

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSession);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, DayProfile.Dx("LegendaryLaw (czystki, ValyrianBlades)",   // E8/0: opakowanie pomiaru (tylko log)
                delegate
                {
                    long t0 = System.Diagnostics.Stopwatch.GetTimestamp();   // NW O6 (c): stopery czesci (tylko pomiar, linia przy Stage8ProfileLog)
                    try { SweepAiArmories("dzien"); } catch { }
                    long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
                    try { SweepMarkets("dzien"); } catch { }
                    long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
                    // 177-2: spis stali valyrianskiej (straznik wedlug stanu startowego) - zaraz po czystce magazynow AI, jedno przejscie na dobe
                    try { ValyrianBlades.Daily(); } catch (Exception e) { Log.Error("ValyrianBlades.Daily", e); }
                    try { ValyrianBlades.DailyPatches(); } catch { }
                    // 616a: spis unikatow swiata (tylko pomiar) - zaraz po spisie stali valyrianskiej, to samo przejscie doby
                    try { UniqueCensus.Daily(); } catch (Exception e) { Log.Error("UniqueCensus.Daily", e); }
                    try { DayLineNw(t0, t1, t2); } catch { }
                }));
            // 616a: spis unikatow po wczytaniu - pierwsza godzina gry po starcie sesji (wozy TradeCarts juz odtworzone); pozostale godziny - jedna flaga
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, () => { try { UniqueCensus.Hourly(); } catch (Exception e) { Log.Error("UniqueCensus.Hourly", e); } });
        }

        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData("armouryLegendsCulledAll", ref _playerCulledAll);
        }

        private void OnSession(CampaignGameStarter starter)
        {
            _chStumbles = 0;   // 425a: licznik potkniec wywozu rydwanow od nowa w kazdej kampanii
            MountLaw.SessionReset();   // 425-p: strona morza misji i licznik rydwanow zdjetych jezdzcom od nowa
            try { BuildLegendSet(); } catch (Exception e) { Log.Error("LegendaryLaw.BuildLegendSet", e); }
            // 177-2: stan startowy stali valyrianskiej z szablonow postaci - PRZED SweepTemplates (ta podmienia klingi w szablonach w pamieci sesji)
            try { ValyrianBlades.CaptureTemplates(); } catch (Exception e) { Log.Error("ValyrianBlades.CaptureTemplates", e); }
            // 616b: unikaty w szablonach sprzed czystek (posiadacz z XML dla mapy wlascicieli UniqueCanon) - co gre (kazda gra buduje szablony od nowa), PRZED SweepTemplates
            try { UniqueCanon.CaptureTemplates(); } catch (Exception e) { Log.Error("UniqueCanon.CaptureTemplates", e); }
            try { SweepTemplates(); } catch (Exception e) { Log.Error("LegendaryLaw.SweepTemplates", e); }
            // 561: jednorozec / kon umarlych u zywych schodzi z szablonow jednostek - tez przed TroopFit.Run (wymogi jazdy z koncowego szablonu)
            try { DeadMounts561.SweepTemplates(); } catch (Exception e) { Log.Error("DeadMounts561.SweepTemplates", e); }
            // 616b: unikaty z imieniem (UniqueCanon) schodza z szablonow jednostek i bohaterow - tez przed TroopFit.Run
            try { UniqueTemplates616.Sweep(); } catch (Exception e) { Log.Error("UniqueTemplates616.Sweep", e); }
            try { if (!_playerCulledAll) { CullPlayerAll(); _playerCulledAll = true; } }
            catch (Exception e) { Log.Error("LegendaryLaw.Cull", e); }
            try { SweepAiArmories("wczytanie"); } catch (Exception e) { Log.Error("LegendaryLaw.SweepAiArmories", e); }
            try { SweepWorld(); } catch (Exception e) { Log.Error("LegendaryLaw.SweepWorld", e); }
            try { LockLegendPieces(); } catch (Exception e) { Log.Error("LegendaryLaw.LockLegendPieces", e); }
            try { LegendTwins.Hide(); } catch (Exception e) { Log.Error("LegendTwins.Hide", e); }   // m96-wzory: blizniacze klingi legend ("Dual", ta sama siatka, zaden przedmiot) - jak czesci legendy (LegendTwinPiecesHidden)
            // 177-2: rejestr i spis stali valyrianskiej - na koncu, po wszystkich czystkach (krytyka 177 pkt 6: kolejnosc nie zalezy od sluchaczy)
            try { ValyrianBlades.OnSession(); } catch (Exception e) { Log.Error("ValyrianBlades.OnSession", e); }
            // 616a: jedna lista unikatow (UniqueCanon) i kontrola zgodnosci z ValyrianBlades i Mends; spis czeka na pierwsza godzine gry
            try { UniqueCensus.OnSession(); } catch (Exception e) { Log.Error("UniqueCensus.OnSession", e); }
            // wyrownanie skilli jednostek MUSI isc PO sweepie legend - inaczej
            // policzyloby wymogi z klingi, ktora za chwile znika z szablonu
            try { TroopFit.Run(); } catch (Exception e) { Log.Error("TroopFit.Run", e); }
        }

        /// <summary>KUZNIA NIE POWIELA LEGEND (Jeff: "jak wykuje, to moze byc
        /// wiecej niz jedna - popraw to"). Czesci skladowe legendarnych klng
        /// (brightroar_blade itd.) znikaja z projektownika kuzni - bez klingi
        /// Brightroara nie zlozysz Brightroara. Czesc WSPOLDZIELONA ze zwykla
        /// bronia zostaje widoczna (nie psujemy normalnego kucia) - wystarczy,
        /// ze choc jedna dedykowana czesc legendy jest ukryta.</summary>
        private static void LockLegendPieces()
        {
            var fHide = AccessTools.Field(typeof(CraftingPiece), "<IsHiddenOnDesigner>k__BackingField");
            if (fHide == null) { Log.Info("LegendaryLaw: brak pola IsHiddenOnDesigner - kucia nie blokuje."); return; }

            // czesci uzywane przez ZWYKLE przedmioty - tych nie wolno ukryc
            var common = new HashSet<CraftingPiece>();
            foreach (var it in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
            {
                if (it == null || IsLegend(it) || it.WeaponDesign == null) continue;
                var used = it.WeaponDesign.UsedPieces;
                if (used == null) continue;
                foreach (var el in used)
                    if (el != null && el.CraftingPiece != null) common.Add(el.CraftingPiece);
            }

            int locked = 0, shared = 0;
            foreach (var it in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
            {
                if (!IsLegend(it) || it.WeaponDesign == null) continue;
                var used = it.WeaponDesign.UsedPieces;
                if (used == null) continue;
                foreach (var el in used)
                {
                    var p = el != null ? el.CraftingPiece : null;
                    if (p == null || p.IsHiddenOnDesigner) continue;
                    if (common.Contains(p)) { shared++; continue; }
                    fHide.SetValue(p, true);
                    locked++;
                }
            }
            if (locked > 0)
                Log.Info("LegendaryLaw: " + locked + " dedykowanych czesci legend ukrytych w kuzni (wspoldzielonych pominieto "
                         + shared + ") - legend NIE da sie wykuc.");
        }

        /// <summary>ZERO NA START (Jeff: "wyzeruj start i save'a - wykuc mozna,
        /// kupic nie: nie da sie kupic 5 mieczy Aryi"). Przy kazdym wczytaniu:
        /// (1) kazda legenda dostaje NotMerchandise - nigdy wiecej w zaopatrzeniu
        /// sklepow (kucie wlasnorecznie w kuzni ZOSTAJE dozwolone);
        /// (2) targi wszystkich osad czyszczone z zalegajacych legend;
        /// (3) bagaze partii AI czyszczone (u gracza robi to CullPlayerAll).</summary>
        private static void SweepWorld()
        {
            int flagged = 0, offShelves = 0, offBags = 0;
            try
            {
                var fMerch = AccessTools.Field(typeof(ItemObject), "<NotMerchandise>k__BackingField");
                if (fMerch != null)
                    foreach (var it in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                        if (IsLegend(it) && !it.NotMerchandise) { fMerch.SetValue(it, true); flagged++; }
            }
            catch (Exception e) { Log.Error("LegendaryLaw.flag", e); }
            try
            {
                foreach (var st in TaleWorlds.CampaignSystem.Settlements.Settlement.All)
                {
                    var roster = st != null ? st.ItemRoster : null;
                    if (roster == null) continue;
                    for (int i = roster.Count - 1; i >= 0; i--)
                    {
                        var el = roster.GetElementCopyAtIndex(i);
                        if (!IsLegend(el.EquipmentElement.Item) || el.Amount <= 0) continue;
                        if (ValyrianBlades.Is(el.EquipmentElement.Item)) continue;   // 177-2: stal valyrianska - spis (kopia -> zwykla stal), prawdziwa klinga zostaje na polce
                        // 616b: bron z imieniem z UniqueCanon (Needle, mlot Roberta, Kingslayer's Sword...) - sprzedana lezy na polce (Jeff 04.10, jak czystka
                        // Mends Z16-1c); kopie ponad 1 liczy i zamienia spis 616c, nie kasujemy tu jedynej sztuki
                        if (UniqueGear.Is(el.EquipmentElement.Item)) continue;
                        roster.AddToCounts(el.EquipmentElement, -el.Amount);
                        offShelves += el.Amount;
                    }
                }
            }
            catch (Exception e) { Log.Error("LegendaryLaw.shelves", e); }
            try { SweepMarkets("wczytanie"); } catch (Exception e) { Log.Error("LegendaryLaw.SweepMarkets", e); }
            try
            {
                foreach (var mp in MobileParty.All)
                {
                    if (mp == null || mp == MobileParty.MainParty || mp.ItemRoster == null) continue;
                    var roster = mp.ItemRoster;
                    for (int i = roster.Count - 1; i >= 0; i--)
                    {
                        var el = roster.GetElementCopyAtIndex(i);
                        var it2 = el.EquipmentElement.Item;
                        if (it2 == null || el.Amount <= 0) continue;
                        // slonie-towar w bagazach AI tez precz (Jeff 29.08:
                        // "slonie ma Zlota Kompania" - jej bojowe zyja
                        // w szablonach, nie w workach)
                        bool elephant = it2.StringId != null
                            && (it2.StringId == "elephant" || it2.StringId.StartsWith("rot_elephant"));
                        if (!elephant && !IsLegend(it2)) continue;
                        if (ValyrianBlades.Is(it2)) continue;   // 177-2: jak wyzej - stal valyrianska w taborze AI jest prawdziwa (odlozona), kopie lapie spis
                        if (UniqueGear.Is(it2)) continue;   // 616b: jak wyzej - bron z imieniem odlozona do taboru (UniqueSpoils.Park) zostaje; nadmiar - spis 616c
                        roster.AddToCounts(el.EquipmentElement, -el.Amount);
                        offBags += el.Amount;
                    }
                }
            }
            catch (Exception e) { Log.Error("LegendaryLaw.bags", e); }
            if (flagged > 0 || offShelves > 0 || offBags > 0)
                Log.Info("LegendaryLaw: swiat wyzerowany - " + flagged + " legend poza handlem, "
                         + offShelves + " szt. z targow, " + offBags + " szt. z bagazy AI.");
        }

        /// <summary>GEOGRAFIA WIERZCHOWCOW na targach (Jeff 14.09): mamut nigdzie,
        /// wielblad w Qarthu (r2-konie: CamelsOnlyQarth), rydwan w Essos, slon w Volantis - reszta
        /// schodzi z polek, bo stamtad kupowala je nasza stajnia AI.
        /// r2-konie (PLAN 6.9, klucz ExoticMountsNeverVanish): NIC W NICOSC. Dotad sztuka nie u swoich byla kasowana (AddToCounts(-n) bez odbiorcy;
        /// bieg 160 dob na WGRANIU 89: 128 linii, 398 szt.). Zrodla: wywoz kupcow (SupplyDemand.DailyTrade - koszyk "kon tieru t" wiozl wielblady
        /// Qarthu z konmi; teraz cel musi trzymac ten wierzchowiec - zatrzymanie u zrodla), karawany gry (handel zwierzetami, Jeff 30.08 "karawany okej")
        /// i lup lordow sprzedany w miescie (PartiesSellLoot: juczne i z modyfikatorem). Teraz w dobie: sztuke z polki MIASTA kupuje najblizsze
        /// miasto, ktore ja trzyma (AllowedForSettlement, nie oblezone) - placi z kasy ponad zapas kupcow (CastlePurse.Spendable) po cenie straganu
        /// zrodla, sztuka sztuka (ShelfBuy.Take), jedzie wozem kupcow (TradeCarts.Ship; bez wozow - od razu), dokladnie jak wywoz kupcow; bez kupca
        /// (mamut - nikt go nie trzyma, wies, zamek bez targu, biedny odbiorca, wczytanie) zostaje na polce. Stajnia AI i tak bierze tylko IsPlainMount,
        /// notabl - MountLaw przez GearFit. Linia: "Egzotyczne wierzchowce (r2-konie)".</summary>
        private static int _exStumbles;
        private static int _chStumbles;   // 425a: potkniecia wywozu rydwanow (pierwsze 3 do logu; licznik, nie wylacznik)
        private static void SweepMarkets(string why)
        {
            var s = Settings.Current;
            bool keep = s != null && s.ExoticMountsNeverVanish;
            bool move = keep && why == "dzien";   // przy wczytaniu woz kupcow nie jest jeszcze odtworzony (TradeCarts w OnSessionLaunched) - tylko licznik
            int off = 0, moved = 0, kept = 0, deals = 0; long gold = 0;
            // 425a (Jeff 11.11: "rydwany ... wywal je z Westeros, nie uzywano ich tutaj", klucz ChariotsLeaveWesteros): rydwan z polki po zachodniej stronie
            // morza jedzie do najblizszego miasta Essos takze wtedy, gdy tamtejszego kupca nie stac na cala cene (ChariotHome) - liczniki linii "Rydwany (425)"
            bool chOn = keep && s.ChariotsLeaveWesteros;
            int chWest = 0, chPlaces = 0, chStacks = 0, chMoved = 0, chEssos = 0; long chGold = 0, chOff = 0;
            Settlement chLast = null; List<string> chList = null; Dictionary<string, int> chTargets = null;
            try
            {
                List<Settlement> towns = null;
                bool carts = move && TradeCarts.On;
                foreach (var st in Settlement.All)
                {
                    var roster = st != null ? st.ItemRoster : null;
                    if (roster == null) continue;
                    for (int i = roster.Count - 1; i >= 0; i--)
                    {
                        var el = roster.GetElementCopyAtIndex(i);
                        var it = el.EquipmentElement.Item;
                        if (it == null || el.Amount <= 0 || !MountLaw.IsExotic(it)) continue;
                        bool chariot = chOn && MountLaw.FamilyOf(it) == MountLaw.Fam.Chariot;
                        if (MountLaw.AllowedForSettlement(st, it)) { if (chariot) chEssos += el.Amount; continue; }
                        if (chariot)
                        {
                            chWest += el.Amount;
                            if (st != chLast) { chLast = st; chPlaces++; }
                            if (chList == null) chList = new List<string>();
                            chStacks++;   // 425-p: lista ma wpis na STOS - znak uciecia liczony stosami, nie osadami
                            if (chList.Count < 12) chList.Add((st.Name != null ? st.Name.ToString() : st.StringId) + ": " + it.StringId + " x" + el.Amount);
                        }
                        if (!keep)
                        {
                            roster.AddToCounts(el.EquipmentElement, -el.Amount);
                            off += el.Amount;
                            continue;
                        }
                        int got = 0;
                        long gold0 = gold;
                        if (move && st.IsTown && st.Town != null && !st.IsUnderSiege)
                        {
                            try
                            {
                                if (towns == null) { towns = new List<Settlement>(); foreach (var t in Settlement.All) if (t != null && t.IsTown && t.Town != null && t.ItemRoster != null) towns.Add(t); }
                                got = SendHome(st, el, towns, carts, ref gold);
                                if (got > 0) deals++;
                            }
                            catch (Exception e) { if (++_exStumbles <= 3) Log.Error("LegendaryLaw.SendHome", e); }
                        }
                        moved += got;
                        int gotCh = 0;
                        if (chariot)
                        {
                            chMoved += got; chGold += gold - gold0;   // rydwan kupiony zwykla droga (kupca stac na sztuke) tez wyjechal do Essos
                            if (move && got < el.Amount && !st.IsUnderSiege)
                            {
                                try
                                {
                                    if (towns == null) { towns = new List<Settlement>(); foreach (var t in Settlement.All) if (t != null && t.IsTown && t.Town != null && t.ItemRoster != null) towns.Add(t); }
                                    if (chTargets == null) chTargets = new Dictionary<string, int>();
                                    gotCh = ChariotHome(st, el.EquipmentElement, el.Amount - got, towns, carts, ref chGold, ref chOff, chTargets);
                                    chMoved += gotCh;
                                }
                                catch (Exception e) { if (++_chStumbles <= 3) Log.Error("LegendaryLaw.ChariotHome", e); }
                            }
                        }
                        kept += el.Amount - got - gotCh;
                    }
                }
            }
            catch (Exception e) { Log.Error("LegendaryLaw.SweepMarkets", e); }
            if (off > 0) Log.Info("LegendaryLaw: targi (" + why + ") - " + off + " egzotycznych wierzchowcow zdjetych z polek nie u swoich.");
            if (keep && (moved > 0 || kept > 0 || why != "dzien" || (int)CampaignTime.Now.ToDays % 7 == 0))
                Log.Info("Egzotyczne wierzchowce (r2-konie): " + why + " | nie u swoich na polkach: kupione przez targ, ktory je trzyma, " + moved + " szt. w " + deals
                         + " transakcjach (zaplacone " + gold + " zl" + (move && TradeCarts.On ? ", wozem kupcow" : move ? ", od razu" : "") + "), zostaja na polce " + kept
                         + " szt. (brak targu, ktory je trzyma, albo kupca), skasowane 0" + (_exStumbles > 0 ? " | potkniecia " + _exStumbles : "") + ".");
            // 425a: linia rydwanow - przy wczytaniu zawsze (sam spis; kultura z kalibracji moze nie byc jeszcze wczytana - wtedy biezaca), w dobie gdy cos stoi
            // albo wyjechalo, poza tym co 7 dni
            if (chOn && (why != "dzien" || chWest > 0 || chMoved > 0 || (int)CampaignTime.Now.ToDays % 7 == 0))
            {
                string targets = "";
                if (chTargets != null && chTargets.Count > 0)
                {
                    var tl = new List<string>();
                    foreach (var kv in chTargets) tl.Add(kv.Key + " x" + kv.Value);
                    targets = " (cele: " + string.Join(", ", tl.ToArray()) + ")";
                }
                Log.Info("Rydwany (425): " + why + " | na polkach Westeros " + chWest + " szt. w " + chPlaces + " osadach"
                         + (chList != null ? " [" + string.Join(", ", chList.ToArray()) + (chStacks > chList.Count ? ", ... (+" + (chStacks - chList.Count) + " stosow)" : "") + "]" : "")
                         + " | wywiezione do Essos " + chMoved + " szt." + targets + ", zaplacone " + chGold + " zl, odpis kupcow " + chOff + " zl"
                         + (move ? (TradeCarts.On ? ", wozem kupcow" : ", od razu") : " (przy wczytaniu nic nie jedzie - pierwsza doba)")
                         + " | zostaje " + (chWest - chMoved) + (move && chWest - chMoved > 0 ? " (oblezenie, najazd na wies albo brak wolnego miasta Essos)" : "")
                         + " | w Essos na polkach " + chEssos + " szt."
                         + " | zdjete jezdzcom w bitwach na ziemi Westeros (425-p, od wczytania) " + MountLaw.RiddenBarred + (s.ChariotsNotRiddenInWesteros ? "" : " (klucz Chariots Not Ridden In Westeros NIE)")
                         + " | potkniecia " + _chStumbles + ".");
            }
        }

        /// <summary>425a (klucz ChariotsLeaveWesteros): reszta stosu rydwanow, ktorej zwykly SendHome nie sprzedal (kupca w Essos nie stac na cala cene),
        /// jedzie do najblizszego nieoblezonego miasta Essos (MountLaw.AllowedForSettlement - strona morza z kalibracji). Zamknieta ekonomia: sztuka
        /// schodzi z polki zrodla i 1:1 wchodzi na woz kupcow (TradeCarts.Ship) albo od razu na polke celu - nic nie jest kasowane; kupiec z Essos placi
        /// tyle, ile jego kasa ma ponad zapas (CastlePurse.Spendable), nie wiecej niz cena straganu zrodla, i dokladnie tyle dostaje kasa zrodla
        /// (miasto, zamek - Town.ChangeGold; wies - Village.ChangeGold; inna osada - bez zaplaty); roznica do ceny straganu to odpis kupca zrodla -
        /// sam licznik w logu (zloto nie powstaje i nie znika). Cena: miasto - stragan sztuka po sztuce (ShelfBuy.Take, jak SendHome), zamek i wies -
        /// wartosc sztuki ze stanem (ItemValue). Zwraca, ile sztuk wyjechalo.</summary>
        private static int ChariotHome(Settlement src, EquipmentElement eel, int rest, List<Settlement> towns, bool carts, ref long gold, ref long writeOff, Dictionary<string, int> targets)
        {
            var it = eel.Item;
            var roster = src != null ? src.ItemRoster : null;
            if (it == null || roster == null || rest <= 0) return 0;
            if (src.IsVillage && src.Village != null && src.Village.VillageState != Village.VillageStates.Normal) return 0;   // najazd / spalona wies - woz nie wyjedzie, proba jutro
            var srcPos = src.GetPosition2D;
            Settlement best = null; float bestD = float.MaxValue;
            foreach (var t in towns)
            {
                if (t == src || t.IsUnderSiege || !MountLaw.AllowedForSettlement(t, it)) continue;
                float d = srcPos.Distance(t.GetPosition2D);
                if (d < bestD) { bestD = d; best = t; }
            }
            if (best == null) return 0;
            int at = roster.FindIndexOfElement(eel);
            rest = Math.Min(rest, at >= 0 ? roster.GetElementNumber(at) : 0);   // nie wiecej, niz naprawde lezy
            if (rest <= 0) return 0;
            int n = 0; long worth = 0;
            if (src.IsTown && src.Town != null)
            {
                var market = src;
                int cost, first, last;
                n = ShelfBuy.Take(roster, eel, rest, int.MaxValue, () => market.Town.MarketData.GetPrice(eel, null, false, market.Party), out cost, out first, out last, 0, false);
                worth = cost;
            }
            if (n < rest)
            {
                // zamek, wies albo stragan bez ceny: reszta po wartosci sztuki (ze stanem)
                int k = rest - n;
                roster.AddToCounts(eel, -k);
                worth += (long)Math.Max(0, eel.ItemValue) * k;
                n += k;
            }
            // 425-p (recenzje 425): zaplata policzona PRZED wyjazdem i wpisana w ksiege wozu (jak SendHome) - zawrocony woz (30 dob oblezenia celu) oddaje
            // ja kupcowi z Essos (TradeCarts.Back: nie wiecej, niz ma kasa zrodla; zrodlo-wies - z kiesy wsi). Dotad woz mial zaplate 0: rydwan wracal na
            // polke, zrodlo zatrzymywalo zloto i nazajutrz bralo zaplate drugi raz za te sama sztuke.
            int pay = (int)Math.Min(worth, (long)Math.Max(0, CastlePurse.Spendable(best.Town)));
            if (src.Town == null && !(src.IsVillage && src.Village != null)) pay = 0;   // osada bez kasy (kryjowka) - sztuka jedzie bez zaplaty
            // sztuka zdjeta - musi dojechac: woz kupcow (Ship sam odklada na polke celu, gdy woz sie nie zapisze) albo od razu polka celu
            bool landed = false;
            try
            {
                if (carts) { TradeCarts.Ship(src, best, eel, n, pay, bestD); landed = true; }
                else
                {
                    best.ItemRoster.AddToCounts(eel, n); landed = true;
                    Measure174b.NoteArrival(best, it, n, Measure174b.ArrTrade);
                }
            }
            catch (Exception e)
            {
                if (++_chStumbles <= 3) Log.Error("LegendaryLaw.ChariotHome (dowoz)", e);
                if (!landed) { try { roster.AddToCounts(eel, n); } catch { } return 0; }   // nie wyjechala - wraca na polke zrodla, bez zaplaty
            }
            if (pay > 0)
            {
                try
                {
                    if (src.Town != null) { best.Town.ChangeGold(-pay); src.Town.ChangeGold(pay); }
                    else { best.Town.ChangeGold(-pay); src.Village.ChangeGold(pay); }
                    try { TownFolk.OnTownCoin(best, -pay, TownFolk.BOurs); } catch { }
                }
                catch (Exception e) { if (++_chStumbles <= 3) Log.Error("LegendaryLaw.ChariotHome (zaplata)", e); }
            }
            gold += pay; writeOff += worth - pay;
            string name = best.Name != null ? best.Name.ToString() : best.StringId;
            int had; targets.TryGetValue(name, out had); targets[name] = had + n;
            return n;
        }

        /// <summary>r2-konie: najblizsze miasto, ktore trzyma ten wierzchowiec, kupuje stos z polki src - jak wywoz kupcow (SupplyDemand.DailyTradeCore):
        /// sztuka po cenie straganu zrodla, z kasy celu ponad zapas kupcow, zloto do kasy zrodla, sztuka wozem. Zwraca, ile sztuk poszlo.</summary>
        private static int SendHome(Settlement src, ItemRosterElement el, List<Settlement> towns, bool carts, ref long gold)
        {
            var it = el.EquipmentElement.Item;
            var srcPos = src.GetPosition2D;
            Settlement best = null; float bestD = float.MaxValue;
            foreach (var t in towns)
            {
                if (t == src || t.IsUnderSiege || !MountLaw.AllowedForSettlement(t, it)) continue;
                if (CastlePurse.Spendable(t.Town) <= 0) continue;
                float d = srcPos.Distance(t.GetPosition2D);
                if (d < bestD) { bestD = d; best = t; }
            }
            if (best == null) return 0;
            var eel = el.EquipmentElement;
            var market = src;
            int cost, first, last;
            int n = ShelfBuy.Take(src.ItemRoster, eel, el.Amount, CastlePurse.Spendable(best.Town),
                                  () => market.Town.MarketData.GetPrice(eel, null, false, market.Party), out cost, out first, out last, 0, false);
            if (n <= 0) return 0;
            if (carts) TradeCarts.Ship(src, best, eel, n, cost, bestD);
            else
            {
                best.ItemRoster.AddToCounts(eel, n);
                Measure174b.NoteArrival(best, it, n, Measure174b.ArrTrade);
            }
            best.Town.ChangeGold(-cost);
            src.Town.ChangeGold(cost);
            try { TownFolk.OnTownCoin(best, -cost, TownFolk.BOurs); } catch { }
            gold += cost;
            return n;
        }

        /// <summary>Wirtualne magazyny DTE partii AI (EveryoneCampaignBehavior.
        /// PartyArmories) - tam lezal recykling setek legend z poleglych.
        /// Jeff: "usun z innych armii AI te unikatowe bronie - moze byc jedna
        /// na swiecie i ktos ja nosi, ale nie ze polowa armii ja ma".
        /// Bohaterow nie tykamy - noszone klingi zostaja przy wlascicielach.</summary>
        // NW O6 (c) i O7 (noc 16.10): liczniki ostatniej czystki magazynow AI - wlascicieli sprawdzonych / magazynow, kontrola R9 (co 64. magazyn
        // liczy tez stara droge: wlasciciel najpierw), rozjazdy; linia "LegendaryLaw (doba, NW)" w sluchaczu doby przy Stage8ProfileLog
        private const int SweepSampleEvery = 64;
        private static long _swSeq;
        private static int _swOwners, _swArmories, _swSamples, _swDiff, _swDiffAll;

        private static void DayLineNw(long t0, long t1, long t2)
        {
            var s = Settings.Current;
            if (s == null || !s.Stage8ProfileLog) return;
            long t3 = System.Diagnostics.Stopwatch.GetTimestamp();
            double f = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            Log.Info("LegendaryLaw (doba, NW): dzien " + ((int)CampaignTime.Now.ToDays - 1) + " | zbrojownie AI " + ((t1 - t0) * f).ToString("0.0", ci) + " ms (wlascicieli sprawdzonych "
                     + _swOwners + " z " + _swArmories + ", szukanie leniwe (LegendarySweepLazy) " + (s.LegendarySweepLazy ? "[WL]" : "[wyl]") + ", probek starej drogi " + _swSamples
                     + ", rozjazdow " + _swDiff + " (od wczytania " + _swDiffAll + ")), targi " + ((t2 - t1) * f).ToString("0.0", ci) + " ms, stal valyrianska "
                     + ((t3 - t2) * f).ToString("0.0", ci) + " ms.");
        }

        /// <summary>NW O7 R9: stara droga dla jednego magazynu (wlasciciel i olbrzymy najpierw, potem te same warunki) - lista sztuk do usuniecia.</summary>
        private static List<object> KillListOld(System.Collections.DictionaryEntry e, System.Collections.IDictionary inner)
        {
            bool giants = true;
            MobileParty owner = null;
            try
            {
                if (e.Key is MBGUID) owner = MBObjectManager.Instance.GetObject((MBGUID)e.Key) as MobileParty;
                if (owner != null) giants = GiantGear.PartyHasGiants(owner);
            }
            catch { }
            var kill = new List<object>();
            foreach (System.Collections.DictionaryEntry kv in inner)
            {
                var it = kv.Key as ItemObject;
                if (it == null) continue;
                if (!giants && GiantGear.Is(it)) { kill.Add(kv.Key); continue; }
                if (owner != null && MountLaw.IsExotic(it) && !MountLaw.AllowedForParty(owner, it)) { kill.Add(kv.Key); continue; }
                if (!IsLegend(it)) continue;
                if (ValyrianBlades.Is(it)) continue;
                kill.Add(kv.Key);
            }
            return kill;
        }

        private static int _bagStumbles;   // r2-konie: potkniecia przy oddaniu egzotyka do taboru (pierwsze 3 do logu)

        private static void SweepAiArmories(string why)
        {
            _swOwners = 0; _swArmories = 0; _swSamples = 0; _swDiff = 0;   // NW: liczniki tej czystki
            bool lazy = Settings.Current != null && Settings.Current.LegendarySweepLazy;
            try
            {
                var t = AccessTools.TypeByName("DynamicTroopEquipmentReupload.EveryoneCampaignBehavior");
                var f = t != null ? AccessTools.Field(t, "PartyArmories") : null;
                var map = f != null ? f.GetValue(null) as System.Collections.IDictionary : null;
                if (map == null) return;
                int cut = 0, parties = 0, clubs = 0, mounts = 0, toBag = 0;
                // r2-konie (recenzja, klucz ExoticMountsNeverVanish): egzotyk nie u swoich schodzi ze zbrojowni DTE do TABORU partii jako towar
                // (nic w nicosc) - DTE bierze z taboru tylko bron i pancerz, Stajnia tylko IsPlainMount, wiec nie wraca do zbrojowni; w miescie
                // sprzedany na polke - SweepMarkets oddaje go targowi, ktory go trzyma. Wylaczony - kasowanie jak dotad.
                bool exoticKeep = Settings.Current != null && Settings.Current.ExoticMountsNeverVanish;
                foreach (System.Collections.DictionaryEntry e in map)
                {
                    var inner = e.Value as System.Collections.IDictionary;
                    if (inner == null) continue;
                    // SPRZET OLBRZYMOW (Jeff 14.09): z magazynu partii BEZ olbrzymow
                    // precz - a partia z olbrzymami zostawia go swoim (DTE zbroi
                    // z magazynu, wiec czystka rozbroilaby olbrzymow)
                    // NW O7 (LegendarySweepLazy): wlasciciel (MBObjectManager.GetObject + przeglad rosteru) dopiero przy pierwszej sztuce, ktora go potrzebuje
                    // (sprzet olbrzymow, egzotyczny wierzchowiec) - te same odczyty, ta sama kolejnosc dla kazdej sztuki, te same sztuki usuniete
                    _swArmories++;
                    bool giants = true, res = false;
                    MobileParty owner = null;
                    var key = e.Key;
                    void resolve()   // funkcja lokalna (bez przydzialu delegata na magazyn)
                    {
                        if (res) return;
                        res = true; _swOwners++;
                        try
                        {
                            if (key is MBGUID) owner = MBObjectManager.Instance.GetObject((MBGUID)key) as MobileParty;
                            if (owner != null) giants = GiantGear.PartyHasGiants(owner);
                        }
                        catch { }
                    }
                    if (!lazy) resolve();
                    List<object> kill = null;
                    List<KeyValuePair<ItemObject, int>> bag = null;   // r2-konie: egzotyki do taboru (po zdjeciu ze zbrojowni)
                    foreach (System.Collections.DictionaryEntry kv in inner)
                    {
                        var it = kv.Key as ItemObject;
                        if (it == null) continue;
                        if (GiantGear.Is(it))
                        {
                            resolve();
                            if (!giants)
                            {
                                if (kill == null) kill = new List<object>();
                                kill.Add(kv.Key);
                                try { clubs += Convert.ToInt32(kv.Value); } catch { clubs++; }
                                continue;
                            }
                        }
                        // GEOGRAFIA WIERZCHOWCOW (Jeff 14.09): mamut/wielblad/rydwan/slon
                        // w magazynie partii, ktorej sie nie naleza - precz
                        if (MountLaw.IsExotic(it))
                        {
                            resolve();
                            if (owner != null && !MountLaw.AllowedForParty(owner, it))
                            {
                                if (kill == null) kill = new List<object>();
                                kill.Add(kv.Key);
                                int nm;
                                try { nm = Convert.ToInt32(kv.Value); } catch { nm = 1; }
                                mounts += nm;
                                if (exoticKeep && nm > 0 && owner.ItemRoster != null)
                                {
                                    if (bag == null) bag = new List<KeyValuePair<ItemObject, int>>();
                                    bag.Add(new KeyValuePair<ItemObject, int>(it, nm));
                                }
                                continue;
                            }
                        }
                        if (!IsLegend(it)) continue;
                        // 177-2: stal valyrianska nie przepada w nicosc - spis ValyrianBlades (zaraz po tej czystce): nadwyzka -> zwykla stal,
                        // reszta -> wodz partii (UniqueLaw.FindParty - MBObjectManager.GetObject(MBGUID) nie zna partii kampanii, krytyka pkt 4)
                        if (ValyrianBlades.Is(it)) continue;
                        if (kill == null) kill = new List<object>();
                        kill.Add(kv.Key);
                        try { cut += Convert.ToInt32(kv.Value); } catch { cut++; }
                    }
                    if (lazy && ++_swSeq % SweepSampleEvery == 0)
                    {
                        // NW O7 R9: ta sama lista sztuk stara droga (przed usunieciem - magazyn jeszcze nietkniety)
                        _swSamples++;
                        var old = KillListOld(e, inner);
                        bool same = old.Count == (kill != null ? kill.Count : 0);
                        for (int i = 0; same && i < old.Count; i++) same = Equals(old[i], kill[i]);
                        if (!same) { _swDiff++; _swDiffAll++; }
                    }
                    if (kill != null)
                    {
                        parties++;
                        foreach (var k in kill) inner.Remove(k);
                    }
                    if (bag != null)
                        foreach (var b in bag)
                        {
                            try { owner.ItemRoster.AddToCounts(new EquipmentElement(b.Key), b.Value); toBag += b.Value; }
                            catch (Exception ex) { if (++_bagStumbles <= 3) Log.Error("LegendaryLaw.SweepAiArmories(tabor) " + b.Key.StringId, ex); }
                        }
                }
                if (cut > 0 || clubs > 0 || mounts > 0)
                    Log.Info("LegendaryLaw: magazyny AI (" + why + ") - " + cut + " legend przepadlo z " + parties + " partii"
                             + (clubs > 0 ? ", " + clubs + " szt. sprzetu olbrzymow z partii bez olbrzymow" : "")
                             + (mounts > 0 ? ", " + mounts + " egzotycznych wierzchowcow nie u swoich" + (exoticKeep ? " (r2-konie: do taboru partii jako towar "
                                              + toBag + ", w nicosc " + (mounts - toBag) + ")" : "") : "") + ".");
            }
            catch (Exception e) { Log.Error("LegendaryLaw.SweepAiArmories", e); }
        }

        // FABRYCZNY zbior legend (Jeff 29.08: drogi LUK wpadl pod prog 100k,
        // dostal od nas NotMerchandise i stara regula kuzni zablokowala kucie -
        // "mam info legendary"). Legenda lore ma is_merchandise=false JUZ W XML
        // (Ice, Brightroar, mloty person...); drogie luki i seryjne valyriany
        // NIE maja - i maja zostac zwyklym (drogim) sprzetem. Zbior budujemy
        // RAZ na proces, ZANIM SweepWorld cokolwiek poustawia.
        private static HashSet<ItemObject> _legendSet;

        internal static void BuildLegendSet()
        {
            if (_legendSet != null) return;
            var set = new HashSet<ItemObject>();
            try
            {
                var floor = Settings.Current.LegendaryLootValueFloor;
                foreach (var it in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (it == null || !it.HasWeaponComponent || it.StringId == null) continue;
                    if (LegendIds.Contains(it.StringId) || HasLegendPrefix(it.StringId) || ValyrianBlades.IsId(it.StringId)) { set.Add(it); continue; }   // 177-2: + spis VS (celtigar_axe poza progiem 100k)
                    if (floor > 0 && HistoricalPrices.Orig(it) >= floor && it.NotMerchandise) set.Add(it);   // prog legendy od wartosci SPRZED cen historycznych
                }
                Log.Info("LegendaryLaw: zbior legend zbudowany - " + set.Count
                         + " broni (fabryczne NotMerchandise 100k+, lista person, seryjne klingi valyrianskie).");
            }
            catch (Exception e) { Log.Error("LegendaryLaw.BuildLegendSet", e); }
            _legendSet = set;
        }

        internal static bool IsLegend(ItemObject it)
        {
            if (it == null || !it.HasWeaponComponent || it.StringId == null) return false;
            if (_legendSet != null) return _legendSet.Contains(it);
            if (LegendIds.Contains(it.StringId) || HasLegendPrefix(it.StringId) || ValyrianBlades.IsId(it.StringId)) return true;
            var floor = Settings.Current.LegendaryLootValueFloor;
            return floor > 0 && HistoricalPrices.Orig(it) >= floor && it.NotMerchandise;
        }

        /// <summary>Najlepszy ZWYKLY odpowiednik legendy: ta sama klasa broni,
        /// tier nie wyzszy niz legenda, najdrozszy z pozostalych. Cache na sesje.</summary>
        internal static ItemObject ReplacementFor(ItemObject legend)
        {
            if (legend == null) return null;
            ItemObject cached;
            if (Repl.TryGetValue(legend, out cached)) return cached;
            ItemObject best = null;
            try
            {
                var wc = legend.PrimaryWeapon != null ? legend.PrimaryWeapon.WeaponClass : WeaponClass.Undefined;
                var all = MBObjectManager.Instance.GetObjectTypeList<ItemObject>();
                foreach (var it in all)
                {
                    if (it == null || !it.HasWeaponComponent || IsLegend(it)) continue;
                    if (it.ItemType != legend.ItemType) continue;
                    if (it.PrimaryWeapon == null || it.PrimaryWeapon.WeaponClass != wc) continue;
                    if (it.Tier > legend.Tier) continue;
                    if (best == null || it.Tier > best.Tier
                        || (it.Tier == best.Tier && it.Value > best.Value)) best = it;
                }
            }
            catch (Exception e) { Log.Error("LegendaryLaw.ReplacementFor", e); }
            Repl[legend] = best;
            if (best != null)
                Log.Info("LegendaryLaw: zamiennik dla " + legend.StringId + " -> " + best.StringId + " (t" + ((int)best.Tier + 1) + ").");
            return best;
        }

        /// <summary>Szablony jednostek NIE-bohaterow: legenda w slocie broni
        /// schodzi na rzecz zwyklego odpowiednika. Szablony zyja w pamieci
        /// sesji, wiec sweep idzie przy kazdym wczytaniu.</summary>
        private static void SweepTemplates()
        {
            var all = MBObjectManager.Instance.GetObjectTypeList<CharacterObject>();
            if (all == null) return;
            int swapped = 0, troops = 0, civ = 0, keptW = 0;
            // recenzja 616b: wedrowiec kanonu zatrzymuje swoja bron z imieniem (Jaime ROTwanderer1 - Kingslayer's Sword, jedyna sztuka w danych);
            // cudza legenda w szablonie wedrowca i stal valyrianska (Despair u valyrian_thief) schodza jak dotad
            var wand = UniqueTemplates616.WandererRosters();
            foreach (var ch in all)
            {
                if (ch == null || ch.IsHero) continue;
                bool touched = false;
                // 177-2 (krytyka pkt 17): takze zestawy CYWILNE - szablon wedrowca "valyrian_thief" (Maegor, notablesROT.xml) ma Despair w Item0
                // bojowym I cywilnym; gra zabija nienajetych wedrowcow i odradza ich z wolnego szablonu (CompanionsCampaignBehavior), wiec
                // cywilna klinga w szablonie = nowa Despair z niczego przy kazdym odrodzeniu
                for (int pass = 0; pass < 2; pass++)
                foreach (var eq in pass == 0 ? ch.BattleEquipments : ch.CivilianEquipments)
                {
                    if (eq == null) continue;
                    for (int slot = 0; slot < 4; slot++)
                    {
                        var item = eq[(EquipmentIndex)slot].Item;
                        if (!IsLegend(item)) continue;
                        if (UniqueTemplates616.WandererKeeps(ch, item)) { keptW++; continue; }
                        var repl = ReplacementFor(item);
                        eq[(EquipmentIndex)slot] = repl != null
                            ? new EquipmentElement(repl) : new EquipmentElement(null);
                        swapped++; touched = true;
                        if (pass == 1) civ++;
                    }
                }
                if (touched) troops++;
            }
            if (swapped > 0)
                Log.Info("LegendaryLaw: " + swapped + " legendarnych klng zdjetych z szablonow " + troops + " jednostek (w tym z zestawow cywilnych " + civ + ")"
                         + (keptW > 0 ? "; wedrowcy kanonu zatrzymali swoja bron z imieniem " + keptW + " (Jaime - Kingslayer's Sword)" : "") + ".");

            // ZRODLO mnozenia: ROT-owe szablony WLADCOW (vla_bat_template_tywin
            // z brightroar) maja culture=neutral_culture + IsLordTemplate, wiec
            // gra LOSUJE je przypadkowym bohaterom - kazdy wylosowany "Tywin"
            // to kolejna kopia klingi w swiecie. Czyscimy SZABLONY (rostery):
            // istniejacy wladcy trzymaja swoje kopie w save, nowi bohaterowie
            // losuja juz czyste zestawy.
            int setSwapped = 0;
            try
            {
                var rosters = MBObjectManager.Instance.GetObjectTypeList<MBEquipmentRoster>();
                if (rosters != null)
                    foreach (var ro in rosters)
                    {
                        if (ro == null) continue;
                        CharacterObject wch;
                        wand.TryGetValue(ro, out wch);
                        foreach (var eq in ro.AllEquipments)
                        {
                            if (eq == null) continue;
                            for (int slot = 0; slot < 4; slot++)
                            {
                                var item = eq[(EquipmentIndex)slot].Item;
                                if (!IsLegend(item)) continue;
                                if (wch != null && UniqueTemplates616.WandererKeeps(wch, item)) continue;
                                var repl = ReplacementFor(item);
                                eq[(EquipmentIndex)slot] = repl != null
                                    ? new EquipmentElement(repl) : new EquipmentElement(null);
                                setSwapped++;
                            }
                        }
                    }
            }
            catch (Exception e) { Log.Error("LegendaryLaw.SweepRosters", e); }
            if (setSwapped > 0)
                // UWAGA 14.09: dawna etykieta brzmiala "(zrodlo mnozenia)" i BYLA NIEPRAWDA.
                // To podmiana W SLOCIE - liczba sztuk sie nie zmienia. Do tego wszystkie
                // rostery niosace legendy maja culture="Culture.neutral_culture",
                // a DefaultEquipmentSelectionModel.GetSuitableEquipmentSet wymaga rownosci
                // kultur; zaden bohater w calym zestawie modow neutral_culture nie ma,
                // wiec te rostery sa MARTWE. Ten napis wyslal cale sledztwo w sprawie
                // "miliona mieczy valyrianskich" w slepa uliczke - stad nowa tresc.
                Log.Info("LegendaryLaw: " + setSwapped + " legend podmienionych w losowanych szablonach bohaterow (podmiana w slocie, nie dodanie; rostery neutral_culture sa w praktyce nieuzywane).");
        }

        /// <summary>Sakwy gracza: WSZYSTKIE legendy znikaja co do sztuki
        /// (Jeff 28.08: "usun wszystkie unikatowe miecze u mnie tez i mlot
        /// Roberta - gra totalnie stracila sens"). Jednorazowo (SyncData).</summary>
        private static void CullPlayerAll()
        {
            var roster = MobileParty.MainParty != null ? MobileParty.MainParty.ItemRoster : null;
            if (roster == null) return;
            int cut = 0;
            for (int i = roster.Count - 1; i >= 0; i--)
            {
                var el = roster.GetElementCopyAtIndex(i);
                var it = el.EquipmentElement.Item;
                if (!IsLegend(it) || el.Amount <= 0) continue;
                if (ValyrianBlades.Is(it)) continue;   // 177-2: stal valyrianska gracza - spis (kopia -> zwykla stal), prawdziwa zostaje
                roster.AddToCounts(el.EquipmentElement, -el.Amount);
                cut += el.Amount;
            }
            if (cut > 0)
            {
                Log.Info("LegendaryLaw: sakwy gracza - " + cut + " legendarnych broni usunieto CO DO SZTUKI.");
                Log.Player("The stolen legends are gone from your packs - " + cut + " named weapons struck out.", true);
            }
        }
    }
}
