using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;
using EngineTex = TaleWorlds.Engine.Texture;
using UiTex = TaleWorlds.TwoDimension.Texture;

namespace Armoury
{
    /// <summary>
    /// 623c: sprite z wycinka tekstury (atlas stylu albo panel) - jak SpriteGeneric gry (UV z prostokata), bez 9-slice (tlo panelu sklada MapBarSkin623 z trzech
    /// wycinkow: lewy rog, srodek rozciagany, prawy rog - rysowanie StretchToFit jest pewne, a rozbior 9-slice silnika liczy brzegi od rozmiaru calej tekstury).
    /// Width/Height dowolne - przy podmianie warstwy pedzla dostaje rozmiar ORYGINALU (IconOffsetButtonWidget co klatke bierze rozmiar przycisku z warstwy).
    /// </summary>
    internal sealed class ArmAtlasSprite623 : Sprite
    {
        private readonly UiTex _texture;
        private readonly Vec2 _min, _max;

        public ArmAtlasSprite623(string name, UiTex texture, int width, int height, Vec2 min, Vec2 max) : base(name, width, height, SpriteNinePatchParameters.Empty)
        {
            _texture = texture; _min = min; _max = max;
        }

        public override UiTex Texture { get { return _texture; } }
        public override Vec2 GetMinUvs() { return _min; }
        public override Vec2 GetMaxUvs() { return _max; }

        internal ArmAtlasSprite623 Resized(int w, int h) { return new ArmAtlasSprite623(Name, _texture, Math.Max(1, w), Math.Max(1, h), _min, _max); }
    }

    /// <summary>
    /// 623c: obrazki jednego stylu paska mapy z Modules\Armoury\Images\Pasek623\&lt;n_styl&gt; (generator tools/pasek623/rysuj_pasek623.py, krok 623b): atlas.png
    /// (ikony, przyciski, tarcza) + panel_left/centre/right.png + manifest.json (prostokaty w atlasie, rozmiar w grze, marginesy, kolory stylu). Wlasny magazyn,
    /// NIE StoryPictures.Acquire (tam w pamieci zostaje jeden obrazek - karta zwolnilaby tekstury paska). W pamieci tylko styl wlaczony; poprzedni zwalniany
    /// z opoznieniem (MapBarSkin623.ReleaseOld). Walidacja bajtow przed dekoderem natywnym - StoryPictures.Validate (dysk C zeruje pliki).
    /// </summary>
    internal sealed class BarSkinAssets623
    {
        // 299r1 (decyzja Jeffa): rodzina B = 6..9 - 6 C1 pergamin w zelazie (domyslny), 7 B4 obsydian, 8 B2 czarny dab, 9 dawny styl 6 (skora i czarne zelazo)
        internal static readonly string[] Folders = { "", "1_parchment", "2_oak", "3_stone", "4_leather", "5_iron", "6_parchment_iron", "7_obsidian", "8_black_oak", "9_leather_iron" };
        internal static readonly string[] Names = { "Off", "Heraldic parchment", "Oak and iron", "Castle stone", "Leather and brass", "Black iron and gold",
                                                    "C1 Parchment in iron (B)", "B4 Dragonstone obsidian (B)", "B2 Black oak and iron (B)", "Leather and black iron (B)" };
        /// <summary>623m: ozdobniki stylu 1 (klucz MapBarOrnaments623).</summary>
        internal static readonly string[] OrnNames = { "brak", "sam sznur", "arras w tle i sznur", "arras w tle, sznur i choragwie" };
        // 623m: pliki paneli stylu 1 wedlug ozdobnikow (orn/ obok atlasu): 0 bez arrasu i bez sznura, 1 bez arrasu ze sznurem, 2-3 panel_*.png (arras + sznur)
        private static readonly string[] OrnPanelSuffix = { "_bare", "_plain", null, null };

