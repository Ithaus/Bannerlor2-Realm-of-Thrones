using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.LogEntries;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// 625a - zadanie "The Secret of Qohor" w oknie Quests. Tylko odbicie stanu QohorLore (arm_qohor_lore) - wzor BountyQuest (m109-list): bez zleceniodawcy,
    /// bez typu w zapisie gry; QohorLore.BeforeSave zdejmuje je z QuestManager przed kazdym zapisem, SaveOver przywraca, po wczytaniu odtwarzane z napisu
    /// (wpisy dziennika gry po id). Bez terminu (CampaignTime.Never); zamyka je tylko nasza logika (Sukces po probie) albo gra (wtedy odtworzone w dobie).
    /// </summary>
    internal sealed class QohorLoreQuest : QuestBase
    {
        private static readonly TextObject _title = new TextObject("{=!}The Secret of Qohor");
        internal List<ITrackableCampaignObject> Saved;
        internal bool Detached;
        internal string How = "";

        internal QohorLoreQuest(string id) : base(id, null, CampaignTime.Never, 0) { }

        public override TextObject Title { get { return _title; } }
        public override bool IsRemainingTimeHidden { get { return true; } }
        protected override void SetDialogs() { }
        protected override void InitializeQuestOnGameLoad() { }
        protected override void OnBeforeTimedOut(ref bool completeWithSuccess, ref bool doNotResolveTheQuest) { doNotResolveTheQuest = true; }
        protected override void OnCompleteWithSuccess() { How = "Sukces"; }
        public override void OnCanceled() { How = "Anulowane"; }
        public override void OnFailed() { How = "Nieudane"; }
        protected override void OnTimedOut() { How = "Termin gry"; }
        protected override void OnBetrayal() { How = "Zdrada"; }
        protected override void OnFinalize() { QohorLore.OnQuestFinalized(this); }
    }

    /// <summary>
    /// 625a (Jeff 19.11: "daj info, ze mozesz wykuwac i przekuwac stal valyrianska ... trzeba sie nauczyc, pojechac do miasta, gdzie jest stal valyrianska (Qohor), tam
    /// misja u kowali, aby sie nauczyc, i za pieniadze, np. 100 000 albo wiecej koron, aby oddali ci wiedze, i jak wykujesz miecz i go nie spartaczysz o pewnych
    /// wlasciwosciach, to otrzymujesz nauke i zdobywasz umiejetnosc") - SEKRET KOWALI QOHORU.
    /// ZASADA (klucz QohorLoreQuest, TAK): kucie i przekuwanie stali valyrianskiej we wlasnej kuzni (ValyrianBlades.CanForge) = perk Legendary Smith (jak dotad,
    /// klucz ValyrianNeedsLegendarySmith) + WIEDZA od mistrzow Qohoru (zbior StringId bohaterow - kazdy kowal uczy sie sam, gracz placi za kazdego). Przetop na
    /// sztaby (614 - kazdy kowal) i uslugi mistrzow (przekucie, wlasny projekt, zlecenia AI) bez zmian i bez wymogu. AI w kuzni nie kuje (jedyna droga AI to zlecenia
    /// mistrzow, bez zmian) - zadnej ulgi ponad gracza; gdyby AI kiedys kulo, CanForge obejmie je ta sama flaga.
    /// ETAPY: 0 brak; 1 wiesc (QohorLore.Rumor z ValyrianBlades.CheckUnlock: ktos w partii ma Legendary Smith bez wiedzy - karta "The Secret of Qohor", zadanie ze
    /// sledzeniem Qohoru); 2 w Qohorze (wejscie do miasta albo rozmowa z mistrzami); 3 oplacone - proba w toku. Sukces = wiedza ucznia, zadanie Sukces, etap 0.
    /// OPLATA (liczby z istniejacych modeli): wartosc stali wielkiego miecza = 2 miary (ValyrianBlades.Measures - najwiecej, ile niesie klinga; Ice) x
    /// HistValyrianPerMeasure + praca mistrzow jak przy kazdym zleceniu (QohorDays x QohorCrew x HistoricalPrices.WageFor(6) x TownWage.Index(Qohor)) - przy
    /// domyslnych ok. 120 300. Cech sprzedaje monopol: bierze tyle, ile warta stal najwiekszej klingi. Zloto do kasy Qohoru (GiveGoldAction, jak QohorMasters.Place).
    /// Nie wraca. PROBA (OnForged z ArmouryBehavior.OnNewItemCrafted po rzucie jakosci): oplacony uczen (aktywny kowal) wykuwa w kuzni Qohoru miecz (szablon
    /// "Sword", jak QohorMasters.SwordTemplate), ktorego klinga jest ze stali zamkowej Iron6 (z niej ROT sklada valsteelblade_1: Iron6 x3), o trudnosci czesci
    /// (model gry GetCraftingPartDifficulty) nie mniejszej niz klinga valsteelblade_1, i nie spartaczony: jakosc Fine lub lepsza (Common robi kazdy kowal; Fine to
    /// stopien perku Experienced Smith). Nieudana - miecz zostaje u gracza, proba bez nowej oplaty.
    /// STARE ZAPISY (klucz QohorLoreLegacy): kuznia gracza juz kula VS (ValyrianBlades.ForgedSwords > 0) - raz przy wczytaniu wiedza dla kowali partii z Legendary
    /// Smith (nie wiadomo, ktory kul) - linia logu. Inaczej i oni jada do Qohoru.
    /// ZAPIS arm_qohor_lore (SaveText): "v1|etap|nr zadania|wiesc|legacy|nieudane|znaja,..|oplaceni,..|dzien startu". Linie "Sekret Qohoru (625a): ...".
    /// </summary>
    internal static class QohorLore
    {
        private const string P = "Sekret Qohoru (625a): ";
        internal const string Title = "The Secret of Qohor";
        private const string VsBladeId = "valsteelblade_1";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static readonly HashSet<string> _known = new HashSet<string>();
        private static readonly HashSet<string> _paid = new HashSet<string>();
        private static int _stage, _qn, _fails, _startDay = -1;
        private static bool _rumor, _legacy;

        // sesja
        private static QohorLoreQuest _quest;
        private static QohorLoreQuest _closing;
        private static bool _ready, _pending, _latch, _selSaved, _awayHint;
        private static int _stumbles, _dTrials;

        internal static bool On
        {
            get
            {
                var s = Settings.Current;
                return s != null && s.QohorLoreQuest && s.ValyrianIngots && QohorMasters.QohorTown != null;
            }
        }

        internal static void Reset()
        {
            _known.Clear(); _paid.Clear(); _stage = 0; _qn = 0; _fails = 0; _startDay = -1; _rumor = false; _legacy = false;
            _quest = null; _closing = null; _ready = false; _pending = false; _latch = false; _selSaved = false; _awayHint = false; _stumbles = 0; _dTrials = 0;
        }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 5) Log.Error("QohorLore." + where + " (potkniecie " + _stumbles + ")", e);
        }

        private static string Nm(Hero h) { try { return h != null && h.Name != null ? h.Name.ToString() : "?"; } catch { return "?"; } }

        // ------------------------------------------------------------ zapis
        internal static string Export()
        {
            return "v1|" + _stage.ToString(Inv) + "|" + _qn.ToString(Inv) + "|" + (_rumor ? "1" : "0") + "|" + (_legacy ? "1" : "0") + "|" + _fails.ToString(Inv) + "|"
                   + string.Join(",", _known.OrderBy(x => x, StringComparer.Ordinal).ToArray()) + "|" + string.Join(",", _paid.OrderBy(x => x, StringComparer.Ordinal).ToArray())
                   + "|" + _startDay.ToString(Inv);
        }

        internal static void Import(string s)
        {
            _known.Clear(); _paid.Clear(); _stage = 0; _qn = 0; _fails = 0; _startDay = -1; _rumor = false; _legacy = false;
            if (string.IsNullOrEmpty(s) || !s.StartsWith("v1|")) return;   // stary zapis bez klucza - nikt nie zna sekretu (QohorLoreLegacy przy starcie sesji)
            var f = s.Split('|');
            int n;
            Func<int, int> num = i => f.Length > i && int.TryParse(f[i], NumberStyles.Integer, Inv, out n) ? n : 0;
            _stage = Math.Max(0, Math.Min(3, num(1))); _qn = Math.Max(0, num(2));
            _rumor = f.Length > 3 && f[3] == "1"; _legacy = f.Length > 4 && f[4] == "1"; _fails = Math.Max(0, num(5));
            if (f.Length > 6) foreach (var id in f[6].Split(',')) if (id.Length > 0) _known.Add(id);
            if (f.Length > 7) foreach (var id in f[7].Split(',')) if (id.Length > 0) _paid.Add(id);
            _startDay = f.Length > 8 ? num(8) : -1;
        }

        // ------------------------------------------------------------ zasada
        /// <summary>Czy bohater zna sekret (klucz NIE albo brak Qohoru na mapie - zasada spi: true).</summary>
        internal static bool Knows(Hero h)
        {
            if (!On) return true;
            return h != null && _known.Contains(h.StringId);
        }

        private static bool Paid(Hero h) { return h != null && _paid.Contains(h.StringId); }

        private static bool InQohor() { var st = Settlement.CurrentSettlement; return st != null && st == QohorMasters.QohorTown; }

        private static List<Hero> PartyHeroes()
        {
            var l = new List<Hero>();
            try
            {
                var mp = MobileParty.MainParty;
                if (mp == null || mp.MemberRoster == null) return l;
                foreach (var e in mp.MemberRoster.GetTroopRoster())
                    if (e.Character != null && e.Character.IsHero && e.Character.HeroObject != null) l.Add(e.Character.HeroObject);
            }
            catch { }
            return l;
        }

        /// <summary>Oplata: wartosc stali wielkiego miecza (2 miary) + praca mistrzow (dni x mistrzowie x dniowka t6 x place Qohoru).</summary>
        internal static int Fee(out int steel, out int labor)
        {
            var s = Settings.Current;
            const int greatsword = 2;   // ValyrianBlades.Measures: wielki miecz (Ice, Heartsbane...) niesie 2 miary - najwiecej ze wszystkich klng
            steel = (int)Math.Round(greatsword * Math.Max(0f, s.HistValyrianPerMeasure));
            float wage = HistoricalPrices.WageFor(6) * TownWage.Index(QohorMasters.QohorTown);
            labor = (int)Math.Round(Math.Max(1, s.QohorDays) * Math.Max(1, s.QohorCrew) * wage);
            return Math.Max(1, steel + labor);
        }

        internal static int Fee() { int a, b; return Fee(out a, out b); }

        private static CraftingPiece VsBladePiece()
        {
            try { return MBObjectManager.Instance != null ? MBObjectManager.Instance.GetObject<CraftingPiece>(VsBladeId) : null; } catch { return null; }
        }

        private static int PartDifficulty(CraftingPiece p)
        {
            if (p == null) return 0;
            try { return Campaign.Current.Models.SmithingModel.GetCraftingPartDifficulty(p); } catch { return p.PieceTier * 50; }
        }

        /// <summary>Trudnosc klingi valyrianskiej (prog proby): model gry dla valsteelblade_1; brak czesci - tier 4 jak w XML ROT.</summary>
        internal static int NeedDifficulty()
        {
            var p = VsBladePiece();
            if (p != null) return PartDifficulty(p);
            return 4 * 50;   // brak czesci ROT: tier 4 (XML valsteelblade_1) x 50 (DefaultSmithingModel.GetCraftingPartDifficulty)
        }

        private static bool SwordTemplate(CraftingTemplate t) { return t != null && t.StringId != null && t.StringId.IndexOf("Sword", StringComparison.Ordinal) >= 0; }

        private static bool OfCastleSteel(CraftingPiece p)
        {
            if (p == null || p.MaterialsUsed == null) return false;
            foreach (var m in p.MaterialsUsed) if (m.Item1 == CraftingMaterials.Iron6 && m.Item2 > 0) return true;
            return false;
        }

        /// <summary>Klingi mieczy ze stali zamkowej, ktore kuznia gracza zna (otwarte w projektancie, trudnosc >= proba).</summary>
        internal static int TrialBladesKnown()
        {
            int n = 0;
            try
            {
                var beh = Campaign.Current != null ? Campaign.Current.GetCampaignBehavior<CraftingCampaignBehavior>() : null;
                if (beh == null) return 0;
                int need = NeedDifficulty();
                var seen = new HashSet<CraftingPiece>();
                foreach (var t in CraftingTemplate.All)
                {
                    if (!SwordTemplate(t) || t.Pieces == null) continue;
                    foreach (var p in t.Pieces)
                    {
                        if (p == null || p.PieceType != CraftingPiece.PieceTypes.Blade || p.IsHiddenOnDesigner || seen.Contains(p)) continue;
                        if (ValyrianBlades.IsVsPiece(p) || !OfCastleSteel(p) || PartDifficulty(p) < need) continue;
                        bool open = false;
                        try { open = beh.IsOpened(p, t); } catch { }
                        if (open) { seen.Add(p); n++; }
                    }
                }
            }
            catch (Exception e) { Stumble("TrialBladesKnown", e); }
            return n;
        }

        /// <summary>Bledy proby (EN, dla gracza); pusta lista - proba zdana.</summary>
        internal static int NeedTier() { try { return Math.Max(1, Math.Min(6, Settings.Current.QohorTrialTier)); } catch { return 6; } }
        internal static string Roman(int t) { return t >= 1 && t <= 6 ? new[] { "I", "II", "III", "IV", "V", "VI" }[t - 1] : t.ToString(Inv); }

        internal static List<string> TrialFaults(WeaponDesign d, ItemModifier mod, ItemObject item = null)
        {
            var l = new List<string>();
            // 625c (Jeff 19.11): miecz proby poziomu VI (ItemObject.Tier: Tierf gry 0.6 x statystyki + 0.4 x czesci i ich stal)
            if (item != null)
            {
                int t = (int)item.Tier + 1, need = NeedTier();
                if (t < need) l.Add("it is a tier " + Roman(t) + " sword - the masters want tier " + Roman(need));
            }
            if (d == null || d.Template == null) { l.Add("it was not made at the smithing bench"); return l; }
            if (!SwordTemplate(d.Template)) l.Add("it is not a sword");
            CraftingPiece blade = null;
            try
            {
                int bi = (int)CraftingPiece.PieceTypes.Blade;
                var el = d.UsedPieces != null && bi < d.UsedPieces.Length ? d.UsedPieces[bi] : null;
                blade = el != null && el.IsValid ? el.CraftingPiece : null;
            }
            catch { blade = null; }
            if (blade == null || blade.IsEmptyPiece) { l.Add("it has no blade"); }
            else if (ValyrianBlades.IsVsPiece(blade)) l.Add("its blade is already Valyrian steel - the trial is a blade of castle-forged steel");
            else
            {
                if (!OfCastleSteel(blade)) l.Add("its blade is not of castle-forged steel");
                int dif = PartDifficulty(blade), need = NeedDifficulty();
                if (dif < need) l.Add("its blade is easier to forge than a Valyrian blade (difficulty " + dif + ", the masters want " + need + ")");
            }
            var q = mod != null ? mod.ItemQuality : ItemQuality.Common;
            if (q < ItemQuality.Fine) l.Add("the work is botched (" + q + " - the masters want Fine work or better)");
            return l;
        }

        // ------------------------------------------------------------ zadanie (odbicie stanu)
        private static string QuestId() { return "arm_qohor_lore_" + _qn.ToString(Inv); }

        private static JournalLogEntry EntryOf(string id)
        {
            var h = Campaign.Current != null ? Campaign.Current.LogEntryHistory : null;
            if (h == null) return null;
            var probe = new MBObjectBase(id);
            return h.FindLastGameActionLog<JournalLogEntry>(x => { try { return x != null && x.IsRelatedTo(probe); } catch { return false; } });
        }

        private static string StageText()
        {
            switch (_stage)
            {
                case 1: return "Your hands are a master's, but the art of Valyrian steel died with Valyria. They say only the smiths of Qohor, beyond the Free Cities, still know how to melt it and forge it anew. Ride to Qohor and seek out the masters.";
                case 2: return "You are in Qohor. Seek out the masters (Seek out the masters of Qohor) and ask them to teach you their art. Their price: " + Fee().ToString("N0", Inv) + " gold and a trial.";
                case 3: return "The masters have taken your gold. Now forge them a sword at the forge of Qohor: " + TrialText() + " A failed trial may be tried again.";
                default: return "";
            }
        }

        internal static string TrialText()
        {
            return "a tier " + Roman(NeedTier()) + " sword, its blade of castle-forged steel, no easier to forge than a Valyrian blade (difficulty " + NeedDifficulty() + "), and not botched - Fine work or better.";
        }

        /// <summary>Zadanie w oknie Quests dla biezacego etapu: brak - nowe (StartQuest z "Quest started") albo odtworzone po wczytaniu (bez zdarzen).</summary>
        private static void EnsureQuest(bool fresh, string firstLog)
        {
            if (!On || _stage <= 0 || _latch) return;
            if (_quest != null && _quest.IsOngoing) return;
            var c = Campaign.Current;
            var qm = c != null ? c.QuestManager : null;
            if (qm == null) return;
            try
            {
                if (_qn <= 0) _qn = 1;
                var je = EntryOf(QuestId());
                if (je != null && (fresh || je.IsEnded())) { _qn++; je = null; }   // id zajety (zamkniety wpis albo nowe zadanie) - nastepny numer
                var q = new QohorLoreQuest(QuestId());
                _quest = q;
                if (fresh)
                {
                    q.StartQuest();   // gra: "Quest started", wpis w dzienniku (tylko id zadania)
                    q.AddLog(new TextObject("{=!}" + (firstLog ?? StageText())), false);
                }
                else
                {
                    if (je != null)
                    {
                        var list = (MBList<JournalLog>)q.JournalEntries;
                        foreach (var j in je.GetEntries()) if (j != null) list.Add(j);
                    }
                    qm.OnQuestStarted(q);   // tylko _quests.Add - bez zdarzen
                    if (je == null) q.AddLog(new TextObject("{=!}" + StageText()), true);
                }
                var town = QohorMasters.QohorTown;
                if (town != null) q.AddTrackedObject(town);
                Log.Info(P + (fresh ? "start zadania " : "zadanie odtworzone ") + q.StringId + " (etap " + _stage + ", wpisy " + q.JournalEntries.Count + ", sledzenie Qohoru " + (town != null ? "TAK" : "BRAK") + ").");
            }
            catch (Exception e) { Stumble("EnsureQuest", e); }
        }

        private static void QuestLog(string text, bool quiet)
        {
            try { if (_quest != null && _quest.IsOngoing) _quest.AddLog(new TextObject("{=!}" + text), quiet); } catch (Exception e) { Stumble("QuestLog", e); }
        }

        private static void QuestEnd(bool success)
        {
            var q = _quest;
            _quest = null;
            if (q == null || !q.IsOngoing) return;
            try
            {
                _closing = q;
                if (success) q.CompleteQuestWithSuccess(); else q.CompleteQuestWithCancel(null);
            }
            catch (Exception e) { Stumble("QuestEnd", e); }
            finally { _closing = null; }
            Log.Info(P + "koniec zadania " + q.StringId + " - " + (q.How.Length > 0 ? q.How : "?") + ".");
        }

        /// <summary>QohorLoreQuest.OnFinalize: obiekty sledzone zdjete; zamkniecie przez gre - stan zostaje, zadanie wraca w dobie (EnsureQuest).</summary>
        internal static void OnQuestFinalized(QohorLoreQuest q)
        {
            try { int fix = 0; Untrack(q, ref fix); } catch (Exception e) { Stumble("Finalize(tracker)", e); }
            if (ReferenceEquals(_closing, q)) return;
            if (ReferenceEquals(_quest, q)) _quest = null;
            Log.Info(P + "zadanie " + q.StringId + " zamkniete przez gre (" + (q.How.Length > 0 ? q.How : "?") + ") - stan zostaje, wraca w dobie.");
        }

        private static List<ITrackableCampaignObject> Untrack(QuestBase q, ref int fix)
        {
            var c = Campaign.Current;
            var qm = c != null ? c.QuestManager : null;
            var vt = c != null ? c.VisualTrackerManager : null;
            var objs = qm != null ? qm.GetAllTrackedObjectsOfAQuest(q) : new List<ITrackableCampaignObject>();
            bool en = q.IsTrackEnabled;
            foreach (var o in objs)
            {
                if (o == null) continue;
                bool alone = qm.TrackedObjects.ContainsKey(o) && qm.TrackedObjects[o].Count == 1;
                bool had = vt != null && vt.CheckTracked(o);
                qm.RemoveTrackedObjectForQuest(o, q);
                if (vt == null) continue;
                if (en && !alone) { if (vt.CheckTracked(o)) vt.RemoveTrackedObject(o); fix++; }
                else if (!en && alone && had) { vt.RegisterObject(o); fix++; }
            }
            return objs;
        }

        // ------------------------------------------------------------ zapis gry (bez naszego typu - wzor NoticeBoard.BountyBeforeSave)
        internal static void BeforeSave()
        {
            var c = Campaign.Current;
            if (c == null) return;
            var qm = c.QuestManager;
            try
            {
                if (qm != null)
                    foreach (var x in qm.Quests.ToList())
                    {
                        var q = x as QohorLoreQuest;
                        if (q == null || q.Detached) continue;
                        int fix = 0;
                        q.Saved = Untrack(q, ref fix);
                        qm.OnQuestFinalized(q);   // tylko _quests.Remove - bez zdarzen
                        q.Detached = true;
                        if (!ReferenceEquals(q, _quest)) Log.Info(P + "zapis - odpiete zadanie spoza stanu " + q.StringId + ".");
                    }
            }
            catch (Exception e) { Stumble("BeforeSave", e); }
            try
            {
                var vdt = c.GetCampaignBehavior<IViewDataTracker>();
                var s = vdt != null ? vdt.GetQuestSelection() as QohorLoreQuest : null;
                if (s != null) { vdt.SetQuestSelection(null); _selSaved = ReferenceEquals(s, _quest); }
            }
            catch (Exception e) { Stumble("BeforeSave(wybor)", e); }
            _pending = true;
        }

        internal static void SaveOver(bool ok)
        {
            if (!_pending) return;
            _pending = false;
            var c = Campaign.Current;
            var qm = c != null ? c.QuestManager : null;
            var q = _quest;
            if (!ok)
            {
                if (q != null && q.Detached) { _latch = true; Log.Info(P + "po zapisie NIEUDANY - zadanie zostaje odpiete do wczytania (stan bez zmian)."); }
                _selSaved = false;
                return;
            }
            try
            {
                if (q != null && q.Detached && q.IsOngoing && qm != null && !_latch)
                {
                    qm.OnQuestStarted(q);
                    q.Detached = false;
                    if (q.Saved != null) foreach (var o in q.Saved) if (o != null) q.AddTrackedObject(o);
                    q.Saved = null;
                    if (_selSaved)
                    {
                        var vdt = c.GetCampaignBehavior<IViewDataTracker>();
                        if (vdt != null && vdt.GetQuestSelection() == null) vdt.SetQuestSelection(q);
                    }
                }
            }
            catch (Exception e) { Stumble("SaveOver", e); }
            _selSaved = false;
        }

        // ------------------------------------------------------------ start sesji i doba
        /// <summary>OnAfterSessionLaunched (po QuestManager.OnGameLoaded): stare zapisy (QohorLoreLegacy), zadanie odtworzone, wiesc, linia startu.</summary>
        internal static void SessionStart()
        {
            try
            {
                var s = Settings.Current;
                if (On && !_legacy && s.QohorLoreLegacy)
                {
                    _legacy = true;
                    int forged = ValyrianBlades.ForgedSwords;
                    var got = new List<string>();
                    if (forged > 0)
                        foreach (var h in PartyHeroes())
                            if (ValyrianBlades.PerkOk(h) && _known.Add(h.StringId)) { got.Add(Nm(h)); _paid.Remove(h.StringId); }
                    Log.Info(P + "stary zapis (Qohor Lore Legacy): kuznia wykula dotad " + forged + " mieczy VS - sekret znaja od razu: " + (got.Count > 0 ? string.Join(", ", got.ToArray()) : "nikt") + ".");
                }
                _ready = true;
                if (On) EnsureQuest(false, null);
                else if (_quest != null) QuestEnd(false);
                Log.Info(P + "klucz Qohor Lore Quest " + (s != null && s.QohorLoreQuest ? "TAK" : "NIE") + (QohorMasters.QohorTown == null ? " (BRAK Qohoru na mapie - zasada spi)" : "")
                         + ", etap " + _stage + ", znaja sekret " + _known.Count + " [" + string.Join(", ", _known.ToArray()) + "], oplaceni " + _paid.Count + ", nieudane proby " + _fails
                         + ", wiesc " + (_rumor ? "TAK" : "NIE") + "; oplata " + Fee().ToString(Inv) + " (proba: miecz, klinga Iron6, trudnosc >= " + NeedDifficulty() + ", jakosc >= Fine; znane klingi proby "
                         + TrialBladesKnown() + ").");
            }
            catch (Exception e) { Stumble("SessionStart", e); }
            ValyrianBlades.CheckUnlock();
        }

        /// <summary>ValyrianBlades.CheckUnlock (start sesji, doba): ktos w partii ma perk, a nikt nie zna sekretu i wiesci jeszcze nie bylo - karta i zadanie.</summary>
        internal static void RumorCheck()
        {
            try
            {
                if (!On || !_ready || _rumor || Hero.MainHero == null) return;
                var s = Settings.Current;
                if (!s.ValyrianNeedsLegendarySmith) return;   // bez progu perku kazdy kowal "moze" - wiesc tylko przy perku (menu mistrzow i tak ja daje)
                var who = PartyHeroes().Where(h => ValyrianBlades.PerkOk(h) && !Knows(h)).ToList();
                if (who.Count == 0) return;
                _rumor = true;
                if (_stage == 0) { _stage = 1; _startDay = (int)CampaignTime.Now.ToDays; EnsureQuest(true, StageText()); }
                string names = string.Join(", ", who.Select(Nm).ToArray());
                Log.Player("The Secret of Qohor: only the masters of Qohor still know how to forge Valyrian steel. Ride to Qohor and ask them to teach you.");
                Card5Ask.ShowInquiry(new InquiryData(Title, RumorText(names), true, false, "Ride for Qohor", null, null, null));
                Log.Info(P + "wiesc - perk Legendary Smith bez sekretu: " + names + "; zadanie " + (_quest != null ? _quest.StringId : "BRAK") + ".");
            }
            catch (Exception e) { Stumble("RumorCheck", e); }
        }

        private static string RumorText(string names)
        {
            return names + (names.Contains(",") ? " have" : " has") + " a master's hand at the anvil - but the art of Valyrian steel died with Valyria, and no forge in Westeros can work it.\n\n"
                   + "Smiths and traders say that only the masters of Qohor, beneath the temple of the Black Goat, still know how to melt Valyrian steel and forge it anew. "
                   + "They teach it seldom, for a great price - about " + Fee().ToString("N0", Inv) + " gold - and only to a smith who passes their trial: a sword forged at their forge and not botched.\n\n"
                   + "Until then any smith can still melt a Valyrian blade into ingots, and the masters of Qohor can rework it for you, but no one in your party can forge it at your own forge. "
                   + "Qohor is marked on your map (quest " + Title + ").";
        }

        internal static void OnEntered(MobileParty mp, Settlement st)
        {
            try
            {
                if (!On || mp != MobileParty.MainParty || st == null || st != QohorMasters.QohorTown || _stage != 1) return;
                _stage = 2;
                EnsureQuest(false, null);
                QuestLog("You have come to Qohor. The masters work beneath the temple of the Black Goat: seek them out in the town (Seek out the masters of Qohor) and ask them to teach you.", false);
                Log.Info(P + "gracz w Qohorze - etap 2.");
            }
            catch (Exception e) { Stumble("OnEntered", e); }
        }

        internal static void Daily()
        {
            try
            {
                if (!On) { if (_quest != null) QuestEnd(false); return; }
                foreach (var id in _paid.ToList())
                {
                    var h = Hero.Find(id);
                    if (h != null && h.IsAlive) continue;
                    _paid.Remove(id);
                    Log.Info(P + "oplacony uczen " + id + " nie zyje albo zniknal - proba przepada.");
                }
                if (_stage == 3 && _paid.Count == 0) { _stage = 2; QuestLog("No one you paid for is left to forge the masters' trial.", false); }
                _latch = false;   // doba po nieudanym zapisie - kolejny zapis sprobuje znowu
                EnsureQuest(false, null);
                RumorCheck();
                if (_dTrials > 0 || _stumbles > 0)
                    Log.Info(P + "dzien " + (int)CampaignTime.Now.ToDays + " - proby " + _dTrials + ", etap " + _stage + ", znaja " + _known.Count + ", oplaceni " + _paid.Count + ", potkniecia " + _stumbles + ".");
                _dTrials = 0;
            }
            catch (Exception e) { Stumble("Daily", e); }
        }

        // ------------------------------------------------------------ menu mistrzow i karta nauki
        internal static bool MenuCondition(MenuCallbackArgs a)
        {
            a.optionLeaveType = GameMenuOption.LeaveType.Craft;
            if (!On || !InQohor()) return false;
            var party = PartyHeroes();
            int known = party.Count(Knows), paid = party.Count(Paid);
            a.Tooltip = new TextObject("{=!}" + (paid > 0 ? "Forge the masters their trial sword here, at the forge of Qohor." :
                                                 known > 0 && known == party.Count(ValyrianBlades.PerkOk) ? "Your smiths with Legendary Smith know the secret already." :
                                                 "The masters teach the secret of Valyrian steel to a Legendary Smith, for gold and a trial."));
            return true;
        }

        internal static void MenuConsequence()
        {
            try
            {
                bool anyCan = PartyHeroes().Any(h => ValyrianBlades.PerkOk(h) && !Knows(h) && !Paid(h));
                if (_stage < 2 && (anyCan || _stage == 1))
                {
                    int was = _stage;
                    _stage = 2;
                    if (_startDay < 0 || was == 0) _startDay = (int)CampaignTime.Now.ToDays;
                    EnsureQuest(was == 0, StageText());
                    if (was == 1) QuestLog("You have found the masters of Qohor.", true);
                }
                OpenCard(null, null);
            }
            catch (Exception e) { Stumble("MenuConsequence", e); }
        }

        /// <summary>Karta nauki (Card5 decyzja). forceHero/forceBlocked - tylko zdjecie autotestu (przyciski bez akcji).</summary>
        internal static void OpenCard(Hero forceHero, string forceBlocked)
        {
            int steel, labor;
            int fee = Fee(out steel, out labor);
            var s = Settings.Current;
            var party = PartyHeroes();
            var can = party.Where(h => ValyrianBlades.PerkOk(h) && !Knows(h) && !Paid(h)).ToList();
            if (forceHero != null) { can.Clear(); can.Add(forceHero); }
            int gold = Hero.MainHero != null ? Hero.MainHero.Gold : 0;
            string blocked = forceBlocked;
            if (blocked == null)
            {
                if (can.Count == 0)
                {
                    if (party.Any(Paid)) blocked = "You have paid already: forge the masters their trial sword here.";
                    else if (party.Any(h => ValyrianBlades.PerkOk(h))) blocked = "Everyone in your party who could learn knows the secret already.";
                    else blocked = "The masters teach only a Legendary Smith (" + ValyrianBlades.LegendaryAt() + " Smithing).";
                }
                else if (gold < fee) blocked = "You have not the gold: the masters want " + fee.ToString("N0", Inv) + ", you have " + gold.ToString("N0", Inv) + ".";
            }
            int bladesKnown = TrialBladesKnown();
            var text = new StringBuilder();
            text.Append("Beneath the temple of the Black Goat the masters of Qohor keep the last secret of Valyria: how to melt Valyrian steel without losing it and forge it anew. ")
                .Append("They teach it seldom - only to a smith whose hand is already a master's, only for gold, and only after a trial.\n\n")
                .Append("Their price: ").Append(fee.ToString("N0", Inv)).Append(" gold - the worth of the steel of a greatsword and the days of their masters. It is paid now and not returned.\n\n")
                .Append("Their trial: forge them a sword here, at the forge of Qohor - ").Append(TrialText()).Append(" A failed trial may be tried again without paying twice.");
            if (bladesKnown == 0) text.Append("\n\nYour forge knows no sword blade of castle-forged steel hard enough yet - learn one at your bench before the trial.");
            var deal = Card5Deal.Safe(() =>
            {
                var d = new Card5Deal("sekret Qohoru");
                try { var q = QohorMasters.QohorTown; if (q != null && q.OwnerClan != null) d.Side(q.OwnerClan); } catch { }
                d.Head("The masters' price");
                d.Add("Worth of the steel of a greatsword", Card5Deal.Gold(steel), Card5Deal.Plain, "Two measures of Valyrian steel - the most any blade holds (Ice) - at " + s.HistValyrianPerMeasure.ToString("N0", Inv) + " a measure.");
                d.Add("The masters' days", Card5Deal.Gold(labor), Card5Deal.Plain, Math.Max(1, s.QohorDays) + " days of " + Math.Max(1, s.QohorCrew) + " masters at the wages of Qohor, as for any of their work.");
                d.Add("You pay", Card5Deal.Gold(fee), Card5Deal.Loss, "To the treasury of Qohor. Not returned.");
                d.Add("Your gold", Card5Deal.Gold(gold));
                d.Head("The trial");
                d.Add("A sword", "at the forge of Qohor");
                d.Add("Its tier", Roman(NeedTier()) + " or higher", Card5Deal.Plain, "The tier of the finished sword, as the game shows it - a masterpiece.");
                d.Add("Its blade", "castle-forged steel", Card5Deal.Plain, "The steel Valyrian blades are built on in this realm.");
                d.Add("As hard to forge as", "a Valyrian blade (" + NeedDifficulty() + ")");
                d.Add("The work", "Fine or better", Card5Deal.Plain, "Poor, Inferior and Common work is botched in the masters' eyes.");
                d.Add("Fitting blades your forge knows", bladesKnown.ToString(Inv), bladesKnown > 0 ? Card5Deal.Plain : Card5Deal.Loss);
                d.Head("Your smiths");
                foreach (var h in party)
                {
                    int sk = 0; try { sk = h.GetSkillValue(DefaultSkills.Crafting); } catch { }
                    if (sk <= 0 && h != Hero.MainHero) continue;
                    string st = Knows(h) && On ? "knows the secret" : Paid(h) ? "paid - trial to forge" : ValyrianBlades.PerkOk(h) ? "may learn" : "needs Legendary Smith";
                    d.Add(Nm(h) + " (" + sk + ")", st, Knows(h) ? Card5Deal.Gain : Card5Deal.Plain);
                }
                if (blocked != null) d.YesBlocked = blocked;
                d.Yes("You pay the masters; the trial sword is to be forged here.", "Pay " + fee.ToString("N0", Inv) + " gold to the treasury of Qohor. Then forge the masters a sword at this forge: " + TrialText());
                d.No("You keep your gold.");
                return d;
            });
            if (blocked == null && can.Count > 1)
            {
                var els = can.Select(h => new InquiryElement(h, Nm(h), null, true, Nm(h) + " learns the secret.")).ToList();
                Card5Ask.Decide(new MultiSelectionInquiryData(Title, text.ToString() + "\n\nWho is to learn?", els, true, 1, 1, "Pay and learn", "Not now",
                    delegate (List<InquiryElement> sel) { if (sel != null && sel.Count > 0) Pay(sel[0].Identifier as Hero, fee); }, null), deal, true);
                return;
            }
            var pupil = can.Count > 0 ? can[0] : null;
            if (pupil != null) text.Append("\n\n").Append(Nm(pupil)).Append(" is to learn.");
            Card5Ask.Decide(new InquiryData(Title, text.ToString(), blocked == null, true, "Pay and learn", "Not now",
                delegate { Pay(pupil, fee); }, null), deal, true);
        }

        private static void Pay(Hero pupil, int fee)
        {
            try
            {
                var q = QohorMasters.QohorTown;
                if (pupil == null || q == null || !On || !InQohor()) return;
                if (!ValyrianBlades.PerkOk(pupil) || Knows(pupil) || Paid(pupil)) return;
                if (Hero.MainHero.Gold < fee) { Log.Player("You cannot pay the masters' price.", true); return; }
                GiveGoldAction.ApplyForCharacterToSettlement(Hero.MainHero, q, fee, true);
                _paid.Add(pupil.StringId);
                _stage = 3;
                EnsureQuest(false, null);
                QuestLog("You paid the masters " + fee.ToString("N0", Inv) + " gold for " + Nm(pupil) + ". Now " + Nm(pupil) + " must forge them a sword at the forge of Qohor: " + TrialText(), false);
                Log.Player("The masters of Qohor take your gold. " + Nm(pupil) + " must forge them a sword at their forge: " + TrialText());
                Log.Info(P + "oplata " + fee + " d do kasy " + q.Name + " za " + pupil.StringId + " (" + Nm(pupil) + ", Smithing " + pupil.GetSkillValue(DefaultSkills.Crafting) + ") - etap 3; znane klingi proby " + TrialBladesKnown() + ".");
                GameMenu.SwitchToMenu(QohorMasters.Menu);
            }
            catch (Exception e) { Stumble("Pay", e); }
        }

        // ------------------------------------------------------------ proba (ArmouryBehavior.OnNewItemCrafted, po rzucie jakosci)
        internal static void OnForged(ItemObject item, ItemModifier modifier, bool isOrder)
        {
            try
            {
                if (!On || isOrder || ValyrianBlades.QohorBuilding || item == null || _paid.Count == 0) return;
                Hero smith = null;
                try { var cb = Campaign.Current.GetCampaignBehavior<ICraftingCampaignBehavior>(); smith = cb != null ? cb.GetActiveCraftingHero() : null; } catch { }
                if (!Paid(smith)) return;
                if (!InQohor())
                {
                    if (!_awayHint && item.WeaponDesign != null && SwordTemplate(item.WeaponDesign.Template))
                    {
                        _awayHint = true;
                        Log.Player("The masters of Qohor judge only a trial sword forged at their own forge in Qohor.");
                    }
                    return;
                }
                _dTrials++;
                var faults = TrialFaults(item.WeaponDesign, modifier, item);
                string q = modifier != null ? modifier.ItemQuality.ToString() : "Common";
                if (faults.Count > 0)
                {
                    _fails++;
                    string why = string.Join("; ", faults.ToArray());
                    QuestLog("The masters look over " + item.Name + " by " + Nm(smith) + " and shake their heads: " + why + ". Forge them another.", false);
                    Log.Player("The masters of Qohor reject " + item.Name + ": " + why + ".", true);
                    Log.Info(P + "proba NIEUDANA - " + smith.StringId + " " + item.StringId + " (" + (item.WeaponDesign != null && item.WeaponDesign.Template != null ? item.WeaponDesign.Template.StringId : "?") + ", jakosc " + q + ", tier " + ((int)item.Tier + 1) + " Tierf " + item.Tierf.ToString("0.00", Inv) + "): " + why + "; nieudane razem " + _fails + ".");
                    return;
                }
                _paid.Remove(smith.StringId);
                _known.Add(smith.StringId);
                ValyrianBlades.NoteUnlockShown();
                string done = "The masters weigh " + item.Name + " in their hands and nod. " + Nm(smith) + " knows the secret of Valyrian steel now: Valyrian blades can be forged and reforged at your own forge, from the ingots and offcuts of melted Valyrian steel.";
                QuestLog(done, false);
                Log.Player(Nm(smith) + " has learned the secret of the masters of Qohor: Valyrian steel can be forged at your forge.");
                Log.Info(P + "proba ZDANA - " + smith.StringId + " (" + Nm(smith) + ", Smithing " + smith.GetSkillValue(DefaultSkills.Crafting) + ") " + item.StringId + " jakosc " + q + " po " + _fails + " nieudanych; znaja " + _known.Count + ".");
                if (_paid.Count == 0) { _stage = 0; QuestEnd(true); }
                Card5Ask.ShowInquiry(new InquiryData(Title, MasteredText(Nm(smith), item.Name != null ? item.Name.ToString() : "the sword"), true, false, "So be it", null, null, null));
            }
            catch (Exception e) { Stumble("OnForged", e); }
        }

        private static string MasteredText(string who, string sword)
        {
            return "The masters weigh " + sword + " in their hands, look along its edge and nod.\n\n"
                   + "That night, beneath the temple of the Black Goat, they show " + who + " what no smith in Westeros knows: how Valyrian steel is melted without losing it, how its layers are folded "
                   + "and how it is quenched.\n\n" + who + " knows the secret of Qohor. Valyrian blades can now be forged and reforged at your own forge - from the ingots and offcuts of melted Valyrian "
                   + "steel, each new blade taking as much steel as it weighs.";
        }

        // ------------------------------------------------------------ opis perku (PerkTexts: okno wyboru i dymek)
        /// <summary>Wiersze bloku "Valyrian steel" pod opisem Legendary Smith; live - z wierszem stanu partii (dymek). Pusta lista - nic (sztaby wylaczone).</summary>
        internal static List<string> PerkBlock(bool live)
        {
            var l = new List<string>();
            var s = Settings.Current;
            if (s == null || !s.ValyrianIngots) return l;
            l.Add("Valyrian steel:");
            l.Add("- Any smith can melt a Valyrian blade into ingots: it gives as much steel as its blade weighs (an ingot is " + ValyrianBlades.KgText(ValyrianBlades.IngotG)
                  + " kg; a Valyrian Steel Sword blade " + ValyrianBlades.KgText(ValyrianBlades.MeasureG) + " kg).");
            bool quest = s.QohorLoreQuest && (Campaign.Current == null || QohorMasters.QohorTown != null);
            if (s.ValyrianNeedsLegendarySmith || quest)
                l.Add("- Forging and reforging it at your own forge needs " + (s.ValyrianNeedsLegendarySmith ? "this perk" : "") + (s.ValyrianNeedsLegendarySmith && quest ? " and " : "")
                      + (quest ? "the secret of the masters of Qohor" : "") + "; a new blade takes as much steel as it weighs.");
            if (quest)
                l.Add("- To learn the secret, ride to Qohor and ask the masters: they teach for " + (Campaign.Current != null ? "about " + Fee().ToString("N0", Inv) : "the worth of a greatsword's steel")
                      + " gold and a trial - a sword forged at their forge, not botched.");
            if (live && quest && Campaign.Current != null)
            {
                var party = PartyHeroes();
                var knows = party.Where(h => _known.Contains(h.StringId)).Select(Nm).ToList();
                var paid = party.Where(Paid).Select(Nm).ToList();
                if (knows.Count > 0) l.Add("Knows the secret of Qohor: " + string.Join(", ", knows.ToArray()) + ".");
                if (paid.Count > 0) l.Add("Paid - the trial sword is still to be forged at Qohor: " + string.Join(", ", paid.ToArray()) + ".");
                if (knows.Count == 0 && paid.Count == 0) l.Add("Not yet learned by anyone in your party: ride to Qohor.");
            }
            return l;
        }

        // ------------------------------------------------------------ zdjecia autotestu (StewardReport618 etapy 230-239)
        internal static readonly string[] PhotoNames = { "wiesc", "nauka", "nauka-bez-perku", "nauka-zdana" };

        /// <summary>Karta zdjecia nr i (Card5Ask.PhotoNext - przyciski bez akcji): null - w kolejce; inaczej powod pominiecia.</summary>
        internal static string Photo(int i)
        {
            if (i < 0 || i >= PhotoNames.Length) return "brak zdjecia " + i;
            if (Campaign.Current == null || Hero.MainHero == null) return "brak kampanii";
            if (QohorMasters.QohorTown == null) return "brak Qohoru na mapie";
            try
            {
                Card5Ask.PhotoNext("karta5-qohor625-" + PhotoNames[i]);
                try
                {
                    switch (i)
                    {
                        case 0: Card5Ask.ShowInquiry(new InquiryData(Title, RumorText(Nm(Hero.MainHero)), true, false, "Ride for Qohor", null, null, null)); break;
                        case 1: OpenCard(Hero.MainHero, null); break;
                        case 2: OpenCard(null, "The masters teach only a Legendary Smith (" + ValyrianBlades.LegendaryAt() + " Smithing)."); break;
                        case 3: Card5Ask.ShowInquiry(new InquiryData(Title, MasteredText(Nm(Hero.MainHero), "the trial sword"), true, false, "So be it", null, null, null)); break;
                    }
                }
                finally { Card5Ask.PhotoNextClear(); }
                return Card5Ask.PhotoPending ? null : "karta nie w kolejce";
            }
            catch (Exception e) { Card5Ask.PhotoNextClear(); Stumble("Photo", e); return "wyjatek " + e.GetType().Name; }
        }
    }
}
