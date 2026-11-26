using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>
    /// 299r3 (kryt-r2 R2-73) - BOHATER W PELNYM EKWIPUNKU BOJOWYM NA ZDJECIACH. W zapisie testu bohater ma pusty ekwipunek bojowy (przepaska) - na zdjeciach
    /// druzyny, ekwipunku, rodu i postaci nie dalo sie ocenic slotow ani modelu. Przed ekranami 624 (i widokami 299) bohater dostaje na czas zdjec
    /// zestaw bojowy z zapisu testu: najpierw towarzysz z druzyny z najpelniejszym zestawem (bez glowy rodu wroga, bez dzieci), inaczej
    /// najwyzszy oddzial kultury bohatera z pelnym zestawem (glowa, tulow, nogi, rece, bron). Tylko puste sloty bohatera sa wypelniane (co bohater ma -
    /// zostaje). Na koniec zdjec (koniec widokow 299, a bez nich koniec ekranow 624) ekwipunek bojowy wraca do stanu sprzed zdjec (kopia Equipment),
    /// zanim autotest CrashScribe wznowi bieg. Przedmioty nie trafiaja do zbrojowni ani skladu - to te same ItemObject w slotach bohatera.
    /// Tylko pod flaga autotestu zdjec (kopia zapisu autotest-*).
    /// </summary>
    internal static partial class StewardReport618
    {
        private static Equipment _kit299Old;
        private static Hero _kit299Hero;

        private static readonly EquipmentIndex[] Kit299Slots =
        {
            EquipmentIndex.WeaponItemBeginSlot, EquipmentIndex.Weapon1, EquipmentIndex.Weapon2, EquipmentIndex.Weapon3,
            EquipmentIndex.Head, EquipmentIndex.Body, EquipmentIndex.Leg, EquipmentIndex.Gloves, EquipmentIndex.Cape, EquipmentIndex.Horse, EquipmentIndex.HorseHarness
        };

        private static int KitScore299(Equipment e)
        {
            if (e == null) return 0;
            int n = 0;
            foreach (var i in Kit299Slots) if (!e[i].IsEmpty) n += i == EquipmentIndex.Body || i == EquipmentIndex.Head ? 3 : 1;
            return n;
        }

        private static bool KitFull299(Equipment e)
        {
            return e != null && !e[EquipmentIndex.Head].IsEmpty && !e[EquipmentIndex.Body].IsEmpty && !e[EquipmentIndex.Leg].IsEmpty
                   && !e[EquipmentIndex.Gloves].IsEmpty && !e[EquipmentIndex.WeaponItemBeginSlot].IsEmpty;
        }

        /// <summary>Zestaw bojowy bohatera na czas zdjec (raz; drugie wolanie nic nie robi).</summary>
        internal static void Kit299Apply(string why)
        {
            if (_kit299Old != null) return;
            try
            {
                var h = Hero.MainHero;
                if (h == null || h.BattleEquipment == null) return;
                var mine = h.BattleEquipment;
                if (KitFull299(mine)) { Log.Info(P299 + "bohater ma pelny ekwipunek bojowy - bez zmian (" + why + ")."); return; }
                Equipment src = null;
                string from = null;
                int best = 0;
                var mp = TaleWorlds.CampaignSystem.Party.MobileParty.MainParty;
                if (mp != null)
                    foreach (var el in mp.MemberRoster.GetTroopRoster())
                    {
                        var co = el.Character;
                        if (co == null || !co.IsHero || co.HeroObject == null || co.HeroObject == h || co.HeroObject.IsChild) continue;
                        var e = co.HeroObject.BattleEquipment;
                        int sc = KitScore299(e);
                        if (KitFull299(e) && sc > best) { best = sc; src = e; from = "towarzysz " + co.HeroObject.Name; }
                    }
                if (src == null)
                {
                    int tier = -1;
                    foreach (var co in CharacterObject.All)
                    {
                        if (co == null || co.IsHero || co.Culture != h.Culture || co.Occupation != Occupation.Soldier) continue;
                        Equipment e = null;
                        foreach (var x in co.BattleEquipments) { if (KitFull299(x)) { e = x; break; } }
                        if (e == null) continue;
                        if (co.Tier > tier || co.Tier == tier && KitScore299(e) > best) { tier = co.Tier; best = KitScore299(e); src = e; from = "oddzial " + co.Name + " (tier " + co.Tier + ")"; }
                    }
                }
                if (src == null) { Log.Info(P299 + "zestaw bojowy na zdjecia: brak zrodla (towarzysz albo oddzial kultury z pelnym zestawem) - bohater bez zmian."); return; }
                _kit299Old = mine.Clone(false);
                _kit299Hero = h;
                int put = 0;
                foreach (var i in Kit299Slots)
                {
                    if (!mine[i].IsEmpty || src[i].IsEmpty) continue;
                    mine[i] = src[i];
                    put++;
                }
                Log.Info(P299 + "zestaw bojowy na zdjecia (R2-73, " + why + "): bohater dostal " + put + " pustych slotow z " + from + "; po zdjeciach ekwipunek wraca.");
            }
            catch (Exception e) { Stumble("Kit299Apply", e); }
        }

        /// <summary>Ekwipunek bojowy bohatera sprzed zdjec z powrotem (gdy byl zmieniony).</summary>
        internal static void Kit299Back(string why)
        {
            if (_kit299Old == null) return;
            var old = _kit299Old;
            var h = _kit299Hero;
            _kit299Old = null; _kit299Hero = null;
            try
            {
                if (h == null || Campaign.Current == null || h.BattleEquipment == null) { Log.Info(P299 + "zestaw bojowy na zdjecia: brak kampanii przy cofaniu (" + why + ")."); return; }
                h.BattleEquipment.FillFrom(old, false);
                Log.Info(P299 + "zestaw bojowy na zdjecia zdjety - ekwipunek bojowy bohatera jak przed zdjeciami (" + why + ").");
            }
            catch (Exception e) { Stumble("Kit299Back", e); }
        }
    }
}
