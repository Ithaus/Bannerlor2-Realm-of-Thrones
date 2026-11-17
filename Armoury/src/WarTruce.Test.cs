using System;
using System.IO;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Election;

namespace Armoury
{
    /// <summary>
    /// 330 - PROBA AUTOTESTU (wzor CanonPeaceLockTest: tylko DLL autotestu CrashScribe - LogGate.Mode 1/2 - i plik Documents\Mount and Blade II Bannerlord\CrashScribe\
    /// armoury-wojna330.flag; w zwyklej grze nic nie robi). Na kopii zapisu autotestu, nigdy na zapisach Jeffa. Od 2. godziny sesji poza bitwa:
    ///  TA tabela prawdy Locked330 (F3 blokuje zawsze, F2 / wesele w toku / gracz / klucz NIE - wynik 264) i Gate (faza 2, wojna &lt; 84, karencja, prog kapitulacji, gracz);
    ///  TB liczniki i progi (Step, K1Cond, DueKind, SurrenderSide - sekcja H: korona NIGDY nie kapituluje, nawet przy licznikach ponad prog; ResumeByNorth);
    ///  TC sekcja H: pokoj staly tylko z Branem / Jonem (KingPeaceCond), brak regul zimowych (pola WarTruceWinterMaxExtra / WarTruceWinterExhaustion usuniete z Settings,
    ///     zima 75/75 bez wyczerpania - Gate bez rozejmu, rozejm zawsze WarTruceDays);
    ///  TD zapis: Export -> Import -> Export identyczne (T11 bez zapisu gry); stan przywrocony;
    ///  T1 (bieg) para w wojnie, gracz nie rzadzi: StartTruce("test") - pokoj, ROT nie wymusza (H4), AddDecision(DeclareWarDecision) zablokowane (H5, T7),
    ///     potem koniec rozejmu ustawiony na dzis; T2 nastepne doby - wojna wraca, danina StanceLink 0; T6 MakePeaceAction.Apply z zewnatrz - rozejm H6, koniec na dzis,
    ///     wojna wraca. Linie "Wojna do kapitulacji (330): test - Tn ... - wynik TAK|NIE|POMINIETY."
    /// </summary>
    internal static class WarTruceTest
    {
        internal const string AutoFlagName = "armoury-wojna330.flag";
        private const int WaitHours = 72;
        private static bool _done, _flag, _live;
        private static int _flagDay = -1, _hours, _stage;
        private static long _liveHour;
        internal static bool Armed;
        internal static int Hits;

        internal static void Reset() { _done = false; _flag = false; _live = false; _flagDay = -1; _hours = 0; _stage = 0; Armed = false; Hits = 0; }

        private static string P { get { return WarTruce.Tag + "test - "; } }

        private static string FlagPath()
        {
            var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return Path.Combine(Path.Combine(Path.Combine(docs, "Mount and Blade II Bannerlord"), "CrashScribe"), AutoFlagName);
        }

        private static bool Wanted()
        {
            int m = LogGate.Mode;
            if (m != 1 && m != 2) return false;
            int today = (int)CampaignTime.Now.ToDays;
            if (_flagDay != today)
            {
                _flagDay = today;
                try { _flag = File.Exists(FlagPath()); } catch { _flag = false; }
            }
            return _flag;
        }

        internal static string StartText()
        {
            int m = LogGate.Mode;
            if (m != 1 && m != 2) return "";
            _flagDay = -1;
            return " | proba autotestu: flaga " + AutoFlagName + " " + (Wanted() ? "TAK" : "NIE");
        }

        private static string T(bool b) { return b ? "TAK" : "NIE"; }

        private static void Line(string text, bool? ok) { Log.Info(P + text + " - wynik " + (ok == null ? "POMINIETY" : ok.Value ? "TAK" : "NIE") + "."); }

