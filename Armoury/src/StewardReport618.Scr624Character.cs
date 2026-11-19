namespace Armoury
{
    /// <summary>
    /// 624 - zdjecia autotestu EKRANU POSTACI (etapy 210-216 szkieletu StewardReport618.Scr624.cs). Otwarcie i zamkniecie - baza (CharacterDeveloperState,
    /// PopState). Po zdjeciach w stylu i -off dodatkowe (ScreenSkin624.CharacterPhoto624): -towarzysz (NextCharacterButton), -edukacja i -wiara
    /// (przyciski Banner Kings: klikniecie widzetu, polecenie OpenEducation/OpenFaith idzie przez UIExtenderEx), -atrybut (okna BK zamkniete
    /// przyciskiem X, potem pierwszy kafel atrybutu - okno atrybutu gry). Niemozliwe zdjecie (jedna postac, brak BK, wiara wylaczona) - POMINIETE
    /// z powodem i nastepne. Wlasny licznik akcji - krok bazy liczy tylko zrobione zdjecia.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static int _chAct624;
        private static readonly string[] ChShots624 = { "towarzysz", "edukacja", "wiara", "atrybut" };

        static partial void ScrOpenCharacter624(ref string why)
        {
            _chAct624 = 0;   // why bez zmiany - otwarcie bazy (CharacterDeveloperState)
        }

        static partial void ScrExtraCharacter624(int step, ref string shot, ref float wait)
        {
            if (step == 0) _chAct624 = 0;
            while (_chAct624 < ChShots624.Length)
            {
                int a = _chAct624++;
                string why = null, s = null;
                try { s = ScreenSkin624.CharacterPhoto624(a, out why); }
                catch (System.Exception e) { why = e.GetType().Name + ": " + e.Message; }
                if (s != null) { shot = s; wait = a == 0 ? 1.5f : 2.0f; return; }
                Log.Info(P + "ekran postac (624): zdjecie -" + ChShots624[a] + " POMINIETE (" + (why ?? "?") + ").");
            }
        }
    }
}
