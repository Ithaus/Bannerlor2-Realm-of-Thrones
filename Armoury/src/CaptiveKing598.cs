using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Armoury
{
    /// <summary>
    /// 598 - KROL W NIEWOLI KONCZY WOJNE (Jeff 16.11: "jesli ktos schwyta np. krola Robba Starka to koniec wojny, zmeczenie wojna jest 100 dla np. Polnocy i musza
    /// sie zgodzic na srogie warunki"; projekt docs/PROJEKT-594-KROL-NIE-JEZDZI-SAM.md 598; zgodnie z 330 sekcja H - korona nigdy nie kapituluje, staly pokoj
    /// tylko z Branem / Jonem). Klucz CaptiveKingEndsWar598.
    /// POJMANIE (HeroPrisonerTaken, rejestrowane po Ransom178): jeniec z krolestwa (nie najemnik), porywacz z krolestwa w wojnie z krolestwem jenca. Nie: bandyci
    /// (porywacz bez krolestwa), Nocna Straz, Wolni Ludzie, Inni, jency scen prologu (Prologue.HeldByScene / NedHeld - sprawdzane takze co dobe), gracz-jeniec.
    /// ROLA i skok zmeczenia Diplomacy (odbicie WarExhaustionManager.AddDivineWarExhaustion - ustawia wartosc, podajemy obecna + przyrost, najwyzej 100):
    ///  krol 100, nastepca (Ransom178.IsRulerOrHeir) +30, glowa rodu 5 + 2 x poziom rodu (najwyzej 15), dorosly lord rodu panujacego +10; ta sama osoba
    ///  ponownie w 84 dobach - polowa (Jump - czysta funkcja).
    /// SKUTEK: para Polnoc-korona pod 330 (WarTruce.PairLive) - wladca Polnocy u korony: prog K2k 330 (3 doby -> kapitulacja Polnocy, cesja, danina, zatrzask Z;
    ///  w F2 odlozone); wladca korony u Polnocy: WarTruce.KingRansomTruce (rozejm WarTruceDays z okupem krola, danina korony, zwrot twierdz Polnocy; bez kapitulacji,
    ///  bez stalego pokoju - sekcja H bez zmian). Pary z pokojem blokowanym przez 264 (CanonPeaceLock.Blocks - ROT wymusza wojne): bez skoku, okup krola x2
    ///  (Ransom178 AI-AI, RansomMult). Inne pary: zmeczenie 100 - pokoj pokonanego robi Diplomacy (ConsiderPeaceActions, warunki zwyciezcy).
    ///  Gracz rzadzi ktoras strona - tylko linia.
    /// OKUP CZEKA: krol (nie u gracza, nie para 264) - Ransom178.ConsiderPrefix nie wypuszcza go do 7 dob od pojmania (HoldRansom), az warunki wejda.
    /// UCIECZKA / UWOLNIENIE przed warunkami (HeroPrisonerReleased bez MarkDone, wojna trwa): polowa przyrostu wraca (zmeczenie w dol), krol - komunikat.
    /// 615b KROL CZEKAJACY NA WARUNKI NIE UCIEKA (Jeff 17.11 "tak rob wszystkie 5" - Stannis uciekl z druzyny gracza: gra 4%/dobe, PrisonerReleaseCampaignBehavior
    ///  DailyHeroTick): krol z otwarta sprawa (warunki nie weszly - czeka na okup / rozejm / kapitulacje 330), nadal jeniec, wojna pary trwa, trzymajacy w wojnie
    ///  z krolestwem krola, rod nie odmowil okupu (430), nie jeniec sceny prologu - losowa ucieczka gry wstrzymana: prefiksy DailyHeroTick (4%/dobe, w druzynie
    ///  i w lochu) i ApplyEscapeChanceToExceededPrisoners (nadmiar jencow druzyny). Odbicie sila (bitwa, 222), pokoj, okup, zmiana pana osady, rozwiazanie
    ///  druzyny, zdarzenia ROT i ucieczka z pomoca (wlamanie do lochu) - droga gry bez zmian. Po warunkach (Done), pokoju albo odmowie okupu - zasady gry.
    ///  Ta sama regula dla jenca gracza i AI. Klucz CaptiveKingNoEscape (z CaptiveKingEndsWar598). Linia doby "ucieczek wstrzymanych".
    /// Zapis "arm_598" (otwarte sprawy i doby ostatnich pojman). Linie "598 jeniec ...". Bledy: licznik potkniec, nie rzuca.
    /// </summary>
    internal static class CaptiveKing598
    {
        internal const string Tag = "598 jeniec ";
        internal const string SaveKey = "arm_598";
        internal const int RoleNone = 0, RoleKing = 1, RoleHeir = 2, RoleHead = 3, RoleKin = 4;
        internal const int RepeatDays = 84, HoldDays = 7;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static bool On { get { var s = Settings.Current; return s != null && s.CaptiveKingEndsWar598; } }
        private static bool LogOn { get { var s = Settings.Current; return s != null && s.LogEnabled; } }
        private static int Today { get { return (int)CampaignTime.Now.ToDays; } }

        private sealed class Rec
        {
            public string Hero = "", K = "", Cap = "";
            public int Role, Day, Applied;   // Applied - przyrost naprawde dodany (po przycieciu do 100)
            public bool Done, Dbl;           // Done - warunki weszly (bez cofania); Dbl - para 264: okup krola x2, bez skoku
            public bool Paying;              // recenzja 598: okup krola w toku (KingRansomTruce) - uwolnienie z okupu nie zamyka sprawy, decyduje wynik rozejmu
            public bool T615, X2;            // 615a: krol pary spoza 330 / 264 - rozejm z okupem i warunkami (WarTruce.KingTruce615) zamiast skoku zmeczenia; X2 - ROT wymusza wojne (okup x2)
        }

        private static readonly Dictionary<string, Rec> _open = new Dictionary<string, Rec>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int> _last = new Dictionary<string, int>(StringComparer.Ordinal);   // id -> doba ostatniego skoku (powtorka 84 d)
        private static int _stumbles, _dTaken, _dKings, _dBack, _dDone, _importBad;

        internal static void Reset()
        {
            _open.Clear(); _last.Clear(); _stumbles = 0; _dTaken = _dKings = _dBack = _dDone = 0; _importBad = 0;
            _dEscHeld = _sEscHeld = 0; _dEscWho.Clear();   // 615b
            WarTruce.Reset615();
        }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 5) { try { Log.Error("CaptiveKing598." + where + " (potkniecie " + _stumbles + ")", e); } catch { } }
        }

        private static void Info(string text) { try { if (LogOn) Log.Info(Tag.TrimEnd() + ": dzien " + Today + " | " + text); } catch { } }

        private static string Name(object o)
        {
            try
            {
                var h = o as Hero; if (h != null) return h.Name != null ? h.Name.ToString() : h.StringId;
                var f = o as IFaction; if (f != null) return f.Name != null ? f.Name.ToString() : f.StringId;
            }
            catch { }
            return "-";
        }

        internal static string RoleName(int r) { return r == RoleKing ? "krol" : r == RoleHeir ? "nastepca" : r == RoleHead ? "glowa rodu" : r == RoleKin ? "rod panujacy" : "-"; }

        // ---------------------------------------------------------------- czyste reguly (autotest)

        /// <summary>Przyrost zmeczenia wedlug roli: krol 100, nastepca 30, glowa rodu 5 + 2 x poziom (5..15), rod panujacy 10; powtorka w 84 d - polowa. Czysta funkcja.</summary>
        internal static int Jump(int role, int clanTier, bool repeat)
        {
            int v = role == RoleKing ? 100 : role == RoleHeir ? 30 : role == RoleHead ? Math.Max(5, Math.Min(15, 5 + 2 * Math.Max(0, clanTier))) : role == RoleKin ? 10 : 0;
            return repeat ? v / 2 : v;
        }

        /// <summary>Wartosc po skoku (najwyzej 100; brak Diplomacy - before &lt; 0 - bez zmiany). Czysta funkcja.</summary>
        internal static float After(float before, int jump) { return before < 0f ? before : Math.Min(100f, before + Math.Max(0, jump)); }

        /// <summary>Wartosc po ucieczce przed warunkami: polowa przyrostu wraca (nie ponizej 0). Czysta funkcja.</summary>
        internal static float Back(float now, int applied) { return now < 0f ? now : Math.Max(0f, now - applied / 2f); }

        /// <summary>Recenzja 598: skok w parze 330 (Polnoc-korona) - tylko krol i nastepca (glowa rodu / rod panujacy maja zwykle zmeczenie Diplomacy, inaczej
        /// dziesiatki pojman lordow lamalyby rytm rozejmow 330); faza F1 (wesele w toku) i F2 (Polnoc walczy po Krwawych Godach) - zaden skok (warunki i tak odlozone,
        /// ROT sam uwalnia Robba w zadaniu wesela). Czysta funkcja.</summary>
        internal static bool PairJumps(int role, int phase330) { return (role == RoleKing || role == RoleHeir) && phase330 != 1 && phase330 != 2; }

        /// <summary>Recenzja 598: komunikat gracza po wyjsciu krola przed warunkami: 1 - ucieczka / odbity w bitwie ("escaped"), 2 - wykupiony ("ransomed"),
        /// 0 - bez komunikatu (inne). Czysta funkcja.</summary>
        internal static int FreeMsg(EndCaptivityDetail d)
        {
            return d == EndCaptivityDetail.ReleasedAfterEscape || d == EndCaptivityDetail.ReleasedAfterBattle ? 1 : d == EndCaptivityDetail.Ransom ? 2 : 0;
        }

        // ---------------------------------------------------------------- rola i wyjatki

        /// <summary>Rola jenca w jego krolestwie (k - krolestwo); RoleNone - nie liczy sie. Watek glowny.</summary>
        internal static int RoleOf(Hero h, out Kingdom k)
        {
            k = null;
            if (h == null || !h.IsAlive || h == Hero.MainHero || h.Clan == null || h.IsChild) return RoleNone;
            var c = h.Clan;
            if (c.IsBanditFaction || c.IsUnderMercenaryService || c == Clan.PlayerClan) return RoleNone;
            k = c.Kingdom;
            if (k == null || k.IsEliminated) return RoleNone;
            if (k.Leader == h) return RoleKing;
            if (Ransom178.IsRulerOrHeir(h)) return RoleHeir;
            if (c.Leader == h) return RoleHead;
            if (c == k.RulingClan && h.IsLord) return RoleKin;
            return RoleNone;
        }

        private static bool OutsideRealms(IFaction f) { return f == null || CrownGifts.IsWatch(f) || CrownGifts.IsFreeFolk(f); }

        /// <summary>Jeniec sceny prologu (Ned, wiersze scen) - nie liczy sie.</summary>
        internal static bool SceneHeld(Hero h)
        {
            try { return h != null && (Prologue.HeldByScene(h) != null || Prologue.NedHeld(h) || Prologue.NedInDungeon(h)); } catch { return false; }
        }

        /// <summary>Powod braku skutku (null - liczy sie): porywacz, wojna, Straz, Wolni Ludzie, Inni, scena prologu.</summary>
        private static string WhyNot(Hero h, Kingdom k, PartyBase captor, out Kingdom capK)
        {
            capK = captor != null ? captor.MapFaction as Kingdom : null;
            if (capK == null) return "porywacz bez krolestwa (bandyci, rod bez krolestwa)";
            if (capK == k) return "porywacz z tego samego krolestwa";
            if (OutsideRealms(k) || OutsideRealms(capK)) return "Nocna Straz / Wolni Ludzie";
            try { if (ClanIncomeBook.IsUndeadClan(h.Clan) || (captor.MobileParty != null && Undead.Party(captor.MobileParty))) return "Inni"; } catch { }
            if (!k.IsAtWarWith(capK)) return "krolestwa nie w wojnie";
            if (SceneHeld(h)) return "jeniec sceny prologu";
            return null;
        }

        // ---------------------------------------------------------------- zmeczenie Diplomacy (odbicie)
        private static bool _wemTried;
        private static PropertyInfo _wemInst;
        private static MethodInfo _wemAdd;

        /// <summary>Diplomacy AddDivineWarExhaustion(k1, k2, cel) - zmeczenie k1 w wojnie z k2 ustawione na cel. false - brak Diplomacy / blad.</summary>
        private static bool SetExh(Kingdom k1, Kingdom k2, float target)
        {
            try
            {
                if (!_wemTried)
                {
                    _wemTried = true;
                    var t = AccessTools.TypeByName("Diplomacy.WarExhaustion.WarExhaustionManager");
                    if (t != null) { _wemInst = AccessTools.Property(t, "Instance"); _wemAdd = AccessTools.Method(t, "AddDivineWarExhaustion", new[] { typeof(Kingdom), typeof(Kingdom), typeof(int) }); }
                }
                if (_wemInst == null || _wemAdd == null) return false;
                var inst = _wemInst.GetValue(null, null);
                if (inst == null) return false;
                _wemAdd.Invoke(inst, new object[] { k1, k2, (int)Math.Round(Math.Max(0f, Math.Min(100f, target))) });
                return true;
            }
            catch (Exception e) { Stumble("SetExh", e); return false; }
        }

        // ---------------------------------------------------------------- zdarzenia

        internal static void RegisterEvents(CampaignBehaviorBase owner)
        {
            CampaignEvents.HeroPrisonerTaken.AddNonSerializedListener(owner, OnTaken);
            CampaignEvents.HeroPrisonerReleased.AddNonSerializedListener(owner, OnReleased);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(owner, Daily);
        }

        private static void OnTaken(PartyBase captor, Hero h)
        {
            try
            {
                if (!On || h == null) return;
                Kingdom k;
                int role = RoleOf(h, out k);
                if (role == RoleNone) return;
                Kingdom capK;
                string why = WhyNot(h, k, captor, out capK);
                string who = Name(h) + " (" + RoleName(role) + ") " + Name(k) + " u " + (captor != null && captor.LeaderHero != null ? Name(captor.LeaderHero) + " / " : "") + Name(capK ?? (object)(captor != null ? captor.MapFaction : null));
                if (why != null) { if (role == RoleKing) Info(who + ": bez skutku (" + why + ")."); return; }
                _dTaken++; if (role == RoleKing) _dKings++;
                if (Prologue.RulesRealm(k) || Prologue.RulesRealm(capK)) { Info(who + ": zmeczenie bez zmian, skutek=tylko log (gracz rzadzi strona)."); return; }
                var r = new Rec { Hero = h.StringId, K = k.StringId, Cap = capK.StringId, Role = role, Day = Today };
                bool pair = WarTruce.IsPair(k, capK) && WarTruce.PairLive;
                if (!pair && CanonPeaceLock.Blocks(k, capK))
                {
                    r.Dbl = role == RoleKing;
                    if (r.Dbl) _open[h.StringId] = r;
                    Info(who + ": zmeczenie bez zmian, skutek=" + (r.Dbl ? "okup krola x2" : "tylko log") + " (pokoj pary wymuszony przez ROT / 264).");
                    return;
                }
                if (!pair && !WarTruce.IsPair(k, capK) && role == RoleKing && WarTruce.AllOn)   // recenzja 615a: para 330 bez PairLive - stara droga 598 (KingTruce615 jej nie bierze)
                {
                    // 615a: krol dowolnego krolestwa (poza 330 i 264) - rozejm z okupem krola, danina i zwrotem twierdz zwyciezcy (WarTruce.KingTruce615 w dobie),
                    // bez skoku zmeczenia i bez pustego pokoju Diplomacy; ROT nie wymusza tej wojny przez czas rozejmu
                    bool x2 = false;
                    try { x2 = Prologue.RotWarForced(k, capK); } catch { }
                    r.T615 = true; r.X2 = x2;
                    _open[h.StringId] = r;
                    var hold = Ransom178.HolderOf(h);
                    Info(who + ": zmeczenie bez zmian, skutek=615a rozejm " + WarTruce.TruceDays + " d + okup krola" + (x2 ? " x2 (ROT wymusza te wojne)" : "") + " + danina + zwrot twierdz "
                         + Name(capK) + (hold == Clan.PlayerClan ? " - jeniec gracza: " + HoldDays + " d na warunki gracza (366 / okup gry = rozejm bez drugiego okupu), potem rozejm z okupem do gracza" : " - w nastepnej dobie, okup czeka do " + HoldDays + " d") + ".");
                    string by = Name(captor != null && captor.LeaderHero != null ? (object)captor.LeaderHero : capK);
                    try
                    {
                        if (hold == Clan.PlayerClan) Log.Player(Name(h) + " is your prisoner. Set your terms within " + HoldDays + " days; after that " + Name(k) + " pays you a king's ransom and buys a truce from " + Name(capK) + ".", true);
                        else Log.Player(Name(h) + " has been taken captive by " + by + ". " + Name(k) + " must buy a truce and pay a king's ransom.", true);
                    }
                    catch { }
                    return;
                }
                if (!pair && role != RoleKing && !WarTruce.IsPair(k, capK) && WarTruce.AllOn)
                {
                    // recenzja 615a (6): nastepca / glowa rodu w wojnie, ktora ROT wymusza - skok zmeczenia dalby pusty pokoj Diplomacy, ktory ROT zrywa w tej samej sekundzie
                    bool forced = false;
                    try { forced = Prologue.RotWarForced(k, capK); } catch { }
                    if (forced) { Info(who + ": zmeczenie bez zmian, skutek=tylko log (ROT wymusza te wojne - pokoj z wyczerpania zostalby zerwany od razu; warunki daje tylko pojmany krol, 615a)."); return; }
                }
                if (pair)
                {
                    string pw; int ph = CanonPeaceLock.Phase330(k, capK, out pw);
                    if (!PairJumps(role, ph))
                    {
                        Info(who + ": zmeczenie bez zmian, skutek=tylko log (" + (ph == 1 || ph == 2 ? "faza 330 F" + ph + " - warunki odlozone" : "para 330: skok tylko krol / nastepca") + ").");
                        return;
                    }
                }
                int last;
                bool repeat = _last.TryGetValue(h.StringId, out last) && Today - last < RepeatDays;
                int jump = Jump(role, h.Clan != null ? h.Clan.Tier : 0, repeat);
                float before = WarTruce.Exh(k, capK), after = After(before, jump);
                bool set = before >= 0f && after > before && SetExh(k, capK, after);
                float now = set ? WarTruce.Exh(k, capK) : before;
                r.Applied = set ? (int)Math.Round(Math.Max(0f, now - before)) : 0;
                _last[h.StringId] = Today;
                _open[h.StringId] = r;
                string eff;
                if (pair && k.StringId == WarTruce.NorthId) eff = "K2k za " + WarTruce.K2kDays + " d";
                else if (pair) eff = "rozejm " + WarTruce.TruceDays + " d okup " + Ransom178.PriceFor(h);
                else eff = role == RoleKing ? "pokoj Diplomacy (warunki zwyciezcy)" : "zmeczenie (Diplomacy)";
                Info(who + ": zmeczenie " + F(before) + "->" + F(now) + (repeat ? " (powtorka w " + RepeatDays + " d - polowa)" : "") + (before < 0f ? " (brak Diplomacy)" : "")
                     + ", skutek=" + eff + (role == RoleKing ? ", okup czeka do " + HoldDays + " d" : "") + ".");
                if (role == RoleKing)
                {
                    try { Log.Player(Name(h) + " has been taken captive by " + Name(captor != null && captor.LeaderHero != null ? (object)captor.LeaderHero : capK) + ". " + Name(k) + " is broken by the loss of its king.", true); } catch { }
                }
            }
            catch (Exception e) { Stumble("OnTaken", e); }
        }

        private static string F(float v) { return v < 0f ? "?" : v.ToString("0", Inv); }

        private static void OnReleased(Hero h, PartyBase party, IFaction f, EndCaptivityDetail d, bool show)
        {
            try
            {
                Rec r;
                if (h == null || h.StringId == null || !_open.TryGetValue(h.StringId, out r)) return;
                if (r.Paying) return;   // okup rozejmu korony w toku - wynik ustala KingRansomTruce (MarkDone / Unpay)
                if (r.T615 && !r.Done && r.Role == RoleKing && d == EndCaptivityDetail.ReleasedAfterPeace)
                {
                    // recenzja 615a (2): pokoj z zewnatrz - gra zwalnia jencow (PrisonerReleaseCampaignBehavior) przed naszym WarTruce.OnPeace; sprawa zostaje dla OnPeace615
                    // (zwykle juz obsluzone prefiksem H6b przed zwolnieniem - wtedy Done); Daily zamknie, gdy nic nie przyjdzie
                    Info(Name(h) + " (krol): wolny po pokoju przed warunkami 615a - sprawa czeka na rozejm pokoju (OnPeace615).");
                    return;
                }
                if (r.T615 && !r.Done && r.Role == RoleKing && d == EndCaptivityDetail.Ransom) { Paid615(h, r, party); return; }
                _open.Remove(h.StringId);
                if (r.Done || d == EndCaptivityDetail.Death) return;
                if (r.T615 && r.Role == RoleKing && d == EndCaptivityDetail.ReleasedAfterEscape) { try { Log.Player(Name(h) + " has escaped captivity - " + Name(Prologue.KingdomById(r.K)) + " fights on.", false); } catch { } }
                if (r.Dbl || r.Applied <= 0) { Info(Name(h) + " (" + RoleName(r.Role) + ") wolny (" + d + ") - sprawa zamknieta, skoku nie bylo" + (r.Dbl ? " (para 264, okup x2)" : "") + "."); return; }
                var k = Prologue.KingdomById(r.K); var cap = Prologue.KingdomById(r.Cap);
                if (d == EndCaptivityDetail.ReleasedAfterPeace || k == null || cap == null || !k.IsAtWarWith(cap)) { _dDone++; Info(Name(h) + " (" + RoleName(r.Role) + ") wolny po pokoju - warunki wedlug pokoju, zmeczenie zostaje."); return; }
                Back598(h, r, k, cap, d == EndCaptivityDetail.ReleasedAfterEscape ? "ucieczka" : d == EndCaptivityDetail.ReleasedAfterBattle ? "odbity w bitwie" : d == EndCaptivityDetail.Ransom ? "wykupiony" : "uwolniony (" + d + ")", FreeMsg(d));
            }
            catch (Exception e) { Stumble("OnReleased", e); }
        }

        /// <summary>Wolny przed warunkami: polowa przyrostu wraca; krol - komunikat. Wojna trwa.</summary>
        private static void Back598(Hero h, Rec r, Kingdom k, Kingdom cap, string how, int msg)
        {
            _dBack++;
            float before = WarTruce.Exh(k, cap), after = Back(before, r.Applied);
            bool set = r.Applied > 0 && before >= 0f && after < before && SetExh(k, cap, after);
            Info(Name(h) + " (" + RoleName(r.Role) + ") " + Name(k) + " wolny przed warunkami (" + how + "): zmeczenie " + F(before) + "->" + F(set ? WarTruce.Exh(k, cap) : before)
                 + " (polowa skoku " + r.Applied + " wraca), skutek=brak - wojna trwa.");
            if (r.Role == RoleKing && msg == 1) { try { Log.Player(Name(h) + " has escaped captivity - " + Name(k) + " fights on.", false); } catch { } }
            else if (r.Role == RoleKing && msg == 2) { try { Log.Player(Name(h) + " has been ransomed - " + Name(k) + " fights on.", false); } catch { } }
        }

        /// <summary>Warunki weszly (kapitulacja K2k, rozejm z okupem) - bez cofania przy uwolnieniu.</summary>
        internal static void MarkDone(Hero h, string what)
        {
            try
            {
                Rec r;
                if (h == null || h.StringId == null || !_open.TryGetValue(h.StringId, out r) || r.Done) return;
                r.Done = true; r.Paying = false; _dDone++;
                Info(Name(h) + " (" + RoleName(r.Role) + "): warunki weszly - " + what + ".");
            }
            catch (Exception e) { Stumble("MarkDone", e); }
        }

        /// <summary>Recenzja 598: okup rozejmu korony w toku (uwolnienie z okupu nie zamyka sprawy).</summary>
        internal static void BeginPay(Hero h) { Rec r; if (h != null && h.StringId != null && _open.TryGetValue(h.StringId, out r)) r.Paying = true; }

        /// <summary>Recenzja 598: rozejm korony nie wszedl - krol wolny (po okupie): polowa skoku wraca, sprawa zamknieta; krol w niewoli: sprawa dalej otwarta.</summary>
        internal static void Unpay(Hero h, Kingdom k, Kingdom cap)
        {
            try
            {
                Rec r;
                if (h == null || h.StringId == null || !_open.TryGetValue(h.StringId, out r)) return;
                r.Paying = false;
                if (r.Done || h.IsPrisoner) return;
                _open.Remove(h.StringId);
                if (k != null && cap != null && k.IsAtWarWith(cap) && r.Applied > 0) Back598(h, r, k, cap, "wykupiony, rozejm nie wszedl", 2);
            }
            catch (Exception e) { Stumble("Unpay", e); }
        }

        internal static bool IsDone(Hero h) { Rec r; return h != null && h.StringId != null && _open.TryGetValue(h.StringId, out r) && r.Done; }

        /// <summary>615e (CanonWarWatch, tylko odczyt): sprawa 598 bohatera - "brak" albo rola, porywacz, doba, stan. Nie rzuca.</summary>
        internal static string WatchCase(Hero h)
        {
            try
            {
                Rec r;
                if (h == null || h.StringId == null || !_open.TryGetValue(h.StringId, out r) || r == null) return "brak";
                return RoleName(r.Role) + " u " + WarTruce.KName615(r.Cap) + " od d." + r.Day + (r.Done ? ", warunki weszly" : ", warunki czekaja") + (r.Paying ? ", okup w toku" : "")
                       + (r.T615 ? ", droga 615a" + (r.X2 ? " x2 (ROT wymusza)" : "") : "") + (r.Dbl ? ", para 264 okup x2" : "");
            }
            catch { return "?"; }
        }

        /// <summary>615a: otwarta sprawa krola tej pary przed warunkami (pokoj z zewnatrz - WarTruce.OnPeace615). Watek glowny.</summary>
        internal static bool OpenKing615(Kingdom a, Kingdom b, out Hero king, out Kingdom loser, out Kingdom winner, out bool x2)
        {
            king = null; loser = winner = null; x2 = false;
            try
            {
                if (!On || a == null || b == null) return false;
                foreach (var r in _open.Values)
                {
                    if (!r.T615 || r.Done || r.Role != RoleKing) continue;
                    bool ab = r.K == a.StringId && r.Cap == b.StringId, ba = r.K == b.StringId && r.Cap == a.StringId;
                    if (!ab && !ba) continue;
                    var h = Hero.Find(r.Hero);
                    if (h == null || !h.IsAlive || h.Clan == Clan.PlayerClan) continue;
                    king = h; loser = ab ? a : b; winner = ab ? b : a; x2 = r.X2;   // recenzja 615a (1): takze jeniec gracza-wasala - pokoj gry i tak go zwalnia, okup idzie do gracza (KingRansom598 -> Execute)
                    return true;
                }
            }
            catch (Exception e) { Stumble("OpenKing615", e); }
            return false;
        }

        /// <summary>615a doba: krol w niewoli zwyciezcy, wojna trwa, nie jeniec gracza, gracz nie rzadzi strona - rozejm z warunkami (WarTruce.KingTruce615).</summary>
        private static void Terms615(Hero h, Rec r)
        {
            var k = Prologue.KingdomById(r.K); var cap = Prologue.KingdomById(r.Cap);
            if (k == null || cap == null || k.IsEliminated || cap.IsEliminated || !k.IsAtWarWith(cap)) return;   // dalej: "wojna skonczona" nizej
            var p = h.PartyBelongedToAsPrisoner;
            if (p == null || p.MapFaction != cap) { Info(Name(h) + " (krol): 615a - jeniec juz nie u " + Name(cap) + " (" + (p != null ? Name(p.MapFaction) : "-") + "), warunki czekaja."); return; }
            if (h.Clan == Clan.PlayerClan) return;
            if (Prologue.RulesRealm(k) || Prologue.RulesRealm(cap)) return;
            if (!WarTruce.AllOn) return;
            bool player = Ransom178.HolderOf(h) == Clan.PlayerClan;
            if (player)
            {
                // recenzja 615a (1, Stannis u Jeffa): jeniec gracza-wasala - HoldDays na warunki gracza (366 / okup gry -> Paid615), potem ta sama droga co AI, okup do gracza
                if (Today - r.Day < HoldDays || CaptiveTerms.Pending(h)) return;
                Info(Name(h) + " (krol): jeniec gracza " + (Today - r.Day) + " d bez warunkow gracza - " + Name(k) + " kupuje rozejm, okup do gracza.");
            }
            WarTruce.KingTruce615(k, cap, h, r.X2, player ? "doba 598 (jeniec gracza po " + HoldDays + " d)" : "doba 598");
        }

        /// <summary>Recenzja 615a (1): krol 615a wykupiony przed warunkami (366 gracza, okup gry, okup AI po HoldDays) - okup juz zaplacony: rozejm z danina i zwrotem
        /// twierdz bez drugiego okupu. Wojna skonczona / gracz rzadzi strona / klucz NIE - sprawa zamknieta. Wolajacy (OnReleased) lapie wyjatki.</summary>
        private static void Paid615(Hero h, Rec r, PartyBase from)
        {
            var k = Prologue.KingdomById(r.K); var cap = Prologue.KingdomById(r.Cap);
            string by = from != null && from.LeaderHero != null ? Name(from.LeaderHero) : from != null ? Name(from.MapFaction) : "-";
            if (k == null || cap == null || k.IsEliminated || cap.IsEliminated || !k.IsAtWarWith(cap) || !WarTruce.AllOn || h.Clan == Clan.PlayerClan
                || Prologue.RulesRealm(k) || Prologue.RulesRealm(cap))
            {
                _open.Remove(h.StringId);
                Info(Name(h) + " (krol): wykupiony (" + by + ") przed warunkami 615a - bez rozejmu (wojna skonczona / gracz rzadzi strona / klucz NIE), sprawa zamknieta.");
                return;
            }
            bool ok = WarTruce.KingTruce615(k, cap, h, r.X2, "okup zaplacony (" + by + ")", true);
            _open.Remove(h.StringId);
            if (!ok) { try { Log.Player(Name(h) + " has been ransomed - " + Name(k) + " fights on.", false); } catch { } }
        }

        /// <summary>Ransom178.ConsiderPrefix: okup krola czeka (najwyzej 7 dob od pojmania), az warunki 598 wejda. Nie u gracza, nie para 264 (tam okup x2 od razu).</summary>
        internal static bool HoldRansom(Hero h)
        {
            try
            {
                Rec r;
                if (!On || h == null || h.StringId == null || !_open.TryGetValue(h.StringId, out r)) return false;
                if (r.Role != RoleKing || r.Done || (r.Dbl && !r.T615) || Today - r.Day >= HoldDays) return false;
                var holder = Ransom178.HolderOf(h);
                return holder != Clan.PlayerClan && h.Clan != Clan.PlayerClan;
            }
            catch (Exception e) { Stumble("HoldRansom", e); return false; }
        }

        /// <summary>Ransom178 AI-AI: mnoznik okupu - krol pary, ktorej pokoj blokuje ROT / 264: x2; inaczej 1.</summary>
        internal static double RansomMult(Hero h)
        {
            try
            {
                Rec r;
                if (!On || h == null || h.StringId == null || !_open.TryGetValue(h.StringId, out r) || r.Done || !(r.T615 ? r.X2 : r.Dbl)) return 1.0;
                Info(Name(h) + " (krol): okup x2 (" + (r.T615 ? "615a: ROT wymusza te wojne, warunki nie weszly" : "pokoj pary wymuszony przez ROT / 264") + ").");
                return 2.0;
            }
            catch (Exception e) { Stumble("RansomMult", e); return 1.0; }
        }

        /// <summary>Krol liczy sie dla 330 K2k / rozejmu z okupem: klucz i nie jeniec sceny prologu.</summary>
        internal static bool Counts(Hero h) { return On && h != null && !SceneHeld(h); }

        // ---------------------------------------------------------------- 615b: krol czekajacy na warunki nie ucieka

        private static int _dEscHeld, _sEscHeld;
        private static readonly Dictionary<string, int> _dEscWho = new Dictionary<string, int>(StringComparer.Ordinal);   // id krola -> wstrzymane losowania doby
        internal static string EscWire = "nie wpieta";   // latki raz na proces - nie zerowane w Reset

        /// <summary>615b czynne: klucz CaptiveKingNoEscape i klucz 598.</summary>
        internal static bool NoEscapeOn { get { var s = Settings.Current; return s != null && s.CaptiveKingNoEscape && s.CaptiveKingEndsWar598; } }

        /// <summary>615b: ucieczka wstrzymana - otwarta sprawa krola, warunki nie weszly, jeniec, wojna pary trwa, trzymajacy w wojnie z krolestwem krola, rod nie
        /// odmowil okupu (430), nie jeniec sceny prologu, warunki da sie jeszcze rozstrzygnac (settle - SettleRule). Czysta funkcja.</summary>
        internal static bool HoldRule(bool open, int role, bool done, bool prisoner, bool atWar, bool holderAtWar, bool refused, bool scene, bool settle)
        {
            return open && role == RoleKing && !done && prisoner && atWar && holderAtWar && !refused && !scene && settle;
        }

        /// <summary>Recenzja 615b (R1, R2-1): czy warunki tej sprawy jeszcze przyjda. Pierwsze HoldDays dob - zawsze (okup AI czeka tyle samo - HoldRansom). Dalej tylko sprawa
        /// 615a, ktora Terms615 naprawde rozstrzyga (klucz 615a TAK, krol u krolestwa zwyciezcy, gracz nie rzadzi strona). Zawsze najwyzej HoldDays + WarTruceDays od pojmania
        /// (rozejm odrzucany co dobe przez inny mod, Unpay - nie trzymac bez konca). Para 264 / 330 / stara droga Diplomacy / trzecie krolestwo: najwyzej HoldDays. Czysta funkcja.</summary>
        internal static bool SettleRule(int days, int truceDays, bool t615, bool allOn, bool atCap, bool playerRules)
        {
            if (days >= HoldDays + Math.Max(0, truceDays)) return false;
            if (days < HoldDays) return true;
            return t615 && allOn && atCap && !playerRules;
        }

        /// <summary>615b: czy losowa ucieczka tego jenca jest teraz wstrzymana. Tylko odczyt (bez rzutow i zmian stanu). Watek glowny. Nie rzuca.</summary>
        internal static bool KeepFromEscape(Hero h)
        {
            try
            {
                Rec r;
                if (_open.Count == 0 || h == null || h.StringId == null || !NoEscapeOn || !_open.TryGetValue(h.StringId, out r)) return false;
                if (r.Role != RoleKing || r.Done || !h.IsPrisoner) return false;
                var k = Prologue.KingdomById(r.K); var cap = Prologue.KingdomById(r.Cap);
                bool atWar = k != null && cap != null && !k.IsEliminated && !cap.IsEliminated && k.IsAtWarWith(cap);
                var p = h.PartyBelongedToAsPrisoner;
                var pf = p != null ? p.MapFaction : null;
                bool holderAtWar = pf != null && k != null && pf.IsAtWarWith(k);
                bool settle = SettleRule(Today - r.Day, WarTruce.TruceDays, r.T615, WarTruce.AllOn, pf != null && cap != null && pf == cap,
                                         (k != null && Prologue.RulesRealm(k)) || (cap != null && Prologue.RulesRealm(cap)));
                return HoldRule(true, r.Role, r.Done, h.IsPrisoner, atWar, holderAtWar, RansomHouse430.RefusedNow(h), SceneHeld(h), settle);
            }
            catch (Exception e) { Stumble("KeepFromEscape", e); return false; }
        }

        private static void NoteHeld(Hero h)
        {
            try { _dEscHeld++; _sEscHeld++; int n; _dEscWho.TryGetValue(h.StringId, out n); _dEscWho[h.StringId] = n + 1; } catch { }
        }

        /// <summary>615b: prefiks PrisonerReleaseCampaignBehavior.DailyHeroTick(Hero) - losowanie ucieczki (4%/dobe, w druzynie i w lochu) krola czekajacego na
        /// warunki pominiete. Bez otwartych spraw - jedno porownanie. Nie rzuca.</summary>
        public static bool DailyEscapePre(Hero __0)
        {
            if (_open.Count == 0 || !KeepFromEscape(__0)) return true;
            NoteHeld(__0);
            return false;
        }

        /// <summary>615b: prefiks PrisonerReleaseCampaignBehavior.ApplyEscapeChanceToExceededPrisoners(CharacterObject, MobileParty) - nadmiar jencow druzyny:
        /// krol czekajacy na warunki nie ucieka (szeregowi jak w grze). Nie rzuca.</summary>
        public static bool OverLimitEscapePre(CharacterObject __0)
        {
            if (_open.Count == 0 || __0 == null || !__0.IsHero) return true;
            var h = __0.HeroObject;
            if (!KeepFromEscape(h)) return true;
            NoteHeld(h);
            return false;
        }

        /// <summary>615b: raz na proces (WarTruce.EnsureHooks615). Wpinane zawsze - klucz czytany w prefiksach (NIE = przepuszczaja).</summary>
        internal static void EnsureEscapeHooks(Harmony h)
        {
            var miss = new List<string>();
            int ok = 0;
            try
            {
                var t = AccessTools.TypeByName("TaleWorlds.CampaignSystem.CampaignBehaviors.PrisonerReleaseCampaignBehavior");
                var m1 = t != null ? AccessTools.DeclaredMethod(t, "DailyHeroTick", new[] { typeof(Hero) }) : null;
                if (m1 != null) { h.Patch(m1, prefix: new HarmonyMethod(typeof(CaptiveKing598), nameof(DailyEscapePre)) { priority = Priority.First }); ok++; }
                else miss.Add("DailyHeroTick");
                var m2 = t != null ? AccessTools.DeclaredMethod(t, "ApplyEscapeChanceToExceededPrisoners") : null;
                var ps = m2 != null ? m2.GetParameters() : null;
                if (ps != null && ps.Length >= 1 && ps[0].ParameterType == typeof(CharacterObject))
                {
                    h.Patch(m2, prefix: new HarmonyMethod(typeof(CaptiveKing598), nameof(OverLimitEscapePre)) { priority = Priority.First }); ok++;
                }
                else miss.Add("ApplyEscapeChanceToExceededPrisoners");
                EscWire = ok == 2 ? "TAK" : ok + "/2 (BRAK " + string.Join(", ", miss.ToArray()) + ")";
            }
            catch (Exception e) { EscWire = "BLAD (" + e.GetType().Name + ", wpiete " + ok + "/2)"; Stumble("EnsureEscapeHooks", e); }
        }

        /// <summary>615b: odcinek linii doby.</summary>
        private static string EscText()
        {
            var sb = new StringBuilder(120);
            sb.Append(" | 615b ucieczek wstrzymanych ").Append(_dEscHeld);
            if (_dEscWho.Count > 0)
            {
                sb.Append(" (");
                bool first = true;
                foreach (var kv in _dEscWho) { if (!first) sb.Append(", "); first = false; sb.Append(Name(Hero.Find(kv.Key))).Append(" x").Append(kv.Value); }
                sb.Append(')');
            }
            sb.Append(", sesja ").Append(_sEscHeld).Append(", klucz ").Append(NoEscapeOn ? "TAK" : "NIE").Append(", latki ").Append(EscWire);
            return sb.ToString();
        }

        // ---------------------------------------------------------------- doba

        private static void Daily()
        {
            try
            {
                WarTruce.Daily615();   // 615a: rozejmy par po pojmaniu krola (koniec, zwroty, linia)
                if (_open.Count == 0 && _dTaken == 0 && _dBack == 0 && _dDone == 0 && _dEscHeld == 0) return;
                int day = Today, kings = 0;
                foreach (var id in new List<string>(_open.Keys))
                {
                    var r = _open[id];
                    var h = Hero.Find(id);
                    if (h == null || !h.IsAlive) { _open.Remove(id); continue; }
                    if (!h.IsPrisoner)
                    {
                        // wolny bez zdarzenia (inny mod) - jak uwolnienie
                        _open.Remove(id);
                        var k = Prologue.KingdomById(r.K); var cap = Prologue.KingdomById(r.Cap);
                        if (!r.Done && !r.Dbl && r.Applied > 0 && k != null && cap != null && k.IsAtWarWith(cap)) Back598(h, r, k, cap, "wolny bez zdarzenia", 0);
                        continue;
                    }
                    if (!r.Done && SceneHeld(h))
                    {
                        // recenzja 598: jeniec sceny prologu dopiero po pojmaniu - caly skok wraca (bez komunikatu)
                        _open.Remove(id);
                        var ks = Prologue.KingdomById(r.K); var cs = Prologue.KingdomById(r.Cap);
                        float b0 = ks != null && cs != null ? WarTruce.Exh(ks, cs) : -1f, b1 = b0;
                        if (r.Applied > 0 && b0 >= 0f && SetExh(ks, cs, Math.Max(0f, b0 - r.Applied))) b1 = WarTruce.Exh(ks, cs);
                        Info(Name(h) + ": jeniec sceny prologu - sprawa 598 zamknieta bez skutku, zmeczenie " + F(b0) + "->" + F(b1) + " (skok " + r.Applied + " cofniety).");
                        continue;
                    }
                    if (!r.Done && r.T615)
                    {
                        try { Terms615(h, r); } catch (Exception e) { Stumble("Terms615", e); }
                        if (!_open.ContainsKey(id)) continue;   // Unpay zamknal sprawe
                    }
                    if (!r.Done)
                    {
                        var k = Prologue.KingdomById(r.K); var cap = Prologue.KingdomById(r.Cap);
                        if (k == null || cap == null || k.IsEliminated || cap.IsEliminated || !k.IsAtWarWith(cap)) { r.Done = true; _dDone++; Info(Name(h) + " (" + RoleName(r.Role) + "): wojna skonczona - warunki wedlug pokoju."); }
                    }
                    if (r.Role == RoleKing) kings++;
                }
                foreach (var id in new List<string>(_last.Keys)) if (day - _last[id] >= RepeatDays) _last.Remove(id);
                Info("doba: pojmani " + _dTaken + " (krolow " + _dKings + "), wolni przed warunkami " + _dBack + ", warunki weszly " + _dDone + " | otwarte " + _open.Count + " (krolow " + kings + ")"
                     + " | klucz " + (On ? "TAK" : "NIE") + ", potkniecia " + _stumbles + EscText() + ".");
            }
            catch (Exception e) { Stumble("Daily", e); }
            _dTaken = _dKings = _dBack = _dDone = 0;
            _dEscHeld = 0; _dEscWho.Clear();
        }

        // ---------------------------------------------------------------- zapis

        internal static string Export()
        {
            var sb = new StringBuilder(200);
            sb.Append("v1|");
            bool first = true;
            foreach (var r in _open.Values)
            {
                if (!first) sb.Append(';'); first = false;
                sb.Append(r.Hero).Append(',').Append(r.K).Append(',').Append(r.Cap).Append(',').Append(r.Role).Append(',').Append(r.Day).Append(',').Append(r.Applied)
                  .Append(',').Append(r.Done ? 1 : 0).Append(',').Append(r.Dbl ? 1 : 0).Append(',').Append(r.T615 ? 1 : 0).Append(',').Append(r.X2 ? 1 : 0);   // pola 9-10: 615a
            }
            sb.Append('|');
            first = true;
            foreach (var kv in _last) { if (!first) sb.Append(';'); first = false; sb.Append(kv.Key).Append(',').Append(kv.Value); }
            sb.Append('|').Append(WarTruce.ExportPairs615()).Append('|').Append(WarTruce.ExportRet615());   // pola 4-5 (615a): rozejmy par, zwrot twierdz czeka
            return sb.ToString();
        }

        private static int I(string s, int def) { int v; return int.TryParse(s, NumberStyles.Integer, Inv, out v) ? v : def; }

        internal static void Import(string v)
        {
            _open.Clear(); _last.Clear(); WarTruce.Reset615();
            if (string.IsNullOrEmpty(v)) return;
            var f = v.Split('|');
            if (f.Length < 3 || f[0] != "v1") { _importBad++; return; }
            foreach (var x in f[1].Split(';'))
            {
                var p = x.Split(',');
                if (p.Length < 8 || p[0].Length == 0) { if (x.Length > 0) _importBad++; continue; }
                _open[p[0]] = new Rec { Hero = p[0], K = p[1], Cap = p[2], Role = I(p[3], 0), Day = I(p[4], 0), Applied = I(p[5], 0), Done = p[6] == "1", Dbl = p[7] == "1",
                                        T615 = p.Length >= 9 && p[8] == "1", X2 = p.Length >= 10 && p[9] == "1" };   // stary zapis bez pol 9-10 - jak dotad
            }
            foreach (var x in f[2].Split(';'))
            {
                var p = x.Split(',');
                if (p.Length < 2 || p[0].Length == 0) continue;
                _last[p[0]] = I(p[1], 0);
            }
            if (f.Length >= 4) WarTruce.ImportPairs615(f[3], f.Length >= 5 ? f[4] : "", ref _importBad);   // 615a; stary zapis bez pol - pusto
        }

        /// <summary>Autotest: liczba otwartych spraw (TE).</summary>
        internal static int OpenCount { get { return _open.Count; } }
    }

    /// <summary>598 w regulach 330: prog K2k Polnocy i rozejm korony z okupem krola (zwrot twierdz Polnocy).</summary>
    internal static partial class WarTruce
    {
        /// <summary>598: doby niewoli wladcy Polnocy u korony do kapitulacji (prog K2k).</summary>
        internal const int K2kDays = 3;
        private const int Return598MaxDays = 30;

        private static bool K2kOn { get { return CaptiveKing598.On; } }

        /// <summary>Para Polnoc-korona pod regula 330 teraz (klucz, kampania kanonu, klucz 264, oba krolestwa w grze).</summary>
        internal static bool PairLive { get { Kingdom n, c; return Live(out n, out c); } }

        /// <summary>598: wladca Polnocy w niewoli korony (nie jeniec sceny prologu).</summary>
        private static bool K2kHeld(Kingdom n, Kingdom c) { return LeaderHeldBy(n, c) && CaptiveKing598.Counts(n.Leader); }

        /// <summary>598: Polnoc czeka na kapitulacje K2k - zwykly rozejm ze zmeczenia nie wchodzi.</summary>
        private static bool K2kWaits(Kingdom n, Kingdom c) { return K2kOn && K2kHeld(n, c); }

        /// <summary>598: wladca korony w niewoli Polnocy, warunki jeszcze nie weszly, nie jeniec gracza (gracz decyduje o okupie - 366; linia).</summary>
        private static bool CrownKingHeld598(Kingdom n, Kingdom c)
        {
            if (!K2kOn || !LeaderHeldBy(c, n) || !CaptiveKing598.Counts(c.Leader) || CaptiveKing598.IsDone(c.Leader)) return false;
            if (Ransom178.HolderOf(c.Leader) == Clan.PlayerClan) { InfoOnce("598graczjeniec", "598: wladca korony w niewoli gracza - okup i warunki w rekach gracza (366), bez rozejmu 598."); return false; }
            return true;
        }

        /// <summary>598: korona kupuje rozejm - okup krola (Ransom178, skarbiec / dlug korony), krol wolny, rozejm TruceDays z danina korony (bez bramy 84 dob
        /// i karencji; F2 - nie), zwrot twierdz Polnocy. Bez kapitulacji i bez stalego pokoju (sekcja H). true - rozejm wszedl. Nie rzuca.</summary>
        internal static bool KingRansomTruce(Kingdom n, Kingdom c, string src)
        {
            try
            {
                var king = c.Leader;
                if (king == null) return false;
                if (PlayerRules(n, c)) { InfoOnce("598gracz", "598: wladca korony w niewoli Polnocy - gracz rzadzi strona, bez rozejmu 598 (tylko linia)."); return false; }
                string pw;
                int ph = CanonPeaceLock.Phase330(n, c, out pw);
                string why;
                int g = Gate(ph, n.IsAtWarWith(c), false, false, int.MaxValue, 0, Today, 0, true, out why);
                if (g != GateTruce) { InfoOnce("598odl", "598: rozejm z okupem krola odlozony (" + why + ", faza " + PhaseName(ph) + ")."); return false; }
                // recenzja 598: krol wolny tylko po zaplaconym okupie (cena > 0); bez okupu (178 wylaczone / porywacz nieznany / umowa odrzucona 430) rozejm bez okupu,
                // krol zostaje w niewoli (wyjdzie jak po pokoju - PeaceHold). Sprawa zamknieta (MarkDone) dopiero po rozejmie; rozejm nie wszedl - Unpay (krol wolny:
                // polowa skoku wraca, krol w niewoli: sprawa otwarta).
                string how;
                CaptiveKing598.BeginPay(king);
                long price = Ransom178.KingRansom598(king, out how);
                bool freed = false;
                if (price > 0)
                {
                    try
                    {
                        if (king.IsPrisoner) EndCaptivityAction.ApplyByRansom(king, Ransom178.DeciderOf(king) ?? king);
                        freed = !king.IsPrisoner;
                    }
                    catch (Exception e) { Stumble("KingRansomTruce.Free", e); }
                }
                int days = TruceDays;
                if (!StartTruce(n, c, "598 okup krola", days, c, true))
                {
                    CaptiveKing598.Unpay(king, c, n);
                    Info("598: rozejm korony NIE wszedl (" + how + ", krol " + (freed ? "wolny" : "w niewoli") + ") - wojna dalej.");
                    return false;
                }
                CaptiveKing598.MarkDone(king, "rozejm korony (" + how + ")");
                string ret = ReturnNorth598(n, c, Today);
                Info("598 ROZEJM korony: " + Name(king) + " w niewoli Polnocy - rozejm " + days + " d, " + how + ", krol " + (freed ? "wolny" : "NADAL w niewoli (bez okupu - wyjdzie jak po pokoju)") + ", " + ret
                     + " | bez kapitulacji i bez stalego pokoju (sekcja H) | droga " + src + ".");
                if (price > 0) { try { Log.Player("With " + Name(king) + " in chains, " + Name(c) + " buys a truce of " + days + " days and pays a king's ransom.", false); } catch { } }
                else { try { Log.Player("With " + Name(king) + " in chains, " + Name(c) + " buys a truce of " + days + " days.", false); } catch { } }
                return true;
            }
            catch (Exception e) { Stumble("KingRansomTruce", e); return false; }
        }

        private static string Name(Hero h) { try { return h != null && h.Name != null ? h.Name.ToString() : "-"; } catch { return "?"; } }

        /// <summary>598: twierdza Polnocy w rekach korony do zwrotu (lustro cesji): ziemia Polnocy (kultura battania, pan z danych ROT z Polnocy, Trident po unii 272);
        /// nie King's Landing / Red Keep, nie twierdza gracza, nie rod-dezerter (pan to dawny pan albo rod kultury battania - np. Boltonowie po Krwawych Godach).</summary>
        private static bool ReturnCandidate598(Settlement st, Kingdom c, out string origClan)
        {
            origClan = null;
            if (st == null || !st.IsFortification || st.Town == null || st.MapFaction != c || st.StringId == RedKeepId || st.StringId == KingsLandingId) return false;
            var own = st.OwnerClan;
            if (own == null || own == Clan.PlayerClan || (own.Culture != null && own.Culture.StringId == NorthId)) return false;
            string ok;
            origClan = KingInTheNorth.OrigOwnerOf(st.StringId, out ok);
            if (!string.IsNullOrEmpty(origClan) && own.StringId == origClan) return false;
            if (st.Culture != null && st.Culture.StringId == NorthId) return true;
            if (ok == NorthId) return true;
            if (KingInTheNorth.Done && (ok == RiverId || (ok == null && KingInTheNorth.TridentLand(st)))) return true;
            return false;
        }

        private static Clan ReturnRecipient598(string origClan, Kingdom n)
        {
            if (!string.IsNullOrEmpty(origClan))
            {
                var cl = Clan.FindFirst(x => x != null && x.StringId == origClan);
                if (cl != null && !cl.IsEliminated && cl.Kingdom == n && cl != Clan.PlayerClan && cl.Leader != null && cl.Leader.IsAlive) return cl;
            }
            return n.RulingClan;
        }

        /// <summary>598: zwrot twierdz Polnocy z rozejmu korony (droga 326b jak cesja); czekajace w _ret598. Opis "zwrot n [..]".</summary>
        private static string ReturnNorth598(Kingdom n, Kingdom c, int day)
        {
            var done = new List<string>();
            int all = 0, wait = 0;
            try
            {
                var list = new List<Settlement>();
                var orig = new Dictionary<Settlement, string>();
                foreach (var st in Settlement.All) { string oc; if (ReturnCandidate598(st, c, out oc)) { list.Add(st); orig[st] = oc; } }
                all = list.Count;
                foreach (var st in list)
                {
                    var to = ReturnRecipient598(orig[st], n);
                    if (to == null) continue;
                    string res = TryCede(st, to, day);
                    if (res == null) { _ret598.Add(st.StringId + ">" + to.StringId + ">" + day.ToString(Inv)); wait++; }
                    else done.Add(st.Name + "->" + to.Name + " (" + res + ")");
                }
            }
            catch (Exception e) { Stumble("ReturnNorth598", e); }
            return "zwrot twierdz Polnocy " + all + " [" + string.Join(", ", done.ToArray()) + "]" + (wait > 0 ? ", czeka " + wait : "");
        }

        /// <summary>598 doba: zwroty czekajace (najwyzej 30 dob; twierdza juz nie korony - wypada; wojna wrocila - porzucone).</summary>
        private static void ReturnDaily598(Kingdom n, Kingdom c)
        {
            if (_ret598.Count == 0) return;
            if (n.IsAtWarWith(c)) { Info("598: zwrot twierdz czekajacy porzucony (" + _ret598.Count + ") - Polnoc i korona znow w wojnie."); _ret598.Clear(); return; }
            int day = Today;
            for (int i = _ret598.Count - 1; i >= 0; i--)
            {
                try
                {
                    var f = _ret598[i].Split('>');
                    var st = f.Length >= 3 ? Settlement.Find(f[0]) : null;
                    int since = f.Length >= 3 ? I(f[2], day) : day;
                    if (st == null || st.MapFaction != c) { Info("598: zwrot " + (st != null ? st.Name.ToString() : f[0]) + " - juz nie korony, wypada z kolejki."); _ret598.RemoveAt(i); continue; }
                    if (day - since > Return598MaxDays) { Info("598: zwrot " + st.Name + " - " + Return598MaxDays + " dob bez warunkow, porzucony."); _ret598.RemoveAt(i); continue; }
                    var to = Clan.FindFirst(x => x != null && x.StringId == f[1]);
                    if (to == null || to.IsEliminated || to.Kingdom != n) to = n.RulingClan;
                    string res = TryCede(st, to, day);
                    if (res != null) { Info("598: zwrot " + st.Name + " -> " + to.Name + " (" + res + ")."); _ret598.RemoveAt(i); }
                }
                catch (Exception e) { Stumble("ReturnDaily598", e); _ret598.RemoveAt(i); }
            }
        }
    }
}