        internal static void Hourly()
        {
            if (_done && !_live) return;
            _hours++;
            if (!_done)
            {
                if (_hours < 2 || !Wanted()) return;
                var mp = TaleWorlds.CampaignSystem.Party.MobileParty.MainParty;
                if (mp != null && (mp.MapEvent != null || mp.SiegeEvent != null)) return;
                _done = true;
                try { Run(); } catch (Exception e) { WarTruce.Stumble("Test.Run", e); Line("T0 bieg przerwany (" + e.GetType().Name + ")", false); }
                return;
            }
            try { Live(); } catch (Exception e) { _live = false; WarTruce.Stumble("Test.Live", e); Line("T2/T6 bieg przerwany (" + e.GetType().Name + ")", false); }
        }

        // ---------------------------------------------------------------- tabele prawdy

        private static bool L330(bool on, bool key, bool over, bool p2, int rw, bool pc, bool el)
        { string w = "-"; int ph = 0; return CanonPeaceLock.Locked330(on, key, over, p2, rw, pc, el, ref w, ref ph); }

        private static int G(int ph, bool war, bool player, bool due, int wd, int today, int grace, bool exh)
        { string w; return WarTruce.Gate(ph, war, player, due, wd, 84, today, grace, exh, out w); }

        private static bool TruthA(out string text)
        {
            bool f3 = L330(false, true, true, false, 2, false, false), f3on = L330(true, true, true, false, 2, false, false), f2 = L330(false, true, true, true, 2, false, false);
            bool rw1 = L330(false, true, true, false, 1, false, false), pl = L330(false, true, true, false, 2, true, false), off = L330(false, false, true, false, 2, false, false);
            bool f0 = L330(true, true, false, false, 0, false, false), el = L330(false, true, true, false, 2, false, true);
            int gT = G(3, true, false, false, 100, 50, 40, true), gF0 = G(0, true, false, false, 100, 50, 40, true), gF2 = G(2, true, false, false, 100, 50, 40, true);
            int gShort = G(3, true, false, false, 30, 50, 40, true), gGrace = G(3, true, false, false, 100, 30, 40, true), gDue = G(3, true, false, true, 10, 30, 40, false);
            int gPl = G(0, true, true, false, 100, 50, 40, true), gNoWar = G(0, false, false, false, 100, 50, 40, true), gExh = G(0, true, false, false, 100, 50, 40, false);
            text = "Locked330 F3 " + T(f3) + ", F3 ROT wymusza " + T(f3on) + ", F2 " + T(f2) + ", wesele w toku " + T(rw1) + ", gracz " + T(pl) + ", klucz NIE " + T(off) + ", F0 " + T(f0) + ", zniszczone " + T(el)
                   + " | Gate F3 " + gT + ", F0 " + gF0 + ", F2 " + gF2 + ", wojna < 84 " + gShort + ", karencja " + gGrace + ", prog kapitulacji " + gDue + ", gracz " + gPl + ", bez wojny " + gNoWar + ", zmeczenie nisko " + gExh;
            return f3 && f3on && !f2 && !rw1 && !pl && !off && f0 && !el
                   && gT == WarTruce.GateTruce && gF0 == WarTruce.GateTruce && gF2 == WarTruce.GateNone && gShort == WarTruce.GateNone && gGrace == WarTruce.GateNone
                   && gDue == WarTruce.GateSurrender && gPl == WarTruce.GateNone && gNoWar == WarTruce.GateNone && gExh == WarTruce.GateNone;
        }

