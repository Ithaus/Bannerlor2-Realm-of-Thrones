using System;
using System.Reflection;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace Armoury
{
    /// <summary>
    /// 624 - zdjecia autotestu ENCYKLOPEDII (etapy 210-216 bazy, StewardReport618.Scr624.cs). Otwarcie bazy (strona bohatera gracza), potem dodatkowe:
    /// -lista (lista bohaterow), -strona-rod (rod gracza), -strona-osada (osada domowa albo pierwsze miasto - wstawki BK/Naval), -strona-frakcja
    /// (krolestwo gracza albo pierwsze - wstawki Diplomacy), -jednostka (podstawowy rekrut kultury), -home (strona glowna), -szukaj (tekst "sta" w polu
    /// szukania - lista wynikow na papierze dymku). Na koniec pole szukania czyszczone, zamkniecie bazy (CloseEncyclopedia). Brak celu (np. gracz bez
    /// krolestwa i bez krolestw w swiecie) - zdjecie strony glownej z dopiskiem "-brak".
    /// </summary>
    internal static partial class StewardReport618
    {
        static partial void ScrExtraEncyclopedia624(int step, ref string shot, ref float wait)
        {
            var em = Campaign.Current != null ? Campaign.Current.EncyclopediaManager : null;
            if (em == null) return;
            wait = 1.5f;
            try
            {
                string link = null, name = null;
                switch (step)
                {
                    case 0: em.GoToLink("ListPage", "Hero"); shot = "lista"; return;
                    case 1: name = "strona-rod"; link = Clan.PlayerClan != null ? Clan.PlayerClan.EncyclopediaLink : null; break;
                    case 2:
                        {
                            name = "strona-osada";
                            Settlement s = Hero.MainHero != null ? Hero.MainHero.HomeSettlement : null;
                            if (s == null || !s.IsTown) foreach (var x in Settlement.All) if (x != null && x.IsTown) { s = x; break; }
                            link = s != null ? s.EncyclopediaLink : null;
                            break;
                        }
                    case 3:
                        {
                            name = "strona-frakcja";
                            Kingdom kd = Clan.PlayerClan != null ? Clan.PlayerClan.Kingdom : null;
                            if (kd == null) foreach (var x in Kingdom.All) if (x != null && !x.IsEliminated) { kd = x; break; }
                            link = kd != null ? kd.EncyclopediaLink : null;
                            break;
                        }
                    case 4:
                        {
                            name = "jednostka";
                            var cu = Hero.MainHero != null ? Hero.MainHero.Culture : null;
                            var tr = cu != null ? cu.BasicTroop : null;
                            link = tr != null ? tr.EncyclopediaLink : null;
                            break;
                        }
                    case 5: em.GoToLink("Home", "-1"); shot = "home"; return;
                    case 6:
                        // 299r3 (R2-69): lista wynikow pokazuje sie dopiero, gdy pole szukania jest "klikniete" (EncyclopediaSearchBarBrushWidget.OnLateUpdate:
                        // ShowResults = ostatni MouseDown/MouseUp na pasku szukania i tekst >= 3 znaki) - pole dostaje fokus i znacznik klikniecia,
                        // zdjecie dopiero, gdy panel wynikow widoczny i ma wiersze
                        EncSearch624("sta"); EncResults624(true); shot = "szukaj"; wait = 1.2f;
                        _scrReady624 = () => { EncResults624(true); return EncResultsShown624(); };
                        return;
                    default: EncResults624(false); EncSearch624(""); return;   // koniec dodatkowych zdjec
                }
                if (!string.IsNullOrEmpty(link) && link.IndexOf('-') > 0) { em.GoToLink(link); shot = name; }
                else
                {
                    Log.Info(P + "encyklopedia (624): brak celu dla zdjecia -" + name + " - strona glowna.");
                    em.GoToLink("Home", "-1");
                    shot = name + "-brak";
                }
            }
            catch (Exception e)
            {
                Log.Error("StewardReport618.ScrExtraEncyclopedia624 (krok " + step + ")", e);
                shot = null;
            }
        }

        static partial void ScrCloseEncyclopedia624(ref bool done)
        {
            EncResults624(false);
            EncSearch624("");   // zamkniecie robi baza (CloseEncyclopedia)
        }

        /// <summary>299r3: pole szukania encyklopedii "klikniete" (fokus + ostatni MouseDown/MouseUp na polu) albo z powrotem (false).</summary>
        private static void EncResults624(bool on)
        {
            try
            {
                foreach (var r in Roots299())
                {
                    var w = FindId299(r, "SearchInputWidget");
                    if (w == null) continue;
                    var em = w.EventManager;
                    if (em == null) continue;
                    if (on)
                    {
                        if (!ReferenceEquals(RGet299(em, "_latestMouseUpWidget"), w)) { RSet299(em, "_latestMouseDownWidget", w); RSet299(em, "_latestMouseUpWidget", w); }
                        if (!ReferenceEquals(em.FocusedWidget, w)) em.FocusedWidget = w;
                    }
                    else
                    {
                        if (ReferenceEquals(RGet299(em, "_latestMouseUpWidget"), w)) { RSet299(em, "_latestMouseDownWidget", null); RSet299(em, "_latestMouseUpWidget", null); }
                        if (ReferenceEquals(em.FocusedWidget, w)) em.ClearFocus();
                    }
                    return;
                }
                if (on) Log.Info(P + "encyklopedia (624): brak pola SearchInputWidget na ekranie - lista wynikow moze sie nie pokazac.");
            }
            catch (Exception e) { Stumble("EncResults624", e); }
        }

        /// <summary>299r3: panel wynikow szukania widoczny i z wierszami (SearchResultListScrollablePanel, VM SearchResults).</summary>
        private static bool EncResultsShown624()
        {
            foreach (var r in Roots299())
            {
                var p = FindId299(r, "SearchResultListScrollablePanel");
                if (p == null) continue;
                if (!p.IsVisible) return false;
                var list = FindId299(p, "SearchResultList");
                return list != null && list.ChildCount > 0;
            }
            return false;
        }

        private static FieldInfo _encNav624;

        /// <summary>Tekst pola szukania przez VM nawigatora (GauntletMapEncyclopediaView._navigatorDatasource.SearchText), odbiciem - brak pola: log raz.</summary>
        private static void EncSearch624(string text)
        {
            try
            {
                var ms = MapScreen.Instance;
                var view = ms != null ? (object)ms.EncyclopediaScreenManager : null;
                if (view == null) return;
                if (_encNav624 == null || !_encNav624.DeclaringType.IsInstanceOfType(view))
                {
                    _encNav624 = null;
                    for (Type t = view.GetType(); t != null && _encNav624 == null; t = t.BaseType)
                        _encNav624 = t.GetField("_navigatorDatasource", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    if (_encNav624 == null) { Log.Info(P + "encyklopedia (624): brak pola _navigatorDatasource - zdjecie -szukaj bez tekstu."); return; }
                }
                var nav = _encNav624.GetValue(view);
                var p = nav != null ? nav.GetType().GetProperty("SearchText", BindingFlags.Instance | BindingFlags.Public) : null;
                if (p != null && p.CanWrite) p.SetValue(nav, text, null);
            }
            catch (Exception e) { Log.Error("StewardReport618.EncSearch624", e); }
        }
    }
}
