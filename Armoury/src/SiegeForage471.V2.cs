using System;
using System.Collections.Generic;
using System.Text;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 610-furaz (klucz SiegeForageV2; Jeff 16.11 "jak jest oblezenie, to wojsko rabuje okoliczne wsie w celu zdobycia jedzenia"). FURAZERZY OBOZU OBLEZNICZEGO AI.
    /// DOWOD (logi 16.11, The Rills): furaz 471b-3 bral tylko zboze i tylko z jednej wsi okregu twierdzy, 26-52 szt./dobe, karmil 3-5 z 15 druzyn, a zapas obozu spadl
    /// 15.92 -> 9.83 doby w 13 dob; wies nie tracila zlota, towaru, stada ani ludzi. Prog 5 dob byl staly (nie z gry).
    /// ODTAD raz na dobe dla kazdego obozu AI (ta sama regula 471: SiegeWalls.Acts471; wodzem nie gracz - gracz: 611):
    ///  - zapas obozu = suma jedzenia / suma zuzycia druzyn obozu; furaz, gdy zapas &lt; NeededFoodsInDaysThresholdForSiege (model gry, 12 dob - ten sam prog,
    ///    od ktorego gra w ogole pozwala lordowi zaczac oblezenie); potrzeba = braki druzyn do progu (kazda do swojego zuzycia x prog);
    ///  - oddzial (wirtualny, bez partii): ludzi = waga potrzebnego zboza / udzwig czlowieka z modelu udzwigu gry (roznica pojemnosci wodza z 1 czlowiekiem wiecej),
    ///    co najmniej milicja pierwszej wsi + 1 (furazerzy ida w sile); najwyzej tylu, by oboz bez nich dalej spelnial KONTYNUUJ 334e (q_obl bez oddzialu &lt;= 0.8 -
    ///    ostatni sad obozu z pelnym obozem, bez sadu: zaloga / oboz) i najwyzej pol obozu (reszta trzyma szance i machiny); inaczej furazu nie ma (oboz za slaby);
    ///  - cele: wsie wroga w promieniu R = pol doby marszu (model predkosci gry dla wodza x 12 h); najpierw wsie okregu oblezonej osady, potem od najblizszej;
    ///    zlupione / wypalone / pusty spichlerz na koniec; Zelazni ze statkami - takze wsie osiagalne morzem w pol doby zeglugi (AiHelper: droga morska);
    ///    wies, ktora zaplacila okup frakcji (RaidTribute), i wies gracza przy 471b-5 NIE - pominieta;
    ///  - ryzyko: wroga druzyna lorda w zasiegu wzroku wsi silniejsza niz oddzial - wies pominieta; milicja wsi wieksza niz oddzial - odparci: polegli
    ///    0.2 x oddzial x milicja / (oddzial + milicja) z druzyn obozu (ksiega ludzi FDieBattle), bez lupu, oddzial wraca;
    ///  - lup: DistrictRaid.ForageStrike (te same funkcje co rabunek 609): ludzie okregu, zboze do potrzeb i udzwigu, stado, towar, zloto sR do wodza obozu; najwyzej
    ///    3 wsie na dobe; opinia jak 471b-3 (-1 relacji wodza z notablami wsi na dobe, najwyzej 20 na oblezenie);
    ///  - oddzial poza obozem 1 dobe: sad oblezenia 334e liczy oboz bez niego (AwayFrac - pamiec sesji, bez zapisu).
    /// Klucz NIE - 471b-3 jak dotad. Wyjatek per oboz - licznik potkniec (One).
    /// </summary>
    internal static partial class SiegeForage471
    {
        internal static bool V2On { get { var s = Settings.Current; return s != null && s.SiegeForageV2; } }
        /// <summary>610: furaz V2 czynny (klucz 471b-3, klucz V2, spichlerze wsi).</summary>
        internal static bool V2Active { get { return On && V2On && Famine.On; } }
        private const double HalfDayHours = 12.0, MaxAwayFrac = 0.5, RepelLoss = 0.2;
        private const int MaxVillagesDay = 3, MaxSeaChecks = 12, MaxLines = 40;

        // 610: oddzial poza obozem - oblezenie -> (godzina powrotu, ulamek sily obozu). Zapis w watku glownym (Daily), odczyt takze z mysli AI (LocalFront334e) - pod zamkiem
        private static readonly object _awayLk = new object();
        private static readonly Dictionary<SiegeEvent, KeyValuePair<double, double>> _away = new Dictionary<SiegeEvent, KeyValuePair<double, double>>();
        private static int _vCamps, _vForaged, _vWeak, _vNoVill, _vRepelled, _vLost, _vVill, _vLooted, _vLines, _vMen, _vSkipFoe;
        private static long _vGrain, _vHerd, _vGoods, _vGold, _vBurn;
        private static double _vBal, _vHit;

        private static void ZeroV2()
        {
            _vCamps = _vForaged = _vWeak = _vNoVill = _vRepelled = _vLost = _vVill = _vLooted = _vLines = _vMen = _vSkipFoe = 0;
            _vGrain = _vHerd = _vGoods = _vGold = _vBurn = 0; _vBal = _vHit = 0.0;
        }
        private static void ResetV2() { lock (_awayLk) _away.Clear(); ZeroV2(); }

        /// <summary>610: ulamek sily obozu, ktory jest teraz na furazu (0 - nikt). Sad oblezenia 334e (JudgeCore). Nie rzuca, dowolny watek (tylko odczyt).</summary>
        internal static double AwayFrac(SiegeEvent ev)
        {
            try
            {
                if (ev == null || !V2Active) return 0.0;
                double now = CampaignTime.Now.ToHours;
                lock (_awayLk)
                {
                    KeyValuePair<double, double> a;
                    if (!_away.TryGetValue(ev, out a) || now >= a.Key) return 0.0;
                    return a.Value;
                }
            }
            catch { return 0.0; }
        }

        private static void DropAway(List<SiegeEvent> gone)
        {
            lock (_awayLk)
            {
                if (gone != null) foreach (var ev in gone) _away.Remove(ev);
                if (_away.Count == 0) return;
                double now = CampaignTime.Now.ToHours;
                List<SiegeEvent> old = null;
                foreach (var kv in _away) if (kv.Key == null || now >= kv.Value.Key) { if (old == null) old = new List<SiegeEvent>(); old.Add(kv.Key); }
                if (old != null) foreach (var ev in old) _away.Remove(ev);
            }
        }

        /// <summary>610: prog zapasu oblezenia z modelu gry (NeededFoodsInDaysThresholdForSiege, 12); bez modelu - 12.</summary>
        internal static double SiegeThreshold()
        {
            try { var c = Campaign.Current; if (c != null && c.Models != null && c.Models.MobilePartyAIModel != null) { double t = c.Models.MobilePartyAIModel.NeededFoodsInDaysThresholdForSiege; if (t > 0.0) return t; } } catch { }
            return 12.0;
        }

        /// <summary>610: udzwig jednego czlowieka z modelu gry (pojemnosc wodza z 1 pieszym wiecej - bez; perki wodza wliczone). Bez modelu - 20 kg (2 x 10 gry).</summary>
        private static double CarryPerMan(MobileParty lead)
        {
            try
            {
                var m = Campaign.Current.Models.InventoryCapacityModel;
                double a = m.CalculateInventoryCapacity(lead, false, false, 0).ResultNumber, b = m.CalculateInventoryCapacity(lead, false, false, 1).ResultNumber;
                if (b - a > 0.5) return b - a;
            }
            catch (Exception e) { Stumble("CarryPerMan", e); }
            return 20.0;
        }

        /// <summary>610: promien furazu - pol doby marszu wodza obozu (model predkosci gry, mapa w jednostkach na godzine x 12).</summary>
        private static float LandRadius(MobileParty lead)
        {
            float sp = 0f;
            try { sp = Campaign.Current.Models.PartySpeedCalculatingModel.CalculateBaseSpeed(lead).ResultNumber; } catch (Exception e) { Stumble("LandRadius", e); }
            if (!(sp > 0.05f)) { try { sp = Campaign.Current.EstimatedAverageLordPartySpeed; } catch { sp = 3f; } }
            return (float)(sp * HalfDayHours);
        }

        private sealed class Cand { public Village V; public float D; public bool Bound, Spent, Sea; public double Food; }

        /// <summary>610: jeden oboz na dobe. Rzuca - Daily liczy potkniecie (One).</summary>
        private static void OneV2(SiegeEvent ev, ItemObject grain, StringBuilder sb)
        {
            if (SiegeWalls.Acts471(ev) != null) return;
            var st = ev.BesiegedSettlement;
            var camp = ev.BesiegerCamp;
            var lead = camp != null ? camp.LeaderParty : null;
            if (st == null || camp == null || lead == null || lead.IsMainParty) return;   // oboz gracza - 611
            var kf = lead.MapFaction;
            if (kf == null) return;
            // druzyny obozu: jedzenie, zuzycie, zdrowi, sila
            var eaters = new List<MobileParty>();
            var campP = new List<MobileParty>();   // wszystkie druzyny obozu AI (straty odpartego oddzialu)
            var need = new List<double>();
            double food = 0.0, use = 0.0, str = 0.0;
            int healthy = 0;
            var seen = new HashSet<MobileParty>();
            foreach (var pb in camp.GetInvolvedPartiesForEventType())
            {
                var mp = pb != null ? pb.MobileParty : null;
                if (mp == null || !seen.Add(mp) || mp.IsMainParty || mp.MapEvent != null || mp.ItemRoster == null || Undead.Party(mp)) continue;
                float ch = mp.FoodChange;
                food += Math.Max(0f, mp.Food);
                str += Math.Max(0f, pb.EstimatedStrength);
                healthy += Math.Max(0, pb.NumberOfHealthyMembers);
                campP.Add(mp);
                if (ch < 0f) { use += -ch; eaters.Add(mp); need.Add(-ch); }
            }
            if (!(use > 0.0) || eaters.Count == 0) return;
            double thr = SiegeThreshold();
            double d0 = food / use;
            if (d0 >= thr) return;
            _vCamps++;
            // braki druzyn do progu; najglodniejsze (najmniej dob) najpierw
            var idx = new List<int>();
            for (int i = 0; i < eaters.Count; i++) idx.Add(i);
            idx.Sort((a, b) => (Math.Max(0f, eaters[a].Food) / need[a]).CompareTo(Math.Max(0f, eaters[b].Food) / need[b]));
            var es = new List<MobileParty>(); var quota = new List<int>();
            int want = 0;
            foreach (int i in idx)
            {
                int q = (int)Math.Ceiling(thr * need[i] - Math.Max(0f, eaters[i].Food));
                if (q <= 0) continue;
                es.Add(eaters[i]); quota.Add(q); want += q;
            }
            if (want <= 0) return;
            var qa = quota.ToArray();
            double gw = Math.Max(0.1, (double)grain.Weight);
            double carryMan = CarryPerMan(lead);
            int menNeed = (int)Math.Ceiling(want * gw / carryMan);
            // gorna granica oddzialu: oboz bez niego dalej KONTYNUUJ (q_obl <= 0.8) i najwyzej pol obozu
            double q0;
            if (!LocalFront334e.LastQFull(ev, kf, out q0))
            {
                double gar = 0.0;
                foreach (var pb in st.GetInvolvedPartiesForEventType(TaleWorlds.CampaignSystem.MapEvents.MapEvent.BattleTypes.Siege)) if (pb != null) gar += Math.Max(0f, pb.EstimatedStrength);
                q0 = str > 0.0 ? gar / str : 99.0;
            }
            double fracMax = Math.Min(MaxAwayFrac, 1.0 - q0 / LocalFront334e.OpenQ);
            int menMax = fracMax > 0.0 ? (int)Math.Floor(healthy * fracMax) : 0;
            string tag = st.StringId + " (" + st.Name + ")";
            if (menMax < 1)
            {
                _vWeak++;
                Line(tag, d0, d0, thr, 0, null, 0, 0, null, "oboz za slaby na furaz (q_obl " + F(q0, "0.00") + ", bez oddzialu > " + F(LocalFront334e.OpenQ, "0.0") + ")");
                return;
            }
            // cele: wsie wroga w promieniu pol doby marszu (+ morzem u Zelaznych ze statkami)
            var pos = st.GetPosition2D;
            float rL = LandRadius(lead), rS = 0f;
            bool iron = ReaverLaw.RaidGroup(lead.Party) >= 0 && lead.Ships != null && lead.Ships.Count > 0;
            if (iron) { try { rS = (float)(Campaign.Current.EstimatedAverageLordPartyNavalSpeed * HalfDayHours); } catch { rS = 0f; } }
            float rMax = Math.Max(rL, rS);
            var s = Settings.Current;
            bool playerOk = s != null && s.SiegeTimeRulesPlayerHoldings;
            var cand = new List<Cand>();
            int seaChecks = 0;
            foreach (var v in Village.All)
            {
                var vs = v != null ? v.Settlement : null;
                if (vs == null) continue;
                bool bound = v.Bound == st;
                float dd = pos.Distance(vs.GetPosition2D);
                if (!bound && dd > rMax) continue;
                var vf = vs.MapFaction;
                if (vf == null || !FactionManager.IsAtWarAgainstFaction(vf, kf)) continue;   // tylko wsie wroga
                if ((vs.Party != null && vs.Party.MapEvent != null) || v.VillageState == Village.VillageStates.BeingRaided) continue;
                if (vs.OwnerClan == Clan.PlayerClan && !playerOk) continue;
                if (RaidTribute.SparedNow(vs, kf)) continue;
                bool sea = false;
                if (!bound && dd > rL)
                {
                    if (!iron || dd > rS || seaChecks >= MaxSeaChecks) continue;
                    seaChecks++;
                    MobileParty.NavigationType nav; float dist; bool fp;
                    AiHelper.GetBestNavigationTypeAndAdjustedDistanceOfSettlementForMobileParty(lead, vs, false, out nav, out dist, out fp);
                    if (nav != MobileParty.NavigationType.Naval && nav != MobileParty.NavigationType.All) continue;
                    sea = true;
                }
                double fd;
                if (!Famine.FoodOf(v, out fd)) fd = 0.0;
                cand.Add(new Cand { V = v, D = dd, Bound = bound, Spent = DistrictRaid.ForageSpent(v) || fd < RationsPerGrain, Sea = sea, Food = fd });
            }
            if (cand.Count == 0)
            {
                _vNoVill++;
                Line(tag, d0, d0, thr, 0, null, 0, 0, null, "brak wsi wroga w promieniu " + F(rL, "0.0") + (iron ? "/" + F(rS, "0.0") + " morzem" : ""));
                return;
            }
            cand.Sort((a, b) =>
            {
                if (a.Spent != b.Spent) return a.Spent ? 1 : -1;
                if (a.Bound != b.Bound) return a.Bound ? -1 : 1;
                return a.D.CompareTo(b.D);
            });
            // wrogie druzyny lordow w poblizu (zasieg wzroku wodza wokol wsi) - raz na oboz
            float see = 0f;
            try { see = lead.SeeingRange; } catch { see = 0f; }
            if (!(see > 0f)) see = rL * 0.5f;
            var foes = new List<KeyValuePair<Vec2, float>>();
            foreach (var mp in MobileParty.AllLordParties)
            {
                if (mp == null || !mp.IsActive || mp.MapFaction == null || mp.BesiegerCamp == camp || mp.CurrentSettlement == st) continue;
                if (mp.Army != null && mp.Army.LeaderParty != mp && mp.AttachedTo != null) continue;   // doczepieni - w sile wodza armii
                if (!FactionManager.IsAtWarAgainstFaction(mp.MapFaction, kf)) continue;
                var p = mp.GetPosition2D;
                if (pos.Distance(p) > rMax + see) continue;
                float fs = 0f;
                try { fs = mp.Army != null && mp.Army.LeaderParty == mp ? mp.Army.EstimatedStrength : mp.Party.EstimatedStrength; } catch { fs = 0f; }
                if (fs > 0f) foes.Add(new KeyValuePair<Vec2, float>(p, fs));
            }
            // sila oddzialu: pierwsza wies wyznacza minimum (milicja + 1), potrzeba zboza - reszte
            int men = Math.Min(menMax, Math.Max(1, Math.Max(menNeed, (int)Math.Ceiling(cand[0].V.Settlement.Militia) + 1)));
            double perMan = healthy > 0 ? str / healthy : 0.0;
            double unitStr = perMan * men;
            double carry = men * carryMan;
            Rec rec;
            if (!_recs.TryGetValue(ev, out rec)) { rec = new Rec(); _recs[ev] = rec; }
            var o = new DistrictRaid.ForageOut();
            var names = new List<string>();
            int repelled = 0, lost = 0, skipped = 0, tried = 0;
            foreach (var c in cand)
            {
                if (tried >= MaxVillagesDay || carry < gw) break;
                bool anyNeed = false; for (int i = 0; i < qa.Length; i++) if (qa[i] > 0) { anyNeed = true; break; }
                if (!anyNeed) break;
                var v = c.V; var vs = v.Settlement;
                double near = 0.0;
                var vp = vs.GetPosition2D;
                foreach (var fe in foes) if (vp.Distance(fe.Key) <= see) near += fe.Value;
                if (near > unitStr) { skipped++; _vSkipFoe++; continue; }   // silniejszy wrog przy wsi - furazerzy jej nie ruszaja
                tried++;
                double mil = Math.Max(0f, vs.Militia);
                if (mil > men)
                {
                    // odparci: polegli w proporcji do przewagi milicji, bez lupu, oddzial wraca
                    repelled++;
                    int k = (int)Math.Round(RepelLoss * men * mil / (men + mil));
                    lost += Kill(campP, k);
                    names.Add(vs.StringId + " odparci");
                    break;
                }
                double h = DistrictRaid.ForageStrike(v, men, lead, es, qa, ref carry, o);
                names.Add(vs.StringId + (c.Bound ? "*" : "") + (c.Sea ? " morzem" : ""));
                rec.Vill.Add(vs.StringId);
                Opinion(rec, lead.LeaderHero, v);
                if (vs.OwnerClan != null && vs.OwnerClan == Clan.PlayerClan && _told.Add(st.StringId + "|" + vs.StringId + "|" + ev.SiegeStartTime.ToHours.ToString("0.0", Inv)))   // 471b-5 (D5)
                    try { Log.Player("The besiegers of " + st.Name + " are foraging your village " + vs.Name + ".", true); } catch { }
            }
            // oddzial poza obozem przez dobe (takze odparty) - sad 334e liczy oboz bez niego
            if (tried > 0)
            {
                double frac = healthy > 0 ? Math.Min(1.0, men / (double)healthy) : 0.0;
                lock (_awayLk) _away[ev] = new KeyValuePair<double, double>(CampaignTime.Now.ToHours + 24.0, frac);
            }
            double d1 = (food + o.Grain) / use;
            rec.Pieces += o.Grain;
            if (o.Grain > 0 || o.Gold > 0 || o.Goods > 0 || o.Herd > 0) { rec.Days++; _dSieges++; _vForaged++; }
            rec.Men += tried > 0 ? men : 0; rec.Rep += repelled; rec.Lost += lost; rec.Herd += o.Herd; rec.Goods += o.Goods; rec.Gold += o.Gold;
            _vRepelled += repelled; _vLost += lost; _vVill += o.Strikes; _vLooted += o.Looted; _vMen += tried > 0 ? men : 0;
            _vGrain += o.Grain; _vHerd += o.Herd; _vGoods += o.Goods; _vGold += o.Gold; _vBurn += o.Burn; _vBal += o.Bal; _vHit += o.Hit;
            _dPieces += o.Grain;
            string extra = (skipped > 0 ? "silniejszy wrog przy " + skipped + " wsiach - pominiete" : null);
            if (tried == 0 && extra == null) extra = "bez celu";
            Line(tag, d0, d1, thr, tried > 0 ? men : 0, names, repelled, lost, o, extra);
            if (sb.Length < 2500)
                sb.Append(sb.Length > 0 ? "; " : "").Append(st.StringId).Append(' ').Append(F(d0, "0.0")).Append("->").Append(F(d1, "0.0")).Append(" d, oddzial ").Append(tried > 0 ? men : 0).Append(", zboze ").Append(o.Grain);
        }

        /// <summary>610: linia jednego obozu (najwyzej MaxLines na dobe).</summary>
        private static void Line(string tag, double d0, double d1, double thr, int men, List<string> vills, int rep, int lost, DistrictRaid.ForageOut o, string note)
        {
            if (!LogOn || _vLines >= MaxLines) return;
            _vLines++;
            var b = new StringBuilder(400);
            b.Append("Furaz obozu (610): oblezenie ").Append(tag).Append(" | zapas obozu ").Append(F(d0, "0.00")).Append(" -> ").Append(F(d1, "0.00")).Append(" dob (prog ").Append(F(thr, "0")).Append(')');
            b.Append(" | oddzial ").Append(men).Append(" ludzi, wsie [").Append(vills == null ? "" : string.Join(", ", vills)).Append("], odparci ").Append(rep).Append(", straty ").Append(lost);
            if (o != null)
                b.Append(" | zboze ").Append(o.Grain).Append(" szt., stado ").Append(o.Herd).Append(", towar ").Append(o.Goods).Append(" szt. (spalone ").Append(o.Burn).Append("), zloto ").Append(o.Gold)
                 .Append(" | ludzie okregu trafieni ").Append(F(o.Hit, "0.0")).Append(" (zabici ").Append(F(o.Dead, "0.0")).Append("), spichlerz spalony ").Append(F(o.FoodBurn, "0")).Append(" racji, sR sr. ")
                 .Append(o.Strikes > 0 ? F(o.SRSum / o.Strikes, "0.000") : "-").Append(o.Looted > 0 ? ", wypalone " + o.Looted : "")
                 .Append(" | bilans przybylo-ubylo ").Append(F(o.Bal, "0.0"));
            if (note != null) b.Append(" | ").Append(note);
            Log.Info(b.Append('.').ToString());
        }

        /// <summary>610: polegli odpartego oddzialu - zdrowi szeregowi druzyn obozu po kolei (wedlug liczebnosci), ksiega ludzi FDieBattle. Zwraca zabitych.</summary>
        private static int Kill(List<MobileParty> parties, int n)
        {
            if (parties == null || parties.Count == 0 || n <= 0) return 0;
            int all = 0;
            foreach (var mp in parties) if (mp != null && mp.MemberRoster != null) all += Math.Max(0, mp.MemberRoster.TotalRegulars - mp.MemberRoster.TotalWoundedRegulars);
            if (all <= 0) return 0;
            int left = n, dead = 0;
            foreach (var mp in parties)
            {
                if (left <= 0) break;
                try
                {
                    var r = mp != null ? mp.MemberRoster : null;
                    if (r == null) continue;
                    int share = (int)Math.Ceiling(n * Math.Max(0, r.TotalRegulars - r.TotalWoundedRegulars) / (double)all);
                    int want = Math.Min(left, share), k = 0;
                    for (int i = 0; i < r.Count && k < want; i++)
                    {
                        var e = r.GetElementCopyAtIndex(i);
                        if (e.Character == null || e.Character.IsHero || Undead.Character(e.Character)) continue;
                        int h = e.Number - e.WoundedNumber;
                        int x = Math.Min(h, want - k);
                        if (x <= 0) continue;
                        r.AddToCounts(e.Character, -x);
                        k += x;
                    }
                    if (k > 0) { try { PeopleBook.DieShares(PeopleBook.Take(r, k, PeopleBook.FDieBattle), PeopleBook.FDieBattle); } catch (Exception e) { Stumble("Kill.PeopleBook", e); } }
                    left -= k; dead += k;
                }
                catch (Exception e) { Stumble("Kill", e); }
            }
            return dead;
        }

        /// <summary>610: linia doby furazu V2.</summary>
        private static void DayLineV2()
        {
            if (!LogOn) return;
            Log.Info("Furaz obozu (610 doba): dzien " + (int)CampaignTime.Now.ToDays + " | oboz ponizej progu " + F(SiegeThreshold(), "0") + " dob: " + _vCamps + ", z lupem " + _vForaged + ", za slabych " + _vWeak + ", bez wsi " + _vNoVill
                     + " | oddzialy " + _vMen + " ludzi, uderzenia we wsie " + _vVill + ", odparci " + _vRepelled + " (polegli " + _vLost + "), wsie pominiete (silniejszy wrog) " + _vSkipFoe + ", wypalone " + _vLooted
                     + " | zboze " + _vGrain + " szt., stado " + _vHerd + ", towar " + _vGoods + " szt. (spalone " + _vBurn + "), zloto " + _vGold + ", ludzie trafieni " + F(_vHit, "0.0")
                     + " | bilans przybylo-ubylo " + F(_vBal, "0.0") + " | relacja z notablami -" + _dRel + (_stumbles > 0 ? " | potkniecia " + _stumbles : "") + ".");
        }
    }
}
