using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Bannerlord.UIExtenderEx.ViewModels;
using HarmonyLib;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.Core;
using TaleWorlds.Library;
using PropItem = TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.CraftingListPropertyItem;
using PieceVM = TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign.CraftingPieceVM;
using PieceListVM = TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign.CraftingPieceListVM;
using WdVM = TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign.WeaponDesignVM;

namespace ForgeView
{
    /// <summary>
    /// 627 (Jeff 19.11: "jak kujesz dla lordow, to tam jest taki fajny wskaznik +/- na zielono i czerwono w stosunku do wymagan; jak kuje dla siebie, tez chce,
    /// zeby taki wskaznik pokazywal +/- ... zeby widziec, jak zmieniam czesci, ktore jest lepsze/gorsze, bo tak trzeba patrzec na kartce i liczyc").
    /// Mechanizm gry przy zleceniu (sprawdzone w dekompilacji 1.4.8): CraftingListPropertyItem.TargetValue > 0 daje HasValidTarget, prefab CraftingPropertyList
    /// (ROT i SandBox jednakowo) pokazuje wtedy "wynik / cel", a CraftingItemStatSliderWidget.OnLateUpdate kolorem Bonus/Penalty (IsExceedingBeneficial - waga
    /// odwrotnie) maluje liczbe i odcinek paska miedzy wynikiem a celem, z kreska w miejscu celu.
    /// Tu: postfiks WeaponDesignVM.RefreshStats (lista statystyk powstaje tam od nowa przy kazdej zmianie czesci, dlugosci, uzycia) liczy punkt odniesienia
    /// kazdej statystyki: (0) projekt sprzed ostatniej zmiany - zmiany w jednej serii (krotsze odstepy niz BurstMs: przeciaganie suwaka dlugosci, wczytanie
    /// z historii, losowanie, dobor domyslnych czesci) licza sie jako jedna zmiana; (1) przypiety projekt (sam przypina pierwszy projekt danego typu broni);
    /// (2) najlepsza wartosc kazdej statystyki z projektow tego typu w tej wizycie w kuzni. Przypiecie przyciskiem "Pin stats" dziala w kazdym trybie.
    /// Widac: (a) zawsze wlasny napis +X / -X (zielony lepiej, czerwony gorzej) przy prawym koncu paska - wstawka do prefabu CraftingPropertyList, Id Arm627*,
    /// pedzle gry Crafting.Result.Positive / Negative; (b) w Free Build dodatkowo wskaznik gry: TargetValue = odniesienie dla zmienionych statystyk. Przy zleceniu
    /// TargetValue zostaje wymaganiem zlecenia (nie ruszamy) - jest tylko napis +X / -X.
    /// Klucze Armoury Forge Compare Stats / Forge Compare Mode (refleksja Armoury.ForgeCompare627.ScreenMode, bez Armoury - tryb 0). Stan tylko w pamieci,
    /// czyszczony przy kazdym nowym ekranie kuzni (mixin WeaponDesignVM); nic w zapisie.
    /// </summary>
    internal static class ForgeCompare
    {
        internal const int BurstMs = 400;

        private sealed class State
        {
            public string CurSig;
            public Dictionary<string, float> Cur = new Dictionary<string, float>();
            public Dictionary<string, float> Prev;
            public string PinSig;
            public Dictionary<string, float> Pin;
            public readonly Dictionary<string, float> Best = new Dictionary<string, float>();   // projekty opuszczone (bez posrednich z serii)
            public readonly Dictionary<string, bool> Up = new Dictionary<string, bool>();       // wiecej = lepiej (gra: IsExceedingBeneficial)
            public int LastChange;
        }

        internal sealed class Row
        {
            public bool Shown, Better;
            public string Text = "";
        }

        private static readonly Dictionary<string, State> _states = new Dictionary<string, State>();
        private static readonly ConditionalWeakTable<PropItem, Row> _rows = new ConditionalWeakTable<PropItem, Row>();
        private static AccessTools.FieldRef<WdVM, Crafting> _fCrafting;
        private static bool _fLooked, _noted, _forceRotate;
        private static int _errors, _pins;

        private static void Error(string where, Exception e)
        {
            _errors++;
            if (_errors <= 3 || _errors % 100 == 0)
            {
                Log.Error(where + " (blad " + _errors + ")", e);
                ForgeBillLink.Note("ForgeView blad " + where + " (blad " + _errors + "): " + (e != null ? e.GetType().Name + ": " + e.Message : "null"));
            }
        }

