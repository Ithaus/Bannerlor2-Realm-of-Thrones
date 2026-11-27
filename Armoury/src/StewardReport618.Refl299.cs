using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 299 - WSPOLNE DLA ZDJEC "KAZDY WIDOK" (StewardReport618.Views299.cs - kampania, Mission299.cs - misja, Menu299.cs - menu glowne i ladowanie):
    /// odczyt pliku-przelacznika armoury-raport618.flag (slowa biegu), przelacznik warstwy globalnej GlobalSkin299 (inny zespol - tylko przez nazwe, bez
    /// zaleznosci przy kompilacji) i odbicie (pola, wlasciwosci, metody cudzych modow i prywatne gry).
    /// SLOWA W PLIKU FLAGI (male litery, oddzielone spacja, przecinkiem albo nowa linia; pusty plik albo brak znanych slow = wszystko):
    ///   stare      - dawny lancuch zdjec 618-625 (pasek, karty, menu osad, ekrany 624...);
    ///   kampania299 - widoki 299 w kampanii (etapy 240-247, po dawnym lancuchu albo zamiast niego);
    ///   misja299   - zdjecia w misjach (bitwa, oblezenie, turniej, arena, scena) i "przy okazji" po bitwie (lup, okup, scena);
    ///   menu299    - menu glowne i ekran ladowania (przed wczytaniem zapisu);
    ///   bezoff     - bez zdjec "-off" (warstwa globalna wylaczona) w widokach 299.
    /// </summary>
    internal static partial class StewardReport618
    {
        internal const string P299 = "Raport (618): zdjecia 299: ";
        private const BindingFlags RF299 = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static string[] _flag299;      // slowa pliku flagi (null - nie czytano; pusta tablica - plik pusty)
        private static int _flag299Ok = -1;    // -1 nie sprawdzano, 0 brak flagi albo nie autotest, 1 jest

        /// <summary>Plik flagi jest i autotest CrashScribe (LogGate 1/2). Raz na proces (plik kladzie skrypt przed biegiem).</summary>
        internal static bool Flag299On
        {
            get
            {
                if (_flag299Ok >= 0) return _flag299Ok == 1;
                if (_flag299 != null && !_flag299File) return false;   // brak pliku - bez sprawdzania trybu co klatke
                // recenzja 299: poza kampania (menu glowne) wynik bez pamieci - tryb LogGate (odbicie) najwyzej co 2 s, nie co klatke
                if (_flag299 != null && unchecked(Environment.TickCount - _flag299MenuTick) < 2000 && TaleWorlds.CampaignSystem.Campaign.Current == null) return _flag299MenuOk;
                if (_flag299 == null)
                {
                    // plik czytany raz na proces (kladzie go skrypt przed startem gry)
                    string text = null;
                    try
                    {
                        string f = Path.Combine(ShotDir(), FlagName);
                        if (File.Exists(f)) { _flag299File = true; text = File.ReadAllText(f); }
                    }
                    catch { }
                    var wl = new List<string>();
                    if (text != null)
                        foreach (var w in text.Split(new[] { ' ', ',', ';', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)) wl.Add(w.Trim().ToLowerInvariant());
                    _flag299 = wl.ToArray();
                }
                int m = LogGate.Mode;
                bool ok = _flag299File && (m == 1 || m == 2);
                var words = _flag299;
                // tryb LogGate pewny dopiero w kampanii - poza kampania (menu glowne) wynik bez pamieci
                if (TaleWorlds.CampaignSystem.Campaign.Current != null) _flag299Ok = ok ? 1 : 0;
                _flag299MenuTick = Environment.TickCount; _flag299MenuOk = ok;
                if (ok && !_flag299Logged)
                {
                    _flag299Logged = true;
                    Log.Info(P299 + "plik " + FlagName + " - slowa: " + (words.Length > 0 ? string.Join(" ", words) : "(brak - wszystko)") + " -> stare " + (Want299("stare") ? "TAK" : "NIE")
                             + ", kampania299 " + (Want299("kampania299") ? "TAK" : "NIE") + ", misja299 " + (Want299("misja299") ? "TAK" : "NIE") + ", menu299 " + (Want299("menu299") ? "TAK" : "NIE")
                             + ", -off " + (Want299("bezoff") ? "NIE (bezoff)" : "TAK gdy jest klucz") + ".");
                }
                return ok;
            }
        }

        private static bool _flag299Logged, _flag299File, _flag299MenuOk;
        private static int _flag299MenuTick;

        private static readonly string[] Known299 = { "stare", "kampania299", "misja299", "menu299" };

        /// <summary>Slowo w pliku flagi. Bez zadnego slowa biegu (stare/kampania299/misja299/menu299) - wszystkie biegi wlaczone; "bezoff" tylko gdy wpisane.</summary>
        internal static bool Want299(string word)
        {
            var w = _flag299;
            if (w == null) return word != "bezoff";
            bool any = false;
            foreach (var x in w) foreach (var k in Known299) if (x == k) any = true;
            if (word == "bezoff") return Array.IndexOf(w, "bezoff") >= 0;
            if (!any) return true;
            return Array.IndexOf(w, word) >= 0;
        }

        // ------------------------------------------------------------ warstwa globalna GlobalSkin299 (zdjecia -off)

        // Recenzja 299: zespol globalna wystawia GlobalSkin299.Photo(int): -1 = klucz gracza (MCM), 0..4 = poziom chwilowo (klucze MCM nietkniete,
        // zmiana od nastepnego odczytu kluczy). Klucz Settings.GlobalSkin299 (int) nadpisuje Dropdown MCM co sekunde - zapas przez Settings bez sensu, usuniety.
        private static int _gs299Kind = -1;    // -1 nie szukano, 0 brak, 1 metoda Photo(int) / PhotoSkin(int), 2 pole/wlasciwosc PhotoMode (int)
        private static MethodInfo _gs299Method;
        private static MemberInfo _gs299Member;
        private static bool _gs299Changed;
        private static int _gs299Owners;
        private static string _gs299Note = "";

        /// <summary>Opis przelacznika warstwy globalnej (do logu); null - nie ma (zdjecia -off pomijane).</summary>
        internal static string GlobalSkin299Find()
        {
            if (_gs299Kind < 0)
            {
                _gs299Kind = 0;
                try
                {
                    var asm = typeof(StewardReport618).Assembly;
                    foreach (var tn in new[] { "Armoury.GlobalSkin299", "Armoury.GlobalSkin", "Armoury.ScreenSkin299" })
                    {
                        var t = asm.GetType(tn, false);
                        if (t == null) continue;
                        foreach (var mn in new[] { "Photo", "PhotoSkin" })
                        {
                            var mi = t.GetMethod(mn, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(int) }, null);
                            if (mi != null) { _gs299Kind = 1; _gs299Method = mi; _gs299Note = tn + "." + mn + "(int)"; break; }
                        }
                        if (_gs299Kind > 0) break;
                        var pi = t.GetProperty("PhotoMode", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        if (pi != null && pi.PropertyType == typeof(int) && pi.CanWrite) { _gs299Kind = 2; _gs299Member = pi; _gs299Note = tn + ".PhotoMode"; break; }
                        var fi = t.GetField("PhotoMode", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        if (fi != null && fi.FieldType == typeof(int)) { _gs299Kind = 2; _gs299Member = fi; _gs299Note = tn + ".PhotoMode"; break; }
                    }
                }
                catch (Exception e) { Stumble("GlobalSkin299Find", e); _gs299Kind = 0; }
                Log.Info(P299 + "przelacznik warstwy globalnej: " + (_gs299Kind > 0 ? _gs299Note : "BRAK (ani GlobalSkin299.Photo(int), ani PhotoSkin/PhotoMode) - zdjecia -off pomijane") + ".");
            }
            return _gs299Kind > 0 ? _gs299Note : null;
        }

        /// <summary>Zdjecia -off w tym biegu: przelacznik jest i nie ma slowa "bezoff".</summary>
        internal static bool Off299 { get { return !Want299("bezoff") && GlobalSkin299Find() != null; } }

        /// <summary>Warstwa globalna na zdjecie: 0 - wylaczona, -1 - jak w MCM (cofniecie). Klucze MCM nietkniete.</summary>
        internal static void GlobalSkin299(int mode)
        {
            if (GlobalSkin299Find() == null) return;
            // 299r3 (R2-71): licznik wlascicieli - para -off karty menu (Menu622) i widoku/misji nie cofaja sobie nawzajem warstwy w trakcie zdjecia
            if (mode >= 0) { if (++_gs299Owners > 1) return; }
            else
            {
                if (_gs299Owners > 0) _gs299Owners--;
                if (_gs299Owners > 0) return;
            }
            if (mode < 0 && !_gs299Changed) return;
            try
            {
                int v = mode < 0 ? -1 : 0;
                if (_gs299Kind == 1) _gs299Method.Invoke(null, new object[] { v });
                else if (_gs299Member is PropertyInfo pp) pp.SetValue(null, v, null);
                else ((FieldInfo)_gs299Member).SetValue(null, v);
                ExtraSwitch299(v);   // 299r5 (R4-85): ten sam przelacznik dla Skin299Mission i Card5 (gdy maja Photo / PhotoMode)
                _gs299Changed = mode >= 0;
                Log.Info(P299 + "warstwa globalna " + (mode >= 0 ? "WYLACZONA na zdjecie -off" : "z powrotem jak w MCM") + " (" + _gs299Note + ").");
            }
            catch (Exception e) { Stumble("GlobalSkin299", e); }
        }

        /// <summary>299r3: koniec gry - licznik wlascicieli od zera i warstwa jak w MCM (gdy byla zmieniona).</summary>
        internal static void GlobalSkin299Reset()
        {
            if (_gs299Owners <= 0 && !_gs299Changed) return;
            _gs299Owners = 1;
            GlobalSkin299(-1);
            _gs299Owners = 0;
        }

        // ------------------------------------------------------------ miekki limit biegu CrashScribe

        /// <summary>Sekundy do miekkiego limitu biegu autotestu (CrashScribe.Autotest.LimitS, liczony od startu procesu gry - jak Autotest.SecondsLeft);
        /// bez autotestu albo bez limitu - float.MaxValue.</summary>
        internal static float LimitLeft299()
        {
            try
            {
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.GetName().Name != "CrashScribe") continue;
                    var t = asm.GetType("CrashScribe.Autotest", false);
                    var f = t != null ? t.GetField("LimitS", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) : null;
                    if (f == null || f.FieldType != typeof(int)) return float.MaxValue;
                    int lim = (int)f.GetValue(null);
                    if (lim <= 0) return float.MaxValue;
                    double up = (DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalSeconds;
                    return (float)(lim - up);
                }
            }
            catch (Exception e) { Stumble("LimitLeft299", e); }
            return float.MaxValue;
        }

        // ------------------------------------------------------------ odbicie

        private static object RMember299(MemberInfo m, object o)
        {
            if (m is FieldInfo f) return f.GetValue(o);
            if (m is PropertyInfo p) return p.GetValue(o, null);
            return null;
        }

        /// <summary>Pole albo wlasciwosc (takze prywatne, z klas bazowych). o moze byc Type - wtedy statyczne. null - brak.</summary>
        internal static object RGet299(object o, string name)
        {
            if (o == null) return null;
            var t = o as Type ?? o.GetType();
            object inst = o is Type ? null : o;
            for (; t != null; t = t.BaseType)
            {
                try
                {
                    var f = t.GetField(name, RF299 | BindingFlags.DeclaredOnly);
                    if (f != null) return f.GetValue(inst);
                    var p = t.GetProperty(name, RF299 | BindingFlags.DeclaredOnly);
                    if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(inst, null);
                }
                catch (AmbiguousMatchException) { }
            }
            return null;
        }

        internal static bool RSet299(object o, string name, object v)
        {
            if (o == null) return false;
            var t = o as Type ?? o.GetType();
            object inst = o is Type ? null : o;
            for (; t != null; t = t.BaseType)
            {
                var f = t.GetField(name, RF299 | BindingFlags.DeclaredOnly);
                if (f != null) { f.SetValue(inst, v); return true; }
                var p = t.GetProperty(name, RF299 | BindingFlags.DeclaredOnly);
                if (p != null && p.CanWrite) { p.SetValue(inst, v, null); return true; }
            }
            return false;
        }

        /// <summary>Metoda o nazwie i liczbie argumentow (argc &lt; 0 - dowolna; parametry opcjonalne licza sie jako mozliwe do pominiecia).</summary>
        internal static MethodInfo RMethod299(Type t, string name, int argc)
        {
            for (; t != null; t = t.BaseType)
                foreach (var m in t.GetMethods(RF299 | BindingFlags.DeclaredOnly))
                {
                    if (m.Name != name || m.IsGenericMethodDefinition) continue;
                    if (argc < 0) return m;
                    var ps = m.GetParameters();
                    int need = 0;
                    foreach (var p in ps) if (!p.IsOptional) need++;
                    if (argc >= need && argc <= ps.Length) return m;
                }
            return null;
        }

        /// <summary>Wywolanie metody (o - obiekt albo Type dla statycznych); brakujace parametry opcjonalne - wartosci domyslne. ok = false - brak metody.</summary>
        internal static object RCall299(object o, string name, out bool ok, params object[] args)
        {
            ok = false;
            if (o == null) return null;
            var t = o as Type ?? o.GetType();
            object inst = o is Type ? null : o;
            var m = RMethod299(t, name, args != null ? args.Length : 0);
            if (m == null) return null;
            var ps = m.GetParameters();
            var a = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
            {
                if (args != null && i < args.Length) a[i] = args[i];
                else a[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : (ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null);
            }
            ok = true;
            try { return m.Invoke(inst, a); }
            catch (TargetInvocationException e) { throw e.InnerException ?? e; }
        }

        internal static bool RCallOk299(object o, string name, params object[] args)
        {
            bool ok;
            RCall299(o, name, out ok, args);
            return ok;
        }

        internal static Type RType299(string name)
        {
            try { return AccessTools.TypeByName(name); } catch { return null; }
        }

        /// <summary>Nazwa typu ekranu na wierzchu i liczba jego warstw (do logu i klucza "wyrenderowane").</summary>
        internal static string TopNote299()
        {
            var t = ScreenManager.TopScreen;
            if (t == null) return "-";
            int n = 0;
            try { n = t.Layers != null ? t.Layers.Count : 0; } catch { }
            return t.GetType().Name + "/" + n;
        }
    }
}
