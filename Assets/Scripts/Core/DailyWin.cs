using System;

namespace DrawArrow
{
    [Serializable]
    public sealed class DailyWinData
    {
        public string firstSeenDate, lastWinDate;
        public int streakDays, bestStreak, claimedMask;
        public long streakReachedAtUtcTicks;
    }

    public static class DailyWin
    {
        public static int RewardHints(int day) => day >= 1 && day <= 7 ? (day == 7 ? 3 : 1) : 0;
        public static int CycleDay(ProgressData progress) => progress.dailyWin?.streakDays > 0
            ? (progress.dailyWin.streakDays - 1) % 7 + 1 : 0;

        public static void Ensure(ProgressData progress, DateTime utc, bool existingSave = false)
        {
            progress.dailyWin ??= new DailyWinData();
            var data = progress.dailyWin;
            if (!DailyChallengeProgress.TryDate(data.firstSeenDate, out _))
                data.firstSeenDate = DailyChallengeProgress.DateKey(existingSave && progress.hasStartedGame
                    ? utc.Date.AddDays(-1) : utc.Date);
            data.streakDays = Math.Max(0, data.streakDays);
            data.bestStreak = Math.Max(data.streakDays, data.bestStreak);
            data.claimedMask &= 127;
            if (!DailyChallengeProgress.TryDate(data.lastWinDate, out var last) || (utc.Date - last).Days > 1)
            {
                data.streakDays = 0;
                data.streakReachedAtUtcTicks = 0;
                data.claimedMask = 0;
            }
            // Older saves did not record achievement time. Start at first observation
            // rather than inventing an earlier timestamp and unfair tie priority.
            if (data.streakDays > 0 && data.streakReachedAtUtcTicks <= 0)
                data.streakReachedAtUtcTicks = utc.Ticks;
        }

        public static bool IsUnlocked(ProgressData progress, DateTime utc)
        {
            Ensure(progress, utc);
            return progress.SelectedClassicIndex >= 2 &&
                DailyChallengeProgress.TryDate(progress.dailyWin.firstSeenDate, out var first) && utc.Date > first;
        }

        public static bool WonToday(ProgressData progress, DateTime utc) =>
            progress.dailyWin?.lastWinDate == DailyChallengeProgress.DateKey(utc);

        public static bool RecordClear(ProgressData progress, GameMode mode, DateTime utc, DateTime challengeDate)
        {
            if (!IsUnlocked(progress, utc) ||
                (mode != GameMode.Classic && (mode != GameMode.Daily || challengeDate.Date != utc.Date))) return false;
            var data = progress.dailyWin;
            bool hasLast = DailyChallengeProgress.TryDate(data.lastWinDate, out var last);
            // Repeated callbacks and a device clock moving backwards cannot award another day.
            if (hasLast && last >= utc.Date) return false;
            bool consecutive = hasLast && last == utc.Date.AddDays(-1) && data.streakDays > 0;
            if (!consecutive || CycleDay(progress) == 7) data.claimedMask = 0;
            data.streakDays = consecutive ? data.streakDays + 1 : 1;
            data.streakReachedAtUtcTicks = utc.Ticks;
            data.bestStreak = Math.Max(data.bestStreak, data.streakDays);
            data.lastWinDate = DailyChallengeProgress.DateKey(utc);
            return true;
        }

        public static bool IsClaimed(ProgressData progress, int day) => day >= 1 && day <= 7 &&
            (progress.dailyWin.claimedMask & (1 << (day - 1))) != 0;

        public static int AvailableHints(ProgressData progress, DateTime utc)
        {
            Ensure(progress, utc);
            if (!IsUnlocked(progress, utc) ||
                !DailyChallengeProgress.TryDate(progress.dailyWin.lastWinDate, out var last) || last > utc.Date) return 0;
            int hints = 0;
            for (int day = 1; day <= CycleDay(progress); day++)
                if (!IsClaimed(progress, day)) hints += RewardHints(day);
            return hints;
        }

        public static int ClaimAvailable(ProgressData progress, DateTime utc)
        {
            int hints = AvailableHints(progress, utc);
            if (hints <= 0) return 0;
            progress.dailyWin.claimedMask |= (1 << CycleDay(progress)) - 1;
            progress.freeHints += hints;
            return hints;
        }
    }
}
