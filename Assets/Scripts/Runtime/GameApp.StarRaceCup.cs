using System;
using System.Linq;
using Unity.Services.Leaderboards.Models;
using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
        long cupDisplayHour = -1;
        void AddCupBotsToClassicRanking()
        {
            if (!FeatureUnlocks.StarRaceUnlocked(Progress)) return;
            var utc = DateTime.UtcNow;
            var bots = StarRaceBots.Standings(StarRace.WeekStart(utc), utc,
                StarRace.WeekStart(utc).Year * 10000 + StarRace.WeekStart(utc).Month * 100 + StarRace.WeekStart(utc).Day);
            var entries = starRaceEntries.ToList();
            foreach (var bot in bots)
                entries.Add(new LeaderboardEntry(bot.id, bot.name, 0, bot.stars / 3,
                    metadata: JsonUtility.ToJson(new StarRaceProfile { name = bot.name, avatar = bot.avatar })));
            var sorted = entries.OrderByDescending(row => row.Score)
                .ThenBy(row => row.PlayerId.StartsWith("cup-bot-", StringComparison.Ordinal) ? 1 : 0)
                .ThenBy(row => row.Rank).ThenBy(row => row.PlayerId, StringComparer.Ordinal).Take(RankingLimit).ToArray();
            starRaceEntries = sorted.Select((row, index) => new LeaderboardEntry(row.PlayerId, row.PlayerName,
                index, row.Score, metadata: row.Metadata)).ToArray();
            if (starRacePlayerEntry != null)
            {
                var player = starRacePlayerEntry;
                int passed = bots.Count(bot => bot.stars / 3 > player.Score);
                starRacePlayerEntry = new LeaderboardEntry(player.PlayerId, player.PlayerName,
                    player.Rank + passed, player.Score, metadata: player.Metadata);
            }
        }

        void RefreshLocalCup()
        {
            var utc = DateTime.UtcNow;
            var week = StarRaceCup.Enter(Progress, utc);
            var rows = StarRaceCup.Board(Progress, week.monday, week.stars, utc);
            starRaceEntries = rows.Select(row => new LeaderboardEntry(row.id, row.name, row.position - 1, row.stars,
                metadata: JsonUtility.ToJson(new StarRaceProfile { name = row.name, avatar = row.avatar }))).ToArray();
            starRacePlayerEntry = starRaceEntries.First(row => row.PlayerId == StarRaceCup.PlayerId);
            starRaceError = null;
            cupDisplayHour = utc.Ticks / TimeSpan.TicksPerHour;
            SaveStore.Save(Progress);
        }

        void ClaimCupLoginRewards()
        {
            if (Progress == null) return;
            int reward = StarRaceCup.ClaimFinishedWeeks(Progress, DateTime.UtcNow);
            if (reward <= 0) return;
            SaveStore.Save(Progress);
            Play("weekly_reward", .5f);
            Notify("Event Cup: +" + reward + " Hints from last week's results!");
        }
    }
}
