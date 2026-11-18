using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Armoury
{
    internal static partial class Chronicle
    {
        /// <summary>
        /// 622h - KARTA WYBORU KRONIKI (katalog docs/WIDOKI-STYL5-KATALOG.md, partia 5; klucz MCM ChronicleCard622). Tekst opowiesci zostaje w oknie wydarzenia ROT
        /// (lektor - Lektor.Live, autotest - EventScreen/EventPopupState: bez zmian), a lista wyboru PO oknie (Choice.ShowNext) idzie na karte decyzji 622b
        /// (Card5Ask.DecideAs z danymi Card5Deal): pytanie, wiersz na kazda opcje z podpowiedzia (krotka pod napisem, pelna przy najechaniu), opcja "jak w ksiegach"
        /// (bierna) oznaczona. TE SAME MultiSelectionInquiryData co dawna lista - wybor wola Choice.OnAffirm (stan, linia "wybor", skutki, flaga autotestu), bez wyjscia
        /// (isExitShown false: brak przycisku "nie", Esc nic nie robi - jak dawna lista). Karta zamknieta bez wyboru (zmiana menu, ekranu) - ta sama lista jako okienko
        /// gry (Card5Ask), Choice.Watch liczy jak dotad. Autotest (LogGate 1/2) - zawsze dawne okienko gry (Card5Ask.NotNow). Klucz NIE / blad budowy - dawna lista.
        /// Wiecej niz 4 opcje - lista 622a ze znaczkiem (fakty nad nia).
        /// </summary>
        internal static bool KeyCard622 { get { var s = Settings.Current; return s != null && s.ChronicleCard622; } }

        private static Data.OptionDef PassiveOf622(Data.RowDef row)
        {
            foreach (var o in row.Options) if (o.Passive) return o;
            return row.Options.Count > 0 ? row.Options[row.Options.Count - 1] : null;
        }

        /// <summary>Dane karty wyboru (null - klucz NIE albo blad: dawna lista). Tylko odczyt.</summary>
        internal static Card5Deal ChoiceDeal622(Data.RowDef row, string id, int day, Dictionary<string, string> vars, string avail, bool photo = false)
        {
            if (!KeyCard622 || row == null) return null;
            return Card5Deal.Safe(delegate
            {
                var d = new Card5Deal("kronika");
                string q = TextOf(row.Question, vars);
                string title = TextOf(row.Title, vars);
                d.Lead = string.IsNullOrEmpty(q) ? "What do you do?" : q;
                d.Head("From the Chronicle");
                if (!string.IsNullOrEmpty(title)) d.Add("The story", title);
                try { d.Add("Since", CalendarText.DayStamp(day), Card5Deal.Plain, "The day this choice came before you."); } catch { }
                var pas = PassiveOf622(row);
                int on = 0;
                foreach (var o in row.Options) if (avail != null && avail.IndexOf(o.Letter[0]) >= 0) on++;
                d.Add("Choices open to you", on + " of " + row.Options.Count);
                if (pas != null)
                {
                    string pl = TextOf(pas.Label, null);
                    if (!string.IsNullOrEmpty(pl)) d.Add("As in the books", pl, Card5Deal.Plain, "This is what happened in the books. Choose it to keep the story as it was written.");
                }
                foreach (var o in row.Options)
                {
                    string hint = TextOf(o.Hint, null);
                    bool books = ReferenceEquals(o, pas);
                    string det = string.IsNullOrEmpty(hint) ? (books ? "As in the books." : "") : (books ? "As in the books. " + hint : hint);
                    d.Choice(o.Letter, det, det);
                }
                d.Footer = "The story stays as you read it in the window. Choose one - there is no way back.";
                return d;
            });
        }

        // ------------------------------------------------------------ autotest 618: zdjecie (pierwszy wiersz z opcjami z danych Kroniki, przyciski bez akcji)

        internal static string PhotoChoice622()
        {
            if (!KeyCard622) return "klucz Chronicle Choice Card NIE";
            if (!Data.Loaded) return "dane Kroniki niewczytane";
            Data.RowDef row = null;
            foreach (var w in Data.Windows)
            {
                if (w == null || !w.HasChoice) continue;
                if (w.Main != null && w.Main.Options.Count > 0) { row = w.Main; break; }
                foreach (var v in w.Variants) if (v != null && v.Options.Count > 0) { row = v; break; }
                if (row != null) break;
            }
            if (row == null) return "brak wiersza Kroniki z opcjami";
            var elems = new List<InquiryElement>(row.Options.Count);
            string avail = "";
            foreach (var o in row.Options) { elems.Add(new InquiryElement(o.Letter, TextOf(o.Label, null), null, true, TextOf(o.Hint, null))); avail += o.Letter; }
            var deal = ChoiceDeal622(row, row.Window != null ? row.Window.Id : row.Key, Terms.Day(), null, avail, true);
            if (deal == null) return "budowa danych karty nie wyszla";
            var data = new MultiSelectionInquiryData(TextOf(row.Title, null), TextOf(row.Question, null) + " (zdjecie " + row.Key + ")", elems, false, 1, 1,
                new TextObject(Choice.ConfirmText).ToString(), "", delegate { }, null);
            Card5Ask.PhotoNext("kronika-wybor");
            try { Card5Ask.DecideAs(data, deal, false); }
            finally { Card5Ask.PhotoNextClear(); }
            return Card5Ask.PhotoPending ? null : "karta nie w kolejce (szczegoly wyzej w logu)";
        }
    }
}
