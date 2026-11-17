using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;

namespace Armoury
{
    /// <summary>
    /// 615a - POJMANY KROL KAZDEGO KROLESTWA = ROZEJM I WARUNKI (Jeff 17.11 "tak rob wszystkie 5" po raporcie o pojmaniu Stannisa: 598 podbil zmeczenie Dragonstone do 100,
    /// Diplomacy zawarl pusty pokoj (T9 wyzerowal reparacje 122 800), a ROT EnforceWars wypowiedzial wojne w tej samej sekundzie - Armoury-2026-11-17_00-45-46.log:5169-5171).
    /// Klucz CaptiveKingTruceAll (z CaptiveKingEndsWar598). Uogolnienie rozejmu 330 na dowolna pare krolestw - STAN PER PARA (slownik _pt, zapis w arm_598 pole 4,
    /// stara gra bez pola - pusto). Para Polnoc-korona zostaje w 330 (arm_k330, sekcja H bez zmian: Polnoc kapituluje K2k, korona kupuje rozejm, staly pokoj tylko Bran / Jon).
    /// Pary z pokojem blokowanym przez 264 (CanonPeaceLock.Blocks - kanon do Krwawych Godow) bez zmian (okup krola x2).
    /// WARUNKI (KingTruce615, doba po pojmaniu - CaptiveKing598.Daily; krol w niewoli porywacza z krolestwa w wojnie, nie u gracza, gracz nie rzadzi strona):
    ///  okup krola (Ransom178.KingRansom598 - skarbiec pokonanego, reszta dlug ratami; x2, gdy ROT wymusza te wojne) - krol wolny po okupie; pokoj gry z danina
    ///  pokonanego (DiplomacyModel.GetDailyTributeToPay, gdy 0 - wieksza z obu stron modelu) na WarTruceDays; zwrot twierdz zwyciezcy, ktore trzyma pokonany
    ///  (pan z danych ROT z krolestwa zwyciezcy - KingInTheNorth.OrigOwnerOf; droga 326b TryCede, czekajace do 30 dob).
    /// W CZASIE ROZEJMU: H4 (EnforcedPostfix) - ROT nie wymusza tej wojny; H5 / H5b / ocena BK (BlocksWar) - AI nie wypowiada (gracz wladca strony - jego wybor).
    /// Po rozejmie nic nie wypowiadamy - ROT moze wznowic (EnforceWars). Wojna wypowiedziana wczesniej - rozejm konczy sie (linia).
    /// Pokoj z zewnatrz (Diplomacy, Kronika) z krolem w niewoli przed warunkami - ten sam rozejm (stan pary, okup krola), bez naszego MakePeace.
    /// Linie "615a rozejm krola: ...". Bledy: licznik potkniec 330 (Stumble), nie rzuca.
    /// </summary>
    internal static partial class WarTruce
    {
        internal const string Tag615 = "615a rozejm krola: ";
        private const int Return615MaxDays = 30;

        /// <summary>615a czynne: klucz CaptiveKingTruceAll i klucz 598.</summary>
        internal static bool AllOn { get { var s = S; return s != null && s.CaptiveKingTruceAll && CaptiveKing598.On; } }

        private sealed class PairTruce
        {
            public string A = "", B = "";          // id krolestw (porzadek ordinal)
            public int From = -1, To = -1, Daily;
            public string Payer = "", Recv = "", King = "", Why = "";
            public long Price;
        }

        private static readonly Dictionary<string, PairTruce> _pt = new Dictionary<string, PairTruce>(StringComparer.Ordinal);
        private static readonly List<string> _ret615 = new List<string>();   // "stId>clanId>dzien>zwyciezca>pokonany" - zwrot twierdzy czeka
        private static int _d615Block, _s615Block, _d615H4, _s615H4, _d615Peace;
        private static readonly HashSet<string> _d615Said = new HashSet<string>(StringComparer.Ordinal);