        internal int Style;
        internal int Orn;                                 // 623m: ozdobniki (styl 2-5: 0)
        internal string PanelNote = "";                   // 623m: brak pliku paneli ozdobnikow - panel podstawowy (do logu)
        internal Sprite PenL, PenR;                       // 623m: choragwie (styl 1, ozdobniki 3), null - bez choragwi
        internal float PenW = 120f, PenH = 62.5f, PenLX = 8f, PenRX = -8f, PenY = 7f;   // 623m: rozmiar i polozenie z orn/orn.json (jednostki gry)
        internal readonly Dictionary<string, ArmAtlasSprite623> S = new Dictionary<string, ArmAtlasSprite623>(StringComparer.Ordinal);
        internal readonly HashSet<Sprite> Mine = new HashSet<Sprite>();
        private readonly List<EngineTex> _engine = new List<EngineTex>();
        private readonly List<UiTex> _ui = new List<UiTex>();
        internal Color Text = Color.White, Warning = Color.White, Launch = Color.White, LaunchOff = Color.White, Icon = Color.White;
        internal Sprite[] Left, Centre, Right;            // trzy wycinki: lewy rog, srodek, prawy rog
        internal Sprite[] LeftPlain;                      // 624: lewy panel "sam sznur" (styl 1, ozdobniki 2-3) - tlo nawigacji na ekranach pelnoekranowych
        internal float LeftPlainL, LeftPlainR;
        internal float LeftL, LeftR, CentreL, CentreR, RightL, RightR;   // szerokosc rogow w jednostkach gry
        internal string Note = "";
        private static int _seq;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal ArmAtlasSprite623 Get(string name)
        {
            ArmAtlasSprite623 s;
            return name != null && S.TryGetValue(name, out s) ? s : null;
        }

        /// <summary>Sprite o zadanym rozmiarze (warstwa pedzla z rozmiarem oryginalu) - zapamietany w Mine (do rozpoznania przy przywracaniu).</summary>
        internal Sprite Sized(string name, int w, int h)
        {
            var s = Get(name);
            if (s == null) return null;
            if (s.Width == w && s.Height == h) return s;
            string key = name + "@" + w + "x" + h;
            ArmAtlasSprite623 r;
            if (!S.TryGetValue(key, out r)) { r = s.Resized(w, h); S[key] = r; Mine.Add(r); }
            return r;
        }

