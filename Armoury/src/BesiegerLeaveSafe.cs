using System;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 27.11 (CRASH w autotescie R5, 03:18, oblezenie Darry): BesiegerCamp.CheckBesiegerPartiesAndMakeThemLeave idzie po _besiegerParties
    /// od konca i dla kazdej druzyny, ktora juz nie oblega, robi BesiegerCamp = null. Gdy to WODZ ARMII, setter zabiera z obozu takze
    /// przylaczonych (MobileParty: wodz armii zabiera przylaczonych), a gdy oboz sie oprozni - FinalizeSiegeEvent czysci cala liste.
    /// Przylaczeni lezacy na liscie PRZED wodzem (np. po laczeniu armii 604) - lista krotsza niz indeks petli = ArgumentOutOfRangeException
    /// co tick oblezenia (okno bledu, gra stoi). Ta sama logika gry, ale po KOPII listy: druzyna juz zdjeta z obozu jest pomijana.
    /// Wylacznik: przy bledzie odbicia (inna wersja gry) zostaje oryginal gry.
    /// </summary>
    [HarmonyPatch(typeof(BesiegerCamp), "CheckBesiegerPartiesAndMakeThemLeave")]
    internal static class BesiegerLeaveSafe
    {
        private static readonly FieldInfo _fParties = AccessTools.Field(typeof(BesiegerCamp), "_besiegerParties");
        private static int _err, _saved;

        private static bool Prefix(BesiegerCamp __instance)
        {
            if (_fParties == null || __instance == null) return true;
            MobileParty[] copy;
            try
            {
                var list = _fParties.GetValue(__instance) as MBList<MobileParty>;
                if (list == null) return true;
                copy = list.ToArray();
            }
            catch (Exception e) { if (++_err <= 3) Log.Error("BesiegerLeaveSafe (kopia listy)", e); return true; }
            int left = 0;
            for (int i = copy.Length - 1; i >= 0; i--)
            {
                var p = copy[i];
                try
                {
                    if (p == null || !ReferenceEquals(p.BesiegerCamp, __instance)) continue;   // juz zdjeta (wodz zabral przylaczonych / koniec oblezenia)
                    if (!p.IsMainParty && p.AttachedTo == null && p.DefaultBehavior != AiBehavior.BesiegeSettlement
                        && p.DefaultBehavior != AiBehavior.EscortParty && p.DefaultBehavior != AiBehavior.AssaultSettlement)
                    {
                        p.BesiegerCamp = null;
                        left++;
                    }
                }
                catch (Exception e) { if (++_err <= 3) Log.Error("BesiegerLeaveSafe (druzyna)", e); }
            }
            try
            {
                if (left > 0 && copy.Length > 1)
                {
                    var now = _fParties.GetValue(__instance) as MBList<MobileParty>;
                    int rest = now != null ? now.Count : 0;
                    // gra wywrocilaby sie, gdy z listy zniknelo wiecej druzyn niz te zdjete wprost (przylaczeni wodza / koniec oblezenia)
                    if (copy.Length - rest > left && ++_saved <= 20)
                        Log.Info("Oboz oblezenia (bezpieczne odejscie): z obozu odeszlo " + (copy.Length - rest) + " druzyn, w tym " + left
                                 + " wprost - gra bez tej poprawki wyrzucilaby blad indeksu (CheckBesiegerPartiesAndMakeThemLeave).");
                }
            }
            catch { }
            return false;
        }
    }
}
