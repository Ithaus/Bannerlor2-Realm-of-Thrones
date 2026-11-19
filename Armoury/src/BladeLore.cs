using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>
    /// 625b (Jeff 19.11: "jak przetapiam w kolko ten sam miecz i wytapiam i przetapiam, to nie ucze sie z tego samego miecza nowych ostrzy - musze z kazdym razem
    /// inne ostrze przekuc i stopic, aby uczyc sie nowych ostrzy") - KAZDE OSTRZE UCZY RAZ. Klucz BladeLoreOnce (TAK; NIE = jak w grze).
    /// Gra (CraftingCampaignBehavior 1.4.8, zdekompilowane): DoSmelting i CreateCraftedWeaponInternal (kucie wolne i zlecenia) wolaja prywatne
    /// AddResearchPoints(szablon, punkty) - po progu ResearchPointsNeedForNewPart OpenNewPart otwiera LOSOWA nieodkryta czesc najnizszego tieru szablonu. Petla
    /// "wykuj - przetop" tego samego miecza dokladala punkty bez konca.
    /// REGULA: klucz ostrza = szablon + czesc Blade z WeaponDesign.UsedPieces (glowica topora, grot wloczni - tez typ Blade; bez czesci Blade - wszystkie czesci).
    /// Jelec, rekojesc i glowica nie licza sie (nowa rekojesc na tym samym ostrzu nic nie uczy). Dwie pamieci dla kuzni gracza (punkty badan gry tez sa wspolne
    /// dla kuzni, nie per kowal - pamiec per kowal dalaby obejscie zmiana kowala): "przetopione" i "wykute". Pierwszy przetop danego ostrza daje punkty, kazdy
    /// nastepny 0; to samo przy kuciu. XP Smithing bez zmian. Legendy (SmeltTab.DoSmeltingPostfix - otwiera czesci legendy) bez zmian.
    /// LATKA odporna na kolejnosc innych postfiksow (HistoricalPrices f27 podnosi punkty modelu, ValyrianBlades przycina): prefiks DoSmelting i prefiks
    /// CreateCraftedWeaponInternal tylko zapamietuja kontekst (klucz, nazwa), prefiks AddResearchPoints (ref researchPoints) zeruje powtorke, finalizer (void -
    /// wyjatek idzie dalej bez zmian) czysci kontekst. AddResearchPoints spoza tych dwoch metod (inne mody) - bez kontekstu, bez zmian.
    /// ZAPIS: arm_blade_lore (SaveText) "v1|s1;s2|f1;f2" (klucze "szablon/czesc"); stary zapis bez klucza - pamiec pusta (kazde ostrze uczy jeszcze raz).
    /// Linie "Pamiec ostrzy (625b): ..." - start sesji, doba (gdy cos bylo), pierwsze 20 powtorek szczegolowo.
    /// </summary>
    internal static class BladeLore
    {
        private const string P = "Pamiec ostrzy (625b): ";

        private static readonly HashSet<string> _smelted = new HashSet<string>();
        private static readonly HashSet<string> _forged = new HashSet<string>();
        private static readonly HashSet<string> _toldSession = new HashSet<string>();

        // kontekst wywolania gry (watek glowny; zagniezdzenie nie wystepuje - DoSmelting nie kuje, kucie nie przetapia)
        private static string _ctxKey, _ctxName, _ctxTpl;
        private static char _ctxKind;

        private static int _dNew, _dRepeat, _dZeroed, _stumbles, _detail;
        private static Harmony _h;
        private static string _hooks = "niewpiete";

        internal static bool On { get { var s = Settings.Current; return s != null && s.BladeLoreOnce; } }

        internal static void Reset()
        {
            _smelted.Clear(); _forged.Clear(); _toldSession.Clear();
            _ctxKey = _ctxName = _ctxTpl = null; _ctxKind = '\0';
            _dNew = _dRepeat = _dZeroed = 0; _stumbles = 0; _detail = 0;
        }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 3) Log.Error("BladeLore." + where + " (potkniecie " + _stumbles + ")", e);
        }

        // ------------------------------------------------------------ zapis
        internal static string Export()
        {
            var sb = new StringBuilder("v1|");
            sb.Append(string.Join(";", _smelted.OrderBy(x => x, StringComparer.Ordinal).ToArray()));
            sb.Append('|');
            sb.Append(string.Join(";", _forged.OrderBy(x => x, StringComparer.Ordinal).ToArray()));
            return sb.ToString();
        }

        internal static void Import(string s)
        {
            _smelted.Clear(); _forged.Clear();
            if (string.IsNullOrEmpty(s) || !s.StartsWith("v1|")) return;
            var f = s.Split('|');
            if (f.Length > 1) foreach (var k in f[1].Split(';')) if (k.Length > 0) _smelted.Add(k);
            if (f.Length > 2) foreach (var k in f[2].Split(';')) if (k.Length > 0) _forged.Add(k);
        }

        // ------------------------------------------------------------ klucz ostrza
        /// <summary>"szablon/czesc Blade" (bez czesci Blade - wszystkie czesci projektu); null - bez projektu.</summary>
        internal static string KeyOf(WeaponDesign d)
        {
            if (d == null || d.Template == null) return null;
            string tpl = d.Template.StringId ?? "?";
            var used = d.UsedPieces;
            if (used != null)
            {
                int bi = (int)CraftingPiece.PieceTypes.Blade;
                if (bi < used.Length)
                {
                    var b = used[bi];
                    if (b != null && b.IsValid && b.CraftingPiece != null && !b.CraftingPiece.IsEmptyPiece) return tpl + "/" + b.CraftingPiece.StringId;
                }
                var parts = new List<string>();
                foreach (var el in used) if (el != null && el.IsValid && el.CraftingPiece != null && !el.CraftingPiece.IsEmptyPiece) parts.Add(el.CraftingPiece.StringId);
                if (parts.Count > 0) return tpl + "/" + string.Join("+", parts.ToArray());
            }
            return tpl + "/-";
        }

        // ------------------------------------------------------------ latki
        public static void SmeltPrefix(EquipmentElement equipmentElement)
        {
            try
            {
                _ctxKey = null;
                if (!On) return;
                var it = equipmentElement.Item;
                var d = it != null ? it.WeaponDesign : null;
                if (d == null) return;   // pancerz, luk bez projektu (SmeltTab - wlasna droga, bez badan gry)
                _ctxKey = KeyOf(d); _ctxKind = 's'; _ctxName = it.Name != null ? it.Name.ToString() : it.StringId;
                _ctxTpl = d.Template != null ? d.Template.StringId : null;
            }
            catch (Exception e) { _ctxKey = null; Stumble("SmeltPrefix", e); }
        }

        public static void ForgePrefix(WeaponDesign weaponDesign)
        {
            try
            {
                _ctxKey = null;
                if (!On || weaponDesign == null) return;
                _ctxKey = KeyOf(weaponDesign); _ctxKind = 'f';
                _ctxName = weaponDesign.WeaponName != null ? weaponDesign.WeaponName.ToString() : "this blade";
                _ctxTpl = weaponDesign.Template != null ? weaponDesign.Template.StringId : null;
            }
            catch (Exception e) { _ctxKey = null; Stumble("ForgePrefix", e); }
        }

        public static void ClearFinalizer()
        {
            _ctxKey = null; _ctxName = null; _ctxTpl = null; _ctxKind = '\0';
        }

        /// <summary>Prefiks prywatnej CraftingCampaignBehavior.AddResearchPoints: w kontekscie przetopu/kucia ostrze juz znane - punkty 0, inaczej zapamietane.</summary>
        public static void ResearchPrefix(CraftingTemplate craftingTemplate, ref int researchPoints)
        {
            try
            {
                if (_ctxKey == null || !On) return;
                if (craftingTemplate != null && _ctxTpl != null && craftingTemplate.StringId != _ctxTpl) return;   // nie nasze wywolanie
                string key = _ctxKey;
                char kind = _ctxKind;
                _ctxKey = null;   // jeden raz na wywolanie gry
                var set = kind == 's' ? _smelted : _forged;
                if (set.Add(key)) { _dNew++; return; }
                _dRepeat++;
                if (researchPoints > 0) _dZeroed++;
                int was = researchPoints;
                researchPoints = 0;
                if (_toldSession.Add(kind + key))
                    Log.Player("You learn nothing new from " + (_ctxName ?? "this blade") + ": your forge has " + (kind == 's' ? "melted" : "forged")
                               + " a blade like it before. Only blades new to you teach new parts.");
                if (_detail < 20)
                {
                    _detail++;
                    Log.Info(P + (kind == 's' ? "przetop" : "kucie") + " powtorka " + key + " - punkty badan " + was + " -> 0.");
                }
            }
            catch (Exception e) { Stumble("ResearchPrefix", e); }
        }

        /// <summary>ArmouryBehavior.OnSessionLaunched: latki (raz na proces) i linia startu.</summary>
        internal static void SessionStart()
        {
            try
            {
                if (_h == null)
                {
                    _h = new Harmony("com.jeff.armoury.bladelore625");
                    var t = typeof(CraftingCampaignBehavior);
                    var fin = new HarmonyMethod(typeof(BladeLore), nameof(ClearFinalizer));
                    var mS = AccessTools.Method(t, "DoSmelting");
                    var mF = AccessTools.Method(t, "CreateCraftedWeaponInternal");
                    var mR = AccessTools.Method(t, "AddResearchPoints");
                    var sb = new StringBuilder();
                    if (mS != null) { _h.Patch(mS, prefix: new HarmonyMethod(typeof(BladeLore), nameof(SmeltPrefix)) { priority = Priority.First }, finalizer: fin); sb.Append("przetop TAK"); } else sb.Append("przetop BRAK");
                    if (mF != null) { _h.Patch(mF, prefix: new HarmonyMethod(typeof(BladeLore), nameof(ForgePrefix)) { priority = Priority.First }, finalizer: fin); sb.Append(", kucie TAK"); } else sb.Append(", kucie BRAK");
                    if (mR != null) { _h.Patch(mR, prefix: new HarmonyMethod(typeof(BladeLore), nameof(ResearchPrefix)) { priority = Priority.Last }); sb.Append(", AddResearchPoints TAK"); } else sb.Append(", AddResearchPoints BRAK");
                    _hooks = sb.ToString();
                }
            }
            catch (Exception e) { _hooks = "BLAD " + e.GetType().Name; Stumble("SessionStart(latki)", e); }
            Log.Info(P + "klucz Blade Lore Once " + (On ? "TAK" : "NIE") + ", latki: " + _hooks + "; pamiec: przetopione ostrza " + _smelted.Count + ", wykute " + _forged.Count + ".");
        }

        /// <summary>Linia doby (tylko gdy cos bylo) i liczniki od zera.</summary>
        internal static void Daily()
        {
            if (_dNew + _dRepeat > 0 || _stumbles > 0)
                Log.Info(P + "dzien " + (int)CampaignTime.Now.ToDays + " - nowe ostrza " + _dNew + ", powtorki " + _dRepeat + " (punkty wyzerowane " + _dZeroed + "); pamiec: przetopione "
                         + _smelted.Count + ", wykute " + _forged.Count + ", potkniecia " + _stumbles + ".");
            _dNew = _dRepeat = _dZeroed = 0;
        }
    }
}