        internal static void Reset615() { _pt.Clear(); _ret615.Clear(); _d615Block = _s615Block = _d615H4 = _s615H4 = _d615Peace = 0; _d615Said.Clear(); }

        private static void Info615(string text) { try { if (LogOn) Log.Info(Tag615 + "dzien " + Today + " | " + text); } catch { } }

        /// <summary>Klucz pary (kolejnosc stron dowolna). Czysta funkcja.</summary>
        internal static string PairKey(string x, string y)
        {
            x = x ?? ""; y = y ?? "";
            return string.CompareOrdinal(x, y) <= 0 ? x + "+" + y : y + "+" + x;
        }

        /// <summary>Rozejm 615a pary trwa (doba &lt; konca; w dobie konca ROT moze wypowiedziec pierwszy). to - doba konca. Tylko odczyt (watek dowolny).</summary>
        internal static bool PairHolds615(IFaction a, IFaction b, out int to)
        {
            to = -1;
            try
            {
                if (a == null || b == null || _pt.Count == 0 || !AllOn) return false;
                PairTruce p;
                if (!_pt.TryGetValue(PairKey(a.StringId, b.StringId), out p) || p == null || Today >= p.To) return false;
                to = p.To;
                return true;
            }
            catch { return false; }
        }

        /// <summary>BlocksWar dla par spoza 330: rozejm 615a trwa i gracz nie rzadzi strona (wtedy jego wybor).</summary>
        private static bool Blocks615(IFaction a, IFaction b)
        {
            int to;
            return PairHolds615(a, b, out to) && !(Prologue.RulesRealm(a) || Prologue.RulesRealm(b));
        }

        internal static void NoteBlock615() { _d615Block++; _s615Block++; }

        /// <summary>Tekst blokady do linii H5 (para 330 - BlockName 330).</summary>
        private static string BlockName(IFaction a, IFaction b)
        {
            int to;
            if (!IsPair(a, b) && PairHolds615(a, b, out to)) return "rozejmie 615a (krol w niewoli) do d." + to;
            return BlockName();
        }

        /// <summary>H4 615a: wpis ROT pary w rozejmie 615a - false. true - obsluzone (para spoza 330).</summary>
        private static bool Enforced615(object war, ref bool result, ref string reason)
        {
            if (_pt.Count == 0) return false;
            IFaction a, b;
            if (!Prologue.WarSides615(war, out a, out b) || IsPair(a, b)) return false;
            int to;
            if (PairHolds615(a, b, out to))
            {
                result = false;
                reason = "A truce holds until day " + to + ": a king was taken captive and his realm bought peace.";
                _d615H4++; _s615H4++;
            }
            return true;
        }

        private static string KName(Hero h) { try { return h != null && h.Name != null ? h.Name.ToString() : "-"; } catch { return "?"; } }