        /// <summary>SubModuleMain: postfiks na WeaponDesignVM.RefreshStats (osobno, z linia w logu - jak SortKnownFirst).</summary>
        internal static void Apply(Harmony harmony)
        {
            try
            {
                var m = AccessTools.Method(typeof(WdVM), "RefreshStats");
                if (m == null) { Log.Info("ForgeCompare (627): BRAK WeaponDesignVM.RefreshStats - porownanie statystyk niewpiete."); return; }
                harmony.Patch(m, postfix: new HarmonyMethod(typeof(ForgeCompare), nameof(RefreshStatsPost)));
                Log.Info("ForgeCompare (627): postfiks WeaponDesignVM.RefreshStats wpiety (wstawki CraftingPropertyList i CraftingCategory, Id Arm627*).");
            }
            catch (Exception e) { Log.Error("ForgeCompare.Apply", e); }
        }

        /// <summary>Nowy ekran kuzni (mixin WeaponDesignVM): od nowa poprzedni, przypiety i najlepsze.
        /// Recenzja 627: UIExtenderEx tworzy mixin NA KONCU konstruktora WeaponDesignVM, a konstruktor (RefreshWeaponDesignMode) juz wywolal RefreshStats -
        /// samo czyszczenie kasowalo projekt startowy i pierwsza zmiana czesci po wejsciu do kuzni nie pokazywala +/- (tryb 0). Dlatego od razu zapis biezacego projektu.</summary>
        internal static void NewScreen(WdVM vm)
        {
            _states.Clear();
            try { if (vm != null) Refresh(vm); }
            catch (Exception e) { Error("ForgeCompare.NewScreen", e); }
        }

        internal static Row RowOf(PropItem item)
        {
            Row r;
            return item != null && _rows.TryGetValue(item, out r) ? r : null;
        }

        private static Crafting CraftingOf(WdVM vm)
        {
            if (!_fLooked)
            {
                _fLooked = true;
                try { _fCrafting = AccessTools.FieldRefAccess<WdVM, Crafting>("_crafting"); }
                catch (Exception e) { _fCrafting = null; Error("ForgeCompare.Look(_crafting)", e); }
            }
            return vm != null && _fCrafting != null ? _fCrafting(vm) : null;
        }

        private static string StateKey(WdVM vm, Crafting c)
        {
            string tpl = c.CurrentCraftingTemplate != null ? c.CurrentCraftingTemplate.StringId : "-";
            if (vm.IsInOrderMode)
            {
                var o = vm.ActiveCraftingOrder != null ? vm.ActiveCraftingOrder.CraftingOrder : null;
                return "O:" + tpl + ":" + (o != null ? RuntimeHelpers.GetHashCode(o) : 0).ToString(CultureInfo.InvariantCulture);
            }
            return "F:" + tpl;
        }

        private static string Sig(WeaponDesign d)
        {
            var sb = new StringBuilder(d.Template != null ? d.Template.StringId : "-");
            var used = d.UsedPieces;
            if (used != null)
                foreach (var e in used)
                {
                    sb.Append('|');
                    if (e == null || e.CraftingPiece == null) { sb.Append('-'); continue; }
                    sb.Append(e.CraftingPiece.StringId).Append(':').Append(e.ScalePercentage);
                }
            return sb.ToString();
        }

        private static string Key(int usage, PropItem it)
        {
            return usage.ToString(CultureInfo.InvariantCulture) + "|" + ((int)it.Type).ToString(CultureInfo.InvariantCulture) + "|" + (it.Description != null ? it.Description.ToString() : "");
        }

        private static int Usage(WdVM vm)
        {
            var s = vm.SecondaryUsageSelector;
            return s != null ? s.SelectedIndex : 0;
        }

        private static State StateOf(WdVM vm)
        {
            var c = CraftingOf(vm);
            if (c == null) return null;
            State st;
            return _states.TryGetValue(StateKey(vm, c), out st) ? st : null;
        }

        public static void RefreshStatsPost(WdVM __instance, bool __runOriginal)
        {
            if (!__runOriginal) return;   // CrashScribe Mends.VmNeedsItem pominal odswiezenie (przedmiot null) - lista z poprzedniego projektu
            try { Refresh(__instance); }
            catch (Exception e) { Error("ForgeCompare.RefreshStatsPost", e); }
        }

