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
    /// 299-globalna: grafika warstwy globalnej stylu B z Modules\Armoury\Images\Global299 (generator tools/stylB/globalna/gen_globalna.py):
    /// atlas_1.png .. atlas_N.png (RGBA, max 2048x2048) + manifest.json (na sprite gry: arkusz, prostokat, 9-slice do wpisania, fala, rozmiar gry).
    /// WLASNA SpriteCategory "arm_global299" (InitializePartialLoad + nasze tekstury w SpriteSheets) - NIE wpisywana do SpriteData.SpriteCategories,
    /// wiec gra jej nie zna, nie zwalnia i nie przeladowuje. Kazdy wpis manifestu = jeden nasz SpritePart (UV liczy UpdateInitValues gry).
    /// Walidacja bajtow przed dekoderem natywnym (StoryPictures.Validate - dysk C zeruje pliki). Zwolnienie: Release (po opoznieniu - GlobalSkin299).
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
        }

        internal SpriteCategory Category;
        internal readonly List<Entry> Entries = new List<Entry>();
        internal readonly HashSet<string> Excluded = new HashSet<string>(StringComparer.Ordinal);
        internal readonly HashSet<SpritePart> Parts = new HashSet<SpritePart>();
        private readonly List<EngineTex> _engine = new List<EngineTex>();
        private readonly List<UiTex> _ui = new List<UiTex>();
        internal string Note = "";
        internal long Bytes;
        private static int _seq;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>null + powod w why, gdy grafika nieczytelna - warstwa globalna zostaje wylaczona (wyglad gry).</summary>
        internal static GlobalSkinAssets299 Load(out string why)
        {
            why = null;
            string dir = StoryPictures.Dir(Folder);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { why = "brak katalogu " + dir; return null; }
            var a = new GlobalSkinAssets299();
            try
            {
                string mf = Path.Combine(dir, "manifest.json");
                if (!File.Exists(mf)) { why = "brak manifest.json w " + dir; return null; }
                var root = MiniJson623.Parse(File.ReadAllText(mf, Encoding.UTF8)) as Dictionary<string, object>;
                if (root == null) { why = "manifest.json nieczytelny"; return null; }
                object v;
                var atlases = root.TryGetValue("atlases", out v) ? v as List<object> : null;
                var sprites = root.TryGetValue("sprites", out v) ? v as List<object> : null;
                if (atlases == null || atlases.Count == 0 || sprites == null) { why = "manifest.json bez 'atlases' albo 'sprites'"; return null; }
                var ex = root.TryGetValue("excluded", out v) ? v as List<object> : null;
                if (ex != null)
                    foreach (var o in ex)
                    {
                        var d = o as Dictionary<string, object>;
                        string n = d != null ? MiniJson623.Str(d, "name") : null;
                        if (n != null) a.Excluded.Add(n);
                    }
                int nsh = atlases.Count;
                a.Category = new SpriteCategory(CategoryName, nsh);
                var sizes = new Vec2i[nsh];
                var tex = new UiTex[nsh];
                for (int i = 0; i < nsh; i++)
                {
                    var d = atlases[i] as Dictionary<string, object>;
                    string fn = d != null ? MiniJson623.Str(d, "file") : null;
                    if (string.IsNullOrEmpty(fn)) { why = "atlas " + (i + 1) + " bez nazwy pliku"; a.Release(); return null; }
                    int w, h;
                    tex[i] = LoadTex(a, Path.Combine(dir, fn), out w, out h, out why);
                    if (tex[i] == null) { a.Release(); return null; }
                    int ew = (int)MiniJson623.Num(d, "w", w), eh = (int)MiniJson623.Num(d, "h", h);
                    if (w != ew || h != eh) { why = fn + ": rozmiar " + w + "x" + h + " zamiast " + ew + "x" + eh + " z manifestu"; a.Release(); return null; }
                    sizes[i] = new Vec2i(w, h);
                    a.Bytes += 4L * w * h;
                }
                a.Category.SheetSizes = sizes;
                a.Category.InitializePartialLoad();   // IsLoaded = true, SpriteSheets = [null..] - wpisujemy nasze tekstury (bez refleksji)
                for (int i = 0; i < nsh; i++) a.Category.SpriteSheets[i] = tex[i];
                int bad = 0;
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
                    // nasz SpritePart (konstruktor sam dopisuje go do Category.SpriteParts); UV z UpdateInitValues gry
                    var p = new SpritePart(name + "#B299", a.Category, w, h) { SheetID = sheet, SheetX = x, SheetY = y };
                    p.UpdateInitValues();
                    e.Part = p;
                    a.Parts.Add(p);
                    a.Entries.Add(e);
                }
                a.Note = nsh + " arkusz(e), " + a.Entries.Count + " sprite'ow" + (bad > 0 ? ", " + bad + " zlych wpisow pominietych" : "")
                         + ", pamiec ok. " + (a.Bytes / (1024 * 1024)).ToString(Inv) + " MB";
                return a;
            }
            catch (Exception e)
            {
                why = "blad " + e.GetType().Name + ": " + e.Message;
                a.Release();
                return null;
            }
        }

        private static UiTex LoadTex(GlobalSkinAssets299 a, string file, out int w, out int h, out string why)
        {
            w = h = 0; why = null;
            if (!File.Exists(file)) { why = "brak pliku " + file; return null; }
            byte[] bytes = File.ReadAllBytes(file);
            why = StoryPictures.Validate(bytes, out w, out h);
            if (why != null) { why = "zly plik " + file + ": " + why; return null; }
            EngineTex tex = EngineTex.CreateFromMemory(bytes);
            if ((object)tex == null || !tex.IsValid) { why = "silnik nie odczytal " + file; return null; }
            _seq++;
            try { tex.Name = "arm299_" + Path.GetFileNameWithoutExtension(file) + "_" + _seq.ToString(Inv); } catch { }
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
            try
            {
                if (Category != null)
                    for (int i = 0; i < Category.SpriteSheets.Count; i++) Category.SpriteSheets[i] = null;
            }
            catch { }
        }
    }
}
