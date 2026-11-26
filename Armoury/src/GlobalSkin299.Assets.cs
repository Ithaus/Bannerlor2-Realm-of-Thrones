using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;
using EngineTex = TaleWorlds.Engine.Texture;
using UiTex = TaleWorlds.TwoDimension.Texture;

namespace Armoury
{
    /// <summary>
    /// 299-globalna: grafika warstwy globalnej stylu B z Modules\Armoury\Images\Global299 (generator tools/stylB/globalna/gen_globalna.py):
    /// atlas_1.png .. atlas_N.png (RGBA; wspolne arkusze max 2048x2048, 299r1: duze plotna w 2x pod 4K we wlasnych plikach do 4096; nakladki OverlaySprite - stone_texture_* - kazda we WLASNYM pliku, w ktorym jest jedynym
    /// sprite'em, bo BrushRenderer bierze do nakladki cala teksture bez UV czesci) + manifest.json (na sprite gry: arkusz, prostokat, 9-slice do
    /// wpisania, fala, rozmiar gry; przy arkuszu md5 bajtow pliku).
    /// WLASNA SpriteCategory "arm_global299" (InitializePartialLoad + nasze tekstury w SpriteSheets) - NIE wpisywana do SpriteData.SpriteCategories,
    /// wiec gra jej nie zna, nie zwalnia i nie przeladowuje. Kazdy wpis manifestu = jeden nasz SpritePart (UV liczy UpdateInitValues gry).
    /// WCZYTANIE W DWOCH KROKACH (recenzja 299: 30 MB PNG w watku glownym = przyciecie): Begin - odczyt manifestu i bajtow plikow, walidacja
    /// (StoryPictures.Validate - dysk C zeruje pliki) i md5 bajtow z manifestu (czesciowo wyzerowany plik nie przejdzie) w puli watkow;
    /// Finish - w watku glownym tylko tekstury silnika i czesci. Zwolnienie: Release (po opoznieniu - GlobalSkin299).
    /// Wpisy "own" (Arm299\...) to nasze sprite'y spoza SpriteData gry (tlo panelu reguly G2) - gotowe obiekty SpriteGeneric w Own.
    /// </summary>
    internal sealed class GlobalSkinAssets299
    {
        internal const string Folder = "Global299";
        internal const string CategoryName = "arm_global299";

        internal sealed class Entry
        {
            internal string Name;
            internal int Wave;
            internal string Group;
            internal int GameW, GameH;
            internal SpritePart Part;
            internal bool NineSet;                       // true - wpisac Nine (takze Empty); false - 9-slice gry bez zmian
            internal SpriteNinePatchParameters Nine;
            internal bool Own;                           // nasz sprite (nie ma go w SpriteData gry)
        }

        /// <summary>Wynik kroku w tle: manifest i bajty plikow (bez obiektow silnika).</summary>
        internal sealed class Pending
        {
            internal Task<string> Job;                   // null - powod bledu w Why
            internal string Dir;
            internal Dictionary<string, object> Root;
            internal readonly List<byte[]> Bytes = new List<byte[]>();
            internal readonly List<Vec2i> Sizes = new List<Vec2i>();
            internal readonly List<int> Scales = new List<int>();   // 299r1b: 1 albo 2 (arkusz 2x - silnik widzi rozmiar /2)
            internal readonly List<string> Files = new List<string>();
            internal long T0;
        }

        internal SpriteCategory Category;
        internal readonly List<Entry> Entries = new List<Entry>();
        internal readonly HashSet<string> Excluded = new HashSet<string>(StringComparer.Ordinal);
        internal readonly HashSet<SpritePart> Parts = new HashSet<SpritePart>();
        internal readonly Dictionary<string, SpriteGeneric> Own = new Dictionary<string, SpriteGeneric>(StringComparer.Ordinal);
        private readonly List<EngineTex> _engine = new List<EngineTex>();
        private readonly List<UiTex> _ui = new List<UiTex>();
        internal string Note = "";
        internal long Bytes;
        private static int _seq;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Krok 1 (watek glowny): sciezka (StoryPictures.Dir czyta sciezki silnika) i start odczytu w puli watkow.</summary>
        internal static Pending Begin()
        {
            var p = new Pending { Dir = StoryPictures.Dir(Folder), T0 = System.Diagnostics.Stopwatch.GetTimestamp() };
            p.Job = Task.Run(() => Read(p));
            return p;
        }

