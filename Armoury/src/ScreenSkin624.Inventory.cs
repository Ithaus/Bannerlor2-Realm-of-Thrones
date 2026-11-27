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
    /// 624 - EKRAN EKWIPUNKU / HANDLU (GauntletInventoryScreen, film "Inventory", korzen InventoryScreenWidget; plan 624 pkt 3.1).
    /// MIEJSCE NAD PASKIEM (RoomInventory624 - klucz ScreenRoom624 albo wyglad, kazdy styl paska): pole Search obu list przeniesione NAD liste
    /// (SetSiblingIndex(0) w ListPanel ...ListWidgetParent - pod naglowkiem zlota i wagi, nad naglowkami sortowania; zadna wysokosc paska go nie zaslania),
    /// lista i jej suwak MarginBottom 1 -&gt; 6 (ostatni wiersz nie wchodzi pod ramke), napis handlu/darowizny i ostrzezenia srodka nad przyciskami
    /// Cancel/Reset/Done (te i panele boczne podnosi baza - ApplyRoomBase). Wszystko do CheckClear (zdjecia autotestu).
    /// WYGLAD (ApplyInventory624 - klucz ScreenSkin624 + ScreenSkin624Inventory, pasek w stylu 1): len + arras u gory (Backdrop), panele boczne na
    /// pergaminie (pedzel Frame1.Broken.* ukryty we wlasnym klonie, tlo "sheet"), naglowek na wstedze ("band_title") z nazwa strony atramentem 32,
    /// ikony zlota/wagi/statkow drzeworytem, ostrzezenie wagi czerwienia, strzalki "kup/sprzedaj wszystko" atramentem, pole Search z wcieciem
    /// i lupa, naglowki sortowania na pasie pergaminu (wybrany - czerwien), wiersze na pergaminie (jasny/co drugi ciemniejszy/najechany/wybrany,
    /// CantUse z czerwonym nalotem 25%, skradzione ROT ze zlotym), miniatura na ciemnym okienku, nazwy atramentem (kolory jakosci na ciemne
    /// odpowiedniki), ceny w kolorach zysku na pergaminie, rozwiniecie wiersza na ciemniejszym pergaminie; wstega z imieniem bohatera.
    /// Wiersz (BrushListPanel Id=Main) NIE jest BrushWidget - wlasny klon w BrushListPanel._clonedBrush robi ten plik (InvOwnMain, zapis tutaj,
    /// przywracanie w ForgetInventory624 wolanym z RestoreAll przy zywej warstwie). Klon z pedzla FABRYKI (ClonedFrom klonu gry): InventoryItemTupleWidget
    /// sprawdza Brush.IsCloneRelated(DefaultBrush) - klon klonu gry nie bylby "pokrewny" i gra podmienialaby pedzel przy kazdej zmianie zestawu.
    /// Bez zmian: dymek porownania (InventoryTooltip ROT), scena 3D, sloty, filtry i przyciski zestawu, Cancel/Reset/Done (tylko margines - baza),
    /// latki ROT (RefreshInformationValues, patch2 - pedzel skradzionego przedmiotu) i nasz DiscardAskTranspiler (VM, nie widzety).
    /// 289 (zdjecie Jeffa): panele boczne szersze o InvGrow, jedna kolumna [InvPad, szer. - InvPad] dla wstegi, Search, naglowkow i listy z suwakiem
    /// (sznur scroll_track), naglowki jednym tlem, sheet_plain bez wezlow; wstega bohatera cala na ekranie; w gore idzie tylko dol prawej kolumny slotow.
    /// </summary>
    internal static partial class ScreenSkin624
    {
        private const string InvP = "ekwipunek";

        // ------------------------------------------------------------ miejsce nad paskiem

        static partial void RoomInventory624(Scr624Ctx c)
        {
            var root = c.Root;
            if (root == null) return;
            for (int side = 0; side < 2; side++)
            {
                var lp = c.FindById(root, side == 0 ? "OtherInventoryListWidgetParent" : "PlayerInventoryListWidgetParent");
                if (lp == null) { c.Miss("lista " + (side == 0 ? "lewa" : "prawa") + " (ListWidgetParent)"); continue; }
                var search = InvSearchOf(c, lp);
                if (search != null)
                {
                    c.PutSibling(search, 0);   // plan 0.1: SetSiblingIndex tylko tutaj (Search ekwipunku)
                    c.WatchClear(side == 0 ? "Search lewy" : "Search prawy", search);
                }
                else c.Miss("pole Search (SaveLoad.Search.Button) w " + lp.Id);
                var lw = c.FindById(lp, side == 0 ? "OtherInventoryListWidget" : "PlayerInventoryListWidget");
                if (lw == null) continue;
                // 289: dol listy i suwaka 12 j. nad dolem panelu (bylo 6) - ostatni wiersz konczy sie nad sznurem ramki (sheet_plain: sznur 5-9,5 j. od brzegu)
                var sp = c.FindById(lw, "InventoryListScrollablePanel");
                // 299r4 (R3-45): w stylu B okno listy = pelna liczba wierszy (reszta wysokosci pod lista, nad sznurem ramki) + przewijanie pelnymi
                // wierszami (PtSnapWatch - TickInventory624); bez pomiaru wiersza - jak dotad
                float baseMB = sp != null ? Math.Max(c.Orig(sp, F624.MB), InvPad) : InvPad, extra = 0f;
                if (sp != null && PtB(c))
                {
                    var inner = c.FindById(lw, "InnerPanel");
                    float pitch = PtPitchU(c, inner);
                    extra = PtFullRowsExtra(c, sp, baseMB, pitch);
                    PtSnapWatch(sp as ScrollablePanel, inner, 0);
                }
                if (sp != null) { c.Put(sp, F624.MB, baseMB + extra); c.WatchClear(side == 0 ? "lista lewa" : "lista prawa", sp); }
                var sb = c.FindById(lw, "Scrollbar");
                if (sb != null) c.Put(sb, F624.MB, Math.Max(c.Orig(sb, F624.MB), InvPad) + extra);
            }
            // srodek: napis handlu / darowizny i ostrzezenia nad przyciskami zamkniecia (baza stawia je na linii + 6)
            var close = FindCloseButtons(c, root);
            float k = c.Ctx != null && c.Ctx.CustomInverseScale > 0f ? c.Ctx.CustomInverseScale : 1f;
            float closeH = close != null && Geom624.Ok ? Geom624.SizeY(close) * k : 0f;
            if (closeH < 20f || closeH > 200f) closeH = 60f;
            // 299r5 (R4-42): oba panele z ta sama dolna krawedzia >= 24 j. nad pasem akcji (r4: 12 j.)
            if (PtB(c)) PtLevelPanels(c, c.FindById(root, "LeftPanel"), c.FindById(root, "RightPanel"));
            if (PtB(c) && close != null && Geom624.Ok && c.Line > 0f)
            {
                InvRoomB(c, root, close);   // 299r3 (R2-55): napisy i plakietka ostrzezenia 16 j. nad Done, waga i umiejetnosci nad Done
                return;
            }
            float above = c.Line + 6f + closeH + 8f;
            InvAbove(c, c.FindById(root, "TradeLabelContainer"), "TradeLabelContainer", above);
            InvAbove(c, c.FindById(root, "DonationLabelContainer"), "DonationLabelContainer", above);
            InvAbove(c, c.FindById(root, "WarningsAndSwapPlacesPanel"), "WarningsAndSwapPlacesPanel", above + 56f);
            InvWeight(c, root);
        }

        /// <summary>624z-baza: znaczek ciezaru postaci (sprite Inventory\WeightIcon 100x100, MarginTop 770 w RightEquipmentList; dol 1020 j. od gory przy
        /// 1080) wchodzil pod pasek (623z2: '484' w polowie zasloniety, takze w -off). 289: w gore idzie TYLKO dol kolumny - znaczek i widzet nad nim
        /// (48x63, MarginTop 700; MarginTop gry >= znaczek - 100), o tyle, ile znaczek wchodzi pod linie, najwyzej 50 j. (od banera MarginTop 600 dzieli je
        /// ok. 60 j.). Wczesniej szla cala kolumna (RightEquipmentList MT -48): pierwszy slot broni wchodzil na dolny sznur arrasu (y 128 przy 150)
        /// i stal wyzej niz helm w lewej kolumnie (y 175) - "uciete krzywo" na zdjeciu Jeffa 289. Reszte zglasza CheckClear.</summary>
        private static void InvWeight(Scr624Ctx c, Widget root)
        {
            var rel = c.FindById(root, "RightEquipmentList");
            if (rel == null || !Geom624.Ok || c.Line <= 0f) return;
            Widget wi = null;
            for (int i = 0; i < rel.ChildCount && wi == null; i++)
            {
                var ch = rel.GetChild(i);
                var sp = ch != null ? c.OrigSprite(ch) : null;
                if (sp != null && sp.Name == "Inventory\\WeightIcon") wi = ch;
            }
            if (wi == null || !wi.IsVisible || Geom624.SizeY(wi) < 1f) return;
            float k = c.K;
            float mtW = c.Orig(wi, F624.MT);
            float bottomGame = (Geom624.PosY(wi) + Geom624.SizeY(wi)) * k + (mtW - wi.MarginTop);   // dol bez naszego przesuniecia
            float over = bottomGame - (c.ScreenHU - c.Line - 2f);
            float up = (float)Math.Ceiling(Math.Min(50f, Math.Max(0f, over)));
            for (int i = 0; i < rel.ChildCount; i++)
            {
                var ch = rel.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                float mt = c.Orig(ch, F624.MT);
                if (ch == wi || mt >= mtW - 100f) c.Put(ch, F624.MT, mt - up);
            }
            c.WatchClear("wskaznik wagi", wi);
        }

        private static void InvAbove(Scr624Ctx c, Widget w, string name, float want)
        {
            if (w == null || c.Line <= 0f || !c.ParentAtBottom(w)) return;
            c.Put(w, F624.MB, Math.Max(c.Orig(w, F624.MB), want));
            c.WatchClear(name, w);
        }

        /// <summary>Pole Search listy: dziecko ListPanel ...ListWidgetParent z pedzlem gry SaveLoad.Search.Button (bez Id w prefabie).</summary>
        private static Widget InvSearchOf(Scr624Ctx c, Widget lp)
        {
            for (int i = 0; i < lp.ChildCount; i++)
            {
                var bw = lp.GetChild(i) as BrushWidget;
                if (bw != null && Scr624Ctx.BaseName(c.GameBrush(bw)) == "SaveLoad.Search.Button") return bw;
            }
            return null;
        }

        // ------------------------------------------------------------ wyglad

        private static readonly Func<Widget, bool> InvNoRows = w => w.Id == "InventoryListScrollablePanel";   // wiersze robi RowWatcher
        private static readonly Action<Scr624Ctx, Widget, int> InvRowStyle = InvRow;

        static partial void ApplyInventory624(Scr624Ctx c)
        {
            if (c.A == null || c.Mark == null) return;
            InvPrune(c);
            var scr = c.Mark.ParentWidget;   // MainLayout -> InventoryScreenWidget
            bool isScr = scr != null && Scr624Ctx.IsType(scr.GetType(), "InventoryScreenWidget");
            if (isScr) c.Backdrop(scr, 0, 0f);   // 291 (Jeff): za postacia komnata 3D gry jak w oryginale, bez lnu
            else c.Miss("InventoryScreenWidget nad MainLayout (tlo ekranu)");
            InvPanel(c, "LeftPanel", 0);
            InvPanel(c, "RightPanel", 1);
            InvCharacter(c);
            if (PtB(c))
            {
                InvApplyB(c);
                if (isScr) InvPennant(c, scr);
            }
        }

        // 299r4 (R3-42): proporzec z makiety - waski (72x430 j.), po lewej za postacia, miedzy lewa kolumna slotow a modelem; w drzewie TUZ PRZED
        // MainLayout (nad komnata/modelem 3D CharacterTableauWidget - pod nim bylby niewidoczny, bo tableau rysuje komnate - i pod slotami,
        // zakladkami i panelami). Bez myszy. Rozmiar staly, nie StretchToParent: zadnego tla na caly srodek (regresja r3: bordowa plyta 740x830).
        // Recenzja r4 pkt 2: proporzec lezy nad modelem 3D (tableau pod nim). Lewa kolumna slotow jedzie z panelem o InvSide (R3-43) do ok. 737 j.,
        // naramiennik ok. 830 - proporzec wezszy (60 j., 745..805 zamiast 736..808) i z alfa 0,85: obrocona postac albo bron drzewcowa przeswituje.
        private const float InvPenW = 60f, InvPenH = 430f, InvPenX = -185f, InvPenTop = 176f, InvPenAlpha = 0.85f;

        private static void InvPennant(Scr624Ctx c, Widget scr)
        {
            var w = c.InsertBg(scr, "inv_pennant", "party/pennant", 0f, InvPenTop, 0f, 0f, InvPenAlpha, scr.GetChildIndex(c.Mark));
            if (w == null) return;
            if (w.WidthSizePolicy != SizePolicy.Fixed) w.WidthSizePolicy = SizePolicy.Fixed;
            if (w.HeightSizePolicy != SizePolicy.Fixed) w.HeightSizePolicy = SizePolicy.Fixed;
            if (w.SuggestedWidth != InvPenW) w.SuggestedWidth = InvPenW;
            if (w.SuggestedHeight != InvPenH) w.SuggestedHeight = InvPenH;
            if (w.HorizontalAlignment != HorizontalAlignment.Center) w.HorizontalAlignment = HorizontalAlignment.Center;
            if (w.VerticalAlignment != VerticalAlignment.Top) w.VerticalAlignment = VerticalAlignment.Top;
            if (w.PositionXOffset != InvPenX) w.PositionXOffset = InvPenX;
            int mi = scr.GetChildIndex(c.Mark), wi = scr.GetChildIndex(w);
            if (mi >= 0 && wi > mi) w.SetSiblingIndex(mi);   // zawsze pod MainLayout (sloty, zakladki)
        }

        // 289: wspolna kolumna panelu bocznego. Wiersz listy ma stala szerokosc obrazka gry (Inventory\tuple_* 554 j.), panel gry 578 j. (554 + 24),
        // suwak gry 22 j. z lozyskiem Extend 20 - nie bylo miejsca na wciecie od sznura ramki: wstega 566 j. (6..572), Search 570 (4..574), naglowki
        // 583/579 j. (sprite'y header_button_*: 0..583 - poza ramka i poza ekranem po prawej), wiersze 22..576 / 2..556, suwak na sznurze.
        // Teraz panel i lista szersze o InvGrow, wszystko w kolumnie [InvPad, szerokosc - InvPad]: wstega, Search, naglowki = kolumna; wiersze 554 +
        // odstep 2 + suwak InvSb (sznur scroll_track z galka atramentu) = kolumna. Srodek (sloty, model) wezszy o 2 x InvGrow, sloty dalej 7 j. od panelu.
        private const float InvGrow = 14f, InvPad = 12f, InvSb = 12f;
        private const float InvTopDrop = 58f;   // 299r4 (R3-43): gora paneli bocznych nizej (gra: 25 j. od gory ekranu)
        private const float InvSide = 14f;      // 299r5 (R4-42): rama paneli 20 j. od boku ekranu (r4: 16 - na zdjeciu 12 px; gra: ok. 6 j.) - srodek wezszy o 2 x 14

        private static void InvPanel(Scr624Ctx c, string id, int side)
        {
            var p = c.FindById(c.Root, id) as BrushWidget;
            if (p == null) { c.Miss(id); return; }
            var b = c.Own(p);
            if (b != null) Scr624Ctx.HideLayers(b);
            c.Put(p, F624.SW, c.Orig(p, F624.SW) + InvGrow);
            // 299r4 (R3-43, regresja): gora panelu (wstega, zloto, waga) nizej o InvTopDrop - na zdjeciach r3 wiersz 0-60 z tekstem (ucieta gora)
            if (PtB(c)) c.Put(p, F624.MT, c.Orig(p, F624.MT) + InvTopDrop);
            if (PtB(c)) c.Put(p, side == 0 ? F624.ML : F624.MR, c.Orig(p, side == 0 ? F624.ML : F624.MR) + InvSide);
            // 289: sheet_plain (sznur bez okraglych wezlow w gornych rogach - "sheet" mial wezly 12..41 j. od rogu, wystawaly zza koncow wstegi)
            c.InsertBg(p, side == 0 ? "sheet_L" : "sheet_R", "sheet_plain", 0f, 0f, 0f, 0f, 1f, 0);
            Widget head = null, lp = null;
            string lpId = side == 0 ? "OtherInventoryListWidgetParent" : "PlayerInventoryListWidgetParent";
            for (int i = 0; i < p.ChildCount; i++)
            {
                var ch = p.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var spr = c.OrigSprite(ch);
                if (spr != null && spr.Name != null && spr.Name.StartsWith("Inventory\\header_", StringComparison.Ordinal)) c.PutVis(ch, false);   // ciemny naglowek gry
                else if (ch.Id == lpId) lp = ch;
                else if (ch is ListPanel && head == null) head = ch;
            }
            // wstega naglowka pod nazwa strony, zlotem i waga (wysokosc stala, od gory panelu)
            var band = c.InsertBg(p, side == 0 ? "head_L" : "head_R", "band_title", InvPad, 10f, InvPad, 0f, 1f, 1);
            Fix(band, 64f);
            if (head != null)
            {
                // tresc naglowka (zloto, waga, nazwa, strzalki; gra: MarginLeft/Right 10 od brzegu panelu) 12 j. wewnatrz wstegi
                c.Put(head, F624.ML, Math.Max(c.Orig(head, F624.ML), InvPad + 12f));
                c.Put(head, F624.MR, Math.Max(c.Orig(head, F624.MR), InvPad + 12f));
                InvHeader(c, head);
            }
            else c.Miss("naglowek panelu " + id);
            if (lp != null) InvList(c, lp, side);
            else c.Miss(lpId);
            c.InkPass(p, InvNoRows);
        }

        private static void Fix(Widget w, float h)
        {
            if (w == null) return;
            if (w.HeightSizePolicy != SizePolicy.Fixed) w.HeightSizePolicy = SizePolicy.Fixed;
            if (w.SuggestedHeight != h) w.SuggestedHeight = h;
            if (w.VerticalAlignment != VerticalAlignment.Top) w.VerticalAlignment = VerticalAlignment.Top;
        }

        private static readonly List<Widget> _invTmp = new List<Widget>();

        /// <summary>Naglowek panelu: nazwa strony atramentem 32, ikony drzeworytem, waga z ostrzezeniem czerwienia, strzalki "wszystko" atramentem.</summary>
        private static void InvHeader(Scr624Ctx c, Widget head)
        {
            _invTmp.Clear();
            _invTmp.AddRange(c.All(head));   // kopia - Own/PutSpr nie przechodza drzewa, ale lista All jest wspolna
            for (int i = 0; i < _invTmp.Count; i++)
            {
                var w = _invTmp[i];
                var bw = w as BrushWidget;
                if (bw == null)
                {
                    var s = c.OrigSprite(w);
                    string n = s != null ? s.Name : null;
                    if (n == "Inventory\\icon_gold") InvIcon(c, w, "icon_coin");
                    else if (n == "Inventory\\icon_inventory_weight") InvIcon(c, w, "icon_sack");
                    else if (n == "Map\\ship") InvIcon(c, w, "icon_ship");
                    continue;
                }
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == "InventoryHeaderFontBrush")
                {
                    var b = c.Own(bw);
                    bool kb = PtB(c);
                    if (b != null) { Scr624Ctx.Ink(b, Ink624.Text, kb ? 26 : 32); Unshade624(b); if (kb) ChBSerif(b); }   // 624z: bez czarnej poswiaty gry (Discard / ... Party zamazane)
                    if (kb) InvUpper(w as TextWidget);   // 299r5 (R4-41): nazwa strony na kartuszu kapitalikami B (bylo 'Discard' / 'Przemyslaw's Party')
                }
                else if (bn == "InventoryWeightFont" && PtB(c))
                {
                    // 299r5 (R4-41): liczniki ladownosci - odstep 6 j. miedzy liczba, '/' i pojemnoscia; styl Warned w rozmiarze stylu Default
                    // (bez FontSize w pedzlu gry ostrzezenie rysowalo sie wieksze niz zmierzony napis - '237' wchodzilo na '/')
                    var b = c.Own(bw);
                    if (b == null) continue;
                    var d0 = b.GetStyle("Default");
                    int fs = d0 != null && d0.FontSize > 0 ? d0.FontSize : (b.FontSize > 0 ? b.FontSize : 20);
                    foreach (var st in b.Styles) if (st != null && st.FontSize != fs) st.FontSize = fs;
                    c.Put(w, F624.MR, Math.Max(c.Orig(w, F624.MR), 6f));
                    if (w.MaxWidth > 0f && w.MaxWidth < 90f) c.PutMember(w, "MaxWidth", 90f);
                    if (!Scr624Ctx.IsType(w.GetType(), "WarningTextWidget")) continue;
                    Scr624Ctx.InkLight(b, Ink624.Text);
                    var stw = b.GetStyle("Warned");
                    if (stw != null)
                    {
                        stw.FontColor = Ink624.Rubric;
                        if (stw.AnimationMode != StyleAnimationMode.BasicTransition) stw.AnimationMode = StyleAnimationMode.BasicTransition;
                    }
                }
                else if (bn == "InventoryWeightFont" && Scr624Ctx.IsType(w.GetType(), "WarningTextWidget"))
                {
                    var b = c.Own(bw);
                    if (b == null) continue;
                    Scr624Ctx.InkLight(b, Ink624.Text);
                    var st = b.GetStyle("Warned");
                    if (st != null)
                    {
                        st.FontColor = Ink624.Rubric;
                        if (st.AnimationMode != StyleAnimationMode.BasicTransition) st.AnimationMode = StyleAnimationMode.BasicTransition;   // bez migania na bialo
                    }
                }
                else if (bn == "InventoryBuyAllButton" || bn == "InventorySellAllButton")
                {
                    var b = c.Own(bw);
                    if (b != null) Scr624Ctx.LayerColor(b, "Default", Ink624.Text);
                }
            }
            _invTmp.Clear();
        }

        private static void InvIcon(Scr624Ctx c, Widget w, string art)
        {
            var s = c.A.Get(art);
            if (s == null) { c.Miss("obrazek '" + art + "'"); return; }
            c.PutSpr(w, s);
        }

        /// <summary>Lista strony: Search z wcieciem i lupa, naglowki sortowania na pasie pergaminu, bez cieni gry, wiersze (RowWatcher).</summary>
        private static void InvList(Scr624Ctx c, Widget lp, int side)
        {
            var lw = c.FindById(lp, side == 0 ? "OtherInventoryListWidget" : "PlayerInventoryListWidget");
            if (lw == null) { c.Miss("lista " + (side == 0 ? "OtherInventoryListWidget" : "PlayerInventoryListWidget")); return; }
            // 289: lista (korzen InventoryList, SuggestedWidth = SidePanel.Width) szersza jak panel; kolumna [InvPad, lwW - InvPad]
            float lwW = c.Orig(lw, F624.SW) + InvGrow;
            c.Put(lw, F624.SW, lwW);
            float col = lwW - 2f * InvPad;
            var search = InvSearchOf(c, lp) as BrushWidget;
            if (search != null)
            {
                c.Put(search, F624.SW, col);   // gra: 570 j. wysrodkowane w 578 - teraz kolumna (wysrodkowane w lwW: brzegi InvPad)
                var b = c.Own(search);
                if (b != null) Scr624Ctx.HideLayers(b);
                // 299r4 (R3-45): w stylu B pole jak pole B (wglebiony pergamin w obwodce zelaza i mosiadzu, 9 wycinkow) - osobny klucz, zeby zmiana
                // stylu w sesji zbudowala tlo od nowa (InsertBg z tym samym kluczem oddaje stary widzet)
                bool sB = PtB(c) && c.A.Get("party/search_b") != null;
                string kOld = side == 0 ? "srch_L" : "srch_R", kNew = kOld + "_b";
                c.RemoveBg(sB ? kOld : kNew);
                c.InsertBg(search, sB ? kNew : kOld, sB ? "party/search_b" : "search_field", 0f, 4f, 0f, 4f, 1f, 0);
                var lens = c.InsertBg(search, side == 0 ? "lens_L" : "lens_R", "icon_lens", 0f, 0f, 0f, 0f, 1f, 1);
                if (lens != null)
                {
                    if (lens.WidthSizePolicy != SizePolicy.Fixed) lens.WidthSizePolicy = SizePolicy.Fixed;
                    if (lens.HeightSizePolicy != SizePolicy.Fixed) lens.HeightSizePolicy = SizePolicy.Fixed;
                    if (lens.SuggestedWidth != 30f) lens.SuggestedWidth = 30f;
                    if (lens.SuggestedHeight != 30f) lens.SuggestedHeight = 30f;
                    if (lens.HorizontalAlignment != HorizontalAlignment.Left) lens.HorizontalAlignment = HorizontalAlignment.Left;
                    if (lens.VerticalAlignment != VerticalAlignment.Center) lens.VerticalAlignment = VerticalAlignment.Center;
                    if (lens.MarginLeft != 16f) lens.MarginLeft = 16f;
                }
                for (int i = 0; i < search.ChildCount; i++)
                {
                    var ch = search.GetChild(i);
                    var et = ch as EditableTextWidget;
                    if (et == null) continue;
                    c.Put(et, F624.ML, Math.Max(c.Orig(et, F624.ML), 54f));
                    // recenzja: SaveLoad.Search.InputText ma pismo #F9EAD2 (EditableTextWidget to nie TextWidget - InkPass go nie lapie) - na search_field atrament
                    var eb = c.Own(et);
                    if (eb != null) Scr624Ctx.InkLight(eb, Ink624.Text);
                    // 299r5 (R4-41): pole B - napis 20 j. w osi pola (gra 28: 'Search...' wiekszy niz nazwy w wierszach)
                    if (eb != null && sB) foreach (var st in eb.Styles) if (st != null && st.FontSize != 20) st.FontSize = 20;
                    break;
                }
            }
            // wiersze (stale 554 j.) przy wewnetrznym brzegu kolumny, suwak przy zewnetrznym (gra: wiersze lewej listy do prawej, suwak z lewej)
            var sp = c.FindById(lw, "InventoryListScrollablePanel");
            if (sp != null)
            {
                if (sp.HorizontalAlignment == HorizontalAlignment.Right) c.Put(sp, F624.MR, InvPad);
                else c.Put(sp, F624.ML, InvPad);
                if (PtB(c))
                {
                    PtFade(c, lw, sp as ScrollablePanel, side == 0 ? "inv_fade_l" : "inv_fade_r", null);   // 299r5 (R4-42): zanik 24 j. na dole listy
                    PtFade(c, lw, sp as ScrollablePanel, side == 0 ? "inv_fade_lt" : "inv_fade_rt", null, true);   // recenzja r5 pkt 3: i u gory
                }
            }
            else c.Miss("InventoryListScrollablePanel");
            var sb = c.FindById(lw, "Scrollbar");
            if (sb != null) InvScroll(c, sb, side);
            else c.Miss("suwak listy (Scrollbar)");
            for (int i = 0; i < lw.ChildCount; i++)
            {
                var ch = lw.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var s = c.OrigSprite(ch);
                if (s != null && s.Name == "Inventory\\dropshadow_for_header") c.PutVis(ch, false);   // ciemne cienie na pergaminie
            }
            var heads = lw.FindChild("Headers");
            if (heads != null) InvSort(c, heads, col);
            else c.Miss("Headers listy");
            var inner = c.FindById(lw, "InnerPanel");
            if (inner != null) c.Rows(side == 0 ? "invL" : "invR", inner, InvRowStyle);
            else c.Miss("InnerPanel listy");
        }

        /// <summary>289: suwak listy w kolumnie: szerokosc InvSb, InvPad od brzegu; lozysko i stopery gry (ciemny pas z Extend 20-22 na sznurze ramki,
        /// widoczny takze przy pustej liscie - ScrollbarBlocker) ukryte; na suwaku gry (chowa go AutoHideScrollBars) sznur scroll_track i galka atramentu.</summary>
        private static void InvScroll(Scr624Ctx c, Widget sb, int side)
        {
            c.Put(sb, F624.SW, InvSb);
            if (sb.HorizontalAlignment == HorizontalAlignment.Right) c.Put(sb, F624.MR, InvPad);
            else c.Put(sb, F624.ML, InvPad);
            BrushWidget bar = null;
            for (int i = 0; i < sb.ChildCount; i++)
            {
                var ch = sb.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (bar == null && Scr624Ctx.IsType(ch.GetType(), "ScrollbarWidget")) bar = ch as BrushWidget;
                else c.PutVis(ch, false);   // scroller_stop_top/bottom, ScrollbarBlocker
            }
            if (bar == null) { c.Miss("ScrollbarWidget w suwaku listy"); return; }
            c.Put(bar, F624.SW, InvSb);
            // recenzja 289: ScrollbarWidget gry ma MarginTop/Bottom = wysokosc stoperow (Stopper.Top/Bottom); stopery schowane - sznur i bieg galki
            // od gornej do dolnej krawedzi listy (te same MarginTop/Bottom co InventoryListScrollablePanel), bez odstepu na koncach
            c.Put(bar, F624.MT, 0f);
            c.Put(bar, F624.MB, 0f);
            var bb = c.Own(bar);
            if (bb != null) Scr624Ctx.HideLayers(bb);   // Scrollbar.Vertical: scroller_bed, Extend 20
            c.InsertBg(bar, side == 0 ? "sbtr_L" : "sbtr_R", "scroll_track", 2f, 0f, 2f, 0f, 1f, 0);
            for (int i = 0; i < bar.ChildCount; i++)
            {
                var h = bar.GetChild(i) as BrushWidget;
                if (h == null || Scr624Ctx.IsOurs(h)) continue;
                c.Put(h, F624.SW, InvSb);
                var hb = c.Own(h);
                if (hb != null) { InvPlain(hb); Scr624Ctx.ZeroOffsets(hb); Scr624Ctx.LayerColor(hb, "Default", Ink624.Text); }
            }
        }

        /// <summary>Naglowki sortowania: pas [InvPad, InvPad + col] (gra: od 0, suma sprite'ow 583/579 j. - poza ramka); szerokosci przyciskow
        /// proporcjonalnie do gry, ostatni domyka do kolumny. Jedno tlo dla wszystkich (wybrany naglowek - tylko strzalka; wczesniej row_sel = inne tlo "Type").</summary>
        private static void InvSort(Scr624Ctx c, Widget heads, float col)
        {
            var bar = c.A.Get("sort_bar");
            var hov = c.A.Get("row_hover");
            c.Put(heads, F624.ML, InvPad);
            c.Put(heads, F624.MR, InvPad);
            float sum = 0f;
            int last = -1;
            for (int i = 0; i < heads.ChildCount; i++)
            {
                var ch = heads.GetChild(i);
                if (ch == null || !Scr624Ctx.IsType(ch.GetType(), "SortButtonWidget")) continue;
                sum += c.Orig(ch, F624.SW);
                last = i;
            }
            float used = 0f;
            for (int i = 0; i < heads.ChildCount; i++)
            {
                var sb = heads.GetChild(i) as BrushWidget;
                if (sb == null || !Scr624Ctx.IsType(sb.GetType(), "SortButtonWidget")) continue;
                if (sum > 1f)
                {
                    float w = i == last ? col - used : (float)Math.Round(c.Orig(sb, F624.SW) * col / sum);
                    c.Put(sb, F624.SW, w);
                    used += w;
                }
                var b = c.Own(sb);
                if (b != null && bar != null)
                {
                    InvPlain(b);
                    Scr624Ctx.StyleStates(b, "Default", bar, hov, hov, bar, bar);
                    Scr624Ctx.ZeroOffsets(b);
                }
                for (int k = 0; k < sb.ChildCount; k++)
                {
                    var ar = sb.GetChild(k) as BrushWidget;
                    if (ar == null || Scr624Ctx.BaseName(c.GameBrush(ar)) != "Inventory.SortArrow") continue;
                    var ab = c.Own(ar);
                    if (ab == null) continue;
                    foreach (var l in ab.Layers) if (l != null && l.Color != Ink624.Text) l.Color = Ink624.Text;
                    foreach (var st in ab.Styles) { if (st == null) continue; foreach (var l in st.GetLayers()) if (l != null && l.Color != Ink624.Text) l.Color = Ink624.Text; }
                }
            }
            c.InkPass(heads);
            if (!PtB(c)) return;
            // 299r5 (R4-41): nazwy kolumn kapitalikami B 14 j. jasnym #ead6a2 na ciemnym pasie (gra: bezszeryfowe 20 j.)
            _invTb.Clear();
            _invTb.Add(heads);
            for (int i = 0; i < _invTb.Count && _invTb.Count < 120; i++)
            {
                var w = _invTb[i];
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _invTb.Add(ch); }
            }
            for (int i = 0; i < _invTb.Count; i++)
            {
                var t = _invTb[i] as TextWidget;
                if (t == null) continue;
                var tb = c.Own(t);
                if (tb == null) continue;
                Scr624Ctx.Ink(tb, InvLabel, 14);
                NoHalo624(tb);
                ChBSerif(tb);
                InvUpper(t);
            }
            _invTb.Clear();
        }

        /// <summary>Wspolczynniki koloru warstw (Hue/Saturation/Value/ColorFactor) obojetne we WLASNYM klonie - obrazek pergaminu w swoich barwach.</summary>
        private static void InvPlain(Brush b)
        {
            foreach (var l in b.Layers) Plain(l);
            foreach (var st in b.Styles) { if (st == null) continue; foreach (var l in st.GetLayers()) Plain(l); }
        }

        private static void Plain(IBrushLayerData l)
        {
            if (l == null) return;
            if (l.HueFactor != 0f) l.HueFactor = 0f;
            if (l.SaturationFactor != 0f) l.SaturationFactor = 0f;
            if (l.ValueFactor != 0f) l.ValueFactor = 0f;
            if (l.ColorFactor != 1f) l.ColorFactor = 1f;
        }

        // ------------------------------------------------------------ wiersze (InventoryItemTuple)

        private sealed class InvRec { public Brush Game, Mine; public int Alt = -1; }
        private static readonly Dictionary<BrushListPanel, InvRec> _invMain = new Dictionary<BrushListPanel, InvRec>();
        private static readonly List<BrushListPanel> _invMainList = new List<BrushListPanel>();
        private static readonly HashSet<Widget> _invDone = new HashSet<Widget>();
        private static readonly Dictionary<Widget, string> _invKeys = new Dictionary<Widget, string>();
        private static readonly List<Widget> _invGone = new List<Widget>();
        private static FieldInfo _fBlp;
        private static bool _fBlpTried;
        private static int _invScan, _invKeySeq;

        // 299 recenzja: wlasciwosci (nie static readonly) - Ink624 zmienia sie z manifestem stylu (1 / 6), pole liczone raz mialoby zawsze styl 1
        private static Color InvCantUse { get { return Mix(Color.White, Ink624.Rubric, 0.25f); } }
        private static Color InvStolen { get { return Mix(Color.White, Ink624.Gold, 0.35f); } }
        private static readonly Color InvGoldDarkDef = Color.ConvertStringToColor("#7A5A0EFF");
        private static Color InvGoldDark { get { return Ink624.Pal("inv_gold_dark", InvGoldDarkDef); } }   // 299: z manifestu stylu ekranow
        private static readonly Color InvLegend = Color.ConvertStringToColor("#5B2A6EFF");
        private static readonly Color InvWornDef = Color.ConvertStringToColor("#6B4A3AFF");
        private static Color InvWorn { get { return Ink624.Pal("inv_worn", InvWornDef); } }   // 299: z manifestu stylu ekranow
        private static readonly Color InvBlue = Color.ConvertStringToColor("#2B3F6BFF");
        private static readonly Color InvBadDef = Color.ConvertStringToColor("#8A4A1AFF");
        private static Color InvBad { get { return Ink624.Pal("inv_bad", InvBadDef); } }   // 299: z manifestu stylu ekranow
        private static readonly Color InvVeryGoodDef = Color.ConvertStringToColor("#2E5A1EFF");
        private static Color InvVeryGood { get { return Ink624.Pal("inv_very_good", InvVeryGoodDef); } }   // 299: z manifestu stylu ekranow

        private static Color Mix(Color a, Color b, float t)
        {
            return new Color(a.Red + (b.Red - a.Red) * t, a.Green + (b.Green - a.Green) * t, a.Blue + (b.Blue - a.Blue) * t, 1f);
        }

        private static void InvRow(Scr624Ctx c, Widget row, int index)
        {
            if (c.A == null || row == null) return;
            var main = row.FindChild("Main") as BrushListPanel;
            if (main == null) return;
            bool fresh;
            var rec = InvOwnMain(c, main, out fresh);
            int alt = index & 1;
            if (rec != null && (fresh || rec.Alt != alt))
            {
                InvPaintRow(c, rec.Mine, alt, InvTint(Scr624Ctx.BaseName(rec.Mine)));
                rec.Alt = alt;
            }
            if (!_invDone.Add(row)) return;
            // raz na wiersz (pedzli tekstu i przyciskow gra nie podmienia; przywrocenie czysci zbior)
            var name = main.FindChild("NameText", true) as BrushWidget;
            var nb = c.Own(name);
            bool b3 = PtB(c);
            if (nb != null)
            {
                // 299r3 (R2-55): nazwa w 1 linii - kolumna szersza (do liczby sztuk) i pismo 20, dluzsze nazwy 18/16 (gra nie ma wielokropka)
                int fs = 22;
                var tw = name as TextWidget;
                float room = 0f;
                if (b3)
                {
                    // 299r4 (R3-45): kolumna Name konczy sie 12 j. przed kolumna # (r3: +36 j. wchodzilo na liczbe sztuk). Lewa krawedz liczby
                    // z ukladu wiersza gry: szerokosc wiersza - MarginRight CountTextParent - jego szerokosc (prefab: 554 - 87/62 - 55)
                    room = InvNameRoom(c, main, name);
                    c.Put(name, F624.SW, room);
                    // recenzja r3 pkt 4: szerokosc z pisma pedzla (TextUnitsW624, jak gra), przeliczona na rozmiar 20/18
                    float bfs = nb.FontSize > 0 ? nb.FontSize : 22f;
                    string full = tw != null ? InvFull(tw) : null;
                    float w1 = full != null ? TextUnitsW624(name, full) / bfs : 0f;   // szerokosc na 1 pkt pisma
                    fs = w1 * 20f <= room - 6f ? 20 : 18;
                }
                foreach (var st in nb.Styles) { if (st == null) continue; st.FontColor = InvQuality(st.FontColor); if (b3 ? st.FontSize != fs : st.FontSize < fs) st.FontSize = fs; }
                if (b3 && tw != null) InvFit(c, tw, room - 6f, fs / (nb.FontSize > 0 ? (float)nb.FontSize : 22f));   // 299r5 (R4-41): room konczy sie InvNameGap 12 j. przed CountTextParent, + 6 j. zapasu na metryke = tekst >= 18 j. przed #   // za dluga przy 18 - wielokropek (pelna nazwa w zapisie)
            }
            var count = main.FindChild("CountText", true) as BrushWidget;
            var cb = c.Own(count);
            if (cb != null) foreach (var st in cb.Styles) { if (st == null) continue; st.FontColor = InvQuality(st.FontColor); if (st.FontSize < 20) st.FontSize = 20; }
            var cost = main.FindChild("CostText", true) as BrushWidget;
            var vb = c.Own(cost);
            if (vb != null) InvCost(vb);
            if (b3)
            {
                // 299r3 (R2-55): strzalki kute z mosiadzu, klodka mosiezna (bez czarnych trojkatow i kropek)
                PtArrow(c, main.FindChild("BuyButton", true) as BrushWidget, "party/arrow");
                PtArrow(c, main.FindChild("SellButton", true) as BrushWidget, "party/arrow");
                PtLock(c, main.FindChild("LockButton", true) as BrushWidget);
            }
            else
            {
                InvInkButton(c, main.FindChild("BuyButton", true) as BrushWidget);
                InvInkButton(c, main.FindChild("SellButton", true) as BrushWidget);
                InvInkButton(c, main.FindChild("LockButton", true) as BrushWidget);
            }
            // miniatura na ciemnym okienku (pod obrazkiem przedmiotu, w MainControls)
            var img = main.FindChild("ImageIdentifier", true);
            var mc = img != null ? img.ParentWidget : null;
            if (mc != null && !(mc is ListPanel))
            {
                string key;
                if (!_invKeys.TryGetValue(row, out key)) { key = "th" + (++_invKeySeq); _invKeys[row] = key; }   // recenzja: licznik - skrot obiektu bywa wspolny dla 2 wierszy (tlo skakaloby miedzy nimi)
                var th = c.InsertBg(mc, key, "portrait_bg", 0f, 0f, 0f, 0f, 0.92f, 0);
                if (th != null)
                {
                    if (th.WidthSizePolicy != SizePolicy.Fixed) th.WidthSizePolicy = SizePolicy.Fixed;
                    if (th.HeightSizePolicy != SizePolicy.Fixed) th.HeightSizePolicy = SizePolicy.Fixed;
                    th.SuggestedWidth = img.SuggestedWidth; th.SuggestedHeight = img.SuggestedHeight;
                    th.HorizontalAlignment = img.HorizontalAlignment; th.VerticalAlignment = img.VerticalAlignment;
                    th.MarginLeft = img.MarginLeft; th.MarginTop = img.MarginTop; th.MarginRight = img.MarginRight; th.MarginBottom = img.MarginBottom;
                }
                // 299r4 (R3-45, makieta): miniatura w ramce - zelazo + mosiadz NAD obrazkiem (9 wycinkow, srodek przezroczysty)
                if (b3)
                {
                    var rim = c.InsertBg(mc, key + "r", c.A.Get("party/thumb_rim_b") != null ? "party/thumb_rim_b" : "party/thumb_rim", 0f, 0f, 0f, 0f, 1f, mc.GetChildIndex(img) + 1);   // recenzja r5 pkt 6
                    if (rim != null)
                    {
                        if (rim.WidthSizePolicy != SizePolicy.Fixed) rim.WidthSizePolicy = SizePolicy.Fixed;
                        if (rim.HeightSizePolicy != SizePolicy.Fixed) rim.HeightSizePolicy = SizePolicy.Fixed;
                        rim.SuggestedWidth = img.SuggestedWidth; rim.SuggestedHeight = img.SuggestedHeight;
                        rim.HorizontalAlignment = img.HorizontalAlignment; rim.VerticalAlignment = img.VerticalAlignment;
                        rim.MarginLeft = img.MarginLeft; rim.MarginTop = img.MarginTop; rim.MarginRight = img.MarginRight; rim.MarginBottom = img.MarginBottom;
                        rim.PositionXOffset = img.PositionXOffset; rim.PositionYOffset = img.PositionYOffset;
                    }
                }
            }
            // rozwiniecie (suwak transferu, przyciski): ciemniejszy pergamin, napisy atramentem, bez cienia gry
            var ext = row.FindChild("Extension");
            var car = ext != null ? ext.FindChild("ExtensionCarrier") as BrushWidget : null;
            if (car != null)
            {
                var eb = c.Own(car);
                var rs = c.A.Get("row_ext");
                if (eb != null && rs != null) { InvPlain(eb); Scr624Ctx.LayerSprite(eb, "Default", rs, true); }
                for (int i = 0; i < car.ChildCount; i++)
                {
                    var ch = car.GetChild(i);
                    if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                    var s = c.OrigSprite(ch);
                    if (s != null && s.Name == "Inventory\\Extension\\drop_shadow_on_everything") c.PutVis(ch, false);
                }
                c.InkPass(car);
                if (b3) InvExtB(c, car);
            }
        }

        // ------------------------------------------------------------ 299r4 (R3-45): rozwiniecie wiersza, nazwa z wielokropkiem

        /// <summary>Rozwiniecie wiersza w stylu B: suwak ilosci na torze zelaza z ochra (zamiast oliwkowego paska gry), +/- jako mosiezne medaliony.</summary>
        private static void InvExtB(Scr624Ctx c, Widget car)
        {
            Sprite plus = c.A.Get("party/pm_plus"), minus = c.A.Get("party/pm_minus"), track = c.A.Get("party/slider_track"), fill = c.A.Get("party/slider_fill");
            _invB.Clear();
            _invB.AddRange(c.All(car));
            for (int i = 0; i < _invB.Count; i++)
            {
                var w = _invB[i];
                if (w == null || Scr624Ctx.IsOurs(w)) continue;
                var bw = w as BrushWidget;
                if (bw != null && w is ButtonWidget)
                {
                    string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                    Sprite s = bn == "Inventory.Tuple.Extension.PlusButton" ? plus : bn == "Inventory.Tuple.Extension.MinusButton" ? minus : null;
                    if (s == null) continue;
                    var b = c.Own(bw);
                    if (b == null) continue;
                    foreach (var l in b.Layers) if (l != null && l.Name != "Default" && !l.IsHidden) l.IsHidden = true;
                    foreach (var st in b.Styles) { if (st == null) continue; foreach (var l in st.GetLayers()) if (l != null && l.Name != "Default" && !l.IsHidden) l.IsHidden = true; }
                    Scr624Ctx.StyleStates(b, "Default", s, s, s, s, s);
                    InvPlain(b);
                    PortFactor(b, "Hovered", 1.15f); PortFactor(b, "Pressed", 0.85f); PortFactor(b, "Disabled", 0.6f);
                    continue;
                }
                if (bw != null) continue;
                var sp = c.OrigSprite(w);
                string sn = sp != null ? sp.Name : null;
                if (sn == "slider_fill_white_9")
                {
                    bool filler = w.Id == "Filler";
                    var to = filler ? fill : track;
                    if (to == null) continue;
                    c.PutSpr(w, to);
                    c.PutCol(w, Color.White);
                }
                else if (sn != null && sn.EndsWith("slider_frame_slick", StringComparison.Ordinal)) c.PutVis(w, false);   // rama gry - tor ma wlasna
            }
            _invB.Clear();
        }

        private static readonly Dictionary<TextWidget, string[]> _invTxt = new Dictionary<TextWidget, string[]>();

        /// <summary>Pelny tekst gry (nasz skrocony - z zapisu; gra zmienila tekst - nowy pelny).</summary>
        private static string InvFull(TextWidget t)
        {
            string cur = t.Text ?? "";
            string[] rec;
            return _invTxt.TryGetValue(t, out rec) && cur == rec[1] ? rec[0] : cur;
        }

        /// <summary>299r5 (R4-41): napis wersalikami (kapitaliki B) tylko w wyswietlaniu - pelny tekst w zapisie (_invTxt, jak skrot nazwy),
        /// wylaczenie wygladu przywraca tekst gry. Napisy z tagami bez zmian.</summary>
        internal static void InvUpper(TextWidget t)
        {
            if (t == null) return;
            string full = InvFull(t);
            if (full.Length == 0 || full.IndexOf('<') >= 0) return;
            string up = full.ToUpperInvariant();
            string[] rec;
            bool had = _invTxt.TryGetValue(t, out rec);
            if (up == full && !had) return;
            if (!had) { rec = new string[2]; _invTxt[t] = rec; }
            rec[0] = full; rec[1] = up;
            RawText(t, up);
        }

        /// <summary>Napis w 1 linii: dluzszy niz maxW j. (przy skali k pisma wzgledem pedzla) - skrocony z wielokropkiem; pelny tekst w zapisie
        /// (RawText bez OnPropertyChanged; wylaczenie wygladu przywraca tekst gry w ForgetInventory624).</summary>
        internal static void InvFit(Scr624Ctx c, TextWidget t, float maxW, float k = 1f)
        {
            if (t == null || maxW < 20f) return;
            string full = InvFull(t);
            if (full.Length == 0 || full.IndexOf('<') >= 0) return;
            string ours = full;
            if (TextUnitsW624(t, full) * k > maxW)
            {
                ours = "...";
                for (int n = full.Length - 1; n > 0; n--)
                {
                    string cand = full.Substring(0, n).TrimEnd() + "...";
                    if (TextUnitsW624(t, cand) * k <= maxW) { ours = cand; break; }
                }
            }
            string[] rec;
            bool had = _invTxt.TryGetValue(t, out rec);
            if (ours == full && !had) return;
            if (!had) { rec = new string[2]; _invTxt[t] = rec; }
            rec[0] = full; rec[1] = ours;
            RawText(t, ours);   // 299r4 recenzja 1: skrot tylko w wyswietlaniu (bez OnPropertyChanged) - model gry ma pelna nazwe
        }

        /// <summary>Szerokosc kolumny Name: od lewej krawedzi nazwy do 12 j. przed kolumna liczby sztuk (uklad gry wiersza; brak - stara szerokosc).</summary>
        private static float InvNameRoom(Scr624Ctx c, Widget main, Widget name)
        {
            float rowW = main != null && main.SuggestedWidth > 100f ? main.SuggestedWidth : 554f;
            var mcw = name != null ? name.ParentWidget : null;
            var cnt = mcw != null ? mcw.FindChild("CountTextParent", false) : null;
            float nameL = c.Orig(name, F624.ML);
            if (cnt == null || cnt.HorizontalAlignment != HorizontalAlignment.Right || cnt.SuggestedWidth < 1f) return c.Orig(name, F624.SW);
            float cntL = rowW - cnt.MarginRight - cnt.SuggestedWidth;
            float room = cntL - nameL - InvNameGap;
            return room >= 120f ? room : c.Orig(name, F624.SW);
        }

        private const float InvNameGap = 12f;

        private static void InvInkButton(Scr624Ctx c, BrushWidget w)
        {
            if (w == null) return;
            var b = c.Own(w);
            if (b != null) Scr624Ctx.LayerColor(b, "Default", Ink624.Text);
        }

        /// <summary>Cena: kolory zysku gry (VeryBad..VeryGood) na ciemne odpowiedniki czytelne na pergaminie.</summary>
        private static void InvCost(Brush b)
        {
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                Color want;
                switch (st.Name)
                {
                    case "VeryBad": want = Ink624.Rubric; break;
                    case "Bad": want = InvBad; break;
                    case "Good": want = Ink624.Green; break;
                    case "VeryGood": want = InvVeryGood; break;
                    default: want = InvQuality(st.FontColor); break;
                }
                st.FontColor = new Color(want.Red, want.Green, want.Blue, st.FontColor.Alpha);
                if (st.FontSize > 0 && st.FontSize < 20) st.FontSize = 20;
            }
        }

        /// <summary>Kolor pisma na pergamin: ciemny zostaje; jasny bez barwy - atrament; jasne barwy (jakosc przedmiotu, kolory modow) - ciemne odpowiedniki
        /// (zloto/fine #7A5A0E, legenda/fiolet #5B2A6E, zniszczone/czerwien #6B4A3A, zielen arrasu, granat).</summary>
        private static Color InvQuality(Color c)
        {
            if (Ink624.Lum(c) <= 0.55f) return c;
            float r = c.Red, g = c.Green, b = c.Blue;
            float mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn;
            Color o;
            if (d < 0.16f) o = Ink624.Text;
            else
            {
                float h;
                if (mx == r) h = 60f * (((g - b) / d) % 6f);
                else if (mx == g) h = 60f * ((b - r) / d + 2f);
                else h = 60f * ((r - g) / d + 4f);
                if (h < 0f) h += 360f;
                if (h < 22f || h >= 335f) o = InvWorn;
                else if (h < 70f) o = InvGoldDark;
                else if (h < 170f) o = Ink624.Green;
                else if (h < 250f) o = InvBlue;
                else o = InvLegend;
            }
            return new Color(o.Red, o.Green, o.Blue, c.Alpha);
        }

        private static Color InvTint(string baseName)
        {
            if (baseName == null) return Color.White;
            if (baseName.IndexOf("CantUse", StringComparison.Ordinal) >= 0) return InvCantUse;
            if (baseName.IndexOf("Stolen", StringComparison.Ordinal) >= 0) return InvStolen;
            return Color.White;
        }

        private static void InvPaintRow(Scr624Ctx c, Brush b, int alt, Color tint)
        {
            var normal = c.A.Get(alt == 1 ? "row_alt" : "row_light");
            var hov = c.A.Get("row_hover");
            var sel = c.A.Get("row_sel");
            if (normal == null) { c.Miss("obrazek 'row_light'"); return; }
            InvPlain(b);
            Scr624Ctx.StyleStates(b, "Default", normal, hov, hov, sel, normal);
            Scr624Ctx.ZeroOffsets(b);
            if (tint != Color.White) Scr624Ctx.LayerColor(b, "Default", tint);
        }

        /// <summary>Wlasny klon pedzla wiersza (BrushListPanel._clonedBrush) z zapisem klonu gry. Klon z pedzla fabryki (Default/CantUse/skradziony ROT),
        /// zeby IsCloneRelated gry widzial pokrewienstwo. Gra podmienila pedzel (zmiana zestawu, CantUse, patch2 ROT) - nowy klon. null - pole niedostepne.</summary>
        private static InvRec InvOwnMain(Scr624Ctx c, BrushListPanel w, out bool fresh)
        {
            fresh = false;
            if (!_fBlpTried)
            {
                _fBlpTried = true;
                _fBlp = typeof(BrushListPanel).GetField("_clonedBrush", BindingFlags.Instance | BindingFlags.NonPublic);
                if (_fBlp == null || _fBlp.FieldType != typeof(Brush)) { _fBlp = null; Log.Info(P + InvP + ": pole BrushListPanel._clonedBrush nie istnieje - wiersze jak w grze."); }
            }
            if (_fBlp == null) return null;
            var cur = _fBlp.GetValue(w) as Brush;
            InvRec r;
            if (_invMain.TryGetValue(w, out r) && cur != null && ReferenceEquals(cur, r.Mine)) return r;
            var view = w.ReadOnlyBrush;
            if (view == null) return null;
            var src = cur != null ? (cur.ClonedFrom ?? cur) : view;
            var mine = src.Clone();
            if (!Scr624Ctx.HasDefault(mine))
            {
                if (r != null) { _invMain.Remove(w); _invMainList.Remove(w); }   // pedzel bez warstwy Default - wiersz jak w grze (Tick nie wola przegladu w kolko)
                return null;
            }
            if (r == null) { r = new InvRec(); _invMain[w] = r; _invMainList.Add(w); }
            r.Game = cur; r.Mine = mine; r.Alt = -1;
            _fBlp.SetValue(w, mine);
            try { w.OnBrushChanged(); } catch { }
            c.Changes++;
            fresh = true;
            return r;
        }

        /// <summary>Wiersze, ktore wypadly z drzewa (lista przebudowana) - bez zapisu.</summary>
        private static void InvPrune(Scr624Ctx c)
        {
            _invGone.Clear();
            foreach (var w in _invDone) if (!c.Alive(w)) _invGone.Add(w);
            for (int i = 0; i < _invGone.Count; i++) { _invDone.Remove(_invGone[i]); _invKeys.Remove(_invGone[i]); }
            _invGone.Clear();
            for (int i = _invMainList.Count - 1; i >= 0; i--)
            {
                var w = _invMainList[i];
                if (c.Alive(w)) continue;
                _invMain.Remove(w);
                _invMainList.RemoveAt(i);
            }
        }

        /// <summary>Co klatke, tanio: kilka wierszy na klatke - gra podmienila pedzel wiersza (zmiana zestawu cywilny/bojowy, bohatera) - przeglad od razu.</summary>
        static partial void TickInventory624(Scr624Ctx c)
        {
            if (!c.SkinApplied) return;
            PtSnapTick();   // 299r4 (R3-45): przewijanie listy pelnymi wierszami
            PtFadeTick(c);   // 299r5 (R4-42): zanik na dole listy
            InvLabelTick();   // recenzja r5 pkt 2: MOUNT znika z koniem w trybie Stealth
            if (_invShieldCool > 0) _invShieldCool--;
            else if (InvShieldTick()) { c.Resweep = true; _invShieldCool = 6; return; }   // najwyzej co 6 klatek (bez petli przegladow)
            if (_fBlp == null) return;
            int n = _invMainList.Count;
            if (n == 0) return;
            for (int k = 0; k < 24 && k < n; k++)
            {
                if (_invScan >= n) _invScan = 0;
                var w = _invMainList[_invScan++];
                InvRec r;
                if (_invMain.TryGetValue(w, out r) && !ReferenceEquals(_fBlp.GetValue(w), r.Mine) && c.Alive(w)) { c.Resweep = true; return; }
            }
        }

        // ------------------------------------------------------------ srodek: wstega z imieniem bohatera

        private static void InvCharacter(Scr624Ctx c)
        {
            var cs = c.FindById(c.Root, "CharacterSelection");
            if (cs == null) { c.Miss("CharacterSelection"); return; }
            if (cs is ListPanel) return;
            c.PutSpr(cs, null);   // StdAssets\tabbar_long
            // 289: TopMenu stoi na PositionYOffset -6 (VisualDefinition TopMenu), wstega z MarginTop 2 zaczynala sie 4 j. NAD ekranem - gorna krawedz
            // i zakladki koncow wstegi uciete (na zdjeciu konce ciete pionowo). Wstega, lista imion i strzalki razem o CharBandDown nizej: wstega 4..64 j.
            // 299r4 (R3-43): w stylu B wstega 16 j. nizej (gora 22 j. od gory ekranu - wiersz 0-16 bez tekstu, jak kartusz Postaci)
            float down = CharBandDown + (PtB(c) ? CharBandDownB : 0f);
            var band = c.InsertBg(cs, "char_band", "band_title", 150f, 2f + down, 150f, 0f, 1f, 0);
            Fix(band, 60f);
            InvDown(c, c.FindById(cs, "DropdownParent"), down);
            InvDown(c, c.FindById(cs, "PreviousCharacterButton"), down);
            InvDown(c, c.FindById(cs, "NextCharacterButton"), down);
            var dd = c.FindById(cs, "DropdownButton") as BrushWidget;
            if (dd != null) { var b = c.Own(dd); if (b != null) Scr624Ctx.HideLayers(b); }
            var tx = c.FindById(cs, "SelectedTextWidget") as BrushWidget;
            if (tx != null) { var b = c.Own(tx); if (b != null) { Scr624Ctx.InkLight(b, Ink624.Text); Unshade624(b); } }   // 624z: imie na wstedze bez czarnego cienia
            InvInkButton(c, c.FindById(cs, "PreviousCharacterButton") as BrushWidget);
            InvInkButton(c, c.FindById(cs, "NextCharacterButton") as BrushWidget);
        }

        private const float CharBandDown = 8f, CharBandDownB = 16f;

        private static void InvDown(Scr624Ctx c, Widget w, float down)
        {
            if (w == null) return;
            c.Put(w, F624.MT, c.Orig(w, F624.MT) + down);
        }

        // ------------------------------------------------------------ 299r3: styl B wedlug makieta-ekwipunek (krytyka R2-55, R2-56)

        private const float InvBadgeW = 52f, InvBadgeH = 24f;
        private static readonly Color InvWarnText = Color.ConvertStringToColor("#F2E2C4FF");
        private static readonly Color InvSlotTint = Color.ConvertStringToColor("#8A6448FF");   // szary slot gry x braz = skora z wytloczona sylwetka (r3b: jasniej, nie czarny kwadrat)
        private static readonly Dictionary<Widget, string> _invSlotKeys = new Dictionary<Widget, string>();
        private static readonly List<Widget> _invB = new List<Widget>();
        private static System.Reflection.PropertyInfo _invArmorAmt;
        private static readonly List<Widget> _invShields = new List<Widget>();
        private static int _invShieldCool;   // tarczki pancerza (widocznosc pilnowana co klatke)
        private static bool _invArmorTried;

        /// <summary>Recenzja r3 pkt 7: zalozenie/zdjecie pancerza zmienia liczbe tarczki od razu - przeglad w tej klatce (nie po 0,5 s), gdy
        /// widocznosc tarczki nie zgadza sie z liczba (0 - ukryta). Kilka widzetow, odczyt jednej wlasnosci.</summary>
        private static bool InvShieldTick()
        {
            if (_invArmorAmt == null) return false;
            for (int i = _invShields.Count - 1; i >= 0; i--)
            {
                var ch = _invShields[i];
                if (ch == null || ch.ParentWidget == null) { _invShields.RemoveAt(i); continue; }
                float amt = 1f;
                for (int k = 0; k < ch.ChildCount; k++)
                {
                    var t = ch.GetChild(k) as TextWidget;
                    if (t == null || !_invArmorAmt.DeclaringType.IsAssignableFrom(t.GetType())) continue;
                    try { amt = Convert.ToSingle(_invArmorAmt.GetValue(t, null)); } catch { }
                }
                if ((amt > 0.01f) != ch.IsVisible) return true;
            }
            return false;
        }

        /// <summary>Uklad nad Done (R2-55): napis handlu 16 j. nad Done, plakietka ostrzezen nad nim, waga postaci i umiejetnosci nad Done.</summary>
        private static void InvRoomB(Scr624Ctx c, Widget root, Widget close)
        {
            float k = c.K;
            float closeTop = Geom624.PosY(close) * k;
            if (closeTop < 100f) return;   // pas Done jeszcze bez ukladu (pierwsza klatka) - nastepny przeglad (0,5 s); uklad gry do tego czasu
            float want = closeTop - 16f;
            var trade = c.FindById(root, "TradeLabelContainer");
            var don = c.FindById(root, "DonationLabelContainer");
            InvBottomAt(c, trade, "TradeLabelContainer", want);
            InvBottomAt(c, don, "DonationLabelContainer", want);
            float top = want;
            foreach (var t in new[] { trade, don })
                if (t != null && t.IsVisible && Geom624.SizeY(t) >= 1f) top = Math.Min(top, Geom624.PosY(t) * k - 8f);
            InvBottomAt(c, c.FindById(root, "WarningsAndSwapPlacesPanel"), "WarningsAndSwapPlacesPanel", top);

            // waga postaci (plakietka z sakwa) i ikona umiejetnosci pod slotem banera, nad Done
            var rel = c.FindById(root, "RightEquipmentList");
            if (rel == null) return;
            Widget wi = null, sk = null;
            for (int i = 0; i < rel.ChildCount; i++)
            {
                var ch = rel.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var sp = c.OrigSprite(ch);
                if (sp != null && sp.Name == "Inventory\\WeightIcon") wi = ch;
                else if (ch.ChildCount > 0 && ch.GetChild(0) != null && c.OrigSprite(ch.GetChild(0)) != null && c.OrigSprite(ch.GetChild(0)).Name == "MapBar\\mapbar_icon2") sk = ch;
            }
            // recenzja r3 pkt 6: MarginTop gry z zapisu (prefab: 650 / 706), nie stale; dol wagi przy MarginTop gry = dol biezacy + (gra - biezacy)
            float wMT = wi != null ? c.Orig(wi, F624.MT) : 0f, skMT = sk != null ? c.Orig(sk, F624.MT) : 0f;
            float up = 0f;
            if (wi != null && wi.IsVisible && Geom624.SizeY(wi) >= 1f)
            {
                float bottom = (Geom624.PosY(wi) + Geom624.SizeY(wi)) * k + (wMT - wi.MarginTop);
                up = (float)Math.Ceiling(Math.Min(60f, Math.Max(0f, bottom - (closeTop - 8f))));
            }
            if (wi != null) { c.Put(wi, F624.MT, wMT - up); c.WatchClear("wskaznik wagi", wi); }
            if (sk != null) { c.Put(sk, F624.MT, skMT - up); c.WatchClear("ikona umiejetnosci", sk); }
        }

        /// <summary>Dol widzetu (VerticalAlignment Bottom) na wysokosci want (j. od gory ekranu) - z pomiaru ukladu, o roznice.</summary>
        private static void InvBottomAt(Scr624Ctx c, Widget w, string name, float want)
        {
            if (w == null || !w.IsVisible || w.VerticalAlignment != VerticalAlignment.Bottom) return;
            float h = Geom624.SizeY(w);
            if (h < 1f) return;
            float bottom = (Geom624.PosY(w) + h) * c.K;
            if (Math.Abs(bottom - want) > 0.75f) c.Put(w, F624.MB, Math.Max(0f, w.MarginBottom + (bottom - want)));
            c.WatchClear(name, w);
        }

        private static void InvApplyB(Scr624Ctx c)
        {
            var root = c.Root;
            InvSlotsB(c, c.FindById(root, "LeftMenu"));
            InvSlotsB(c, c.FindById(root, "RightEquipmentList"));
            InvWarnB(c, c.FindById(root, "WarningsAndSwapPlacesPanel"));
            InvWarnB(c, c.FindById(root, "LeftMenu"));   // brak siodla
            InvEmptyB(c, 0);
            InvEmptyB(c, 1);
            InvTabB(c, c.FindById(root, "CivilianFilter"), "civ");
            InvTabB(c, c.FindById(root, "BattleFilter"), "battle");
            InvTabB(c, c.FindById(root, "StealthFilter"), "stealth");
        }

        /// <summary>299r5 (R4-40): zakladka stroju wg makieta-ekwipunek - prostokat 112x60 j. ze skory w ramie B z mosiezna ikona (kapelusz /
        /// helm / kaptur), wybrana jasniejsza z listwa. Pedzel gry (Inventory.Mode.Button.*): warstwa Default - zwykla, Highlighted (widoczna w
        /// Selected/Hovered/Pressed) - wybrana/najechana; czynniki koloru gry zerowane. Brak grafiki - zakladka gry.</summary>
        private static void InvTabB(Scr624Ctx c, Widget w, string kind)
        {
            var bw = w as BrushWidget;
            if (bw == null) return;
            Sprite n = c.A.Get("party/tab_" + kind + "_normal"), h = c.A.Get("party/tab_" + kind + "_hover"), s = c.A.Get("party/tab_" + kind + "_sel");
            if (n == null || h == null || s == null) return;
            var b = c.Own(bw);
            if (b == null) return;
            Scr624Ctx.LayerSprite(b, "Default", n, true);
            Scr624Ctx.LayerSprite(b, "Highlighted", s, true);
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                var hl = st.GetLayer("Highlighted");
                if (hl != null)
                {
                    var want = st.Name == "Hovered" ? h : s;
                    if (!ReferenceEquals(hl.Sprite, want)) hl.Sprite = want;
                    Plain(hl);
                    if (st.Name == "Pressed" && hl.ColorFactor != 0.85f) hl.ColorFactor = 0.85f;
                }
                var dl = st.GetLayer("Default");
                if (dl != null) { Plain(dl); if (st.Name == "Disabled" && dl.ColorFactor != 0.6f) dl.ColorFactor = 0.6f; }
            }
            Scr624Ctx.ZeroOffsets(b);
            // rozmiar makiety: trzy rowne zakladki 112x60 j. z odstepem 6 j. (gra: 120x60 / 112x77 z MarginTop 5)
            c.Put(w, F624.SW, 112f);
            c.Put(w, F624.SH, 60f);
            c.Put(w, F624.MT, 6f);
            c.Put(w, F624.ML, 3f);
            c.Put(w, F624.MR, 3f);
        }

        /// <summary>Sloty: obrazek gry przyciemniony do skory + nasza obwodka 1 j. mosiadzu (party/slot); tarczki pancerza = mosiezne plakietki
        /// w prawym dolnym rogu slotu, ukryte przy 0; waga postaci na plakietce z sakwa, ikona umiejetnosci na tarczce.</summary>
        private static void InvSlotsB(Scr624Ctx c, Widget col)
        {
            if (col == null) return;
            var badge = c.A.Get("party/badge");
            var sack = c.A.Get("party/sack");
            var boss = c.A.Get("party/boss");
            _invB.Clear();
            for (int i = 0; i < col.ChildCount; i++) { var ch = col.GetChild(i); if (ch != null && !Scr624Ctx.IsOurs(ch)) _invB.Add(ch); }
            for (int i = 0; i < _invB.Count; i++)
            {
                var ch = _invB[i];
                var bg = ch.FindChild("Background", false) as BrushWidget;
                if (bg != null)
                {
                    string key;
                    if (!_invSlotKeys.TryGetValue(bg, out key)) { key = "slot" + (++_invKeySeq); _invSlotKeys[bg] = key; }
                    var sw = ch.FindChild("EquippedItemSlotWidget", false);
                    var b = c.Own(bg);
                    if (c.A.Get("party/slot_bg") != null && c.A.Get("party/slot_rim") != null)
                    {
                        // 299r5 (R4-40): dno ze skory POD obrazkiem gry (rodzenstwo przed Background), sylwetka gry (pusty slot) alfa 0,35 jasna
                        // na skorze, rama B (zelazo 2 j. + mosiadz 1 j.) NAD przedmiotem - ostatnie dziecko slotu, rozmiar Background
                        c.RemoveBg(key);
                        if (b != null) { Scr624Ctx.LayerColor(b, "Default", InvSlotSil); InvLayerAlpha(b, "Default", InvSlotSilA); }
                        c.InsertBgSibling(bg, key + "b", "party/slot_bg");
                        var rim = c.InsertBg(ch, key + "r", "party/slot_rim", 0f, 0f, 0f, 0f, 1f, ch.ChildCount);
                        if (rim != null)
                        {
                            int ri = ch.GetChildIndex(rim);
                            if (ri < ch.ChildCount - 1) rim.SetSiblingIndex(ch.ChildCount - 1);   // nad przedmiotem (gra dodaje dzieci rzadko)
                            if (rim.HeightSizePolicy != SizePolicy.Fixed) rim.HeightSizePolicy = SizePolicy.Fixed;
                            float bh = bg.SuggestedHeight > 1f ? bg.SuggestedHeight : 65f;
                            if (rim.SuggestedHeight != bh) rim.SuggestedHeight = bh;
                            if (rim.VerticalAlignment != VerticalAlignment.Top) rim.VerticalAlignment = VerticalAlignment.Top;
                            if (rim.MarginTop != bg.MarginTop) rim.MarginTop = bg.MarginTop;
                        }
                    }
                    else
                    {
                        if (b != null) Scr624Ctx.LayerColor(b, "Default", InvSlotTint);
                        c.InsertBg(bg, key, "party/slot", 0f, 0f, 0f, 0f, 1f, 0);
                    }
                    InvSlotLabel(c, col, ch, bg);
                    for (int k = 0; sw != null && k < sw.ChildCount; k++)
                    {
                        var g = sw.GetChild(k);
                        var gs = g != null ? c.OrigSprite(g) : null;
                        if (gs != null && gs.Name == "Inventory\\portrait_cart") c.PutVis(g, false);   // jasna ramka gry pod obrazkiem
                    }
                    continue;
                }
                var s = c.OrigSprite(ch);
                string sn = s != null ? s.Name : null;
                if (sn == "Inventory\\ShieldIcon" && badge != null)
                {
                    c.PutSpr(ch, badge);
                    c.Put(ch, F624.SW, InvBadgeW);
                    c.Put(ch, F624.SH, InvBadgeH);
                    c.Put(ch, F624.ML, c.Orig(ch, F624.ML) - 20f);   // prawy dolny rog slotu (slot 5..135 j.)
                    c.Put(ch, F624.MT, c.Orig(ch, F624.MT) + 33f);
                    float amt = 1f;
                    for (int k = 0; k < ch.ChildCount; k++)
                    {
                        var t = ch.GetChild(k) as TextWidget;
                        if (t == null) continue;
                        var tb = c.Own(t);
                        if (tb != null) { Scr624Ctx.Ink(tb, Ink624.Text, 16); NoHalo624(tb); }
                        if (!_invArmorTried) { _invArmorTried = true; _invArmorAmt = t.GetType().GetProperty("FloatAmount"); }
                        try { if (_invArmorAmt != null && _invArmorAmt.DeclaringType.IsAssignableFrom(t.GetType())) amt = Convert.ToSingle(_invArmorAmt.GetValue(t, null)); } catch { }
                    }
                    c.PutVis(ch, amt > 0.01f);   // R2-55: tarczka '0' ukryta
                    if (!_invShields.Contains(ch) && _invShields.Count < 32) _invShields.Add(ch);
                }
                else if (sn == "Inventory\\WeightIcon" && sack != null)
                {
                    c.PutSpr(ch, sack);
                    c.Put(ch, F624.SW, 120f);
                    c.Put(ch, F624.SH, 32f);
                    for (int k = 0; k < ch.ChildCount; k++)
                    {
                        var t = ch.GetChild(k) as TextWidget;
                        if (t == null) continue;
                        var tb = c.Own(t);
                        if (tb != null) { Scr624Ctx.Ink(tb, Ink624.Text, 18); NoHalo624(tb); }
                        c.Put(t, F624.PY, 0f);
                        c.Put(t, F624.ML, 30f);
                    }
                }
                else if (boss != null && ch.ChildCount > 0 && ch.GetChild(0) != null && c.OrigSprite(ch.GetChild(0)) != null
                         && c.OrigSprite(ch.GetChild(0)).Name == "MapBar\\mapbar_icon2")
                {
                    c.PutSpr(ch, boss);
                    c.Put(ch, F624.SH, 48f);
                    var hi = ch.GetChild(0);
                    c.Put(hi, F624.ML, 8f); c.Put(hi, F624.MR, 8f); c.Put(hi, F624.MT, 6f); c.Put(hi, F624.MB, 6f);
                }
            }
            _invB.Clear();
        }

        /// <summary>R2-55: ostrzezenia (Capacity Exceeded, brak siodla) jako plakietka matowego wosku #8a2a1e z jasnym napisem.</summary>
        private static void InvWarnB(Scr624Ctx c, Widget panel)
        {
            if (panel == null) return;
            _invB.Clear();
            _invB.AddRange(c.All(panel));
            for (int i = 0; i < _invB.Count; i++)
            {
                var box = _invB[i];
                if (box.Id != "EncumberedWarningBoxWidget" && box.Id != "NoSaddleWarningBoxWidget") continue;
                string key;
                if (!_invSlotKeys.TryGetValue(box, out key)) { key = "warnS" + (++_invKeySeq); _invSlotKeys[box] = key; }
                // 299r4 (R3-42, regresja r3): plakietka jako RODZENSTWO pod ramka ostrzezenia o jej zmierzonym rozmiarze (InsertBgSibling) - nie dziecko
                // StretchToParent: ramka gry ma CoverChildren, a dziecko StretchToParent rozpychalo ja do calego rodzica (srodek ekranu: bordowa
                // plyta 740x830 j. nad postacia i slotami, w biegu A 720x170 j. pod pasem). Pusty napis ostrzezenia - plakietka niewidoczna.
                // 299r5 (R4-39): plakietka tylko przy AKTYWNYM ostrzezeniu (WarningTextWidget.IsWarned). Napis 'brak siodla' jest zawsze ustawiony,
                // a gra chowa go stylem Default (TextAlphaFactor 0) - r4: pusty bordowy prostokat 115x35 pod lewa kolumna slotow.
                bool has = InvWarned(box);
                if (box.ParentWidget is ListPanel) { c.Miss("rodzic ostrzezenia " + box.Id + " to ListPanel - bez plakietki"); continue; }
                c.InsertBgSibling(box, key, "party/wax", 0f, has ? 1f : 0f);
                for (int k = 0; k < box.ChildCount; k++)
                {
                    var t = box.GetChild(k) as BrushWidget;
                    if (t == null || !(t is TextWidget)) continue;
                    c.Put(t, F624.ML, 16f); c.Put(t, F624.MR, 16f); c.Put(t, F624.MT, 7f); c.Put(t, F624.MB, 7f);
                    var tb = c.Own(t);
                    if (tb == null) continue;
                    ChBSerif(tb);   // 299r5 (R4-41): napis plakietki krojem B (kapitaliki szeryfowe), nie Galahad gry
                    foreach (var st in tb.Styles)
                    {
                        if (st == null) continue;
                        var to = new Color(InvWarnText.Red, InvWarnText.Green, InvWarnText.Blue, st.FontColor.Alpha);
                        if (st.FontColor != to) st.FontColor = to;
                        if (st.FontSize != 18) st.FontSize = 18;
                        if (st.TextOutlineAmount != 0f) st.TextOutlineAmount = 0f;
                        if (st.TextGlowRadius != 0f) st.TextGlowRadius = 0f;
                        if (st.TextBlur != 0f) st.TextBlur = 0f;
                    }
                    foreach (var an in tb.GetAnimations())
                    {
                        var sa = an != null ? an.StyleAnimation : null;
                        if (sa == null) continue;
                        foreach (var p in sa.Collections)
                        {
                            if (p == null || p.PropertyType != BrushAnimationProperty.BrushAnimationPropertyType.FontColor) continue;
                            foreach (var kf in p.KeyFrames) { var col = kf.GetValueAsColor(); if (col != InvWarnText) kf.InitializeAsColor(kf.Time, InvWarnText); }
                        }
                    }
                }
            }
            _invB.Clear();
        }

        // 299r5 (R4-40): sylwetka pustego slotu (obrazek gry) jasna, alfa 0,35 na skorze; slot podswietlony przy przeciaganiu (styl Selected) - 0,8
        private static readonly Color InvSlotSil = Color.ConvertStringToColor("#F2E2BCFF");
        private const float InvSlotSilA = 0.35f, InvSlotSelA = 0.8f;
        private static readonly Color InvLabel = Color.ConvertStringToColor("#EAD6A2FF");   // napis B na zelazie/skorze/scenie (INK_LIGHT)

        private static void InvLayerAlpha(Brush b, string layer, float a)
        {
            var l = b.GetLayer(layer);
            if (l != null && l.AlphaFactor != a) l.AlphaFactor = a;
            foreach (var st in b.Styles)
            {
                var sl = st != null ? st.GetLayer(layer) : null;
                if (sl == null) continue;
                float want = st.Name == "Selected" ? InvSlotSelA : a;
                if (sl.AlphaFactor != want) sl.AlphaFactor = want;
            }
        }

        /// <summary>299r5 (R4-40): podpis nad slotem konia i sztandaru (makieta: HORSE / BANNER) - nazwa typu z lokalizacji gry (str_inventory_type_1
        /// "Mount", _26 "Banner") wersalikami, krojem B 14 j., jasny z ciemnym obrysem (na scenie 3D). W kolumnie slotow (nie w slocie - ten ma
        /// PositionYOffset -25 i wlasny uklad); MarginTop = gora slotu - 22.</summary>
        private static void InvSlotLabel(Scr624Ctx c, Widget col, Widget slot, BrushWidget bg)
        {
            string bn = Scr624Ctx.BaseName(c.GameBrush(bg));
            string id = bn == "InventoryMountSlot" ? "str_inventory_type_1" : bn == "InventoryBannerSlot" ? "str_inventory_type_26" : null;
            if (id == null || col == null || col is ListPanel) return;
            string txt = null;
            try { txt = TaleWorlds.Core.GameTexts.FindText(id).ToString(); } catch { }
            if (string.IsNullOrEmpty(txt)) return;
            var src = InvTextBrush(c, col);
            if (src == null) return;
            string key = bn == "InventoryMountSlot" ? "inv_lbl_mount" : "inv_lbl_banner";
            float top = slot.MarginTop + slot.PositionYOffset - 22f;
            var t = c.BText(col, key, src, 14, InvLabel, 130f, 20f, slot.HorizontalAlignment, VerticalAlignment.Top,
                            slot.MarginLeft, top, slot.MarginRight, 0f, TextHorizontalAlignment.Center, true, true);
            if (t == null) return;
            Scr624Ctx.BSetText(t, txt.ToUpperInvariant());
            // recenzja r5 pkt 2: prefab chowa slot konia w trybie Stealth przez IsHidden (IsVisible zostaje true) - napis tez; co klatke (InvLabelTick)
            bool vis = slot.IsVisible && !slot.IsHidden;
            if (t.IsVisible != vis) t.IsVisible = vis;
            int li = bn == "InventoryMountSlot" ? 0 : 1;
            _invLbl[li] = t; _invLblSlot[li] = slot;
        }

        private static readonly TextWidget[] _invLbl = new TextWidget[2];
        private static readonly Widget[] _invLblSlot = new Widget[2];

        /// <summary>Co klatke (2 napisy): widocznosc podpisu MOUNT/BANNER za slotem (zakladka stroju przelacza IsHidden bez przegladu).</summary>
        private static void InvLabelTick()
        {
            for (int i = 0; i < 2; i++)
            {
                var t = _invLbl[i];
                var s = _invLblSlot[i];
                if (t == null || s == null || t.ParentWidget == null) { _invLbl[i] = null; _invLblSlot[i] = null; continue; }
                bool vis = s.IsVisible && !s.IsHidden && s.ParentWidget != null;
                if (t.IsVisible != vis) t.IsVisible = vis;
            }
        }

        /// <summary>Pedzel pierwszego napisu w poddrzewie (najwyzej 200 widzetow) - zrodlo naszych napisow B (BText klonuje i zmienia kroj).</summary>
        internal static Brush InvTextBrush(Scr624Ctx c, Widget root)
        {
            if (root == null) return null;
            _invTb.Clear();
            _invTb.Add(root);
            for (int i = 0; i < _invTb.Count && _invTb.Count < 200; i++)
            {
                var w = _invTb[i];
                var tw = w as TextWidget;
                if (tw != null && !Scr624Ctx.IsOurs(tw)) { _invTb.Clear(); return c.GameBrush(tw); }
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _invTb.Add(ch); }
            }
            _invTb.Clear();
            return null;
        }

        private static readonly List<Widget> _invTb = new List<Widget>();

        // recenzja r5 pkt 8: wlasnosc IsWarned zapamietana wedlug typu napisu (r5: typ pierwszego napisu - zwykly TextWidget dawal null na zawsze)
        private static readonly Dictionary<Type, System.Reflection.PropertyInfo> _invIsWarned = new Dictionary<Type, System.Reflection.PropertyInfo>();

        /// <summary>299r5 (R4-39): ostrzezenie aktywne - WarningTextWidget.IsWarned napisu ramki (brak wlasnosci: rodzic ramki wlaczony - prefab
        /// IsEnabled="@...Warned"). Pusty albo ukryty napis - nieaktywne.</summary>
        private static bool InvWarned(Widget box)
        {
            for (int k = 0; k < box.ChildCount; k++)
            {
                var tw = box.GetChild(k) as TextWidget;
                if (tw == null || !tw.IsVisible || string.IsNullOrEmpty(tw.Text)) continue;
                var ty = tw.GetType();
                System.Reflection.PropertyInfo pi;
                if (!_invIsWarned.TryGetValue(ty, out pi))
                {
                    try { pi = ty.GetProperty("IsWarned"); } catch { pi = null; }
                    if (pi != null && pi.PropertyType != typeof(bool)) pi = null;
                    if (_invIsWarned.Count < 16) _invIsWarned[ty] = pi;
                }
                if (pi != null)
                {
                    try { return (bool)pi.GetValue(tw, null); } catch { }
                }
                var par = box.ParentWidget;
                return par == null || par.IsEnabled;
            }
            return false;
        }

        /// <summary>R2-55/R2-56: pusta lista - lewa strona w trybie Discard: koksownik z podpisem; inne puste listy: herb i 'Brak'.
        /// 299r4 (R3-45): krotka lista (wiersze zajmuja mniej niz okno - 240 j.) - herb bez napisu pod ostatnim wierszem (prawa lista 85% pusta).</summary>
        private static void InvEmptyB(Scr624Ctx c, int side)
        {
            var p = c.FindById(c.Root, side == 0 ? "LeftPanel" : "RightPanel");
            var lw = p != null ? c.FindById(p, side == 0 ? "OtherInventoryListWidget" : "PlayerInventoryListWidget") : null;
            var inner = lw != null ? c.FindById(lw, "InnerPanel") : null;
            var sp = lw != null ? c.FindById(lw, "InventoryListScrollablePanel") : null;
            string kb = side == 0 ? "inv_wm_l" : "inv_wm_r", kd = "inv_wm_discard", kc = side == 0 ? "inv_wm_cl" : "inv_wm_cr";
            if (inner == null) return;
            int rows = 0;
            for (int i = 0; i < inner.ChildCount; i++) { var r = inner.GetChild(i); if (r != null && !Scr624Ctx.IsOurs(r) && r.IsVisible && !r.IsHidden) rows++; }
            bool discard = side == 0 && InvDiscardMode();
            // krotka lista: dol wierszy (z ukladu) do dolu okna listy
            float rowsBottom = -1f, room = 0f;
            if (rows > 0 && Geom624.Ok && sp != null && Geom624.SizeY(sp) >= 1f && Geom624.SizeY(inner) >= 1f && Geom624.SizeY(p) >= 1f)
            {
                float k = c.K;
                rowsBottom = (Geom624.PosY(inner) + Geom624.SizeY(inner) - Geom624.PosY(p)) * k;
                room = (Geom624.PosY(sp) + Geom624.SizeY(sp) - Geom624.PosY(inner) - Geom624.SizeY(inner)) * k;
            }
            bool crest = rows > 0 && rowsBottom > 0f && room >= 240f;
            string key = rows > 0 ? (crest ? kc : null) : (discard ? kd : kb);
            foreach (var other in new[] { kb, kd, kc })
            {
                if (other == kd && side != 0) continue;
                if (other != key) PtHideOurs(c, other);
                if (other != key || other == kc) PtHideOurs(c, other + "_t");
            }
            // recenzja r5 pkt 5 (R4-40, makieta-ekwipunek): slot Discard - pole upuszczania z podwojna linia 8 j. wewnatrz okna pustej listy
            if (side == 0)
            {
                const string kz = "inv_discard_zone";
                bool zone = discard && rows == 0 && sp != null && sp.IsVisible && Geom624.Ok && Geom624.SizeY(sp) >= 40f && Geom624.SizeY(p) >= 1f
                            && c.A != null && c.A.Get("party/discard_zone") != null;
                if (!zone) PtHideOurs(c, kz);
                else
                {
                    float k = c.K;
                    float zl = (float)Math.Round((Geom624.PosX(sp) - Geom624.PosX(p)) * k + 8f);
                    float zt = (float)Math.Round((Geom624.PosY(sp) - Geom624.PosY(p)) * k + 8f);
                    float zr = (float)Math.Round((Geom624.PosX(p) + Geom624.SizeX(p) - Geom624.PosX(sp) - Geom624.SizeX(sp)) * k + 8f);
                    float zb = (float)Math.Round((Geom624.PosY(p) + Geom624.SizeY(p) - Geom624.PosY(sp) - Geom624.SizeY(sp)) * k + 8f);
                    var z = zl >= 0f && zt >= 0f && zr >= 0f && zb >= 0f ? c.InsertBg(p, kz, "party/discard_zone", zl, zt, zr, zb, 1f, 1) : null;
                    if (z == null) PtHideOurs(c, kz);
                    else if (!z.IsVisible) z.IsVisible = true;
                }
            }
            if (key == null) return;
            string art = key == kc ? "party/wm_crest" : discard ? "party/wm_discard" : "party/wm_brak";
            var wm = c.InsertBg(p, key, art, 0f, 0f, 0f, 0f, 1f, 1);
            if (wm == null) return;
            // 299r5 (R4-43): herb i koksownik bez napisu w obrazku (520x292 / 560x440 px) - napis z lokalizacji gry pod nimi (ten sam kroj co druzyna)
            float w = key == kc ? 220f : discard ? 280f : 260f, h = key == kc ? 127f : discard ? 220f : 146f;
            if (key != kc)
            {
                const float th = 28f;
                string txt = discard ? new TaleWorlds.Localization.TextObject("{=arm299r5dsc}Drag items here to discard").ToString() : PtEmptyWord();
                // pod obrazkiem 8 j. (oba wysrodkowane w pionie: obrazek z MarginTop 120 - gora napisu = gora obrazka + h + 8)
                PtEmptyText(c, p, key + "_t", InvTextBrush(c, p), txt, discard ? 360f : 260f, th, VerticalAlignment.Center, 136f + h + th);
            }
            if (wm.WidthSizePolicy != SizePolicy.Fixed) wm.WidthSizePolicy = SizePolicy.Fixed;
            if (wm.HeightSizePolicy != SizePolicy.Fixed) wm.HeightSizePolicy = SizePolicy.Fixed;
            if (wm.SuggestedWidth != w) wm.SuggestedWidth = w;
            if (wm.SuggestedHeight != h) wm.SuggestedHeight = h;
            if (wm.HorizontalAlignment != HorizontalAlignment.Center) wm.HorizontalAlignment = HorizontalAlignment.Center;
            if (key == kc)
            {
                // herb 40 j. pod ostatnim wierszem, srodek wolnego miejsca nie nizej niz 140 j. od dolu listy
                float mt = (float)Math.Round(rowsBottom + Math.Min(40f + Math.Max(0f, (room - 40f - h) / 2f - 60f), room - h - 8f));
                if (wm.VerticalAlignment != VerticalAlignment.Top) wm.VerticalAlignment = VerticalAlignment.Top;
                if (Math.Abs(wm.MarginTop - mt) > 0.5f) wm.MarginTop = mt;
            }
            else
            {
                if (wm.VerticalAlignment != VerticalAlignment.Center) wm.VerticalAlignment = VerticalAlignment.Center;
                if (wm.MarginTop != 120f) wm.MarginTop = 120f;   // pod wstega, Search i naglowkami kolumn
            }
            if (!wm.IsVisible) wm.IsVisible = true;
        }

        /// <summary>Lewa strona to Discard (InventoryMode.Default - bez handlu, lupu, schowka).</summary>
        private static bool InvDiscardMode()
        {
            try
            {
                var g = TaleWorlds.Core.Game.Current;
                var gs = g != null && g.GameStateManager != null ? g.GameStateManager.ActiveState as TaleWorlds.CampaignSystem.GameState.InventoryState : null;
                return gs != null && gs.InventoryMode == Helpers.InventoryScreenHelper.InventoryMode.Default;
            }
            catch { return false; }
        }

        // ------------------------------------------------------------ przywracanie

        /// <summary>Z RestoreAll (warstwa zywa - klony wierszy z powrotem) albo Forget (drzewo porzucone - tylko czyszczenie).</summary>
        static partial void ForgetInventory624(Scr624Ctx c)
        {
            if (_fBlp != null && _invMain.Count > 0 && c.Layer != null && c.LayerLive())
            {
                foreach (var kv in _invMain)
                {
                    try
                    {
                        if (!ReferenceEquals(_fBlp.GetValue(kv.Key), kv.Value.Mine)) continue;   // gra juz podmienila pedzel - jej zostaje
                        _fBlp.SetValue(kv.Key, kv.Value.Game);
                        kv.Key.OnBrushChanged();
                    }
                    catch { }
                }
            }
            _invMain.Clear(); _invMainList.Clear(); _invDone.Clear(); _invKeys.Clear(); _invGone.Clear(); _invTmp.Clear(); _invSlotKeys.Clear(); _invB.Clear(); _invShields.Clear(); RawTextRestore(c, _invTxt);
            _invScan = 0;
            _ptFades.Clear();
            for (int i = 0; i < 2; i++) { _invLbl[i] = null; _invLblSlot[i] = null; }
        }
    }
}
