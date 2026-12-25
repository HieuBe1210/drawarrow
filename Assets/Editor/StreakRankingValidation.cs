using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace DrawArrow.Editor
{
    public static class StreakRankingValidation
    {
        [UnityEditor.MenuItem("Draw Arrow/Validate Streak Rankings")]
        public static void Run()
        {
            int checks = 0;
            void Check(bool value, string message)
            {
                if (!value) throw new Exception("Streak ranking: " + message);
                checks++;
            }
            const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
            var now = new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);
            var p = new ProgressData { hasStartedGame = true, mainLevelsCompleted = 20 };
            p.SelectedClassicIndex = 20;
            DailyWin.Ensure(p, now.AddDays(-3));
            Check(DailyWin.RecordClear(p, GameMode.Classic, now.AddDays(-1), now), "First day starts a streak.");
            long first = p.dailyWin.streakReachedAtUtcTicks;
            Check(first == now.AddDays(-1).Ticks, "Achievement time is the actual winning time.");
            Check(!DailyWin.RecordClear(p, GameMode.Classic, now.AddDays(-1).AddHours(1), now) &&
                p.dailyWin.streakReachedAtUtcTicks == first, "Repeated wins cannot move tie-break time.");
            Check(DailyWin.RecordClear(p, GameMode.Daily, now, now) && p.dailyWin.streakDays == 2 &&
                p.dailyWin.streakReachedAtUtcTicks == now.Ticks, "A new milestone records its own achievement time.");
            double score = DailyWinRanking.Score(2, now.Ticks);
            Check(DailyWinRanking.Days(score) == 2, "Encoded score displays only days.");
            Check(DailyWinRanking.Score(3, now.Ticks) > DailyWinRanking.Score(2, first), "More days always beat an earlier shorter streak.");
            Check(DailyWinRanking.Score(2, first) > score, "Earlier achievement wins at equal days.");
            Check(DailyWinRanking.IsCurrent(2, "2026-12-17", now.Ticks, now.AddDays(1)), "Yesterday's win keeps the chain alive today.");
            Check(!DailyWinRanking.IsCurrent(2, "2026-12-17", now.Ticks, now.AddDays(2)), "Missing a whole day expires even an offline player's entry.");
            Check(!DailyWinRanking.IsCurrent(2, "2026-12-18", now.Ticks, now), "Future dates do not rank.");
            Check(!DailyWinRanking.IsCurrent(0, "2026-12-17", now.Ticks, now), "Zero streak does not rank.");
            Check(DailyWinRanking.Days(double.NaN) == 0 && DailyWinRanking.Days(double.PositiveInfinity) == 0,
                "Invalid server scores cannot display as a streak.");
            DailyWin.Ensure(p, now.AddDays(2));
            Check(p.dailyWin.streakDays == 0 && p.dailyWin.bestStreak == 2 && p.dailyWin.streakReachedAtUtcTicks == 0,
                "Expired current streak and timestamp reset without using the personal best.");
            Check(DailyWin.RecordClear(p, GameMode.Classic, now.AddDays(2), now) && p.dailyWin.streakDays == 1,
                "The next win starts a new chain.");
            var copy = JsonUtility.FromJson<ProgressData>(JsonUtility.ToJson(p));
            Check(copy.dailyWin.streakReachedAtUtcTicks == p.dailyWin.streakReachedAtUtcTicks, "Achievement time survives JSON saves.");
            copy.dailyWin.streakReachedAtUtcTicks = 0;
            DailyWin.Ensure(copy, now.AddDays(2).AddMinutes(5));
            long migrated = copy.dailyWin.streakReachedAtUtcTicks;
            DailyWin.Ensure(copy, now.AddDays(2).AddMinutes(10));
            Check(migrated == now.AddDays(2).AddMinutes(5).Ticks && copy.dailyWin.streakReachedAtUtcTicks == migrated,
                "Legacy times migrate once, without claiming a fabricated earlier achievement.");

            var category = typeof(GameApp).GetNestedType("RankingCategory", BindingFlags.NonPublic);
            Check(!Enum.IsDefined(category, "Streak"), "Daily streak stays local.");
            var tabs = (Array)typeof(GameApp).GetField("LeaderboardTabs", PrivateStatic).GetValue(null);
            Check(tabs.Length == 2 && tabs.GetValue(0).ToString() == "Classic" && tabs.GetValue(1).ToString() == "Daily",
                "Only Classic and Daily appear in the ranking tabs.");
            DailyWinValidation.Run();
            Directory.CreateDirectory("Verification");
            File.WriteAllText("Verification/streak-rankings.json", "{\"passed\":true,\"checks\":" + checks + "}");
            Debug.Log("STREAK_RANKINGS_VALIDATION_PASSED checks=" + checks);
        }
    }
}