        /// <summary>598/615a: warunki pojmanego krola dowolnej pary (poza 330 i 264). loser - krolestwo krola, winner - porywacz. x2 - okup podwojny (ROT wymusza wojne).
        /// true - rozejm wszedl. Watek glowny. Nie rzuca.</summary>
        internal static bool KingTruce615(Kingdom loser, Kingdom winner, Hero king, bool x2, string src, bool paid = false)
        {
            string key = null;
            try
            {
                if (loser == null || winner == null || king == null || !loser.IsAtWarWith(winner) || IsPair(loser, winner)) return false;
                string how = "okup juz zaplacony przy uwolnieniu";   // recenzja 615a (1): wykup przed warunkami (366 / okup gry) - bez drugiego okupu
                CaptiveKing598.BeginPay(king);
                long price = paid ? 0 : Ransom178.KingRansom598(king, out how, x2 ? 2.0 : 1.0);
                bool freed = false;
                if (price > 0)
                {
                    try
                    {
                        if (king.IsPrisoner) EndCaptivityAction.ApplyByRansom(king, Ransom178.DeciderOf(king) ?? king);
                        freed = !king.IsPrisoner;
                    }
                    catch (Exception e) { Stumble("KingTruce615.Free", e); }
                }
                int days = TruceDays;
                int tL = ModelTribute(loser, winner), tW = ModelTribute(winner, loser);
                int daily = tL > 0 ? tL : Math.Max(0, tW);
                int d = Today;
                key = PairKey(loser.StringId, winner.StringId);
                var p = new PairTruce
                {
                    A = string.CompareOrdinal(loser.StringId, winner.StringId) <= 0 ? loser.StringId : winner.StringId,
                    B = string.CompareOrdinal(loser.StringId, winner.StringId) <= 0 ? winner.StringId : loser.StringId,
                    From = d, To = d + days, Daily = daily, Payer = daily > 0 ? loser.StringId : "", Recv = daily > 0 ? winner.StringId : "",
                    King = king.StringId ?? "", Price = price, Why = "598 krol " + src
                };
                _pt[key] = p;   // przed pokojem - H4 trzyma juz w tej samej dobie
                _ourPeace = true;
                try { MakePeaceAction.ApplyByKingdomDecision(daily > 0 ? loser : winner, daily > 0 ? winner : loser, daily, daily > 0 ? days : 0); }
                catch (Exception e) { Stumble("KingTruce615.MakePeace", e); }
                finally { _ourPeace = false; }
                if (loser.IsAtWarWith(winner))
                {
                    _pt.Remove(key); _stumbles++; _dStumbles++;
                    CaptiveKing598.Unpay(king, loser, winner);
                    Info615(Name(loser) + "-" + Name(winner) + ": rozejm NIE wszedl (pokoj gry odrzucony przez inny mod; " + how + ", krol " + (freed ? "wolny" : "w niewoli") + ") - wojna dalej | droga " + src + ".");
                    return false;
                }
                CaptiveKing598.MarkDone(king, "615a rozejm " + days + " d (" + how + (x2 ? ", x2 ROT" : "") + ")");
                freed = !king.IsPrisoner;   // recenzja 615a (4): bez okupu pokoj gry i tak zwalnia jencow (ApplyByPeace)
                string ret = Return615(loser, winner, d);
                Info615("ROZEJM para " + loser.StringId + "-" + winner.StringId + " (" + Name(loser) + " - " + Name(winner) + "): krol " + KName(king) + " w niewoli " + Name(winner)
                        + " | rozejm d." + p.From + "-d." + p.To + " (" + days + " d) | " + how + (x2 ? " (x2 - ROT wymusza te wojne)" : "") + ", krol " + (freed ? "wolny" + (price > 0 ? "" : paid ? " (wykupiony wczesniej)" : " (pokoj, bez okupu)") : "NADAL w niewoli")
                        + " | danina " + TributeText(daily > 0 ? loser : null, winner, daily, days) + " | " + ret
                        + " | w czasie rozejmu ROT nie wymusza tej wojny, AI nie wypowiada; po rozejmie ROT moze wznowic | droga " + src + ".");
                try
                {
                    Log.Player("With " + KName(king) + " in chains, " + Name(loser) + " buys a truce of " + days + " days from " + Name(winner)
                               + (price > 0 || paid ? ", pays a king's ransom" : "") + (daily > 0 ? " and tribute" : "") + ".", false);
                }
                catch { }
                return true;
            }
            catch (Exception e)
            {
                Stumble("KingTruce615", e);
                try { if (key != null && loser != null && winner != null && loser.IsAtWarWith(winner)) _pt.Remove(key); } catch { }
                return false;
            }
        }

