using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// PRZETOP W ZAKLADCE SMELT (kuznia 1:1, krok 3). Vanilla lista przetopu
    /// pokazuje tylko bron z projektem (IsCraftedWeapon), a wyjscie liczy
    /// z WeaponDesign - pancerz nie mial tam wstepu, u nas zyl osobny
    /// tygiel w menu miasta. Trzy latki daja jeden wspolny przetop:
    ///  - SmeltingVM.RefreshList (postfix): dokladamy metalowe pancerze/tarcze
    ///    z sakw do listy (ten sam SmeltingItemVM, te same callbacki VM przez
    ///    delegaty); luki/kusze wyjete 03.09 - drewna sie nie przetapia;
    ///  - SmithingModel.GetSmeltingOutputForItem (postfix): dla przedmiotu
    ///    bez WeaponDesign wyjscie liczy nasza receptura (SmeltYield, udzial
    ///    rosnie ze Smithing) - panel materialow pokazuje prawde;
    ///  - CraftingCampaignBehavior.DoSmelting (prefix): przedmiot bez
    ///    WeaponDesign idzie nasza sciezka (materialy, XP, stamina, nauka
    ///    wzorow do RangedLore) - oryginal wolal item.WeaponDesign.Template
    ///    i na pancerzu skonczyloby sie NullReference.
    /// </summary>
    internal static class SmeltTab
    {
        /// <summary>Nasz kandydat do tygla: metalowy pancerz/tarcza z niepustym odzyskiem (luki/kusze wyjete - drewno).</summary>
        internal static bool OurSmeltable(ItemObject it)
        {
            try
            {
                if (it == null || it.WeaponDesign != null) return false;   // bron z projektem robi vanilla
                // LUKI/KUSZE POZA TYGLEM (Jeff 03.09: "lukow i kusz nie da sie
                // melted, to przeciez drewno!") - drewna sie nie przetapia.
                // Nauka wzorow luków zostaje droga rozbiorki u kowala (TakeApart),
                // a SmeltYield i tak oddawal z nich tylko zelazne okucia.
                bool armour = (it.HasArmorComponent || it.ItemType == ItemObject.ItemTypeEnum.Shield)
                              && Recipes.IsMetalwork(it);
                if (!armour) return false;
                if (SmeltScraps.On && SmeltTruth.ArmourOnceOn) { var mm = Recipes.MassSmeltMilli(it, SmeltTruth.Share()); if (mm != null) { for (int g = 1; g <= 6; g++) if (mm[g] > 0) return true; return false; } }   // m96-receptury: dokladny odzysk (rekawica 0.4 sztaby tez sie topi)
                return YieldFor(it).Count > 0;
            }
            catch { return false; }
        }

        private static readonly HashSet<string> _capLogged = new HashSet<string>();

        /// <summary>Odzysk wedle naszej receptury - ten sam co w starym tyglu.</summary>
        internal static List<Recipes.Part> YieldFor(ItemObject it)
        {
            var s = Settings.Current;
            var r = Recipes.For(it);
            int skill = Hero.MainHero.GetSkillValue(DefaultSkills.Crafting);
            float share = MathF.Min(0.9f, s.SmeltingReturnShare + skill * s.SmeltingSkillBonus);
            var y = Recipes.SmeltYield(r, share);
            // PETLA "METAL Z NICZEGO" (audyt 04.10, docs/AUDYT-PRODUKCJI-MODY.md): kucie w CRAFT BK
            // liczy metal z punktow ochrony (Recipes.ArmourUnits), a przetop z WAGI (Recipes.For) -
            // korpus t5 18 kg: wykucie 10 Fine + 1 Steel, przetop 14 Fine + 4 Steel, kazdy cykl na plus.
            // Przetop nie odda wiecej metalu niz ulamek KOSZTU WYKUCIA tej samej sztuki.
            try
            {
                if (s.SmeltCapToCraftCost && r.Kg == null)   // m96-receptury: przepis z masy ma sufit w samej regule (najwyzej polowa kg przepisu), a r.Parts to sztuki do otwarcia
                {
                    // n20-kuznia (klucz SmeltCapFromForgeBill): od 04.10 (audyt K1, FletchForge) kwit CRAFT BK pancerza = Recipes.For (z WAGI), wiec sufit od
                    // punktow ochrony (ArmourUnits) cial przetop do ok. 1/10 metalu kucia (lannister_light_armor: 30 -> 5 przy kwicie ok. 60). Sufit od prawdziwego
                    // kwitu: metal receptury (tarcza - tylko gdy CRAFT BK liczy ja ta sama receptura, BkShieldBillByRecipe; inaczej jak dotad bez sufitu).
                    int u = s.SmeltCapFromForgeBill
                        ? (it.HasArmorComponent || s.BkShieldBillByRecipe ? MetalOf(r) : 0)
                        : Recipes.ArmourUnits(it);
                    if (u > 0)
                    {
                        int total = 0; foreach (var p in y) total += p.Count;
                        int cap = Math.Max(1, (int)(u * MathF.Min(share, 0.5f)));
                        if (total > cap)
                        {
                            var capped = new List<Recipes.Part>();
                            int left = cap;
                            foreach (var p in y)
                            {
                                if (left <= 0) break;
                                int n = Math.Max(1, (int)Math.Floor(p.Count * (double)cap / total));
                                if (n > left) n = left;
                                capped.Add(new Recipes.Part(p.Item, n));
                                left -= n;
                            }
                            if (_capLogged.Add(it.StringId ?? "")) Log.Info("SmeltTab: przetop " + it.StringId + " przyciety do kosztu wykucia: " + total + " -> " + (cap - left) + " szt. metalu (wykucie " + u + ")."
                                    // po recenzji r4: przy Smelt Keeps Scraps (i liczeniu raz) to tylko regula listy Smelt - prawdziwy wynik liczy SmeltScraps.ArmourMilli
                                    + (SmeltScraps.On && SmeltTruth.ArmourOnceOn ? " (regula listy Smelt; wynik przetopu przy Smelt Keeps Scraps: dokladny udzial, linia 'Przetop resztki')" : ""));
                            y = capped;
                        }
                    }
                }
            }
            catch (Exception e) { Log.Error("SmeltTab.Cap", e); }
            return y;
        }

        private static int MaterialIndex(ItemObject mat)
        {
            for (int i = 0; i < 9; i++)
                if (Recipes.MaterialItem((CraftingMaterials)i) == mat) return i;
            return -1;
        }

        /// <summary>Typy modeli, w ktorych wpielismy OutputPostfix (SmeltTruth.IsOuter - wywolanie zewnetrzne to metoda najbardziej pochodnego z nich).</summary>
        internal static readonly HashSet<Type> PatchedTypes = new HashSet<Type>();

        /// <summary>Wyjscie przetopu dla przedmiotow bez WeaponDesign - z naszej receptury.</summary>
        public static void OutputPostfix(ItemObject item, ref int[] __result, MethodBase __originalMethod)
        {
            try
            {
                if (item == null || __result == null) return;
                // n20-kuznia: postfiks siedzi w metodzie bazy (DefaultSmithingModel) i BK (wola baze) - liczymy tylko w wywolaniu zewnetrznym
                bool outer = SmeltTruth.IsOuter(__originalMethod);
                if (item.WeaponDesign != null)
                {
                    // Jeff 15.10 ("za duzo drewna - z topora 2-3 drewna"): gra oddaje z przetopu broni materialy czesci projektu, takze drewno trzonka
                    // jak nowy material (1-3 sztuki). Drewno sie nie przetapia - spala sie w tyglu (jak luki, 03.09). Metal i wegiel bez zmian.
                    if (Settings.Current != null && Settings.Current.SmeltNoWood)
                    {
                        int w = (int)CraftingMaterials.Wood;
                        if (w >= 0 && w < __result.Length && __result[w] > 0) __result[w] = 0;
                    }
                    // 563: klinga valyrianska przy sztabach (ValyrianIngots) - metal wychodzi WYLACZNIE jako sztaby stali valyrianskiej (ValyrianBlades.SmeltPostfix);
                    // zwykle sztaby z wyniku gry (Iron6 x3, BK przycina do 2-3, BK dokleja surowke) bylyby stala z niczego - zero w kazdym wywolaniu
                    // (wewnetrznym i zewnetrznym), przed SmeltTruth.ApplyWeapon (bez ulamkow do skrzynki resztek); wegiel zostaje
                    if (ValyrianBlades.IngotsOn && ValyrianBlades.Is(item))
                    {
                        for (int g = 1; g <= 6 && g < __result.Length; g++) if (__result[g] > 0) __result[g] = 0;
                        // recenzja 563c/d: stal = sama klinga; zwykly metal oprawy (jelec, rekojesc, glowica - przy kuciu placony zwyklymi sztabami, CostPostfix)
                        // wraca regula przetopu broni - bez tego Lod gubil ok. 0.8 kg zelaza oprawy bez odbiorcy
                        if (outer) SmeltTruth.ApplyVsFittings(item, __result);
                        return;
                    }
                    // n20-kuznia (klucz SmeltWeaponByParts): metal wedlug gatunkow czesci, bez surowki z niczego (po BK - stad tylko zewnetrzne)
                    if (outer) SmeltTruth.ApplyWeapon(item, __result);
                    return;
                }
                if (!OurSmeltable(item)) return;
                // n20-kuznia (klucz SmeltArmourOnce): odzysk raz - wewnetrzne wywolanie (baza wolana przez BK) nic nie dodaje, zewnetrzne PRZYPISUJE metal
                // (BK dokladal tarczy sztabe surowki z niczego: "if (out[1] == 0) out[1]++" przy klasie z sufitem)
                bool once = SmeltTruth.ArmourOnceOn;
                if (once && !outer) return;
                if (once) for (int g = 1; g <= 6 && g < __result.Length; g++) __result[g] = 0;
                // r4-przetop (klucz SmeltKeepsScraps, Jeff 20.10 "tylko czesc"): dokladny udzial receptury bez "kazda czesc najmniej 1" (Recipes.SmeltYield),
                // ulamki do skrzynki resztek (SmeltScraps); tylko przy liczeniu raz - bez SmeltArmourOnce zostaje stara droga (wewnetrzne i zewnetrzne dodaja)
                if (once && SmeltScraps.On) { SmeltScraps.Apply(item, SmeltScraps.ArmourMilli(item), __result); return; }
                foreach (var p in YieldFor(item))
                {
                    int idx = MaterialIndex(p.Item);
                    if (idx >= 0 && idx < __result.Length) __result[idx] += p.Count;
                }
            }
            catch (Exception e) { Log.Error("SmeltTab.Output", e); }
        }

        /// <summary>Sztaby metalu w recepturze (Iron1..Iron6) - kwit kucia pancerza w CRAFT BK i w naszej kuzni (FletchForge.BkArmorBillPostfix = Recipes.For).</summary>
        private static int MetalOf(Recipes.Recipe r)
        {
            int n = 0;
            if (r.Parts == null) return 0;
            foreach (var p in r.Parts)
            {
                int idx = MaterialIndex(p.Item);
                if (idx >= 1 && idx <= 6 && p.Count > 0) n += p.Count;
            }
            return n;
        }

        /// <summary>Przetop przedmiotu bez WeaponDesign - nasza sciezka zamiast vanilla (tam czeka NullReference).</summary>
        public static bool DoSmeltingPrefix(CraftingCampaignBehavior __instance, Hero currentCraftingHero, EquipmentElement equipmentElement)
        {
            try
            {
                var item = equipmentElement.Item;
                if (item == null || item.WeaponDesign != null) return true;

                var model = Campaign.Current.Models.SmithingModel;
                var roster = MobileParty.MainParty.ItemRoster;

                // STRAZNIK UJEMNYCH SAKW (Jeff 27.08: "discarduje armour i znika
                // caly ekwipunek"). Bez eventu przetopu (nizej) lista Smelt nie
                // odswiezala sie i po zdjeciu OSTATNIEJ sztuki pozycja dalej
                // byla klikalna - AddToCounts(-1) na nieistniejacym wpisie robil
                // UJEMNY stos, a ekran ekwipunku z takim rosterem pokazuje pustke
                // we WSZYSTKICH kategoriach. Nie ma sztuki = nie ma przetopu.
                int idx = roster.FindIndexOfElement(equipmentElement);
                if (idx < 0 || roster.GetElementNumber(idx) <= 0)
                {
                    Log.Info("Przetop (Smelt): pozycji " + item.StringId + " juz nie ma w sakwach - klik zignorowany.");
                    return false;
                }

                // r4-przetop: okno prawdziwego przetopu - wynik liczony raz ze skrzynki resztek, nowa skrzynka zapisana zaraz po wydaniu metalu
                SmeltScraps.Begin(item);
                int[] outp;
                try
                {
                    outp = model.GetSmeltingOutputForItem(item);
                    for (int i = 8; i >= 0; i--)
                        if (outp[i] != 0) roster.AddToCounts(model.GetCraftingMaterialItem((CraftingMaterials)i), outp[i]);
                    SmeltScraps.End(true);
                }
                catch { SmeltScraps.End(false); throw; }
                roster.AddToCounts(equipmentElement, -1);
                SmeltScraps.Announce(item);
                currentCraftingHero.AddSkillXp(DefaultSkills.Crafting, model.GetSkillXpForSmelting(item));
                int cost = model.GetEnergyCostForSmelting(item, currentCraftingHero);
                __instance.SetHeroCraftingStamina(currentCraftingHero, __instance.GetHeroCraftingStamina(currentCraftingHero) - cost);
                // zamiast vanillowych badan czesci: przetop nieznanego wzoru uczy go
                // w calosci, znanego - punkty i losowe odkrycie nie wyzej niz jego tier
                RangedLore.OnSmelted(item);   // unikaty tez: OnSmelted -> Learn -> LearnUnique
                // event jak w vanilli - na nim UI odswieza liste przetopu
                // (bez niego martwe pozycje zostawaly klikalne)
                try
                {
                    var disp = CampaignEventDispatcher.Instance;
                    var mEv = AccessTools.Method(disp.GetType(), "OnEquipmentSmeltedByHero");
                    if (mEv != null) mEv.Invoke(disp, new object[] { currentCraftingHero, equipmentElement });
                }
                catch { }
                Log.Info("Przetop (zakladka Smelt): " + item.StringId + " | metal: " + SmeltTruth.Metal(outp));   // n20-kuznia: wynik w linii (pancerz liczony raz)
                return false;
            }
            catch (Exception e) { Log.Error("SmeltTab.DoSmelting", e); return true; }
        }

        /// <summary>
        /// ROZEBRANA LEGENDA ODDAJE KOMPLET SWOICH CZESCI (Jeff 29.08: "musze
        /// moc smelt Brightroar i dostac od razu wszystkie czesci, bo jest
        /// jedna na swiecie - zeby nie bylo, ze czesci nie dostane i nie zloze").
        /// Czesci legend sa ukryte w projektowniku (LegendaryLaw.LockLegendPieces),
        /// wiec jedyna droga do odkucia legendy to POSIADAC i rozebrac oryginal:
        /// wtedy wszystkie jej czesci zostaja odkryte i odblokowane.
        /// </summary>
        public static void DoSmeltingPostfix(CraftingCampaignBehavior __instance, Hero currentCraftingHero, EquipmentElement equipmentElement, bool __runOriginal)
        {
            try
            {
                var item = equipmentElement.Item;
                if (item == null || item.WeaponDesign == null) return;
                // 177-2 (krytyka pkt 5): Harmony wola postfiks takze, gdy prefiks zablokowal przetop (ValyrianBlades.SmeltPrefix) - bez przetopu nic
                // nie odkrywamy; stali valyrianskiej nigdy (jej czesci ukryte zawsze - jedyna droga to przekucie w Qohorze)
                if (!__runOriginal) return;
                UniqueForged617.Unmade(item);   // recenzja 617 (kanon 8): bron przetopiona (vanilla DoSmelting) - ksiega wykutych unikatow o 1 w dol
                // 614 (Jeff 17.11): klinga valyrianska przetopiona na sztaby (ValyrianIngots) oddaje wzory czesci jak inne legendy; sama klinga VS (IsVsPiece)
                // otwarta, ale zostaje ukryta w projektancie - odkrywa ja tylko kuznia z kowalem z perkiem (ValyrianBlades.CraftingVmPrefix), kucie za bramka
                bool vs = ValyrianBlades.Is(item);
                if (vs && !ValyrianBlades.IngotsOn) return;
                if (!vs) SmeltTruth.OnWeaponSmelted(item);   // n20-kuznia: linia "Przetop broni (n20-kuznia)" - czesci -> wynik (raz na wzor w sesji)
                if (!vs && !LegendaryLaw.IsLegend(item)) return;
                var design = item.WeaponDesign;
                var template = AccessTools.Field(typeof(WeaponDesign), "Template").GetValue(design) as CraftingTemplate;
                var fHide = AccessTools.Field(typeof(CraftingPiece), "<IsHiddenOnDesigner>k__BackingField");
                var mOpen = AccessTools.Method(typeof(CraftingCampaignBehavior), "OpenPart");
                int opened = 0;
                foreach (var el in design.UsedPieces)
                {
                    var piece = el != null ? el.CraftingPiece : null;
                    if (piece == null) continue;
                    if (fHide != null && piece.IsHiddenOnDesigner && !(vs && ValyrianBlades.IsVsPiece(piece))) fHide.SetValue(piece, false);
                    if (mOpen != null && template != null)
                        try { mOpen.Invoke(__instance, new object[] { piece, template, true }); } catch { }
                    opened++;
                }
                if (opened > 0)
                {
                    Log.Player("The " + item.Name + " is broken down to its bones - all " + opened
                               + " parts are yours, and yours alone, to reforge" + (vs && Settings.Current != null
                                   && !ValyrianBlades.CanForge(currentCraftingHero)   // 614 recenzja pkt 3: kowal z perkiem - bez dopisku; 625a: i z sekretem Qohoru
                                   ? " (its Valyrian blade only by " + ValyrianBlades.WhoForgesInline() + ")" : "") + ".", true);
                    Log.Info("SmeltTab: legenda " + item.StringId + " rozebrana - " + opened + " czesci odkrytych i odblokowanych.");
                }
            }
            catch (Exception e) { Log.Error("SmeltTab.DoSmeltingPostfix", e); }
        }

        /// <summary>Lista przetopu: za vanillowymi broniami dokladamy nasze pancerze i luki.</summary>
        public static void RefreshListPostfix(object __instance)
        {
            try
            {
                var s = Settings.Current;
                if (s == null || !s.CraftingEnabled) return;
                var list = Traverse.Create(__instance).Property("SmeltableItemList").GetValue() as System.Collections.IList;
                if (list == null) return;
                var tVm = __instance.GetType();
                var mSel = AccessTools.Method(tVm, "OnItemSelection");
                var mLock = AccessTools.Method(tVm, "ProcessLockItem");
                var mIsLocked = AccessTools.Method(tVm, "IsItemLocked");
                var tItem = QuartermasterLaw.FindType(
                    "TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.Smelting.SmeltingItemVM");
                if (mSel == null || mLock == null || tItem == null) return;

                var dSelType = typeof(Action<>).MakeGenericType(tItem);
                var dLockType = typeof(Action<,>).MakeGenericType(tItem, typeof(bool));
                var dSel = Delegate.CreateDelegate(dSelType, __instance, mSel);
                var dLock = Delegate.CreateDelegate(dLockType, __instance, mLock);
                var ctor = AccessTools.Constructor(tItem,
                    new[] { typeof(EquipmentElement), dSelType, dLockType, typeof(bool), typeof(int) });
                if (ctor == null) { Log.Info("SmeltTab: brak konstruktora SmeltingItemVM - lista bez pancerzy."); return; }

                var roster = MobileParty.MainParty.ItemRoster;
                int added = 0;
                for (int i = 0; i < roster.Count; i++)
                {
                    var el = roster.GetElementCopyAtIndex(i);
                    var it = el.EquipmentElement.Item;
                    if (it == null || el.Amount <= 0 || it.IsCraftedWeapon) continue;
                    if (!OurSmeltable(it)) continue;
                    bool locked = false;
                    try { if (mIsLocked != null) locked = (bool)mIsLocked.Invoke(__instance, new object[] { el.EquipmentElement }); }
                    catch { }
                    list.Add(ctor.Invoke(new object[] { el.EquipmentElement, dSel, dLock, locked, el.Amount }));
                    added++;
                }
                if (added > 0) Log.Info("SmeltTab: dolozono " + added + " pozycji (pancerze) do listy przetopu.");
            }
            catch (Exception e) { Log.Error("SmeltTab.RefreshList", e); }
        }

        internal static void ApplyAll(Harmony h)
        {
            try
            {
                var s = Settings.Current;
                if (s == null || !s.CraftingEnabled) { Log.Info("SmeltTab: wylaczone."); return; }

                var tVm = QuartermasterLaw.FindType(
                    "TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.Smelting.SmeltingVM");
                var mRefresh = tVm != null ? AccessTools.Method(tVm, "RefreshList") : null;
                if (mRefresh != null)
                    h.Patch(mRefresh, postfix: new HarmonyMethod(typeof(SmeltTab), "RefreshListPostfix"));

                var mDo = AccessTools.Method(typeof(CraftingCampaignBehavior), "DoSmelting");
                if (mDo != null)
                    h.Patch(mDo, prefix: new HarmonyMethod(typeof(SmeltTab), "DoSmeltingPrefix"),
                                 postfix: new HarmonyMethod(typeof(SmeltTab), "DoSmeltingPostfix"));
                // r4-przetop: okno zapisu skrzynki resztek przy przetopie broni (oryginal gry) - prefiks ostatni, postfiks pierwszy; klucz czytany w srodku
                if (mDo != null)
                    try
                    {
                        h.Patch(mDo, prefix: new HarmonyMethod(typeof(SmeltScraps), "SmeltPrefix") { priority = Priority.Last },
                                     postfix: new HarmonyMethod(typeof(SmeltScraps), "SmeltPostfix") { priority = Priority.First });
                    }
                    catch (Exception e) { Log.Error("SmeltTab.ApplyAll(resztki)", e); }

                // wyjscie przetopu: kazdy model dziedziczacy po SmithingModel (RBM/BK moga podmieniac)
                int outs = 0;
                var post = new HarmonyMethod(typeof(SmeltTab), "OutputPostfix");
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type[] types;
                    try { types = asm.GetTypes(); }
                    catch (ReflectionTypeLoadException rtle) { types = rtle.Types; }
                    catch { continue; }
                    foreach (var t in types)
                    {
                        if (t == null || t.IsAbstract) continue;
                        if (!typeof(TaleWorlds.CampaignSystem.ComponentInterfaces.SmithingModel).IsAssignableFrom(t)) continue;
                        var m = t.GetMethod("GetSmeltingOutputForItem", BindingFlags.Public | BindingFlags.NonPublic |
                                                                        BindingFlags.Instance | BindingFlags.DeclaredOnly);
                        if (m == null || m.IsAbstract) continue;
                        try { h.Patch(m, postfix: post); outs++; PatchedTypes.Add(t); } catch { }
                    }
                }
                Log.Info("SmeltTab: zakladka Smelt przyjmuje pancerze i luki (lista=" + (mRefresh != null)
                         + ", przetop=" + (mDo != null) + ", wyjscie w " + outs + " modelach).");
            }
            catch (Exception e) { Log.Error("SmeltTab.ApplyAll", e); }
        }
    }
}
