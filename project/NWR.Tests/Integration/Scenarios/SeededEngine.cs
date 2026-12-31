using System;
using System.Reflection;
using BSLib;

namespace NWR.Tests.Integration.Scenarios
{
    // BSLib 30a4d1f resets RandSeed to zero in Randomize(). Scope its actual
    // RNG to a single serial test and put the original object back on exit.
    internal sealed class SeededEngine : IDisposable
    {
        private static readonly FieldInfo Engine = typeof(RandomHelper).GetField("RandomEngine",
            BindingFlags.NonPublic | BindingFlags.Static);
        private readonly Random previous;

        public SeededEngine(int seed) : this(new Random(seed)) { }

        internal SeededEngine(Random random)
        {
            if (Engine == null || Engine.FieldType != typeof(Random)) {
                throw new InvalidOperationException("Cannot seed BSLib. Check the pinned RandomHelper revision.");
            }
            previous = (Random)Engine.GetValue(null);
            Engine.SetValue(null, random);
        }

        public void Dispose()
        {
            Engine.SetValue(null, previous);
        }
    }
}
