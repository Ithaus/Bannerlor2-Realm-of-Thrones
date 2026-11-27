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
    /// 624 - EKRAN RODU (plan 624 pkt 3.4; GauntletClanScreen / NavalGauntletClanScreen, korzen ClanScreenWidget) w stylu 623: len 0,85 na calym ekranie,
    /// pas arrasu w TopPanel (zamiast top_header, jedzie z animacja panelu), nazwa rodu na kartuszu, lider w ramce ze sznura, zakladki gry i BK (Court,
    /// Demesne) jako proporce (wybrana czerwienia), renoma - sznur i czerwony lak; Finance przeniesiony do prawej kolumny pod pasem (Right/Top, 210 j.
    /// od gory, MarginRight 24, szer. 300) na pergaminie z palety (dochod zielenia, wydatki czerwienia, monety drzeworytem); listy Frame1Brush (Members,
    /// Parties Naval, Fiefs, Other, BK Court) - ramka gry schowana (wlasny klon pedzla w BrushListPanel._clonedBrush), pod spodem nasz pergamin "sheet"
    /// jako dziecko najblizszego zwyklego widzetu nad lista (rodzic listy to ListPanel - tlo-rodzenstwo niedozwolone), polozenie i rozmiar kopiowane
    /// co klatke z prostokata listy (animacja wysuwania); ML list 24 (po animacji wejscia); wiersze (Clan.Item.Tuple, LeftTupleLocked, Finance.LeftTuple)
    /// row_* z naprzemiennym row_alt, naglowki sortowania sort_bar, zwijacze Family/Companions/... - sznur section_rule; panele szczegolow (MR 290 w grze:
    /// Members, Fiefs, Other-warsztat, Naval Parties; Other-zwolennicy/zaulki 650 j.) - MarginRight 336 (miejsce na Finance) i karta "sheet", tekst
    /// atramentem (InkPass; przyciski i listy rozwijane zostaja jasne na swoim tle). Model 3D, cien portretu, herb, ikony umiejetnosci i cech bez zmian.
    /// Rozszerzenia BK (Court, Demesne, Estates, BkSetCaravanOrdersButton), RC (Houses), Naval, ALA nietkniete - szukanie po Id/typie/pedzlu, nie po
    /// pozycji; BK Demesne (bez Frame1Brush) zostaje na lnie w kolorach gry. Zmiana zakladki (stan przyciskow zakladek albo widocznosc zakladek dolnej
    /// polowy) - przeglad od razu. Off/koniec/potkniecia: zapisy bazy z powrotem, listy odswiezaja pedzel (OnBrushChanged).
    /// </summary>
    internal static partial class ScreenSkin624
    {
        // ------------------------------------------------------------ stan ekranu (czyszczony w ForgetClan624)
        private const int ClanMaxFollow = 16, ClanMaxTabs = 12;
        private static readonly Widget[] _clanFollowBg = new Widget[ClanMaxFollow];
        private static readonly Widget[] _clanFollowList = new Widget[ClanMaxFollow];
        private static readonly Widget[] _clanFollowHost = new Widget[ClanMaxFollow];
        private static int _clanFollowN;
        private static readonly BrushListPanel[] _clanLists = new BrushListPanel[ClanMaxFollow];
        private static int _clanListsN;
        private static readonly ButtonWidget[] _clanTabs = new ButtonWidget[ClanMaxTabs];
        private static int _clanTabsN, _clanTabMask = -1, _clanLowerMask = -1;
        private static Widget _clanLower;
        private static readonly Dictionary<Brush, int> _clanPlated = new Dictionary<Brush, int>();

        // listy robocze przegladu (bez alokacji co przeglad)
        private static readonly List<Widget> _clanW = new List<Widget>();
        private static readonly List<Widget> _clanTuples = new List<Widget>();
        private static readonly List<Widget> _clanFrames = new List<Widget>();
        private static readonly List<Widget> _clanSorts = new List<Widget>();
        private static readonly List<Widget> _clanToggles = new List<Widget>();
        private static readonly List<Widget> _clanIndicators = new List<Widget>();
        private static readonly List<Widget> _clanHeaders = new List<Widget>();
        private static readonly List<Widget> _clanDividers = new List<Widget>();
        private static readonly List<Widget> _clanDetails = new List<Widget>();
        private static readonly List<Widget> _clanRowLists = new List<Widget>();
        private static readonly List<Widget> _clanCreate = new List<Widget>();
        private const int ClanMaxNameTexts = 4;
        private static readonly BrushWidget[] _clanNameTexts = new BrushWidget[ClanMaxNameTexts];
        private static int _clanNameTextsN;
        private static bool _clanCloseLogged;

        private static readonly string[] ClanKeys = ClanMakeKeys("clan_", 32);
        private static readonly Func<Widget, bool> _clanInkExcept = ClanInkExcept;
        private static readonly Action<Scr624Ctx, Widget, int> _clanStyleRow = ClanStyleRow;

        private static string[] ClanMakeKeys(string p, int n)
        {
            var a = new string[n];
            for (int i = 0; i < n; i++) a[i] = p + i;
            return a;
        }

        private const float ClanListLeft = 24f;      // lewa krawedz list (po animacji)
        private const float ClanDetailRight = 336f;  // panele szczegolow: miejsce na kolumne Finance (24 + 300 + 12)
        private const float ClanFinanceTop = 210f, ClanFinanceRight = 24f, ClanFinanceWidth = 300f;
        private const float ClanListPad = 8f;

        // ------------------------------------------------------------ wyglad

        static partial void ApplyClan624(Scr624Ctx c)
        {
            var a = c.A;
            var root = c.Mark;   // ClanScreenWidget
            if (a == null || root == null) return;

            // 1. tlo ekranu: len 0,85 zaraz po Standard.Background gry (scena dymu/czastek zostaje pod lnem)
            int bgIdx = 0;
            for (int i = 0; i < root.ChildCount; i++)
            {
                var ch = root.GetChild(i);
                if (ch != null && Scr624Ctx.IsType(ch.GetType(), "ScreenBackgroundBrushWidget")) { bgIdx = i + 1; break; }
            }
            c.InsertBg(root, "linen", "screen_linen", 0f, 0f, 0f, 0f, c.LinenAlpha(0.85f), bgIdx);   // 299: styl B - 1,0

            // 2. gora: arras, kartusz, lider, zakladki, renoma
            var top = c.FindById(root, "TopPanel");
            if (top != null) ClanTop(c, top);
            else c.Miss("TopPanel");

            // 299r4b (recenzja R3-59): dolna polowa szukana PRZED Finance - r4 wolal ClanFinance, zanim _clanLower byl znany (pierwszy przeglad
            // po otwarciu i po kazdym Forget): bez wysokosci, pozycji i kolejnosci rysowania az do nastepnego przegladu. Teraz Finance budowany
            // zawsze z biezaca dolna polowa, niezaleznie od kolejnosci odswiezenia.
            var lower = ClanFindLower(c, root);
            if (lower != null) _clanLower = lower;

            // 3. Finance
            var fin = c.FindById(root, "FinancePanelWidget");
            if (fin != null) ClanFinance(c, fin);
            else c.Miss("FinancePanelWidget");

            // 4. dolna polowa: listy, wiersze, szczegoly
            if (lower != null) ClanLower(c, lower);
            else c.Miss("Lower Half (rodzic ClanMembersWidget)");
        }

        private static readonly string[] ClanLowerIds = { "ClanMembersWidget", "ClanPartiesWidget", "ClanFiefsWidget", "ClanIncomeWidget" };
        private static bool _clanLowerShapeLogged;

        /// <summary>624z: "Lower Half" (zwykly widzet z ClanMembers/ClanParties/ClanFiefs/ClanIncome). Autotest 623z2: Id ClanMembersWidget w drzewie
        /// NIE znalezione ("brak Lower Half") - cala dolna polowa zostala w kolorach gry (ciemne listy, zapisy 49). Najpierw rodzic ktoregokolwiek z
        /// czterech Id zakladek, potem po ukladzie: dziecko korzenia (do 2 poziomow), zwykly Widget, MarginTop gry 188, rozciagniety, min. 3 dzieci.</summary>
        private static Widget ClanFindLower(Scr624Ctx c, Widget root)
        {
            // recenzja 624z: znaleziona juz dolna polowa (nadal w drzewie) - bez szukania od nowa; FindById nie zapamietuje braku, wiec bez tego
            // 4 nieudane FindChild(id, true) (lista calego drzewa) co przeglad 0,5 s, gdy Id zakladek nie ma
            if (_clanLower != null && c.Alive(_clanLower)) return _clanLower;
            for (int i = 0; i < ClanLowerIds.Length; i++)
            {
                var w = c.FindById(root, ClanLowerIds[i]);
                if (w != null && w.ParentWidget != null) return w.ParentWidget;
            }
            for (int i = 0; i < root.ChildCount; i++)
            {
                var ch = root.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var hit = ClanLowerShape(c, ch);
                for (int k = 0; hit == null && k < ch.ChildCount; k++) { var g = ch.GetChild(k); if (g != null && !Scr624Ctx.IsOurs(g)) hit = ClanLowerShape(c, g); }
                if (hit == null) continue;
                if (!_clanLowerShapeLogged)
                {
                    _clanLowerShapeLogged = true;
                    Log.Info(P + "rod: Lower Half znaleziony po ukladzie (MarginTop 188, dzieci " + hit.ChildCount + ") - Id zakladek (ClanMembersWidget...) nie ma w drzewie; miejsce nad paskiem daje RoomClan624 (624y-rod).");
                }
                return hit;
            }
            return null;
        }

        private static Widget ClanLowerShape(Scr624Ctx c, Widget w)
        {
            if (w.GetType() != typeof(Widget) || w.ChildCount < 3) return null;
            if (w.WidthSizePolicy != SizePolicy.StretchToParent || w.HeightSizePolicy != SizePolicy.StretchToParent) return null;
            return Math.Abs(c.Orig(w, F624.MT) - 188f) < 0.5f ? w : null;
        }

        private static void ClanTop(Scr624Ctx c, Widget top)
        {
            var a = c.A;
            // pas arrasu jako pierwsze dziecko TopPanel (196 j.; dol 8 j. nad dolna polowa, ktora zaczyna sie od 188) - sprite top_header schowany
            c.PutSpr(top, null);
            c.InsertBg(top, "top_arras", "top_arras", 0f, 0f, 0f, 8f, 1f, 0);

            // nazwa rodu: tabbar_long -> kartusz pod nazwa (887x150, nazwa 10..57 od gory)
            var name = c.FindBySprite(top, "StdAssets\\tabbar_long");
            if (name != null)
            {
                c.PutSpr(name, null);
                if (RodB(c)) RodTitle(c, name);   // 299r3 (R2-41): mosiezna tabliczka z medalionami herbu zamiast kartusza z dwiema pieczeciami
                else
                {
                    float side = Math.Max(0f, (name.SuggestedWidth - 540f) * 0.5f);
                    c.InsertBg(name, "cartouche", "cartouche", side, -2f, side, Math.Max(0f, name.SuggestedHeight - 68f), 1f, 0);
                }
                // 624z: przycisk zmiany nazwy (Kingdom.Name.Edit.Button, czarne pole tabbar_long_namebox 440x47) lezal na kartuszu jako czarna
                // plyta pod nazwa atramentem - pole przezroczyste, najechany/wcisniety cieply wash (przycisk dziala jak w grze)
                var nb = c.FindByBrush(name, "Kingdom.Name.Edit.Button") as BrushWidget;
                var hov = a.Get("row_hover");
                if (nb != null && hov != null)
                {
                    var b = c.Own(nb);
                    if (b != null) RowBrush(b, hov, hov);
                }
            }
            else c.Miss("tabbar_long (nazwa rodu)");

            // lider: ramka ze sznura pod portretem (portret ma marginesy 17/18 w przycisku)
            var img = c.FindByType(top, "ImageIdentifierWidget");
            var leader = img != null ? img.ParentWidget : null;
            if (leader != null && !(leader is ListPanel)) c.InsertBg(leader, "leader", "frame_cord", 5f, 5f, 5f, 5f, 1f, 0);

            // renoma: tlo paska bar_empty, wypelnienie czerwonym lakiem, ramka gry i blask schowane
            bool rb = RodB(c);
            var back = c.FindById(top, "RenownProgressBackground");
            if (back != null)
            {
                var s = a.Get(rb ? "rod/groove" : "bar_empty");
                if (s != null) { c.PutSpr(back, s); c.PutCol(back, Color.White); c.Put(back, F624.Alpha, 1f); }
            }
            var fill = c.FindById(top, "FillWidget");
            if (fill != null)
            {
                var s = a.Get(rb ? "rod/fill" : "fill_red");
                if (s != null) c.PutSpr(fill, s);
                for (int i = 0; i < fill.ChildCount; i++) { var g = fill.GetChild(i); if (g != null && !Scr624Ctx.IsOurs(g)) c.PutVis(g, false); }
            }
            var frame = c.FindById(top, "ContainerWidget");
            if (frame != null) c.PutSpr(frame, null);

            // napisy na arrasie: atrament (nazwa, LEADER, renoma, zakladki); 624z: bez czarnego obrysu gry (nazwa rodu: obrys 0,5)
            c.InkPass(top);
            NoHaloOurs624(c, top);
            // 624y-rod: nazwa rodu to ScrollingTextWidget - jego OnBrushChanged nie wola bazy (BrushWidget.RegisterUpdateBrushes), wiec renderer
            // pisma zostaje przy starym pedzlu az do zmiany stanu; odswiezenie po naszym klonie (styl) i po przywroceniu (ForgetClan624)
            _clanNameTextsN = 0;
            if (name != null) ClanCollectScrolling(name, 0);
            for (int i = 0; i < _clanNameTextsN; i++) ClanBrushRefresh(_clanNameTexts[i]);

            // zakladki gry i BK: proporce, napis wybranej czerwienia
            var tn = a.Get("tab_normal"); var th = a.Get("tab_hover"); var ts = a.Get("tab_selected");
            _clanTabsN = 0;
            var all = c.All(top);
            _clanW.Clear();
            for (int i = 0; i < all.Count; i++) _clanW.Add(all[i]);
            for (int i = 0; i < _clanW.Count; i++)
            {
                var bw = _clanW[i] as ButtonWidget;
                if (bw == null) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == null || !bn.StartsWith("Header.Tab.", StringComparison.Ordinal)) continue;
                if (_clanTabsN < ClanMaxTabs) _clanTabs[_clanTabsN++] = bw;
                if (tn != null && ts != null)
                {
                    var b = c.Own(bw);
                    if (b != null) ClanPlateBrush(b, 0, tn, th ?? tn, ts, ts, tn);
                }
                for (int k = 0; k < bw.ChildCount; k++)
                {
                    var tw = bw.GetChild(k) as TextWidget;
                    if (tw == null) continue;
                    var tb = c.Own(tw);
                    if (tb == null) continue;
                    foreach (var st in tb.Styles)
                    {
                        if (st == null) continue;
                        var want = st.Name == "Selected" ? Ink624.Rubric : Ink624.Text;
                        if (st.FontColor != want) st.FontColor = want;
                    }
                    if (RodB(c)) RodUpper(c, tw);   // 299r4 (R3-60): zakladki kapitalikami jak Krolestwo
                }
            }
            _clanW.Clear();

            // 299r1: styl B - pas u gory to ciemna skora: LEADER, Clan Tier i liczby paska renomy jasne (InkPass dal atrament - niewidoczne)
            _clanSkipName = name;
            c.LeatherPass(top, _clanLeatherSkip);
            _clanSkipName = null;
            if (rb) RodTop(c, top, name);   // 299r3 (R2-41): herb w ramie, tabliczki LEADER i CLAN TIER, medaliony poziomow
        }

        private static Widget _clanSkipName;
        private static readonly Func<Widget, bool> _clanLeatherSkip = ClanLeatherSkip;

        /// <summary>299r1: LeatherPass gory rodu - kartusz z nazwa i CALY pasek zakladek zostaja (recenzja: zakladka Court BK albo innego modu moze miec
        /// inny pedzel niz Header.Tab.* - pomijany jest rodzic kazdej znalezionej zakladki, z wszystkimi dziecmi). Do tego kazdy przycisk, ktorego
        /// pedzel gry ma w nazwie "Tab" (zakladka poza paskiem).</summary>
        private static bool ClanLeatherSkip(Widget w)
        {
            if (_clanSkipName != null && ReferenceEquals(w, _clanSkipName)) return true;
            for (int i = 0; i < _clanTabsN; i++)
            {
                var t = _clanTabs[i];
                if (t == null) continue;
                if (ReferenceEquals(w, t) || ReferenceEquals(w, t.ParentWidget)) return true;
            }
            var bw = w as ButtonWidget;
            if (bw == null) return false;
            string bn = Scr624Ctx.BaseName(bw.ReadOnlyBrush);
            return bn != null && bn.IndexOf("Tab", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void ClanFinance(Scr624Ctx c, Widget fin)
        {
            var a = c.A;
            // tlo gry (canvas, gradient, kopia wysokosci, ramka Popup.Frame) schowane, nasz pergamin pod trescia
            c.PutSpr(fin, null);
            for (int i = 0; i < fin.ChildCount; i++)
            {
                var ch = fin.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (Scr624Ctx.IsType(ch.GetType(), "DimensionSyncWidget")) { c.PutVis(ch, false); continue; }
                var bw = ch as BrushWidget;
                if (bw != null && Scr624Ctx.BaseName(c.GameBrush(bw)) == "Popup.Frame") { c.PutVis(ch, false); continue; }
                var sp = c.OrigSprite(ch);
                if (sp != null && sp.Name == "StdAssets\\Popup\\canvas_gradient") c.PutVis(ch, false);
            }
            c.InsertBg(fin, "finance", "sheet", -6f, -6f, -6f, -6f, 1f, 0);

            // uklad (po animacji wejscia; PositionXOffset animuje VisualDefinition RightPanel - nietkniety; PositionYOffset 55 gry wliczony)
            if (c.IntroDone)
            {
                c.PutVA(fin, VerticalAlignment.Top);
                // 624y-rod: na zakladce Fiefs prawy gorny rog zajmuje blok namiestnika (ClanFiefs) - Finance 16 j. pod nim (dol bloku zmierzony).
                // 624z-baza szukal zakladki po Id ClanFiefsWidget, ktorego w drzewie NIE ma (log at-623z4: "Lower Half znaleziony po ukladzie") -
                // Finance zostawal na 210 j. i portret namiestnika lezal na "Finance"/"Total Income" (623z4 rod-lenna). Blok szukany po Id przycisku
                // AssignGovernorButton (Id wewnatrz prefabu ClanFiefs - te dzialaja), widocznosc sprawdzana do korzenia ekranu.
                c.Put(fin, F624.MT, Math.Max(0f, ClanFinanceGovernorTop(c, fin) - fin.PositionYOffset));
                c.Put(fin, F624.MR, ClanFinanceRight);
                c.Put(fin, F624.SW, ClanFinanceWidth);
            }

            // dzielnik i monety drzeworytem, napisy w kolorach palety
            var div = c.FindById(fin, "TitleDivider");
            var di = a.Get("divider_ink");
            if (div != null && di != null) c.PutSpr(div, di);
            var coin = a.Get("icon_coin");
            c.InkPass(fin);
            var all = c.All(fin);
            _clanW.Clear();
            for (int i = 0; i < all.Count; i++) _clanW.Add(all[i]);
            for (int i = 0; i < _clanW.Count; i++)
            {
                var w = _clanW[i];
                if (coin != null && !(w is BrushWidget))
                {
                    var sp = c.OrigSprite(w);
                    if (sp != null && sp.Name == "General\\Icons\\Coin@2x") c.PutSpr(w, coin);
                }
                var tw = w as TextWidget;
                if (tw == null) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(tw));
                Color col;
                if (bn == "Clan.Finance.TotalIncome.Text") col = Ink624.Green;
                else if (bn == "Clan.Finance.TotalExpenses.Text") col = Ink624.Rubric;
                else continue;
                var b = c.Own(tw);
                if (b != null) Scr624Ctx.Ink(b, col);
            }
            _clanW.Clear();
            if (RodB(c)) RodFinance(c, fin);   // 299r3 (R2-41): trzecia kolumna pelnej wysokosci, Daily Change wyrozniony, Stags/Expected w ramce
            _rodFinW = fin;   // 299r5 (R4-65): straz kolumny co klatke (RodFinGuard)
            if (RodB(c)) RodVmHook();   // 299r5b (R4-65): przeglad po kazdym odswiezeniu VM rodu
            c.WatchClear("Finance", fin);
        }

        /// <summary>624z: gora kolumny Finance (jednostki od gory rodzica). Zakladka Fiefs: w prawym gornym rogu dolnej polowy stoi blok namiestnika
        /// (ListPanel 115 j., MarginRight 165: "Governor", portret AssignGovernorButton, imie) - w grze Finance (Center, +55) stal pod nim; nasza
        /// kolumna od 210 j. lezala na nim (portret na "Finance"/"Total Income", imie na "Total Expenses"). Gdy blok widac - Finance 16 j. pod nim.</summary>
        private static float ClanFinanceGovernorTop(Scr624Ctx c, Widget fin)
        {
            float top = ClanFinanceTop;
            var root = c.Mark;
            if (root == null || !Geom624.Ok || c.Ctx == null) return top;
            var btn = c.FindById(root, "AssignGovernorButton");
            var block = btn != null && btn.ParentWidget != null ? btn.ParentWidget.ParentWidget : null;
            if (block == null || !(block is ListPanel)) return top;
            for (var w = block; w != null && !ReferenceEquals(w, root); w = w.ParentWidget) if (!w.IsVisible) return top;   // inna zakladka albo brak lenna
            float k = c.Ctx.CustomInverseScale > 0f ? c.Ctx.CustomInverseScale : 1f;
            float h = Geom624.SizeY(block);
            var p = fin.ParentWidget;
            if (h < 1f || p == null) return top;
            float bottom = (Geom624.PosY(block) + h - Geom624.PosY(p)) * k;   // dol bloku wzgledem rodzica Finance
            return Math.Max(top, (float)Math.Ceiling(bottom) + 24f);   // 299r4 (R3-61): 16 j. pod karta namiestnika (karta 8 j. wokol bloku)
        }

        private static void ClanLower(Scr624Ctx c, Widget lower)
        {
            var a = c.A;
            _clanTuples.Clear(); _clanFrames.Clear(); _clanSorts.Clear(); _clanToggles.Clear(); _clanIndicators.Clear();
            _clanHeaders.Clear(); _clanDividers.Clear(); _clanDetails.Clear(); _clanRowLists.Clear(); _clanCreate.Clear(); _clanHdrLists.Clear();

            // jeden przeglad drzewa dolnej polowy - rozdzielenie na grupy (All - lista wspolna bazy: skopiowac przed innymi Find*)
            var all = c.All(lower);
            for (int i = 0; i < all.Count; i++)
            {
                var w = all[i];
                var bw = w as BrushWidget;
                if (bw != null)
                {
                    string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                    if (bn == "Clan.Item.Tuple" || bn == "Clan.Management.LeftTupleLocked" || bn == "Clan.Finance.LeftTuple") _clanTuples.Add(w);
                    else if (bn == "Clan.Management.LeftTuple" && w is ButtonWidget && ClanIsCreateTuple(c, w)) _clanCreate.Add(w);
                    else if (bn == "Clan.Management.Collapser") _clanToggles.Add(w);
                    else if (bn == "Party.Toggle.ExpandIndicator") _clanIndicators.Add(w);
                    else if (Scr624Ctx.IsType(w.GetType(), "SortButtonWidget")) _clanSorts.Add(w);
                    continue;
                }
                var blp = w as BrushListPanel;
                if (blp != null)
                {
                    if (Scr624Ctx.BaseName(ClanListBrush(c, blp)) == "Frame1Brush") _clanFrames.Add(w);
                    continue;
                }
                if (w is ListPanel)
                {
                    var lsp = c.OrigSprite(w);
                    if (lsp != null && lsp.Name == "Clan\\header") _clanHdrLists.Add(w);   // 299r3: naglowek listy BK Court (ListPanel ze sprite'em)
                    continue;
                }
                var sp = c.OrigSprite(w);
                if (sp != null)
                {
                    if (sp.Name == "StdAssets\\scroll_header" || sp.Name == "Clan\\header") _clanHeaders.Add(w);
                    else if (sp.Name == "Clan\\divider_mid") _clanDividers.Add(w);
                }
                if (w.GetType() == typeof(Widget))
                {
                    float mr = c.Orig(w, F624.MR), ml = c.Orig(w, F624.ML), sw = c.Orig(w, F624.SW);
                    if (mr == 290f || (sw == 650f && ml == 200f)) _clanDetails.Add(w);
                }
            }

            // listy Frame1Brush: ramka gry schowana, pergamin pod lista (dziecko najblizszego zwyklego widzetu nad lista), ML 24 po animacji
            _clanFollowN = 0;
            _clanListsN = 0;
            _rodFadeN = 0;
            for (int i = 0; i < _clanFrames.Count && i < ClanMaxFollow; i++)
            {
                var list = (BrushListPanel)_clanFrames[i];
                ClanHideFrame(c, list);
                _clanLists[_clanListsN++] = list;
                Widget host = list.ParentWidget;
                for (int k = 0; k < 8 && host is ListPanel; k++) host = host.ParentWidget;
                if (host == null || host is ListPanel) continue;
                var bg = c.InsertBg(host, ClanKeys[i], "sheet", 0f, 0f, 0f, 0f, 1f, 0);
                if (bg != null)
                {
                    if (bg.WidthSizePolicy != SizePolicy.Fixed) bg.WidthSizePolicy = SizePolicy.Fixed;
                    if (bg.HeightSizePolicy != SizePolicy.Fixed) bg.HeightSizePolicy = SizePolicy.Fixed;
                    if (bg.HorizontalAlignment != HorizontalAlignment.Left) bg.HorizontalAlignment = HorizontalAlignment.Left;
                    if (bg.VerticalAlignment != VerticalAlignment.Top) bg.VerticalAlignment = VerticalAlignment.Top;
                    _clanFollowBg[_clanFollowN] = bg; _clanFollowList[_clanFollowN] = list; _clanFollowHost[_clanFollowN] = host;
                    _clanFollowN++;
                    ClanFollow(c, bg, list, host);
                    if (RodB(c) && _rodFadeN < _rodFadeBg.Length && c.A.Get("fade_b") != null)
                    {
                        // 299r5 (R4-66): zanik 24 j. u dolu listy (nad wierszami - ostatni wiersz "Cottage" nie lezy na ramie)
                        var fd = c.InsertBg(host, "rod_lfade" + i, "fade_b", 0f, 0f, 0f, 0f, 1f, host.ChildCount);
                        if (fd != null)
                        {
                            fd.WidthSizePolicy = SizePolicy.Fixed; fd.HeightSizePolicy = SizePolicy.Fixed;
                            fd.HorizontalAlignment = HorizontalAlignment.Left; fd.VerticalAlignment = VerticalAlignment.Top;
                            fd.DoNotAcceptEvents = true;
                            _rodFadeBg[_rodFadeN] = fd; _rodFadeList[_rodFadeN] = list; _rodFadeHost[_rodFadeN] = host; _rodFadeN++;
                            RodFadeFollow(fd, list, host);
                        }
                    }
                }
                if (c.IntroDone)
                {
                    // VisualDefinition LeftPanel konczy na PositionXOffset -27 (gra i BK Court) - lewa krawedz 24 = ML - PX; w trakcie animacji (PX daleko) bez zmian
                    float px = list.PositionXOffset;
                    if (px > -60f && px < 60f) c.Put(list, F624.ML, ClanListLeft - px);
                }
                c.InkPass(list, _clanInkExcept);
                NoHaloOurs624(c, list);   // 624y-rod: naglowki Family/Companions/Parties... z czarna poswiata gry pod atramentem (623z4)
            }

            // 624y-rod: "Create New Party" (zakladka Parties: BrushWidget Kingdom.Item.Tuple + ButtonWidget Clan.Management.LeftTuple, napis
            // Clan.Tuple.Name.Text) - napis dostawal atrament (pedzel przycisku bez "Button" w nazwie), a tlo zostawalo czarne (623z4 rod-partie:
            // ciemnoczerwony napis na czarnym pasie). Tlo jak wiersz listy: plyta row_light, ramka Kingdom.Item.Tuple schowana.
            for (int i = 0; i < _clanCreate.Count; i++)
            {
                var t = _clanCreate[i];
                ClanPlateRow(c, t, 0);
                c.InkPass(t);
                NoHaloOurs624(c, t);   // Recenzja 624y-rod: Clan.Tuple.Name.Text z poswiata gry pod atramentem (jak wiersze listy)
                var holder = t.ParentWidget as BrushWidget;
                if (holder != null)
                {
                    var hb = c.Own(holder);
                    if (hb != null) Scr624Ctx.HideLayers(hb);
                }
            }
            _clanCreate.Clear();

            // naglowki sortowania i paski nad suwakiem
            var sb = a.Get("sort_bar"); var rh = a.Get("row_hover");
            if (sb != null)
            {
                for (int i = 0; i < _clanSorts.Count; i++)
                {
                    var b = c.Own((BrushWidget)_clanSorts[i]);
                    if (b != null) ClanPlateBrush(b, 1, sb, rh ?? sb, rh ?? sb, sb, sb);
                }
                for (int i = 0; i < _clanHeaders.Count; i++) c.PutSpr(_clanHeaders[i], sb);
            }

            // zwijacze sekcji (Family, Companions, Castles, Workshops, Supporters...): sznur z wezlem u dolu, strzalka atramentem
            for (int i = 0; i < _clanToggles.Count && i < 16; i++)
            {
                var t = _clanToggles[i];
                var b = c.Own((BrushWidget)t);
                if (b != null) Scr624Ctx.HideLayers(b);
                var r = c.InsertBg(t, ClanKeys[16 + i], "section_rule", 16f, 0f, 16f, 2f, 1f, 0);
                if (r != null)
                {
                    if (r.HeightSizePolicy != SizePolicy.Fixed) r.HeightSizePolicy = SizePolicy.Fixed;
                    if (r.SuggestedHeight != 16f) r.SuggestedHeight = 16f;
                    if (r.VerticalAlignment != VerticalAlignment.Bottom) r.VerticalAlignment = VerticalAlignment.Bottom;
                }
            }
            for (int i = 0; i < _clanIndicators.Count; i++)
            {
                var b = c.Own((BrushWidget)_clanIndicators[i]);
                if (b != null) { foreach (var l in b.Layers) if (l != null) l.Color = Ink624.Text; foreach (var st in b.Styles) if (st != null) foreach (var l in st.GetLayers()) if (l != null) l.Color = Ink624.Text; }
            }

            // dzielniki
            var dv = a.Get("divider_ink");
            if (dv != null) for (int i = 0; i < _clanDividers.Count; i++) c.PutSpr(_clanDividers[i], dv);
            if (RodB(c)) for (int i = 0; i < _clanDividers.Count; i++) c.Put(_clanDividers[i], F624.Alpha, 0f);   // 299r4 (R3-60): bez kresek '-' (naglowki z ornamentami dziela sekcje)

            // wiersze: plyty row_* (co drugi row_alt), listy wierszy pilnowane (nowe wiersze od razu)
            for (int i = 0; i < _clanTuples.Count; i++)
            {
                var t = _clanTuples[i];
                var p = t.ParentWidget;
                // wiersz bywa owiniety w zwykly widzet szablonu: lista = najblizszy ListPanel nad wierszem
                Widget row = t;
                for (int k = 0; k < 3 && p != null && !(p is ListPanel); k++) { row = p; p = p.ParentWidget; }
                if (p == null || !(p is ListPanel)) { ClanPlateRow(c, t, 0); continue; }
                if (!_clanRowLists.Contains(p)) _clanRowLists.Add(p);
            }
            for (int i = 0; i < _clanRowLists.Count && i < 32; i++) c.Rows(ClanKeys[i], _clanRowLists[i], _clanStyleRow);

            // panele szczegolow: miejsce na Finance i karta pergaminu
            for (int i = 0; i < _clanDetails.Count && i < 8; i++)
            {
                var d = _clanDetails[i];
                if (c.IntroDone && c.Orig(d, F624.MR) == 290f) c.Put(d, F624.MR, ClanDetailRight);
                var host = ClanCardHost(c, d);
                if (host == null) continue;
                // recenzja 624-clan: prawa krawedz karty nie dalej niz ClanDetailRight od prawej (kolumna Finance 324 j. + pergamin 6 j.; dolna polowa
                // jest rysowana PO Finance - karta zachodzilaby na kolumne)
                c.InsertBg(host, "card" + i, "sheet", -24f, -4f, ClanCardRight(c, host, d), 0f, 1f, 0);
                c.InkPass(host, _clanInkExcept);
                if (a.Style == StylB299.Style) ClanHeroPlate(c, host, i);   // 299r1: imie na mosieznej tabliczce, cechy blizej imienia
                NoHaloOurs624(c, host);   // 624y-rod: liczby Skills (136 jak 186) i naglowki kart z czarna poswiata gry pod atramentem
                if (RodB(c)) RodCard(c, d, host, _clanModel, i);   // 299r3 (R2-41..R2-43): nisza, naglowki, siatka umiejetnosci, tytuly, kontrolki B
            }
            if (RodB(c)) RodLower(c, lower);   // 299r3: Village works, BK Court, naglowki list BK
        }

        private const float ClanPlateH = 56f;      // 299r1: wysokosc tabliczki band_title (game_h manifestu)
        private const float ClanPlateSide = 44f;   // 299r1: tabliczka wystaje poza imie (z piorem) rowno z obu stron - koncowki 3 wycinkow
        private const float ClanPlateTop = 32f;    // 299r1: gora tabliczki od gory arkusza: rama zelaza ok. 16 j. + 16 j. odstepu (siatka 8 j.)
        private const float ClanSheetTop = 4f;     // arkusz karty wystaje 4 j. nad gospodarza (InsertBg "card" mt -4)

        /// <summary>299r1 (krytyka A1 E1, C1 E3; recenzja 299r1 pkt 1-2): imie czlonka rodu (Members: HeroNameParent = ScrollingTextWidget + pioro
        /// zmiany imienia; Parties: TextWidget + ikona zmiany dowodcy) lezalo blado na gornej ramie arkusza. Teraz na mosieznej tabliczce band_title
        /// jako NASZYM tle 3-wycinkowym (koncowki stale, srodek rozciagany - sprite wprost na ListPanel znieksztalcal koncowki): HeroNameParent i
        /// kolumna to ListPanele, wiec tlo idzie do pierwszego zwyklego widzetu nad kolumna (Members: "Stats Vertical Container", Parties:
        /// RightPanelContents) jako pierwsze dziecko (pod trescia), z marginesami z pomiaru imienia (+44 j. z obu stron rowno, wysokosc 56 j.).
        /// Kolumna nizej (MarginTop), tak by gora tabliczki byla 32 j. pod gora arkusza (rama + 16 j.); MarginBottom imienia + pol nadmiaru
        /// tabliczki (cechy/relacja nie wchodza pod nia). Napis atramentem (grawer na mosiadzu). Pusty odstep gry glownego bohatera (Widget MarginTop
        /// 90) - 24 j. Wartosci gry z zapisu (Off/zmiana stylu).</summary>
        private static void ClanHeroPlate(Scr624Ctx c, Widget host, int idx)
        {
            var hnp = c.FindById(host, "HeroNameParent");
            if (hnp == null) return;
            for (int i = 0; i < hnp.ChildCount; i++)
            {
                var ch = hnp.GetChild(i) as BrushWidget;
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (!(ch is TextWidget) && !Scr624Ctx.IsType(ch.GetType(), "ScrollingTextWidget")) continue;
                var b = c.Own(ch);
                if (b != null) { Scr624Ctx.Ink(b, Ink624.Text); PzStrip(b); }
                if (_clanNameTextsN < ClanMaxNameTexts) _clanNameTexts[_clanNameTextsN++] = ch;
                ClanBrushRefresh(ch);
                if (RodB(c) && ch is TextWidget && !Scr624Ctx.IsType(ch.GetType(), "ScrollingTextWidget")) RodPlateName(c, (TextWidget)ch);   // 299r4 (R3-61)
            }
            var col = hnp.ParentWidget;
            if (col == null) return;
            for (int i = 0; i < col.ChildCount; i++)
            {
                var w = col.GetChild(i);
                if (w == null || w.GetType() != typeof(Widget) || w.ChildCount != 0 || Scr624Ctx.IsOurs(w)) continue;
                if (Math.Abs(c.Orig(w, F624.MT) - 90f) < 0.5f) c.Put(w, F624.MT, 24f);
            }
            var box = col.ParentWidget;
            if (box == null || box is ListPanel || !c.IntroDone || !Geom624.Ok || !hnp.IsVisible) return;
            float k = c.K;
            float hx = Geom624.PosX(hnp), hy = Geom624.PosY(hnp), hw = Geom624.SizeX(hnp), hh = Geom624.SizeY(hnp);
            float bx = Geom624.PosX(box), by = Geom624.PosY(box), bw = Geom624.SizeX(box), bh = Geom624.SizeY(box);
            if (hw < 1f || hh < 1f || bw < 1f || bh < 1f) return;
            float padV = Math.Max(4f, (float)Math.Ceiling((ClanPlateH - hh * k) * 0.5f));
            // kolumna nizej: odleglosc gory imienia od gory gospodarza w ukladzie gry (bez naszego MarginTop) -> brakujace j. do ClanPlateTop
            float mt0 = c.Orig(col, F624.MT);
            float offBase = (hy - Geom624.PosY(host)) * k - (col.MarginTop - mt0);
            float wantMt = mt0 + Math.Max(0f, (float)Math.Ceiling(ClanPlateTop - ClanSheetTop + padV - offBase));
            if (Math.Abs(wantMt - col.MarginTop) > 1f) c.Put(col, F624.MT, wantMt);
            c.Put(hnp, F624.MB, c.Orig(hnp, F624.MB) + padV);
            float ml = (hx - bx) * k - ClanPlateSide, mr = (bx + bw - hx - hw) * k - ClanPlateSide;
            float mt = (hy - by) * k - padV, mb = (by + bh - hy - hh) * k - padV;
            c.InsertBg(box, "hero_plate" + idx, "band_title", ml, mt, mr, mb, 1f, Math.Max(0, box.GetChildIndex(col)));   // tuz przed kolumna: nad arkuszem karty (Parties: box = gospodarz karty), pod imieniem
        }

        /// <summary>Karta szczegolow: panel z modelem 3D (Members, Parties Naval) - karta tylko pod kolumna danych (Id RightPanelContents albo widzet
        /// z VisualDefinition RightPanel), model zostaje na lnie; inaczej caly panel.</summary>
        private static Widget ClanCardHost(Scr624Ctx c, Widget d)
        {
            Widget model = null, data = null;
            _clanW.Clear();
            _clanW.Add(d);
            for (int i = 0; i < _clanW.Count && i < 400; i++)
            {
                var w = _clanW[i];
                if (i > 0)
                {
                    if (model == null && Scr624Ctx.IsType(w.GetType(), "CharacterTableauWidget")) model = w;
                    if (data == null && !(w is ListPanel) && (w.Id == "RightPanelContents" || (w.VisualDefinition != null && w.VisualDefinition.Name == "RightPanel"))) data = w;
                }
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _clanW.Add(ch); }
            }
            _clanW.Clear();
            _clanModel = model;
            if (model == null) return d;
            return data;
        }

        /// <summary>Recenzja 624-clan: prawy margines karty. Kolumna danych przy modelu (Members: RightPanel bez MarginRight - prawa krawedz = panel,
        /// 336 j. od prawej; Naval: RightPanelContents MR 25) - 0. Panel bez modelu (Fiefs 800 j., Other 650 j.) stoi w ListPanel LeftToRight za lista:
        /// jego MarginRight nic nie przesuwa, prawa krawedz zalezy od szerokosci listy (Fiefs ok. 24 + 610 + 150 + 800 = 336 j. od prawej) -
        /// karta wystaje najwyzej 24 j., ale nie za linie ClanDetailRight (zmierzone po animacji wejscia; wczesniej 0).</summary>
        private static float ClanCardRight(Scr624Ctx c, Widget host, Widget d)
        {
            if (!ReferenceEquals(host, d) || !c.IntroDone || !Geom624.Ok || c.Root == null) return 0f;
            var ctx = d.Context;
            float k = ctx != null ? (d.DoNotUseCustomScale ? ctx.InverseScale : ctx.CustomInverseScale) : 1f;
            if (k <= 0f) k = 1f;
            float sw = Geom624.PageW(c.Root) * k, dw = Geom624.SizeX(d);   // 624z-baza: strona UI w px, nie Size korzenia
            if (sw < 1f || dw < 1f) return 0f;
            float room = sw - ClanDetailRight - (Geom624.PosX(d) + dw) * k;   // od prawej krawedzi panelu do linii ClanDetailRight
            return (float)Math.Round(Math.Min(200f, -Math.Min(24f, room)));
        }

        /// <summary>InkPass: przyciski z wlasnym tlem (pedzle *Button*, listy rozwijane) zostaja w kolorach gry - jasny napis na ciemnym przycisku.</summary>
        private static bool ClanInkExcept(Widget w)
        {
            if (Scr624Ctx.IsType(w.GetType(), "DropdownWidget")) return true;
            var bw = w as ButtonWidget;
            if (bw == null) return false;
            string bn = Scr624Ctx.BaseName(bw.ReadOnlyBrush);
            return bn != null && (bn.IndexOf("Button", StringComparison.Ordinal) >= 0 || bn.IndexOf("Dropdown", StringComparison.Ordinal) >= 0);
        }

        private static void ClanStyleRow(Scr624Ctx c, Widget row, int index)
        {
            var t = ClanFindTuple(c, row, 0);
            if (t == null) return;
            ClanPlateRow(c, t, index);
            c.InkPass(row, _clanInkExcept);
            NoHaloOurs624(c, row);
            if (RodB(c)) RodRow(c, row);   // 299r3: kolumna lokalizacji min. 260 j., nazwy w 1 linii z wielokropkiem
        }

        private static Widget ClanFindTuple(Scr624Ctx c, Widget w, int depth)
        {
            var bw = w as BrushWidget;
            if (bw != null)
            {
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == "Clan.Item.Tuple" || bn == "Clan.Management.LeftTupleLocked" || bn == "Clan.Finance.LeftTuple") return w;
            }
            if (depth >= 2) return null;
            for (int i = 0; i < w.ChildCount; i++)
            {
                var ch = w.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var r = ClanFindTuple(c, ch, depth + 1);
                if (r != null) return r;
            }
            return null;
        }

        private static void ClanPlateRow(Scr624Ctx c, Widget t, int index)
        {
            var a = c.A;
            if (a == null) return;
            var light = a.Get((index & 1) == 1 ? "row_alt" : "row_light");
            var hover = a.Get("row_hover"); var sel = a.Get("row_sel");
            if (light == null || sel == null) return;
            var b = c.Own((BrushWidget)t);
            if (b != null) ClanPlateBrush(b, 2 + (index & 1), light, hover ?? light, hover ?? light, sel, light);
        }

        /// <summary>Plyta pedzla we WLASNYM klonie: glowna warstwa (Default albo pierwsza) z naszym obrazkiem wedlug stanu, bialym kolorem i bez
        /// przesuniec/poszerzen/zmian koloru gry; pozostale warstwy przezroczyste. kind - rodzaj (ten sam klon nie przerabiany drugi raz).</summary>
        private static void ClanPlateBrush(Brush b, int kind, Sprite normal, Sprite hover, Sprite pressed, Sprite selected, Sprite disabled)
        {
            int k;
            if (_clanPlated.TryGetValue(b, out k) && k == kind) return;
            _clanPlated[b] = kind;
            string main = b.GetLayer("Default") != null ? "Default" : null;
            if (main == null) foreach (var l in b.Layers) { if (l != null) { main = l.Name; break; } }
            if (main == null) return;
            foreach (var l in b.Layers) { if (l == null) continue; if (l.Name == main) ClanPlateLayer(l, normal); else l.AlphaFactor = 0f; }
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                Sprite s = normal;
                switch (st.Name)
                {
                    case "Hovered": s = hover; break;
                    case "Pressed": s = pressed; break;
                    case "Selected": s = selected; break;
                    case "Disabled": s = disabled; break;
                }
                foreach (var l in st.GetLayers()) { if (l == null) continue; if (l.Name == main) ClanPlateLayer(l, s ?? normal); else l.AlphaFactor = 0f; }
            }
            Scr624Ctx.ZeroOffsets(b);
        }

        private static void ClanPlateLayer(IBrushLayerData l, Sprite s)
        {
            l.Sprite = s;
            l.Color = Color.White;
            l.ColorFactor = 1f; l.AlphaFactor = 1f;
            l.HueFactor = 0f; l.SaturationFactor = 0f; l.ValueFactor = 0f;
            l.OverlaySprite = null;
        }

        /// <summary>Pedzel gry listy (z zapisu, gdy juz nasz klon).</summary>
        private static Brush ClanListBrush(Scr624Ctx c, BrushListPanel l)
        {
            var o = c.OrigMember(l, "_clonedBrush") as Brush;
            return o ?? l.ReadOnlyBrush;
        }

        /// <summary>Ramka Frame1Brush listy schowana: nasz klon (wszystkie warstwy przezroczyste) w BrushListPanel._clonedBrush z zapisem (PutMember),
        /// renderer pedzla odswiezony (OnBrushChanged) - przy przywroceniu ForgetClan624 odswieza go znowu.</summary>
        private static void ClanHideFrame(Scr624Ctx c, BrushListPanel l)
        {
            var cur = l.ReadOnlyBrush;
            if (cur == null) return;
            if (c.Ours(cur)) return;
            var mine = c.CloneOf(cur);
            if (mine == null) return;
            Scr624Ctx.HideLayers(mine);
            if (c.PutMember(l, "_clonedBrush", mine)) { try { l.OnBrushChanged(); } catch { } }
        }

        /// <summary>Tlo listy w zwyklym widzecie nad lista: polozenie i rozmiar z prostokata listy (jednostki rodzica), widocznosc i alfa listy.</summary>
        private static void ClanFollow(Scr624Ctx c, Widget bg, Widget list, Widget host)
        {
            if (!Geom624.Ok || bg.ParentWidget == null) return;
            var ctx = list.Context;
            float k = ctx != null ? (list.DoNotUseCustomScale ? ctx.InverseScale : ctx.CustomInverseScale) : 1f;
            if (k <= 0f) k = 1f;
            float sx = Geom624.SizeX(list), sy = Geom624.SizeY(list);
            bool vis = list.IsVisible && list.ParentWidget != null && list.ParentWidget.IsVisible && sx > 1f && sy > 1f;
            if (bg.IsVisible != vis) bg.IsVisible = vis;
            if (!vis) return;
            float ml = (float)Math.Round((Geom624.PosX(list) - Geom624.PosX(host)) * k - ClanListPad, 1);
            float mt = (float)Math.Round((Geom624.PosY(list) - Geom624.PosY(host)) * k - ClanListPad, 1);
            float w = (float)Math.Round(sx * k + 2f * ClanListPad, 1), h = (float)Math.Round(sy * k + 2f * ClanListPad, 1);
            if (bg.MarginLeft != ml) bg.MarginLeft = ml;
            if (bg.MarginTop != mt) bg.MarginTop = mt;
            if (bg.MarginRight != 0f) bg.MarginRight = 0f;
            if (bg.MarginBottom != 0f) bg.MarginBottom = 0f;
            if (bg.SuggestedWidth != w) bg.SuggestedWidth = w;
            if (bg.SuggestedHeight != h) bg.SuggestedHeight = h;
            float al = list.AlphaFactor;
            if (bg.AlphaFactor != al) bg.AlphaFactor = al;
        }

        // ------------------------------------------------------------ miejsce nad paskiem (po ApplyRoomBase: "Lower Half" i Done)

        static partial void RoomClan624(Scr624Ctx c)
        {
            var root = c.Root;
            if (root == null) return;
            var fin = c.FindById(root, "FinancePanelWidget");
            if (fin != null && fin.IsVisible) c.WatchClear("Finance", fin);

            // 624y-rod: dolna polowa ("Lower Half", MarginBottom 75 w grze) nad linia. RoomTable bazy szuka jej jako rodzica ^ClanMembersWidget,
            // a tych Id w drzewie nie ma (at-623z4: "Lower Half znaleziony po ukladzie") - nic jej nie podnosilo: podpisy wsi (Hook, Eastpoint)
            // i dolna ramka panelu lenna pod prawym paskiem. Tu po tym samym wyszukaniu co wyglad (Id zakladek albo uklad), takze bez stylu.
            var lower = c.Mark != null ? ClanFindLower(c, c.Mark) : null;
            if (lower != null)
            {
                _clanLower = lower;
                if (c.ParentAtBottom(lower)) c.RoomAbove("dolna polowa", lower, 0f);
            }
            ClanFiefsFit(c);

            // 624y-rod: Done ekranu rodu stoi w grze na srodku dolu (x ok. 815-1105 przy 1920) - miedzy lewa nawigacja a prawym panelem liczb, wiec
            // nie koliduje z paskiem. Podniesiony przez baze (linia + 6) lezal na tresci panelu lenna (623z4 rod-lenna: obrazek wsi Massey pod Done).
            // Zasada 624: przycisk niekolidujacy z paskiem zostaje w miejscu gry; tresc nad nim konczy sie na linii (dolna polowa wyzej).
            var close = FindCloseButtons(c, root);
            float l, r;
            if (close != null && ClanCloseBetweenBars(c, close, out l, out r))
            {
                // 299r1: styl B - 16 j. nad krawedzia ekranu (na zdjeciu Done uciety dolem), inaczej miejsce gry
                if (!CloseLowB(c, close)) c.Put(close, F624.MB, c.Orig(close, F624.MB));
                c.Unwatch624(close);
                if (!_clanCloseLogged)
                {
                    _clanCloseLogged = true;
                    Log.Info(P + "rod: przyciski zamkniecia w miejscu gry (x " + l.ToString("0") + "-" + r.ToString("0") + " j. miedzy paskami) - bez podnoszenia nad linie (624y-rod).");
                }
            }
        }

        // 624x-rod: odstepy pionowe tresci lenna (prefab ClanFiefs gry): ktory widzet, pole, wartosc najmniejsza - w kolejnosci zabierania
        private const int ClanFitN = 7;
        private static readonly Widget[] _clanFitW = new Widget[ClanFitN];
        private static readonly F624[] ClanFitF = { F624.MB, F624.MB, F624.MT, F624.MB, F624.MT, F624.MB, F624.MT };
        private static readonly float[] ClanFitMin = { 0f, 4f, 6f, 4f, 6f, 6f, 2f };
        private static bool _clanFitLogged;

        /// <summary>624x-rod: zakladka Fiefs - tresc srodkowego panelu w panelu. Przyczyna (at-623z5 rod-lenna): RoomClan624 (624y-rod) podnosi dolna
        /// polowe nad linie (MarginBottom 75 gry -> linia, ok. 35 j. nizej), a tresc lenna to ListPanel CoverChildren od gory (ClanFiefs.xml: nazwa,
        /// obraz 212x400 z lista statystyk, Notables/Members 30+110, kreska, "Villages", wsie, kreska) o stalej wysokosci - w grze dol (kreska pod wsiami)
        /// juz wystawal za panel; po podniesieniu podpisy wsi (Massey, Hook, Eastpoint) wypadly pod karte na ciemne tlo i pod pasek. Tu: o ile tresc
        /// (wysokosc z odstepami gry) wystaje za dol panelu - 10 j. (ramka karty), o tyle mniejsze odstepy pionowe (kreska pod wsiami MB 15, lista wsi MB 20, rzad
        /// Notables MT 30, nazwa MB 15, kreska nad Villages MT 15, "Villages" MB 15 i MT 10 - do najmniejszych), obrazy i liczby bez zmian. Pomiar co
        /// przeglad (uklad z poprzedniego przegladu = obecne odstepy, wiec wysokosc gry = zmierzona + juz zabrane). Takze bez wygladu (dolna polowa
        /// podnoszona i wtedy); zapisy z powrotem z RestoreAll.</summary>
        private static void ClanFiefsFit(Scr624Ctx c)
        {
            if (c.Mark == null || !Geom624.Ok) return;
            var vil = c.FindById(c.Mark, "VillagesOwnedList");
            var cl = vil != null ? vil.ParentWidget as ListPanel : null;
            var host = cl != null ? cl.ParentWidget : null;
            if (host == null) return;
            for (var w = (Widget)cl; w != null && !ReferenceEquals(w, c.Mark); w = w.ParentWidget) if (!w.IsVisible) return;   // inna zakladka albo brak lenna

            // widzety odstepow po ukladzie prefabu (wartosci gry z zapisu), nie po indeksie
            for (int i = 0; i < ClanFitN; i++) _clanFitW[i] = null;
            Widget lastDiv = null, firstDiv = null, nameText = null, villText = null, notables = null;
            int vilIdx = -1;
            for (int i = 0; i < cl.ChildCount; i++)
            {
                var ch = cl.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (ReferenceEquals(ch, vil)) { vilIdx = i; continue; }
                float mt = c.Orig(ch, F624.MT), mb = c.Orig(ch, F624.MB);
                bool div = ch.HeightSizePolicy == SizePolicy.Fixed && Math.Abs(c.Orig(ch, F624.SH) - 4f) < 0.5f;
                if (nameText == null && ch is TextWidget && Math.Abs(mb - 15f) < 0.5f && Math.Abs(mt) < 0.5f) nameText = ch;
                else if (notables == null && ch is ListPanel && Math.Abs(mt - 30f) < 0.5f) notables = ch;
                else if (div && vilIdx < 0 && Math.Abs(mt - 15f) < 0.5f) firstDiv = ch;
                else if (ch is TextWidget && vilIdx < 0 && Math.Abs(mt - 10f) < 0.5f && Math.Abs(mb - 15f) < 0.5f) villText = ch;
                else if (div && vilIdx >= 0 && Math.Abs(mb - 15f) < 0.5f) lastDiv = ch;
            }
            _clanFitW[0] = lastDiv; _clanFitW[1] = vil; _clanFitW[2] = notables; _clanFitW[3] = nameText;
            _clanFitW[4] = firstDiv; _clanFitW[5] = villText; _clanFitW[6] = villText;

            float k = c.K;
            float hostH = Geom624.SizeY(host), curH = Geom624.SizeY(cl);
            if (hostH < 1f || curH < 1f) return;
            float saved = 0f;
            for (int i = 0; i < ClanFitN; i++) { var w = _clanFitW[i]; if (w != null) saved += c.Orig(w, ClanFitF[i]) - (ClanFitF[i] == F624.MT ? w.MarginTop : w.MarginBottom); }
            float avail = (Geom624.PosY(host) + hostH - Geom624.PosY(cl)) * k - 10f;
            float excess = (float)Math.Ceiling(curH * k + saved - avail);   // wysokosc z odstepami gry ponad miejsce w panelu

            float take = Math.Max(0f, excess);
            for (int i = 0; i < ClanFitN; i++)
            {
                var w = _clanFitW[i];
                if (w == null) continue;
                float o = c.Orig(w, ClanFitF[i]);
                float cut = Math.Min(take, Math.Max(0f, o - ClanFitMin[i]));
                take -= cut;
                float want = o - cut;
                float now = ClanFitF[i] == F624.MT ? w.MarginTop : w.MarginBottom;
                if (Math.Abs(now - want) > 0.5f) c.Put(w, ClanFitF[i], want);
            }
            if (!_clanFitLogged && excess > 0f)
            {
                _clanFitLogged = true;
                Log.Info(P + "rod: lenna - tresc o " + excess.ToString("0") + " j. wyzsza niz panel nad linia; odstepy pionowe mniejsze o " + (Math.Max(0f, excess) - take).ToString("0") + " j."
                    + (take > 0.5f ? " (brakuje " + take.ToString("0") + " j. - odstepy juz najmniejsze)" : "") + " (624x-rod).");
            }
            for (int i = 0; i < ClanFitN; i++) _clanFitW[i] = null;
        }

        /// <summary>624y-rod: przyciski zamkniecia (caly ListPanel, CoverChildren) leza poziomo miedzy prawa krawedzia lewej nawigacji a lewa krawedzia
        /// prawego panelu paska (+ Gap z obu stron)? Pomiar z tej klatki (MapBarSkin623.BarRects624, px); brak pomiaru albo ukladu - false (baza
        /// podnosi jak dotad). l, r - krawedzie przyciskow w jednostkach UI.</summary>
        private static bool ClanCloseBetweenBars(Scr624Ctx c, Widget close, out float l, out float r)
        {
            l = r = 0f;
            if (!Geom624.Ok || c.Root == null || !close.IsVisible) return false;
            float lt, rt, lr, rl, h;
            if (!MapBarSkin623.BarRects624(out lt, out rt, out lr, out rl, out h)) return false;
            float k = c.K;
            float x = Geom624.PosX(close), w = Geom624.SizeX(close), sw = Geom624.PageW(c.Root);
            if (w < 1f || sw < 1f) return false;
            float gap = Gap / k;
            float leftEdge = lt > 0f ? lr : 0f;
            float rightEdge = rt > 0f && rl > 0f ? rl : sw;
            l = x * k; r = (x + w) * k;
            return x >= leftEdge + gap && x + w <= rightEdge - gap;
        }

        private static MethodInfo _clanRegBrush;
        private static bool _clanRegTried;

        /// <summary>624y-rod: BrushWidget.RegisterUpdateBrushes (chroniona) - renderer pedzla bierze ReadOnlyBrush w nastepnej klatce. Dla widzetow,
        /// ktorych OnBrushChanged nie wola bazy (ScrollingTextWidget).</summary>
        private static void ClanBrushRefresh(BrushWidget w)
        {
            if (w == null) return;
            // Recenzja 624y-rod: tylko gdy renderer ma inny pedzel niz widzet - EventManager.RegisterWidgetForEvent nie sprawdza powtorzen
            // (WidgetContainer.Add), a ClanTop idzie co przeglad (0,5 s): bez warunku lista UpdateBrushes rosla o wpis na kazdy przeglad
            try { var br = w.BrushRenderer; if (br != null && ReferenceEquals(br.Brush, w.ReadOnlyBrush)) return; } catch { return; }
            if (!_clanRegTried)
            {
                _clanRegTried = true;
                _clanRegBrush = typeof(BrushWidget).GetMethod("RegisterUpdateBrushes", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (_clanRegBrush == null) Log.Info(P + "rod: BrushWidget.RegisterUpdateBrushes nie istnieje - nazwa rodu odswiezy pedzel dopiero przy zmianie stanu.");
            }
            if (_clanRegBrush == null) return;
            try { _clanRegBrush.Invoke(w, null); } catch { }
        }

        private static void ClanCollectScrolling(Widget w, int depth)
        {
            if (w == null || depth > 5 || _clanNameTextsN >= ClanMaxNameTexts) return;
            if (depth > 0 && Scr624Ctx.IsType(w.GetType(), "ScrollingTextWidget") && w is BrushWidget) _clanNameTexts[_clanNameTextsN++] = (BrushWidget)w;
            for (int i = 0; i < w.ChildCount; i++) { var ch = w.GetChild(i); if (ch != null && !Scr624Ctx.IsOurs(ch)) ClanCollectScrolling(ch, depth + 1); }
        }

        /// <summary>624y-rod: przycisk "Create New Party" - ButtonWidget Clan.Management.LeftTuple w BrushWidget Kingdom.Item.Tuple (prefab
        /// ClanPartiesLeftPanel gry i NavalDLC).</summary>
        private static bool ClanIsCreateTuple(Scr624Ctx c, Widget w)
        {
            var p = w.ParentWidget as BrushWidget;
            return p != null && Scr624Ctx.BaseName(c.GameBrush(p)) == "Kingdom.Item.Tuple";
        }

        // ------------------------------------------------------------ co klatke

        static partial void TickClan624(Scr624Ctx c)
        {
            // tla list za lista (animacja wysuwania, przewijanie zakladek)
            for (int i = 0; i < _clanFollowN; i++)
            {
                var bg = _clanFollowBg[i];
                if (bg == null || bg.ParentWidget == null) continue;
                ClanFollow(c, bg, _clanFollowList[i], _clanFollowHost[i]);
            }
            for (int i = 0; i < _rodF.Count; i++) RodFollowNow(c, _rodF[i]);   // 299r3: tabliczki i medaliony za celem (animacja, przewijanie)
            // zmiana zakladki: stan przyciskow zakladek (gra i BK) albo widocznosc zakladek dolnej polowy -> przeglad od razu
            int m = 0;
            for (int i = 0; i < _clanTabsN; i++) { var t = _clanTabs[i]; if (t != null && t.IsSelected) m |= 1 << i; }
            int lm = 0;
            var lw = _clanLower;
            if (lw != null) for (int i = 0; i < lw.ChildCount && i < 30; i++) { var ch = lw.GetChild(i); if (ch != null && ch.IsVisible) lm |= 1 << i; }
            if ((_clanTabMask >= 0 && m != _clanTabMask) || (_clanLowerMask >= 0 && lm != _clanLowerMask)) c.Resweep = true;
            _clanTabMask = m; _clanLowerMask = lm;
            // 299r4b (recenzja): wybor innej postaci/partii - szerokosc tabliczki z imieniem od razu (r4: do 0,5 s ucinane albo wystajace)
            foreach (var kv in _rodPlateSeen) if (kv.Key != null && !ReferenceEquals(kv.Key.Text, kv.Value) && kv.Key.Text != kv.Value) { c.Resweep = true; break; }
            if (RodB(c)) { RodVmTick(c); RodFinGuard(c); }   // 299r5 (R4-65): Finance widoczny na kazdej zakladce, niezaleznie od kolejnosci odswiezenia
            for (int i = 0; i < _rodFadeN; i++) RodFadeFollow(_rodFadeBg[i], _rodFadeList[i], _rodFadeHost[i]);   // 299r5 (R4-66): zanik list
            // 299r4b (recenzja): zmiana dziennego bilansu (zold, namiestnik, partia) - pozycje Finance liczone od nowa
            var dv = _rodFinDailyV;
            if (dv != null)
            {
                string dt = dv.Text;
                if (_rodFinDailySeen == null) _rodFinDailySeen = dt;
                else if (dt != _rodFinDailySeen) { _rodFinDailySeen = dt; _rodFinSrc = null; c.Resweep = true; }
            }
        }

        static partial void ForgetClan624(Scr624Ctx c)
        {
            // zapisy juz z powrotem (RestoreAll) albo drzewo zamkniete: renderer list bierze pedzel gry od nowa
            for (int i = 0; i < _clanListsN; i++) { var l = _clanLists[i]; if (l != null) { try { l.OnBrushChanged(); } catch { } } _clanLists[i] = null; }
            _clanListsN = 0;
            for (int i = 0; i < ClanMaxFollow; i++) { _clanFollowBg[i] = null; _clanFollowList[i] = null; _clanFollowHost[i] = null; }
            _clanFollowN = 0;
            for (int i = 0; i < ClanMaxTabs; i++) _clanTabs[i] = null;
            _clanTabsN = 0; _clanTabMask = -1; _clanLowerMask = -1;
            _clanLower = null;
            _clanPlated.Clear();
            // 624y-rod: zapisy juz z powrotem - renderer nazwy rodu (ScrollingTextWidget) bierze pedzel gry (623z4 rod-off: nazwa atramentem na czarnym)
            for (int i = 0; i < _clanNameTextsN; i++) { ClanBrushRefresh(_clanNameTexts[i]); _clanNameTexts[i] = null; }
            _clanNameTextsN = 0;
            _clanCloseLogged = false;
            _clanFitLogged = false;
            RodForget();
            _clanW.Clear(); _clanTuples.Clear(); _clanFrames.Clear(); _clanSorts.Clear(); _clanToggles.Clear(); _clanIndicators.Clear();
            _clanHeaders.Clear(); _clanDividers.Clear(); _clanDetails.Clear(); _clanRowLists.Clear(); _clanCreate.Clear();
        }
    }

    internal sealed partial class Scr624Ctx
    {
        /// <summary>624y-rod: widzet zdjety z listy kontroli kolizji (np. przyciski zostawione w miejscu gry miedzy paskami - CheckClear patrzy tylko
        /// na wysokosc, nie na poziome polozenie paska).</summary>
        internal void Unwatch624(Widget w)
        {
            for (int i = _watches.Count - 1; i >= 0; i--) if (ReferenceEquals(_watches[i].W, w)) _watches.RemoveAt(i);
        }
    }
    /// <summary>
    /// 299r3 - EKRAN RODU W STYLU B wg makieta-rod (usterki R2-41..R2-43; grafika Images/Ekrany624/6_leather_iron/rod z tools/stylB/ekrany_rod.py):
    ///  - gora: nazwa rodu na mosieznej tabliczce z dwoma medalionami herbu (zamiast kartusza z pieczeciami), herb rodu w kutej ramie (dane herbu
    ///    z gry - MaskedTextureWidget ClanBanner bez zmian), LEADER i CLAN TIER na mosieznych tabliczkach, pasek renomy mosiezny w zelaznym lozu,
    ///    liczby poziomow (3 i 4) na medalionach;
    ///  - Finance: trzecia kolumna od gory karty do jej dolu, tytul na tabliczce, Daily Change wyrozniony, Stags/Expected w ramce u dolu;
    ///  - karta czlonka: nisza lukowa za postacia (gradient w kutej ramie, pod modelem 3D), naglowki "* TRAITS *" kapitalikami z rombami, mniej
    ///    pustki nad cechami, siatka umiejetnosci 6x4 z nazwa 11 j. nad wartoscia;
    ///  - Fiefs/Other: tytul panelu na tabliczce pod rama, kolumna zysku 16 j. od linii, wartosci w 1 linii, pola wyboru i listy rozwijane B,
    ///    "Village works"/"Estates" jako karta;
    ///  - Parties: sloty Assignees - portret w mosieznej ramce 2 j. na pergaminie, korona na medalionie, naglowki Roles/Assignees #6b4a2a 14 j.,
    ///    ikony skladu 20 j. z podpisem, nazwy w 1 linii z wielokropkiem;
    ///  - BK Court: pusty naglowek listy schowany, kolumna lokalizacji 260 j., prawa polowa na karcie pergaminu, tresc 24 j. od ramy.
    /// Tylko styl B z wczytana grafika "rod/" (RodB); wszystkie zmiany z zapisem (Put*, PutMember, Own) - wylaczenie wygladu przywraca gre.
    /// Nasze widzety za celem (RodFollow) - polozenie co klatke z prostokata celu (Geom624), bez zmiany ukladu gry.
    /// </summary>
    internal static partial class ScreenSkin624
    {
        private static Widget _clanModel;   // CharacterTableauWidget ostatniej karty (ClanCardHost)
        private static readonly List<Widget> _clanHdrLists = new List<Widget>();

        private static bool RodB(Scr624Ctx c) { return c != null && c.A != null && c.A.Style == StylB299.Style && c.A.Get("rod/plate") != null; }

        private static readonly Color RodHead = Color.ConvertStringToColor("#6B4A2AFF");
        private static readonly Color RodOnBrass = Color.ConvertStringToColor("#2A1A0AFF");
        private static readonly Color RodOnEnamel = Color.ConvertStringToColor("#F4E6C8FF");
        private static readonly Color RodCrown = Color.ConvertStringToColor("#E8C870FF");

        // ------------------------------------------------------------ nasze widzety za celem

        private sealed class RodF
        {
            public string Key;
            public Widget W, T, T2, Host;
            public int Mode;            // 0 - prostokat celu + marginesy; 1 - staly rozmiar na srodku; 2 - staly rozmiar z lewej; 3 - z prawej
            public float L, Tp, R, B, Fw, Fh;
            public float TextW;         // > 0: cel to napis rozciagniety, wysrodkowany - prostokat zawezony do szerokosci napisu
        }

        private static readonly List<RodF> _rodF = new List<RodF>();

        /// <summary>Najblizszy zwykly widzet nad celem (ListPanel uklada dzieci - tlo nie moze byc jego dzieckiem); child - dziecko gospodarza z celem.</summary>
        private static Widget RodHost(Widget t, out Widget child)
        {
            child = t;
            var h = t != null ? t.ParentWidget : null;
            while (h != null && (h is ListPanel || Scr624Ctx.IsOurs(h))) { child = h; h = h.ParentWidget; }
            return h;
        }

        /// <summary>Nasz obrazek art w gospodarzu celu t (tuz przed galezia z celem - pod nim, nad wczesniejszym rodzenstwem, np. arkuszem listy),
        /// polozenie z prostokata celu (t2 - drugi cel, prostokat wspolny) co klatke (TickClan624).</summary>
        private static Widget RodFollow(Scr624Ctx c, string key, string art, Widget t, Widget t2, int mode, float l, float tp, float r, float b, float fw = 0f, float fh = 0f)
        {
            if (t == null) return null;
            Widget child;
            var host = RodHost(t, out child);
            if (host == null) return null;
            var w = c.InsertBg(host, key, art, 0f, 0f, 0f, 0f, 1f, Math.Max(0, host.GetChildIndex(child)));
            if (w == null) return null;
            if (w.WidthSizePolicy != SizePolicy.Fixed) w.WidthSizePolicy = SizePolicy.Fixed;
            if (w.HeightSizePolicy != SizePolicy.Fixed) w.HeightSizePolicy = SizePolicy.Fixed;
            if (w.HorizontalAlignment != HorizontalAlignment.Left) w.HorizontalAlignment = HorizontalAlignment.Left;
            if (w.VerticalAlignment != VerticalAlignment.Top) w.VerticalAlignment = VerticalAlignment.Top;
            RodF f = null;
            for (int i = 0; i < _rodF.Count; i++) if (_rodF[i].Key == key) { f = _rodF[i]; break; }
            if (f == null) { f = new RodF { Key = key }; _rodF.Add(f); }
            f.W = w; f.T = t; f.T2 = t2; f.Host = host; f.Mode = mode; f.L = l; f.Tp = tp; f.R = r; f.B = b; f.Fw = fw; f.Fh = fh;
            var tt = t as TextWidget;
            f.TextW = tt != null && t2 == null && tt.WidthSizePolicy == SizePolicy.StretchToParent ? TextUnitsW624(tt, tt.Text) : 0f;
            RodFollowNow(c, f);
            return w;
        }

        private static bool RodShown(Widget w, Widget stop)
        {
            for (int i = 0; i < 64 && w != null && !ReferenceEquals(w, stop); i++, w = w.ParentWidget) if (!w.IsVisible) return false;
            return w != null;
        }

        private static void RodFollowNow(Scr624Ctx c, RodF f)
        {
            var w = f.W;
            if (w == null || w.ParentWidget == null || f.T == null) return;
            bool vis = Geom624.Ok && RodShown(f.T, f.Host);
            float x0 = 0f, y0 = 0f, x1 = 0f, y1 = 0f;
            if (vis)
            {
                x0 = Geom624.PosX(f.T); y0 = Geom624.PosY(f.T); x1 = x0 + Geom624.SizeX(f.T); y1 = y0 + Geom624.SizeY(f.T);
                vis = x1 - x0 > 1f && y1 - y0 > 1f;
                if (vis && f.T2 != null && RodShown(f.T2, f.Host) && Geom624.SizeX(f.T2) > 1f)
                {
                    float a = Geom624.PosX(f.T2), b = Geom624.PosY(f.T2);
                    x0 = Math.Min(x0, a); y0 = Math.Min(y0, b);
                    x1 = Math.Max(x1, a + Geom624.SizeX(f.T2)); y1 = Math.Max(y1, b + Geom624.SizeY(f.T2));
                }
            }
            if (w.IsVisible != vis) w.IsVisible = vis;
            if (!vis) return;
            var ctx = w.Context;
            float k = ctx != null ? (w.DoNotUseCustomScale ? ctx.InverseScale : ctx.CustomInverseScale) : 1f;
            if (k <= 0f) k = 1f;
            float hx = Geom624.PosX(f.Host), hy = Geom624.PosY(f.Host);
            float tx = (x0 - hx) * k, ty = (y0 - hy) * k, tw = (x1 - x0) * k, th = (y1 - y0) * k;
            if (f.TextW > 1f && f.TextW < tw) { tx += (tw - f.TextW) * 0.5f; tw = f.TextW; }
            float W, H, ml, mt;
            if (f.Mode == 0) { W = tw + f.L + f.R; H = th + f.Tp + f.B; ml = tx - f.L; mt = ty - f.Tp; }
            else
            {
                W = f.Fw; H = f.Fh;
                mt = ty + (th - H) * 0.5f + f.Tp;
                if (f.Mode == 1) ml = tx + (tw - W) * 0.5f + f.L;
                else if (f.Mode == 2) ml = tx - W - f.L;
                else ml = tx + tw + f.L;
            }
            ml = (float)Math.Round(ml, 1); mt = (float)Math.Round(mt, 1); W = (float)Math.Round(W, 1); H = (float)Math.Round(H, 1);
            if (w.MarginLeft != ml) w.MarginLeft = ml;
            if (w.MarginTop != mt) w.MarginTop = mt;
            if (w.MarginRight != 0f) w.MarginRight = 0f;
            if (w.MarginBottom != 0f) w.MarginBottom = 0f;
            if (w.SuggestedWidth != W) w.SuggestedWidth = W;
            if (w.SuggestedHeight != H) w.SuggestedHeight = H;
        }

        // ------------------------------------------------------------ napisy: tekst z zapisem (kapitaliki, wielokropek)

        private static readonly Dictionary<TextWidget, string[]> _rodTxt = new Dictionary<TextWidget, string[]>();

        /// <summary>Pelny tekst gry (nasz skrocony/wersalikowy - z zapisu).</summary>
        private static string RodFull(TextWidget t)
        {
            string cur = t.Text ?? "";
            string[] rec;
            return _rodTxt.TryGetValue(t, out rec) && cur == rec[1] ? rec[0] : cur;
        }

        /// <summary>Tekst widzetu = ours (gra: full) z zapisem; wylaczenie wygladu przywraca pelny tekst gry (MemberOrig - takze po zmianie w grze).</summary>
        private static void RodPut(Scr624Ctx c, TextWidget t, string full, string ours)
        {
            if (t == null || full == null || ours == null) return;
            string[] rec;
            if (!_rodTxt.TryGetValue(t, out rec)) { rec = new string[2]; _rodTxt[t] = rec; }
            rec[0] = full; rec[1] = ours;
            if (c.PutMember(t, "Text", ours)) c.MemberOrig(t, "Text", full);
        }

        private static void RodUpper(Scr624Ctx c, TextWidget t)
        {
            if (t == null) return;
            string full = RodFull(t);
            if (full.Length == 0 || full.IndexOf('<') >= 0) return;   // napisy z <a>/<img> - bez zmian
            string up = full.ToUpperInvariant();
            if (up != full || _rodTxt.ContainsKey(t)) RodPut(c, t, full, up);
        }

        /// <summary>Napis w 1 linii: dluzszy niz maxW j. - skrocony z "..." (pelny tekst gry w zapisie).</summary>
        private static void RodFit(Scr624Ctx c, TextWidget t, float maxW)
        {
            if (t == null || maxW < 20f) return;
            string full = RodFull(t);
            if (full.Length == 0 || full.IndexOf('<') >= 0) return;
            string ours = full;
            if (TextUnitsW624(t, full) > maxW)
            {
                ours = "...";
                for (int n = full.Length - 1; n > 0; n--)
                {
                    string cand = full.Substring(0, n).TrimEnd() + "...";
                    if (TextUnitsW624(t, cand) <= maxW) { ours = cand; break; }
                }
            }
            if (ours != full || _rodTxt.ContainsKey(t)) RodPut(c, t, full, ours);
        }

        private static void RodFont(Scr624Ctx c, BrushWidget w, int size, Color? col)
        {
            var b = c.Own(w);
            if (b == null) return;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                if (size > 0 && st.FontSize != size) st.FontSize = size;
                if (col.HasValue && st.FontColor != col.Value) st.FontColor = col.Value;
            }
            PzStrip(b);
        }

        private static void RodForget()
        {
            _rodF.Clear();
            _rodTxt.Clear();
            _rodModelX.Clear();
            _rodFinSrc = null;   // 299r4: pozycje Finance liczone od nowa przy nastepnym otwarciu
            _rodFinT.Clear();
            _rodFinDailyV = null; _rodFinDailySeen = null; _rodFinDiagSig = null; _rodFinDiagN = 0;
            _rodFinW = null; _rodFinBad = 0; _rodFinLog = false; _rodGovCard = null; _rodFinSweeps = 0; _rodVmDirty = false; _rodVmWait = 0;
            for (int i = 0; i < _rodFadeBg.Length; i++) { _rodFadeBg[i] = null; _rodFadeList[i] = null; _rodFadeHost[i] = null; }
            _rodFadeN = 0;
            _rodOverlayReset.Clear();
            _rodPlateSeen.Clear();
            _clanModel = null;
            _clanHdrLists.Clear();
        }

        // ------------------------------------------------------------ gora

        /// <summary>Nazwa rodu: mosiezna tabliczka 52 j. (miejsce kartusza 540 j.) i dwa medaliony herbu 56 j. na jej koncach - pod napisem.</summary>
        private static void RodTitle(Scr624Ctx c, Widget name)
        {
            float W = name.SuggestedWidth, Hh = name.SuggestedHeight;
            if (W < 600f || Hh < 60f) return;
            float pw = 500f, side = (W - pw) * 0.5f, ph = 52f, top = 7f;
            c.InsertBg(name, "rod_title", "rod/title", side, top, side, Hh - top - ph, 1f, 0);
            const float md = 56f;
            float mt = top + (ph - md) * 0.5f, mb = Hh - mt - md;
            c.InsertBg(name, "rod_herb_l", "rod/medal_herb", side - md * 0.5f, mt, W - side - md * 0.5f, mb, 1f, 1);
            c.InsertBg(name, "rod_herb_r", "rod/medal_herb", W - side - md * 0.5f, mt, side - md * 0.5f, mb, 1f, 2);
        }

        private const float RodNameDown = 35f;     // 299r4 (R3-58): kartusz nazwy rodu nizej - srodek tabliczki (7 + 52/2 = 33 j.) na y = 68
        private const float RodTopGap = 24f;       // herb, portret lidera: 24 j. od gory ekranu (299r5 R4-64: r4 16 j. - na zdjeciach uciete)
        private const float RodShieldPad = 8f;     // rama tarczy herbu wystaje 8 j. poza herb

        private const float RodStripH = 20f;       // pas cwiekow na dole arrasu (zdjecie rod: y ok. 168-188 przy dole arrasu 188)

        /// <summary>299r4b (recenzja R3-58): o ile podniesc tabliczke LEADER, by jej dol (tekst + pad 4) byl 4 j. nad pasem cwiekow arrasu (dol
        /// TopPanel - 8 j. odstepu arrasu - RodStripH). Pomiar po ukladzie: dol zmierzony przy MarginTop cur przeliczony na wartosc bazowa mt0
        /// (bez hustania co przeglad). Nie wyzej niz 12 j. (tabliczka moze lekko wejsc na dolna krawedz ramy portretu, nigdy na pas).</summary>
        private static float RodLeaderLift(Scr624Ctx c, Widget top, TextWidget leader, float cur, float mt0)
        {
            if (!c.IntroDone || !Geom624.Ok || c.Root == null || Geom624.SizeY(leader) < 1f || Geom624.SizeY(top) < 1f) return 0f;
            float k = c.K, ry = Geom624.PosY(c.Root);
            float stripTop = (Geom624.PosY(top) + Geom624.SizeY(top) - ry) * k - 8f - RodStripH;
            float bot = (Geom624.PosY(leader) + Geom624.SizeY(leader) - ry) * k + 4f - cur + mt0;   // dol tabliczki przy mt0
            float over = bot - (stripTop - 4f);
            return over > 0.5f ? Math.Min(12f, (float)Math.Ceiling(over)) : 0f;
        }

        private static void RodTop(Scr624Ctx c, Widget top, Widget name)
        {
            // 299r4 (R3-58): nazwa rodu nizej (tabliczka cala pod gorna krawedzia ekranu), dol pola nazwy bez zmian - zakladki nietkniete
            if (name != null)
            {
                c.Put(name, F624.MT, c.Orig(name, F624.MT) + RodNameDown);
                c.Put(name, F624.SH, Math.Max(60f, c.Orig(name, F624.SH) - RodNameDown));
                RodTitle(c, name);   // tabliczka i medaliony od nowej wysokosci pola (ClanTop wolal RodTitle przed zmiana)
            }
            // portret lidera 16 j. od gory (gra: 0)
            var limg = c.FindByType(top, "ImageIdentifierWidget");
            var lbtn = limg != null ? limg.ParentWidget as ButtonWidget : null;
            if (lbtn != null) c.Put(lbtn, F624.MT, c.Orig(lbtn, F624.MT) + RodTopGap);
            // herb rodu (MaskedTextureWidget ClanBanner w przycisku edytora herbu) w tarczy (299r4 R3-60: maska tarczy zamiast poszarpanego
            // proporca) i w kutej ramie tarczy; gora ramy 16 j. od gory ekranu
            var all = c.All(top);
            _clanW.Clear();
            for (int i = 0; i < all.Count; i++) _clanW.Add(all[i]);
            TextWidget leader = null, tier = null;
            Widget sigBox = null, sigBanner = null;
            for (int i = 0; i < _clanW.Count; i++)
            {
                var w = _clanW[i];
                if (Scr624Ctx.IsType(w.GetType(), "MaskedTextureWidget") && w.ParentWidget is ButtonWidget && w.SuggestedWidth >= 80f)
                {
                    var bb = w.ParentWidget;
                    float bw = bb.SuggestedWidth, bh = bb.SuggestedHeight, mw = w.SuggestedWidth, mh = w.SuggestedHeight;
                    var shield = c.A.Get("rod/shield");
                    bool sh = shield != null && c.A.Get("rod/shield_frame") != null;
                    if (sh)
                    {
                        var mb = c.Own((BrushWidget)w);
                        if (mb != null) { RodMask(mb, shield); RodOverlayOn(c, (BrushWidget)w, mb); }   // 299r5 (R4-64): herb na masce tarczy (r4: biala tarcza)
                    }
                    if (bw > 1f && bh > 1f)
                    {
                        float pad = sh ? RodShieldPad : 9f;
                        float ml = (bw - mw) * 0.5f - pad, mt = (bh - mh) * 0.5f - pad;
                        c.InsertBg(bb, "rod_banner", sh ? "rod/shield_frame" : "rod/banner_frame", ml, mt, ml, mt, 1f, bb.ChildCount);
                        c.Put(bb, F624.PY, (float)Math.Round(RodTopGap + pad - (bh - mh) * 0.5f));   // gra -8: gora herbu pod nakladkami
                    }
                    // 299r3 (recenzja 1): medaliony przy nazwie rodu - klon PRAWDZIWEGO herbu (ta sama tekstura gry), nie stale godlo
                    if (name != null)
                    {
                        for (int s = 0; s < 2; s++)
                        {
                            var md = c.FindById(name, Scr624Ctx.OurPrefix + (s == 0 ? "rod_herb_l" : "rod_herb_r"));
                            if (md != null) c.RodBannerClone(md, s == 0 ? "rod_herb_cl" : "rod_herb_cr", w, 28f, 34f);
                        }
                    }
                    sigBox = bb; sigBanner = w;
                    continue;
                }
                var tw = w as TextWidget;
                if (tw == null || Scr624Ctx.IsOurs(tw)) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(tw));
                if (bn == "Clan.Leader.Text") leader = tw;
                else if (bn == "Clan.Renown.Text" && tier == null) tier = tw;   // pierwszy: "Clan Tier: 3" (liczby poziomow nizej w rzedzie paska)
            }
            // LEADER na mosieznej tabliczce 6 j. pod portretem (299r4 R3-58: w grze dol pasa - tabliczka nachodzila na zakladke Members)
            if (leader != null)
            {
                if (lbtn != null)
                {
                    c.PutVA(leader, VerticalAlignment.Top);
                    c.Put(leader, F624.MB, 0f);
                    float mt0 = c.Orig(lbtn, F624.MT) + RodTopGap + (lbtn.SuggestedHeight > 1f ? lbtn.SuggestedHeight : 130f) + 6f + 4f;   // + pad tabliczki 4
                    float cur = leader.MarginTop;
                    c.Put(leader, F624.MT, mt0 - RodLeaderLift(c, top, leader, cur, mt0));
                }
                c.InsertBgSibling(leader, "rod_leader", "rod/plate", 4f);
                RodFont(c, leader, 18, RodOnBrass);
                RodUpper(c, leader);
            }
            // CLAN TIER: 3 na tabliczce; liczby poziomow (3, 4) przy pasku na medalionach
            if (tier != null)
            {
                RodFollow(c, "rod_tier", "rod/plate", tier, null, 0, 34f, 4f, 34f, 4f);
                RodFont(c, tier, 22, RodOnBrass);
                RodUpper(c, tier);
                var back = c.FindById(top, "RenownProgressBackground");
                var row = back != null ? back.ParentWidget : null;
                for (int g = 0; g < 3 && row != null && !(row is ListPanel); g++) row = row.ParentWidget;   // rzad: liczba, pasek, liczba
                if (row != null)
                {
                    int n = 0;
                    for (int i = 0; i < row.ChildCount && n < 2; i++)
                    {
                        var nt = row.GetChild(i) as TextWidget;
                        if (nt == null || Scr624Ctx.IsOurs(nt)) continue;
                        RodFollow(c, "rod_tiernum" + n, "rod/medal", nt, null, 1, 0f, 1f, 0f, 0f, 32f, 32f);
                        RodFont(c, nt, 18, RodOnEnamel);
                        n++;
                    }
                }
            }
            if (sigBox != null && leader != null) RodSigil(c, sigBox, sigBanner, name, leader);   // 299r4b (recenzja R3-60): godlo zastepcze
            if (leader != null) RodTabsAfter(c, leader, tier);   // 299r4 (R3-58): zakladki za tabliczka LEADER, renoma w prawo
            _clanW.Clear();
        }

        // ------------------------------------------------------------ Finance

        private static void RodFinance(Scr624Ctx c, Widget fin)
        {
            // pelna wysokosc: od gory karty dolnej polowy (albo 16 j. pod blokiem namiestnika) do jej dolu
            var low = _clanLower;
            var p = fin.ParentWidget;
            if (c.IntroDone && Geom624.Ok && low != null && p != null && c.Alive(low) && Geom624.SizeY(low) > 1f)
            {
                float k = c.K;
                float lowTop = (Geom624.PosY(low) - Geom624.PosY(p)) * k, lowBot = lowTop + Geom624.SizeY(low) * k;
                float gt = ClanFinanceGovernorTop(c, fin);
                float topU = gt > ClanFinanceTop + 0.5f ? gt : lowTop + 2f;
                float h = (float)Math.Floor(lowBot - topU - 4f);
                if (h > 200f)
                {
                    c.Put(fin, F624.MT, Math.Max(0f, topU - fin.PositionYOffset));
                    c.Put(fin, F624.SH, h);
                }
            }
            TextWidget title = null;
            Widget daily = null, gold = null, expected = null;
            var all = c.All(fin);
            _clanW.Clear();
            for (int i = 0; i < all.Count; i++) _clanW.Add(all[i]);
            for (int i = 0; i < _clanW.Count; i++)
            {
                var tw = _clanW[i] as TextWidget;
                if (tw == null || Scr624Ctx.IsOurs(tw)) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(tw));
                if (bn == "Popup.Title.Text" && title == null) title = tw;
                else if (bn == "Clan.Finance.DailyChange.Text")
                {
                    if (daily == null) daily = tw.ParentWidget;
                    if (RodHasDigit(tw.Text)) _rodFinDailyV = tw;   // 299r4b: wartosc Daily Change - jej zmiana liczy pozycje od nowa (TickClan624)
                }
                else if (bn == "Clan.Finance.CurrentGold.Text")
                {
                    var r = tw.ParentWidget;
                    if (gold == null) gold = r;
                    else if (!ReferenceEquals(r, gold) && expected == null) expected = r;
                }
            }
            _clanW.Clear();
            if (title != null)
            {
                RodFollow(c, "rod_fin_title", "rod/plate", title, null, 1, 0f, 2f, 0f, 0f, 210f, 42f);
                RodFont(c, title, 24, RodOnBrass);
                RodUpper(c, title);
                var div = c.FindById(fin, "TitleDivider");
                if (div != null) c.Put(div, F624.Alpha, 0f);   // tabliczka zamiast kreski z romben
            }
            if (daily != null) RodFollow(c, "rod_fin_daily", "rod/hl", daily, null, 0, 10f, 6f, 6f, 6f);
            // 299r4 (R3-59): Stags/Expected w miejscu gry pod Daily Change w ramce atramentu (r3 spychal je na dol kolumny - poza MaxHeight 645 j.
            // listy gry: na zdjeciu rod wierszy nie bylo); pusta czesc kolumny - pozycje dochodow i wydatkow z modelu finansow gry
            if (gold != null)
            {
                float mt0 = c.Orig(gold, F624.MT);
                if (Math.Abs(gold.MarginTop - mt0) > 0.5f) c.Put(gold, F624.MT, mt0);
                RodFollow(c, "rod_fin_box", "rod/box", gold, expected, 0, 10f, 8f, 6f, 8f);
                RodFinSources(c, fin, gold, expected);
            }
            RodFinOrder(c, fin);
            // 299r4b (recenzja R3-59): Finance rysowany nad dolna polowa - puste pole kolumny przepuszcza mysz do widzetow pod nim (napisy gry
            // i tak maja IsEnabled=false; podpowiedz Daily Change to osobny HintWidget - dalej dziala). Z zapisem.
            if (!fin.DoNotAcceptEvents) c.PutMember(fin, "DoNotAcceptEvents", true);
            RodFinDiag(c, fin);
        }

        private static bool RodHasDigit(string t)
        {
            if (string.IsNullOrEmpty(t)) return false;
            for (int i = 0; i < t.Length; i++) if (t[i] >= '0' && t[i] <= '9') return true;
            return false;
        }

        private static TextWidget _rodFinDailyV;
        private static string _rodFinDailySeen;
        private static string _rodFinDiagSig;
        private static int _rodFinDiagN;

        /// <summary>299r4b (recenzja R3-59): dowod przyczyny - stan kolumny Finance w logu przy kazdej zmianie (zakladka, widocznosc, alfa, rozmiar,
        /// kolejnosc rysowania, nasz pergamin) i widzety dolnej polowy z obrazkiem, ktore leza na srodku kolumny i sa rysowane PO niej (kandydaci
        /// na zaslone). Najwyzej 16 linii na otwarcie ekranu; liczone tylko przy zmianie podpisu stanu (przeglad co 0,5 s).</summary>
        private static void RodFinDiag(Scr624Ctx c, Widget fin)
        {
            if (_rodFinDiagN >= 16 || !c.IntroDone || !Geom624.Ok) return;
            var p = fin.ParentWidget;
            var low = _clanLower;
            bool chain = true;
            for (var w = fin; w != null && !ReferenceEquals(w, c.Root); w = w.ParentWidget) if (!w.IsVisible) { chain = false; break; }
            var sheet = c.FindById(fin, Scr624Ctx.OurPrefix + "finance");
            float k = c.K;
            int fi = p != null ? p.GetChildIndex(fin) : -1, li = p != null && low != null ? p.GetChildIndex(low) : -1;
            string sig = "tab=" + _clanTabMask + " vis=" + fin.IsVisible + " chain=" + chain + " a=" + fin.AlphaFactor.ToString("0.00")
                + " rect=" + Math.Round((Geom624.PosX(fin) - Geom624.PosX(c.Root)) * k) + "," + Math.Round((Geom624.PosY(fin) - Geom624.PosY(c.Root)) * k)
                + " " + Math.Round(Geom624.SizeX(fin) * k) + "x" + Math.Round(Geom624.SizeY(fin) * k)
                + " idx=" + fi + "/low=" + li + " sheet=" + (sheet == null ? "brak" : sheet.IsVisible + "/" + sheet.AlphaFactor.ToString("0.00"));
            if (sig == _rodFinDiagSig) return;
            _rodFinDiagSig = sig;
            _rodFinDiagN++;
            string cover = "";
            if (low != null && c.Alive(low) && Geom624.SizeX(fin) > 1f && fi >= 0 && li > fi)
            {
                float cx = Geom624.PosX(fin) + Geom624.SizeX(fin) * 0.5f, cy = Geom624.PosY(fin) + Geom624.SizeY(fin) * 0.5f;
                var all = c.All(low);
                int n = 0;
                for (int i = 0; i < all.Count && n < 4; i++)
                {
                    var w = all[i];
                    if (w == null || !w.IsVisible || w.AlphaFactor < 0.05f || Scr624Ctx.IsOurs(w)) continue;
                    if (w.Sprite == null && !(w is BrushWidget)) continue;
                    float x = Geom624.PosX(w), y = Geom624.PosY(w);
                    if (cx < x || cy < y || cx > x + Geom624.SizeX(w) || cy > y + Geom624.SizeY(w)) continue;
                    if (!RodShown(w, low)) continue;
                    cover += " " + (w.Id ?? w.GetType().Name) + (w.Sprite != null ? "[" + w.Sprite.Name + "]" : "");
                    n++;
                }
            }
            Log.Info(P + "rod: Finance " + sig + (cover.Length > 0 ? " zaslona?" + cover : (li > fi ? " zaslona: brak" : " (Finance nad dolna polowa)")));
        }

        /// <summary>299r4 (R3-59): Finance (w prefabie PIERWSZE dziecko ekranu - pod dolna polowa) rysowany po dolnej polowie: na zdjeciu
        /// rod-czlonkowie kolumny Finance nie bylo (zakryta warstwa dolnej polowy). Karty szczegolow koncza sie 336 j. od prawej (ClanDetailRight) -
        /// Finance niczego nie zakrywa. Wyjatek BK Court: jego karta siega 24 j. od prawej - tam kolejnosc gry. Z zapisem (PutSibling) -
        /// wylaczenie wygladu przywraca kolejnosc gry. Wolane przy kazdym przegladzie (zmiana zakladki - przeglad od razu, TickClan624).</summary>
        private static void RodFinOrder(Scr624Ctx c, Widget fin)
        {
            var low = _clanLower;
            var p = fin.ParentWidget;
            if (low == null || p == null || !ReferenceEquals(low.ParentWidget, p) || !c.Alive(low)) return;
            var court = c.FindById(low, "ClanCourtWidget");
            bool courtVis = court != null && court.IsVisible && RodShown(court, low);
            int fi = p.GetChildIndex(fin), li = p.GetChildIndex(low);
            if (fi < 0 || li < 0) return;
            if (!courtVis && fi < li) c.PutSibling(fin, li);        // za dolna polowa (ona o jedno miejsce wyzej)
            else if (courtVis && fi > li) c.PutSibling(fin, li);    // przed dolna polowa (jak w grze)
        }

        private static string _rodFinHead;

        /// <summary>299r4b (recenzja): naglowek pozycji przez TextObject (klucz arm299_fin_sources - do tlumaczenia w module), kapitalikami.</summary>
        private static string RodFinHeadText()
        {
            if (_rodFinHead == null)
            {
                string t;
                try { t = new TaleWorlds.Localization.TextObject("{=arm299_fin_sources}Daily Sources").ToString(); } catch { t = "Daily Sources"; }
                _rodFinHead = string.IsNullOrEmpty(t) ? "DAILY SOURCES" : t.ToUpperInvariant();
            }
            return _rodFinHead;
        }

        private const int RodFinMax = 14;
        private const float RodFinRow = 24f;
        private static List<KeyValuePair<string, float>> _rodFinSrc;
        private static readonly List<TextWidget> _rodFinT = new List<TextWidget>();
        private static bool _rodFinErrLogged;

        /// <summary>Pozycje dochodow i wydatkow rodu (ClanFinanceModel gry z opisami - te same linie co podpowiedz Daily Change), raz na otwarcie
        /// ekranu: suma po nazwie, od najwiekszej wartosci bezwzglednej.</summary>
        private static void RodFinLoad()
        {
            _rodFinSrc = new List<KeyValuePair<string, float>>();
            try
            {
                var clan = TaleWorlds.CampaignSystem.Clan.PlayerClan;
                var camp = TaleWorlds.CampaignSystem.Campaign.Current;
                var m = camp != null && camp.Models != null ? camp.Models.ClanFinanceModel : null;
                if (clan == null || m == null) return;
                var sums = new Dictionary<string, float>(StringComparer.Ordinal);
                var order = new List<string>();
                RodFinAdd(m.CalculateClanIncome(clan, true, false, false), 1f, sums, order);
                var exp = m.CalculateClanExpenses(clan, true, false, false);
                RodFinAdd(exp, exp.ResultNumber > 0.5f ? -1f : 1f, sums, order);   // wydatki zawsze ujemne
                for (int i = 0; i < order.Count; i++)
                {
                    float v = sums[order[i]];
                    if (Math.Abs(v) >= 0.5f) _rodFinSrc.Add(new KeyValuePair<string, float>(order[i], v));
                }
                _rodFinSrc.Sort((a, b) => Math.Abs(b.Value).CompareTo(Math.Abs(a.Value)));
            }
            catch (Exception e)
            {
                if (!_rodFinErrLogged) { _rodFinErrLogged = true; Log.Info(P + "rod: pozycje Finance - blad modelu finansow (" + e.GetType().Name + ": " + e.Message + ") - kolumna bez pozycji."); }
            }
        }

        private static void RodFinAdd(TaleWorlds.CampaignSystem.ExplainedNumber en, float sgn, Dictionary<string, float> sums, List<string> order)
        {
            var lines = en.GetLines();
            if (lines == null) return;
            for (int i = 0; i < lines.Count; i++)
            {
                string n = lines[i].name;
                if (string.IsNullOrEmpty(n)) continue;
                n = n.Trim();
                if (n.Length == 0) continue;
                float v;
                if (!sums.TryGetValue(n, out v)) { order.Add(n); v = 0f; }
                sums[n] = v + lines[i].number * sgn;
            }
        }

        /// <summary>Pusta czesc kolumny Finance: naglowek "DAILY SOURCES" z ornamentami i wiersze nazwa / wartosc (dochod zielenia, wydatek rubryka),
        /// 24 j. pod Expected, tyle wierszy, ile miesci kolumna (16 j. od dolu). Nasze napisy (klon pedzla Stags) - wylaczenie wygladu je odpina.</summary>
        private static void RodFinSources(Scr624Ctx c, Widget fin, Widget gold, Widget expected)
        {
            Widget last = expected ?? gold;
            TextWidget srcT = null;
            for (int i = 0; i < gold.ChildCount && srcT == null; i++) srcT = gold.GetChild(i) as TextWidget;
            if (srcT == null || fin is ListPanel || !c.IntroDone || !Geom624.Ok || Geom624.SizeY(last) < 1f || Geom624.SizeY(fin) < 1f) return;
            if (_rodFinSrc == null) RodFinLoad();
            var br = c.GameBrush(srcT);
            if (br == null) return;
            float k = c.K;
            float y0 = (float)Math.Ceiling((Geom624.PosY(last) + Geom624.SizeY(last) - Geom624.PosY(fin)) * k + 24f);
            float W = fin.SuggestedWidth > 1f ? fin.SuggestedWidth : ClanFinanceWidth;
            int rows = (int)Math.Floor((fin.SuggestedHeight - y0 - 34f - 16f) / RodFinRow);
            int n = Math.Max(0, Math.Min(Math.Min(rows, RodFinMax), _rodFinSrc.Count));
            var hd = c.RodText(fin, "rod_fin_hd", br, 18, RodHead, 16f, y0, 16f, 28f);
            if (hd != null)
            {
                string hdTxt = RodFinHeadText();
                if (hd.Text != hdTxt) hd.Text = hdTxt;
                if (hd.IsVisible != (n > 0)) hd.IsVisible = n > 0;
                if (n > 0)
                {
                    RodFollow(c, "rod_fin_hl", "rod/orn", hd, null, 2, 10f, 0f, 0f, 0f, 28f, 12f);
                    RodFollow(c, "rod_fin_hr", "rod/orn_r", hd, null, 3, 10f, 0f, 0f, 0f, 28f, 12f);
                }
            }
            float nameW = W - 16f - 96f;
            string pn = Scr624Ctx.OurPrefix + "rod_fin_n", pv = Scr624Ctx.OurPrefix + "rod_fin_v";
            for (int i = 0; i < RodFinMax; i++)
            {
                if (i >= n)
                {
                    for (int q = 0; q < _rodFinT.Count; q++)
                    {
                        var t = _rodFinT[q];
                        if (t != null && t.IsVisible && (t.Id == pn + i || t.Id == pv + i)) t.IsVisible = false;
                    }
                    continue;
                }
                var kv = _rodFinSrc[i];
                float y = y0 + 34f + i * RodFinRow;
                var col = kv.Value >= 0f ? Ink624.Green : Ink624.Rubric;
                var nt = c.RodText(fin, "rod_fin_n" + i, br, 15, Ink624.Text, 16f, y, 96f, RodFinRow);
                var vt = c.RodText(fin, "rod_fin_v" + i, br, 15, col, W - 96f, y, 16f, RodFinRow);
                if (nt != null)
                {
                    RodTextAlign(nt, TextHorizontalAlignment.Left, Ink624.Text);
                    string txt = kv.Key;
                    if (TextUnitsW624(nt, txt) > nameW)
                    {
                        string cut = "...";
                        for (int L = txt.Length - 1; L > 0; L--) { string cand = txt.Substring(0, L).TrimEnd() + "..."; if (TextUnitsW624(nt, cand) <= nameW) { cut = cand; break; } }
                        txt = cut;
                    }
                    if (nt.Text != txt) nt.Text = txt;
                    if (!nt.IsVisible) nt.IsVisible = true;
                    if (!_rodFinT.Contains(nt)) _rodFinT.Add(nt);
                }
                if (vt != null)
                {
                    RodTextAlign(vt, TextHorizontalAlignment.Right, col);
                    int r = (int)Math.Round(kv.Value);
                    string txt = (r > 0 ? "+ " : r < 0 ? "- " : "") + Math.Abs(r).ToString();
                    if (vt.Text != txt) vt.Text = txt;
                    if (!vt.IsVisible) vt.IsVisible = true;
                    if (!_rodFinT.Contains(vt)) _rodFinT.Add(vt);
                }
            }
        }

        /// <summary>Wyrownanie i kolor naszego napisu (klon pedzla z RodText - nasz, bez zapisu).</summary>
        private static void RodTextAlign(TextWidget t, TextHorizontalAlignment a, Color col)
        {
            var b = t.ReadOnlyBrush;
            if (b == null) return;
            if (b.TextHorizontalAlignment != a) b.TextHorizontalAlignment = a;
            foreach (var st in b.Styles) if (st != null && st.FontColor != col) st.FontColor = col;
        }

        private static readonly Color RodSigilCol = Color.ConvertStringToColor("#D9B464FF");   // mosiadz na czerwieni / emalii
        private static readonly string[] RodSigilSkip = { "house", "clan", "dom", "rod", "of", "the" };

        /// <summary>299r4b (recenzja R3-60): herb rodu gracza bez godla (BannerDataList = samo tlo) - tarcza i medaliony przy nazwie byly pustym
        /// czerwonym polem. Wtedy inicjal rodu (pierwsza litera nazwy bez "House/Clan") mosiadzem na srodku tarczy i obu medalionow - nasze
        /// napisy (klon pedzla LEADER), schowane, gdy herb ma godlo (np. po edycji herbu). Wylaczenie wygladu odpina je z innymi tlami.</summary>
        private static void RodSigil(Scr624Ctx c, Widget box, Widget banner, Widget name, TextWidget src)
        {
            string ini = RodBareInitial();
            var br = c.GameBrush(src);
            if (br == null) return;
            bool on = ini != null;
            float bh = box.SuggestedHeight > 1f ? box.SuggestedHeight : 120f;
            float mh = banner != null && banner.SuggestedHeight > 1f ? banner.SuggestedHeight : bh;
            int fs = Math.Max(28, Math.Min(72, (int)Math.Round(mh * 0.5f)));
            float th = fs * 1.3f;
            var t = c.RodText(box, "rod_sigil", br, fs, RodSigilCol, 0f, (float)Math.Round((bh - th) * 0.5f), 0f, th);
            if (t != null)
            {
                if (on && t.Text != ini) t.Text = ini;
                if (t.IsVisible != on) t.IsVisible = on;
            }
            if (name == null) return;
            for (int s2 = 0; s2 < 2; s2++)
            {
                var md = c.FindById(name, Scr624Ctx.OurPrefix + (s2 == 0 ? "rod_herb_l" : "rod_herb_r"));
                if (md == null) continue;
                float h2 = md.SuggestedHeight > 1f ? md.SuggestedHeight : 56f;
                var m2 = c.RodText(md, s2 == 0 ? "rod_sigil_l" : "rod_sigil_r", br, 24, RodSigilCol, 0f, (float)Math.Round((h2 - 32f) * 0.5f), 0f, 32f);
                if (m2 == null) continue;
                if (on && m2.Text != ini) m2.Text = ini;
                if (m2.IsVisible != on) m2.IsVisible = on;
            }
        }

        /// <summary>299r5 (R4-64): herb bez widocznego godla - samo tlo (1 wpis) albo kazdy znak w kolorze tla (oba kolory jak tlo) lub mniejszy niz
        /// 4 j. Gracz z pustym czerwonym herbem (zdjecia r4: "Karda") dostaje inicjal - zastepczy herb nigdy pusty.</summary>
        private static bool RodBareBanner(TaleWorlds.Core.Banner b)
        {
            if (b == null || b.BannerDataList == null || b.BannerDataList.Count == 0) return true;
            var bg = b.BannerDataList[0];
            for (int i = 1; i < b.BannerDataList.Count; i++)
            {
                var d = b.BannerDataList[i];
                if (d == null) continue;
                if (Math.Abs(d.Size.x) < 4f || Math.Abs(d.Size.y) < 4f) continue;
                if (d.ColorId == bg.ColorId && (d.ColorId2 == bg.ColorId || d.ColorId2 == bg.ColorId2)) continue;
                return false;
            }
            return true;
        }

        private static readonly HashSet<Widget> _rodOverlayReset = new HashSet<Widget>();
        private static FieldInfo _rodFTexCache;
        private static bool _rodTexCacheTried;

        /// <summary>299r5 (R4-64): biala tarcza r4 - MaskedTextureWidget ustawia OverlayMethod CoverWithTexture tylko przy ZMIANIE tekstury
        /// (_textureCache), na pedzlu, ktory wtedy ma. Po wylaczeniu i ponownym nalozeniu wygladu (zdjecia -off) nasz nowy klon pedzla nie dostawal
        /// nakladki - maska (biala tarcza) bez herbu. Teraz CoverWithTexture na naszym klonie (pedzel gry nietkniety), a pamiec tekstury widzetu wyzerowana raz
        /// na widzet (nastepne rysowanie przelicza nakladke na biezacym pedzlu).</summary>
        private static void RodOverlayOn(Scr624Ctx c, BrushWidget w, Brush mine)
        {
            // 299r5b (recenzja): tylko nasz klon pedzla - wspolny pedzel gry bez zmian (po wylaczeniu wygladu nic do cofania)
            if (mine != null && mine.DefaultLayer != null && mine.DefaultLayer.OverlayMethod != BrushOverlayMethod.CoverWithTexture) mine.DefaultLayer.OverlayMethod = BrushOverlayMethod.CoverWithTexture;
            if (_rodOverlayReset.Contains(w)) return;
            _rodOverlayReset.Add(w);
            if (!_rodTexCacheTried)
            {
                _rodTexCacheTried = true;
                try { _rodFTexCache = typeof(MaskedTextureWidget).GetField("_textureCache", BindingFlags.Instance | BindingFlags.NonPublic); } catch { _rodFTexCache = null; }
                if (_rodFTexCache == null) Log.Info(P + "rod: MaskedTextureWidget._textureCache nie istnieje - nakladka herbu tylko przez OverlayMethod (R4-64).");
            }
            try { if (_rodFTexCache != null) _rodFTexCache.SetValue(w, null); } catch { }
        }

        // ------------------------------------------------------------ 299r5 (R4-65): Finance - straz co klatke

        private static Widget _rodFinW;
        private static int _rodFinBad;
        private static bool _rodFinLog;

        /// <summary>Kolumna Finance musi byc na kazdej zakladce: widoczna, z naszym pergaminem, na ekranie (VisualDefinition gry konczy na
        /// PositionXOffset 0). Zdjecie r4 rod-czlonkowie: kolumny nie bylo, choc log przegladu pokazywal ja widoczna - stan psul sie miedzy
        /// przegladami (odswiezenie modelu gry, przelaczenie wygladu). Gdy stan zly 20 klatek z rzedu: przeglad od razu, a gdy kolumna zostala
        /// poza ekranem po animacji - PositionXOffset 0 (cel animacji gry). Kolumna schowana przez gre - bez zmian. Log raz na otwarcie.</summary>
        private static void RodFinGuard(Scr624Ctx c)
        {
            var fin = _rodFinW;
            if (fin == null || !c.IntroDone || !c.Alive(fin) || c.Root == null) { _rodFinBad = 0; return; }
            var sheet = c.FindById(fin, Scr624Ctx.OurPrefix + "finance");
            bool off = false;
            if (Geom624.Ok && Geom624.SizeX(c.Root) > 1f && Geom624.SizeX(fin) > 1f)
                off = Geom624.PosX(fin) + Geom624.SizeX(fin) * 0.5f > Geom624.PosX(c.Root) + Geom624.SizeX(c.Root);
            if (!fin.IsVisible) { _rodFinBad = 0; return; }   // schowany przez gre (zakladka bez Finance) - przebudowa i tak po RefreshValues VM (RodVmRefreshPost)
            bool bad = fin.AlphaFactor < 0.05f || sheet == null || !sheet.IsVisible || off;
            if (!bad) { _rodFinBad = 0; return; }
            if (++_rodFinBad < 20) return;
            _rodFinBad = 0;
            // 299r5b (recenzja): najwyzej RodFinMaxSweeps przegladow na otwarcie - stan zly na stale (brak "sheet" w atlasie, szeroki monitor)
            // nie moze przegladac calego ekranu 3 razy na sekunde
            if (_rodFinSweeps >= RodFinMaxSweeps) return;
            _rodFinSweeps++;
            if (!_rodFinLog)
            {
                _rodFinLog = true;
                Log.Info(P + "rod: Finance zniknal (vis=" + fin.IsVisible + " a=" + fin.AlphaFactor.ToString("0.00") + " arkusz=" + (sheet == null ? "brak" : sheet.IsVisible.ToString())
                    + " poza ekranem=" + off + " PX=" + fin.PositionXOffset.ToString("0") + ") - przeglad od razu (R4-65).");
            }
            // PositionXOffset 0 = cel animacji VisualDefinition RightPanel gry (stan otwarty), nie nasza wartosc: bez zapisu celowo - przywrocenie
            // zapisanej wartosci gry (300, start animacji) wypchneloby kolumne za ekran takze bez stylu B. Ustawienie raz na przeglad (limit wyzej).
            if (off && fin.VisualDefinition != null && Math.Abs(fin.PositionXOffset) > 1f) fin.PositionXOffset = 0f;
            c.Resweep = true;
        }

        private const int RodFinMaxSweeps = 3;
        private static int _rodFinSweeps;

        // ------------------------------------------------------------ 299r5b (R4-65): przebudowa Finance po kazdym odswiezeniu VM rodu

        private static volatile bool _rodVmDirty;
        private static bool _rodVmTried;
        private static int _rodVmWait;

        /// <summary>Postfiks na ClanManagementVM.RefreshValues / RefreshCategoryValues / RefreshDailyValues (wpiety leniwie przy pierwszym otwarciu
        /// ekranu rodu, nie w OnSubModuleLoad): flaga, a w TickClan624 przeglad (Finance budowany w kazdym przegladzie, niezaleznie od zakladki
        /// i widocznosci). Najwyzej raz na 10 klatek. Brak metody (inna wersja gry) - log raz, jak dotad (straz RodFinGuard).</summary>
        private static void RodVmHook()
        {
            if (_rodVmTried) return;
            _rodVmTried = true;
            try
            {
                Type t = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try { t = asm.GetType("TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement.ClanManagementVM", false); } catch { t = null; }
                    if (t != null) break;
                }
                if (t == null) { Log.Info(P + "rod: brak ClanManagementVM - Finance tylko przez straz (R4-65)."); return; }
                var h = new HarmonyLib.Harmony("com.jeff.armoury.rod299r5");
                var post = new HarmonyLib.HarmonyMethod(typeof(ScreenSkin624), nameof(RodVmRefreshPost));
                int n = 0;
                foreach (var name in new[] { "RefreshValues", "RefreshCategoryValues", "RefreshDailyValues" })
                {
                    var m = t.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                    if (m == null || m.IsAbstract) continue;
                    h.Patch(m, postfix: post);
                    n++;
                }
                Log.Info(P + "rod: przebudowa Finance po odswiezeniu ClanManagementVM (metod: " + n + ", R4-65).");
            }
            catch (Exception e) { Log.Error("ScreenSkin624.RodVmHook", e); }
        }

        private static void RodVmRefreshPost() { _rodVmDirty = true; }

        private static void RodVmTick(Scr624Ctx c)
        {
            if (_rodVmWait > 0) { _rodVmWait--; return; }
            if (!_rodVmDirty) return;
            _rodVmDirty = false;
            _rodVmWait = 10;
            if (c.IntroDone) c.Resweep = true;
        }

        // ------------------------------------------------------------ 299r5 (R4-66): zanik list, portrety partii, namiestnik, Profit

        private static readonly Widget[] _rodFadeBg = new Widget[ClanMaxFollow];
        private static readonly Widget[] _rodFadeList = new Widget[ClanMaxFollow];
        private static readonly Widget[] _rodFadeHost = new Widget[ClanMaxFollow];
        private static int _rodFadeN;
        private static Widget _rodGovCard;
        private static readonly Color RodOchre = Color.ConvertStringToColor("#A8833EFF");

        /// <summary>Zanik 24 j. u dolu listy (nad wierszami): szerokosc listy bez suwaka (16 j.), dol 6 j. nad dolem listy (rama).</summary>
        private static void RodFadeFollow(Widget fd, Widget list, Widget host)
        {
            if (fd == null || fd.ParentWidget == null || list == null || host == null || !Geom624.Ok) return;
            var ctx = list.Context;
            float k = ctx != null ? (list.DoNotUseCustomScale ? ctx.InverseScale : ctx.CustomInverseScale) : 1f;
            if (k <= 0f) k = 1f;
            float sx = Geom624.SizeX(list), sy = Geom624.SizeY(list);
            bool vis = list.IsVisible && list.ParentWidget != null && list.ParentWidget.IsVisible && sx > 1f && sy > 60f;
            if (fd.IsVisible != vis) fd.IsVisible = vis;
            if (!vis) return;
            float ml = (float)Math.Round((Geom624.PosX(list) - Geom624.PosX(host)) * k, 1);
            float mt = (float)Math.Round((Geom624.PosY(list) + sy - Geom624.PosY(host)) * k - 24f - 6f, 1);
            float w = (float)Math.Round(sx * k - 16f, 1);
            if (fd.MarginLeft != ml) fd.MarginLeft = ml;
            if (fd.MarginTop != mt) fd.MarginTop = mt;
            if (fd.SuggestedWidth != w) fd.SuggestedWidth = w;
            if (fd.SuggestedHeight != 24f) fd.SuggestedHeight = 24f;
            if (fd.AlphaFactor != list.AlphaFactor) fd.AlphaFactor = list.AlphaFactor;
        }

        /// <summary>Portrety czlonkow partii (komorki HeroMembersListPanel) w mosieznej ramce slotu 2 j. wokol portretu.</summary>
        private static void RodMemberFrames(Scr624Ctx c, Widget list, int idx)
        {
            if (c.A.Get("rod/slot_rim") == null) return;
            int n = 0;
            for (int i = 0; i < list.ChildCount && n < 12; i++)
            {
                var cell = list.GetChild(i);
                if (cell == null || Scr624Ctx.IsOurs(cell)) continue;
                var img = c.FindByType(cell, "ImageIdentifierWidget");
                if (img == null) continue;
                RodFollow(c, "rod_pm" + idx + "_" + n, "rod/slot_rim", img, null, 0, 2f, 2f, 2f, 2f);
                n++;
            }
        }

        /// <summary>Lenna: okno listy zysku (ClipRect gry - stale 320 j.) do wysokosci pozycji (najwyzej 320 j.) - kreska i Profit zaraz pod
        /// ostatnia pozycja, jako wiersz sumy (r4: Profit sam w pustce u dolu karty).</summary>
        private static void RodProfitClip(Scr624Ctx c, Widget inner)
        {
            var clip = inner.ParentWidget;
            if (clip == null || clip.Id != "ClipRect" || clip.HeightSizePolicy != SizePolicy.Fixed || !Geom624.Ok || !inner.IsVisible) return;
            float h = Geom624.SizeY(inner) * c.K;
            if (h < 1f) return;
            float max = c.Orig(clip, F624.SH);
            c.Put(clip, F624.SH, (float)Math.Ceiling(Math.Max(40f, Math.Min(max, h + 8f))));
        }

        /// <summary>Lenna i BK domena: blok namiestnika (Governor, portret, imie) na karcie ciemnej skory szerokosci kolumny Finance, wysrodkowany
        /// nad nia (r4: karta poza rama, wezsza, nad "Finance"). Finance 24 j. pod karta (ClanFinanceGovernorTop). Przesuniecie z zapisem.</summary>
        private static void RodGovCard(Scr624Ctx c, ListPanel block)
        {
            float pad = 12f;
            var fin = _rodFinW;
            if (fin != null && c.IntroDone && Geom624.Ok && c.Alive(fin) && fin.IsVisible && block.IsVisible && Geom624.SizeX(block) > 1f && Geom624.SizeX(fin) > 1f)
            {
                float k = c.K;
                float mr0 = c.Orig(block, F624.MR);
                float bw = Geom624.SizeX(block) * k;
                float bcx = Geom624.PosX(block) + Geom624.SizeX(block) * 0.5f;
                float bcx0 = bcx + (block.MarginRight - mr0) / k;   // srodek bloku przy MarginRight gry
                float fcx = Geom624.PosX(fin) + Geom624.SizeX(fin) * 0.5f;
                float d = (fcx - bcx0) * k;
                if (block.HorizontalAlignment == HorizontalAlignment.Right && Math.Abs(d) < 300f) c.Put(block, F624.MR, (float)Math.Round(mr0 - d));
                float fw = Geom624.SizeX(fin) * k;
                pad = Math.Max(12f, (float)Math.Floor((fw - bw) * 0.5f));
            }
            _rodGovCard = RodFollow(c, "rod_gov", "rod/card", block, null, 0, pad, 8f, pad, 8f);
        }

        private static void RodTintBrush(Scr624Ctx c, BrushWidget w, Color col)
        {
            var b = c.Own(w);
            if (b == null) return;
            foreach (var l in b.Layers) if (l != null && l.Color != col) l.Color = col;
            foreach (var st in b.Styles) { if (st == null) continue; foreach (var sl in st.GetLayers()) if (sl != null && sl.Color != col) sl.Color = col; }
        }

        /// <summary>Inicjal rodu gracza, gdy jego herb nie ma WIDOCZNEGO godla; inaczej null (299r5 R4-64: RodBareBanner).</summary>
        private static string RodBareInitial()
        {
            try
            {
                var clan = TaleWorlds.CampaignSystem.Clan.PlayerClan;
                var b = clan != null ? clan.Banner : null;
                if (!RodBareBanner(b)) return null;
                string n = clan.Name != null ? clan.Name.ToString() : null;
                if (string.IsNullOrEmpty(n)) return null;
                var parts = n.Split(' ');
                for (int i = 0; i < parts.Length; i++)
                {
                    string p = parts[i].Trim();
                    if (p.Length == 0 || Array.IndexOf(RodSigilSkip, p.ToLowerInvariant()) >= 0) continue;
                    for (int j = 0; j < p.Length; j++) if (char.IsLetter(p[j])) return char.ToUpperInvariant(p[j]).ToString();
                }
            }
            catch { }
            return null;
        }

        /// <summary>299r4 (R3-60): maska herbu - tarcza (rod/shield) w warstwie Default pedzla MaskedTextureWidget (gra: poszarpany proporzec
        /// Clan.TornBanner; tekstura herbu z gry nakladana na maske - CoverWithTexture). Nasz klon pedzla (Own) - wylaczenie oddaje pedzel gry.</summary>
        private static void RodMask(Brush b, Sprite s)
        {
            var dl = b.DefaultLayer;
            string ln = dl != null ? dl.Name : "Default";
            if (dl != null && !ReferenceEquals(dl.Sprite, s)) dl.Sprite = s;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                var l = st.GetLayer(ln);
                if (l != null && !ReferenceEquals(l.Sprite, s)) l.Sprite = s;
            }
        }

        /// <summary>299r4 (R3-58): zakladki zaczynaja sie 16 j. za prawa krawedzia tabliczki LEADER (gra: rzad zakladek wysrodkowany - Members
        /// zachodzila na tabliczke); grupa renomy (CLAN TIER, pasek, medaliony 3/4) przesunieta w prawo, gdy zakladki do niej dochodza (22 j.
        /// odstepu: medalion wystaje ok. 10 j. poza liczbe). Pomiar po ukladzie (px -> j.), przesuniecia z zapisem.</summary>
        private static void RodTabsAfter(Scr624Ctx c, TextWidget leader, TextWidget tier)
        {
            var tl = _clanTabsN > 0 && _clanTabs[0] != null ? _clanTabs[0].ParentWidget as ListPanel : null;
            if (tl == null || leader == null) return;
            // zakladki 8 j. wezsze (rzad 40 j. krotszy z obu stron po 20) - miejsce na przesuniecie bez wchodzenia na grupe renomy
            for (int i = 0; i < _clanTabsN; i++)
            {
                var tb = _clanTabs[i];
                if (tb == null || !ReferenceEquals(tb.ParentWidget, tl)) continue;
                float w0 = c.Orig(tb, F624.SW);
                if (w0 > 160f) c.Put(tb, F624.SW, w0 - 8f);
            }
            if (!c.IntroDone || !Geom624.Ok || Geom624.SizeX(tl) < 1f || Geom624.SizeX(leader) < 1f) return;
            float k = c.K;
            if (k <= 0f) return;
            float px0 = c.Orig(tl, F624.PX);
            float baseL = Geom624.PosX(tl) - (tl.PositionXOffset - px0) / k;
            float baseR = baseL + Geom624.SizeX(tl);
            float want = Geom624.PosX(leader) + Geom624.SizeX(leader) + (4f + 16f) / k;   // prawa krawedz tabliczki (pad 4) + 16 j.
            float shift = want > baseL ? (float)Math.Ceiling((want - baseL) * k) : 0f;
            if (shift > 120f) return;   // nietypowy uklad - bez zmian
            c.Put(tl, F624.PX, px0 + shift);
            var rg = tier != null ? tier.ParentWidget as ListPanel : null;
            if (rg == null || Geom624.SizeX(rg) < 1f) return;
            float mr0 = c.Orig(rg, F624.MR);
            float rgL = Geom624.PosX(rg) + (rg.MarginRight - mr0) / k;   // lewa krawedz grupy przy MarginRight gry
            float over = baseR + shift / k + 22f / k - rgL;
            float mr = over > 0f ? Math.Max(18f, mr0 - (float)Math.Ceiling(over * k)) : mr0;   // medalion "4" najmniej 8 j. od krawedzi ekranu
            c.Put(rg, F624.MR, mr);
        }

        /// <summary>299r4 (R3-61): nazwa partii na tabliczce - szerokosc wedlug napisu, tabliczka najwyzej 320 j. (napis do 232 j.), dluzszy
        /// skrocony wielokropkiem (zdjecie rod-partie: "Przemysla..." uciety przez uklad kolumny).</summary>
        private static void RodPlateName(Scr624Ctx c, TextWidget t)
        {
            const float maxW = 320f - 2f * ClanPlateSide;
            string full = RodFull(t);
            if (string.IsNullOrEmpty(full)) return;
            float w = TextUnitsW624(t, full);
            c.PutWP(t, SizePolicy.Fixed);
            c.Put(t, F624.SW, (float)Math.Ceiling(Math.Min(maxW, w + 8f)));
            RodFit(c, t, maxW - 4f);
            _rodPlateSeen[t] = t.Text;   // 299r4b: TickClan624 porownuje - inny tekst = przeglad od razu
        }

        private static readonly Dictionary<TextWidget, string> _rodPlateSeen = new Dictionary<TextWidget, string>();

        // ------------------------------------------------------------ karty szczegolow

        private static void RodCard(Scr624Ctx c, Widget d, Widget host, Widget model, int idx)
        {
            if (host == null) return;
            // nisza lukowa za postacia (Members, Parties Naval): w widzecie modelu, od 16 j. za lista do 16 j. przed karta danych
            if (model != null && model.ParentWidget != null && !(model.ParentWidget is ListPanel) && !ReferenceEquals(host, d))
            {
                // recenzja 3: nisza na cala szerokosc miedzy lista a karta (6 j. od kazdej), a model przesuniety na jej srodek (PositionXOffset) -
                // ramiona postaci nie wychodza na rame (tableau byl wysrodkowany na calym panelu, ktorego prawa czesc przykrywa karta)
                const float nl = 6f;
                var mp = model.ParentWidget;
                float mr = mp.SuggestedWidth > 1f ? mp.SuggestedWidth - c.Orig(host, F624.ML) + 6f : 181f;
                if (c.IntroDone && Geom624.Ok && Geom624.SizeX(mp) > 1f && Geom624.SizeX(host) > 1f)
                {
                    float k = c.K;
                    float right = (Geom624.PosX(mp) + Geom624.SizeX(mp) - Geom624.PosX(host)) * k + 6f;
                    if (right > 0f && right < Geom624.SizeX(mp) * k - 120f)
                    {
                        mr = (float)Math.Round(right);
                        RodCenterModel(c, model, mp, nl, mr);
                    }
                }
                c.InsertBg(mp, "rod_niche" + idx, "rod/niche", nl, -4f, Math.Max(0f, mr), 0f, 1f, 0);
                c.PutMember(mp, "ClipContents", true);   // 299r5 (R4-66): cien i drzewce modelu nie wychodza na liste (Tae Hill, Sharp Point)
            }
            var all = c.All(host);
            _clanW.Clear();
            for (int i = 0; i < all.Count; i++) _clanW.Add(all[i]);
            int heads = 0, traits = 0;
            for (int i = 0; i < _clanW.Count; i++)
            {
                var w = _clanW[i];
                if (Scr624Ctx.IsOurs(w)) continue;
                if (w.Id == "SkillGrid") { RodSkills(c, w, idx); continue; }
                // 299r4 (R3-60): cecha w medalionie 56 j. (mosiadz, ciemna emalia) pod ikona gry (r3: gola ikona 24 j.)
                if (traits < 12 && Scr624Ctx.IsType(w.GetType(), "EncyclopediaHeroTraitVisualWidget"))
                {
                    RodFollow(c, "rod_trm" + idx + "_" + traits, "rod/medal_herb", w, null, 1, 0f, 0f, 0f, 0f, 56f, 56f);
                    traits++;
                    continue;
                }
                // 299r4 (R3-61): portrety czlonkow partii 56x42 j. (komorka 60x47 z marginesami szablonu 2/2/5; gra 48x35)
                if (w.Id == "HeroMembersListPanel")
                {
                    c.PutMember(w, "DefaultCellWidth", 64f); c.PutMember(w, "DefaultCellHeight", 50f);
                    RodMemberFrames(c, w, idx);   // 299r5 (R4-66): portret 56 j. w mosieznej ramce (r4: 40 j. bez ramki)
                    continue;
                }
                if (w.Id == "LastSeenLocationParent") { RodHideEmpty(c, w); continue; }
                if (w.Id == "SelectionToggle") { RodSlot(c, w); continue; }
                if (w.Id == "DropdownButton" && w is BrushWidget) { RodDropdown(c, (BrushWidget)w); continue; }
                if (w.Id == "InnerList" && w is ListPanel) { c.Put(w, F624.ML, 8f); c.Put(w, F624.MR, 40f); RodProfitClip(c, w); continue; }   // kolumna zysku lenna (299r5 R4-66: 16 j. od ramy karty, Profit pod lista)
                if (!(w is BrushWidget))
                {
                    var sp = c.OrigSprite(w);
                    if (sp == null) continue;
                    if (sp.Name == "Clan\\party_leader_crown") RodCrownW(c, w);
                    else if (sp.Name.IndexOf("slider", StringComparison.OrdinalIgnoreCase) >= 0 && sp.Name.IndexOf("fill", StringComparison.OrdinalIgnoreCase) >= 0) c.PutCol(w, RodOchre);   // 299r5 (R4-66)
                    else if (sp.Name.StartsWith("General\\TroopTypeIcons\\icon_troop_type_", StringComparison.Ordinal)) RodTroopIcon(c, w, sp.Name);
                    continue;
                }
                var bw = (BrushWidget)w;
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == null) continue;
                if (bn.IndexOf("Slider", StringComparison.Ordinal) >= 0 && bn.IndexOf("Fill", StringComparison.Ordinal) >= 0) { RodTintBrush(c, bw, RodOchre); continue; }   // 299r5 (R4-66): suwak B - ochra
                switch (bn)
                {
                    case "Kingdom.TitleSmall.Text":   // * TRAITS * / * SKILLS * / * VILLAGES *
                        if (w is TextWidget && heads < 8)
                        {
                            var tw = (TextWidget)w;
                            RodFont(c, tw, 22, RodHead);
                            RodUpper(c, tw);
                            RodFollow(c, "rod_hd_l" + idx + "_" + heads, "rod/orn", tw, null, 2, 10f, 0f, 0f, 0f, 28f, 12f);
                            RodFollow(c, "rod_hd_r" + idx + "_" + heads, "rod/orn_r", tw, null, 3, 10f, 0f, 0f, 0f, 28f, 12f);
                            if (Math.Abs(c.Orig(tw, F624.MT) - 30f) < 0.5f) c.Put(tw, F624.MT, 12f);   // naglowek cech: bez pustki pod imieniem
                            heads++;
                        }
                        break;
                    case "Clan.RightPanel.Name.Text":   // tytul panelu Fiefs/Other (imie czlonka i partii - ClanHeroPlate)
                        if (w is TextWidget && (w.ParentWidget == null || w.ParentWidget.Id != "HeroNameParent")) RodPanelTitle(c, (TextWidget)w, idx);
                        break;
                    case "Clan.Stat.Name.Text":
                        if (w.MaxWidth > 0f && w.MaxWidth < 200f) c.PutMember(w, "MaxWidth", 220f);   // "Current Capital" w 1 linii
                        break;
                    case "Clan.Stat.Value.Text":
                        if (Scr624Ctx.IsType(w.GetType(), "SettlementStatTextWidget"))
                        {
                            if (w.MaxWidth > 0f && w.MaxWidth < 190f) c.PutMember(w, "MaxWidth", 200f);   // "No Guard House", "No Coastal Patrol" w 1 linii (299r5 R4-66)
                            var tv = w as TextWidget;
                            if (tv != null && !string.IsNullOrEmpty(tv.Text) && !char.IsDigit(tv.Text[0]) && tv.Text[0] != '-' && tv.Text[0] != '+') RodFont(c, bw, 15, null);
                            if (tv != null) RodStatClip(c, tv);   // 299r4 (R3-61): wartosc konczy sie 16 j. przed kreska kolumny / rama karty
                        }
                        break;
                    case "Clan.Subtitle.Text":   // Roles / Assignees
                        if (w is TextWidget) { RodFont(c, bw, 14, RodHead); RodUpper(c, (TextWidget)w); }
                        break;
                    case "SPOptions.Checkbox.Empty.Button":
                        RodPlate(c, bw, 20, "rod/chk");
                        break;
                    case "SPOptions.Checkbox.Full.Button":
                        RodPlate(c, bw, 21, "rod/tick");
                        break;
                    case "SPClan.RoleSelectionButton.GoldFrame":
                    case "TownManagement.GovernorPopup.Governor.Background":
                        if (w.ParentWidget != null && w.ParentWidget.Id == "SelectionToggle") { var hb = c.Own(bw); if (hb != null) Scr624Ctx.HideLayers(hb); }
                        break;
                }
            }
            _clanW.Clear();
        }

        /// <summary>Tytul panelu (nazwa lenna, warsztatu) na mosieznej tabliczce 52 j., 26 j. nizej (pod gorna rama karty).</summary>
        private static void RodPanelTitle(Scr624Ctx c, TextWidget t, int idx)
        {
            RodFont(c, t, 26, RodOnBrass);
            var par = t.ParentWidget as ListPanel;
            bool row = par != null && par.StackLayout != null && par.StackLayout.LayoutMethod == LayoutMethod.HorizontalLeftToRight && par.WidthSizePolicy == SizePolicy.CoverChildren;
            if (row)
            {
                // warsztat: napis + przycisk zarzadzania w rzedzie - tabliczka pod calym rzedem
                c.Put(par, F624.MT, c.Orig(par, F624.MT) + 26f);
                RodFollow(c, "rod_ptitle" + idx, "rod/title", par, null, 0, 44f, 4f, 30f, 4f);
            }
            else
            {
                c.Put(t, F624.MT, c.Orig(t, F624.MT) + 26f);
                float tw = TextUnitsW624(t, t.Text) + 88f;
                RodFollow(c, "rod_ptitle" + idx, "rod/title", t, null, 1, 0f, 0f, 0f, 0f, Math.Max(200f, tw), 52f);
            }
        }

        private static readonly Dictionary<Widget, float> _rodModelX = new Dictionary<Widget, float>();

        /// <summary>Model 3D na srodku niszy: srodek tableau zmierzony RAZ przy przesunieciu gry (GlobalPosition zawiera PositionXOffset - bez
        /// sprzezenia zwrotnego), przesuniecie = srodek niszy - ten srodek. Widzet z VisualDefinition (animacja gry) - bez zmian.</summary>
        private static void RodCenterModel(Scr624Ctx c, Widget model, Widget mp, float ml, float mr)
        {
            if (model.VisualDefinition != null || Geom624.SizeX(model) < 2f) return;
            float k = c.K;
            if (k <= 0f) return;
            float org = c.Orig(model, F624.PX);
            float baseX;
            if (!_rodModelX.TryGetValue(model, out baseX))
            {
                if (Math.Abs(model.PositionXOffset - org) > 0.5f) return;   // przesuniecie nie z naszej reki - nie mierzyc
                baseX = Geom624.PosX(model) + Geom624.SizeX(model) * 0.5f;
                _rodModelX[model] = baseX;
            }
            float ncx = Geom624.PosX(mp) + (ml + (Geom624.SizeX(mp) * k - ml - mr) * 0.5f) / k;
            float d = (float)Math.Round((ncx - baseX) * k);
            if (Math.Abs(d) < 2f) d = 0f;
            if (Math.Abs(d) > 400f) return;
            c.Put(model, F624.PX, org + d);
        }

        /// <summary>Klucz napisu = karta + miejsce w siatce (stala liczba wpisow; po odtworzeniu wierszy ten sam klucz przenosi napis).
        /// Siatka umiejetnosci 6x4: komorka 90x96 j., ikona na srodku, nazwa kapitalikami 11 j. pod ikona, wartosc pod nazwa.</summary>
        private static void RodSkills(Scr624Ctx c, Widget grid, int idx)
        {
            const float cw = 90f, ch = 96f;
            c.PutMember(grid, "DefaultCellWidth", cw);
            c.PutMember(grid, "DefaultCellHeight", ch);
            for (int i = 0; i < grid.ChildCount; i++)
            {
                var ic = grid.GetChild(i);
                if (ic == null || Scr624Ctx.IsOurs(ic) || !Scr624Ctx.IsType(ic.GetType(), "SkillIconVisualWidget")) continue;
                float iw = ic.SuggestedWidth > 1f ? ic.SuggestedWidth : 44f;
                c.Put(ic, F624.ML, (float)Math.Floor((cw - iw) * 0.5f));
                TextWidget val = null;
                for (int k = 0; k < ic.ChildCount; k++) { var t = ic.GetChild(k) as TextWidget; if (t != null && !Scr624Ctx.IsOurs(t)) { val = t; break; } }
                if (val == null) continue;
                c.Put(val, F624.PY, c.Orig(val, F624.PY) + 14f);
                RodFont(c, val, 19, Ink624.Text);
                string id = RodSkillId(ic);
                if (id == null) continue;
                var gb = c.GameBrush(val);
                var nt = c.RodText(ic, "rod_sk_" + idx + "_" + i, gb, 12, RodSkillInk,
                    -(cw - iw) * 0.5f, iw + 1f, -(cw - iw) * 0.5f, 15f);
                if (nt != null)
                {
                    // 299r4 (R3-57): nazwa umiejetnosci TEJ komorki (SkillObject modelu widoku); BK Theology/Lordship/Scholarship maja w SkillId ikone
                    // Leadership/Steward/Charm, wiec podpis z SkillId dublowal nazwy. Brak modelu - nazwa z SkillId jak dotad
                    string vn = RodSkillVmName(ic);
                    string sn = !string.IsNullOrEmpty(vn) ? vn.ToUpperInvariant() : RodSkillName(id);
                    if (nt.Text != sn) nt.Text = sn;
                    RodTextAlign(nt, TextHorizontalAlignment.Center, RodSkillInk);   // podpis 12 j. #3a2a18 (r3: 11 j. #6b4a2a - szary)
                }
            }
        }

        private static readonly Dictionary<string, string> _rodSkillNames = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Color RodSkillInk = Color.ConvertStringToColor("#3A2A18FF");
        private static FieldInfo _rodGvVm;
        private static bool _rodGvTried, _rodSkLogged;
        private static readonly Dictionary<Type, MemberInfo> _rodSkillMember = new Dictionary<Type, MemberInfo>();

        /// <summary>299r4 (R3-57): nazwa umiejetnosci z modelu widoku komorki siatki (GauntletView szablonu -> EncyclopediaSkillVM -> pole albo
        /// wlasnosc typu SkillObject, takze w klasach bazowych). null - brak (inna wersja gry) - wolajacy bierze nazwe z SkillId.</summary>
        private static string RodSkillVmName(Widget ic)
        {
            try
            {
                var gv = ic.GetComponent<TaleWorlds.GauntletUI.Data.GauntletView>();
                if (gv == null) return null;
                if (!_rodGvTried)
                {
                    _rodGvTried = true;
                    _rodGvVm = typeof(TaleWorlds.GauntletUI.Data.GauntletView).GetField("_viewModel", BindingFlags.Instance | BindingFlags.NonPublic);
                }
                object vm = _rodGvVm != null ? _rodGvVm.GetValue(gv) : null;
                if (vm == null)
                {
                    var pv = gv.GetType().GetProperty("ViewModel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    vm = pv != null ? pv.GetValue(gv, null) : null;
                }
                if (vm == null) return null;
                var t = vm.GetType();
                MemberInfo mi;
                if (!_rodSkillMember.TryGetValue(t, out mi))
                {
                    mi = null;
                    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                    for (var bt = t; bt != null && mi == null && bt != typeof(object); bt = bt.BaseType)
                    {
                        foreach (var f in bt.GetFields(F)) if (typeof(TaleWorlds.Core.SkillObject).IsAssignableFrom(f.FieldType)) { mi = f; break; }
                        if (mi != null) break;
                        foreach (var p in bt.GetProperties(F)) if (p.CanRead && p.GetIndexParameters().Length == 0 && typeof(TaleWorlds.Core.SkillObject).IsAssignableFrom(p.PropertyType)) { mi = p; break; }
                    }
                    _rodSkillMember[t] = mi;
                    if (!_rodSkLogged)
                    {
                        _rodSkLogged = true;
                        Log.Info(P + "rod: podpisy umiejetnosci z modelu " + t.Name + (mi != null ? " (" + mi.Name + ")" : " - brak SkillObject, podpisy z SkillId") + " (R3-57).");
                    }
                }
                if (mi == null) return null;
                var fi = mi as FieldInfo;
                object so = fi != null ? fi.GetValue(vm) : ((PropertyInfo)mi).GetValue(vm, null);
                var sk = so as TaleWorlds.Core.SkillObject;
                return sk != null && sk.Name != null ? sk.Name.ToString() : null;
            }
            catch { return null; }
        }

        private static string RodSkillId(Widget ic)
        {
            try { var p = ic.GetType().GetProperty("SkillId"); return p != null ? p.GetValue(ic, null) as string : null; } catch { return null; }
        }

        /// <summary>Nazwa umiejetnosci z gry (SkillObject.Name) kapitalikami; brak - id z odstepami ("OneHanded" -> "ONE HANDED").</summary>
        private static string RodSkillName(string id)
        {
            string n;
            if (_rodSkillNames.TryGetValue(id, out n)) return n;
            try
            {
                var mgr = TaleWorlds.ObjectSystem.MBObjectManager.Instance;
                var so = mgr != null ? mgr.GetObject<TaleWorlds.Core.SkillObject>(id) : null;
                if (so != null && so.Name != null) n = so.Name.ToString();
            }
            catch { n = null; }
            if (string.IsNullOrEmpty(n))
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < id.Length; i++) { if (i > 0 && char.IsUpper(id[i])) sb.Append(' '); sb.Append(id[i]); }
                n = sb.ToString();
            }
            n = n.ToUpperInvariant();
            _rodSkillNames[id] = n;
            return n;
        }

        /// <summary>299r4 (R3-61): wartosc statystyki lenna (lewa kolumna StatsList - przed pionowa kreska, prawa InnerList - przed rama karty)
        /// skrocona wielokropkiem tak, by konczyla sie 16 j. przed prawa krawedzia swojej kolumny ("No Coastal Guard Edict" przecinal kreske).</summary>
        private static void RodStatClip(Scr624Ctx c, TextWidget t)
        {
            if (!Geom624.Ok || !t.IsVisible || Geom624.SizeX(t) < 1f) return;
            Widget col = t.ParentWidget;
            for (int i = 0; i < 6 && col != null && col.Id != "StatsList" && col.Id != "InnerList"; i++) col = col.ParentWidget;
            if (col == null || (col.Id != "StatsList" && col.Id != "InnerList")) return;
            float k = c.K;
            float avail = (Geom624.PosX(col) + Geom624.SizeX(col) - Geom624.PosX(t)) * k - 16f;
            string full = RodFull(t);
            if (avail < 30f || string.IsNullOrEmpty(full)) return;
            if (TextUnitsW624(t, full) > avail || _rodTxt.ContainsKey(t)) RodFit(c, t, avail);
        }

        /// <summary>Pusty rzad (lokalizacja glownego bohatera bez tekstu) schowany - mniej pustki nad cechami. Pokazany, gdy gra wpisze tekst.</summary>
        private static void RodHideEmpty(Scr624Ctx c, Widget w)
        {
            bool any = false;
            for (int i = 0; i < w.ChildCount && !any; i++)
            {
                var ch = w.GetChild(i);
                var t = ch as TextWidget;
                var r = ch as RichTextWidget;
                if ((t != null && !string.IsNullOrEmpty(t.Text)) || (r != null && !string.IsNullOrEmpty(r.Text))) any = true;
            }
            c.PutVis(w, any);
        }

        /// <summary>Plyta pedzla (glowna warstwa, wszystkie stany) obrazkiem art - pola wyboru B.</summary>
        private static void RodPlate(Scr624Ctx c, BrushWidget w, int kind, string art)
        {
            var s = c.A.Get(art);
            if (s == null) return;
            // recenzja 5: stany najechania/wylaczenia z wariantow "_h"/"_d" (pole wyboru rod/chk), brak wariantu - ten sam obrazek
            Sprite h = c.A.Get(art + "_h") ?? s, d = c.A.Get(art + "_d") ?? s;
            var b = c.Own(w);
            if (b != null) ClanPlateBrush(b, kind, s, h, h, s, d);
        }

        /// <summary>Lista rozwijana (Store Outputs, wybory BK Court): pole pergaminu w mosiadzu, wybrana wartosc atramentem.</summary>
        private static void RodDropdown(Scr624Ctx c, BrushWidget w)
        {
            Sprite n = c.A.Get("rod/field"), h = c.A.Get("rod/field_h");
            var b = c.Own(w);
            if (b != null && n != null) ClanPlateBrush(b, 22, n, h ?? n, h ?? n, n, n);
            var st = c.FindById(w, "SelectedTextWidget") as BrushWidget;
            if (st != null) RodFont(c, st, 0, Ink624.Text);
        }

        /// <summary>Slot Assignees: pergamin pod portretem, mosiezna ramka 2 j. nad nim; ciemna zaslona nieprzydzielonego - cieply cien 35%.</summary>
        private static void RodSlot(Scr624Ctx c, Widget s)
        {
            string key = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(s).ToString("X");
            c.InsertBg(s, "rod_slot" + key, "rod/slot", 0f, 0f, 0f, 0f, 1f, 0);
            c.InsertBg(s, "rod_slotr" + key, "rod/slot_rim", 0f, 0f, 0f, 0f, 1f, s.ChildCount);
            for (int i = 0; i < s.ChildCount; i++)
            {
                var ch = s.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch) || ch is BrushWidget) continue;
                var sp = c.OrigSprite(ch);
                if (sp != null && sp.Name == "BlankWhiteSquare") c.PutCol(ch, new Color(0.16f, 0.10f, 0.05f, 0.35f));
            }
        }

        /// <summary>Korona lidera/nieprzydzielonego: mosiezna na zelaznym medalionie (male korony 19x12 j.).</summary>
        private static void RodCrownW(Scr624Ctx c, Widget w)
        {
            c.PutCol(w, RodCrown);
            var p = w.ParentWidget;
            if (p == null || p is ListPanel || p.SuggestedWidth > 30f) return;
            float pw = p.SuggestedWidth > 1f ? p.SuggestedWidth : 19f, ph = p.SuggestedHeight > 1f ? p.SuggestedHeight : 12f;
            const float D = 26f;
            float mx = (pw - D) * 0.5f, my = (ph - D) * 0.5f;
            c.InsertBg(p, "rod_crown" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(p).ToString("X"), "rod/medal_s", mx, my, mx, my, 1f, 0);
        }

        private static readonly string[] RodTroopKinds = { "infantry", "bow", "cavalry", "horse_archer" };
        private static readonly string[] RodTroopLabels = { "INF", "ARCH", "CAV", "H.ARCH" };

        /// <summary>Ikona skladu partii 20 j. atramentem z podpisem 10 j. pod ikona.</summary>
        private static void RodTroopIcon(Scr624Ctx c, Widget w, string sprite)
        {
            c.Put(w, F624.SW, 20f);
            c.Put(w, F624.SH, 20f);
            c.PutCol(w, Ink624.Desc);
            int k = -1;
            for (int i = 0; i < RodTroopKinds.Length; i++) if (sprite.EndsWith("icon_troop_type_" + RodTroopKinds[i], StringComparison.Ordinal)) { k = i; break; }
            if (k < 0) return;
            // zrodlo pedzla: liczba obok ikony (Clan.TroopCount.Text)
            BrushWidget src = null;
            var p = w.ParentWidget;
            if (p != null) for (int i = 0; i < p.ChildCount && src == null; i++) src = p.GetChild(i) as TextWidget;
            if (src == null) return;
            var t = c.RodText(w, "rod_tr" + k, c.GameBrush(src), 12, RodHead, -18f, 21f, -18f, 14f);   // 299r4 (R3-61): podpis 12 j. (bylo 10)
            if (t != null && t.Text != RodTroopLabels[k]) t.Text = RodTroopLabels[k];
            var list = c.FindById(c.Mark, "TroopCountsList");
            if (list != null) c.Put(list, F624.MB, 14f);
        }

        // ------------------------------------------------------------ wiersze list

        /// <summary>Wiersz listy: lokalizacja (Clan.Tuple.Location.Text) w kolumnie 260 j. (BK Court: "Governing at Sharp Point" w 1 linii), nazwa
        /// (Clan.Tuple.Name.Text) w 1 linii z wielokropkiem.</summary>
        private static void RodRow(Scr624Ctx c, Widget row)
        {
            var all = c.All(row);
            _rodRowTmp.Clear();
            for (int i = 0; i < all.Count; i++) _rodRowTmp.Add(all[i]);
            for (int i = 0; i < _rodRowTmp.Count; i++)
            {
                var tw = _rodRowTmp[i] as TextWidget;
                if (tw == null || Scr624Ctx.IsOurs(tw)) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(tw));
                if (bn == "Clan.Tuple.Location.Text" && RodLordLocation(c, tw))
                {
                    c.PutWP(tw, SizePolicy.Fixed);
                    c.Put(tw, F624.SW, 260f);
                }
                else if (bn == "Clan.Tuple.Name.Text" && Geom624.Ok && tw.IsVisible)
                {
                    // 299r4 (R3-61): napis CoverChildren (Profit, Income) mierzy sie z tekstu - skracanie do wlasnej szerokosci obcinalo go w kolko
                    // ("-1...", "+..." na zdjeciach lenna/inne): taki napis zawsze pelny; staly (nazwa 180 j.) - najpierw czcionka do 17 j., potem "..."
                    if (tw.WidthSizePolicy != SizePolicy.Fixed)
                    {
                        if (_rodTxt.ContainsKey(tw)) { string f = RodFull(tw); RodPut(c, tw, f, f); }
                        continue;
                    }
                    float wU = Geom624.SizeX(tw) * c.K;
                    if (wU <= 40f) continue;
                    string full = RodFull(tw);
                    // 299r5 (R4-66): Partie - nazwa w polu gry 120 j. ("Przemyslaw's P...", "Garrison of Swee..." przy wolnym miejscu): pole do
                    // szerokosci tekstu w czcionce gry, najwyzej 210 j. (kolumna lokalizacji - StretchToParent - oddaje miejsce)
                    float sw0 = c.Orig(tw, F624.SW);
                    if (sw0 > 60f && sw0 < 150f)
                    {
                        var gbn = c.GameBrush(tw);
                        var cb = tw.ReadOnlyBrush;
                        float gfs = gbn != null && gbn.FontSize > 0 ? gbn.FontSize : 22f, cfs = cb != null && cb.FontSize > 0 ? cb.FontSize : gfs;
                        float wantW = (float)Math.Ceiling(Math.Min(210f, Math.Max(sw0, TextUnitsW624(tw, full) * gfs / cfs + 12f)));
                        if (Math.Abs(tw.SuggestedWidth - wantW) > 0.5f) { c.Put(tw, F624.SW, wantW); if (cfs < gfs) RodFont(c, tw, (int)gfs, null); }
                        wU = wantW;
                    }
                    var rb = tw.ReadOnlyBrush;
                    float fs = rb != null && rb.FontSize > 0 ? rb.FontSize : 22f;
                    float need = TextUnitsW624(tw, full);
                    if (need > wU - 6f && fs > 17f)
                    {
                        int nf = (int)Math.Max(17f, Math.Floor(fs * (wU - 6f) / need));
                        if (nf < fs) RodFont(c, tw, nf, null);
                    }
                    RodFit(c, tw, wU - 6f);
                }
            }
            // 299r4 (R3-60): czerwone proporce za portretami (herb rodu gracza bez godla - pusty czerwony prostokat) schowane
            for (int i = 0; i < _rodRowTmp.Count; i++)
            {
                var w = _rodRowTmp[i];
                if (!Scr624Ctx.IsOurs(w) && Scr624Ctx.IsType(w.GetType(), "MaskedTextureWidget")) c.PutVis(w, false);
            }
            _rodRowTmp.Clear();
        }

        private static readonly List<Widget> _rodRowTmp = new List<Widget>();

        /// <summary>Lokalizacja wiersza ClanLordTuple (Members, BK Court): ostatnie dziecko rzedu, przed nia nazwa Clan.Tuple.Name.Text - inne listy
        /// (partie: Name/Location/Size/Ship Count) bez zmian.</summary>
        private static bool RodLordLocation(Scr624Ctx c, TextWidget tw)
        {
            var p = tw.ParentWidget as ListPanel;
            if (p == null) return false;
            int i = p.GetChildIndex(tw);
            if (i != p.ChildCount - 1 || i < 1) return false;
            var prev = p.GetChild(i - 1) as TextWidget;
            return prev != null && Scr624Ctx.BaseName(c.GameBrush(prev)) == "Clan.Tuple.Name.Text";
        }

        // ------------------------------------------------------------ dolna polowa: Village works, BK Court

        private static void RodLower(Scr624Ctx c, Widget lower)
        {
            // pusty naglowek listy BK Court (Clan\header z pustymi napisami) - schowany; z napisami - pasek sortowania
            var sb = c.A.Get("sort_bar");
            for (int i = 0; i < _clanHdrLists.Count; i++)
            {
                var h = _clanHdrLists[i];
                bool any = false;
                for (int k = 0; k < h.ChildCount && !any; k++) { var t = h.GetChild(k) as TextWidget; if (t != null && !string.IsNullOrEmpty(t.Text)) any = true; }
                if (!any) c.PutVis(h, false);
                else if (sb != null) c.PutSpr(h, sb);
            }
            // bloki Armoury "Village works (N)" / "Estates (N)" (SideVillageFiefUi) - karta z naglowkiem, tekst 16 j. od brzegu karty
            RodWorksBlock(c, lower, "ArmWorks");
            RodWorksBlock(c, lower, "ArmEstates");
            // 299r4 (R3-61): blok namiestnika (Fiefs, prawy gorny rog: Governor, portret, imie) na karcie ciemnej skory w mosieznej ramce
            var gbtn = c.FindById(lower, "AssignGovernorButton");
            var gblock = gbtn != null && gbtn.ParentWidget != null ? gbtn.ParentWidget.ParentWidget : null;
            if (gblock is ListPanel) RodGovCard(c, (ListPanel)gblock);   // 299r5 (R4-66): karta szerokosci kolumny Finance, nad nia
            // BK Court: prawa polowa na karcie pergaminu, tresc 24 j. od ramy
            var court = c.FindById(lower, "ClanCourtWidget");
            var scroll = court != null ? c.FindById(court, "CouncilScrollablePanel") : null;
            var croot = scroll != null ? scroll.ParentWidget : null;
            if (court != null && croot != null && !(court is ListPanel))
            {
                float ml = 680f;
                Widget list = null;
                for (int i = 0; i < _clanListsN; i++) { var l = _clanLists[i]; if (l != null && RodShown(l, court) && !ReferenceEquals(l, court)) { list = l; break; } }
                if (list != null && Geom624.Ok && Geom624.SizeX(list) > 1f && Geom624.SizeX(court) > 1f)
                    ml = (float)Math.Round((Geom624.PosX(list) + Geom624.SizeX(list) - Geom624.PosX(court)) * c.K + 20f);
                c.InsertBg(court, "rod_court", "sheet", ml, -4f, 24f, 0f, 1f, 0);
                c.Put(croot, F624.MR, c.Orig(croot, F624.MR) + 48f);
                c.Put(scroll, F624.ML, c.Orig(scroll, F624.ML) + 24f);
                c.InkPass(croot, _clanInkExcept);
                NoHaloOurs624(c, croot);
                var all = c.All(croot);
                _clanW.Clear();
                for (int i = 0; i < all.Count; i++) _clanW.Add(all[i]);
                for (int i = 0; i < _clanW.Count; i++)
                {
                    var w = _clanW[i];
                    if (w.Id == "DropdownButton" && w is BrushWidget) RodDropdown(c, (BrushWidget)w);
                }
                _clanW.Clear();
            }
        }

        private static void RodWorksBlock(Scr624Ctx c, Widget lower, string id)
        {
            var b = c.FindById(lower, id);
            if (b == null || !b.IsVisible) return;
            RodFollow(c, "rod_" + id, "rod/inset", b, null, 0, -4f, 12f, -4f, 12f);   // 299r5 (R4-66): 16 j. od brzegu karty, oddech u gory i dolu
            for (int i = 0, n = 0; i < b.ChildCount; i++)
            {
                var t = b.GetChild(i) as TextWidget;
                if (t == null || Scr624Ctx.IsOurs(t)) continue;
                if (n == 0) { c.Put(t, F624.ML, 12f); RodFont(c, t, 22, RodHead); }
                else { c.Put(t, F624.ML, 12f); c.Put(t, F624.MR, 12f); }
                n++;
            }
        }
    }

    internal sealed partial class Scr624Ctx
    {
        /// <summary>299r3: nasz napis (TextWidget bez myszy) w rodzicu (nie ListPanel): klon pedzla src, rozmiar i kolor, bez cienia/poswiaty, srodek;
        /// szerokosc z marginesami (StretchToParent), wysokosc h od gory (mt). Ten sam klucz - ten sam widzet. Tekst ustawia wolajacy.</summary>
        private static readonly string[] _rodBannerProps = { "TextureProviderName", "ImageId", "AdditionalArgs", "IsBig", "OverlayTextureScale" };

        /// <summary>299r3: klon herbu (MaskedTextureWidget gry) w naszym widzecie: ten sam typ, pedzel (maska) i tekstura (TextureProviderName, ImageId,
        /// AdditionalArgs - kopiowane co przeglad, gdy gra zmieni herb), staly rozmiar w srodku, bez myszy. Ten sam klucz - ten sam widzet; wylaczenie
        /// wygladu odpina go razem z innymi tlami (_bgs).</summary>
        internal Widget RodBannerClone(Widget parent, string key, Widget src, float w, float h)
        {
            var sb = src as BrushWidget;
            if (parent == null || sb == null || parent is ListPanel) return null;
            Bg b;
            Widget t;
            if (_bgs.TryGetValue(key, out b) && b.W != null && b.W.GetType() == src.GetType() && ReferenceEquals(b.W.ParentWidget, parent) && !b.Sibling) t = b.W;
            else
            {
                if (b != null) Detach(b.W);
                try { t = Activator.CreateInstance(src.GetType(), parent.Context) as Widget; } catch { t = null; }
                var tb = t as BrushWidget;
                if (tb == null) { Miss("klon herbu '" + key + "'"); _bgs.Remove(key); return null; }
                tb.Id = OurPrefix + key;
                tb.DoNotAcceptEvents = true; tb.DoNotPassEventsToChildren = true;
                tb.Brush = GameBrush(sb);
                tb.WidthSizePolicy = SizePolicy.Fixed; tb.HeightSizePolicy = SizePolicy.Fixed;
                tb.HorizontalAlignment = HorizontalAlignment.Center; tb.VerticalAlignment = VerticalAlignment.Center;
                parent.AddChild(tb);
                _bgs[key] = new Bg { W = tb, Parent = parent };
                Changes++;
            }
            if (t.SuggestedWidth != w) t.SuggestedWidth = w;
            if (t.SuggestedHeight != h) t.SuggestedHeight = h;
            var ty = src.GetType();
            for (int i = 0; i < _rodBannerProps.Length; i++)
            {
                try
                {
                    var pi = ty.GetProperty(_rodBannerProps[i], BindingFlags.Public | BindingFlags.Instance);
                    if (pi == null || !pi.CanRead || !pi.CanWrite) continue;
                    object v = pi.GetValue(src, null), cur = pi.GetValue(t, null);
                    if (!Equals(v, cur)) pi.SetValue(t, v, null);
                }
                catch { }
            }
            return t;
        }

        internal TextWidget RodText(Widget parent, string key, Brush src, int size, Color col, float ml, float mt, float mr, float h)
        {
            if (parent == null || src == null || parent is ListPanel) return null;
            Bg b;
            TextWidget t;
            if (_bgs.TryGetValue(key, out b) && b.W is TextWidget && ReferenceEquals(b.W.ParentWidget, parent) && !b.Sibling) t = (TextWidget)b.W;
            else
            {
                if (b != null) Detach(b.W);
                t = new TextWidget(parent.Context) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
                t.Id = OurPrefix + key;
                var br = src.Clone();
                _mine.Add(br);
                br.TextHorizontalAlignment = TextHorizontalAlignment.Center;
                br.TextVerticalAlignment = TextVerticalAlignment.Center;
                foreach (var st in br.Styles)
                {
                    if (st == null) continue;
                    st.FontSize = size; st.FontColor = col;
                    st.TextGlowRadius = 0f; st.TextBlur = 0f; st.TextShadowOffset = 0f; st.TextOutlineAmount = 0f; st.TextAlphaFactor = 1f;
                }
                t.Brush = br;
                parent.AddChild(t);
                _bgs[key] = new Bg { W = t, Parent = parent };
                Changes++;
            }
            t.WidthSizePolicy = SizePolicy.StretchToParent; t.HeightSizePolicy = SizePolicy.Fixed;
            if (t.SuggestedHeight != h) t.SuggestedHeight = h;
            t.VerticalAlignment = VerticalAlignment.Top; t.HorizontalAlignment = HorizontalAlignment.Left;
            if (t.MarginLeft != ml) t.MarginLeft = ml;
            if (t.MarginRight != mr) t.MarginRight = mr;
            if (t.MarginTop != mt) t.MarginTop = mt;
            if (t.MarginBottom != 0f) t.MarginBottom = 0f;
            return t;
        }
    }
}
