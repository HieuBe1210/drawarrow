using System;
using System.Collections.Generic;
using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
        DateTime? requestedDailyDate;
        DailyRunState dailyRunToRestore;
        readonly List<int> dailyRemovedArrows = new List<int>();
        readonly HashSet<int> dailyDeductedArrows = new HashSet<int>();
        float dailySaveAt;

        public void StartDailyChallenge(DateTime date, bool restart = false)
        {
            if (date.Date < DailyChallengeProgress.FirstDate || date.Date > DailyChallengeProgress.LastDate)
            {
                Notify("Daily Challenge is available for 2026 and 2027.");
                return;
            }
            if (date.Date > DateTime.UtcNow.Date)
            {
                Notify("This challenge opens on its calendar day.");
                return;
            }
            requestedDailyDate = date.Date;
            try { StartGame(GameMode.Daily, -1, restart); }
            finally { requestedDailyDate = null; }
        }

        void PrepareDailyChallenge(GameMode mode, bool restart)
        {
            dailyRunToRestore = null;
            if (mode != GameMode.Daily) return;
            var date = requestedDailyDate ?? (restart && Mode == GameMode.Daily
                ? dailyDate : DailyChallengeProgress.LastAvailableDate(DateTime.UtcNow));
            bool sameBoard = Mode == GameMode.Daily && dailyDate == date.Date && Level != null;
            dailyDate = date.Date;
            DailyChallengeProgress.Ensure(Progress);
            DailyChallengeProgress.MarkEntered(Progress, dailyDate);
            var saved = DailyChallengeProgress.GetRun(Progress, dailyDate);
            if (restart)
            {
                // Restart the same board even if the level catalogue has changed since entry.
                var source = sameBoard ? Level : DailyChallengeProgress.IsValidRun(saved) ? saved.level : null;
                if (source != null)
                    dailyRunToRestore = new DailyRunState
                    {
                        date = DailyDateKey, level = source,
                        levelIndex = sameBoard ? LevelIndex : saved.levelIndex
                    };
                DailyChallengeProgress.ClearRun(Progress, dailyDate);
            }
            else
            {
                if (DailyChallengeProgress.IsValidRun(saved)) dailyRunToRestore = saved;
            }
        }

        void RestoreDailyRuntime()
        {
            dailyRemovedArrows.Clear();
            dailyDeductedArrows.Clear();
            var saved = dailyRunToRestore;
            dailyRunToRestore = null;
            if (saved != null)
            {
                bool restored = true;
                foreach (int arrow in saved.removedArrows ?? Array.Empty<int>())
                {
                    if (!Arrows.Remove(arrow)) { restored = false; break; }
                    dailyRemovedArrows.Add(arrow);
                }
                if (restored)
                {
                    hearts = saved.hearts;
                    moves = saved.moves;
                    elapsed = saved.elapsed;
                    foreach (int arrow in saved.deductedArrows ?? Array.Empty<int>())
                    {
                        dailyDeductedArrows.Add(arrow);
                        collidedArrows.Add(arrow);
                    }
                    failed = saved.failed || hearts == 0;
                    if (failed)
                    {
                        resultTransition.Begin(GameMode.Daily, LevelIndex, false);
                        toast = "No hearts left. Retry this day's challenge.";
                    }
                }
                else
                {
                    // A malformed save must not leave a half-restored board.
                    Arrows = new ArrowBoard(Level, fitInitialGaps: true);
                    dailyRemovedArrows.Clear();
                    Notify("This day's saved board could not be restored. Starting it again.");
                }
            }
            dailyChallengeOpen = dailyCollectionOpen = false;
            SaveDailyRuntime();
        }

        ArrowBoard CreateDailyBoard()
        {
            if (dailyRunToRestore == null) return new ArrowBoard(Level, fitInitialGaps: true);
            try { return new ArrowBoard(Level, fitInitialGaps: true); }
            catch (Exception error) when (error is ArgumentException || error is InvalidOperationException ||
                error is IndexOutOfRangeException || error is NullReferenceException)
            {
                // Only recover construction errors in deserialized board data. Fresh
                // resource errors still surface, rather than concealing broken content.
                dailyRunToRestore = null;
                DailyChallengeProgress.ClearRun(Progress, dailyDate);
                LevelIndex = CircuitLevels.DailyLevelIndex(dailyDate);
                Level = CircuitLevels.Load(GameMode.Daily, LevelIndex);
                Notify("This day's saved board could not be restored. Starting it again.");
                return new ArrowBoard(Level, fitInitialGaps: true);
            }
        }

        void SaveDailyRuntime()
        {
            if (Progress == null || page != Page.Game || Mode != GameMode.Daily || Arrows == null || Level == null)
                return;
            if (won)
                DailyChallengeProgress.ClearRun(Progress, dailyDate);
            else
                DailyChallengeProgress.StoreRun(Progress, new DailyRunState
                {
                    date = DailyDateKey,
                    savedAtUtcTicks = DateTime.UtcNow.Ticks,
                    levelIndex = LevelIndex,
                    level = Level,
                    removedArrows = dailyRemovedArrows.ToArray(),
                    deductedArrows = new List<int>(dailyDeductedArrows).ToArray(),
                    hearts = hearts,
                    moves = moves,
                    elapsed = elapsed,
                    failed = failed
                });
            dailySaveAt = Time.unscaledTime + 5;
            SaveStore.Save(Progress);
        }

        void TickDailySave()
        {
            if (page == Page.Game && Mode == GameMode.Daily && !won && Time.unscaledTime >= dailySaveAt)
                SaveDailyRuntime();
        }
    }
}