        /// <summary>615a: twierdza zwyciezcy w rekach pokonanego do zwrotu - pan z danych ROT (poczatek kampanii) z krolestwa zwyciezcy; nie twierdza gracza,
        /// pan nie jest juz dawnym panem.</summary>
        private static bool ReturnCandidate615(Settlement st, Kingdom loser, Kingdom winner, out string origClan)
        {
            origClan = null;
            if (st == null || !st.IsFortification || st.Town == null || st.MapFaction != loser) return false;
            var own = st.OwnerClan;
            if (own == null || own == Clan.PlayerClan) return false;
            string ok;
            origClan = KingInTheNorth.OrigOwnerOf(st.StringId, out ok);
            if (string.IsNullOrEmpty(origClan) || own.StringId == origClan) return false;
            return ok == winner.StringId;
        }

        private static Clan ReturnRecipient615(string origClan, Kingdom winner)
        {
            if (!string.IsNullOrEmpty(origClan))
            {
                var cl = Clan.FindFirst(x => x != null && x.StringId == origClan);
                if (cl != null && !cl.IsEliminated && cl.Kingdom == winner && cl != Clan.PlayerClan && cl.Leader != null && cl.Leader.IsAlive) return cl;
            }
            return winner.RulingClan;
        }

        /// <summary>615a: zwrot twierdz zwyciezcy z rozejmu (droga 326b); czekajace w _ret615. Opis "zwrot twierdz n [..]".</summary>
        private static string Return615(Kingdom loser, Kingdom winner, int day)
        {
            var done = new List<string>();
            int all = 0, wait = 0;
            try
            {
                var list = new List<Settlement>();
                var orig = new Dictionary<Settlement, string>();
                foreach (var st in Settlement.All) { string oc; if (ReturnCandidate615(st, loser, winner, out oc)) { list.Add(st); orig[st] = oc; } }
                all = list.Count;
                foreach (var st in list)
                {
                    var to = ReturnRecipient615(orig[st], winner);
                    if (to == null) continue;
                    string res = TryCede(st, to, day);
                    if (res == null) { _ret615.Add(st.StringId + ">" + to.StringId + ">" + day.ToString(Inv) + ">" + winner.StringId + ">" + loser.StringId); wait++; }
                    else done.Add(st.Name + "->" + to.Name + " (" + res + ")");
                }
            }
            catch (Exception e) { Stumble("Return615", e); }
            return "zwrot twierdz " + Name(winner) + " " + all + " [" + string.Join(", ", done.ToArray()) + "]" + (wait > 0 ? ", czeka " + wait : "");
        }

        private static void ReturnDaily615()
        {
            if (_ret615.Count == 0) return;
            int day = Today;
            for (int i = _ret615.Count - 1; i >= 0; i--)
            {
                try
                {
                    var f = _ret615[i].Split('>');
                    if (f.Length < 5) { _ret615.RemoveAt(i); continue; }
                    var st = Settlement.Find(f[0]);
                    var win = Prologue.KingdomById(f[3]); var los = Prologue.KingdomById(f[4]);
                    if (st == null || win == null || los == null || win.IsEliminated || los.IsEliminated) { _ret615.RemoveAt(i); continue; }
                    if (los.IsAtWarWith(win)) { Info615("zwrot " + st.Name + " porzucony - " + Name(los) + " i " + Name(win) + " znow w wojnie."); _ret615.RemoveAt(i); continue; }
                    if (st.MapFaction != los) { Info615("zwrot " + st.Name + " - juz nie " + Name(los) + ", wypada z kolejki."); _ret615.RemoveAt(i); continue; }
                    if (day - I(f[2], day) > Return615MaxDays) { Info615("zwrot " + st.Name + " - " + Return615MaxDays + " dob bez warunkow, porzucony."); _ret615.RemoveAt(i); continue; }
                    var to = Clan.FindFirst(x => x != null && x.StringId == f[1]);
                    if (to == null || to.IsEliminated || to.Kingdom != win) to = win.RulingClan;
                    string res = TryCede(st, to, day);
                    if (res != null) { Info615("zwrot " + st.Name + " -> " + to.Name + " (" + res + ")."); _ret615.RemoveAt(i); }
                }
                catch (Exception e) { Stumble("ReturnDaily615", e); _ret615.RemoveAt(i); }
            }
        }