        private static bool TruthB(out string text)
        {
            int s = 0; for (int i = 0; i < 42; i++) s = WarTruce.Step(s, true);
            int r = WarTruce.Step(s, false);
            bool k1a = WarTruce.K1Cond(false, 3, 30, 3, 0.5, 0.67), k1b = WarTruce.K1Cond(false, 11, 30, 3, 0.5, 0.67), k1c = WarTruce.K1Cond(true, 1, 30, 3, 0.5, 0.67);
            bool k1d = WarTruce.K1Cond(false, 3, 6, 3, 0.7, 0.67), k1e = WarTruce.K1Cond(false, 9, 27, 3, 0.5, 0.67);
            string dN3 = WarTruce.DueKind(0, 0, 30, 42, 21, 30), dK1 = WarTruce.DueKind(42, 0, 0, 42, 21, 30);
            string dK2 = WarTruce.DueKind(0, 21, 0, 42, 21, 30), dNo = WarTruce.DueKind(41, 20, 29, 42, 21, 30);
            // sekcja H: korona nigdy L - liczniki korony (3..5) ponad progi nie daja kapitulacji; Polnoc z progiem - 1
            string kA, kB, kC;
            int crownMax = WarTruce.SurrenderSide(new[] { 0, 0, 0, 99, 99, 99 }, 42, 21, 30, out kA);
            int northK1 = WarTruce.SurrenderSide(new[] { 42, 0, 0, 99, 99, 99 }, 42, 21, 30, out kB);
            int none = WarTruce.SurrenderSide(new[] { 41, 20, 29, 0, 0, 0 }, 42, 21, 30, out kC);
            // wznowienie: rozejm - odbiorca daniny (brak - korona); zatrzask Z (tylko po kapitulacji Polnocy) - korona
            bool rTn = WarTruce.ResumeByNorth(true, WarTruce.NorthId), rTc = WarTruce.ResumeByNorth(true, ""), rZ = WarTruce.ResumeByNorth(false, WarTruce.NorthId);
            text = "Step 42 dob " + s + ", po peknieciu " + r + " | K1 3 tw./30 " + T(k1a) + ", 11 tw. " + T(k1b) + ", z siedziba " + T(k1c) + ", sila 0.7 " + T(k1d) + ", 9 tw./27 " + T(k1e)
                   + " | Polnoc K3 " + (dN3 ?? "-") + ", K1 " + (dK1 ?? "-") + ", K2 " + (dK2 ?? "-") + ", ponizej progow " + (dNo ?? "-")
                   + " | korona liczniki 99 -> " + crownMax + " (ma byc 0 - korona nigdy L), Polnoc K1 -> " + northK1 + " (" + (kB ?? "-") + "), ponizej -> " + none
                   + " | wznowienie Polnoc: rozejm odbiorca Polnoc " + T(rTn) + ", rozejm bez daniny " + T(rTc) + ", koniec Z " + T(rZ);
            return s == 42 && r == 0 && k1a && !k1b && !k1c && !k1d && k1e && dN3 != null && dK1 != null && dK2 != null && dNo == null
                   && crownMax == 0 && kA == null && northK1 == 1 && kB != null && none == 0 && rTn && !rTc && !rZ;
        }

        private static bool TruthC(out string text)
        {
            // pokoj staly (sekcja H): Bran albo Jon krolem korony, zywy, gracz nie rzadzi strona
            bool bran = WarTruce.KingPeaceCond(true, false, true, false), jon = WarTruce.KingPeaceCond(false, true, true, false), other = WarTruce.KingPeaceCond(false, false, true, false);
            bool dead = WarTruce.KingPeaceCond(true, false, false, false), pl = WarTruce.KingPeaceCond(false, true, true, true);
            // brak zimy: pola zimowe usuniete z Settings; zima 75/75 bez zmeczenia 100 - Gate bez rozejmu (exhOk false)
            bool noExtra = typeof(Settings).GetField("WarTruceWinterMaxExtra") == null, noExh = typeof(Settings).GetField("WarTruceWinterExhaustion") == null;
            int winter7575 = G(3, true, false, false, 100, 50, 40, false);
            int days = new Settings().WarTruceDays;
            text = "pokoj staly: Bran " + T(bran) + ", Jon " + T(jon) + ", inny wladca " + T(other) + ", Bran martwy " + T(dead) + ", gracz rzadzi " + T(pl)
                   + " | zima: pole WinterMaxExtra usuniete " + T(noExtra) + ", WinterExhaustion usuniete " + T(noExh) + ", Gate zima 75/75 " + winter7575 + ", rozejm domyslnie " + days + " dob";
            return bran && jon && !other && !dead && !pl && noExtra && noExh && winter7575 == WarTruce.GateNone && days == 42;
        }

