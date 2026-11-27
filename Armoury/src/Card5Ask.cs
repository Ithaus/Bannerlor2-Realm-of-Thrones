using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 622a - WSPOLNE OKIENKO NA KARCIE STYLU 5 (katalog docs/WIDOKI-STYL5-KATALOG.md, sekcja B "Generic info/decision popup", partia 2). Jedna funkcja zamiast
    /// InformationManager.ShowInquiry i MBInformationManager.ShowMultiSelectionInquiry we WSZYSTKICH naszych wywolaniach (te same podpisy i dane - InquiryData,
    /// MultiSelectionInquiryData): okienko gry pokazuje sie jako karta herbowa Card5 (pergamin z herbem gracza, tekst do lewej, wiersze listy z znaczkiem -
    /// kwadrat = kilka do wyboru, mniejszy = jeden - obrazek gry gdy jest, podpowiedz; przyciski jak w okienku). Okienka gry innych modow i gry - bez zmian,
    /// z jednym wyjatkiem 624m-d: okna cudzych modow otwarte w skutku opcji naszych menu osad (zakres InquiryDivert624.Scope) przychodza przez Divert ponizej -
    /// te same zasady, zapas to samo okno gry (InVanilla - latka InquiryDivert624 je przepuszcza), akcje przyciskow znow w zakresie (lancuch wyborow na karcie).
    /// TE SAME ZASADY CO OKIENKO GRY (GauntletQueryManager / SingleQueryPopUpVM / MultiSelectionQueryPopUpVM, zdekompilowane):
    ///  - pauza: pauseGameActiveState = RegisterActiveStateDisableRequest (od chwili wywolania - takze z ticku menu oczekiwania) i MBCommon.PauseGameEngine przy
    ///    otwartej karcie; zdjete po akcji przycisku (jak CloseQuery po akcji okienka);
    ///  - Enter = przycisk "tak" (gdy pokazany i wlaczony), Esc = "nie" (gdy pokazany); bez "nie" Esc nic nie robi (jak okienko gry);
    ///  - lista: min/max zaznaczonych (przycisk "tak" wylaczony poza zakresem), max 1 = wybor jednego (zaznaczenie zdejmuje inne), wiersz wylaczony nie daje sie
    ///    zaznaczyc, podpowiedz przy najechaniu; "tak" dostaje zaznaczone w kolejnosci listy, "nie" pusta liste;
    ///  - kolejka: drugie okienko czeka za pierwszym (nasze w naszej kolejce, okienko gry na ekranie - nasze czeka, az zniknie); to samo okienko drugi raz - pominiete;
    ///  - AnyActive = IsAnyInquiryActive + nasza karta/kolejka/akcja w toku (wszystkie nasze sprawdzenia "czy okienko stoi" ida tedy - AskFails, Watch, bramki).
    /// OTWARCIE: zawsze w nastepnej klatce aplikacji (AppTick, z SubModuleMain zaraz po Card5.AppTick) - nie z ticku menu ani kampanii (wzor DistrictRaid.Card619).
    /// ZAPAS = DOKLADNIE STARE OKIENKO: klucz MCM Card5Popups622 NIE, autotest CrashScribe (LogGate tryb 1/2 - autotest odpowiada okienkom gry, a WindowPhotos
    /// je fotografuje), czas wygasania okienka, prioritize, brak taktu kart, nie ekran mapy (MapScreen) albo nie stan mapy, misja, rozmowa, inna karta Card5
    /// otwarta, brak prefabu/pergaminu, wyjatek. KARTA ZAMKNIETA BEZ WYBORU (zmiana ekranu albo menu, start misji, inna karta - Card5.FrameTick): to samo okienko
    /// wraca jako stare okienko gry (okienko gry zostaloby na ekranie - decyzja nigdy nie ginie, AskFails liczy jak dotad). HideInquiry naszych sprawdzen -
    /// Hide (zamyka nasza karte bez akcji, jak CloseQuery).
    /// Zostaja okienkiem gry: okienka tekstu (TextInquiry - pole wpisywania), CraftPopup (wynik kucia - Jeff chce okno gry), zapasy kart 619 (Night Falls / panel O
    /// - NightRest, krok rabunku - DistrictRaid: maja wlasna karte i klucz).
    /// Linie "Karta 5 okienka (622a): ..." - pierwsze 20 otwarc, zapasow i powrotow do okienka, potem co 50.
    /// </summary>
    internal static partial class Card5Ask
    {
        internal const string P = "Karta 5 okienka (622a): ";
        internal const string Key = "okienko";

        private sealed class Req
        {
            public InquiryData One;
            public MultiSelectionInquiryData Many;
            public bool Pause, Prio, Photo, Back;
            public bool Paused, EngineOff;
            public string PhotoName;
            public Card5Deal Deal;          // 622b: karta decyzji (fakty, herb drugiej strony, wiersze wyboru) - null = zwykla karta 622a
            public bool Optional;           // 622b: karta nad menu bez dawnego okienka - nie da sie / zamknieta bez wyboru = nic (menu zostaje jak dotad)
            public string NeedMenu;         // 622b: karta tylko przy tym menu gry (inne menu - porzucona)
            public string Divert;           // 624m-d: okno innego modu przechwycone w zakresie InquiryDivert624 (opis zakresu) - null = nasze wywolanie
            public int Since;
            public readonly object Token = new object();
            public string Title { get { return One != null ? One.TitleText : Many != null ? Many.TitleText : "-"; } }
        }

        private static readonly List<Req> _queue = new List<Req>();
        private static Req _open;
        private static Card5VM _vm;
        private static Card5ButtonVM _ok;
        private static readonly List<Card5ItemVM> _rows = new List<Card5ItemVM>();
        private static bool _choosing, _firing, _hiding;
        private static int _frameSeen;
        private static string _photoName;
        private static int _shown, _vanilla, _back, _drops;

        internal static bool On { get { var s = Settings.Current; return s != null && s.Card5Popups622; } }

        private static bool Say(int n) { return n <= 20 || n % 50 == 0; }

        // ------------------------------------------------------------ wywolania (te same podpisy co InformationManager / MBInformationManager)

        /// <summary>Jak InformationManager.ShowInquiry - przy kluczu karta stylu 5, inaczej (albo gdy karta nie moze) stare okienko gry.</summary>
        public static void ShowInquiry(InquiryData data, bool pauseGameActiveState = false, bool prioritize = false)
        {
            Route(new Req { One = data, Pause = pauseGameActiveState, Prio = prioritize });
        }

        /// <summary>Jak MBInformationManager.ShowMultiSelectionInquiry - przy kluczu karta stylu 5 z wierszami listy, inaczej stare okienko gry.</summary>
        public static void ShowMultiSelectionInquiry(MultiSelectionInquiryData data, bool pauseGameActiveState = false, bool prioritize = false)
        {
            Route(new Req { Many = data, Pause = pauseGameActiveState, Prio = prioritize });
        }

        /// <summary>624m-d: okno gry innego modu przechwycone w zakresie InquiryDivert624 (prefiks GauntletQueryManager.CreateQuery / CreateMultiSelectionQuery).
        /// Dalej jak nasze wywolanie; kazdy zapas = dokladnie to okno gry, akcje przyciskow w zakresie where (nastepne okno lancucha tez na karcie).</summary>
        internal static void Divert(InquiryData one, MultiSelectionInquiryData many, bool pauseGameActiveState, bool prioritize, string where)
        {
            Route(new Req { One = one, Many = many, Pause = pauseGameActiveState, Prio = prioritize, Divert = where ?? "-" });
        }

        private static int _vanillaDepth;

        /// <summary>624m-d: true, gdy Card5Ask sam otwiera okno gry (zapas, Vanilla) - latka InquiryDivert624 je przepuszcza (bez petli).</summary>
        internal static bool InVanilla { get { return _vanillaDepth > 0; } }

        /// <summary>Jak InformationManager.IsAnyInquiryActive, z nasza karta: otwarta, czekajaca w kolejce albo akcja jej przycisku w toku (okienko gry jest
        /// "aktywne" takze w czasie swojej akcji).</summary>
        internal static bool AnyActive()
        {
            bool game = false;
            try { game = InformationManager.IsAnyInquiryActive(); } catch { }
            if (game || _firing) return true;
            if (_open != null && Card5.IsOpen && Card5.Key == Key) return true;
            if (_queue.Count > 0)
            {
                if (unchecked(Environment.TickCount - _frameSeen) > 2000) Flush("takt kart nie biegnie");   // bezpiecznik: kolejka nie moze wisiec
                if (_queue.Count > 0) return true;
                try { return InformationManager.IsAnyInquiryActive(); } catch { return false; }
            }
            return false;
        }

        /// <summary>Jak InformationManager.HideInquiry: okienko gry na ekranie - zamkniete (jak dotad); inaczej nasza karta zamknieta bez akcji (jak CloseQuery).</summary>
        internal static void Hide()
        {
            try
            {
                if (InformationManager.IsAnyInquiryActive()) { InformationManager.HideInquiry(); return; }
                if (_open != null && Card5.IsOpen && Card5.Key == Key)
                {
                    _hiding = true;
                    try { Card5.Close("HideInquiry"); } finally { _hiding = false; }
                }
            }
            catch (Exception e) { Card5.Stumble("Ask.Hide", e); }
        }

        // ------------------------------------------------------------ kierowanie

        private static string NotNow(Req r)
        {
            if (r.One == null && r.Many == null) return "brak danych";
            if (r.Photo) return null;
            if (!On && r.Deal == null) return "klucz Card5Popups622 NIE";
            int m = LogGate.Mode;
            if (m == 1 || m == 2) return "autotest (okienka gry odpowiada autotest)";
            if (r.One != null && r.One.ExpireTime > 0f) return "okienko z czasem wygasania";
            if (r.Prio) return "okienko pierwszenstwa (prioritize)";
            if (unchecked(Environment.TickCount - _frameSeen) > 2000) return "takt kart nie biegnie";
            if (Campaign.Current == null) return "brak kampanii";
            return null;
        }

        private static void Route(Req r)
        {
            try
            {
                if (_photoName != null && r.Divert == null) { r.Photo = true; r.PhotoName = _photoName; _photoName = null; }
                string why = NotNow(r);
                if (why != null) { Vanilla(r, why, false); return; }
                if (Same(r)) { _drops++; if (Say(_drops)) Log.Info(P + "\"" + r.Title + "\" juz na karcie albo w kolejce - pominiete jak w okienku gry (" + _drops + ")."); return; }
                if (r.Pause && !r.Photo) PauseOn(r);
                r.Since = Environment.TickCount;
                _queue.Add(r);
            }
            catch (Exception e)
            {
                Card5.Stumble("Ask.Route", e);
                _queue.Remove(r);
                if (!r.Photo) Vanilla(r, "wyjatek", true);
            }
        }

        private static bool Same(Req r)
        {
            Func<Req, bool> eq = x => x != null && (r.One != null ? x.One != null && (ReferenceEquals(x.One, r.One) || x.One.HasSameContentWith(r.One))
                                                                  : x.Many != null && (ReferenceEquals(x.Many, r.Many) || x.Many.HasSameContentWith(r.Many)));
            if (eq(_open) && Card5.IsOpen) return true;
            foreach (var q in _queue) if (eq(q)) return true;
            return false;
        }

        /// <summary>Stare okienko gry z tymi samymi danymi (nasza pauza zdjeta - okienko bierze swoja). Zdjecie - nigdy (akcje sa prawdziwe).</summary>
        private static void Vanilla(Req r, string why, bool log)
        {
            PauseOff(r);
            if (r.Photo) { Log.Info(P + "zdjecie \"" + r.Title + "\" pominiete (" + why + ")."); return; }
            if (r.Optional) { Log.Info(PD + "karta nad menu \"" + r.Title + "\" pominieta (" + why + ") - menu gry jak dotad."); return; }
            if (log || (On && why != "klucz Card5Popups622 NIE"))
            {
                _vanilla++;
                if (Say(_vanilla)) Log.Info(P + "\"" + r.Title + "\" - stare okienko gry (" + why + "; razem " + _vanilla + ").");
            }
            _vanillaDepth++;   // 624m-d: okno gry z tymi samymi danymi - latka InquiryDivert624 przepuszcza (takze okno innego modu w zakresie)
            try
            {
                if (r.One != null) InformationManager.ShowInquiry(r.One, r.Pause, r.Prio);
                else if (r.Many != null) MBInformationManager.ShowMultiSelectionInquiry(r.Many, r.Pause, r.Prio);
            }
            finally { _vanillaDepth--; }
        }

        private static void Flush(string why)
        {
            var list = new List<Req>(_queue);
            _queue.Clear();
            foreach (var r in list) { try { Vanilla(r, why, true); } catch (Exception e) { Card5.Stumble("Ask.Flush", e); } }
        }

        private static void PauseOn(Req r)
        {
            if (r.Paused) return;
            try
            {
                var gsm = GameStateManager.Current;
                if (gsm != null) { gsm.RegisterActiveStateDisableRequest(r.Token); r.Paused = true; }
            }
            catch (Exception e) { r.Paused = false; Card5.Stumble("Ask.PauseOn", e); }
        }

        private static void PauseOff(Req r)
        {
            if (r == null) return;
            if (r.EngineOff) { r.EngineOff = false; try { MBCommon.UnPauseGameEngine(); } catch (Exception e) { Card5.Stumble("Ask.UnPauseEngine", e); } }
            if (!r.Paused) return;
            r.Paused = false;
            try { var gsm = GameStateManager.Current; if (gsm != null) gsm.UnregisterActiveStateDisableRequest(r.Token); }
            catch (Exception e) { Card5.Stumble("Ask.PauseOff", e); }
        }

        // ------------------------------------------------------------ takt (SubModuleMain.Card5Tick - co klatke, po Card5.AppTick)

        internal static void AppTick()
        {
            _frameSeen = Environment.TickCount;
            try { InquiryDivert624.Tick(); } catch (Exception e) { Card5.Stumble("Ask.Divert624", e); }   // 624m-d: klucz na wczytany zapis, leniwe wpiecie latek
            if (_open == null && _queue.Count == 0) return;
            try { Tick(); }
            catch (Exception e) { Card5.Stumble("Ask.Tick", e); }
        }

        private static void Tick()
        {
            if (_open != null)
            {
                if (Card5.IsOpen && Card5.Key == Key) return;
                Closed("karta zamknieta poza okienkiem");   // bezpiecznik (callback Card5 nie przyszedl)
                if (_open != null) return;
            }
            while (_queue.Count > 0)
            {
                var r = _queue[0];
                if (r.Back)   // karta zamknieta bez wyboru - okienko gry od razu (w kolejce okienek gry, jesli inne stoi)
                {
                    _queue.RemoveAt(0);
                    Vanilla(r, "karta zamknieta bez wyboru", true);
                    continue;
                }
                if (InformationManager.IsAnyInquiryActive()) return;   // okienko gry na ekranie - nasze czeka (jak kolejka okienek gry)
                if (MenuPending() && unchecked(Environment.TickCount - r.Since) < 1500) return;   // menu zaraz sie zmieni (SetNextMenu) - karta po zmianie, nie przed
                if (r.Optional && ScreenNotReady() != null && unchecked(Environment.TickCount - r.Since) < 3000) return;   // 622b: karta nad menu czeka chwile (koniec rozmowy)
                _queue.RemoveAt(0);
                if (r.NeedMenu != null && r.NeedMenu != CurrentMenuId()) { Vanilla(r, "menu juz inne niz " + r.NeedMenu, true); continue; }
                ShopCards622.Yield("okienko \"" + r.Title + "\"");   // 622c: karta sklepu/ksiegi ustepuje okienku (wraca po nim) - zamiast okienka gry pod karta
                string why = ScreenNotReady();
                if (why != null) { Vanilla(r, why, true); return; }
                why = Open(r);
                if (why != null) { Vanilla(r, why, true); return; }
                return;
            }
        }

        /// <summary>Konsekwencja opcji ustawila nastepne menu (GameMenuManager.NextGameMenuId) - karta otwarta przed zmiana zamknelaby sie zaraz po niej.</summary>
        private static bool MenuPending()
        {
            try { var c = Campaign.Current; return c != null && c.GameMenuManager != null && !string.IsNullOrEmpty(c.GameMenuManager.NextGameMenuId); }
            catch { return false; }
        }

        /// <summary>Karta tylko na mapie kampanii (takze z menu nad mapa): stan mapy, MapScreen na wierzchu, bez misji, rozmowy i innej karty Card5.</summary>
        private static string ScreenNotReady()
        {
            var c = Campaign.Current;
            if (c == null) return "brak kampanii";
            var gsm = GameStateManager.Current;
            if (gsm == null || !(gsm.ActiveState is MapState)) return "nie stan mapy";
            if (Mission.Current != null) return "misja";
            var top = ScreenManager.TopScreen;
            if (top == null || !(top is SandBox.View.Map.MapScreen)) return "na wierzchu nie mapa (" + (top != null ? top.GetType().Name : "-") + ")";
            var cm = c.ConversationManager;
            if (cm != null && (cm.IsConversationInProgress || cm.IsConversationFlowActive)) return "rozmowa";
            if (Card5.IsOpen) return "inna karta otwarta (" + Card5.Key + ")";
            if (SpoilsWindow.Busy) return "okno lupu";
            if (StewardReport618.IsOpen) return "okno raportu 618";
            return null;
        }

        // ------------------------------------------------------------ karta

        private static string Open(Req r)
        {
            Card5VM vm = null;
            try
            {
                _rows.Clear(); _ok = null;
                string date = "";
                try { date = CampMenuCard619.DateText(); } catch { }
                vm = new Card5VM(r.One != null ? r.One.TitleText : r.Many.TitleText, date);
                vm.EscKeepsOpen = true;   // Esc tylko przyciskiem "nie" (bez niego nic - jak okienko gry)
                bool photo = r.Photo;
                if (r.Deal != null) BuildDeal(vm, r);   // 622b
                else if (r.One != null) BuildOne(vm, r.One, photo);
                else BuildMany(vm, r.Many, photo, null);
                _open = r; _vm = vm;
                string err = Card5.Open(vm, null, Key, Closed);
                if (err != null)
                {
                    _open = null; _vm = null; _rows.Clear(); _ok = null;
                    try { vm.OnFinalize(); } catch { }
                    return "karta nie weszla: " + err;
                }
                if (r.Pause && !photo)
                {
                    PauseOn(r);
                    try { MBCommon.PauseGameEngine(); r.EngineOff = true; } catch (Exception e) { Card5.Stumble("Ask.PauseEngine", e); }
                }
                try { InformationManager.HideTooltip(); } catch { }
                string snd = r.One != null ? r.One.SoundEventPath : r.Many.SoundEventPath;
                if (!photo && !string.IsNullOrEmpty(snd)) { try { TaleWorlds.Engine.SoundEvent.PlaySound2D(snd); } catch { } }
                _shown++;
                if (Say(_shown) || photo)
                    Log.Info(P + "\"" + r.Title + "\" na karcie (" + (r.One != null ? "tak/nie" : "lista " + _rows.Count + " wierszy, wybor " + r.Many.MinSelectableOptionCount + "-" + r.Many.MaxSelectableOptionCount)
                             + (r.Pause ? ", pauza" : "") + (photo ? ", autotest zdjec " + r.PhotoName : "") + (r.Divert != null ? ", okno innego modu z " + r.Divert : "")
                             + "; razem " + _shown + ").");
                return null;
            }
            catch (Exception e)
            {
                Card5.Stumble("Ask.Open", e);
                if (ReferenceEquals(_open, r))
                {
                    if (Card5.IsOpen && Card5.Key == Key) { _hiding = true; try { Card5.Close("blad okienka"); } finally { _hiding = false; } }
                    _open = null; _vm = null;
                }
                try { if (vm != null && !Card5.IsOpen) vm.OnFinalize(); } catch { }
                return "wyjatek " + e.GetType().Name;
            }
        }

        private static void BuildOne(Card5VM vm, InquiryData d, bool photo)
        {
            vm.SetBody299(d.Text ?? "");   // 299r5 (R4-74): linie "Etykieta: wartosc" jako tabela w B
            string keys = "";
            if (d.IsAffirmativeOptionShown)
            {
                bool en = true; string why = null;
                if (d.GetIsAffirmativeOptionEnabled != null) { var t = d.GetIsAffirmativeOptionEnabled(); en = t.Item1; why = t.Item2; }
                _ok = vm.AddButton(new Card5ButtonVM(d.AffirmativeText ?? "OK", delegate { PressOne(true); }, false, why, en, why), true, false);
                keys = "Enter - " + (d.AffirmativeText ?? "OK");
            }
            if (d.IsNegativeOptionShown)
            {
                bool en = true; string why = null;
                if (d.GetIsNegativeOptionEnabled != null) { var t = d.GetIsNegativeOptionEnabled(); en = t.Item1; why = t.Item2; }
                vm.AddButton(new Card5ButtonVM(d.NegativeText ?? "Cancel", delegate { PressOne(false); }, false, why, en, why), false, true);
                keys += (keys.Length > 0 ? "      " : "") + "Esc - " + (d.NegativeText ?? "Cancel");
            }
            vm.FooterText = keys;
        }

        private static void BuildMany(Card5VM vm, MultiSelectionInquiryData d, bool photo, Card5Deal deal)
        {
            vm.SetBody299(d.DescriptionText ?? "");   // 299r5 (R4-74)
            bool one = d.MaxSelectableOptionCount == 1;
            if (d.InquiryElements != null)
                foreach (var el in d.InquiryElements)
                {
                    if (el == null) continue;
                    var row = new Card5ItemVM(el, !one, OnRow, deal != null ? deal.ImageOf(el) : null);
                    _rows.Add(row);
                    vm.AddItem(row);
                }
            _ok = vm.AddButton(new Card5ButtonVM(d.AffirmativeText ?? "OK", delegate { PressMany(true); }, false), true, false);
            if (d.IsExitShown) vm.AddButton(new Card5ButtonVM(d.NegativeText ?? "Cancel", delegate { PressMany(false); }, false), false, true);
            RefreshMany();
        }

        private static int Picked() { int n = 0; foreach (var r in _rows) if (r.Selected) n++; return n; }

        /// <summary>Przycisk "tak" listy i stopka - po kazdym kliknieciu wiersza (jak RefreshIsButtonOkEnabled okienka gry).</summary>
        private static void RefreshMany()
        {
            var r = _open;
            if (r == null || r.Many == null || _vm == null) return;
            var d = r.Many;
            int n = Picked(), min = d.MinSelectableOptionCount, max = d.MaxSelectableOptionCount;
            bool ok = (max <= 0 || n <= max) && n >= min;
            string why = ok ? null : n < min ? (min == 1 ? "Choose one first." : "Choose at least " + min + ".") : "Choose at most " + max + ".";
            if (_ok != null) _ok.SetEnabled(ok, why);
            string need = max == 1 ? (min >= 1 ? "Choose one" : "Choose one, or none") : max <= 0 ? (min > 0 ? "Choose at least " + min : "Choose any")
                        : min == max ? "Choose " + min : "Choose " + min + " to " + max;
            string keys = "Enter - " + (d.AffirmativeText ?? "OK") + (d.IsExitShown ? "      Esc - " + (d.NegativeText ?? "Cancel") : "");
            _vm.FooterText = need + (max != 1 ? " (" + n + " chosen)" : "") + "." + (char)10 + keys;   // 623s3: klawisze w osobnej linii (zdjecie okienko-wiele: "Esc -" / "Back" rozdzielone)
        }

        private static void OnRow(Card5ItemVM row)
        {
            try
            {
                var r = _open;
                if (r == null || r.Many == null || row == null || !row.Enabled) return;
                bool now = !row.Selected;
                if (now && r.Many.MaxSelectableOptionCount == 1) foreach (var o in _rows) if (!ReferenceEquals(o, row)) o.SetSelected(false);
                row.SetSelected(now);
                RefreshMany();
            }
            catch (Exception e) { Card5.Stumble("Ask.Row", e); }
        }

        private static void PressOne(bool yes)
        {
            var r = _open;
            if (r == null || r.One == null) return;
            var d = r.One;
            if (yes && d.GetIsAffirmativeOptionEnabled != null && _ok != null)   // stan przycisku od nowa przy kliknieciu (okienko gry sprawdza co klatke)
            {
                var t = d.GetIsAffirmativeOptionEnabled();
                if (!t.Item1) { _ok.SetEnabled(false, t.Item2); try { if (!string.IsNullOrEmpty(t.Item2)) InformationManager.DisplayMessage(new InformationMessage(t.Item2)); } catch { } return; }
            }
            Fire(r, yes ? d.AffirmativeAction : d.NegativeAction, yes ? "tak" : "nie");
        }

        private static void PressMany(bool yes)
        {
            var r = _open;
            if (r == null || r.Many == null) return;
            var d = r.Many;
            if (!yes) { var neg = d.NegativeAction; Fire(r, neg == null ? (Action)null : delegate { neg(new List<InquiryElement>()); }, "nie"); return; }
            var list = new List<InquiryElement>();
            foreach (var row in _rows) if (row.Selected) list.Add(row.Element);
            var aff = d.AffirmativeAction;
            Fire(r, aff == null ? (Action)null : delegate { aff(list); }, "tak (" + list.Count + ")");
        }

        /// <summary>Wybor: karta zdjeta, akcja okienka (w czasie akcji AnyActive = true i pauza trzyma - jak okienko gry, ktore zamyka sie po akcji), pauza zdjeta.
        /// Zdjecie (autotest) - bez akcji.</summary>
        private static void Fire(Req r, Action act, string how)
        {
            _choosing = true;
            try { Card5.Close("wybor " + how); } finally { _choosing = false; }
            _open = null; _vm = null; _rows.Clear(); _ok = null;
            if (r.Photo) { PauseOff(r); return; }
            _firing = true;
            try
            {
                if (act != null)
                {
                    if (r.Divert != null) { using (InquiryDivert624.Scope(r.Divert)) act(); }   // 624m-d: nastepne okno lancucha innego modu tez na karte
                    else act();
                }
            }
            catch (Exception e) { Card5.Stumble("Ask.Action \"" + r.Title + "\"", e); }
            finally { _firing = false; PauseOff(r); }
        }

        /// <summary>Zamkniecie karty (Card5 - z kazdego powodu). Bez wyboru: to samo okienko wraca jako okienko gry (w nastepnej klatce, przed nasza kolejka).</summary>
        private static void Closed(string why)
        {
            var r = _open;
            if (_choosing) return;   // Fire sprzata sam
            _open = null; _vm = null; _rows.Clear(); _ok = null;
            if (r == null) return;
            if (r.Photo || _hiding) { PauseOff(r); return; }
            if (r.Optional) { PauseOff(r); Log.Info(PD + "karta nad menu \"" + r.Title + "\" zamknieta bez wyboru (" + why + ") - menu gry zostaje."); return; }
            if (Campaign.Current == null) { PauseOff(r); return; }
            PauseOff(r);
            _back++;
            if (Say(_back)) Log.Info(P + "\"" + r.Title + "\" - karta zamknieta bez wyboru (" + why + ") - wraca jako okienko gry (razem " + _back + ").");
            r.Back = true;
            _queue.Insert(0, r);
        }

        /// <summary>Wyjscie z kampanii (SubModuleMain.OnGameEnd, przed Card5.GameEnd): karta zdjeta bez powrotu, kolejka pusta, pauzy zdjete.</summary>
        internal static void GameEnd()
        {
            try
            {
                if (_open != null && Card5.IsOpen && Card5.Key == Key) { _hiding = true; try { Card5.Close("wyjscie z kampanii"); } finally { _hiding = false; } }
                if (_open != null) { PauseOff(_open); _open = null; }
                foreach (var r in _queue) PauseOff(r);
                _queue.Clear();
                _vm = null; _rows.Clear(); _ok = null; _photoName = null; _firing = false; _choosing = false;
            }
            catch (Exception e) { Card5.Stumble("Ask.GameEnd", e); }
        }

        // ------------------------------------------------------------ autotest zdjec (StewardReport618, etapy 70-79)

        /// <summary>Nastepne nasze okienko otworzy sie jako karta zdjecia (przyciski bez akcji, bez pauzy; nie da sie - pominiete, NIGDY okienko gry).</summary>
        internal static void PhotoNext(string name) { _photoName = name; }
        /// <summary>Po wywolaniu funkcji okna: gdy nic nie pokazala - znacznik zdjecia zdjety.</summary>
        internal static void PhotoNextClear() { _photoName = null; }
        internal static bool PhotoPending { get { foreach (var q in _queue) if (q.Photo) return true; return false; } }
        internal static bool PhotoOpen { get { return _open != null && _open.Photo && Card5.IsOpen && Card5.Key == Key; } }

        /// <summary>Zdjecie listy: zaznacza pierwsze n wlaczonych wierszy (znaczki widac na zdjeciu).</summary>
        internal static void PhotoSelect(int n)
        {
            if (!PhotoOpen) return;
            foreach (var row in _rows)
            {
                if (n <= 0) break;
                if (!row.Enabled || row.Selected) continue;
                OnRow(row);
                n--;
            }
        }

        internal static void PhotoClose()
        {
            try { if (PhotoOpen) Card5.Close("autotest zdjec"); } catch (Exception e) { Card5.Stumble("Ask.PhotoClose", e); }
            for (int i = _queue.Count - 1; i >= 0; i--) if (_queue[i].Photo) _queue.RemoveAt(i);
        }

        /// <summary>Lista z prawdziwymi typami wojska druzyny gracza (portrety, zdrowi/ranni) - wybor kilku, przyciski bez akcji. null - w kolejce; inaczej powod.</summary>
        internal static string PhotoTroops()
        {
            var mp = TaleWorlds.CampaignSystem.Party.MobileParty.MainParty;
            if (mp == null || mp.MemberRoster == null) return "brak druzyny gracza";
            var els = new List<InquiryElement>();
            var roster = mp.MemberRoster.GetTroopRoster();
            foreach (var e in roster)
            {
                var ch = e.Character;
                if (ch == null || ch.IsHero) continue;
                ImageIdentifier img = null;
                try { img = new CharacterImageIdentifier(CharacterCode.CreateFrom(ch)); } catch { img = null; }
                int fit = Math.Max(0, e.Number - e.WoundedNumber);
                els.Add(new InquiryElement(ch.StringId, ch.Name + ": " + fit + " fit" + (e.WoundedNumber > 0 ? ", " + e.WoundedNumber + " wounded" : ""), img, fit > 0,
                                           fit > 0 ? "Tier " + ch.Tier + ", " + (ch.IsMounted ? "mounted" : "on foot") + (ch.IsRanged ? ", ranged" : "") + "."
                                                   : "No man of this type is fit to fight."));
                if (els.Count >= 12) break;
            }
            if (els.Count == 0) return "brak szeregowych w druzynie";
            PhotoNext("lista-wiele");
            ShowMultiSelectionInquiry(new MultiSelectionInquiryData("Troop types of your party", "Your own men by type, as the game counts them now. Pick one or more.",
                els, true, 1, els.Count, "Choose", "Back", null, null), false);
            PhotoNextClear();
            return PhotoPending ? null : "karta nie w kolejce (szczegoly wyzej w logu)";
        }
    }

    /// <summary>622a: wiersz listy okienka na karcie (InquiryElement): znaczek (kwadrat - kilka do wyboru, mniejszy - jeden), obrazek gry, napis, krotka
    /// podpowiedz pod napisem (gdy krotka, jednolinijkowa), cala podpowiedz przy najechaniu; wylaczony - jasniejszy atrament. Wysokosc z dlugosci napisu.</summary>
    internal sealed class Card5ItemVM : ViewModel
    {
        internal readonly InquiryElement Element;
        private readonly Action<Card5ItemVM> _click;
        private readonly bool _multi;
        private readonly ImageIdentifierVM _img;
        private readonly string _text, _detail, _hint;
        private readonly float _titleH, _detailH, _rowH;
        private bool _sel, _hover;

        // 623o: waska karta (tresc 394): napis od x 42 (z obrazkiem 138) do 12 przed prawym brzegiem - pole 340 / 244, napis pismem 22, podpowiedz 17
        private const float TextWide = 340f, TextImg = 244f, LineTitle = 28f, LineDetail = 22f;

        internal Card5ItemVM(InquiryElement el, bool multi, Action<Card5ItemVM> click, ImageIdentifier image = null)
        {
            Element = el; _multi = multi; _click = click;
            _text = el.Title ?? "";
            _hint = el.Hint;
            string h = el.Hint ?? "";
            _detail = h.Length > 0 && h.Length <= 120 && h.IndexOf('\n') < 0 ? h : "";
            var src = el.ImageIdentifier ?? image;   // 622b: obrazek tylko na karcie decyzji (herb krolestwa wladcy) - dane okienka bez zmian
            if (src != null) { try { _img = new GenericImageIdentifierVM(src); } catch { _img = null; } }
            float w = _img != null ? TextImg : TextWide;
            _titleH = Card5.Lines(_text, w, 22f) * LineTitle + 4f;
            _detailH = _detail.Length > 0 ? Card5.Lines(_detail, w, 17f) * LineDetail + 2f : 0f;
            float content = _titleH + (_detailH > 0 ? _detailH + 2f : 0f);
            _rowH = Math.Max(_img != null ? 71f : 42f, content + 10f);
        }

        internal bool Enabled { get { return Element.IsEnabled; } }
        internal bool Selected { get { return _sel; } }

        internal void SetSelected(bool v)
        {
            if (_sel == v) return;
            _sel = v;
            OnPropertyChanged("IsSelected"); OnPropertyChanged("NotSelected");
        }

        private float Content { get { return _titleH + (_detailH > 0 ? _detailH + 2f : 0f); } }

        [DataSourceProperty] public string Text { get { return _text; } }
        [DataSourceProperty] public string Detail { get { return _detail; } }
        [DataSourceProperty] public bool HasDetail { get { return _detail.Length > 0; } }
        [DataSourceProperty] public bool IsEnabled { get { return Element.IsEnabled; } }
        [DataSourceProperty] public bool IsDisabled { get { return !Element.IsEnabled; } }
        [DataSourceProperty] public bool IsSelected { get { return _sel; } }
        [DataSourceProperty] public bool NotSelected { get { return !_sel; } }
        [DataSourceProperty] public bool IsHover { get { return _hover && Element.IsEnabled; } }
        [DataSourceProperty] public bool HasImage { get { return _img != null; } }
        [DataSourceProperty] public ImageIdentifierVM Image { get { return _img; } }
        [DataSourceProperty] public float RowHeight { get { return _rowH; } }
        [DataSourceProperty] public float TitleHeight { get { return _titleH; } }
        [DataSourceProperty] public float DetailHeight { get { return _detailH; } }
        [DataSourceProperty] public float TitleTop { get { return Math.Max(4f, (_rowH - Content) / 2f); } }
        [DataSourceProperty] public float DetailTop { get { return TitleTop + _titleH + 2f; } }
        [DataSourceProperty] public float TextLeft { get { return _img != null ? 138f : 42f; } }
        /// <summary>Znaczek: kwadrat 20 (kilka do wyboru) albo 14 (jeden).</summary>
        [DataSourceProperty] public float MarkSize { get { return _multi ? 20f : 14f; } }
        [DataSourceProperty] public float MarkLeft { get { return _multi ? 11f : 14f; } }

        public void ExecuteClick() { if (_click != null) _click(this); }

        public void ExecuteHoverBegin()
        {
            _hover = true; OnPropertyChanged("IsHover");
            if (!string.IsNullOrEmpty(_hint)) { try { ParchTip623.Show(_hint); } catch { } }
        }

        public void ExecuteHoverEnd()
        {
            _hover = false; OnPropertyChanged("IsHover");
            try { MBInformationManager.HideInformations(); } catch { }
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            try { if (_img != null) _img.OnFinalize(); } catch { }
        }
    }
}
