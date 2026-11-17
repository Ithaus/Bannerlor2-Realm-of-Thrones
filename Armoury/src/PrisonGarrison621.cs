using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Armoury
{
    /// <summary>
    /// 621 (Jeff 17.11: "czy jency w lochu zamku moga byc werbowani do zalogi ... ustawienie ile, np. max 50, tylko lucznicy albo piechota i lucznicy, w jakich
    /// proporcjach; i czy zdobywaja doswiadczenie w zamku?"; potem: "z jencami w menu zamku ustawiam werbunek tak/nie i jesli tak to jakie warunki, a nie w MCM")
    /// - JENCY DO ZALOGI.
    ///
    /// GRA (dekompilacja 1.4.8): werbunek jencow jest tylko w partiach ruchomych (RecruitPrisonersCampaignBehavior: gracz co godzine, lordowie AI co dobe).
    /// Lochy twierdz (Settlement.Party.PrisonRoster) nigdy nie buduja gotowosci i nigdy nie oddaja ludzi zalodze - ani u gracza, ani u AI.
    ///
    /// REGULA (klucz PrisonGarrisonRecruit621; wylaczony = nic sie nie dzieje, opcja menu znika):
    ///  - USTAWIENIA PER TWIERDZA w menu twierdzy gracza (decyzja Jeffa - nie w MCM): loch zamku / miasta i "Go to the barracks" zamku - opcja
    ///    "Prisoners for the garrison" otwiera okno: Tak/Nie (domyslnie Nie w kazdej twierdzy), najwiecej bylych jencow w sluzbie (10/25/50/75/100, dom. 50),
    ///    najwiecej nowych na dobe (1/3/5/10, dom. 5), rodzaje (tylko lucznicy / piechota i lucznicy / cala piechota / wszyscy, takze konni), udzial lucznikow
    ///    przy "piechota i lucznicy" (25/50/75%, dom. 50%). Zapis w save (klucz "arm_prison_garrison621").
    ///  - AI (klucz PrisonGarrisonAi621, domyslnie wylaczony): twierdze rodow AI werbuja wedlug tych samych regul z ustawieniami domyslnymi (50 / 5 / piechota
    ///    i lucznicy / 50%). Te same bramki, te same koszty, te same dezercje - AI nie dostaje nic ponad gracza.
    ///  - KTO: zdrowi szeregowi jency lochu (bez bohaterow, bez Innych - PeopleBook.IsWight, bez rannych), regula gry IsPrisonerRecruitable: regularny, tier 2..max,
    ///    kultura nie bandycka (gra zabrania werbunku bandytow - Culture.IsBandit). Twierdze Strazy (Nocna Straz) - bez werbunku (Straz bierze ludzi tylko WatchLaw.Levy).
    ///  - GOTOWOSC (model gry, nic nowego): gotowosc = XP stosu w rosterze lochu (to samo miejsce, w ktorym gra trzyma ja w partii). Co dobe 24 "godziny" jak
    ///    HourlyTickMainParty gracza: losowy stos (tylko dopuszczonych rodzajow) z gotowymi < zdrowych dostaje GetConformityChangePerHour modelu gry liczone dla partii
    ///    ZALOGI (bez dowodcy - perki z rol partii zalogi), plus Leadership zarzadcy NA MIEJSCU x 0.05 (ten sam wyraz, ktory model daje dowodcy partii). Potrzebne na
    ///    czlowieka: GetConformityNeededToRecruitPrisoner (tier 2 = 279, tier 3 = 474). Chetnych = min(zdrowi, XP / potrzebne). Wejscie zdejmuje XP jak gra (-potrzebne x n).
    ///  - BRAMKI (doba bez wejsc): oblezenie, bitwa w osadzie, glod (Food 0 - IsStarving), brak zalogi, zaloga pelna (PartySizeLimit), brak miejsca w limicie zoldu zalogi
    ///    (GetAvailableWageBudget / GetCharacterWage - jak gra przy werbunku jencow AI), rod w zaleglosci dlugu (zloto rodu ponizej 0, dlug wobec korony, DebtLadder
    ///    "zaleglosc" / "zajecie" / "wyprzedaz"; sama pozyczka - nie), limit bylych jencow w sluzbie, limit na dobe.
    ///  - PROPORCJE: przy "piechota i lucznicy" kazde wejscie idzie do rodzaju ponizej swojego udzialu wsrod bylych jencow w sluzbie; drugi rodzaj tylko gdy w lochu
    ///    nie ma juz NIKOGO pierwszego rodzaju (inaczej czeka na gotowych). Konni ("wszyscy") tylko przy wolnym koniu w zbrojowni zalogi (Stables.Balance minus
    ///    konie juz rozdane tej doby); bez konia - pominieci.
    ///  - PRZENIESIENIE: loch -> MemberRoster zalogi, ksiega ludzi PeopleBook (Take + Give, przyczyna FPrisRecruit "wcieleni jency"), BEZ zdarzenia OnTroopRecruited
    ///    (recenzja 621: sluchacze DTE dawali komplet z niczego partii glowy rodu). Zold zalogi zwykly (gra i nasze klasy zoldu). XP i awanse: zwykli czlonkowie zalogi - codzienne XP zalogi
    ///    (budynki x ArmsDrill) i awanse gry (PartyUpgraderCampaignBehavior) - nic nowego; linia doby pokazuje XP zalogi i awanse wsrod bylych jencow.
    ///  - LICZNIK bylych jencow (per twierdza, w zapisie): wedlug typu oddzialu; co dobe uzgadniany z zaloga - typ, ktorego ubylo, przechodzi na cele awansu
    ///    (UpgradeTargets, jesli tych przybylo), reszta odchodzi z licznika (polegli, odeszli, przeniesieni).
    ///  - DEZERCJA: przez pierwsze 30 dob po wejsciu kazdy byly jeniec z szansa PrisonGarrisonDesert621 (0.2%/dobe) ucieka - zdjety z zalogi i ta sama droga co
    ///    ucieczki z pracy (PrisonLabor509.EscapeDay): PeopleBook Take (FDesert) + LosersFlee.FreedHome przy PrisonEscapeGoHome. Oblezenie przez krolestwo jego
    ///    kultury - pominiete (za zlozone na v1).
    /// Linia doby: "Jency do zalogi (621): ...". Potkniecia liczone per miejsce, nic sie nie gasi.
    /// </summary>
    internal static class PrisonGarrison621
    {
        internal const string P = "Jency do zalogi (621): ";
        private const int DesertDays = 30, WeekDays = 7;
        private static readonly int[] Caps = { 10, 25, 50, 75, 100 };
        private static readonly int[] PerDays = { 1, 3, 5, 10 };
        private static readonly int[] Arches = { 25, 50, 75 };
        private static readonly string[] KindNames = { "archers only", "infantry and archers", "all foot (infantry, archers, skirmishers)", "everyone, mounted men too" };
        private const int DefCap = 50, DefPerDay = 5, DefKinds = 1, DefArch = 50;
        private const string OptDunTown = "arm621_prisoners_town_dungeon", OptDunCastle = "arm621_prisoners_castle_dungeon";
        internal const string OptCastle = "arm621_prisoners_castle";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private sealed class Rec
        {
            public bool On;                     // tylko twierdza gracza: werbunek wlaczony
            public int Cap = DefCap, PerDay = DefPerDay, Kinds = DefKinds, Arch = DefArch;
            public readonly List<int[]> Joined = new List<int[]>();     // (doba, n) - ostatnie 7 dob
            public readonly List<int[]> Deserted = new List<int[]>();   // (doba, n) - ostatnie 7 dob
            public readonly List<int[]> Cohorts = new List<int[]>();    // (doba wejscia, n) - ostatnie 30 dob (dezercja)
            public readonly Dictionary<string, int> T = new Dictionary<string, int>(StringComparer.Ordinal);   // byli jency w sluzbie wedlug typu
            public int Serving { get { int n = 0; foreach (var v in T.Values) n += v; return n; } }
            public bool Empty { get { return !On && Cap == DefCap && PerDay == DefPerDay && Kinds == DefKinds && Arch == DefArch && Joined.Count == 0 && Deserted.Count == 0 && Cohorts.Count == 0 && T.Count == 0; } }
        }

        private static readonly Dictionary<string, Rec> _recs = new Dictionary<string, Rec>(StringComparer.Ordinal);
        private static readonly HashSet<string> _err = new HashSet<string>(StringComparer.Ordinal);
        private static int _stumbles;
        private static string _hookMenu = "-";
        // linia doby
        private static int _dStAi, _dJoinAi, _dDesAi, _dUpAi, _dStMine;
        private static readonly StringBuilder _mine = new StringBuilder(256);

        internal static bool On { get { var s = Settings.Current; return s != null && s.PrisonGarrisonRecruit621; } }

        internal static void Reset()
        {
            _recs.Clear(); _err.Clear(); _stumbles = 0; _mine.Length = 0;
            _dStAi = _dJoinAi = _dDesAi = _dUpAi = _dStMine = 0;
        }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            try { if (_err.Add(where)) Log.Error("PrisonGarrison621." + where, e); } catch { }
        }

        private static int Today() { return (int)CampaignTime.Now.ToDays; }
        private static bool Mine(Settlement st) { return st != null && st.IsFortification && st.Town != null && Clan.PlayerClan != null && st.OwnerClan == Clan.PlayerClan; }
        private static string Nm(Settlement st) { try { return st != null && st.Name != null ? st.Name.ToString() : "?"; } catch { return "?"; } }
        private static Rec RecOf(string id) { Rec r; if (!_recs.TryGetValue(id, out r)) { r = new Rec(); _recs[id] = r; } return r; }

        // ------------------------------------------------------------ kto i jaki rodzaj

        /// <summary>Regula gry IsPrisonerRecruitable (bez odczytu MobileParty) + nasze wykluczenia: bohater, Inni.</summary>
        private static bool Eligible(CharacterObject ch)
        {
            if (ch == null || ch.IsHero || !ch.IsRegular || PeopleBook.IsWight(ch)) return false;
            if (ch.Culture != null && ch.Culture.IsBandit) return false;
            int max = 6;
            try { max = Campaign.Current.Models.CharacterStatsModel.MaxCharacterTier; } catch { }
            return ch.Tier >= 2 && ch.Tier <= max;
        }

        /// <summary>0 piechota, 1 lucznik, 2 harcownik, 3 konny.</summary>
        private static int ClassOf(CharacterObject ch)
        {
            if (ch.IsMounted) return 3;
            var fc = ch.DefaultFormationClass;
            if (fc == FormationClass.Ranged) return 1;
            if (fc == FormationClass.Skirmisher) return 2;
            return 0;
        }

        private static bool KindAllowed(int kinds, int cls)
        {
            switch (kinds)
            {
                case 0: return cls == 1;
                case 1: return cls == 0 || cls == 1;
                case 2: return cls != 3;
                default: return true;
            }
        }

        private static int Need(CharacterObject ch)
        {
            return Math.Max(1, Campaign.Current.Models.PrisonerRecruitmentCalculationModel.GetConformityNeededToRecruitPrisoner(ch));
        }

        /// <summary>Gotowi (chetni) w stosie i: min(zdrowi, XP stosu / potrzebne).</summary>
        private static int ReadyAt(TroopRoster pr, int i, CharacterObject ch)
        {
            int healthy = pr.GetElementNumber(i) - pr.GetElementWoundedNumber(i);
            if (healthy <= 0) return 0;
            return Math.Min(healthy, pr.GetElementXp(i) / Need(ch));
        }

        /// <summary>Przyrost gotowosci na godzine - model gry dla partii zalogi + Leadership zarzadcy na miejscu (wyraz dowodcy z modelu).</summary>
        private static int RatePerHour(Settlement st, MobileParty gar, CharacterObject ch)
        {
            ExplainedNumber en;
            try { en = Campaign.Current.Models.PrisonerRecruitmentCalculationModel.GetConformityChangePerHour(gar.Party, ch); }
            catch (Exception e) { Stumble("RateModel", e); en = new ExplainedNumber(10f); }   // podstawa modelu gry (DefaultPrisonerRecruitmentCalculationModel)
            try
            {
                var gov = st.Town != null ? st.Town.Governor : null;
                if (gar.Party.LeaderHero == null && gov != null && gov.IsAlive && gov.CurrentSettlement == st)
                    en.Add(gov.GetSkillValue(DefaultSkills.Leadership) * 0.05f);
            }
            catch { }
            return Math.Max(0, en.RoundedResultNumber);
        }

        // ------------------------------------------------------------ bramki

        /// <summary>Powod braku werbunku dzis (null = mozna). Angielski - pokazywany tez w oknie.</summary>
        private static string Blocked(Settlement st, MobileParty gar)
        {
            if (st.IsUnderSiege) return "the castle is besieged";
            if (st.Party != null && st.Party.MapEvent != null) return "there is fighting at the walls";
            if (st.IsStarving) return "the castle is starving";
            if (gar == null) return "there is no garrison";
            if (gar.Party.NumberOfAllMembers >= gar.Party.PartySizeLimit) return "the garrison is full";
            var c = st.OwnerClan;
            if (c != null)
            {
                if (c.Gold < 0 || c.DebtToKingdom > 0) return "your clan is in debt";
                try { if (DebtLadder.On) { var g = DebtLadder.StageOf(c); if (g == "zaleglosc" || g == "zajecie" || g == "wyprzedaz") return "your clan is behind on its debts"; } } catch { }
            }
            return null;
        }

        private static bool Watch(Settlement st) { try { return CrownGifts.IsWatch(st.MapFaction); } catch { return false; } }

        // ------------------------------------------------------------ doba

        /// <summary>ArmouryBehavior, doba - po PrisonLabor509.Daily (robotnicy, wypadki i ucieczki tej doby juz policzone).</summary>
        internal static void Daily()
        {
            _dStAi = _dJoinAi = _dDesAi = _dUpAi = _dStMine = 0; _mine.Length = 0;
            var s = Settings.Current;
            if (s == null || !s.PrisonGarrisonRecruit621 || Campaign.Current == null) return;
            int today = Today();
            foreach (var st in Settlement.All)
            {
                if (st == null || !st.IsFortification || st.Town == null || st.StringId == null) continue;
                try { DayOne(s, st, today); }
                catch (Exception e) { Stumble("Daily(osada)", e); }
            }
            // porzadek: puste wpisy
            try
            {
                var gone = new List<string>();
                foreach (var kv in _recs) if (kv.Value.Empty) gone.Add(kv.Key);
                foreach (var k in gone) _recs.Remove(k);
            }
            catch { }
            try
            {
                if (!s.LogEnabled) return;
                Log.Info(P + "dzien " + today + " | klucze: werbunek TAK, AI " + (s.PrisonGarrisonAi621 ? "TAK" : "NIE") + ", dezercja " + s.PrisonGarrisonDesert621.ToString("0.###", Inv)
                         + "%/dobe przez " + DesertDays + " dob | twierdze gracza z jencami lub wpisem " + _dStMine + (_mine.Length > 0 ? ": " + _mine.ToString() : "")
                         + " | AI: twierdz z werbunkiem " + _dStAi + ", weszlo " + _dJoinAi + ", zdezerterowalo " + _dDesAi + ", awansow bylych jencow " + _dUpAi
                         + " | wpisow " + _recs.Count + ", menu " + _hookMenu + ", potkniecia " + _stumbles + ".");
            }
            catch (Exception e) { Stumble("Daily(linia)", e); }
        }

        private static readonly Dictionary<string, long> _xpMem = new Dictionary<string, long>(StringComparer.Ordinal);
        private static long XpWas(Settlement st) { long v; return _xpMem.TryGetValue(st.StringId, out v) ? v : -1; }
        private static int _flag = -1;
        private static bool TestFlag() { if (_flag < 0) { try { _flag = System.IO.File.Exists(System.IO.Path.Combine(StewardReport618.ShotDir(), "armoury-jency621.flag")) ? 1 : 0; } catch { _flag = 0; } } return _flag == 1; }

        private static long _xpBefore = -1, _xpAfter = -1;
        private static void DayOne(Settings s, Settlement st, int today)
        {
            _xpBefore = _xpAfter = -1; _wRate = -1; _wHours = 0;
            Rec rec;
            _recs.TryGetValue(st.StringId, out rec);
            bool mine = Mine(st);
            // autotest (plik CrashScribermoury-jency621.flag): werbunek wlaczony w twierdzach gracza bez wpisu, warunki domyslne - tylko test
            if (rec == null && mine && TestFlag()) { rec = RecOf(st.StringId); rec.On = true; }
            var gar = st.Town.GarrisonParty;
            int ups = 0, des = 0, gone = 0;
            if (rec != null)
            {
                Reconcile(rec, gar, out ups, out gone);
                Prune(rec, today);
                des = Desert(s, st, rec, gar, today);
            }
            bool watch = Watch(st);
            bool active = !watch && (mine ? rec != null && rec.On : s.PrisonGarrisonAi621 && st.OwnerClan != null && st.OwnerClan != Clan.PlayerClan);
            int cap = DefCap, perDay = DefPerDay, kinds = DefKinds, arch = DefArch;
            if (mine && rec != null) { cap = rec.Cap; perDay = rec.PerDay; kinds = rec.Kinds; arch = rec.Arch; }
            var pr = st.Party != null ? st.Party.PrisonRoster : null;
            int joined = 0;
            string why = null;
            if (active && pr != null && pr.TotalRegulars > 0)
            {
                why = Blocked(st, gar);
                if (why == null)
                {
                    _wRate = -1; _wHours = 0; _xpBefore = XpSum(pr, kinds);
                    Willing(st, gar, pr, kinds, rec != null ? WantClass(rec, kinds, arch) : -1);
                    _xpAfter = XpSum(pr, kinds);
                    if (rec == null) rec = RecOf(st.StringId);
                    joined = Join(st, gar, pr, rec, cap, perDay, kinds, arch, today, out why);
                }
            }
            if (mine)
            {
                int total = pr != null ? pr.TotalManCount : 0;
                if (total <= 0 && rec == null) return;
                _dStMine++;
                if (!s.LogEnabled) return;
                int healthy = 0, willing = 0;
                if (pr != null) Count(pr, rec != null ? rec.Kinds : DefKinds, out healthy, out willing);
                string xp = "-";
                try { xp = Campaign.Current.Models.DailyTroopXpBonusModel.CalculateDailyTroopXpBonus(st.Town).ToString(Inv) + " x" + Campaign.Current.Models.DailyTroopXpBonusModel.CalculateGarrisonXpBonusMultiplier(st.Town).ToString("0.##", Inv); } catch { }
                if (_mine.Length > 0) _mine.Append("; ");
                _mine.Append(Nm(st)).Append(" [").Append(rec != null && rec.On ? "TAK" : "NIE");
                if (rec != null) _mine.Append(" ").Append(rec.Cap).Append("/").Append(rec.PerDay).Append("/k").Append(rec.Kinds).Append("/l").Append(rec.Arch).Append("%");
                _mine.Append("] jencow ").Append(total).Append(" (zdrowych dopuszczonych ").Append(healthy).Append(", chetnych ").Append(willing).Append(")")
                     .Append(", weszlo dzis ").Append(joined).Append(", sluzy ").Append(rec != null ? rec.Serving : 0)
                     .Append(", zdezerterowalo dzis ").Append(des).Append(", odeszlo z licznika ").Append(gone)
                     .Append(", awanse bylych jencow ").Append(ups).Append(", XP zalogi/czl./dobe ").Append(xp);
                if (gar != null) _mine.Append(", zaloga ").Append(gar.Party.NumberOfAllMembers).Append("/").Append(gar.Party.PartySizeLimit);
                _mine.Append(", gotowosc XP lochu wczoraj->przed->po ").Append(XpWas(st)).Append("->").Append(_xpBefore).Append("->").Append(_xpAfter).Append(" (godzin ").Append(_wHours).Append(" x ").Append(_wRate).Append(")");
                try { if (pr != null) _xpMem[st.StringId] = XpSum(pr, rec != null ? rec.Kinds : DefKinds); } catch { }
                if (why != null) _mine.Append(", stop: ").Append(why);
                if (watch) _mine.Append(", Straz - bez werbunku");
            }
            else if (active || rec != null)
            {
                if (active) _dStAi++;
                _dJoinAi += joined; _dDesAi += des; _dUpAi += ups;
            }
        }

        private static void Count(TroopRoster pr, int kinds, out int healthy, out int willing)
        {
            healthy = 0; willing = 0;
            for (int i = 0; i < pr.Count; i++)
            {
                var ch = pr.GetCharacterAtIndex(i);
                if (!Eligible(ch) || !KindAllowed(kinds, ClassOf(ch))) continue;
                healthy += Math.Max(0, pr.GetElementNumber(i) - pr.GetElementWoundedNumber(i));
                willing += ReadyAt(pr, i, ch);
            }
        }

        /// <summary>24 godziny gotowosci jak HourlyTickMainParty: losowy stos dopuszczonego rodzaju z gotowymi ponizej zdrowych dostaje przyrost godziny.</summary>
        private static int _wRate, _wHours;
        private static long XpSum(TroopRoster pr, int kinds) { long t = 0; for (int i = 0; i < pr.Count; i++) { var ch = pr.GetCharacterAtIndex(i); if (Eligible(ch) && KindAllowed(kinds, ClassOf(ch))) t += pr.GetElementXp(i); } return t; }
        /// <summary>Gotowosc doby: tyle godzin modelu gry co HourlyTickMainParty (24 x przyrost), ale - inaczej niz losowy stos co godzine - przekonywanie idzie po kolei:
        /// godzina trafia do stosu najblizszego nastepnego chetnego (najwieksza reszta XP wzgledem potrzeby), przy remisie do najliczniejszego zdrowego. Suma doby taka sama jak w grze;
        /// w lochu z kilkudziesiecioma rodzajami jencow losowe rozproszenie dawalo pierwszego chetnego po wielu tygodniach (test at-621: 99 zdrowych, 0 chetnych po 14 dobach).</summary>
        /// <summary>621c: rodzaj, ktorego kolej wedlug proporcji (jak w Join): 1 lucznik, 0 piechota, -1 dowolny. Przekonywanie idzie najpierw do tego rodzaju,
        /// zeby Join nie czekal bez konca na chetnych lucznikow (test at-621b: "waiting for willing archers" przy chetnym piechurze).</summary>
        private static int WantClass(Rec rec, int kinds, int arch)
        {
            if (kinds != 1) return -1;
            int servArch = 0, servInf = 0;
            foreach (var kv in rec.T)
            {
                var c = CharacterObject.Find(kv.Key);
                if (c == null) continue;
                int cl = ClassOf(c);
                if (cl == 1) servArch += kv.Value; else if (cl == 0) servInf += kv.Value;
            }
            int tot = servArch + servInf + 1;
            return servArch * 100 < arch * tot ? 1 : 0;
        }

        private static void Willing(Settlement st, MobileParty gar, TroopRoster pr, int kinds, int want)
        {
            if (want >= 0)
            {
                bool has = false;
                for (int i = 0; i < pr.Count && !has; i++)
                {
                    var ch = pr.GetCharacterAtIndex(i);
                    if (Eligible(ch) && ClassOf(ch) == want && pr.GetElementNumber(i) - pr.GetElementWoundedNumber(i) > ReadyAt(pr, i, ch)) has = true;
                }
                if (!has) want = -1;
            }
            for (int h = 0; h < CampaignTime.HoursInDay; h++)
            {
                int best = -1; float bestProg = -1f; int bestHealthy = -1;
                for (int i = 0; i < pr.Count; i++)
                {
                    var ch = pr.GetCharacterAtIndex(i);
                    if (!Eligible(ch) || !KindAllowed(kinds, ClassOf(ch))) continue;
                    if (want >= 0 && ClassOf(ch) != want) continue;
                    int healthy = pr.GetElementNumber(i) - pr.GetElementWoundedNumber(i);
                    if (healthy <= 0) continue;
                    int ready = ReadyAt(pr, i, ch);
                    if (ready >= healthy) continue;
                    int need = Need(ch);
                    float prog = (pr.GetElementXp(i) - (float)ready * need) / need;
                    if (prog > bestProg + 1e-6f || (Math.Abs(prog - bestProg) <= 1e-6f && healthy > bestHealthy)) { best = i; bestProg = prog; bestHealthy = healthy; }
                }
                if (best < 0) return;
                int xp = RatePerHour(st, gar, pr.GetCharacterAtIndex(best));
                _wRate = xp; _wHours++;
                if (xp > 0) pr.AddXpToTroopAtIndex(best, xp);
            }
        }

        private sealed class Cand { public CharacterObject Ch; public int Cls, Ready, Need, Wage; }

        private static int Join(Settlement st, MobileParty gar, TroopRoster pr, Rec rec, int cap, int perDay, int kinds, int arch, int today, out string why)
        {
            why = null;
            int room = gar.Party.PartySizeLimit - gar.Party.NumberOfAllMembers;
            int left = Math.Min(perDay, Math.Min(room, cap - rec.Serving));
            if (left <= 0) { why = rec.Serving >= cap ? "the limit of former prisoners is reached" : "the garrison is full"; return 0; }
            bool limitedWage = gar.HasLimitedWage();
            int budget = limitedWage ? gar.GetAvailableWageBudget() : int.MaxValue;
            int horses = 0;
            if (kinds == 3)
            {
                try { var b = Stables.Balance(gar, GarrisonArmory.PatrolRiders(st)); horses = b != null ? b.FreeAll : 0; } catch (Exception e) { Stumble("Horses", e); horses = 0; }
            }
            var cands = new List<Cand>();
            var present = new bool[4];
            for (int i = 0; i < pr.Count; i++)
            {
                var ch = pr.GetCharacterAtIndex(i);
                if (!Eligible(ch)) continue;
                int cls = ClassOf(ch);
                if (!KindAllowed(kinds, cls)) continue;
                if (pr.GetElementNumber(i) - pr.GetElementWoundedNumber(i) > 0) present[cls] = true;   // recenzja 621: tylko zdrowi - ranni nie nabieraja gotowosci, czekanie na nich blokowaloby drugi rodzaj
                int r = ReadyAt(pr, i, ch);
                if (r <= 0) continue;
                int wage = 1;
                try { wage = Math.Max(1, Campaign.Current.Models.PartyWageModel.GetCharacterWage(ch)); } catch { }
                cands.Add(new Cand { Ch = ch, Cls = cls, Ready = r, Need = Need(ch), Wage = wage });
            }
            if (cands.Count == 0) { why = "no prisoner is willing yet"; return 0; }
            // byli jency wedlug rodzaju (proporcje)
            int servArch = 0, servInf = 0;
            foreach (var kv in rec.T)
            {
                var c = CharacterObject.Find(kv.Key);
                if (c == null) continue;
                int cl = ClassOf(c);
                if (cl == 1) servArch += kv.Value; else if (cl == 0) servInf += kv.Value;
            }
            var take = new Dictionary<CharacterObject, int>();
            int joined = 0;
            string stop = null;
            while (left > 0)
            {
                int want = -1;   // -1 dowolny
                if (kinds == 1)
                {
                    int tot = servArch + servInf + 1;
                    bool archTurn = servArch * 100 < arch * tot;
                    want = archTurn ? 1 : 0;
                    int other = 1 - want;
                    if (!Any(cands, want)) want = other;   // 621c: brak chetnych tego rodzaju dzis - bierzemy drugi (proporcja to cel, nie blokada)
                }
                Cand pick = null;
                foreach (var c in cands)
                {
                    if (c.Ready <= 0) continue;
                    if (want >= 0 && c.Cls != want) continue;
                    if (c.Cls == 3 && horses <= 0) continue;
                    if (limitedWage && c.Wage > budget) continue;
                    if (pick == null || c.Ready > pick.Ready) pick = c;
                }
                if (pick == null)
                {
                    stop = want >= 0 ? (want == 1 ? "waiting for willing archers" : "waiting for willing infantry") : (limitedWage ? "no willing man fits the wage limit or a spare horse" : "no willing man has a spare horse");
                    break;
                }
                pick.Ready--; left--; joined++;
                if (pick.Cls == 3) horses--;
                if (limitedWage) budget -= pick.Wage;
                if (pick.Cls == 1) servArch++; else if (pick.Cls == 0) servInf++;
                int v; take.TryGetValue(pick.Ch, out v); take[pick.Ch] = v + 1;
            }
            if (joined <= 0) { why = stop; return 0; }
            int moved = 0;
            foreach (var kv in take)
            {
                var ch = kv.Key; int n = kv.Value;
                int need = Need(ch);
                try
                {
                    pr.AddToCounts(ch, -n, false, 0, -need * n);
                    gar.MemberRoster.AddToCounts(ch, n);
                    moved += n;
                    int t; rec.T.TryGetValue(ch.StringId, out t); rec.T[ch.StringId] = t + n;
                    try { if (!PeopleBook.IsWight(ch)) PeopleBook.Give(gar.MemberRoster, PeopleBook.Take(pr, n, PeopleBook.FPrisRecruit), PeopleBook.FPrisRecruit); } catch (Exception e) { Stumble("PeopleBook", e); }
                    // Recenzja 621: BEZ OnTroopRecruited - sluchacze wkladaja komplet do partii WERBUJACEGO (DTE przez AiGear.RecruitKitPrefix): przy glowie rodu gracza
                    // pelny wzorzec z niczego do druzyny gracza, przy lordzie AI "dobytek" do jego partii; jeniec przychodzi z niczym (jak autowerbunek zalogi A5, bez zdarzenia).
                }
                catch (Exception e) { Stumble("Move", e); }
            }
            if (moved <= 0) return 0;
            rec.Joined.Add(new[] { today, moved });
            rec.Cohorts.Add(new[] { today, moved });
            if (Mine(st)) Log.Player((moved == 1 ? "A prisoner" : moved + " prisoners") + " at " + Nm(st) + " swore to serve in the garrison.");
            return moved;
        }

        private static bool Any(List<Cand> cands, int cls) { foreach (var c in cands) if (c.Cls == cls && c.Ready > 0) return true; return false; }

        /// <summary>Licznik bylych jencow wedlug typu wobec zalogi: ubytek typu przechodzi na cele awansu, reszta odchodzi. Kohorty nie wieksze niz licznik.</summary>
        private static void Reconcile(Rec rec, MobileParty gar, out int ups, out int gone)
        {
            ups = 0; gone = 0;
            if (rec.T.Count == 0) { rec.Cohorts.Clear(); return; }
            var roster = gar != null ? gar.MemberRoster : null;
            var ids = new List<KeyValuePair<string, int>>(rec.T);
            ids.Sort((a, b) => TierOf(a.Key).CompareTo(TierOf(b.Key)));
            foreach (var kv in ids)
            {
                int cur; if (!rec.T.TryGetValue(kv.Key, out cur) || cur <= 0) { rec.T.Remove(kv.Key); continue; }
                var ch = CharacterObject.Find(kv.Key);
                int have = ch != null && roster != null ? Num(roster, ch) : 0;
                if (cur <= have) continue;
                int excess = cur - have;
                if (ch != null && roster != null && ch.UpgradeTargets != null)
                {
                    foreach (var tgt in ch.UpgradeTargets)
                    {
                        if (excess <= 0) break;
                        if (tgt == null || tgt.StringId == null) continue;
                        int tt; rec.T.TryGetValue(tgt.StringId, out tt);
                        int spare = Num(roster, tgt) - tt;
                        if (spare <= 0) continue;
                        int mv = Math.Min(spare, excess);
                        rec.T[tgt.StringId] = tt + mv;
                        excess -= mv; ups += mv;
                    }
                }
                gone += excess;
                if (have > 0) rec.T[kv.Key] = have; else rec.T.Remove(kv.Key);   // ubyli tego typu: awansowani przeszli wyzej, reszta odeszla
            }
            int serv = rec.Serving, coh = 0;
            foreach (var c in rec.Cohorts) coh += c[1];
            for (int i = 0; coh > serv && i < rec.Cohorts.Count; i++)
            {
                int cut = Math.Min(rec.Cohorts[i][1], coh - serv);
                rec.Cohorts[i][1] -= cut; coh -= cut;
            }
            rec.Cohorts.RemoveAll(c => c[1] <= 0);
        }

        private static int TierOf(string id) { try { var c = CharacterObject.Find(id); return c != null ? c.Tier : 0; } catch { return 0; } }
        private static int Num(TroopRoster r, CharacterObject ch) { int i = r.FindIndexOfTroop(ch); return i >= 0 ? r.GetElementNumber(i) : 0; }

        private static void Prune(Rec rec, int today)
        {
            rec.Joined.RemoveAll(x => today - x[0] >= WeekDays);
            rec.Deserted.RemoveAll(x => today - x[0] >= WeekDays);
            rec.Cohorts.RemoveAll(x => today - x[0] >= DesertDays || x[1] <= 0);
        }

        /// <summary>Dezercja bylych jencow z mlodych kohort: zdjeci z zalogi, droga ucieczek z pracy (PrisonLabor509.EscapeDay).</summary>
        private static int Desert(Settings s, Settlement st, Rec rec, MobileParty gar, int today)
        {
            if (gar == null || rec.Cohorts.Count == 0 || rec.T.Count == 0) return 0;
            float pct = float.IsNaN(s.PrisonGarrisonDesert621) ? 0f : Math.Max(0f, Math.Min(100f, s.PrisonGarrisonDesert621));
            if (!(pct > 0f)) return 0;
            int des = 0;
            Vec2 pos = st.GetPosition2D;
            Settlement region = null; bool law = false;
            if (s.PrisonEscapeGoHome) { try { region = OutlawLaw.PoolRegionAt(pos); law = OutlawLaw.On && region != null; } catch { } }
            var roster = gar.MemberRoster;
            foreach (var c in rec.Cohorts)
            {
                int k = Math.Min(c[1], MBRandom.RoundRandomized(c[1] * pct / 100f));
                for (int n = 0; n < k; n++)
                {
                    var ch = PickServing(rec, roster);
                    if (ch == null) break;
                    int idx = roster.FindIndexOfTroop(ch);
                    if (idx < 0) break;
                    bool wounded = roster.GetElementNumber(idx) - roster.GetElementWoundedNumber(idx) <= 0;
                    roster.AddToCounts(ch, -1, false, wounded ? -1 : 0);
                    c[1]--; des++;
                    int t; rec.T.TryGetValue(ch.StringId, out t); if (t > 1) rec.T[ch.StringId] = t - 1; else rec.T.Remove(ch.StringId);
                    try
                    {
                        PeopleBook.Shares org = null;
                        try { if (PeopleBook.OriginLive && !PeopleBook.IsWight(ch)) org = PeopleBook.Take(roster, 1, PeopleBook.FDesert); } catch { org = null; }
                        if (s.PrisonEscapeGoHome)
                        {
                            int vt, got, lf;
                            LosersFlee.BeginBattle();
                            LosersFlee.FreedHome(ch, 1, pos, region, law, org, out vt, out got, out lf);
                        }
                    }
                    catch (Exception e) { Stumble("Desert(dom)", e); }
                }
            }
            rec.Cohorts.RemoveAll(x => x[1] <= 0);
            if (des <= 0) return 0;
            rec.Deserted.Add(new[] { today, des });
            if (Mine(st)) Log.Player((des == 1 ? "A former prisoner" : des + " former prisoners") + " deserted the garrison of " + Nm(st) + ".", true);
            return des;
        }

        private static CharacterObject PickServing(Rec rec, TroopRoster roster)
        {
            int all = 0;
            foreach (var kv in rec.T) all += kv.Value;
            if (all <= 0) return null;
            int pick = MBRandom.RandomInt(all);
            foreach (var kv in rec.T)
            {
                if (pick >= kv.Value) { pick -= kv.Value; continue; }
                var ch = CharacterObject.Find(kv.Key);
                if (ch != null && Num(roster, ch) > 0) return ch;
                break;
            }
            foreach (var kv in rec.T) { var ch = CharacterObject.Find(kv.Key); if (ch != null && Num(roster, ch) > 0) return ch; }
            return null;
        }

        // ------------------------------------------------------------ menu i okno

        internal static void AddMenus(CampaignGameStarter starter)
        {
            int added = 0;
            try
            {
                added += AddLine(starter, "castle_dungeon", OptDunCastle, "town_keep_dungeon_back") ? 1 : 0;
                added += AddLine(starter, "town_keep_dungeon", OptDunTown, "town_keep_dungeon_back") ? 1 : 0;
                added += AddLine(starter, "castle", OptCastle, "town_wait") ? 1 : 0;   // CastleMenus przenosi ja do "Go to the barracks"
                _hookMenu = added + "/3";
            }
            catch (Exception e) { _hookMenu = "BRAK (" + e.Message + ")"; Stumble("AddMenus", e); }
            try
            {
                var s = Settings.Current;
                int on = 0; foreach (var r in _recs.Values) if (r.On) on++;
                Log.Info(P + "start sesji | klucze: werbunek " + (s != null && s.PrisonGarrisonRecruit621 ? "TAK" : "NIE") + ", AI " + (s != null && s.PrisonGarrisonAi621 ? "TAK" : "NIE")
                         + ", dezercja " + (s != null ? s.PrisonGarrisonDesert621.ToString("0.###", Inv) : "-") + "%/dobe | menu " + _hookMenu + " | z zapisu: wpisow " + _recs.Count + ", twierdz z werbunkiem gracza " + on + ".");
            }
            catch { }
        }

        private static bool AddLine(CampaignGameStarter starter, string menuId, string optId, string beforeId)
        {
            var mgr = Campaign.Current != null ? Campaign.Current.GameMenuManager : null;
            var menu = mgr != null ? mgr.GetGameMenu(menuId) : null;
            if (starter == null || menu == null) return false;
            int idx = -1, i = 0;
            foreach (var o in menu.MenuOptions)
            {
                if (o != null && o.IdString == optId) return true;
                if (o != null && o.IdString == beforeId && idx < 0) idx = i;
                i++;
            }
            starter.AddGameMenuOption(menuId, optId, "{=!}{ARM621_PRIS}", MenuCondition, MenuConsequence, false, idx);
            return true;
        }

        private static bool MenuCondition(MenuCallbackArgs args)
        {
            try
            {
                args.optionLeaveType = GameMenuOption.LeaveType.Recruit;
                var st = Settlement.CurrentSettlement;
                if (!On || !Mine(st) || st.StringId == null) return false;
                Rec r; _recs.TryGetValue(st.StringId, out r);
                bool on = r != null && r.On;
                MBTextManager.SetTextVariable("ARM621_PRIS", "Prisoners for the garrison: " + (on ? "Yes (" + r.Serving + " of " + r.Cap + " serving)" : "No"), false);
                args.Tooltip = new TextObject("{=!}Whether the common prisoners in this dungeon may swear to serve in the garrison of " + Nm(st) + ", and on what terms.");
                return true;
            }
            catch (Exception e) { Stumble("MenuCondition", e); return false; }
        }

        private static void MenuConsequence(MenuCallbackArgs args)
        {
            try
            {
                var st = Settlement.CurrentSettlement;
                if (!Mine(st)) return;
                string menu = args != null && args.MenuContext != null && args.MenuContext.GameMenu != null ? args.MenuContext.GameMenu.StringId : null;
                OpenMain(st, menu);
            }
            catch (Exception e) { Stumble("MenuConsequence", e); }
        }

        private static void Refresh(string menu)
        {
            try { if (!string.IsNullOrEmpty(menu) && Campaign.Current != null && Campaign.Current.CurrentMenuContext != null) GameMenu.SwitchToMenu(menu); } catch { }
        }

        private static string Status(Settlement st, Rec r)
        {
            var sb = new StringBuilder(512);
            var pr = st.Party != null ? st.Party.PrisonRoster : null;
            int total = pr != null ? pr.TotalManCount : 0, lords = pr != null ? pr.TotalHeroes : 0, wounded = pr != null ? pr.TotalWounded : 0;
            int healthy = 0, willing = 0;
            if (pr != null) Count(pr, r.Kinds, out healthy, out willing);
            int j7 = 0, d7 = 0, today = Today();
            foreach (var x in r.Joined) if (today - x[0] < WeekDays) j7 += x[1];
            foreach (var x in r.Deserted) if (today - x[0] < WeekDays) d7 += x[1];
            var gar = st.Town.GarrisonParty;
            sb.Append("Prisoners: ").Append(total).Append(" (lords ").Append(lords).Append(", wounded ").Append(wounded).Append(")\n");
            sb.Append("Healthy men of the chosen kinds who could join: ").Append(healthy).Append("\n");
            sb.Append("Willing to serve now: ").Append(willing).Append("\n");
            sb.Append("Former prisoners serving here: ").Append(r.Serving).Append(" of ").Append(r.Cap).Append("\n");
            sb.Append("Last 7 days: ").Append(j7).Append(" joined, ").Append(d7).Append(" deserted\n");
            if (gar != null) sb.Append("Garrison: ").Append(gar.Party.NumberOfAllMembers).Append(" of ").Append(gar.Party.PartySizeLimit).Append(" men\n");
            string why = Watch(st) ? "the Watch takes no oath from prisoners" : Blocked(st, gar);
            if (r.On && why != null) sb.Append("Nobody joins today: ").Append(why).Append(".\n");
            sb.Append("\nPrisoners grow willing day by day, as they do in your own party; a governor with good Leadership speeds it up. Only healthy common soldiers of tier 2 or higher join - never lords, bandits or the Others. ");
            sb.Append("Former prisoners draw the usual garrison pay, drill and are promoted like the rest of the garrison, and may desert during their first ").Append(DesertDays).Append(" days. ");
            sb.Append("Nobody joins while the castle is besieged or starving, the garrison is full or your clan is behind on its debts.");
            return sb.ToString();
        }

        private static void OpenMain(Settlement st, string menu)
        {
            if (!Mine(st) || st.StringId == null) return;
            var r = RecOf(st.StringId);
            var rows = new List<InquiryElement>
            {
                new InquiryElement("on", "Recruit prisoners here: " + (r.On ? "Yes" : "No"), null, true, r.On ? "Click to stop taking prisoners into the garrison." : "Click to let willing prisoners join the garrison."),
                new InquiryElement("cap", "Most former prisoners serving here: " + r.Cap, null, true, "The garrison takes no more prisoners while this many of them serve."),
                new InquiryElement("day", "Most new recruits a day: " + r.PerDay, null, true, "How many willing prisoners may join in one day."),
                new InquiryElement("kind", "Who may join: " + KindNames[MBMath.ClampInt(r.Kinds, 0, 3)], null, true, "Mounted men join only if a spare horse waits in the garrison's stores."),
                new InquiryElement("arch", "Archers among them: " + r.Arch + "%", null, r.Kinds == 1, "With infantry and archers: the share of archers among the former prisoners serving here."),
            };
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData("Prisoners for the garrison of " + Nm(st), Status(st, r), rows, true, 1, 1, "Change", "Close",
                delegate (List<InquiryElement> picked)
                {
                    try
                    {
                        string id = picked != null && picked.Count > 0 ? picked[0].Identifier as string : null;
                        if (id == "on") { r.On = !r.On; Note(st, r); OpenMain(st, menu); }
                        else if (id == "cap") Choose(st, menu, "Most former prisoners serving here", Caps, r.Cap, "", v => r.Cap = v);
                        else if (id == "day") Choose(st, menu, "Most new recruits a day", PerDays, r.PerDay, "", v => r.PerDay = v);
                        else if (id == "kind") Choose(st, menu, "Who may join", new[] { 0, 1, 2, 3 }, r.Kinds, null, v => r.Kinds = v);
                        else if (id == "arch") Choose(st, menu, "Archers among them", Arches, r.Arch, "%", v => r.Arch = v);
                        else Refresh(menu);
                    }
                    catch (Exception e) { Stumble("Main.Pick", e); }
                },
                delegate (List<InquiryElement> _) { Refresh(menu); }), true);
        }

        private static void Choose(Settlement st, string menu, string title, int[] values, int cur, string unit, Action<int> set)
        {
            var rows = new List<InquiryElement>();
            foreach (var v in values)
            {
                string t = unit == null ? KindNames[v] : v.ToString(Inv) + unit;
                rows.Add(new InquiryElement(v, (v == cur ? "> " : "") + t, null, true, ""));
            }
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(title, "Choose for " + Nm(st) + ".", rows, true, 1, 1, "Choose", "Back",
                delegate (List<InquiryElement> picked)
                {
                    try
                    {
                        if (picked != null && picked.Count > 0 && picked[0].Identifier is int) { set((int)picked[0].Identifier); Note(st, RecOf(st.StringId)); }
                        OpenMain(st, menu);
                    }
                    catch (Exception e) { Stumble("Choose.Pick", e); }
                },
                delegate (List<InquiryElement> _) { try { OpenMain(st, menu); } catch (Exception e) { Stumble("Choose.Back", e); } }), true);
        }

        private static void Note(Settlement st, Rec r)
        {
            try { Log.Info(P + "gracz ustawil " + st.StringId + " (" + Nm(st) + "): werbunek " + (r.On ? "TAK" : "NIE") + ", limit " + r.Cap + ", na dobe " + r.PerDay + ", rodzaje " + r.Kinds + ", lucznicy " + r.Arch + "%."); } catch { }
        }

        // ------------------------------------------------------------ zapis

        private static bool Ok(string id) { return !string.IsNullOrEmpty(id) && id.IndexOfAny(new[] { '|', '\n', '\r', ';', '~' }) < 0; }

        private static void Pairs(StringBuilder sb, List<int[]> l)
        {
            for (int i = 0; i < l.Count; i++) { if (i > 0) sb.Append(';'); sb.Append(l[i][0].ToString(Inv)).Append('~').Append(l[i][1].ToString(Inv)); }
        }

        /// <summary>"v1" + wiersze "G|osada|wl|limit|naDobe|rodzaje|lucznicy|weszli|zdezerterowali|kohorty|typ~n;..." (listy "doba~n;...").</summary>
        internal static string Export()
        {
            try
            {
                if (_recs.Count == 0) return null;
                var sb = new StringBuilder(64 + 96 * _recs.Count);
                sb.Append("v1");
                foreach (var kv in _recs)
                {
                    if (!Ok(kv.Key) || kv.Value.Empty) continue;
                    var r = kv.Value;
                    sb.Append("\nG|").Append(kv.Key).Append('|').Append(r.On ? '1' : '0').Append('|').Append(r.Cap.ToString(Inv)).Append('|').Append(r.PerDay.ToString(Inv))
                      .Append('|').Append(r.Kinds.ToString(Inv)).Append('|').Append(r.Arch.ToString(Inv)).Append('|');
                    Pairs(sb, r.Joined); sb.Append('|'); Pairs(sb, r.Deserted); sb.Append('|'); Pairs(sb, r.Cohorts); sb.Append('|');
                    bool first = true;
                    foreach (var t in r.T) { if (!Ok(t.Key) || t.Value <= 0) continue; if (!first) sb.Append(';'); first = false; sb.Append(t.Key).Append('~').Append(t.Value.ToString(Inv)); }
                }
                return sb.ToString();
            }
            catch (Exception e) { Stumble("Export", e); return null; }
        }

        private static void ReadPairs(string s, List<int[]> l)
        {
            if (string.IsNullOrEmpty(s)) return;
            foreach (var p in s.Split(';'))
            {
                var q = p.Split('~'); int a, b;
                if (q.Length == 2 && int.TryParse(q[0], NumberStyles.Integer, Inv, out a) && int.TryParse(q[1], NumberStyles.Integer, Inv, out b) && b > 0) l.Add(new[] { a, b });
            }
        }

        private static int Pick(string s, int[] allowed, int def) { int v; if (int.TryParse(s, NumberStyles.Integer, Inv, out v)) foreach (var a in allowed) if (a == v) return v; return def; }

        internal static void Import(string data)
        {
            _recs.Clear();
            int bad = 0;
            try
            {
                if (string.IsNullOrEmpty(data)) return;
                var lines = data.Split('\n');
                if (lines.Length == 0 || lines[0].Trim() != "v1") { Log.Info(P + "zapis nieczytelny - od zera."); return; }
                for (int i = 1; i < lines.Length; i++)
                {
                    var p = lines[i].Trim().Split('|');
                    if (p.Length == 0 || p[0].Length == 0) continue;
                    try
                    {
                        if (p[0] != "G" || p.Length < 11 || p[1].Length == 0) { bad++; continue; }
                        var r = new Rec { On = p[2] == "1", Cap = Pick(p[3], Caps, DefCap), PerDay = Pick(p[4], PerDays, DefPerDay), Kinds = Pick(p[5], new[] { 0, 1, 2, 3 }, DefKinds), Arch = Pick(p[6], Arches, DefArch) };
                        ReadPairs(p[7], r.Joined); ReadPairs(p[8], r.Deserted); ReadPairs(p[9], r.Cohorts);
                        if (p[10].Length > 0)
                            foreach (var t in p[10].Split(';')) { var q = t.Split('~'); int n; if (q.Length == 2 && q[0].Length > 0 && int.TryParse(q[1], NumberStyles.Integer, Inv, out n) && n > 0) r.T[q[0]] = n; }
                        _recs[p[1]] = r;
                    }
                    catch { bad++; }
                }
                if (bad > 0) Log.Info(P + "wczytano z zapisu - bledne wiersze pominiete: " + bad + ".");
            }
            catch (Exception e) { Stumble("Import", e); }
        }
    }
}
