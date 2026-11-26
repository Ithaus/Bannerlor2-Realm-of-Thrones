using System;
using System.Collections.Generic;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;

namespace Armoury
{
    /// <summary>
    /// 624 - WSPOLNA DOLNA LINIA TRESCI (plan pkt 0.2): jedna wartosc dla calej szerokosci ekranu, liczona na zywo z prostokatow paska mapy w danej klatce
    /// (MapBarSkin623.BarRects624: tlo lewej nawigacji stylu / nawigacja gry, panel liczb, gdy widoczny, tabliczka zbiorki) + 10 j. odstepu, nie mniej niz
    /// 70 j. (miejsce, ktore zostawiaja ekrany gry - SidePanel.MarginBottom ekwipunku). 624a: na ekranach pelnoekranowych przy stylu panel liczb jest
    /// schowany - linia z lewej nawigacji (tlo stylu 62 j.) = ok. 72 j.; przy stylu Off pasek gry z panelem liczb (99 j. rozwiniety) - linia ok. 109 j.
    /// Histereza 2 j. (Scr624Ctx.UpdateLine). ApplyRoom (baza): przyciski zamkniecia (Cancel/Reset/Done) nad linia (MarginBottom = linia + 6;
    /// PositionYOffset animuje VisualDefinition BottomMenu - nietkniety) i znane panele ekranow (tabela nizej) - margines tylko W GORE (nigdy nizej
    /// niz w grze). Ekrany dokladaja swoje (Room&lt;Ekran&gt;624). CheckClear - weryfikacja dla autotestu: "KOLIZJA 624: ekran/widzet dol=Y > linia=L".
    /// </summary>
    internal static partial class ScreenSkin624
    {
        internal const float GameLine = 70f;   // dolny margines paneli ekranow gry (Inventory.xml SidePanel.MarginBottom, PartyScreen.xml)
        internal const float Gap = 10f;

        /// <summary>Dolna linia tresci w jednostkach ctx (od dolu ekranu). Bez warstwy paska albo pomiaru - linia gry (70).</summary>
        internal static float BottomLine624(UIContext ctx)
        {
            float lt, rt, lr, rl, h;
            if (ctx == null || !MapBarSkin623.BarRects624(out lt, out rt, out lr, out rl, out h)) return GameLine;
            float px = Math.Max(lt, rt);
            if (px <= 0f) return GameLine;
            float k = ctx.CustomInverseScale > 0f ? ctx.CustomInverseScale : 1f;
            float line = Math.Max(GameLine, (float)Math.Ceiling(px * k) + Gap);
            // 624z-baza: bezpiecznik jednostek - pasek nigdy nie siega 35% ekranu (623z2: linia 1186 j. przy ekranie 1080 j. z Size korzenia);
            // zly pomiar = linia gry, raz w logu
            float hu = h * k;
            if (hu > 100f && line > hu * 0.35f)
            {
                if (!_lineSane) { _lineSane = true; Log.Info(P + "linia " + line.ToString("0") + " j. przy ekranie " + hu.ToString("0") + " j. - pomiar paska niewiarygodny, linia gry " + GameLine.ToString("0") + " j. (624z-baza)."); }
                return GameLine;
            }
            return line;
        }

        private static bool _lineSane;

        // panele znane z rozpoznania 624 (Id albo "^Id" = rodzic widzetu o tym Id); dodatek do linii
        private struct RoomT { public string Id; public float Extra; public RoomT(string id, float e) { Id = id; Extra = e; } }

