using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace DrawArrow.Editor
{
    public static class ArrowRunValidation
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static FieldInfo Field(string name) => typeof(GameApp).GetField(name, Private);
        static T Value<T>(GameApp app, string name) => (T)Field(name).GetValue(app);
        static void Call(GameApp app, string name, params object[] args) =>
            typeof(GameApp).GetMethod(name, Private).Invoke(app, args);

        [UnityEditor.MenuItem("Draw Arrow/Validate Saved Runs")]
        public static void Run()
        {
            int checks = 0;
            void Check(bool value, string reason)
            {
                if (!value) throw new Exception("Saved run: " + reason);
                checks++;
            }
            const string key = "drawarrow.progress.v1";
            bool hadSave = PlayerPrefs.HasKey(key);
            string previous = PlayerPrefs.GetString(key);
            var host = new GameObject("Saved run validation");
            host.SetActive(false); // Never invoke Awake or touch the running game.
            try
            {
                var app = host.AddComponent<GameApp>();
                app.Progress = new ProgressData { hasStartedGame = true, mainLevelsCompleted = 100,
                    hintTutorialCompleted = true, sound = false, vibration = false };
                app.Progress.SelectedClassicIndex = 5;
                app.StartGame(GameMode.Classic, 5);
                int initial = app.Arrows.Remaining;
                int first = app.Arrows.Hint();
                Call(app, "TapArrow", first);
                Field("hearts").SetValue(app, 2);
                Field("elapsed").SetValue(app, 12.75f);
                Field("zoom").SetValue(app, 2f);
                Field("pan").SetValue(app, new Vector2(20, -30));
                Call(app, "ReturnHome");
                app.Progress = SaveStore.Load();
                Call(app, "OpenInitialPage");
                Check(Value<object>(app, "page").ToString() == "Game" && app.LevelIndex == 5 &&
                    app.Arrows.Remaining == initial - 1 && !app.Arrows.Active[first], "Cold launch directly restores the unfinished board.");
                Check(Value<int>(app, "hearts") == 2 && Value<int>(app, "moves") == 1 && Value<float>(app, "elapsed") == 12.75f, "Hearts, steps and elapsed time survive disk round trip.");
                Check(Value<float>(app, "zoom") == 2 && Value<Vector2>(app, "pan") == new Vector2(20, -30), "Board view is restored.");
                Call(app, "Undo");
                Check(app.Arrows.Remaining == initial && Value<int>(app, "moves") == 0, "Undo history survives resume.");
                Call(app, "TapArrow", app.Arrows.Hint());
                Field("elapsed").SetValue(app, 24f);
                Call(app, "OnApplicationPause", true);
                Check(ArrowRunProgress.Get(SaveStore.Load(), GameMode.Classic, 5).elapsed == 24, "Backgrounding flushes the current run.");
                Field("elapsed").SetValue(app, 25f);
                Call(app, "OnApplicationFocus", false);
                Check(ArrowRunProgress.Get(SaveStore.Load(), GameMode.Classic, 5).elapsed == 25, "Focus loss flushes the current run.");
                Field("elapsed").SetValue(app, 26f);
                Call(app, "OnApplicationQuit");
                Check(ArrowRunProgress.Get(SaveStore.Load(), GameMode.Classic, 5).elapsed == 26, "Quit flushes the current run.");
                Call(app, "Lose", "Validation loss");
                Call(app, "ReturnHome");
                app.Progress = SaveStore.Load();
                app.StartGame(GameMode.Classic, 5);
                Check(Value<bool>(app, "failed"), "Loss cannot be bypassed by going Home.");
                Call(app, "RequestContinue");
                Check(Value<bool>(app, "failed") && Value<bool>(app, "continueAdFailed"),
                    "Level 6 stays failed when no rewarded ad is available.");
                Field("continueAdPending").SetValue(app, true);
                Call(app, "FinishContinueAd", Value<int>(app, "gameScreenVersion"), true);
                Check(!Value<bool>(app, "failed") && ArrowRunProgress.Get(SaveStore.Load(), GameMode.Classic, 5).hearts == 3 &&
                    app.Arrows.Remaining == initial - 1 && Value<int>(app, "moves") == 1,
                    "Rewarded continue saves three lives without restarting the board.");
                typeof(GameApp).GetMethod("StartGame", Private, null,
                    new[] { typeof(GameMode), typeof(int), typeof(bool) }, null).Invoke(app, new object[] { GameMode.Classic, 5, true });
                Check(app.Arrows.Remaining == initial && Value<int>(app, "moves") == 0 && Value<int>(app, "hearts") == 3, "Restart discards the unfinished run.");
                app.StartGame(GameMode.Classic, 4);
                Field("hearts").SetValue(app, 0);
                Call(app, "Lose", "Validation loss");
                Call(app, "RequestContinue");
                Check(!Value<bool>(app, "failed") && Value<int>(app, "hearts") == 3,
                    "Level 5 still grants three lives without an ad.");

                var mechanicLevel = new LevelData
                {
                    id = "saved-run-mechanics", width = 6, height = 4, packedFitBounds = new[] { 5f, 3f },
                    arrows = new[]
                    {
                        new ArrowData { points = new[] { 0, 1 }, dx = -1, KeyID = 1, CarriesKey = true },
                        new ArrowData { points = new[] { 3, 4 }, dx = -1, KeyID = 1 },
                        new ArrowData { points = new[] { 12, 13 }, dx = -1, IceCount = 1 },
                        new ArrowData { points = new[] { 21, 22 }, dx = -1 },
                        new ArrowData { points = new[] { 18, 19 }, dx = -1 }
                    }
                };
                foreach (bool relocate in new[] { false, true })
                {
                    var original = new ArrowBoard(mechanicLevel, fitInitialGaps: true);
                    if (relocate) original.RelocateIceForRestart(new ArrowBoard(mechanicLevel, fitInitialGaps: true));
                    var placement = (int[])typeof(ArrowBoard).GetMethod("CaptureIcePlacement", Private).Invoke(original, null);
                    Check(original.Remove(0, deferKey: true), "A key starts its exit flight.");
                    var run = new ArrowRunState
                    {
                        mode = GameMode.Classic, levelIndex = 10, levelSignature = JsonUtility.ToJson(mechanicLevel),
                        icePlacement = placement, hearts = 2, moves = 1, elapsed = 8,
                        actions = new[] { new ArrowRunMove { arrow = 0, hearts = 3, colors = new System.Collections.Generic.List<int>() } }
                    };
                    run = JsonUtility.FromJson<ArrowRunState>(JsonUtility.ToJson(run));
                    Check(ArrowRunProgress.TryRestore(run, GameMode.Classic, 10, mechanicLevel, out var restored), "Mechanics survive JSON round trip.");
                    for (int i = 0; i < placement.Length; i++) Check(restored.IceCount(i) == original.IceCount(i), "Ice placement and thaw count survive resume.");
                    Check(!restored.IsLocked(1), "Interrupted key flight unlocks matching arrows on resume.");
                    restored.Restore(0);
                    Check(restored.IsLocked(1), "Undo after resume restores the lock.");
                }

                app.StartGame(GameMode.ArrowSwitch, 3);
                Check(app.Progress.levels[(int)GameMode.ArrowSwitch] == 3,
                    "More Games stores the level currently being played.");
                Call(app, "Lose", "Validation loss");
                Call(app, "ReturnHome");
                app.Progress = SaveStore.Load();
                app.StartGame(GameMode.ArrowSwitch);
                Check(app.LevelIndex == 3 && Value<bool>(app, "failed"),
                    "More Games returns to the saved level after a loss.");
                Call(app, "ReturnHome");

                foreach (var mode in new[] { GameMode.ArrowSwitch, GameMode.ArrowWorkshop, GameMode.ArrowChameleon })
                {
                    app.StartGame(mode, 0);
                    if (mode == GameMode.ArrowWorkshop)
                        Call(app, "TurnWorkshopArrow", ((ArrowWorkshopLevelData)app.Level).tutorialArrow);
                    else
                    {
                        Call(app, "TapArrow", app.Arrows.Hint());
                        if (mode == GameMode.ArrowSwitch) Call(app, "TapArrow", app.Arrows.Hint());
                    }
                    int remaining = app.Arrows.Remaining, turns = app.Arrows.WorkshopTurnsRemaining;
                    bool flipped = app.Arrows.SwitchFlipped;
                    var paths = Array.ConvertAll(app.Arrows.Paths, path => path.ToArray());
                    int[] colors = mode == GameMode.ArrowChameleon
                        ? Array.ConvertAll(app.Level.arrows, arrow => 0) : null;
                    if (colors != null) for (int i = 0; i < colors.Length; i++) colors[i] = app.Arrows.ChameleonColor(i);
                    Call(app, "ReturnHome");
                    app.Progress = SaveStore.Load();
                    Call(app, "OpenInitialPage");
                    Check(app.Mode == mode && app.LevelIndex == 0, "Launch chooses the most recently played mode.");
                    Check(app.Arrows.Remaining == remaining && app.Arrows.SwitchFlipped == flipped &&
                        app.Arrows.WorkshopTurnsRemaining == turns, mode + " restores its mechanics.");
                    for (int i = 0; i < paths.Length; i++)
                    {
                        Check(paths[i].Length == app.Arrows.Paths[i].Count, "Path length round trip.");
                        for (int j = 0; j < paths[i].Length; j++) Check(paths[i][j] == app.Arrows.Paths[i][j], "Path geometry round trip.");
                        if (colors != null) Check(colors[i] == app.Arrows.ChameleonColor(i), "Chameleon colors round trip.");
                    }
                    Check(ArrowRunProgress.Get(app.Progress, GameMode.Classic, 5) != null, "Modes preserve the unfinished Classic level.");
                }

                app.StartGame(GameMode.Classic, 5);
                Call(app, "CompleteWin", true);
                Check(ArrowRunProgress.Get(SaveStore.Load(), GameMode.Classic, 5) == null, "Win removes its unfinished save before exit.");
                Call(app, "ReturnHome");
                app.StartGame(GameMode.Classic, 6);
                var saved = ArrowRunProgress.Get(app.Progress, GameMode.Classic, 6);
                saved.levelSignature = "obsolete board";
                Check(!ArrowRunProgress.TryRestore(saved, GameMode.Classic, 6, app.Level, out _), "Changed catalogue cannot replay old actions onto a different board.");
                saved.levelSignature = JsonUtility.ToJson(app.Level);
                saved.actions = new[] { new ArrowRunMove { arrow = int.MaxValue, hearts = 3, colors = new System.Collections.Generic.List<int>() } };
                Check(!ArrowRunProgress.TryRestore(saved, GameMode.Classic, 6, app.Level, out _), "Invalid action indices are rejected without partial restoration.");
                saved.actions = Array.Empty<ArrowRunMove>();
                saved.elapsed = float.NaN;
                Check(!ArrowRunProgress.TryRestore(saved, GameMode.Classic, 6, app.Level, out _), "Invalid timer data is rejected.");
                app.Progress.arrowRuns.Clear();
                Call(app, "OpenInitialPage");
                Check(Value<object>(app, "page").ToString() == "Home", "Returning player without unfinished runs opens Home.");

                app.StartGame(GameMode.Classic, 5);
                var dailyDate = DailyChallengeProgress.LastAvailableDate(DateTime.UtcNow).AddDays(-1);
                app.StartDailyChallenge(dailyDate);
                int dailyArrow = app.Arrows.Hint();
                Call(app, "TapArrow", dailyArrow);
                Call(app, "ReturnHome");
                app.Progress = SaveStore.Load();
                Call(app, "OpenInitialPage");
                Check(app.Mode == GameMode.Daily && Value<DateTime>(app, "dailyDate") == dailyDate &&
                    !app.Arrows.Active[dailyArrow], "Launch restores the latest Daily run on its original date.");
                Call(app, "CompleteWin", true);
                // This test isolates the completed run from other unfinished modes.
                app.Progress.arrowRuns.Clear();
                Call(app, "ReturnHome");
                app.Progress = SaveStore.Load();
                Call(app, "OpenInitialPage");
                Check(Value<object>(app, "page").ToString() == "Home", "A completed run is not reopened on launch.");

                app.StartGame(GameMode.Classic, 5);
                Call(app, "TapArrow", app.Arrows.Hint());
                Call(app, "ReturnHome");
                var legacyRun = ArrowRunProgress.Get(app.Progress, GameMode.Classic, 5);
                legacyRun.savedAtUtcTicks = 0;
                SaveStore.Save(app.Progress);
                app.Progress = SaveStore.Load();
                Call(app, "OpenInitialPage");
                Check(app.Mode == GameMode.Classic && Value<int>(app, "moves") == 1, "Older saved runs without timestamps still auto-resume.");
                Call(app, "ReturnHome");
                app.Progress.arrowRuns[0].levelSignature = "invalid";
                Call(app, "OpenInitialPage");
                Check(Value<object>(app, "page").ToString() == "Home", "An incompatible saved board does not prevent startup.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                if (hadSave) PlayerPrefs.SetString(key, previous); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
            FirstLaunchValidation.Run();
            Directory.CreateDirectory("Verification");
            File.WriteAllText("Verification/saved-runs.json", "{\"passed\":true,\"checks\":" + checks + "}");
            Debug.Log("SAVED_RUN_VALIDATION_PASSED checks=" + checks);
        }
    }
}
