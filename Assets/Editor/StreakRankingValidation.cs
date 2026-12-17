using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Unity.Services.Leaderboards.Models;
using UnityEngine;

namespace DrawArrow.Editor
{
    public static class StreakRankingValidation
    {
        [Serializable]
        sealed class Metadata
        {
            public string name = "Player", lastWinDate;
            public int avatar, streakDays;
            public long streakReachedAtUtcTicks;
        }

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
            const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            var now = new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);
            var p = new ProgressData { hasStartedGame = true, mainLevelsCompleted = 10 };
            p.SelectedClassicIndex = 10;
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

            var isCurrent = typeof(GameApp).GetMethod("IsCurrentStreakEntry", PrivateStatic);
            var compare = typeof(GameApp).GetMethod("CompareStreakEntries", PrivateStatic);
            LeaderboardEntry Entry(string id, int days, DateTime reached, DateTime date, int rank = 500) =>
                new LeaderboardEntry(id, id, rank, DailyWinRanking.Score(days, reached.Ticks), metadata: JsonUtility.ToJson(new Metadata
                {
                    name = id, streakDays = days, streakReachedAtUtcTicks = reached.Ticks,
                    lastWinDate = DailyChallengeProgress.DateKey(date)
                }));
            bool Current(LeaderboardEntry entry) => (bool)isCurrent.Invoke(null, new object[] { entry, now });
            int Compare(LeaderboardEntry a, LeaderboardEntry b) => (int)compare.Invoke(null, new object[] { a, b });
            var active = Entry("active", 10, now.AddMinutes(-1), now);
            var expired = Entry("expired", 99, now.AddDays(-2), now.AddDays(-2));
            Check(Current(active) && !Current(expired), "Live metadata removes an expired leader without waiting for that player to log in.");
            Check(!Current(new LeaderboardEntry("missing", "missing", 0, 5, metadata: "{}")), "Missing streak metadata is excluded.");
            Check(!Current(new LeaderboardEntry("bad", "bad", 0, 5, metadata: "bad json")), "Malformed metadata is excluded.");
            var early = Entry("early", 10, now.AddTicks(-1), now);
            var later = Entry("later", 10, now, now);
            Check(early.Score == later.Score && Compare(early, later) < 0, "Full UTC ticks resolve a floating-point score tie.");
            var rows = new List<LeaderboardEntry> { later, expired, active, early };
            rows.RemoveAll(row => !Current(row));
            rows.Sort(Compare);
            Check(rows.Count == 3 && rows[0].PlayerId == "active" && rows[1].PlayerId == "early" && rows[2].PlayerId == "later",
                "Current players sort by days then actual achievement time.");

            var host = new GameObject("Streak ranking validation");
            host.SetActive(false);
            try
            {
                var app = host.AddComponent<GameApp>();
                var category = typeof(GameApp).GetNestedType("RankingCategory", BindingFlags.NonPublic);
                object streak = Enum.Parse(category, "Streak");
                typeof(GameApp).GetField("rankingMode", PrivateInstance).SetValue(app, streak);
                Check((string)typeof(GameApp).GetMethod("RankingId", PrivateStatic).Invoke(null, new[] { streak }) == "daily-win-streak",
                    "Streak maps to its own leaderboard.");
                Check((string)typeof(GameApp).GetMethod("FormatRankingScore", PrivateInstance).Invoke(app, new object[] { score }) == "2 days",
                    "UI does not expose the encoded tie-break fraction.");
                var ranks = (Dictionary<string, int>)typeof(GameApp).GetField("streakDisplayRanks", PrivateInstance).GetValue(app);
                ranks[active.PlayerId] = 1;
                Check((int)typeof(GameApp).GetMethod("RankingPosition", PrivateInstance).Invoke(app, new object[] { active }) == 1,
                    "Visible current rank excludes expired predecessors.");
                Check((int)typeof(GameApp).GetMethod("RankingPosition", PrivateInstance).Invoke(app, new object[] { later }) == 0,
                    "Outside-top-100 player cannot display a stale raw rank.");
                object classic = Enum.Parse(category, "Classic");
                typeof(GameApp).GetField("rankingMode", PrivateInstance).SetValue(app, classic);
                Check((int)typeof(GameApp).GetMethod("RankingPosition", PrivateInstance).Invoke(app, new object[] { active }) == 501,
                    "Other boards keep the actual service rank.");
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
            Check(File.ReadAllText("Assets/daily-win-streak.lb").Contains("keepLatest"), "Online score can decrease when a streak breaks.");
            DailyWinValidation.Run();
            Directory.CreateDirectory("Verification");
            File.WriteAllText("Verification/streak-rankings.json", "{\"passed\":true,\"checks\":" + checks + "}");
            Debug.Log("STREAK_RANKINGS_VALIDATION_PASSED checks=" + checks);
        }
    }
}
