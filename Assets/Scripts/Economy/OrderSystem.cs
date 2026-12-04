using System;
using System.Collections.Generic;
using GoldenCoop.Core;
using GoldenCoop.Data;

namespace GoldenCoop.Economy
{
    /// <summary>
    /// Customer/bakery orders. Orders ask for eggs (any, a breed, or Golden) laid while the order is
    /// active; when filled, the player taps Deliver for bonus Cash (and sometimes Gems).
    /// Sizes and rewards are computed from current production so orders scale with the game.
    /// Orders run on run-time, so they pause while the game is closed.
    /// </summary>
    public sealed class OrderSystem
    {
        private readonly GameSession session;
        private readonly Random rng;

        public OrderSystem(GameSession session, int seed)
        {
            this.session = session;
            rng = new Random(seed);
        }

        private GameState State => session.State;
        private GameDatabase Db => session.Database;
        public IReadOnlyList<OrderState> Orders => State.Run.Orders;

        public void Tick(PipelineSystem pipeline)
        {
            var run = State.Run;

            // Progress & expiry.
            for (int i = run.Orders.Count - 1; i >= 0; i--)
            {
                var order = run.Orders[i];
                if (order.IsReady) continue; // filled orders wait for the player
                order.Progress = BigDouble.Min(order.Quantity, order.Progress + LaidFor(order, pipeline));
                if (order.IsReady)
                {
                    session.Events.RaiseToast($"Order ready: {CustomerOf(order)} — tap Deliver!", ToastKind.Success);
                    session.Events.RaiseStateChanged();
                }
                else if (run.RunSeconds >= order.ExpiresAtRunTime)
                {
                    run.Orders.RemoveAt(i);
                    session.Events.RaiseOrderExpired(order);
                    session.Events.RaiseStateChanged();
                }
            }

            // Spawning.
            if (run.RunSeconds >= run.NextOrderAtRunTime)
            {
                if (run.Orders.Count < Db.balance.maxActiveOrders) TrySpawnOrder();
                ScheduleNext();
            }
        }

        private BigDouble LaidFor(OrderState order, PipelineSystem pipeline)
        {
            var template = Db.Get<OrderTemplateDefinition>(order.TemplateId);
            if (template == null) return pipeline.LastLaidTotal;
            switch (template.requestKind)
            {
                case OrderRequestKind.GoldenEggs: return pipeline.LastGoldenLaid;
                case OrderRequestKind.BreedEggs:
                    int index = Db.breeds.FindIndex(b => b.id == order.BreedId);
                    return index >= 0 && index < pipeline.LastLaidPerBreed.Length ? pipeline.LastLaidPerBreed[index] : BigDouble.Zero;
                default: return pipeline.LastLaidTotal;
            }
        }

        public void ScheduleNext()
        {
            var b = Db.balance;
            State.Run.NextOrderAtRunTime = State.Run.RunSeconds + b.orderSpawnMinSeconds + rng.NextDouble() * (b.orderSpawnMaxSeconds - b.orderSpawnMinSeconds);
        }

        public OrderState TrySpawnOrder()
        {
            var snap = session.Snapshot;
            if (!snap.LayRate.IsPositive) return null;

            // Weighted pick among eligible templates.
            var eligible = new List<OrderTemplateDefinition>();
            float total = 0f;
            foreach (var t in Db.orderTemplates)
            {
                if (t == null || State.Run.CashEarned.ToDouble() < t.minRunCash) continue;
                if (t.requestKind == OrderRequestKind.GoldenEggs && !snap.GoldenLayRate.IsPositive) continue;
                eligible.Add(t);
                total += t.weight;
            }
            if (eligible.Count == 0) return null;

            float roll = (float)rng.NextDouble() * total;
            var template = eligible[eligible.Count - 1];
            foreach (var t in eligible)
            {
                roll -= t.weight;
                if (roll <= 0f) { template = t; break; }
            }

            var order = new OrderState
            {
                OrderId = "o" + (++State.Run.OrderSerial),
                TemplateId = template.id,
                ExpiresAtRunTime = State.Run.RunSeconds + template.durationSeconds,
            };

            BigDouble matchingRate = snap.LayRate;
            if (template.requestKind == OrderRequestKind.GoldenEggs) matchingRate = snap.GoldenLayRate;
            else if (template.requestKind == OrderRequestKind.BreedEggs)
            {
                // Pick a random owned breed.
                var owned = new List<int>();
                for (int i = 0; i < Db.breeds.Count; i++)
                    if (snap.BreedLayRates[i].IsPositive) owned.Add(i);
                int pick = owned[rng.Next(owned.Count)];
                order.BreedId = Db.breeds[pick].id;
                matchingRate = snap.BreedLayRates[pick];
            }

            order.Quantity = BigDouble.Ceiling(BigDouble.Max(template.minimumQuantity, matchingRate * template.quantitySeconds));
            BigDouble income = BigDouble.Max(snap.IncomePerSecond, snap.LayRate * snap.SaleValuePerEgg * 0.5d);
            order.CashReward = BigDouble.Max(25d, income * template.cashRewardSeconds * session.Stats.Get(StatType.OrderReward));
            order.GemReward = rng.NextDouble() < template.gemChance ? template.gemReward : 0;

            State.Run.Orders.Add(order);
            session.Events.RaiseOrderSpawned(order);
            session.Events.RaiseToast($"New order from {template.customerName}!", ToastKind.Info);
            session.Events.RaiseStateChanged();
            return order;
        }

        public bool TryDeliver(OrderState order)
        {
            if (order == null || !order.IsReady || !State.Run.Orders.Contains(order)) return false;
            State.Run.Orders.Remove(order);
            session.Wallet.EarnCash(order.CashReward);
            State.Stats.OrdersCompleted++;
            string gems = order.GemReward > 0 ? $" + {order.GemReward} Gems" : "";
            session.Events.RaiseToast($"Delivered to {CustomerOf(order)}: +{BigDoubleFormatter.Cash(order.CashReward)}{gems}", ToastKind.Reward);
            if (order.GemReward > 0) session.Wallet.AddGems(order.GemReward);
            session.Events.RaiseOrderCompleted(order);
            session.Events.RaiseStateChanged();
            return true;
        }

        /// <summary>Instantly fills an order (rewarded ad "Order Rush").</summary>
        public bool Rush(OrderState order)
        {
            if (order == null || order.IsReady) return false;
            order.Progress = order.Quantity;
            session.Events.RaiseStateChanged();
            return true;
        }

        public bool HasRushableOrder()
        {
            foreach (var o in State.Run.Orders) if (!o.IsReady) return true;
            return false;
        }

        public OrderState FirstRushableOrder()
        {
            foreach (var o in State.Run.Orders) if (!o.IsReady) return o;
            return null;
        }

        public string CustomerOf(OrderState order)
        {
            var t = Db.Get<OrderTemplateDefinition>(order.TemplateId);
            return t != null ? t.customerName : "Customer";
        }

        /// <summary>English description, e.g. "120 Jumbo Speckled eggs".</summary>
        public string DescribeRequest(OrderState order)
        {
            var t = Db.Get<OrderTemplateDefinition>(order.TemplateId);
            string qty = BigDoubleFormatter.Format(order.Quantity);
            if (t == null) return qty + " eggs";
            switch (t.requestKind)
            {
                case OrderRequestKind.GoldenEggs: return qty + " Golden eggs";
                case OrderRequestKind.BreedEggs:
                    var breed = Db.Get<BreedDefinition>(order.BreedId);
                    return $"{qty} {(breed != null ? breed.displayName : "special")} eggs";
                default: return qty + " eggs";
            }
        }
    }
}