        /// <summary>null + powod w why, gdy styl nieczytelny (brak katalogu, zly plik) - pasek zostaje jak w grze.</summary>
        internal static BarSkinAssets623 Load(int style, int orn, out string why)
        {
            why = null;
            if (style < 1 || style >= Folders.Length) { why = "styl " + style + " poza 1.." + (Folders.Length - 1); return null; }
            if (style != 1) orn = 0;
            else if (orn < 0 || orn > 3) orn = 2;
            string dir = StoryPictures.Dir(Path.Combine("Pasek623", Folders[style]));
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { why = "brak katalogu " + dir; return null; }
            var a = new BarSkinAssets623 { Style = style, Orn = orn };
            try
            {
                string mf = Path.Combine(dir, "manifest.json");
                if (!File.Exists(mf)) { why = "brak manifest.json w " + dir; return null; }
                var root = MiniJson623.Parse(File.ReadAllText(mf, Encoding.UTF8)) as Dictionary<string, object>;
                var images = root != null ? MiniJson623.Obj(root, "images") : null;
                var atlasInfo = root != null ? MiniJson623.Obj(root, "atlas") : null;
                if (images == null || atlasInfo == null) { why = "manifest.json bez 'images' albo 'atlas'"; return null; }
                var cols = MiniJson623.Obj(root, "colours");
                a.Text = Col(cols, "text", Color.White);
                a.Warning = Col(cols, "warning", Color.White);
                a.Launch = Col(cols, "launch_text", a.Text);
                a.LaunchOff = Col(cols, "launch_text_disabled", new Color(a.Launch.Red, a.Launch.Green, a.Launch.Blue, 0.5f));   // 623d: jasny napis wylaczonego przycisku (styl 2-4)
                a.Icon = Col(cols, "icon", a.Text);

                int aw, ah;
                UiTex atlas = LoadTex(a, Path.Combine(dir, MiniJson623.Str(atlasInfo, "file") ?? "atlas.png"), out aw, out ah, out why);
                if (atlas == null) { a.Release(); return null; }
                int n = 0;
                foreach (var kv in images)
                {
                    var img = kv.Value as Dictionary<string, object>;
                    var r = img != null ? MiniJson623.Obj(img, "atlas") : null;
                    if (r == null) continue;
                    double x = MiniJson623.Num(r, "x"), y = MiniJson623.Num(r, "y"), w = MiniJson623.Num(r, "w"), h = MiniJson623.Num(r, "h");
                    int gw = (int)Math.Round(MiniJson623.Num(img, "game_w", w / 2)), gh = (int)Math.Round(MiniJson623.Num(img, "game_h", h / 2));
                    // pol piksela do srodka - filtrowanie nie bierze sasiada z atlasu
                    var min = new Vec2((float)((x + 0.5) / aw), (float)((y + 0.5) / ah));
                    var max = new Vec2((float)((x + w - 0.5) / aw), (float)((y + h - 0.5) / ah));
                    var s = new ArmAtlasSprite623("arm623_" + kv.Key, atlas, gw, gh, min, max);
                    a.S[kv.Key] = s; a.Mine.Add(s); n++;
                }
                string suf = style == 1 ? OrnPanelSuffix[orn] : null;
                a.Left = Panel(a, dir, images, "panel_left", suf, out a.LeftL, out a.LeftR, out why);
                if (a.Left == null) { a.Release(); return null; }
                a.Centre = Panel(a, dir, images, "panel_centre", suf, out a.CentreL, out a.CentreR, out why);
                if (a.Centre == null) { a.Release(); return null; }
                a.Right = Panel(a, dir, images, "panel_right", suf, out a.RightL, out a.RightR, out why);
                if (a.Right == null) { a.Release(); return null; }
                if (style == 1 && orn == 3) Pennants(a, dir);
                if (style == 1 && orn >= 2)
                {
                    // 624 (plan pkt 0.4): na ekranach pelnoekranowych pasek jest "stopka ksiegi" - sam sznur, bez arrasu (arras jest u gory ekranu);
                    // wariant wczytany od razu (bez przeladowania stylu przy kazdym wejsciu na ekran); brak pliku - zwykly panel (dopisek w PanelNote)
                    string w624;
                    a.LeftPlain = Panel(a, dir, images, "panel_left", OrnPanelSuffix[1], out a.LeftPlainL, out a.LeftPlainR, out w624);
                }
                a.Note = Folders[style] + ": atlas " + aw + "x" + ah + ", " + n + " obrazkow + 3 panele"
                         + (style == 1 ? " (ozdobniki: " + OrnNames[orn] + (a.PanelNote.Length > 0 ? ", " + a.PanelNote : "")
                                         + (orn == 3 ? (a.PenL != null ? ", choragwie " + a.PenW.ToString("0.#", Inv) + "x" + a.PenH.ToString("0.#", Inv) : ", choragwie BRAK") : "") + ")" : "");
                return a;
            }
            catch (Exception e)
            {
                why = "blad " + e.GetType().Name + ": " + e.Message;
                a.Release();
                return null;
            }
        }

        internal static Color Col(Dictionary<string, object> cols, string key, Color def)
        {
            string v = cols != null ? MiniJson623.Str(cols, key) : null;
            if (string.IsNullOrEmpty(v) || v[0] != '#') return def;
            try { return Color.ConvertStringToColor(v.Length == 7 ? v + "FF" : v); } catch { return def; }
        }

