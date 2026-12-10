using System;
using System.IO;
using UnityEngine;

namespace DrawArrow.Editor
{
    public static class DailyWinValidation
    {
        [UnityEditor.MenuItem("Draw Arrow/Validate Daily Win")]
        public static void Run()
        {
            int checks = 0;
            void Check(bool value, string message) { if (!value) throw new Exception("Daily Win: " + message); checks++; }
            var today = new DateTime(2026, 12, 28);
            var p = new ProgressData(); p.SelectedClassicIndex = 2;
            DailyWin.Ensure(p, today);
            Check(!DailyWin.IsUnlocked(p, today), "Install day remains locked.");
            Check(DailyWin.IsUnlocked(p, today.AddDays(1)), "Second day unlocks at level index 2.");
            p.SelectedClassicIndex = 1;
            Check(!DailyWin.IsUnlocked(p, today.AddDays(1)), "Early mainline levels remain locked.");
            p.SelectedClassicIndex = 2;
            today = today.AddDays(1);
            Check(!DailyWin.RecordClear(p, GameMode.ArrowSwitch, today, today), "Side mode is excluded.");
            Check(!DailyWin.RecordClear(p, GameMode.Daily, today, today.AddDays(-1)), "Archived Daily cannot fill a streak day.");
            int initial = p.freeHints;
            for (int day = 1; day <= 7; day++)
            {
                var date = today.AddDays(day - 1);
                Check(DailyWin.RecordClear(p, GameMode.Classic, date, date), "Consecutive first win recorded.");
                Check(!DailyWin.RecordClear(p, GameMode.Daily, date, date), "A second mode on the same day cannot increment.");
                Check(DailyWin.ClaimAvailable(p, date) == (day == 7 ? 3 : 1), "Correct daily gift.");
                Check(DailyWin.ClaimAvailable(p, date) == 0, "Repeat claim cannot grant twice.");
            }
            Check(p.freeHints == initial + 9 && p.dailyWin.streakDays == 7, "Seven-day cycle across year boundary.");
            Check(DailyWin.RecordClear(p, GameMode.Daily, today.AddDays(7), today.AddDays(7)) && DailyWin.CycleDay(p) == 1,
                "Day eight starts a new reward cycle without resetting streak.");
            Check(DailyWin.AvailableHints(p, today.AddDays(7)) == 1, "New cycle clears claimed mask.");
            Check(!DailyWin.RecordClear(p, GameMode.Classic, today.AddDays(6), today), "Clock rollback cannot add a day.");
            Check(DailyWin.AvailableHints(p, today.AddDays(6)) == 0, "Cannot claim a future record with a rolled-back clock.");
            DailyWin.Ensure(p, today.AddDays(9));
            Check(p.dailyWin.streakDays == 0 && p.dailyWin.bestStreak == 8, "Missed day resets current streak, preserves best.");
            Check(DailyWin.AvailableHints(p, today.AddDays(9)) == 0, "Expired cycle cannot be claimed.");
            Check(DailyWin.RecordClear(p, GameMode.Classic, today.AddDays(9), today) && p.dailyWin.streakDays == 1,
                "Next win restarts at day one.");
            var copy = JsonUtility.FromJson<ProgressData>(JsonUtility.ToJson(p));
            Check(DailyWin.ClaimAvailable(copy, today.AddDays(9)) == 1, "Pending reward survives serialization.");
            copy = JsonUtility.FromJson<ProgressData>(JsonUtility.ToJson(copy));
            Check(DailyWin.ClaimAvailable(copy, today.AddDays(9)) == 0, "Claim marker survives serialization.");
            Check(p.streak == 0 && p.wins == 0 && p.dailyWins.Count == 0, "Daily Win data remains separate from other progression.");
            var legacy = new ProgressData { hasStartedGame = true }; legacy.SelectedClassicIndex = 20;
            DailyWin.Ensure(legacy, today, existingSave: true);
            Check(DailyWin.IsUnlocked(legacy, today), "Existing players retain access without another install-day wait.");
            const string key = "drawarrow.progress.v1";
            bool hadSave = PlayerPrefs.HasKey(key); string original = PlayerPrefs.GetString(key);
            try
            {
                var current = new ProgressData { hasStartedGame = true }; current.SelectedClassicIndex = 2;
                var now = DateTime.UtcNow;
                DailyWin.Ensure(current, now.AddDays(-1));
                DailyChallengeResults.RecordWin(current, DailyChallengeProgress.DateKey(now), 1000);
                Check(current.freeHints == 4, "Daily Challenge first clear still grants its existing one hint.");
                DailyWin.RecordClear(current, GameMode.Daily, now, now);
                SaveStore.Save(current);
                var loaded = SaveStore.Load();
                Check(DailyWin.WonToday(loaded, now) && DailyWin.AvailableHints(loaded, now) == 1, "SaveStore restores ready daily gift.");
                DailyWin.ClaimAvailable(loaded, now); SaveStore.Save(loaded);
                Check(SaveStore.Load().freeHints == 5 && DailyWin.AvailableHints(SaveStore.Load(), now) == 0,
                    "Separate Daily Win gift is saved exactly once.");
            }
            finally { if (hadSave) PlayerPrefs.SetString(key, original); else PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
            Directory.CreateDirectory("Verification");
            File.WriteAllText("Verification/daily-win.json", "{\"passed\":true,\"checks\":" + checks + "}");
            Debug.Log("DAILY_WIN_VALIDATION_PASSED checks=" + checks);
        }
    }
}
