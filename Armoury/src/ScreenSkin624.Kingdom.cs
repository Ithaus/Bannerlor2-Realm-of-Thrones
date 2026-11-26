using System;
using System.Collections.Generic;
using System.Reflection;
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
                if (c.Skin) KdActionsInset(c, p, KdPanelIds[i]);   // 299r1: przyciski akcji i koszty nad rama arkusza (Propose/508, Disband, Make Peace)
                if (i == 1) { KdFiefsBind(c, p); if (c.Skin) KdFiefsText(c, p); KdFiefsFit(c); }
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
            if (_kdFfPanel != null && _kdFfPanel.IsVisible && c.Room && c.IntroDone) KdFiefsFit(c);   // recenzja 289: tylko z kluczem miejsca (jak RoomKingdom624)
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
            float cmt = 2f, cmb = 82f;
            if (cart == "band_title" && kn != null && kn.IsVisible && Geom624.Ok)
            {
                float k = c.K, nh = Geom624.SizeY(name) * k, th = Geom624.SizeY(kn) * k;
                if (nh > PlateH624 && th >= 1f)
                {
                    float cy = (Geom624.PosY(kn) - Geom624.PosY(name)) * k + th / 2f;
                    cmt = (float)Math.Round(cy - PlateH624 / 2f); cmb = (float)Math.Round(nh - cy - PlateH624 / 2f);
                }
            }
            PlateFix624(c, c.InsertBg(name, "kd_cartouche", cart, 120f, cmt, 120f, cmb), cart);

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
                    KdTab(c, a, t);
                }
            }
            else c.Miss("KingdomTabControlListPanel");

            if (abd != null)
            {
                var red = a.Get("btn_wax_red");
                for (int i = 0; i < abd.ChildCount; i++)
                {
                    var bw = abd.GetChild(i) as ButtonWidget;
                    if (bw == null) continue;
                    var b = c.Own(bw);
                    KdPlate(b, red, red, red, red, red, null);
                    KdGreyDisabled(b);   // recenzja 624k: nieaktywny - szary wosk (jasny napis gry czytelny), nie pergamin z jasnym napisem
                }
            }

            // nazwa atramentem na kartuszu; obce przyciski w TopPanel (ROT Storyline Wars - wstawka Append ZA KingdomNamePanel, rodzenstwo w TopPanel)
            KdNameAndExtras(c, a, top, name, kn, leader, abd, tabs);

            // 299r1: styl B - gora to ciemna skora: LEADER i inne napisy poza kartuszem/zakladkami/pieczecia jasne (atrament byl niewidoczny)
            _kdSkipName = name; _kdSkipTabs = tabs; _kdSkipAbd = abd;
            c.LeatherPass(top, _kdLeatherSkip);
            _kdSkipName = _kdSkipTabs = _kdSkipAbd = null;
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
                if (bn == "Kingdom.NameTitle.Text") { var nb = c.Own(bw); Scr624Ctx.Ink(nb, Ink624.Text); PzStrip(nb); continue; }   // 624z: bez obrysu 0,5 gry (plama)
                if (bn == "Clan.Leader.Text") { PzInkOne(c, bw, false); continue; }   // 624z: LEADER - bez rozmycia 0,5 gry
                // recenzja 624k: skrzynka nazwy (tabbar_long_namebox, ciemna) schowana - nazwa atramentem stoi na kartuszu, nie na ciemnym tle
                if (bn == "Kingdom.Name.Edit.Button") { Scr624Ctx.HideLayers(c.Own(bw)); continue; }
                if (!(w is ButtonWidget) || ReferenceEquals(w, leader)) continue;
                if ((kn != null && Under(w, kn)) || (abd != null && Under(w, abd)) || (tabs != null && Under(w, tabs))) continue;
                KdButton(c, a, (ButtonWidget)w);
                PzInk(c, w, null, true);
            }
            _kdTmp.Clear();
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

        private static void KdTab(Scr624Ctx c, ScreenSkinAssets624 a, ButtonWidget t)
        {
            var b = c.Own(t);
            if (b != null) KdPlate(b, a.Get("tab_normal"), a.Get("tab_hover"), a.Get("tab_selected"), a.Get("tab_selected"), a.Get("tab_normal"), null);
            for (int k = 0; k < t.ChildCount; k++)
            {
                var tw = t.GetChild(k) as BrushWidget;
                if (tw == null || !(tw is TextWidget || tw is RichTextWidget)) continue;
                var tb = c.Own(tw);
                if (tb == null) continue;
                Scr624Ctx.Ink(tb, Ink624.Text);
                PzStrip(tb);   // 624z: atrament bez obrysu gry
                var sel = tb.GetStyle("Selected");
                if (sel != null && sel.FontColor != Ink624.Rubric) sel.FontColor = Ink624.Rubric;
            }
        }

        private static void KdButton(Scr624Ctx c, ScreenSkinAssets624 a, ButtonWidget w)
        {
            KdPlate(c.Own(w), a.Get("btn_parch_normal"), a.Get("btn_parch_hover"), a.Get("btn_parch_pressed"), a.Get("btn_parch_hover"), a.Get("btn_parch_disabled"), null);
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
                    if (Scr624Ctx.BaseName(blp.ReadOnlyBrush) == "Frame1Brush" || KdOursFrame(blp)) KdHideFrame(blp);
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
        }

        /// <summary>InkPass: poddrzewa na ciemnym tle zostaja jasne (lista rozwijana Diplomacy, przycisk mapy armii).</summary>
        private static bool KdExcept(Widget w)
        {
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
    }
}
