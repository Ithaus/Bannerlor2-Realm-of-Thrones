namespace Armoury
{
    /// <summary>
    /// 624 - zdjecia autotestu EKRANU POSTACI (etapy 210-216 szkieletu StewardReport618.Scr624.cs). Otwarcie i zamkniecie - baza (CharacterDeveloperState,
    /// PopState). Po zdjeciach w stylu i -off dodatkowe (ScreenSkin624.CharacterPhoto624): -towarzysz (NextCharacterButton), -edukacja i -wiara
    /// (przyciski Banner Kings: klikniecie widzetu, polecenie OpenEducation/OpenFaith idzie przez UIExtenderEx), -atrybut (okna BK zamkniete
    /// przyciskiem X, potem pierwszy kafel atrybutu - okno atrybutu gry). Niemozliwe zdjecie (jedna postac, brak BK, wiara wylaczona) - POMINIETE
    /// z powodem i nastepne. Wlasny licznik akcji - krok bazy liczy tylko zrobione zdjecia.
    /// 299 (uklad B, plan b299/postac.md pkt 4.10 i 6 - 12 zdjec ekranu): dodatkowo (ScreenSkin624.CharacterPhotoB624) -role (szukanie postaci
    /// z 2+ rolami w druzynie, do 20 zmian postaci co 4 klatki w czasie czekania), -cechy (postac z 3+ cechami), -lista (otwarta lista towarzyszy), -perk (dymek
    /// perka), -wejscie (ekran otwarty ponownie: zdjecie 0,2 s po otwarciu robi Tick ekranu przez ChIntroShot624, -wejscie-po po ustaniu animacji),
    /// -1440p (POMINIETE z powodem - autotest nie zmienia rozmiaru okna). Kolejnosc: towarzysz, role, cechy, lista, perk, edukacja, wiara, atrybut,
    /// wejscie (ostatnie - nowe drzewo ekranu), 1440p. Akcje dzialaja w kazdym stylu (w stylu 1 i bez wygladu - te same zdjecia ukladu gry): lista
    /// perkow, rol i cech zbierana bez ukladu B, szukanie postaci co klatke z TickCharacter624 (wymaga wygladu albo miejsca nad paskiem - inaczej
    /// -role/-cechy POMINIETE z powodem). Przed kazda akcja zamkniecie dodatkow poprzedniej (dymek perka, lista). Uklad B na zdjeciach dopiero po
    /// polaczeniu z baza stylu 6 (SkinOn/PhotoSkin w ScreenSkin624.cs dzis tylko styl 1).
    /// </summary>
    internal static partial class StewardReport618
    {
        private static int _chAct624;
        private static readonly string[] ChShots624 = { "towarzysz", "role", "cechy", "lista", "perk", "edukacja", "wiara", "atrybut", "wejscie", "1440p" };

        static partial void ScrOpenCharacter624(ref string why)
        {
            _chAct624 = 0;   // why bez zmiany - otwarcie bazy (CharacterDeveloperState)
            ScreenSkin624.CharacterCursorAway();   // 299r1: kursor z planszy perkow (dymek na zdjeciu bazy)
        }

        static partial void ScrExtraCharacter624(int step, ref string shot, ref float wait)
        {
            if (step == 0) _chAct624 = 0;
            while (_chAct624 < ChShots624.Length)
            {
                int a = _chAct624++;
                string name = ChShots624[a], why = null, s = null;
                try
                {
                    ScreenSkin624.CharacterCloseB624();   // recenzja 299: dymek perka / lista nie zostaja na zdjeciach edukacji, wiary i atrybutu
                    ScreenSkin624.CharacterCursorAway();  // 299r1: kursor w rog (krytyka A1 - dymek perka zaslanial ekran)
                    switch (name)
                    {
                        case "towarzysz": s = ScreenSkin624.CharacterPhoto624(0, out why); break;
                        case "edukacja": s = ScreenSkin624.CharacterPhoto624(1, out why); break;
                        case "wiara": s = ScreenSkin624.CharacterPhoto624(2, out why); break;
                        case "atrybut": s = ScreenSkin624.CharacterPhoto624(3, out why); break;
                        default: s = ScreenSkin624.CharacterPhotoB624(name, out why); break;
                    }
                }
                catch (System.Exception e) { why = e.GetType().Name + ": " + e.Message; }
                // 299r4 (R3-83 "brak -edukacja / -wiara: przycisk BK nieaktywny"): zakladki BK w ukladzie 624 nie sa przyciskami - polecenie
                // OpenEducation / OpenFaith przez VM ekranu (mixin UIExtenderEx), z nacisnieciem jak prawdziwe (okno Education zamyka sie, gdy
                // LatestMouseUpWidget inny niz przy otwarciu)
                if (s == null && (name == "edukacja" || name == "wiara") && why != null && why.IndexOf("wylaczona", System.StringComparison.Ordinal) < 0)
                {
                    string w2 = ChBkCommand624(name == "edukacja" ? "OpenEducation" : "OpenFaith");
                    if (w2 == null) { Log.Info(P + "ekran postac (624): -" + name + " przez polecenie VM (przycisk: " + why + ")."); s = name; }
                    else why += "; polecenie VM: " + w2;
                }
                if (s != null)
                {
                    // 299r3 (R2-69): "wejscie" tylko jako klatka ustalona - zdjecie po ustaniu animacji pod nazwa -wejscie (dawne -wejscie-po);
                    // klatka 0,2 s po otwarciu (w trakcie animacji) juz nie powstaje (ChIntroShot624)
                    shot = s == "wejscie-po" ? "wejscie" : s;
                    _scrTips624 = name == "perk";   // 299r3: dymek perka to tresc zdjecia - bramka bez gaszenia dymka
                    // role/cechy: czas na szukanie postaci (co 4 klatki nastepna, do 20 - ok. 1,4 s przy 60 FPS, 2,7 s przy 30); wejscie: nowe drzewo i animacja 0,45 s
                    wait = name == "towarzysz" ? 1.5f : name == "role" || name == "cechy" ? 4.5f : name == "wejscie" ? 2.5f : name == "lista" || name == "perk" ? 1.2f : 2.0f;
                    return;
                }
                Log.Info(P + "ekran postac (624): zdjecie -" + name + " POMINIETE (" + (why ?? "?") + ").");
            }
        }

        /// <summary>299r4: okno Banner Kings ekranu postaci przez polecenie VM (CloseEducation/CloseFaith, potem cmd), z LatestMouseDown/UpWidget
        /// ustawionymi na ten sam widzet (korzen warstwy) - okno Education nie zamyka sie w nastepnej klatce. null - wyslane; inaczej powod.</summary>
        private static string ChBkCommand624(string cmd)
        {
            var vm = ScreenVm299();
            if (vm == null) return "brak VM ekranu postaci";
            try
            {
                var down = typeof(TaleWorlds.GauntletUI.EventManager).GetProperty("LatestMouseDownWidget", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                var up = typeof(TaleWorlds.GauntletUI.EventManager).GetProperty("LatestMouseUpWidget", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                foreach (var r in Roots299())
                {
                    var em = r.EventManager;
                    if (em == null || down == null || up == null) continue;
                    var sd = down.GetSetMethod(true); var su = up.GetSetMethod(true);
                    if (sd != null) sd.Invoke(em, new object[] { r });
                    if (su != null) su.Invoke(em, new object[] { r });
                }
            }
            catch (System.Exception e) { Log.Info(P + "postac (624): nacisniecie przed " + cmd + " - " + e.GetType().Name + "."); }
            try
            {
                try { vm.ExecuteCommand("CloseEducation", new object[0]); vm.ExecuteCommand("CloseFaith", new object[0]); } catch { }
                vm.ExecuteCommand(cmd, new object[0]);
            }
            catch (System.Exception e) { return "polecenie " + cmd + ": " + e.GetType().Name; }
            return null;
        }

        /// <summary>299: zdjecie animacji wejscia ekranu postaci (0,2 s po otwarciu) - wolane z ScreenSkin624 (TickCharacter624), poza krokami bazy.</summary>
        internal static void ChIntroShot624()
        {
            // 299r3 (R2-69 "postac-wejscie klatka nieustalona"): bez zdjecia w trakcie animacji wejscia - -wejscie robi krok dodatku po ustaniu animacji
            Log.Info(P + "ekran postac (624): klatka 0,2 s po otwarciu (animacja wejscia) - bez zdjecia; -wejscie z klatki ustalonej (krok dodatku).");
        }
    }
}
