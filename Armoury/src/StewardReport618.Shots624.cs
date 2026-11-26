using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 624m-g - zdjecia porzadku menu osad (projekt ekrany624/projekt-menu-osad.md rozdz. 4, zadanie G) pod ta sama flaga co 618/619/622/623
    /// (CrashScribe\armoury-raport618.flag, autotest LogGate 1/2), etapy 200-209, po zdjeciach gornej nakladki 623p (etapy 195-199 i 210-239 maja inne paczki).
    /// Menu osad stoja tylko w osadzie, wiec autotest SAM WJEZDZA (tylko pod flaga, na kopii zapisu): druzyna gracza stawiana pod brama osady
    /// (najpierw osada gracza, inaczej najblizsza nie wroga, bez oblezenia i rabunku) i EncounterManager.StartSettlementEncounter - jak wjazd gracza;
    /// na koniec wyjazd (PlayerEncounter.LeaveSettlement + Finish) i druzyna z powrotem na miejsce sprzed testu. Gracz juz w osadzie - bez wjazdu.
    ///  200: menu miasta, wierzch (raport618-menu624-[uklad]-miasto; linia: widoczne opcje, czy na wierzchu stoja wejscia BK / Living Economy);
    ///  201: Town affairs (-miasto-affairs; liczba pozycji bez "Back", najwyzej 7);
    ///  202: The town's books, kazda zakladka (-ksiegi-[n]);  203: The council's purse, kazda zakladka (-kasa-[n]);
    ///  204: Rule of the town (tylko miasto gracza, inaczej linia "POMINIETE");  205: wybor BEE Market rules na karcie (zadanie D, -bee-rynek);
    ///  206: okno BK Demesne (zadanie E, -bk-demesne-pergamin / -oryginal), zamykane przez BK UIManager.CloseUI;
    ///  207: Castle affairs i Barracks (-zamek-affairs, -zamek-barracks);  208: Village affairs i karta District (-wies-affairs, -okreg-[n]);
    ///  209: sprawdzenia bez zdjec - powroty "Back" ze starych menu BEE / BK i naprawy RB (w kazdej osadzie: wejscie, potem pierwsza widoczna opcja wyjscia;
    ///       przy ukladzie 624 ma wrocic do menu, z ktorego weszlismy) i linia "nic nie zginelo" z SettleMenus624; uklad w nazwach plikow (624 albo 623) -
    ///       ten sam przebieg z kluczem Settlement Affairs 624 = NIE (osobne wczytanie) daje zdjecia ukladu 623 do porownania.
    /// Kazdy krok w try: wyjatek - linia logu, karta zamknieta, dalej kolejny etap; na koncu zawsze wyjazd i powrot druzyny. Zdjecie czeka, az para zdjec
    /// karty menu 623a albo zdjecie nakladki 623p bez stylu sie skonczy (inaczej uklad chwilowo inny niz klucz).
    /// </summary>
    internal static partial class StewardReport618
    {
        private const string P624 = "zdjecia menu osad (624m-g): ";

        private sealed class Step624
        {
            public int Stage;
            public string Name;
            public Func<int, float> Run;   // >= 0: dalej po tylu s; float.NaN: ten sam krok za 0,5 s (argument = proba); < 0: pomin reszte etapu (albo do _s624SkipTo)
        }

        private static WeakReference<Campaign> _settleFor624;
        private static List<Step624> _s624Steps;
        private static int _s624I, _s624Try, _s624SkipTo, _s624Tab;
        private static bool _s624Moved, _s624Entered;
        private static CampaignVec2 _s624From;
        private static string _s624Card;
        private static readonly List<string> _s624Notes = new List<string>();

        /// <summary>Wolane z lancucha etapow (StewardReport618.cs) po 623p: true raz na kampanie - wtedy etap 200.</summary>
        private static bool SettleShotsPending624()
        {
            var c = Campaign.Current;
            if (c == null) return false;
            Campaign had;
            if (_settleFor624 != null && _settleFor624.TryGetTarget(out had) && ReferenceEquals(had, c)) return false;
            _settleFor624 = new WeakReference<Campaign>(c);
            _s624Steps = null; _s624I = 0; _s624Try = 0; _s624SkipTo = 0; _s624Tab = 0; _s624Moved = false; _s624Entered = false; _s624Card = null;
            _s624Notes.Clear();
            return true;
        }

        private static void SettleShotStep624()
        {
            if (_s624Steps == null) { _s624Steps = Steps624(); _s624I = 0; _s624Try = 0; }
            if (_s624I >= _s624Steps.Count)
            {
                _s624Steps = null;
                _shotStage = 99; _shotAt = _shotClock + 1.0f;
                return;
            }
            var s = _s624Steps[_s624I];
            _shotStage = s.Stage;
            float r;
            if (_s624Try == 0) { MouseAway299(); ClearMsgs299(); }   // 299r1 recenzja (7): kursor w rogu, czyste komunikaty przed kazdym krokiem lancucha 624
            try { r = s.Run(_s624Try); }
            catch (Exception e)
            {
                Stumble("Shots624 " + s.Name, e);
                Log.Info(P + P624 + "etap " + s.Stage + " (" + s.Name + ") przerwany wyjatkiem " + e.GetType().Name + " - karta zamknieta, dalej nastepny etap.");
                CloseCards624();
                r = -1f;
            }
            if (float.IsNaN(r)) { _s624Try++; _shotAt = _shotClock + 0.5f; return; }
            _s624Try = 0;
            if (r < 0)
            {
                int st = s.Stage, to = _s624SkipTo;
                _s624SkipTo = 0;
                _s624I++;
                while (_s624I < _s624Steps.Count && _s624Steps[_s624I].Stage < 209 && (to > 0 ? _s624Steps[_s624I].Stage < to : _s624Steps[_s624I].Stage == st)) _s624I++;
                r = 0.5f;
            }
            else _s624I++;
            _shotStage = _s624I < _s624Steps.Count ? _s624Steps[_s624I].Stage : 209;
            _shotAt = _shotClock + Math.Max(0.2f, r);
        }

        private static void Add624(List<Step624> l, int stage, string name, Func<int, float> run) { l.Add(new Step624 { Stage = stage, Name = name, Run = run }); }

        private static string Lay624 { get { return SettleMenus624.On ? "624" : "623"; } }

        private static List<Step624> Steps624()
        {
            var l = new List<Step624>();
            string TA = TownMenus.MenuAffairs, CA = CastleMenus.MenuAffairs, VA = VillageMenus.MenuAffairs;

            // ---------------------------------------------------------------- 200: miasto, wierzch
            Add624(l, 200, "wjazd do miasta", t =>
            {
                Log.Info(P + P624 + "start - uklad " + Lay624 + " (klucz Settlement Affairs 624 " + (Settle624.AffairsOn ? "TAK" : "NIE") + ", porzadek 623 miasto/zamek/wies "
                         + (TownMenus.IsOn ? "tak" : "NIE") + "/" + (CastleMenus.IsOn ? "tak" : "NIE") + "/" + (VillageMenus.IsOn ? "tak" : "NIE") + ").");
                string why = Enter624(s => s.IsTown, "town");
                if (why != null) { Log.Info(P + P624 + "miasto (etapy 200-206) POMINIETE: " + why + "."); _s624SkipTo = 207; return -1f; }
                return 0.5f;
            });
            Add624(l, 200, "menu miasta", t => WaitMenu624(t, "town", 207));
            Add624(l, 200, "zdjecie wierzchu", t =>
            {
                if (Busy624(t)) return float.NaN;
                int n;
                string vis = Visible624("town", out n);
                bool bk = vis.Contains("bannerkings"), bee = vis.Contains("bee_");
                Log.Info(P + P624 + "200 wierzch miasta (" + n + " opcji bez wyjscia: " + vis + ") - wejscia BK " + (bk ? "SA" : "brak") + ", Living Economy " + (bee ? "SA" : "brak")
                         + ", Your house " + (vis.Contains("arm624_tm_house") ? "jest" : "brak (bez domu i bez kupna albo uklad 623)") + ": " + Shot("menu624-" + Lay624 + "-miasto") + ".");
                return 0.5f;
            });

            // ---------------------------------------------------------------- 201: Town affairs
            Add624(l, 201, "Town affairs", t => Go624(TA) ? 2.0f : Skip624("201 Town affairs - menu " + TA + " nie weszlo (teraz " + (Cur624() ?? "-") + ")"));
            Add624(l, 201, "zdjecie Town affairs", t =>
            {
                if (Busy624(t)) return float.NaN;
                int n;
                string vis = Visible624(TA, out n);
                Log.Info(P + P624 + "201 Town affairs (" + n + " pozycji bez Back - " + (n <= 7 ? "OK, najwyzej 7" : "ZA DUZO, wiecej niz 7") + ": " + vis + "): "
                         + Shot("menu624-" + Lay624 + "-miasto-affairs") + ".");
                return 0.5f;
            });

            // ---------------------------------------------------------------- 202 / 203: karty C
            AddCard624(l, 202, TA, Settle624.BooksTown, "ksiegi");
            AddCard624(l, 203, TA, Settle624.PurseTown, "kasa");

            // ---------------------------------------------------------------- 204: Rule of the town
            Add624(l, 204, "Rule of the town", t =>
            {
                var st = Settlement.CurrentSettlement;
                if (st == null || st.OwnerClan != Clan.PlayerClan)
                {
                    Log.Info(P + P624 + "204 Rule of the town POMINIETE: " + (st != null ? st.Name + " nie jest miastem gracza" : "brak osady") + " (wejscie tylko dla wlasciciela).");
                    return 0.5f;
                }
                if (!SettleMenus624.On) { Log.Info(P + P624 + "204 Rule of the town POMINIETE: uklad 623 (podmenu Rule nie dziala)."); return 0.5f; }
                if (!Go624(SettleMenus624.TownRule)) return Skip624("204 Rule of the town - menu nie weszlo (teraz " + (Cur624() ?? "-") + ")");
                return 2.0f;
            });
            Add624(l, 204, "zdjecie Rule", t =>
            {
                if (Cur624() != SettleMenus624.TownRule) return 0.2f;
                if (Busy624(t)) return float.NaN;
                int n;
                string vis = Visible624(SettleMenus624.TownRule, out n);
                Log.Info(P + P624 + "204 Rule of the town (" + n + ": " + vis + "): " + Shot("menu624-" + Lay624 + "-miasto-rule") + ".");
                return 0.5f;
            });

            // ---------------------------------------------------------------- 205: BEE Market rules na karcie
            Add624(l, 205, "BEE Market rules", t =>
            {
                CloseCards624();
                string why = ClickAny624("bee_town_policy");
                if (why != null) { Log.Info(P + P624 + "205 BEE Market rules POMINIETE: " + why + "."); return -1f; }
                return 1.0f;
            });
            Add624(l, 205, "zdjecie BEE Market rules", t =>
            {
                bool game = false;
                try { game = InformationManager.IsAnyInquiryActive(); } catch { }
                bool card = Card5.IsOpen;
                if (!card && !game && t < 16) return float.NaN;
                if (Busy624(t)) return float.NaN;
                Log.Info(P + P624 + "205 BEE Market rules - " + (card ? "na karcie (" + (Card5.Key ?? "-") + ")" : game ? "OKNO GRY (karta nie przejela - klucz Other Mods Choice Windows As Card albo zapas)" : "nic sie nie otworzylo (menu " + (Cur624() ?? "-") + ")")
                         + ": " + Shot("menu624-" + Lay624 + "-bee-rynek") + ".");
                CloseCards624();
                return 1.0f;
            });

            // ---------------------------------------------------------------- 206: okno BK Demesne
            Add624(l, 206, "okno BK Demesne", t =>
            {
                CloseCards624();
                if (SettleMenus624.On && Settlement.CurrentSettlement != null && Settlement.CurrentSettlement.OwnerClan == Clan.PlayerClan) Go624(SettleMenus624.TownRule);
                string why = ClickAny624("manage_demesne");
                if (why != null) { Log.Info(P + P624 + "206 okno BK Demesne POMINIETE: " + why + "."); return -1f; }
                return 3.0f;
            });
            Add624(l, 206, "zdjecie BK Demesne", t =>
            {
                if (Busy624(t)) return float.NaN;
                Log.Info(P + P624 + "206 okno BK Demesne (klucz Banner Kings Windows On Parchment " + (Settle624.BkWindowsParchment ? "TAK" : "NIE - oryginal") + "; " + BkParch624.StatusText + "): "
                         + Shot("menu624-" + Lay624 + "-bk-demesne-" + (Settle624.BkWindowsParchment ? "pergamin" : "oryginal")) + ".");
                Log.Info(P + P624 + "206 okno BK zamkniete: " + CloseBk624() + ".");
                return 1.0f;
            });
            Add624(l, 206, "powroty w miescie", t =>
            {
                CloseCards624();
                Backs624("miasto", TA, "bee_town_root", "bannerkings_submenu");
                return 0.5f;
            });
            Add624(l, 206, "wyjazd z miasta", t => { Leave624(); return 1.5f; });

            // ---------------------------------------------------------------- 207: zamek
            Add624(l, 207, "wjazd do zamku", t =>
            {
                string why = Enter624(s => s.IsCastle, "castle");
                if (why != null) { Log.Info(P + P624 + "207 zamek POMINIETY: " + why + "."); return -1f; }
                return 0.5f;
            });
            Add624(l, 207, "menu zamku", t => WaitMenu624(t, "castle", 208));
            Add624(l, 207, "Castle affairs", t => Go624(CA) ? 2.0f : Skip624("207 Castle affairs - menu " + CA + " nie weszlo (teraz " + (Cur624() ?? "-") + ")"));
            Add624(l, 207, "zdjecie Castle affairs", t =>
            {
                if (Busy624(t)) return float.NaN;
                int n;
                string vis = Visible624(CA, out n);
                Log.Info(P + P624 + "207 Castle affairs (" + n + " pozycji bez Back" + (n <= 7 ? "" : " - ZA DUZO") + ": " + vis + "; wierzch zamku: " + Visible624("castle", out n) + "): "
                         + Shot("menu624-" + Lay624 + "-zamek-affairs") + ".");
                return 0.5f;
            });
            Add624(l, 207, "Barracks", t => Go624(CastleMenus.MenuBarracks) ? 2.0f : Skip624("207 Barracks - menu nie weszlo (teraz " + (Cur624() ?? "-") + ")"));
            Add624(l, 207, "zdjecie Barracks", t =>
            {
                if (Busy624(t)) return float.NaN;
                int n;
                string vis = Visible624(CastleMenus.MenuBarracks, out n);
                Log.Info(P + P624 + "207 Barracks (" + n + ": " + vis + "): " + Shot("menu624-" + Lay624 + "-zamek-barracks") + ".");
                return 0.5f;
            });
            Add624(l, 207, "powroty w zamku", t =>
            {
                Backs624("zamek", CA, "bee_castle_root", "bannerkings_castle_submenu");
                BackRb624();
                return 0.5f;
            });
            Add624(l, 207, "wyjazd z zamku", t => { Leave624(); return 1.5f; });

            // ---------------------------------------------------------------- 208: wies
            Add624(l, 208, "wjazd do wsi", t =>
            {
                string why = Enter624(s => s.IsVillage && s.Village != null && s.Village.VillageState == Village.VillageStates.Normal, "village");
                if (why != null) { Log.Info(P + P624 + "208 wies POMINIETA: " + why + "."); return -1f; }
                return 0.5f;
            });
            Add624(l, 208, "menu wsi", t => WaitMenu624(t, "village", 209));
            Add624(l, 208, "Village affairs", t => Go624(VA) ? 2.0f : Skip624("208 Village affairs - menu " + VA + " nie weszlo (teraz " + (Cur624() ?? "-") + ")"));
            Add624(l, 208, "zdjecie Village affairs", t =>
            {
                if (Busy624(t)) return float.NaN;
                int n;
                string vis = Visible624(VA, out n);
                Log.Info(P + P624 + "208 Village affairs (" + n + " pozycji bez Back" + (n <= 7 ? "" : " - ZA DUZO") + ": " + vis + "): " + Shot("menu624-" + Lay624 + "-wies-affairs") + ".");
                return 0.5f;
            });
            AddCard624(l, 208, VA, Settle624.DistrictVillage, "okreg");
            Add624(l, 208, "powroty we wsi", t =>
            {
                CloseCards624();
                Backs624("wies", VA, "bee_village_root", "bannerkings_village_submenu");
                return 0.5f;
            });
            Add624(l, 208, "wyjazd ze wsi", t => { Leave624(); return 1.5f; });

            // ---------------------------------------------------------------- 209: sprawdzenia i sprzatanie (zawsze)
            Add624(l, 209, "sprawdzenia", t =>
            {
                CloseCards624();
                Leave624();
                if (_s624Moved)
                {
                    try
                    {
                        var mp = MobileParty.MainParty;
                        if (mp != null && mp.CurrentSettlement == null) { mp.Position = _s624From; mp.SetMoveModeHold(); }
                        Log.Info(P + P624 + "druzyna z powrotem na miejscu sprzed testu.");
                    }
                    catch (Exception e) { Stumble("Shots624 powrot druzyny", e); }
                    _s624Moved = false;
                }
                Log.Info(P + P624 + "209 sprawdzenia (uklad " + Lay624 + "): nic nie zginelo - " + (SettleMenus624.LostNote ?? "brak linii (uklad 624 nie budowany w tej sesji)")
                         + " | powroty: " + (_s624Notes.Count > 0 ? string.Join("; ", _s624Notes.ToArray()) : "brak sprawdzen")
                         + " | menu oczekiwania BK (wait_leave) - bez sprawdzenia w autotescie (wymaga rozpoczecia czynnosci BK z czasem)"
                         + " | uklad 623 bez strat: ten sam przebieg z kluczem Settlement Affairs 624 = NIE (osobne wczytanie) - zdjecia raport618-menu624-623-*.");
                Log.Info(P + P624 + "gotowe (CrashScribe\\zdjecia\\raport618: menu624-" + Lay624 + "-miasto, -miasto-affairs, -ksiegi-[n], -kasa-[n], -miasto-rule, -bee-rynek, -bk-demesne-*,"
                         + " -zamek-affairs, -zamek-barracks, -wies-affairs, -okreg-[n]; pominiete etapy maja linie POMINIETE).");
                return 1.0f;
            });
            return l;
        }

        // ------------------------------------------------------------ karta z zakladkami (zadanie C): kazda zakladka osobne zdjecie

        private static void AddCard624(List<Step624> l, int stage, string menu, string optId, string name)
        {
            Add624(l, stage, "karta " + name, t =>
            {
                CloseCards624();
                _s624Card = null;
                if (Cur624() != menu && !Go624(menu)) return Skip624(stage + " karta " + name + " - menu " + menu + " nie weszlo");
                var o = Opt624(menu, optId);
                if (o == null) { Log.Info(P + P624 + stage + " karta " + name + " POMINIETA: opcji " + optId + " nie ma w " + menu + " (uklad 623 albo klucz karty NIE)."); return -1f; }
                bool en;
                if (!Shown624(o, out en) || !en) { Log.Info(P + P624 + stage + " karta " + name + " POMINIETA: opcja " + optId + " " + (en ? "niewidoczna" : "wyszarzona") + " (klucz karty albo brak zakladek)."); return -1f; }
                Click624(o);
                _s624Tab = 0;
                return 0.5f;
            });
            Add624(l, stage, "karta " + name + " otwarta", t =>
            {
                if (!Card5.IsOpen)
                {
                    if (t < 12) return float.NaN;
                    Log.Info(P + P624 + stage + " karta " + name + " nie otworzyla sie w 6 s (zapas: stare okno?) - bez zdjec.");
                    CloseCards624();
                    return -1f;
                }
                _s624Card = Card5.Key;
                return 1.5f;
            });
            Add624(l, stage, "karta " + name + " zakladki", t =>
            {
                var vm = Card5.Current;
                if (!Card5.IsOpen || vm == null || Card5.Key != _s624Card) { Log.Info(P + P624 + stage + " karta " + name + " zamknieta przed zdjeciem zakladki " + _s624Tab + "."); return 0.5f; }
                if (vm.TabIndex != _s624Tab && !(_s624Tab == 0 && vm.TabIndex < 0))   // karta bez zakladek - jedno zdjecie
                {
                    if (t == 0) { vm.SelectTab(_s624Tab); }
                    if (vm.TabIndex != _s624Tab)
                    {
                        Log.Info(P + P624 + stage + " karta " + name + " - zakladek " + _s624Tab + " (ostatnia sfotografowana " + (_s624Tab - 1) + ").");
                        CloseCards624();
                        return 1.0f;
                    }
                    return float.NaN;   // nowa zakladka - zdjecie po 0,5 s+
                }
                if (t < 3 && _s624Tab > 0) return float.NaN;
                if (Busy624(t)) return float.NaN;
                Log.Info(P + P624 + stage + " karta " + name + ", zakladka " + _s624Tab + ": " + Shot("menu624-" + Lay624 + "-" + name + "-" + _s624Tab) + ".");
                _s624Tab++;
                _s624I--;   // ten sam krok jeszcze raz (nastepna zakladka); SettleShotStep624 zwiekszy indeks
                return 0.5f;
            });
        }

        // ------------------------------------------------------------ pomocnicze

        private static float Skip624(string why) { Log.Info(P + P624 + why + " - dalej nastepny etap."); return -1f; }

        /// <summary>Para zdjec karty menu 623a albo zdjecie nakladki 623p bez stylu w toku - czekamy (najwyzej 12 s), zeby uklad byl ten z klucza.</summary>
        private static bool Busy624(int t) { return t < 24 && (_pairMenu623 != null || _goraOffKind623 != null); }

        private static string Cur624()
        {
            try
            {
                var mc = Campaign.Current != null ? Campaign.Current.CurrentMenuContext : null;
                return mc != null && mc.GameMenu != null ? mc.GameMenu.StringId : null;
            }
            catch { return null; }
        }

        private static bool Go624(string menu)
        {
            try
            {
                if (Campaign.Current == null || Campaign.Current.CurrentMenuContext == null) return false;
                if (Campaign.Current.GameMenuManager.GetGameMenu(menu) == null) return false;
                GameMenu.SwitchToMenu(menu);
            }
            catch (Exception e) { Stumble("Shots624 menu " + menu, e); }
            return Cur624() == menu;
        }

        private static GameMenuOption Opt624(string menu, string id)
        {
            var gm = Campaign.Current != null ? Campaign.Current.GameMenuManager.GetGameMenu(menu) : null;
            if (gm == null) return null;
            foreach (var o in gm.MenuOptions) if (o != null && o.IdString == id) return o;
            return null;
        }

        private static bool Shown624(GameMenuOption o, out bool enabled)
        {
            enabled = false;
            if (o == null) return false;
            var mc = Campaign.Current != null ? Campaign.Current.CurrentMenuContext : null;
            var a = new MenuCallbackArgs(mc, o.Text);
            bool r;
            try { r = o.OnCondition == null || o.OnCondition(a); }
            catch (Exception e) { Stumble("Shots624 warunek " + o.IdString, e); return false; }
            enabled = a.IsEnabled;
            return r;
        }

        private static void Click624(GameMenuOption o)
        {
            var mc = Campaign.Current != null ? Campaign.Current.CurrentMenuContext : null;
            if (o == null || o.OnConsequence == null || mc == null) return;
            o.OnConsequence(new MenuCallbackArgs(mc, o.Text));
        }

        /// <summary>Widoczne opcje menu (bez wyjscia): id po przecinku; n - ich liczba.</summary>
        private static string Visible624(string menu, out int n)
        {
            n = 0;
            var gm = Campaign.Current != null ? Campaign.Current.GameMenuManager.GetGameMenu(menu) : null;
            if (gm == null) return "brak menu " + menu;
            var ids = new List<string>();
            foreach (var o in gm.MenuOptions)
            {
                bool en;
                if (o == null || !Shown624(o, out en)) continue;
                if (o.IsLeave) continue;
                n++;
                ids.Add(o.IdString + (en ? "" : " (szara)"));
            }
            return string.Join(", ", ids.ToArray());
        }

        /// <summary>Opcja po id w dowolnym menu (po przenosinach B) - klik w menu, w ktorym stoi (najpierw przejscie do niego). null - zrobione; inaczej powod.</summary>
        private static string ClickAny624(string id)
        {
            var o = Settle624.FindOption(id);
            if (o == null) return "opcji " + id + " nie ma (mod nie wczytany albo inna wersja)";
            string host = HostOf624(o);
            if (host != null && Cur624() != host && !Go624(host)) return "menu " + host + " nie weszlo";
            bool en;
            if (!Shown624(o, out en)) return "opcja " + id + " niewidoczna w " + (host ?? "?") + " (warunek moda, np. tylko wlasciciel)";
            if (!en) return "opcja " + id + " wyszarzona w " + (host ?? "?");
            Click624(o);
            return null;
        }

        private static string HostOf624(GameMenuOption o)
        {
            try
            {
                var mgr = Campaign.Current != null ? Campaign.Current.GameMenuManager : null;
                var f = AccessTools.Field(typeof(GameMenuManager), "_gameMenus");
                var menus = mgr != null && f != null ? f.GetValue(mgr) as IDictionary : null;
                if (menus == null) return null;
                foreach (DictionaryEntry kv in menus)
                {
                    var m = kv.Value as GameMenu;
                    if (m == null) continue;
                    foreach (var x in m.MenuOptions) if (ReferenceEquals(x, o)) return m.StringId;
                }
            }
            catch (Exception e) { Stumble("Shots624 HostOf", e); }
            return null;
        }

        private static float WaitMenu624(int t, string menu, int skipTo)
        {
            string cur = Cur624();
            if (cur == menu) return 2.0f;
            // 289 (at-623z2: "menu town nie stanelo w 12 s (teraz town_wait_menus)"): gracz czeka w osadzie (menu oczekiwania autotestu) - wyjscie
            // z czekania tak jak opcja gry "Stop waiting" (SwitchToMenu na menu osady), raz po ok. 1 s
            if (t == 2 && cur != null && cur != menu && cur.IndexOf("wait", StringComparison.Ordinal) >= 0)
            {
                try { GameMenu.SwitchToMenu(menu); Log.Info(P + P624 + "menu " + cur + " (czekanie) -> " + menu + " (jak Stop waiting)."); }
                catch (Exception e) { Stumble("Shots624 WaitMenu", e); }
            }
            if (t < 24) return float.NaN;
            Log.Info(P + P624 + "menu " + menu + " nie stanelo w 12 s (teraz " + (cur ?? "brak menu") + ") - etapy do " + skipTo + " POMINIETE.");
            Leave624();
            _s624SkipTo = skipTo;
            return -1f;
        }

        /// <summary>Wjazd do osady danego rodzaju (gracz juz w takiej - bez wjazdu). null - w drodze; inaczej powod.</summary>
        private static string Enter624(Func<Settlement, bool> kind, string menu)
        {
            var mp = MobileParty.MainParty;
            if (mp == null || Hero.MainHero == null) return "brak druzyny gracza";
            var here = Settlement.CurrentSettlement ?? mp.CurrentSettlement;
            if (here != null && kind(here)) { Log.Info(P + P624 + "gracz juz w " + here.Name + " - bez wjazdu."); return null; }
            if (here != null || PlayerEncounter.Current != null) Leave624();
            if (mp.MapEvent != null || mp.SiegeEvent != null || mp.Army != null && mp.Army.LeaderParty != mp) return "druzyna w bitwie, oblezeniu albo w cudzej armii";
            var mf = Hero.MainHero.MapFaction;
            Vec2 at = mp.Position.ToVec2();
            Settlement best = null;
            float bestD = float.MaxValue;
            bool bestOwn = false;
            foreach (var s in Settlement.All)
            {
                try
                {
                    if (s == null || !kind(s) || s.IsUnderSiege || s.IsUnderRaid) continue;
                    if (mf != null && s.MapFaction != null && s.MapFaction != mf && mf.IsAtWarWith(s.MapFaction)) continue;
                    bool own = s.OwnerClan == Clan.PlayerClan;
                    float d = s.GatePosition.ToVec2().DistanceSquared(at);
                    if (best == null || (own && !bestOwn) || (own == bestOwn && d < bestD)) { best = s; bestD = d; bestOwn = own; }
                }
                catch { }
            }
            if (best == null) return "brak osady (" + menu + ") bez wojny, oblezenia i rabunku";
            if (!_s624Moved) { _s624From = mp.Position; _s624Moved = true; }
            mp.Position = best.GatePosition;
            EncounterManager.StartSettlementEncounter(mp, best);
            _s624Entered = true;
            Log.Info(P + P624 + "wjazd autotestu do " + best.Name + " (" + best.StringId + (bestOwn ? ", osada gracza" : "") + ") - druzyna pod brama, spotkanie jak przy wjezdzie gracza.");
            return null;
        }

        private static void Leave624()
        {
            CloseCards624();
            if (!_s624Entered) return;
            try
            {
                if (PlayerEncounter.Current != null)
                {
                    if (MobileParty.MainParty != null && MobileParty.MainParty.CurrentSettlement != null) PlayerEncounter.LeaveSettlement();
                    PlayerEncounter.Finish(true);
                }
                else if (MobileParty.MainParty != null && MobileParty.MainParty.CurrentSettlement != null) PlayerEncounter.LeaveSettlement();
                Log.Info(P + P624 + "wyjazd autotestu z osady.");
            }
            catch (Exception e) { Stumble("Shots624 wyjazd", e); }
            _s624Entered = false;
        }

        private static void CloseCards624()
        {
            try { if (Card5Ask.AnyActive()) Card5Ask.Hide(); } catch (Exception e) { Stumble("Shots624 Card5Ask.Hide", e); }
            try { if (Card5.IsOpen) Card5.Close("autotest 624m-g"); } catch (Exception e) { Stumble("Shots624 Card5.Close", e); }
        }

        private static string CloseBk624()
        {
            try
            {
                var t = AccessTools.TypeByName("BannerKings.UI.UIManager");
                if (t == null) return "brak BK";
                var pi = t.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                var inst = pi != null ? pi.GetValue(null, null) : null;
                var m = t.GetMethod("CloseUI", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (inst == null || m == null) return "brak UIManager.CloseUI";
                m.Invoke(inst, null);
                return "UIManager.CloseUI";
            }
            catch (Exception e) { Stumble("Shots624 CloseUI", e); return "blad " + e.GetType().Name; }
        }

        /// <summary>209: wejscie starego menu (BEE / BK) z menu host, potem pierwsza widoczna opcja wyjscia - przy ukladzie 624 ma wrocic do host.</summary>
        private static void Backs624(string where, string host, params string[] entries)
        {
            foreach (var id in entries)
            {
                string r;
                try { r = BackOne624(host, Opt624(host, id)); }
                catch (Exception e) { Stumble("Shots624 powrot " + id, e); r = "wyjatek " + e.GetType().Name; }
                _s624Notes.Add(where + " " + id + ": " + r);
            }
            Go624(host);
        }

        private static string BackOne624(string host, GameMenuOption entry)
        {
            if (Cur624() != host && !Go624(host)) return "menu " + host + " nie weszlo";
            if (entry == null) return "wejscia nie ma w " + host + " (uklad 623 albo brak moda)";
            bool en;
            if (!Shown624(entry, out en) || !en) return "pominiete - wejscie niewidoczne (w starym menu nic nie zostalo)";
            Click624(entry);
            string inside = Cur624();
            if (inside == host) return "pominiete - klik nie zmienil menu";
            var gm = Campaign.Current.GameMenuManager.GetGameMenu(inside);
            GameMenuOption back = null;
            if (gm != null) foreach (var o in gm.MenuOptions) { bool e2; if (o != null && o.IsLeave && Shown624(o, out e2) && e2) { back = o; break; } }
            if (back == null) { Go624(host); return "w " + inside + " brak widocznego wyjscia"; }
            Click624(back);
            string after = Cur624();
            bool ok = after == host;
            return inside + " -> " + back.IdString + " -> " + (after ?? "-") + (ok ? " OK" : SettleMenus624.On ? " BLAD (mialo wrocic do " + host + ")" : " (uklad 623)");
        }

        /// <summary>209: naprawa RB w zamku - skutek wraca przez SwitchToMenu("town"); przy ukladzie 624 ma wrocic do menu, z ktorego kliknieto.</summary>
        private static void BackRb624()
        {
            var o = Settle624.FindOption("repair_equipment_castle");
            if (o == null) { _s624Notes.Add("zamek RB naprawa: opcji repair_equipment_castle nie ma (RB nie wczytany?)"); return; }
            string host = HostOf624(o);
            if (host == null) { _s624Notes.Add("zamek RB naprawa: opcja poza menu"); return; }
            string r;
            try { r = BackOne624(host, o); }
            catch (Exception e) { Stumble("Shots624 powrot RB", e); r = "wyjatek " + e.GetType().Name; }
            _s624Notes.Add("zamek RB naprawa (z " + host + "): " + r);
            CloseCards624();
            Go624(host);
        }
    }
}
