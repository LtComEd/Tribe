using System;

namespace TribeGame.Core.Tests
{
    /// <summary>INoise2D returning a constant, or whatever function you supply.</summary>
    public class FakeNoise : INoise2D
    {
        private readonly Func<float, float, float> _sample;

        public FakeNoise(float constant) { _sample = (x, y) => constant; }
        public FakeNoise(Func<float, float, float> sample) { _sample = sample; }

        public float Sample(float x, float y) { return _sample(x, y); }
    }
}