        /// <summary>Pokoj spoza 330 (zdarzenie MakePeace, nie nasz): krol tej pary w niewoli przed warunkami 615a - ten sam rozejm (stan pary WarTruceDays, okup krola,
        /// danina jak w pokoju gry). Nie rzuca.</summary>
        internal static void OnPeace615(IFaction f1, IFaction f2)
        {
            try
            {
                if (_ourPeace || !AllOn || IsPair(f1, f2)) return;
                var a = f1 as Kingdom; var b = f2 as Kingdom;
                if (a == null || b == null) return;
                Hero king; Kingdom loser, winner; bool x2;
                if (!CaptiveKing598.OpenKing615(a, b, out king, out loser, out winner, out x2)) return;
                if (Prologue.RulesRealm(a) || Prologue.RulesRealm(b)) return;
                string how = "bez okupu (krol juz wolny)";
                long price = 0;
                bool freed = false;
                if (king.IsPrisoner)
                {
                    CaptiveKing598.BeginPay(king);
                    price = Ransom178.KingRansom598(king, out how, x2 ? 2.0 : 1.0);
                    if (price > 0)
                    {
                        try { if (king.IsPrisoner) EndCaptivityAction.ApplyByRansom(king, Ransom178.DeciderOf(king) ?? king); freed = !king.IsPrisoner; }
                        catch (Exception e) { Stumble("OnPeace615.Free", e); }
                    }
                }
                var link = a.GetStanceWith(b);
                Kingdom payer = null, recv = null; int daily = 0;
                if (link != null)
                {
                    int da = link.GetDailyTributeToPay(a), db = link.GetDailyTributeToPay(b);
                    if (da > 0) { payer = a; recv = b; daily = da; } else if (db > 0) { payer = b; recv = a; daily = db; }
                }
                int d = Today, days = TruceDays;
                _pt[PairKey(a.StringId, b.StringId)] = new PairTruce
                {
                    A = string.CompareOrdinal(a.StringId, b.StringId) <= 0 ? a.StringId : b.StringId,
                    B = string.CompareOrdinal(a.StringId, b.StringId) <= 0 ? b.StringId : a.StringId,
                    From = d, To = d + days, Daily = daily, Payer = payer != null ? payer.StringId : "", Recv = recv != null ? recv.StringId : "",
                    King = king.StringId ?? "", Price = price, Why = "pokoj z zewnatrz:" + StackSource()
                };
                CaptiveKing598.MarkDone(king, "615a pokoj z zewnatrz = rozejm " + days + " d (" + how + ")");
                _d615Peace++;
                Info615("ROZEJM para " + loser.StringId + "-" + winner.StringId + " z pokoju z zewnatrz (" + StackSource() + "): krol " + KName(king) + " w niewoli " + Name(winner)
                        + " | rozejm d." + d + "-d." + (d + days) + " | " + how + (x2 ? " (x2 - ROT wymusza te wojne)" : "") + ", krol " + (king.IsPrisoner ? "w niewoli" : "wolny")
                        + " | danina " + TributeText(payer, recv, daily, days) + " | ROT nie wymusza tej wojny do konca rozejmu.");
            }
            catch (Exception e) { Stumble("OnPeace615", e); }
        }

