using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem.ViewModelCollection.Quests;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 624 - ekran: ZADANIA (GauntletQuestsScreen, korzen QuestsScreenWidget; prefab ROT-Content, a bez ROT - SandBox; plan 624 pkt 3.6).
    /// MIEJSCE NAD PASKIEM (RoomQuests624 - takze bez wygladu, przy kazdym stylu paska): glowny ListPanel podnosi baza (^LeftListParent); tu prawa kolumna
    /// opisu (VisualDefinition RightPanel, bez Id - rodzic QuestLogScrollbar) konczy sie na linii + 8, a lista etapow i jej suwak koncza sie nad Done
    /// (Standard.DialogCloseButtons stoi na srodku dolu, nad prawa kolumna - bez tego dlugie opisy wchodzily pod przycisk).
    /// WYGLAD (ApplyQuests624 - klucz ScreenSkin624 + ScreenSkin624Quests, pasek w stylu 1): len + arras z Bayeux u gory (Backdrop bazy); tytul "QUESTS"
    /// bez tabliczki tabbar_standart, na wstedze band_title, nizej o 40 j. (MarginTop - PositionYOffset animuje VisualDefinition TopPanel); lewa karta
    /// "ksiega zadan" (LeftListParent: Frame1Brush schowany we wlasnym klonie, pergamin sheet pod spodem, gora 170 j.), naglowek sortowania bez
    /// "Quest\header left" z kreska atramentu, dropdown jako tabliczka btn_parch, naglowki grup na sznurze section_rule, wiersze QuestItemButtonWidget
    /// przejrzyste (najechany - cieply wash, wybrany - row_sel), ikony drzeworytem (zwoj - aktywne, ksiega - stare, korona - fabula, statek - Naval),
    /// kulka IsUpdated jako rozeta; prawa karta "pismo" (sheet, MarginRight 40, gora 170 j.), okienko dni/zleceniodawcy w naglowku karty (dni &lt;= 3
    /// czerwienia), tytul zadania obok niego, etapy w kolumnie do 980 j. atramentem min. 24 (linki i wyroznienia czerwienia), "dni temu" wyblakle,
    /// miedzy wpisami divider_ink, paski etapow fill_ochre; Done na srodku dolu prawej karty. Jasne napisy innych modow (AIInfluence) - InkPass.
    /// TLA KART: rodzic lewej karty i prawej kolumny to ListPanel (InsertBg/InsertBgSibling bazy odmawiaja) - nasze tla sa w QuestsScreenWidget
    /// i co klatke dostaja prostokat celu z ukladu (Pin; jada z animacja wjazdu paneli). Dolna krawedz tla nigdy pod linia.
    /// NIE RUSZANE: sledzenie zadania (ROT zostawil pusty przycisk bez obrazka), lista rozwijana sortowania (ciemna, z jasnym pismem gry),
    /// suwak listy zadan, znaczniki wykonane/porazka, portret zleceniodawcy, wiadomosci gry w lewym dole (nie w 624).
    /// Zdjecia autotestu: StewardReport618.Scr624Quests.cs. Off/koniec gry/8 potkniec - baza przywraca wszystko z zapisu (Forget tu: pola statyczne).
    /// </summary>
    internal static partial class ScreenSkin624
    {
        private static readonly Color QOldDef = Color.ConvertStringToColor("#6B5640FF");   // teksty starych zadan (plan 3.6)
        private static Color QOld { get { return Ink624.Pal("quest_old", QOldDef); } }   // 299: z manifestu stylu ekranow
        private const float QTop = 170f;          // gora obu kart (jednostki od gory ekranu)
        private const float QPad = 14f;           // tlo karty wystaje poza panel
        private const float QRightTitle = 65f;    // tytul zadania wystaje nad prawa kolumne (PositionYOffset -50 w prefabie)
        private const float QColumn = 980f;       // szerokosc kolumny etapow
        private const float QInfoW = 340f;        // miejsce okienka dni/zleceniodawcy po prawej stronie tytulu zadania

        private static Widget _qInfo;   // 624z: okienko dni/zleceniodawcy (tabliczka q_info tylko przy widocznej tresci)
        private static Widget _qLeft, _qRight, _qTitleText, _qActive, _qOld, _qStages, _qActive0, _qOld0, _qStages0;
        private static TextWidget _qDays;
        private static int _qLastDays = int.MinValue;
        private static BrushListPanel _qFrameFor;
        private static Brush _qFrameMine;
        private static QuestsVM _qVm;
        private static readonly HashSet<Brush> _qStyled = new HashSet<Brush>();
        private static readonly Dictionary<Widget, string> _qKeys = new Dictionary<Widget, string>();
        private static int _qKeyN;
        private static readonly List<Widget> _qSub = new List<Widget>();
        private static readonly List<Widget> _qFound = new List<Widget>();
        private static readonly Action<Scr624Ctx, Widget, int> _qRowActive = (c, w, i) => QuestRow(c, w, i, false);
        private static readonly Action<Scr624Ctx, Widget, int> _qRowOld = (c, w, i) => QuestRow(c, w, i, true);
        private static readonly Action<Scr624Ctx, Widget, int> _qStage = QuestStage;
        private static readonly Func<Widget, bool> _qNoDropdown = w => w.Id == "DropdownClipWidget";

        // ------------------------------------------------------------ miejsce nad paskiem (takze bez wygladu)

        static partial void RoomQuests624(Scr624Ctx c)
        {
            var root = c.Root;
            var left = c.FindById(root, "LeftListParent");
            var sb = c.FindById(root, "QuestLogScrollbar");
            var right = sb != null ? sb.ParentWidget : null;
            if (right == null) { c.Miss("prawa kolumna zadan (rodzic QuestLogScrollbar)"); return; }
            var main = left != null ? left.ParentWidget : right.ParentWidget;
            float listMB = main != null ? main.MarginBottom : 90f;
            // prawa kolumna: dol na linii + 8 (margines liczy sie od dolu glownego ListPanelu)
            c.Put(right, F624.MB, Math.Max(c.Orig(right, F624.MB), c.Line + 8f - listMB));
            c.WatchClear("prawa kolumna", right);
            // lista etapow i jej suwak nad Done (Done stoi na srodku dolu, nad prawa kolumna): gora Done = linia + 6 + wysokosc przyciskow
            var close = FindCloseButtons(c, root);
            float closeH = 0f;
            if (close != null && Geom624.Ok && c.Ctx != null) closeH = Geom624.SizeY(close) * Inv(c);
            if (closeH < 1f || closeH > 200f) closeH = 60f;
            float need = (c.Line + 6f + closeH + 8f) - (listMB + right.MarginBottom);
            // 299r1 (krytyka C1 E12): styl B - Done na srodku dolu ekranu pod arkuszami (miedzy paskami, 16 j. nad krawedzia), nie na ramie
            // prawej karty - lista etapow nie musi konczyc sie nad nim
            if (CloseLowB(c, close)) need = 0f;
            var sp = ChildOfType(right, "ScrollablePanel");
            if (sp != null) c.Put(sp, F624.MB, Math.Max(c.Orig(sp, F624.MB), need));
            c.Put(sb, F624.MB, Math.Max(c.Orig(sb, F624.MB), need));
            if (left != null) c.WatchClear("lewa karta", left);
        }

        // ------------------------------------------------------------ wyglad

        static partial void ApplyQuests624(Scr624Ctx c)
        {
            var A = c.A;
            var root = c.Root;
            var mark = c.Mark;
            if (A == null || root == null || mark == null) return;
            // recenzja 624-quests: tla kart/tytulu sa przypinane z GlobalPosition/Size - bez pomiaru zostalyby pergaminem na caly ekran (nad arrasem)
            bool pin = Geom624.Ok;
            c.Backdrop(mark, 1);   // len i arras zaraz po Standard.Background (z ilustracja background_quest)

            var left = c.FindById(root, "LeftListParent");
            var sb = c.FindById(root, "QuestLogScrollbar");
            var right = sb != null ? sb.ParentWidget : null;
            var main = left != null ? left.ParentWidget : (right != null ? right.ParentWidget : null);
            float mainMT = main != null ? main.MarginTop : 35f;
            _qLeft = left; _qRight = right;
            _qVm = QuestsVm624(c.Owner);

            // tytul ekranu: tabliczka tabbar_standart (bez Id - po sprite) -> wstega band_title pod napisem
            var title = c.FindBySprite(root, "StdAssets\\tabbar_standart");
            _qTitleText = null;
            if (title != null)
            {
                c.PutSpr(title, null);
                for (int i = 0; i < title.ChildCount; i++)
                {
                    var t = title.GetChild(i) as BrushWidget;
                    if (t == null || Scr624Ctx.IsOurs(t)) continue;
                    _qTitleText = t;
                    var b = c.Own(t);
                    // 299r3 (R2-40): tytul jak SKILLS - jasne pismo #ead6a2 32 j. na ciemnej tabliczce B (krolestwo/dark_plate), bez obrysu
                    if (b != null && QB(c)) { Scr624Ctx.Ink(b, QLight, 32); NoHalo624(b); PzStrip(b); }
                    else if (b != null && _qStyled.Add(b)) Scr624Ctx.Ink(b, Ink624.Text);
                    break;
                }
                if (c.IntroDone) c.Put(title, F624.MT, c.Orig(title, F624.MT) + 40f);
                if (_qTitleText != null && pin)
                {
                    if (QB(c)) { c.RemoveBg("q_title"); c.InsertBg(mark, "q_title_b", "krolestwo/dark_plate", 0f, 0f, 0f, 0f, 1f, 3); }
                    else c.InsertBg(mark, "q_title", "band_title", 0f, 0f, 0f, 0f, 1f, 3);
                }
            }
            else c.Miss("tytul zadan (sprite tabbar_standart)");

            // lewa karta
            if (left != null)
            {
                if (pin) c.InsertBg(mark, "q_left", "sheet", 0f, 0f, 0f, 0f, 1f, 3);
                FrameOff(c, left);
                if (c.IntroDone) c.Put(left, F624.MT, Math.Max(c.Orig(left, F624.MT), QTop - mainMT));
                StyleLeftCard(c, left);
                c.InkPass(left, _qNoDropdown);
                if (QB(c)) { QLeftEdge(c, left); QDropB(c, left); QScrollB(c, left); }
                NoHaloOurs624(c, left);   // 624z: naglowki grup (Active/Old Quests) bez czarnej poswiaty gry na pergaminie
            }
            else c.Miss("lewa karta zadan (LeftListParent)");

            // listy wierszy
            _qActive = c.FindById(root, "ActiveQuestsList");
            _qOld = c.FindById(root, "OldQuestsList");
            _qStages = c.FindById(root, "CurrentQuestStagesList");
            if (_qActive != null) c.Rows("q_active", _qActive, _qRowActive);
            if (_qOld != null) c.Rows("q_old", _qOld, _qRowOld);
            if (_qKeys.Count > 64) PruneStageKeys(c);   // recenzja 624-quests: wpisy etapow poprzednich zadan (wypadly z drzewa) - bez narastania
            if (_qStages != null) c.Rows("q_stages", _qStages, _qStage);
            _qActive0 = First(_qActive); _qOld0 = First(_qOld); _qStages0 = First(_qStages);

            // prawa karta "pismo"
            if (right != null)
            {
                if (pin) c.InsertBg(mark, "q_right", "sheet", 0f, 0f, 0f, 0f, 1f, 3);
                var head = FindTitleBox(c, right);
                var sp = ChildOfType(right, "ScrollablePanel");
                if (c.IntroDone)
                {
                    c.Put(right, F624.MT, Math.Max(c.Orig(right, F624.MT), QTop + QRightTitle - mainMT));
                    c.Put(right, F624.MR, 40f);
                    if (head != null) { c.Put(head, F624.ML, QB(c) ? QTitleML(c, head) : 20f); c.Put(head, F624.MR, QInfoW); }
                    c.Put(sb, F624.MT, c.Orig(sb, F624.MT) + 40f);
                    if (sp != null)
                    {
                        c.Put(sp, F624.MT, c.Orig(sp, F624.MT) + 40f);
                        float w = Geom624.Ok ? Geom624.SizeX(right) * Inv(c) : 0f;
                        if (w > 100f)
                        {
                            float extra = Math.Max(0f, w - 50f - 30f - QColumn);
                            float mlPrev = sp.MarginLeft;
                            float ml = Math.Max(c.Orig(sp, F624.ML), 50f + extra * 0.5f);
                            // 299r5 (kryt-r4 R4-58: dwie lewe krawedzie - tytul x 740, tresc x 865): w stylu B tresc etapow od tej samej krawedzi co
                            // tytul (pomiar: roznica lewych krawedzi napisow, okno etapow przesuniete o nia; zbiega sie)
                            if (QB(c) && head != null) { float a = QAlignLeft(c, head, mlPrev); if (a >= 0f) ml = a; }
                            c.Put(sp, F624.ML, ml);
                            c.Put(sp, F624.MR, Math.Max(c.Orig(sp, F624.MR), 30f + extra * 0.5f));
                        }
                    }
                    // Done na srodku dolu prawej karty (wysrodkowany w [ML, szer. - MR]; wysokosc robi baza)
                    var close = FindCloseButtons(c, root);
                    var top = close;
                    while (top != null && top.ParentWidget != null && !ReferenceEquals(top.ParentWidget, mark)) top = top.ParentWidget;
                    bool lowB = A.Style == StylB299.Style;   // 299r1: styl B - Done w miejscu gry (srodek ekranu), RoomQuests624/CloseLowB
                    if (lowB && top != null) { c.Put(top, F624.ML, c.Orig(top, F624.ML)); c.Put(top, F624.MR, c.Orig(top, F624.MR)); }
                    else if (top != null && ReferenceEquals(top.ParentWidget, mark) && Geom624.Ok)
                    {
                        // recenzja 624-quests: bez PositionXOffset wjazdu (VisualDefinition RightPanel, cel 0) - Done od razu w miejscu docelowym
                        float k = Inv(c), sw = Geom624.SizeX(mark) * k, x0 = (Geom624.PosX(right) - Geom624.PosX(mark)) * k - right.PositionXOffset, rw = Geom624.SizeX(right) * k;
                        if (sw > 100f && rw > 100f)
                        {
                            c.Put(top, F624.ML, Math.Max(0f, x0));
                            c.Put(top, F624.MR, Math.Max(0f, sw - x0 - rw));
                        }
                    }
                }
                c.InkPass(right);
                if (head != null && A.Style == StylB299.Style) QTitleFit(c, head);
                if (QB(c)) QScrollB(c, right);
            }
            else c.Miss("prawa kolumna zadan (rodzic QuestLogScrollbar)");

            // okienko dni/zleceniodawcy (357x205 w prawym gornym rogu ekranu) -> w naglowek prawej karty
            var daysW = c.FindByBrush(root, "Quest.InfoBox.RemainingTime");
            _qDays = daysW as TextWidget;
            var info = daysW != null && daysW.ParentWidget != null ? daysW.ParentWidget.ParentWidget : null;
            _qInfo = info;
            if (info != null && ReferenceEquals(info.ParentWidget, mark))
            {
                if (c.IntroDone)
                {
                    c.Put(info, F624.MR, 70f);
                    c.Put(info, F624.MT, QTop - 2f);
                }
                // 624z: okienko ma WLASNA tabliczke pergaminu (sheet_plain pod trescia: dni x 55..190, zleceniodawca x 200..338, y 25..170) -
                // prawa karta bywa schowana (zadnego zadania / stare zadanie bez etapow), a wtedy atrament "Quest Given By" lezal na ciemnym lnie;
                // pismo 14 pt gry -> 18 (na pergaminie atramentem nieczytelne), bez czarnej poswiaty
                // 299r3 (R2-40): w stylu B mosiezna ramka z pergaminem (krolestwo/brass_frame) zamiast szarej ramy arkusza
                if (QB(c)) { c.RemoveBg("q_info"); c.InsertBg(info, "q_info_b", "krolestwo/brass_frame", 40f, 14f, 10f, 24f); }
                else c.InsertBg(info, "q_info", "sheet_plain", 40f, 14f, 10f, 24f);
                c.InkPass(info);
                InfoText624(c, info);
                if (QB(c)) { try { QGiverB(c, info); } catch (Exception e) { c.Stumble("zadania zleceniodawca B", e); } }
                _qLastDays = int.MinValue;
            }
            else c.Miss("okienko dni i zleceniodawcy (Quest.InfoBox.RemainingTime)");

            PinAll(c);
        }

        static partial void TickQuests624(Scr624Ctx c)
        {
            if (!c.Skin || !c.SkinApplied || c.A == null) return;
            PinAll(c);
            // ta sama liczba wierszy po sortowaniu albo po wyborze innego zadania (etapy od nowa) - RowWatcher nie widzi, przeglad od razu
            if ((_qActive != null && !ReferenceEquals(First(_qActive), _qActive0)) || (_qOld != null && !ReferenceEquals(First(_qOld), _qOld0))
                || (_qStages != null && !ReferenceEquals(First(_qStages), _qStages0)))
                c.Resweep = true;
            // dni do konca: 3 i mniej czerwienia
            if (_qDays != null)
            {
                int d = _qDays.IntText;
                if (d != _qLastDays)
                {
                    var b = c.Own(_qDays);
                    if (b != null) { Scr624Ctx.Ink(b, d > 0 && d <= 3 ? Ink624.Rubric : Ink624.Text); _qLastDays = d; }
                }
            }
        }

        static partial void ForgetQuests624(Scr624Ctx c)
        {
            // po przywroceniu pola _clonedBrush lewej karty renderer musi wziac pedzel gry z powrotem
            if (_qFrameFor != null) { try { _qFrameFor.OnBrushChanged(); } catch { } }
            _qFrameFor = null; _qFrameMine = null;
            _qLeft = _qRight = _qTitleText = _qActive = _qOld = _qStages = _qActive0 = _qOld0 = _qStages0 = null;
            _qDays = null; _qLastDays = int.MinValue; _qVm = null; _qInfo = null;
            _qStyled.Clear(); _qKeys.Clear(); _qSub.Clear(); _qFound.Clear();
        }

        // ------------------------------------------------------------ lewa karta

        /// <summary>Frame1Brush lewej karty (BrushListPanel - nie BrushWidget, Own bazy go nie bierze): wlasny klon bez warstw w polu _clonedBrush
        /// przez PutMember (zapis i przywrocenie bazy; renderer odswiezany w ForgetQuests624).</summary>
        private static void FrameOff(Scr624Ctx c, Widget left)
        {
            var bl = left as BrushListPanel;
            if (bl == null) { c.Miss("ramka lewej karty (LeftListParent nie jest BrushListPanel)"); return; }
            if (_qFrameMine == null || !ReferenceEquals(_qFrameFor, bl))
            {
                var game = c.OrigMember(bl, "_clonedBrush") as Brush ?? bl.Brush;
                if (game == null) return;
                _qFrameMine = game.Clone();
                Scr624Ctx.HideLayers(_qFrameMine);
                _qFrameFor = bl;
            }
            bool was = ReferenceEquals(bl.ReadOnlyBrush, _qFrameMine);
            if (c.PutMember(bl, "_clonedBrush", _qFrameMine) && !was) bl.OnBrushChanged();
        }

        private static void StyleLeftCard(Scr624Ctx c, Widget left)
        {
            var A = c.A;
            _qFound.Clear();
            var all = c.All(left);
            for (int i = 0; i < all.Count; i++) _qFound.Add(all[i]);   // lista All wspolna - kopia przed zmianami
            Widget header = null;
            int toggles = 0;
            for (int i = 0; i < _qFound.Count; i++)
            {
                var w = _qFound[i];
                var bw = w as BrushWidget;
                if (bw == null)
                {
                    var s = c.OrigSprite(w);
                    if (header == null && s != null && s.Name != null && s.Name.EndsWith("header left", StringComparison.Ordinal)) header = w;
                    continue;
                }
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == "Quest.LeftPanel.Toggle")
                {
                    // naglowek grupy (Active/Old Quests): bez kafla, sznur z wezlem u dolu
                    var b = c.Own(bw);
                    if (b != null && _qStyled.Add(b)) Scr624Ctx.HideLayers(b);
                    var r = c.InsertBg(w, "q_rule" + toggles, "section_rule", 24f, 0f, 24f, 4f, 1f, 0);
                    toggles++;
                    if (r != null)
                    {
                        if (r.HeightSizePolicy != SizePolicy.Fixed) r.HeightSizePolicy = SizePolicy.Fixed;
                        if (r.SuggestedHeight != 16f) r.SuggestedHeight = 16f;
                        if (r.VerticalAlignment != VerticalAlignment.Bottom) r.VerticalAlignment = VerticalAlignment.Bottom;
                    }
                }
                else if (bn == "Party.Toggle.ExpandIndicator")
                {
                    var b = c.Own(bw);
                    if (b != null && _qStyled.Add(b)) TintAll(b, Ink624.Text);
                }
                else if (bn == "Quest.Sorting.Dropdown.Center.Small")
                {
                    var b = c.Own(bw);
                    // 299r5 (kryt-r4 R4-58: Sort by bordowa plyta): lista rozwijana B warstwy globalnej (Arm299 dropdown, R4-12), bez niej drop_b
                    var dn = KeG299(@"Arm299\dropdown") ?? KdS(c, "drop_b");
                    var dh = KeG299(@"Arm299\dropdown_hover") ?? KdS(c, "drop_b_h") ?? dn;
                    if (b != null && dn != null) { KdPlate(b, dn, dh, dh, dh, dn, null); continue; }   // 299r3 (R2-40): lista rozwijana B
                    if (b != null && _qStyled.Add(b))
                    {
                        Scr624Ctx.LayerSprite(b, "Default", A.Get("btn_parch_normal"), true);
                        Scr624Ctx.LayerSprite(b, "Hovered", A.Get("btn_parch_hover"), true);
                        Scr624Ctx.ZeroOffsets(b);
                    }
                }
            }
            _qFound.Clear();
            if (header != null)
            {
                c.PutSpr(header, null);
                var line = c.InsertBg(header, "q_hdr", "divider_ink", 0f, 0f, 0f, 4f, 0.9f, 0);
                if (line != null)
                {
                    if (line.WidthSizePolicy != SizePolicy.Fixed) line.WidthSizePolicy = SizePolicy.Fixed;
                    if (line.HeightSizePolicy != SizePolicy.Fixed) line.HeightSizePolicy = SizePolicy.Fixed;
                    if (line.SuggestedWidth != 420f) line.SuggestedWidth = 420f;
                    if (line.SuggestedHeight != 12f) line.SuggestedHeight = 12f;
                    if (line.HorizontalAlignment != HorizontalAlignment.Center) line.HorizontalAlignment = HorizontalAlignment.Center;
                    if (line.VerticalAlignment != VerticalAlignment.Bottom) line.VerticalAlignment = VerticalAlignment.Bottom;
                }
            }
            else c.Miss("naglowek listy zadan (sprite 'Quest\\header left')");
        }

        /// <summary>Wiersz zadania: pedzel przejrzysty, najechany/wcisniety - row_hover, wybrany - row_sel; nazwa atramentem (stare #6B5640), dni
        /// wyblakle; ikony gry -> drzeworyt (fabula - korona, Naval - statek z VM wedlug indeksu wiersza); kulka IsUpdated -> rozeta.</summary>
        private static void QuestRow(Scr624Ctx c, Widget row, int index, bool old)
        {
            var A = c.A;
            if (A == null) return;
            var bw = row as BrushWidget;
            if (bw != null)
            {
                var b = c.Own(bw);
                if (b != null && _qStyled.Add(b)) RowBrush(b, A.Get("row_hover"), A.Get("row_sel"));
            }
            bool naval = false;
            if (_qVm != null)
            {
                try
                {
                    var list = old ? _qVm.OldQuestsList : _qVm.ActiveQuestsList;
                    if (list != null && index >= 0 && index < list.Count && list[index] != null) naval = list[index].IsNavalQuest;
                }
                catch { }
            }
            Subtree(row);
            for (int i = 1; i < _qSub.Count; i++)
            {
                var w = _qSub[i];
                var tw = w as BrushWidget;
                if (tw != null)
                {
                    if (w.Id == "QuestNameText")
                    {
                        var b = c.Own(tw);
                        if (b != null && _qStyled.Add(b)) Scr624Ctx.Ink(b, old ? QOld : Ink624.Text);
                    }
                    else if (w.Id == "QuestDateText")
                    {
                        var b = c.Own(tw);
                        if (b != null && _qStyled.Add(b)) Scr624Ctx.Ink(b, Ink624.Faded);
                    }
                    continue;
                }
                var s = c.OrigSprite(w);
                string n = s != null ? s.Name : null;
                if (n == null) continue;
                // 299r3 (R2-40): znaczniki stanu (wykonane / porazka) w tuszu - zielen i rubryka atramentu zamiast jaskrawych ikon gry
                // 299r4 (kryt-r3 R3-50): wykonane - mosiadz, porazka - tusz (czerwony X gry nadal czerwony na pergaminie)
                if (QB(c) && (w.Id == "QuestDoneCheckmark" || n.EndsWith("icon_quest_done_checkmark", StringComparison.Ordinal))) { c.PutCol(w, QBrass); continue; }
                if (QB(c) && (w.Id == "QuestFailedMark" || n.EndsWith("icon_quest_failed_mark", StringComparison.Ordinal))) { c.PutCol(w, QInk); continue; }
                string icon = null;
                if (n.EndsWith("icon_issue_active_square", StringComparison.Ordinal)) icon = naval ? "icon_ship" : "icon_scroll";
                else if (n.EndsWith("icon_issue_available_square", StringComparison.Ordinal)) icon = naval ? "icon_ship" : "icon_book";
                else if (n.EndsWith("icon_story_quest_active_square", StringComparison.Ordinal) || n.EndsWith("icon_story_quest_available", StringComparison.Ordinal)) icon = "icon_crown";
                else if (n.EndsWith("text_ball_ring", StringComparison.Ordinal))
                {
                    var r = A.Get("rosette");
                    if (r != null) { c.PutSpr(w, r); c.PutCol(w, Color.White); }
                    continue;
                }
                if (icon == null) continue;
                var sp = A.Get(icon);
                if (sp == null) { c.Miss("ikona '" + icon + "'"); continue; }
                c.PutSpr(w, sp);
                c.Put(w, F624.SW, 38f);
                c.Put(w, F624.SH, 38f);
            }
            _qSub.Clear();
        }

        // ------------------------------------------------------------ prawa karta: etapy

        /// <summary>Wpis etapu: tresc atramentem min. 24 (linki/wyroznienia czerwienia), "dni temu" wyblakle, pasek etapu fill_ochre, kreska z rombem pod wpisem.</summary>
        private static void QuestStage(Scr624Ctx c, Widget item, int index)
        {
            var A = c.A;
            if (A == null) return;
            Subtree(item);
            _qStonesDone = false;
            for (int i = 1; i < _qSub.Count; i++)
            {
                var w = _qSub[i];
                var bw = w as BrushWidget;
                if (bw != null)
                {
                    string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                    if (QB(c) && bn == "StageTask.ProgressStone" && _qStonesDone) continue;   // 299r5: pasek ciagly (QStonesB)
                    if (QB(c) && bn == "StageTask.ProgressStone")
                    {
                        // 299r3 (R2-40): kamien postepu - osiagniety wosk/ochra w zelaznej oprawie, brak - ciemna wneka (bez alfy 0,2 gry)
                        var b = c.Own(bw);
                        var sf = KdS(c, "stone_full");
                        if (b != null && sf != null) KdPlate(b, sf, sf, sf, sf, KdS(c, "stone_empty"), null);
                        continue;
                    }
                    if (QB(c) && Scr624Ctx.IsType(w.GetType(), "QuestProgressVisualWidget"))
                    {
                        // rama paska: obrazek quest_progress_frame_9 (warstwa pedzla) -> nasza rama zelazna W PEDZLE widzetu.
                        // 299r4 (kryt-r3 R3-50, REGRESJA): rama byla tlem-dzieckiem StretchToParent w widzecie CoverChildren - Gauntlet mierzyl ja
                        // dostepnym miejscem calej listy etapow, widzet rosl na cala karte, a wpisy pod nim (Raided Village Count 2/3, nastepne
                        // etapy) wypadaly poza okno przewijania; teraz rama ma rozmiar paska (kamienie + 15 j. marginesu gry)
                        var b = c.Own(bw);
                        var pf = KdS(c, "prog_frame");
                        if (b != null && pf != null) KdPlate(b, pf, pf, pf, pf, pf, null);
                        else if (b != null) Scr624Ctx.HideLayers(b);
                        string pk;
                        if (_qKeys.TryGetValue(w, out pk)) c.RemoveBg(pk);
                    }
                    if (bn == "QuestStageTextBrush")
                    {
                        var b = c.Own(bw);
                        if (b != null && _qStyled.Add(b)) InkStage(b);
                    }
                    else if (bn == "QuestStage.DaysAgo.Text")
                    {
                        var b = c.Own(bw);
                        if (b != null && _qStyled.Add(b)) Scr624Ctx.Ink(b, Ink624.Faded);
                    }
                    continue;
                }
                var s = c.OrigSprite(w);
                if (QB(c) && Scr624Ctx.IsType(w.GetType(), "QuestProgressVisualWidget"))
                {
                    // 299r3 (R2-40): rama paska postepu jako sprite widzetu (gdy widzet nie jest BrushWidget) - nasza rama zelazna;
                    // 299r4 (R3-50): sprite samego widzetu (rozmiar z dzieci), bez tla-dziecka rozpychajacego liste etapow
                    c.PutSpr(w, KdS(c, "prog_frame"));
                    string pk;
                    if (_qKeys.TryGetValue(w, out pk)) c.RemoveBg(pk);
                    _qStonesDone = QStonesB(c, w);
                    continue;
                }
                if (s != null && s.Name != null && s.Name.EndsWith("slider_fill", StringComparison.Ordinal))
                {
                    var f = A.Get("fill_ochre");
                    if (f != null) c.PutSpr(w, f);
                }
            }
            _qSub.Clear();
            if (item is ListPanel) return;
            string key;
            if (!_qKeys.TryGetValue(item, out key)) { key = "q_stage" + (++_qKeyN); _qKeys[item] = key; }
            var d = c.InsertBg(item, key, "divider_ink", 0f, 0f, 0f, 0f, 0.8f, 0);
            if (d == null) return;
            if (d.WidthSizePolicy != SizePolicy.Fixed) d.WidthSizePolicy = SizePolicy.Fixed;
            if (d.HeightSizePolicy != SizePolicy.Fixed) d.HeightSizePolicy = SizePolicy.Fixed;
            if (d.SuggestedWidth != 240f) d.SuggestedWidth = 240f;
            if (d.SuggestedHeight != 12f) d.SuggestedHeight = 12f;
            if (d.HorizontalAlignment != HorizontalAlignment.Center) d.HorizontalAlignment = HorizontalAlignment.Center;
            if (d.VerticalAlignment != VerticalAlignment.Bottom) d.VerticalAlignment = VerticalAlignment.Bottom;
            float off = Math.Max(6f, item.MarginBottom * 0.5f + 6f);   // w odstepie miedzy wpisami (RightPanel.QuestStage.Margin.Bottom)
            if (d.PositionYOffset != off) d.PositionYOffset = off;
        }

        /// <summary>624z: napisy okienka dni/zleceniodawcy (juz z naszym klonem po InkPass): pismo min. 18, bez obrysu i poswiaty.</summary>
        private static void InfoText624(Scr624Ctx c, Widget info)
        {
            Subtree(info);
            for (int i = 1; i < _qSub.Count; i++)
            {
                var w = _qSub[i];
                if (!(w is TextWidget) && !(w is RichTextWidget)) continue;
                var b = ((BrushWidget)w).ReadOnlyBrush;
                if (b == null || !c.Ours(b)) continue;
                NoHalo624(b);
                foreach (var st in b.Styles) if (st != null && st.FontSize < 18) st.FontSize = 18;
            }
            _qSub.Clear();
        }

        private static readonly List<Widget> _qDeadKeys = new List<Widget>();

        /// <summary>Klucze kresek etapow, ktorych wpisy wypadly z drzewa (ich tla zdejmuje Prune bazy - rodzic poza drzewem).</summary>
        private static void PruneStageKeys(Scr624Ctx c)
        {
            _qDeadKeys.Clear();
            foreach (var kv in _qKeys) if (!c.Alive(kv.Key)) _qDeadKeys.Add(kv.Key);
            for (int i = 0; i < _qDeadKeys.Count; i++) _qKeys.Remove(_qDeadKeys[i]);
            _qDeadKeys.Clear();
        }

        // ------------------------------------------------------------ tla kart przypiete do prostokatow paneli

        private static void PinAll(Scr624Ctx c)
        {
            if (!Geom624.Ok || c.Root == null || c.Mark == null) return;
            float k = Inv(c);
            float bottom = c.ScreenHU - c.Line - 2f;   // 624z-baza: ekran ze strony UI
            Pin(c, c.OurBg("q_left"), _qLeft, QPad, QPad, QPad, QPad, bottom, k);
            Pin(c, c.OurBg("q_right"), _qRight, 24f, QPad + QRightTitle, 10f, QPad, bottom, k);
            if (QB(c)) QGapEng(c, k);
            Pin(c, c.OurBg("q_title"), _qTitleText, 70f, 8f, 70f, 8f, 0f, k);
            Pin(c, c.OurBg("q_title_b"), _qTitleText, QTitlePad, 6f, QTitlePad, 6f, 0f, k);   // 299r3: ok. 16 j. pola od napisu do ozdobnego konca
            // 624z: tabliczka okienka dni/zleceniodawcy tylko, gdy cos w nim widac (dni albo zleceniodawca)
            var qi = c.OurBg("q_info") ?? c.OurBg("q_info_b");
            if (qi != null && _qInfo != null)
            {
                bool any = false;
                for (int i = 0; i < _qInfo.ChildCount && !any; i++) { var ch = _qInfo.GetChild(i); any = ch != null && !Scr624Ctx.IsOurs(ch) && ch.IsVisible; }
                if (qi.IsVisible != any) qi.IsVisible = any;
                if (any && QB(c) && ReferenceEquals(qi, c.OurBg("q_info_b"))) QInfoFit(c, qi, k);
            }
        }

        /// <summary>Nasze tlo (dziecko QuestsScreenWidget) na prostokat celu + zapasy; dol nie nizej niz maxBottom (jednostki od gory, 0 - bez limitu).</summary>
        private static void Pin(Scr624Ctx c, Widget bg, Widget t, float pl, float pt, float pr, float pb, float maxBottom, float k)
        {
            if (bg == null) return;
            bool vis = t != null && t.IsVisible && c.Alive(t);
            float w = vis ? Geom624.SizeX(t) * k : 0f, h = vis ? Geom624.SizeY(t) * k : 0f;
            if (w < 1f || h < 1f) { if (bg.IsVisible) bg.IsVisible = false; return; }
            var p = bg.ParentWidget;
            float px = p != null ? Geom624.PosX(p) * k : 0f, py = p != null ? Geom624.PosY(p) * k : 0f;
            float x = Geom624.PosX(t) * k - px, y = Geom624.PosY(t) * k - py;
            float l = x - pl, tp = y - pt, r = x + w + pr, b = y + h + pb;
            if (maxBottom > 0f && b > maxBottom - py) b = Math.Max(y + h, maxBottom - py);
            if (bg.WidthSizePolicy != SizePolicy.Fixed) bg.WidthSizePolicy = SizePolicy.Fixed;
            if (bg.HeightSizePolicy != SizePolicy.Fixed) bg.HeightSizePolicy = SizePolicy.Fixed;
            if (bg.HorizontalAlignment != HorizontalAlignment.Left) bg.HorizontalAlignment = HorizontalAlignment.Left;
            if (bg.VerticalAlignment != VerticalAlignment.Top) bg.VerticalAlignment = VerticalAlignment.Top;
            Near(bg, F624.ML, l); Near(bg, F624.MT, tp); Near(bg, F624.SW, r - l); Near(bg, F624.SH, b - tp);
            if (bg.MarginRight != 0f) bg.MarginRight = 0f;
            if (bg.MarginBottom != 0f) bg.MarginBottom = 0f;
            if (!bg.IsVisible) bg.IsVisible = true;
        }

        /// <summary>Wartosc naszego widzetu tylko przy zmianie wiekszej niz 0,25 j. (bez przeliczania ukladu co klatke).</summary>
        private static void Near(Widget w, F624 f, float v)
        {
            switch (f)
            {
                case F624.ML: if (Math.Abs(w.MarginLeft - v) > 0.25f) w.MarginLeft = v; break;
                case F624.MT: if (Math.Abs(w.MarginTop - v) > 0.25f) w.MarginTop = v; break;
                case F624.SW: if (Math.Abs(w.SuggestedWidth - v) > 0.25f) w.SuggestedWidth = v; break;
                case F624.SH: if (Math.Abs(w.SuggestedHeight - v) > 0.25f) w.SuggestedHeight = v; break;
            }
        }

        // ------------------------------------------------------------ 299r3 (kryt-r2 R2-40): zadania w stylu B

        private static readonly Color QLight = Color.ConvertStringToColor("#EAD6A2FF");
        private const float QTitlePad = 30f;   // tabliczka tytulu: konce 22 j. + 8 j. = ok. 16 j. pola od napisu do ozdobnego konca

        // ------------------------------------------------------------ 299r4 (kryt-r3 R3-50)

        private static readonly Color QBrass = Color.ConvertStringToColor("#A8823CFF");   // znacznik wykonania - mosiadz
        private static readonly Color QInk = Color.ConvertStringToColor("#2B1D12FF");     // znacznik porazki - tusz

        /// <summary>R3-50: suwaki kart (QuestLogScrollbar - SPParty\ScrollBar01TrackBG czarny, QuestsScrollbar) w stylu B: tor scroll_track,
        /// uchwyt scroll_knob (pedzel FaceGen.Scrollbar.Handle - warstwa Default we wlasnym klonie).</summary>
        private static void QScrollB(Scr624Ctx c, Widget root)
        {
            var track = KeG299(@"Arm299\scroll_bed") ?? c.A.Get("scroll_track");
            var knob = KeG299(@"Arm299\scroll_handle") ?? c.A.Get("scroll_knob");
            if (track == null || knob == null) return;
            Subtree(root);
            for (int i = 0; i < _qSub.Count; i++)
            {
                var sb = _qSub[i] as ScrollbarWidget;
                if (sb == null) continue;
                if (c.OrigSprite(sb) != null) c.PutSpr(sb, track);
                else QScrollBedB(c, sb, track);   // 299r5 (R4-58): Standard.VerticalScrollbar - czarne loze w pedzlu Scrollbar.Vertical i rodzenstwie
                for (int j = 0; j < sb.ChildCount; j++)
                {
                    var ch = sb.GetChild(j);
                    if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                    var bw = ch as BrushWidget;
                    if (ReferenceEquals(ch, sb.Handle))
                    {
                        if (bw != null) { var b = c.Own(bw); if (b != null) { Scr624Ctx.LayerSprite(b, "Default", knob, true); Scr624Ctx.ZeroOffsets(b); } }
                        else c.PutSpr(ch, knob);
                        continue;
                    }
                    if (bw == null && c.OrigSprite(ch) != null) { c.PutSpr(ch, track); c.PutCol(ch, Color.White); c.Put(ch, F624.Alpha, 1f); }
                }
            }
            _qSub.Clear();
        }

        private static PropertyInfo _qGiverP, _qNameP;
        private static Type _qGiverT;

        /// <summary>R3-50: zleceniodawca w okienku dni - portret 96 x 72 j. w mosieznej ramce (krolestwo/brass_frame, tlo-rodzenstwo), pod nim imie
        /// (HeroVM.NameText z VM ekranu) atramentem 15 j. w jednej linii z wielokropkiem.</summary>
        private static void QGiverB(Scr624Ctx c, Widget info)
        {
            Widget img = null;
            Subtree(info);
            for (int i = 1; i < _qSub.Count && img == null; i++)
                if (Scr624Ctx.IsType(_qSub[i].GetType(), "ImageIdentifierWidget") && _qSub[i].ParentWidget is ButtonWidget) img = _qSub[i];
            _qSub.Clear();
            if (img == null) return;
            var btn = img.ParentWidget;
            // recenzja r4: portret 96 x 72 j., gdy przycisk ma miejsce (gra: StretchToParent ok. 145 j.); przycisk nizszy - portret mniejszy (min. 40 j.),
            // zeby nie wyszedl poza ramke, imie zawsze w pasie 30 j. pod portretem
            float bh0 = Geom624.Ok ? Geom624.SizeY(btn) * Inv(c) : 0f;
            float ph = bh0 > 1f ? Math.Max(40f, Math.Min(72f, bh0 - 30f - 20f)) : 72f, pw = (float)Math.Round(ph * 4f / 3f);
            c.Put(img, F624.SW, pw); c.Put(img, F624.SH, ph); c.Put(img, F624.MB, 30f);
            if (btn.WidthSizePolicy == SizePolicy.Fixed) c.Put(btn, F624.SW, Math.Max(c.Orig(btn, F624.SW), 140f));
            c.InsertBgSibling(img, "q_giver_frame", "krolestwo/brass_frame", 6f);
            string nm = null;
            try
            {
                var vm = _qVm;
                if (vm != null)
                {
                    if (_qGiverP == null) _qGiverP = vm.GetType().GetProperty("CurrentQuestGiverHero", BindingFlags.Instance | BindingFlags.Public);
                    var h = _qGiverP != null ? _qGiverP.GetValue(vm, null) : null;
                    if (h != null)
                    {
                        if (!ReferenceEquals(h.GetType(), _qGiverT)) { _qGiverT = h.GetType(); _qNameP = _qGiverT.GetProperty("NameText", BindingFlags.Instance | BindingFlags.Public); }
                        nm = _qNameP != null ? _qNameP.GetValue(h, null) as string : null;
                    }
                }
            }
            catch { nm = null; }
            var box = c.KBox(btn, "q_giver_name");
            if (box == null) return;
            float bh = Geom624.Ok ? Geom624.SizeY(btn) * Inv(c) : 0f, bw = Geom624.Ok ? Geom624.SizeX(btn) * Inv(c) : 0f;
            bool vis = !string.IsNullOrEmpty(nm) && bh >= 40f + 30f && img.IsVisible && btn.IsVisible;
            if (box.IsVisible != vis) box.IsVisible = vis;
            if (!vis) return;
            Scr624Ctx.KPlace(box, -10f, bh - 26f, bw + 20f, 24f);
            var src = QFirstText(btn);
            var t = c.KText(box, "q_giver_name_t", src != null ? src.ReadOnlyBrush : null, 15, Ink624.Text);
            if (t == null) return;
            string cut = KdCut(t, nm, bw + 16f);
            if (t.Text != cut) t.Text = cut;
        }

        private static BrushWidget QFirstText(Widget w)
        {
            for (int i = 0; i < w.ChildCount; i++) { var t = w.GetChild(i) as BrushWidget; if (t is TextWidget && !Scr624Ctx.IsOurs(t)) return t; }
            return null;
        }

        /// <summary>Grafika B paczki krolestwa/encyklopedii/zadan dostepna (styl 6, podfolder krolestwo/).</summary>
        private static bool QB(Scr624Ctx c) { return KdS(c, "drop_b") != null; }

        /// <summary>R2-40: lewa karta przycieta przy x=0 - jej tlo (QPad 14 j. poza panel) zaczyna sie 16 j. od lewej krawedzi ekranu (pomiar po animacji
        /// wejscia, margines = obecny + roznica).</summary>
        private static void QLeftEdge(Scr624Ctx c, Widget left)
        {
            if (!c.IntroDone || !Geom624.Ok) return;
            float x = Geom624.PosX(left) * Inv(c) - (c.Mark != null ? Geom624.PosX(c.Mark) * Inv(c) : 0f);
            float want = 16f + QPad;
            if (x < want - 1f) c.Put(left, F624.ML, (float)Math.Round(left.MarginLeft + want - x));
        }

        /// <summary>R2-40 (recenzja r3: zostala pustka ok. 300 j. pod krotka trescia zadania): grawer atramentem (krolestwo/eng_crest - tarcza,
        /// miecze, korona) alfa 0,22 na srodku pustego pola karty, gdy pod koncem tresci (InnerPanel listy etapow) jest co najmniej 220 j.;
        /// mniej miejsca albo dluga tresc - ukryty. Nasz widzet w tle karty q_right (znika z nim). Co klatke z PinAll - zmiana tylko przy roznicy.</summary>
        private static void QGapEng(Scr624Ctx c, float k)
        {
            var bg = c.OurBg("q_right");
            if (bg == null || _qRight == null || KdS(c, "eng_crest") == null) return;
            var box = c.KBox(bg, "q_eng");
            if (box == null) return;
            var sp = ChildOfType(_qRight, "ScrollablePanel") as ScrollablePanel;
            var inner = sp != null ? sp.InnerPanel : null;
            bool show = false;
            if (inner != null && bg.IsVisible && _qRight.IsVisible)
            {
                float bgTop = Geom624.PosY(bg) * k, bgH = Geom624.SizeY(bg) * k, bgW = Geom624.SizeX(bg) * k;
                float end = (Geom624.PosY(inner) + Geom624.SizeY(inner)) * k - bgTop;
                float spEnd = (Geom624.PosY(sp) + Geom624.SizeY(sp)) * k - bgTop;
                float top = end + 24f, bot = Math.Min(bgH - QPad - 24f, spEnd);
                float gap = bot - top;
                if (gap >= 220f && bgW > 300f)
                {
                    float h = (float)Math.Floor(Math.Min(300f, gap - 20f)), w = (float)Math.Floor(h * 200f / 240f);
                    Scr624Ctx.KPlace(box, (float)Math.Round((bgW - w) / 2f), (float)Math.Round(top + (gap - h) / 2f), w, h);
                    var spr = c.KSpr(box, "q_eng_s", KdS(c, "eng_crest"));
                    if (spr != null)
                    {
                        if (spr.WidthSizePolicy != SizePolicy.StretchToParent) spr.WidthSizePolicy = SizePolicy.StretchToParent;
                        if (spr.HeightSizePolicy != SizePolicy.StretchToParent) spr.HeightSizePolicy = SizePolicy.StretchToParent;
                        if (spr.AlphaFactor != 0.22f) spr.AlphaFactor = 0.22f;
                    }
                    show = true;
                }
            }
            if (box.IsVisible != show) box.IsVisible = show;
        }

        /// <summary>R2-40: wybrana pozycja listy rozwijanej sortowania jasnym pismem na skorze B (InkPass dal atrament - ciemne na ciemnym).</summary>
        private static void QDropB(Scr624Ctx c, Widget left)
        {
            var btn = c.FindById(left, "DropdownButton");
            var sel = btn != null ? c.FindById(btn, "SelectedTextWidget") as BrushWidget : null;
            var b = sel != null ? c.Own(sel) : null;
            if (b == null) return;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                if (st.FontColor != QLight) st.FontColor = QLight;
                if (st.TextAlphaFactor < 1f) st.TextAlphaFactor = 1f;
            }
            PzStrip(b);
        }

        // ------------------------------------------------------------ pomocniki ekranu

        private static float Inv(Scr624Ctx c)
        {
            return c.Ctx != null && c.Ctx.CustomInverseScale > 0f ? c.Ctx.CustomInverseScale : 1f;
        }

        private static Widget First(Widget list)
        {
            if (list == null) return null;
            for (int i = 0; i < list.ChildCount; i++) { var w = list.GetChild(i); if (w != null && !Scr624Ctx.IsOurs(w)) return w; }
            return null;
        }

        private static Widget ChildOfType(Widget p, string type)
        {
            if (p == null) return null;
            for (int i = 0; i < p.ChildCount; i++) { var w = p.GetChild(i); if (w != null && Scr624Ctx.IsType(w.GetType(), type)) return w; }
            return null;
        }

        /// <summary>299r2 (kryt-r1 E21, zdjecie ekran624-zadania: tytul czarny 48 px w 2 rozjechanych liniach - wersaliki "Game of Thrones" ROT maja
        /// za mala wysokosc linii, druga linia wchodzi na pierwsza): tytul wyrownany do lewej, ciemny braz #3A2A18 bez poswiaty, pismo dobrane tak,
        /// zeby tytul zmiescil sie w JEDNEJ linii szerokosci kontenera (299r2: szerokosc z pisma pedzla, TextUnitsW624), od 36 do 24; dluzszy - 24 (2 linie
        /// przy mniejszym pismie zachodza mniej). Wlasny klon pedzla, wartosci gry z zapisu.</summary>
        private static void QTitleFit(Scr624Ctx c, Widget head)
        {
            BrushWidget t = null;
            for (int i = 0; i < head.ChildCount && t == null; i++)
            {
                var x = head.GetChild(i) as BrushWidget;
                if (x != null && Scr624Ctx.BaseName(c.GameBrush(x)) == "Quest.CenterPanel.Title.Text") t = x;
            }
            if (t == null) return;
            string s = t is RichTextWidget ? ((RichTextWidget)t).Text : t is TextWidget ? ((TextWidget)t).Text : null;
            float w = Geom624.Ok ? Geom624.SizeX(t) * Inv(c) : 0f;
            if (string.IsNullOrEmpty(s) || w < 100f) return;
            // 299r2 (recenzja pkt 6): szerokosc z pisma pedzla (wersaliki GoT szersze niz 0,72 na znak) na 1 pkt rozmiaru, +6% zapasu
            var rb = t.ReadOnlyBrush;
            float bfs = rb != null && rb.FontSize > 0 ? rb.FontSize : 24f;
            float per = TextUnitsW624(t, s) / bfs * 1.06f;
            int fs = (int)Math.Floor(Math.Max(24f, Math.Min(36f, (w - 8f) / Math.Max(0.1f, per))));
            var b = c.Own(t);
            if (b == null) return;
            Scr624Ctx.Ink(b, QTitleInk, fs);
            NoHalo624(b);
            if (b.TextHorizontalAlignment != TextHorizontalAlignment.Left) b.TextHorizontalAlignment = TextHorizontalAlignment.Left;
        }

        private static readonly Color QTitleInk = Color.ConvertStringToColor("#3A2A18FF");

        /// <summary>Kontener tytulu zadania w prawej kolumnie (dziecko kolumny z napisem Quest.CenterPanel.Title.Text).</summary>
        private static Widget FindTitleBox(Scr624Ctx c, Widget right)
        {
            for (int i = 0; i < right.ChildCount; i++)
            {
                var w = right.GetChild(i);
                if (w == null || w is BrushWidget || Scr624Ctx.IsOurs(w)) continue;
                for (int k = 0; k < w.ChildCount; k++)
                {
                    var t = w.GetChild(k) as BrushWidget;
                    if (t != null && Scr624Ctx.BaseName(c.GameBrush(t)) == "Quest.CenterPanel.Title.Text") return w;
                }
            }
            return null;
        }

        /// <summary>Poddrzewo wiersza do _qSub (bez naszych widzetow, najwyzej 400) - nie zagniezdzac.</summary>
        private static void Subtree(Widget root)
        {
            _qSub.Clear();
            _qSub.Add(root);
            for (int i = 0; i < _qSub.Count && _qSub.Count < 400; i++)
            {
                var w = _qSub[i];
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _qSub.Add(ch); }
            }
        }

        /// <summary>Pedzel wiersza: we wszystkich stylach jeden obrazek bez mnoznikow gry; Default/Disabled przezroczyste, Hovered/Pressed - wash, Selected - row_sel.</summary>
        private static void RowBrush(Brush b, Sprite hover, Sprite sel)
        {
            if (b == null || hover == null || sel == null) return;
            foreach (var l in b.Layers) Layer(l, hover, 0f);
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                Sprite s = hover; float a = 0f;
                if (st.Name == "Hovered" || st.Name == "Pressed") a = 1f;
                else if (st.Name == "Selected") { s = sel; a = 1f; }
                foreach (var l in st.GetLayers()) Layer(l, s, a);
            }
        }

        private static void Layer(IBrushLayerData l, Sprite s, float a)
        {
            if (l == null) return;
            if (!ReferenceEquals(l.Sprite, s)) l.Sprite = s;
            if (l.Color != Color.White) l.Color = Color.White;
            if (l.ColorFactor != 1f) l.ColorFactor = 1f;
            if (l.AlphaFactor != a) l.AlphaFactor = a;
            if (l.IsHidden) l.IsHidden = false;
            if (l.ExtendLeft != 0f) l.ExtendLeft = 0f;
            if (l.ExtendRight != 0f) l.ExtendRight = 0f;
            if (l.ExtendTop != 0f) l.ExtendTop = 0f;
            if (l.ExtendBottom != 0f) l.ExtendBottom = 0f;
        }

        /// <summary>Kolor wszystkich warstw we wszystkich stylach (strzalka zwijania - obrazek jasny, kolor mnozy).</summary>
        private static void TintAll(Brush b, Color c)
        {
            foreach (var l in b.Layers) if (l != null && l.Color != c) l.Color = c;
            foreach (var st in b.Styles) { if (st == null) continue; foreach (var l in st.GetLayers()) if (l != null && l.Color != c) l.Color = c; }
        }

        /// <summary>Tresc etapu: styl Default atramentem, inne jasne style (linki, wyroznienia) czerwienia; pismo min. 24.</summary>
        private static void InkStage(Brush b)
        {
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                if (st.Name == "Default") { if (st.FontColor != Ink624.Text) st.FontColor = Ink624.Text; }
                else if (Ink624.Lum(st.FontColor) > 0.6f) st.FontColor = new Color(Ink624.Rubric.Red, Ink624.Rubric.Green, Ink624.Rubric.Blue, st.FontColor.Alpha);
                if (st.FontSize < 24) st.FontSize = 24;
            }
        }

        // ------------------------------------------------------------ VM ekranu (pole typu QuestsVM, bez nazwy prywatnego pola)

        private static readonly Dictionary<Type, FieldInfo> _qVmField = new Dictionary<Type, FieldInfo>();

        /// <summary>QuestsVM ekranu zadan (pole GauntletQuestsScreen typu QuestsVM - po typie, nie po nazwie); null - inny ekran albo brak pola.</summary>
        internal static QuestsVM QuestsVm624(ScreenBase screen)
        {
            if (screen == null) return null;
            var t = screen.GetType();
            FieldInfo f;
            if (!_qVmField.TryGetValue(t, out f))
            {
                for (Type x = t; x != null && f == null; x = x.BaseType)
                    foreach (var fi in x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (typeof(QuestsVM).IsAssignableFrom(fi.FieldType)) { f = fi; break; }
                _qVmField[t] = f;
            }
            try { return f != null ? f.GetValue(screen) as QuestsVM : null; } catch { return null; }
        }

        // ------------------------------------------------------------ 299r5 (kryt-r4 R4-58, paczka r5-s624-krol-encyk)

        private static bool _qStonesDone;
        private static PropertyInfo _qBarP;
        private static Type _qBarT;

        private const float QFrameIn = 16f;   // wewnetrzna linia ramy arkusza (sheet) od jego brzegu - jak EncFrameIn
        private const float QEdge = 24f;      // R4-58: tytul i tresc 24 j. od linii ramy

        /// <summary>recenzja r5 pkt 11 (R4-58): margines kontenera tytulu, przy ktorym lewa krawedz napisu tytulu stoi 24 j. od wewnetrznej linii
        /// ramy prawej karty (arkusz q_right wystaje QPad poza kolumne, linia ramy QFrameIn od brzegu arkusza). Pomiar z poprzedniej klatki;
        /// bez pomiaru 20 j. jak w 299r4.</summary>
        private static float QTitleML(Scr624Ctx c, Widget head)
        {
            float want = QEdge + QFrameIn - QPad;
            if (!Geom624.Ok) return Math.Max(20f, want);
            BrushWidget title = null;
            for (int i = 0; i < head.ChildCount && title == null; i++)
            {
                var x = head.GetChild(i) as BrushWidget;
                if (x != null && Scr624Ctx.BaseName(c.GameBrush(x)) == "Quest.CenterPanel.Title.Text") title = x;
            }
            if (title == null || !title.IsVisible || Geom624.SizeX(title) < 1f) return Math.Max(20f, want);
            float off = (Geom624.PosX(title) - Geom624.PosX(head)) * Inv(c);   // napis wewnatrz kontenera (marginesy gry)
            return (float)Math.Round(Math.Max(0f, want - off));
        }

        /// <summary>R4-58: margines okna etapow, przy ktorym lewa krawedz pierwszego napisu etapu = lewa krawedz tytulu zadania (pomiar z poprzedniej
        /// klatki przy marginesie mlPrev). -1 - brak pomiaru (zostaje uklad 299r4).</summary>
        private static float QAlignLeft(Scr624Ctx c, Widget head, float mlPrev)
        {
            if (!Geom624.Ok || _qStages == null) return -1f;
            BrushWidget title = null;
            for (int i = 0; i < head.ChildCount && title == null; i++)
            {
                var x = head.GetChild(i) as BrushWidget;
                if (x != null && Scr624Ctx.BaseName(c.GameBrush(x)) == "Quest.CenterPanel.Title.Text") title = x;
            }
            if (title == null || !title.IsVisible) return -1f;
            Widget stage = null;
            Subtree(_qStages);
            for (int i = 1; i < _qSub.Count && stage == null; i++)
            {
                var bw = _qSub[i] as BrushWidget;
                if (bw != null && bw.IsVisible && Scr624Ctx.BaseName(c.GameBrush(bw)) == "QuestStageTextBrush" && Geom624.SizeX(bw) > 1f) stage = bw;
            }
            _qSub.Clear();
            if (stage == null) return -1f;
            float dx = (Geom624.PosX(title) - Geom624.PosX(stage)) * Inv(c);
            if (Math.Abs(dx) <= 1f) return mlPrev;
            return (float)Math.Round(Math.Max(0f, mlPrev + dx));
        }

        /// <summary>R4-58 (maly portret w duzym boxie, podpis na ramie): mosiezna ramka okienka dni/zleceniodawcy na prostokat WIDOCZNEJ zawartosci
        /// (blok dni, przycisk zleceniodawcy z portretem 96 j. i imieniem) + 16 j. pola z kazdej strony - nie stale 300 x 165 j.</summary>
        private static void QInfoFit(Scr624Ctx c, Widget qi, float k)
        {
            var info = _qInfo;
            if (info == null || qi == null) return;
            float l = float.MaxValue, t = float.MaxValue, r = float.MinValue, b = float.MinValue;
            for (int i = 0; i < info.ChildCount; i++)
            {
                var ch = info.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch) || !ch.IsVisible || !(ch is ButtonWidget || ch is ListPanel)) continue;
                float x = Geom624.PosX(ch), y = Geom624.PosY(ch), w = Geom624.SizeX(ch), h = Geom624.SizeY(ch);
                if (w < 1f || h < 1f) continue;
                l = Math.Min(l, x); t = Math.Min(t, y); r = Math.Max(r, x + w); b = Math.Max(b, y + h);
            }
            var nm = c.OurBg("q_giver_name");
            if (nm != null && nm.IsVisible && Geom624.SizeX(nm) > 1f)
            {
                l = Math.Min(l, Geom624.PosX(nm)); r = Math.Max(r, Geom624.PosX(nm) + Geom624.SizeX(nm));
                b = Math.Max(b, Geom624.PosY(nm) + Geom624.SizeY(nm));
            }
            if (l == float.MaxValue) return;
            float ix = Geom624.PosX(info), iy = Geom624.PosY(info), iw = Geom624.SizeX(info), ih = Geom624.SizeY(info);
            const float pad = 16f;
            float ml = (float)Math.Round((l - ix) * k - pad), mt = (float)Math.Round((t - iy) * k - pad);
            float mr = (float)Math.Round((ix + iw - r) * k - pad), mb = (float)Math.Round((iy + ih - b) * k - pad);
            if (Math.Abs(qi.MarginLeft - ml) > 0.25f) qi.MarginLeft = ml;
            if (Math.Abs(qi.MarginTop - mt) > 0.25f) qi.MarginTop = mt;
            if (Math.Abs(qi.MarginRight - mr) > 0.25f) qi.MarginRight = mr;
            if (Math.Abs(qi.MarginBottom - mb) > 0.25f) qi.MarginBottom = mb;
        }

        /// <summary>R4-58 (czarny suwak): suwak Standard.VerticalScrollbar - loze w pedzlu ScrollbarWidget (Scrollbar.Vertical) i rodzenstwo z obrazkami
        /// General\Scrollbar.Vertical1\scroller_* (loze bez przewijania - tor B, zatyczki - schowane).</summary>
        private static void QScrollBedB(Scr624Ctx c, ScrollbarWidget sb, Sprite track)
        {
            if (track == null) return;
            if (c.GameBrush(sb) != null)
            {
                var b = c.Own(sb);
                if (b != null) { Scr624Ctx.LayerSprite(b, "Default", track, true); Scr624Ctx.ZeroOffsets(b); }
            }
            var par = sb.ParentWidget;
            if (par == null) return;
            for (int i = 0; i < par.ChildCount; i++)
            {
                var ch = par.GetChild(i);
                if (ch == null || ReferenceEquals(ch, sb) || Scr624Ctx.IsOurs(ch) || ch is BrushWidget) continue;
                var s = c.OrigSprite(ch);
                string n = s != null ? s.Name : null;
                if (n == null || n.IndexOf("Scrollbar.Vertical1", StringComparison.Ordinal) < 0) continue;
                if (n.IndexOf("scroller_stop", StringComparison.Ordinal) >= 0) c.Put(ch, F624.Alpha, 0f);
                else { c.PutSpr(ch, track); c.PutCol(ch, Color.White); }
            }
        }

        /// <summary>R4-58 (pasek postepu - klocki): kamienie paska (BarWidget QuestProgressVisualWidget, &lt; 20 celow) jako jeden ciagly pasek w ramie
        /// zelaza (prog_frame): segmenty bez odstepow, razem 160-320 j. x 16 j., osiagniete - ochra (fill_ochre), brak (styl Disabled kamienia) - ciemne lozysko (bar_empty).
        /// true - pasek ubrany (galaz kamieni w QuestStage pomijana).</summary>
        private static bool QStonesB(Scr624Ctx c, Widget vis)
        {
            var A = c.A;
            Sprite full = A != null ? A.Get("fill_ochre") : null, empty = A != null ? A.Get("bar_empty") : null;
            if (full == null || empty == null) return false;
            var t = vis.GetType();
            if (!ReferenceEquals(t, _qBarT)) { _qBarT = t; _qBarP = t.GetProperty("BarWidget", BindingFlags.Instance | BindingFlags.Public); }
            Widget bar = null;
            try { bar = _qBarP != null ? _qBarP.GetValue(vis, null) as Widget : null; } catch { bar = null; }
            if (bar == null || !bar.IsVisible) return false;
            int n = 0;
            for (int i = 0; i < bar.ChildCount; i++) { var ch = bar.GetChild(i); if (ch is BrushWidget && !Scr624Ctx.IsOurs(ch)) n++; }
            if (n == 0) return false;
            float sw = (float)Math.Floor(Math.Max(160f, Math.Min(320f, n * 40f)) / n);
            for (int i = 0; i < bar.ChildCount; i++)
            {
                var st = bar.GetChild(i) as BrushWidget;
                if (st == null || Scr624Ctx.IsOurs(st)) continue;
                c.Put(st, F624.SW, sw); c.Put(st, F624.SH, 16f);
                c.Put(st, F624.ML, 0f); c.Put(st, F624.MR, 0f);
                var b = c.Own(st);
                if (b == null) continue;
                // recenzja r5: wszystkie kamienie maja ten sam pedzel (Quest.xml StageTask.ProgressStone), nieosiagniete roznia sie tylko
                // stylem Disabled (gra: alfa 0,2) - stan Disabled = puste lozysko, pozostale = ochra
                KdPlate(b, full, full, full, full, empty, null);
                if (b.GlobalAlphaFactor != 1f) b.GlobalAlphaFactor = 1f;
            }
            return true;
        }
    }
}
