using System;

namespace DrawArrow
{
    internal static class ReminderHours
    {
        // Morning 05–10, midday 11–13, afternoon 14–17, evening 18–04.
        static readonly int[] DefaultHours = { 9, 12, 15, 20 };
        static readonly (int First, int Second)[] AllowedPairs = { (0, 3), (1, 3), (0, 2) };

        internal static (int First, int Second) Choose(int[] visits)
        {
            var preferredHours = (int[])DefaultHours.Clone();
            var periodVisits = new int[4];
            if (visits != null)
            {
                for (int hour = 0; hour < visits.Length; hour++)
                {
                    if (visits[hour] == 0)
                        continue;

                    int period = PeriodOf(hour);
                    periodVisits[period] += visits[hour];
                    int current = preferredHours[period];
                    if (visits[current] <= visits[hour])
                        preferredHours[period] = hour;
                }
            }

            // Prefer two active periods, then the pair that covers the most visits.
            // The order of AllowedPairs gives preference to 09:00/20:00 defaults.
            var best = AllowedPairs[0];
            int bestCoverage = -1;
            int bestVisits = -1;
            foreach (var pair in AllowedPairs)
            {
                int firstVisits = periodVisits[pair.First];
                int secondVisits = periodVisits[pair.Second];
                int coverage = (firstVisits > 0 ? 1 : 0) + (secondVisits > 0 ? 1 : 0);
                int totalVisits = firstVisits + secondVisits;
                if (coverage < bestCoverage || (coverage == bestCoverage && totalVisits <= bestVisits))
                    continue;

                best = pair;
                bestCoverage = coverage;
                bestVisits = totalVisits;
            }

            int first = preferredHours[best.First];
            int second = preferredHours[best.Second];
            return (Math.Min(first, second), Math.Max(first, second));
        }

        static int PeriodOf(int hour)
        {
            if (hour >= 5 && hour < 11) return 0;
            if (hour >= 11 && hour < 14) return 1;
            if (hour >= 14 && hour < 18) return 2;
            return 3;
        }
    }
}