        /// <summary>Wojna pary spoza 330: rozejm 615a konczy sie (koniec albo przerwanie), zwroty pary porzucone. Nie rzuca.</summary>
        internal static void OnWar615(IFaction f1, IFaction f2)
        {
            try
            {
                if (f1 == null || f2 == null || (_pt.Count == 0 && _ret615.Count == 0)) return;
                string key = PairKey(f1.StringId, f2.StringId);
                PairTruce p;
                if (!_pt.TryGetValue(key, out p)) return;
                _pt.Remove(key);
                int d = Today;
                string src = _ourWar ? "nasza DeclareWar" : StackSource();
                if (d >= p.To) Info615("ROZEJM koniec: wojna " + p.A + "-" + p.B + " wraca (" + src + ") | rozejm d." + p.From + "-d." + p.To + " (" + p.Why + ").");
                else Info615("ROZEJM przerwany: " + p.A + "-" + p.B + " (" + src + ") | rozejm d." + p.From + "-d." + p.To + ", zostalo " + (p.To - d) + " dob.");
            }
            catch (Exception e) { Stumble("OnWar615", e); }
        }

        /// <summary>615e (CanonWarWatch, watek glowny, tylko odczyt): rozejmy krolestwa - 615a (para, koniec, kto placi, krol) i 330 Polnoc-korona; sprawa 598
        /// tego krola. Nie rzuca.</summary>
        internal static string Watch615(Kingdom k, Hero king)
        {
            try
            {
                if (k == null) return "-";
                var sb = new StringBuilder(200);
                sb.Append(AllOn ? "klucz TAK" : "klucz NIE");
                var l = new List<string>();
                int day = Today;
                foreach (var p in _pt.Values)
                {
                    if (p == null || (p.A != k.StringId && p.B != k.StringId) || day >= p.To) continue;
                    if (l.Count >= 4) break;
                    // recenzja 615e (2, 3): Payer/Recv to strony daniny, nie okupu; nazwy zamiast identyfikatorow (identyfikator jako zapas)
                    l.Add(KName615(p.A == k.StringId ? p.B : p.A) + " do d." + p.To + (p.Price > 0 ? ", okup " + p.Price + " zl" : "")
                          + (p.Daily > 0 ? ", danina " + p.Daily + "/doba " + KName615(p.Payer) + "->" + KName615(p.Recv) : "")
                          + (p.King.Length > 0 ? ", krol " + HName615(p.King) : ""));
                }
                sb.Append(", 615a ").Append(l.Count > 0 ? "[" + string.Join("; ", l.ToArray()) + "]" : "brak");
                if (k.StringId == NorthId || k.StringId == CrownId)
                    sb.Append(", 330 Polnoc-korona ").Append(TruceHolds ? "TRWA do d." + _tTo : TruceActive ? "koniec d." + _tTo : "brak");
                sb.Append(", sprawa 598 ").Append(CaptiveKing598.WatchCase(king));
                return sb.ToString();
            }
            catch (Exception e) { Stumble("Watch615", e); return "?"; }
        }

        /// <summary>615e: nazwa krolestwa po identyfikatorze (zapas - identyfikator). Nie rzuca.</summary>
        internal static string KName615(string id)
        {
            if (string.IsNullOrEmpty(id)) return "-";
            try { var x = Prologue.KingdomById(id); return x != null && x.Name != null ? x.Name.ToString() : id; } catch { return id; }
        }

        private static string HName615(string id)
        {
            if (string.IsNullOrEmpty(id)) return "-";
            try { var x = Prologue.HeroById(id); return x != null && x.Name != null ? x.Name.ToString() : id; } catch { return id; }
        }

