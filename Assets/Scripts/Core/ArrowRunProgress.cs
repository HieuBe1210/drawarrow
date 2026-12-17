using System;
using System.Collections.Generic;
using UnityEngine;

namespace DrawArrow
{
    [Serializable]
    public sealed class ArrowRunMove
    {
        public int arrow;
        public bool rotation;
        public List<int> colors;
        public int hearts, moves, urgent, deadline;
    }

    [Serializable]
    public sealed class ArrowRunState
    {
        public int version = 1;
        public long savedAtUtcTicks;
        public GameMode mode;
        public int levelIndex;
        public string levelSignature;
        public int[] icePlacement, collidedArrows;
        // Chronological actions also restore switch gates, colors, rotations and Undo.
        public ArrowRunMove[] actions;
        public int hearts, moves;
        public float elapsed, zoom = 1;
        public Vector2 pan;
        public bool failed;
        public int switchTutorial, workshopTutorial;
    }

    public static class ArrowRunProgress
    {
        public static ArrowRunState Get(ProgressData progress, GameMode mode, int index) =>
            progress.arrowRuns?.Find(run => run != null && run.mode == mode && run.levelIndex == index);

        public static void Clear(ProgressData progress, GameMode mode, int index) =>
            progress.arrowRuns?.RemoveAll(run => run != null && run.mode == mode && run.levelIndex == index);

        public static void Store(ProgressData progress, ArrowRunState run)
        {
            progress.arrowRuns ??= new List<ArrowRunState>();
            // Keep one unfinished level per mode, independent from Daily's dated saves.
            progress.arrowRuns.RemoveAll(old => old == null || old.mode == run.mode);
            progress.arrowRuns.Add(run);
        }

        public static bool TryRestore(ArrowRunState run, GameMode mode, int index,
            LevelData level, out ArrowBoard board)
        {
            board = null;
            if (!CircuitLevels.SupportsMode(mode) || mode == GameMode.Daily || level?.arrows == null ||
                run == null || run.version != 1 || run.mode != mode || run.levelIndex != index ||
                run.levelSignature != JsonUtility.ToJson(level) || run.hearts < 0 || run.hearts > 3 ||
                run.moves < 0 || !float.IsFinite(run.elapsed) || run.elapsed < 0 ||
                !float.IsFinite(run.zoom) || run.zoom < 1 || run.zoom > 4 ||
                !float.IsFinite(run.pan.x) || !float.IsFinite(run.pan.y) ||
                run.actions == null || run.actions.Length > level.arrows.Length +
                    (level is ArrowWorkshopLevelData workshop ? workshop.rotateBudget : 0)) return false;

            var candidate = new ArrowBoard(level, fitInitialGaps: true);
            if (!candidate.RestoreIcePlacement(run.icePlacement)) return false;
            foreach (var action in run.actions)
            {
                if (action == null || (uint)action.arrow >= candidate.Active.Length ||
                    action.hearts < 1 || action.hearts > 3 || action.moves < 0 ||
                    action.colors == null || action.colors.Count != 0) return false;
                bool applied = action.rotation ? candidate.RotateWorkshopArrow(action.arrow)
                    : candidate.Remove(action.arrow);
                if (!applied) return false;
            }
            if (candidate.Remaining == 0) return false;
            foreach (int arrow in run.collidedArrows ?? Array.Empty<int>())
                if ((uint)arrow >= candidate.Active.Length) return false;
            board = candidate;
            return true;
        }
    }
}
