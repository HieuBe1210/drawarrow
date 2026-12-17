using System;

namespace DrawArrow
{
    // Tracks foreground activity intervals. Firebase owns the actual GA session ID.
    public sealed class AnalyticsSession
    {
        public const double IdleSeconds = 30;
        public bool Active { get; private set; }
        public int Generation { get; private set; }
        public event Action<int, double> Ended;

        double startedAt;
        double lastActivityAt;

        public void Begin(double now)
        {
            if (Active) return;
            Active = true;
            Generation++;
            startedAt = lastActivityAt = now;
        }

        public void Tick(double now, bool interacted)
        {
            // End the previous interval before accepting input after a long frame gap.
            if (Active && now - lastActivityAt > IdleSeconds) End(now);
            if (!interacted) return;
            Begin(now);
            lastActivityAt = now;
        }

        public void End(double now)
        {
            if (!Active) return;
            Active = false;
            double endedAt = Math.Min(now, lastActivityAt + IdleSeconds);
            Ended?.Invoke(Generation, Math.Max(0, endedAt - startedAt));
        }
    }
}
