using System.Collections.Generic;
using System.Text;

namespace CSManager.Core
{
    /// <summary>Generates original, fictional player identities.</summary>
    public static class NameGenerator
    {
        private class NationPool
        {
            public string Nation;
            public string[] First;
            public string[] Last;
            public NationPool(string nation, string[] first, string[] last) { Nation = nation; First = first; Last = last; }
        }

        private static readonly NationPool[] Nations =
        {
            new NationPool("Sverige", new[] { "Elias", "Viktor", "Oskar", "Linus", "Albin", "Hampus", "Måns", "Isak", "Edvin", "Nils" },
                new[] { "Lindqvist", "Berglund", "Ekholm", "Sandström", "Wikander", "Holmgren", "Fors", "Åberg", "Nyrén", "Dahlin" }),
            new NationPool("Danmark", new[] { "Mads", "Rasmus", "Frederik", "Jonas", "Mikkel", "Anders", "Søren", "Emil" },
                new[] { "Kjærgaard", "Thorsen", "Lund", "Vestergaard", "Bech", "Holm", "Dalsgaard", "Riis" }),
            new NationPool("Finland", new[] { "Aleksi", "Joonas", "Eetu", "Veeti", "Lauri", "Onni", "Topias" },
                new[] { "Virtanen", "Lehtola", "Kallio", "Rautio", "Hakala", "Salminen", "Nurmi" }),
            new NationPool("Norge", new[] { "Sindre", "Eirik", "Håkon", "Magnus", "Vegard", "Tobias" },
                new[] { "Haugland", "Strand", "Berge", "Solberg", "Myhre", "Aasen" }),
            new NationPool("Polen", new[] { "Kacper", "Szymon", "Bartosz", "Jakub", "Wiktor", "Dawid" },
                new[] { "Wróbel", "Zając", "Kaczmarek", "Sikora", "Baran", "Pawlak" }),
            new NationPool("Frankrike", new[] { "Théo", "Lucas", "Hugo", "Mathis", "Bastien", "Quentin" },
                new[] { "Moreau", "Lefèvre", "Garnier", "Rousseau", "Fontaine", "Chevalier" }),
            new NationPool("Brasilien", new[] { "Gustavo", "Rafael", "Thiago", "Bruno", "Caio", "Felipe" },
                new[] { "Ferreira", "Almeida", "Carvalho", "Ribeiro", "Moura", "Teixeira" }),
            new NationPool("Ukraina", new[] { "Oleksii", "Dmytro", "Bohdan", "Taras", "Yurii", "Maksym" },
                new[] { "Kovalenko", "Melnyk", "Shevchuk", "Bondar", "Tkachenko", "Hnatyuk" }),
            new NationPool("Tyskland", new[] { "Lukas", "Jannik", "Florian", "Niklas", "Moritz", "Tim" },
                new[] { "Brandt", "Vogel", "Krämer", "Hartmann", "Seidel", "Lorenz" }),
            new NationPool("USA", new[] { "Tyler", "Austin", "Logan", "Cody", "Mason", "Jared" },
                new[] { "Whitaker", "Hollis", "Draper", "Kessler", "Monroe", "Gaines" }),
        };

        private static readonly string[] NickStart = { "kr", "vex", "zy", "bl", "tor", "nox", "fr", "sk", "dra", "qu", "jin", "hal", "mor", "rz", "vel", "xo", "gri", "lum", "py", "sol", "tw", "ark", "zen", "hex" };
        private static readonly string[] NickMid = { "a", "o", "i", "e", "y", "u", "ae", "io" };
        private static readonly string[] NickEnd = { "x", "n", "k", "ll", "zz", "r", "th", "ss", "m", "d", "sh", "ko", "ra", "lo", "nt", "vy" };

        private static readonly HashSet<string> UsedNicknames = new HashSet<string>();

        public static void Reset() => UsedNicknames.Clear();

        public static void Fill(Player player, Rng rng)
        {
            var nation = rng.Pick(Nations);
            player.Nationality = nation.Nation;
            player.FirstName = rng.Pick(nation.First);
            player.LastName = rng.Pick(nation.Last);
            player.Nickname = UniqueNickname(rng);
        }

        private static string UniqueNickname(Rng rng)
        {
            for (int attempt = 0; attempt < 50; attempt++)
            {
                var sb = new StringBuilder();
                sb.Append(rng.Pick(NickStart)).Append(rng.Pick(NickMid)).Append(rng.Pick(NickEnd));
                if (rng.Chance(0.15)) sb.Replace('o', '0');
                if (rng.Chance(0.10)) sb.Replace('e', '3');
                if (rng.Chance(0.08)) sb.Append(rng.Range(1, 10));
                string nick = sb.ToString();
                if (UsedNicknames.Add(nick)) return nick;
            }
            string fallback = "player" + UsedNicknames.Count;
            UsedNicknames.Add(fallback);
            return fallback;
        }

        public static readonly (string Name, string Tag)[] TeamNames =
        {
            ("Polar Hydra", "PLH"),
            ("Ember Wolves", "EMW"),
            ("Cobalt Syndicate", "COB"),
            ("Velvet Reapers", "VRP"),
            ("Granite Owls", "GOW"),
            ("Static Lynx", "STX"),
            ("Arcadia Fox", "ARX"),
            ("Nightjar Gaming", "NJR"),
        };
    }
}
