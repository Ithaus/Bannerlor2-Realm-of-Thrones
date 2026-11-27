using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 299r3 (kryt-r2 R2-60..R2-66) - WSPOLNY MATERIAL KART STYLU B: karta Card5 (ArmCard5.xml), karta menu osady/obozu (ArmCampCard5.xml) i Esc mapy
    /// (ArmEscapeMenu623.xml) w stylu B nie rozciagaja juz jednego obrazka karty (card5_heraldic_tall - rogi i rama rozjezdzaly sie przy innej wysokosci),
    /// tylko skladaja ja z grafiki Ekrany624/6_leather_iron (ta sama co ekrany 624): cien arkusza (frame_b_shadow, pod karta, -36 j.), pergamin 4K 1:1
    /// (sheet_fill4k przez ArmCropWidget624), winieta -25% (vignette_b) i wspolna rama B (frame_b: zelazo 9 j. + mosiadz 3 j., kute naroza 52 j.
    /// nierozciagane). Przy tym wysokosc karty moze isc za trescia (Card5VM/CampCard5VM.Fit299) - rama zostaje ta sama.
    /// ZNACZNIKI W PREFABACH (Id widzetu): "A299frame" - pudlo karty (Sprite pergaminu zdjety, nasze tla jako pierwsze dzieci); "A299:nazwa" - Sprite =
    /// obrazek z grafiki (np. A299:crest_mount, A299:opt_bullet); "A299s3:nazwa" / "A299s9:nazwa" - 3 albo 9 wycinkow jako pierwsze dziecko.
    /// Elementy tylko B / tylko styl 1 przelacza VM (IsB / NotB) - bez grafiki B znaczniki zostaja puste (nic nie rysuja).
    /// Wylacznik: styl paska MCM 1 (albo inny niz 6..9) - Undress: nasze dzieci zdjete, pergamin z pliku wraca. Brak/zly plik grafiki - log raz, karta jak w 299r2.
    /// </summary>
    internal static class CardDress299
    {
        internal const string P = "Karty B (299r3): ";
        private const string Ours = "A299x_";
        internal const float ShadowPad = 36f;   // frame_b_shadow: "pad" w manifescie (j.)
        internal const float FrameInset = 12f;  // grubosc ramy B (j.) - tresc nie wchodzi pod rame
        internal const float BottomPad = 36f;   // R2-64: rama 12 j. + 24 j. pod ostatnim wierszem/przyciskiem
        internal const float MinH = 420f;       // R2-64: najnizsza karta

        private static ScreenSkinAssets624 _a;
        private static int _state;               // 0 - nie probowano, 1 - zle pliki (do konca kampanii), 2 - wczytane
        // recenzja pkt 2: slabe klucze - zamkniete drzewo karty/Esc nie zostaje w pamieci do konca kampanii
        private static ConditionalWeakTable<Widget, Sprite> _orig = new ConditionalWeakTable<Widget, Sprite>();

        /// <summary>Grafika B kart wczytana i styl B wlaczony (VM-y kart licza IsB raz przy budowie).</summary>
        internal static bool On { get { return Assets != null; } }

        internal static ScreenSkinAssets624 Assets
        {
            get
            {
                if (!StylB299.On || _state == 1) return null;
                if (_a != null) return _a;
                try
                {
                    string why;
                    var a = ScreenSkinAssets624.Acquire(StylB299.Style, out why);   // recenzja pkt 3: ta sama instancja co ekrany 624
                    if (a == null || a.Style != StylB299.Style || a.Get("frame_b") == null || a.Get("crest_mount") == null)
                    {
                        _state = 1;
                        Log.Info(P + "grafika B kart NIE wczytana (" + (why ?? (a != null ? a.Note : "?")) + ") - karty z pergaminem z pliku jak w 299r2.");
                        if (a != null) a.Drop();
                        return null;
                    }
                    _a = a; _state = 2;
                    Log.Info(P + "grafika kart: " + a.Note + " - rama frame_b, pergamin 4K 1:1, winieta, cien arkusza.");
                }
                catch (Exception e) { _state = 1; Log.Error("CardDress299.Assets", e); }
                return _a;
            }
        }

        private static bool _ownFrameLogged;
        /// <summary>299r4 (R3-76): rodzaj ryciny karty menu (village, castle, ...) - jedna karta menu naraz.</summary>
        internal static string EngrKind;

        internal static void GameEnd()
        {
            CardArt299.GameEnd();
            _initials.Clear();
            _orig = new ConditionalWeakTable<Widget, Sprite>();
            if (_a != null) { try { _a.Drop(); } catch { } _a = null; }
            _state = 0;
        }

        // ------------------------------------------------------------ znaczniki

        /// <summary>Przeglad drzewa karty: znaczniki A299* dostaja grafike (styl B) albo ja traca (styl inny). Tanio - wolane po LoadMovie i co kilka klatek
        /// (nowe wiersze list). true - karta ubrana w B.</summary>
        internal static bool Dress(Widget root)
        {
            if (root == null) return false;
            var a = Assets;
            try { Walk(root, a, 0); }
            catch (Exception e) { Log.Error("CardDress299.Dress", e); return false; }
            return a != null;
        }

        private static void Walk(Widget w, ScreenSkinAssets624 a, int depth)
        {
            if (w == null || depth > 60) return;
            string id = w.Id;
            if (id != null && id.StartsWith(Ours, StringComparison.Ordinal)) return;
            if (id != null && id.Length > 4 && id.StartsWith("A299", StringComparison.Ordinal)) Apply(w, id, a);
            for (int i = 0; i < w.ChildCount; i++) Walk(w.GetChild(i), a, depth + 1);
        }

        private static void Apply(Widget w, string id, ScreenSkinAssets624 a)
        {
            if (id == "A299frame") { if (w.ParentWidget != null) Frame(w.ParentWidget, a); return; }   // znacznik = pierwsze dziecko pudla karty
            // widzety bez wiazania IsVisible: A299off - wyglad 623 (schowany w B), A299on - tylko w B
            if (id == "A299off") { if (w.IsVisible != (a == null)) w.IsVisible = a == null; return; }
            if (id == "A299on") { if (w.IsVisible != (a != null)) w.IsVisible = a != null; return; }
            // 299r4 (R3-76): slot ryciny karty menu - obrazek wedlug rodzaju miejsca (EngrKind ustawia CampCard5VM)
            if (id == "A299e:menu")
            {
                Sprite e = a != null ? CardArt299.Engraving(EngrKind) : null;
                if (!ReferenceEquals(w.Sprite, e)) w.Sprite = e;
                return;
            }
            int c = id.IndexOf(':');
            if (c < 0) return;
            string kind = id.Substring(0, c), art = id.Substring(c + 1);
            if (kind == "A299")
            {
                Sprite s = a != null ? (CardArt299.Get(art) ?? a.Get(art)) : null;   // 299r4: grafika kart B (Card5/b) przed Ekrany624
                if (!ReferenceEquals(w.Sprite, s)) w.Sprite = s;
                return;
            }
            if (kind == "A299s3" || kind == "A299s9")
            {
                var have = OurChild(w, "s");
                if (a == null) { if (have != null) w.RemoveChild(have); return; }
                if (have != null) return;
                var b = Build(a, w.Context, art);
                if (b == null) return;
                b.Id = Ours + "s";
                b.WidthSizePolicy = SizePolicy.StretchToParent; b.HeightSizePolicy = SizePolicy.StretchToParent;
                w.AddChildAtIndex(b, 0);
            }
        }

        private static Widget OurChild(Widget w, string tag)
        {
            for (int i = 0; i < w.ChildCount; i++)
            {
                var ch = w.GetChild(i);
                if (ch != null && ch.Id == Ours + tag) return ch;
            }
            return null;
        }

        /// <summary>R2-60/R2-61: pudlo karty - cien (pod spodem, -ShadowPad), pergamin 4K + winieta + rama B (StretchToParent). Sprite pergaminu z pliku zdjety
        /// (zapamietany - styl inny niz B przywraca go).</summary>
        private static void Frame(Widget box, ScreenSkinAssets624 a)
        {
            var sh = OurChild(box, "shadow");
            var fr = OurChild(box, "frame");
            if (a == null)
            {
                if (sh != null) box.RemoveChild(sh);
                if (fr != null) box.RemoveChild(fr);
                Sprite o;
                if (_orig.TryGetValue(box, out o)) { if (box.Sprite == null) box.Sprite = o; _orig.Remove(box); }
                return;
            }
            if (box.Sprite != null) { Sprite was; if (!_orig.TryGetValue(box, out was)) _orig.Add(box, box.Sprite); box.Sprite = null; }
            if (fr != null && sh != null) return;
            if (sh == null)
            {
                // 299r4 (R3-70): cien karty 0/6 j., blur 18 j., alfa 0,55 z Card5/b (zapas: frame_b_shadow Ekrany624)
                sh = CardArt299.Build9(box.Context, "card_shadow", null, -1f) ?? Build(a, box.Context, "frame_b_shadow");
                if (sh != null)
                {
                    sh.Id = Ours + "shadow";
                    sh.WidthSizePolicy = SizePolicy.StretchToParent; sh.HeightSizePolicy = SizePolicy.StretchToParent;
                    sh.MarginLeft = -ShadowPad; sh.MarginRight = -ShadowPad; sh.MarginTop = -ShadowPad; sh.MarginBottom = -ShadowPad;
                    box.AddChildAtIndex(sh, 0);
                }
            }
            if (fr == null)
            {
                // 299r4 (R3-70): rama karty card_frame (zelazo 11 j. + mosiadz 3 j., kute naroza-liscie 56 j.) z tym samym pergaminem 4K
                // (sheet_fill4k Ekrany624 - jeden plik pergaminu dla kart i ekranow); brak pliku - rama frame_b z 299r3
                fr = CardArt299.Build9(box.Context, "card_frame", a.Crop("sheet_fill4k"), CardArt299.FrameInset);
                if (fr != null) { if (!_ownFrameLogged) { _ownFrameLogged = true; Log.Info(P + "299r4: rama card_frame (Card5/b) z pergaminem sheet_fill4k i cieniem card_shadow."); } }
                else fr = Build(a, box.Context, "frame_b");
                if (fr == null) { Log.Info(P + "brak obrazka frame_b - karta bez ramy B."); return; }
                fr.Id = Ours + "frame";
                fr.WidthSizePolicy = SizePolicy.StretchToParent; fr.HeightSizePolicy = SizePolicy.StretchToParent;
                // winieta brzegow -25% (osobny 9-slice) tuz nad pergaminem (pierwsze dziecko ramy), pod bokami ramy
                var vig = Build(a, box.Context, "vignette_b");
                if (vig != null)
                {
                    vig.WidthSizePolicy = SizePolicy.StretchToParent; vig.HeightSizePolicy = SizePolicy.StretchToParent;
                    vig.MarginLeft = vig.MarginRight = vig.MarginTop = vig.MarginBottom = FrameInset - 6f;
                    fr.AddChildAtIndex(vig, Math.Min(1, fr.ChildCount));
                }
                int at = OurChild(box, "shadow") != null ? 1 : 0;
                box.AddChildAtIndex(fr, at);
            }
        }

        /// <summary>Widzet z obrazka: 9 wycinkow (z pergaminem spod ramy, gdy "fill"), 3 wycinki albo jeden obrazek (jak Scr624Ctx.Build).</summary>
        internal static Widget Build(ScreenSkinAssets624 a, UIContext ctx, string art)
        {
            if (a == null || ctx == null) return null;
            var own = CardArt299.Build9(ctx, art, null, -1f);   // 299r4: suwak B i inne 9-slice kart z Card5/b
            if (own != null) return own;
            float l, r, t, b;
            var n9 = a.Nine(art, out l, out r, out t, out b);
            Widget w = null;
            if (n9 != null) w = Scr624Ctx.Slices9(ctx, n9, l, r, t, b, a.FillInset(art));
            else
            {
                var n3 = a.Three(art, out l, out r);
                if (n3 != null) w = Scr624Ctx.Slices3(ctx, n3, l, r);
                else
                {
                    var one = a.Get(art);
                    if (one != null) w = new Widget(ctx) { Sprite = one };
                }
            }
            if (w != null) { w.DoNotAcceptEvents = true; w.DoNotPassEventsToChildren = true; }
            return w;
        }

        // ------------------------------------------------------------ R2-64: wysokosc z tresci, przewijanie pelnymi wierszami

        private static readonly List<float> _tops = new List<float>(), _bots = new List<float>();
        private static WeakReference _mRef;
        private static Widget _mW { get { return _mRef != null ? _mRef.Target as Widget : null; } set { _mRef = value != null ? new WeakReference(value) : null; } }
        private static int _mN;
        private static float _mH, _mAvail, _mVis;

        /// <summary>Wysokosc tresci przewijanej (ListPanel "Content") w j. i widoczna wysokosc pola tresci przy limicie avail: cala tresc, gdy sie miesci;
        /// inaczej najwieksza krawedz wiersza &lt;= avail, ktorej nie przecina zaden wiersz ani akapit (dol pola nigdy nie tnie liter - R2-64).
        /// false - brak ukladu (pierwsza klatka) albo brak pomiaru.</summary>
        internal static bool Measure(Widget content, float avail, out float contentU, out float visibleU)
        {
            contentU = visibleU = 0f;
            if (content == null || !Geom624.Ok || content.Context == null) return false;
            float k = content.Context.CustomInverseScale > 0f ? content.Context.CustomInverseScale : 1f;
            float h = Geom624.SizeY(content) * k;
            if (h < 1f) return false;
            contentU = h;
            if (h <= avail + 0.5f) { visibleU = h; return true; }
            // recenzja pkt 8: przechodzenie wierszy tylko przy zmianie tresci (wysokosc, liczba wierszy, limit) - inaczej wynik z poprzedniej klatki
            int n = content.ChildCount;
            if (ReferenceEquals(content, _mW) && n == _mN && Math.Abs(h - _mH) < 0.25f && Math.Abs(avail - _mAvail) < 0.25f) { visibleU = _mVis; return true; }
            _tops.Clear(); _bots.Clear();
            float top = Geom624.PosY(content);
            Spans(content, top, k, 0);
            float best = 0f;
            for (int i = 0; i < _bots.Count; i++)
            {
                float e = _bots[i];
                if (e > avail + 0.25f || e <= best) continue;
                bool ok = true;
                for (int j = 0; j < _tops.Count && ok; j++) if (_tops[j] < e - 0.75f && _bots[j] > e + 0.75f) ok = false;
                if (ok) best = e;
            }
            visibleU = best >= avail * 0.5f ? best : avail;   // krawedz za wysoko (jeden ogromny wiersz) - pole jak bylo
            _mW = content; _mN = n; _mH = h; _mAvail = avail; _mVis = visibleU;
            return true;
        }

        private static void Spans(Widget w, float top, float k, int depth)
        {
            if (depth > 40) return;
            for (int i = 0; i < w.ChildCount; i++)
            {
                var c = w.GetChild(i);
                if (c == null || !c.IsVisible) continue;
                float sy = Geom624.SizeY(c) * k;
                if (sy < 0.5f) continue;
                bool leaf = c.ChildCount == 0 || c is ButtonWidget || c is TextWidget || c is RichTextWidget;
                if (leaf)
                {
                    float t = (Geom624.PosY(c) - top) * k;
                    _tops.Add(t); _bots.Add(t + sy);
                    if (c is ButtonWidget && sy > 120f) Spans(c, top, k, depth + 1);   // wysoki wiersz z rozwinieciem - jego wnetrze tez
                }
                else Spans(c, top, k, depth + 1);
            }
        }

        // ------------------------------------------------------------ R2-63: herb w kartuszu

        /// <summary>R2-63 / 299r4 (R3-69): herb do kartusza karty z kontekstu. Kolejnosc: niewola (porywacze), osada (biezaca albo osada spotkania:
        /// kryjowka - herb bandytow jej kultury, inna - Settlement.OwnerClan.Banner), spotkana partia (przywodca; bandyci - herb frakcji), gracz
        /// (oboz, sen, widoki paska). Herb bez godla (sam kolor tla - "pusty bordowy proporzec" biegu A) zastapiony herbem krolestwa tego rodu;
        /// bez godla i krolestwa - null (wolajacy stawia znak korony emblem_crown). null - brak herbu.</summary>
        internal static Banner ContextBanner(out string why)
        {
            if (!On) return ContextBannerR3(out why);   // recenzja 299r4 pkt 3: poza B herb jak w 299r3
            why = "gracz";
            Banner b = null;
            try
            {
                if (PlayerCaptivity.IsCaptive && PlayerCaptivity.CaptorParty != null)
                {
                    b = PartyBanner(PlayerCaptivity.CaptorParty);
                    if (b != null) why = "porywacze";
                }
                Settlement s = null;
                if (b == null)
                {
                    s = Settlement.CurrentSettlement;
                    if (s == null && PlayerEncounter.Current != null) { try { s = PlayerEncounter.EncounterSettlement; } catch { s = null; } }
                }
                if (s != null)
                {
                    b = PlaceBanner(s);
                    if (b != null) why = (s.IsHideout ? "bandyci kryjowki " : "wlasciciel osady ") + s.Name;
                }
                if (b == null && PlayerEncounter.Current != null && PlayerEncounter.EncounteredParty != null)
                {
                    b = PartyBanner(PlayerEncounter.EncounteredParty);
                    if (b != null) why = "przywodca spotkanej partii";
                }
            }
            catch (Exception e) { Log.Error("CardDress299.ContextBanner", e); b = null; }
            if (b == null)
            {
                why = "gracz";
                b = PlayerBanner();
            }
            return Usable(b) ? b : null;
        }

        /// <summary>Herb z kontekstu 299r3 (styl inny niz B - wylacznik przywraca stary wyglad): osada (wlasciciel), niewola (porywacze), spotkanie
        /// (przywodca partii), brak - herb rodu gracza.</summary>
        private static Banner ContextBannerR3(out string why)
        {
            why = "gracz";
            Banner b = null;
            try
            {
                var s = Settlement.CurrentSettlement;
                if (s != null)
                {
                    var oc = s.OwnerClan;
                    if (oc != null && oc.Banner != null) { b = oc.Banner; why = "wlasciciel osady " + s.Name; }
                }
                if (b == null && PlayerCaptivity.IsCaptive && PlayerCaptivity.CaptorParty != null)
                {
                    b = PartyBanner(PlayerCaptivity.CaptorParty);
                    if (b != null) why = "porywacze";
                }
                if (b == null && PlayerEncounter.Current != null && PlayerEncounter.EncounteredParty != null)
                {
                    b = PartyBanner(PlayerEncounter.EncounteredParty);
                    if (b != null) why = "przywodca spotkanej partii";
                }
            }
            catch (Exception e) { Log.Error("CardDress299.ContextBannerR3", e); b = null; }
            if (b == null) { why = "gracz"; b = Clan.PlayerClan != null ? Clan.PlayerClan.Banner : null; }
            return Usable(b) ? b : null;
        }

        /// <summary>299r4: herb osady - kryjowka: herb bandytow jej kultury (inaczej pierwszych bandytow z herbem); osada: herb wlasciciela,
        /// a gdy bez godla - herb jego krolestwa.</summary>
        internal static Banner PlaceBanner(Settlement s)
        {
            if (s == null) return null;
            try
            {
                if (s.IsHideout)
                {
                    Banner any = null;
                    foreach (var k in Clan.BanditFactions)
                    {
                        if (k == null || !Usable(k.Banner)) continue;
                        if (any == null) any = k.Banner;
                        if (s.Culture != null && k.Culture == s.Culture) return k.Banner;
                    }
                    return any;
                }
                var oc = s.OwnerClan;
                if (oc == null) return null;
                if (HasSigil(oc.Banner)) return oc.Banner;
                var kd = oc.Kingdom;
                if (kd != null && HasSigil(kd.Banner)) return kd.Banner;
                return Usable(oc.Banner) ? oc.Banner : null;
            }
            catch (Exception e) { Log.Error("CardDress299.PlaceBanner", e); return null; }
        }

        /// <summary>299r4: herb gracza z godlem (rod, potem krolestwo); null - rod bez godla i bez krolestwa z godlem (karta stawia znak korony).</summary>
        internal static Banner PlayerBanner()
        {
            try
            {
                var c = Clan.PlayerClan;
                if (c == null) return null;
                if (HasSigil(c.Banner)) return c.Banner;
                var kd = c.Kingdom;
                if (kd != null && HasSigil(kd.Banner)) return kd.Banner;
                // 299r5 (R4-67/R4-73): herb jednolity zostaje (kartusz dostaje inicjal rodu - InitialFor), znak korony tylko bez herbu
                if (Usable(c.Banner)) return c.Banner;
            }
            catch (Exception e) { Log.Error("CardDress299.PlayerBanner", e); }
            return null;
        }

        private static bool Usable(Banner b) { return b != null && !string.IsNullOrEmpty(b.BannerCode); }

        /// <summary>299r4 (R3-69): herb ma godlo - sam kolor tla w kartuszu to "pusty proporzec". 299r5 (R4-67: Sharp Point/Karda, Hook, Sweetport -
        /// "pusty bordowy proporzec" mimo sprawdzenia): herb gry ma prawie zawsze warstwe ikony, ale bywa ona w kolorze tla (albo malenka) -
        /// godlo liczy sie tylko, gdy ikona (min. 40 j. herbu) ma wypelnienie albo obrys w kolorze innym niz tlo.</summary>
        internal static bool HasSigil(Banner b)
        {
            if (!Usable(b)) return false;
            try
            {
                var l = b.BannerDataList;
                if (l == null || l.Count < 2) return false;
                var bg = l[0];
                if (bg == null) return true;
                // recenzja r5 pkt 6 (herby z dwukolorowym tlem): tlo w dwoch kolorach (wzor tla) - ikona widoczna, gdy rozni sie od KTOREGOKOLWIEK
                // koloru tla (stoi przynajmniej na czesci pola innego koloru); jednolite tlo - jak dotad, ikona inna niz tlo
                bool twoTone = !SameColour(bg.ColorId, bg.ColorId2);
                for (int i = 1; i < l.Count; i++)
                {
                    var d = l[i];
                    if (d == null) continue;
                    if (Math.Abs(d.Size.x) < 40f || Math.Abs(d.Size.y) < 40f) continue;
                    if (!SameColour(d.ColorId, bg.ColorId)) return true;
                    if (twoTone && !SameColour(d.ColorId, bg.ColorId2)) return true;
                    if (d.DrawStroke && !SameColour(d.ColorId2, bg.ColorId)) return true;
                }
                return false;
            }
            catch { return true; }
        }

        /// <summary>Dwa kolory palety herbow (id) praktycznie te same (roznica kanalow RGB razem &lt; 36).</summary>
        private static bool SameColour(int a, int b)
        {
            if (a == b) return true;
            try
            {
                uint ca = BannerManager.GetColor(a), cb = BannerManager.GetColor(b);
                int d = Math.Abs((int)((ca >> 16) & 255) - (int)((cb >> 16) & 255)) + Math.Abs((int)((ca >> 8) & 255) - (int)((cb >> 8) & 255))
                        + Math.Abs((int)(ca & 255) - (int)(cb & 255));
                return d < 36;
            }
            catch { return false; }
        }

        // 299r5 (R4-67/R4-73): inicjal rodu na herbie jednolitym (bez godla) - kod herbu -> inicjal ("" - herb z godlem albo nieznany)
        private static readonly Dictionary<string, string> _initials = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Inicjal rodu/krolestwa, ktorego herb ma ten kod, gdy herb nie ma godla (kartusz pokazuje wtedy litere w mosiadzu na polu herbu);
        /// "" - herb z godlem albo nie znaleziony. Wynik zapamietany (watek gry - VM kart).</summary>
        internal static string InitialFor(string code)
        {
            if (string.IsNullOrEmpty(code)) return "";
            string r;
            if (_initials.TryGetValue(code, out r)) return r;
            r = "";
            try
            {
                bool found = false;
                foreach (var c in Clan.All)
                {
                    if (c == null || c.Banner == null || c.Banner.BannerCode != code) continue;
                    found = true;
                    if (!HasSigil(c.Banner)) r = Initial(c.Name != null ? c.Name.ToString() : "");
                    break;
                }
                if (!found)
                    foreach (var k in Kingdom.All)
                    {
                        if (k == null || k.Banner == null || k.Banner.BannerCode != code) continue;
                        if (!HasSigil(k.Banner)) r = Initial(k.Name != null ? k.Name.ToString() : "");
                        break;
                    }
            }
            catch (Exception e) { Log.Error("CardDress299.InitialFor", e); r = ""; }
            if (_initials.Count > 256) _initials.Clear();
            _initials[code] = r;
            return r;
        }

        private static string Initial(string n)
        {
            n = (n ?? "").Trim();
            foreach (var pre in new[] { "House ", "The ", "Clan " })
                if (n.StartsWith(pre, StringComparison.OrdinalIgnoreCase) && n.Length > pre.Length) n = n.Substring(pre.Length).TrimStart();
            for (int i = 0; i < n.Length; i++) if (char.IsLetter(n[i])) return char.ToUpperInvariant(n[i]).ToString();
            return "";
        }

        private static Banner PartyBanner(PartyBase p)
        {
            if (p == null) return null;
            var lh = p.LeaderHero;
            if (lh != null && lh.Clan != null && Usable(lh.Clan.Banner))
            {
                if (!On || HasSigil(lh.Clan.Banner) || lh.Clan.Kingdom == null || !HasSigil(lh.Clan.Kingdom.Banner)) return lh.Clan.Banner;
                return lh.Clan.Kingdom.Banner;
            }
            var f = p.MapFaction;   // bandyci, Inni, frakcje bez przywodcy - herb frakcji (klan bandytow ma herb kultury)
            if (f != null && Usable(f.Banner)) return f.Banner;
            return null;
        }

        internal static BannerImageIdentifierVM ContextBannerVM()
        {
            try
            {
                string why;
                var b = ContextBanner(out why);
                return b != null ? new BannerImageIdentifierVM(b, true) : null;
            }
            catch (Exception e) { Log.Error("CardDress299.ContextBannerVM", e); return null; }
        }

        internal static BannerImageIdentifierVM BannerVM(Banner b)
        {
            try { return Usable(b) ? new BannerImageIdentifierVM(b, true) : null; }
            catch (Exception e) { Log.Error("CardDress299.BannerVM", e); return null; }
        }

        /// <summary>299r4 (R3-69): znak instytucji karty z klucza (Card5.Open): Zelazny Bank - "bank", Mistrzowie z Qohoru - "qohor"; kryjowka
        /// i rada miasta maja herb (BannerFor / Card5VM.CrestPlace), nie znak. null - herb z kontekstu.</summary>
        internal static string EmblemFor(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (key.StartsWith("#title:", StringComparison.Ordinal))   // 299r5 (R4-67: dwa rozne znaki Qohor) - z tytulu karty tylko Qohor
                return key.IndexOf("qohor", StringComparison.OrdinalIgnoreCase) >= 0 ? "qohor" : null;
            if (key.IndexOf("bank", StringComparison.OrdinalIgnoreCase) >= 0) return "bank";
            if (key.IndexOf("qohor", StringComparison.OrdinalIgnoreCase) >= 0) return "qohor";
            return null;
        }

        /// <summary>299r4 (R3-69): herb karty z klucza, gdy nie z kontekstu: kryjowka - bandyci (osada kryjowki: biezaca albo spotkania;
        /// inaczej herb pierwszych bandytow z godlem). null - herb z kontekstu.</summary>
        internal static Banner BannerFor(string key)
        {
            if (string.IsNullOrEmpty(key) || key.IndexOf("kryjowka", StringComparison.OrdinalIgnoreCase) < 0) return null;
            try
            {
                Settlement s = Settlement.CurrentSettlement;
                if ((s == null || !s.IsHideout) && PlayerEncounter.Current != null) { try { s = PlayerEncounter.EncounterSettlement; } catch { s = null; } }
                if (s != null && s.IsHideout) return PlaceBanner(s);
                foreach (var k in Clan.BanditFactions) if (k != null && HasSigil(k.Banner)) return k.Banner;
            }
            catch (Exception e) { Log.Error("CardDress299.BannerFor", e); }
            return null;
        }
    }
}