        /// <summary>Watek w tle: TYLKO pliki i bajty (zadnych obiektow gry). null - dobrze, inaczej powod.</summary>
        private static string Read(Pending p)
        {
            try
            {
                string dir = p.Dir;
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return "brak katalogu " + dir;
                string mf = Path.Combine(dir, "manifest.json");
                if (!File.Exists(mf)) return "brak manifest.json w " + dir;
                var root = MiniJson623.Parse(File.ReadAllText(mf, Encoding.UTF8)) as Dictionary<string, object>;
                if (root == null) return "manifest.json nieczytelny";
                object v;
                var atlases = root.TryGetValue("atlases", out v) ? v as List<object> : null;
                if (atlases == null || atlases.Count == 0) return "manifest.json bez 'atlases'";
                for (int i = 0; i < atlases.Count; i++)
                {
                    var d = atlases[i] as Dictionary<string, object>;
                    string fn = d != null ? MiniJson623.Str(d, "file") : null;
                    if (string.IsNullOrEmpty(fn)) return "atlas " + (i + 1) + " bez nazwy pliku";
                    string file = Path.Combine(dir, fn);
                    if (!File.Exists(file)) return "brak pliku " + file;
                    byte[] bytes = File.ReadAllBytes(file);
                    int w, h;
                    string why = StoryPictures.Validate(bytes, out w, out h);
                    if (why != null) return "zly plik " + file + ": " + why;
                    int ew = (int)MiniJson623.Num(d, "w", w), eh = (int)MiniJson623.Num(d, "h", h);
                    if (w != ew || h != eh) return fn + ": rozmiar " + w + "x" + h + " zamiast " + ew + "x" + eh + " z manifestu";
                    string want = MiniJson623.Str(d, "file_md5");
                    if (!string.IsNullOrEmpty(want))
                    {
                        string got = Md5(bytes);
                        if (!string.Equals(got, want, StringComparison.OrdinalIgnoreCase))
                            return fn + ": md5 pliku " + got + " zamiast " + want + " z manifestu (plik uszkodzony albo z innej wersji)";
                    }
                    int sc = (int)MiniJson623.Num(d, "scale", 1);
                    if (sc < 1 || sc > 4 || w % sc != 0 || h % sc != 0) return fn + ": zla skala " + sc + " dla " + w + "x" + h;
                    p.Bytes.Add(bytes);
                    p.Sizes.Add(new Vec2i(w, h));
                    p.Scales.Add(sc);
                    p.Files.Add(file);
                }
                p.Root = root;
                return null;
            }
            catch (Exception e) { return "blad odczytu " + e.GetType().Name + ": " + e.Message; }
        }

        private static string Md5(byte[] b)
        {
            using (var m = System.Security.Cryptography.MD5.Create())
            {
                var h = m.ComputeHash(b);
                var sb = new StringBuilder(32);
                foreach (var x in h) sb.Append(x.ToString("x2", Inv));
                return sb.ToString();
            }
        }