        /// <summary>Doba (CaptiveKing598.Daily): koniec rozejmow (bez wypowiedzenia - ROT moze wznowic), zwroty czekajace, linia. Nie rzuca.</summary>
        internal static void Daily615()
        {
            try
            {
                if (_pt.Count == 0 && _ret615.Count == 0 && _d615Block == 0 && _d615H4 == 0 && _d615Peace == 0) return;
                int day = Today;
                var live = new List<string>();
                foreach (var key in new List<string>(_pt.Keys))
                {
                    var p = _pt[key];
                    var a = Prologue.KingdomById(p.A); var b = Prologue.KingdomById(p.B);
                    if (a == null || b == null || a.IsEliminated || b.IsEliminated) { _pt.Remove(key); Info615("rozejm " + p.A + "-" + p.B + " skreslony - krolestwo zniszczone / brak."); continue; }
                    if (a.IsAtWarWith(b)) { _pt.Remove(key); Info615("rozejm " + p.A + "-" + p.B + " koniec: wojna juz trwa (wypowiedziana poza zdarzeniem)."); continue; }
                    if (day >= p.To)
                    {
                        _pt.Remove(key);
                        bool forced = false;
                        _bypass = true;
                        try { forced = Prologue.RotWarForced(a, b); } catch { }
                        finally { _bypass = false; }
                        Info615("ROZEJM koniec " + p.A + "-" + p.B + " (d." + p.From + "-d." + p.To + ", " + p.Why + ") - bez wypowiedzenia z naszej strony; ROT wymusza te wojne: " + (forced ? "tak (wraca w EnforceWars)" : "nie") + ".");
                        continue;
                    }
                    live.Add(p.A + "-" + p.B + " do d." + p.To + (p.Daily > 0 ? " (danina " + p.Payer + "->" + p.Recv + " " + p.Daily + "/doba)" : ""));
                }
                ReturnDaily615();
                Info615("doba: rozejmy " + live.Count + (live.Count > 0 ? " [" + string.Join("; ", live.ToArray()) + "]" : "") + " | blok AI wojna " + _d615Block + " (sesja " + _s615Block + ")"
                        + ", ROT Enforced " + _d615H4 + " (sesja " + _s615H4 + "), pokoje z zewnatrz " + _d615Peace + (_ret615.Count > 0 ? " | zwrot czeka " + _ret615.Count : "")
                        + " | klucz " + (AllOn ? "TAK" : "NIE") + ".");
            }
            catch (Exception e) { Stumble("Daily615", e); }
            _d615Block = _d615H4 = _d615Peace = 0; _d615Said.Clear();
        }

        // ---------------------------------------------------------------- zapis (arm_598 pola 4-5)

        private static string C615(string v) { return Clean(v).Replace(',', ' ').Replace('>', ' '); }

        internal static string ExportPairs615()
        {
            var sb = new StringBuilder(100);
            bool first = true;
            foreach (var p in _pt.Values)
            {
                if (!first) sb.Append(';'); first = false;
                sb.Append(C615(p.A)).Append(',').Append(C615(p.B)).Append(',').Append(p.From).Append(',').Append(p.To).Append(',').Append(p.Daily).Append(',').Append(C615(p.Payer))
                  .Append(',').Append(C615(p.Recv)).Append(',').Append(C615(p.King)).Append(',').Append(p.Price.ToString(Inv)).Append(',').Append(C615(p.Why));
            }
            return sb.ToString();
        }

        internal static string ExportRet615() { return string.Join(";", _ret615.ToArray()); }

        /// <summary>Wczytanie (stara gra bez pol - pusto). bad - zle wpisy.</summary>
        internal static void ImportPairs615(string pairs, string ret, ref int bad)
        {
            _pt.Clear(); _ret615.Clear();
            if (!string.IsNullOrEmpty(pairs))
                foreach (var x in pairs.Split(';'))
                {
                    var f = x.Split(',');
                    if (f.Length < 10 || f[0].Length == 0 || f[1].Length == 0) { if (x.Length > 0) bad++; continue; }
                    long pr; long.TryParse(f[8], System.Globalization.NumberStyles.Integer, Inv, out pr);
                    var p = new PairTruce { A = f[0], B = f[1], From = I(f[2], -1), To = I(f[3], -1), Daily = I(f[4], 0), Payer = f[5], Recv = f[6], King = f[7], Price = pr, Why = f[9] };
                    if (p.From < 0 || p.To < p.From) { bad++; continue; }
                    _pt[PairKey(p.A, p.B)] = p;
                }
            if (!string.IsNullOrEmpty(ret)) foreach (var x in ret.Split(';')) if (x.Length > 0) _ret615.Add(x);
        }

