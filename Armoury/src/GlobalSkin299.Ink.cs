using System;
using System.Collections.Generic;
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
        };
        private static readonly Color TitleColor = Color.ConvertStringToColor("#F2E2B6FF");
        private static readonly Color ButtonColor = Color.ConvertStringToColor("#EAD6A2FF");

        private static void InkSync(bool on)
        {
            var bf = UIResourceManager.BrushFactory;
            if (!on || bf == null || _assets == null || _recs.Count == 0)
            {
                if (_layerRecs.Count > 0 || _inkRecs.Count > 0 || _fixRecs.Count > 0 || _addedStyles.Count > 0) InkRestore(on ? "brak warstwy G0" : "Off");
                return;
            }
            if (ReferenceEquals(bf, _inkFactory) && _inkGen == _recsGen) return;
            if (!ReferenceEquals(bf, _inkFactory) && _inkFactory != null)
            {
                // nowy BrushFactory (Refresh) - stare pedzle nieuzywane, zapis zapominamy
                _layerRecs.Clear(); _inkRecs.Clear(); _fixRecs.Clear(); _addedStyles.Clear();
                Log.Info(P + "BrushFactory przeladowany - tony i kolory nakladane od nowa.");
            }
            else if (_layerRecs.Count > 0 || _inkRecs.Count > 0 || _fixRecs.Count > 0 || _addedStyles.Count > 0) InkRestore("zmiana fal", true);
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
                     + " (sprite'y B w miejsce wykluczonych z nazwy bez nakladki kamienia, MCM: wybrany mod na pergaminie z ciemnym napisem, zwoj powiadomien bez przyciemnienia).");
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
            internal Color Col;
            internal BrushOverlayMethod Overlay;
            internal bool[] Flags;
        }

        // 299r3b (recenzja pkt 6): style dodane do pedzli (MCM.Item.Name "Selected") - przy cofaniu usuwane
        private sealed class AddedStyle { internal Brush Brush; internal string Name; }
        private static readonly List<AddedStyle> _addedStyles = new List<AddedStyle>();
        private static readonly Color McmSelInk = Color.ConvertStringToColor("#2A1A0CFF");

        private static readonly List<FixRec> _fixRecs = new List<FixRec>();
        private static readonly string[] FixFlagNames = { "_isSpriteChanged", "_isColorFactorChanged", "_isSaturationFactorChanged", "_isOverlayMethodChanged", "_isColorChanged" };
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
                        _fixRecs.Add(new FixRec { Layer = L, Sprite = L.Sprite, ColorFactor = L.ColorFactor, Sat = L.SaturationFactor, Col = L.Color, Overlay = L.OverlayMethod });
                        L.Sprite = to;
                        // 299r3b (recenzja pkt 1): Collapsible.ButtonBrush ma OverlayMethod CoverWithTexture + stone_texture_continuous -
                        // bez wylaczenia kamien zostaje na naszej plycie B
                        L.OverlayMethod = BrushOverlayMethod.None;
                        n++;
                    }
                    if (scroll && b.Name == "GameNotification" && L.Sprite != null && L.Sprite.Name == "notification_popup_9")
                    {
                        _fixRecs.Add(new FixRec { Layer = L, Sprite = L.Sprite, ColorFactor = L.ColorFactor, Sat = L.SaturationFactor, Col = L.Color, Overlay = L.OverlayMethod });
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
                        _fixRecs.Add(new FixRec { Style = sl, Sprite = sl.Sprite, ColorFactor = sl.ColorFactor, Sat = sl.SaturationFactor, Col = sl.Color, Overlay = sl.OverlayMethod, Flags = FixFlags(sl) });
                        sl.Sprite = to;
                        if (sl.OverlayMethod != BrushOverlayMethod.None) sl.OverlayMethod = BrushOverlayMethod.None;   // styl z wlasna nakladka kamienia
                        n++;
                    }
                }
            }
            if (_recs.ContainsKey("mcm_entry_selected")) n += FixMcm(bf);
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
                    _fixRecs.Add(new FixRec { Style = sl, Sprite = sl.Sprite, ColorFactor = sl.ColorFactor, Sat = sl.SaturationFactor, Col = sl.Color, Overlay = sl.OverlayMethod, Flags = FixFlags(sl) });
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
                        r.Layer.Color = r.Col;
                    }
                    else if (r.Style != null)
                    {
                        // wartosci sprzed zmiany (settery stawiaja flagi nadpisania - przywracane nizej)
                        r.Style.Sprite = r.Sprite; r.Style.ColorFactor = r.ColorFactor; r.Style.Color = r.Col; r.Style.OverlayMethod = r.Overlay;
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
            if (_layerRecs.Count == 0 && _inkRecs.Count == 0 && _fixRecs.Count == 0 && _addedStyles.Count == 0) return;
            bool sameFactory = ReferenceEquals(UIResourceManager.BrushFactory, _inkFactory);
            int n = 0;
            if (sameFactory)
            {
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
                n += FixRestore();
            }
            _layerRecs.Clear(); _inkRecs.Clear(); _fixRecs.Clear(); _addedStyles.Clear();
            _inkFactory = null; _inkGen = -1;
            if (!quiet) Log.Info(P + "pedzle przywrocone (" + n + " zmian, " + why + ").");
        }
    }
}
