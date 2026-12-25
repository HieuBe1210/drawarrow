using System;
using System.IO;
using UnityEngine;

namespace DrawArrow.Editor
{
    public static class StarRaceCupValidation
    {
        const string WeekKey = "2026-12-07";
        static readonly DateTime WeekStart = new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc);

        static ProgressData EnteredWeek(string key = WeekKey, int stars = 14)
        {
            var progress = new ProgressData();
            progress.starRaceWeeks.Add(new StarRaceWeek { monday = key, stars = stars });
            return progress;
        }

        static void Check(bool value, string message, ref int checks)
        {
            if (!value) throw new Exception("Star Race Cup: " + message);
            checks++;
        }

        [UnityEditor.MenuItem("Draw Arrow/Validate Star Race Cup")]
        public static void Run()
        {
            int checks = 0;
            DateTime nextWeek = WeekStart.AddDays(7);
            var waiting = EnteredWeek();
            var waitingWeek = waiting.starRaceWeeks[0];
            int startingHints = waiting.freeHints;
            Check(StarRaceCup.CanClaim(waitingWeek, nextWeek), "A finished week with earned stars can await an online result.", ref checks);
            Check(waiting.freeHints == startingHints && !waitingWeek.rewardClaimed && waitingWeek.rewardRank == 0,
                "Eligibility alone never invents first place or grants a reward.", ref checks);
            foreach (int unavailableRank in new[] { 0, -1 })
            {
                Check(!StarRaceCup.TryClaim(waiting, WeekKey, unavailableRank, nextWeek, out int hints) && hints == 0,
                    "An unavailable rank cannot claim rewards: " + unavailableRank, ref checks);
                Check(waiting.freeHints == startingHints && !waitingWeek.rewardClaimed && waitingWeek.rewardRank == 0,
                    "Missing online results leave the week pending for retry.", ref checks);
            }
            Check(!StarRaceCup.TryClaim(waiting, "2026-11-30", 1, nextWeek, out int missingHints) && missingHints == 0 &&
                waiting.starRaceWeeks.Count == 1 && waiting.freeHints == startingHints,
                "A result for an unknown local week cannot create a reward claim.", ref checks);

            int[] ranks = { 1, 2, 3, 4, 5, 10, 11, 100, 101, int.MaxValue };
            int[] rewards = { 5, 4, 4, 3, 2, 2, 1, 1, 0, 0 };
            for (int i = 0; i < ranks.Length; i++)
            {
                var progress = EnteredWeek();
                var week = progress.starRaceWeeks[0];
                int beforeHints = progress.freeHints;
                Check(StarRaceCup.TryClaim(progress, WeekKey, ranks[i], nextWeek, out int hints) && hints == rewards[i],
                    "Archived rank maps to the correct reward: " + ranks[i], ref checks);
                Check(week.rewardClaimed && week.rewardRank == ranks[i] && week.rewardHints == rewards[i] &&
                    progress.freeHints == beforeHints + rewards[i],
                    "The actual rank and awarded amount are persisted together.", ref checks);
                Check(!StarRaceCup.TryClaim(progress, WeekKey, 1, nextWeek.AddDays(1), out int duplicateHints) &&
                    duplicateHints == 0 && progress.freeHints == beforeHints + rewards[i] && week.rewardRank == ranks[i],
                    "A later login or different rank cannot award the same week twice.", ref checks);
            }

            foreach (var utc in new[] { WeekStart, nextWeek.AddTicks(-1) })
            {
                var progress = EnteredWeek();
                Check(!StarRaceCup.CanClaim(progress.starRaceWeeks[0], utc) &&
                    !StarRaceCup.TryClaim(progress, WeekKey, 1, utc, out int hints) && hints == 0,
                    "The current event is not settled before the next Monday.", ref checks);
            }
            Check(!StarRaceCup.CanClaim(EnteredWeek("2026-12-21").starRaceWeeks[0], nextWeek),
                "A future event cannot be settled.", ref checks);
            foreach (int stars in new[] { 0, -1 })
            {
                var progress = EnteredWeek(stars: stars);
                Check(!StarRaceCup.CanClaim(progress.starRaceWeeks[0], nextWeek) &&
                    !StarRaceCup.TryClaim(progress, WeekKey, 1, nextWeek, out int hints) && hints == 0,
                    "An event with no earned stars cannot receive placement rewards.", ref checks);
            }
            foreach (string key in new[] { null, "", "invalid", "2026-12-08", "2026-12-7" })
            {
                var progress = EnteredWeek(key);
                Check(!StarRaceCup.CanClaim(progress.starRaceWeeks[0], nextWeek) &&
                    !StarRaceCup.TryClaim(progress, key, 1, nextWeek, out int hints) && hints == 0,
                    "Malformed or non-Monday save keys cannot receive rewards.", ref checks);
                Check(!StarRaceCup.MatchesWeek(key, WeekStart, nextWeek),
                    "Malformed save keys cannot match an archive.", ref checks);
            }

            var legacy = EnteredWeek();
            var legacyWeek = legacy.starRaceWeeks[0];
            legacyWeek.rewardClaimed = true;
            legacyWeek.rewardRank = 4;
            legacyWeek.rewardHints = 3;
            int legacyHints = legacy.freeHints;
            Check(!StarRaceCup.CanClaim(legacyWeek, nextWeek) &&
                !StarRaceCup.TryClaim(legacy, WeekKey, 1, nextWeek, out int legacyReward) && legacyReward == 0 &&
                legacy.freeHints == legacyHints && legacyWeek.rewardRank == 4 && legacyWeek.rewardHints == 3,
                "An existing claimed reward stays claimed after removing local bot standings.", ref checks);

            Check(StarRaceCup.MatchesWeek(WeekKey, WeekStart, nextWeek),
                "A complete Monday-to-Monday archive matches its event.", ref checks);
            Check(StarRaceCup.MatchesWeek(WeekKey, DateTime.SpecifyKind(WeekStart, DateTimeKind.Unspecified),
                DateTime.SpecifyKind(nextWeek, DateTimeKind.Unspecified)),
                "SDK timestamps without a DateTime kind are interpreted as UTC.", ref checks);
            Check(StarRaceCup.MatchesWeek(WeekKey, WeekStart.ToLocalTime(), nextWeek.ToLocalTime()),
                "Equivalent local timestamps are normalized before matching.", ref checks);
            Check(!StarRaceCup.MatchesWeek(WeekKey, WeekStart.AddDays(-7), WeekStart),
                "Another week's archive cannot award this week.", ref checks);
            Check(StarRaceCup.MatchesWeek(WeekKey, WeekStart.AddMinutes(19).AddSeconds(5), nextWeek.AddMinutes(52).AddSeconds(14)),
                "Scheduled resets can finish at different minutes within the Monday UTC hour.", ref checks);
            Check(!StarRaceCup.MatchesWeek(WeekKey, WeekStart.AddHours(1), nextWeek),
                "An archive starting outside the scheduled hour is invalid.", ref checks);
            Check(!StarRaceCup.MatchesWeek(WeekKey, WeekStart, nextWeek.AddTicks(-1)) &&
                !StarRaceCup.MatchesWeek(WeekKey, WeekStart, nextWeek.AddHours(1)),
                "An archive must end within the expected weekly reset hour.", ref checks);
            Check(!StarRaceCup.MatchesWeek(WeekKey, nextWeek, WeekStart),
                "Reversed archive bounds are invalid.", ref checks);

            var cupProgress = new ProgressData { mainLevelsCompleted = FeatureUnlocks.StarRaceLevel - 1 };
            DateTime cupWin = new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
            Check(StarRace.RecordClassicWin(cupProgress, 6, cupWin) == 0 &&
                cupProgress.starRaceWeeks.Count == 1 && cupProgress.starRaceWeeks[0].stars == 6,
                "A won level adds exactly its yellow-arrow count to the Cup score.", ref checks);
            Check(StarRace.RecordClassicWin(cupProgress, 3, cupWin) == 0 &&
                cupProgress.starRaceWeeks[0].stars == 9,
                "A replay adds its entire gold arrow count.", ref checks);
            Check(StarRace.RecordClassicWin(cupProgress, 3, cupWin) == 1 &&
                cupProgress.starRaceWeeks[0].stars == 12,
                "Crossing ten gold arrows awards one hint.", ref checks);
            Check(StarRace.GoldArrows(CircuitLevels.MainSetCount * 3) == 0 &&
                StarRace.OnlineGoldScore(0) == 0 && StarRace.GoldArrows(StarRace.OnlineGoldScore(12)) == 12,
                "Gold scores round-trip separately from old heart scores.", ref checks);

            Directory.CreateDirectory("Verification");
            File.WriteAllText("Verification/star-race-cup.json", "{\"passed\":true,\"checks\":" + checks + "}");
            Debug.Log("STAR_RACE_CUP_VALIDATION_PASSED checks=" + checks);
        }
    }
}
