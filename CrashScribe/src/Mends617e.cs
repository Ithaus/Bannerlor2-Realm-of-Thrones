using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace CrashScribe
{
    /// <summary>
    /// 617e (crash autotestu at-279d 17.11 15:34:43, pierwsza bitwa w polu): NullReferenceException w MissionScreen.ApplyBannerTextureToMesh
    /// &lt;- ThumbnailCache.OnThumbnailRenderCompleted &lt;- ThumbnailCacheManager.OnThumbnailRenderComplete. Gra (MissionScreen.OnEquipItemsFromSpawnEquipment)
    /// dla zbroi z using_tableau i siatki z tagiem banner_replacement_mesh zleca render herbu, a herb naklada dopiero odroczony callback - na siatke,
    /// ktora silnik juz przebudowal (tabardy ROT: siatka herbu = plotno) - GetMaterial()/CreateCopy()/GetShader() zwraca null i NRE. Petla callbackow
    /// ThumbnailCache nie ma try/catch, wiec jeden zly agent wywraca gre. Naprawa u zrodla: Armoury UniqueStandInNoTableau617e (zamiennik unikatu
    /// bez zbroi z herbem). Tu bezpiecznik: prefiks na 5 bliznieczych metodach gry (MissionScreen, AgentVisuals, BasicCharacterTableau, GauntletSceneNotification,
    /// CharacterTableau) - to samo cialo co gra, ale z kontrola null na kazdym kroku i catch; brak materialu/shadera = herb pominiety (zbroja
    /// bez herbu), wyjatek nie wychodzi do petli ThumbnailCache. Klucz Config.BannerArmourGuard617e (settings.xml, domyslnie true; false = latka
    /// nie wpieta). Linia przy wpieciu, linia przy pierwszym pominieciu danej siatki (najwyzej 30 na sesje) i raport zbiorczy na koniec misji.
    /// Recenzja 617e: piata kopia GauntletSceneNotification (sceny powiadomien); siatka w logu tylko jako wskaznik; licznik miedzy misjami osobno.
    /// Ryzyko szczatkowe: siatka juz zwolniona (wiszacy wskaznik) - tego kontrola po stronie managed nie wykryje; nie jest wpieta sama petla
    /// ThumbnailCache.OnThumbnailRenderCompleted/ThumbnailCacheManager.OnThumbnailRenderComplete - inny callback herbu (np. lambda Banner Fix
    /// na spear_banner z mat.SetShaderFlags) nadal moze ja wywrocic.
    /// </summary>
    internal static class BannerArmourGuard
    {
        private const string P = "Mends: herb na zbroi (617e) ";
        private static bool _tried, _ok;
        private static int _done, _noMesh, _noMat, _noCopy, _noShader, _err;
        private static int _doneAll, _skipAll, _named;
        private static readonly HashSet<string> _seen = new HashSet<string>();

        /// <summary>Raz na proces (OnBeforeInitialModuleScreenSetAsRoot). Nie rzuca.</summary>
        internal static void Install(Harmony h)
        {
            if (_tried) return;
            _tried = true;
            try
            {
                if (!Config.BannerArmourGuard617e) { Scribe.Line(P + "WYLACZONE (BannerArmourGuard617e=false) - ApplyBannerTextureToMesh jak w grze."); return; }
                if (h == null) { Scribe.Line(P + "NIE wpiete - brak instancji Harmony."); return; }
                string[] types =
                {
                    "TaleWorlds.MountAndBlade.View.Screens.MissionScreen",
                    "TaleWorlds.MountAndBlade.View.AgentVisuals",
                    "TaleWorlds.MountAndBlade.View.Tableaus.BasicCharacterTableau",
                    "TaleWorlds.MountAndBlade.View.Tableaus.CharacterTableau",
                    // recenzja 617e B3: piata kopia - sceny powiadomien (siatki z tagiem banner_replacement_mesh), prywatna, instancyjna
                    "TaleWorlds.MountAndBlade.GauntletUI.SceneNotification.GauntletSceneNotification",
                };
                int ok = 0;
                var miss = new List<string>();
                var pre = new HarmonyMethod(typeof(BannerArmourGuard), nameof(Prefix)) { priority = Priority.First };
                foreach (var tn in types)
                {
                    string shortName = tn.Substring(tn.LastIndexOf('.') + 1);
                    try
                    {
                        var t = AccessTools.TypeByName(tn);
                        var m = t != null ? AccessTools.DeclaredMethod(t, "ApplyBannerTextureToMesh", new[] { typeof(Mesh), typeof(Texture) }) : null;
                        if (m == null || m.ReturnType != typeof(void)) { miss.Add(shortName + (t == null ? " (brak typu)" : " (brak metody)")); continue; }
                        h.Patch(m, prefix: pre);
                        ok++;
                    }
                    catch (Exception e) { miss.Add(shortName + " (" + e.GetType().Name + ")"); }
                }
                _ok = ok > 0;
                Scribe.Line(P + "- prefiks ApplyBannerTextureToMesh wpiety " + ok + "/" + types.Length
                            + (miss.Count > 0 ? ", nie wpiete: " + string.Join(", ", miss.ToArray()) : "")
                            + " (siatka bez materialu/shadera = herb pominiety zamiast NRE w petli ThumbnailCache).");
            }
            catch (Exception e) { Scribe.Line(P + "NIE wpiete - " + e.GetType().Name + ": " + e.Message); }
        }

        internal static bool Installed { get { return _ok; } }

        /// <summary>Prefiks: cialo gry z kontrola null; zawsze false (oryginal nie biegnie). __0 = siatka zbroi, __1 = tekstura herbu.</summary>
        public static bool Prefix(Mesh __0, Texture __1)
        {
            string stage = "siatka";
            try
            {
                if ((object)__0 == null || __0.Pointer == UIntPtr.Zero || (object)__1 == null || __1.Pointer == UIntPtr.Zero)
                { Interlocked.Increment(ref _noMesh); return false; }
                stage = "material";
                Material mat = __0.GetMaterial();
                if ((object)mat == null || mat.Pointer == UIntPtr.Zero) { Interlocked.Increment(ref _noMat); Seen(__0, "brak materialu"); return false; }
                stage = "kopia";
                Material copy = mat.CreateCopy();
                if ((object)copy == null || copy.Pointer == UIntPtr.Zero) { Interlocked.Increment(ref _noCopy); Seen(__0, "brak kopii materialu"); return false; }
                stage = "tekstura";
                copy.SetTexture((Material.MBTextureType)1, __1);
                stage = "shader";
                Shader sh = copy.GetShader();
                if ((object)sh == null || sh.Pointer == UIntPtr.Zero) { Interlocked.Increment(ref _noShader); Seen(__0, "brak shadera"); return false; }
                uint mask = (uint)sh.GetMaterialShaderFlagMask("use_tableau_blending", true);
                copy.SetShaderFlags(copy.GetShaderFlags() | mask);
                stage = "nalozenie";
                __0.SetMaterial(copy);
                Interlocked.Increment(ref _done);
            }
            catch (Exception e)
            {
                Interlocked.Increment(ref _err);
                Seen(__0, "wyjatek " + e.GetType().Name + " (" + stage + ")");
            }
            return false;
        }

        /// <summary>Jedna linia na siatke i powod (najwyzej 30 na sesje). Recenzja 617e B4: tylko wskaznik siatki (hex) - zadnych dalszych wywolan
        /// natywnych (mesh.Name = IMesh.GetName) na siatce, ktora moze juz byc zwolniona; natywnego AV .NET Framework nie zlapie.</summary>
        private static void Seen(Mesh mesh, string why)
        {
            try
            {
                string name = "?";
                try { if ((object)mesh != null) name = "0x" + mesh.Pointer.ToUInt64().ToString("X"); } catch { }
                string key = name + "|" + why;
                lock (_seen)
                {
                    if (_named >= 30 || !_seen.Add(key)) return;
                    _named++;
                }
                Scribe.Line(P + "pominiety herb: siatka " + name + " - " + why + " (zbroja bez herbu zamiast wywrotki gry).");
            }
            catch { }
        }

        private static void Flush(string kind, string how)
        {
            int d = Interlocked.Exchange(ref _done, 0), a = Interlocked.Exchange(ref _noMesh, 0), b = Interlocked.Exchange(ref _noMat, 0),
                c = Interlocked.Exchange(ref _noCopy, 0), s = Interlocked.Exchange(ref _noShader, 0), e = Interlocked.Exchange(ref _err, 0);
            int skip = a + b + c + s + e;
            _doneAll += d; _skipAll += skip;
            if (d + skip == 0) return;
            Scribe.Line(P + (kind.StartsWith("poza", StringComparison.Ordinal) ? "" : "misja ") + kind + ": nalozone " + d + ", pominiete " + skip + " (brak siatki/tekstury " + a + ", brak materialu " + b
                        + ", brak kopii " + c + ", brak shadera " + s + ", wyjatki " + e + ") | sesja: nalozone " + _doneAll + ", pominiete " + _skipAll
                        + " | koniec: " + how + ".");
        }

        /// <summary>Zachowanie misji (SubModuleMain.OnMissionBehaviorInitialize, gdy prefiks wpiety) - raport zbiorczy na koniec misji.</summary>
        internal sealed class Logic : MissionLogic
        {
            private bool _fin;
            private string _kind = "-";

            public override void AfterStart()
            {
                base.AfterStart();
                // recenzja 617e B4: wywolania miedzy misjami (ekwipunek, druzyna, encyklopedia - CharacterTableau/BasicCharacterTableau; sceny powiadomien)
                // osobno - inaczej wpadalyby do raportu tej misji
                try { Flush("poza misja (od poprzedniej misji: ekwipunek, druzyna, encyklopedia, powiadomienia)", "start misji"); } catch { }
                try
                {
                    var m = Mission;
                    _kind = m == null ? "?" : m.IsSiegeBattle ? "oblezenie" : m.IsFieldBattle ? "pole" : "inna";
                }
                catch { _kind = "?"; }
            }

            protected override void OnEndMission() { if (!_fin) { _fin = true; try { Flush(_kind, "koniec misji"); } catch { } } base.OnEndMission(); }

            public override void OnRemoveBehavior() { if (!_fin) { _fin = true; try { Flush(_kind, "zdjete zachowanie"); } catch { } } base.OnRemoveBehavior(); }
        }
    }
}
