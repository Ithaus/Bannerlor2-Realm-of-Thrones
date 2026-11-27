using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Layout;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 624k - EKRAN KUZNI W STYLU 623 (GauntletCraftingScreen, znacznik CraftingScreenWidget; projekt scratchpad/ekrany624/projekt-kuznia.md).
    /// Ten sam ekran buduja ROT (podmienione prefaby Crafting*), BannerKings (zakladka FORGE - zbroje, godziny, dodatkowe surowce) i ForgeView (rachunek,
    /// wiersz surowcow, pasek poziomow, podglad zbroi) - dlatego tylko zmiany w czasie dzialania (plan 624 pkt 0.1), rozpoznanie po Id, typie, sprite'cie
    /// i pedzlu gry, nigdy po sciezce. Scena 3D kuzni i model broni zostaja ciemne i odkryte (bez lnu na calym ekranie): pergamin tylko pod panelami.
    ///  - u gory pas arrasu 150 j. (zakladki SMELT/FORGE(BK)/CRAFT/REFINE na nim jako tabliczki tab_*, wybrana z czerwona pieczecia);
    ///  - prawy panel (RightPanel) i panel rodzajow czesci (left_panel_crafting) na pergaminie sheet_plain; ciemne gradienty list schowane (alfa 0);
    ///  - przyciski: Orders/Free Build, typ broni, warianty uzycia, sortowanie - tabliczki btn_parch_*; glowny przycisk (Forge/Smelt/Refine) i Done okna
    ///    wyniku - pieczec btn_wax_green; wiersze wytapiania, oczyszczania i zbroi BK - wiersze row_* (RowWatcher);
    ///  - napisy: znane pedzle kuzni wedlug znaczenia (premia zielenia arrasu, kara rubryka, zakladka wybrana rubryka), reszta jasnych - atrament (InkPass);
    ///    ciemne kafle (czesci, karty zlecen, ramki przedmiotow, pola scrollable_field_9) wylaczone - tam jasne pismo zostaje;
    ///  - trudnosc (pasek i trzy napisy po lewej) na jednej tabliczce, pas surowcow u dolu (gra + BK + ForgeView) na jednej tabliczce - tabliczki to nasze
    ///    widzety w CraftingScreenWidget, polozenie liczone co klatke z prostokatow celu (Geom624), bez zmiany ukladu gry;
    ///  - okno wyniku "Weapon Crafted!": lewa kolumna na pergaminie (sheet), wymagania zlecenia (nawiasy) zielen/rubryka, podglad broni w ciemnym oknie
    ///    w ramie sznura, glownia od szerokiej strony (InitialPanRotation, z zapisem); okna zlecen, kowala, historii i szablonu - pergamin sheet pod trescia.
    /// Bez paska mapy na tym ekranie (osobny stan gry) - linia BottomLine624 nie dotyczy (RoomForge624 nie jest potrzebny).
    /// Wylacznik: ScreenSkin624 + ScreenSkin624Forge (MCM), tylko przy pasku w stylu 1; Off - wszystko z zapisu (baza).
    /// </summary>
    internal static partial class ScreenSkin624
    {
        // ------------------------------------------------------------ stan ekranu (ForgetForge624)

        private sealed class FgPlate
        {
            public string Key;
            public Widget W;
            public readonly List<Widget> T = new List<Widget>();
            public float L, Tp, R, B;
            public float MaxW;   // 299r4b: najwieksza szerokosc tabliczki (j.; 0 - bez limitu), zwezana do srodka tresci
        }

        private static readonly List<FgPlate> _fgPlates = new List<FgPlate>();
        private static readonly Dictionary<Brush, string> _fgStyled = new Dictionary<Brush, string>();   // nasz klon -> wariant (bez ponownego stylu co 0,5 s)
        private static readonly Widget[] _fgPops = new Widget[5];
        private static readonly List<Widget> _fgTmp = new List<Widget>();
        private static readonly List<Widget> _fgTmp2 = new List<Widget>();
        private static Widget _fgWell;                 // okno modelu w oknie wyniku (ciemne - bez atramentu)
        private static readonly List<KeyValuePair<ButtonWidget, Widget>> _fgSeals = new List<KeyValuePair<ButtonWidget, Widget>>();   // 289: zakladka -> nasza pieczec

        // 289: uklad zakladek SMELT/FORGE/CRAFT/REFINE - srodek ikony i srodek napisu w tym samym miejscu kazdej zakladki (czesc wysokosci zakladki),
        // pudelko napisu stalej wysokosci; pieczec wybranej zakladki - osobny kwadrat w prawym gornym rogu wewnatrz ramki
        private const float FgTabIconC = 0.30f, FgTabTextC = 0.65f, FgTabTextH = 44f, FgSealSize = 28f, FgSealInset = 16f;
        // 289 (recenzja): rzad zakladek miesci sie miedzy lewa krawedzia ekranu a prawym panelem (4 x 320 = 1280 j. w CategoryParent 1100 j.
        // wyrownanym do srodka - REFINE wchodzila ~50 j. pod kamien prawego panelu); FgTabPad - odstep od obu krawedzi; napis z boku
        // do FgTabTextSide od krawedzi zakladki (dalej niz pieczec: FgSealInset + FgSealSize + 8)
        private const float FgTabPad = 12f, FgTabTextSide = FgSealInset + FgSealSize + 8f;
        private static readonly List<ButtonWidget> _fgTabs = new List<ButtonWidget>();
        private static int _fgSig = -1, _fgBurst, _fgFrames;

        /// <summary>Kat obrotu podgladu broni w oknie wyniku: gra/ROT pokazuja glownie z boku (InitialTiltRotation -1.64, obrot wokol osi glowni 0) -
        /// cwierc obrotu wokol osi glowni = szeroka strona (troche mniej niz pi/2 - widac grubosc). Do sprawdzenia na zdjeciu -wynik.</summary>
        private const float FgPan = 1.45f;

        private static readonly string[] FgPopIds = { "NewCraftedWeaponPopupWidget", "CraftingOrderPopupWidget", "WeaponClassSelectionPopup", "CraftingHistoryPopup", "CraftingHeroPopup" };

        private static readonly Color FgWell = Color.ConvertStringToColor("#1C130BFF");
        private static readonly Color FgOnWax = Color.ConvertStringToColor("#F6EBD3FF");
        private static readonly Color FgOnWaxHi = Color.ConvertStringToColor("#FFE6B8FF");

        // znaczenie znanych pedzli napisow kuzni (ROT/gra): 0 atrament, 1 zielen (premia, wynik dodatni), 2 rubryka (kara), 3 Default/Bonus/Penalty,
        // 4 zakladka (wybrana rubryka), 5 tryb Orders/Free Build (wybrany rubryka), 6 napis na pieczeci (jasny)
        private static readonly Dictionary<string, int> FgTextMap = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { "Crafting.Result.Neutral", 0 }, { "Crafting.Popup.Title.Text", 0 }, { "Crafting.Popup.Property.Value.Text", 0 },
            { "Crafting.Result.Positive", 1 }, { "Crafting.Order.Popup.Result.Positive", 1 }, { "Crafting.Material.PositiveChange.Text", 1 },
            { "Crafting.Result.Negative", 2 }, { "Crafting.Order.Popup.Result.Negative", 2 }, { "Crafting.Material.NegativeChange.Text", 2 },
            { "Crafting.Property.Value.Text", 3 }, { "Crafting.Property.Name.Text", 3 }, { "Crafting.Popup.Property.Name.Text", 3 },
            { "Crafting.Tabs.Text", 4 }, { "Crafting.Tabs.Text.Large", 4 },
            { "Crafting.Mode.Selection.Text", 5 },
            { "Crafting.MainAction.Text.ROT", 6 }, { "Crafting.MainAction.Text", 6 },
        };

        // ciemne elementy (bez atramentu w poddrzewie): kafle czesci, karty zlecen/kowali, ramki przedmiotow, ciemne pola list, pieczecie
        private static readonly string[] FgDarkTypes = { "CraftingPieceItemButtonWidget", "CraftingPieceTypeSelectorButtonWidget", "CardSelectionPopupButtonWidget", "ImageIdentifierWidget" };
        private static readonly string[] FgDarkSprites = { "Crafting\\crafting_popup_portrait", "scrollable_field_9", "SPGeneral\\SPRecruitment\\portrait_cart", "Crafting\\left_field_canvas" };

        private static readonly Func<Widget, bool> FgExcept = FgIsDark;
        private static readonly Action<Scr624Ctx, Widget, int> FgRowStyle = FgStyleRow;
        private static readonly Action<Scr624Ctx, Widget, int> FgResRowStyle = FgStyleResultRow;

        static partial void ForgetForge624(Scr624Ctx c)
        {
            _fgPlates.Clear();
            _fgStyled.Clear();
            for (int i = 0; i < _fgPops.Length; i++) _fgPops[i] = null;
            _fgTmp.Clear(); _fgTmp2.Clear();
            _fgWell = null;
            _fgSeals.Clear();
            _fgSig = -1; _fgBurst = 0; _fgFrames = 0; _fgTopRetry = 0;
            FgBForget();
        }

        // ------------------------------------------------------------ wyglad (przeglad co 0,5 s, nowe drzewo, zmiana okienka)

        static partial void ApplyForge624(Scr624Ctx c)
        {
            var m = c.Mark;
            if (m == null || c.A == null) return;
            _fgB = RodB(c);   // 299r3 (R2-44..R2-46): grafika B "rod/" kuzni

            // 1. pas arrasu u gory (pod zakladkami; scena 3D nizej odkryta)
            var top = c.InsertBg(m, "fg_top", "top_arras", 0f, 0f, 0f, 0f, 1f, 0);
            if (top != null)
            {
                if (top.HeightSizePolicy != SizePolicy.Fixed) top.HeightSizePolicy = SizePolicy.Fixed;
                if (top.SuggestedHeight != Scr624Ctx.TopBand) top.SuggestedHeight = Scr624Ctx.TopBand;
                if (top.VerticalAlignment != VerticalAlignment.Top) top.VerticalAlignment = VerticalAlignment.Top;
            }

            // 2. zakladki SMELT / FORGE (BK) / CRAFT / REFINE - wszystkie przyciski CategoryParent (takze wstawka BK)
            // 289: wybrana - tabliczka btn_parch_pressed (ta sama czerwona ramka co tab_selected, bez wrysowanej pieczeci: ta po rozciagnieciu
            // do 320x136 lezala na ramce); pieczec osobno (FgTabSeal), ikona i napis w stalych miejscach (FgTabLayout)
            var cat = c.FindById(m, "CategoryParent");
            if (cat != null)
            {
                _fgSeals.Clear();
                _fgTabs.Clear();
                for (int i = 0; i < cat.ChildCount; i++)
                {
                    var b = cat.GetChild(i) as ButtonWidget;
                    if (b == null || Scr624Ctx.IsOurs(b)) continue;
                    _fgTabs.Add(b);
                }
                FgTabFit(c, cat, c.FindById(m, "RightPanel"));
                for (int i = 0; i < _fgTabs.Count; i++)
                {
                    var b = _fgTabs[i];
                    FgBtn(c, b, "tab_normal", "tab_hover", "btn_parch_pressed", "btn_parch_pressed", "tab_normal");
                    FgTabLayout(c, b);
                    FgTabSeal(c, b, i);
                }
                if (_fgB) FgBTabs(c, cat);   // 299r3: zakladki 10 j. od gory ekranu, wybrana zakladka pilnowana co klatke
                _fgTabs.Clear();
                FgDecor(c, cat);
                FgInk(c, cat);
            }
            else c.Miss("CategoryParent (zakladki kuzni)");

            // 3. prawy panel: pergamin (lewy brzeg kamienia ROT 44 j. zostaje jako obramienie), przyciski, wiersze list, napisy
            var rp = c.FindById(m, "RightPanel");
            if (rp != null)
            {
                c.InsertBg(rp, "fg_right", "sheet_plain", 40f, _fgB ? FgRpTop : 0f, 0f, _fgB ? FgRpBottom : 0f, 1f, 0);   // 299r4 (R3-62): arkusz y 64-1016
                if (_fgB) FgBRight(c, rp);   // 299r3 (R2-46): tresc pod gorna krawedzia arkusza, glowny przycisk caly nad dolna
                FgHideDarkDecor(c, rp);
                var rh = FgFindSprite(c, rp, "Crafting\\refine_panel_header");   // ciemny naglowek listy oczyszczania: w grze bez kolumn
                if (rh != null && !(rh is BrushWidget)) c.Put(rh, F624.Alpha, 0f);         // i napisow - na pergaminie pusty pas: schowany (624z; bylo sort_bar)
                FgDecor(c, rp);
                FgListRows(c, m);
                FgInk(c, rp);
                var bc = FgFindSprite(c, rp, "Crafting\\bottom_crafting");   // kamienna rama nad glownym przyciskiem (rysowana NA przycisku)
                if (bc != null) c.Put(bc, F624.Alpha, 0f);
            }
            else c.Miss("RightPanel (prawy panel kuzni)");

            var main = c.FindById(m, "MainActionButtonWidget") as BrushWidget;
            if (main != null)
            {
                if (_fgB) FgBtn(c, main, "rod/main", "rod/main_h", "rod/main_p", "rod/main_p", "rod/main_d");   // 299r3: wyrazny nieaktywny (ciemne zelazo)
                else FgBtn(c, main, "btn_wax_green", "btn_wax_green", "btn_wax_green", "btn_wax_green", "btn_parch_disabled");
                FgInkWax(c, main);
                if (_fgB) FgBMainLabel(c, main);
            }

            // 4. panel rodzajow czesci (glownia/jelec/rekojesc/glowica) - pergamin pod ciemnymi kaflami
            var lp = FgFindSprite(c, m, "Crafting\\left_panel_crafting");
            if (lp != null) c.InsertBg(lp, "fg_pieces", "sheet_plain", 6f, 6f, 6f, 6f, 1f, 0);
            FgTiles(c, m);

            // 5. trudnosc: pasek + "Difficulty", "Smithing: N", "Order Difficulty: N", "Difficulty: N" na jednej tabliczce
            var sk = c.FindById(m, "SkillBarParent");
            var diff = sk != null && sk.ParentWidget != null ? sk.ParentWidget.ParentWidget : null;
            if (diff != null && !ReferenceEquals(diff, m))
            {
                _fgTmp.Clear(); _fgTmp.Add(diff);
                if (_fgB) FgDiffTargets(diff);   // 299r4 (R3-62): tabliczka wedlug tresci (napisy 16 j. od ramy), nie stale 84/140 j.
                FgPlateSet(c, "fg_diff", "sheet_plain", _fgTmp, _fgB ? 16f : 112f, 14f, _fgB ? 16f : 140f, 14f, _fgB ? FgDiffMaxW : 0f);   // 299r4b: 200 j. (R3-62)
                FgInk(c, diff);
                if (_fgB) FgBDifficulty(c, diff);
            }

            // 6. pas surowcow u dolu: wszystkie wiersze Center/Bottom w CraftingScreenWidget (gra, BK CurrentExtraMaterials, ForgeView rachunek i wiersz)
            _fgTmp.Clear();
            for (int i = 0; i < m.ChildCount; i++)
            {
                var ch = m.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (ch.VerticalAlignment == VerticalAlignment.Bottom && ch.HorizontalAlignment == HorizontalAlignment.Center) _fgTmp.Add(ch);
            }
            if (_fgTmp.Count > 0)
            {
                if (_fgB) for (int i = 0; i < _fgTmp.Count; i++) c.Put(_fgTmp[i], F624.MB, c.Orig(_fgTmp[i], F624.MB) + 22f);   // 299r3: tabliczka 16 j. nad dolem ekranu
                FgPlateSet(c, "fg_bottom", "sheet_plain", _fgTmp, 6f, 34f, 16f, 6f);   // 624z: lewy brzeg 6 j. (16 zachodzil na podpis portretu kowala)
                for (int i = 0; i < _fgTmp.Count; i++) FgInk(c, _fgTmp[i]);   // FgInk uzywa _fgTmp2, nie _fgTmp
            }

            // 7. okienka (w tym samym filmie; ukryte tez - wyglad gotowy przed otwarciem)
            for (int i = 0; i < FgPopIds.Length; i++)
            {
                var pw = c.FindById(m, FgPopIds[i]);
                _fgPops[i] = pw;
                if (pw == null) continue;
                if (i == 0) FgResult(c, pw);
                else FgPopup(c, "fg_pop" + i, pw);
            }
            if (_fgB) { FgBStamina(c, m); FgBGreen(c, m); FgBArmor(c, m); FgBSpinner(c, m); FgBLeftFields(c, m); }   // 299r3: matowa zielen, statusy ochra, mniej pustki nad lista BK
        }

        /// <summary>624z: kafle czesci (siatka prawego panelu - CraftingPieceItemButtonWidget, pionowy pasek rodzajow - CraftingPieceTypeSelectorButtonWidget)
        /// maja w pedzlu gry polprzezroczysta czerwona karte; w grze lezy ona na ciemnym panelu, na pergaminie wychodzil rozowy kafel. Pod kazda karte
        /// nasze ciemne tlo (portrait_bg) jako pierwsze dziecko rodzica karty (rodzic rysuje sie przed karta) - kafel wyglada jak w grze.</summary>
        private static void FgTiles(Scr624Ctx c, Widget m)
        {
            var all = c.All(m);
            _fgTmp.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                var t = all[i].GetType();
                if (Scr624Ctx.IsType(t, "CraftingPieceItemButtonWidget") || Scr624Ctx.IsType(t, "CraftingPieceItemImageWidget")) _fgTmp.Add(all[i]);
            }
            for (int i = 0; i < _fgTmp.Count; i++)
            {
                var card = _fgTmp[i];
                var par = card.ParentWidget;
                if (par == null || par is ListPanel || Scr624Ctx.IsOurs(par)) continue;
                string key = "fg_tile_" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(card).ToString("X");
                c.InsertBg(par, key, "portrait_bg", card.MarginLeft, card.MarginTop, card.MarginRight, card.MarginBottom, 1f, 0);
            }
            _fgTmp.Clear();
        }

        // ------------------------------------------------------------ co klatke: tabliczki za celem, zmiana okienka -> przeglad

        static partial void TickForge624(Scr624Ctx c)
        {
            for (int i = 0; i < _fgSeals.Count; i++)
            {
                var b = _fgSeals[i].Key; var sw = _fgSeals[i].Value;
                if (sw.ParentWidget == null) continue;
                if (sw.IsVisible != b.IsSelected) sw.IsVisible = b.IsSelected;   // pieczec tylko na wybranej zakladce (zmiana zakladki bez przegladu)
            }
            for (int i = 0; i < _fgPlates.Count; i++)
            {
                var p = _fgPlates[i];
                if (p.W == null || p.W.ParentWidget == null) continue;
                float ml, mt, mr, mb;
                bool ok = FgRect(c, p, out ml, out mt, out mr, out mb);
                if (ok)
                {
                    if (p.W.MarginLeft != ml) p.W.MarginLeft = ml;
                    if (p.W.MarginTop != mt) p.W.MarginTop = mt;
                    if (p.W.MarginRight != mr) p.W.MarginRight = mr;
                    if (p.W.MarginBottom != mb) p.W.MarginBottom = mb;
                }
                if (p.W.IsVisible != ok) p.W.IsVisible = ok;
            }
            if (_fgB) FgBTick(c);
            int sig = 0;
            for (int i = 0; i < _fgPops.Length; i++) { var w = _fgPops[i]; if (w != null && w.IsVisible) sig |= 1 << i; }
            if (sig != _fgSig)
            {
                // okienko otwarte/zamkniete: wiersze wyniku dostaja pedzle gry w pierwszej klatce (CraftedWeaponDesignResultListPanel, BoolBrushChanger) -
                // przeglad zaraz i jeszcze 2 razy w ciagu ok. 0,3 s (wartosci wchodza z alfy 0, wiec pedzla gry nie widac)
                if (_fgSig != -1) { c.Resweep = true; _fgBurst = 2; }
                _fgSig = sig;
            }
            else if (_fgBurst > 0 && (++_fgFrames % 8) == 0) { c.Resweep = true; _fgBurst--; }
        }

        // ------------------------------------------------------------ tabliczki (nasze widzety w CraftingScreenWidget, polozenie z prostokatow celu)

        private static void FgPlateSet(Scr624Ctx c, string key, string art, List<Widget> targets, float l, float t, float r, float b, float maxW = 0f)
        {
            var m = c.Mark;
            FgPlate p = null;
            for (int i = 0; i < _fgPlates.Count; i++) if (_fgPlates[i].Key == key) { p = _fgPlates[i]; break; }
            if (p == null) { p = new FgPlate { Key = key }; _fgPlates.Add(p); }
            p.T.Clear(); p.T.AddRange(targets);
            p.L = l; p.Tp = t; p.R = r; p.B = b; p.MaxW = maxW;
            float ml, mt, mr, mb;
            if (!FgRect(c, p, out ml, out mt, out mr, out mb))
            {
                if (p.W != null && p.W.ParentWidget != null && p.W.IsVisible) p.W.IsVisible = false;
                return;   // cel ukryty albo jeszcze bez ukladu - tabliczka przy nastepnym przegladzie
            }
            // pod najwczesniejszym z celow (rysowana pod nimi, nad scena i nad pasem arrasu)
            int idx = m.ChildCount;
            for (int i = 0; i < p.T.Count; i++)
            {
                var a = p.T[i];
                while (a != null && a.ParentWidget != null && !ReferenceEquals(a.ParentWidget, m)) a = a.ParentWidget;
                if (a != null && ReferenceEquals(a.ParentWidget, m)) idx = Math.Min(idx, m.GetChildIndex(a));
            }
            p.W = c.InsertBg(m, key, art, ml, mt, mr, mb, 1f, idx);
            if (p.W != null && !p.W.IsVisible) p.W.IsVisible = true;
        }

        private static bool FgRect(Scr624Ctx c, FgPlate p, out float ml, out float mt, out float mr, out float mb)
        {
            ml = mt = mr = mb = 0f;
            var m = c.Mark;
            if (m == null || c.Ctx == null || !Geom624.Ok) return false;
            float k = c.Ctx.CustomInverseScale > 0f ? c.Ctx.CustomInverseScale : 1f;
            float mx = Geom624.PosX(m), my = Geom624.PosY(m), mw = Geom624.SizeX(m), mh = Geom624.SizeY(m);
            if (mw < 1f || mh < 1f) return false;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            bool any = false;
            for (int i = 0; i < p.T.Count; i++)
            {
                var t = p.T[i];
                if (t == null || !FgShown(t, m)) continue;
                float w = Geom624.SizeX(t), h = Geom624.SizeY(t);
                if (w < 1f || h < 1f) continue;
                float x = Geom624.PosX(t) - mx, y = Geom624.PosY(t) - my;
                x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x + w); y1 = Math.Max(y1, y + h);
                any = true;
            }
            if (!any) return false;
            ml = x0 * k - p.L; mt = y0 * k - p.Tp; mr = (mw - x1) * k - p.R; mb = (mh - y1) * k - p.B;
            if (p.MaxW > 1f)
            {
                // 299r4b (recenzja R3-62): tabliczka nie szersza niz MaxW - zwezona symetrycznie do srodka tresci (napisy StretchToParent
                // maja szerokosc rodzica, tekst wysrodkowany - po zwezeniu dalej w srodku)
                float wU = mw * k - ml - mr;
                if (wU > p.MaxW) { float cut = (wU - p.MaxW) * 0.5f; ml += cut; mr += cut; }
            }
            return true;
        }

        private static bool FgShown(Widget w, Widget stop)
        {
            for (int i = 0; i < 64 && w != null && !ReferenceEquals(w, stop); i++, w = w.ParentWidget) if (!w.IsVisible) return false;
            return w != null;
        }

        // ------------------------------------------------------------ przyciski i wiersze: wlasny klon pedzla z obrazkami stylu 623

        /// <summary>Kazda warstwa pedzla (i jej odpowiednik w kazdym stylu) dostaje obrazek wedlug stanu; kolor bialy, mnozniki koloru/nasycenia zerowane
        /// (ROT odbarwia przyciski w stylach), nakladka tekstury (kamien ROT) wylaczona. Hover/Pressed bez wlasnego obrazka - jasniej/ciemniej.
        /// Rozmiar widzetu bez zmian (obrazek rozciagany w polu przycisku - uklad BK/ForgeView nietkniety).</summary>
        private static void FgBtn(Scr624Ctx c, BrushWidget w, string n, string h, string p, string s, string d)
        {
            if (w == null || c.A == null) return;
            Sprite sn = c.A.Get(n), sh = c.A.Get(h) ?? sn, sp = c.A.Get(p) ?? sn, ss = c.A.Get(s) ?? sn, sd = c.A.Get(d) ?? sn;
            if (sn == null) { c.Miss("obrazek '" + n + "'"); return; }
            var b = c.Own(w);
            if (b == null) return;
            string v;
            if (_fgStyled.TryGetValue(b, out v) && v == n) return;
            _fgStyled[b] = n;
            Scr624Ctx.ZeroOffsets(b);
            foreach (var l in b.Layers)
            {
                if (l == null) continue;
                if (!ReferenceEquals(l.Sprite, sn)) l.Sprite = sn;
                l.Color = Color.White;
                l.ColorFactor = 1f; l.SaturationFactor = 0f; l.ValueFactor = 0f; l.HueFactor = 0f;
                if (l.OverlaySprite != null) l.OverlaySprite = null;
            }
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                string sn2 = st.Name;
                Sprite pick = sn2 == "Hovered" ? sh : sn2 == "Pressed" ? sp : sn2 == "Selected" ? ss : sn2 == "Disabled" ? sd : sn;
                float cf = 1f;
                if (sn2 == "Hovered" && ReferenceEquals(pick, sn)) cf = 1.12f;
                else if (sn2 == "Pressed" && ReferenceEquals(pick, sn)) cf = 0.88f;
                foreach (var sl in st.GetLayers())
                {
                    if (sl == null) continue;
                    if (!ReferenceEquals(sl.Sprite, pick)) sl.Sprite = pick;
                    sl.Color = Color.White;
                    sl.ColorFactor = cf; sl.SaturationFactor = 0f; sl.ValueFactor = 0f; sl.HueFactor = 0f;
                    if (sn2 == "Disabled") { float mina = n.StartsWith("rod/", StringComparison.Ordinal) ? 1f : 0.55f; if (sl.AlphaFactor < mina) sl.AlphaFactor = mina; }   // 299r3: B - nieaktywny pelny (wlasny obrazek)
                    else if (sl.AlphaFactor < 1f && !sl.IsHidden) sl.AlphaFactor = 1f;
                }
            }
        }

        /// <summary>289: zakladka kuzni - ikona i napis w tych samych miejscach kazdej zakladki. W prefabach ikona stala u samej gory (ROT: ListPanel
        /// VerticalTopToBottom z MarginTop 7 - ikona na gornej ramce tabliczki) albo u dolu (BK: VerticalBottomToTop - ikona pierwsza, wiec na dolnej
        /// krawedzi, napis nad nia), a napis rozciagniety z MarginBottom 60/45 - srodek napisu zalezal od wielkosci ikony (rozne linie napisow).
        /// Teraz: srodek ikony na 0,30 wysokosci, napis w pudelku 44 j. ze srodkiem na 0,65 (obie wersje ROT - zwykla i wybrana - i wstawka BK);
        /// BK: ikona za napisem (w ukladzie od dolu = nad napisem). Wszystko z zapisem (wylaczenie wygladu - uklad gry).</summary>
        private static void FgTabLayout(Scr624Ctx c, ButtonWidget b)
        {
            float H = b.SuggestedHeight;
            if (H < 80f) return;
            float iconC = (float)Math.Round(H * FgTabIconC), textTop = (float)Math.Round(H * FgTabTextC - FgTabTextH / 2f), textBot = textTop + FgTabTextH;
            for (int i = 0; i < b.ChildCount; i++)
            {
                var lp = b.GetChild(i) as ListPanel;
                if (lp == null || lp.StackLayout == null) continue;
                var lm = lp.StackLayout.LayoutMethod;
                if (lm != LayoutMethod.VerticalTopToBottom && lm != LayoutMethod.VerticalBottomToTop) continue;
                BrushWidget icon = null; TextWidget text = null;
                for (int k = 0; k < lp.ChildCount; k++)
                {
                    var w = lp.GetChild(k);
                    if (w is TextWidget) { if (text == null) text = (TextWidget)w; }
                    else if (icon == null && w is BrushWidget && !(w is RichTextWidget)) icon = (BrushWidget)w;
                }
                if (icon == null || text == null) continue;
                float iconH = icon.HeightSizePolicy == SizePolicy.Fixed ? icon.SuggestedHeight : 29f;
                float iconTop = (float)Math.Round(iconC - iconH / 2f);
                float gap = Math.Max(0f, textTop - iconTop - iconH);
                c.PutHP(text, SizePolicy.Fixed);
                c.Put(text, F624.SH, FgTabTextH);
                c.Put(text, F624.MT, gap);
                c.Put(text, F624.MB, 0f);
                c.Put(text, F624.ML, FgTabTextSide);   // recenzja: napis z dala od pieczeci, symetrycznie (gra 100/100 - na wezszej zakladce za ciasno)
                c.Put(text, F624.MR, FgTabTextSide);
                c.Put(icon, F624.MT, 0f);
                c.Put(icon, F624.MB, 0f);
                if (lm == LayoutMethod.VerticalBottomToTop)
                {
                    int ti = lp.GetChildIndex(text);
                    if (lp.GetChildIndex(icon) < ti) c.PutSibling(icon, ti);   // od dolu: napis pierwszy (na dole), ikona nad nim
                    c.Put(lp, F624.MT, 0f);
                    c.Put(lp, F624.MB, Math.Max(0f, H - textBot));
                }
                else
                {
                    c.Put(lp, F624.MT, Math.Max(0f, iconTop));
                    c.Put(lp, F624.MB, 0f);
                }
            }
        }

        /// <summary>289 (recenzja): szerokosc zakladek tak, by caly rzad (wysrodkowany w CategoryParent) stal miedzy lewa krawedzia ekranu a lewa
        /// krawedzia prawego panelu, z odstepem FgTabPad. Z polozen po ukladzie (Left/Right w pikselach wzgledem wspolnego rodzica - ekranu kuzni; skala z zakladki) - dziala przy kazdej rozdzielczosci
        /// i skali UI; przed pierwszym ukladem nic. Nigdy szerzej niz w grze. Z zapisem (wylaczenie wygladu - szerokosc gry).</summary>
        private static void FgTabFit(Scr624Ctx c, Widget cat, Widget rp)
        {
            int n = _fgTabs.Count;
            if (n == 0 || cat == null || cat.ParentWidget == null) return;
            var b0 = _fgTabs[0];
            if (b0.SuggestedWidth <= 0f || b0.ScaledSuggestedWidth <= 0f || cat.Right <= cat.Left) return;
            float sc = b0.ScaledSuggestedWidth / b0.SuggestedWidth;
            float cx = (cat.Left + cat.Right) * 0.5f;
            float half = cx;   // Left/Right - w ukladzie rodzica (lewa krawedz rodzica = 0)
            if (rp != null && rp.IsVisible && ReferenceEquals(rp.ParentWidget, cat.ParentWidget) && rp.Right > rp.Left) half = Math.Min(half, rp.Left - cx);
            float fit = (float)Math.Floor(2f * (half / sc - FgTabPad) / n);
            if (fit < 200f) return;   // nietypowy uklad (np. panel nie na prawo) - zostaje jak jest
            for (int i = 0; i < n; i++)
            {
                var b = _fgTabs[i];
                float w0 = c.Orig(b, F624.SW);
                c.Put(b, F624.SW, Math.Min(w0, fit));
            }
        }

        /// <summary>289: pieczec wybranej zakladki - kwadrat FgSealSize w prawym gornym rogu, FgSealInset od krawedzi (wewnatrz ramki, z dala od nitu
        /// w rogu, ikony i napisu); widoczna tylko na wybranej (TickForge624).</summary>
        private static void FgTabSeal(Scr624Ctx c, ButtonWidget b, int idx)
        {
            float W = b.SuggestedWidth, H = b.SuggestedHeight;
            if (W < 160f || H < 80f) return;
            var sw = c.InsertBg(b, "fg_tabseal" + idx, "seal_round", W - FgSealInset - FgSealSize, FgSealInset, FgSealInset, H - FgSealInset - FgSealSize, 1f, b.ChildCount);
            if (sw == null) return;
            if (sw.IsVisible != b.IsSelected) sw.IsVisible = b.IsSelected;
            _fgSeals.Add(new KeyValuePair<ButtonWidget, Widget>(b, sw));
        }

        /// <summary>Przyciski i drobne ikony w poddrzewie (po pedzlu gry): tryby Orders/Free Build, typ broni, warianty uzycia, sortowanie - tabliczki;
        /// ikony zakladek i strzalki sortowania, ikona typu broni - atrament (ikony gry sa jasne na ciemnym).</summary>
        private static void FgDecor(Scr624Ctx c, Widget root)
        {
            var all = c.All(root);
            _fgTmp2.Clear();
            for (int i = 0; i < all.Count; i++) _fgTmp2.Add(all[i]);
            for (int i = 0; i < _fgTmp2.Count; i++)
            {
                var w = _fgTmp2[i];
                if (Scr624Ctx.IsType(w.GetType(), "CraftingWeaponTypeIconWidget"))
                {
                    if (_fgB) FgIconFallback(c, w);   // 299r4 (R3-63): klasa bez obrazka gry (ROT Throwing Axe, Duel Wield) - ikona zastepcza
                    if (!FgUnderDark(w, root)) c.PutCol(w, Ink624.Desc);
                    continue;
                }
                var bw = w as BrushWidget;
                if (bw == null || w is TextWidget || w is RichTextWidget) continue;
                string n = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (n == null) continue;
                switch (n)
                {
                    case "Crafting.Order.CraftingModeButton":
                    case "Crafting.Weapon.Type.Selection.Button":
                    case "Crafting.Tooltip.WeaponAlternativeUsageButton":
                        if (_fgB) FgBtn(c, bw, "rod/fbtn", "rod/fbtn_h", "rod/fbtn_p", "rod/fbtn_p", "rod/fbtn_d");   // 299r3: mosiadz z nitami (bez czarnych kropek)
                        else FgBtn(c, bw, "btn_parch_normal", "btn_parch_hover", "btn_parch_pressed", "btn_parch_pressed", "btn_parch_disabled");
                        break;
                    case "Crafting.Checkbox.Empty.Button":
                    case "SPOptions.Checkbox.Empty.Button":
                        if (_fgB) FgBtn(c, bw, "rod/chk", "rod/chk_h", "rod/chk_h", "rod/chk", "rod/chk_d");   // 299r3: filtry poziomow - pole B zamiast czarnego
                        break;
                    case "Crafting.Checkbox.Full.Button":
                    case "SPOptions.Checkbox.Full.Button":
                        if (_fgB) FgBtn(c, bw, "rod/tick", "rod/tick", "rod/tick", "rod/tick", "rod/tick");
                        break;
                    case "Smelting.Lock":   // 299r4 (R3-63): czarny punktor blokady wytapiania - mosiezny (zablokowany: medalion z lakiem)
                        if (_fgB) FgBtn(c, bw, "rod/dot", "rod/dot", "rod/medal", "rod/medal", "rod/dot");
                        break;
                    case "Smelting.Sort.Type.Button":
                    case "Smelting.Sort.Name.Button":
                    case "Smelting.Sort.Cost.Button":
                        FgBtn(c, bw, "sort_bar", "sort_bar", "sort_bar", "sort_bar", "sort_bar");
                        break;
                    case "Crafting.Smelt.Icon":
                    case "Crafting.Craft.Icon":
                    case "Crafting.Refine.Icon":
                    case "ArmyManagement.Sort.ArrowBrush":
                        FgTint(c, bw, Ink624.Desc);
                        break;
                }
            }
            _fgTmp2.Clear();
        }

        /// <summary>Kolor warstw pedzla (ikony jasne na ciemnym -&gt; atrament na pergaminie) we wlasnym klonie.</summary>
        private static void FgTint(Scr624Ctx c, BrushWidget w, Color col)
        {
            var b = c.Own(w);
            if (b == null) return;
            string v;
            if (_fgStyled.TryGetValue(b, out v) && v == "tint") return;
            _fgStyled[b] = "tint";
            foreach (var l in b.Layers) if (l != null) l.Color = col;
            foreach (var st in b.Styles) { if (st == null) continue; foreach (var sl in st.GetLayers()) if (sl != null) sl.Color = col; }
        }

        /// <summary>Ciemne gradienty list (cien nad i pod lista, cien gornej krawedzi) - na pergaminie bylyby brudnymi pasami: alfa 0 (z zapisem).</summary>
        private static void FgHideDarkDecor(Scr624Ctx c, Widget root)
        {
            var all = c.All(root);
            _fgTmp2.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                var w = all[i];
                if (w is BrushWidget) continue;
                var s = c.OrigSprite(w);
                string sn = s != null ? s.Name : null;
                if (sn == "General\\CharacterCreation\\character_creation_scroll_gradient" || sn == "Crafting\\drop_shadow_top") _fgTmp2.Add(w);
            }
            for (int i = 0; i < _fgTmp2.Count; i++) c.Put(_fgTmp2[i], F624.Alpha, 0f);
            _fgTmp2.Clear();
        }

        /// <summary>Listy wytapiania, oczyszczania i zbroi BK (ten sam pedzel Smelting.Tuple) - RowWatcher: nowe wiersze od razu.</summary>
        private static void FgListRows(Scr624Ctx c, Widget m)
        {
            var sm = c.FindById(m, "SmeltingCategoryParent");
            if (sm != null) c.Rows("fg_smelt", c.FindById(sm, "SmeltableItemList"), FgRowStyle);
            var ar = c.FindById(m, "ArmorCraftingCategoryParent");
            if (ar != null) c.Rows("fg_armor", c.FindById(ar, "SmeltableItemList"), FgRowStyle);
            c.Rows("fg_refine", c.FindById(m, "RefinementActionsList"), FgRowStyle);
        }

        private static void FgStyleRow(Scr624Ctx c, Widget row, int i)
        {
            var bw = row as BrushWidget;
            if (bw != null)
            {
                string n = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (n == "Smelting.Tuple" || n == "Refinement.Tuple")
                    FgBtn(c, bw, (i & 1) == 1 ? "row_alt" : "row_light", "row_hover", "row_sel", "row_sel", "row_light");
            }
            FgInk(c, row);
        }

        // ------------------------------------------------------------ napisy

        /// <summary>Znane pedzle napisow kuzni wedlug znaczenia (FgTextMap), potem reszta jasnych napisow na atrament (InkPass bazy), z pominieciem ciemnych
        /// elementow (FgIsDark) i pieczeci (napis jasny).</summary>
        private static void FgInk(Scr624Ctx c, Widget root)
        {
            if (root == null) return;
            var all = c.All(root);
            _fgTmp2.Clear();
            for (int i = 0; i < all.Count; i++) { var w = all[i]; if (w is TextWidget || w is RichTextWidget || Scr624Ctx.IsType(w.GetType(), "CounterTextBrushWidget")) _fgTmp2.Add(w); }
            for (int i = 0; i < _fgTmp2.Count; i++)
            {
                var w = _fgTmp2[i];
                if (FgUnderDark(w, root)) continue;
                FgText(c, (BrushWidget)w);
            }
            _fgTmp2.Clear();
            c.InkPass(root, FgExcept);
            FgNoHalo(c, root);
        }

        /// <summary>624z: ciemne pismo na pergaminie bez czarnego obrysu, poswiaty i rozmycia z pedzla gry (Crafting.Difficulty.Text: TextBlur 1,
        /// obrys i poswiata czarne - litery "Smithing: 278", "Difficulty: 50", "Size:" zlewaly sie w plame). Tylko nasze klony (Own/InkPass)
        /// i tylko style z ciemnym pismem - jasne napisy na pieczeciach i w ciemnych kaflach zostaja jak w grze.</summary>
        private static void FgNoHalo(Scr624Ctx c, Widget root)
        {
            var all = c.All(root);
            _fgTmp2.Clear();
            for (int i = 0; i < all.Count; i++) { var w = all[i]; if (w is TextWidget || w is RichTextWidget || Scr624Ctx.IsType(w.GetType(), "CounterTextBrushWidget")) _fgTmp2.Add(w); }
            for (int i = 0; i < _fgTmp2.Count; i++)
            {
                var w = (BrushWidget)_fgTmp2[i];
                if (FgUnderDark(w, root)) continue;
                var b = w.ReadOnlyBrush;
                if (b == null || !c.Ours(b)) continue;
                foreach (var st in b.Styles)
                {
                    if (st == null || Ink624.Lum(st.FontColor) > 0.45f) continue;
                    if (st.TextOutlineAmount != 0f) st.TextOutlineAmount = 0f;
                    if (st.TextGlowRadius != 0f) st.TextGlowRadius = 0f;
                    if (st.TextBlur != 0f) st.TextBlur = 0f;
                }
            }
            _fgTmp2.Clear();
        }

        /// <summary>Napis na pieczeci (glowny przycisk, Done): jasny w kazdym stanie, wylaczony - wyblakly atrament (tabliczka btn_parch_disabled).</summary>
        private static void FgInkWax(Scr624Ctx c, Widget btn)
        {
            var all = c.All(btn);
            _fgTmp2.Clear();
            for (int i = 0; i < all.Count; i++) if (all[i] is TextWidget || all[i] is RichTextWidget) _fgTmp2.Add(all[i]);
            for (int i = 0; i < _fgTmp2.Count; i++) FgTextKind(c, (BrushWidget)_fgTmp2[i], 6);
            _fgTmp2.Clear();
        }

        private static bool FgText(Scr624Ctx c, BrushWidget w)
        {
            string n = Scr624Ctx.BaseName(c.GameBrush(w));
            int kind;
            if (n == null || !FgTextMap.TryGetValue(n, out kind)) return false;
            FgTextKind(c, w, kind);
            return true;
        }

        private static void FgTextKind(Scr624Ctx c, BrushWidget w, int kind)
        {
            var b = c.Own(w);
            if (b == null) return;
            string tag = "t" + kind, v;
            if (_fgStyled.TryGetValue(b, out v) && v == tag) return;
            _fgStyled[b] = tag;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                string sn = st.Name;
                Color col;
                switch (kind)
                {
                    case 1: col = Ink624.Green; break;
                    case 2: col = Ink624.Rubric; break;
                    case 3: col = sn == "Bonus" ? Ink624.Green : sn == "Penalty" ? Ink624.Rubric : Ink624.Text; break;
                    case 4: col = sn == "Selected" ? Ink624.Rubric : sn == "Disabled" ? Ink624.Faded : Ink624.Text; break;
                    case 5: col = sn == "Selected" ? Ink624.Rubric : Ink624.Text; break;
                    case 6: col = sn == "Disabled" ? (_fgB ? FgMainOffB : Ink624.Faded) : _fgB ? FgMainTextB : (sn == "Hovered" || sn == "Selected") ? FgOnWaxHi : FgOnWax; break;   // 299r4 (R3-10/R3-62): B - jasny #ead6a2 na zelazie, nieaktywny #8f826b (kontrast > 3:1)
                    default: col = Ink624.Text; break;
                }
                if (st.FontColor != col) st.FontColor = col;
                if (kind == 4) { float a = sn == "Default" ? 0.8f : sn == "Pressed" ? 0.7f : sn == "Disabled" ? 0.55f : 1f; if (st.TextAlphaFactor != a) st.TextAlphaFactor = a; }
                else if (kind == 6 && _fgB) { if (st.TextAlphaFactor != 1f) st.TextAlphaFactor = 1f; }   // 299r4: napis przycisku glownego bez przygaszenia gry
                else if (kind != 6 && st.TextAlphaFactor < 0.7f) st.TextAlphaFactor = 0.7f;
            }
        }

        /// <summary>Ciemne elementy (kafle czesci, karty zlecen/kowali, ramki przedmiotow, ciemne pola list, okno modelu, pieczecie, pole nazwy):
        /// napisy w nich zostaja jasne.</summary>
        private static bool FgIsDark(Widget w)
        {
            if (w == null) return false;
            if (ReferenceEquals(w, _fgWell)) return true;
            if (_fgDarkW.Contains(w)) return true;   // 299r3: studnie i karty B (sprite gry zdjety) oraz Done okienek
            string id = w.Id;
            if (id == "MainActionButtonWidget" || id == "FinalActionButtonWidget") return true;
            var t = w.GetType();
            for (int i = 0; i < FgDarkTypes.Length; i++) if (Scr624Ctx.IsType(t, FgDarkTypes[i])) return true;
            if (!(w is BrushWidget))
            {
                var s = w.Sprite;
                if (s != null) { string sn = s.Name; for (int i = 0; i < FgDarkSprites.Length; i++) if (sn == FgDarkSprites[i]) return true; }
            }
            else
            {
                var bw = (BrushWidget)w;
                var rb = bw.ReadOnlyBrush;
                string bn = rb != null ? Scr624Ctx.BaseName(rb) : null;
                if (bn == "SPOptions.Dropdown.Center") return true;
            }
            return false;
        }

        private static bool FgUnderDark(Widget w, Widget stop)
        {
            for (int i = 0; i < 40 && w != null; i++, w = w.ParentWidget)
            {
                if (FgIsDark(w)) return true;
                if (ReferenceEquals(w, stop)) break;
            }
            return false;
        }

        /// <summary>Pierwszy widzet poddrzewa (takze ImageWidget) ze sprite'em gry o tej nazwie.</summary>
        private static Widget FgFindSprite(Scr624Ctx c, Widget root, string sprite)
        {
            if (root == null) return null;
            var all = c.All(root);
            for (int i = 0; i < all.Count; i++)
            {
                var w = all[i];
                var s = w is BrushWidget ? w.Sprite : c.OrigSprite(w);
                if (s != null && s.Name == sprite) return w;
            }
            return null;
        }

        private static Widget FgChildByBrush(Scr624Ctx c, Widget parent, string brush)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.ChildCount; i++)
            {
                var bw = parent.GetChild(i) as BrushWidget;
                if (bw != null && Scr624Ctx.BaseName(c.GameBrush(bw)) == brush) return bw;
            }
            return null;
        }

        // ------------------------------------------------------------ okienka

        /// <summary>Okno zlecen / kowala / szablonu / historii: pergamin "sheet" nad kamieniem ROT (standart_popup + canvas_gradient + rama Crafting.Frame.ROT),
        /// pod trescia; karty i ciemne pola list zostaja ciemne (napisy w nich jasne), reszta napisow - atrament.</summary>
        private static void FgPopup(Scr624Ctx c, string key, Widget pop)
        {
            // 624z: kamien okienek ROT to ImageWidget (BrushWidget) - jego obrazek siedzi w warstwie Default pedzla, nie w Widget.Sprite
            // (FgFindSprite go nie widzial: "brak kamien okienka", okienko w wygladzie gry, a tytul i tak dostawal atrament - ciemne na ciemnym)
            var sp = FgFindSpriteAny(c, pop, "StdAssets\\standart_popup");
            if (sp != null && sp.ParentWidget != null && !(sp.ParentWidget is ListPanel))
            {
                var par = sp.ParentWidget;
                int idx = par.GetChildIndex(sp);
                // za kamieniem, gradientem i rama ROT (sasiedzi bez tresci)
                while (idx + 1 < par.ChildCount)
                {
                    var nx = par.GetChild(idx + 1);
                    if (nx == null || Scr624Ctx.IsOurs(nx)) { idx++; continue; }
                    string sn = FgSprName(c, nx);
                    var nb = nx as BrushWidget;
                    string bn = nb != null ? Scr624Ctx.BaseName(c.GameBrush(nb)) : null;
                    if (sn == "StdAssets\\Popup\\canvas_gradient" || bn == "Crafting.Frame.ROT") idx++;
                    else break;
                }
                c.InsertBg(par, key, "sheet", c.Orig(sp, F624.ML), c.Orig(sp, F624.MT), c.Orig(sp, F624.MR), c.Orig(sp, F624.MB), 1f, idx + 1);
                // szara kamienna rama ROT (frame_9, odbarwiona) nad pergaminem - sznur pergaminu jest ramka
                for (int i = 0; i < par.ChildCount; i++)
                {
                    var fb = par.GetChild(i) as BrushWidget;
                    if (fb != null && Scr624Ctx.BaseName(c.GameBrush(fb)) == "Crafting.Frame.ROT") c.Put(fb, F624.Alpha, 0f);
                }
            }
            else
            {
                // bez pergaminu okienko zostaje CALE w wygladzie gry (atrament na ciemnym kamieniu bylby nieczytelny)
                c.Miss("kamien okienka " + (pop.Id ?? "-") + " (StdAssets\\standart_popup) - okienko jak w grze");
                return;
            }
            if (_fgB) FgPopB(c, key, pop);   // 299r3 (R2-44): karty skory z mosiezna ramka, studnie, przyciski B, napisy w 1 linii
            if (_fgB && pop.Id == "CraftingHeroPopup") FgHeroPopWidth(c, pop, sp);   // 299r4 (R3-63): okienko kowala szerokosci kart
            FgDecor(c, pop);
            FgInk(c, pop);
            if (_fgB) FgPopBAfter(c, pop);
        }

        /// <summary>Nazwa obrazka gry widzetu: zwykly widzet - Widget.Sprite (z zapisu), BrushWidget/ImageWidget - warstwa Default pedzla gry
        /// (atrybut Sprite w prefabie ImageWidget trafia do pedzla - BrushWidget.Sprite ukrywa Widget.Sprite).</summary>
        private static string FgSprName(Scr624Ctx c, Widget w)
        {
            if (w == null) return null;
            Sprite s;
            var bw = w as BrushWidget;
            if (bw != null)
            {
                var gb = c.GameBrush(bw);
                var st = gb != null ? gb.DefaultStyle : null;
                var l = st != null ? st.GetLayer("Default") : null;
                s = l != null ? l.Sprite : null;
            }
            else s = c.OrigSprite(w);
            return s != null ? s.Name : null;
        }

        /// <summary>Jak FgFindSprite, ale takze ImageWidget/BrushWidget (obrazek w pedzlu) - kamienie okienek ROT.</summary>
        private static Widget FgFindSpriteAny(Scr624Ctx c, Widget root, string sprite)
        {
            if (root == null) return null;
            var all = c.All(root);
            for (int i = 0; i < all.Count; i++) if (FgSprName(c, all[i]) == sprite) return all[i];
            return null;
        }

        /// <summary>Okno wyniku "Weapon Crafted!" (NewCraftedWeaponPopup ROT/gry; Done - FinalActionButtonWidget): lewa kolumna na pergaminie, wymagania
        /// i wyniki w kolorach znaczenia, podglad w ciemnym oknie z rama sznura, glownia od szerokiej strony.</summary>
        private static void FgResult(Scr624Ctx c, Widget pop)
        {
            var pp = c.FindById(pop, "PopupParent");
            if (pp == null) { c.Miss("PopupParent okna wyniku"); return; }
            if (!(pp is BrushWidget)) c.PutCol(pp, FgWell);   // czarne tlo okna -> ciemny braz (okno modelu)

            var left = FgFindSprite(c, pp, "StdAssets\\standart_popup");
            if (left != null && !(left is BrushWidget) && !(left is ListPanel))
            {
                c.InsertBg(left, "fg_res_left", "sheet", 10f, 14f, 4f, 10f, 1f, 0);
                var grad = FgFindSprite(c, left, "StdAssets\\Popup\\canvas_gradient");
                if (grad != null) c.Put(grad, F624.Alpha, 0f);
            }
            else c.Miss("lewa kolumna okna wyniku (StdAssets\\standart_popup)");
            var div = FgFindSprite(c, pp, "StdAssets\\Popup\\divider_vertical");
            if (div != null) c.Put(div, F624.Alpha, 0f);

            var tab = c.FindByType(pop, "ItemTableauWidget");
            var well = tab != null ? tab.ParentWidget : null;
            _fgWell = well;
            if (well != null && !(well is ListPanel))
            {
                var f1 = FgChildByBrush(c, well, "Frame1Brush");
                if (f1 != null) c.Put(f1, F624.Alpha, 0f);
                if (_fgB) FgBResultWell(c, pop, well);   // 299r3 (R2-45): gladkie tlo z winieta w ramie, pas akcji z Done
                else c.InsertBg(well, "fg_res_cord", "frame_cord", -12f, 6f, 6f, 6f, 1f, well.ChildCount);
                c.PutMember(tab, "InitialPanRotation", FgPan);   // nastepny przedmiot w oknie - szeroka strona glowni (ItemTableau.RefreshItemTableau)
            }
            var fr = FgChildByBrush(c, pp, "Crafting.Frame.ROT");
            if (fr != null) c.Put(fr, F624.Alpha, 0f);
            if (!(pp is ListPanel)) c.InsertBg(pp, "fg_res_frame", "frame_cord", -10f, -10f, -10f, -10f, 1f, pp.ChildCount);

            var done = c.FindById(pop, "FinalActionButtonWidget") as BrushWidget;
            if (done != null)
            {
                if (_fgB) FgBtn(c, done, "rod/main", "rod/main_h", "rod/main_p", "rod/main_p", "rod/main_d");
                else FgBtn(c, done, "btn_wax_green", "btn_wax_green", "btn_wax_green", "btn_wax_green", "btn_parch_disabled");
                FgInkWax(c, done);
            }

            var list = c.FindById(pop, "PropertyList");
            if (list != null) c.Rows("fg_res_rows", list, FgResRowStyle);
            FgDecor(c, pop);
            FgInk(c, pop);
        }

        private static void FgStyleResultRow(Scr624Ctx c, Widget row, int i)
        {
            FgInk(c, row);
            if (_fgB) FgBResultRow(c, row);   // 299r3 (R2-45): 24 j. od ramy, wszystkie 7 wartosci widoczne
        }
    }
    /// <summary>
    /// 299r3 - KUZNIA W STYLU B (usterki R2-44..R2-46; grafika "rod/" z tools/stylB/ekrany_rod.py, wspolna z ekranem rodu):
    ///  - okienka zlecen/kowala/szablonu/historii: karty ciemnej skory z mosiezna ramka (stan wybrany/najechany - jasniejsza nakladka), studnie list
    ///    ciemnej skory zamiast czarnego scrollable_field_9, Cancel mosiezny, Done mosiadz w zelazie (nieaktywny - ciemne zelazo), nazwy historii
    ///    w 1 linii z wielokropkiem, opisy zlecen 15 j. (etykieta i wartosc w 1 linii), tresc kart 8 j. dalej od brzegu, pomaranczowe kreski - mosiadz;
    ///  - okno wyniku: wiersze 24 j. od ramy, wartosci wszystkich 7 statystyk (gra gasi wartosc, gdy klatka przeskoczy okno zanikania - wymuszone 1),
    ///    kaskada szybciej (0,15 s na wiersz), podglad na gladkim tle z winieta w ramie, Done w pasie akcji wewnatrz okna nad podgladem;
    ///  - ekran: zakladki 10 j. od gory, arkusz prawego panelu 16 j. od gory i dolu, glowny przycisk caly nad krawedzia z napisem wybranej
    ///    zakladki (BK CRAFT: gra pisze REFINE), tabliczka surowcow i trudnosci 16 j. od krawedzi, pasek trudnosci i wytrzymalosci kowala matowa
    ///    zielen #3f6b2a, filtry poziomow - pola B, jasna zielen statusow na scenie (BK "PATTERN KNOWN") - ochra, lista zbroi BK 55 j. wyzej.
    /// Tylko styl B z grafika "rod/" (_fgB); zmiany z zapisem - wylaczenie wygladu przywraca gre.
    /// </summary>
    internal static partial class ScreenSkin624
    {
        private static bool _fgB;
        private static readonly Color FgOffB = Color.ConvertStringToColor("#A8987AFF");
        private static readonly Color FgMainTextB = Color.ConvertStringToColor("#F3E3B8FF");   // 299r4 (R3-10): napis przycisku glownego/wtornego B
        private static readonly Color FgMainOffB = Color.ConvertStringToColor("#B8A783FF");    // 299r5 (R4-62): nieaktywny na zelazie (r4 #8f826b - 2:1)
        private static readonly Color FgOchreB = Color.ConvertStringToColor("#D9B26AFF");      // 299r4 (R3-63): trudnosc zlecenia w zasiegu - ochra na skorze
        private static readonly Color FgWaxB = Color.ConvertStringToColor("#C8574AFF");        // poza zasiegiem - wosk
        private const float FgDiffMaxW = 0f;                                                   // 299r5 (R4-62): bez limitu - tabliczka obejmuje "Smithing: N" i "Difficulty: N" z 16 j. (r4b 200 j. cial napisy)
        private const float FgRpTop = 64f, FgRpBottom = 64f, FgActGap = 24f;                  // 299r4 (R3-62): prawy panel y 64-1016, przycisk 24 j. nad dolem
        private static readonly Color FgDiffB = Color.ConvertStringToColor("#A8833EFF");   // 299r5 (R4-62): pasek ochra (r4: matowa zielen wyszla seledynowa)
        private static readonly Color FgBrassLine = Color.ConvertStringToColor("#8A6A30FF");
        private static readonly HashSet<Widget> _fgDarkW = new HashSet<Widget>();
        private static readonly List<KeyValuePair<Widget, Widget>> _fgCards = new List<KeyValuePair<Widget, Widget>>();
        private static readonly List<Widget> _fgResRows = new List<Widget>();
        private static readonly List<ButtonWidget> _fgTabsB = new List<ButtonWidget>();
        private static readonly List<Widget> _fgPopTmp = new List<Widget>();
        private static int _fgSelB = -1;

        private static void FgBForget()
        {
            _fgDarkW.Clear(); _fgCards.Clear(); _fgResRows.Clear(); _fgTabsB.Clear(); _fgPopTmp.Clear(); _fgSpinSince.Clear(); _fgBars.Clear(); _fgBarLog = false;
            _fgSelB = -1;
            _rodTxt.Clear();   // recenzja 6: zapisy napisow kuzni (glowny przycisk, nazwy 1 linii) - nie trzymac widzetow zamknietego ekranu
        }

        /// <summary>Zakladki 10 j. od gory ekranu; lista zakladek do pilnowania zmiany (napis glownego przycisku).</summary>
        private static void FgBTabs(Scr624Ctx c, Widget cat)
        {
            c.Put(cat, F624.MT, c.Orig(cat, F624.MT) + 10f);
            _fgTabsB.Clear();
            _fgSelB = -1;
            for (int i = 0; i < _fgTabs.Count; i++) { _fgTabsB.Add(_fgTabs[i]); if (_fgTabs[i].IsSelected) _fgSelB = i; }
        }

        private static TextWidget FgFirstText(Widget w, int depth)
        {
            if (w == null || depth > 4) return null;
            for (int i = 0; i < w.ChildCount; i++)
            {
                var ch = w.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var t = ch as TextWidget;
                if (t != null) return t;
                t = FgFirstText(ch, depth + 1);
                if (t != null) return t;
            }
            return null;
        }

        /// <summary>Napis glownego przycisku = napis wybranej zakladki (BK: zakladka CRAFT zostawiala "REFINE" z trybu gry); pelny napis gry w zapisie.</summary>
        private static void FgBMainLabel(Scr624Ctx c, Widget main)
        {
            if (_fgSelB < 0 || _fgSelB >= _fgTabsB.Count) return;
            var tt = FgFirstText(_fgTabsB[_fgSelB], 0);
            var mt = FgFirstText(main, 0);
            if (tt == null || mt == null) return;
            string tab = RodFull(tt);
            if (string.IsNullOrEmpty(tab)) return;
            string full = RodFull(mt);
            // recenzja 2: podmiana TYLKO gdy napis gry to napis INNEJ (niewybranej) zakladki - BK: CRAFT z "REFINE" z trybu gry; inne napisy gry
            // (tryb zlecen, "Smelt" przy "Smelting" itd.) zostaja bez zmian
            bool stale = false;
            if (!string.Equals(full, tab, StringComparison.OrdinalIgnoreCase) && !FgSameWord(full, tab))
                for (int i = 0; i < _fgTabsB.Count && !stale; i++)
                {
                    if (i == _fgSelB) continue;
                    var ot = FgFirstText(_fgTabsB[i], 0);
                    if (ot != null && FgSameWord(full, RodFull(ot))) stale = true;
                }
            string ours = stale ? tab : full;
            if (ours != full || _rodTxt.ContainsKey(mt)) RodPut(c, mt, full, ours);
        }

        /// <summary>Ten sam rdzen slowa (pierwsze 5 liter bez wielkosci): "REFINE" ~ "Refining", "Smelt" ~ "Smelting".</summary>
        private static bool FgSameWord(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            a = a.Trim(); b = b.Trim();
            int n = Math.Min(5, Math.Min(a.Length, b.Length));
            if (n < 3) return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            return string.Compare(a, 0, b, 0, n, StringComparison.OrdinalIgnoreCase) == 0;
        }

        /// <summary>299r4 (R3-62): prawy panel - arkusz y 64-1016 (r3: 16-1064 - rzad filtrow poziomow u gory ekranu pod nakladkami, przycisk na
        /// krawedzi); kategorie (StretchToParent: filtry, lista czesci, wytapianie, oczyszczanie, zbroje BK) 16 j. pod gora arkusza, dol tyle samo
        /// wyzej co przycisk; rzad glownego przycisku 24 j. nad dolem arkusza (PositionYOffset 5 przycisku gry wliczony), napisy u dolu (BK "Hours
        /// spent", ostrzezenie zlecenia) razem z nim. Wartosci gry z zapisu.</summary>
        private static void FgBRight(Scr624Ctx c, Widget rp)
        {
            float lift = FgRpBottom + FgActGap;
            // 299r5 (R4-60): stopka = osobny pas: przycisk (50 j. + PositionYOffset 5) i nad nim pas napisow FgFootTxtH (BK "Hours spent",
            // ostrzezenie zlecenia ROT); tresc kategorii konczy sie FgListGap nad pasem napisow (r4: listy szly pod napis i pod REFINE/CRAFT)
            float footMB = lift + 5f + 50f + FgFootGap;
            float listMB = footMB + FgFootTxtH + FgListGap;
            for (int i = 0; i < rp.ChildCount; i++)
            {
                var ch = rp.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch) || ch.Id == "RightPanelBackground") continue;
                if (ch.Id == "MainActionListPanel") { c.Put(ch, F624.MB, c.Orig(ch, F624.MB) + lift + 5f); FgBBack(c, ch); continue; }
                if (ch.VerticalAlignment == VerticalAlignment.Bottom && ch.HeightSizePolicy != SizePolicy.StretchToParent)
                {
                    var tw = ch as TextWidget;
                    if (tw != null)
                    {
                        c.PutHP(tw, SizePolicy.Fixed);
                        c.Put(tw, F624.SH, FgFootTxtH);
                        c.Put(tw, F624.MB, footMB);
                        FgOneLine(c, tw, 22);
                    }
                    else c.Put(ch, F624.MB, c.Orig(ch, F624.MB) + lift);
                    continue;
                }
                if (ch.HeightSizePolicy == SizePolicy.StretchToParent)
                {
                    c.Put(ch, F624.MT, c.Orig(ch, F624.MT) + FgRpTop + FgCatTop);
                    c.Put(ch, F624.MB, c.Orig(ch, F624.MB) + listMB);
                    continue;
                }
                // 299r5 (R4-61): pasek filtrow ForgeView w trybie zbroi BK (Widget u gory RightPanel, wysokosc z tresci) - wewnatrz arkusza,
                // ta sama sciezka co filtry broni (16 j. pod gora arkusza; r4 - u gory ekranu pod nakladkami)
                if (ch.VerticalAlignment == VerticalAlignment.Top) c.Put(ch, F624.MT, c.Orig(ch, F624.MT) + FgRpTop + FgCatTop);
            }
            FgBInner(c, rp);
        }

        private const float FgFootTxtH = 30f, FgFootGap = 4f, FgListGap = 16f, FgCatTop = 12f, FgFadeH = 24f;

        /// <summary>299r5 (R4-59..R4-61): wnetrza kategorii prawego panelu (InnerPanel o STALEJ wysokosci 735-800 j. - nie sluchaly marginesow
        /// rodzica): od gory tresci do dolu kategorii, bez pustki u gory.
        ///  - bron (CraftingCategoryParent): gorny rzad (filtry poziomow w CraftingFilters gry, klasa broni z Pin stats, Orders / Free Build) na
        ///    swoim miejscu, siatka czesci tuz pod nim (r4: InnerPanel wysrodkowany w nizszej kategorii wjezdzal 120 j. na naglowek i zakladki);
        ///  - wytapianie, oczyszczanie: lista od gory kategorii (r4: 160-200 j. pustki), naglowek oczyszczania schowany;
        ///  - zbroje BK: lista 16 j. pod paskiem filtrow ForgeView ("All Armour");
        /// u dolu kazdej listy zanik 24 j. (fade_b). Z zapisem.</summary>
        private static void FgBInner(Scr624Ctx c, Widget rp)
        {
            float rpH = rp.SuggestedHeight > 1f ? rp.SuggestedHeight : 1080f;
            var cat = c.FindById(rp, "CraftingCategoryParent");
            if (cat != null && ReferenceEquals(cat.ParentWidget, rp))
            {
                float catH = rpH - cat.MarginTop - cat.MarginBottom;
                Widget top = null, inner = null;
                for (int i = 0; i < cat.ChildCount; i++)
                {
                    var ch = cat.GetChild(i);
                    if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                    if (top == null && ch is ListPanel) top = ch;
                    else if (ch.Id == "InnerPanel") inner = ch;
                }
                var det = top != null ? c.FindById(top, "CurrentCraftingDetails") : null;
                if (det != null && c.Orig(det, F624.MT) > 16f) c.Put(det, F624.MT, 14f);   // naglowek klasy broni blizej filtrow (gra 30)
                float topH = 150f;   // ROT: filtry 4+45, naglowek 14+32+4, zakladki 10+41
                bool measured = false;
                if (top != null && Geom624.Ok && top.IsVisible && Geom624.SizeY(top) > 1f && Geom624.SizeY(cat) > 1f)
                {
                    float m = (Geom624.PosY(top) + Geom624.SizeY(top) - Geom624.PosY(cat)) / Geom624.SizeY(cat) * catH;   // bez zaleznosci od skali UI
                    if (m > 60f && m < catH * 0.5f) { topH = m; measured = true; }
                }
                // 299r5b (recenzja): pomiar sie nie udal (pierwszy przeglad przed ukladem) - jeszcze jeden przeglad w nastepnej klatce zamiast
                // czekania 0,5 s z siatka na zapasowych 150 j.; najwyzej FgTopRetryMax razy na otwarcie
                if (!measured && top != null && _fgTopRetry < FgTopRetryMax) { _fgTopRetry++; c.Resweep = true; }
                if (inner != null) FgFitInner(c, inner, catH, (float)Math.Ceiling(topH) + 8f, "fg_fade_w");
            }
            FgFitCat(c, rp, rpH, "SmeltingCategoryParent", 4f, "fg_fade_s");
            var ri = FgFitCat(c, rp, rpH, "RefinementCategoryParent", 4f, "fg_fade_r");
            if (ri != null)
            {
                // naglowek oczyszczania (pusty pas 51 j., lista gry MarginTop 48) - lista od gory
                for (int i = 0; i < ri.ChildCount; i++)
                {
                    var ch = ri.GetChild(i);
                    if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                    if (ch is ListPanel) { if (Math.Abs(c.Orig(ch, F624.MT) - 48f) < 0.5f) c.Put(ch, F624.MT, 0f); continue; }
                    var hs = c.OrigSprite(ch);
                    if (hs != null && hs.Name == "Crafting\\refine_panel_header") c.PutVis(ch, false);
                }
            }
            // zbroje BK: 16 j. pod paskiem filtrow ForgeView (zmierzony); bez paska - 110 j. (BK 165, bez pustki 55 j. pod lista rozwijana)
            var ar = c.FindById(rp, "ArmorCraftingCategoryParent");
            if (ar != null)
            {
                float arTop = 110f;
                Widget bar = null;
                for (int i = 0; i < rp.ChildCount && bar == null; i++)
                {
                    var ch = rp.GetChild(i);
                    if (ch == null || Scr624Ctx.IsOurs(ch) || ch.Id == "RightPanelBackground" || ch.Id == "MainActionListPanel") continue;
                    if (ch.VerticalAlignment == VerticalAlignment.Top && ch.HeightSizePolicy == SizePolicy.CoverChildren && ch.IsVisible) bar = ch;
                }
                if (bar != null && Geom624.Ok && ar.IsVisible && Geom624.SizeY(bar) > 1f && Geom624.SizeY(ar) > 1f)
                {
                    // 299r5b (recenzja): proporcja do wysokosci kategorii w jednostkach (jak bron) - RightPanel ma DoNotUseCustomScaleAndChildren,
                    // wiec mnozenie przez CustomInverseScale (c.K) przesuwalo liste przy skali UI innej niz 100%
                    float arH = rpH - ar.MarginTop - ar.MarginBottom;
                    float b = (Geom624.PosY(bar) + Geom624.SizeY(bar) - Geom624.PosY(ar)) / Geom624.SizeY(ar) * arH;
                    if (b > 0f && b < arH * 0.5f) arTop = (float)Math.Ceiling(b) + 16f;
                }
                FgFitCat(c, rp, rpH, "ArmorCraftingCategoryParent", arTop, "fg_fade_a");
            }
        }

        /// <summary>Kategoria (StretchToParent w opakowaniu RightPanel): jej InnerPanel od top do dolu kategorii. Zwraca InnerPanel albo null.</summary>
        private static Widget FgFitCat(Scr624Ctx c, Widget rp, float rpH, string id, float top, string fade)
        {
            var cat = c.FindById(rp, id);
            if (cat == null) return null;
            float catH = rpH - cat.MarginTop - cat.MarginBottom;
            Widget wrap = cat;
            for (int g = 0; g < 4 && wrap.ParentWidget != null && !ReferenceEquals(wrap.ParentWidget, rp); g++) { wrap = wrap.ParentWidget; catH -= wrap.MarginTop + wrap.MarginBottom; }
            if (!ReferenceEquals(wrap.ParentWidget, rp)) return null;
            Widget inner = null;
            for (int i = 0; i < cat.ChildCount && inner == null; i++) { var ch = cat.GetChild(i); if (ch != null && ch.Id == "InnerPanel") inner = ch; }
            if (inner == null) return null;
            FgFitInner(c, inner, catH, top, fade);
            return inner;
        }

        private static void FgFitInner(Scr624Ctx c, Widget inner, float catH, float top, string fade)
        {
            float h = (float)Math.Floor(catH - top);
            if (h < 200f) return;   // nietypowy uklad - bez zmian
            c.PutVA(inner, VerticalAlignment.Top);
            c.Put(inner, F624.PY, 0f);
            c.Put(inner, F624.MT, top);
            c.Put(inner, F624.MB, 0f);
            c.Put(inner, F624.SH, h);
            // zanik u dolu listy (nad wierszami, bez myszy) - 12 j. od prawej (suwak)
            if (inner is ListPanel || c.A == null || c.A.Get("fade_b") == null) return;
            FgBottomStrip(c.InsertBg(inner, fade, "fade_b", 0f, 0f, 12f, 0f, 1f, inner.ChildCount), FgFadeH);
        }

        private static void FgBottomStrip(Widget f, float h)
        {
            if (f == null) return;
            if (f.HeightSizePolicy != SizePolicy.Fixed) f.HeightSizePolicy = SizePolicy.Fixed;
            if (f.SuggestedHeight != h) f.SuggestedHeight = h;
            if (f.VerticalAlignment != VerticalAlignment.Bottom) f.VerticalAlignment = VerticalAlignment.Bottom;
            if (!f.DoNotAcceptEvents) f.DoNotAcceptEvents = true;
        }

        /// <summary>299r5 (R4-62): przycisk powrotu (Crafting.Leave.Button - kamienny naroznik 136x69 ROT uciety na krawedzi ekranu) - przycisk
        /// wtorny B ze strzalka 64x50 j., 16 j. od ramy arkusza (rama 12 j.), dol w linii glownego przycisku.</summary>
        private static void FgBBack(Scr624Ctx c, Widget list)
        {
            if (c.A.Get("rod/back") == null) return;
            for (int i = 0; i < list.ChildCount; i++)
            {
                var b = list.GetChild(i) as ButtonWidget;
                if (b == null || Scr624Ctx.IsOurs(b) || Scr624Ctx.BaseName(c.GameBrush(b)) != "Crafting.Leave.Button") continue;
                FgBtn(c, b, "rod/back", "rod/back_h", "rod/back_p", "rod/back_p", "rod/back");
                c.Put(b, F624.SW, 64f);
                c.Put(b, F624.SH, 50f);
                c.Put(b, F624.MR, 28f);
                c.Put(b, F624.ML, 12f);
                c.Put(b, F624.PY, 5f);
            }
        }

        /// <summary>299r4 (R3-62): cele tabliczki Difficulty - panel trudnosci i kazdy widoczny napis w nim (etykiety "Smithing: N" i "Difficulty: N"
        /// wystaja poza panel) - tabliczka obejmuje tresc z 16 j. odstepu.</summary>
        private static void FgDiffTargets(Widget diff)
        {
            _fgTmp.Clear();
            _fgTmp.Add(diff);
            _fgTmp2.Clear();
            _fgTmp2.Add(diff);
            for (int i = 0; i < _fgTmp2.Count && i < 300; i++)
            {
                var w = _fgTmp2[i];
                for (int k = 0; k < w.ChildCount; k++)
                {
                    var ch = w.GetChild(k);
                    if (ch == null || Scr624Ctx.IsOurs(ch) || !ch.IsVisible) continue;
                    _fgTmp2.Add(ch);
                    var t = ch as TextWidget;
                    if (t != null && !string.IsNullOrEmpty(t.Text)) _fgTmp.Add(t);
                }
            }
            _fgTmp2.Clear();
        }

        private const string FgBarMax = "#A8833EFF";
        private static readonly List<Widget> _fgBars = new List<Widget>();
        private static bool _fgBarLog;
        private static Type _fgBarT;
        private static PropertyInfo _fgBarPi;
        private const int FgTopRetryMax = 2;
        private static int _fgTopRetry;

        private static bool FgGreenish(Color k) { return k.Green > k.Red + 0.25f && k.Green > k.Blue + 0.25f; }
        private static bool FgGreenishSoft(Color k) { return k.Green > k.Red + 0.12f && k.Green > k.Blue + 0.12f; }

        /// <summary>Pasek trudnosci: jaskrawa zielen (#00B900) -> matowa #3f6b2a, pomaranczowy blask szczytu przygaszony.</summary>
        private static void FgBDifficulty(Scr624Ctx c, Widget diff)
        {
            var all = c.All(diff);
            _fgPopTmp.Clear();
            for (int i = 0; i < all.Count; i++) _fgPopTmp.Add(all[i]);
            for (int i = 0; i < _fgPopTmp.Count; i++)
            {
                var w = _fgPopTmp[i];
                if (w is BrushWidget || Scr624Ctx.IsOurs(w)) continue;
                var sp = c.OrigSprite(w);
                if (sp == null) continue;
                if (sp.Name == "BlankWhiteSquare_9" && FgGreenishSoft(w.Color)) c.PutCol(w, FgDiffB);
                else if (sp.Name == "crafting_difficulty_top_9") c.Put(w, F624.Alpha, 0.5f);
                // recenzja 5 (R2-46): pasek w ramce kutego zelaza - loze rod/bar_well (otwor 6 j. od krawedzi = pole paska gry 40 j. od krawedzi
                // widzetu 108x507), zlota rama gry nad paskiem schowana
                else if (sp.Name == "Crafting\\progress_bar_bed") { c.PutSpr(w, null); c.InsertBg(w, "fg_diffbed", "rod/bar_well", 34f, 34f, 34f, 34f, 1f, 0); }
                else if (sp.Name == "Crafting\\progress_bar_frame") c.PutSpr(w, null);
            }
            _fgPopTmp.Clear();
        }

        /// <summary>Pasek wytrzymalosci kowala (FillBarVerticalClipTierColorsWidget) w kolorach matowych zamiast neonowej zieleni gry.</summary>
        private static void FgBStamina(Scr624Ctx c, Widget m)
        {
            var all = c.All(m);
            _fgPopTmp.Clear();
            for (int i = 0; i < all.Count; i++) if (Scr624Ctx.IsType(all[i].GetType(), "FillBarVerticalClipTierColorsWidget")) _fgPopTmp.Add(all[i]);
            for (int i = 0; i < _fgPopTmp.Count; i++)
            {
                var w = _fgPopTmp[i];
                // kolory progow to napisy (string) we wlasnosciach widzetu gry
                // 299r5 (R4-63): ochra (pelny) -> ochra ciemna -> wosk; gra przelicza kolor wypelnienia z tych napisow przy kazdym rysowaniu
                c.PutMember(w, "MaxedColor", FgBarMax);
                c.PutMember(w, "HighColor", "#97773AFF");
                c.PutMember(w, "MediumColor", "#8A5A1EFF");
                c.PutMember(w, "LowColor", "#8A1A14FF");
                if (!_fgBars.Contains(w)) _fgBars.Add(w);
            }
            _fgPopTmp.Clear();
        }

        /// <summary>Jasna zielen statusow na ciemnej scenie (BK "PATTERN KNOWN") -> ochra; napisy na pergaminie i w ciemnych kartach bez zmian.</summary>
        private static void FgBGreen(Scr624Ctx c, Widget m)
        {
            var all = c.All(m);
            _fgPopTmp.Clear();
            for (int i = 0; i < all.Count; i++) { var w = all[i]; if (w is TextWidget || w is RichTextWidget) _fgPopTmp.Add(w); }
            for (int i = 0; i < _fgPopTmp.Count; i++)
            {
                var w = (BrushWidget)_fgPopTmp[i];
                if (Scr624Ctx.IsOurs(w) || FgUnderDark(w, m)) continue;
                var rb = w.ReadOnlyBrush;
                if (rb == null || c.Ours(rb)) continue;
                bool green = false;
                foreach (var st in rb.Styles) if (st != null && Ink624.Lum(st.FontColor) > 0.3f && FgGreenishSoft(st.FontColor)) { green = true; break; }   // 299r4 (R3-63): "PATTERN KNOWN" #7fc06a nie przechodzil progu 0,25
                if (!green) continue;
                var b = c.Own(w);
                if (b == null) continue;
                foreach (var st in b.Styles) if (st != null && FgGreenishSoft(st.FontColor)) st.FontColor = FgOchreB;
            }
            _fgPopTmp.Clear();
        }

        /// <summary>BK zbroje: lista 55 j. wyzej (bez 150 j. pustki pod lista rozwijana "All Armour").</summary>
        private static void FgBArmor(Scr624Ctx c, Widget m)
        {
            var ar = c.FindById(m, "ArmorCraftingCategoryParent");
            var ip = ar != null ? c.FindById(ar, "InnerPanel") : null;
            if (ip != null && c.Orig(ip, F624.PY) > 120f && ip.VerticalAlignment != VerticalAlignment.Top) c.Put(ip, F624.PY, c.Orig(ip, F624.PY) - 55f);   // 299r5: zwykle juz FgBInner
        }

        // ------------------------------------------------------------ okienka B

        private static void FgPopB(Scr624Ctx c, string key, Widget pop)
        {
            var all = c.All(pop);
            _fgPopTmp.Clear();
            for (int i = 0; i < all.Count; i++) _fgPopTmp.Add(all[i]);
            int nWell = 0, nCard = 0, nFade = 0;   // recenzja 6: klucze wedlug kolejnosci (stala liczba wpisow tla), nie wedlug skrotu widzetu
            for (int i = 0; i < _fgPopTmp.Count; i++)
            {
                var w = _fgPopTmp[i];
                if (Scr624Ctx.IsOurs(w)) continue;
                var bw = w as BrushWidget;
                if (bw == null)
                {
                    if (w is ListPanel)
                    {
                        if (w.Id == "Content") { c.Put(w, F624.ML, c.Orig(w, F624.ML) + 8f); c.Put(w, F624.MR, c.Orig(w, F624.MR) + 8f); }
                        continue;
                    }
                    var sp = c.OrigSprite(w);
                    string sn = sp != null ? sp.Name : null;
                    if (w is ScrollablePanel) FgPopFade(c, key + "_fade" + (nFade++), (ScrollablePanel)w);   // 299r5 (R4-63): zanik u dolu listy
                    if (sn == "scrollable_field_9" || sn == "SPGeneral\\SPRecruitment\\portrait_cart")
                    {
                        _fgDarkW.Add(w);   // przed PutSpr: FgIsDark rozpoznawal studnie po sprite'cie
                        c.InsertBg(w, key + "_well" + (nWell++), "rod/well", 0f, 0f, 0f, 0f, 1f, 0);
                        c.PutSpr(w, null);
                    }
                    else if (sn == "scrollable_field_gradient_9") c.Put(w, F624.Alpha, 0f);
                    else if (sn == "BlankWhiteSquare_9" && w.Color.Red > 0.8f && w.Color.Green > 0.45f && w.Color.Green < 0.75f && w.Color.Blue < 0.3f) c.PutCol(w, FgBrassLine);
                    continue;
                }
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                switch (bn)
                {
                    case "Crafting.Order.Card":
                    case "Crafting.History.Tuple":
                        {
                            var b = c.Own(bw);
                            if (b != null) Scr624Ctx.HideLayers(b);
                            string k = key + "_card" + (nCard++);
                            c.InsertBg(w, k, "rod/card", 0f, 0f, 0f, 0f, 1f, 0);
                            var ov = c.InsertBg(w, k + "s", "rod/card_s", 0f, 0f, 0f, 0f, 1f, 1);
                            if (ov != null)
                            {
                                bool found = false;
                                for (int q = 0; q < _fgCards.Count; q++) if (ReferenceEquals(_fgCards[q].Key, w)) { found = true; if (!ReferenceEquals(_fgCards[q].Value, ov)) _fgCards[q] = new KeyValuePair<Widget, Widget>(w, ov); break; }
                                if (!found) _fgCards.Add(new KeyValuePair<Widget, Widget>(w, ov));
                                FgCardState(w, ov);
                            }
                            _fgDarkW.Add(w);
                        }
                        break;
                    case "ButtonBrush3":   // Cancel - 299r4 (R3-63): przycisk wtorny B (ciemna skora + mosiezny rant 2 j., jasny napis)
                        FgBtn(c, bw, "rod/sec", "rod/sec_h", "rod/sec_p", "rod/sec_p", "rod/sec_d");
                        _fgDarkW.Add(w);
                        break;
                    case "ButtonBrush1":   // Done - mosiadz w zelazie, napis jak na glownym przycisku
                        FgBtn(c, bw, "rod/main", "rod/main_h", "rod/main_p", "rod/main_p", "rod/main_d");
                        _fgDarkW.Add(w);
                        break;
                    case "Crafting.Order.Card.Property.Label":
                        // 299r4 (R3-63): etykieta + wartosc w 1 linii (czcionka 15 -> do 12 j., gdy nie miesci sie w karcie); perki kowala
                        // (lista CardStats, gra MarginTop 15) gesciej - pelna lista w karcie
                        FgOneLine(c, bw, 15);
                        if (w.ParentWidget != null && w.ParentWidget.Id == "CardStats" && c.Orig(w, F624.MT) > 4f) c.Put(w, F624.MT, 4f);
                        break;
                    case "Crafting.Order.Card.Header":
                    case "Crafting.Order.Card.Header.ROT":
                        if (!FgInCard(c, w)) { RodFont(c, bw, 20, null); break; }
                        {
                            // 299r4 (R3-63): w karcie - imie kowala / nazwa klasy 18 j. w 1 linii z wielokropkiem (bez dzielenia "PRZEMYSLA-W");
                            // naglowek "SMITHING PERKS" (gra 13 j., r3 podbijal do 20 - 2 linie) 14 j.
                            var gb0 = c.GameBrush(bw);
                            ChBSerif(c.Own(bw));   // 299r5 (R4-63): Pismo zamiast kroju GoT ROT
                            if (gb0 != null && gb0.FontSize > 0 && gb0.FontSize <= 16)
                            {
                                RodFont(c, bw, 14, null);
                                var th = w as TextWidget;
                                if (th != null && Geom624.Ok && w.IsVisible && Geom624.SizeX(w) > 1f) RodFit(c, th, Geom624.SizeX(w) * c.K - 8f);   // "NO SMITHING PERKS" w 1 linii
                                break;
                            }
                            RodFont(c, bw, 18, null);
                            var tw = w as TextWidget;
                            if (tw != null && Geom624.Ok && w.IsVisible)
                            {
                                float wu = Geom624.SizeX(w) * c.K;
                                if (wu > 40f) RodFit(c, tw, wu - 8f);
                            }
                        }
                        break;
                    case "Crafting.History.Tuple.Name.ROT":
                        ChBSerif(c.Own(bw));   // 299r5 (R4-63): kapitaliki Pismo (kroj GoT ROT: 'O' w kolku, szeroki)
                        RodFont(c, bw, 17, null);
                        if (w is TextWidget && Geom624.Ok && w.IsVisible)
                        {
                            // 299r4 (R3-63): nazwa do ikony szablonu (r3: szerokosc pola gry - ok. 10 znakow "BALANCED C..."), najwyzej 240 j.
                            var card = FgAncestorBrush(c, w, "Crafting.History.Tuple");
                            float wu = card != null && Geom624.SizeX(card) > 1f
                                ? (Geom624.PosX(card) + Geom624.SizeX(card) - Geom624.PosX(w)) * c.K - 56f
                                : Geom624.SizeX(w) * c.K - 8f;
                            wu = (float)Math.Floor(wu);   // 299r5 (R4-63): cala szerokosc do ikony (r4: najwyzej 240 j.)
                            if (wu > 60f)
                            {
                                c.PutWP(w, SizePolicy.Fixed);
                                c.Put(w, F624.SW, wu);
                                RodFit(c, (TextWidget)w, wu - 4f);
                            }
                        }
                        break;
                }
                // 299r4 (R3-63): trudnosc zlecenia (BoolBrushChanger: zielen/czerwien neonowa gry) - ochra w zasiegu kowala, wosk poza nim
                if ((w is RichTextWidget || w is TextWidget) && w.ParentWidget != null && Scr624Ctx.IsType(w.ParentWidget.GetType(), "BoolBrushChangerBrushWidget"))
                {
                    bool ok = true;
                    try { var pi = w.ParentWidget.GetType().GetProperty("BooleanCheck"); if (pi != null) ok = (bool)pi.GetValue(w.ParentWidget, null); } catch { }
                    RodFont(c, bw, 0, ok ? FgOchreB : FgWaxB);
                }
            }
            _fgPopTmp.Clear();
        }

        /// <summary>299r4 (R3-63): napis w 1 linii - czcionka size, a gdy tekst (bez znacznikow) szerszy niz pole - mniejsza, najmniej 12 j.
        /// Tylko pola o stalej szerokosci (StretchToParent/Fixed); pomiar po ukladzie.</summary>
        private static void FgOneLine(Scr624Ctx c, BrushWidget w, int size)
        {
            RodFont(c, w, size, null);
            if (w.WidthSizePolicy == SizePolicy.CoverChildren || !Geom624.Ok || !w.IsVisible || Geom624.SizeX(w) < 1f) return;
            var tw = w as TextWidget;
            var rw = w as RichTextWidget;
            string txt = tw != null ? tw.Text : rw != null ? rw.Text : null;
            if (string.IsNullOrEmpty(txt)) return;
            float avail = Geom624.SizeX(w) * c.K - 2f;
            float need = TextUnitsW624(w, txt);
            if (avail > 20f && need > avail)
            {
                int nf = (int)Math.Max(12f, Math.Floor(size * avail / need));
                if (nf < size) RodFont(c, w, nf, null);
                if (tw != null && size * avail / need < 12f) RodFit(c, tw, avail - 2f);   // 299r5 (R4-63): i tak za dlugi - wielokropek, nie druga linia
            }
        }

        private static bool FgInCard(Scr624Ctx c, Widget w)
        {
            for (var p = w.ParentWidget; p != null && p != c.Mark; p = p.ParentWidget)
            {
                if (Scr624Ctx.IsType(p.GetType(), "CardSelectionPopupButtonWidget")) return true;
                var pb = p as BrushWidget;
                if (pb != null && Scr624Ctx.BaseName(c.GameBrush(pb)) == "Crafting.Order.Card") return true;
            }
            return false;
        }

        private static Widget FgAncestorBrush(Scr624Ctx c, Widget w, string brush)
        {
            int n = 0;
            for (var p = w.ParentWidget; p != null && n < 8; p = p.ParentWidget, n++)
            {
                var pb = p as BrushWidget;
                if (pb != null && Scr624Ctx.BaseName(c.GameBrush(pb)) == brush) return p;
            }
            return null;
        }

        /// <summary>Po atramencie okienka: napisy Done (ButtonBrush1) jak na glownym przycisku.</summary>
        private static void FgPopBAfter(Scr624Ctx c, Widget pop)
        {
            var all = c.All(pop);
            _fgPopTmp.Clear();
            for (int i = 0; i < all.Count; i++) { var bw = all[i] as BrushWidget; string bn = bw != null ? Scr624Ctx.BaseName(c.GameBrush(bw)) : null; if (bn == "ButtonBrush1" || bn == "ButtonBrush3") _fgPopTmp.Add(bw); }   // 299r4: Cancel tez jasny
            for (int i = 0; i < _fgPopTmp.Count; i++) FgInkWax(c, _fgPopTmp[i]);
            _fgPopTmp.Clear();
        }

        private static void FgCardState(Widget card, Widget ov)
        {
            var b = card as ButtonWidget;
            bool on = (b != null && b.IsSelected) || card.IsHovered || card.CurrentState == "Pressed";
            if (ov.IsVisible != on) ov.IsVisible = on;
        }

        /// <summary>Okno wyniku: tlo podgladu (gladki gradient z winieta w ramie) pod modelem, pas akcji u dolu okna podgladu, Done na srodku pasa.</summary>
        private static void FgBResultWell(Scr624Ctx c, Widget pop, Widget well)
        {
            c.InsertBg(well, "fg_res_view", "rod/view", -12f, 6f, 6f, 6f, 1f, 0);
            var done = c.FindById(pop, "FinalActionButtonWidget");
            var holder = done != null ? done.ParentWidget : null;
            float h = holder != null && holder.SuggestedHeight > 1f ? holder.SuggestedHeight : 82f;
            // 299r4 (R3-63): pas akcji (min. 64 j.) POD podgladem - model broni konczy sie nad pasem (r3: Done lezal na glowni)
            float bandH = (float)Math.Ceiling(Math.Max(64f, h + 26f));
            var band = c.InsertBg(well, "fg_res_band", c.A.Get("rod/act_band") != null ? "rod/act_band" : "rod/well", 6f, 0f, 6f, 6f, 1f, 1);   // 299r5 (R4-62): pas widoczny
            if (band != null)
            {
                if (band.HeightSizePolicy != SizePolicy.Fixed) band.HeightSizePolicy = SizePolicy.Fixed;
                if (band.SuggestedHeight != bandH) band.SuggestedHeight = bandH;
                if (band.VerticalAlignment != VerticalAlignment.Bottom) band.VerticalAlignment = VerticalAlignment.Bottom;
            }
            var tab = c.FindByType(well, "ItemTableauWidget");
            if (tab != null)
            {
                if (tab.HeightSizePolicy == SizePolicy.StretchToParent) c.Put(tab, F624.MB, c.Orig(tab, F624.MB) + bandH + 6f);
                else c.Put(tab, F624.PY, c.Orig(tab, F624.PY) - (float)Math.Round((bandH + 6f) * 0.5f));
            }
            if (holder == null || holder is ListPanel) return;
            // w pasie akcji: dol przycisku 13 j. nad dolem okna (gra: 19 j. pod oknem)
            c.Put(holder, F624.PY, c.Orig(holder, F624.PY) - h - 13f);
            if (Geom624.Ok && c.IntroDone && Geom624.SizeX(well) > 1f && Geom624.SizeX(holder) > 1f)
            {
                float k = c.K;
                float wc = Geom624.PosX(well) + Geom624.SizeX(well) * 0.5f, hc = Geom624.PosX(holder) + Geom624.SizeX(holder) * 0.5f;
                float px = (float)Math.Round(holder.PositionXOffset + (wc - hc) * k);
                if (Math.Abs(px - holder.PositionXOffset) > 1f) c.Put(holder, F624.PX, px);
            }
        }

        /// <summary>299r4 (R3-63) / 299r4b (recenzja): kolo ladowania BK (Standard.CircleLoadingWidget "LoadingIconWidget" w podgladzie zbroi)
        /// krecilo sie na scenie bez konca. r4 chowal je na stale (alfa 0) - gracz nie widzial ladowania. Teraz widoczne, dopoki w tym samym
        /// podgladzie (rodzic kola) nie ma gotowej tekstury modelu (TextureWidget z tekstura), a najdluzej FgSpinMaxMs od pojawienia sie
        /// (zawieszone kolo BK - po tym czasie schowane). Alfa z zapisem; widocznosc dalej w rekach gry.</summary>
        private static void FgBSpinner(Scr624Ctx c, Widget m)
        {
            var all = c.All(m);
            _fgPopTmp.Clear();
            for (int i = 0; i < all.Count; i++) if (all[i].Id == "LoadingIconWidget" && !Scr624Ctx.IsOurs(all[i])) _fgPopTmp.Add(all[i]);
            int now = Environment.TickCount;
            for (int i = 0; i < _fgPopTmp.Count; i++)
            {
                var sp = _fgPopTmp[i];
                if (!sp.IsVisible) { _fgSpinSince.Remove(sp); continue; }
                int t0;
                if (!_fgSpinSince.TryGetValue(sp, out t0)) { t0 = now; _fgSpinSince[sp] = t0; }
                bool done = FgModelReady(sp.ParentWidget) || unchecked(now - t0) >= FgSpinMaxMs;
                c.Put(sp, F624.Alpha, done ? 0f : c.Orig(sp, F624.Alpha));
            }
            _fgPopTmp.Clear();
        }

        private const int FgSpinMaxMs = 2000;   // 299r5 (R4-61): r4 4 s - na zdjeciu zbroi kolo dalej sie krecilo
        private static readonly Dictionary<Widget, int> _fgSpinSince = new Dictionary<Widget, int>();
        private static PropertyInfo _fgPTex;
        private static FieldInfo _fgFTex;
        private static bool _fgTexRefl;

        /// <summary>Gotowy model w podgladzie: TextureWidget (tableau przedmiotu/postaci) pod tym samym rodzicem z niepusta tekstura (wlasnosc
        /// Texture z refleksji, raz). Brak wlasnosci - false (wtedy decyduje limit czasu).</summary>
        private static bool FgModelReady(Widget p)
        {
            if (p == null) return false;
            // 299r5 (R4-61): kolo BK jest DZIECKIEM ImageIdentifierWidget (TextureWidget) - gotowa tekstura samego rodzica tez konczy ladowanie
            var self = p as TextureWidget;
            if (self != null && FgTexOf(self) != null) return true;
            for (int i = 0; i < p.ChildCount; i++)
            {
                var ch = p.GetChild(i) as TextureWidget;
                if (ch == null || !ch.IsVisible) continue;
                if (FgTexOf(ch) != null) return true;
            }
            return false;
        }

        private static object FgTexOf(TextureWidget ch)
        {
            if (!_fgTexRefl)
            {
                _fgTexRefl = true;
                const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                try { _fgPTex = typeof(TextureWidget).GetProperty("Texture", F); } catch { _fgPTex = null; }
                if (_fgPTex == null) try { _fgFTex = typeof(TextureWidget).GetField("_texture", F); } catch { _fgFTex = null; }
            }
            try { return _fgPTex != null ? _fgPTex.GetValue(ch, null) : _fgFTex != null ? _fgFTex.GetValue(ch) : null; }
            catch { return null; }
        }

        // 299r4b (recenzja): drzewcowe (Spear, Polearm, Glaive, Halberd, Bardiche, Voulge, Lance) - TwoHandedPolearm gry, Pike tylko pika;
        // Mace dwureczny - TwoHandedMace (dopasowanie nizej). Obrazki gry: Crafting\WeaponTypes\* w SandBoxSpriteData.
        private static readonly string[] FgIconKeys = { "Knife", "Javelin", "ThrowingAxe", "Throwing", "Dagger", "Mace", "Pike", "Spear", "Polearm", "Glaive", "Halberd", "Bardiche", "Voulge", "Lance", "Axe", "Sword" };
        private static readonly string[] FgIconSprites = { "ThrowingKnife", "Javelin", "ThrowingAxe", "ThrowingAxe", "Dagger", "Mace", "Pike", "TwoHandedPolearm", "TwoHandedPolearm", "TwoHandedPolearm", "TwoHandedPolearm", "TwoHandedPolearm", "TwoHandedPolearm", "TwoHandedPolearm", "OneHandedAxe", "OneHandedSword" };

        /// <summary>299r4 (R3-63): klasa broni bez obrazka "Crafting\WeaponTypes\{WeaponType}" (ROT Throwing Axe, Off-hand/Main-hand Sword Duel
        /// Wield) - karta szablonu byla pusta; obrazek najblizszej klasy gry wedlug nazwy (z zapisem; gra ustawia obrazek tylko przy zmianie klasy).</summary>
        private static void FgIconFallback(Scr624Ctx c, Widget w)
        {
            if (w.Sprite != null || w.Context == null || w.Context.SpriteData == null) return;
            string wt = null;
            try { var pi = w.GetType().GetProperty("WeaponType"); wt = pi != null ? pi.GetValue(w, null) as string : null; } catch { }
            if (string.IsNullOrEmpty(wt)) return;
            string pick = "OneHandedSword";
            for (int i = 0; i < FgIconKeys.Length; i++) if (wt.IndexOf(FgIconKeys[i], StringComparison.OrdinalIgnoreCase) >= 0) { pick = FgIconSprites[i]; break; }
            if (pick == "OneHandedAxe" && wt.IndexOf("TwoHanded", StringComparison.OrdinalIgnoreCase) >= 0) pick = "TwoHandedAxe";
            if (pick == "OneHandedSword" && wt.IndexOf("TwoHanded", StringComparison.OrdinalIgnoreCase) >= 0) pick = "TwoHandedSword";
            if (pick == "Mace" && wt.IndexOf("TwoHanded", StringComparison.OrdinalIgnoreCase) >= 0) pick = "TwoHandedMace";
            Sprite s = null;
            try { s = w.Context.SpriteData.GetSprite("Crafting\\WeaponTypes\\" + pick) ?? w.Context.SpriteData.GetSprite("Crafting\\WeaponTypes\\OneHandedSword"); } catch { s = null; }
            if (s != null) c.PutSpr(w, s);
        }

        /// <summary>299r4 (R3-63): okienko wyboru kowala (gra 1370 j. na 2 karty - pusta polowa) - szerokosc wedlug liczby kart (karta 196 + 10 j.,
        /// marginesy listy 2 x 49 j., rama 35 j.), najmniej 600 j., nigdy szerzej niz w grze. Z zapisem.</summary>
        private static void FgHeroPopWidth(Scr624Ctx c, Widget pop, Widget stone)
        {
            // 299r5 (R4-63): szerokosc = karty + 2 x 24 j. + obramowanie okienka (z pomiaru: okno - studnia listy), karty wysrodkowane;
            // nie wezej niz tytul + 2 x 24 j. (r4: najmniej 600 j. - przy 2 kartach 70 j. pustki po prawej). Z zapisem; nigdy szerzej niz w grze.
            var box = stone != null && stone.ParentWidget != null ? stone.ParentWidget.ParentWidget : null;
            if (box == null || box.WidthSizePolicy != SizePolicy.Fixed || ReferenceEquals(box, pop)) return;
            var all = c.All(pop);
            Widget first = null, last = null, scroll = null;
            TextWidget title = null;
            int n = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var w = all[i];
                if (Scr624Ctx.IsType(w.GetType(), "CardSelectionPopupButtonWidget")) { if (first == null) first = w; last = w; n++; }
                else if (scroll == null && w is ScrollablePanel) scroll = w;
                else if (title == null && w is TextWidget && !Scr624Ctx.IsOurs(w))
                {
                    var tb = c.GameBrush((TextWidget)w);
                    if (tb != null && Scr624Ctx.BaseName(tb) == "Crafting.Popup.Title.Text") title = (TextWidget)w;
                }
            }
            if (n <= 0) return;
            float w0 = c.Orig(box, F624.SW);
            float k = c.K;
            float want;
            if (Geom624.Ok && scroll != null && first != null && Geom624.SizeX(first) > 1f && Geom624.SizeX(scroll) > 1f && Geom624.SizeX(box) > 1f)
            {
                float cards = (Geom624.PosX(last) + Geom624.SizeX(last) - Geom624.PosX(first)) * k;
                float frame = (Geom624.SizeX(box) - Geom624.SizeX(scroll)) * k;
                want = cards + 48f + frame;
                if (title != null) want = Math.Max(want, TextUnitsW624(title, title.Text) + 48f + frame);
                var row = first.ParentWidget;
                if (row != null && row.WidthSizePolicy == SizePolicy.CoverChildren) c.PutHA(row, HorizontalAlignment.Center);
            }
            else want = Math.Max(600f, n * 206f + 2f * 49f + 35f + 8f);   // przed ukladem: wartosc r4
            c.Put(box, F624.SW, (float)Math.Ceiling(Math.Min(w0, want)));
        }

        /// <summary>299r5 (R4-63): zanik 24 j. u dolu pionowej listy okienka (historia, zlecenia) w kolorze studni - ostatni wiersz nie ucina sie
        /// twardo. Dziecko ScrollablePanel (rysowane po liscie), bez myszy; listy poziome (karty kowali) bez zaniku.</summary>
        private static void FgPopFade(Scr624Ctx c, string key, ScrollablePanel sp)
        {
            if (sp.VerticalScrollbar == null || c.A.Get("rod/fade_dark") == null) return;
            FgBottomStrip(c.InsertBg(sp, key, "rod/fade_dark", 0f, 0f, 10f, 0f, 1f, sp.ChildCount), FgFadeH);
        }

        /// <summary>299r5 (R4-62): czarne pola na scenie (Crafting\left_field_canvas - wytapianie/oczyszczanie/zbroje BK: "Select an item to refine",
        /// podglad zbroi) - tabliczka B (karta ciemnej skory w mosieznej ramce), kreski gry (left_field_frame) schowane. Napisy zostaja jasne
        /// (pole na liscie ciemnych FgDarkSprites). Z zapisem.</summary>
        private static void FgBLeftFields(Scr624Ctx c, Widget m)
        {
            var card = c.A.Get("rod/card");
            if (card == null) return;
            var all = c.All(m);
            _fgPopTmp.Clear();
            for (int i = 0; i < all.Count; i++) { var w = all[i]; if (!(w is BrushWidget) && !Scr624Ctx.IsOurs(w)) _fgPopTmp.Add(w); }
            for (int i = 0; i < _fgPopTmp.Count; i++)
            {
                var w = _fgPopTmp[i];
                var sp = c.OrigSprite(w);
                if (sp == null) continue;
                if (sp.Name == "Crafting\\left_field_canvas") { _fgDarkW.Add(w); c.PutSpr(w, card); c.PutCol(w, Color.White); }
                else if (sp.Name == "Crafting\\left_field_frame") c.Put(w, F624.Alpha, 0f);
            }
            _fgPopTmp.Clear();
        }

        private static FieldInfo _fgFTotal;
        private static PropertyInfo _fgPVal, _fgPChg, _fgPFade, _fgPOff, _fgPCnt;
        private static bool _fgRefl;

        /// <summary>Wiersz wyniku: 24 j. od ramy pergaminu (ML 54, MR 40), kaskada wartosci 0,15 s na wiersz; wiersz pilnowany w FgBTick.</summary>
        private static void FgBResultRow(Scr624Ctx c, Widget row)
        {
            if (!Scr624Ctx.IsType(row.GetType(), "CraftedWeaponDesignResultListPanel")) return;
            c.Put(row, F624.ML, 54f);
            c.Put(row, F624.MR, 40f);
            c.PutMember(row, "FadeInTimeIndexOffset", 0.15f);
            if (!_fgResRows.Contains(row)) _fgResRows.Add(row);
        }

        /// <summary>Gra (CraftedWeaponDesignResultListPanel.OnLateUpdate) ustawia alfe wartosci tylko w oknie zanikania [start, start+FadeInTime] i nigdy
        /// na 1 - klatka dluzsza niz okno (przeglad, wczytanie modelu) zostawiala wartosc niewidoczna (zdjecie -wynik-uklad: brak od Swing Speed).
        /// Po czasie zanikania alfa wymuszona na 1.</summary>
        private static void FgBFade(Widget r)
        {
            if (!_fgRefl)
            {
                _fgRefl = true;
                var t = r.GetType();
                const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                _fgFTotal = t.GetField("_totalTime", F);
                _fgPVal = t.GetProperty("ValueTextWidget", F); _fgPChg = t.GetProperty("ChangeValueTextWidget", F);
                _fgPFade = t.GetProperty("FadeInTime", F); _fgPOff = t.GetProperty("FadeInTimeIndexOffset", F); _fgPCnt = t.GetProperty("CounterStartTime", F);
            }
            if (_fgFTotal == null || _fgPVal == null || _fgPFade == null || _fgPOff == null) return;
            try
            {
                float tt = (float)_fgFTotal.GetValue(r), fade = (float)_fgPFade.GetValue(r, null), off = (float)_fgPOff.GetValue(r, null);
                float start = r.GetSiblingIndex() * off;
                var v = _fgPVal.GetValue(r, null) as Widget;
                if (v != null && tt > start + fade + 0.05f && v.AlphaFactor < 0.999f) v.SetGlobalAlphaRecursively(1f);
                var ch = _fgPChg != null ? _fgPChg.GetValue(r, null) as Widget : null;
                float cnt = _fgPCnt != null ? (float)_fgPCnt.GetValue(r, null) : fade;
                if (ch != null && ch.IsVisible && tt > start + Math.Max(cnt, fade) + fade + 0.05f && ch.AlphaFactor < 0.999f) ch.SetGlobalAlphaRecursively(1f);
            }
            catch { }
        }

        private static void FgBTick(Scr624Ctx c)
        {
            for (int i = _fgCards.Count - 1; i >= 0; i--)
            {
                var kv = _fgCards[i];
                if (kv.Key == null || kv.Value == null || kv.Key.ParentWidget == null || kv.Value.ParentWidget == null) { _fgCards.RemoveAt(i); continue; }   // recenzja 6
                FgCardState(kv.Key, kv.Value);
            }
            for (int i = _fgResRows.Count - 1; i >= 0; i--)
            {
                var r = _fgResRows[i];
                if (r == null || r.ParentWidget == null) { _fgResRows.RemoveAt(i); continue; }
                if (r.IsVisible) FgBFade(r);
            }
            // 299r5 (R4-63): paski wytrzymalosci - gra (albo okienko kowala zbudowane od nowa) wrocila do zieleni: przeglad (log raz)
            for (int i = _fgBars.Count - 1; i >= 0; i--)
            {
                var bw = _fgBars[i];
                if (bw == null || bw.ParentWidget == null) { _fgBars.RemoveAt(i); continue; }
                string mc = null;
                try
                {
                    var bt = bw.GetType();
                    if (!ReferenceEquals(bt, _fgBarT)) { _fgBarT = bt; _fgBarPi = bt.GetProperty("MaxedColor"); }   // 299r5b: PropertyInfo zapamietany
                    mc = _fgBarPi != null ? _fgBarPi.GetValue(bw, null) as string : null;
                }
                catch { mc = null; }
                if (mc != null && mc != FgBarMax)
                {
                    c.Resweep = true;
                    if (!_fgBarLog) { _fgBarLog = true; Log.Info(P + "kuznia: pasek wytrzymalosci wrocil do koloru gry (" + mc + ") - przeglad (R4-63)."); }
                    break;
                }
            }
            // zmiana zakladki bez przegladu: napis glownego przycisku od razu
            int sel = -1;
            for (int i = 0; i < _fgTabsB.Count; i++) if (_fgTabsB[i] != null && _fgTabsB[i].IsSelected) { sel = i; break; }
            if (sel != _fgSelB && _fgSelB != -1) c.Resweep = true;
        }
    }
}
