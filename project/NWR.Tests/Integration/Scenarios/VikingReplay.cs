using System;

namespace NWR.Tests.Integration.Scenarios
{
    // Shared checkpoints for the slot 8 Viking with queued NPC reactions.
    // The two harnesses use independent controls and separate routes after Hela.
    internal static class VikingReplay
    {
        internal const int Capture = 194, Home = 384, Mead = 463, Fortress = 508, Balder = 586;

        internal static SeededEngine AfterStartup()
        {
            // Resume after the original slot's 271 startup draws. Placing
            // missing artifacts on touch can consume a different number.
            var rolls = new Random(57);
            for (int i = 0; i < 271; i++) rolls.Next();
            return new SeededEngine(rolls);
        }
    }
}
