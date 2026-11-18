using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;

namespace Armoury
{
    /// <summary>
    /// 622c - PRZESLUCHANIE JENCOW NA JEDNEJ KARCIE (ShopCards622, klucz ShopCards622). Zamiast trzech okienek (lista grup -> rozmowa albo tortury -> wynik):
    /// u gory wynik ostatniego przesluchania, lista grup jencow-bandytow z portretami (ta sama co dawne okno 1: szary wiersz - nikt nie zna kryjowki albo oba
    /// sposoby dzis zuzyte), pod nia fakty wybranej grupy (co wie, szansa rozmowy, szansa tortur i ryzyko smierci, co juz dzis zrobione) i dwa wiersze wyboru
    /// z pelnym opisem jak w dawnym oknie 2. Wybor wola Act - DOKLADNIE to samo przesluchanie (rzut, kary, XP, plotki, linia logu). Leave / Esc - karta zamknieta,
    /// menu obozu jak dotad. Klucz NIE / karta nie wejdzie - dawne okna (OpenWindowOld).
    /// </summary>
    internal static partial class CampInterrogation
    {
        internal static ShopCards622.Spec CardSpec622(string note)
        {
            return new ShopCards622.Spec
            {
                Key = ShopCards622.KeyPrefix + "jency", Title = "Question the prisoners", Note = note,
                Fill = FillCard622
            };
        }

        /// <summary>Zdjecie autotestu: null - mozna (sa jency-bandyci i oboz pozwala); inaczej powod.</summary>
        internal static string PhotoBlocked622()
        {
            string why;
            if (!On) return "przesluchanie wylaczone (Camp Interrogation)";
            if (!Can(out why)) return why;
            return Groups().Count == 0 ? "brak jencow-bandytow" : null;
        }

        private static void FillCard622(Card5VM vm, ShopCards622.Spec s)
        {
            var me = Hero.MainHero;
            int today = Today;
            string why;
            bool can = Can(out why);
            var gs = can ? Groups() : new List<Group>();
            var mine = Persuasion.Measure(me, null);
            string head = "Your persuasion: " + mine.Total + " (" + Persuasion.Words(mine) + Persuasion.LeaderNote(me) + "). Outlaws of each kind (and each chief) once a day"
                          + " to talk, once to put to the question.";
            vm.BodyTextValue = (string.IsNullOrEmpty(s.Note) ? "" : s.Note + "\n\n") + (can ? (gs.Count == 0 ? "You hold no outlaws to question." : head) : why);
            Group pick = null;
            string selKey = s.Sel as string;
            foreach (var g in gs) if (g.Key == selKey) { pick = g; break; }
            var rows = new List<KeyValuePair<Group, bool>>();
            foreach (var g in gs)
            {
                string src, w, wl; Band mem;
                var lair = Target(g, out src, out mem, out w, out wl);
                string lk = LimitKey(g);
                bool usable = lair != null && !(Used(lk, 0, today) && Used(lk, 1, today));
                rows.Add(new KeyValuePair<Group, bool>(g, usable));
                if (pick == null && usable) pick = g;
            }
            if (pick == null && gs.Count > 0) pick = gs[0];
            s.Sel = pick != null ? pick.Key : null;
            foreach (var kv in rows)
            {
                var g = kv.Key;
                string src, w, wl; Band mem;
                var lair = Target(g, out src, out mem, out w, out wl);
                ImageIdentifier img = null;
                try { img = new CharacterImageIdentifier(CharacterCode.CreateFrom(g.Troop)); } catch { img = null; }
                var el = new InquiryElement(g, Title(g), img, kv.Value, lair == null ? w : LairHint(src, mem, g.Deserter));
                string key = g.Key;
                var spec = s;
                var row = new Card5ItemVM(el, false, delegate (Card5ItemVM r) { ShopCards622.Run(spec, delegate { spec.Sel = key; spec.Note = null; }); });
                if (pick != null && g.Key == pick.Key) row.SetSelected(true);
                vm.AddItem(row);
            }
            if (pick != null) PickFacts622(vm, s, pick, today);
            ShopCards622.CloseButton(vm, s, "Leave", null);
            vm.FooterText = "Pick a captive, then how to make him talk.      Esc - Leave";
        }

