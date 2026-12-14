using System;
using System.Collections.Generic;
using System.Linq;

namespace CSManager.Core
{
    public enum TrainingFocus { Aim, Tactics, Utility, Rest }

    public class Fixture
    {
        public int Week;
        public int TeamAId;
        public int TeamBId;
        public MatchResult Result;
        public bool Played => Result != null;
    }

    public class TableRow
    {
        public Team Team;
        public int Played, Wins, Losses, RoundsFor, RoundsAgainst;
        public int RoundDiff => RoundsFor - RoundsAgainst;
        public int Points => Wins * 3;
    }

    public class NewsItem
    {
        public int Season;
        public int Week;
        public string Text;
        public override string ToString() => $"S{Season} V{Week}: {Text}";
    }

    /// <summary>The whole save game: league, teams, players, schedule and the user's club.</summary>
    public class Career
    {
        public const int WinPrize = 6000;
        public static readonly int[] SeasonPrizes = { 300000, 180000, 120000, 80000, 50000, 35000, 25000, 15000 };

        public int Seed;
        public int Season = 1;
        public int Week = 1;
        public int NextPlayerId = 1;
        public int UserTeamId;
        public TrainingFocus Training = TrainingFocus.Tactics;

        public readonly List<Team> Teams = new List<Team>();
        public readonly List<Player> Players = new List<Player>();
        public readonly List<Fixture> Fixtures = new List<Fixture>();
        public readonly List<NewsItem> News = new List<NewsItem>();
        /// <summary>Final tables of finished seasons, champion first.</summary>
        public readonly List<string> History = new List<string>();

        public readonly Rng Rng;
        public readonly TransferMarket Market;

        public Career(int seed)
        {
            Seed = seed;
            Rng = new Rng(seed);
            Market = new TransferMarket(this);
            WorldGenerator.Populate(this, Rng);
            BuildSchedule();
        }

        public Team UserTeam => Teams[UserTeamId];
        public int TotalWeeks => (Teams.Count - 1) * 2;
        public bool SeasonFinished => Fixtures.All(f => f.Played);
        public IEnumerable<Player> FreeAgents => Players.Where(p => p.IsFreeAgent);

        public Team GetTeam(int id) => Teams[id];

        public void ChooseUserTeam(int teamId)
        {
            foreach (var t in Teams) t.IsUserControlled = false;
            UserTeamId = teamId;
            UserTeam.IsUserControlled = true;
            AddNews($"Du har tagit över som manager för {UserTeam.Name}. Styrelsen förväntar sig en placering bland de fyra bästa.");
        }

        public void AddNews(string text) => News.Insert(0, new NewsItem { Season = Season, Week = Week, Text = text });

        /// <summary>Double round-robin with the circle method.</summary>
        public void BuildSchedule()
        {
            Fixtures.Clear();
            var ids = Teams.Select(t => t.Id).ToList();
            Rng.Shuffle(ids);
            int n = ids.Count;
            int roundsPerLeg = n - 1;
            for (int r = 0; r < roundsPerLeg; r++)
            {
                for (int i = 0; i < n / 2; i++)
                {
                    int a = ids[i], b = ids[n - 1 - i];
                    Fixtures.Add(new Fixture { Week = r + 1, TeamAId = a, TeamBId = b });
                    Fixtures.Add(new Fixture { Week = r + 1 + roundsPerLeg, TeamAId = b, TeamBId = a });
                }
                // rotate all but the first
                int last = ids[n - 1];
                ids.RemoveAt(n - 1);
                ids.Insert(1, last);
            }
        }

        public Fixture UserFixtureThisWeek =>
            Fixtures.FirstOrDefault(f => f.Week == Week && (f.TeamAId == UserTeamId || f.TeamBId == UserTeamId));

        public List<TableRow> GetTable()
        {
            var rows = Teams.ToDictionary(t => t.Id, t => new TableRow { Team = t });
            foreach (var f in Fixtures.Where(x => x.Played))
            {
                var ra = rows[f.TeamAId];
                var rb = rows[f.TeamBId];
                ra.Played++; rb.Played++;
                ra.RoundsFor += f.Result.ScoreA; ra.RoundsAgainst += f.Result.ScoreB;
                rb.RoundsFor += f.Result.ScoreB; rb.RoundsAgainst += f.Result.ScoreA;
                if (f.Result.Winner.Id == f.TeamAId) { ra.Wins++; rb.Losses++; } else { rb.Wins++; ra.Losses++; }
            }
            return rows.Values.OrderByDescending(r => r.Points).ThenByDescending(r => r.RoundDiff).ThenByDescending(r => r.RoundsFor).ToList();
        }

