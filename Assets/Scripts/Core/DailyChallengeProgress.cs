using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DrawArrow
{
    [Serializable]
    public sealed class DailyRunState
    {
        public string date;
        public long savedAtUtcTicks;
        public int levelIndex;
        // Keep the board itself: a catalogue update must not change an unfinished day.
        public LevelData level;
        public int[] removedArrows = Array.Empty<int>();
        public int[] deductedArrows = Array.Empty<int>();
        public int hearts = 3, moves;
        public float elapsed;
        public bool failed;
    }

    public static class DailyChallengeProgress
    {
        public static readonly DateTime FirstDate = new DateTime(2026, 1, 1);
        public static readonly DateTime LastDate = new DateTime(2027, 12, 31);
        public static DateTime LastAvailableDate(DateTime today) => today.Date < FirstDate ? FirstDate
            : today.Date > LastDate ? LastDate : today.Date;
        public static DateTime ClampDate(DateTime date, DateTime today) => date.Date < FirstDate ? FirstDate
            : date.Date > LastAvailableDate(today) ? LastAvailableDate(today) : date.Date;

        public static string DateKey(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public static bool TryDate(string key, out DateTime date) => DateTime.TryParseExact(
            key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

        public static void Ensure(ProgressData progress)
        {
            progress.dailyWins ??= new List<string>();
            progress.dailyTimes ??= new List<DailyTime>();
            progress.dailyEntered ??= new List<string>();
            progress.dailyRuns ??= new List<DailyRunState>();
            if (TryDate(progress.lastDaily, out _) && !progress.dailyWins.Contains(progress.lastDaily))
                progress.dailyWins.Add(progress.lastDaily);
            var dates = new HashSet<string>();
            progress.dailyWins.RemoveAll(key => !TryDate(key, out _) || !dates.Add(key));
            dates.Clear();
            progress.dailyEntered.RemoveAll(key => !TryDate(key, out _) || !dates.Add(key));
            dates.Clear();
            progress.dailyRuns.RemoveAll(run => run == null || !TryDate(run.date, out _) || !dates.Add(run.date));
            foreach (string key in progress.dailyWins)
                if (!progress.dailyEntered.Contains(key)) progress.dailyEntered.Add(key);
            foreach (var run in progress.dailyRuns)
                if (!progress.dailyEntered.Contains(run.date)) progress.dailyEntered.Add(run.date);
            progress.dailyTimes.RemoveAll(time => time == null || !TryDate(time.date, out _) || time.milliseconds <= 0);
        }

        public static bool IsDayEntered(ProgressData progress, DateTime date) =>
            progress.dailyEntered?.Contains(DateKey(date)) == true || IsDayFinished(progress, date);

        public static bool IsDayFinished(ProgressData progress, DateTime date)
        {
            string key = DateKey(date);
            return progress.lastDaily == key || progress.dailyWins?.Contains(key) == true;
        }

        public static DailyRunState GetRun(ProgressData progress, DateTime date) =>
            progress.dailyRuns?.Find(run => run != null && run.date == DateKey(date));

        public static bool HasInProgressSave(ProgressData progress, DateTime date) =>
            IsValidRun(GetRun(progress, date));

        public static bool IsValidRun(DailyRunState run)
        {
            if (run == null || !IsValidGeometry(run.level) || run.levelIndex < 0 || !TryDate(run.date, out _) ||
                run.hearts < 0 || run.hearts > 3 || run.moves < 0 ||
                float.IsNaN(run.elapsed) || float.IsInfinity(run.elapsed) || run.elapsed < 0) return false;
            if (run.removedArrows?.Length > run.level.arrows.Length ||
                run.deductedArrows?.Length > run.level.arrows.Length) return false;
            var removed = new HashSet<int>();
            foreach (int arrow in run.removedArrows ?? Array.Empty<int>())
                if ((uint)arrow >= run.level.arrows.Length || !removed.Add(arrow)) return false;
            foreach (int arrow in run.deductedArrows ?? Array.Empty<int>())
                if ((uint)arrow >= run.level.arrows.Length) return false;
            return removed.Count < run.level.arrows.Length;
        }

        static bool IsValidGeometry(LevelData level)
        {
            // Daily uses flat boards. Bound work before ArrowBoard expands the saved
            // paths, rather than trusting coordinates deserialized from PlayerPrefs.
            const int maxDimension = ArrowBoard.ExtendedGridSteps + 1;
            const int maxExpandedPoints = 100000;
            if (level?.arrows == null || level.arrows.Length == 0 || level.arrows.Length > 4096 ||
                level.width <= 0 || level.width > maxDimension || level.height <= 0 || level.height > maxDimension ||
                level.depth < 0 || level.depth > 1 ||
                !float.IsFinite(level.arrowVisualScale) || level.arrowVisualScale < 0 || level.arrowVisualScale > 100)
                return false;
            if (level.packedFitBounds != null && level.packedFitBounds.Length != 0)
            {
                if (level.packedFitBounds.Length != 2) return false;
                foreach (float bound in level.packedFitBounds)
                    if (!float.IsFinite(bound) || bound < 0 || bound >= maxDimension) return false;
            }
            int cells = level.width * level.height;
            long expanded = 0;
            foreach (var arrow in level.arrows)
            {
                if (arrow?.points == null || arrow.points.Length == 0 || arrow.points.Length > maxExpandedPoints ||
                    Math.Abs((long)arrow.dx) >= maxDimension || Math.Abs((long)arrow.dy) >= maxDimension)
                    return false;
                expanded++;
                for (int index = 0; index < arrow.points.Length; index++)
                {
                    int point = arrow.points[index];
                    if (point < 0 || point >= cells) return false;
                    if (index > 0)
                    {
                        int previous = arrow.points[index - 1];
                        expanded += Math.Max(1, Math.Abs(point % level.width - previous % level.width) +
                            Math.Abs(point / level.width - previous / level.width));
                    }
                    if (expanded > maxExpandedPoints) return false;
                }
            }
            return true;
        }

        public static void MarkEntered(ProgressData progress, DateTime date)
        {
            progress.dailyEntered ??= new List<string>();
            string key = DateKey(date);
            if (!progress.dailyEntered.Contains(key)) progress.dailyEntered.Add(key);
        }

        public static void StoreRun(ProgressData progress, DailyRunState run)
        {
            progress.dailyRuns ??= new List<DailyRunState>();
            progress.dailyRuns.RemoveAll(value => value == null || value.date == run.date);
            progress.dailyRuns.Add(run);
        }

        public static void ClearRun(ProgressData progress, DateTime date) =>
            progress.dailyRuns?.RemoveAll(run => run != null && run.date == DateKey(date));

        public static int GetMonthProgress(ProgressData progress, int year, int month)
        {
            int completed = 0;
            for (int day = 1; day <= DateTime.DaysInMonth(year, month); day++)
                if (IsDayFinished(progress, new DateTime(year, month, day))) completed++;
            return completed;
        }

        public static bool HasMonthCup(ProgressData progress, int year, int month) =>
            GetMonthProgress(progress, year, month) == DateTime.DaysInMonth(year, month);
    }
}
