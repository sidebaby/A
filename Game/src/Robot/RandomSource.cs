using System;

namespace Robot.Game.Robot
{
    /// <summary>Seeded RNG abstraction so every system is deterministic and testable.</summary>
    public interface IRandomSource
    {
        double NextDouble();
        int Next(int minInclusive, int maxExclusive);
        T Pick<T>(System.Collections.Generic.IReadOnlyList<T> items);
    }

    /// <summary>Marsaglia rotated-lcg style generator; small, portable, reproducible.</summary>
    public sealed class SeededRandom : IRandomSource
    {
        private ulong _state;

        public SeededRandom(int seed)
        {
            unchecked { _state = (ulong)seed * 2654435761UL + 1013904223UL; }
            if (_state == 0) _state = 88172645463325252UL;
        }

        public static SeededRandom FromSeedOrDefault(int? seed) =>
            new SeededRandom(seed ?? Environment.TickCount);

        private ulong NextULong()
        {
            unchecked
            {
                _state ^= _state << 13;
                _state ^= _state >> 7;
                _state ^= _state << 17;
                return _state;
            }
        }

        public double NextDouble() => (NextULong() >> 11) * (1.0 / 9007199254740992.0);

        public int Next(int minInclusive, int maxExclusive)
        {
            if (minInclusive >= maxExclusive)
                throw new ArgumentException("min must be < max");
            return minInclusive + (int)(NextULong() % (ulong)(maxExclusive - minInclusive));
        }

        public T Pick<T>(System.Collections.Generic.IReadOnlyList<T> items)
        {
            if (items == null || items.Count == 0) throw new ArgumentException("empty list");
            return items[Next(0, items.Count)];
        }
    }
}
