using System;
using System.Collections.Generic;
using Helpers;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 299 - SPIS WIDOKOW KAMPANII do zdjec (silnik: StewardReport618.Views299.cs). Kolejnosc: najpierw mapa (rozmowa, barter, okienka, zapis, opcje, MCM,
    /// edukacja, wyglad, herb, armia, glosowanie, okna BK/Diplomacy/BetterEconomy/ROT), potem miasto (menu, werbunek, zarzadzanie, ranking, wybor oddzialu,
    /// handel/schowek/lup, tryby druzyny, okna BK lenna, port), zamek, wies, kryjowka. Nazwy zdjec: raport618-&lt;grupa&gt;-&lt;widok&gt; (grupy: kampania, okienko,
    /// mcm, bk, dipl, bee, rot, osada, druzyna, ekw, port). Kazdy widok: otwarcie z kodu ta sama droga co gra/mod (metoda publiczna albo odbicie), zamkniecie
    /// bez zmian w grze (Cancel / PopState / PopScreen / Close okna). Widok niedostepny (brak moda, brak dziecka, brak krolestwa...) - POMINIETE z powodem.
    /// Wszystko tylko pod flaga autotestu zdjec, na kopii zapisu autotestu.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static Hero _v299Lord;
        private static object _v299Obj;      // okno cudzego moda otwarte do zdjecia (Diplomacy, ROT)
        private static object _v299Notice;   // probne powiadomienie mapy
        private static int _v299NoticeTries, _v299NoticeFocus;
        private static List<InformationData> _v299NoticeSaved;

        /// <summary>299r4: VM kolumny powiadomien mapy (MapNotificationVM z widoku mapy) albo null.</summary>
        private static object NoticeVm299()
        {
            var ms = MapScreen.Instance;
            var views = ms != null ? RGet299(RGet299(ms, "_mapViewsContainer"), "MapViews") as System.Collections.IEnumerable : null;
            if (views == null) return null;
            foreach (var mv in views)
            {
                var ds = mv != null ? RGet299(mv, "_dataSource") : null;
                if (ds != null && RGet299(ds, "NotificationItems") is System.Collections.IEnumerable) return ds;
            }
            return null;
        }

        /// <summary>299r4: inne powiadomienia mapy zdjete (dane zapamietane) - w kolumnie tylko probne.</summary>
        private static void NoticeSave299()
        {
            _v299NoticeSaved = new List<InformationData>();
            try
            {
                var ds = NoticeVm299();
                var items = ds != null ? RGet299(ds, "NotificationItems") as System.Collections.IEnumerable : null;
                if (items == null) return;
                foreach (var it in items) { var d = RGet299(it, "Data") as InformationData; if (d != null) _v299NoticeSaved.Add(d); }
                if (_v299NoticeSaved.Count > 0 && RCallOk299(ds, "RemoveAllNotifications"))
                    Log.Info(P299 + "kampania-powiadomienie: " + _v299NoticeSaved.Count + " innych powiadomien zdjete na czas zdjecia (wroca po nim).");
            }
            catch (Exception e) { Stumble("NoticeSave299", e); }
        }

        private static void NoticeRestore299()
        {
            var l = _v299NoticeSaved;
            _v299NoticeSaved = null;
            if (l == null || l.Count == 0 || Campaign.Current == null) return;
            int ok = 0;
            foreach (var d in l)
            {
                try { Campaign.Current.CampaignInformationManager.NewMapNoticeAdded(d); ok++; }
                catch (Exception e) { Stumble("NoticeRestore299", e); }
            }
            Log.Info(P299 + "kampania-powiadomienie: powiadomienia mapy z powrotem (" + ok + " z " + l.Count + ").");
        }

        /// <summary>299r3: pozycja probnego powiadomienia w kolumnie powiadomien mapy (MapNotificationVM.NotificationItems, Data == nasze); null - jeszcze nie ma.</summary>
        private static object NoticeItem299()
        {
            var n = _v299Notice;
            var ms = MapScreen.Instance;
            if (n == null || ms == null) return null;
            var views = RGet299(RGet299(ms, "_mapViewsContainer"), "MapViews") as System.Collections.IEnumerable;
            if (views == null) return null;
            foreach (var mv in views)
            {
                var ds = mv != null ? RGet299(mv, "_dataSource") : null;
                var items = ds != null ? RGet299(ds, "NotificationItems") as System.Collections.IEnumerable : null;
                if (items == null) continue;
                foreach (var it in items) if (it != null && ReferenceEquals(RGet299(it, "Data"), n)) return it;
            }
            return null;
        }
        private static int _v299Step;

        private static GameStateManager Gsm299 { get { return Game.Current != null ? Game.Current.GameStateManager : null; } }

        private static string ActiveName299()
        {
            var g = Gsm299;
            return g != null && g.ActiveState != null ? g.ActiveState.GetType().Name : "";
        }

        private static string TopName299()
        {
            var t = ScreenManager.TopScreen;
            return t != null ? t.GetType().Name : "";
        }

        private static string PushState299<T>(params object[] args) where T : TaleWorlds.Core.GameState, new()
        {
            var g = Gsm299;
            if (g == null) return "brak GameStateManager";
            g.PushState(args != null && args.Length > 0 ? g.CreateState<T>(args) : g.CreateState<T>());
            return null;
        }

        private static void PopIf299(string stateName)
        {
            var g = Gsm299;
            if (g != null && g.ActiveState != null && g.ActiveState.GetType().Name.IndexOf(stateName, StringComparison.Ordinal) >= 0) g.PopState();
        }

        private static void PopScreenIf299(string part)
        {
            var t = ScreenManager.TopScreen;
            if (t != null && !(t is MapScreen) && t.GetType().Name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) ScreenManager.PopScreen();
        }

        /// <summary>Lord do rozmowy na mapie: najpierw nie wrogi, potem najblizszy; bez gracza, wiezniow i dzieci.</summary>
        private static Hero Lord299()
        {
            var mp = MobileParty.MainParty;
            if (mp == null || Hero.MainHero == null) return null;
            var mf = Hero.MainHero.MapFaction;
            Vec2 at = mp.Position.ToVec2();
            Hero best = null;
            float bd = float.MaxValue;
            bool bestPeace = false;
            foreach (var h in Hero.AllAliveHeroes)
            {
                try
                {
                    if (h == null || h == Hero.MainHero || !h.IsLord || h.IsPrisoner || h.IsChild || h.Clan == null || h.Clan == Clan.PlayerClan || h.CharacterObject == null) continue;
                    bool peace = mf == null || h.MapFaction == null || !mf.IsAtWarWith(h.MapFaction);
                    var p = h.PartyBelongedTo;
                    float d = p != null ? p.Position.ToVec2().DistanceSquared(at) : 1e12f;
                    if (best == null || (peace && !bestPeace) || (peace == bestPeace && d < bd)) { best = h; bd = d; bestPeace = peace; }
                }
                catch { }
            }
            return best;
        }

        private static Kingdom OtherKingdom299(bool enemy)
        {
            var mine = Clan.PlayerClan != null ? Clan.PlayerClan.Kingdom : null;
            foreach (var k in Kingdom.All)
            {
                if (k == null || k == mine || k.IsEliminated) continue;
                bool war = mine != null && mine.IsAtWarWith(k);
                if (enemy == war) return k;
            }
            return null;
        }

        // ------------------------------------------------------------ cudze okna odbiciem

        private static string BkWindow299(string id)
        {
            var t = RType299("BannerKings.UI.UIManager");
            if (t == null) return "brak BannerKings (UIManager)";
            var inst = RGet299(t, "Instance");
            if (inst == null) return "brak UIManager.Instance";
            bool ok;
            RCall299(inst, "ShowWindow", out ok, id);
            return ok ? null : "brak UIManager.ShowWindow";
        }

        /// <summary>299r1: okno BK naprawde otwarte - UIManager.Instance.mapView z warstwa i ViewModelem (BK z VM null laduje pusty prefab).</summary>
        private static bool BkShown299()
        {
            var t = RType299("BannerKings.UI.UIManager");
            var inst = t != null ? RGet299(t, "Instance") : null;
            var mv = inst != null ? RGet299(inst, "mapView") : null;
            if (mv == null || RGet299(mv, "VM") == null) { _bk299Why = "brak okna albo ViewModelu BK (opcja BK wylaczona?)"; return false; }
            // 299r1 recenzja (6): warstwa naprawde na ekranie mapy i widoczna tresc (bk-religie: Layer i VM sa, a okna nie widac - zdjecie samej mapy)
            var layer = RGet299(mv, "Layer") as TaleWorlds.ScreenSystem.ScreenLayer;
            var scr = ScreenManager.TopScreen;
            bool onScreen = false;
            try { if (layer != null && scr != null) foreach (var x in scr.Layers) if (ReferenceEquals(x, layer)) { onScreen = true; break; } } catch { onScreen = layer != null; }
            if (!onScreen) { _bk299Why = "warstwa okna BK nie na ekranie (" + TopNote299() + ")"; return false; }
            int vis = 0;
            try
            {
                var ctx = RGet299(layer, "UIContext");
                var root = ctx != null ? RGet299(ctx, "Root") as TaleWorlds.GauntletUI.BaseTypes.Widget : null;
                vis = root != null ? VisibleWidgets299(root, 0) : -1;
            }
            catch { vis = -1; }
            if (vis >= 0 && vis < 12) { _bk299Why = "okno BK bez widocznej tresci (" + vis + " widocznych elementow)"; return false; }
            _bk299Why = null;
            return true;
        }

        private static string _bk299Why;

        /// <summary>299r3: ViewModel otwartego okna BK (UIManager.Instance.mapView.VM).</summary>
        private static object BkVm299()
        {
            var t = RType299("BannerKings.UI.UIManager");
            var inst = t != null ? RGet299(t, "Instance") : null;
            var mv = inst != null ? RGet299(inst, "mapView") : null;
            return mv != null ? RGet299(mv, "VM") : null;
        }   // powod "nie gotowe" ostatniego BkShown299 (do linii POMINIETE)
        private static bool _v299Barter;   // 299r2: barter otwarty przez widok rozmowy (Close tylko wtedy)

        /// <summary>299r2: BK z EnableReligion = false laduje ReligionPopup bez VM (pusty) - wtedy POMINIETE z powodem zamiast "nie stanal".</summary>
        private static bool BkReligionOff299()
        {
            try
            {
                var t = RType299("BannerKings.Settings.BannerKingsSettings");
                if (t == null) return false;
                object inst = null;
                for (var b = t; b != null && inst == null; b = b.BaseType) inst = RGet299(b, "Instance");
                var v = inst != null ? RGet299(inst, "EnableReligion") : null;
                return Equals(v, false);
            }
            catch { return false; }
        }

        /// <summary>Widoczne elementy drzewa (tylko przez widocznych rodzicow), najwyzej 400 - tresc okna jest, gdy kilkanascie.</summary>
        private static int VisibleWidgets299(TaleWorlds.GauntletUI.BaseTypes.Widget w, int depth)
        {
            if (w == null || !w.IsVisible || depth > 24) return 0;
            int n = depth > 0 ? 1 : 0;
            for (int i = 0; i < w.ChildCount && n < 400; i++) n += VisibleWidgets299(w.GetChild(i), depth + 1);
            return n;
        }

        private static string Diplo299(string type, string method, object arg)
        {
            var t = RType299("Diplomacy.GauntletInterfaces." + type);
            if (t == null) return "brak Diplomacy (" + type + ")";
            if (arg == null) return "brak celu okna";
            var top = ScreenManager.TopScreen;
            if (top == null) return "brak ekranu";
            var o = Activator.CreateInstance(t, true);
            bool ok;
            RCall299(o, method, out ok, top, arg);
            if (!ok) return "brak " + type + "." + method;
            _v299Obj = o;
            return null;
        }

        /// <summary>Recenzja 299: okno Diplomacy pokazane (GenericInterface._isShown) - bez tego zdjecie samej mapy po 2 s.</summary>
        private static bool DiploShown299() { return _v299Obj != null && Equals(RGet299(_v299Obj, "_isShown"), true); }

        private static void DiploClose299()
        {
            var o = _v299Obj;
            _v299Obj = null;
            if (o == null) return;
            if (Equals(RGet299(o, "_isShown"), true)) RCallOk299(o, "OnFinalize");
        }

        private static object MenuViewContext299()
        {
            var ms = MapScreen.Instance;
            return ms != null ? RGet299(ms, "_menuViewContext") : null;
        }

        private static object MapBarLayer299()
        {
            // 299r1: GauntletMapBarView (i NavalDLC) dziedziczy po MapView, nie po MapBarView - GetMapView<MapBarView>() dawalo null
            // ("brak warstwy paska" w biegu A); widok z polem _mapBarGlobalLayer szukany w MapScreen._mapViewsContainer.MapViews
            var ms = MapScreen.Instance;
            if (ms == null) return null;
            var bar = ms.GetMapView<MapBarView>();
            var layer = bar != null ? RGet299(bar, "_mapBarGlobalLayer") : null;
            if (layer != null) return layer;
            var views = RGet299(RGet299(ms, "_mapViewsContainer"), "MapViews") as System.Collections.IEnumerable;
            if (views != null)
                foreach (var mv in views)
                {
                    var l = mv != null ? RGet299(mv, "_mapBarGlobalLayer") : null;
                    if (l != null) return l;
                }
            return null;
        }

        private static object McmVm299()
        {
            var t = ScreenManager.TopScreen;
            return t != null && t.GetType().Name.IndexOf("ModOptions", StringComparison.Ordinal) >= 0 ? RGet299(t, "_dataSource") : null;
        }

        private static string McmSelect299(bool armoury)
        {
            var vm = McmVm299();
            if (vm == null) return "brak VM ekranu MCM";
            var list = RGet299(vm, "ModSettingsList") as System.Collections.IEnumerable;
            if (list == null) return "brak ModSettingsList";
            object pick = null;
            foreach (var e in list)
            {
                string n = Convert.ToString(RGet299(e, "DisplayName")) ?? "";
                bool arm = n.IndexOf("Armoury", StringComparison.OrdinalIgnoreCase) >= 0;
                if (armoury ? arm : !arm && (pick == null || n.IndexOf("Banner Kings", StringComparison.OrdinalIgnoreCase) >= 0)) pick = e;
                if (armoury && arm) break;
            }
            if (pick == null) return armoury ? "brak strony Armoury w MCM" : "brak innej strony w MCM";
            if (!RCallOk299(pick, "ExecuteSelect")) return "brak SettingsEntryVM.ExecuteSelect";
            Log.Info(P299 + "MCM: wybrana strona " + RGet299(pick, "DisplayName") + ".");
            return null;
        }

        private static ItemRoster LootRoster299()
        {
            var r = new ItemRoster();
            var st = Settlement.CurrentSettlement;
            var src = st != null ? st.ItemRoster : null;
            int n = 0;
            if (src != null)
                for (int i = 0; i < src.Count && n < 6; i++)
                {
                    var el = src.GetElementCopyAtIndex(i);
                    if (el.EquipmentElement.Item == null || el.Amount <= 0) continue;
                    r.AddToCounts(el.EquipmentElement, 1);
                    n++;
                }
            return r;
        }

        private static TroopRoster LootTroops299()
        {
            var r = TroopRoster.CreateDummyTroopRoster();
            var mp = MobileParty.MainParty;
            if (mp != null)
                foreach (var e in mp.MemberRoster.GetTroopRoster())
                    if (e.Character != null && !e.Character.IsHero) { r.AddToCounts(e.Character, Math.Min(3, Math.Max(1, e.Number))); if (r.Count >= 3) break; }
            return r;
        }

        private static double _bee299Day = -1;
        private static int _bee299Tab;          // 299r4 recenzja (9): indeks w LedgerVM.Tabs (kolejnosc moda), -1 - zakladka domyslna
        private static long _bee299TabAt;
        private static readonly HashSet<string> _bee299Tried = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>299r4 (R3-83): biezaca zakladka ksiegi BEE bez wierszy - wybor nastepnej z listy moda (LedgerVM.Tabs, klucze z TabVM.Key - bez
        /// zgadywania nazw), po 0,6 s od poprzedniego wyboru; false - czekamy na odswiezenie albo nie ma juz zakladek.</summary>
        private static bool BeeTab299(object vm)
        {
            if (vm == null) return false;
            if (_bee299TabAt != 0 && Ms299() - _bee299TabAt < 600) return false;
            var en = RGet299(vm, "Tabs") as System.Collections.IEnumerable;
            if (en == null) return false;
            var tabs = new List<object>();
            foreach (var t in en) if (t != null) tabs.Add(t);
            int cur = -1;
            for (int i = 0; i < tabs.Count; i++) if (Equals(RGet299(tabs[i], "IsSelected"), true)) { cur = i; break; }
            if (cur < 0) cur = _bee299Tab;
            string curKey = cur >= 0 && cur < tabs.Count ? (RGet299(tabs[cur], "Key") as string ?? "#" + cur) : "domyslna";
            _bee299Tried.Add(curKey);
            for (int i = cur + 1; i < tabs.Count; i++)
            {
                string key = RGet299(tabs[i], "Key") as string ?? "#" + i;
                if (_bee299Tried.Contains(key)) continue;
                bool ok;
                try { RCall299(vm, "SelectTab", out ok, tabs[i]); } catch (Exception e) { Stumble("BeeTab299", e); ok = false; }
                _bee299Tab = i; _bee299TabAt = Ms299();
                _bee299Tried.Add(key);
                Log.Info(P299 + "bee-ksiega: zakladka " + curKey + " bez wierszy - zakladka " + key + " (" + (i + 1) + "/" + tabs.Count + ")" + (ok ? "" : " (SelectTab niedostepne)") + ".");
                return false;
            }
            if (_bee299TabAt >= 0) Log.Info(P299 + "bee-ksiega: zadna z " + tabs.Count + " zakladek nie ma wierszy (sprawdzone: " + string.Join(", ", new List<string>(_bee299Tried).ToArray()) + ").");
            _bee299TabAt = -1;   // bez kolejnych linii; Ready czeka do limitu widoku
            return false;
        }

        /// <summary>299r3: miasta sledzone przez BetterEconomy (EconomySaveBehavior.Instance.AllPopulation - wpisy miast); -1 - brak moda.</summary>
        private static int BeeTowns299()
        {
            var t = RType299("BetterEconomy.Behaviors.EconomySaveBehavior");
            var inst = t != null ? RGet299(t, "Instance") : null;
            if (inst == null) return -1;
            bool ok;
            var all = RCall299(inst, "AllPopulation", out ok) as System.Collections.IEnumerable;
            if (all == null) return 0;
            int n = 0;
            foreach (var kv in all)
            {
                var id = RGet299(kv, "Key") as string;
                var st = id != null ? Settlement.Find(id) : null;
                if (st != null && st.IsTown) n++;
            }
            return n;
        }

        /// <summary>299r3: warunek otwarcia ksiegi BEE - doba gry od pierwszego sprawdzenia i sledzone miasta; do tego czas plynie (mapa, druzyna stoi).</summary>
        private static bool BeeReady299()
        {
            double now = CampaignTime.Now.ToDays;
            if (_bee299Day < 0) _bee299Day = now;
            int towns = BeeTowns299();
            if (towns < 0) return true;   // brak moda - Open powie
            // 299r4 (R3-83): przy Banner Kings lista miast BetterEconomy zostaje pusta na zawsze - bez czekania 75 s (zakladka z wierszami w Ready)
            if (towns == 0 && RType299("BannerKings.UI.UIManager") != null)
            {
                Log.Info(P299 + "bee-ksiega: Banner Kings - BetterEconomy nie sledzi miast (ludnosc z BK), ksiega bez czekania, zakladka z wierszami.");
                return true;
            }
            if (towns > 0 && now - _bee299Day >= 1.0) { Log.Info(P299 + "bee-ksiega: sledzonych miast " + towns + ", doba gry minela - otwarcie."); return true; }
            try
            {
                var mp = MobileParty.MainParty;
                // spotkanie albo bitwa w trakcie czekania - czas STOP i otwarcie od razu (Open/Ready powiedza, czy ksiega ma wiersze)
                if (mp == null || mp.MapEvent != null || mp.SiegeEvent != null || TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.Current != null)
                {
                    StopTime299();
                    Log.Info(P299 + "bee-ksiega: spotkanie albo bitwa w trakcie czekania na dobe - czas STOP, otwarcie teraz.");
                    return true;
                }
                if (mp.CurrentSettlement == null) mp.SetMoveModeHold();
                var gsm = Gsm299;
                if (gsm != null && gsm.ActiveState is MapState && Campaign.Current.TimeControlMode != CampaignTimeControlMode.UnstoppableFastForward)
                    Campaign.Current.TimeControlMode = CampaignTimeControlMode.UnstoppableFastForward;
            }
            catch (Exception e) { Stumble("BeeReady299 czas", e); }
            return false;
        }

        // ------------------------------------------------------------ spis

        private static List<View299> Views299()
        {
            var l = new List<View299>();
            View299 v;

            // ============================================================ MAPA

            // rozmowa na mapie z lordem + barter + umowa malzenska BK (Hero.OneToOneConversationHero = lord tylko w rozmowie)
            v = V299("kampania", "rozmowa", null, () =>
            {
                _v299Lord = Lord299();
                if (_v299Lord == null) return "brak lorda do rozmowy";
                var p = _v299Lord.PartyBelongedTo;
                CampaignMapConversation.OpenConversation(new ConversationCharacterData(CharacterObject.PlayerCharacter, PartyBase.MainParty),
                    new ConversationCharacterData(_v299Lord.CharacterObject, p != null ? p.Party : null));
                Log.Info(P299 + "rozmowa na mapie z " + _v299Lord.Name + " (" + (_v299Lord.Clan != null ? _v299Lord.Clan.Name.ToString() : "-") + ").");
                return null;
            }, () =>
            {
                CloseBk624();
                if (_v299Barter) { _v299Barter = false; try { if (Campaign.Current.BarterManager != null) Campaign.Current.BarterManager.Close(); } catch (Exception e) { Stumble("Views299 barter Close", e); } }
                if (Campaign.Current.ConversationManager.IsConversationInProgress) Campaign.Current.ConversationManager.EndConversation();
            }, 3.0f, () => Campaign.Current.ConversationManager.IsConversationInProgress);
            v.Extras.Add(new Extra299
            {
                Name = "barter", Wait = 2.5f, Act = () =>
                {
                    var lord = _v299Lord;
                    if (lord == null || !Campaign.Current.ConversationManager.IsConversationInProgress) return "rozmowa zamknieta";
                    var p = lord.PartyBelongedTo;
                    Campaign.Current.BarterManager.StartBarterOffer(Hero.MainHero, lord, PartyBase.MainParty, p != null ? p.Party : null);
                    _v299Barter = true;
                    return null;
                }
            });
            v.Extras.Add(new Extra299
            {
                Name = "bk-malzenstwo", Wait = 2.0f, Act = () =>
                {
                    if (_v299Barter) { _v299Barter = false; try { Campaign.Current.BarterManager.Close(); } catch { } }
                    if (Hero.OneToOneConversationHero == null) return "brak rozmowy jeden na jeden (Hero.OneToOneConversationHero)";
                    return BkWindow299("marriage");
                }
            });
            l.Add(v);

            // 299r1: szybka informacja po okienkach (baner 4-6 s zaslanial zdjecie powiadomienia)
            l.Add(V299("kampania", "powiadomienie", null, () =>
            {
                var a = OtherKingdom299(false) ?? OtherKingdom299(true);
                var b = Clan.PlayerClan != null && Clan.PlayerClan.Kingdom != null ? (IFaction)Clan.PlayerClan.Kingdom : OtherKingdom299(true);
                if (a == null || b == null || a == b) return "brak dwoch krolestw do probnego powiadomienia";
                // 299r4 (R3-80 "kampania-powiadomienie bez powiadomienia"): kolumna pokazuje najwyzej 5 pozycji ("+3") - nasze probne bywalo poza nimi.
                // Inne powiadomienia zdjete na czas zdjecia (dane zapamietane, po zdjeciu dodane z powrotem), kolumna widoczna (NoticeShow299)
                NoticeShow299 = true; NoticesBack299();
                NoticeSave299();
                var n = new TaleWorlds.CampaignSystem.MapNotificationTypes.PeaceMapNotification(a, b, new TextObject("{=!}Envoys speak of peace."));
                _v299Notice = n;
                _v299NoticeTries = 0; _v299NoticeFocus = 0;
                Campaign.Current.CampaignInformationManager.NewMapNoticeAdded(n);
                // 299r5 (R4-83 "powiadomienie nie wywolane (= -off)"): do tego wymuszony zwoj szybkiej informacji (20 s - starcza na pare -on/-off);
                // zdjecie dopiero, gdy jego tekst widac na ekranie (TextShown299)
                MBInformationManager.AddQuickInformation(new TextObject("{=!}Envoys ride under a white banner - the lords speak of peace."), 20000, Hero.MainHero != null ? Hero.MainHero.CharacterObject : null);
                return null;
            }, () =>
            {
                try { MBInformationManager.ClearQuickInformations(); } catch { }
                var it = NoticeItem299();
                if (it != null) RCallOk299(it, "ExecuteSetUnfocused");
                var n = _v299Notice as InformationData;
                _v299Notice = null;
                if (n != null) MBInformationManager.MapNoticeRemoved(n);
                NoticeRestore299();
                NoticeShow299 = false;
            }, 2.5f, () =>
            {
                // 299r3/299r4: zdjecie dopiero, gdy probne powiadomienie jest w kolumnie i wskazane (opis widoczny jak po najechaniu) od 1,2 s
                // (wjazd i rozwiniecie opisu); bez tego widok nie staje i jest POMINIETY (dawniej zdjecie mimo to po 8 probach = zle zdjecie)
                var it = NoticeItem299();
                if (it == null) { _v299NoticeFocus = 0; return false; }
                if (!Equals(RGet299(it, "IsFocused"), true)) { RCallOk299(it, "ExecuteSetFocused"); _v299NoticeFocus = 0; return false; }
                int now = Environment.TickCount;
                if (_v299NoticeFocus == 0) _v299NoticeFocus = now == 0 ? 1 : now;
                return unchecked(now - _v299NoticeFocus) >= 1200 && TextShown299("white banner") != null;   // 299r5 (R4-83): zwoj na ekranie
            }));

            // okienka gry - autotest CrashScribe odpowiada na nie po 1 s, wiec zdjecie szybkie (Quick)
            l.Add(V299("okienko", "tak-nie", null, () =>
            {
                InformationManager.ShowInquiry(new InquiryData("The Granary", "Shall the steward open the granary to the hungry villagers?", true, true, "Yes", "No", () => { }, () => { }));
                return null;
            }, () => { if (InformationManager.IsAnyInquiryActive()) InformationManager.HideInquiry(); }, 0f, () => InformationManager.IsAnyInquiryActive(), true));
            l.Add(V299("okienko", "lista", null, () =>
            {
                var els = new List<InquiryElement>();
                foreach (var w in new[] { "Bread and ale", "Arrows", "Horses", "Mail hauberks" }) els.Add(new InquiryElement(w, w, null));
                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData("The Quartermaster", "What shall the quartermaster buy first?", els, true, 1, 2, "Done", "Cancel", x => { }, x => { }));
                return null;
            }, () => { if (InformationManager.IsAnyInquiryActive()) InformationManager.HideInquiry(); }, 0f, () => InformationManager.IsAnyInquiryActive(), true));
            l.Add(V299("okienko", "tekst", null, () =>
            {
                InformationManager.ShowTextInquiry(new TextInquiryData("A New Banner", "Name the new banner of your house:", true, true, "Done", "Cancel", s => { }, () => { }, false, null, "", "The Grey Wolf"));
                return null;
            }, () => { if (InformationManager.IsAnyInquiryActive()) InformationManager.HideInquiry(); }, 0f, () => InformationManager.IsAnyInquiryActive(), true));

            l.Add(V299("kampania", "szybkie-info", null, () =>
            {
                MBInformationManager.AddQuickInformation(new TextObject("{=!}The steward reports: all is quiet on the roads."), 3000, Hero.MainHero != null ? Hero.MainHero.CharacterObject : null);
                return null;
            }, () => MBInformationManager.ClearQuickInformations(), 1.0f));
            // 299r1: z para -off (dotad NoOff); po niej zapis - pelny ekran zaslania baner, ktory gasnie po 6 s

            l.Add(V299("kampania", "zapis-wczytaj", null, () => { if (MapScreen.Instance == null) return "brak MapScreen"; MapScreen.Instance.OpenSaveLoad(false); return null; },
                () => PopScreenIf299("SaveLoad"), 2.5f, () => TopName299().IndexOf("SaveLoad", StringComparison.Ordinal) >= 0));
            l.Add(V299("kampania", "zapis-jako", null, () => { if (MapScreen.Instance == null) return "brak MapScreen"; MapScreen.Instance.OpenSaveLoad(true); return null; },
                () => PopScreenIf299("SaveLoad"), 2.5f, () => TopName299().IndexOf("SaveLoad", StringComparison.Ordinal) >= 0));
            l.Add(V299("kampania", "opcje", null, () => { if (MapScreen.Instance == null) return "brak MapScreen"; MapScreen.Instance.OpenOptions(); return null; },
                () => PopScreenIf299("Options"), 2.5f, () => TopName299().IndexOf("Options", StringComparison.Ordinal) >= 0));
            l.Add(V299("kampania", "opcje-kampanii", null, () =>
            {
                var ms = MapScreen.Instance;
                if (ms == null) return "brak MapScreen";
                var mv = ms.AddMapView<MapCampaignOptionsView>();
                RSet299(ms, "_campaignOptionsView", mv);   // CloseCampaignOptions zamyka po tym polu (droga Esc -> Campaign Options)
                ms.SetIsInCampaignOptions(true);
                return null;
            }, () => { var ms = MapScreen.Instance; if (ms != null && ms.IsInCampaignOptions) ms.CloseCampaignOptions(); }, 2.0f, () => MapScreen.Instance != null && MapScreen.Instance.IsInCampaignOptions));

            // MCM - ekran Mod Options (ta sama usluga co pozycja Esc -> Mod Options), strona Armoury i inna
            v = V299("mcm", "lista", null, () =>
            {
                var gsp = RType299("BUTR.DependencyInjection.GenericServiceProvider");
                var it = RType299("MCM.UI.IMCMOptionsScreen");
                if (gsp == null || it == null) return "brak MCM (GenericServiceProvider / IMCMOptionsScreen)";
                var gm = gsp.GetMethod("GetService", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public, null, Type.EmptyTypes, null);
                if (gm == null || !gm.IsGenericMethodDefinition) return "brak GenericServiceProvider.GetService<T>()";
                var scr = gm.MakeGenericMethod(it).Invoke(null, null) as ScreenBase;
                if (scr == null) return "usluga IMCMOptionsScreen nie dala ekranu";
                ScreenManager.PushScreen(scr);
                return null;
            }, () =>
            {
                var vm = McmVm299();
                if (vm != null && RCallOk299(vm, "ExecuteCancel")) return;   // Cancel MCM: cofa zmiany i zdejmuje ekran
                PopScreenIf299("ModOptions");
            }, 3.0f, () => McmVm299() != null);
            v.Extras.Add(new Extra299 { Name = "armoury", Wait = 2.0f, Act = () => McmSelect299(true) });
            v.Extras.Add(new Extra299 { Name = "inny-mod", Wait = 2.0f, Act = () => McmSelect299(false) });
            l.Add(v);

            l.Add(V299("kampania", "edukacja", null, () =>
            {
                Hero child = null;
                if (Clan.PlayerClan != null)
                    foreach (var h in Clan.PlayerClan.Heroes)
                        if (h != null && h.IsAlive && h != Hero.MainHero && h.Age >= 2f && h.Age < 18f) { child = h; break; }
                if (child == null) return "brak dziecka 2-17 lat w rodzie gracza";
                return PushState299<EducationState>(child);
            }, () => PopIf299("EducationState"), 2.5f, () => ActiveName299() == "EducationState"));
            l.Add(V299("kampania", "wyglad", null, () =>
            {
                if (!Campaign.Current.IsFaceGenEnabled) return "edytor wygladu wylaczony w kampanii (IsFaceGenEnabled)";
                if (MapScreen.Instance == null) return "brak MapScreen";
                MapScreen.Instance.OpenFacegenScreenAux();
                return null;
            }, () => PopIf299("BarberState"), 4.0f, () => ActiveName299() == "BarberState"));
            l.Add(V299("kampania", "herb-studio", null, () =>
            {
                var hs = RType299("HeraldryStudio.SubModule");
                if (hs != null)
                {
                    bool ok;
                    var r = RCall299(hs, "TryOpenBuilderCore", out ok);
                    if (ok && Equals(r, true)) return null;
                }
                if (Clan.PlayerClan == null || Clan.PlayerClan.Banner == null) return "brak herbu rodu";
                Log.Info(P299 + "Heraldry Studio nie otworzylo kreatora (brak moda albo TryOpenBuilderCore) - BannerBuilderState gry.");
                return PushState299<BannerBuilderState>(Clan.PlayerClan.Banner.BannerCode);
            }, () =>
            {
                PopIf299("BannerBuilderState");
                var hs = RType299("HeraldryStudio.SubModule");
                if (hs != null) RSet299(hs, "BuilderOpenedByStudio", false);
            }, 3.0f, () => ActiveName299() == "BannerBuilderState"));
            l.Add(V299("kampania", "herb-edytor", null, () =>
            {
                if (!Campaign.Current.IsBannerEditorEnabled) return "edytor herbu wylaczony w kampanii (IsBannerEditorEnabled)";
                return PushState299<BannerEditorState>();
            }, () => PopIf299("BannerEditorState"), 3.0f, () => ActiveName299() == "BannerEditorState"));

            l.Add(V299("kampania", "armia-zbiorka", null, () =>
            {
                if (Clan.PlayerClan == null || Clan.PlayerClan.Kingdom == null) return "gracz bez krolestwa (zbiorka armii tylko w krolestwie)";
                var mp = MobileParty.MainParty;
                if (mp != null && (mp.MapEvent != null || mp.SiegeEvent != null)) return "gracz w bitwie albo oblezeniu";
                var layer = MapBarLayer299();
                if (layer == null) return "brak warstwy paska mapy (_mapBarGlobalLayer)";
                if (!RCallOk299(layer, "OpenArmyManagement")) return "brak OpenArmyManagement";
                return null;
            }, () => { var layer = MapBarLayer299(); if (layer != null && RGet299(layer, "_armyManagementVM") != null) RCallOk299(layer, "CloseArmyManagement"); },
                2.5f, () => { var layer = MapBarLayer299(); return layer != null && RGet299(layer, "_armyManagementVM") != null; }));
            l.Add(V299("kampania", "nakladka-armii", null, () =>
            {
                var mp = MobileParty.MainParty;
                if (mp == null || mp.Army == null) return "gracz nie jest w armii (nakladka armii tylko wtedy)";
                return null;
            }, null, 1.5f));
            l.Add(V299("kampania", "glosowanie", null, () =>
            {
                var k = Clan.PlayerClan != null ? Clan.PlayerClan.Kingdom : null;
                if (k == null) return "gracz bez krolestwa";
                TaleWorlds.CampaignSystem.Election.KingdomDecision d = null;
                foreach (var x in k.UnresolvedDecisions) if (x != null) { d = x; break; }
                if (d == null) return "brak decyzji krolestwa do glosowania";
                return PushState299<KingdomState>(d);
            }, () => PopIf299("KingdomState"), 3.0f, () => ActiveName299() == "KingdomState"));

            // BK - zakladki Banner Kings w ekranie krolestwa (polecenia mixinu UIExtenderEx przez ViewModel.ExecuteCommand)
            v = V299("bk", "krolestwo", null, () =>
            {
                if (RType299("BannerKings.UI.UIManager") == null) return "brak BannerKings";
                if (Clan.PlayerClan == null || Clan.PlayerClan.Kingdom == null) return "gracz bez krolestwa";
                _v299Step = 0;
                return PushState299<KingdomState>();
            }, () => PopIf299("KingdomState"), 2.5f, () =>
            {
                if (ActiveName299() != "KingdomState") return false;
                var vm = ScreenVm299();   // 299r1: GauntletKingdomScreen ma DataSource, nie _dataSource ("widok nie stanal" w biegu A)
                if (vm == null) return false;
                if (_v299Step == 0) { _v299Step = 1; vm.ExecuteCommand("SelectBannerKings", new object[0]); return false; }
                return VmFlag299(vm, "BannerKingsSelected") != false || _v299Step++ > 12;   // wlasciwosc mixinu BK; bez niej po ok. 3 s mimo to
            });
            // 299r2: bez "kraina" - SelectBannerKings sam wybiera Realm (KingdomManagementMixin), wiec bk-krolestwo JEST widokiem Realm (299r1: kraina = bk-krolestwo piksel w piksel)
            foreach (var t in new[] { new[] { "dwor", "SelectCourt", "CourtSelected" }, new[] { "prawa", "SelectLaws", "LawsSelected" },
                                      new[] { "grupy", "SelectGroups", "GroupsSelected" }, new[] { "kariera", "SelectCareer", "CareerSelected" } })
            {
                string cmd = t[1], prop = t[2];
                v.Extras.Add(new Extra299
                {
                    Name = t[0], Wait = 1.5f, Act = () =>
                    {
                        var vm = ScreenVm299();
                        if (vm == null || ActiveName299() != "KingdomState") return "brak VM ekranu krolestwa";
                        vm.ExecuteCommand(cmd, new object[0]);
                        return null;
                    }, Ready = () => VmFlag299(ScreenVm299(), prop) != false   // 299r1: zakladka BK naprawde wybrana (komenda bez skutku - POMINIETE z powodem)
                });
            }
            l.Add(v);
            v = V299("kampania", "krolestwo-armia", null, () =>
            {
                if (Clan.PlayerClan == null || Clan.PlayerClan.Kingdom == null) return "gracz bez krolestwa";
                _v299Step = 0;
                return PushState299<KingdomState>();
            }, () =>
            {
                var top = ScreenManager.TopScreen;
                if (top != null && RGet299(top, "_armyManagementDatasource") != null) RCallOk299(top, "CloseArmyManagement");
                PopIf299("KingdomState");
            }, 2.5f, () =>
            {
                if (ActiveName299() != "KingdomState") return false;
                var top = ScreenManager.TopScreen;
                if (top == null) return false;
                if (_v299Step == 0) { _v299Step = 1; if (!RCallOk299(top, "OpenArmyManagement")) _v299Step = 2; return false; }
                return RGet299(top, "_armyManagementDatasource") != null || _v299Step == 2;
            });
            l.Add(v);

            // BK - zakladki Banner Kings w ekranie rodu (ClanManagementMixin: SelectCourt, SelectDemesne)
            v = V299("bk", "rod", null, () =>
            {
                if (RType299("BannerKings.UI.UIManager") == null) return "brak BannerKings";
                return PushState299<ClanState>();
            }, () => PopIf299("ClanState"), 2.5f, () => ActiveName299() == "ClanState" && ClanVm624() != null);
            v.Extras.Add(new Extra299
            {
                Name = "dwor", Wait = 1.5f, Act = () =>
                {
                    var vm = ScreenVm299();
                    if (vm == null || ActiveName299() != "ClanState") return "brak VM ekranu rodu";
                    vm.ExecuteCommand("SelectCourt", new object[0]);
                    return null;
                }, Ready = () => VmFlag299(ScreenVm299(), "CourtSelected") != false
            });
            // 299r3 (R2-72 "bk-rod-domena: zadna zakladka nie wybrana"): zakladka BK Demesne w tej wersji BK nie ma przycisku (SelectDemesne zostawia
            // pusty ekran) - domena rodu to zakladka Fiefs (SetSelectedCategory(2), jak klikniecie); zdjecie, gdy lista lenn ma wiersze
            v.Extras.Add(new Extra299
            {
                Name = "domena", Wait = 1.5f, Act = () =>
                {
                    var vm = ClanVm624();
                    if (vm == null || ActiveName299() != "ClanState") return "brak VM ekranu rodu";
                    var pc = Clan.PlayerClan;
                    if (pc == null || pc.Fiefs == null || pc.Fiefs.Count == 0) return "rod gracza bez lenn (zakladka Fiefs pusta)";
                    return ClanCategory624(vm, 2) ? null : "brak ClanManagementVM.SetSelectedCategory";
                }, Ready = () =>
                {
                    var vm = ClanVm624();
                    if (vm == null || !Equals(RGet299(vm, "IsFiefsSelected"), true)) return false;
                    var f = RGet299(vm, "ClanFiefs");
                    int rows = 0;
                    foreach (var ln in new[] { "Settlements", "Castles" }) { var c = f != null ? RGet299(f, ln) as System.Collections.ICollection : null; if (c != null) rows += c.Count; }
                    return rows > 0;
                }
            });
            l.Add(v);
            // BK - przyciski Banner Kings w ekranie postaci (CharacterDeveloperMixin: OpenEducation, OpenFaith; zamkniecie CloseEducation/CloseFaith)
            v = V299("bk", "postac", null, () =>
            {
                if (RType299("BannerKings.UI.UIManager") == null) return "brak BannerKings";
                return PushState299<CharacterDeveloperState>();
            }, () =>
            {
                var vm = ClanVm624() as ViewModel;
                if (vm != null && ActiveName299() == "CharacterDeveloperState")
                {
                    try { vm.ExecuteCommand("CloseEducation", new object[0]); vm.ExecuteCommand("CloseFaith", new object[0]); } catch (Exception e) { Stumble("Views299 bk-postac zamkniecie", e); }
                }
                PopIf299("CharacterDeveloperState");
            }, 2.5f, () => ActiveName299() == "CharacterDeveloperState" && ClanVm624() != null);
            foreach (var t in new[] { new[] { "edukacja", "OpenEducation", "EducationVisible" }, new[] { "wiara", "OpenFaith", "ReligionVisible" } })
            {
                string cmd = t[1], prop = t[2];
                v.Extras.Add(new Extra299
                {
                    Name = t[0], Wait = 2.0f, Act = () =>
                    {
                        var vm = ScreenVm299();
                        if (vm == null || ActiveName299() != "CharacterDeveloperState") return "brak VM ekranu postaci";
                        // 299r1: poprzednie okno BK zamkniete (Education i Faith to dwa okna-nakladki tego samego ekranu)
                        try { vm.ExecuteCommand("CloseEducation", new object[0]); vm.ExecuteCommand("CloseFaith", new object[0]); } catch { }
                        vm.ExecuteCommand(cmd, new object[0]);
                        return null;
                    }, Ready = () => VmFlag299(ScreenVm299(), prop) != false
                });
            }
            l.Add(v);

            // BK okna bez osady
            // 299r2: kultury, religie i gildia przeniesione do miasta (BK otwiera je z menu osady - BKSettlementActions; na mapie w 299r1 okno nie stawalo)
            foreach (var t in new[] { new[] { "start-kampanii", "campaignStart" }, new[] { "start-religii", "religionStart" } })
            {
                string id = t[1];
                l.Add(V299("bk", t[0], null, () => id == "religionStart" ? "okno startu religii BK - tylko przy nowej kampanii; otwarte w trakcie gry zawiesza silnik (bieg 299a 26.11)" : BkWindow299(id), () => CloseBk624(), 2.5f, BkShown299));
            }

            // Diplomacy - okna przez interfejsy Gauntlet moda (internal - odbicie), zamkniecie OnFinalize (jak przycisk Close)
            l.Add(V299("dipl", "darowizna", null, () =>
            {
                Clan c = null;
                var k = Clan.PlayerClan != null ? Clan.PlayerClan.Kingdom : null;
                if (k != null) foreach (var x in k.Clans) if (x != null && x != Clan.PlayerClan && !x.IsEliminated) { c = x; break; }
                if (c == null && _v299Lord != null) c = _v299Lord.Clan;
                if (c == null) { var lord = Lord299(); c = lord != null ? lord.Clan : null; }
                return Diplo299("DonateGoldInterface", "ShowInterface", c);
            }, DiploClose299, 2.0f, DiploShown299));
            l.Add(V299("dipl", "nadanie-lenna", null, () =>
            {
                Hero h = null;
                var k = Clan.PlayerClan != null ? Clan.PlayerClan.Kingdom : null;
                if (k != null) foreach (var x in k.Clans) if (x != null && x != Clan.PlayerClan && x.Leader != null && x.Leader.IsAlive) { h = x.Leader; break; }
                if (h == null) h = _v299Lord ?? Lord299();
                return Diplo299("GrantFiefInterface", "ShowFiefInterface", h);
            }, DiploClose299, 2.0f, DiploShown299));
            l.Add(V299("dipl", "buntownicy", null, () =>
            {
                var k = Clan.PlayerClan != null && Clan.PlayerClan.Kingdom != null ? Clan.PlayerClan.Kingdom : OtherKingdom299(false) ?? OtherKingdom299(true);
                return Diplo299("RebelFactionsInterface", "ShowInterface", k);
            }, DiploClose299, 2.0f, DiploShown299));
            l.Add(V299("dipl", "wojna", null, () =>
            {
                var k = OtherKingdom299(true);
                if (k == null) return "brak krolestwa w wojnie z graczem";
                return Diplo299("DetailWarViewInterface", "ShowInterface", k);
            }, DiploClose299, 2.0f, DiploShown299));

            // BetterEconomy - ksiega gospodarki (to samo co skrot Ctrl+Shift+M)
            v = V299("bee", "ksiega", null, () =>
            {
                var t = RType299("BetterEconomy.UI.Gauntlet.LedgerScreen");
                if (t == null) return "brak BetterEconomy (LedgerScreen)";
                // 299r4 (R3-83): przy Banner Kings BetterEconomy bierze ludnosc miast z BK (BannerKingsAdapter) i nie wypelnia wlasnej listy -
                // zakladka Cities ma zawsze 0 wierszy; ksiega otwierana mimo to, zakladka z wierszami wybierana w Ready (BeeTab299)
                _bee299Tab = -1; _bee299TabAt = 0; _bee299Tried.Clear();
                return RCallOk299(t, "Open") ? null : "brak LedgerScreen.Open";
            }, () => { var t = RType299("BetterEconomy.UI.Gauntlet.LedgerScreen"); if (t != null && Equals(RGet299(t, "IsOpen"), true)) RCallOk299(t, "Close"); },
                2.5f, () =>
                {
                    var t = RType299("BetterEconomy.UI.Gauntlet.LedgerScreen");
                    if (t == null || !Equals(RGet299(t, "IsOpen"), true)) return false;
                    var vm = RGet299(t, "_vm");
                    var rows = RGet299(vm, "_allRows") as System.Collections.ICollection;
                    if (rows == null || rows.Count > 0) return true;   // 299r3 (R2-72): ksiega z wierszami
                    return BeeTab299(vm);   // 299r4: zakladka bez wierszy - nastepna
                });
            // 299r3 (R2-72 "bee-ksiega: 0 towns tracked"): ksiega po co najmniej 1 dobie gry ze sledzonymi miastami - przed otwarciem czas plynie (druzyna stoi),
            // az BetterEconomy ma ludnosc miast i minela doba od startu widokow (najwyzej 75 s)
            v.Before = BeeReady299;
            v.BeforeMax = 75f;
            l.Add(v);

            // ROT - lista wojen fabularnych (wlasna warstwa ROT, autotest jej nie zamyka) i okno wydarzenia ROT (EventScreen; autotest klika po 1,5 s - Quick)
            l.Add(V299("rot", "wojny-fabularne", null, () =>
            {
                var t = RType299("ROT.SubModule");
                var mgr = t != null ? RGet299(t, "StorylinePopupManager") : null;
                if (mgr == null) return "brak ROT (SubModule.StorylinePopupManager)";
                if (!RCallOk299(mgr, "ShowStorylineWarsPopup")) return "brak ShowStorylineWarsPopup";
                _v299Obj = mgr;
                return null;
            }, () =>
            {
                var mgr = _v299Obj;
                _v299Obj = null;
                if (mgr != null && RGet299(mgr, "_datasource") != null) RCallOk299(mgr, "CloseQuery");
            }, 2.0f, () => _v299Obj != null && RGet299(_v299Obj, "_datasource") != null));
            l.Add(V299("rot", "wydarzenie", null, () =>
            {
                if (StoryWindow.IsOpen) return "inne okno opowiesci otwarte";
                var spec = new StoryWindow.Spec
                {
                    Key = "autotest299", Title = "A Raven Arrives",
                    Upper = "A raven lands on the steward's sill with a message sealed in grey wax.",
                    Lower = "The maester breaks the seal: the harvest in the Riverlands is late, and the lords ask for patience with the grain levy.",
                    DoneText = "Continue"
                };
                string how = StoryWindow.Show(spec);
                if (how == null) return "okno opowiesci nie pokazane";
                if (how != "ROT") { Log.Info(P299 + "okno wydarzenia: " + how + " - zdjecie okna zapasowego."); }
                return null;
            }, () =>
            {
                var s = StoryWindow.Open;
                if (s == null) return;
                PopIf299("EventPopupState");
                if (InformationManager.IsAnyInquiryActive()) InformationManager.HideInquiry();
                StoryWindow.OnClosed(s, "autotest zdjec 299");
            }, 0f, () => StoryWindow.IsOpen, true));

            // ============================================================ MIASTO
            foreach (var t in new[] { new[] { "miasto", "town" }, new[] { "arena", "town_arena" }, new[] { "zaulki", "town_backstreet" }, new[] { "twierdza", "town_keep" }, new[] { "czekanie", "town_wait_menus" } })
            {
                string id = t[1];
                l.Add(V299("osada", t[0], "town", () => Go624(id) ? null : "menu " + id + " nie weszlo (teraz " + (Cur624() ?? "-") + ")", () => Go624("town"), 2.0f));
            }
            l.Add(V299("osada", "werbunek", "town", () =>
            {
                var mc = Campaign.Current.CurrentMenuContext;
                if (mc == null) return "brak MenuContext";
                mc.OpenRecruitVolunteers();
                return null;
            }, () => { var c = MenuViewContext299(); if (c != null && RGet299(c, "_menuRecruitVolunteers") != null) RCallOk299(c, "CloseRecruitVolunteers"); },
                2.0f, () => { var c = MenuViewContext299(); return c != null && RGet299(c, "_menuRecruitVolunteers") != null; }));
            l.Add(V299("osada", "zarzadzanie", "town", () =>
            {
                var st = Settlement.CurrentSettlement;
                if (st == null || st.OwnerClan != Clan.PlayerClan) return "miasto nie gracza (zarzadzanie tylko we wlasnym)";
                Campaign.Current.CurrentMenuContext.OpenTownManagement();
                return null;
            }, () => { var c = MenuViewContext299(); if (c != null && RGet299(c, "_menuTownManagement") != null) RCallOk299(c, "CloseTownManagement"); },
                2.5f, () => { var c = MenuViewContext299(); return c != null && RGet299(c, "_menuTownManagement") != null; }));
            l.Add(V299("osada", "ranking-turniejow", "town", () => { Campaign.Current.CurrentMenuContext.OpenTournamentLeaderboards(); return null; },
                () => { var c = MenuViewContext299(); if (c != null && RGet299(c, "_menuTournamentLeaderboard") != null) RCallOk299(c, "CloseTournamentLeaderboard"); },
                2.0f, () => { var c = MenuViewContext299(); return c != null && RGet299(c, "_menuTournamentLeaderboard") != null; }));
            l.Add(V299("osada", "wybor-oddzialu", "town", () =>
            {
                var mp = MobileParty.MainParty;
                if (mp == null) return "brak druzyny";
                Campaign.Current.CurrentMenuContext.OpenTroopSelection(mp.MemberRoster, TroopRoster.CreateDummyTroopRoster(), c => true, r => { }, 5, 1);
                return null;
            }, () => { var c = MenuViewContext299(); if (c != null && RGet299(c, "_menuTroopSelection") != null) RCallOk299(c, "CloseTroopSelection"); },
                2.0f, () => { var c = MenuViewContext299(); return c != null && RGet299(c, "_menuTroopSelection") != null; }));

            l.Add(V299("ekw", "handel", "town", () => { InventoryScreenHelper.ActivateTradeWithCurrentSettlement(); return null; },
                () => { if (ActiveName299() == "InventoryState") InventoryScreenHelper.CloseScreen(true); }, 2.5f, () => ActiveName299() == "InventoryState"));
            l.Add(V299("ekw", "schowek", "town", () =>
            {
                var st = Settlement.CurrentSettlement;
                var stash = st != null ? RGet299(st, "Stash") as ItemRoster : null;
                InventoryScreenHelper.OpenScreenAsStash(stash ?? new ItemRoster());
                return null;
            }, () => { if (ActiveName299() == "InventoryState") InventoryScreenHelper.CloseScreen(true); }, 2.5f, () => ActiveName299() == "InventoryState"));
            l.Add(V299("ekw", "lup", "town", () =>
            {
                // 299r2: klucz PartyBase.MainParty - gra czyta lup z itemRostersToLoot[PartyBase.MainParty]; z kluczem osady ekran sie nie otwieral
                if (PartyBase.MainParty == null) return "brak druzyny gracza";
                InventoryScreenHelper.OpenScreenAsLoot(new Dictionary<PartyBase, ItemRoster> { { PartyBase.MainParty, LootRoster299() } });
                return null;
            }, () => { if (ActiveName299() == "InventoryState") InventoryScreenHelper.CloseScreen(true); }, 2.5f, () => ActiveName299() == "InventoryState"));

            l.Add(V299("druzyna", "okup", "town", () => { PartyScreenHelper.OpenScreenAsRansom(); return null; },
                () => { if (ActiveName299() == "PartyState") PartyScreenHelper.CloseScreen(false, true); }, 2.5f, () => ActiveName299() == "PartyState"));
            l.Add(V299("druzyna", "lup", "town", () =>
            {
                PartyScreenHelper.OpenScreenAsLoot(LootTroops299(), TroopRoster.CreateDummyTroopRoster(), new TextObject("{=!}Captives"), 100);
                return null;
            }, () => { if (ActiveName299() == "PartyState") PartyScreenHelper.CloseScreen(false, true); }, 2.5f, () => ActiveName299() == "PartyState"));
            l.Add(V299("druzyna", "wymiana", "town", () =>
            {
                PartyScreenHelper.OpenScreenWithDummyRosterWithMainParty(LootTroops299(), TroopRoster.CreateDummyTroopRoster(), new TextObject("{=!}Sworn Swords"), 100,
                    (lm, lp, rm, rp, ll, rl) => new Tuple<bool, TextObject>(true, null), (lo, lm, lp, ro, rm, rp, fc) => { }, (ch, ty, sd, lo) => true);
                return null;
            }, () => { if (ActiveName299() == "PartyState") PartyScreenHelper.CloseScreen(false, true); }, 2.5f, () => ActiveName299() == "PartyState"));
            l.Add(V299("druzyna", "zaloga", "town", () =>
            {
                var st = Settlement.CurrentSettlement;
                if (st == null || st.OwnerClan != Clan.PlayerClan) return "miasto nie gracza (oddanie zalogi tylko we wlasnym)";
                PartyScreenHelper.OpenScreenAsDonateGarrisonWithCurrentSettlement();
                return null;
            }, () => { if (ActiveName299() == "PartyState") PartyScreenHelper.CloseScreen(false, true); }, 2.5f, () => ActiveName299() == "PartyState"));
            l.Add(V299("druzyna", "jency", "town", () =>
            {
                var st = Settlement.CurrentSettlement;
                if (st == null || st.OwnerClan != Clan.PlayerClan) return "miasto nie gracza (lochy tylko we wlasnym)";
                PartyScreenHelper.OpenScreenAsManagePrisoners();
                return null;
            }, () => { if (ActiveName299() == "PartyState") PartyScreenHelper.CloseScreen(false, true); }, 2.5f, () => ActiveName299() == "PartyState"));

            foreach (var t in new[] { new[] { "populacja", "population" }, new[] { "tytuly", "titles" }, new[] { "kultury", "cultures" }, new[] { "religie", "religions" } })
            {
                string id = t[1];
                l.Add(V299("bk", t[0], "town", () => id == "religions" && BkReligionOff299() ? "religie wylaczone w opcjach Banner Kings (EnableReligion)" : BkWindow299(id), () => CloseBk624(), 2.5f, BkShown299));
            }
            // 299r3 (R2-69 "bk-gildia = bk-populacja"): BK nie ma osobnego okna gildii - "guild" (opcja menu Manage guild) laduje PopulationWindow
            // (BannerKingsMapView.GetVM: default). Gildia, merkantylizm i dochody cechow sa na zakladce Economy tego okna - zdjecie z ta zakladka
            // (PopulationVM.SetSelectedCategory(1)), gdy IsEconomySelected
            // 299r4 (R3-83 "bk-gildia = Economy"): nazwa zgodna z trescia - bk-ekonomia (zakladka Economy okna ludnosci BK)
            l.Add(V299("bk", "ekonomia", "town", () =>
            {
                string r = BkWindow299("guild");
                if (r != null) return r;
                var vm = BkVm299();
                if (vm == null) return "brak VM okna BK";
                return RCallOk299(vm, "SetSelectedCategory", 1) ? null : "brak PopulationVM.SetSelectedCategory (okno inne niz ludnosc)";
            }, () => CloseBk624(), 2.5f, () => BkShown299() && Equals(RGet299(BkVm299(), "IsEconomySelected"), true)));
            l.Add(V299("port", "handel", "town", () =>
            {
                var st = Settlement.CurrentSettlement;
                if (st == null || st.Town == null) return "brak miasta";
                if (!Equals(RGet299(st, "HasPort"), true)) return "miasto bez portu albo brak NavalDLC (" + st.Name + ")";
                PortStateHelper.OpenAsTrade(st.Town);
                return null;
            }, () => PopIf299("PortState"), 3.0f, () => ActiveName299() == "PortState"));
            l.Add(V299("port", "flota", "town", () =>
            {
                var st = Settlement.CurrentSettlement;
                if (st == null || !Equals(RGet299(st, "HasPort"), true)) return "miasto bez portu albo brak NavalDLC";
                var ships = PartyBase.MainParty != null ? PartyBase.MainParty.Ships : null;
                if (ships == null || ships.Count == 0) return "druzyna gracza bez statkow (flota pusta)";
                PortStateHelper.OpenAsManageFleet(new MBList<TaleWorlds.CampaignSystem.Naval.Ship>());
                return null;
            }, () => PopIf299("PortState"), 3.0f, () => ActiveName299() == "PortState"));
            l.Add(V299("osada", "port-menu", "town", () => Go624("port_menu") ? null : "menu port_menu nie weszlo (miasto bez portu albo brak NavalDLC; teraz " + (Cur624() ?? "-") + ")", () => Go624("town"), 2.0f));
            l.Add(V299("osada", "lochy", "town", () => Go624("town_keep_dungeon") ? null : "menu town_keep_dungeon nie weszlo (teraz " + (Cur624() ?? "-") + ")", () => Go624("town"), 2.0f));

            // 299r3 (R2-69 "arena-hud/-opcje brak kroku", "scena-esc / scena-hud-off pominiete"): misje otwierane przez widok - town_arena -> Practice fight
            // i town_backstreet -> Visit the tavern w miescie bez turnieju; autotest CrashScribe zostaje wstrzymany, zdjecia robi Mission299
            // (arena-hud, -rbm-status, -esc, -opcje, -zabici; scena-rozmowa, -hud, -rbm-status, -esc, -opcje - z parami -off), potem wyjscie z misji
            v = V299("misja", "arena", "town-arena", () =>
            {
                if (Mission.Current != null) return "inna misja w toku";
                if (!Go624("town_arena")) return "menu town_arena nie weszlo (teraz " + (Cur624() ?? "-") + ")";
                MisStart299("arena");
                string r = ClickOption299("mno_enter_practice_fight");
                if (r != null) { _v299Mis = null; _v299MisWant = false; }
                return r;
            }, () => Go624("town"), 25f, () => _v299MisSeen && Mission.Current == null);
            v.NoShot = true; v.NoOff = true;
            l.Add(v);
            v = V299("misja", "karczma", "town-arena", () =>
            {
                if (Mission.Current != null) return "inna misja w toku";
                if (!Go624("town_backstreet")) return "menu town_backstreet nie weszlo (teraz " + (Cur624() ?? "-") + ")";
                MisStart299("scena");
                string r = ClickOption299("town_tavern");
                if (r != null) { _v299Mis = null; _v299MisWant = false; }
                return r;
            }, () => Go624("town"), 25f, () => _v299MisSeen && Mission.Current == null);
            v.NoShot = true; v.NoOff = true;
            l.Add(v);

            // ============================================================ ZAMEK, WIES, KRYJOWKA
            l.Add(V299("osada", "zamek", "castle", () => Go624("castle") ? null : "menu castle nie weszlo", null, 2.0f));
            l.Add(V299("osada", "zamek-lochy", "castle", () => Go624("castle_dungeon") ? null : "menu castle_dungeon nie weszlo (teraz " + (Cur624() ?? "-") + ")", () => Go624("castle"), 2.0f));
            l.Add(V299("osada", "zamek-werbunek", "castle", () =>
            {
                var mc = Campaign.Current.CurrentMenuContext;
                if (mc == null) return "brak MenuContext";
                mc.OpenRecruitVolunteers();
                return null;
            }, () => { var c = MenuViewContext299(); if (c != null && RGet299(c, "_menuRecruitVolunteers") != null) RCallOk299(c, "CloseRecruitVolunteers"); },
                2.0f, () => { var c = MenuViewContext299(); return c != null && RGet299(c, "_menuRecruitVolunteers") != null; }));
            l.Add(V299("osada", "wies", "village", () => Go624("village") ? null : "menu village nie weszlo", null, 2.0f));
            l.Add(V299("bk", "majatki", "village", () => BkWindow299("estates"), () => CloseBk624(), 2.5f, BkShown299));
            l.Add(V299("bk", "projekt-wsi", "village", () => BkWindow299("vilage_project"), () => CloseBk624(), 2.5f, BkShown299));
            l.Add(V299("osada", "kryjowka", "hideout", () => Cur624() == "hideout_place" ? null : "menu kryjowki nie stoi (teraz " + (Cur624() ?? "-") + ")", null, 2.0f));
            return l;
        }
    }
}