        /// <summary>
        /// Plays every fixture of the current week, then runs the weekly update.
        /// Returns the user's match (null if the user had no match).
        /// </summary>
        public MatchResult PlayWeek()
        {
            if (SeasonFinished) return null;
            MatchResult userMatch = null;
            var sim = new MatchSimulator(Rng);
            EnsureUserCanField();
            foreach (var f in Fixtures.Where(x => x.Week == Week && !x.Played))
            {
                var a = GetTeam(f.TeamAId);
                var b = GetTeam(f.TeamBId);
                f.Result = sim.Simulate(a, b);
                ApplyMatchEffects(f.Result);
                if (a.IsUserControlled || b.IsUserControlled) userMatch = f.Result;
            }

            if (userMatch != null)
            {
                bool won = userMatch.Winner == UserTeam;
                var opp = userMatch.TeamA == UserTeam ? userMatch.TeamB : userMatch.TeamA;
                AddNews($"{(won ? "Seger" : "Förlust")} mot {opp.Name} på {userMatch.Map}, {userMatch.ScoreA}-{userMatch.ScoreB}. MVP: {userMatch.Mvp.Player.Nickname} ({userMatch.Mvp.Rating:0.00}).");
            }

            WeeklyUpdate();
            // The season is closed explicitly with EndSeason() so the UI can show the final table first.
            if (Week < TotalWeeks) Week++;
            return userMatch;
        }

        /// <summary>If contracts ran out and the user has fewer than five players, the board signs cheap free agents.</summary>
        private void EnsureUserCanField()
        {
            var team = UserTeam;
            while (team.Players.Count < Team.StartersCount)
            {
                var fa = FreeAgents.OrderBy(p => p.SalaryDemand).ThenByDescending(p => p.Overall).FirstOrDefault()
                         ?? WorldGenerator.CreatePlayer(this, Rng, Role.Support, 52, 18);
                if (!Players.Contains(fa)) Players.Add(fa);
                fa.TeamId = team.Id;
                fa.Salary = fa.SalaryDemand;
                fa.ContractWeeksLeft = 14;
                team.Players.Add(fa);
                AddNews($"Truppen var för liten, så styrelsen skrev nödkontrakt med {fa.Nickname} ({fa.Overall}).");
            }
        }

        private void ApplyMatchEffects(MatchResult r)
        {
            r.Winner.Budget += WinPrize;
            foreach (var s in r.Stats)
            {
                var p = s.Player;
                double rating = s.Rating;
                p.SeasonMaps++;
                p.SeasonRounds += s.RoundsPlayed;
                p.SeasonKills += s.Kills;
                p.SeasonDeaths += s.Deaths;
                p.SeasonRatingSum += rating;
                p.Form = MathUtil.Clamp(p.Form * 0.6 + (rating - 1.0) * 0.8 + (p.Morale - 60) / 400.0, -1, 1);
                p.Morale = MathUtil.Clamp(p.Morale + (s.Team == r.Winner ? 4 : -3), 0, 100);
            }
            // Reputation shifts a little with results, more for upsets.
            int diff = r.Loser.StrengthRating - r.Winner.StrengthRating;
            r.Winner.Reputation = MathUtil.Clamp(r.Winner.Reputation + (diff > 3 ? 2 : 1), 1, 99);
            r.Loser.Reputation = MathUtil.Clamp(r.Loser.Reputation - (diff > 3 ? 2 : 0), 1, 99);
        }

        private void WeeklyUpdate()
        {
            // Finances
            foreach (var t in Teams)
            {
                int sponsor = 3000 + t.Reputation * 110;
                t.Budget += sponsor - t.WeeklyWages;
            }

            ApplyTraining();
            UpdateContracts();
            Market.RunAiWeek();
            Market.ClearWeeklyRefusals();

            if (UserTeam.Budget < 0)
                AddNews($"Varning: kassan är negativ ({UserTeam.Budget:N0} cr). Sälj spelare eller sänk lönerna.");
        }

        private void ApplyTraining()
        {
            foreach (var p in UserTeam.Players)
            {
                if (Training == TrainingFocus.Rest)
                {
                    p.Morale = MathUtil.Clamp(p.Morale + 5, 0, 100);
                    p.Form = MathUtil.Clamp(p.Form + 0.08, -1, 1);
                    continue;
                }
                p.Morale = MathUtil.Clamp(p.Morale - 1, 0, 100);
                bool canGrow = p.Overall < p.Potential;
                double chance = canGrow ? (p.Age <= 23 ? 0.35 : 0.2) : 0.04;
                if (!Rng.Chance(chance)) continue;
                switch (Training)
                {
                    case TrainingFocus.Aim:
                        if (Rng.Chance(0.5)) p.Aim = Math.Min(99, p.Aim + 1); else p.Reflexes = Math.Min(99, p.Reflexes + 1);
                        break;
                    case TrainingFocus.Tactics:
                        if (Rng.Chance(0.5)) p.GameSense = Math.Min(99, p.GameSense + 1); else p.Teamwork = Math.Min(99, p.Teamwork + 1);
                        break;
                    case TrainingFocus.Utility:
                        p.Utility = Math.Min(99, p.Utility + 1);
                        break;
                }
            }
            // Map practice: tactics training sharpens the user's weakest map.
            if (Training == TrainingFocus.Tactics)
            {
                var weakest = UserTeam.MapSkill.OrderBy(kv => kv.Value).First().Key;
                UserTeam.MapSkill[weakest] = Math.Min(95, UserTeam.MapSkill[weakest] + 1);
            }
        }

