using System;
using GoldenCoop.Progression;
using UnityEngine;

namespace GoldenCoop.Core
{
    /// <summary>
    /// Drives the game: fixed-step simulation ticks, main-thread queue, monetization timers,
    /// throttled autosave, and save/offline handling around app pause, resume and quit.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class SimulationLoop : MonoBehaviour
    {
        [Tooltip("Debug time multiplier (Debug Panel). 1 = real time.")]
        [SerializeField] private float timeScale = 1f;

        private GameContext ctx;
        private double accumulator;
        private double autosaveTimer;
        private bool saveRequested;

        /// <summary>Raised when the app returns from the background with offline earnings to show.</summary>
        public event Action<OfflineReport> ResumedWithOfflineProgress;

        public float TimeScale { get => timeScale; set => timeScale = Mathf.Clamp(value, 0f, 100f); }
        public bool IsRunning => ctx != null;

        public void Initialize(GameContext context) => ctx = context;

        private void Update()
        {
            MainThreadQueue.Drain();
            if (ctx == null) return;

            float dt = Time.unscaledDeltaTime;
            ctx.Monetization.Update(dt);

            var session = ctx.Session;
            double step = 1d / Math.Max(1, session.Database.balance.ticksPerSecond);
            // Clamp frame hitches; long gaps (backgrounding) are handled by offline progress instead.
            accumulator += Math.Min(dt, 0.5f) * timeScale;
            int maxSteps = 20 + (int)(timeScale * 10);
            int steps = 0;
            while (accumulator >= step && steps++ < maxSteps)
            {
                session.Tick(step);
                accumulator -= step;
            }
            if (steps >= maxSteps) accumulator = 0; // drop backlog rather than spiral

            autosaveTimer += dt;
            if (saveRequested || autosaveTimer >= session.Database.balance.autosaveIntervalSeconds)
                SaveNow();
        }

        /// <summary>Saves immediately (purchases, prestige, settings changes, pause/quit).</summary>
        public void SaveNow()
        {
            if (ctx == null) return;
            saveRequested = false;
            autosaveTimer = 0;
            if (ctx.Saves.Save(ctx.Session.State)) ctx.Session.Events.RaiseSaved();
            else Debug.LogWarning("[GoldenCoop] Save failed: " + ctx.Saves.LastError);
        }

        /// <summary>Coalesces many save requests into one save on the next frame.</summary>
        public void RequestSave() => saveRequested = true;

        /// <summary>Debug: simulate N seconds of real play right now (runs real ticks).</summary>
        public void FastForward(double seconds)
        {
            if (ctx == null) return;
            ctx.Session.Advance(seconds, 0.25d);
            ctx.Session.Events.RaiseToast($"Fast-forwarded {GoldenCoop.Core.BigDoubleFormatter.Duration(seconds)}", ToastKind.Info);
        }

        /// <summary>Debug: pretend the app was closed for N seconds and show the Welcome Back flow.</summary>
        public void SimulateTimeAway(double seconds)
        {
            if (ctx == null) return;
            long now = ctx.Clock.UnixMilliseconds;
            var report = ctx.Session.Offline.Calculate(now - (long)(seconds * 1000d), now);
            ResumedWithOfflineProgress?.Invoke(report);
        }

        private void OnApplicationPause(bool paused)
        {
            if (ctx == null) return;
            if (paused)
            {
                SaveNow();
                return;
            }

            // Resumed: credit the time spent in the background.
            long now = ctx.Clock.UnixMilliseconds;
            var report = ctx.Session.Offline.Calculate(ctx.Session.State.Stats.LastSaveUnixMs, now);
            bool shortAbsence = report.ElapsedSeconds < ctx.Session.Database.balance.minOfflineSecondsForPopup;
            // Rewarded ads pause the app on some devices; never show "Welcome back" right after an ad.
            if (shortAbsence || ctx.Monetization.IsBusy) ctx.Session.Offline.Claim(report, 1d, showToast: false);
            else ResumedWithOfflineProgress?.Invoke(report);
            ctx.Session.State.Stats.LastSaveUnixMs = now;
        }

        private void OnApplicationQuit() => SaveNow();
    }
}
