using System;
using UnityEngine;
namespace DrawArrow.Editor
{
    public static class StarRaceBotsValidation
    {
        public static void Run()
        {
            int checks = 0;
            void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
            var start = new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc);
            Check(StarRaceBots.Standings(start, start.AddHours(23.99), 42).Count == 0, "No early spawn");
            int total = 0;
            for (int day = 1; day <= 6; day++)
            {
                total += day + 2;
                var rows = StarRaceBots.Standings(start, start.AddDays(day), 42);
                Check(rows.Count == total, "Correct cumulative bot count");
                foreach (var row in rows.FindAll(item => item.id.StartsWith("cup-bot-" + day + "-")))
                    Check(row.stars == day * 10 + 2, "New bots have exact starting score");
            }
            var before = StarRaceBots.Standings(start, start.AddHours(24), 42);
            var after = StarRaceBots.Standings(start, start.AddHours(25), 42);
            for (int i = 0; i < before.Count; i++)
                Check(after[i].stars - before[i].stars is 1 or 2, "One hourly increment");
            var frozen = StarRaceBots.Standings(start, start.AddDays(7), 42);
            var later = StarRaceBots.Standings(start, start.AddDays(60), 42);
            Check(frozen.Count == 33 && later.Count == 33, "No bots after day six");
            for (int i = 0; i < frozen.Count; i++) Check(frozen[i].stars == later[i].stars, "Scores freeze at Sunday end");
            var offline = StarRaceBots.Standings(start, start.AddHours(86), 42);
            var reopen = StarRaceBots.Standings(start, start.AddHours(86.9), 42);
            for (int i = 0; i < offline.Count; i++) Check(offline[i].stars == reopen[i].stars, "Reopen cannot reroll or grant partial hour");
            Check(StarRaceBots.Standings(start, start.AddDays(-1), 42).Count == 0, "Future start is safe");
            var progress = new ProgressData();
            var week = StarRaceCup.Enter(progress, start);
            week.stars = 10000;
            int hints = progress.freeHints;
            Check(StarRaceCup.ClaimFinishedWeeks(progress, start.AddDays(6.99)) == 0, "No reward before week end");
            Check(StarRaceCup.ClaimFinishedWeeks(progress, start.AddDays(7)) == 5, "Winner receives 5 hints on next week login");
            Check(progress.freeHints == hints + 5 && week.rewardRank == 1, "Rank and reward stored");
            var loaded = JsonUtility.FromJson<ProgressData>(JsonUtility.ToJson(progress));
            Check(StarRaceCup.ClaimFinishedWeeks(loaded, start.AddDays(8)) == 0, "Reopening cannot claim twice");
            foreach (int rank in new[] { 1, 2, 3, 4, 5, 10, 11, 100, 101, 0 })
            {
                int expected = rank == 1 ? 5 : rank == 2 || rank == 3 ? 4 : rank == 4 ? 3 : rank == 5 || rank == 10 ? 2 : rank == 11 || rank == 100 ? 1 : 0;
                Check(StarRaceCup.Reward(rank) == expected, "Reward bracket " + rank);
            }
            Check(StarRaceCup.Board(progress, week.monday, week.stars, start.AddDays(7)).Length == 34, "Player plus 33 bots");
            Debug.Log("CUP_BOTS_VALIDATION_PASSED checks=" + checks);
        }
    }
}
