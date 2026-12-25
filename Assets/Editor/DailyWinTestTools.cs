using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace DrawArrow.Editor
{
    // Editor-only fixture. The request is consumed once; normal builds and
    // subsequent launches keep the real clock and the ordinary Daily Win rules.
    [InitializeOnLoad]
    public static class DailyWinTestTools
    {
        const string Request = "Library/DailyWinDay2.request";
        const string Pending = "DrawArrow.DailyWinDay2.Pending";
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        static DailyWinTestTools() => EditorApplication.update += Tick;

        [MenuItem("Draw Arrow/Test Tools/Daily Win/Day 2 - Open")]
        public static void OpenDayTwo()
        {
            File.WriteAllText(Request, "day2");
        }

        static void Seed(ProgressData progress)
        {
            File.WriteAllText("Library/DailyWinDay2.backup.json", JsonUtility.ToJson(progress, true));
            var yesterday = DailyChallengeProgress.DateKey(DateTime.UtcNow.Date.AddDays(-1));
            FeatureUnlocks.RecordMainWin(progress, FeatureUnlocks.DailyWinRequiredLevel);
            progress.SelectedClassicIndex = Math.Max(FeatureUnlocks.DailyWinRequiredLevel, progress.SelectedClassicIndex);
            progress.hasStartedGame = true;
            progress.dailyWin = new DailyWinData
            {
                firstSeenDate = yesterday, lastWinDate = yesterday,
                streakDays = 1, bestStreak = Math.Max(1, progress.dailyWin?.bestStreak ?? 0), claimedMask = 1
            };
            SaveStore.Save(progress);
        }

        static void Tick()
        {
            if (Application.isBatchMode || EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode != EditorApplication.isPlaying) return;
            if (!File.Exists(Request) && !SessionState.GetBool(Pending, false)) return;
            try
            {
                if (File.Exists(Request))
                {
                    var running = EditorApplication.isPlaying ? UnityEngine.Object.FindFirstObjectByType<GameApp>() : null;
                    Seed(running != null && running.Progress != null ? running.Progress : SaveStore.Load());
                    File.Delete(Request);
                    SessionState.SetBool(Pending, true);
                }
                if (!EditorApplication.isPlaying)
                {
                    EditorApplication.EnterPlaymode();
                    return;
                }
                var app = UnityEngine.Object.FindFirstObjectByType<GameApp>();
                if (app == null || app.Progress == null) return;
                typeof(GameApp).GetMethod("ReturnHome", Private).Invoke(app, null);
                typeof(GameApp).GetMethod("OpenDailyWin", Private).Invoke(app, null);
                bool opened = (bool)typeof(GameApp).GetField("dailyWinOpen", Private).GetValue(app);
                if (!opened) throw new InvalidOperationException("Daily Win did not open.");
                SessionState.SetBool(Pending, false);
                File.WriteAllText("Library/DailyWinDay2.status.json", JsonUtility.ToJson(new Status
                {
                    opened = true, unlocked = opened,
                    wonToday = DailyWin.WonToday(app.Progress, DateTime.UtcNow),
                    firstSeenDate = app.Progress.dailyWin.firstSeenDate, streakDays = app.Progress.dailyWin.streakDays,
                    claimedMask = app.Progress.dailyWin.claimedMask
                }, true));
                Debug.Log("DAILY_WIN_DAY_2_OPENED: Day 1 claimed. Win today to unlock the Day 2 gift.");
            }
            catch (Exception error)
            {
                SessionState.SetBool(Pending, false);
                Debug.LogException(error);
            }
        }

        [Serializable]
        sealed class Status
        {
            public bool opened, unlocked, wonToday;
            public string firstSeenDate;
            public int streakDays, claimedMask;
        }
    }
}
