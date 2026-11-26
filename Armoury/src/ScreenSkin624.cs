using System;
using System.Collections.Generic;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>Ekrany gry obslugiwane przez 624 (indeks w tablicach ScreenSkin624).</summary>
    internal enum Scr624
    {
        None = 0, Character = 1, Inventory = 2, Party = 3, Quests = 4, Encyclopedia = 5, Clan = 6, Kingdom = 7, Port = 8, Forge = 9,
    }

    /// <summary>
    /// 624 - EKRANY GRY W STYLU 623 (pergamin heraldyczny, arras z Bayeux u gory, len pod spodem, atrament). BAZA: wykrycie ekranu, warstwa i korzen,
    /// klucze MCM, wspolna dolna linia tresci (BottomLine624 - ScreenSkin624.Room.cs), pomocniki zmian z zapisem (Scr624Ctx - ScreenSkin624.Kit.cs),
    /// wspolna grafika (ScreenSkinAssets624 - ScreenSkin624.Assets.cs), zdjecia autotestu (StewardReport618.Scr624.cs).
    /// DROGA (plan 624 pkt 0.1) - tylko zmiany w czasie dzialania na zywym drzewie widzetow, jak MapBarSkin623/MenuOverlaySkin623: Sprite, Margin*,
    /// Suggested*, Color, IsVisible, wyrownanie konkretnego widzetu z zapisem; wlasny klon pedzla w BrushWidget._clonedBrush; NASZE widzety-tla bez myszy.
    /// Zadnych pedzli/prefabow o nazwach gry, zadnych PrefabExtension, Id i rodzice widzetow gry nietkniete, nic nie usuwamy.
    /// Wyglad (klucz ScreenSkin624 + klucz ekranu, tylko przy MapBarStyle623 = 1) i miejsce nad paskiem (ScreenRoom624 - takze bez wygladu, przy kazdym
    /// stylu paska) sa osobne. Off, koniec gry, zamkniecie ekranu albo 8 potkniec ekranu - kazda zmiana z zapisu z powrotem, nasze widzety usuniete.
    /// EKRANY ROSNA W SWOICH PLIKACH (rownolegle zadania): ScreenSkin624.&lt;Ekran&gt;.cs implementuje metody czesciowe nizej:
    ///   Apply&lt;Ekran&gt;624(c)  - wyglad (tylko przy kluczu wygladu), wolany przy nowym drzewie, co 0,5 s, przy zmianie liczby wierszy (RowWatcher) i na zadanie (c.Resweep);
    ///   Room&lt;Ekran&gt;624(c)   - miejsce nad paskiem wlasne ekranu (przy ScreenRoom624 albo wygladzie), po ogolnym ApplyRoom bazy;
    ///   Tick&lt;Ekran&gt;624(c)   - co klatke, tanio (np. zmiana zakladki w VM -&gt; c.Resweep = true);
    ///   Forget&lt;Ekran&gt;624(c) - nowe drzewo albo przywrocenie: wyczyscic wlasne pola ekranu (zapisy zmian trzyma baza).
    /// Metoda niezaimplementowana znika przy kompilacji - ekran zostaje w wygladzie gry, tylko z podniesiona linia (ApplyRoom bazy).
    /// </summary>
    internal static partial class ScreenSkin624
    {
        internal const string P = "Ekrany gry (624): ";
        internal const int Count = 10;
        internal static readonly string[] Names = { "-", "postac", "ekwipunek", "druzyna", "zadania", "encyklopedia", "rod", "krolestwo", "port", "kuznia" };

        // ------------------------------------------------------------ punkty wpiecia ekranow (implementacje w ScreenSkin624.<Ekran>.cs)
        static partial void ApplyCharacter624(Scr624Ctx c);
        static partial void ApplyInventory624(Scr624Ctx c);
        static partial void ApplyParty624(Scr624Ctx c);
        static partial void ApplyQuests624(Scr624Ctx c);
        static partial void ApplyEncyclopedia624(Scr624Ctx c);
        static partial void ApplyClan624(Scr624Ctx c);
        static partial void ApplyKingdom624(Scr624Ctx c);
        static partial void ApplyPort624(Scr624Ctx c);
        static partial void ApplyForge624(Scr624Ctx c);

        static partial void RoomCharacter624(Scr624Ctx c);
        static partial void RoomInventory624(Scr624Ctx c);
        static partial void RoomParty624(Scr624Ctx c);
        static partial void RoomQuests624(Scr624Ctx c);
        static partial void RoomEncyclopedia624(Scr624Ctx c);
        static partial void RoomClan624(Scr624Ctx c);
        static partial void RoomKingdom624(Scr624Ctx c);
        static partial void RoomPort624(Scr624Ctx c);
        static partial void RoomForge624(Scr624Ctx c);

        static partial void TickCharacter624(Scr624Ctx c);
        static partial void TickInventory624(Scr624Ctx c);
        static partial void TickParty624(Scr624Ctx c);
        static partial void TickQuests624(Scr624Ctx c);
        static partial void TickEncyclopedia624(Scr624Ctx c);
        static partial void TickClan624(Scr624Ctx c);
        static partial void TickKingdom624(Scr624Ctx c);
        static partial void TickPort624(Scr624Ctx c);
        static partial void TickForge624(Scr624Ctx c);

        static partial void ForgetCharacter624(Scr624Ctx c);
        static partial void ForgetInventory624(Scr624Ctx c);
        static partial void ForgetParty624(Scr624Ctx c);
        static partial void ForgetQuests624(Scr624Ctx c);
        static partial void ForgetEncyclopedia624(Scr624Ctx c);
        static partial void ForgetClan624(Scr624Ctx c);
        static partial void ForgetKingdom624(Scr624Ctx c);
        static partial void ForgetPort624(Scr624Ctx c);
        static partial void ForgetForge624(Scr624Ctx c);

        private static void CallApply(Scr624Ctx c)
        {
            switch (c.Screen)
            {
                case Scr624.Character: ApplyCharacter624(c); break;
                case Scr624.Inventory: ApplyInventory624(c); break;
                case Scr624.Party: ApplyParty624(c); break;
                case Scr624.Quests: ApplyQuests624(c); break;
                case Scr624.Encyclopedia: ApplyEncyclopedia624(c); break;
                case Scr624.Clan: ApplyClan624(c); break;
                case Scr624.Kingdom: ApplyKingdom624(c); break;
                case Scr624.Port: ApplyPort624(c); break;
                case Scr624.Forge: ApplyForge624(c); break;
            }
        }

        private static void CallRoom(Scr624Ctx c)
        {
            switch (c.Screen)
            {
                case Scr624.Character: RoomCharacter624(c); break;
                case Scr624.Inventory: RoomInventory624(c); break;
                case Scr624.Party: RoomParty624(c); break;
                case Scr624.Quests: RoomQuests624(c); break;
                case Scr624.Encyclopedia: RoomEncyclopedia624(c); break;
                case Scr624.Clan: RoomClan624(c); break;
                case Scr624.Kingdom: RoomKingdom624(c); break;
                case Scr624.Port: RoomPort624(c); break;
                case Scr624.Forge: RoomForge624(c); break;
            }
        }

        private static void CallTick(Scr624Ctx c)
        {
            switch (c.Screen)
            {
                case Scr624.Character: TickCharacter624(c); break;
                case Scr624.Inventory: TickInventory624(c); break;
                case Scr624.Party: TickParty624(c); break;
                case Scr624.Quests: TickQuests624(c); break;
                case Scr624.Encyclopedia: TickEncyclopedia624(c); break;
                case Scr624.Clan: TickClan624(c); break;
                case Scr624.Kingdom: TickKingdom624(c); break;
                case Scr624.Port: TickPort624(c); break;
                case Scr624.Forge: TickForge624(c); break;
            }
        }

        internal static void CallForget(Scr624Ctx c)
        {
            switch (c.Screen)
            {
                case Scr624.Character: ForgetCharacter624(c); break;
                case Scr624.Inventory: ForgetInventory624(c); break;
                case Scr624.Party: ForgetParty624(c); break;
                case Scr624.Quests: ForgetQuests624(c); break;
                case Scr624.Encyclopedia: ForgetEncyclopedia624(c); break;
                case Scr624.Clan: ForgetClan624(c); break;
                case Scr624.Kingdom: ForgetKingdom624(c); break;
                case Scr624.Port: ForgetPort624(c); break;
                case Scr624.Forge: ForgetForge624(c); break;
            }
        }

        // ------------------------------------------------------------ klucze (z MCM na zywo, jak 623p)
        private static readonly bool[] _liveScr = { true, true, true, true, true, true, true, true, true, true };
        private static bool _liveSkin = true, _liveRoom = true;
        private static int _liveAt = Environment.TickCount - 100000;
        private static bool _mcmBroken;
        private static int _photo = -1;   // autotest zdjec: -1 klucze gracza, 0 wyglad chwilowo Off (linia zostaje), 1 wyglad chwilowo TAK

        private static void Refresh()
        {
            if (unchecked(Environment.TickCount - _liveAt) < 500) return;
            _liveAt = Environment.TickCount;
            var s = Settings.Current;
            bool skin = s == null || s.ScreenSkin624, room = s == null || s.ScreenRoom624;
            if (s != null)
            {
                _liveScr[1] = s.ScreenSkin624Character; _liveScr[2] = s.ScreenSkin624Inventory; _liveScr[3] = s.ScreenSkin624Party;
                _liveScr[4] = s.ScreenSkin624Quests; _liveScr[5] = s.ScreenSkin624Encyclopedia; _liveScr[6] = s.ScreenSkin624Clan;
                _liveScr[7] = s.ScreenSkin624Kingdom; _liveScr[8] = s.ScreenSkin624Port; _liveScr[9] = s.ScreenSkin624Forge;
            }
            if (!_mcmBroken)
            {
                try { McmKeys(ref skin, ref room); }
                catch (Exception e) { _mcmBroken = true; Log.Error("ScreenSkin624.Refresh (MCM)", e); }
            }
            _liveSkin = skin; _liveRoom = room;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void McmKeys(ref bool skin, ref bool room)
        {
            var i = McmSettings.Instance;
            if (i == null) return;
            skin = i.ScreenSkin624; room = i.ScreenRoom624;
            _liveScr[1] = i.ScreenSkin624Character; _liveScr[2] = i.ScreenSkin624Inventory; _liveScr[3] = i.ScreenSkin624Party;
            _liveScr[4] = i.ScreenSkin624Quests; _liveScr[5] = i.ScreenSkin624Encyclopedia; _liveScr[6] = i.ScreenSkin624Clan;
            _liveScr[7] = i.ScreenSkin624Kingdom; _liveScr[8] = i.ScreenSkin624Port; _liveScr[9] = i.ScreenSkin624Forge;
        }

        /// <summary>Wyglad ekranu w stylu: klucz glowny + klucz ekranu, tylko przy pasku w stylu 1 albo 6 (299: B - grafika Ekrany624/6_leather_iron). Autotest: PhotoSkin.</summary>
        internal static bool SkinOn(Scr624 s)
        {
            if (s == Scr624.None || Campaign.Current == null) return false;
            if (_photo >= 0) return _photo == 1 && StylB299.Skinned(MapBarSkin623.Wanted);   // 299: styl 1 albo 6 (B)
            Refresh();
            return _liveSkin && _liveScr[(int)s] && StylB299.Skinned(MapBarSkin623.Wanted);
        }

        /// <summary>Miejsce nad paskiem: klucz ScreenRoom624 (kazdy styl paska, takze bez wygladu) albo wyglad ekranu (styl ma swoja linie zawsze).</summary>
        internal static bool RoomOn(Scr624 s)
        {
            if (s == Scr624.None || Campaign.Current == null) return false;
            Refresh();
            return _liveRoom || SkinOn(s);
        }

        /// <summary>Autotest zdjec: -1 klucze gracza, 0 wyglad gry z nasza linia (zdjecie -off), 1 wyglad w stylu (klucze MCM nietkniete).</summary>
        internal static void PhotoSkin(int v) { _photo = v < 0 ? -1 : v == 0 ? 0 : 1; _acc = 1f; }

        // ------------------------------------------------------------ stan
        private static readonly Scr624Ctx[] _ctx = new Scr624Ctx[Count];
        private static Scr624 _active;
        private static ScreenBase _activeScreen;
        private static float _acc = 1f;
        private static int _lastKey = -1, _stumbles, _searchFrames;
        private static bool _dead;
        private static ScreenSkinAssets624 _assets;
        private static int _assetsFail;          // 0 - nie probowano, 1 - zle pliki (wyglad gry do konca kampanii), 2 - wczytane
        private static int _offAt;               // TickCount wyjscia ze wszystkich ekranow 624 z wczytana grafika (0 - na ekranie)
        private const int OffKeepMs = 30000;

        internal static Scr624 Active { get { return _active; } }
        internal static Scr624Ctx Ctx(Scr624 s) { return s == Scr624.None ? null : _ctx[(int)s]; }

        private static Scr624Ctx C(Scr624 s)
        {
            var c = _ctx[(int)s];
            if (c == null) { c = new Scr624Ctx(s); _ctx[(int)s] = c; }
            return c;
        }

        internal static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 8) Log.Error("ScreenSkin624." + where + " (potkniecie " + _stumbles + ")", e);
            if (_stumbles >= 8 && !_dead)
            {
                _dead = true;
                Log.Info(P + "8 potkniec bazy - ekrany 624 wycofane do konca sesji (ekrany jak w grze).");
                try { RestoreAll("potkniecia bazy"); } catch { }
            }
        }

        // ------------------------------------------------------------ klatka (SubModuleMain.Card5Tick, po MenuOverlaySkin623)

        internal static void AppTick(float dt)
        {
            if (_dead) { if (_barHidden) BarHide624(false); return; }
            if (!_uxTried) UiExtQuiet();   // 299r1: czerwony komunikat UIExtenderEx o DiplomacyPanel - tylko do logu
            try
            {
                if (Campaign.Current == null)
                {
                    if (_active != Scr624.None || AnyRecords()) RestoreAll("brak kampanii");
                    _active = Scr624.None;
                    StewardReport618.ScrPhotoTick624(Scr624.None, null);
                    return;
                }
                ScreenBase top;
                var s = Detect(out top);
                if (s != _active || !ReferenceEquals(top, _activeScreen))
                {
                    // inny ekran na wierzchu: ekrany, ktorych ekran gry juz nie jest na wierzchu - zapisy z powrotem (drzewo zamkniete albo
                    // przykryte - po powrocie styl od nowa, bez zapisywania naszych wartosci jako "gry")
                    for (int i = 1; i < Count; i++)
                    {
                        var o = _ctx[i];
                        if (o == null) continue;
                        if (o.Screen == s && (o.Owner == null || ReferenceEquals(o.Owner, top))) continue;   // recenzja 624-baza: ten sam typ na nowym ekranie - stare drzewo z powrotem
                        if (o.Owner != null && ReferenceEquals(o.Owner, top) && s == Scr624.Encyclopedia) continue;   // encyklopedia nad ekranem rodu/krolestwa - ekran pod spodem zostaje
                        if (o.HasTree) { o.RestoreAll("ekran zamkniety albo przykryty"); o.Forget(); }
                    }
                    _active = s;
                    _activeScreen = top;
                    _acc = 1f;
                    _searchFrames = 0;
                }
                if (s == Scr624.None)
                {
                    BarHide624(false);
                    OffDrop(false);
                    StewardReport618.ScrPhotoTick624(Scr624.None, null);
                    return;
                }
                var c = C(s);
                if (c.Dead) { BarHide624(false); StewardReport618.ScrPhotoTick624(s, null); return; }   // recenzja pkt 1: pasek wraca takze tu
                bool skin = SkinOn(s), room = RoomOn(s);
                if (skin) StyleSwitch(MapBarSkin623.Wanted);   // 299: styl 1 <-> 6 - wyglad gry z powrotem, grafika drugiego stylu przy nastepnym przegladzie
                int key = (skin ? 2 : 0) + (room ? 1 : 0) + (int)s * 4 + _assetStyle * 1000;
                _acc += dt;
                BarHide624(BarHideB && skin && _assets != null && _assets.Style == StylB299.Style);   // 299r3 (R2-62): wylaczone - makieta B ma pasek z nawigacja
                if (!skin && !room)
                {
                    if (c.HasRecords) c.RestoreAll("klucze Off");
                    OffDrop(false);
                    _lastKey = key;
                    StewardReport618.ScrPhotoTick624(s, c);
                    return;
                }
                OffDrop(skin);
                bool now = key != _lastKey || _acc >= 0.5f || c.Resweep;
                if (!now)
                {
                    if (c.Mark == null) now = ++_searchFrames <= 30;              // film jeszcze sie laduje - szukanie co klatke przez 30 klatek
                    else if (!c.Alive(c.Mark) || !c.LayerLive()) now = true;        // nowe drzewo (albo warstwa zdjeta - recenzja 624-baza)
                }
                if (now)
                {
                    _acc = 0f;
                    _lastKey = key;
                    c.Resweep = false;
                    Sweep(c, top, skin, room);
                }
                if (c.HasTree && !c.Dead)
                {
                    try
                    {
                        c.Frame();
                        CallTick(c);
                    }
                    catch (Exception e) { c.Stumble("klatka", e); }
                }
                StewardReport618.ScrPhotoTick624(s, c);
            }
            catch (Exception e) { Stumble("AppTick", e); }
        }

        internal static void GameEnd()
        {
            try { BarHide624(false); } catch { }
            _barRoot = null;
            try { RestoreAll("koniec gry"); } catch (Exception e) { Stumble("GameEnd", e); }
            _photo = -1;
            _active = Scr624.None; _activeScreen = null;
            for (int i = 1; i < Count; i++) { var c = _ctx[i]; if (c != null) c.EndSession(); }
            if (_assets != null) { try { _assets.Drop(); } catch { } _assets = null; }
            _assetsFail = 0; _offAt = 0;
            try { StewardReport618.ScrGameEnd624(); } catch { }
        }

        private static bool AnyRecords()
        {
            for (int i = 1; i < Count; i++) { var c = _ctx[i]; if (c != null && c.HasRecords) return true; }
            return false;
        }

        private static void RestoreAll(string why)
        {
            BarHide624(false);   // recenzja pkt 1: pasek mapy z powrotem przy kazdym wycofaniu (takze po 8 potknieciach bazy)
            for (int i = 1; i < Count; i++)
            {
                var c = _ctx[i];
                if (c == null) continue;
                try { if (c.HasTree) c.RestoreAll(why); c.Forget(); } catch { }
            }
        }

        /// <summary>Grafika zostaje 30 s po zejsciu ze wszystkich ekranow 624 albo po Off wygladu (krotkie wyjscie/zdjecie -off bez ponownego wczytania PNG).</summary>
        private static void OffDrop(bool skinNow)
        {
            if (skinNow) { _offAt = 0; return; }
            if (_assets == null) return;
            if (_offAt == 0) { _offAt = Environment.TickCount | 1; return; }
            if (unchecked(Environment.TickCount - _offAt) < OffKeepMs) return;
            if (AnySkinApplied()) return;
            try { _assets.Drop(); } catch (Exception e) { Stumble("Release", e); }
            _assets = null;
            _assetsFail = 0;
            _offAt = 0;
            Log.Info(P + "grafika zwolniona (30 s poza ekranami w stylu).");
        }

        private static bool AnySkinApplied()
        {
            for (int i = 1; i < Count; i++) { var c = _ctx[i]; if (c != null && c.SkinApplied) return true; }
            return false;
        }

        private static int _assetStyle = 1;      // 299: styl grafiki ekranow (1 - 1_parchment, 6 - 6_leather_iron) wedlug stylu paska

        /// <summary>299: zmiana stylu paska 1 &lt;-&gt; 6 przy wlaczonym wygladzie: wszystkie ekrany z powrotem do wygladu gry (zapisy), grafika zwolniona,
        /// kolory Ink624 wroca z manifestu nowego stylu przy wczytaniu; nastepny przeglad naklada nowy styl od zera.</summary>
        private static void StyleSwitch(int barStyle)
        {
            int st = StylB299.IsB(barStyle) ? StylB299.Style : 1;   // 299r1: rodzina B (6..9) - jedna grafika ekranow
            if (st == _assetStyle) return;
            int was = _assetStyle;
            _assetStyle = st;
            if (_assets != null || AnyRecords())
            {
                RestoreAll("zmiana stylu " + was + " -> " + st);
                if (_assets != null) { try { _assets.Drop(); } catch (Exception e) { Stumble("Release(styl)", e); } _assets = null; }
            }
            _assetsFail = 0;
            _offAt = 0;
            _lastKey = -1;
            Log.Info(P + "styl grafiki ekranow " + was + " -> " + st + " (299).");
        }

        /// <summary>Grafika wspolna (raz; zle pliki - wyglad gry do konca kampanii, log raz).</summary>
        private static ScreenSkinAssets624 Assets()
        {
            if (_assets != null) return _assets;
            if (_assetsFail == 1) return null;
            string why;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            var a = ScreenSkinAssets624.Acquire(_assetStyle, out why);   // 299r3: wspolna z kartami B
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (a == null)
            {
                _assetsFail = 1;
                Log.Info(P + "grafika NIE wczytana - " + why + "; ekrany w wygladzie gry (linia nad paskiem dziala).");
                return null;
            }
            _assets = a;
            _assetsFail = 2;
            Ink624.Apply(a);   // 299: kolory napisow z manifestu stylu (1_parchment = jak dotad)
            Log.Info(P + "grafika wczytana - " + a.Note + ", " + ms.ToString("0") + " ms.");
            return a;
        }

        // ------------------------------------------------------------ wykrycie ekranu

        private static readonly Dictionary<Type, Scr624> _typeCache = new Dictionary<Type, Scr624>();

        private static Scr624 ScreenOf(Type t)
        {
            Scr624 s;
            if (_typeCache.TryGetValue(t, out s)) return s;
            s = Scr624.None;
            for (Type x = t; x != null && s == Scr624.None; x = x.BaseType)
            {
                switch (x.Name)
                {
                    case "GauntletCharacterDeveloperScreen": s = Scr624.Character; break;
                    case "GauntletInventoryScreen": s = Scr624.Inventory; break;
                    case "GauntletPartyScreen": s = Scr624.Party; break;
                    case "GauntletQuestsScreen": s = Scr624.Quests; break;
                    case "GauntletClanScreen": case "NavalGauntletClanScreen": s = Scr624.Clan; break;
                    case "GauntletKingdomScreen": s = Scr624.Kingdom; break;
                    case "GauntletPortScreen": s = Scr624.Port; break;
                    case "GauntletCraftingScreen": s = Scr624.Forge; break;
                }
            }
            _typeCache[t] = s;
            return s;
        }

        /// <summary>Ekran na wierzchu: encyklopedia (warstwa na ekranie, z ktorego ja otwarto) ma pierwszenstwo, potem typ TopScreen po nazwie.</summary>
        private static Scr624 Detect(out ScreenBase top)
        {
            top = ScreenManager.TopScreen;
            if (top == null) return Scr624.None;
            var ms = MapScreen.Instance;
            var em = ms != null ? ms.EncyclopediaScreenManager : null;
            if (em != null && em.IsEncyclopediaOpen) return Scr624.Encyclopedia;
            return ScreenOf(top.GetType());
        }

        // ------------------------------------------------------------ przeglad

        private static void Sweep(Scr624Ctx c, ScreenBase top, bool skin, bool room)
        {
            try
            {
                if (c.Mark == null || !c.Alive(c.Mark) || !c.LayerLive())
                {
                    GauntletLayer layer;
                    var mark = FindMark(c.Screen, top, out layer);
                    if (mark == null)
                    {
                        if (c.HasTree) c.Drop("znacznik drzewa zniknal");   // recenzja 624-baza: zapisy z powrotem, nie tylko Forget
                        return;
                    }
                    if (!ReferenceEquals(mark, c.Mark) || !ReferenceEquals(layer, c.Layer))
                    {
                        if (c.HasTree) c.Drop("nowe drzewo");
                        c.SetTree(top, layer, mark);
                    }
                }
                c.Room = room;
                c.UpdateLine(BottomLine624(c.Ctx));
                ScreenSkinAssets624 a = null;
                if (skin)
                {
                    a = Assets();
                    if (a == null) skin = false;
                }
                if (!skin && c.SkinApplied)
                {
                    // wyglad wylaczony (klucz, zdjecie -off, inny styl paska): wszystko z zapisu, potem sama linia od nowa
                    c.RestoreAll(_photo == 0 ? "zdjecie bez wygladu" : "wyglad Off");
                }
                c.A = a;
                c.Skin = skin;
                c.BeginSweep();
                if (c.IntroDone)
                {
                    ApplyRoomBase(c);
                    CallRoom(c);
                }
                else _acc = Math.Max(_acc, 0.35f);   // uklad po animacji wejscia - nastepny przeglad za ok. 0,15 s
                if (skin)
                {
                    CallApply(c);
                    if (a.Style == StylB299.Style) CloseButtonsB(c);   // 299r1: Done/Cancel w stylu B na ekranach bez wlasnej obslugi
                    if (a.Style == StylB299.Style) c.PlatePass();   // 299 recenzja: jasne napisy na klikalnej skorze B (po ekranie)
                    c.SkinApplied = true;
                }
                c.EndSweep();
            }
            catch (Exception e) { c.Stumble("przeglad", e); }
        }

        private static readonly List<Widget> _closeB = new List<Widget>();

        /// <summary>299r1 (krytyka C1 G1/E12/E24, A1 G3/E1): przyciski zamkniecia ekranow (Standard.TripleDialogCloseButtons / Standard.DialogCloseButtons:
        /// Done, Cancel; ekwipunek, druzyna, zadania, rod, port, encyklopedia) zostawaly w wygladzie gry - oliwkowy/zielony Done, czerwony Cancel.
        /// Styl B: Done/Confirm - btn_wax_green (czarne zelazo w mosieznej obwodce, glowna akcja - jak Done krolestwa i kuzni), napis jasny; nieaktywny -
        /// szary. Cancel i Reset zostaja warstwie globalnej (GlobalSkin299: Cancel - ciemna czerwien lakieru dla calej gry, jeden wyglad w sesji).
        /// Krolestwo, kuznia i postac maja wlasne przyciski.
        /// Tylko wlasne klony pedzli (Own) - Off/zmiana stylu przywraca gre.</summary>
        private static void CloseButtonsB(Scr624Ctx c)
        {
            var a = c.A;
            var root = c.Root;
            if (a == null || root == null) return;
            var close = FindCloseButtons(c, root);
            if (close == null) return;
            if (KitBar624(c, close)) return;       // 299r4 (R3-64): jeden komponent pasa akcji (ScreenSkin624.Kit.cs) - wyglad i polozenie
            if (ActionBarB(c, a, close)) return;   // 299r3 (R2-62): jeden pas akcji dla wszystkich ekranow 624 (zapas bez grafiki kit_*)
            if (c.Screen == Scr624.Kingdom || c.Screen == Scr624.Forge || c.Screen == Scr624.Character) return;
            var iron = a.Get("btn_wax_green");
            if (iron == null) return;
            _closeB.Clear();
            var all = c.All(close);
            for (int i = 0; i < all.Count; i++) _closeB.Add(all[i]);
            for (int i = 0; i < _closeB.Count; i++)
            {
                var bw = _closeB[i] as ButtonWidget;
                if (bw == null) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == null) continue;
                bool done = bn.EndsWith("DoneButton", StringComparison.Ordinal) || bn.EndsWith("ConfirmButton", StringComparison.Ordinal);
                if (!done) continue;
                var b = c.Own(bw);
                if (b == null) continue;
                KdPlate(b, iron, iron, iron, iron, iron, null);
                KdGreyDisabled(b);
                c.LeatherPass(bw, null);   // napis jasny na zelazie (gdyby ekran dal atrament)
                DoneSealB(c, bw, i);
            }
            _closeB.Clear();
        }

        // ------------------------------------------------------------ 299r3 (kryt-r2 R2-62): JEDEN PAS AKCJI ekranow 624

        private static readonly List<Widget> _barB = new List<Widget>();

        /// <summary>299r3 (R2-62): przyciski zamkniecia KAZDEGO ekranu 624 (Postac, Druzyna, Ekwipunek, Port, Zadania, Krolestwo, Rod, Kuznia, Encyklopedia -
        /// Standard.DialogCloseButtons / TripleDialogCloseButtons) w jednym wygladzie B, po wlasnej obsludze ekranu (nadpisuje ja): Done/Confirm - mosiezna
        /// tabliczka z ciemnym grawerem (btn_b_main), Cancel - bordowa skora w mosieznej obwodce z jasnym napisem (btn_b_cancel), Reset - kuty medalion
        /// (medallion_reset); wylaczony - przygaszona skora. Bez pieczeci przyklejonej do napisu (dawne done_seal zdjete). Dol pasa min. 16 j. nad krawedzia
        /// ekranu (CloseLiftB), gdy rodzic siega dolu ekranu. false - brak grafiki r3 (zostaje stary wyglad 299r2).</summary>
        private static bool ActionBarB(Scr624Ctx c, ScreenSkinAssets624 a, Widget close)
        {
            Sprite mainN = a.Get("btn_b_main_normal"), canN = a.Get("btn_b_cancel_normal");
            if (mainN == null || canN == null) return false;
            Sprite mainH = a.Get("btn_b_main_hover"), mainP = a.Get("btn_b_main_pressed");
            Sprite canH = a.Get("btn_b_cancel_hover"), canP = a.Get("btn_b_cancel_pressed");
            Sprite dis = a.Get("btn_parch_disabled"), med = a.Get("medallion_reset");
            _barB.Clear();
            var all = c.All(close);
            for (int i = 0; i < all.Count; i++) _barB.Add(all[i]);
            for (int i = 0; i < _barB.Count; i++)
            {
                var bw = _barB[i] as ButtonWidget;
                if (bw == null) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw)) ?? "";
                string id = bw.Id ?? "";
                bool done = bn.EndsWith("DoneButton", StringComparison.Ordinal) || bn.EndsWith("ConfirmButton", StringComparison.Ordinal) || id == "ConfirmButton" || id == "DoneButton";
                bool cancel = !done && (bn.EndsWith("CancelButton", StringComparison.Ordinal) || id == "CancelButton");
                bool reset = !done && !cancel && (bn.IndexOf("Reset", StringComparison.Ordinal) >= 0 || id == "ResetButton");
                if (!done && !cancel && !reset) continue;
                var b = c.Own(bw);
                if (b == null) continue;
                if (done) BarPlate(b, mainN, mainH, mainP, dis);
                else if (cancel) BarPlate(b, canN, canH, canP, dis);
                else if (med != null) BarPlate(b, med, med, med, med);
                for (int k = 0; k < bw.ChildCount; k++)
                {
                    var tw = bw.GetChild(k) as BrushWidget;
                    if (tw == null || !(tw is TextWidget || tw is RichTextWidget)) continue;
                    var tb = c.Own(tw);
                    if (tb == null) continue;
                    Scr624Ctx.Ink(tb, done ? Ink624.Text : Ink624.Light);   // grawer na mosiadzu / jasny napis na skorze
                }
                c.RemoveBg("done_seal" + i);   // 299r2 - pieczec przy Done (R2-62: bez pieczeci przyklejonej do tekstu)
            }
            _barB.Clear();
            // recenzja pkt 4: Postac B sama ustawia polozenie przyciskow (Done w pasku mapy, ChBButtons) - bez drugiego zapisu marginesu co przeglad
            if (c.Screen != Scr624.Character && c.ParentAtBottom(close) && c.Orig(close, F624.MB) < CloseLiftB) c.Put(close, F624.MB, Math.Max(close.MarginBottom, CloseLiftB));
            return true;
        }

        /// <summary>Plakietka pasa akcji: warstwa "Default" z obrazkiem wedlug stanu, inne warstwy gry ukryte (jak plakietki krolestwa); tylko WLASNY klon.</summary>
        private static void BarPlate(Brush b, Sprite n, Sprite h, Sprite p, Sprite dis)
        {
            if (b == null || n == null) return;
            foreach (var l in b.Layers) BarLayer(l, l != null && l.Name == "Default", n);
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                Sprite s = n;
                switch (st.Name)
                {
                    case "Hovered": s = h ?? n; break;
                    case "Pressed": s = p ?? n; break;
                    case "Selected": s = h ?? n; break;
                    case "Disabled": s = dis ?? n; break;
                }
                foreach (var l in st.GetLayers()) BarLayer(l, l != null && l.Name == "Default", s);
            }
            Scr624Ctx.ZeroOffsets(b);
        }

        private static void BarLayer(IBrushLayerData l, bool keep, Sprite s)
        {
            if (l == null) return;
            if (!keep)
            {
                if (!l.IsHidden) l.IsHidden = true;
                if (l.AlphaFactor != 0f) l.AlphaFactor = 0f;
                return;
            }
            if (!ReferenceEquals(l.Sprite, s)) l.Sprite = s;
            if (l.IsHidden) l.IsHidden = false;
            if (l.AlphaFactor != 1f) l.AlphaFactor = 1f;
            if (l.ColorFactor != 1f) l.ColorFactor = 1f;
            if (l.SaturationFactor != 0f) l.SaturationFactor = 0f;
            if (l.ValueFactor != 0f) l.ValueFactor = 0f;
            if (l.HueFactor != 0f) l.HueFactor = 0f;
            if (l.Color != TaleWorlds.Library.Color.White) l.Color = TaleWorlds.Library.Color.White;
        }

        // ------------------------------------------------------------ 299r3 (R2-62): pasek mapy schowany na pelnych ekranach 624 w stylu B

        private static Widget _barRoot;
        /// <summary>Recenzja 299r3 pkt 1: chowanie paska wylaczone - makieta-B-krolestwo ma dolny pasek z nawigacja (przelaczanie ekranow myszka);
        /// pasek 6 z marginesem 16 j. robi warstwa paska (MapBarSkin623, zespol glob-uklad). Kod zostaje jako zapas (true = pasek schowany).</summary>
        private const bool BarHideB = false;
        private static bool _barHidden, _barHideLogged;
        private static System.Reflection.FieldInfo _fGlobal624;
        private static bool _globalTried624;

        /// <summary>299r3 (R2-62: pod ekranami pelnymi widac dolna nawigacje 623 ucieta przy x=0 i stary pasek liczb): na ekranach 624 w stylu B warstwa
        /// paska mapy gry (GauntletMapBarGlobalLayer - nawigacja, zegar, panel liczb) schowana (korzen IsVisible), po zejsciu z ekranu / Off / koncu gry -
        /// z powrotem. Ekrany przelacza sie klawiszami (I, C, P, L, K, J, N) jak dotad. Wylacznik: wyglad ekranow 624 Off albo styl paska inny niz B.</summary>
        private static void BarHide624(bool hide)
        {
            try
            {
                if (!hide)
                {
                    if (_barHidden && _barRoot != null && !_barRoot.IsVisible) _barRoot.IsVisible = true;
                    _barHidden = false;
                    return;
                }
                var r = BarRoot624();
                if (r == null) return;
                if (!ReferenceEquals(r, _barRoot))
                {
                    if (_barHidden && _barRoot != null && !_barRoot.IsVisible) _barRoot.IsVisible = true;
                    _barRoot = r;
                }
                if (r.IsVisible) r.IsVisible = false;
                _barHidden = true;
                if (!_barHideLogged) { _barHideLogged = true; Log.Info(P + "299r3: pelny ekran w stylu B - pasek mapy gry schowany (nawigacja, zegar, liczby), wraca po zejsciu z ekranu."); }
            }
            catch (Exception e) { Stumble("BarHide624", e); }
        }

        private static Widget BarRoot624()
        {
            if (!_globalTried624)
            {
                _globalTried624 = true;
                _fGlobal624 = typeof(ScreenManager).GetField("_globalLayers", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            }
            if (_fGlobal624 == null) return null;
            var list = _fGlobal624.GetValue(null) as System.Collections.IEnumerable;
            if (list == null) return null;
            foreach (var o in list)
            {
                var gl = o as GlobalLayer;
                if (gl == null) continue;
                bool bar = false;
                for (var t = gl.GetType(); t != null && !bar; t = t.BaseType) bar = t.Name == "GauntletMapBarGlobalLayer";
                if (!bar) continue;
                var layer = gl.Layer as GauntletLayer;
                return layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
            }
            return null;
        }

        internal const float CloseLiftB = 16f;   // 299r1: Done B min. 16 j. nad dolna krawedzia ekranu (gra: przycisk dotyka krawedzi, na zdjeciu uciety)
        private const float DoneSealSize = 40f;  // pieczec woskowa przy glownej akcji (seal_round 48 j. w grafice, 96 px - ostra w 4K przy skali 2)

        /// <summary>299r1 (recenzja pkt 5, makiety B): glowna akcja ma pieczec woskowa - seal_round jako NASZE dziecko przycisku Done (pod napisem,
        /// nad plyta pedzla), 40 j., przy lewej krawedzi, w osi napisu (napis gry ma PositionYOffset 13 - sprite gry ma ozdobe u gory). Bez myszy.</summary>
        private static void DoneSealB(Scr624Ctx c, ButtonWidget bw, int idx)
        {
            var seal = c.InsertBg(bw, "done_seal" + idx, "seal_round", 0f, 0f, 0f, 0f, 1f, 0);
            if (seal == null) return;
            if (seal.WidthSizePolicy != SizePolicy.Fixed) seal.WidthSizePolicy = SizePolicy.Fixed;
            if (seal.HeightSizePolicy != SizePolicy.Fixed) seal.HeightSizePolicy = SizePolicy.Fixed;
            if (seal.SuggestedWidth != DoneSealSize) seal.SuggestedWidth = DoneSealSize;
            if (seal.SuggestedHeight != DoneSealSize) seal.SuggestedHeight = DoneSealSize;
            if (seal.VerticalAlignment != VerticalAlignment.Center) seal.VerticalAlignment = VerticalAlignment.Center;
            float py = 0f;
            TextWidget tw = null;
            for (int i = 0; i < bw.ChildCount; i++) { var t = bw.GetChild(i) as TextWidget; if (t != null) { tw = t; py = t.PositionYOffset; break; } }
            if (seal.PositionYOffset != py) seal.PositionYOffset = py;
            // 299r2 (kryt-r1 E17, zdjecia ekran624-druzyna/-port, bk-rod: pieczec przy LEWEJ krawedzi Done wchodzila pod medalion reset i na rame):
            // pieczec tuz PRZED napisem - od srodka przycisku o pol szacowanej szerokosci napisu + 8 j. odstepu + pol pieczeci; przycisk za waski
            // (pieczec wyszlaby poza lewy brzeg minus 8 j.) - pieczec schowana, sam napis.
            float half = DoneTextHalfW(tw);
            float bwU = Geom624.Ok ? Geom624.SizeX(bw) * c.K : 0f;
            // 299r2 (recenzja pkt 5): szerokosc z pisma pedzla + przesuniecie napisu gry (PositionXOffset, rozne marginesy boczne)
            float tdx = tw != null ? tw.PositionXOffset + (tw.MarginLeft - tw.MarginRight) / 2f : 0f;
            float off = tdx - (half + 8f + DoneSealSize / 2f);
            bool fits = bwU < 1f || bwU / 2f + off - DoneSealSize / 2f >= 8f;
            if (seal.HorizontalAlignment != HorizontalAlignment.Center) seal.HorizontalAlignment = HorizontalAlignment.Center;
            if (seal.MarginLeft != 0f) seal.MarginLeft = 0f;
            if (seal.PositionXOffset != off) seal.PositionXOffset = off;
            if (seal.IsVisible != fits) seal.IsVisible = fits;
        }

        /// <summary>299r2 (kryt-r1 E17/E4): tabliczka tytulu. Styl B - "band_title" (mosiadz z grawerem, BEZ pieczeci): kartusz "cartouche" ma dwie
        /// pieczecie woskowe na koncach i sciskal napis ("Dismiss", "Przemyslaw's Party", nazwa krolestwa 2-4 j. od pieczeci, dluzsze nazwy pod
        /// pieczeciami). Jedyna pieczec zostaje przy Done (glowna akcja). Inne style - kartusz jak dotad.</summary>
        internal static string CartArt624(Scr624Ctx c)
        {
            return c != null && c.A != null && c.A.Style == StylB299.Style && c.A.Get("band_title") != null ? "band_title" : "cartouche";
        }

        internal const float PlateH624 = 56f;   // 299r2 (recenzja pkt 1): wysokosc tabliczki band_title w j. (atlas 112 px = 2x) - jak ClanPlateH

        /// <summary>299r2 (recenzja pkt 1): tabliczka band_title wstawiona w stare pole kartusza (InsertBg/InsertBgSibling, rozciagniete) brala
        /// wysokosc pola (lenna ok. 68 j. = 21% rozciagniecia, miekki grawer w 4K). Tu 3 wycinki dostaja stala wysokosc 56 j. wysrodkowana w polu
        /// (pole wysrodkowane na napisie, dy - przesuniecie srodka w j.); gdy pole jest wezsze niz oba konce grafiki + 8 j., konce wychodza na zewnatrz po rowno (bez nakladania).
        /// Inna grafika (kartusz w innych stylach) - bez zmian. Wolane co przeglad - wartosci nadpisywane tylko przy roznicy.</summary>
        internal static void PlateFix624(Scr624Ctx c, Widget box, string art, float dy = 0f)
        {
            if (c == null || c.A == null || box == null || art != "band_title" || box.ChildCount != 3) return;
            float l, r;
            if (c.A.Three(art, out l, out r) == null) return;
            float d = 0f;
            if (Geom624.Ok)
            {
                float bw = Geom624.SizeX(box) * c.K;
                if (bw >= 1f && bw < l + r + 8f) d = (float)Math.Ceiling((l + r + 8f - bw) / 2f);
            }
            for (int i = 0; i < 3; i++)
            {
                var p = box.GetChild(i);
                if (p == null) return;
                if (p.HeightSizePolicy != SizePolicy.Fixed) p.HeightSizePolicy = SizePolicy.Fixed;
                if (p.SuggestedHeight != PlateH624) p.SuggestedHeight = PlateH624;
                if (p.VerticalAlignment != VerticalAlignment.Center) p.VerticalAlignment = VerticalAlignment.Center;
                if (p.MarginTop != 0f) p.MarginTop = 0f;
                if (p.MarginBottom != 0f) p.MarginBottom = 0f;
                if (p.PositionYOffset != dy) p.PositionYOffset = dy;   // dy - srodek tabliczki wzgledem srodka pola (np. na imieniu, nie na calym bloku)
                float ml = i == 0 ? -d : i == 1 ? l - d : 0f, mr = i == 2 ? -d : i == 1 ? r - d : 0f;
                if (p.MarginLeft != ml) p.MarginLeft = ml;
                if (p.MarginRight != mr) p.MarginRight = mr;
            }
        }

        /// <summary>299r2: pol szerokosci napisu przycisku w j.</summary>
        private static float DoneTextHalfW(TextWidget t)
        {
            if (t == null || string.IsNullOrEmpty(t.Text)) return 30f;
            return TextUnitsW624(t, t.Text) / 2f;
        }

        /// <summary>299r2 (recenzja pkt 5-6): szerokosc napisu w j. z pisma pedzla (jak Text.GetPreferredSize gry: suma XAdvance + 0,5 na znak
        /// x FontSize / Font.Size - pismo ROT, wersaliki GoT); bez pisma w pedzlu - szacunek (wersaliki i cyfry 0,68, reszta 0,5 rozmiaru).
        /// Znaczniki &lt;...&gt; pomijane.</summary>
        internal static float TextUnitsW624(BrushWidget t, string s)
        {
            if (t == null || string.IsNullOrEmpty(s)) return 0f;
            var br = t.ReadOnlyBrush;
            float fs = br != null && br.FontSize > 0 ? br.FontSize : 24f;
            TaleWorlds.TwoDimension.Font f = null;
            try { f = br != null ? br.Font : null; } catch { f = null; }
            bool real = f != null && f.Size > 0 && f.Characters != null && f.Characters.Count > 0;
            float w = 0f;
            bool tag = false;
            for (int j = 0; j < s.Length; j++)
            {
                char ch = s[j];
                if (ch == '<') { tag = true; continue; }
                if (ch == '>') { tag = false; continue; }
                if (tag) continue;
                if (real)
                {
                    TaleWorlds.TwoDimension.BitmapFontCharacter fc;
                    if (!f.Characters.TryGetValue(ch, out fc) && !f.Characters.TryGetValue(0, out fc)) fc.XAdvance = f.Size / 2;
                    w += (fc.XAdvance + 0.5f) * fs / f.Size;
                }
                else w += (char.IsUpper(ch) || char.IsDigit(ch) ? 0.68f : 0.5f) * fs;
            }
            return w;
        }

        /// <summary>299r1 (recenzja pkt 5): styl B - przyciski zamkniecia lezace poziomo miedzy paskami (lewa nawigacja, prawy panel liczb) stoja
        /// w miejscu gry (srodek dolu) CloseLiftB j. nad krawedzia ekranu. Bez stylu B / poza paskami - false (wywolujacy robi jak dotad).</summary>
        internal static bool CloseLowB(Scr624Ctx c, Widget close)
        {
            if (close == null || !c.Skin || c.A == null || c.A.Style != StylB299.Style) return false;
            float l, r;
            if (!ClanCloseBetweenBars(c, close, out l, out r)) return false;
            c.Put(close, F624.MB, c.Orig(close, F624.MB) + CloseLiftB);
            c.Unwatch624(close);
            return true;
        }

        // znaczniki drzewa ekranu: Id, typ widzetu albo pedzel gry (bez polegania na nazwach prywatnych pol ekranu)
        private static readonly string[][] MarkIds =
        {
            null,
            new[] { "PerkSelectionBarWidget", "SkillPropertiesList" },   // postac
            new[] { "MainLayout" },                                     // ekwipunek (z typem InventoryScreenWidget)
            new[] { "PartyScreen" },
            new[] { "QuestsScreenWidget" },
            null,                                                       // encyklopedia - pedzel Encyclopedia.Frame
            new[] { "ClanScreenWidget" },
            new[] { "KingdomNamePanel" },
            null,                                                       // port - typ PortScreenWidget
            null,                                                       // kuznia - typ CraftingScreenWidget
        };

        private static readonly string[] MarkTypes = { null, null, "InventoryScreenWidget", null, null, null, null, "KingdomTabControlListPanel", "PortScreenWidget", "CraftingScreenWidget" };

        private static Widget FindMark(Scr624 s, ScreenBase screen, out GauntletLayer layer)
        {
            layer = null;
            if (screen == null) return null;
            var layers = screen.Layers;
            if (layers == null) return null;
            for (int i = layers.Count - 1; i >= 0; i--)
            {
                var gl = layers[i] as GauntletLayer;
                var ctx = gl != null ? gl.UIContext : null;
                var root = ctx != null ? ctx.Root : null;
                if (root == null || root.ChildCount == 0) continue;
                var m = MarkIn(s, root);
                if (m != null) { layer = gl; return m; }
            }
            return null;
        }

        private static readonly List<Widget> _walk = new List<Widget>();

        private static Widget MarkIn(Scr624 s, Widget root)
        {
            var ids = MarkIds[(int)s];
            if (ids != null)
                for (int i = 0; i < ids.Length; i++)
                {
                    var w = root.FindChild(ids[i], true);
                    if (w != null) return w;
                }
            string tn = MarkTypes[(int)s];
            bool enc = s == Scr624.Encyclopedia;
            if (tn == null && !enc) return null;
            _walk.Clear();
            _walk.Add(root);
            for (int i = 0; i < _walk.Count && i < 6000; i++)
            {
                var w = _walk[i];
                if (tn != null && Scr624Ctx.IsType(w.GetType(), tn)) return w;
                if (enc)
                {
                    var bw = w as BrushWidget;
                    if (bw != null && Scr624Ctx.BaseName(bw.ReadOnlyBrush) == "Encyclopedia.Frame") return w;
                }
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null) _walk.Add(ch); }
            }
            _walk.Clear();
            return null;
        }

        // ------------------------------------------------------------ autotest i log

        /// <summary>Linia do logu zdjecia: ekran, klucze, styl paska, ozdobniki, linia, zmiany, kolizje.</summary>
        internal static string PhotoNote()
        {
            var c = Ctx(_active);
            string scr = Names[(int)_active];
            return "ekran " + scr + ", wyglad " + (c != null && c.SkinApplied ? "w stylu" : "gry") + " (klucz " + (SkinOn(_active) ? "TAK" : "NIE")
                   + ", linia " + (RoomOn(_active) ? "TAK" : "NIE") + "), styl paska " + MapBarSkin623.Wanted + ", ozdobniki " + MapBarSkin623.WantedOrn(MapBarSkin623.Wanted)
                   + (c != null ? ", " + c.Summary() : ", brak drzewa");
        }
    }
}
