using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>
    /// 610-furaz (Jeff 16.11: "pamietaj, ze jak jest oblezenie, to wojsko rabuje okoliczne wsie w celu zdobycia jedzenia"). WSPOLNE WEJSCIE LUPU BEZ ZDARZENIA RABUNKU:
    /// oddzial furazerow (wirtualny, bez partii na mapie) przez dobe przeczesuje okreg wsi. Te same funkcje co krok rabunku 609: StrikePeople (zabici, las, uchodzcy,
    /// spalona czesc spichlerza, wiesci wsi E7/W1 przez VillageBook.OnStrike ze zrodlem = wodz), udzial lupu sR = max(s0, zasieg x S skrytek) jak ReachShare
    /// (pierwsze uderzenie w glowna wies - kiesa i stodola), stado (VillageHerds.OnRaid), zloto sR z kiesy wsi do wodza (SmallGold.PayRaidLoot - jeden platnik),
    /// towar sR z magazynu wedlug udzwigu oddzialu (GoodsCore - ten sam rdzen co LootGoods). Zboze: do potrzeb druzyn obozu (quota) i udzwigu oddzialu ze spichlerza
    /// (Famine.Take, 20 racji za sztuke, ramka ksiegi FRaid jak posilek K4). Okreg wypalony po uderzeniu - stan Looted (punkty osady 0, leczenie gry) i czujnosc jak
    /// po rabunku (ceil(1 + 100 x trafieni/ludzie okregu) dob, najwyzej RaidAlertMaxDays). Obieg: kazda sztuka i moneta ma platnika (spichlerz, magazyn, stado, kiesa
    /// wsi); bilans przybylo - ubylo w ForageOut.Bal (zboze w racjach + zloto + towar w sztukach). Watek glowny (doba). Rzuca - wolajacy w try (potkniecie per oboz).
    /// </summary>
    internal static partial class DistrictRaid
    {
        /// <summary>610-furaz: wynik jednego uderzenia furazerow (sumy dopisywane - jeden obiekt na oboz i dobe).</summary>
        internal sealed class ForageOut
        {
            public double Hit, Dead, Fled, Ref, FoodBurn, SRSum, GrainBal, GoodsBal, GoldBal;
            public long Grain, Herd, HerdVal, Goods, GoodsVal, Burn, Gold;
            public int Strikes, Looted;
            public double Bal { get { return GrainBal + GoodsBal + GoldBal; } }
        }

        /// <summary>
        /// 610-furaz: czesc doby `u` (0..1] furazu `men` ludzi z obozu wodza `lead` w okregu wsi v. eaters/quota - druzyny obozu i sztuki zboza, ktore kazda jeszcze
        /// potrzebuje (zmniejszane o dostane); carryKg - udzwig oddzialu (zmniejszany o zboze i towar); carriers - druzyny obozu, ktore przyjmuja towar (wodz pierwszy).
        /// Recenzja 610 (R2-2): oddzial dzieli dobe miedzy wsie planu (u = 1 / liczba wsi) - spustoszenie i osobodni zbrojnych x u. Zwraca trafionych ludzi okregu.
        /// Rzuca (wolajacy w try).
        /// </summary>
        internal static double ForageStrike(Village v, int men, double u, MobileParty lead, List<MobileParty> eaters, int[] quota, List<MobileParty> carriers, ref double carryKg, ForageOut o)
        {
            var s = Settings.Current;
            if (v == null || v.Settlement == null || men <= 0 || lead == null || s == null || o == null) return 0.0;
            u = Math.Max(0.05, Math.Min(1.0, u));
            var st = v.Settlement;
            o.Strikes++;
            // 1. uderzenie: oddzial przeczesuje okreg przez dobe tempem rabujacego (DevastationPerRaiderDay na czlowieka i dobe) - rdzen StrikePeople (ten sam co krok rabunku)
            double home0, aw0, op0, rc0;
            bool hasP = Devastation.DistrictPeople(v, out home0, out aw0, out op0, out rc0);
            double fb0, fb1;
            bool hasF = Famine.FoodOf(v, out fb0);
            double d, f, r;
            double h = Devastation.StrikePeople(v, men * u * Math.Max(0f, s.DevastationPerRaiderDay), men * u, null, lead, out d, out f, out r);
            o.Hit += h; o.Dead += d; o.Fled += f; o.Ref += r;
            if (hasF && Famine.FoodOf(v, out fb1)) o.FoodBurn += Math.Max(0.0, fb0 - fb1);
            // 2. udzial lupu sR jak 609-lup B (ReachShare): zasieg = trafieni + ludzie w domu w pasmie zasiegu TERAZ / ludzie w domu przed; pierwsze uderzenie w glowna
            // wies (kiesa, stodola) - co najmniej jej czesc; S skrytek (RaidCache.RawAny - Roguery wodza) - reszte chlopi ukryja albo uniosa. Zasieg z trafionych w czesci doby u
            double s0 = hasP && home0 > 0.0 ? Clamp01(h / home0) : 0.0;
            double reach = 1.0;
            if (hasP && home0 > 0.0)
            {
                var p = Plan(v, 0);
                reach = Clamp01((Math.Max(0.0, h) + p.Open) / home0);
                double fl = MainShareOf(v);
                if (fl > reach) reach = fl;
            }
            int rog;
            double keep = Clamp01(RaidCache.RawAny(lead.LeaderHero, out rog));
            double sR = Math.Max(s0, Clamp01(reach * keep));
            o.SRSum += sR;
            int rg = ReaverLaw.RaidGroup(lead.Party);
            // 3. stado: ubytek za udzial sR, zwierzeta pedzi wodz (VillageHerds - znacznik rabunku tej wsi takze przy 0)
            try { long hv; long hn = VillageHerds.OnRaid(v, sR, lead, out hv); o.Herd += hn; o.HerdVal += hv; }
            catch (Exception e) { Stumble("ForageStrike(stado)", e); }
            // 4. zloto: kiesa wsi -> wodz obozu (jeden platnik, bez wodza nic - jak gra)
            var leader = lead.LeaderHero;
            if (leader != null && sR > 0.0)
            {
                try
                {
                    long g0 = leader.Gold, v0 = v.Gold;
                    long paid = SmallGold.PayRaidLoot(v, leader, (long)Math.Round(sR * Math.Max(0, v.Gold)));
                    long g1 = leader.Gold, v1 = v.Gold;
                    o.Gold += paid;
                    o.GoldBal += (g1 - g0) - (v0 - v1);
                    if (rg >= 0) ReaverLaw.NoteVillageGold(rg, leader, v, paid, 0, (g1 - g0) - (v0 - v1));
                }
                catch (Exception e) { Stumble("ForageStrike(zloto)", e); }
            }
            // 5. zboze ze spichlerza do potrzeb druzyn obozu i udzwigu oddzialu (najglodniejsze najpierw - kolejnosc eaters)
            var grain = DefaultItems.Grain;
            if (grain != null && eaters != null && quota != null)
            {
                double gw = Math.Max(0.1, (double)grain.Weight);
                for (int i = 0; i < eaters.Count && i < quota.Length; i++)
                {
                    var mp = eaters[i];
                    if (mp == null || mp.ItemRoster == null || quota[i] <= 0) continue;
                    int n = (int)Math.Min(quota[i], Math.Floor(carryKg / gw));
                    if (n <= 0) break;
                    double fa, fb;
                    bool hf = Famine.FoodOf(v, out fa);
                    int g0 = mp.ItemRoster.GetItemNumber(grain);
                    int got = Famine.Take(v, n, RationsPerGrain);
                    if (got <= 0) break;   // spichlerz pusty
                    var gf = GoodsLedger.Begin(GoodsLedger.FRaid, mp);
                    try { mp.ItemRoster.AddToCounts(grain, got); }
                    finally { GoodsLedger.End(gf); }
                    int g1 = mp.ItemRoster.GetItemNumber(grain);
                    double drop = hf && Famine.FoodOf(v, out fb) ? fa - fb : got * RationsPerGrain;
                    quota[i] -= got; carryKg -= got * gw;
                    o.Grain += got;
                    o.GrainBal += (g1 - g0) * RationsPerGrain - drop;      // przybylo w taborze (racje) - ubylo ze spichlerza
                }
            }
            // 6. towar sR z magazynu wsi wedlug reszty udzwigu oddzialu (konie i zywy inwentarz ida same) - rdzen GoodsCore jak 609. Recenzja 610 (R2-5): towar trafia
            // do taborow druzyn obozu wedlug ich WOLNEGO udzwigu (jak 609: pojemnosc - niesione), razem najwyzej udzwig oddzialu - nikt nie dostaje ponad swoj tabor
            if (sR > 0.0 && carryKg > 0.0)
            {
                try
                {
                    var parties = new List<MobileParty>();
                    var free = new List<double>();
                    double tot = 0.0;
                    if (carriers != null)
                        foreach (var mp in carriers)
                        {
                            if (mp == null || mp.ItemRoster == null || parties.Contains(mp)) continue;
                            double cap = 0.0;
                            try { cap = Math.Max(0.0, mp.InventoryCapacity - mp.TotalWeightCarried); } catch { cap = 0.0; }
                            parties.Add(mp); free.Add(cap); tot += cap;
                        }
                    if (tot > carryKg && tot > 0.0) { double k = carryKg / tot; for (int i = 0; i < free.Count; i++) free[i] *= k; tot = carryKg; }
                    var g = parties.Count > 0 && tot > 0.0 ? GoodsCore(st, parties, free, sR, rg) : null;
                    if (g != null)
                    {
                        double left = 0.0; foreach (var x in free) left += Math.Max(0.0, x);
                        carryKg = Math.Max(0.0, carryKg - Math.Max(0.0, tot - left));
                        o.Goods += g.Take; o.GoodsVal += g.TakeVal; o.Burn += g.Burn;
                        o.GoodsBal += g.Bal;
                    }
                }
                catch (Exception e) { Stumble("ForageStrike(towar)", e); }
            }
            // 7. okreg wypalony (zadnej osady w zasiegu) - stan Looted i czujnosc jak po rabunku
            if (hasP)
            {
                try
                {
                    if (_setHp != null && Plan(v, 0).BurnedOut && v.VillageState == Village.VillageStates.Normal && st.Party != null && st.Party.MapEvent == null)
                    {
                        _setHp(st, 0f);                                     // punkty osady 0 - leczenie gry (VillageHealCampaignBehavior) wraca do Normal przy 1
                        ChangeVillageStateAction.ApplyBySettingToLooted(st, lead);
                        o.Looted++;
                        if (st.StringId != null)
                        {
                            double dd = home0 + aw0 > 0.0 ? h / (home0 + aw0) : 0.0;
                            int days = (int)Math.Ceiling(1.0 + 100.0 * dd);
                            days = Math.Max(1, Math.Min(Math.Max(1, Math.Min(60, s.RaidAlertMaxDays)), days));
                            int end, now = Today() + days;
                            if (!_alert.TryGetValue(st.StringId, out end) || end < now) _alert[st.StringId] = now;
                        }
                    }
                }
                catch (Exception e) { Stumble("ForageStrike(Looted)", e); }
            }
            return h;
        }

        /// <summary>610-furaz: wies do furazu teraz zlupiona/wypalona albo w rabunku (kolejnosc celow - takie na koniec). Tylko odczyt.</summary>
        internal static bool ForageSpent(Village v)
        {
            try
            {
                if (v == null || v.Settlement == null) return true;
                if (v.VillageState != Village.VillageStates.Normal) return true;
                if (On && Devastation.CoversQuiet(v) && Plan(v, 0).BurnedOut) return true;
                return false;
            }
            catch (Exception e) { Stumble("ForageSpent", e); return true; }
        }
    }
}
