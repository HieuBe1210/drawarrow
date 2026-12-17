using System;

namespace DrawArrow
{
    public static class DailyWinRanking
    {
        // Keep days in the integer part and the earlier achievement ahead in the
        // fractional part. Full UTC ticks in metadata resolve floating-point ties.
        public static double Score(int days, long reachedAtUtcTicks)
        {
            if (days <= 0 || reachedAtUtcTicks <= 0 || reachedAtUtcTicks > DateTime.MaxValue.Ticks) return 0;
            return days + .5 * (1 - reachedAtUtcTicks / (double)DateTime.MaxValue.Ticks);
        }

        public static int Days(double score) => double.IsNaN(score) || double.IsInfinity(score) ||
            score <= 0 || score >= int.MaxValue ? 0 : (int)Math.Floor(score);

        public static bool IsCurrent(int days, string lastWinDate, long reachedAtUtcTicks, DateTime utc) =>
            days > 0 && reachedAtUtcTicks > 0 && reachedAtUtcTicks <= utc.Ticks &&
            DailyChallengeProgress.TryDate(lastWinDate, out var date) &&
            date <= utc.Date && date >= utc.Date.AddDays(-1);
    }
}
