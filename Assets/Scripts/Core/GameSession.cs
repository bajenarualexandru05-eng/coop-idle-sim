using System;
using GoldenCoop.Data;
using GoldenCoop.Economy;
using GoldenCoop.Progression;

namespace GoldenCoop.Core
{
    /// <summary>
    /// Composition root of the gameplay model (plain C#, no MonoBehaviour).
    /// Owns state, data, events and every gameplay system. The Unity layer (SimulationLoop, UI,
    /// monetization) talks to the game only through this object, and the headless pacing
    /// simulation/tests drive exactly the same code.
    /// </summary>
    public sealed class GameSession
    {
        public GameDatabase Database { get; }
        public GameState State { get; private set; }
        public GameEvents Events { get; }
        public IClock Clock { get; }

        public StatSheet Stats { get; }
        public ProductionModel Production { get; }
        public Wallet Wallet { get; }
        public PipelineSystem Pipeline { get; }
        public PurchaseService Purchases { get; }
        public OrderSystem Orders { get; }
        public BoostService Boosts { get; }
        public GemShopService GemShop { get; }
        public PrestigeAscensionSystem Progression { get; }
        public OfflineProgressCalculator Offline { get; }

        /// <summary>Rates as of the last tick (or last RefreshSnapshot call).</summary>
        public ProductionSnapshot Snapshot { get; private set; }

        private GameSession(GameDatabase db, GameState state, IClock clock, int seed)
        {
            Database = db ?? throw new ArgumentNullException(nameof(db));
            State = state ?? throw new ArgumentNullException(nameof(state));
            Clock = clock ?? new GameClock();
            Events = new GameEvents();

            Stats = new StatSheet(db, () => State, Events);
            Production = new ProductionModel(db, () => State, Stats);
            Wallet = new Wallet(this);
            Pipeline = new PipelineSystem(this);
            Purchases = new PurchaseService(this);
            Orders = new OrderSystem(this, seed);
            Boosts = new BoostService(this);
            GemShop = new GemShopService(this);
            Progression = new PrestigeAscensionSystem(this);
            Offline = new OfflineProgressCalculator(this);

            Normalize();
            RefreshSnapshot();
        }

        /// <summary>Starts a brand-new farm.</summary>
        public static GameSession CreateNew(GameDatabase db, IClock clock = null, int seed = 0)
        {
            var session = new GameSession(db, new GameState(), clock, seed == 0 ? Environment.TickCount : seed);
            session.State.Wallet.Gems = db.balance.startingGems;
            session.State.Stats.CreatedUnixMs = session.Clock.UnixMilliseconds;
            session.State.Stats.LastSaveUnixMs = session.State.Stats.CreatedUnixMs;
            session.Progression.StartNewRun();
            return session;
        }

        /// <summary>Resumes from a loaded state.</summary>
        public static GameSession FromState(GameDatabase db, GameState state, IClock clock = null, int seed = 0)
            => new GameSession(db, state, clock, seed == 0 ? Environment.TickCount : seed);

        /// <summary>Advances the simulation by <paramref name="dt"/> seconds of game time.</summary>
        public void Tick(double dt)
        {
            if (dt <= 0) return;
            RefreshSnapshot();
            Pipeline.Tick(dt, Snapshot);
            Orders.Tick(Pipeline);
        }

        /// <summary>Fast-forward used by the debug panel: runs real ticks so buffers/orders behave exactly as in play.</summary>
        public void Advance(double seconds, double step = 0.25d)
        {
            while (seconds > 1e-9)
            {
                double dt = Math.Min(step, seconds);
                Tick(dt);
                seconds -= dt;
            }
            Events.RaiseStateChanged();
        }

        public void RefreshSnapshot() => Snapshot = Production.Compute();

        /// <summary>Makes a loaded/old save consistent with the current data (new breeds, array sizes, ...).</summary>
        private void Normalize()
        {
            var run = State.Run;
            if (run.StageLevels == null || run.StageLevels.Length != 3) run.StageLevels = Resize(run.StageLevels);
            if (run.Managers == null || run.Managers.Length != 3)
            {
                var m = new bool[3];
                if (run.Managers != null) Array.Copy(run.Managers, m, Math.Min(3, run.Managers.Length));
                run.Managers = m;
            }
            foreach (var breed in Database.breeds)
            {
                var bs = run.GetBreed(breed.id);
                if (breed.coopUnlockCost.IsZero && Purchases.IsCoopAvailable(breed, out _)) bs.Unlocked = true;
            }
            Stats.Invalidate();
        }

        private static int[] Resize(int[] source)
        {
            var result = new int[3];
            if (source != null) Array.Copy(source, result, Math.Min(3, source.Length));
            return result;
        }

        /// <summary>Hard reset: wipes everything and starts a brand-new farm in this session.</summary>
        public void ResetToNewGame()
        {
            ReplaceState(new GameState());
            State.Wallet.Gems = Database.balance.startingGems;
            State.Stats.CreatedUnixMs = Clock.UnixMilliseconds;
            State.Stats.LastSaveUnixMs = State.Stats.CreatedUnixMs;
            Progression.StartNewRun();
        }

        /// <summary>
        /// Replaces the whole state (import / hard reset). Systems keep working because they read
        /// state through the session.
        /// </summary>
        public void ReplaceState(GameState newState)
        {
            State = newState ?? throw new ArgumentNullException(nameof(newState));
            Normalize();
            Events.RaiseStatsInvalidated();
            RefreshSnapshot();
        }
    }
}
