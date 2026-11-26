using System;
using Helpers;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>
    /// 624 - ZDJECIA EKRANOW GRY (ScreenSkin624) pod ta sama flaga co reszta (CrashScribe\armoury-raport618.flag, autotest LogGate 1/2), etapy 210-229
    /// (195-199 menu Esc, 200-209 menu osad). Po zdjeciach 623p (etap 99 -&gt; lancuch w StewardReport618.cs) petla po ekranach w kolejnosci Scr624
    /// (postac, ekwipunek, druzyna, zadania, encyklopedia, rod, krolestwo, port, kuznia). Dla kazdego ekranu:
    ///  210 otwarcie (ScrOpen&lt;Ekran&gt;624 z pliku ekranu, a gdy go nie ma - otwarcie bazy: stan gry / helper; port i kuznia tylko z pliku ekranu) albo POMINIETE;
    ///  211 czekanie (do 8 s) na drzewo, styl i wyrenderowanie (Steady623: 5 spokojnych klatek od ostatniej zmiany) -&gt; raport618-ekran624-&lt;ekran&gt;,
    ///      linie CheckClear (KOLIZJA / czysto); wyglad chwilowo Off (PhotoSkin(0), klucze MCM nietkniete - linia zostaje);
    ///  212 po 1,2 s i wyrenderowaniu -&gt; raport618-ekran624-&lt;ekran&gt;-off (wyglad gry z nasza linia), wyglad z powrotem;
    ///  213/214 dodatkowe zdjecia ekranu (ScrExtra&lt;Ekran&gt;624: krok, nazwa zdjecia, czekanie) -&gt; raport618-ekran624-&lt;ekran&gt;-&lt;nazwa&gt;;
    ///  215 zamkniecie (ScrClose&lt;Ekran&gt;624 albo baza: CloseScreen ekwipunku/druzyny, CloseEncyclopedia, PopState), 216 kontrola: na wierzchu mapa, inaczej PopState.
    /// Brak pliku ekranu w paczce - otwarcie bazy i zdjecia samej linii (wyglad gry), przy porcie i kuzni "POMINIETE (brak w tej paczce)".
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _scrShots624, _scrRun624, _scrOk624;
        private static int _scrIdx624, _scrStep624, _scrWait624, _scrPop624, _scrShotsDone624, _scrSkipped624;
        private static string _scrShot624;
        private static Func<bool> _scrReady624;   // 299r3: warunek zdjecia dodatku (ustawia ScrExtra<Ekran>624; null - czas i klatki)
        private static bool _scrTips624;          // 299r3: zdjecie dymka (perk, port-dymek) - bramka bez gaszenia dymka i ruszania kursora
        private static readonly Steady623 _scrDrawn624 = new Steady623();
        private const string ScrDefault624 = "\u0001";
        private const string ScrNotInPack624 = "brak w tej paczce";

        // ------------------------------------------------------------ punkty wpiecia ekranow (StewardReport618.Scr624<Ekran>.cs)
        // ScrOpen: why = null - otwarte; why = powod - POMINIETE; bez zmiany (ScrDefault624) - otwarcie bazy.
        // ScrExtra: step 0,1,... - akcja kroku (zakladka, przewiniecie, popup), shot = nazwa zdjecia (null - koniec), wait - sekundy do zdjecia.
        // ScrClose: done = true - ekran zamkniety przez plik ekranu; inaczej zamkniecie bazy.
        static partial void ScrOpenCharacter624(ref string why);
        static partial void ScrOpenInventory624(ref string why);
        static partial void ScrOpenParty624(ref string why);
        static partial void ScrOpenQuests624(ref string why);
        static partial void ScrOpenEncyclopedia624(ref string why);
        static partial void ScrOpenClan624(ref string why);
        static partial void ScrOpenKingdom624(ref string why);
        static partial void ScrOpenPort624(ref string why);
        static partial void ScrOpenForge624(ref string why);

        static partial void ScrExtraCharacter624(int step, ref string shot, ref float wait);
        static partial void ScrExtraInventory624(int step, ref string shot, ref float wait);
        static partial void ScrExtraParty624(int step, ref string shot, ref float wait);
        static partial void ScrExtraQuests624(int step, ref string shot, ref float wait);
        static partial void ScrExtraEncyclopedia624(int step, ref string shot, ref float wait);
        static partial void ScrExtraClan624(int step, ref string shot, ref float wait);
        static partial void ScrExtraKingdom624(int step, ref string shot, ref float wait);
        static partial void ScrExtraPort624(int step, ref string shot, ref float wait);
        static partial void ScrExtraForge624(int step, ref string shot, ref float wait);

        static partial void ScrCloseCharacter624(ref bool done);
        static partial void ScrCloseInventory624(ref bool done);
        static partial void ScrCloseParty624(ref bool done);
        static partial void ScrCloseQuests624(ref bool done);
        static partial void ScrCloseEncyclopedia624(ref bool done);
        static partial void ScrCloseClan624(ref bool done);
        static partial void ScrCloseKingdom624(ref bool done);
        static partial void ScrClosePort624(ref bool done);
        static partial void ScrCloseForge624(ref bool done);

        private static void ScrOpen624(Scr624 s, ref string why)
        {
            switch (s)
            {
                case Scr624.Character: ScrOpenCharacter624(ref why); break;
                case Scr624.Inventory: ScrOpenInventory624(ref why); break;
                case Scr624.Party: ScrOpenParty624(ref why); break;
                case Scr624.Quests: ScrOpenQuests624(ref why); break;
                case Scr624.Encyclopedia: ScrOpenEncyclopedia624(ref why); break;
                case Scr624.Clan: ScrOpenClan624(ref why); break;
                case Scr624.Kingdom: ScrOpenKingdom624(ref why); break;
                case Scr624.Port: ScrOpenPort624(ref why); break;
                case Scr624.Forge: ScrOpenForge624(ref why); break;
            }
        }

        private static void ScrExtra624(Scr624 s, int step, ref string shot, ref float wait)
        {
            switch (s)
            {
                case Scr624.Character: ScrExtraCharacter624(step, ref shot, ref wait); break;
                case Scr624.Inventory: ScrExtraInventory624(step, ref shot, ref wait); break;
                case Scr624.Party: ScrExtraParty624(step, ref shot, ref wait); break;
                case Scr624.Quests: ScrExtraQuests624(step, ref shot, ref wait); break;
                case Scr624.Encyclopedia: ScrExtraEncyclopedia624(step, ref shot, ref wait); break;
                case Scr624.Clan: ScrExtraClan624(step, ref shot, ref wait); break;
                case Scr624.Kingdom: ScrExtraKingdom624(step, ref shot, ref wait); break;
                case Scr624.Port: ScrExtraPort624(step, ref shot, ref wait); break;
                case Scr624.Forge: ScrExtraForge624(step, ref shot, ref wait); break;
            }
        }

        private static void ScrClose624(Scr624 s, ref bool done)
        {
            switch (s)
            {
                case Scr624.Character: ScrCloseCharacter624(ref done); break;
                case Scr624.Inventory: ScrCloseInventory624(ref done); break;
                case Scr624.Party: ScrCloseParty624(ref done); break;
                case Scr624.Quests: ScrCloseQuests624(ref done); break;
                case Scr624.Encyclopedia: ScrCloseEncyclopedia624(ref done); break;
                case Scr624.Clan: ScrCloseClan624(ref done); break;
                case Scr624.Kingdom: ScrCloseKingdom624(ref done); break;
                case Scr624.Port: ScrClosePort624(ref done); break;
                case Scr624.Forge: ScrCloseForge624(ref done); break;
            }
        }

        /// <summary>Otwarcie bazy (plik ekranu go nie zmienil). null - otwarte, inaczej powod pominiecia.</summary>
        private static string ScrOpenDefault624(Scr624 s)
        {
            var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
            if (gsm == null) return "brak GameStateManager";
            switch (s)
            {
                case Scr624.Character: gsm.PushState(gsm.CreateState<CharacterDeveloperState>()); return null;
                case Scr624.Inventory: InventoryScreenHelper.OpenScreenAsInventory(); return null;
                case Scr624.Party: PartyScreenHelper.OpenScreenAsNormal(); return null;
                case Scr624.Quests: gsm.PushState(gsm.CreateState<QuestsState>()); return null;
                case Scr624.Encyclopedia:
                    if (Hero.MainHero == null || Campaign.Current.EncyclopediaManager == null) return "brak bohatera albo encyklopedii";
                    Campaign.Current.EncyclopediaManager.GoToLink(Hero.MainHero.EncyclopediaLink);
                    return null;
                case Scr624.Clan: gsm.PushState(gsm.CreateState<ClanState>()); return null;
                case Scr624.Kingdom:
                    if (Clan.PlayerClan == null || Clan.PlayerClan.Kingdom == null) return "gracz bez krolestwa";
                    gsm.PushState(gsm.CreateState<KingdomState>());
                    return null;
            }
            return ScrNotInPack624;   // port (stan NavalDLC) i kuznia (miasto) - otwarcie tylko w pliku ekranu
        }

        private static void ScrCloseDefault624(Scr624 s)
        {
            var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
            if (s == Scr624.Encyclopedia)
            {
                var ms = MapScreen.Instance;
                var em = ms != null ? ms.EncyclopediaScreenManager : null;
                if (em != null && em.IsEncyclopediaOpen) em.CloseEncyclopedia();
                return;
            }
            if (gsm == null || gsm.ActiveState is MapState) return;
            if (s == Scr624.Inventory && gsm.ActiveState is InventoryState) { InventoryScreenHelper.CloseScreen(true); return; }
            if (s == Scr624.Party && gsm.ActiveState is PartyState) { PartyScreenHelper.CloseScreen(false, true); return; }
            gsm.PopState();
        }

        internal static void ScrGameEnd624()
        {
            if (_scrRun624) ScreenSkin624.PhotoSkin(-1);
            _scrShots624 = false; _scrRun624 = false; _scrOk624 = false;
            _scrIdx624 = 0; _scrStep624 = 0; _scrWait624 = 0; _scrPop624 = 0; _scrShotsDone624 = 0; _scrSkipped624 = 0; _scrShot624 = null;
            _scrDrawn624.Reset();
        }

        /// <summary>Z ScreenSkin624.AppTick co klatke: stan ekranu do zdjecia (Steady623 - zdjecie dopiero po wyrenderowaniu). Bez biegu zdjec - jedno porownanie.</summary>
        internal static void ScrPhotoTick624(Scr624 s, Scr624Ctx c)
        {
            if (!_scrRun624) return;
            string key = (int)s + "|" + (c != null && c.SkinApplied ? "S" : "G") + "|" + (c != null && c.HasTree ? "T" : "-") + "|" + _scrStep624 + "|" + (c != null ? c.ChangesTotal : 0);
            _scrOk624 = _scrDrawn624.Drawn(key);
        }

        private static void ScrShotStep624()
        {
            var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
            var s = (Scr624)Math.Max(0, Math.Min(ScreenSkin624.Count - 1, _scrIdx624));
            string nm = ScreenSkin624.Names[(int)s];
            var c = ScreenSkin624.Ctx(s);
            switch (_shotStage)
            {
                case 210:
                    {
                        if (_scrIdx624 >= ScreenSkin624.Count - 1)
                        {
                            Log.Info(P + "zdjecia ekranow gry (624): zdjec " + _scrShotsDone624 + ", ekranow pominietych " + _scrSkipped624
                                     + " (CrashScribe\\zdjecia\\raport618: raport618-ekran624-<ekran>, -<ekran>-off i dodatkowe ekranow).");
                            _scrRun624 = false;
                            ScreenSkin624.PhotoSkin(-1);
                            PartyExtraBack624("koniec ekranow 624");
                            // 299r3 (R2-73): zestaw bojowy zostaje na widoki 299 (druzyna, ekwipunek, BK postac); bez nich - z powrotem teraz
                            if (_v299Shots || !Want299("kampania299")) Kit299Back("koniec ekranow 624");
                            _shotStage = 99; _shotAt = _shotClock + 1.0f;
                            return;
                        }
                        if (gsm == null || !(gsm.ActiveState is MapState))
                        {
                            if (++_scrPop624 <= 4 && gsm != null && gsm.ActiveState != null) { Log.Info(P + "ekrany 624: na wierzchu nie mapa (" + gsm.ActiveState.GetType().Name + ") - PopState."); gsm.PopState(); }
                            if (_scrPop624 > 6) { Log.Info(P + "zdjecia ekranow 624 przerwane - mapa nie wraca na wierzch."); _scrRun624 = false; ScreenSkin624.PhotoSkin(-1); _shotStage = 99; }
                            _shotAt = _shotClock + 1.0f;
                            return;
                        }
                        _scrPop624 = 0;
                        PartyExtraBack624("ekran druzyny zamkniety");   // 299r3: oddzialy dolozone na zdjecie listy - zdjete po zamknieciu ekranu
                        _scrIdx624++;
                        s = (Scr624)_scrIdx624;
                        nm = ScreenSkin624.Names[_scrIdx624];
                        _scrRun624 = true;
                        _scrStep624 = 0;
                        _scrWait624 = 0;
                        _scrDrawn624.Reset();
                        string why = ScrDefault624;
                        MouseAway299(); ClearMsgs299();   // 299r1 recenzja (7): kursor w rogu (dymki), czyste komunikaty przed otwarciem ekranu
                        ScrOpen624(s, ref why);
                        if (why == ScrDefault624) why = ScrOpenDefault624(s);
                        if (why != null)
                        {
                            _scrSkipped624++;
                            Log.Info(P + "zdjecia ekranu " + nm + " (624) POMINIETE (" + why + ").");
                            _shotAt = _shotClock + 0.5f;
                            return;
                        }
                        ScreenSkin624.PhotoSkin(1);   // wyglad w stylu na zdjeciu (klucze MCM nietkniete; bez stylu 1 paska - wyglad gry)
                        _shotStage = 211; _shotAt = _shotClock + 1.0f;
                        return;
                    }
                case 211:
                    {
                        bool skinWanted = ScreenSkin624.SkinOn(s);
                        bool ready = ScreenSkin624.Active == s && c != null && c.HasTree && c.IntroDone && (c.SkinApplied || !skinWanted) && _scrOk624;
                        if (!ready)
                        {
                            if (++_scrWait624 < 32) { _shotAt = _shotClock + 0.25f; return; }
                            _scrSkipped624++;
                            Log.Info(P + "zdjecia ekranu " + nm + " (624) POMINIETE: ekran nie stanal w 8 s (na wierzchu " + ScreenSkin624.Names[(int)ScreenSkin624.Active]
                                     + ", drzewo " + (c != null && c.HasTree ? "TAK" : "NIE") + ", styl " + (c != null && c.SkinApplied ? "TAK" : "NIE") + ").");
                            _shotStage = 215; _shotAt = _shotClock + 0.25f;
                            return;
                        }
                        if (!Prime299("s|" + nm)) { _shotAt = _shotClock + 0.1f; return; }   // 299r3 (R2-70): czysta klatka - logi, zwoje, dymki, kursor, portrety
                        Log.Info(P + "zdjecie ekranu 624 (" + ScreenSkin624.PhotoNote() + ")" + _scrDrawn624.Note + ": " + Shot("ekran624-" + nm) + ".");
                        _scrShotsDone624++;
                        int bad = c.CheckAll(true);
                        Log.Info(P + "ekran " + nm + " (624): kolizje z linia " + bad + ".");
                        ScreenSkin624.PhotoSkin(0);   // wyglad gry z nasza linia - do porownania
                        _scrDrawn624.Reset();
                        _scrWait624 = 0;
                        _shotStage = 212; _shotAt = _shotClock + 1.2f;
                        return;
                    }
                case 212:
                    {
                        bool ready = ScreenSkin624.Active == s && c != null && c.HasTree && !c.SkinApplied && _scrOk624;
                        if (!ready && ++_scrWait624 < 32) { _shotAt = _shotClock + 0.25f; return; }
                        if (ready && !Prime299("so|" + nm)) { _shotAt = _shotClock + 0.1f; return; }
                        if (ready)
                        {
                            Log.Info(P + "zdjecie ekranu 624 BEZ wygladu (" + ScreenSkin624.PhotoNote() + ")" + _scrDrawn624.Note + ": " + Shot("ekran624-" + nm + "-off") + ".");
                            _scrShotsDone624++;
                        }
                        else Log.Info(P + "ekran " + nm + " (624): wyglad nie zszedl albo nie narysowany w 8 s - bez zdjecia -off.");
                        ScreenSkin624.PhotoSkin(1);
                        _scrStep624 = 0;
                        _scrWait624 = 0;
                        _shotStage = 213; _shotAt = _shotClock + 1.0f;
                        return;
                    }
                case 213:
                    {
                        string shot = null;
                        float wait = 1.0f;
                        MouseAway299(); ClearMsgs299();   // 299r1: przed akcja dodatku (klik, przewiniecie) kursor w rogu
                        _scrReady624 = null; _scrTips624 = false;
                        if (ScreenSkin624.Active == s) ScrExtra624(s, _scrStep624, ref shot, ref wait);
                        if (shot == null) { _shotStage = 215; _shotAt = _shotClock + 0.25f; return; }
                        _scrShot624 = shot;
                        _scrStep624++;
                        _scrWait624 = 0;
                        _scrDrawn624.Reset();
                        _shotStage = 214; _shotAt = _shotClock + Math.Max(0.25f, wait);
                        return;
                    }
                case 214:
                    {
                        bool ready = c != null && c.HasTree && _scrOk624;
                        // 299r3 (R2-69): warunek dodatku (lista wynikow szukania, przewiniecie) - bez niego zdjecie samego ekranu
                        bool cond = true;
                        if (ready && _scrReady624 != null) { try { cond = _scrReady624(); } catch (Exception e) { Stumble("Scr624 warunek " + _scrShot624, e); cond = false; } }
                        if ((!ready || !cond) && ++_scrWait624 < 32) { _shotAt = _shotClock + 0.25f; return; }
                        if (ready && !cond)
                        {
                            Log.Info(P + "ekran " + nm + " (624): zdjecie -" + _scrShot624 + " POMINIETE (warunek widoku nie spelniony w 8 s).");
                            _shotStage = 213; _shotAt = _shotClock + 0.25f;
                            return;
                        }
                        if (ready && !Prime299("sx|" + nm + "|" + _scrShot624, !_scrTips624, false, _scrTips624)) { _shotAt = _shotClock + 0.1f; return; }
                        if (ready)
                        {
                            Log.Info(P + "zdjecie ekranu 624 " + nm + "-" + _scrShot624 + " (" + ScreenSkin624.PhotoNote() + ")" + _scrDrawn624.Note + ": " + Shot("ekran624-" + nm + "-" + _scrShot624) + ".");
                            _scrShotsDone624++;
                            if (c != null) c.CheckAll(true);
                        }
                        else Log.Info(P + "ekran " + nm + " (624): zdjecie -" + _scrShot624 + " POMINIETE (stan nie stanal w 8 s).");
                        _shotStage = 213; _shotAt = _shotClock + 0.25f;
                        return;
                    }
                case 215:
                    {
                        ScreenSkin624.PhotoSkin(-1);
                        bool done = false;
                        try { ScrClose624(s, ref done); if (!done) ScrCloseDefault624(s); }
                        catch (Exception e) { Stumble("ScrClose624 " + nm, e); }
                        _scrPop624 = 0;
                        _shotStage = 216; _shotAt = _shotClock + 1.0f;
                        return;
                    }
                default:
                    {
                        // 216: kontrola - na wierzchu mapa (inaczej PopState), potem nastepny ekran
                        var ms = MapScreen.Instance;
                        var em = ms != null ? ms.EncyclopediaScreenManager : null;
                        if (em != null && em.IsEncyclopediaOpen) em.CloseEncyclopedia();
                        if (gsm != null && !(gsm.ActiveState is MapState) && ++_scrPop624 <= 4)
                        {
                            Log.Info(P + "ekran " + nm + " (624) po zamknieciu: na wierzchu " + gsm.ActiveState.GetType().Name + " - PopState.");
                            gsm.PopState();
                            _shotAt = _shotClock + 1.0f;
                            return;
                        }
                        _scrPop624 = 0;
                        _shotStage = 210; _shotAt = _shotClock + 1.0f;
                        return;
                    }
            }
        }

        /// <summary>Wejscie z lancucha StewardReport618 (po 623p): start petli ekranow 624.</summary>
        private static void ScrShotsBegin624()
        {
            Kit299Apply("ekrany 624");   // 299r3 (R2-73): bohater w pelnym ekwipunku bojowym na zdjeciach druzyny, ekwipunku, rodu i postaci
            _scrShots624 = true;
            _scrIdx624 = 0;
            _scrShotsDone624 = 0;
            _scrSkipped624 = 0;
            _scrRun624 = true;
            _shotStage = 210;
            _shotAt = _shotClock + 1.0f;
        }
    }
}
