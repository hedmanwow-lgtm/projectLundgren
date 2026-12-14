using System;

namespace CSManager.Core
{
    public enum Role { Entry, Awper, Support, Lurker, Igl }

    public class Player
    {
        public int Id;
        public string FirstName;
        public string LastName;
        public string Nickname;
        public string Nationality;
        public int Age;
        public Role Role;

        // Attributes, 1-100
        public int Aim;
        public int Reflexes;
        public int GameSense;
        public int Utility;
        public int Teamwork;
        public int Composure;
        /// <summary>Ceiling the player can grow towards while young.</summary>
        public int Potential;

        /// <summary>Short-term form, -1 (terrible) to +1 (on fire).</summary>
        public double Form;
        /// <summary>0-100, affects form drift and willingness to stay.</summary>
        public int Morale = 70;

        /// <summary>Weekly salary in credits.</summary>
        public int Salary;
        public int ContractWeeksLeft;
        /// <summary>Team id, or -1 for free agents.</summary>
        public int TeamId = -1;

        // Career stats for the current season
        public int SeasonMaps;
        public int SeasonRounds;
        public int SeasonKills;
        public int SeasonDeaths;
        public double SeasonRatingSum;

        public string DisplayName => $"{FirstName} \"{Nickname}\" {LastName}";
        public bool IsFreeAgent => TeamId < 0;
        public double SeasonRating => SeasonMaps == 0 ? 0 : SeasonRatingSum / SeasonMaps;

        /// <summary>Role-weighted overall rating, 1-100.</summary>
        public int Overall
        {
            get
            {
                double aim = Aim, rf = Reflexes, gs = GameSense, ut = Utility, tw = Teamwork, cp = Composure;
                double v;
                switch (Role)
                {
                    case Role.Entry: v = aim * .30 + rf * .30 + gs * .10 + ut * .10 + tw * .10 + cp * .10; break;
                    case Role.Awper: v = aim * .35 + rf * .25 + gs * .10 + ut * .05 + tw * .10 + cp * .15; break;
                    case Role.Support: v = aim * .15 + rf * .10 + gs * .15 + ut * .30 + tw * .20 + cp * .10; break;
                    case Role.Lurker: v = aim * .20 + rf * .15 + gs * .30 + ut * .10 + tw * .05 + cp * .20; break;
                    default: v = aim * .10 + rf * .10 + gs * .35 + ut * .15 + tw * .20 + cp * .10; break;
                }
                return (int)Math.Round(v);
            }
        }

        /// <summary>Raw fighting strength used in duels (aim-heavy, adjusted by form).</summary>
        public double DuelStrength => (Aim * 0.45 + Reflexes * 0.35 + Composure * 0.20) * (1.0 + Form * 0.06);

        /// <summary>Transfer value in credits.</summary>
        public int MarketValue
        {
            get
            {
                double ovr = Overall;
                double baseValue = Math.Pow(Math.Max(0, ovr - 40), 2.2) * 55;
                double ageFactor = Age <= 21 ? 1.35 : Age <= 25 ? 1.15 : Age <= 28 ? 1.0 : Age <= 31 ? 0.75 : 0.5;
                double potentialFactor = 1.0 + Math.Max(0, Potential - Overall) / 60.0;
                return RoundTo((int)(baseValue * ageFactor * potentialFactor), 1000);
            }
        }

        /// <summary>The weekly salary the player asks for in a new contract.</summary>
        public int SalaryDemand => RoundTo((int)(Math.Pow(Math.Max(0, Overall - 35), 1.8) * 3.2 + 300), 50);

        public void ResetSeasonStats()
        {
            SeasonMaps = SeasonRounds = SeasonKills = SeasonDeaths = 0;
            SeasonRatingSum = 0;
        }

        internal static int RoundTo(int value, int step) => Math.Max(step, (value + step / 2) / step * step);
    }
}