        /// <summary>Autotest / linia: liczba rozejmow 615a.</summary>
        internal static int Pairs615Count { get { return _pt.Count; } }

        // ---------------------------------------------------------------- recenzja 615a: H6b i odczyt dla CrashScribe T9

        internal static string _wH6b = "nie wpieta";

        /// <summary>Recenzja 615a (2): prefiks PrisonerReleaseCampaignBehavior.OnMakePeaceEvent (zwolnienie jencow gry przy pokoju) - rozejm 615a z okupem krola
        /// PRZED zwolnieniem (inaczej krol wychodzi ApplyByPeace bez okupu, a nasz WarTruce.OnPeace widzi juz wolnego). Wpinane raz (EnsureHooks).</summary>
        internal static void EnsureHooks615(HarmonyLib.Harmony h)
        {
            try
            {
                var t = HarmonyLib.AccessTools.TypeByName("TaleWorlds.CampaignSystem.CampaignBehaviors.PrisonerReleaseCampaignBehavior");
                var m = t != null ? HarmonyLib.AccessTools.DeclaredMethod(t, "OnMakePeaceEvent") : null;
                if (m == null || m.GetParameters().Length < 2) _wH6b = "BRAK";
                else { h.Patch(m, prefix: new HarmonyLib.HarmonyMethod(typeof(WarTruce), nameof(ReleasePeacePrefix)) { priority = HarmonyLib.Priority.First }); _wH6b = "TAK"; }
            }
            catch (Exception e) { _wH6b = "BLAD (" + e.GetType().Name + ")"; Stumble("EnsureHooks.H6b", e); }
            CaptiveKing598.EnsureEscapeHooks(h);   // 615b: krol czekajacy na warunki nie ucieka (prefiksy ucieczek gry)
        }

        /// <summary>H6b: pokoj pary spoza 330 z krolem 615a w niewoli - OnPeace615 teraz (okup, MarkDone); pozniejsze WarTruce.OnPeace nie znajdzie juz sprawy. Nie rzuca, zawsze przepuszcza.</summary>
        public static void ReleasePeacePrefix(object __0, object __1)
        {
            try
            {
                var a = __0 as IFaction; var b = __1 as IFaction;
                if (a == null || b == null || IsPair(a, b)) return;
                OnPeace615(a, b);
            }
            catch (Exception e) { Stumble("ReleasePeacePrefix", e); }
        }

        /// <summary>CrashScribe T9 (odbicie): czy Armoury trzyma albo zaraz zawrze rozejm 615a tej pary (rozejm trwa albo otwarta sprawa krola przed warunkami,
        /// klucz TAK, gracz nie rzadzi strona). Tylko wtedy T9 nie zeruje reparacji. Watek glowny. Nie rzuca.</summary>
        internal static bool CaseForT9(Kingdom a, Kingdom b)
        {
            try
            {
                if (a == null || b == null || !AllOn || IsPair(a, b) || Prologue.RulesRealm(a) || Prologue.RulesRealm(b)) return false;
                int to;
                if (PairHolds615(a, b, out to)) return true;
                Hero king; Kingdom loser, winner; bool x2;
                return CaptiveKing598.OpenKing615(a, b, out king, out loser, out winner, out x2);
            }
            catch { return false; }
        }
    }

    /// <summary>615a: strony wpisu wojny ROT (pola prywatne Prologue.Wars).</summary>
    internal static partial class Prologue
    {
        internal static bool WarSides615(object war, out IFaction a, out IFaction b)
        {
            a = null; b = null;
            try
            {
                if (war == null || !RotWarsReady()) return false;
                a = WF1(war); b = WF2(war);
                return a != null && b != null;
            }
            catch { return false; }
        }
    }
}
