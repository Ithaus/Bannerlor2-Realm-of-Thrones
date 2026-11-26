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
            internal float Sat, Val;
            internal List<KeyValuePair<StyleLayer, Vec2>> Styles;   // X = nasycenie, Y = jasnosc stylu sprzed zmiany
        }

        private sealed class InkRec { internal Style Style; internal Color Color; }

        private static BrushFactory _inkFactory;
        private static int _inkCount;                      // liczba podmienionych sprite'ow G0 przy ostatnim nalozeniu (zmiana fal = od nowa)
        private static readonly List<LayerRec> _layerRecs = new List<LayerRec>();
        private static readonly List<InkRec> _inkRecs = new List<InkRec>();

        // tytuly -> jasny mosiadz, napisy przyciskow -> kosc sloniowa (projekt-291 pkt 5: na skorze jasne #ead6a2)
        private static readonly string[] TitleBrushes =
        {
            "Popup.Title.Text", "Recruitment.Popup.Title.Text", "Recruitment.Popup.Title.Text.ROT", "Kingdom.DecisionTitleBig.Text",
            "Kingdom.DecisionTitleMedium.Text", "Stage.Title.Text", "Clan.LeftPanel.Header.Text", "Kingdom.TitleMedium.Text", "Kingdom.TitleSmall.Text",
            "MCM.Title.Text", "GameTip.Title.Text", "Tooltip.Title.Text", "Encyclopedia.Title.Text", "Encyclopedia.SubPage.Title.Text",
            "Clan.TitleMedium.Text", "Popup.Header.Text", "SPOptions.Title.Text",
        };
        private static readonly string[] ButtonBrushes =
        {
            "Popup.Button.Text", "OverlayPopup.ButtonText", "OverlayPopup.ButtonText.ROT", "Kingdom.GeneralButtons.Text", "Clan.TabControl.Text",
        };
        private static readonly Color TitleColor = Color.ConvertStringToColor("#E8CF8AFF");
        private static readonly Color ButtonColor = Color.ConvertStringToColor("#EAD6A2FF");

        private static void InkSync(bool on)
        {
            var bf = UIResourceManager.BrushFactory;
            if (!on || bf == null || _assets == null || _recs.Count == 0)
            {
                if (_layerRecs.Count > 0 || _inkRecs.Count > 0) InkRestore(on ? "brak warstwy G0" : "Off");
                return;
            }
            if (ReferenceEquals(bf, _inkFactory) && _inkCount == _recs.Count) return;
            if (!ReferenceEquals(bf, _inkFactory) && _inkFactory != null)
            {
                // nowy BrushFactory (Refresh) - stare pedzle nieuzywane, zapis zapominamy
                _layerRecs.Clear(); _inkRecs.Clear();
                Log.Info(P + "BrushFactory przeladowany - tony i kolory nakladane od nowa.");
            }
            else if (_layerRecs.Count > 0 || _inkRecs.Count > 0) InkRestore("zmiana fal", true);
            _inkFactory = bf;
            _inkCount = _recs.Count;
            var ours = new HashSet<Sprite>();
            foreach (var r in _recs.Values) ours.Add(r.Sprite);
            int layers = 0, styles = 0, inks = 0;
            foreach (var b in bf.Brushes)
            {
                if (b == null) continue;
                foreach (var L in b.Layers)
                {
                    if (L == null) continue;
                    bool hit = L.Sprite != null && ours.Contains(L.Sprite);
                    List<StyleLayer> sls = null;
                    foreach (var st in b.Styles)
                    {
                        var sl = st != null ? st.GetLayer(L.Name) : null;
                        if (sl == null) continue;
                        if (sls == null) sls = new List<StyleLayer>();
                        sls.Add(sl);
                        if (!hit && sl.Sprite != null && ours.Contains(sl.Sprite)) hit = true;
                    }
                    if (!hit) continue;
                    float sat = L.SaturationFactor, val = L.ValueFactor;
                    if (sat >= 0f && val >= 0f) continue;
                    float dSat = sat < 0f ? -sat : 0f, dVal = val < 0f ? -val : 0f;
                    var rec = new LayerRec { Layer = L, Sat = sat, Val = val, Styles = new List<KeyValuePair<StyleLayer, Vec2>>() };
                    if (sls != null)
                        foreach (var sl in sls) rec.Styles.Add(new KeyValuePair<StyleLayer, Vec2>(sl, new Vec2(sl.SaturationFactor, sl.ValueFactor)));
                    L.SaturationFactor = sat + dSat;
                    L.ValueFactor = val + dVal;
                    if (sls != null)
                        for (int i = 0; i < sls.Count; i++)
                        {
                            var sl = sls[i];
                            var old = rec.Styles[i].Value;
                            string sn = StyleName(b, sl);
                            if (sn != null && sn.IndexOf("Disabled", StringComparison.OrdinalIgnoreCase) >= 0) { sl.SaturationFactor = old.X; sl.ValueFactor = old.Y; continue; }
                            sl.SaturationFactor = Math.Min(100f, old.X + dSat);
                            sl.ValueFactor = Math.Min(100f, old.Y + dVal);
                            styles++;
                        }
                    _layerRecs.Add(rec);
                    layers++;
                }
            }
            foreach (var n in TitleBrushes) if (Ink(bf, n, TitleColor)) inks++;
            foreach (var n in ButtonBrushes) if (Ink(bf, n, ButtonColor)) inks++;
            Log.Info(P + "pedzle: " + layers + " warstw z sprite'ami B bez gaszenia (nasycenie/jasnosc ROT; " + styles + " stanow przesunietych), "
                     + inks + " kolorow tytulow/przyciskow (G1).");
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
            if (_layerRecs.Count == 0 && _inkRecs.Count == 0) return;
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
                        foreach (var kv in r.Styles) { kv.Key.SaturationFactor = kv.Value.X; kv.Key.ValueFactor = kv.Value.Y; }
                        n++;
                    }
                    catch (Exception e) { Log.Error("GlobalSkin299.InkRestore", e); }
                }
                for (int i = _inkRecs.Count - 1; i >= 0; i--)
                {
                    try { _inkRecs[i].Style.FontColor = _inkRecs[i].Color; n++; } catch (Exception e) { Log.Error("GlobalSkin299.InkRestore kolor", e); }
                }
            }
            _layerRecs.Clear(); _inkRecs.Clear();
            _inkFactory = null; _inkCount = 0;
            if (!quiet) Log.Info(P + "pedzle przywrocone (" + n + " zmian, " + why + ").");
        }
    }
}