        private static void Refresh(WdVM vm)
        {
            if (vm == null) return;
            var list = vm.PrimaryPropertyList;
            if (list == null) return;
            int mode = ForgeCompareLink.Mode();
            if (!_noted)
            {
                _noted = true;
                ForgeBillLink.Note("porownanie statystyk (627): ForgeView wpiety, klucz Forge Compare Stats " + (mode >= 0 ? "TAK, tryb " + ModeName(mode) : "NIE")
                                   + ", Armoury " + (ForgeCompareLink.Found ? "PODPIETY (Armoury.ForgeCompare627.ScreenMode)" : "BRAK - tryb previous") + ".");
            }
            if (mode < 0)
            {
                foreach (var it in list)
                {
                    var r = RowOf(it);
                    if (r == null || !r.Shown) continue;
                    r.Shown = false; r.Text = "";
                    Notify(it, r);
                }
                NotifyPin(vm);
                return;
            }
            var c = CraftingOf(vm);
            var design = c != null ? c.CurrentWeaponDesign : null;
            if (design == null) return;
            string skey = StateKey(vm, c);
            State st;
            if (!_states.TryGetValue(skey, out st)) { st = new State(); _states[skey] = st; }
            string sig = Sig(design);
            int now = Environment.TickCount;
            if (st.CurSig == null) { st.CurSig = sig; st.LastChange = now; }
            else if (sig != st.CurSig)
            {
                bool burst = !_forceRotate && unchecked(now - st.LastChange) < BurstMs;
                _forceRotate = false;
                if (!burst)
                {
                    // projekt stal dluzej niz seria - to on jest "poprzedni"; do najlepszych wchodzi tylko projekt, ktory gracz widzial
                    st.Prev = new Dictionary<string, float>(st.Cur);
                    foreach (var kv in st.Cur)
                    {
                        bool up;
                        if (!st.Up.TryGetValue(kv.Key, out up)) up = true;
                        float b;
                        if (!st.Best.TryGetValue(kv.Key, out b) || (up ? kv.Value > b : kv.Value < b)) st.Best[kv.Key] = kv.Value;
                    }
                    if (mode == 1 && st.Pin == null) { st.Pin = new Dictionary<string, float>(st.Cur); st.PinSig = st.CurSig; }
                }
                st.Cur = new Dictionary<string, float>();
                st.CurSig = sig;
                st.LastChange = now;
            }
            int usage = Usage(vm);
            foreach (var it in list)
            {
                if (it == null) continue;
                string k = Key(usage, it);
                st.Cur[k] = it.PropertyValue;
                st.Up[k] = it.IsExceedingBeneficial;
                if (st.Pin != null && st.PinSig == sig) st.Pin[k] = it.PropertyValue;   // przypiety projekt w innym uzyciu (secondary usage)
            }
            ApplyRows(vm, st, mode, usage, list);
            NotifyPin(vm);
        }

        private static bool RefOf(State st, int mode, string k, float value, bool up, out float r)
        {
            r = 0f;
            if (st.Pin != null) return st.Pin.TryGetValue(k, out r);   // przypiety projekt ma pierwszenstwo w kazdym trybie
            if (mode == 0) return st.Prev != null && st.Prev.TryGetValue(k, out r);
            if (mode == 2)
            {
                float b;
                if (!st.Best.TryGetValue(k, out b)) return false;
                r = up ? Math.Max(b, value) : Math.Min(b, value);
                return true;
            }
            return false;   // tryb 1 bez przypietego (jeszcze bez zmiany) - nic do porownania
        }

        /// <summary>Miejsca po przecinku jak liczba w grze (CampaignUIHelper.GetFormattedItemPropertyText): >= 100 albo calkowita - 0, ponizej 10 - 2, reszta - 1.</summary>
        private static int Dec(float v, bool integer)
        {
            float a = Math.Abs(v);
            if (integer || a >= 100f || Math.Abs(a - (float)Math.Round(a)) < 0.001f) return 0;
            return a < 10f ? 2 : 1;
        }