        /// <summary>598: K2k w progach Polnocy (korona nigdy nie kapituluje), skoki zmeczenia wedlug roli, cofniecie polowy, brama rozejmu z okupem (bez 84 dob
        /// i karencji, nie w F2).</summary>
        private static bool TruthE(out string text)
        {
            string kD = WarTruce.DueKind(0, 0, 0, 42, 21, 30, 3, WarTruce.K2kDays), kW = WarTruce.DueKind(0, 0, 0, 42, 21, 30, 2, WarTruce.K2kDays);
            string kOff = WarTruce.DueKind(0, 0, 0, 42, 21, 30, 99, int.MaxValue);
            string sA, sB;
            int crown = WarTruce.SurrenderSide(new[] { 0, 0, 0, 99, 99, 99 }, 42, 21, 30, 0, WarTruce.K2kDays, out sA);
            int north = WarTruce.SurrenderSide(new[] { 0, 0, 0, 0, 0, 0 }, 42, 21, 30, 3, WarTruce.K2kDays, out sB);
            int jK = CaptiveKing598.Jump(CaptiveKing598.RoleKing, 3, false), jH = CaptiveKing598.Jump(CaptiveKing598.RoleHeir, 3, false), jKin = CaptiveKing598.Jump(CaptiveKing598.RoleKin, 0, false);
            int jC0 = CaptiveKing598.Jump(CaptiveKing598.RoleHead, 0, false), jC6 = CaptiveKing598.Jump(CaptiveKing598.RoleHead, 6, false), jR = CaptiveKing598.Jump(CaptiveKing598.RoleHeir, 3, true);
            float a = CaptiveKing598.After(40f, 100), b = CaptiveKing598.Back(100f, 60), nd = CaptiveKing598.After(-1f, 100);
            string w;
            // recenzja 598: skok w parze 330 tylko krol / nastepca i nie w F1 / F2; komunikat "escaped" tylko po ucieczce / bitwie, "ransomed" po okupie
            bool pK0 = CaptiveKing598.PairJumps(CaptiveKing598.RoleKing, 0), pK1 = CaptiveKing598.PairJumps(CaptiveKing598.RoleKing, 1), pK2 = CaptiveKing598.PairJumps(CaptiveKing598.RoleKing, 2);
            bool pK3 = CaptiveKing598.PairJumps(CaptiveKing598.RoleKing, 3), pH = CaptiveKing598.PairJumps(CaptiveKing598.RoleHead, 3), pN = CaptiveKing598.PairJumps(CaptiveKing598.RoleHeir, 0);
            int mE = CaptiveKing598.FreeMsg(TaleWorlds.CampaignSystem.Actions.EndCaptivityDetail.ReleasedAfterEscape), mB = CaptiveKing598.FreeMsg(TaleWorlds.CampaignSystem.Actions.EndCaptivityDetail.ReleasedAfterBattle);
            int mR = CaptiveKing598.FreeMsg(TaleWorlds.CampaignSystem.Actions.EndCaptivityDetail.Ransom), mP = CaptiveKing598.FreeMsg(TaleWorlds.CampaignSystem.Actions.EndCaptivityDetail.ReleasedAfterPeace);
            int gR = WarTruce.Gate(3, true, false, false, int.MaxValue, 0, 10, 0, true, out w), gR2 = WarTruce.Gate(2, true, false, false, int.MaxValue, 0, 10, 0, true, out w);
            // 615b: ucieczka wstrzymana tylko krolowi z otwarta sprawa przed warunkami, w niewoli wroga w trwajacej wojnie, bez odmowy okupu i poza scena prologu
            int K = CaptiveKing598.RoleKing;
            bool e0 = CaptiveKing598.HoldRule(true, K, false, true, true, true, false, false, true);
            bool e1 = CaptiveKing598.HoldRule(true, K, true, true, true, true, false, false, true) || CaptiveKing598.HoldRule(true, CaptiveKing598.RoleHeir, false, true, true, true, false, false, true)
                      || CaptiveKing598.HoldRule(true, K, false, true, false, true, false, false, true) || CaptiveKing598.HoldRule(true, K, false, true, true, false, false, false, true)
                      || CaptiveKing598.HoldRule(true, K, false, true, true, true, true, false, true) || CaptiveKing598.HoldRule(true, K, false, true, true, true, false, true, true)
                      || CaptiveKing598.HoldRule(false, K, false, true, true, true, false, false, true) || CaptiveKing598.HoldRule(true, K, false, false, true, true, false, false, true);
            // recenzja 615b: blokada tylko, gdy warunki jeszcze przyjda (SettleRule): 0-6 d zawsze; potem tylko 615a u zwyciezcy z kluczem; nigdy po HoldDays + rozejm
            bool s0 = CaptiveKing598.SettleRule(0, 42, false, false, false, false) && CaptiveKing598.SettleRule(6, 42, true, false, false, true)
                      && CaptiveKing598.SettleRule(7, 42, true, true, true, false) && CaptiveKing598.SettleRule(48, 42, true, true, true, false);
            bool s1 = CaptiveKing598.SettleRule(7, 42, false, true, true, false) || CaptiveKing598.SettleRule(7, 42, true, false, true, false)
                      || CaptiveKing598.SettleRule(7, 42, true, true, false, false) || CaptiveKing598.SettleRule(7, 42, true, true, true, true)
                      || CaptiveKing598.SettleRule(49, 42, true, true, true, false) || CaptiveKing598.HoldRule(true, K, false, true, true, true, false, false, false);
            text = "K2k 3/3 " + (kD ?? "-") + ", 2/3 " + (kW ?? "-") + ", klucz NIE " + (kOff ?? "-") + " | korona liczniki 99 -> " + crown + " (ma byc 0), Polnoc K2k -> " + north + " (" + (sB ?? "-") + ")"
                   + " | skok krol " + jK + ", nastepca " + jH + ", rod panujacy " + jKin + ", glowa rodu poziom 0/6 " + jC0 + "/" + jC6 + ", nastepca powtorka " + jR
                   + " | 40+100 -> " + a.ToString("0") + ", ucieczka 100-60/2 -> " + b.ToString("0") + ", bez Diplomacy " + nd.ToString("0")
                   + " | brama rozejmu z okupem F3 " + gR + ", F2 " + gR2
                   + " | para 330 skok krol F0/F1/F2/F3 " + pK0 + pK1 + pK2 + pK3 + ", glowa rodu " + pH + ", nastepca " + pN
                   + " | komunikat ucieczka/bitwa/okup/pokoj " + mE + mB + mR + mP
                   + " | 615b ucieczka wstrzymana: krol przed warunkami " + e0 + ", po warunkach / nastepca / pokoj / trzymajacy bez wojny / odmowa okupu / scena / bez sprawy / wolny " + e1
                   + " | 615b rozstrzygalne: 0-6 d / 615a u zwyciezcy do 48 d " + s0 + ", po 7 d bez 615a / klucz 615a NIE / trzecie krolestwo / gracz rzadzi / 49 d " + s1;
            return kD != null && kD.StartsWith("K2k", StringComparison.Ordinal) && kW == null && kOff == null && crown == 0 && sA == null && north == 1 && sB != null
                   && jK == 100 && jH == 30 && jKin == 10 && jC0 == 5 && jC6 == 15 && jR == 15 && a == 100f && b == 70f && nd < 0f
                   && gR == WarTruce.GateTruce && gR2 == WarTruce.GateNone
                   && pK0 && !pK1 && !pK2 && pK3 && !pH && pN && mE == 1 && mB == 1 && mR == 2 && mP == 0 && e0 && !e1 && s0 && !s1;
        }

