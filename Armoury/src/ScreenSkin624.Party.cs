using System;
using System.Collections.Generic;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 624 - EKRAN DRUZYNY (GauntletPartyScreen, korzen PartyScreenWidget Id "PartyScreen"; plan 624 pkt 3.2). Tylko zmiany w czasie dzialania z zapisem
    /// (Scr624Ctx): zadnych pedzli/prefabow o nazwach gry, Id i rodzice nietkniete, nic nie usuwamy. Latki VM (ROT egzekucja, PartyScreenKit, CaptiveRags,
    /// Headsman) nietkniete - ekran nie dotyka VM (poza zdjeciami autotestu w StewardReport618.Scr624Party.cs).
    /// MIEJSCE (RoomParty624, takze bez wygladu przy ScreenRoom624): boczne panele i Cancel/Reset/Done robi baza (RoomTable / ApplyRoomBase);
    /// tu etykiety zmian (morale/zloto/konie/wplywy - ListPanel nad przyciskami) przesuwane w gore o tyle, o ile baza podniosla przyciski, oraz popupy
    /// Upgrade/Recruit (ramka i Done popupu nad linia, gdy popup otwarty). Lista formacji jest w prefabie gry zakomentowana - nic do pilnowania.
    /// WYGLAD (ApplyParty624, klucz ScreenSkin624 + ScreenSkin624Party, pasek w stylu 1): len + arras u gory (Backdrop), tytul "PARTY" na wstedze
    /// (band_title) atramentem, boczne panele Frame1.Broken.* ukryte z pergaminem (sheet) jako pierwszym dzieckiem (jedzie z animacja wysuwania),
    /// naglowek panelu: waski pas arrasu (58 j.) z nazwa druzyny na kartuszu, sklad (ikony typow) i "Custom" na pergaminie (czytelnosc: atrament na
    /// arrasie bylby nieczytelny - odstepstwo od "pas arrasu 100 j." planu), Upgrade/Recruit/Custom jako tabliczki pergaminu, naglowki sekcji Troops/
    /// Prisoners na pasie sort_bar ze sznurem (przekroczony limit: czerwien zamiast migania jasnym), strzalki atramentem, wiersze (Id Main) przez
    /// RowWatcher: nieprzezroczysty pergamin (624z; co drugi ciemniejszy), najechany cieply, wybrany czerwony; nazwa atramentem 22, liczba 24; XP i konformizm w ochrze,
    /// egzekucja w czerwieni. Rozwiniecie wiersza (suwak, przyciski rozmowy/werbunku) zostaje ciemne jak w grze - na nim jasne napisy i ciemne
    /// przyciski gry. Srodek: imie i poziom na kartuszu, etykiety zmian na papierze (tip_paper). Popupy Upgrade/Recruit (prefab ROT): pergamin pod
    /// ramka (nad Done popupu nie siega - 624z) i atrament na napisach ramki; wnetrze (Dent) jednolite ciemne okienko atramentu z wierszami ulepszen
    /// gry, plakieta tytulu jako wstega (624z).
    /// Tryby (Dismiss, lup AIInfluence, garnizon, BK PartyScreenHelper, jency po bitwie): te same Id, lewy panel bywa pusty - wszystko opcjonalne.
    /// Szukanie tylko po bezposrednich dzieciach znanych widzetow (Widget.FindChild(id, true) alokuje liste calego drzewa - z setkami jencow drogo).
    /// </summary>
    internal static partial class ScreenSkin624
    {
        // ------------------------------------------------------------ stan ekranu (czyszczony w ForgetParty624)
        private static Widget _ptScr;
        private static readonly Scr624Ctx.RowWatcher[] _ptRows = new Scr624Ctx.RowWatcher[4];
        private static readonly Widget[] _ptPopup = new Widget[2];
        private static readonly bool[] _ptPopVis = new bool[2];
        private static readonly List<Widget> _ptWalk = new List<Widget>();
        private static readonly List<Widget> _ptKids = new List<Widget>();
        private static readonly Action<Scr624Ctx, Widget, int> _ptStyleRow = PtStyleRow;
        private static readonly Func<Widget, bool> _ptExceptPanel = PtExceptPanel;
        private static readonly Func<Widget, bool> _ptExceptRow = PtExceptRow;
        private static readonly Func<Widget, bool> _ptExceptPopup = PtExceptPopup;

        private static readonly string[] PtPanelIds = { "OtherPartyPanel", "MainPartyPanel" };
        private static readonly string[] PtScrollIds = { "OtherPartyScrollablePanel", "MainPartyScrollablePanel" };
        private static readonly string[] PtInnerIds = { "OtherPartyInnerPanel", "MainPartyInnerPanel" };
        private static readonly string[][] PtToggleIds =
        {
            new[] { "OtherPartyTroopsToggleWidget", "OtherPartyPrisonersToggleWidget" },
            new[] { "MainPartyTroopsToggleWidget", "MainPartyPrisonersToggleWidget" },
        };
        private static readonly string[][] PtListIds =
        {
            new[] { "OtherPartyTroopsList", "OtherPartyPrisonersList" },
            new[] { "MainPartyTroopsList", "MainPartyPrisonersList" },
        };
        private static readonly string[] PtRowKeys = { "party_rows_ot", "party_rows_op", "party_rows_mt", "party_rows_mp" };
        private static readonly string[] PtLabelIds = { "MoraleLabelContainer", "TradeLabelContainer", "HorseLabelContainer", "InfluenceLabelContainer" };
        private static readonly string[] PtPopupIds = { "UpgradePopup", "RecruitPopup" };
        private static readonly string[] PtPopupFrameNames = { "popup UpgradePopup", "popup RecruitPopup" };
        private static readonly string[] PtPopupDoneNames = { "popup UpgradePopup Done", "popup RecruitPopup Done" };

        private static readonly Color PtHover = Color.ConvertStringToColor("#F3DDB0FF");      // naglowek sekcji najechany - cieplejszy pergamin
        private static readonly Color PtPressed = Color.ConvertStringToColor("#D9C49AFF");
        private static readonly Color PtBarBack = Color.ConvertStringToColor("#2B1D1266");    // tlo paska XP/konformizmu: atrament 40%
        private static readonly Color PtExecute = Color.ConvertStringToColor("#C8473AFF");    // czaszka egzekucji na ciemnym gniezdzie - czerwien czytelna na ciemnym
        // 624z: wiersz co drugi - nieprzezroczysty pergamin (sheet_fill) przyciemniony o ok. 4,5% (jak dawny row_alt na karcie)
        private static readonly Color PtRowAlt = new Color(0.955f, 0.955f, 0.95f, 1f);
        // 624z: wnetrze popupu ulepszen (Party.UpgradePopup.Dent - czarny 47% + brudna ramka dent_leftlist) - jednolite ciemne okienko atramentu
        private static readonly Color PtDent = Color.ConvertStringToColor("#2B1D12E6");

        private const float PtArrasH = 58f;   // pas arrasu w naglowku panelu (jednostki)

        /// <summary>Bezposrednie dziecko o tym Id (bez rekurencji - FindChild(id, true) alokuje liste calego poddrzewa).</summary>
        private static Widget Kid(Widget w, string id) { return w != null ? w.FindChild(id, false) : null; }

        private static string SprName(Scr624Ctx c, Widget w)
        {
            if (w == null || w is BrushWidget) return null;
            var s = c.OrigSprite(w);
            return s != null ? s.Name : null;
        }

        private static bool EndsWith(string s, string tail) { return s != null && s.EndsWith(tail, StringComparison.OrdinalIgnoreCase); }

        // ------------------------------------------------------------ punkty wpiecia bazy

        static partial void ForgetParty624(Scr624Ctx c)
        {
            _ptScr = null;
            for (int i = 0; i < _ptRows.Length; i++) _ptRows[i] = null;
            for (int i = 0; i < 2; i++) { _ptPopup[i] = null; _ptPopVis[i] = false; }
            _ptWalk.Clear(); _ptKids.Clear(); _ptHpFills.Clear(); _ptChips.Clear(); _ptThumbKeys.Clear(); _snap.Clear();
            for (int i = 0; i < 4; i++) { _ptSecList[i] = null; _ptSecState[i] = -1; }
            for (int i = 0; i < 2; i++) { _ptPopExtra[i] = 0f; _ptPopSeen[i] = 0; _ptPopBase[i] = 0f; }
            _ptFades.Clear();
            RawTextRestore(c, _ptTxt);   // 299r4 recenzja 1: wersaliki byly tylko w wyswietlaniu - tekst gry z powrotem
        }

        /// <summary>Co klatke, tanio: popup Upgrade/Recruit otwarty albo zamkniety - przeglad od razu (ramka i Done popupu nad linia bez czekania 0,5 s).</summary>
        static partial void TickParty624(Scr624Ctx c)
        {
            for (int i = 0; i < 2; i++)
            {
                var p = _ptPopup[i];
                bool v = p != null && p.IsVisible;
                if (v != _ptPopVis[i]) { _ptPopVis[i] = v; c.Resweep = true; }
                // 299r4 recenzja 5: wysokosc okna listy mierzona dopiero po 2. klatce widocznego popupu (uklad gry juz policzony)
                if (!v) _ptPopSeen[i] = 0;
                else if (_ptPopSeen[i] < 3 && ++_ptPopSeen[i] == 2) c.Resweep = true;
            }
            PtHealthTick(c);
            if (!c.SkinApplied) return;
            PtSnapTick();   // 299r4 (R3-44): przewijanie pelnymi wierszami
            PtFadeTick(c);   // 299r5 (R4-42): zanik na dole listy
            PtUpperTick(c);   // 299r4 recenzja 7: etykieta odswiezona przez gre - wersaliki w tej samej klatce
            // 299r4 (R3-44): sekcja zwinieta/rozwinieta albo opustoszala - znak wodny 'Brak' od razu (nie po 0,5 s)
            for (int i = 0; i < 4; i++)
            {
                var l = _ptSecList[i];
                int st = l == null || l.ParentWidget == null ? -1 : (l.IsVisible ? 1 : 0) + (PtRowCount(l) > 0 ? 2 : 0);
                if (st != _ptSecState[i]) { _ptSecState[i] = st; c.Resweep = true; }
            }
        }

        /// <summary>Miejsce nad paskiem wlasne ekranu (po ApplyRoomBase: boczne panele i Cancel/Reset/Done juz nad linia).</summary>
        static partial void RoomParty624(Scr624Ctx c)
        {
            var scr = c.Mark;
            if (scr == null) return;
            PtFindPopups(scr);
            // etykiety zmian (ListPanel MarginBottom 125 nad przyciskami): w gore o tyle, o ile baza podniosla przyciski zamkniecia
            var list = PtLabelList(scr);
            if (list != null)
            {
                var close = FindCloseButtons(c, c.Root);
                float shift = close != null ? Math.Max(0f, close.MarginBottom - c.Orig(close, F624.MB)) : 0f;
                c.Put(list, F624.MB, c.Orig(list, F624.MB) + shift);
                c.WatchClear("etykiety zmian", list);
            }
            // popupy Upgrade/Recruit: ramka (MarginBottom 110) i Done popupu (PositionYOffset -62) nad linia - tylko otwarte (rodzic z ukladem).
            // 624z-baza: Done i ramka w gore o TO SAMO (uklad gry: Done siedzi na dolnej krawedzi ramki); wczesniej Done na linii + 6, a ramka na linii -
            // ramka wchodzila na Done o cala jego wysokosc (623z2 druzyna-upgrade)
            // 299r5 (R4-42): oba panele z ta sama dolna krawedzia >= 24 j. nad pasem akcji
            if (PtB(c)) PtLevelPanels(c, Kid(scr, PtPanelIds[0]), Kid(scr, PtPanelIds[1]));
            if (PtB(c)) { PtPopupRoomB(c, scr); return; }
            for (int i = 0; i < 2; i++)
            {
                var p = _ptPopup[i];
                if (p == null || !p.IsVisible) continue;
                var frame = PtPopupFrame(p);
                var done = PtPopupDone(p);
                bool fOk = frame != null && c.ParentAtBottom(frame), dOk = done != null && c.ParentAtBottom(done);
                if (c.Line <= 0f || (!fOk && !dOk)) continue;
                float delta;
                if (dOk) delta = Math.Max(0f, c.Line + 6f - (c.Orig(done, F624.MB) - c.Orig(done, F624.PY)));   // dol Done od dolu ekranu w grze = MB - PY
                else delta = Math.Max(0f, c.Line - c.Orig(frame, F624.MB));
                if (dOk) { c.Put(done, F624.MB, c.Orig(done, F624.MB) + delta); c.WatchClear(PtPopupDoneNames[i], done); }
                if (fOk) { c.Put(frame, F624.MB, c.Orig(frame, F624.MB) + delta); c.WatchClear(PtPopupFrameNames[i], frame); }
            }
        }

        /// <summary>Wyglad w stylu (co przeglad - zmiany z zapisem sa idempotentne; wiersze tylko przy rejestracji listy i przy zmianie liczby wierszy).</summary>
        static partial void ApplyParty624(Scr624Ctx c)
        {
            var scr = c.Mark;
            if (scr == null || c.A == null) return;
            if (!ReferenceEquals(_ptScr, scr)) { ForgetParty624(c); _ptScr = scr; }
            PtFindPopups(scr);

            // 299r5 (R4-45): w stylu B bez lnu - komnata gry za postacia jak w Ekwipunku (r4: model i kon rzucaly cien na plaska skore)
            c.Backdrop(scr, 0, PtB(c) ? 0f : 0.85f);   // len pod trescia (nad InventoryBackground gry), arras 150 j. u gory; model 3D (CharacterTableauWidget) nad tlem
            PtTitle(c, scr);
            for (int side = 0; side < 2; side++)
            {
                var panel = Kid(scr, PtPanelIds[side]);
                if (panel == null) continue;   // tryb bez drugiej strony - bez logu
                PtPanel(c, panel, side);
                if (PtB(c))
                {
                    // 299r5 (R4-42): suwak B (bez listwy przy pustej liscie) i zanik 24 j. na dole okna (nad przypietym naglowkiem Prisoners)
                    PtScrollB(c, Kid(panel, side == 0 ? "OtherPartyScrollbar" : "MainPartyScrollbar"));
                    var spw = Kid(panel, PtScrollIds[side]) as ScrollablePanel;
                    var spClip = Kid(spw, "MyClipRect");
                    PtFade(c, panel, spw, side == 0 ? "party_fade_l" : "party_fade_r", Kid(spClip, PtToggleIds[side][1]));
                    // recenzja r5 pkt 3: zanik takze u gory okna (pod przypietym naglowkiem TROOPS/PRISONERS), gdy nad oknem sa wiersze
                    PtFade(c, panel, spw, side == 0 ? "party_fade_lt" : "party_fade_rt", Kid(spClip, PtToggleIds[side][0]), true, Kid(spClip, PtToggleIds[side][1]));
                }
                var clip = Kid(Kid(panel, PtScrollIds[side]), "MyClipRect");
                if (clip == null) { c.Miss("MyClipRect w " + PtPanelIds[side]); continue; }
                for (int k = 0; k < 2; k++)
                {
                    var t = Kid(clip, PtToggleIds[side][k]);
                    if (t != null) PtToggle(c, t);
                    var holder = Kid(Kid(clip, PtInnerIds[side]), PtListIds[side][k]);
                    var list = Kid(holder, "List");
                    if (list == null) continue;
                    PtListShadow(c, holder);
                    int ri = side * 2 + k;
                    if (_ptRows[ri] == null || !ReferenceEquals(_ptRows[ri].List, list)) _ptRows[ri] = c.Rows(PtRowKeys[ri], list, _ptStyleRow);
                    else PtRowsCheck(c, list, ri);
                }
            }
            PtCenter(c, scr);
            for (int i = 0; i < 2; i++) if (_ptPopup[i] != null) PtPopup(c, _ptPopup[i], i);
            if (PtB(c)) { PtEmpty(c, scr); PtCloseUnderPopup(c); }
        }

        // ------------------------------------------------------------ czesci ekranu

        private static void PtFindPopups(Widget scr)
        {
            for (int i = 0; i < 2; i++)
            {
                var p = _ptPopup[i];
                if (p == null || !ReferenceEquals(p.ParentWidget, scr)) _ptPopup[i] = Kid(scr, PtPopupIds[i]);
            }
        }

        /// <summary>Plakieta tytulu (Widget bez Id ze sprite'em StdAssets\tabbar_standart, PositionYOffset animuje TopMenu - nietkniety): sprite schowany,
        /// wstega band_title jako pierwsze dziecko, napis atramentem.</summary>
        private static void PtTitle(Scr624Ctx c, Widget scr)
        {
            Widget title = null;
            for (int i = 0; i < scr.ChildCount; i++)
            {
                var w = scr.GetChild(i);
                if (w != null && !Scr624Ctx.IsOurs(w) && EndsWith(SprName(c, w), "tabbar_standart")) { title = w; break; }
            }
            if (title == null) { c.Miss("plakieta tytulu (tabbar_standart)"); return; }
            c.PutSpr(title, null);
            float h = title.SuggestedHeight > 0f ? title.SuggestedHeight : 182f;
            // 299r3 (R2-54): tytul "PARTY" nie dotyka gory ekranu - tabliczka 56 j. od 16 j. (jak kartusz SKILLS postaci), pismo 34 w osi tabliczki
            bool b3 = PtB(c);
            float top = b3 ? PtTitleTop : 8f, bh = b3 ? PlateH624 : 66f;
            c.InsertBg(title, "party_title", "band_title", b3 ? 210f : 150f, top, b3 ? 210f : 150f, Math.Max(0f, h - top - bh));
            for (int i = 0; i < title.ChildCount; i++)
            {
                var tw = title.GetChild(i) as TextWidget;
                if (tw == null) continue;
                var b = c.Own(tw);
                if (b != null) { Scr624Ctx.Ink(b, Ink624.Text, b3 ? 34 : 0); NoHalo624(b); }
                if (b3)
                {
                    // napis gry: 80 j. od gory plakiety - srodek napisu w srodku tabliczki (top + 28)
                    c.Put(tw, F624.SH, bh);
                    c.Put(tw, F624.MT, top);
                }
            }
        }

        /// <summary>Boczny panel: Frame1.Broken.* ukryty, pergamin pod spodem, naglowek, sklad, przyciski, napisy (lista wierszy osobno - RowWatcher).</summary>
        private static void PtPanel(Scr624Ctx c, Widget panel, int side)
        {
            var pb = panel as BrushWidget;
            if (pb != null) { var b = c.Own(pb); if (b != null) Scr624Ctx.HideLayers(b); }
            c.InsertBg(panel, side == 0 ? "party_sheet_l" : "party_sheet_r", "sheet");
            if (PtB(c)) { PtInset(c, panel, side); PtFullRows(c, panel, side); }
            _ptChips.Clear();

            _ptKids.Clear();
            for (int i = 0; i < panel.ChildCount; i++)
            {
                var ch = panel.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch) || ch is ScrollablePanel) continue;
                if (ch.Id != null && ch.Id.EndsWith("Scrollbar", StringComparison.Ordinal)) continue;
                _ptKids.Add(ch);
            }
            for (int i = 0; i < _ptKids.Count; i++)
            {
                var ch = _ptKids[i];
                PtCollect(ch);
                for (int k = 0; k < _ptWalk.Count; k++) PtStatic(c, _ptWalk[k], side);
                _ptWalk.Clear();
                c.InkPass(ch, _ptExceptPanel);   // pozostale jasne napisy (sklad, liczby Upgrade/Recruit, "Custom")
            }
            _ptKids.Clear();
            // 299r4 (R3-44): napis chipu Custom (przycisk wtorny B - ciemna skora) jasny, po InkPass
            for (int i = 0; i < _ptChips.Count; i++)
            {
                PtCollect(_ptChips[i]);
                for (int k = 0; k < _ptWalk.Count; k++)
                {
                    var t = _ptWalk[k] as BrushWidget;
                    if (t == null || !(t is TextWidget || t is RichTextWidget)) continue;
                    var tb = c.Own(t);
                    if (tb != null) { Scr624Ctx.Ink(tb, Ink624.Plate); NoHalo624(tb); }
                }
                _ptWalk.Clear();
            }
            _ptChips.Clear();
        }

        /// <summary>Poddrzewo do _ptWalk (bez rozwijanej listy sortowania - ciemne okienko gry), najwyzej 400 widzetow.</summary>
        private static void PtCollect(Widget root)
        {
            _ptWalk.Clear();
            _ptWalk.Add(root);
            for (int i = 0; i < _ptWalk.Count && _ptWalk.Count < 400; i++)
            {
                var w = _ptWalk[i];
                if (PtExceptPanel(w)) continue;
                for (int k = 0; k < w.ChildCount; k++)
                {
                    var ch = w.GetChild(k);
                    if (ch != null && !Scr624Ctx.IsOurs(ch)) _ptWalk.Add(ch);
                }
            }
        }

        private static void PtStatic(Scr624Ctx c, Widget w, int side)
        {
            var bw = w as BrushWidget;
            if (bw == null)
            {
                string s = SprName(c, w);
                if (s == null) return;
                if (EndsWith(s, "header_left") || EndsWith(s, "header_right"))
                {
                    // naglowek panelu: ciemny sprite schowany, waski pas arrasu u gory (nazwa druzyny na kartuszu nad nim)
                    c.PutSpr(w, null);
                    if (PtB(c)) { c.RemoveBg(side == 0 ? "party_arras_l" : "party_arras_r"); return; }   // 299r3: arkusz w ramie bez pasa arrasu
                    var a = c.InsertBg(w, side == 0 ? "party_arras_l" : "party_arras_r", "top_arras");
                    if (a != null)
                    {
                        if (a.HeightSizePolicy != SizePolicy.Fixed) a.HeightSizePolicy = SizePolicy.Fixed;
                        if (a.SuggestedHeight != PtArrasH) a.SuggestedHeight = PtArrasH;
                        if (a.VerticalAlignment != VerticalAlignment.Top) a.VerticalAlignment = VerticalAlignment.Top;
                    }
                }
                else if (s.IndexOf("icon_troop_type", StringComparison.OrdinalIgnoreCase) >= 0) c.PutCol(w, Ink624.Text);   // sklad: ikony atramentem
                else if (EndsWith(s, "frame_right_dropshadow_frombelow")) c.PutVis(w, false);                                // cien od dolu - na pergaminie brudzi
                return;
            }
            string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
            if (bn == null) return;
            switch (bn)
            {
                case "Party.Text.Name":
                    {
                        var b = c.Own(bw);
                        if (b != null) { Scr624Ctx.Ink(b, Ink624.Text); NoHalo624(b); if (b.TextHorizontalAlignment != TextHorizontalAlignment.Center) b.TextHorizontalAlignment = TextHorizontalAlignment.Center; }
                        string cart = CartArt624(c);
                        PlateFix624(c, c.InsertBgSibling(w, side == 0 ? "party_cart_l" : "party_cart_r", cart, 4f), cart);   // 299r2: 56 j., konce nie nachodza (Dismiss)
                        break;
                    }
                case "Inventory.Tuple.Extension.StockButton":   // Upgrade / Recruit (TYLKO te przyciski panelu - wiersze nie sa w tym przegladzie)
                    PtParch(c, bw);
                    break;
                case "Quest.Sorting.Dropdown.Center.Small":     // "Custom" (sortowanie)
                    {
                        var b = c.Own(bw);
                        if (b == null) break;
                        // 299r4 (R3-44): chip = przycisk wtorny B (skora w mosieznej obwodce, napis jasny - PtPanel po InkPass)
                        var sec = PtB(c) ? c.A.Get("party/btn_sec") : null;
                        if (sec != null)
                        {
                            var sh = c.A.Get("party/btn_sec_hover") ?? sec;
                            Scr624Ctx.StyleStates(b, "Default", sec, sh, sec, sh, sec);
                            Scr624Ctx.LayerSprite(b, "Hovered", sh, true);
                            if (!_ptChips.Contains(w)) _ptChips.Add(w);
                        }
                        else
                        {
                            Scr624Ctx.LayerSprite(b, "Default", c.A.Get("btn_parch_normal"), true);
                            Scr624Ctx.LayerSprite(b, "Hovered", c.A.Get("btn_parch_hover"), true);
                        }
                        Scr624Ctx.ZeroOffsets(b);
                        break;
                    }
                case "Party.Sort.Order.Button.Ascending":       // recenzja 624-party: jasna strzalka kierunku sortowania na pergaminie
                case "Party.Sort.Order.Button.Descending":      // (sprite gry przyciemniony - kierunek i VerticalFlip pedzla zostaja)
                    PtTint(c, bw, Ink624.Text);
                    break;
            }
        }

        /// <summary>Tabliczka pergaminu ze sznurem we wszystkich stanach (klon w widzecie).</summary>
        private static void PtParch(Scr624Ctx c, BrushWidget bw)
        {
            var b = c.Own(bw);
            if (b == null) return;
            Scr624Ctx.StyleStates(b, "Default", c.A.Get("btn_parch_normal"), c.A.Get("btn_parch_hover"), c.A.Get("btn_parch_pressed"), null, c.A.Get("btn_parch_disabled"));
            Scr624Ctx.ZeroOffsets(b);
        }

        /// <summary>Naglowek sekcji (PartyHeaderToggleWidget, Party.Toggle.Left/Right): pas sort_bar ze sznurem u dolu (nieprzezroczysty - naglowek przypiety
        /// rysuje sie nad wierszami), napisy atramentem (limit przekroczony: czerwien), wskaznik zwiniecia i "przenies wszystko" atramentem.</summary>
        private static void PtToggle(Scr624Ctx c, Widget t)
        {
            var tb = t as BrushWidget;
            if (tb != null)
            {
                var b = c.Own(tb);
                var hdr = PtB(c) ? c.A.Get("party/hdr") : null;
                var bar = c.A.Get("sort_bar");
                if (b != null && hdr != null)
                {
                    // 299r3 (R2-54): naglowek Troops/Prisoners na skorze z mosiezna listwa (bez plaskiego pasa), najechany jasniejsza skora
                    var hov = c.A.Get("party/hdr_hover") ?? hdr;
                    Scr624Ctx.LayerSprite(b, "Default", hdr, true);
                    Scr624Ctx.LayerSprite(b, "HoverLayer", hov, true);
                    Scr624Ctx.LayerSprite(b, "PressedLayer", hdr, true);
                    Scr624Ctx.ZeroOffsets(b);
                    PtHeaderToggle(c, t);
                    return;
                }
                if (b != null && bar != null)
                {
                    Scr624Ctx.LayerSprite(b, "Default", bar, true);
                    Scr624Ctx.LayerSprite(b, "HoverLayer", bar, true);
                    Scr624Ctx.LayerSprite(b, "PressedLayer", bar, true);
                    Scr624Ctx.LayerColor(b, "HoverLayer", PtHover);
                    Scr624Ctx.LayerColor(b, "PressedLayer", PtPressed);
                    Scr624Ctx.ZeroOffsets(b);
                }
            }
            for (int i = 0; i < t.ChildCount; i++)
            {
                var ch = t.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (ch is ButtonWidget) { PtTint(c, ch as BrushWidget, Ink624.Text); continue; }   // przenies wszystko (strzalki)
                if (ch.Id != "Description") continue;
                for (int k = 0; k < ch.ChildCount; k++)
                {
                    var d = ch.GetChild(k) as BrushWidget;
                    if (d == null) continue;
                    if (d.Id == "CollapseIndicator") { PtTint(c, d, Ink624.Text); continue; }
                    if (!(d is TextWidget) && !(d is RichTextWidget)) continue;
                    var b = c.Own(d);
                    if (b != null) { PtInkToggle(b); NoHalo624(b); }
                }
            }
        }

        /// <summary>Kolor wszystkich warstw pedzla (obrazki jasne - po pomnozeniu atrament) we wlasnym klonie.</summary>
        private static void PtTint(Scr624Ctx c, BrushWidget bw, Color col)
        {
            if (bw == null) return;
            var b = c.Own(bw);
            if (b == null) return;
            foreach (var l in b.Layers) if (l != null) Scr624Ctx.LayerColor(b, l.Name, col);
        }

        /// <summary>Party.Text.Toggle: atrament, najechany i limit przekroczony czerwienia, wylaczony wyblakly; animacja ostrzezenia (jasny &lt;-&gt; czerwony)
        /// we wlasnym klonie miga atrament &lt;-&gt; czerwien (jasna klatka na pergaminie bylaby niewidoczna).</summary>
        private static void PtInkToggle(Brush b)
        {
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                Color want;
                switch (st.Name)
                {
                    case "Hovered": case "OverLimit": want = Ink624.Rubric; break;
                    case "Disabled": want = Ink624.Faded; break;
                    default: want = Ink624.Text; break;
                }
                if (st.FontColor != want) st.FontColor = want;
            }
            foreach (var an in b.GetAnimations())
            {
                var sa = an != null ? an.StyleAnimation : null;
                if (sa == null) continue;
                foreach (var p in sa.Collections)
                {
                    if (p == null || p.PropertyType != BrushAnimationProperty.BrushAnimationPropertyType.FontColor) continue;
                    foreach (var kf in p.KeyFrames)
                    {
                        var col = kf.GetValueAsColor();
                        var to = Ink624.Lum(col) > 0.6f ? Ink624.Text : Ink624.Rubric;
                        if (col != to) kf.InitializeAsColor(kf.Time, to);
                    }
                }
            }
        }

        /// <summary>Cien pod przypietym naglowkiem (button_collapser_shadow, ciemny gradient) - na pergaminie slabszy.</summary>
        private static void PtListShadow(Scr624Ctx c, Widget holder)
        {
            for (int i = 0; i < holder.ChildCount; i++)
            {
                var w = holder.GetChild(i);
                if (w == null || w.Id == "List" || Scr624Ctx.IsOurs(w)) continue;
                for (int k = 0; k < w.ChildCount; k++)
                {
                    var s = w.GetChild(k);
                    if (EndsWith(SprName(c, s), "button_collapser_shadow")) c.Put(s, F624.Alpha, 0.35f);
                }
            }
        }

        /// <summary>Recenzja 624-party: co przeglad, tanio - wiersz bez naszego pedzla tla (gra podmienila wiersz przy tej samej liczbie dzieci, np.
        /// ulepszenie calego oddzialu: usuniety + dodany w jednej klatce) albo z tlem nie do swojej pozycji (sortowanie przestawia dzieci bez zmiany
        /// liczby - RowWatcher tego nie widzi) - styl wiersza od nowa. Bez alokacji.</summary>
        private static void PtRowsCheck(Scr624Ctx c, Widget list, int ri)
        {
            var fill = c.A.Get("sheet_fill");
            bool crop = c.A.Crop("sheet_fill4k") != null;   // 299r1b: wiersze na pergaminie 4K (osobny sprite na wiersz)
            var light = c.A.Get("row_light");
            var alt = c.A.Get("row_alt");
            if (!crop && fill == null && (light == null || alt == null)) return;   // brak grafiki - wiersze jak w grze (inaczej styl co przeglad bez skutku)
            int n = list.ChildCount;
            for (int i = 0; i < n; i++)
            {
                var row = list.GetChild(i);
                if (row == null || Scr624Ctx.IsOurs(row)) continue;
                var main = Kid(row, "Main") as BrushWidget;
                if (main == null) continue;
                var b = main.ReadOnlyBrush;
                var l = b != null ? b.GetLayer("Default") : null;
                if (l != null && c.Ours(b) && (crop || fill != null
                        ? ReferenceEquals(l.Sprite, PtRowFill(c, list, main, i, false)) && l.Color == ((i & 1) == 0 ? Color.White : PtRowAlt)
                        : ReferenceEquals(l.Sprite, (i & 1) == 0 ? light : alt))) continue;
                try { PtStyleRow(c, row, i); }
                catch (Exception e) { c.Stumble("wiersz " + PtRowKeys[ri], e); return; }
            }
        }

        /// <summary>299r1b: tlo wiersza - pergamin 4K 1:1 (wycinek o rozmiarze wiersza, kolejne wiersze listy jeden pod drugim, lista lewa/prawa
        /// z innego miejsca), bez rozciagania kafla 512 px; brak pliku 4K - kafel sheet_fill jak dotad. fit=false - tylko odczyt sprite'a (przeglad).</summary>
        private static Sprite PtRowFill(Scr624Ctx c, Widget list, Widget main, int index, bool fit)
        {
            float gw = 0f, gh = 0f, ux = 0f;
            if (fit && main != null)
            {
                var ctx = main.Context;
                float sc = ctx != null && ctx.Scale > 0.01f ? ctx.Scale : 0f;
                if (sc > 0f)
                {
                    gw = Geom624.SizeX(main) / sc; gh = Geom624.SizeY(main) / sc;
                    if (gw < 8f || gh < 8f) gw = gh = 0f;
                    else if (list != null) ux = Geom624.PosX(list) / sc;
                }
            }
            int id = list != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(list) : 0;
            Sprite s = c.A.RowFill("sheet_fill4k", id, index, gw, gh, ux);
            return s ?? c.A.Get("sheet_fill");
        }

        /// <summary>Wiersz (PartyTroopTuple/PartyTroopTupleLeft): tlo Id Main jako klon w widzecie (wszystkie stany), napisy atramentem, strzalka transferu
        /// atramentem, ramka paska zdrowia atramentem (wypelnienie gry - PartyHealthFillBarWidget trzyma warstwe pedzla gry), w rozwinieciu XP/konformizm
        /// w ochrze i czaszka egzekucji w czerwieni. Bez alokacji (InkPass ma wlasna liste).</summary>
        /// Recenzja r3 pkt 3 - SWIADOMY WYJATEK od makiety (wiersz 54 j.): wiersz zostaje 66 j. gry. Wysokosc Main bierze sie z pedzla
        /// Party.TroopTupple.Right, a stany VisualDefinition rozwiniecia (Extension: ukryte MarginTop 5 / 58 j., rozwiniete MarginTop 58) i liczba 61 j.
        /// sa do niej dopasowane - przy 54 j. zwiniete rozwiniecie wystaje 9 j. pod wierszem (ciemny pasek), a rozwiniete nachodzi na nastepny wiersz.
        private static void PtStyleRow(Scr624Ctx c, Widget row, int index)
        {
            if (c.A == null || !c.Skin) return;
            var main = Kid(row, "Main") as BrushWidget;
            if (main != null)
            {
                var b = c.Own(main);
                if (b != null)
                {
                    // 624z: tlo wiersza NIEPRZEZROCZYSTE (pergamin karty sheet_fill, co drugi przyciemniony). Pod Main lezy zwiniete rozwiniecie wiersza
                    // (Extension: 58 j., MarginTop 5, ciemny tuple_extension z liczba 42 pt, ikonami ulepszen i dymkiem rozmowy) - w grze zaslania je
                    // nieprzezroczysty button_right; polprzezroczyste row_light/row_alt (alfa 89/15) pokazywaly je jako ciemne paski pod nazwami.
                    // Najechany/wcisniety/wybrany - nasze washe NAD tlem (osobne warstwy); w stylu Pressed gra chowa Default - tu zostaje widoczny.
                    var fill = PtRowFill(c, row.ParentWidget, main, index, true);
                    var sel = c.A.Get("row_sel");
                    if (fill != null)
                    {
                        Scr624Ctx.LayerSprite(b, "Default", fill, true);
                        if ((index & 1) == 1) Scr624Ctx.LayerColor(b, "Default", PtRowAlt);
                        foreach (var st in b.Styles)
                        {
                            var sl = st != null ? st.GetLayer("Default") : null;
                            if (sl == null) continue;
                            if (sl.IsHidden) sl.IsHidden = false;
                            if (sl.AlphaFactor != 1f) sl.AlphaFactor = 1f;
                        }
                    }
                    else Scr624Ctx.LayerSprite(b, "Default", c.A.Get((index & 1) == 0 ? "row_light" : "row_alt"), true);
                    Scr624Ctx.LayerSprite(b, "HoverLayer", c.A.Get("row_hover"), true);
                    Scr624Ctx.LayerSprite(b, "PressedLayer", sel, true);
                    Scr624Ctx.LayerSprite(b, "SelectedLayer", sel, true);
                    Scr624Ctx.ZeroOffsets(b);
                }
                c.InkPass(main, _ptExceptRow);   // nazwa, liczba, liczby ulepszen/werbunku (procent zdrowia na zielonym pasku zostaje jasny)
                for (int i = 0; i < main.ChildCount; i++)
                {
                    var ch = main.GetChild(i);
                    if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                    var tw = ch as TextWidget;
                    if (tw != null)
                    {
                        var tb = c.Own(tw);
                        if (tb != null) Scr624Ctx.Ink(tb, Ink624.Text, tw.HorizontalAlignment == HorizontalAlignment.Left ? 22 : 24);   // nazwa 22, liczba 24
                        continue;
                    }
                    bool b3 = PtB(c);
                    if (ch is ButtonWidget)
                    {
                        if (ch.Id == "LockButton") { if (b3) PtLock(c, ch as BrushWidget); continue; }
                        if (b3) PtArrow(c, ch as BrushWidget, "party/arrow");   // 299r3 (R2-54): strzalka kuta z mosiadzu zamiast czarnego trojkata
                        else PtTint(c, ch as BrushWidget, Ink624.Text);   // strzalka transferu jednego oddzialu
                        continue;
                    }
                    if (b3)
                    {
                        var tbw = ch as BrushWidget;
                        if (tbw != null && Scr624Ctx.BaseName(c.GameBrush(tbw)) == "Party.TroopBack") { PtThumb(c, tbw); continue; }
                        if (PtHealth(c, ch)) continue;
                    }
                    for (int k = 0; k < ch.ChildCount; k++)
                    {
                        var g = ch.GetChild(k);
                        if (g != null && EndsWith(SprName(c, g), "health_bar_frame")) c.PutCol(g, Ink624.Text);
                    }
                }
            }
            // rozwiniecie (Extension) zostaje ciemne; tylko paski i egzekucja
            var ext = Kid(row, "Extension");
            if (ext == null) return;
            PtCollect(ext);
            for (int i = 0; i < _ptWalk.Count; i++)
            {
                var w = _ptWalk[i];
                switch (w.Id)
                {
                    case "TroopXPBarWidget":
                    case "PrisonerConformityBarWidget":
                        c.PutCol(w, PtBarBack);
                        var fill = Kid(w, "FillWidget");
                        if (fill != null) c.PutCol(fill, Ink624.Ochre);
                        break;
                    case "ExecutePrisonerButton":
                        for (int k = 0; k < w.ChildCount; k++)
                        {
                            var g = w.GetChild(k);
                            if (g != null && !(g is BrushWidget) && EndsWith(SprName(c, g), "kill_feed_skull")) c.PutCol(g, PtExecute);
                        }
                        break;
                }
            }
            _ptWalk.Clear();
        }

        /// <summary>Srodek: imie/poziom/zold (CharacterInfo, ListPanel - kartusz jako rodzenstwo z ta sama pozycja i animacja TopMenu), etykiety zmian
        /// na papierze (tip_paper zamiast #00000066).</summary>
        private static void PtCenter(Scr624Ctx c, Widget scr)
        {
            var info = Kid(scr, "CharacterInfo");
            if (info != null)
            {
                // 624z: kartusz 16 j. poza ListPanel (bylo 10 - poziom "29" wchodzil na dolna krawedz owalu); napisy bez czarnej poswiaty gry
                // 299r2 (recenzja pkt 1): tabliczka 56 j. tylko pod imieniem (blok imie + poziom ma ok. 85 j. - tabliczka na calym bloku byla
                // rozciagnieta o ok. 80%); wiersz poziomu/szczebla zostaje w jasnym pismie gry na ciemnym tle (bez atramentu)
                string cart = CartArt624(c);
                TextWidget nameT = null;
                for (int i = 0; i < info.ChildCount && nameT == null; i++) { var ch = info.GetChild(i) as TextWidget; if (ch != null && !Scr624Ctx.IsOurs(ch)) nameT = ch; }
                float dy = 0f;
                if (cart == "band_title" && nameT != null && Geom624.Ok && Geom624.SizeY(info) >= 1f && Geom624.SizeY(nameT) >= 1f)
                    dy = (float)Math.Round((Geom624.PosY(nameT) + Geom624.SizeY(nameT) / 2f - Geom624.PosY(info) - Geom624.SizeY(info) / 2f) * c.K);
                PlateFix624(c, c.InsertBgSibling(info, "party_char_cart", cart, 16f), cart, dy);
                if (cart == "band_title" && nameT != null) c.InkPass(info, w => !ReferenceEquals(w, info) && !ReferenceEquals(w, nameT) && ReferenceEquals(w.ParentWidget, info));
                else c.InkPass(info);
                NoHaloOurs624(c, info);
            }
            var list = PtLabelList(scr);
            if (list == null) return;
            var paper = c.A.Get("tip_paper");
            for (int i = 0; i < PtLabelIds.Length; i++)
            {
                var w = Kid(list, PtLabelIds[i]);
                if (w == null || paper == null) continue;
                c.PutSpr(w, paper);
                c.PutCol(w, Color.White);
                c.InkPass(w);
            }
        }

        /// <summary>ListPanel etykiet zmian (bezposrednie dziecko korzenia z MoraleLabelContainer) - popupy ROT maja te same Id glebiej.</summary>
        private static Widget PtLabelList(Widget scr)
        {
            for (int i = 0; i < scr.ChildCount; i++)
            {
                var w = scr.GetChild(i) as ListPanel;
                if (w != null && Kid(w, "MoraleLabelContainer") != null) return w;
            }
            return null;
        }

        private static Widget PtPopupFrame(Widget popup)
        {
            for (int i = 0; i < popup.ChildCount; i++)
            {
                var bw = popup.GetChild(i) as BrushWidget;
                if (bw != null && Scr624Ctx.BaseName(bw.ReadOnlyBrush) == "Party.UpgradePopup.Frame") return bw;
            }
            return null;
        }

        /// <summary>Korzen Standard.PopupCloseButton (Widget z ButtonWidget o pedzlu Standard.PopupCloseButton) - bezposrednie dziecko popupu.</summary>
        private static Widget PtPopupDone(Widget popup)
        {
            for (int i = 0; i < popup.ChildCount; i++)
            {
                var w = popup.GetChild(i);
                if (w == null || w is BrushWidget || w.ChildCount == 0) continue;
                var bw = w.GetChild(0) as ButtonWidget;
                if (bw != null && Scr624Ctx.BaseName(bw.ReadOnlyBrush) == "Standard.PopupCloseButton") return w;
            }
            return null;
        }

        /// <summary>Popup Upgrade/Recruit (prefab ROT): ramka Party.UpgradePopup.Frame ukryta z pergaminem pod spodem, napisy ramki atramentem;
        /// ciemne wnetrze (Dent), plakieta tytulu i przyciski zostaja jak w grze.</summary>
        private static void PtPopup(Scr624Ctx c, Widget popup, int i)
        {
            var frame = PtPopupFrame(popup) as BrushWidget;
            if (frame == null) { c.Miss("ramka popupu " + PtPopupIds[i] + " (Party.UpgradePopup.Frame)"); return; }
            var b = c.Own(frame);
            if (b != null) Scr624Ctx.HideLayers(b);
            if (PtB(c)) { PtPopupB(c, popup, frame, i); return; }
            // 624z: Done popupu (Standard.PopupCloseButton) jest w drzewie PRZED ramka - ramka rysuje sie nad nim. Gdy gorna czesc Done wchodzi
            // pod ramke, nasz pergamin konczy sie nad Done (inaczej zaslania polowe przycisku); polozenie Done i ramki - bez zmian (uklad: baza)
            c.InsertBg(frame, i == 0 ? "party_pop_up" : "party_pop_rec", "sheet", 0f, 0f, 0f, PtPopupInset(c, popup, frame));
            c.InkPass(frame, _ptExceptPopup);
            NoHaloOurs624(c, frame);
            PtPopupInside(c, frame, i);
            // recenzja 624-party: etykiety zmian werbunku sa dziecmi RecruitAllButton (wylaczonego z InkPass), ale leza obok niego (MarginLeft 275) na pergaminie
            var all = Kid(frame, "RecruitAllButton");
            if (all != null)
                for (int k = 0; k < all.ChildCount; k++)
                {
                    var lp = all.GetChild(k) as ListPanel;
                    if (lp != null) c.InkPass(lp);
                }
        }

        /// <summary>624z: o ile nasz pergamin popupu konczy sie nad dolem ramki - gorna czesc Done popupu (przed ramka w drzewie) lezaca pod ramka
        /// zostaje widoczna. 0 - Done pod ramka, popup zamkniety albo bez ukladu. Najwyzej 70 j. (Dent ma MarginBottom 80).</summary>
        private static float PtPopupInset(Scr624Ctx c, Widget popup, Widget frame)
        {
            if (!Geom624.Ok || c.Ctx == null || popup == null || !popup.IsVisible) return 0f;
            var done = PtPopupDone(popup);
            if (done == null || !done.IsVisible) return 0f;
            float k = c.Ctx.CustomInverseScale > 0f ? c.Ctx.CustomInverseScale : 1f;
            float fh = Geom624.SizeY(frame), dh = Geom624.SizeY(done);
            if (fh < 1f || dh < 1f) return 0f;
            float over = (Geom624.PosY(frame) + fh - Geom624.PosY(done)) * k;
            if (over <= 0f) return 0f;
            return Math.Min(70f, (float)Math.Ceiling(over) + 4f);
        }

        /// <summary>624z: wnetrze popupu Upgrade/Recruit - Dent (czarny 47% + brudna rozmyta ramka dent_leftlist) jako jednolite ciemne okienko atramentu
        /// bez ramki (wiersze ulepszen i ich jasne napisy gry zostaja na ciemnym), plakieta tytulu (tabbar_popup) jako wstega band_title z tytulem
        /// atramentem - jak tytul ekranu. Uklad bez zmian.</summary>
        private static void PtPopupInside(Scr624Ctx c, Widget frame, int i)
        {
            for (int k = 0; k < frame.ChildCount; k++)
            {
                var w = frame.GetChild(k);
                if (w == null || Scr624Ctx.IsOurs(w)) continue;
                var bw = w as BrushWidget;
                if (bw != null)
                {
                    if (Scr624Ctx.BaseName(c.GameBrush(bw)) != "Party.UpgradePopup.Dent") continue;
                    var b = c.Own(bw);
                    if (b == null) continue;
                    Scr624Ctx.HideLayers(b, "Frame");
                    Scr624Ctx.LayerColor(b, "Default", PtDent);
                    continue;
                }
                if (!EndsWith(SprName(c, w), "tabbar_popup")) continue;
                c.PutSpr(w, null);
                float h = w.SuggestedHeight > 0f ? w.SuggestedHeight : 165f;
                // napis tytulu: srodek plakiety - 23 j. (ok. 60 j. od gory przy 165 j.) - wstega 62 j. od 28 j.
                c.InsertBg(w, i == 0 ? "party_pop_up_title" : "party_pop_rec_title", "band_title", 110f, 28f, 110f, Math.Max(0f, h - 28f - 62f));
                for (int t = 0; t < w.ChildCount; t++)
                {
                    var tw = w.GetChild(t) as BrushWidget;
                    if (tw == null || Scr624Ctx.IsOurs(tw) || !(tw is TextWidget || tw is RichTextWidget)) continue;
                    if (PtB(c))
                    {
                        // 299r5 (R4-44): tytul jako NASZ napis kapitalikami B na wstedze - RichTextWidget gry (pedzel ROT
                        // Recruitment.Popup.Title.Text.ROT) zostawal w pismie 'Game of Thrones' z ozdobnym OO mimo zmiany kroju klonu
                        string title = TextOf(tw);
                        if (string.IsNullOrEmpty(title) || title.IndexOf('<') >= 0) { c.PutVis(tw, true); continue; }
                        var our = c.BText(w, (i == 0 ? "party_pop_up_tt" : "party_pop_rec_tt"), c.GameBrush(tw), 30, Ink624.Text, 0f, 62f,
                                          HorizontalAlignment.Center, VerticalAlignment.Top, 120f, 28f, 120f, 0f, TextHorizontalAlignment.Center, false, true);
                        if (our == null) { c.PutVis(tw, true); continue; }
                        Scr624Ctx.BSetText(our, title.ToUpperInvariant());
                        c.PutVis(tw, false);
                        continue;
                    }
                    var tb = c.Own(tw);
                    if (tb != null) { Scr624Ctx.Ink(tb, Ink624.Text); NoHalo624(tb); }
                }
            }
        }

        /// <summary>624z: bez czarnego obrysu, poswiaty, rozmycia i cienia pisma we wszystkich stylach WLASNEGO klonu - pedzle gry/ROT (Party.Text.Name:
        /// obrys 0,4 i poswiata; Kingdom.NameTitle.Text: obrys 0,5) robia z atramentu na pergaminie rozmazana plame.</summary>
        internal static void NoHalo624(Brush b)
        {
            if (b == null) return;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                if (st.TextOutlineAmount != 0f) st.TextOutlineAmount = 0f;
                if (st.TextGlowRadius != 0f) st.TextGlowRadius = 0f;
                if (st.TextBlur != 0f) st.TextBlur = 0f;
                if (st.TextShadowOffset != 0f) st.TextShadowOffset = 0f;
            }
        }

        private static readonly List<Widget> _nhWalk = new List<Widget>();

        /// <summary>624z: NoHalo624 na napisach pod root, ktore maja juz NASZ klon (po InkPass) - napisy w kolorach gry nietkniete. Najwyzej 2000 widzetow.</summary>
        internal static void NoHaloOurs624(Scr624Ctx c, Widget root)
        {
            if (root == null) return;
            _nhWalk.Clear();
            _nhWalk.Add(root);
            for (int i = 0; i < _nhWalk.Count && _nhWalk.Count < 2000; i++)
            {
                var w = _nhWalk[i];
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _nhWalk.Add(ch); }
                if (!(w is TextWidget) && !(w is RichTextWidget)) continue;
                var b = ((BrushWidget)w).ReadOnlyBrush;
                if (b != null && c.Ours(b)) NoHalo624(b);
            }
            _nhWalk.Clear();
        }

        private static bool PtExceptPanel(Widget w) { return w.Id == "DropdownClipWidget"; }

        private static bool PtExceptRow(Widget w) { return w.Id == "HealthText" || w.Id == "Extension"; }

        private static bool PtExceptPopup(Widget w)
        {
            if (w is ButtonWidget) return true;
            var bw = w as BrushWidget;
            if (bw != null) return Scr624Ctx.BaseName(bw.ReadOnlyBrush) == "Party.UpgradePopup.Dent";
            var s = w.Sprite;
            return s != null && s.Name != null && s.Name.IndexOf("tabbar_popup", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // ------------------------------------------------------------ 299r3: styl B wedlug makieta-ekwipunek (krytyka R2-54, R2-56, R2-57)
        // Grafika: Ekrany624/6_leather_iron/party (tools/stylB/ekrany_party.py). Brak grafiki party/ albo inny styl - wszystko jak w 299r2.

        private const float PtTitleTop = 24f;    // gora tabliczki tytulu w plakiecie (plakieta stoi na PositionYOffset -6): 18 j. od gory ekranu (299r5 R4-42)
        private const float PtEdge = 20f;        // arkusz (rama 14 j.) 20 j. od krawedzi ekranu - kute naroza i nity w ekranie (299r5 R4-42: r4 16 - 12 px na zdjeciu)
        private const float PtGrow = 16f;        // panel szerszy o tyle - wiersze 627 j. i suwak mieszcza sie w ramie
        private const float PtFrameIn = 16f;     // wiersze od zewnetrznego brzegu panelu (rama 14 j. + 2)
        private const float PtSbIn = 15f;        // suwak od brzegu panelu
        private const float PtPopPad = 18f;      // Done popupu: dol 18 j. nad dolem ramy (pas wewnatrz ramy)
        private const float PtTopDrop = 58f;     // 299r4 (R3-43): gora paneli bocznych nizej (gra: 25 j. od gory ekranu)
        private static readonly Color PtBrassTint = Color.ConvertStringToColor("#D9B464FF");
        private static readonly Color PtHpBack = Color.ConvertStringToColor("#2A1A10FF");
        private static readonly Color PtWax = Color.ConvertStringToColor("#8A2A1EFF");
        private static readonly Color PtScrollBed = Color.ConvertStringToColor("#2A1A10CC");
        private static readonly Action<Scr624Ctx, Widget, int> _ptPopRow = PtPopRow;
        private static System.Reflection.PropertyInfo _ptWounded;
        private static bool _ptWoundedTried;
        private static readonly List<BrushWidget> _ptHpFills = new List<BrushWidget>();   // wypelnienia paskow zdrowia (pilnowane co klatke)

        /// <summary>Styl B z grafika party/ (299r3).</summary>
        private static bool PtB(Scr624Ctx c) { return c != null && c.A != null && c.A.Style == StylB299.Style && c.A.Get("party/hdr") != null; }

        /// <summary>R2-54: arkusz 16 j. od krawedzi ekranu (zewnetrzny brzeg), panel szerszy o PtGrow, wiersze i suwak wewnatrz ramy.</summary>
        private static void PtInset(Scr624Ctx c, Widget panel, int side)
        {
            if (side == 0) c.Put(panel, F624.ML, Math.Max(c.Orig(panel, F624.ML), PtEdge));
            else c.Put(panel, F624.MR, Math.Max(c.Orig(panel, F624.MR), PtEdge));
            c.Put(panel, F624.SW, c.Orig(panel, F624.SW) + PtGrow);
            // 299r4 (R3-43, regresja): gora panelu (kartusz nazwy, sklad, Custom) nizej o PtTopDrop - r3: nazwa i sklad na y 0-60 (ucieta gora)
            c.Put(panel, F624.MT, c.Orig(panel, F624.MT) + PtTopDrop);
            for (int i = 0; i < panel.ChildCount; i++)
            {
                var ch = panel.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (ch is ScrollablePanel)
                {
                    if (ch.HorizontalAlignment == HorizontalAlignment.Right) c.Put(ch, F624.MR, Math.Max(c.Orig(ch, F624.MR), PtFrameIn));
                    else c.Put(ch, F624.ML, Math.Max(c.Orig(ch, F624.ML), PtFrameIn));
                }
                else if (ch.Id != null && ch.Id.EndsWith("Scrollbar", StringComparison.Ordinal))
                {
                    if (ch.HorizontalAlignment == HorizontalAlignment.Left) c.Put(ch, F624.ML, Math.Max(c.Orig(ch, F624.ML), PtSbIn));
                    else c.Put(ch, F624.MR, Math.Max(c.Orig(ch, F624.MR), PtSbIn));
                }
            }
        }

        /// <summary>R2-54: na skorze naglowka - napisy jasne (plate*), wskaznik zwiniecia i "przenies wszystko" w mosiadzu (bez czarnych trojkatow).</summary>
        private static void PtHeaderToggle(Scr624Ctx c, Widget t)
        {
            for (int i = 0; i < t.ChildCount; i++)
            {
                var ch = t.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (ch is ButtonWidget) { PtArrow(c, ch as BrushWidget, "party/arrow2"); continue; }
                if (ch.Id != "Description") continue;
                for (int k = 0; k < ch.ChildCount; k++)
                {
                    var d = ch.GetChild(k) as BrushWidget;
                    if (d == null) continue;
                    if (d.Id == "CollapseIndicator") { PtTint(c, d, PtBrassTint); continue; }
                    if (!(d is TextWidget) && !(d is RichTextWidget)) continue;
                    var b = c.Own(d);
                    if (b != null) { PtPlateToggle(b); NoHalo624(b); PtCapsFont(b); }
                    PtUpper(c, d);   // 299r4 (R3-44): kapitaliki B - wersaliki w pismie Galahad (bez ozdobnego O pisma ROT)
                }
            }
        }

        /// <summary>Party.Text.Toggle na skorze: jasne pismo plate, najechany jasniejszy, limit przekroczony - jasna rubryka (miganie plate &lt;-&gt; rubryka).</summary>
        private static void PtPlateToggle(Brush b)
        {
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                Color want;
                switch (st.Name)
                {
                    case "Hovered": want = Ink624.PlateHover; break;
                    case "OverLimit": want = Ink624.PlateRubric; break;
                    case "Disabled": want = Ink624.PlateFaded; break;
                    default: want = Ink624.Plate; break;
                }
                if (st.FontColor != want) st.FontColor = want;
            }
            foreach (var an in b.GetAnimations())
            {
                var sa = an != null ? an.StyleAnimation : null;
                if (sa == null) continue;
                foreach (var p in sa.Collections)
                {
                    if (p == null || p.PropertyType != BrushAnimationProperty.BrushAnimationPropertyType.FontColor) continue;
                    foreach (var kf in p.KeyFrames)
                    {
                        var col = kf.GetValueAsColor();
                        var to = Ink624.Lum(col) > 0.6f ? Ink624.Plate : Ink624.PlateRubric;
                        if (col != to) kf.InitializeAsColor(kf.Time, to);
                    }
                }
            }
        }

        /// <summary>Strzalka kuta (party/arrow, party/arrow2 - grot w lewo; HorizontalFlip warstwy gry zostaje, kierunek jak w grze).</summary>
        internal static void PtArrow(Scr624Ctx c, BrushWidget bw, string art)
        {
            if (bw == null) return;
            var s = c.A.Get(art);
            if (s == null) { c.Miss("obrazek '" + art + "'"); return; }
            var b = c.Own(bw);
            if (b == null) return;
            Scr624Ctx.LayerSprite(b, "Default", s, true);
            foreach (var st in b.Styles)
            {
                var l = st != null ? st.GetLayer("Default") : null;
                if (l == null) continue;
                if (l.ColorFactor > 1.2f) l.ColorFactor = 1.2f;   // najechany: jasniejszy mosiadz bez przepalenia
                if (l.SaturationFactor != 0f) l.SaturationFactor = 0f;
            }
        }

        /// <summary>Klodka wiersza (Inventory.Lock): wolny - przygaszony mosiezny pierscien, zablokowany - mosiezna klodka (bez czarnych kropek).</summary>
        internal static void PtLock(Scr624Ctx c, BrushWidget bw)
        {
            if (bw == null) return;
            Sprite off = c.A.Get("party/lock_off"), on = c.A.Get("party/lock_on"), none = c.A.Get("party/blank");
            if (off == null || on == null) return;
            var b = c.Own(bw);
            if (b == null) return;
            // 299r4 (R3-44): wolna klodka bez szarego kolka - pusta; pierscien dopiero po najechaniu, zablokowana - mosiezna klodka
            Scr624Ctx.StyleStates(b, "Default", none ?? off, off, off, on, none ?? off);
            // 299r4 recenzja 8: zablokowana pod mysza dalej klodka (stan Selected wygrywa z Hovered/Pressed; zapis - wylaczenie przywraca)
            if (bw is ButtonWidget) c.PutMember(bw, "DominantSelectedState", true);
        }

        /// <summary>Miniatura w ramce (Party.TroopBack: HintBG z alfa 0,2) - ciemna skora w mosieznej obwodce, pelna alfa.</summary>
        private static void PtThumb(Scr624Ctx c, BrushWidget bw)
        {
            var s = c.A.Get("party/thumb");
            var b = s != null ? c.Own(bw) : null;
            if (b == null) return;
            // 299r4 (R3-44): ramka zelazo + mosiadz NAD portretem (obrazek gry zakrywal ramke tla) - ostatnie dziecko, 9 wycinkow
            string key;
            if (!_ptThumbKeys.TryGetValue(bw, out key)) { key = "pt_rim" + (++_ptRimSeq); _ptThumbKeys[bw] = key; }
            c.InsertBg(bw, key, c.A.Get("party/thumb_rim_b") != null ? "party/thumb_rim_b" : "party/thumb_rim", 0f, 0f, 0f, 0f, 1f, bw.ChildCount);   // recenzja r5 pkt 6
            Scr624Ctx.LayerSprite(b, "Default", s, true);
            var l0 = b.GetLayer("Default");
            if (l0 != null) { if (l0.AlphaFactor != 1f) l0.AlphaFactor = 1f; if (l0.ColorFactor != 1f) l0.ColorFactor = 1f; }
            foreach (var st in b.Styles)
            {
                var l = st != null ? st.GetLayer("Default") : null;
                if (l == null) continue;
                if (l.AlphaFactor != 1f) l.AlphaFactor = 1f;
                float cf = st.Name == "Hovered" ? 1.15f : 1f;
                if (l.ColorFactor != cf) l.ColorFactor = cf;
            }
        }

        /// <summary>R2-54: pasek zdrowia bohatera - wypelnienie ochra (ranny: wosk) w ramie zelaza zamiast zieleni gry. true - to byl pasek.</summary>
        private static bool PtHealth(Scr624Ctx c, Widget w)
        {
            Widget fill = null, frame = null;
            for (int k = 0; k < w.ChildCount; k++)
            {
                var g = w.GetChild(k);
                if (g == null || Scr624Ctx.IsOurs(g)) continue;
                if (Scr624Ctx.IsType(g.GetType(), "PartyHealthFillBarWidget")) fill = g;
                else if (EndsWith(SprName(c, g), "health_bar_frame")) frame = g;
            }
            if (fill == null) return false;
            c.PutCol(w, PtHpBack);
            var hf = c.A.Get("party/hp_frame");
            if (frame != null && hf != null) { c.PutSpr(frame, hf); c.PutCol(frame, Color.White); }
            var fbw = fill as BrushWidget;
            var fb = c.Own(fbw);
            if (fb != null)
            {
                Scr624Ctx.LayerColor(fb, "DefaultFill", PtHpWant(fill));
                if (!_ptHpFills.Contains(fbw) && _ptHpFills.Count < 64) _ptHpFills.Add(fbw);
            }
            return true;
        }

        /// <summary>Kolor wypelnienia: ranny - wosk, inaczej ochra.</summary>
        private static Color PtHpWant(Widget fill)
        {
            if (!_ptWoundedTried) { _ptWoundedTried = true; _ptWounded = fill.GetType().GetProperty("IsWounded"); }
            bool wounded = false;
            try { wounded = _ptWounded != null && _ptWounded.PropertyType == typeof(bool) && (bool)_ptWounded.GetValue(fill, null); } catch { }
            return wounded ? PtWax : Ink624.Ochre;
        }

        /// <summary>Recenzja r3 pkt 1: PartyHealthFillBarWidget.HealthUpdated (gra) sam ustawia kolor warstwy DefaultFill (zielen / zolc / czerwien)
        /// przy kazdej zmianie Health/IsWounded - na warstwie pedzla, ktory zapamietal przy pierwszym wywolaniu (moze byc nasz klon). Co klatke:
        /// kolor warstwy wedlug stanu z powrotem (kilka paskow, tanie porownanie; martwe widzety wypadaja z listy).</summary>
        private static void PtHealthTick(Scr624Ctx c)
        {
            for (int i = _ptHpFills.Count - 1; i >= 0; i--)
            {
                var w = _ptHpFills[i];
                if (w == null || w.ParentWidget == null) { _ptHpFills.RemoveAt(i); continue; }
                if (!c.SkinApplied) continue;
                var b = w.Brush;
                var l = b != null ? b.GetLayer("DefaultFill") : null;
                if (l == null) continue;
                var want = PtHpWant(w);
                if (l.Color != want) { var own = c.Own(w); if (own != null) Scr624Ctx.LayerColor(own, "DefaultFill", want); }
            }
        }

        /// <summary>R2-56: pusty panel (lup, okup, wymiana, zaloga - obie listy bez wierszy): znak wodny herbu i napis 'Brak' pod naglowkami.
        /// 299r4 (R3-44): panel z wierszami, ale z pusta sekcja (np. Prisoners 0/27) - pod jej naglowkiem '- Brak -' (wiersz 40 j. w holderze sekcji;
        /// holder ma CoverChildren, wiec sekcja dostaje wysokosc napisu - stala, nie StretchToParent). Sekcja zwinieta - bez napisu.</summary>
        private static void PtEmpty(Scr624Ctx c, Widget scr)
        {
            for (int side = 0; side < 2; side++)
            {
                var panel = Kid(scr, PtPanelIds[side]);
                if (panel == null) continue;
                var clip = Kid(Kid(panel, PtScrollIds[side]), "MyClipRect");
                int rows = 0;
                for (int k = 0; k < 2; k++)
                {
                    var holder = Kid(Kid(clip, PtInnerIds[side]), PtListIds[side][k]);
                    var list = Kid(holder, "List");
                    _ptSecList[side * 2 + k] = list;
                    if (list == null) continue;
                    rows += PtRowCount(list);
                }
                for (int k = 0; k < 2; k++)
                {
                    var holder = Kid(Kid(clip, PtInnerIds[side]), PtListIds[side][k]);
                    var list = Kid(holder, "List");
                    string sk = PtRowKeys[side * 2 + k] + "_wm";
                    bool show = holder != null && list != null && rows > 0 && list.IsVisible && holder.IsVisible && PtRowCount(list) == 0;
                    if (!show) { PtHideOurs(c, sk); PtHideOurs(c, sk + "_t"); continue; }
                    if (holder is ListPanel) continue;
                    var wl = c.InsertBg(holder, sk, "party/wm_line", 0f, 10f, 0f, 0f, 1f, holder.ChildCount);
                    if (wl == null) continue;
                    if (wl.WidthSizePolicy != SizePolicy.Fixed) wl.WidthSizePolicy = SizePolicy.Fixed;
                    if (wl.HeightSizePolicy != SizePolicy.Fixed) wl.HeightSizePolicy = SizePolicy.Fixed;
                    if (wl.SuggestedWidth != 260f) wl.SuggestedWidth = 260f;   // recenzja r5 pkt 8: przerwa 132 j. pod dluzsze tlumaczenia
                    if (wl.SuggestedHeight != 40f) wl.SuggestedHeight = 40f;
                    if (wl.HorizontalAlignment != HorizontalAlignment.Center) wl.HorizontalAlignment = HorizontalAlignment.Center;
                    if (wl.VerticalAlignment != VerticalAlignment.Top) wl.VerticalAlignment = VerticalAlignment.Top;
                    if (!wl.IsVisible) wl.IsVisible = true;
                    // 299r5 (R4-43): napis z lokalizacji gry miedzy kreskami (r4: polskie 'Brak' wpisane w obrazek, inna kursywa niz pod herbem)
                    PtEmptyText(c, holder, sk + "_t", InvTextBrush(c, panel), PtEmptyWord(), 200f, 40f, VerticalAlignment.Top, 10f);
                }
                string key = side == 0 ? "party_wm_l" : "party_wm_r";
                if (clip == null || rows > 0) { PtHideOurs(c, key); PtHideOurs(c, key + "_t"); continue; }
                var wm = c.InsertBg(panel, key, "party/wm_brak", 0f, 0f, 0f, 0f, 1f, 1);
                if (wm == null) continue;
                if (wm.WidthSizePolicy != SizePolicy.Fixed) wm.WidthSizePolicy = SizePolicy.Fixed;
                if (wm.HeightSizePolicy != SizePolicy.Fixed) wm.HeightSizePolicy = SizePolicy.Fixed;
                if (wm.SuggestedWidth != 260f) wm.SuggestedWidth = 260f;
                if (wm.SuggestedHeight != PtCrestH) wm.SuggestedHeight = PtCrestH;   // 299r5: herb bez napisu (520x292 px)
                if (wm.HorizontalAlignment != HorizontalAlignment.Center) wm.HorizontalAlignment = HorizontalAlignment.Center;
                if (wm.VerticalAlignment != VerticalAlignment.Top) wm.VerticalAlignment = VerticalAlignment.Top;
                // recenzja r3 pkt 7: pod naglowkami Troops/Prisoners z pomiaru (dol wewnetrznej listy - przy pustych listach same naglowki) + 24 j.;
                // bez pomiaru 330 (110 + 2 x ok. 70 j.)
                float mt = 330f;
                var inner = Kid(clip, PtInnerIds[side]);
                if (Geom624.Ok && inner != null && Geom624.SizeY(inner) >= 1f && Geom624.SizeY(panel) >= 1f)
                {
                    float m = (Geom624.PosY(inner) + Geom624.SizeY(inner) - Geom624.PosY(panel)) * c.K + 24f;
                    if (m > 60f && m < 760f) mt = (float)Math.Round(m);
                }
                if (Math.Abs(wm.MarginTop - mt) > 0.5f) wm.MarginTop = mt;
                if (!wm.IsVisible) wm.IsVisible = true;
                // 299r5 (R4-43): napis pod herbem z lokalizacji gry, ten sam kroj co w pustej sekcji
                PtEmptyText(c, panel, key + "_t", InvTextBrush(c, panel), PtEmptyWord(), 260f, 28f, VerticalAlignment.Top, mt + PtCrestH + 10f);
            }
        }

        private const float PtCrestH = 146f;   // znak wodny herbu 260 j. szeroki (obrazek 520x292 px)

        private static int PtRowCount(Widget list)
        {
            int n = 0;
            if (list == null) return 0;
            for (int i = 0; i < list.ChildCount; i++) { var r = list.GetChild(i); if (r != null && !Scr624Ctx.IsOurs(r) && r.IsVisible) n++; }
            return n;
        }

        /// <summary>R2-57: pas Cancel/Reset/Done ekranu ukryty, gdy popup Upgrade/Recruit otwarty (gra zsuwa go o 100 j., nad paskiem bylby widoczny).</summary>
        private static void PtCloseUnderPopup(Scr624Ctx c)
        {
            bool open = false;
            for (int i = 0; i < 2; i++) if (_ptPopup[i] != null && _ptPopup[i].IsVisible) open = true;
            var close = FindCloseButtons(c, c.Root);
            if (close == null) return;
            // przycisk Done popupu tez jest DialogButtons? FindCloseButtons szuka pierwszego wszerz - pas ekranu jest plycej niz popup
            if (_ptPopup[0] != null && IsUnder(close, _ptPopup[0]) || _ptPopup[1] != null && IsUnder(close, _ptPopup[1])) return;
            c.PutVis(close, !open);
        }

        private static bool IsUnder(Widget w, Widget root)
        {
            for (int i = 0; i < 64 && w != null; i++, w = w.ParentWidget) if (ReferenceEquals(w, root)) return true;
            return false;
        }

        /// <summary>R2-57 uklad popupu: rama nad pasek (min. linia + 16), Done w pasie wewnatrz ramy (dol 18 j. nad dolem ramy), etykiety zmian nad Done,
        /// wnetrze (Dent) konczy sie nad etykietami.</summary>
        private static void PtPopupRoomB(Scr624Ctx c, Widget scr)
        {
            for (int i = 0; i < 2; i++)
            {
                var p = _ptPopup[i];
                if (p == null || !p.IsVisible) continue;
                var frame = PtPopupFrame(p);
                var done = PtPopupDone(p);
                if (frame == null) continue;
                // recenzja r3 pkt 5: MarginBottom liczy sie od dolu ekranu tylko, gdy rodzic konczy sie na dole (inaczej - nastepny przeglad)
                if (!c.ParentAtBottom(frame)) continue;
                if (done != null && !c.ParentAtBottom(done)) done = null;
                float fmb = c.Orig(frame, F624.MB);
                if (c.Line > 0f) fmb = Math.Max(fmb, c.Line + 16f);
                // 299r4 (R3-48): rama do wierszy (min. 3) - nadmiar wysokosci okna listy po polowie z gory i z dolu (Done jedzie z dolem ramy)
                float ex = PtPopShrink(c, frame, i);
                c.Put(frame, F624.MT, c.Orig(frame, F624.MT) + (float)Math.Floor(ex * 0.5f));
                fmb += (float)Math.Ceiling(ex * 0.5f);
                c.Put(frame, F624.MB, fmb);
                c.WatchClear(PtPopupFrameNames[i], frame);
                float dh = 64f;
                if (done != null)
                {
                    float m = Geom624.Ok ? Geom624.SizeY(done) * c.K : 0f;
                    if (m >= 30f && m <= 110f) dh = m;
                    c.Put(done, F624.MB, fmb + PtPopPad + c.Orig(done, F624.PY));   // dol Done od dolu ekranu = MB - PY
                    c.WatchClear(PtPopupDoneNames[i], done);
                }
                float lab = PtPopPad + dh + 6f;
                // 299r5 (R4-44): bez etykiet zmian (morale/zloto/konie puste - gra chowa kontenery) okno listy konczy sie 12 j. nad Done (r4: 40 j. pustki)
                bool labs = false;
                for (int k = 0; k < frame.ChildCount && !labs; k++)
                {
                    var lp = frame.GetChild(k) as ListPanel;
                    if (lp == null || Kid(lp, "MoraleLabelContainer") == null || !lp.IsVisible) continue;
                    // recenzja r5 pkt 7: przed pierwszym ukladem (rozmiar 0) - jak z etykietami (naglowek nie wejdzie na etykiety); zmiane po
                    // ukladzie lapie przeglad 2. klatki popupu (TickParty624)
                    bool laid = Geom624.Ok && Geom624.SizeY(lp) >= 1f;
                    for (int q = 0; q < lp.ChildCount && !labs; q++) { var lc = lp.GetChild(q); labs = lc != null && lc.IsVisible && (!laid || Geom624.SizeY(lc) >= 1f); }
                }
                for (int k = 0; k < frame.ChildCount; k++)
                {
                    var ch = frame.GetChild(k);
                    if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                    if (ch is ListPanel && Kid(ch, "MoraleLabelContainer") != null) c.Put(ch, F624.MB, Math.Max(c.Orig(ch, F624.MB), lab));
                    var bw = ch as BrushWidget;
                    if (bw != null && Scr624Ctx.BaseName(c.GameBrush(bw)) == "Party.UpgradePopup.Dent") c.Put(bw, F624.MB, Math.Max(c.Orig(bw, F624.MB), labs ? lab + 36f : lab + 6f));
                }
            }
        }

        /// <summary>R2-57 wyglad popupu: arkusz B pod rama, ale PRZED Done w drzewie (Done w pasie ramy widoczny nad arkuszem); wnetrze bez ciemnego
        /// okienka (pergamin arkusza), naglowek kolumn na skorze z listwa, wiersze pergaminu 64 j. z miniaturami w ramce, suwak B.</summary>
        private static void PtPopupB(Scr624Ctx c, Widget popup, Widget frame, int i)
        {
            string key = i == 0 ? "party_pop_up" : "party_pop_rec";
            c.RemoveBg(key);   // tlo 299r2 w ramie (zaslanialoby Done w pasie ramy)
            var done = PtPopupDone(popup);
            int idx = popup.GetChildIndex(done ?? frame);
            var bg = c.InsertBg(popup, key + "_b", "sheet", 0f, frame.MarginTop, 0f, frame.MarginBottom, 1f, idx);
            if (bg != null)
            {
                if (bg.WidthSizePolicy != SizePolicy.Fixed) bg.WidthSizePolicy = SizePolicy.Fixed;
                float fw = frame.SuggestedWidth > 1f ? frame.SuggestedWidth : 930f;
                if (bg.SuggestedWidth != fw) bg.SuggestedWidth = fw;
                if (bg.HorizontalAlignment != frame.HorizontalAlignment) bg.HorizontalAlignment = frame.HorizontalAlignment;
                if (bg.VerticalAlignment != frame.VerticalAlignment) bg.VerticalAlignment = frame.VerticalAlignment;
                int bi = popup.GetChildIndex(bg), di = done != null ? popup.GetChildIndex(done) : -1;
                if (di >= 0 && bi > di) bg.SetSiblingIndex(di);   // nasz widzet: zawsze pod Done
            }
            c.InkPass(frame, _ptExceptPopup);
            NoHaloOurs624(c, frame);
            PtPopupInside(c, frame, i);   // tabliczka tytulu jak dotad
            var hdr = c.A.Get("party/hdr");
            for (int k = 0; k < frame.ChildCount; k++)
            {
                var dent = frame.GetChild(k) as BrushWidget;
                if (dent == null || Scr624Ctx.BaseName(c.GameBrush(dent)) != "Party.UpgradePopup.Dent") continue;
                var db = c.Own(dent);
                if (db != null) Scr624Ctx.HideLayers(db);   // bez ciemnego okienka - pergamin arkusza
                _ptWalk.Clear();
                _ptWalk.Add(dent);
                for (int w = 0; w < _ptWalk.Count && _ptWalk.Count < 600; w++)
                {
                    var x = _ptWalk[w];
                    if (x.Id == "UpgradeTroops" || x.Id == "RecruitTroops") continue;   // wiersze - RowWatcher
                    for (int q = 0; q < x.ChildCount; q++) { var ch = x.GetChild(q); if (ch != null && !Scr624Ctx.IsOurs(ch)) _ptWalk.Add(ch); }
                }
                for (int w = 0; w < _ptWalk.Count; w++)
                {
                    var x = _ptWalk[w];
                    if (x.Id == "UpgradeTroops") c.Rows("party_pop_rows_up" + i, x, _ptPopRow);
                    else if (x.Id == "RecruitTroops") c.Rows("party_pop_rows_rec" + i, x, _ptPopRow);
                    else if (x.Id == "Scrollbar" && x is BrushWidget) PtScrollPart(c, (BrushWidget)x, "party/sb_track", PtScrollBed);   // 299r4 (R3-48): suwak B
                    else if (x.Id == "ScrollbarHandle" && x is BrushWidget) PtScrollPart(c, (BrushWidget)x, "party/sb_handle", Ink624.Gold);
                    else if (x.Id == "ScrollbarBlocker") c.PutVis(x, false);
                    else if (!(x is BrushWidget) && (EndsWith(SprName(c, x), "scroller_stop_top") || EndsWith(SprName(c, x), "scroller_stop_bottom")))
                        c.PutVis(x, false);   // 299r5 (R4-44): stopery suwaka gry - r4 'dwa czarne kwadraty' przy krotkiej liscie
                    else if (x is TextWidget && Scr624Ctx.BaseName(c.GameBrush((BrushWidget)x)) == "Party.UpgradePopup.Dent.Text")
                    {
                        // 299r5 (R4-44): naglowki kolumn kapitalikami B 14 j. jasne na skorze (gra: bezszeryfowe)
                        var hb = c.Own((BrushWidget)x);
                        if (hb != null) { Scr624Ctx.Ink(hb, PtColHead, 14); NoHalo624(hb); PtCapsFont(hb); }
                        PtUpper(c, (BrushWidget)x);
                    }
                    else if (hdr != null && !(x is BrushWidget) && EndsWith(SprName(c, x), "Clan\\header")) { c.PutSpr(x, hdr); c.PutCol(x, Color.White); }
                }
                _ptWalk.Clear();
            }
            var all = Kid(frame, "RecruitAllButton");
            if (all != null)
                for (int k = 0; k < all.ChildCount; k++)
                {
                    var lp = all.GetChild(k) as ListPanel;
                    if (lp != null) c.InkPass(lp);
                }
            // 299r4 (R3-48): Done popupu = przycisk glowny B (mosiezna tabliczka z ciemnym grawerem), nie ciemna skora
            var dbw = done != null && done.ChildCount > 0 ? done.GetChild(0) as ButtonWidget : null;
            if (dbw != null) PtMainPlate(c, dbw);
            PtPopupClose(c, popup, frame);
        }

        private static readonly Color PtColHead = Color.ConvertStringToColor("#EAD6A2FF");
        private const float PtCloseInX = 48f, PtCloseInY = 24f;   // X: 12 j. pod rama (12 j.), na lewo od kutego naroza (35 j.)

        /// <summary>299r5 (R4-44): X popupu (Popup.CloseButton: gora ekranu + 55, MarginLeft 880 - r4 160 j. nad zmniejszona rama) w prawym gornym
        /// rogu ramy, 12 j. pod jej zelazem, obok kutego naroza. Rama: wysrodkowana, gora = jej MarginTop (popup na caly ekran).</summary>
        private static void PtPopupClose(Scr624Ctx c, Widget popup, Widget frame)
        {
            ButtonWidget x = null;
            for (int i = 0; i < popup.ChildCount && x == null; i++)
            {
                var bw = popup.GetChild(i) as ButtonWidget;
                if (bw != null && Scr624Ctx.BaseName(bw.ReadOnlyBrush) == "Popup.CloseButton") x = bw;
            }
            if (x == null || frame.HorizontalAlignment != HorizontalAlignment.Center || x.HorizontalAlignment != HorizontalAlignment.Center) return;
            float fw = frame.SuggestedWidth > 1f ? frame.SuggestedWidth : 930f;
            float bwid = x.SuggestedWidth > 1f ? x.SuggestedWidth : 44f;
            c.Put(x, F624.ML, (float)Math.Round(fw - 2f * PtCloseInX - bwid));
            c.Put(x, F624.MR, 0f);
            c.Put(x, F624.MT, 0f);
            c.Put(x, F624.PY, (float)Math.Round(frame.MarginTop + PtCloseInY));
        }

        /// <summary>Wiersz popupu (PartyTroopManagementItemButtonWidget): pergamin (co drugi ciemniejszy), najechany/wybrany jak wiersze druzyny,
        /// wysokosc 64 j., miniatura w ramce, napisy atramentem (przyciski ulepszen z portretami bez zmian).</summary>
        private static void PtPopRow(Scr624Ctx c, Widget row, int index)
        {
            if (!PtB(c)) return;
            var rb = row as BrushWidget;
            var b = rb != null ? c.Own(rb) : null;
            Sprite n = c.A.Get((index & 1) == 0 ? "row_light" : "row_alt"), h = c.A.Get("row_hover"), s = c.A.Get("row_sel");
            if (b != null && n != null) { Scr624Ctx.StyleStates(b, "Default", n, h, h, s, n); Scr624Ctx.ZeroOffsets(b); }
            var ch = Kid(row, "Character");
            if (ch != null)
            {
                c.Put(ch, F624.SH, 64f);
                var cont = Kid(ch, "Contents");
                for (int k = 0; cont != null && k < cont.ChildCount; k++)
                {
                    var av = cont.GetChild(k) as BrushWidget;
                    if (av == null || Scr624Ctx.BaseName(c.GameBrush(av)) != "Party.TroopBack") continue;
                    PtThumb(c, av);
                    c.Put(av, F624.SH, 58f);
                    c.Put(av, F624.SW, 116f);
                }
            }
            c.InkPass(row, w => !ReferenceEquals(w, row) && w is ButtonWidget);
            NoHaloOurs624(c, row);
        }

        // ------------------------------------------------------------ 299r4: wspolne (druzyna, ekwipunek, popup) - krytyka R3-44, R3-45, R3-48

        private static readonly List<Widget> _ptChips = new List<Widget>();
        private static readonly Dictionary<Widget, string> _ptThumbKeys = new Dictionary<Widget, string>();
        private static int _ptRimSeq;
        private static readonly Widget[] _ptSecList = new Widget[4];
        private static readonly int[] _ptSecState = { -1, -1, -1, -1 };
        private static readonly float[] _ptPopExtra = new float[2];
        private static readonly int[] _ptPopSeen = new int[2];
        private static readonly float[] _ptPopBase = new float[2];   // wysokosc okna listy gry (j.) bez naszego zmniejszenia; 0 - nie zmierzona
        private static readonly Dictionary<Widget, string[]> _ptTxt = new Dictionary<Widget, string[]>();

        /// <summary>R3-44: okno listy druzyny = pelna liczba wierszy (reszta pod lista) i przewijanie pelnymi wierszami.</summary>
        private static void PtFullRows(Scr624Ctx c, Widget panel, int side)
        {
            var sp = Kid(panel, PtScrollIds[side]);
            var clip = Kid(sp, "MyClipRect");
            var inner = Kid(clip, PtInnerIds[side]);
            if (sp == null || inner == null) return;
            float pitch = 0f;
            for (int k = 0; k < 2 && pitch <= 0f; k++) pitch = PtPitchU(c, Kid(Kid(inner, PtListIds[side][k]), "List"));
            float baseMB = c.Orig(sp, F624.MB);
            float extra = PtFullRowsExtra(c, sp, baseMB, pitch);
            c.Put(sp, F624.MB, baseMB + extra);
            var sb = Kid(panel, side == 0 ? "OtherPartyScrollbar" : "MainPartyScrollbar");
            if (sb != null) c.Put(sb, F624.MB, c.Orig(sb, F624.MB) + extra);
            PtSnapWatch(sp as ScrollablePanel, inner, 1, Kid(clip, PtToggleIds[side][0]));   // recenzja r5 pkt 3: wiersz pod przypietym naglowkiem
        }

        /// <summary>Odstep kolejnych wierszy listy (j.) - najmniejszy z pierwszych 6 (wiersz rozwiniety jest wyzszy); 0 - bez pomiaru.</summary>
        internal static float PtPitchU(Scr624Ctx c, Widget list)
        {
            if (list == null || !Geom624.Ok) return 0f;
            float best = 0f, prev = float.NaN;
            int seen = 0;
            for (int i = 0; i < list.ChildCount && seen < 6; i++)
            {
                var r = list.GetChild(i);
                if (r == null || Scr624Ctx.IsOurs(r) || !r.IsVisible || r.IsHidden || Geom624.SizeY(r) < 1f) continue;
                float y = Geom624.PosY(r);
                float h = Geom624.SizeY(r) * c.K;
                if (seen == 0) best = h;
                if (!float.IsNaN(prev)) { float d = (y - prev) * c.K; if (d >= 20f && d < best) best = d; }
                prev = y;
                seen++;
            }
            return best >= 30f && best <= 140f ? best : 0f;
        }

        /// <summary>Dodatek do MarginBottom okna listy: wysokosc okna (bez naszego dodatku) modulo odstep wierszy. Bez pomiaru - dodatek jak dotad.</summary>
        internal static float PtFullRowsExtra(Scr624Ctx c, Widget sp, float baseMB, float pitch)
        {
            float cur = Math.Max(0f, sp.MarginBottom - baseMB);
            if (pitch <= 0f || !Geom624.Ok || Geom624.SizeY(sp) < 1f) return cur;
            float h0 = Geom624.SizeY(sp) * c.K + cur;
            if (h0 < pitch * 2f) return 0f;
            float ex = h0 % pitch;
            if (ex > pitch - 1.5f) ex = 0f;
            return (float)Math.Round(ex * 2f) / 2f;
        }

        private sealed class SnapRec { public ScrollablePanel Sp; public Widget Inner, Pin; public int Kind; public float Last = -1f; public int Still; }
        private static readonly List<SnapRec> _snap = new List<SnapRec>();
        private static readonly List<float> _snapTops = new List<float>();

        /// <summary>Okno listy do przewijania pelnymi wierszami (najwyzej 8; martwe wypadaja). kind 0 - wiersze to dzieci Inner, 1 - druzyna
        /// (dzieci Inner: naglowki i holdery sekcji; wiersze w holderze, w dziecku List).</summary>
        /// pin - naglowek sekcji przypinany przez gre u gory okna (druzyna): wiersz dosuwany POD niego, nie pod gorna krawedz okna.
        internal static void PtSnapWatch(ScrollablePanel sp, Widget inner, int kind, Widget pin = null)
        {
            if (sp == null || inner == null) return;
            for (int i = _snap.Count - 1; i >= 0; i--)
            {
                var r = _snap[i];
                if (r.Sp == null || r.Sp.ParentWidget == null) { _snap.RemoveAt(i); continue; }
                if (ReferenceEquals(r.Sp, sp)) { r.Inner = inner; r.Kind = kind; r.Pin = pin; return; }
            }
            if (_snap.Count < 8) _snap.Add(new SnapRec { Sp = sp, Inner = inner, Kind = kind, Pin = pin });
        }

        /// <summary>Co klatke: przewijanie stoi 8 klatek, a gorna krawedz okna nie lezy na granicy wiersza (albo naglowka sekcji) - dosuniecie do
        /// najblizszej (wartosc suwaka = przesuniecie wnetrza w px - ScrollablePanel gry). Raz na postoj; poczatek i koniec listy bez zmian.</summary>
        internal static void PtSnapTick()
        {
            for (int i = _snap.Count - 1; i >= 0; i--)
            {
                var r = _snap[i];
                if (r.Sp == null || r.Sp.ParentWidget == null || r.Inner == null) { _snap.RemoveAt(i); continue; }
                var sb = r.Sp.VerticalScrollbar;
                if (sb == null || !r.Sp.IsVisible) continue;
                float v = sb.ValueFloat;
                // 299r4 recenzja 6: gracz trzyma galke (albo lozysko) - bez dosuwania pod mysza; po puszczeniu liczy postoj od nowa
                if (sb.IsPressed || (sb.Handle != null && sb.Handle.IsPressed)) { r.Last = v; r.Still = 0; continue; }
                if (Math.Abs(v - r.Last) > 0.01f) { r.Last = v; r.Still = 0; continue; }
                if (++r.Still != 8) continue;
                if (v <= 0.5f || v >= sb.MaxValue - 0.5f || sb.MaxValue <= 1f || !Geom624.Ok) continue;
                _snapTops.Clear();
                float y0 = Geom624.PosY(r.Inner);
                // recenzja r5 pkt 3: naglowek sekcji przypiety u gory okna zaslania gorny wiersz - wiersz dosuwany pod naglowek (wartosc - wysokosc
                // naglowka); naglowki sekcji (dzieci Inner) jak dotad - same staja u gory
                float pinH = r.Pin != null && r.Pin.IsVisible ? Geom624.SizeY(r.Pin) : 0f;
                for (int k = 0; k < r.Inner.ChildCount && _snapTops.Count < 400; k++)
                {
                    var w = r.Inner.GetChild(k);
                    if (w == null || !w.IsVisible || Scr624Ctx.IsOurs(w) || Geom624.SizeY(w) < 1f) continue;
                    _snapTops.Add(Geom624.PosY(w) - y0);
                    if (r.Kind != 1) continue;
                    var list = w.FindChild("List", false);
                    if (list == null || !list.IsVisible) continue;
                    for (int q = 0; q < list.ChildCount && _snapTops.Count < 400; q++)
                    {
                        var row = list.GetChild(q);
                        if (row != null && row.IsVisible && Geom624.SizeY(row) >= 1f) _snapTops.Add(Geom624.PosY(row) - y0 - pinH);
                    }
                }
                float best = v, bd = float.MaxValue;
                for (int k = 0; k < _snapTops.Count; k++) { float d = Math.Abs(_snapTops[k] - v); if (d < bd) { bd = d; best = _snapTops[k]; } }
                _snapTops.Clear();
                if (bd < 0.75f || bd > 200f) continue;
                best = Math.Max(sb.MinValue, Math.Min(sb.MaxValue, best));
                sb.ValueFloat = best;
                r.Last = best;
            }
        }

        /// <summary>Napis wersalikami (pelny tekst gry w zapisie - wylaczenie wygladu przywraca; gra zmienila tekst - nowy pelny). Napisy z tagami bez zmian.</summary>
        private static void PtUpper(Scr624Ctx c, BrushWidget w)
        {
            if (w == null) return;
            var tw = w as TextWidget;
            var rw = w as RichTextWidget;
            string cur = tw != null ? tw.Text : rw != null ? rw.Text : null;
            if (cur == null) return;
            string[] rec;
            bool had = _ptTxt.TryGetValue(w, out rec);
            string full = had && cur == rec[1] ? rec[0] : cur;
            if (full.Length == 0 || full.IndexOf('<') >= 0) return;
            string up = full.ToUpperInvariant();
            if (up == full && !had) return;
            if (!had) { rec = new string[2]; _ptTxt[w] = rec; }
            rec[0] = full; rec[1] = up;
            // 299r4 recenzja 1: tekst wyswietlany bez OnPropertyChanged - wiazanie "@Text" nie odsyla wersalikow do modelu gry
            if (cur != up) RawText(w, up);
        }

        /// <summary>Co klatke (kilka napisow): gra odswiezyla etykiete (np. Troops przy przenoszeniu) - wersaliki od razu, bez migniecia malych liter.</summary>
        private static void PtUpperTick(Scr624Ctx c)
        {
            if (_ptTxt.Count == 0 || _ptTxt.Count > 32) return;
            _ptUpTmp.Clear();
            foreach (var kv in _ptTxt) if (TextOf(kv.Key) != kv.Value[1]) _ptUpTmp.Add(kv.Key);
            for (int i = 0; i < _ptUpTmp.Count; i++) { var bw = _ptUpTmp[i] as BrushWidget; if (bw != null && bw.ParentWidget != null) PtUpper(c, bw); }
            _ptUpTmp.Clear();
        }

        private static readonly List<Widget> _ptUpTmp = new List<Widget>();

        /// <summary>Wylaczenie wygladu przy zywej warstwie: tekst gry z powrotem (tez bez OnPropertyChanged - model gry ma pelny tekst).</summary>
        internal static void RawTextRestore<TW>(Scr624Ctx c, Dictionary<TW, string[]> recs) where TW : Widget
        {
            if (c != null && c.Layer != null && c.LayerLive())
                foreach (var kv in recs)
                {
                    try { if (kv.Key != null && TextOf(kv.Key) == kv.Value[1] && kv.Value[0] != kv.Value[1]) RawText(kv.Key, kv.Value[0]); } catch { }
                }
            recs.Clear();
        }

        internal static string TextOf(Widget w)
        {
            var tw = w as TextWidget;
            if (tw != null) return tw.Text;
            var rw = w as RichTextWidget;
            return rw != null ? rw.Text : null;
        }

        /// <summary>299r4 recenzja 1: napis wyswietlany przez pole _text/_richText (Value) + SetMeasureAndLayoutDirty - BEZ OnPropertyChanged("Text"),
        /// wiec Gauntlet nie odsyla skroconej/wersalikowej nazwy do modelu gry (wyszukiwanie, sortowanie, dymek przedmiotu na pelnej nazwie).
        /// Gra ustawia nowy tekst - zwykla sciezka (setter widzi inna wartosc). Brak pol (inna wersja gry) - nic (napis gry zostaje).</summary>
        internal static bool RawText(Widget w, string s)
        {
            if (w == null || s == null) return false;
            if (!_rawInit)
            {
                _rawInit = true;
                const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                try
                {
                    _fTxt = typeof(TextWidget).GetField("_text", F);
                    _pTxtVal = _fTxt != null ? _fTxt.FieldType.GetProperty("Value", F) : null;
                    _fRich = typeof(RichTextWidget).GetField("_richText", F);
                    _pRichVal = _fRich != null ? _fRich.FieldType.GetProperty("Value", F) : null;
                    _mDirty = typeof(Widget).GetMethod("SetMeasureAndLayoutDirty", F, null, Type.EmptyTypes, null);
                }
                catch { }
            }
            try
            {
                object box = null;
                System.Reflection.PropertyInfo val = null;
                if (w is TextWidget) { box = _fTxt != null ? _fTxt.GetValue(w) : null; val = _pTxtVal; }
                else if (w is RichTextWidget) { box = _fRich != null ? _fRich.GetValue(w) : null; val = _pRichVal; }
                if (box == null || val == null || !val.CanWrite) return false;
                if (Equals(val.GetValue(box, null), s)) return true;
                val.SetValue(box, s, null);
                if (_mDirty != null) _mDirty.Invoke(w, null);
                return true;
            }
            catch { return false; }
        }

        private static bool _rawInit;
        private static System.Reflection.FieldInfo _fTxt, _fRich;
        private static System.Reflection.PropertyInfo _pTxtVal, _pRichVal;
        private static System.Reflection.MethodInfo _mDirty;

        /// <summary>Kapitaliki B: pismo Galahad we wszystkich stylach wlasnego klonu (pismo ROT "Game of Thrones" ma ozdobne O).</summary>
        private static void PtCapsFont(Brush b)
        {
            var f = ChBSerifFont() ?? PortFont();   // 299r5: kroj kapitalikow B (jak postac i ekwipunek), bez niego Galahad
            if (b == null || f == null) return;
            foreach (var st in b.Styles) if (st != null && !ReferenceEquals(st.Font, f)) st.Font = f;
        }

        /// <summary>R3-48: okno listy popupu do wierszy (min. 3): o ile j. zmniejszyc rame (lista dluga - 0). Recenzja 5: wysokosc gry mierzona RAZ,
        /// po 2. klatce widocznego popupu, przy niezmniejszonej ramie (bez sprzezenia z pomiarem poprzedniej klatki - brak podwojnego zmniejszenia).</summary>
        private static float PtPopShrink(Scr624Ctx c, Widget frame, int i)
        {
            var clip = c.FindById(frame, i == 0 ? "UpgradeClipRect" : "RecruitClipRect");
            var list = clip != null ? c.FindById(clip, i == 0 ? "UpgradeTroops" : "RecruitTroops") : null;
            if (clip == null || list == null || !Geom624.Ok) return _ptPopExtra[i];
            if (_ptPopBase[i] <= 0f)
            {
                if (_ptPopSeen[i] < 2 || _ptPopExtra[i] != 0f || Geom624.SizeY(clip) < 1f) return _ptPopExtra[i];
                _ptPopBase[i] = Geom624.SizeY(clip) * c.K;
            }
            int rows = PtRowCount(list);
            float pitch = PtPitchU(c, list);
            if (pitch <= 0f) pitch = 64f;
            float view0 = _ptPopBase[i];
            float need = Math.Max(3, rows) * pitch + 6f;
            float ex = (float)Math.Floor(Math.Max(0f, view0 - need));
            _ptPopExtra[i] = ex;
            return ex;
        }

        /// <summary>Czesc suwaka popupu: obrazek B (lozysko/galka) we wszystkich stanach; brak obrazka - kolor jak w r3.</summary>
        private static void PtScrollPart(Scr624Ctx c, BrushWidget w, string art, Color fallback)
        {
            var b = c.Own(w);
            if (b == null) return;
            var s = c.A.Get(art);
            if (s == null) { Scr624Ctx.LayerColor(b, "Default", fallback); return; }
            Scr624Ctx.LayerSprite(b, "Default", s, true);
            InvPlain(b);
            Scr624Ctx.ZeroOffsets(b);
        }

        /// <summary>Przycisk glowny B (btn_b_main_*): warstwa Default wedlug stanu, inne warstwy ukryte, napis ciemnym grawerem. Tylko wlasny klon.</summary>
        internal static void PtMainPlate(Scr624Ctx c, ButtonWidget bw)
        {
            Sprite n = c.A.Get("btn_b_main_normal");
            if (bw == null || n == null) return;
            Sprite h = c.A.Get("btn_b_main_hover") ?? n, p = c.A.Get("btn_b_main_pressed") ?? n, dis = c.A.Get("btn_parch_disabled") ?? n;
            var b = c.Own(bw);
            if (b == null) return;
            foreach (var l in b.Layers) if (l != null && l.Name != "Default" && !l.IsHidden) l.IsHidden = true;
            foreach (var st in b.Styles) { if (st == null) continue; foreach (var l in st.GetLayers()) if (l != null && l.Name != "Default" && !l.IsHidden) l.IsHidden = true; }
            Scr624Ctx.StyleStates(b, "Default", n, h, p, h, dis);
            InvPlain(b);
            Scr624Ctx.ZeroOffsets(b);
            for (int k = 0; k < bw.ChildCount; k++)
            {
                var tw = bw.GetChild(k) as BrushWidget;
                if (tw == null || !(tw is TextWidget || tw is RichTextWidget)) continue;
                var tb = c.Own(tw);
                if (tb != null) { Scr624Ctx.Ink(tb, Ink624.Text); NoHalo624(tb); }
            }
        }

        // ------------------------------------------------------------ 299r5: wspolne (druzyna, ekwipunek) - krytyka R4-42, R4-43

        /// <summary>R4-42: oba panele boczne koncza sie na tej samej wysokosci, >= 24 j. nad gora pasa akcji (r4: druzyna lewy y 975, prawy 1005 -
        /// baza podnosi tylko panel nachodzacy w poziomie na pas; ekwipunek oba 12 j. nad pasem). Po ApplyRoomBase; tylko panele siegajace dolu.</summary>
        internal static void PtLevelPanels(Scr624Ctx c, Widget a, Widget b)
        {
            if (c == null || c.Line <= 0f || !Geom624.Ok) return;
            float mb = 0f;
            KitGeo g;
            if (KitOwns(c) && KitBarGeom(c, out g)) mb = (float)Math.Ceiling(g.H - (g.Top - KitPanelGap));
            else
            {
                // recenzja r5 pkt 3: pas gry (Cancel/Done bez pasa komponentu, np. inny styl paska) - z pomiaru przyciskow zamkniecia,
                // po animacji wejscia (PositionYOffset 0); tylko pas w dolnych 40% ekranu
                var close = FindCloseButtons(c, c.Root);
                float H = c.ScreenHU;
                if (close != null && close.IsVisible && Math.Abs(close.PositionYOffset) < 0.5f && Geom624.SizeY(close) >= 1f && H > 500f)
                {
                    float top = Geom624.PosY(close) * c.K;
                    if (top > H * 0.6f && top < H) mb = (float)Math.Ceiling(H - (top - KitPanelGap));
                }
            }
            bool okA = a != null && c.ParentAtBottom(a), okB = b != null && c.ParentAtBottom(b);
            if (okA) mb = Math.Max(mb, a.MarginBottom);
            if (okB) mb = Math.Max(mb, b.MarginBottom);
            if (mb <= 0f) return;
            if (okA) c.Put(a, F624.MB, Math.Max(c.Orig(a, F624.MB), mb));
            if (okB) c.Put(b, F624.MB, Math.Max(c.Orig(b, F624.MB), mb));
        }

        private sealed class PtFadeRec { public Widget W, Parent, Pinned, Pinned2; public ScrollablePanel Sp; public bool Top; }
        private static readonly List<PtFadeRec> _ptFades = new List<PtFadeRec>();
        private const float PtFadeH = 24f;

        /// <summary>R4-42: zanik 24 j. (pergamin wierszy, party/fade) na dole okna listy - nad przypietym u dolu naglowkiem sekcji (pinned), gdy lezy
        /// na dole okna. Widoczny tylko, gdy pod oknem sa jeszcze wiersze (suwak nie na koncu). Polozenie i widocznosc co klatke (PtFadeTick).</summary>
        /// recenzja r5 pkt 3: top - zanik u GORY okna (party/fade_top, alfa 1 -> 0 w dol) pod naglowkiem przypietym u gory (pinned albo pinned2),
        /// widoczny, gdy nad oknem sa wiersze (suwak nie na poczatku).
        internal static void PtFade(Scr624Ctx c, Widget parent, ScrollablePanel sp, string key, Widget pinned, bool top = false, Widget pinned2 = null)
        {
            string art = top ? "party/fade_top" : "party/fade";
            if (c == null || parent == null || sp == null || parent is ListPanel || c.A == null || c.A.Get(art) == null) return;
            var f = c.InsertBg(parent, key, art, 0f, 0f, 0f, 0f, 1f, parent.ChildCount);
            if (f == null) return;
            if (f.WidthSizePolicy != SizePolicy.Fixed) f.WidthSizePolicy = SizePolicy.Fixed;
            if (f.HeightSizePolicy != SizePolicy.Fixed) f.HeightSizePolicy = SizePolicy.Fixed;
            if (f.SuggestedHeight != PtFadeH) f.SuggestedHeight = PtFadeH;
            if (f.HorizontalAlignment != HorizontalAlignment.Left) f.HorizontalAlignment = HorizontalAlignment.Left;
            if (f.VerticalAlignment != VerticalAlignment.Top) f.VerticalAlignment = VerticalAlignment.Top;
            if (parent.GetChildIndex(f) < parent.ChildCount - 1) f.SetSiblingIndex(parent.ChildCount - 1);   // nad lista i suwakiem
            for (int i = _ptFades.Count - 1; i >= 0; i--)
            {
                var r = _ptFades[i];
                if (r.W == null || r.W.ParentWidget == null) { _ptFades.RemoveAt(i); continue; }
                if (ReferenceEquals(r.W, f)) { r.Parent = parent; r.Sp = sp; r.Pinned = pinned; r.Pinned2 = pinned2; r.Top = top; PtFadePlace(c, r); return; }
            }
            if (_ptFades.Count >= 8) return;
            var nr = new PtFadeRec { W = f, Parent = parent, Sp = sp, Pinned = pinned, Pinned2 = pinned2, Top = top };
            _ptFades.Add(nr);
            PtFadePlace(c, nr);
        }

        /// <summary>Co klatke (najwyzej 8 zanikow - gora i dol obu list): polozenie z ukladu okna listy, widocznosc z suwaka.</summary>
        internal static void PtFadeTick(Scr624Ctx c)
        {
            for (int i = _ptFades.Count - 1; i >= 0; i--)
            {
                var r = _ptFades[i];
                if (r.W == null || r.W.ParentWidget == null || r.Sp == null || r.Sp.ParentWidget == null) { _ptFades.RemoveAt(i); continue; }
                PtFadePlace(c, r);
            }
        }

        private static void PtFadePlace(Scr624Ctx c, PtFadeRec r)
        {
            var sb = r.Sp.VerticalScrollbar;
            bool more = c.SkinApplied && r.Sp.IsVisible && sb != null && sb.MaxValue > 1f
                        && (r.Top ? sb.ValueFloat > sb.MinValue + 1f : sb.ValueFloat < sb.MaxValue - 1f);
            if (more && Geom624.Ok && Geom624.SizeY(r.Sp) >= PtFadeH && Geom624.SizeY(r.Parent) >= 1f)
            {
                float k = c.K;
                float py = Geom624.PosY(r.Parent);
                float x = (Geom624.PosX(r.Sp) - Geom624.PosX(r.Parent)) * k, w = Geom624.SizeX(r.Sp) * k;
                float bottom = (Geom624.PosY(r.Sp) + Geom624.SizeY(r.Sp) - py) * k;
                float mt;
                if (r.Top)
                {
                    float top = (Geom624.PosY(r.Sp) - py) * k;
                    for (int q = 0; q < 2; q++)
                    {
                        var p = q == 0 ? r.Pinned : r.Pinned2;
                        if (p == null || !p.IsVisible || Geom624.SizeY(p) < 1f) continue;
                        float pt = (Geom624.PosY(p) - py) * k;
                        if (Math.Abs(pt - top) < 4f) { top = pt + Geom624.SizeY(p) * k; break; }   // naglowek przypiety u gory okna - zanik pod nim
                    }
                    mt = (float)Math.Round(top);
                }
                else
                {
                    var p = r.Pinned;
                    if (p != null && p.IsVisible && Geom624.SizeY(p) >= 1f)
                    {
                        float pt = (Geom624.PosY(p) - py) * k, pb = pt + Geom624.SizeY(p) * k;
                        if (Math.Abs(pb - bottom) < 4f) bottom = pt;   // naglowek przypiety u dolu okna - zanik nad nim
                    }
                    mt = (float)Math.Round(bottom - PtFadeH);
                }
                float ml = (float)Math.Round(x), sw = (float)Math.Round(w);
                if (Math.Abs(r.W.MarginTop - mt) > 0.5f) r.W.MarginTop = mt;
                if (Math.Abs(r.W.MarginLeft - ml) > 0.5f) r.W.MarginLeft = ml;
                if (Math.Abs(r.W.SuggestedWidth - sw) > 0.5f) r.W.SuggestedWidth = sw;
            }
            else more = false;
            if (r.W.IsVisible != more) r.W.IsVisible = more;
        }

        /// <summary>R4-43: jeden styl pustej listy - napis z lokalizacji gry ("Empty", str_empty; Discard - tekst moda) krojem B, atramentem znaku
        /// wodnego #6b5535, kursywa nie - kapitaliki 18 j. (ten sam pod herbem panelu i miedzy kreskami pustej sekcji).</summary>
        internal static TextWidget PtEmptyText(Scr624Ctx c, Widget parent, string key, Brush src, string text, float w, float h,
                                               VerticalAlignment va, float mt)
        {
            if (parent == null || src == null || parent is ListPanel || string.IsNullOrEmpty(text)) return null;
            var t = c.BText(parent, key, src, 18, PtEmptyInk, w, h, HorizontalAlignment.Center, va, 0f, mt, 0f, 0f, TextHorizontalAlignment.Center, false, true);
            if (t == null) return null;
            Scr624Ctx.BSetText(t, text.ToUpperInvariant());
            if (!t.IsVisible) t.IsVisible = true;
            return t;
        }

        internal static void PtHideOurs(Scr624Ctx c, string key) { var o = c.OurBg(key); if (o != null && o.IsVisible) o.IsVisible = false; }

        private static readonly Color PtEmptyInk = Color.ConvertStringToColor("#6B5535FF");

        internal static string PtEmptyWord()
        {
            try { var t = TaleWorlds.Core.GameTexts.FindText("str_empty"); string s = t != null ? t.ToString() : null; if (!string.IsNullOrEmpty(s)) return s; } catch { }
            return "Empty";
        }

        /// <summary>R4-42 (listwa suwaka przy pustej liscie): Standard.VerticalScrollbar panelu - stopery i lozysko "noscroll" (ScrollbarBlocker,
        /// widoczne zawsze, takze przy pustej liscie) ukryte, suwak (chowa go AutoHideScrollBars) - lozysko i galka B.</summary>
        internal static void PtScrollB(Scr624Ctx c, Widget sbRoot)
        {
            if (sbRoot == null) return;
            for (int i = 0; i < sbRoot.ChildCount; i++)
            {
                var ch = sbRoot.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (Scr624Ctx.IsType(ch.GetType(), "ScrollbarWidget"))
                {
                    var bw = ch as BrushWidget;
                    if (bw != null) PtScrollPart(c, bw, "party/sb_track", PtScrollBed);
                    for (int k = 0; k < ch.ChildCount; k++)
                    {
                        var h = ch.GetChild(k) as BrushWidget;
                        if (h == null || Scr624Ctx.IsOurs(h)) continue;
                        PtScrollPart(c, h, "party/sb_handle", Ink624.Gold);
                        c.Put(h, F624.SW, 12f);
                    }
                    c.Put(ch, F624.SW, 12f);
                    c.Put(ch, F624.MT, 0f);
                    c.Put(ch, F624.MB, 0f);
                    continue;
                }
                c.PutVis(ch, false);   // scroller_stop_top/bottom, ScrollbarBlocker
            }
        }

        // ------------------------------------------------------------ autotest (StewardReport618.Scr624Party.cs)

        /// <summary>Zdjecie -przewinieta: lista druzyny gracza przewinieta na koniec (widac naglowek Prisoners i ostatnie wiersze). false - brak listy.</summary>
        internal static bool PartyScrollEnd624()
        {
            var c = Ctx(Scr624.Party);
            var scr = c != null ? c.Mark : null;
            var sp = Kid(Kid(scr, "MainPartyPanel"), "MainPartyScrollablePanel") as ScrollablePanel;
            var sb = sp != null ? sp.VerticalScrollbar : null;
            if (sb == null) return false;
            sb.ValueFloat = sb.MaxValue;
            return true;
        }
    }
}
