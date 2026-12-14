using System;
using System.Collections.Generic;
using System.Linq;
using CSManager.Core;
using UnityEngine;

namespace CSManager.Game
{
    /// <summary>
    /// The whole first-version UI, drawn with IMGUI so the project needs no scene or prefab setup.
    /// Screens: team selection, club hub (overview, squad, transfers, table, schedule, news) and match replay.
    /// </summary>
    public class CSManagerApp : MonoBehaviour
    {
        private enum Screen { TeamSelect, Hub, Match }
        private enum Tab { Overview, Squad, Transfers, Table, Schedule, News }

        private const float RefWidth = 1600f;
        private const float RefHeight = 900f;

        private Career _career;
        private Screen _screen = Screen.TeamSelect;
        private Tab _tab = Tab.Overview;
        private Vector2 _scroll;
        private string _toast;
        private float _toastUntil;
        private Player _selectedPlayer;
        private string _transferFilter = "";
        private int _transferRoleFilter = -1; // -1 = all
        private bool _freeAgentsOnly;

        // Match replay state
        private MatchResult _match;
        private int _shownRounds;
        private float _nextRoundAt;
        private float _secondsPerRound = 1.2f;
        private Vector2 _roundScroll;

        private UiStyles _s;
        private MenuBackdrop _backdrop;
        private int _seed;

        private void Awake()
        {
            _backdrop = GetComponent<MenuBackdrop>();
            _seed = Environment.TickCount;
            _career = new Career(_seed);
        }

        private void Update()
        {
            if (_screen == Screen.Match && _match != null && _shownRounds < _match.Rounds.Count && Time.time >= _nextRoundAt)
            {
                _shownRounds++;
                _nextRoundAt = Time.time + _secondsPerRound;
                _roundScroll.y = float.MaxValue;
            }
        }

        private void OnGUI()
        {
            if (_s == null) _s = new UiStyles();
            float scale = Mathf.Min(UnityEngine.Screen.width / RefWidth, UnityEngine.Screen.height / RefHeight);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            var area = new Rect(0, 0, UnityEngine.Screen.width / scale, UnityEngine.Screen.height / scale);

            switch (_screen)
            {
                case Screen.TeamSelect: DrawTeamSelect(area); break;
                case Screen.Hub: DrawHub(area); break;
                case Screen.Match: DrawMatch(area); break;
            }

            if (!string.IsNullOrEmpty(_toast) && Time.time < _toastUntil)
            {
                var r = new Rect(area.width / 2 - 380, area.height - 70, 760, 46);
                GUI.Box(r, _toast, _s.Toast);
            }
        }

        private void Toast(string msg)
        {
            _toast = msg;
            _toastUntil = Time.time + 4f;
        }

        // ---------------------------------------------------------------- Team select

