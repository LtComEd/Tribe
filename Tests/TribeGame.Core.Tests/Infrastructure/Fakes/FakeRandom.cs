using System;
using System.Collections.Generic;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// IRandom you can script. Enqueue values in [0, 1); each call consumes
    /// one and maps it onto the requested range. When the queue is empty it
    /// falls back to a SeededRandom, so unscripted calls stay deterministic —
    /// and the state can be saved (a loaded game continues with a SeededRandom
    /// in the same state, giving the same numbers).
    ///
    ///   rng.Enqueue(0.0)     → Range(1, 7) returns 1, Value returns 0
    ///   rng.Enqueue(0.999)   → Range(1, 7) returns 6
    /// </summary>
    public class FakeRandom : IPersistentRandom
    {
        private readonly Queue<double> _scripted = new Queue<double>();
        private readonly SeededRandom _fallback;

        /// How many random values have been drawn so far.
        public int Calls { get; private set; }

        public FakeRandom(int seed = 12345) { _fallback = new SeededRandom(seed); }

        public FakeRandom Enqueue(params double[] values)
        {
            foreach (var v in values)
            {
                if (v < 0.0 || v >= 1.0) throw new ArgumentOutOfRangeException("values", "Scripted values must be in [0, 1).");
                _scripted.Enqueue(v);
            }
            return this;
        }

        public int Remaining { get { return _scripted.Count; } }

        public double NextDouble()
        {
            Calls++;
            return _scripted.Count > 0 ? _scripted.Dequeue() : _fallback.NextDouble();
        }

        public float Value { get { return (float)NextDouble(); } }

        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) { NextDouble(); return minInclusive; }
            int span = maxExclusive - minInclusive;
            int offset = (int)Math.Floor(NextDouble() * span);
            return minInclusive + Math.Min(offset, span - 1);
        }

        public float Range(float min, float max) { return min + (float)NextDouble() * (max - min); }

        /// Saves the fallback generator. Refuses while scripted values are queued,
        /// because those cannot be represented in a save.
        public string SaveState()
        {
            if (_scripted.Count > 0) throw new InvalidOperationException("FakeRandom has scripted values left; cannot save.");
            return _fallback.SaveState();
        }

        public void LoadState(string state)
        {
            _scripted.Clear();
            _fallback.LoadState(state);
        }
    }
}
