using System;
using System.Collections.Generic;
using System.Linq;

namespace CSManager.Core
{
    public enum Side { CT, T }
    public enum BuyType { Pistol, Eco, Force, Full }
    public enum RoundEndReason { Elimination, BombExploded, BombDefused, TimeRanOut }

    public class KillEvent
    {
        public Player Killer;
        public Player Victim;
        public bool Headshot;
        public bool Trade;
        public override string ToString() => $"{Killer.Nickname} → {Victim.Nickname}{(Headshot ? " (HS)" : "")}{(Trade ? " (trade)" : "")}";
    }

    public class RoundResult
    {
        public int Number;
        public Team Winner;
        public Side WinnerSide;
        public RoundEndReason Reason;
        public BuyType BuyA;
        public BuyType BuyB;
        public Side SideA;
        public int ScoreA;
        public int ScoreB;
        public bool BombPlanted;
        public Player Clutcher;
        public int ClutchVs;
        public Player SavedBy;
        public readonly List<KillEvent> Kills = new List<KillEvent>();

        public string Describe(Team a, Team b)
        {
            string why;
            switch (Reason)
            {
                case RoundEndReason.BombExploded: why = "bomben exploderade"; break;
                case RoundEndReason.BombDefused: why = "bomben desarmerades"; break;
                case RoundEndReason.TimeRanOut: why = "tiden tog slut"; break;
                default: why = "eliminering"; break;
            }
            string clutch = Clutcher != null ? $" — {Clutcher.Nickname} clutchade 1v{ClutchVs}!" : "";
            string save = SavedBy != null ? $" ({SavedBy.Nickname} sparade vapnet)" : "";
            return $"R{Number}: {Winner.Tag} vinner ({WinnerSide}, {why}) {ScoreA}-{ScoreB}{clutch}{save}";
        }
    }

    public class PlayerMatchStats
    {
        public Player Player;
        public Team Team;
        public int Kills;
        public int Deaths;
        public int Headshots;
        public int OpeningKills;
        public int Clutches;
        public int RoundsPlayed;
        public int RoundsSurvived => RoundsPlayed - Deaths;

        /// <summary>Own impact rating, ~1.00 is average.</summary>
        public double Rating
        {
            get
            {
                if (RoundsPlayed == 0) return 0;
                double kpr = (double)Kills / RoundsPlayed;
                double spr = (double)RoundsSurvived / RoundsPlayed;
                double opening = (double)OpeningKills / RoundsPlayed;
                return 0.55 * (kpr / 0.70) + 0.30 * (spr / 0.32) + 0.10 * (opening / 0.10) + 0.05 * Clutches;
            }
        }
    }

    public class MatchResult
    {
        public Team TeamA;
        public Team TeamB;
        public string Map;
        public readonly List<string> VetoLog = new List<string>();
        public readonly List<RoundResult> Rounds = new List<RoundResult>();
        public readonly List<PlayerMatchStats> Stats = new List<PlayerMatchStats>();
        public int ScoreA;
        public int ScoreB;
        public Team Winner => ScoreA > ScoreB ? TeamA : TeamB;
        public Team Loser => ScoreA > ScoreB ? TeamB : TeamA;
        public PlayerMatchStats Mvp => Stats.OrderByDescending(s => s.Rating).First();
        public IEnumerable<PlayerMatchStats> StatsFor(Team t) => Stats.Where(s => s.Team == t).OrderByDescending(s => s.Rating);
    }

    /// <summary>
    /// Simulates a best-of-one map round by round: economy, buys, duels, bomb plants, clutches.
    /// MR12 (first to 13), overtime is MR3 with fresh money until someone wins.
    /// </summary>
    public class MatchSimulator
    {
        public const int RegulationRounds = 24;
        public const int OvertimeHalf = 3;
        public const int StartMoney = 800;
        public const int OvertimeMoney = 10000;
        public const int MaxMoney = 16000;
        public const int FullBuyCost = 4600;
        public const int WinReward = 3250;
        public const int KillReward = 300;
        public const int PlantBonus = 800;
        /// <summary>Higher = more upsets. Strength gap that gives ~73% duel win chance.</summary>
        public const double DuelSpread = 65.0;

