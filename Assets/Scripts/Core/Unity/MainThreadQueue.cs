using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace GoldenCoop.Core
{
    /// <summary>
    /// Thread-safe hand-off to Unity's main thread. Ad/IAP SDK callbacks (notably AdMob on Android)
    /// can fire on background threads; anything touching game state or UI must go through here.
    /// Drained every frame by SimulationLoop.
    /// </summary>
    public static class MainThreadQueue
    {
        private static readonly ConcurrentQueue<Action> Queue = new ConcurrentQueue<Action>();

        public static void Enqueue(Action action)
        {
            if (action != null) Queue.Enqueue(action);
        }

        public static void Drain()
        {
            while (Queue.TryDequeue(out var action))
            {
                try { action(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
    }
}
