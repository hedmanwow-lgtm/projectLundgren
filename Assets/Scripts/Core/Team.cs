using System.Collections.Generic;
using System.Linq;

namespace CSManager.Core
{
    public class Team
    {
        public const int StartersCount = 5;
        public const int MaxRoster = 7;

        public int Id;
        public string Name;
        public string Tag;
        /// <summary>Money available for transfers and salaries.</summary>
        public int Budget;
        /// <summary>0-100, drives sponsor income and how attractive the team is to players.</summary>
        public int Reputation;
        public bool IsUserControlled;

        public readonly List<Player> Players = new List<Player>();
        /// <summary>Ids of the chosen starting five. Missing or invalid entries are filled automatically.</summary>
        public readonly List<int> StarterIds = new List<int>();
        /// <summary>Map proficiency 1-100 per map name.</summary>
        public readonly Dictionary<string, int> MapSkill = new Dictionary<string, int>();

        public IReadOnlyList<Player> GetStarters()
        {
            var starters = new List<Player>();
            foreach (int id in StarterIds)
            {
                var p = Players.FirstOrDefault(x => x.Id == id);
                if (p != null && !starters.Contains(p)) starters.Add(p);
                if (starters.Count == StartersCount) break;
            }
            foreach (var p in Players.OrderByDescending(x => x.Overall))
            {
                if (starters.Count >= StartersCount) break;
                if (!starters.Contains(p)) starters.Add(p);
            }
            return starters;
        }

        public IEnumerable<Player> Bench
        {
            get
            {
                var starters = GetStarters();
                return Players.Where(p => !starters.Contains(p));
            }
        }

        public void AutoPickStarters()
        {
            StarterIds.Clear();
            // Make sure the team has an in-game leader and an AWPer when possible, then fill by overall.
            var pool = Players.OrderByDescending(p => p.Overall).ToList();
            var igl = pool.FirstOrDefault(p => p.Role == Role.Igl);
            var awp = pool.FirstOrDefault(p => p.Role == Role.Awper);
            if (igl != null) StarterIds.Add(igl.Id);
            if (awp != null) StarterIds.Add(awp.Id);
            foreach (var p in pool)
            {
                if (StarterIds.Count >= StartersCount) break;
                if (!StarterIds.Contains(p.Id)) StarterIds.Add(p.Id);
            }
        }

        public int StrengthRating
        {
            get
            {
                var s = GetStarters();
                return s.Count == 0 ? 0 : (int)s.Average(p => p.Overall);
            }
        }

        public int WeeklyWages => Players.Sum(p => p.Salary);

        public int GetMapSkill(string map) => MapSkill.TryGetValue(map, out int v) ? v : 50;
    }
}
