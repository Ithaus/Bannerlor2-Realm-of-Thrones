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
        internal static readonly string[] Folders = { "", "1_parchment", "2_oak", "3_stone", "4_leather", "5_iron" };
        internal static readonly string[] Names = { "Off", "Heraldic parchment", "Oak and iron", "Castle stone", "Leather and brass", "Black iron and gold" };

        internal int Style;
        internal readonly Dictionary<string, ArmAtlasSprite623> S = new Dictionary<string, ArmAtlasSprite623>(StringComparer.Ordinal);
        internal readonly HashSet<Sprite> Mine = new HashSet<Sprite>();
        private readonly List<EngineTex> _engine = new List<EngineTex>();
        private readonly List<UiTex> _ui = new List<UiTex>();
        internal Color Text = Color.White, Warning = Color.White, Launch = Color.White, LaunchOff = Color.White, Icon = Color.White;
        internal Sprite[] Left, Centre, Right;            // trzy wycinki: lewy rog, srodek, prawy rog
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
        internal static BarSkinAssets623 Load(int style, out string why)
        {
            why = null;
            if (style < 1 || style >= Folders.Length) { why = "styl " + style + " poza 1..5"; return null; }
            string dir = StoryPictures.Dir(Path.Combine("Pasek623", Folders[style]));
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { why = "brak katalogu " + dir; return null; }
            var a = new BarSkinAssets623 { Style = style };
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
                a.Left = Panel(a, dir, images, "panel_left", out a.LeftL, out a.LeftR, out why);
                if (a.Left == null) { a.Release(); return null; }
                a.Centre = Panel(a, dir, images, "panel_centre", out a.CentreL, out a.CentreR, out why);
                if (a.Centre == null) { a.Release(); return null; }
                a.Right = Panel(a, dir, images, "panel_right", out a.RightL, out a.RightR, out why);
                if (a.Right == null) { a.Release(); return null; }
                a.Note = Folders[style] + ": atlas " + aw + "x" + ah + ", " + n + " obrazkow + 3 panele";
                return a;
            }
            catch (Exception e)
            {
                why = "blad " + e.GetType().Name + ": " + e.Message;
                a.Release();
                return null;
            }
        }

        private static Color Col(Dictionary<string, object> cols, string key, Color def)
        {
            string v = cols != null ? MiniJson623.Str(cols, key) : null;
            if (string.IsNullOrEmpty(v) || v[0] != '#') return def;
            try { return Color.ConvertStringToColor(v.Length == 7 ? v + "FF" : v); } catch { return def; }
        }

        /// <summary>Trzy wycinki panelu (lewy rog, srodek, prawy rog) - marginesy z manifestu (piksele PNG; w grze polowa).</summary>
        private static Sprite[] Panel(BarSkinAssets623 a, string dir, Dictionary<string, object> images, string key, out float l, out float r, out string why)
        {
            l = r = 0f;
            var img = MiniJson623.Obj(images, key);
            if (img == null) { why = "manifest bez " + key; return null; }
            int w, h;
            var tex = LoadTex(a, Path.Combine(dir, MiniJson623.Str(img, "file") ?? key + ".png"), out w, out h, out why);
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

        private static UiTex LoadTex(BarSkinAssets623 a, string file, out int w, out int h, out string why)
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
