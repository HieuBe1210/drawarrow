using System;
using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
        void DrawStarRaceVictory()
        {
            var result = starRaceVictory;
            if (result == null) return;
            var panel = overlayPanel;
            float top = panel.y;
            var green = CircuitStyle.Beige ? CircuitStyle.Success : Ink.Hex("2B986A");
            var scoreInk = CircuitStyle.Theme == 2 ? Ink.Hex("79E2D0") : StarRaceAccent;
            DrawOverlayShade(.55f);
            Ink.Card(new Rect(panel.x, panel.y + 9, panel.width, panel.height), Ink.WithAlpha(Color.black, .18f), 38);
            Ink.Card(panel, CircuitStyle.Panel, 38);
            Ink.Card(new Rect(120, top + 20, 840, 164), StarRaceAccent, 28);
            DrawStarRaceBackdrop(new Vector2(540, top + 90), 420, .6f);
            var matrix = GUI.matrix;
            var cup = new Vector2(233, top + 104);
            GUIUtility.ScaleAroundPivot(Vector2.one * .57f, cup);
            DrawStarRaceTrophy(cup, StarRaceAccent);
            GUI.matrix = matrix;
            Ink.TextAt(new Rect(330, top + 32, 570, 86), "Event Cup", 59, Color.white, TextAnchor.MiddleLeft, true);
            Ink.TextAt(new Rect(334, top + 116, 560, 48), "Arrow Gold · Weekly leaderboard", 27, Color.white);

            int earned = result.stars - result.previousStars;
            var badge = new Rect(148, top + 210, 784, 84);
            Ink.Card(badge, CircuitStyle.SoftControl, 21);
            string rank = result.Waiting ? "Updating rank…" : result.DisplayRank > 0 ? $"Your rank  #{result.DisplayRank:N0}" : "Your weekly total";
            Ink.TextAt(new Rect(badge.x + 24, badge.y, 490, badge.height), rank, 37, FG, TextAnchor.MiddleLeft, true);
            DrawGoldScore(new Rect(badge.xMax - 248, badge.y, 220, badge.height), result.DisplayStars.ToString(), 39, scoreInk, right: true);
            var caption = new Rect(148, top + 300, 784, 48);
            if (earned > 0) DrawGoldScore(caption, $"+{earned}", 27, FG, "earned this level");
            else Ink.TextAt(caption, "Win Classic levels to earn gold arrows", 27, FG, TextAnchor.MiddleCenter);

            var viewport = new Rect(146, top + 368, 788, 660);
            GUI.BeginGroup(viewport);
            if (!result.Waiting && result.AfterRank > 0)
            {
                foreach (var entry in result.Before)
                {
                    if (entry.id == result.PlayerId) continue;
                    var next = Array.Find(result.After, item => item.id == entry.id);
                    DrawCupMovingRow(entry, next, result, viewport.width, viewport.height);
                }
                foreach (var entry in result.After)
                    if (entry.id != result.PlayerId && !Array.Exists(result.Before, item => item.id == entry.id))
                        DrawCupMovingRow(null, entry, result, viewport.width, viewport.height);
            }
            else
            {
                Ink.TextAt(new Rect(30, 74, viewport.width - 60, 96), result.Waiting ? "Finding your place…" : "Gold arrows saved!",
                    38, FG, TextAnchor.MiddleCenter, true);
                Ink.TextAt(new Rect(45, 452, viewport.width - 90, 110), result.Waiting ? "Your cup progress is already saved." :
                    result.stars == 0 ? "Earn gold arrows in Classic to enter the leaderboard." :
                    "Connect to view your live ranking.", 29, FG, TextAnchor.MiddleCenter);
            }

            // Keep You anchored in the middle, like the reference. Other rows
            // travel behind it, making overtakes legible even on large rank jumps.
            float pulse = result.Waiting ? 0 : Mathf.Sin(Mathf.Clamp01(result.Elapsed / .7f) * Mathf.PI);
            var own = new Rect(4, viewport.height * .5f - 52 - pulse * 3, viewport.width - 8, 104);
            int position = result.Waiting ? 0 : result.DisplayRank;
            var rim = RankPodiumArt.IsPodium(position) ? RankPodiumArt.Metal(position) : Ink.Hex("EABB4C");
            Ink.Card(new Rect(own.x - 3, own.y - 3, own.width + 6, own.height + 6), rim, 20);
            Ink.Card(own, green, 17);
            if (RankPodiumArt.IsPodium(position))
                RankPodiumArt.DrawBadge(new Rect(own.x + 25, own.y + 2, 90, 100), position, Time.unscaledTime);
            else Ink.TextAt(new Rect(own.x + 6, own.y, 156, own.height), position > 0 ? $"#{position:N0}" : "—",
                27, Color.white, TextAnchor.MiddleCenter, true);
            string playerName = ProfileNames.Normalize(Progress.playerName);
            DrawRankingProfile(own, own.xMax - 191, Progress.avatarIndex,
                string.IsNullOrEmpty(playerName) ? "Player" : playerName, true);
            Ink.Card(new Rect(own.xMax - 191, own.y + 20, 169, 64), Ink.WithAlpha(Color.black, .15f), 14);
            DrawGoldScore(new Rect(own.xMax - 191, own.y + 20, 169, 64), result.DisplayStars.ToString(), 32, Color.white);
            GUI.EndGroup();

            bool settled = result.CanContinue;
            int climbed = result.BeforeRank > 0 && result.AfterRank > 0 ? result.BeforeRank - result.AfterRank : 0;
            string status = result.Waiting ? "Updating…" : !settled ? "Collecting gold arrows…" :
                climbed > 0 ? $"Up {climbed:N0} places!" : result.AfterRank == 1 ? "You're in first place!" :
                result.BeforeRank == 0 && result.AfterRank > 0 ? "You're on the leaderboard!" :
                result.AfterRank > 0 ? "Keep going!" : "Keep collecting gold arrows!";
            Ink.TextAt(new Rect(150, top + 1054, 780, 56), status, 37, FG, TextAnchor.MiddleCenter, true);
            if (settled)
            {
                if (Ink.Button(new Rect(302, top + 1134, 476, 78), "Continue", green, Color.white, 35))
                {
                    result.Continue();
                    UpdateStarRaceVictory(0);
                }
            }
            else Ink.TextAt(new Rect(220, top + 1134, 640, 78), "Level complete", 29, FG, TextAnchor.MiddleCenter);
            if (!result.Waiting && (earned > 0 || climbed > 0)) DrawCupRankConfetti(panel, result.Elapsed);
        }

        void DrawCupMovingRow(StarRaceStanding before, StarRaceStanding after, StarRaceVictory result, float width, float height)
        {
            float p = result.Movement;
            int movement = result.BeforeRank > 0 ? result.BeforeRank - result.AfterRank : 0;
            float travel = Mathf.Clamp(movement, -7, 7);
            float start = before != null ? Mathf.Clamp(before.position - result.BeforeRank, -7, 7) :
                Mathf.Clamp(after.position - result.AfterRank, -7, 7) - travel;
            float end = after != null ? Mathf.Clamp(after.position - result.AfterRank, -7, 7) : start + travel;
            float y = height * .5f - 50 + Mathf.Lerp(start, end, p) * 110;
            if (y + 100 < 0 || y > height) return;
            var entry = p < .5f ? before ?? after : after ?? before;
            float alpha = before == null ? p : after == null ? 1 - p : 1;
            if (alpha <= 0) return;
            var color = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * alpha);
            DrawRankingRow(new Rect(4, y, width - 8, 100), entry.position, entry.name, entry.avatar, entry.stars.ToString(), Time.unscaledTime, gold: true);
            GUI.color = color;
        }

        static void DrawCupRankConfetti(Rect panel, float elapsed)
        {
            if (Event.current.type != EventType.Repaint) return;
            float t = Mathf.Max(0, elapsed - .35f);
            float fade = Mathf.Clamp01((StarRaceVictory.Duration - elapsed) / .75f);
            var matrix = GUI.matrix;
            for (int i = 0; i < 44 && t > 0; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                float v = (i * 47 % 43) / 42f;
                var point = new Vector2(panel.center.x + side * (panel.width * .42f - (40 + v * 130) * t),
                    panel.y + 130 - (130 + i % 7 * 38) * t + 175 * t * t);
                if (!panel.Contains(point)) continue;
                GUI.matrix = matrix * Matrix4x4.TRS(point, Quaternion.Euler(0, 0, i * 37 + t * (60 + i * 3)), Vector3.one);
                Ink.Rect(new Rect(-5, -9, 10, 18), Ink.WithAlpha(VictoryConfettiColors[i % VictoryConfettiColors.Length], fade));
            }
            GUI.matrix = matrix;
        }
    }
}
