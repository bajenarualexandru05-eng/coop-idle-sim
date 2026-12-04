using GoldenCoop.Core;
using GoldenCoop.Data;

namespace GoldenCoop.Economy
{
    /// <summary>
    /// Moves eggs through Nests -> Tray -> Cartons -> Stall each tick, handles grain,
    /// the boost timer, and manual taps. All income flows through <see cref="Wallet.EarnCash"/>.
    /// </summary>
    public sealed class PipelineSystem
    {
        private readonly GameSession session;

        public PipelineSystem(GameSession session) => this.session = session;

        private GameState State => session.State;
        private GameDatabase Db => session.Database;

        /// <summary>Eggs laid in the last tick, per breed index (used by orders).</summary>
        public BigDouble[] LastLaidPerBreed { get; private set; } = new BigDouble[0];
        public BigDouble LastLaidTotal { get; private set; }
        public BigDouble LastGoldenLaid { get; private set; }
        public bool NestsFull { get; private set; }

        public void Tick(double dt, ProductionSnapshot snap)
        {
            var run = State.Run;
            if (LastLaidPerBreed.Length != Db.breeds.Count) LastLaidPerBreed = new BigDouble[Db.breeds.Count];

            // --- Boost timer (game time).
            if (State.Boosts.ProductionBoostSeconds > 0)
            {
                State.Boosts.ProductionBoostSeconds -= dt;
                if (State.Boosts.ProductionBoostSeconds <= 0)
                {
                    State.Boosts.ProductionBoostSeconds = 0;
                    session.Events.RaiseToast("2x Production Boost has ended.", ToastKind.Info);
                }
            }

            // --- Grain: regrow, then chickens eat. Running out only removes the Well-Fed bonus.
            var grain = State.Wallet.Grain + (snap.GrainRegen - snap.GrainConsumption) * dt;
            State.Wallet.Grain = BigDouble.Clamp(grain, BigDouble.Zero, snap.GrainCapacity);

            // --- Laying into nests (chickens pause when nests are full).
            BigDouble wantLay = snap.LayRate * dt;
            BigDouble space = BigDouble.Max(BigDouble.Zero, snap.NestCapacity - run.Nests.Count);
            BigDouble laid = BigDouble.Min(wantLay, space);
            NestsFull = wantLay.IsPositive && laid < wantLay;
            LastLaidTotal = laid;
            LastGoldenLaid = BigDouble.Zero;

            if (laid.IsPositive)
            {
                BigDouble fraction = laid / wantLay;
                BigDouble value = BigDouble.Zero;
                for (int i = 0; i < Db.breeds.Count; i++)
                {
                    var rate = snap.BreedLayRates[i];
                    if (!rate.IsPositive) { LastLaidPerBreed[i] = BigDouble.Zero; continue; }
                    BigDouble breedLaid = rate * dt * fraction;
                    LastLaidPerBreed[i] = breedLaid;
                    value += breedLaid * snap.BreedEggBaseValues[i];
                    LastGoldenLaid += breedLaid * snap.BreedGoldenChance[i];
                    var bs = run.GetBreed(Db.breeds[i].id);
                    bs.EggsLaidThisRun += breedLaid;
                }
                run.Nests.Add(laid, value);
                run.TotalEggsLaid += laid;
                run.GoldenEggsLaid += LastGoldenLaid;
            }
            else
            {
                for (int i = 0; i < LastLaidPerBreed.Length; i++) LastLaidPerBreed[i] = BigDouble.Zero;
            }

            // --- Stages.
            MoveCollect(snap.CollectRate * dt);
            MovePack(snap.PackRate * dt, snap.ActiveCarton);
            SellCartons(snap.SellCartonRate * dt);

            run.RunSeconds += dt;
            State.Stats.TotalPlaySeconds += dt;
        }

        private void MoveCollect(BigDouble eggs)
        {
            var (count, value) = State.Run.Nests.Take(eggs);
            if (count.IsPositive) State.Run.Tray.Add(count, value);
        }

        private void MovePack(BigDouble eggs, CartonDefinition carton)
        {
            int perCarton = carton != null ? carton.eggsPerCarton : 6;
            double mult = carton != null ? carton.valueMultiplier : 1d;
            var (count, value) = State.Run.Tray.Take(eggs);
            if (count.IsPositive) State.Run.Cartons.Add(count / perCarton, value * mult);
        }

        private void SellCartons(BigDouble cartons)
        {
            var (count, value) = State.Run.Cartons.Take(cartons);
            if (!count.IsPositive) return;
            session.Wallet.EarnCash(value * session.Production.SaleMultiplier());
        }

        // ------------------------------------------------------------------ taps

        /// <summary>Tapping the coop lays bonus eggs straight into the nests.</summary>
        public BigDouble TapCoop()
        {
            var snap = session.Snapshot;
            var balance = Db.balance;
            BigDouble eggs = BigDouble.Max(BigDouble.One, snap.LayRate * balance.coopTapLaySeconds) * session.Stats.Get(StatType.TapPower);
            BigDouble space = BigDouble.Max(BigDouble.Zero, snap.NestCapacity - State.Run.Nests.Count);
            eggs = BigDouble.Min(eggs, space);
            if (!eggs.IsPositive)
            {
                session.Events.RaiseToast("Nests are full! Collect the eggs first.", ToastKind.Warning);
                return BigDouble.Zero;
            }
            BigDouble avg = snap.AverageBaseValue.IsPositive ? snap.AverageBaseValue : FirstBreedValue();
            State.Run.Nests.Add(eggs, eggs * avg);
            State.Run.TotalEggsLaid += eggs;
            State.Stats.TotalTaps++;
            session.Events.RaiseStateChanged();
            return eggs;
        }

        /// <summary>Tapping a stage instantly processes a few seconds of its full capacity.</summary>
        public BigDouble TapStage(PipelineStage stage)
        {
            var snap = session.Snapshot;
            var def = Db.GetStage(stage);
            double seconds = (def != null ? def.tapSeconds : 2d) * session.Stats.GetDouble(StatType.TapPower);
            BigDouble moved;
            switch (stage)
            {
                case PipelineStage.Collect:
                    moved = BigDouble.Min(State.Run.Nests.Count, snap.CollectCapacity * seconds);
                    MoveCollect(moved);
                    break;
                case PipelineStage.Pack:
                    moved = BigDouble.Min(State.Run.Tray.Count, snap.PackCapacity * seconds);
                    MovePack(moved, snap.ActiveCarton);
                    break;
                default:
                    moved = BigDouble.Min(State.Run.Cartons.Count, snap.SellCartonCapacity * seconds);
                    SellCartons(moved);
                    break;
            }
            State.Stats.TotalTaps++;
            session.Events.RaiseStateChanged();
            return moved;
        }

        private BigDouble FirstBreedValue() => Db.breeds.Count > 0 ? Db.breeds[0].eggValue : BigDouble.One;
    }
}
