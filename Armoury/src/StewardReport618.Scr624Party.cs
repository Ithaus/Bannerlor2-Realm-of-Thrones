using System;
using System.Reflection;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 624 - zdjecia autotestu ekranu druzyny (etapy 210-216 szkieletu StewardReport618.Scr624.cs). Otwarcie i zamkniecie - baza
    /// (PartyScreenHelper.OpenScreenAsNormal / CloseScreen). Dodatkowe zdjecia:
    ///  krok 0 -&gt; raport618-ekran624-druzyna-przewinieta: lista druzyny gracza przewinieta na koniec (naglowek Prisoners i ostatnie wiersze nad paskiem);
    ///  krok 1 -&gt; raport618-ekran624-druzyna-upgrade: popup ulepszen (prefab ROT) przez PartyVM.ExecuteOpenUpgradePopUp, a gdy ulepszenia zablokowane -
    ///            -werbunek (ExecuteOpenRecruitPopUp); gdy oba zablokowane - bez zdjecia;
    ///  krok 2 -&gt; popup zamkniety (ExecuteCancel), koniec dodatkowych zdjec.
    /// VM ekranu z pola GauntletPartyScreen typu PartyVM (bez polegania na nazwie pola). Brak VM - log raz, bez zdjecia popupu.
    /// </summary>
    internal static partial class StewardReport618
    {
        static partial void ScrExtraParty624(int step, ref string shot, ref float wait)
        {
            switch (step)
            {
                case 0:
                    if (!ScreenSkin624.PartyScrollEnd624()) Log.Info(P + "ekran druzyna (624): lista druzyny bez paska przewijania (krotka lista) - zdjecie -przewinieta bez przewiniecia.");
                    shot = "przewinieta";
                    wait = 1.2f;
                    return;
                case 1:
                    try   // recenzja 624-party: wyjatek VM (latki ROT/PartyScreenKit na popupach) nie przerywa serii zdjec - bez zdjecia popupu
                    {
                        var vm = ScrPartyVm624();
                        if (vm == null) { Log.Info(P + "ekran druzyna (624): brak PartyVM na ekranie - bez zdjecia popupu."); return; }
                        if (!vm.IsUpgradePopUpDisabled && vm.UpgradePopUp != null) { vm.ExecuteOpenUpgradePopUp(); shot = "upgrade"; wait = 1.5f; return; }
                        if (!vm.IsRecruitPopUpDisabled && vm.RecruitPopUp != null) { vm.ExecuteOpenRecruitPopUp(); shot = "werbunek"; wait = 1.5f; return; }
                        Log.Info(P + "ekran druzyna (624): ulepszenia i werbunek zablokowane - bez zdjecia popupu.");
                        return;
                    }
                    catch (Exception e) { Log.Error("StewardReport618.ScrExtraParty624 popup", e); shot = null; ScrPartyPopupsClose624(); return; }
                default:
                    ScrPartyPopupsClose624();
                    return;
            }
        }

        static partial void ScrCloseParty624(ref bool done)
        {
            ScrPartyPopupsClose624();   // popup otwarty przy zamykaniu ekranu - najpierw popup; ekran zamyka baza (done = false)
        }

        private static void ScrPartyPopupsClose624()
        {
            try
            {
                var vm = ScrPartyVm624();
                if (vm == null) return;
                if (vm.UpgradePopUp != null && vm.UpgradePopUp.IsOpen) vm.UpgradePopUp.ExecuteCancel();
                if (vm.RecruitPopUp != null && vm.RecruitPopUp.IsOpen) vm.RecruitPopUp.ExecuteCancel();
            }
            catch (Exception e) { Log.Error("StewardReport618.ScrPartyPopupsClose624", e); }
        }

        /// <summary>PartyVM ekranu na wierzchu (pole typu PartyVM w GauntletPartyScreen albo klasie bazowej); null - inny ekran.</summary>
        private static PartyVM ScrPartyVm624()
        {
            var top = ScreenManager.TopScreen;
            if (top == null) return null;
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (Type t = top.GetType(); t != null && t != typeof(ScreenBase); t = t.BaseType)
                foreach (var f in t.GetFields(F))
                    if (typeof(PartyVM).IsAssignableFrom(f.FieldType)) return f.GetValue(top) as PartyVM;
            return null;
        }
    }
}
