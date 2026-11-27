using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 624k - EKRAN KROLESTWA (GauntletKingdomScreen / NavalKingdomManagementVM, film KingdomManagement) w stylu 623 (plan 624 pkt 3.5).
    /// Tylko zmiany w czasie dzialania z zapisem (Scr624Ctx) - Id i rodzice widzetow gry nietkniete, wstawki BK (BannerKingsButton/BannerKingsPanel),
    /// Diplomacy (Factions, ClansPanel, DiplomacyPanelCustom), ROT (StorylineWars, Send Raven) i NavalDLC zostaja; obce elementy rozpoznawane po Id,
    /// typie i NAZWIE PEDZLA GRY, nigdy po pozycji. Pedzle fabryki (Kingdom.*, Header.Tab.*, ButtonBrush2) nietkniete - wlasne klony w widzetach.
    /// Uklad:
    ///  - tlo ekranu: przygaszony len (Backdrop bez pasa 150 j.), gora (TopPanel 196 j., kingdom_top_header) - arras z Bayeux jako nasze tlo w TopPanel
    ///    (jedzie z animacja wejscia); nazwa krolestwa na kartuszu (tabbar_long schowany), przywodca w portrait_slot, Leave Kingdom - pieczec czerwona,
    ///    Storyline Wars (ROT, wstawka Append za KingdomNamePanel) i inne obce przyciski w TopPanel - tabliczka pergaminu; zakladki (wszystkie dzieci KingdomTabControlListPanel, takze
    ///    Factions i BannerKings) - proporce tab_*, napis atramentem;
    ///  - panele zakladek (ClansPanel, FiefsPanel, PoliciesPanel, ArmiesPanel, DiplomacyPanel, BannerKingsPanel - widoczny): arkusz pergaminu (sheet) na
    ///    calym obszarze tresci, ilustracje background_illustration_* schowane, ramka listy Frame1Brush przezroczysta, naglowki sortowania i zwijania
    ///    (Kingdom.*.Sort.*, Policy.Toggle, header_policies, scroll_header) - pas sort_bar, wiersze Kingdom.*.Tuple - row_light/row_alt/row_hover/row_sel
    ///    (wojna - wiersz z czerwonym odcieniem), ButtonBrush2 (Propose, Manage, Disband, Send Raven, przyciski Diplomacy/BK) - btn_parch_*,
    ///    GradientDivider_9 - divider_ink, ciemne podklady BlankWhiteSquare (#000000xx) - lekki wash atramentu, jasne napisy - atrament (InkPass);
    ///  - Done - pieczec zielona; miejsce nad paskiem: baza (panele + Done nad linia), tu tylko kontrola przyciskow akcji (CheckClear).
    /// Przyciski akcji (ActionButtonsContainer lenn, ActionButtons polityk) ZOSTAJA na dole prawej czesci: od 624a panel liczb paska jest na pelnych
    /// ekranach schowany, a dol paneli stoi na linii (baza) - przeniesienie pod tytul nachodziloby na wlasciciela/obraz/statystyki lenna.
    /// Popupy (KingdomDecision, GiftFief, RebelFactions, GrantFief) bez zmian - tla tylko w panelach zakladek, nigdy w korzeniu.
    /// </summary>
    internal static partial class ScreenSkin624
    {
        private static readonly string[] KdPanelIds = { "ClansPanel", "FiefsPanel", "PoliciesPanel", "ArmiesPanel", "DiplomacyPanel", "BannerKingsPanel" };
        private static readonly string[] KdListIds = { "ClanList", "SettlementList", "ArmiesList", "ActivePoliciesList", "OtherPoliciesList", "PlayerWarsList", "OtherWarsList", "WarsList" };
        private static readonly Widget[] _kdPanels = new Widget[6];
        private static int _kdVisMask = -1;
        private static Scr624Ctx _kdCtx;                                   // ctx przegladu (dla delegatow bez alokacji)
        private static readonly Func<Widget, bool> _kdExcept = KdExcept;
        private static readonly Action<Scr624Ctx, Widget, int> _kdRow = KdRow;
        private static readonly Color KdWash = new Color(0.169f, 0.114f, 0.071f, 0.10f);   // atrament #2B1D12 z alfa 0,10 - zamiast ciemnych podkladow
        private static readonly Color KdWarTint = Color.ConvertStringToColor("#F0CDBFFF");  // wiersz wojny - lekki czerwony odcien pergaminu

        // ramka listy BrushListPanel (Frame1Brush) - nie BrushWidget: wlasny klon w BrushListPanel._clonedBrush z lokalnym zapisem (przywracany w Forget)
        private static FieldInfo _kdBlpField;
        private static bool _kdBlpTried;
        private static readonly List<KeyValuePair<BrushListPanel, Brush[]>> _kdBlp = new List<KeyValuePair<BrushListPanel, Brush[]>>();

        static partial void ApplyKingdom624(Scr624Ctx c)
        {
            var a = c.A;
            var root = c.Root;
            if (a == null || root == null) return;
            _kdCtx = c;
            try
            {
                KdTop(c, a, root);
                KdDone(c, a, root);
                int mask = 0;
                for (int i = 0; i < KdPanelIds.Length; i++)
                {
                    var p = c.FindById(root, KdPanelIds[i]);
                    _kdPanels[i] = p;
                    if (p == null || !p.IsVisible) continue;
                    mask |= 1 << i;
                    KdPanel(c, a, p, KdPanelIds[i]);
                }
                _kdVisMask = mask;
            }
            finally { _kdCtx = null; }
        }

        static partial void RoomKingdom624(Scr624Ctx c)
        {
            // baza podnosi panele i Done; tu kontrola przyciskow akcji widocznego panelu (zostaja na dole prawej czesci - patrz opis klasy)
            var root = c.Root;
            if (root == null) return;
            KdDoneRoom(c, root);
            for (int i = 0; i < KdPanelIds.Length; i++)
            {
                var p = c.FindById(root, KdPanelIds[i]);
                if (p == null || !p.IsVisible) continue;
                // 299r3 (R2-34): lenna w ukladzie makiety B (dwie kolumny, sekcje, propozycja i wlasciciel w prawej kolumnie) - wtedy bez
                // dawnego dopasowania obrazu/propozycji (KdFiefsText/KdFiefsFit/KdActionsInset lenn)
                bool fiefsB = false;
                // recenzja r3 pkt 1: o trybie B decyduje grafika (krolestwo/name_plate + rule), nie wynik ukladu - przed koncem animacji wejscia
                // stary uklad (KdActionsInset/KdFiefsText/KdFiefsFit) nie rusza, bo jego zapisy zostawaly pod ukladem B (skok po intro);
                // po intro stary uklad tylko, gdy KdFiefsB odrzuci prefab (inny uklad gry)
                if (i == 1)
                {
                    KdFiefsBind(c, p);
                    bool wantB = c.Skin && KdS(c, "name_plate") != null && KdS(c, "rule") != null;
                    fiefsB = wantB && (!c.IntroDone || !Geom624.Ok || KdFiefsB(c, p));
                    _kdFfB = fiefsB;
                }
                if (c.Skin && !fiefsB) KdActionsInset(c, p, KdPanelIds[i]);   // 299r1: przyciski akcji i koszty nad rama arkusza (Propose/508, Disband, Make Peace)
                if (i == 1 && !fiefsB) { if (c.Skin) KdFiefsText(c, p); KdFiefsFit(c); }
                if (c.Skin) KdRoomB(c, p, KdPanelIds[i]);
                var ab = c.FindById(p, "ActionButtonsContainer");
                if (ab != null && ab.IsVisible) c.WatchClear(KdPanelIds[i] + "/ActionButtonsContainer", ab);
                ab = c.FindById(p, "ActionButtons");
                if (ab != null && ab.IsVisible) c.WatchClear(KdPanelIds[i] + "/ActionButtons", ab);
            }
        }

        private static bool _kdDoneLogged;
        private const float KdInset = 34f;   // 299r1: j. od dolu panelu do dolu bloku akcji - rama arkusza (ok. 16 j.) + 16 j. odstepu (siatka 8 j.)
        // 299r2 (kryt-r1 E2: koszt 509 ok. 15 j. od linii ramy) - tylko Lenna: rama (ok. 16 j.) + 24 j. odstepu + 8 j. zapasu na dol glifow.
        // Recenzja r2 pkt 4: 48 dla wszystkich zakladek podnosilo blok akcji Armii/Dyplomacji o kolejne 14 j. bez zmniejszania siatek - inne 34 jak w r1.
        private const float KdInsetFiefs = 48f;
        private static readonly List<Widget> _kdIns = new List<Widget>();
        private static readonly HashSet<string> _kdInsLogged = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>299r1 (krytyka C1 E2/E13): bloki akcji przy dolnej krawedzi panelu zakladki (Fiefs: tekst propozycji + Propose + koszt 508,
        /// Armies: Disband/Manage, Diplomacy: Make Peace i koszt, Clans, Policies) leza w grze na samym dole panelu - na arkuszu B koszt i opis wypadaly
        /// NA dolnej linii ramy. Kazdy widzet panelu z VerticalAlignment=Bottom, wysokoscia z dzieci, z przyciskiem w srodku, ktorego rodzic konczy sie
        /// na dole panelu (nie w ListPanel - tam margines nic nie przesuwa) - MarginBottom = max(gra, KdInset + PositionYOffset). Siatka/lista
        /// przewijana o stalej wysokosci nad takim blokiem (Armies: portrety partii pod "Force this army...") - nizsza o zachodzenie + 16 j.
        /// (z pomiaru poprzedniego ukladu, histereza 4 j., nie nizej niz polowa gry). Wartosci gry z zapisu (Off/zamkniecie).</summary>
        private static void KdActionsInset(Scr624Ctx c, Widget p, string id)
        {
            if (!Geom624.Ok || !c.IntroDone) return;
            float ph = Geom624.SizeY(p);
            if (ph < 1f) return;
            float k = c.K, pb = Geom624.PosY(p) + ph;
            _kdIns.Clear();
            var all = c.All(p);
            for (int i = 0; i < all.Count; i++) _kdIns.Add(all[i]);
            float blockTop = float.MaxValue, blockL = float.MaxValue, blockR = float.MinValue;
            for (int i = 1; i < _kdIns.Count; i++)
            {
                var w = _kdIns[i];
                if (w.VerticalAlignment != VerticalAlignment.Bottom || w.HeightSizePolicy != SizePolicy.CoverChildren || !w.IsVisible) continue;
                var par = w.ParentWidget;
                if (par == null || par is ListPanel || !KdHasButton(w)) continue;
                float parH = Geom624.SizeY(par);
                if (parH < 1f || Math.Abs(Geom624.PosY(par) + parH - pb) > 3f) continue;
                float mb0 = c.Orig(w, F624.MB);
                float want = Math.Max(mb0, (id == "FiefsPanel" ? KdInsetFiefs : KdInset) + w.PositionYOffset);
                c.Put(w, F624.MB, want);
                float h = Geom624.SizeY(w);
                if (h >= 1f)
                {
                    blockTop = Math.Min(blockTop, pb - (want - w.PositionYOffset) / k - h);   // px; gora bloku po podniesieniu
                    float bx = Geom624.PosX(w), bw = Geom624.SizeX(w);
                    if (bw >= 1f) { blockL = Math.Min(blockL, bx); blockR = Math.Max(blockR, bx + bw); }
                }
                if (want > mb0 && _kdInsLogged.Add(id))
                    Log.Info(P + "krolestwo: " + id + " - blok akcji " + (want - mb0).ToString("0") + " j. wyzej, nad rama arkusza (299r1).");
            }
            if (blockTop < float.MaxValue)
            {
                for (int i = 1; i < _kdIns.Count; i++)
                {
                    var sp = _kdIns[i];
                    if (!sp.IsVisible || sp.HeightSizePolicy != SizePolicy.Fixed || !Scr624Ctx.IsType(sp.GetType(), "ScrollablePanel")) continue;
                    float sh = Geom624.SizeY(sp);
                    if (sh < 1f) continue;
                    // recenzja 299r1: tylko lista, ktora nad blokiem akcji lezy takze w POZIOMIE (panel BK/Diplomacy obok bloku - bez zmian)
                    float sx = Geom624.PosX(sp), sw = Geom624.SizeX(sp);
                    if (blockR <= blockL || sw < 1f || sx >= blockR - 1f || sx + sw <= blockL + 1f) continue;
                    float h0 = c.Orig(sp, F624.SH);
                    float over = (Geom624.PosY(sp) + sh - blockTop) * k + 16f;   // j.; dodatnie - siatka siega bloku akcji
                    float want = (float)Math.Floor(Math.Max(h0 * 0.5f, Math.Min(h0, sp.SuggestedHeight - over)));
                    want = KdSnapRows(c, sp, want);   // 299r3 (R2-36): siatka partii armii - pelne wiersze
                    if (Math.Abs(want - sp.SuggestedHeight) <= 4f) continue;
                    c.Put(sp, F624.SH, want);
                }
            }
            _kdIns.Clear();
        }

        private static bool _kdFtLogged;
        private const float KdNameDrop = 32f;    // j.; nazwa lenna nizej o tyle (gra: PositionYOffset -40 nad rzedem obrazu) - 16 j. pod linia ramy arkusza
        private const float KdPropMaxW = 820f;   // j.; najszerszy tekst propozycji (gra 550 - "(Low support)" spadalo do 2. linii)

        /// <summary>299r2 (kryt-r1 E2): Lenna na arkuszu B - (1) nazwa lenna (Kingdom.TitleMedium.Text, PositionYOffset -40 w prefabie FiefsPanel) lezala
        /// NA gornej linii ramy arkusza: 32 j. nizej (nad obrazem zostaje ok. 8 j.); (2) tekst propozycji (TextWidget 550 j. w ActionButtonsContainer)
        /// lamal sie na 2 linie z urwanym "(Low support)": szerzej - do szerokosci prawej czesci minus 2 x 64 j., najwyzej 820 j., nie wezej niz gra.
        /// Wartosci gry z zapisu (Off/zamkniecie).</summary>
        private static void KdFiefsText(Scr624Ctx c, Widget p)
        {
            var name = c.FindByBrush(p, "Kingdom.TitleMedium.Text");
            if (name != null && name.IsVisible)
            {
                float y0 = c.Orig(name, F624.PY);
                if (y0 < -20f) c.Put(name, F624.PY, y0 + KdNameDrop);
            }
            var ab = _kdFfAb;
            if (ab == null || !Geom624.Ok) return;
            Widget txt = null;
            for (int i = 0; i < ab.ChildCount && txt == null; i++)
            {
                var ch = ab.GetChild(i);
                if (ch is TextWidget && ch.WidthSizePolicy == SizePolicy.Fixed && !Scr624Ctx.IsOurs(ch)) txt = ch;
            }
            if (txt == null) return;
            var right = ab.ParentWidget != null ? ab.ParentWidget.ParentWidget : null;   // ListPanel bloku -> prawa czesc panelu
            float rw = right != null ? Geom624.SizeX(right) * c.K : 0f;
            if (rw < 1f) return;
            float w0 = c.Orig(txt, F624.SW);
            float want = (float)Math.Floor(Math.Max(w0, Math.Min(KdPropMaxW, rw - 128f)));
            if (Math.Abs(want - txt.SuggestedWidth) > 2f) c.Put(txt, F624.SW, want);
            if (!_kdFtLogged && want > w0)
            {
                _kdFtLogged = true;
                Log.Info(P + "krolestwo: lenna - tekst propozycji " + want.ToString("0") + " j. (gra " + w0.ToString("0") + "), nazwa lenna " + KdNameDrop.ToString("0") + " j. nizej - pod rama arkusza (299r2).");
            }
        }

        private static bool KdHasButton(Widget w)
        {
            for (int i = 0; i < w.ChildCount; i++)
            {
                var ch = w.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (ch is ButtonWidget || KdHasButton(ch)) return true;
            }
            return false;
        }
        private const float KdGap = 8f;   // odstep Done od paska i podpisow wsi od przyciskow lenna (j.)

        /// <summary>624y: Done (Standard.DialogCloseButtons, srodek dolu) w MIEJSCU GRY, gdy w poziomie miesci sie miedzy lewa nawigacja a prawym
        /// panelem paska (jak u Jeffa w grze: Done pod panelami, miedzy paskami) - baza podnosila go na linie + 6, a panele zakladek tez stoja na linii,
        /// wiec Done lezal NA tresci (dyplomacja: Make Peace i koszt, klany: Donate/Grant Fief, armie: dolny rzad siatki, BK: wiersze WAR FATIGUE...).
        /// Gdy pasek siega pod Done (waski ekran) - Done zostaje nad linia (baza), a panele koncza sie nad Done (tresc krotsza, nie zaslonieta).</summary>
        private static void KdDoneRoom(Scr624Ctx c, Widget root)
        {
            var close = FindCloseButtons(c, root);
            if (close == null || !Geom624.Ok || !c.ParentAtBottom(close)) return;
            var done = c.FindByBrush(root, "Standard.DialogCloseButtons.DoneButton") ?? close;
            float x0 = Geom624.PosX(done), x1 = x0 + Geom624.SizeX(done);
            if (x1 - x0 < 1f) return;   // jeszcze bez ukladu
            float k = c.K, gap = KdGap / k;   // px
            float lt, rt, lr, rl, h;
            bool bars = MapBarSkin623.BarRects624(out lt, out rt, out lr, out rl, out h);
            bool leftOk = !bars || lt <= 0f || x0 >= lr + gap;
            bool rightOk = !bars || rt <= 0f || rl <= 0f || x1 <= rl - gap;
            if (leftOk && rightOk)
            {
                c.Put(close, F624.MB, c.Orig(close, F624.MB));   // wartosc gry (baza dala linie + 6)
                c.Unwatch(close);                                 // pod linia, ale obok paska - nie kolizja
                if (!_kdDoneLogged)
                {
                    _kdDoneLogged = true;
                    Log.Info(P + "krolestwo: Done w miejscu gry - miedzy paskami (Done x " + (x0 * k).ToString("0") + "-" + (x1 * k).ToString("0") + " j., lewy pasek do "
                             + (bars && lt > 0f ? (lr * k).ToString("0") : "-") + ", prawy od " + (bars && rt > 0f && rl > 0f ? (rl * k).ToString("0") : "-") + "), panele na linii (624y).");
                }
                return;
            }
            float dh = Geom624.SizeY(close) * k;
            if (dh < 1f) return;
            for (int i = 0; i < KdPanelIds.Length; i++)
            {
                var p = c.FindById(root, KdPanelIds[i]);
                if (p != null && p.IsVisible && c.ParentAtBottom(p)) c.RoomAbove(KdPanelIds[i], p, 6f + dh + 4f);   // Done na linii + 6, panel nad nim
            }
            if (!_kdDoneLogged) { _kdDoneLogged = true; Log.Info(P + "krolestwo: Done nad linia (pasek pod Done), panele nad Done o " + (dh + 10f).ToString("0") + " j. (624y)."); }
        }

        // 289: widzety lenna (FiefsPanel) do dopasowania CO KLATKE - wiazane w kazdym przegladzie (RoomKingdom624), czyszczone w Forget
        private static Widget _kdFfPanel, _kdFfImg, _kdFfGrid, _kdFfAb, _kdFfStats;
        private static bool _kdFfLogged, _kdFfShortLogged;
        private const float KdFfHyst = 4f;   // j.; mniejsze roznice obrazu osady pomijane - uklad nie drga miedzy lennami

        private static void KdFiefsBind(Scr624Ctx c, Widget p)
        {
            _kdFfPanel = p;
            _kdFfImg = c.FindById(p, "SettlementButton");
            _kdFfGrid = c.FindById(p, "VillagesGridWidget");
            _kdFfAb = c.FindById(p, "ActionButtonsContainer");
            _kdFfStats = c.FindById(p, "StatsList");
        }

        /// <summary>289 (zamiast 624y): Lenna - podpisy wsi zawsze NAD tekstem propozycji (ActionButtonsContainer), z zapasem na 2 linie podpisu.
        /// Uklad gry (SandBox FiefsPanel.xml): tresc to ListPanel od gory (nazwa, rzad wlasciciel / obraz SettlementButton 212x400 / StatsList,
        /// Villages, VillagesGridWidget z kaflami 120 j.), a podpis wsi (RichTextWidget, PositionYOffset 115, pedzel Kingdom.Fiefs.Village.Name.Text 24)
        /// wisi POD kaflem, poza wysokoscia siatki; propozycja stoi przy dole panelu. Panel na linii (106 j. zamiast 75 j. gry) - brak miejsca.
        /// Dlaczego 624y nie dzialalo: dopasowanie bylo tylko w przegladzie (co 0,5 s, po animacji wejscia), a w tym samym przegladzie baza dopiero
        /// podnosi panel - pomiar szedl z ukladu SPRZED podniesienia (propozycja 31 j. nizej), wiec obraz zostawal prawie 400 j.; poprawka przychodzila
        /// w nastepnym przegladzie (zdjecie at-623z6 "krolestwo": podpisy na tekscie, zdjecie "krolestwo-lenna" pozniej: dobrze), a po wyborze innego
        /// lenna z dluzszymi nazwami wsi znowu do 0,5 s nakladania. Do tego obraz zalezal od liczby linii podpisow (inna wysokosc w kazdym lennie).
        /// Teraz: co klatke (TickKingdom624) z pomiaru OSTATNIEGO ukladu - obraz liczony od zmierzonej wysokosci obrazu w tym samym ukladzie co pozycje
        /// (nie od SuggestedHeight - uklad sprzed klatki nie daje przestrzalu); podpis liczony jako co najmniej 2 linie pisma (wysokosc linii z czcionki
        /// pedzla, jak Text.LineHeight gry: Base / Size x FontSize), wiec obraz ma te sama wysokosc w kazdym lennie ze wsiami. Lenno bez wsi - obraz bez zmian.
        /// Nie nizej niz lista statystyk obok (nizszy obraz nie skraca rzedu) i pol obrazu gry; histereza 4 j. Wartosci gry z zapisu.</summary>
        private static void KdFiefsFit(Scr624Ctx c)
        {
            var img = _kdFfImg;
            var grid = _kdFfGrid;
            var ab = _kdFfAb;
            if (img == null || grid == null || ab == null || !Geom624.Ok) return;
            if (img.HeightSizePolicy != SizePolicy.Fixed || img.WidthSizePolicy != SizePolicy.Fixed) return;
            if (!img.IsVisible || !ab.IsVisible || !grid.IsVisible) return;
            float h0 = c.Orig(img, F624.SH), w0 = c.Orig(img, F624.SW);
            if (h0 < 100f) return;
            float k = c.K;
            float imgH = Geom624.SizeY(img) * k;                         // j.; obraz w tym samym ukladzie, z ktorego sa pozycje nizej
            if (imgH < 1f || Geom624.SizeY(ab) < 1f) return;            // jeszcze bez ukladu

            float bottom = -1f;                                          // px; najnizszy podpis wsi (co najmniej 2 linie)
            for (int i = 0; i < grid.ChildCount; i++)
            {
                var tile = grid.GetChild(i);
                if (tile == null || !tile.IsVisible) continue;
                if (Geom624.SizeY(tile) < 1f) return;                    // recenzja 289: nowe kafle (inne lenno) jeszcze bez ukladu - bez skoku obrazu na 400 j.
                float tb = Geom624.PosY(tile) + Geom624.SizeY(tile);
                if (tb > bottom) bottom = tb;
                for (int j = 0; j < tile.ChildCount; j++)
                {
                    var t = tile.GetChild(j);
                    if (t == null || !t.IsVisible || !(t is TextWidget || t is RichTextWidget)) continue;
                    if (Geom624.SizeY(t) < 1f) return;                   // podpis jeszcze bez ukladu (pozycja 0) - nastepna klatka
                    float th = Math.Max(Geom624.SizeY(t), 2f * KdLineH(t) / k);
                    float b = Geom624.PosY(t) + th;
                    if (b > bottom) bottom = b;
                }
            }
            if (bottom < 0f) return;                                     // lenno bez wsi - obraz zostaje (uklad nie skacze)

            float over = (bottom - Geom624.PosY(ab)) * k + KdGap;      // j.; dodatnie - podpisy (z zapasem) wchodza na tekst propozycji
            var stats = _kdFfStats;
            float min = Math.Max(h0 * 0.5f, stats != null && stats.IsVisible ? Geom624.SizeY(stats) * k - img.MarginTop : 0f);
            if (min > h0) min = h0;
            float want = (float)Math.Floor(Math.Min(h0, Math.Max(min, imgH - over)));
            if (over > 0.5f && want <= min + 0.5f && imgH <= min + 0.5f && !_kdFfShortLogged)
            {
                _kdFfShortLogged = true;
                Log.Info(P + "krolestwo: lenna - obraz osady juz najnizszy (" + min.ToString("0") + " j., lista statystyk), podpisy wsi dalej " + over.ToString("0") + " j. za nisko (289).");
            }
            float cur = img.SuggestedHeight;
            if (Math.Abs(want - cur) <= KdFfHyst && !(want == h0 && cur != h0)) return;   // histereza - uklad nie drga
            c.Put(img, F624.SH, want);
            c.Put(img, F624.SW, (float)Math.Floor(w0 * want / h0));
            if (!_kdFfLogged && want < h0)
            {
                _kdFfLogged = true;
                Log.Info(P + "krolestwo: lenna - obraz osady " + want.ToString("0") + " j. (gra " + h0.ToString("0") + "), podpisy wsi z zapasem 2 linii " + KdGap.ToString("0")
                         + " j. nad tekstem propozycji, dopasowanie co klatke (289).");
            }
        }

        /// <summary>Wysokosc linii pisma napisu w j. - jak Text.LineHeight gry: (Font.Base / Font.Size) x FontSize pedzla; bez czcionki 1,2 x FontSize.</summary>
        private static float KdLineH(Widget t)
        {
            var bw = t as BrushWidget;
            var br = bw != null ? bw.ReadOnlyBrush : null;
            if (br == null || br.FontSize <= 0) return 0f;
            var f = br.Font;
            float r = f != null && f.Size > 0 && f.Base > 0 ? (float)f.Base / f.Size : 1.2f;
            return br.FontSize * Math.Max(1f, Math.Min(1.6f, r));
        }

        static partial void TickKingdom624(Scr624Ctx c)
        {
            // 289: lenna - podpisy wsi nad propozycja co klatke (takze bez wygladu, jak RoomKingdom624; po animacji wejscia - wtedy baza podnosi panel)
            if (_kdFfPanel != null && _kdFfPanel.IsVisible && c.Room && c.IntroDone && !_kdFfB) KdFiefsFit(c);   // recenzja 289: tylko z kluczem miejsca (jak RoomKingdom624)
            if (c.SkinApplied) KdTickB(c);   // 299r3: grawer herbu za wybranym lennem/klanem, nazwa osady
            // zmiana zakladki (widocznosc paneli) - przeglad w nastepnej klatce (styl nowego panelu bez czekania 0,5 s); bez alokacji
            if (!c.SkinApplied || _kdVisMask < 0) return;
            int mask = 0;
            for (int i = 0; i < _kdPanels.Length; i++) { var p = _kdPanels[i]; if (p != null && p.IsVisible) mask |= 1 << i; }
            if (mask != _kdVisMask) { _kdVisMask = mask; c.Resweep = true; }
        }

        static partial void ForgetKingdom624(Scr624Ctx c)
        {
            for (int i = 0; i < _kdPanels.Length; i++) _kdPanels[i] = null;
            _kdVisMask = -1;
            _kdCtx = null;
            _kdDoneLogged = false;
            _kdInsLogged.Clear();
            _kdFfPanel = _kdFfImg = _kdFfGrid = _kdFfAb = _kdFfStats = null;
            _kdFfLogged = _kdFfShortLogged = _kdFtLogged = false;
            KdForgetB();
            KdRestoreFrames();
        }

        // ------------------------------------------------------------ 299r1: komunikat UIExtenderEx o DiplomacyPanel

        private static bool _uxTried;
        private static int _uxHidden;

        /// <summary>299r1 (krytyka A1 A2, C1 A4): przy kazdym otwarciu Krolestwa UIExtenderEx pisal na ekranie czerwone "UIExtenderEx: Failed to apply
        /// extension to DiplomacyPanel: node at descendant::Widget[1]/.../ListPanel[1]/Children not found." - latka XML innego modu (Diplomacy/ROT)
        /// celuje w wezel, ktorego w prefabie DiplomacyPanel tej wersji gry nie ma; zakladka dziala bez niej. Prefiks na
        /// Bannerlord.UIExtenderEx.Utils.MessageUtils.DisplayUserError (kazda zaladowana kopia UIExtenderEx): TYLKO ten komunikat (poczatek
        /// "Failed to apply extension to DiplomacyPanel") idzie do naszego logu zamiast na ekran; wszystkie inne bledy i ostrzezenia UIExtenderEx
        /// bez zmian. Brak typu/metody (inna wersja UIExtenderEx) - log raz, komunikat jak dotad.</summary>
        private static void UiExtQuiet()
        {
            _uxTried = true;
            try
            {
                var h = new HarmonyLib.Harmony("com.jeff.armoury.ux299r1");
                int n = 0;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type t;
                    try { t = asm.GetType("Bannerlord.UIExtenderEx.Utils.MessageUtils", false); } catch { continue; }
                    if (t == null) continue;
                    var m = t.GetMethod("DisplayUserError", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(string), typeof(object[]) }, null);
                    if (m == null) continue;
                    h.Patch(m, prefix: new HarmonyLib.HarmonyMethod(typeof(ScreenSkin624), nameof(UiExtErrPre)));
                    n++;
                }
                Log.Info(P + (n > 0 ? "UIExtenderEx: komunikat o DiplomacyPanel tylko do logu (kopii UIExtenderEx: " + n + ", 299r1)."
                                    : "UIExtenderEx: brak MessageUtils.DisplayUserError - komunikat o DiplomacyPanel jak dotad (299r1)."));
            }
            catch (Exception e) { Log.Error("ScreenSkin624.UiExtQuiet", e); }
        }

        private static bool UiExtErrPre(string text)
        {
            if (text == null || !text.StartsWith("Failed to apply extension to DiplomacyPanel", StringComparison.Ordinal)) return true;
            if (_uxHidden++ < 3) Log.Info(P + "UIExtenderEx (ukryte na ekranie): " + text);
            return false;
        }

        // ------------------------------------------------------------ gora ekranu

        private static void KdTop(Scr624Ctx c, ScreenSkinAssets624 a, Widget root)
        {
            var name = c.FindById(root, "KingdomNamePanel");
            var top = name != null ? name.ParentWidget : null;
            if (top == null) { c.Miss("TopPanel krolestwa (rodzic KingdomNamePanel)"); return; }
            var window = top.ParentWidget;
            if (window != null && !(window is ListPanel)) c.Backdrop(window, window.GetChildIndex(top), 0.85f, false);   // len pod TopPanel, po Standard.Background
            var ts = c.OrigSprite(top);
            if (ts != null && ts.Name != null && ts.Name.IndexOf("kingdom_top_header", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                c.PutSpr(top, null);
                c.InsertBg(top, "kd_top_arras", "top_arras", 0f, 0f, 0f, 8f);   // TopPanel 196 j., panele od 188 - arras do 188
            }
            else c.Miss("sprite kingdom_top_header w TopPanel");

            // nazwa krolestwa na kartuszu
            var ns = c.OrigSprite(name);
            if (ns != null && ns.Name != null && ns.Name.IndexOf("tabbar_long", StringComparison.OrdinalIgnoreCase) >= 0) c.PutSpr(name, null);
            var kn = c.FindById(name, "KingdomName");
            // 299r2 (recenzja pkt 1): pole tabliczki wysrodkowane na napisie (KingdomName z pomiaru), wysokosc 56 j. w PlateFix624; bez pomiaru - pole gry 2/82
            string cart = CartArt624(c);
            // 299r3 (kryt-r2 R2-34, makieta-B-krolestwo): tytul krolestwa na KARTUSZU B (mosiadz z woskowymi pieczeciami na koncach), nie na
            // tabliczce 623 - obrazek "cartouche" stylu B (68 j.), pole wysrodkowane na napisie jak tabliczka
            bool cartB = c.A.Style == StylB299.Style && c.A.Get("cartouche") != null;
            if (cartB) cart = KdS(c, "cartouche_med") != null ? "krolestwo/cartouche_med" : "cartouche";   // 299r4 (R3-52): medaliony herbu zamiast pieczeci
            float plateH = cartB ? KdCartH : PlateH624;
            float cmt = 2f, cmb = 82f;
            if ((cart == "band_title" || cartB) && kn != null && kn.IsVisible && Geom624.Ok)
            {
                float k = c.K, nh = Geom624.SizeY(name) * k, th = Geom624.SizeY(kn) * k;
                if (nh > plateH && th >= 1f)
                {
                    float cy = (Geom624.PosY(kn) - Geom624.PosY(name)) * k + th / 2f;
                    cmt = (float)Math.Round(cy - plateH / 2f); cmb = (float)Math.Round(nh - cy - plateH / 2f);
                }
            }
            PlateFix624(c, c.InsertBg(name, "kd_cartouche", cart, cartB ? 90f : 120f, cmt, cartB ? 90f : 120f, cmb), cart);

            // przywodca, Leave Kingdom, zakladki, przyciski ROT
            var leader = c.FindById(top, "LeaderButton") as BrushWidget;
            if (leader != null) { var b = c.Own(leader); if (b != null) { Scr624Ctx.LayerSprite(b, "Default", a.Get("portrait_slot"), true); Scr624Ctx.ZeroOffsets(b); } }
            var abd = c.FindById(top, "AbdicateLeadershipButton");

            Widget tabs = null;
            var all = c.All(top);
            for (int i = 0; i < all.Count; i++)
            {
                var w = all[i];
                if (tabs == null && Scr624Ctx.IsType(w.GetType(), "KingdomTabControlListPanel")) tabs = w;
            }
            if (tabs != null)
            {
                for (int i = 0; i < tabs.ChildCount; i++)
                {
                    var t = tabs.GetChild(i) as ButtonWidget;
                    if (t == null || Scr624Ctx.IsOurs(t)) continue;
                    KdTab(c, a, t, true);
                }
            }
            else c.Miss("KingdomTabControlListPanel");

            if (abd != null)
            {
                var red = a.Get("btn_wax_red");
                // 299r3 (R2-34): Leave Kingdom = przycisk NISZCZACY w stylu B - matowy wosk w mosieznej obwodce (krolestwo/btn_kill*), 260 x 52 j.,
                // zamiast jaskrawej czerwieni; bez grafiki (styl 1) - pieczec jak dotad
                var kill = KdS(c, "btn_kill");
                // 299r4 (kryt-r3 R3-52): niszczacy przycisk B warstwy globalnej - StdAssets\delete_button_* (styl 'D' w globalna/spec.py:
                // wosk w mosieznej obwodce, jeden wyglad w calej grze); button_cancel to styl 'S' (drugorzedny) - nie do Leave Kingdom.
                // Warstwa globalna wylaczona albo sprite nie nasz - lokalny wosk btn_kill
                Sprite gk = GameSprite624(@"StdAssets\delete_button_regular"), gkh = GameSprite624(@"StdAssets\delete_button_hovered");
                // 299r5 (kryt-r4 R4-55: Leave Kingdom polyskliwy - StdAssets\delete_button warstwy globalnej): niszczacy MATOWY wosk - Arm299\btn_destructive
                // (glob-material R4-10), bez niego lokalny btn_kill; polyskliwy delete_button juz nie
                bool glob = false;
                bool g299 = KeG299(@"Arm299\btn_destructive") != null;
                for (int i = 0; i < abd.ChildCount; i++)
                {
                    var bw = abd.GetChild(i) as ButtonWidget;
                    if (bw == null) continue;
                    float ins;
                    if (g299 && KeBtn(c, bw, 2, out ins))
                    {
                        if (bw.WidthSizePolicy == SizePolicy.Fixed) c.Put(bw, F624.SW, 240f);
                        if (bw.HeightSizePolicy == SizePolicy.Fixed) c.Put(bw, F624.SH, 48f);
                        KdLightText(c, bw, 19);
                        continue;
                    }
                    var b = c.Own(bw);
                    if (glob)
                    {
                        KdPlate(b, gk, gkh != null && GlobalSkin299.IsOurs(gkh) ? gkh : gk, gk, gk, gk, null);
                        KdDimDisabled(b);
                        if (bw.WidthSizePolicy == SizePolicy.Fixed) c.Put(bw, F624.SW, 240f);
                        if (bw.HeightSizePolicy == SizePolicy.Fixed) c.Put(bw, F624.SH, 48f);
                        KdLightText(c, bw, 19);
                    }
                    else if (kill != null)
                    {
                        KdPlate(b, kill, KdS(c, "btn_kill_h"), KdS(c, "btn_kill_p"), KdS(c, "btn_kill_h"), KdS(c, "btn_kill_d"), null);
                        if (bw.WidthSizePolicy == SizePolicy.Fixed) c.Put(bw, F624.SW, 260f);
                        if (bw.HeightSizePolicy == SizePolicy.Fixed) c.Put(bw, F624.SH, 52f);
                        KdLightText(c, bw, 20);
                        KdTextInset(c, bw, 48f, 0f);   // recenzja r3: napis obok pieczeci (lewy koniec 52 j.), nie na niej
                    }
                    else
                    {
                        KdPlate(b, red, red, red, red, red, null);
                        KdGreyDisabled(b);   // recenzja 624k: nieaktywny - szary wosk (jasny napis gry czytelny), nie pergamin z jasnym napisem
                    }
                }
            }

            // nazwa atramentem na kartuszu; obce przyciski w TopPanel (ROT Storyline Wars - wstawka Append ZA KingdomNamePanel, rodzenstwo w TopPanel)
            KdNameAndExtras(c, a, top, name, kn, leader, abd, tabs);

            // 299r1: styl B - gora to ciemna skora: LEADER i inne napisy poza kartuszem/zakladkami/pieczecia jasne (atrament byl niewidoczny)
            _kdSkipName = name; _kdSkipTabs = tabs; _kdSkipAbd = abd;
            c.LeatherPass(top, _kdLeatherSkip);
            _kdSkipName = _kdSkipTabs = _kdSkipAbd = null;
            if (KdS(c, "rule") != null) { try { KdHeaderB(c, top, name, kn, leader, abd); } catch (Exception e) { c.Stumble("krolestwo naglowek B", e); } }
        }

        private static Widget _kdSkipName, _kdSkipTabs, _kdSkipAbd;
        private static readonly Func<Widget, bool> _kdLeatherSkip = KdLeatherSkip;

        private static bool KdLeatherSkip(Widget w)
        {
            if (ReferenceEquals(w, _kdSkipName) || ReferenceEquals(w, _kdSkipTabs) || ReferenceEquals(w, _kdSkipAbd)) return true;
            var bw = w as BrushWidget;
            return bw != null && Scr624Ctx.BaseName(bw.ReadOnlyBrush) == "Kingdom.NameTitle.Text";   // nazwa krolestwa na kartuszu
        }

        private static readonly List<Widget> _kdTmp = new List<Widget>();
        private static readonly List<Widget> _kdTop = new List<Widget>();

        private static void KdNameAndExtras(Scr624Ctx c, ScreenSkinAssets624 a, Widget top, Widget name, Widget kn, Widget leader, Widget abd, Widget tabs)
        {
            _kdTmp.Clear();
            var all = c.All(top);
            for (int i = 0; i < all.Count; i++) _kdTmp.Add(all[i]);   // kopia - InkPass nizej ma wlasna liste, ale All jest wspolna
            for (int i = 0; i < _kdTmp.Count; i++)
            {
                var w = _kdTmp[i];
                var bw = w as BrushWidget;
                if (bw == null) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == "Kingdom.NameTitle.Text")
                {
                    var nb = c.Own(bw); Scr624Ctx.Ink(nb, Ink624.Text); PzStrip(nb);
                    if (KdS(c, "rule") != null)
                    {
                        ChBSerif(nb);   // 299r5 (R4-55): kartusz kapitalikami Pismo B (male litery = kapitaliki), nie ozdobnym krojem GoT
                        KdUpper(c, bw);   // recenzja r5 pkt 5: wersaliki jak zakladki (bez mieszanej wielkosci liter)
                    }
                    continue;
                }   // 624z: bez obrysu 0,5 gry (plama)
                if (bn == "Clan.Leader.Text") { PzInkOne(c, bw, false); continue; }   // 624z: LEADER - bez rozmycia 0,5 gry
                // recenzja 624k: skrzynka nazwy (tabbar_long_namebox, ciemna) schowana - nazwa atramentem stoi na kartuszu, nie na ciemnym tle
                if (bn == "Kingdom.Name.Edit.Button") { Scr624Ctx.HideLayers(c.Own(bw)); continue; }
                if (!(w is ButtonWidget) || ReferenceEquals(w, leader)) continue;
                if ((kn != null && Under(w, kn)) || (abd != null && Under(w, abd)) || (tabs != null && Under(w, tabs))) continue;
                // recenzja r3 (R2-34, makieta B): Storyline Wars i inne obce przyciski gory - przycisk B na skorze (mosiezna obwodka, medalion),
                // kapitaliki jasnym pismem 18 j.; bez grafiki B - tabliczka pergaminu jak dotad
                var dk = KdS(c, "btn_dark");
                if (dk != null)
                {
                    KdPlate(c.Own(bw), dk, KdS(c, "btn_dark_h"), KdS(c, "btn_dark_p"), KdS(c, "btn_dark_h"), KdS(c, "btn_dark_d"), null);
                    _kdTop.Add(w);
                    if (!_kdTopB.Contains(w)) _kdTopB.Add(w);
                    continue;
                }
                KdButton(c, a, (ButtonWidget)w);
                PzInk(c, w, null, true);
            }
            _kdTmp.Clear();
            for (int i = 0; i < _kdTop.Count; i++)
            {
                var w = _kdTop[i];
                KdLightText(c, w, 18);
                KdSub(w);
                for (int j = 1; j < _kdDfs.Count; j++) if (_kdDfs[j] is TextWidget) _kdUpperQ.Add(_kdDfs[j]);
                _kdDfs.Clear();
                for (int j = 0; j < _kdUpperQ.Count; j++) { KdUpper(c, _kdUpperQ[j]); c.Put(_kdUpperQ[j], F624.ML, Math.Max(c.Orig(_kdUpperQ[j], F624.ML), 44f)); }
                _kdUpperQ.Clear();
            }
            _kdTop.Clear();
        }

        /// <summary>Styl Disabled plakietki woskowej: obrazek szary (nasycenie -100, ciemniej) - jasny napis gry na nim czytelny.</summary>
        private static void KdGreyDisabled(Brush b)
        {
            var st = b != null ? b.GetStyle("Disabled") : null;
            var l = st != null ? st.GetLayer("Default") : null;
            if (l == null) return;
            if (l.SaturationFactor != -100f) l.SaturationFactor = -100f;
            if (l.ValueFactor != -25f) l.ValueFactor = -25f;
        }

        private static void KdTab(Scr624Ctx c, ScreenSkinAssets624 a, ButtonWidget t, bool top = false)
        {
            var b = c.Own(t);
            // 299r3 (R2-34): zakladki gory krolestwa 44 j. - ciemna skora z jasnymi kapitalikami 17 j., aktywna jasny mosiadz z ciemnym napisem
            // i trojkatem 12 j. pod spodem (warstwa stylu Selected z ExtendBottom 12); podzakladki BK i styl 1 jak dotad
            Sprite tn = top ? KdS(c, "tab") : null, th = top ? KdS(c, "tab_h") : null, ts = top ? KdS(c, "tab_s") : null;
            bool tb44 = tn != null && th != null && ts != null;
            if (b != null)
            {
                if (tb44)
                {
                    KdPlate(b, tn, th, ts, ts, tn, null);
                    // R3-53 (recenzja r4): Header.Tab.Right (Diplomacy) ma HorizontalFlip w warstwach - z poszerzeniem dolu warstwa odbita
                    // rysowala sie 12 j. wyzej; tylko w zakladkach gory: bez odbicia, przesuniecia zerowane, potem trojkat ExtendBottom
                    KdNoFlip(b);
                    Scr624Ctx.ZeroOffsets(b);
                    KdExtendSel(b, KdTabTri);
                }
                else KdPlate(b, a.Get("tab_normal"), a.Get("tab_hover"), a.Get("tab_selected"), a.Get("tab_selected"), a.Get("tab_normal"), null);
            }
            if (tb44 && t.HeightSizePolicy == SizePolicy.Fixed) c.Put(t, F624.SH, KdTabH);
            if (tb44)
            {
                // 299r4 (kryt-r3 R3-53, REGRESJA): aktywna DIPLOMACY 12 j. wyzej niz inne - wszystkie zakladki gory z tym samym wyrownaniem i bez
                // przesuniec gry (Clan: Top, srodkowe: Center + PositionYOffset 2, Diplomacy: Center), odbicie warstw zerowane w KdLayer
                c.PutVA(t, VerticalAlignment.Center);
                c.Put(t, F624.PY, 0f); c.Put(t, F624.MT, 0f); c.Put(t, F624.MB, 0f);
            }
            for (int k = 0; k < t.ChildCount; k++)
            {
                var tw = t.GetChild(k) as BrushWidget;
                if (tw == null || !(tw is TextWidget || tw is RichTextWidget)) continue;
                var tb = c.Own(tw);
                if (tb == null) continue;
                if (tb44)
                {
                    foreach (var st in tb.Styles)
                    {
                        if (st == null) continue;
                        var col = st.Name == "Selected" ? KdInkB : st.Name == "Hovered" || st.Name == "Pressed" ? KdLightHoverB : KdLightB;
                        if (st.FontColor != col) st.FontColor = col;
                        if (st.FontSize != KdTabFont) st.FontSize = KdTabFont;
                        if (st.TextAlphaFactor < 1f) st.TextAlphaFactor = 1f;
                    }
                    PzStrip(tb);
                    ChBSerif(tb);     // 299r5 (R4-55): zakladki krojem Pismo B (byl sans)
                    KdUpper(c, tw);   // kapitaliki: wersaliki napisu gry (wartosc gry z zapisu)
                    continue;
                }
                Scr624Ctx.Ink(tb, Ink624.Text);
                PzStrip(tb);   // 624z: atrament bez obrysu gry
                var sel = tb.GetStyle("Selected");
                if (sel != null && sel.FontColor != Ink624.Rubric) sel.FontColor = Ink624.Rubric;
            }
        }

        private static void KdButton(Scr624Ctx c, ScreenSkinAssets624 a, ButtonWidget w)
        {
            // 299r3 (R2-35: Make Peace/Propose nieaktywne niewidoczne - btn_parch_disabled ma alfe 0,55, pergamin przeswituje pod jasnym napisem):
            // w stylu B nieaktywny = pelna skora przyciemniona i odbarwiona (napis PlatePass "plate_faded" czytelny na ciemnym)
            bool b6 = a.Style == StylB299.Style;
            if (b6 && ReferenceEquals(w, _kdPropBtn) && _kdFfB) return;   // recenzja r3: Propose w wosku (KdProposal)
            if (_kdLight.Contains(w)) return;   // 299r4 (R3-54): przyciski B klanow (btn_b_main) - KdClanActions
            var b = c.Own(w);
            KdPlate(b, a.Get("btn_parch_normal"), a.Get("btn_parch_hover"), a.Get("btn_parch_pressed"), a.Get("btn_parch_hover"),
                    b6 ? a.Get("btn_parch_normal") : a.Get("btn_parch_disabled"), null);
            if (b6) KdDimDisabled(b);
        }

        /// <summary>299r3: styl Disabled plakietki - ten sam obrazek, ciemniej o 35 i bez 60% nasycenia (pelne krycie, bez przeswitu pergaminu).</summary>
        private static void KdDimDisabled(Brush b)
        {
            var st = b != null ? b.GetStyle("Disabled") : null;
            var l = st != null ? st.GetLayer("Default") : null;
            if (l == null) return;
            if (l.SaturationFactor != -60f) l.SaturationFactor = -60f;
            if (l.ValueFactor != -35f) l.ValueFactor = -35f;
        }

        private static void KdDone(Scr624Ctx c, ScreenSkinAssets624 a, Widget root)
        {
            var done = c.FindByBrush(root, "Standard.DialogCloseButtons.DoneButton") as BrushWidget;
            if (done == null) return;
            var g = a.Get("btn_wax_green");
            var b = c.Own(done);
            KdPlate(b, g, g, g, g, g, null);
            KdGreyDisabled(b);   // recenzja 624k: jasny napis Done czytelny takze w stanie nieaktywnym
        }

        // ------------------------------------------------------------ panele zakladek

        private static void KdPanel(Scr624Ctx c, ScreenSkinAssets624 a, Widget p, string id)
        {
            if (!(p is ListPanel)) c.InsertBg(p, "kd_sheet_" + id, "sheet", 8f, 0f, 8f, 0f);
            else c.Miss("arkusz pod " + id + " (panel to ListPanel)");

            Sprite sortBar = a.Get("sort_bar");
            var all = c.All(p);
            for (int i = 0; i < all.Count; i++)
            {
                var w = all[i];
                var blp = w as BrushListPanel;
                if (blp != null)
                {
                    if (Scr624Ctx.BaseName(blp.ReadOnlyBrush) == "Frame1Brush" || KdOursFrame(blp)) { KdHideFrame(blp); _kdLefts.Add(blp); }
                    continue;
                }
                var bw = w as BrushWidget;
                if (bw == null)
                {
                    var s = c.OrigSprite(w);
                    string sn = s != null ? s.Name : null;
                    if (sn == null) continue;
                    if (sn.IndexOf("background_illustration", StringComparison.OrdinalIgnoreCase) >= 0) c.PutSpr(w, null);
                    // 624y: kreska pod Villages - obrazek gry (jasny gradient) zabarwiony atramentem, pelna alfa; divider_ink (624z) w widzecie 2 j. wysokim
                    // nie rysowal sie (obrazek 9-slice z brzegami wyzszymi niz widzet - na zdjeciu tylko kreseczka na srodku)
                    else if (sn == "GradientDivider_9") { c.PutCol(w, Ink624.Desc); c.Put(w, F624.Alpha, 0.8f); }
                    else if (sn.EndsWith("header_policies", StringComparison.OrdinalIgnoreCase) || sn.EndsWith("scroll_header", StringComparison.OrdinalIgnoreCase)) { if (sortBar != null) c.PutSpr(w, sortBar); }
                    else if (sn == "BlankWhiteSquare_9" && w.Id != "FillWidget" && !KdInDropdown(w, p)) KdWashDark(c, w);
                    continue;
                }
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == null) continue;
                if (bn == "ButtonBrush2") { if (w is ButtonWidget) KdButton(c, a, (ButtonWidget)w); }
                else if (bn == "Kingdom.CreateArmy.Tuple") { if (w is ButtonWidget) KdButton(c, a, (ButtonWidget)w); }   // 624z: Create Army - tabliczka, nie ciemny wiersz
                else if (bn == "TownManagement.Governor") { if (KdTextFrame(w)) { KdPlate(c.Own(bw), a.Get("btn_parch_normal"), a.Get("btn_parch_hover"), a.Get("btn_parch_pressed"), a.Get("btn_parch_hover"), a.Get("btn_parch_disabled"), null); KdFitFrameText(c, w); } }
                else if (bn == "Frame1Brush") Scr624Ctx.HideLayers(c.Own(bw));
                else if (bn.StartsWith("Header.Tab.", StringComparison.Ordinal) && w is ButtonWidget) KdTab(c, a, (ButtonWidget)w);   // podzakladki BK
                else if (bn.StartsWith("Kingdom.", StringComparison.Ordinal))
                {
                    if (bn.IndexOf(".Sort.", StringComparison.Ordinal) > 0 || bn == "Kingdom.Policy.Toggle.Tuple" || bn == "Kingdom.Collapser.Tuple")
                        KdPlate(c.Own(bw), sortBar, sortBar, sortBar, sortBar, sortBar, null);
                    else if (KdIsRow(bn)) KdRow(c, w, w.ParentWidget != null ? w.ParentWidget.GetChildIndex(w) : 0);
                }
            }
            // listy: nowe wiersze (sortowanie, przewijanie) od razu, bez czekania na przeglad
            for (int i = 0; i < KdListIds.Length; i++)
            {
                var l = c.FindById(p, KdListIds[i]);
                if (l != null) c.Rows("kd_" + id + "_" + KdListIds[i], l, _kdRow);
            }
            PzInk(c, p, _kdExcept, true);   // 624z: zielen/czerwien znaczeniowa, linki rubryka, bez obrysu gry
            // 299r3 (R2-34..R2-37): zakladki w stylu B wg makiety; lewe listy 16 j. od linii ramy, pelne wiersze (po petli All - lista wspolna)
            if (KdS(c, "rule") != null)
            {
                for (int i = 0; i < _kdLefts.Count; i++) KdLeftList(c, p, _kdLefts[i]);
                KdPanelB(c, a, p, id);
            }
            _kdLefts.Clear();
            // 299r2 (kryt-r1 E6): naglowek listy ("Diplomacy" nad wojnami, "Active/Other Policies") stoi na ciemnym pasie - byl ciemny na ciemnym; kosc #E8D9B0
            var all2 = c.All(p);
            for (int i = 0; i < all2.Count; i++)
            {
                var tw = all2[i] as BrushWidget;
                if (tw == null || !(tw is TextWidget || tw is RichTextWidget)) continue;
                if (Scr624Ctx.BaseName(c.GameBrush(tw)) != KdBarTitle) continue;
                Scr624Ctx.Ink(c.Own(tw), KdBone);
            }
        }

        /// <summary>624z: ramka TownManagement.Governor (BK Realm: nazwa rzadu, sukcesja) z samym napisem - tabliczka pergaminu; ramki portretow (dziedzic) zostaja.</summary>
        private static bool KdTextFrame(Widget w)
        {
            bool text = false;
            for (int i = 0; i < w.ChildCount; i++)
            {
                var ch = w.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (ch is TextWidget || ch is RichTextWidget) text = true;
                else if (!Scr624Ctx.IsType(ch.GetType(), "HintWidget")) return false;
            }
            return text;
        }

        /// <summary>624y: napis w ramce z napisem (BK Realm: "HEREDITARY MONARCHY" 455 px w ramce 335 px - "HER" i "CHY" na brzegach ramki) - mniejsze
        /// pismo we wlasnym klonie, az szacowana szerokosc (wersaliki i cyfry 0,68, reszta 0,5 rozmiaru pisma na znak) miesci sie w ramce z marginesem 12 j. z kazdej strony.</summary>
        private static void KdFitFrameText(Scr624Ctx c, Widget frame)
        {
            float fw = Geom624.SizeX(frame) * c.K - 24f;
            if (fw < 40f) return;
            for (int i = 0; i < frame.ChildCount; i++)
            {
                var t = frame.GetChild(i) as BrushWidget;
                if (t == null || Scr624Ctx.IsOurs(t)) continue;
                string s = t is TextWidget ? ((TextWidget)t).Text : t is RichTextWidget ? ((RichTextWidget)t).Text : null;
                if (string.IsNullOrEmpty(s)) continue;
                var game = c.GameBrush(t);
                var gs = game != null ? game.DefaultStyle : null;
                if (gs == null || gs.FontSize <= 0) continue;
                // recenzja: wersaliki i cyfry 0,68 rozmiaru pisma, reszta 0,5 (male litery nie zmniejszaja pisma bez potrzeby)
                float em = 0f;
                bool tag = false;
                for (int j = 0; j < s.Length; j++) { char ch = s[j]; if (ch == '<') tag = true; else if (ch == '>') tag = false; else if (!tag) em += char.IsUpper(ch) || char.IsDigit(ch) ? 0.68f : 0.5f; }
                float est = em * gs.FontSize;
                float ratio = est > fw ? fw / est : 1f;
                var b = c.Own(t);
                if (b == null) continue;
                // recenzja: kazdy styl od wlasnego rozmiaru gry (nie wszystkie na rozmiar Default)
                foreach (var st in b.Styles)
                {
                    if (st == null) continue;
                    var g = game.GetStyle(st.Name);
                    int gsz = g != null && g.FontSize > 0 ? g.FontSize : gs.FontSize;
                    int size = ratio < 1f ? Math.Max(12, (int)Math.Floor(gsz * ratio)) : gsz;
                    if (st.FontSize != size) st.FontSize = size;
                }
            }
        }

        private static bool KdIsRow(string bn)
        {
            return bn.EndsWith(".Tuple", StringComparison.Ordinal) && bn != "Kingdom.CreateArmy.Tuple" && bn != "Kingdom.Policy.Toggle.Tuple"
                   && bn != "Kingdom.Collapser.Tuple" && !bn.StartsWith("Kingdom.Voter", StringComparison.Ordinal);
        }

        /// <summary>Wiersz listy (RowWatcher i przeglad): pedzel Kingdom.*.Tuple - wiersz pergaminu (co drugi ciemniejszy, hover, wybrany), napisy atramentem.</summary>
        private static void KdRow(Scr624Ctx c, Widget row, int index)
        {
            var a = c.A;
            var bw = row as BrushWidget;
            if (a == null || bw == null) return;
            string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
            if (bn == null || !bn.StartsWith("Kingdom.", StringComparison.Ordinal) || !KdIsRow(bn)) return;
            bool war = bn == "Kingdom.Wars.AtWar.Tuple";
            KdPlate(c.Own(bw), a.Get((index & 1) == 0 ? "row_light" : "row_alt"), a.Get("row_hover"), a.Get("row_hover"), a.Get("row_sel"), a.Get("row_alt"),
                    war ? (Color?)KdWarTint : null);
            PzInk(c, row, _kdExcept, true);
            if (row.ParentWidget != null && row.ParentWidget.Id == "ArmiesList" && KdS(c, "rule") != null) KdArmyRow(c, row);   // 299r3 (R2-36)
        }

        /// <summary>InkPass: poddrzewa na ciemnym tle zostaja jasne (lista rozwijana Diplomacy, przycisk mapy armii).</summary>
        private static bool KdExcept(Widget w)
        {
            if (_kdLight.Contains(w)) return true;   // 299r4 (R3-51): Propose w wosku, koszty w przyciskach - jasne pismo, bez atramentu
            var c = _kdCtx ?? Ctx(Scr624.Kingdom);
            var bw = w as BrushWidget;
            if (bw == null || c == null) return false;
            string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
            return bn != null && (bn.StartsWith("SPOptions.Dropdown", StringComparison.Ordinal) || bn == "Standard.DropdownItem" || bn == "ShowOnMap.Button"
                                  || bn == KdBarTitle);   // 299r2: naglowek na ciemnym pasie - kosc (KdPanel), nie atrament
        }

        private const string KdBarTitle = "Kingdom.PoliciesCollapserTitle.Text";
        private static readonly Color KdBone = Color.ConvertStringToColor("#E8D9B0FF");   // 299r2 (kryt-r1 E6): kosc - napis na ciemnej skorze/pasie

        /// <summary>Recenzja 624k: widzet w liscie rozwijanej (DropdownWidget - SelectionList Diplomacy #100404FF) - tlo listy zostaje ciemne,
        /// bo jej pozycje (SPOptions.Dropdown.Item.Text) zostaja jasne (KdExcept); wash zrobilby z nich jasny napis na pergaminie.</summary>
        private static bool KdInDropdown(Widget w, Widget stop)
        {
            for (var x = w; x != null && !ReferenceEquals(x, stop); x = x.ParentWidget)
                if (Scr624Ctx.IsType(x.GetType(), "DropdownWidget")) return true;
            return false;
        }

        /// <summary>Ciemny podklad (BlankWhiteSquare_9 z kolorem #000000xx) na pergaminie - lekki wash atramentu (atrament na nim czytelny).</summary>
        private static void KdWashDark(Scr624Ctx c, Widget w)
        {
            var col = w.Color;
            if (col == KdWash) return;   // juz nasz (kolor gry w zapisie PutCol)
            if (Ink624.Lum(col) < 0.2f && col.Alpha >= 0.2f) c.PutCol(w, KdWash);
        }

        // ------------------------------------------------------------ 299r3: styl B wg makiety-B-krolestwo (kryt-r2 R2-34..R2-37)

        private static readonly Color KdInkB = Color.ConvertStringToColor("#24180CFF");        // atrament (grawer na mosiadzu, napisy sekcji)
        private static readonly Color KdLightB = Color.ConvertStringToColor("#EAD6A2FF");      // jasne pismo na skorze
        private static readonly Color KdLightHoverB = Color.ConvertStringToColor("#FFF0C8FF");
        private static readonly Color KdFadedB = Color.ConvertStringToColor("#A8987AFF");
        private const float KdCartH = 68f;      // kartusz B tytulu krolestwa (j.)
        private const float KdTabH = 44f;       // zakladki gory (j.)
        private const float KdTabTri = 12f;     // trojkat aktywnej zakladki pod spodem (j.)
        private const int KdTabFont = 17;
        private const float KdFrameIn = 22f;    // wewnetrzna linia ramy arkusza od brzegu panelu: InsertBg 8 j. + rama 14 j.
        private const float KdEdge = 16f;       // najmniejszy odstep tresci od linii ramy
        private const float KdPad = 40f;        // margines tresci prawej czesci (linia ramy + 18 j.)
        private const float KdRowH = 70f;       // wiersz statystyki lenna
        private const float KdSecH = 30f;       // naglowek sekcji
        private const float KdColGap = 40f;
        private const float KdArmyNameExtra = 60f;   // R2-36: kolumna nazwy armii szersza o tyle
        private static bool _kdFfB;
        private static readonly List<Widget> _kdLefts = new List<Widget>();
        private static readonly List<Widget> _kdDfs = new List<Widget>();
        private static readonly List<KeyValuePair<MaskedTextureWidget, MaskedTextureWidget>> _kdEng = new List<KeyValuePair<MaskedTextureWidget, MaskedTextureWidget>>();
        private static readonly HashSet<string> _kdBLogged = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Obrazek podfolderu krolestwo/ stylu B (tools/stylB/ekrany_krol.py); styl 1 albo brak pliku - null (element jak w r2).</summary>
        internal static Sprite KdS(Scr624Ctx c, string n)
        {
            var a = c != null ? c.A : null;
            return a != null && a.Style == StylB299.Style ? a.Get("krolestwo/" + n) : null;
        }

        private static void KdForgetB()
        {
            _kdFfB = false;
            _kdPropBtn = null;
            _kdLefts.Clear(); _kdDfs.Clear(); _kdEng.Clear(); _kdBLogged.Clear(); _kdArmyTxt.Clear(); _kdLight.Clear(); _kdTopB.Clear();
            KdWheelOff();
        }

        private static void KdLogB(string key, string msg)
        {
            if (_kdBLogged.Add(key)) Log.Info(P + "krolestwo: " + msg + " (299r3).");
        }

        /// <summary>Warstwa stylu Selected wystaje w dol o ext j. (trojkat aktywnej zakladki) - po KdPlate (ten zeruje przesuniecia).</summary>
        private static void KdExtendSel(Brush b, float ext)
        {
            var st = b != null ? b.GetStyle("Selected") : null;
            var l = st != null ? st.GetLayer("Default") : null;
            if (l != null && l.ExtendBottom != ext) l.ExtendBottom = ext;
        }

        /// <summary>Wersaliki napisu gry (kapitaliki zakladek) przez PutMember - wylaczenie oddaje napis gry, chyba ze gra zmienila go w miedzyczasie.</summary>
        private static void KdUpper(Scr624Ctx c, Widget tw)
        {
            var t = tw as TextWidget;
            if (t == null) return;
            string s = t.Text;
            if (string.IsNullOrEmpty(s)) return;
            string up = s.ToUpperInvariant();
            if (!string.Equals(up, s, StringComparison.Ordinal)) c.PutMember(t, "Text", up);
        }

        /// <summary>Jasne pismo (#ead6a2, najechane #fff0c8, nieaktywne #a8987a) we wszystkich napisach pod w - napis na ciemnym przycisku B.</summary>
        private static void KdLightText(Scr624Ctx c, Widget w, int size)
        {
            KdSub(w);
            for (int i = 0; i < _kdDfs.Count; i++)
            {
                var t = _kdDfs[i] as BrushWidget;
                if (t == null || !(t is TextWidget || t is RichTextWidget)) continue;
                var b = c.Own(t);
                if (b == null) continue;
                foreach (var st in b.Styles)
                {
                    if (st == null) continue;
                    var col = st.Name == "Disabled" ? KdFadedB : st.Name == "Hovered" || st.Name == "Pressed" ? KdLightHoverB : KdLightB;
                    if (st.FontColor != col) st.FontColor = col;
                    if (size > 0 && st.FontSize != size) st.FontSize = size;
                    if (st.TextAlphaFactor < 1f) st.TextAlphaFactor = 1f;
                }
                PzStrip(b);
            }
            _kdDfs.Clear();
        }

        /// <summary>Poddrzewo w do _kdDfs (bez naszych widzetow, najwyzej 3000) - wlasna lista, bez wspolnej c.All (wolane takze z petli po All).</summary>
        private static void KdSub(Widget w)
        {
            _kdDfs.Clear();
            if (w == null) return;
            _kdDfs.Add(w);
            for (int i = 0; i < _kdDfs.Count && _kdDfs.Count < 3000; i++)
            {
                var x = _kdDfs[i];
                for (int k = 0; k < x.ChildCount; k++) { var ch = x.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _kdDfs.Add(ch); }
            }
        }

        private static Widget KdFirst(Widget root, Func<Widget, bool> pred)
        {
            KdSub(root);
            Widget r = null;
            for (int i = 1; i < _kdDfs.Count && r == null; i++) if (pred(_kdDfs[i])) r = _kdDfs[i];
            _kdDfs.Clear();
            return r;
        }

        private static bool KdUnder(Widget w, Widget anc)
        {
            for (var x = w; x != null; x = x.ParentWidget) if (ReferenceEquals(x, anc)) return true;
            return false;
        }

        private static string KdBrushName(Scr624Ctx c, Widget w)
        {
            var bw = w as BrushWidget;
            return bw != null ? Scr624Ctx.BaseName(c.GameBrush(bw)) : null;
        }

        /// <summary>Prawa czesc panelu zakladki: przodek w (nie ListPanel), ktorego rodzic to ListPanel bezposrednio (albo o jeden poziom) pod panelem p.</summary>
        private static Widget KdRightOf(Widget p, Widget w)
        {
            for (var x = w; x != null && !ReferenceEquals(x, p); x = x.ParentWidget)
            {
                var par = x.ParentWidget;
                if (par == null) return null;
                if (par is ListPanel && !(x is ListPanel) && (ReferenceEquals(par.ParentWidget, p) || (par.ParentWidget != null && ReferenceEquals(par.ParentWidget.ParentWidget, p))))
                    return x;
            }
            return null;
        }

        // ---- lewe listy: 16 j. od linii ramy, pelne wiersze

        /// <summary>R2-34: lewa lista zakladki (BrushListPanel z Frame1Brush) stala przy x=0 i na dolnej linii - brzeg 16 j. od wewnetrznej linii ramy
        /// arkusza z kazdej strony (pomiar po animacji wejscia; margines = obecny + roznica, wiec stabilny), a obszar przewijania ma wysokosc z pelnych
        /// wierszy (reszta jako margines dolny ScrollablePanel - zaden wiersz nie jest uciety przy pierwszym widoku).</summary>
        private static void KdLeftList(Scr624Ctx c, Widget p, Widget blp)
        {
            if (!c.IntroDone || !Geom624.Ok || !(blp.ParentWidget is ListPanel)) return;
            float k = c.K;
            float pw = Geom624.SizeX(p) * k, ph = Geom624.SizeY(p) * k;
            float x = (Geom624.PosX(blp) - Geom624.PosX(p)) * k, y = (Geom624.PosY(blp) - Geom624.PosY(p)) * k, h = Geom624.SizeY(blp) * k;
            if (pw < 200f || ph < 200f || h < 50f || x > pw * 0.25f) return;   // tylko lista przy lewym brzegu panelu
            // recenzja r3 (R2-34, makieta B): lista w WLASNEJ ramie (krolestwo/list_frame, 8 j.) 16 j. od linii ramy arkusza - tresc listy 8 j. dalej
            bool framed = KdS(c, "list_frame") != null && !(p is ListPanel);
            float want = KdFrameIn + KdEdge + (framed ? KdListFrame : 0f);
            if (Math.Abs(x - want) > 1f) c.Put(blp, F624.ML, (float)Math.Round(blp.MarginLeft + want - x));
            if (y < want - 1f) c.Put(blp, F624.MT, (float)Math.Round(blp.MarginTop + want - y));
            float bot = ph - y - h;
            if (bot < want - 1f && blp.VerticalAlignment != VerticalAlignment.Center) c.Put(blp, F624.MB, (float)Math.Round(blp.MarginBottom + want - bot));
            var sp = KdFirst(blp, w => w is ScrollablePanel) as ScrollablePanel;
            if (sp != null) KdFullRows(c, sp);
            if (!framed) return;
            string key = "kd_lf_" + (p.Id ?? "p");
            float w0 = Geom624.SizeX(blp) * k, f = KdListFrame;
            // rama nad lista (srodek przezroczysty), pomiar z tego przegladu - po zmianie marginesow wyrownuje sie w nastepnym (0,5 s)
            c.InsertBg(p, key, "krolestwo/list_frame", (float)Math.Round(x - f), (float)Math.Round(y - f), (float)Math.Round(pw - x - w0 - f),
                       (float)Math.Round(ph - y - h - f), 1f, p.ChildCount);
            KdLeftHeader(c, p, blp, key + "_h", pw, ph);
        }

        private const float KdListFrame = 8f;   // rama lewej listy (list_frame) - tresc listy tyle od wewnetrznej strony ramy

        /// <summary>R2-34 (makieta B): naglowki kolumn lewej listy (przyciski sortowania Kingdom.*.Sort.*) na jednej listwie skory w mosieznej obwodce
        /// (krolestwo/hdr_strip) pod nimi - nasze tlo w panelu p tuz przed galezia z lista (rysowane pod naglowkami); plakietki sort_bar
        /// przyciskow w stanie spoczynku przezroczyste (najechany/wybrany - jak dotad); napisy kapitalikami 15 j. jasnym pismem.</summary>
        private static void KdLeftHeader(Scr624Ctx c, Widget p, Widget blp, string key, float pw, float ph)
        {
            float k = c.K, px = Geom624.PosX(p), py = Geom624.PosY(p);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            KdSub(blp);
            _kdTmp.Clear();
            for (int i = 1; i < _kdDfs.Count; i++)
            {
                var w = _kdDfs[i];
                if (!w.IsVisible || !(w is ButtonWidget)) continue;
                string bn = KdBrushName(c, w);
                if (bn == null || !bn.StartsWith("Kingdom.", StringComparison.Ordinal) || bn.IndexOf(".Sort.", StringComparison.Ordinal) < 0) continue;
                float wx = (Geom624.PosX(w) - px) * k, wy = (Geom624.PosY(w) - py) * k, ww = Geom624.SizeX(w) * k, wh = Geom624.SizeY(w) * k;
                if (ww < 1f || wh < 1f || wh > 80f) continue;
                x0 = Math.Min(x0, wx); y0 = Math.Min(y0, wy); x1 = Math.Max(x1, wx + ww); y1 = Math.Max(y1, wy + wh);
                _kdTmp.Add(w);
            }
            _kdDfs.Clear();
            if (_kdTmp.Count < 2) { _kdTmp.Clear(); return; }
            for (int i = 0; i < _kdTmp.Count; i++)
            {
                var b = c.Own((BrushWidget)_kdTmp[i]);
                if (b != null)
                    foreach (var st in b.Styles)
                    {
                        if (st == null || st.Name == "Hovered" || st.Name == "Pressed" || st.Name == "Selected") continue;
                        var l = st.GetLayer("Default");
                        if (l != null && l.AlphaFactor != 0f) l.AlphaFactor = 0f;
                    }
                KdLightText(c, _kdTmp[i], 15);
                KdSub(_kdTmp[i]);
                for (int j = 1; j < _kdDfs.Count; j++) if (_kdDfs[j] is TextWidget) _kdUpperQ.Add(_kdDfs[j]);
                _kdDfs.Clear();
            }
            _kdTmp.Clear();
            for (int i = 0; i < _kdUpperQ.Count; i++) KdUpper(c, _kdUpperQ[i]);
            _kdUpperQ.Clear();
            // galaz panelu p z lista (bezposrednie dziecko p) - listwa wstawiona przed nia
            Widget anc = blp;
            while (anc != null && !ReferenceEquals(anc.ParentWidget, p)) anc = anc.ParentWidget;
            int idx = anc != null ? p.GetChildIndex(anc) : 0;
            c.InsertBg(p, key, "krolestwo/hdr_strip", (float)Math.Round(x0 - 4f), (float)Math.Round(y0 - 2f), (float)Math.Round(pw - x1 - 4f),
                       (float)Math.Round(ph - y1 - 2f), 1f, Math.Max(0, idx));
        }

        private static readonly List<Widget> _kdUpperQ = new List<Widget>();

        /// <summary>Napisy pod w odsuniete od lewego/prawego konca przycisku (pieczec, wneka kosztu): MarginLeft/Right = max(gra, ml/mr).</summary>
        private static void KdTextInset(Scr624Ctx c, Widget w, float ml, float mr)
        {
            KdSub(w);
            for (int i = 1; i < _kdDfs.Count; i++)
            {
                var t = _kdDfs[i];
                if (!(t is TextWidget || t is RichTextWidget)) continue;
                if (ml > 0f) c.Put(t, F624.ML, Math.Max(c.Orig(t, F624.ML), ml));
                if (mr > 0f) c.Put(t, F624.MR, Math.Max(c.Orig(t, F624.MR), mr));
            }
            _kdDfs.Clear();
        }

        /// <summary>Obszar przewijania z pelnych wierszy: wysokosc wiersza z dwoch pierwszych widocznych wierszy listy (rowne), reszta wysokosci okna
        /// jako margines dolny (z zapisu gry - bez narastania). Listy z naglowkami i wierszami roznej wysokosci - bez zmian.</summary>
        private static void KdFullRows(Scr624Ctx c, ScrollablePanel sp)
        {
            var clip = sp.ClipRect;
            var inner = sp.InnerPanel;
            if (clip == null || inner == null || sp.HeightSizePolicy != SizePolicy.StretchToParent) return;
            float k = c.K, rh = 0f;
            int seen = 0;
            for (int i = 0; i < inner.ChildCount && seen < 2; i++)
            {
                var r = inner.GetChild(i);
                if (r == null || !r.IsVisible || Scr624Ctx.IsOurs(r)) continue;
                float h = Geom624.SizeY(r) * k;
                if (h < 30f || h > 220f) return;
                if (seen == 1 && Math.Abs(h - rh) > 1f) return;
                rh = h; seen++;
            }
            if (seen < 2) return;
            if (k > 0f) KdWheelOn(c, sp, rh / k);   // recenzja r3 (R2-36): kolko myszy przewija o pelny wiersz
            float mb0 = c.Orig(sp, F624.MB);
            float nat = Geom624.SizeY(clip) * k + (sp.MarginBottom - mb0);
            if (nat < rh) return;
            float rest = nat - (float)Math.Floor(nat / rh) * rh;
            if (rest > rh - 2f) rest = 0f;
            float want = (float)Math.Round(mb0 + rest);
            if (Math.Abs(sp.MarginBottom - want) > 1f) c.Put(sp, F624.MB, want);
        }

        // ---- kolko myszy pelnymi wierszami (R2-36)

        private static FieldInfo _kdVelF;
        private static bool _kdVelTried;
        private static Scr624Ctx _kdWheelCtx;
        private static readonly Dictionary<ScrollablePanel, Action<float>> _kdWheel = new Dictionary<ScrollablePanel, Action<float>>();
        private static readonly Dictionary<ScrollablePanel, float> _kdWheelRow = new Dictionary<ScrollablePanel, float>();
        private static readonly Dictionary<ScrollablePanel, float> _kdWheelTgt = new Dictionary<ScrollablePanel, float>();

        /// <summary>Kolko myszy nad lista przewija o pelny wiersz (rowPx - wysokosc wiersza w px ekranu): obsluga zdarzenia OnScroll panelu gry
        /// zeruje predkosc gry (_verticalScrollVelocity, wygaszana bezwladnosc) i ustawia cel przewijania na granice wiersza (SetVerticalScrollTarget,
        /// 0,12 s). Bez wygladu (Off) obsluga nic nie robi - przewijanie gry; zamkniecie ekranu odpina obsluge (KdWheelOff).</summary>
        private static void KdWheelOn(Scr624Ctx c, ScrollablePanel sp, float rowPx)
        {
            if (sp == null || rowPx < 4f) return;
            _kdWheelCtx = c;
            _kdWheelRow[sp] = rowPx;
            if (_kdWheel.ContainsKey(sp)) return;
            if (!_kdVelTried)
            {
                _kdVelTried = true;
                _kdVelF = typeof(ScrollablePanel).GetField("_verticalScrollVelocity", BindingFlags.Instance | BindingFlags.NonPublic);
                if (_kdVelF == null) c.Miss("ScrollablePanel._verticalScrollVelocity (kolko pelnymi wierszami wylaczone)");
            }
            if (_kdVelF == null) return;
            Action<float> h = d => KdWheel(sp, d);
            sp.OnScroll += h;
            _kdWheel[sp] = h;
        }

        private static void KdWheel(ScrollablePanel sp, float num)
        {
            try
            {
                var c = _kdWheelCtx;
                if (c == null || !c.Skin || !c.SkinApplied || _kdVelF == null || Math.Abs(num) < 1e-4f) return;
                var sb = sp.VerticalScrollbar;
                float row;
                if (sb == null || !sp.IsVisible || !_kdWheelRow.TryGetValue(sp, out row) || row < 4f) return;
                float max = sb.MaxValue, cur = sb.ValueFloat;
                if (max <= 1f) return;
                _kdVelF.SetValue(sp, 0f);
                float tgt;
                if (!_kdWheelTgt.TryGetValue(sp, out tgt) || Math.Abs(tgt - cur) > row * 1.5f) tgt = (float)Math.Round(cur / row) * row;
                tgt += num > 0f ? -row : row;   // num > 0 - kolko w gore (gra: predkosc dodatnia = tresc w dol)
                tgt = Math.Max(0f, Math.Min(max, tgt));
                _kdWheelTgt[sp] = tgt;
                sp.SetVerticalScrollTarget(tgt, 0.12f);
            }
            catch { }
        }

        private static void KdWheelOff()
        {
            foreach (var kv in _kdWheel) { try { if (kv.Key != null) kv.Key.OnScroll -= kv.Value; } catch { } }
            _kdWheel.Clear(); _kdWheelRow.Clear(); _kdWheelTgt.Clear();
            _kdWheelCtx = null;
        }

        /// <summary>R2-36: wysokosc przewijanej siatki partii armii (PartiesGrid, ramka okna 2 x 15 j.) w pelnych wierszach komorek.</summary>
        private static float KdSnapRows(Scr624Ctx c, Widget sp, float h)
        {
            var s = sp as ScrollablePanel;
            var g = s != null ? s.InnerPanel as GridWidget : null;
            if (g == null || g.Id != "PartiesGrid" || KdS(c, "rule") == null) return h;
            float cell = g.DefaultCellHeight;
            if (cell < 40f) return h;
            int rows = (int)Math.Floor((h - 30f) / cell);
            return rows >= 1 ? rows * cell + 30f : h;
        }

        // ---- napisy, sekcje, grawer (nasze widzety)

        /// <summary>Naglowek sekcji makiety: "* MILITARY *" - wersaliki atramentem 18 j. na srodku, romby i linie 1 j. po bokach; nasz widzet w parent
        /// (nie ListPanel) w miejscu x, y (j. od lewego gornego rogu parent), szerokosc w.</summary>
        private static Widget KdSec(Scr624Ctx c, Widget parent, string key, string text, Brush src, float x, float y, float w, bool vis = true)
        {
            var box = c.KBox(parent, key);
            if (box == null) return null;
            Scr624Ctx.KPlace(box, x, y, w, KdSecH);
            if (box.IsVisible != vis) box.IsVisible = vis;
            var t = c.KText(box, key + "_t", src, 18, KdInkB);
            if (t == null) return box;
            string up = (text ?? "").ToUpperInvariant();
            if (!string.Equals(t.Text, up, StringComparison.Ordinal)) t.Text = up;
            float tw = TextUnitsW624(t, up) + 12f;
            float side = (float)Math.Floor(Math.Max(0f, (w - tw) / 2f - 22f));
            var rule = KdS(c, "rule");
            var dia = KdS(c, "diamond");
            Scr624Ctx.KPlace(c.KSpr(box, key + "_l", rule), 0f, KdSecH / 2f, side, 1f);
            Scr624Ctx.KPlace(c.KSpr(box, key + "_r", rule), w - side, KdSecH / 2f, side, 1f);
            Scr624Ctx.KPlace(c.KSpr(box, key + "_dl", dia), side + 4f, KdSecH / 2f - 5f, 10f, 10f);
            Scr624Ctx.KPlace(c.KSpr(box, key + "_dr", dia), w - side - 14f, KdSecH / 2f - 5f, 10f, 10f);
            return box;
        }

        /// <summary>Grawer herbu (R2-34: "grawer herbu wlasciciela alfa 20% w pustym polu"): nasz MaskedTextureWidget z tym samym herbem co src
        /// (dostawca tekstury, ImageId, AdditionalArgs, pedzel maski), odbarwiony i przyciemniony, alfa a; bez myszy. ImageId sledzony co klatke (KdTickB).</summary>
        private static Widget KdEngrave(Scr624Ctx c, Widget parent, string key, MaskedTextureWidget src, float x, float y, float w, float h, float a, float sat = -100f, int index = 0)
        {
            if (parent == null || src == null || parent is ListPanel) return null;
            var mine = c.OurBg(key) as MaskedTextureWidget;
            if (mine == null || !ReferenceEquals(mine.ParentWidget, parent))
            {
                mine = new MaskedTextureWidget(parent.Context) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
                try
                {
                    var gb = src.ReadOnlyBrush;
                    if (gb != null) mine.Brush = gb.Clone();
                    mine.TextureProviderName = src.TextureProviderName;
                    mine.IsBig = true;
                    mine.OverlayTextureScale = src.OverlayTextureScale;
                    mine.AdditionalArgs = src.AdditionalArgs;
                    mine.ImageId = src.ImageId;
                }
                catch (Exception e) { c.Stumble("grawer " + key, e); return null; }
                if (!c.KAdopt(parent, key, mine, index)) return null;
                for (int i = _kdEng.Count - 1; i >= 0; i--) if (_kdEng[i].Key == null || _kdEng[i].Key.ParentWidget == null) _kdEng.RemoveAt(i);
                _kdEng.Add(new KeyValuePair<MaskedTextureWidget, MaskedTextureWidget>(mine, src));
            }
            else
            {
                for (int i = 0; i < _kdEng.Count; i++)
                    if (ReferenceEquals(_kdEng[i].Key, mine) && !ReferenceEquals(_kdEng[i].Value, src))
                        _kdEng[i] = new KeyValuePair<MaskedTextureWidget, MaskedTextureWidget>(mine, src);
            }
            Scr624Ctx.KPlace(mine, x, y, w, h);
            if (mine.AlphaFactor != a) mine.AlphaFactor = a;
            if (mine.SaturationFactor != sat) mine.SaturationFactor = sat;
            if (mine.ValueFactor != 0f) mine.ValueFactor = 0f;   // recenzja r3 pkt 3: bez przyciemniania (przy -45 i alfie 0,2 ledwo widoczny)
            return mine;
        }

        /// <summary>Co klatke: grawer ma herb zrodla (wybrane lenno/klan zmienia ImageId tego samego widzetu gry) i jego widocznosc.</summary>
        private static void KdTickB(Scr624Ctx c)
        {
            for (int i = 0; i < _kdEng.Count; i++)
            {
                var m = _kdEng[i].Key; var s = _kdEng[i].Value;
                if (m == null || s == null || m.ParentWidget == null) continue;
                try
                {
                    if (!string.Equals(m.TextureProviderName, s.TextureProviderName, StringComparison.Ordinal)) m.TextureProviderName = s.TextureProviderName;
                    if (!string.Equals(m.AdditionalArgs, s.AdditionalArgs, StringComparison.Ordinal)) m.AdditionalArgs = s.AdditionalArgs;
                    if (!string.Equals(m.ImageId, s.ImageId, StringComparison.Ordinal)) m.ImageId = s.ImageId;
                    bool vis = s.IsVisible && !string.IsNullOrEmpty(s.ImageId) && c.Alive(s);
                    if (m.IsVisible != vis) m.IsVisible = vis;
                }
                catch { }
            }
        }

        private static PropertyInfo _kdImgId;
        private static Type _kdImgIdT;

        /// <summary>ImageIdentifierWidget.ImageId (typ z Widgets - bez referencji w projekcie).</summary>
        private static string KdImageId(Widget w)
        {
            var t = w.GetType();
            if (!ReferenceEquals(t, _kdImgIdT)) { _kdImgIdT = t; _kdImgId = t.GetProperty("ImageId", BindingFlags.Instance | BindingFlags.Public); }
            try { return _kdImgId != null ? _kdImgId.GetValue(w, null) as string : "?"; } catch { return "?"; }
        }

        private static MaskedTextureWidget KdBigBanner(Widget root, Widget skip, float minArea)
        {
            KdSub(root);
            MaskedTextureWidget best = null;
            float ba = minArea;
            for (int i = 1; i < _kdDfs.Count; i++)
            {
                var m = _kdDfs[i] as MaskedTextureWidget;
                if (m == null || !m.IsVisible || (skip != null && KdUnder(m, skip))) continue;
                float ar = Geom624.SizeX(m) * Geom624.SizeY(m);
                if (ar > ba) { ba = ar; best = m; }
            }
            _kdDfs.Clear();
            return best;
        }

        // ---- zakladki (wyglad w przegladzie)

        /// <summary>Wyglad zakladek w stylu B (przeglad): Polityka (pasek poparcia, EFFECTS), Armie (nazwy, siatka), Dyplomacja (podpisy, sekcje).</summary>
        private static void KdPanelB(Scr624Ctx c, ScreenSkinAssets624 a, Widget p, string id)
        {
            try
            {
                switch (id)
                {
                    case "PoliciesPanel": KdPoliciesB(c, p); KePoliciesB(c, p); break;
                    case "ArmiesPanel": KdArmiesB(c, p); KeCreateArmy(c, p); break;
                    case "DiplomacyPanel": KdDiplomacyB(c, p); KeDiplomacyB(c, p); break;
                }
            }
            catch (Exception e) { c.Stumble("krolestwo B " + id, e); }
        }

        /// <summary>Uklad zakladek w stylu B (co przeglad, po animacji wejscia, z pomiaru ukladu): grawery, sekcje, okno przewijania dyplomacji.</summary>
        private static void KdRoomB(Scr624Ctx c, Widget p, string id)
        {
            if (!c.IntroDone || !Geom624.Ok || KdS(c, "rule") == null) return;
            try
            {
                switch (id)
                {
                    case "ClansPanel": KdClansRoomB(c, p); break;
                    case "PoliciesPanel": KdPoliciesRoomB(c, p); KeActionBlocks(c, p); break;   // 299r5 (R4-57): koszt w przycisku
                    case "ArmiesPanel": KdArmiesRoomB(c, p); KeActionBlocks(c, p); break;
                    case "DiplomacyPanel": KdDiplomacyRoomB(c, p); KeActionBlocks(c, p); break;
                }
            }
            catch (Exception e) { c.Stumble("krolestwo B uklad " + id, e); }
        }

        // ---- LENNA (R2-34)

        /// <summary>R2-34: lenna 1:1 z makieta B. Prawa czesc (R, dziecko glownego ListPanelu panelu): tabliczka nazwy osady (mosiadz 400 x 48 j. na
        /// gornej linii ramy, grawer atramentem), obraz osady 40 j. od lewej w ramie B (zelazo + listwa), obok dwie kolumny po ok. 415 j.: MILITARY
        /// (Walls, Garrison, Militia, Security...) i ECONOMY (Food, Prosperity, Loyalty) - wiersze 70 j. ikona-nazwa-wartosc-(zmiana) z linia 1 j.;
        /// pod MILITARY sekcja VILLAGES z kaflami wsi (komorki z kolumny, podpisy 2 linie), pod ECONOMY sekcja PROPOSAL (tekst, przycisk z kosztem
        /// W SRODKU) i OWNER (portret wlasciciela + grawer jego herbu alfa 20%). Elementy gry nie zmieniaja rodzica: kolumny i sekcje to przesuniecia
        /// PositionX/YOffset z pomiaru (natural = pozycja - obecne przesuniecie, wiec stabilne), wlasciciel na koniec rzedu (PutSibling), naglowki sekcji
        /// i grawer to nasze widzety w R. Wszystko z zapisem (Off/zamkniecie - uklad gry). false - inny uklad prefabu (dawne dopasowanie 289/299r2).</summary>
        private static bool KdFiefsB(Scr624Ctx c, Widget p)
        {
            if (!c.IntroDone || !Geom624.Ok) return false;
            var plate = KdS(c, "name_plate");
            if (plate == null || KdS(c, "rule") == null) return false;
            var img = _kdFfImg; var stats = _kdFfStats; var grid = _kdFfGrid; var ab = _kdFfAb;
            if (img == null || stats == null || grid == null || ab == null) return false;
            var hl = img.ParentWidget;
            var cl = hl != null ? hl.ParentWidget : null;
            var r = cl != null ? cl.ParentWidget : null;
            var bottom = ab.ParentWidget;
            if (!(hl is ListPanel) || !(cl is ListPanel) || r == null || r is ListPanel || bottom == null || !ReferenceEquals(bottom.ParentWidget, r)) return false;
            if (!ReferenceEquals(stats.ParentWidget, hl)) return false;
            Widget name = null, div = null;
            for (int i = 0; i < cl.ChildCount; i++)
            {
                var ch = cl.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (name == null && ch is TextWidget) name = ch;
                else if (ch is ListPanel && !ReferenceEquals(ch, hl) && KdUnder(grid, ch)) div = ch;
            }
            if (div == null || name == null) return false;
            float k = c.K;
            float rx = Geom624.PosX(r), ry = Geom624.PosY(r), rw = Geom624.SizeX(r) * k, rh = Geom624.SizeY(r) * k;
            if (rw < 600f || rh < 400f) return false;
            float hlTop = (Geom624.PosY(hl) - ry) * k;
            float ih = (float)Math.Floor(Math.Max(240f, Math.Min(620f, rh - hlTop - 8f - KdPad)));
            float iw = (float)Math.Floor(ih * 212f / 400f);
            float sx0 = KdPad + iw + KdColGap;
            float colW = (float)Math.Floor((rw - sx0 - KdPad - KdColGap) / 2f);
            if (colW < 240f) { KdLogB("ff_narrow", "lenna - prawa czesc za waska na 2 kolumny (" + rw.ToString("0") + " j.), uklad r2"); return false; }
            bool show = cl.IsVisible;

            // nazwa osady na tabliczce (na gornej linii ramy), pismo dobrane do 360 j.
            var nb = name as BrushWidget;
            c.PutWP(name, SizePolicy.Fixed); c.Put(name, F624.SW, 400f);
            c.PutHP(name, SizePolicy.Fixed); c.Put(name, F624.SH, 48f);
            c.Put(name, F624.PY, -cl.MarginTop - 2f);
            var own = c.Own(nb);
            if (own != null)
            {
                KdPlate(own, plate, plate, plate, plate, plate, null);
                var g = c.GameBrush(nb);
                int fs = 26;
                string nt = ((TextWidget)name).Text;
                if (!string.IsNullOrEmpty(nt))
                {
                    float est = TextUnitsW624(nb, nt) * fs / Math.Max(1f, own.FontSize);
                    if (est > 350f) fs = Math.Max(18, (int)Math.Floor(fs * 350f / est));
                }
                Scr624Ctx.Ink(own, KdInkB, fs);
                PzStrip(own);
                if (own.TextHorizontalAlignment != TextHorizontalAlignment.Center) own.TextHorizontalAlignment = TextHorizontalAlignment.Center;
                if (own.TextVerticalAlignment != TextVerticalAlignment.Center) own.TextVerticalAlignment = TextVerticalAlignment.Center;
            }
            var src = nb != null ? c.GameBrush(nb) : null;

            // obraz osady w ramie B
            c.Put(img, F624.ML, KdPad); c.Put(img, F624.MT, 8f); c.Put(img, F624.SW, iw); c.Put(img, F624.SH, ih);
            c.InsertBg(img, "kd_ff_frame", "krolestwo/frame_b", -8f, -8f, -8f, -8f);

            // wlasciciel na koniec rzedu (bez miejsca przed obrazem), przesuniety ponizej do sekcji OWNER
            var owner = c.FindById(hl, "OwnerButton");
            if (owner != null && ReferenceEquals(owner.ParentWidget, hl))
            {
                c.PutSibling(owner, hl.ChildCount - 1);
                c.Put(owner, F624.ML, 0f);
            }

            // statystyki: dwie kolumny, wiersze 70 j.
            c.Put(stats, F624.ML, KdColGap); c.Put(stats, F624.MT, KdSecH + 14f);
            int n = 0, mil = 0, eco = 0;
            for (int i = 0; i < stats.ChildCount; i++)
            {
                var item = stats.GetChild(i);
                if (item == null || Scr624Ctx.IsOurs(item) || !item.IsVisible) continue;
                bool econ = KdEcon(item, n);
                int row = econ ? eco++ : mil++;
                KdStatRow(c, item, n, econ, row, colW);
                n++;
            }
            float sxm = (Geom624.PosX(stats) - rx) * k, sym = (Geom624.PosY(stats) - ry) * k;
            if (sxm < 1f) sxm = sx0;
            float ex = sxm + colW + KdColGap;
            KdSec(c, r, "kd_ff_s_mil", "Military", src, sxm, sym - KdSecH - 10f, colW, show);
            KdSec(c, r, "kd_ff_s_eco", "Economy", src, ex, sym - KdSecH - 10f, colW, show);

            // wsie pod MILITARY
            Widget vTitle = null;
            for (int i = 0; i < div.ChildCount && vTitle == null; i++) { var ch = div.GetChild(i); if (ch is ListPanel && !KdUnder(grid, ch)) vTitle = ch; }
            string vt = "Villages";
            if (vTitle != null)
            {
                var tw = KdFirst(vTitle, w => w is TextWidget) as TextWidget;
                if (tw != null && !string.IsNullOrEmpty(tw.Text)) vt = tw.Text;
                c.PutVis(vTitle, false);
            }
            float vy = sym + mil * KdRowH + 24f;
            int nv = 0;
            for (int i = 0; i < grid.ChildCount; i++) { var t = grid.GetChild(i); if (t != null && t.IsVisible && !Scr624Ctx.IsOurs(t)) nv++; }
            KdSec(c, r, "kd_ff_s_vil", vt, src, sxm, vy, colW, show && nv > 0);
            float divTop = (Geom624.PosY(div) - ry) * k - div.PositionYOffset;
            c.Put(div, F624.PY, (float)Math.Round(vy + KdSecH + 12f - divTop));
            float divX = (Geom624.PosX(div) - rx) * k;
            c.PutHA(grid, HorizontalAlignment.Left);
            c.Put(grid, F624.ML, (float)Math.Round(sxm - divX));
            float cell = nv <= 3 ? Math.Min(140f, (float)Math.Floor(colW / 3f)) : (float)Math.Floor(colW / nv);
            float tile = Math.Min(120f, cell - 12f);
            c.PutMember(grid, "DefaultCellWidth", cell);
            c.PutMember(grid, "DefaultCellHeight", tile + 52f);
            c.PutMember(grid, "ColumnCount", Math.Max(1, (int)Math.Floor(colW / cell)));
            for (int i = 0; i < grid.ChildCount; i++)
            {
                var t = grid.GetChild(i);
                if (t == null || Scr624Ctx.IsOurs(t)) continue;
                if (t.HeightSizePolicy == SizePolicy.Fixed) { c.Put(t, F624.SW, tile); c.Put(t, F624.SH, tile); }
                for (int j = 0; j < t.ChildCount; j++)
                {
                    var ch = t.GetChild(j);
                    if (ch == null) continue;
                    if (ch is RichTextWidget || ch is TextWidget) c.Put(ch, F624.PY, tile + 6f);   // podpis 6 j. pod kaflem
                    else if (!(ch is BrushWidget) && ch.WidthSizePolicy == SizePolicy.Fixed && ch.SuggestedWidth >= 60f) { c.Put(ch, F624.SW, tile - 20f); c.Put(ch, F624.SH, tile - 20f); }
                }
            }

            // PROPOSAL pod ECONOMY: blok akcji gry przeniesiony (wyrownanie do lewej gory prawej czesci), koszt w srodku przycisku
            float py = sym + eco * KdRowH + 24f;
            KdSec(c, r, "kd_ff_s_pro", "Proposal", src, ex, py, colW, show && bottom.IsVisible);
            c.PutHA(bottom, HorizontalAlignment.Left); c.PutVA(bottom, VerticalAlignment.Top);
            c.Put(bottom, F624.ML, (float)Math.Round(ex)); c.Put(bottom, F624.MT, (float)Math.Round(py + KdSecH + 10f));
            c.Put(bottom, F624.MB, 0f); c.Put(bottom, F624.PY, 0f);
            KdProposal(c, r, ab, colW);
            float abH = Geom624.SizeY(ab) * k;

            // OWNER: naglowek, wlasciciel (przesuniecie). 299r4 (kryt-r3 R3-55): JEDEN herb 48 j. obok nazwy (bez grawera herbu - dwa herby),
            // nazwa najwyzej 2 linie z wielokropkiem, portret (gdy jest) 64 j. przed herbem
            c.RemoveBg("kd_ff_eng");
            float oy = rh - KdPad - 96f;
            float ohy = oy - KdSecH - 10f;
            float propEnd = py + KdSecH + 10f + abH + 12f;
            if (ohy < propEnd) { ohy = propEnd; oy = ohy + KdSecH + 10f; }
            KdSec(c, r, "kd_ff_s_own", "Owner", src, ex, ohy, colW, show && owner != null && owner.IsVisible);
            if (owner != null)
            {
                float ox = (Geom624.PosX(owner) - rx) * k - owner.PositionXOffset, oyy = (Geom624.PosY(owner) - ry) * k - owner.PositionYOffset;
                c.Put(owner, F624.PX, (float)Math.Round(ex + 24f - ox));
                c.Put(owner, F624.PY, (float)Math.Round(oy - oyy));
                KdOwnerB(c, owner, colW - 48f);
            }
            KdLogB("ff", "lenna wg makiety B - obraz " + iw.ToString("0") + "x" + ih.ToString("0") + " j., kolumny 2 x " + colW.ToString("0") + " j., wiersze "
                         + KdRowH.ToString("0") + " j., statystyk " + n + " (wojsko " + mil + ", gospodarka " + eco + "), wsi " + nv);
            return true;
        }

        private static PropertyInfo _kdStatType;
        private static Type _kdStatTypeT;

        /// <summary>Statystyka gospodarcza (Food, Prosperity, Loyalty) - z typu FiefStatTypeVisualBrushWidget.Type; bez niego wedlug kolejnosci gry (3..5).</summary>
        private static bool KdEcon(Widget item, int idx)
        {
            var icon = KdFirst(item, w => Scr624Ctx.IsType(w.GetType(), "FiefStatTypeVisualBrushWidget"));
            if (icon != null)
            {
                var t = icon.GetType();
                if (!ReferenceEquals(t, _kdStatTypeT)) { _kdStatTypeT = t; _kdStatType = t.GetProperty("Type", BindingFlags.Instance | BindingFlags.Public); }
                // stan pedzla = nazwa typu (style Clan.Fief.Stat.Type.Image: None, Wall, Garrison, Militia, Prosperity, Food, Loyalty, Security, Shipyard...)
                string st = icon.CurrentState;
                if (!string.IsNullOrEmpty(st) && st != "Default")
                    return st == "Food" || st == "Prosperity" || st == "Loyalty";
                object v = null;
                try { v = _kdStatType != null ? _kdStatType.GetValue(icon, null) : null; } catch { v = null; }
                if (v is int) { int n = (int)v; return n >= 4 && n <= 6; }   // Type to int (kolejnosc stylow pedzla jak wyzej)
            }
            return idx >= 3 && idx <= 5;
        }

        /// <summary>Wiersz statystyki (StatItem gry): kolumna colW, wysokosc 70 j., ikona 36 j., nazwa do lewej, wartosc w kolumnie 96 j. do prawej,
        /// zmiana obok, dwukropek ukryty, linia 1 j. u dolu; kolumna/wiersz przez przesuniecie od miejsca w liscie gry.</summary>
        private static void KdStatRow(Scr624Ctx c, Widget item, int idx, bool econ, int row, float colW)
        {
            c.PutWP(item, SizePolicy.Fixed); c.Put(item, F624.SW, colW);
            c.Put(item, F624.PX, econ ? colW + KdColGap : 0f);
            c.Put(item, F624.PY, (row - idx) * KdRowH);
            Widget swp = null;
            for (int i = 0; i < item.ChildCount && swp == null; i++) { var ch = item.GetChild(i); if (ch != null && !Scr624Ctx.IsOurs(ch) && !(ch is ListPanel)) swp = ch; }
            if (swp == null) return;
            c.PutWP(swp, SizePolicy.StretchToParent);
            if (swp.HeightSizePolicy == SizePolicy.Fixed) c.Put(swp, F624.SH, KdRowH);
            var line = c.InsertBg(swp, "kd_ff_rl" + idx, "krolestwo/rule", 0f, 0f, 0f, 0f, 0.9f, 0);
            if (line != null)
            {
                if (line.HeightSizePolicy != SizePolicy.Fixed) line.HeightSizePolicy = SizePolicy.Fixed;
                if (line.SuggestedHeight != 1f) line.SuggestedHeight = 1f;
                if (line.VerticalAlignment != VerticalAlignment.Bottom) line.VerticalAlignment = VerticalAlignment.Bottom;
            }
            ListPanel lp = null;
            for (int i = 0; i < swp.ChildCount && lp == null; i++) lp = swp.GetChild(i) as ListPanel;
            if (lp == null) return;
            c.PutWP(lp, SizePolicy.StretchToParent);
            float nameW = Math.Max(120f, colW - 36f - 14f - 96f - 12f - 70f);
            int ti = 0;
            for (int i = 0; i < lp.ChildCount; i++)
            {
                var ch = lp.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (!(ch is TextWidget || ch is RichTextWidget))
                {
                    if (ti == 0 && ch is BrushWidget)   // ikona typu
                    {
                        c.Put(ch, F624.SW, 36f); c.Put(ch, F624.MR, 14f);
                        c.PutHP(ch, SizePolicy.Fixed); c.Put(ch, F624.SH, 36f); c.PutVA(ch, VerticalAlignment.Center);
                    }
                    continue;
                }
                var bw = (BrushWidget)ch;
                switch (ti++)
                {
                    case 0:   // nazwa
                        c.PutWP(ch, SizePolicy.Fixed); c.Put(ch, F624.SW, nameW); c.PutMember(ch, "MaxWidth", nameW);
                        KdStatText(c, bw, TextHorizontalAlignment.Left);
                        break;
                    case 1:   // dwukropek
                        c.PutVis(ch, false);
                        break;
                    case 2:   // wartosc
                        c.PutWP(ch, SizePolicy.Fixed); c.Put(ch, F624.SW, 96f); c.PutMember(ch, "MaxWidth", 96f);
                        KdStatText(c, bw, TextHorizontalAlignment.Right);
                        break;
                    default:  // zmiana (+14) - kolor znaczeniowy z PzInk
                        c.Put(ch, F624.ML, 12f);
                        break;
                }
            }
        }

        private static void KdStatText(Scr624Ctx c, BrushWidget t, TextHorizontalAlignment ha)
        {
            var b = c.Own(t);
            if (b == null) return;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                if (Ink624.Lum(st.FontColor) > 0.45f && !(st.FontColor.Red > st.FontColor.Green + 0.25f)) st.FontColor = KdInkB;   // ostrzezenie (czerwien) zostaje dla PzInk
                if (st.FontSize != 22) st.FontSize = 22;
            }
            PzStrip(b);
            if (b.TextHorizontalAlignment != ha) b.TextHorizontalAlignment = ha;
            if (b.TextVerticalAlignment != TextVerticalAlignment.Center) b.TextVerticalAlignment = TextVerticalAlignment.Center;
        }

        /// <summary>Blok propozycji (ActionButtonsContainer): tekst na szerokosc kolumny, przycisk 300 x 48 j., koszt z ikona wplywu W SRODKU przycisku przy
        /// prawym brzegu (przesuniecie z pomiaru), napis przycisku przesuniety w lewo o szerokosc kosztu; koszt jasnym pismem na skorze.</summary>
        private static void KdProposal(Scr624Ctx c, Widget r, Widget ab, float colW)
        {
            Widget btnBox = null, cost = null;
            for (int i = 0; i < ab.ChildCount; i++)
            {
                var ch = ab.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (ch is TextWidget && ch.WidthSizePolicy == SizePolicy.Fixed) { c.Put(ch, F624.SW, colW); continue; }
                if (ch is ListPanel) { cost = ch; continue; }
                if (btnBox == null && !(ch is BrushWidget) && KdHasButton(ch)) btnBox = ch;
            }
            if (btnBox == null) return;
            if (btnBox.WidthSizePolicy == SizePolicy.Fixed) c.Put(btnBox, F624.SW, 300f);
            if (btnBox.HeightSizePolicy == SizePolicy.Fixed) c.Put(btnBox, F624.SH, 48f);
            // recenzja r3 (makieta B): Propose = czerwony wosk z pieczecia i ciemna wneka kosztu (krolestwo/btn_prop*, 300 x 48 j., wneka x 214..286)
            var btn = KdFirst(btnBox, w => w is ButtonWidget) as ButtonWidget;
            var pr = KdS(c, "btn_prop");
            bool wax = pr != null && btn != null;
            _kdPropBtn = wax ? btn : null;
            if (wax)
            {
                KdPlate(c.Own(btn), pr, KdS(c, "btn_prop_h"), KdS(c, "btn_prop_p"), KdS(c, "btn_prop_h"), KdS(c, "btn_prop_d"), null);
                // 299r4 (kryt-r3 R3-51, REGRESJA): InkPass panelu (KdPanel) robil z napisu atrament - ciemnobordowy na wosku (1,3:1); przycisk
                // wylaczony z InkPass (KdExcept), pismo #ead6a2 / najechane #fff0c8 / nieaktywne #b89a70
                _kdLight.Add(btn);
                KdPropInk(c, btn);
            }
            var label = btn != null ? KdFirst(btn, w => w is TextWidget) : null;
            if (cost == null || !cost.IsVisible)
            {
                if (wax && label != null && label.WidthSizePolicy == SizePolicy.StretchToParent) { c.Put(label, F624.ML, 52f); c.Put(label, F624.MR, 90f); }
                return;
            }
            float k = c.K;
            float cw = Geom624.SizeX(cost) * k, chh = Geom624.SizeY(cost) * k;
            float bx = Geom624.PosX(btnBox) * k, by = Geom624.PosY(btnBox) * k, bwid = Geom624.SizeX(btnBox) * k, bh = Geom624.SizeY(btnBox) * k;
            if (cw < 1f || bwid < 1f) return;
            float nx = Geom624.PosX(cost) * k - cost.PositionXOffset, ny = Geom624.PosY(cost) * k - cost.PositionYOffset;
            // z woskiem: koszt na srodku wneki (srodek 50 j. od prawego konca); bez - 18 j. od prawego konca jak dotad
            float cx = wax ? bx + bwid - 50f - cw / 2f : bx + bwid - 18f - cw;
            c.Put(cost, F624.PX, (float)Math.Round(cx - nx));
            c.Put(cost, F624.PY, (float)Math.Round(by + (bh - chh) / 2f - ny));
            // 299r4 (R3-51): koszt (506) byl atramentem na ciemnej wnece - niewidoczny; wylaczony z InkPass, jasne pismo
            _kdLight.Add(cost);
            KdPropInk(c, cost);
            if (label != null && label.WidthSizePolicy == SizePolicy.StretchToParent)
            {
                if (wax) { c.Put(label, F624.ML, 52f); c.Put(label, F624.MR, 90f); }
                else c.Put(label, F624.MR, (float)Math.Round(cw + 24f));
            }
        }

        private static ButtonWidget _kdPropBtn;   // Propose lenn w wosku B - KdButton (przeglad panelu) go nie nadpisuje

        // ---- POLITYKA (R2-37)

        private static Widget _kdPoSlider, _kdPoPct, _kdPoSp;

        /// <summary>R2-37: pasek poparcia - wypelnienie matowe wosk -> ochra -> ziel (krolestwo/support_fill), rama zelazna z kanalem (bar_frame) zamiast
        /// jaskrawego gradientu bez ramy; procent poparcia 8 j. NAD paskiem (byl pod uchwytem, na tekscie "Consider..."), pasek 36 j. nizej od tytulu.</summary>
        private static void KdPoliciesB(Scr624Ctx c, Widget p)
        {
            _kdPoSlider = _kdPoPct = _kdPoSp = null;
            KdSub(p);
            for (int i = 1; i < _kdDfs.Count; i++)
            {
                var w = _kdDfs[i];
                string bn = KdBrushName(c, w);
                if (bn == "Kingdom.Support.Fill" && _kdPoSlider == null) _kdPoSlider = w;
                else if (bn == "Kingdom.Support.Handle")
                    for (int j = 0; j < w.ChildCount; j++) { var t = w.GetChild(j); if (t is TextWidget) _kdPoPct = t; }
                else if (w.Id == "PolicyContent")
                    for (var x = w.ParentWidget; x != null && !ReferenceEquals(x, p); x = x.ParentWidget) if (x is ScrollablePanel) { _kdPoSp = x; break; }
            }
            _kdDfs.Clear();
            var fill = KdS(c, "support_fill");
            var frame = KdS(c, "bar_frame");
            if (_kdPoSlider != null && fill != null)
            {
                KdPlate(c.Own((BrushWidget)_kdPoSlider), fill, fill, fill, fill, fill, null);
                c.Put(_kdPoSlider, F624.MT, c.Orig(_kdPoSlider, F624.MT) + 30f);
                for (int j = 0; j < _kdPoSlider.ChildCount; j++)
                {
                    var f = _kdPoSlider.GetChild(j);
                    var s = f != null ? c.OrigSprite(f) : null;
                    if (s != null && s.Name != null && s.Name.EndsWith("progress_bar_frame", StringComparison.Ordinal) && frame != null) c.PutSpr(f, frame);
                }
            }
            if (_kdPoPct != null)
            {
                c.Put(_kdPoPct, F624.MT, 0f);
                c.Put(_kdPoPct, F624.PY, -10f);   // uchwyt 75 j. na suwaku 65 j. (gora -5 j.): napis ok. -15..7 j., kanal paska od 22 j. - 8 j. nad zelazna listwa (14 j.)
                var b = c.Own((BrushWidget)_kdPoPct);
                if (b != null) { Scr624Ctx.Ink(b, KdInkB, 20); PzStrip(b); }
            }
            // 299r4 (R3-55): odstep listy skutkow (herb 120 j. + EFFECTS) ustawia KdPoliciesRoomB z pomiaru
        }

        /// <summary>R2-37: sekcja "* EFFECTS *" nad lista skutkow (w kontenerze opisu, na dawnym miejscu gory listy) i grawer herbu krolestwa alfa 16%
        /// w pustym polu pod skutkami (pustka 450-700 j.).</summary>
        private static void KdPoliciesRoomB(Scr624Ctx c, Widget p)
        {
            var sp = _kdPoSp;
            if (sp == null || sp.ParentWidget == null || sp.ParentWidget is ListPanel) return;
            var box = sp.ParentWidget;
            float k = c.K, bw = Geom624.SizeX(box) * k;
            if (bw < 300f) return;
            float w = Math.Min(640f, bw - 80f);
            var title = KdFirst(box, x => x is TextWidget) as BrushWidget;
            // 299r4 (kryt-r3 R3-55): herb krolestwa 100x120 j. w kolorze pod opisem (nie grawer na skutkach), 24 j. pod nim "* EFFECTS *", lista
            // skutkow pod naglowkiem sekcji (MarginTop listy z wartosci gry + miejsce na herb i naglowek)
            c.RemoveBg("kd_po_eng");
            var nameP = c.FindById(c.Root, "KingdomNamePanel");
            var top = nameP != null ? nameP.ParentWidget : null;
            MaskedTextureWidget kb = null;
            if (top != null) for (int i = 0; i < top.ChildCount && kb == null; i++) kb = top.GetChild(i) as MaskedTextureWidget;
            float g = c.Orig(sp, F624.MT), hy = g + 8f;
            float sy = g - 4f;
            if (kb != null)
            {
                var e = KdEngrave(c, box, "kd_po_herb", kb, (float)Math.Round((bw - 100f) / 2f), hy, 100f, 120f, 1f, 0f);
                if (e != null) sy = hy + 120f + 24f;
            }
            KdSec(c, box, "kd_po_eff", "Effects", title != null ? c.GameBrush(title) : null, (float)Math.Round((bw - w) / 2f), sy, w, box.IsVisible);
            c.Put(sp, F624.MT, (float)Math.Round(sy + KdSecH + 8f));
            KdPoFullRows(c);
        }

        /// <summary>Recenzja r4 (R3-55): lista skutkow zjechala o herb 120 j. + EFFECTS - gdy skutki nie mieszcza sie w oknie listy, dol okna przyciety
        /// do konca ostatniego CALEGO wiersza (MarginBottom okna MyClipRect = gry + reszta); wiersze maja rozna wysokosc (1-3 linie), wiec z pomiaru
        /// pozycji wzgledem gory listy (niezalezne od przewiniecia). Gdy wszystko sie miesci - margines gry.</summary>
        private static void KdPoFullRows(Scr624Ctx c)
        {
            var sp = _kdPoSp;
            if (sp == null || !Geom624.Ok) return;
            Widget list = null;
            KdSub(sp);
            for (int i = 1; i < _kdDfs.Count && list == null; i++) if (_kdDfs[i].Id == "PolicyContent") list = _kdDfs[i];
            _kdDfs.Clear();
            var clip = list != null ? list.ParentWidget : null;
            if (clip == null || ReferenceEquals(clip, sp) || list.ChildCount == 0) return;
            float k = c.K, mb0 = c.Orig(clip, F624.MB);
            float h0 = Geom624.SizeY(clip) * k + (clip.MarginBottom - mb0);   // wysokosc okna przy marginesie gry
            float top = list.MarginTop, ly = Geom624.PosY(list);
            float cut = -1f, last = 0f;
            for (int i = 0; i < list.ChildCount; i++)
            {
                var r = list.GetChild(i);
                if (r == null || !r.IsVisible) continue;
                float bot = top + (Geom624.PosY(r) - ly + Geom624.SizeY(r)) * k;
                last = Math.Max(last, bot);
                if (bot <= h0 + 0.5f) cut = Math.Max(cut, bot);
            }
            float want = mb0;
            if (last > h0 + 0.5f && cut > 0f) want = (float)Math.Round(mb0 + (h0 - cut));
            if (Math.Abs(clip.MarginBottom - want) > 1f) c.Put(clip, F624.MB, want);
        }

        // ---- ARMIE (R2-36)

        /// <summary>R2-36: naglowek kolumny nazwy szerszy o 60 j.; siatka partii: komorka +24 j. (podpis), podpisy min. 15 j., puste sylwetki ukryte;
        /// pusta ikona oka (ShowOnMap bez opisu polozenia) ukryta.</summary>
        private static void KdArmiesB(Scr624Ctx c, Widget p)
        {
            KdSub(p);
            Widget grid = null;
            for (int i = 1; i < _kdDfs.Count; i++)
            {
                var w = _kdDfs[i];
                string bn = KdBrushName(c, w);
                if (bn == "Kingdom.Armies.Sort.1" && w.WidthSizePolicy == SizePolicy.Fixed) c.Put(w, F624.SW, c.Orig(w, F624.SW) + KdArmyNameExtra);
                else if (w.Id == "PartiesGrid") grid = w;
                else if (w.Id == "ShowOnMapButton")
                {
                    var par = w.ParentWidget;
                    bool empty = true;
                    if (par != null)
                        for (int j = 0; j < par.ChildCount; j++) { var t = par.GetChild(j) as RichTextWidget; if (t != null && !string.IsNullOrEmpty(t.Text)) empty = false; }
                    c.PutVis(w, !empty);
                }
            }
            _kdDfs.Clear();
            var g = grid as GridWidget;
            if (g == null) return;
            // 299r4 (kryt-r3 R3-55): komorka 120 x 140 j. - portret 84x64 j. u gory, podpis 16 j. najwyzej 2 linie z wielokropkiem 6 j. pod nim;
            // partia bez portretu - grawer tarczy (krolestwo/eng_crest) w miejscu portretu (pusta komorka byla bez obrazu)
            c.PutMember(g, "DefaultCellHeight", KdArmyCell);
            var crest = KdS(c, "eng_crest");
            int ti = 0;
            for (int i = 0; i < g.ChildCount; i++)
            {
                var tile = g.GetChild(i);
                if (tile == null || Scr624Ctx.IsOurs(tile)) continue;
                if (tile.HeightSizePolicy == SizePolicy.Fixed) c.Put(tile, F624.SH, KdArmyCell);
                float tw = tile.WidthSizePolicy == SizePolicy.Fixed ? tile.SuggestedWidth : 120f;
                bool has = true;
                for (int j = 0; j < tile.ChildCount; j++)
                {
                    var ch = tile.GetChild(j);
                    if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                    if (ch is TextWidget)
                    {
                        c.Put(ch, F624.SW, tw - 4f);
                        c.Put(ch, F624.PY, 72f);
                        c.PutMember(ch, "MaxHeight", 48f);
                        var b = c.Own((BrushWidget)ch);
                        if (b != null) foreach (var st in b.Styles) if (st != null && st.FontSize != 16) st.FontSize = 16;
                        KdFit2(c, (TextWidget)ch, tw - 4f);
                    }
                    else if (Scr624Ctx.IsType(ch.GetType(), "ImageIdentifierWidget"))
                    {
                        has = !string.IsNullOrEmpty(KdImageId(ch));
                        c.PutVis(ch, has);
                        c.Put(ch, F624.SW, 84f); c.Put(ch, F624.SH, 64f);
                        c.PutVA(ch, VerticalAlignment.Top); c.Put(ch, F624.MT, 2f);
                    }
                }
                // 299r5 (kryt-r4 R4-57: puste komorki partii mimo ImageId - portret bez obrazu): tarcza zawsze POD portretem (indeks 0) -
                // portret ja zakrywa, gdy sie rysuje; bez portretu widac tarcze
                c.RemoveBg("kd_ar_e" + ti);
                string key = "kd_ar_c" + ti++;
                if (crest == null) continue;
                var box = c.KBox(tile, key, 0);
                if (box == null) continue;
                Scr624Ctx.KPlace(box, (float)Math.Round((tw - 54f) / 2f), 2f, 54f, 64f);
                if (!box.IsVisible) box.IsVisible = true;
                var sp = c.KSpr(box, key + "_s", crest);
                if (sp != null)
                {
                    if (sp.WidthSizePolicy != SizePolicy.StretchToParent) sp.WidthSizePolicy = SizePolicy.StretchToParent;
                    if (sp.HeightSizePolicy != SizePolicy.StretchToParent) sp.HeightSizePolicy = SizePolicy.StretchToParent;
                    if (sp.AlphaFactor != 0.7f) sp.AlphaFactor = 0.7f;
                }
            }
        }

        private const float KdArmyCell = 140f;   // 299r4 (R3-55): komorka siatki partii armii

        /// <summary>R2-36: wiersz armii - kolumna nazwy szersza o 60 j. (wiersz tez), napis 16 j. od krawedzi, przyciety (ClipContents), najwyzej 2 linie
        /// pisma 19 j. z wielokropkiem (tekst gry przez PutMember - wylaczenie oddaje pelna nazwe).</summary>
        private static void KdArmyRow(Scr624Ctx c, Widget row)
        {
            if (row.WidthSizePolicy == SizePolicy.Fixed) c.Put(row, F624.SW, c.Orig(row, F624.SW) + KdArmyNameExtra);
            ListPanel lp = null;
            for (int i = 0; i < row.ChildCount && lp == null; i++) lp = row.GetChild(i) as ListPanel;
            if (lp == null) return;
            Widget nameBox = null;
            for (int i = 0; i < lp.ChildCount && nameBox == null; i++) { var ch = lp.GetChild(i); if (ch != null && !Scr624Ctx.IsOurs(ch)) nameBox = ch; }
            if (nameBox == null || nameBox.WidthSizePolicy != SizePolicy.Fixed) return;
            float w = c.Orig(nameBox, F624.SW) + KdArmyNameExtra;
            c.Put(nameBox, F624.SW, w);
            c.PutMember(nameBox, "ClipContents", true);
            TextWidget t = null;
            for (int i = 0; i < nameBox.ChildCount && t == null; i++) t = nameBox.GetChild(i) as TextWidget;
            if (t == null) return;
            c.Put(t, F624.ML, 16f); c.Put(t, F624.MR, 6f);
            var b = c.Own(t);
            if (b != null)
            {
                foreach (var st in b.Styles) if (st != null && st.FontSize != 19) st.FontSize = 19;
                if (b.TextHorizontalAlignment != TextHorizontalAlignment.Left) b.TextHorizontalAlignment = TextHorizontalAlignment.Left;
            }
            // recenzja r3 pkt 2: gra zmienila nazwe armii (nowy wodz itp.) - napis w widzecie inny niz ostatnio przez nas wpisany: to nowy oryginal
            // (zapis PutMember dostaje nazwe gry - wylaczenie oddaje biezaca, nie stara)
            var orig = c.OrigMember(t, "Text") as string;
            string ours;
            if (orig != null && _kdArmyTxt.TryGetValue(t, out ours) && !string.Equals(t.Text, ours, StringComparison.Ordinal))
            {
                orig = t.Text;
                c.MemberOrig(t, "Text", orig);
            }
            if (orig == null) orig = t.Text;
            if (string.IsNullOrEmpty(orig)) return;
            KdArmyPut(c, t, orig, w);
        }

        private static readonly Dictionary<TextWidget, string> _kdArmyTxt = new Dictionary<TextWidget, string>();

        private static void KdArmyPut(Scr624Ctx c, TextWidget t, string orig, float w)
        {
            string put = KdArmyCut(t, orig, w);
            if (!string.Equals(t.Text, put, StringComparison.Ordinal) || c.OrigMember(t, "Text") != null) c.PutMember(t, "Text", put);
            if (c.OrigMember(t, "Text") != null) _kdArmyTxt[t] = put;
        }

        private static string KdArmyCut(TextWidget t, string orig, float w)
        {
            float avail = (w - 22f) * 2f * 0.92f;   // 2 linie z zapasem na lamanie slow
            if (TextUnitsW624(t, orig) <= avail) return orig;
            int lo = 1, hi = orig.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (TextUnitsW624(t, orig.Substring(0, mid).TrimEnd() + "...") <= avail) lo = mid; else hi = mid - 1;
            }
            return orig.Substring(0, lo).TrimEnd(' ', ',') + "...";
        }

        /// <summary>R2-36: okno siatki partii w pelnych wierszach (gdy KdActionsInset go nie zmienial w tym przegladzie).</summary>
        private static void KdArmiesRoomB(Scr624Ctx c, Widget p)
        {
            var g = c.FindById(p, "PartiesGrid") as GridWidget;
            if (g == null) return;
            ScrollablePanel sp = null;
            for (var x = g.ParentWidget; x != null && !ReferenceEquals(x, p) && sp == null; x = x.ParentWidget) sp = x as ScrollablePanel;
            if (sp == null || sp.HeightSizePolicy != SizePolicy.Fixed) return;
            // 299r4 (R3-55): "* PARTIES *" na miejscu tytulu gry (ListPanel naglowka tuz przed oknem siatki), kreska gry schowana
            var spPar = sp.ParentWidget;
            if (spPar != null)
            {
                int si = spPar.GetChildIndex(sp);
                Widget head = null;
                for (int i = si - 1; i >= 0 && head == null; i--) { var ch = spPar.GetChild(i); if (ch is ListPanel && !Scr624Ctx.IsOurs(ch)) head = ch; }
                var title = head != null ? KdFirst(head, x => x is TextWidget) as BrushWidget : null;
                Widget div = null;
                if (head != null) for (int i = 0; i < head.ChildCount && div == null; i++) { var ch = head.GetChild(i); if (ch != null && !(ch is BrushWidget) && ch.Sprite != null && ch.Sprite.Name == "GradientDivider_9") div = ch; }
                if (title != null) KdSecOver(c, title, sp, "kd_ar_s_par", 560f, div);
            }
            float want = KdSnapRows(c, sp, sp.SuggestedHeight);
            if (Math.Abs(want - sp.SuggestedHeight) > 1f) c.Put(sp, F624.SH, want);
            if (Geom624.Ok && c.K > 0f && g.DefaultCellHeight >= 40f) KdWheelOn(c, sp, g.DefaultCellHeight / c.K);   // kolko o wiersz komorek
        }

        // ---- DYPLOMACJA (R2-35)

        /// <summary>R2-35: podpis kafla 6 j. pod ramka (Relationship Diplomacy: MarginTop 5), sekcje Wars/Alliances/Pacts co 24 j. (MarginTop 20).</summary>
        private static void KdDiplomacyB(Scr624Ctx c, Widget p)
        {
            KdSub(p);
            for (int i = 1; i < _kdDfs.Count; i++)
            {
                var w = _kdDfs[i];
                string bn = KdBrushName(c, w);
                if (bn == "Encyclopedia.SubPage.Element.Name.Text" && w.ParentWidget is ListPanel)
                {
                    var par = w.ParentWidget;
                    int at = par.GetChildIndex(w);
                    if (at > 0 && par.GetChild(at - 1) is ButtonWidget) c.Put(w, F624.MT, 6f);
                }
                else if (bn == "Kingdom.Wars.Stat.Name.Text")
                {
                    var box = w.ParentWidget;
                    if (box != null && !(box is ListPanel) && Math.Abs(c.Orig(box, F624.MT) - 20f) < 0.5f) c.Put(box, F624.MT, 24f);
                }
            }
            _kdDfs.Clear();
        }

        /// <summary>R2-35: okno Overview/Stats (Diplomacy: ScrollContainer 550 j.) konczy sie 16 j. NAD blokami akcji (opisy propozycji staly na herbach
        /// i podpisach) - tresc przewija sie w oknie; tytul frakcji co najmniej 16 j. od ikony skrzyzowanych mieczy (pismo mniejsze, gdy trzeba).</summary>
        private static void KdDiplomacyRoomB(Scr624Ctx c, Widget p)
        {
            float k = c.K;
            KdDiplomacySecB(c, p);   // 299r4 (R3-53)
            var sc = c.FindById(p, "ScrollContainer");
            if (sc != null && sc.IsVisible && sc.HeightSizePolicy == SizePolicy.Fixed)
            {
                var r = KdRightOf(p, sc);
                float blockTop = float.MaxValue;
                if (r != null)
                    for (int i = 0; i < r.ChildCount; i++)
                    {
                        var ch = r.GetChild(i);
                        if (ch == null || !ch.IsVisible || Scr624Ctx.IsOurs(ch) || ch.VerticalAlignment != VerticalAlignment.Bottom || KdUnder(sc, ch) || !KdHasButton(ch)) continue;
                        float h = Geom624.SizeY(ch);
                        if (h < 1f) continue;
                        blockTop = Math.Min(blockTop, Geom624.PosY(ch));
                    }
                if (blockTop < float.MaxValue)
                {
                    float h0 = c.Orig(sc, F624.SH);
                    float want = (float)Math.Floor((blockTop - Geom624.PosY(sc)) * k - KdEdge);
                    want = Math.Max(160f, Math.Min(h0, want));
                    if (Math.Abs(want - sc.SuggestedHeight) > 2f) c.Put(sc, F624.SH, want);
                }
            }
            // tytuly frakcji a ikona mieczy
            Widget icon = null;
            float pcx = Geom624.PosX(p) + Geom624.SizeX(p) * 0.5f, bestD = float.MaxValue;
            KdSub(p);
            for (int i = 1; i < _kdDfs.Count; i++)
            {
                var w = _kdDfs[i];
                if (w is BrushWidget || !w.IsVisible) continue;
                var s = c.OrigSprite(w);
                string sn = s != null ? s.Name : null;
                if (sn == null || sn.IndexOf("Diplomacy", StringComparison.OrdinalIgnoreCase) < 0 || (sn.IndexOf("war", StringComparison.OrdinalIgnoreCase) < 0 && sn.IndexOf("sword", StringComparison.OrdinalIgnoreCase) < 0)) continue;
                float d = Math.Abs(Geom624.PosX(w) + Geom624.SizeX(w) * 0.5f - pcx);
                if (d < bestD) { bestD = d; icon = w; }
            }
            var titles = new List<Widget>(2);
            for (int i = 1; i < _kdDfs.Count; i++)
            {
                var w = _kdDfs[i];
                if (w.Id != "NameAndDividerContainer") continue;
                for (int j = 0; j < w.ChildCount; j++) { var t = w.GetChild(j); if (t is TextWidget) { titles.Add(t); break; } }
            }
            _kdDfs.Clear();
            if (icon == null || titles.Count == 0) return;
            float il = Geom624.PosX(icon) * k - KdEdge, ir = (Geom624.PosX(icon) + Geom624.SizeX(icon)) * k + KdEdge;
            float it = Geom624.PosY(icon) * k, ib = it + Geom624.SizeY(icon) * k;
            for (int i = 0; i < titles.Count; i++)
            {
                var t = (BrushWidget)titles[i];
                float tl = Geom624.PosX(t) * k, tw = Geom624.SizeX(t) * k, tt = Geom624.PosY(t) * k, th = Geom624.SizeY(t) * k;
                if (tw < 1f || tt > ib || tt + th < it) continue;
                var g = c.GameBrush(t);
                int gs = g != null && g.FontSize > 0 ? g.FontSize : 30;
                var b = c.Own(t);
                if (b == null) continue;
                float cur = b.FontSize > 0 ? b.FontSize : gs;
                float wg = tw * gs / cur;   // szerokosc przy pismie gry
                float avail = tl + tw * 0.5f < (il + ir) * 0.5f ? il - tl : (tl + tw) - ir;
                int fs = wg > avail && avail > 40f ? Math.Max(18, (int)Math.Floor(gs * avail / wg)) : gs;
                foreach (var st in b.Styles) if (st != null && st.FontSize != fs) st.FontSize = fs;
                KeDipTitleCut(c, t, avail, wg * fs / gs);   // 299r5 (R4-57): przy pismie 18 nadal na mieczach - wielokropek
            }
        }

        // ------------------------------------------------------------ 299r4 (kryt-r3 R3-51..R3-55, paczka r4-s624-krol-encyk)

        private static readonly HashSet<Widget> _kdLight = new HashSet<Widget>();   // poddrzewa z jasnym pismem na ciemnym przycisku (bez InkPass/KdButton)
        private static readonly List<Widget> _kdTopB = new List<Widget>();          // obce przyciski gory (Storyline Wars) - srodek na wysokosci kartusza
        private static readonly Color KdPropOff = Color.ConvertStringToColor("#B89A70FF");   // R3-51: nieaktywne pismo na wosku/skorze (>= 3:1)
        private const float KdHeadCy = 68f;    // R3-52: srodek kartusza tytulu, Leave Kingdom i przyciskow gory (j. od gory ekranu, 1080p)
        private const float KdMedCx = 27f;     // R3-52: srodek medalionu kartusza od konca grafiki (krolestwo/cartouche_med, 2 px na j.)

        /// <summary>Sprite gry po nazwie (podmieniony przez warstwe globalna, gdy ta dziala); brak - null.</summary>
        private static Sprite GameSprite624(string n)
        {
            try { return UIResourceManager.SpriteData != null ? UIResourceManager.SpriteData.GetSprite(n) : null; } catch { return null; }
        }

        /// <summary>R3-51: pismo przycisku woskowego/skorzanego i kosztu w nim: #ead6a2, najechane #fff0c8, nieaktywne #b89a70, pelna alfa, bez obrysu.</summary>
        private static void KdPropInk(Scr624Ctx c, Widget w)
        {
            KdSub(w);
            for (int i = 0; i < _kdDfs.Count; i++)
            {
                var t = _kdDfs[i] as BrushWidget;
                if (t == null || !(t is TextWidget || t is RichTextWidget)) continue;
                var b = c.Own(t);
                if (b == null) continue;
                foreach (var st in b.Styles)
                {
                    if (st == null) continue;
                    var col = st.Name == "Disabled" ? KdPropOff : st.Name == "Hovered" || st.Name == "Pressed" ? KdLightHoverB : KdLightB;
                    if (st.FontColor != col) st.FontColor = col;
                    if (st.TextAlphaFactor != 1f) st.TextAlphaFactor = 1f;
                }
                PzStrip(b);
            }
            _kdDfs.Clear();
        }

        private static BrushWidget KdFirstBrush(Scr624Ctx c, Widget root, string brush)
        {
            KdSub(root);
            BrushWidget r = null;
            for (int i = 1; i < _kdDfs.Count && r == null; i++)
            {
                var bw = _kdDfs[i] as BrushWidget;
                if (bw != null && Scr624Ctx.BaseName(c.GameBrush(bw)) == brush) r = bw;
            }
            _kdDfs.Clear();
            return r;
        }

        /// <summary>R3-52 (naglowek wyjechal 30-40 j. w gore): po animacji wejscia nazwa krolestwa (z kartuszem), Leave Kingdom i obce przyciski gory
        /// maja srodek na y = 68 j. (kartusz 68 j. - 34 j. od gory, 12 j. nad zakladkami), portret przywodcy 16 j. od gory, LEADER 6 j. pod nim na
        /// ciemnej tabliczce; w kartuszu medaliony z herbem krolestwa (kolor, nie grawer) zamiast pieczeci. Przesuniecia PositionYOffset z pomiaru
        /// (zbiega sie: po przesunieciu roznica 0), z zapisem.</summary>
        private static void KdHeaderB(Scr624Ctx c, Widget top, Widget name, Widget kn, Widget leader, Widget abd)
        {
            if (!c.IntroDone || !Geom624.Ok || Math.Abs(top.PositionYOffset) > 0.5f) return;
            if (kn != null && kn.IsVisible) KdCenterY(c, kn, KdHeadCy);
            if (abd != null && abd.IsVisible) KdCenterY(c, abd, KdHeadCy);
            for (int i = _kdTopB.Count - 1; i >= 0; i--)
            {
                var w = _kdTopB[i];
                if (w == null || !KdUnder(w, top)) { _kdTopB.RemoveAt(i); continue; }
                if (w.IsVisible) KdCenterY(c, w, KdHeadCy);
            }
            if (leader != null && leader.VerticalAlignment == VerticalAlignment.Top)
            {
                float lmt = Math.Max(c.Orig(leader, F624.MT), 20f);   // 299r5 (R4-55): 20 j. od gory (16-24 wg krytyki)
                c.Put(leader, F624.MT, lmt);
                var lt = KdFirstBrush(c, top, "Clan.Leader.Text");
                if (lt != null && lt.VerticalAlignment == VerticalAlignment.Top && !(lt.ParentWidget is ListPanel))
                {
                    c.Put(lt, F624.MT, lmt + leader.SuggestedHeight + 6f);
                    c.InsertBgSibling(lt, "kd_leader_plate", "krolestwo/dark_plate", 3f);
                    KdLightText(c, lt, 20);
                }
            }
            var bg = c.OurBg("kd_cartouche");
            MaskedTextureWidget kb = null;
            for (int i = 0; i < top.ChildCount && kb == null; i++) kb = top.GetChild(i) as MaskedTextureWidget;   // KingdomBanner (pierwszy w TopPanel)
            // 299r5 (kryt-r4 R4-55: herb krolestwa i portret lidera od y 0-20 - uciete gora ekranu): oba w calosci, najwyzej 20 j. od gory
            KeMinTop(c, kb, 20f);
            KeMinTop(c, leader, 20f);
            if (bg == null || kb == null || KdS(c, "cartouche_med") == null || !ReferenceEquals(bg.ParentWidget, name)) return;
            float k = c.K;
            float bx = (Geom624.PosX(bg) - Geom624.PosX(name)) * k, by = (Geom624.PosY(bg) - Geom624.PosY(name)) * k;
            float bw = Geom624.SizeX(bg) * k, bh = Geom624.SizeY(bg) * k;
            if (bw < 160f || bh < 20f) return;
            float s = bh / KdCartH, mw = (float)Math.Round(26f * s), mh = (float)Math.Round(30f * s), off = KdMedCx * s;
            float my = (float)Math.Round(by + (bh - mh) / 2f);
            // nad kartuszem (medalion), pod napisem nazwy
            KdEngrave(c, name, "kd_med_l", kb, (float)Math.Round(bx + off - mw / 2f), my, mw, mh, 1f, 0f, name.GetChildIndex(bg) + 1);
            KdEngrave(c, name, "kd_med_r", kb, (float)Math.Round(bx + bw - off - mw / 2f), my, mw, mh, 1f, 0f, name.GetChildIndex(bg) + 1);
        }

        /// <summary>Srodek widzetu w pionie na cy j. od gory korzenia - PositionYOffset o roznice (dziala przy kazdym wyrownaniu), histereza 1 j.</summary>
        private static void KdCenterY(Scr624Ctx c, Widget w, float cy)
        {
            float k = c.K, h = Geom624.SizeY(w) * k;
            if (h < 1f || c.Root == null) return;
            float now = (Geom624.PosY(w) - Geom624.PosY(c.Root)) * k + h / 2f;
            float dy = cy - now;
            if (Math.Abs(dy) < 1f) return;
            c.Put(w, F624.PY, (float)Math.Round(w.PositionYOffset + dy));
        }

        /// <summary>R3-55: wlasciciel lenna - portret 64 j. (gdy jest), jeden herb 40x48 j., nazwa obok herbu najwyzej 2 linie z wielokropkiem (szerokosc w j.).</summary>
        private static void KdOwnerB(Scr624Ctx c, Widget owner, float w)
        {
            MaskedTextureWidget ban = null; Widget por = null; TextWidget nm = null;
            for (int i = 0; i < owner.ChildCount; i++)
            {
                var ch = owner.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (ban == null && ch is MaskedTextureWidget) ban = (MaskedTextureWidget)ch;
                else if (nm == null && ch is TextWidget) nm = (TextWidget)ch;
                else if (por == null && Scr624Ctx.IsType(ch.GetType(), "ImageIdentifierWidget")) por = ch;
            }
            float x = 0f;
            if (por != null)
            {
                bool has = !string.IsNullOrEmpty(KdImageId(por));
                c.PutVis(por, has);
                if (has)
                {
                    c.PutWP(por, SizePolicy.Fixed); c.PutHP(por, SizePolicy.Fixed);
                    c.Put(por, F624.SW, 64f); c.Put(por, F624.SH, 64f);
                    c.PutHA(por, HorizontalAlignment.Left); c.PutVA(por, VerticalAlignment.Center);
                    c.Put(por, F624.ML, 0f); c.Put(por, F624.MR, 0f); c.Put(por, F624.MT, 0f); c.Put(por, F624.MB, 0f);
                    x = 72f;
                }
            }
            if (ban != null)
            {
                c.PutWP(ban, SizePolicy.Fixed); c.PutHP(ban, SizePolicy.Fixed);
                c.Put(ban, F624.SW, 40f); c.Put(ban, F624.SH, 48f);
                c.PutHA(ban, HorizontalAlignment.Left); c.PutVA(ban, VerticalAlignment.Center);
                c.Put(ban, F624.ML, x); c.Put(ban, F624.MR, 0f); c.Put(ban, F624.MT, 0f); c.Put(ban, F624.MB, 0f);
                c.Put(ban, F624.PX, 0f); c.Put(ban, F624.PY, 0f);
                x += 52f;
            }
            if (nm == null) return;
            float tw = (float)Math.Floor(Math.Max(140f, w - x));
            c.PutHA(nm, HorizontalAlignment.Left); c.PutVA(nm, VerticalAlignment.Center);
            c.Put(nm, F624.PY, 0f); c.Put(nm, F624.ML, x); c.Put(nm, F624.SW, tw);
            var b = c.Own(nm);
            if (b != null)
            {
                foreach (var st in b.Styles) if (st != null && st.FontSize != 20) st.FontSize = 20;
                if (b.TextHorizontalAlignment != TextHorizontalAlignment.Left) b.TextHorizontalAlignment = TextHorizontalAlignment.Left;
            }
            KdFit2(c, nm, tw);
        }

        /// <summary>Napis gry najwyzej w 2 liniach szerokosci w j. - dluzszy uciety z wielokropkiem (PutMember z zapisem; zmiana tekstu przez gre = nowy oryginal).</summary>
        private static void KdFit2(Scr624Ctx c, TextWidget t, float w, int lines = 2)
        {
            if (t == null || w < 20f) return;
            var orig = c.OrigMember(t, "Text") as string;
            string ours;
            if (orig != null && _kdArmyTxt.TryGetValue(t, out ours) && !string.Equals(t.Text, ours, StringComparison.Ordinal))
            {
                orig = t.Text;
                c.MemberOrig(t, "Text", orig);
            }
            if (orig == null) orig = t.Text;
            if (string.IsNullOrEmpty(orig)) return;
            string put = KdCut(t, orig, w * lines * (lines > 1 ? 0.88f : 0.97f));
            if (!string.Equals(t.Text, put, StringComparison.Ordinal) || c.OrigMember(t, "Text") != null) c.PutMember(t, "Text", put);
            if (c.OrigMember(t, "Text") != null) _kdArmyTxt[t] = put;
        }

        internal static string KdCut(BrushWidget t, string orig, float avail)
        {
            if (TextUnitsW624(t, orig) <= avail) return orig;
            int lo = 1, hi = orig.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (TextUnitsW624(t, orig.Substring(0, mid).TrimEnd() + "...") <= avail) lo = mid; else hi = mid - 1;
            }
            return orig.Substring(0, lo).TrimEnd(' ', ',') + "...";
        }

        /// <summary>Naglowek sekcji makiety ("* MEMBERS *") NA MIEJSCU tytulu gry: nasz KdSec w najblizszym przodku, ktory nie jest ListPanel i nie ma
        /// szerokosci z dzieci, wysrodkowany na reference (np. caly naglowek kolumny), w pionie na tytule; tytul gry przezroczysty (zostaje w ukladzie),
        /// hide (kreska gry) - alfa 0. Tytul wylaczony z InkPass.</summary>
        private static Widget KdSecOver(Scr624Ctx c, BrushWidget title, Widget reference, string key, float w, Widget hide = null)
        {
            if (title == null || !Geom624.Ok) return null;
            var anc = title.ParentWidget;
            while (anc != null && (anc is ListPanel || anc.WidthSizePolicy == SizePolicy.CoverChildren)) anc = anc.ParentWidget;
            if (anc == null) return null;
            float k = c.K, aw = Geom624.SizeX(anc) * k;
            var rf = reference ?? title;
            if (aw < 100f || Geom624.SizeX(rf) < 0.5f || Geom624.SizeY(title) < 0.5f) return null;
            float cx = (Geom624.PosX(rf) - Geom624.PosX(anc)) * k + Geom624.SizeX(rf) * k / 2f;
            float cy = (Geom624.PosY(title) - Geom624.PosY(anc)) * k + Geom624.SizeY(title) * k / 2f;
            w = (float)Math.Floor(Math.Min(w, aw - 16f));
            float x = (float)Math.Round(Math.Max(0f, Math.Min(aw - w, cx - w / 2f)));
            string text = title is TextWidget ? ((TextWidget)title).Text : title is RichTextWidget ? ((RichTextWidget)title).Text : null;
            _kdLight.Add(title);
            var sec = KdSec(c, anc, key, text, c.GameBrush(title), x, (float)Math.Round(cy - KdSecH / 2f), w, title.IsVisible);
            var b = c.Own(title);
            if (b != null) foreach (var st in b.Styles) if (st != null && st.TextAlphaFactor != 0f) st.TextAlphaFactor = 0f;
            if (hide != null) c.Put(hide, F624.Alpha, 0f);
            return sec;
        }

        // ---- KLANY (R3-54)

        /// <summary>R3-54 (makieta B): prawa czesc klanow - nazwa na mosieznej tabliczce (jak lenna), poziom pod nia, herb klanu 80x96 j. (bez grawera -
        /// byla kopia herbu), MEMBERS / FIEFS jako naglowki sekcji makiety, bloki akcji: opisy najwyzej 2 linie, 24 j. od ramy, przyciski B (skora
        /// z mosiadzem) 44 j. z kosztem W SRODKU przycisku (jasne pismo).</summary>
        private static void KdClansRoomB(Scr624Ctx c, Widget p)
        {
            c.RemoveBg("kd_cl_eng");
            MaskedTextureWidget ban = null;
            KdSub(p);
            for (int i = 1; i < _kdDfs.Count && ban == null; i++)
            {
                var m = _kdDfs[i] as MaskedTextureWidget;
                if (m != null && Scr624Ctx.BaseName(c.GameBrush(m)) == "Kingdom.TornBanner.Big") ban = m;
            }
            _kdDfs.Clear();
            var cl = ban != null ? ban.ParentWidget as ListPanel : null;
            var r = cl != null ? cl.ParentWidget : null;
            if (cl == null || r == null || r is ListPanel) return;
            float k = c.K, rw = Geom624.SizeX(r) * k;
            if (rw < 500f) return;
            TextWidget name = null, tier = null;
            for (int i = 0; i < cl.ChildCount; i++)
            {
                var t = cl.GetChild(i) as TextWidget;
                if (t == null || Scr624Ctx.IsOurs(t)) continue;
                if (name == null) name = t; else if (tier == null) tier = t;
            }
            var plate = KdS(c, "name_plate");
            if (name != null && plate != null)
            {
                c.PutWP(name, SizePolicy.Fixed); c.Put(name, F624.SW, 400f);
                c.PutHP(name, SizePolicy.Fixed); c.Put(name, F624.SH, 48f);
                c.Put(name, F624.PY, -cl.MarginTop - 2f);
                var own = c.Own(name);
                if (own != null)
                {
                    KdPlate(own, plate, plate, plate, plate, plate, null);
                    int fs = 26;
                    string nt = name.Text;
                    if (!string.IsNullOrEmpty(nt))
                    {
                        float est = TextUnitsW624(name, nt) * fs / Math.Max(1f, own.FontSize);
                        if (est > 350f) fs = Math.Max(18, (int)Math.Floor(fs * 350f / est));
                    }
                    Scr624Ctx.Ink(own, KdInkB, fs);
                    PzStrip(own);
                    if (own.TextHorizontalAlignment != TextHorizontalAlignment.Center) own.TextHorizontalAlignment = TextHorizontalAlignment.Center;
                    if (own.TextVerticalAlignment != TextVerticalAlignment.Center) own.TextVerticalAlignment = TextVerticalAlignment.Center;
                }
            }
            if (tier != null) c.Put(tier, F624.MT, 6f);
            c.Put(ban, F624.SW, 80f); c.Put(ban, F624.SH, 96f); c.Put(ban, F624.MT, 8f);
            KdClanSec(c, c.FindById(r, "MembersList"), "kd_cl_s_mem");
            KdClanSec(c, c.FindById(r, "FiefsList"), "kd_cl_s_fief");
            int nb = KdClanActions(c, r, rw);
            KeClansB(c, p, r, ban, name, tier);   // 299r5 (R4-56)
            KdLogB("cl4", "klany wg makiety B - tabliczka nazwy, herb 80x96 j., sekcje MEMBERS/FIEFS, blokow akcji " + nb);
        }

        private static void KdClanSec(Scr624Ctx c, Widget list, string key)
        {
            if (list == null || !list.IsVisible) return;
            Widget head = null;
            for (int i = 0; i < list.ChildCount && head == null; i++) { var ch = list.GetChild(i); if (ch is ListPanel && !Scr624Ctx.IsOurs(ch)) head = ch; }
            if (head == null) return;
            var t = KdFirst(head, x => x is TextWidget) as BrushWidget;
            Widget div = null;
            for (int i = 0; i < head.ChildCount && div == null; i++)
            {
                var ch = head.GetChild(i);
                var s = ch != null && !(ch is BrushWidget) ? ch.Sprite : null;
                if (s != null && s.Name != null && s.Name.IndexOf("Divider", StringComparison.OrdinalIgnoreCase) >= 0) div = ch;
            }
            KdSecOver(c, t, head, key, Math.Min(520f, Geom624.SizeX(head) * c.K), div);
        }

        /// <summary>Bloki akcji klanow (ListPanel przy dole prawej czesci): szerokosc bloku z miejsca (24 j. od ramy z obu stron, max 260 j.), opis
        /// najwyzej 2 linie, przycisk B 44 j. (btn_b_main_*), koszt w przycisku przy prawym brzegu. Zwraca liczbe blokow.</summary>
        private static int KdClanActions(Scr624Ctx c, Widget r, float rw)
        {
            ListPanel row = null;
            for (int i = 0; i < r.ChildCount; i++)
            {
                var ch = r.GetChild(i) as ListPanel;
                if (ch != null && !Scr624Ctx.IsOurs(ch) && ch.VerticalAlignment == VerticalAlignment.Bottom && KdHasButton(ch)) row = ch;
            }
            if (row == null || !row.IsVisible) return 0;
            int nb = 0;
            for (int i = 0; i < row.ChildCount; i++) if (row.GetChild(i) is ListPanel) nb++;
            if (nb == 0) return 0;
            float bw = (float)Math.Floor(Math.Max(180f, Math.Min(260f, (rw - 2f * (KdFrameIn + 24f) - nb * 20f) / nb)));
            float k = c.K;
            var mn = c.A.Get("btn_b_main_normal");
            int blkN = 0;
            for (int i = 0; i < row.ChildCount; i++)
            {
                var blk = row.GetChild(i) as ListPanel;
                if (blk == null || Scr624Ctx.IsOurs(blk)) continue;
                TextWidget desc = null; Widget box = null; ListPanel cost = null;
                for (int j = 0; j < blk.ChildCount; j++)
                {
                    var ch = blk.GetChild(j);
                    if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                    if (desc == null && ch is TextWidget) desc = (TextWidget)ch;
                    else if (ch is ListPanel) cost = (ListPanel)ch;
                    else if (box == null && !(ch is BrushWidget) && KdHasButton(ch)) box = ch;
                }
                if (desc != null && desc.WidthSizePolicy == SizePolicy.Fixed) { c.Put(desc, F624.SW, bw); KdFit2(c, desc, bw); }
                if (box == null) continue;
                if (box.WidthSizePolicy == SizePolicy.Fixed) c.Put(box, F624.SW, bw);
                if (box.HeightSizePolicy == SizePolicy.Fixed) c.Put(box, F624.SH, 44f);
                var btn = KdFirst(box, x => x is ButtonWidget) as ButtonWidget;
                if (btn == null) continue;
                if (btn.WidthSizePolicy == SizePolicy.Fixed) c.Put(btn, F624.SW, bw);
                if (btn.HeightSizePolicy == SizePolicy.Fixed) c.Put(btn, F624.SH, 44f);
                // 299r5 (kryt-r4 R4-56: mosiadz z jasnym napisem 1,5:1, Donate Gold jaskrawy): pierwszy blok glowny, reszta wtorne (KeBtn, R4-10)
                float inset;
                bool lit = KeBtn(c, btn, blkN == 0 ? 0 : 1, out inset);
                blkN++;
                if (!lit && mn != null)
                {
                    var b = c.Own(btn);
                    KdPlate(b, mn, c.A.Get("btn_b_main_hover"), c.A.Get("btn_b_main_pressed"), c.A.Get("btn_b_main_hover"), mn, null);
                    KdDimDisabled(b);
                    _kdLight.Add(btn);
                    KdPropInk(c, btn);
                }
                var label = KdFirst(btn, x => x is TextWidget);
                if (cost == null || !cost.IsVisible) continue;
                float cw = Geom624.SizeX(cost) * k, chh = Geom624.SizeY(cost) * k;
                float bx = Geom624.PosX(btn) * k, by = Geom624.PosY(btn) * k, bwid = Geom624.SizeX(btn) * k, bh = Geom624.SizeY(btn) * k;
                if (cw < 1f || bwid < 1f) continue;
                float nx = Geom624.PosX(cost) * k - cost.PositionXOffset, ny = Geom624.PosY(cost) * k - cost.PositionYOffset;
                c.Put(cost, F624.PX, (float)Math.Round(bx + bwid - 16f - cw - nx));
                c.Put(cost, F624.PY, (float)Math.Round(by + (bh - chh) / 2f - ny));
                _kdLight.Add(cost);
                KdPropInk(c, cost);
                if (label != null && label.WidthSizePolicy == SizePolicy.StretchToParent) { c.Put(label, F624.ML, Math.Max(12f, inset)); c.Put(label, F624.MR, (float)Math.Round(cw + 24f)); }
            }
            return nb;
        }

        // ---- DYPLOMACJA (R3-53): sekcje WARS / ALLIANCES / PACTS

        /// <summary>R3-53: tytuly sekcji przegladu Diplomacy (Kingdom.Wars.Stat.Name.Text nad rzedem z kreska Encyclopedia\divider_vertical) jako
        /// naglowki makiety; pusty rzad (obie strony bez kafli) - kreska schowana, rzad 30 j. z napisem "None" wyblaklym atramentem.</summary>
        private static void KdDiplomacySecB(Scr624Ctx c, Widget p)
        {
            KdSub(p);
            _kdTmp.Clear();
            for (int i = 1; i < _kdDfs.Count; i++)
            {
                var w = _kdDfs[i];
                if (!(w is TextWidget) || !w.IsVisible || KdBrushName(c, w) != "Kingdom.Wars.Stat.Name.Text") continue;
                var box = w.ParentWidget;
                if (box == null || box is ListPanel || !(box.ParentWidget is ListPanel)) continue;
                _kdTmp.Add(w);
            }
            _kdDfs.Clear();
            int n = 0;
            for (int j = 0; j < _kdTmp.Count; j++)
            {
                var t = (BrushWidget)_kdTmp[j];
                var box = t.ParentWidget;
                var list = box.ParentWidget;
                int bi = list.GetChildIndex(box);
                var row = bi + 1 < list.ChildCount ? list.GetChild(bi + 1) as ListPanel : null;
                if (row == null) continue;
                Widget div = null;
                bool empty = true;
                for (int i = 0; i < row.ChildCount; i++)
                {
                    var ch = row.GetChild(i);
                    if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                    var sp = !(ch is BrushWidget) ? c.OrigSprite(ch) : null;
                    if (sp != null && sp.Name != null && sp.Name.IndexOf("divider_vertical", StringComparison.OrdinalIgnoreCase) >= 0) { div = ch; continue; }
                    if (ch is ListPanel) for (int q = 0; q < ch.ChildCount; q++) { var x = ch.GetChild(q); if (x != null && x.IsVisible && !Scr624Ctx.IsOurs(x)) { empty = false; break; } }
                }
                if (div == null) continue;   // nie przeglad Diplomacy (np. statystyki)
                string key = "kd_dp_s" + n;
                n++;
                var sec = KdSecOver(c, t, box, key, 560f);
                c.PutVis(div, !empty);
                c.Put(row, F624.MT, empty ? 30f : c.Orig(row, F624.MT));
                var anc = sec != null ? sec.ParentWidget : null;
                var nbx = anc != null ? c.KBox(anc, key + "_n") : null;
                if (nbx == null) continue;
                Scr624Ctx.KPlace(nbx, sec.MarginLeft, sec.MarginTop + KdSecH + 2f, sec.SuggestedWidth, 26f);
                bool vis = empty && sec.IsVisible;
                if (nbx.IsVisible != vis) nbx.IsVisible = vis;
                var nt = c.KText(nbx, key + "_nt", c.GameBrush(t), 18, Ink624.Faded);
                if (nt != null && nt.Text != "None") nt.Text = "None";
            }
            _kdTmp.Clear();
        }

        // ------------------------------------------------------------ 299r5 (kryt-r4 R4-52..R4-57, paczka r5-s624-krol-encyk)

        /// <summary>Nazwany sprite warstwy globalnej (Arm299\..., paczka glob-material R4-10..R4-12) - tylko, gdy to NASZ obrazek (warstwa wlaczona,
        /// grafika wczytana); inaczej null i ekran bierze grafike lokalna (krolestwo/...).</summary>
        internal static Sprite KeG299(string name)
        {
            Sprite s = null;
            try { s = GlobalSkin299.Named299(name); } catch { s = null; }
            return s != null && GlobalSkin299.IsOurs(s) ? s : null;
        }

        /// <summary>R4-10 (hierarchia przyciskow): kind 0 glowny, 1 wtorny, 2 niszczacy. Warstwa globalna Arm299\btn_* (gdy nasza); bez niej lokalnie:
        /// glowny/wtorny - skora B z mosiadzem (krolestwo/btn_dark*, medalion na lewym koncu), niszczacy - matowy wosk (krolestwo/btn_kill*).
        /// Pismo w przycisku #ead6a2 / najechane #fff0c8 / nieaktywne #b89a70 (KdPropInk, &gt;= 3:1), przycisk w _kdLight (bez atramentu InkPass).
        /// inset - wciecie napisu od lewego konca (medalion/pieczec), 0 przy grafice globalnej. false - brak grafiki (przycisk bez zmian).</summary>
        private static bool KeBtn(Scr624Ctx c, ButtonWidget btn, int kind, out float inset)
        {
            inset = 0f;
            if (btn == null) return false;
            string g = kind == 0 ? "btn_primary" : kind == 1 ? "btn_secondary" : "btn_destructive";
            Sprite n = KeG299(@"Arm299\" + g), h, p, d;
            if (n != null)
            {
                h = KeG299(@"Arm299\" + g + "_hover") ?? n;
                p = KeG299(@"Arm299\" + g + "_pressed") ?? n;
                d = KeG299(@"Arm299\btn_disabled") ?? n;
            }
            else
            {
                string l = kind == 2 ? "btn_kill" : "btn_dark";
                n = KdS(c, l);
                if (n == null) return false;
                h = KdS(c, l + "_h") ?? n; p = KdS(c, l + "_p") ?? n; d = KdS(c, l + "_d") ?? n;
                inset = kind == 2 ? 48f : 36f;
            }
            var b = c.Own(btn);
            if (b == null) return false;
            KdPlate(b, n, h, p, h, d, null);
            KdNoFlip(b);
            _kdLight.Add(btn);
            KdPropInk(c, btn);
            return true;
        }

        /// <summary>Herb bez godla (kod herbu = samo tlo, 10 liczb): pusty czerwony prostokat na zdjeciach (R4-52, R4-53, R4-56). Inny format kodu - false.</summary>
        internal static bool KeBlankBanner(MaskedTextureWidget m)
        {
            if (m == null) return false;
            string id = m.ImageId;
            if (string.IsNullOrEmpty(id)) return false;
            int dots = 0;
            for (int i = 0; i < id.Length; i++)
            {
                char ch = id[i];
                if (ch == '.') dots++;
                else if (!(ch >= '0' && ch <= '9') && ch != '-') return false;
            }
            return dots == 9;
        }

        /// <summary>Inicjal nazwy (bez "House "), pierwsza litera wielka; brak - null.</summary>
        internal static string KeInitialOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string s = System.Text.RegularExpressions.Regex.Replace(name, "<[^>]*>", "").Trim();
            if (s.StartsWith("House ", StringComparison.OrdinalIgnoreCase)) s = s.Substring(6).TrimStart();
            for (int i = 0; i < s.Length; i++) if (char.IsLetter(s[i])) return char.ToUpperInvariant(s[i]).ToString();
            return null;
        }

        /// <summary>Herb zastepczy (R4-52/R4-56): na herbie bez godla medalion B (ciemne pole, mosiezny rant) z inicjalem rodu #ead6a2 - nasz pojemnik
        /// w rodzicu herbu na jego prostokacie (pomiar). on=false albo brak inicjalu - pojemnik schowany. Rodzic ListPanel - nic.</summary>
        internal static void KeInitial(Scr624Ctx c, MaskedTextureWidget m, string key, string name, Brush font, bool on)
        {
            var host = m != null ? m.ParentWidget : null;
            if (host == null || host is ListPanel || c.A == null) return;
            string ini = on ? KeInitialOf(name) : null;
            bool vis = ini != null && font != null && m.IsVisible && Geom624.Ok;
            if (!vis) { var old = c.OurBg(key); if (old != null && old.IsVisible) old.IsVisible = false; return; }
            var box = c.KBox(host, key);
            if (box == null) return;
            float k = c.K, w = Geom624.SizeX(m) * k, h = Geom624.SizeY(m) * k;
            if (w < 12f || h < 12f) { if (box.IsVisible) box.IsVisible = false; return; }
            float x = (Geom624.PosX(m) - Geom624.PosX(host)) * k, y = (Geom624.PosY(m) - Geom624.PosY(host)) * k;
            float s = (float)Math.Round(Math.Min(w, h) * 0.62f);
            Scr624Ctx.KPlace(box, (float)Math.Round(x + (w - s) / 2f), (float)Math.Round(y + (h - s) / 2f - h * 0.04f), s, s);
            if (!box.IsVisible) box.IsVisible = true;
            var med = c.KSpr(box, key + "_m", c.A.Get("medallion_normal"));
            if (med != null)
            {
                if (med.WidthSizePolicy != SizePolicy.StretchToParent) med.WidthSizePolicy = SizePolicy.StretchToParent;
                if (med.HeightSizePolicy != SizePolicy.StretchToParent) med.HeightSizePolicy = SizePolicy.StretchToParent;
            }
            var t = c.KText(box, key + "_t", font, Math.Max(14, (int)Math.Round(s * 0.5f)), KdLightB);
            if (t != null && t.Text != ini) t.Text = ini;
        }

        /// <summary>Napis gry (TextWidget/RichTextWidget) w jednej linii szerokosci w j. - dluzszy z wielokropkiem (PutMember z zapisem; zmiana przez gre = nowy oryginal).</summary>
        private static readonly Dictionary<BrushWidget, string> _keTxt = new Dictionary<BrushWidget, string>();
        private static void KeFit1(Scr624Ctx c, BrushWidget t, float w)
        {
            if (t == null || w < 20f || !(t is TextWidget || t is RichTextWidget)) return;
            string cur = t is TextWidget ? ((TextWidget)t).Text : ((RichTextWidget)t).Text;
            var orig = c.OrigMember(t, "Text") as string;
            string ours;
            if (orig != null && _keTxt.TryGetValue(t, out ours) && !string.Equals(cur, ours, StringComparison.Ordinal)) { orig = cur; c.MemberOrig(t, "Text", orig); }
            if (orig == null) orig = cur;
            if (string.IsNullOrEmpty(orig) || orig.IndexOf('<') >= 0) return;
            string put = KdCut(t, orig, w);
            if (!string.Equals(cur, put, StringComparison.Ordinal) || c.OrigMember(t, "Text") != null) c.PutMember(t, "Text", put);
            if (c.OrigMember(t, "Text") != null) _keTxt[t] = put;
        }

        /// <summary>R4-57: bloki akcji (opis, przycisk, koszt pod nim - Disband 30, Make Peace 5000, Propose 154/100) w panelu p: przycisk wtorny B
        /// (KeBtn), koszt W SRODKU przycisku przy prawym koncu jasnym pismem, napis przycisku z wcieciem. Pomija Propose lenn w wosku (KdProposal)
        /// i przyciski juz ubrane w tym przegladzie (klany). Zwraca liczbe blokow.</summary>
        private static readonly List<Widget> _keBlk = new List<Widget>();
        private static int KeActionBlocks(Scr624Ctx c, Widget p)
        {
            _keBlk.Clear();
            KdSub(p);
            for (int i = 1; i < _kdDfs.Count; i++)
            {
                var lp = _kdDfs[i] as ListPanel;
                if (lp == null || Scr624Ctx.IsOurs(lp) || !lp.IsVisible || lp.StackLayout == null || lp.StackLayout.LayoutMethod != TaleWorlds.GauntletUI.Layout.LayoutMethod.VerticalTopToBottom) continue;
                _keBlk.Add(lp);
            }
            _kdDfs.Clear();
            int n = 0;
            for (int i = 0; i < _keBlk.Count; i++) if (KeBlock(c, (ListPanel)_keBlk[i], 1, -1f)) n++;
            _keBlk.Clear();
            return n;
        }

        /// <summary>Jeden blok akcji: dzieci [opis TextWidget], pojemnik z przyciskiem, ListPanel kosztu (TextWidget z liczba). kind - KeBtn; bw &gt; 0 - szerokosc
        /// przycisku (j.). false - to nie blok akcji.</summary>
        private static bool KeBlock(Scr624Ctx c, ListPanel blk, int kind, float bw)
        {
            Widget box = null; ListPanel cost = null;
            for (int j = 0; j < blk.ChildCount; j++)
            {
                var ch = blk.GetChild(j);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (box == null && !(ch is BrushWidget) && !(ch is ListPanel) && KdHasButton(ch)) box = ch;
                else if (box != null && cost == null && ch is ListPanel) cost = (ListPanel)ch;
            }
            if (box == null || cost == null) return false;
            TextWidget num = null;
            for (int j = 0; j < cost.ChildCount && num == null; j++) num = cost.GetChild(j) as TextWidget;
            if (num == null) return false;
            var btn = KdFirst(box, x => x is ButtonWidget) as ButtonWidget;
            if (btn == null || ReferenceEquals(btn, _kdPropBtn)) return false;
            if (bw > 0f)
            {
                if (box.WidthSizePolicy == SizePolicy.Fixed) c.Put(box, F624.SW, bw);
                if (btn.WidthSizePolicy == SizePolicy.Fixed) c.Put(btn, F624.SW, bw);
            }
            if (box.HeightSizePolicy == SizePolicy.Fixed) c.Put(box, F624.SH, 44f);
            if (btn.HeightSizePolicy == SizePolicy.Fixed) c.Put(btn, F624.SH, 44f);
            float inset;
            bool lit = KeBtn(c, btn, kind, out inset);
            var label = KdFirst(btn, x => x is TextWidget);
            if (!cost.IsVisible || !Geom624.Ok)
            {
                if (lit && label != null && label.WidthSizePolicy == SizePolicy.StretchToParent) c.Put(label, F624.ML, Math.Max(12f, inset));
                return true;
            }
            float k = c.K;
            float cw = Geom624.SizeX(cost) * k, chh = Geom624.SizeY(cost) * k;
            float bx = Geom624.PosX(btn) * k, by = Geom624.PosY(btn) * k, bwid = Geom624.SizeX(btn) * k, bh = Geom624.SizeY(btn) * k;
            if (cw < 1f || bwid < 1f) return true;
            float nx = Geom624.PosX(cost) * k - cost.PositionXOffset, ny = Geom624.PosY(cost) * k - cost.PositionYOffset;
            c.Put(cost, F624.PX, (float)Math.Round(bx + bwid - 16f - cw - nx));
            c.Put(cost, F624.PY, (float)Math.Round(by + (bh - chh) / 2f - ny));
            _kdLight.Add(cost);
            KdPropInk(c, cost);
            if (label != null && label.WidthSizePolicy == SizePolicy.StretchToParent)
            {
                c.Put(label, F624.ML, Math.Max(12f, inset));
                c.Put(label, F624.MR, (float)Math.Round(cw + 24f));
            }
            return true;
        }

        /// <summary>R4-55: gora widzetu najmniej minY j. od gory ekranu (w calosci widoczny) - PositionYOffset o roznice (zbiega sie, histereza 1 j.).</summary>
        private static void KeMinTop(Scr624Ctx c, Widget w, float minY)
        {
            if (w == null || c.Root == null || !Geom624.Ok || Geom624.SizeY(w) < 0.5f) return;
            float now = (Geom624.PosY(w) - Geom624.PosY(c.Root)) * c.K;
            if (now < minY - 1f) c.Put(w, F624.PY, (float)Math.Round(w.PositionYOffset + (minY - now)));
        }

        // ---- KLANY (R4-56)

        private static int _keFrameN;

        /// <summary>R4-56: portrety czlonkow w ramce B (pic_frame) bez czerwonych proporcow za nimi; okna siatek MEMBERS/FIEFS (gra: stale 440 j.) do
        /// zawartosci (min. 120 j.); w zwolnionym miejscu sekcja "* INFO *" (poziom rodu z gornego napisu, wplywy, czlonkowie, lenna z wybranego
        /// wiersza listy - podpisy z naglowkow kolumn gry); herb 80x96 j. w oprawie tarczy (crest_mount); herb bez godla - inicjal (KeInitial).</summary>
        private static void KeClansB(Scr624Ctx c, Widget p, Widget r, MaskedTextureWidget ban, TextWidget name, TextWidget tier)
        {
            float k = c.K;
            // portrety
            int n = 0;
            var grid = c.FindById(r, "MembersGridWidget");
            if (grid != null)
                for (int i = 0; i < grid.ChildCount; i++)
                {
                    var cell = grid.GetChild(i);
                    if (cell == null || Scr624Ctx.IsOurs(cell)) continue;
                    for (int j = 0; j < cell.ChildCount; j++)
                    {
                        var ch = cell.GetChild(j);
                        if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                        if (ch is MaskedTextureWidget) c.PutVis(ch, false);
                        else if (Scr624Ctx.IsType(ch.GetType(), "ImageIdentifierWidget") && !(cell is ListPanel)) { c.InsertBgSibling(ch, "kd_cl_pf" + n, "pic_frame", 3f); n++; }
                    }
                }
            for (int i = n; i < _keFrameN; i++) c.RemoveBg("kd_cl_pf" + i);
            _keFrameN = n;
            // herb w oprawie tarczy, herb bez godla - inicjal
            if (ban != null)
            {
                if (ban.ParentWidget != null && !(ban.ParentWidget is ListPanel)) c.InsertBgSibling(ban, "kd_cl_mount", "crest_mount", 10f);
                KeInitial(c, ban, "kd_cl_ini", name != null ? name.Text : null, name != null ? c.GameBrush(name) : null, KeBlankBanner(ban));
            }
            // okna siatek do zawartosci
            float bottom = 0f;
            bottom = Math.Max(bottom, KeFitGrid(c, r, grid));
            bottom = Math.Max(bottom, KeFitGrid(c, r, c.FindById(r, "FiefsGridWidget")));
            // INFO
            float actTop = float.MaxValue;
            for (int i = 0; i < r.ChildCount; i++)
            {
                var ch = r.GetChild(i) as ListPanel;
                if (ch != null && !Scr624Ctx.IsOurs(ch) && ch.IsVisible && ch.VerticalAlignment == VerticalAlignment.Bottom && KdHasButton(ch))
                    actTop = Math.Min(actTop, (Geom624.PosY(ch) - Geom624.PosY(r)) * k);
            }
            KeClanInfo(c, p, r, tier, bottom, actTop);
        }

        /// <summary>Okno siatki (przodek ListPanel o stalej wysokosci) do wysokosci siatki + 10 j. (120..wartosc gry). Zwraca dol okna wzgledem r (j.).</summary>
        private static float KeFitGrid(Scr624Ctx c, Widget r, Widget grid)
        {
            if (grid == null || !grid.IsVisible) return 0f;
            Widget box = grid.ParentWidget;
            while (box != null && !ReferenceEquals(box, r) && !(box is ListPanel && box.HeightSizePolicy == SizePolicy.Fixed)) box = box.ParentWidget;
            if (box == null || ReferenceEquals(box, r)) return 0f;
            float k = c.K, gh = Geom624.SizeY(grid) * k;
            float h0 = c.Orig(box, F624.SH);
            float want = (float)Math.Round(Math.Max(120f, Math.Min(h0, gh + 10f)));
            if (Math.Abs(box.SuggestedHeight - want) > 1f) c.Put(box, F624.SH, want);
            return (Geom624.PosY(box) - Geom624.PosY(r)) * k + want;
        }

        private static readonly List<string> _keInfo = new List<string>(4);
        private static readonly List<TextWidget> _keVals = new List<TextWidget>(8);
        // recenzja r5 pkt 7: kolumny INFO po Id strzalek sortowania gry (ClansPanel.xml), nie po kolejnosci napisow
        private static readonly string[] _keSortIds = { "InfluenceSortVisualWidget", "MembersSortVisualWidget", "FiefsSortVisualWidget" };

        private static void KeClanInfo(Scr624Ctx c, Widget p, Widget r, TextWidget tier, float top, float actTop)
        {
            _keInfo.Clear();
            Brush src = tier != null ? c.GameBrush(tier) : null;
            if (tier != null && !string.IsNullOrEmpty(tier.Text)) _keInfo.Add(tier.Text);
            // wybrany wiersz listy: napisy [nazwa, wplywy, czlonkowie, lenna]; podpisy: naglowki sortowania [typ, nazwa, wplywy, czlonkowie, lenna]
            var list = c.FindById(p, "ClanList");
            Widget sel = null;
            if (list != null) for (int i = 0; i < list.ChildCount && sel == null; i++) { var b = list.GetChild(i) as ButtonWidget; if (b != null && b.IsSelected) sel = b; }
            var sort = c.FindById(p, "SortController");
            if (sel != null && sort != null && Geom624.Ok)
            {
                // wartosci wiersza: napisy wybranego wiersza; kolumna = przycisk sortowania (rodzic podpisu ze strzalka o danym Id), do ktorego
                // wpada srodek napisu (szerokosci kolumn wiersza i naglowka gra bierze z tych samych stalych Kingdom.Clans.Sort.N.Width)
                _keVals.Clear();
                KdSub(sel);
                for (int i = 1; i < _kdDfs.Count; i++)
                {
                    var t = _kdDfs[i] as TextWidget;
                    if (t != null && !Scr624Ctx.IsOurs(t) && t.IsVisible && !string.IsNullOrEmpty(t.Text) && Geom624.SizeX(t) > 0.5f) _keVals.Add(t);
                }
                _kdDfs.Clear();
                for (int j = 0; j < _keSortIds.Length; j++)
                {
                    var vis = c.FindById(sort, _keSortIds[j]);
                    var lab = vis != null ? vis.ParentWidget as TextWidget : null;
                    var col = lab != null ? lab.ParentWidget : null;
                    if (col == null || Geom624.SizeX(col) < 1f) continue;
                    float x0 = Geom624.PosX(col), x1 = x0 + Geom624.SizeX(col);
                    TextWidget v = null;
                    for (int i = 0; i < _keVals.Count && v == null; i++)
                    {
                        float cx = Geom624.PosX(_keVals[i]) + Geom624.SizeX(_keVals[i]) / 2f;
                        if (cx >= x0 && cx <= x1) v = _keVals[i];
                    }
                    string l = (c.OrigMember(lab, "Text") as string) ?? lab.Text;
                    if (v == null || string.IsNullOrEmpty(l)) continue;
                    if (l.Length > 1 && l == l.ToUpperInvariant()) l = l.Substring(0, 1) + l.Substring(1).ToLowerInvariant();
                    _keInfo.Add(l + ": " + v.Text);
                }
                _keVals.Clear();
            }
            const float lineH = 28f;
            float rw = Geom624.SizeX(r) * c.K;
            float need = KdSecH + 8f + _keInfo.Count * lineH;
            float y = (float)Math.Round(top + 24f);
            bool show = src != null && _keInfo.Count >= 2 && top > 0f && rw > 300f && (actTop == float.MaxValue || y + need <= actTop - 16f);
            float w = Math.Min(520f, rw - 80f), x = (float)Math.Round((rw - w) / 2f);
            KdSec(c, r, "kd_cl_info", "Info", src, x, y, w, show);
            for (int i = 0; i < 6; i++)
            {
                string key = "kd_cl_info_l" + i;
                bool vis = show && i < _keInfo.Count;
                if (!vis) { var o = c.OurBg(key); if (o != null && o.IsVisible) o.IsVisible = false; continue; }
                var box = c.KBox(r, key);
                if (box == null) continue;
                Scr624Ctx.KPlace(box, x, y + KdSecH + 8f + i * lineH, w, lineH);
                if (!box.IsVisible) box.IsVisible = true;
                var t = c.KText(box, key + "_t", src, 20, KdInkB);
                if (t != null && t.Text != _keInfo[i]) t.Text = _keInfo[i];
            }
            // poziom rodu w INFO - gorny napis gry schowany (alfa pisma 0, zostaje w ukladzie)
            if (tier != null)
            {
                var b = c.Own(tier);
                if (b != null) foreach (var st in b.Styles) if (st != null) { float a = show ? 0f : 1f; if (st.TextAlphaFactor != a) st.TextAlphaFactor = a; }
            }
            _keInfo.Clear();
        }

        // ---- ARMIE (R4-57)

        /// <summary>R4-57: "Create Army" pod lista armii (ksztalt belki-trapezu na zdjeciu): z napisem - przycisk wtorny B 44 j. wysrodkowany, bez
        /// napisu - schowany.</summary>
        private static void KeCreateArmy(Scr624Ctx c, Widget p)
        {
            var par = c.FindById(p, "ManageArmyButtonParent");
            if (par == null) return;
            var btn = KdFirst(par, x => x is ButtonWidget) as ButtonWidget;
            var t = btn != null ? KdFirst(btn, x => x is TextWidget) as TextWidget : null;
            bool has = t != null && !string.IsNullOrEmpty(t.Text);
            c.PutVis(par, has);
            if (!has) return;
            float inset;
            if (!KeBtn(c, btn, 1, out inset)) return;
            c.PutWP(btn, SizePolicy.Fixed); c.PutHP(btn, SizePolicy.Fixed);
            c.Put(btn, F624.SW, 300f); c.Put(btn, F624.SH, 44f);
            c.PutHA(btn, HorizontalAlignment.Center); c.PutVA(btn, VerticalAlignment.Center);
            if (t.WidthSizePolicy == SizePolicy.StretchToParent) c.Put(t, F624.ML, Math.Max(12f, inset));
        }

        // ---- POLITYKA (R4-57)

        private static readonly Color KeBrass = Color.ConvertStringToColor("#A8823CFF");

        /// <summary>R4-57: punktory skutkow (MapMenuUnread@2x, biale) mosiezne 8 j.; nad naglowkiem grupy przypietym u dolu listy (Other Policies) zanik
        /// pergaminu 24 j. (fade_b) - ostatni wiersz ("Road Tolls") nie jest juz ciety twarda krawedzia.</summary>
        private static void KePoliciesB(Scr624Ctx c, Widget p)
        {
            KdSub(p);
            _keBlk.Clear();
            for (int i = 1; i < _kdDfs.Count; i++)
            {
                var w = _kdDfs[i];
                if (!(w is BrushWidget))
                {
                    var s = c.OrigSprite(w);
                    if (s != null && s.Name == "MapMenuUnread@2x") { c.PutCol(w, KeBrass); c.Put(w, F624.SW, 8f); c.Put(w, F624.SH, 8f); }
                    continue;
                }
                if (w is ButtonWidget && KdBrushName(c, w) == "Kingdom.Policy.Toggle.Tuple") _keBlk.Add(w);
            }
            _kdDfs.Clear();
            if (!Geom624.Ok) { _keBlk.Clear(); return; }
            float k = c.K;
            for (int i = 0; i < _keBlk.Count && i < 4; i++)
            {
                var tg = _keBlk[i];
                string key = "kd_po_fade" + i;
                ScrollablePanel sp = null;
                for (var x = tg.ParentWidget; x != null && sp == null && !ReferenceEquals(x, p); x = x.ParentWidget) sp = x as ScrollablePanel;
                var clip = sp != null ? sp.ClipRect : null;
                bool low = false;
                if (clip != null && tg.IsVisible)
                {
                    float cy = Geom624.PosY(clip), ch = Geom624.SizeY(clip), ty = Geom624.PosY(tg);
                    low = ch > 1f && ty - cy > ch * 0.5f;
                }
                var box = c.KBox(tg, key);
                if (box == null) continue;
                if (box.IsVisible != low) box.IsVisible = low;
                if (!low) continue;
                float tw = Geom624.SizeX(tg) * k;
                Scr624Ctx.KPlace(box, 0f, -24f, tw, 24f);
                var f = c.KSpr(box, key + "_s", c.A.Get("fade_b"));
                if (f != null)
                {
                    if (f.WidthSizePolicy != SizePolicy.StretchToParent) f.WidthSizePolicy = SizePolicy.StretchToParent;
                    if (f.HeightSizePolicy != SizePolicy.StretchToParent) f.HeightSizePolicy = SizePolicy.StretchToParent;
                }
            }
            _keBlk.Clear();
        }

        // ---- DYPLOMACJA (R4-57)

        /// <summary>R4-57: herby rodow stron (siatki Faction1/2OwnedClansBanners, gra: 10 kolumn po 35 j. - polowki tarcz ciete krawedzia okna) - liczba
        /// kolumn z szerokosci okna, ale nie mniej niz polowa herbow (najwyzej 2 rzedy w oknie 84 j., komorka mniejsza, gdy trzeba - recenzja r5 pkt 4); nazwy stron po zmniejszeniu pisma nadal za szerokie - jedna linia z wielokropkiem
        /// (miecze miedzy nazwami, nie na nich).</summary>
        private static void KeDiplomacyB(Scr624Ctx c, Widget p)
        {
            float k = c.K;
            for (int f = 1; f <= 2; f++)
            {
                var g = c.FindById(p, "Faction" + f + "OwnedClansBanners") as GridWidget;
                var clip = g != null ? g.ParentWidget : null;
                if (g == null || clip == null || !Geom624.Ok) continue;
                float cw = Geom624.SizeX(clip) * k - Math.Abs(g.PositionXOffset) - 2f;
                object ow = c.OrigMember(g, "DefaultCellWidth"), oh = c.OrigMember(g, "DefaultCellHeight");
                float cell = ow is float && (float)ow > 1f ? (float)ow : 35f, cellH = oh is float && (float)oh > 1f ? (float)oh : 42f;
                // recenzja r5 pkt 4: najwyzej 2 rzedy (okno gry 84 j. = 2 komorki) - kolumn co najmniej polowa herbow, a gdy sie nie mieszcza,
                // komorka i herb mniejsze (proporcja gry 35 x 42, herb 29 x 37), bez ciecia pionowego
                int n = 0;
                for (int i = 0; i < g.ChildCount; i++) { var ch = g.GetChild(i); if (ch != null && !Scr624Ctx.IsOurs(ch) && ch.IsVisible) n++; }
                int cols = Math.Max(Math.Max(3, Math.Min(10, (int)Math.Floor(cw / cell))), (n + 1) / 2);
                float sc = cw > 1f && cols * cell > cw ? Math.Max(0.5f, cw / (cols * cell)) : 1f;
                float wC = (float)Math.Floor(cell * sc), hC = (float)Math.Floor(Math.Min(cellH * sc, 42f));
                if (g.ColumnCount != cols) c.PutMember(g, "ColumnCount", cols);
                if (Math.Abs(g.DefaultCellWidth - wC) > 0.25f) c.PutMember(g, "DefaultCellWidth", wC);
                if (Math.Abs(g.DefaultCellHeight - hC) > 0.25f) c.PutMember(g, "DefaultCellHeight", hC);
                for (int i = 0; i < g.ChildCount; i++)
                {
                    var ch = g.GetChild(i);
                    if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                    var m = KdFirst(ch, x => x is MaskedTextureWidget);
                    if (m == null) continue;
                    if (sc < 1f) { c.Put(m, F624.SW, (float)Math.Floor(c.Orig(m, F624.SW) * sc)); c.Put(m, F624.SH, (float)Math.Floor(c.Orig(m, F624.SH) * sc)); }
                    else { c.Put(m, F624.SW, c.Orig(m, F624.SW)); c.Put(m, F624.SH, c.Orig(m, F624.SH)); }
                }
            }
        }

        /// <summary>Nazwa strony dalej szersza niz miejsce przy mieczach - jedna linia z wielokropkiem (wolane z KdDiplomacyRoomB).</summary>
        private static void KeDipTitleCut(Scr624Ctx c, BrushWidget t, float avail, float wAtMin)
        {
            if (avail > 40f && wAtMin > avail) KeFit1(c, t, avail - 4f);
        }

        // ------------------------------------------------------------ pedzle

        /// <summary>Plakietka: warstwa "Default" z naszym obrazkiem wedlug stanu (Default/Hovered/Pressed/Selected/Disabled), widoczna, bez modyfikatorow
        /// koloru gry i nakladek; pozostale warstwy ukryte; przesuniecia i poszerzenia zerowane. Tylko we WLASNYM klonie (Own). tint - kolor warstwy.</summary>
        private static void KdPlate(Brush b, Sprite n, Sprite h, Sprite p, Sprite sel, Sprite dis, Color? tint)
        {
            if (b == null || n == null) return;
            var col = tint ?? Color.White;
            foreach (var l in b.Layers) KdLayer(l, l != null && l.Name == "Default", n, col);
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                Sprite s = n;
                switch (st.Name)
                {
                    case "Hovered": s = h ?? n; break;
                    case "Pressed": s = p ?? n; break;
                    case "Selected": s = sel ?? n; break;
                    case "Disabled": s = dis ?? n; break;
                }
                foreach (var l in st.GetLayers()) KdLayer(l, l != null && l.Name == "Default", s, col);
            }
            Scr624Ctx.ZeroOffsets(b);
        }

        private static void KdLayer(IBrushLayerData l, bool keep, Sprite s, Color col)
        {
            if (l == null) return;
            if (!keep)
            {
                if (!l.IsHidden) l.IsHidden = true;
                if (l.AlphaFactor != 0f) l.AlphaFactor = 0f;
                return;
            }
            if (!ReferenceEquals(l.Sprite, s)) l.Sprite = s;
            if (l.IsHidden) l.IsHidden = false;
            if (l.AlphaFactor != 1f) l.AlphaFactor = 1f;
            if (l.ColorFactor != 1f) l.ColorFactor = 1f;
            if (l.HueFactor != 0f) l.HueFactor = 0f;
            if (l.SaturationFactor != 0f) l.SaturationFactor = 0f;
            if (l.ValueFactor != 0f) l.ValueFactor = 0f;
            if (l.Color != col) l.Color = col;
            if (l.OverlayMethod != BrushOverlayMethod.None) l.OverlayMethod = BrushOverlayMethod.None;
        }

        /// <summary>R3-53: warstwy pedzla (i stylow) bez odbicia - tylko zakladki gory krolestwa (Header.Tab.Right gry ma HorizontalFlip).</summary>
        private static void KdNoFlip(Brush b)
        {
            if (b == null) return;
            foreach (var l in b.Layers) { if (l == null) continue; if (l.HorizontalFlip) l.HorizontalFlip = false; if (l.VerticalFlip) l.VerticalFlip = false; }
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                foreach (var l in st.GetLayers()) { if (l == null) continue; if (l.HorizontalFlip) l.HorizontalFlip = false; if (l.VerticalFlip) l.VerticalFlip = false; }
            }
        }

        // ------------------------------------------------------------ ramka listy (BrushListPanel) - lokalny zapis

        private static bool KdBlpReady()
        {
            if (!_kdBlpTried)
            {
                _kdBlpTried = true;
                _kdBlpField = typeof(BrushListPanel).GetField("_clonedBrush", BindingFlags.Instance | BindingFlags.NonPublic);
                if (_kdBlpField == null || _kdBlpField.FieldType != typeof(Brush))
                {
                    _kdBlpField = null;
                    Log.Info(P + "krolestwo: pole BrushListPanel._clonedBrush nie istnieje - ramki list jak w grze.");
                }
            }
            return _kdBlpField != null;
        }

        private static bool KdOursFrame(BrushListPanel w)
        {
            for (int i = 0; i < _kdBlp.Count; i++) if (ReferenceEquals(_kdBlp[i].Key, w)) return true;
            return false;
        }

        /// <summary>Ramka Frame1Brush listy przezroczysta (lista stoi na arkuszu): wlasny klon w _clonedBrush, zapis klonu gry w _kdBlp.</summary>
        private static void KdHideFrame(BrushListPanel w)
        {
            if (!KdBlpReady()) return;
            int at = -1;
            for (int i = 0; i < _kdBlp.Count; i++) if (ReferenceEquals(_kdBlp[i].Key, w)) { at = i; break; }
            var cur = _kdBlpField.GetValue(w) as Brush;
            if (at >= 0)
            {
                if (ReferenceEquals(cur, _kdBlp[at].Value[1])) return;
                _kdBlp.RemoveAt(at);   // gra podmienila pedzel - nowy klon od jej pedzla
            }
            var game = cur ?? w.Brush;   // getter tworzy klon gry, gdy jeszcze go nie bylo
            cur = _kdBlpField.GetValue(w) as Brush;
            if (game == null) return;
            var mine = game.Clone();
            Scr624Ctx.HideLayers(mine);
            _kdBlpField.SetValue(w, mine);
            _kdBlp.Add(new KeyValuePair<BrushListPanel, Brush[]>(w, new[] { cur, mine }));
            try { w.OnBrushChanged(); } catch { }
        }

        private static void KdRestoreFrames()
        {
            if (_kdBlp.Count == 0) return;
            if (_kdBlpField != null)
                for (int i = 0; i < _kdBlp.Count; i++)
                {
                    var w = _kdBlp[i].Key;
                    try
                    {
                        if (!ReferenceEquals(_kdBlpField.GetValue(w), _kdBlp[i].Value[1])) continue;   // gra juz podmienila - jej zostaje
                        _kdBlpField.SetValue(w, _kdBlp[i].Value[0]);
                        w.OnBrushChanged();
                    }
                    catch { }
                }
            _kdBlp.Clear();
        }
    }

    internal sealed partial class Scr624Ctx
    {
        /// <summary>624y: widzet z listy kontroli linii (CheckClear) - np. Done krolestwa zostawiony w miejscu gry miedzy paskami (pod linia, bez kolizji).</summary>
        internal void Unwatch(Widget w)
        {
            for (int i = _watches.Count - 1; i >= 0; i--) if (ReferenceEquals(_watches[i].W, w)) _watches.RemoveAt(i);
        }

        // ------------------------------------------------------------ 299r3 (paczka s624-krol-encyk): nasze widzety bez obrazka - pojemnik, napis, sprite

        /// <summary>Pusty nasz widzet (pojemnik naglowka sekcji) w parent (nie ListPanel), na koncu dzieci albo pod index; ten sam klucz - ten sam widzet.
        /// Zarejestrowany jak tla (znika przy przywroceniu wygladu gry).</summary>
        internal Widget KBox(Widget parent, string key, int index = -1)
        {
            if (parent == null || A == null) return null;
            if (parent is ListPanel) { Miss("pojemnik '" + key + "' w ListPanel " + (parent.Id ?? "-")); return null; }
            Bg b;
            if (_bgs.TryGetValue(key, out b) && b.W != null && ReferenceEquals(b.W.ParentWidget, parent) && !b.Sibling) return b.W;
            if (b != null) Detach(b.W);
            var w = new Widget(parent.Context) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
            w.Id = OurPrefix + key;
            if (index < 0 || index >= parent.ChildCount) parent.AddChild(w); else parent.AddChildAtIndex(w, index);
            _bgs[key] = new Bg { W = w, Parent = parent };
            Changes++;
            return w;
        }

        /// <summary>Gotowy nasz widzet (np. grawer MaskedTextureWidget) wstawiony w parent pod index i zarejestrowany jak tlo.</summary>
        internal bool KAdopt(Widget parent, string key, Widget w, int index)
        {
            if (parent == null || w == null || parent is ListPanel) return false;
            Bg b;
            if (_bgs.TryGetValue(key, out b) && b != null) Detach(b.W);
            w.Id = OurPrefix + key;
            parent.AddChildAtIndex(w, Math.Max(0, Math.Min(index, parent.ChildCount)));
            _bgs[key] = new Bg { W = w, Parent = parent };
            Changes++;
            return true;
        }

        /// <summary>Uklad naszego widzetu: lewy gorny rog (x, y) w j. od rodzica, staly rozmiar; zmiana tylko przy roznicy &gt; 0,25 j.</summary>
        internal static void KPlace(Widget w, float x, float y, float wd, float h)
        {
            if (w == null) return;
            if (w.WidthSizePolicy != SizePolicy.Fixed) w.WidthSizePolicy = SizePolicy.Fixed;
            if (w.HeightSizePolicy != SizePolicy.Fixed) w.HeightSizePolicy = SizePolicy.Fixed;
            if (w.HorizontalAlignment != HorizontalAlignment.Left) w.HorizontalAlignment = HorizontalAlignment.Left;
            if (w.VerticalAlignment != VerticalAlignment.Top) w.VerticalAlignment = VerticalAlignment.Top;
            if (Math.Abs(w.MarginLeft - x) > 0.25f) w.MarginLeft = x;
            if (Math.Abs(w.MarginTop - y) > 0.25f) w.MarginTop = y;
            if (Math.Abs(w.SuggestedWidth - wd) > 0.25f) w.SuggestedWidth = wd;
            if (Math.Abs(w.SuggestedHeight - h) > 0.25f) w.SuggestedHeight = h;
        }

        /// <summary>Nasz napis (TextWidget bez myszy) w naszym pojemniku box: klon pedzla src (pismo gry), rozmiar size, kolor col, srodek, bez obrysu
        /// i poswiaty; rozciagniety na pojemnik. src null - napis bez pisma (pominiety).</summary>
        internal TextWidget KText(Widget box, string id, Brush src, int size, Color col)
        {
            if (box == null || src == null) return null;
            string wid = OurPrefix + id;
            for (int i = 0; i < box.ChildCount; i++) { var t0 = box.GetChild(i) as TextWidget; if (t0 != null && t0.Id == wid) return t0; }
            var t = new TextWidget(box.Context) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
            t.Id = wid;
            var br = src.Clone();
            _mine.Add(br);
            br.TextHorizontalAlignment = TextHorizontalAlignment.Center;
            br.TextVerticalAlignment = TextVerticalAlignment.Center;
            foreach (var st in br.Styles)
            {
                if (st == null) continue;
                st.FontSize = size;
                st.FontColor = col;
                st.TextGlowRadius = 0f; st.TextBlur = 0f; st.TextShadowOffset = 0f; st.TextOutlineAmount = 0f;
                st.TextAlphaFactor = 1f;
            }
            t.Brush = br;
            t.WidthSizePolicy = SizePolicy.StretchToParent;
            t.HeightSizePolicy = SizePolicy.StretchToParent;
            box.AddChild(t);
            Changes++;
            return t;
        }

        /// <summary>Nasz widzet z obrazkiem s w pojemniku box (romb, linia sekcji); s null - null.</summary>
        internal Widget KSpr(Widget box, string id, Sprite s)
        {
            if (box == null || s == null) return null;
            string wid = OurPrefix + id;
            for (int i = 0; i < box.ChildCount; i++) { var w0 = box.GetChild(i); if (w0 != null && w0.Id == wid) { if (!ReferenceEquals(w0.Sprite, s)) w0.Sprite = s; return w0; } }
            var w = new Widget(box.Context) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true, Sprite = s };
            w.Id = wid;
            box.AddChild(w);
            Changes++;
            return w;
        }
    }
}
