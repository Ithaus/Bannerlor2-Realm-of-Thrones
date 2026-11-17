using System;
using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// PRAWO UNIKATOW (Jeff 16.09: "Ramsey Armour jest tylko jeden i nosi go Ramsey,
    /// a polowa wojska biega w Ramsey armour... pozamieniaj na odpowiednie
    /// historyczne i podobnej jakosci lub minimalnie mniejszej").
    ///
    /// SKAD KOPIE (dekompilacja DTE 1.4.7, 16.09): EveryoneCampaignBehavior
    /// .AllocateRandomEquipmentToPartyArmory co dzien dosypuje KAZDEJ partii AI
    /// losowy sprzet z puli Cache.GetItemsByTypeTierAndCulture, filtrowanej
    /// wylacznie po tierze i kulturze - a ramsay_* ma culture=battania (Polnoc),
    /// hound_* i mountain_* vlandia (Westerlands), brienne_/renly_ stormlands.
    /// Kazda partia Polnocy dostawala wiec pancerz Ramsaya, kazda z Westerlands
    /// rekawice Ogara i zbroje Gory. Po bitwie magazyn pokonanego jest lupem
    /// zwyciezcy (GetAllLootItems -> AddItemToArmory / AddItemToPartyArmory) -
    /// stad 9 par rekawic Ramsaya na polkach Jeffa (Armoury.log 15.09 14:32).
    /// Straze Mends zdejmowaly unikaty z przydzialu, ale kopie lezaly dalej i wracaly
    /// nastepnym lupem; ramsay_armor przechodzil przez furtke "nauczonego wzoru",
    /// a zestawu Gory nie bylo na zadnej liscie.
    ///
    /// Cztery ostrza tego prawa:
    /// (1) NABOR - prefix na DTE ArmyArmory.AddItemToArmory (gracz) i
    ///     EveryoneCampaignBehavior.AddItemToPartyArmory (AI): unikat wchodzacy do
    ///     magazynu zamienia sie W DRZWIACH na zamiennik (StandInFor): ten sam typ,
    ///     tier nie wyzszy, kultura wlasciciela magazynu; gdy w tej kulturze nic nie
    ///     ma - bezkulturowy, potem z tej samej strony Waskiego Morza. Korony
    ///     zamiennika nie maja (regalia, patrz Uniques) - znikaja.
    /// (2) SWEEP przy wczytaniu: magazyn DTE gracza, magazyny partii AI, tabor
    ///     gracza, tabory AI - kazda kopia -> zamiennik, liczba sztuk bez zmian.
    ///     sklad9-p (Jeff 09.10 12:15 pkt 3): w taborach (gracz i AI) unikat sledzony przez
    ///     zwyczaj wojenny (UniqueSpoils.Is) zostaje unikatem - patrz SweepRoster.
    ///     Bohaterowie (3) bez zmian: zdobycz NOSZONA przez nie-wlasciciela dalej schodzi
    ///     przy wczytaniu (rozjazd 16.09 / 04.10 - pytanie do Jeffa).
    /// (3) BOHATEROWIE, gracz tez: unikat na kims, kto nie jest wlascicielem,
    ///     schodzi na rzecz zamiennika w kulturze bohatera. Wlasciciel = ma ten
    ///     item we WLASNYM szablonie (ROT: Sandor Clegane = ROTwanderer3 z hound_*,
    ///     Brienne = ROTwanderer9, Ramsay z ramsay_*...) ALBO nazwisko z listy
    ///     Owners (Mends.NamesakeGear ubiera Ramsaya, Cersei, Stannisa... w rzeczy,
    ///     ktorych szablon moze nie miec).
    /// (4) Targow miast NIE tykamy - Mends.UniqueWares czysci je co sesje, a
    ///     relikwie z NamesakeGear leza tam CELOWO po jednej sztuce. Od Z16-1c CS
    ///     czystka pomija unikaty sledzone przez UniqueSpoils (Jeff 04.10: sprzedany
    ///     unikat lezy na polce, a lord moze go kupic).
    /// Lista unikatow: UniqueGear = UniqueCanon (616b: cala lista z limitem 1, bez stali valyrianskiej; Mends ta sama).
    /// 616b - prawo do noszenia (MayWear): wlasciciel z kanonu (UniqueCanon.OwnerOf), nie "kazdy, kto ma przedmiot w szablonie" - dzieci i kopie
    /// z CreateFrom/CreateSpecialHero (BK, ROT) dziedziczyly szablon rodzica i byly "wlascicielami" (Rhaelle w sukni Daenerys, Hobert w zbroi Mace'a,
    /// 57 sukien Melisandre). Przedmiot bez pana - kazdy. Wlasciciel nie zyje albo sam go nie ma (zdobyty uczciwie: lup, okup, spadek) - kto ma, ten nosi
    /// (nadmiar ponad 1 liczy i naprawia spis 616c). Wlasciciel ma swoja sztuke - u innego to kopia, schodzi. Mapa wlascicieli jeszcze nieznana
    /// (pierwsze wczytanie z 616, postac z tabeli imion jeszcze nie istnieje) - stara regula (szablon albo nazwisko).
    /// 616b - turniej TXP: wybor nagrody (TournamentsXPandedBehavior.OnSelectPrize) - unikat z listy wyboru zamienia sie na zamiennik (z niczego nie powstaje).
    /// </summary>
    internal sealed class UniqueLaw : CampaignBehaviorBase
    {
        private static readonly Dictionary<string, ItemObject> Repl = new Dictionary<string, ItemObject>();
        // Recenzja 616b: Repl trzyma ItemObject - kazda gra (wczytanie, nowa kampania) ma nowe obiekty (MBObjectManager.Init), wiec pamiec zamiennikow
        // z poprzedniej gry wpisywalaby do szablonow, zbrojowni DTE i nagrod obiekty zniszczonej gry (== i GetItemNumber przestaja trafiac). Czysc przy zmianie gry.
        private static Game _replGame;
        private static int _inPlayer, _inAi, _inGone;      // nabor od ostatniego raportu dziennego
        private bool _aiRedressed;                         // 16.09: jednorazowe przebranie zamiennikow "bez kultury" (patrz RedressAiArmories)
        private bool _fix617e;                             // recenzja 617e: jednorazowa naprawa zapisu - zamienniki 617b ze zbroja z herbem (Fix617e)

        // DTE kluczuje magazyny MBGUID partii (MobileParty.Id). PULAPKA (16.09, pierwsze
        // wczytanie prawa): MBObjectManager.Instance.GetObject(MBGUID) NIE zna partii
        // kampanii (te zyja w CampaignObjectManager) - 337 partii dostalo zamienniki
        // "bez kultury". DTE sam szuka przez Campaign.Current.MobileParties (FindActiveParty),
        // robimy to samo, ze slownikiem odswiezanym przy chybieniu.
        private static Dictionary<MBGUID, MobileParty> _byId;

        internal static MobileParty FindParty(MBGUID id)   // 177-2: takze ValyrianBlades (wodz partii, w ktorej magazynie DTE lezy klinga)
        {
            try
            {
                MobileParty mp;
                if (_byId != null && _byId.TryGetValue(id, out mp)) return mp;
                var all = MobileParty.All;
                if (all == null) return null;
                if (_byId == null || _byId.Count != all.Count)
                {
                    _byId = new Dictionary<MBGUID, MobileParty>();
                    foreach (var p in all) if (p != null) _byId[p.Id] = p;
                }
                return _byId.TryGetValue(id, out mp) ? mp : null;
            }
            catch { return null; }
        }

        // Wlasciciele wedle nazwiska - odbicie Mends.NamesakeGear + wedrowcy ROT.
        // Klucz = poczatek id, wartosc = fragmenty imienia rozdzielone '|'.
        // Szablon wlasny sprawdzany jest ZAWSZE i PIERWSZY - ta lista to
        // tylko rezerwa dla sztuk, ktore Mends dopisuje bohaterom w locie.
        private static readonly string[][] Owners = {
            new[] { "ramsay_", "Ramsay" },
            new[] { "cersei_", "Cersei" },
            new[] { "stannis_", "Stannis" },
            new[] { "baratheon_crown", "Stannis|Robert Baratheon" },
            new[] { "dany_", "Daenerys" },
            new[] { "joffrey_crown", "Joffrey|Tommen" },
            new[] { "renly_", "Renly" },
            new[] { "euron_crown", "Euron" },
            new[] { "nightking_", "Night King" },
            new[] { "hound_", "Sandor" },
            new[] { "houndskull", "Sandor" },
            new[] { "brienne_", "Brienne" },
            new[] { "tyrion_", "Tyrion" },
            new[] { "varys_", "Varys" },
            new[] { "baelish_", "Baelish" },
            new[] { "bull_helmet", "Gendry" },
            new[] { "melisandre_", "Melisandre|Kinvara" },
            new[] { "mountain_", "Gregor" },
            new[] { "robb_crown", "Robb" }
        };

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSession);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, DayProfile.Dx("UniqueLaw.OnDay", OnDay));   // E8/0: opakowanie pomiaru (tylko log)
        }

        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData("armouryUniqueLawAiRedress", ref _aiRedressed);
            dataStore.SyncData("armouryUniqueLawFix617e", ref _fix617e);
        }

        private void OnSession(CampaignGameStarter starter)
        {
            try
            {
                if (!Settings.Current.UniqueGearLawEnabled) { Log.Info("UniqueLaw: wylaczone w ustawieniach."); return; }
                var pc = PlayerCulture();
                // 616d: mapa wlascicieli kanonu przed czystka magazynu DTE i taboru gracza (decyzja pierwszenstwa 616c potrzebuje wlasciciela)
                try { UniqueCanon.Build(); int l0, n0; UniqueCanon.EnsureOwners(out l0, out n0); } catch (Exception e) { Log.Error("UniqueLaw.EnsureOwners", e); }
                _playerLines = new List<string>();
                int g1, g2, g3 = 0, s3 = 0, k1, k2, k3 = 0;
                var dte = DteArmory();
                var mainRoster = MobileParty.MainParty != null ? MobileParty.MainParty.ItemRoster : null;
                int s1 = SweepRoster(dte, pc, false, out g1, out k1, "magazyn DTE gracza", "your quartermaster's stores", dte);
                int s2 = SweepRoster(mainRoster, pc, true, out g2, out k2, "tabor gracza", "your baggage", dte);
                int aiBags = 0;
                foreach (var mp in MobileParty.All)
                {
                    if (mp == null || mp == MobileParty.MainParty || mp.ItemRoster == null) continue;
                    int g, k;
                    int s = SweepRoster(mp.ItemRoster, PartyCulture(mp), true, out g, out k);
                    if (s > 0 || g > 0) aiBags++;
                    s3 += s; g3 += g; k3 += k;
                }
                Log.Info("UniqueLaw (wczytanie): magazyn DTE gracza - " + s1 + " szt. zamienionych, " + g1 + " znikly, " + k1 + " zostawione (616d); tabor gracza - "
                         + s2 + " zamienionych, " + g2 + " znikly, " + k2 + " zostawione; tabory AI - " + s3 + " zamienionych, " + g3 + " znikly w " + aiBags + " partiach"
                         + "; unikaty zwyczaju wojennego zostawione w taborach AI (sklad9-p, Jeff 09.10 12:15) - " + k3 + ".");
                if (!UniqueCensus.GuardOn)
                {
                    // klucz UniqueCopyGuard wylaczony - napis jak przed 616d
                    if (s1 + s2 > 0)
                        Log.Player("The quartermaster exchanged " + (s1 + s2) + " pieces of named heroes' gear for honest equipment of your own people.");
                    else if (g1 + g2 > 0)
                        Log.Player("The quartermaster struck " + (g1 + g2) + " pieces of named heroes' regalia from your stores - they belong to their owners.");
                }
                SweepAiArmories("wczytanie");
                if (!_aiRedressed) { RedressAiArmories(); _aiRedressed = true; }
                // integracja 278: mapa wlascicieli kanonu PRZED czystka bohaterow - pierwsze wczytanie z 616 nie ma arm_uniq_owner, a stara regula
                // (19 wpisow Owners) zdejmowala zdobyte unikaty dopisane w 616b (loras_*, blackfish_*...). 616d: liczona juz na poczatku OnSession.
                SweepHeroes();
                // recenzja 617e B1: zamienniki 617b sa w zapisie (bohaterowie, magazyny DTE, tabory, targi) - raz na kampanie na nowy wynik StandInFor
                if (!_fix617e && (Settings.Current == null || Settings.Current.UniqueStandInNoTableau617e)) { Fix617e(); _fix617e = true; }
                PlayerSummary();
            }
            catch (Exception e) { Log.Error("UniqueLaw.OnSession", e); }
        }

        private void OnDay()
        {
            try
            {
                if (_inPlayer == 0 && _inAi == 0 && _inGone == 0) return;
                Log.Info("UniqueLaw (dzien): nabor do magazynow DTE - u gracza " + _inPlayer + " szt. unikatow zamienionych na zamienniki, u AI "
                         + _inAi + ", bez zamiennika (znikly) " + _inGone + ".");
                _inPlayer = 0; _inAi = 0; _inGone = 0;
            }
            catch { }
        }

        // ---------------------------------------------------------------- zamiennik

        internal static bool IsDead(ItemObject it)   // m117: takze sito ubrania cywilnego (Civvies.Fits)
        {
            try
            {
                var cu = it.Culture != null ? (it.Culture.StringId ?? "") : "";
                if (cu == "wights" || cu == "whitewalker") return true;
                var id = it.StringId ?? "";
                return id.StartsWith("ice_", StringComparison.Ordinal) || id.StartsWith("wight_", StringComparison.Ordinal)
                    || id == "nightking_blade" || id == "white_walker_saddle";
            }
            catch { return false; }
        }

        /// <summary>Zamiennik unikatu w danej kulturze: ten sam typ (dla broni
        /// tez klasa), tier nie wyzszy, nie unikat / legenda / regalia / sprzet
        /// umarlych / NotMerchandise (rzadkosci lordow). Kolejnosc: kultura
        /// wlasciciela, bezkulturowy, ta sama strona Waskiego Morza; w obrebie
        /// tego najwyzszy tier, potem najwiecej pancerza, potem cena. Druga
        /// strona morza NIGDY (Polnoc nie dostanie plyty z Volantis). Cache na
        /// sesje - pary (unikat, kultura) jest kilkadziesiat.</summary>
        internal static ItemObject StandInFor(ItemObject uniq, BasicCultureObject cul)
        {
            return StandInFor(uniq, cul, null);
        }

        /// <summary>Z16 (Jeff 09.10): zamiennik dla BOHATERA, ktory go zalozy (prawo unikatow - SweepHeroes, takze gracz;
        /// zwyczaj wojenny - UniqueSpoils.Take, ofiara): tylko sztuki, ktore on udzwignie (ItemReq.MeetsHero) - zamiennik to
        /// ZAKLADANIE nowej sztuki. Klucz pamieci = unikat | kultura | umiejetnosc noszacego (SkillFor unikatu = SkillFor
        /// zamiennika: ten sam typ, dla broni ta sama klasa). Bez noszacego (magazyny, tabory) i przy wylaczonym
        /// HeroGearRequirements - jak dotad.</summary>
        internal static ItemObject StandInFor(ItemObject uniq, BasicCultureObject cul, Hero wearer)
        {
            return StandInFor(uniq, cul, wearer, false);
        }

        /// <summary>Recenzja 617e: rule617b = wynik wedlug regul sprzed 617e (zbroja z herbem dozwolona) - tylko do rozpoznania zamiennikow 617b
        /// w zapisie (Fix617e); osobny klucz pamieci, bez linii logu.</summary>
        private static ItemObject StandInFor(ItemObject uniq, BasicCultureObject cul, Hero wearer, bool rule617b)
        {
            if (uniq == null) return null;
            string cid = cul != null && cul.StringId != null ? cul.StringId : "-";
            CharacterObject wearCo = null;
            string wkey = "";
            try
            {
                if (wearer != null && wearer.CharacterObject != null && Settings.Current != null && Settings.Current.HeroGearRequirements)
                {
                    wearCo = wearer.CharacterObject;
                    var wsk = ItemReq.SkillFor(uniq);
                    wkey = "|" + (wsk != null ? wsk.StringId + "=" + wearCo.GetSkillValue(wsk) : "-");
                }
            }
            catch { wearCo = null; wkey = ""; }
            string key = uniq.StringId + "|" + cid + wkey + (rule617b ? "|r617b" : "");
            lock (Repl)
            {
                var g = Game.Current;
                if (!ReferenceEquals(g, _replGame)) { Repl.Clear(); _replGame = g; }
                ItemObject cached;
                if (Repl.TryGetValue(key, out cached)) return cached;
            }
            ItemObject best = null;
            long bestScore = long.MinValue;
            try
            {
                string uid = uniq.StringId ?? "";
                if (uid.EndsWith("_crown", StringComparison.Ordinal)) { lock (Repl) Repl[key] = null; return null; }
                bool essos = MountLaw.IsEssosCulture(cid);
                bool female = (uniq.ItemFlags & ItemFlags.NotUsableByMale) != 0;
                var wc = uniq.PrimaryWeapon != null ? uniq.PrimaryWeapon.WeaponClass : WeaponClass.Undefined;
                // recenzja 617 (kanon 7, klucz UniqueStandInFit617): uprzaz tylko tej samej rodziny wierzchowca (kon - nie slon/wielblad); brak zamiennika -
                // druga proba luzniej (kobieca sztuka - tez wspolna; cywilna/bojowa - obojetnie), trzecia - najnizszy tier POWYZEJ (zamiast pustego slotu)
                var stFit = Settings.Current;
                bool fit = stFit == null || stFit.UniqueStandInFit617;
                int fam = uniq.ArmorComponent != null ? uniq.ArmorComponent.FamilyType : -1;
                // 617e (crash at-279d, MissionScreen.ApplyBannerTextureToMesh): zamiennik bez zbroi z herbem (using_tableau - tabardy z herbem na plotnie,
                // northern_knight_armor) - gra naklada herb odroczonym callbackiem na siatke, ktora silnik juz przebudowal (plotno) - NRE w petli ThumbnailCache
                // recenzja 617e: tylko zbroja (bez broni) - using_tableau maja tez 124 tarcze z herbem (zwykla droga gry, bez crasha); wczesniej odpadaly
                // jako zamienniki tarcz. Zbroje z herbem w grze: chain/scale_armor_short/long_tabbard, northern_knight_armor, velaryon_(soldier_)armor
                bool noTab = !rule617b && (stFit == null || stFit.UniqueStandInNoTableau617e);
                for (int pass = 0; pass < (fit ? 3 : 1) && best == null; pass++)
                foreach (var it in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (it == null || it == uniq || it.StringId == null) continue;
                    if (it.ItemType != uniq.ItemType) continue;
                    if (UniqueGear.Is(it) || LegendaryLaw.IsLegend(it) || IsDead(it) || it.NotMerchandise) continue;
                    if (it.StringId.EndsWith("_crown", StringComparison.Ordinal)) continue;
                    if (noTab && IsBannerArmour(it)) continue;   // 617e: zamiennik nigdy z herbem na zbroi
                    if (pass < 2 ? it.Tier > uniq.Tier : it.Tier <= uniq.Tier) continue;
                    if (pass == 0 && it.IsCivilian != uniq.IsCivilian) continue;
                    if (wearCo != null && !ItemReq.MeetsHero(wearCo, it)) continue;   // Z16: noszacy musi go udzwignac
                    bool itFemale = (it.ItemFlags & ItemFlags.NotUsableByMale) != 0;
                    if (pass == 0 ? itFemale != female : (itFemale && !female)) continue;
                    if (fit && uniq.ItemType == ItemObject.ItemTypeEnum.HorseHarness && (it.ArmorComponent == null || it.ArmorComponent.FamilyType != fam)) continue;
                    if (uniq.HasWeaponComponent)
                    {
                        if (it.PrimaryWeapon == null || it.PrimaryWeapon.WeaponClass != wc) continue;
                    }
                    else if (it.HasWeaponComponent) continue;
                    string ic = it.Culture != null ? it.Culture.StringId : null;
                    int cs;
                    if (string.IsNullOrEmpty(ic) || ic == "neutral_culture") cs = 1;
                    else if (ic == cid) cs = 2;
                    else if (MountLaw.IsEssosCulture(ic) == essos) cs = 0;
                    else continue;
                    int armour = 0;
                    var ac = it.ArmorComponent;
                    // 423: kolejnosc zamiennikow z wartosci sprzed mapowania; 419-p: ladry plytowe z sufitem - z pol sprzed sufitu (ksiegi rozlaczne: korpusy / rzedy)
                    if (ac != null) armour = HorseBarding419.BookSum(it, ArmourLadder423.BookSum(it, ac.HeadArmor + ac.BodyArmor + ac.LegArmor + ac.ArmArmor));
                    int tierScore = pass < 2 ? (int)it.Tier : 20 - (int)it.Tier;   // przebieg 3: najnizszy tier powyzej
                    long score = cs * 100000000000L + (long)tierScore * 1000000000L + (long)armour * 100000L + Math.Min(it.Value, 99999);
                    if (score > bestScore) { bestScore = score; best = it; }
                }
            }
            catch (Exception e) { Log.Error("UniqueLaw.StandInFor", e); }
            lock (Repl) { Repl[key] = best; }
            if (rule617b) return best;
            Log.Info("UniqueLaw: zamiennik dla " + uniq.StringId + " (" + cid + (wearCo != null ? ", noszacy " + wearer.StringId + " " + wkey.Substring(1) : "") + ") -> "
                     + (best != null
                        ? best.StringId + " (t" + ((int)best.Tier + 1) + ", " + (best.Culture != null ? best.Culture.StringId : "bezkulturowy") + ")"
                        : "BRAK - sztuka znika") + ".");
            return best;
        }

        /// <summary>617e: zbroja, ktora maluje na sobie herb wlasciciela (using_tableau, bez broni - tarcze z herbem nie).</summary>
        internal static bool IsBannerArmour(ItemObject it)
        {
            try { return it != null && it.IsUsingTableau && !it.HasWeaponComponent && it.ArmorComponent != null; } catch { return false; }
        }

        /// <summary>616b: sztuka z wzorca (szablon jednostki, dorobek zbrojowni, rzeczy rekruta) - unikat z UniqueCanon (bez stali valyrianskiej) daje
        /// zamiennik w kulturze (StandInFor); null = brak zamiennika (korona - nic). Inne sztuki bez zmian. Klucz UniqueGearLawEnabled.</summary>
        internal static ItemObject KitItem(ItemObject it, BasicCultureObject cul)
        {
            try
            {
                if (it == null || Settings.Current == null || !Settings.Current.UniqueGearLawEnabled || !UniqueGear.Is(it)) return it;
                return StandInFor(it, cul);
            }
            catch { return it; }
        }

        internal static ItemObject KitItem(ItemObject it, MobileParty mp)
        {
            if (it == null || !UniqueGear.Is(it)) return it;   // szybko - bez szukania kultury dla zwyklej sztuki
            return KitItem(it, PartyCulture(mp));
        }

        // ---------------------------------------------------------------- kultury
        private static BasicCultureObject PlayerCulture()
        {
            try { return Hero.MainHero != null ? Hero.MainHero.Culture : null; } catch { return null; }
        }

        private static BasicCultureObject PartyCulture(MobileParty mp)
        {
            try
            {
                if (mp == null) return null;
                if (mp.Party != null && mp.Party.Culture != null) return mp.Party.Culture;
                if (mp.LeaderHero != null && mp.LeaderHero.Culture != null) return mp.LeaderHero.Culture;
                if (mp.ActualClan != null && mp.ActualClan.Culture != null) return mp.ActualClan.Culture;
            }
            catch { }
            return null;
        }

        // ---------------------------------------------------------------- sweepy

        /// <summary>Kazda kopia unikatu w rosterze -> zamiennik (ta sama liczba
        /// sztuk, bez modyfikatora - modyfikator plyty na skorze bylby bez sensu).
        /// sklad9-p (Jeff 09.10 12:15 pkt 3: "unikat, ktorego lord nie udzwignie, zostaje UNIKATEM w taborze"): keepSpoils - w TABORACH
        /// (gracz i AI) unikat sledzony przez zwyczaj wojenny (UniqueSpoils.Is) zostaje soba: tam kladzie go UniqueSpoils (Park - lord
        /// nie udzwignie, zdobycz gracza, tabor rozbitej partii), a kopii z zaopatrzenia nie ma (NotMerchandise, kopie startowe zdjete raz
        /// na kampanie). Ta sama regula co czystka polek CS (Mends.UniqueWares, Z16-1c). Magazyn DTE gracza - bez zmian (nabor IntakePlayer
        /// i tak zamienia unikat w drzwiach). kept - ile sztuk zostawiono.</summary>
        private static int SweepRoster(ItemRoster roster, BasicCultureObject cul, bool keepSpoils, out int gone, out int kept)
        {
            return SweepRoster(roster, cul, keepSpoils, out gone, out kept, null, null, null);
        }

        /// <summary>616d: place != null = miejsce rodu gracza (magazyn DTE gracza, tabor gracza). Pod UniqueCopyGuard zamienia tylko nadmiar wedlug
        /// pierwszenstwa 616c (UniqueCensus.PlayerKeep: wlasciciel z kanonu zywy i ma swoja sztuke albo rod gracza ma juz inna sztuke tego wzoru);
        /// jedna sztuka, ktora moze zostac u rodu gracza, zostaje (Jeff: "zdobyles uczciwie - zostaje u ciebie"). Kazda zamiana i kazda zostawiona
        /// sztuka - linia logu z nazwa, miejscem i powodem; zamiany ida do zbiorczego komunikatu gracza (PlayerSummary). Guard wylaczony - jak dotad
        /// (wszystko na zamienniki, z linia logu na kazda zamiane).</summary>
        private static int SweepRoster(ItemRoster roster, BasicCultureObject cul, bool keepSpoils, out int gone, out int kept, string place, string placeEn, ItemRoster dte)
        {
            gone = 0; kept = 0;
            int swapped = 0;
            if (roster == null) return 0;
            bool decide = place != null && UniqueCensus.GuardOn;
            try
            {
                for (int i = roster.Count - 1; i >= 0; i--)
                {
                    var el = roster.GetElementCopyAtIndex(i);
                    var it = el.EquipmentElement.Item;
                    if (it == null || el.Amount <= 0 || !UniqueGear.Is(it)) continue;
                    bool spoil = false;
                    try { spoil = keepSpoils && UniqueSpoils.Is(it); } catch { }   // blad spisu - jak dotad (zamiana)
                    if (spoil)
                    {
                        kept += el.Amount;
                        if (place != null) Log.Info("UniqueLaw (wczytanie): " + place + " - " + it.StringId + " (" + it.Name + ") x" + el.Amount + " zostaje (zwyczaj wojenny, sklad9-p).");
                        continue;
                    }
                    int n = el.Amount, keep = 0;
                    string why = "polityka drzwi DTE (Unique Copy Guard wylaczony)", whyEn = "it belongs to its owner";
                    if (decide)
                    {
                        try
                        {
                            int others = UniqueCensus.PlayerSideCount(it, roster, false, dte);
                            // recenzja 616d B1: ten sam wzor w innych elementach tego magazynu (inny stan/modyfikator) - wczesniej obsluzone juz zeszly
                            try { others += Math.Max(0, roster.GetItemNumber(it) - n); } catch { }
                            keep = UniqueCensus.PlayerKeep(it, n, others, out why, out whyEn);
                        }
                        catch (Exception e) { Log.Error("UniqueLaw.SweepRoster(616d)", e); keep = 0; why = "blad decyzji 616d - polityka drzwi"; whyEn = "it belongs to its owner"; }
                        if (keep > 0)
                        {
                            kept += keep;
                            Log.Info("UniqueLaw (wczytanie): " + place + " - " + it.StringId + " (" + it.Name + ") x" + keep + " zostaje (616d: " + why + ").");
                        }
                    }
                    int k = n - keep;
                    if (k <= 0) continue;
                    roster.AddToCounts(el.EquipmentElement, -k);
                    var sub = StandInFor(it, cul);
                    if (sub != null) { roster.AddToCounts(sub, k); swapped += k; }
                    else gone += k;
                    if (place != null)
                    {
                        Log.Info("UniqueLaw (wczytanie): " + place + " - " + it.StringId + " (" + it.Name + ") x" + k + " -> " + (sub != null ? sub.StringId : "nic (brak zamiennika)")
                                 + " (" + why + ").");
                        if (decide && _playerLines != null)
                            _playerLines.Add(it.Name + (k > 1 ? " x" + k : "") + " (" + placeEn + "): " + whyEn + " - " + (sub != null ? sub.Name + " took its place." : "nothing took its place."));
                    }
                }
            }
            catch (Exception e) { Log.Error("UniqueLaw.SweepRoster", e); }
            return swapped;
        }

        private static List<string> _playerLines;   // 616d: zamiany u rodu gracza przy wczytaniu - jeden komunikat zbiorczy (jak 616c)

        /// <summary>616d: komunikat zbiorczy dla gracza po czystkach wczytania (magazyn DTE, tabor, bohaterowie rodu) - naglowek + do 5 linii.</summary>
        private static void PlayerSummary()
        {
            var l = _playerLines;
            _playerLines = null;
            if (l == null || l.Count == 0) return;
            try
            {
                Log.Player(l.Count + (l.Count == 1 ? " piece" : " pieces") + " of named heroes' gear in your house's hands and stores " + (l.Count == 1 ? "was" : "were")
                           + " not yours to keep - ordinary gear of the same kind took " + (l.Count == 1 ? "its" : "their") + " place.", true);
                for (int i = 0; i < l.Count && i < 5; i++) Log.Player(l[i]);
                if (l.Count > 5) Log.Player("...and " + (l.Count - 5) + " more.");
            }
            catch { }
        }

        private static ItemRoster DteArmory()
        {
            try
            {
                var t = AccessTools.TypeByName("DynamicTroopEquipmentReupload.ArmyArmory");
                var f = t != null ? AccessTools.Field(t, "Armory") : null;
                return f != null ? f.GetValue(null) as ItemRoster : null;
            }
            catch { return null; }
        }

        /// <summary>Wirtualne magazyny partii AI (DTE PartyArmories: MBGUID ->
        /// slownik item -> liczba) - kopie unikatow na zamienniki w kulturze partii.</summary>
        private static void SweepAiArmories(string why)
        {
            try
            {
                var t = AccessTools.TypeByName("DynamicTroopEquipmentReupload.EveryoneCampaignBehavior");
                var f = t != null ? AccessTools.Field(t, "PartyArmories") : null;
                var map = f != null ? f.GetValue(null) as System.Collections.IDictionary : null;
                if (map == null) return;
                int swapped = 0, gone = 0, parties = 0;
                foreach (System.Collections.DictionaryEntry e in map)
                {
                    var inner = e.Value as System.Collections.IDictionary;
                    if (inner == null) continue;
                    List<object> keys = null;
                    foreach (System.Collections.DictionaryEntry kv in inner)
                    {
                        var it = kv.Key as ItemObject;
                        if (it == null || !UniqueGear.Is(it)) continue;
                        if (keys == null) keys = new List<object>();
                        keys.Add(kv.Key);
                    }
                    if (keys == null) continue;
                    parties++;
                    BasicCultureObject cul = null;
                    try { if (e.Key is MBGUID) cul = PartyCulture(FindParty((MBGUID)e.Key)); } catch { }
                    foreach (var k in keys)
                    {
                        int n = 0;
                        try { n = Convert.ToInt32(inner[k]); } catch { }
                        inner.Remove(k);
                        if (n <= 0) continue;
                        var sub = StandInFor((ItemObject)k, cul);
                        if (sub == null) { gone += n; continue; }
                        int have = 0;
                        try { if (inner.Contains(sub)) have = Convert.ToInt32(inner[sub]); } catch { }
                        inner[sub] = have + n;
                        swapped += n;
                    }
                }
                if (swapped > 0 || gone > 0)
                    Log.Info("UniqueLaw: magazyny AI (" + why + ") - " + swapped + " szt. unikatow zamienionych na zamienniki, "
                             + gone + " znikly, w " + parties + " partiach.");
            }
            catch (Exception e) { Log.Error("UniqueLaw.SweepAiArmories", e); }
        }

        /// <summary>JEDNORAZOWO (16.09): pierwsze wczytanie prawa nie rozpoznalo partii AI
        /// (patrz FindParty) i 11134 sztuk w 337 magazynach dostalo zamienniki bez kultury
        /// (bandit_hybrid_*, tacky_bandit, arryn_chausses, padded_vambrace). Tu: w kazdym
        /// magazynie AI z rozpoznana kultura te wlasnie id (zbior = StandInFor(unikat, null)
        /// dla kazdego unikatu) ida jeszcze raz przez StandInFor z kultura partii; podmiana
        /// TYLKO gdy wynik jest w kulturze partii (inaczej nic sie nie zyskuje). Skutek
        /// uboczny: zwykle bandyckie sztuki tych id w magazynach lordow tez staja sie
        /// rodowe - na plus. Flaga w save, wiec raz na kampanie.</summary>
        private static void RedressAiArmories()
        {
            try
            {
                var neutral = new HashSet<ItemObject>();
                foreach (var it in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (it == null || !UniqueGear.Is(it)) continue;
                    var s = StandInFor(it, null);
                    if (s != null) neutral.Add(s);
                }
                if (neutral.Count == 0) return;
                var t = AccessTools.TypeByName("DynamicTroopEquipmentReupload.EveryoneCampaignBehavior");
                var f = t != null ? AccessTools.Field(t, "PartyArmories") : null;
                var map = f != null ? f.GetValue(null) as System.Collections.IDictionary : null;
                if (map == null) return;
                int swapped = 0, parties = 0, noCulture = 0;
                foreach (System.Collections.DictionaryEntry e in map)
                {
                    var inner = e.Value as System.Collections.IDictionary;
                    if (inner == null) continue;
                    BasicCultureObject cul = null;
                    try { if (e.Key is MBGUID) cul = PartyCulture(FindParty((MBGUID)e.Key)); } catch { }
                    if (cul == null || cul.StringId == null) { noCulture++; continue; }
                    List<object> keys = null;
                    foreach (System.Collections.DictionaryEntry kv in inner)
                    {
                        var it = kv.Key as ItemObject;
                        if (it == null || !neutral.Contains(it)) continue;
                        if (keys == null) keys = new List<object>();
                        keys.Add(kv.Key);
                    }
                    if (keys == null) continue;
                    bool touched = false;
                    foreach (var k in keys)
                    {
                        var it = (ItemObject)k;
                        var sub = StandInFor(it, cul);
                        if (sub == null || sub == it || sub.Culture == null || sub.Culture.StringId != cul.StringId) continue;
                        int n = 0;
                        try { n = Convert.ToInt32(inner[k]); } catch { }
                        inner.Remove(k);
                        if (n <= 0) continue;
                        int have = 0;
                        try { if (inner.Contains(sub)) have = Convert.ToInt32(inner[sub]); } catch { }
                        inner[sub] = have + n;
                        swapped += n; touched = true;
                    }
                    if (touched) parties++;
                }
                Log.Info("UniqueLaw: przebranie magazynow AI po pierwszym wczytaniu - " + swapped + " szt. w " + parties
                         + " partiach z ubran bez kultury na sprzet rodu" + (noCulture > 0 ? " (" + noCulture + " magazynow bez rozpoznanej partii - pominiete)" : "") + ".");
            }
            catch (Exception e) { Log.Error("UniqueLaw.RedressAiArmories", e); }
        }

        // ---------------------------------------------------------------- recenzja 617e: naprawa zapisu

        /// <summary>Recenzja 617e B1 (JEDNORAZOWO, znacznik armouryUniqueLawFix617e w zapisie): 617b wpisywalo zamienniki unikatow TRWALE - do zestawow
        /// bohaterow (SweepHeroes, spis 616c), magazynu DTE gracza i taborow (SweepRoster), magazynow DTE partii AI (nabor, SweepAiArmories) i targow
        /// (ValyrianBlades) - a czesc z nich to zbroja z herbem (tabard, northern_knight_armor; crash at-279d). Unikatu juz tam nie ma, wiec 617e
        /// sam niczego ponownie nie podmieni. Tu: zbiory "co 617b dawalo w tej kulturze" (StandInFor wedlug regul 617b dla kazdego unikatu zbroi,
        /// kultury bohaterow, partii i miast) - sztuka z tego zbioru zamienia sie na nowy wynik StandInFor tego unikatu (bez herbu), ta sama liczba
        /// sztuk. Zbroja z herbem, ktorej 617b nie dawalo w zadnej kulturze (np. lup z rycerzy koronnych realm_*), i zbroja z wlasnego szablonu
        /// bohatera - zostaja. Brak nowego zamiennika - sztuka zostaje (oslania ja bezpiecznik CrashScribe 617e). Linia logu na kazda zmiane
        /// u bohatera i w miejscach gracza + podsumowanie; u rodu gracza - linia w komunikacie zbiorczym (PlayerSummary).</summary>
        private static void Fix617e()
        {
            try
            {
                var uniqs = new List<ItemObject>();
                bool any = false;
                foreach (var it in MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
                {
                    if (it == null) continue;
                    if (IsBannerArmour(it)) any = true;
                    else if (it.ArmorComponent != null && !it.HasWeaponComponent && UniqueGear.Is(it)) uniqs.Add(it);
                }
                if (!any || uniqs.Count == 0) { Log.Info("UniqueLaw (617e naprawa zapisu): brak zbroi z herbem albo unikatow zbroi - nic do zrobienia."); return; }
                // kultura -> (zbroja z herbem, ktora 617b dawalo -> unikat o najwyzszym tierze, ktory ja dawal)
                var byCul = new Dictionary<string, Dictionary<ItemObject, ItemObject>>();
                var all = new Dictionary<ItemObject, ItemObject>();
                Func<BasicCultureObject, Dictionary<ItemObject, ItemObject>> mapFor = cul =>
                {
                    string cid = cul != null && cul.StringId != null ? cul.StringId : "-";
                    Dictionary<ItemObject, ItemObject> m;
                    if (byCul.TryGetValue(cid, out m)) return m;
                    m = new Dictionary<ItemObject, ItemObject>();
                    foreach (var u in uniqs)
                    {
                        ItemObject old = null;
                        try { old = StandInFor(u, cul, null, true); } catch { }
                        if (old == null || !IsBannerArmour(old)) continue;
                        ItemObject was;
                        if (!m.TryGetValue(old, out was) || u.Tier > was.Tier) m[old] = u;
                        if (!all.TryGetValue(old, out was) || u.Tier > was.Tier) all[old] = u;
                    }
                    byCul[cid] = m;
                    return m;
                };
                // najpierw wszystkie kultury w grze - zbior "all" (u bohatera 617b liczylo zamiennik z umiejetnoscia noszacego, wiec sztuka moze byc spoza mapy jego kultury)
                foreach (var h in Hero.AllAliveHeroes) if (h != null) mapFor(h.Culture);
                foreach (var mp in MobileParty.All) if (mp != null) mapFor(PartyCulture(mp));
                foreach (var st in TaleWorlds.CampaignSystem.Settlements.Settlement.All) if (st != null) mapFor(st.Culture);
                mapFor(null);
                if (all.Count == 0) { Log.Info("UniqueLaw (617e naprawa zapisu): 617b nie dawalo zbroi z herbem w zadnej kulturze - nic do zrobienia."); return; }
                var names = new List<string>();
                foreach (var kv in all) names.Add(kv.Key.StringId + " (za " + kv.Value.StringId + ")");
                Log.Info("UniqueLaw (617e naprawa zapisu): zbroje z herbem, ktore 617b dawalo jako zamiennik - " + string.Join(", ", names.ToArray()) + ".");
                Func<ItemObject, BasicCultureObject, Hero, ItemObject> fresh = (t, cul, wearer) =>
                {
                    ItemObject u;
                    var m = mapFor(cul);
                    if (!m.TryGetValue(t, out u) && !all.TryGetValue(t, out u)) return null;
                    var sub = wearer != null ? StandInFor(u, cul, wearer) : StandInFor(u, cul);
                    return sub != null && !IsBannerArmour(sub) ? sub : null;
                };
                int hSw = 0, hKept = 0, heroes = 0, rSw = 0, rKept = 0, places = 0, aSw = 0, aKept = 0, aParties = 0;
                // (1) bohaterowie - zestaw bojowy i cywilny
                foreach (var h in Hero.AllAliveHeroes)
                {
                    if (h == null) continue;
                    bool touched = false;
                    foreach (var eq in new[] { h.BattleEquipment, h.CivilianEquipment })
                    {
                        if (eq == null) continue;
                        for (int s = 0; s <= 11; s++)
                        {
                            ItemObject it;
                            try { it = eq[(EquipmentIndex)s].Item; } catch { continue; }
                            if (it == null || !all.ContainsKey(it)) continue;
                            bool own = false;
                            try { own = UniqueCanon.InXmlTemplate(h.CharacterObject, it.StringId) == true; } catch { }
                            if (own) continue;   // wlasny szablon XML (sprzed czystek 616) - legalna
                            var sub = fresh(it, h.Culture, h);
                            if (sub == null) { hKept++; Log.Info("UniqueLaw (617e naprawa zapisu): " + h.Name + " - " + it.StringId + " zostaje (brak zamiennika bez herbu)."); continue; }
                            eq[(EquipmentIndex)s] = new EquipmentElement(sub);
                            hSw++; touched = true;
                            Log.Info("UniqueLaw (617e naprawa zapisu): " + h.Name + " (" + (h.Culture != null ? h.Culture.StringId : "?") + ") - " + it.StringId + " -> " + sub.StringId + ".");
                            try
                            {
                                if (ValyrianBlades.Physical(h) && _playerLines != null)
                                    _playerLines.Add(it.Name + " (worn by " + (h == Hero.MainHero ? "you" : h.Name.ToString()) + "): it bore its owner's banner and troubled the battle - " + sub.Name + " took its place.");
                            }
                            catch { }
                        }
                    }
                    if (touched) heroes++;
                }
                // (2) magazyn DTE gracza, tabory (gracz i AI), targi miast
                Action<ItemRoster, BasicCultureObject, string> fixRoster = (roster, cul, place) =>
                {
                    if (roster == null) return;
                    bool touched = false;
                    for (int i = roster.Count - 1; i >= 0; i--)
                    {
                        var el = roster.GetElementCopyAtIndex(i);
                        var it = el.EquipmentElement.Item;
                        if (it == null || el.Amount <= 0 || !all.ContainsKey(it)) continue;
                        var sub = fresh(it, cul, null);
                        if (sub == null) { rKept += el.Amount; continue; }
                        int n = el.Amount;
                        roster.AddToCounts(el.EquipmentElement, -n);
                        roster.AddToCounts(sub, n);
                        rSw += n; touched = true;
                        if (place != null) Log.Info("UniqueLaw (617e naprawa zapisu): " + place + " - " + it.StringId + " x" + n + " -> " + sub.StringId + ".");
                    }
                    if (touched) places++;
                };
                var pc = PlayerCulture();
                fixRoster(DteArmory(), pc, "magazyn DTE gracza");
                foreach (var mp in MobileParty.All)
                {
                    if (mp == null || mp.ItemRoster == null) continue;
                    bool main = mp == MobileParty.MainParty;
                    fixRoster(mp.ItemRoster, main ? pc : PartyCulture(mp), main ? "tabor gracza" : null);
                }
                foreach (var st in TaleWorlds.CampaignSystem.Settlements.Settlement.All)
                {
                    try { if (st != null && st.IsTown && st.ItemRoster != null) fixRoster(st.ItemRoster, st.Culture, null); } catch { }
                }
                // (3) magazyny DTE partii AI (MBGUID -> item -> liczba)
                try
                {
                    var t = AccessTools.TypeByName("DynamicTroopEquipmentReupload.EveryoneCampaignBehavior");
                    var f = t != null ? AccessTools.Field(t, "PartyArmories") : null;
                    var map = f != null ? f.GetValue(null) as System.Collections.IDictionary : null;
                    if (map != null)
                        foreach (System.Collections.DictionaryEntry e in map)
                        {
                            var inner = e.Value as System.Collections.IDictionary;
                            if (inner == null) continue;
                            List<object> keys = null;
                            foreach (System.Collections.DictionaryEntry kv in inner)
                            {
                                var it = kv.Key as ItemObject;
                                if (it == null || !all.ContainsKey(it)) continue;
                                if (keys == null) keys = new List<object>();
                                keys.Add(kv.Key);
                            }
                            if (keys == null) continue;
                            BasicCultureObject cul = null;
                            try { if (e.Key is MBGUID) cul = PartyCulture(FindParty((MBGUID)e.Key)); } catch { }
                            bool touched = false;
                            foreach (var k in keys)
                            {
                                int n = 0;
                                try { n = Convert.ToInt32(inner[k]); } catch { }
                                if (n <= 0) continue;
                                var sub = fresh((ItemObject)k, cul, null);
                                if (sub == null) { aKept += n; continue; }
                                inner.Remove(k);
                                int have = 0;
                                try { if (inner.Contains(sub)) have = Convert.ToInt32(inner[sub]); } catch { }
                                inner[sub] = have + n;
                                aSw += n; touched = true;
                            }
                            if (touched) aParties++;
                        }
                }
                catch (Exception e) { Log.Error("UniqueLaw.Fix617e(DTE AI)", e); }
                Log.Info("UniqueLaw (617e naprawa zapisu, raz na kampanie): bohaterowie - " + hSw + " szt. zbroi z herbem zamienionych u " + heroes + " bohaterow, "
                         + hKept + " zostawione (brak zamiennika); magazyn DTE gracza, tabory i targi - " + rSw + " szt. w " + places + " miejscach, " + rKept
                         + " zostawione; magazyny DTE AI - " + aSw + " szt. w " + aParties + " partiach, " + aKept + " zostawione.");
            }
            catch (Exception e) { Log.Error("UniqueLaw.Fix617e", e); }
        }


        private static bool Has(Equipment eq, ItemObject it)
        {
            try
            {
                for (int s = 0; s < 12; s++)
                    if (eq[(EquipmentIndex)s].Item == it) return true;
            }
            catch { }
            return false;
        }

        // Szablon XML postaci: BasicCharacterObject._equipmentRoster. UWAGA: dla
        // bohatera CharacterObject.BattleEquipments zwraca jego BIEZACY ekwipunek
        // (HeroObject.BattleEquipment), nie szablon - sprawdzone w dekompilacji 16.09;
        // przez to "czy ma we wzorcu" byloby zawsze prawda. Wedrowiec stworzony
        // z szablonu dziedziczy ten sam roster (CharacterObject.CreateFrom).
        private static readonly System.Reflection.FieldInfo FRoster = AccessTools.Field(typeof(BasicCharacterObject), "_equipmentRoster");

        private static bool InTemplate(CharacterObject co, ItemObject it)
        {
            try
            {
                var ro = FRoster != null && co != null ? FRoster.GetValue(co) as MBEquipmentRoster : null;
                var all = ro != null ? ro.AllEquipments : null;
                if (all == null) return false;
                foreach (var eq in all) if (eq != null && Has(eq, it)) return true;
            }
            catch { }
            return false;
        }

        /// <summary>616b: prawo do unikatu z kanonu (UniqueCanon.OwnerOf). Bez pana - kazdy; wlasciciel - tak; wlasciciel nie zyje albo nie ma swojej
        /// sztuki - kto ma, ten nosi (nadmiar - spis 616c); wlasciciel ma swoja - u innego kopia. Mapa wlascicieli nieznana - stara regula (OldMayWear).</summary>
        private static bool MayWear(Hero h, ItemObject it)
        {
            try
            {
                string id = it.StringId;
                // integracja 278: wzor spoza starej tabeli Owners i bez wpisu w mapie (np. czeka na postac z tabeli imion) - zostaje; nadmiar zalatwi spis
                // 617a/617b: limit wiekszy niz 1 (zakon o stalej liczbie czlonkow; sztuki wykute przez gracza) - nosi, kto ma; nadmiar ponad limit
                // zalatwia spis 616c wedlug pierwszenstwa (wlasciciel, swoi, rod gracza...). Inaczej wykuta przez gracza kopia schodzilaby z towarzysza.
                if (UniqueCanon.Limit(id) > 1) return true;
                // recenzja 617 (kanon 5): rzecz rodu - kazdy bohater rodu nosi swoja, poza rodem jedna sztuka; o nadmiarze decyduje spis 616c
                if (UniqueCanon.HouseOf(id) != null) return true;
                if (!UniqueCanon.OwnerKnown(id)) return !InOldOwners(id) || OldMayWear(h, it);
                var owner = UniqueCanon.OwnerOf(id);
                if (owner == null || owner == h) return true;
                if (!owner.IsAlive) return true;
                return !OwnerHolds(owner, it);
            }
            catch { return true; }
        }

        /// <summary>616b: wlasciciel ma swoja sztuke - w zestawie (bojowy, cywilny, ukrycia; sloty 0-9) albo w taborze partii, ktora prowadzi.</summary>
        internal static bool OwnerHolds(Hero owner, ItemObject it)   // 616d: takze UniqueCensus.PlayerShare
        {
            try
            {
                // integracja 278: u bohatera spoza rodu gracza liczy sie tylko zestaw bojowy - cywilny/ukrycia to blizniak tej samej sztuki
                // (po zdobyczy bojowej zostawal na jencu i odbieral zdobywcy prawo do unikatu); rod gracza - kazdy zestaw to osobna sztuka
                bool phys = ValyrianBlades.Physical(owner);
                foreach (var eq in ValyrianBlades.Sets(owner))
                {
                    if (eq == null) continue;
                    if (!phys && !ReferenceEquals(eq, owner.BattleEquipment)) continue;
                    for (int s = 0; s <= 11; s++)   // 617b: z uprzeza
                        if (eq[(EquipmentIndex)s].Item == it) return true;
                }
                var mp = owner.PartyBelongedTo;
                if (mp != null && mp.LeaderHero == owner && mp.ItemRoster != null && mp.ItemRoster.GetItemNumber(it) > 0) return true;
            }
            catch { }
            return false;
        }

        /// <summary>616d: powod zdjecia unikatu z bohatera (MayWear = false) - do logu (PL) i komunikatu gracza (EN).</summary>
        private static void WearReason(ItemObject it, out string why, out string whyEn)
        {
            why = "stara regula (szablon/nazwisko)"; whyEn = "it belongs to its owner";
            try
            {
                if (!UniqueCanon.OwnerKnown(it.StringId)) return;
                var owner = UniqueCanon.OwnerOf(it.StringId);
                if (owner == null) return;
                why = "wlasciciel " + owner.Name + " zyje i ma swoja sztuke";
                whyEn = owner.Name + " still has the true piece";
            }
            catch { }
        }

        private static bool InOldOwners(string id)
        {
            if (id == null) return false;
            for (int i = 0; i < Owners.Length; i++) if (id.StartsWith(Owners[i][0], StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>Stara regula (do 615): item we wlasnym szablonie XML (wedrowcy ROT, lordowie z XML) albo nazwisko z Owners.
        /// 616b: tylko gdy mapa wlascicieli kanonu nie zna tego wzoru. Recenzja 616b: szablon z kopii SPRZED czystek (UniqueCanon.InXmlTemplate) -
        /// UniqueTemplates616 czysci szablony bohaterow przed UniqueLaw.OnSession (LegendaryLaw rejestrowany wczesniej), wiec zywy szablon juz nie ma
        /// unikatu i wlasciciele spoza tabeli Owners (Loras, Mace, Lyanna, Ned, Margaery...) tracili oryginaly przy pierwszym wczytaniu z 616.</summary>
        private static bool OldMayWear(Hero h, ItemObject it)
        {
            try
            {
                var xml = UniqueCanon.InXmlTemplate(h.CharacterObject, it.StringId);
                if (xml == true || (xml == null && InTemplate(h.CharacterObject, it))) return true;
                string name = h.Name != null ? h.Name.ToString() : "";
                string id = it.StringId ?? "";
                for (int i = 0; i < Owners.Length; i++)
                {
                    if (!id.StartsWith(Owners[i][0], StringComparison.Ordinal)) continue;
                    foreach (var part in Owners[i][1].Split('|'))
                        if (part.Length > 0 && name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                }
            }
            catch { }
            return false;
        }

        /// <summary>Bohaterowie (gracz tez): unikat nie na wlascicielu schodzi
        /// na rzecz zamiennika w kulturze bohatera. Sloty 0-3 i 5-9 (sztandar 4,
        /// kon i uprzaz poza prawem).</summary>
        private static void SweepHeroes()
        {
            try
            {
                int swapped = 0, gone = 0, heroes = 0, player = 0;
                foreach (var h in Hero.AllAliveHeroes)
                {
                    if (h == null) continue;
                    bool touched = false;
                    foreach (var eq in new[] { h.BattleEquipment, h.CivilianEquipment })
                    {
                        if (eq == null) continue;
                        for (int s = 0; s <= 11; s++)
                        {
                            if (s == 4 || s == 10) continue;   // sztandar i kon poza prawem; 617b: uprzaz (11) z nazwa rodu/zakonu - tak
                            ItemObject it;
                            try { it = eq[(EquipmentIndex)s].Item; } catch { continue; }
                            if (it == null || !UniqueGear.Is(it) || MayWear(h, it)) continue;
                            var sub = StandInFor(it, h.Culture, h);   // Z16: w granicy umiejetnosci noszacego
                            eq[(EquipmentIndex)s] = sub != null ? new EquipmentElement(sub) : default(EquipmentElement);
                            if (sub != null) swapped++; else gone++;
                            touched = true;
                            string why, whyEn;
                            WearReason(it, out why, out whyEn);
                            bool mine = ValyrianBlades.Physical(h);
                            Log.Info("UniqueLaw: " + h.Name + " (" + (h.Culture != null ? h.Culture.StringId : "?") + ") zdejmuje "
                                     + it.StringId + " (" + it.Name + ") -> " + (sub != null ? sub.StringId : "nic") + " (" + why + (mine ? ", rod gracza" : "") + ").");
                            if (mine)
                            {
                                player++;
                                string who = h == Hero.MainHero ? "you" : h.Name.ToString();
                                if (_playerLines != null)   // 616d: zbiorczo z magazynem i taborem (PlayerSummary)
                                    _playerLines.Add(it.Name + " (worn by " + who + "): " + whyEn + " - " + (sub != null ? sub.Name + " took its place." : "nothing took its place."));
                                else if (h == Hero.MainHero)
                                    Log.Player(it.Name + " belongs to its owner alone - "
                                               + (sub != null ? "you wear " + sub.Name + " instead." : "it is gone from your back."), sub == null);
                            }
                        }
                    }
                    if (touched) heroes++;
                }
                if (swapped > 0 || gone > 0)
                    Log.Info("UniqueLaw: bohaterowie - " + swapped + " sztuk zamienionych, " + gone + " zdjetych bez zamiennika, u "
                             + heroes + " osob (w tym gracz: " + player + " szt.).");
            }
            catch (Exception e) { Log.Error("UniqueLaw.SweepHeroes", e); }
        }

        // ---------------------------------------------------------------- nabor DTE

        // 616d: glebokosc wywolan DTE, ktore tworza sprzet z niczego (zakup broni miotanej za nadmiar, sprzet startowy rekrutow) - tam drzwi zamieniaja
        // kazdy unikat jak dotad (sztuka z niczego to kopia); lup, zwrot sprzetu z bitwy i sprzet poleglych to przeniesienie - decyzja pierwszenstwa
        [ThreadStatic] private static int _fromNothing;
        public static void FromNothingPrefix() { _fromNothing++; }
        public static void FromNothingFinalizer() { if (_fromNothing > 0) _fromNothing--; }

        /// <summary>Prefix na DTE ArmyArmory.AddItemToArmory(ItemObject item, int count):
        /// unikat w drzwiach magazynu gracza zamienia sie w zamiennik (kultura gracza).
        /// 616d (pod UniqueCopyGuard): sztuka przeniesiona (lup, zwrot z bitwy) zostaje, jesli wedlug pierwszenstwa 616c moze byc u rodu gracza
        /// (UniqueCensus.PlayerKeep - wlasciciel nie zyje albo nie ma swojej, a rod gracza nie ma innej sztuki); zamienia sie tylko nadmiar. Linia logu
        /// z nazwa, miejscem i powodem na kazda zamiane i kazda zostawiona sztuke.</summary>
        public static bool IntakePlayer(ref ItemObject __0, ref int __1)
        {
            try
            {
                if (__0 == null || !Settings.Current.UniqueGearLawEnabled || !UniqueGear.Is(__0)) return true;
                var was = __0;
                int n = Math.Max(1, __1);
                int keep = 0;
                string why = _fromNothing > 0 ? "sprzet z niczego (zakup/rekrut DTE)" : "polityka drzwi DTE (Unique Copy Guard wylaczony)";
                string whyEn = "it is not yours to keep";
                if (_fromNothing <= 0 && UniqueCensus.GuardOn)
                {
                    try
                    {
                        var dte = DteArmory();
                        int others = UniqueCensus.PlayerSideCount(was, null, false, dte);
                        keep = UniqueCensus.PlayerKeep(was, n, others, out why, out whyEn);
                    }
                    catch (Exception e) { Log.Error("UniqueLaw.IntakePlayer(616d)", e); keep = 0; why = "blad decyzji 616d - polityka drzwi"; }
                    if (keep > 0)
                        Log.Info("UniqueLaw (drzwi): magazyn DTE gracza - " + was.StringId + " (" + was.Name + ") x" + keep + " zostaje (616d: " + why + ").");
                    if (keep >= n) return true;
                }
                int k = n - keep;
                var sub = StandInFor(was, PlayerCulture());
                Log.Info("UniqueLaw (drzwi): magazyn DTE gracza - " + was.StringId + " (" + was.Name + ") x" + k + " -> " + (sub != null ? sub.StringId : "nic (brak zamiennika)")
                         + " (" + why + ").");
                string tail = whyEn == "it is not yours to keep" ? "" : " (" + whyEn + ")";
                if (keep > 0)
                {
                    // czesc zostaje: oryginal wchodzi w liczbie keep, nadmiar - zamiennik wprost do rosteru DTE
                    __1 = keep;
                    if (sub != null)
                    {
                        var r = DteArmory();
                        if (r != null) { r.AddToCounts(sub, k); _inPlayer += k; } else _inGone += k;
                    }
                    else _inGone += k;
                    Log.Player(was.Name + " x" + k + " is not yours to keep" + tail + " - "
                               + (sub != null ? "the quartermaster took " + sub.Name + " in its place; you keep one." : "struck from the stores; you keep one."));
                    return true;
                }
                if (sub == null)
                {
                    _inGone += n;
                    Log.Player(was.Name + " x" + n + " is not yours to keep" + tail + " - struck from the stores.", true);
                    return false;
                }
                _inPlayer += n;
                __0 = sub;
                Log.Player(was.Name + " x" + n + " is not yours to keep" + tail + " - the quartermaster took " + sub.Name + " in its place.");
                return true;
            }
            catch { return true; }
        }

        /// <summary>Prefix na DTE EveryoneCampaignBehavior.AddItemToPartyArmory(MBGUID partyId,
        /// ItemObject item, int count): to samo dla magazynow AI (kultura partii).
        /// Tedy idzie i codzienny los DTE, i lup z bitwy - jedno miejsce, cala strumien.</summary>
        public static bool IntakeAi(MBGUID __0, ref ItemObject __1, int __2)
        {
            try
            {
                if (__1 == null || !Settings.Current.UniqueGearLawEnabled || !UniqueGear.Is(__1)) return true;
                var sub = StandInFor(__1, PartyCulture(FindParty(__0)));
                int n = Math.Max(1, __2);
                if (sub == null) { _inGone += n; return false; }
                _inAi += n;
                __1 = sub;
                return true;
            }
            catch { return true; }
        }

        internal static void ApplyAll(Harmony h)
        {
            try
            {
                var tA = AccessTools.TypeByName("DynamicTroopEquipmentReupload.ArmyArmory");
                var tE = AccessTools.TypeByName("DynamicTroopEquipmentReupload.EveryoneCampaignBehavior");
                var mA = tA != null ? AccessTools.Method(tA, "AddItemToArmory") : null;
                var mE = tE != null ? AccessTools.Method(tE, "AddItemToPartyArmory") : null;
                if (mA != null) h.Patch(mA, prefix: new HarmonyMethod(typeof(UniqueLaw), "IntakePlayer"));
                if (mE != null) h.Patch(mE, prefix: new HarmonyMethod(typeof(UniqueLaw), "IntakeAi"));
                Log.Info("UniqueLaw: nabor do magazynow DTE " + (mA != null ? "gracza" : "gracza BRAK") + " / " + (mE != null ? "AI" : "AI BRAK")
                         + " - unikaty imienne zamieniaja sie w drzwiach na zamienniki wlasnej kultury (gracz: 616d - tylko nadmiar wedlug pierwszenstwa).");
            }
            catch (Exception e) { Log.Error("UniqueLaw.ApplyAll", e); }
            // 616d: zrodla sprzetu z niczego u gracza - drzwi zamieniaja tam kazdy unikat (flaga _fromNothing)
            try
            {
                var tA = AccessTools.TypeByName("DynamicTroopEquipmentReupload.ArmyArmory");
                var tR = AccessTools.TypeByName("DynamicTroopEquipmentReupload.Patches.RecruitmentPatch");
                var m1 = tA != null ? AccessTools.Method(tA, "SellExcessEquipmentForThrowingWeapons") : null;
                var m2 = tR != null ? AccessTools.Method(tR, "AddStartingEquipmentToPlayerArmory") : null;
                var pre = new HarmonyMethod(typeof(UniqueLaw), nameof(FromNothingPrefix));
                var fin = new HarmonyMethod(typeof(UniqueLaw), nameof(FromNothingFinalizer));
                if (m1 != null) h.Patch(m1, prefix: pre, finalizer: fin);
                if (m2 != null) h.Patch(m2, prefix: pre, finalizer: fin);
                Log.Info("UniqueLaw (616d): sprzet z niczego w drzwiach gracza - zakup broni miotanej " + (m1 != null ? "OK" : "BRAK") + ", sprzet rekruta " + (m2 != null ? "OK" : "BRAK")
                         + "; reszta naboru (lup, zwrot z bitwy) - decyzja pierwszenstwa 616c.");
            }
            catch (Exception e) { Log.Error("UniqueLaw.ApplyAll(616d)", e); }
            // 616b: wybor nagrody turnieju TXP (gracz wybiera z listy - SetTournamentSelectedPrize omija FightTournamentGame.GetTournamentPrize i PrizePostfix)
            try
            {
                var tB = AccessTools.TypeByName("TournamentsXPanded.Behaviors.TournamentsXPandedBehavior");
                var mS = tB != null ? AccessTools.Method(tB, "OnSelectPrize", new[] { typeof(List<InquiryElement>) }) : null;
                if (mS != null)
                {
                    h.Patch(mS, prefix: new HarmonyMethod(typeof(UniqueLaw), nameof(TxpSelectPrefix)));
                    Log.Info("UniqueLaw: wybor nagrody TXP (OnSelectPrize) - unikat z listy wyboru zamienia sie na zamiennik (616b).");
                }
                else Log.Info("UniqueLaw: wybor nagrody TXP - " + (tB == null ? "brak TournamentsXPandedBehavior" : "brak metody OnSelectPrize(List<InquiryElement>)")
                              + " - latka 616b niewpieta (nagrode z niczego lapie dalej PrizePostfix, jesli przejdzie przez GetTournamentPrize).");
            }
            catch (Exception e) { Log.Error("UniqueLaw.ApplyAll(TXP)", e); }
        }

        private static int _txpStumbles;

        /// <summary>616b: prefiks TXP OnSelectPrize(List&lt;InquiryElement&gt;) - wybrana pozycja z unikatem (UniqueCanon.IsLimited, takze stal valyrianska)
        /// zamienia sie na zamiennik kultury miasta (UniqueLaw.StandInFor; bron - LegendaryLaw.ReplacementFor, gdy StandInFor nic nie da). Brak zamiennika
        /// (korona) - wybor pusty, TXP nic nie zapisuje. Klucz UniqueGearLawEnabled.</summary>
        public static void TxpSelectPrefix(List<InquiryElement> __0)
        {
            try
            {
                if (__0 == null || __0.Count == 0 || Settings.Current == null || !Settings.Current.UniqueGearLawEnabled) return;
                string sid = __0[0] != null && __0[0].Identifier != null ? __0[0].Identifier.ToString() : null;
                if (string.IsNullOrEmpty(sid) || !UniqueCanon.IsLimited(sid)) return;
                var it = MBObjectManager.Instance.GetObject<ItemObject>(sid);
                if (it == null) return;
                BasicCultureObject cul = null;
                try { var st = TaleWorlds.CampaignSystem.Settlements.Settlement.CurrentSettlement; cul = st != null ? st.Culture : null; } catch { }
                var sub = StandInFor(it, cul);
                if (sub == null && it.HasWeaponComponent) { try { sub = LegendaryLaw.ReplacementFor(it); } catch { } }
                if (sub == null)
                {
                    __0.Clear();
                    Log.Player(it.Name + " is a named piece - only one exists, and no arena can offer it as a prize.", true);
                    Log.Info("UniqueLaw: nagroda TXP " + sid + " - wybor odrzucony (brak zamiennika).");
                    return;
                }
                __0[0] = new InquiryElement(sub.StringId, sub.Name != null ? sub.Name.ToString() : sub.StringId, null, true, null);
                Log.Player(it.Name + " is a named piece - only one exists. The arena will give " + sub.Name + " instead.");
                Log.Info("UniqueLaw: nagroda TXP " + sid + " -> " + sub.StringId + " (616b).");
            }
            catch (Exception e) { if (_txpStumbles++ < 2) Log.Error("UniqueLaw.TxpSelectPrefix", e); }
        }
    }
}
