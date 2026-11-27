using System;
using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 299-globalna G1 (klucz GlobalInk299, tylko gdy G0 wlaczone): obiekty Brush z BrushFactory, z zapisem i cofaniem.
    /// (a) TONY WARSTW: pedzle ROT-Content gasza sprite'y oprawy (np. Popup.Frame / Frame1Brush: SaturationFactor -100, ValueFactor -40) - na stylu B
    ///     dalyby szary mosiadz i czarna skore. Warstwa pedzla, ktorej sprite (bazowy albo w stylu) jest podmieniony przez G0 i ma ujemne nasycenie/
    ///     jasnosc: baza na 0, style przesuniete o te sama roznice (hover dalej jasniejszy niz zwykly); style "Disabled" zostaja bez zmian (szarosc
    ///     wylaczonego przycisku). Kolor warstwy (Color) i AlphaFactor nietkniete.
    /// (b) KOLORY TYTULOW: ok. 20 pedzli tytulow/przyciskow (lista nizej) - jasny mosiadz/kosc sloniowa B; tylko gdy pedzel ma jasny tekst (tlo B
    ///     ciemne, jasny tekst gry zostaje czytelny - ciemny tekst stoi zwykle na tle, ktorego G0 nie zmienia).
    /// Dziala na nowo otwierane ekrany i niesklonowane pedzle (klony juz otwartych widzetow zostaja do zamkniecia ekranu - akceptowalne).
    /// BrushFactory podmieniony (UIResourceManager.Refresh) - stary zapis zapominamy, nakladamy na nowy.
    /// </summary>
    internal static partial class GlobalSkin299
    {
        private sealed class LayerRec
        {
            internal BrushLayer Layer;
            internal float Sat, Val, Hue;
            internal Color Col;
            internal List<StyleRec> Styles;
        }

        // 299r2: stan warstwy stylu sprzed zmiany (nasycenie, jasnosc, barwa, kolor)
        private sealed class StyleRec { internal StyleLayer Layer; internal float Sat, Val, Hue; internal Color Col; internal bool[] Flags; }

        // 299r2b (recenzja pkt 8): setter StyleLayer ustawia flage nadpisania (_isXxxChanged) - przy cofaniu przywracamy tez flagi
        private static readonly string[] FlagNames = { "_isSaturationFactorChanged", "_isValueFactorChanged", "_isHueFactorChanged", "_isColorChanged" };
        private static System.Reflection.FieldInfo[] _flagFields;

        private static bool[] Flags(StyleLayer sl)
        {
            if (_flagFields == null)
            {
                _flagFields = new System.Reflection.FieldInfo[FlagNames.Length];
                for (int i = 0; i < FlagNames.Length; i++)
                {
                    var f = HarmonyLib.AccessTools.Field(typeof(StyleLayer), FlagNames[i]);
                    _flagFields[i] = f != null && f.FieldType == typeof(bool) ? f : null;
                }
            }
            var r = new bool[FlagNames.Length];
            for (int i = 0; i < r.Length; i++) r[i] = _flagFields[i] != null && (bool)_flagFields[i].GetValue(sl);
            return r;
        }

        private static void SetFlags(StyleLayer sl, bool[] fl)
        {
            if (fl == null || _flagFields == null) return;
            for (int i = 0; i < fl.Length && i < _flagFields.Length; i++) if (_flagFields[i] != null) _flagFields[i].SetValue(sl, fl[i]);
        }

        private sealed class InkRec { internal Style Style; internal Color Color; }

        private static BrushFactory _inkFactory;
        private static int _inkGen = -1;                   // _recsGen przy ostatnim nalozeniu (zmiana fal, przeladowanie SpriteData = od nowa)
        private static readonly List<LayerRec> _layerRecs = new List<LayerRec>();
        private static readonly List<InkRec> _inkRecs = new List<InkRec>();

        // tytuly -> jasny mosiadz, napisy przyciskow -> kosc sloniowa (projekt-291 pkt 5: na skorze jasne #ead6a2)
        private static readonly string[] TitleBrushes =
        {
            "Popup.Title.Text", "Recruitment.Popup.Title.Text", "Recruitment.Popup.Title.Text.ROT", "Kingdom.DecisionTitleBig.Text",
            "Kingdom.DecisionTitleMedium.Text", "Stage.Title.Text", "Clan.LeftPanel.Header.Text", "Kingdom.TitleMedium.Text", "Kingdom.TitleSmall.Text",
            "MCM.Title.Text", "GameTip.Title.Text", "Tooltip.Title.Text", "Encyclopedia.Title.Text", "Encyclopedia.SubPage.Title.Text",
            "Clan.TitleMedium.Text", "Popup.Header.Text", "SPOptions.Title.Text",
            "SPOptions.Description.Title.Text",   // 299r2 (GL18): pomaranczowy tytul opisu w Opcjach (Refresh Rate)
        };
        private static readonly string[] ButtonBrushes =
        {
            "Popup.Button.Text", "OverlayPopup.ButtonText", "OverlayPopup.ButtonText.ROT", "Kingdom.GeneralButtons.Text", "Clan.TabControl.Text",
            // 299r5 (R4-10): napis przycisku WTORNEGO #ead6a2 (nie szary) takze w rzedach DialogClose (Opcje, MCM, encyklopedia), MCM, turnieju
            "Standard.DialogCloseButtons.ButtonText", "Standard.TripleDialogCloseButtons.ButtonText", "Standard.TriplePopupCloseButtons.ButtonText",
            "Standard.BottomBigCloseButton.ButtonText", "OverlayPopup.ActionButtonText", "MCM.Button.Text", "Tournament.ControlButton.Text",
            "BoardGame.Button.Text", "Recruitment.RecruitAllButton.Text", "CharacterDeveloper.PerkPopup.ButtonText",
        };
        private static readonly Color TitleColor = Color.ConvertStringToColor("#F2E2B6FF");
        private static readonly Color ButtonColor = Color.ConvertStringToColor("#EAD6A2FF");

        private static void InkSync(bool on)
        {
            var bf = UIResourceManager.BrushFactory;
            // 299r4: poprawka listy menu Esc misji (R3-9) niezaleznie od wygladu; nazwane sprite'y i pedzle Arm299.* zawsze (przy Off - oryginal gry)
            EscPatch299();
            try { NamedSync(on && _assets != null && _level > 0); NamedBrushes299(bf); } catch (Exception e) { Log.Error("GlobalSkin299.NamedSync", e); }
            if (!on || bf == null || _assets == null || _recs.Count == 0)
            {
                if (_layerRecs.Count > 0 || _inkRecs.Count > 0 || _fixRecs.Count > 0 || _addedStyles.Count > 0 || _textRecs.Count > 0) InkRestore(on ? "brak warstwy G0" : "Off");
                return;
            }
            if (ReferenceEquals(bf, _inkFactory) && _inkGen == _recsGen) return;
            if (!ReferenceEquals(bf, _inkFactory) && _inkFactory != null)
            {
                // nowy BrushFactory (Refresh) - stare pedzle nieuzywane, zapis zapominamy
                _layerRecs.Clear(); _inkRecs.Clear(); _fixRecs.Clear(); _addedStyles.Clear(); _textRecs.Clear();
                Log.Info(P + "BrushFactory przeladowany - tony i kolory nakladane od nowa.");
            }
            else if (_layerRecs.Count > 0 || _inkRecs.Count > 0 || _fixRecs.Count > 0 || _addedStyles.Count > 0 || _textRecs.Count > 0) InkRestore("zmiana fal", true);
            _inkFactory = bf;
            _inkGen = _recsGen;
            var ours = new HashSet<Sprite>();
            // 299r2 (GL4): przyciski - barwa ROT (HueFactor, np. Popup.Done.Button.NineGrid 20 = zielony mosiadz) na 0 i barwny kolor warstwy
            // (zielony/oliwkowy/pomaranczowy) na bialy. 299r2b (recenzja pkt 4-5): tylko przyciski neutralne - Delete/Cancel/checkbox niosa
            // znaczenie barwa (czerwien niszczacego, wypelnienie pola) i zostaja; barwe i kolor zmieniamy tylko na warstwie, ktorej WLASNY
            // sprite jest naszym przyciskiem (hover z naszym sprite'em nie wybiela warstwy domyslnej ze sprite'em gry); pozostale pedzle
            // z naszymi sprite'ami (wiersz wybrany, wojna) zachowuja barwe i kolor ROT - tylko nasycenie/jasnosc jak w R1.
            var btn = new HashSet<Sprite>();
            foreach (var r in _recs.Values)
            {
                ours.Add(r.Sprite);
                string gr = r.Entry.Group ?? "";
                if ((gr == "przyciski" || gr == "male przyciski" || gr == "medaliony") && !Semantic(r.Entry.Name)) btn.Add(r.Sprite);
            }
            int layers = 0, styles = 0, inks = 0, tinted = 0;
            foreach (var b in bf.Brushes)
            {
                if (b == null) continue;
                foreach (var L in b.Layers)
                {
                    if (L == null) continue;
                    bool hit = L.Sprite != null && ours.Contains(L.Sprite);
                    bool baseBtn = L.Sprite != null && btn.Contains(L.Sprite);
                    bool fix = baseBtn && NeedsWhite(L.HueFactor, L.Color);
                    List<StyleLayer> sls = null;
                    foreach (var st in b.Styles)
                    {
                        var sl = st != null ? st.GetLayer(L.Name) : null;
                        if (sl == null) continue;
                        if (sls == null) sls = new List<StyleLayer>();
                        sls.Add(sl);
                        if (sl.Sprite != null && ours.Contains(sl.Sprite)) hit = true;
                        if (sl.Sprite != null && btn.Contains(sl.Sprite) && NeedsWhite(sl.HueFactor, sl.Color)) fix = true;
                    }
                    if (!hit) continue;
                    float sat = L.SaturationFactor, val = L.ValueFactor, hue = L.HueFactor;
                    if (sat >= 0f && val >= 0f && !fix) continue;
                    float dSat = sat < 0f ? -sat : 0f, dVal = val < 0f ? -val : 0f;
                    var rec = new LayerRec { Layer = L, Sat = sat, Val = val, Hue = hue, Col = L.Color, Styles = new List<StyleRec>() };
                    if (sls != null)
                        foreach (var sl in sls)
                            rec.Styles.Add(new StyleRec { Layer = sl, Sat = sl.SaturationFactor, Val = sl.ValueFactor, Hue = sl.HueFactor, Col = sl.Color, Flags = Flags(sl) });
                    L.SaturationFactor = sat + dSat;
                    L.ValueFactor = val + dVal;
                    if (baseBtn)
                    {
                        if (Math.Abs(hue) > 0.01f) L.HueFactor = 0f;
                        if (Chromatic(L.Color)) L.Color = White(L.Color);
                    }
                    if (sls != null)
                        for (int i = 0; i < sls.Count; i++)
                        {
                            var sl = sls[i];
                            var old = rec.Styles[i];
                            if (sl.Sprite != null && btn.Contains(sl.Sprite))
                            {
                                // barwa na 0 takze w Disabled (zielonkawa szarosc nie jest stylem B); nasycenie/jasnosc Disabled bez zmian
                                if (Math.Abs(old.Hue) > 0.01f) sl.HueFactor = 0f;
                                if (Chromatic(old.Col)) sl.Color = White(old.Col);
                            }
                            string sn = StyleName(b, sl);
                            bool dis = sn != null && sn.IndexOf("Disabled", StringComparison.OrdinalIgnoreCase) >= 0;
                            if (dis || (dSat <= 0f && dVal <= 0f)) continue;   // bez przesuniecia - setter nie wolany (flaga nadpisania zostaje)
                            sl.SaturationFactor = Math.Min(100f, old.Sat + dSat);
                            sl.ValueFactor = Math.Min(100f, old.Val + dVal);
                            styles++;
                        }
                    _layerRecs.Add(rec);
                    layers++;
                    if (fix) tinted++;
                }
            }
            foreach (var n in TitleBrushes) if (Ink(bf, n, TitleColor)) inks++;
            foreach (var n in ButtonBrushes) if (Ink(bf, n, ButtonColor)) inks++;
            int fixes = 0;
            try { fixes = FixBrushes(bf); } catch (Exception e) { Log.Error("GlobalSkin299.FixBrushes", e); }
            Log.Info(P + "pedzle: " + layers + " warstw z sprite'ami B bez gaszenia (nasycenie/jasnosc ROT; " + styles + " stanow przesunietych; przyciski neutralne"
                     + " z barwa 0 i kolorem bialym: " + tinted + "), " + inks + " kolorow tytulow/przyciskow (G1), " + fixes + " poprawek warstw 299r3"
                     + " (sprite'y B w miejsce wykluczonych z nazwy bez nakladki kamienia, MCM: wybrany mod na pergaminie z ciemnym napisem, zwoj powiadomien bez przyciemnienia;"
                     + " 299r4: Panel/FaceGen bez barwienia, paski przewijania B, pole MCM, napisy przyciskow serif bez obrysu: " + _textRecs.Count + ").");
        }

        // ------------------------------------------------------------ 299r3: poprawki warstw pedzli (z zapisem i cofaniem)
        // (a) R2-6: sprite'y gry z "banner" w nazwie sa na stalej liscie wykluczen G0 (herby) - lista rozwijana Banner Buildera
        //     (Collapsible.ButtonBrush, jaskrawy pomaranczowy zelek) dostaje nasz sprite B (wpis "own" w manifescie) na warstwie pedzla;
        //     SpriteData gry nietkniete. (b) R2-8: zwoj powiadomien (pedzel GameNotification: nakladka paper_texture_tile, ColorFactor 0.45,
        //     nasycenie +15) - przy naszym sprite'cie pergaminu B nakladka i przyciemnienie wylaczone (inaczej szary, pomiety papier gry).
        private static readonly Dictionary<string, string> SpriteRemap = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "banner_editor_collapsible_expanded_9", "Arm299\\collapsible_expanded" },
            { "banner_editor_collapsible_collapsed_9", "Arm299\\collapsible_collapsed" },
            { "banner_editor_collapsible_pressed_9", "Arm299\\collapsible_pressed" },
        };

        private sealed class FixRec
        {
            internal BrushLayer Layer;      // albo
            internal StyleLayer Style;
            internal Sprite Sprite;
            internal float ColorFactor, Sat;
            internal float Hue, Val;        // 299r4: barwa i jasnosc (FaceGen.Card, Panel.*)
            internal Color Col;
            internal BrushOverlayMethod Overlay;
            internal bool[] Flags;
            internal float Alpha = -1f;     // 299r5: AlphaFactor warstwy (tylko BrushLayer; -1 = nie zmieniany; na razie nieuzywane)
        }

        // 299r3b (recenzja pkt 6): style dodane do pedzli (MCM.Item.Name "Selected") - przy cofaniu usuwane
        private sealed class AddedStyle { internal Brush Brush; internal string Name; }
        private static readonly List<AddedStyle> _addedStyles = new List<AddedStyle>();
        private static readonly Color McmSelInk = Color.ConvertStringToColor("#2A1A0CFF");

        private static readonly List<FixRec> _fixRecs = new List<FixRec>();
        private static readonly string[] FixFlagNames = { "_isSpriteChanged", "_isColorFactorChanged", "_isSaturationFactorChanged", "_isOverlayMethodChanged", "_isColorChanged",
                                                          "_isHueFactorChanged", "_isValueFactorChanged" };
        private static System.Reflection.FieldInfo[] _fixFlagFields;

        private static bool[] FixFlags(StyleLayer sl)
        {
            if (_fixFlagFields == null)
            {
                _fixFlagFields = new System.Reflection.FieldInfo[FixFlagNames.Length];
                for (int i = 0; i < FixFlagNames.Length; i++)
                {
                    var f = HarmonyLib.AccessTools.Field(typeof(StyleLayer), FixFlagNames[i]);
                    _fixFlagFields[i] = f != null && f.FieldType == typeof(bool) ? f : null;
                }
            }
            var r = new bool[FixFlagNames.Length];
            for (int i = 0; i < r.Length; i++) r[i] = _fixFlagFields[i] != null && (bool)_fixFlagFields[i].GetValue(sl);
            return r;
        }

        private static FixRec LRec(BrushLayer L)
        {
            return new FixRec { Layer = L, Sprite = L.Sprite, ColorFactor = L.ColorFactor, Sat = L.SaturationFactor, Hue = L.HueFactor, Val = L.ValueFactor,
                                Col = L.Color, Overlay = L.OverlayMethod };
        }

        private static FixRec SRec(StyleLayer sl)
        {
            return new FixRec { Style = sl, Sprite = sl.Sprite, ColorFactor = sl.ColorFactor, Sat = sl.SaturationFactor, Hue = sl.HueFactor, Val = sl.ValueFactor,
                                Col = sl.Color, Overlay = sl.OverlayMethod, Flags = FixFlags(sl) };
        }

        private static int FixBrushes(BrushFactory bf)
        {
            int n = 0;
            var own = _assets != null ? _assets.Own : null;
            bool scroll = _recs.ContainsKey("notification_popup_9");
            foreach (var b in bf.Brushes)
            {
                if (b == null) continue;
                foreach (var L in b.Layers)
                {
                    if (L == null) continue;
                    SpriteGeneric to;
                    string dst;
                    if (own != null && L.Sprite != null && L.Sprite.Name != null && SpriteRemap.TryGetValue(L.Sprite.Name, out dst) && own.TryGetValue(dst, out to))
                    {
                        _fixRecs.Add(LRec(L));
                        L.Sprite = to;
                        // 299r3b (recenzja pkt 1): Collapsible.ButtonBrush ma OverlayMethod CoverWithTexture + stone_texture_continuous -
                        // bez wylaczenia kamien zostaje na naszej plycie B
                        L.OverlayMethod = BrushOverlayMethod.None;
                        n++;
                    }
                    if (scroll && b.Name == "GameNotification" && L.Sprite != null && L.Sprite.Name == "notification_popup_9")
                    {
                        _fixRecs.Add(LRec(L));
                        L.OverlayMethod = BrushOverlayMethod.None;
                        L.ColorFactor = 1f;
                        L.SaturationFactor = 0f;
                        n++;
                    }
                    if (own == null) continue;
                    foreach (var st in b.Styles)
                    {
                        var sl = st != null ? st.GetLayer(L.Name) : null;
                        if (sl == null || sl.Sprite == null || sl.Sprite.Name == null) continue;
                        if (!SpriteRemap.TryGetValue(sl.Sprite.Name, out dst) || !own.TryGetValue(dst, out to)) continue;
                        _fixRecs.Add(SRec(sl));
                        sl.Sprite = to;
                        if (sl.OverlayMethod != BrushOverlayMethod.None) sl.OverlayMethod = BrushOverlayMethod.None;   // styl z wlasna nakladka kamienia
                        n++;
                    }
                }
            }
            if (_recs.ContainsKey("mcm_entry_selected")) n += FixMcm(bf);
            try { n += Fix299r4(bf); } catch (Exception e) { Log.Error("GlobalSkin299.Fix299r4", e); }
            return n;
        }

        /// <summary>299r3b (recenzja pkt 6, R2-7): wybrany mod MCM - pergamin B bez pomaranczowej barwy pedzla (styl Selected: Color #FFC349,
        /// ColorFactor 1.3 -> bialy, 1) i ciemny napis (MCM.Item.Name nie ma stylu Selected - dodajemy kopie Default z ciemnym kolorem;
        /// ButtonWidget z UpdateChildrenStates przekazuje stan Selected napisowi).</summary>
        private static int FixMcm(BrushFactory bf)
        {
            int n = 0;
            Brush b;
            try { b = bf.GetBrush("MCM.Setting.Item"); } catch { b = null; }
            if (b != null && b.Name == "MCM.Setting.Item")
            {
                var st = b.GetStyle("Selected");
                foreach (var L in b.Layers)
                {
                    var sl = st != null && L != null ? st.GetLayer(L.Name) : null;
                    if (sl == null || sl.Sprite == null || sl.Sprite.Name != "mcm_entry_selected") continue;
                    _fixRecs.Add(SRec(sl));
                    sl.Color = new Color(1f, 1f, 1f, sl.Color.Alpha);
                    sl.ColorFactor = 1f;
                    n++;
                }
            }
            Brush t;
            try { t = bf.GetBrush("MCM.Item.Name"); } catch { t = null; }
            if (t != null && t.Name == "MCM.Item.Name" && t.DefaultStyle != null)
            {
                var sel = t.GetStyle("Selected");
                if (sel == null)
                {
                    sel = new Style(t.Layers);
                    sel.DefaultStyle = t.DefaultStyle;
                    sel.FillFrom(t.DefaultStyle);
                    sel.Name = "Selected";
                    sel.FontColor = new Color(McmSelInk.Red, McmSelInk.Green, McmSelInk.Blue, t.DefaultStyle.FontColor.Alpha);
                    t.AddStyle(sel);
                    _addedStyles.Add(new AddedStyle { Brush = t, Name = "Selected" });
                    n++;
                }
                else
                {
                    _inkRecs.Add(new InkRec { Style = sel, Color = sel.FontColor });
                    sel.FontColor = new Color(McmSelInk.Red, McmSelInk.Green, McmSelInk.Blue, sel.FontColor.Alpha);
                    n++;
                }
            }
            return n;
        }

        private static int FixRestore()
        {
            int n = 0;
            for (int i = _fixRecs.Count - 1; i >= 0; i--)
            {
                var r = _fixRecs[i];
                try
                {
                    if (r.Layer != null)
                    {
                        r.Layer.Sprite = r.Sprite; r.Layer.ColorFactor = r.ColorFactor; r.Layer.SaturationFactor = r.Sat; r.Layer.OverlayMethod = r.Overlay;
                        r.Layer.Color = r.Col; r.Layer.HueFactor = r.Hue; r.Layer.ValueFactor = r.Val;
                        if (r.Alpha >= 0f) r.Layer.AlphaFactor = r.Alpha;
                    }
                    else if (r.Style != null)
                    {
                        // wartosci sprzed zmiany (settery stawiaja flagi nadpisania - przywracane nizej)
                        r.Style.Sprite = r.Sprite; r.Style.ColorFactor = r.ColorFactor; r.Style.Color = r.Col; r.Style.OverlayMethod = r.Overlay;
                        r.Style.SaturationFactor = r.Sat; r.Style.HueFactor = r.Hue; r.Style.ValueFactor = r.Val;   // 299r4
                        if (r.Flags != null && _fixFlagFields != null)
                            for (int k = 0; k < r.Flags.Length && k < _fixFlagFields.Length; k++)
                                if (_fixFlagFields[k] != null) _fixFlagFields[k].SetValue(r.Style, r.Flags[k]);
                    }
                    n++;
                }
                catch (Exception e) { Log.Error("GlobalSkin299.FixRestore", e); }
            }
            _fixRecs.Clear();
            for (int i = _addedStyles.Count - 1; i >= 0; i--)
            {
                try { _addedStyles[i].Brush.RemoveStyle(_addedStyles[i].Name); n++; } catch (Exception e) { Log.Error("GlobalSkin299.FixRestore styl", e); }
            }
            _addedStyles.Clear();
            return n;
        }

        // ============================================================ 299r4 (glob-material): R3-9..R3-16
        // (1) R3-13/R3-11 poprawki pedzli (z zapisem i cofaniem, FixRec): Panel.Background/Panel.Dent bez nakladki kamienia i nasycenia (Banner
        //     Builder byl pomaranczowy), FaceGen.Card bez barwienia (zaznaczona warstwa byla kremowa plyta), uchwyty i tory pasow przewijania
        //     na BlankWhiteSquare_9 (MCM, BK, Diplomacy, encyklopedia, Kingdom) -> sprite'y B, pole wartosci MCM z tlem wglebionej skory.
        // (2) R3-16 napisy przyciskow: serif Galahad bez obrysu/poswiaty/cienia (ROT OverlayPopup.ButtonText.ROT mial dekoracyjny "Game of Thrones").
        // (3) R3-10/R3-11/R3-15 NAZWANE sprite'y "Arm299\..." w SpriteData (zawsze; przy Off / bez grafiki wskazuja oryginal gry) i pedzle
        //     Arm299.* w BrushFactory dla innych paczek; aliasy brakujacych nazw z modow (Diplomacy: "SPOptions\standart_slider_*" - suwak darowizny
        //     bez toru, bo gra nie ma takich nazw).
        // (4) R3-9 menu Esc misji/sceny: MissionGauntletEscapeMenuBase.OnEscapeMenuToggled(true) wolane bez OnEscape (autotest, inne mody) otwiera
        //     menu z PUSTA lista (EscapeMenuVM z konstruktora ma null pozycji; tylko OnEscape robi RefreshItems) - prefiks uzupelnia liste.

        private static readonly string[] TextBrushes299 =
        {
            "Popup.Button.Text", "OverlayPopup.ButtonText", "OverlayPopup.ButtonText.ROT", "OverlayPopup.ActionButtonText",
            "Standard.DialogCloseButtons.ButtonText", "Standard.TripleDialogCloseButtons.ButtonText", "Standard.TriplePopupCloseButtons.ButtonText",
            "Standard.BottomBigCloseButton.ButtonText", "MCM.Button.Text", "Crafting.History.Control.Button.Text", "CharacterDeveloper.PerkPopup.ButtonText",
            "Tournament.ControlButton.Text", "BoardGame.Button.Text", "Recruitment.RecruitAllButton.Text",
            // 299r4b (recenzja pkt 1): "Kingdom.Voter.TupleName.Text" (menu Esc 623x) usuniety - to pedzel ekranu krolestwa (zakres s624-krol-encyk);
            // menu 623x ma uzyc wlasnego pedzla (np. Arm299.Button.Text)
        };
        private const string ButtonFont299 = "Galahad";

        private sealed class TextRec
        {
            internal Style Style;
            internal TaleWorlds.TwoDimension.Font Font;
            internal float Outline, Glow, Shadow, Blur;
            internal bool[] Flags;   // 299r4b (recenzja pkt 4): flagi nadpisania stylu
        }
        private static readonly string[] TextFlagNames = { "_isFontChanged", "_isTextOutlineAmountChanged", "_isTextGlowRadiusChanged",
                                                           "_isTextShadowOffsetChanged", "_isTextBlurChanged" };
        private static System.Reflection.FieldInfo[] _textFlagFields;

        private static bool[] TextFlags(Style st)
        {
            if (_textFlagFields == null)
            {
                _textFlagFields = new System.Reflection.FieldInfo[TextFlagNames.Length];
                for (int i = 0; i < TextFlagNames.Length; i++)
                {
                    var f = HarmonyLib.AccessTools.Field(typeof(Style), TextFlagNames[i]);
                    _textFlagFields[i] = f != null && f.FieldType == typeof(bool) ? f : null;
                }
            }
            var r = new bool[TextFlagNames.Length];
            for (int i = 0; i < r.Length; i++) r[i] = _textFlagFields[i] != null && (bool)_textFlagFields[i].GetValue(st);
            return r;
        }

        private static float Lum299(Color c) { return 0.299f * c.Red + 0.587f * c.Green + 0.114f * c.Blue; }
        private static readonly List<TextRec> _textRecs = new List<TextRec>();

        private static int Fix299r4(BrushFactory bf)
        {
            int n = 0;
            Brush b;
            // (1a) Banner Builder / edytor herbu: plyty B bez kamiennej nakladki i +15 nasycenia (ColorFactor 0.6 zostaje - grafika go wyrownuje)
            foreach (var name in new[] { "Panel.Background", "Panel.Dent" })
            {
                b = SafeBrush(bf, name);
                if (b == null) continue;
                foreach (var L in b.Layers)
                {
                    if (L == null || L.Sprite == null || !IsOurs(L.Sprite)) continue;
                    _fixRecs.Add(LRec(L));
                    L.OverlayMethod = BrushOverlayMethod.None;
                    if (L.SaturationFactor > 0f) L.SaturationFactor = 0f;
                    n++;
                    foreach (var st in b.Styles)
                    {
                        var sl = st != null ? st.GetLayer(L.Name) : null;
                        if (sl == null || (Math.Abs(sl.SaturationFactor) < 0.01f && sl.OverlayMethod == BrushOverlayMethod.None)) continue;
                        _fixRecs.Add(SRec(sl));
                        sl.SaturationFactor = 0f;
                        if (sl.OverlayMethod != BrushOverlayMethod.None) sl.OverlayMethod = BrushOverlayMethod.None;
                        n++;
                    }
                }
            }
            // (1b) karta FaceGen / warstwa Banner Buildera: pergamin B bez barwienia (Selected: nasycenie +50, barwa -35, ColorFactor 1.8 = krem)
            b = SafeBrush(bf, "FaceGen.Card");
            if (b != null)
            {
                foreach (var L in b.Layers)
                {
                    if (L == null || L.Sprite == null || !IsOurs(L.Sprite)) continue;
                    _fixRecs.Add(LRec(L));
                    L.SaturationFactor = 0f; L.HueFactor = 0f; L.ValueFactor = 0f;
                    n++;
                    foreach (var st in b.Styles)
                    {
                        var sl = st != null ? st.GetLayer(L.Name) : null;
                        if (sl == null || sl.ColorFactor <= 1.3f) continue;
                        _fixRecs.Add(SRec(sl));
                        sl.ColorFactor = 1.15f;   // hover/wybrany dalej jasniejszy, bez przepalenia pergaminu
                        n++;
                    }
                }
            }
            // (1c) paski przewijania na bialym kwadracie gry: uchwyt i tor B; kolor warstw na bialy (alfa zostaje)
            Sprite handle = Named299("Arm299\\scroll_handle"), bed = Named299("Arm299\\scroll_bed");
            if (handle != null && bed != null)
                foreach (var br in bf.Brushes)
                {
                    if (br == null || br.Name == null) continue;
                    string nm = br.Name;
                    bool isHandle = nm.EndsWith("Scrollbar.Handle", StringComparison.Ordinal) || nm.EndsWith("Scrollbar.Flat.Handle", StringComparison.Ordinal)
                                    || nm.EndsWith(".ScrollHandle", StringComparison.Ordinal);
                    bool isBed = !isHandle && nm.IndexOf("Scrollbar", StringComparison.Ordinal) >= 0
                                 && (nm.EndsWith(".Bed", StringComparison.Ordinal) || nm.EndsWith("VerticalLine", StringComparison.Ordinal));
                    if ((!isHandle && !isBed) || nm.StartsWith("MP", StringComparison.Ordinal)) continue;
                    var to = isHandle ? handle : bed;
                    foreach (var L in br.Layers)
                    {
                        if (L == null || L.Sprite == null || L.Sprite.Name != "BlankWhiteSquare_9") continue;
                        _fixRecs.Add(LRec(L));
                        Color baseCol = L.Color;
                        L.Sprite = to;
                        L.Color = new Color(1f, 1f, 1f, L.Color.Alpha);
                        n++;
                        float lb = Lum299(baseCol);
                        foreach (var st in br.Styles)
                        {
                            var sl = st != null ? st.GetLayer(L.Name) : null;
                            if (sl == null) continue;
                            bool spr = sl.Sprite != null && sl.Sprite.Name == "BlankWhiteSquare_9";
                            // 299r4b (recenzja pkt 3): styl z innym kolorem niz Default (Hovered/Pressed) - kolor na bialy, ale roznica jasnosci
                            // przeniesiona na ValueFactor (inaczej podswietlenie znikalo); styl o tym samym kolorze - bez zmian
                            float d = Lum299(sl.Color) - lb;
                            bool diff = Math.Abs(d) > 0.02f || Chromatic(sl.Color);
                            if (!spr && !diff) continue;
                            _fixRecs.Add(SRec(sl));
                            if (spr) sl.Sprite = to;
                            if (diff)
                            {
                                sl.Color = new Color(1f, 1f, 1f, sl.Color.Alpha);
                                float dv = Math.Max(-40f, Math.Min(40f, d * 100f));
                                if (Math.Abs(dv) < 12f) dv = d >= 0f ? 12f : -12f;   // barwa bez roznicy jasnosci - nadal widoczne podswietlenie
                                sl.ValueFactor = Math.Max(-100f, Math.Min(100f, sl.ValueFactor + dv));
                            }
                            n++;
                        }
                    }
                }
            // (1d) R3-11: pole wartosci MCM (RichTextWidget z ramka frame_small_9 jako dzieckiem - ramka rysowana NAD tekstem, wiec ma przezroczysty
            // srodek) - tlo wglebionej skory jako warstwa pedzla tekstu (BrushWidget rysuje warstwy pod tekstem)
            var field = Named299("Arm299\\field");
            b = SafeBrush(bf, "MCM.Input.TextBox.Text");
            if (field != null && b != null)
            {
                var L = b.DefaultLayer;
                if (L != null && L.Sprite == null)
                {
                    _fixRecs.Add(LRec(L));
                    L.Sprite = field;
                    n++;
                }
            }
            // (2) R3-16: napisy przyciskow - serif bez obrysu
            n += TextFix(bf);
            // (3) 299r5 (R4-10/R4-14/R4-15)
            try { n += Fix299r5(bf); } catch (Exception e) { Log.Error("GlobalSkin299.Fix299r5", e); }
            return n;
        }

        // ============================================================ 299r5 (glob-material): R4-10..R4-15
        // (a) R4-15: imiona rankingu turniejow (GameMenu.Leaderboard.Entry.Name*.Text, bazowy Info.Text z obrysem) - serif Galahad #ead6a2 bez
        //     obrysu/poswiaty/cienia; gracz mosiadzem #e8c070 (zamiast turkusu linku).
        // (b) R4-15: rozmyty podwojny napis NIEAKTYWNYCH przyciskow - w kazdym pedzlu napisu przycisku (nazwa z "Button" i "Text", bez MP*)
        //     styl Disabled bez obrysu, poswiaty i rozmycia (kolor/przezroczystosc gry zostaja).
        // (c) R4-10: nieaktywny przycisk z naszym sprite'em (Popup.Button.Base Disabled ColorFactor 0.5 = czarna plyta, napis gasl) - ColorFactor
        //     0.72 i nasycenie -60: wyblakly, ale czytelny (>= 3:1).
        // (d) R4-14: podpis portretu zwoju (GameNotification.AnnouncerName.Text: bialy Fira z obrysem na czarnej plytce 27%) - serif #ead6a2
        //     bez obrysu, plytka gry ZOSTAJE. 299r5 (recenzja p.1): podpis lezy na dole portretu (ubranie, rant, mapa), nie na pergaminie -
        //     ciemny #3a2a18 bez plytki mialby ok. 1:1; jasny napis na plytce jest czytelny z medalionem i bez niego (medalion wpina glob-uklad).
        //     Widzet podpisu ma w prefabie Brush.Color, wiec trzyma KOPIE pedzla z chwili utworzenia (warstwa GameNotification zyje cala gre) -
        //     zmiana idzie takze na kopie zywego widzetu (recenzja p.3), z zapisem i cofaniem.
        private static readonly Color LeaderInk299 = Color.ConvertStringToColor("#EAD6A2FF");
        private static readonly Color LeaderMe299 = Color.ConvertStringToColor("#E8C070FF");
        private static readonly Color AnnouncerInk299 = Color.ConvertStringToColor("#EAD6A2FF");

        private static int Fix299r5(BrushFactory bf)
        {
            int n = 0;
            TaleWorlds.TwoDimension.Font serif = null;
            try { var ff = UIResourceManager.FontFactory; if (ff != null) serif = ff.GetFont(ButtonFont299); } catch { serif = null; }
            // (a)
            n += SerifInk299(bf, "GameMenu.Leaderboard.Entry.Name.Text", serif, LeaderInk299, false);
            n += SerifInk299(bf, "GameMenu.Leaderboard.Entry.Name.Player.Text", serif, LeaderMe299, false);
            // (d)
            if (_recs.ContainsKey("notification_popup_9"))
            {
                n += SerifInk299(bf, "GameNotification.AnnouncerName.Text", serif, AnnouncerInk299, true);
                try
                {
                    var notif = FindNotif();
                    var pic = notif != null ? FindChildId(notif, "AnnouncerImageIdentifier") : null;
                    var nw = pic != null && pic.ChildCount > 0 ? pic.GetChild(0) as TaleWorlds.GauntletUI.BaseTypes.BrushWidget : null;
                    var live = nw != null ? nw.Brush : null;
                    if (live != null && !ReferenceEquals(live, SafeBrush(bf, "GameNotification.AnnouncerName.Text")))
                        n += SerifInkB299(live, serif, AnnouncerInk299, true);
                }
                catch (Exception e) { Log.Error("GlobalSkin299.Fix299r5 podpis zwoju", e); }
            }
            // (b)
            foreach (var br in bf.Brushes)
            {
                if (br == null || br.Name == null) continue;
                string nm = br.Name;
                if (nm.StartsWith("MP", StringComparison.Ordinal) || nm.IndexOf("Button", StringComparison.Ordinal) < 0
                    || nm.IndexOf("Text", StringComparison.Ordinal) < 0) continue;
                foreach (var st in br.Styles)
                {
                    if (st == null || st.Name == null || st.Name.IndexOf("Disabled", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (st.TextOutlineAmount <= 0.001f && st.TextGlowRadius <= 0.001f && st.TextBlur <= 0.001f) continue;
                    if (TextRecHas299(st)) continue;
                    _textRecs.Add(new TextRec { Style = st, Font = null, Outline = st.TextOutlineAmount, Glow = st.TextGlowRadius, Shadow = st.TextShadowOffset,
                                                Blur = st.TextBlur, Flags = TextFlags(st) });
                    st.TextOutlineAmount = 0f; st.TextGlowRadius = 0f; st.TextBlur = 0f;
                    n++;
                }
            }
            // (c)
            var btn = new HashSet<Sprite>();
            foreach (var r in _recs.Values)
            {
                string gr = r.Entry.Group ?? "";
                if (gr == "przyciski" || gr == "male przyciski") btn.Add(r.Sprite);
            }
            foreach (var br in bf.Brushes)
            {
                if (br == null) continue;
                foreach (var L in br.Layers)
                {
                    if (L == null) continue;
                    foreach (var st in br.Styles)
                    {
                        if (st == null || st.Name == null || st.Name.IndexOf("Disabled", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        var sl = st.GetLayer(L.Name);
                        if (sl == null) continue;
                        var spr = sl.Sprite ?? L.Sprite;
                        if (spr == null || !btn.Contains(spr) || sl.ColorFactor >= 0.7f) continue;
                        _fixRecs.Add(SRec(sl));
                        sl.ColorFactor = 0.72f;
                        sl.SaturationFactor = Math.Min(sl.SaturationFactor, -60f);
                        n++;
                    }
                }
            }
            return n;
        }

        private static bool TextRecHas299(Style st)
        {
            foreach (var r in _textRecs) if (ReferenceEquals(r.Style, st)) return true;
            return false;
        }

        /// <summary>299r5: pedzel napisu - serif (gdy byl inny kroj), kolor (tylko gdy jasny tekst / force), bez obrysu, poswiaty, cienia i rozmycia
        /// we wszystkich stylach; z zapisem (TextRec + InkRec).</summary>
        private static int SerifInk299(BrushFactory bf, string name, TaleWorlds.TwoDimension.Font serif, Color ink, bool force)
        {
            var b = SafeBrush(bf, name);
            return b == null ? 0 : SerifInkB299(b, serif, ink, force);
        }

        private static int SerifInkB299(Brush b, TaleWorlds.TwoDimension.Font serif, Color ink, bool force)
        {
            int n = 0;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                bool isDefault = ReferenceEquals(st, b.DefaultStyle) || st.Name == "Default";
                if (!TextRecHas299(st))
                {
                    _textRecs.Add(new TextRec { Style = st, Font = st.Font, Outline = st.TextOutlineAmount, Glow = st.TextGlowRadius, Shadow = st.TextShadowOffset,
                                                Blur = st.TextBlur, Flags = TextFlags(st) });
                    if (serif != null) st.Font = serif;
                    st.TextOutlineAmount = 0f; st.TextGlowRadius = 0f; st.TextShadowOffset = 0f; st.TextBlur = 0f;
                    n++;
                }
                // kolor: styl Default (i style linku gracza - turkus/zielen na skorze B); force - takze ciemny
                bool link = st.Name != null && st.Name.StartsWith("Link", StringComparison.Ordinal);
                if (!isDefault && !link) continue;
                var old = st.FontColor;
                if (!force && Lum299(old) < 0.45f && !link) continue;
                _inkRecs.Add(new InkRec { Style = st, Color = old });
                float k = link && st.Name.IndexOf("MouseOver", StringComparison.Ordinal) >= 0 ? 1.1f : 1f;
                st.FontColor = new Color(Math.Min(1f, ink.Red * k), Math.Min(1f, ink.Green * k), Math.Min(1f, ink.Blue * k), old.Alpha);
                n++;
            }
            return n;
        }

        private static Brush SafeBrush(BrushFactory bf, string name)
        {
            Brush b;
            try { b = bf.GetBrush(name); } catch { return null; }
            return b != null && b.Name == name ? b : null;
        }

        private static int TextFix(BrushFactory bf)
        {
            int n = 0;
            TaleWorlds.TwoDimension.Font serif = null;
            try { var ff = UIResourceManager.FontFactory; if (ff != null) serif = ff.GetFont(ButtonFont299); } catch { serif = null; }
            foreach (var name in TextBrushes299)
            {
                var b = SafeBrush(bf, name);
                if (b == null) continue;
                foreach (var st in b.Styles)
                {
                    if (st == null) continue;
                    bool deco = serif != null && st.Font != null && st.Font.Name != null && st.Font.Name.IndexOf("Thrones", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!deco && st.TextOutlineAmount <= 0.001f && st.TextGlowRadius <= 0.001f && st.TextShadowOffset <= 0.001f && st.TextBlur <= 0.001f) continue;
                    _textRecs.Add(new TextRec { Style = st, Font = st.Font, Outline = st.TextOutlineAmount, Glow = st.TextGlowRadius, Shadow = st.TextShadowOffset, Blur = st.TextBlur,
                                                Flags = TextFlags(st) });
                    if (deco) st.Font = serif;
                    st.TextOutlineAmount = 0f;
                    st.TextGlowRadius = 0f;
                    st.TextShadowOffset = 0f;
                    st.TextBlur = 0f;
                    n++;
                }
            }
            return n;
        }

        private static int TextRestore()
        {
            int n = 0;
            for (int i = _textRecs.Count - 1; i >= 0; i--)
            {
                var r = _textRecs[i];
                try
                {
                    if (r.Font != null) r.Style.Font = r.Font;
                    r.Style.TextOutlineAmount = r.Outline; r.Style.TextGlowRadius = r.Glow; r.Style.TextShadowOffset = r.Shadow; r.Style.TextBlur = r.Blur;
                    if (r.Flags != null && _textFlagFields != null)
                        for (int k = 0; k < r.Flags.Length && k < _textFlagFields.Length; k++)
                            if (_textFlagFields[k] != null) _textFlagFields[k].SetValue(r.Style, r.Flags[k]);
                    n++;
                }
                catch (Exception e) { Log.Error("GlobalSkin299.TextRestore", e); }
            }
            _textRecs.Clear();
            return n;
        }

        // ------------------------------------------------------------ (3) nazwane sprite'y i pedzle
        // nasza nazwa (wpis "own" manifestu) -> sprite gry, ktorego ORYGINAL zastepuje ja przy Off / bez grafiki
        private static readonly string[,] NamedMap299 =
        {
            { "Arm299\\btn_primary", "General\\Button\\main_button_done" },
            { "Arm299\\btn_primary_hover", "General\\Button\\main_button_done_hover" },
            { "Arm299\\btn_primary_pressed", "General\\Button\\main_button_done" },
            { "Arm299\\btn_secondary", "General\\Button\\main_button_regular" },
            { "Arm299\\btn_secondary_hover", "General\\Button\\main_button_regular_hover" },
            { "Arm299\\btn_secondary_pressed", "General\\Button\\main_button_regular" },
            { "Arm299\\btn_destructive", "StdAssets\\delete_button_regular" },
            { "Arm299\\btn_destructive_hover", "StdAssets\\delete_button_hovered" },
            { "Arm299\\btn_destructive_pressed", "StdAssets\\delete_button_regular" },
            { "Arm299\\btn_disabled", "General\\Button\\main_button_regular" },
            { "Arm299\\field", "frame_small_9" },
            { "Arm299\\dropdown", "SPGeneral\\SPOptions\\standart_dropdown" },
            { "Arm299\\dropdown_hover", "SPGeneral\\SPOptions\\standart_dropdown_hover" },
            { "Arm299\\check_empty", "StdAssets\\checkbox_empty" },
            { "Arm299\\check_full", "StdAssets\\checkbox_full" },
            { "Arm299\\scroll_handle", "scroll_button_9" },
            { "Arm299\\scroll_handle_hover", "scroll_button_9" },
            { "Arm299\\scroll_medal", "frame_9" },
            { "Arm299\\scroll_bed", "scrollbar_9" },
            { "Arm299\\bubble", "frame_9" },
            { "Arm299\\scroll", "notification_popup_9" },
        };
        // brakujace nazwy uzywane przez mody -> sprite gry (lustro biezacego stanu - z warstwa B, gdy wlaczona)
        private static readonly string[,] AliasMap299 =
        {
            { "SPOptions\\standart_slider_canvas", "SPGeneral\\SPOptions\\standart_slider_canvas" },
            { "SPOptions\\standart_slider_fill", "SPGeneral\\SPOptions\\standart_slider_fill" },
            { "SPOptions\\standart_slider_frame", "SPGeneral\\SPOptions\\standart_slider_frame" },
        };
        private static readonly Dictionary<string, SpriteGeneric> _named299 = new Dictionary<string, SpriteGeneric>(StringComparer.Ordinal);
        private static SpriteData _namedSd299;
        private static bool _namedLogged299;

        /// <summary>Nazwany sprite B (obiekt staly - zmienia sie tylko jego czesc), null gdy jeszcze nie wpisany.</summary>
        internal static Sprite Named299(string name)
        {
            SpriteGeneric s;
            return _named299.TryGetValue(name, out s) ? s : null;
        }

        /// <summary>Co 1 s (i przy kazdym cofnieciu): nazwy Arm299\... i aliasy w SpriteData. on - nasza czesc (gdy grafika wczytana), inaczej
        /// oryginal gry (z zapisu G0 albo obiektu gry). Obiekt SpriteGeneric zostaje ten sam - prefaby i pedzle trzymaja referencje.</summary>
        private static void NamedSync(bool on)
        {
            var sd = UIResourceManager.SpriteData;
            if (sd == null || sd.Sprites == null || !Fields()) return;
            if (!ReferenceEquals(sd, _namedSd299)) { _named299.Clear(); _namedSd299 = sd; _namedBf299 = null; }   // nowe obiekty - pedzle od nowa
            int made = 0;
            for (int i = 0; i < NamedMap299.GetLength(0); i++)
            {
                SpritePart part = null;
                SpriteNinePatchParameters nine = SpriteNinePatchParameters.Empty;
                SpriteGeneric own;
                if (on && _assets != null && _assets.Own.TryGetValue(NamedMap299[i, 0], out own)) { part = own.SpritePart; nine = own.NinePatchParameters; }
                else if (!GameOrig299(sd, NamedMap299[i, 1], out part, out nine)) continue;
                if (NamedPut299(sd, NamedMap299[i, 0], part, nine)) made++;
            }
            for (int i = 0; i < AliasMap299.GetLength(0); i++)
            {
                Sprite g;
                var gg = sd.Sprites.TryGetValue(AliasMap299[i, 1], out g) ? g as SpriteGeneric : null;
                if (gg == null || gg.SpritePart == null) continue;
                SpritePart part = gg.SpritePart;
                var nine = gg.NinePatchParameters;
                if (!on || _assets == null)
                {
                    SpritePart op; SpriteNinePatchParameters on9;
                    if (!GameOrig299(sd, AliasMap299[i, 1], out op, out on9)) continue;
                    part = op; nine = on9;
                }
                if (NamedPut299(sd, AliasMap299[i, 0], part, nine)) made++;
            }
            if (made > 0 && !_namedLogged299)
            {
                _namedLogged299 = true;
                Log.Info(P + "nazwane sprite'y B dla innych paczek i aliasy brakujacych nazw modow: " + _named299.Count + " (Arm299\\..., SPOptions\\standart_slider_*).");
            }
        }

        private static bool GameOrig299(SpriteData sd, string game, out SpritePart part, out SpriteNinePatchParameters nine)
        {
            part = null; nine = SpriteNinePatchParameters.Empty;
            Sprite s;
            var g = sd.Sprites.TryGetValue(game, out s) ? s as SpriteGeneric : null;
            if (g == null || g.SpritePart == null) return false;
            Rec r;
            if (_recs.TryGetValue(game, out r) && ReferenceEquals(r.Sprite, g)) { part = r.OrigPart; nine = r.OrigNine; return part != null; }
            if (IsOurs(g)) return false;   // nasza czesc bez zapisu - nie wskazujemy (moze byc zwolniona)
            part = g.SpritePart; nine = g.NinePatchParameters;
            return true;
        }

        /// <summary>true - obiekt utworzony albo przepiety.</summary>
        private static bool NamedPut299(SpriteData sd, string name, SpritePart part, SpriteNinePatchParameters nine)
        {
            SpriteGeneric s;
            if (!_named299.TryGetValue(name, out s))
            {
                Sprite cur;
                if (sd.Sprites.TryGetValue(name, out cur) && cur != null)
                {
                    s = cur as SpriteGeneric;
                    // nazwa aliasu zajeta w SpriteData (inny mod ja zdefiniowal) - zostaje jego wersja; nazwy Arm299\ sa nasze
                    if (s == null || !name.StartsWith("Arm299\\", StringComparison.Ordinal))
                    {
                        if (_skipLogged.Add("named:" + name)) Log.Info(P + "nazwa " + name + " juz jest w SpriteData (inny mod) - zostaje jego.");
                        return false;
                    }
                }
                if (s == null)
                {
                    s = new SpriteGeneric(name, part, in nine);
                    sd.Sprites[name] = s;
                    _named299[name] = s;
                    return true;
                }
                _named299[name] = s;
            }
            if (ReferenceEquals(s.SpritePart, part) && SameNine(s.NinePatchParameters, nine)) return false;
            Put(s, part, nine);
            return true;
        }

        // nazwane pedzle - tworzone raz na BrushFactory (zostaja przy Off: ich sprite'y wskazuja wtedy oryginal gry)
        private static BrushFactory _namedBf299;
        private static System.Reflection.FieldInfo _brushesField299;
        private static readonly HashSet<Brush> _ourBrushes299 = new HashSet<Brush>();
        private static readonly Color BtnInk299 = Color.ConvertStringToColor("#EAD6A2FF");
        private static readonly Color BtnInkHover299 = Color.ConvertStringToColor("#F6E8C2FF");
        private static readonly Color BtnInkOff299 = Color.ConvertStringToColor("#9A8A6AFF");   // na skorze ok. #2a2018 kontrast > 4:1

        private static void NamedBrushes299(BrushFactory bf)
        {
            if (bf == null) return;
            if (Named299("Arm299\\btn_primary") == null) return;   // sprite'y jeszcze nie wpisane
            if (_brushesField299 == null) _brushesField299 = AccessTools.Field(typeof(BrushFactory), "_brushes");
            var dict = _brushesField299 != null ? _brushesField299.GetValue(bf) as Dictionary<string, Brush> : null;
            if (dict == null)
            {
                if (!ReferenceEquals(bf, _namedBf299)) Log.Info(P + "brak BrushFactory._brushes (inna wersja gry) - pedzle Arm299.* niedostepne.");
                _namedBf299 = bf;
                return;
            }
            // 299r4b (recenzja pkt 2): sprawdzane co 1 s - ten sam BrushFactory po wyczyszczeniu _brushes (Refresh/przeladowanie) dostaje pedzle od nowa
            Brush have;
            if (ReferenceEquals(bf, _namedBf299) && dict.TryGetValue("Arm299.Button.Primary", out have) && have != null) return;
            if (ReferenceEquals(bf, _namedBf299)) Log.Info(P + "pedzle Arm299.* zniknely z BrushFactory - wpisywane ponownie.");
            _namedBf299 = bf;
            int n = 0;
            Brush snd = SafeBrush(bf, "Popup.Done.Button.NineGrid") ?? SafeBrush(bf, "ButtonBrush1");
            n += AddBrush299(dict, Plate299("Arm299.Button.Primary", "btn_primary", snd));
            n += AddBrush299(dict, Plate299("Arm299.Button.Secondary", "btn_secondary", snd));
            n += AddBrush299(dict, Plate299("Arm299.Button.Destructive", "btn_destructive", snd));
            n += AddBrush299(dict, Simple299("Arm299.Button.Disabled", "Arm299\\btn_disabled", null));
            n += AddBrush299(dict, Simple299("Arm299.Field", "Arm299\\field", null));
            n += AddBrush299(dict, Simple299("Arm299.Dropdown", "Arm299\\dropdown", "Arm299\\dropdown_hover"));
            n += AddBrush299(dict, Simple299("Arm299.Checkbox.Empty", "Arm299\\check_empty", null));
            n += AddBrush299(dict, Simple299("Arm299.Checkbox.Full", "Arm299\\check_full", null));
            n += AddBrush299(dict, Simple299("Arm299.Scrollbar.Handle", "Arm299\\scroll_handle", "Arm299\\scroll_handle_hover"));
            n += AddBrush299(dict, Simple299("Arm299.Scrollbar.Bed", "Arm299\\scroll_bed", null));
            n += AddBrush299(dict, Simple299("Arm299.Bubble", "Arm299\\bubble", null));
            n += AddBrush299(dict, Simple299("Arm299.Scroll", "Arm299\\scroll", null));
            n += AddBrush299(dict, ButtonText299());
            // 299r5 (R4-11, R4-14): przelacznik pola wyboru (ButtonWidget ButtonType=Toggle: Default puste, Selected z ptaszkiem) i medalion zwoju
            n += AddBrush299(dict, Toggle299("Arm299.Checkbox", "Arm299\\check_empty", "Arm299\\check_full"));
            n += AddBrush299(dict, Simple299("Arm299.Scroll.Medal", "Arm299\\scroll_medal", null));
            Log.Info(P + "pedzle Arm299.* dla innych paczek: " + n + " (Button.Primary/Secondary/Destructive/Disabled, Button.Text, Field, Dropdown, Checkbox.Empty/Full,"
                     + " Scrollbar.Handle/Bed, Bubble, Scroll; 299r5: Checkbox (przelacznik), Scroll.Medal).");
        }

        private static int AddBrush299(Dictionary<string, Brush> dict, Brush b)
        {
            if (b == null) return 0;
            Brush cur;
            if (dict.TryGetValue(b.Name, out cur) && cur != null && !_ourBrushes299.Contains(cur))
            {
                // nazwa juz zdefiniowana w XML (inny mod / nasz prefab) - zostaje jej wersja
                if (_skipLogged.Add("brush:" + b.Name)) Log.Info(P + "pedzel " + b.Name + " juz istnieje - zostaje.");
                return 0;
            }
            if (cur != null) _ourBrushes299.Remove(cur);
            dict[b.Name] = b;
            _ourBrushes299.Add(b);
            return 1;
        }

        private static Style Style299(Brush b, string name, Sprite sprite)
        {
            var s = b.GetStyle(name);
            if (s == null)
            {
                s = new Style(b.Layers);
                s.DefaultStyle = b.DefaultStyle;
                s.FillFrom(b.DefaultStyle);
                s.Name = name;
                b.AddStyle(s);
            }
            var l = s.GetLayer("Default");
            if (l != null && sprite != null) l.Sprite = sprite;
            return s;
        }

        private static Brush Plate299(string name, string key, Brush snd)
        {
            var b = new Brush { Name = name };
            b.DefaultLayer.Sprite = Named299("Arm299\\" + key);
            Style299(b, "Hovered", Named299("Arm299\\" + key + "_hover"));
            Style299(b, "Pressed", Named299("Arm299\\" + key + "_pressed"));
            Style299(b, "Selected", Named299("Arm299\\" + key + "_hover"));
            Style299(b, "Disabled", Named299("Arm299\\btn_disabled"));
            try { if (snd != null) b.SoundProperties.FillFrom(snd.SoundProperties); } catch { }
            return b;
        }

        private static Brush Simple299(string name, string sprite, string hover)
        {
            var b = new Brush { Name = name };
            b.DefaultLayer.Sprite = Named299(sprite);
            if (hover != null) Style299(b, "Hovered", Named299(hover));
            return b;
        }

        /// <summary>299r5: pedzel przelacznika - Default/Hovered/Pressed/Disabled puste pole, Selected z ptaszkiem.</summary>
        private static Brush Toggle299(string name, string off, string on)
        {
            var b = new Brush { Name = name };
            b.DefaultLayer.Sprite = Named299(off);
            var l = Style299(b, "Hovered", Named299(off)).GetLayer("Default"); if (l != null) l.ColorFactor = 1.15f;
            l = Style299(b, "Pressed", Named299(off)).GetLayer("Default"); if (l != null) l.ColorFactor = 0.9f;
            Style299(b, "Selected", Named299(on));
            l = Style299(b, "Disabled", Named299(off)).GetLayer("Default"); if (l != null) l.ColorFactor = 0.6f;
            return b;
        }

        private static Brush ButtonText299()
        {
            var b = new Brush { Name = "Arm299.Button.Text" };
            TaleWorlds.TwoDimension.Font serif = null;
            try { serif = UIResourceManager.FontFactory != null ? UIResourceManager.FontFactory.GetFont(ButtonFont299) : null; } catch { }
            var d = b.DefaultStyle;
            if (serif != null) d.Font = serif;
            d.FontSize = 24;
            d.FontColor = BtnInk299;
            d.TextOutlineAmount = 0f; d.TextGlowRadius = 0f; d.TextShadowOffset = 0f; d.TextBlur = 0f;
            Style299(b, "Hovered", null).FontColor = BtnInkHover299;
            Style299(b, "Pressed", null).FontColor = BtnInk299;
            Style299(b, "Selected", null).FontColor = BtnInkHover299;
            Style299(b, "Disabled", null).FontColor = BtnInkOff299;
            return b;
        }

        // ------------------------------------------------------------ (4) R3-9: menu Esc misji z pusta lista
        private static bool _escTried299;
        private static System.Reflection.FieldInfo _escData299;
        private static bool _escLogged299;

        private static void EscPatch299()
        {
            if (_escTried299) return;
            _escTried299 = true;
            try
            {
                var t = AccessTools.TypeByName("TaleWorlds.MountAndBlade.GauntletUI.Mission.MissionGauntletEscapeMenuBase");
                var m = t != null ? AccessTools.Method(t, "OnEscapeMenuToggled", new[] { typeof(bool) }) : null;
                _escData299 = t != null ? AccessTools.Field(t, "DataSource") : null;
                if (m == null || _escData299 == null) { Log.Info(P + "menu Esc misji: brak OnEscapeMenuToggled/DataSource (inna wersja gry) - bez poprawki listy."); return; }
                new Harmony("com.jeff.armoury.g299esc").Patch(m, prefix: new HarmonyMethod(typeof(GlobalSkin299), nameof(EscPre299)));
                Log.Info(P + "menu Esc misji: lista pozycji uzupelniana przy otwarciu bez OnEscape (R3-9).");
            }
            catch (Exception e) { Log.Error("GlobalSkin299.EscPatch299", e); }
        }

        private static void EscPre299(object __instance, bool isOpened)
        {
            if (!isOpened || __instance == null) return;
            try
            {
                var vm = _escData299.GetValue(__instance);
                if (vm == null) return;
                var items = AccessTools.Property(vm.GetType(), "MenuItems")?.GetValue(vm) as System.Collections.ICollection;
                if (items != null && items.Count > 0) return;
                var get = AccessTools.Method(__instance.GetType(), "GetEscapeMenuItems");
                var list = get != null ? get.Invoke(__instance, null) : null;
                if (list == null) return;
                var refresh = AccessTools.Method(vm.GetType(), "RefreshItems");
                if (refresh == null) return;
                refresh.Invoke(vm, new[] { list });
                if (!_escLogged299)
                {
                    _escLogged299 = true;
                    Log.Info(P + "menu Esc misji otwarte bez OnEscape - lista pozycji uzupelniona (" + ((list as System.Collections.ICollection)?.Count ?? -1) + ").");
                }
            }
            catch (Exception e) { if (!_escLogged299) { _escLogged299 = true; Log.Error("GlobalSkin299.EscPre299", e); } }
        }

        /// <summary>299r2: kolor wyraznie barwny (zielony, oliwkowy, pomaranczowy, czerwony) - nie szarosc ani biel.</summary>
        private static bool Chromatic(Color c)
        {
            float mx = Math.Max(c.Red, Math.Max(c.Green, c.Blue)), mn = Math.Min(c.Red, Math.Min(c.Green, c.Blue));
            return mx > 0.05f && (mx - mn) / mx > 0.18f;
        }

        private static Color White(Color c) { return new Color(1f, 1f, 1f, c.Alpha); }

        private static bool NeedsWhite(float hue, Color c) { return Math.Abs(hue) > 0.01f || Chromatic(c); }

        /// <summary>299r2b: przyciski, ktorych barwa niesie znaczenie (niszczacy, anuluj, pole wyboru) - barwy ROT nie ruszamy.</summary>
        private static bool Semantic(string name)
        {
            if (name == null) return true;
            string n = name.ToLowerInvariant();
            return n.Contains("delete") || n.Contains("cancel") || n.Contains("checkbox") || n.Contains("check_box") || n.Contains("remove")
                   || n.Contains("toggle");
        }

        private static string StyleName(Brush b, StyleLayer sl)
        {
            foreach (var st in b.Styles)
                if (st != null && ReferenceEquals(st.GetLayer(sl.Name), sl)) return st.Name;
            return null;
        }

        private static bool Ink(BrushFactory bf, string name, Color c)
        {
            Brush b;
            try { b = bf.GetBrush(name); } catch { return false; }
            if (b == null || b.Name != name || b.DefaultStyle == null) return false;   // GetBrush daje DefaultBrush przy braku nazwy
            var st = b.DefaultStyle;
            var old = st.FontColor;
            float lum = 0.299f * old.Red + 0.587f * old.Green + 0.114f * old.Blue;
            if (lum < 0.45f) return false;   // ciemny tekst - tlo jasne, ktorego G0 nie zmienia; zostaje
            _inkRecs.Add(new InkRec { Style = st, Color = old });
            st.FontColor = new Color(c.Red, c.Green, c.Blue, old.Alpha);
            return true;
        }

        internal static void InkRestore(string why, bool quiet = false)
        {
            // 299r4b (recenzja pkt 6): poprawka menu Esc (R3-9) takze gdy warstwa padla przed pierwszym InkSync (potkniecia -> InkRestore)
            if (!quiet) EscPatch299();
            // 299r4: nazwane sprite'y na oryginal gry (potkniecia, wyjscie - grafika zaraz zwalniana)
            if (!quiet) { try { NamedSync(false); } catch (Exception e) { Log.Error("GlobalSkin299.NamedSync (cofanie)", e); } }
            if (_layerRecs.Count == 0 && _inkRecs.Count == 0 && _fixRecs.Count == 0 && _addedStyles.Count == 0 && _textRecs.Count == 0) return;
            bool sameFactory = ReferenceEquals(UIResourceManager.BrushFactory, _inkFactory);
            int n = 0;
            if (sameFactory)
            {
                // 299r4: odwrotna kolejnosc nakladania - najpierw poprawki (nakladane po tonach warstw), potem tony; inaczej poprawka tej samej
                // warstwy (FaceGen.Card Selected) przywracalaby wartosc juz zmieniona przez tony
                n += FixRestore();
                n += TextRestore();
                for (int i = _layerRecs.Count - 1; i >= 0; i--)
                {
                    var r = _layerRecs[i];
                    try
                    {
                        r.Layer.SaturationFactor = r.Sat;
                        r.Layer.ValueFactor = r.Val;
                        r.Layer.HueFactor = r.Hue;
                        r.Layer.Color = r.Col;
                        foreach (var sr in r.Styles)
                        {
                            sr.Layer.SaturationFactor = sr.Sat; sr.Layer.ValueFactor = sr.Val; sr.Layer.HueFactor = sr.Hue; sr.Layer.Color = sr.Col;
                            SetFlags(sr.Layer, sr.Flags);
                        }
                        n++;
                    }
                    catch (Exception e) { Log.Error("GlobalSkin299.InkRestore", e); }
                }
                for (int i = _inkRecs.Count - 1; i >= 0; i--)
                {
                    try { _inkRecs[i].Style.FontColor = _inkRecs[i].Color; n++; } catch (Exception e) { Log.Error("GlobalSkin299.InkRestore kolor", e); }
                }
            }
            _layerRecs.Clear(); _inkRecs.Clear(); _fixRecs.Clear(); _addedStyles.Clear(); _textRecs.Clear();
            _inkFactory = null; _inkGen = -1;
            if (!quiet) Log.Info(P + "pedzle przywrocone (" + n + " zmian, " + why + ").");
        }
    }
}
