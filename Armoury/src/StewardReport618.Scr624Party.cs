using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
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
        // 299r3 (R2-69 "druzyna-przewinieta = druzyna"): lista druzyny testu ma 5 wierszy - krotsza niz ekran, przewiniecie nic nie zmienia.
        // Na czas zdjec ekranu druzyny do druzyny dokladane jest po 1 czlowieku z kilkunastu rodzajow oddzialow kultury bohatera (lista dluzsza niz
        // ekran), po zamknieciu ekranu (Cancel - ekran nic nie zapisuje) dokladnie te sztuki sa zdejmowane (PartyExtraBack624; takze koniec gry).
        // Czas kampanii stoi (ekran), wiec ani zold, ani dezercja ich nie widza. Po zdjeciu -przewinieta porownanie z -druzyna (probki obrazu):
        // prawie ten sam obraz = zdjecie usuniete i linia POMINIETE (zle zdjecie nie trafia do serii).
        private static readonly List<KeyValuePair<CharacterObject, int>> _partyExtra624 = new List<KeyValuePair<CharacterObject, int>>();
        private const int PartyExtraKinds624 = 14;

        static partial void ScrOpenParty624(ref string why)
        {
            _partyChecked624 = false;
            PartyExtraAdd624();   // why bez zmiany - otwarcie bazy (PartyScreenHelper.OpenScreenAsNormal)
        }

        private static void PartyExtraAdd624()
        {
            if (_partyExtra624.Count > 0) return;
            try
            {
                var mp = MobileParty.MainParty;
                var h = Hero.MainHero;
                if (mp == null || h == null) return;
                var have = new HashSet<CharacterObject>();
                foreach (var el in mp.MemberRoster.GetTroopRoster()) if (el.Character != null) have.Add(el.Character);
                foreach (var pass in new[] { 0, 1 })
                    foreach (var co in CharacterObject.All)
                    {
                        if (_partyExtra624.Count >= PartyExtraKinds624) break;
                        if (co == null || co.IsHero || have.Contains(co) || co.Occupation != Occupation.Soldier) continue;
                        if (pass == 0 ? co.Culture != h.Culture : co.Culture == h.Culture) continue;
                        if (co.Tier < 1 || co.BattleEquipments == null) continue;
                        mp.MemberRoster.AddToCounts(co, 1);
                        _partyExtra624.Add(new KeyValuePair<CharacterObject, int>(co, 1));
                        have.Add(co);
                    }
                Log.Info(P + "ekran druzyna (624): na czas zdjec dolozone " + _partyExtra624.Count + " rodzajow oddzialow po 1 czlowieku (lista dluzsza niz ekran - zdjecie -przewinieta); zdjete po zamknieciu ekranu.");
            }
            catch (Exception e) { Stumble("PartyExtraAdd624", e); PartyExtraBack624("blad dokladania"); }
        }

        /// <summary>Oddzialy dolozone na zdjecie listy - zdjete (dokladnie tyle, ile dodano; ekran druzyny juz zamkniety).</summary>
        internal static void PartyExtraBack624(string why)
        {
            if (_partyExtra624.Count == 0) return;
            var g = TaleWorlds.Core.Game.Current;
            if (g != null && g.GameStateManager != null && g.GameStateManager.ActiveState is TaleWorlds.CampaignSystem.GameState.PartyState) return;   // ekran jeszcze otwarty - pozniej
            int n = 0;
            try
            {
                var mp = MobileParty.MainParty;
                if (mp != null && Campaign.Current != null)
                    foreach (var kv in _partyExtra624)
                    {
                        int have = mp.MemberRoster.GetTroopCount(kv.Key);
                        int take = Math.Min(have, kv.Value);
                        if (take > 0) { mp.MemberRoster.AddToCounts(kv.Key, -take); n += take; }
                    }
            }
            catch (Exception e) { Stumble("PartyExtraBack624", e); }
            Log.Info(P + "ekran druzyna (624): dolozone na zdjecie oddzialy zdjete (" + n + " z " + _partyExtra624.Count + ", " + why + ").");
            _partyExtra624.Clear();
        }

        static partial void ScrExtraParty624(int step, ref string shot, ref float wait)
        {
            switch (step)
            {
                case 0:
                    if (!ScreenSkin624.PartyScrollEnd624()) Log.Info(P + "ekran druzyna (624): lista druzyny bez paska przewijania (krotka lista) - zdjecie -przewinieta bez przewiniecia.");
                    shot = "przewinieta";
                    wait = 1.2f;
                    _scrReady624 = () => { ScreenSkin624.PartyScrollEnd624(); return true; };   // przewiniecie trzyma sie do zdjecia (lista doladowuje wiersze)
                    return;
                case 1:
                    PartyShotCheck624();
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
                    PartyShotCheck624();
                    return;
            }
        }

        /// <summary>299r3: -przewinieta prawie jak -druzyna (mniej niz 1,5% probek inne) - zdjecie usuniete, linia POMINIETE.</summary>
        private static bool _partyChecked624;

        private static void PartyShotCheck624()
        {
            if (_partyChecked624) return;
            double d = ShotDiff299("ekran624-druzyna", "ekran624-druzyna-przewinieta");
            if (d < 0) { Log.Info(P + "ekran druzyna (624): porownanie -przewinieta z -druzyna jeszcze niedostepne (plik nie zapisany albo inny rozmiar)."); return; }
            _partyChecked624 = true;
            if (d < 0.015)
            {
                ShotDrop299("ekran624-druzyna-przewinieta");
                Log.Info(P + "ekran druzyna (624): zdjecie -przewinieta POMINIETE - obraz jak -druzyna (roznych probek " + (d * 100).ToString("0.0") + "%), plik usuniety.");
            }
            else Log.Info(P + "ekran druzyna (624): -przewinieta rozni sie od -druzyna (" + (d * 100).ToString("0.0") + "% probek) - przewiniecie widac.");
        }

        static partial void ScrCloseParty624(ref bool done)
        {
            PartyShotCheck624();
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
