using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace DrawArrow.Editor
{
    public static class DailyChallengeValidation
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [UnityEditor.MenuItem("Draw Arrow/Validate Daily Challenge")]
        public static void Run()
        {
            int checks = 0;
            void Check(bool value, string reason)
            {
                if (!value) throw new Exception("Daily Challenge: " + reason);
                checks++;
            }

            Check(DailyChallengeProgress.ClampDate(new DateTime(2025, 12, 31), new DateTime(2026, 12, 10)) == new DateTime(2026, 1, 1), "Calendar cannot navigate before 2026.");
            Check(DailyChallengeProgress.LastAvailableDate(new DateTime(2026, 12, 31)).Year == 2026, "2027 collection stays hidden during 2026.");
            Check(DailyChallengeProgress.LastAvailableDate(new DateTime(2027, 1, 1)) == new DateTime(2027, 1, 1), "2027 opens on the new UTC year.");
            Check(DailyChallengeProgress.LastAvailableDate(new DateTime(2028, 1, 1)) == new DateTime(2027, 12, 31), "Unprepared future collections are excluded.");
            var progress = new ProgressData();
            int initialHints = progress.freeHints;
            var leapDay = new DateTime(2024, 2, 29);
            for (int day = 1; day <= 28; day++)
                DailyChallengeResults.RecordWin(progress, $"2024-02-{day:00}", 1000 + day);
            Check(DailyChallengeProgress.GetMonthProgress(progress, 2024, 2) == 28,
                "February progress counts distinct calendar days.");
            Check(!DailyChallengeProgress.HasMonthCup(progress, 2024, 2), "Leap February needs February 29.");
            Check(DailyChallengeResults.RecordWin(progress, "2024-02-29", 900), "The final day is a first win.");
            Check(DailyChallengeProgress.HasMonthCup(progress, 2024, 2), "A full leap month earns its cup.");
            Check(!DailyChallengeResults.RecordWin(progress, "2024-02-29", 800), "Replaying a day is not another first win.");
            Check(progress.freeHints == initialHints + 29 && progress.dailyWins.Count == 29,
                "Replay does not duplicate daily reward or completed-day count.");
            Check(DailyChallengeResults.BestTime(progress, "2024-02-29") == 800, "Replay can improve the best time.");
            Check(DailyChallengeProgress.GetMonthProgress(progress, 2025, 2) == 0 &&
                !DailyChallengeProgress.HasMonthCup(progress, 2025, 2), "A cup belongs to its year and month.");
            DailyChallengeResults.RecordWin(progress, "2024-12-31", 1000);
            DailyChallengeResults.RecordWin(progress, "2025-01-01", 1000);
            Check(DailyChallengeProgress.GetMonthProgress(progress, 2024, 12) == 1 &&
                DailyChallengeProgress.GetMonthProgress(progress, 2025, 1) == 1, "Year rollover separates progress.");
            var legacy = new ProgressData { lastDaily = "2023-06-03", dailyWins = null,
                dailyEntered = null, dailyRuns = null, dailyTimes = null };
            DailyChallengeProgress.Ensure(legacy);
            Check(DailyChallengeProgress.IsDayFinished(legacy, new DateTime(2023, 6, 3)) &&
                DailyChallengeProgress.IsDayEntered(legacy, new DateTime(2023, 6, 3)), "Legacy lastDaily is migrated.");
            legacy.dailyWins.Add("2023-06-03");
            legacy.dailyWins.Add("invalid");
            DailyChallengeProgress.Ensure(legacy);
            Check(legacy.dailyWins.Count == 1, "Duplicate or malformed date keys do not inflate progress.");
            var corruptProgress = new ProgressData();
            Seed(corruptProgress, leapDay);
            var corrupt = DailyChallengeProgress.GetRun(corruptProgress, leapDay);
            Check(DailyChallengeProgress.IsValidRun(corrupt), "The bounded geometry check accepts a valid saved board.");
            foreach (int point in new[] { -1, corrupt.level.width * corrupt.level.height, int.MaxValue })
            {
                corrupt.level.arrows[0].points[0] = point;
                Check(!DailyChallengeProgress.IsValidRun(corrupt), "Out-of-grid saved coordinates are rejected before path expansion.");
            }
            corrupt.level.arrows[0].points[0] = 0;
            corrupt.level.width = int.MaxValue;
            Check(!DailyChallengeProgress.IsValidRun(corrupt), "Oversized dimensions cannot overflow the saved grid.");
            corrupt.level.width = 6;
            corrupt.level.depth = int.MaxValue;
            Check(!DailyChallengeProgress.IsValidRun(corrupt), "A flat Daily save cannot extend ray checks with a corrupt depth.");
            corrupt.level.depth = 0;
            foreach (float bound in new[] { float.NaN, float.PositiveInfinity, -1f })
            {
                corrupt.level.packedFitBounds[0] = bound;
                Check(!DailyChallengeProgress.IsValidRun(corrupt), "Non-finite or negative layout bounds are rejected.");
            }
            corrupt.level.packedFitBounds[0] = 5;
            corrupt.level.arrows[0].points = new int[40000];
            for (int point = 0; point < corrupt.level.arrows[0].points.Length; point++)
                corrupt.level.arrows[0].points[point] = point % 2 == 0 ? 0 : 23;
            Check(!DailyChallengeProgress.IsValidRun(corrupt), "In-grid segments cannot exceed the path-expansion work budget.");

            const string saveKey = "drawarrow.progress.v1";
            bool hadSave = PlayerPrefs.HasKey(saveKey);
            string previous = PlayerPrefs.GetString(saveKey);
            var host = new GameObject("Daily Challenge validation");
            try
            {
                progress = new ProgressData { hasStartedGame = true, mainLevelsCompleted = 6,
                    sound = false, streak = 4, bestStreak = 8 };
                progress.SelectedClassicIndex = 6;
                var dateA = new DateTime(2026, 3, 14);
                var dateB = dateA.AddDays(1);
                Seed(progress, dateA);
                Seed(progress, dateB);
                SaveStore.Save(progress);
                var app = host.AddComponent<GameApp>();
                // Batch validation runs in edit mode, where Awake is not invoked.
                app.Progress = SaveStore.Load();
                app.StartDailyChallenge(dateA);
                Check(app.Mode == GameMode.Daily && app.Level.id == "daily-validation-fixture",
                    "Opening an old day restores its exact saved board instead of today's catalogue choice.");
                Check(DailyChallengeProgress.IsDayEntered(app.Progress, dateA), "Opening marks the selected day entered.");
                var beforeFuture = app.Level;
                app.StartDailyChallenge(DateTime.UtcNow.Date.AddDays(1));
                Check(ReferenceEquals(beforeFuture, app.Level) && Value<DateTime>(app, "dailyDate") == dateA,
                    "A future day cannot replace the active board.");
                Call(app, "TapArrow", 3);
                Check(Value<int>(app, "hearts") == 2, "First blocked click costs one heart.");
                ((IDictionary)Field("blockedFlights").GetValue(app)).Clear();
                Call(app, "TapArrow", 3);
                Check(Value<int>(app, "hearts") == 2, "Repeated collision with the same Daily arrow costs no extra heart.");
                Field("elapsed").SetValue(app, 12.75f);
                Call(app, "TapArrow", 0);
                Check(app.Arrows.Remaining == 4, "A successful tap removes one arrow.");
                Call(app, "ReturnHome");
                app.Progress = SaveStore.Load();
                app.StartDailyChallenge(dateA);
                Check(app.Arrows.Remaining == 4 && !app.Arrows.Active[0] && Value<int>(app, "hearts") == 2 &&
                    Value<int>(app, "moves") == 1 && Mathf.Approximately(Value<float>(app, "elapsed"), 12.75f),
                    "Save round trip restores arrows, HP, moves and elapsed time.");
                Check(app.Arrows.IceCount(2) == 0 && !app.Arrows.IsLocked(1),
                    "Removal replay restores thawed ice and a key collected during an interrupted flight.");
                Call(app, "TapArrow", 3);
                Check(Value<int>(app, "hearts") == 2, "The per-arrow deducted flag survives reload.");
                app.StartDailyChallenge(dateB);
                Check(app.Arrows.Remaining == 5 && Value<int>(app, "hearts") == 3,
                    "A second day has independent board and hearts.");
                Check(DailyChallengeProgress.HasInProgressSave(app.Progress, dateA) &&
                    DailyChallengeProgress.HasInProgressSave(app.Progress, dateB), "Both dates retain unfinished saves.");
                app.StartDailyChallenge(dateA);
                Check(app.Arrows.Remaining == 4, "Returning to the first date resumes its board.");
                Call(app, "Lose", "Validation loss");
                Check(app.Progress.streak == 4, "Daily loss does not reset the mainline streak.");
                Call(app, "ReturnHome");
                app.Progress = SaveStore.Load();
                app.StartDailyChallenge(dateA);
                Check(Value<bool>(app, "failed"), "A failed unfinished day restores its retry state.");
                Call(app, "RequestContinue");
                Check(Value<bool>(app, "failed"), "Daily follows the main level ad rule when no ad is available.");
                typeof(GameApp).GetField("continueAdPending", Private).SetValue(app, true);
                Call(app, "FinishContinueAd", Value<int>(app, "gameScreenVersion"), true);
                Check(!Value<bool>(app, "failed") && Value<int>(app, "hearts") == 3 && app.Arrows.Remaining == 4,
                    "Daily rewarded continue restores three lives and keeps the board.");
                int winsBefore = app.Progress.wins;
                int hintsBefore = app.Progress.freeHints;
                Call(app, "CompleteWin", true);
                Check(DailyChallengeProgress.IsDayFinished(app.Progress, dateA) &&
                    !DailyChallengeProgress.HasInProgressSave(app.Progress, dateA), "Win completes only its date and removes its runtime save.");
                Check(app.Progress.SelectedClassicIndex == 6 && app.Progress.mainLevelsCompleted == 6 &&
                    app.Progress.streak == 4 && app.Progress.bestStreak == 8, "Daily win leaves mainline progression and streak untouched.");
                Call(app, "CompleteWin", true);
                Check(app.Progress.wins == winsBefore + 1 && app.Progress.freeHints == hintsBefore + 1,
                    "Duplicate completion callback cannot duplicate the reward.");
                // Replay/retry the historical date even though the real UTC date is now later.
                app.StartDailyChallenge(dateB, restart: true);
                Check(Value<DateTime>(app, "dailyDate") == dateB && Value<int>(app, "hearts") == 3 &&
                    Value<int>(app, "moves") == 0, "Explicit restart retains the selected historical date and resets run state.");
                Call(app, "Lose", "Validation retry");
                typeof(GameApp).GetMethod("StartGame", Private, null,
                    new[] { typeof(GameMode), typeof(int), typeof(bool) }, null)
                    .Invoke(app, new object[] { GameMode.Daily, app.LevelIndex, true });
                Check(Value<DateTime>(app, "dailyDate") == dateB && !Value<bool>(app, "failed"),
                    "Pause/retry StartGame path retains the selected date across midnight.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                if (hadSave) PlayerPrefs.SetString(saveKey, previous); else PlayerPrefs.DeleteKey(saveKey);
                PlayerPrefs.Save();
            }
            Directory.CreateDirectory("Verification");
            File.WriteAllText("Verification/daily-challenge.json", "{\"passed\":true,\"checks\":" + checks + "}");
            Debug.Log("DAILY_CHALLENGE_VALIDATION_PASSED checks=" + checks);
        }

        static FieldInfo Field(string name) => typeof(GameApp).GetField(name, Private);
        static T Value<T>(GameApp app, string name) => (T)Field(name).GetValue(app);
        static void Call(GameApp app, string method, params object[] args) =>
            typeof(GameApp).GetMethod(method, Private).Invoke(app, args);

        static void Seed(ProgressData progress, DateTime date)
        {
            var level = new LevelData
            {
                id = "daily-validation-fixture", width = 6, height = 4, packedFitBounds = new[] { 5f, 3f },
                arrows = new[]
                {
                    new ArrowData { points = new[] { 0, 1 }, dx = -1, KeyID = 1, CarriesKey = true },
                    new ArrowData { points = new[] { 3, 4 }, dx = -1, KeyID = 1 },
                    new ArrowData { points = new[] { 12, 13 }, dx = -1, IceCount = 1 },
                    new ArrowData { points = new[] { 21, 22 }, dx = -1 },
                    new ArrowData { points = new[] { 18, 19 }, dx = -1 }
                }
            };
            DailyChallengeProgress.StoreRun(progress, new DailyRunState
                { date = DailyChallengeProgress.DateKey(date), levelIndex = 0, level = level });
        }
    }
}
