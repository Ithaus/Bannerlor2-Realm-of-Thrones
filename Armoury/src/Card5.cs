using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 619a - WSPOLNA KARTA STYLU 5 ("karta herbowa" z prototypu 618; katalog docs/WIDOKI-STYL5-KATALOG.md, "Shared components"): jedno miejsce, ktore otwiera
    /// i zamyka wszystkie karty na pergaminie. Prefab bazowy GUI/Prefabs/ArmCard5.xml (pergamin, herb gracza pod drazkiem, naglowek, pasek zakladek,
    /// przewijana tresc z sekcjami i wierszami rozwijanymi - znak [+]/[-] w ramce, wiersz podsumowania, 1-4 przyciski z podpowiedzia, wylaczone z powodem);
    /// karta konkretnego okna moze miec wlasny prefab, ktory wstawia &lt;ArmCard5 /&gt; (np. ArmSpoilsCard5.xml).
    /// VM ogolny (Card5VM): tytul, podtytul, wstep, zakladki, sekcje z wierszami (wartosc + wiersze dzieci), stopka, przyciski z akcja (Action).
    /// OKNO (wzor StewardReport618/SpoilsWindow): GauntletLayer 4500, LoadMovie, ograniczenia wejscia, fokus. Pergamin = Images/Card5/card5_heraldic(_wolf).png
    /// przez StoryPictures.Acquire (sprite zarejestrowany od nowa przy kazdym otwarciu; zwolnienie po zamknieciu - StoryPictures.Drop, a AppTick obrazkow
    /// czeka, dopoki karta otwarta). Herb: BannerImageIdentifierVM(Clan.PlayerClan.Banner, nineGrid: true) - jak ekran rodu gry (ClanManagementVM);
    /// bez nineGrid pedzel Clan.TornBanner wycinal z obrazka sam drazek/tlo (ciemnoczerwony proporzec zamiast herbu - uwaga do 618).
    /// ZAMKNIECIE: przycisk, Esc (= akcja Cancel karty albo zamkniecie), Enter (= przycisk domyslny, gdy wlaczony), zmiana ekranu (TopScreen to nie ekran
    /// karty), zmiana menu gry (id menu inne niz przy otwarciu), start misji, koniec kampanii. Klawisz dziala w NASTEPNEJ klatce (jak okno lupu - Esc nie
    /// przechodzi do mapy). Zadnego SwitchToMenu/ExitToLast - karta tylko zdejmuje swoja warstwe; akcje przyciskow wola kod okna PO zamknieciu karty.
    /// Liczby karta dostaje gotowe (przy otwarciu i po przycisku) - nic nie liczy co klatke.
    /// 623o (Jeff: "dajemy ta wielkosc - na srodku taka sama jak po lewej"): kazda karta na srodku ma rozmiar karty menu po lewej - waski pergamin
    /// card5_heraldic_tall(_wolf).png 500 x 891 (przy pasku spotkania 825, nizej) w tym samym pionie (MenuCard622.CardBox623), wysrodkowana w poziomie.
    /// Uklad liczy Card5VM.SetBox/Relayout: zakladki w rzedach po 3, przyciski w rzedach po 2 na dole, wiersze decyzji przypiete nad przyciskami
    /// (gdy sie mieszcza), stopka nad nimi; reszta przewija sie w tresci. Wiersze zawijaja tekst - wysokosc z dlugosci napisu (Card5.Lines).
    /// </summary>
    internal static class Card5
    {
        internal const string P = "Karta 5 (619): ";
        internal const string BaseMovie = "ArmCard5";
        internal const string Dir = "Card5";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static GauntletLayer _layer;
        private static object _movie;
        private static ScreenBase _screen;
        private static Card5VM _vm;
        private static string _sprite, _key, _menuAtOpen, _pendingKey;
        private static bool _missionAtOpen, _closing;
        private static Action<string> _closed;
        private static int _stumbles, _opens;

        internal static bool IsOpen { get { return _layer != null; } }
        internal static Card5VM Current { get { return _vm; } }
        internal static string Key { get { return _key; } }
        internal static int Stumbles { get { return _stumbles; } }

        internal static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 8) Log.Error("Card5." + where + " (potkniecie " + _stumbles + ")", e);
        }

        internal static string N(long v) { return v.ToString("N0", Inv); }

        // recenzja 299r4 pkt 2: cale slowa (\b) - "skill", "afraid", "change", "Stormlands" juz nie czerwone; nazwy wlasne zdjete przed testem
        private static readonly System.Text.RegularExpressions.Regex DangerRx = new System.Text.RegularExpressions.Regex(
            @"\b(attack|assault|raid|burn|execute|kill|destroy|abandon|disband|storm|pillage|plunder|sack|betray|torch|slaughter|hang|behead|declare\s+war|loot)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        private static readonly System.Text.RegularExpressions.Regex ProperRx = new System.Text.RegularExpressions.Regex(
            @"\bStorm['’]s\s+End\b|\bStorm\s+(King|Lord|Dancer|God)s?\b|\bKingslayer\b|\bSack\s+of\s+King['’]s\s+Landing\b|<[^>]*>",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        private static readonly Dictionary<string, bool> _danger = new Dictionary<string, bool>(StringComparer.Ordinal);
        /// <summary>299r4 (R3-73): opcja niszczaca (czerwien tylko dla nich): atak, rabunek, egzekucja, porzucenie... Wyjscie i powrot - nie.
        /// Cale slowa; nazwy wlasne (Storm's End, Storm King...) i znaczniki napisu zdjete przed testem; wynik zapamietany (getter wolany przy kazdej zmianie wiersza).</summary>
        internal static bool Destructive(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            bool r;
            if (_danger.TryGetValue(text, out r)) return r;
            try { r = DangerRx.IsMatch(ProperRx.Replace(text, " ")); } catch { r = false; }
            if (_danger.Count > 512) _danger.Clear();
            _danger[text] = r;
            return r;
        }

        /// <summary>623o: waski wysoki pergamin (ten sam co karta menu po lewej, 500 x 891 / 825) - wszystkie karty stylu 5 na srodku ekranu.</summary>
        internal const string StemTall = "card5_heraldic_tall";

        /// <summary>623o: szacunek liczby linii tekstu zawinietego w polu o szerokosci width pismem font (Galahad: ok. pol wysokosci pisma na znak,
        /// z zapasem 8% na lamanie slow) - wysokosci wierszy waskiej karty liczone z dlugosci napisu (stala wysokosc pola = nic nie wychodzi poza wiersz).</summary>
        internal static int Lines(string s, float width, float font)
        {
            if (string.IsNullOrEmpty(s)) return 1;
            float per = Math.Max(6f, width / (font * 0.5f) * 0.92f);
            int n = 0;
            foreach (var part in s.Split('\n')) n += Math.Max(1, (int)Math.Ceiling(part.Length / per));
            return Math.Max(1, n);
        }

        /// <summary>299r5 (R4-70/R4-71): liczba linii pisma Galahad w stylu B - srednia szerokosc znaku ok. 0,47 pisma, 8% na lamanie slow
        /// (Lines liczy z zapasem 0,54 - wiersze B wychodzily wyzsze niz tekst, a napis siadal ponizej rombu).</summary>
        internal static int LinesB(string s, float width, float font)
        {
            if (string.IsNullOrEmpty(s)) return 1;
            float per = Math.Max(6f, width * 0.92f / (font * 0.47f));
            int n = 0;
            foreach (var part in s.Split('\n')) n += Math.Max(1, (int)Math.Ceiling(part.Length / per));
            return Math.Max(1, n);
        }

        private static readonly System.Text.RegularExpressions.Regex BareNum = new System.Text.RegularExpressions.Regex(@"(?<![\d.,\w])(\d{4,})(?![\d.,\w])");

        /// <summary>299r5 (R4-74: '1332345 denars' w ksiegach): liczby calkowite od 4 cyfr bez separatora w wartosci wiersza - z separatorem tysiecy (N0).
        /// Liczby z kropka/przecinkiem, czesci slow i daty z innym zapisem zostaja.</summary>
        internal static string Sep(string v)
        {
            if (string.IsNullOrEmpty(v) || v.Length < 4) return v ?? "";
            try
            {
                return BareNum.Replace(v, delegate (System.Text.RegularExpressions.Match m)
                {
                    long n;
                    return long.TryParse(m.Value, System.Globalization.NumberStyles.None, Inv, out n) ? n.ToString("N0", Inv) : m.Value;
                });
            }
            catch { return v; }
        }

        private static readonly HashSet<string> _clipLogged = new HashSet<string>();

        /// <summary>Recenzja r5 pkt 3: przycisk B z napisem przycietym - jedna linia logu na napis w sesji ("przycisk B przyciety"), sprawdz.py --log liczy je
        /// z logu gry (napisy z gry i kroniki, nie tylko stale z kodu).</summary>
        internal static void LogClipped(string full, string shown)
        {
            try
            {
                lock (_clipLogged) { if (full == null || _clipLogged.Count > 200 || !_clipLogged.Add(full)) return; }
                Log.Info(P + "przycisk B przyciety (" + full.Length + " znakow): '" + full + "' -> '" + shown + "'.");
            }
            catch { }
        }

        /// <summary>299r5 (R4-71): napis w JEDNEJ linii pola width pismem font - dluzszy przyciety z wielokropkiem (pelny w dymku).</summary>
        internal static string Clip1(string s, float width, float font)
        {
            if (string.IsNullOrEmpty(s)) return s ?? "";
            int cap = Math.Max(6, (int)Math.Floor(width * 0.95f / (font * 0.47f)));
            if (s.Length <= cap) return s;
            return s.Substring(0, cap - 3).TrimEnd(' ', ',', ';', ':', '-') + "...";
        }

        // ------------------------------------------------------------ sprawdzenia

        private static bool IsCustomType(string name)
        {
            try
            {
                var p = typeof(UIResourceManager).GetProperty("WidgetFactory", BindingFlags.Public | BindingFlags.Static);
                var wf = p != null ? p.GetValue(null, null) : null;
                var m = wf != null ? wf.GetType().GetMethod("IsCustomType", new[] { typeof(string) }) : null;
                return m != null && (bool)m.Invoke(wf, new object[] { name });
            }
            catch { return false; }
        }

        /// <summary>null - karta moze sie otworzyc (prefab bazowy, prefab okna i plik pergaminu sa); inaczej powod (do zapasu = stare okno).</summary>
        internal static string Unavailable(string movie)
        {
            try
            {
                if (UIResourceManager.SpriteData == null) return "brak SpriteData";
                if (!IsCustomType(BaseMovie)) return "brak prefabu " + BaseMovie;
                if (!IsCustomType("ArmCard5Button623") || !IsCustomType("ArmCard5Choice623")) return "brak prefabu ArmCard5Button623/ArmCard5Choice623";   // Recenzja 623o: wstawki ArmCard5.xml
                if (!string.IsNullOrEmpty(movie) && movie != BaseMovie && !IsCustomType(movie)) return "brak prefabu " + movie;
                if (StoryPictures.FindFile(Dir, StemTall) == null && StoryPictures.FindFile(Dir, StemTall + "_wolf") == null) return "brak pergaminu Images/Card5/" + StemTall;
                return null;
            }
            catch (Exception e) { Stumble("Unavailable", e); return "blad sprawdzenia"; }
        }

        /// <summary>Herb rodu gracza jako VM (nineGrid jak ekran rodu gry); null - brak herbu albo wyjatek (wtedy pergamin z lbem wilka).</summary>
        internal static BannerImageIdentifierVM MakeBanner()
        {
            try
            {
                // 299r4 (R3-69/78): w B herb z godlem (rod, potem krolestwo; bez - znak korony); poza B herb rodu jak dotad (recenzja pkt 3)
                var b = CardDress299.On ? CardDress299.PlayerBanner() : (Clan.PlayerClan != null ? Clan.PlayerClan.Banner : null);
                if (b == null || string.IsNullOrEmpty(b.BannerCode)) return null;
                return new BannerImageIdentifierVM(b, true);
            }
            catch (Exception e) { Stumble("MakeBanner", e); return null; }
        }

        private static string MenuId()
        {
            try
            {
                var c = Campaign.Current;
                var mc = c != null ? c.CurrentMenuContext : null;
                var gm = mc != null ? mc.GameMenu : null;
                return gm != null ? gm.StringId : null;
            }
            catch { return null; }
        }

        // ------------------------------------------------------------ otwarcie i zamkniecie

        /// <summary>Otwiera karte (jedna naraz - poprzednia zamknieta). movie - prefab okna (null = ArmCard5). key - nazwa karty do logu. closed - wolane
        /// raz po zamknieciu (z powodem). Zwraca null, gdy otwarte; inaczej powod (karta nie weszla - okno wola swoj zapas).</summary>
        internal static string Open(Card5VM vm, string movie, string key, Action<string> closed)
        {
            if (vm == null) return "brak VM";
            if (string.IsNullOrEmpty(movie)) movie = BaseMovie;
            try
            {
                if (_layer != null) Close("nastepna karta");
                var top = ScreenManager.TopScreen;
                if (top == null) return "brak ekranu";
                string why = Unavailable(movie);
                if (why != null) return why;
                // 299r4 (R3-69): znak instytucji (Bank, Qohor) albo herb osady karty (rada miasta, pozyczka), kryjowki (bandyci) albo z kontekstu
                // (wlasciciel osady / przywodca partii / porywacze / gracz); herb bez godla i bez krolestwa - znak korony
                // recenzja pkt 3: znaki i herby z klucza tylko w B (znak widac tylko w kartuszu B) - poza B herb z kontekstu jak w 299r3
                bool dressB = CardDress299.On;
                string emblem = dressB ? (vm.CrestKind ?? CardDress299.EmblemFor(key) ?? CardDress299.EmblemFor("#title:" + vm.TitleText)) : null;
                BannerImageIdentifierVM bvm = null;
                if (!dressB) bvm = CardDress299.ContextBannerVM();
                else if (emblem == null)
                {
                    var pb = vm.CrestPlace != null ? CardDress299.PlaceBanner(vm.CrestPlace) : CardDress299.BannerFor(key);
                    bvm = pb != null ? CardDress299.BannerVM(pb) : CardDress299.ContextBannerVM();
                    if (bvm == null) emblem = "crown";
                }
                vm.SetEmblem(emblem);
                string stem = bvm != null ? StemTall : StemTall + "_wolf";
                if (StoryPictures.FindFile(Dir, stem) == null) { try { if (bvm != null) bvm.OnFinalize(); } catch { } bvm = null; stem = StemTall + "_wolf"; }
                string how;
                string sprite = StoryPictures.Acquire(StylB299.Sub(Dir, stem), stem, out how);   // 299: styl B - Card5/6_leather_iron
                if (sprite == null)
                {
                    try { if (bvm != null) bvm.OnFinalize(); } catch { }
                    return "pergamin " + stem + " - " + how;
                }
                vm.Attach(sprite, bvm);
                float boxH, boxY;
                bool left = WantLeft623(key);
                MenuCard622.ViewBox623(left, out boxH, out boxY);   // 623o: rozmiar i pion karty menu po lewej (891 / 825 przy pasku spotkania); 623x: widok z paska po lewej
                vm.SetBox(boxH, boxY);
                var layer = new GauntletLayer("ArmCard5", 4500);
                _vm = vm; _layer = layer; _screen = top; _sprite = sprite; _key = key ?? "-"; _closed = closed; _pendingKey = null;
                _menuAtOpen = MenuId(); _missionAtOpen = Mission.Current != null;
                _movie = layer.LoadMovie(movie, vm);
                if (_movie == null) { _vm = null; Close("brak prefabu " + movie, false); return "LoadMovie " + movie + " = null"; }
                _left = left;
                Place623(layer, left);
                _dressN = 0; _c5Box = null; _c5Content = null;
                try { vm.SetB299(CardDress299.Dress(layer.UIContext != null ? layer.UIContext.Root : null)); } catch (Exception e) { Stumble("Dress299", e); }   // 299r3: rama B, pergamin 4K
                layer.InputRestrictions.SetInputRestrictions();
                layer.IsFocusLayer = true;
                top.AddLayer(layer);
                ScreenManager.TrySetFocus(layer);
                _opens++;
                try { CampMenuCard619.FactsSoon299(); } catch { }   // 299r5 (R4-69): lewa karta menu od nowa przy otwarciu srodkowej
                Log.Info(P + "karta " + _key + " otwarta (" + movie + ", " + (bvm != null ? "herb z kontekstu" : "wilk - brak herbu") + ", pergamin " + how + (vm.IsB ? " + rama B 299r3" : "") + ", uklad " + PlaceNote623
                         + (_menuAtOpen != null ? ", menu " + _menuAtOpen : "") + ") | sekcji " + vm.Sections.Count + ", przyciskow " + vm.Buttons.Count + " | otwarc w sesji " + _opens + ".");
                return null;
            }
            catch (Exception e) { Stumble("Open", e); if (ReferenceEquals(_vm, vm)) _vm = null; Close("blad otwarcia", false); return "wyjatek " + e.GetType().Name; }
        }

        internal static void Close(string why) { Close(why, true); }

        private static void Close(string why, bool notify)
        {
            if (_closing) return;
            _closing = true;
            var l = _layer; var scr = _screen; var cb = _closed; var vm = _vm; string key = _key;
            _layer = null; _screen = null; _closed = null; _pendingKey = null; _reveal = null; _revealWant = false; _left = false;
            _c5Box = null; _c5Content = null; _dressN = 0;
            try
            {
                try { MBInformationManager.HideInformations(); } catch { }
                if (l != null)
                {
                    try { l.InputRestrictions.ResetInputRestrictions(); } catch { }
                    try { l.IsFocusLayer = false; ScreenManager.TryLoseFocus(l); } catch { }
                    try { if (_movie is GauntletMovieIdentifier m) l.ReleaseMovie(m); } catch (Exception e) { Stumble("Close.ReleaseMovie", e); }
                    if (scr != null && scr.HasLayer(l)) scr.RemoveLayer(l);
                    else if (ScreenManager.TopScreen != null && ScreenManager.TopScreen.HasLayer(l)) ScreenManager.TopScreen.RemoveLayer(l);
                }
            }
            catch (Exception e) { Stumble("Close", e); }
            _movie = null;
            _vm = null;
            try { if (vm != null) vm.OnFinalize(); } catch (Exception e) { Stumble("Close.OnFinalize", e); }
            if (_sprite != null) { try { StoryPictures.Drop(_sprite); } catch { } _sprite = null; }
            _closing = false;
            if (vm != null) Log.Info(P + "karta " + key + " zamknieta (" + why + ").");
            try { CampMenuCard619.FactsSoon299(); } catch { }   // 299r5 (R4-69): lewa karta menu od nowa po zamknieciu srodkowej
            if (notify && cb != null && vm != null)
            {
                try { cb(why); } catch (Exception e) { Stumble("Close.callback", e); }
            }
        }

        internal static void GameEnd() { Close("wyjscie z kampanii"); CardDress299.GameEnd(); }

        // ------------------------------------------------------------ 299r3: rama B (CardDress299) i wysokosc z tresci (R2-64)

        private static int _dressN;
        private static TaleWorlds.GauntletUI.BaseTypes.Widget _c5Box, _c5Content;

        /// <summary>299r3: co 3 klatki znaczniki A299* nowych wierszy (listy) i co klatke pomiar tresci: karta tak wysoka jak tresc (min. 420 j., max pudlo
        /// ViewBox623), a gdy tresc dluzsza - pole tresci konczy sie na krawedzi pelnego wiersza (R2-64: bez ucietych liter).</summary>
        private static void Dress299Tick()
        {
            var vm = _vm; var l = _layer;
            var root = l != null && l.UIContext != null ? l.UIContext.Root : null;
            if (vm == null || root == null) return;
            if ((++_dressN % 3) == 1)
            {
                bool b = CardDress299.Dress(root);
                if (b != vm.IsB) vm.SetB299(b);
                else vm.SyncChoices299();   // recenzja pkt 4: karta wypelniona od nowa juz w B
            }
            if (!vm.IsB) return;
            if (_c5Box == null) _c5Box = root.FindChild("ArmCard5Box", true);
            if (_c5Box != null && _c5Content == null) _c5Content = _c5Box.FindChild("Content", true);
            float cu, vu;
            if (CardDress299.Measure(_c5Content, vm.BodyHMax, out cu, out vu)) vm.Fit299(vu, cu > vu + 1f);
        }

        // ------------------------------------------------------------ 623s3: gora karty pod nakladka menu, rozwiniety wiersz widoczny

        private static int _boxAt = Environment.TickCount - 100000;

        /// <summary>623s3: co 0,5 s - nakladka menu (pasek osady, notable, pasek wojska) zmienila wysokosc: karta od nowa pod jej dolem (MenuCard622.CentreBox623).</summary>
        private static void BoxTick623()
        {
            if (unchecked(Environment.TickCount - _boxAt) < 500) return;
            _boxAt = Environment.TickCount;
            var vm = _vm;
            if (vm == null) return;
            bool left = WantLeft623(_key);   // 623x: przelaczenie klucza MenuCardPlacement623 dziala od razu (jak karta menu)
            if (left != _left) { _left = left; Place623(_layer, left); Log.Info(P + "karta " + _key + " - uklad " + PlaceNote623 + " (klucz MenuCardPlacement623)."); }
            float h, y;
            MenuCard622.ViewBox623(left, out h, out y);
            if (Math.Abs(h - vm.BoxH) >= 1f || Math.Abs(y - vm.BoxY) >= 1f) vm.SetBox(h, y);   // 299r3: pudlo (karta B moze byc nizsza - Fit299)
        }

        // ------------------------------------------------------------ 623x: widoki z przyciskow paska mapy po lewej

        /// <summary>623x: karty widokow z przyciskow paska mapy (Army, Fleet, Ledger, Camp) - po lewej jak karta menu miasta. Karty decyzji, wydarzen,
        /// okienka, sklepy, lup, raporty - na srodku jak dotad.</summary>
        private static readonly HashSet<string> LeftViews623 = new HashSet<string>(StringComparer.Ordinal)
        {
            ArmyReview.CardKey619, FleetLedger622.CardKey, ClanLedger622.CardKey, "oboz-panel",
        };

        private static bool _left;

        /// <summary>623x: otwarta karta stoi po lewej (widok z paska mapy przy kluczu MenuCardPlacement623 = lewo).</summary>
        internal static bool IsLeft623 { get { return _layer != null && _left; } }

        internal static bool IsLeftView623(string key) { return key != null && LeftViews623.Contains(key); }

        internal static string PlaceNote623 { get { return _left ? "lewo" : "srodek"; } }

        private static bool WantLeft623(string key) { return IsLeftView623(key) && MenuCard622.PlacementLeft; }

        /// <summary>623x: pergamin karty (Id ArmCard5Box w ArmCard5.xml) po lewej albo na srodku (MenuCard622.PlaceH623 - jak karta menu); po lewej bez
        /// przyciemnienia ekranu (ArmCard5Dim) - mapa widoczna jak obok menu miasta.</summary>
        private static void Place623(GauntletLayer layer, bool left)
        {
            try
            {
                var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
                if (root == null) return;
                MenuCard622.PlaceH623(root.FindChild("ArmCard5Box", true), left);
                var dim = root.FindChild("ArmCard5Dim", true);
                if (dim != null && dim.IsVisible == left) dim.IsVisible = !left;
            }
            catch (Exception e) { Stumble("Place623", e); }
        }

        private static TaleWorlds.GauntletUI.BaseTypes.Widget _reveal;
        private static bool _revealWant;
        private static int _revealFrames;

        /// <summary>623s3 (zdjecie at-623r karta5-lup-rozwinieta: rozwiniety wiersz pod dolem przewijanej tresci): po kliku [+] wiersz albo sekcja
        /// (ListPanel z naglowkiem i dziecmi - rodzic klikanego przycisku) przewija sie w pole widzenia - 2. i 4. klatka po kliku (dzieci juz ulozone).
        /// Recenzja 623s3: tu tylko znacznik - klik idzie z EventManager.MouseUp PRZED ustawieniem LatestMouseUpWidget, wiec widget czyta takt
        /// (klatka 1, po MouseUp); wczesniej przewijalo do wiersza z POPRZEDNIEGO kliku (pierwszy klik - nic).</summary>
        internal static void RevealSoon623()
        {
            _reveal = null;
            _revealWant = true;
            _revealFrames = 0;
        }

        /// <summary>Recenzja 623s3: ostatnio puszczony widget, o ile nalezy do warstwy karty (rodzic klikanego przycisku).</summary>
        private static TaleWorlds.GauntletUI.BaseTypes.Widget RevealTarget623()
        {
            var l = _layer;
            var ctx = l != null ? l.UIContext : null;
            var em = ctx != null ? ctx.EventManager : null;
            var w = em != null ? em.LatestMouseUpWidget : null;
            if (w == null || ctx.Root == null) return null;
            var p = w;
            for (int i = 0; i < 200 && p != null && !ReferenceEquals(p, ctx.Root); i++) p = p.ParentWidget;
            return ReferenceEquals(p, ctx.Root) ? w.ParentWidget : null;   // poza drzewem karty (usuniety, inna warstwa) - bez przewijania
        }

        private static void RevealTick623()
        {
            _revealFrames++;
            if (_revealWant)
            {
                _revealWant = false;
                try { _reveal = RevealTarget623(); } catch (Exception e) { _reveal = null; Stumble("RevealTarget623", e); }
                if (_reveal == null) return;
            }
            if (_revealFrames != 2 && _revealFrames != 4) { if (_revealFrames > 4) _reveal = null; return; }
            try
            {
                var t = _reveal;
                TaleWorlds.GauntletUI.BaseTypes.ScrollablePanel sp = null;
                for (var p = t != null ? t.ParentWidget : null; p != null && sp == null; p = p.ParentWidget) sp = p as TaleWorlds.GauntletUI.BaseTypes.ScrollablePanel;
                if (sp == null || sp.ClipRect == null) { _reveal = null; return; }
                float th = t.Bottom - t.Top, ch = sp.ClipRect.Bottom - sp.ClipRect.Top;
                // wiersz z dziecmi wyzszy niz pole tresci - naglowek u gory pola; nizszy - caly, dolem przy dole pola (gra przewija tylko, gdy cos wystaje)
                // 623v: ScrollToChild gry, gdy wiersz wystaje dolem, dodaje BottomOffset takze przy celu 0 (gora wiersza do gory pola) - +6 chowalo 6 px
                // naglowka wysokiego wiersza nad gora pola; -6 = 6 px odstepu nad naglowkiem (jak TopOffset, gdy wiersz wystaje gora)
                bool tall = th + 12f > ch;
                var par = new TaleWorlds.GauntletUI.BaseTypes.ScrollablePanel.AutoScrollParameters(6f, tall ? -6f : 6f, 0f, 0f, -1f, tall ? 0f : -1f, 0.2f);
                sp.ScrollToChild(t, par);
            }
            catch (Exception e) { _reveal = null; Stumble("RevealTick623", e); }
        }

        /// <summary>Przycisk karty: zamkniecie (gdy przycisk tak mowi) i akcja okna PO zdjeciu warstwy.</summary>
        internal static void Press(Card5ButtonVM b, string how)
        {
            if (b == null || !IsOpen) return;
            if (!b.Enabled)
            {
                try { if (!string.IsNullOrEmpty(b.Reason)) InformationManager.DisplayMessage(new InformationMessage(b.Reason)); } catch { }
                return;
            }
            var act = b.Act;
            if (b.Closes) Close(how + " " + b.Text);
            if (act != null)
            {
                try { act(); } catch (Exception e) { Stumble("Press." + b.Text, e); }
            }
        }

        // ------------------------------------------------------------ takt (SubModuleMain.OnApplicationTick - co klatke)

        internal static void AppTick()
        {
            if (_layer == null) return;
            try { FrameTick(); }
            catch (Exception e) { Stumble("FrameTick", e); Close("blad ticku"); }
        }

        private static void FrameTick()
        {
            var l = _layer;
            if (_screen == null || !ReferenceEquals(ScreenManager.TopScreen, _screen) || !_screen.HasLayer(l)) { Close("zmiana ekranu"); return; }
            var cvm = _vm;
            bool keep = cvm != null && cvm.KeepOnMenuChange;
            if (!keep && !_missionAtOpen && Mission.Current != null) { Close("start misji"); return; }
            string menu = keep ? _menuAtOpen : MenuId();
            if (!string.Equals(menu, _menuAtOpen, StringComparison.Ordinal)) { Close("zmiana menu (" + (_menuAtOpen ?? "-") + " -> " + (menu ?? "-") + ")"); return; }
            BoxTick623();
            Dress299Tick();
            if (_reveal != null || _revealWant) RevealTick623();
            if (_pendingKey != null)
            {
                string k = _pendingKey; _pendingKey = null;
                var vm = _vm;
                if (vm == null) return;
                if (k == "Esc")
                {
                    var c = vm.CancelButton;
                    if (c != null && c.Enabled) Press(c, "Esc");
                    else if (!vm.EscKeepsOpen) Close("Esc");   // 619c: karta decyzji bez wyboru pod Esc (stare okienko: Esc nic nie robi)
                }
                else
                {
                    var d = vm.DefaultButton;
                    if (d != null && d.Enabled) Press(d, "Enter");
                }
                return;
            }
            var inp = l.Input;
            if (inp == null) return;
            if (inp.IsKeyReleased(InputKey.Escape)) { _pendingKey = "Esc"; return; }
            if (inp.IsKeyReleased(InputKey.Enter) || inp.IsKeyReleased(InputKey.NumpadEnter)) _pendingKey = "Enter";
        }
    }

    // ------------------------------------------------------------ VM karty (wiazanie Gauntlet przez odbicie - wlasciwosci publiczne)

    /// <summary>619a: wiersz karty - etykieta, wartosc (zwykla / zysk zielonkawo / strata czerwonawo), wiersze dzieci (rozwijane znakiem w ramce).</summary>
    internal sealed class Card5RowVM : ViewModel
    {
        internal const int Plain = 0, Gain = 1, Loss = 2;
        private readonly MBBindingList<Card5RowVM> _children = new MBBindingList<Card5RowVM>();
        private readonly string _label;
        private string _value, _hint;
        private readonly int _tone;
        private bool _open;

        /// <summary>Recenzja 622: wartosc dluzsza niz max znakow - ucieta z "...", pelna na poczatku podpowiedzi (siatka liczb karty menu: wiersz ma stala wysokosc).</summary>
        /// <summary>299r5 (R4-69: wartosci zawijane - 'Karda, House / Baratheon...', 'Tytos Blackwood - / neutral (+2)'): w B wartosc wiersza w JEDNEJ linii -
        /// przycieta z wielokropkiem do kolumny wartosci (ValW z etykieta) wiersza szerokosci w pismem font; pelny napis w dymku.</summary>
        internal void ClipToWidth(float w, float font)
        {
            if (!CardDress299.On || _head || _note || string.IsNullOrEmpty(_value)) return;
            float vw = ValW(_label, _value, w, font) - 8f;
            int max = (int)Math.Floor(vw * 0.92f / (font * 0.5f));
            ClipValue(Math.Max(6, max));
        }

        internal void ClipValue(int max)
        {
            if (_head || _note || max < 4 || _value == null || _value.Length <= max) return;
            string full = _value;
            _value = full.Substring(0, max - 3).TrimEnd() + "...";
            _hint = string.IsNullOrEmpty(_hint) ? full : full + "\n\n" + _hint;
        }

        internal Card5RowVM(string label, string value, int tone = Plain, string hint = null)
        {
            _label = label ?? ""; _value = CardDress299.On ? Card5.Sep(value ?? "") : (value ?? "");   // recenzja r5 pkt 1: separator tylko w B (wylacznik cofa)
            _tone = tone; _hint = hint;
        }

        /// <summary>619d: wiersz notatki - akapit tekstu na cala szerokosc (zawijany), bez wartosci i bez dzieci. Pokazuje go tylko prefab, ktory zna IsNote
        /// (ArmArmyCard5.xml); w prefabie bazowym wyglada jak zwykly wiersz (etykieta ucieta).</summary>
        internal static Card5RowVM Note(string text) { var r = new Card5RowVM(text, ""); r._note = true; return r; }
        private bool _note;
        [DataSourceProperty] public bool IsNote { get { return _note; } }
        [DataSourceProperty] public bool IsLine { get { return !_note; } }

        /// <summary>622b: naglowek grupy faktow karty decyzji (Card5VM.Facts) - napis wiekszym pismem z kreska, bez wartosci.</summary>
        internal static Card5RowVM Head(string text) { var r = new Card5RowVM(text, ""); r._head = true; return r; }
        private bool _head;
        [DataSourceProperty] public bool IsHead { get { return _head; } }
        [DataSourceProperty] public bool NotHead { get { return !_head; } }
        /// <summary>622b: wysokosc wiersza faktow (naglowek 36, wiersz 29). 623o: waska karta (tresc 394) - etykieta 214 / wartosc 154 pismem 19,
        /// wiersz rosnie o linie zawinietego tekstu.</summary>
        [DataSourceProperty] public float FactHeight
        {
            get
            {
                bool b = CardDress299.On;   // 299r5 (R4-69): w B wiersz danych 44 j. (tekst 16 j. nad linia - TextPadB), naglowek 48 j. (12 j. nad kreska)
                if (_head) return (b ? 48f : 36f) + (Card5.Lines(_label, 392f, 23f) - 1) * 28f;   // 299r1 recenzja: wyzsze wiersze przy stalej wysokosci karty = wiecej uciec w polowie liter (E27) - odstepy dopiero po pelnych wierszach/zanikaniu
                float vw = FactValW;
                int n = Math.Max(Card5.Lines(_label, 380f - vw - 6f - 14f, 19f), Card5.Lines(_value, vw - 6f, 19f));
                if (b) n = Card5.Lines(_label, 380f - vw - 6f - 14f, 19f);   // wartosc w 1 linii (ClipToWidth)
                return (b ? 44f : 29f) + (n - 1) * 23f;
            }
        }

        /// <summary>299r5 (R4-69, Jeff: tekst min. 16 j. nad linia): wiersz danych 44 j. - napis wysrodkowany w gornych 36 j. (dol napisu ok. 16 j. nad kreska).</summary>
        [DataSourceProperty] public float TextPadB { get { return CardDress299.On ? 8f : 0f; } }

        /// <summary>299r5 (R4-69): wiersz liczb karty menu (ArmCampCard5) - 44 j. w B (tekst 16 j. nad linia), 31 j. jak dotad.</summary>
        internal static float CampRowHeight { get { return CardDress299.On ? 44f : 31f; } }
        [DataSourceProperty] public float CampRowH { get { return CampRowHeight; } }

        /// <summary>299r3 (R2-64: "2 days within the / walls" zawijane mimo miejsca): szerokosc kolumny wartosci z dlugosci napisu - od 40% do 62% wiersza
        /// (etykieta dostaje reszte); wartosc w jednej linii, gdy sie miesci. w - szerokosc wiersza, font - pismo.</summary>
        internal static float ValW(string v, float w, float font)
        {
            float need = (string.IsNullOrEmpty(v) ? 0 : v.Length) * font * 0.5f / 0.92f + 12f;
            // 299r4 (R3-77): w B etykieta min. 55-60% wiersza, wartosc 40% (do 45%, gdy dluzsza) - kolumny ksiag rowne, wartosc bez zawijania przy liczbach
            if (CardDress299.On) return (float)Math.Round(Math.Max(w * 0.40f, Math.Min(w * 0.45f, need)));
            return (float)Math.Round(Math.Max(w * 0.40f, Math.Min(w * 0.62f, need)));
        }

        /// <summary>299r5 (R4-69): kolumna wartosci w B z etykieta - wartosc dostaje miejsce, ktorego etykieta nie potrzebuje (40-62% wiersza),
        /// zeby 'Karda (Baratheon)' / '38,186 (+268.7 a day)' miescily sie w jednej linii; poza B jak ValW(v, w, font).</summary>
        internal static float ValW(string label, string v, float w, float font)
        {
            if (!CardDress299.On) return ValW(v, w, font);
            float need = (string.IsNullOrEmpty(v) ? 0 : v.Length) * font * 0.5f / 0.92f + 12f;
            float lab = (string.IsNullOrEmpty(label) ? 0 : label.Length) * font * 0.5f / 0.92f + 20f;
            float room = Math.Max(w * 0.40f, Math.Min(w * 0.62f, w - lab));
            return (float)Math.Round(Math.Max(w * 0.40f, Math.Min(room, need)));
        }
        [DataSourceProperty] public float FactValW { get { return ValW(_label, _value, 380f, 19f); } }
        [DataSourceProperty] public float FactLabR { get { return FactValW + 6f; } }
        [DataSourceProperty] public float LineValW { get { return ValW(_value, 350f, 20f); } }
        [DataSourceProperty] public float LineLabR { get { return LineValW + 4f; } }
        /// <summary>623o: wiersz sekcji waskiej karty - etykieta 200 / wartosc 150 pismem 20 (31 na linie + 24 na kazda kolejna).</summary>
        [DataSourceProperty] public float LineHeight { get { float vw = LineValW; return (CardDress299.On ? 42f : 31f) + (Math.Max(Card5.Lines(_label, 350f - vw - 4f, 20f), Card5.Lines(_value, vw, 20f)) - 1) * 24f; } }
        /// <summary>623o: wiersz dziecka waskiej karty - etykieta 194 / wartosc 140 pismem 18.</summary>
        [DataSourceProperty] public float ChildHeight { get { return (CardDress299.On ? 40f : 27f) + (Math.Max(Card5.Lines(_label, 194f, 18f), Card5.Lines(_value, 136f, 18f)) - 1) * 22f; } }

        /// <summary>622e: skala wiersza liczb karty menu (ArmCampCard5.xml - mniejsza karta pod paskiem osady); 1 = szerokosci 619b. Inne prefaby jej nie wiaza.</summary>
        private float _scale = 1f;
        internal void SetScale(float s) { _scale = s > 0f ? s : 1f; }
        [DataSourceProperty] public float RowW { get { return 338f * _scale; } }
        // 299r3 (R2-64): kolumna wartosci z dlugosci napisu (40-62% wiersza) - "Held by" / "Food in store" w jednej linii, etykieta dostaje reszte
        [DataSourceProperty] public float ValueW { get { return ValW(_label, _value, RowW, 19f); } }
        [DataSourceProperty] public float LabelRight { get { return ValueW + 6f; } }

        internal Card5RowVM Add(Card5RowVM c) { if (c != null) _children.Add(c); return this; }
        internal Card5RowVM Add(string label, string value, int tone = Plain) { _children.Add(new Card5RowVM(label, value, tone)); return this; }

        [DataSourceProperty] public string Label { get { return _label; } }
        [DataSourceProperty] public string Value { get { return _value; } }
        [DataSourceProperty] public bool IsGain { get { return _tone == Gain; } }
        [DataSourceProperty] public bool IsLoss { get { return _tone == Loss; } }
        [DataSourceProperty] public bool IsPlain { get { return _tone != Gain && _tone != Loss; } }
        [DataSourceProperty] public bool HasChildren { get { return _children.Count > 0; } }
        [DataSourceProperty] public bool NoChildren { get { return _children.Count == 0; } }
        [DataSourceProperty] public bool IsExpanded { get { return _open && _children.Count > 0; } }
        /// <summary>Kreska pionowa znaku [+] - widoczna, gdy wiersz zwiniety.</summary>
        [DataSourceProperty] public bool ShowPlusBar { get { return !_open && _children.Count > 0; } }
        [DataSourceProperty] public MBBindingList<Card5RowVM> Children { get { return _children; } }

        internal void SetOpen(bool v)
        {
            if (_open == v) return;
            _open = v;
            OnPropertyChanged("IsExpanded"); OnPropertyChanged("ShowPlusBar");
        }

        public void ExecuteToggle() { if (_children.Count > 0) { SetOpen(!_open); if (_open) Card5.RevealSoon623(); } }   // 623s3: rozwiniety wiersz widoczny
        /// <summary>623e: podpowiedz przy najechaniu (zdjecie dymka autotestu).</summary>
        internal string HintText { get { return _hint; } }
        public void ExecuteHoverBegin() { if (!string.IsNullOrEmpty(_hint)) { try { ParchTip623.Show(_hint); } catch { } } }
        public void ExecuteHoverEnd() { if (!string.IsNullOrEmpty(_hint)) { try { MBInformationManager.HideInformations(); } catch { } } }

        public override void OnFinalize()
        {
            base.OnFinalize();
            foreach (var c in _children) { try { c.OnFinalize(); } catch { } }
        }
    }

    /// <summary>619a: sekcja karty - naglowek (znak [+]/[-], tytul, wartosc podsumowania) i wiersze widoczne po rozwinieciu.</summary>
    internal sealed class Card5SectionVM : ViewModel
    {
        private readonly MBBindingList<Card5RowVM> _rows = new MBBindingList<Card5RowVM>();
        private readonly string _title, _value, _hint;
        private readonly int _tone;
        private bool _open;

        internal Card5SectionVM(string title, string value = "", bool open = false, int tone = Card5RowVM.Plain, string hint = null)
        {
            _title = title ?? ""; _value = CardDress299.On ? Card5.Sep(value ?? "") : (value ?? "");   // recenzja r5 pkt 1: separator tylko w B (wylacznik cofa)
            _open = open; _tone = tone; _hint = hint;
        }

        internal Card5SectionVM Add(Card5RowVM r) { if (r != null) _rows.Add(r); return this; }
        internal Card5RowVM Add(string label, string value, int tone = Card5RowVM.Plain, string hint = null)
        {
            var r = new Card5RowVM(label, value, tone, hint);
            _rows.Add(r);
            return r;
        }

        internal int Count { get { return _rows.Count; } }

        [DataSourceProperty] public string Title { get { return _title; } }
        [DataSourceProperty] public string Value { get { return _value; } }
        /// <summary>623o: naglowek sekcji waskiej karty - tytul 216 pismem 24, wartosc 146 pismem 20; rosnie z zawinietym tekstem.</summary>
        [DataSourceProperty] public float HeadHeight { get { bool b = CardDress299.On; return Math.Max(b ? 50f : 38f, Math.Max(Card5.Lines(_title, b ? 192f : 216f, 24f) * 30f, Card5.Lines(_value, b ? 170f : 146f, 20f) * 24f) + (b ? 20f : 8f)); } }
        /// <summary>299r4 (R3-77): kolumny naglowka sekcji - w B wartosc 170 j. (tytul do 174 j. od prawej), poza B 146 / 150 jak w 623o (recenzja pkt 3).</summary>
        [DataSourceProperty] public float HeadValW { get { return CardDress299.On ? 170f : 146f; } }
        [DataSourceProperty] public float HeadTitleR { get { return CardDress299.On ? 174f : 150f; } }
        [DataSourceProperty] public bool IsGain { get { return _tone == Card5RowVM.Gain; } }
        [DataSourceProperty] public bool IsLoss { get { return _tone == Card5RowVM.Loss; } }
        [DataSourceProperty] public bool IsPlain { get { return _tone != Card5RowVM.Gain && _tone != Card5RowVM.Loss; } }
        [DataSourceProperty] public bool HasRows { get { return _rows.Count > 0; } }
        [DataSourceProperty] public bool IsExpanded { get { return _open && _rows.Count > 0; } }
        [DataSourceProperty] public bool ShowPlusBar { get { return !_open && _rows.Count > 0; } }
        [DataSourceProperty] public MBBindingList<Card5RowVM> Rows { get { return _rows; } }

        internal void SetOpen(bool v, bool deep = false)
        {
            if (deep) foreach (var r in _rows) r.SetOpen(v);
            if (_open == v) return;
            _open = v;
            OnPropertyChanged("IsExpanded"); OnPropertyChanged("ShowPlusBar");
        }

        public void ExecuteToggle() { if (_rows.Count > 0) { SetOpen(!_open); if (_open) Card5.RevealSoon623(); } }   // 623s3: rozwinieta sekcja widoczna
        /// <summary>623e: podpowiedz przy najechaniu (zdjecie dymka autotestu).</summary>
        internal string HintText { get { return _hint; } }
        public void ExecuteHoverBegin() { if (!string.IsNullOrEmpty(_hint)) { try { ParchTip623.Show(_hint); } catch { } } }
        public void ExecuteHoverEnd() { if (!string.IsNullOrEmpty(_hint)) { try { MBInformationManager.HideInformations(); } catch { } } }

        public override void OnFinalize()
        {
            base.OnFinalize();
            foreach (var r in _rows) { try { r.OnFinalize(); } catch { } }
        }
    }

    /// <summary>619a: zakladka karty (pasek pod naglowkiem); wybor wola Card5VM.OnTab (okno buduje sekcje zakladki od nowa).</summary>
    internal sealed class Card5TabVM : ViewModel
    {
        private readonly Card5VM _owner;
        private readonly int _index;
        private readonly string _text;
        private bool _sel;

        internal Card5TabVM(Card5VM owner, int index, string text) { _owner = owner; _index = index; _text = text ?? ""; }

        [DataSourceProperty] public string Text { get { return _text; } }
        [DataSourceProperty] public bool IsSelected { get { return _sel; } }
        [DataSourceProperty] public bool NotSelected { get { return !_sel; } }

        internal void SetSelected(bool v) { if (_sel == v) return; _sel = v; OnPropertyChanged("IsSelected"); OnPropertyChanged("NotSelected"); }

        public void ExecuteSelect() { if (_owner != null) _owner.SelectTab(_index); }
    }

    /// <summary>623o: rzad zakladek waskiej karty (najwyzej 3 zakladki w rzedzie - 9 zakladek przegladu armii w trzech rzedach).</summary>
    internal sealed class Card5TabRowVM : ViewModel
    {
        private readonly MBBindingList<Card5TabVM> _tabs = new MBBindingList<Card5TabVM>();
        internal void Add(Card5TabVM t) { _tabs.Add(t); }
        [DataSourceProperty] public MBBindingList<Card5TabVM> Tabs { get { return _tabs; } }
    }

    /// <summary>619a: przycisk karty - napis, akcja (po zamknieciu karty, gdy Closes), podpowiedz przy najechaniu, wylaczony z powodem (podpowiedz = powod).</summary>
    internal sealed class Card5ButtonVM : ViewModel
    {
        private string _text;
        private readonly string _tip;
        private string _reason;
        private bool _enabled, _hover;
        internal readonly Action Act;
        internal readonly bool Closes;

        internal Card5ButtonVM(string text, Action act, bool closes = true, string tooltip = null, bool enabled = true, string reason = null)
        {
            _text = text ?? ""; Act = act; Closes = closes; _tip = tooltip; _enabled = enabled; _reason = reason;
        }

        internal bool Enabled { get { return _enabled; } }
        internal string Reason { get { return _reason; } }
        internal string Tip { get { return _tip; } }   // 623e: zdjecie dymka autotestu
        /// <summary>619c: zmiana napisu przycisku (przelacznik widoku karty, np. Show goods / Show summary).</summary>
        internal string TextValue { get { return _text; } set { _text = value ?? ""; OnPropertyChanged("Text"); Resized(); } }

        // 619b: wiersz decyzji (Card5VM.AddChoice) - opis pod napisem i podpowiedz klawisza (Enter/Esc) po prawej
        private string _detail = "", _keyHint = "";
        internal string DetailText { get { return _detail; } set { _detail = value ?? ""; OnPropertyChanged("Detail"); OnPropertyChanged("HasDetail"); Resized(); } }
        internal string KeyHintText { get { return _keyHint; } set { _keyHint = value ?? ""; OnPropertyChanged("KeyHint"); } }
        [DataSourceProperty] public string Detail { get { return _detail; } }
        [DataSourceProperty] public bool HasDetail { get { return _detail.Length > 0; } }
        [DataSourceProperty] public string KeyHint { get { return _keyHint; } }
        /// <summary>619b: wysokosc wiersza decyzji. 623o: waska karta - napis pismem 22 i opis pismem 17 w polu 328 (zawijane), wiersz rosnie z liczba linii.</summary>
        [DataSourceProperty] public float RowHeight { get { return Math.Max(_b ? 46f : 42f, TextTop + TextHeight + (_detail.Length > 0 ? DetailHeight + 2f : 0f) + TextTop); } }
        [DataSourceProperty] public float TextHeight { get { return _b ? Card5.LinesB(_text, 304f, 18f) * 23f + 2f : Card5.Lines(_text, 328f, 22f) * 27f + 2f; } }
        /// <summary>299r3 (R2-65): gora napisu wiersza decyzji (B - 11 j., wiersz 46 j. przy jednej linii).</summary>
        [DataSourceProperty] public float TextTop { get { return _b ? 11f : 6f; } }
        [DataSourceProperty] public float DetailHeight { get { return _detail.Length > 0 ? (_b ? Card5.LinesB(_detail, 304f, 17f) : Card5.Lines(_detail, 328f, 17f)) * 21f : 0f; } }
        /// <summary>299r5 (R4-70): opis wyboru w B pod napisem (od 38 j., jak napis), poza B od 14 j.</summary>
        [DataSourceProperty] public float DetailLeft { get { return _b ? 38f : 14f; } }
        [DataSourceProperty] public float DetailTop { get { return TextTop + TextHeight + 2f; } }

        /// <summary>623o: wysokosc przycisku w rzedzie na dole karty (40; 52, gdy ktorys napis w rzedach nie miesci sie w jednej linii) - ustawia Card5VM.Relayout
        /// (atrybuty listy z DataSource wiaza sie do listy, nie do karty - stad wartosc na kazdym przycisku).</summary>
        private float _barH = 40f;
        internal void SetBarHeight(float h) { if (Math.Abs(h - _barH) < 0.5f) return; _barH = h; OnPropertyChanged("BarHeight"); }
        [DataSourceProperty] public float BarHeight { get { return _barH; } }

        /// <summary>623o: karta, ktora trzyma ten przycisk (uklad przypietych wierszy decyzji i rzedow przyciskow zalezy od napisow).</summary>
        internal Action Changed;

        private void Resized()
        {
            OnPropertyChanged("BText");
            OnPropertyChanged("RowHeight"); OnPropertyChanged("TextHeight"); OnPropertyChanged("DetailHeight"); OnPropertyChanged("DetailTop");
            var c = Changed;
            if (c != null) { try { c(); } catch (Exception e) { Card5.Stumble("Button.Resized", e); } }
        }

        internal void SetEnabled(bool v, string reason)
        {
            _enabled = v; _reason = reason;
            OnPropertyChanged("IsEnabled"); OnPropertyChanged("IsDisabled");
            foreach (var n in BProps) OnPropertyChanged(n);
        }

        [DataSourceProperty] public string Text { get { return _text; } }
        [DataSourceProperty] public bool IsEnabled { get { return _enabled; } }
        [DataSourceProperty] public bool IsDisabled { get { return !_enabled; } }
        [DataSourceProperty] public bool IsHover { get { return _hover && _enabled; } }

        // 299r3 (R2-65): przycisk z zestawu B - glowny (Enter: mosiezna tabliczka, ciemny grawer), Cancel (Esc: bordowa skora), wtorny (skora w mosiadzu),
        // wylaczony (przygaszona skora); wiersz decyzji - punktor-medalion, hover skora/mosiezna listwa. Styl inny niz B - wyglad 623 (NotB).
        private bool _b;
        private int _role;   // 0 wtorny, 1 glowny, 2 anuluj
        internal void SetB(bool b, int role)
        {
            if (role == 2 && !Card5.Destructive(_text)) role = 0;   // 299r4 (R3-73): "Leave"/"Not now" - zwykla skora; bordo tylko dla niszczacych
            if (b == _b && role == _role) return;
            _b = b; _role = role;
            foreach (var n in BProps) OnPropertyChanged(n);
            Resized();
        }
        private static readonly string[] BProps = { "IsB", "NotB", "BMain", "BCancel", "BSec", "BOff", "BDark", "BLight", "BBulletOn", "BBulletOff", "BHover",
                                                    "BHoverMain", "BHoverCancel", "BHoverSec", "TextTop", "BtnW", "BText" };
        /// <summary>299r4: szerokosc przycisku w pasie - 200 j. w B, 190 j. jak dotad (recenzja pkt 3). 299r5 (R4-71): w B przycisk sam w rzedzie
        /// (dlugi napis przy 2 przyciskach) - 404 j.</summary>
        [DataSourceProperty] public float BtnW { get { return _b ? (_wide ? 404f : 200f) : 190f; } }
        private bool _wide;
        internal bool Wide { get { return _wide; } }
        internal void SetWide(bool w) { if (w == _wide) return; _wide = w; OnPropertyChanged("BtnW"); OnPropertyChanged("BText"); }
        /// <summary>Recenzja r5 pkt 3 (3-4 przyciski: limit ok. 15 znakow, 'Accept the of...'): w B przy 3-4 przyciskach z dlugim napisem przycisk
        /// 52 j. i napis w 2 liniach (ok. 28 znakow) - ciecie z wielokropkiem dopiero ponad 2 linie.</summary>
        private bool _two;
        internal void SetTwo(bool t) { if (t == _two) return; _two = t; OnPropertyChanged("BText"); }
        /// <summary>Napis przycisku B przyciety (dymek z pelnym napisem; linia logu dla sprawdz.py).</summary>
        internal bool Clipped { get { return _b && BText != _text; } }
        /// <summary>299r5 (R4-71: 'Ride out under his / word.' zawijane poza przycisk): napis B zawsze w 1 linii - przyciety z wielokropkiem, pelny w dymku.</summary>
        [DataSourceProperty] public string BText { get { return _b ? Card5.Clip1(_text, (BtnW - 44f) * (_two ? 1.8f : 1f), 20f) : _text; } }
        [DataSourceProperty] public bool IsB { get { return _b; } }
        [DataSourceProperty] public bool NotB { get { return !_b; } }
        [DataSourceProperty] public bool BMain { get { return _b && _enabled && _role == 1 && !_hover; } }
        [DataSourceProperty] public bool BCancel { get { return _b && _enabled && _role == 2 && !_hover; } }
        [DataSourceProperty] public bool BSec { get { return _b && _enabled && _role == 0 && !_hover; } }
        [DataSourceProperty] public bool BHover { get { return _b && _enabled && _hover; } }
        [DataSourceProperty] public bool BOff { get { return _b && !_enabled; } }
        [DataSourceProperty] public bool BDark { get { return _b && _enabled && _role == 1; } }
        [DataSourceProperty] public bool BLight { get { return _b && _enabled && _role != 1; } }
        [DataSourceProperty] public bool BBulletOn { get { return _b && _enabled; } }
        [DataSourceProperty] public bool BBulletOff { get { return _b && !_enabled; } }
        [DataSourceProperty] public bool BHoverMain { get { return _b && _enabled && _hover && _role == 1; } }
        [DataSourceProperty] public bool BHoverCancel { get { return _b && _enabled && _hover && _role == 2; } }
        [DataSourceProperty] public bool BHoverSec { get { return _b && _enabled && _hover && _role == 0; } }

        public void ExecuteClick() { Card5.Press(this, "przycisk"); }

        public void ExecuteHoverBegin()
        {
            _hover = true; OnPropertyChanged("IsHover"); HoverB();
            string t = _enabled ? _tip : (string.IsNullOrEmpty(_reason) ? _tip : _reason);
            if (_b && BText != _text) t = string.IsNullOrEmpty(t) ? _text : _text + "\n\n" + t;   // 299r5 (R4-71): pelny napis przycietego przycisku
            if (!string.IsNullOrEmpty(t)) { try { ParchTip623.Show(t); } catch { } }
        }

        public void ExecuteHoverEnd()
        {
            _hover = false; OnPropertyChanged("IsHover"); HoverB();
            try { MBInformationManager.HideInformations(); } catch { }
        }

        private void HoverB()
        {
            if (!_b) return;
            OnPropertyChanged("BMain"); OnPropertyChanged("BCancel"); OnPropertyChanged("BSec"); OnPropertyChanged("BHover");
            OnPropertyChanged("BHoverMain"); OnPropertyChanged("BHoverCancel"); OnPropertyChanged("BHoverSec");
        }
    }

    /// <summary>619a: VM ogolny karty stylu 5. Okno wypelnia go przed Card5.Open (tytul, podtytul, wstep, sekcje, stopka, przyciski) i - przy zakladkach -
    /// w OnTab (SetSections). Pergamin i herb dokleja Card5.Open (Attach).
    /// 623o: uklad waskiej karty (pergamin card5_heraldic_tall 500 x 880 jednostek projektu, f = wysokosc / 880 - jak CampCard5VM po lewej): herb y 50f,
    /// tytul 142f, podtytul 182f, ozdobnik 214f, zakladki od 222f (rzedy po 3), tresc od 226f do 792f (dolne wezly od ok. 795); na dole tresci przyciski (rzedy po 2), nad nimi
    /// przypiete wiersze decyzji (gdy zajmuja najwyzej 45% miejsca - inaczej w przewijanej tresci) i stopka (do 3 linii - dluzsza na koncu tresci).</summary>
    internal sealed class Card5VM : ViewModel
    {
        private readonly MBBindingList<Card5SectionVM> _sections = new MBBindingList<Card5SectionVM>();
        private readonly MBBindingList<Card5TabVM> _tabs = new MBBindingList<Card5TabVM>();
        private readonly MBBindingList<Card5TabRowVM> _tabRows = new MBBindingList<Card5TabRowVM>();      // 623o: zakladki w rzedach po 3
        private readonly MBBindingList<Card5ButtonVM> _buttons = new MBBindingList<Card5ButtonVM>();
        private readonly MBBindingList<Card5ButtonVM> _row1 = new MBBindingList<Card5ButtonVM>();         // 623o: przyciski 1-2
        private readonly MBBindingList<Card5ButtonVM> _row2 = new MBBindingList<Card5ButtonVM>();         // 623o: przyciski 3-4
        private readonly MBBindingList<Card5ButtonVM> _choices = new MBBindingList<Card5ButtonVM>();   // 619b: wiersze decyzji (pionowo, pod wstepem)
        private readonly MBBindingList<Card5ItemVM> _items = new MBBindingList<Card5ItemVM>();         // 622a: wiersze wyboru listy (okienko Card5Ask - znaczek, obrazek)
        private readonly MBBindingList<Card5RowVM> _facts = new MBBindingList<Card5RowVM>();           // 622b: fakty karty decyzji (pod tekstem, przed wyborem)
        private BannerImageIdentifierVM _other;                                                        // 622b: herb drugiej strony (prawy gorny rog)
        private string _otherName = "";
        private string _title = "", _subtitle = "", _intro = "", _footer = "", _sprite = "", _body = "";
        private BannerImageIdentifierVM _banner;
        private int _tab = -1;

        // 623o: uklad waskiej karty
        internal const float DesignH = 880f, ContentBottom = 792f, TitleW = 420f, FooterW = 404f, InnerW = 394f;
        private float _h, _y;
        private float _bodyTop, _bodyH, _footerTop, _footerH, _choicesTop, _row1Top, _row2Top, _btnH = 40f;
        private bool _footerFixed, _choicesFixed;
        private Card5ButtonVM _pinnedCancel;   // 623s3: wybor Esc przeniesiony z wierszy decyzji w tresci na dol karty (przycisk)
        private string _titleShown = "", _subShown = "", _headExtra = "";
        private int _titleSize = 30, _subSize = 18;

        /// <summary>Wybor zakladki: okno buduje sekcje od nowa (SetSections). Indeks od 0.</summary>
        internal Action<Card5VM, int> OnTab;
        internal Card5ButtonVM DefaultButton;   // Enter
        internal Card5ButtonVM CancelButton;    // Esc (null - Esc zamyka karte)
        /// <summary>619c: Esc bez wlaczonego przycisku anulowania NIE zamyka karty (karta decyzji kroku rabunku bez nastepnej osady - jak stare okienko).</summary>
        internal bool EscKeepsOpen;
        /// <summary>Recenzja 619: karta zamyka sie tylko przy zmianie ekranu (jak dawne okno lupu) - zmiana menu i start misji jej nie zamykaja.</summary>
        internal bool KeepOnMenuChange;

        internal Card5VM(string title, string subtitle = null)
        {
            _title = title ?? ""; _subtitle = subtitle ?? "";
            MenuCard622.CardBox623(out _h, out _y);
            _hBox = _h; _yBox = _y;
            FitHead();
            Relayout();
        }

        // ------------------------------------------------------------ 299r3: karta B (CardDress299) - rama 9-slice, wysokosc z tresci, kartusz herbu

        private bool _b;                       // karta ubrana w grafike B (rama frame_b) - uklad w stalych jednostkach, nie rozciagniety z 880
        private float _hBox, _yBox;            // pudlo z ViewBox623 (najwyzsza karta); _h/_y - karta po dopasowaniu
        private float _bodyHMax, _fitBody = -1f;

        internal float BoxH { get { return _hBox; } }
        internal float BoxY { get { return _yBox; } }
        internal float BodyHMax { get { return _bodyHMax; } }

        /// <summary>299r3: karta ubrana (albo zdjeta) w grafike B - uklad, tytul wersalikami, herb w kartuszu, przyciski B.</summary>
        internal void SetB299(bool b)
        {
            if (b == _b) return;
            _b = b; _fitBody = -1f;
            SyncChoices299();
            RoleAll();
            FitHead();
            Relayout();
            foreach (var n in BProps) OnPropertyChanged(n);
        }

        private static readonly string[] BProps = { "IsB", "NotB", "ShowBanner", "Banner", "ShowOther", "ShowCrest", "CrestTop", "BannerW", "BannerH", "DividerTop",
                                                    "ShowEmblemBank", "ShowEmblemQohor", "ShowEmblemCrown", "CrestInitial", "ShowCrestInitial" };

        // 299r4 (R3-69): znak instytucji w kartuszu zamiast herbu z kontekstu (Bank Braavos, Qohor; korona - gracz bez herbu z godlem)
        /// <summary>Znak kartusza ustawiony przez okno przed Card5.Open ("bank", "qohor", "crown"); null - z klucza karty albo herb.</summary>
        internal string CrestKind;
        /// <summary>Herb tej osady w kartuszu (rada miasta, pozyczka miasta) zamiast herbu z kontekstu (stoisz gdzie indziej).</summary>
        internal TaleWorlds.CampaignSystem.Settlements.Settlement CrestPlace;
        private string _emblem;
        internal void SetEmblem(string k)
        {
            _emblem = k;
            OnPropertyChanged("ShowEmblemBank"); OnPropertyChanged("ShowEmblemQohor"); OnPropertyChanged("ShowEmblemCrown"); OnPropertyChanged("ShowCrest");
        }
        private bool Emb(string k) { return _b && Banner == null && _emblem == k; }
        [DataSourceProperty] public bool ShowEmblemBank { get { return Emb("bank"); } }
        [DataSourceProperty] public bool ShowEmblemQohor { get { return Emb("qohor"); } }
        [DataSourceProperty] public bool ShowEmblemCrown { get { return Emb("crown"); } }

        /// <summary>299r3 (R2-64): widoczna wysokosc pola tresci zmierzona po ukladzie (CardDress299.Measure) - karta nizsza o reszte pola.</summary>
        internal void Fit299(float visible, bool overflow)
        {
            bool fade = _b && overflow;
            if (fade != _fade299) { _fade299 = fade; OnPropertyChanged("ShowFade299"); }
            if (!_b || Math.Abs(visible - _fitBody) < 1f) return;
            _fitBody = visible;
            Relayout();
        }

        private bool _fade299;
        /// <summary>Recenzja 299r3 (R2-64): tresc dluzsza niz pole - maska zaniku 20 j. u dolu pola (fade_b), po przewinieciu wiersz nie konczy sie ostra krawedzia.</summary>
        [DataSourceProperty] public bool ShowFade299 { get { return _fade299; } }

        private string _choiceNotes = "";
        private readonly List<Card5ButtonVM> _barChoices = new List<Card5ButtonVM>();   // wybory przeniesione do pasa (do cofniecia)

        /// <summary>Recenzja 299r4 pkt 4: przeksztalcenie wyborow w przyciski B w obie strony - wolane przy zmianie stylu, po wypelnieniu karty
        /// (Card5.Open, odswiezenie ShopCards622) i co kilka klatek (Dress299Tick). Styl inny niz B albo dopisane wybory/przyciski - wybory wracaja do wierszy.</summary>
        internal void SyncChoices299()
        {
            try
            {
                if (_barChoices.Count > 0 && (!_b || _choices.Count > 0 || _buttons.Count != _barChoices.Count)) BarToChoices299();
                if (_b && _barChoices.Count == 0) ChoicesToBar299();
                // 299r5 (R4-70: 'Stannis Baratheon...' bez rombu, pismem 22 - wybor dopisany po SetB299): kazdy wiersz decyzji w stylu karty
                foreach (var c in _choices) if (c.IsB != _b) c.SetB(_b, 0);
            }
            catch (Exception e) { Card5.Stumble("SyncChoices299", e); }
        }

        private void BarToChoices299()
        {
            int at = 0;
            foreach (var c in _barChoices)
            {
                if (!_buttons.Contains(c)) continue;   // zwolniony z przyciskami (ClearButtons)
                _buttons.Remove(c); _row1.Remove(c); _row2.Remove(c);
                _choices.Insert(Math.Min(at++, _choices.Count), c);
                c.KeyHintText = ReferenceEquals(c, DefaultButton) ? "Enter" : ReferenceEquals(c, CancelButton) ? "Esc" : "";
                c.SetB(_b, 0);
            }
            _barChoices.Clear();
            _choiceNotes = "";
            OnPropertyChanged("HasChoices"); OnPropertyChanged("ChoiceNotes"); OnPropertyChanged("HasChoiceNotes"); OnPropertyChanged("HasRow1");
            Relayout();
        }

        /// <summary>299r4 (R3-73): karta decyzji z dwoma wyborami (Pay / Refuse, Continue / Not now) i bez przyciskow - w B wybory staja jako dwa
        /// przyciski B w pasie na dole karty (jak inne karty), a ich opisy (skutki) - jako akapit w tresci nad nimi. Wiecej wyborow - wiersze jak dotad.</summary>
        private void ChoicesToBar299()
        {
            if (_buttons.Count > 0 || _choices.Count != 2 || _items.Count > 0 || _pinnedCancel != null) return;
            foreach (var c in _choices) if (!c.Enabled && string.IsNullOrEmpty(c.Reason)) return;
            var list = new List<Card5ButtonVM>(_choices);
            var sb = new System.Text.StringBuilder();
            foreach (var c in list)
            {
                if (c.DetailText.Length == 0) continue;
                if (sb.Length > 0) sb.Append("\n");
                sb.Append(c.TextValue).Append(": ").Append(c.DetailText);
            }
            _choices.Clear();
            var def = DefaultButton; var can = CancelButton;
            foreach (var c in list)
            {
                c.KeyHintText = "";
                _buttons.Add(c);
                _row1.Add(c);
                _barChoices.Add(c);
                c.Changed = Relayout;
            }
            DefaultButton = def; CancelButton = can;
            _choiceNotes = sb.ToString();
            OnPropertyChanged("HasChoices"); OnPropertyChanged("ChoiceNotes"); OnPropertyChanged("HasChoiceNotes"); OnPropertyChanged("HasRow1");
            RoleAll();
            Relayout();
        }
        [DataSourceProperty] public string ChoiceNotes { get { return _choiceNotes; } }
        [DataSourceProperty] public bool HasChoiceNotes { get { return _choiceNotes.Length > 0; } }

        private void RoleAll()
        {
            foreach (var b in _buttons) b.SetB(_b, ReferenceEquals(b, DefaultButton) ? 1 : ReferenceEquals(b, CancelButton) ? 2 : 0);
            foreach (var b in _choices) b.SetB(_b, 0);
            if (_pinnedCancel != null) _pinnedCancel.SetB(_b, 2);
        }

        /// <summary>Skala pionu naglowka: karta B ma staly uklad (1), karta z obrazka - rozciagnieta z 880 jednostek projektu.</summary>
        private float Fh { get { return _b ? 1f : _h / DesignH; } }

        internal void Attach(string sprite, BannerImageIdentifierVM banner)
        {
            _sprite = sprite ?? "";
            if (_banner != null && !ReferenceEquals(_banner, banner)) { try { _banner.OnFinalize(); } catch { } }
            _banner = banner;
            OnPropertyChanged("ParchmentSprite"); OnPropertyChanged("ShowBanner"); OnPropertyChanged("Banner");
            OnPropertyChanged("CrestInitial"); OnPropertyChanged("ShowCrestInitial");
        }

        /// <summary>623o: wysokosc karty i przesuniecie w pionie (jak karta menu po lewej - MenuCard622.CardBox623); Card5.Open przed LoadMovie.</summary>
        internal void SetBox(float h, float y)
        {
            if (h < 400f) h = 891f;
            _hBox = h; _yBox = y;
            Relayout();
        }

        internal string TitleText { get { return _title; } set { _title = value ?? ""; FitHead(); } }
        internal string SubtitleText { get { return _subtitle; } set { _subtitle = value ?? ""; FitHead(); } }
        internal string IntroText { get { return _intro; } set { _intro = value ?? ""; OnPropertyChanged("Intro"); OnPropertyChanged("HasIntro"); } }
        internal string FooterText { get { return _footer; } set { _footer = FooterLines623(value ?? ""); OnPropertyChanged("Footer"); OnPropertyChanged("HasFooter"); Relayout(); } }

        /// <summary>Recenzja 623s3: stopka "tekst      Esc - X" (czesci rozdzielone 6 spacjami), ktora nie miesci sie w 1 linii - kazda czesc w osobnej linii,
        /// zeby zawijanie nie rozrywalo "Esc -" / "Close" (zdjecie okienko-wiele; tak samo ksiega musztry, przesluchanie, najazd, ksiega rachunkow, okienka gry).</summary>
        private static string FooterLines623(string v)
        {
            const string Sep = "      ";
            if (v.IndexOf(Sep, StringComparison.Ordinal) < 0) return v;
            var lines = v.Split('\n');
            for (int k = 0; k < lines.Length; k++)
            {
                if (lines[k].IndexOf(Sep, StringComparison.Ordinal) < 0 || Card5.Lines(lines[k], FooterW, 18f) <= 1) continue;   // miesci sie - jak bylo
                var parts = lines[k].Split(new[] { Sep }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++) parts[i] = parts[i].Trim();
                lines[k] = string.Join("\n", parts);
            }
            return string.Join("\n", lines);
        }

        private static readonly System.Text.RegularExpressions.Regex FactLine = new System.Text.RegularExpressions.Regex(@"^\s*([A-Z][^:\n]{1,34}):\s+(\S.{0,33})\s*$");

        /// <summary>299r5 (R4-74: oferta ziemi - sciana 18 linii 'Price: 35,400', 'Years of purchase: 19'...): w B tekst okienka z blokiem co najmniej
        /// 3 krotkich linii "Etykieta: wartosc" JEDNA ZA DRUGA - te bloki ida do tabeli (naglowek "In short"), reszta zostaje akapitami.
        /// Recenzja r5 pkt 5: pojedyncze linie 'Warning: ...' i krotsze bloki zostaja w tekscie na swoim miejscu (bez wyrywania z kontekstu).
        /// Poza B / bez takiego bloku - tekst jak byl.</summary>
        internal void SetBody299(string text)
        {
            text = text ?? "";
            if (!CardDress299.On || text.IndexOf('<') >= 0) { BodyTextValue = text; return; }
            var lines = text.Replace("\r", "").Split('\n');
            var keep = new System.Text.StringBuilder();
            var rows = new List<Card5RowVM>();
            int i = 0;
            while (i < lines.Length)
            {
                int j = i;
                while (j < lines.Length && FactLine.IsMatch(lines[j])) j++;
                if (j - i >= 3)
                {
                    for (int k = i; k < j; k++)
                    {
                        var m = FactLine.Match(lines[k]);
                        rows.Add(new Card5RowVM(m.Groups[1].Value.Trim(), m.Groups[2].Value.Trim().TrimEnd('.')));
                    }
                    i = j;
                    continue;
                }
                if (j == i) j = i + 1;
                for (int k = i; k < j; k++) keep.Append(lines[k]).Append('\n');
                i = j;
            }
            if (rows.Count < 3) { BodyTextValue = text; return; }
            BodyTextValue = keep.ToString().Trim();
            AddFact(Card5RowVM.Head("In short"));
            foreach (var r in rows) AddFact(r);
        }

        /// <summary>622a: tekst okienka do lewej (akapity, przewijany razem z lista) - Intro zostaje wysrodkowanym wstepem kart 619.</summary>
        internal string BodyTextValue { get { return _body; } set { _body = value ?? ""; OnPropertyChanged("Body"); OnPropertyChanged("HasBody"); } }

        /// <summary>622a: wiersz wyboru listy (Card5Ask): zaznaczanie robi okienko (Card5ItemVM.OnClick).</summary>
        internal Card5ItemVM AddItem(Card5ItemVM i) { if (i != null) { _items.Add(i); OnPropertyChanged("HasItems"); } return i; }
        internal int ItemCount { get { return _items.Count; } }
        internal Card5ItemVM ItemAt(int i) { return i >= 0 && i < _items.Count ? _items[i] : null; }

        internal Card5SectionVM AddSection(Card5SectionVM s) { if (s != null) _sections.Add(s); return s; }

        /// <summary>622b: wiersz faktow karty decyzji (etykieta i wartosc albo Card5RowVM.Head).</summary>
        internal Card5RowVM AddFact(Card5RowVM r) { if (r != null) { r.ClipToWidth(380f, 19f); _facts.Add(r); OnPropertyChanged("HasFacts"); } return r; }

        /// <summary>622b: herb drugiej strony decyzji (null - bez) i podpis pod nim (623o: podpis w pierwszej linii tresci - nad tytulem brak miejsca).</summary>
        internal void SetOther(BannerImageIdentifierVM banner, string name)
        {
            if (_other != null && !ReferenceEquals(_other, banner)) { try { _other.OnFinalize(); } catch { } }
            _other = banner; _otherName = name ?? "";
            OnPropertyChanged("ShowOther"); OnPropertyChanged("OtherBanner"); OnPropertyChanged("OtherName"); OnPropertyChanged("ShowOtherName");
            OnPropertyChanged("Banner"); OnPropertyChanged("ShowBanner");   // 299r3 (R2-63): w B herb drugiej strony idzie do kartusza
            OnPropertyChanged("ShowEmblemBank"); OnPropertyChanged("ShowEmblemQohor"); OnPropertyChanged("ShowEmblemCrown"); OnPropertyChanged("ShowCrest");
        }

        internal void SetSections(IList<Card5SectionVM> list)
        {
            foreach (var s in _sections) { try { s.OnFinalize(); } catch { } }
            _sections.Clear();
            if (list != null) foreach (var s in list) if (s != null) _sections.Add(s);
        }

        /// <summary>Przycisk karty (najwyzej 4 - nadmiar pominiety z linia logu). isDefault - Enter, isCancel - Esc.</summary>
        internal Card5ButtonVM AddButton(Card5ButtonVM b, bool isDefault = false, bool isCancel = false)
        {
            if (b == null) return null;
            if (_buttons.Count >= 4) { Log.Info(Card5.P + "przycisk " + b.Text + " pominiety - karta ma juz 4."); return b; }
            _buttons.Add(b);
            if (_buttons.Count <= 2) _row1.Add(b); else _row2.Add(b);
            b.Changed = Relayout;
            if (isDefault) DefaultButton = b;
            if (isCancel) CancelButton = b;
            b.SetB(_b, isDefault ? 1 : isCancel ? 2 : 0);
            Relayout();
            return b;
        }

        /// <summary>619d: przyciski od nowa (karta z zakladkami - kazda zakladka ma swoje przyciski). Enter/Esc zdjete - okno ustawia je znowu przez AddButton.</summary>
        internal void ClearButtons()
        {
            if (_pinnedCancel != null) { _choices.Add(_pinnedCancel); _pinnedCancel = null; }   // 623s3: wybor Esc wraca do wierszy decyzji
            _row1.Clear(); _row2.Clear();
            foreach (var b in _buttons) { try { b.Changed = null; b.OnFinalize(); } catch { } }
            _buttons.Clear();
            _barChoices.Clear();   // recenzja pkt 4: wybory z pasa zwolnione razem z przyciskami
            DefaultButton = null; CancelButton = null;
            Relayout();
        }

        /// <summary>619b: wiersz decyzji (pionowa lista pod wstepem - bez limitu 4). isDefault - Enter, isCancel - Esc; podpowiedz klawisza dopisana.</summary>
        internal Card5ButtonVM AddChoice(Card5ButtonVM b, bool isDefault = false, bool isCancel = false)
        {
            if (b == null) return null;
            _choices.Add(b);
            b.SetB(_b, 0);
            b.Changed = Relayout;
            if (isDefault) { DefaultButton = b; b.KeyHintText = "Enter"; }
            if (isCancel) { CancelButton = b; b.KeyHintText = "Esc"; }
            OnPropertyChanged("HasChoices");
            Relayout();
            return b;
        }

        internal int ChoiceCount { get { return _choices.Count + (_pinnedCancel != null ? 1 : 0); } }

        /// <summary>622c: tresc karty od nowa (karta sklepu / ksiegi po przycisku - ta sama karta, nowe liczby): sekcje, wiersze decyzji, wiersze listy, fakty,
        /// przyciski, tekst, stopka, herb drugiej strony. Tytul, zakladki i pergamin zostaja. Karty 619/622a/b tego nie wolaja - bez zmian.</summary>
        internal void ClearContent()
        {
            SetSections(null);
            ClearButtons();   // 623s3: tu wybor Esc z dolu karty wraca do _choices i jest zwalniany z nimi
            foreach (var b in _choices) { try { b.Changed = null; b.OnFinalize(); } catch { } }
            _choices.Clear();
            foreach (var it in _items) { try { it.OnFinalize(); } catch { } }
            _items.Clear();
            foreach (var f in _facts) { try { f.OnFinalize(); } catch { } }
            _facts.Clear();
            SetOther(null, "");
            BodyTextValue = ""; FooterText = ""; IntroText = "";
            _choiceNotes = "";   // recenzja pkt 4: skutki wyborow poprzedniej tresci nie zostaja
            OnPropertyChanged("ChoiceNotes"); OnPropertyChanged("HasChoiceNotes");
            OnPropertyChanged("HasChoices"); OnPropertyChanged("HasItems"); OnPropertyChanged("HasFacts");
            Relayout();
        }

        internal void SetTabs(IList<string> names, int selected)
        {
            _tabs.Clear();
            _tabRows.Clear();
            if (names != null)
            {
                Card5TabRowVM row = null;
                for (int i = 0; i < names.Count; i++)
                {
                    var t = new Card5TabVM(this, i, names[i]);
                    _tabs.Add(t);
                    if (row == null || row.Tabs.Count >= 3) { row = new Card5TabRowVM(); _tabRows.Add(row); }
                    row.Add(t);
                }
            }
            _tab = -1;
            OnPropertyChanged("HasTabs");
            Relayout();
            if (_tabs.Count > 0) SelectTab(Math.Max(0, Math.Min(_tabs.Count - 1, selected)), false);
        }

        internal int TabIndex { get { return _tab; } }

        internal void SelectTab(int i, bool notify = true)
        {
            if (i < 0 || i >= _tabs.Count || i == _tab) return;
            _tab = i;
            for (int k = 0; k < _tabs.Count; k++) _tabs[k].SetSelected(k == i);
            if (notify && OnTab != null)
            {
                try { OnTab(this, i); } catch (Exception e) { Card5.Stumble("OnTab", e); }
            }
        }

        /// <summary>Rozwija albo zwija wszystko (autotest zdjec).</summary>
        internal void ExpandAll(bool v) { foreach (var s in _sections) s.SetOpen(v, true); }

        // ------------------------------------------------------------ 623o: uklad waskiej karty

        /// <summary>623o: tytul pismem 30, 24 albo 20 (pierwsze, w ktorym miesci sie w jednej linii 420); dluzszy i za dlugi podtytul - skrocone w naglowku,
        /// pelny napis w pierwszej linii przewijanej tresci (nic nie ginie).</summary>
        private void FitHead()
        {
            string t = (_title ?? "").Replace('\n', ' '), s = (_subtitle ?? "").Replace('\n', ' ');
            string extra = "";
            // 299r3 (R2-63): tytul karty B wersalikami (silnik nie ma rozstrzelenia liter - wersaliki licza sie o 20% szerzej)
            float up = 1f;
            if (_b) { t = t.ToUpperInvariant(); up = 1.2f; }
            if (Card5.Lines(t, TitleW, 30f * up) == 1) { _titleSize = 30; _titleShown = t; }
            else if (Card5.Lines(t, TitleW, 24f * up) == 1) { _titleSize = 24; _titleShown = t; }
            else
            {
                _titleSize = 20;
                int max = (int)(TitleW / 10f * 0.92f);
                _titleShown = t.Length <= max ? t : t.Substring(0, max - 3).TrimEnd() + "...";
                if (_titleShown != t) extra = t;
            }
            // 623s3 (zdjecia at-623r karta5-armia-*: podtytul uciety "234 fit to..." i powtorzony w tresci): podtytul pismem 18, 16 albo 14 - pierwsze,
            // w ktorym miesci sie w jednej linii; dopiero dluzszy niz linia pismem 14 - skrocony w naglowku, pelny w tresci
            if (Card5.Lines(s, TitleW, 18f) == 1) { _subSize = 18; _subShown = s; }
            else if (Card5.Lines(s, TitleW, 16f) == 1) { _subSize = 16; _subShown = s; }
            else
            {
                _subSize = 14;
                int smax = (int)(TitleW / 7f * 0.92f);
                _subShown = s.Length <= smax ? s : s.Substring(0, smax - 3).TrimEnd() + "...";
                if (_subShown != s) extra = extra.Length > 0 ? extra + "\n" + s : s;
            }
            _headExtra = extra;
            OnPropertyChanged("Title"); OnPropertyChanged("Subtitle"); OnPropertyChanged("TitleL"); OnPropertyChanged("TitleM"); OnPropertyChanged("TitleS");
            OnPropertyChanged("SubL"); OnPropertyChanged("SubM"); OnPropertyChanged("SubS");
            OnPropertyChanged("HeadExtra"); OnPropertyChanged("HasHeadExtra");
        }

        private static readonly string[] LayoutProps = { "CardH", "CardY", "BannerTop", "OtherTop", "TitleTop", "SubTop", "TabsTop", "BodyTop", "BodyHeight",
                                                         "FooterTop", "FooterHeight", "FooterFixed", "FooterInBody", "ChoicesTop", "ChoicesFixed", "ChoicesInBody",
                                                         "Row1Top", "Row2Top", "ButtonHeight", "HasRow1", "HasRow2" };

        private void Relayout()
        {
            _h = _hBox; _y = _yBox;
            // 299r3 (R2-64): karta B na srodku konczy sie min. 24 j. nad paskiem mapy (pudlo konczy sie 6 j. nad zegarem) - gora bez zmian
            // 299r5 (R4-70): odstep 24 j. nad paskiem liczy juz MenuCard622.CentreBox623 (w B dol = pasek - 24) - bez dawnego -18
            float hTop = _h, yTop = _y;
            LayoutPass(false);
            _bodyHMax = _bodyH;
            // 299r3 (R2-64): karta B tak wysoka jak tresc - pole tresci = widoczna tresc (pelne wiersze), reszta pod spodem jak w pudle; min. 420 j.;
            // gora karty zostaje (PositionYOffset przy wyrownaniu do srodka)
            if (_b && _fitBody > 0f && _fitBody < _bodyH - 0.5f)
            {
                float nh = Math.Max(CardDress299.MinH, hTop - (_bodyH - _fitBody));
                if (nh < hTop - 0.5f) { _h = nh; LayoutPass(true); _y = yTop + (_h - hTop) / 2f; }
            }
            foreach (var n in LayoutProps) OnPropertyChanged(n);
        }

        /// <summary>Uklad dla wysokosci _h. second - drugi przebieg (karta B nizsza): decyzje (wiersze decyzji przypiete/w tresci, Esc na dole, stopka stala)
        /// z pierwszego przebiegu - inaczej mniejsza karta zmienialaby tresc i pomiar.</summary>
        private void LayoutPass(bool second)
        {
            float f = Fh;
            float bottom = _b ? _h - CardDress299.BottomPad : ContentBottom * f;
            int nb = _buttons.Count;
            int rows = nb == 0 ? 0 : (nb <= 2 ? 1 : 2);
            bool two = false;
            if (_b)
            {
                // 299r5 (R4-71): napisy przyciskow B w 1 linii - przy 2 przyciskach i dlugim napisie kazdy w swoim rzedzie na cala szerokosc (404 j.),
                // inaczej ciecie z wielokropkiem i dymkiem (BText)
                bool longLabel = false;
                foreach (var b in _buttons) if (Card5.LinesB(b.Text, 156f, 20f) > 1) longLabel = true;
                bool wide = longLabel && nb <= 2 && _pinnedCancel == null;   // recenzja r5: tez 1 przycisk
                if (wide && _row1.Count == 2 && _row2.Count == 0) { var b2 = _row1[1]; _row1.RemoveAt(1); _row2.Add(b2); }
                else if (!wide && nb == 2 && _row2.Count == 1 && _row1.Count == 1) { var b2 = _row2[0]; _row2.RemoveAt(0); _row1.Add(b2); }
                foreach (var b in _buttons) b.SetWide(wide);
                if (wide) rows = nb;
                // recenzja r5 pkt 3: 3-4 przyciski (albo 2 z Esc przypietym) z dlugim napisem - przyciski 52 j., napis w 2 liniach
                bool twoB = longLabel && !wide;
                foreach (var b in _buttons) b.SetTwo(twoB);
                two = twoB;
                foreach (var b in _buttons) if (b.Clipped) Card5.LogClipped(b.Text, b.BText);
                OnPropertyChanged("HasRow2");
            }
            else foreach (var b in _buttons) if (Card5.Lines(b.Text, 176f, 20f) > 1) two = true;
            _btnH = two ? 52f : 40f;
            foreach (var b in _buttons) b.SetBarHeight(_btnH);
            float bt = bottom - (rows == 0 ? 0f : rows * _btnH + (rows - 1) * 6f);
            _row1Top = bt; _row2Top = bt + _btnH + 6f;
            _bodyTop = _tabRows.Count > 0 ? 222f * f + _tabRows.Count * 34f + 8f : 226f * f;
            float low = rows > 0 ? bt - 10f : bottom;
            float avail = low - _bodyTop;
            float ch = 0f;
            foreach (var c in _choices) ch += c.RowHeight + 4f;
            if (_pinnedCancel != null) ch += _pinnedCancel.RowHeight + 4f;
            // 299r5 (R4-71: kronika 1 z 4 wyborow, sukcesja bez wyborow - glowny wybor pod zgieciem): w B wybory przypiete nad pasem przyciskow, gdy
            // tresci zostaje min. 120 j. (tabela przewija sie nad nimi); poza B jak dotad (45% miejsca)
            if (!second) _choicesFixed = (_choices.Count > 0 || _pinnedCancel != null) && (_b ? ch <= avail - 120f : ch <= avail * 0.45f);
            // 623s3 (zdjecie at-623r karta5-decyzja-ziemia-lista: wiersze decyzji w tresci, "Not now" pod dolem przewijania - karta bez widocznego wyjscia):
            // karta bez przyciskow, wiersze decyzji w tresci - wybor Esc (anuluj) staje jako przycisk na dole karty; reszta wierszy zostaje w tresci
            var cancel = CancelButton;
            bool pin = !_choicesFixed && nb == 0 && cancel != null && (ReferenceEquals(cancel, _pinnedCancel) || _choices.Contains(cancel)) && _choices.Count + (_pinnedCancel != null ? 1 : 0) > 1;
            if (second) pin = _pinnedCancel != null;
            if (pin && _pinnedCancel == null) { _choices.Remove(cancel); _pinnedCancel = cancel; _row1.Add(cancel); cancel.SetB(_b, 2); OnPropertyChanged("HasChoices"); }
            else if (!pin && _pinnedCancel != null) { _row1.Remove(_pinnedCancel); _choices.Add(_pinnedCancel); _pinnedCancel.SetB(_b, 0); _pinnedCancel = null; OnPropertyChanged("HasChoices"); }
            if (_pinnedCancel != null)
            {
                _btnH = !_b && Card5.Lines(_pinnedCancel.Text, 176f, 20f) > 1 ? 52f : 40f;
                _pinnedCancel.SetBarHeight(_btnH);
                bt = bottom - _btnH;
                _row1Top = bt; _row2Top = bt + _btnH + 6f;
                low = bt - 10f;
                avail = low - _bodyTop;
            }
            if (_choicesFixed) { _choicesTop = low - ch; low = _choicesTop - 8f; }
            int fl = _footer.Length > 0 ? Card5.Lines(_footer, FooterW, 18f) : 0;
            float fh = fl * 22f + 6f;
            if (!second) _footerFixed = fl > 0 && fl <= 3 && low - fh - _bodyTop >= 160f;
            if (_footerFixed) { _footerH = fh; _footerTop = low - fh; low = _footerTop - 6f; }
            else { _footerH = 0f; _footerTop = low; }
            _bodyH = Math.Max(100f, low - _bodyTop);
        }

        [DataSourceProperty] public string ParchmentSprite { get { return _sprite; } }
        [DataSourceProperty] public bool ShowBanner { get { return Banner != null; } }
        /// <summary>299r3 (R2-63): w B jeden herb - w kartuszu nad tytulem (decyzja: herb drugiej strony, inaczej herb z kontekstu); maly herb w rogu znika.</summary>
        [DataSourceProperty] public BannerImageIdentifierVM Banner { get { return _b && _other != null ? _other : _banner; } }
        [DataSourceProperty] public bool IsB { get { return _b; } }
        [DataSourceProperty] public bool NotB { get { return !_b; } }
        /// <summary>299r3: oprawa herbu (crest_mount 84 x 101 j.) 22 j. od gory karty - 18 j. nad tytulem; herb 55 x 67 w polu tarczy.</summary>
        [DataSourceProperty] public float CrestTop { get { return 22f; } }
        [DataSourceProperty] public bool ShowCrest { get { return _b && (Banner != null || _emblem != null); } }
        /// <summary>299r5 (R4-67): herb jednolity (bez godla) w kartuszu - inicjal rodu w mosiadzu na polu herbu (nie "pusty proporzec").</summary>
        [DataSourceProperty] public string CrestInitial { get { var b = Banner; return _b && b != null ? CardDress299.InitialFor(b.Id) : ""; } }
        [DataSourceProperty] public bool ShowCrestInitial { get { return CrestInitial.Length > 0; } }
        [DataSourceProperty] public float BannerW { get { return _b ? 55f : 66f; } }
        [DataSourceProperty] public float BannerH { get { return _b ? 67f : 80f; } }
        [DataSourceProperty] public float DividerTop { get { return 210f; } }
        [DataSourceProperty] public string Title { get { return _titleShown; } }
        [DataSourceProperty] public bool TitleL { get { return _titleSize == 30; } }
        [DataSourceProperty] public bool TitleM { get { return _titleSize == 24; } }
        [DataSourceProperty] public bool TitleS { get { return _titleSize == 20; } }
        [DataSourceProperty] public string Subtitle { get { return _subShown; } }
        /// <summary>623s3: pismo podtytulu 18 / 16 / 14 (FitHead).</summary>
        [DataSourceProperty] public bool SubL { get { return _subSize == 18; } }
        [DataSourceProperty] public bool SubM { get { return _subSize == 16; } }
        [DataSourceProperty] public bool SubS { get { return _subSize == 14; } }
        /// <summary>623o: pelny tytul / podtytul, gdy w naglowku skrocony (pierwsza linia przewijanej tresci).</summary>
        [DataSourceProperty] public string HeadExtra { get { return _headExtra; } }
        [DataSourceProperty] public bool HasHeadExtra { get { return _headExtra.Length > 0; } }
        [DataSourceProperty] public string Intro { get { return _intro; } }
        [DataSourceProperty] public bool HasIntro { get { return _intro.Trim().Length >= 3; } }   // 299r5 (R4-74): '.' jako opis - ukryty
        [DataSourceProperty] public string Footer { get { return _footer; } }
        [DataSourceProperty] public bool HasFooter { get { return _footer.Length > 0; } }
        [DataSourceProperty] public bool HasTabs { get { return _tabs.Count > 0; } }

        // 623o: polozenia waskiej karty (jednostki ekranu 1080 wysokosci; szerokosci stale w prefabie: karta 500, tresc 416 od x 46)
        [DataSourceProperty] public float CardH { get { return _h; } }
        [DataSourceProperty] public float CardY { get { return _y; } }
        [DataSourceProperty] public float BannerTop { get { return _b ? 44f : 50f * Fh; } }
        [DataSourceProperty] public float OtherTop { get { return 86f * Fh; } }
        [DataSourceProperty] public float TitleTop { get { return 140f * Fh; } }
        [DataSourceProperty] public float SubTop { get { return 182f * Fh; } }
        [DataSourceProperty] public float TabsTop { get { return 222f * Fh; } }
        /// <summary>Gora przewijanej tresci: pod ozdobnikiem tekstury (226f); z zakladkami nizej o rzedy zakladek.</summary>
        [DataSourceProperty] public float BodyTop { get { return _bodyTop; } }
        /// <summary>Wysokosc tresci: do stopki / przypietych wierszy decyzji / przyciskow (dol tresci pergaminu 792f - nad dolnymi wezlami).</summary>
        [DataSourceProperty] public float BodyHeight { get { return _bodyH; } }
        [DataSourceProperty] public float FooterTop { get { return _footerTop; } }
        [DataSourceProperty] public float FooterHeight { get { return _footerH; } }
        [DataSourceProperty] public bool FooterFixed { get { return _footerFixed && _footer.Length > 0; } }
        [DataSourceProperty] public bool FooterInBody { get { return !_footerFixed && _footer.Length > 0; } }
        [DataSourceProperty] public float ChoicesTop { get { return _choicesTop; } }
        [DataSourceProperty] public bool ChoicesFixed { get { return _choicesFixed && _choices.Count > 0; } }
        [DataSourceProperty] public bool ChoicesInBody { get { return !_choicesFixed && _choices.Count > 0; } }
        [DataSourceProperty] public float Row1Top { get { return _row1Top; } }
        [DataSourceProperty] public float Row2Top { get { return _row2Top; } }
        [DataSourceProperty] public float ButtonHeight { get { return _btnH; } }
        [DataSourceProperty] public bool HasRow1 { get { return _row1.Count > 0; } }
        [DataSourceProperty] public bool HasRow2 { get { return _row2.Count > 0; } }
        [DataSourceProperty] public MBBindingList<Card5ButtonVM> ButtonsRow1 { get { return _row1; } }
        [DataSourceProperty] public MBBindingList<Card5ButtonVM> ButtonsRow2 { get { return _row2; } }
        [DataSourceProperty] public MBBindingList<Card5TabRowVM> TabRows { get { return _tabRows; } }

        [DataSourceProperty] public MBBindingList<Card5SectionVM> Sections { get { return _sections; } }
        [DataSourceProperty] public MBBindingList<Card5TabVM> Tabs { get { return _tabs; } }
        [DataSourceProperty] public MBBindingList<Card5ButtonVM> Buttons { get { return _buttons; } }
        [DataSourceProperty] public MBBindingList<Card5ButtonVM> Choices { get { return _choices; } }
        [DataSourceProperty] public bool HasChoices { get { return _choices.Count > 0; } }
        [DataSourceProperty] public string Body { get { return _body; } }
        [DataSourceProperty] public bool HasBody { get { return _body.Trim().Length >= 3; } }   // 299r5 (R4-74): '.' jako opis - ukryty
        [DataSourceProperty] public MBBindingList<Card5ItemVM> Items { get { return _items; } }
        [DataSourceProperty] public bool HasItems { get { return _items.Count > 0; } }
        [DataSourceProperty] public MBBindingList<Card5RowVM> Facts { get { return _facts; } }
        [DataSourceProperty] public bool HasFacts { get { return _facts.Count > 0; } }
        [DataSourceProperty] public bool ShowOther { get { return _other != null && !_b; } }
        [DataSourceProperty] public BannerImageIdentifierVM OtherBanner { get { return _other; } }
        [DataSourceProperty] public string OtherName { get { return _otherName; } }
        [DataSourceProperty] public bool ShowOtherName { get { return _other != null && _otherName.Length > 0; } }

        public override void OnFinalize()
        {
            base.OnFinalize();
            foreach (var s in _sections) { try { s.OnFinalize(); } catch { } }
            foreach (var b in _buttons) { try { b.Changed = null; b.OnFinalize(); } catch { } }
            foreach (var b in _choices) { try { b.Changed = null; b.OnFinalize(); } catch { } }
            if (_pinnedCancel != null) { try { _pinnedCancel.Changed = null; _pinnedCancel.OnFinalize(); } catch { } _pinnedCancel = null; }   // Recenzja 623s3: przypiety wybor Esc
            foreach (var it in _items) { try { it.OnFinalize(); } catch { } }
            foreach (var f in _facts) { try { f.OnFinalize(); } catch { } }
            try { if (_other != null) _other.OnFinalize(); } catch { }
            _other = null;
            foreach (var t in _tabs) { try { t.OnFinalize(); } catch { } }
            foreach (var r in _tabRows) { try { r.OnFinalize(); } catch { } }
            try { if (_banner != null) _banner.OnFinalize(); } catch { }
            _banner = null;
        }
    }
}
