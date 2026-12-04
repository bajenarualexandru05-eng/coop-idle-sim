using GoldenCoop.Core;
using GoldenCoop.Data;

namespace GoldenCoop.Tests
{
    internal static class TestUtil
    {
        public static GameSession NewSession(out ManualClock clock, int seed = 42)
        {
            clock = new ManualClock();
            return GameSession.CreateNew(DefaultGameContent.Create(), clock, seed);
        }

        public static void Pump(GoldenCoop.Monetization.MonetizationManager m, float seconds)
        {
            for (float t = 0; t < seconds; t += 0.1f) m.Update(0.1f);
        }
    }
}
