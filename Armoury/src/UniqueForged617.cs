using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>
    /// 617a KUZNIA GRACZA (Jeff 17.11: "Ja moge wykuc wiecej rzeczy - jak rozbiore oryginal, przetopie go lub naucze sie wzoru, moge kuc wiecej").
    /// Ksiega sztuk unikatow (UniqueCanon, bez stali valyrianskiej - te ma rejestr ValyrianBlades) wykutych przez gracza: id -> ile sztuk WYKUTO
    /// (sprzedaz, dar, zgubienie nic nie odejmuja - recenzja 617: odejmuje tylko przetop/rozbiorka, Unmade; ksiega Perk511 maleje przy sprzedazy, wiec tu osobna). Dopisuje Perk511.Made
    /// (wszystkie drogi wydania wyrobu: Forge.Deliver, Forge.Finish, Forge.Smith bez zegara, awaryjne wydanie ForgeClock).
    /// Skutek: UniqueCanon.Limit(id) = limit z kanonu + wykute - spis 616 (UniqueCensus.Fix, PlayerShare/PlayerKeep, drzwi DTE) nie zabiera sztuk
    /// wykutych przez gracza, takze sprzedanych albo danych komus (liczy sie liczba sztuk w swiecie, nie kto je ma). Zapis: arm_uniq_forged617
    /// (SaveText, wlasny try). Nowa kampania - pusto (Reset w konstruktorze ArmouryBehavior).
    /// </summary>
    internal static class UniqueForged617
    {
        private static readonly Dictionary<string, int> _forged = new Dictionary<string, int>();

        internal static void Reset() { _forged.Clear(); }

        internal static int Count(string id)
        {
            int n;
            return id != null && _forged.TryGetValue(id, out n) ? n : 0;
        }

        internal static int Total { get { return _forged.Values.Sum(); } }

        /// <summary>Perk511.Made: wyrob kuzni gracza. Tylko unikaty z UniqueCanon (limit z kanonu, bez stali valyrianskiej).</summary>
        internal static void Note(ItemObject it, int count)
        {
            try
            {
                if (it == null || count <= 0 || it.StringId == null || !UniqueCanon.IsCensusId(it.StringId)) return;
                int n; _forged.TryGetValue(it.StringId, out n);
                _forged[it.StringId] = n + count;
                Log.Info("Unikaty (617a): wykuty przez gracza " + it.StringId + " (" + it.Name + ") x" + count + " - wykutych razem " + (n + count)
                         + ", dozwolonych w swiecie " + UniqueCanon.Limit(it.StringId) + ".");
            }
            catch (Exception e) { Log.Error("UniqueForged617.Note", e); }
        }

        /// <summary>Recenzja 617 (kanon 8): sztuka unikatu przetopiona / rozebrana przez gracza (SmeltTab - bron i pancerz, Forge.Smelt) - swiat ma o
        /// jedna sztuke mniej, wiec dopuszczalna liczba tez maleje o 1, dopoki ksiega ma wykute sztuki tego wzoru (przetop oryginalu przy wykutych
        /// kopiach daje ten sam wynik: zostaje tyle miejsc, ile sztuk). Bez tego przetop i ponowne kucie podnosily limit bez nowych sztuk w swiecie
        /// i spis zostawial dodatkowe kopie u AI. Ksiega pusta - nic (oryginal z kanonu nie zmienia limitu kanonu).</summary>
        internal static void Unmade(ItemObject it)
        {
            try
            {
                if (it == null || it.StringId == null) return;
                int n;
                if (!_forged.TryGetValue(it.StringId, out n) || n <= 0) return;
                if (n == 1) _forged.Remove(it.StringId); else _forged[it.StringId] = n - 1;
                Log.Info("Unikaty (617a): przetop/rozbiorka " + it.StringId + " (" + it.Name + ") - wykutych w ksiedze " + (n - 1) + ", dozwolonych w swiecie "
                         + UniqueCanon.Limit(it.StringId) + ".");
            }
            catch (Exception e) { Log.Error("UniqueForged617.Unmade", e); }
        }

        /// <summary>"v1|id:n;..." - pusto, gdy nic nie wykuto.</summary>
        internal static string Export()
        {
            if (_forged.Count == 0) return "";
            var sb = new StringBuilder("v1|");
            foreach (var kv in _forged) sb.Append(kv.Key).Append(':').Append(kv.Value.ToString(CultureInfo.InvariantCulture)).Append(';');
            return sb.ToString();
        }

        internal static void Import(string s)
        {
            _forged.Clear();
            if (string.IsNullOrEmpty(s) || !s.StartsWith("v1|", StringComparison.Ordinal)) return;
            foreach (var rec in s.Substring(3).Split(';'))
            {
                int k = rec.IndexOf(':');
                if (k <= 0) continue;
                int n;
                if (int.TryParse(rec.Substring(k + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n > 0) _forged[rec.Substring(0, k)] = n;
            }
        }

        internal static string Line()
        {
            if (_forged.Count == 0) return "Unikaty (617a): kuznia gracza - nic jeszcze nie wykuto.";
            return "Unikaty (617a): kuznia gracza - wykutych sztuk " + Total + " w " + _forged.Count + " wzorach (dozwolone ponad kanon): "
                   + string.Join(", ", _forged.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + " x" + kv.Value).ToArray()) + ".";
        }
    }
}
