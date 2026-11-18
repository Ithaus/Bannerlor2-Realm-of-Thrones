using System;
using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace Armoury
{
    /// <summary>
    /// 621d (crash 18.11 00:59 w autotescie at-621d): NullReferenceException w MobilePartyAi.GetNavalPatrolBehavior - galaz IsLordParty i !IsCurrentlyAtSea
    /// czyta _mobileParty.TargetSettlement.PortPosition. Lord z rozkazem PatrolAroundPoint (bez osady) na punkt morski, ktory stoi na ladzie, ma TargetSettlement null
    /// i gra wywraca sie w mysleniu AI. Taki rozkaz moze oddac np. NightRest.ApplyOrder (patrol wokol punktu zatrzymany bramka snu) albo inny mod.
    /// PREFIKS (klucz NavalPatrolGuard621d): dokladnie ten przypadek - zamiast wyjatku cel = obecna pozycja (GoToPoint, jak w grze) i partia trafia na liste;
    /// w nastepnej klatce mapy (poza mysleniem AI) SetMoveModeHold - AI wybiera nowe zadanie. Inne przypadki - kod gry bez zmian.
    /// </summary>
    internal static class NavalPatrolGuard621d
    {
        private static readonly List<MobileParty> _queue = new List<MobileParty>();
        private static readonly object _lk = new object();
        private static AccessTools.FieldRef<MobilePartyAi, MobileParty> _mp;
        internal static int Caught, Fixed;
        private static string _wired = "-";

        internal static void ApplyAll(Harmony h)
        {
            try
            {
                var m = AccessTools.Method(typeof(MobilePartyAi), "GetNavalPatrolBehavior");
                _mp = AccessTools.FieldRefAccess<MobilePartyAi, MobileParty>("_mobileParty");
                if (m == null || _mp == null) { _wired = "BRAK"; return; }
                h.Patch(m, prefix: new HarmonyMethod(typeof(NavalPatrolGuard621d), nameof(Prefix)));
                _wired = "TAK";
            }
            catch (Exception e) { _wired = "blad " + e.GetType().Name; Log.Error("NavalPatrolGuard621d.ApplyAll", e); }
            Log.Info("Straz patrolu morskiego (621d): latka GetNavalPatrolBehavior " + _wired + ".");
        }

        public static bool Prefix(MobilePartyAi __instance, ref AiBehavior patrolBehavior, ref CampaignVec2 patrolTargetPoint)
        {
            try
            {
                var s = Settings.Current;
                if (s == null || !s.NavalPatrolGuard621d || _mp == null) return true;
                var mp = _mp(__instance);
                if (mp == null || !mp.IsLordParty || mp.IsCurrentlyAtSea || mp.TargetSettlement != null) return true;
                patrolBehavior = AiBehavior.GoToPoint;
                patrolTargetPoint = mp.Position;
                lock (_lk) { Caught++; if (!_queue.Contains(mp)) _queue.Add(mp); }
                return false;
            }
            catch { return true; }
        }

        /// <summary>Co klatke mapy (SubModuleMain) - poza mysleniem AI.</summary>
        internal static void Tick()
        {
            List<MobileParty> list = null;
            lock (_lk) { if (_queue.Count == 0) return; list = new List<MobileParty>(_queue); _queue.Clear(); }
            foreach (var mp in list)
            {
                try
                {
                    if (mp == null || !mp.IsActive || mp.MapEvent != null || mp.IsCurrentlyAtSea || mp.TargetSettlement != null) continue;
                    if (mp.DefaultBehavior != AiBehavior.PatrolAroundPoint) continue;
                    mp.SetMoveModeHold();
                    Fixed++;
                    Log.Info("Straz patrolu morskiego (621d): " + mp.Name + " - patrol wokol punktu morskiego bez osady, stoi na ladzie: rozkaz zdjety (AI wybierze nowy); razem zlapanych " + Caught + ", zdjetych " + Fixed + ".");
                }
                catch (Exception e) { Log.Error("NavalPatrolGuard621d.Tick", e); }
            }
        }
    }
}