        private readonly Rng _rng;

        public MatchSimulator(Rng rng) { _rng = rng; }

        private class Squad
        {
            public Team Team;
            public List<Player> Players;
            public Dictionary<Player, int> Money = new Dictionary<Player, int>();
            public Dictionary<Player, int> Equip = new Dictionary<Player, int>();
            public int LossStreak;
            public int WinStreak;
            public double Cohesion; // 0..1
            public double UtilityAvg;
            public double GameSenseAvg;
            public int MapSkill;
        }

        public MatchResult Simulate(Team a, Team b, string forcedMap = null)
        {
            var result = new MatchResult { TeamA = a, TeamB = b };
            result.Map = forcedMap ?? Veto(a, b, result.VetoLog);
            var map = Maps.Get(result.Map);

            var sa = BuildSquad(a, map.Name);
            var sb = BuildSquad(b, map.Name);
            foreach (var p in sa.Players) result.Stats.Add(new PlayerMatchStats { Player = p, Team = a });
            foreach (var p in sb.Players) result.Stats.Add(new PlayerMatchStats { Player = p, Team = b });
            var stats = result.Stats.ToDictionary(s => s.Player);

            Side sideA = _rng.Chance(0.5) ? Side.CT : Side.T;
            result.VetoLog.Add($"{(sideA == Side.CT ? a.Tag : b.Tag)} börjar som CT");
            ResetMoney(sa, StartMoney);
            ResetMoney(sb, StartMoney);

            int round = 0;
            while (true)
            {
                round++;
                bool pistol = round == 1 || round == RegulationRounds / 2 + 1;
                // Side switch and money reset at half time and at each overtime half.
                if (round == RegulationRounds / 2 + 1)
                {
                    sideA = Flip(sideA);
                    ResetMoney(sa, StartMoney); ResetMoney(sb, StartMoney);
                    sa.LossStreak = sb.LossStreak = 0;
                }
                else if (round > RegulationRounds)
                {
                    // Overtime blocks of 2x3 rounds: sides stay for the first half, swap for the second.
                    int otIndex = round - RegulationRounds - 1;
                    if (otIndex % OvertimeHalf == 0)
                    {
                        if (otIndex % (OvertimeHalf * 2) == OvertimeHalf) sideA = Flip(sideA);
                        ResetMoney(sa, OvertimeMoney); ResetMoney(sb, OvertimeMoney);
                        sa.LossStreak = sb.LossStreak = 0;
                    }
                }

                var rr = PlayRound(round, sa, sb, sideA, map, pistol, stats);
                if (rr.Winner == a) result.ScoreA++; else result.ScoreB++;
                rr.ScoreA = result.ScoreA; rr.ScoreB = result.ScoreB;
                result.Rounds.Add(rr);

                if (IsFinished(result.ScoreA, result.ScoreB, round)) break;
                if (round > 200) break; // safety net
            }

            foreach (var s in result.Stats) s.RoundsPlayed = result.Rounds.Count;
            return result;
        }

        private static bool IsFinished(int sa, int sb, int round)
        {
            int half = RegulationRounds / 2;
            if (round <= RegulationRounds)
                return sa == half + 1 || sb == half + 1;
            // Overtime: first to win 4 of a 6-round block, block restarts on 3-3.
            int otRound = round - RegulationRounds;
            int block = OvertimeHalf * 2;
            int baseScore = half + (otRound - 1) / block * OvertimeHalf;
            return sa >= baseScore + OvertimeHalf + 1 || sb >= baseScore + OvertimeHalf + 1;
        }

        private static Side Flip(Side s) => s == Side.CT ? Side.T : Side.CT;