        private void DrawTeamSelect(Rect area)
        {
            GUI.Box(new Rect(40, 40, 820, area.height - 80), GUIContent.none, _s.Panel);
            GUILayout.BeginArea(new Rect(70, 60, 760, area.height - 120));
            GUILayout.Label("CS MANAGER", _s.Title);
            GUILayout.Label("Välj vilket lag du vill ta över. Starkare lag har mer pengar men högre förväntningar.", _s.Body);
            GUILayout.Space(16);
            _scroll = GUILayout.BeginScrollView(_scroll);
            foreach (var t in _career.Teams.OrderByDescending(x => x.StrengthRating))
            {
                GUILayout.BeginHorizontal(_s.Row);
                GUILayout.Label($"<b>{t.Name}</b>  <color=#9aa>[{t.Tag}]</color>", _s.BodyRich, GUILayout.Width(320));
                GUILayout.Label($"Styrka {t.StrengthRating}", _s.Body, GUILayout.Width(110));
                GUILayout.Label($"Rykte {t.Reputation}", _s.Body, GUILayout.Width(100));
                GUILayout.Label($"{t.Budget / 1000}k cr", _s.Body, GUILayout.Width(90));
                if (GUILayout.Button("Välj", _s.Button, GUILayout.Width(90)))
                {
                    _career.ChooseUserTeam(t.Id);
                    _backdrop?.SetTeamColor(TeamColor(t));
                    _screen = Screen.Hub;
                    _tab = Tab.Overview;
                    _scroll = Vector2.zero;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.Space(8);
            if (GUILayout.Button("Generera ny värld", _s.Button, GUILayout.Width(220)))
            {
                _seed++;
                _career = new Career(_seed);
            }
            GUILayout.EndArea();
        }

        // ---------------------------------------------------------------- Hub

        private void DrawHub(Rect area)
        {
            var team = _career.UserTeam;
            // Header bar
            GUI.Box(new Rect(0, 0, area.width, 70), GUIContent.none, _s.Header);
            GUI.Label(new Rect(24, 12, 600, 46), $"<b>{team.Name}</b>  <color=#9aa>[{team.Tag}]</color>", _s.HeaderTitle);
            GUI.Label(new Rect(640, 20, 900, 30),
                $"Säsong {_career.Season} · Vecka {_career.Week}/{_career.TotalWeeks} · Kassa {team.Budget:N0} cr · Löner {team.WeeklyWages:N0}/v · Rykte {team.Reputation}",
                _s.BodyRich);

            // Tabs
            float tabX = 24;
            foreach (Tab t in Enum.GetValues(typeof(Tab)))
            {
                if (GUI.Toggle(new Rect(tabX, 82, 150, 40), _tab == t, TabName(t), _s.Tab) && _tab != t)
                {
                    _tab = t;
                    _scroll = Vector2.zero;
                }
                tabX += 156;
            }

            // Continue button
            var fixture = _career.UserFixtureThisWeek;
            string next;
            if (_career.SeasonFinished) next = "Avsluta säsongen →";
            else if (fixture != null && !fixture.Played) next = "Spela veckans match →";
            else next = "Nästa vecka →";
            if (GUI.Button(new Rect(area.width - 300, 80, 276, 44), next, _s.PrimaryButton))
            {
                if (_career.SeasonFinished)
                {
                    _career.EndSeason();
                    _tab = Tab.News;
                    Toast($"Säsong {_career.Season} har börjat!");
                }
                else
                {
                    var result = _career.PlayWeek();
                    if (result != null) StartReplay(result);
                }
            }

            var content = new Rect(24, 136, area.width - 48, area.height - 160);
            GUI.Box(content, GUIContent.none, _s.Panel);
            GUILayout.BeginArea(new Rect(content.x + 16, content.y + 12, content.width - 32, content.height - 24));
            switch (_tab)
            {
                case Tab.Overview: DrawOverview(); break;
                case Tab.Squad: DrawSquad(); break;
                case Tab.Transfers: DrawTransfers(); break;
                case Tab.Table: DrawTable(); break;
                case Tab.Schedule: DrawSchedule(); break;
                case Tab.News: DrawNews(); break;
            }
            GUILayout.EndArea();
        }

        private static string TabName(Tab t)
        {
            switch (t)
            {
                case Tab.Overview: return "Översikt";
                case Tab.Squad: return "Trupp";
                case Tab.Transfers: return "Transfers";
                case Tab.Table: return "Tabell";
                case Tab.Schedule: return "Schema";
                default: return "Nyheter";
            }
        }

        private void DrawOverview()
        {
            var team = _career.UserTeam;
            GUILayout.BeginHorizontal();

            GUILayout.BeginVertical(GUILayout.Width(560));
            GUILayout.Label("Nästa match", _s.H2);
            var f = _career.UserFixtureThisWeek;
            if (_career.SeasonFinished)
            {
                GUILayout.Label("Säsongen är färdigspelad. Avsluta den för att få prispengar och starta nästa.", _s.Body);
            }
            else if (f != null)
            {
                var opp = _career.GetTeam(f.TeamAId == team.Id ? f.TeamBId : f.TeamAId);
                var table = _career.GetTable();
                int oppPos = table.FindIndex(r => r.Team == opp) + 1;
                GUILayout.Label($"<b>{opp.Name}</b> (plats {oppPos}, styrka {opp.StrengthRating})", _s.BodyRich);
                var best = opp.MapSkill.OrderByDescending(kv => kv.Value).First();
                var worst = opp.MapSkill.OrderBy(kv => kv.Value).First();
                GUILayout.Label($"Scoutrapport: starkast på {best.Key}, svagast på {worst.Key}.", _s.Body);
                GUILayout.Label($"Din styrka: {team.StrengthRating}", _s.Body);
            }

            GUILayout.Space(18);
            GUILayout.Label("Träningsfokus den här veckan", _s.H2);
            GUILayout.BeginHorizontal();
            foreach (TrainingFocus focus in Enum.GetValues(typeof(TrainingFocus)))
            {
                if (GUILayout.Toggle(_career.Training == focus, TrainingName(focus), _s.Tab, GUILayout.Width(130)))
                    _career.Training = focus;
            }
            GUILayout.EndHorizontal();
            GUILayout.Label(TrainingHelp(_career.Training), _s.Small);

            GUILayout.Space(18);
            GUILayout.Label("Kartor", _s.H2);
            foreach (var kv in team.MapSkill.OrderByDescending(x => x.Value))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(kv.Key, _s.Body, GUILayout.Width(140));
                DrawBar(kv.Value, 300);
                GUILayout.Label(kv.Value.ToString(), _s.Body, GUILayout.Width(40));
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            GUILayout.Space(24);
            GUILayout.BeginVertical();
            GUILayout.Label("Senaste nytt", _s.H2);
            foreach (var n in _career.News.Take(9))
                GUILayout.Label($"<color=#8a9>V{n.Week}</color>  {n.Text}", _s.BodyRich);
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
        }

        private static string TrainingName(TrainingFocus f)
        {
            switch (f)
            {
                case TrainingFocus.Aim: return "Aim";
                case TrainingFocus.Tactics: return "Taktik";
                case TrainingFocus.Utility: return "Utility";
                default: return "Vila";
            }
        }

        private static string TrainingHelp(TrainingFocus f)
        {
            switch (f)
            {
                case TrainingFocus.Aim: return "Förbättrar aim och reflexer, främst hos unga spelare. Kostar lite moral.";
                case TrainingFocus.Tactics: return "Förbättrar spelförståelse och lagspel, och tränar upp lagets svagaste karta.";
                case TrainingFocus.Utility: return "Förbättrar granater och utility. Kostar lite moral.";
                default: return "Ingen utveckling, men moral och form går upp.";
            }
        }

        private void DrawSquad()
        {
            var team = _career.UserTeam;
            var starters = team.GetStarters();
            GUILayout.Label("Startfemman visas överst. Klicka \"Byt in\" för att flytta in en bänkspelare, och på ett namn för detaljer.", _s.Small);
            PlayerHeader(showTeam: false, showPrice: false);
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(340));
            foreach (var p in team.Players.OrderByDescending(x => starters.Contains(x)).ThenByDescending(x => x.Overall))
            {
                bool isStarter = starters.Contains(p);
                GUILayout.BeginHorizontal(_s.Row);
                if (GUILayout.Button(isStarter ? "Start" : "Byt in", _s.SmallButton, GUILayout.Width(70)))
                    ToggleStarter(team, p, starters);
                PlayerColumns(p, showTeam: false);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            if (_selectedPlayer != null && _selectedPlayer.TeamId == team.Id)
            {
                GUILayout.Space(10);
                DrawPlayerDetail(_selectedPlayer, own: true);
            }
        }

        private void ToggleStarter(Team team, Player p, IReadOnlyList<Player> starters)
        {
            var ids = starters.Select(x => x.Id).ToList();
            if (ids.Contains(p.Id))
            {
                Toast("Välj en bänkspelare för att byta in istället.");
                return;
            }
            // Replace the weakest starter with the same role, or the weakest overall.
            var replace = starters.Where(x => x.Role == p.Role).OrderBy(x => x.Overall).FirstOrDefault()
                          ?? starters.OrderBy(x => x.Overall).First();
            ids[ids.IndexOf(replace.Id)] = p.Id;
            team.StarterIds.Clear();
            team.StarterIds.AddRange(ids);
            Toast($"{p.Nickname} in, {replace.Nickname} ut.");
        }

        private void DrawTransfers()
        {
            var team = _career.UserTeam;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Sök:", _s.Body, GUILayout.Width(50));
            _transferFilter = GUILayout.TextField(_transferFilter, _s.Field, GUILayout.Width(200));
            GUILayout.Space(12);
            if (GUILayout.Toggle(_transferRoleFilter == -1, "Alla", _s.Tab, GUILayout.Width(70))) _transferRoleFilter = -1;
            foreach (Role r in Enum.GetValues(typeof(Role)))
                if (GUILayout.Toggle(_transferRoleFilter == (int)r, RoleName(r), _s.Tab, GUILayout.Width(90))) _transferRoleFilter = (int)r;
            GUILayout.Space(12);
            _freeAgentsOnly = GUILayout.Toggle(_freeAgentsOnly, "Bara free agents", _s.Tab, GUILayout.Width(170));
            GUILayout.FlexibleSpace();
            GUILayout.Label($"Trupp {team.Players.Count}/{Team.MaxRoster}", _s.Body);
            GUILayout.EndHorizontal();

            PlayerHeader(showTeam: true, showPrice: true);
            var listings = _career.Market.Listings(team.Id)
                .Where(l => _transferRoleFilter < 0 || (int)l.Player.Role == _transferRoleFilter)
                .Where(l => !_freeAgentsOnly || l.Owner == null)
                .Where(l => string.IsNullOrEmpty(_transferFilter) ||
                            l.Player.Nickname.IndexOf(_transferFilter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            (l.Owner != null && l.Owner.Name.IndexOf(_transferFilter, StringComparison.OrdinalIgnoreCase) >= 0))
                .Take(80)
                .ToList();

            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(_selectedPlayer != null ? 330 : 560));
            foreach (var l in listings)
            {
                GUILayout.BeginHorizontal(_s.Row);
                GUILayout.Space(78);
                PlayerColumns(l.Player, showTeam: true);
                GUILayout.Label(l.Owner == null ? $"FA · {l.Fee / 1000}k" : $"{l.Fee / 1000}k", _s.Body, GUILayout.Width(90));
                GUILayout.Label($"{l.SalaryDemand:N0}/v", _s.Body, GUILayout.Width(90));
                if (GUILayout.Button(l.Owner == null ? "Värva" : "Köp", _s.SmallButton, GUILayout.Width(70)))
                {
                    _career.Market.TryBuy(l.Player, out var msg);
                    Toast(msg);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            if (_selectedPlayer != null && _selectedPlayer.TeamId != team.Id)
            {
                GUILayout.Space(10);
                DrawPlayerDetail(_selectedPlayer, own: false);
            }
        }

        private void PlayerHeader(bool showTeam, bool showPrice)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Space(78);
            GUILayout.Label("Spelare", _s.ColHead, GUILayout.Width(170));
            if (showTeam) GUILayout.Label("Lag", _s.ColHead, GUILayout.Width(70));
            GUILayout.Label("Roll", _s.ColHead, GUILayout.Width(80));
            GUILayout.Label("Ålder", _s.ColHead, GUILayout.Width(50));
            GUILayout.Label("OVR", _s.ColHead, GUILayout.Width(50));
            GUILayout.Label("Aim", _s.ColHead, GUILayout.Width(45));
            GUILayout.Label("Ref", _s.ColHead, GUILayout.Width(45));
            GUILayout.Label("Spf", _s.ColHead, GUILayout.Width(45));
            GUILayout.Label("Util", _s.ColHead, GUILayout.Width(45));
            GUILayout.Label("Lag", _s.ColHead, GUILayout.Width(45));
            GUILayout.Label("Nerv", _s.ColHead, GUILayout.Width(45));
            GUILayout.Label("Form", _s.ColHead, GUILayout.Width(55));
            GUILayout.Label("Rating", _s.ColHead, GUILayout.Width(60));
            if (!showPrice)
            {
                GUILayout.Label("Lön/v", _s.ColHead, GUILayout.Width(80));
                GUILayout.Label("Kontrakt", _s.ColHead, GUILayout.Width(80));
            }
            else
            {
                GUILayout.Label("Pris", _s.ColHead, GUILayout.Width(90));
                GUILayout.Label("Lönekrav", _s.ColHead, GUILayout.Width(90));
            }
            GUILayout.EndHorizontal();
        }

        private void PlayerColumns(Player p, bool showTeam)
        {
            if (GUILayout.Button($"{p.Nickname} <color=#789>{Flag(p.Nationality)}</color>", _s.LinkButton, GUILayout.Width(170)))
                _selectedPlayer = _selectedPlayer == p ? null : p;
            if (showTeam) GUILayout.Label(p.IsFreeAgent ? "—" : _career.GetTeam(p.TeamId).Tag, _s.Body, GUILayout.Width(70));
            GUILayout.Label(RoleName(p.Role), _s.Body, GUILayout.Width(80));
            GUILayout.Label(p.Age.ToString(), _s.Body, GUILayout.Width(50));
            GUILayout.Label($"<b>{p.Overall}</b>", _s.BodyRich, GUILayout.Width(50));
            Attr(p.Aim); Attr(p.Reflexes); Attr(p.GameSense); Attr(p.Utility); Attr(p.Teamwork); Attr(p.Composure);
            GUILayout.Label(FormText(p.Form), _s.BodyRich, GUILayout.Width(55));
            GUILayout.Label(p.SeasonMaps > 0 ? p.SeasonRating.ToString("0.00") : "–", _s.Body, GUILayout.Width(60));
            if (!showTeam)
            {
                GUILayout.Label($"{p.Salary:N0}", _s.Body, GUILayout.Width(80));
                GUILayout.Label(p.ContractWeeksLeft <= 4 ? $"<color=#e86>{p.ContractWeeksLeft} v</color>" : $"{p.ContractWeeksLeft} v", _s.BodyRich, GUILayout.Width(80));
            }
        }

        private void Attr(int v)
        {
            string c = v >= 80 ? "#7e7" : v >= 65 ? "#dd8" : v >= 50 ? "#ccc" : "#e77";
            GUILayout.Label($"<color={c}>{v}</color>", _s.BodyRich, GUILayout.Width(45));
        }

        private static string FormText(double form)
        {
            if (form > 0.35) return "<color=#7e7>▲▲</color>";
            if (form > 0.1) return "<color=#7e7>▲</color>";
            if (form < -0.35) return "<color=#e77>▼▼</color>";
            if (form < -0.1) return "<color=#e77>▼</color>";
            return "<color=#aaa>●</color>";
        }

        private void DrawPlayerDetail(Player p, bool own)
        {
            GUILayout.BeginVertical(_s.Card);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>{p.DisplayName}</b>  ·  {p.Nationality}  ·  {p.Age} år  ·  {RoleName(p.Role)}", _s.BodyRich);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Stäng", _s.SmallButton, GUILayout.Width(80))) _selectedPlayer = null;
            GUILayout.EndHorizontal();
            GUILayout.Label($"Overall {p.Overall} · Potential ~{RoundPotential(p)} · Moral {p.Morale} · Marknadsvärde {p.MarketValue:N0} cr", _s.Body);
            GUILayout.Label(p.SeasonMaps > 0
                ? $"Säsong: {p.SeasonMaps} kartor, {p.SeasonKills}-{p.SeasonDeaths} K-D, rating {p.SeasonRating:0.00}"
                : "Inga matcher den här säsongen.", _s.Body);
            if (own && _selectedPlayer != null)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button($"Förläng 28 v ({p.SalaryDemand:N0}/v)", _s.Button, GUILayout.Width(280)))
                {
                    _career.TryRenew(p, 28, out var msg);
                    Toast(msg);
                }
                if (GUILayout.Button($"Sälj (~{p.MarketValue * 9 / 10 / 1000}k)", _s.Button, GUILayout.Width(180)))
                {
                    if (_career.Market.TrySell(p, out var msg)) _selectedPlayer = null;
                    Toast(msg);
                }
                if (GUILayout.Button("Släpp", _s.Button, GUILayout.Width(120)))
                {
                    if (_career.Market.TryRelease(p, out var msg)) _selectedPlayer = null;
                    Toast(msg);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        /// <summary>The scouts only know potential roughly.</summary>
        private static int RoundPotential(Player p) => (p.Potential + 2) / 5 * 5;

        private void DrawTable()
        {
            GUILayout.Label("Ligatabell", _s.H2);
            GUILayout.BeginHorizontal();
            GUILayout.Label("#", _s.ColHead, GUILayout.Width(30));
            GUILayout.Label("Lag", _s.ColHead, GUILayout.Width(260));
            GUILayout.Label("S", _s.ColHead, GUILayout.Width(50));
            GUILayout.Label("V", _s.ColHead, GUILayout.Width(50));
            GUILayout.Label("F", _s.ColHead, GUILayout.Width(50));
            GUILayout.Label("Rundor", _s.ColHead, GUILayout.Width(100));
            GUILayout.Label("+/-", _s.ColHead, GUILayout.Width(60));
            GUILayout.Label("Poäng", _s.ColHead, GUILayout.Width(60));
            GUILayout.Label("Styrka", _s.ColHead, GUILayout.Width(60));
            GUILayout.EndHorizontal();
            int pos = 1;
            foreach (var r in _career.GetTable())
            {
                GUILayout.BeginHorizontal(_s.Row);
                string name = r.Team.IsUserControlled ? $"<color=#fc6><b>{r.Team.Name}</b></color>" : r.Team.Name;
                GUILayout.Label(pos.ToString(), _s.Body, GUILayout.Width(30));
                GUILayout.Label(name, _s.BodyRich, GUILayout.Width(260));
                GUILayout.Label(r.Played.ToString(), _s.Body, GUILayout.Width(50));
                GUILayout.Label(r.Wins.ToString(), _s.Body, GUILayout.Width(50));
                GUILayout.Label(r.Losses.ToString(), _s.Body, GUILayout.Width(50));
                GUILayout.Label($"{r.RoundsFor}-{r.RoundsAgainst}", _s.Body, GUILayout.Width(100));
                GUILayout.Label(r.RoundDiff.ToString("+0;-0;0"), _s.Body, GUILayout.Width(60));
                GUILayout.Label($"<b>{r.Points}</b>", _s.BodyRich, GUILayout.Width(60));
                GUILayout.Label(r.Team.StrengthRating.ToString(), _s.Body, GUILayout.Width(60));
                GUILayout.EndHorizontal();
                pos++;
            }
            if (_career.History.Count > 0)
            {
                GUILayout.Space(16);
                GUILayout.Label("Historik", _s.H2);
                foreach (var h in _career.History) GUILayout.Label(h, _s.Body);
            }
        }

        private void DrawSchedule()
        {
            var team = _career.UserTeam;
            _scroll = GUILayout.BeginScrollView(_scroll);
            foreach (var f in _career.Fixtures.Where(x => x.TeamAId == team.Id || x.TeamBId == team.Id).OrderBy(x => x.Week))
            {
                var a = _career.GetTeam(f.TeamAId);
                var b = _career.GetTeam(f.TeamBId);
                GUILayout.BeginHorizontal(_s.Row);
                GUILayout.Label($"Vecka {f.Week}", _s.Body, GUILayout.Width(100));
                GUILayout.Label($"{a.Name} – {b.Name}", _s.Body, GUILayout.Width(420));
                if (f.Played)
                {
                    bool won = f.Result.Winner == team;
                    GUILayout.Label($"<color={(won ? "#7e7" : "#e77")}>{f.Result.ScoreA}-{f.Result.ScoreB}</color>  {f.Result.Map}", _s.BodyRich, GUILayout.Width(220));
                    if (GUILayout.Button("Se repris", _s.SmallButton, GUILayout.Width(110)))
                    {
                        StartReplay(f.Result);
                        _shownRounds = f.Result.Rounds.Count;
                    }
                }
                else if (f.Week == _career.Week)
                {
                    GUILayout.Label("<color=#fc6>Den här veckan</color>", _s.BodyRich, GUILayout.Width(220));
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }

        private void DrawNews()
        {
            _scroll = GUILayout.BeginScrollView(_scroll);
            foreach (var n in _career.News)
                GUILayout.Label($"<color=#8a9>S{n.Season} V{n.Week}</color>  {n.Text}", _s.BodyRich);
            GUILayout.EndScrollView();
        }

        // ---------------------------------------------------------------- Match replay

        private void StartReplay(MatchResult result)
        {
            _match = result;
            _shownRounds = 0;
            _nextRoundAt = Time.time + 1.5f;
            _roundScroll = Vector2.zero;
            _screen = Screen.Match;
        }

        private void DrawMatch(Rect area)
        {
            var m = _match;
            int scoreA = _shownRounds == 0 ? 0 : m.Rounds[_shownRounds - 1].ScoreA;
            int scoreB = _shownRounds == 0 ? 0 : m.Rounds[_shownRounds - 1].ScoreB;
            bool done = _shownRounds >= m.Rounds.Count;

            // Scoreboard
            GUI.Box(new Rect(0, 0, area.width, 120), GUIContent.none, _s.Header);
            GUI.Label(new Rect(0, 14, area.width / 2 - 90, 60), m.TeamA.Name, _s.ScoreTeamRight);
            GUI.Label(new Rect(area.width / 2 - 90, 6, 180, 70), $"{scoreA} : {scoreB}", _s.Score);
            GUI.Label(new Rect(area.width / 2 + 90, 14, area.width / 2 - 90, 60), m.TeamB.Name, _s.ScoreTeamLeft);
            string status = done ? $"Slut · {m.Winner.Name} vinner" : _shownRounds == 0 ? "Mapveto" : $"Runda {_shownRounds}";
            GUI.Label(new Rect(0, 76, area.width, 30), $"{m.Map} · {status}", _s.Center);

            // Left: veto + round log
            var left = new Rect(24, 136, 760, area.height - 220);
            GUI.Box(left, GUIContent.none, _s.Panel);
            GUILayout.BeginArea(new Rect(left.x + 14, left.y + 10, left.width - 28, left.height - 20));
            GUILayout.Label("Veto: " + string.Join(" · ", m.VetoLog), _s.Small);
            GUILayout.Space(6);
            _roundScroll = GUILayout.BeginScrollView(_roundScroll);
            for (int i = 0; i < _shownRounds; i++)
            {
                var r = m.Rounds[i];
                if (i == 12) GUILayout.Label("— Halvtid, lagen byter sida —", _s.Center);
                if (i == 24) GUILayout.Label("— Övertid —", _s.Center);
                bool userPlays = m.TeamA.IsUserControlled || m.TeamB.IsUserControlled;
                string col = !userPlays ? "#ddd" : r.Winner.IsUserControlled ? "#7e7" : "#e88";
                GUILayout.Label($"<color={col}>{r.Describe(m.TeamA, m.TeamB)}</color>  <color=#789>{BuyText(r.BuyA)} vs {BuyText(r.BuyB)}</color>", _s.BodyRich);
                if (i == _shownRounds - 1)
                    GUILayout.Label("    " + string.Join("   ", r.Kills.Select(k => k.ToString())), _s.Small);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            // Right: live scoreboard
            var right = new Rect(800, 136, area.width - 824, area.height - 220);
            GUI.Box(right, GUIContent.none, _s.Panel);
            GUILayout.BeginArea(new Rect(right.x + 14, right.y + 10, right.width - 28, right.height - 20));
            DrawLiveStats(m.TeamA);
            GUILayout.Space(14);
            DrawLiveStats(m.TeamB);
            if (done)
            {
                GUILayout.Space(14);
                var mvp = m.Mvp;
                GUILayout.Label($"MVP: <b>{mvp.Player.Nickname}</b> ({mvp.Team.Tag}) · {mvp.Kills}-{mvp.Deaths} · rating {mvp.Rating:0.00}", _s.BodyRich);
            }
            GUILayout.EndArea();

            // Controls
            float y = area.height - 70;
            if (!done)
            {
                if (GUI.Button(new Rect(24, y, 140, 44), "1x", _s.Button)) _secondsPerRound = 1.2f;
                if (GUI.Button(new Rect(174, y, 140, 44), "4x", _s.Button)) _secondsPerRound = 0.3f;
                if (GUI.Button(new Rect(324, y, 200, 44), "Hoppa till slut", _s.Button)) _shownRounds = m.Rounds.Count;
            }
            if (GUI.Button(new Rect(area.width - 300, y, 276, 44), "Tillbaka till klubben →", _s.PrimaryButton))
            {
                _shownRounds = m.Rounds.Count;
                _screen = Screen.Hub;
                _tab = Tab.Overview;
            }
        }

        private void DrawLiveStats(Team t)
        {
            GUILayout.Label($"<b>{t.Name}</b>", _s.BodyRich);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Spelare", _s.ColHead, GUILayout.Width(160));
            GUILayout.Label("K", _s.ColHead, GUILayout.Width(45));
            GUILayout.Label("D", _s.ColHead, GUILayout.Width(45));
            GUILayout.Label("+/-", _s.ColHead, GUILayout.Width(50));
            GUILayout.Label("HS", _s.ColHead, GUILayout.Width(45));
            GUILayout.EndHorizontal();
            var rounds = _match.Rounds.Take(_shownRounds).ToList();
            foreach (var s in _match.Stats.Where(x => x.Team == t))
            {
                int k = rounds.Sum(r => r.Kills.Count(e => e.Killer == s.Player));
                int d = rounds.Sum(r => r.Kills.Count(e => e.Victim == s.Player));
                int hs = rounds.Sum(r => r.Kills.Count(e => e.Killer == s.Player && e.Headshot));
                GUILayout.BeginHorizontal(_s.Row);
                GUILayout.Label($"{s.Player.Nickname} <color=#789>{RoleShort(s.Player.Role)}</color>", _s.BodyRich, GUILayout.Width(160));
                GUILayout.Label(k.ToString(), _s.Body, GUILayout.Width(45));
                GUILayout.Label(d.ToString(), _s.Body, GUILayout.Width(45));
                GUILayout.Label((k - d).ToString("+0;-0;0"), _s.Body, GUILayout.Width(50));
                GUILayout.Label(hs.ToString(), _s.Body, GUILayout.Width(45));
                GUILayout.EndHorizontal();
            }
        }

        // ---------------------------------------------------------------- Helpers

        private void DrawBar(int value, float width)
        {
            var r = GUILayoutUtility.GetRect(width, 18, GUILayout.Width(width));
            GUI.Box(new Rect(r.x, r.y + 4, width, 12), GUIContent.none, _s.BarBack);
            GUI.Box(new Rect(r.x, r.y + 4, width * value / 100f, 12), GUIContent.none, _s.BarFill);
        }

        private static string BuyText(BuyType b)
        {
            switch (b)
            {
                case BuyType.Pistol: return "pistol";
                case BuyType.Eco: return "eco";
                case BuyType.Force: return "force";
                default: return "full";
            }
        }

        public static string RoleName(Role r)
        {
            switch (r)
            {
                case Role.Entry: return "Entry";
                case Role.Awper: return "AWP";
                case Role.Support: return "Support";
                case Role.Lurker: return "Lurker";
                default: return "IGL";
            }
        }

        private static string RoleShort(Role r) => r == Role.Awper ? "AWP" : r == Role.Igl ? "IGL" : r.ToString().Substring(0, 3).ToUpperInvariant();

        private static string Flag(string nation)
        {
            switch (nation)
            {
                case "Sverige": return "SE";
                case "Danmark": return "DK";
                case "Finland": return "FI";
                case "Norge": return "NO";
                case "Polen": return "PL";
                case "Frankrike": return "FR";
                case "Brasilien": return "BR";
                case "Ukraina": return "UA";
                case "Tyskland": return "DE";
                case "USA": return "US";
                default: return "";
            }
        }

        public static Color TeamColor(Team t)
        {
            // Stable colour per team from its tag.
            int h = 0;
            foreach (char c in t.Tag) h = h * 31 + c;
            float hue = Mathf.Abs(h % 360) / 360f;
            return Color.HSVToRGB(hue, 0.65f, 0.9f);
        }
    }
}
