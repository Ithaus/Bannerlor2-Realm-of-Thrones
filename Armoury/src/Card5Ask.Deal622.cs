using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 622b - KARTA DECYZJI (katalog docs/WIDOKI-STYL5-KATALOG.md, partia 2 "Decision cards"). Nadbudowa wspolnego okienka 622a (Card5Ask): wazne decyzje
    /// (okup oblezenia - obronca i oblegajacy, kapitulacja Polnocy - rody do korony, unia Polnocy i Tridentu, Reach do korony, spor o sukcesje na pogrzebie,
    /// poslaniec do wladcy, kupno/odkup ziemi, pozyczka korony na zold, wyjscie z oblezonej twierdzy pod warunkami - menu arm374_yield i arm384_pass) dostaja
    /// pelna karte: herb drugiej strony w prawym gornym rogu, tekst sytuacji, tabelka faktow (sila, zloto, relacje, jency, co tracisz / zyskujesz), wiersze wyboru
    /// (2-4) z krotkim skutkiem pod napisem i pelnym w podpowiedzi przy najechaniu; dluzsze listy - wiersze listy 622a pod faktami.
    /// KAZDY WYBOR WOLA DOKLADNIE STARA AKCJE okienka (te same InquiryData / MultiSelectionInquiryData - karta tylko inaczej je pokazuje). Wszystko inne jak 622a:
    /// pauza, kolejka, Enter = "tak", Esc = "nie" (bez "nie" nic), karta zamknieta bez wyboru = to samo okienko jako okienko gry (AskFails liczy jak dotad), zapas =
    /// dokladnie stare okienko (autotest, misja, rozmowa, nie mapa, brak prefabu...). Klucz MCM DecisionCards622 NIE = dane decyzji pominiete (zwykle okienko 622a
    /// albo okienko gry - jak przy kluczu Card5Popups622).
    /// KARTA NAD MENU (MenuCard): menu wyniku rozmowy (arm374_yield, arm384_pass) maja jedna opcje - karta pokazuje warunki i opcje menu jako wiersz wyboru;
    /// wybor wola opcje menu ta sama droga co klik w menu (MenuContext.InvokeConsequence - GameMenuItemVM.ExecuteAction), po sprawdzeniu, ze menu to samo i warunek
    /// opcji spelniony. Karta nie da sie / zamknieta bez wyboru = nic (menu gry zostaje jak dotad, zadnego nowego okienka).
    /// Linie "Karta decyzji (622b): ...".
    /// </summary>
    internal static partial class Card5Ask
    {
        internal const string PD = "Karta decyzji (622b): ";
        private static int _deals;

        internal static bool DecOn { get { var s = Settings.Current; return s != null && s.DecisionCards622; } }

        /// <summary>Jak ShowInquiry, z danymi karty decyzji (klucz DecisionCards622 NIE - zwykle okienko 622a / gry).</summary>
        internal static void Decide(InquiryData data, Card5Deal deal, bool pauseGameActiveState = false, bool prioritize = false)
        {
            Route(new Req { One = data, Pause = pauseGameActiveState, Prio = prioritize, Deal = DealIf(deal) });
        }

        /// <summary>Jak ShowMultiSelectionInquiry, z danymi karty decyzji.</summary>
        internal static void Decide(MultiSelectionInquiryData data, Card5Deal deal, bool pauseGameActiveState = false, bool prioritize = false)
        {
            Route(new Req { Many = data, Pause = pauseGameActiveState, Prio = prioritize, Deal = DealIf(deal) });
        }

        /// <summary>622d: jak Decide, ale pod kluczem wolajacego (np. LedgerCards622 - okup turnieju), nie DecisionCards622. deal null - zwykle okienko 622a / gry.</summary>
        internal static void DecideAs(InquiryData data, Card5Deal deal, bool pauseGameActiveState = false, bool prioritize = false)
        {
            if (deal != null) _deals++;
            Route(new Req { One = data, Pause = pauseGameActiveState, Prio = prioritize, Deal = deal });
        }

        /// <summary>622h: jak DecideAs, dla listy (karta wyboru Kroniki pod kluczem ChronicleCard622). deal null - zwykle okienko 622a / gry.</summary>
        internal static void DecideAs(MultiSelectionInquiryData data, Card5Deal deal, bool pauseGameActiveState = false, bool prioritize = false)
        {
            if (deal != null) _deals++;
            Route(new Req { Many = data, Pause = pauseGameActiveState, Prio = prioritize, Deal = deal });
        }

        private static Card5Deal DealIf(Card5Deal deal)
        {
            if (deal == null) return null;
            if (!DecOn && _photoName == null) return null;
            _deals++;
            if (_deals <= 20 || _deals % 50 == 0) Log.Info(PD + "decyzja \"" + deal.Kind + "\" - karta decyzji w kolejce (razem " + _deals + ").");
            return deal;
        }

        /// <summary>Karta nad menu wyniku (jedna opcja menu): wybor = opcja menu (optionId) jak klik w menu; bez dawnego okienka - nie da sie = nic.
        /// Wolac z init menu (MenuInit) - karta otwiera sie w nastepnej klatce, tylko gdy menu gry to nadal menuId.</summary>
        internal static void MenuCard(string menuId, string optionId, string title, string text, string chooseText, string stayText, Card5Deal deal)
        {
            try
            {
                if (deal == null || (!DecOn && _photoName == null)) return;
                bool photo = _photoName != null;
                var data = new InquiryData(title, text, true, true, chooseText, stayText,
                    delegate { RunMenuOption(menuId, optionId); }, null);
                var r = new Req { One = data, Deal = deal, Optional = true, NeedMenu = photo ? null : menuId };
                _deals++;
                if (_deals <= 20 || _deals % 50 == 0) Log.Info(PD + "karta nad menu " + menuId + " (\"" + deal.Kind + "\") w kolejce (razem " + _deals + ").");
                Route(r);
            }
            catch (Exception e) { Card5.Stumble("Ask.MenuCard", e); }
        }

        internal static string CurrentMenuId()
        {
            try
            {
                var c = Campaign.Current;
                var mc = c != null ? c.CurrentMenuContext : null;
                return mc != null && mc.GameMenu != null ? mc.GameMenu.StringId : null;
            }
            catch { return null; }
        }

        /// <summary>Opcja menu gry jak klik w menu (GameMenuItemVM.ExecuteAction = MenuContext.InvokeConsequence(indeks)): tylko to samo menu i warunek opcji spelniony.</summary>
        internal static bool RunMenuOption(string menuId, string optionId)
        {
            try
            {
                var c = Campaign.Current;
                var mc = c != null ? c.CurrentMenuContext : null;
                if (mc == null || mc.GameMenu == null || mc.GameMenu.StringId != menuId)
                {
                    Log.Info(PD + "opcja " + optionId + " niewykonana - menu juz inne (" + (CurrentMenuId() ?? "-") + ").");
                    return false;
                }
                var gm = c.GameMenuManager;
                int n = gm.GetVirtualMenuOptionAmount(mc);
                for (int i = 0; i < n; i++)
                {
                    var o = gm.GetVirtualGameMenuOption(mc, i);
                    if (o == null || o.IdString != optionId) continue;
                    if (!gm.GetVirtualMenuOptionConditionsHold(mc, i)) { Log.Info(PD + "opcja " + optionId + " niewykonana - warunek opcji nie spelniony (menu zostaje)."); return false; }
                    if (!gm.GetVirtualMenuOptionIsEnabled(mc, i)) { Log.Info(PD + "opcja " + optionId + " niewykonana - opcja wyszarzona w menu (menu zostaje)."); return false; }   // recenzja 622: jak klik w szara opcje gry
                    Log.Info(PD + "opcja menu " + menuId + "/" + optionId + " z karty (jak klik w menu).");
                    mc.InvokeConsequence(i);
                    return true;
                }
                Log.Info(PD + "opcja " + optionId + " nie znaleziona w menu " + menuId + " (menu zostaje).");
                return false;
            }
            catch (Exception e) { Card5.Stumble("Ask.RunMenuOption " + optionId, e); return false; }
        }

        // ------------------------------------------------------------ budowa karty decyzji

        private static void BuildDeal(Card5VM vm, Req r)
        {
            var d = r.Deal;
            BannerImageIdentifierVM ob = null;
            try { if (d.Other != null && !string.IsNullOrEmpty(d.Other.BannerCode)) ob = new BannerImageIdentifierVM(d.Other, true); }
            catch (Exception e) { Card5.Stumble("Ask.Deal.Banner", e); ob = null; }
            vm.SetOther(ob, d.OtherName);
            vm.BodyTextValue = d.Lead ?? (r.One != null ? r.One.Text : r.Many.DescriptionText) ?? "";
            foreach (var f in d.Facts) vm.AddFact(f.Head ? Card5RowVM.Head(f.L) : new Card5RowVM(f.L, f.V, f.Tone, f.Hint));
            foreach (var s in d.Secs)
            {
                var sec = new Card5SectionVM(s.Title, s.Value, s.Open, s.Tone, s.Hint);
                foreach (var f in s.Rows) sec.Add(f.L, f.V, f.Tone, f.Hint);
                vm.AddSection(sec);
            }
            vm.FooterText = d.Footer ?? "";
            if (r.One != null)
            {
                var q = r.One;
                if (q.IsAffirmativeOptionShown)
                {
                    bool en = true; string why = null;
                    if (q.GetIsAffirmativeOptionEnabled != null) { var t = q.GetIsAffirmativeOptionEnabled(); en = t.Item1; why = t.Item2; }
                    var b = new Card5ButtonVM(q.AffirmativeText ?? "OK", delegate { PressOne(true); }, false, d.YesTip ?? d.YesDetail, en, why);
                    b.DetailText = d.YesDetail ?? "";
                    _ok = vm.AddChoice(b, true, false);
                }
                else if (d.YesBlocked != null && !string.IsNullOrEmpty(q.AffirmativeText))
                {
                    // dawne okienko nie pokazywalo przycisku - karta pokazuje go wylaczonego z powodem (klik nic nie robi, jak brak przycisku)
                    var b = new Card5ButtonVM(q.AffirmativeText, null, false, d.YesTip, false, d.YesBlocked);
                    b.DetailText = d.YesBlocked;
                    vm.AddChoice(b);
                }
                if (q.IsNegativeOptionShown)
                {
                    bool en = true; string why = null;
                    if (q.GetIsNegativeOptionEnabled != null) { var t = q.GetIsNegativeOptionEnabled(); en = t.Item1; why = t.Item2; }
                    var b = new Card5ButtonVM(q.NegativeText ?? "Cancel", delegate { PressOne(false); }, false, d.NoTip ?? d.NoDetail, en, why);
                    b.DetailText = d.NoDetail ?? "";
                    vm.AddChoice(b, false, true);
                }
                return;
            }
            var m = r.Many;
            int n = 0;
            if (m.InquiryElements != null) foreach (var el in m.InquiryElements) if (el != null) n++;
            if (d.ListAsRows && m.MaxSelectableOptionCount == 1 && m.MinSelectableOptionCount >= 1 && n >= 1 && n <= 4)
            {
                foreach (var el in m.InquiryElements)
                {
                    if (el == null) continue;
                    var pick = el;
                    var b = new Card5ButtonVM(el.Title ?? "", delegate { PressPick(pick); }, false, d.TipOf(el) ?? el.Hint, el.IsEnabled, el.IsEnabled ? null : el.Hint);
                    b.DetailText = Short(d.DetailOf(el) ?? el.Hint);   // dluzszy skutek - tylko w podpowiedzi
                    vm.AddChoice(b);
                }
                if (m.IsExitShown)
                {
                    var b = new Card5ButtonVM(m.NegativeText ?? "Back", delegate { PressMany(false); }, false, d.NoTip ?? d.NoDetail);
                    b.DetailText = d.NoDetail ?? "";
                    vm.AddChoice(b, false, true);
                }
                return;
            }
            BuildMany(vm, m, r.Photo, d);
        }

        private static string Short(string h)
        {
            h = h ?? "";
            return h.Length <= 150 && h.IndexOf('\n') < 0 ? h : "";
        }

        /// <summary>Wiersz wyboru listy na karcie decyzji: akcja "tak" okienka z tym jednym wierszem (jak zaznaczenie go i "tak").</summary>
        private static void PressPick(InquiryElement el)
        {
            var r = _open;
            if (r == null || r.Many == null || el == null || !el.IsEnabled) return;
            var aff = r.Many.AffirmativeAction;
            var list = new List<InquiryElement> { el };
            Fire(r, aff == null ? (Action)null : delegate { aff(list); }, "wybor " + (el.Title ?? "-"));
        }
    }

    /// <summary>622b: dane karty decyzji (zwykle dane - VM buduje Card5Ask przy otwarciu). Liczby wolajacy liczy przy pytaniu (= przy otwarciu karty).</summary>
    internal sealed class Card5Deal
    {
        internal sealed class Fact { public string L, V, Hint; public int Tone; public bool Head; }

        internal sealed class Sec
        {
            public string Title, Value, Hint; public int Tone; public bool Open;
            public readonly List<Fact> Rows = new List<Fact>();
            public Sec Add(string l, string v, int tone = Card5RowVM.Plain, string hint = null) { Rows.Add(new Fact { L = l ?? "", V = v ?? "", Tone = tone, Hint = hint }); return this; }
        }

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        internal const int Plain = Card5RowVM.Plain, Gain = Card5RowVM.Gain, Loss = Card5RowVM.Loss;

        internal string Kind;
        internal Banner Other;
        internal string OtherName;
        /// <summary>Tekst karty zamiast tekstu okienka (null - tekst okienka).</summary>
        internal string Lead = null;
        internal string Footer;
        internal string YesDetail, YesTip, NoDetail, NoTip;
        /// <summary>Okienko bez przycisku "tak" (np. brak zlota) - karta pokazuje go wylaczonego z tym powodem.</summary>
        internal string YesBlocked;
        /// <summary>Lista z wyborem jednego (1-4 pozycje) jako wiersze wyboru zamiast listy ze znaczkiem.</summary>
        internal bool ListAsRows = true;
        internal readonly List<Fact> Facts = new List<Fact>();
        internal readonly List<Sec> Secs = new List<Sec>();
        private readonly Dictionary<object, string[]> _el = new Dictionary<object, string[]>();
        private readonly Dictionary<object, ImageIdentifier> _img = new Dictionary<object, ImageIdentifier>();

        internal Card5Deal(string kind) { Kind = kind ?? "decyzja"; }

        /// <summary>Budowa danych karty bez ryzyka dla okienka: wyjatek = null (zwykle okienko jak dotad) i linia potkniecia.</summary>
        internal static Card5Deal Safe(Func<Card5Deal> make)
        {
            try { return make != null ? make() : null; }
            catch (Exception e) { Card5.Stumble("Deal622", e); return null; }
        }

        internal Card5Deal Side(IFaction f)
        {
            var c = f as Clan;
            if (c != null) return Side(c);   // 623u: rod - imie jak nizej (ROT "Tully,Blackfish")
            try { if (f != null) { Other = f.Banner; OtherName = f.Name != null ? f.Name.ToString() : ""; } } catch { }
            return this;
        }

        internal Card5Deal Side(Clan c)
        {
            try { if (c != null) { Other = c.Banner; OtherName = ClanTitle(c); } } catch { }
            return this;
        }

        /// <summary>623u (zdjecie at-623t karta5-decyzja-okup-oblegajacy: podtytul "Baratheon,Stannis"): rody jednej postaci w ROT maja nazwe "Nazwisko,Imie"
        /// (spclans.xml: Baratheon,Stannis; Tully,Blackfish; Selmy, Barristan...). Taka nazwa na karcie - pelne imie glowy rodu, gdy zawiera nazwisko
        /// ("Brynden Tully"), inaczej "Imie Nazwisko" ("Stannis Baratheon"). Zwykle nazwy rodow bez zmian.</summary>
        internal static string ClanTitle(Clan c)
        {
            if (c == null || c.Name == null) return "";
            string n = c.Name.ToString() ?? "";
            int i = n.IndexOf(',');
            if (i <= 0 || i >= n.Length - 1 || n.IndexOf(',', i + 1) >= 0) return n;
            string sur = n.Substring(0, i).Trim(), given = n.Substring(i + 1).Trim();
            if (sur.Length == 0 || given.Length == 0) return n;
            // Recenzja 623u: zywa glowa rodu ma pierwszenstwo (po smierci Renly'ego nowy przywodca rodu "Baratheon,Renly" - nie imie zmarlego);
            // imie jednym slowem bez nazwiska dostaje nazwisko rodu. "Imie Nazwisko" z nazwy rodu tylko bez zywej glowy.
            try
            {
                var l = c.Leader;
                string ln = l != null && l.IsAlive && l.Name != null ? (l.Name.ToString() ?? "").Trim() : null;
                if (!string.IsNullOrEmpty(ln) && ln.IndexOf(',') < 0)
                {
                    if (ln.IndexOf(sur, StringComparison.OrdinalIgnoreCase) >= 0 || ln.IndexOf(' ') >= 0) return ln;
                    return ln + " " + sur;
                }
            }
            catch { }
            return given + " " + sur;
        }

        internal Card5Deal Head(string text) { Facts.Add(new Fact { L = text ?? "", V = "", Head = true }); return this; }
        internal Card5Deal Add(string label, string value, int tone = Plain, string hint = null) { Facts.Add(new Fact { L = label ?? "", V = value ?? "", Tone = tone, Hint = hint }); return this; }
        internal Sec Section(string title, string value = "", bool open = false, int tone = Plain, string hint = null)
        {
            var s = new Sec { Title = title ?? "", Value = value ?? "", Open = open, Tone = tone, Hint = hint };
            Secs.Add(s);
            return s;
        }

        internal Card5Deal Yes(string detail, string tip = null) { YesDetail = detail; YesTip = tip; return this; }
        internal Card5Deal No(string detail, string tip = null) { NoDetail = detail; NoTip = tip; return this; }

        /// <summary>Skutek wiersza listy (identyfikator InquiryElement): krotko pod napisem i pelny w podpowiedzi.</summary>
        internal Card5Deal Choice(object id, string detail, string tip = null) { if (id != null) _el[id] = new[] { detail, tip }; return this; }
        internal Card5Deal Image(object id, ImageIdentifier img) { if (id != null && img != null) _img[id] = img; return this; }

        internal string DetailOf(InquiryElement el) { string[] v; return el != null && el.Identifier != null && _el.TryGetValue(el.Identifier, out v) ? v[0] : null; }
        internal string TipOf(InquiryElement el) { string[] v; return el != null && el.Identifier != null && _el.TryGetValue(el.Identifier, out v) ? v[1] : null; }
        internal ImageIdentifier ImageOf(InquiryElement el) { ImageIdentifier v; return el != null && el.Identifier != null && _img.TryGetValue(el.Identifier, out v) ? v : null; }

        // ------------------------------------------------------------ napisy (po angielsku - widzi gracz)
        internal static string N(long v) { return v.ToString("N0", Inv); }
        internal static string Gold(long v) { return v.ToString("N0", Inv) + " denars"; }
        internal static string Signed(long v) { return (v > 0 ? "+" : v < 0 ? "-" : "") + Math.Abs(v).ToString("N0", Inv); }
        internal static string Days(int d) { return d + (d == 1 ? " day" : " days"); }
        internal static string Nm(Hero h) { try { return h != null && h.Name != null ? h.Name.ToString() : "-"; } catch { return "?"; } }
        internal static string Nm(IFaction f) { try { var c = f as Clan; if (c != null) return ClanTitle(c); return f != null && f.Name != null ? f.Name.ToString() : "-"; } catch { return "?"; } }   // 623v: rod przez ClanTitle
        internal static string Nm(Settlement s) { try { return s != null && s.Name != null ? s.Name.ToString() : "-"; } catch { return "?"; } }

        /// <summary>Stosunek gracza do bohatera slowami i liczba ("friendly (+24)").</summary>
        internal static string Rel(Hero h)
        {
            try
            {
                if (h == null || Hero.MainHero == null || h == Hero.MainHero) return "-";
                int r = CharacterRelationManager.GetHeroRelation(Hero.MainHero, h);
                string w = r >= 30 ? "a friend" : r >= 10 ? "friendly" : r > -10 ? "neutral" : r > -30 ? "cold" : "an enemy";
                return w + " (" + (r > 0 ? "+" : "") + r + ")";
            }
            catch { return "?"; }
        }

        internal static int RelTone(Hero h)
        {
            try { int r = h != null && Hero.MainHero != null ? CharacterRelationManager.GetHeroRelation(Hero.MainHero, h) : 0; return r >= 10 ? Gain : r <= -10 ? Loss : Plain; } catch { return Plain; }
        }

        /// <summary>Ludzie i walczacy partii wodzow krolestwa (do faktow sily) - tylko odczyt.</summary>
        internal static int FieldMen(IFaction f)
        {
            int n = 0;
            try
            {
                if (f == null) return 0;
                foreach (var w in f.WarPartyComponents)
                {
                    var mp = w != null ? w.MobileParty : null;
                    if (mp != null && mp.IsActive && mp.MemberRoster != null) n += mp.MemberRoster.TotalHealthyCount;
                }
            }
            catch { }
            return n;
        }

        internal static int Garrison(Settlement st)
        {
            try { var g = st != null && st.Town != null ? st.Town.GarrisonParty : null; return g != null && g.MemberRoster != null ? g.MemberRoster.TotalHealthyCount : 0; }
            catch { return 0; }
        }

        internal static int Fiefs(Clan c) { try { return c != null ? c.Fiefs.Count : 0; } catch { return 0; } }
        internal static int Fiefs(Kingdom k) { try { return k != null ? k.Fiefs.Count : 0; } catch { return 0; } }

        internal static int ClanMen(Clan c)
        {
            int n = 0;
            try
            {
                if (c == null) return 0;
                foreach (var w in c.WarPartyComponents)
                {
                    var mp = w != null ? w.MobileParty : null;
                    if (mp != null && mp.IsActive && mp.MemberRoster != null) n += mp.MemberRoster.TotalHealthyCount;
                }
            }
            catch { }
            return n;
        }

        internal static long PlayerGold() { try { return Hero.MainHero != null ? Hero.MainHero.Gold : 0; } catch { return 0; } }
        internal static int PlayerMen() { try { var mp = TaleWorlds.CampaignSystem.Party.MobileParty.MainParty; return mp != null && mp.MemberRoster != null ? mp.MemberRoster.TotalHealthyCount : 0; } catch { return 0; } }
    }
}