        private Squad BuildSquad(Team t, string map)
        {
            var players = t.GetStarters().ToList();
            var sq = new Squad
            {
                Team = t,
                Players = players,
                Cohesion = players.Count == 0 ? 0 : players.Average(p => p.Teamwork) / 100.0,
                UtilityAvg = players.Count == 0 ? 0 : players.Average(p => p.Utility),
                GameSenseAvg = players.Count == 0 ? 0 : players.Max(p => p.Role == Role.Igl ? p.GameSense : p.GameSense * 0.8),
                MapSkill = t.GetMapSkill(map),
            };
            return sq;
        }

        private static void ResetMoney(Squad s, int amount)
        {
            foreach (var p in s.Players) { s.Money[p] = amount; s.Equip[p] = 0; }
        }

        /// <summary>Each team bans its weakest remaining map until one is left.</summary>
        public string Veto(Team a, Team b, List<string> log)
        {
            var remaining = Maps.Pool.Select(m => m.Name).ToList();
            bool aTurn = _rng.Chance(0.5);
            while (remaining.Count > 1)
            {
                var team = aTurn ? a : b;
                var opp = aTurn ? b : a;
                // Ban the map with the worst own-minus-opponent proficiency, with a little noise.
                string ban = remaining.OrderBy(m => team.GetMapSkill(m) - opp.GetMapSkill(m) * 0.5 + _rng.Range(-4, 5)).First();
                remaining.Remove(ban);
                log?.Add($"{team.Tag} bannar {ban}");
                aTurn = !aTurn;
            }
            log?.Add($"Kvar blir {remaining[0]}");
            return remaining[0];
        }

        private BuyType DecideBuy(Squad s, bool pistol, Squad opponent)
        {
            if (pistol) return BuyType.Pistol;
            double avg = s.Players.Average(p => s.Money[p]);
            if (avg >= FullBuyCost) return BuyType.Full;
            // Force buy when the opponent is weak economically, or on a long loss streak with decent money.
            double oppAvg = opponent.Players.Average(p => opponent.Money[p]);
            if (avg >= 2400 && (oppAvg < 3000 || s.LossStreak >= 2)) return BuyType.Force;
            if (avg >= 3600) return BuyType.Force;
            return BuyType.Eco;
        }

        private void ApplyBuy(Squad s, BuyType buy)
        {
            foreach (var p in s.Players)
            {
                int money = s.Money[p];
                int carried = s.Equip[p]; // saved weapons from last round
                int spend;
                switch (buy)
                {
                    case BuyType.Pistol: spend = Math.Min(money, 800); break;
                    case BuyType.Full: spend = Math.Min(money, Math.Max(0, FullBuyCost + (p.Role == Role.Awper ? 1000 : 0) - carried)); break;
                    case BuyType.Force: spend = Math.Min(money, 2700); break;
                    default: spend = Math.Min(money, 300); break;
                }
                s.Money[p] = money - spend;
                s.Equip[p] = Math.Min(6000, carried + spend);
            }
        }

        private static double EquipFactor(int equip) => 0.50 + 0.50 * Math.Min(1.0, equip / 4500.0);