        /// <summary>Trzy wycinki panelu (lewy rog, srodek, prawy rog) - marginesy z manifestu (piksele PNG; w grze polowa). 623m: suf - wersja panelu z orn/
        /// (orn/&lt;key&gt;&lt;suf&gt;.png, ten sam rozmiar i marginesy); brak albo zly plik - panel podstawowy i dopisek w PanelNote.</summary>
        private static Sprite[] Panel(BarSkinAssets623 a, string dir, Dictionary<string, object> images, string key, string suf, out float l, out float r, out string why)
        {
            l = r = 0f;
            var img = MiniJson623.Obj(images, key);
            if (img == null) { why = "manifest bez " + key; return null; }
            int w = 0, h = 0;
            UiTex tex = null;
            why = null;
            if (suf != null)
            {
                string of = Path.Combine(Path.Combine(dir, "orn"), key + suf + ".png");
                tex = LoadTex(a, of, out w, out h, out why);
                int ew = (int)MiniJson623.Num(img, "w", w), eh = (int)MiniJson623.Num(img, "h", h);
                if (tex != null && (w != ew || h != eh)) { why = "rozmiar " + w + "x" + h + " zamiast " + ew + "x" + eh; a.Drop(tex); tex = null; }
                if (tex == null) a.PanelNote += (a.PanelNote.Length > 0 ? "; " : "") + "orn/" + key + suf + ".png nieuzyty (" + why + ") - panel podstawowy";
            }
            if (tex == null) tex = LoadTex(a, Path.Combine(dir, MiniJson623.Str(img, "file") ?? key + ".png"), out w, out h, out why);
            if (tex == null) return null;
            var ns = MiniJson623.Obj(img, "nine_slice");
            double pl = ns != null ? MiniJson623.Num(ns, "left", 24) : 24, pr = ns != null ? MiniJson623.Num(ns, "right", 24) : 24;
            double gw = MiniJson623.Num(img, "game_w", w / 2.0), gh = MiniJson623.Num(img, "game_h", h / 2.0);
            double k = gw / w;   // PNG -> jednostki gry (0,5)
            l = (float)(pl * k); r = (float)(pr * k);
            float v0 = 0.5f / h, v1 = 1f - 0.5f / h;
            var res = new Sprite[3];
            res[0] = new ArmAtlasSprite623("arm623_" + key + "_l", tex, (int)Math.Round(l), (int)gh, new Vec2(0.5f / w, v0), new Vec2((float)(pl / w), v1));
            res[1] = new ArmAtlasSprite623("arm623_" + key + "_m", tex, Math.Max(1, (int)Math.Round(gw - l - r)), (int)gh, new Vec2((float)((pl + 0.5) / w), v0), new Vec2((float)((w - pr - 0.5) / w), v1));
            res[2] = new ArmAtlasSprite623("arm623_" + key + "_r", tex, (int)Math.Round(r), (int)gh, new Vec2((float)((w - pr) / w), v0), new Vec2(1f - 0.5f / w, v1));
            foreach (var s in res) a.Mine.Add(s);
            return res;
        }

        /// <summary>623m: choragwie z orn/ (pennant_left.png, pennant_right.png); rozmiar w grze i przesuniecie od rogu tla srodka z orn/orn.json (pieces.pennant_*:
        /// game_w, game_h, offset [x, y] - drzewce (spod choragwi) na rogu + przesuniecie, +y w dol). Bez orn.json - te same liczby wpisane na stale.
        /// Brak albo zly plik - bez choragwi (reszta stylu zostaje).</summary>
        private static void Pennants(BarSkinAssets623 a, string dir)
        {
            string od = Path.Combine(dir, "orn");
            try
            {
                string jf = Path.Combine(od, "orn.json");
                if (File.Exists(jf))
                {
                    var root = MiniJson623.Parse(File.ReadAllText(jf, Encoding.UTF8)) as Dictionary<string, object>;
                    var pieces = MiniJson623.Obj(root, "pieces");
                    var pl = MiniJson623.Obj(pieces, "pennant_left");
                    var pr = MiniJson623.Obj(pieces, "pennant_right");
                    float x, y;
                    if (pl != null)
                    {
                        a.PenW = (float)MiniJson623.Num(pl, "game_w", a.PenW);
                        a.PenH = (float)MiniJson623.Num(pl, "game_h", a.PenH);
                        if (Offset(pl, out x, out y)) { a.PenLX = x; a.PenY = y; }
                    }
                    if (pr != null && Offset(pr, out x, out y)) a.PenRX = x;
                }
            }
            catch (Exception e) { a.PanelNote += (a.PanelNote.Length > 0 ? "; " : "") + "orn.json nieczytelny (" + e.GetType().Name + ") - polozenie choragwi domyslne"; }
            string why;
            int w, h, w2 = 1, h2 = 1;
            var tl = LoadTex(a, Path.Combine(od, "pennant_left.png"), out w, out h, out why);
            var tr = tl != null ? LoadTex(a, Path.Combine(od, "pennant_right.png"), out w2, out h2, out why) : null;
            if (tl == null || tr == null) { a.PanelNote += (a.PanelNote.Length > 0 ? "; " : "") + "choragwie pominiete (" + why + ")"; return; }
            int gw = Math.Max(1, (int)Math.Round(a.PenW, MidpointRounding.AwayFromZero)), gh = Math.Max(1, (int)Math.Round(a.PenH, MidpointRounding.AwayFromZero));
            a.PenL = new ArmAtlasSprite623("arm623_pennant_left", tl, gw, gh, new Vec2(0.5f / w, 0.5f / h), new Vec2(1f - 0.5f / w, 1f - 0.5f / h));
            a.PenR = new ArmAtlasSprite623("arm623_pennant_right", tr, gw, gh, new Vec2(0.5f / w2, 0.5f / h2), new Vec2(1f - 0.5f / w2, 1f - 0.5f / h2));
            a.Mine.Add(a.PenL); a.Mine.Add(a.PenR);
        }