        /// <summary>Krok 2 (watek glowny, gdy p.Job skonczony): tekstury silnika, kategoria, czesci. null + powod w why, gdy sie nie da.</summary>
        internal static GlobalSkinAssets299 Finish(Pending p, out string why)
        {
            why = null;
            string err;
            try { err = p.Job.Result; } catch (Exception e) { err = "blad odczytu " + e.GetType().Name + ": " + e.Message; }
            if (err != null) { why = err; return null; }
            var a = new GlobalSkinAssets299();
            try
            {
                var root = p.Root;
                object v;
                var sprites = root.TryGetValue("sprites", out v) ? v as List<object> : null;
                if (sprites == null) { why = "manifest.json bez 'sprites'"; return null; }
                var ex = root.TryGetValue("excluded", out v) ? v as List<object> : null;
                if (ex != null)
                    foreach (var o in ex)
                    {
                        var d = o as Dictionary<string, object>;
                        string n = d != null ? MiniJson623.Str(d, "name") : null;
                        if (n != null) a.Excluded.Add(n);
                    }
                int nsh = p.Bytes.Count;
                a.Category = new SpriteCategory(CategoryName, nsh);
                var sizes = new Vec2i[nsh];
                var tex = new UiTex[nsh];
                for (int i = 0; i < nsh; i++)
                {
                    int sc = p.Scales[i];
                    // 299r1b: arkusz 2x (ostro w 4K) - kategoria i tekstura podaja silnikowi rozmiar /sc: UV (ulamki) bez zmian, a 9-slice
                    // (px gry) w shaderze liczony wzgledem rozmiaru tekstury = sc razy wiecej pikseli na brzeg, czyli brzeg w px gry
                    tex[i] = MakeTex(a, p.Bytes[i], p.Files[i], sc, out why);
                    if (tex[i] == null) { a.Release(); return null; }
                    sizes[i] = new Vec2i(p.Sizes[i].X / sc, p.Sizes[i].Y / sc);
                    a.Bytes += 4L * p.Sizes[i].X * p.Sizes[i].Y;
                }
                p.Bytes.Clear();
                a.Category.SheetSizes = sizes;
                a.Category.InitializePartialLoad();   // IsLoaded = true, SpriteSheets = [null..] - wpisujemy nasze tekstury (bez refleksji)
                for (int i = 0; i < nsh; i++) a.Category.SpriteSheets[i] = tex[i];
                int bad = 0;
                var byRect = new Dictionary<string, SpritePart>(StringComparer.Ordinal);   // wpisy "share" - ta sama czesc
                foreach (var o in sprites)
                {
                    var d = o as Dictionary<string, object>;
                    if (d == null) { bad++; continue; }
                    string name = MiniJson623.Str(d, "name");
                    int sheet = (int)MiniJson623.Num(d, "sheet", 0), x = (int)MiniJson623.Num(d, "x", -1), y = (int)MiniJson623.Num(d, "y", -1);
                    int w = (int)MiniJson623.Num(d, "w", 0), h = (int)MiniJson623.Num(d, "h", 0);
                    if (string.IsNullOrEmpty(name) || sheet < 1 || sheet > nsh || x < 0 || y < 0 || w < 1 || h < 1
                        || x + w > sizes[sheet - 1].X || y + h > sizes[sheet - 1].Y) { bad++; continue; }
                    var e = new Entry
                    {
                        Name = name,
                        Wave = (int)MiniJson623.Num(d, "wave", 6),
                        Group = MiniJson623.Str(d, "group") ?? "",
                        GameW = (int)MiniJson623.Num(d, "game_w", 0),
                        GameH = (int)MiniJson623.Num(d, "game_h", 0),
                        Own = d.TryGetValue("own", out v) && v is bool && (bool)v,
                    };
                    var nine = d.TryGetValue("nine", out v) ? v as List<object> : null;
                    if (d.ContainsKey("nine") && v == null) e.NineSet = false;              // null - 9-slice gry bez zmian
                    else if (nine == null || nine.Count == 0) { e.NineSet = true; e.Nine = SpriteNinePatchParameters.Empty; }
                    else if (nine.Count == 4 && nine[0] is double && nine[1] is double && nine[2] is double && nine[3] is double)
                    {
                        e.NineSet = true;
                        e.Nine = new SpriteNinePatchParameters((int)(double)nine[0], (int)(double)nine[1], (int)(double)nine[2], (int)(double)nine[3]);
                    }
                    else { bad++; continue; }
                    string key = sheet.ToString(Inv) + ":" + x.ToString(Inv) + ":" + y.ToString(Inv) + ":" + w.ToString(Inv) + ":" + h.ToString(Inv);
                    SpritePart part;
                    if (!byRect.TryGetValue(key, out part))
                    {
                        // nasz SpritePart (konstruktor sam dopisuje go do Category.SpriteParts); UV z UpdateInitValues gry
                        part = new SpritePart(name + "#B299", a.Category, w, h) { SheetID = sheet, SheetX = x, SheetY = y };
                        part.UpdateInitValues();
                        byRect[key] = part;
                    }
                    e.Part = part;
                    a.Parts.Add(part);
                    if (e.Own)
                    {
                        var nn = e.NineSet ? e.Nine : SpriteNinePatchParameters.Empty;
                        a.Own[name] = new SpriteGeneric(name, part, in nn);
                    }
                    a.Entries.Add(e);
                }
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - p.T0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                a.Note = nsh + " arkusz(e), " + a.Entries.Count + " sprite'ow" + (bad > 0 ? ", " + bad + " zlych wpisow pominietych" : "")
                         + ", pamiec ok. " + (a.Bytes / (1024 * 1024)).ToString(Inv) + " MB, " + ms.ToString("0", Inv) + " ms od startu odczytu";
                return a;
            }
            catch (Exception e)
            {
                why = "blad " + e.GetType().Name + ": " + e.Message;
                a.Release();
                return null;
            }
        }

        private static UiTex MakeTex(GlobalSkinAssets299 a, byte[] bytes, string file, int scale, out string why)
        {
            why = null;
            EngineTex tex = EngineTex.CreateFromMemory(bytes);
            if ((object)tex == null || !tex.IsValid) { why = "silnik nie odczytal " + file; return null; }
            _seq++;
            try { tex.Name = "arm299_" + Path.GetFileNameWithoutExtension(file) + "_" + _seq.ToString(Inv); } catch { }
            var ui = new UiTex(scale > 1 ? new ScaledEngineTexture(tex, tex.Width / scale, tex.Height / scale) : new EngineTexture(tex));
            a._engine.Add(tex);   // silna referencja - bez niej finalizer zwolni teksture
            a._ui.Add(ui);
            return ui;
        }

        /// <summary>299r1b: tekstura silnika z rozmiarem podawanym w jednostkach gry (arkusz 2x -> polowa). TwoDimensionEnginePlatform
        /// rzutuje PlatformTexture na EngineTexture (dziedziczymy), a SpriteSize = Texture.Width/Height (ITexture) - 9-slice z px gry
        /// obejmuje wtedy 2x wiecej pikseli tekstury. Pozostale czlony ITexture (IsValid, Name, Release) z EngineTexture.</summary>
        private sealed class ScaledEngineTexture : EngineTexture, ITexture
        {
            private readonly int _w, _h;
            internal ScaledEngineTexture(EngineTex t, int w, int h) : base(t) { _w = w; _h = h; }
            int ITexture.Width => _w;
            int ITexture.Height => _h;
        }

        internal void Release()
        {
            for (int i = 0; i < _ui.Count; i++)
            {
                try { if ((object)_engine[i] != null && !_engine[i].IsReleased) _ui[i].PlatformTexture.Release(); } catch { }
            }
            _ui.Clear(); _engine.Clear();
            try
            {
                if (Category != null)
                    for (int i = 0; i < Category.SpriteSheets.Count; i++) Category.SpriteSheets[i] = null;
            }
            catch { }
        }
    }
}