        private static void Run()
        {
            string t;
            bool a = TruthA(out t); Line("TA tabela prawdy Locked330 i Gate: " + t, a);
            bool b = TruthB(out t); Line("TB liczniki i progi kapitulacji (sekcja H: korona nigdy nie kapituluje): " + t, b);
            bool c = TruthC(out t); Line("TC sekcja H: pokoj staly tylko Bran / Jon, bez regul zimowych: " + t, c);
            bool e598 = TruthE(out t); Line("TE 598 krol w niewoli (K2k, skoki zmeczenia, rozejm z okupem): " + t, e598);
            string c1 = CaptiveKing598.Export();
            CaptiveKing598.Import(c1);
            Line("TE2 zapis 598 Export/Import (" + c1.Length + " znakow, otwarte " + CaptiveKing598.OpenCount + ")", c1 == CaptiveKing598.Export());
            string e1 = WarTruce.Export();
            WarTruce.Import(e1);
            string e2 = WarTruce.Export();
            Line("TD zapis Export/Import (" + e1.Length + " znakow)", e1 == e2);
            // bieg
            var n = WarTruce.North; var k = WarTruce.Crown;
            string skip = null;
            if (!WarTruce.On) skip = "klucz NIE albo KONIEC 330";
            else if (n == null || k == null || n.IsEliminated || k.IsEliminated) skip = "brak krolestwa";
            else if (!n.IsAtWarWith(k)) skip = "Polnoc-korona nie w wojnie";
            else if (Prologue.RulesRealm(n) || Prologue.RulesRealm(k)) skip = "gracz rzadzi strona";
            else if (WarTruce.TruceActive || WarTruce.ZLatched) skip = "rozejm albo zatrzask juz trwa";
            if (skip != null) { Line("T1 rozejm Polnoc-korona (" + skip + ")", null); return; }
            bool ok = WarTruce.StartTruce(n, k, "test", WarTruce.TruceDays);
            bool peace = !n.IsAtWarWith(k);
            bool rot = Prologue.RotWarForced(n, k);
            Armed = true; Hits = 0;
            int pending = 0;
            try
            {
                if (k.RulingClan != null) k.AddDecision(new DeclareWarDecision(k.RulingClan, n), false);
                foreach (var d in k.UnresolvedDecisions) { var dw = d as DeclareWarDecision; if (dw != null && dw.FactionToDeclareWarOn == n) pending++; }
            }
            finally { Armed = false; }
            bool blocks = WarTruce.BlocksWar(k, n);
            Line("T1 rozejm: pokoj " + T(peace) + ", ROT wymusza " + T(rot) + " (H4 - ma byc NIE) | T7 AddDecision wojna: czekajace " + pending + ", blokad H5 " + Hits + ", ocena BK blokuje " + T(blocks),
                 ok && peace && !rot && pending == 0 && Hits >= 1 && blocks);
            if (!ok) return;
            WarTruce.TestEndTruceToday();
            _stage = 1; _live = true;
            _liveHour = (long)Math.Floor(CampaignTime.Now.ToHours);
        }

