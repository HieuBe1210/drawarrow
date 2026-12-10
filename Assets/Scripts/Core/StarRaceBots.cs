using System;
using System.Collections.Generic;

namespace DrawArrow
{
    // Derive each hourly roll from the event seed and bot identity. Revisiting
    // the board cannot reroll scores; offline hours produce the same result.
    public static class StarRaceBots
    {
        public const int LastDay = 6;
        public const int EventDays = 7;
        static readonly string[] PlayerNames =
        {
            "Luna", "MinhAnh", "Noah", "Sakura", "Alex", "BaoNgoc", "Mia", "Kai",
            "Sophie", "TuanKiet", "Leo", "Yuki", "Emma", "GiaHan", "Oliver", "Aria",
            "Ethan", "LinhChi", "Finn", "Chloe", "Haru", "DucMinh", "Zoe", "Lucas",
            "Nina", "HoangNam", "Theo", "Isla", "Ren", "ThaoVy", "Felix", "Ivy",
            "Milo", "AnNhien", "Ruby", "Oscar", "MaiAnh", "Nora", "Jasper", "Sora"
        };
        public static int AddedOnDay(int day) => day >= 1 && day <= LastDay ? day + 2 : 0;
        public static int StartingStars(int day) => day * 10 + 2;

        public static List<StarRaceStanding> Standings(DateTime startUtc, DateTime nowUtc, int seed)
        {
            var result = new List<StarRaceStanding>(33);
            long elapsedTicks = Math.Max(0, (nowUtc - startUtc).Ticks);
            int hours = (int)Math.Min(EventDays * 24, elapsedTicks / TimeSpan.TicksPerHour);
            for (int day = 1; day <= LastDay; day++)
            {
                int bornAtHour = day * 24;
                if (hours < bornAtHour) break;
                for (int number = 0; number < AddedOnDay(day); number++)
                {
                    int stars = StartingStars(day);
                    for (int hour = bornAtHour + 1; hour <= hours; hour++)
                        stars += HourlyGain(seed, day, number, hour);
                    result.Add(new StarRaceStanding
                    {
                        id = "cup-bot-" + day + "-" + number,
                        name = PlayerNames[(int)(((uint)seed + (uint)result.Count) % (uint)PlayerNames.Length)],
                        avatar = result.Count % 8,
                        stars = stars
                    });
                }
            }
            return result;
        }

        public static int HourlyGain(int seed, int day, int number, int hour)
        {
            unchecked
            {
                uint value = (uint)seed ^ ((uint)day * 0x9e3779b9u) ^
                    ((uint)(number + 1) * 0x85ebca6bu) ^ ((uint)hour * 0xc2b2ae35u);
                value ^= value >> 16; value *= 0x7feb352du;
                value ^= value >> 15; value *= 0x846ca68bu;
                value ^= value >> 16;
                return 1 + (int)(value & 1);
            }
        }
    }
}