        private void UpdateContracts()
        {
            foreach (var t in Teams)
            {
                foreach (var p in t.Players.ToList())
                {
                    p.ContractWeeksLeft--;
                    if (t.IsUserControlled && p.ContractWeeksLeft == 4)
                        AddNews($"{p.Nickname}s kontrakt går ut om 4 veckor. Förläng under Truppen.");
                    if (p.ContractWeeksLeft > 0) continue;
                    if (!t.IsUserControlled && Rng.Chance(0.7) && p.Age < 33)
                    {
                        p.ContractWeeksLeft = Rng.Range(14, 43);
                        p.Salary = p.SalaryDemand;
                        continue;
                    }
                    Market.MakeFreeAgent(p, t);
                    AddNews($"{p.Nickname} lämnar {t.Name} som free agent när kontraktet gått ut.");
                }
            }
        }

        public void EndSeason()
        {
            var table = GetTable();
            for (int i = 0; i < table.Count; i++)
            {
                var t = table[i].Team;
                t.Budget += i < SeasonPrizes.Length ? SeasonPrizes[i] : 0;
                t.Reputation = MathUtil.Clamp(t.Reputation + (4 - i), 1, 99);
            }
            int userPos = table.FindIndex(r => r.Team.IsUserControlled) + 1;
            History.Add($"Säsong {Season}: 1. {table[0].Team.Name}, 2. {table[1].Team.Name}, 3. {table[2].Team.Name}. Ditt lag: {userPos}:a.");
            AddNews($"Säsong {Season} är slut! {table[0].Team.Name} vann ligan. {UserTeam.Name} slutade {userPos}:a och fick {(userPos - 1 < SeasonPrizes.Length ? SeasonPrizes[userPos - 1] : 0):N0} cr i prispengar.");

            // Aging and development
            foreach (var p in Players)
            {
                p.Age++;
                if (p.Age <= 23) Grow(p, Rng.Range(1, 4));
                else if (p.Age <= 27) Grow(p, Rng.Range(0, 2));
                else if (p.Age >= 30) Grow(p, -Rng.Range(1, 3));
                p.ResetSeasonStats();
            }
            // Retirements among old free agents, and a new crop of youngsters.
            foreach (var old in Players.Where(p => p.IsFreeAgent && p.Age >= 33).ToList()) Players.Remove(old);
            for (int i = 0; i < 8; i++)
            {
                var kid = WorldGenerator.CreatePlayer(this, Rng, Rng.Pick(WorldGenerator.CoreRoles), Rng.Range(50, 66), Rng.Range(16, 19));
                kid.ContractWeeksLeft = 0;
                Players.Add(kid);
            }

            Season++;
            Week = 1;
            BuildSchedule();
            AddNews($"Säsong {Season} börjar. Nya talanger finns på transfermarknaden.");
        }

        private void Grow(Player p, int amount)
        {
            if (amount > 0 && p.Overall >= p.Potential) amount = 0;
            for (int i = 0; i < Math.Abs(amount); i++)
            {
                int delta = Math.Sign(amount);
                switch (Rng.Range(0, 6))
                {
                    case 0: p.Aim = MathUtil.Clamp(p.Aim + delta, 1, 99); break;
                    case 1: p.Reflexes = MathUtil.Clamp(p.Reflexes + delta * (delta < 0 ? 2 : 1), 1, 99); break;
                    case 2: p.GameSense = MathUtil.Clamp(p.GameSense + delta, 1, 99); break;
                    case 3: p.Utility = MathUtil.Clamp(p.Utility + delta, 1, 99); break;
                    case 4: p.Teamwork = MathUtil.Clamp(p.Teamwork + delta, 1, 99); break;
                    default: p.Composure = MathUtil.Clamp(p.Composure + delta, 1, 99); break;
                }
            }
        }

        /// <summary>Offer the player a new contract at his current demand.</summary>
        public bool TryRenew(Player p, int weeks, out string message)
        {
            if (p.TeamId != UserTeamId) { message = "Spelaren tillhör inte ditt lag."; return false; }
            if (p.Morale < 35) { message = $"{p.Nickname} är missnöjd (moral {p.Morale}) och vägrar förlänga."; return false; }
            p.Salary = p.SalaryDemand;
            p.ContractWeeksLeft = weeks;
            message = $"{p.Nickname} förlängde {weeks} veckor för {p.Salary:N0} cr/vecka.";
            AddNews(message);
            return true;
        }
    }
}