        private static void Live()
        {
            if (!_live) return;
            var n = WarTruce.North; var k = WarTruce.Crown;
            long el = (long)Math.Floor(CampaignTime.Now.ToHours) - _liveHour;
            if (n == null || k == null) { _live = false; return; }
            if (_stage == 1)
            {
                if (n.IsAtWarWith(k))
                {
                    var link = n.GetStanceWith(k);
                    int left = link != null ? link.GetRemainingTributePaymentCount() : -1;
                    bool truce = WarTruce.TruceActive;
                    Line("T2 koniec rozejmu po " + el + " h: wojna TAK, danina rat " + left + ", rozejm w stanie " + T(truce), left == 0 && !truce);
                    // T6: pokoj z zewnatrz -> rozejm H6
                    MakePeaceAction.Apply(k, n);
                    bool h6 = WarTruce.TruceActive && !n.IsAtWarWith(k);
                    Line("T6 pokoj z zewnatrz (MakePeaceAction.Apply): rozejm H6 " + T(h6) + ", koniec d." + WarTruce.TruceEnd, h6);
                    if (h6) { WarTruce.TestEndTruceToday(); _stage = 2; _liveHour = (long)Math.Floor(CampaignTime.Now.ToHours); }
                    else _live = false;
                }
                else if (el > WaitHours) { Line("T2 koniec rozejmu: po " + el + " h wojna nie wrocila", false); _live = false; }
                return;
            }
            if (_stage == 2)
            {
                if (n.IsAtWarWith(k)) { Line("T6b po rozejmie H6 po " + el + " h wojna wraca", true); _live = false; }
                else if (el > WaitHours) { Line("T6b po rozejmie H6: po " + el + " h wojna nie wrocila", false); _live = false; }
            }
        }
    }
}
