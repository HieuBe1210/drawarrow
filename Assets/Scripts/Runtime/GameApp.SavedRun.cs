using System;
using System.Collections.Generic;
using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
        float runSaveAt;

        bool TryResumeSavedRun()
        {
            var candidates = new List<(long savedAt, ArrowRunState arrow, DailyRunState daily)>();
            foreach (var run in Progress.arrowRuns ?? new List<ArrowRunState>())
                if (run != null) candidates.Add((run.savedAtUtcTicks, run, null));
            foreach (var run in Progress.dailyRuns ?? new List<DailyRunState>())
                if (run != null) candidates.Add((run.savedAtUtcTicks, null, run));
            // Existing saves without timestamps still resume; new saves select the
            // most recently played unfinished run across Classic, Daily and side modes.
            candidates.Sort((a, b) => b.savedAt.CompareTo(a.savedAt));
            foreach (var candidate in candidates)
            {
                if (candidate.arrow is ArrowRunState run)
                {
                    if (!CircuitLevels.SupportsMode(run.mode) || run.mode == GameMode.Daily ||
                        (uint)run.levelIndex >= CircuitLevels.LevelCount(run.mode) ||
                        (run.mode != GameMode.Classic && !FeatureUnlocks.MoreGamesUnlocked(Progress))) continue;
                    var level = CircuitLevels.Load(run.mode, run.levelIndex);
                    if (!ArrowRunProgress.TryRestore(run, run.mode, run.levelIndex, level, out _)) continue;
                    StartGame(run.mode, run.levelIndex);
                    return true;
                }
                var daily = candidate.daily;
                if (!FeatureUnlocks.DailyUnlocked(Progress) || !DailyChallengeProgress.IsValidRun(daily) ||
                    !DailyChallengeProgress.TryDate(daily.date, out var date) ||
                    date < DailyChallengeProgress.FirstDate || date > DailyChallengeProgress.LastAvailableDate(DateTime.UtcNow)) continue;
                StartDailyChallenge(date);
                return true;
            }
            return false;
        }

        void SaveCurrentRun()
        {
            if (Progress == null || page != Page.Game || Arrows == null || Level == null || CapturePlaying) return;
            if (Mode == GameMode.Daily)
            {
                SaveDailyRuntime();
                return;
            }
            if (!CircuitLevels.SupportsMode(Mode)) return;
            if (won) ArrowRunProgress.Clear(Progress, Mode, LevelIndex);
            else
            {
                var actions = history.ToArray();
                Array.Reverse(actions);
                var collisions = new HashSet<int>(collidedArrows);
                // A collision already costs a heart before its visual animation ends.
                collisions.UnionWith(blockedFlights.Keys);
                ArrowRunProgress.Store(Progress, new ArrowRunState
                {
                    mode = Mode, levelIndex = LevelIndex, levelSignature = JsonUtility.ToJson(Level),
                    savedAtUtcTicks = DateTime.UtcNow.Ticks,
                    icePlacement = Arrows.CaptureIcePlacement(), actions = actions,
                    collidedArrows = new List<int>(collisions).ToArray(),
                    hearts = hearts, moves = moves, elapsed = elapsed, failed = failed,
                    zoom = zoom, pan = pan, switchTutorial = (int)switchTutorial,
                    workshopTutorial = (int)workshopTutorial
                });
            }
            runSaveAt = Time.unscaledTime + 5;
            SaveStore.Save(Progress);
        }

        void RestoreCurrentRun(bool restart)
        {
            if (Mode == GameMode.Daily) { RestoreDailyRuntime(); return; }
            if (restart) ArrowRunProgress.Clear(Progress, Mode, LevelIndex);
            var saved = ArrowRunProgress.Get(Progress, Mode, LevelIndex);
            if (saved != null)
            {
                if (ArrowRunProgress.TryRestore(saved, Mode, LevelIndex, Level, out var restored))
                {
                    Arrows = restored;
                    foreach (var action in saved.actions) history.Push(action);
                    hearts = saved.hearts; moves = saved.moves; elapsed = saved.elapsed;
                    failed = saved.failed || hearts == 0;
                    zoom = saved.zoom; pan = saved.pan;
                    foreach (int arrow in saved.collidedArrows ?? Array.Empty<int>()) collidedArrows.Add(arrow);
                    switchTutorial = (SwitchTutorialStep)Mathf.Clamp(saved.switchTutorial, 0, (int)SwitchTutorialStep.Complete);
                    workshopTutorial = (WorkshopTutorialStep)Mathf.Clamp(saved.workshopTutorial, 0, (int)WorkshopTutorialStep.Complete);
                    workshopRotateSelected = workshopTutorial == WorkshopTutorialStep.TurnArrow;
                    // Ice placement may have changed on the last Restart.
                    if (Mode == GameMode.Classic && LevelIndex + 1 == CircuitLevels.FirstFreezeLevel && Arrows.HasIce)
                    {
                        var initial = new ArrowBoard(Level, fitInitialGaps: true);
                        initial.RestoreIcePlacement(saved.icePlacement);
                        initial.FindFirstThaw(out freezeTutorialStarter, out freezeTutorialFrozen);
                    }
                    if (failed)
                    {
                        resultTransition.Begin(Mode, LevelIndex, false);
                        toast = "No hearts left. Try again or continue.";
                    }
                    // The entry warning has already been shown for this run.
                    hardLevelClearRate = 0;
                }
                else
                {
                    ArrowRunProgress.Clear(Progress, Mode, LevelIndex);
                    Notify("This saved board could not be restored. Starting it again.");
                }
            }
            SaveCurrentRun();
        }

        void TickRunSave()
        {
            if (Mode == GameMode.Daily) TickDailySave();
            else if (page == Page.Game && !won && !failed && !paused && Time.unscaledTime >= runSaveAt)
                SaveCurrentRun();
        }

    }
}
