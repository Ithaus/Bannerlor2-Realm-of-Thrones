using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 299-globalna - WARSTWA GLOBALNA STYLU B (G0): kazdy widok gry i modow (popupy, zapytania, MCM, BK, Diplomacy, AIInfluence, Naval, kuznia,
    /// turnieje, rozmowy, barter, armia, opcje...) dostaje oprawe stylu B bez ruszania prefabow, pedzli, Id i XPath.
    /// DROGA (b299/globalna.md pkt 1-4): podmiana W MIEJSCU obiektu SpriteGeneric gry - pola &lt;SpritePart&gt;k__BackingField (na nasz SpritePart
    /// w wlasnej kategorii arm_global299, GlobalSkinAssets299) i &lt;NinePatchParameters&gt;k__BackingField. Silnik czyta sprite.Texture, UV i 9-slice
    /// w kazdej klatce, a widzety i pedzle (takze klony) trzymaja referencje do TEGO SAMEGO obiektu - zmiane widac od nastepnej klatki wszedzie.
    /// Width/Height sprite'a zostaja jak w grze (uklady licza z nich rozmiar). Kazda zmiana zapisana (oryginalny SpritePart i 9-slice) i cofana 1:1.
    /// TYLKO lista dozwolona z manifestu (ok. 110 nazw w 6 falach) + wykluczenia w kodzie (czcionki, BlankWhite*, ikony, herby, portrety...).
    /// Tylko watek glowny poza tickiem UI (SubModuleMain.OnApplicationTick -> Global299Tick). Straznik co 1 s: SpriteData.Reload/Refresh tworzy nowe
    /// obiekty - zapis starego zapominamy i nakladamy na nowy; ktos inny podmienil SpritePart - zostawiamy jego wersje (log raz).
    /// Klucz MCM GlobalSkin299: Off / fala 1 / fale 1-2 / fale 1-4 / calosc (domyslnie calosc). Off = wszystko z zapisu z powrotem, tekstury
    /// zwalniane po 3 klatkach. 8 potkniec = samoczynne Off do konca sesji (tekstury tez zwalniane).
    /// Grafika wczytywana w tle (GlobalSkinAssets299.Begin/Finish) - w watku glownym tylko tekstury silnika.
    /// ALIASY "Arm299Game\..." (KeepNames): osobne obiekty SpriteGeneric z ORYGINALNA czescia gry, wpisane do SpriteData - nasze karty na pergaminie
    /// (ArmCampCard5 - suwak, okna BK 624 - tor przewijania) wskazuja je w prefabach, wiec zostaja w wygladzie gry pod warstwa B. Utrzymywane
    /// zawsze (takze przy Off i po potknieciach) - prefab nie traci obrazka.
    /// Czesci: GlobalSkin299.Assets.cs (grafika), GlobalSkin299.Ink.cs (G1: tony warstw pedzli i kolory tytulow), GlobalSkin299.Sweep.cs (G2: audyt).
    /// </summary>
    internal static partial class GlobalSkin299
    {
        internal const string P = "Styl B globalnie (299): ";
        internal static readonly string[] LevelNames = { "Off", "fala 1 (okna)", "fale 1-2 (+przyciski)", "fale 1-4 (+zakladki, suwaki)", "calosc (fale 1-6)" };
        private static readonly int[] LevelMaxWave = { 0, 1, 2, 4, 6 };

        private sealed class Rec
        {
            internal SpriteGeneric Sprite;
            internal SpritePart OrigPart;
            internal SpriteNinePatchParameters OrigNine;
            internal GlobalSkinAssets299.Entry Entry;
        }

        private static FieldInfo _fPart, _fNine;
        private static bool _fieldsTried, _dead;
        private static int _stumbles;
        private static GlobalSkinAssets299 _assets;
        private static GlobalSkinAssets299.Pending _load;     // odczyt plikow w tle (null - nie trwa)
        private static int _recsGen;                          // licznik zmian _recs (G1: przeladowanie SpriteData przy tej samej liczbie sprite'ow)
        private static int _assetsFail;                       // 0 - nie probowano, 1 - zle pliki (Off do konca sesji), 2 - wczytane
        private static readonly Dictionary<string, Rec> _recs = new Dictionary<string, Rec>(StringComparer.Ordinal);
        private static readonly HashSet<string> _foreign = new HashSet<string>(StringComparer.Ordinal);   // ktos inny podmienil - nie walczymy
        private static readonly HashSet<string> _skipLogged = new HashSet<string>(StringComparer.Ordinal);
        private static readonly List<KeyValuePair<GlobalSkinAssets299, int>> _old = new List<KeyValuePair<GlobalSkinAssets299, int>>();
        private static int _frame;
        private static float _acc = 1f;
        private static int _level = -1, _lastLevel = -1;
        private static int _photo = -1;                        // autotest: -1 klucz gracza, inaczej poziom 0..4
        private static int _readyFrame = -1;                   // 299r2b: klatka ostatniego nalozenia sprite'ow (PhotoReady czeka kilka klatek)
        private static SpriteData _sd;

        // ------------------------------------------------------------ klucze (MCM na zywo, co 1 s)
        private static bool _mcmBroken;

        private static void ReadKeys(out int level, out bool ink, out int sweep)
        {
            var s = Settings.Current;
            level = s != null ? s.GlobalSkin299 : 4;
            ink = s == null || s.GlobalInk299;
            sweep = s != null ? s.GlobalSweep299 : 0;
            if (!_mcmBroken)
            {
                try { McmKeys(ref level, ref ink, ref sweep); }
                catch (Exception e) { _mcmBroken = true; Log.Error("GlobalSkin299.ReadKeys (MCM)", e); }
            }
            if (level < 0 || level > 4) level = 4;
            if (sweep < 0 || sweep > 1) sweep = 0;
            if (_photo >= 0) level = _photo;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void McmKeys(ref int level, ref bool ink, ref int sweep)
        {
            var i = McmSettings.Instance;
            if (i == null) return;
            if (i.GlobalSkin299 != null && i.GlobalSkin299.SelectedIndex >= 0) level = i.GlobalSkin299.SelectedIndex;
            ink = i.GlobalInk299;
            if (i.GlobalSweep299 != null && i.GlobalSweep299.SelectedIndex >= 0) sweep = i.GlobalSweep299.SelectedIndex;
        }

        /// <summary>Autotest zdjec: -1 klucz gracza, 0..4 poziom chwilowo (klucze MCM nietkniete). Zmiana od nastepnej klatki.</summary>
        internal static void Photo(int level) { _photo = level < 0 ? -1 : Math.Min(4, level); _acc = 1f; }

        /// <summary>299r2 (GL3): autotest - styl B naprawde na ekranie (grafika wczytana, sprite'y przepiete, odczyt w tle nie trwa).
        /// Zdjecie "z warstwa" dopiero gdy true (zespol autotestu wola przez nazwe, jak Photo). 299r2b: takze pedzle nalozone na biezacy
        /// stan sprite'ow i co najmniej 5 klatek od ostatniego przepiecia (ekran przerysowany). 299r4: takze uklad okien skonczony (LayoutBusy).</summary>
        internal static bool PhotoReady()
        {
            return !_dead && _photo != 0 && _level > 0 && _assets != null && _load == null && _recs.Count > 0
                   && (_inkFactory == null || _inkGen == _recsGen) && _readyFrame >= 0 && _frame - _readyFrame >= 5
                   && !LayoutBusy();   // 299r4: uklad okien (pas akcji, listy, ramy) po wszystkich przejsciach i 3 klatkach
        }

        /// <summary>Do logow i zdjec: biezacy poziom i liczba podmienionych sprite'ow.</summary>
        internal static string Note() { return (_level >= 0 ? LevelNames[_level] : "-") + ", podmienione " + _recs.Count; }

        /// <summary>Sprite jest w stylu B warstwy globalnej (do audytu G2).</summary>
        internal static bool IsOurs(Sprite s)
        {
            var g = s as SpriteGeneric;
            return g != null && _assets != null && g.SpritePart != null && _assets.Parts.Contains(g.SpritePart);
        }

        internal static bool IsListed(string name) { return name != null && _assets != null && (_names.Contains(name) || _assets.Excluded.Contains(name)); }
        private static readonly HashSet<string> _names = new HashSet<string>(StringComparer.Ordinal);

        internal static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 8) Log.Error("GlobalSkin299." + where + " (potkniecie " + _stumbles + ")", e);
            if (_stumbles >= 8 && !_dead)
            {
                _dead = true;
                Log.Info(P + "8 potkniec - warstwa globalna wycofana do konca sesji (wyglad gry).");
                try { RestoreAll("potkniecia"); } catch { }
                try { InkRestore("potkniecia"); } catch { }
                try { RulesRestore("potkniecia"); } catch { }
                // recenzja 299: tekstury do kolejki zwalniania (bez tego zostawaly do konca sesji)
                if (_assets != null) { _old.Add(new KeyValuePair<GlobalSkinAssets299, int>(_assets, _frame)); _assets = null; _names.Clear(); }
            }
        }

        // ------------------------------------------------------------ klatka (SubModuleMain.OnApplicationTick -> Global299Tick)
        internal static void AppTick(float dt)
        {
            _frame++;   // takze po potknieciach - inaczej ReleaseOld nigdy nie doczeka 3 klatek
            if (_dead)
            {
                ReleaseOld(false);
                _acc += dt;
                if (_acc >= 1f) { _acc = 0f; try { KeepAliases(); } catch { } }
                return;
            }
            try
            {
                _acc += dt;
                if (_acc >= 1f)
                {
                    _acc = 0f;
                    int level, sweep;
                    bool ink;
                    ReadKeys(out level, out ink, out sweep);
                    KeepAliases();
                    Sync(level);
                    InkSync(ink && level > 0);
                    SweepTick(sweep, level >= 4 && _assets != null);
                }
                SweepFrame(dt);
                ReleaseOld(false);
            }
            catch (Exception e) { Stumble("AppTick", e); }
        }

        /// <summary>Wyjscie z gry modulu: wszystko z zapisu z powrotem, tekstury od razu.</summary>
        internal static void Shutdown()
        {
            try { RestoreAll("wyjscie"); } catch { }
            try { InkRestore("wyjscie"); } catch { }
            try { RulesRestore("wyjscie"); } catch { }
            if (_assets != null) { _old.Add(new KeyValuePair<GlobalSkinAssets299, int>(_assets, _frame)); _assets = null; }
            ReleaseOld(true);
        }

        private static bool Fields()
        {
            if (_fieldsTried) return _fPart != null && _fNine != null;
            _fieldsTried = true;
            _fPart = AccessTools.Field(typeof(SpriteGeneric), "<SpritePart>k__BackingField");
            _fNine = AccessTools.Field(typeof(Sprite), "<NinePatchParameters>k__BackingField");
            if (_fPart == null || _fNine == null)
                Log.Info(P + "inna wersja gry - brak pola " + (_fPart == null ? "SpriteGeneric.SpritePart" : "Sprite.NinePatchParameters")
                         + " - warstwa globalna wylaczona (wyglad gry).");
            return _fPart != null && _fNine != null;
        }

        private static void Sync(int level)
        {
            var sd = UIResourceManager.SpriteData;
            if (sd == null || sd.Sprites == null) return;
            if (level != _lastLevel)
            {
                Log.Info(P + "poziom " + LevelNames[level] + (_lastLevel >= 0 ? " (bylo: " + LevelNames[_lastLevel] + ")" : "") + ".");
                _lastLevel = level;
            }
            _level = level;
            if (level == 0)
            {
                if (_recs.Count > 0) RestoreAll("Off");
                RulesRestore("Off");
                // 299r2 (GL3): chwilowe Off autotestu (zdjecie -off) NIE zwalnia grafiki - po Photo(-1) styl B wraca w nastepnej klatce.
                // Wczesniej zwolnienie = ponowny odczyt (log biegu B: 1,3-1,5 s), a zdjecie "z warstwa" bywalo w tej samej sekundzie co powrot.
                // Uwaga: to NIE tlumaczy pustej plyty Esc bez przyciskow (misja-esc, scena-esc) - przyczyna niepotwierdzona; HUD misji
                // (misja-hud przed -off) naprawde nie jest w stylu B (GL12).
                if (_photo == 0) return;
                _load = null;   // odczyt w tle (jesli trwa) porzucony - wynik nieuzywany
                if (_assets != null)
                {
                    _old.Add(new KeyValuePair<GlobalSkinAssets299, int>(_assets, _frame));
                    _assets = null;
                    _names.Clear();
                    _assetsFail = 0;   // ponowne wlaczenie wczyta pliki od nowa (np. po podmianie grafiki)
                }
                return;
            }
            if (!Fields()) { _dead = true; return; }
            if (_assets == null)
            {
                if (_assetsFail == 1) return;
                if (_load == null) { _load = GlobalSkinAssets299.Begin(); return; }   // odczyt i walidacja plikow w tle
                if (!_load.Job.IsCompleted) return;
                string why;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                var a = GlobalSkinAssets299.Finish(_load, out why);
                _load = null;
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (a == null)
                {
                    _assetsFail = 1;
                    Log.Info(P + "grafika NIE wczytana - " + why + "; wyglad gry do konca sesji.");
                    return;
                }
                _assets = a;
                _assetsFail = 2;
                _names.Clear();
                foreach (var e in a.Entries) _names.Add(e.Name);
                _foreign.Clear();
                Log.Info(P + "grafika wczytana - " + a.Note + ", w watku glownym " + ms.ToString("0") + " ms.");
            }
            int maxWave = LevelMaxWave[level];
            // straznik: nowy slownik SpriteData (Reload) albo nowy obiekt sprite'a - stary zapis zapominamy (obiekt gry juz nieuzywany)
            if (!ReferenceEquals(sd, _sd)) { _sd = sd; }
            List<string> drop = null;
            foreach (var kv in _recs)
            {
                var r = kv.Value;
                Sprite cur;
                bool same = sd.Sprites.TryGetValue(kv.Key, out cur) && ReferenceEquals(cur, r.Sprite);
                bool ours = ReferenceEquals(r.Sprite.SpritePart, r.Entry.Part);
                if (!same || !ours || r.Entry.Wave > maxWave)
                {
                    if (drop == null) drop = new List<string>();
                    drop.Add(kv.Key);
                }
            }
            if (drop != null)
            {
                int stale = 0, foreign = 0, wave = 0;
                foreach (var n in drop)
                {
                    var r = _recs[n];
                    Sprite cur;
                    bool same = sd.Sprites.TryGetValue(n, out cur) && ReferenceEquals(cur, r.Sprite);
                    bool ours = ReferenceEquals(r.Sprite.SpritePart, r.Entry.Part);
                    if (same && !ours) { _foreign.Add(n); foreign++; }         // ktos inny przepial nasz sprite - jego wersja zostaje
                    else if (same) { Put(r.Sprite, r.OrigPart, r.OrigNine); wave++; }   // poza wybranymi falami - z powrotem
                    else stale++;                                                // nowy obiekt w SpriteData - nalozymy nizej
                    _recs.Remove(n);
                    _recsGen++;
                }
                if (stale > 0) Log.Info(P + "SpriteData przeladowane (" + stale + " nowych obiektow) - styl B nakladany od nowa.");
                if (foreign > 0) Log.Info(P + foreign + " sprite'ow podmienil w miedzyczasie inny mod - zostaja jego (bez walki).");
                if (wave > 0) Log.Info(P + wave + " sprite'ow poza wybranymi falami - wyglad gry.");
            }
            int applied = 0, skipped = 0;
            foreach (var e in _assets.Entries)
            {
                if (e.Own || e.Wave > maxWave || _recs.ContainsKey(e.Name) || _foreign.Contains(e.Name)) continue;
                Sprite s;
                if (!sd.Sprites.TryGetValue(e.Name, out s) || s == null) continue;   // sprite jeszcze nie zaladowany (np. MCM) - sprobujemy za 1 s
                string why = Allowed(e, s);
                if (why != null)
                {
                    skipped++;
                    if (_skipLogged.Add(e.Name)) Log.Info(P + "pominiety " + e.Name + " - " + why + ".");
                    continue;
                }
                var g = (SpriteGeneric)s;
                var r = new Rec { Sprite = g, OrigPart = g.SpritePart, OrigNine = g.NinePatchParameters, Entry = e };
                Put(g, e.Part, e.NineSet ? e.Nine : g.NinePatchParameters);
                _recs[e.Name] = r;
                _recsGen++;
                applied++;
            }
            if (applied > 0) _readyFrame = _frame;
            if (applied > 0)
                Log.Info(P + "styl B na " + applied + " sprite'ach (razem " + _recs.Count + ", " + LevelNames[level] + ")" + (skipped > 0 ? ", pominietych " + skipped : "") + ".");
        }

        /// <summary>null - mozna przepiac; inaczej powod (log raz na nazwe).</summary>
        private static string Allowed(GlobalSkinAssets299.Entry e, Sprite s)
        {
            var g = s as SpriteGeneric;
            if (g == null) return "nie SpriteGeneric (" + s.GetType().Name + ")";
            if (g.SpritePart == null || g.SpritePart.Category == null) return "bez SpritePart/kategorii";
            if (_assets.Parts.Contains(g.SpritePart)) return null;
            string cat = g.SpritePart.Category.Name ?? "";
            if (cat == GlobalSkinAssets299.CategoryName || cat.StartsWith("arm", StringComparison.OrdinalIgnoreCase)) return "SpritePart z obcej kategorii " + cat;
            if (Excluded(e.Name, cat)) return "na liscie wykluczen (kategoria " + cat + ")";
            if (e.GameW > 0 && e.GameH > 0 && (g.Width != e.GameW || g.Height != e.GameH))
                return "rozmiar w grze " + g.Width + "x" + g.Height + " zamiast " + e.GameW + "x" + e.GameH + " z manifestu (inna wersja moda/gry)";
            return null;
        }

        /// <summary>Wykluczenia stale (siatka bezpieczenstwa obok listy dozwolonej): czcionki, biale kwadraty barwione kolorem, ikony, herby,
        /// portrety, statki, tla menu osad, ekrany ladowania, HUD MP.</summary>
        internal static bool Excluded(string name, string cat)
        {
            if (name == null) return true;
            if (name.StartsWith("BlankWhite", StringComparison.Ordinal)) return true;
            if (cat != null && (cat.StartsWith("ui_fonts", StringComparison.OrdinalIgnoreCase) || cat == "ui_bannericons" || cat == "ui_fullbackgrounds"
                                || cat == "ui_naval_common" || cat.StartsWith("ui_mp", StringComparison.OrdinalIgnoreCase) || cat.StartsWith("ui_loading", StringComparison.OrdinalIgnoreCase)))
                return true;
            string n = name.ToLowerInvariant();
            return n.Contains("icon") || n.Contains("portrait") || n.Contains("heraldry") || n.Contains("banner") || n.StartsWith("ccs", StringComparison.Ordinal)
                   || n.Contains("font");
        }

        private static void Put(SpriteGeneric g, SpritePart part, SpriteNinePatchParameters nine)
        {
            _fPart.SetValue(g, part);
            _fNine.SetValue(g, nine);   // struct - SetValue z kopia (pakowanie)
        }

        // ------------------------------------------------------------ aliasy wygladu gry dla naszych kart na pergaminie
        internal const string KeepPrefix = "Arm299Game\\";
        private static readonly string[] KeepNames =
        {
            "SPGeneral\\SPOptions\\standart_slider_canvas", "SPGeneral\\SPOptions\\standart_slider_fill", "SPGeneral\\SPOptions\\standart_slider_frame",
            "SPGeneral\\SPRecruitment\\slider_thin_bed_vertical",
        };
        private static bool _keepLogged;

        /// <summary>Co 1 s: alias "Arm299Game\nazwa" = osobny SpriteGeneric z oryginalna czescia i 9-slice gry (z zapisu G0 albo z obiektu gry, gdy
        /// G0 go nie ruszalo). Nowy SpriteData albo inna czesc gry (przeladowanie) - alias wpisany od nowa.</summary>
        private static void KeepAliases()
        {
            var sd = UIResourceManager.SpriteData;
            if (sd == null || sd.Sprites == null) return;
            int made = 0;
            foreach (var n in KeepNames)
            {
                Sprite s;
                if (!sd.Sprites.TryGetValue(n, out s)) continue;
                var g = s as SpriteGeneric;
                if (g == null || g.SpritePart == null) continue;
                SpritePart part = g.SpritePart;
                SpriteNinePatchParameters nine = g.NinePatchParameters;
                Rec r;
                if (_recs.TryGetValue(n, out r) && ReferenceEquals(r.Sprite, g)) { part = r.OrigPart; nine = r.OrigNine; }
                else if (_assets != null && _assets.Parts.Contains(part)) continue;   // nasza czesc bez zapisu - nie powielamy
                Sprite cur;
                var a = sd.Sprites.TryGetValue(KeepPrefix + n, out cur) ? cur as SpriteGeneric : null;
                if (a != null && ReferenceEquals(a.SpritePart, part) && SameNine(a.NinePatchParameters, nine)) continue;
                sd.Sprites[KeepPrefix + n] = new SpriteGeneric(KeepPrefix + n, part, in nine);
                made++;
            }
            if (made > 0 && !_keepLogged) { _keepLogged = true; Log.Info(P + "aliasy wygladu gry dla kart na pergaminie: " + made + " (Arm299Game\\...)."); }
        }

        private static bool SameNine(SpriteNinePatchParameters a, SpriteNinePatchParameters b)
        {
            return a.IsValid == b.IsValid && a.LeftWidth == b.LeftWidth && a.RightWidth == b.RightWidth && a.TopHeight == b.TopHeight && a.BottomHeight == b.BottomHeight;
        }

        internal static void RestoreAll(string why)
        {
            if (_recs.Count == 0) return;
            int n = 0, gone = 0;
            var sd = UIResourceManager.SpriteData;
            foreach (var kv in _recs)
            {
                var r = kv.Value;
                try
                {
                    // tylko gdy nasza czesc nadal wpieta (ktos inny mogl podmienic po nas - jego zostawiamy)
                    if (ReferenceEquals(r.Sprite.SpritePart, r.Entry.Part)) { Put(r.Sprite, r.OrigPart, r.OrigNine); n++; }
                    else gone++;
                }
                catch (Exception e) { Log.Error("GlobalSkin299.RestoreAll " + kv.Key, e); }
            }
            _recs.Clear();
            _recsGen++;
            Log.Info(P + "przywrocone " + n + " sprite'ow gry (" + why + ")" + (gone > 0 ? ", " + gone + " juz cudzych" : "") + ".");
        }

        /// <summary>Tekstury zwalniane >= 3 klatki po odpieciu (GPU konczy klatke) - wzor MapBarSkin623.ReleaseOld.</summary>
        private static void ReleaseOld(bool all)
        {
            for (int i = _old.Count - 1; i >= 0; i--)
            {
                if (!all && _frame - _old[i].Value < 3) continue;
                try { _old[i].Key.Release(); } catch (Exception e) { Log.Error("GlobalSkin299.ReleaseOld", e); }
                _old.RemoveAt(i);
            }
        }
    }
}
