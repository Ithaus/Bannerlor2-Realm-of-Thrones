using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 609-lup (RaidAiContinueSteps, DistrictRaid): zagrozenie rabunku na koncu kroku AI - ta sama miara sily co 334e (StrOf: armia = wodz + doczepieni). Wrog
    /// (wojna z frakcja napastnika) w zasiegu wzroku wodza rabunku od wsi albo w drodze do tej wsi (TargetSettlement - odsiecz) liczony razem; zagrozenie, gdy
    /// razem >= sila napastnika / 1.15. Lista druzyn z migawki 334e (jednostki w polu doby), polozenie i sila na zywo; migawka pusta (klucze 334e off) - druzyny lordow
    /// gry. Tylko watek glowny (prefiks kroku rabunku). Nie rzuca.
    /// </summary>
    internal static partial class LocalFront334e
    {
        internal const double RaidThreatMargin609 = 1.15;
        internal const double RaidReliefHours609 = 8.0;                       // odsiecz w drodze: do 8 godzin marszu od wsi (jedna noc postoju 578 rabunku)

        internal static bool RaidThreat609(Settlement st, MobileParty raider, double sideStr, out double foe, out double mine, out bool relief)
        {
            foe = 0.0; mine = 0.0; relief = false;
            if (st == null || raider == null || raider.Party == null) return false;
            try
            {
                var rf = raider.MapFaction;
                if (rf == null) return false;
                int men;
                mine = StrOf(raider, out men);
                if (sideStr > mine) mine = sideStr;                               // recenzja 609 R2-4: cala strona napastnika w zdarzeniu (druzyny spoza armii wodza)
                float r = 0f;
                try { r = raider.SeeingRange; } catch { r = 0f; }
                if (!(r > 1f)) r = 1f;
                float r2 = r * r;
                Vec2 pos = st.GetPosition2D;
                var list = new List<MobileParty>(64);
                lock (_lk) { foreach (var u in _snap.Units) if (u != null && u.Lead != null) list.Add(u.Lead); }
                if (list.Count == 0) { var all = MobileParty.AllLordParties; for (int i = 0; i < all.Count; i++) if (all[i] != null) list.Add(all[i]); }
                var main = MobileParty.MainParty;
                if (main != null && !list.Contains(main)) list.Add(main);
                foreach (var mp in list)
                {
                    if (mp == raider || !mp.IsActive || mp.Party == null || mp.AttachedTo != null) continue;
                    if (mp.Army != null && mp.Army.LeaderParty != mp) continue;
                    var f = mp.MapFaction;
                    if (f == null || f == rf || !FactionManager.IsAtWarAgainstFaction(f, rf)) continue;
                    bool near = mp.GetPosition2D.DistanceSquared(pos) <= r2;
                    // recenzja 609 R2-2: odsiecz tylko blisko (RaidReliefHours609 marszu, nie mniej niz zasieg wzroku) i w zachowaniu odsieczy - idzie do wsi,
                    // broni jej albo goni napastnika; cel z drugiego konca mapy (rekruci, stary cel) to nie odsiecz (gracz w okienku E7/R2 tez jej nie widzi)
                    bool going = false;
                    if (!near && mp.TargetSettlement == st)
                    {
                        var bh = mp.DefaultBehavior;
                        if (bh == AiBehavior.GoToSettlement || bh == AiBehavior.DefendSettlement)
                        {
                            double reach = Math.Max((double)r, (double)Spd(mp) * RaidReliefHours609);
                            going = mp.GetPosition2D.DistanceSquared(pos) <= reach * reach;
                        }
                    }
                    else if (!near && mp.DefaultBehavior == AiBehavior.EngageParty && mp.TargetParty == raider)
                    {
                        double reach = Math.Max((double)r, (double)Spd(mp) * RaidReliefHours609);
                        going = mp.GetPosition2D.DistanceSquared(pos) <= reach * reach;
                    }
                    if (!near && !going) continue;
                    int m2;
                    double str = StrOf(mp, out m2);
                    if (!(str > 0.0)) continue;
                    foe += str;
                    if (going) relief = true;
                }
                return foe > 0.0 && foe >= mine / RaidThreatMargin609;
            }
            catch (Exception e) { Stumble("RaidThreat609", e); return false; }
        }
    }
}
