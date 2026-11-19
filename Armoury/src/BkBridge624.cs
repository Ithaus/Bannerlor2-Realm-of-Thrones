using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Armoury
{
    /// <summary>
    /// 624m-f (projekt ekrany624/projekt-menu-osad.md rozdz. 2 i 4 F): DROBNE LATKI OKNA BK DEMESNE (BannerKings.Redux, zrzut Jeffa bk-demesne).
    /// 1. ODMOWA ZBROJOWNI OD RAZU (klucz BkArmoryRefuse624): przyciski "Upgrade Armory (Xg)" w zakladkach Overview i Military wolaja
    ///    OverviewVM.ExecuteUpgradeArmory / MilitaryVM.ExecuteUpgradeArmoryMilitary - okno z cena, a dopiero po "Accept" BetterEconomyBridge.TryPlayerBuildOrUpgradeArmory
    ///    -> BEE CanPlayerBuildOrUpgradeArmory zamkniete przez BeeSeal (G3, T_ARMORY) i czerwony napis "Couldn't upgrade armory: Closed: ...".
    ///    Prefiks pyta BEE TownEconomyCampaignBehavior.Instance.CanPlayerBuildOrUpgradeArmory (ten sam warunek, ktory Try sprawdza przed zlotem, wiec przechodzi
    ///    tez przez postfiks BeeSeal) i gdy odmowa - pokazuje ten sam czerwony napis co BK, bez okna z cena (return false). Gdy BEE pozwala (LivingEconomySealed NIE
    ///    albo inna wersja BEE bez postfiksu) - oryginal BK bez zmian (okno z cena). Brak BEE, brak typu, wyjatek -> oryginal BK (licznik potkniec).
    ///    To 2 z 7 prefiksow na Execute* z listy D5 (docs/paczki/170-bee-domkniecie.md) - tylko zbrojownia; wplaty dalej pytaja o kwote (to prawdziwy przelew BeeGifts).
    /// 2. NAPIS "Town Treasury" (klucz HideDeadBee624 - ta sama sprawa: wirtualny skarbiec BEE sprzeczny z kasa miasta): wiersz "Town Treasury: 199,327g (+703/day)"
    ///    w zakladce Overview (OverviewVM.RefreshValues, StatsInfo) to BEE GetTreasuryGold - nie Town.Gold. Postfiks RefreshValues zmienia sam opis wiersza na
    ///    "Living Economy reserve:" i podpowiedz; liczba bez zmian. Przyciski "Contribute to Town Treasury" bez zmian (trafiaja w prawdziwy przelew BeeGifts).
    /// Stan BEE ani BK nie jest zapisywany (CanPlayer* czyta stan; GetOrCreateState dla miasta z BEE juz istnieje); zero kluczy zapisu.
    /// Klucze czytane przy kazdym wywolaniu (MCM na zywo); wylaczone = BK dokladnie jak dawniej.
    /// </summary>
    internal static class BkBridge624
    {
        private const string Tag = "BkBridge624: ";
        private const string BkOverview = "BannerKings.UI.Management.OverviewVM";
        private const string BkMilitary = "BannerKings.UI.Management.MilitaryVM";
        private const string BeeTown = "BetterEconomy.Behaviors.TownEconomyCampaignBehavior";

        private const string OldTreasury = "Town Treasury:";
        private const string NewTreasury = "Living Economy reserve:";
        private const string NewTreasuryHint = "Living Economy's own reckoning for this town - not the gold the town council really holds. The town's real purse is in the town's books (Town affairs).";

        private static FieldInfo _fOverviewSettlement, _fMilitarySettlement;
        private static PropertyInfo _pBeeInstance, _pStatsInfo;
        private static MethodInfo _mBeeCan;
        private static Type _tInfoElement;
        private static PropertyInfo _pDescription, _pHint;
        private static int _stumbles, _refused, _renamed;

        private static bool ArmoryKey { get { return Settle624.BkArmoryRefuse; } }
        private static bool TreasuryKey { get { return Settle624.HideDeadBee; } }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 5) Log.Error("BkBridge624." + where + " (potkniecie " + _stumbles + ")", e);
        }

        /// <summary>Raz na proces (OnBeforeInitialModuleScreenSetAsRoot, po BeeSeal): 2 prefiksy Execute*UpgradeArmory* i postfiks OverviewVM.RefreshValues.
        /// Bez BK - linia BRAK, gra bez zmian. Bez BEE - prefiksy wpiete, ale zawsze przepuszczaja oryginal.</summary>
        internal static void ApplyAll(Harmony h)
        {
            string ov = "BRAK", mil = "BRAK", tr = "BRAK", bee = "BRAK";
            try
            {
                var tOv = QuartermasterLaw.FindType(BkOverview);
                var tMil = QuartermasterLaw.FindType(BkMilitary);
                var tBee = QuartermasterLaw.FindType(BeeTown);
                if (tBee != null)
                {
                    _pBeeInstance = AccessTools.Property(tBee, "Instance");
                    _mBeeCan = AccessTools.Method(tBee, "CanPlayerBuildOrUpgradeArmory", new[] { typeof(Settlement), typeof(Hero), typeof(string).MakeByRefType() });
                    if (_pBeeInstance != null && _mBeeCan != null) bee = "TAK";
                }
                if (tOv != null)
                {
                    _fOverviewSettlement = AccessTools.Field(tOv, "settlement");
                    var m = AccessTools.Method(tOv, "ExecuteUpgradeArmory", Type.EmptyTypes);
                    if (m != null && _fOverviewSettlement != null && h.Patch(m, prefix: new HarmonyMethod(typeof(BkBridge624), nameof(OverviewArmoryPre))) != null) ov = "TAK";
                    _pStatsInfo = AccessTools.Property(tOv, "StatsInfo");
                    _tInfoElement = QuartermasterLaw.FindType("BannerKings.UI.Items.UI.InformationElement");
                    if (_tInfoElement != null)
                    {
                        _pDescription = AccessTools.Property(_tInfoElement, "Description");
                        _pHint = AccessTools.Property(_tInfoElement, "Hint");
                    }
                    var r = AccessTools.Method(tOv, "RefreshValues", Type.EmptyTypes);
                    if (r != null && _pStatsInfo != null && _pDescription != null && _pHint != null
                        && h.Patch(r, postfix: new HarmonyMethod(typeof(BkBridge624), nameof(OverviewRefreshPost))) != null) tr = "TAK";
                }
                if (tMil != null)
                {
                    _fMilitarySettlement = AccessTools.Field(tMil, "settlement");
                    var m = AccessTools.Method(tMil, "ExecuteUpgradeArmoryMilitary", Type.EmptyTypes);
                    if (m != null && _fMilitarySettlement != null && h.Patch(m, prefix: new HarmonyMethod(typeof(BkBridge624), nameof(MilitaryArmoryPre))) != null) mil = "TAK";
                }
            }
            catch (Exception e) { Stumble("ApplyAll", e); }
            Log.Info(Tag + "okno BK Demesne - odmowa zbrojowni od razu: Overview " + ov + ", Military " + mil + " (warunek BEE CanPlayerBuildOrUpgradeArmory " + bee
                     + "; klucz Banner Kings Armory Refused At Once " + (ArmoryKey ? "TAK" : "NIE") + ") | napis Town Treasury -> Living Economy reserve: " + tr
                     + " (klucz Hide Dead Living Economy Choices " + (TreasuryKey ? "TAK" : "NIE") + ").");
        }

        // ---------------------------------------------------------------- 1. zbrojownia: odmowa od razu

        private static bool OverviewArmoryPre(object __instance) { return ArmoryPre(__instance, _fOverviewSettlement, "Overview"); }

        private static bool MilitaryArmoryPre(object __instance) { return ArmoryPre(__instance, _fMilitarySettlement, "Military"); }

        /// <summary>true = oryginal BK (okno z cena); false = sam czerwony napis odmowy BEE, bez okna.</summary>
        private static bool ArmoryPre(object vm, FieldInfo fSettlement, string tab)
        {
            try
            {
                if (!ArmoryKey || vm == null || fSettlement == null || _mBeeCan == null || _pBeeInstance == null) return true;
                var settlement = fSettlement.GetValue(vm) as Settlement;
                if (settlement == null || !settlement.IsTown) return true;   // oryginal i tak nic nie robi
                var bee = _pBeeInstance.GetValue(null, null);
                if (bee == null) return true;
                var args = new object[] { settlement, Hero.MainHero, null };
                bool can = (bool)_mBeeCan.Invoke(bee, args);
                if (can) return true;
                string reason = args[2] as string;
                // ten sam napis i kolor co BK po zatwierdzeniu okna (OverviewVM.cs:338, MilitaryVM.cs:521)
                InformationManager.DisplayMessage(new InformationMessage("Couldn't upgrade armory: " + (string.IsNullOrEmpty(reason) ? "unknown" : reason), Color.FromUint(4294934656u)));
                _refused++;
                if (_refused <= 3) Log.Info(Tag + "zbrojownia " + settlement.Name + " (" + tab + ") - odmowa od razu, bez okna z cena: " + reason);
                return false;
            }
            catch (Exception e) { Stumble("ArmoryPre(" + tab + ")", e); return true; }
        }

        // ---------------------------------------------------------------- 2. napis wirtualnego skarbca BEE

        private static void OverviewRefreshPost(object __instance)
        {
            try
            {
                if (!TreasuryKey || __instance == null) return;
                var list = _pStatsInfo.GetValue(__instance, null) as IList;
                if (list == null) return;
                for (int i = 0; i < list.Count; i++)
                {
                    var el = list[i];
                    if (el == null || !_tInfoElement.IsInstanceOfType(el)) continue;
                    if (!string.Equals(_pDescription.GetValue(el, null) as string, OldTreasury, StringComparison.Ordinal)) continue;
                    _pDescription.SetValue(el, NewTreasury, null);
                    _pHint.SetValue(el, new HintViewModel(new TextObject("{=!}" + NewTreasuryHint)), null);
                    if (_renamed++ == 0) Log.Info(Tag + "okno BK Overview: wiersz \"" + OldTreasury + "\" (wirtualny skarbiec BEE) opisany jako \"" + NewTreasury + "\" (pierwszy raz w sesji).");
                    break;
                }
            }
            catch (Exception e) { Stumble("OverviewRefreshPost", e); }
        }
    }
}
