using System;

namespace GoldenCoop.Core
{
    public interface IClock
    {
        DateTimeOffset UtcNow { get; }
        long UnixSeconds { get; }
        long UnixMilliseconds { get; }
    }

    /// <summary>
    /// UTC wall clock with a debug offset. The offset lets the debug panel fake time away
    /// (to test offline progress) without touching the device clock.
    /// </summary>
    public sealed class GameClock : IClock
    {
        public TimeSpan DebugOffset { get; set; } = TimeSpan.Zero;

        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow + DebugOffset;
        public long UnixSeconds => UtcNow.ToUnixTimeSeconds();
        public long UnixMilliseconds => UtcNow.ToUnixTimeMilliseconds();
    }

    /// <summary>Deterministic clock for tests and headless simulations.</summary>
    public sealed class ManualClock : IClock
    {
        public DateTimeOffset Now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public DateTimeOffset UtcNow => Now;
        public long UnixSeconds => Now.ToUnixTimeSeconds();
        public long UnixMilliseconds => Now.ToUnixTimeMilliseconds();
        public void Advance(double seconds) => Now = Now.AddSeconds(seconds);
    }
}
