using System;
using System.Collections.Generic;

namespace CSManager.Core
{
    /// <summary>Seeded random helper so every simulation can be replayed.</summary>
    public class Rng
    {
        private readonly Random _random;

        public Rng(int seed) { _random = new Random(seed); }

        public int Range(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);
        public double Next() => _random.NextDouble();
        public bool Chance(double probability) => _random.NextDouble() < probability;

        /// <summary>Normally distributed value (Box-Muller).</summary>
        public double Gaussian(double mean, double stdDev)
        {
            double u1 = 1.0 - _random.NextDouble();
            double u2 = 1.0 - _random.NextDouble();
            double z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
            return mean + z * stdDev;
        }

        public T Pick<T>(IList<T> items) => items[_random.Next(items.Count)];

        public T WeightedPick<T>(IList<T> items, Func<T, double> weight)
        {
            double total = 0;
            foreach (var item in items) total += Math.Max(0, weight(item));
            if (total <= 0) return Pick(items);
            double roll = _random.NextDouble() * total;
            foreach (var item in items)
            {
                roll -= Math.Max(0, weight(item));
                if (roll <= 0) return item;
            }
            return items[items.Count - 1];
        }

        public void Shuffle<T>(IList<T> items)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = _random.Next(i + 1);
                T tmp = items[i]; items[i] = items[j]; items[j] = tmp;
            }
        }
    }

    public static class MathUtil
    {
        public static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);
        public static double Clamp(double v, double min, double max) => v < min ? min : (v > max ? max : v);
        public static double Logistic(double x) => 1.0 / (1.0 + Math.Exp(-x));
    }
}
