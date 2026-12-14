using System;
using System.Collections.Generic;
using System.Linq;

namespace CSManager.Core
{
    public class TransferListing
    {
        public Player Player;
        public Team Owner; // null for free agents
        public int Fee;
        public int SalaryDemand;
    }

    public class TransferMarket
    {
        public const int StandardContractWeeks = 28;
        private readonly Career _career;
        /// <summary>Players who turned the user down this week will not listen again until next week.</summary>
        private readonly HashSet<int> _refusedThisWeek = new HashSet<int>();

        public TransferMarket(Career career) { _career = career; }

        public int AskingPrice(Player p)
        {
            if (p.IsFreeAgent) return 0;
            var owner = _career.GetTeam(p.TeamId);
            bool starter = owner.GetStarters().Contains(p);
            double markup = starter ? 1.3 : 1.05;
            // Teams are reluctant to sell when the squad is thin.
            if (owner.Players.Count <= Team.StartersCount) markup += 0.4;
            return Player.RoundTo((int)(p.MarketValue * markup), 1000);
        }

        /// <summary>Signing-on cost for free agents: two weeks of salary.</summary>
        public int SigningCost(Player p) => p.IsFreeAgent ? p.SalaryDemand * 2 : AskingPrice(p);

        public IEnumerable<TransferListing> Listings(int userTeamId)
        {
            return _career.Players
                .Where(p => p.TeamId != userTeamId)
                .Select(p => new TransferListing
                {
                    Player = p,
                    Owner = p.IsFreeAgent ? null : _career.GetTeam(p.TeamId),
                    Fee = SigningCost(p),
                    SalaryDemand = p.SalaryDemand,
                })
                .OrderByDescending(l => l.Player.Overall);
        }

        public bool TryBuy(Player p, out string message)
        {
            var buyer = _career.UserTeam;
            if (p.TeamId == buyer.Id) { message = "Spelaren är redan i ditt lag."; return false; }
            if (buyer.Players.Count >= Team.MaxRoster) { message = $"Truppen är full ({Team.MaxRoster} spelare). Sälj eller släpp någon först."; return false; }
            if (_refusedThisWeek.Contains(p.Id)) { message = $"{p.Nickname} har redan sagt nej den här veckan."; return false; }

            int cost = SigningCost(p);
            if (buyer.Budget < cost) { message = $"Inte råd: kostar {cost:N0} cr, kassan är {buyer.Budget:N0} cr."; return false; }

            // Good players are picky about joining low-reputation teams.
            double gap = p.Overall - (buyer.Reputation + 10);
            double acceptChance = gap <= 0 ? 0.95 : Math.Max(0.1, 0.95 - gap * 0.06);
            if (!_career.Rng.Chance(acceptChance))
            {
                _refusedThisWeek.Add(p.Id);
                message = $"{p.Nickname} tackade nej. {buyer.Name} har för lågt rykte för honom just nu.";
                return false;
            }

            Team seller = p.IsFreeAgent ? null : _career.GetTeam(p.TeamId);
            buyer.Budget -= cost;
            if (seller != null)
            {
                seller.Budget += cost;
                seller.Players.Remove(p);
                seller.StarterIds.Remove(p.Id);
                FillAiRoster(seller);
                seller.AutoPickStarters();
            }
            p.TeamId = buyer.Id;
            p.Salary = p.SalaryDemand;
            p.ContractWeeksLeft = StandardContractWeeks;
            p.Morale = Math.Max(p.Morale, 70);
            buyer.Players.Add(p);
            message = seller == null
                ? $"{p.Nickname} skrev på som free agent ({p.Salary:N0} cr/vecka)."
                : $"{p.Nickname} köptes från {seller.Name} för {cost:N0} cr.";
            _career.AddNews(message);
            return true;
        }

