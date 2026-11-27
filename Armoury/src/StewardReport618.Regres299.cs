using System;
using System.Collections.Generic;
using System.IO;
using TaleWorlds.CampaignSystem;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Armoury
{
    /// <summary>
    /// 299r5 (kryt-r4 R4-83, R4-87) - CZYSTOSC ZDJECIA I KONTROLE REGRESJI, tylko pod flaga autotestu zdjec (wyglad gry bez zmian):
    ///  1. ZANIECZYSZCZENIA (R4-83: barter z menu Esc i Game Tips, gora623p-osada w trakcie "Saving..."): Dirty299 - menu Esc mapy (z panelem Game Tips)
    ///     albo misji otwarte, gdy zdjecie go nie dotyczy (klucz bez "esc") - zamykane; zapis gry w toku (Campaign.SaveHandler.IsSaving) i 1,5 s po nim
    ///     (napis Saving... gasnie); tekst "Return to the Game" widoczny na ekranie (menu Esc innej warstwy). Bramki Clean299 / Calm299 czekaja do 10 s,
    ///     potem zdjecie z linia BLAD w kontrola-299.txt; Shot zapisuje BLAD, gdy zanieczyszczenie jest na samym zdjeciu.
    ///  2. KONTROLE REGRESJI (R4-87) z drzewa widzetow w chwili zdjecia (zamiast OCR - te same napisy, ktore gra rysuje): FORGE - "Orders" i "Free Build";
    ///     rod (ekran624-rod*) - "FINANCE"; Manage Troops (osada-wybor-oddzialu) - &gt; 0 kart oddzialow (portrety) i pas akcji (Done/Cancel) y &gt; 800;
    ///     ten sam tekst dwa razy w tym samym prostokacie (wojny ROT - ALARM, inne ekrany - UWAGA); X (przycisk zamkniecia) wewnatrz prostokata ramy okna;
    ///     misja - napis "Stamina" w pasie y 1060-1080; naglowki (tekst) &gt;= 16 px od gory na ekranach (bez mapy i swiata gry). Wspolrzedne w skali 1080p.
    ///     Wynik: CrashScribe\zdjecia\raport618\kontrola-299-regresje.txt (zdjecie, kontrola, OK/ALARM/UWAGA, szczegoly) i linie "REGRESJA ALARM" w logu;
    ///     poza gra - tools/raport618/kontrola_zdjec.py dolacza ten plik do raportu i liczy kontrole pikselowe (zolty pas misji, para -on = -off).
    /// </summary>
    internal static partial class StewardReport618
    {
        // ------------------------------------------------------------ 1. zanieczyszczenia zdjecia

        private static long _saveSeen299 = -1;
        private static long _escTextAt299 = -1;
        private static bool _escTextHit299, _saveTextHit299;

        /// <summary>Zdjecie dotyczy menu Esc (klucz albo rodzaj z "esc") - menu Esc nie jest wtedy zanieczyszczeniem.</summary>
        private static bool EscWanted299(string key)
        {
            // opcje w misji / na mapie bywaja otwierane spod menu Esc - menu Esc pod nimi nie jest zanieczyszczeniem (zamkniecie zamknelo by tez opcje)
            return key != null && (key.IndexOf("esc", StringComparison.OrdinalIgnoreCase) >= 0 || key.IndexOf("opcje", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>Powod zanieczyszczenia klatki (null - czysto). fix - menu Esc zamykane.</summary>
        internal static string Dirty299(string key, bool fix)
        {
            if (!Flag299On) return null;
            bool esc = EscWanted299(key);
            try
            {
                if (!esc)
                {
                    var ms = SandBox.View.Map.MapScreen.Instance;
                    if (ms != null && ms.IsEscapeMenuOpened)
                    {
                        if (fix) { try { ms.CloseEscapeMenu(); } catch (Exception e) { Stumble("Dirty299 Esc mapy", e); } }
                        return "menu Esc mapy (z Game Tips) otwarte";
                    }
                    var m = Mission.Current;
                    if (m != null)
                    {
                        var e = EscBeh299(m);
                        if (e != null && Equals(RGet299(e, "IsActive"), true))
                        {
                            if (fix) RCallOk299(e, "OnEscapeMenuToggled", false);
                            return "menu Esc misji otwarte";
                        }
                    }
                }
                var c = Campaign.Current;
                long now = Ms299();
                if (c != null && c.SaveHandler != null && c.SaveHandler.IsSaving) { _saveSeen299 = now; return "zapis gry w toku (Saving...)"; }
                if (_saveSeen299 >= 0 && now - _saveSeen299 < 1500) return "napis Saving... gasnie";
                // drzewo najwyzej co 150 ms: menu Esc innej warstwy (np. nad barterem) - tekst przycisku; 299r5 recenzja (5): napis "Saving..." na ekranie
                // (szybki zapis konczy sie miedzy klatkami bramki - IsSaving go nie lapie, napis zostaje dluzej)
                if (_escTextAt299 < 0 || now - _escTextAt299 >= 150) { _escTextAt299 = now; ScanDirtyTexts299(); }
                if (_saveTextHit299) { _saveSeen299 = now; return "napis Saving... na ekranie"; }
                if (!esc && _escTextHit299) return "menu Esc na ekranie (tekst 'Return to the Game')";
            }
            catch (Exception e) { Stumble("Dirty299", e); }
            return null;
        }

        /// <summary>Jedno przejscie drzewa: tekst przycisku menu Esc i krotki napis zaczynajacy sie od "Saving" (zapis gry).</summary>
        private static void ScanDirtyTexts299()
        {
            _escTextHit299 = false; _saveTextHit299 = false;
            try
            {
                List<Widget> bt; int pp;
                foreach (var t in Texts299(out bt, out pp))
                {
                    if (!_escTextHit299 && t.Text.IndexOf("Return to the Game", StringComparison.OrdinalIgnoreCase) >= 0) _escTextHit299 = true;
                    if (!_saveTextHit299 && t.Text.Length <= 16 && t.Text.StartsWith("Saving", StringComparison.OrdinalIgnoreCase)) _saveTextHit299 = true;
                }
            }
            catch (Exception e) { Stumble("ScanDirtyTexts299", e); }
        }

        /// <summary>Z Shot: zanieczyszczenie na samym zdjeciu - linia BLAD w raporcie (zdjecie zostaje, ocena go odrzuca).</summary>
        private static void DirtyAtShot299(string kind)
        {
            if (!Flag299On) return;
            _escTextAt299 = -1;
            string d = Dirty299(kind, false);
            if (d == null) return;
            Log.Info(P299 + "BLAD: zdjecie " + kind + " z zanieczyszczeniem: " + d + ".");
            PixReport299(kind + "\tBLAD\tzanieczyszczenie przy zdjeciu: " + d);
        }

        // ------------------------------------------------------------ drzewo: teksty i prostokaty

        private static Func<Widget, float> _rgx299, _rgy299, _rsx299, _rsy299;
        private static bool _rgeoTried299;

        private static bool Geo299()
        {
            if (_rgeoTried299) return _rgx299 != null;
            _rgeoTried299 = true;
            try
            {
                _rgx299 = GeoComp299("GlobalPosition", "X"); _rgy299 = GeoComp299("GlobalPosition", "Y");
                _rsx299 = GeoComp299("Size", "X"); _rsy299 = GeoComp299("Size", "Y");
            }
            catch (Exception e) { _rgx299 = null; Stumble("Geo299", e); }
            return _rgx299 != null;
        }

        private static Func<Widget, float> GeoComp299(string prop, string field)
        {
            var p = System.Linq.Expressions.Expression.Parameter(typeof(Widget), "w");
            var v = System.Linq.Expressions.Expression.Property(p, prop);
            var x = System.Linq.Expressions.Expression.PropertyOrField(v, field);
            return System.Linq.Expressions.Expression.Lambda<Func<Widget, float>>(x, p).Compile();
        }

        private struct TxtBox299
        {
            public string Text;
            public float X, Y, R, B;   // skala 1080p
            public Widget W;
        }

        private static float Scale1080299()
        {
            try { var r = TaleWorlds.InputSystem.Input.Resolution; return r.y > 10f ? 1080f / r.y : 1f; } catch { return 1f; }
        }

        private static string WText299(Widget w)
        {
            var t = w as TextWidget;
            if (t != null) return t.Text;
            var rt = w as RichTextWidget;
            if (rt != null) return rt.Text;
            return null;
        }

        private static void Box299(Widget w, float sc, out float x, out float y, out float r, out float b)
        {
            x = _rgx299(w) * sc; y = _rgy299(w) * sc; r = x + _rsx299(w) * sc; b = y + _rsy299(w) * sc;
        }

        /// <summary>Widoczne teksty (IsVisible calej sciezki, alfa sciezki &gt;= 0,5, rozmiar &gt; 2 px) na ekranie na wierzchu.</summary>
        private static List<TxtBox299> Texts299(out List<Widget> buttons, out int portraits)
        {
            var l = new List<TxtBox299>();
            buttons = new List<Widget>();
            portraits = 0;
            if (!Geo299()) return l;
            float sc = Scale1080299();
            foreach (var root in Roots299()) TextsIn299(root, 1f, 0, sc, l, buttons, ref portraits);
            return l;
        }

        private static void TextsIn299(Widget w, float alpha, int depth, float sc, List<TxtBox299> l, List<Widget> buttons, ref int portraits)
        {
            if (w == null || !w.IsVisible || depth > 48) return;
            float a = alpha * w.AlphaFactor;
            if (a < 0.5f) return;
            float x, y, r, b;
            Box299(w, sc, out x, out y, out r, out b);
            bool sized = r - x > 2f && b - y > 2f;
            string t = WText299(w);
            if (sized && !string.IsNullOrEmpty(t) && t.Trim().Length > 0) l.Add(new TxtBox299 { Text = t.Trim(), X = x, Y = y, R = r, B = b, W = w });
            if (sized && w is ButtonWidget) buttons.Add(w);
            if (sized && r - x > 20f && b - y > 20f && TypeNamed299Type(w.GetType(), "ImageIdentifierWidget")) portraits++;
            for (int i = 0; i < w.ChildCount; i++) TextsIn299(w.GetChild(i), a, depth + 1, sc, l, buttons, ref portraits);
        }

        /// <summary>Pierwszy widoczny tekst zawierajacy needle (bez wielkosci liter); null - brak.</summary>
        internal static string TextShown299(string needle)
        {
            try
            {
                List<Widget> bt; int pp;
                foreach (var t in Texts299(out bt, out pp))
                    if (t.Text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return t.Text;
            }
            catch (Exception e) { Stumble("TextShown299", e); }
            return null;
        }

        // ------------------------------------------------------------ 2. kontrole regresji (R4-87)

        private static readonly Dictionary<string, HashSet<string>> _regAlarm299 = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        private static int _regAlarms299, _regShots299;
        private static bool _regHeader299;

        private static bool MissionKind299(string k)
        {
            return k.StartsWith("misja-", StringComparison.Ordinal) || k.StartsWith("arena-", StringComparison.Ordinal) || k.StartsWith("scena-", StringComparison.Ordinal)
                   || k.StartsWith("turniej-", StringComparison.Ordinal) || k.StartsWith("oblezenie-", StringComparison.Ordinal);
        }

        private static void RegLine299(string kind, string check, string res, string detail)
        {
            try
            {
                string dir = Path.Combine(Path.Combine(ShotDir(), "zdjecia"), "raport618");
                Directory.CreateDirectory(dir);
                string head = "";
                if (!_regHeader299)
                {
                    _regHeader299 = true;
                    head = "=== bieg " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv) + " - zdjecie\tkontrola\twynik\tszczegoly ===\n";
                }
                File.AppendAllText(Path.Combine(dir, "kontrola-299-regresje.txt"), head + kind + "\t" + check + "\t" + res + "\t" + detail + "\n");
            }
            catch (Exception e) { Stumble("RegLine299", e); }
            if (res == "ALARM")
            {
                _regAlarms299++;
                Log.Info(P299 + "REGRESJA ALARM " + kind + " [" + check + "]: " + detail + ".");
            }
        }

        private static void RegResult299(string kind, string check, bool ok, string detail, bool alarm = true)
        {
            string baseKind = kind.EndsWith("-off", StringComparison.Ordinal) ? kind.Substring(0, kind.Length - 4) : null;
            if (!ok && baseKind == null)
            {
                HashSet<string> s;
                if (!_regAlarm299.TryGetValue(kind, out s)) _regAlarm299[kind] = s = new HashSet<string>(StringComparer.Ordinal);
                s.Add(check);
            }
            if (baseKind != null)
            {
                // -off: tylko porownanie - ten sam blad w grze bez warstwy = widok/gra, nie skorka
                HashSet<string> s;
                bool onBad = _regAlarm299.TryGetValue(baseKind, out s) && s.Contains(check);
                if (onBad) RegLine299(baseKind, check, "UWAGA", ok ? "w -off w porzadku - blad warstwy B (ALARM wyzej sie liczy)" : "tez w -off (" + detail + ") - widok albo gra, nie tylko skorka");
                return;
            }
            RegLine299(kind, check, ok ? "OK" : (alarm ? "ALARM" : "UWAGA"), detail);
        }

        /// <summary>Z Shot: kontrole regresji widoku z drzewa widzetow w chwili zdjecia.</summary>
        private static void Regres299(string kind)
        {
            if (!Flag299On || kind == null) return;
            try
            {
                List<Widget> buttons; int portraits;
                var tx = Texts299(out buttons, out portraits);
                if (tx.Count == 0 && buttons.Count == 0) return;
                _regShots299++;
                string k = kind.EndsWith("-off", StringComparison.Ordinal) ? kind.Substring(0, kind.Length - 4) : kind;
                bool world = PixWorldKind299(k) || MissionKind299(k) || k.StartsWith("kampania-", StringComparison.Ordinal) && (k == "kampania-powiadomienie" || k == "kampania-szybkie-info");

                // FORGE: zakladki Orders / Free Build (R4-59)
                if (k == "ekran624-kuznia" || k == "ekran624-kuznia-szablon" || k == "ekran624-kuznia-zlecenia")
                {
                    bool o = HasText299(tx, "Orders"), f = HasText299(tx, "Free Build");
                    RegResult299(kind, "forge-zakladki", o && f, "Orders " + (o ? "TAK" : "NIE") + ", Free Build " + (f ? "TAK" : "NIE"));
                }
                // rod: FINANCE (R4-65)
                if (k.StartsWith("ekran624-rod", StringComparison.Ordinal))
                {
                    bool f = HasText299(tx, "FINANCE");
                    RegResult299(kind, "rod-finance", f, "FINANCE " + (f ? "TAK" : "NIE"));
                }
                // Manage Troops: karty oddzialow i pas akcji (R4-1)
                if (k == "osada-wybor-oddzialu")
                {
                    float act = -1f;
                    foreach (var t in tx)
                        if (t.Text.Equals("Done", StringComparison.OrdinalIgnoreCase) || t.Text.Equals("Cancel", StringComparison.OrdinalIgnoreCase)) act = Math.Max(act, t.Y);
                    RegResult299(kind, "manage-troops-karty", portraits > 0, "kart (portretow) " + portraits);
                    RegResult299(kind, "manage-troops-pas-akcji", act > 800f, act < 0 ? "brak Done/Cancel" : "Done/Cancel y " + (int)act);
                }
                // ten sam tekst dwa razy w tym samym prostokacie (R4-17)
                if (!world)
                {
                    string dup = Dup299(tx);
                    bool rot = k.StartsWith("rot-wojny", StringComparison.Ordinal);
                    if (dup != null || rot) RegResult299(kind, "tekst-podwojny", dup == null, dup ?? "brak", rot);
                }
                // X wewnatrz ramy okna (R4-22, R4-48)
                if (!world)
                {
                    string x = CloseOut299(buttons);
                    if (x != null) RegResult299(kind, "x-w-ramie", false, x);
                }
                // misja: stary pasek Stamina przy dolnej krawedzi (R4-24)
                if (MissionKind299(k))
                {
                    string st = null;
                    foreach (var t in tx) if (t.Text.IndexOf("Stamina", StringComparison.OrdinalIgnoreCase) >= 0 && t.B > 1060f) { st = "'" + Cut299(t.Text) + "' y " + (int)t.Y + "-" + (int)t.B; break; }
                    RegResult299(kind, "misja-pas-stamina", st == null, st ?? "brak napisu Stamina w pasie y 1060-1080");
                }
                // naglowki >= 16 px od gory (R4 stale braki)
                if (!world)
                {
                    var top = new List<string>();
                    foreach (var t in tx) if (t.Y < 16f && t.B > 2f && t.R - t.X > 6f) { top.Add("'" + Cut299(t.Text) + "' y " + (int)t.Y); if (top.Count >= 3) break; }
                    if (top.Count > 0) RegResult299(kind, "naglowek-16px", false, string.Join(", ", top.ToArray()), false);   // 299r5 recenzja (7): UWAGA, nie ALARM - gorne paski ekranow 624 i kart
                }
            }
            catch (Exception e) { Stumble("Regres299 " + kind, e); }
        }

        private static string Cut299(string s) { s = (s ?? "").Replace('\n', ' ').Replace('\t', ' '); return s.Length > 40 ? s.Substring(0, 40) + "..." : s; }

        private static bool HasText299(List<TxtBox299> tx, string needle)
        {
            foreach (var t in tx) if (t.Text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>Dwa widzety z tym samym tekstem, ktorych prostokaty pokrywaja sie w &gt;= 60% mniejszego (tekst narysowany dwa razy).</summary>
        private static string Dup299(List<TxtBox299> tx)
        {
            var by = new Dictionary<string, List<TxtBox299>>(StringComparer.Ordinal);
            foreach (var t in tx)
            {
                if (t.Text.Length < 3) continue;
                List<TxtBox299> l;
                if (!by.TryGetValue(t.Text, out l)) by[t.Text] = l = new List<TxtBox299>();
                l.Add(t);
            }
            foreach (var kv in by)
            {
                var l = kv.Value;
                for (int i = 0; i < l.Count; i++)
                    for (int j = i + 1; j < l.Count; j++)
                    {
                        var a = l[i]; var b = l[j];
                        if (ReferenceEquals(a.W, b.W)) continue;
                        float ix = Math.Min(a.R, b.R) - Math.Max(a.X, b.X), iy = Math.Min(a.B, b.B) - Math.Max(a.Y, b.Y);
                        if (ix <= 0f || iy <= 0f) continue;
                        float sa = (a.R - a.X) * (a.B - a.Y), sb = (b.R - b.X) * (b.B - b.Y);
                        float small = Math.Min(sa, sb);
                        // cien tekstu przesuniety o 1-2 px ma ten sam rozmiar - liczy sie tak samo (R4-17: nazwa frakcji narysowana dwa razy)
                        if (small > 1f && ix * iy >= 0.6f * small) return "'" + Cut299(kv.Key) + "' x" + (int)a.X + " y" + (int)a.Y + " i x" + (int)b.X + " y" + (int)b.Y;
                    }
            }
            return null;
        }

        /// <summary>Przycisk zamkniecia (Id z "Close" albo tekst X) poza prostokatem ramy okna (najblizszy przodek &gt;= 300x200, mniejszy niz ekran).</summary>
        private static string CloseOut299(List<Widget> buttons)
        {
            float sc = Scale1080299();
            float sw = 1920f;
            try { var r = TaleWorlds.InputSystem.Input.Resolution; if (r.y > 10f) sw = r.x * 1080f / r.y; } catch { }
            foreach (var bw in buttons)
            {
                string id = bw.Id ?? "";
                bool close = id.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0 || id.Equals("X", StringComparison.Ordinal) || id.IndexOf("Exit", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!close) continue;
                float x, y, r, b;
                Box299(bw, sc, out x, out y, out r, out b);
                if (r - x > 90f || b - y > 90f) continue;   // przycisk z napisem (Close/Exit), nie X
                for (var p = bw.ParentWidget; p != null; p = p.ParentWidget)
                {
                    float px, py, pr, pb;
                    Box299(p, sc, out px, out py, out pr, out pb);
                    if (pr - px < 300f || pb - py < 200f) continue;
                    if (pr - px >= sw * 0.95f || pb - py >= 1080f * 0.95f) break;   // warstwa pelnoekranowa - bez ramy do porownania
                    if (x < px - 0.5f || y < py - 0.5f || r > pr + 0.5f || b > pb + 0.5f)
                        return "'" + id + "' x" + (int)x + "-" + (int)r + " y" + (int)y + "-" + (int)b + " poza rama x" + (int)px + "-" + (int)pr + " y" + (int)py + "-" + (int)pb;
                    break;
                }
            }
            return null;
        }

        /// <summary>Podsumowanie kontroli regresji do logu (z PixSummary299).</summary>
        private static void RegSummary299(string why)
        {
            if (_regShots299 == 0) return;
            Log.Info(P299 + "KONTROLA REGRESJI (" + why + "): zdjec " + _regShots299 + ", alarmow " + _regAlarms299 + " - CrashScribe\\zdjecia\\raport618\\kontrola-299-regresje.txt.");
        }
        // ------------------------------------------------------------ 3. przelacznik -off dla skorki misji i Card5 (R4-85)

        private sealed class ExSw299 { public string Note; public MethodInfoHolder M; }
        private sealed class MethodInfoHolder { public System.Reflection.MethodInfo Mi; public System.Reflection.PropertyInfo Pi; public System.Reflection.FieldInfo Fi; }
        private static List<ExSw299> _exSw299;
        private static bool _exSwMis299;

        /// <summary>Przelaczniki Photo(int) / PhotoMode w Armoury.Skin299Mission i Armoury.Card5 (inne zespoly - tylko przez nazwe); raz na proces.</summary>
        private static void ExtraSwitchFind299()
        {
            if (_exSw299 != null) return;
            _exSw299 = new List<ExSw299>();
            var asm = typeof(StewardReport618).Assembly;
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            foreach (var tn in new[] { "Armoury.Skin299Mission", "Armoury.Card5" })
            {
                try
                {
                    var t = asm.GetType(tn, false);
                    if (t == null) continue;
                    var h = new MethodInfoHolder();
                    string note = null;
                    foreach (var mn in new[] { "Photo", "PhotoSkin" })
                    {
                        var mi = t.GetMethod(mn, F, null, new[] { typeof(int) }, null);
                        if (mi != null) { h.Mi = mi; note = tn + "." + mn + "(int)"; break; }
                    }
                    if (note == null)
                    {
                        var pi = t.GetProperty("PhotoMode", F);
                        if (pi != null && pi.PropertyType == typeof(int) && pi.CanWrite) { h.Pi = pi; note = tn + ".PhotoMode"; }
                        else
                        {
                            var fi = t.GetField("PhotoMode", F);
                            if (fi != null && fi.FieldType == typeof(int) && !fi.IsInitOnly) { h.Fi = fi; note = tn + ".PhotoMode"; }
                        }
                    }
                    if (note == null) continue;
                    _exSw299.Add(new ExSw299 { Note = note, M = h });
                    if (tn == "Armoury.Skin299Mission") _exSwMis299 = true;
                }
                catch (Exception e) { Stumble("ExtraSwitchFind299 " + tn, e); }
            }
            Log.Info(P299 + "przelaczniki -off poza warstwa globalna: " + (_exSw299.Count > 0 ? string.Join(", ", _exSw299.ConvertAll(x => x.Note).ToArray()) : "brak")
                     + (_exSwMis299 ? "" : " - skorka misji (Skin299Mission) bez przelacznika: HUD/rozkazy/tablica/szyk/RBM w misji BEZ par -off (R4-85: -off = on); opcje i Esc z para") + ".");
        }

        /// <summary>Z GlobalSkin299: ta sama wartosc (0 - wylaczona, -1 - jak w MCM) dla dodatkowych przelacznikow.</summary>
        private static void ExtraSwitch299(int v)
        {
            ExtraSwitchFind299();
            foreach (var x in _exSw299)
            {
                try
                {
                    if (x.M.Mi != null) x.M.Mi.Invoke(null, new object[] { v });
                    else if (x.M.Pi != null) x.M.Pi.SetValue(null, v, null);
                    else if (x.M.Fi != null) x.M.Fi.SetValue(null, v);
                }
                catch (Exception e) { Stumble("ExtraSwitch299 " + x.Note, e); }
            }
        }

        /// <summary>Pary -off w misji: przelacznik warstwy globalnej i przelacznik skorki misji (inaczej -off = on, R4-85).</summary>
        internal static bool MisOff299 { get { if (!Off299) return false; ExtraSwitchFind299(); return _exSwMis299; } }

        /// <summary>Para -off kroku misji: opcje i menu Esc to warstwa globalna (para ma sens zawsze); HUD, rozkazy, tablica, szyk, paski RBM -
        /// tylko gdy skorka misji ma przelacznik (inaczej -off = on).</summary>
        private static bool MisOffFor299(string step)
        {
            if (!Off299) return false;
            return step == "opcje" || step == "esc" || MisOff299;
        }

        // ------------------------------------------------------------ 4. kamera rozmowy w scenie (R4-83 "kamera na stol")

        private static Agent _m299ConvAgent;
        private static float _m299FocusAt = -1f;
        private static Vec3 _m299FocusPos;

        /// <summary>Krok rozmowa: rozmowa trwa, kamera (CustomCamera rozmowy albo bojowa) patrzy na oczy rozmowcy (kat &lt; 22 st.) i stoi od 0,6 s.</summary>
        private static string ConvFocus299(Mission m)
        {
            if (!ConvOn299()) return "rozmowa zamknieta";
            try
            {
                var ms = TaleWorlds.ScreenSystem.ScreenManager.TopScreen as TaleWorlds.MountAndBlade.View.Screens.MissionScreen;
                if (ms == null) return null;
                var cam = ms.CustomCamera ?? ms.CombatCamera;
                if (cam == null) return null;
                var a = _m299ConvAgent;
                if (a == null || !a.IsActive()) return null;   // rozmowa nie nasza (np. mistrz areny) - bez kontroli kamery
                var p = cam.Position;
                if (_m299FocusAt < 0f || p.Distance(_m299FocusPos) > 0.03f) { _m299FocusPos = p; _m299FocusAt = _m299Clock; }
                var d = a.GetEyeGlobalPosition() - p;
                float len = d.Length;
                if (len < 0.1f) return null;
                d = d * (1f / len);
                float dot = Vec3.DotProduct(d, cam.Direction);
                if (dot < 0.93f) return "kamera rozmowy nie na rozmowcy (" + (int)(Math.Acos(Math.Max(-1f, Math.Min(1f, dot))) * 180.0 / Math.PI) + " st., kamera " + (ms.CustomCamera != null ? "rozmowy" : "bojowa") + ")";
                if (_m299Clock - _m299FocusAt < 0.6f) return "kamera rozmowy w ruchu";
            }
            catch (Exception e) { Stumble("ConvFocus299", e); }
            return null;
        }
    }
}
