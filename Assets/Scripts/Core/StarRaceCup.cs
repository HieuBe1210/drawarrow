using System;
using System.Globalization;

namespace DrawArrow
{
    public static class StarRaceCup
    {
        public static int Reward(int rank) => rank == 1 ? 5 : rank <= 3 && rank > 0 ? 4 :
            rank == 4 ? 3 : rank <= 10 && rank > 0 ? 2 : rank <= 100 && rank > 0 ? 1 : 0;

        static bool TryWeek(string key, out DateTime start)
        {
            return DateTime.TryParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out start) &&
                start.DayOfWeek == DayOfWeek.Monday;
        }

        public static bool CanClaim(StarRaceWeek week, DateTime utc) => week != null &&
            week.stars > 0 && !week.rewardClaimed && TryWeek(week.monday, out var start) &&
            start < StarRace.WeekStart(utc);

        public static bool MatchesWeek(string weekKey, DateTime archiveStart, DateTime archiveEnd)
        {
            if (!TryWeek(weekKey, out var start) || start > DateTime.MaxValue.AddDays(-7)) return false;
            // SDK archive dates are UTC even when a serializer leaves Kind unspecified.
            if (archiveStart.Kind == DateTimeKind.Local) archiveStart = archiveStart.ToUniversalTime();
            if (archiveEnd.Kind == DateTimeKind.Local) archiveEnd = archiveEnd.ToUniversalTime();
            // Unity records actual reset times within the scheduled Monday UTC hour.
            return archiveStart.Date == start && archiveStart.Hour == 0 &&
                archiveEnd.Date == start.AddDays(7) && archiveEnd.Hour == 0;
        }

        // finalRank must come from the player's entry in the matching archived leaderboard.
        public static bool TryClaim(ProgressData progress, string weekKey, int finalRank, DateTime utc, out int hints)
        {
            hints = 0;
            if (progress == null || finalRank <= 0) return false;
            var week = progress.starRaceWeeks?.Find(item => item != null && item.monday == weekKey);
            if (!CanClaim(week, utc)) return false;
            hints = Reward(finalRank);
            week.rewardRank = finalRank;
            week.rewardHints = hints;
            week.rewardClaimed = true;
            progress.freeHints += hints;
            return true;
        }
    }
}