        private static readonly RoomT[][] RoomTable =
        {
            null,
            null,                                                                       // postac - InnerPanel/prawa kolumna robi ekran (wysokosc, nie margines)
            new[] { new RoomT("LeftPanel", 0f), new RoomT("RightPanel", 0f) },         // ekwipunek (SidePanel.MarginBottom 70)
            new[] { new RoomT("OtherPartyPanel", 0f), new RoomT("MainPartyPanel", 0f) },
            new[] { new RoomT("^LeftListParent", 0f) },                                 // zadania: glowny ListPanel (MarginBottom 90)
            null,                                                                       // encyklopedia - ramka Encyclopedia.Frame robi ekran
            new[] { new RoomT("^ClanMembersWidget", 0f), new RoomT("^ClanFiefsWidget", 0f), new RoomT("^ClanPartiesWidget", 0f),
                    new RoomT("^ClanIncomeWidget", 0f) },                                // rod: "Lower Half" (MarginBottom 75) - rodzic kazdej zakladki

            new[] { new RoomT("ClansPanel", 0f), new RoomT("FiefsPanel", 0f), new RoomT("PoliciesPanel", 0f), new RoomT("ArmiesPanel", 0f),
                    new RoomT("DiplomacyPanel", 0f), new RoomT("BannerKingsPanel", 0f) },
            new[] { new RoomT("LeftPanel", 16f) },                                      // port
            null,                                                                       // kuznia
        };

        /// <summary>Miejsce nad paskiem wspolne dla kazdego ekranu (takze bez pliku ekranu i bez wygladu): przyciski zamkniecia i panele z tabeli.</summary>
        private static void ApplyRoomBase(Scr624Ctx c)
        {
            var root = c.Root;
            if (root == null) return;
            // tylko widzety, ktorych rodzic siega dolu ekranu (margines liczy sie wtedy od dolu ekranu); przyciski w ramce/okienku (encyklopedia,
            // popupy) - margines liczylby sie od dolu ramki: to robi plik ekranu
            var close = FindCloseButtons(c, root);
            // 299r4 (R3-64): pas akcji stylu B ustawia komponent (KitBar624 - stale miejsce ekranu, wlasna kontrola) - baza go nie podnosi
            if (close != null && !KitOwns(c))
            {
                if (c.ParentAtBottom(close)) c.RoomAbove("przyciski zamkniecia", close, 6f);
                else c.WatchClear("przyciski zamkniecia", close);   // 624z-baza: kontrola takze bez podniesienia (623z2: Done pod paskiem bez kolizji w logu)
            }
            var t = RoomTable[(int)c.Screen];
            if (t == null) return;
            for (int i = 0; i < t.Length; i++)
            {
                string id = t[i].Id;
                bool parent = id[0] == '^';
                var w = c.FindById(root, parent ? id.Substring(1) : id);
                if (w == null) continue;   // inna zakladka/tryb (lewy panel druzyny bywa pusty) - bez logu
                if (parent) w = w.ParentWidget;
                if (w == null || !c.ParentAtBottom(w)) continue;
                // 299r4 (R3-64): panel nad pasem akcji w wnece paska - dol 24 j. nad gora pasa
                c.RoomAbove(id, w, Math.Max(t[i].Extra, KitPanelExtra(c, w)));
            }
        }

        /// <summary>Przyciski Cancel/Reset/Done: Standard.TripleDialogCloseButtons (DialogButtonsParentWidget) albo Standard.DialogCloseButtons
        /// (ListPanel z przyciskami o pedzlach Standard.DialogCloseButtons.*). Najwyzszy w drzewie (pierwszy w przegladzie wszerz).</summary>
        internal static Widget FindCloseButtons(Scr624Ctx c, Widget root)
        {
            var w = c.FindByType(root, "DialogButtonsParentWidget");
            if (w != null) return w;
            var b = c.FindByBrush(root, "Standard.DialogCloseButtons.DoneButton") ?? c.FindByBrush(root, "Standard.DialogCloseButtons.CancelButton");
            return b != null ? b.ParentWidget : null;
        }
    }

    internal sealed partial class Scr624Ctx
    {
        private sealed class Watch { public string Name; public Widget W; }
        private readonly List<Watch> _watches = new List<Watch>();
        private readonly HashSet<string> _clear = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Dol widzetu nad linia: MarginBottom = max(wartosc gry, Line + extra) (nigdy nizej niz w grze); widzet trafia do CheckClear.</summary>
        internal void RoomAbove(string name, Widget w, float extra)
        {
            if (w == null || Line <= 0f) return;
            float want = Math.Max(Orig(w, F624.MB), Line + extra);
            Put(w, F624.MB, want);
            WatchClear(name, w);
        }