        private static void PickFacts622(Card5VM vm, ShopCards622.Spec s, Group g, int today)
        {
            var me = Hero.MainHero;
            string src, w, wl; Band mem;
            var lair = Target(g, out src, out mem, out w, out wl);
            ShopCards622.Head(vm, g.Name);
            if (lair == null)
            {
                ShopCards622.Fact(vm, "What he knows", "no lair you could find", Card5RowVM.Loss, w);
                return;
            }
            var p = Persuasion.Measure(me, g.PersonCulture);
            var ot = Chance(g, p, false);
            var oo = Chance(g, p, true);
            bool fg; float dc = DeathChance(oo.PickWounded, out fg);
            string lk = LimitKey(g);
            bool tu = Used(lk, 0, today), ru = Used(lk, 1, today);
            ShopCards622.Fact(vm, "What he knows", AreaOn ? "which way the lair lies" : "where the lair is", Card5RowVM.Plain, LairHint(src, mem, g.Deserter));
            ShopCards622.Fact(vm, "Men of his kind", (g.Healthy + g.Wounded) + (g.Wounded > 0 ? " (" + g.Wounded + " wounded)" : ""));
            if (ot.ChainsDays > 0) ShopCards622.Fact(vm, "Days in chains", Math.Min(ChainsDaysMax, ot.ChainsDays).ToString(Inv), Card5RowVM.Gain, "Chains wear a man down.");
            ShopCards622.Fact(vm, "Talked round", tu ? "done today" : Pct(ot.Chance), tu ? Card5RowVM.Loss : Card5RowVM.Plain);
            ShopCards622.Fact(vm, "Put to the question", ru ? "done today" : Pct(oo.Chance) + ", may die " + Pct(dc), ru ? Card5RowVM.Loss : Card5RowVM.Plain);
            var parts = new List<string> { "your persuasion " + p.Total + " (" + Persuasion.Words(p) + ")" };
            if (ot.Wounded > 0f) parts.Add("a wounded man breaks sooner");
            if (ot.ChainsDays > 0) parts.Add(Math.Min(ChainsDaysMax, ot.ChainsDays) + (ot.ChainsDays == 1 ? " day" : " days") + " in chains");
            if (ot.Tier > 0f) parts.Add("a hardened tier " + g.Tier + " outlaw holds out");
            if (ot.Hero > 0f) parts.Add("a chief holds out longest");
            string talkHint = "Talk to him, promise and threaten: " + string.Join(", ", parts.ToArray()) + ". Charm grows with it.";
            string tortHint = "Far more likely to talk (your Roguery" + (oo.Scarface > 0f ? " and Scarface" : "") + " help), but he may die under it"
                              + (fg ? " (Forgivable Grievances spares some)" : "") + ". It costs you Mercy, a death more; merciful companions in your party think less of you and the tale gets about the inns.";
            var gg = g;
            var spec = s;
            ShopCards622.Choice(vm, s, tu ? "Talk him round (done today)" : "Talk him round (" + Pct(ot.Chance) + ")", delegate { Do622(spec, gg, false); },
                                !tu, tu ? (g.Hero != null ? "Questioned today." : "Outlaws of his kind were questioned today.") : null, talkHint, talkHint);
            ShopCards622.Choice(vm, s, ru ? "Put him to the question (done today)" : "Put him to the question (" + Pct(oo.Chance) + ", may die " + Pct(dc) + ")", delegate { Do622(spec, gg, true); },
                                !ru, ru ? (g.Hero != null ? "Put to the question today." : "Outlaws of his kind were put to the question today.") : null, tortHint, tortHint);
        }

        /// <summary>Przesluchanie z karty: Act (to samo co dawne okno 2) i tekst wyniku jak dawne okno 3 - w karcie nad lista.</summary>
        private static void Do622(ShopCards622.Spec s, Group g, bool torture)
        {
            try
            {
                var r = Act(g, torture);
                string text = r.Refused ? (r.RefuseWhy == "limit" ? (g.Hero != null ? "He has had enough for today - try again tomorrow." : "Outlaws of his kind have had enough for today - try again tomorrow.")
                                           : r.RefuseWhy == "brak grupy" ? "He is no longer in your keeping." : r.RefuseWhy) : r.Text;
                s.Note = text ?? "";
            }
            catch (Exception e) { Stumble("Card622.Act", e); }
        }
    }
}