        /// <summary>"+3" / "-0.12" albo null, gdy roznica nie widac w dokladnosci liczb gry.</summary>
        internal static string Fmt(float value, float reference, bool integer)
        {
            int dec = Math.Max(Dec(value, integer), Dec(reference, integer));
            double d = (double)value - reference;
            double half = 0.5 * Math.Pow(10, -dec);
            if (Math.Abs(d) < half) return null;
            return (d > 0 ? "+" : "-") + Math.Abs(d).ToString("F" + dec.ToString(CultureInfo.InvariantCulture), CultureInfo.CurrentCulture);
        }

        private static void ApplyRows(WdVM vm, State st, int mode, int usage, MBBindingList<PropItem> list)
        {
            bool free = vm.IsInFreeMode;
            foreach (var it in list)
            {
                if (it == null) continue;
                string k = Key(usage, it);
                bool up = it.IsExceedingBeneficial;
                var row = _rows.GetValue(it, _ => new Row());
                float r;
                string text = null;
                if (RefOf(st, mode, k, it.PropertyValue, up, out r))
                    text = Fmt(it.PropertyValue, r, it.Type == CraftingTemplate.CraftingStatTypes.StackAmount);
                row.Shown = text != null;
                row.Text = text ?? "";
                row.Better = text != null && (up ? it.PropertyValue > r : it.PropertyValue < r);
                if (free)
                {
                    // wskaznik gry (jak przy zleceniu) tylko przy zmienionych statystykach; niezmienione zostaja zwykla liczba
                    float tv = row.Shown && r > 0f ? r : 0f;
                    if (Math.Abs(it.TargetValue - tv) > 0.0001f)
                    {
                        if (tv > it.PropertyMaxValue) it.PropertyMaxValue = tv;
                        it.TargetValue = tv;
                        it.RefreshValues();   // HasValidTarget, TargetValueText - jak konstruktor CraftingListPropertyItem
                    }
                }
                Notify(it, row);
            }
        }

        private static void Notify(PropItem it, Row r)
        {
            it.OnPropertyChangedWithValue(r.Shown, "Arm627DeltaShown");
            it.OnPropertyChangedWithValue(r.Shown && r.Better, "Arm627DeltaBetter");
            it.OnPropertyChangedWithValue(r.Shown && !r.Better, "Arm627DeltaWorse");
            it.OnPropertyChangedWithValue(r.Text, "Arm627DeltaText");
        }

        internal static bool PinShown(WdVM vm)
        {
            return vm != null && vm.IsInFreeMode && ForgeCompareLink.Mode() >= 0;
        }

        internal static string PinText(WdVM vm)
        {
            var st = vm != null ? StateOf(vm) : null;
            if (st == null || st.Pin == null) return "Pin stats";
            return st.PinSig == st.CurSig ? "Unpin" : "Re-pin";
        }

        internal static void NotifyPin(WdVM vm)
        {
            try
            {
                vm.OnPropertyChangedWithValue(PinShown(vm), "Arm627PinShown");
                vm.OnPropertyChangedWithValue(PinText(vm), "Arm627PinText");
            }
            catch (Exception e) { Error("ForgeCompare.NotifyPin", e); }
        }

        /// <summary>Przycisk "Pin stats": przypina biezacy projekt; na przypietym - odpina ("Unpin"), na innym - przypina ten ("Re-pin").</summary>
        internal static void TogglePin(WdVM vm)
        {
            try
            {
                int mode = ForgeCompareLink.Mode();
                if (vm == null || mode < 0) return;
                var st = StateOf(vm);
                if (st == null || st.CurSig == null) return;
                bool unpin = st.Pin != null && st.PinSig == st.CurSig;
                if (unpin) { st.Pin = null; st.PinSig = null; }
                else { st.Pin = new Dictionary<string, float>(st.Cur); st.PinSig = st.CurSig; }
                _pins++;
                if (_pins <= 5 || _pins % 50 == 0)
                    ForgeBillLink.Note("porownanie statystyk (627): " + (unpin ? "odpiety" : "przypiety") + " projekt " + st.CurSig + " (klikniec w sesji " + _pins + ").");
                if (vm.PrimaryPropertyList != null) ApplyRows(vm, st, mode, Usage(vm), vm.PrimaryPropertyList);
                NotifyPin(vm);
            }
            catch (Exception e) { Error("ForgeCompare.TogglePin", e); }
        }

        internal static string ModeName(int mode)
        {
            return mode == 1 ? "pinned" : mode == 2 ? "best" : "previous";
        }

