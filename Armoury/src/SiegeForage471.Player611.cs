using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace Armoury
{
    /// <summary>
    /// 611-gracz-armie (Jeff 16.11: "jak jest oblezenie, to wojsko rabuje okoliczne wsie w celu zdobycia jedzenia"; zasada: AI te same zasady co gracz). FURAZ GRACZA POD OBLEZENIEM.
    /// DOWOD: 610 karmi tylko obozy AI (OneV2: lead.IsMainParty - return), a Acts471 wyklucza KAZDE oblezenie z graczem (wodz, druzyna w armii, obronca w osadzie) -
    /// gracz pod murami nie mial furazu wcale, a oboz AI oblegajacy osade z graczem w srodku nie furazowal (Out471: main.CurrentSettlement == st).
    /// ODTAD (klucz SiegeForagePlayerMenu):
    ///  - menu oblezenia gracza (menu_siege_strategies, gracz w obozie): "Send foragers (~N food, M men away 1 day)" - TEN SAM rachunek co 610 (Prepare: zapas do progu
    ///    gry 12 dob, oddzial wedlug udzwigu, granica FracMax, wsie w pol doby marszu, zwiad milicji i wroga) i TO SAMO uderzenie (Execute -> DistrictRaid.ForageStrike:
    ///    ludzie okregu, zboze, stado, towar, zloto sR, stan Looted, opinia -1 z notablami). Gracz wodzem obozu - karmi swoja armie; gracz w obozie AI - tylko siebie
    ///    (oboz AI furazuje sam, wedlug ForageRule611). Gracz decyduje, kiedy;
    ///  - oddzial poza obozem dobe (furaz dalszy 2): ludzie oddzialu RANNI do powrotu (nie walcza w szturmie ani w obronie obozu, sila obozu w oczach AI mniejsza),
    ///    powrot w ticku godzinowym (Hourly) - rannych tylu, ilu oznaczono (najwyzej tylu, ilu dalej rannych). Pamiec sesji: wczytanie gry w czasie nieobecnosci -
    ///    oddzial zostaje ranny i leczy sie zwyczajnie (bez straty ludzi);
    ///  - klucz SiegeForagePlayerAuto (domyslnie NIE): automat raz na dobe jak AI (ten sam rachunek), bez rozkazu z menu;
    ///  - druzyny nakarmione furazem obozu (610/611) przez 24 h nie biora furazu marszu (ScorchedEarth/Leaks310) - jeden furaz na dobe.
    /// Klucz NIE = jak 610 (gracz bez furazu, oboz AI z graczem w srodku tez). Wyjatki: potkniecia (Stumble).
    /// </summary>
    internal static partial class SiegeForage471
    {
        internal static bool PlayerMenuOn { get { var s = Settings.Current; return s != null && s.SiegeForagePlayerMenu && V2Active; } }
        internal static bool PlayerAutoOn { get { var s = Settings.Current; return s != null && s.SiegeForagePlayerAuto && PlayerMenuOn; } }

        // oddzial gracza poza obozem: rani (druzyna, wojownik, liczba) do godziny powrotu
        private sealed class PAway { public SiegeEvent Ev; public double Until; public int Men; public readonly List<KeyValuePair<MobileParty, KeyValuePair<CharacterObject, int>>> W = new List<KeyValuePair<MobileParty, KeyValuePair<CharacterObject, int>>>(); }
        private static PAway _pAway;
        // wynik ostatniego Execute gracza (do napisu i logu)
        private static string _pRepelledBy; private static readonly List<string> _pVills = new List<string>(); private static List<string> _pNames;
        private static int _pMen, _pLost; private static double _pD1;
        // druzyny nakarmione furazem obozu: godzina (24 h bez furazu marszu)
        private static readonly Dictionary<MobileParty, double> _fed = new Dictionary<MobileParty, double>();
        // napis menu: cache na godzine gry
        private static SiegeEvent _mEv; private static int _mHour = int.MinValue, _mMode; private static string _mText, _mTip; private static bool _mOk;

        private static void Reset611() { _pAway = null; _fed.Clear(); _pVills.Clear(); _pNames = null; _pRepelledBy = null; _mEv = null; _mHour = int.MinValue; }

        /// <summary>611: druzyna gracza liczona do furazu (aktywna, nie w bitwie, z taborem).</summary>
        private static bool MainFoodOk(MobileParty mp)
        {
            try { return mp != null && mp.IsActive && mp.MapEvent == null && mp.ItemRoster != null; } catch { return false; }
        }

        private static int HealthyRegulars(MobileParty mp)
        {
            try { var r = mp.MemberRoster; return r != null ? Math.Max(0, r.TotalRegulars - r.TotalWoundedRegulars) : 0; } catch { return 0; }
        }

        /// <summary>611: druzyna gracza w obozie tego oblezenia (nie wodz).</summary>
        private static bool PlayerIn(SiegeEvent ev)
        {
            var main = MobileParty.MainParty;
            return main != null && ev != null && ev.BesiegerCamp != null && main.BesiegerCamp == ev.BesiegerCamp && ev.BesiegerCamp.LeaderParty != main;
        }

        private static bool PlayerAway(SiegeEvent ev) { return _pAway != null && _pAway.Ev == ev && CampaignTime.Now.ToHours < _pAway.Until; }

        /// <summary>610/611: druzyny nakarmione furazem obozu (eaters planu) - ScorchedEarth ich nie karmi przez 24 h.</summary>
        private static void NoteFed(List<MobileParty> es, int[] qa0, int[] qa)
        {
            if (es == null) return;
            double now = CampaignTime.Now.ToHours;
            // recenzja 611 (B2): nakarmiona tylko druzyna, ktorej przydzial naprawde spadl (odparci przy pierwszej wsi albo koniec udzwigu - nie)
            for (int i = 0; i < es.Count; i++)
            {
                var mp = es[i];
                if (mp == null) continue;
                if (qa0 != null && qa != null && i < qa0.Length && i < qa.Length && qa[i] >= qa0[i]) continue;
                _fed[mp] = now;
            }
        }

        /// <summary>recenzja 611 (B1): druzyna w obozie oblezniczym - furaz marszu (Leaks310.ForageField) jej nie karmi; jedzenie tylko z furazu obozu 610/611.
        /// AI: gdy 610 czynny (V2Active); gracz: gdy menu 611 czynne (inaczej gracz nie ma zadnej drogi furazu - jak dotad 3.10). Watek glowny. Nie rzuca.</summary>
        internal static bool CampFedOnly(MobileParty mp)
        {
            try
            {
                var camp = mp != null ? mp.BesiegerCamp : null;
                if (camp == null || camp.SiegeEvent == null) return false;
                if (mp.IsMainParty) return PlayerMenuOn;
                // Integracja 277: druzyna AI w obozie gracza - oboz furazuje sam tylko z automatem (domyslnie NIE); bez niego zostaje furaz marszu
                var main = MobileParty.MainParty;
                if (main != null && camp.LeaderParty == main) return PlayerAutoOn;
                return V2Active;
            }
            catch { return false; }
        }

        /// <summary>611: druzyna dostala furaz obozu (610/611) w ostatnich 24 h - furaz marszu (ScorchedEarth/Leaks310) jej nie karmi. Watek glowny.</summary>
        internal static bool FedRecently(MobileParty mp)
        {
            double t;
            if (mp == null || _fed.Count == 0 || !_fed.TryGetValue(mp, out t)) return false;
            return CampaignTime.Now.ToHours - t < 24.0;
        }

        private static void PruneFed()
        {
            if (_fed.Count == 0) return;
            double now = CampaignTime.Now.ToHours;
            List<MobileParty> old = null;
            foreach (var kv in _fed) if (kv.Key == null || !kv.Key.IsActive || now - kv.Value >= 24.0) { if (old == null) old = new List<MobileParty>(); old.Add(kv.Key); }
            if (old != null) foreach (var mp in old) _fed.Remove(mp);
        }

        /// <summary>611: n zdrowych szeregowych druzyn oddzialu (wodz pierwszy, udzialem wedlug liczebnosci) rannych do powrotu - oddzial poza obozem nie walczy.</summary>
        private static void SendAway(SiegeEvent ev, List<MobileParty> parties, int n, double days)
        {
            Return(false);   // poprzedni oddzial (inne oblezenie) - wraca od razu
            var a = new PAway { Ev = ev, Until = CampaignTime.Now.ToHours + 24.0 * days };
            _pAway = a;
            if (parties == null || n <= 0) return;
            int all = 0;
            foreach (var mp in parties) all += HealthyRegulars(mp);
            if (all <= 0) return;
            int left = n;
            foreach (var mp in parties)
            {
                if (left <= 0) break;
                try
                {
                    var r = mp != null ? mp.MemberRoster : null;
                    if (r == null) continue;
                    int want = Math.Min(left, (int)Math.Ceiling(n * HealthyRegulars(mp) / (double)all)), k = 0;
                    for (int i = r.Count - 1; i >= 0 && k < want; i--)
                    {
                        var e = r.GetElementCopyAtIndex(i);
                        if (e.Character == null || e.Character.IsHero) continue;
                        int x = Math.Min(e.Number - e.WoundedNumber, want - k);
                        if (x <= 0) continue;
                        r.AddToCounts(e.Character, 0, false, x);
                        a.W.Add(new KeyValuePair<MobileParty, KeyValuePair<CharacterObject, int>>(mp, new KeyValuePair<CharacterObject, int>(e.Character, x)));
                        k += x;
                    }
                    left -= k; a.Men += k;
                }
                catch (Exception e) { Stumble("SendAway", e); }
            }
        }

        /// <summary>611: oddzial gracza wraca - zdejmuje rany oznaczone przy wyjsciu (najwyzej tyle, ilu tego wojownika dalej rannych).</summary>
        private static void Return(bool say)
        {
            var a = _pAway;
            if (a == null) return;
            _pAway = null;
            int back = 0;
            foreach (var w in a.W)
            {
                try
                {
                    var mp = w.Key; var ch = w.Value.Key;
                    var r = mp != null && mp.IsActive ? mp.MemberRoster : null;
                    if (r == null || ch == null) continue;
                    int i = r.FindIndexOfTroop(ch);
                    if (i < 0) continue;
                    int x = Math.Min(w.Value.Value, r.GetElementCopyAtIndex(i).WoundedNumber);
                    if (x <= 0) continue;
                    r.AddToCounts(ch, 0, false, -x);
                    back += x;
                }
                catch (Exception e) { Stumble("Return", e); }
            }
            if (LogOn) Log.Info("Furaz gracza (611): oddzial wrocil - " + back + " z " + a.Men + " ludzi znow zdolnych do walki (reszta polegla, wyleczona albo poza obozem).");
            if (say && back > 0) try { Log.Player("Your foragers are back in camp (" + back + " men).", false); } catch { }
        }

        /// <summary>611: tick godzinowy (ArmouryBehavior) - powrot oddzialu gracza po dobie albo po koncu oblezenia. Nie rzuca.</summary>
        internal static void Hourly()
        {
            try
            {
                var a = _pAway;
                if (a == null) return;
                bool over = a.Ev == null || a.Ev.BesiegedSettlement == null || a.Ev.BesiegedSettlement.SiegeEvent != a.Ev;
                if (over || CampaignTime.Now.ToHours >= a.Until) Return(true);
            }
            catch (Exception e) { Stumble("Hourly", e); }
        }

        /// <summary>611: oblezenie gracza dla menu - tryb 1 (wodz obozu) albo 2 (druzyna w obozie AI); null - gracz nie w obozie albo regula furazu nie pozwala.</summary>
        private static SiegeEvent PlayerSiegeOf(out int mode)
        {
            mode = 0;
            var main = MobileParty.MainParty;
            var camp = main != null ? main.BesiegerCamp : null;
            var ev = camp != null ? camp.SiegeEvent : null;
            if (ev == null || main.MapEvent != null || camp.LeaderParty == null) return null;
            string why = SiegeWalls.ForageRule611(ev);
            if (camp.LeaderParty == main) { if (why != "gracz") return null; mode = 1; }
            else { if (why != null) return null; mode = 2; }
            return ev;
        }

        /// <summary>611: warunek opcji menu oblezenia "Send foragers" (SiegeArmoury.AddMenus). Napis z rachunku Prepare (bez skutkow), cache na godzine. Nie rzuca.</summary>
        internal static bool MenuCondition(MenuCallbackArgs args)
        {
            try
            {
                args.optionLeaveType = GameMenuOption.LeaveType.Raid;
                if (!PlayerMenuOn) return false;
                int mode;
                var ev = PlayerSiegeOf(out mode);
                var grain = DefaultItems.Grain;
                if (ev == null || grain == null) return false;
                int hour = (int)CampaignTime.Now.ToHours;
                if (PlayerAway(ev))
                {
                    _mText = "Send foragers (still out)"; _mTip = "Your foragers are still out. They return within a day."; _mOk = false; _mHour = int.MinValue;
                }
                else if (_mEv != ev || _mHour != hour || _mMode != mode)
                {
                    _mEv = ev; _mHour = hour; _mMode = mode;
                    string pl, en;
                    var c = Prepare(ev, grain, mode, false, out pl, out en);
                    if (c == null) { _mText = "Send foragers"; _mTip = en ?? "Foragers can't go out now."; _mOk = false; }
                    else
                    {
                        int n = (int)Math.Max(0.0, Math.Min(c.Want, Math.Min(c.PlanGrain, Math.Floor(c.Men * c.CarryMan / c.Gw))));
                        _mText = "Send foragers (~" + n + " food, " + c.Men + " men away " + (c.Days > 1.0 ? "2 days" : "1 day") + ")";
                        _mTip = "They raid " + c.Plan.Count + (c.Plan.Count == 1 ? " village" : " villages") + " nearby for grain, herds, goods and coin. The men count as wounded until they return. Village notables will resent you.";
                        _mOk = true;
                    }
                }
                MBTextManager.SetTextVariable("ARM_FORAGE_TEXT", _mText);
                args.Tooltip = new TextObject("{=!}" + _mTip);
                if (!_mOk) args.IsEnabled = false;
                return true;
            }
            catch (Exception e) { Stumble("MenuCondition", e); return false; }
        }

        /// <summary>611: skutek opcji menu - oddzial wychodzi teraz. Bez SwitchToMenu (menu oczekiwania - CLAUDE.md), tylko odswiezenie opcji. Nie rzuca.</summary>
        internal static void MenuConsequence(MenuCallbackArgs args)
        {
            try
            {
                int mode;
                var ev = PlayerSiegeOf(out mode);
                if (ev != null && !PlayerAway(ev)) Player(ev, DefaultItems.Grain, mode, "menu");
            }
            catch (Exception e) { Stumble("MenuConsequence", e); }
            _mHour = int.MinValue;
            try { var cc = Campaign.Current; if (cc != null && cc.CurrentMenuContext != null) cc.GameMenuManager.RefreshMenuOptions(cc.CurrentMenuContext); } catch (Exception e) { Stumble("MenuRefresh", e); }
        }

        /// <summary>611: automat (SiegeForagePlayerAuto) z Daily - ten sam rachunek co AI, bez menu.</summary>
        private static void PlayerAuto(SiegeEvent ev, ItemObject grain, int mode)
        {
            try { if (!PlayerAway(ev)) Player(ev, grain, mode, "automat"); }
            catch (Exception e) { Stumble("PlayerAuto", e); }
        }

        /// <summary>611: furaz gracza - Prepare (bez licznikow 610) i Execute, napis i linia "Furaz gracza (611)". Rzuca.</summary>
        private static void Player(SiegeEvent ev, ItemObject grain, int mode, string how)
        {
            if (grain == null) return;
            string pl, en;
            var c = Prepare(ev, grain, mode, false, out pl, out en);
            string tag = ev.BesiegedSettlement != null ? ev.BesiegedSettlement.StringId + " (" + ev.BesiegedSettlement.Name + ")" : "?";
            if (c == null)
            {
                if (LogOn) Log.Info("Furaz gracza (611): oblezenie " + tag + " | " + how + " | oddzial nie wychodzi: " + (pl ?? en ?? "-") + ".");
                if (how == "menu" && en != null) try { Log.Player(en, false); } catch { }
                return;
            }
            _pRepelledBy = null; _pVills.Clear(); _pNames = null; _pMen = _pLost = 0; _pD1 = c.D0;
            var o = Execute(c, false, null);
            if (LogOn)
            {
                var b = new StringBuilder(400);
                b.Append("Furaz gracza (611): oblezenie ").Append(tag).Append(" | ").Append(how).Append(mode == 1 ? ", gracz wodzem obozu" : ", druzyna gracza w obozie AI")
                 .Append(" | zapas ").Append(F(c.D0, "0.00")).Append(" -> ").Append(F(_pD1, "0.00")).Append(" dob (prog ").Append(F(c.Thr, "0")).Append(')')
                 .Append(" | oddzial ").Append(_pMen).Append(" ludzi (ranni do powrotu ").Append(_pAway != null ? _pAway.Men : 0).Append(", ").Append(F(c.Days, "0")).Append(" dob), wsie [")
                 .Append(_pNames != null ? string.Join(", ", _pNames) : "").Append("], polegli ").Append(_pLost)
                 .Append(" | zboze ").Append(o.Grain).Append(" szt., stado ").Append(o.Herd).Append(", towar ").Append(o.Goods).Append(" szt. (spalone ").Append(o.Burn).Append("), zloto ").Append(o.Gold)
                 .Append(" | ludzie okregu trafieni ").Append(F(o.Hit, "0.0")).Append(", wypalone ").Append(o.Looted).Append(" | bilans przybylo-ubylo ").Append(F(o.Bal, "0.0"));
                if (c.Extra != null) b.Append(" | ").Append(c.Extra);
                Log.Info(b.Append('.').ToString());
            }
            try
            {
                if (_pVills.Count > 0)
                    Log.Player("Foragers took " + o.Grain + " grain, " + o.Herd + " stock, " + o.Goods + " goods and " + o.Gold + " coin from " + string.Join(", ", _pVills.ToArray()) + ".", false);
                if (_pRepelledBy != null) Log.Player("The militia of " + _pRepelledBy + " drove off your foragers" + (_pLost > 0 ? " (" + _pLost + " dead)." : "."), true);
            }
            catch { }
        }
    }
}
