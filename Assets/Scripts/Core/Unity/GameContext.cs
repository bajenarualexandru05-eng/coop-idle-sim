using GoldenCoop.Monetization;
using GoldenCoop.Persistence;
using GoldenCoop.UI;

namespace GoldenCoop.Core
{
    /// <summary>Everything the presentation layer needs, built once by GameBootstrapper and handed to the UI.</summary>
    public sealed class GameContext
    {
        public GameSession Session;
        public MonetizationManager Monetization;
        /// <summary>Non-null only when the mock service is active (Editor / dev builds); drives the Debug Panel.</summary>
        public MockMonetizationService MockMonetization;
        public SaveSystem Saves;
        public SimulationLoop Loop;
        public GameBootstrapper Bootstrapper;
        public GameClock Clock;
        public UIRoot UI;

        public bool IsDevBuild => UnityEngine.Application.isEditor || UnityEngine.Debug.isDebugBuild;
    }
}