        /// <summary>Autotest (ForgeBillTest krok "porownanie", przez ForgeBillMixin.TestStep 4): Free Build, zmiana klingi na inna posiadana czesc - napisy i cel
        /// paska kazdej statystyki wobec wartosci sprzed zmiany (tryb 0 i 1: wartosc sprzed zmiany, tryb 2: lepsza z dwoch). Zdjecie robi ForgeBillTest.</summary>
        internal static string TestStep(CraftingVM cvm, BannerKings.UI.Extensions.CraftingMixin bk)
        {
            try
            {
                if (cvm == null) return "BLAD: ekran kucia nie otwarty (brak mixinu)";
                if (bk != null && bk.IsInArmorMode) cvm.ExecuteSwitchToCrafting();
                var wd = cvm.WeaponDesign;
                if (wd == null) return "BLAD: brak WeaponDesign";
                if (!wd.IsInFreeMode) wd.ExecuteOpenFreeBuildTab();
                if (!wd.IsInFreeMode) return "BLAD: Free Build niedostepny";
                int mode = ForgeCompareLink.Mode();
                var c = CraftingOf(wd);
                string tpl = c != null && c.CurrentCraftingTemplate != null ? c.CurrentCraftingTemplate.StringId : "-";
                if (mode < 0) return "Free Build " + tpl + " | klucz Forge Compare Stats NIE - wskaznik wylaczony, nic do sprawdzenia | zgodne TAK";
                var before = new Dictionary<string, float>();
                int usage = Usage(wd);
                foreach (var it in wd.PrimaryPropertyList) if (it != null) before[Key(usage, it)] = it.PropertyValue;
                PieceVM pick = null, old = null;
                string kind = null;
                foreach (var pl in new[] { wd.BladePieceList, wd.GuardPieceList, wd.HandlePieceList, wd.PommelPieceList })
                {
                    if (pl == null || pl.Pieces == null || !pl.IsEnabled) continue;
                    foreach (var p in pl.Pieces)
                        if (p != null && !p.IsSelected && !p.IsEmpty && p.PlayerHasPiece && p.CraftingPiece != null && p.CraftingPiece.CraftingPiece != null) { pick = p; break; }
                    if (pick != null) { old = pl.SelectedPiece; kind = pl.PieceType.ToString(); break; }
                }
                if (pick == null) return "Free Build " + tpl + " | BLAD: brak innej posiadanej czesci | zgodne NIE";
                var stBefore = StateOf(wd);
                bool pinned = stBefore != null && stBefore.Pin != null;
                _forceRotate = true;   // krok testu idzie zaraz po przelaczeniu zakladki - zmiana ma byc osobna, nie czescia serii
                pick.ExecuteSelect();
                _forceRotate = false;
                var sb = new StringBuilder();
                bool ok = true;
                int shown = 0;
                usage = Usage(wd);
                foreach (var it in wd.PrimaryPropertyList)
                {
                    if (it == null) continue;
                    string k = Key(usage, it);
                    float b;
                    string exp = null;
                    bool expBetter = false;
                    float rf = 0f;
                    if (!pinned && before.TryGetValue(k, out b))
                    {
                        rf = mode == 2 ? (it.IsExceedingBeneficial ? Math.Max(b, it.PropertyValue) : Math.Min(b, it.PropertyValue)) : b;
                        exp = Fmt(it.PropertyValue, rf, it.Type == CraftingTemplate.CraftingStatTypes.StackAmount);
                        expBetter = it.IsExceedingBeneficial ? it.PropertyValue > rf : it.PropertyValue < rf;
                    }
                    var row = RowOf(it);
                    bool rs = row != null && row.Shown;
                    string rt = row != null ? row.Text : "";
                    bool good = pinned || (rs == (exp != null) && (exp == null || (rt == exp && row.Better == expBetter
                                && Math.Abs(it.TargetValue - (rf > 0f ? rf : 0f)) < 0.0001f)));
                    if (!good) ok = false;
                    if (rs) shown++;
                    if (sb.Length > 0) sb.Append("; ");
                    sb.Append(it.PropertyLbl).Append(' ').Append(it.PropertyValueText);
                    if (rs) sb.Append(" (cel ").Append(it.HasValidTarget ? it.TargetValueText : "-").Append(") ").Append(rt).Append(row.Better ? " zielone" : " czerwone");
                    if (!good) sb.Append(" [oczekiwane ").Append(exp ?? "brak").Append(']');
                }
                string oldId = old != null && old.CraftingPiece != null && old.CraftingPiece.CraftingPiece != null ? old.CraftingPiece.CraftingPiece.StringId : "-";
                if (shown == 0 && !pinned) ok = false;   // inna czesc, a zadna statystyka sie nie zmienila - test nic nie pokazal
                return "Free Build " + tpl + " | " + kind + " " + oldId + " -> " + pick.CraftingPiece.CraftingPiece.StringId + " | tryb " + ModeName(mode)
                       + (pinned ? " (przypiety - bez porownania)" : "") + " | zmienionych " + shown + " | " + sb + " | zgodne " + (ok ? "TAK" : "NIE");
            }
            catch (Exception e) { _forceRotate = false; Error("ForgeCompare.TestStep", e); return "BLAD: wyjatek " + e.GetType().Name; }
        }
    }