        /// <summary>Rodzic widzetu konczy sie na dole ekranu (3 px tolerancji) - MarginBottom widzetu liczy sie od dolu ekranu. false - rodzic wyzej
        /// (ramka, okienko) albo jeszcze bez ukladu (rozmiar 0 - nastepny przeglad).</summary>
        internal bool ParentAtBottom(Widget w)
        {
            var p = w != null ? w.ParentWidget : null;
            if (p == null || Root == null || !Geom624.Ok) return false;
            if (ReferenceEquals(p, Root)) return true;
            float h = Geom624.SizeY(p), rh = Geom624.PageH(Root);   // 624z-baza: strona UI w px, nie Size korzenia (2x wiekszy przy skali 2)
            if (h < 1f || rh < 1f) return false;
            return Geom624.PosY(p) + h >= rh - 3f;
        }

        /// <summary>Widzet do sprawdzenia dolnej krawedzi wzgledem linii (CheckAll - zdjecia autotestu i log kolizji).</summary>
        internal void WatchClear(string name, Widget w)
        {
            if (w == null) return;
            for (int i = 0; i < _watches.Count; i++) if (ReferenceEquals(_watches[i].W, w)) return;
            _watches.Add(new Watch { Name = name, W = w });
        }

        /// <summary>Dolna krawedz widzetu wchodzi pod linie albo widzet wychodzi nad gore ekranu? Log "KOLIZJA 624: ekran/widzet dol=Y > linia=L"
        /// albo "... gora=G dol=Y - poza gora ekranu" (jednostki od gory ekranu, 1080 = dol przy 16:9). 624z-baza: ekran = strona UI (ScreenHU), nie Size
        /// korzenia; gora < 0 to tez kolizja (623z2: "punkty skupienia dol=-244" bylo "czysto"). Raz na drzewo dla tej samej nazwy, chyba ze always (zdjecia).
        /// true - czysto.</summary>
        internal bool CheckClear(string name, Widget w, bool always = false)
        {
            if (w == null || Ctx == null || Root == null || !Geom624.Ok || !w.IsVisible) return true;
            float k = K;
            float screenH = ScreenHU;
            float h = Geom624.SizeY(w);
            if (h < 1f || screenH < 1f) return true;
            float top = Geom624.PosY(w) * k;
            float bottom = top + h * k;
            float line = screenH - Line;
            bool below = bottom > line + 0.5f, above = top < -0.5f;
            bool ok = !below && !above;
            if (!ok)
            {
                Collisions++;
                if (always || _clear.Add(name))
                {
                    if (above) Log.Info("KOLIZJA 624: " + Name + "/" + name + " gora=" + top.ToString("0.#") + " dol=" + bottom.ToString("0.#") + " - poza gora ekranu (ekran " + screenH.ToString("0") + " j., linia " + Line.ToString("0") + " j.).");
                    else Log.Info("KOLIZJA 624: " + Name + "/" + name + " dol=" + bottom.ToString("0.#") + " > linia=" + line.ToString("0.#") + " (linia " + Line.ToString("0") + " j. nad dolem ekranu " + screenH.ToString("0") + ").");
                }
            }
            else if (always) Log.Info("624 czysto: " + Name + "/" + name + " gora=" + top.ToString("0.#") + " dol=" + bottom.ToString("0.#") + " <= linia=" + line.ToString("0.#") + ".");
            return ok;
        }

        /// <summary>Wszystkie widzety zgloszone do sprawdzenia (RoomAbove, WatchClear) - liczba kolizji.</summary>
        internal int CheckAll(bool always)
        {
            int bad = 0;
            for (int i = 0; i < _watches.Count; i++) if (!CheckClear(_watches[i].Name, _watches[i].W, always)) bad++;
            if (always && _watches.Count == 0) Log.Info("624 czysto: " + Name + " - brak widzetow do sprawdzenia (zaden znany panel ani przyciski zamkniecia w drzewie).");
            return bad;
        }
    }
}
