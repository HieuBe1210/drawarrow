using System;
using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
        bool dailyWinOpen, dailyWinJustEarned;

        void OpenDailyWin()
        {
            if (page != Page.Home || !FeatureUnlocks.DailyWinUnlocked(Progress)) return;
            dailyChallengeOpen = dailyCollectionOpen = moreGamesOpen = starRaceOpen = false;
            if (!dailyWinOpen) Play("daily_open", .45f);
            dailyWinOpen = true;
        }

        void DrawDailyWinEntry(Rect rect)
        {
            if (!FeatureUnlocks.DailyWinUnlocked(Progress))
            {
                Ink.Card(rect, CircuitStyle.SoftControl, 24);
                DrawDailyWinCrown(new Rect(rect.x + 20, rect.y + 22, 72, 60), CircuitStyle.ControlInk);
                Ink.TextAt(new Rect(rect.x + 112, rect.y, 270, rect.height), "Daily Win", 32, FG, TextAnchor.MiddleLeft, true);
                Ink.TextAt(new Rect(rect.x + 382, rect.y, rect.width - 410, rect.height),
                    $"Beat Level {FeatureUnlocks.DailyWinRequiredLevel - 1} to unlock", 28, CircuitStyle.ControlInk, TextAnchor.MiddleRight);
                return;
            }
            var now = DateTime.UtcNow;
            int reward = DailyWin.AvailableHints(Progress, now);
            var matrix = Ink.BeginButtonVisual(rect, .018f);
            Ink.Card(rect, reward > 0 ? Color.Lerp(CircuitStyle.Panel, Ink.Gold, .15f) : CircuitStyle.SoftControl, 24);
            var crownColor = Ink.Gold;
            DrawDailyWinCrown(new Rect(rect.x + 20, rect.y + 10, 72, 60), crownColor);
            string streak = Progress.dailyWin.streakDays.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Ink.TextAt(new Rect(rect.x + 20, rect.y + 68, 72, 28), streak,
                Mathf.Min(26, Mathf.FloorToInt(64f / streak.Length)), crownColor, TextAnchor.MiddleCenter, true);
            Ink.TextAt(new Rect(rect.x + 112, rect.y + 9, 580, 44), "Daily Win", 32, FG, TextAnchor.MiddleLeft, true);
            string detail = DailyWin.WonToday(Progress, now) ? $"{Progress.dailyWin.streakDays}-day streak · Today's win complete"
                : "Win today to keep your daily streak";
            Ink.TextAt(new Rect(rect.x + 112, rect.y + 54, 620, 37), detail, 23, FG, TextAnchor.MiddleLeft);
            Ink.TextAt(new Rect(rect.xMax - 214, rect.y, 190, rect.height), reward > 0 ? "Claim gift" : "View",
                28, CircuitStyle.Accent, TextAnchor.MiddleRight, true);
            GUI.matrix = matrix;
            if (Ink.HitButton(rect, GUIContent.none, GUIStyle.none)) OpenDailyWin();
        }

        void CloseDailyWin()
        {
            dailyWinOpen = false;
            dailyWinJustEarned = false;
        }

        void DrawDailyWin()
        {
            bool beforeWin = page == Page.Game && dailyWinJustEarned;
            var now = DateTime.UtcNow;
            DailyWin.Ensure(Progress, now);
            int day = DailyWin.CycleDay(Progress), reward = DailyWin.AvailableHints(Progress, now);
            bool wonToday = DailyWin.WonToday(Progress, now);
            DrawOverlayShade(.48f);
            Ink.Card(overlayPanel, CircuitStyle.Panel, 40);
            Ink.TextAt(new Rect(120, 228, 840, 88), "Daily Win", 62, FG, TextAnchor.MiddleCenter, true);
            Ink.TextAt(new Rect(130, 322, 820, 82), "Win once a day. Grow your streak.\nCollect seven days of gifts!", 30,
                Ink.WithAlpha(FG, .72f), TextAnchor.MiddleCenter);
            DrawDailyWinCrownFire(new Rect(292, 431, 112, 92));
            DrawDailyWinCrown(new Rect(292, 431, 112, 92), Ink.Gold);
            Ink.TextAt(new Rect(425, 412, 430, 122), Progress.dailyWin.streakDays + " days", 70, FG, TextAnchor.MiddleLeft, true);
            Ink.TextAt(new Rect(130, 546, 820, 52), $"Best streak: {Progress.dailyWin.bestStreak} days", 29,
                Ink.WithAlpha(FG, .65f), TextAnchor.MiddleCenter);
            for (int gift = 1; gift <= 7; gift++)
            {
                bool final = gift == 7, completed = gift <= day, claimed = DailyWin.IsClaimed(Progress, gift);
                var rect = final ? new Rect(112, 1090, 856, 196)
                    : new Rect(112 + (gift - 1) % 3 * 292, 642 + (gift - 1) / 3 * 224, 272, 196);
                bool ready = completed && !claimed;
                Ink.Card(rect, ready ? Ink.Gold : claimed ? DailyCompleteColor : CircuitStyle.SoftControl, 24);
                Ink.Card(new Rect(rect.x + 3, rect.y + 3, rect.width - 6, rect.height - 6),
                    Color.Lerp(CircuitStyle.Panel, ready ? Ink.Gold : CircuitStyle.Accent, ready ? .12f : .04f), 21);
                Ink.TextAt(new Rect(rect.x + 12, rect.y + 20, rect.width - 24, 40), "Day " + gift, 28, FG,
                    TextAnchor.MiddleCenter, true);
                if (final) DrawDailyWinCrown(new Rect(rect.center.x - 38, rect.y + 67, 76, 60), Ink.Gold);
                else DrawHintBulb(new Rect(rect.center.x - 28, rect.y + 70, 56, 56), ready ? Ink.Gold : CircuitStyle.Accent);
                Ink.TextAt(new Rect(rect.x + 12, rect.y + 136, rect.width - 24, 40),
                    "+" + DailyWin.RewardHints(gift) + (final ? " Hints · Weekly gift" : " Hint"), 27,
                    FG, TextAnchor.MiddleCenter, true);
            }
            string message = wonToday ? "Today's win is complete. Come back tomorrow!"
                : "Win Classic or today's Daily Challenge to earn today's gift.";
            Ink.TextAt(new Rect(125, 1310, 830, 72), message, 28, FG, TextAnchor.MiddleCenter);
            if (reward > 0)
            {
                if (CircuitStyle.Button(new Rect(130, 1410, 820, 102), "Claim", CircuitStyle.Accent, 39))
                {
                    int granted = DailyWin.ClaimAvailable(Progress, now);
                    SaveStore.Save(Progress);
                    if (granted > 0) Play("daily_claim", .55f);
                    if (beforeWin) CloseDailyWin();
                }
            }
            else if (beforeWin)
            {
                if (CircuitStyle.Button(new Rect(130, 1410, 820, 102), "Continue", CircuitStyle.Accent, 39))
                    CloseDailyWin();
            }
            else
            {
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && !wonToday;
                if (Ink.Button(new Rect(130, 1410, 820, 102), wonToday ? "Come back tomorrow" : "Play Classic",
                    wonToday ? CircuitStyle.SoftControl : CircuitStyle.Accent, wonToday ? FG : Color.white, 37))
                { dailyWinOpen = false; StartGame(GameMode.Classic); }
                GUI.enabled = enabled;
            }
            Ink.TextAt(new Rect(130, 1526, 820, 45), "Resets at 00:00 UTC · Missing a day restarts the streak", 23,
                Ink.WithAlpha(FG, .56f), TextAnchor.MiddleCenter);
            if (Ink.Button(new Rect(340, 1584, 400, 68), "Close", CircuitStyle.SoftControl, FG, 31)) CloseDailyWin();
        }

        static void DrawDailyWinCrownFire(Rect rect)
        {
            if (Event.current.type != EventType.Repaint) return;
            // A short flare every six seconds, with a quiet interval between bursts.
            float time = Time.unscaledTime;
            float phase = Mathf.Repeat(time, 6f);
            if (phase >= 1.8f) return;
            float strength = Mathf.Sin(phase / 1.8f * Mathf.PI);
            // Flame roots lie on the crown's actual strokes, not around its bounds.
            var left = new Vector2(rect.x + rect.width * .14f, rect.y + rect.height * .15f);
            var right = new Vector2(rect.xMax - rect.width * .14f, left.y);
            var bottom = new Vector2(rect.center.x, rect.yMax - rect.height * .2f);
            var baseLeft = bottom - Vector2.right * rect.width * .25f;
            var baseRight = bottom + Vector2.right * rect.width * .25f;
            var tip = new Vector2(rect.center.x, rect.y + 4);
            for (int i = 0; i < 21; i++)
            {
                int stroke = i / 7;
                float along = (i % 7) / 6f;
                var root = stroke == 0 ? Vector2.Lerp(baseLeft, left, along) :
                    stroke == 1 ? Vector2.Lerp(bottom, tip, along) : Vector2.Lerp(baseRight, right, along);
                float height = (15 + 9 * Mathf.Sin(time * 9 + i * 2.3f)) * strength;
                var previous = root;
                for (int step = 1; step <= 6; step++)
                {
                    float t = step / 6f;
                    var point = root + new Vector2(Mathf.Sin(time * 10 + i + t * 3) * 4 * t * strength,
                        -height * t);
                    float width = (1 - t) * 9 + .6f;
                    Ink.Line(previous, point, width, Ink.WithAlpha(Ink.Hex("FF6424"), strength * .9f));
                    Ink.Line(previous, point, width * .48f, Ink.WithAlpha(Ink.Hex("FFF2A3"), strength));
                    previous = point;
                }
            }
        }

        static void DrawDailyWinCrown(Rect rect, Color color)
        {
            var left = new Vector2(rect.x + rect.width * .14f, rect.y + rect.height * .15f);
            var right = new Vector2(rect.xMax - rect.width * .14f, left.y);
            var bottom = new Vector2(rect.center.x, rect.yMax - rect.height * .2f);
            Ink.Line(left, bottom - Vector2.right * rect.width * .25f, 9, color);
            Ink.Line(right, bottom + Vector2.right * rect.width * .25f, 9, color);
            Ink.Line(bottom - Vector2.right * rect.width * .25f, bottom + Vector2.right * rect.width * .25f, 12, color);
            Ink.Line(new Vector2(rect.center.x, rect.y + 4), bottom, 9, color);
            Ink.Circle(left, 7, color); Ink.Circle(right, 7, color); Ink.Circle(new Vector2(rect.center.x, rect.y + 4), 8, color);
        }
    }
}