        /// <summary>Sell to the AI team that can best afford the player.</summary>
        public bool TrySell(Player p, out string message)
        {
            var seller = _career.UserTeam;
            if (p.TeamId != seller.Id) { message = "Spelaren är inte din."; return false; }
            if (seller.Players.Count <= Team.StartersCount) { message = "Du måste ha minst fem spelare kvar."; return false; }

            int price = Player.RoundTo((int)(p.MarketValue * 0.9), 1000);
            var buyer = _career.Teams
                .Where(t => !t.IsUserControlled && t.Players.Count < Team.MaxRoster && t.Budget >= price + 20000)
                .Where(t => t.Players.Count < 6 || p.Overall > t.GetStarters().Min(x => x.Overall))
                .OrderByDescending(t => t.Budget)
                .FirstOrDefault();
            if (buyer == null) { message = $"Ingen klubb vill betala {price:N0} cr för {p.Nickname} just nu."; return false; }

            seller.Players.Remove(p);
            seller.StarterIds.Remove(p.Id);
            seller.Budget += price;
            buyer.Budget -= price;
            p.TeamId = buyer.Id;
            p.ContractWeeksLeft = StandardContractWeeks;
            p.Salary = p.SalaryDemand;
            buyer.Players.Add(p);
            buyer.AutoPickStarters();
            message = $"{p.Nickname} såldes till {buyer.Name} för {price:N0} cr.";
            _career.AddNews(message);
            return true;
        }

        /// <summary>Release a player; costs up to four weeks of remaining salary.</summary>
        public bool TryRelease(Player p, out string message)
        {
            var team = _career.UserTeam;
            if (p.TeamId != team.Id) { message = "Spelaren är inte din."; return false; }
            if (team.Players.Count <= Team.StartersCount) { message = "Du måste ha minst fem spelare kvar."; return false; }
            int severance = p.Salary * Math.Min(4, Math.Max(0, p.ContractWeeksLeft));
            team.Budget -= severance;
            MakeFreeAgent(p, team);
            message = $"{p.Nickname} släpptes. Avgångsvederlag: {severance:N0} cr.";
            _career.AddNews(message);
            return true;
        }

        public void MakeFreeAgent(Player p, Team from)
        {
            from.Players.Remove(p);
            from.StarterIds.Remove(p.Id);
            p.TeamId = -1;
            p.ContractWeeksLeft = 0;
            if (!from.IsUserControlled)
            {
                FillAiRoster(from);
                from.AutoPickStarters();
            }
        }

        public void ClearWeeklyRefusals() => _refusedThisWeek.Clear();

        /// <summary>AI clubs fill holes and occasionally upgrade from the free-agent pool.</summary>
        public void RunAiWeek()
        {
            foreach (var t in _career.Teams.Where(x => !x.IsUserControlled))
            {
                FillAiRoster(t);
                if (_career.Rng.Chance(0.12) && t.Players.Count < Team.MaxRoster)
                {
                    var worst = t.GetStarters().OrderBy(x => x.Overall).First();
                    var upgrade = _career.FreeAgents
                        .Where(fa => fa.Overall > worst.Overall + 2 && fa.SalaryDemand * 2 < t.Budget / 4)
                        .OrderByDescending(fa => fa.Overall)
                        .FirstOrDefault();
                    if (upgrade != null)
                    {
                        Sign(t, upgrade);
                        _career.AddNews($"{t.Name} värvar free agent {upgrade.Nickname} ({upgrade.Overall}).");
                    }
                }
                // Keep the squad at most 7 by releasing the weakest bench player.
                while (t.Players.Count > Team.MaxRoster)
                {
                    var cut = t.Players.OrderBy(x => x.Overall).First();
                    MakeFreeAgent(cut, t);
                }
                t.AutoPickStarters();
            }
        }

        private void FillAiRoster(Team t)
        {
            while (t.Players.Count < Team.StartersCount)
            {
                var neededRole = WorldGenerator.CoreRoles.FirstOrDefault(r => t.Players.All(x => x.Role != r));
                var candidate = _career.FreeAgents
                    .OrderByDescending(fa => (fa.Role == neededRole ? 8 : 0) + fa.Overall)
                    .FirstOrDefault();
                if (candidate == null)
                {
                    candidate = WorldGenerator.CreatePlayer(_career, _career.Rng, neededRole, 55, _career.Rng.Range(17, 22));
                    _career.Players.Add(candidate);
                }
                Sign(t, candidate);
            }
        }

        private void Sign(Team t, Player p)
        {
            p.TeamId = t.Id;
            p.Salary = p.SalaryDemand;
            p.ContractWeeksLeft = _career.Rng.Range(14, 43);
            t.Budget -= p.SalaryDemand * 2;
            t.Players.Add(p);
        }
    }
}
