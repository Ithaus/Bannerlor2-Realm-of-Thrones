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
    /// 624 - EKRAN POSTACI (GauntletCharacterDeveloperScreen, film CharacterDeveloper, plan 624 pkt 3.3) + wstawka Banner Kings (Decisions / Education / Faith,
    /// okna EducationInspectPopup i ReligionPopup) + okno atrybutu gry. Tylko zmiany w czasie dzialania z zapisem (Scr624Ctx), drzewo i Id gry nietkniete.
    /// MIEJSCE NAD PASKIEM (RoomCharacter624 - takze bez wygladu, przy kazdym stylu paska):
    ///  - lewa karta (VisualDefinition LeftPanel, pedzel Frame1.Broken.Left): MarginBottom = linia; gdy karta (naglowek + InnerPanel 828) nie miesci sie miedzy
    ///    MarginTop gry (90) a linia - najpierw MarginTop w gore (do 24), dopiero potem nizszy InnerPanel (ScrollablePanel przewija; kolumna atrybutow
    ///    nie przewija sie - dlatego najpierw karta w gore). Wiersz Mariner/Boatswain/Shipmaster nigdy pod paskiem;
    ///  - prawa kolumna: MarginBottom = linia + 16; lista "Party Role" (PositionYOffset -350 gry) - MarginTop w gore o tyle, ile wchodzi pod linie + 16;
    ///  - przyciski Cancel/Reset/Done podnosi baza (linia + 6); tu blok "Learning Rate / Focus Points" (dol 125 j. w grze) w gore o tyle, ile zajmuja
    ///    podniesione przyciski, a pasek XP umiejetnosci i pasek perkow razem z nim, gdy zabraknie 16 j. luzu (bez nachodzenia na przyciski);
    ///  - przy wygladzie: przyciski zamkniecia wysrodkowane nad srodkowym arkuszem (ML = 2 x przesuniecie srodka, wyrownanie Center gry zostaje).
    /// WYGLAD (ApplyCharacter624 - klucz ScreenSkin624 + ScreenSkin624Character, pasek w stylu 1):
    ///  - tlo: len (alfa 0,85) i arras 150 j. u gory zaraz po Standard.Background; srodkowy arkusz "sheet" od lewej karty do W - 410,
    ///    od 132 do linii - jako dziecko korzenia prefabu (nie wezla filmu) przed panelami (model, perki i teksty rysowane nad nim);
    ///  - 290 (wycinek jeff290-postac-ramki): arkusz styka sie z tlem lewej karty (bez pasa lnu), jego gorny sznur lezy w sznurze arrasu, proporce BK
    ///    i panel paska XP koncza sie na 126 j. nad sznurem, wnetrze 52 j. od obu brzegow (wezly arkusza wolne), tytul umiejetnosci pod sznurem,
    ///    kreska pod opisem z przerwa na liczbe poziomu;
    ///  - 289 (zdjecie Jeffa: "latka" nachodzi na model): arkusz konczy sie PRZED modelem i jego cieniem na ziemi (model 550 j. srodkiem w W - 178,
    ///    reka ok. W - 310, cien do ok. W - 395; dawniej arkusz do W - 270 i pasek perkow gry 1000 j. do ok. W - 278 - pod reka i cieniem). Wnetrze
    ///    arkusza wedlug jego krawedzi (ChSheetFit): pasek perkow, opis umiejetnosci i kreski z odstepem 30 j. od obu brzegow (lewy brzeg = ramka
    ///    ikony umiejetnosci; pozycje perkow gra liczy z Size paska - PerkSelectionBarWidget.GetXPositionOfLevelOnBar), pasek XP umiejetnosci i blok
    ///    Focus na srodku arkusza (jak przyciski zamkniecia), model 15 j. w prawo (blizej srodka Traits / Party Role);
    ///  - gora: tabbar_long bez obrazka, pod imieniem wstega band_title; przycisk listy postaci = tabliczka pergaminu (postac/name_btn*), imie atramentem,
    ///    poziom na woskowej pieczeci (seal_wax_number), panel postepu = sheet_plain, pasek XP: lozysko bar_empty + ochra; strzalki postaci = page_arrow
    ///    (Next ma HorizontalFlip w pedzlu gry - zostaje);
    ///  - lewa karta: Frame1.Broken.Left bez warstw (wlasny klon), tlo "sheet" jako rodzenstwo karty (624y; kopiuje animacje wysuwania), naglowek bez
    ///    left_panel_stone, "Skills" atramentem 40, punkty atrybutow/focus czerwienia; kafle SkillGridItem (OBA warianty siatki, RowWatcher) - klon pedzla
    ///    z warstwami postac/tile (jasny pergamin z ramka atramentu), hover jasniejszy ze zlotym sznurem, wybrany czerwona ramka; nazwy atramentem, liczba
    ///    rubryka (nie do nauki - wyblakla), kreski focus atramentem; mozaiki ROT i rozmiary kafli bez zmian (samouczek StoryMode); atrybuty (oba warianty)
    ///    na wstedze ochry (postac/attr*), skrot atramentem, liczba rubryka;
    ///  - srodek: ramka ikony umiejetnosci = frame_cord, kreski = divider_ink, opisy atramentem (+2), "VIG" rubryka, efekty umiejetnosci (wiersze
    ///    tworzone na nowo - RowWatcher); pasek perkow: lozysko postac/perk_empty, postep czerwien Bayeux (fill_red, alfa 0,75), limit nauki fill_green,
    ///    separatory atramentem alfa 0,35 - sprite'y perkow @PerkId i pedzle stanow perkow (gra je podmienia) bez zmian; pasek XP umiejetnosci: bar_empty +
    ///    fill_ochre; kreski focus atramentem; "+" focus - ikona gry w kolorze atramentu (seal_round bez plusa bylby nieczytelny);
    ///  - prawa kolumna (Traits, model, Party Role) na lnie - jasne napisy gry zostaja (czytelne na ciemnym lnie);
    ///  - BK: ListPanel bez Id z przyciskami Header.Tab.Center (rozpoznany po pedzlu, nie po pozycji) - proporce tab_* w pasie arrasu przy prawej krawedzi
    ///    (dol przycisku 6 j. nad koncem pasa; szerokosc dopasowana tak, by nie wchodzic na tabliczke imienia; za waski ekran - pod pasem), ikony
    ///    icon_star7 / icon_book / icon_scroll, napis atramentem; okna Education/Faith i okno atrybutu gry: tlo "sheet" zamiast attribute_popup_canvas,
    ///    ramki frame/canvas_gradient/frame_9 bez obrazka, przyciski ButtonBrush2 na tabliczce btn_parch_normal, dzielniki divider_ink, InkPass.
    ///    Okna nie sa przesuwane: zamkniecie okna Faith lezy poza oknem (wzgledem srodka ekranu) - przesuniecie okna oderwaloby je od przycisku X.
    /// Grafika ekranu: Images/Ekrany624/1_parchment/postac (generator tools/ekrany624/postac.py). Zdjecia autotestu: StewardReport618.Scr624Character.cs.
    /// </summary>
    internal static partial class ScreenSkin624
    {
        // ------------------------------------------------------------ widzety ekranu (przeglad co 0,5 s; zadnych referencji poza zywym drzewem - Forget)
        private static int _chScanAt = -1;
        private static Widget _chMovie, _chPrefab, _chLeft, _chLeftHead, _chInner, _chCenter, _chRightCol, _chRole, _chTopTabbar, _chProgPanel, _chDropdown, _chDropBtn,
                              _chName, _chPrev, _chNext, _chLevelBg, _chLevelIcon, _chXpFill, _chXpGlow, _chSkillBar, _chSkillFill, _chSkillGlow, _chSkillFrame,
                              _chPerkBox, _chPerkEmpty, _chPerkClip, _chPerkGreen, _chSeps, _chXpWidget, _chFocus, _chEffects, _chBk, _chXpText,
                              _chPerkBar, _chTopList, _chModel, _chLvlNum, _chRule, _chRuleL, _chRuleR;
        private static readonly List<Widget> _chGrids = new List<Widget>(), _chAttrs = new List<Widget>(), _chDiv = new List<Widget>(), _chPopPanels = new List<Widget>(),
                                             _chPopFrames = new List<Widget>(), _chPopDiv = new List<Widget>(), _chPopBtns = new List<Widget>(), _chBigPts = new List<Widget>(),
                                             _chTexts = new List<Widget>(), _chAddIcons = new List<Widget>(), _chCloseX = new List<Widget>(), _chScan = new List<Widget>(),
                                             _chPeopleGrids = new List<Widget>(), _chShadeWalk = new List<Widget>(),
                                             _chLifeTexts = new List<Widget>();
        private static string _chLastName;
        private static int _chPopVis = -1;
        private static bool _chOverlapLogged, _chAttrLogged;

        private static readonly Action<Scr624Ctx, Widget, int> _chTileStyle = ChTile;
        private static readonly Action<Scr624Ctx, Widget, int> _chAttrStyle = ChAttr;
        private static readonly Action<Scr624Ctx, Widget, int> _chEffectStyle = ChEffect;
        private static readonly Action<Scr624Ctx, Widget, int> _chPersonStyle = ChPerson;
        private static readonly Func<Widget, bool> _chInkExcept = ChInkExcept;

        /// <summary>290: ChSheetLeft to tylko zapas (lewy brzeg arkusza = prawy brzeg tla lewej karty, ChSheetL). ChSheetTop 132: sznur arkusza (5..10 j.
        /// od brzegu obrazka "sheet") lezy w sznurze arrasu (top_arras 136,5..143 j.) - jedna linia, nie dwie przesuniete o 3 j. (wycinek jeff290-postac-ramki).
        /// ChTabH 50 i ChTopBottom 126: proporce BK tej samej wysokosci co panel paska XP u gory (tlo xp_panel 76..126 j.), nad sznurem arrasu.</summary>
        private const float ChSheetLeft = 640f, ChSheetRight = 410f, ChSheetTop = 132f, ChTabH = 50f, ChTopBottom = 126f;
        /// <summary>289/290: odstep wnetrza od brzegow arkusza - z obu stron ten sam: wezly celtyckie "sheet" siegaja 12..41 j. od rogu, wiec 52 j. = wezel
        /// + 11 j. luzu (ramka ikony umiejetnosci i koniec kreski tytulu nie wchodza na wezly); przesuniecie modelu w prawo.</summary>
        private const float ChSheetPad = 52f, ChModelShift = 15f;
        /// <summary>290: wiersz tytulu umiejetnosci ("One Handed - VIG") nizej o tyle, by litery nie lezaly na gornym sznurze arkusza (koniec sznura 142 j.,
        /// gora liter gry ok. 134 j.); odstep kreski pod liczba poziomu ("136") od liczby z kazdej strony.</summary>
        private const float ChTitleDrop = 12f, ChRuleGap = 8f;
        /// <summary>290: wewnetrzny odstep tla lewej karty (InsertBgSibling "left_sheet", pad) - prawy brzeg tla = MarginLeft + SuggestedWidth karty + to.</summary>
        private const float ChLeftPad = 6f;

        static partial void ForgetCharacter624(Scr624Ctx c)
        {
            _chScanAt = -1;
            ChBForget();          // 299: pola ukladu B (ScreenSkin624.CharacterB.cs)
            ChBForgetAssets();    // 299: grafika B zwolniona, gdy ekranu postaci juz nie ma (zamkniety, koniec gry)
            _chStyleNow = 0;
            _chMovie = _chPrefab = _chLeft = _chLeftHead = _chInner = _chCenter = _chRightCol = _chRole = _chTopTabbar = _chProgPanel = _chDropdown = _chDropBtn = null;
            _chName = _chPrev = _chNext = _chLevelBg = _chLevelIcon = _chXpFill = _chXpGlow = _chSkillBar = _chSkillFill = _chSkillGlow = _chSkillFrame = null;
            _chPerkBox = _chPerkEmpty = _chPerkClip = _chPerkGreen = _chSeps = _chXpWidget = _chFocus = _chEffects = _chBk = _chXpText = _chPerkBar = _chTopList = _chModel = null;
            _chLvlNum = _chRule = _chRuleL = _chRuleR = null;
            _chGrids.Clear(); _chAttrs.Clear(); _chDiv.Clear(); _chPopPanels.Clear(); _chPopFrames.Clear(); _chPopDiv.Clear(); _chPopBtns.Clear();
            _chBigPts.Clear(); _chTexts.Clear(); _chAddIcons.Clear(); _chCloseX.Clear(); _chScan.Clear(); _chPeopleGrids.Clear(); _chShadeWalk.Clear(); _chLifeTexts.Clear();
            _chLastName = null; _chPopVis = -1; _chOverlapLogged = false; _chAttrLogged = false;
        }

        // ------------------------------------------------------------ przeglad drzewa (raz na przeglad bazy - Room i Apply dziela wynik)

        private static readonly Dictionary<string, string> _chShort = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Nazwa sprite'a bez katalogu ("CharacterDeveloper\left_panel_stone" -&gt; "left_panel_stone"); zapamietana - bez alokacji co przeglad.</summary>
        private static string ChShort(string n)
        {
            if (n == null) return null;
            string s;
            if (_chShort.TryGetValue(n, out s)) return s;
            int i = n.LastIndexOf('\\');
            s = i >= 0 ? n.Substring(i + 1) : n;
            _chShort[n] = s;
            return s;
        }

        private static void ChScan(Scr624Ctx c)
        {
            if (_chScanAt == c.Sweeps && _chMovie != null && c.Alive(_chMovie)) return;
            _chScanAt = c.Sweeps;
            ForgetFields();
            // korzen filmu: przodek znacznika tuz pod korzeniem warstwy
            // Recenzja 624-character: dziecko UIContext.Root to wezel filmu GauntletMovie (_movieRootNode, sam bez tla); korzen PREFABU (Widget ze
            // Standard.Background, popupami i wstawka BK) to jego dziecko na drodze do znacznika - tla ekranu ida do korzenia prefabu, nie do wezla filmu
            // (tam lezalyby PO prefabie, czyli nad calym ekranem).
            Widget m = c.Mark, pre = null;
            for (int i = 0; i < 64 && m != null && m.ParentWidget != null && !ReferenceEquals(m.ParentWidget, c.Root); i++) { pre = m; m = m.ParentWidget; }
            if (m == null || m.ParentWidget == null) { c.Miss("korzen filmu CharacterDeveloper"); return; }
            _chMovie = m;
            _chPrefab = pre;
            ChWalk(_chScan, m);   // Recenzja 624z: bez wnetrza siatek postaci okna Faith (limit 6000 jak c.All - setki wierszy zjadaly reszte ekranu)
            for (int i = 0; i < _chScan.Count; i++)
            {
                var w = _chScan[i];
                string id = w.Id;
                if (id != null)
                    switch (id)
                    {
                        case "InnerPanel": if (_chInner == null && w.ParentWidget != null && IsLeftPanel(c, w.ParentWidget)) _chInner = w; break;
                        case "SkillsGrid": _chGrids.Add(w); break;
                        case "AttributesList": _chAttrs.Add(w); break;
                        case "DropdownParent": if (_chDropdown == null) _chDropdown = w; break;
                        case "DropdownButton": if (_chDropBtn == null) _chDropBtn = w; break;
                        case "SelectedTextWidget": if (_chName == null) _chName = w; break;
                        case "PreviousCharacterButton": _chPrev = w; break;
                        case "NextCharacterButton": _chNext = w; break;
                        case "LevelProgressBackground": _chLevelBg = w; break;
                        case "PerkSelectionBarContainer": _chPerkBox = w; _chCenter = w.ParentWidget; break;
                        case "ProgressClip": _chPerkClip = w; break;
                        case "FullLearningRateClipInnerContent": _chPerkGreen = w; break;
                        case "SeperatorContainer": _chSeps = w; break;
                        case "SkillProgressFillBarWidget": _chSkillBar = w; _chXpWidget = w.ParentWidget; break;
                        case "AddFocusPointContainer": _chFocus = w.ParentWidget != null ? w.ParentWidget.ParentWidget : null; break;
                        case "Traits": _chRightCol = w.ParentWidget; break;
                        case "SkillDescriptionAndEffects": _chEffects = w.ChildCount > 0 ? w.GetChild(0) : null; _chTopList = w.ParentWidget; break;
                        case "PerkSelectionBarWidget": _chPerkBar = w; break;
                        case "PercentageIndicatorTextWidget": _chLvlNum = w; break;   // 290: liczba poziomu nad wskaznikiem paska perkow ("136")
                        case "FaithfulGrid": case "ClergyGrid": _chPeopleGrids.Add(w); break;   // okno Faith BK: siatki postaci (setki wierszy)
                    }
                // 289: model postaci - tylko ten z prawej kolumny (rodzic ma dziecko "Traits"); inne tableau (okna BK) bez przesuniecia
                if (_chModel == null && w.GetType().Name == "CharacterTableauWidget" && w.ParentWidget != null && w.ParentWidget.FindChild("Traits", false) != null) _chModel = w;
                var bw = w as BrushWidget;
                if (bw != null)
                {
                    string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                    if (bn == null) continue;
                    switch (bn)
                    {
                        case "Frame1.Broken.Left": if (_chLeft == null) _chLeft = w; break;
                        case "Skill.Point.Big": _chBigPts.Add(w); break;
                        case "CharacterDeveloper.AddFocus.Icon.Brush": _chAddIcons.Add(w); break;
                        case "ButtonBrush2": _chPopBtns.Add(w); break;
                        case "Popup.CloseButton": case "Attribute.Close.Button": _chCloseX.Add(w); break;
                        case "Header.Tab.Center":
                            // 624z: lista BK lezy w korzeniu PREFABU (pre), nie w wezle filmu (m) - dawny warunek "dziadek == m" nie lapal jej nigdy
                            // (zdjecia 623z2: przyciski Decisions/Education/Faith w wygladzie gry na arrasie)
                            if (_chBk == null && w.ParentWidget is ListPanel && (ReferenceEquals(w.ParentWidget.ParentWidget, m) || ReferenceEquals(w.ParentWidget.ParentWidget, pre))
                                && CountTabs(c, w.ParentWidget) >= 2) _chBk = w.ParentWidget;
                            break;
                        case "CharacterDeveloper.MainSkill.Attributes.Text": case "CharacterDeveloper.Skill.Stats.Text": case "CharacterDeveloper.MainSkill.Description.Text":
                        case "CharacterDeveloper.MainSkill.Name.Text": case "CharacterDeveloper.CurrentSkill.Value.Text": case "CharacterDeveloper.LearningRate.Text":
                        case "CharacterDeveloper.RightPanel.Title.Text": case "CharacterDeveloper.RightPanel.FreeFocus.Text.Prox": case "CharacterDeveloper.Title.Text":
                            _chTexts.Add(w);
                            break;
                        case "Clan.Leader.Text":   // 624y: okno Education BK - nazwa i efekty stylu zycia (czcionka ROT "Game of Thrones")
                            if (w is RichTextWidget) _chLifeTexts.Add(w);
                            break;
                    }
                    continue;
                }
                var spr = c.OrigSprite(w);
                if (spr == null) continue;
                switch (ChShort(spr.Name))
                {
                    case "left_panel_stone": _chLeftHead = w; break;
                    case "character_progress_panel": _chProgPanel = w; break;
                    case "tabbar_long": if (_chTopTabbar == null) _chTopTabbar = w; break;
                    case "skill_icon_large_frame": _chSkillFrame = w; break;
                    case "list_filters_divider": case "divider_mid": _chDiv.Add(w); break;
                    case "progress_bar_empty": _chPerkEmpty = w; break;
                    case "Level@2x": _chLevelIcon = w; break;
                    case "character_progress_bar": _chXpFill = w; break;
                    case "character_progress_bar_glow": _chXpGlow = w; break;
                    case "little_progressbar_fill_9": _chSkillFill = w; break;
                    case "little_progressbar_glow": _chSkillGlow = w; break;
                    case "attribute_popup_canvas": _chPopPanels.Add(w); break;
                    case "attribute_popup_frame": case "canvas_gradient": case "frame_9":
                    case "scroll_hide":   // 624z: ciemne wygaszenie dolu listy w oknach Faith/Education BK (na pergaminie - brazowa plama na ostatnim rzedzie)
                        _chPopFrames.Add(w); break;
                    case "horizontal_divider": _chPopDiv.Add(w); break;
                }
            }
            _chScan.Clear();
            // 624y: napis "XP 4881578/5758047" (RichTextWidget LevelProgressText - rodzenstwo LevelProgressBackground, wyrownanie Center; drugi napis
            // HeroNextLevelText gry jest ukryty i wyrownany do prawej)
            var lvlParent = _chLevelBg != null ? _chLevelBg.ParentWidget : null;
            if (lvlParent != null)
                for (int i = 0; i < lvlParent.ChildCount; i++)
                {
                    var tw = lvlParent.GetChild(i) as RichTextWidget;
                    if (tw != null && tw.HorizontalAlignment == HorizontalAlignment.Center
                        && Scr624Ctx.BaseName(c.GameBrush(tw)) == "CharacterDeveloper.GridSkillName.Text") { _chXpText = tw; break; }
                }
            // Party Role: ostatni ListPanel prawej kolumny (bez Id; obok Traits i modelu)
            if (_chRightCol != null)
                for (int i = _chRightCol.ChildCount - 1; i >= 0; i--)
                {
                    var ch = _chRightCol.GetChild(i);
                    if (ch is ListPanel && ch.Id != "Traits") { _chRole = ch; break; }
                }
            if (_chLeft == null) c.Miss("lewa karta (Frame1.Broken.Left)");
            if (_chCenter == null) c.Miss("srodek ekranu (PerkSelectionBarContainer)");
        }

        private static void ForgetFields()
        {
            _chMovie = _chPrefab = _chLeft = _chLeftHead = _chInner = _chCenter = _chRightCol = _chRole = _chTopTabbar = _chProgPanel = _chDropdown = _chDropBtn = null;
            _chName = _chPrev = _chNext = _chLevelBg = _chLevelIcon = _chXpFill = _chXpGlow = _chSkillBar = _chSkillFill = _chSkillGlow = _chSkillFrame = null;
            _chPerkBox = _chPerkEmpty = _chPerkClip = _chPerkGreen = _chSeps = _chXpWidget = _chFocus = _chEffects = _chBk = _chXpText = _chPerkBar = _chTopList = _chModel = null;
            _chLvlNum = _chRule = _chRuleL = _chRuleR = null;
            _chGrids.Clear(); _chAttrs.Clear(); _chDiv.Clear(); _chPopPanels.Clear(); _chPopFrames.Clear(); _chPopDiv.Clear(); _chPopBtns.Clear();
            _chBigPts.Clear(); _chTexts.Clear(); _chAddIcons.Clear(); _chCloseX.Clear(); _chPeopleGrids.Clear(); _chLifeTexts.Clear();
        }

        private static bool IsLeftPanel(Scr624Ctx c, Widget w)
        {
            var bw = w as BrushWidget;
            return bw != null && Scr624Ctx.BaseName(c.GameBrush(bw)) == "Frame1.Broken.Left";
        }

        private static int CountTabs(Scr624Ctx c, Widget list)
        {
            int n = 0;
            for (int i = 0; i < list.ChildCount; i++)
            {
                var bw = list.GetChild(i) as BrushWidget;
                if (bw != null && Scr624Ctx.BaseName(c.GameBrush(bw)) == "Header.Tab.Center") n++;
            }
            return n;
        }

        private static bool Under(Widget w, Widget anc)
        {
            if (w == null || anc == null) return false;
            for (int i = 0; i < 40 && w != null; i++, w = w.ParentWidget) if (ReferenceEquals(w, anc)) return true;
            return false;
        }

        /// <summary>InkPass: listy rozwijane (ciemne tlo listy), licznik nieotwartych perkow na czerwonej tarczy i powiadomienia na kaflach zostaja jasne.</summary>
        private static bool ChInkExcept(Widget w)
        {
            string tn = w.GetType().Name;
            return tn.IndexOf("Dropdown", StringComparison.Ordinal) >= 0 || tn == "MapBarUnreadBrushWidget" || tn == "ValueBasedVisibilityWidget"
                   || w.Id == "DropdownClipWidget" || ChPeopleGrid(w) || ReferenceEquals(w, _chXpText);
        }

        /// <summary>624z: siatki postaci okna Faith BK (FaithfulGrid/ClergyGrid). Setki wierszy po 4 widzety zjadaly limit 6000 przejscia InkPass,
        /// zanim doszlo do podpisow (przejscie wszerz: najpierw wszystkie przyciski, potem ich dzieci) - imiona zostawaly biale na pergaminie.
        /// Podpisy robi RowWatcher (ChPerson), InkPass i ChUnshade omijaja siatke.</summary>
        private static bool ChPeopleGrid(Widget w)
        {
            string id = w.Id;
            return id != null && (id == "FaithfulGrid" || id == "ClergyGrid");
        }

        /// <summary>Recenzja 624z: drzewo od root jak c.All (bez naszych widzetow, najwyzej 6000), ale siatki postaci okna Faith bez wnetrza
        /// (sama siatka jest na liscie). Przejscie wszerz - otwarte okno Faith z setkami wierszy wyczerpywalo limit, zanim doszlo do glebszych
        /// widzetow ekranu (przeglad ChScan, przyciski X i kafle atrybutow w autotescie).</summary>
        private static void ChWalk(List<Widget> into, Widget root)
        {
            into.Clear();
            if (root == null) return;
            into.Add(root);
            for (int i = 0; i < into.Count && into.Count < 6000; i++)
            {
                var w = into[i];
                if (i > 0 && ChPeopleGrid(w)) continue;
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) into.Add(ch); }
            }
        }

        private static float ChK(Scr624Ctx c) { return c.Ctx != null && c.Ctx.CustomInverseScale > 0f ? c.Ctx.CustomInverseScale : 1f; }

        // ------------------------------------------------------------ miejsce nad paskiem (takze bez wygladu)

        static partial void RoomCharacter624(Scr624Ctx c)
        {
            ChScan(c);
            if (_chMovie == null || !Geom624.Ok) return;
            if (c.Skin && ChIsStyleB()) { RoomCharacterB(c); return; }   // 299: uklad B liczy miejsce sam (ScreenSkin624.CharacterB.cs)
            float k = ChK(c);
            float H = c.ScreenHU;   // 624z-baza: ekran w j. ze strony UI (Size korzenia * k dawal 2160 przy 1080 j.)
            if (H < 100f) return;

            // lewa karta: MB = linia; gdy karta nie miesci sie - najpierw w gore, potem nizszy InnerPanel
            if (_chLeft != null)
            {
                c.RoomAbove("lewa karta", _chLeft, 0f);
                if (_chInner != null && Geom624.SizeY(_chInner) > 1f)
                {
                    float head = (Geom624.PosY(_chInner) - Geom624.PosY(_chLeft)) * k;           // naglowek karty (MarginTop InnerPanel)
                    float mb = Math.Max(c.Orig(_chLeft, F624.MB), c.Line);
                    float origMt = c.Orig(_chLeft, F624.MT), origSh = c.Orig(_chInner, F624.SH);
                    if (head > 0f && head < 300f)
                    {
                        float mt = (float)Math.Floor(Math.Max(24f, Math.Min(origMt, H - mb - 12f - head - origSh)));
                        c.Put(_chLeft, F624.MT, mt);
                        float sh = Math.Max(200f, Math.Min(origSh, (float)Math.Floor(H - mb - mt - 12f - head)));
                        c.Put(_chInner, F624.SH, sh);
                        if (sh < origSh - 1f && !_chAttrLogged)
                        {
                            _chAttrLogged = true;
                            Log.Info(P + "postac: lewa karta nizsza o " + (origSh - sh).ToString("0") + " j. (linia " + c.Line.ToString("0") + ") - siatka umiejetnosci przewija sie; kolumna atrybutow moze wyjsc poza karte.");
                        }
                    }
                    c.WatchClear("siatka umiejetnosci", _chInner);
                }
            }

            // prawa kolumna i Party Role
            if (_chRightCol != null) c.RoomAbove("prawa kolumna", _chRightCol, 16f);
            if (_chRole != null && Geom624.SizeY(_chRole) > 1f)
            {
                float bottom = (Geom624.PosY(_chRole) + Geom624.SizeY(_chRole)) * k;
                float origMt = c.Orig(_chRole, F624.MT), cur = _chRole.MarginTop;
                float baseBottom = bottom - (cur - origMt);
                float over = baseBottom - (H - c.Line - 16f);
                float want = (float)Math.Floor(origMt - Math.Max(0f, over));
                if (Math.Abs(want - cur) > 1f) c.Put(_chRole, F624.MT, want);
                c.WatchClear("Party Role", _chRole);
            }

            // przyciski zamkniecia (MarginBottom podniosla baza) - blok Focus i paski nad nimi
            var close = FindCloseButtons(c, c.Root);
            float closeTop = 0f;
            if (close != null && close.IsVisible && Geom624.SizeY(close) > 1f) closeTop = Math.Max(close.MarginBottom, c.Line + 6f) + Geom624.SizeY(close) * k;
            if (_chFocus != null && closeTop > 0f)
            {
                float origMb = c.Orig(_chFocus, F624.MB);
                float d = Math.Max(0f, (float)Math.Ceiling(closeTop + 6f - origMb));
                c.Put(_chFocus, F624.MB, origMb + d);
                float up = Math.Max(0f, d - 16f);                                                // luz miedzy napisem XP a "Learning Rate"
                if (_chXpWidget != null) c.Put(_chXpWidget, F624.MT, c.Orig(_chXpWidget, F624.MT) - 2f * up);   // VA Center: MarginTop -2d = w gore o d
                if (_chPerkBox != null) c.Put(_chPerkBox, F624.MT, c.Orig(_chPerkBox, F624.MT) - 2f * up);
                c.WatchClear("punkty skupienia", _chFocus);
                // kontrola: blok Focus nie nachodzi na przyciski (po ukladzie - nastepny przeglad)
                float fb = (Geom624.PosY(_chFocus) + Geom624.SizeY(_chFocus)) * k;
                if (Geom624.SizeY(_chFocus) > 1f && fb > H - closeTop + 1f && !_chOverlapLogged && _chFocus.MarginBottom == origMb + d)
                {
                    _chOverlapLogged = true;
                    c.Collisions++;
                    Log.Info("KOLIZJA 624: postac/punkty skupienia dol=" + fb.ToString("0.#") + " > gora przyciskow zamkniecia=" + (H - closeTop).ToString("0.#") + ".");
                }
            }

            // wyglad: przyciski nad srodkiem arkusza (srodek arkusza przesuniety o (lewy brzeg - ChSheetRight) / 2 od srodka ekranu)
            if (c.Skin && close != null && close.HorizontalAlignment == HorizontalAlignment.Center)
                c.Put(close, F624.ML, c.Orig(close, F624.ML) + (ChSheetL() - ChSheetRight));
        }

        // ------------------------------------------------------------ wyglad

        /// <summary>299: styl, w ktorym ekran jest narysowany (1 - 290, 6 - uklad B, 0 - nic). Zmiana stylu paska przy otwartym ekranie - najpierw
        /// wszystko z zapisu (dwa uklady nie nakladaja sie), grafika B zwolniona, gdy styl nie jest B.</summary>
        private static int _chStyleNow;

        static partial void ApplyCharacter624(Scr624Ctx c)
        {
            int want = ChIsStyleB() ? 6 : 1;
            if (_chStyleNow != 0 && _chStyleNow != want && c.HasRecords)
            {
                // recenzja 299: RestoreAll w srodku przegladu zdejmuje tez miejsce nad paskiem (ApplyRoomBase/CallRoom juz byly) - nastepny przeglad od razu
                c.RestoreAll("zmiana stylu ekranu postaci " + _chStyleNow + " -> " + want);
                c.Resweep = true;
            }
            _chStyleNow = want;
            if (want != 6 && _chBA != null) ChBRelease("ekran postaci w stylu " + want);
            if (want == 6) { ApplyCharacterB(c); return; }
            ChScan(c);
            if (_chMovie == null || c.A == null) return;
            var a = c.A;

            // tlo ekranu i srodkowy arkusz (dzieci korzenia PREFABU zaraz po Standard.Background - pod panelami gry)
            if (_chPrefab != null)
            {
                c.Backdrop(_chPrefab, 1);
                if (_chCenter != null) c.InsertBg(_chPrefab, "center_sheet", "sheet", ChSheetL(), ChSheetTop, ChSheetRight, ChSheetBottom(c), 1f, 3);
            }
            else c.Miss("korzen prefabu CharacterDeveloper (tlo ekranu)");

            ChTop(c, a);
            ChLeftCard(c, a);
            ChCenter(c, a);
            ChBk(c, a);
            ChPopups(c, a);
        }

        /// <summary>290: lewy brzeg srodkowego arkusza = prawy brzeg tla lewej karty (wycinek jeff290-postac-ramki: arkusz od 640 j., tlo karty do ok. 618 -
        /// pionowy pas ciemnego lnu miedzy kartami i jasny "zabek" arrasu nad nim, sznur arrasu wchodzil miedzy ramki). Karte gry uklada prefab
        /// (Frame1.Broken.Left: HorizontalAlignment Left, Fixed SuggestedWidth, animacja tylko PositionXOffset) - brzeg z ukladu, nie z pozycji w animacji.
        /// Karta nieznana albo nietypowa szerokosc - dawne 640.</summary>
        private static float ChSheetL()
        {
            var lp = _chLeft;
            if (lp == null || lp.HorizontalAlignment != HorizontalAlignment.Left || lp.WidthSizePolicy != SizePolicy.Fixed) return ChSheetLeft;
            float r = (float)Math.Round(lp.MarginLeft + lp.SuggestedWidth + ChLeftPad);
            return r >= 400f && r <= 900f ? r : ChSheetLeft;
        }

        /// <summary>624z: dolny margines srodkowego arkusza. Opisy umiejetnosci sa atramentem, wiec arkusz MUSI byc pod nimi: linia spoza ekranu
        /// (zdjecia 623z2: linia 1186 j. przy ekranie 1080 j. - arkusz o ujemnej wysokosci znikal, atrament lezal na ciemnym lnie) nie moze go zabrac.
        /// Arkusz zawsze ma co najmniej 420 j. (opis + efekty + pasek perkow); sama linia to sprawa ukladu (baza).</summary>
        private static float ChSheetBottom(Scr624Ctx c)
        {
            float mb = Math.Max(c.Line, GameLine);
            if (!Geom624.Ok) return mb;
            float H = Geom624.SizeY(c.Root) * ChK(c);
            if (H < 100f) return mb;
            return Math.Max(0f, Math.Min(mb, H - ChSheetTop - 420f));
        }

        // ------------------------------------------------------------ cien pisma (624z)

        /// <summary>Cien, poswiata, obrys i rozmycie pisma wylaczone w stylach z ciemnym pismem (atrament) - pedzle gry maja czarna poswiate
        /// (TextGlowColor #000000, TextBlur 0,7, TextShadowOffset 1) pod jasne pismo na ciemnym; atrament z czarnym cieniem na pergaminie wyglada
        /// na zamazany (zdjecia 623z2: imie postaci, "One Handed", naglowki ekwipunku). Tylko WLASNY klon; style z jasnym pismem bez zmian.</summary>
        internal static void Unshade624(Brush b)
        {
            if (b == null) return;
            foreach (var st in b.Styles)
            {
                if (st == null || Ink624.Lum(st.FontColor) > 0.5f) continue;
                if (st.TextGlowRadius != 0f) st.TextGlowRadius = 0f;
                if (st.TextOutlineAmount != 0f) st.TextOutlineAmount = 0f;
                if (st.TextBlur != 0f) st.TextBlur = 0f;
                if (st.TextShadowOffset != 0f) st.TextShadowOffset = 0f;
            }
        }

        /// <summary>Unshade624 dla kazdego napisu pod root, ktory ma juz NASZ klon pedzla (po Ink/InkPass) - cudzych pedzli nie klonuje.
        /// Siatki postaci okna Faith pominiete (ChPerson). Limit 6000 jak InkPass.</summary>
        private static void ChUnshade(Scr624Ctx c, Widget root)
        {
            if (root == null) return;
            _chShadeWalk.Clear();
            _chShadeWalk.Add(root);
            for (int i = 0; i < _chShadeWalk.Count && _chShadeWalk.Count < 6000; i++)
            {
                var w = _chShadeWalk[i];
                if (ChPeopleGrid(w)) continue;
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _chShadeWalk.Add(ch); }
                if (!(w is TextWidget) && !(w is RichTextWidget)) continue;
                var b = ((BrushWidget)w).ReadOnlyBrush;
                if (b != null && c.Ours(b)) Unshade624(b);
            }
            _chShadeWalk.Clear();
        }

        private static void ChTop(Scr624Ctx c, ScreenSkinAssets624 a)
        {
            if (_chTopTabbar != null)
            {
                c.PutSpr(_chTopTabbar, null);
                float bw = 600f, sw = _chTopTabbar.SuggestedWidth > 0f ? _chTopTabbar.SuggestedWidth : 887f, sh = _chTopTabbar.SuggestedHeight > 0f ? _chTopTabbar.SuggestedHeight : 156f;
                float side = Math.Max(0f, (sw - bw) / 2f);
                c.InsertBg(_chTopTabbar, "name_band", "band_title", side, 2f, side, Math.Max(0f, sh - 2f - 58f), 1f, 0);
            }
            else c.Miss("tabliczka imienia (tabbar_long)");
            var btn = _chDropBtn as BrushWidget;
            if (btn != null)
            {
                var b = c.Own(btn);
                Sprite n = a.Get("postac/name_btn"), h = a.Get("postac/name_btn_hover"), p = a.Get("postac/name_btn_pressed");
                if (b != null && n != null)
                {
                    Flat(b);
                    Scr624Ctx.StyleStates(b, "Default", n, h ?? n, p ?? n, n, n);
                }
            }
            if (_chLevelIcon != null) { c.PutSpr(_chLevelIcon, a.Get("seal_wax_number")); c.Put(_chLevelIcon, F624.Alpha, 1f); }
            ChArrow(c, a, _chPrev);
            ChArrow(c, a, _chNext);
            if (_chDropdown != null) { c.InkPass(_chDropdown, _chInkExcept); ChUnshade(c, _chDropdown); }
            if (_chProgPanel != null)
            {
                c.PutSpr(_chProgPanel, null);
                // 624z: panel postepu gry ma 76 j. (MarginTop 74 - do 150), ale obrazek gry konczy sie ok. 125 (dol przezroczysty); tytul umiejetnosci
                // zaczyna sie na 138 (MarginTop 140 - 10) i jest rysowany POD panelem (TopPanelParent pozniej w XML). Kartka do 150 zaslaniala
                // gorna polowe "One Handed" (zdjecia 623z2) - kartka konczy sie 24 j. wyzej (126), pasek XP (srodek ok. 97) dalej na niej.
                c.InsertBg(_chProgPanel, "xp_panel", "sheet_plain", 40f, 2f, 40f, 24f, 1f, 0);
                c.InkPass(_chProgPanel, _chInkExcept);
                ChUnshade(c, _chProgPanel);
            }
            if (_chLevelBg != null)
            {
                c.PutSpr(_chLevelBg, a.Get("bar_empty"));
                c.PutCol(_chLevelBg, Color.White);
                c.Put(_chLevelBg, F624.Alpha, 1f);
            }
            if (_chXpFill != null) c.PutSpr(_chXpFill, a.Get("fill_ochre"));
            // 624y: napis XP na pasku - jasny z poswiata gry (InkPass go pomija), 16 zamiast 14: ciemny atrament 14 na ochrze byl nieczytelny (623z4)
            var xpT = _chXpText as BrushWidget;
            if (xpT != null)
            {
                var xb = c.Own(xpT);
                Scr624Ctx.Ink(xb, Ink624.Light, 16);
                // Recenzja 624y: pedzel gry nie ma poswiaty (TextGlowRadius 0, obrys 0.01, cien 1, alfa 0.8) - jasne 16 na ochrze (#A8742A) mialo
                // kontrast ok. 3:1; ciemny obrys atramentu i pelna alfa, zeby napis byl czytelny i na ochrze, i na ciemnym lozysku bar_empty
                if (xb != null)
                    foreach (var st in xb.Styles)
                    {
                        if (st == null) continue;
                        if (st.TextAlphaFactor != 1f) st.TextAlphaFactor = 1f;
                        if (st.TextOutlineAmount < 0.1f) st.TextOutlineAmount = 0.1f;
                        if (st.TextOutlineColor != Ink624.Text) st.TextOutlineColor = Ink624.Text;
                    }
            }
            if (_chXpGlow != null) c.PutSpr(_chXpGlow, null);
        }

        private static void ChArrow(Scr624Ctx c, ScreenSkinAssets624 a, Widget w)
        {
            var bw = w as BrushWidget;
            if (bw == null) return;
            var b = c.Own(bw);
            var s = a.Get("page_arrow");
            if (b == null || s == null) return;
            Flat(b);
            Scr624Ctx.LayerSprite(b, "Default", s, true);
            Scr624Ctx.LayerSprite(b, "Disabled", s, true);
            LayerAlpha(b, "Disabled", "Disabled", 0.35f);
        }

        private static void ChLeftCard(Scr624Ctx c, ScreenSkinAssets624 a)
        {
            var lp = _chLeft as BrushWidget;
            if (lp != null)
            {
                var b = c.Own(lp);
                if (b != null) Scr624Ctx.HideLayers(b);
                // 624y: tlo jako RODZENSTWO karty (kopiuje uklad, PositionXOffset animacji i rozmiar co klatke), nie dziecko: karta gry ma
                // HeightSizePolicy CoverChildren, a dziecko StretchToParent z marginesami -6 rozpychalo ja do 1080 j. (log at-623z4: "lewa karta
                // gora=-30.5 dol=1049.5" przy siatce 58.5-886.5) - przy VerticalAlignment Center karta wyjezdzala nad gore ekranu (naglowek "Skills"
                // ucinany), a pod rzedem WIS zostawalo ok. 160 j. pustego pergaminu. Ten sam klucz - stare tlo-dziecko odpinane przy pierwszym przegladzie.
                c.InsertBgSibling(lp, "left_sheet", "sheet", 6f, 1f);
            }
            if (_chLeftHead != null) c.PutSpr(_chLeftHead, null);
            for (int i = 0; i < _chGrids.Count; i++) c.Rows("grid" + i, _chGrids[i], _chTileStyle);
            for (int i = 0; i < _chAttrs.Count; i++) c.Rows("attr" + i, _chAttrs[i], _chAttrStyle);
            if (_chLeft != null) { c.InkPass(_chLeft, _chInkExcept); ChUnshade(c, _chLeft); }
        }

        private static void ChCenter(Scr624Ctx c, ScreenSkinAssets624 a)
        {
            // napisy wedlug pedzla gry (srodek, naglowek lewej karty, imie)
            for (int i = 0; i < _chTexts.Count; i++)
            {
                var bw = _chTexts[i] as BrushWidget;
                if (bw == null) continue;
                var game = c.GameBrush(bw);
                string bn = Scr624Ctx.BaseName(game);
                bool center = Under(bw, _chCenter);
                switch (bn)
                {
                    case "CharacterDeveloper.MainSkill.Name.Text":
                        if (!center) break;   // Traits/Party Role na lnie - jasne
                        Scr624Ctx.Ink(c.Own(bw), Ink624.Text);
                        // 290: wiersz tytulu (ListPanel: nazwa, kropka, atrybut, kreska) nizej - litery pod gornym sznurem arkusza, nie na nim
                        if (bw.ParentWidget is ListPanel && Under(bw, _chTopList)) c.Put(bw.ParentWidget, F624.MT, c.Orig(bw.ParentWidget, F624.MT) + ChTitleDrop);
                        break;
                    case "CharacterDeveloper.MainSkill.Attributes.Text": Scr624Ctx.Ink(c.Own(bw), Ink624.Rubric); break;
                    case "CharacterDeveloper.Skill.Stats.Text": Scr624Ctx.Ink(c.Own(bw), Ink624.Desc, GameSize(game) + 2); break;
                    case "CharacterDeveloper.MainSkill.Description.Text": Scr624Ctx.Ink(c.Own(bw), Ink624.Text, GameSize(game) + 2); break;
                    case "CharacterDeveloper.CurrentSkill.Value.Text": Scr624Ctx.InkLight(c.Own(bw), Ink624.Text); break;          // "nie do nauki" (czerwien gry) zostaje
                    case "CharacterDeveloper.LearningRate.Text": Scr624Ctx.Ink(c.Own(bw), Ink624.Text); break;
                    case "CharacterDeveloper.RightPanel.Title.Text": Scr624Ctx.Ink(c.Own(bw), Ink624.Text, 40); break;
                    case "CharacterDeveloper.RightPanel.FreeFocus.Text.Prox": if (Under(bw, _chLeft)) Scr624Ctx.Ink(c.Own(bw), Ink624.Rubric); break;
                    case "CharacterDeveloper.Title.Text": if (Under(bw, _chDropdown)) Scr624Ctx.Ink(c.Own(bw), Ink624.Text); break;
                }
                var ob = bw.ReadOnlyBrush;   // 624z: atrament bez czarnej poswiaty/cienia gry (imie postaci, tytul umiejetnosci)
                if (ob != null && c.Ours(ob)) Unshade624(ob);
            }
            if (_chCenter == null) return;
            if (_chSkillFrame != null)
            {
                c.PutSpr(_chSkillFrame, null);
                c.InsertBg(_chSkillFrame, "skill_frame", "frame_cord", 0f, 0f, 0f, 0f, 1f, 99);   // nad ikona (srodek ramki przezroczysty)
            }
            // 289: kreski (list_filters_divider / divider_mid gry, 4 j. wysokosci) - obrazek gry zabarwiony atramentem jak w Kingdom 624y; divider_ink
            // (9-slice z brzegami wyzszymi niz widzet) rysowal tylko kreseczke na srodku (zdjecie 623z6: "---" nad paskiem perkow i pod "Learning Rate")
            for (int i = 0; i < _chDiv.Count; i++) { c.PutCol(_chDiv[i], Ink624.Desc); c.Put(_chDiv[i], F624.Alpha, 0.8f); }
            ChSheetFit(c);
            ChRule(c);
            // pasek perkow
            if (_chPerkEmpty != null) c.PutSpr(_chPerkEmpty, a.Get("postac/perk_empty"));
            var fill = _chPerkClip != null && _chPerkClip.ChildCount > 0 ? _chPerkClip.GetChild(0) : null;
            if (fill != null) { c.PutSpr(fill, a.Get("fill_red")); c.Put(fill, F624.Alpha, 0.75f); }
            if (_chPerkGreen != null) { c.PutSpr(_chPerkGreen, a.Get("fill_green")); c.PutCol(_chPerkGreen, Color.White); c.Put(_chPerkGreen, F624.Alpha, 0.75f); }
            if (_chSeps != null)
                for (int i = 0; i < _chSeps.ChildCount; i++) { var s = _chSeps.GetChild(i); c.PutCol(s, Ink624.Text); c.Put(s, F624.Alpha, 0.35f); }
            // pasek XP umiejetnosci
            if (_chSkillBar != null) { c.PutSpr(_chSkillBar, a.Get("bar_empty")); c.Put(_chSkillBar, F624.Alpha, 1f); }
            if (_chSkillFill != null) { c.PutSpr(_chSkillFill, a.Get("fill_ochre")); c.Put(_chSkillFill, F624.Alpha, 1f); }
            if (_chSkillGlow != null) c.PutSpr(_chSkillGlow, null);
            // kreski focus i "+"
            for (int i = 0; i < _chBigPts.Count; i++) Points(c.Own(_chBigPts[i] as BrushWidget));
            for (int i = 0; i < _chAddIcons.Count; i++) { var b = c.Own(_chAddIcons[i] as BrushWidget); if (b != null) Scr624Ctx.LayerColor(b, "Default", Ink624.Text); }
            if (_chEffects != null) c.Rows("effects", _chEffects, _chEffectStyle);
            c.InkPass(_chCenter, _chInkExcept);
            ChUnshade(c, _chCenter);
        }

        /// <summary>289: wnetrze srodka gry wedlug krawedzi arkusza (ChSheetLeft .. W - ChSheetRight), nic nie wystaje poza arkusz ani nie wchodzi na model:
        ///  - pasek perkow (kontener 1000 j. HA Center MR 50, pasek 1000 j. z ML 10 - w grze od ok. 642 do W - 278, pod reka modelu i na ramkach
        ///    arkusza) - od lewego brzegu + 30 do prawego - 30; pozycje perkow, separatorow i wskaznikow gra liczy z Size paska co klatke;
        ///  - lista opisu umiejetnosci (ML 20 gry - ramka ikony 30 j. od lewego brzegu arkusza) - MR tak, by tekst i kreska konczyly sie 30 j. przed prawym;
        ///  - pasek XP umiejetnosci i blok Learning Rate / Focus (HA Center, MR 400 gry - srodek ok. 958 j.) - na srodku arkusza, w jednej osi
        ///    z przyciskami Cancel/Done (RoomCharacter624);
        ///  - model o ChModelShift w prawo (cien modelu na ziemi siega w lewo).
        /// Srodek gry (Center Panel) ma animacje wysuwania PositionXOffset - geometria z Size (bez pozycji): lewy brzeg = W - prawa kolumna - szerokosc.</summary>
        private static void ChSheetFit(Scr624Ctx c)
        {
            if (_chModel != null) c.Put(_chModel, F624.PX, c.Orig(_chModel, F624.PX) + ChModelShift);
            if (!Geom624.Ok || _chCenter == null) return;
            float k = ChK(c), W = c.ScreenWU;
            float wc = Geom624.SizeX(_chCenter) * k;
            float wr = _chRightCol != null && Geom624.SizeX(_chRightCol) > 1f ? Geom624.SizeX(_chRightCol) * k : 255f;
            if (W < 800f || wc < 400f) return;
            float lc = W - wr - wc;                                        // lewy brzeg srodka gry (650 w prefabie)
            float sl = ChSheetL();
            float xl = sl + ChSheetPad, xr = W - ChSheetRight - ChSheetPad;
            if (xr - xl < 400f) return;
            float sc = (sl + W - ChSheetRight) * 0.5f;                     // srodek arkusza
            // 290: ramka ikony umiejetnosci (lewy brzeg listy opisu) w tej samej linii co pasek perkow - xl (przy karcie 612 j.: 618 + 52 = 670 = ML 20 gry)
            if (_chTopList != null) c.Put(_chTopList, F624.ML, (float)Math.Round(xl - lc));
            if (_chPerkBox != null && _chPerkBar != null)
            {
                float barMl = c.Orig(_chPerkBar, F624.ML);                // 10 w prefabie
                c.Put(_chPerkBox, F624.ML, (float)Math.Round(xl - barMl - lc));
                c.Put(_chPerkBox, F624.MR, (float)Math.Round(lc + wc - xr));
                c.Put(_chPerkBox, F624.SW, (float)Math.Round(xr - xl + barMl));
                c.Put(_chPerkBar, F624.SW, (float)Math.Round(xr - xl));
            }
            if (_chTopList != null) c.Put(_chTopList, F624.MR, (float)Math.Max(0.0, Math.Round(lc + wc - xr)));
            // HA Center z marginesami: srodek = lc + (wc + ML - MR) / 2
            if (_chXpWidget != null) c.Put(_chXpWidget, F624.MR, (float)Math.Round(wc + c.Orig(_chXpWidget, F624.ML) - 2f * (sc - lc)));
            if (_chFocus != null) c.Put(_chFocus, F624.MR, (float)Math.Round(wc + c.Orig(_chFocus, F624.ML) - 2f * (sc - lc)));
        }

        /// <summary>290 (wycinek jeff290-postac-ramki): liczba poziomu umiejetnosci ("136", PercentageIndicatorTextWidget - jedzie po pasku perkow
        /// z poziomem, 87 j. nad paskiem) lezala na kresce pod opisem (list_filters_divider gry, dziecko listy opisu). Liczby nie da sie przesunac
        /// w pionie (nad kreska - ramka ikony i opis, pod nia - efekty umiejetnosci), wiec kreska ma przerwe: obrazek gry zdjety z kreski, a w niej dwa
        /// nasze odcinki z tym samym obrazkiem gry, kolorem i alfa (lewy do liczby - ChRuleGap, prawy od liczby + ChRuleGap do konca). Przerwa liczona
        /// co klatke (TickCharacter624) - liczba zmienia miejsce przy wyborze innej umiejetnosci. Liczba ukryta albo nie na wysokosci kreski - kreska cala.</summary>
        private static void ChRule(Scr624Ctx c)
        {
            _chRule = _chRuleL = _chRuleR = null;
            if (_chTopList == null || _chLvlNum == null) return;
            for (int i = 0; i < _chDiv.Count; i++)
                if (ReferenceEquals(_chDiv[i].ParentWidget, _chTopList)) { _chRule = _chDiv[i]; break; }
            if (_chRule == null) return;
            var spr = c.OrigSprite(_chRule);
            if (spr == null) return;
            float mr, ml;
            ChRuleCut(c, out mr, out ml);
            // "bar_empty" tylko jako nosnik (pojedynczy obrazek = zwykly Widget); obrazek ustawiony na obrazek kreski gry
            var l = c.InsertBg(_chRule, "rule_l", "bar_empty", 0f, 0f, mr, 0f, 0.8f, 0);
            var r = c.InsertBg(_chRule, "rule_r", "bar_empty", ml, 0f, 0f, 0f, 0.8f, 1);
            if (l == null || r == null) { c.RemoveBg("rule_l"); c.RemoveBg("rule_r"); return; }   // bez odcinkow kreska gry zostaje cala
            ChRuleSeg(l, spr);
            ChRuleSeg(r, spr);
            c.PutSpr(_chRule, null);
            _chRuleL = l; _chRuleR = r;
        }

        private static void ChRuleSeg(Widget w, Sprite s)
        {
            if (!ReferenceEquals(w.Sprite, s)) w.Sprite = s;
            if (w.Color != Ink624.Desc) w.Color = Ink624.Desc;
        }

        /// <summary>290: przerwa w kresce pod liczba poziomu - leftMr: MarginRight lewego odcinka, rightMl: MarginLeft prawego (j. ukladu kreski).
        /// Bez nakladania: lewy cala kreska, prawy pusty.</summary>
        private static void ChRuleCut(Scr624Ctx c, out float leftMr, out float rightMl)
        {
            leftMr = 0f; rightMl = 0f;
            var d = _chRule; var n = _chLvlNum;
            if (d == null || !Geom624.Ok) return;
            float k = ChK(c);
            float dw = Geom624.SizeX(d) * k;
            if (dw < 1f) return;
            rightMl = (float)Math.Round(dw);
            if (n == null || !VisibleChain(n)) return;
            float nw = Geom624.SizeX(n) * k, nh = Geom624.SizeY(n) * k;
            if (nw < 1f || nh < 1f) return;
            float dx = Geom624.PosX(d) * k, dy = Geom624.PosY(d) * k, dh = Geom624.SizeY(d) * k;
            float nx = Geom624.PosX(n) * k, ny = Geom624.PosY(n) * k;
            if (ny > dy + dh || ny + nh < dy) return;                     // liczba nad albo pod kreska
            float a = nx - ChRuleGap - dx, b = nx + nw + ChRuleGap - dx;
            if (b <= 0f || a >= dw) return;                                // liczba obok kreski
            a = Math.Max(0f, Math.Min(dw, a));
            b = Math.Max(0f, Math.Min(dw, b));
            leftMr = (float)Math.Round(dw - a);
            rightMl = (float)Math.Round(b);
        }

        private static void ChBk(Scr624Ctx c, ScreenSkinAssets624 a)
        {
            if (_chBk == null) return;   // BK nie wczytany albo inny uklad wstawki - przyciski jak w grze (Miss tylko, gdy sa przyciski Header.Tab.Center bez listy)
            float W = Geom624.Ok ? c.ScreenWU : 1920f;
            if (W < 100f) W = 1920f;
            float plateRight = W / 2f + 443.5f + 12f;                     // prawa krawedz tabliczki imienia (tabbar_long 887 j.) + odstep
            float tabW = Math.Min(150f, (W - 24f - plateRight) / 3f);
            // 290: dol proporcow = dol panelu paska XP (126 j.), nad sznurem arrasu - dawniej do 144 j. (6 j. nad koncem pasa), czyli na sznurze arrasu
            // i na gornym sznurze i wezle srodkowego arkusza (wycinek jeff290-postac-ramki: "Decisions" na rogu arkusza)
            float listMt = ChTopBottom - ChTabH;
            if (tabW < 110f) { tabW = 150f; listMt = Scr624Ctx.TopBand + 6f; }   // waski ekran (4:3) - pod pasem arrasu
            c.Put(_chBk, F624.MT, listMt);
            c.Put(_chBk, F624.MR, 24f);
            Sprite n = a.Get("tab_normal"), h = a.Get("tab_hover"), s = a.Get("tab_selected");
            int idx = 0;
            for (int i = 0; i < _chBk.ChildCount; i++)
            {
                var btn = _chBk.GetChild(i) as BrushWidget;
                if (btn == null || Scr624Ctx.BaseName(c.GameBrush(btn)) != "Header.Tab.Center") continue;
                c.Put(btn, F624.SW, tabW);
                c.Put(btn, F624.SH, ChTabH);
                c.Put(btn, F624.MT, 0f);
                var b = c.Own(btn);
                if (b != null && n != null)
                {
                    Flat(b);
                    Scr624Ctx.StyleStates(b, "Default", n, h ?? n, s ?? n, null, n);
                    Scr624Ctx.LayerSprite(b, "Selected", s ?? n, true);
                }
                // kolejnosc dzieci jak w XML BK (Faith, Education, Decisions; lista od prawej do lewej)
                string icon = idx == 0 ? "icon_star7" : idx == 1 ? "icon_book" : "icon_scroll";
                c.InsertBg(btn, "bk_icon" + idx, icon, 8f, 8f, Math.Max(0f, tabW - 8f - 36f), 8f, 1f, 0);
                for (int t = 0; t < btn.ChildCount; t++)
                {
                    var tw = btn.GetChild(t) as TextWidget;
                    if (tw == null) continue;
                    var tb = c.Own(tw);
                    Scr624Ctx.Ink(tb, Ink624.Text, 22);
                    Unshade624(tb);   // Clan.TabControl.Text: obrys 0,1 i cien 1 - na proporcu zamazany
                    c.Put(tw, F624.ML, 34f);
                }
                idx++;
            }
        }

        private static void ChPopups(Scr624Ctx c, ScreenSkinAssets624 a)
        {
            for (int i = 0; i < _chPopFrames.Count; i++) c.PutSpr(_chPopFrames[i], null);
            var div = a.Get("divider_ink");
            for (int i = 0; i < _chPopDiv.Count; i++) c.PutSpr(_chPopDiv[i], div);
            for (int i = 0; i < _chPopBtns.Count; i++)
            {
                var bw = _chPopBtns[i] as BrushWidget;
                if (bw == null) continue;
                var b = c.Own(bw);
                if (b == null) continue;
                Scr624Ctx.HideLayers(b);
                c.InsertBg(bw, "pop_btn" + i, "btn_parch_normal", 0f, 0f, 0f, 0f, 1f, 0);
            }
            for (int i = 0; i < _chPopPanels.Count; i++)
            {
                var p = _chPopPanels[i];
                c.PutSpr(p, null);
                c.InsertBg(p, "pop_sheet" + i, "sheet", -8f, -8f, -8f, -8f, 1f, 0);
                var overlay = p.ParentWidget ?? p;
                c.InkPass(overlay, _chInkExcept);
                ChUnshade(c, overlay);
                if (overlay.IsVisible && p.IsVisible) c.WatchClear("okno " + i, p);
            }
            // 624z: podpisy pod portretami okna Faith (TownManagement.GovernorPopup.Name.Text, biale) - RowWatcher: nowe wiersze od razu, tylko przy
            // widocznym oknie (setki wierszy co przeglad tylko wtedy, gdy ktos na nie patrzy)
            for (int i = 0; i < _chPeopleGrids.Count && i < 4; i++)
                if (VisibleChain(_chPeopleGrids[i])) c.Rows("people" + i, _chPeopleGrids[i], _chPersonStyle);
            ChLifeFont(c);
        }

        private static TaleWorlds.TwoDimension.Font _chBodyFont;
        private static bool _chBodyFontTried;

        /// <summary>624y: okno Education BK - efekty stylu zycia ("Combat experience in tournaments increased by 200%") maja pedzel Clan.Leader.Text,
        /// ktory ROT przestawia na czcionke "Game of Thrones" (same wersaliki, glify wyzsze niz wiersz). RichTextWidget CoverChildren mierzy wiersz
        /// mniejszy niz rysowane litery, wiec w liscie VerticalBottomToTop efekty nachodza na "Second skill" i na nazwe stylu (zdjecie at-623z4).
        /// To uklad BK + czcionka ROT, nie nasz pedzel (rozmiar 20 i czcionka jak w grze; styl zmienial tylko kolor i cien) - na pergaminie efekty
        /// dostaja czcionke opisow (FiraSansExtraCondensed-Regular, rozmiar gry). Nazwa stylu (Brush.FontSize 30, np. "GLADIATOR") zostaje w czcionce ROT.</summary>
        private static void ChLifeFont(Scr624Ctx c)
        {
            if (_chLifeTexts.Count == 0) return;
            if (!_chBodyFontTried)
            {
                _chBodyFontTried = true;
                try { _chBodyFont = TaleWorlds.Engine.GauntletUI.UIResourceManager.FontFactory != null ? TaleWorlds.Engine.GauntletUI.UIResourceManager.FontFactory.GetFont("FiraSansExtraCondensed-Regular") : null; }
                catch { _chBodyFont = null; }
                if (_chBodyFont == null) Log.Info(P + "postac: czcionki FiraSansExtraCondensed-Regular brak - efekty stylu zycia (Education BK) w czcionce ROT.");
            }
            var f = _chBodyFont;
            if (f == null) return;
            for (int i = 0; i < _chLifeTexts.Count; i++)
            {
                var bw = _chLifeTexts[i] as BrushWidget;
                if (bw == null) continue;
                var game = c.GameBrush(bw);
                if (game == null || GameSize(game) > 24) continue;   // nazwa stylu (30) - tytul w czcionce ROT
                var b = c.Own(bw);
                if (b == null) continue;
                bool changed = false;
                foreach (var st in b.Styles) if (st != null && !ReferenceEquals(st.Font, f)) { st.Font = f; changed = true; }
                if (changed) ChRichFontRefresh(bw);
            }
        }

        private static FieldInfo _fRtLastFontBrush;
        private static bool _fRtLastFontBrushTried;

        /// <summary>624x: RichTextWidget.UpdateFontData (gra) buduje czcionki stylow TYLKO gdy zmienil sie OBIEKT pedzla (_lastFontBrush == ReadOnlyBrush
        /// -> return). c.Own podmienia pedzel i wola OnBrushChanged jeszcze ze stara czcionka, a podmiana Style.Font w miejscu juz nie zmienia obiektu -
        /// dlatego 624y nie dzialalo (at-623z5: efekty dalej w czcionce ROT). Kasujemy _lastFontBrush i wolamy OnBrushChanged - czcionki od nowa.
        /// Brak pola - czcionka zostaje jak w grze (zmienia sie tylko kolor).</summary>
        private static void ChRichFontRefresh(BrushWidget bw)
        {
            if (!(bw is RichTextWidget)) return;
            if (!_fRtLastFontBrushTried)
            {
                _fRtLastFontBrushTried = true;
                _fRtLastFontBrush = typeof(RichTextWidget).GetField("_lastFontBrush", BindingFlags.Instance | BindingFlags.NonPublic);
                if (_fRtLastFontBrush == null || _fRtLastFontBrush.FieldType != typeof(Brush))
                {
                    _fRtLastFontBrush = null;
                    Log.Info(P + "postac: pole RichTextWidget._lastFontBrush nie istnieje - efekty stylu zycia (Education BK) w czcionce gry.");
                }
            }
            if (_fRtLastFontBrush == null) return;
            try { _fRtLastFontBrush.SetValue(bw, null); bw.OnBrushChanged(); } catch { return; }
            // Recenzja 624x: UpdateFontData podmienia tylko StyleFontContainer - RichText nie przelicza wtedy ukladu (SetAllDirty wola tylko zmiana
            // Value/rozmiaru), a tekst efektow jest juz ulozony starymi glifami. Bez tego wiersz zostawal w czcionce ROT do zmiany tekstu.
            try
            {
                if (!_fRtRichTextTried)
                {
                    _fRtRichTextTried = true;
                    _fRtRichText = typeof(RichTextWidget).GetField("_richText", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (_fRtRichText != null && _fRtRichText.FieldType != typeof(RichText)) _fRtRichText = null;
                    _mWSetDirty = typeof(Widget).GetMethod("SetMeasureAndLayoutDirty", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                    if (_fRtRichText == null || _mWSetDirty == null)
                        Log.Info(P + "postac: RichTextWidget._richText / Widget.SetMeasureAndLayoutDirty niedostepne - efekty Education BK przeliczone dopiero przy zmianie tekstu.");
                }
                var rt = _fRtRichText != null ? _fRtRichText.GetValue(bw) as RichText : null;
                if (rt != null) rt.SetAllDirty();
                if (_mWSetDirty != null) _mWSetDirty.Invoke(bw, null);
            }
            catch { }
        }

        private static FieldInfo _fRtRichText;
        private static MethodInfo _mWSetDirty;
        private static bool _fRtRichTextTried;

        /// <summary>624z: wiersz siatki postaci okna Faith BK (ButtonWidget Encyclopedia.SubPage.Element): podpis atramentem bez cienia. Portret
        /// (ImageIdentifierWidget) i ramka pedzla gry bez zmian - puste szare kwadraty to portrety, ktorych gra jeszcze nie wyrenderowala.</summary>
        private static void ChPerson(Scr624Ctx c, Widget row, int index)
        {
            for (int i = 0; i < row.ChildCount; i++)
            {
                var tw = row.GetChild(i) as TextWidget;
                if (tw == null) continue;
                var game = c.GameBrush(tw);
                if (game == null || Scr624Ctx.BaseName(game) != "TownManagement.GovernorPopup.Name.Text") continue;
                var b = c.Own(tw);
                if (b == null) continue;
                Scr624Ctx.InkLight(b, Ink624.Text);
                Unshade624(b);
            }
        }

        // ------------------------------------------------------------ wiersze (RowWatcher - bez alokacji co klatke)

        /// <summary>Kafel umiejetnosci (SkillGridItemButtonWidget): klon pedzla z warstwami postac/tile*, napisy, kreski focus.</summary>
        private static void ChTile(Scr624Ctx c, Widget row, int index)
        {
            var bw = row as BrushWidget;
            if (bw == null || c.A == null) return;
            bool small = row.SuggestedHeight > 0f && row.SuggestedHeight < 125f;
            string art = small ? "postac/tile_s" : "postac/tile";
            Sprite n = c.A.Get(art), h = c.A.Get(art + "_hover"), s = c.A.Get(art + "_sel");
            var b = c.Own(bw);
            if (b != null && n != null)
            {
                Flat(b);
                Scr624Ctx.StyleStates(b, "Default", n, h ?? n, null, null, n);
                Scr624Ctx.LayerSprite(b, "Selected", s ?? n, true);
                LayerAlpha(b, "Default", "Default", 1f);
                LayerAlpha(b, "Hovered", "Default", 1f);
            }
            for (int i = 0; i < row.ChildCount; i++)
            {
                var ch = row.GetChild(i);
                var tw = ch as TextWidget;
                if (tw != null)
                {
                    string bn = Scr624Ctx.BaseName(c.GameBrush(tw));
                    if (bn == "CharacterDeveloper.GridSkillName.Text") { var nb = c.Own(tw); Scr624Ctx.Ink(nb, Ink624.Text); Unshade624(nb); }
                    else if (bn == "CharacterDeveloper.GridSkillLevel.Text") { var tb = c.Own(tw); Scr624Ctx.Ink(tb, Ink624.Rubric); StyleFont(tb, "Disabled", Ink624.Faded); Unshade624(tb); }
                    continue;
                }
                if (Scr624Ctx.IsType(ch.GetType(), "SkillPointsContainerListPanel"))
                    for (int p = 0; p < ch.ChildCount; p++) Points(c.Own(ch.GetChild(p) as BrushWidget));
            }
        }

        /// <summary>Kafel atrybutu (ButtonWidget CharacterDeveloper.AttributeButtonBackground): wstega ochry, skrot atramentem, liczba rubryka.</summary>
        private static void ChAttr(Scr624Ctx c, Widget row, int index)
        {
            var bw = row as BrushWidget;
            if (bw == null || c.A == null || Scr624Ctx.BaseName(c.GameBrush(bw)) != "CharacterDeveloper.AttributeButtonBackground") return;
            Sprite n = c.A.Get("postac/attr"), h = c.A.Get("postac/attr_hover"), s = c.A.Get("postac/attr_sel");
            var b = c.Own(bw);
            if (b != null && n != null)
            {
                Flat(b);
                Scr624Ctx.StyleStates(b, "Default", n, h ?? n, s ?? n, null, n);
                Scr624Ctx.LayerSprite(b, "Selected", s ?? n, true);
                LayerAlpha(b, "Default", "Default", 1f);
                LayerAlpha(b, "Hovered", "Default", 1f);
            }
            for (int i = 0; i < row.ChildCount; i++)
            {
                var tw = row.GetChild(i) as TextWidget;
                if (tw == null) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(tw));
                if (bn == "CharacterDeveloper.GridAttributeName.Text") { var nb = c.Own(tw); Scr624Ctx.Ink(nb, Ink624.Text); Unshade624(nb); }
                else if (bn == "CharacterDeveloper.GridAttributeLevel.Text") { var lb = c.Own(tw); Scr624Ctx.Ink(lb, Ink624.Rubric); Unshade624(lb); }
            }
        }

        /// <summary>Wiersz efektu umiejetnosci (RichTextWidget CharacterDeveloper.Skill.Stats.Text) - atrament opisow, +2.</summary>
        private static void ChEffect(Scr624Ctx c, Widget row, int index)
        {
            var bw = row as BrushWidget;
            if (bw == null) return;
            var game = c.GameBrush(bw);
            if (Scr624Ctx.BaseName(game) != "CharacterDeveloper.Skill.Stats.Text") return;
            var b = c.Own(bw);
            Scr624Ctx.Ink(b, Ink624.Desc, GameSize(game) + 2);
            Unshade624(b);   // 624z: wiersz tworzony na nowo przy zmianie umiejetnosci - od razu bez cienia, nie po 0,5 s
        }

        // ------------------------------------------------------------ pomocniki pedzli (tylko WLASNE klony)

        /// <summary>Warstwy klonu bez nakladek kamienia (stone_texture_overlay), bez przesuniec/poszerzen, bez przebarwien ROT (ValueFactor -10, odbarwienie),
        /// kolor bialy (kolor daje nasz obrazek), ColorFactor 1 poza stylem Pressed.</summary>
        private static void Flat(Brush b)
        {
            if (b == null) return;
            Scr624Ctx.ZeroOffsets(b);
            foreach (var l in b.Layers) FlatLayer(l, true);
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                bool pressed = st.Name == "Pressed";
                foreach (var l in st.GetLayers()) FlatLayer(l, !pressed);
            }
        }

        private static void FlatLayer(IBrushLayerData l, bool colorFactor)
        {
            if (l == null) return;
            if (l.OverlayMethod != BrushOverlayMethod.None) l.OverlayMethod = BrushOverlayMethod.None;
            if (l.ValueFactor != 0f) l.ValueFactor = 0f;
            if (l.SaturationFactor != 0f) l.SaturationFactor = 0f;
            if (l.HueFactor != 0f) l.HueFactor = 0f;
            if (colorFactor && l.ColorFactor != 1f) l.ColorFactor = 1f;
            if (l.Color != Color.White) l.Color = Color.White;
        }

        private static void LayerAlpha(Brush b, string style, string layer, float alpha)
        {
            var st = b != null ? b.GetStyle(style) : null;
            var l = st != null ? st.GetLayer(layer) : null;
            if (l != null && l.AlphaFactor != alpha) l.AlphaFactor = alpha;
        }

        private static void StyleFont(Brush b, string style, Color c)
        {
            var st = b != null ? b.GetStyle(style) : null;
            if (st != null && st.FontColor != c) st.FontColor = c;
        }

        /// <summary>Kreski focus (Skill.Point.Small/Big): pelna atramentem, pusta wyblakla.</summary>
        private static void Points(Brush b)
        {
            if (b == null) return;
            Scr624Ctx.LayerColor(b, "Full", Ink624.Text);
            Scr624Ctx.LayerColor(b, "Empty", Ink624.Faded);
        }

        private static int GameSize(Brush game)
        {
            int s = game != null && game.DefaultStyle != null ? game.DefaultStyle.FontSize : 0;
            return s > 0 ? s : 20;
        }

        // ------------------------------------------------------------ co klatke (tanio)

        static partial void TickCharacter624(Scr624Ctx c)
        {
            ChBIntroTick(c);                                   // 299: zdjecie animacji wejscia (autotest)
            ChBSearchTick(c);                                  // 299: szukanie postaci do zdjec -role/-cechy (autotest) - w kazdym stylu
            if (_chStyleNow == 6) TickCharacterB(c);
            // zmiana postaci (imie w przycisku listy): kafle dostaja nowy pedzel gry (CanLearnBrush/CannotLearnBrush) - przeglad od razu
            var tw = _chName as TextWidget;
            if (tw != null)
            {
                string t = tw.Text;
                if (!ReferenceEquals(t, _chLastName)) { if (_chLastName != null) c.Resweep = true; _chLastName = t; }
            }
            // okna BK/atrybutu: otwarcie i zamkniecie - przeglad (CheckClear widocznych okien)
            int vis = 0;
            for (int i = 0; i < _chPopPanels.Count && i < 30; i++)
            {
                var p = _chPopPanels[i];
                var o = p.ParentWidget ?? p;
                if (o.IsVisible && p.IsVisible) vis |= 1 << i;
            }
            if (vis != _chPopVis) { if (_chPopVis >= 0) c.Resweep = true; _chPopVis = vis; }
            // 290: przerwa w kresce pod liczba poziomu - liczba jedzie z poziomem wybranej umiejetnosci
            if (_chRuleL != null && _chRuleR != null && _chRuleL.ParentWidget != null && _chRuleR.ParentWidget != null)
            {
                float mr, ml;
                ChRuleCut(c, out mr, out ml);
                if (_chRuleL.MarginRight != mr) _chRuleL.MarginRight = mr;
                if (_chRuleR.MarginLeft != ml) _chRuleR.MarginLeft = ml;
            }
        }

        // ------------------------------------------------------------ autotest zdjec (StewardReport618.Scr624Character.cs)

        private static MethodInfo _chClick;

        private static bool ChClick(Widget w)
        {
            var b = w as ButtonWidget;
            if (b == null || b.IsDisabled || !b.IsVisible) return false;
            if (_chClick == null) _chClick = typeof(ButtonWidget).GetMethod("HandleClick", BindingFlags.Instance | BindingFlags.NonPublic);
            if (_chClick == null) return false;
            ChPress(b);
            _chClick.Invoke(b, null);
            return true;
        }

        private static PropertyInfo _chDownProp, _chUpProp;
        private static bool _chPressTried;

        /// <summary>624z: klikniecie autotestu jak prawdziwe - EventManager.LatestMouseDownWidget i LatestMouseUpWidget = przycisk. Okna Education BK
        /// i atrybutu gry (CharacterDeveloperAttributeInspectionPopupWidget) przy otwarciu zapamietuja LatestMouseDownWidget i w OnLateUpdate zamykaja
        /// sie, gdy LatestMouseUpWidget jest inny i nie jest ich dzieckiem; po samym HandleClick (bez myszy) oba wskazywaly stare widzety, wiec okno
        /// zamykalo sie w nastepnej klatce (zdjecia 623z2 -edukacja i -atrybut = ekran bez okna). Okno Faith to zwykly Widget - otwieralo sie.</summary>
        private static void ChPress(Widget b)
        {
            try
            {
                if (!_chPressTried)
                {
                    _chPressTried = true;
                    var t = typeof(EventManager);
                    _chDownProp = t.GetProperty("LatestMouseDownWidget", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    _chUpProp = t.GetProperty("LatestMouseUpWidget", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (_chDownProp == null || _chUpProp == null || _chDownProp.GetSetMethod(true) == null || _chUpProp.GetSetMethod(true) == null)
                    {
                        _chDownProp = _chUpProp = null;
                        Log.Info(P + "postac (autotest): EventManager.LatestMouseDownWidget/UpWidget bez settera - okna Education i atrybutu moga zamknac sie przed zdjeciem.");
                    }
                }
                var em = b.EventManager;
                if (em == null || _chDownProp == null) return;
                _chDownProp.GetSetMethod(true).Invoke(em, new object[] { b });
                _chUpProp.GetSetMethod(true).Invoke(em, new object[] { b });
            }
            catch (Exception e) { Log.Info(P + "postac (autotest): symulacja nacisniecia - " + e.GetType().Name + ": " + e.Message); }
        }

        private static bool VisibleChain(Widget w)
        {
            for (int i = 0; i < 40 && w != null; i++, w = w.ParentWidget) if (!w.IsVisible) return false;
            return true;
        }

        /// <summary>Akcja dodatkowego zdjecia ekranu postaci: 0 nastepna postac, 1 okno Education (BK), 2 okno Faith (BK), 3 okno atrybutu gry.
        /// Zwraca nazwe zdjecia albo null (why - powod pominiecia).</summary>
        internal static string CharacterPhoto624(int act, out string why)
        {
            why = null;
            var c = Ctx(Scr624.Character);
            if (c == null || !c.HasTree || c.Root == null) { why = "brak drzewa ekranu"; return null; }
            var list = new List<Widget>();
            ChWalk(list, c.Root);
            switch (act)
            {
                case 0:
                    {
                        Widget next = null;
                        for (int i = 0; i < list.Count; i++) if (list[i].Id == "NextCharacterButton") { next = list[i]; break; }
                        if (next == null) { why = "brak przycisku NextCharacterButton"; return null; }
                        if (!ChClick(next)) { why = "jedna postac (brak towarzyszy)"; return null; }
                        return "towarzysz";
                    }
                case 1:
                case 2:
                    {
                        Widget bk = null;
                        for (int i = 0; i < list.Count && bk == null; i++)
                        {
                            var bw = list[i] as BrushWidget;
                            if (bw != null && Scr624Ctx.BaseName(c.GameBrush(bw)) == "Header.Tab.Center" && bw.ParentWidget is ListPanel && CountTabs(c, bw.ParentWidget) >= 2) bk = bw.ParentWidget;
                        }
                        if (bk == null) { why = "brak przyciskow Banner Kings"; return null; }
                        int want = act == 1 ? 1 : 0, idx = 0;
                        for (int i = 0; i < bk.ChildCount; i++)
                        {
                            var bw = bk.GetChild(i) as BrushWidget;
                            if (bw == null || Scr624Ctx.BaseName(c.GameBrush(bw)) != "Header.Tab.Center") continue;
                            if (idx++ != want) continue;
                            if (act == 2)
                            {
                                bool text = false;
                                for (int t = 0; t < bw.ChildCount; t++) { var tw = bw.GetChild(t) as TextWidget; if (tw != null && !string.IsNullOrEmpty(tw.Text)) text = true; }
                                if (!text) { why = "wiara wylaczona w BK (pusty napis)"; return null; }
                            }
                            if (!ChClick(bw)) { why = "przycisk BK nieaktywny"; return null; }
                            return act == 1 ? "edukacja" : "wiara";
                        }
                        why = "za malo przyciskow Banner Kings";
                        return null;
                    }
                case 3:
                    {
                        // najpierw zamkniecie otwartych okien BK (przycisk X okna), potem pierwszy widoczny kafel atrybutu
                        for (int i = 0; i < list.Count; i++)
                        {
                            var bw = list[i] as BrushWidget;
                            if (bw == null || !VisibleChain(bw)) continue;
                            string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                            if (bn == "Popup.CloseButton" || bn == "Attribute.Close.Button") ChClick(bw);
                        }
                        for (int i = 0; i < list.Count; i++)
                        {
                            var bw = list[i] as BrushWidget;
                            if (bw == null || Scr624Ctx.BaseName(c.GameBrush(bw)) != "CharacterDeveloper.AttributeButtonBackground" || !VisibleChain(bw)) continue;
                            if (ChClick(bw)) return "atrybut";
                        }
                        why = "brak widocznego kafla atrybutu";
                        return null;
                    }
            }
            return null;
        }
    }
}
