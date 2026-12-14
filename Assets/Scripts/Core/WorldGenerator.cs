using System;
using System.Collections.Generic;

namespace CSManager.Core
{
    /// <summary>Creates a fresh fictional league: teams, players and a free-agent pool.</summary>
    public static class WorldGenerator
    {
        public static readonly Role[] CoreRoles = { Role.Igl, Role.Awper, Role.Entry, Role.Support, Role.Lurker };

        public static void Populate(Career career, Rng rng)
        {
            NameGenerator.Reset();
            var names = NameGenerator.TeamNames;
            for (int i = 0; i < names.Length; i++)
            {
                // Team tiers: the first team is the strongest, the last the weakest.
                int baseLevel = 77 - (i * 3) / 2 - rng.Range(0, 3);
                var team = new Team
                {
                    Id = i,
                    Name = names[i].Name,
                    Tag = names[i].Tag,
                    Reputation = MathUtil.Clamp(baseLevel - 5 + rng.Range(-3, 4), 20, 95),
                    Budget = 120000 + (baseLevel - 60) * 9000 + rng.Range(0, 40) * 1000,
                };
                foreach (var map in Maps.Pool)
                    team.MapSkill[map.Name] = MathUtil.Clamp((int)rng.Gaussian(60 + (baseLevel - 68) * 0.6, 11), 25, 95);

                foreach (var role in CoreRoles) AddPlayer(career, team, CreatePlayer(career, rng, role, baseLevel));
                AddPlayer(career, team, CreatePlayer(career, rng, rng.Pick(CoreRoles), baseLevel - 6));
                team.AutoPickStarters();
                career.Teams.Add(team);
            }

            for (int i = 0; i < 26; i++)
            {
                var fa = CreatePlayer(career, rng, rng.Pick(CoreRoles), rng.Range(52, 72));
                fa.ContractWeeksLeft = 0;
                career.Players.Add(fa);
            }
        }

        public static void AddPlayer(Career career, Team team, Player p)
        {
            p.TeamId = team.Id;
            team.Players.Add(p);
            if (!career.Players.Contains(p)) career.Players.Add(p);
        }

        public static Player CreatePlayer(Career career, Rng rng, Role role, int level, int? age = null)
        {
            var p = new Player
            {
                Id = career.NextPlayerId++,
                Role = role,
                Age = age ?? rng.Range(17, 33),
            };
            NameGenerator.Fill(p, rng);

            int Attr(double tilt) => MathUtil.Clamp((int)Math.Round(rng.Gaussian(level + tilt, 6)), 25, 99);
            switch (role)
            {
                case Role.Entry: p.Aim = Attr(4); p.Reflexes = Attr(6); p.GameSense = Attr(-4); p.Utility = Attr(-3); p.Teamwork = Attr(0); p.Composure = Attr(-2); break;
                case Role.Awper: p.Aim = Attr(7); p.Reflexes = Attr(4); p.GameSense = Attr(0); p.Utility = Attr(-6); p.Teamwork = Attr(-2); p.Composure = Attr(4); break;
                case Role.Support: p.Aim = Attr(-3); p.Reflexes = Attr(-3); p.GameSense = Attr(2); p.Utility = Attr(7); p.Teamwork = Attr(6); p.Composure = Attr(0); break;
                case Role.Lurker: p.Aim = Attr(1); p.Reflexes = Attr(0); p.GameSense = Attr(6); p.Utility = Attr(-2); p.Teamwork = Attr(-4); p.Composure = Attr(5); break;
                default: p.Aim = Attr(-6); p.Reflexes = Attr(-5); p.GameSense = Attr(9); p.Utility = Attr(3); p.Teamwork = Attr(7); p.Composure = Attr(2); break;
            }

            // Young players have room to grow, veterans are close to their peak.
            int growth = p.Age <= 23 ? (24 - p.Age) * rng.Range(1, 4) : rng.Range(0, 3);
            p.Potential = MathUtil.Clamp(p.Overall + growth, p.Overall, 99);
            p.Form = MathUtil.Clamp(rng.Gaussian(0, 0.25), -1, 1);
            p.Morale = rng.Range(55, 85);
            p.Salary = Player.RoundTo((int)(p.SalaryDemand * (0.85 + rng.Next() * 0.3)), 50);
            p.ContractWeeksLeft = rng.Range(8, 43);
            return p;
        }
    }
}
