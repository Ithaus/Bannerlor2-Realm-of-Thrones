using System;

namespace Armoury
{
    /// <summary>
    /// 623e - zdjecie dymka na pergaminie pod ta sama flaga co 618/619/622/623 (CrashScribe\armoury-raport618.flag): RAZ w sekwencji zdjec kart - przy karcie
    /// rachunku (etap 61, po zdjeciu "wszystko rozwiniete") albo, gdy jej nie bylo, przy karcie lupu (etap 7). Najechanie udawane prawdziwa droga
    /// (ExecuteHoverBegin pierwszego wiersza / sekcji z podpowiedzia, inaczej przycisku z podpowiedzia; bez zadnej - ParchTip623.Show z tekstem probnym),
    /// po ok. 1,5 s zdjecie raport618-karta5-podpowiedz, potem ExecuteHoverEnd. Dymek stoi przy myszce (tam, gdzie akurat jest). Klucz ParchmentTooltip623 NIE
    /// albo dymek niezarejestrowany - linia "POMINIETE" i nic.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _tipTried623, _tipShown623;
        private static string _tipNote623 = "";
        private static Action _tipEnd623;

        /// <summary>Wola etap z otwarta karta; true - dymek pokazany, zdjecie przy nastepnym etapie (TipShotTake623).</summary>
        private static bool TipShotBegin623()
        {
            if (_tipTried623) return false;
            _tipTried623 = true;
            _tipShown623 = false; _tipEnd623 = null;
            try
            {
                if (!ParchTip623.On) { Log.Info(P + "zdjecie dymka na pergaminie (623e) POMINIETE: klucz ParchmentTooltip623 NIE albo dymek " + ParchTip623.StatusText + "."); return false; }
                var vm = Card5.IsOpen ? Card5.Current : null;
                if (vm == null) { Log.Info(P + "zdjecie dymka na pergaminie (623e) POMINIETE: karta zamknieta."); return false; }
                foreach (var s in vm.Sections)
                {
                    if (!string.IsNullOrEmpty(s.HintText)) { var sx = s; sx.ExecuteHoverBegin(); _tipEnd623 = sx.ExecuteHoverEnd; _tipNote623 = "sekcja \"" + s.Title + "\""; break; }
                    foreach (var r in s.Rows)
                    {
                        if (!string.IsNullOrEmpty(r.HintText)) { var rx = r; rx.ExecuteHoverBegin(); _tipEnd623 = rx.ExecuteHoverEnd; _tipNote623 = "wiersz \"" + r.Label + "\""; break; }
                    }
                    if (_tipEnd623 != null) break;
                }
                if (_tipEnd623 == null)
                {
                    foreach (var b in vm.Buttons)
                    {
                        if (!string.IsNullOrEmpty(b.Tip)) { var bx = b; bx.ExecuteHoverBegin(); _tipEnd623 = bx.ExecuteHoverEnd; _tipNote623 = "przycisk \"" + b.Text + "\""; break; }
                    }
                }
                if (_tipEnd623 == null)
                {
                    ParchTip623.Show("Horses the hand-out did not give to a fit rider. A sample hint of the parchment card, long enough to wrap onto a second line.");
                    _tipEnd623 = ParchTip623.Hide; _tipNote623 = "tekst probny (karta bez podpowiedzi)";
                }
                _tipShown623 = true;
                return true;
            }
            catch (Exception e) { Stumble("TipShot623.Begin", e); return false; }
        }

        private static void TipShotTake623()
        {
            if (!_tipShown623) return;
            _tipShown623 = false;
            try { Log.Info(P + "zdjecie dymka na pergaminie (623e) - " + _tipNote623 + ": " + Shot("karta5-podpowiedz") + "."); }
            catch (Exception e) { Stumble("TipShot623.Shot", e); }
            try { if (_tipEnd623 != null) _tipEnd623(); } catch { }
            _tipEnd623 = null;
        }
    }
}
