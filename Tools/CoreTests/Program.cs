using System;
using System.Collections.Generic;
using System.Linq;
using CSManager.Core;

namespace CSManager.Tests
{
    /// <summary>Small dependency-free test runner for the simulation core.</summary>
    public static class Program
    {
        private static int _failed;
        private static int _passed;

        public static int Main(string[] args)
        {
            Run("Världen genereras korrekt", WorldIsValid);
            Run("Matcher slutar med giltigt resultat", MatchScoresAreValid);
            Run("Samma seed ger samma match", SimulationIsDeterministic);
            Run("Starkare lag vinner oftare", StrongerTeamWinsMore);
            Run("Statistik är rimlig", StatsAreSane);
            Run("Schemat är dubbelserie", ScheduleIsDoubleRoundRobin);
            Run("Tre hela säsonger går att spela", ThreeSeasonsRun);
            Run("Transfers fungerar", TransfersWork);

            Console.WriteLine();
            Console.WriteLine($"{_passed} godkända, {_failed} misslyckade");
            if (args.Contains("--demo")) Demo();
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try { test(); _passed++; Console.WriteLine($"  OK   {name}"); }
            catch (Exception e) { _failed++; Console.WriteLine($"  FAIL {name}: {e.Message}\n{e.StackTrace}"); }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static void WorldIsValid()
        {
            var c = new Career(1);
            Assert(c.Teams.Count == 8, "8 lag");
            foreach (var t in c.Teams)
            {
                Assert(t.Players.Count == 6, $"{t.Name} har {t.Players.Count} spelare");
                Assert(t.GetStarters().Count == 5, "fem startande");
                Assert(t.MapSkill.Count == Maps.Pool.Count, "map skill per karta");
            }
            Assert(c.FreeAgents.Count() >= 20, "free agents finns");
            Assert(c.Players.Select(p => p.Nickname).Distinct().Count() == c.Players.Count, "unika nicknames");
        }

        private static void MatchScoresAreValid()
        {
            var c = new Career(2);
            var sim = new MatchSimulator(new Rng(3));
            for (int i = 0; i < 400; i++)
            {
                var r = sim.Simulate(c.Teams[i % 8], c.Teams[(i + 3) % 8]);
                int hi = Math.Max(r.ScoreA, r.ScoreB), lo = Math.Min(r.ScoreA, r.ScoreB);
                Assert(r.Rounds.Count == r.ScoreA + r.ScoreB, "rundantal = summa");
                if (hi == 13) Assert(lo <= 11, $"ogiltigt reguljärt resultat {hi}-{lo}");
                else
                {
                    Assert(hi > 13 && (hi - 12) % 3 == 1 && hi - lo >= 2 && hi - lo <= 4, $"ogiltigt OT-resultat {hi}-{lo}");
                }
                foreach (var round in r.Rounds)
                    Assert(round.Kills.Count <= 9, "max 9 kills per runda");
            }
        }

        private static void SimulationIsDeterministic()
        {
            var c1 = new Career(5);
            var c2 = new Career(5);
            var r1 = new MatchSimulator(new Rng(9)).Simulate(c1.Teams[0], c1.Teams[1]);
            var r2 = new MatchSimulator(new Rng(9)).Simulate(c2.Teams[0], c2.Teams[1]);
            Assert(r1.ScoreA == r2.ScoreA && r1.ScoreB == r2.ScoreB && r1.Map == r2.Map, "deterministisk");
        }

        private static void StrongerTeamWinsMore()
        {
            var c = new Career(7);
            var strong = c.Teams.OrderByDescending(t => t.StrengthRating).First();
            var weak = c.Teams.OrderBy(t => t.StrengthRating).First();
            var sim = new MatchSimulator(new Rng(11));
            int wins = 0, n = 500;
            for (int i = 0; i < n; i++) if (sim.Simulate(strong, weak).Winner == strong) wins++;
            double pct = (double)wins / n;
            Console.WriteLine($"       {strong.Tag} ({strong.StrengthRating}) vs {weak.Tag} ({weak.StrengthRating}): {pct:P0} vinster");
            Assert(pct > 0.6 && pct < 0.97, $"vinstprocent {pct:P0} utanför rimligt intervall");
        }

        private static void StatsAreSane()
        {
            var c = new Career(13);
            var sim = new MatchSimulator(new Rng(17));
            int rounds = 0, kills = 0, ctWins = 0, ot = 0, clutches = 0, planted = 0;
            var buys = new Dictionary<BuyType, int>();
            var vsFull = new Dictionary<BuyType, int>();
            var vsFullWins = new Dictionary<BuyType, int>();
            double ratingSum = 0; int ratingN = 0;
            for (int i = 0; i < 1000; i++)
            {
                var r = sim.Simulate(c.Teams[i % 8], c.Teams[(i + 1 + i / 8) % 8 == i % 8 ? (i + 2) % 8 : (i + 1 + i / 8) % 8]);
                if (r.Rounds.Count > 24) ot++;
                foreach (var rr in r.Rounds)
                {
                    rounds++; kills += rr.Kills.Count;
                    if (rr.WinnerSide == Side.CT) ctWins++;
                    if (rr.Clutcher != null) clutches++;
                    if (rr.BombPlanted) planted++;
                    buys[rr.BuyA] = buys.TryGetValue(rr.BuyA, out var v) ? v + 1 : 1;
                    if (rr.BuyB == BuyType.Full && rr.BuyA != BuyType.Pistol)
                    {
                        var key = rr.BuyA;
                        vsFull[key] = vsFull.TryGetValue(key, out var n) ? n + 1 : 1;
                        if (rr.Winner == r.TeamA) vsFullWins[key] = vsFullWins.TryGetValue(key, out var w) ? w + 1 : 1;
                    }
                }
                foreach (var s in r.Stats) { ratingSum += s.Rating; ratingN++; }
            }
            double kpr = (double)kills / rounds;
            double ct = (double)ctWins / rounds;
            double avgRating = ratingSum / ratingN;
            Console.WriteLine($"       kills/runda {kpr:0.00}, CT-vinst {ct:P1}, OT {ot / 10.0:0.0}%, clutch {100.0 * clutches / rounds:0.0}%, plant {100.0 * planted / rounds:0}%, snittrating {avgRating:0.00}, köp {string.Join(" ", buys.Select(kv => kv.Key + ":" + kv.Value * 100 / rounds + "%"))}");
            Console.WriteLine("       vinst mot fullköp: " + string.Join(" ", vsFull.Select(kv => kv.Key + ":" + (vsFullWins.TryGetValue(kv.Key, out var w) ? w : 0) * 100 / kv.Value + "%")));
            Assert(kpr > 6 && kpr < 9.5, "kills per runda");
            Assert(ct > 0.45 && ct < 0.6, "CT-vinst");
            Assert(avgRating > 0.85 && avgRating < 1.15, "snittrating nära 1.00");
        }

        private static void ScheduleIsDoubleRoundRobin()
        {
            var c = new Career(21);
            Assert(c.Fixtures.Count == 56, "56 matcher");
            for (int w = 1; w <= c.TotalWeeks; w++)
            {
                var ids = c.Fixtures.Where(f => f.Week == w).SelectMany(f => new[] { f.TeamAId, f.TeamBId }).ToList();
                Assert(ids.Count == 8 && ids.Distinct().Count() == 8, $"vecka {w}: alla lag spelar en gång");
            }
            foreach (var a in c.Teams) foreach (var b in c.Teams)
                if (a != b) Assert(c.Fixtures.Count(f => f.TeamAId == a.Id && f.TeamBId == b.Id) == 1, "varje par möts hemma och borta");
        }

        private static void ThreeSeasonsRun()
        {
            var c = new Career(31);
            c.ChooseUserTeam(4);
            int startBudget = c.UserTeam.Budget;
            for (int s = 0; s < 3; s++)
            {
                for (int w = 0; w < c.TotalWeeks; w++)
                {
                    var m = c.PlayWeek();
                    Assert(m != null, "användaren spelar varje vecka");
                }
                Assert(c.SeasonFinished, "säsongen klar");
                var table = c.GetTable();
                Console.WriteLine($"       S{c.Season}: etta {table[0].Team.Tag} {table[0].Wins}-{table[0].Losses}, jumbo {table[7].Team.Tag} {table[7].Wins}-{table[7].Losses}, budget {string.Join(" ", c.Teams.Select(t => t.Tag + ":" + t.Budget / 1000 + "k"))}");
                c.EndSeason();
                foreach (var t in c.Teams)
                    Assert(t.Players.Count >= 5 || t.IsUserControlled, $"{t.Name} har minst fem spelare");
            }
            Assert(c.Season == 4, "säsong 4");
        }

        private static void TransfersWork()
        {
            var c = new Career(41);
            c.ChooseUserTeam(7);
            var user = c.UserTeam;
            user.Budget = 2000000;
            var fa = c.FreeAgents.OrderBy(p => p.Overall).First();
            bool ok = c.Market.TryBuy(fa, out var msg);
            Assert(ok, "kan värva billig free agent: " + msg);
            Assert(fa.TeamId == user.Id && user.Players.Count == 7, "spelaren är i laget");
            ok = c.Market.TryBuy(c.FreeAgents.First(), out msg);
            Assert(!ok, "full trupp stoppar köp");
            ok = c.Market.TryRelease(fa, out msg);
            Assert(ok && fa.IsFreeAgent, "släpp fungerar: " + msg);
            var sellable = user.Players.OrderBy(p => p.Overall).First();
            ok = c.Market.TrySell(sellable, out msg);
            Console.WriteLine($"       sälj: {msg}");
            while (user.Players.Count > 5) c.Market.TryRelease(user.Players.Last(), out msg);
            Assert(!c.Market.TryRelease(user.Players[0], out msg), "minst fem spelare krävs");
        }

        private static void Demo()
        {
            var c = new Career(2026);
            c.ChooseUserTeam(0);
            var r = c.PlayWeek();
            Console.WriteLine($"\n{r.TeamA.Name} {r.ScoreA}-{r.ScoreB} {r.TeamB.Name} på {r.Map}");
            foreach (var v in r.VetoLog) Console.WriteLine("  " + v);
            foreach (var rr in r.Rounds) Console.WriteLine("  " + rr.Describe(r.TeamA, r.TeamB) + "   [" + string.Join(", ", rr.Kills) + "]");
            foreach (var s in r.Stats.OrderByDescending(x => x.Rating))
                Console.WriteLine($"  {s.Team.Tag} {s.Player.Nickname,-10} {s.Kills,2}-{s.Deaths,-2} rating {s.Rating:0.00}");
        }
    }
}
