using System;

namespace Armoury
{
    /// <summary>
    /// 622c - zdjecia kart sklepow i ksiag pod ta sama flaga co 618/619/622a/b (CrashScribe/armoury-raport618.flag, CrashScribe/zdjecia/raport618/), etapy 110-111
    /// (StewardReport618.Shop622): po kolei kazda karta z Names - raport618-karta5-sklep-wozownia, -markietani, -kuznia, -naprawy, -bank, -pozyczka-miasta,
    /// -dlugi-rady, -jency, -musztra. Prawdziwe dane biezacej gry (druzyna, tabor, ksiegi), przyciski bez akcji (Spec.Photo). Karty nad menu sklepu z mapy:
    /// fakty prawdziwe, wiersze wyboru z definicji menu (szare z dopiskiem - opcja menu dziala tylko w tym menu). Nie da sie (brak osady z dlugiem, brak jencow,
    /// inne okno...) - linia "POMINIETA" z powodem i nastepna karta, gra bez zmian.
    /// </summary>
    internal static partial class ShopCards622
    {
        internal static readonly string[] PhotoNames = { "wozownia", "markietani", "kuznia", "naprawy", "bank", "pozyczka-miasta", "dlugi-rady", "jency", "musztra",
            // 622d (LedgerCards622): karczmy, wioski, ksiega wsi, plotki, Qohor, kryjowka, dom RC, okup turnieju
            "karczma", "zajazd", "tablica", "plotki", "wioska-poboczna", "wioska-wrogo", "wioska-wlasna", "wioska-przeglad", "dom-wioska", "ksiega-wsi", "qohor", "kryjowka", "dom-rodzinny", "okup-turnieju" };

        private const int ShopPhotoCount = 9;   // 622c - pierwsze 9 nazw

        internal static bool PhotoOpen { get { return IsMine && _open.Photo; } }

        /// <summary>Otwiera karte zdjecia nr i: null - otwarta; inaczej powod pominiecia.</summary>
        internal static string PhotoOpenAt(int i)
        {
            try
            {
                if (i < 0 || i >= PhotoNames.Length) return "brak karty";
                if (i >= ShopPhotoCount) return LedgerPhotoAt(PhotoNames[i]);   // 622d
                if (!On) return "klucz ShopCards622 NIE";
                Spec s = null;
                string why = null;
                switch (PhotoNames[i])
                {
                    case "wozownia": s = CartSpec(); break;
                    case "markietani": s = SutlerSpec(); break;
                    case "kuznia": s = ForgeSpec(); break;
                    case "naprawy": s = MendSpec(); break;
                    case "bank":
                        if (!IronBank.On) why = "Bank wylaczony (Iron Bank Enabled)";
                        else s = IronBank.LedgerSpec622(0);
                        break;
                    case "pozyczka-miasta":
                        {
                            var st = TownFolk.TlPhotoPlace622();
                            if (st == null) why = "gracz nie ma miasta ani zamku i nie jest winien zadnej radzie";
                            else s = TownFolk.TlLedgerSpec622(st, 0);
                            break;
                        }
                    case "dlugi-rady":
                        {
                            if (!TownDebt.On) { why = "dlugi miast wylaczone (Town Debt)"; break; }
                            var st = TownDebt.PhotoTown622();
                            if (st == null) why = "zadna rada miasta nie ma dlugu";
                            else s = TownDebt.DebtSpec622(st);
                            break;
                        }
                    case "jency":
                        why = CampInterrogation.PhotoBlocked622();
                        if (why == null) s = CampInterrogation.CardSpec622(null);
                        break;
                    case "musztra":
                        why = MusterBook.PhotoBlocked622();
                        if (why == null) s = MusterBook.CardSpec622(null);
                        break;
                }
                if (why != null) return why;
                if (s == null) return "brak karty";
                s.Photo = true; s.Menu = null; s.Pause = false; s.Fallback = null;
                why = NotReady(false);
                if (why != null) return why;
                return Open(s);
            }
            catch (Exception e) { Stumble("PhotoOpenAt", e); return "wyjatek " + e.GetType().Name; }
        }

        internal static void PhotoClose()
        {
            try { if (PhotoOpen) Card5.Close("autotest zdjec"); } catch (Exception e) { Stumble("PhotoClose", e); }
        }
    }
}
