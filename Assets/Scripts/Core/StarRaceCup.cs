using System;
using System.Collections.Generic;
using System.Globalization;

namespace DrawArrow
{
    public static class StarRaceCup
    {
        public const string PlayerId = "cup-player";
        public static int Reward(int rank) => rank == 1 ? 5 : rank <= 3 && rank > 0 ? 4 :
            rank == 4 ? 3 : rank <= 10 && rank > 0 ? 2 : rank <= 100 && rank > 0 ? 1 : 0;

        public static StarRaceWeek Enter(ProgressData progress, DateTime utc)
        {
            string key = StarRace.WeekKey(utc);
            var week = progress.starRaceWeeks.Find(item => item.monday == key);
            if (week == null) { week = new StarRaceWeek { monday = key }; progress.starRaceWeeks.Add(week); }
            week.botCupEntered = true;
            return week;
        }

        public static StarRaceStanding[] Board(ProgressData progress, string week, int stars, DateTime utc)
        {
            var start = DateTime.ParseExact(week, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            int seed = start.Year * 10000 + start.Month * 100 + start.Day;
            var rows = StarRaceBots.Standings(start, utc, seed);
            rows.Add(new StarRaceStanding { id = PlayerId, name = "You", avatar = progress.avatarIndex, stars = stars });
            rows.Sort((a, b) =>
            {
                if (a.id == b.id) return 0;
                int score = b.stars.CompareTo(a.stars);
                // Stable ties: bots precede the player; bot IDs break bot ties.
                if (score != 0) return score;
                if (a.id == PlayerId) return 1;
                if (b.id == PlayerId) return -1;
                return string.CompareOrdinal(a.id, b.id);
            });
            for (int i = 0; i < rows.Count; i++) rows[i].position = i + 1;
            return rows.ToArray();
        }

        public static int ClaimFinishedWeeks(ProgressData progress, DateTime utc)
        {
            int total = 0;
            var currentStart = StarRace.WeekStart(utc);
            foreach (var week in progress.starRaceWeeks)
            {
                if (!week.botCupEntered || week.rewardClaimed || !DateTime.TryParseExact(week.monday, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) || start >= currentStart) continue;
                var board = Board(progress, week.monday, week.stars, start.AddDays(7));
                int rank = Array.Find(board, row => row.id == PlayerId).position;
                week.rewardRank = rank;
                week.rewardHints = Reward(rank);
                week.rewardClaimed = true;
                total += week.rewardHints;
            }
            progress.freeHints += total;
            return total;
        }
    }
}