        private RoundResult PlayRound(int number, Squad sa, Squad sb, Side sideA, MapInfo map, bool pistol, Dictionary<Player, PlayerMatchStats> stats)
        {
            var rr = new RoundResult { Number = number, SideA = sideA };
            rr.BuyA = DecideBuy(sa, pistol, sb);
            rr.BuyB = DecideBuy(sb, pistol, sa);
            ApplyBuy(sa, rr.BuyA);
            ApplyBuy(sb, rr.BuyB);

            var ct = sideA == Side.CT ? sa : sb;
            var t = sideA == Side.CT ? sb : sa;
            var aliveCt = new List<Player>(ct.Players);
            var aliveT = new List<Player>(t.Players);

            // Team-level modifiers: map side bias, map skill, utility, tactics, cohesion and momentum.
            double sideEdge = (map.CtBias - 0.5) * 1.2 + 0.03;
            double TeamMod(Squad s) =>
                (s.MapSkill - 60) / 450.0 +
                (s.UtilityAvg - 60) / 700.0 +
                (s.GameSenseAvg - 60) / 600.0 +
                (s.Cohesion - 0.6) * 0.08 +
                Math.Min(3, s.WinStreak) * 0.01;
            // Round-level noise: a team can simply have a good or bad round (reads, timings, mistakes).
            double ctMod = TeamMod(ct) + sideEdge * 0.5 + _rng.Gaussian(0, 0.13);
            double tMod = TeamMod(t) - sideEdge * 0.5 + _rng.Gaussian(0, 0.13);

            bool planted = false;
            bool firstKill = true;
            Player lastKiller = null;
            Side lastKillerSide = Side.CT;

            while (aliveCt.Count > 0 && aliveT.Count > 0)
            {
                // Bomb plant chance grows as T gets a man advantage or as the round goes on.
                if (!planted)
                {
                    double plantChance = 0.05 + 0.10 * (aliveT.Count - aliveCt.Count) + 0.04 * (10 - aliveCt.Count - aliveT.Count);
                    if (_rng.Chance(MathUtil.Clamp(plantChance, 0.02, 0.85))) planted = true;
                }

                // Survivors on a hopeless eco may save instead of fighting.
                var losingSide = aliveCt.Count < aliveT.Count ? Side.CT : Side.T;
                var losers = losingSide == Side.CT ? aliveCt : aliveT;
                var winners = losingSide == Side.CT ? aliveT : aliveCt;
                bool canSave = losingSide == Side.CT || !planted;
                if (losers.Count == 1 && winners.Count >= 3 && canSave && _rng.Chance(0.35))
                {
                    var saver = losers[0];
                    var saverSquad = losingSide == Side.CT ? ct : t;
                    saverSquad.Equip[saver] = Math.Max(saverSquad.Equip[saver], 3000);
                    rr.SavedBy = saver;
                    // A saving CT lets the bomb go off; a saving T lets the clock run out.
                    return losingSide == Side.CT
                        ? FinishRound(rr, sa, sb, ct, t, sideA, Side.T, RoundEndReason.BombExploded, true, null, 0)
                        : FinishRound(rr, sa, sb, ct, t, sideA, Side.CT, RoundEndReason.TimeRanOut, false, null, 0);
                }

                // Pick who fights. Entries go first, lurkers show up late.
                double progress = 1.0 - (aliveCt.Count + aliveT.Count) / 10.0;
                Player pickT = _rng.WeightedPick(aliveT, p => RoleWeight(p.Role, progress, true));
                Player pickCt = _rng.WeightedPick(aliveCt, p => RoleWeight(p.Role, progress, false));

                double strengthT = pickT.DuelStrength * EquipFactor(t.Equip[pickT]) * (1 + tMod);
                double strengthCt = pickCt.DuelStrength * EquipFactor(ct.Equip[pickCt]) * (1 + ctMod);
                // After the plant the CTs are forced to retake into set-up positions.
                if (planted) strengthT *= 1.04;
                // Numbers advantage: crossfires and trades.
                strengthT *= 1 + 0.03 * (aliveT.Count - aliveCt.Count);
                strengthCt *= 1 + 0.03 * (aliveCt.Count - aliveT.Count);

                // Per-duel noise: positioning, luck, spray RNG.
                strengthT *= 1 + _rng.Gaussian(0, 0.10);
                strengthCt *= 1 + _rng.Gaussian(0, 0.10);
                double pT = MathUtil.Logistic((strengthT - strengthCt) / DuelSpread);
                bool tWins = _rng.Chance(pT);
                var killer = tWins ? pickT : pickCt;
                var victim = tWins ? pickCt : pickT;
                var killerSquad = tWins ? t : ct;
                var killerSide = tWins ? Side.T : Side.CT;

                bool trade = lastKiller != null && lastKiller == victim && lastKillerSide != killerSide;
                var ev = new KillEvent
                {
                    Killer = killer,
                    Victim = victim,
                    Headshot = _rng.Chance(0.30 + killer.Aim / 400.0),
                    Trade = trade,
                };
                rr.Kills.Add(ev);
                stats[killer].Kills++;
                if (ev.Headshot) stats[killer].Headshots++;
                stats[victim].Deaths++;
                if (firstKill) { stats[killer].OpeningKills++; firstKill = false; }
                killerSquad.Money[killer] = Math.Min(MaxMoney, killerSquad.Money[killer] + KillReward);
                if (tWins) { aliveCt.Remove(victim); ct.Equip[victim] = 0; }
                else { aliveT.Remove(victim); t.Equip[victim] = 0; }
                lastKiller = killer;
                lastKillerSide = killerSide;
            }

            Side winnerSide;
            RoundEndReason reason;
            Player clutcher = null;
            int clutchVs = 0;
            if (aliveT.Count == 0)
            {
                winnerSide = Side.CT;
                reason = planted ? RoundEndReason.BombDefused : RoundEndReason.Elimination;
                // Defuse can fail if the last CT is too late.
                if (planted && _rng.Chance(0.10)) { winnerSide = Side.T; reason = RoundEndReason.BombExploded; }
            }
            else
            {
                winnerSide = Side.T;
                reason = planted ? RoundEndReason.BombExploded : RoundEndReason.Elimination;
            }

            // Detect clutch: last surviving player of the winning side who was once alone against several.
            var winnersAlive = winnerSide == Side.CT ? aliveCt : aliveT;
            if (winnersAlive.Count == 1)
            {
                int vs = CountClutchOpponents(rr.Kills, winnerSide == Side.CT ? ct.Players : t.Players, winnerSide == Side.CT ? t.Players : ct.Players);
                if (vs >= 2) { clutcher = winnersAlive[0]; clutchVs = vs; stats[clutcher].Clutches++; }
            }

            return FinishRound(rr, sa, sb, ct, t, sideA, winnerSide, reason, planted, clutcher, clutchVs);
        }

