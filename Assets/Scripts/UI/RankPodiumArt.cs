using UnityEngine;

namespace DrawArrow
{
    // Shared by all leaderboards and the weekly Arrow Gold cup event.
    internal static class RankPodiumArt
    {
        internal static bool IsPodium(int position) => position >= 1 && position <= 3;
        internal static Color Metal(int position) => Ink.Hex(position == 1 ? "E9B541" : position == 2 ? "ABBBD1" : "CF8C58");
        static Color Shadow(int position) => Ink.Hex(position == 1 ? "8B5B16" : position == 2 ? "526781" : "7B472A");
        static Color Highlight(int position) => Ink.Hex(position == 1 ? "FFF0B0" : position == 2 ? "F1F7FF" : "FFD6AD");

        internal static void DrawFrame(Rect rect, int position, float time)
        {
            if (!IsPodium(position))
            {
                Ink.Card(rect, CircuitStyle.SoftControl, 14);
                return;
            }
            Color metal = Metal(position);
            float pulse = .5f + .5f * Mathf.Sin(time * 1.7f + position * .8f);
            Ink.Card(rect, Color.Lerp(metal, Highlight(position), .12f + pulse * .16f), 17);
            var inset = new Rect(rect.x + 3, rect.y + 3, rect.width - 6, rect.height - 6);
            Ink.Card(inset, Color.Lerp(CircuitStyle.Panel, metal, CircuitStyle.Theme == 2 ? .13f : .16f), 14);
            // The moving highlight stays on the frame, leaving names/scores unobscured.
            float phase = Mathf.Repeat(time * .18f + position * .26f, 1);
            float x = Mathf.Lerp(rect.x + 22, rect.xMax - 22, phase);
            float fade = Mathf.Sin(phase * Mathf.PI);
            for (int trail = 0; trail < 3; trail++)
                Ink.Line(new Vector2(Mathf.Max(rect.x + 18, x - 25 - trail * 10), rect.y + 2),
                    new Vector2(x, rect.y + 2), 2 + trail * 2,
                    Ink.WithAlpha(Highlight(position), fade * (.28f - trail * .07f)), false);
            Sparkle(new Vector2(rect.xMax - 14, rect.y + 15), 4 + pulse * 2,
                Ink.WithAlpha(Highlight(position), .35f + pulse * .4f));
        }

        internal static void DrawBadge(Rect rect, int position, float time)
        {
            if (!IsPodium(position)) return;
            float size = Mathf.Min(rect.width, rect.height), radius = size * .30f;
            var center = rect.center - Vector2.up * size * .025f;
            Color metal = Metal(position), shadow = Shadow(position), light = Highlight(position);
            // Twin ribbon tails and a layered embossed medal, with a readable numeral.
            for (int side = -1; side <= 1; side += 2)
            {
                var from = center + new Vector2(side * size * .12f, size * .17f);
                var to = center + new Vector2(side * size * .22f, size * .42f);
                Ink.Line(from, to, size * .17f, shadow, false);
                Ink.Line(from - Vector2.right * side * size * .025f,
                    to - Vector2.right * side * size * .025f, size * .055f, metal, false);
            }
            Ink.Circle(center + Vector2.up * 3, radius + 3, Ink.WithAlpha(shadow, .22f));
            Ink.Circle(center, radius + 2, shadow);
            Ink.Circle(center, radius, light);
            Ink.Circle(center, radius - 3, metal);
            Ink.Circle(center, radius - 7, Color.Lerp(metal, light, .32f));
            Ink.TextAt(new Rect(center.x - radius, center.y - radius, radius * 2, radius * 2),
                position.ToString(), Mathf.RoundToInt(size * .36f), shadow, TextAnchor.MiddleCenter, true);
            if (position == 1)
            {
                var crown = center - Vector2.up * (radius + size * .08f);
                Ink.Line(crown + new Vector2(-size * .15f, -size * .04f), crown + new Vector2(-size * .11f, size * .06f), size * .055f, metal);
                Ink.Line(crown + new Vector2(-size * .11f, size * .06f), crown + new Vector2(size * .11f, size * .06f), size * .055f, metal);
                Ink.Line(crown + new Vector2(size * .11f, size * .06f), crown + new Vector2(size * .15f, -size * .04f), size * .055f, metal);
                Ink.Line(crown, crown - Vector2.up * size * .09f, size * .055f, metal);
                Ink.Circle(crown - Vector2.up * size * .09f, size * .035f, light);
            }
            float shimmer = Mathf.Pow(Mathf.Max(0, Mathf.Sin(time * 1.5f + position * 1.3f)), 3);
            Sparkle(center + new Vector2(-radius * .70f, -radius * .55f), size * (.04f + shimmer * .04f),
                Ink.WithAlpha(Color.white, .15f + shimmer * .65f));
        }

        static void Sparkle(Vector2 center, float size, Color color)
        {
            Ink.Line(center - Vector2.up * size, center + Vector2.up * size, 2, color);
            Ink.Line(center - Vector2.right * size * .65f, center + Vector2.right * size * .65f, 2, color);
        }
    }
}