    /// <summary>Most do Armoury.ForgeCompare627.ScreenMode (refleksja, bez twardej zaleznosci): -1 klucz NIE, 0 previous, 1 pinned, 2 best. Bez Armoury - 0.</summary>
    internal static class ForgeCompareLink
    {
        private static MethodInfo _mode;
        private static bool _looked;
        private static int _errors;

        internal static bool Found { get { Look(); return _mode != null; } }

        private static void Look()
        {
            if (_looked) return;
            _looked = true;
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var t = asm.GetType("Armoury.ForgeCompare627", false);
                    if (t == null) continue;
                    _mode = t.GetMethod("ScreenMode", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
                    break;
                }
            }
            catch (Exception e) { _mode = null; Log.Error("ForgeCompareLink.Look", e); }
            Log.Info("ForgeCompare (627): Armoury " + (_mode != null ? "PODPIETY (Armoury.ForgeCompare627.ScreenMode)" : "BRAK - tryb previous, zawsze wlaczone") + ".");
        }

        internal static int Mode()
        {
            Look();
            if (_mode == null) return 0;
            try { return _mode.Invoke(null, null) is int m ? m : 0; }
            catch (Exception e)
            {
                _errors++;
                if (_errors <= 3 || _errors % 100 == 0) Log.Error("ForgeCompareLink.Mode (blad " + _errors + ")", e);
                return 0;
            }
        }
    }

    /// <summary>Napis +X / -X wiersza statystyki (wiazania wstawki Arm627Delta).</summary>
    [ViewModelMixin]
    internal sealed class ForgeCompareRowMixin : BaseViewModelMixin<PropItem>
    {
        public ForgeCompareRowMixin(PropItem vm) : base(vm) { }

        private ForgeCompare.Row R { get { return ForgeCompare.RowOf(ViewModel); } }

        [DataSourceProperty] public bool Arm627DeltaShown { get { var r = R; return r != null && r.Shown; } }
        [DataSourceProperty] public bool Arm627DeltaBetter { get { var r = R; return r != null && r.Shown && r.Better; } }
        [DataSourceProperty] public bool Arm627DeltaWorse { get { var r = R; return r != null && r.Shown && !r.Better; } }
        [DataSourceProperty] public string Arm627DeltaText { get { var r = R; return r != null ? r.Text : ""; } }
    }

    /// <summary>Przycisk "Pin stats" (Free Build) i nowy ekran = nowe porownanie.</summary>
    [ViewModelMixin]
    internal sealed class ForgeComparePinMixin : BaseViewModelMixin<WdVM>
    {
        public ForgeComparePinMixin(WdVM vm) : base(vm)
        {
            try { ForgeCompare.NewScreen(vm); } catch { }
        }

        [DataSourceProperty] public bool Arm627PinShown { get { try { return ForgeCompare.PinShown(ViewModel); } catch { return false; } } }
        [DataSourceProperty] public string Arm627PinText { get { try { return ForgeCompare.PinText(ViewModel); } catch { return ""; } } }

        [DataSourceMethod]
        public void ExecuteArm627Pin() { ForgeCompare.TogglePin(ViewModel); }
    }

    /// <summary>Napis +X / -X na prawym koncu paska statystyki: rodzenstwo za CraftingItemStatSliderWidget w jego oprawie (Fixed 280 x 17 w ROT i SandBox) -
    /// uklad wiersza bez zmian (szerokosci etykiety, paska i liczb zostaja). Pedzle gry Crafting.Result.Positive / Negative (te same kolory co wymagania
    /// w oknie wyniku), mala ciemna podkladka pod napisem, zeby byl czytelny na wypelnionym pasku.</summary>
    [PrefabExtension("CraftingPropertyList", "descendant::CraftingItemStatSliderWidget[@Id='ScrollBar']", "Crafting")]
    internal sealed class ForgeCompareDeltaExtension : PrefabExtensionInsertPatch
    {
        private readonly List<XmlNode> _nodes;
        public override InsertType Type => InsertType.Append;

        [PrefabExtensionXmlNodes]
        public IEnumerable<XmlNode> Nodes => _nodes;

        public ForgeCompareDeltaExtension()
        {
            var xml =
              "<Widget Id=\"Arm627Delta\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"Fixed\" HeightSizePolicy=\"Fixed\" SuggestedWidth=\"62\" SuggestedHeight=\"20\" " +
              "HorizontalAlignment=\"Right\" VerticalAlignment=\"Center\" MarginRight=\"6\" IsVisible=\"@Arm627DeltaShown\"><Children>" +
                "<Widget Id=\"Arm627DeltaBack\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" " +
                "Sprite=\"BlankWhiteSquare_9\" Color=\"#000000FF\" AlphaFactor=\"0.6\"/>" +
                "<TextWidget Id=\"Arm627DeltaUp\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" " +
                "Brush=\"Crafting.Result.Positive\" Brush.FontSize=\"18\" Brush.TextHorizontalAlignment=\"Center\" Text=\"@Arm627DeltaText\" IsVisible=\"@Arm627DeltaBetter\"/>" +
                "<TextWidget Id=\"Arm627DeltaDown\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" " +
                "Brush=\"Crafting.Result.Negative\" Brush.FontSize=\"18\" Brush.TextHorizontalAlignment=\"Center\" Text=\"@Arm627DeltaText\" IsVisible=\"@Arm627DeltaWorse\"/>" +
              "</Children></Widget>";
            var doc = new XmlDocument();
            doc.LoadXml(xml);
            _nodes = new List<XmlNode> { doc.DocumentElement };
            Log.Info("ForgeCompareDeltaExtension (627): napis +/- przy pasku statystyki (CraftingPropertyList, za ScrollBar).");
        }
    }

    /// <summary>Przycisk "Pin stats" w Free Build: rodzenstwo za przyciskiem typu broni (FreeModeClassSelectionButton, srodek pasa CurrentCraftingDetails),
    /// przy prawej krawedzi pasa - przycisk typu broni zostaje na srodku. Pedzle gry: Crafting.Weapon.Type.Selection.Button i Crafting.WeaponType.Text.</summary>
    [PrefabExtension("CraftingCategory", "descendant::ButtonWidget[@Id='FreeModeClassSelectionButton']", "Crafting")]
    internal sealed class ForgeComparePinExtension : PrefabExtensionInsertPatch
    {
        private readonly List<XmlNode> _nodes;
        public override InsertType Type => InsertType.Append;

        [PrefabExtensionXmlNodes]
        public IEnumerable<XmlNode> Nodes => _nodes;

        public ForgeComparePinExtension()
        {
            var xml =
              "<ButtonWidget Id=\"Arm627Pin\" WidthSizePolicy=\"Fixed\" HeightSizePolicy=\"Fixed\" SuggestedWidth=\"84\" SuggestedHeight=\"36\" " +
              "HorizontalAlignment=\"Right\" VerticalAlignment=\"Center\" MarginTop=\"5\" Command.Click=\"ExecuteArm627Pin\" IsVisible=\"@Arm627PinShown\" " +
              "Brush=\"Crafting.Weapon.Type.Selection.Button\" UpdateChildrenStates=\"true\" DoNotPassEventsToChildren=\"true\"><Children>" +
                "<TextWidget Id=\"Arm627PinText\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" Brush=\"Crafting.WeaponType.Text\" " +
                "Brush.FontSize=\"18\" Brush.TextHorizontalAlignment=\"Center\" Brush.TextVerticalAlignment=\"Center\" Text=\"@Arm627PinText\"/>" +
              "</Children></ButtonWidget>";
            var doc = new XmlDocument();
            doc.LoadXml(xml);
            _nodes = new List<XmlNode> { doc.DocumentElement };
            Log.Info("ForgeComparePinExtension (627): przycisk Pin stats (CraftingCategory, za FreeModeClassSelectionButton).");
        }
    }
}