        private static bool Offset(Dictionary<string, object> d, out float x, out float y)
        {
            x = y = 0f;
            object v;
            var l = d != null && d.TryGetValue("offset", out v) ? v as List<object> : null;
            if (l == null || l.Count < 2 || !(l[0] is double) || !(l[1] is double)) return false;
            x = (float)(double)l[0]; y = (float)(double)l[1];
            return true;
        }

        internal static UiTex LoadTex(BarSkinAssets623 a, string file, out int w, out int h, out string why)
        {
            w = h = 0; why = null;
            if (!File.Exists(file)) { why = "brak pliku " + file; return null; }
            byte[] bytes = File.ReadAllBytes(file);
            why = StoryPictures.Validate(bytes, out w, out h);
            if (why != null) { why = "zly plik " + file + ": " + why; return null; }
            EngineTex tex = EngineTex.CreateFromMemory(bytes);
            if ((object)tex == null || !tex.IsValid) { why = "silnik nie odczytal " + file; return null; }
            _seq++;
            try { tex.Name = "arm623_" + Path.GetFileNameWithoutExtension(file) + "_" + _seq.ToString(Inv); } catch { }
            var ui = new UiTex(new EngineTexture(tex));
            a._engine.Add(tex);   // silna referencja - bez niej finalizer zwolni teksture
            a._ui.Add(ui);
            return ui;
        }

        /// <summary>Recenzja 623m: tekstura odrzucona zaraz po wczytaniu (zly rozmiar pliku orn/) - zwolniona od razu, nie dopiero z calymi zasobami.</summary>
        private void Drop(UiTex ui)
        {
            int i = _ui.IndexOf(ui);
            if (i < 0) return;
            try { if ((object)_engine[i] != null && !_engine[i].IsReleased) _ui[i].PlatformTexture.Release(); } catch { }
            _ui.RemoveAt(i); _engine.RemoveAt(i);
        }

        internal void Release()
        {
            for (int i = 0; i < _ui.Count; i++)
            {
                try { if ((object)_engine[i] != null && !_engine[i].IsReleased) _ui[i].PlatformTexture.Release(); } catch { }
            }
            _ui.Clear(); _engine.Clear();
        }
    }

    /// <summary>623c: minimalny czytnik JSON (manifest.json generatora) - obiekty, tablice, napisy, liczby, true/false/null.</summary>
    internal static class MiniJson623
    {
        internal static object Parse(string s)
        {
            int i = 0;
            var v = Value(s, ref i);
            return v;
        }

        internal static Dictionary<string, object> Obj(Dictionary<string, object> d, string k)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) ? v as Dictionary<string, object> : null;
        }

        internal static string Str(Dictionary<string, object> d, string k)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) ? v as string : null;
        }

        internal static double Num(Dictionary<string, object> d, string k, double def = 0)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) && v is double ? (double)v : def;
        }

        private static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        private static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) throw new FormatException("koniec JSON");
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                i++; Ws(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i);
                    string k = Strng(s, ref i);
                    Ws(s, ref i);
                    if (i >= s.Length || s[i] != ':') throw new FormatException("brak ':' przy " + i);
                    i++;
                    d[k] = Value(s, ref i);
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; return d; }
                    throw new FormatException("zly obiekt przy " + i);
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++; Ws(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i));
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; return l; }
                    throw new FormatException("zla tablica przy " + i);
                }
            }
            if (c == '"') return Strng(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < s.Length && ("+-.eE".IndexOf(s[i]) >= 0 || char.IsDigit(s[i]))) i++;
            if (i == st) throw new FormatException("zly znak '" + c + "' przy " + i);
            return double.Parse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static string Strng(string s, ref int i)
        {
            if (i >= s.Length || s[i] != '"') throw new FormatException("brak napisu przy " + i);
            i++;
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 <= s.Length) { sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; }
                        break;
                    default: sb.Append(e); break;
                }
            }
            throw new FormatException("niezamkniety napis");
        }
    }
}
