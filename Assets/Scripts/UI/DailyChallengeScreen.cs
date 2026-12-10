using System;
using System.Globalization;
using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
        bool dailyChallengeOpen, dailyCollectionOpen;
        DateTime dailyCalendarMonth, dailySelectedDate;
        int dailyCollectionYear;
        static readonly string[] DailyWeekdays = { "MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN" };
        static readonly Color DailyCompleteColor = Ink.Hex("419679");

        public void OpenDailyChallenge(DateTime? selected = null)
        {
            if (!FeatureUnlocks.DailyUnlocked(Progress))
            {
                Notify("Unlock at level " + FeatureUnlocks.DailyLevel);
                return;
            }
            if (page != Page.Home) ReturnHome();
            DailyChallengeProgress.Ensure(Progress);
            var today = DateTime.UtcNow.Date;
            dailySelectedDate = DailyChallengeProgress.ClampDate(selected ?? today, today);
            dailyCalendarMonth = new DateTime(dailySelectedDate.Year, dailySelectedDate.Month, 1);
            dailyCollectionYear = dailyCalendarMonth.Year;
            dailyCollectionOpen = false;
            if (!dailyChallengeOpen) Play("daily_calendar", .4f);
            dailyChallengeOpen = true;
            moreGamesOpen = starRaceOpen = false;
        }

        void DrawDailyChallenge()
        {
            DrawOverlayShade(new Rect(0, 0, Width, Height), .48f);
            var panel = new Rect(44, 112, 992, 1660);
            Ink.Card(panel, CircuitStyle.Panel, 40);
            if (dailyCollectionOpen) DrawDailyCupCollection(panel);
            else DrawDailyCalendar(panel);
        }

        void DrawDailyHeader(string title, string subtitle)
        {
            Ink.TextAt(new Rect(84, 150, 800, 76), title, 54, FG, TextAnchor.MiddleLeft, true);
            Ink.TextAt(new Rect(86, 233, 780, 48), subtitle, 27,
                Ink.WithAlpha(FG, .66f), TextAnchor.MiddleLeft);
            var close = new Rect(920, 153, 72, 72);
            Ink.Card(close, CircuitStyle.SoftControl, 24);
            var center = close.center;
            if (dailyCollectionOpen)
            {
                Ink.Line(center + new Vector2(9, -16), center + new Vector2(-7, 0), 5, FG);
                Ink.Line(center + new Vector2(-7, 0), center + new Vector2(9, 16), 5, FG);
            }
            else
            {
                Ink.Line(center + new Vector2(-12, -12), center + new Vector2(12, 12), 5, FG);
                Ink.Line(center + new Vector2(-12, 12), center + new Vector2(12, -12), 5, FG);
            }
            if (Ink.HitButton(close, GUIContent.none, GUIStyle.none))
            {
                if (dailyCollectionOpen) dailyCollectionOpen = false;
                else dailyChallengeOpen = false;
            }
        }

        void DrawDailyCalendar(Rect panel)
        {
            var today = DateTime.UtcNow.Date;
            int year = dailyCalendarMonth.Year, month = dailyCalendarMonth.Month;
            int count = DailyChallengeProgress.GetMonthProgress(Progress, year, month);
            int days = DateTime.DaysInMonth(year, month);
            bool earned = DailyChallengeProgress.HasMonthCup(Progress, year, month);
            DrawDailyHeader("Daily Challenge", "A new puzzle every day. A cup for every month.");

            var hero = new Rect(82, 306, 916, 252);
            Ink.Card(hero, Ink.WithAlpha(CircuitStyle.Accent, .075f), 28);
            DailyCupArt.Draw(new Rect(100, 313, 208, 228), year, month, earned);
            Ink.TextAt(new Rect(330, 329, 630, 52), earned ? "Monthly cup earned!" : "Your monthly cup",
                35, FG, TextAnchor.MiddleLeft, true);
            Ink.TextAt(new Rect(330, 387, 620, 46), $"{count} / {days} days completed", 30,
                Ink.WithAlpha(FG, .72f), TextAnchor.MiddleLeft);
            var progress = new Rect(330, 449, 622, 15);
            Ink.Card(progress, Ink.WithAlpha(FG, .09f), 8);
            if (count > 0) Ink.Card(new Rect(progress.x, progress.y, progress.width * count / days, progress.height),
                earned ? DailyCompleteColor : CircuitStyle.Accent, 8);
            if (Ink.Button(new Rect(330, 486, 304, 50), "Cup collection", CircuitStyle.SoftControl, FG, 25))
            {
                dailyCollectionYear = year;
                dailyCollectionOpen = true;
            }
            Ink.TextAt(new Rect(654, 488, 300, 46), earned ? "All days complete" : "Complete every day", 24,
                Ink.WithAlpha(FG, .6f), TextAnchor.MiddleRight);

            if (DrawDailyNav(new Rect(86, 588, 72, 68), false, dailyCalendarMonth > DailyChallengeProgress.FirstDate))
                ChangeDailyMonth(-1, today);
            Ink.TextAt(new Rect(176, 590, 728, 66), dailyCalendarMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
                43, FG, TextAnchor.MiddleCenter, true);
            var lastDate = DailyChallengeProgress.LastAvailableDate(today);
            bool hasNext = dailyCalendarMonth < new DateTime(lastDate.Year, lastDate.Month, 1);
            if (DrawDailyNav(new Rect(922, 588, 72, 68), true, hasNext)) ChangeDailyMonth(1, today);

            // Month navigation can change the number and alignment of cells in this event.
            year = dailyCalendarMonth.Year; month = dailyCalendarMonth.Month;
            days = DateTime.DaysInMonth(year, month);
            const float left = 92, stride = 130, cellWidth = 116;
            for (int column = 0; column < 7; column++)
                Ink.TextAt(new Rect(left + column * stride, 688, cellWidth, 40), DailyWeekdays[column],
                    23, Ink.WithAlpha(FG, .52f), TextAnchor.MiddleCenter, true);
            int offset = ((int)dailyCalendarMonth.DayOfWeek + 6) % 7;
            for (int day = 1; day <= days; day++)
            {
                int cell = offset + day - 1;
                var date = new DateTime(year, month, day);
                var rect = new Rect(left + cell % 7 * stride, 748 + cell / 7 * 108, cellWidth, 96);
                DrawDailyDay(rect, date, today);
            }

            var detail = new Rect(90, 1426, 900, 144);
            Ink.Card(detail, Ink.WithAlpha(CircuitStyle.Accent, .055f), 24);
            bool finished = DailyChallengeProgress.IsDayFinished(Progress, dailySelectedDate);
            bool saved = DailyChallengeProgress.HasInProgressSave(Progress, dailySelectedDate);
            bool entered = DailyChallengeProgress.IsDayEntered(Progress, dailySelectedDate);
            Ink.TextAt(new Rect(116, 1440, 842, 47), dailySelectedDate.ToString("dddd, MMMM d", CultureInfo.InvariantCulture),
                32, FG, TextAnchor.MiddleLeft, true);
            string description = saved ? (finished ? "Completed · Your replay is saved" : "In progress · Your board is saved")
                : finished ? "Completed · Replay to improve your best time"
                : entered ? "Try again · A fresh chance to finish this day" : "Ready to play · Complete this day to fill your month";
            Ink.TextAt(new Rect(116, 1496, 842, 55), description, 26,
                Ink.WithAlpha(FG, .68f), TextAnchor.MiddleLeft);
            if (CircuitStyle.Button(new Rect(90, 1600, 900, 104),
                saved ? "Continue" : finished ? "Play Again" : entered ? "Try Again" : "Play", CircuitStyle.Accent, 42))
                StartDailyChallenge(dailySelectedDate);
            Ink.TextAt(new Rect(90, 1720, 900, 34), "New puzzle at 00:00 UTC · Future days unlock daily", 22,
                Ink.WithAlpha(FG, .5f), TextAnchor.MiddleCenter);
        }

        void DrawDailyDay(Rect rect, DateTime date, DateTime today)
        {
            bool locked = date > today;
            bool selected = date == dailySelectedDate;
            bool complete = DailyChallengeProgress.IsDayFinished(Progress, date);
            bool saved = DailyChallengeProgress.HasInProgressSave(Progress, date);
            var fill = selected ? CircuitStyle.Accent : complete ? Ink.WithAlpha(DailyCompleteColor, .14f)
                : date == today ? Ink.WithAlpha(CircuitStyle.Accent, .14f) : CircuitStyle.SoftControl;
            var text = selected ? Color.white : complete ? DailyCompleteColor : FG;
            if (locked) { fill = Ink.WithAlpha(FG, .035f); text = Ink.WithAlpha(FG, .3f); }
            var matrix = Ink.BeginButtonVisual(rect);
            Ink.Card(rect, fill, 22);
            Ink.TextAt(new Rect(rect.x, rect.y + 7, rect.width, 57), date.Day.ToString(), 35,
                text, TextAnchor.MiddleCenter, true);
            var mark = new Vector2(rect.center.x, rect.y + 78);
            if (complete) DrawDailyCheck(mark, selected ? Color.white : DailyCompleteColor, 7);
            else if (locked) DrawDailyLock(mark, text);
            else if (saved) { Ink.Circle(mark - Vector2.right * 4, 2.5f, text); Ink.Circle(mark + Vector2.right * 4, 2.5f, text); }
            else if (date == today) Ink.Circle(mark, 3, text);
            GUI.matrix = matrix;
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && !locked;
            if (Ink.HitButton(rect, GUIContent.none, GUIStyle.none)) dailySelectedDate = date;
            GUI.enabled = wasEnabled;
        }

        void ChangeDailyMonth(int delta, DateTime today)
        {
            var target = DailyChallengeProgress.ClampDate(dailyCalendarMonth.AddMonths(delta), today);
            if (target.Year != dailyCalendarMonth.Year || target.Month != dailyCalendarMonth.Month) Play("daily_page", .4f);
            dailyCalendarMonth = new DateTime(target.Year, target.Month, 1);
            int day = Mathf.Min(dailySelectedDate.Day, DateTime.DaysInMonth(dailyCalendarMonth.Year, dailyCalendarMonth.Month));
            dailySelectedDate = dailyCalendarMonth.AddDays(day - 1);
            if (dailySelectedDate > today) dailySelectedDate = today;
        }

        void DrawDailyCupCollection(Rect panel)
        {
            var today = DateTime.UtcNow.Date;
            DrawDailyHeader("Cup Collection", "Complete every day in a month to earn its cup.");
            if (DrawDailyNav(new Rect(86, 310, 72, 68), false, dailyCollectionYear > DailyChallengeProgress.FirstDate.Year)) dailyCollectionYear--;
            if (DrawDailyNav(new Rect(922, 310, 72, 68), true, dailyCollectionYear < DailyChallengeProgress.LastAvailableDate(today).Year)) dailyCollectionYear++;
            int earned = 0;
            for (int month = 1; month <= 12; month++)
                if (DailyChallengeProgress.HasMonthCup(Progress, dailyCollectionYear, month)) earned++;
            Ink.TextAt(new Rect(176, 302, 728, 78), dailyCollectionYear.ToString(), 52, FG, TextAnchor.MiddleCenter, true);
            Ink.TextAt(new Rect(160, 395, 760, 48), $"{earned} / 12 monthly cups collected", 30,
                Ink.WithAlpha(FG, .64f), TextAnchor.MiddleCenter);

            for (int month = 1; month <= 12; month++)
            {
                int index = month - 1;
                var rect = new Rect(88 + index % 3 * 307, 485 + index / 3 * 268, 290, 250);
                var date = new DateTime(dailyCollectionYear, month, 1);
                bool unlocked = date <= today;
                bool owned = DailyChallengeProgress.HasMonthCup(Progress, dailyCollectionYear, month);
                int count = DailyChallengeProgress.GetMonthProgress(Progress, dailyCollectionYear, month);
                var matrix = Ink.BeginButtonVisual(rect, .025f);
                Ink.Card(rect, owned ? Ink.WithAlpha(Ink.Gold, .14f) : Ink.WithAlpha(CircuitStyle.Accent, .055f), 25);
                DailyCupArt.Draw(new Rect(rect.x + 74, rect.y + 13, 142, 157), dailyCollectionYear, month, owned);
                Ink.TextAt(new Rect(rect.x + 8, rect.y + 168, rect.width - 16, 40),
                    date.ToString("MMMM", CultureInfo.InvariantCulture), 28, FG, TextAnchor.MiddleCenter, true);
                string status = owned ? "Collected" : unlocked ? $"{count} / {DateTime.DaysInMonth(dailyCollectionYear, month)} days" : "Coming soon";
                Ink.TextAt(new Rect(rect.x + 8, rect.y + 210, rect.width - 16, 30), status, 23,
                    owned ? DailyCompleteColor : Ink.WithAlpha(FG, .55f), TextAnchor.MiddleCenter);
                GUI.matrix = matrix;
                bool wasEnabled = GUI.enabled;
                GUI.enabled = wasEnabled && unlocked;
                if (Ink.HitButton(rect, GUIContent.none, GUIStyle.none))
                {
                    dailyCalendarMonth = date;
                    dailySelectedDate = date.Year == today.Year && date.Month == today.Month ? today : date;
                    dailyCollectionOpen = false;
                }
                GUI.enabled = wasEnabled;
            }
            if (Ink.Button(new Rect(170, 1615, 740, 88), "Back to calendar", CircuitStyle.Accent, Color.white, 35))
                dailyCollectionOpen = false;
            Ink.TextAt(new Rect(90, 1720, 900, 34), "Tap a month to view its calendar", 24,
                Ink.WithAlpha(FG, .5f), TextAnchor.MiddleCenter);
        }

        static bool DrawDailyNav(Rect rect, bool forward, bool enabled)
        {
            Ink.Card(rect, CircuitStyle.SoftControl, 22);
            float sign = forward ? 1 : -1;
            var center = rect.center;
            var color = Ink.WithAlpha(CircuitStyle.Foreground, enabled ? .9f : .2f);
            Ink.Line(center + new Vector2(-sign * 6, -13), center + new Vector2(sign * 7, 0), 5, color);
            Ink.Line(center + new Vector2(sign * 7, 0), center + new Vector2(-sign * 6, 13), 5, color);
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && enabled;
            bool pressed = Ink.HitButton(rect, GUIContent.none, GUIStyle.none);
            GUI.enabled = wasEnabled;
            return pressed;
        }

        static void DrawDailyCheck(Vector2 center, Color color, float size)
        {
            Ink.Line(center + new Vector2(-size, 0), center + new Vector2(-size * .25f, size * .65f), 3.5f, color);
            Ink.Line(center + new Vector2(-size * .25f, size * .65f), center + new Vector2(size, -size * .7f), 3.5f, color);
        }

        static void DrawDailyLock(Vector2 center, Color color)
        {
            Ink.Card(new Rect(center.x - 6, center.y - 2, 12, 9), color, 2);
            Ink.Curve(center + new Vector2(-4, -2), center + new Vector2(-4, -11), center + new Vector2(0, -10), 2, color);
            Ink.Curve(center + new Vector2(0, -10), center + new Vector2(4, -11), center + new Vector2(4, -2), 2, color);
        }
    }
}