        /// <summary>How many enemies were alive when the winning side was down to its last player.</summary>
        private static int CountClutchOpponents(List<KillEvent> kills, List<Player> own, List<Player> enemy)
        {
            int ownAlive = own.Count, enemyAlive = enemy.Count;
            foreach (var k in kills)
            {
                if (own.Contains(k.Victim)) ownAlive--; else enemyAlive--;
                if (ownAlive == 1) return enemyAlive;
            }
            return 0;
        }

        private RoundResult FinishRound(RoundResult rr, Squad sa, Squad sb, Squad ct, Squad t, Side sideA, Side winnerSide,
            RoundEndReason reason, bool planted, Player clutcher, int clutchVs)
        {
            var winner = winnerSide == Side.CT ? ct : t;
            var loser = winnerSide == Side.CT ? t : ct;
            rr.WinnerSide = winnerSide;
            rr.Winner = winner.Team;
            rr.Reason = reason;
            rr.BombPlanted = planted;
            rr.Clutcher = clutcher;
            rr.ClutchVs = clutchVs;

            // Economy
            winner.LossStreak = 0;
            winner.WinStreak++;
            loser.WinStreak = 0;
            loser.LossStreak = Math.Min(4, loser.LossStreak + 1);
            int lossBonus = 1400 + 500 * (loser.LossStreak - 1);
            foreach (var p in winner.Players) winner.Money[p] = Math.Min(MaxMoney, winner.Money[p] + WinReward);
            foreach (var p in loser.Players)
            {
                int bonus = lossBonus + (loser == t && planted ? PlantBonus : 0);
                loser.Money[p] = Math.Min(MaxMoney, loser.Money[p] + bonus);
            }
            return rr;
        }

        private static double RoleWeight(Role role, double progress, bool tSide)
        {
            switch (role)
            {
                case Role.Entry: return tSide ? 2.2 - progress : 1.4 - progress * 0.5;
                case Role.Awper: return 1.4;
                case Role.Support: return 0.9 + progress * 0.4;
                case Role.Lurker: return 0.5 + progress * 1.8;
                default: return 0.8;
            }
        }
    }
}
